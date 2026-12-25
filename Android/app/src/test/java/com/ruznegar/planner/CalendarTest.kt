package com.ruznegar.planner

import org.junit.Test
import org.junit.Assert.*
import java.time.*
import org.json.JSONObject

class CalendarTest {
    @Test fun optionalTimeCopyNamesAndHolidays(){
        val day=solarStart(1405,3).plusDays(13)
        assertTrue(day.holiday().contains("غدیر") && day.holiday().contains("خمینی"))
        assertEquals("عید قربان",solarStart(1406,2).plusDays(26).holiday())
        assertEquals("تعطیلی اعلام‌شده", day.minusDays(1).holiday(day.minusDays(1).toString()))
        val base=Plan(title="Edit_",start=day.atStartOfDay(),untimed=true,alerts=7)
        val batch=base.batch(List(3){LocalTime.MIDNIGHT},listOf("A","B","ج"))
        assertEquals(listOf("Edit_A","Edit_B","Edit_ج"),batch.map{it.title})
        assertTrue(batch.all { it.time=="" && it.alerts==0 })
        assertEquals("00:00",base.copy(untimed=false).time)
        val original=batch.map { it.copy(weekly=true).toggle(day) }
        val copies=original.pasteTo(setOf(day.plusDays(1),day.plusDays(2)))
        assertEquals(9,(original+copies).map{it.id}.distinct().size)
        assertTrue(copies.all { !it.weekly && it.done.isEmpty() })
        assertEquals(Group("Edit_",0,6),Report(copies,day,true).groups.single())
        assertEquals(copies.first(),RowData("task/"+copies.first().id,5,uid(),copies.first().body()).plan())
    }
    @Test fun localDatesAndLabels(){
        val date=LocalDate.of(2025,3,21)
        val local=Plan(title="Edit 1",start=date.atTime(13,5))
        val json=JSONObject(local.body()).put("Start","2025-03-21T13:05:00.0000000+03:30")
        assertEquals(local,RowData("task/"+local.id,5,uid(),json.toString()).plan())
        assertEquals("1 فروردین 1404",date.label(true,Language.English))
        assertEquals("۱ فروردین ۱۴۰۴",date.label(true,Language.Persian))
        assertEquals("1404/01/01",date.formatted(true,Language.English))
        assertEquals("۱۴۰۴/۰۱/۰۱",date.formatted(true,Language.Persian))
        assertEquals("March 21, 2025",date.label(false,Language.English))
    }
    @Test fun journalMergeAndCustomTimes(){
        val times=schedule(LocalTime.of(9,0),3,0,listOf("۱۰:۲۷","۱۴:۴۰"))
        assertEquals(listOf("09:00","10:27","14:40"),times.map{it.format(clockFormat)})
        val p=Plan(title="Edit",start=solarStart(1405,9).atTime(times.first()))
        val one=RowData("task/"+p.id,639001122334455667L,uid(),p.body())
        val deleted=one.copy(stamp=one.stamp+1,source=uid(),body=null)
        val fromPc=readJournal(one.source,"["+one.json()+"]")
        val fromPhone=readJournal(deleted.source,"["+deleted.json()+"]")
        assertEquals(one,fromPc.single())
        assertEquals(deleted,mergeRows(fromPc+fromPhone)[one.id])
        assertEquals(deleted,mergeRows(fromPhone+fromPc)[one.id])
        assertTrue(runCatching{readJournal(deleted.source,"["+one.json()+"]")}.isFailure)
    }
    @Test fun iranianRange(){
        assertEquals(Solar(1403,12,30),LocalDate.parse("2025-03-20").parts())
        assertEquals(Solar(1404,1,1),LocalDate.parse("2025-03-21").parts())
        for(y in 1200..1600) for(m in 1..12) {
            val f=solarStart(y,m)
            assertEquals(Solar(y,m,1),f.parts())
            val last=f.next(true).minusDays(1)
            assertEquals(f,last.first(true))
            assertTrue(last.parts().day in 29..31)
        }
    }
    @Test fun consecutiveTasks(){
        val first=LocalDate.of(2025,3,20)
        val p=Plan(title="Edit",start=first.atTime(23,45),alerts=7,project="A",deadline=true,done=setOf(first))
        val tasks=listOf(p).consecutive("۳".ascii().toInt())
        assertEquals(3,tasks.map{it.id}.distinct().size)
        assertEquals((0L..2L).map{p.start.plusDays(it)},tasks.map{it.start})
        assertTrue(tasks.all{it.title=="Edit" && it.project=="A" && it.alerts==7 && it.deadline && it.done.isEmpty()})
        assertTrue(tasks.at(first.plusDays(7)).isEmpty())
        assertEquals(1,Report(tasks,first,true).total)
        assertEquals(2,Report(tasks,first.plusDays(1),true).total)
        val paired=p.batch(listOf(LocalTime.NOON,LocalTime.of(14,30))).consecutive(3)
        assertEquals(6,paired.map{it.id}.distinct().size)
        assertEquals(listOf("Edit 1","Edit 2"),paired.at(first.plusDays(2)).map{it.title})
        assertTrue(runCatching{listOf(p).consecutive(0)}.isFailure)
        assertTrue(runCatching{listOf(p).consecutive(367)}.isFailure)
        assertTrue(runCatching{listOf(p.copy(weekly=true)).consecutive(2)}.isFailure)
    }
    @Test fun independentBatchAndTotals(){
        val d=solarStart(1403,12)
        val times=schedule(LocalTime.of(9,0),6,45,null)
        assertEquals(LocalTime.of(12,45),times.last())
        assertEquals(LocalTime.of(16,35),parseTime("۱۶:۳۵"))
        assertTrue(schedule(times.first(),2,0,listOf("09:00")).isEmpty())
        assertTrue(schedule(LocalTime.of(23,0),2,60,null).isEmpty())
        val plans=(0L..9L).flatMap { day->
            val date=d.plusDays(day)
            Plan(title="Edit",start=date.atStartOfDay()).batch(times).mapIndexed { i,p->
                if (day<9 || i<2) p.toggle(date) else p
            }
        }
        assertEquals(60,plans.map {it.id}.distinct().size)
        assertEquals(Group("Edit",56,60),Report(plans,d,true).groups.single())
        assertEquals("Edit",groupName("Edit ۳"))
        assertEquals("Edit",groupName("Edit-1"))
        assertEquals("تصویر",groupName("تصویر ٢"))
        assertEquals(0,Report(plans,d.next(true),true).total)
    }
    @Test fun weekly(){
        val day=solarStart(1403,12)
        val plan=Plan(title="کار",start=day.minusDays(7).atStartOfDay(),weekly=true).toggle(day)
        assertEquals(Group("کار",1,5),Report(listOf(plan),day,true).groups.single())
    }
    @Test fun windowsFormat(){
        val date=LocalDate.parse("2026-12-20")
        val plan=Plan(title="تدوین",start=date.atTime(8,15),alerts=7,weekly=true).toggle(date)
        val r=RowData("task/"+plan.id,639001122334455667L,uid(),plan.body())
        val copy=RowData.read(JSONObject(r.json().toString()))
        assertEquals(r,copy)
        assertEquals(plan,copy.plan())
        assertEquals("2026-12-20T08:15:00",JSONObject(plan.body()).getString("Start"))
        val deleted=r.copy(body=null,stamp=r.stamp+1)
        assertTrue(deleted.newer(copy))
        assertNull(RowData.read(JSONObject(deleted.json().toString())).plan())
    }
}
