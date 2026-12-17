// Text pages: light snow settling on the card, and the thanks page's payment status.
(function () {
  'use strict';
  SkyDriftSnow({ canvas: document.getElementById('weather'), density: 0.6, cap: 9, preSettle: 0.5 });
  // Dodo returns buyers here with ?status=...; only a failed payment changes the page.
  const failed = document.getElementById('failed');
  if (failed && new URLSearchParams(location.search).get('status') === 'failed') {
    failed.hidden = false;
    document.getElementById('steps').hidden = true;
    document.getElementById('h1').textContent = 'That payment didn’t go through.';
    document.querySelector('.intro').hidden = true;
  }
  // A gift: say where it went instead of the activation steps.
  const q = new URLSearchParams(location.search);
  const giftDone = document.getElementById('gift-done');
  const paid = q.get('status') !== 'failed';
  if (giftDone && paid && q.get('gift') === '1') {
    const to = (q.get('to') || '').slice(0, 254);
    document.getElementById('h1').textContent = 'Your gift is on its way.';
    document.querySelector('.intro').textContent = to ? 'SkyDrift is on its way to ' + to + '.' : 'SkyDrift is on its way to your friend.';
    document.getElementById('steps').hidden = true;
    giftDone.hidden = false;
  }
  // The buyer's gift code goes out only when the backend is live (or for a test-mode gift).
  const couponNote = document.getElementById('coupon-note');
  if (couponNote && paid) {
    fetch('/api/status', { cache: 'no-store' }).then((r) => r.ok ? r.json() : null).then((st) => {
      if (st && st.gift && (st.mode === 'live' || q.get('gift') === '1')) couponNote.hidden = false;
    }).catch(() => {});
  }
})();
