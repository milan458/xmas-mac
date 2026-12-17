// /gift (docs/CHANGE_PLAN.md 1.5). The form shows only when the Worker says gifting is switched on
// (/api/status): in live mode for everyone, in test mode only with ?test=1. Otherwise the page keeps
// its "buy a key and pass it on" text. On submit, /api/gift answers with a Dodo checkout URL.
(function () {
  'use strict';
  const form = document.getElementById('gift-form');
  const later = document.getElementById('gift-later');
  if (!form) return;
  const q = new URLSearchParams(location.search);
  const err = document.getElementById('g-error');
  const send = form.querySelector('.gift-send');
  const note = document.getElementById('g-note');
  const count = document.getElementById('g-count');
  const code = document.getElementById('g-code');

  fetch('/api/status', { cache: 'no-store' }).then((r) => r.ok ? r.json() : null).then((s) => {
    if (!s || !s.gift || (s.mode !== 'live' && q.get('test') !== '1')) return;
    form.hidden = false;
    if (later) later.hidden = true;
  }).catch(() => {});

  // A code from the buyer's email (/gift?code=...) is filled in and fixes the plan to Personal.
  const c = (q.get('code') || '').toUpperCase().replace(/[^A-Z0-9_-]/g, '').slice(0, 40);
  if (c) code.value = c;
  const syncPlan = () => {
    const family = form.plan.value === 'family';
    document.getElementById('g-code-field').hidden = family;
  };
  form.addEventListener('change', (e) => { if (e.target.name === 'plan') syncPlan(); });
  syncPlan();

  const left = () => { const n = 200 - note.value.length; count.textContent = n < 60 ? `${n} left` : ''; };
  note.addEventListener('input', left); left();

  const fail = (msg, field) => {
    err.textContent = msg; err.hidden = false;
    form.querySelectorAll('[aria-invalid]').forEach((x) => x.removeAttribute('aria-invalid'));
    const el = field && form.elements[field];
    if (el && el.focus) { el.setAttribute('aria-invalid', 'true'); el.focus(); }
  };
  const looksLikeEmail = (v) => /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/.test(v.trim());

  form.addEventListener('submit', async (e) => {
    e.preventDefault();
    err.hidden = true;
    const f = Object.fromEntries(new FormData(form).entries());
    if (!looksLikeEmail(f.friend_email || '')) return fail("Please check your friend's email address.", 'friend_email');
    if (!(f.name || '').trim()) return fail('Please add your name, so they know who it is from.', 'name');
    if (!looksLikeEmail(f.email || '')) return fail('Please check your email address.', 'email');
    if (f.plan === 'family') delete f.code;
    f.ref = window.skydriftRef || '';
    send.disabled = true; send.querySelector('span').textContent = 'Opening checkout…';
    try {
      const r = await fetch('/api/gift', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(f) });
      const out = await r.json().catch(() => ({}));
      if (r.ok && out.url) { location.href = out.url; return; }
      fail(out.error || 'Checkout didn\u2019t open. Please try again in a minute.', out.field);
    } catch (x) {
      fail('Checkout didn\u2019t open. Check your connection and try again.');
    }
    send.disabled = false; send.querySelector('span').textContent = 'Continue to payment';
  });
})();
