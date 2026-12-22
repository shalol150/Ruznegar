# Ruznegar site

Run `node Website/build.mjs` from the repository root with Node.js 20 or newer. Serve the generated `Website/public` directory as a static website. For your own deployment, replace the download destination and contact details.

For local checks, install Playwright Core and Google Chrome, then run `node Website/check.mjs`. The test harness checks links, the interactive preview and desktop/mobile layouts. Public snapshots contain no Vercel metadata or Google ownership tags.

The recorded VirusTotal result is bound to the exact installer SHA-256. Update the hash and scan values only after checking the report for a new release. The two webfonts are bundled with their licenses in `public/assets`.

## Automatic downloads

`public/assets/downloads.js` checks public GitHub Releases on page load and again when a user clicks Download. Publish a stable release with a Windows x64 setup EXE, a signed Android APK, or both. Keep the version in each file name for display. A release with just one platform leaves the other on its last stable release. Include `SHA256SUMS.txt` for the files in that release. The previous Windows scan is hidden whenever the SHA-256 changes. No site rebuild or token is required for new downloads.

Serve the site with the `connect-src` policy in `vercel.json`. When GitHub cannot return the release list, the links open the repository’s Releases page.
