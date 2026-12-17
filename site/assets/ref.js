// Where the buyer came from (docs/CHANGE_PLAN.md 1.4). A link like skydriftmac.app/?r=ig-plough-01
// (or utm_source=ig&utm_content=plough-01) is kept for this visit in sessionStorage and added to every
// Dodo checkout link as metadata_ref=..., so the order records which post sold it. No cookie, no id.
// Format: lowercase letters, digits and hyphens, at most 40 characters (docs/CONTENT.md).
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
  if (!ref) return;
  window.skydriftRef = ref;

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
