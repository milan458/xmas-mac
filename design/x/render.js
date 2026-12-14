// Renders design/x/banner.html at 2x: design/x/banner.jpg (the painting only) and design/x/banner-name.jpg.
const { chromium } = require('playwright');
const path = require('path');

(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 1500, height: 500 }, deviceScaleFactor: 2 });
  for (const [hash, file] of [['plain', 'banner.jpg'], ['name', 'banner-name.jpg']]) {
    await page.goto(`file://${path.join(__dirname, 'banner.html')}#${hash}`);
    await page.reload();
    await page.waitForLoadState('networkidle');
    await page.waitForTimeout(300);
    const out = path.join(__dirname, file);
    await page.screenshot({ path: out, type: 'jpeg', quality: 90 });
    console.log(out);
  }
  await browser.close();
})();
