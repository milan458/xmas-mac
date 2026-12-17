// Gift pop-up (docs/CHANGE_PLAN.md 1.1 step 3; replaces the 14 Dec "50% off" pop-up, whose crossed-out
// prices were never charged). Shows once per calendar day per visitor, on every page except Thanks and
// Gift, until END. It points at /gift, so ON stays false until the gift page and its backend are live
// (1.5). To end it early, set ON to false.
(function () {
  'use strict';
  const ON = false;
  const END = new Date('2027-01-07T00:00:00Z');   // hidden from 6 Jan 2027 onward
  const KEY = 'skydrift-gift-seen';

  if (!ON || new Date() >= END || /\/(thanks|gift)(\.html)?\/?$/.test(location.pathname)) return;
  const d = new Date();
  const today = d.getFullYear() + '-' + (d.getMonth() + 1) + '-' + d.getDate();
  try { if (localStorage.getItem(KEY) === today) return; } catch (e) { return; }

  function show() {
    const dlg = document.createElement('dialog');
    dlg.className = 'sale';
    dlg.setAttribute('aria-labelledby', 'sale-h');
    dlg.innerHTML =
      '<div class="sale-card glass" data-ledge tabindex="-1" autofocus>' +
        '<form method="dialog"><button class="sale-x" aria-label="Close">×</button></form>' +
        '<p class="sale-k">For Christmas</p>' +
        '<h2 id="sale-h">Gift SkyDrift to a friend</h2>' +
        '<p class="sale-p">Enter their email, pay once, and we send them the app and their key.</p>' +
        '<a class="btn sale-buy" href="/gift">Send a gift</a>' +
        '<form method="dialog"><button class="sale-later">Maybe later</button></form>' +
      '</div>';
    document.body.appendChild(dlg);
    dlg.addEventListener('click', (e) => { if (e.target === dlg) dlg.close(); });
    dlg.addEventListener('close', () => dlg.remove());
    if (dlg.showModal) dlg.showModal(); else dlg.setAttribute('open', '');
    try { localStorage.setItem(KEY, today); } catch (e) { /* private mode: it may show again */ }
  }

  const start = () => setTimeout(show, 1400);
  if (document.readyState === 'complete') start(); else addEventListener('load', start);
})();
