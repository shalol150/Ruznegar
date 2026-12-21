import {mkdirSync} from 'node:fs'
import {chromium} from 'playwright-core'
import {createServer} from 'node:http'
import {createReadStream,existsSync} from 'node:fs'
import {resolve,extname,sep} from 'node:path'
import {strict as assert} from 'node:assert'
mkdirSync('.local',{recursive:true})
const root=resolve('Website/public')
const server=createServer((req,res)=>{
 const name=resolve(root,'.'+req.url+(req.url.endsWith('/')?'index.html':''))
 if(!name.startsWith(root+sep)||!existsSync(name)){res.writeHead(404);res.end();return}
 res.setHeader('Content-Security-Policy',"default-src 'self'; object-src 'none'")
 res.setHeader('Content-Type',({'.html':'text/html; charset=utf-8','.svg':'image/svg+xml','.woff2':'font/woff2','.css':'text/css','.js':'text/javascript','.png':'image/png'})[extname(name)]||'application/octet-stream')
 createReadStream(name).pipe(res)
}).listen(0,'127.0.0.1')
let browser
try{
 browser=await chromium.launch({channel:'chrome',headless:true})
 const page=await browser.newPage()
 const base='http://127.0.0.1:'+server.address().port
 const errors=[]
 page.on('pageerror',e=>errors.push(e.message))
 page.on('response',r=>{if(r.status()>=400) errors.push(r.url())})
 for(const size of [1440,940,851,390,320]){
 await page.setViewportSize({width:size,height:size>850?900:844})
 for(const lang of ['','fa/'])for(const slug of ['','privacy/','terms/']){
 await page.goto(base+'/'+lang+slug)
 await page.evaluate(()=>document.fonts.ready)
 const overflow=await page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)
 if(overflow>0)errors.push([size,lang,slug,overflow])
 for(const link of await page.locator('a[href^="/"]').evaluateAll(a=>a.map(n=>n.getAttribute('href').split('#')[0]))){
 if(!existsSync(root+link))errors.push(link)
 }
 assert.equal(await page.locator('footer .author a').getAttribute('href'),'https://github.com/shalol150')
 if(slug)continue
 assert.equal(await page.locator('.source-link').getAttribute('href'),'https://github.com/shalol150/Ruznegar')
 const releases='https://github.com/shalol150/Ruznegar/releases'
 const downloads=releases+'/download/v1.5.0/'
 for(const section of ['.hero','#download']){
    for(const [platform,name] of [['windows','Ruznegar-Google-Setup-1.5.0-x64.exe'],['android','Ruznegar-1.0.1.apk']]){
       const button=page.locator(section+' a.'+platform)
       assert.equal(await button.getAttribute('href'),downloads+name)
       assert.ok(await button.isVisible())
    }
 }
 assert.equal(await page.locator('#download a[href*="/releases/tag/"]').getAttribute('href'),releases+'/tag/v1.5.0')
 assert.equal(await page.locator('#download a[href$="SHA256SUMS.txt"]').getAttribute('href'),downloads+'SHA256SUMS.txt')
 const sha=await (await page.request.get(base+'/downloads/SHA256.txt')).text()
 const report=page.locator('#download a.scan')
 if(size===1440||size===390)await page.screenshot({path:'.local/web-'+size+(lang?'fa':'')+'.png'})
 if(await report.count()){
    assert.equal(await report.getAttribute('href'),'https://www.virustotal.com/gui/file/'+sha.trim().split(/\s+/)[0]+'/detection')
    assert.match(await report.innerText(),/Windows/)
    assert.equal(await report.getAttribute('rel'),'noopener noreferrer')
    assert.equal(await report.locator('.scan-score').textContent(),'0/67')
    if(size===1440||size===390)await page.locator('#download').screenshot({path:'.local/scan-'+size+(lang?'fa':'')+'.png',animations:'disabled'})
    await page.evaluate(()=>window.scrollTo({top:0,behavior:'instant'}))
 }
 const click=sel=>page.locator(sel).evaluate(b=>b.click())
 const prog=page.locator('#progress'),dates=page.locator('#date')
 const start=await prog.textContent(),day=await dates.textContent()
 await click('#tasks button:nth-child(2)')
 assert.notEqual(start,await prog.textContent())
 await click('#next')
 assert.notEqual(day,await dates.textContent())
 await click('#today')
 assert.equal(day,await dates.textContent())
 await click('details:first-child summary')
 assert.equal(await page.locator('details[open]').count(),1)
 }}
 assert.deepEqual(errors,[])
 console.log('30 layouts, 2 languages, links, checkboxes, dates and FAQs passed')
}finally{await browser?.close();server.close()}
