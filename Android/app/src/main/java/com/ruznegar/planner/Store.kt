package com.ruznegar.planner

import android.content.Context
import android.database.sqlite.SQLiteDatabase
import android.database.sqlite.SQLiteOpenHelper
import org.json.JSONArray
import org.json.JSONObject
import java.time.LocalDate
import java.time.LocalDateTime
import java.util.UUID

// Windows Cloud uses .NET UTC ticks, lower-case GUIDs and local wall time for scheduled items.
data class RowData(val id:String,val stamp:Long,val source:String,val body:String?,val photo:String?=null) {
    fun newer(other:RowData?)=other==null || stamp>other.stamp || stamp==other.stamp && source>other.source
    fun json()=JSONObject().put("Id",id).put("Stamp",stamp).put("Source",source)
        .put("Body",body ?: JSONObject.NULL).put("Photo",photo ?: JSONObject.NULL)
    fun plan():Plan? {
        if(!id.startsWith("task/") || body==null) return null
        val o=JSONObject(body)
        fun dates(field:String):Set<LocalDate> {
            val dates=o.optJSONArray(field) ?: return emptySet()
            return (0 until dates.length()).map { LocalDate.parse(dates.getString(it).take(10)) }.toSet()
        }
        return Plan(id.substringAfter("/"),o.getString("Title"),LocalDateTime.parse(o.getString("Start"),java.time.format.DateTimeFormatter.ISO_DATE_TIME),
            o.optString("Project"),o.optString("Tag","Work"),o.optBoolean("Weekly"),o.optBoolean("Deadline"),
            if(!o.optBoolean("Untimed") && o.optBoolean("Remind")) o.optInt("Channels",3) else 0,
            dates("Completed"),
            o.optBoolean("Untimed"),o.optString("BatchBase"),dates("Skipped"))
    }
    companion object {
        fun read(o:JSONObject)=RowData(o.getString("Id"),o.getLong("Stamp"),o.getString("Source"),
            if(o.isNull("Body")) null else o.getString("Body"),if(o.isNull("Photo")) null else o.getString("Photo"))
    }
}
fun Plan.body():String {
    val uuid=UUID.fromString(id.replace(Regex("(.{8})(.{4})(.{4})(.{4})(.{12})"),"$1-$2-$3-$4-$5"))
    val stamp=java.time.format.DateTimeFormatter.ofPattern("uuuu-MM-dd'T'HH:mm:ss",java.util.Locale.US)
    return JSONObject().put("CloudId",uuid.toString()).put("Id",0).put("Title",title)
        .put("Start",start.format(stamp)).put("Project",project).put("Tag",tag).put("Weekly",weekly)
        .put("Untimed",untimed).put("BatchBase",batchBase)
        .put("Deadline",deadline).put("Remind",!untimed && alerts!=0).put("Channels",if(untimed) 0 else alerts)
        .put("Application","").put("Example",false).put("LastReminder",JSONObject.NULL)
        .put("Skipped",JSONArray(skipped.sorted().map {it.atStartOfDay().format(stamp)}))
        .put("Completed",JSONArray(done.sorted().map {it.atStartOfDay().format(stamp)})).toString()
}
data class ThemeChoice(val light:Boolean=false,val accent:Int=0,val preset:String="default",val mode:Int=0,
    val holidayColor:Int=0,val extraHolidays:String="") {
    val iranian:Boolean get()=mode!=2
}
class Store private constructor(ctx:Context):SQLiteOpenHelper(ctx,"calendar.db",null,1) {
    private val prefs=ctx.getSharedPreferences("local",Context.MODE_PRIVATE)
    val device=prefs.getString("device",null) ?: uid().also{prefs.edit().putString("device",it).apply()}
    val account:String get()=prefs.getString("subject",null) ?: "guest"
    val email:String get()=prefs.getString("email",null) ?: ""
    fun setLanguage(next:Language){prefs.edit().putString("language",next.code).apply()}
    fun select(sub:String="guest",email:String=""){ prefs.edit().putString("subject",sub).putString("email",email).apply() }
    override fun onCreate(db:SQLiteDatabase) {
        db.execSQL("CREATE TABLE journal(profile TEXT NOT NULL, item TEXT NOT NULL, stamp INTEGER NOT NULL, source TEXT NOT NULL, body TEXT, photo TEXT, PRIMARY KEY(profile,item))")
    }
    override fun onUpgrade(db:SQLiteDatabase,old:Int,new:Int)=Unit
    fun rows(profile:String=account):List<RowData> {
        val result=mutableListOf<RowData>()
        readableDatabase.rawQuery("SELECT item,stamp,source,body,photo FROM journal WHERE profile=? ORDER BY rowid",arrayOf(profile)).use { c->
            while(c.moveToNext()) result+=RowData(c.getString(0),c.getLong(1),c.getString(2),c.getString(3),c.getString(4))
        }
        return result
    }
    fun plans(profile:String=account)=rows(profile).mapNotNull{it.plan()}
    fun settings(profile:String=account):ThemeChoice {
        val o=JSONObject(rows(profile).firstOrNull{it.id=="settings"}?.body ?: "{}")
        return ThemeChoice(o.optBoolean("Light"),o.optInt("Accent").coerceIn(0,3),o.optString("BackgroundPreset","default"),o.optInt("Mode"),
            o.optInt("HolidayColor").coerceIn(0,4),o.optString("ExtraHolidays"))
    }
    private fun transaction(profile:String,action:(Map<String,RowData>)->List<RowData>) {
        val db=writableDatabase
        db.beginTransaction()
        try {
            val current=rows(profile).associateBy {it.id}
            for(r in action(current)) if(r.newer(current[r.id]))
                db.execSQL("INSERT OR REPLACE INTO journal VALUES (?,?,?,?,?,?)",arrayOf<Any?>(profile,r.id,r.stamp,r.source,r.body,r.photo))
            db.setTransactionSuccessful()
        } finally {db.endTransaction()}
    }
    private fun row(id:String,body:String?,old:RowData?)=RowData(id,
        maxOf(System.currentTimeMillis()*10000L+621355968000000000L,(old?.stamp ?: 0L)+1),device,body,old?.photo)
    fun save(items:List<Plan>,remove:Boolean=false) = transaction(account){current ->
        items.map { p-> val key="task/"+p.id; row(key,if(remove)null else p.body(),current[key]) }
    }
    // The cover journal entry already belongs to a single day. Preserve its photo and caption.
    fun order(day:LocalDate):List<String> {
        readableDatabase.rawQuery("SELECT body FROM journal WHERE profile=? AND item=?",arrayOf(account,"cover/$day")).use { c ->
            if(!c.moveToFirst() || c.isNull(0))return emptyList()
            return JSONObject(c.getString(0)).optString("TaskOrder").split(',').filter {it.isNotEmpty()}
        }
    }
    private fun orderRow(day:LocalDate,ids:List<String>,old:RowData?):RowData {
        val body=JSONObject(old?.body ?: "{}").put("TaskOrder",ids.joinToString(","))
        return row("cover/$day",body.toString(),old)
    }
    fun reorder(day:LocalDate,ids:List<String>)=transaction(account){current->
        listOf(orderRow(day,ids,current["cover/$day"]))
    }
    fun deleteDay(day:LocalDate,ids:Set<String>)=transaction(account){current->
        val removed=ids.mapNotNull { id->
            val old=current["task/$id"] ?: return@mapNotNull null
            val p=old.plan()?.takeIf {it.on(day)} ?: return@mapNotNull null
            val body=if(p.weekly) p.copy(done=p.done-day,skipped=p.skipped+day).body() else null
            row(old.id,body,old)
        }
        val order=order(day)
        if(order.none {it in ids}) removed else removed+orderRow(day,order.filterNot {it in ids},current["cover/$day"])
    }
    fun theme(value:ThemeChoice)=transaction(account){current->
        val old=current["settings"]
        val o=JSONObject(old?.body ?: "{}").put("Light",value.light).put("Accent",value.accent)
            .put("BackgroundPreset",value.preset).put("Mode",value.mode)
            .put("HolidayColor",value.holidayColor).put("ExtraHolidays",value.extraHolidays)
        listOf(row("settings",o.toString(),old))
    }
    fun merge(profile:String,changes:List<RowData>)=transaction(profile){ changes }
    companion object {
        fun language(ctx:Context):Language {
            val code=ctx.getSharedPreferences("local",Context.MODE_PRIVATE).getString("language",null)
            return if(code=="fa")Language.Persian else Language.English
        }
        @Volatile private var instance:Store?=null
        fun get(context:Context):Store=instance ?: synchronized(this) {
            instance ?: Store(context.applicationContext).also{ instance=it }
        }
    }
}
