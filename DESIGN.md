---
name: SkyDrift landing page (four directions, pre-selection)
description: Snow that settles on your Mac. Four full landing-page worlds under site/directions/, one to be chosen.
colors:
  globe-spruce: "#0c2721"
  globe-brass: "#d9b762"
  globe-snow: "#f4f9f6"
  desktop-ink: "#f4f7fb"
  desktop-dark-ink: "#101826"
  desktop-blue: "#0071e3"
  pane-frost: "#edf3f7"
  pane-paint: "#f8fafc"
  pane-ink: "#0d1a2a"
  forecast-night: "#0b1530"
  forecast-white: "#ffffff"
  recording-red: "#c4282f"
typography:
  globe-display:
    fontFamily: "Gloock, Iowan Old Style, Georgia, serif"
    fontWeight: 400
  globe-text:
    fontFamily: "Hanken Grotesk, -apple-system, system-ui, sans-serif"
  desktop-text:
    fontFamily: "Geist, -apple-system, system-ui, sans-serif"
  pane-display:
    fontFamily: "Bricolage Grotesque, -apple-system, system-ui, sans-serif"
    fontWeight: 790
    lineHeight: 0.92
    letterSpacing: "-0.04em"
    fontVariation: "'wdth' 76"
  forecast-display:
    fontFamily: "Mona Sans, -apple-system, system-ui, sans-serif"
    fontWeight: 200
    lineHeight: 0.86
    letterSpacing: "-0.045em"
    fontVariation: "'wdth' 125"
rounded:
  desktop-window: "22px"
  forecast-card: "28px"
  pill: "999px"
components:
  desktop-button-primary:
    backgroundColor: "{colors.desktop-blue}"
    textColor: "{colors.desktop-ink}"
    rounded: "{rounded.pill}"
  pane-button-primary:
    backgroundColor: "{colors.pane-ink}"
    textColor: "{colors.pane-paint}"
    rounded: "{rounded.pill}"
  forecast-button-primary:
    backgroundColor: "{colors.forecast-white}"
    textColor: "{colors.forecast-night}"
    rounded: "{rounded.pill}"
  recording-tag:
    backgroundColor: "{colors.recording-red}"
    textColor: "{colors.forecast-white}"
---

# SkyDrift landing page

Four competing directions live under `site/directions/` (index at `site/directions/index.html`). The owner picks one;
then this file is cut down to that direction's tokens and the others are deleted. The live coming-soon page,
`site/index.html`, is separate and untouched.

## Overview

Every direction sells the same product with the same copy, prices and checkout links (PRODUCT.md), and every hero
carries a live demo built on two shared scripts:

- `shared/snow.js`: Canvas 2D snow whose piles settle on any `[data-ledge]` element, ride along with it, break
  into clumps when it is shaken, and brush off under the pointer. Also rain, petals, butterflies and leaves.
- `shared/frost.js`: fern frost after the app's Frost toy, scraped by the pointer, regrowing or thawing.

| | World | Material | Type |
|---|---|---|---|
| A Snow Globe (`globe/`) | A keepsake globe holding a tiny desktop, in a spruce-velvet cabinet | Glass dome, brass plaques | Gloock + Hanken Grotesk |
| B Desktop (`desktop/`) | The page is a Mac desktop running SkyDrift | Liquid Glass windows, menu bar, Dock | Geist |
| C Windowpane (`pane/`) | Indoors, looking out through frosted glass | White-painted sash, frost | Bricolage Grotesque, condensed |
| D Forecast (`forecast/`) | A weather app whose sky moves through the year | Weather-widget glass cards | Mona Sans, wide and light |

## Colors

Each direction keeps to its own palette (frontmatter, prefixed by direction). The only shared colour is
`recording-red`, used solely on "Recording slot" tags, darkened so white text passes 4.5:1.

## Typography

One family per direction (A pairs a display serif with a sans). Display sizes use `clamp()`; body text stays
16 to 18.5 px with 1.5 to 1.55 line height. Numerals in D are wide and light (`wdth` 125, weight 200).

## Elevation & Depth

Glass is the product's own material (macOS Liquid Glass), not decoration: blur 22 to 26 px with saturation 160 to
180%, a 1 px inner highlight on top, and a soft offset shadow below. It sits only on photographic scenes, never on
flat colour. C has no glass in its frame: the depth there comes from the painted bevel and the frost.

## Components

- Buy buttons: pill, solid, one per fold at most; checkout links go to Dodo (`dodo.pe/skydrift-2-macs`,
  `dodo.pe/skydrift-family`).
- Recording slots: a real scene image with a red tag naming the clip to record. Replace each with a muted,
  looping, captioned screen recording of the app.
- Toys: always the app's finished assets from `shared/img/toys/`; the flame is `shared/media/flame-alpha.webm`
  (VP9 with alpha) with `flame.mp4` as fallback (screen-blended, marked `.is-mp4`).

## Do's and Don'ts

- Do keep every claim checkable against PRODUCT.md. No invented reviews, user counts, press or performance numbers.
- Do let the demos honour Reduced Motion (fewer flakes, no auto animation) and keep text readable without scripts.
- Don't draw a toy or object in CSS or SVG; use the shipped asset.
- Don't add a permission, tracker or third-party request. The one exception is D's city check, which sends the
  typed city to Open-Meteo only when the visitor presses the button.
- Image provenance: scenes and toys are the app's own assets (`Assets/SaverScenes`, `Sources/CozyApp/Resources/Toys`),
  resized to WebP; `shared/img/thumbs/` are screenshots of these pages. Nothing was generated for the site.
