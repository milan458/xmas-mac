# Mac App Store: feasibility note (change plan 2.13)

Investigation only, 17 Dec 2026. Nothing has been ported. The owner decides whether to go ahead.

## Short answer

A Mac App Store edition is possible. The core of the app (snow, settled snow on windows and the Dock,
toys, weather, seasons, music, Shortcuts) works inside the App Sandbox with no extra permission. Four
things would have to go or change: in-app updates (Sparkle), our own licence keys, the one-click screen
saver install, and dressing the Desktop, Documents and Downloads folder icons on its own. Reading the
Dock's settings needs a sandbox exception that App Review may refuse; without it, the Dock edge comes
from the Dock's window frames alone, which is good on most Macs but less exact.

None of this can be confirmed from Linux. Every "works" below is from how the API behaves in the
sandbox, and needs one sandboxed test build on a real Mac before any decision about money.

## Feature by feature

| Feature | How the app does it now | In the sandbox |
|---|---|---|
| Snow overlay windows above everything | Borderless click-through windows at a high level | Works. Nothing special needed. |
| Window positions | `CGWindowListCopyWindowInfo`, bounds only | Works. Bounds need no permission in or out of the sandbox; only window titles would need Screen Recording, and we never read them. |
| Closed and minimised windows | The same window list with `.optionAll` | Works. |
| Dock size and position | Dock windows from the window list, plus `com.apple.dock` preferences read with `CFPreferencesCopyAppValue` (`DockSettings.swift`) | The preferences read is blocked: the sandbox only lets an app read its own preferences. It needs the `com.apple.security.temporary-exception.shared-preference.read-only` entitlement for `com.apple.dock`. App Review often questions temporary exceptions. Fallback: use the Dock windows alone; the edge is found, but auto-hide, magnification and the minimised-window count become guesses. |
| Spaces (one desktop or several) | `com.apple.spaces` preferences | Same exception as the Dock, or drop it (it only refines the minimised-window count). |
| Call fading | Core Audio: is any input device running somewhere | Works. Reading device state needs no microphone access. |
| Idle detection (snow when you step away) | `CGEventSource` seconds since last event | Works. |
| Pointer play | Global and local mouse monitors | Works. Mouse events need no permission; keyboard monitoring would, and we use none. |
| Keyboard shortcuts | Carbon `RegisterEventHotKey` | Works. |
| Battery and Low Power | IOKit power sources | Works. |
| Live weather | HTTPS to the forecast service | Works with the outgoing-network entitlement. |
| Desktop scenes (wallpapers) | Pictures copied to Application Support, then `NSWorkspace.setDesktopImageURL` | Works: Application Support is inside the app's container, and App Store wallpaper apps do this. Putting the user's own picture back may need a check, as its file is outside the container. |
| Folder icons | `NSWorkspace.setIcon` on folders the user picks, and automatically on Desktop, Documents and Downloads | Folders picked in an open panel work (kept with security-scoped bookmarks). Dressing Desktop and Documents on its own does not; the user would pick them once in an open panel. Downloads has its own entitlement. |
| Screen saver | `ScreenSaverInstaller` copies the saver into `~/Library/Screen Savers` | Blocked: outside the container. Installing a code bundle from the app is also the kind of thing App Review refuses. It would be a separate free download from skydriftmac.app. |
| Launch at login | `SMAppService` | Works. |
| Shortcuts, Siri, Focus filter | App Intents | Works. |
| `skydrift://` links | URL scheme | Works. |
| Updates | Sparkle | Must go. The App Store updates the app. |
| Licences | Dodo Payments keys and our licence server | Must go. Unlocking the app inside it has to use Apple's own purchase: a paid app, or a free download with an in-app purchase. Apple keeps 15% under the Small Business Program (30% otherwise). |
| Gift codes and coupons | Our backend | Must go inside the app. Apple has its own offer codes. |
| Music box, sounds, thunder | Synthesised in the app | Works. |

## What a port would take

1. A second build configuration (`APPSTORE` flag): no Sparkle, no licence window, no screen saver
   installer, folder icons only through an open panel, Dock settings behind the exception or off.
2. Sandbox and hardened-runtime entitlements: app sandbox, outgoing network, user-selected
   read-write files, Downloads read-write, and possibly the Dock preferences exception.
3. A StoreKit purchase (or a paid app) in place of the licence, and a way for people who bought on the
   site to keep using the site build. The two builds can't share a licence without breaking App Store
   rules, so they would be two separate purchases.
4. An App Store Connect record, screenshots, a privacy label (no data collected), and review.
5. One sandboxed test build on a real Mac first, to check the Dock edge without its preferences and
   the wallpaper restore.

Rough size: a few days of work for the build and purchase, plus review time. Review timing is not
predictable in December.

## Questions for the owner

- Is 15% to Apple, and a second price list, worth the reach of the App Store?
- Ship without the Dock preferences exception (safer for review, rougher Dock snow), or ask for it?
- Should site buyers get anything on the App Store, or are the two editions separate?
