# Content: short vertical video (Reels, TikTok, Shorts)

From `docs/CHANGE_PLAN.md` 1.10 (17 Dec 2026). Reels and TikTok are where buyers first see SkyDrift;
most arrive on a phone. Clips are cut with `design/reels/cut.py` (run `--list` to see which moments
have a source and which need recording).

## Format rules

- 1080x1920, H.264, 12 to 21 seconds, loops cleanly (the script cross-fades the end into the start).
- The moment happens in the first second. No logo intro, no title card.
- One hook line on screen for the first 2 seconds, then the app speaks for itself.
- Silent export. Add a licensed track inside Instagram or TikTok (trending sounds lift reach; the
  file stays clean for every platform).
- Real recordings of the app only. Nothing generated, nothing sped up without saying so.
- Never imply SkyDrift is an Apple feature ("Apple added snow" style hooks draw "Apple is a joke"
  replies and mislead).
- Never claim a figure that is not in `docs/performance.md`, and never say it needs a permission:
  it needs neither Screen Recording nor Accessibility.
- Expect about one clip in four to ten to travel. Post several a day in season rather than polishing one.

## Hooks (rendered as variants, `--all-hooks`)

1. "no one: my Mac on December 1st"
2. "the Mac app everyone needs this December"
3. "it's snowing on my MacBook"
4. "POV: you shook the window" (only on the drag-and-shake clip)

## Caption

```
Snow that lands on your windows and Dock ❄️ Comment SNOW and I'll send you the link.
SkyDrift for Mac · $9.99 once for 2 Macs
```

The comment keyword needs a comment-to-DM tool on the account (CHANGE_PLAN Part 3, item 6). Until
that exists, put the link in the bio. Prices in captions follow the site; update them if the
prices change.

## Links: the `?r=` scheme

Every post gets its own link so sales can be counted per clip, with no cookies:

```
https://skydriftmac.app/?r=<platform>-<moment>-<nn>
```

- platform: `ig`, `tt`, `yt`, `x`
- moment: the name from `cut.py` (`plough`, `brush`, `drag-shake`, `snowman`, `santa`, `snowball`,
  `bury-dig`, `frost`, `campfire`, `cpu`)
- nn: two-digit take number, e.g. `ig-plough-01`, `ig-plough-02` for a second hook

Lowercase letters, digits and hyphens, at most 40 characters; anything else is dropped. The site
keeps the value for the visit (sessionStorage) and adds it to every checkout link as
`metadata_ref`, so the order carries it. `utm_source` and `utm_content` are read too
(`ig` + `plough-01` become `ig-plough-01`). The app's own checkout links use `ref=app-trial`.

## 14-day posting list

Two to three posts a day on Instagram; the same files to TikTok and YouTube Shorts the same day.

| Day | Clips | Notes |
|---|---|---|
| 1 | plough h1, santa h2 | Plough is the category's biggest moment. |
| 2 | plough h3, snowman h1 | |
| 3 | frost h2, bury-dig h1 | |
| 4 | santa h3, snowball h1 | |
| 5 | plough h2, frost h3 | Re-cut plough from new footage if it has arrived. |
| 6 | brush h1, drag-shake h4 | Needs new recordings (Part 3, item 7). Otherwise repeat the best of days 1 to 4 with a new hook. |
| 7 | best performer re-posted with a new hook | Read sales by `ref` first. |
| 8 | brush h3, snowman h2 | |
| 9 | drag-shake h4, bury-dig h2 | |
| 10 | campfire h1 | Needs recording. |
| 11 | phone-filmed take of the plough | Film the MacBook with a phone; test against the screen recording. |
| 12 | santa h1, frost h1 | |
| 13 | best two by sales, new hooks | |
| 14 | cpu h3 | Only once `docs/performance.md` has a measured figure. |

After Christmas: January snow days and Live weather ("it's snowing outside, so it's snowing on my
Mac"), then the seasons. Plan to be posting again by the last week of October 2027: the season
peaked 15 to 26 November.
