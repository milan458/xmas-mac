// Where the buyer came from (docs/CHANGE_PLAN.md 1.4). A link like skydriftmac.app/?r=ig-plough-01
// (or utm_source=ig&utm_content=plough-01) is kept for this visit in sessionStorage and added to every
// Dodo checkout link as metadata_ref=..., so the order records which post sold it. No cookie, no id.
// Format: lowercase letters, digits and hyphens, at most 40 characters (docs/CONTENT.md).
//
// It also sends anonymous counts (CHANGE_PLAN 1.8): page view, film play, checkout, gift and download
// clicks, each as {event name, path, ref} to /api/e, only once /api/status says counting is on. No
// cookie, no identifier; the Worker stores daily totals and nothing about the visitor.
(function () {
  'use strict';
  const KEY = 'skydrift-ref';
  const clean = (s) => String(s || '').toLowerCase().replace(/[^a-z0-9-]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 40);

  let ref = '';
  try {
    const q = new URLSearchParams(location.search);
    ref = clean(q.get('r')) ||
      clean([q.get('utm_source'), q.get('utm_content')].filter(Boolean).join('-'));
    if (ref) sessionStorage.setItem(KEY, ref); else ref = sessionStorage.getItem(KEY) || '';
  } catch (e) { /* storage blocked: the ref lives only on this page */ }
  window.skydriftRef = ref;
  count();
  if (!ref) return;

  const CHECKOUT = /^https:\/\/checkout\.dodopayments\.com\/buy\//;
  const tag = (a) => {
    if (!a || !a.href || !CHECKOUT.test(a.href)) return;
    try {
      const u = new URL(a.href);
      if (u.searchParams.get('metadata_ref') === ref) return;
      u.searchParams.set('metadata_ref', ref);
      a.href = u.toString();
    } catch (e) { /* leave the link as it is */ }
  };
  const tagAll = () => document.querySelectorAll('a[href*="checkout.dodopayments.com/buy/"]').forEach(tag);
  // Links whose href is set later (the seat picker, the pop-up) are tagged at the moment they're used.
  document.addEventListener('click', (e) => tag(e.target.closest && e.target.closest('a')), true);
  document.addEventListener('auxclick', (e) => tag(e.target.closest && e.target.closest('a')), true);
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', tagAll); else tagAll();
})();

function count() {
  'use strict';
  let on = false;
  const queue = [];
  const send = (n) => {
    const body = JSON.stringify({ n, p: location.pathname, r: window.skydriftRef || '' });
    try {
      if (navigator.sendBeacon && navigator.sendBeacon('/api/e', new Blob([body], { type: 'application/json' }))) return;
    } catch (e) { /* fall through */ }
    fetch('/api/e', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body, keepalive: true }).catch(() => {});
  };
  window.skydriftCount = (n) => { if (on) send(n); else queue.push(n); };
  fetch('/api/status').then((r) => r.ok ? r.json() : null).then((st) => {
    if (!st || !st.events) { queue.length = 0; window.skydriftCount = () => {}; return; }
    on = true; queue.splice(0).forEach(send);
  }).catch(() => { window.skydriftCount = () => {}; });
  window.skydriftCount('view');
  document.addEventListener('click', (e) => {
    const a = e.target.closest && e.target.closest('a, #film-open');
    if (!a) return;
    if (a.id === 'film-open') return window.skydriftCount('film');
    const h = a.getAttribute('href') || '';
    if (/checkout\.dodopayments\.com/.test(h)) window.skydriftCount('checkout');
    else if (/^\/gift\b/.test(h)) window.skydriftCount('gift');
    else if (/download\.skydriftmac\.app|^\/download\b/.test(h)) window.skydriftCount('download');
  }, true);
}
