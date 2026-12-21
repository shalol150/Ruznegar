// Render the two store sizes from the existing Ruznegar logo and the website's original panorama.
import {chromium} from 'playwright-core'
import {mkdirSync,readFileSync,writeFileSync} from 'node:fs'
import {resolve} from 'node:path'
import {fileURLToPath} from 'node:url'
const root=fileURLToPath(new URL('../../',import.meta.url))
const folder=resolve(root,'Android-Release/1.0.1/Play')
mkdirSync(folder,{recursive:true})
const asset=(name,type)=>'data:'+type+';base64,'+readFileSync(resolve(root,'Website/public/assets',name)).toString('base64')
const browser=await chromium.launch({channel:'chrome',headless:true})
try{
 const page=await browser.newPage()
 const icon=asset('icon.png','image/png')
 const css=`@font-face{font-family:Manrope;src:url(${asset('manrope.woff2','font/woff2')})} @font-face{font-family:Vazir;src:url(${asset('vazir.woff2','font/woff2')})}
 body{margin:0;display:flex;height:100vh;justify-content:center;align-items:center;gap:50px;color:#112b4c;font-family:Manrope,Vazir,sans-serif}
 h1{font-size:75px;font-weight:800;margin:0;letter-spacing:-4px;line-height:1.18} p{font-size:27px;font-weight:650;margin:12px 0 0;color:#1453a0}
 section,img{position:relative;bottom:46px}
 body{background:url(${asset('ridge.svg','image/svg+xml')}) 50% 100%/100% 89% no-repeat,radial-gradient(circle at 70% 47%,#fff9ec,transparent 40%),linear-gradient(#c2e2ff,#f5faff)}
 body[dir=rtl] h1{letter-spacing:normal;font-size:77px}`
 await page.setViewportSize({width:1024,height:500})
 for(const fa of [false,true]){
   await page.setContent(`<style>${css}</style><body dir="${fa?'rtl':'ltr'}"><img src="${icon}" width="157" height="157"><section><h1>${fa?'روزنگار':'Ruznegar'}</h1><p>${fa?'یک برنامه، دو تقویم شمسی و میلادی':'Persian and Gregorian planner'}</p></section></body>`)
   await page.evaluate(()=>document.fonts.ready)
   await page.screenshot({type:'jpeg',quality:98,path:resolve(folder,fa?'feature-fa.jpg':'feature-en.jpg')})
 }
 await page.setViewportSize({width:512,height:512})
 const png=await page.evaluate(async src=>{
   const logo=new Image()
   logo.src=src
   await logo.decode()
   const c=document.createElement('canvas')
   c.width=c.height=512
   const ctx=c.getContext('2d',{alpha:true})
   const background=ctx.createRadialGradient(256,225,0,256,256,360)
   background.addColorStop(0,'#264f7a')
   background.addColorStop(1,'#0c1b30')
   ctx.fillStyle=background
   ctx.fillRect(0,0,512,512)
   ctx.imageSmoothingQuality='high'
   ctx.drawImage(logo,68,68,376,376)
   return c.toDataURL().split(',')[1]
 },icon)
 writeFileSync(resolve(folder,'icon-512.png'),Buffer.from(png,'base64'))
}finally{await browser.close()}
