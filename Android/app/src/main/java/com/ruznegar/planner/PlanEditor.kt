package com.ruznegar.planner

import android.app.TimePickerDialog
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.*
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.*
import java.time.*

@Composable fun Entry(text:String,label:String,modifier:Modifier=Modifier,number:Boolean=false,update:(String)->Unit) {
    OutlinedTextField(text,update,modifier,label={Text(label,fontSize=13.sp)},singleLine=true,
        shape=RoundedCornerShape(16.dp),keyboardOptions=KeyboardOptions(keyboardType=if(number)KeyboardType.Number else KeyboardType.Text))
}
@Composable fun Choice(text:String,value:Boolean,update:(Boolean)->Unit){
    Row(Modifier.fillMaxWidth().clickable {update(!value)},verticalAlignment=Alignment.CenterVertically){
        Text(text,Modifier.weight(1f),fontSize=14.sp,color=ink)
        Switch(checked=value,onCheckedChange=update)
    }
}
@OptIn(ExperimentalMaterial3Api::class)
@Composable fun PlanEditor(app:MainActivity,old:Plan?) {
    val lang=app.lang
    var name by rememberSaveable {mutableStateOf(old?.title ?: "")}
    var project by rememberSaveable {mutableStateOf(old?.project ?: "")}
    var tag by rememberSaveable {mutableStateOf(old?.tag ?: "Work")}
    var weekly by rememberSaveable {mutableStateOf(old?.weekly ?: false)}
    var deadline by rememberSaveable {mutableStateOf(old?.deadline ?: false)}
    var alerts by rememberSaveable {mutableIntStateOf(old?.alerts ?: 0)}
    var date by rememberSaveable { mutableStateOf(old?.start?.toLocalDate() ?: app.active) }
    var calendar by remember {mutableStateOf(false)}
    var first by rememberSaveable {mutableStateOf(old?.start?.toLocalTime() ?:
        if(date==app.today) LocalTime.of((LocalTime.now().hour+1).coerceAtMost(23),0) else LocalTime.of(9,0))}
    var batch by rememberSaveable {mutableStateOf(false)}
    var consecutive by rememberSaveable {mutableStateOf(false)}
    var daysText by rememberSaveable {mutableStateOf("7")}
    var number by rememberSaveable {mutableStateOf("6")}
    var interval by rememberSaveable {mutableStateOf("60")}
    var custom by rememberSaveable {mutableStateOf(false)}
    var customTimes by rememberSaveable {mutableStateOf(mapOf<Int,LocalTime>())}
    val n=if(batch) number.ascii().toIntOrNull() ?: 0 else 1
    val gap=interval.ascii().toIntOrNull() ?: 0
    fun other(i:Int)=customTimes[i] ?: first.plusMinutes(i*gap.coerceIn(1,1439).toLong())
    val times=schedule(first,n,gap,if(batch&&custom)(1 until n).map{other(it).format(clockFormat)} else null)
    val days=if(consecutive) daysText.ascii().toIntOrNull() ?: 0 else 1
    val end=if(days in 1..MAX_DAYS) date.plusDays(days-1L).takeIf { it.valid() } else null
    val total=n*days
    val ok=name.isNotBlank() && times.isNotEmpty() && (!batch||n>=2) && end!=null && total<=MAX_TASKS
    var deleting by remember {mutableStateOf(false)}
    fun close(){app.adding=false;app.editor=null}
    fun pick(time:LocalTime,update:(LocalTime)->Unit){
        TimePickerDialog(app,{_,h,m->update(LocalTime.of(h,m))},time.hour,time.minute,true).show()
    }
    fun save() {
        val delta=old?.let {date.toEpochDay()-it.start.toLocalDate().toEpochDay()} ?: 0L
        val done=old?.done.orEmpty().map{it.plusDays(delta)}.filter{weekly||it==date}.toSet()
        val p=Plan(old?.id ?: uid(),name.trim(),date.atTime(first),project.trim(),tag,weekly,deadline,alerts,done)
        if(old==null || !weekly || delta!=0L)app.active=date
        val oneDay=if(batch)p.batch(times) else listOf(p)
        app.save(if(consecutive)oneDay.consecutive(days) else oneDay)
        if(app.page>1)app.page=0
    }
    val ir=app.style.iranian
    ModalBottomSheet(onDismissRequest={close()},sheetState=rememberModalBottomSheetState(skipPartiallyExpanded=true),
        containerColor=MaterialTheme.colorScheme.surface,dragHandle=null){
        Column(Modifier.fillMaxWidth().heightIn(max=760.dp).padding(horizontal=20.dp).imePadding()){
            Row(Modifier.fillMaxWidth().padding(top=8.dp),verticalAlignment=Alignment.CenterVertically){
                Headline(if(old==null)lang.newTask else lang.editTask,Modifier.weight(1f))
                if(old!=null)Glyph(Icons.Default.Delete,lang.delete){deleting=true}
                Glyph(Icons.Default.Close,lang.close){close()}
            }
            Column(Modifier.weight(1f,fill=false).verticalScroll(rememberScrollState()).padding(vertical=10.dp),
                verticalArrangement=Arrangement.spacedBy(12.dp)){
                Entry(name,lang.title,Modifier.fillMaxWidth()){name=it.take(if(batch)177 else 180)}
                if(consecutive)Text(lang.pick("Start date and time","تاریخ و ساعت شروع"),fontSize=13.sp,color=subtle)
                Row(Modifier.fillMaxWidth(),horizontalArrangement=Arrangement.spacedBy(10.dp)) {
                    OutlinedButton(onClick={calendar=!calendar},modifier=Modifier.weight(1.6f)){
                        Text(date.label(ir,lang),maxLines=2,fontSize=13.sp)
                    }
                    FilledTonalButton(onClick={pick(first){first=it}},modifier=Modifier.weight(1f)){
                        Text(first.format(clockFormat).digits(lang),fontSize=16.sp)
                    }
                }
                if(calendar)Glass{
                    MonthLine(date,ir,lang){date=it}
                    DateGrid(date,ir,emptyList(),true,lang){date=it;calendar=false}
                }
                if(old?.weekly==true)Text(lang.weeklyNotice,color=accent,fontSize=13.sp)
                if(old==null)Choice(lang.pick("Repeat for consecutive days","تکرار در روزهای متوالی"),consecutive){
                    consecutive=it
                    if(it) weekly=false
                }
                if(consecutive)Glass {
                    Entry(daysText,lang.pick("Number of days","تعداد روزها"),Modifier.fillMaxWidth(),true){
                        if(it.length<=3 && it.all(Char::isDigit))daysText=it
                    }
                    when {
                        end==null -> Text(lang.pick("Choose 1–366 days within the calendar.","بین ۱ تا ۳۶۶ روز در محدودهٔ تقویم انتخاب کن."),color=MaterialTheme.colorScheme.error)
                        total>MAX_TASKS -> Text(lang.pick("Add up to 1,000 tasks at once.","در هر نوبت حداکثر ۱۰۰۰ کار ثبت کن."),color=MaterialTheme.colorScheme.error)
                        else -> {
                            val last=end.label(ir,lang)
                            Text(lang.pick("Last day: $last","روز آخر: $last"),color=accent)
                            Text(lang.pick("Includes the start date. Each task has its own checkmark.","روز شروع هم حساب می‌شود. هر کار تیک جداگانه دارد."),fontSize=13.sp,color=subtle)
                        }
                    }
                }
                if(old==null)Choice(lang.batch,batch){batch=it}
                if(batch)Glass {
                    if(name.trim().length>177)Text(lang.lengthLimit,color=MaterialTheme.colorScheme.error)
                    Row(Modifier.horizontalScroll(rememberScrollState()),horizontalArrangement=Arrangement.spacedBy(8.dp)){
                        Pill(lang.interval,!custom){custom=false}
                        Pill(lang.custom,custom){custom=true}
                    }
                    Row(horizontalArrangement=Arrangement.spacedBy(10.dp)) {
                        Entry(number,lang.count,Modifier.weight(1f),true){number=it.filter(Char::isDigit).take(2)}
                        if(!custom)Entry(interval,lang.minutes,Modifier.weight(1.8f),true){interval=it.filter(Char::isDigit).take(4)}
                    }
                    if(custom){
                        Text(lang.customHelp,fontSize=12.sp,color=subtle)
                        for(start in 1 until n step 3) Row(horizontalArrangement=Arrangement.spacedBy(5.dp)){
                            for(i in start until minOf(start+3,n)) {
                                OutlinedButton(onClick={pick(other(i)){customTimes=customTimes+(i to it)}},modifier=Modifier.weight(1f),contentPadding=PaddingValues(3.dp)) {
                                    Text("${(i+1).digits(lang)} · ${other(i).format(clockFormat).digits(lang)}",fontSize=12.sp)
                                }
                            }
                        }
                    }
                    if(n<2 || times.isEmpty())Text(if(n<2)lang.countLimit else lang.timeLimit,color=MaterialTheme.colorScheme.error)
                    else {
                        val base=name.trim().ifEmpty{lang.task}
                        Text("$base 1  —  $base $n",color=accent)
                        Text(times.take(9).joinToString("   ·   "){it.format(clockFormat).digits(lang)}+(if(n>9)" …" else ""),fontSize=13.sp,color=subtle)
                    }
                }
                Entry(project,lang.optionalProject,Modifier.fillMaxWidth()){project=it.take(100)}
                Row(Modifier.horizontalScroll(rememberScrollState()),horizontalArrangement=Arrangement.spacedBy(8.dp)){
                    lang.tags.forEach{(key,value)-> Pill(value,key==tag){tag=key}}
                }
                if(!consecutive)Choice(lang.repeatWeekly,weekly){weekly=it}
                Choice(lang.hasDeadline,deadline){deadline=it}
                Glass{
                    Text(lang.startReminder,color=accent)
                    listOf(1 to lang.notification,2 to lang.headsUp,4 to lang.playSound).forEach{(mask,text)->
                        Choice(text,alerts and mask != 0){alerts=alerts xor mask}
                    }
                    if(alerts!=0)Text(lang.reminderInfo,color=subtle,fontSize=12.sp)
                }
            }
            Button(onClick={save()},enabled=ok && (!batch || name.trim().length<=177),
                modifier=Modifier.padding(vertical=12.dp).fillMaxWidth().height(52.dp)){
                Text(if(old!=null)lang.saveChanges else if((batch||consecutive) && total>1 && ok)
                    lang.pick("Add $total tasks","ثبت ${total.digits(lang)} کار") else lang.saveTask,fontSize=16.sp)
            }
        }
    }
    if(deleting && old!=null) AlertDialog(onDismissRequest={deleting=false},
        title={Text(if(old.weekly)lang.deleteSeries else lang.deleteTask)},text={Text(old.title)},
        confirmButton={TextButton(onClick={app.save(listOf(old),true)}){Text(lang.delete)}},
        dismissButton={TextButton(onClick={deleting=false}){Text(lang.cancel)}})
}
