// An original layered alpine panorama. Seeded for repeatable builds.
import { writeFileSync } from 'node:fs'
let seed=241
const random=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296)
const f=n=>Math.round(n*10)/10
let shapes=''
function hill(color,profile,noise,trees=0) {
  let d=''
  for(let i=0;i<profile.length-1;i++){
    const [x,y]=profile[i], [u,v]=profile[i+1]
    for(let j=x;j<u;j+=3){
      const h=f(y+(v-y)*(j-x)/(u-x)+noise*(Math.sin(j*.066)+.47*Math.sin(j*.19)+random()*.72))
      d+=(d?'L':'M')+j+' '+h
      if(trees && random()>.38){
        const t=f(trees*(random()*.86+.14)),w=f(t*.18)
        d+='l'+w+' -'+t+' '+w+' '+(t*1.1).toFixed(1)
      }
    }
  }
  shapes+='<path fill="'+color+'" d="'+d+'L1604 880H-4Z"/>'
}
hill('#c8deed',[[0,519],[168,606],[293,590],[431,626],[608,560],[678,577],[834,474],[878,503],[1004,400],[1220,531],[1400,438],[1475,476],[1603,350]],4)
hill('#a6c8df',[[0,556],[180,599],[286,635],[484,646],[604,619],[687,638],[804,575],[923,549],[1078,454],[1168,519],[1247,492],[1370,538],[1534,402],[1603,462]],3)
hill('#80adc9',[[0,605],[129,635],[346,687],[564,671],[715,652],[889,607],[934,620],[1042,560],[1128,606],[1368,536],[1460,496],[1603,483]],2,6)
hill('#578aa8',[[0,612],[109,630],[229,677],[470,721],[718,700],[825,677],[966,699],[1235,617],[1384,605],[1603,500]],3,11)
shapes+='<path fill="url(#lake)" d="M0 702H1600V880H0Z"/>'
for(let i=0;i<220;i++){
  const x=f(random()*1600),y=f(704+random()*176)
  shapes+='<path stroke="white" opacity="'+f(.1+random()*.4)+'" d="M'+x+' '+y+'h'+f(12+random()*90)+'"/>'
}
hill('#326382',[[0,586],[122,662],[305,700],[476,727],[540,734],[806,790],[1037,751],[1095,718],[1318,677],[1480,594],[1603,590]],1,15)
hill('#164663',[[0,650],[160,695],[259,737],[508,792],[687,833],[895,851],[1142,790],[1385,720],[1489,664],[1603,620]],2,32)
shapes+='<path fill="#0c324a" d="M0 710Q160 734 348 809L520 880H0ZM1600 710Q1440 734 1252 809L1080 880H1600Z"/>'
for(let i=0;i<122;i++){
  const left=i%2,x=random()*365,y=745+x*.28,t=(182-x*.37)*(.22+random()*.94)
  shapes+='<use href="#pine" fill="#0c324a" transform="translate('+f(left?x:1600-x)+' '+f(y)+') scale('+f(t/100)+')"/>'
}
writeFileSync(new URL('./public/assets/ridge.svg',import.meta.url),
'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1600 880" preserveAspectRatio="none"><defs><linearGradient id="lake" x2="0" y2="1"><stop stop-color="#d7ecf6"/><stop offset="1" stop-color="#7eb4cf"/></linearGradient><path id="pine" d="M0-100l6 27-3-1 7 19-4-1 10 21-6-2 12 23-8-3 12 19h-52l12-19-8 3 12-23-6 2 10-21-4 1 7-19-3 1Z"/></defs>'+shapes+'</svg>')
