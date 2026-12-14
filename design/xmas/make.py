#!/usr/bin/env python3
"""Christmas home page mocks: the real site/index.html with a theme layer on top.

    python3 design/xmas/make.py            # design/xmas/{a,b,c,d}.html, served from the repo root
    python3 design/xmas/make.py --flat DIR # DIR/{index,a,b,c,d}.html next to a copy of site/assets (for the artifact)

Each mock changes only a few lines of the page; xmas.css and xmas.js do the rest, keyed on
<html data-xmas="...">. Nothing here ships until a direction is chosen.
"""
import pathlib
import re
import shutil
import sys

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parents[1]
SRC = (ROOT / "site/index.html").read_text()

THEMES = [
    ("a", "lights", "Fairy lights", "Bulbs strung across the page and along every card"),
    ("b", "advent", "Advent", "A countdown, and a door for each day"),
    ("c", "wrapped", "Wrapped", "Ribbon, gold foil and a gift tag for the price"),
    ("d", "eve", "Christmas Eve", "The app's own tree, gifts, stockings and sleigh on stage"),
]

PLACE = re.compile(r'<p class="place">.*?</p>', re.S)
RC_TOP = '<div class="rc-top"><strong>SkyDrift</strong><span>Personal · 2 Macs</span></div>'
STRIP_END = '      </div>\n    </div>\n  </section>'  # end of the strip card, end of the hero
PIN = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M20 4 4 11l7 2 2 7z"/></svg>'


def one(text, old, new):
    assert text.count(old) == 1, f"expected one {old[:60]!r}"
    return text.replace(old, new)


def theme(html, key):
    if key == "lights":
        html = PLACE.sub(f'<p class="place">{PIN} Your desktop · <span data-sleeps>11 sleeps</span> to Christmas</p>', html, 1)
        html = one(html, RC_TOP, RC_TOP + '\n        <p class="x-stamp" aria-label="Christmas sale, 50% off">Christmas<b>50% off</b></p>')
    elif key == "advent":
        html = PLACE.sub(f'<p class="place">{PIN} Your desktop · <span data-today>14 December</span></p>', html, 1)
        html = one(html, '<span class="cond" id="cond">Snow</span><span class="cond-line">on your Mac, settling on every window.</span>',
                   '<span class="cond x-count" id="cond"><span data-sleeps-n>11</span></span>'
                   '<span class="cond-line"><span data-sleeps-word>sleeps</span> till Christmas. It’s already snowing on your Mac.</span>')
        html = one(html, STRIP_END, '      </div>\n    </div>\n'
                   '    <div class="glass x-advent" data-ledge>\n'
                   '      <p class="card-head"><svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3.5" y="5" width="17" height="15" rx="2"/><path d="M3.5 10h17M8 3v4M16 3v4"/></svg>'
                   ' Advent in SkyDrift. Something small arrives on your desktop each day until the 24th.</p>\n'
                   '      <div class="x-doors" role="list"></div>\n'
                   '    </div>\n  </section>')
    elif key == "wrapped":
        html = PLACE.sub(f'<p class="place">{PIN} Wrapped for Christmas</p>', html, 1)
        html = one(html, RC_TOP, '<div class="rc-top x-tag"><p><i>To</i>Your Mac, and one more</p><p><i>From</i>SkyDrift</p><span>Personal · 2 Macs · Christmas sale</span></div>')
        html = one(html, '<aside class="buy" aria-label="Buy SkyDrift">',
                   '<aside class="buy" aria-label="Buy SkyDrift">\n      <div class="x-bow" aria-hidden="true"><svg viewBox="0 0 120 70"><use href="#x-bow"/></svg></div>')
        html = one(html, STRIP_END, STRIP_END + '\n  <div class="x-paper" data-ledge aria-hidden="true"><span>Merry Christmas</span></div>')
    elif key == "eve":
        html = PLACE.sub(f'<p class="place">{PIN} Christmas Eve, on your desktop</p>', html, 1)
        html = one(html, '</nav>\n  <a class="top-buy"',
                   '</nav>\n  <div class="x-stockings" aria-hidden="true"><img src="assets/img/toys/stocking_stripe.webp" alt=""><img src="assets/img/toys/stocking_stripe.webp" alt=""><img src="assets/img/toys/stocking_stripe.webp" alt=""></div>\n  <a class="top-buy"')
        html = one(html, '    <div class="glass strip-card" data-ledge>',
                   '    <div class="x-stage" aria-hidden="true">\n'
                   '      <img class="x-tree" src="assets/img/toys/tree.webp" alt="">\n'
                   '      <img class="x-gift x-gift-1" src="assets/img/toys/gift.webp" alt="">\n'
                   '      <img class="x-gift x-gift-2" src="assets/img/toys/gift.webp" alt="">\n'
                   '      <p class="x-label">The tree, the gifts, the stockings and Santa’s sleigh are all in SkyDrift.</p>\n'
                   '    </div>\n'
                   '    <div class="glass strip-card" data-ledge>')
        html = one(html, '<div class="sky-shade"></div>', '<div class="sky-shade"></div>\n  <img class="x-sleigh" src="assets/img/toys/sleigh.webp" alt="">')
    return html


def switcher(cur, ext):
    links = "".join(
        f'<a href="{c}{ext}"{" aria-current=\"page\"" if c == cur else ""}><b>{c.upper()}</b><span>{name}</span></a>' for c, _, name, _ in THEMES)
    return f'<nav class="x-switch" aria-label="Christmas mocks">{links}</nav>\n'


def page(code, key, name, blurb, flat):
    html = SRC
    # Mock-only head: no indexing, no sale pop-up (each theme shows the sale its own way), paths made relative.
    html = html.replace('<script src="/assets/sale.js" defer></script>\n', "")
    html = re.sub(r'<link rel="(icon|apple-touch-icon)"[^>]*>\n', "", html)
    html = re.sub(r'(href|src)="/(?!/)', r'\1="', html)
    html = re.sub(r"<title>.*?</title>", f"<title>SkyDrift · Christmas mock {code.upper()} · {name}</title>", html, count=1)
    css, js = ("xmas/xmas.css", "xmas/xmas.js") if flat else ("../design/xmas/xmas.css", "../design/xmas/xmas.js")
    base = "" if flat else '<base href="../../site/">\n'
    html = one(html, '<meta charset="utf-8">\n', f'<meta charset="utf-8">\n{base}<meta name="robots" content="noindex">\n')
    html = one(html, "</head>", f'<link rel="stylesheet" href="{css}">\n<script src="{js}" defer></script>\n</head>')
    html = one(html, '<html lang="en">', f'<html lang="en" data-xmas="{key}">')
    html = theme(html, key)
    ext = ".html"
    html = one(html, "</body>", switcher(code, ext) + "</body>")
    return html


def index(flat):
    cards = "".join(
        f'<a class="pick" href="{c}.html"><img src="{"" if flat else ""}shots/{c}.jpg" alt=""><span><b>{c.upper()}</b> {n}</span><small>{b}</small></a>'
        for c, _, n, b in THEMES)
    return f"""<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="robots" content="noindex"><title>SkyDrift · Christmas home page mocks</title>
<style>
@font-face {{ font-family: "Mona Sans"; src: url("{'assets' if flat else '../../site/assets'}/fonts/mona-sans.woff2") format("woff2"); font-weight: 200 900; font-stretch: 75% 125%; }}
body {{ margin: 0; background: #0b1530; color: #fff; font: 400 17px/1.5 "Mona Sans", system-ui, sans-serif; }}
main {{ width: min(1200px, calc(100vw - 40px)); margin: 0 auto; padding: 64px 0 80px; }}
h1 {{ font: 300 clamp(40px, 5vw, 72px)/1 "Mona Sans"; font-stretch: 118%; letter-spacing: -0.035em; margin: 0; }}
p.lead {{ color: rgba(255,255,255,.75); max-width: 40em; margin: 16px 0 40px; }}
.grid {{ display: grid; grid-template-columns: repeat(2, 1fr); gap: 22px; }}
.pick {{ display: block; text-decoration: none; color: inherit; border-radius: 22px; overflow: hidden; background: rgba(255,255,255,.07); box-shadow: inset 0 0 0 1px rgba(255,255,255,.14); transition: transform .3s; }}
.pick:hover {{ transform: translateY(-3px); }}
.pick img {{ width: 100%; display: block; aspect-ratio: 16 / 10; object-fit: cover; object-position: top; }}
.pick span {{ display: block; padding: 16px 18px 2px; font-weight: 600; font-size: 19px; }}
.pick b {{ display: inline-grid; place-items: center; width: 28px; height: 28px; border-radius: 50%; background: #fff; color: #0b1530; font-size: 14px; margin-right: 8px; }}
.pick small {{ display: block; padding: 0 18px 18px 54px; color: rgba(255,255,255,.66); font-size: 15px; }}
@media (max-width: 760px) {{ .grid {{ grid-template-columns: 1fr; }} }}
</style></head><body><main>
<h1>A Christmas home page</h1>
<p class="lead">Four ways to dress skydriftmac.app for December. Each one is the real home page with a theme on top: open it and scroll, the whole page is there. Switch between them with the bar at the bottom.</p>
<div class="grid">{cards}</div>
</main></body></html>
"""


def main():
    flat = "--flat" in sys.argv
    out = pathlib.Path(sys.argv[sys.argv.index("--flat") + 1]) if flat else HERE
    out.mkdir(parents=True, exist_ok=True)
    for code, key, name, blurb in THEMES:
        (out / f"{code}.html").write_text(page(code, key, name, blurb, flat))
    (out / "index.html").write_text(index(flat))
    if flat:
        if (out / "assets").exists():
            shutil.rmtree(out / "assets")
        shutil.copytree(ROOT / "site/assets", out / "assets")
        (out / "xmas").mkdir(exist_ok=True)
        for f in ("xmas.css", "xmas.js"):
            shutil.copy(HERE / f, out / "xmas" / f)
        if (HERE / "shots").exists():
            shutil.copytree(HERE / "shots", out / "shots", dirs_exist_ok=True)
    print("wrote", ", ".join(f"{c}.html" for c, *_ in THEMES), "and index.html to", out)


if __name__ == "__main__":
    main()
