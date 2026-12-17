# CozyMac (cozymac.app) profile, as of 17 December 2026

Method note for the report writer. Three evidence grades are used below:
- **Observed**: I fetched the live page, script, video file or app download on 17 Dec 2026 and read or viewed it myself (demo clips were downloaded and viewed as frame contact sheets; the public `CozyMac.dmg` was unpacked and its text strings read, the app was not run).
- **Second-hand**: a third-party page or a search-result snippet says so.
- **Carried over**: taken from the internal file `docs/research/Mac snow app competitor deep dive.md` (13 Dec 2026) and not re-verified, because the host was unreachable from this session.

Hosts blocked by this session's network settings: instagram.com, tiktok.com (not attempted after Instagram failed), trustmrr.com, starterstory.com, neewp.com, getwonderfall.com, art.koiscribe.com. The vidIQ social tools were **not** used: every vidIQ read call costs 5 credits and the tool requires the owner's approval of a quoted total first. As a result the social section is the weakest part of these notes and is mostly carried over.

## 1. Full feature list and what was added recently

### Takeaway
CozyMac is a toy box, not a snow simulator: about 20 named toys and effects on Mac (Santa, bury-and-plough, freeze, fireplace, light show, folder skins, snowman, snowball fights, yeti, fox, cable car, sled run, snow globe, tree), ten weather scenes tied to a city forecast, and ten 4K wallpapers. It ships very fast (build 43, version 0.1.42, on 10 Dec 2026, about five weeks after founding) but publishes no changelog.

### Cited Findings
**Advertised on the landing page (observed 17 Dec 2026)**
- Hero line: "Make it snow on your desktop." Sub-line: "Snow piles up on your windows, Santa flies by, and your desktop follows the weather in your city." — [cozymac.app](https://cozymac.app/)
- "New this winter" block, five menu-bar toys, each with its menu path: **Call Santa** (sleigh crosses the sky, drops a clickable present on a window; also appears on his own), **Bury my desktop in snow** (snow covers Dock, icons and windows, then "a big snowplough digs you back out"), **Freeze the screen** (ices over "like a car windshield", scrape with pointer or double-click to thaw), **Light the fireplace** ("Flames, rising embers and a soft crackle. The warmth slowly melts the snow piled on your windows"), **Christmas light show** (fairy lights along window tops; "Play music and they flash to the beat"). — [cozymac.app](https://cozymac.app/)
- **Christmas folders**: six desktop-folder designs (Snowy, Gift-wrapped, Gingerbread, Frosted ice, Christmas sweater, Snowy cabin); "One click dresses them up. One click puts them back." — [cozymac.app](https://cozymac.app/)
- **"Real snow physics"** block: settled snow rides along on a slow window drag, a shake makes the drift "tumble onto whatever is below"; hold Option and sweep through a drift to roll a ball, stack three for a snowman with "a hat, a scarf and a little chime"; a "tiny snowcat clears your Dock, then the bottom of your screen. It does nothing useful. That's the point." — [cozymac.app](https://cozymac.app/)
- **Weather**: ten scenes (Snow, Rain, Storm, Leaves, Petals, Fireflies, Meteors, Mist, Cloud, Clear) that follow a chosen city or approximate location; a "forecast dial previews the next 24 hours". — [cozymac.app](https://cozymac.app/)
- **Wallpapers**: "Ten 4K scenes, including three new winter nights" (Cabin Light, The Lantern Path, Aurora on the Lake marked New; Christmas Eve, The Snowbound Bookshop, By the Christmas Fire, Christmas Eve in the Valley, Rain on the Glasshouse, Breakfast on the Coast, One More Record). — [cozymac.app](https://cozymac.app/)
- Pricing-block feature bullets: snow that piles up on "windows, folders and Dock"; Call Santa, bury, freeze; fireplace, light show and "a tree to decorate"; "Snowman, snowplough, snowballs and a snow globe"; ten weather scenes; 4K wallpapers; macOS 14+ or Windows 10/11. — [cozymac.app](https://cozymac.app/)
- Structured-data feature list adds items the visible page barely shows: "Snow globe, sound effects and toy physics", "Christmas tree, snowman, sled run, cable car and snowplough", "Fox, cabin, lantern and bird feeder". — [cozymac.app](https://cozymac.app/) (JSON-LD in page source)
- Settings and behaviour stated in the FAQ: click-through transparent layer; option to put weather behind windows; intensity control; off switch in menu bar; "Low Power Mode and Reduce Motion make it calmer automatically." — [cozymac.app](https://cozymac.app/)
- Windows build is reduced: snow on windows and taskbar, wallpapers, a Christmas tree, the snowplough, "snowmen with a yeti who comes for them". "Santa, the fireplace, the other toys and the weather scenes are Mac-only for now." — [cozymac.app](https://cozymac.app/)

**Found inside the app download but not (or barely) advertised (observed in strings of the 10 Dec build)**
- Menu and help strings: "Snowman snowball fight" ("Two snowmen build themselves on your Dock and fight it out. Just watch. (Control-flick a snowball to join in.)"), "Throw a snowball", "Surprise yeti visits", "Set up cable car" / "Remove cable car" ("Right-click for cable car options"), "Clear loose snowballs", "Click to wake or settle the fox", a snowman outfit setting ("Every snowman on your desktop wears this"), and "morning notes" delivered as notifications. — [CozyMac.dmg](https://cozymac.app/CozyMac.dmg)
- Bundled assets: 23 sound files (bells, chime, three snow crunches, globe, jingle, plop, splat, thud, six "ting" notes, whoosh, whumpf, wind, rumble) plus two "WelcomeSounds" (arrive, touch); a fox with four sprite states; about 40 language folders (de, fr, es, it, ja, ko, zh variants, ru, uk, pl, nl, etc.). — [CozyMac.dmg](https://cozymac.app/CozyMac.dmg)

**Release tempo (observed)**
- Sparkle update feed lists one item: "CozyMac 0.1.42", build 43, dated Thu 10 Dec 2026 21:53 UTC, minimum macOS 14.0. — [appcast.xml](https://cozymac.app/appcast.xml)
- Both installers on the server were last modified Fri 11 Dec 2026 (Mac disk image 50.3 MB; Windows installer 90.4 MB). — [CozyMac.dmg](https://cozymac.app/CozyMac.dmg); [CozyMac-Setup.exe](https://cozymac.app/CozyMac-Setup.exe)
- Demo clip file dates show the order features reached the page: shake, snowman and plough clips dated 15 Nov 2026; the five "New this winter" toy clips dated 22 Nov 2026; the current hero film dated 27 Nov 2026. — [hero2.mp4](https://cozymac.app/media/film/hero2.mp4); [santa.mp4](https://cozymac.app/media/toys/santa.mp4); [shake.mp4](https://cozymac.app/media/film/shake.mp4)
- No changelog, release notes, blog or updates page exists: `/changelog`, `/blog`, `/updates`, `/releases` all returned 404 on 17 Dec 2026. The sitemap lists only the home page (lastmod 2026-11-18). — [sitemap.xml](https://cozymac.app/sitemap.xml)

### Inferences
- Build number 43 against a November 2026 founding date implies roughly one build a day; the version string still starts 0.1, so the maker treats it as pre-1.0.
- Timeline inferred from file dates: core snow loop by mid-November, the five headline toys on 22 November (one day before the first 1.6M reel on 23 Nov, per the carried-over data), Windows port and three new wallpapers later. The deeper toys (yeti, snowball fight, cable car, fox, sled run, snow globe) are in the app but have no clip on the page, so they are either newer than the page or judged less sellable.
- Missing on the page, versus rivals in the internal file: no snow sliders (only "intensity"), no icicles, no per-app exclusion, no multi-display statement, no Shortcuts, no screensaver, no hide-from-screen-share statement, no published CPU or memory figures.

### Gaps
- No dated list of what was added when; the maker publishes none. Only the latest build is in the update feed.
- The app was not run, so toy behaviour beyond the clips, the settings window layout, and the number of intensity steps are unknown.
- Whether the snow globe, sled run, bird feeder and cabin are separate toys or parts of one "winter details" set could not be determined from strings alone.

## 2. Price, licence, trial, refund, payment, distribution

### Takeaway
$9.99 once, one computer (Mac or PC), key by email, Stripe checkout, direct download only. No trial, no free tier, no stated refund policy, no privacy or terms page, no bundle or discount on the page.

### Cited Findings
- "$9.99. Once." "One computer · Mac or PC". "No subscription, no account. Your key arrives by email and the snow starts falling." (observed 17 Dec 2026) — [cozymac.app](https://cozymac.app/)
- "One purchase activates one computer, Mac or PC." — [cozymac.app](https://cozymac.app/)
- Payment is a Stripe payment link (`buy.stripe.com/...`); the buy button first asks CozyMac's own licence service for a Stripe Checkout session "that can send one 'finish your order' email if the buyer leaves", with the plain payment link as fallback after 4 seconds. — [site.js](https://cozymac.app/site.js)
- Distribution is direct: `CozyMac.dmg` and `CozyMac-Setup.exe` are freely downloadable from the site; the key unlocks the app in Settings → License. No Mac App Store or Setapp link on the page. — [cozymac.app](https://cozymac.app/)
- Mac app is "signed and notarized by Apple". The Windows installer is not signed for SmartScreen: the page tells buyers to click "More info → Run anyway". — [cozymac.app](https://cozymac.app/)
- No refund, terms or privacy pages: `/refund`, `/refunds`, `/terms`, `/privacy`, `/support`, `/license` all returned 404 on 17 Dec 2026, and the page footer links only to in-page anchors. — [cozymac.app](https://cozymac.app/)
- A rival's guide (updated 11 Dec 2026) also lists CozyMac's refund as "Not stated", no free version, no trial, one key per computer. (second-hand, competitor source) — [DreamyMac guide](https://dreamymac.com/guides/cozymac-app/)
- Competitor comparison pages put KoiArt at $9 for one computer or $15 for five, against CozyMac's $9.99 for one. (second-hand, search snippet) — [KoiArt round-up](https://koiart.app/blog/best-snow-apps-for-mac)
- Mobile buyers are routed to a `/phone` page with five steps (buy on phone, key arrives by email, download on laptop, paste key) and a "Send link" form that emails the link "now and one reminder tomorrow". — [cozymac.app/phone](https://cozymac.app/phone); [site.js](https://cozymac.app/site.js)

### Inferences
- Because the installer is a free download and the key is pasted afterwards, there may be some unlicensed preview state inside the app; the page does not say so and I did not run it. Treat "no trial" as "no trial advertised".
- The phone-first purchase flow, the email reminder and the abandoned-checkout email show the maker has learned that most traffic arrives on phones from Instagram and cannot install; this is a conversion asset SkyDrift should match.
- CozyMac's terms remain the least generous in the category at the top price: one machine, no stated refund, no self-service deactivation or transfer mentioned.

### Gaps
- Actual refund practice (the maker may refund on request by email) is unknown; no support address is shown on the page.
- Whether a key can be moved to a new computer is not stated anywhere I could read.
- No coupon, bundle, gift or multi-seat option was found; I cannot rule out codes handed out in DMs or comments.

## 3. Demo videos, page order, and how polished each feature looks

### Takeaway
The page leads with an 18-second muted autoplay loop that opens on the screen buried in snow with a red snowcat tunnelling through it, then runs window snow, tree, shake, snowball and Santa. All footage is real screen recording. The look is illustrated and cartoon-like: charming sprites, but flat white snow caps and dot flakes, a crude sprite fire, and very short, low-bitrate physics clips.

### Cited Findings
**Page order (observed 17 Dec 2026)** — [cozymac.app](https://cozymac.app/)
1. Nav (New toys, Snow, Weather, Wallpapers, FAQ, Get CozyMac).
2. Hero: headline, Mac / Windows PC toggle, buy button, "★★★★★ Loved by 200,000+ people", phone "Send link" form, "One-time purchase · No subscription · Mac & Windows".
3. Hero film with the caption "Real CozyMac footage, recorded on a Mac."
4. Three testimonials with handles (@Amyperez8, @Cesarzavalza, @James73).
5. "New this winter": Santa, Bury, Freeze, Fireplace, Light show (five looping clips; "Every clip here is the real app, recorded on a Mac. No mockups.").
6. Christmas folders (six icon images).
7. "Real snow physics": shake, snowman, snowplough (three clips).
8. Weather (ten scene cards), then wallpapers (ten, with lightbox).
9. Pricing block, FAQ (eight questions), footer. A floating buy button appears after the hero scrolls away.

**Clips (downloaded and viewed as frames, 17 Dec 2026)**

| Clip | Length, size | What it shows, in order | Polish notes (my observation) |
|---|---|---|---|
| [hero2.mp4](https://cozymac.app/media/film/hero2.mp4) | 17.9 s, 1512×978, 30 fps, 3.3 MB, no sound | Screen fully buried in grey-white snow, red snowcat plough cutting a horizontal tunnel that reveals a Spotify "Christmas Hits" window; snow-capped Spotify and Finder windows on a dark pine-forest wallpaper with the plough riding the window top; a lump of snow falling between windows; a decorated Christmas tree standing on a window; window shaken (motion-blurred frame) and tree thrown to the next window; a snowball rolling on a window top; Santa's sleigh and reindeer crossing the sky and dropping a present; ends buried again, so it loops into frame one | Strong opening frame (moving plough in frame one), clean loop. Snow on windows is a thin, flat white cap with a slightly lumpy outline; falling flakes are small dots. Buried-screen snow is a flat fog-like fill with a scalloped edge. |
| [santa.mp4](https://cozymac.app/media/toys/santa.mp4) | 10.5 s, 1280×800 | Sleigh with reindeer flies left to right past a large painted moon, a small red present lands on top of a Finder window | Sprite is detailed and reads well; the painted wallpaper does much of the work. |
| [bury.mp4](https://cozymac.app/media/toys/bury.mp4) | 11.8 s | Snow rises from the bottom, screen goes almost pure white, red plough cuts a strip back to the window | White-out phase is two near-blank frames; payoff is the plough. |
| [frost.mp4](https://cozymac.app/media/toys/frost.mp4) | 10.5 s | Frosted, blurred screen with ice-crystal corners; pointer scrapes dark curved clear tracks; then fully thawed | The best-looking effect on the page: blur plus crystal texture looks close to real glass frost, and the scrape is a clear interaction. |
| [fire.mp4](https://cozymac.app/media/toys/fire.mp4) | 8.0 s | A log fire sprite at the bottom of the desktop under a window; three snowballs on the ground | Weakest visual: flat cartoon flames, no glow cast on the windows or snow, looks pasted on. |
| [lights.mp4](https://cozymac.app/media/toys/lights.mp4) | 7.0 s | Close-up of coloured bulbs along a window's title bar, twinkling | Small bulbs, subtle; shown zoomed in to be visible. |
| [shake.mp4](https://cozymac.app/media/film/shake.mp4) | 3.1 s, 1280×720, 0.3 MB | Snow chunks break off a Finder window top; a snowman stands on the neighbouring window | Very short, heavily compressed. Snow breaks into about 20 white specks. |
| [snowman.mp4](https://cozymac.app/media/film/snowman.mp4) | 1.7 s, 0.13 MB | Pointer pushes one snowball onto another beside a tree | Under two seconds; hard to follow. |
| [plough.mp4](https://cozymac.app/media/film/plough.mp4) | 2.7 s, 0.2 MB | Red snowcat drives along the bottom of the screen pushing snow, over a painted snowy-porch wallpaper | Sprite is appealing; clip is tiny. |

- All clips are muted with no audio track mentioned on the page; the "soft crackle", chimes and other sound effects are never heard on the site. — [cozymac.app](https://cozymac.app/)
- Clips play only while on screen (lazy-loaded), and the page has a "snow globe" interaction that shakes snow over the web page itself. — [site.js](https://cozymac.app/site.js)

**How the page sells (observed in page scripts)**
- Per-source and per-reel attribution: the visitor script records source (instagram, facebook, tiktok, youtube, google, x, email) and, for Instagram, a per-reel id from `utm_content`; it also records device, time zone and language. — [visitors.js](https://cozymac.app/visitors.js)
- A hero-headline A/B test is wired through to Stripe ("so sales count per headline"). — [site.js](https://cozymac.app/site.js)
- A Meta Pixel script and DataFast analytics are loaded. — [cozymac.app](https://cozymac.app/)
- Windows visitors get a rewritten page stating which toys are Mac-only "next to the buy button". — [windows.js](https://cozymac.app/windows.js)
- No social links, no maker name, no support email, no press quotes anywhere on the page. — [cozymac.app](https://cozymac.app/)

### Inferences
- What CozyMac has polished: the sprite art (snowcat, Santa, tree, folders), the frost effect, the wallpapers, the loop structure of the hero, and above all the funnel (phone flow, reminders, attribution, headline test).
- What is visibly weak and beatable on render quality: the snow itself (flat caps, dot flakes, no depth, no lighting, no drift shape), the fire (no light interaction), the white-out of "bury", and the tiny physics clips. A product with photographic snow and soft lighting would look clearly different in a side-by-side.
- The hero uses a Spotify window showing a Mariah Carey playlist; the "Christmas music playing" context is part of the mood being sold even though the clip is silent.
- The Meta Pixel suggests retargeting or paid tests are at least prepared, which sits oddly with the founder's "$0 on ads" claim (carried over); presence of a pixel does not prove ad spend.

### Gaps
- I saw frames, not full-motion playback, so smoothness, frame pacing and physics feel are not judged.
- The headline variants being tested were not present in the HTML served to me; only the plumbing is visible.

## 4. Permissions

### Takeaway
The website lists no permissions at all. The app declares only Location (optional, for weather) and Desktop-folder access (so snow can sit on desktop folders); there is no Accessibility code in the build. The binary does reference ScreenCaptureKit with audio capture, which most likely powers the music-reactive light show and would trigger the macOS Screen & System Audio Recording prompt.

### Cited Findings
- Site statements: "Window positions never leave your Mac." and "CozyMac sends rounded coordinates to MET Norway and, where supported, the US National Weather Service." No mention of Accessibility or Screen Recording. (observed 17 Dec 2026) — [cozymac.app](https://cozymac.app/)
- App Info.plist usage strings (build 43): Location, "Show weather in your area."; Desktop folder, "CozyMac reads which items are on your desktop so snow can settle on top of your folders. Nothing is opened or uploaded." No other usage-description keys found. — [CozyMac.dmg](https://cozymac.app/CozyMac.dmg)
- Binary strings include `CGWindowListCopyWindowInfo` (window positions without Accessibility), and no `AXIsProcessTrusted` or other Accessibility-trust calls were found. — [CozyMac.dmg](https://cozymac.app/CozyMac.dmg)
- Binary strings also include `SCStream`, `SCShareableContent` and `setCapturesAudio:` (ScreenCaptureKit). — [CozyMac.dmg](https://cozymac.app/CozyMac.dmg)
- Notifications are requested for "morning notes" ("Allow CozyMac notifications in System Settings for the morning notes."). — [CozyMac.dmg](https://cozymac.app/CozyMac.dmg)
- Bundle identifier is `studio.rainroom.mac`; updates use Sparkle 2.10.1; the app calls `api.met.no` and `api.weather.gov` and its own Railway-hosted service. Rendering-related symbols present: MTKView (Metal), SpriteKit, CAEmitterLayer, WKWebView, AVAudioEngine. — [CozyMac.dmg](https://cozymac.app/CozyMac.dmg)
- A rival's guide notes CozyMac's page does not list permissions. (second-hand) — [DreamyMac guide](https://dreamymac.com/guides/cozymac-app/)

### Inferences
- Likely no Accessibility prompt: window and Dock snow appear to be done from window-list data alone. This matches SkyDrift's own rule (window positions via `CGWindowListCopyWindowInfo`, no Screen Recording).
- The ScreenCaptureKit audio symbols are best explained by the light show that "flashes to the beat" of whatever music is playing; capturing system audio requires the Screen & System Audio Recording permission. If so, CozyMac asks for a screen-recording-class permission for one toy and says nothing about it on its site. This is an inference from symbol names, not an observed prompt. SkyDrift can state "never asks for Screen Recording" as a contrast only after someone confirms the prompt on a real Mac.
- Mixed rendering stack (Metal plus SpriteKit plus emitter layers plus web views) suggests toys were added quickly with whatever was fastest, not one tuned renderer.

### Gaps
- No runtime test: which prompts actually appear, and when, is unverified.
- Performance (CPU, GPU, memory, battery) is not stated by the maker and was not measured.

## 5. Social accounts and content performance

### Takeaway
I could not read any CozyMac social account directly on 17 Dec 2026 (hosts blocked; paid vidIQ reads not authorised), so nothing new was verified here. The only social data is carried over from 13 Dec: an Instagram account of about 1.9K followers whose reach comes from a few "POV: Apple cooked with new Christmas Mac update" reels showing the snowplough or snowman, with comment-keyword calls to action.

### Cited Findings
- The landing page links to no social account at all. (observed 17 Dec 2026) — [cozymac.app](https://cozymac.app/)
- The site's own visitor script names the channels it expects traffic from: Instagram (with per-reel tracking), Facebook, TikTok, YouTube, Google, X and email; Instagram is the only one with per-post attribution. (observed) — [visitors.js](https://cozymac.app/visitors.js)
- An aggregator lists the founder-tagged acquisition channels as "instagram · tiktok". (second-hand, search snippet, page unreachable) — [neewp](https://neewp.com/en/product/growth-tm-cozymac)
- Carried over from the 13 Dec internal file (public counts read by a video index on 13 Dec 2026, clip contents from machine summaries, nobody watched them): Instagram about 1.9K followers; top reels 1.6M plays (posted 23 Nov), 1.2M (7 Dec), 249K, 230K, 202K, 153K. — [1.6M reel](https://www.instagram.com/reel/DgEXg27xTtB); [1.2M reel](https://www.instagram.com/reel/Dgp5Djixujb); [249K reel](https://www.instagram.com/reel/DgNbhMfKyX4); [202K reel](https://www.instagram.com/reel/Dg2ZBPDx4-T/)
- Carried over: top reels use on-screen text of the form "POV: Apple cooked with new Christmas Mac update" over a snowplough or snowman, with captions telling viewers to comment a keyword ("Christmas", "cozy", "santa") to get the link. — [1.6M reel](https://www.instagram.com/reel/DgEXg27xTtB); [1.2M reel](https://www.instagram.com/reel/Dgp5Djixujb)
- Carried over: posting volume was 12 reels in three days (11 to 13 Dec 2026), eleven of them at 1.5K to 3.6K plays and one at 202.4K. — [202K reel](https://www.instagram.com/reel/Dg2ZBPDx4-T/)
- Carried over (founder's claim in a for-sale listing): "7M+ views", three reels over 1M, six over 100K, about 770 paid sales in four weeks, $0 on ads. — [TrustMRR](https://trustmrr.com/startup/cozymac)
- Web search on 17 Dec 2026 found no CozyMac YouTube channel, X account, Threads account, TikTok handle, Reddit post or Product Hunt listing. — [cozymac.app](https://cozymac.app/) (absence of links on the site; search results returned only competitor and aggregator pages)

### Inferences
- The features that carry CozyMac's best-performing content are the snowplough and the snowman, framed as a fake Apple update; Santa appears as a comment keyword. This matches the hero film, which also opens on the plough.
- Hit rate of roughly one breakout in twelve posts (carried over) means results come from volume and repetition of one hook, not from account size.
- The comment-keyword call to action implies automated DMs carrying a tracked link, which fits the per-reel `utm_content` tracking seen in the site script.

### Gaps
- Not obtained on 17 Dec 2026: the Instagram handle and current follower count; any TikTok handle, followers, or video stats; like, comment, share and save counts; clip lengths; sounds used; shooting format (screen recording versus over-the-shoulder); posting frequency after 13 Dec; whether a YouTube or X account exists.
- To fill this, the owner needs to approve vidIQ read credits (5 per call). A sufficient pass is about 9 to 12 calls, 45 to 60 credits: Instagram profile (1), reels pages (2 to 3), outlier search by handle (1), TikTok profile and videos (2), comments on two or three top posts (2 to 3), one YouTube search (1). Alternatively allow instagram.com and tiktok.com in the session network settings.
- Clip descriptions carried over are machine summaries with known slips; none was watched.

## 6. What users say

### Takeaway
There is still no independent user feedback on CozyMac on the open web: no Reddit, Product Hunt, Hacker News or forum threads surfaced. The only user voices are three short five-star quotes on CozyMac's own page.

### Cited Findings
- On-page testimonials (observed 17 Dec 2026): "I love it! It somehow made me more productive." (@Amyperez8); "What a great product. It's so beautiful." (@Cesarzavalza); "This product shows how much effort was put into it. Christmas vibes are on!" (@James73). No link to the original posts. — [cozymac.app](https://cozymac.app/)
- "Loved by 200,000+ people" is shown twice on the page. — [cozymac.app](https://cozymac.app/)
- A competitor's guide (updated 11 Dec 2026) says it found only the short positive quotes on CozyMac's own site, "no long independent review", calls it "a young app", and reports an automated checker rating cozymac.app as very likely legitimate. (second-hand, competitor source) — [DreamyMac guide](https://dreamymac.com/guides/cozymac-app/)
- Search-interest signal: rivals now publish "CozyMac alternative" and "Is CozyMac safe / free / on Windows" pages, and warn about lookalikes (cozymac.com sells MacBook cases; an Etsy "Cozy Mac Desktop App Bundle" exists). (second-hand) — [DreamyMac guide](https://dreamymac.com/guides/cozymac-app/); [Etsy listing](https://www.etsy.com/listing/4633717452/cozy-mac-desktop-app-bundle-snow-rain)
- Two searches on 17 Dec 2026 for CozyMac with Reddit, Product Hunt and review terms returned no CozyMac threads, only other snow apps. — [Product Hunt result for another app](https://www.producthunt.com/products/let-it-snow-desktop-macos)

### Inferences
- The questions buyers type into search (safe? free? Windows? refund?) are the trust gaps CozyMac leaves open: no maker name, no refund policy, no trial, no privacy page. A rival that answers all four on its own page takes the doubt away.
- The 200,000 figure cannot be buyers (see section 7); it may be meant as viewers who liked reels, but the page does not say.

### Gaps
- Comments under the reels are the one large body of user reaction and were not readable in this session.
- No complaints, feature requests or bug reports were found, which reflects lack of access, not lack of complaints.

## 7. Who makes it, and sales numbers

### Takeaway
The site names no maker. A revenue-listing site names an individual founder and shows Stripe-verified revenue in the $7K to $8.7K range for a 30-day window, which at $9.99 is roughly 700 to 870 sales; the business has been listed for sale at $25,000 and, by a later snippet, $35,000.

### Cited Findings
- No company, person, address or contact appears on cozymac.app; the publisher in structured data is just "CozyMac". (observed 17 Dec 2026) — [cozymac.app](https://cozymac.app/)
- The app's bundle identifier is `studio.rainroom.mac`, pointing to a studio name "Rain Room" not mentioned on the site. (observed) — [CozyMac.dmg](https://cozymac.app/CozyMac.dmg)
- TrustMRR lists the founder as Sukhmanpreet Singh and the founding year as 2026; a second aggregator shows only "Indie Founder". (second-hand, search snippet 17 Dec 2026; page unreachable) — [TrustMRR](https://trustmrr.com/startup/cozymac)
- Carried over from the 13 Dec internal file: $8,222 all-time revenue ($8,202 in the last 30 days), no subscriptions, Stripe-verified; founded November 2026; asking price $25,000. — [TrustMRR](https://trustmrr.com/startup/cozymac)
- Search snippets on 17 Dec 2026 show different snapshots: TrustMRR page title "CozyMac revenue: $7,256 in the last 30 days" with a 95% profit margin and a $35,000 asking price (snippet described as last updated 8 Dec 2026); aggregator snapshots of $8,082 and $8,515 for 30 days; a trending list showing $8.7K and "For sale at $25K". These conflict and none could be opened. — [TrustMRR](https://trustmrr.com/startup/cozymac); [neewp snapshot 1](https://neewp.com/en/product/growth-tm-cozymac); [neewp snapshot 2](https://neewp.com/en/product/trustmrr-cozymac); [xquik list](https://xquik.com/en/trustmrr)
- "Loved by 200,000+ people" is the only number on CozyMac's own page. — [cozymac.app](https://cozymac.app/)

### Inferences
- At $9.99 before Stripe fees, $7,256 to $8,700 in 30 days is about 730 to 870 orders, consistent with the founder's carried-over "about 770 paid sales in 4 weeks". "200,000+ people" overstates buyers by more than two orders of magnitude.
- If the $7,256 figure is the more recent rolling 30-day number, the trailing window is shrinking as the big late-November days roll out of it, i.e. daily sales in December are below the November peak. The snapshot dates are uncertain, so this is a hypothesis.
- A for-sale listing within about five weeks of founding, with the asking price possibly raised from $25K to $35K, suggests the founder views this as a seasonal asset to flip. For SkyDrift this means CozyMac may change hands or go unmaintained after the season.

### Gaps
- Current all-time revenue, the true asking price and their dates need a direct read of trustmrr.com (blocked here).
- Download counts, refund rate, Mac versus Windows split and country split are unpublished.
- The founder name rests on one listing site and was not corroborated.
