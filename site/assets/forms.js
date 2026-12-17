// One-field email forms (send the link to my Mac, CHANGE_PLAN 1.7; Windows waitlist, 1.12). Each form
// stays hidden until /api/status says its feature is on; data-phone-only forms show only on phones.
(function () {
  'use strict';
  const forms = Array.from(document.querySelectorAll('form.mini-form[data-api]'));
  if (!forms.length) return;
  const phone = matchMedia('(max-width: 820px)').matches || /iPhone|iPad|iPod|Android/i.test(navigator.userAgent);

  fetch('/api/status').then((r) => r.ok ? r.json() : null).then((st) => {
    if (!st) return;
    forms.forEach((f) => { if (st[f.dataset.feature] && (!('phoneOnly' in f.dataset) || phone)) f.hidden = false; });
  }).catch(() => {});

  forms.forEach((f) => f.addEventListener('submit', async (e) => {
    e.preventDefault();
    const input = f.querySelector('input[type=email]');
    const btn = f.querySelector('button');
    const say = (msg, bad) => {
      let out = f.querySelector('.mini-out');
      if (!out) { out = document.createElement('p'); out.className = 'mini-out'; out.setAttribute('role', 'status'); f.appendChild(out); }
      out.textContent = msg; out.classList.toggle('is-bad', !!bad);
    };
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/.test(input.value.trim())) { say('Please check the email address.', true); input.focus(); return; }
    btn.disabled = true;
    try {
      const r = await fetch(f.dataset.api, { method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email: input.value.trim(), ref: window.skydriftRef || '' }) });
      const out = await r.json().catch(() => ({}));
      if (r.ok) { f.querySelector('.mini-row').hidden = true; const fine = f.querySelector('.mini-fine'); if (fine) fine.hidden = true; say(f.dataset.done); if (window.skydriftCount) window.skydriftCount(f.dataset.feature === 'sendLink' ? 'send-link' : 'waitlist'); return; }
      say(out.error || 'That didn\u2019t go through. Please try again.', true);
    } catch (x) { say('That didn\u2019t go through. Check your connection and try again.', true); }
    btn.disabled = false;
  }));
})();
