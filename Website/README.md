# Ruznegar site

Run `node Website/build.mjs` from the repository root with Node.js 20 or newer. Serve the generated `Website/public` directory as a static website. When a local Windows installer is absent, the page links to the release on the official website. For your own deployment, replace the download destination and contact details.

For local checks, install Playwright Core and Google Chrome, then run `node Website/check.mjs`. The test harness checks links, the interactive preview and desktop/mobile layouts. Public snapshots contain no Vercel metadata or Google ownership tags.

The recorded VirusTotal result is bound to the exact installer SHA-256. Update the hash and scan values only after checking the report for a new release. The two webfonts are bundled with their licenses in `public/assets`.
