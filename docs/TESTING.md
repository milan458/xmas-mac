# Test list

Work through this on a real Mac with the latest CI build (the SkyDrift artifact of the newest run on
the branch). Tick each line, and for anything wrong note what you did, what you expected and what
happened. A screen recording is the most useful report. Use **Copy Diagnostics** in the menu panel
and paste the result with any report about piles, the Dock or displays.

To see the first launch again, quit the app and run:

```bash
defaults delete app.skydriftmac.skydrift
```

## 1. First launch

- [ ] The app opens with no permission prompt of any kind.
- [ ] Snow starts falling on its own within a few seconds; nothing blocks clicks or typing.
- [ ] After about 25 s the plough drives once along the bottom of the main screen.
- [ ] The menu bar icon opens the panel; every button and toggle responds.

## 2. Falling snow (step 1)

- [ ] Flakes look fine and soft, three depths, gentle sway, occasional gusts. Not too many, not too few.
- [ ] Flakes fall over windows and the desktop on every display.
- [ ] Switch Spaces (Ctrl-arrow): snow is on every Space.
- [ ] Mission Control and App Exposé: snow does not get in the way.
- [ ] A full-screen app (green button): note whether snow shows. Tell me which you prefer.
- [ ] Light and dark mode: flakes are visible on both.
- [ ] Slider to Blizzard: every several seconds a gust drives the snow hard sideways for a few
      seconds, then it eases off. Heavy has milder gusts; Light and Steady have none.
- [ ] "Behind windows" mode (if in the panel): snow only on the desktop.

## 3. Settled snow (step 2)

- [ ] Leave it for 5 minutes. Window tops gain an uneven strip; it is not patchy or blocky.
- [ ] A window partly covered by another: snow only on the uncovered part of its top edge.
- [ ] The Dock gets snow along its top, the right width, in the right place. The width is an estimate from the
      Dock's settings, so check it with a few Dock sizes, with apps that are not kept in the Dock opening and
      quitting (the snow stretches to follow within two seconds), and with recent apps on and off. A Dock on the
      left or right, or hidden, gets none. If the snow overhangs the Dock's ends or stops well short, send a
      screenshot of the bottom of the screen and paste Copy Diagnostics.
- [ ] Minimise a window (yellow button): within a moment the Dock's snow widens by one tile, half at each end,
      and covers a little more of the drift. Bring it back from the Dock: it narrows again.
      Try two or three. None of these should widen it: switching desktops or going in and out of a full-screen
      app, hiding an app (Cmd-H), closing a window, switching tabs in Finder or Terminal. Copy Diagnostics shows
      "minimised windows counted" and a log of windows leaving the screen and why each did or did not count.
      Windows already minimised when SkyDrift first starts get a careful first count that may be short (not a
      full-screen app's windows, nothing with more than one desktop); brought back and minimised again they
      count. With "Minimise windows into application icon" on, none count.
- [ ] The bottom of each screen fills with a drift that keeps growing to about 80 pt.
- [ ] The drift runs right up to the Dock's sides, as if it carries on behind the Dock: no bare strip either
      side of the Dock. Minimise a window or quit an app so the Dock grows or shrinks: the drift beside it
      does not move or change depth; the Dock just covers more or less of it.

## 4. Shake and drag (step 3)

- [ ] Drag a snowy window slowly: the snow rides along and stays on.
- [ ] Shake it: the snow falls off in clumps that drop almost straight down onto the window below or the ground drift.
- [ ] Switch Spaces, open Mission Control, Cmd-Tab between full-size windows: the snow on window tops stays put
      (nothing is thrown off unless you are dragging a window).
- [ ] Resize a snowy window: the pile follows the new width without jumping.

## 5. Tree, gift, campfire (steps 4 and 5)

Turn each on from the Decorations row.

- [ ] Tree and gift stand on the front window (or the ground if there is no room); they look natural,
      the right size, with a soft shadow.
- [ ] Drag that window: they move with it, with no lag or wobble.
- [ ] Bring another window over them: they fade out, and come back when uncovered.
- [ ] The tree's bulbs twinkle, each on its own timing, not all at once.
- [ ] Campfire: the flame loops with no visible jump; glow flickers; embers rise; snow around it melts.
- [ ] Look sign-off: is this the look you want? (Owner sign-off after step 5.)

## 6. Window lights (step 6)

- [ ] Lights: a sagging wire with coloured bulbs along window tops; bulbs twinkle and glow.
- [ ] They hide where another window covers the edge, and follow a dragged window.
- [ ] Look sign-off (after step 6). The bulbs are drawn in code for now.

## 7. Snowballs and snowman (step 7)

- [ ] Snowball button: a ball appears; push it with the pointer and it rolls, grows as it picks up
      snow, falls off a window edge and lands.
- [ ] Stack three: they make a snowman with a face, arms and a carrot (see 12g for stacking by hand).
- [ ] Snowman button builds one; Clear removes them.
- [ ] Hold Option and sweep the pointer through the ground drift: a snowball starts there.
- [ ] A finished snowman wears a teal knitted hat and a red scarf.
- [ ] A ball (or a snowman) on a window rides along when the window is dragged slowly, with no lag or jitter.
- [ ] Shake that window hard: the balls fly off the way it moved and land below; a snowman lands in one piece.

## 8. Plough, bury, frost (steps 8 to 10)

- [ ] Plough: drives along the bottom, clears the drift, pushes a mound that grows.
- [ ] Bury: snow rises to a whiteout, then a plough digs you out and the piles are gone.
- [ ] During Bury, a click or Esc stops it at once, and focus goes back to the app you were in.
- [ ] Pressing Bury or Frost closes the menu panel first. A click in the first second of Bury does
      not stop it; a click after that does.
- [ ] Frost: fern frost fades in, thicker at the edges; drag to scrape it; double-click to thaw it at once;
      otherwise it thaws by itself after about 40 s.
- [ ] Plough: the red snowcat picture, beacon flashing on the cab roof.
- [ ] Santa tile: a few seconds after turning it on, the sleigh flies across the top of the main screen and
      drops a present that lands on a window (or the drift), rides along with that window and fades after
      about 2.5 minutes. Then a flight every 3 to 6 minutes.
- [ ] Frost and Bury: your keyboard still goes to your own app once the effect ends.

## 9. Settings (step 11), Cmd-, from the panel

- [ ] Open at login: turn it on, log out and in, the app starts.
- [ ] Fade during calls: start a FaceTime or Zoom call (or open Photo Booth): snow fades out and the
      panel says why. It returns when the call ends. Note whether a plugged-in headset alone triggers it.
- [ ] Apps: add an app; while it is in front the snow fades.
- [ ] Displays: turn one display off; snow stops there only.
- [ ] Folders: pick a style, Choose Folders…, pick a folder: Finder shows the Christmas icon. Restore puts
      the standard icon back.
- [ ] Screen recordings: record with Cmd-Shift-5. With the setting off, snow is not in the recording.

## 10. Weather (step 12)

- [ ] Rain: streaks instead of flakes, and the piles slowly melt.
- [ ] Live: only now does macOS ask for location. Allow it; the panel shows the current weather and
      the scene matches it. Deny it: the panel says so and snow carries on.
- [ ] Live with a city typed in (press Return): no location prompt; the panel says "Now in <city>".
- [ ] Live shows weather, not "Forecast unavailable (403)". The panel names the source: Open-Meteo
      until MET Norway gets a real contact in its User-Agent.
      If it shows an error, note the exact text (a number such as 403 matters).
- [ ] Decoration tiles are filled blue while on. Plough, Bury and Frost stay blue while running;
      pressing Bury or Frost again ends it.

## 11. System behaviour

- [ ] Lock the screen (Ctrl-Cmd-Q) and unlock: snow resumes, piles are still there.
- [ ] Sleep and wake, unplug and plug in an external display: no crash, overlays come back on every display.
- [ ] Low Power Mode or on battery: still smooth (30 fps).
- [ ] Reduce Motion (Accessibility, Display): snow falls slower and calmer.
- [ ] Activity Monitor, Energy tab, after 10 minutes: note CPU % and Energy Impact with snow only, and
      with tree, campfire and lights on. Target: low single-digit CPU.
- [ ] Leave it running overnight: no growth in memory (Activity Monitor, Memory).

## 12. New in this round

Folders (Settings > Folders):
- [ ] "Dress Desktop, Documents and Downloads": folders directly inside get the chosen icon; a code project
      (has `.git`), an app and hidden folders keep theirs. macOS may ask once per place.
- [ ] "Dress new Desktop folders" on: make a new folder on the Desktop; it gets the icon within a second.
      Rename it; it stays in the dressed list under the new name.
- [ ] "Put icons back after the holidays": set the date to today; within an hour (or on relaunch) every
      dressed folder is back to normal and the date moves to next year.

Notch and stockings (panel > Stockings):
- [ ] A rim of snow under the notch (or the middle of the menu bar) with three stockings swinging gently.
- [ ] Lock and unlock, or sleep and wake: a puff of snow falls from the notch. Settings > Holidays >
      "Notch snow puff" shows it now.

Advent and holidays:
- [ ] The panel says "N sleeps until Christmas · Today: <item>". Today's picture sits on the right of the front
      window's top (or in the drift) and rides with the window.
- [ ] Settings > Holidays > "New Year fireworks": bursts of coloured sparks for about 25 seconds.
- [ ] "Christmas Day Santa": Santa flies within seconds, and again every minute or two for ten minutes.

Seasons (panel picker > Seasons):
- [ ] The season row under it: Auto follows the calendar (winter in December). Spring: petals and blossoms
      flutter down; Summer: fireflies; Autumn: leaves. Petals and leaves rest on the bottom edge, then fade.
- [ ] Switching from winter to another season melts the snow lying on windows and the ground.
- [ ] Out of winter the slider is titled Petals, Fireflies or Leaves (A few to Lots): at the left end only a
      handful fall, at the right end the screen is full; moving it changes the amount within a few seconds.
- [ ] Each season shows two pictures that change by the day: one on the left of the front window's top
      (spring: bluebird, nest or ladybird; summer: lemonade, ice cream or sun hat; autumn: acorns, mushrooms or
      squirrel) and one in the bottom left (tulips, bunny, daisies / sunflower, watermelon, beach ball /
      pumpkin, hedgehog, leaf pile). Summer also has three butterflies flapping across the screen.
- [ ] "Season pictures" off (under the season picker): those two pictures go; butterflies (summer) and the
      falling petals, leaves or fireflies stay.
- [ ] Panel > Wallpaper: the menu lists the 12 scenes by season, with small pictures. Picking one sets it on every
      display (current Space). "Your own wallpaper" puts back what you had. The panel has rounder corners.

Pointer, plough and sound:
- [ ] With "Snow behind windows" on, "Pile on windows" shows off and greyed, with a note saying why.
- [ ] Flick the pointer through the falling snow: the flakes part around it. Slow moves do nothing.
- [ ] Rest the pointer on the bottom drift for a few seconds: a dip melts under it.
- [ ] Settings > General > "Plough the bottom: Every 15 minutes": with a drift built up, the snowcat comes by
      itself; pressing Plough resets the timer.
- [ ] Panel > Sound on: soft wind; louder with gusts at Blizzard; hiss in Rain; crackle with the campfire;
      bells while Santa flies. Volume in Settings > General. Sound off: silence, and no microphone prompt ever.

Screen saver (packaged app only):
- [ ] Settings > Holidays > "Install Screen Saver…": macOS offers to install it (if an older copy is installed,
      remove it first in System Settings > Screen Saver, right-click > Delete). Pick it: a painted scene for the
      season by the calendar (in December one of six winter nights) slowly pushing in, with snow falling over it
      and a drift building at the bottom. Every four minutes the next scene fades in. Preview works too.
- [ ] System Settings > Screen Saver > SkyDrift > Options…: "Scenes" offers this season's scenes, All seasons, or
      any one of the 12; "Next scene" every 1, 4, 10 or 30 minutes or Never. OK updates the preview at once. With
      All seasons, what falls changes with the scene (snow and drift, petals, fireflies, leaves).
- [ ] Out of winter (change the Mac's date to test): spring scenes with petals falling, summer with fireflies,
      autumn with leaves; no drift.
- [ ] After the screen saver ends, the Mac does not stay busy (Activity Monitor: legacyScreenSaver near 0% CPU).
- [ ] If it shows black or an error: Console app, search "SkyDrift saver" and send me what it says.

## 12b. Winter toys (step 14)

Settings > Toys has the switches and a "How to play" list. All of these work with snow on.
- [ ] Control + a quick flick of the pointer throws a snowball along the flick; it bursts on a window top, the
      drift or a snowman. A slow move with Control does nothing. Control-click still right-clicks.
- [ ] Panel > Snowman, then wait 20 to 45 seconds: a fox sneaks in from the far side, sits by the snowman looking
      pleased, takes the scarf and runs. The snowman has no scarf for two minutes. Throw a snowball at the fox
      while it runs: it tumbles and the scarf is back on the snowman. With Scarf set to None, no fox comes.
- [ ] Settings > Toys > Snowman: each scarf colour, hat off and on, holding a broom, cocoa and a robin, on a new
      and an existing snowman. Things sit at the end of the right stick arm.
- [ ] Hold Shift and move the pointer along a snowy window top, then the drift: the snowblower appears under the
      pointer, faces the way you move, clears the snow and throws it. Typing with Shift does not show it.
- [ ] Panel > Drive: the plough appears under the pointer and follows it along the window top or ground below
      it, smaller on windows, clearing as it goes. Drive again parks it; after 40 s without moving it goes.
- [ ] Panel > Ginger: a gingerbread man runs in from the left along the drift; he turns away from the pointer.
      Touch him three times: crumbs each time, then a burst of gold. Untouched, he runs off after 80 s.
- [ ] Panel > Fight: two snowmen appear (or one more if there is one) and take turns throwing at each other;
      balls burst on the other snowman. Try it a few times: either one may throw first. A few throws go wide.
      The third hit breaks a snowman into a heap of snow on whatever it stood on, and the other one celebrates.
      The button stays lit while it runs.
- [ ] Fight with one snowman on the bottom and one built on a window top (after 1.5.5): they still throw at
      each other, across the screen and up or down.
- [ ] Settings > Toys > Grow icicles now: full icicles for 30 s, then they drip and melt. Then leave the Mac alone
      (display sleep off) for a few minutes: icicles grow under the menu bar (not under
      the notch) and along the top of up to three front windows; snow piles up faster. Move the mouse: they drip
      and melt away in about a minute.
- [ ] Panel > Lights, then Show: the bulbs chase, pulse, wave, alternate and fill in turn on a steady beat.
- [ ] Panel > Rink with Spotify or Music open: the bottom of its window freezes over in a couple of seconds and
      four skaters glide; a quick pointer move along them pushes them. Clicks still reach the player. Another
      window over that part hides the rink; Rink off thaws it.
- [ ] Panel > Call Santa: a rope drops from the menu bar onto the front window's top (or the drift if no window
      has room above it); Santa climbs down, waves, lets go of a present that falls and lands, climbs back up and
      the rope goes. The rope does not jump between poses. With Santa on in Decorations he comes by himself
      every 7 to 15 minutes.
- [ ] Panel > Fox with no snowman: one is built and the fox comes within a few seconds.
- [ ] Panel > Music: a carol on a music box within a second; the next one follows after a short pause. Volume
      follows Settings > General > Volume. Join a call or play a full-screen video: it stops, and comes back after.
      Unplug headphones while it plays: it carries on from the speakers.
- [ ] Shortcuts, from another app (Safari, Finder): ⌃⌥⌘S Santa, ⌃⌥⌘F fox, ⌃⌥⌘D drive (again to park),
      ⌃⌥⌘P plough, ⌃⌥⌘L lights, ⌃⌥⌘B snowman, ⌃⌥⌘G gingerbread, ⌃⌥⌘T fight, ⌃⌥⌘M music, ⌃⌥⌘X snow off and on.
      No permission prompt. Settings > Toys > Keyboard shortcuts off: none of them do anything.
- [ ] Activity Monitor with all of these running: CPU stays close to what it is with snow alone.

## 12c. Scenes tab (wallpaper and screen saver)

- [ ] Settings > Scenes: twelve scene pictures by season. Click one: it is on the desktop of every display and has
      a blue outline. "Your own wallpaper" puts your picture back.
- [ ] On a Retina display the desktop scene is sharp (5440 px wide), not soft.
- [ ] Screen saver, not installed: Install Screen Saver puts it in ~/Library/Screen Savers with no prompt and opens
      System Settings > Screen Saver, where SkyDrift is in the list. Pick it, then Start Now in SkyDrift shows it.
- [ ] Install an older build's saver, then launch this build: the status says Installed (it was updated at launch),
      and the saver shows the sharp scenes. Remove moves it to the Bin.

## 12d. Icicles over full-screen apps, and updates

- [ ] Put Chrome (or any app) in full screen: the icicles hang from the very top edge of the screen, not a
      menu bar's height below it. Leave full screen: they are back under the menu bar.
- [ ] Chrome in full screen with snow on: no line of snow where the Dock would be, and the drift runs the
      whole width of the bottom. Leave full screen: the Dock's snow comes back and the Dock covers the drift again.
- [ ] Notarised build: Settings > General > Updates shows the version and Check for Updates…; the arrow in the
      panel's footer does the same. With no newer release it says you are up to date.
- [ ] Install release N, publish N+1 (Run workflow again with a higher version), then Check for Updates: Sparkle
      shows the notes from WhatsNew.json, installs, and SkyDrift reopens as N+1.

## 12e. Licences (test mode)

Get a test key: open https://dodo.pe/skydrift-2-macs, pay with card 4242 4242 4242 4242 (any future date,
any CVC); the key is shown on the page after paying.

- [ ] First launch with no licence: a "Welcome to SkyDrift" window asks for the key, with Buy · $9.99 and
      Family Pack · $19.99 (links end `metadata_ref=app`); no snow, and the panel shows the same. A key copied to
      the clipboard is filled in for you.
- [ ] A Mac that started a trial under 1.2.0, updated to 1.2.1: the trial runs out its three days (panel line
      "Free trial: … left"), then snow stops and the window says "Your 3 days are up" (Buy links end
      `metadata_ref=app-trial`). No Mac starts a new trial.
- [ ] A made-up key says it wasn't found. A FileCaddy key says it's for a different app (and FileCaddy keeps
      its seat).
- [ ] The test key activates: the window closes and snow starts at once. Settings > Licence shows Personal · 2 Macs,
      the key's last four characters, this Mac's name, and "Test mode".
- [ ] Activate the same key on a second Mac: works. On a third: "already in use on all the Macs it covers".
- [ ] Settings > Licence > Deactivate…: after the trial, snow stops, the window asks for a key, and the key now
      activates on the third Mac. Within the trial, the trial carries on.
- [ ] A key activated mid-trial: the trial line goes, Settings > Licence shows the plan, and the snow keeps
      running after the trial's end date.
- [ ] Refund the test payment in Dodo, then quit and relaunch after a week's check is due (or delete the
      `licence` default's lastValidated): SkyDrift asks for a key again and keeps your settings.

## 12f. Autumn leaf blower

- [ ] Weather > Seasons, season Autumn: the panel's Plough button reads Leaf Blower with a wind icon.
- [ ] Let leaves settle, then click it (or ⌃⌥⌘P): a gardener walks in from the left, a rush of air at the nozzle,
      and the leaves ahead lift, tumble and fly off the right edge. Leaves behind stay put.
- [ ] Back in winter, the same button sends the snowcat plough.

## 12g. Playing with the snow and building snowmen by hand

With Settings > Play with the pointer on (it is by default):
- [ ] Let snow settle on a window top, then move the pointer up or down through it: the snow under the pointer
      breaks off and falls, landing on a window below or on the drift at the bottom. It fills back in as it snows.
- [ ] Slide the pointer along a window top through its snow: a whole stretch falls. The same on the Dock's snow.
- [ ] Holding the mouse button (dragging a window, selecting), Option or Shift: the snow stays put.
- [ ] A quick sweep sideways through the drift at the bottom kicks snow up ahead of the pointer; a slow one
      does not. Play with the pointer off: none of this happens.

Snowballs (panel > Snowball, or Option + sweep through the drift):
- [ ] Move the pointer onto a ball, slowly or quickly: it glows and stays where it is (after 1.5.5 only a
      press moves a ball or a snowman).
- [ ] Press on it and drag: it follows the pointer. The app in front stays active (its window keeps its title
      bar colour, the menu bar does not change), and clicks away from balls go through as before.
- [ ] Drag it down into the drift and along it: it rolls and grows, and leaves a track in the snow.
- [ ] Carry it over a bigger ball: that ball glows warm. Let go: it sits on top. Let go a little above it: it
      drops straight onto it.
- [ ] A ball much bigger than the one under it does not stay on top; it falls beside it.
- [ ] Put a third ball on two: a snowman pops in (face, buttons, arms, carrot, hat, scarf) with a sparkle. Its
      size and the size of its face and clothes follow the balls: try one from small balls and one from big ones.
- [ ] Nothing goes on a snowman's head. Drag a snowman by its bottom ball: it comes along whole and lands whole.
      By its head: just the head comes off.
- [ ] Flick a carried ball and let go while moving: it is thrown, and lands where it falls.
- [ ] Clear while carrying: the ball goes and clicks go through again.
- [ ] Shake a window with a ball or a snowman on it (after 1.5.5): they fly off and burst where they land,
      leaving their snow there. A ball you throw or drop from your hand does not burst.

Leaves and petals (Weather > Seasons, season Autumn, then Spring):
- [ ] About half the leaves falling onto a window top stay on it; the rest fall on to the bottom. Most of those
      falling onto the Dock stay on its top edge, and none lie over the Dock's icons at the bottom (when the Dock
      has snow in winter, see section 3).
- [ ] Drag a window slowly: its leaves ride along. Fling it: they fly off. Put another window over its top:
      those leaves vanish, and come back when you move it away. Close or minimise it: they fall.
- [ ] Move the pointer through the leaves on a window top or the Dock: the ones it touches fall, and do not land
      on that edge again on the way down. Moving along the title bar, just under the top edge, leaves them be.
- [ ] A quick sweep along the bottom kicks fallen leaves up and along; a slow one does not.
- [ ] The leaf blower also takes leaves off the Dock's top. Spring petals and blossoms do all of the above too.
- [ ] Behind-windows mode, or Pile on windows off: leaves only settle on the Dock and the bottom.

## 12h. The main window and the Dock icon (1.2)

- [ ] First launch (or the first launch after updating to 1.2): a Dock icon, and the SkyDrift window opens on
      Home with "Snow is on. It settles on this window too." Snow settles on the window's top edge.
- [ ] Close the window: SkyDrift keeps running and the snow keeps falling. Click the Dock icon: the window
      comes back. Quit and relaunch (or log out and in with Open at login on): no window opens.
- [ ] Panel > Open SkyDrift and Window > SkyDrift (Command-0) open the window. Each sidebar page works: Home
      (the panel's controls at full width), Toys, Scenes, Seasons and holidays, Displays, Apps, Folders,
      General, Licence. Settings (Command-comma) still opens the tabbed Settings window.
- [ ] Bury or frost from Home in the window: the effect runs and the window stays open.
- [ ] App menu: About, Check for Updates…, Settings…, Quit. Help > SkyDrift Help opens the support page;
      Help > Gift SkyDrift to a Friend… opens skydriftmac.app/gift.
- [ ] Settings > General > Show SkyDrift in the Dock off: the Dock icon and app menu go at once, the menu bar
      icon stays, and the window still opens from the panel. Relaunch: still no Dock icon. Back on: icon back.
- [ ] Dock snow with SkyDrift's icon in the Dock: the snow still covers the whole Dock, at the bottom, left and
      right, and with the icon kept in the Dock (Options > Keep in Dock). Minimise SkyDrift's window: the Dock
      grows by one tile and the snow follows; bring it back: it shrinks. Close the window (not minimise): the
      Dock snow does not change.
- [ ] Drag SkyDrift's window: its snow rides along like any other window's.
- [ ] Sparkle (Check for Updates…), Open at login and the Control-Option-Command shortcuts work the same with the
      Dock icon on and off.

## 12i. Cost readout (1.2)

- [ ] Settings > General shows "What SkyDrift costs right now" with CPU, MB, fps and flakes. It changes every
      couple of seconds, and its CPU is close to Activity Monitor's % CPU for SkyDrift (within a point or so).
- [ ] Blizzard: more flakes and more CPU than Light. Snow off: 0 fps and 0 flakes after a few seconds.
- [ ] On battery the fps reads 30. Copy Diagnostics includes the "Cost" line.

## 12j. Step-away snow, focus timer, front window clear (1.3)

- [ ] Panel (and Home) > "Snow only when I step away" on: the snow clears and the panel says it is waiting.
      Leave the Mac alone for the minutes set in Settings > General (try 1 minute): snow starts. Touch the
      mouse: it clears within a couple of seconds.
- [ ] "Focus timer": the screen stays clear and the panel counts down from 25:00. At 0 a flurry starts and
      counts 5:00; then it clears again. "Stop focus" ends it and the snow returns to normal.
      Control-Option-Command-O does the same.
- [ ] Settings > General > "Keep the front window clear": no snow settles on the window you're typing in;
      click another window and the first one starts gathering snow again.

## 12k. Shortcuts, links, Focus filter and your own keys (1.3)

- [ ] Shortcuts app > New shortcut > search "SkyDrift": Turn Snow On or Off, Set SkyDrift's Weather,
      Set Snowfall, Play with SkyDrift, Start or Stop the Focus Timer. Each runs without bringing
      SkyDrift forward. (If none appear, the CI log's Bundle step has an App Intents warning.)
- [ ] Spotlight or Siri: "Call Santa in SkyDrift".
- [ ] Terminal: `open skydrift://snow/off`, `open skydrift://weather/rain`, `open skydrift://intensity/blizzard`,
      `open skydrift://santa`, `open skydrift://bury` then `open skydrift://dig-out`, `open skydrift://focus/start`,
      `open skydrift://open/toys`. A made-up one (`skydrift://dragon`) does nothing.
- [ ] System Settings > Focus > Do Not Disturb > Focus Filters > Add > SkyDrift > Rest the snow on. Turn the
      Focus on: the snow rests and the panel says "Resting for your Focus". Turn it off: snow is back.
- [ ] Settings > Toys > Keyboard shortcuts: give Santa X. Control-Option-Command-X calls Santa, and
      "Snow on or off" shows Off. The panel's help tips show the new key. "Put the keys back" restores them.
- [ ] Without a licence, every link and action opens the licence window instead.

## 12l. Fog, thunder, presets, Whiteout, campfire on the Dock (1.3)

- [ ] Panel > Fog: soft white banks fade in over a few seconds along the bottom and drift slowly
      sideways. Off: they fade out. With Reduce Motion they stay still. Activity Monitor's CPU barely changes.
- [ ] Panel > Thunder: every 15 to 40 seconds a short flash (never a strobe); with sound on, a rumble
      a second or three later. With Reduce Motion on there is no lightning.
- [ ] Panel > Presets > each one: weather, snowfall, fog, thunder, sound and the desktop scene change together.
      Summer storm shows lightning; Golden autumn switches to autumn leaves.
- [ ] Slider all the way right reads "Whiteout" with clearly more snow than Blizzard; CPU stays reasonable
      (note it in docs/performance.md).
- [ ] Live weather in fog or a thunderstorm (or wait for one): the panel's summary says "Fog" or "... and thunder"
      and the fog or lightning appears.
- [ ] Campfire on with the Dock at the bottom: the fire sits at the Dock's right end and follows it as
      apps open and close. Settings > Toys > "Campfire on the Dock" off: back on the ground. Dock on the
      side or hidden: on the ground.
- [ ] `open skydrift://preset/summer-storm` and Shortcuts > "Set a SkyDrift Weather Preset".

## 12m. Drift until Christmas and the surprise dot (1.3)

- [ ] In December, with snow on: a small "❄︎ N days to Christmas" tag sits near the left of the main
      screen, at the height the drift may reach today. The drift stops growing at about that height
      (it's lower early in the month and full depth on the 25th). Settings > Holidays > "Drift until
      Christmas" off: the tag goes and the drift grows to its usual depth. From 26 December: no tag.
- [ ] 1 to 24 December: the menu bar icon has a small dot. Open the panel: the dot goes and stays
      gone until tomorrow. Advent surprise off: no dot.

## 12n. Fixes in 1.3.1

- [ ] Send the fox (⌃⌥⌘F) with a snowman on the far side: it trots in and reaches it within about 6 seconds.
- [ ] Mac without a notch: the stockings hang from the top edge of the screen (macOS 26) or right under the
      menu bar (macOS 15 and earlier), with no gap. Notched Mac: unchanged, under the notch.
- [ ] Build a snowman, then plough (⌃⌥⌘P): when the blade reaches it the bottom ball bursts into snow and
      the head and middle topple forward, then burst too as the blade reaches them. Santa's presents lying
      in the drift are swept away. A snowman or present on a window top stays.
- [ ] Weather Rain (or Seasons outside winter) with Santa on: he doesn't come by himself; Call Santa still works.

## 12p. The fox companion (1.4)

- [ ] First launch of 1.4: within a second the fox fades in, sitting near the right of the bottom of the
      main screen. Settings > Toys and the Toys page both have "Fox companion", on.
- [ ] Leave him: every few seconds he walks a little, sits, stands, looks about; now and then he leaps
      onto a window top that has room, or down from one. His paws do not slide while he walks.
- [ ] Drag the window he is on slowly: he rides along. Fling it: he is thrown off and lands below.
- [ ] Close (⌘W) or minimise the window he is on: he drops and lands on the window below or the ground.
- [ ] Click a window to bring it to the front while he is on it: within about two seconds he hops off it.
- [ ] A window moved over the spot he stands on: he drops.
- [ ] Type steadily for two minutes or so: he settles down and goes to sleep (not on the front window).
      Stop typing for 20 seconds: he wakes. Only typing counts as working: moving the mouse about keeps
      him playful (since 1.4.2).
- [ ] Move the pointer slowly near him: his head follows it. Keep it behind him: he turns round.
      Flick it fast just in front of him: he crouches and pounces at it.
- [ ] Click him: he laughs. Click him asleep: he wakes and sits.
- [ ] Clicks right next to him still reach the window under the pointer (only he takes clicks).
- [ ] Snow on the ground: he stands on top of the drift, not inside it.
- [ ] Send the fox (the scarf run): the companion fades out while the scarf fox visits and comes back after.
- [ ] Behind windows mode: he stays on the ground and the Dock.
- [ ] Turn "Fox companion" off: he goes at once. On again: he fades in, sitting on the ground.
- [ ] Two displays: he can be on either; nothing doubles where the screens meet.
- [ ] Activity Monitor: SkyDrift's CPU with the fox walking is within a point or so of the fox turned off.

## 12q. The fox: held, petted, and the seasons (after 1.4)

- [ ] Press on him and drag: he hangs by the scruff, nose up, legs hanging straight down, and swings
      as you move. Let go with a flick: he flies that way, falls, lands and shakes himself.
- [ ] Throw him hard towards a screen edge: he bounces back off it and lands on the ground.
- [ ] Press and let go without moving: he laughs (asleep: he wakes). Clicks next to him still reach
      the window under the pointer.
- [ ] Stroke the pointer back and forth over him: he stops, closes his eyes and wags. Stop: he goes on.
- [ ] Leave the Mac for two minutes, then come back: he greets you (stretch, trots to the pointer, wags).
- [ ] When he wakes: a yawn and a stretch, sometimes a shake.
- [ ] Campfire on: when he gets sleepy he walks to it, turns round twice and lies down facing it.
- [ ] Thunder on: at a strike he jumps and looks round. Rain stopping: he shakes off water drops.
- [ ] Winter with a drift: paw prints appear where he walks. Now and then he stands still, listening,
      then dives into the snow head first, stays under a little mound, pops out with a burst of snow.
      While it snows he sometimes snaps at flakes.
- [ ] Autumn: he chases falling leaves and leaps at them; he dives into fallen leaves and they scatter;
      he picks a leaf up (it is gone from the ground), carries it up to a window top and drops it there.
- [ ] Spring: the same with petals.
- [ ] Summer: he chases butterflies and leaps at them; in the evening he sits watching fireflies.
- [ ] Activity Monitor: no more CPU than in 1.4 with him walking.

## 12r. The fox: snow play and the Fox page (after 1.4.2)

- [ ] The main window has a Fox page under Toys: his picture, a switch, and a line saying what he is
      doing that changes as he does things (within a second).
- [ ] Throw him a snowball: a small ball drops a few lengths from him. He crouches with his tail
      going, pounces behind it, lifts a front paw and bats it; it rolls off and slows. He runs after
      it and bats it again, sometimes traps it under a paw, sometimes hops it. Near the end of the
      window top or screen he goes round it and bats it back. After half a minute or so he leaves it.
- [ ] Roll a snowball yourself onto his edge: he sometimes comes to play with it on his own. He leaves
      snowmen and the ball you are carrying alone.
- [ ] Snowball on his back (after 1.5.4): give him a small snowball to play with and watch for a few
      minutes. Now and then he flops onto his back next to it, pulls it onto his tummy, hugs it with his
      front paws and kicks it with his back legs (it bobs), laughing and rocking, then kicks it off
      and gets up after it. Pick the ball up while he holds it: he lets go and gets up. The ball never
      hangs in the air on its own.
- [ ] Roll in the snow (button, or by himself on a drift; after 1.5.3): he crouches low, flops onto his
      side, goes over and lies belly up, hind legs up and paddling, head upside down laughing on the
      snow, rocking, for about two seconds; then back onto his side, up, and a shake. Each change of
      drawing is hidden in a quick squash: no visible cut, no flat flip. The snow where he rolled is
      pressed down. Check it in two or three coats (frost, plum, nine tails).
- [ ] Set down on a window (after 1.5.2): pick him up and let go over the top of the front window. He
      stays up there, sitting and walking about, instead of hopping down after a second or two.
- [ ] The snowman's scarf (after 1.5.2): build a snowman with a scarf and press the fox shortcut. He
      (not a second fox) goes over, down from a window first if he is on one, sneaks up low, sits grinning,
      hops and takes the scarf, and trots off with it in his mouth; the snowman has no scarf. Throw a
      snowball at him (Control + flick): he drops it and it is back on the snowman. Left alone, he gives
      it back after a minute or two. Turn him off: the old scarf fox comes instead.
- [ ] Turning round (after 1.5.1): when he changes direction he turns through the front in about half a
      second, head first and tail last; half-way he faces you (the front drawing); he never goes
      paper-thin. Before a nap he turns twice, then
      crouches and curls up.
- [ ] Winter with a deep drift and room: now and then he sniffs, then pushes a little ball along with
      his nose and it grows as it goes; he stops when it is a good size and wags at it.
- [ ] Nap: he circles and curls up; the button turns into Wake, which wakes him.
- [ ] Find him: he comes back to the bottom of the main screen.
- [ ] How lively: Calm, he sits and naps more; Playful, he is busy most of the time.
- [ ] Turn him off on the page: he goes, and the line says Off.
- [ ] His coat (after 1.5.0): pick each of the nine. He changes colour at once, standing, walking,
      sitting and asleep, with that many tails (Ember 1 ... Frost 9). Walking, the tails sway, not as one
      block. Sitting, they fan up behind his back; asleep, over it. The page's big picture follows.

## 12s. The tree on a shaken window (after 1.5.5)

Settings > Toys > Tree, on a window with room above it:
- [ ] Drag the window about and stop it sharply: the tree rocks the other way and settles upright. It never
      falls from an ordinary drag.
- [ ] Hold the window and shake it from side to side (changed after 1.5.7, see 12w): the tree is thrown off the
      way the window last moved, tipping over as it goes, and falls past the window to what is below.
- [ ] A window moving on its own (Spaces sliding, Mission Control) does not knock it over.

## 12t. The new tree, ornaments, the yeti and the raccoon (after 1.5.5)

Toys page > The tree:
- [ ] Turn the tree on: the new cartoon tree, undecorated, swaying very slightly. On a window it rides along.
- [ ] Decorate the tree: every ornament hangs on it and the star stands on the tip. They swing when the tree is
      knocked and lean with it when it topples.
- [ ] Drag an ornament off the tree and drop it on the desktop, a window top or the Dock: it stays there, hanging.
      Drop it back on the tree's branches and it hangs there again; the star snaps to the tip when dropped near it.
- [ ] Put them away: every ornament goes. Quit and reopen: the ornaments are where you left them.
- [ ] Passing the pointer over an ornament does nothing; only a click picks it up. Clicks elsewhere go to the
      windows underneath.
- [ ] Yeti, with two snowmen out: he walks in (or pops up on the tree's window), throws at the nearer snowman,
      misses over its head, then hits it and it breaks into snow. The same for the next. Then he chops the tree:
      chips fly, the tree rocks, and on the third swing it falls the way he faces, leaving the stump; its
      ornaments drop to the ground. He gathers them up and runs off with them (12u). About eight seconds
      later the tree fades back in standing.
- [ ] Yeti with no snowmen: he goes straight for the tree. Press Yeti again while he is there: he goes at once.
- [ ] Tree thief: the raccoon tiptoes in, tugs at the tree (it rocks) and makes off with it over his shoulder.
      Two snowmen pop up, one ahead and one behind, and take turns throwing at him. After two hits he drops it
      (it fades back in its place) and runs off the screen. Your own Control-flick snowballs count as hits too.
- [ ] On a window, the raccoon carries the tree to the window's end and drops down with it.

## 12u. The decorations toolbar, the tree's size, snowball sizes, the yeti's loot (after 1.5.6)

- [ ] Menu bar panel > Ornaments (or Toys page > Decorations toolbar): a small floating window with fourteen
      ornaments, the tree switch and a size slider. It stays above other windows when you click elsewhere,
      and opens where you left it. The Ornaments tile is lit while it is open.
- [ ] Press on an ornament in it and drag: a new one comes out under the pointer and swings as you move.
      Let go over the tree's branches: it hangs there. Let go anywhere else (desktop, a window top, the Dock):
      it stays there. The star let go near the tip stands on top.
- [ ] Drag the same ornament out again and again: each time a new one. Drag one back onto the toolbar and let
      go: it is put away. Works with another app in front (the first click on the toolbar counts).
- [ ] Move the size slider: the tree grows or shrinks at once, with its ornaments. Very big on a short
      window, it moves to a window with room or to the ground.
- [ ] Snowball fight: each snowman's snowballs are about a third of its head; a small snowman throws small ones.
- [ ] Yeti: his snowballs are as big as the one in his paw. After the tree comes down he looks pleased for a
      moment, walks to each ornament that fell (and the gift, and any of Santa's presents nearby), stoops for
      each, and they pile up on his back. Then he runs off the nearer side of the screen with them. They are
      gone; the gift comes back with the tree.
- [ ] Yeti with an undecorated tree and no gift: he vanishes in a puff as before.
- [ ] The toolbar's Yeti and Raccoon buttons start them (they read "Send away" while they are here). Their speed
      sliders change how fast they walk and run, at once, also mid-visit. The raccoon starts quicker than in 1.5.6.
- [ ] The yeti laughs after each snowman breaks, laughs again when the tree is down, stoops for each thing and
      stuffs it in his sack, glances back smugly, then runs off with the sack bouncing.
- [ ] The raccoon looks pleased at the tree, tugs, then hauls it with both fists raised: the tree's trunk sits in
      his fists, leaning back over his shoulder, on every step. He jumps when the snowmen pop up, flinches under
      the tree when hit, and sprints off when he drops it.

## 12v. The plough and the Dock (after 1.5.7)

With the Dock at the bottom and snow lying on it and on the drift beside it, press Plough:
- [ ] Left of the Dock it ploughs the drift at the bottom of the screen; at the Dock it climbs onto the Dock's top
      edge (never drives through the icons) and clears the snow on the Dock; past it, it drops back down.
- [ ] Its mound grows only with snow you could see. With no snow anywhere it pushes only a small lump.
- [ ] Dock hidden (auto-hide, or a full-screen app): it stays on the bottom of the screen.
- [ ] Autumn: the gardener with the leaf blower walks along the top of the Dock in the same way.

## 12w. Moving the tree, and shaking it off a window (after 1.5.7)

Settings > Toys > Tree, on a window with room above it:
- [ ] Shake the window: the tree flies off the way the window went, tipping over, falls past the front of the
      window and lands on the drift (or on a window top or the Dock below). It topples onto its side there, lies
      a moment and gets up again, and stays there. It does not go back to the window.
- [ ] Close or minimise the window the tree stands on: it drops, upright, onto whatever is below and stays.
- [ ] Hover over the tree: a press on it (not on an ornament) picks it up. It follows the pointer, leaning back
      as you move, with its ornaments on it. The ornaments can still be taken off one at a time.
- [ ] Let go over a window's top: it drops onto that window, upright, and from then on rides along with it.
      Over the Dock: it stands on the Dock. Elsewhere: it drops to the drift, a little taller there.
- [ ] Fling it hard: it tumbles, lands on its side, then gets up where it landed. It never leaves the screens.
- [ ] The gift moves with it, fading in beside it in its new place.
- [ ] Quit and reopen with the tree on the ground or the Dock: it is where you left it. Left on a window, it
      starts on the front window as before.
- [ ] A window in front of the tree's window keeps its clicks where it covers the tree.
- [ ] The yeti and the raccoon still find the tree wherever it stands. If the raccoon grabs it while you hold
      it, he has it.

## 12x. Dressing the snowmen (after 1.5.8)

Open the decorations toolbar (Ornaments in the menu bar) and pick its Snowmen page:
- [ ] 21 pieces: six hats, sunglasses, spectacles, five scarves, a bow tie, holly, and six things to hold.
- [ ] Build a snowman (the page's button). It wears what Settings > Toys picks, as before.
- [ ] Drag a Santa hat onto him (anywhere on his head, or just above it): it replaces his bobble hat. The same for
      glasses (on his eyes), a bow tie (it replaces the scarf), holly (on his middle) and the lantern, candy cane or
      shovel (in his right stick hand).
- [ ] Hover over something he wears: a press takes it off and it follows the pointer. Drop it on another snowman
      and he wears it; drop it anywhere else and it is put away.
- [ ] A snowman you dressed keeps his outfit when Settings > Toys changes; the others follow Settings.
      "As in Settings" puts everyone back; "Take all off" leaves them bare.
- [ ] Two snowmen can wear different things at once. A snowman broken in a fight loses his outfit.
- [ ] The fox only goes for snowmen with a scarf on, and the scarf comes back when he drops it.
- [ ] The Tree page is as before, with the ornaments, the tree's size and the visitors.

## 12y. The menu in three tabs (after 1.5.8)

Click the snowflake in the menu bar:
- [ ] Snow switch at the top (and the Christmas countdown), then Weather, Decorate and Play tabs. The panel is
      much shorter than before; it opens on the tab you used last.
- [ ] Weather: Snow / Rain / Live / Seasons, the snowfall slider, fog, thunder, presets, pile on windows, snow
      behind windows, the wallpaper and the focus timer. "Show in screen recordings" is in Settings > General.
- [ ] Decorate: Tree, Gift, Lights, Show, Campfire, Stockings, Surprise, Rink, Sleigh, Ornaments (opens the
      toolbar), Sound, Music. Each lights up while it is on.
- [ ] Play: Snowman, Snowball, Fight, Fox, Santa, Yeti, Raccoon, Ginger, Plough (Leaves in autumn), Drive, Bury,
      Frost, and Clear snowballs under them. Each lights up while it runs.
- [ ] Footer: Settings…, Open SkyDrift, the ⋯ menu (Gift SkyDrift, Check for Updates, Copy Diagnostics) and Quit.
- [ ] Snow off: the tiles dim and do nothing. The Home page in the main window shows the same tabs.

## 13. Release (step 13), only once you have a Developer ID

```bash
SIGN_IDENTITY="Developer ID Application: …" NOTARY_PROFILE=… scripts/release.sh
```

- [ ] The DMG opens on another Mac with no Gatekeeper warning.

## 12o. Closing windows, rain splashes and the campfire (1.4)

- [ ] Let snow settle on a window, then close it (⌘W): the snow drops off where the top edge was and
      lands on the window below or the drift. It does not just vanish.
- [ ] Quit an app with snow on its window (⌘Q): the same.
- [ ] Minimise a snowy window, then bring it back: its snow is still on it (nothing falls when it minimises).
- [ ] Switch to another desktop and back: the snow on its windows stays where it was.
- [ ] Autumn or spring: leaves or petals on a window top fall when the window closes.
- [ ] Weather Rain: small splashes jump up all along visible window tops, the Dock and the bottom of the
      screen; water drips off both ends of each window top. Heavier rain splashes more.
- [ ] A window half hidden behind another splashes only on the part in view.
- [ ] Rain stops (Weather Snow or None): the splashes die away within a second.
- [ ] Build a snowman near the campfire: over a couple of minutes the head melts away, then the middle
      drops onto the bottom ball and melts, then the bottom. A snowman far from the fire stays as it is.
- [ ] Carry a ball over the fire: it does not melt while you hold it.

## 12z. Snowmen spread out (after 1.5.9)

- [ ] Play > Snowman three or four times: each new snowman stands well away from the others, not on the same
      spot. The first one on a clear screen still goes about a third of the way across.
