// SkyDrift page snow. One canvas, three depth layers of fine flakes with wind and sway.
// Flakes settle on the top edge of every [data-ledge] element (a strip with an uneven top, like the
// app's settled snow), ride along when the element moves slowly, and break off in clumps when it is
// shaken or dragged fast. The pointer brushes settled snow off. Rain streaks melt it; petals, leaves
// and butterflies use the app's own pictures.
//
//   const sky = SkyDriftSnow({ canvas, density: 1 });
//   sky.setKind('rain'); sky.setDensity(0.6); sky.shed(el); sky.melt(0.5);
(function () {
  'use strict';
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const CELL = 4;

  function stamp(size, alpha) {
    const c = document.createElement('canvas');
    c.width = c.height = size;
    const g = c.getContext('2d');
    const r = size / 2;
    const grad = g.createRadialGradient(r, r, 0, r, r, r);
    grad.addColorStop(0, `rgba(255,255,255,${alpha})`);
    grad.addColorStop(0.42, `rgba(250,252,255,${alpha * 0.92})`);
    grad.addColorStop(0.7, `rgba(240,246,255,${alpha * 0.35})`);
    grad.addColorStop(1, 'rgba(255,255,255,0)');
    g.fillStyle = grad;
    g.fillRect(0, 0, size, size);
    return c;
  }
  const FLAKE = stamp(32, 1);
  const CLUMP = (() => {
    const c = document.createElement('canvas'); c.width = c.height = 32;
    const g = c.getContext('2d');
    const grad = g.createRadialGradient(13, 12, 1, 16, 16, 15);
    grad.addColorStop(0, '#ffffff'); grad.addColorStop(0.65, '#f4f8ff'); grad.addColorStop(0.9, '#cfdcec');
    grad.addColorStop(1, 'rgba(200,215,235,0)');
    g.fillStyle = grad; g.beginPath(); g.arc(16, 16, 15, 0, 7); g.fill();
    return c;
  })();

  function load(src) { const i = new Image(); i.decoding = 'async'; i.src = src; return i; }

  window.SkyDriftSnow = function (opts) {
    const canvas = opts.canvas;
    const ctx = canvas.getContext('2d');
    const contained = !!opts.contained; // canvas sized to its parent instead of the viewport
    let W = 0, H = 0, dpr = 1, running = true, visible = true;
    let density = opts.density ?? 1, windBase = opts.wind ?? 0, kind = opts.kind || 'snow';
    let sprites = (opts.sprites || []).map(load);
    let flakes = [], clumps = [], splashes = [];
    let gust = 0, gustTarget = 0, gustTimer = 0, t = 0, last = performance.now();
    const ledges = new Map();
    const pointer = { x: -1e4, y: -1e4, px: -1e4, py: -1e4, vx: 0, vy: 0, active: false };
    const cap0 = opts.cap ?? 12;

    function resize() {
      dpr = Math.min(2, window.devicePixelRatio || 1);
      const r = contained ? canvas.parentElement.getBoundingClientRect() : { width: innerWidth, height: innerHeight };
      W = Math.max(1, Math.round(r.width)); H = Math.max(1, Math.round(r.height));
      canvas.width = W * dpr; canvas.height = H * dpr;
      canvas.style.width = W + 'px'; canvas.style.height = H + 'px';
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
      fill();
    }
    function wanted() {
      const base = kind === 'snow' ? W * H / 5200 : kind === 'rain' ? W * H / 7000 : W * H / 42000;
      const cap = kind === 'snow' ? 340 : kind === 'rain' ? 260 : 46;
      return Math.round(Math.min(cap, base) * density * (reduced ? 0.35 : 1));
    }
    function fill() {
      const n = wanted();
      while (flakes.length < n) flakes.push(make(true));
      if (flakes.length > n) flakes.length = n;
    }
    function make(anywhere) {
      const depth = Math.random();
      const f = {
        x: Math.random() * W, y: anywhere ? Math.random() * H : -20 - Math.random() * 40,
        depth, phase: Math.random() * 6.283, spin: (Math.random() - 0.5) * 2, rot: Math.random() * 6.283,
        vx: 0,
      };
      if (kind === 'snow') {
        f.r = (0.7 + depth * depth * 2.6) * (opts.size || 1);
        f.vy = (16 + depth * 42 + Math.random() * 10) * (reduced ? 0.5 : 1);
        f.a = 0.38 + depth * 0.6;
      } else if (kind === 'rain') {
        f.len = 8 + depth * 16; f.vy = 520 + depth * 520; f.a = 0.18 + depth * 0.35;
      } else {
        f.img = sprites[(Math.random() * sprites.length) | 0];
        f.size = (kind === 'butterflies' ? 22 : 14) + depth * (kind === 'butterflies' ? 22 : 16);
        f.vy = kind === 'butterflies' ? -8 - depth * 14 : 22 + depth * 30;
        f.a = 0.65 + depth * 0.35;
        if (kind === 'butterflies') { f.y = anywhere ? Math.random() * H : H + 30; f.flap = Math.random() * 6; }
      }
      return f;
    }

    // Ledges: a height per 4 px cell along the top edge, kept in element coordinates.
    function scan() {
      const root = opts.root || document;
      root.querySelectorAll('[data-ledge]').forEach(el => {
        if (!ledges.has(el)) { const cs = getComputedStyle(el); ledges.set(el, { el, cells: [], cap: +el.dataset.cap || cap0, hist: [], rect: null, doc: null, shedT: 0, rad: parseFloat(cs.borderTopLeftRadius) || 0, z0: +cs.zIndex || 0 }); }
      });
      for (const [el] of ledges) if (!el.isConnected) ledges.delete(el);
    }
    function zOf(l) { return l.el.dataset.z ? +l.el.dataset.z : l.z0; }

    function measure(cr) {
      const list = [];
      for (const l of ledges.values()) {
        const r = l.el.getBoundingClientRect();
        if (!r.width) { l.rect = null; continue; }
        const x = r.left - cr.left, y = r.top - cr.top;
        const n = Math.max(1, Math.round(r.width / CELL));
        if (l.cells.length !== n) { const old = l.cells; l.cells = new Float32Array(n); for (let i = 0; i < Math.min(n, old.length); i++) l.cells[i] = old[i]; }
        const rad = l.rad;
        const docX = r.left + scrollX, docY = r.top + scrollY;
        if (l.doc) {
          const dt = Math.max(1 / 240, l.dtSince || 1 / 60);
          const vx = (docX - l.doc.x) / dt, vy = (docY - l.doc.y) / dt;
          l.hist.push({ t, vx, vy }); while (l.hist.length && t - l.hist[0].t > 0.45) l.hist.shift();
          l.vx = vx; l.vy = vy;
        }
        l.doc = { x: docX, y: docY };
        l.rect = { x, y, w: r.width, h: r.height, rad };
        l.z = zOf(l);
        if (x + r.width > -20 && x < W + 20 && y > -60 && y < H + 40) list.push(l);
      }
      return list;
    }
    function covered(l, list, px, py) {
      for (const m of list) {
        if (m === l || m.z <= l.z || !m.rect) continue;
        const r = m.rect;
        if (px >= r.x && px <= r.x + r.w && py >= r.y - 2 && py <= r.y + r.h) return true;
      }
      return false;
    }
    function capAt(l, i) {
      const n = l.cells.length, edge = Math.min(i, n - 1 - i) * CELL;
      const taper = Math.max(6, (l.rect ? l.rect.rad : 0) + 4);
      return l.cap * Math.min(1, 0.25 + edge / (taper * 3));
    }
    function deposit(l, x, amt) {
      const i = Math.round(x / CELL);
      for (let k = -2; k <= 2; k++) {
        const j = i + k; if (j < 0 || j >= l.cells.length) continue;
        const w = k === 0 ? 1 : Math.abs(k) === 1 ? 0.55 : 0.2;
        l.cells[j] = Math.min(capAt(l, j), l.cells[j] + amt * w);
      }
    }

    function shake(l, force) {
      // Turn the pile into clumps that tumble off, keeping a little dusting.
      const r = l.rect; if (!r) return;
      const keep = force ? 0.05 : 0.3;
      for (let i = 0; i < l.cells.length; i += 2) {
        const h = l.cells[i]; if (h < 0.8) continue;
        if (!reduced && clumps.length < 420) {
          const n = h > 6 ? 2 : 1;
          for (let k = 0; k < n; k++) clumps.push({
            x: r.x + i * CELL + Math.random() * CELL * 2, y: r.y - h * Math.random(),
            vx: (l.vx || 0) * 0.25 + (Math.random() - 0.5) * 120, vy: Math.min(0, (l.vy || 0) * 0.2) - Math.random() * 80,
            r: 1.6 + Math.min(5, h * 0.35) * (0.6 + Math.random() * 0.6), life: 0, spin: Math.random(),
          });
        }
        l.cells[i] *= keep; if (i + 1 < l.cells.length) l.cells[i + 1] *= keep;
      }
      l.shedT = t;
      opts.onShake && opts.onShake(l.el);
    }

    function step(dt, list) {
      t += dt;
      gustTimer -= dt;
      if (gustTimer <= 0) { gustTarget = (Math.random() - 0.4) * 60; gustTimer = 3 + Math.random() * 5; }
      gust += (gustTarget - gust) * Math.min(1, dt * 0.6);
      const wind = windBase + gust;
      const pv = Math.hypot(pointer.vx, pointer.vy);
      let quota = wanted(), extra = flakes.length - quota;
      const respawn = (fi, nf) => { if (extra > 0) { flakes[fi] = null; extra--; } else flakes[fi] = nf || make(false); };

      for (let fi = 0; fi < flakes.length; fi++) {
        const f = flakes[fi];
        if (!f) continue;
        const py = f.y;
        if (f.kx || f.ky) {
          f.x += f.kx * dt; f.y += f.ky * dt;
          const damp = Math.max(0, 1 - dt * 0.9); f.kx *= damp; f.ky = f.ky * damp + 30 * dt;
          if (Math.abs(f.kx) < 2 && Math.abs(f.ky) < 2) f.kx = f.ky = 0;
          if (opts.round) { // keep swirling flakes inside a round globe
            const cx = W / 2, cy = H / 2, R = Math.min(W, H) / 2 - 4, dx = f.x - cx, dy = f.y - cy, d = Math.hypot(dx, dy);
            if (d > R) { f.x = cx + dx / d * R; f.y = cy + dy / d * R; const dot = (f.kx * dx + f.ky * dy) / d; f.kx -= 1.6 * dot * dx / d; f.ky -= 1.6 * dot * dy / d; }
          }
        }
        if (kind === 'snow') {
          f.phase += dt * (0.8 + f.depth);
          f.x += (wind * (0.35 + f.depth) + Math.sin(f.phase) * (8 + f.depth * 10)) * dt;
          f.y += f.vy * dt;
          // The pointer nudges nearby flakes.
          const dx = f.x - pointer.x, dy = f.y - pointer.y, d2 = dx * dx + dy * dy;
          if (pv > 40 && d2 < 3600) { f.x += pointer.vx * dt * 0.5; f.y += pointer.vy * dt * 0.3; }
        } else if (kind === 'rain') {
          f.x += (wind * 2.5 + 40) * dt; f.y += f.vy * dt;
        } else if (kind === 'butterflies') {
          f.phase += dt * 0.9; f.flap += dt * (9 + f.depth * 5);
          f.x += (Math.sin(f.phase) * 40 + wind * 0.3) * dt; f.y += (f.vy + Math.cos(f.phase * 1.7) * 22) * dt;
        } else {
          f.phase += dt * (0.6 + f.depth * 0.5); f.rot += f.spin * dt;
          f.x += (wind * (0.6 + f.depth) + Math.sin(f.phase) * 30) * dt; f.y += f.vy * dt;
        }
        // Landing on a ledge top.
        if (kind === 'snow' || kind === 'rain') {
          for (const l of list) {
            const r = l.rect; if (!r || f.x < r.x || f.x > r.x + r.w) continue;
            const ci = Math.round((f.x - r.x) / CELL), top = r.y - (l.cells[ci] || 0);
            if (py <= top && f.y > top) {
              if (covered(l, list, f.x, r.y)) continue;
              if (kind === 'snow') {
                if (f.depth > 0.35) { deposit(l, f.x - r.x, 0.06 + f.depth * 0.1); respawn(fi); }
              } else {
                if (splashes.length < 80) splashes.push({ x: f.x, y: top, life: 0 });
                const i = Math.round((f.x - r.x) / CELL);
                for (let k = -3; k <= 3; k++) if (l.cells[i + k] > 0) l.cells[i + k] = Math.max(0, l.cells[i + k] - 0.05);
                respawn(fi);
              }
              break;
            }
          }
        }
        if (flakes[fi] === f && (f.y > (opts.floor ? H * opts.floor + Math.sin(f.x * 0.02) * 6 : H + 30) || f.x < -60 || f.x > W + 60 || (kind === 'butterflies' && f.y < -60))) {
          const nf = make(false);
          if (f.x < -60) nf.x = W + 20; else if (f.x > W + 60) nf.x = -20;
          respawn(fi, nf);
        }
      }
      if (flakes.indexOf(null) >= 0) flakes = flakes.filter(Boolean);

      for (const l of list) {
        const r = l.rect;
        // Shake: fast movement, or quick reversals while dragging.
        const speed = Math.hypot(l.vx || 0, l.vy || 0);
        let rev = 0;
        for (let i = 2; i < l.hist.length; i++) if (Math.sign(l.hist[i].vx) !== Math.sign(l.hist[i - 2].vx) && Math.abs(l.hist[i].vx) > 260) rev++;
        if ((speed > 1500 || rev >= 2) && t - l.shedT > 0.25) shake(l, speed > 2600);
        // Pointer brushing the pile.
        if (pv > 60 && pointer.x > r.x && pointer.x < r.x + r.w) {
          const ci = Math.round((pointer.x - r.x) / CELL), h = l.cells[ci] || 0;
          if (pointer.y > r.y - h - 8 && pointer.y < r.y + 6) {
            if (h > 1.5 && opts.onBrush) opts.onBrush(l.el);
            for (let k = -3; k <= 3; k++) {
              const j = ci + k; if (j < 0 || j >= l.cells.length || l.cells[j] < 0.5) continue;
              const take = l.cells[j] * 0.7;
              l.cells[j] -= take;
              if (!reduced && clumps.length < 420 && take > 1) clumps.push({ x: r.x + j * CELL, y: r.y - take, vx: pointer.vx * 0.35 + (Math.random() - 0.5) * 60, vy: -Math.abs(pointer.vy) * 0.1 - 60 - Math.random() * 80, r: 1.2 + take * 0.25, life: 0, spin: Math.random() });
            }
          }
        }
        // Settle: smooth the pile a little so it reads as a drift, not a bar chart.
        if (((t * 60) | 0) % 6 === 0) {
          const c = l.cells;
          for (let i = 1; i < c.length - 1; i++) { const avg = (c[i - 1] + c[i + 1]) / 2; if (c[i] > avg + 1.4) { const d = (c[i] - avg) * 0.25; c[i] -= d; c[i - 1] += d / 2; c[i + 1] += d / 2; } }
        }
        if (l.melt) for (let i = 0; i < l.cells.length; i++) l.cells[i] = Math.max(0, l.cells[i] - l.melt * dt);
      }

      for (let i = clumps.length - 1; i >= 0; i--) {
        const c = clumps[i];
        c.life += dt; c.vy += 1300 * dt; c.vx *= 1 - dt * 0.6;
        const py = c.y; c.x += c.vx * dt; c.y += c.vy * dt;
        let landed = false;
        if (c.vy > 0) for (const l of list) {
          const r = l.rect; if (!r || c.x < r.x || c.x > r.x + r.w) continue;
          const ci = Math.round((c.x - r.x) / CELL), top = r.y - (l.cells[ci] || 0);
          if (py <= top && c.y > top && t - l.shedT > 0.4 && !covered(l, list, c.x, r.y)) { deposit(l, c.x - r.x, c.r * 0.5); landed = true; break; }
        }
        if (landed || c.y > H + 20 || c.life > 6) clumps.splice(i, 1);
      }
      for (let i = splashes.length - 1; i >= 0; i--) { splashes[i].life += dt; if (splashes[i].life > 0.25) splashes.splice(i, 1); }
      pointer.vx *= 0.85; pointer.vy *= 0.85;
    }

    function drawPile(l, list) {
      const r = l.rect, c = l.cells, n = c.length;
      let max = 0; for (let i = 0; i < n; i++) if (c[i] > max) max = c[i];
      if (max < 0.35) return;
      const hidden = new Uint8Array(n);
      for (const m of list) {
        if (m === l || m.z <= l.z || !m.rect) continue;
        const q = m.rect; if (r.y < q.y - 2 - l.cap || r.y > q.y + q.h) continue;
        for (let i = 0; i < n; i++) { const x = r.x + i * CELL; if (x >= q.x && x <= q.x + q.w) hidden[i] = 1; }
      }
      // Runs of visible cells become one shape each.
      let i = 0;
      while (i < n) {
        while (i < n && (hidden[i] || c[i] < 0.35)) i++;
        if (i >= n) break;
        const s = i; while (i < n && !hidden[i] && c[i] >= 0.35) i++;
        const e = i - 1;
        ctx.beginPath();
        ctx.moveTo(r.x + s * CELL, r.y + 1);
        for (let k = s; k <= e; k++) {
          const wob = Math.sin(k * 1.7 + l.cap) * 0.35 + Math.sin(k * 0.53) * 0.4;
          ctx.lineTo(r.x + k * CELL + CELL / 2, r.y - Math.max(0, c[k] + (c[k] > 1.5 ? wob : 0)));
        }
        ctx.lineTo(r.x + (e + 1) * CELL, r.y + 1);
        ctx.closePath();
        ctx.save();
        ctx.shadowColor = 'rgba(40,60,100,0.28)'; ctx.shadowBlur = 3; ctx.shadowOffsetY = 1.5;
        ctx.fillStyle = l.el.dataset.snow || '#fbfdff';
        ctx.fill();
        ctx.restore();
        // A faint blue underside where the snow meets the edge.
        ctx.fillStyle = 'rgba(170,195,225,0.45)';
        ctx.fillRect(r.x + s * CELL, r.y - 0.5, (e - s + 1) * CELL, 1.2);
      }
    }

    function draw(list) {
      ctx.clearRect(0, 0, W, H);
      for (const l of list) drawPile(l, list);
      if (kind === 'snow') {
        for (const f of flakes) {
          ctx.globalAlpha = f.a;
          const s = f.r * 2.6;
          ctx.drawImage(FLAKE, f.x - s / 2, f.y - s / 2, s, s);
        }
      } else if (kind === 'rain') {
        ctx.lineCap = 'round';
        for (const f of flakes) {
          ctx.globalAlpha = f.a;
          ctx.strokeStyle = 'rgba(215,230,255,1)'; ctx.lineWidth = 0.6 + f.depth * 0.9;
          ctx.beginPath(); ctx.moveTo(f.x, f.y); ctx.lineTo(f.x - f.len * 0.08, f.y - f.len); ctx.stroke();
        }
        ctx.globalAlpha = 0.5; ctx.strokeStyle = 'rgba(220,235,255,1)'; ctx.lineWidth = 0.8;
        for (const s of splashes) { const k = s.life / 0.25; ctx.beginPath(); ctx.ellipse(s.x, s.y, 2 + k * 6, 0.8 + k * 1.5, 0, Math.PI, 0); ctx.stroke(); }
      } else {
        for (const f of flakes) {
          if (!f.img || !f.img.complete || !f.img.naturalWidth) continue;
          ctx.globalAlpha = f.a;
          const ar = f.img.naturalHeight / f.img.naturalWidth;
          ctx.save(); ctx.translate(f.x, f.y);
          if (kind === 'butterflies') { ctx.rotate(Math.sin(f.phase) * 0.25); ctx.scale(0.35 + Math.abs(Math.sin(f.flap)) * 0.65, 1); }
          else ctx.rotate(f.rot);
          ctx.drawImage(f.img, -f.size / 2, -f.size * ar / 2, f.size, f.size * ar);
          ctx.restore();
        }
      }
      ctx.globalAlpha = 1;
      for (const c of clumps) { const s = c.r * 2.4; ctx.drawImage(CLUMP, c.x - s / 2, c.y - s / 2, s, s); }
    }

    function frame(now) {
      if (!running) return;
      requestAnimationFrame(frame);
      const dt = Math.min(0.05, (now - last) / 1000); last = now;
      if (!visible || document.hidden) return;
      for (const l of ledges.values()) l.dtSince = dt;
      const cr = contained ? canvas.getBoundingClientRect() : { left: 0, top: 0 };
      const list = measure(cr);
      step(dt, list);
      draw(list);
    }

    addEventListener('resize', resize);
    addEventListener('pointermove', e => {
      const cr = contained ? canvas.getBoundingClientRect() : { left: 0, top: 0 };
      const x = e.clientX - cr.left, y = e.clientY - cr.top;
      if (pointer.active) { pointer.vx = pointer.vx * 0.5 + (x - pointer.x) * 30; pointer.vy = pointer.vy * 0.5 + (y - pointer.y) * 30; }
      pointer.x = x; pointer.y = y; pointer.active = true;
    }, { passive: true });
    if (contained && 'IntersectionObserver' in window) new IntersectionObserver(es => { visible = es[0].isIntersecting; }).observe(canvas.parentElement);
    if (contained && 'ResizeObserver' in window) new ResizeObserver(resize).observe(canvas.parentElement);
    new MutationObserver(scan).observe(opts.root || document.body, { childList: true, subtree: true });

    scan(); resize(); requestAnimationFrame(frame);
    // Start with a light dusting so the first viewport already shows settled snow.
    if (opts.preSettle !== false) {
      const cr = contained ? canvas.getBoundingClientRect() : { left: 0, top: 0 };
      const list = measure(cr);
      for (const l of list) for (let i = 0; i < l.cells.length; i++) l.cells[i] = capAt(l, i) * (opts.preSettle ?? 0.45) * (0.75 + 0.25 * Math.sin(i * 0.31) * Math.sin(i * 0.11 + 1));
    }

    return {
      setKind(k, s) { kind = k; if (s) sprites = s.map(load); flakes = []; fill(); },
      get kind() { return kind; },
      setDensity(d) { density = d; fill(); },
      setWind(w) { windBase = w; },
      stir(vx, vy, s) {
        // Shake the globe: every flake gets a kick, plus a burst of snow lifted from the floor.
        const n = Math.round(flakes.length * 0.6);
        for (let i = 0; i < n && flakes.length < 700; i++) { const f = make(true); f.y = H * (0.55 + Math.random() * 0.45); flakes.push(f); }
        for (const f of flakes) { f.kx = (f.kx || 0) + vx * 0.5 + (Math.random() - 0.5) * s * 2; f.ky = (f.ky || 0) + vy * 0.5 - Math.random() * s * 1.4; }
      },
      shed(el) { const l = ledges.get(el); if (l) { if (!l.rect) measure(contained ? canvas.getBoundingClientRect() : { left: 0, top: 0 }); shake(l, true); } },
      melt(rate, el) { for (const l of ledges.values()) if (!el || l.el === el) l.melt = rate; },
      ledge(el) { return ledges.get(el); },
      fill(amount) { for (const l of ledges.values()) for (let i = 0; i < l.cells.length; i++) l.cells[i] = capAt(l, i) * amount; },
      rescan: scan,
      pause() { running = false; }, resume() { if (!running) { running = true; last = performance.now(); requestAnimationFrame(frame); } },
      reduced,
    };
  };

  // Drag any [data-drag] element by its [data-handle]. The engine sees the motion and sheds snow.
  window.SkyDriftDrag = function (root, onFocus) {
    let zTop = 10;
    (root || document).querySelectorAll('[data-drag]').forEach(win => {
      const handle = win.querySelector('[data-handle]') || win;
      let sx = 0, sy = 0, ox = 0, oy = 0, drag = false;
      const pos = () => { const m = /translate\(([-\d.]+)px,\s*([-\d.]+)px\)/.exec(win.style.transform || ''); return m ? [+m[1], +m[2]] : [0, 0]; };
      handle.style.touchAction = 'none';
      handle.addEventListener('pointerdown', e => {
        if (e.button !== 0 || e.target.closest('button, a, input, [role=slider]')) return;
        drag = true; [ox, oy] = pos(); sx = e.clientX; sy = e.clientY;
        handle.setPointerCapture(e.pointerId); win.classList.add('is-dragging');
        win.style.zIndex = ++zTop; win.dataset.z = zTop; onFocus && onFocus(win);
      });
      handle.addEventListener('pointermove', e => {
        if (!drag) return;
        win.style.transform = `translate(${ox + e.clientX - sx}px, ${oy + e.clientY - sy}px)`;
      });
      const end = () => { drag = false; win.classList.remove('is-dragging'); };
      handle.addEventListener('pointerup', end); handle.addEventListener('pointercancel', end);
      win.addEventListener('pointerdown', () => { if (+win.dataset.z !== zTop) { win.style.zIndex = ++zTop; win.dataset.z = zTop; onFocus && onFocus(win); } });
    });
  };

  // The flame clip: alpha WebM where supported; the MP4 fallback (Safari) is flame on black, screened.
  function markFlames() { document.querySelectorAll('video').forEach(v => v.addEventListener('loadeddata', () => { if (/\.mp4/.test(v.currentSrc)) v.classList.add('is-mp4'); })); }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', markFlames); else markFlames();
})();
