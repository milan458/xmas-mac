// Renders the brand SVGs from brand.py to PNG. Run from the repo root: node design/logo/render.js
// Then design/logo/pack.py turns the PNGs into favicon.ico and Packaging/AppIcon.icns.
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

const root = path.resolve(__dirname, '../..');
const final = path.join(root, 'design/logo/final');
const jobs = [];
for (const s of [16, 32, 64, 128, 256, 512, 1024]) jobs.push(['skydrift-app-icon.svg', s, `png/app-icon-${s}.png`]);
for (const s of [16, 32, 48, 64]) jobs.push(['favicon.svg', s, `png/favicon-${s}.png`]);
jobs.push(['skydrift-app-icon-bleed.svg', 180, 'png/apple-touch-icon.png']);
jobs.push(['skydrift-logo.svg', 0, 'png/skydrift-logo.png']);
jobs.push(['skydrift-logo-white.svg', 0, 'png/skydrift-logo-white.png']);

(async () => {
  fs.mkdirSync(path.join(final, 'png'), { recursive: true });
  const b = await chromium.launch();
  const p = await b.newPage();
  for (const [src, size, out] of jobs) {
    const svg = fs.readFileSync(path.join(final, src), 'utf8');
    // Size 0: a lockup, 1200 px wide at its own aspect ratio.
    const vb = svg.match(/viewBox="([^"]+)"/)[1].split(/\s+/).map(Number);
    const w = size || 1200, h = size || Math.round(1200 * vb[3] / vb[2]);
    await p.setViewportSize({ width: w, height: h });
    await p.setContent(`<style>html,body{margin:0;background:transparent}svg{display:block;width:${w}px;height:${h}px}</style>${svg}`);
    await p.screenshot({ path: path.join(final, out), omitBackground: true, clip: { x: 0, y: 0, width: w, height: h } });
  }
  await b.close();
  console.log('rendered', jobs.length);
})();
