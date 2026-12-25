package com.ruznegar.planner

import java.time.*
import java.time.format.DateTimeFormatter
import java.util.Locale
import java.util.UUID

fun String.ascii() = map { it.digitToIntOrNull()?.digitToChar() ?: it }.joinToString("")
fun LocalDate.weekIndex() = (dayOfWeek.value + 1) % 7
fun LocalDate.week() = minusDays(weekIndex().toLong())
fun LocalDate.valid() = toEpochDay() >= starts.first() && toEpochDay() < starts.last()
fun LocalDate.label(ir:Boolean,lang:Language) = if (ir) {
    val d = parts()
    "${d.day.digits(lang)} ${lang.months[d.month-1]} ${d.year.digits(lang)}"
} else format(DateTimeFormatter.ofPattern("MMMM d, yyyy", Locale.ENGLISH))
// Isolate Jalali dates from surrounding left-to-right UI labels and times.
fun LocalDate.displayDate(ir:Boolean,lang:Language) =
    if(ir) "\u2067"+label(true,lang)+"\u2069" else label(false,lang)
fun LocalDate.formatted(ir:Boolean,lang:Language) = if (ir) parts().run {
    "%04d/%02d/%02d".format(Locale.US,year,month,day).digits(lang)
} else toString()
data class Solar(val year:Int,val month:Int,val day:Int)
fun LocalDate.parts():Solar {
    require(valid())
    val epoch = toEpochDay().toInt()
    val ix = starts.binarySearch(epoch).let { if (it < 0) -it-2 else it }
    val offset = epoch - starts[ix]
    return if(offset < 186) Solar(1200+ix,1+offset/31,offset%31+1)
    else Solar(1200+ix,7+(offset-186)/30,(offset-186)%30+1)
}
fun solarStart(year:Int,month:Int) = LocalDate.ofEpochDay(starts[year-1200].toLong())
    .plusDays((minOf(6,month-1)*31 + maxOf(0,month-7)*30).toLong())
fun LocalDate.first(ir:Boolean) = if(ir) minusDays(parts().day-1L) else withDayOfMonth(1)
fun LocalDate.next(ir:Boolean):LocalDate {
    val f=first(ir)
    if(!ir) return f.plusMonths(1)
    val d=f.parts()
    return if(d.month==12) solarStart(d.year+1,1) else solarStart(d.year,d.month+1)
}
fun LocalDate.monthName(ir:Boolean,lang:Language) = if(ir) "${lang.months[parts().month-1]} ${parts().year.digits(lang)}"
    else format(DateTimeFormatter.ofPattern("MMMM yyyy",Locale.ENGLISH))
fun LocalDate.monthDays(ir:Boolean):List<LocalDate> {
    val f=first(ir)
    return List((next(ir).toEpochDay()-f.toEpochDay()).toInt()) { f.plusDays(it.toLong()) }
}
fun uid() = UUID.randomUUID().toString().replace("-","")
val clockFormat:DateTimeFormatter = DateTimeFormatter.ofPattern("HH:mm",Locale.US)
fun parseTime(text:String):LocalTime? {
    val parts=text.trim().ascii().split(':')
    if(parts.size!=2 || parts[0].length !in 1..2 || parts[1].length!=2) return null
    return runCatching { LocalTime.of(parts[0].toInt(),parts[1].toInt()) }.getOrNull()
}
fun schedule(first:LocalTime, count:Int, gap:Int, custom:List<String>?):List<LocalTime> {
    if(count !in 1..99) return emptyList()
    if(custom!=null) {
        val result=listOf(first)+custom.map { parseTime(it) ?: return emptyList() }
        return result.takeIf { it.size==count && it.distinct().size==count } ?: emptyList()
    }
    if(count>1 && (gap !in 1..1439 || first.toSecondOfDay()/60+(count-1)*gap >= 1440)) return emptyList()
    return List(count) {first.plusMinutes(it.toLong()*gap)}
}
data class Plan(
    val id:String=uid(),val title:String,val start:LocalDateTime,val project:String="",val tag:String="Work",
    val weekly:Boolean=false,val deadline:Boolean=false,val alerts:Int=0,val done:Set<LocalDate> = emptySet(),
    val untimed:Boolean=false,val batchBase:String="",val skipped:Set<LocalDate> = emptySet()
) {
    fun on(d:LocalDate) = d !in skipped && (d==start.toLocalDate() || (weekly && d>start.toLocalDate() && d.dayOfWeek==start.dayOfWeek))
    val time:String get() = if(untimed) "" else start.format(clockFormat)
    fun toggle(d:LocalDate)=copy(done=if(d in done) done-d else done+d)
    val group get() = batchBase.ifBlank { groupName(title) }
    fun batch(times:List<LocalTime>, suffixes:List<String>?=null):List<Plan> {
        require(suffixes==null || (suffixes.size==times.size && suffixes.none { it.isBlank() }))
        return times.mapIndexed { i,t ->
            val label=if(suffixes==null) "$title ${i+1}" else title+suffixes[i].trim()
            require(label.length<=180)
            copy(id=uid(),title=label,batchBase=if(suffixes==null) "" else title,
                start=start.toLocalDate().atTime(if(untimed) LocalTime.MIDNIGHT else t),
                alerts=if(untimed) 0 else alerts,done=emptySet())
        }
    }
}
fun List<Plan>.pasteTo(days:Set<LocalDate>):List<Plan> {
    require(days.isNotEmpty() && days.all { it.valid() } && size in 1..MAX_TASKS/days.size)
    return days.sorted().flatMap { d ->
        map { it.copy(id=uid(),start=d.atTime(it.start.toLocalTime()),done=emptySet(),weekly=false,skipped=emptySet()) }
    }
}
const val MAX_DAYS = 366
const val MAX_TASKS = 1000

// Materialize separate tasks so editing or completing one date never changes another.
fun List<Plan>.consecutive(days:Int):List<Plan> {
    require(days in 1..MAX_DAYS && isNotEmpty() && size <= MAX_TASKS / days)
    require(all { !it.weekly && it.start.toLocalDate().valid() &&
        it.start.toLocalDate().plusDays(days - 1L).valid() })
    return (0 until days).flatMap { offset ->
        map { it.copy(id=uid(),start=it.start.plusDays(offset.toLong()),done=emptySet()) }
    }
}
fun List<Plan>.at(day:LocalDate,order:List<String> = emptyList()):List<Plan> {
    val ranks=order.withIndex().associate { it.value to it.index }
    return filter {it.on(day)}.sortedWith(compareBy<Plan>{ranks[it.id] ?: Int.MAX_VALUE}
        .thenByDescending{it.untimed}.thenBy{it.start.toLocalTime()})
}
private val suffix = Regex("""(?:[\s#._–—-]*\p{Nd}+|\s*[\(\[]\p{Nd}+[\)\]])$""")
fun groupName(title:String):String {
    val clean=title.trim().replace(Regex("""\s+""")," ")
    return clean.replace(suffix,"").trimEnd().ifEmpty { clean }
}
data class Group(val name:String,val done:Int,val total:Int)
class Report(plans:List<Plan>,day:LocalDate,val iranian:Boolean,val lang:Language=Language.English) {
    val period=day.monthName(iranian,lang)
    val first=day.first(iranian)
    val entries=day.monthDays(iranian).flatMap { d->plans.at(d).map {d to it} }
    val done=entries.count { (d,p)->d in p.done }
    val total=entries.size
    val groups=entries.groupBy {it.second.group.lowercase(Locale.ROOT)}.values.map { g->
        Group(g.first().second.group, g.count { (d,p)->d in p.done },g.size)
    }.sortedWith(compareByDescending<Group>{it.done}.thenByDescending {it.total}.thenBy {it.name})
}
