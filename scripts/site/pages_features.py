"""Feature pages. Each answers one question in its first two sentences, opens with a clip slot, and ends
with a plain FAQ. Facts are checked against Sources/ (see the notes beside each page)."""

FEATURES = [
    {
        "slug": "features",
        "section": "Features",
        "kicker": "Features",
        "crumb": "Features",
        "title": "SkyDrift features · Snow, rain, live weather and seasons for Mac",
        "description": "Everything SkyDrift does on your Mac: snow that settles on windows and the Dock, rain, live weather, the seasons, toys, a screen saver, and no permissions.",
        "h1": "Everything SkyDrift does",
        "intro": "SkyDrift is a menu bar app that puts weather on your Mac desktop: snow that settles on your windows and Dock, rain, the real weather where you are, and the seasons the rest of the year. It needs no Screen Recording or Accessibility permission and gets out of the way during calls.",
        "card": "A tour of every feature, with a page for each.",
        "sky": "winter_village",
        "clip": "start",
        "priority": "0.9",
        "body": [
            "<h2>Weather on your desktop</h2>",
            """<ul class="tiles">
<li><a href="/snow-on-mac-windows-and-dock/"><b>Snow that settles</b><span>On window tops, the Dock and the bottom of the screen. Drag a window and it rides along; shake it and it falls off.</span></a></li>
<li><a href="/live-weather-desktop/"><b>Live weather</b><span>Snow when it snows where you are, rain when it rains, nothing falling when it's clear.</span></a></li>
<li><a href="/rain-on-mac-screen/"><b>Rain</b><span>Fine rain streaks across the desktop, and it melts any snow lying about.</span></a></li>
<li><a href="/seasons/"><b>Seasons</b><span>Blossom in spring, butterflies in summer, leaves in autumn, snow in winter.</span></a></li>
</ul>""",
            "<h2>Things to play with</h2>",
            """<ul class="tiles">
<li><a href="/cozy-desktop-toys/"><b>Desktop toys</b><span>A tree to decorate, a campfire that melts the drift, window lights, a snowman, Santa's sleigh and more.</span></a></li>
<li><a href="/desktop-fox-for-mac/"><b>A fox on your desktop</b><span>He lives on your windows all year, naps while you type, plays in the snow and comes in nine coats.</span></a></li>
<li><a href="/screen-saver-and-wallpapers/"><b>Screen saver and wallpapers</b><span>12 painted season scenes at 5440 × 3072 that pan and crossfade.</span></a></li>
</ul>""",
            "<h2>Polite by design</h2>",
            """<ul class="tiles">
<li><a href="/no-permissions/"><b>No permissions</b><span>No Screen Recording, no Accessibility, no account. Location only if you pick Live.</span></a></li>
<li><a href="/pauses-during-calls/"><b>Fades during calls</b><span>The snow fades while your camera or microphone is in use and comes back after.</span></a></li>
<li><a href="/focus-timer-and-shortcuts/"><b>Focus timer and Shortcuts</b><span>A clear screen for 25 minutes, snow only when you step away, a Focus filter, Shortcuts and Siri.</span></a></li>
<li><a href="/multiple-displays-and-notch/"><b>Every display, and the notch</b><span>Snow on each screen, a switch per display, a hide list per app, and snow along the notch.</span></a></li>
<li><a href="/family-pack/"><b>Family Pack</b><span>Up to 6 Macs for $19.99, once.</span></a></li>
</ul>""",
            "<h2>What SkyDrift doesn't do</h2>",
            "<p>It's a Mac app only, and it isn't on the Mac App Store; you download it from this site.</p>",
        ],
        "faq": [
            ("What is SkyDrift?", "A Mac menu bar app that puts realistic snow, rain, live weather and the seasons on your desktop. Snow settles on window tops and the Dock. It costs $9.99 once for 2 Macs."),
            ("Which Macs does SkyDrift run on?", "Any Mac with macOS 14 Sonoma or later."),
            ("Is SkyDrift a subscription?", "No. You pay once: $9.99 for 2 Macs or $19.99 for up to 6, with all future updates included."),
        ],
        "related": ["snow-on-mac-windows-and-dock", "how-to-make-it-snow-on-mac", "best-snow-apps-for-mac-2026"],
    },
    {
        # Settling, riding along and shaking off: Sources/CozyApp/Settled, CozyKit/SnowPile.swift, ChunkSystem.swift.
        "slug": "snow-on-mac-windows-and-dock",
        "section": "Features",
        "kicker": "Feature",
        "crumb": "Snow on windows and the Dock",
        "title": "Snow that settles on your Mac windows and Dock · SkyDrift",
        "description": "SkyDrift makes snow pile up on your Mac's window tops, the Dock and the bottom of the screen. Drag a window and it rides along; shake it and it falls.",
        "h1": "Snow that settles on your Mac's windows and Dock",
        "intro": "SkyDrift makes it snow on your Mac desktop, and the snow lands: it piles up along the top of every window, on the Dock and in a drift along the bottom of the screen. Drag a window slowly and the snow rides along; shake it and the pile breaks into clumps that fall onto whatever is below.",
        "card": "Snow piles on window tops, the Dock and the screen bottom, and falls off when you shake a window.",
        "sky": "winter_square",
        "clip": "settle",
        "priority": "0.9",
        "body": [
            "<h2>Where the snow settles</h2>",
            "<ul><li><strong>The top of each window.</strong> Every window edge that's open to the sky collects a strip of snow with an uneven top, like a real ledge.</li><li><strong>The Dock.</strong> Snow builds along the Dock's top edge.</li><li><strong>The bottom of the screen.</strong> A drift a few points deep grows along the floor of each display.</li><li><strong>Never on a covered edge.</strong> If another window sits on top, that part of the edge stays clear, so the snow always matches what you see.</li></ul>",
            "<h2>What happens when you move things</h2>",
            "<p>SkyDrift watches where your windows are. Drag one slowly and its snow comes with it. Flick or shake it and the pile breaks into clumps that tumble down and land on the next ledge or the drift below.</p>",
            "<p>Your pointer can play too: sweep it through falling snow and the flakes swirl away from it, or rest it in the drift and it melts a little dip. Roll through a drift to grow a snowball. Three stacked snowballs stand up as a snowman (see <a href=\"/cozy-desktop-toys/\">desktop toys</a>).</p>",
            "<h2>How it works without permissions</h2>",
            "<p>To know where the window tops are, SkyDrift reads the list of window positions that macOS gives any app without a prompt. It never captures what's on your screen, so it never needs Screen Recording or Accessibility access. More on that on the <a href=\"/no-permissions/\">no permissions</a> page.</p>",
            "<p>The snow is drawn on a see-through layer that ignores your clicks, so everything underneath works as normal. You can lower the amount, push the snow behind your windows, turn off piling on windows, hide it for chosen apps, or switch it off from the SkyDrift icon in the menu bar.</p>",
            "<h2>Turn it on</h2>",
            "<ol class=\"steps\"><li><h3>Open SkyDrift</h3><p>It lives in the menu bar as the SkyDrift icon, not in the Dock.</p></li><li><h3>Pick Snow</h3><p>Click the SkyDrift icon and choose Snow as the weather.</p></li><li><h3>Set the amount</h3><p>Use the slider to go from a light fall to a blizzard. Give it a minute and the ledges fill up.</p></li></ol>",
        ],
        "faq": [
            ("Can I make it snow on my Mac's Dock?", "Yes. With SkyDrift set to Snow, snow settles along the top of the Dock as well as on window tops and the bottom of the screen."),
            ("Does the snow block my clicks?", "No. It's drawn on a see-through layer that ignores the pointer for clicks, so apps underneath work as normal."),
            ("Does the snow stay on when I move a window?", "Drag slowly and it rides along. Shake or flick the window and it falls off in clumps."),
            ("Does SkyDrift need Screen Recording permission to find my windows?", "No. It reads window positions, which macOS allows without a prompt. It never asks to record your screen."),
        ],
        "related": ["no-permissions", "cozy-desktop-toys", "how-to-make-it-snow-on-mac"],
    },
    {
        # Sources/CozyApp/System/WeatherService.swift (MET Norway every 30 min, Open-Meteo fallback, ~1 km rounding),
        # CozyKit/Weather.swift (rain near 0.5 °C shows as snow; fog/cloud/clear = nothing falls), OverlayManager (wind -> gusts, slider scales intensity).
        "slug": "live-weather-desktop",
        "section": "Features",
        "kicker": "Feature",
        "crumb": "Live weather",
        "title": "Live weather on your Mac desktop · real rain and snow · SkyDrift",
        "description": "SkyDrift's Live mode follows the forecast where you are: snow on your Mac desktop when it snows outside, rain when it rains, nothing when it's clear.",
        "h1": "Live weather on your Mac desktop",
        "intro": "In Live mode, SkyDrift shows the weather that's actually happening where you are: snow on your desktop when it's snowing outside, rain when it's raining, and nothing falling when the sky is clear. It reads a free public forecast every 30 minutes and needs no account.",
        "card": "Your desktop follows the real forecast: snow when it snows, rain when it rains.",
        "sky": "winter_valley",
        "clip": "live",
        "priority": "0.9",
        "body": [
            "<h2>What Live mode shows</h2>",
            "<table class=\"facts\"><thead><tr><th>Outside</th><th>On your desktop</th></tr></thead><tbody><tr><td>Snow or sleet</td><td>Snow, light to heavy to match the forecast</td></tr><tr><td>Rain</td><td>Rain, which melts any settled snow</td></tr><tr><td>Rain near freezing (0.5 °C or colder)</td><td>Snow</td></tr><tr><td>Thunderstorm</td><td>Rain, with lightning now and then and thunder if sound is on</td></tr><tr><td>Fog</td><td>Banks of fog drifting along the bottom of the screen</td></tr><tr><td>Clear or cloudy</td><td>Nothing falling</td></tr><tr><td>Windy</td><td>Stronger gusts that push the flakes sideways</td></tr></tbody></table>",
            "<p>The amount slider still works in Live mode: it scales the forecast from a quarter of its strength up to double, so a light shower can be a light shower or a proper downpour on your screen.</p>",
            "<h2>Where the weather comes from</h2>",
            "<p>SkyDrift asks <strong>MET Norway</strong>, the Norwegian Meteorological Institute's free forecast service, every 30 minutes. If that doesn't answer, it asks <strong>Open-Meteo</strong> instead. Both work worldwide.</p>",
            "<h2>Your location</h2>",
            "<p>Live is the only mode that uses your location, and SkyDrift asks for it only when you pick Live. Before anything is sent, the position is rounded to about a kilometre. You can also type a city in the Live panel instead of sharing your location. There's no account, no sign-up and no analytics. If you never pick Live, SkyDrift never asks.</p>",
            "<p>Want only the snow part? The <a href=\"/snow-when-it-snows-outside/\">snow when it snows outside</a> page covers using Live mode as a real-snow alarm.</p>",
            "<h2>Turn it on</h2>",
            "<ol class=\"steps\"><li><h3>Click the SkyDrift icon</h3><p>In the menu bar.</p></li><li><h3>Pick Live</h3><p>macOS asks once whether SkyDrift may use your location. Say yes.</p></li><li><h3>Check the panel</h3><p>The menu shows the current conditions and which forecast service it read.</p></li></ol>",
        ],
        "faq": [
            ("Can my Mac desktop show the real weather outside?", "Yes, with SkyDrift's Live mode. It shows snow when it's snowing where you are, rain when it's raining, and nothing falling when it's clear."),
            ("Where does SkyDrift get its weather?", "From MET Norway's free forecast, read every 30 minutes, with Open-Meteo as a fallback."),
            ("Does Live weather need my exact location?", "No. SkyDrift rounds your location to about a kilometre before asking for the forecast, and only asks for location if you pick Live."),
            ("Does SkyDrift show fog or thunderstorms?", "Yes, since version 1.3. Banks of fog drift along the bottom of the screen, and a thunderstorm brings lightning now and then, with its thunder if sound is on. Live weather brings them when the forecast does, or pick the Summer storm preset."),
            ("Do I need a weather account or API key?", "No. The forecast services SkyDrift uses are free and need no account."),
        ],
        "related": ["snow-when-it-snows-outside", "rain-on-mac-screen", "alternatives/weatherling"],
    },
    {
        "slug": "rain-on-mac-screen",
        "section": "Features",
        "kicker": "Feature",
        "crumb": "Rain",
        "kind": "rain",
        "title": "Rain falling on your Mac screen · SkyDrift",
        "description": "Make it rain on your Mac desktop with SkyDrift: fine rain over your windows that melts any settled snow, all the time or only when it rains outside.",
        "h1": "Rain on your Mac screen",
        "intro": "Pick Rain in SkyDrift and fine rain streaks fall across your Mac desktop, over every window. It's the calm, grey-day version of SkyDrift: no piles, just rain, and any snow that had settled on your windows and Dock melts away.",
        "card": "Fine rain over your desktop that melts the settled snow.",
        "sky": "autumn_lane",
        "clip": "rain",
        "body": [
            "<h2>Two ways to get rain</h2>",
            "<ul><li><strong>Rain mode.</strong> Rain all the time, at the amount you set, from a light drizzle to a downpour.</li><li><strong>Live mode.</strong> Rain only when it's raining where you are, at the strength of the forecast (<a href=\"/live-weather-desktop/\">live weather</a>). Near freezing, Live shows snow instead.</li></ul>",
            "<h2>What the rain does</h2>",
            "<p>Rain falls faster and straighter than snow, at a slant when the wind picks up. It doesn't pile up. It splashes where it hits the tops of windows, the Dock and the bottom of the screen, and drips off the corners of windows. And it melts the snow: switch from Snow to Rain and you'll watch the drifts on your windows and Dock shrink away.</p>",
            "<h2>Good to know</h2>",
            "<ul><li>Like the snow, the rain is drawn on a see-through layer that ignores clicks.</li><li>It fades while your camera or microphone is in use (<a href=\"/pauses-during-calls/\">pauses during calls</a>).</li><li>It runs at 30 frames a second on battery and in Low Power Mode, and pauses when the screen is asleep.</li></ul>",
        ],
        "faq": [
            ("How do I make it rain on my Mac desktop?", "Install SkyDrift, click the SkyDrift icon in the menu bar and choose Rain. For rain only when it's really raining, choose Live."),
            ("Does the rain pile up on my windows?", "No. Rain doesn't settle. It melts any snow that had settled on your windows and Dock."),
            ("Is there a thunderstorm or lightning effect?", "Yes, since version 1.3: lightning now and then during a thunderstorm, with thunder if sound is on. Live weather brings it when the forecast does, or pick the Summer storm preset."),
        ],
        "related": ["live-weather-desktop", "seasons", "features"],
    },
    {
        # CLAUDE.md: "No Screen Recording permission, ever." CGWindowListCopyWindowInfo for window positions;
        # CallMonitor reads device state only; WeatherService asks location only in Live; privacy.html: no cookies, no analytics.
        "slug": "no-permissions",
        "section": "Features",
        "kicker": "Privacy",
        "crumb": "No permissions",
        "title": "A Mac snow app with no Screen Recording permission · SkyDrift",
        "description": "SkyDrift never asks for Screen Recording or Accessibility access. Location only for Live weather, rounded to about 1 km. No account, no analytics.",
        "h1": "No Screen Recording. No Accessibility. No account.",
        "intro": "SkyDrift never asks for Screen Recording or Accessibility permission, and never will. It knows where your windows are from the window positions macOS gives any app without a prompt, so snow can settle on them without SkyDrift ever seeing what's on your screen.",
        "card": "Why SkyDrift needs no Screen Recording or Accessibility access, and what that means for privacy.",
        "sky": "winter_lake",
        "clip": "perms",
        "priority": "0.9",
        "body": [
            "<h2>What SkyDrift asks for</h2>",
            "<table class=\"facts\"><thead><tr><th>Permission</th><th>Does SkyDrift ask?</th></tr></thead><tbody><tr><td>Screen Recording</td><td>Never</td></tr><tr><td>Accessibility</td><td>Never</td></tr><tr><td>Camera or microphone</td><td>Never. It only notices whether they're in use, which needs no permission.</td></tr><tr><td>Location</td><td>Only if you pick Live weather, rounded to about 1 km. You can type a city instead.</td></tr><tr><td>Account or sign-up</td><td>None. Your licence key is all it needs.</td></tr></tbody></table>",
            "<h2>How it works without them</h2>",
            "<ul><li><strong>Windows.</strong> macOS lets any app read where windows are and how big they are. That's enough to put snow on their top edges. SkyDrift doesn't read window titles for anything and never captures pixels.</li><li><strong>Calls.</strong> macOS also reports whether a camera or microphone is in use, without a prompt. SkyDrift uses that to fade out during calls. It never turns them on or listens.</li><li><strong>Location.</strong> Only in Live mode, rounded before the forecast request is sent. See <a href=\"/live-weather-desktop/\">live weather</a>.</li></ul>",
            "<h2>Why it matters</h2>",
            "<p>Screen Recording access lets an app see everything on your screen, and Accessibility access lets it read and control other apps. Some desktop effect apps ask for one or the other. For a snow app, we think that's too much to hand over, so SkyDrift was built from the start to work without either.</p>",
            "<p>There are no analytics in the app and no account. The licence key is checked with our payment provider when you activate a Mac. The full detail is on the <a href=\"/privacy\">privacy page</a>.</p>",
            "<h2>Check it yourself</h2>",
            "<p>Open System Settings › Privacy &amp; Security › Screen &amp; System Audio Recording, then Accessibility. SkyDrift isn't in either list, because it never asked.</p>",
        ],
        "faq": [
            ("Does SkyDrift need Screen Recording permission?", "No. SkyDrift never asks for Screen Recording permission. It reads window positions, which macOS allows without a prompt."),
            ("Does SkyDrift need Accessibility access?", "No. It never asks for Accessibility access."),
            ("Why does SkyDrift ask for my location?", "Only if you pick Live weather, so it can show the weather where you are. The location is rounded to about a kilometre first. Snow, Rain and Seasons never ask."),
            ("Does SkyDrift collect analytics?", "No. There are no analytics in the app and no account to create."),
        ],
        "related": ["pauses-during-calls", "snow-on-mac-windows-and-dock", "alternatives/snow-focus"],
    },
    {
        # CallMonitor.swift: camera or mic in use -> fade (setting fadeDuringCalls). ScreenOverlay.swift: sharingType .none when
        # "Show in screen recordings" is off -> out of screenshots and screen sharing. excludedApps hide list. Music stops in calls.
        "slug": "pauses-during-calls",
        "section": "Features",
        "kicker": "Feature",
        "crumb": "Pauses during calls",
        "title": "A Mac snow app that pauses during Zoom and FaceTime calls · SkyDrift",
        "description": "SkyDrift fades its snow while your camera or mic is in use, so it's out of the way on Zoom, Meet, Teams and FaceTime, and can stay out of screen sharing.",
        "h1": "It fades away during your calls",
        "intro": "SkyDrift fades its snow out on its own while your camera or microphone is in use, so it's out of the way for every Zoom, Google Meet, Teams or FaceTime call, and comes back when the call ends. A separate switch keeps the snow out of screen sharing and screenshots.",
        "card": "Fades while your camera or mic is in use, and can stay out of screen sharing.",
        "sky": "winter_lake",
        "clip": "calls",
        "priority": "0.9",
        "body": [
            "<h2>How it knows you're on a call</h2>",
            "<p>macOS reports whether any camera or microphone is in use. SkyDrift checks that state (it needs no permission to do so, and never turns them on itself) and fades the snow while either is active. That covers any app: Zoom, Meet in a browser, Teams, Slack huddles, FaceTime, Discord, or a voice memo. The menu shows \"Paused: camera in use\" or \"Paused: microphone in use\" so you know why.</p>",
            "<p>If SkyDrift's music box is playing, it stops during calls and full-screen video too.</p>",
            "<h2>Screen sharing and screenshots</h2>",
            "<p>In the SkyDrift menu, turn off <strong>Show in screen recordings</strong>. The snow stays on your own screen but is left out of screen sharing, screenshots and screen recordings. Turn it on when you want to record the snow on purpose.</p>",
            "<h2>Other ways it steps aside</h2>",
            "<ul><li><strong>Hide for chosen apps.</strong> Add apps in Settings and the snow hides whenever one of them is in front, such as Keynote or a video editor.</li><li><strong>Per display.</strong> Switch the snow off on a projector or second screen (<a href=\"/multiple-displays-and-notch/\">displays</a>).</li><li><strong>Behind windows.</strong> Put the snow behind your windows instead of over them.</li><li><strong>Asleep or hidden.</strong> It pauses when the screen is asleep or the snow is hidden, and drops to 30 frames a second on battery and in Low Power Mode.</li></ul>",
            "<p>You can turn the call fade off in Settings if you'd like snow during calls.</p>",
        ],
        "faq": [
            ("Does SkyDrift pause during Zoom calls?", "Yes. It fades its snow away while your camera or microphone is in use, which covers Zoom, Meet, Teams, FaceTime and any other call app, and brings it back after."),
            ("Will people on my call see the snow when I share my screen?", "Not if you turn off Show in screen recordings in the SkyDrift menu. The snow then stays out of screen sharing, screenshots and recordings."),
            ("Does SkyDrift need camera or microphone permission to do this?", "No. It only reads whether a camera or microphone is in use, which macOS reports without a permission prompt."),
            ("Can I keep the snow on during calls?", "Yes. Turn off the call fade in SkyDrift's Settings."),
        ],
        "related": ["no-permissions", "multiple-displays-and-notch", "alternatives/snowwall"],
    },
    {
        "slug": "focus-timer-and-shortcuts",
        "updated": "2026-12-17",
        "section": "Features",
        "kicker": "Feature",
        "crumb": "Focus timer and Shortcuts",
        "title": "Desktop snow that works around you: focus timer, step-away snow, Shortcuts and Siri · SkyDrift",
        "description": "SkyDrift's focus timer clears the screen for 25 minutes then snows for your break. Snow only when you step away, keep the front window clear, a Focus filter, Shortcuts, Siri and skydrift:// links.",
        "h1": "Snow that works around you",
        "intro": "Snow on your desktop shouldn't cost you your work. SkyDrift 1.3 can keep the screen clear while you focus and snow for your break, snow only while you're away, keep the window you're working in clear, and rest during a Focus. It also takes orders from Shortcuts, Siri, keyboard shortcuts and skydrift:// links.",
        "card": "A focus timer, snow only when you step away, a clear front window, a Focus filter, Shortcuts and Siri.",
        "sky": "winter_lake",
        "clip": "settle",
        "body": [
            "<h2>Focus timer</h2>",
            "<p>Start it from the menu bar or with Control-Option-Command-O. You get 25 minutes with a clear screen, then a five-minute flurry for your break, and round again. Stop it the same way.</p>",
            "<h2>Snow only when you step away</h2>",
            "<p>Turn it on in Settings and pick a wait of 1 to 15 minutes. When you've left the keyboard and mouse that long, the snow starts; it clears the moment you touch either again. SkyDrift reads only how long it's been since the last key or click, which macOS reports without a permission prompt.</p>",
            "<h2>Keep the front window clear</h2>",
            "<p>No snow settles on the window you're working in. Every other window, the Dock and the bottom of the screen still collect it.</p>",
            "<h2>A Focus filter</h2>",
            "<p>In System Settings › Focus, add SkyDrift's filter to Do Not Disturb or any Focus and turn on Rest the snow. The snow rests while that Focus is on and comes back after.</p>",
            "<h2>Shortcuts and Siri</h2>",
            "<ul><li><strong>Turn Snow On or Off</strong></li><li><strong>Set SkyDrift's Weather</strong>: snow, rain, Live or the seasons</li><li><strong>Set Snowfall</strong>: from light up to Whiteout</li><li><strong>Set a SkyDrift Weather Preset</strong>: Quiet night, Blizzard, Spring rain, Summer storm or Golden autumn</li><li><strong>Play with SkyDrift</strong>: call Santa, run the plough, bury and dig out, the fox, a snowman, the gingerbread man, a snowball fight, frost</li><li><strong>Start or Stop the Focus Timer</strong></li></ul>",
            "<p>They appear in the Shortcuts app on their own, so you can run them from a shortcut, an automation or by asking Siri.</p>",
            "<h2>skydrift:// links</h2>",
            "<p>For Raycast, Alfred, scripts or a shortcut's Open URL step:</p>",
            "<ul><li><code>skydrift://snow/on</code>, <code>skydrift://snow/off</code></li><li><code>skydrift://weather/rain</code> (snow, rain, live or seasons)</li><li><code>skydrift://intensity/heavy</code> (light, steady, heavy, blizzard, whiteout)</li><li><code>skydrift://preset/quiet-night</code></li><li><code>skydrift://santa</code>, <code>skydrift://toy/plough</code></li><li><code>skydrift://focus/start</code></li><li><code>skydrift://open/toys</code></li></ul>",
            "<h2>Keyboard shortcuts</h2>",
            "<p>Eleven, from any app: hold Control, Option and Command and press S for Santa, F for the fox, P to plough, D to drive the plough, B for a snowman, G for the gingerbread man, T for a snowball fight, L for the lights, M for music, X for snow and O for the focus timer. Change the letters, or turn some off, in Settings › Toys.</p>",
        ],
        "faq": [
            ("Does SkyDrift have a focus timer?", "Yes. 25 minutes with a clear screen, then a five-minute flurry for your break. Control-Option-Command-O starts and stops it."),
            ("Can the snow fall only when I'm away from my Mac?", "Yes. Turn on Snow only when I step away in Settings, pick 1 to 15 minutes, and the snow clears as soon as you touch the keyboard or mouse."),
            ("Does SkyDrift work with Shortcuts and Siri?", "Yes, since version 1.3. Its actions turn snow on or off, set the weather, snowfall or a preset, play a toy, and start the focus timer."),
            ("Can a Focus turn the snow off?", "Yes. Add SkyDrift's Focus filter to Do Not Disturb or any Focus and turn on Rest the snow."),
        ],
        "related": ["pauses-during-calls", "cozy-desktop-toys", "no-permissions"],
    },
    {
        "slug": "desktop-fox-for-mac",
        "updated": "2026-12-18",
        "section": "Features",
        "kicker": "Feature",
        "crumb": "A fox on your desktop",
        "title": "A desktop pet fox for your Mac that lives on your windows, all year · SkyDrift",
        "description": "SkyDrift's fox lives on your Mac desktop all year: he walks your windows and the Dock, naps while you type, plays in the snow, and comes in nine coats. No permissions.",
        "h1": "A fox who lives on your desktop",
        "intro": "SkyDrift comes with a little fox who lives on your Mac all year, not just at Christmas. He walks along the bottom of the screen, the Dock and the tops of your windows, rides a window you move, naps while you type and plays in the snow. Pick him up, stroke him, throw him a snowball, or choose one of nine coats.",
        "card": "A fox who lives on your windows all year: he naps while you type, plays in the snow and comes in nine coats.",
        "sky": "winter_village",
        "clip": "settle",
        "body": [
            """<ul class="toy-row fox-row">
<li><img src="/assets/img/fox/fox-walk.webp" alt="The fox walking, in his own orange Ember coat" loading="lazy"><b>Ember</b><span>His own coat</span></li>
<li><img src="/assets/img/fox/fox-sit-scarlet.webp" alt="The fox sitting, in a scarlet coat with three tails" loading="lazy"><b>Scarlet</b><span>Three tails</span></li>
<li><img src="/assets/img/fox/fox-sit-sky.webp" alt="The fox sitting, in a sky-blue coat with four tails" loading="lazy"><b>Sky</b><span>Four tails</span></li>
<li><img src="/assets/img/fox/fox-sit-frost.webp" alt="The fox sitting, in a frost-white coat with nine tails" loading="lazy"><b>Frost</b><span>Nine tails</span></li>
</ul>""",
            "<h2>Where he lives</h2>",
            "<p>On the same edges the snow settles on: the bottom of the screen, the Dock and the tops of your windows. Move a window slowly and he rides along; fling it or close it and he jumps down to whatever is below. He keeps off the window you're working in.</p>",
            "<h2>What he does</h2>",
            "<ul><li><strong>Naps while you type.</strong> Only typing counts as working, so he stays playful while you use the mouse. He wanders about when you step away and trots over to say hello when you're back.</li>"
            "<li><strong>Plays in the snow.</strong> He stalks a snowball, pounces and bats it about like a cat with a ball, noses it along until it grows, rolls over onto his back in fresh snow, and sometimes hugs the snowball and kicks it away with his back legs.</li>"
            "<li><strong>Has a mood for every season.</strong> Paw prints and dives in winter snow, naps by the campfire, chases butterflies and falling leaves, dives into leaf piles and carries a leaf up to a window. He shakes off the rain and jumps at thunder.</li>"
            "<li><strong>Steals the snowman's scarf.</strong> He sneaks up, sits grinning, snatches it and trots off with it. Hit him with a snowball and he drops it.</li></ul>",
            "<h2>Play with him</h2>",
            "<ul><li><strong>Pick him up</strong> and he dangles by the scruff; let go and he flies, then shakes himself off where he lands. Put him on a window and he stays there.</li>"
            "<li><strong>Stroke him</strong> with the pointer and he closes his eyes and wags. Wave the pointer quickly in front of him and he pounces; click him and he laughs.</li>"
            "<li><strong>His page</strong> in the SkyDrift window shows what he's up to. From there you can throw him a snowball, have him roll over, nap or wake, find him if he's lost, choose how lively he is and pick his coat.</li></ul>",
            "<h2>Nine coats</h2>",
            "<p>Ember (his own orange), gold, scarlet, sky, leaf, plum, coral, lagoon or frost. Each coat after the first adds a tail, up to nine. His tails fan out as he walks, stand up behind him when he sits and curl over him while he sleeps.</p>",
            "<h2>Good to know</h2>",
            "<p>He needs no permission: like the snow, he only knows where your windows are and where the pointer is. Turn him off in Settings › Toys, or on the Toys page. Control-Option-Command-F sends him for the snowman's scarf.</p>",
        ],
        "faq": [
            ("Is there a desktop pet for Mac?", "Yes. SkyDrift's fox lives on your desktop all year: he walks your windows and the Dock, naps while you type and plays in the snow. SkyDrift is $9.99 once for 2 Macs."),
            ("Does the fox get in the way while I work?", "No. He keeps off the window you're working in and curls up for a nap while you type."),
            ("Can I change the fox's colour?", "Yes. Pick one of nine coats on his page in the SkyDrift window; each one after the first adds a tail, up to nine."),
            ("Can I turn the fox off?", "Yes, in Settings › Toys or on the Toys page."),
        ],
        "related": ["cozy-desktop-toys", "seasons", "focus-timer-and-shortcuts"],
    },
    {
        # Assets/SaverScenes: 12 jpgs at 5440x3072. SettingsView: Wallpapers + ScreenSaverInstaller. support.html: Install Screen Saver..., Options... picks scenes.
        "slug": "screen-saver-and-wallpapers",
        "section": "Features",
        "kicker": "Feature",
        "crumb": "Screen saver and wallpapers",
        "title": "Painted season screen saver and wallpapers for Mac · SkyDrift",
        "description": "SkyDrift includes 12 painted season scenes at 5440 × 3072. Set them as your Mac wallpaper, or use the screen saver that pans and crossfades between them.",
        "h1": "A painted screen saver and 12 season wallpapers",
        "intro": "SkyDrift includes 12 painted scenes, three for each season, at 5440 × 3072 pixels: big enough for a 5K display. Set any of them as your desktop wallpaper from SkyDrift's Settings, or install the SkyDrift screen saver, which pans slowly across the scenes and crossfades between them.",
        "card": "12 painted season scenes in 5K, as wallpaper or a slow, panning screen saver.",
        "sky": "spring_cottage",
        "clip": "scenes",
        "body": [
            "<h2>The scenes</h2>",
            """<ul class="scene-grid">
<li><img src="/assets/img/scenes/winter_village-960.webp" alt="Painted snowy village at dusk" loading="lazy" width="960" height="542"><span>Winter village</span></li>
<li><img src="/assets/img/scenes/winter_square-960.webp" alt="Painted snowy town square" loading="lazy" width="960" height="542"><span>Winter square</span></li>
<li><img src="/assets/img/scenes/winter_lanterns-960.webp" alt="Painted winter street with lanterns" loading="lazy" width="960" height="542"><span>Winter lanterns</span></li>
<li><img src="/assets/img/scenes/winter_lake-960.webp" alt="Painted frozen lake" loading="lazy" width="960" height="542"><span>Winter lake</span></li>
<li><img src="/assets/img/scenes/winter_valley-960.webp" alt="Painted snowy valley" loading="lazy" width="960" height="542"><span>Winter valley</span></li>
<li><img src="/assets/img/scenes/spring_lake-960.webp" alt="Painted spring lake with blossom" loading="lazy" width="960" height="542"><span>Spring lake</span></li>
<li><img src="/assets/img/scenes/spring_cottage-960.webp" alt="Painted cottage in spring" loading="lazy" width="960" height="542"><span>Spring cottage</span></li>
<li><img src="/assets/img/scenes/summer_meadow-960.webp" alt="Painted summer meadow" loading="lazy" width="960" height="542"><span>Summer meadow</span></li>
<li><img src="/assets/img/scenes/summer_beach-960.webp" alt="Painted summer beach" loading="lazy" width="960" height="542"><span>Summer beach</span></li>
<li><img src="/assets/img/scenes/autumn_lane-960.webp" alt="Painted autumn lane" loading="lazy" width="960" height="542"><span>Autumn lane</span></li>
<li><img src="/assets/img/scenes/autumn_farm-960.webp" alt="Painted autumn farm" loading="lazy" width="960" height="542"><span>Autumn farm</span></li>
</ul>""",
            "<p>Eleven of the twelve scenes, shown small here. In the app every scene is 5440 × 3072.</p>",
            "<h2>As your wallpaper</h2>",
            "<p>Open SkyDrift's Settings and go to Scenes. Click a scene to set it as your desktop picture. The snow, rain or season effects fall over it like over any wallpaper.</p>",
            "<h2>As a screen saver</h2>",
            "<ol class=\"steps\"><li><h3>Install it</h3><p>In SkyDrift's Settings, click Install Screen Saver…</p></li><li><h3>Choose it</h3><p>In System Settings › Screen Saver, choose SkyDrift.</p></li><li><h3>Pick scenes</h3><p>Its Options… button chooses which scenes it shows. It pans slowly across each one and crossfades to the next.</p></li></ol>",
        ],
        "faq": [
            ("Does SkyDrift come with a screen saver?", "Yes. Install it from SkyDrift's Settings, then choose SkyDrift in System Settings › Screen Saver. It pans and crossfades between painted season scenes."),
            ("What resolution are the wallpapers?", "Each scene is 5440 × 3072 pixels, big enough for a 5K display."),
            ("Can I choose which scenes the screen saver shows?", "Yes, from the screen saver's Options… button in System Settings."),
        ],
        "related": ["seasons", "cozy-desktop-toys", "features"],
    },
    {
        # PRODUCT.md toys list; index.html (32 bulbs, 24 advent, 6 folder designs); Extras.swift fireworks; ToySystem campfire melts.
        "slug": "cozy-desktop-toys",
        "section": "Features",
        "kicker": "Feature",
        "crumb": "Desktop toys",
        "title": "Christmas tree, campfire and snowman on your Mac desktop · SkyDrift",
        "description": "Toys for your Mac desktop: a Christmas tree you decorate with 14 ornaments, a campfire that melts the snow, window lights, a snowman, Santa, advent surprises and a fox who lives there all year.",
        "h1": "A Christmas tree, a campfire and a snowman on your desktop",
        "intro": "SkyDrift's menu bar menu has a set of desktop toys that stand on your windows and the bottom of your screen: a Christmas tree you decorate yourself, a campfire with a real filmed flame that melts the drift around it, lights along your windows, and snowmen you build with the pointer and dress up. A yeti and a raccoon drop by, and a fox lives there all year.",
        "card": "Tree, campfire, lights, snowman, Santa, advent surprises, and a fox all year.",
        "sky": "winter_lanterns",
        "clip": "toys",
        "body": [
            """<ul class="toy-row">
<li><img src="/assets/img/toys/tree.webp" alt="Christmas tree toy" loading="lazy"><b>Tree</b><span>Hang 14 ornaments</span></li>
<li><img src="/assets/img/toys/campfire_logs.webp" alt="Campfire toy" loading="lazy"><b>Campfire</b><span>Real flame, melts the drift</span></li>
<li><img src="/assets/img/toys/sleigh.webp" alt="Santa's sleigh toy" loading="lazy"><b>Santa</b><span>Flies over, drops a gift</span></li>
<li><img src="/assets/img/toys/plough.webp" alt="Snow plough toy" loading="lazy"><b>Plough</b><span>Clears the drift</span></li>
</ul>""",
            "<h2>The toys</h2>",
            "<ul><li><strong>Christmas tree.</strong> Sways a little. Drag any of fourteen ornaments onto it from the decorations toolbar, put the star on top, and change its size with a slider. Pick it up and stand it on a window or the Dock; shake that window and it tumbles off, then gets back up.</li><li><strong>Dress the snowmen.</strong> Twenty-one things to drag onto them, from a Santa hat and earmuffs to a crown, sunglasses, a lantern and a shovel.</li><li><strong>The yeti.</strong> He doesn't like snowmen or trees: two snowballs for each snowman, three swings of his hatchet at the tree, then he runs off with the ornaments and presents in his sack.</li><li><strong>The tree thief.</strong> A raccoon tries to haul the tree away until two snowmen pelt him into dropping it.</li><li><strong>Campfire.</strong> A filmed flame on real logs, with a glow and embers. It melts a hollow in the snow around it, and a snowman left too close slowly melts away, head first.</li><li><strong>Window lights.</strong> A twinkling wire hung along the top of each window.</li><li><strong>Snowballs and a snowman.</strong> Roll the pointer through a drift to grow a snowball; stack three and a snowman stands up (clip below).</li><li><strong>Plough.</strong> Drives along the bottom of the screen and pushes the drift into a mound.</li><li><strong>Bury and dig out.</strong> Snow fills the whole screen until a big plough digs you out.</li><li><strong>Frost.</strong> Fern-like ice crystals cover the glass; scrape them off with the pointer.</li><li><strong>Santa's sleigh.</strong> Flies across and drops a gift that lands on a window.</li><li><strong>Stockings.</strong> Hung under the notch, or the middle of the menu bar on Macs without one.</li><li><strong>Advent surprises.</strong> Something small arrives each day from 1 to 24 December.</li><li><strong>New Year fireworks.</strong> Bursts of sparks to see the year in.</li><li><strong>Folder dressing.</strong> Six seasonal designs for your Desktop, Documents and Downloads folders, which go back to plain on their own.</li><li><strong>Music box.</strong> Jingle Bells, Deck the Halls, We Wish You a Merry Christmas and Silent Night. It stops during calls and full-screen video.</li></ul>",
            "<!--clip:snowman-->",
            "<h2>And a fox, all year</h2>",
            "<p>A fox lives on your desktop: he walks the windows and the Dock, naps while you type, plays in the snow and has something to do in every season. <a href=\"/desktop-fox-for-mac/\">Meet him</a>.</p>",
            "<h2>Move them anywhere</h2>",
            "<p>Pick up the tree, the snowballs, the snowmen and the ornaments and put them where you like: on a window, on the Dock or on the ground. On a window they ride along when you move it, and a shake sends them tumbling.</p>",
        ],
        "faq": [
            ("How do I put a Christmas tree on my Mac desktop?", "Install SkyDrift, click the SkyDrift icon in the menu bar and turn on the Tree. Then open Ornaments to hang decorations on it, put the star on top, or pick the tree up and stand it on a window."),
            ("Can I build a snowman on my Mac desktop?", "Yes. With snow settled, roll the pointer through a drift to grow a snowball. Stack three and a snowman stands up."),
            ("Is there a campfire or fireplace for the Mac desktop?", "Yes. SkyDrift's campfire is a filmed flame on real logs, and it melts the snow around it."),
        ],
        "related": ["snow-on-mac-windows-and-dock", "screen-saver-and-wallpapers", "how-to-make-it-snow-on-mac"],
    },
    {
        # OverlayManager: one overlay per NSScreen; SettingsView DisplaySettings (per-display toggles); ExtrasSystem notch snow + stockings, puff from notch after wake; excludedApps.
        "slug": "multiple-displays-and-notch",
        "section": "Features",
        "kicker": "Feature",
        "crumb": "Displays and notch",
        "title": "Snow on every Mac display and the MacBook notch · SkyDrift",
        "description": "SkyDrift snows on every connected display, with a switch per display and a hide list for apps. On a MacBook, snow lines the notch with stockings below.",
        "h1": "Snow on every display, and on the notch",
        "intro": "SkyDrift snows on every display connected to your Mac at once, each with its own windows, Dock and drift. Settings has an on/off switch for each display, and on a MacBook with a notch, snow gathers along the bottom of the notch with stockings hanging below.",
        "card": "Every screen at once, a switch per display, and snow along the notch.",
        "sky": "winter_lake",
        "clip": "displays",
        "body": [
            "<h2>Multiple displays</h2>",
            "<ul><li><strong>All screens at once.</strong> Each display gets its own snow layer, and snow settles on the windows on that screen.</li><li><strong>A switch per display.</strong> In Settings › Displays, every connected screen is listed by name. Turn the snow off on a projector, a TV or a work monitor and keep it on your laptop.</li><li><strong>Plug and unplug.</strong> The list updates when you connect or disconnect a display.</li></ul>",
            "<h2>The notch</h2>",
            "<p>On MacBooks with a notch, a line of snow gathers along the bottom edge of the notch, and the stockings toy hangs from it. When you wake or unlock the Mac, a little puff of snow falls from the notch. On Macs without a notch, the snow and stockings sit at the middle of the menu bar instead.</p>",
            "<h2>Per app</h2>",
            "<p>Add apps to the hide list in Settings and the snow disappears whenever one of them is in front: handy for presentations, drawing or video editing. See also <a href=\"/pauses-during-calls/\">pauses during calls</a>.</p>",
        ],
        "faq": [
            ("Does SkyDrift work with multiple monitors?", "Yes. It snows on every connected display, and Settings › Displays has an on/off switch for each one."),
            ("Can I make it snow on the MacBook notch?", "Yes. On MacBooks with a notch, snow gathers along the bottom of the notch and stockings can hang below it."),
            ("Can I turn the snow off for one app?", "Yes. Add the app to the hide list in Settings and the snow hides whenever that app is in front."),
        ],
        "related": ["pauses-during-calls", "cozy-desktop-toys", "features"],
    },
    {
        # PRODUCT.md pricing; index.html price card ("Move a seat to a new Mac any time"); support.html Deactivate this Mac.
        "slug": "family-pack",
        "section": "Features",
        "kicker": "Pricing",
        "crumb": "Family Pack",
        "title": "SkyDrift Family Pack · desktop weather for up to 6 Macs, $19.99 once",
        "description": "The SkyDrift Family Pack covers up to 6 Macs for $19.99, paid once, with all future updates. Personal covers 2 Macs for $9.99. No subscription.",
        "h1": "Family Pack: up to 6 Macs, $19.99 once",
        "intro": "The SkyDrift Family Pack is one licence key for up to 6 Macs, for $19.99 paid once, with all future updates included. If you only need it on your own laptop and desktop, the Personal licence covers 2 Macs for $9.99.",
        "card": "One key for up to 6 Macs, $19.99 once. Personal covers 2 Macs for $9.99.",
        "sky": "winter_village",
        "clip": "start",
        "body": [
            "<h2>Which licence?</h2>",
            "<table class=\"facts\"><thead><tr><th></th><th>Personal</th><th>Family Pack</th></tr></thead><tbody><tr><td>Macs</td><td>2</td><td>Up to 6</td></tr><tr><td>Price</td><td>$9.99 once</td><td>$19.99 once</td></tr><tr><td>Per Mac</td><td>$5.00</td><td>$3.33</td></tr><tr><td>Refund</td><td>3 days, any reason</td><td>3 days, any reason</td></tr><tr><td>Updates</td><td>All future updates</td><td>All future updates</td></tr><tr><td>Everything in the app</td><td>Yes</td><td>Yes</td></tr><tr><td>Move to a new Mac</td><td>Yes</td><td>Yes</td></tr></tbody></table>",
            "<p><a class=\"btn\" href=\"https://checkout.dodopayments.com/buy/pdt_0Nu3uEEN53MWUJ5Qkht3J?quantity=1&amp;redirect_url=https%3A%2F%2Fskydriftmac.app%2Fthanks\">Buy the Family Pack</a></p>",
            "<h2>How it works</h2>",
            "<ol class=\"steps\"><li><h3>Buy once</h3><p>Checkout is handled by Dodo Payments. Your licence key is shown as soon as you pay.</p></li><li><h3>Install on each Mac</h3><p><a href=\"/download\">Download SkyDrift</a> on each Mac, open it from the SkyDrift icon in the menu bar and choose Enter Licence Key.</p></li><li><h3>Move seats any time</h3><p>Replacing a Mac? In Settings, click Deactivate this Mac to free its seat, then enter the key on the new one.</p></li></ol>",
            "<h2>As a gift</h2>",
            "<p>The key is yours to pass on, so you can buy it and give it: to a partner, a parent, or a whole household of Macs. The person you give it to downloads SkyDrift from this site and enters the key.</p>",
            "<p>SkyDrift needs macOS 14 Sonoma or later on each Mac. There's no free trial, so check that the Macs you're buying for are on Sonoma or later first (Apple menu › About This Mac).</p>",
        ],
        "faq": [
            ("How many Macs does a SkyDrift licence cover?", "Personal covers 2 Macs for $9.99. The Family Pack covers up to 6 Macs for $19.99. Both are one-time payments."),
            ("Is SkyDrift a subscription?", "No. You pay once and get all future updates."),
            ("Can I get a refund?", "Yes, within 3 days of buying, for any reason. Write to support from the email you paid with. A refunded key stops working."),
            ("Can I give SkyDrift as a gift?", "Yes. You get the licence key as soon as you pay, so you can pass it on. The person you give it to downloads SkyDrift and enters the key."),
            ("What if I replace one of my Macs?", "In SkyDrift's Settings, click Deactivate this Mac to free the seat, then enter the key on the new Mac. If the old Mac is gone, write to support and we'll free it."),
        ],
        "related": ["features", "how-to-make-it-snow-on-mac", "best-snow-apps-for-mac-2026"],
    },
]

