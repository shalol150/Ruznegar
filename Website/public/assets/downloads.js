// Resolve each platform independently. Release tags may describe the desktop app only.
(() => {
  const repo = 'shalol150/Ruznegar'
  const releases = 'https://github.com/' + repo + '/releases'
  const api = 'https://api.github.com/repos/' + repo + '/releases'
  const platform = navigator.userAgentData?.platform || navigator.userAgent
  const detected = /android/i.test(platform) ? 'android' : /windows/i.test(platform) ? 'windows' : null
  const header = document.querySelector('.top-download')
  if (detected && header) {
    header.dataset.download = detected
    header.href = releases
  }
  const cards = document.querySelectorAll('[data-installer]')
  const scan = document.querySelector('.scan')
  const checksums = document.querySelector('[data-checksums]')
  const fa = document.documentElement.lang === 'fa'
  const knownApk = 'sha256:3b1db443f23a6434051f472e70fc99cb61279b98e5d217c87e5851c82d870606'

  function valid(asset) {
    if (asset.state !== 'uploaded' || !(asset.size > 0)) return false
    if (!asset.browser_download_url?.startsWith(releases + '/download/')) return false
    const url = new URL(asset.browser_download_url)
    const prefix = releases + '/download/'
    return url.href.startsWith(prefix) && !url.search && !url.hash &&
      url.href.slice(prefix.length).split('/').length === 2 &&
      url.pathname.endsWith('/' + encodeURIComponent(asset.name))
  }

  function installer(assets, os) {
    const files = assets.filter(a => !/(?:^|[-_.])(test|debug|beta|alpha|rc|nightly|unsigned|portable|uninstall)\d*(?:[-_.]|$)/i.test(a.name))
    if (os === 'android') return files.find(a => /\.apk$/i.test(a.name))
    const windows = files.filter(a => /\.exe$/i.test(a.name) && !/arm64|x86(?!_64)|ia32/i.test(a.name))
    return windows.find(a => /setup|installer/i.test(a.name)) || windows.find(a => /^ruznegar/i.test(a.name))
  }

  async function lookup() {
    const found = {}
    const timeout = AbortSignal.timeout(8000)
    for (let page = 1; ; page++) {
      const response = await fetch(api + '?per_page=100&page=' + page, {
        credentials: 'omit', referrerPolicy: 'no-referrer', cache: 'no-cache', signal: timeout
      })
      if (!response.ok) throw Error('Release list unavailable')
      const entries = await response.json()
      entries.sort((a,b) => Date.parse(b.published_at) - Date.parse(a.published_at))
      for (const release of entries) {
        if (release.draft || release.prerelease || !release.published_at) continue
        const assets = release.assets.filter(valid)
        for (const os of ['windows','android']) {
          if (found[os]) continue
          const file = installer(assets, os)
          if (file) found[os] = {file, sums: assets.find(a => a.name === 'SHA256SUMS.txt')?.browser_download_url}
        }
        if (found.windows && found.android) return found
      }
      if (entries.length < 100) return found
    }
  }

  function render(found) {
    const scanned = scan && found.windows?.file.digest === scan.dataset.digest
    if (scan) scan.hidden = !scanned
    const shared = found.windows?.sums && found.windows.sums === found.android?.sums
    if (checksums) {
      checksums.hidden = !shared
      if (shared) checksums.href = found.windows.sums
    }
    for (const link of document.querySelectorAll('[data-download]')) {
      link.href = found[link.dataset.download]?.file.browser_download_url || releases
    }
    for (const card of cards) {
      const os = card.dataset.installer
      const {file, sums} = found[os] || {}
      const version = file?.name.match(/\d+\.\d+(?:\.\d+){0,2}/)?.[0]
      card.querySelector('[data-version]').textContent = version ? 'v' + version + ' · ' : ''
      card.querySelector('[data-size]').textContent = file ? ' · ' + (file.size / 1e6).toFixed(1) + ' MB' : ''
      const original = os === 'windows' ? scanned : file?.digest === knownApk
      const note = card.querySelector('[data-note]')
      note.textContent = original ? note.dataset.note : file ? (fa ? 'نسخهٔ پایدار' : 'Stable release') : (fa ? 'مشاهدهٔ نسخه‌ها در گیت‌هاب' : 'View releases on GitHub')
      const checksum = card.querySelector('[data-sum]')
      checksum.hidden = !sums || shared
      if (sums) checksum.href = sums
    }
  }

  // Share the initial request with early clicks. Recheck on click even for long-open tabs.
  let pending
  function refresh() {
    if (!pending) pending = lookup().then(render).catch(() => render({})).finally(() => { pending = null })
    return pending
  }
  document.addEventListener('click', async event => {
    const link = event.target.closest('a[data-download]')
    if (!link || event.defaultPrevented || event.button || event.ctrlKey || event.metaKey || event.altKey || event.shiftKey) return
    event.preventDefault()
    if (link.hasAttribute('aria-busy')) return
    link.setAttribute('aria-busy','true')
    await refresh()
    link.removeAttribute('aria-busy')
    location.assign(link.href)
  })
  if (cards.length) refresh()
})()
