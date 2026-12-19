# SkyDrift for Windows: plan

Started 19 Dec 2026 at the owner's request. The Mac app stays the reference. Windows gets the same snow, toys,
fox and menu, built natively. The code lives in `Windows/` and the translation rules are in `Windows/README.md`.

## Why native C#

- **Language and framework:** C# on .NET 10 (LTS), Direct3D 11 for drawing, and WinUI 3 for the tray panel and
  Settings.
- **Swift on Windows was considered and turned down.** Only CozyKit would carry over unchanged, and a C bridge to
  its many Swift types would cost more than translating it. Everything above CozyKit is Mac-specific and is
  rebuilt either way.
- **CozyKit is translated file by file into `Windows/CozyKit`.** Each Swift file has a C# twin, and the tests come
  across too.
- **Random numbers reproduce Swift's algorithms bit for bit, so a seed gives the same behaviour on both
  platforms.** A test checks this against values printed by real Swift.

## What carries over

| Part | Windows |
|---|---|
| All art (toys, fox, wardrobe, scenes) | Used as is |
| CozyKit logic, 40 files, 231 tests | Translated to C# (step 1) |
| Snow and sprite shaders (Metal) | Translated to HLSL (step 2) |
| Overlay, window tracking, toys, menu, settings | Rebuilt (steps 2 to 5) |
| Screen saver | A `.scr`, which is a plain program |
| Licences (Dodo) and the update feed | Same keys; WinSparkle reads the Sparkle appcast format |

## How each Mac piece maps

- **Overlay.**
  - On the Mac this is a borderless window per screen.
  - On Windows it is a layered, click-through, topmost window per monitor (`WS_EX_LAYERED | WS_EX_TRANSPARENT |
    WS_EX_TOPMOST | WS_EX_NOACTIVATE`), drawn by a DirectComposition swap chain with premultiplied alpha.
  - The window catches the mouse only over toys, by switching `WS_EX_TRANSPARENT` off there, as
    `setCatchesPointer` does on the Mac.
- **Window positions.**
  - On the Mac: `CGWindowListCopyWindowInfo`.
  - On Windows: `EnumWindows` with `DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)`, skipping cloaked windows
    (`DWMWA_CLOAKED`, used for other virtual desktops). `SetWinEventHook` reports moves.
  - None of this needs a permission, so the privacy promise holds: no screen capture, no accessibility, no
    admin rights.
- **Dock to taskbar.**
  - `SHAppBarMessage(ABM_GETTASKBARPOS)` gives the taskbar's edge and size.
  - Windows 11 always has it at the bottom. Windows 10 allows any edge and auto-hide.
- **Menu bar to tray.** A `Shell_NotifyIcon` tray icon opens the three-tab panel (Weather, Decorate, Play).
- **"Show in screen recordings."** `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)`.
- **Full screen.** `SHQueryUserNotificationState` detects a full-screen app, game or presentation, and the snow
  pauses.
- **"Snow behind windows."** This uses the desktop `WorkerW` layer, the trick wallpaper apps use. It is not
  official API, so a Windows update could break it. It ships last, behind a setting.
- **Sound.** XAudio2.
- **Start at login.** The `Run` registry key, or a Store `StartupTask`.

## Steps

Each step ends with something to screen-record, as on the Mac.

1. **CozyKit in C#** (done 19 Dec 2026).
   - All 40 files and their tests are translated.
   - 233 tests pass and 2 Metal-only checks are skipped, on Linux and on the Windows runner
     (`.github/workflows/windows.yml`).
   - Seeded randomness matches Swift bit for bit.
2. **Snow on every monitor** (built 19 Dec 2026; waiting for testing on the owner's PC).
   - Overlay windows, the HLSL snow shader, the pointer push, and a full-screen pause.
   - A tray menu with snow on or off, the amount, rain, and "Show in screen recordings".
   - CI builds `SkyDrift.exe`, renders test frames, and runs it on a desktop.
3. **Settling.**
   - Snow piles on window tops and the taskbar, and slides off when windows move or close.
4. **Toys and characters.**
   - Tree, ornaments, snowmen and the wardrobe, snowballs, the fox, Santa, the yeti, the raccoon and the plough.
5. **Panel, Settings, licence, updates.**
   - A beta goes out to the site's Windows waitlist.

## Distribution

- **Microsoft Store (recommended).**
  - An individual developer account is free.
  - The Store signs the app, so there is no "unknown publisher" warning, and it handles updates.
  - Apps other than games may use their own payments, so Dodo licences still work.
- **Direct download.**
  - Needs a code-signing certificate, about $300 to $500 a year.
  - Without one, SmartScreen warns every new user.

## Owner decisions still open

- A Windows machine to test on from step 2. A real PC is best. Windows 11 in VMware Fusion (free) or
  Parallels on a Mac covers most testing, if it supports Direct3D 11.
- Store account, or a signed direct download.
- Licence wording: "2 Macs" and "6 Macs" become "2 computers" and "6 computers, Mac or Windows", with one key
  for both.

## Testing step 2 on a PC

Download the `SkyDrift-Windows-<commit>` artifact from the latest "Windows" run in GitHub Actions and unzip
`SkyDrift.exe`. It isn't signed yet, so SmartScreen will warn: choose More info, then Run anyway.

- [ ] Snow falls over the whole desktop on every monitor, over all windows, and the taskbar is still usable.
- [ ] Clicks, typing and scrolling go through the snow to the windows below; the snow never takes focus.
- [ ] A quick flick of the pointer parts the flakes around it.
- [ ] The tray icon (open the ^ overflow if it's hidden) opens a menu with Snow, Light, Steady, Heavy,
      Blizzard, Rain, the full-screen pause, "Show in screen recordings" and Quit. Each one works and is
      remembered after quitting and reopening.
- [ ] A full-screen game or video pauses the snow, which fades back in when you leave full screen.
- [ ] Changing display scale, or plugging a monitor in or out, keeps the snow on every screen at the right size.
- [ ] With Snow off, Task Manager shows SkyDrift at about 0% CPU and GPU.
- [ ] If anything goes wrong, send `%LOCALAPPDATA%\SkyDrift\log.txt`.
