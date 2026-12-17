// Forecast: the page's sky moves through the year as you scroll, and the weather on it follows.
(function () {
  'use strict';
  const $ = s => document.querySelector(s), $$ = s => [...document.querySelectorAll(s)];
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const T = 'assets/img/toys/';
  const SPRITES = {
    petals: [1, 2, 3, 4].map(i => T + `petal_${i}.webp`).concat([1, 2, 3].map(i => T + `blossom_${i}.webp`)),
    butterflies: [1, 2, 3, 4, 5, 6].map(i => T + `butterfly_${i}.webp`),
    leaves: [1, 2, 3, 4, 5, 6, 7, 8].map(i => T + `leaf_${i}.webp`),
  };
  const MELT = { snow: 0, rain: 0.8, petals: 1.6, butterflies: 1.6, leaves: 1.6, none: 0.4 };

  const sky = SkyDriftSnow({ canvas: $('#weather'), density: 1, cap: 11, preSettle: 0.5 });
  let kind = 'snow';
  function setKind(k) {
    if (k === kind) return;
    kind = k;
    if (k === 'none') sky.setDensity(0);
    else { sky.setDensity(k === 'rain' ? 1.4 : 1); sky.setKind(k, SPRITES[k]); }
    sky.melt(MELT[k]);
  }

  // Sky layers, made on first use so only the scenes you reach are downloaded.
  const skyBox = $('.sky'), shade = $('.sky-shade'), layers = {};
  let shown = null;
  function setSky(name) {
    if (name === shown) return;
    if (!layers[name]) {
      const d = document.createElement('div');
      d.className = 'sky-layer';
      d.style.backgroundImage = `url(assets/img/scenes/${name}-${innerWidth > 820 ? 1920 : 960}.webp)`;
      skyBox.insertBefore(d, shade); layers[name] = d;
      d.getBoundingClientRect();
    }
    for (const k in layers) layers[k].classList.toggle('is-on', k === name);
    shown = name;
  }

  // The hero's strip of weather modes.
  const cond = $('#cond'), line = $('.cond-line'), hero = $('.hero');
  const MODES = {
    snow: { word: 'Snow', line: 'on your Mac, settling on every window.', sky: 'winter_village', kind: 'snow' },
    rain: { word: 'Rain', line: 'on your Mac, melting what had settled.', sky: 'winter_lake', kind: 'rain' },
    live: { word: 'Live', line: 'on your Mac, following the forecast outside.', sky: 'winter_valley', kind: 'snow' },
    petals: { word: 'Blossom', line: 'on your Mac, when spring comes round.', sky: 'spring_cottage', kind: 'petals' },
    butterflies: { word: 'Flutter', line: 'on your Mac, all summer long.', sky: 'summer_beach', kind: 'butterflies' },
    leaves: { word: 'Leaves', line: 'on your Mac, falling all autumn.', sky: 'autumn_farm', kind: 'leaves' },
  };
  $$('.strip button').forEach(b => b.addEventListener('click', () => {
    $$('.strip button').forEach(x => x.setAttribute('aria-checked', x === b));
    const m = MODES[b.dataset.mode];
    hero.dataset.sky = m.sky; hero.dataset.kind = m.kind;
    setSky(m.sky); setKind(m.kind);
    if (reduced) { cond.textContent = m.word; line.textContent = m.line; return; }
    cond.classList.add('is-swap');
    setTimeout(() => { cond.textContent = m.word; line.textContent = m.line; cond.classList.remove('is-swap'); }, 300);
  }));
  // Arrow keys move through the strip, as a radio group should.
  $('.strip').addEventListener('keydown', e => {
    const bs = $$('.strip button'), i = bs.indexOf(document.activeElement);
    if (i < 0 || !/^Arrow(Left|Right|Up|Down)$/.test(e.key)) return;
    e.preventDefault();
    const n = bs[(i + (/Right|Down/.test(e.key) ? 1 : bs.length - 1)) % bs.length];
    n.focus(); n.click();
  });

  // Whichever section holds the middle of the screen sets the sky and the weather.
  let liveKind = null;
  const io = new IntersectionObserver(es => {
    for (const e of es) if (e.isIntersecting) {
      const s = e.target;
      setSky(s.dataset.sky);
      setKind(s.id === 'live' && liveKind ? liveKind : s.dataset.kind);
    }
  }, { rootMargin: '-50% 0px -50% 0px' });
  $$('main > section[data-sky]').forEach(s => io.observe(s));
  setSky('winter_village');

  // Clips filmed on a real Mac: play while the pointer is over one or it has focus, stop and rewind
  // after. A tap or click toggles, which is how they play on a phone. Nothing loads until then.
  document.querySelectorAll('.peek').forEach(b => {
    const v = b.querySelector('video');
    const stop = () => { b.classList.remove('is-playing'); v.pause(); v.currentTime = 0; };
    const play = () => {
      document.querySelectorAll('.peek.is-playing').forEach(o => { if (o !== b) o.dispatchEvent(new Event('peekstop')); });
      b.classList.add('is-playing'); v.play().catch(() => {});
    };
    b.addEventListener('peekstop', stop);
    if (!reduced) {
      b.addEventListener('pointerenter', e => { if (e.pointerType === 'mouse') play(); });
      b.addEventListener('pointerleave', e => { if (e.pointerType === 'mouse') stop(); });
      b.addEventListener('focus', () => { if (b.matches(':focus-visible')) play(); });
      b.addEventListener('blur', stop);
    }
    // A mouse click on a clip the pointer is already playing leaves it playing; a tap or a key toggles.
    let mouse = false;
    b.addEventListener('pointerdown', e => { mouse = e.pointerType === 'mouse'; });
    b.addEventListener('click', () => {
      const hovering = mouse && !reduced; mouse = false;
      if (b.classList.contains('is-playing')) { if (!hovering) stop(); } else play();
    });
  });

  // Live: look up a city's weather from the visitor's browser and say what SkyDrift would show.
  // Mirrors the app's mapping (CozyKit/Weather.swift): snow and sleet fall as snow, rain as rain
  // unless it is near freezing, anything else is calm.
  const out = $('#liveText'), big = $('#liveBig');
  function describe(code, temp) {
    const snow = (code >= 71 && code <= 77) || code === 85 || code === 86;
    const rain = (code >= 51 && code <= 67) || (code >= 80 && code <= 82) || code >= 95;
    if (snow || (rain && temp <= 0.5)) return { kind: 'snow', words: 'snowing', app: 'SkyDrift would be snowing too, and the snow would settle.' };
    if (rain) return { kind: 'rain', words: 'raining', app: 'SkyDrift would rain on your desktop and melt what had settled.' };
    const calm = code === 0 ? 'clear' : code === 1 ? 'fair' : code === 2 ? 'partly cloudy' : code === 3 ? 'cloudy' : code === 45 || code === 48 ? 'foggy' : 'dry';
    return { kind: 'none', words: calm, app: 'Nothing is falling, so SkyDrift would keep the sky still until it does.' };
  }
  $('#liveForm').addEventListener('submit', async e => {
    e.preventDefault();
    const q = $('#city').value.trim();
    if (!q) return;
    out.textContent = 'Looking at the sky…'; big.textContent = '--';
    try {
      const g = await fetch(`https://geocoding-api.open-meteo.com/v1/search?count=1&language=en&format=json&name=${encodeURIComponent(q)}`).then(r => { if (!r.ok) throw 0; return r.json(); });
      const place = g.results && g.results[0];
      if (!place) { out.textContent = `No place called “${q}” found. Try a bigger city nearby.`; return; }
      const f = await fetch(`https://api.open-meteo.com/v1/forecast?latitude=${place.latitude.toFixed(2)}&longitude=${place.longitude.toFixed(2)}&current=temperature_2m,weather_code`).then(r => { if (!r.ok) throw 0; return r.json(); });
      const t = f.current.temperature_2m, w = describe(f.current.weather_code, t);
      big.textContent = `${Math.round(t)}°`.replace('-', '−');
      out.textContent = `It's ${w.words} in ${place.name}${place.country ? ', ' + place.country : ''}. ${w.app}`;
      liveKind = w.kind; setKind(w.kind);
    } catch (_) {
      out.textContent = "The weather service didn't answer. In the app, Live asks MET Norway first and Open-Meteo second.";
    }
  });

  // Hero: the film dialog.
  const film = document.getElementById('film');
  const filmOpen = document.getElementById('film-open');
  if (film && filmOpen && film.showModal) {
    filmOpen.addEventListener('click', () => { film.showModal(); const v = film.querySelector('video'); if (v) v.play().catch(() => {}); });
    film.addEventListener('click', (e) => { if (e.target === film) film.close(); });
    film.addEventListener('close', () => { const v = film.querySelector('video'); if (v) v.pause(); });
  }

  // Price: the seat picker. Two licences, same app; the Macs light up and the checkout link follows.
  const seg = document.querySelector('.seg');
  if (seg) {
    const macs = document.querySelector('.macs');
    const mac = '<svg viewBox="0 0 48 36"><rect class="scr" x="7" y="5" width="34" height="22" rx="2.5"/><path d="M2 30h44l-3 3H5z"/><path class="cap" d="M6.4 6.4c0-2 1.4-3.2 3.2-3 1-1.6 3.4-2 4.8-.6 1.6-1.4 4.4-1.2 5.4.4 1.8-1 4.4-.6 5.4 1 1.8-1.2 4.6-.8 5.6.8 1.8-.8 4.2-.2 4.8 1.4 1.2.2 2 1 2 2.2H6.4z"/></svg>';
    macs.innerHTML = Array.from({ length: 6 }, () => '<span class="mac">' + mac + '</span>').join('');
    const plans = {
      personal: { n: 2, amt: '<s>$19.99</s>$9.99', per: "For 2 Macs. That's <b>$5.00 a Mac</b>, paid once.", buy: 'Buy for 2 Macs', href: 'https://checkout.dodopayments.com/buy/pdt_0Nu3uEIG4IaBDBlscnsF0?quantity=1&redirect_url=https%3A%2F%2Fskydriftmac.app%2Fthanks' },
      family: { n: 6, amt: '<s>$59.99</s>$29.99', per: "For every Mac at home. That's <b>$5.00 a Mac</b>, paid once.", buy: 'Buy for 6 Macs', href: 'https://checkout.dodopayments.com/buy/pdt_0Nu3uEEN53MWUJ5Qkht3J?quantity=1&redirect_url=https%3A%2F%2Fskydriftmac.app%2Fthanks' },
    };
    const buy = document.getElementById('pk-buy');
    const set = (k, focus) => {
      const p = plans[k]; seg.dataset.on = k;
      seg.querySelectorAll('button').forEach((b) => {
        const on = b.dataset.plan === k; b.setAttribute('aria-checked', on); b.tabIndex = on ? 0 : -1; if (on && focus) b.focus();
      });
      macs.querySelectorAll('.mac').forEach((m, i) => { m.classList.toggle('is-on', i < p.n); m.style.transitionDelay = (i * 60) + 'ms'; });
      document.getElementById('pk-amt').innerHTML = p.amt;
      document.getElementById('pk-per').innerHTML = p.per;
      buy.querySelector('span').textContent = p.buy; buy.href = p.href;
    };
    seg.addEventListener('click', (e) => { const b = e.target.closest('button'); if (b) set(b.dataset.plan); });
    seg.addEventListener('keydown', (e) => {
      if (!['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(e.key)) return;
      e.preventDefault(); set(seg.dataset.on === 'personal' ? 'family' : 'personal', true);
    });
    set('personal');
  }
})();
