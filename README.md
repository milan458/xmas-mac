# CozyApp (working name)

A Mac menu bar app that puts realistic snow and weather on a normal desktop. The full plan is in
[docs/PLAN.md](docs/PLAN.md); research is in [docs/research](docs/research); v1 design assets and the
reference mock are in [design](design).

## Status

Build order steps 1 to 3 of 13 (docs/PLAN.md, section 7) are in; the owner has not yet signed off on
the look after step 2.

- **Falling snow (step 1):** a transparent, click-through overlay on every screen and Space; three
  depth layers of fine white flakes with sway and gusting wind, drawn with Metal. The CPU uploads 64
  bytes a frame however many flakes there are.
- **Settled snow (step 2):** a thin, uneven strip builds up on window tops (only where no window in
  front covers the edge), on the Dock when its width can be read without permission, and along the
  bottom of each screen, where it keeps growing into a drift up to 80 pt deep. Window positions come
  from `CGWindowListCopyWindowInfo` (no permission), polled 10 times a second and 60 times a second
  while the mouse drags; piles are moved along each window's velocity between polls.
- **Shake and drag (step 3):** a shake or a very fast move turns a window's snow into lit clumps that
  fall and land on the next window top or the drift below, adding to it. Brisk drags shed crumbs;
  slow drags carry the snow.
- **Panel:** on/off, snowfall amount, pile on windows, snow behind windows, show in screen recordings
  (on by default), Copy Diagnostics.
- **Courtesy:** pauses when the screen is hidden or asleep; Low Power Mode draws fewer flakes at
  30 fps; battery runs at 30 fps; Reduce Motion slows and steadies the fall. No permission prompts.

Open: whether full-screen apps should get snow (the plan says pause; the owner's Spaces show snow),
and whether the Dock pile works without Accessibility (use Copy Diagnostics). Next: toys (step 4),
or the plough (step 8) brought forward to clear the drift.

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
