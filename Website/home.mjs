export function home({t,icon,contact,privacy,root,scan}){
 const scanLink=scan ? `<a class="scan" hidden data-digest="sha256:${scan.digest}" href="${scan.url}" target="_blank" rel="noopener noreferrer">
   <span class="scan-score" dir="ltr">${scan.flagged}<span>/${scan.engines}</span></span>
   <span><strong dir="ltr">VirusTotal · Windows</strong>
   <span class="scan-result">${t('No detections at the time of the scan.','در این اسکن هیچ موتوری فایل را مخرب تشخیص نداد.')}</span></span>
   <span class="scan-link">${t('View report','مشاهدهٔ گزارش')} <span aria-hidden="true">↗</span></span>
 </a>` : ''
 const repo='https://github.com/shalol150/Ruznegar'
 const releases=repo+'/releases'
 const repoLabel=t('Ruznegar on GitHub','روزنگار در گیت‌هاب')
 const repoButton=`<a class="repo-button" href="${repo}" target="_blank" rel="noopener noreferrer" title="${repoLabel}" aria-label="${repoLabel}">${icon('github')}</a>`
 const platforms=[
   {id:'windows',name:t('Windows','ویندوز'),label:t('Download for Windows','دانلود برای ویندوز'),
    info:'Windows 10 (2004+) / 11 · x64',format:'EXE',note:t('Unsigned installer','نصب‌کننده بدون امضای دیجیتال')},
   {id:'android',name:t('Android','اندروید'),label:t('Download for Android','دانلود برای اندروید'),
    info:'Android 8.0+',format:'APK',note:t('Signed APK','فایل نصب امضاشده')}
 ]
 const button=(p,short=false)=>`<a class="primary ${p.id}" data-download="${p.id}" href="${releases}" aria-label="${p.label}">${icon(p.id)}${short?p.name:p.label}${icon('download')}</a>`
 const faq=[
 [t('Do I need a Google account?','حساب گوگل لازمه؟'),t('No. Choose guest mode to keep your plans on this device. When you connect Google, your account has its own separate calendar. Guest plans stay on the original device.','خیر. در حالت مهمان کارها روی همین دستگاه می‌مانند. هر حساب گوگل تقویم جداگانه دارد و کارهای مهمان به آن منتقل نمی‌شوند.')],
 [t('Can I use both calendars together?','می‌شه هر دو تقویم رو هم‌زمان دید؟'),t('Yes. Dual mode shows the same day in both the Solar Hijri and Gregorian calendars. Switch to a single calendar whenever you like.','بله، در حالت دوگانه هر روز را هم به تاریخ شمسی و هم میلادی می‌بینی. می‌توانی یکی از دو تقویم را هم به‌تنهایی انتخاب کنی.')],
 [t('Why might Windows show a warning?','چرا ممکنه ویندوز هشدار بده؟'),t('The Windows installer is unsigned, so SmartScreen may warn that the publisher is unknown. Check the file name and SHA-256 checksum before opening it. If you are unsure about the source, do not run the installer.','فایل نصب امضای دیجیتال ندارد و ممکن است ویندوز ناشر را نشناسد. پیش از اجرا نام فایل و مقدار SHA-256 را بررسی کن. اگر از منبع مطمئن نیستی، برنامه را اجرا نکن.')],
 [t('How do I remove my data?','چطور اطلاعاتم رو پاک کنم؟'),t('Signing out keeps local copies. See the ','با خروج از حساب، نسخهٔ محلی حفظ می‌شود. راهنمای پاک کردن داده‌های دستگاه و درایو در ')+`<a href="${root}privacy/#delete">${privacy}</a>`+t(' for steps to erase local and Drive data.',' آمده است.')]
 ]
 return `<section class="hero">
  <div class="sky"></div>
  <div class="wrap split">
    <div class="intro">
      <div class="eyebrow">${t('Ruznegar for Windows &amp; Android','روزنگار برای ویندوز و اندروید')}</div>
      <h1>${t('Two calendars.<br><em>One clear day.</em>','دو تقویم،<br><em>یک روز منظم.</em>')}</h1>
      <p>${t('Plan your day in Persian and Gregorian dates. Set reminders, track tasks and turn your month into a report.','با تاریخ شمسی و میلادی برنامه بچین، یادآور بگذار و آخر ماه گزارش کارهایت را بگیر.')}</p>
      <div class="platforms">${platforms.map(p=>button(p,true)).join('')}${repoButton}</div>
      <small>${t('Latest stable releases from GitHub','دانلود آخرین نسخهٔ پایدار از گیت‌هاب')}</small>
    </div>
    <section class="demo" aria-label="${t('Interactive sample planner','نمونهٔ تعاملی روزنگار')}">
      <div class="demo-bar"><span class="lights"><i></i><i></i><i></i></span><b>${t('My day','روز من')}</b><button id="today">${t('Today','امروز')}</button></div>
      <div class="date-box"><div aria-live="polite"><strong id="date"></strong><span id="persian"></span></div><div class="arrows"><button id="prev" aria-label="${t('Previous week','هفته قبل')}">${icon('left')}</button><button id="next" aria-label="${t('Next week','هفته بعد')}">${icon('right')}</button></div></div>
      <div id="week"></div>
      <div class="taskhead"><b>${t('Daily tasks','کارهای روز')}</b><span id="progress" aria-live="polite"></span></div>
      <div class="progress"><span id="fill"></span></div>
      <div id="tasks"></div>
      <div class="demo-hint">${t('Interactive preview · Select a day or tick a task','پیش‌نمایش تعاملی · روزی را انتخاب کن یا کاری را تیک بزن')}</div>
    </section>
  </div>
 </section>
 <section class="wrap block" id="features">
  <div class="kicker">${t('Inside Ruznegar','امکانات روزنگار')}</div>
  <h2>${t('From daily tasks to monthly totals','از کارهای روزانه تا جمع‌بندی ماه')}</h2>
  <div class="features">${[
    ['layers',t('Create a batch','ثبت گروهی'),t('Enter “Edit” once. Schedule six sessions an hour apart or choose each time yourself. Every task gets its own checkmark.','یک بار «تدوین» بنویس و شش نوبت با فاصلهٔ یک ساعت یا ساعت‌های دلخواه بساز. هر کار تیک مستقل خودش را دارد.')],
    ['bell',t('Stay on schedule','یادآور برای هر کار'),t('Choose a pop-up, sound or quiet notification for each task. On Windows, pin the mini panel above your other windows to see what’s next.','برای هر کار پنجرهٔ یادآور، زنگ یا اعلان بی‌صدا انتخاب کن. در ویندوز پنل کوچک را بالای پنجره‌های دیگر نگه دار تا کار بعدی را ببینی.')],
    ['chart',t('See what got done','گزارش ماهانه'),t('Group numbered titles like Edit 1 and Edit 2 automatically. Pick a Persian or Gregorian month and export a PDF or CSV.','کارهایی مثل «تدوین ۱» و «تدوین ۲» خودکار یک گروه می‌شوند. یک ماه شمسی یا میلادی انتخاب کن و خروجی PDF یا CSV بگیر.')]
    ].map(([i,h,p])=>`<article><span>${icon(i)}</span><h3>${h}</h3><p>${p}</p></article>`).join('')}</div>
 </section>
 <section class="wrap sync" id="sync"><div class="cloudart">${icon('cloud')}<div>${icon('lock')}</div></div><div>
  <div class="kicker">${t('Optional Google Drive sync','همگام‌سازی اختیاری با گوگل درایو')}</div>
  <h2>${t('Your calendar on desktop and mobile','تقویمت روی کامپیوتر و گوشی')}</h2>
  <p>${t('Use guest mode offline, or sign in with Google to sync tasks, progress, reminders, settings and photos. Ruznegar uses your email to identify your account and accesses only its own private folder in your Google Drive.','آفلاین و در حالت مهمان کار کن یا با گوگل وارد شو تا کارها، تیک‌ها، یادآورها، تنظیمات و عکس‌ها همگام شوند. روزنگار برای شناسایی حساب از ایمیل استفاده می‌کند و در گوگل درایو فقط به پوشهٔ اختصاصی خودش دسترسی دارد.')}</p>
  <p class="notice">${t('Sign in with the same Google account on both devices to sync your calendar. Guest plans stay on the original device.','برای همگام‌سازی تقویم، روی هر دو دستگاه با یک حساب گوگل وارد شو. برنامه‌های مهمان روی همان دستگاه می‌مانند.')}</p>
  <a class="link" href="${root}privacy/">${privacy} ↗</a>
 </div></section>
 <section class="wrap block faq" id="faq"><div><div class="kicker">${t('Support','پشتیبانی')}</div><h2>${t('Common questions','سوالات پرتکرار')}</h2>${contact}</div>
 <div>${faq.map(([q,a])=>`<details><summary>${q}${icon('plus')}</summary><p>${a}</p></details>`).join('')}</div></section>
 <section id="download"><div class="wrap download">
   <div><div class="kicker">${t('Downloads','دانلود')}</div><h2>${t('Get Ruznegar','دریافت روزنگار')}</h2></div>
   <div class="release-links">
     <a href="${releases}">${t('GitHub releases','نسخه‌ها در گیت‌هاب')} ↗</a>
     <a dir="ltr" hidden data-checksums href="${releases}">SHA-256 ↓</a>
     <a class="source-link" href="${repo}" target="_blank" rel="noopener noreferrer">${icon('github')}${t('Source code on GitHub','سورس پروژه در گیت‌هاب')} ↗</a>
   </div>
   <div class="installers">${platforms.map(p=>`<article data-installer="${p.id}">
     <h3>${p.name}</h3><p dir="ltr"><span data-version></span>${p.info}</p>
     <div class="download-actions">${button(p)}${repoButton}</div>
     <small><bdi dir="ltr">${p.format}<span data-size></span></bdi> · <span data-note="${p.note}">${t('GitHub Releases','انتشارهای گیت‌هاب')}</span> <a data-sum hidden dir="ltr" href="${releases}">SHA-256 ↓</a></small>
   </article>`).join('')}</div>
   ${scanLink}
 </div></section>`
}
