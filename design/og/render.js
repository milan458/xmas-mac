// Renders design/og/index.html to 1200 x 630 images.
//   node design/og/render.js                  -> design/og/mocks.jpg (a sheet of the scenes below, for choosing)
//   node design/og/render.js winter_village   -> site/assets/img/og.jpg over that scene
const { chromium } = require('playwright');
const path = require('path');

const SCENES = ['winter_village', 'winter_lake', 'winter_valley', 'winter_lanterns'];

(async () => {
  const pick = process.argv[2];
  const page = `file://${path.join(__dirname, 'index.html')}`;
  const browser = await chromium.launch();
  const ctx = await browser.newContext({ viewport: { width: 1200, height: 630 }, deviceScaleFactor: 1 });
  const p = await ctx.newPage();
  const shots = [];
  for (const scene of pick ? [pick] : SCENES) {
    await p.goto(`${page}#${scene}`);
    await p.reload();
    await p.waitForLoadState('networkidle');
    await p.waitForTimeout(300);
    if (pick) {
      const out = path.join(__dirname, '..', '..', 'site', 'assets', 'img', 'og.jpg');
      await p.screenshot({ path: out, type: 'jpeg', quality: 86 });
      console.log(out);
    } else {
      shots.push({ scene, png: (await p.screenshot({ type: 'png' })).toString('base64') });
    }
  }
  if (!pick) {
    // Lay the mocks out two by two, each labelled with its scene.
    const sheet = await ctx.newPage();
    await sheet.setViewportSize({ width: 2420, height: 1340 });
    await sheet.setContent(`<body style="margin:0;background:#fff;font:600 28px system-ui;display:grid;grid-template-columns:1200px 1200px;gap:0 20px">
      ${shots.map(s => `<div><div style="height:40px;line-height:40px">${s.scene}</div><img style="display:block" src="data:image/png;base64,${s.png}"></div>`).join('')}</body>`);
    const out = path.join(__dirname, 'mocks.jpg');
    await sheet.screenshot({ path: out, type: 'jpeg', quality: 85, fullPage: true });
    console.log(out);
  }
  await browser.close();
})();
