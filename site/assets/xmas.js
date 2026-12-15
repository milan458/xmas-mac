// Christmas on the home page: the countdown, the advent doors and the fairy lights. See assets/xmas.css.
// Outside December it switches itself off, and the page is the year-round one.
(function () {
  'use strict';
  const root = document.documentElement;
  if (!root.hasAttribute('data-xmas')) return;
  const now = new Date();
  if (now.getMonth() !== 11) { root.removeAttribute('data-xmas'); return; }

  const $ = (s, r = document) => r.querySelector(s);
  const $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const date = now.getDate();

  // The big word becomes a countdown: sleeps till Christmas, then till New Year.
  const cond = $('#cond'), line = $('.cond-line'), place = $('.place');
  const plural = n => (n === 1 ? 'sleep' : 'sleeps');
  if (date < 25) {
    const n = 25 - date;
    cond.textContent = n;
    line.textContent = `${plural(n)} till Christmas. It’s already snowing on your Mac.`;
  } else if (date === 25) {
    line.textContent = 'on your Mac. Merry Christmas.';
  } else {
    const n = 32 - date;
    cond.textContent = n;
    line.textContent = `${plural(n)} till New Year. Still snowing on your Mac.`;
  }
  const day = now.toLocaleDateString('en-GB', { day: 'numeric', month: 'long' });
  const s = document.createElement('span'); s.textContent = day;
  place.append(' · ', s);

  // Shared SVG defs: bulb glows and the ribbon bow.
  const COLORS = ['#ff4b3e', '#ffc23d', '#3fd07a', '#5aaeff', '#ff8a3d'];
  const defs = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  defs.setAttribute('width', 0); defs.setAttribute('height', 0); defs.setAttribute('aria-hidden', 'true');
  defs.style.position = 'absolute';
  defs.innerHTML = '<defs>' + COLORS.map((c, i) =>
    `<radialGradient id="x-glow-${i}"><stop offset="0" stop-color="${c}" stop-opacity=".6"/><stop offset="1" stop-color="${c}" stop-opacity="0"/></radialGradient>`).join('') +
    `<linearGradient id="x-sat" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#e8505a"/><stop offset=".55" stop-color="#b3172a"/><stop offset="1" stop-color="#7a0d1b"/></linearGradient>
     <linearGradient id="x-sat-r" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#9c1424"/><stop offset=".5" stop-color="#d73a45"/><stop offset="1" stop-color="#8c1020"/></linearGradient>
     <symbol id="x-bow" viewBox="0 0 120 70">
       <path d="M55 38 39 68l8-3 4 5 8-28z" fill="url(#x-sat-r)"/><path d="M65 38l16 30-8-3-4 5-8-28z" fill="url(#x-sat-r)"/>
       <path d="M60 33C44 4 7 4 9 24c1.5 16 33 20 51 9z" fill="url(#x-sat)"/><path d="M55 31C42 16 22 14 21 24c-.6 8 20 12 34 7z" fill="#6c0a17" opacity=".55"/>
       <path d="M60 33c16-29 53-29 51-9-1.5 16-33 20-51 9z" fill="url(#x-sat)"/><path d="M65 31c13-15 33-17 34-7 .6 8-20 12-34 7z" fill="#6c0a17" opacity=".55"/>
       <path d="M16 15c6-6 20-5 30 4" stroke="#fff" stroke-opacity=".35" stroke-width="2" fill="none" stroke-linecap="round"/>
       <path d="M74 19c10-9 24-10 30-4" stroke="#fff" stroke-opacity=".35" stroke-width="2" fill="none" stroke-linecap="round"/>
       <rect x="51" y="24" width="18" height="18" rx="6" fill="url(#x-sat)"/><rect x="54" y="26" width="7" height="5" rx="2.5" fill="#fff" opacity=".35"/>
     </symbol></defs>`;
  document.body.prepend(defs);

  // Advent: 24 doors in a printed calendar's shuffled order; past days open, today's opens itself.
  const box = $('.x-doors');
  if (box) {
    const today = Math.min(date, 25);
    const pics = ['advent_robin', 'advent_cocoa', 'advent_fox', 'advent_snowglobe'];
    const order = [7, 19, 3, 14, 22, 10, 1, 16, 24, 5, 12, 20, 9, 2, 17, 11, 23, 6, 15, 4, 21, 13, 8, 18];
    order.forEach(n => {
      const b = document.createElement('button');
      b.type = 'button'; b.className = 'x-door'; b.setAttribute('role', 'listitem');
      b.classList.add(n < today ? 'is-open' : n === today ? 'is-today' : 'is-shut');
      b.setAttribute('aria-label', `${n} December${n === today ? ', today' : n < today ? ', opened' : ''}`);
      if (n <= today) b.innerHTML = `<img src="assets/img/toys/${pics[(n - 1) % pics.length]}.webp" alt="" loading="lazy">`;
      b.insertAdjacentHTML('beforeend', `<span class="x-leaf" aria-hidden="true">${n}</span>`);
      b.addEventListener('click', () => {
        if (n > today) {
          const left = n - today;
          b.dataset.tip = `In ${left} ${plural(left)}`;
          b.classList.remove('is-nope'); void b.offsetWidth; b.classList.add('is-nope');
          clearTimeout(b._t); b._t = setTimeout(() => { delete b.dataset.tip; }, 1600);
        } else b.classList.toggle('is-open');
      });
      box.append(b);
    });
    const t = $('.x-door.is-today');
    if (t) setTimeout(() => t.classList.add('is-open'), reduced ? 0 : 700);
  }

  // Fairy lights along the top edge of a host: scallops of wire, bulbs hanging from them.
  function lights(host, o = {}) {
    $$(':scope > .x-wire', host).forEach(w => w.remove());
    const w = host.clientWidth; if (!w) return;
    const inset = o.inset ?? 16, sag = o.sag ?? 10, seg = o.seg ?? 96, per = o.per ?? 3, sc = o.scale ?? 1;
    const n = Math.max(1, Math.round((w - inset * 2) / seg)), sw = (w - inset * 2) / n, cy = sag * 2;
    let d = `M${inset} 0`, bulbs = '', k = 0;
    for (let i = 0; i < n; i++) {
      const x0 = inset + i * sw, x1 = x0 + sw, cx = (x0 + x1) / 2;
      d += ` Q${cx.toFixed(1)} ${cy} ${x1.toFixed(1)} 0`;
      for (let j = 1; j <= per; j++) {
        const t = j / (per + 1);
        const x = (1 - t) * (1 - t) * x0 + 2 * (1 - t) * t * cx + t * t * x1, y = 2 * (1 - t) * t * cy;
        const ang = Math.atan2(2 * cy * (1 - 2 * t), sw) * 180 / Math.PI * 0.4;
        const ci = (k * 3 + (o.shift || 0)) % COLORS.length; k++;
        const dl = -(Math.random() * 4).toFixed(2), du = (1.4 + Math.random() * 2.2).toFixed(2);
        bulbs += `<g class="x-bulb" style="--dl:${dl}s;--d:${du}s" transform="translate(${x.toFixed(1)} ${y.toFixed(1)}) rotate(${ang.toFixed(1)}) scale(${sc})">` +
          `<circle cy="9" r="12" fill="url(#x-glow-${ci})"/><rect x="-2.3" y="-1" width="4.6" height="4.6" rx="1" fill="#252a32"/>` +
          `<path d="M0 3C3.5 3 4.1 8.6 0 13.2C-4.1 8.6-3.5 3 0 3Z" fill="${COLORS[ci]}"/><ellipse cx="-1.2" cy="6.6" rx=".9" ry="2.1" fill="#fff" opacity=".6"/></g>`;
      }
    }
    const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    svg.setAttribute('class', 'x-wire'); svg.setAttribute('aria-hidden', 'true');
    svg.setAttribute('height', cy + 20 * sc); svg.setAttribute('viewBox', `0 0 ${w} ${cy + 20 * sc}`);
    svg.style.top = (o.top ?? -2) + 'px';
    svg.innerHTML = `<path class="w" d="${d}"/>${bulbs}`;
    host.append(svg);
  }
  const top = document.createElement('div'); top.className = 'x-lights-top'; top.setAttribute('aria-hidden', 'true');
  document.body.prepend(top);
  const hang = () => {
    lights(top, { inset: -10, sag: 10, seg: 150, per: 4, scale: 1.45, top: -8 });
    const buy = $('.buy'), rc = $('.receipt');
    if (buy && rc) lights(buy, { top: rc.offsetTop - 14, inset: 2, sag: 6, seg: 88, per: 3, shift: 1 });
    $$('.x-advent, .season .glass').forEach((h, i) => lights(h, { inset: 18, sag: 6, seg: 110, per: 3, shift: i, top: -14 }));
  };
  hang();
  let rt; addEventListener('resize', () => { clearTimeout(rt); rt = setTimeout(hang, 200); });
})();
