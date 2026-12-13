# CozyApp (working name)

A Mac menu bar app that puts realistic snow and weather on a normal desktop. The full plan is in
[docs/PLAN.md](docs/PLAN.md); research is in [docs/research](docs/research); v1 design assets and the
reference mock are in [design](design).

## Status

All 13 build-order steps (docs/PLAN.md, section 7) have a first version. The owner has not yet signed
off on the look (planned after steps 2, 5 and 6), and nothing past step 3 has been seen running on a
real Mac yet: CI compiles it and runs the model tests, but drawing, input and timing need a look.

- **Falling snow (1):** a transparent, click-through overlay on every screen and Space; three depth
  layers of fine white flakes with sway and gusting wind, drawn with Metal.
- **Settled snow (2):** uneven strips on window tops (only where no window in front covers the edge),
  on the Dock, and a drift along the bottom of each screen up to 80 pt deep. Window positions come
  from `CGWindowListCopyWindowInfo` (no permission).
- **Shake and drag (3):** a shake knocks a window's snow off in clumps that land on what is below.
- **Tree and gift (4):** finished pictures (docs/assets.md) standing on the front window with room
  above it, or on the ground. They move with the window and fade when a window in front covers them.
  The tree's 32 bulbs twinkle on their own timers.
- **Campfire (5):** charred logs on the ground drift with a real flame clip (seamless 4.5 s loop,
  luma-keyed), a flickering warm glow, rising embers, and a hollow melted in the drift.
- **Window lights (6):** a sagging wire along window tops with multicolour bulbs that twinkle and glow;
  hidden where a window in front covers them. Bulb art is drawn in code for now.
- **Snowballs and snowman (7):** the pointer rolls snowballs; they grow as they pick up snow, fall off
  edges, land and stack. Three stacked make a snowman; the Snowman button builds one.
- **Plough (8):** clears the drift along the bottom of the main screen, pushing a growing mound.
- **Bury and dig out (9):** snow rises to a whiteout, then a big plough clears three bands back and
  forth and the piles are dug out. Click or Esc stops it.
- **Frost (10):** fern frost, thicker at the edges; drag to scrape it off; it thaws after about 40 s.
- **Settings (11):** open at login, fade during calls (camera or microphone in use, read from device
  status, no permission), hide for chosen apps, snow per display, show in screen recordings.
- **Weather (12):** Snow, Rain or Live. Rain draws streaks and melts the piles. Live asks for location
  only when picked, rounds it to about 1 km and reads MET Norway's free forecast every 30 minutes.
- **First run and release (13):** 25 s after the first launch the plough drives across once.
  `scripts/release.sh` signs with a Developer ID, notarises, staples and builds a DMG.
- **Courtesy throughout:** pauses when hidden or asleep; Low Power Mode and battery run at 30 fps;
  Reduce Motion slows the fall. The only permission it ever asks for is location, and only for Live.

What needs the owner is listed at the end of this file.

## Run it

Needs macOS 14 or later and Xcode 16 or the Swift 6 toolchain.

```bash
swift run
```

or, to run it as a real menu bar app bundle (no Dock icon):

```bash
./scripts/run.sh
```

`swift test` runs the snow model tests, including a check that the Metal shader compiles.

Without Xcode: each push builds a universal, ad-hoc signed `CozyApp.zip` in GitHub Actions (CI
workflow, artifacts section). After unzipping, clear the download quarantine once:

```bash
xattr -dr com.apple.quarantine CozyApp.app
```

## Layout

| Path | What |
|---|---|
| `Sources/CozyKit` | Platform-independent model and Metal shader source: flakes, piles, clumps, snowballs, lights, bury timeline, frost mask, forecast reading |
| `Sources/CozyApp/App` | `@main`, `MenuBarExtra`, app delegate |
| `Sources/CozyApp/Overlay` | Overlay windows, one per screen, and the manager that follows settings and screens |
| `Sources/CozyApp/Snow` | Metal pipeline and per-screen renderer |
| `Sources/CozyApp/Settled` | Window tracking and settled snow |
| `Sources/CozyApp/Toys` | Tree, gift, campfire, lights, snowballs, plough; texture loading; art drawn in code |
| `Sources/CozyApp/Effects` | Bury and frost |
| `Sources/CozyApp/Resources/Toys` | Finished pictures and the flame clip (docs/assets.md) |
| `Sources/CozyApp/System` | Settings, system conditions, call and front-app detection, weather service, login item |
| `Sources/CozyApp/UI` | The menu bar panel and the Settings window |
| `Packaging`, `scripts` | Info.plist template, entitlements, `bundle.sh` (ad hoc build) and `release.sh` (notarised DMG) |
| `docs/performance.md` | CPU and energy measurements, filled in on a real Mac |

## Open questions for the owner

- **Look sign-off** after trying the CI build: snow and piles (step 2), tree, gift and campfire
  (step 5), window lights (step 6).
- **Art still drawn in code,** each needing a finished picture (prompts in docs/assets.md): string-light
  bulb, plough (realistic or stylised first), snowman face and arms, frost texture.
- **Name, icon, bundle id** (placeholders: CozyApp, `com.example.cozyapp`). The MET Norway User-Agent
  also needs a real contact address or site once these exist (`WeatherService.userAgent`).
- **Licence terms and updates:** trial or paid-only, licence checks, and whether to ship Sparkle.
- **Intel support:** the build is universal for now.
- **Full-screen apps:** snow or not (the plan says pause; your Spaces recording showed snow).
- **Developer ID:** `scripts/release.sh` needs a Developer ID Application certificate and a notarytool
  profile on a Mac.
