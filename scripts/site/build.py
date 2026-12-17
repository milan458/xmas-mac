#!/usr/bin/env python3
"""Builds SkyDrift's content pages, sitemap.xml, robots.txt, llms.txt and llms-full.txt into site/.

    python3 scripts/site/build.py

Pages, clips and copy live in content.py. The home page and the legal pages are hand-written and are
not touched, except that their URLs go into the sitemap.

Clips: every page opens with a recording slot. When a recording is ready, save it as
site/assets/media/clips/<file>.mp4 (and optionally a .jpg poster with the same name), set
"ready": True for it in CLIPS, and run this script again. The slot becomes a muted looping video and
the page gains VideoObject structured data.
"""
import html
import json
import os
import re
from datetime import date

import content as C

ROOT = os.path.normpath(os.path.join(os.path.dirname(__file__), "..", ".."))
SITE = os.path.join(ROOT, "site")
BASE = "https://skydriftmac.app"
BUY = "https://checkout.dodopayments.com/buy/pdt_0Nu3uEIG4IaBDBlscnsF0?quantity=1&redirect_url=https%3A%2F%2Fskydriftmac.app%2Fthanks"
BUY_FAMILY = "https://checkout.dodopayments.com/buy/pdt_0Nu3uEEN53MWUJ5Qkht3J?quantity=1&redirect_url=https%3A%2F%2Fskydriftmac.app%2Fthanks"
BUY_H = BUY.replace("&", "&amp;")
BUY_FAMILY_H = BUY_FAMILY.replace("&", "&amp;")


def word_mark(uid):
    """The SkyDrift mark (logo C, design/logo/brand.py) before the name, for headers and footers."""
    return (f'<svg class="word-mark" viewBox="0 0 24 24" aria-hidden="true"><defs><clipPath id="{uid}"><circle cx="12" cy="12" r="9.1"/></clipPath></defs>'
            '<circle cx="12" cy="12" r="9.6" fill="none" stroke="currentColor" stroke-width="1.8"/>'
            f'<path clip-path="url(#{uid})" d="M1 11.4C4.6 10.6 7.6 11.6 10.4 13.4C13.2 15.2 16.6 15.8 23 15.4V24H1Z" fill="currentColor"/>'
            '<g fill="currentColor"><circle cx="13.6" cy="6" r=".95"/><circle cx="17.4" cy="8.4" r=".8"/><circle cx="12.2" cy="9.8" r=".7"/></g></svg>')


TWITTER_SITE = f'\n<meta name="twitter:site" content="{C.X_HANDLE}">' if C.X_HANDLE else ""

ICONS = ['<link rel="icon" href="/favicon.ico" sizes="48x48">',
         '<link rel="icon" href="/favicon.svg" type="image/svg+xml">',
         '<link rel="apple-touch-icon" href="/assets/brand/apple-touch-icon.png">',
         # Gift pop-up, once a day until 6 Jan 2027 (site/assets/sale.js; off until /gift is live).
         '<script src="/assets/sale.js" defer></script>',
         # Carries ?r= (where the visitor came from) into checkout links (docs/CONTENT.md).
         '<script src="/assets/ref.js" defer></script>']


def esc(s):
    return html.escape(s, quote=True)


def strip_tags(s):
    s = re.sub(r"<[^>]+>", "", s)
    return html.unescape(re.sub(r"\s+", " ", s)).strip()


def url(slug):
    return f"{BASE}/{slug}/" if slug else f"{BASE}/"


PAGES = {p["slug"]: p for p in C.PAGES}


# ---------- pieces ----------

def head(p):
    title = p["title"]
    desc = p["description"]
    canonical = url(p["slug"])
    sky = p.get("sky", "winter_lake")
    og_img = f"{BASE}/assets/img/og.jpg?v=3"
    ld = json.dumps(schema(p), ensure_ascii=False, indent=1).replace("</", "<\\/")
    return f"""<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{esc(title)}</title>
<meta name="description" content="{esc(desc)}">
<meta name="theme-color" content="#0b1530">
<link rel="canonical" href="{canonical}">
<meta name="robots" content="index, follow, max-image-preview:large, max-video-preview:-1">
<meta property="og:type" content="{'article' if p['section'] != 'Home' else 'website'}">
<meta property="og:site_name" content="SkyDrift">
<meta property="og:url" content="{canonical}">
<meta property="og:title" content="{esc(p.get('og_title', title))}">
<meta property="og:description" content="{esc(desc)}">
<meta property="og:image" content="{og_img}">
<meta property="og:image:width" content="1200">
<meta property="og:image:height" content="630">
<meta name="twitter:card" content="summary_large_image">{TWITTER_SITE}
<meta name="twitter:title" content="{esc(p.get('og_title', title))}">
<meta name="twitter:description" content="{esc(desc)}">
<meta name="twitter:image" content="{og_img}">
<link rel="alternate" type="text/plain" title="SkyDrift for AI assistants" href="/llms.txt">
{chr(10).join(ICONS)}
<link rel="preload" href="/assets/fonts/mona-sans.woff2" as="font" type="font/woff2" crossorigin>
<link rel="stylesheet" href="/assets/site.css">
<script type="application/ld+json">
{ld}
</script>
</head>
<body data-kind="{p.get('kind', 'snow')}">

<div class="sky" aria-hidden="true"><div class="doc-sky page-sky" style="--sky:url(/assets/img/scenes/{sky}-1920.webp);--sky-sm:url(/assets/img/scenes/{sky}-960.webp)"></div><div class="sky-shade"></div></div>
<canvas id="weather" class="weather" aria-hidden="true"></canvas>
"""


def topbar():
    links = "".join(f'<a href="{h}">{esc(t)}</a>' for t, h in C.TOP_NAV)
    return f"""
<header class="top">
  <a class="word" href="/">{word_mark("wm-top")}SkyDrift</a>
  <nav aria-label="Main">{links}</nav>
  <a class="top-buy" href="/download">Download SkyDrift</a>
</header>
"""


def crumbs(p):
    trail = crumb_trail(p)
    items = []
    for i, (name, href) in enumerate(trail):
        if i == len(trail) - 1:
            items.append(f'<li aria-current="page">{esc(name)}</li>')
        else:
            items.append(f'<li><a href="{href}">{esc(name)}</a></li>')
    return f'<nav class="crumbs" aria-label="Breadcrumb"><ol>{"".join(items)}</ol></nav>'


def crumb_trail(p):
    trail = [("SkyDrift", "/")]
    hub = C.SECTION_HUBS.get(p["section"])
    if hub and hub != p["slug"]:
        trail.append((PAGES[hub]["crumb"], f"/{hub}/"))
    trail.append((p["crumb"], f"/{p['slug']}/"))
    return trail


def clip_slot(clip_id, primary=True):
    c = C.CLIPS[clip_id]
    poster_scene = c.get("poster", "winter_square")
    if c.get("ready"):
        poster = f"/assets/media/clips/{c['file']}.jpg"
        poster_attr = f' poster="{poster}"' if os.path.exists(os.path.join(SITE, poster.lstrip("/"))) else ""
        return f"""<figure class="clip is-ready">
  <video muted loop playsinline autoplay preload="metadata"{poster_attr} aria-label="{esc(c['title'])}"><source src="/assets/media/clips/{c['file']}.mp4" type="video/mp4"></video>
  <figcaption>{esc(c['caption'])}</figcaption>
</figure>"""
    return f"""<figure class="clip" data-clip="{c['file']}">
  <div class="clip-frame" style="background-image:url(/assets/img/scenes/{poster_scene}-960.webp)">
    <span class="clip-badge">Clip coming soon</span>
    <span class="clip-play" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="M8 5.5v13l11-6.5z"/></svg></span>
  </div>
  <figcaption><span class="rec">Recording slot {c['n']}</span> {esc(c['caption'])}</figcaption>
</figure>"""


def faq_block(p):
    if not p.get("faq"):
        return ""
    items = "".join(
        f"<details><summary>{esc(q)}</summary><p>{a}</p></details>" for q, a in p["faq"]
    )
    return f'<section class="page-faq" aria-labelledby="faq-h"><h2 id="faq-h">Questions</h2>{items}</section>'


def cta_block(p):
    return f"""<aside class="cta" aria-label="Get SkyDrift">
  <div>
    <p class="cta-title">SkyDrift for Mac</p>
    <p class="cta-sub">$9.99 once for 2 Macs, or $19.99 for up to 6 Macs. macOS 14 Sonoma or later. No subscription, no account.</p>
  </div>
  <div class="cta-btns"><a class="btn" href="{BUY_H}">Buy for 2 Macs</a><a class="btn btn-ghost" href="/download">Download</a></div>
</aside>"""


def related_block(p):
    rel = [PAGES[s] for s in p.get("related", []) if s in PAGES]
    if not rel:
        return ""
    cards = "".join(
        f'<li><a href="/{r["slug"]}/"><span class="rel-kind">{esc(r["kicker"])}</span><b>{esc(r["h1"])}</b><span>{esc(r["card"])}</span></a></li>'
        for r in rel
    )
    return f'<nav class="related" aria-labelledby="rel-h"><h2 id="rel-h">Keep reading</h2><ul>{cards}</ul></nav>'


SOCIAL_ICONS = {
    "instagram": '<rect x="3.5" y="3.5" width="17" height="17" rx="5"/><circle cx="12" cy="12" r="4"/><circle cx="17.2" cy="6.8" r=".6" fill="currentColor"/>',
    "youtube": '<rect x="2.5" y="5.5" width="19" height="13" rx="4"/><path d="M10 9.2v5.6l5-2.8z" fill="currentColor"/>',
    "x": '<path d="M17.8 3.5h2.9l-6.3 7.2 7.4 9.8h-5.8l-4.5-5.9-5.2 5.9H3.4l6.7-7.7L3 3.5h5.9l4.1 5.4zm-1 15.3h1.6L7.3 5.1H5.6z" fill="currentColor" stroke="none"/>',
}


def social_links():
    """The footer's row of social accounts; empty when none are filled in (content.SOCIAL)."""
    items = [
        f'<a href="{esc(url)}" rel="me noopener" target="_blank" aria-label="SkyDrift on {esc(name)}" title="{esc(name)}">'
        f'<svg viewBox="0 0 24 24" aria-hidden="true">{SOCIAL_ICONS[key]}</svg></a>'
        for name, key, url in C.SOCIAL if url
    ]
    return f'\n    <nav class="foot-social" aria-label="SkyDrift elsewhere">{"".join(items)}</nav>' if items else ""


def footer_inner():
    groups = []
    for name, slugs in C.FOOTER_GROUPS:
        links = "".join(f'<li><a href="{h}">{esc(t)}</a></li>' for t, h in slugs)
        groups.append(f'<div><p class="foot-h">{esc(name)}</p><ul>{links}</ul></div>')
    return f"""<footer class="foot foot-full">
  <div class="foot-groups">{"".join(groups)}</div>
  <div class="foot-base">
    <a class="word" href="/">{word_mark("wm-foot")}SkyDrift</a>{social_links()}
    <span class="foot-small">Made by Inertia Projects · <a href="mailto:business@inertiaprojects.info">business@inertiaprojects.info</a> · © 2026</span>
  </div>
</footer>"""


def footer():
    return f"""
{footer_inner()}

<script src="/assets/snow.js"></script>
<script src="/assets/page.js"></script>
</body>
</html>
"""


def page_html(p):
    updated = p.get("updated", C.UPDATED)
    nice = date.fromisoformat(updated).strftime("%-d %B %Y")
    body = "\n".join(p["body"])
    # A body can hold a second clip slot as <!--clip:id-->.
    body = re.sub(r"<!--clip:(\w+)-->", lambda m: clip_slot(m.group(1), primary=False), body)
    clips = ""
    if p.get("clip"):
        clips = clip_slot(p["clip"])
    return (
        head(p)
        + topbar()
        + f"""
<main class="doc page">
  {crumbs(p)}
  <article class="glass doc-card page-card" data-ledge>
    <p class="eyebrow">{esc(p['kicker'])}</p>
    <h1>{p['h1']}</h1>
    <p class="intro">{p['intro']}</p>
    <p class="updated">Updated {nice} · By the SkyDrift team at Inertia Projects</p>
    {clips}
    {body}
    {cta_block(p) if p.get('cta', True) else ''}
    {faq_block(p)}
  </article>
  {related_block(p)}
</main>
"""
        + footer()
    )


# ---------- structured data ----------

ORG = {
    "@type": "Organization",
    "@id": f"{BASE}/#org",
    "name": "Inertia Projects",
    "url": f"{BASE}/",
    "email": "business@inertiaprojects.info",
    "logo": f"{BASE}/assets/img/og.jpg?v=3",
}
_same = [url for _, _, url in C.SOCIAL if url]
if _same:
    ORG["sameAs"] = _same

SITE_NODE = {"@type": "WebSite", "@id": f"{BASE}/#site", "url": f"{BASE}/", "name": "SkyDrift", "publisher": {"@id": f"{BASE}/#org"}}

APP = {
    "@type": "SoftwareApplication",
    "@id": f"{BASE}/#app",
    "name": "SkyDrift",
    "url": f"{BASE}/",
    "description": "A Mac menu bar app that puts realistic snow, rain, live weather and the seasons on your desktop. Snow settles on window tops and the Dock. No Screen Recording or Accessibility permission.",
    "applicationCategory": "LifestyleApplication",
    "operatingSystem": "macOS 14 Sonoma or later",
    "downloadUrl": f"{BASE}/download",
    "image": f"{BASE}/assets/img/og.jpg?v=3",
    "publisher": {"@id": f"{BASE}/#org"},
    "offers": [
        {"@type": "Offer", "name": "Personal (2 Macs)", "price": "9.99", "priceCurrency": "USD", "url": BUY, "availability": "https://schema.org/InStock"},
        {"@type": "Offer", "name": "Family Pack (up to 6 Macs)", "price": "19.99", "priceCurrency": "USD", "url": BUY_FAMILY, "availability": "https://schema.org/InStock"},
    ],
}


def schema(p):
    graph = [ORG, SITE_NODE]
    page_url = url(p["slug"])
    page = {
        "@type": p.get("page_type", "WebPage"),
        "@id": page_url + "#page",
        "url": page_url,
        "name": p["title"],
        "description": p["description"],
        "isPartOf": {"@id": f"{BASE}/#site"},
        "about": {"@id": f"{BASE}/#app"},
        "dateModified": p.get("updated", C.UPDATED),
        "datePublished": C.PUBLISHED,
        "inLanguage": "en",
        "breadcrumb": {"@id": page_url + "#crumbs"},
    }
    if page["@type"] == "Article":
        page["headline"] = strip_tags(p["h1"])
        page["author"] = {"@id": f"{BASE}/#org"}
        page["publisher"] = {"@id": f"{BASE}/#org"}
        page["image"] = f"{BASE}/assets/img/og.jpg?v=3"
    graph.append(page)
    graph.append(APP)
    graph.append({
        "@type": "BreadcrumbList",
        "@id": page_url + "#crumbs",
        "itemListElement": [
            {"@type": "ListItem", "position": i + 1, "name": n, "item": BASE + h}
            for i, (n, h) in enumerate(crumb_trail(p))
        ],
    })
    if p.get("faq"):
        graph.append({
            "@type": "FAQPage",
            "@id": page_url + "#faq",
            "mainEntity": [
                {"@type": "Question", "name": q, "acceptedAnswer": {"@type": "Answer", "text": strip_tags(a)}}
                for q, a in p["faq"]
            ],
        })
    if p.get("howto"):
        h = p["howto"]
        graph.append({
            "@type": "HowTo",
            "@id": page_url + "#howto",
            "name": h["name"],
            "totalTime": h.get("time", "PT5M"),
            "step": [
                {"@type": "HowToStep", "position": i + 1, "name": n, "text": t}
                for i, (n, t) in enumerate(h["steps"])
            ],
        })
    if p.get("itemlist"):
        graph.append({
            "@type": "ItemList",
            "@id": page_url + "#list",
            "name": strip_tags(p["h1"]),
            "itemListElement": [
                {"@type": "ListItem", "position": i + 1, "name": n, **({"url": (BASE + u if u.startswith("/") else u)} if u else {})}
                for i, (n, u) in enumerate(p["itemlist"])
            ],
        })
    clip = p.get("clip")
    if clip and C.CLIPS[clip].get("ready"):
        c = C.CLIPS[clip]
        graph.append({
            "@type": "VideoObject",
            "name": c["title"],
            "description": c["caption"],
            "contentUrl": f"{BASE}/assets/media/clips/{c['file']}.mp4",
            "thumbnailUrl": f"{BASE}/assets/media/clips/{c['file']}.jpg",
            "uploadDate": c.get("uploaded", C.UPDATED),
        })
    return {"@context": "https://schema.org", "@graph": graph}


# ---------- site files ----------

def write(path, text):
    full = os.path.join(SITE, path)
    os.makedirs(os.path.dirname(full), exist_ok=True)
    with open(full, "w", encoding="utf-8") as f:
        f.write(text)


def sitemap():
    rows = [(f"{BASE}/", C.UPDATED, "1.0")]
    for p in C.PAGES:
        rows.append((url(p["slug"]), p.get("updated", C.UPDATED), p.get("priority", "0.8")))
    for path in C.STATIC_PAGES:
        rows.append((f"{BASE}/{path}", C.UPDATED, "0.3"))
    body = "".join(
        f"  <url><loc>{u}</loc><lastmod>{d}</lastmod><priority>{pr}</priority></url>\n" for u, d, pr in rows
    )
    return f'<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n{body}</urlset>\n'


def llms_txt():
    out = [C.LLMS_HEAD.strip(), ""]
    for name, slugs in C.LLMS_SECTIONS:
        out.append(f"## {name}\n")
        for s in slugs:
            p = PAGES[s]
            out.append(f"- [{strip_tags(p['h1'])}]({url(s)}): {p['card']}")
        out.append("")
    out.append("## Optional\n")
    out.append(f"- [Full text of every page]({BASE}/llms-full.txt): all pages above as plain text in one file")
    out.append(f"- [Support]({BASE}/support): licences, moving to a new Mac, common questions")
    out.append(f"- [Privacy]({BASE}/privacy): what the app and the site collect")
    return "\n".join(out) + "\n"


def li_text(inner):
    """A list item may hold a title and a description in separate tags; keep them apart."""
    marked = re.sub(r"</(?:span|p|div|h3|h4|b|strong)>", "\x00", inner)
    pieces = [re.sub(r"\s+", " ", html.unescape(strip_tags(x))).strip() for x in marked.split("\x00")]
    pieces = [x for x in pieces if x]
    if not pieces:
        return ""
    return pieces[0] + (": " + " ".join(pieces[1:]) if len(pieces) > 1 else "")


def to_text(fragment):
    s = fragment
    s = re.sub(r"<li[^>]*>(.*?)</li>", lambda m: "\n- " + li_text(m.group(1)), s, flags=re.S)
    s = re.sub(r"<h2[^>]*>(.*?)</h2>", lambda m: "\n\n## " + strip_tags(m.group(1)) + "\n\n", s, flags=re.S)
    s = re.sub(r"<h3[^>]*>(.*?)</h3>", lambda m: "\n\n### " + strip_tags(m.group(1)) + "\n\n", s, flags=re.S)
    s = re.sub(r"<tr[^>]*>(.*?)</tr>", lambda m: "\n| " + " | ".join(strip_tags(c) for c in re.findall(r"<t[hd][^>]*>(.*?)</t[hd]>", m.group(1), flags=re.S)) + " |", s, flags=re.S)
    s = re.sub(r"<figure.*?</figure>", "", s, flags=re.S)
    s = re.sub(r"</p>\s*", "\n\n", s)
    s = re.sub(r"<[^>]+>", "", s)
    s = html.unescape(s)
    s = re.sub(r"[ \t]+", " ", s)
    s = re.sub(r"\n{3,}", "\n\n", s)
    return s.strip()


def llms_full():
    out = [C.LLMS_HEAD.strip(), "", C.FACTS.strip(), ""]
    for p in C.PAGES:
        out.append("\n---\n")
        out.append(f"# {strip_tags(p['h1'])}\n\nURL: {url(p['slug'])}\nUpdated: {p.get('updated', C.UPDATED)}\n")
        out.append(strip_tags(p["intro"]) + "\n")
        out.append(to_text("\n".join(p["body"])))
        if p.get("faq"):
            out.append("\n## Questions\n")
            for q, a in p["faq"]:
                out.append(f"Q: {q}\nA: {strip_tags(a)}\n")
    return "\n".join(out).strip() + "\n"



# ---------- hand-written pages: shared head links, footer and the home page's structured data ----------

STATIC_CANONICAL = {"index": "/", "download": "/download", "support": "/support", "privacy": "/privacy", "terms": "/terms", "gift": "/gift"}


def home_schema(text):
    faqs = re.findall(r"<details><summary>(.*?)</summary><p>(.*?)</p></details>", text, flags=re.S)
    home = {
        "@type": "WebPage", "@id": f"{BASE}/#page", "url": f"{BASE}/",
        "name": "SkyDrift: snow, rain and live weather on your Mac desktop",
        "isPartOf": {"@id": f"{BASE}/#site"}, "about": {"@id": f"{BASE}/#app"},
        "dateModified": C.UPDATED, "inLanguage": "en",
    }
    graph = [ORG, SITE_NODE, home, APP]
    if faqs:
        graph.append({
            "@type": "FAQPage", "@id": f"{BASE}/#faq",
            "mainEntity": [{"@type": "Question", "name": strip_tags(q), "acceptedAnswer": {"@type": "Answer", "text": strip_tags(a)}} for q, a in faqs],
        })
    return {"@context": "https://schema.org", "@graph": graph}


def replace_block(text, name, inner, anchor_re):
    """Put inner between <!-- build:name --> markers; the first time, the markers replace anchor_re."""
    block = f"<!-- build:{name} -->\n{inner}\n<!-- /build:{name} -->"
    marked = re.compile(rf"<!-- build:{name} -->.*?<!-- /build:{name} -->", re.S)
    if marked.search(text):
        return marked.sub(lambda m: block, text)
    new, n = re.subn(anchor_re, lambda m: block + ("\n" + m.group(0) if name == "head" else ""), text, count=1, flags=re.S)
    if not n:
        raise SystemExit(f"could not place {name} block")
    return new


def patch_static():
    for name in ["index", "download", "support", "privacy", "terms", "thanks", "404", "gift"]:
        path = os.path.join(SITE, name + ".html")
        with open(path, encoding="utf-8") as f:
            text = f.read()
        head = ICONS + ['<link rel="alternate" type="text/plain" title="SkyDrift for AI assistants" href="/llms.txt">']
        if C.X_HANDLE:
            head.append(f'<meta name="twitter:site" content="{C.X_HANDLE}">')
        if name in STATIC_CANONICAL and name != "index":
            head.insert(0, f'<link rel="canonical" href="{BASE}{STATIC_CANONICAL[name]}">')
        if name == "index":
            ld = json.dumps(home_schema(text), ensure_ascii=False, indent=1).replace("</", "<\\/")
            head.append('<meta name="robots" content="index, follow, max-image-preview:large">')
            head.append(f'<script type="application/ld+json">\n{ld}\n</script>')
        text = replace_block(text, "head", "\n".join(head), r'<link rel="stylesheet"[^>]*>')
        text = replace_block(text, "foot", footer_inner(), r'<footer class="foot">.*?</footer>')
        # The header's name gets the mark too (the header itself is hand-written).
        text = re.sub(r'(<header class="top">\s*<a class="word"[^>]*>)(?:<svg class="word-mark".*?</svg>)?SkyDrift</a>',
                      lambda m: m.group(1) + word_mark("wm-top") + 'SkyDrift</a>', text, count=1, flags=re.S)
        with open(path, "w", encoding="utf-8") as f:
            f.write(text)

ASCII_MAP = {"×": "x", "·": "-", "›": ">", "…": "...", " °C": " degrees C", "°C": " degrees C", "°": " degrees", "€": "EUR ",
             "’": "'", "‘": "'", "“": '"', "”": '"', "–": "-", "—": "-", "\u00a0": " "}


def ascii_text(text):
    """Plain-text files are served without a charset, so keep them ASCII."""
    for k, v in ASCII_MAP.items():
        text = text.replace(k, v)
    bad = sorted({c for c in text if ord(c) > 127})
    assert not bad, f"non-ASCII left in a text file: {bad}"
    return text


def main():
    patch_static()
    for p in C.PAGES:
        write(os.path.join(p["slug"], "index.html"), page_html(p))
    write("sitemap.xml", sitemap())
    write("robots.txt", C.ROBOTS)
    write("llms.txt", ascii_text(llms_txt()))
    write("llms-full.txt", ascii_text(llms_full()))
    print(f"Built {len(C.PAGES)} pages, sitemap.xml, robots.txt, llms.txt, llms-full.txt")


if __name__ == "__main__":
    main()
