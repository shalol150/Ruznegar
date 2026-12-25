package com.ruznegar.planner

import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.*
import androidx.compose.material3.*
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Delete
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.unit.*
import java.time.LocalDate

@Composable fun CopyActions(app:MainActivity, tasks:List<Plan>) {
    val lang=app.lang
    val ir=app.style.iranian
    val day=app.active
    var copying by remember(day) { mutableStateOf(false) }
    var deleting by remember(day) { mutableStateOf(false) }
    var confirm by remember(day) { mutableStateOf<Set<String>>(emptySet()) }
    val delete=lang.pick("Delete tasks","حذف کارها")
    var pasting by remember { mutableStateOf(false) }
    val copy=lang.pick("Copy tasks","کپی کارها")
    val paste=lang.pick("Paste","چسباندن")
    Row(Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),horizontalArrangement=Arrangement.spacedBy(8.dp),verticalAlignment=Alignment.CenterVertically){
        if(tasks.isNotEmpty()) OutlinedButton(onClick={copying=true}) { Text(copy) }
        if(app.copied.isNotEmpty()) FilledTonalButton(onClick={pasting=true}) {
            Text("$paste (${app.copied.size.digits(lang)})")
        }
        if(tasks.isNotEmpty()) IconButton(onClick={deleting=true}) {
            Icon(Icons.Default.Delete,delete,tint=subtle)
        }
    }
    if(deleting || copying){
        var selected by remember(tasks,deleting){mutableStateOf(if(deleting) emptySet() else tasks.toSet())}
        fun close(){copying=false;deleting=false}
        AlertDialog(onDismissRequest={close()},title={Text(if(deleting)delete else copy)},
            text={
                Column {
                    if(deleting) Text(day.displayDate(ir,lang),fontFamily=if(ir)PersianFont else null)
                    val all=selected.size==tasks.size
                    Row(Modifier.fillMaxWidth().clickable { selected=if(all)emptySet() else tasks.toSet() },
                        verticalAlignment=Alignment.CenterVertically) {
                        Checkbox(all,null,Modifier.padding(12.dp))
                        Text(lang.pick("Select all","انتخاب همه"))
                    }
                    LazyColumn(Modifier.heightIn(max=320.dp)){
                        items(tasks,key={it.id}){p->
                            Row(Modifier.fillMaxWidth().clickable {
                                selected=if(p in selected)selected-p else selected+p
                            }, verticalAlignment=Alignment.CenterVertically) {
                                Checkbox(p in selected,null,Modifier.padding(12.dp))
                                Text((p.time.digits(lang)+"   "+p.title).trim())
                            }
                        }
                    }
                }
            },
            confirmButton={TextButton(enabled=selected.isNotEmpty() && (deleting || selected.size<=MAX_TASKS),onClick={
                if(deleting)confirm=selected.map { it.id }.toSet() else {
                app.copied=tasks.filter { it in selected }
                app.message(lang.pick("Copied. Choose a day and tap Paste.","کپی شد. روز مقصد رو انتخاب کن و چسباندن رو بزن."))
                }
                close()
            }){Text((if(deleting)lang.delete else lang.pick("Copy","کپی"))+" (${selected.size.digits(lang)})")}},
            dismissButton={TextButton(onClick={close()}){Text(lang.cancel)}})
    }
    if(confirm.isNotEmpty()){
        val count=confirm.size.digits(lang)
        AlertDialog(onDismissRequest={confirm=emptySet()},
            title={Text(lang.pick("Delete $count tasks?","حذف $count کار؟"))},
            text={Text(day.displayDate(ir,lang)+"\n"+lang.pick(
                "Weekly tasks will be removed from this date only. This cannot be undone.",
                "کارهای هفتگی فقط از همین روز حذف می‌شوند. این کار قابل بازگشت نیست."))},
            confirmButton={TextButton(onClick={app.deleteDay(day,confirm);confirm=emptySet()}){
                Text(lang.delete,color=MaterialTheme.colorScheme.error)
            }},
            dismissButton={TextButton(onClick={confirm=emptySet()}){Text(lang.cancel)}})
    }
    if(pasting && app.copied.isNotEmpty()){
        var month by remember { mutableStateOf(app.active) }
        var dates by remember { mutableStateOf(setOf(app.active)) }
        val total=dates.size*app.copied.size
        AlertDialog(onDismissRequest={pasting=false},
            title={Text(lang.pick("Paste on selected days","چسباندن در روزهای انتخابی"))},
            text={
                Column(Modifier.verticalScroll(rememberScrollState())){
                    Text(lang.pick("Each copy starts unchecked and won't repeat.","هر کپی بدون تیک و بدون تکرار هفتگی ثبت می‌شود."),fontSize=13.sp)
                    MonthLine(month,ir,lang){month=it}
                    DateGrid(month,ir,emptyList(),true,lang,app.style,dates){ d:LocalDate ->
                        dates=if(d in dates)dates-d else dates+d
                    }
                    if(total>MAX_TASKS)Text(lang.pick("Up to 1,000 tasks at once.","حداکثر ۱۰۰۰ کار در هر نوبت"),color=MaterialTheme.colorScheme.error)
                    else Text(dates.sorted().joinToString(" · "){it.displayDate(ir,lang)},fontSize=13.sp,fontFamily=if(ir)PersianFont else null)
                }
            },
            confirmButton={TextButton(enabled=total in 1..MAX_TASKS,onClick={
                app.save(app.copied.pasteTo(dates))
                app.active=dates.min()
                pasting=false
            }){Text("$paste (${total.digits(lang)})")}},
            dismissButton={TextButton(onClick={pasting=false}){Text(lang.cancel)}})
    }
}
