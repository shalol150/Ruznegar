const el=id=>document.getElementById(id)
const fa=document.documentElement.lang==='fa'
const num=n=>fa?n.toLocaleString('fa-IR'):String(n)
const current=new Date()
current.setHours(12,0,0,0)
let day=new Date(current)
const samples=fa?['بررسی برنامه هفتگی','تدوین ویدیو','پیاده‌روی عصر','آماده‌سازی صدا','طراحی پوستر','مرور گزارش‌ها']:['Review weekly plan','Edit a video','Evening walk','Record voiceover','Design a poster','Review reports']
const saved=new Map()
function shift(d,n){const next=new Date(d);next.setDate(d.getDate()+n);return next}
function render(){
 const diff=Math.round((day-current)/86400000)
 const title=day.toLocaleDateString('en-US',{weekday:'long',month:'long',day:'numeric'})
 const parts=new Intl.DateTimeFormat('fa-IR-u-ca-persian',{weekday:'long',year:'numeric',month:'long',day:'numeric'}).formatToParts(day)
 const get=name=>parts.find(p=>p.type===name).value
 const jalali=(fa?get('weekday')+'، ':'')+get('day')+' '+get('month')+' '+get('year')
 el('date').textContent=fa?jalali:title
 el('persian').textContent=fa?title:jalali
 el('persian').dir=fa?'ltr':'rtl'
 el('week').replaceChildren()
 const first=shift(day,-((day.getDay()+(fa?1:6))%7))
 for(let i=0;i<7;i++){
    const d=shift(first,i)
    const button=document.createElement('button')
    button.setAttribute('aria-label',d.toLocaleDateString(fa?'fa-IR':'en-US',{dateStyle:'full'}))
    button.setAttribute('aria-pressed',d.getTime()===day.getTime())
    const short=fa?['ش','ی','د','س','چ','پ','ج'][i]:d.toLocaleDateString('en-US',{weekday:'short'})
    const date=fa?d.toLocaleDateString('fa-IR',{day:'numeric'}):d.getDate()
    button.innerHTML=`<span>${short}</span><b>${date}</b>`
    button.onclick=()=>{ day=d; render(); el('week').children[i].focus({preventScroll:true}) }
    el('week').append(button)
 }
 if(!saved.has(diff)) saved.set(diff,[diff<=0,diff<0,false])
 const checks=saved.get(diff)
 const progress=()=>{
    const count=checks.filter(Boolean).length
    el('progress').textContent=fa?num(count)+' از ۳ انجام شده':count+' of 3 done'
    el('fill').style.width=count/3*100+'%'
 }
 el('tasks').replaceChildren()
 checks.forEach((done,i)=>{
    const button=document.createElement('button')
    const time=['09:00','11:30','17:00'][i]
    const label=samples[(Math.abs(diff)*2+i)%samples.length]
    button.innerHTML=`<i></i><b>${label}</b><time dir="ltr">${fa?time.replace(/\d/g,c=>num(+c)):time}</time>`
    button.setAttribute('aria-pressed',done)
    button.onclick=()=>{ checks[i]=!checks[i]; button.setAttribute('aria-pressed',checks[i]);progress() }
    el('tasks').append(button)
 })
 progress()
}
el('prev').onclick=()=>{day=shift(day,-7);render()}
el('next').onclick=()=>{day=shift(day,7);render()}
el('today').onclick=()=>{day=new Date(current);render()}
render()
