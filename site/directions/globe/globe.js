(function () {
  'use strict';
  const $ = (s, r) => (r || document).querySelector(s);
  const $$ = (s, r) => Array.from((r || document).querySelectorAll(s));
  const T = '../shared/img/toys/';
  const globe = $('#globe'), inner = $('#globeInner');

  const sky = SkyDriftSnow({ canvas: $('#globeSky'), contained: true, root: inner, round: true, floor: 0.83, density: 3.2, size: 1.35, cap: 7, preSettle: 0.7 });

  // Drag the globe to shake it. It follows the pointer a little, then springs back.
  let held = null, lastStir = 0;
  function move(x, y, t) {
    const dx = Math.max(-90, Math.min(90, x - held.x)), dy = Math.max(-60, Math.min(60, y - held.y));
    globe.style.transform = `translate(${dx}px, ${dy}px) rotate(${dx * 0.08}deg)`;
    const dt = Math.max(0.008, (t - held.t) / 1000), vx = (x - held.px) / dt, vy = (y - held.py) / dt;
    held.px = x; held.py = y; held.t = t;
    const speed = Math.hypot(vx, vy);
    if (speed > 220 && t - lastStir > 90) { sky.stir(-vx * 0.25, -vy * 0.25, Math.min(260, speed * 0.25)); lastStir = t; }
  }
  globe.addEventListener('pointerdown', e => {
    if (e.button !== 0) return;
    held = { x: e.clientX, y: e.clientY, px: e.clientX, py: e.clientY, t: performance.now() };
    globe.setPointerCapture(e.pointerId); globe.classList.add('is-held');
  });
  globe.addEventListener('pointermove', e => { if (held) move(e.clientX, e.clientY, performance.now()); });
  const release = () => { if (!held) return; held = null; globe.classList.remove('is-held'); globe.style.transform = ''; };
  globe.addEventListener('pointerup', release); globe.addEventListener('pointercancel', release);

  // The button shakes it for you (and keyboard users), and on a phone it listens for a real shake.
  function autoShake() {
    const seq = [[-26, 4], [30, -6], [-30, 6], [24, -4], [-14, 2], [0, 0]];
    seq.forEach(([x, r], i) => setTimeout(() => {
      globe.classList.add('is-held');
      globe.style.transform = `translateX(${x}px) rotate(${r}deg)`;
      sky.stir(-x * 8, -60, 200);
      if (i === seq.length - 1) { globe.classList.remove('is-held'); globe.style.transform = ''; }
    }, i * 110));
    $$('[data-ledge]', inner).forEach(el => setTimeout(() => sky.shed(el), 120));
  }
  let motionOn = false;
  function listenMotion() {
    if (motionOn) return; motionOn = true;
    let lastShake = 0;
    addEventListener('devicemotion', e => {
      const a = e.acceleration || e.accelerationIncludingGravity; if (!a) return;
      const m = Math.hypot(a.x || 0, a.y || 0, a.z || 0) - (e.acceleration ? 0 : 9.8);
      const now = performance.now();
      if (m > 12 && now - lastShake > 350) { lastShake = now; sky.stir((a.x || 0) * -18, (a.y || 0) * 18, 220); $$('[data-ledge]', inner).forEach(el => sky.shed(el)); }
    });
  }
  $('#shake').addEventListener('click', () => {
    autoShake();
    const D = window.DeviceMotionEvent;
    if (D && typeof D.requestPermission === 'function') D.requestPermission().then(s => { if (s === 'granted') listenMotion(); }).catch(() => {});
    else if (D && matchMedia('(pointer: coarse)').matches) listenMotion();
  });

  // Seasons: change what is under the glass.
  const SEASON = {
    winter: { scene: 'winter_cabin', kind: 'snow' },
    spring: { scene: 'spring_lake', kind: 'petals', sprites: [1, 2, 3, 4].map(i => T + `petal_${i}.webp`).concat([1, 2, 3].map(i => T + `blossom_${i}.webp`)) },
    summer: { scene: 'summer_meadow', kind: 'butterflies', sprites: [1, 2, 3, 4, 5, 6].map(i => T + `butterfly_${i}.webp`) },
    autumn: { scene: 'autumn_farm', kind: 'leaves', sprites: [1, 2, 3, 4, 5, 6, 7, 8].map(i => T + `leaf_${i}.webp`) },
  };
  const scene = $('#globeScene');
  $$('.plate').forEach(p => p.addEventListener('click', () => {
    const s = SEASON[p.dataset.season];
    $$('.plate').forEach(q => q.classList.toggle('is-on', q === p));
    scrollTo({ top: 0, behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
    setTimeout(() => {
      scene.style.opacity = 0;
      setTimeout(() => {
        scene.src = `../shared/img/scenes/${s.scene}-960.webp`;
        scene.onload = () => { scene.style.opacity = 1; };
        sky.setKind(s.kind, s.sprites);
        sky.setDensity(s.kind === 'snow' ? 3.2 : 1.6);
        sky.melt(s.kind === 'snow' ? 0 : 2);
        $('.mound').style.opacity = s.kind === 'snow' ? 1 : 0;
      }, 300);
    }, 450);
  }));

  // A small pane of frost in the cabinet that you can scrape, and that grows back.
  const fa = $('#frostArt');
  if (fa) {
    const frost = SkyDriftFrost(fa, { regrow: 0.08, brush: 20, edge: 0.95, centre: 0.7, reach: 1.4, seed: 3 });
    const io = new IntersectionObserver(es => { if (es[0].isIntersecting && !frost.alive) frost.start(); });
    io.observe(fa);
  }

  // Advent box.
  const ADVENT = ['bauble', 'robin', 'cocoa', 'mittens', 'candycane', 'fox', 'lantern', 'cookies', 'owl', 'skates', 'penguin', 'wreath', 'snowglobe', 'gingerbreadman', 'reindeer', 'teddy', 'pudding', 'nutcracker', 'polarbear', 'train', 'rabbit', 'rockinghorse', 'gingerbreadhouse', 'presents'];
  const now = new Date(), day = now.getMonth() === 11 ? now.getDate() : 25;
  $('#advent').innerHTML = ADVENT.map((n, i) => {
    const d = i + 1;
    return d <= day
      ? `<li class="${d === day ? 'today' : ''}"><span>${d}</span><img src="${T}advent_${n}.webp" alt="" loading="lazy"></li>`
      : `<li class="shut"><span>${d}</span></li>`;
  }).join('');
})();
