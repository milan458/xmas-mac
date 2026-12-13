# Notes for Claude sessions

- The plan of record is `docs/PLAN.md`. Follow its build order (section 7); each step ends with something
  that can be screen-recorded. The owner signs off on the look after steps 2, 5 and 6.
- The product is **SkyDrift**, bundle id `app.skydriftmac.skydrift`, site skydriftmac.app (owner, 13 Dec 2026).
  The Swift targets keep their internal names (CozyKit, CozyApp, CozySaver); user-facing text says SkyDrift.
- Cloud sessions run on Linux with no Swift toolchain: GitHub Actions (`.github/workflows/ci.yml`, macOS)
  is the compiler. Push, then check the run with `gh api repos/milan458/xmas-mac/actions/runs`.
- Keep platform-independent logic in `CozyKit` (testable); AppKit, Metal and SwiftUI in `CozyApp`.
- The shader lives as a string in `CozyKit/SnowShaderSource.swift`. Struct layouts must match
  `ShaderTypes.swift`, and `SnowMath.position` must mirror the vertex shader. Tests check the layouts.
- Never draw particles with SwiftUI Canvas (power). Snow is procedural; every object is a finished asset
  made outside the app (docs/PLAN.md, section 5).
- No Screen Recording permission, ever. Read window positions with `CGWindowListCopyWindowInfo` only.
- Credit spend on image or video generation needs the owner's approval first, with the price stated.
