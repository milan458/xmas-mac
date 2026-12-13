// Frost on glass, after the app's Frost toy: fern crystals thicker at the edges, scraped off by the
// pointer with a soft brush, slowly growing back (or thawing away).
//
//   const frost = SkyDriftFrost(canvas, { tint: [232, 242, 252], edge: 0.9, centre: 0.45, regrow: 0.04 });
//   frost.start(); frost.thaw(); frost.cleared() -> 0..1
(function () {
  'use strict';
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;

  function rand(seed) { let s = seed >>> 0; return () => ((s = (s * 1664525 + 1013904223) >>> 0) / 4294967296); }

  function paintFrost(w, h, o) {
    const c = document.createElement('canvas'); c.width = w; c.height = h;
    const g = c.getContext('2d');
    const R = rand(o.seed || 7);
    const [r, gg, b] = o.tint;
    // A sheet that is thin in the middle and thick at the edges.
    const grad = g.createRadialGradient(w / 2, h / 2, Math.min(w, h) * 0.12, w / 2, h / 2, Math.hypot(w, h) * 0.55);
    grad.addColorStop(0, `rgba(${r},${gg},${b},${o.centre})`);
    grad.addColorStop(0.65, `rgba(${r},${gg},${b},${(o.centre + o.edge) / 2})`);
    grad.addColorStop(1, `rgba(${r},${gg},${b},${o.edge})`);
    g.fillStyle = grad; g.fillRect(0, 0, w, h);
    // Grain.
    const n = Math.round(w * h / 90);
    for (let i = 0; i < n; i++) {
      g.fillStyle = `rgba(255,255,255,${0.08 + R() * 0.22})`;
      const s = R() < 0.9 ? 1 : 2;
      g.fillRect(R() * w, R() * h, s, s);
    }
    // Fern crystals, growing in from the edges.
    g.lineCap = 'round';
    function branch(x, y, a, len, width, depth) {
      if (depth > 5 || len < 3) return;
      const x2 = x + Math.cos(a) * len, y2 = y + Math.sin(a) * len;
      g.strokeStyle = `rgba(255,255,255,${0.28 + 0.4 / (depth + 1)})`;
      g.lineWidth = width;
      g.beginPath(); g.moveTo(x, y); g.lineTo(x2, y2); g.stroke();
      const steps = 3 + ((R() * 4) | 0);
      for (let k = 1; k <= steps; k++) {
        const t = k / (steps + 1), bx = x + (x2 - x) * t, by = y + (y2 - y) * t, bl = len * (0.42 - t * 0.22);
        branch(bx, by, a + 1.05 + (R() - 0.5) * 0.3, bl, width * 0.62, depth + 1);
        branch(bx, by, a - 1.05 + (R() - 0.5) * 0.3, bl, width * 0.62, depth + 1);
      }
      branch(x2, y2, a + (R() - 0.5) * 0.5, len * 0.55, width * 0.7, depth + 1);
    }
    const seeds = Math.round((w + h) / 26);
    g.shadowColor = 'rgba(255,255,255,0.6)'; g.shadowBlur = 2;
    for (let i = 0; i < seeds; i++) {
      const side = (R() * 4) | 0;
      let x, y, a;
      if (side === 0) { x = R() * w; y = -4; a = Math.PI / 2; }
      else if (side === 1) { x = w + 4; y = R() * h; a = Math.PI; }
      else if (side === 2) { x = R() * w; y = h + 4; a = -Math.PI / 2; }
      else { x = -4; y = R() * h; a = 0; }
      a += (R() - 0.5) * 1.1;
      const len = (Math.min(w, h) * (0.06 + R() * 0.16)) * (o.reach || 1);
      branch(x, y, a, len, 1.6 + R() * 1.2, 0);
    }
    return c;
  }

  window.SkyDriftFrost = function (canvas, opts) {
    const o = Object.assign({ tint: [232, 242, 252], edge: 0.92, centre: 0.5, regrow: 0.05, brush: 46, reach: 1, seed: 7 }, opts || {});
    const ctx = canvas.getContext('2d');
    let W = 0, H = 0, dpr = 1, tex = null, alive = false, thawing = 0, last = 0, scraped = 0, raf = 0;
    const host = o.host || canvas;
    function size() {
      dpr = Math.min(2, devicePixelRatio || 1);
      const r = canvas.getBoundingClientRect();
      W = Math.max(1, Math.round(r.width)); H = Math.max(1, Math.round(r.height));
      canvas.width = W * dpr; canvas.height = H * dpr;
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
      tex = paintFrost(W, H, o);
      ctx.globalCompositeOperation = 'source-over'; ctx.globalAlpha = 1;
      ctx.clearRect(0, 0, W, H); ctx.drawImage(tex, 0, 0);
    }
    function scrape(x, y, rad) {
      ctx.save();
      ctx.globalCompositeOperation = 'destination-out';
      const g = ctx.createRadialGradient(x, y, 0, x, y, rad);
      g.addColorStop(0, 'rgba(0,0,0,1)'); g.addColorStop(0.55, 'rgba(0,0,0,0.92)'); g.addColorStop(1, 'rgba(0,0,0,0)');
      ctx.fillStyle = g; ctx.beginPath(); ctx.arc(x, y, rad, 0, 7); ctx.fill();
      ctx.restore();
      scraped += rad * rad * 2.2 / (W * H);
    }
    let lx = null, ly = null;
    function onMove(e) {
      if (!alive) return;
      const r = canvas.getBoundingClientRect();
      const x = e.clientX - r.left, y = e.clientY - r.top;
      if (x < -o.brush || y < -o.brush || x > W + o.brush || y > H + o.brush) { lx = null; return; }
      if (lx === null) { lx = x; ly = y; }
      const d = Math.hypot(x - lx, y - ly), steps = Math.max(1, Math.ceil(d / (o.brush * 0.3)));
      for (let i = 1; i <= steps; i++) scrape(lx + (x - lx) * i / steps, ly + (y - ly) * i / steps, o.brush);
      lx = x; ly = y;
      o.onScrape && o.onScrape();
    }
    function tick(now) {
      raf = requestAnimationFrame(tick);
      const dt = Math.min(0.05, (now - (last || now)) / 1000); last = now;
      if (document.hidden) return;
      if (thawing) {
        thawing -= dt;
        canvas.style.opacity = Math.max(0, thawing / 2.4);
        if (thawing <= 0) { stop(); o.onThawed && o.onThawed(); }
        return;
      }
      if (o.regrow > 0 && !reduced) {
        // Frost creeps back over the scraped glass.
        ctx.save(); ctx.globalAlpha = o.regrow * dt; ctx.drawImage(tex, 0, 0); ctx.restore();
        scraped = Math.max(0, scraped - o.regrow * dt * 0.6);
      }
    }
    function stop() { alive = false; cancelAnimationFrame(raf); canvas.hidden = true; canvas.style.opacity = ''; thawing = 0; }
    addEventListener('pointermove', onMove, { passive: true });
    addEventListener('pointerleave', () => { lx = null; });
    addEventListener('resize', () => { if (alive) size(); });
    return {
      start() { canvas.hidden = false; canvas.style.opacity = ''; size(); alive = true; scraped = 0; thawing = 0; last = 0; cancelAnimationFrame(raf); raf = requestAnimationFrame(tick); },
      thaw() { if (alive && !thawing) thawing = 2.4; },
      stop,
      scrape,
      get alive() { return alive; },
      cleared() { return Math.min(1, scraped); },
    };
  };
})();
