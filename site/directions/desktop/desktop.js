(function () {
  'use strict';
  const $ = (s, r) => (r || document).querySelector(s);
  const $$ = (s, r) => Array.from((r || document).querySelectorAll(s));
  const T = '../shared/img/toys/';
  const wide = () => innerWidth > 1100;

  // Checklist in the "Try it here" window.
  const done = new Set();
  function tick(name) {
    if (done.has(name)) return;
    done.add(name);
    const li = $(`[data-check="${name}"]`); if (li) li.classList.add('done');
  }

  const sky = SkyDriftSnow({
    canvas: $('#sky'), density: 1, cap: 12, preSettle: 0.55,
    onShake: el => { if (el.closest('.desk')) tick('shake'); },
    onBrush: () => tick('brush'),
  });
  SkyDriftDrag($('.desk'));
  $$('.desk [data-drag]').forEach(win => {
    let start = null;
    win.addEventListener('pointerdown', () => { start = win.style.transform; });
    win.addEventListener('pointerup', () => { if (win.style.transform && win.style.transform !== start) tick('drag'); });
  });

  // Tree bulbs, at the positions the app uses (tree_bulbs.json), each on its own timer.
  const BULBS = [[0.226,0.389],[0.702,0.275],[0.454,0.612],[0.573,0.741],[0.326,0.59],[0.508,0.774],[0.557,0.247],[0.184,0.284],[0.595,0.659],[0.303,0.485],[0.617,0.264],[0.709,0.575],[0.38,0.595],[0.564,0.427],[0.48,0.643],[0.552,0.643],[0.402,0.391],[0.257,0.259],[0.806,0.351],[0.308,0.384],[0.529,0.501],[0.77,0.319],[0.403,0.231],[0.736,0.307],[0.337,0.321],[0.174,0.304],[0.455,0.252],[0.297,0.241],[0.469,0.768],[0.669,0.477],[0.483,0.399],[0.245,0.382]];
  $('#bulbs').innerHTML = BULBS.map(([x, y]) => `<i style="left:${x * 100}%;top:${(1 - y) * 100}%;--d:${(1.4 + Math.random() * 2.2).toFixed(2)}s;--o:${(-Math.random() * 3).toFixed(2)}s"></i>`).join('');

  // Clock in the menu bar.
  const clock = $('#clock');
  function time() {
    const d = new Date();
    clock.textContent = d.toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short' }) + '  ' + d.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' });
  }
  time(); setInterval(time, 15000);

  // Panel open and close from the snowflake.
  const panel = $('#panel'), flake = $('#flake');
  function setPanel(open) { panel.classList.toggle('is-closed', !open); flake.setAttribute('aria-expanded', open); }
  setPanel(wide());
  flake.addEventListener('click', () => setPanel(panel.classList.contains('is-closed')));
  addEventListener('keydown', e => { if (e.key === 'Escape') { stopBury(); if (frost.alive) frost.thaw(); if (!wide()) setPanel(false); } });
  addEventListener('scroll', () => { if (scrollY > innerHeight * 0.6 && !panel.classList.contains('is-closed') && !panel.matches(':hover')) setPanel(false); }, { passive: true });

  function radio(group, btn) { $$('[role=radio]', group).forEach(b => b.setAttribute('aria-checked', b === btn)); }
  const sub = $('#panelSub');
  let season = 'winter', weather = 'snow';
  const SEASON = {
    winter: { wall: 'winter_cabin', kind: 'snow', label: 'Snowing' },
    spring: { wall: 'spring_cottage', kind: 'petals', sprites: [1, 2, 3, 4].map(i => T + `petal_${i}.webp`).concat([1, 2, 3].map(i => T + `blossom_${i}.webp`)), label: 'Blossom' },
    summer: { wall: 'summer_meadow', kind: 'butterflies', sprites: [1, 2, 3, 4, 5, 6].map(i => T + `butterfly_${i}.webp`), label: 'Butterflies' },
    autumn: { wall: 'autumn_lane', kind: 'leaves', sprites: [1, 2, 3, 4, 5, 6, 7, 8].map(i => T + `leaf_${i}.webp`), label: 'Leaves falling' },
  };
  function applySky() {
    const s = SEASON[season];
    if (season === 'winter') {
      sky.setKind(weather === 'rain' ? 'rain' : 'snow');
      sub.textContent = weather === 'rain' ? 'Raining' : weather === 'live' ? 'Live · snowing here' : 'Snowing';
    } else { sky.setKind(s.kind, s.sprites); sub.textContent = s.label; }
    sky.melt(weather === 'rain' && season === 'winter' ? 0.8 : season === 'winter' ? 0 : 1.6);
  }
  $$('[data-weather]').forEach(b => b.addEventListener('click', () => {
    radio(b.parentElement, b); weather = b.dataset.weather;
    if (weather === 'live') toast('Live follows the forecast where you are. The app asks for your location only when you pick it.');
    if (season !== 'winter') pickSeason('winter');
    applySky();
  }));
  $('#amount').addEventListener('input', e => sky.setDensity(+e.target.value));

  function pickSeason(name) {
    season = name;
    $$('[data-season]').forEach(b => b.setAttribute('aria-checked', b.dataset.season === name));
    $$('.season').forEach(b => b.classList.toggle('is-on', b.dataset.seasonPick === name));
    $('.desk').dataset.sectionWall = SEASON[name].wall;
    setWall(SEASON[name].wall);
    applySky();
  }
  $$('[data-season]').forEach(b => b.addEventListener('click', () => pickSeason(b.dataset.season)));
  $$('.season').forEach(b => b.addEventListener('click', () => { pickSeason(b.dataset.seasonPick); setWall(b.dataset.wallPick); }));
  $('#tryRain').addEventListener('click', e => {
    const on = weather !== 'rain';
    weather = on ? 'rain' : 'snow';
    radio($('.seg'), $(`[data-weather="${weather}"]`));
    if (season !== 'winter') pickSeason('winter'); else applySky();
    e.target.textContent = on ? 'Back to snow' : 'Make it rain on this page';
  });

  // Wallpaper follows the section in view.
  const wallsReady = () => setTimeout(() => $('.walls').classList.add('is-ready'), 1200);
  if (document.readyState === 'complete') wallsReady(); else addEventListener('load', wallsReady);
  const walls = new Map($$('.wall').map(w => [w.dataset.wall, w]));
  let currentWall = 'winter_cabin';
  function setWall(name) {
    if (name === currentWall || !walls.has(name)) return;
    walls.get(currentWall).classList.remove('is-on'); walls.get(name).classList.add('is-on'); currentWall = name;
  }
  const io = new IntersectionObserver(es => {
    es.forEach(e => { if (e.isIntersecting) setWall(e.target.dataset.sectionWall); });
  }, { rootMargin: '-45% 0px -45% 0px' });
  $$('[data-section-wall]').forEach(s => io.observe(s));

  // Advent row: past days show their surprise, today is ringed.
  const ADVENT = ['bauble', 'robin', 'cocoa', 'mittens', 'candycane', 'fox', 'lantern', 'cookies', 'owl', 'skates', 'penguin', 'wreath', 'snowglobe', 'gingerbreadman', 'reindeer', 'teddy', 'pudding', 'nutcracker', 'polarbear', 'train', 'rabbit', 'rockinghorse', 'gingerbreadhouse', 'presents'];
  const now = new Date(), day = now.getMonth() === 11 ? now.getDate() : 25;
  $('#advent').innerHTML = ADVENT.map((n, i) => {
    const d = i + 1, open = d <= day;
    return `<li class="${d === day ? 'today' : ''}"><span>${d}</span>${open ? `<img src="${T}advent_${n}.webp" alt="" loading="lazy">` : ''}</li>`;
  }).join('');

  // Toys.
  const toast = (() => {
    const el = $('#toast'); let timer;
    return msg => { el.textContent = msg; el.hidden = false; clearTimeout(timer); timer = setTimeout(() => { el.hidden = true; }, 4200); };
  })();
  const toyBtn = name => $(`.toy[data-toy="${name}"]`);

  const fire = $('#fire');
  function toggleFire() {
    const on = fire.hidden;
    fire.hidden = !on; toyBtn('fire').classList.toggle('is-on', on);
    const v = $('video', fire); if (on) v.play().catch(() => {}); else v.pause();
    sky.melt(on ? 0.35 : 0);
    if (on) toast('The fire slowly melts the snow on your windows.');
  }

  function plough() {
    const p = $('#plough'), dock = $('.dock'), desk = $('.desk');
    if (!p.hidden) return;
    const led = sky.ledge(dock);
    p.hidden = false;
    const dr = dock.getBoundingClientRect(), kr = desk.getBoundingClientRect();
    const from = dr.left - kr.left - 140, to = dr.right - kr.left + 30, t0 = performance.now(), dur = 4200;
    p.style.bottom = (kr.bottom - dr.top - 8) + 'px';
    (function go(now) {
      const k = Math.min(1, (now - t0) / dur), x = from + (to - from) * k;
      p.style.transform = `translateX(${x}px)`;
      if (led) {
        const blade = x + 120 - (dr.left - kr.left), i = Math.floor(blade / 4);
        for (let j = 0; j < i && j < led.cells.length; j++) led.cells[j] = Math.min(led.cells[j], 0.4);
      }
      if (k < 1) requestAnimationFrame(go); else p.hidden = true;
    })(t0);
  }

  function santa() {
    const s = $('#sleigh'); if (!s.hidden) return;
    const hero = $('.win-hero');
    s.hidden = false;
    const t0 = performance.now(), dur = 7000, W = innerWidth + 520;
    let dropped = false;
    (function go(now) {
      const k = (now - t0) / dur, x = -300 + W * k, y = 70 + Math.sin(k * 6) * 10 + k * 20;
      s.style.transform = `translate(${x}px, ${y}px)`;
      const hr = hero.getBoundingClientRect();
      if (!dropped && x + 120 > hr.left + hr.width * 0.35) { dropped = true; dropGift(hero, x + 120 - hr.left, y + 80); }
      if (k < 1) requestAnimationFrame(go); else s.hidden = true;
    })(t0);
  }
  function dropGift(win, x, fromY) {
    const g = document.createElement('img');
    g.src = T + 'gift.webp'; g.alt = ''; g.className = 'dropped-gift';
    g.style.left = Math.max(20, Math.min(win.offsetWidth - 80, x)) + 'px';
    win.appendChild(g);
    const hr = win.getBoundingClientRect(), start = fromY - hr.top, t0 = performance.now();
    (function fall(now) {
      const t = (now - t0) / 1000, y = Math.min(0, start + 0.5 * 2200 * t * t);
      g.style.transform = `translateY(${y}px)`;
      if (y < 0) requestAnimationFrame(fall);
    })(t0);
  }

  // Bury: snow rises over the whole page, then a plough clears it in bands. Click or Esc stops it.
  const bury = $('#bury'); let buryRun = null;
  function startBury() {
    if (buryRun) return;
    bury.hidden = false;
    const bands = $$('.bury-band', bury), pl = $('.bury-plough', bury);
    bands.forEach(b => { b.style.clipPath = ''; });
    pl.style.opacity = 0;
    const t0 = performance.now(), order = [1, 0, 2], dirs = [-1, 1, -1], H = innerHeight, Wd = innerWidth;
    buryRun = requestAnimationFrame(function go(now) {
      const t = (now - t0) / 1000;
      const k = Math.min(1, t / 3);
      bury.style.setProperty('--rise', `${(1 - (1 - Math.pow(1 - k, 3))) * 100}%`);
      let active = false;
      order.forEach((bi, n) => {
        const s = 4 + n * 1.8, p = Math.max(0, Math.min(1, (t - s) / 1.6)), dir = dirs[n], b = bands[bi];
        b.style.clipPath = dir > 0 ? `inset(0 0 0 ${p * 100}%)` : `inset(0 ${p * 100}% 0 0)`;
        if (p > 0 && p < 1) {
          active = true;
          const x = dir > 0 ? p * Wd - 150 : Wd - p * Wd - 50;
          pl.style.transform = `translate(${x}px, ${(bi + 0.5) * H / 3 - 60}px) scaleX(${dir})`;
        }
      });
      pl.style.opacity = active ? 1 : 0;
      if (t < 4 + 2 * 1.8 + 1.7) buryRun = requestAnimationFrame(go); else stopBury();
    });
  }
  function stopBury() { if (!buryRun) return; cancelAnimationFrame(buryRun); buryRun = null; bury.hidden = true; }
  bury.addEventListener('click', stopBury);

  const frost = SkyDriftFrost($('#frost'), { regrow: 0, brush: 54, tint: [226, 238, 250], edge: 0.9, centre: 0.42 });
  let frostTimer;
  function startFrost() {
    frost.start(); clearTimeout(frostTimer);
    toast('Scrape the frost off with your pointer. Double-click or press Esc to thaw.');
    frostTimer = setTimeout(() => frost.thaw(), 40000);
  }
  addEventListener('dblclick', () => frost.alive && frost.thaw());

  const TOYS = {
    fire: toggleFire, plough, santa,
    bury: startBury, frost: startFrost,
    shake: () => $$('.desk [data-ledge]').forEach(el => sky.shed(el)),
  };
  $$('[data-toy]').forEach(b => b.addEventListener('click', () => {
    const name = b.dataset.toy;
    if (b.closest('.tile')) scrollTo({ top: 0, behavior: 'smooth' });
    setTimeout(() => TOYS[name](), b.closest('.tile') ? 500 : 0);
    tick('toy');
  }));

  // Keep the hero windows inside the screen when the window is resized.
  addEventListener('resize', () => { if (innerWidth <= 820) $$('.desk [data-drag]').forEach(w => { w.style.transform = ''; }); });
})();
