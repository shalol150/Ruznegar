package com.ruznegar.planner

import android.annotation.SuppressLint
import android.app.*
import android.appwidget.*
import android.content.*
import android.graphics.Color
import android.media.*
import android.os.Build
import android.widget.RemoteViews
import java.time.*

private fun Context.openToday()=PendingIntent.getActivity(this,0,
    Intent(this,MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP),
    PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)

class TodayWidget:AppWidgetProvider(){
    override fun onUpdate(context:Context,manager:AppWidgetManager,ids:IntArray)=update(context)
    companion object {
        fun update(context:Context){
            val manager=AppWidgetManager.getInstance(context)
            val component=ComponentName(context,TodayWidget::class.java)
            if(manager.getAppWidgetIds(component).isEmpty())return
            val store=Store.get(context)
            val lang=Store.language(context)
            val day=LocalDate.now()
            val list=store.plans().at(day,store.order(day))
            val count=list.count{day in it.done}
            val label=lang.pick("Today  ·  ${day.displayDate(store.settings().iranian,lang)}     $count/${list.size}","امروز  ·  ${day.displayDate(store.settings().iranian,lang)}     ${count.digits(lang)}/${list.size.digits(lang)}")
            val lines=list.take(4).joinToString("\n"){
                (if(day in it.done)"✓" else "○")+(if(it.untimed) "" else "   "+it.time.digits(lang))+"   "+it.title.take(30)
            }.ifEmpty{lang.noTasks}
            val views=RemoteViews(context.packageName,if(lang.rtl)R.layout.today_widget_fa else R.layout.today_widget)
            views.setTextViewText(R.id.widgetTitle,label)
            views.setTextViewText(R.id.widgetTasks,lines)
            views.setOnClickPendingIntent(R.id.widgetBody,context.openToday())
            manager.updateAppWidget(component,views)
        }
    }
}

object Alarms {
    const val DUE="com.ruznegar.planner.DUE"
    private fun next(plan:Plan,now:LocalDateTime):LocalDateTime? {
        var day=plan.start.toLocalDate()
        if(plan.weekly && day<now.toLocalDate()){
            val diff=now.toLocalDate().toEpochDay()-day.toEpochDay()
            day=day.plusWeeks(diff/7)
        }
        while(day.atTime(plan.start.toLocalTime())<=now || day in plan.done || day in plan.skipped){
            if(!plan.weekly)return null
            day=day.plusWeeks(1)
        }
        return day.atTime(plan.start.toLocalTime())
    }
    @SuppressLint("ScheduleExactAlarm")
    fun reset(ctx:Context){
        val manager=ctx.getSystemService(AlarmManager::class.java)
        val store=Store.get(ctx)
        val now=LocalDateTime.now()
        val due=store.plans().asSequence().filter{!it.untimed && it.alerts!=0}.mapNotNull{next(it,now)}.minOrNull()
        val intent=Intent(ctx,ReminderReceiver::class.java).setAction(DUE)
            .putExtra("time",due?.toString()).putExtra("profile",store.account)
        val action=PendingIntent.getBroadcast(ctx,21,intent,PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        if(due==null){manager.cancel(action);return}
        val millis=due.atZone(ZoneId.systemDefault()).toInstant().toEpochMilli()
        if(Build.VERSION.SDK_INT<31 || manager.canScheduleExactAlarms()){
            try {manager.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP,millis,action);return}
            catch (_:SecurityException) { /* Exact permission may have changed. */ }
        }
        manager.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP,millis,action)
    }
    @SuppressLint("MissingPermission")
    fun deliver(ctx:Context,intent:Intent){
        val lang=Store.language(ctx)
        val manager=ctx.getSystemService(NotificationManager::class.java)
        val store=Store.get(ctx)
        if(!manager.areNotificationsEnabled() || store.account!=intent.getStringExtra("profile")) return
        val time=LocalDateTime.parse(intent.getStringExtra("time") ?: return)
        val now=LocalDateTime.now()
        // An inexact alarm can arrive late. Deliver other due tasks from this interval too.
        if(time<now.minusDays(1))return
        for(day in listOf(time.toLocalDate(),now.toLocalDate()).distinct()) {
            for(p in store.plans().at(day)){
                val occurrence=day.atTime(p.start.toLocalTime())
                if(p.untimed || p.alerts==0 || day in p.done || occurrence<time || occurrence>now.plusSeconds(1))continue
                val heads=p.alerts and 2!=0
                val sound=p.alerts and 4!=0
                val id="reminder-$heads-$sound"
                val title=(if(heads)lang.popup else lang.reminder) + if(sound)lang.soundChannel else lang.silentChannel
                val channel=NotificationChannel(id,title,if(heads)NotificationManager.IMPORTANCE_HIGH else NotificationManager.IMPORTANCE_DEFAULT)
                if(!sound)channel.setSound(null,null)
                else channel.setSound(RingtoneManager.getDefaultUri(RingtoneManager.TYPE_NOTIFICATION),
                    AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_NOTIFICATION_EVENT).build())
                manager.createNotificationChannel(channel)
                val note=Notification.Builder(ctx,id).setSmallIcon(R.drawable.ic_reminder)
                    .setContentTitle(p.title).setContentText(p.time.digits(lang)+"  ·  "+(lang.tags[p.tag]?:p.tag)).setAutoCancel(true)
                    .setColor(Color.rgb(41,143,167)).setContentIntent(ctx.openToday()).setVisibility(Notification.VISIBILITY_PRIVATE).build()
                manager.notify(p.id,1,note)
            }
        }
    }
}
class ReminderReceiver:BroadcastReceiver(){
    override fun onReceive(context:Context,intent:Intent){
        if(intent.action==Alarms.DUE)Alarms.deliver(context,intent)
        Alarms.reset(context)
        TodayWidget.update(context)
    }
}
