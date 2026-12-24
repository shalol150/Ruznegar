package com.ruznegar.planner

import org.json.JSONArray
import java.net.URL
import javax.net.ssl.HttpsURLConnection
import java.io.File
import java.io.IOException
import java.security.MessageDigest
import kotlinx.coroutines.*

private const val REPO="shalol150/Ruznegar"
private const val PREFIX="https://github.com/$REPO/releases/download/"
private const val MAX_BYTES=128L*1024*1024
private val apkName=Regex("""Ruznegar-(\d{1,6}\.\d{1,6}\.\d{1,6})\.apk""")
internal data class ApkRelease(val version:String,val size:Long,val hash:String,val url:String)
internal fun newer(candidate:String,current:String):Boolean{
    val a=candidate.split('.').map(String::toInt)
    val b=current.split('.').map(String::toInt)
    return a.indices.firstOrNull{a[it]!=b[it]}?.let{a[it]>b[it]} ?: false
}

// Android versions are independent of the shared Windows release tag.
internal fun newestApk(json:JSONArray):ApkRelease? {
    var best:ApkRelease?=null
    for(i in 0 until json.length()){
        val r=json.getJSONObject(i)
        if(r.optBoolean("draft")||r.optBoolean("prerelease")||r.isNull("published_at"))continue
        val assets=r.getJSONArray("assets")
        for(j in 0 until assets.length()){
            val file=assets.getJSONObject(j)
            val name=file.optString("name")
            val version=apkName.matchEntire(name)?.groupValues?.get(1) ?: continue
            if(file.optString("state")!="uploaded" || (best!=null && !newer(version,best.version)))continue
            val url=file.optString("browser_download_url")
            val hash=file.optString("digest")
            val size=file.optLong("size")
            if(url!="$PREFIX${r.getString("tag_name")}/$name" || size !in 1..MAX_BYTES ||
                !hash.matches(Regex("sha256:[0-9a-f]{64}")))throw IOException("Invalid release metadata")
            best=ApkRelease(version,size,hash.substringAfter(':'),url)
        }
    }
    return best
}

private inline fun <T> fetch(address:String,block:(HttpsURLConnection)->T):T {
    var url=URL(address)
    repeat(5){
        require(url.protocol=="https" && url.host in setOf("api.github.com","github.com","release-assets.githubusercontent.com","objects.githubusercontent.com"))
        val conn=url.openConnection() as HttpsURLConnection
        try {
            conn.instanceFollowRedirects=false
            conn.setRequestProperty("User-Agent","Ruznegar-Android/"+BuildConfig.VERSION_NAME)
            conn.connectTimeout=12000
            conn.readTimeout=25000
            when(conn.responseCode){
                200 -> return block(conn)
                301,302,303,307,308 -> url=URL(url,conn.getHeaderField("Location"))
                else -> throw IOException("GitHub HTTP "+conn.responseCode)
            }
        } finally {conn.disconnect()}
    }
    throw IOException("Too many redirects")
}

internal suspend fun checkApk():ApkRelease?=withContext(Dispatchers.IO){
    for(page in 1..10) {
        ensureActive()
        val data=fetch("https://api.github.com/repos/$REPO/releases?per_page=100&page=$page"){
            JSONArray(it.inputStream.bufferedReader().use { reader->reader.readText() })
        }
        val candidate=newestApk(data)
        if(candidate!=null)return@withContext candidate.takeIf {newer(it.version,BuildConfig.VERSION_NAME)}
        if(data.length()<100)break
    }
    throw IOException("No compatible Android releases")
}

internal suspend fun downloadApk(root:File,release:ApkRelease,progress:(Int)->Unit):File=withContext(Dispatchers.IO){
    val folder=File(root,"updates").apply{mkdirs()}
    val target=File(folder,"${release.hash}.apk")
    val temp=File.createTempFile("download-", ".part",folder)
    try {
        val digest=MessageDigest.getInstance("SHA-256")
        var count=0L
        fetch(release.url){conn->
            conn.inputStream.use { input-> temp.outputStream().use { output->
                val buffer=ByteArray(65536)
                var last=-1
                while(true){
                    ensureActive()
                    val n=input.read(buffer)
                    if(n<0)break
                    count+=n
                    require(count<=release.size)
                    digest.update(buffer,0,n)
                    output.write(buffer,0,n)
                    val p=(100*count/release.size).toInt()
                    if(p!=last){last=p; progress(p)}
                }
            }}
        }
        require(count==release.size && digest.digest().joinToString(""){"%02x".format(it)}==release.hash)
        check(temp.renameTo(target))
        target
    } finally { temp.delete() }
}
