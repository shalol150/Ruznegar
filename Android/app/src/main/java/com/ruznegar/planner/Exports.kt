package com.ruznegar.planner

import android.graphics.Color
import android.graphics.Paint
import android.graphics.Typeface
import android.graphics.pdf.PdfDocument
import android.text.Layout
import android.text.StaticLayout
import android.text.TextDirectionHeuristics
import android.text.TextPaint
import org.json.JSONObject
import java.io.OutputStream

fun Report.csv(details:Boolean):String=buildString{
    append('\uFEFF')
    fun row(vararg fields:Any){
        append(fields.joinToString(","){ v->
            val value=v.toString()
            val prefix=if(value.trimStart().firstOrNull()?.let{"=+-@＝＋－＠".contains(it)}==true)"'" else ""
            "\""+prefix+value.replace("\"","\"\"")+"\""
        })
        append("\r\n")
    }
    row(lang.month,lang.group,lang.completed,lang.remaining,lang.grandTotal)
    groups.forEach{row(period,it.name,it.done,it.total-it.done,it.total)}
    row(period,lang.grandTotal,done,total-done,total)
    if(details){
        append("\r\n")
        row(lang.date,lang.time,lang.title,lang.project,lang.status)
        for((date,p) in entries)row(date.formatted(iranian,lang),p.time,p.title,p.project,if(date in p.done)lang.completed else lang.remaining)
    }
}

fun Report.pdf(output:OutputStream,details:Boolean) {
    val navy=Color.rgb(24,49,74)
    val jade=Color.rgb(5,112,94)
    val muted=Color.rgb(69,94,119)
    val soft=Color.rgb(236,243,250)
    val stripe=Color.rgb(247,249,252)
    val doc=PdfDocument()
    var pageNo=0
    var y=0
    var page:PdfDocument.Page?=null
    fun rect(x:Int,top:Int,w:Int,h:Int,color:Int,r:Int=0){
        page!!.canvas.drawRoundRect(x.toFloat(),top.toFloat(),(x+w).toFloat(),(top+h).toFloat(),
            r.toFloat(),r.toFloat(),Paint(Paint.ANTI_ALIAS_FLAG).also{it.color=color})
    }
    fun layout(value:String,width:Int,size:Int,color:Int,bold:Boolean,center:Boolean):StaticLayout {
        val paint=TextPaint(Paint.ANTI_ALIAS_FLAG).apply{
            textSize=size.toFloat();this.color=color;typeface=if(bold)Typeface.DEFAULT_BOLD else Typeface.DEFAULT
        }
        return StaticLayout.Builder.obtain(value,0,value.length,paint,width)
            .setTextDirection(if(lang.rtl)TextDirectionHeuristics.FIRSTSTRONG_RTL else TextDirectionHeuristics.FIRSTSTRONG_LTR)
            .setAlignment(if(center)Layout.Alignment.ALIGN_CENTER else Layout.Alignment.ALIGN_NORMAL)
            .setIncludePad(false).build()
    }
    fun put(text:StaticLayout,x:Int,top:Int){
        val canvas=page!!.canvas
        canvas.save();canvas.translate(x.toFloat(),top.toFloat());text.draw(canvas);canvas.restore()
    }
    fun next(){
        page?.let(doc::finishPage)
        page=doc.startPage(PdfDocument.PageInfo.Builder(595,842,++pageNo).create())
        rect(32,32,531,65,navy,14)
        put(layout(lang.reportTitle,241,17,Color.WHITE,true,false),302,44)
        put(layout(period,241,12,Color.rgb(151,230,212),false,false),302,70)
        put(layout("RUZNEGAR",190,12,Color.WHITE,true,false),50,55)
        put(layout(lang.page+pageNo.digits(lang),531,10,muted,false,true),32,802)
        y=114
    }
    fun table(head:List<String>,widths:List<Int>,rows:List<List<String>>){
        fun line(parts:List<String>,header:Boolean,index:Int):Int{
            val columns=if(lang.rtl)parts.indices else parts.indices.reversed()
            val cells=columns.map { i->layout(parts[i],widths[i]-12,if(header)11 else 10,
                if(!header && i==0)jade else navy,header || i==0,true)}
            val h=maxOf(28,cells.maxOf{it.height}+12)
            if(!header && y+h>785){next();line(head,true,0)}
            rect(32,y,531,h,if(header)soft else if(index%2==0)stripe else Color.WHITE)
            var x=38
            cells.forEachIndexed{i,cell->put(cell,x,y+(h-cell.height)/2);x+=widths[if(lang.rtl)i else widths.lastIndex-i]}
            y+=h
            return h
        }
        if(y>706)next()
        line(head,true,0)
        rows.forEachIndexed{i,row->line(row,false,i)}
    }
    try{
        next()
        rect(32,y,531,40,Color.rgb(223,247,239),10)
        put(layout(lang.pick("$done completed     •     ${total-done} remaining     •     $total total","${done.digits(lang)} کار انجام شده     •     ${(total-done).digits(lang)} باقی‌مانده     •     ${total.digits(lang)} کار در مجموع"),
            511,13,jade,true,true),42,y+10)
        y+=56
        table(listOf(lang.completed,lang.remaining,lang.total,lang.group),listOf(90,90,70,281),
            groups.map {listOf(it.done.digits(lang),(it.total-it.done).digits(lang),it.total.digits(lang),it.name)})
        if(details && total>0) {
            y+=18
            table(listOf(lang.status,lang.project,lang.title,lang.time,lang.date),listOf(81,112,185,56,97),
                entries.map{(d,p)->listOf(if(d in p.done)lang.completed else lang.remaining,p.project.ifBlank{"—"},p.title,p.time.digits(lang),d.formatted(iranian,lang))})
        }
        doc.finishPage(page!!)
        page=null
        doc.writeTo(output)
    }finally{
        page?.let(doc::finishPage)
        doc.close()
    }
}
