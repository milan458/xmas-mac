# CozyApp (working name)

A Mac menu bar app that puts realistic snow and weather on a normal desktop. The full plan is in
[docs/PLAN.md](docs/PLAN.md); research is in [docs/research](docs/research); v1 design assets and the
reference mock are in [design](design).

## Status

Build order step 1 of 13 (docs/PLAN.md, section 7): **overlay and falling snow**.

- A transparent, click-through overlay window on every screen, on every Space.
- Three depth layers of fine, plain white flakes with slow sway and gusting wind, drawn with Metal.
  The whole field is one static buffer; each frame the CPU advances a few offsets and uploads 64
  bytes, so the cost does not grow with the flake count.
- Menu bar panel: on/off, snowfall amount, snow behind windows, show in screen recordings (on by default).
- Courtesy: pauses when the screen is hidden (full-screen app, display asleep); Low Power Mode
  draws fewer flakes at 30 fps; battery runs at 30 fps; Reduce Motion slows and steadies the fall.
- No permission prompts. Snow fades in about a second after launch, with no setup screen.

Not yet: snow settling on windows (step 2), shake and drag (step 3), toys, licensing, signing.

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
| `Sources/CozyKit` | Platform-independent snow model: layer presets, flake field, motion, Metal shader source |
| `Sources/CozyApp/App` | `@main`, `MenuBarExtra`, app delegate |
| `Sources/CozyApp/Overlay` | Overlay windows, one per screen, and the manager that follows settings and screens |
| `Sources/CozyApp/Snow` | Metal pipeline and per-screen renderer |
| `Sources/CozyApp/System` | Settings (UserDefaults) and system conditions (Low Power, battery, Reduce Motion) |
| `Sources/CozyApp/UI` | The menu bar panel |
| `Packaging`, `scripts` | Info.plist template and the `.app` bundling script |
| `docs/performance.md` | CPU and energy measurements, filled in on a real Mac |

## Open questions for the owner

Product name, icon and bundle id; licence terms; Intel support (the build is universal for now);
realistic or stylised plough, flyover and snowman. See docs/PLAN.md, sections 1 and 9.
