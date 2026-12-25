package com.ruznegar.planner

import androidx.compose.foundation.*
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.*
import androidx.compose.foundation.shape.*
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.*
import androidx.compose.ui.draw.clip
import androidx.compose.ui.semantics.*
import androidx.compose.ui.graphics.*
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.text.font.*
import androidx.compose.ui.text.style.*
import androidx.compose.ui.unit.*
import java.time.*
import kotlin.math.roundToInt

val PersianFont=FontFamily(Font(R.font.vazirmatn_bold,FontWeight.Bold))
val ThemeChoice.holidayPalette get() = if(light)
    listOf(Color(0xFFAD2943),Color(0xFF985000),Color(0xFF006A60),Color(0xFF6741AB),Color(0xFF165BA6))
    else listOf(Color(0xFFFF939D),Color(0xFFFFCB70),Color(0xFF58DCCD),Color(0xFFBFA7FF),Color(0xFF86C5FF))

@Composable fun MonthLine(day:LocalDate,ir:Boolean,lang:Language,onChange:(LocalDate)->Unit){
    Row(Modifier.fillMaxWidth(),verticalAlignment=Alignment.CenterVertically){
        Glyph(if(lang.rtl)Icons.Default.KeyboardArrowRight else Icons.Default.KeyboardArrowLeft,lang.previousMonth){
            val prev=day.first(ir).minusDays(1)
            if(prev.valid() && prev.first(ir).valid()) onChange(prev.first(ir))
        }
        Text(day.monthName(ir,lang),fontFamily=if(ir) PersianFont else null,color=ink,modifier=Modifier.weight(1f),fontSize=18.sp,textAlign=TextAlign.Center,fontWeight=FontWeight.Bold)
        Glyph(if(lang.rtl)Icons.Default.KeyboardArrowLeft else Icons.Default.KeyboardArrowRight,lang.nextMonth){
            val next=day.next(ir)
            if(next.valid() && next.year<2222)onChange(next)
        }
    }
}

@Composable fun DateGrid(day:LocalDate,ir:Boolean,plans:List<Plan>,full:Boolean,lang:Language,theme:ThemeChoice=ThemeChoice(),
    selection:Set<LocalDate>?=null,onChange:(LocalDate)->Unit){
    val holidayInk=theme.holidayPalette[theme.holidayColor]
    val today=LocalDate.now()
    val list=if(full)day.monthDays(ir) else List(7){day.week().plusDays(it.toLong())}
    val blanks=list.first().weekIndex()
    val n=(list.size+blanks+6)/7
    val marks=remember(list.first(),ir,full,plans) {list.map{d->plans.any{it.on(d)}}}
    Column(verticalArrangement=Arrangement.spacedBy(3.dp)) {
        Row(Modifier.fillMaxWidth()) {
            lang.days.forEachIndexed { i,s -> Text(s.take(if(lang.rtl)1 else 3),modifier=Modifier.weight(1f),textAlign=TextAlign.Center,
                color=if(i==6)holidayInk else subtle,fontSize=12.sp) }
        }
        repeat(n){ r->
            Row(Modifier.fillMaxWidth(),horizontalArrangement=Arrangement.spacedBy(2.dp)){
                repeat(7){c->
                    val ix=r*7+c-blanks
                    val d=list.getOrNull(ix)
                    val selected=d!=null && (selection?.contains(d) ?: (d==day))
                    val holiday=d?.holiday(theme.extraHolidays).orEmpty()
                    val color=if(selected)MaterialTheme.colorScheme.onPrimary else if(holiday.isNotEmpty())holidayInk else ink
                    val shape=RoundedCornerShape(15.dp)
                    Column(Modifier.weight(1f).height(if(full)48.dp else 52.dp).clip(shape)
                        .background(if(selected)accent else if(holiday.isNotEmpty())holidayInk.copy(.15f) else Color.Transparent)
                        .then(if(holiday.isNotEmpty())Modifier.semantics { stateDescription=holiday } else Modifier)
                        .then(when {
                            selected && holiday.isNotEmpty() -> Modifier.border(2.dp,holidayInk,shape)
                            !selected && d==today -> Modifier.border(1.dp,accent,shape)
                            else -> Modifier
                        })
                        .clickable(enabled=d?.valid()==true){ d?.let(onChange) },horizontalAlignment=Alignment.CenterHorizontally,
                        verticalArrangement=Arrangement.Center) {
                        if(d!=null && d.valid()){
                            Text((if(ir)d.parts().day else d.dayOfMonth).digits(lang),color=color,fontSize=15.sp,fontWeight=FontWeight.Bold)
                            if(marks[ix]) Box(Modifier.size(4.dp).background(if(selected)color else accent,CircleShape))
                        }
                    }
                }
            }
        }
    }
}

@Composable fun ProgressDial(done:Int,total:Int,lang:Language,size:Int=68) {
    val progress=if(total==0)0f else done.toFloat()/total
    val track=ink.copy(.10f)
    val color=accent
    Box(Modifier.size(size.dp),contentAlignment=Alignment.Center){
        Canvas(Modifier.fillMaxSize().padding(4.dp)){
            val stroke=Stroke(width=5.dp.toPx(),cap=StrokeCap.Round)
            drawCircle(track,style=stroke)
            if(progress>0f) drawArc(color,-90f,360f*progress,false,style=stroke)
        }
        Text((progress*100).roundToInt().digits(lang)+lang.percent,color=color,fontSize=16.sp,fontWeight=FontWeight.Bold)
    }
}

@Composable fun Agenda(app:MainActivity) {
    val lang=app.lang
    val day=app.active
    val ir=app.style.iranian
    val full=app.page==1
    val order=app.dayOrders[day.toString()].orEmpty()
    val tasks=remember(day,app.plans,order){app.plans.at(day,order)}
    val completed=tasks.count {day in it.done}
    val listState=rememberLazyListState()
    LaunchedEffect(day,full){listState.scrollToItem(0)}
    LazyColumn(Modifier.fillMaxSize(),state=listState,verticalArrangement=Arrangement.spacedBy(12.dp),
        contentPadding=PaddingValues(bottom=10.dp)){
        item {
            Glass(padding=14) {
                if(full) MonthLine(day,ir,lang){app.active=it}
                else Row(verticalAlignment=Alignment.CenterVertically) {
                    Column(Modifier.weight(1f)){
                        Text(lang.days[day.weekIndex()] + if(day==app.today)lang.todayLabel else "",color=accent,fontSize=14.sp)
                        Text(day.displayDate(ir,lang),fontFamily=if(ir) PersianFont else null,fontSize=24.sp,fontWeight=FontWeight.Bold,color=ink)
                        if(app.style.mode==0)Text(day.label(false,lang),color=subtle,fontSize=13.sp)
                    }
                    ProgressDial(completed,tasks.size,lang)
                }
                DateGrid(day,ir,app.plans,full,lang,app.style){app.active=it}
                val holiday=day.holiday(app.style.extraHolidays)
                if(holiday.isNotEmpty()) Text(holiday,fontFamily=PersianFont,fontSize=14.sp,color=app.style.holidayPalette[app.style.holidayColor])
                if(!full) Row(Modifier.fillMaxWidth(),verticalAlignment=Alignment.CenterVertically) {
                    TextButton(onClick={day.minusWeeks(1).takeIf{it.valid()}?.let{app.active=it}}){ Text(lang.previousWeek) }
                    Spacer(Modifier.weight(1f))
                    TextButton(onClick={day.plusWeeks(1).takeIf{it.valid()}?.let{app.active=it}}){ Text(lang.nextWeek) }
                }
            }
        }
        item {
            Row(Modifier.padding(top=4.dp,start=4.dp,end=4.dp),verticalAlignment=Alignment.CenterVertically){
                Headline(if(full)day.displayDate(ir,lang) else lang.dayTasks,Modifier.weight(1f))
                if(tasks.isNotEmpty()) Text(lang.pick("$completed of ${tasks.size} done","${completed.digits(lang)} از ${tasks.size.digits(lang)} انجام شده"),color=accent,fontSize=13.sp)
            }
        }
        if(tasks.isNotEmpty() || app.copied.isNotEmpty()) item { CopyActions(app,tasks) }
        if(tasks.isEmpty()) item {
            Glass(padding=21) {
                Column(Modifier.fillMaxWidth().padding(vertical=10.dp),horizontalAlignment=Alignment.CenterHorizontally,verticalArrangement=Arrangement.spacedBy(10.dp)){
                    Box(Modifier.size(58.dp).background(accent.copy(.14f),CircleShape),contentAlignment=Alignment.Center){
                        Icon(Icons.Default.DateRange,null,Modifier.size(27.dp),tint=accent)
                    }
                    Text(lang.emptyDay,fontWeight=FontWeight.Medium,color=ink,fontSize=16.sp)
                    Button(onClick={app.adding=true}){Text(lang.addTask)}
                }
            }
        }
        itemsIndexed(tasks,key={_,task->task.id}) { index,p->
            val done=day in p.done
            Glass(padding=0) {
                Row(Modifier.fillMaxWidth().clickable {app.editor=p}.padding(start=4.dp,end=if(tasks.size>1)4.dp else 15.dp,top=6.dp,bottom=6.dp),
                    verticalAlignment=Alignment.CenterVertically){
                    IconButton(onClick={app.toggle(p)},modifier=Modifier.semantics {
                        contentDescription=(if(done)lang.reopen else lang.complete)+p.title
                    }) {
                        Box(Modifier.size(24.dp).background(if(done)accent else Color.Transparent,CircleShape)
                            .border(1.5.dp,if(done)accent else subtle,CircleShape),contentAlignment=Alignment.Center){
                            if(done)Icon(Icons.Default.Check,null,Modifier.size(16.dp),tint=MaterialTheme.colorScheme.onPrimary)
                            else androidx.compose.foundation.Canvas(Modifier.size(1.dp)){}
                        }
                    }
                    Column(Modifier.weight(1f).padding(horizontal=5.dp)) {
                        Text(p.title,color=if(done)subtle else ink,fontSize=16.sp,fontWeight=FontWeight.SemiBold,maxLines=2,
                            overflow=TextOverflow.Ellipsis,textDecoration=if(done)TextDecoration.LineThrough else null)
                        Text(listOfNotNull(lang.tags[p.tag]?:p.tag,p.project.ifBlank{null},if(p.weekly)lang.weekly else null,
                            if(p.deadline)lang.deadline else null).joinToString(" · "),color=subtle,fontSize=12.sp,maxLines=1,overflow=TextOverflow.Ellipsis)
                    }
                    if(p.alerts!=0) Icon(Icons.Default.Notifications,lang.reminder,Modifier.padding(end=7.dp).size(16.dp),tint=subtle)
                    if(!p.untimed)Text(p.time.digits(lang),fontSize=15.sp,fontWeight=FontWeight.Medium,color=if(done)subtle else accent)
                    if(tasks.size>1) Column {
                        for(delta in listOf(-1,1)) {
                            val enabled=index+delta in tasks.indices
                            val action=if(delta<0)lang.pick("Move up","انتقال به بالا") else lang.pick("Move down","انتقال به پایین")
                            Box(Modifier.width(44.dp).height(34.dp).clip(CircleShape)
                                .clickable(enabled=enabled,onClickLabel=action){app.moveTask(day,p,delta)},
                                contentAlignment=Alignment.Center){
                                Icon(if(delta<0) Icons.Default.KeyboardArrowUp else Icons.Default.KeyboardArrowDown,
                                    "$action · ${p.title}",Modifier.size(21.dp),tint=if(enabled)subtle else subtle.copy(.22f))
                            }
                        }
                    }
                }
            }
        }
    }
}

@Composable fun SearchPlans(app:MainActivity){
    val lang=app.lang
    var query by remember { mutableStateOf("") }
    val results=app.plans.filter {it.title.contains(query.trim(),true)||it.project.contains(query.trim(),true)}.sortedByDescending{it.start}
    Column{
        OutlinedTextField(query,{query=it},Modifier.fillMaxWidth(),label={Text(lang.titleOrProject)},singleLine=true,shape=RoundedCornerShape(18.dp))
        LazyColumn(verticalArrangement=Arrangement.spacedBy(10.dp),contentPadding=PaddingValues(vertical=14.dp)) {
            if(results.isEmpty())item {Text(lang.noResults,color=subtle)}
            items(results,key={it.id}){p->
                Glass(Modifier.clickable{app.active=p.start.toLocalDate();app.page=1}){
                    Text(p.title,color=ink,fontWeight=FontWeight.Bold)
                    Text(p.start.toLocalDate().displayDate(app.style.iranian,lang)+(if(p.untimed) "" else "  ·  "+p.time.digits(lang)),fontFamily=if(app.style.iranian) PersianFont else null,color=subtle)
                }
            }
        }
    }
}
