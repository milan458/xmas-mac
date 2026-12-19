"""Comparison pages. Every rival fact was read on the rival's own page (App Store listing or its site) on
14 December 2026. Where a page doesn't say, we write "Not stated on its page" rather than claim a gap.
Each page has a "where it's better" section, because a fair comparison is the one people trust."""

CHECKED = "Checked on each app's own page on 14 December 2026. Prices are in US dollars unless shown otherwise and can change."
NS = "Not stated on its page"
CHECKED_17 = "Checked on each app's own page on 17 December 2026. Prices are in US dollars unless shown otherwise and can change."


def table(rival, rows, checked=CHECKED):
    head = f"<div class=\"table-scroll\"><table class=\"cmp\"><thead><tr><th></th><th>SkyDrift</th><th>{rival}</th></tr></thead><tbody>"
    body = "".join(f"<tr><th scope=\"row\">{a}</th><td>{b}</td><td>{c}</td></tr>" for a, b, c in rows)
    return head + body + f"</tbody></table></div><p class=\"note\">{checked}</p>"


SKY = {
    "price": "$9.99 once for 2 Macs; $19.99 for 6",
    "where": "Direct download from skydriftmac.app",
    "macos": "macOS 14 Sonoma or later",
    "settle": "Window tops, the Dock and the screen bottom; rides along with a dragged window",
    "weather": "Snow, rain, fog and thunder, live weather, and the seasons: blossom in spring, butterflies and fireflies in summer, leaves in autumn",
    "live": "Yes, from MET Norway (Open-Meteo as backup)",
    "perms": "No Screen Recording or Accessibility; location only for Live",
    "calls": "Fades while the camera or microphone is in use",
    "sharing": "A switch keeps snow out of screen sharing and screenshots",
}

COMPARE = [
    {
        "slug": "alternatives",
        "section": "Compare",
        "kicker": "Compare",
        "crumb": "Alternatives",
        "title": "SkyDrift alternatives · Mac snow and weather apps compared",
        "description": "How SkyDrift compares with CozyMac, Weatherling, SnowWall, Wonderfall, KoiArt and Snow Focus: price, where snow settles, live weather, permissions and calls.",
        "h1": "SkyDrift and the other Mac snow apps",
        "intro": "There are a dozen good apps that put snow on a Mac. SkyDrift's difference is the combination: snow that settles on windows and the Dock, live weather and all four seasons, no Screen Recording or Accessibility permission, and fading away during calls, for a one-time $9.99. Here's how it lines up against each one, including where the other app is the better pick.",
        "card": "Side-by-side comparisons with six other Mac snow apps.",
        "sky": "winter_square",
        "clip": "settle",
        "body": [
            "<h2>Head to head</h2>",
            """<ul class="tiles">
<li><a href="/alternatives/cozymac/"><b>SkyDrift vs CozyMac</b><span>Both $9.99 and sold direct. CozyMac has more weather scenes and a Windows version; SkyDrift covers 2 Macs and fades during calls.</span></a></li>
<li><a href="/alternatives/weatherling/"><b>SkyDrift vs Weatherling</b><span>Weatherling is $1.99 with sunlight and grass; SkyDrift adds the Dock, seasons, toys and call fading.</span></a></li>
<li><a href="/alternatives/snowwall/"><b>SkyDrift vs SnowWall</b><span>SnowWall is free to start and needs macOS 26; SkyDrift runs on macOS 14 and fades during calls.</span></a></li>
<li><a href="/alternatives/wonderfall/"><b>SkyDrift vs Wonderfall</b><span>Wonderfall is $3.99 with custom images; SkyDrift adds the Dock, toys and call fading.</span></a></li>
<li><a href="/alternatives/koiart/"><b>SkyDrift vs KoiArt</b><span>KoiArt runs on Mac and Windows, with gifts and an online snowball game; SkyDrift adds live weather, seasons and call fading.</span></a></li>
<li><a href="/alternatives/snow-focus/"><b>SkyDrift vs Snow Focus</b><span>Snow Focus is free and runs on macOS 13; SkyDrift adds the Dock, seasons, toys and call fading.</span></a></li>
</ul>""",
            "<h2>All of them at a glance</h2>",
            "<p>The full round-up, with a line on who each app suits, is on <a href=\"/best-snow-apps-for-mac-2026/\">the best snow apps for Mac in 2026</a>.</p>",
            "<h2>What to check in any snow app</h2>",
            "<ul><li><strong>Where does the snow settle?</strong> Only on the screen bottom, or on window tops and the Dock too?</li><li><strong>What permissions does it ask for?</strong> Screen Recording lets an app see your screen; Accessibility lets it control other apps.</li><li><strong>What happens on a call?</strong> Some apps keep snowing over your Zoom window and your shared screen.</li><li><strong>Is it a subscription?</strong> Most are one-time; a few aren't.</li><li><strong>Which macOS does it need?</strong> Requirements run from macOS 12 to macOS 26.</li></ul>",
        ],
        "faq": [
            ("What is the best alternative to SkyDrift?", "It depends on what you want. Weatherling is cheaper and draws fog and thunder. CozyMac has more weather scenes and a Windows version. Snow Focus is free. SkyDrift is the one that settles on the Dock, covers all four seasons, needs no permissions and fades during calls."),
            ("Is there a free Mac snow app?", "Yes. Snow Focus, Let It Snow Desktop and Snowy! are free on the Mac App Store, and SnowWall is free with a paid Pro upgrade. SkyDrift is a one-time $9.99 for 2 Macs."),
        ],
        "related": ["best-snow-apps-for-mac-2026", "no-permissions", "pauses-during-calls"],
    },
    {
        "slug": "alternatives/cozymac",
        "section": "Compare",
        "kicker": "Compare",
        "crumb": "SkyDrift vs CozyMac",
        "page_type": "Article",
        "title": "SkyDrift vs CozyMac · Mac snow apps compared (2026)",
        "description": "SkyDrift vs CozyMac: both $9.99 and sold direct. CozyMac has more weather scenes and a Windows version; SkyDrift covers 2 Macs and fades during calls.",
        "h1": "SkyDrift vs CozyMac",
        "intro": "SkyDrift and CozyMac are the closest pair on this list: both sell direct for $9.99 once, both put snow on your windows and Dock, and both do rain and live weather. CozyMac has more weather scenes and a Windows version. SkyDrift's $9.99 covers 2 Macs instead of 1, and it fades during calls.",
        "card": "Both $9.99 and sold direct. Scenes and Windows vs 2 Macs and call fading.",
        "sky": "winter_square",
        "clip": "settle",
        "body": [
            "<h2>Side by side</h2>",
            table("CozyMac", [
                ("Price", SKY["price"], "$9.99 once per computer"),
                ("Where to get it", SKY["where"], "Direct download from its site; a Windows version too"),
                ("Needs", SKY["macos"], "macOS 14, Apple silicon or Intel"),
                ("Where snow settles", SKY["settle"], "Windows, folders and the Dock"),
                ("Weather", SKY["weather"], "Snow, rain and 10 weather scenes such as Storm, Leaves, Petals, Fireflies, Meteors and Mist"),
                ("Live weather", SKY["live"], "Yes, from MET Norway and the US National Weather Service"),
                ("Extras", "Tree, campfire, window lights, snowman, plough, bury, frost, Santa, advent, music box, screen saver", "Santa, bury, frozen screen, fireplace, lights, snowman, plough, 4K wallpapers"),
                ("Permissions", SKY["perms"], NS),
                ("During calls", SKY["calls"], NS),
            ]),
            "<h2>Where CozyMac is the better pick</h2>",
            "<ul><li>You want more kinds of weather, such as meteors, storms or mist. SkyDrift doesn't draw those.</li><li>You also use a Windows PC.</li><li>You're on an Intel Mac and want a stated Intel version.</li></ul>",
            "<h2>Where SkyDrift is the better pick</h2>",
            "<ul><li>You have two Macs: SkyDrift's $9.99 covers both, or 6 for $19.99.</li><li>You're on video calls a lot: SkyDrift fades out while your camera or microphone is on, and can keep itself out of screen sharing.</li><li>You want a stated promise of no Screen Recording or Accessibility permission (<a href=\"/no-permissions/\">details</a>).</li><li>You want the seasons after winter: blossom, butterflies and leaves.</li></ul>",
        ],
        "faq": [
            ("Is SkyDrift or CozyMac cheaper?", "Both are $9.99 once. SkyDrift's licence covers 2 Macs; CozyMac's price is per computer."),
            ("Does CozyMac work on Windows?", "Yes, CozyMac's site offers a Windows version. SkyDrift is Mac only."),
        ],
        "related": ["alternatives", "pauses-during-calls", "best-snow-apps-for-mac-2026"],
    },
    {
        "slug": "alternatives/weatherling",
        "section": "Compare",
        "kicker": "Compare",
        "crumb": "SkyDrift vs Weatherling",
        "page_type": "Article",
        "title": "SkyDrift vs Weatherling · Mac weather overlay apps compared (2026)",
        "description": "SkyDrift vs Weatherling: Weatherling is $1.99 with sunlight and grass. SkyDrift is $9.99 for 2 Macs with Dock snow, seasons, toys and call fading.",
        "h1": "SkyDrift vs Weatherling",
        "intro": "Weatherling and SkyDrift both put live weather on your Mac and both say no to Screen Recording permission. Weatherling is $1.99 on the Mac App Store and draws a few kinds of weather SkyDrift doesn't, such as sunlight and grass. SkyDrift costs more ($9.99 for 2 Macs) and adds snow on the Dock, the four seasons, desktop toys and fading during calls.",
        "card": "Weatherling is cheaper, with sunlight and grass; SkyDrift adds the Dock, seasons, toys and call fading.",
        "sky": "winter_valley",
        "clip": "live",
        "body": [
            "<h2>Side by side</h2>",
            table("Weatherling", [
                ("Price", SKY["price"], "$1.99 once, no in-app purchases"),
                ("Where to get it", SKY["where"], "Mac App Store"),
                ("Needs", SKY["macos"], "macOS 14"),
                ("Where snow settles", SKY["settle"], "On windows (rain, snow and leaves)"),
                ("Weather", SKY["weather"], "Rain, snow, leaves, fog, sunlight, grass, wind and thunder, plus Christmas lights"),
                ("Live weather", SKY["live"], "Optional sync with Apple Weather"),
                ("Permissions", SKY["perms"], "Says it never asks for Screen Recording or Accessibility"),
                ("Steps aside", "Fades during calls; hides for chosen apps; per-display switch", "Steps aside for full-screen apps; pauses on screen saver and lock"),
                ("During calls", SKY["calls"], NS),
            ]),
            "<h2>Where Weatherling is the better pick</h2>",
            "<ul><li>Price: $1.99 is hard to argue with.</li><li>You want sunlight or grass effects. SkyDrift doesn't draw them.</li><li>You'd rather buy from the Mac App Store.</li></ul>",
            "<h2>Where SkyDrift is the better pick</h2>",
            "<ul><li>Snow on the Dock and along the bottom of the screen, not only on windows.</li><li>All four seasons in one app: blossom, butterflies, leaves and snow (<a href=\"/seasons/\">seasons</a>).</li><li>Desktop toys: tree, campfire, snowman, Santa and advent surprises (<a href=\"/cozy-desktop-toys/\">toys</a>).</li><li>It fades out on its own during calls (<a href=\"/pauses-during-calls/\">how</a>).</li><li>A painted screen saver and 12 5K wallpapers.</li></ul>",
        ],
        "faq": [
            ("Is Weatherling cheaper than SkyDrift?", "Yes. Weatherling is $1.99 on the Mac App Store. SkyDrift is $9.99 once for 2 Macs."),
            ("Do both apps avoid Screen Recording permission?", "Yes. Weatherling's listing says it never asks for Screen Recording or Accessibility, and SkyDrift never asks for either."),
            ("Which one shows fog and thunder?", "Both, since SkyDrift 1.3. Weatherling also draws sunlight and grass, which SkyDrift doesn't."),
        ],
        "related": ["live-weather-desktop", "alternatives", "best-snow-apps-for-mac-2026"],
    },
    {
        "slug": "alternatives/snowwall",
        "section": "Compare",
        "kicker": "Compare",
        "crumb": "SkyDrift vs SnowWall",
        "page_type": "Article",
        "title": "SkyDrift vs SnowWall · Mac snow apps compared (2026)",
        "description": "SkyDrift vs SnowWall: SnowWall is free with a $14.99 Pro upgrade and needs macOS 26. SkyDrift runs on macOS 14 and fades during calls.",
        "h1": "SkyDrift vs SnowWall",
        "intro": "SnowWall is free to try, with a $14.99 Pro upgrade that unlocks a long list of effects, and it needs macOS 26. SkyDrift is $9.99 once for 2 Macs, runs on macOS 14 Sonoma or later, settles on the Dock as well as windows, and fades during calls.",
        "card": "SnowWall is free to start and needs macOS 26; SkyDrift runs on macOS 14 and fades during calls.",
        "sky": "winter_lake",
        "clip": "calls",
        "body": [
            "<h2>Side by side</h2>",
            table("SnowWall", [
                ("Price", SKY["price"], "Free; Pro is $14.99 once (in-app purchase)"),
                ("Where to get it", SKY["where"], "Mac App Store"),
                ("Needs", SKY["macos"], "macOS 26"),
                ("Where snow settles", SKY["settle"], "Along the top of the window in front"),
                ("Weather", SKY["weather"], "Free: snowfall, rain, Christmas. Pro: blizzard, frozen, thunderstorm, fog, fireflies, cherry blossom, rain on glass, leaves, starry night, confetti, hearts and emoji"),
                ("Live weather", SKY["live"], NS),
                ("Permissions", SKY["perms"], "Says it asks for no permissions"),
                ("Steps aside", "Fades during calls; hides for chosen apps; per-display switch", "Pauses on lock and display sleep; has a pause shortcut"),
                ("During calls", SKY["calls"], NS),
            ]),
            "<h2>Where SnowWall is the better pick</h2>",
            "<ul><li>You want to try it free first. SkyDrift has no free trial.</li><li>You want lots of effects, such as confetti, hearts, a starry night or thunderstorms.</li></ul>",
            "<h2>Where SkyDrift is the better pick</h2>",
            "<ul><li>You're on macOS 14 or 15. SnowWall needs macOS 26.</li><li>You want snow on every window, the Dock and the screen bottom, not only the front window.</li><li>You want the real weather where you are (<a href=\"/live-weather-desktop/\">Live mode</a>).</li><li>Calls: SkyDrift fades on its own while your camera or microphone is on.</li><li>Price for the full app: $9.99 for 2 Macs against $14.99 for Pro.</li></ul>",
        ],
        "faq": [
            ("Does SnowWall work on macOS Sonoma?", "Its Mac App Store listing says it needs macOS 26. SkyDrift runs on macOS 14 Sonoma or later."),
            ("Is SnowWall free?", "The basic app is free. SnowWall Pro is a $14.99 one-time in-app purchase."),
        ],
        "related": ["pauses-during-calls", "alternatives", "best-snow-apps-for-mac-2026"],
    },
    {
        "slug": "alternatives/wonderfall",
        "updated": "2026-12-17",
        "section": "Compare",
        "kicker": "Compare",
        "crumb": "SkyDrift vs Wonderfall",
        "page_type": "Article",
        "title": "SkyDrift vs Wonderfall · Mac snow and seasons apps compared (2026)",
        "description": "SkyDrift vs Wonderfall: Wonderfall is $3.99 with custom falling images. SkyDrift is $9.99 for 2 Macs with Dock snow, desktop toys and call fading.",
        "h1": "SkyDrift vs Wonderfall",
        "intro": "Wonderfall and SkyDrift cover similar ground: snow, rain, leaves and petals that land on your windows, with local weather. Wonderfall is $3.99 and lets you make your own falling images. SkyDrift is $9.99 for 2 Macs and adds snow on the Dock, desktop toys, a screen saver and fading during calls.",
        "card": "Wonderfall is $3.99 with custom images; SkyDrift adds the Dock, toys and call fading.",
        "sky": "autumn_farm",
        "clip": "settle",
        "body": [
            "<h2>Side by side</h2>",
            table("Wonderfall", [
                ("Price", SKY["price"], "$3.99 once"),
                ("Where to get it", SKY["where"], "Mac App Store"),
                ("Needs", SKY["macos"], "macOS 14.6"),
                ("Where snow settles", SKY["settle"], "Snow and leaves settle on window tops; rain splashes"),
                ("Weather", SKY["weather"], "Snow, rain, leaves, petals, fireflies and your own images"),
                ("Live weather", SKY["live"], "Yes, using Apple's WeatherKit (asks for location)"),
                ("Extras", "Tree, campfire, window lights, snowman, Santa, a fox who lives on the desktop all year, gingerbread man, snowball fight, plough, advent, music box, screen saver", "Lights; a snowman in a sweater; Santa and his reindeer; penguins; Christmas trees; a snowplow; a shovel, broom and squeegee; a \"more realistic snow\" setting"),
                ("Permissions", SKY["perms"], NS),
                ("During calls", SKY["calls"], NS),
            ], CHECKED_17),
            "<h2>Where Wonderfall is the better pick</h2>",
            "<ul><li>It's cheaper at $3.99.</li><li>You want to make your own falling images.</li></ul>",
            "<h2>Where SkyDrift is the better pick</h2>",
            "<ul><li>Snow on the Dock and the bottom of the screen too.</li><li>Desktop toys and a painted screen saver (<a href=\"/cozy-desktop-toys/\">toys</a>).</li><li>It fades out during calls, and can stay out of screen sharing.</li><li>A stated promise of no Screen Recording or Accessibility permission.</li><li>Two Macs on one licence.</li></ul>",
        ],
        "faq": [
            ("How much is Wonderfall?", "Wonderfall's Mac App Store listing shows $3.99. SkyDrift is $9.99 once for 2 Macs."),
            ("Can I use my own images in SkyDrift?", "No. SkyDrift uses its own snow, rain, petals, leaves and butterflies. Wonderfall supports custom images."),
        ],
        "related": ["seasons", "alternatives", "best-snow-apps-for-mac-2026"],
    },
    {
        "slug": "alternatives/snow-focus",
        "section": "Compare",
        "kicker": "Compare",
        "crumb": "SkyDrift vs Snow Focus",
        "page_type": "Article",
        "title": "SkyDrift vs Snow Focus · free vs paid Mac snow app (2026)",
        "description": "SkyDrift vs Snow Focus: Snow Focus is free and runs on macOS 13. SkyDrift is $9.99 for 2 Macs with Dock snow, seasons, toys and call fading.",
        "h1": "SkyDrift vs Snow Focus",
        "intro": "Snow Focus is a good free choice: it settles snow on your window tops, can follow the real weather, and doesn't need Screen Recording. SkyDrift costs $9.99 once for 2 Macs and adds snow on the Dock, all four seasons, desktop toys, a screen saver, and fading during calls.",
        "card": "Snow Focus is free and runs on macOS 13; SkyDrift adds the Dock, seasons, toys and call fading.",
        "sky": "winter_lake",
        "clip": "perms",
        "body": [
            "<h2>Side by side</h2>",
            table("Snow Focus", [
                ("Price", SKY["price"], "Free, with an optional $1.99 tip"),
                ("Where to get it", SKY["where"], "Mac App Store"),
                ("Needs", SKY["macos"], "macOS 13"),
                ("Where snow settles", SKY["settle"], "Window tops"),
                ("Weather", SKY["weather"], "Snow, cherry blossom, rain and a snow globe"),
                ("Live weather", SKY["live"], "Yes, real snow and rain from Apple Weather"),
                ("Permissions", SKY["perms"], "Says Screen Recording is not required"),
                ("During calls", SKY["calls"], NS),
            ]),
            "<h2>Where Snow Focus is the better pick</h2>",
            "<ul><li>It's free.</li><li>You're on macOS 13 Ventura. SkyDrift needs macOS 14.</li><li>You'd rather get it from the Mac App Store.</li></ul>",
            "<h2>Where SkyDrift is the better pick</h2>",
            "<ul><li>Snow on the Dock and the bottom of the screen, and it rides along when you drag a window.</li><li>All four seasons: blossom, butterflies, leaves and snow.</li><li>Desktop toys, a screen saver and 12 5K wallpapers.</li><li>It fades out on its own during calls.</li></ul>",
        ],
        "faq": [
            ("Is Snow Focus free?", "Yes. Snow Focus is free on the Mac App Store, with an optional $1.99 tip."),
            ("Do both apps work without Screen Recording permission?", "Yes. Snow Focus says Screen Recording isn't required, and SkyDrift never asks for it."),
        ],
        "related": ["no-permissions", "alternatives", "best-snow-apps-for-mac-2026"],
    },
    {
        "slug": "alternatives/koiart",
        "updated": "2026-12-17",
        "section": "Compare",
        "kicker": "Compare",
        "crumb": "SkyDrift vs KoiArt",
        "page_type": "Article",
        "title": "SkyDrift vs KoiArt · Mac snow apps compared (2026)",
        "description": "SkyDrift vs KoiArt: KoiArt is $9 for 1 computer or $15 for 5, on Mac and Windows, with gifts and an online snowball game. SkyDrift is $9.99 for 2 Macs with live weather, seasons and call fading.",
        "h1": "SkyDrift vs KoiArt",
        "intro": "KoiArt and SkyDrift both settle snow on your windows and the Dock and both come with Christmas toys. KoiArt runs on Mac and Windows, sells per computer, and adds things to do with friends: sending gifts and an online snowball battle. SkyDrift is Mac only, covers 2 Macs for $9.99, follows the real weather and the seasons, and fades during calls.",
        "card": "KoiArt runs on Mac and Windows with gifts and an online game; SkyDrift adds live weather, seasons and call fading.",
        "sky": "winter_village",
        "clip": "settle",
        "body": [
            "<h2>Side by side</h2>",
            table("KoiArt", [
                ("Price", SKY["price"], "$9 for 1 computer or $15 for 5, Mac or PC, once"),
                ("Where to get it", SKY["where"], "Direct from its own site"),
                ("Needs", SKY["macos"], "macOS 14 or later; Windows 10 or 11"),
                ("Where snow settles", SKY["settle"], "Window tops and the Dock"),
                ("Weather", SKY["weather"], "Snow, leaves, starfall, rain, sakura and fireflies"),
                ("Live weather", SKY["live"], NS),
                ("Extras", "Tree, campfire, window lights, snowman, Santa, a fox who lives on the desktop all year, gingerbread man, snowball fight, plough, advent, music box, screen saver", "Christmas trees, baubles and snowmen; gifts sent to friends by a little train; an online snowball battle (\"Age of Christmas\"); 17 wallpapers"),
                ("Permissions", SKY["perms"], NS),
                ("During calls", SKY["calls"], NS),
            ], CHECKED_17),
            "<h2>Where KoiArt is the better pick</h2>",
            "<ul><li>You also use a Windows PC: KoiArt runs on both.</li><li>You want to play with friends: send them gifts, or have a snowball battle online.</li><li>You need it on 5 computers: $15 covers them.</li></ul>",
            "<h2>Where SkyDrift is the better pick</h2>",
            "<ul><li>Live weather: snow when it's snowing where you are (<a href=\"/live-weather-desktop/\">how</a>).</li><li>The seasons after winter, with painted scenes as wallpaper and a screen saver (<a href=\"/seasons/\">seasons</a>).</li><li>It fades out during calls, and can stay out of screen sharing.</li><li>A stated promise of no Screen Recording or Accessibility permission.</li><li>A tree to decorate, snowmen to dress up, Santa on a rope, a yeti, a raccoon tree thief and a fox who lives on your desktop all year.</li></ul>",
        ],
        "faq": [
            ("How much is KoiArt?", "KoiArt's site lists $9 for 1 computer or $15 for 5, Mac or PC, paid once. SkyDrift is $9.99 once for 2 Macs."),
            ("Does SkyDrift run on Windows?", "No, SkyDrift is Mac only for now. KoiArt runs on Windows 10 and 11 as well as the Mac."),
            ("Do both put snow on the Dock?", "Yes. Both settle snow on window tops and the Dock."),
        ],
        "related": ["alternatives", "best-snow-apps-for-mac-2026", "no-permissions"],
    },
    {
        "slug": "best-snow-apps-for-mac-2026",
        "updated": "2026-12-17",
        "section": "Compare",
        "kicker": "Guide",
        "crumb": "Best snow apps for Mac 2026",
        "page_type": "Article",
        "title": "The best snow apps for Mac in 2026 (checked December 2026)",
        "description": "Eleven Mac snow apps checked on their own pages in December 2026: price, where the snow settles, live weather, permissions, and who each suits.",
        "h1": "The best snow apps for Mac in 2026",
        "intro": "The best snow app for your Mac depends on what you want: free (Snow Focus, Let It Snow Desktop, Snowy!), cheapest paid with lots of weather (Weatherling, $1.99), the most effects (SnowWall Pro), or snow that settles on windows and the Dock with live weather, the seasons and call fading (SkyDrift, $9.99 for 2 Macs). Here are eleven, each checked on its own page in December 2026.",
        "card": "Eleven Mac snow apps, checked on their own pages, with who each one suits.",
        "sky": "winter_village",
        "clip": "settle",
        "priority": "0.9",
        "itemlist": [
            ("SkyDrift", "/"),
            ("CozyMac", "/alternatives/cozymac/"),
            ("Weatherling", "/alternatives/weatherling/"),
            ("SnowWall", "/alternatives/snowwall/"),
            ("Wonderfall", "/alternatives/wonderfall/"),
            ("Snow Focus", "/alternatives/snow-focus/"),
            ("Festivitas", None),
            ("Snowy!", None),
            ("Let It Snow Desktop", None),
            ("Let It Snow", None),
            ("Frostline", None),
        ],
        "body": [
            "<p class=\"note\"><strong>Who wrote this:</strong> we make SkyDrift, so it's listed first. Every other app was checked on its own App Store listing or website on 14 December 2026, and each gets a fair line on who it suits. Prices are in US dollars and can change.</p>",
            "<h2>Quick picks</h2>",
            "<ul><li><strong>Free:</strong> Snow Focus, Let It Snow Desktop, Snowy!, or SnowWall's free tier.</li><li><strong>Cheapest paid:</strong> Weatherling at $1.99.</li><li><strong>Most effects:</strong> SnowWall Pro ($14.99, macOS 26).</li><li><strong>Also on Windows:</strong> CozyMac.</li><li><strong>Snow on windows and the Dock, live weather, seasons, no permissions and call fading:</strong> SkyDrift.</li></ul>",
            "<h2>The apps</h2>",
            "<ol class=\"apps\">"
            "<li><h3>SkyDrift</h3><p><strong>$9.99 once for 2 Macs</strong>, $19.99 for 6 · macOS 14 · direct download.</p><p>Snow that settles on window tops, the Dock and the screen bottom; rain; live weather from MET Norway; blossom, butterflies and leaves the rest of the year; desktop toys and a painted screen saver. Never asks for Screen Recording or Accessibility, and fades while your camera or microphone is on. Fog and thunder since 1.3.</p><p><em>Suits:</em> people who want one app for the whole year and are on a lot of calls.</p></li>"
            "<li><h3>CozyMac</h3><p><strong>$9.99 once per computer</strong> · macOS 14 · direct download, Windows too.</p><p>Snow on windows, folders and the Dock; rain; 10 weather scenes; live weather from MET Norway and the US National Weather Service; Santa, fireplace, lights, snowman and 4K wallpapers. <a href=\"/alternatives/cozymac/\">Compared with SkyDrift</a>.</p><p><em>Suits:</em> people who want lots of weather scenes, or also use Windows.</p></li>"
            "<li><h3>Weatherling</h3><p><strong>$1.99 once</strong> · macOS 14 · Mac App Store.</p><p>Rain, snow, leaves, fog, sunlight, grass, wind and thunder; snow, rain and leaves settle on windows; optional Apple Weather sync. Says it never asks for Screen Recording or Accessibility. <a href=\"/alternatives/weatherling/\">Compared with SkyDrift</a>.</p><p><em>Suits:</em> the best value if you want lots of weather for little money.</p></li>"
            "<li><h3>SnowWall</h3><p><strong>Free, Pro $14.99 once</strong> · macOS 26 · Mac App Store.</p><p>Snowfall, rain and Christmas free; Pro adds blizzard, frozen, thunderstorm, fog, fireflies, cherry blossom, rain on glass, leaves, starry night, confetti, hearts and emoji. Settles along the top of the front window. <a href=\"/alternatives/snowwall/\">Compared with SkyDrift</a>.</p><p><em>Suits:</em> people on macOS 26 who want the most effects.</p></li>"
            "<li><h3>Wonderfall</h3><p><strong>$3.99</strong> · macOS 14.6 · its own site.</p><p>Snow, rain, leaves, petals, fireflies and your own images; snow and leaves settle on window tops; local weather from WeatherKit; menu bar or Dock lights. <a href=\"/alternatives/wonderfall/\">Compared with SkyDrift</a>.</p><p><em>Suits:</em> people who want custom falling images.</p></li>"
            "<li><h3>Snow Focus</h3><p><strong>Free</strong> (optional $1.99 tip) · macOS 13 · Mac App Store.</p><p>Snow, cherry blossom, rain and a snow globe; settles on window tops; real snow and rain from Apple Weather; Screen Recording not required. <a href=\"/alternatives/snow-focus/\">Compared with SkyDrift</a>.</p><p><em>Suits:</em> the best free pick, and Ventura users.</p></li>"
            "<li><h3>Festivitas</h3><p><strong>Pay what you want from €4</strong> · sold direct.</p><p>Best known for Christmas lights on the Dock and menu bar; adds snow, and its 2026 update piles snow on windows and adds a forecast Shortcut. Needs Accessibility access.</p><p><em>Suits:</em> people who mainly want Dock and menu bar lights.</p></li>"
            "<li><h3>Snowy!</h3><p><strong>Free</strong> · macOS 15.6 · Mac App Store, direct or Homebrew.</p><p>Snow piles on windows, the Dock and the bottom of the screen; lights.</p><p><em>Suits:</em> a free app with Dock snow, if you're on macOS 15.6 or later.</p></li>"
            "<li><h3>Let It Snow Desktop</h3><p><strong>Free</strong> · macOS 14 · Mac App Store.</p><p>Snow with live weather.</p><p><em>Suits:</em> a simple free option with live weather.</p></li>"
            "<li><h3>Let It Snow</h3><p><strong>$4.99</strong>, plus $2.99 for Let It Snow More · Mac App Store.</p><p>Snow only; it doesn't settle on windows. Pause by hand.</p><p><em>Suits:</em> people who want a plain snowfall and nothing else.</p></li>"
            "<li><h3>Frostline</h3><p><strong>Free and open source</strong> (MIT) · macOS 12 · GitHub.</p><p>Window snow, plough, bury, frost and folders; no permissions and never goes online. Not notarised, so macOS warns when you open it.</p><p><em>Suits:</em> people who'd rather build or read the code themselves, and older Macs.</p></li>"
            "</ol>",
            "<h2>What we left out</h2>",
            "<p>Weather Screen moved to a subscription ($1.99 a month or $12.99 a year) and its listing hadn't been updated since July 2025 when we checked. Several older apps no longer run on current macOS or haven't been updated in years.</p>",
        ],
        "faq": [
            ("What is the best free snow app for Mac?", "Snow Focus is a strong free pick: snow settles on window tops, it can follow the real weather, and it doesn't need Screen Recording. Let It Snow Desktop and Snowy! are also free."),
            ("Which Mac snow app settles snow on the Dock?", "SkyDrift, CozyMac and Snowy! all put snow on the Dock as well as windows."),
            ("Which Mac snow apps don't need Screen Recording permission?", "SkyDrift, Weatherling, Snow Focus, SnowWall and Frostline all say they work without it. Festivitas needs Accessibility access."),
            ("Is there a Mac snow app that pauses during Zoom calls?", "SkyDrift fades its snow while your camera or microphone is in use, on its own, with no setting to remember. Some other apps now pause for calls too; check each app's page for how it does it."),
        ],
        "related": ["alternatives", "how-to-make-it-snow-on-mac", "no-permissions"],
    },
]
