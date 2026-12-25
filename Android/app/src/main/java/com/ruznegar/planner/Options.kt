package com.ruznegar.planner

import android.app.AlarmManager
import android.app.NotificationManager
import android.os.Build
import androidx.activity.compose.*
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.compose.ui.*
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.*
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.*
import kotlinx.coroutines.*
import java.time.*

@Composable fun Preferences(app:MainActivity){
    val lang=app.lang
    val presets=remember(lang){palettes(lang)}
    val theme=app.style
    var signingOut by remember { mutableStateOf(false) }
    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(bottom=12.dp),
        verticalArrangement=Arrangement.spacedBy(14.dp)){
        Glass {
            Row(Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
                verticalAlignment=Alignment.CenterVertically,horizontalArrangement=Arrangement.spacedBy(10.dp)) {
                Text(lang.language, color=ink, fontWeight=FontWeight.Bold)
                Pill("English",!lang.rtl){app.switchLanguage(Language.English)}
                Pill("فارسی",lang.rtl){app.switchLanguage(Language.Persian)}
            }
        }
        Glass {
            Headline(if(app.email.isBlank()) lang.guest else lang.account)
            if(app.email.isNotBlank())Text(app.email,color=accent)
            Text(if(app.email.isBlank()) lang.guestInfo
                else lang.syncInfo,color=subtle,fontSize=13.sp)
            if(app.cloud.status.isNotEmpty()) Text(app.cloud.status,color=accent,fontSize=13.sp)
            Row(verticalAlignment=Alignment.CenterVertically){
                Button(onClick={app.cloud.authorize(true)},enabled=!app.cloud.busy,modifier=Modifier.weight(1f)){
                    Text(if(app.cloud.busy)lang.connecting else if(app.email.isEmpty())lang.connect else lang.sync)
                }
                if(app.email.isNotBlank())TextButton(onClick={signingOut=true},enabled=!app.cloud.busy){Text(lang.signOut)}
            }
        }
        Glass {
            Headline(lang.appearance)
            Row(Modifier.horizontalScroll(rememberScrollState()),horizontalArrangement=Arrangement.spacedBy(7.dp)){
                listOf(lang.dual,lang.persian,lang.gregorian).forEachIndexed{i,name->
                    Pill(name,theme.mode==i){app.theme(theme.copy(mode=i))}
                }
            }
            Choice(lang.lightMode,theme.light){app.theme(theme.copy(light=it))}
            Text(lang.accentColor,color=subtle,fontSize=13.sp)
            Row(Modifier.fillMaxWidth(),horizontalArrangement=Arrangement.spacedBy(12.dp)){
                (if(theme.light)deepHues else hues).forEachIndexed{i,c->
                    Box(Modifier.size(44.dp).clip(CircleShape).border(if(theme.accent==i)2.dp else 0.dp,
                        if(theme.accent==i)ink else Color.Transparent,CircleShape).clickable{app.theme(theme.copy(accent=i))}.padding(5.dp)
                        .background(c,CircleShape))
                }
            }
            Text(lang.pick("Iran holiday color","رنگ تعطیلات ایران"),color=subtle,fontSize=13.sp)
            Row(Modifier.fillMaxWidth(),horizontalArrangement=Arrangement.spacedBy(5.dp)){
                theme.holidayPalette.forEachIndexed{i,c->
                    Box(Modifier.size(44.dp).clip(CircleShape).border(if(theme.holidayColor==i)2.dp else 0.dp,
                        if(theme.holidayColor==i)ink else Color.Transparent,CircleShape)
                        .clickable{app.theme(theme.copy(holidayColor=i))}.padding(5.dp).background(c,CircleShape))
                }
            }
            val extras=theme.extraHolidays.split(',').filter { it.isNotBlank() }.toSet()
            val key=app.active.toString()
            Choice(lang.pick("Extra holiday on ","تعطیلی اعلام‌شده در ")+app.active.displayDate(theme.iranian,lang),key in extras){
                app.theme(theme.copy(extraHolidays=(if(it)extras+key else extras-key).sorted().joinToString(",")))
            }
            Text(lang.background,color=subtle,fontSize=13.sp)
            for(row in presets.entries.chunked(3)){
                Row(horizontalArrangement=Arrangement.spacedBy(8.dp)){
                    for((key,p) in row){
                        val shape=RoundedCornerShape(14.dp)
                        Box(Modifier.weight(1f).height(50.dp).clip(shape).background(Brush.linearGradient(listOf(Color(p.glow),Color(p.night))))
                            .border(2.dp,if(theme.preset==key)accent else Color.Transparent,shape)
                            .clickable{app.theme(theme.copy(preset=key))},contentAlignment=Alignment.Center){
                            Text(p.name,color=Color.White,fontSize=13.sp)
                        }
                    }
                }
            }
            if(app.photo!=null)Pill(lang.pcPhoto,theme.preset.isEmpty()){app.theme(theme.copy(preset=""))}
        }
        Glass{
            Headline(lang.reminders)
            var disabled by remember{mutableStateOf(false)}
            var exact by remember{mutableStateOf(false)}
            LifecycleResumeEffect(Unit){
                disabled=!app.getSystemService(NotificationManager::class.java).areNotificationsEnabled()
                exact=Build.VERSION.SDK_INT<31 || app.getSystemService(AlarmManager::class.java).canScheduleExactAlarms()
                onPauseOrDispose {}
            }
            Text(when{
                disabled -> lang.notificationsDisabled
                !exact -> lang.delayed
                else -> lang.exactEnabled
            },color=subtle,fontSize=13.sp)
            OutlinedButton(onClick={app.exactSettings()}){Text(if(!exact)lang.allowAlarms else lang.notificationSettings)}
        }
        AppUpdates(app)
    }
    if(signingOut) AlertDialog(onDismissRequest={signingOut=false},title={Text(lang.signOutTitle)},
        text={Text(lang.signOutInfo)},
        confirmButton={TextButton(onClick={signingOut=false;app.cloud.logout()}){Text(lang.signOut)}},
        dismissButton={TextButton(onClick={signingOut=false}){Text(lang.cancel)}})
}

@Composable fun Reports(app:MainActivity) {
    val lang=app.lang
    var ir by rememberSaveable {mutableStateOf(app.style.iranian)}
    var month by rememberSaveable {mutableStateOf(app.active)}
    var include by rememberSaveable {mutableStateOf(true)}
    var saving by remember {mutableStateOf(false)}
    val report=remember(month,ir,app.plans){Report(app.plans,month,ir,lang)}
    val scope=rememberCoroutineScope()
    var snapshot by rememberSaveable {mutableStateOf(false)}
    fun save(uri:android.net.Uri?,pdf:Boolean){
        if(!snapshot)return
        val pending=report to include
        snapshot=false
        if(uri==null)return
        saving=true
        scope.launch{
            try{
                withContext(Dispatchers.IO){
                    requireNotNull(app.contentResolver.openOutputStream(uri,"wt")).use{
                        if(pdf)pending.first.pdf(it,pending.second) else it.write(pending.first.csv(pending.second).toByteArray())
                    }
                }
                app.message(lang.reportSaved)
            }catch(_:Exception){app.message(lang.exportFailed)}
            finally{saving=false}
        }
    }
    val pdf=rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/pdf")){ save(it,true) }
    val csv=rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("text/csv")){ save(it,false) }
    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState()),verticalArrangement=Arrangement.spacedBy(12.dp)){
        Glass{
            Row(Modifier.horizontalScroll(rememberScrollState()),horizontalArrangement=Arrangement.spacedBy(10.dp)){
                Pill(lang.persian,ir){ir=true}
                Pill(lang.gregorian,!ir){ir=false}
                TextButton(onClick={month=app.today}){Text(lang.currentMonth)}
            }
            MonthLine(month,ir,lang){month=it}
            Row(verticalAlignment=Alignment.CenterVertically,horizontalArrangement=Arrangement.spacedBy(18.dp)){
                ProgressDial(report.done,report.total,lang)
                Column{
                    Headline(lang.pick("${report.done} completed","${report.done.digits(lang)} کار انجام شده"))
                    Text(lang.pick("${report.total-report.done} remaining out of ${report.total}","${(report.total-report.done).digits(lang)} باقی‌مانده از ${report.total.digits(lang)} کار"),color=subtle,fontSize=13.sp)
                }
            }
        }
        Glass{
            Text(lang.groupInfo,fontSize=13.sp,color=subtle)
            if(report.total==0)Text(lang.noMonthTasks,color=ink)
            for(group in report.groups){
                Row(verticalAlignment=Alignment.CenterVertically){
                    Text(group.name,Modifier.weight(1f),fontWeight=FontWeight.Bold,color=ink)
                    Text(lang.pick("${group.done} of ${group.total}","${group.done.digits(lang)} از ${group.total.digits(lang)}"),color=accent)
                }
                LinearProgressIndicator(progress={group.done.toFloat()/group.total},modifier=Modifier.fillMaxWidth(),
                    color=accent,trackColor=ink.copy(.1f))
            }
        }
        Glass {
            Choice(lang.details,include){include=it}
            val base="Ruznegar-"+report.period.replace(" ","-")
            Row(horizontalArrangement=Arrangement.spacedBy(10.dp)){
                Button(onClick={snapshot=true;pdf.launch("$base.pdf")},Modifier.weight(1f),enabled=!saving){Text(lang.savePdf)}
                OutlinedButton(onClick={snapshot=true;csv.launch("$base.csv")},Modifier.weight(1f),enabled=!saving){Text(lang.saveCsv)}
            }
        }
    }
}
