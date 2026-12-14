#!/usr/bin/env python3
"""SkyDrift brand files, all from one source: logo C, "Sky and drift" (owner's pick, 14 Dec 2026).

Writes SVGs to design/logo/final and site/assets/brand. Raster files (PNG, ICO, ICNS) are made by
design/logo/render.js from these SVGs, because rendering needs a browser.

The wordmark is "SkyDrift" in Mona Sans (wght 600, wdth 112, tracking -0.012) drawn as outlines.
"""
import os

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FINAL = os.path.join(ROOT, 'design/logo/final')
SITE = os.path.join(ROOT, 'site/assets/brand')

# The mark on a 24-unit grid: a ring of sky, a drift lying in it, three flakes.
MARK_RING = '<circle cx="12" cy="12" r="9.6" fill="none" stroke="currentColor" stroke-width="1.8"/>'
DRIFT = 'M1 11.4C4.6 10.6 7.6 11.6 10.4 13.4C13.2 15.2 16.6 15.8 23 15.4V24H1Z'
FLAKES = '<circle cx="13.6" cy="6" r=".95"/><circle cx="17.4" cy="8.4" r=".8"/><circle cx="12.2" cy="9.8" r=".7"/>'


def mark(uid):
    return (f'<defs><clipPath id="{uid}"><circle cx="12" cy="12" r="9.1"/></clipPath></defs>{MARK_RING}'
            f'<path clip-path="url(#{uid})" d="{DRIFT}" fill="currentColor"/><g fill="currentColor">{FLAKES}</g>')


def word_path():
    here = os.path.dirname(os.path.abspath(__file__))
    with open(os.path.join(here, 'wordmark.txt')) as f:
        adv, cap, d = f.read().split('\n', 2)
    return float(adv), float(cap), d.strip()


ADV, CAP, WORD = word_path()


def lockup(color):
    """Mark and wordmark side by side. Units: cap height = 100."""
    s = 100 / CAP
    m = 138                      # mark size
    gap = 32
    top = -50 - m / 2            # mark centred on the cap height
    w = m + gap + ADV * s
    vb = f'0 {top:.1f} {w:.1f} {-top + 30:.1f}'
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="{vb}" role="img" aria-label="SkyDrift" style="color:{color}">'
            f'<g transform="translate(0 {top:.1f}) scale({m / 24:.4f})">{mark("lc")}</g>'
            f'<path transform="translate({m + gap} 0) scale({s:.5f})" d="{WORD}" fill="currentColor"/></svg>')


def wordmark(color):
    s = 100 / CAP
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 -100 {ADV * s:.1f} 130" role="img" aria-label="SkyDrift" style="color:{color}">'
            f'<path transform="scale({s:.5f})" d="{WORD}" fill="currentColor"/></svg>')


def app_icon(bleed=False):
    """macOS app icon on Apple's 1024 grid: an 824 rounded square at 100,100 with a soft shadow.
    bleed=True fills the whole square instead (for apple-touch-icon, which the device rounds itself)."""
    stars = ''.join(f'<circle cx="{x}" cy="{y}" r="{r}" fill="#fff" opacity="{o}"/>' for x, y, r, o in
                    [(210, 240, 7, .7), (330, 170, 5, .5), (470, 230, 9, .85), (610, 160, 6, .6), (840, 380, 5, .5),
                     (190, 420, 6, .6), (400, 330, 5, .5), (560, 400, 6, .65), (300, 470, 4, .45)])
    art = (
        '<rect x="0" y="0" width="1024" height="1024" fill="url(#sky)"/>'
        '<rect x="0" y="0" width="1024" height="1024" fill="url(#glow)"/>' + stars +
        # The drift lies high on the left and falls away to the right, like the mark.
        '<path d="M60 560C230 520 380 560 520 640C660 720 800 744 980 720V1000H60Z" fill="url(#snow)"/>'
        '<path d="M60 790C260 760 430 790 580 830C720 868 840 870 980 850V1000H60Z" fill="#c4d6f0" opacity=".5"/>'
        '<circle cx="716" cy="300" r="78" fill="#f3f6ff"/><circle cx="750" cy="275" r="71" fill="#1f3d7d"/>'
    )
    defs = ('<linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2c5199"/>'
            '<stop offset=".55" stop-color="#16306a"/><stop offset="1" stop-color="#0a1532"/></linearGradient>'
            '<radialGradient id="glow" cx=".5" cy=".15" r=".7"><stop offset="0" stop-color="#7fa6ec" stop-opacity=".45"/>'
            '<stop offset="1" stop-color="#7fa6ec" stop-opacity="0"/></radialGradient>'
            '<linearGradient id="snow" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff"/>'
            '<stop offset="1" stop-color="#d4e2f6"/></linearGradient>')
    if bleed:
        return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="100 100 824 824"><defs>{defs}</defs>{art}</svg>'
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1024 1024"><defs>{defs}'
            '<clipPath id="sq"><rect x="100" y="100" width="824" height="824" rx="185"/></clipPath>'
            '<filter id="sh" x="-20%" y="-20%" width="140%" height="140%"><feGaussianBlur stdDeviation="14"/></filter></defs>'
            '<rect x="100" y="112" width="824" height="824" rx="185" fill="#030a1e" opacity=".35" filter="url(#sh)"/>'
            f'<g clip-path="url(#sq)">{art}</g>'
            '<rect x="101" y="101" width="822" height="822" rx="184" fill="none" stroke="#fff" stroke-opacity=".16" stroke-width="2"/></svg>')


def favicon():
    """The mark as a filled disc: night sky, white drift and flakes. Reads on light and dark tabs."""
    return ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><defs>'
            '<linearGradient id="f" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2c5199"/><stop offset="1" stop-color="#0e2050"/></linearGradient>'
            '<clipPath id="c"><circle cx="12" cy="12" r="11.5"/></clipPath></defs>'
            '<circle cx="12" cy="12" r="11.5" fill="url(#f)"/>'
            '<path clip-path="url(#c)" d="M0 11.6C4.4 10.6 7.6 11.6 10.4 13.4C13.2 15.2 16.6 15.8 24 15.2V24H0Z" fill="#fff"/>'
            '<g fill="#fff"><circle cx="13.8" cy="5.6" r="1.2"/><circle cx="18" cy="8.4" r="1"/><circle cx="11.8" cy="9.4" r=".9"/></g></svg>')


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, 'w') as f:
        f.write(text + '\n')


if __name__ == '__main__':
    write(f'{FINAL}/skydrift-mark.svg', f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" role="img" aria-label="SkyDrift" style="color:#0b1530">{mark("m")}</svg>')
    write(f'{FINAL}/skydrift-mark-white.svg', f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" role="img" aria-label="SkyDrift" style="color:#fff">{mark("m")}</svg>')
    write(f'{FINAL}/skydrift-logo.svg', lockup('#0b1530'))
    write(f'{FINAL}/skydrift-logo-white.svg', lockup('#fff'))
    write(f'{FINAL}/skydrift-wordmark.svg', wordmark('#0b1530'))
    write(f'{FINAL}/skydrift-wordmark-white.svg', wordmark('#fff'))
    write(f'{FINAL}/skydrift-app-icon.svg', app_icon())
    write(f'{FINAL}/skydrift-app-icon-bleed.svg', app_icon(bleed=True))
    write(f'{FINAL}/favicon.svg', favicon())
    write(f'{SITE}/favicon.svg', favicon())
    print('ok')
