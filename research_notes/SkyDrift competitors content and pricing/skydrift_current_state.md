# SkyDrift: current state of the product, pricing, site and marketing (repo audit, 17 Dec 2026)

Method: read from the local checkout `/home/user/xmas-mac` (branch `claude/ecstatic-johnson-lr1lq4`, HEAD `67e7c83`, 15 Dec 2026). Sources are repo paths, with line numbers for prices. Nothing was built or run. The live site could not be fetched (see Gaps in the last section), so "the site" below means the `site/` folder that Cloudflare publishes on every push.

## 1. Prices, pricing structure, licensing and payment

### Takeaway
SkyDrift sells two one-time licences through Dodo Payments: Personal at $9.99 for 2 Macs and Family Pack at $29.99 for up to 6 Macs, both shown as "50% off" against struck-through $19.99 and $59.99 that the repo's own plan says were never charged. There is no trial, no free tier and no refund policy stated anywhere.

### Cited Findings
- Personal: **$9.99 one-time, 2 Macs**, shown against a struck-through $19.99. Family Pack: **$29.99 one-time, up to 6 Macs**, shown against a struck-through $59.99. Owner decision dated 14 Dec 2026. — [PRODUCT.md:54-57](PRODUCT.md), [docs/RELEASE_PLAN.md:13](docs/RELEASE_PLAN.md)
- Home page hero "receipt": `<s>$19.99</s>$9.99`, "Paid once, yours to keep", lines "Subscription: None", "Account or sign-up: None", "All future updates". In December the receipt is tagged "Personal · 2 Macs · Christmas sale". — [site/index.html:183-193](site/index.html)
- Home page pricing section is a seat picker (2 Macs / up to 6): Personal `<s>$19.99</s>$9.99`, "For 2 Macs. That's $5.00 a Mac, paid once."; Family `<s>$59.99</s>$29.99`, "For every Mac at home. That's $5.00 a Mac, paid once." — [site/index.html:366-367](site/index.html), [site/assets/site.js:127-128](site/assets/site.js)
- Sale pop-up on every page except Thanks, once per calendar day per visitor, 1.4 s after load: "Christmas and New Year / 50% off everything / SkyDrift is half price for the holidays, on the whole site", listing both plans with the struck prices and a "Get SkyDrift for $9.99" button. It is switched by a constant `ON = true`; there is **no end date or countdown** in the code. — [site/assets/sale.js:1-42](site/assets/sale.js)
- Other price mentions, all consistent at $9.99 / $29.99: [site/download.html:42](site/download.html), [site/thanks.html:43](site/thanks.html), [site/family-pack/index.html:6-7,191-213](site/family-pack/index.html), [site/features/index.html:129,145,208](site/features/index.html), [site/llms.txt:3,24](site/llms.txt), meta description [site/index.html:7,14](site/index.html).
- Trial: **none**. "Trial: None (CozyMac has none either). Buy, then download and activate." The Family Pack page tells buyers "There's no free trial, so check that the Macs you're buying for are on Sonoma or later first." The SnowWall comparison page lists "SkyDrift has no free trial" as a reason to pick SnowWall. — [docs/RELEASE_PLAN.md:14](docs/RELEASE_PLAN.md), [site/family-pack/index.html:205](site/family-pack/index.html), [scripts/site/pages_compare.py:162](scripts/site/pages_compare.py)
- Refunds: "None for now, and no refund wording on the site (owner, 14 Dec 2026)." The plan notes Dodo, as merchant of record, may still require a refund policy and can refund on its own terms. Terms page has no refund text. PRODUCT.md lists refund policy as "Undecided". — [docs/RELEASE_PLAN.md:18](docs/RELEASE_PLAN.md), [PRODUCT.md:59](PRODUCT.md), [site/terms.html](site/terms.html)
- Updates: "All future updates are included at no extra cost"; the plan says a paid 2.0 "is off the table unless the Terms change first". — [site/terms.html](site/terms.html), [docs/RELEASE_PLAN.md:202-203](docs/RELEASE_PLAN.md)
- Payment provider: **Dodo Payments** (merchant of record; business "Inertia Projects"; card statement "DODOPAY_SKYDRIFT"). Live checkout links on the site: `checkout.dodopayments.com/buy/pdt_0Nu3uEIG4IaBDBlscnsF0` (2 Macs) and `.../pdt_0Nu3uEEN53MWUJ5Qkht3J` (Family), returning to `/thanks`. — [docs/RELEASE_PLAN.md:102-133](docs/RELEASE_PLAN.md), [site/assets/sale.js:8-9](site/assets/sale.js)
- Macs per key in code: `personal` = 2, `family` = 6; Dodo enforces the count on activation. Key is re-checked weekly; a Mac that cannot reach Dodo keeps working 30 days. A seat is freed with Settings > Licence > "Deactivate this Mac". Terms forbid sharing the key outside the household. — [Sources/CozyKit/Licence.swift:16-21,78-80](Sources/CozyKit/Licence.swift), [Sources/CozyApp/System/LicenceManager.swift:7-8](Sources/CozyApp/System/LicenceManager.swift), [Sources/CozyApp/UI/LicenceViews.swift:58,119-121](Sources/CozyApp/UI/LicenceViews.swift), [site/terms.html](site/terms.html)
- Key delivery: shown on the Dodo page right after paying, not emailed (commit `21a3616` "The licence key is shown after paying, not emailed"). Lost keys are resent by writing to the support address. — [site/thanks.html:36](site/thanks.html), [site/download.html](site/download.html)
- The repo's own plan flags the strike-through as a legal risk: under the EU Omnibus Directive, UK rules and US FTC guidance a "was" price must be a real earlier price; "Showing $19.99 that was never charged risks complaints and payment disputes." Suggested safe forms: label it a launch offer and really move to $19.99 on a set date, or compare per-Mac without a strike-through. — [docs/RELEASE_PLAN.md:27-36](docs/RELEASE_PLAN.md)
- Competitor price context already in the repo's research: paid core is "$7.99 to $9.99 one-time"; CozyMac $9.99 for 1 computer, no trial, no refund stated; Snowbank $4.99 for 3 Macs with 30-day refund; Deskora $9.99 for 2 Macs, 14-day refund; KoiArt $9 for 1 or $15 for 5; Snowfall $7.99 for 3 computers with 14-day refund; several rivals offer 14-day refunds. — [docs/research/Mac snow app competitor deep dive.md](docs/research/Mac%20snow%20app%20competitor%20deep%20dive.md)

### Inconsistencies found
- **"Sale" vs owner's instruction.** RELEASE_PLAN says "No 'launch price' wording" and PRODUCT.md says the site does not say "launch price", yet the site now frames the same prices as a "Christmas and New Year, 50% off everything" sale (sale.js, receipt tag). $19.99 and $59.99 have never been the charged price per the plan. — [docs/RELEASE_PLAN.md:13,27-36](docs/RELEASE_PLAN.md), [site/assets/sale.js:23-25](site/assets/sale.js)
- **design/pricing mock-ups differ from the live page**: they say "Launch price, usually $19.99 · Every 1.x update included" and show Family Pack at $29.99 with no strike-through; the live page says "All future updates" and strikes $59.99. Mock-ups link to `dodo.pe/skydrift-2-macs` (test-mode short links). — [design/pricing/index.html:298,313,341,376,507](design/pricing/index.html)
- **Key by email vs shown on screen.** PRODUCT.md:13 ("the key arrives by email"), RELEASE_PLAN.md:119-120 and 252-253 ("your key is in your email"), and a code comment in LicenceViews ("A key on the clipboard from the purchase email") are stale; site and app text say the key is shown after paying. — [PRODUCT.md:13](PRODUCT.md), [docs/RELEASE_PLAN.md:119,252](docs/RELEASE_PLAN.md)
- **PRODUCT.md:57** still lists the test-mode checkout links "(test mode today)"; the site uses live links.
- Per-Mac price is $5.00 on both plans, so the Family Pack carries no volume discount; its only advantage is one key for 6 Macs. — [site/assets/site.js:127-128](site/assets/site.js)

### Inferences
- With rivals at $1.99 to $9.99 and several offering free tiers, trials or 14 to 30 day refunds, SkyDrift's "no trial, no refund wording, pay before download" sits at the strict end of the category; its offsetting term is 2 Macs per $9.99 key.
- The fake-anchor sale has no end date in code, so it will read as permanent unless someone flips `ON`.

### Gaps
- Sales, conversion or revenue figures: none in the repo.
- Whether Dodo's checkout page itself shows any refund terms or tax handling: not in the repo.

## 2. What is free versus paid, and how gating works in code

### Takeaway
Nothing is free. The app does nothing until a valid key is activated; there is no trial timer, demo mode or feature tiering, and both plans unlock the identical app.

### Cited Findings
- "Snow, toys, music and shortcuts start only with an active licence." First launch shows a "Welcome to SkyDrift" window with a key field, Activate, and "Buy a Licence…" (opens `https://skydriftmac.app/#price`). — [docs/RELEASE_PLAN.md:146-148](docs/RELEASE_PLAN.md), [Sources/CozyApp/UI/LicenceViews.swift:15,30-58](Sources/CozyApp/UI/LicenceViews.swift), [Sources/CozyApp/App/AppDelegate.swift:21-44](Sources/CozyApp/App/AppDelegate.swift)
- Activation calls Dodo's public activate endpoint with the Mac's name; validate weekly; 30-day offline grace; a refunded or disabled key fails validation and the app asks for a key again; keys for the maker's other product (FileCaddy) are refused. Record kept in UserDefaults. — [Sources/CozyKit/Licence.swift:76-113](Sources/CozyKit/Licence.swift), [docs/RELEASE_PLAN.md:144-151](docs/RELEASE_PLAN.md)
- The DMG is downloadable by anyone (`/download`, and a public `milan458/skydrift-releases` GitHub repo), but "the DMG needs a licence key, so the public copy gives nothing away". — [docs/RELEASE_PLAN.md:273-279](docs/RELEASE_PLAN.md)
- The only free "try" experiences are on the website: decorative in-page snow that settles on the page's cards, and a "Try a city" box that shows what Live mode would display for a typed city (Open-Meteo lookup). — [site/index.html](site/index.html) (sections "Snow that lands", "Or match the real sky"), [site/assets/snow.js](site/assets/snow.js)

### Inferences
- A visitor cannot see SkyDrift run on their own Mac without paying; the purchase decision rests entirely on the site's videos.

### Gaps
- None material.

## 3. Implemented features (Sources/) versus planned

### Takeaway
The shipped app (1.1.7) is feature-rich: three weather modes, four seasons, snow that settles on windows, Dock, menu bar and screen bottom, about 25 toys and interactions, 12 5K scenes as wallpaper and screen saver, a code-made music box, ten global shortcuts, and a broad set of courtesy behaviours. Two planned items are explicitly not done, and it draws no fog, thunder or lightning.

### Cited Findings
**Weather and seasons**
- Weather picker: Snow, Rain, Live. Live reads MET Norway (Open-Meteo fallback) every 30 minutes, location rounded to about 1 km and requested only when Live is picked, or a typed city. Rain draws streaks and melts piles; near freezing, rain turns to snow. — [README.md](README.md) (Status, step 12), [Sources/CozyKit/Weather.swift](Sources/CozyKit/Weather.swift), [Sources/CozyApp/System/WeatherService.swift](Sources/CozyApp/System/WeatherService.swift), [scripts/site/content.py:154-172](scripts/site/content.py)
- Seasons: winter snow, spring blossom petals, summer butterflies and fireflies, autumn leaves; Auto by calendar with a southern-hemisphere switch, or manual; "Season pictures" toggle (seasonal objects such as tulips, bunny, sunflower, pumpkin, hedgehog: 18 `season_*` pictures). — [Sources/CozyKit/SeasonCalendar.swift](Sources/CozyKit/SeasonCalendar.swift), [Sources/CozyApp/UI/MenuPanel.swift:86-96,302](Sources/CozyApp/UI/MenuPanel.swift), [Sources/CozyApp/Resources/Toys/](Sources/CozyApp/Resources/Toys)
- Intensity slider from light to "Blizzard" (gusts at the top end). — [Sources/CozyApp/UI/MenuPanel.swift:113,368-385](Sources/CozyApp/UI/MenuPanel.swift)
- Does not draw fog, thunder or lightning (stated on the site). — [scripts/site/content.py:154-166](scripts/site/content.py)

**Snow behaviours**
- Falling snow in three depth layers with sway and gusts, Metal-rendered, click-through overlay on every screen and Space. — [README.md](README.md)
- Settles as uneven strips on window tops (only uncovered edges), on the Dock, on the menu bar (1.0 notes), and as a drift along the screen bottom up to 80 pt; rides along with a slowly dragged window; a shake breaks it into clumps that land below. — [README.md](README.md), [Packaging/WhatsNew.json](Packaging/WhatsNew.json)
- 1.1.0: pick up and stack snowballs by hand; pointer brushes snow off window tops and the Dock; Dock snow works on current macOS; in autumn and spring, leaves and petals also settle on window tops and the Dock. 1.1.1 to 1.1.7 (all on 15 Dec) are Dock-width and full-screen fixes. — [Packaging/WhatsNew.json](Packaging/WhatsNew.json)
- Icicles on the menu bar and front window tops while the Mac is idle; snow settles 2.5 times faster meanwhile. — [docs/PLAN.md:164-165](docs/PLAN.md)

**Toys and interactions** (panel tiles and Settings > Toys)
- Panel toggles: Tree (32 twinkling bulbs), Gift, Campfire (real flame clip, glow, embers, melts the drift), Lights (wire of bulbs on window tops), Santa, Stockings (hung under the notch), Surprise (advent, 24 pictures, 1 to 24 Dec), Sound, Music, Show (light show at 116 bpm, not audio-driven), Rink (ice rink with four skaters on the bottom of a Spotify or Music window). — [Sources/CozyApp/UI/MenuPanel.swift:164-222](Sources/CozyApp/UI/MenuPanel.swift), [docs/PLAN.md:155-180](docs/PLAN.md)
- Actions: Build a snowman, Snowball fight (two snowmen, 45 s), Gingerbread man (catch him with three touches), Send the fox (steals a snowman's scarf; a snowball hit makes it drop it), Call Santa (Santa climbs down a rope from the menu bar and leaves a present; also the sleigh flyover), plough, Drive (plough follows the pointer), Bury and dig out (whiteout then a big plough; click or Esc cancels), Frost (scrape with the pointer, thaws in about 40 s), snowman dress-up (scarf colours, hat, holding broom, cocoa or robin). — [Sources/CozyApp/UI/SettingsView.swift:376-399](Sources/CozyApp/UI/SettingsView.swift), [README.md](README.md), [docs/PLAN.md:155-172](docs/PLAN.md)
- Pointer play: Control + flick throws a snowball; Shift + move runs a snowblower; Option + sweep rolls a snowball; drag to stack. — [Sources/CozyApp/UI/SettingsView.swift:404-416](Sources/CozyApp/UI/SettingsView.swift)
- Autumn: the plough becomes a leaf blower (1.0.2). Auto-plough timer ("Plough the bottom"). First run: plough drives across once after 25 s. — [Packaging/WhatsNew.json](Packaging/WhatsNew.json), [Sources/CozyApp/UI/SettingsView.swift:72](Sources/CozyApp/UI/SettingsView.swift)
- Holidays tab: holiday extras toggle, New Year fireworks, Christmas Day Santa, notch snow puff, advent on/off. — [Sources/CozyApp/UI/SettingsView.swift:587-601](Sources/CozyApp/UI/SettingsView.swift)
- Folder dressing: six folder designs (cabin, gift, ginger, ice, snowy, sweater) for Desktop, Documents, Downloads or chosen folders, with automatic restore after the holidays. — [Sources/CozyApp/UI/SettingsView.swift:289-346](Sources/CozyApp/UI/SettingsView.swift), [Sources/CozyApp/Resources/Toys/](Sources/CozyApp/Resources/Toys)

**Scenes, screen saver, music, shortcuts**
- 12 painted scenes (6 winter, 2 each for spring, summer, autumn) at 5440 x 3072, set as wallpaper in one click from Settings > Scenes or the panel; a screen saver (CozySaver target) that pans and crossfades the scenes, installed, updated, started and removed from the app. — [Assets/SaverScenes/](Assets/SaverScenes), [Sources/CozyApp/UI/SettingsView.swift:484-521](Sources/CozyApp/UI/SettingsView.swift), [docs/PLAN.md:178-180](docs/PLAN.md)
- Music: four public-domain carols (Jingle Bells, Deck the Halls, We Wish You, Silent Night) on a music box synthesised in code, shuffled; sound effects toggle and volume. — [Sources/CozyKit/Jingles.swift:172](Sources/CozyKit/Jingles.swift), [Sources/CozyApp/UI/SettingsView.swift:115-129](Sources/CozyApp/UI/SettingsView.swift)
- Ten global shortcuts, Control-Option-Command plus S (Santa), F (fox), D (drive), P (plough), L (lights), B (snowman), G (gingerbread), T (fight), M (music), X (snow), with no Accessibility or Input Monitoring permission. — [Sources/CozyApp/System/HotKeys.swift:8-24](Sources/CozyApp/System/HotKeys.swift)

**Courtesy and settings**
- Settings tabs: General, Displays, Apps, Folders, Toys, Scenes, Holidays, Licence. — [Sources/CozyApp/UI/SettingsView.swift:13-27](Sources/CozyApp/UI/SettingsView.swift)
- Fade during calls (camera or mic in use, read from device status, no permission); hide for chosen apps; per-display switch; "Show in screen recordings" switch; "Behind windows" mode; pile-on-windows toggle; open at login; pauses when hidden, asleep or locked; absent over full-screen apps; 30 fps on battery and Low Power Mode; Reduce Motion slows the fall; Copy Diagnostics. — [README.md](README.md), [Sources/CozyApp/UI/MenuPanel.swift:126-145,241](Sources/CozyApp/UI/MenuPanel.swift), [Sources/CozyApp/Overlay/OverlayWindow.swift:19-20](Sources/CozyApp/Overlay/OverlayWindow.swift)
- Permissions: none for snow, rain or seasons; location only for Live. No account, no analytics. — [scripts/site/content.py:166-172](scripts/site/content.py), [site/privacy.html](site/privacy.html)
- Updates: Sparkle 2, daily check, in-app "What's New". Platform: macOS 14+, universal build (Intel support "not decided"), menu bar app with no Dock icon, Mac only, direct download only. — [docs/RELEASE_PLAN.md:19,169-214](docs/RELEASE_PLAN.md)

**Not done, unverified or known weak**
- "Not done yet: intensity above Blizzard and weather presets; the campfire on the Dock." — [docs/PLAN.md:181](docs/PLAN.md)
- Art still drawn in code rather than finished pictures: string-light bulb, snowman face and arms, frost texture (README open questions; a `bulb.png` and `plough.png` now exist in Resources, so the README list is partly stale). — [README.md](README.md) (Open questions)
- No performance numbers: the CPU/energy table is empty and PRODUCT.md says "do not publish CPU numbers". Rivals publish figures (Snowbank about 0.5% CPU, 70 MB). — [docs/performance.md](docs/performance.md), [PRODUCT.md:60](PRODUCT.md)
- The owner's realism sign-off (after build steps 2, 5 and 6) is still listed as open, and nobody has compared SkyDrift and rivals side by side on one Mac. — [README.md](README.md), [docs/PLAN.md:200](docs/PLAN.md), [docs/TESTING.md:73,79](docs/TESTING.md)
- Known: a snowball on a window does not move when the window is dragged. — [docs/TESTING.md:89](docs/TESTING.md)
- Absent versus rivals named in the repo's research: no Windows version, no custom or user images, no fog/thunder/mist/meteors, no placeable or resizable decorations, no multiplayer or gifting features, no Shortcuts/Focus integration, no weather presets. — [scripts/site/pages_compare.py:86-88,196-205](scripts/site/pages_compare.py), [docs/research/Mac snow app competitor deep dive.md](docs/research/Mac%20snow%20app%20competitor%20deep%20dive.md)

### Inferences
- Feature breadth is at or above CozyMac's toy list on paper (fox, gingerbread, snowball fight, rink, Santa on a rope, seasons), but several of these newer toys do not appear by name on the home page (see section 4), so the site undersells the app.
- Eight releases on 15 Dec, seven of them Dock-snow fixes, suggest Dock width estimation is the least stable area.

### Gaps
- Real-Mac quality of each effect cannot be judged from the repo; no screenshots of rivals side by side.
- README "Status" text ("nothing past step 3 has been seen running on a real Mac") predates the 1.0 release and recordings; treat as stale.

## 4. The marketing site

### Takeaway
A 27-URL static site with real screen recordings (a 1:41 film and ten short clips), a strong hero with price and buy button, six competitor pages and heavy AI-search optimisation. It has no social links, no email capture, no analytics, no testimonials or user counts, and no free download.

### Cited Findings
- Pages: Home, Download, Thanks, Support, Privacy, Terms, 404, plus 22 content pages generated by `scripts/site/build.py`: features hub and 9 feature pages (snow on windows and Dock, live weather, rain, no permissions, pauses during calls, cozy desktop toys, multiple displays and notch, screen saver and wallpapers, family pack), 4 season pages (seasons, cherry blossom, autumn leaves, snow when it snows outside), how-to-make-it-snow-on-mac, best-snow-apps-for-mac-2026, alternatives hub and 5 "vs" pages. Sitemap has 27 URLs. — [site/sitemap.xml](site/sitemap.xml), [site/](site), commit `9672c81`
- Hero: H1 "Snow on your Mac, settling on every window." Sub-copy ends "No Screen Recording or Accessibility permission, and it fades away during calls." Buttons: "Watch it snow 1:41" (opens the film), "Buy SkyDrift" on the price receipt, "Download SkyDrift" in the header (changed from "Buy", commit `44faccc`), "Already bought? Download SkyDrift". Badges: "macOS 14 or later · Notarised by Apple". — [site/index.html:168-197](site/index.html)
- Home sections in order: hero with receipt; weather picker strip (Snow, Rain, Live, Spring, Summer, Autumn changes the page sky); "Snow that lands" (settling, shaking, snowman, plough) with a 10 s recorded loop; "Toys in the menu bar" (tree, campfire, Santa, gift, stockings, 24 advent surprises, 6 folder designs, Bury, Frost, Lights); Spring, Summer, Autumn; "Or match the real sky" with a city box; "Polite, as a guest should be" (0 screen recording, 30 fps on battery, 0 accounts); pricing seat picker; five FAQs; link lists. — [site/index.html](site/index.html)
- In December the home page gets a Christmas skin (fairy lights, advent countdown, Santa sleigh flying across, gift-wrapped price receipt) that switches itself off outside December. — [site/assets/xmas.js:2-8](site/assets/xmas.js), commits `77d8ef1`, `27abc0a`
- Video on the site is real screen recording of the app (commit `ac31f95` "Real SkyDrift recordings on the site, and the one-minute home film", 14 Dec): `film.mp4` 1920x1080, 101 s, silent, with titles, camera moves and captions, covering the menu panel, snow, Santa and presents, snowball fight, gingerbread man, frost with SKYDRIFT drawn in it, plough, fox, then rain, autumn, spring, summer. Ten clips at 1280x720 (home loop 1680x640), 3 to 22 s: home loop, snow settling, rain, cherry blossom, autumn leaves, summer butterflies, scenes, desktop toys, snowman, start-to-finish. Content pages embed the matching clip. — [site/assets/media/](site/assets/media), [site/index.html](site/index.html) (video tags)
- All clips are landscape and silent. There is no vertical (9:16) asset in the repo. — [site/assets/media/clips/](site/assets/media/clips)
- "Ask AI about SkyDrift" buttons in the hero open ChatGPT, Claude, Google AI mode, Grok and Perplexity with a pre-filled "What is SkyDrift... is it worth buying?" prompt. `llms.txt` and `llms-full.txt` are published; `robots.txt` explicitly allows GPTBot, ClaudeBot, PerplexityBot, Google-Extended, Applebot and others; pages carry JSON-LD (FAQ, Article, ItemList). — [site/index.html:197](site/index.html), [site/robots.txt](site/robots.txt), [site/llms.txt](site/llms.txt)
- Download flow: Buy (Dodo checkout) → `/thanks` (copy key, download, install, activate) → app asks for the key. `/download` serves the latest notarised DMG to anyone and repeats the prices. — [site/thanks.html](site/thanks.html), [site/download.html](site/download.html)
- Social links: none. A repo-wide search of `site/`, `scripts/site/` and docs finds no Instagram, TikTok, YouTube or X profile URL, and no `twitter:site` tag. Footer shows only "Made by Inertia Projects" and a support email. — [site/index.html](site/index.html)
- Email capture: none (the only form is the city box). Analytics: none; Privacy says "The site sets no cookies and runs no analytics." — [site/privacy.html](site/privacy.html)
- Social proof: none. PRODUCT.md: "no testimonials, no user counts, no press, no performance numbers. Do not invent any of these." — [PRODUCT.md:73-74](PRODUCT.md)
- Share image: `og.jpg`, the village painting with Christmas lights and the SkyDrift name (not a screenshot of the app). — [site/assets/img/og.jpg](site/assets/img/og.jpg), commit `ef28446`

### Inferences
- With no analytics, the owner cannot currently measure visits, video plays, checkout clicks or which page converts; any engagement or pricing test would be blind except for Dodo's sales count.
- Toys added in step 14 (fox, gingerbread man, snowball fight, ice rink, Santa on a rope, icicles, light show, music box, shortcuts) appear in the film but not as named items in the home page's toy section, which lists the older set.
- Mobile visitors from Reels or TikTok (the stated main audience) cannot install on a phone, and the site offers no "send this to my Mac" or email-me-the-link step.

### Gaps
- The live site at skydriftmac.app and download.skydriftmac.app could not be fetched: the session's network policy rejected both hosts (HTTP 403 from the proxy). Whether the published site matches `site/` at HEAD is unverified.
- No traffic, search ranking or conversion data exists in the repo.

## 5. What the site claims about each competitor

### Takeaway
The comparison pages are deliberately even-handed, each with a "where the rival is better" section, and say every rival fact was read on the rival's own page on 14 Dec 2026. SkyDrift's stated edge in every comparison is the same four things: Dock snow, four seasons, no permissions, and fading during calls, plus 2 Macs per licence.

### Cited Findings
All from [scripts/site/pages_compare.py](scripts/site/pages_compare.py), which generates `site/alternatives/*` and `site/best-snow-apps-for-mac-2026/`:
- **CozyMac** (lines 62-96): $9.99 once per computer; direct download; Windows version too; macOS 14, Apple silicon or Intel; snow on windows, folders and the Dock; snow, rain and 10 weather scenes (Storm, Leaves, Petals, Fireflies, Meteors, Mist); live weather from MET Norway and US NWS; Santa, bury, frozen screen, fireplace, lights, snowman, plough, 4K wallpapers; permissions and call behaviour "Not stated on its page". CozyMac better for: more weather kinds, Windows, stated Intel build. SkyDrift better for: 2 Macs, calls, stated no-permission promise, seasons.
- **Weatherling** (lines 98-134): $1.99 once on the Mac App Store, no in-app purchases; macOS 14; rain, snow, leaves, fog, sunlight, grass, wind, thunder, Christmas lights; settles on windows; optional Apple Weather sync; says it never asks for Screen Recording or Accessibility; steps aside for full-screen apps. "Price: $1.99 is hard to argue with."
- **SnowWall** (lines 136-171): free, Pro $14.99 once (in-app); Mac App Store; needs macOS 26; settles along the top of the front window only; free tier has snowfall, rain, Christmas; Pro adds blizzard, frozen, thunderstorm, fog, fireflies, cherry blossom, rain on glass, leaves, starry night, confetti, hearts, emoji; says no permissions; live weather not stated. SnowWall better for: free try, most effects.
- **Wonderfall** (lines 173-208): $3.99 once; listed as sold from "its own site", macOS 14.6; snow, rain, leaves, petals, fireflies and the user's own images; snow and leaves settle on window tops; WeatherKit live weather; menu bar or Dock lights.
- **Snow Focus** (lines 210-244): free with optional $1.99 tip; Mac App Store; macOS 13; snow, cherry blossom, rain, snow globe; settles on window tops; Apple Weather; Screen Recording not required. "A good free choice."
- **Best snow apps 2026** (lines 246-300) lists eleven: SkyDrift first, then CozyMac, Weatherling, SnowWall, Wonderfall, Snow Focus, **Festivitas** ("Pay what you want from €4", sold direct, Dock and menu bar lights, 2026 update piles snow on windows, needs Accessibility), Snowy! (free, macOS 15.6, Dock snow), Let It Snow Desktop (free), Let It Snow ($4.99 plus $2.99), Frostline (free, open source, not notarised). Left out: Weather Screen (subscription $1.99/month or $12.99/year).
- FAQ claim: "None of the other apps' pages we checked mention pausing for calls." — line 297

### Conflicts with the repo's own research
- The research report says Cozyflake "fades while camera or mic is on", Luma "pauses during calls" and Snowlen "hides during video and calls". Those apps are not among the eleven on the site page, so the FAQ is literally scoped to "pages we checked", but call fading is not unique in the wider market. — [docs/research/Mac snow app competitor deep dive.md](docs/research/Mac%20snow%20app%20competitor%20deep%20dive.md)
- The research report lists Wonderfall as "Mac App Store only"; the site says "its own site". — same sources
- The research report shows Deskora at $9.99 for 2 Macs and Snowbank at $4.99 for 3 Macs, so "2 Macs for $9.99" is also not unique. Neither is on the site's list.
- Stale self-claim: the Wonderfall page says "SkyDrift's leaves and petals land on the bottom of the screen" (line 199), but 1.1.0 release notes say leaves and petals now settle on window tops and the Dock. — [scripts/site/pages_compare.py:199](scripts/site/pages_compare.py), [Packaging/WhatsNew.json](Packaging/WhatsNew.json)
- The site's Extras row for SkyDrift omits newer toys (fox, gingerbread, snowball fight, ice rink, shortcuts).

### Inferences
- Rival prices on the site are the repo's snapshot from 14 Dec 2026 and should be re-verified by the web researchers before being reused.

### Gaps
- KoiArt ("Coyart" in the owner's request), Deskflake, Snowfall, snowmac, DreamyMac, Snowbank, Cozyflake and Deskora have no page on the site, though PRODUCT.md names several as the rivals the page competes with. — [PRODUCT.md:39](PRODUCT.md)

## 6. Marketing and launch plan; social presence

### Takeaway
The intended channel is short screen-recorded vertical video on Instagram Reels and TikTok, but the repo contains no content calendar, no scripts, no account handles and no evidence of anything posted. The only social artefacts are an X banner and a script that cuts a 28-second X launch video.

### Cited Findings
- Stated strategy: "Marketing: short screen-recorded clips for Instagram Reels and TikTok, so every feature must look good in a 5 to 15 second loop." Target user "first see[s] the product in a 5 to 15 second Instagram Reel or TikTok and land[s] on the site from a phone", then decides "in under a minute whether $9.99 is worth it". — [docs/PLAN.md:15](docs/PLAN.md), [PRODUCT.md:11-14,38-41](PRODUCT.md)
- The last step of the release plan is "Record the launch clips, then launch." It is not struck through. — [docs/RELEASE_PLAN.md:311](docs/RELEASE_PLAN.md)
- Plan notes that shake-and-drag "is one of the most-filmed moments in rival clips; polish it", and a "show in screen recordings" switch defaults on "since buyers film it". — [docs/PLAN.md:68,144](docs/PLAN.md)
- X assets: `design/x/banner.jpg` (village painting with Christmas lights) and `design/x/cut.py`, "The X launch cut: about 28 seconds from the site's film, opening on Santa": Santa on a rope, bury and plough, fox and snowman, autumn, spring, summer, end card; landscape, optional music track. No rendered output file is in the repo. — [design/x/cut.py](design/x/cut.py), commits `88f3443`, `cc35b19`
- Product principles for marketing: "Show the snow doing its thing before saying anything about it"; "Realism and restraint over toy-box clutter"; "State the courtesy plainly"; "Winter sells it in December; the seasons are why it stays installed." — [PRODUCT.md:76-81](PRODUCT.md)
- Competitor intelligence already on file: CozyMac had $8,222 all-time processor-verified revenue by 13 Dec 2026, "almost all of it in 30 days"; Snowfall offers a full refund for a tagged video reaching 2,000 views; "the strongest rivals let visitors play with fake windows in the browser"; rivals "race on toys, not snow realism". — [docs/research/Mac snow app competitor deep dive.md](docs/research/Mac%20snow%20app%20competitor%20deep%20dive.md), [PRODUCT.md:39-41](PRODUCT.md)
- SEO/AI-search is the one marketing channel actually built: 22 content pages, llms.txt, structured data, AI-bot allow list, "Ask AI" buttons. — commits `9672c81`, `d6d77d1`

### Inferences
- As of 17 Dec, eight days before Christmas, the product is live but the primary acquisition channel (Reels/TikTok) has no vertical assets and no accounts referenced in the repo; the season's selling window is nearly over.
- An X account probably exists or is planned (banner and launch cut were made 14 Dec), but nothing in the repo confirms a handle or a post.

### Gaps
- Whether any Instagram, TikTok, YouTube or X account exists, or anything has been posted: not determinable from the repo. The owner must confirm.
- No ad budget, influencer plan, Product Hunt, Reddit or press plan exists in the repo.

## 7. Release status

### Takeaway
SkyDrift is shipped, not pre-launch: 1.0.0 went out on 14 Dec 2026 and 1.1.7 on 15 Dec, as signed and notarised DMGs with Sparkle updates and live Dodo checkout links on the site. The whole product is four days old.

### Cited Findings
- First commit 13 Dec 2026; 98 commits over 13 to 15 Dec; none on 16 or 17 Dec. — `git log`
- Appcast lists 11 releases: 1.0.0 (14 Dec 09:53 GMT), 1.0.1, 1.0.2 (14 Dec), 1.1.0 through 1.1.7 (all 15 Dec; latest 21:49 GMT, build 15), each a ~46 MB DMG at `download.skydriftmac.app/SkyDrift-<version>.dmg` with an EdDSA signature. — [site/appcast.xml](site/appcast.xml)
- "1.0.0 shipped this way (build 4)." The Release workflow tests, builds universal, signs with Developer ID, notarises, staples, signs for Sparkle, uploads to Cloudflare R2, posts to the public `skydrift-releases` repo and commits the appcast. — [docs/RELEASE_PLAN.md:261-283](docs/RELEASE_PLAN.md), [.github/workflows/release.yml](.github/workflows/release.yml)
- Live Dodo products exist and their checkout links have been on the site since 14 Dec; live product ids are in `LicenceMode.live.products`. — [docs/RELEASE_PLAN.md:126-133](docs/RELEASE_PLAN.md), [Sources/CozyKit/Licence.swift:42-43](Sources/CozyKit/Licence.swift)
- The release workflow's `licence_mode` input defaults to `test`, and `bundle.sh` also defaults to `test`; a live build must be chosen by hand at each release. — [.github/workflows/release.yml:19-23,104](.github/workflows/release.yml), [scripts/bundle.sh:16](scripts/bundle.sh)
- Site hosting: Cloudflare Workers static assets from `site/` on every push. — [wrangler.jsonc](wrangler.jsonc), [docs/RELEASE_PLAN.md:216-225](docs/RELEASE_PLAN.md)

### Inferences
- If any published DMG was built with the default `test` mode, a key bought through the live checkout would be refused by that build. The repo cannot show which mode 1.1.7 was built with; worth the owner confirming with one real purchase.

### Gaps
- No record in the repo of a completed real purchase, number of activations, or the licence mode of the published builds.
- GitHub Actions run history was not queried.

## 8. What the owner considers SkyDrift's differentiators

### Takeaway
The docs name five: realistic rather than cartoon art, macOS-native controls, no Screen Recording or Accessibility permission, all-year seasons, and friendlier terms (2 Macs). The site leads with a narrower, more provable set: Dock snow, seasons, no permissions, call fading.

### Cited Findings
- Positioning list: "Realistic, not cartoon: every object is a finished photo-real picture or clip; rivals mix in cartoon ploughs and sleighs"; "macOS-native: a glass menu bar panel with system controls"; "Asks for no Screen Recording or Accessibility permission, ever"; "All year, not only December"; "Friendlier terms: Personal covers 2 Macs; Family Pack 6 Macs." — [PRODUCT.md:25-34](PRODUCT.md)
- "A fully realistic set is where this product can visibly differ." CozyMac's plough, Santa and one snowman are cartoon. — [docs/PLAN.md:58](docs/PLAN.md)
- Caveat in the plan: "The research recommends [installing and recording the rivals] before claiming realism as the edge, since no one has compared them directly." — [docs/PLAN.md:200](docs/PLAN.md)
- Research finding that supports the angle: "no first-party page that the researchers read sells the look of the snow itself"; four of five rivals ask for Accessibility for Dock snow. — [docs/research/Mac snow app competitor deep dive.md](docs/research/Mac%20snow%20app%20competitor%20deep%20dive.md), [docs/PLAN.md:72](docs/PLAN.md)
- Site's stated difference: "the combination: snow that settles on windows and the Dock, live weather and all four seasons, no Screen Recording or Accessibility permission, and fading away during calls, for a one-time $9.99." — [scripts/site/pages_compare.py:36](scripts/site/pages_compare.py)
- Home page contrast line: "Most snow apps scatter dots over the screen. SkyDrift's snow piles up on edges and falls off them." — [site/index.html](site/index.html) ("Snow that lands")

### Inferences
- "Realism" is the owner's headline differentiator but is the least evidenced: no side-by-side footage exists, the look sign-off is open, and some art is still code-drawn. The permission and call-fading claims are concrete and checkable.
- Per the repo's own research, snow settling on windows and the Dock is table stakes among paid rivals, so the home page's "most snow apps scatter dots" line is true of free apps but not of CozyMac-class competitors.

### Gaps
- No user feedback, reviews or support mail in the repo to show which differentiator buyers actually respond to.
