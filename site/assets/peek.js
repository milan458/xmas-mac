// Hover-to-play clips (.peek): plays while the pointer is on it, rewinds when it leaves; a tap or a key toggles.
(() => {
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
  document.querySelectorAll('.peek').forEach(b => {
    const v = b.querySelector('video');
    const stop = () => { b.classList.remove('is-playing'); v.pause(); v.currentTime = 0; };
    const play = () => {
      document.querySelectorAll('.peek.is-playing').forEach(o => { if (o !== b) o.dispatchEvent(new Event('peekstop')); });
      b.classList.add('is-playing'); v.play().catch(() => {});
    };
    b.addEventListener('peekstop', stop);
    if (!reduced) {
      b.addEventListener('pointerenter', e => { if (e.pointerType === 'mouse') play(); });
      b.addEventListener('pointerleave', e => { if (e.pointerType === 'mouse') stop(); });
      b.addEventListener('focus', () => { if (b.matches(':focus-visible')) play(); });
      b.addEventListener('blur', stop);
    }
    // A mouse click on a clip the pointer is already playing leaves it playing; a tap or a key toggles.
    let mouse = false;
    b.addEventListener('pointerdown', e => { mouse = e.pointerType === 'mouse'; });
    b.addEventListener('click', () => {
      const hovering = mouse && !reduced; mouse = false;
      if (b.classList.contains('is-playing')) { if (!hovering) stop(); } else play();
    });
  });
})();
