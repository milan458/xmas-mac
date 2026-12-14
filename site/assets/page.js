// Content pages: light weather over the page, matching what the page is about (body data-kind).
(function () {
  'use strict';
  const T = '/assets/img/toys/';
  const SPRITES = {
    petals: [1, 2, 3, 4].map(i => T + `petal_${i}.webp`).concat([1, 2, 3].map(i => T + `blossom_${i}.webp`)),
    butterflies: [1, 2, 3, 4, 5, 6].map(i => T + `butterfly_${i}.webp`),
    leaves: [1, 2, 3, 4, 5, 6, 7, 8].map(i => T + `leaf_${i}.webp`),
  };
  const kind = document.body.dataset.kind || 'snow';
  const canvas = document.getElementById('weather');
  if (!canvas || typeof SkyDriftSnow !== 'function') return;
  const sky = SkyDriftSnow({
    canvas, kind, sprites: SPRITES[kind] || [],
    density: kind === 'rain' ? 0.8 : 0.55, cap: 9, preSettle: kind === 'snow' ? 0.5 : false,
  });
  if (SPRITES[kind]) sky.setKind(kind, SPRITES[kind]);
})();
