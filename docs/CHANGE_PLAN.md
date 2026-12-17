# SkyDrift change plan: site and app (17 Dec 2026)

Written for a Claude Code session to carry out. It turns the research in
`reports/SkyDrift competitors content and pricing.md` and the owner's decisions of 17 Dec 2026 into
ordered tasks. Part 1 is the website, Part 2 is the app, Part 3 is what only the owner can do, Part 4
is what was missed until now.

## 0. Read this first

**How to work**

- Read `CLAUDE.md`, `PRODUCT.md`, `docs/RELEASE_PLAN.md` and the report above before starting.
- Do the tasks in priority order: every P0 before any P1. Each task is one commit (or a small series).
- Cloud sessions have no Swift toolchain. For app changes, push and check the macOS run with
  `gh api repos/milan458/xmas-mac/actions/runs`. Put logic in `CozyKit` with tests; AppKit and SwiftUI
  in `CozyApp`.
- Most site pages are generated. Edit `scripts/site/content.py`, `pages_compare.py`,
  `pages_features.py`, `pages_more.py` or `build.py`, then run `python3 scripts/site/build.py`. Only
  the home page (`site/index.html`), `download.html`, `thanks.html`, `support.html`, `privacy.html`,
  `terms.html` and `404.html` are hand-written.
- For any visual site work, use the `impeccable` skill and follow `DESIGN.md`.
- Never invent testimonials, user counts, press or performance numbers (`PRODUCT.md`). A number goes
  on the site only after it is measured on a real Mac and recorded in `docs/performance.md`.
- No Screen Recording or Accessibility permission, ever. Nothing below needs one.
- Image or video generation credits need the owner's approval first, with the price stated. So do
  paid research tools (vidIQ, Semrush).
- When a task says "verify against Dodo's documentation", read the current docs
  (docs.dodopayments.com) before writing code. The endpoint and field names in this plan are the
  expected shape, not a checked contract. Build and test against test mode
  (`https://test.dodopayments.com`, which this environment can reach) before touching live.

**Decisions the owner has made (17 Dec 2026)**

| Decision | Value |
|---|---|
| Personal | $9.99 once, 2 Macs. Unchanged. |
| Family Pack | **$19.99** once, up to 6 Macs (was $29.99). $3.33 a Mac. |
| Gift to a friend | Wanted: buyer enters the friend's email, pays, the friend receives the gift. |
| Buyer's gift coupon | Wanted: every buyer is emailed a code for 25 to 30% off a gift. |
| Everything suggested in the report | Do all of it. |
| Menu bar only, or a proper app | Open to a proper app if feasible. See 2.3: it is, as a hybrid. |

**Recommended defaults for what the owner left open** (build these unless the owner says otherwise;
each is one constant or one line of copy to change later)

| Open point | Default | Why |
|---|---|---|
| What a gift contains | One Personal licence (2 Macs) for $9.99. A second option on the same page gifts the Family Pack for $19.99. | Same products as a normal purchase, so the app needs no new product id and the friend gets exactly what a buyer gets. |
| Coupon size | **30% off one gifted Personal licence**, so the gift costs **$6.99**. Single use, valid 14 days, one per order. | $6.99 is a clean price inside the owner's 25 to 30% range, and still nets about $6.30 after Dodo's fee. A short expiry gives a reason to act this week. |
| Coupon scope | Gift checkout only, Personal only, cannot combine with a creator code. | Stops it becoming a permanent 30% discount on a second licence for oneself. |
| Trial | 3 days, every feature, no key, no card, starts on first launch. | The report's main finding: nobody can see the app run before paying. lo-rain gives 48 hours and Luma 3 days. |
| Refund | 14 days, any reason, by email. | Four rivals state 14 days. This reverses the owner's 14 Dec note ("none for now"), covered by "do everything suggested". |
| Struck-through prices | Remove $19.99 and $59.99 everywhere. The Family Pack may show "was $29.99" because that price was really charged from 14 to 17 Dec. | `docs/RELEASE_PLAN.md` lines 27 to 36 flag the never-charged prices as a legal risk. |

---

## Part 1. Website

### P0: this week

#### 1.1 New prices and honest price display

1. Family Pack becomes $19.99 everywhere. `grep -rn "29\.99\|59\.99\|19\.99\|5\.00 a Mac"` over
   `site/` and `scripts/site/` and fix each hit. Known places: `site/index.html` (receipt near lines
   183 to 193, seat picker near 366), `site/assets/site.js` (near 127: Family text becomes "For every
   Mac at home. That's $3.33 a Mac, paid once."), `site/assets/sale.js`, `site/download.html`,
   `site/thanks.html`, `scripts/site/content.py`, `pages_features.py` (family-pack page),
   `pages_compare.py`, `pages_more.py`, `build.py`, JSON-LD `offers` blocks, meta descriptions.
   Rebuild so `llms.txt`, `llms-full.txt` and every generated page pick it up.
2. Remove the struck-through `$19.99` (Personal) and `$59.99` (Family) everywhere. Personal shows
   "$9.99 once · 2 Macs · every update". Family shows "$19.99" and may carry a small "was $29.99".
3. Replace the "50% off everything" pop-up in `site/assets/sale.js` with a gift pop-up (task 1.5):
   "Gift SkyDrift to a friend", one line, a button to `/gift`. Keep the once-a-day rule. Add a real
   end date constant (hide after 6 Jan 2027). Remove the "Christmas sale" tag on the hero receipt.
4. Keep the December Christmas skin (`xmas.js`); only the false discount goes.
5. Update `PRODUCT.md` (lines 13, 54 to 59), `docs/RELEASE_PLAN.md` (pricing lines 13 to 36, and the
   stale "key arrives by email" and "test mode" lines near 119 and 252) and the `design/pricing`
   mock-up note so docs and site agree.

Done when: no page, script or doc mentions $29.99 as the current price, or $59.99 at all; the home
seat picker shows $9.99 and $19.99 with correct per-Mac lines.

Depends on the owner changing the live Dodo product price (Part 3, item 2). Do not publish the site
change until that is confirmed, or the page and the checkout will disagree.

#### 1.2 Refund policy and trial wording

1. `site/terms.html`: add "Refunds: within 14 days of purchase, for any reason. Write to the support
   address with the email you paid with. A refunded key stops working." Mirror one line in
   `support.html`, the home FAQ, the family-pack page and the price receipt ("14-day refund").
2. Once the app trial (2.2) has shipped, and not before: header button "Download SkyDrift" becomes
   "Try free for 3 days"; hero gains a second line "Free for 3 days. No card, no account."; the
   download page says the same; remove "There's no free trial" from the family-pack page and
   "SkyDrift has no free trial" from `pages_compare.py` (near line 162).
3. Add the maker's name to the footer and support page: "Made by Inertia Projects" already exists;
   add a one-paragraph "Who makes this" on `support.html`. CozyMac names no maker; this is cheap trust.

#### 1.3 A small backend (needed by 1.4 to 1.8)

The site is static files served by a Cloudflare Worker (`wrangler.jsonc`, assets only). Add a Worker
script beside the assets.

1. `wrangler.jsonc`: add `"main": "worker/index.js"`, keep `assets` with a binding name, add
   `"run_worker_first": ["/api/*"]` (verify the current wrangler key name), a D1 database binding
   `DB`, and a cron trigger once an hour.
2. `worker/index.js` routes: `POST /api/dodo/webhook`, `POST /api/gift`, `POST /api/send-link`,
   `POST /api/waitlist`, `POST /api/e` (event count), `GET /api/unsubscribe`. Everything else falls
   through to the static assets.
3. D1 tables (migration file in `worker/migrations/`):
   - `orders(payment_id PRIMARY KEY, product, email, is_gift, gift_to, gift_from, gift_note, ref, coupon_sent_at, gift_sent_at, created_at)`
   - `coupons(code PRIMARY KEY, order_payment_id, expires_at, used_at)`
   - `emails(id, email, kind, ref, created_at, reminded_at, unsubscribed_at)` for send-link and waitlist
   - `events(day, name, ref, path, count, PRIMARY KEY(day, name, ref, path))`
4. Secrets, set by the owner with `wrangler secret put` (Part 3, item 3): `DODO_API_KEY`,
   `DODO_WEBHOOK_SECRET`, `EMAIL_API_KEY`. Never commit them. The code must fail closed (HTTP 503 and
   a logged message) when a secret is missing, and the pages that depend on it must hide their form.
5. Email sending: one helper `sendEmail(to, subject, html, text)`. Use a transactional provider with
   a plain HTTPS API (Resend is the default; the owner picks). From address `hello@skydriftmac.app`,
   reply-to the support address. Plain, short emails; every non-transactional email carries an
   unsubscribe link.
6. Verify every webhook signature (Dodo follows the Standard Webhooks scheme; verify against its
   docs). Make the handler idempotent on `payment_id`: Dodo retries.
7. Rate-limit the form routes per IP (for example 5 an hour) and validate emails server-side.
8. Tests: `worker/test/` with the webhook handler run against recorded test-mode payloads.

#### 1.4 Checkout links carry where the buyer came from

1. `site/assets/site.js`: read `?r=` or `utm_source`/`utm_content` from the landing URL, keep it in
   `sessionStorage`, and append it to every Dodo checkout link as metadata (static Dodo payment links
   accept `metadata_<key>=<value>` query parameters; verify against Dodo's docs).
2. The webhook stores it in `orders.ref`. This gives sales per reel with no cookies.
3. Give each reel its own link: `skydriftmac.app/?r=ig-plough-01`.

#### 1.5 Gift to a friend

Page `/gift` (generated page plus a small script), linked from the header, the price section, the
thanks page and the gift pop-up.

1. Form: your name, your email, friend's email, a note (optional, 200 characters), a choice of
   Personal ($9.99, 2 Macs) or Family Pack ($19.99, 6 Macs), and a coupon field that is prefilled
   when the page is opened from a coupon email (`/gift?code=XXXX`).
2. `POST /api/gift` validates, then creates a Dodo checkout for the chosen product with the buyer as
   customer, metadata `gift=1`, `gift_to`, `gift_from`, `gift_note`, `ref`, the discount code if
   given, and return URL `/thanks?gift=1`. Use Dodo's checkout-session API if it accepts all of
   that; otherwise build the static payment link with `metadata_*` and `discount_code` parameters.
   Verify which against Dodo's docs. Respond with the checkout URL and redirect.
3. Webhook on payment success with `gift=1`: fetch the licence key created for that payment (Dodo
   emits a licence-key event and has a licence-key list endpoint filtered by payment or customer;
   verify), then email the friend: "<Name> sent you SkyDrift", the note, the key, the download link,
   three install steps. Email the buyer a confirmation without repeating the key in the subject.
   Set `orders.gift_sent_at`. If the key cannot be fetched, retry from the hourly cron and alert the
   support address after three failures.
4. `/thanks?gift=1` says "Your gift is on its way to <friend's email>" in place of the activation
   steps. The Dodo page still shows the key to the buyer; say so ("you can also forward the key
   yourself").
5. No change is needed in the app: a gifted key is a normal Personal or Family key.
6. Later (P1): "deliver on a date" (store the gift, send from the cron at 08:00 in the buyer's
   chosen time zone on that date). Useful for Christmas morning; skip if it delays the first version.
7. `privacy.html`: say that a gift stores the friend's email only to deliver the gift.

Done when, in test mode: a gift purchase with card 4242 4242 4242 4242 delivers an email with a
working test key to a second address, and a repeated webhook does not send it twice.

#### 1.6 Buyer's gift coupon by email

1. Webhook on any successful payment (own purchase or gift): create a single-use Dodo discount code,
   30%, restricted to the Personal product, expiring in 14 days (Dodo's discounts API; verify field
   names, and that a code can be limited to one use and one product). Store it in `coupons`.
2. Email the buyer within a minute: subject "A gift code for a friend: SkyDrift for $6.99". Body:
   one line of thanks, the code, the button `/gift?code=XXXX`, the expiry date.
3. `thanks.html`: add "We've emailed you a code to gift SkyDrift to a friend for $6.99."
4. The percentage, expiry and product restriction are constants at the top of the worker file.
5. A buyer who used a coupon on a gift still gets a new coupon for the next friend. That is intended:
   it makes a chain.

#### 1.7 Phone visitors: send the link to my Mac

Reels traffic arrives on phones and cannot install. CozyMac has this; SkyDrift does not.

1. On small screens (and iOS/Android user agents) the hero's main button becomes "Send the link to
   my Mac" with an email field. Desktop is unchanged.
2. `POST /api/send-link` stores the email (`kind = 'send-link'`, with `ref`) and sends one email at
   once: the download link, "free for 3 days", the 10-second loop as a poster image.
3. The hourly cron sends one reminder 20 to 28 hours later to addresses with no order under the same
   email, then never again. Both emails have an unsubscribe link.
4. `privacy.html`: describe it.

#### 1.8 Counting visits and clicks without cookies

1. `site/assets/site.js` posts to `/api/e` on page view, film play, checkout click, gift click and
   download click, with the event name, path and `ref`. No cookie, no identifier, no IP stored.
2. The Worker increments a row in `events` per day, name, ref and path.
3. `scripts/site/stats.py`: prints visits, clicks and orders by `ref` for a date range (reads D1 with
   `wrangler d1 execute`).
4. `privacy.html` currently says "runs no analytics". Change it to describe exactly this: anonymous
   daily counts, no cookies, no personal data.

#### 1.9 Home page: show what the app has

1. "Toys in the menu bar" section: add the missing toys by name with one line each: fox, gingerbread
   man, snowball fight, ice rink on a music window, Santa on a rope, icicles, light show, the music
   box, the ten shortcuts. Use frames or clips from `site/assets/media/film.mp4` where one exists.
2. Lead the "Snow that lands" section with the three moments that carry rivals' biggest reels: the
   plough, the pointer brushing snow off, snow riding and falling off a dragged window.
3. Add "12 scenes included as wallpaper and screen saver" near the hero. Viewers of rival videos ask
   where the wallpaper is from.
4. Replace the line "Most snow apps scatter dots over the screen" (no longer true of paid rivals)
   with what holds: Dock snow with no Accessibility permission, real flame and glow on the campfire,
   four seasons.
5. Leave a marked slot for the measured CPU and memory figure. Fill it only after Part 3, item 5.
6. Replace `site/assets/img/og.jpg` with a real frame of the app (snow on windows, plough), 1200x630.
7. Footer: social links, added only once the accounts exist (Part 3, item 6). Add `twitter:site`.

#### 1.10 Vertical clips for Reels

Read `research_notes/SkyDrift competitors content and pricing/reel_structure_watched.md` first. Seven
rival reels were watched shot by shot on 17 Dec, and they changed the brief: the hits are **phone
footage of the screen** (keyboard and desk in frame), not screen recordings, and they are **tours of
four to seven features in 2.5 to 6 second shots**, opening on the plough already moving, with a
caption per shot. So the main clips must be filmed by the owner (Part 3, item 7). What a session can
do is below: a cutting script for screen-capture inserts and hybrids, and the shot lists.

1. Add `design/reels/cut.py`, modelled on `design/x/cut.py`: for each named moment, cut 12 to 21
   seconds from the source recordings, output 1080x1920 H.264, the recording scaled to fill width
   with a blurred copy of itself behind, one hook line burned into the first 2 seconds, and a clean
   loop point. Export silent: licensed music is added inside Instagram.
2. First batch, in this order: plough clearing the drift; pointer brushing snow off a window; a
   window dragged then shaken; snowman built by hand; Santa on a rope; snowball fight; bury and dig
   out; frost scraped; campfire melting the drift; Activity Monitor beside the snow (after a figure
   exists).
3. The existing sources are 1280x720 and 1920x1080 landscape, so crops will be soft. Say so in the
   script's header and ask the owner for new 4K or Retina recordings of the first three moments
   (Part 3, item 7).
4. Hook lines to render as variants (do not imply an Apple feature in SkyDrift's own posts; that hook
   draws "Apple is a joke" replies and is misleading): "no one: my Mac on December 1st", "the Mac
   app everyone needs this December", "it's snowing on my MacBook", "POV: you shook the window".
5. `docs/CONTENT.md` must include two shot lists to film, taken from the watched reels:
   - **Short, no text (KoiArt style), 13 to 16 s, five shots:** plough along the Dock (phone, close);
     roll snowballs off a music window into a snowman; dress the snowman; close or drag the window so
     the snowman and snow fall; plough again.
   - **Long, captioned (CozyMac style), 20 to 30 s, five to seven shots:** plough clearing a buried
     screen with the hook; "snow piles up if you leave your Mac alone"; plough on a window top, then
     drag the window; snowball fight; snow dropping from one window onto the one below; Santa on a
     rope; closing line "send this to a friend with a Mac". Captions read as a friend reacting, one
     per shot, black on a white rounded label.
   Both: dark room, backlit keyboard in frame, a Christmas playlist open in a music window, a warm
   scene as wallpaper. SkyDrift moments no rival has, to slot in: the fox stealing the scarf, the
   campfire melting the drift, the ice rink on the music window, the gingerbread man.
6. Add to `docs/CONTENT.md` as well: the format rules from the report, the caption with the comment keyword
   ("Comment SNOW and I'll send you the link"), the `?r=` link scheme, and a 14-day posting list.

### P1: next

#### 1.11 Comparison pages

Edit `scripts/site/pages_compare.py` and rebuild. Re-read each rival's page on the day and date the
facts.

1. Wonderfall: Mac App Store only (not "its own site"); now has Santa, trees, penguins, a plough and
   a "more realistic snow" setting. Remove "SkyDrift's leaves and petals land on the bottom of the
   screen" (near line 199): since 1.1.0 they settle on window tops and the Dock.
2. Weatherling: add its Lings game, shareable scenes and per-app rules; note its developer says Dock
   snow needs Accessibility.
3. Remove or reword the FAQ "None of the other apps' pages we checked mention pausing for calls"
   (near line 297): Festive Lights & Desktop Pets does this.
4. Add a KoiArt page (`/alternatives/koiart`): $9 for 1 or $15 for 5, Mac and Windows, gifting and an
   online game, needs Accessibility for Dock snow, stylised art.
5. Add lo-rain, Luma, Snowy! and Festive Lights to the round-up, with prices and trials.
6. Every SkyDrift column: new prices, 3-day trial, 14-day refund, gifting, the full toy list.
7. Do not claim CozyMac asks for Screen Recording. That is an unverified reading of its binary.

#### 1.12 Windows waitlist

"Windows?" is the second most common comment. Add a one-field form on the download page and in the
home FAQ ("Not yet. Leave your email and we'll tell you if it happens."), stored through
`/api/waitlist`.

#### 1.13 Creator page

`/creators`: a creator gets a personal code that gives viewers 10% off and pays the creator 30% of
each sale, paid monthly above $50 (KoiArt's terms, matched). Codes are Dodo discount codes named
after the creator; sales are counted from the webhook. A form collects handle, platform, email. Add
terms. Payouts are manual. Also state the offer "post a video of SkyDrift, tag us, and if it passes
2,000 views we refund your purchase" only if the owner agrees (Part 3, item 9).

#### 1.14 Search and AI pages

Rebuild `llms.txt` and `llms-full.txt`; update the sitemap with `/gift`, `/creators`,
`/alternatives/koiart`; add pages that answer the questions seen in comments: "Does snow on a Mac
slow it down?" (after a measured figure), "Is there a free snow app for Mac?" (honest: yes, here is
what they lack, SkyDrift is free for 3 days), "Snow app for Mac with no permissions".

---

## Part 2. App

### P0: this week

#### 2.1 Make sure a paid key unlocks the published build

1. `.github/workflows/release.yml`: `licence_mode` defaults to `test` (lines 19 to 23) and
   `scripts/bundle.sh` line 16 does too. Change both so a release build is `live` unless `test` is
   chosen, and so a tag push (`v*`) is always `live`. Add a step that prints the mode in the job
   summary and fails if the built `Info.plist` `SDLicenceMode` is not `live` on a tag push.
2. Check which mode 1.1.7 was built with: read the run's inputs through
   `gh api repos/milan458/xmas-mac/actions/runs`. If it was `test`, ship a live build at once.
3. Add "Licence mode: live/test" to Copy Diagnostics (`Sources/CozyApp/System/Diagnostics.swift`).
4. The owner then makes one real purchase (Part 3, item 1).

#### 2.2 Three-day free trial

Today `AppDelegate.setRunning` runs the snow only when `LicenceManager.state` is `.active`.

1. `CozyKit`: add `Trial` (pure logic, tested): `length = 3 days`; `state(now:, startedAt:)` returns
   `.notStarted`, `.running(remaining)`, `.ended`; a clock set backwards never extends it (keep the
   latest time seen).
2. `LicenceManager`: new state `.trial(endsAt:)`. On first launch with no key, start the trial with
   no window and no prompt, so snow is falling within seconds (`docs/PLAN.md` section 4). Store the
   start date in both UserDefaults and the Keychain and use the earlier one. Do not build anything
   heavier: a determined person can reset it, and that is acceptable.
3. `AppDelegate`: run when the state is `.active` or `.trial`.
4. Show the trial quietly: a line at the top of the menu panel and the main window ("Free trial: 2
   days left · Buy for $9.99"), and one system notification 24 hours before the end (ask for
   notification permission only at that point; if refused, skip it).
5. When it ends: snow stops and the licence window opens with "Your 3 days are up", Buy ($9.99, 2
   Macs), Family Pack ($19.99), Enter a key, and "Gift it to a friend". Folder icons are restored as
   they already are without a licence.
6. Checkout links opened from the app add `metadata_ref=app-trial` so trial sales can be counted.
7. Update every place that says there is no trial: `LicenceViews.swift`, `Packaging/WhatsNew.json`,
   `docs/RELEASE_PLAN.md` line 14, then the site (1.2, step 2).
8. Tests in `Tests/CozyKitTests/`: trial start, remaining time, expiry, clock moved back, a key
   activated mid-trial, a refunded key after the trial has ended.

#### 2.3 From menu bar only to a proper app (hybrid)

Feasible, and worth doing. Keep the menu bar icon as the quick control, and add a Dock icon and a
main window. A menu-bar-only app is easy to lose (a crowded menu bar or the notch can hide the icon),
gives a first-time user nothing to look at after opening the DMG, and has nowhere to show the trial,
the toys and the scenes. It must stay a menu bar app as well, because the snow runs with no window
open.

1. `Packaging/Info.plist`: remove `LSUIElement` (line 27) so the app is a regular app with a Dock
   icon. `AppDelegate.applicationWillFinishLaunching`: set the activation policy from a new setting
   `showInDock` (default on): `.regular` when on, `.accessory` when off. Settings > General gets
   "Show SkyDrift in the Dock". With it off the app behaves exactly as today.
2. `CozyAppMain.swift`: add a `Window("SkyDrift", id: "main")` scene beside the `MenuBarExtra`. It
   opens on first launch, when the Dock icon is clicked (`applicationShouldHandleReopen`), and from
   "Open SkyDrift" in the menu panel. Closing the window does not quit the app
   (`applicationShouldTerminateAfterLastWindowClosed` returns false).
3. The main window is a sidebar layout built from views that exist:
   - **Home**: weather picker, intensity, the main switches, trial or licence status. This is the
     panel's content at full size.
   - **Toys**: every toy and action as a tile with its picture, a one-line description, its switch
     or button and its shortcut. Today the newer toys are hidden in Settings > Toys.
   - **Scenes**: the twelve scenes and the screen saver (from Settings > Scenes).
   - **Seasons and holidays**, **Displays and apps**, **Licence**: the existing Settings tabs.
   Keep the `Settings` scene and Command-comma pointing at the same views so nothing is duplicated.
   Use system materials and controls (`DESIGN.md`; macOS-native is a stated product decision).
4. First launch: the window opens on Home with snow already falling behind it and one line, "Snow is
   on. It settles on this window too." No setup screen, no permission prompt.
5. App menu: About, Check for Updates, Settings, Quit; Help opens the support page.
6. Dock snow: a Dock icon for SkyDrift adds one item to the Dock, and `DockLayout` estimates the
   Dock's width from the open apps. Confirm `DockSettings` counts SkyDrift's own icon, and add a
   test in `DockLayoutTests`. The Dock is the least stable area (seven fixes on 15 Dec), so check
   this on a real Mac before release (`docs/TESTING.md` section 3).
7. Sparkle, open at login and the global shortcuts must behave the same in both modes. At login the
   app starts without opening the main window.
8. Update `README.md`, `PRODUCT.md` and the site copy from "menu bar app" to "lives in your menu bar,
   with a full window when you want it". Add a `docs/TESTING.md` section for the window and the
   Dock-icon switch.

#### 2.4 Polish the three filmed moments

These carry every large reel in the category. Each ends with a 10-second recording for the owner.

1. **Drag and shake.** Fix the known defect: a snowball resting on a window does not move when the
   window is dragged (`docs/TESTING.md` line 89; `SnowballSystem`, `WindowTracker`). Then check that
   snow rides a slow drag with no lag or jitter at 10 Hz window polling (interpolate between polls),
   and that a shake breaks into clumps that land on the window below and on the drift.
2. **Pointer brush.** Brushing snow off a window top and the Dock should throw visible flakes in the
   direction of travel and leave a clean gap that refills slowly.
3. **Plough.** Smooth start and stop, a mound that grows in front of the blade, a clean strip left
   behind, engine sound that fades. Check the leaf-blower version in autumn too.
4. **Dock snow.** Re-run `docs/TESTING.md` section 3 on a real Mac with the Dock at the bottom, left
   and right, hidden and shown, small and large, with and without SkyDrift's own icon.

#### 2.5 Measure and show the cost

"How to melt your RAM" is the most-liked comment on rivals' reels and nobody answers it.

1. Add a live readout to Settings > General and to Copy Diagnostics: the app's own CPU percentage
   (averaged over 10 seconds), memory, frames per second and flake count. Use `proc_pid_rusage` or
   `task_info` on the app's own process: no permission needed.
2. The owner fills `docs/performance.md` on a real Mac (Part 3, item 5). `PRODUCT.md` line 60 says
   "do not publish CPU numbers"; that changes to "publish only numbers recorded in
   docs/performance.md".
3. If the measured figure is poor (above about 5% of a core at default snow on Apple silicon),
   optimise before publishing: check the renderer idles when nothing moves, drop to 30 fps when the
   overlay is fully covered, and confirm the window poll does no work when no window changed.

#### 2.6 Gifting and prices in the app

1. Menu panel and main window: "Gift SkyDrift to a friend" opens `https://skydriftmac.app/gift`.
2. Licence window and Settings > Licence: Family Pack text shows $19.99; no struck-through prices.
   `grep -rn "Family\|\$" Sources/CozyApp/UI/LicenceViews.swift` and fix the strings.
3. Fix the stale comment in `LicenceViews.swift` about "the purchase email".
4. `Packaging/WhatsNew.json`: an entry for the trial, the window and gifting.

### P1: next

#### 2.7 Idle-only snow and a focus timer

Answers "I'll never get work done" (Snow Focus's whole pitch).

1. Setting "Snow only when I step away": snow starts after N minutes with no input and clears when
   the user returns. `CGEventSource` idle time is already used for icicles; no permission.
2. "Focus timer": 25 minutes clear, then a 5-minute flurry as the break signal, repeating. A tile on
   Home and a shortcut.
3. "Keep the front window clear": no settling on the frontmost window.

#### 2.8 Shortcuts actions and a Focus filter

1. App Intents: Start snow, Stop snow, Set weather (snow, rain, live, season), Set intensity, Call
   Santa, Run the plough, Bury and dig out, Start focus timer. These appear in Shortcuts and Siri.
2. A Focus filter ("when this Focus is on: hide SkyDrift, or snow only") through
   `SetFocusFilterIntent`.
3. Let the user rebind the ten fixed hot keys in the Toys pane.

#### 2.9 More weather

Already on the "not done" list in `docs/PLAN.md` line 181.

1. Fog (slow translucent layers), thunder (a screen flash, then delayed sound, off under Reduce
   Motion), and weather presets ("Quiet night", "Blizzard", "Spring rain", "Golden autumn") that set
   weather, intensity, scene and sound together.
2. Intensity above Blizzard. The campfire on the Dock.
3. Live mode maps fog and thunderstorms from MET Norway codes (`CozyKit/Weather.swift`), with tests.
4. Shader changes: keep `ShaderTypes.swift` layouts and `SnowMath.position` in step
   (`CLAUDE.md`); tests check the layouts.

#### 2.10 Reasons to open it every day

1. "Drift until Christmas": the bottom drift's maximum height grows a little each day from 1 to 25
   December, with a small marker showing the days left. A viewer asked for this in a rival's
   comments. Off by default outside December.
2. Keep the advent surprises; add a notification-free "today's surprise is ready" dot on the menu
   bar icon.

#### 2.11 Finish the art still drawn in code

Snowman face and arms, frost texture, and any bulb or plough still drawn in `ProceduralArt.swift`
(the `README.md` open-questions list is partly stale: check `Resources/Toys/` first). These need
generated pictures: state the credit cost and get the owner's approval before generating
(`docs/PLAN.md` section 5 for the pipeline and prompt prefix).

### P2: after the season

#### 2.12 A year-round companion

Desktop pets reached 0.4 to 1.8 million views in October and November with no Christmas content. The
fox is already in the app. Extend it into a character that stays all year and acts on windows: naps
on the front window, chases the pointer, brings a leaf in autumn, shakes rain off in spring. Design
note first, owner sign-off on the look, then build.

#### 2.13 Mac App Store: investigate only

A Weatherling reviewer wrote that snow reels sent them to the App Store, where they bought the $1.99
app. Write a short feasibility note: can window tracking with `CGWindowListCopyWindowInfo`, the Dock
estimate, wallpaper setting, the screen-saver installer and folder icons work in the sandbox? Which
features would have to go? Do not start a port without the owner's decision.

#### 2.14 Friend features: not now

KoiArt's gifting train, slingshot and online game are its most distinctive features, but its reels
of them stayed under 8K plays. They hold users; they do not bring them. Revisit after the season.

---

## Part 3. Only the owner can do these

1. **Buy SkyDrift once with a real card** after 2.1 ships, activate it on the published build, then
   refund it. This is the only proof that paying customers can use the app.
2. **Change the live Family Pack price to $19.99 in Dodo** (product `pdt_0Nu3uEEN53MWUJ5Qkht3J`),
   and the test product (`pdt_0Nu0Z7iEDpKAxc4sCWdti`) to match. Confirm before the site change in 1.1
   is published.
3. **Create the accounts and secrets for the backend**: a transactional email provider with
   `skydriftmac.app` verified (DNS records), a Dodo API key and webhook secret for test and live, the
   webhook URL registered in Dodo (`https://skydriftmac.app/api/dodo/webhook`), the D1 database, and
   the three Worker secrets.
4. **Confirm the defaults in section 0**, especially the 14-day refund (it reverses your 14 Dec
   decision), the 3-day trial and the 30% coupon at $6.99. Also check Dodo's own refund terms.
5. **Measure CPU, energy and memory on a real Mac** and fill `docs/performance.md`.
6. **Open the Instagram account** (then TikTok and YouTube Shorts with the same clips), and set up a
   comment-keyword tool that sends the link by message when someone comments "SNOW". Post several
   clips a day; expect about one hit in four to ten. Send the handles so the site can link them.
7. **Film the reels with a phone pointed at the Mac.** Every rival hit that was watched is shot this
   way, in a dark room with the keyboard in frame. Follow the two shot lists in 1.10 step 5. Also
   record the plough, the pointer brush and the drag-and-shake as Retina screen captures on a warm
   scene, for hybrid cuts and for the site.
8. **Install CozyMac and KoiArt on one Mac and record them beside SkyDrift.** Realism is the headline
   claim and nothing yet shows it. Until this exists, the site should not say "more realistic than".
9. **Decide the creator offer**: 10% off for viewers, 30% to the creator, and whether to offer a
   refund for a tagged video that passes 2,000 views.
10. **Approve any credit spend** for new art (2.11) before it is generated.
11. **Confirm three facts the research could not**: that "Coyart" is KoiArt, whether any SkyDrift
    social account already exists, and how many copies have sold.

---

## Part 4. What was missed until now

Found by the audit and the research, and not in any earlier plan.

| Missed | Where it is fixed |
|---|---|
| The release build defaults to test licences; no real purchase is on record. | 2.1, Part 3 item 1 |
| The "50% off" compares against prices that were never charged, with no end date. | 1.1 |
| The Family Pack gave no discount per Mac. | 1.1 (now $3.33 a Mac) |
| Nobody could run the app before paying; the "Download" button led to a locked app. | 2.2, 1.2 |
| No refund wording anywhere. | 1.2 |
| Every clip is landscape and silent, though Reels and TikTok are the stated channel. No social account, calendar or script exists. | 1.10, Part 3 items 6 and 7 |
| Phone visitors, the main audience, had no next step. | 1.7 |
| No analytics at all, so no price or content test could be read. | 1.4, 1.8 |
| The home page lists the older toys; nine newer ones are unnamed. | 1.9 |
| No published performance figure, and the top objection in the category is performance. | 2.5, Part 3 item 5 |
| Realism, the headline claim, has never been shown side by side; two rivals now claim it. | Part 3 item 8, 2.11 |
| Call fading and "2 Macs for $9.99" are no longer unique; the site says they are. | 1.9, 1.11 |
| Comparison pages carry errors (Wonderfall's store, SkyDrift's own leaves) and KoiArt has no page. | 1.11 |
| A known defect in the most-filmed moment: a snowball does not follow a dragged window. | 2.4 |
| The Dock is the least stable area (seven fixes in one day), and a Dock icon will change its width. | 2.3 step 6, 2.4 step 4 |
| "Windows?" is the second most common question and the site has no answer. | 1.12 |
| No gift option in the last week before Christmas. | 1.5, 1.6, 2.6 |
| Docs disagree with the product: key "by email", "test mode" links, launch-price mock-ups. | 1.1 step 5, 2.6 |
| The privacy page will be wrong once email capture and counts exist. | 1.5, 1.7, 1.8 |
| The share image is a painting, not the app; no maker story; no social links. | 1.9, 1.2 |
| The season peaked 15 to 26 November. Plan to be posting by the last week of October 2027, and use January snow days and Live weather now. | `docs/CONTENT.md` from 1.10 |
| Other weather, Shortcuts, Focus and idle-only snow, which rivals have. | 2.7, 2.8, 2.9 |

## Order of work

1. 2.1 (licence mode), then the owner's real purchase.
2. 1.1 and 1.2 step 1 (prices, refund), with the Dodo price change.
3. 1.3, 1.4, 1.5, 1.6 (backend, attribution, gift, coupon), tested in test mode, then live.
4. 2.2 and 2.3 (trial and app window) in one release, then 1.2 step 2 (trial wording on the site).
5. 1.9, 1.10 (home page, vertical clips), 2.4 (polish), 2.5 (readout).
6. 1.7, 1.8, 2.6.
7. P1 tasks, site and app, in the order listed.
