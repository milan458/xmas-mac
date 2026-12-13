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
})();
