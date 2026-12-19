"""Site-wide settings for build.py: clips, navigation, robots.txt and llms.txt text.

Every claim on these pages must be true of the app today (check Sources/ and PRODUCT.md).
Do not add CPU or battery figures, user counts, ratings, testimonials,
Intel claims until they are real and decided. Refunds: 3 days, any reason (owner, 17 Dec 2026).
"""
from pages_features import FEATURES
from pages_compare import COMPARE
from pages_more import MORE

PUBLISHED = "2026-12-14"
UPDATED = "2026-12-14"

# Recording slots. Save the clip as site/assets/media/clips/<file>.mp4 (plus an optional <file>.jpg
# poster), set ready to True, and run build.py.
CLIPS = {
    "settle": {"n": 1, "file": "01-snow-settling", "ready": True, "uploaded": "2026-12-14", "poster": "winter_square",
               "title": "Snow settling on Mac windows and the Dock",
               "caption": "Recorded on a Mac: snow falls over the desktop and settles along the window tops and the Dock, then Santa climbs down a rope."},
    "live": {"n": 2, "file": "02-live-weather", "ready": False, "poster": "winter_valley",
             "title": "Turning on Live weather in SkyDrift",
             "caption": "Live weather switched on from the menu bar; the desktop matches the weather outside."},
    "rain": {"n": 3, "file": "03-rain", "ready": True, "uploaded": "2026-12-14", "poster": "autumn_lane",
             "title": "Rain falling on a Mac screen with SkyDrift",
             "caption": "Recorded on a Mac: rain falling across the desktop, switched on from the Rain tab in the SkyDrift menu."},
    "calls": {"n": 4, "file": "04-pauses-during-calls", "ready": False, "poster": "winter_lake",
              "title": "SkyDrift fading out during a video call",
              "caption": "A FaceTime or Zoom call starts, the snow fades away, and it comes back when the call ends."},
    "perms": {"n": 5, "file": "05-no-permissions", "ready": False, "poster": "winter_lake",
              "title": "SkyDrift first launch with no permission prompts",
              "caption": "First launch with no prompts, then System Settings › Privacy showing SkyDrift is not under Screen Recording or Accessibility."},
    "blossom": {"n": 6, "file": "06-cherry-blossom", "ready": True, "uploaded": "2026-12-14", "poster": "spring_lake",
                "title": "Cherry blossom petals falling on a Mac desktop",
                "caption": "Recorded on a Mac: spring blossom petals drifting over the Cabin under the northern lights scene."},
    "leaves": {"n": 7, "file": "07-autumn-leaves", "ready": True, "uploaded": "2026-12-14", "poster": "autumn_farm",
               "title": "Autumn leaves falling on a Mac desktop",
               "caption": "Recorded on a Mac: autumn leaves tumbling across the desktop and over an open window."},
    "summer": {"n": 8, "file": "08-summer-butterflies", "ready": True, "uploaded": "2026-12-14", "poster": "summer_meadow",
               "title": "Butterflies on a Mac desktop in summer",
               "caption": "Recorded on a Mac: butterflies flying over the desktop in the summer scene."},
    "scenes": {"n": 9, "file": "09-scenes", "ready": True, "uploaded": "2026-12-14", "poster": "spring_cottage",
               "title": "The Cabin under the northern lights scene with snow falling",
               "caption": "Recorded on a Mac: the Cabin under the northern lights scene as the wallpaper, with snow falling over it."},
    "toys": {"n": 10, "file": "10-desktop-toys", "ready": True, "uploaded": "2026-12-14", "poster": "winter_lanterns",
             "title": "Santa, window lights and the plough on a Mac desktop",
             "caption": "Recorded on a Mac: Santa climbs down and leaves presents on a window, lights appear along the window tops, and the plough comes along the Dock."},
    "snowman": {"n": 11, "file": "11-snowman", "ready": True, "uploaded": "2026-12-14", "poster": "winter_village",
                "title": "A snowman and the fox on a Mac desktop",
                "caption": "Recorded on a Mac: a snowman stands by the Dock, lights twinkle along the windows, and the fox trots along the bottom of the screen."},
    "displays": {"n": 12, "file": "12-displays-and-notch", "ready": False, "poster": "winter_lake",
                 "title": "Snow on two displays and the MacBook notch",
                 "caption": "Snow on two screens at once, snow along the notch, and the per-display switches in Settings."},
    "start": {"n": 13, "file": "13-start-to-finish", "ready": True, "uploaded": "2026-12-14", "poster": "winter_village",
              "title": "Turning things on from the SkyDrift menu bar panel",
              "caption": "Recorded on a Mac: open the SkyDrift menu, turn on the tree, and press Call Santa to bring Santa down his rope with a present."},
}

PAGES = FEATURES + COMPARE + MORE

# Section hubs: breadcrumbs go SkyDrift › hub › page.
SECTION_HUBS = {"Features": "features", "Compare": "alternatives", "Seasons": "seasons", "Guides": None}

TOP_NAV = [
    ("Features", "/features/"),
    ("Seasons", "/seasons/"),
    ("Compare", "/alternatives/"),
    ("How to", "/how-to-make-it-snow-on-mac/"),
    ("Price", "/#price"),
]

FOOTER_GROUPS = [
    ("Features", [
        ("Snow on windows and the Dock", "/snow-on-mac-windows-and-dock/"),
        ("Live weather", "/live-weather-desktop/"),
        ("Rain", "/rain-on-mac-screen/"),
        ("No permissions", "/no-permissions/"),
        ("Pauses during calls", "/pauses-during-calls/"),
        ("Desktop toys", "/cozy-desktop-toys/"),
        ("Displays and notch", "/multiple-displays-and-notch/"),
        ("Screen saver", "/screen-saver-and-wallpapers/"),
    ]),
    ("Seasons", [
        ("All seasons", "/seasons/"),
        ("Cherry blossom", "/cherry-blossom-on-mac/"),
        ("Autumn leaves", "/autumn-leaves-on-mac/"),
        ("Snow when it snows outside", "/snow-when-it-snows-outside/"),
    ]),
    ("Compare", [
        ("Best snow apps for Mac", "/best-snow-apps-for-mac-2026/"),
        ("CozyMac", "/alternatives/cozymac/"),
        ("Weatherling", "/alternatives/weatherling/"),
        ("SnowWall", "/alternatives/snowwall/"),
        ("Wonderfall", "/alternatives/wonderfall/"),
        ("Snow Focus", "/alternatives/snow-focus/"),
        ("KoiArt", "/alternatives/koiart/"),
    ]),
    ("SkyDrift", [
        ("How to make it snow on a Mac", "/how-to-make-it-snow-on-mac/"),
        ("Family Pack", "/family-pack/"),
        ("Give as a gift", "/gift"),
        ("Download", "/download"),
        ("Support", "/support"),
        ("Privacy", "/privacy"),
        ("Terms", "/terms"),
    ]),
]

# Hand-written pages (served by Cloudflare without .html) that go into the sitemap.
# SkyDrift's social accounts (owner, 17 Dec 2026). Fill in the full profile URL; an empty one is left
# out everywhere (footer, JSON-LD sameAs). X_HANDLE, with its @, becomes twitter:site on every page.
SOCIAL = [
    ("Instagram", "instagram", "https://www.instagram.com/skydriftmac"),
    ("YouTube", "youtube", "https://www.youtube.com/@skydriftformac"),
    ("X", "x", "https://x.com/sharmamilan458"),
]
X_HANDLE = "@sharmamilan458"

STATIC_PAGES = ["download", "gift", "support", "privacy", "terms"]

ROBOTS = """# SkyDrift welcomes search engines and AI assistants.
User-agent: *
Allow: /
Disallow: /thanks

# AI search and assistants, named so there is no doubt.
User-agent: GPTBot
Allow: /
User-agent: OAI-SearchBot
Allow: /
User-agent: ChatGPT-User
Allow: /
User-agent: ClaudeBot
Allow: /
User-agent: Claude-SearchBot
Allow: /
User-agent: Claude-User
Allow: /
User-agent: PerplexityBot
Allow: /
User-agent: Perplexity-User
Allow: /
User-agent: Google-Extended
Allow: /
User-agent: Applebot
Allow: /
User-agent: Applebot-Extended
Allow: /
User-agent: Bingbot
Allow: /
User-agent: DuckAssistBot
Allow: /
User-agent: meta-externalagent
Allow: /
User-agent: MistralAI-User
Allow: /
User-agent: CCBot
Allow: /

Sitemap: https://skydriftmac.app/sitemap.xml
"""

LLMS_HEAD = """
# SkyDrift

> SkyDrift is a Mac menu bar app (macOS 14 Sonoma or later) that puts realistic snow, rain, live weather and the seasons on a normal desktop. Snow falls over everything and settles on window tops, the Dock and the bottom of the screen. It needs no Screen Recording or Accessibility permission, fades while a camera or microphone is in use, and costs $9.99 once for 2 Macs or $19.99 for up to 6 Macs. Sold directly at skydriftmac.app as a signed and notarised download, not on the Mac App Store. Made by Inertia Projects.

Key facts:
- Weather modes: Snow, Rain, Live (follows the real forecast where you are, from MET Norway with Open-Meteo as a fallback; location rounded to about 1 km and asked for only when Live is picked, or type a city instead) and Seasons.
- Seasons: spring blossom petals, summer butterflies and fireflies, autumn leaves, winter snow; Auto follows the calendar (with a southern hemisphere switch) or you pick one.
- Toys: a Christmas tree to decorate with 14 ornaments (pick it up and stand it on a window), snowmen to dress with 21 items, the yeti and a raccoon tree thief who visit, snowball fights in turns, campfire that melts the drift, window lights, snowballs and snowman, plough, bury-and-dig-out, frost to scrape, Santa's sleigh, stockings under the notch, 24 advent surprises, New Year fireworks, seasonal folder icons.
- Screen saver and wallpapers: 12 painted season scenes at 5440 × 3072.
- Polite: no account, no analytics, pauses when hidden or asleep, 30 fps on battery and in Low Power Mode, slower with Reduce Motion, per-display and per-app switches, and a switch that keeps the snow out of screenshots and screen sharing.
- Since 1.3: fog and thunder (Live brings them with the forecast), five weather presets (Quiet night, Blizzard, Spring rain, Summer storm, Golden autumn), snowfall up to Whiteout.
- A fox companion (1.4 and later): a drawn fox lives on the desktop all year, on the screen bottom, the Dock and window tops; he naps while you type, plays in the snow, has seasonal moods, can be picked up, stroked and thrown, and comes in nine coats (Ember, gold, scarlet, sky, leaf, plum, coral, lagoon, frost) with one to nine tails.
- Working around you (1.3): a focus timer (25 minutes clear, a 5-minute flurry), snow only when you step away, keep the front window clear, a Focus filter that rests the snow, Shortcuts and Siri actions, skydrift:// links, and 11 keyboard shortcuts you can change.
"""

FACTS = """
## Quick facts

- Name: SkyDrift
- Maker: Inertia Projects (business@inertiaprojects.info)
- Platform: macOS 14 Sonoma or later; menu bar app, no Dock icon
- Price: Personal $9.99 one-time for 2 Macs; Family Pack $19.99 one-time for up to 6 Macs; all future updates included; refunds within 3 days for any reason; no subscription, no trial
- Where to get it: https://skydriftmac.app (direct download, signed and notarised by Apple); not on the Mac App Store
- Permissions: none for snow, rain or seasons; location only if you pick Live weather
"""

LLMS_SECTIONS = [
    ("Features", ["features", "snow-on-mac-windows-and-dock", "live-weather-desktop", "rain-on-mac-screen", "no-permissions",
                  "pauses-during-calls", "cozy-desktop-toys", "multiple-displays-and-notch", "screen-saver-and-wallpapers", "family-pack"]),
    ("Seasons", ["seasons", "cherry-blossom-on-mac", "autumn-leaves-on-mac", "snow-when-it-snows-outside"]),
    ("Guides and comparisons", ["how-to-make-it-snow-on-mac", "best-snow-apps-for-mac-2026", "alternatives", "alternatives/cozymac",
                                "alternatives/weatherling", "alternatives/snowwall", "alternatives/wonderfall", "alternatives/snow-focus"]),
]
