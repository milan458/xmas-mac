// Windowpane: snow falls outside, frost covers the glass, the pointer wipes it clear.
(function () {
  'use strict';
  const $ = s => document.querySelector(s);
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const coarse = matchMedia('(pointer: coarse)').matches;

  // Snow outside the window, settling on the two sash rails and the sill.
  SkyDriftSnow({ canvas: $('#outSnow'), contained: true, root: $('#outside'), density: 1.5, wind: 14, size: 1.2, cap: 18, preSettle: 0.6 });

  // Frost on the glass.
  const hint = $('#hint');
  let userWiped = 0;
  const frost = SkyDriftFrost($('#frost'), {
    tint: [238, 244, 249], edge: 0.96, centre: 0.76, regrow: 0.03, brush: 50, reach: 1.25, seed: 11,
    onScrape() { if (++userWiped > 12) hint.classList.add('gone'); },
  });
  frost.start();

  // A hand wipes a patch first, so the idea reads before anyone moves the mouse.
  // On touch screens, where dragging scrolls the page, this is the whole demo, plus taps.
  function demoWipe() {
    const c = $('#frost').getBoundingClientRect();
    const narrow = innerWidth <= 700;
    const hbar = parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--hbar')) / 100 || 0.63;
    // Right upper pane on wide screens; lower pane on phones.
    const box = narrow
      ? { x: c.width * 0.08, y: c.height * (hbar + 0.02), w: c.width * 0.84, h: c.height * (0.96 - hbar) }
      : { x: c.width * 0.56, y: c.height * 0.08, w: c.width * 0.38, h: c.height * (hbar - 0.16) };
    const rows = narrow ? 4 : 6, pts = [];
    for (let i = 0; i <= rows; i++) {
      const y = box.y + box.h * (i / rows), dir = i % 2 ? -1 : 1;
      for (let k = 0; k <= 24; k++) {
        const t = k / 24, x = box.x + box.w * (dir > 0 ? t : 1 - t);
        pts.push([x, y + Math.sin(t * Math.PI) * box.h * 0.06]);
      }
    }
    const r = narrow ? 40 : 50;
    if (reduced) { for (const [x, y] of pts) frost.scrape(x, y, r); return; }
    let i = 0;
    (function step() {
      for (let n = 0; n < 3 && i < pts.length; n++, i++) frost.scrape(pts[i][0], pts[i][1], r);
      if (i < pts.length) requestAnimationFrame(step);
    })();
  }
  setTimeout(demoWipe, reduced ? 0 : 1100);

  // Taps scrape too.
  $('#window').addEventListener('pointerdown', e => {
    if (e.target.closest('a, button')) return;
    const c = $('#frost').getBoundingClientRect();
    frost.scrape(e.clientX - c.left, e.clientY - c.top, coarse ? 64 : 50);
    if (++userWiped > 12) hint.classList.add('gone');
  });
  if (coarse) hint.lastChild.textContent = ' Tap the glass';

  // Seasons: four small panes, each frosted until wiped.
  document.querySelectorAll('.sp').forEach((fig, i) => {
    const cv = fig.querySelector('canvas');
    const f = SkyDriftFrost(cv, { tint: [240, 245, 250], edge: 0.97, centre: 0.86, regrow: 0.05, brush: 30, reach: 1.1, seed: 21 + i * 7 });
    // When the panes come into view, one diagonal swipe on each lets its season show through.
    function peek() {
      const r = cv.getBoundingClientRect(), n = 18;
      let k = 0;
      (function step() {
        const t = k / n;
        f.scrape(r.width * (0.18 + t * 0.64), r.height * (0.72 - t * 0.5), Math.max(22, r.width * 0.11));
        if (++k <= n) reduced ? step() : requestAnimationFrame(step);
      })();
    }
    const io = new IntersectionObserver(es => {
      if (es[0].isIntersecting && !f.alive) { f.start(); io.disconnect(); setTimeout(peek, reduced ? 0 : 500 + i * 380); }
    }, { threshold: 0.4 });
    io.observe(fig);
    fig.addEventListener('pointerdown', e => {
      const r = cv.getBoundingClientRect();
      const x = e.clientX - r.left, y = e.clientY - r.top;
      // A tap clears a generous patch so a phone can see the season.
      for (let k = 0; k < 7; k++) f.scrape(x + Math.cos(k) * 26 * (k ? 1 : 0), y + Math.sin(k) * 18 * (k ? 1 : 0), 42);
    });
  });
})();
