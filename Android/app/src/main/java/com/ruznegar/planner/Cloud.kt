package com.ruznegar.planner

import android.accounts.Account
import android.accounts.AccountManager
import android.app.Activity
import android.app.NotificationManager
import androidx.activity.result.IntentSenderRequest
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.runtime.*
import androidx.lifecycle.lifecycleScope
import com.google.android.gms.auth.api.identity.*
import com.google.android.gms.common.api.Scope
import com.google.android.gms.common.GoogleApiAvailability
import kotlinx.coroutines.*
import kotlinx.coroutines.tasks.await
import org.json.*
import java.net.*
import java.io.*
import java.time.LocalTime
import javax.net.ssl.HttpsURLConnection

private const val prefix="ruz-v1-journal-"
private const val api="https://www.googleapis.com/drive/v3/files"
private const val upload="https://www.googleapis.com/upload/drive/v3/files"
private val guid=Regex("[0-9a-f]{32}")
internal data class Remote(val id:String,val name:String,val version:String)
private fun encode(s:String)=URLEncoder.encode(s,"UTF-8")
private class DriveFailure(val status:Int):IOException()
internal interface JournalDrive {
    fun list():List<Remote>
    fun read(entry:Remote):ByteArray
    fun write(name:String,existing:String?,data:String)
}
private class Drive(private val token:String):JournalDrive{
    fun send(url:String,method:String="GET",content:ByteArray?=null,kind:String="application/octet-stream"):ByteArray {
        val conn=URL(url).openConnection() as HttpsURLConnection
        conn.instanceFollowRedirects=false
        conn.requestMethod=method
        conn.connectTimeout=16000
        conn.readTimeout=25000
        conn.setRequestProperty("Authorization","Bearer $token")
        try {
            if(content!=null){
                conn.doOutput=true
                conn.setRequestProperty("Content-Type",kind)
                conn.setFixedLengthStreamingMode(content.size)
                conn.outputStream.use{it.write(content)}
            }
            if(conn.responseCode !in 200..299)throw DriveFailure(conn.responseCode)
            return conn.inputStream.use { input->
                val out=ByteArrayOutputStream()
                val block=ByteArray(16384)
                while(true){
                    val n=input.read(block)
                    if(n<0)break
                    require(out.size()+n<=32*1024*1024)
                    out.write(block,0,n)
                }
                out.toByteArray()
            }
        }finally{conn.disconnect()}
    }
    fun user():Pair<String,String>{
        val obj=JSONObject(String(send("https://openidconnect.googleapis.com/v1/userinfo"),Charsets.UTF_8))
        val id=obj.getString("sub")
        require(obj.getBoolean("email_verified") && id.matches(Regex("[A-Za-z0-9_-]{1,255}")))
        return id to obj.getString("email")
    }
    override fun list():List<Remote>{
        val files=mutableListOf<Remote>()
        var page=""
        do {
            val query=encode("trashed = false and name contains 'ruz-v1-'")
            val url="$api?spaces=appDataFolder&pageSize=1000&fields=nextPageToken,files(id,name,version)&q=$query"+
                (if(page.isEmpty()) "" else "&pageToken="+encode(page))
            val response=JSONObject(String(send(url),Charsets.UTF_8))
            val items=response.getJSONArray("files")
            for(i in 0 until items.length()){
                val f=items.getJSONObject(i)
                files+=Remote(f.getString("id"),f.getString("name"),f.getString("version"))
            }
            page=response.optString("nextPageToken","")
        }while(page.isNotBlank())
        return files
    }
    override fun read(entry:Remote)=send("$api/${encode(entry.id)}?alt=media")
    override fun write(name:String,existing:String?,data:String){
        if(existing!=null){
            send("$upload/${encode(existing)}?uploadType=media","PATCH",data.toByteArray())
        }else{
            val boundary=uid()
            val meta=JSONObject().put("name",name).put("parents",JSONArray().put("appDataFolder"))
            val body="--$boundary\r\nContent-Type: application/json; charset=UTF-8\r\n\r\n$meta\r\n"+
                "--$boundary\r\nContent-Type: application/octet-stream\r\n\r\n$data\r\n--$boundary--\r\n"
            send("$upload?uploadType=multipart","POST",body.toByteArray(),"multipart/related; boundary=$boundary")
        }
    }
}

internal fun mergeRows(rows:Iterable<RowData>):Map<String,RowData>{
    val newest=linkedMapOf<String,RowData>()
    for(row in rows) if(row.newer(newest[row.id]))newest[row.id]=row
    return newest
}
internal fun readJournal(source:String,body:String):List<RowData>{
    require(guid.matches(source))
    val array=JSONArray(body)
    return List(array.length()){i->
        val r=RowData.read(array.getJSONObject(i))
        require(r.source==source && r.stamp in 1..3155378975999999999L)
        when {
            r.id.startsWith("task/")->{
                require(guid.matches(r.id.removePrefix("task/")))
                r.plan()?.let { require(it.title.isNotBlank() && it.title.length<=180 && it.alerts in 0..7) }
            }
            r.id=="settings"->r.body?.let{JSONObject(it)}
            r.id.startsWith("cover/")->Unit
            else -> throw IOException()
        }
        r
    }
}
internal class SyncSession {
    private val cache=mutableMapOf<String,Pair<String,List<RowData>>>()
    fun sync(store:Store,profile:String,drive:JournalDrive,dir:File){
        val remote=drive.list()
        val name=prefix+store.device
        val entries=remote.filter{it.name.startsWith(prefix)}
        val own=entries.firstOrNull{it.name==name}
        val incoming=entries.flatMap { entry->
            val old=cache[entry.id]
            if(old?.first==entry.version)old.second else {
                val rows=readJournal(entry.name.removePrefix(prefix),String(drive.read(entry),Charsets.UTF_8))
                cache[entry.id]=entry.version to rows
                rows
            }
        }
        val merged=mergeRows(incoming+store.rows(profile))
        val mine=merged.values.filter{it.source==store.device}.sortedBy{it.id}
        if(mine.isNotEmpty() && mine!=own?.let{cache[it.id]?.second}){
            drive.write(name,own?.id,JSONArray(mine.map{it.json()}).toString())
        }
        store.merge(profile,merged.values.toList())
        val photo=merged["settings"]?.photo
        if(photo!=null && photo.matches(Regex("[a-f0-9]{32}\\.(jpg|jpeg|webp|bmp|png)",RegexOption.IGNORE_CASE))){
            val file=File(dir,photo)
            val item=remote.firstOrNull{it.name=="ruz-v1-photo-"+photo}
            if(!file.exists() && item!=null){
                dir.mkdirs()
                val bytes=drive.read(item)
                val temp=File(dir,"download.tmp")
                temp.writeBytes(bytes)
                temp.renameTo(file)
            }
        }
    }
}

class CloudLink(private val app:MainActivity) {
    var busy by mutableStateOf(false)
    var status by mutableStateOf("")
    private val lang get()=app.lang
    private var chosen:String?=null
    fun saveState(out:android.os.Bundle) { out.putString("selectedGoogleAccount",chosen) }
    fun restore(saved:android.os.Bundle) { chosen=saved.getString("selectedGoogleAccount") }
    private var session=SyncSession()
    private val auth get()=Identity.getAuthorizationClient(app)
    private val resolve=app.registerForActivityResult(ActivityResultContracts.StartIntentSenderForResult()){ result->
        if(result.resultCode!=Activity.RESULT_OK)cancel() else runCatching{
            finish(auth.getAuthorizationResultFromIntent(result.data).accessToken)
        }.onFailure {fail(it)}
    }
    private val pick=app.registerForActivityResult(ActivityResultContracts.StartActivityForResult()){result->
        val account=result.data?.getStringExtra(AccountManager.KEY_ACCOUNT_NAME)
        if(account==null)cancel() else {chosen=account;request(true)}
    }
    private fun cancel(){chosen=null;status=lang.canceled;busy=false}
    private fun fail(t:Throwable){
        busy=false
        status=when{
            t is DriveFailure && t.status==403 -> lang.drivePermission
            t is com.google.android.gms.common.api.ApiException && t.statusCode==10 -> lang.clientMismatch
            t is IOException -> lang.offline
            else -> lang.accessError
        }
    }
    fun authorize(manual:Boolean){
        if(busy)return
        if(!manual && app.email.isBlank())return
        if(GoogleApiAvailability.getInstance().isGooglePlayServicesAvailable(app)!=0){
            status=lang.needsPlay;return
        }
        busy=true
        chosen=app.email.ifBlank{null}
        if(chosen==null) {
            runCatching{pick.launch(AccountManager.newChooseAccountIntent(null,null,arrayOf("com.google"),null,null,null,null))}
                .onFailure{fail(it)}
        } else request(manual)
    }
    private fun request(manual:Boolean){
        app.lifecycleScope.launch {
            try {
                val req=AuthorizationRequest.builder().setAccount(Account(chosen!!,"com.google"))
                    .setRequestedScopes(listOf(Scope("openid"),Scope("https://www.googleapis.com/auth/userinfo.email"),
                        Scope("https://www.googleapis.com/auth/drive.appdata"))).build()
                val response=auth.authorize(req).await()
                if(response.hasResolution()){
                    if(manual)resolve.launch(IntentSenderRequest.Builder(response.pendingIntent!!).build())
                    else {busy=false;status=lang.syncConsent}
                } else finish(response.accessToken)
            }catch(t:Exception){fail(t)}
        }
    }
    private fun finish(token:String?){
        val store=app.store
        val previous=store.account
        val expected=chosen
        app.lifecycleScope.launch{
            try{
                val (subject,email)=withContext(Dispatchers.IO){
                    val drive=Drive(requireNotNull(token))
                    val user=drive.user()
                    require(user.second.equals(expected,true) && (previous=="guest" || user.first==previous))
                    session.sync(store,user.first,drive,File(app.filesDir,user.first))
                    user
                }
                if(previous=="guest"){
                    app.getSystemService(NotificationManager::class.java).cancelAll()
                    store.select(subject,email)
                    app.switchProfile()
                }else app.reload()
                status=lang.lastSync+LocalTime.now().format(clockFormat).digits(lang)
                busy=false
            }catch(t:Exception){fail(t)}
        }
    }
    fun logout(){
        if(busy)return
        app.getSystemService(NotificationManager::class.java).cancelAll()
        app.store.select()
        chosen=null;status="";session=SyncSession()
        app.switchProfile()
    }
}
