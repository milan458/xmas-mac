// Christmas and New Year sale pop-up (owner, 14 Dec 2026). Shows once per calendar day per visitor,
// on every page except Thanks. To end the sale, set ON to false (or delete this file's <script> tag
// from scripts/site/build.py and rebuild).
(function () {
  'use strict';
  const ON = true;
  const KEY = 'skydrift-sale-seen';
  const BUY = 'https://checkout.dodopayments.com/buy/pdt_0Nu3uEIG4IaBDBlscnsF0?quantity=1&redirect_url=https%3A%2F%2Fskydriftmac.app%2Fthanks';
  const FAMILY = 'https://checkout.dodopayments.com/buy/pdt_0Nu3uEEN53MWUJ5Qkht3J?quantity=1&redirect_url=https%3A%2F%2Fskydriftmac.app%2Fthanks';

  if (!ON || /\/thanks(\.html)?\/?$/.test(location.pathname)) return;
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
        '<p class="sale-k">Christmas and New Year</p>' +
        '<h2 id="sale-h"><span>50%</span> off everything</h2>' +
        '<p class="sale-p">SkyDrift is half price for the holidays, on the whole site.</p>' +
        '<div class="sale-plans">' +
          '<a href="' + BUY + '"><b>Personal · 2 Macs</b><span><s>$19.99</s> $9.99</span></a>' +
          '<a href="' + FAMILY + '"><b>Family Pack · 6 Macs</b><span><s>$59.99</s> $29.99</span></a>' +
        '</div>' +
        '<a class="btn sale-buy" href="' + BUY + '">Get SkyDrift for $9.99</a>' +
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
