package com.ruznegar.planner

import android.graphics.pdf.PdfRenderer
import android.os.ParcelFileDescriptor
import androidx.compose.ui.test.*
import androidx.compose.ui.test.junit4.createAndroidComposeRule
import org.junit.Assert.*
import org.junit.Rule
import org.junit.Test
import java.io.File
import java.time.LocalDate

class PlannerTest {
    @get:Rule val ui=createAndroidComposeRule<MainActivity>()
    @Test fun englishFirstAndPersianAfterRestart(){
        val original=ui.activity.style
        assertEquals(Language.English,ui.activity.lang)
        ui.onNodeWithText("Settings").performClick()
        ui.onNodeWithText("Language").assertExists()
        ui.onNodeWithText("فارسی").performClick()
        ui.waitUntil(8000L){ui.onAllNodesWithText("زبان").fetchSemanticsNodes().isNotEmpty()}
        ui.activityRule.scenario.recreate()
        ui.onNodeWithText("زبان").assertExists()
        assertEquals(Language.Persian,ui.activity.lang)
        assertEquals(original,ui.activity.style)
        ui.onNodeWithText("English").performClick()
        ui.waitUntil(8000L){ui.onAllNodesWithText("Language").fetchSemanticsNodes().isNotEmpty()}
        assertEquals(Language.English,ui.activity.lang)
        assertEquals(original,ui.activity.style)
    }

    @Test fun windowsToPhoneAndBack(){
        val store=ui.activity.store
        check(store.account=="guest" && store.plans().isEmpty())
        val profile=uid()
        val pc=uid()
        val date=LocalDate.of(2026,12,21)
        val p=Plan(title="Edit 1",start=date.atTime(12,30),project="Windows",alerts=7,weekly=true)
        val fromPc=RowData("task/"+p.id,639001122334455667L,pc,p.body())
        val entries=mutableMapOf(("ruz-v1-journal-"+pc) to ("["+fromPc.json()+"]"))
        val drive=object:JournalDrive {
            override fun list()=entries.map{(key,data)->Remote(key,key,data.hashCode().toString())}
            override fun read(entry:Remote)=entries.getValue(entry.id).toByteArray()
            override fun write(name:String,existing:String?,data:String){
                assertEquals("ruz-v1-journal-"+store.device,name)
                assertEquals(if(name in entries)name else null,existing)
                entries[name]=data
            }
        }
        val session=SyncSession()
        fun sync()=session.sync(store,profile,drive,ui.activity.cacheDir)
        sync()
        assertTrue(store.plans().isEmpty())
        assertEquals(listOf(p),store.plans(profile))
        try {
            store.select(profile)
            store.save(listOf(p.toggle(date)))
            sync()
            val phoneJournal=entries.getValue("ruz-v1-journal-"+store.device)
            val reply=readJournal(store.device,phoneJournal).single()
            assertEquals(p.toggle(date),reply.plan())
            entries["ruz-v1-journal-"+pc]="["+fromPc.copy(stamp=reply.stamp+1,body=null).json()+"]"
            sync()
            assertTrue(store.plans(profile).isEmpty())
            sync()
            assertTrue(store.plans(profile).isEmpty())
        } finally {
            store.select()
            store.writableDatabase.delete("journal","profile=?",arrayOf(profile))
        }
    }
    @Test fun notificationSkipsCompleted(){
        val ctx=ui.activity
        val store=ctx.store
        check(store.account=="guest" && store.plans().isEmpty())
        val notifications=ctx.getSystemService(android.app.NotificationManager::class.java)
        org.junit.Assume.assumeTrue(notifications.areNotificationsEnabled())
        val t=java.time.LocalDateTime.now().withNano(0)
        val task=Plan(title="یادآور آزمایشی",start=t,alerts=1)
        val done=task.copy(id=uid()).toggle(t.toLocalDate())
        try {
            store.save(listOf(task,done))
            val intent=android.content.Intent(Alarms.DUE)
                .putExtra("time",t.toString()).putExtra("profile",store.account)
            ReminderReceiver().onReceive(ctx,intent)
            ui.waitUntil(5000L){ notifications.activeNotifications.any{it.tag==task.id} }
            assertFalse(notifications.activeNotifications.any{it.tag==done.id})
        } finally {
            notifications.cancel(task.id,1)
            notifications.cancel(done.id,1)
            store.save(listOf(task,done),true)
        }
    }

    @Test fun orderAndBulkDelete() {
        val store=ui.activity.store
        check(store.account=="guest" && store.plans().isEmpty())
        val day=solarStart(1405,10)
        val weekly=Plan(title="Weekly",start=day.atStartOfDay(),untimed=true,weekly=true)
        val other=Plan(title="Other",start=day.atStartOfDay(),untimed=true)
        val tomorrow=Plan(title="Tomorrow",start=day.plusDays(1).atStartOfDay())
        try {
            ui.runOnIdle {
                ui.activity.active=day
                ui.activity.save(listOf(weekly,other,tomorrow))
            }
            ui.onNodeWithContentDescription("Move down · Weekly").performScrollTo().performClick()
            ui.waitForIdle()
            assertEquals(listOf(other.id,weekly.id),store.order(day))
            ui.activityRule.scenario.recreate()
            ui.waitForIdle()
            assertEquals(other,ui.activity.plans.at(day,ui.activity.dayOrders.getValue(day.toString())).first())
            ui.onNodeWithContentDescription("Delete tasks").performScrollTo().performClick()
            ui.onNodeWithText("Delete (0)").assertIsNotEnabled()
            ui.onNodeWithText("Select all").performClick()
            ui.onNodeWithText("Delete (2)").performClick()
            ui.onNodeWithText("Cancel").performClick()
            ui.waitForIdle()
            assertEquals(2,store.plans().at(day).size)
            ui.onNodeWithContentDescription("Delete tasks").performClick()
            ui.onNode(hasText("Weekly") and hasAnyAncestor(isDialog())).performClick()
            ui.onNodeWithText("Delete (1)").performClick()
            ui.onNode(hasText("Delete") and hasAnyAncestor(isDialog())).performClick()
            ui.waitForIdle()
            assertEquals(listOf(other),store.plans().at(day))
            assertEquals(weekly.id,store.plans().at(day.plusWeeks(1)).single().id)
            ui.onNodeWithContentDescription("Delete tasks").performClick()
            ui.onNodeWithText("Select all").performClick()
            ui.onNodeWithText("Delete (1)").performClick()
            ui.onNode(hasText("Delete") and hasAnyAncestor(isDialog())).performClick()
            ui.waitForIdle()
            assertTrue(store.plans().at(day).isEmpty())
            assertEquals(listOf(tomorrow),store.plans().at(day.plusDays(1)))
        } finally { store.save(store.plans(),true) }
    }
    @Test fun customUntimedAndPaste(){
        val store=ui.activity.store
        check(store.account=="guest" && store.plans().isEmpty())
        val day=solarStart(1405,3).plusDays(13)
        ui.runOnIdle { ui.activity.active=day }
        try {
            ui.onNodeWithText("غدیر",substring=true).assertExists()
            ui.onNodeWithContentDescription("Add task").performClick()
            ui.onAllNodes(hasSetTextAction()).onFirst().performTextInput("Edit_")
            ui.onNodeWithText("No time").performScrollTo().performClick()
            ui.onNodeWithText("Create a batch").performScrollTo().performClick()
            ui.onNodeWithText("Custom suffixes").performScrollTo().performClick()
            ui.onNodeWithText("Suffixes • commas or new lines").performScrollTo().performTextInput("A,B,C,D,E,F")
            ui.onNodeWithText("Add 6 tasks").assertIsEnabled().performClick()
            ui.waitForIdle()
            assertTrue(store.plans().all {it.untimed && it.time.isEmpty() && it.alerts==0})
            ui.onNodeWithText("Copy tasks").performScrollTo().performClick()
            ui.onNode(hasText("Edit_A") and hasAnyAncestor(isDialog())).performClick()
            ui.onNodeWithText("Copy (5)").performClick()
            ui.runOnIdle { ui.activity.active=day.plusDays(1) }
            ui.onNodeWithText("Paste (5)").performScrollTo().performClick()
            ui.onNode(hasText("Paste (5)") and hasAnyAncestor(isDialog())).performClick()
            ui.waitForIdle()
            val copies=store.plans().at(day.plusDays(1))
            assertEquals(5,copies.size)
            assertTrue(copies.none {it.title=="Edit_A"})
            assertEquals(11,store.plans().map{it.id}.distinct().size)
        } finally { store.save(store.plans(),true) }
    }
    @Test fun consecutiveDays(){
        val day=LocalDate.of(2025,3,20)
        val store=ui.activity.store
        check(store.account=="guest" && store.plans().isEmpty())
        ui.runOnIdle{ui.activity.active=day}
        try {
            ui.onNodeWithContentDescription("Add task").performClick()
            ui.onAllNodes(hasSetTextAction()).onFirst().performTextInput("Edit")
            ui.onNodeWithText("Repeat for consecutive days").performScrollTo().performClick()
            val days=ui.onNodeWithText("Number of days")
            days.performScrollTo().performTextReplacement("0")
            ui.onNodeWithText("Save task").assertIsNotEnabled()
            days.performTextReplacement("۳")
            ui.onNodeWithText("Add 3 tasks").assertIsEnabled().performClick()
            ui.onNodeWithContentDescription("Complete Edit").performClick()
            ui.waitForIdle()
            val items=store.plans().sortedBy { it.start }
            assertEquals(3,items.size)
            assertEquals(3,items.map { it.id }.distinct().size)
            assertEquals((0L..2L).map {day.plusDays(it)},items.map{it.start.toLocalDate()})
            assertTrue(items.all{it.title=="Edit" && it.time=="09:00" && !it.weekly})
            assertEquals(setOf(day),items.first().done)
            assertTrue(items.drop(1).all{it.done.isEmpty()})
        } finally { store.save(store.plans(),true) }
    }
    @Test fun batchCompletionAndReport() {
        val day=LocalDate.now().plusDays(1)
        val store=ui.activity.store
        check(store.account=="guest" && store.plans().isEmpty())
        ui.runOnIdle{ui.activity.active=day}
        try {
            ui.onNodeWithContentDescription("Add task").performClick()
            ui.onAllNodes(hasSetTextAction()).onFirst().performTextInput("Edit")
            ui.onNodeWithText("Create a batch").performScrollTo().performClick()
            ui.onNodeWithText("Add 6 tasks").assertIsEnabled().performClick()
            ui.onNodeWithContentDescription("Complete Edit 1").performClick()
            ui.waitForIdle()
            val saved=store.plans().at(day)
            assertEquals(6,saved.size)
            assertEquals(6,saved.map{it.id}.distinct().size)
            assertEquals(listOf("09:00","10:00","11:00","12:00","13:00","14:00"),saved.map{it.time})
            assertEquals(setOf(day),saved.first().done)
            assertTrue(saved.drop(1).all{it.done.isEmpty()})
            ui.activityRule.scenario.recreate()
            ui.onNodeWithContentDescription("Reopen Edit 1").assertExists()
            ui.onNodeWithText("Report").performClick()
            ui.onNodeWithText("Monthly report").assertExists()
            val report=Report(store.plans(),day,true)
            assertEquals(listOf(Group("Edit",1,6)),report.groups)
            assertTrue(report.csv(true).contains("Edit 6"))
            assertTrue(report.csv(true).contains("Completed"))
            assertTrue(Report(store.plans(),day,true,Language.Persian).csv(true).contains("انجام‌شده"))
            val pdf=File(ui.activity.cacheDir,"test.pdf")
            pdf.outputStream().use{report.pdf(it,true)}
            PdfRenderer(ParcelFileDescriptor.open(pdf,ParcelFileDescriptor.MODE_READ_ONLY)).use{
                assertTrue(it.pageCount>=1)
                it.openPage(0).close()
            }
            pdf.delete()
            ui.onNodeWithText("Settings").performClick()
            ui.waitForIdle()
        } finally {
            ui.runOnIdle{ui.activity.save(store.plans().filter{it.title.matches(Regex("Edit [1-6]"))},true)}
        }
    }
}
