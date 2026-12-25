package com.ruznegar.planner

import android.os.Bundle
import android.widget.Toast
import android.content.Intent
import android.net.Uri
import android.provider.Settings
import androidx.activity.*
import androidx.activity.compose.*
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.*
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.*
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.*
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.*
import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.*
import java.time.*

class MainActivity: ComponentActivity() {
    val store by lazy { Store.get(this) }
    lateinit var lang:Language
        private set
    override fun attachBaseContext(base:android.content.Context){
        lang=Store.language(base)
        val config=android.content.res.Configuration(base.resources.configuration)
        config.setLocale(java.util.Locale.forLanguageTag(lang.code))
        super.attachBaseContext(base.createConfigurationContext(config))
    }
    fun switchLanguage(next:Language){
        if(next==lang || cloud.busy)return
        store.setLanguage(next)
        TodayWidget.update(this)
        recreate()
    }
    var dayOrders by mutableStateOf<Map<String,List<String>>>(emptyMap())
        private set
    var copied by mutableStateOf<List<Plan>>(emptyList())
    var plans by mutableStateOf<List<Plan>>(emptyList())
    var style by mutableStateOf(ThemeChoice())
    var email by mutableStateOf("")
    var photo by mutableStateOf<java.io.File?>(null)
    var today by mutableStateOf(LocalDate.now())
    var active by mutableStateOf(today)
    var page by mutableIntStateOf(0)
    var editor by mutableStateOf<Plan?>(null)
    var adding by mutableStateOf(false)
    val cloud = CloudLink(this)
    private var debounce:Job?=null
    private var periodic:Job?=null
    private val requestNotifications=registerForActivityResult(ActivityResultContracts.RequestPermission()) { allowed->
        if (!allowed) message(lang.notificationPermission)
        else Alarms.reset(this)
    }
    fun message(s:String)=Toast.makeText(this,s,Toast.LENGTH_LONG).show()
    fun reload(){
        plans=store.plans()
        style=store.settings()
        email=store.email
        val journal=store.rows()
        dayOrders=journal.filter { it.id.startsWith("cover/") && it.body!=null }.associate {
            it.id.removePrefix("cover/") to org.json.JSONObject(it.body!!).optString("TaskOrder").split(',').filter(String::isNotEmpty)
        }
        photo=journal.firstOrNull{it.id=="settings"}?.photo
            ?.takeIf{it.matches(Regex("[a-f0-9]{32}[.](jpg|jpeg|png|bmp|webp)",RegexOption.IGNORE_CASE))}
            ?.let{java.io.File(java.io.File(filesDir,store.account),it)}?.takeIf{it.isFile}
        Alarms.reset(this)
        TodayWidget.update(this)
    }
    private fun changed(){
        reload()
        debounce?.cancel()
        if(email.isNotEmpty()) debounce=lifecycleScope.launch { delay(4000); cloud.authorize(false) }
    }
    fun save(items:List<Plan>,remove:Boolean=false){
        store.save(items,remove)
        editor=null
        adding=false
        changed()
        if(!remove && items.any{!it.untimed && it.alerts!=0} && android.os.Build.VERSION.SDK_INT>=33 &&
            checkSelfPermission(android.Manifest.permission.POST_NOTIFICATIONS)!=android.content.pm.PackageManager.PERMISSION_GRANTED)
            requestNotifications.launch(android.Manifest.permission.POST_NOTIFICATIONS)
    }
    fun moveTask(day:LocalDate,p:Plan,delta:Int) {
        val items=plans.at(day,dayOrders[day.toString()].orEmpty()).map { it.id }.toMutableList()
        val from=items.indexOf(p.id)
        if(from<0 || from+delta !in items.indices)return
        items.add(from+delta,items.removeAt(from))
        store.reorder(day,items)
        changed()
    }
    fun deleteDay(day:LocalDate,ids:Set<String>){
        store.deleteDay(day,ids)
        changed()
    }
    fun toggle(p:Plan) { store.save(listOf(p.toggle(active))); changed() }
    fun theme(value:ThemeChoice){store.theme(value);changed()}
    fun switchProfile(){
        copied=emptyList()
        editor=null;adding=false;page=0;active=LocalDate.now();reload()
    }
    fun exactSettings(){
        val action=if(android.os.Build.VERSION.SDK_INT>=31 && !getSystemService(android.app.AlarmManager::class.java).canScheduleExactAlarms())
            Intent(Settings.ACTION_REQUEST_SCHEDULE_EXACT_ALARM, Uri.parse("package:"+packageName))
        else Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE,packageName)
        runCatching {startActivity(action)}.onFailure{message(lang.alarmPermission)}
    }
    override fun onCreate(savedInstanceState:Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        savedInstanceState?.let {page=it.getInt("page");active=LocalDate.ofEpochDay(it.getLong("day",today.toEpochDay()))}
        reload()
        if(savedInstanceState?.getString("profile")==store.account){
            cloud.restore(savedInstanceState)
            adding=savedInstanceState.getBoolean("adding")
            editor=plans.firstOrNull{it.id==savedInstanceState.getString("editor")}
        }
        setContent { Planner(this) }
    }
    override fun onSaveInstanceState(outState:Bundle) {
        cloud.saveState(outState)
        outState.putString("profile",store.account)
        outState.putBoolean("adding",adding)
        outState.putString("editor",editor?.id)
        outState.putInt("page",page);outState.putLong("day",active.toEpochDay())
        super.onSaveInstanceState(outState)
    }
    override fun onNewIntent(intent:Intent){
        super.onNewIntent(intent)
        editor=null;adding=false;active=LocalDate.now();page=0
    }
    override fun onStart(){
        super.onStart()
        Alarms.reset(this)
        periodic=lifecycleScope.launch {
            var n=0
            while(isActive) {
                val now=LocalDate.now()
                if(now!=today){ if(active==today) active=now; today=now;reload() }
                if(n++%4==0 && email.isNotEmpty() && !adding && editor==null) cloud.authorize(false)
                delay(30000)
            }
        }
    }
    override fun onStop(){periodic?.cancel();super.onStop()}
}

val hues=listOf(0xFF91C4FF,0xFFC7ACFF,0xFF71E1C5,0xFFFFB989).map{Color(it)}
val deepHues=listOf(0xFF125DAD,0xFF7042AA,0xFF006958,0xFFA34506).map{Color(it)}
data class Palette(val name:String,val night:Long,val day:Long,val glow:Long)
fun palettes(lang:Language)=linkedMapOf(
    "default" to Palette(lang.moonlight,0xFF0A1426,0xFFE5EFFA,0xFF286984),
    "ocean" to Palette(lang.ocean,0xFF041934,0xFFCBEBFD,0xFF1072C1),
    "iris" to Palette(lang.iris,0xFF1E1034,0xFFEBDEFF,0xFF815CDC),
    "berry" to Palette(lang.berry,0xFF32112D,0xFFFFE6EF,0xFFA83768),
    "sunset" to Palette(lang.sunset,0xFF2D1621,0xFFFFE0CA,0xFFCE5A3B),
    "honey" to Palette(lang.honey,0xFF251B10,0xFFFFF1D2,0xFFBE832D),
    "fern" to Palette(lang.fern,0xFF07251F,0xFFDDF4E2,0xFF398A52),
    "lagoon" to Palette(lang.lagoon,0xFF03232C,0xFFD0F5F2,0xFF13838E),
    "slate" to Palette(lang.slate,0xFF20232A,0xFFE2E5EA,0xFF465261),
    "denim" to Palette(lang.denim,0xFF142E52,0xFFC9DDF7,0xFF295197),
    "plum" to Palette(lang.plum,0xFF382043,0xFFEAD4F2,0xFF713379),
    "sage" to Palette(lang.sage,0xFF1D3731,0xFFD1E6D9,0xFF33716C))
val ink:Color @Composable get()=MaterialTheme.colorScheme.onSurface
val subtle:Color @Composable get()=MaterialTheme.colorScheme.onSurfaceVariant
val accent:Color @Composable get()=MaterialTheme.colorScheme.primary

@Composable fun Glass(modifier:Modifier=Modifier, padding:Int=16,content:@Composable ColumnScope.()->Unit) {
    val pale=ink.luminance()<.5
    val shape=RoundedCornerShape(24.dp)
    Column(modifier.fillMaxWidth().clip(shape).background(Brush.linearGradient(listOf(
        Color.White.copy(if(pale).76f else .123f),Color.White.copy(if(pale).46f else .049f))))
        .border(1.dp,Brush.linearGradient(listOf(Color.White.copy(if(pale).8f else .21f),ink.copy(.035f))),shape)
        .padding(padding.dp),verticalArrangement=Arrangement.spacedBy(10.dp),content=content)
}
@Composable fun Headline(text:String,modifier:Modifier=Modifier) {
    Text(text,modifier,fontWeight=FontWeight.Bold,color=ink,fontSize=20.sp,
        fontFamily=if(text.any { it in '\u0600'..'\u06ff' }) PersianFont else null)
}
@Composable fun Pill(label:String,selected:Boolean,onClick:()->Unit){
    Box(Modifier.clip(CircleShape).background(if(selected)accent else ink.copy(.06f))
        .clickable(onClick=onClick).padding(horizontal=14.dp,vertical=9.dp)){
        Text(label,color=if(selected)MaterialTheme.colorScheme.onPrimary else ink,fontSize=13.sp,fontWeight=FontWeight.Medium)
    }
}
@Composable fun Glyph(icon:ImageVector,name:String,click:()->Unit){
    IconButton(onClick=click){Icon(icon,name,tint=ink)}
}
@Composable fun Planner(app:MainActivity) {
    val lang=app.lang
    val presets=remember(lang){palettes(lang)}
    val style=app.style
    val bg=presets[style.preset] ?: presets.values.first()
    val base=Color(if(style.light)bg.day else bg.night)
    val tint=Color(bg.glow)
    val colors=if(style.light) lightColorScheme(primary=deepHues[style.accent],onPrimary=Color.White,
        surface=Color(0xFFF4F8FF),onSurface=Color(0xFF12243D),onSurfaceVariant=Color(0xFF41566F),background=base)
        else darkColorScheme(primary=hues[style.accent],onPrimary=Color(0xFF091D34),surface=Color(0xFF132338),
            onSurface=Color(0xFFF2F7FF),onSurfaceVariant=Color(0xFFB8CBE3),background=base)
    val selectedPhoto=app.photo?.takeIf{style.preset.isEmpty()}
    val bitmap by produceState<ImageBitmap?>(null,selectedPhoto){
        value=null
        if(selectedPhoto!=null)value=withContext(Dispatchers.IO){
            val options=android.graphics.BitmapFactory.Options().apply{inJustDecodeBounds=true}
            android.graphics.BitmapFactory.decodeFile(selectedPhoto.path,options)
            options.inJustDecodeBounds=false
            options.inSampleSize=1
            while(maxOf(options.outWidth,options.outHeight)/options.inSampleSize>1800)options.inSampleSize*=2
            android.graphics.BitmapFactory.decodeFile(selectedPhoto.path,options)?.asImageBitmap()
        }
    }
    LaunchedEffect(style.light) {
        val bars=if(style.light)SystemBarStyle.light(0,0) else SystemBarStyle.dark(0)
        app.enableEdgeToEdge(bars,bars)
    }
    CompositionLocalProvider(LocalLayoutDirection provides (if(lang.rtl) LayoutDirection.Rtl else LayoutDirection.Ltr),LocalContentColor provides colors.onSurface){
        MaterialTheme(colorScheme=colors) {
            val titles=listOf(lang.brand,lang.calendar,lang.monthlyReport,lang.settings,lang.search)
            val icons=listOf(Icons.Default.Home,Icons.Default.DateRange,Icons.Default.List,Icons.Default.Settings)
            BackHandler(app.page!=0 && app.editor==null && !app.adding) {app.page=0}
            Box(Modifier.fillMaxSize().background(base).drawBehind{
                drawRect(Brush.radialGradient(listOf(tint.copy(if(style.light).26f else .64f),Color.Transparent),
                    Offset(size.width*.85f,0f),size.width*1.04f))
                drawRect(Brush.radialGradient(listOf(colors.primary.copy(.17f),Color.Transparent),
                    Offset(0f,size.height*.82f),size.width*.88f))
            }.safeDrawingPadding()){
                bitmap?.let{Image(it,null,Modifier.matchParentSize(),contentScale=androidx.compose.ui.layout.ContentScale.Crop,alpha=.18f)}
                Column(Modifier.widthIn(max=700.dp).fillMaxSize().align(Alignment.TopCenter).padding(horizontal=16.dp)){
                    Row(Modifier.fillMaxWidth().height(64.dp),verticalAlignment=Alignment.CenterVertically){
                        Image(androidx.compose.ui.res.painterResource(R.drawable.ruznegar),null,Modifier.size(36.dp))
                        Spacer(Modifier.width(10.dp))
                        Headline(titles[app.page],Modifier.weight(1f))
                        if(app.page<=1){
                            if(app.active!=app.today)Pill(lang.today,false){app.active=app.today}
                            Glyph(Icons.Default.Search,lang.search){app.page=4}
                        }
                    }
                    Box(Modifier.fillMaxWidth().weight(1f)){
                        when(app.page) {
                            0,1 -> Agenda(app)
                            2 -> Reports(app)
                            3 -> Preferences(app)
                            4 -> SearchPlans(app)
                        }
                    }
                    Row(Modifier.padding(vertical=9.dp).fillMaxWidth().clip(CircleShape)
                        .background(colors.surface.copy(.86f)).border(1.dp,ink.copy(.10f),CircleShape)
                        .padding(vertical=7.dp,horizontal=6.dp),verticalAlignment=Alignment.CenterVertically){
                        for(i in 0..3){
                            if(i==2) FloatingActionButton(onClick={app.adding=true},shape=CircleShape,
                                containerColor=accent,modifier=Modifier.size(52.dp)){
                                Icon(Icons.Default.Add,lang.addTask,Modifier.size(28.dp))
                            }
                            val selected=app.page==i
                            Column(Modifier.weight(1f).clip(CircleShape).clickable {
                                if(i==0 && app.page==0)app.active=app.today
                                app.page=i
                            }.padding(vertical=4.dp),horizontalAlignment=Alignment.CenterHorizontally){
                                val c=if(selected)accent else subtle
                                Icon(icons[i],null,tint=c,modifier=Modifier.size(22.dp))
                                Text(listOf(lang.daily,lang.calendar,lang.report,lang.settings)[i],color=c,fontSize=11.sp,maxLines=1)
                            }
                        }
                    }
                }
            }
            if(app.adding || app.editor!=null) PlanEditor(app,app.editor)
        }
    }
}
