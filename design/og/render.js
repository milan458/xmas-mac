// Renders design/og/index.html to 1200 x 630 images.
//   node design/og/render.js            -> design/og/mock-{a,b,c,d}.png (for choosing)
//   node design/og/render.js b          -> site/assets/img/og.jpg from version b
const { chromium } = require('playwright');
const path = require('path');

(async () => {
  const pick = process.argv[2];
  const page = `file://${path.join(__dirname, 'index.html')}`;
  const browser = await chromium.launch();
  const ctx = await browser.newContext({ viewport: { width: 1200, height: 630 }, deviceScaleFactor: 1 });
  const p = await ctx.newPage();
  for (const v of pick ? [pick] : ['a', 'b', 'c', 'd']) {
    await p.goto(`${page}#${v}`);
    await p.reload();
    await p.evaluate(() => document.fonts.ready);
    await p.waitForTimeout(400);
    const out = pick
      ? path.join(__dirname, '..', '..', 'site', 'assets', 'img', 'og.jpg')
      : path.join(__dirname, `mock-${v}.png`);
    await p.screenshot({ path: out, type: pick ? 'jpeg' : 'png', quality: pick ? 86 : undefined });
    console.log(out);
  }
  await browser.close();
})();
