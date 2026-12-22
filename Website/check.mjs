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
 res.setHeader('Content-Security-Policy',"default-src 'self'; connect-src 'self' https://api.github.com; object-src 'none'")
 res.setHeader('Content-Type',({'.html':'text/html; charset=utf-8','.svg':'image/svg+xml','.woff2':'font/woff2','.css':'text/css','.js':'text/javascript','.png':'image/png'})[extname(name)]||'application/octet-stream')
 createReadStream(name).pipe(res)
}).listen(0,'127.0.0.1')
let browser
try{
 browser=await chromium.launch({channel:'chrome',headless:true})
 const page=await browser.newPage()
 const base='http://127.0.0.1:'+server.address().port
 const releases='https://github.com/shalol150/Ruznegar/releases'
 const downloads=releases+'/download/v1.5.0/'
 const sha=(await (await page.request.get(base+'/downloads/SHA256.txt')).text()).trim().split(/\s+/)[0]
 const asset=(name,tag='v1.5.0',digest='',size=7855638)=>({
   name,state:'uploaded',size,digest,browser_download_url:releases+'/download/'+tag+'/'+name
 })
 const initial={published_at:'2026-01-01',assets:[
   asset('Ruznegar-Google-Setup-1.5.0-x64.exe','v1.5.0','sha256:'+sha,77438735),
   asset('Ruznegar-1.0.1.apk','v1.5.0','sha256:3b1db443f23a6434051f472e70fc99cb61279b98e5d217c87e5851c82d870606'),asset('SHA256SUMS.txt')
 ]}
 let data=[initial]
 await page.route('https://api.github.com/repos/shalol150/Ruznegar/releases?*',route=>route.fulfill({
   headers:{'Access-Control-Allow-Origin':'*'},json:data
 }))
 const errors=[]
 page.on('pageerror',e=>errors.push(e.message))
 page.on('response',r=>{if(r.status()>=400) errors.push(r.url())})
 for(const size of [1920,1440,940,851,390,320]){
 await page.setViewportSize({width:size,height:size>850?900:844})
 for(const lang of ['','fa/'])for(const slug of ['','privacy/','terms/']){
 await page.goto(base+'/'+lang+slug)
 if(!slug)await page.locator('.scan').waitFor({timeout:5000})
 await page.evaluate(()=>document.fonts.ready)
 const overflow=await page.evaluate(()=>document.documentElement.scrollWidth-innerWidth)
 if(overflow>0)errors.push([size,lang,slug,overflow])
 for(const link of await page.locator('a[href^="/"]').evaluateAll(a=>a.map(n=>n.getAttribute('href').split('#')[0]))){
 if(!existsSync(root+link))errors.push(link)
 }
 assert.equal(await page.locator('footer .author a').getAttribute('href'),'https://github.com/shalol150')
 if(slug)continue
 assert.equal(await page.locator('.source-link').getAttribute('href'),'https://github.com/shalol150/Ruznegar')
 for(const section of ['.hero','#download']){
    for(const [platform,name] of [['windows','Ruznegar-Google-Setup-1.5.0-x64.exe'],['android','Ruznegar-1.0.1.apk']]){
       const button=page.locator(section+' a.'+platform)
       assert.equal(await button.getAttribute('href'),downloads+name)
       assert.ok(await button.isVisible())
    }
 }
 assert.equal(await page.locator('a.repo-button svg').count(),3)
 for(const logo of await page.locator('a.repo-button').all()){
    assert.equal(await logo.getAttribute('href'),'https://github.com/shalol150/Ruznegar')
    assert.ok(await logo.isVisible())
    if(size>=851){
       const gap=await logo.evaluate(el=>{
          const a=el.previousElementSibling.getBoundingClientRect(),b=el.getBoundingClientRect()
          return Math.max(a.left-b.right,b.left-a.right)
       })
       assert.ok(gap>=0 && gap<=5,'Unexpected desktop GitHub button gap: '+gap)
    }
 }
 assert.equal(await page.locator('#download a[data-checksums]:visible').getAttribute('href'),downloads+'SHA256SUMS.txt')
 const report=page.locator('#download a.scan')
 if(size===1440||size===390)await page.screenshot({path:'.local/web-'+size+(lang?'fa':'')+'.png'})
 if(await report.count()){
    assert.equal(await report.getAttribute('href'),'https://www.virustotal.com/gui/file/'+sha+'/detection')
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
 // Simulate releases published while the landing page remains open.
 await page.goto(base)
 await page.locator('.scan').waitFor()
 const newer={published_at:'2026-02-01',assets:[asset('Ruznegar-Setup-1.6.0-x64.exe','v1.6.0'),asset('SHA256SUMS.txt','v1.6.0')]}
 const mobile={published_at:'2026-03-01',assets:[asset('Ruznegar-1.0.2.apk','android-1.0.2')]}
 const excluded={published_at:'2026-04-01',assets:[asset('Ruznegar-99.apk'),asset('Ruznegar-Setup-99.exe')]}
 data=[initial,{...excluded,prerelease:true},{...excluded,draft:true},newer,mobile,
   {...excluded,assets:[asset('Ruznegar-debug.apk'),asset('Ruznegar-test.exe'),{...asset('Ruznegar.apk'),browser_download_url:'https://example.org/app.apk'}]}]
 await page.route(releases+'/download/**', route=>route.fulfill({headers:{'Content-Disposition':'attachment'},body:'test'}))
 async function download(selector,expected){
    const event=page.waitForEvent('download',{timeout:5000})
    await page.locator(selector).click()
    const result=await event
    assert.equal(result.url(),expected.browser_download_url)
    await result.delete()
 }
 await download('.hero .windows',newer.assets[0])
 assert.ok(await page.locator('.scan').isHidden())
 assert.ok(await page.locator('[data-checksums]').isHidden())
 assert.equal(await page.locator('[data-installer=windows] [data-sum]').getAttribute('href'),newer.assets[1].browser_download_url)
 await download('#download .android',mobile.assets[0])
 data=[initial,newer]
 await download('.hero .android',initial.assets[1])
 assert.equal(await page.locator('[data-installer=windows] [data-version]').textContent(),'v1.6.0 · ')
 data=[]
 await page.reload()
 assert.equal(await page.locator('.hero .windows').getAttribute('href'),releases)
 assert.ok(await page.locator('.scan').isHidden())
 assert.deepEqual(errors,[])
 console.log('36 layouts, 2 languages, links, checkboxes, dates and FAQs passed')
}finally{await browser?.close();server.close()}
