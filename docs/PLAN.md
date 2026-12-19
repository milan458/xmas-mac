# Cozy desktop app: build plan for Claude Code

Handoff written 13 Dec 2026. The product name is **SkyDrift** (decided 13 Dec 2026; site skydriftmac.app, bundle id `app.skydriftmac.skydrift`). The Swift targets keep their internal names (CozyKit, CozyApp, CozySaver).

## 1. What we are building

A Mac menu bar app that puts realistic snow and other weather on a normal desktop: snow falls over everything, settles on window tops and the Dock, and reacts when windows move. It ships with a small set of toys (tree, lights, campfire, snowballs, plough, gift, frost, bury-and-dig-out). Reference product: CozyMac (cozymac.app), $9.99 one-time.

**Decisions already made by the owner**

- Look: realistic. Nothing should look drawn. Photo-quality objects and wallpapers, plain white snow.
- Controls: macOS-native. Glass menu bar panel, system font, system-style switches and sliders.
- Platform: macOS 14+, Swift and SwiftUI, sold by direct download (not the Mac App Store). Windows was skipped at first; the owner started a Windows port on 19 Dec 2026 (docs/WINDOWS.md).
- Price: about $9.99 one-time.
- Marketing: short screen-recorded clips for Instagram Reels and TikTok, so every feature must look good in a 5 to 15 second loop.

**Still open (ask the owner, do not guess)**

- Product name, app icon, bundle id.
- Licence terms: how many Macs per key, refund window, whether there is a free trial.
- Intel support or Apple silicon only.
- Whether the plough, Santa-style flyover and snowman stay realistic or go stylised (CozyMac's are cartoon; see section 3).

## 2. Where things stand

Done so far, all design-side. No app code exists.

- Mock-ups on a design canvas: https://claude.ai/artifact/LqEYNYjyd1L35SWQ1KaXpT (second row, "Mock 1" to "Mock 8", are the realistic direction; the first row is older explorations, ignore it).
- Two research reports (in this handoff folder if copied, otherwise ask the owner): `Mac snow app competitor deep dive.md` and `Cozy desktop app visual directions.md`.
- Four test assets generated with an image model: a forest wallpaper, a Christmas tree, campfire logs, a gift box. The three objects have clean transparent backgrounds.

**Owner's verdict on the current state:** acceptable as a direction, not good enough yet. Specifically:

- Photos, icons and snow all need to be more refined and more realistic.
- The fire looks wrong: drawn flame shapes on photo-real logs. Replace with a real 3 to 4 second video of fire, looped.
- The light bulbs should also be a loop, not static dots.

## 3. What CozyMac actually does (observed)

Watched frame by frame from the nine demo clips on cozymac.app on 13 Dec 2026. Stills only, so motion details are inferred.

| Element | What it looks like |
|---|---|
| Falling snow | Fine, small, plain white flakes, lots of them. No visible depth blur. |
| Snow on windows | A thin, crisp, bright white strip along the top edge, a few pixels tall, with a slightly irregular top. Not big mounds. |
| Shake | The strip breaks into small white chunks that tumble down across the window face. The top is bare about a second later. |
| Snowballs and snowman | The pointer rolls shaded, realistic snowballs along a window's snow and stacks them. |
| Tree | A large, ornate, realistic Christmas tree in a pot, standing on a window's top edge. |
| Lights | Small glowing bulbs strung along the inside of a window's title bar. Some bulbs are dim at any moment (twinkle). |
| Fire | A campfire, not a fireplace: logs with realistic flames, sitting on the desktop. |
| Small plough | A small red illustrated plough drives along the bottom edge of the screen, left to right, pushing a small pile. |
| Bury and dig out (about 12 s) | Snow rises from the bottom as one flat white sheet with a wavy top until the whole screen is white (about 3 s of full whiteout). A larger plough then clears horizontal bands, out of order and back and forth: middle band first (right to left), then a top band (left to right), leaving white strips that go last. Cleared edges are wavy with a faint blue shadow. |
| Frozen screen | A pale blue-white frost sheet over everything, fern crystals at the edges. Dragging the pointer scrapes thick clear strokes. It then thaws. |
| Santa | An illustrated sleigh crosses the sky and drops a small gift that lands on a window's top edge and stays. |
| Wallpapers | The main demo uses a photo-like snowy forest at night. Other clips use painted scenes. |
| Folder icons | Not seen. The page shows no image of them. |

Their style is mixed: snow, snowballs, tree and fire look realistic; plough, Santa and one snowman are cartoon. A fully realistic set is where this product can visibly differ.

## 4. Table stakes and gaps (from the research)

Every paid rival has: click-through overlay from a menu bar app, snow piling on windows and the Dock that leaves when a window moves, a plough, a snowman, an intensity control, throttling on battery, pausing under full-screen apps, one-time price of $8 to $10.

Worth building in from the start, because users or rivals point at them:

- No Screen Recording permission. Read window positions only.
- Courtesy behaviours: pause under full-screen apps, fade while the camera or mic is in use, per-app exclusions, per-display on/off.
- A "show in screen recordings" switch that defaults to on, since buyers film it.
- Low Power Mode and Reduce Motion handling.
- Snow already on the user's windows within seconds of first launch, with no setup screen.

Dock snow without the Accessibility permission (four of five rivals ask for it): the Dock's height comes from `NSScreen.frame` versus `visibleFrame`, exactly. Its width cannot be measured: on current macOS the Dock's window in the window list covers the whole screen (Apple Developer Forums thread 747148). So the width is estimated from the Dock's own settings and the open apps (`DockLayout`, `DockSettings`), centred on its screen. The estimate's spacing constants still need checking against a screenshot of a real Dock (docs/TESTING.md, section 3).

Research limits: nothing was installed or run; rival pages were read as text; user feedback was thin (about 25 comments).

## 5. Asset pipeline (the main work for "more refined")

Principle: every object is a finished picture or clip made outside the app; the app only places, scales, layers and loops it. Snow stays procedural.

### 5.1 Still objects

- Format: PNG with alpha, generated at about 2048 px on the long side, exported at @1x/@2x for the sizes used.
- One shared prompt prefix so all objects match. Starting point (worked for the test set):
  > photorealistic product render, soft light from the upper left, isolated on a fully transparent background, centred, no ground, no shadow, no text
- Fix one light direction (upper left) and keep it for every object. Reject any render that disagrees.
- The app adds the contact shadow at runtime (a soft dark ellipse under each object). Do not bake shadows in.
- Model that worked: `bytedance-seedream-5.5` through the owner's ElevenLabs connection (transparent backgrounds came out clean first try). Cost seen: 82 credits per object image at one variation.

Objects needed: Christmas tree (done, v1), gift box (done, v1), campfire logs (done, v1), snowball in 3 sizes or one scalable, snowman parts or a finished snowman, plough (decide realistic or stylised first), string-light bulb (unlit and lit, per colour, if not using the loop below), sleigh if kept, frost texture with fern crystals (large, tileable or 5K).

### 5.2 Fire: a looping video with transparency

Replace the drawn flames with a real clip.

1. Generate or source a 3 to 4 second clip of a small campfire flame on a pure black background, locked camera, no logs if possible (the logs stay a separate still underneath).
2. Make it loop seamlessly: crossfade the last 0.5 s into the first 0.5 s, or pick a model/setting with matching first and last frames.
3. Get transparency one of two ways, and test both:
   - **Additive blend:** keep the black background and composite the video with a screen/additive blend (`CALayer.compositingFilter = "screenBlendMode"` or draw it as an additive texture in SpriteKit/Metal). Fire is emissive, so this usually looks right and needs no alpha channel.
   - **HEVC with alpha:** convert to a `.mov` using HEVC with alpha and play it in an `AVPlayerLayer` with `AVPlayerLooper`.
4. Add a warm glow at runtime: a blurred orange radial under and around the fire, with its opacity driven by a slow random flicker so the surroundings pulse with the flame.
5. Optional: a few ember particles rising, done in code.

Budget check before generating: price the clip first and tell the owner the credit cost. Video costs more than stills.

### 5.3 Bulbs

The owner asked for a loop here too. Two ways; prototype both and show the owner:

- **Video loop** of a short string of glowing bulbs on black, additive blend, tiled along the title bar. Most realistic glow, but it repeats visibly, cannot follow window width cleanly and costs decode time per window.
- **Sprite plus code twinkle (recommended to try first):** one photoreal unlit bulb sprite, one lit sprite and one soft glow sprite per colour. The app strings them along the title bar at any width and fades each bulb on its own random timer. Sharper at small sizes, cheap, and each window twinkles differently.

The same choice applies to the lights on the tree: keep the tree still, and put a twinkle layer (glow sprites at the bulb positions) on top.

### 5.4 Wallpapers

- Ten photo-real scenes at 5K (5120 x 2880), dark enough for desktop icons to read. Generate at the model's top resolution, then upscale.
- Keep the lower third mid-tone, not bright white, or settled snow at the bottom of the screen disappears against it (seen in the test wallpaper).
- Cost seen: 409 credits for one 2K image on `bytedance-seedream-5-pro`. Wallpapers are where the credits go; price the set before running it.

### 5.5 Snow (procedural, in code)

- Falling: plain white soft discs in at least three depth layers (size, speed, opacity). Add wind drift. Keep flakes small and numerous; that is what the reference footage shows.
- Settled: per-window accumulation as a height field along the top edge, rendered as a thin bright strip with an irregular top and a 1 to 2 px shadow beneath. Grows slowly, capped at a few points tall.
- Break-off: when a window moves fast or is shaken, convert the strip into chunk particles that fall with gravity and land on whatever is below.
- Icons: the menu bar icon is a single-colour template image. In-panel icons should be SF Symbols where one exists.

## 6. App architecture

- **Shell:** `MenuBarExtra` with `.menuBarExtraStyle(.window)`, about 320 pt wide, system materials. Sections: weather scene picker, intensity, switches (pile on windows, behind windows, open at login), toys, settings, quit.
- **Overlay:** one borderless transparent `NSWindow` per screen, `ignoresMouseEvents = true`, `collectionBehavior` `[.canJoinAllSpaces, .stationary, .ignoresCycle]`. Level above normal windows, or just above the desktop when "behind windows" is on.
- **Renderer:** SpriteKit or Metal. Do not draw particles with SwiftUI Canvas; a rival's developer reported it drew too much power.
- **Window tracking:** `CGWindowListCopyWindowInfo` for on-screen window bounds and z-order, polled about 10 times a second, no Screen Recording permission. Derive per-window velocity for shake and drag detection.
- **Toys:** each toy is a node anchored to a window's top edge, the Dock, or the desktop floor, and follows its anchor when the window moves.
- **Video layers:** `AVPlayerLooper` for the fire (and bulbs if the video route wins), paused whenever the overlay is hidden.
- **Courtesy and power:** pause under full-screen apps; fade on camera/mic use; honour Low Power Mode (lower density, 30 fps) and Reduce Motion (slow drift, no shake physics, no whiteout).
- **Distribution:** Developer ID signed and notarised DMG, licence key by email, Sparkle for updates.

## 7. Build order

Each step ends with something that can be screen-recorded.

1. **Overlay and falling snow.** Transparent click-through window on every screen, three-layer snow, menu bar icon with on/off and intensity. Check CPU and energy in Activity Monitor on battery; record the numbers.
2. **Snow on windows.** Track windows, grow the thin strip on top edges, drop it when a window closes. Then the Dock and the bottom edge of the screen.
3. **Shake and drag.** Chunks break off and fall. This is one of the most-filmed moments in rival clips; polish it.
4. **Asset loader and first toys.** Tree and gift as stills anchored to a window, with runtime contact shadows and a twinkle layer on the tree.
5. **Fire.** Logs still plus looping flame clip plus flicker glow. Compare additive blend against HEVC-with-alpha and keep the better one.
6. **Bulbs.** Prototype both approaches from 5.3 on a real title bar. Show the owner before choosing.
7. **Snowballs and snowman.** Roll with the pointer, stack.
8. **Plough.** Small pass along the bottom edge first.
9. **Bury and dig out.** Follow the sequence in section 3. Add a click-anywhere or Esc cancel; the whiteout hides the user's whole screen for several seconds.
10. **Frost.** Texture sheet, soft-edged scrape that erases it, thaw.
11. **Panel and settings.** Glass panel, courtesy switches, per-display and per-app controls, open at login.
12. **Other weather.** Rain first (streaks, drops on window edges, puddles), following a real forecast. MET Norway's API needs no key.
13. **First run, licensing, signing.** Snow visible within seconds of launch; no permission prompt before the first snowfall.
14. **Winter toys** (owner, 14 Dec 2026: "add all of them" after the CozyMac feature review). `PlaySystem` in
    CozyApp, logic and tests in `CozyKit/Play.swift`, pictures from the sixth batch (docs/assets.md):
    - Control + flick throws a snowball; it bursts on window tops, the drift, snowmen and the fox.
    - The fox comes for a snowman's scarf, gloats, runs off with it; a hit makes it drop it. Back in two minutes.
    - Shift + moving over snow: snowblower on the window top or ground under the pointer.
    - Drive: the plough follows the pointer along the surface under it, any window top or the ground.
    - Gingerbread man along the drift; touch him three times to catch him (count kept).
    - Snowball fight: two snowmen (on the ground, the Dock or a window top) take turns throwing; either may go
      first, and the third hit breaks a snowman into snow on whatever it stood on.
    - Snowman dress-up: scarf colour or none, hat, holding a broom, cocoa or a robin (Settings > Toys).
    - Icicles along the menu bar and the front windows' tops while the Mac is idle (`CGEventSource` idle time, no
      permission); snow settles 2.5 times faster meanwhile; they drip and melt once someone is back.
    - Light show: the window lights run chases, pulses, waves and fills on a 116 bpm beat. Not driven by the music:
      listening to audio would need a permission we do not ask for.
    - Ice rink: the bottom of a Spotify or Music window freezes over with four skaters the pointer pushes. The app is
      found from the window's process id (`NSRunningApplication`), not from window titles.
    - Santa on a rope (seventh batch): he climbs down from the menu bar onto the front window's top (or the drift),
      waves, lets go of a present that lands like the sleigh's, and climbs back up. Panel > Call Santa, and every
      7 to 15 minutes while the Santa decoration is on.
    - Keyboard shortcuts from any app, Control-Option-Command plus S (Santa), F (fox), D (drive), P (plough),
      L (lights), B (snowman), G (gingerbread), T (fight), M (music), X (snow). `RegisterEventHotKey` hears only
      those combinations, so no Accessibility or Input Monitoring permission.
    - Christmas music: four public-domain carols on a music box made in code (`Jingles`, `MusicBox`), shuffled,
      paused with the snow in calls and full-screen video.
    - Settings > Scenes: the twelve scenes as wallpaper with one click, and the screen saver installed, updated,
      started and removed from there. macOS keeps choosing the active screen saver to System Settings, which
      the tab opens. Scenes upscaled to 5440x3072 (docs/assets.md).
    - Not done yet: intensity above Blizzard and weather presets; the campfire on the Dock.

## 8. How to judge "refined enough"

Record the same 10 second clip after each step: a dark wallpaper, two windows, drag one. Compare side by side with CozyMac's main demo. The owner signs off on look before moving past steps 2, 5 and 6.

Known weak points in the current mocks, so they are not carried over:

- Flames drawn from shapes (fixed by 5.2).
- Tree lights baked into the image with no twinkle (fixed by the twinkle layer).
- Lighting direction differs slightly between the gift and the tree (fixed by a stricter shared prompt).
- Scraped frost strokes have jagged edges, and the frost hides too much of the desktop.
- The plough is a drawn yellow truck.

## 9. Things only the owner can do

- Approve credit spend for image and video generation, and choose which connected tool to use.
- Pick the name and icon.
- Decide licence terms and whether to support Intel Macs.
- Install the main rivals and record them on one Mac. The research recommends this before claiming realism as the edge, since no one has compared them directly.
