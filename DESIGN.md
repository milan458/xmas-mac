---
name: SkyDrift website (Forecast)
description: A weather app for your desktop. The page's sky moves through the year as you scroll, and the weather on it follows.
colors:
  night: "#0b1530"
  white: "#ffffff"
  ink-2: "rgba(255, 255, 255, 0.82)"
  ink-3: "rgba(255, 255, 255, 0.64)"
  line: "rgba(255, 255, 255, 0.16)"
  recording-red: "#c4282f"
typography:
  display:
    fontFamily: "Mona Sans, -apple-system, BlinkMacSystemFont, system-ui, sans-serif"
    fontSize: "clamp(110px, 17vw, 260px)"
    fontWeight: 200
    lineHeight: 0.86
    letterSpacing: "-0.045em"
    fontVariation: "'wdth' 125"
  headline:
    fontFamily: "Mona Sans, -apple-system, BlinkMacSystemFont, system-ui, sans-serif"
    fontSize: "clamp(44px, 6vw, 92px)"
    fontWeight: 300
    lineHeight: 0.98
    letterSpacing: "-0.035em"
    fontVariation: "'wdth' 118"
  numeral:
    fontFamily: "Mona Sans, -apple-system, BlinkMacSystemFont, system-ui, sans-serif"
    fontSize: "104px"
    fontWeight: 200
    lineHeight: 0.9
    letterSpacing: "-0.05em"
    fontVariation: "'wdth' 125"
  title:
    fontFamily: "Mona Sans, -apple-system, BlinkMacSystemFont, system-ui, sans-serif"
    fontSize: "21px"
    fontWeight: 600
    lineHeight: 1.2
  body:
    fontFamily: "Mona Sans, -apple-system, BlinkMacSystemFont, system-ui, sans-serif"
    fontSize: "17.5px"
    fontWeight: 400
    lineHeight: 1.55
rounded:
  card: "28px"
  card-phone: "24px"
  control: "18px"
  pill: "999px"
spacing:
  wrap: "min(1200px, calc(100vw - 48px))"
  card-pad: "22px"
  grid-gap: "18px"
components:
  button-primary:
    backgroundColor: "{colors.white}"
    textColor: "{colors.night}"
    rounded: "{rounded.pill}"
    padding: "16px 24px"
  button-ghost:
    backgroundColor: "rgba(255, 255, 255, 0.14)"
    textColor: "{colors.white}"
    rounded: "{rounded.pill}"
    padding: "16px 24px"
  card:
    backgroundColor: "rgba(255, 255, 255, 0.11)"
    textColor: "{colors.white}"
    rounded: "{rounded.card}"
    padding: "{spacing.card-pad}"
  recording-tag:
    backgroundColor: "{colors.recording-red}"
    textColor: "{colors.white}"
---

# SkyDrift website

The home page is `site/index.html`, with everything it loads in `site/assets/` (`site.css`, `site.js`,
`snow.js`, one font, scenes, toys and the flame clip). Chosen by the owner on 13 Dec 2026 from four
directions; the other three (Snow Globe, Desktop, Windowpane) are in git history at commit 46249c3.

Text pages (`privacy.html`, `terms.html`, `thanks.html`, the last one Dodo's return page) share the stylesheet:
one still winter-lake sky, light snow, and a darker glass card for reading (`.doc`, `.doc-card`, `.steps`),
with `assets/doc.js`. No page mentions refunds until the owner decides on a policy.

## Overview

A weather app for your desktop. Full-bleed painted skies (the app's own screen-saver scenes) crossfade as
each section takes the middle of the screen: winter night, a lantern-lit square, spring dawn, summer dusk,
autumn gold, then back to a winter lake for privacy, pricing and questions. Weather from the app's own
engine falls over everything and matches the sky: snow, rain, petals, butterflies or leaves. Content sits
in weather-widget glass cards, and the glass cards are ledges: snow settles on their top edges.

The hero reads like the current-conditions screen of a weather app: a place line ("Your desktop"), one
huge thin word for the condition, the condition line, and a strip of the app's weather modes, which
change the sky and what falls.

## Colors

Colour comes from the scenes; the interface is white on night. `night` is the ground behind the sky
layers and the text on white buttons. Secondary text uses `ink-2` and `ink-3`, never below `ink-3` for
anything a visitor needs to read. A shade over the sky (darker at the top, bottom and left) keeps white
text readable on every scene. `recording-red` is used only on "Recording slot" tags.

## Typography

Mona Sans only, self-hosted as one variable file (weight 200 to 900, width 75 to 125%). Display, headlines
and numerals are wide and light; titles and body stay at normal width. Numerals are tabular. Big numbers
state real product facts only (24 Advent days, 6 folders, 0 screen recording, 30 fps on battery, prices).

## Layout

Content width `wrap`; sections start 22vh apart (14vh on phones). Season sections are one screen tall with
a single card to one side, so the scene shows. Card grids: four, three or two columns, one column at
820 px and below. The hero is a two-column grid (copy, buy card) over the full-width mode strip.

## Elevation & Depth

Glass is Apple's Liquid Glass: `backdrop-filter: blur(26px) saturate(170%)`, a faint night underlay,
a 1 px inner highlight on top, a hairline rim, and a soft 60 px shadow below. Glass only ever sits on a
photographic sky. The weather canvas is fixed above the content (`z-index: 2`, no pointer events).

## Components

- Mode strip: a radio group; arrow keys move through it. Each mode swaps the hero's sky, the falling
  weather and the condition word.
- Glass card: optional card head (16 px icon and a sentence-case label over a hairline), title, body.
- Number card: one large numeral, a title, a line of text and optionally a row of four toy pictures.
- Buy: white pill buttons to Dodo (`dodo.pe/skydrift-2-macs`, `dodo.pe/skydrift-family`).
- Live check: a form that asks Open-Meteo (geocoding, then current weather) from the visitor's browser,
  only on submit, and maps the answer the way `CozyKit/Weather.swift` does.
- Recording slot: a scene image with a red tag naming the clip to record.

## Do's and Don'ts

- Do keep every claim checkable against PRODUCT.md. No invented reviews, counts, press or benchmarks.
- Do honour Reduced Motion (the engine thins the weather; transitions are cut) and keep the copy
  readable if scripts fail.
- Don't draw toys in CSS or SVG; use the app's finished assets. Icons are simple stroked SVGs.
- Don't add trackers or third-party requests beyond the on-demand Open-Meteo check.
- Image provenance: scenes and toys are the app's own assets (`Assets/SaverScenes`,
  `Sources/CozyApp/Resources/Toys`), resized to WebP; `assets/img/fox/` are cut from the app's own fox rig renders (docs/prototypes/fox-coats-preview.png); `assets/img/og.jpg` is a frame of a real recording of the app (site/assets/media/clips/10-desktop-toys.mp4 at 12 s; 17 Dec 2026).
  Nothing was generated for the site.

## Christmas dress (December 2026)

From 15 Dec 2026 the home page wears a Christmas theme, picked by the owner from the mocks in `design/xmas`:
D's stage (the app's tree and gifts in the hero, stockings hung from the nav, Santa's sleigh flying left to right),
B's countdown in place of the big "Snow" (picking Snow on the weather strip brings it back), A's fairy lights
along the top of the page and every card, and C's gift wrap on the price (bow, ribbon, To/From tag, red Buy).
B's advent doors were tried in place of the weather strip and taken out the same day: the owner wants the strip.
It lives in `site/assets/xmas.css` and `site/assets/xmas.js`, keyed on `<html data-xmas>` in `site/index.html`;
`.x-only` elements show only with it, `.x-off` elements hide. `xmas.js` drops the attribute outside December.
To take it down early, delete `data-xmas` from the `<html>` tag.
