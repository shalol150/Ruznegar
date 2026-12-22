import {writeFileSync,mkdirSync,readFileSync,existsSync} from 'node:fs'
import {fileURLToPath} from 'node:url'
import {createHash} from 'node:crypto'
import './landscape.mjs'
import {legal} from './legal.mjs'
import {home} from './home.mjs'
process.chdir(fileURLToPath(new URL('.',import.meta.url)))
const file='Ruznegar-Google-Setup-1.5.0-x64.exe'
const localInstaller=existsSync('public/downloads/'+file)
const checksum=localInstaller?createHash('sha256').update(readFileSync('public/downloads/'+file)).digest('hex'):readFileSync('public/downloads/SHA256.txt','utf8').trim().split(/\s+/)[0]
// Only show a scan that belongs to the exact installer in this build.
const scan=checksum==='246683e63c4aab12584998cc1d032ed294768df5df65708496c7e5ad156a0e46'
  ? {digest:checksum,url:'https://www.virustotal.com/gui/file/'+checksum+'/detection',flagged:0,engines:67}
  : null
writeFileSync('public/downloads/SHA256.txt',checksum+'  '+file+'\n')
const support=process.env.RUZNEGAR_SUPPORT || 'shayan.aghazadeh150@gmail.com'
const contact='<a class="mail" dir="ltr" href="mailto:'+support+'">'+support+'</a>'
const paths={
  github:'<path fill="currentColor" stroke="none" transform="scale(1.5)" d="M8 0C3.58 0 0 3.58 0 8c0 3.54 2.29 6.53 5.47 7.59.4.07.55-.17.55-.38 0-.19-.01-.82-.01-1.49-2.01.37-2.53-.49-2.69-.94-.09-.23-.48-.94-.82-1.13-.28-.15-.68-.52-.01-.53.63-.01 1.08.58 1.23.82.72 1.21 1.87.87 2.33.66.07-.52.28-.87.51-1.07-1.78-.2-3.64-.89-3.64-3.95 0-.87.31-1.59.82-2.15-.08-.2-.36-1.02.08-2.12 0 0 .67-.21 2.2.82A7.65 7.65 0 0 1 8 3.86c.68 0 1.36.09 2 .27 1.53-1.04 2.2-.82 2.2-.82.44 1.1.16 1.92.08 2.12.51.56.82 1.27.82 2.15 0 3.07-1.87 3.75-3.65 3.95.29.25.54.73.54 1.48 0 1.07-.01 1.93-.01 2.2 0 .21.15.46.55.38A8.013 8.013 0 0 0 16 8c0-4.42-3.58-8-8-8Z"/>',
  android:'<path d="m6 4 2 3m10-3-2 3"/><path fill="currentColor" stroke="none" fill-rule="evenodd" d="M1 18a11 11 0 0 1 22 0H1Zm5-5a1.3 1.3 0 1 0 2.6 0 1.3 1.3 0 1 0-2.6 0Zm9.4 0a1.3 1.3 0 1 0 2.6 0 1.3 1.3 0 1 0-2.6 0Z"/>',
  windows:'<path fill="currentColor" stroke="none" d="M1 4l9-1.3v8.5H1zm10.5-1.5L23 1v10.2H11.5zM1 12.7h9v8.6L1 20zm10.5 0H23V23l-11.5-1.5z"/>',
  globe:'<circle cx="12" cy="12" r="9"/><ellipse cx="12" cy="12" rx="4" ry="9"/><path d="M3 12h18"/>',
  download:'<path d="M12 3v12m-5-5 5 5 5-5M4 16v4h16v-4"/>',
  left:'<path d="m15 6-6 6 6 6"/>',right:'<path d="m9 6 6 6-6 6"/>',
  layers:'<path d="M2 7l10-5 10 5-10 5zM2 12l10 5 10-5M2 17l10 5 10-5"/>',
  chart:'<path d="M4 4v16h17M9 15v-4m5 4V6m5 9V9"/>',
  lock:'<rect x="4" y="10" width="16" height="11" rx="3"/><path d="M7 10V7a5 5 0 0 1 10 0v3M12 14v3"/>',
  cloud:'<path d="M7 18H6a4 4 0 0 1-.5-8 6.5 6.5 0 0 1 12.6-1A4.5 4.5 0 0 1 18 18h-1M8.5 14.5 12 11l3.5 3.5M12 11v10"/>',
  plus:'<path d="M5 12h14M12 5v14"/>',
  bell:'<path d="M5 15 6 9a6 6 0 0 1 12 0l1 6 2 2H3zM10 20q2 3 4 0"/>'
}
const icon=k=>'<svg width="22" height="22" aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">'+paths[k]+'</svg>'
for(const fa of [false,true]){
  const t=(en,ir)=>fa?ir:en
  const root=fa?'/fa/':'/'
  const brand='<a class="brand" href="'+root+'"><img src="/assets/icon.png" width="40" height="40" alt="">'+t('Ruznegar','روزنگار')+'</a>'
  const nav=['Features','Google Drive','FAQ'].map((s,i)=>'<a href="'+root+'#'+['features','sync','faq'][i]+'">'+t(s,['امکانات','گوگل درایو','سوالات'][i])+'</a>').join('')
  const privacy=t('Privacy Policy','حریم خصوصی')
  const terms=t('Terms of Use','شرایط استفاده')
  const desc=t('Plan with Persian and Gregorian dates, create tasks in batches and export monthly reports. Ruznegar for Windows and Android works offline with optional Google Drive sync.','با تقویم شمسی و میلادی روزنگار برای ویندوز و اندروید، کارهایت را گروهی ثبت کن و گزارش ماهانه بگیر. همگام‌سازی با گوگل درایو اختیاری است.')
  function page(path,title,body){
    const other=(fa?'/':'/fa/')+path
    const dir='public'+root+path
    mkdirSync(dir,{recursive:true})
    writeFileSync(dir+'index.html',`<!doctype html>
<html lang="${t('en','fa')}" dir="${t('ltr','rtl')}">
<head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>${title}</title>
<meta name="description" content="${path?title:desc}">
<meta name="theme-color" content="#e1f2ff">
<link rel="alternate" hreflang="${t('fa','en')}" href="${other}">
<link rel="icon" type="image/png" href="/assets/icon.png">
<link rel="preload" as="font" type="font/woff2" crossorigin href="/assets/${fa?'vazir':'manrope'}.woff2">
<link rel="stylesheet" href="/assets/style.css">
<script defer src="/assets/downloads.js"></script>
${path?'':'<script defer src="/assets/demo.js"></script>'}
</head>
<body class="${path?'legal':'home'}">
<header><div class="wrap bar">${brand}<nav>${nav}</nav>
<div class="actions"><a class="language" hreflang="${t('fa','en')}" href="${other}">${icon('globe')}${t('فارسی','English')}</a>
<a class="top-download" href="${root}#download">${icon('download')}${t('Download','دانلود')}</a></div></div></header>
<main>${body}</main>
<footer><div class="wrap foot">${brand}<div><a href="${root}privacy/">${privacy}</a><a href="${root}terms/">${terms}</a><a href="mailto:${support}">${t('Support','پشتیبانی')}</a></div><div class="author"><a href="https://github.com/shalol150" target="_blank" rel="noopener noreferrer" dir="ltr">GitHub · @shalol150 ↗</a><span>© 2026 Ruznegar</span></div></div></footer>
</body></html>`)
  }
  page('',t('Ruznegar Cloud · Persian and Gregorian planner for Windows and Android','روزنگار | تقویم شمسی و میلادی برای ویندوز و اندروید'),home({t,icon,contact,privacy,root,scan}))
  for(const [slug,label] of [['privacy',privacy],['terms',terms]]){
    page(slug+'/',label+' · Ruznegar Cloud',`<article class="document"><a href="${root}">${t('← Back to Ruznegar','→ بازگشت به روزنگار')}</a><h1>${label}</h1>
      <p class="updated">${t('Effective December 21, 2026','تاریخ اجرا ۳۰ آذر ۱۴۰۵')}</p>${legal(t,contact,root)[slug]}</article>`)
  }
}
