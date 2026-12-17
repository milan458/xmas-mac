# Release plan: notarisation, payments, updates, What's New, website

Written 13 Dec 2026, updated the same day with the owner's decisions. Nothing here is built yet except
where it says so. The product is **SkyDrift**, bundle id `app.skydriftmac.skydrift`, website
**skydriftmac.app** (domain on Cloudflare).

## 0. Decisions

Made by the owner:

| Decision | Answer |
|---|---|
| Plans | **Personal**: 2 Macs, $9.99. **Family Pack**: up to 6 Macs, $19.99 ($3.33 a Mac; was $29.99 from 14 to 17 Dec). One-time, all future updates included. No struck-through prices (owner, 17 Dec 2026; replaces the 14 Dec $19.99/$59.99 strike-throughs). |
| Trial | None (owner, 17 Dec 2026). Buy, then download and activate. 1.2.0 alone had a three-day trial; 1.2.1 removed it, letting trials already started finish. |
| Support email | business@inertiaprojects.info (website, Dodo brand, and the MET Norway weather contact, now in the app). |
| Name, bundle id, domain | SkyDrift, `app.skydriftmac.skydrift`, skydriftmac.app |
| Hosting | Cloudflare (Workers static site and R2) and GitHub: section 5 |
| Refunds | 3 days, any reason, by email (owner, 17 Dec 2026; the plan suggested 14); a refunded key stops working. On Terms, Support, the home FAQ, the Family Pack page and the price receipt (17 Dec 2026, reversing the 14 Dec "none for now"). Dodo, as merchant of record, may still ask for a refund policy before approving live mode, and can refund on its own buyer terms or a chargeback. |
| Intel Macs | Not decided; the build stays universal, which costs nothing so far. |

Still open:

| Decision | Why it blocks | Suggested |
|---|---|---|
| Apple Developer Program | No notarisation without it | Steps in section 1 |

**About the crossed-out $19.99 (resolved 17 Dec 2026: the strike-throughs are gone).** In the EU (Omnibus Directive), the UK and under US FTC guidance, a
struck-through "was" price must be a real earlier price. In the EU it must be the lowest price charged
in the 30 days before the reduction. Showing $19.99 that was never charged risks complaints and payment
disputes. Safe ways to do it:
- Label it as a launch offer, "Launch price $9.99 · regular $19.99", and really move to $19.99 on a set
  date (for example after the holidays).
- Or compare against the Family Pack per Mac, without a strike-through.

The website shows the strike-through; the Dodo product is priced $9.99, so checkout shows what is
charged.

## 1. Apple Developer Program and notarisation

### Owner: enrol (once)

1. Choose **Individual** or **Organisation**.
   - Individual: fastest (usually approved within 2 days). The developer name shown is your own name.
   - Organisation: shows "Inertia Projects", but needs a registered legal entity, a free D-U-N-S
     number for it (dnb.com; Apple's lookup tool is on the enrolment page; issuing can take up to
     about 5 business days), a website on the organisation's domain, and Apple may phone to verify.
2. Use an Apple ID with two-factor authentication on. Enrol in the **Apple Developer** app on a Mac
   or iPhone (Account > Enroll), or at developer.apple.com/programs/enroll.
3. Pay $99 a year. Wait for the "Welcome to the Apple Developer Program" email.

### Owner: Developer ID certificate (Account Holder only)

With Xcode:
1. Xcode > Settings > Accounts > add your Apple ID > select the team > **Manage Certificates…**
2. **+** > **Developer ID Application**.
3. Export it: open **Keychain Access** > My Certificates > right-click "Developer ID Application: …" >
   **Export…** > save as `.p12` with a strong password. The export must include the private key: it
   shows as a disclosure triangle under the certificate.

Without Xcode:
1. Keychain Access > Certificate Assistant > **Request a Certificate From a Certificate Authority**,
   with your email, "Saved to disk".
2. developer.apple.com > Certificates > **+** > Developer ID > **Developer ID Application** (G2
   Sub-CA) > upload the request > download > double-click to install.
3. Export the `.p12` as above.

### Owner: notarisation key

1. App Store Connect > **Users and Access** > **Integrations** > **App Store Connect API** > Team Keys.
   The first time, click Request Access.
2. **Generate API Key**: name "notarytool", access **Developer**. Download the `.p8`; it can be
   downloaded only once.
3. Note the **Key ID** (in the row) and the **Issuer ID** (above the table).

### Owner: hand them to CI (never in chat)

GitHub > milan458/xmas-mac > Settings > Secrets and variables > Actions > **New repository secret**:

| Secret | Value |
|---|---|
| `DEVELOPER_ID_P12` | output of `base64 -i DeveloperID.p12 \| pbcopy` |
| `DEVELOPER_ID_P12_PASSWORD` | the export password |
| `NOTARY_KEY_P8` | output of `base64 -i AuthKey_XXXX.p8 \| pbcopy` |
| `NOTARY_KEY_ID` | Key ID |
| `NOTARY_ISSUER_ID` | Issuer ID |

Keep the `.p12` and `.p8` in a password manager, not on the desktop.

### CI: every release tag (I build this)

1. Import the certificate into a temporary keychain.
2. `scripts/bundle.sh` with `SIGN_IDENTITY="Developer ID Application: …"`: it already signs with the
   hardened runtime and a timestamp, the screen saver first, then the app. Sparkle's framework gets
   signed inside-out too (section 3).
3. `xcrun notarytool submit SkyDrift.zip --wait`, then `xcrun stapler staple SkyDrift.app`.
4. Make the DMG (app plus an Applications link and a background), sign it, notarise it, staple it.
5. Check with `spctl -a -vv` and `codesign --verify --deep --strict` before publishing.

Entitlements stay minimal: location only (live weather). The app is not sandboxed, which is fine for
direct sale and needed for reading window positions and setting the desktop picture.

## 2. Payments and licences (Dodo Payments)

Your Dodo account (business "Inertia Projects") already sells one-time products with a licence-key
entitlement, so this follows the same pattern.

### Done in test mode (13 Dec 2026, through the connected Dodo account)

| What | Test-mode id | Details |
|---|---|---|
| Brand | `brnd_0Nu0Z5Pdh1KqpfwXAiVWK` | SkyDrift, business@inertiaprojects.info, https://skydriftmac.app, card statement "DODOPAY_SKYDRIFT" |
| Licence entitlement, 2 Macs | `ent_0Nu0Z6JCcAUcmOR3owN7D` | automatic, 2 activations, no expiry |
| Licence entitlement, 6 Macs | `ent_0Nu0Z6MiCsCvEaNhFJofC` | automatic, 6 activations, no expiry |
| Product: SkyDrift · 2 Macs | `pdt_0Nu0Z7eOD01UIhPcVsqR8` | $9.99 one-time, digital products |
| Product: SkyDrift · Family Pack (6 Macs) | `pdt_0Nu0Z7iEDpKAxc4sCWdti` | $19.99 one-time, digital products (was $29.99 until 17 Dec) |
| Checkout, 2 Macs | https://dodo.pe/skydrift-2-macs | then back to https://skydriftmac.app/thanks |
| Checkout, Family Pack | https://dodo.pe/skydrift-family | then back to https://skydriftmac.app/thanks |

The licence email says: "Open SkyDrift from its icon in your menu bar, click Enter Licence Key, and
paste this key. Need help? business@inertiaprojects.info"

Owner, to check test mode: open a checkout link, pay with card 4242 4242 4242 4242 (any future date,
any CVC), and check that the email arrives with a key. Refund it under Payments to see the key
disabled.

### Live mode

Live products, from the owner (14 Dec 2026): `pdt_0Nu3uEIG4IaBDBlscnsF0` SkyDrift · 2 Macs,
`pdt_0Nu3uEEN53MWUJ5Qkht3J` Family Pack (6 Macs). In `LicenceMode.live.products`. A build made with
`licence_mode: live` accepts only these. Live checkouts (on the site since 14 Dec 2026, returning to
https://skydriftmac.app/thanks):
`https://checkout.dodopayments.com/buy/pdt_0Nu3uEIG4IaBDBlscnsF0?quantity=1` (2 Macs) and
`https://checkout.dodopayments.com/buy/pdt_0Nu3uEEN53MWUJ5Qkht3J?quantity=1` (Family Pack).

As first planned:

Test and live are separate in Dodo. Once skydriftmac.app is live with the privacy, terms and refund
pages, the same brand, entitlements, products and checkout links are created in live mode (I can do it
if the connected account has live access, otherwise from the dashboard with the values above). The app
and the website then switch to the live ids.

### In the app

**Built 14 Dec 2026.** `CozyKit/Licence.swift` (plans, products per mode, weekly check, 30-day offline
grace; tested in `LicenceTests`), `CozyApp/System/LicenceManager.swift` (Dodo's public activate,
validate and deactivate endpoints), `CozyApp/UI/LicenceViews.swift` (first-launch window, the panel
while unlicensed, Settings > Licence). Snow, toys, music and shortcuts start only with an active
licence. A key for another product of the business (FileCaddy) is refused and its seat given back at
once. The record is kept in UserDefaults, not the Keychain (no password prompts on test builds).
Builds choose the server with `LICENCE_MODE` (bundle.sh; the Release workflow's `licence_mode`
input): `test` now; `live` once the live product ids are in `LicenceMode.products`.

As first planned:

- First launch, before snow: a small window with "Enter Licence Key", a field, **Activate**, and
  "Buy a licence" (opens the website).
- Activate sends the key to Dodo's public licence **activate** endpoint, with the Mac's name as the
  instance name. Dodo enforces the 2- or 6-Mac limit. The key and the returned instance id go into the
  Keychain. Snow starts at once.
- On launch, at most once a week, **validate**. Offline is fine for 30 days, so a Mac without a
  network never loses the app.
- Settings > Licence shows the plan, the key's last 4 characters, and **Deactivate this Mac**, which
  frees a seat for another Mac.
- A refunded or disabled key fails validation; the app asks for a key again, and keeps the user's
  settings.
- Built and tested against `test.dodopayments.com` first. The platform-independent parts (key checks,
  offline grace) live in CozyKit with tests; network and Keychain in CozyApp.

## 3. Updates (Sparkle 2)

Sparkle is the standard for apps sold outside the App Store.

**Built 14 Dec 2026.** `Sources/CozyApp/System/Updater.swift`; Settings > General > Updates (Check for
Updates…, check automatically, download and install automatically) and an arrow button in the panel's
footer. `bundle.sh` embeds and signs `Sparkle.framework`; `SUFeedURL` is
`https://skydriftmac.app/appcast.xml` and `SUPublicEDKey` comes from the `SPARKLE_PRIVATE_KEY` secret
(CI derives it with `scripts/sparkle_public_key.swift`). The release workflow signs the DMG with
`sign_update`, publishes it (R2 when the `R2_*` secrets exist, else a GitHub release) and commits the
entry to `site/appcast.xml` with `scripts/appcast.py`, notes from `Packaging/WhatsNew.json`.

**Owner, once, on the Mac** (makes the key, keeps it in your login keychain as the backup):

    cd ~/Downloads
    curl -LO https://github.com/sparkle-project/Sparkle/releases/download/2.6.4/Sparkle-2.6.4.tar.xz
    mkdir -p sparkle && tar -xf Sparkle-2.6.4.tar.xz -C sparkle
    ./sparkle/bin/generate_keys
    ./sparkle/bin/generate_keys -x sparkle_private_key.txt && pbcopy < sparkle_private_key.txt && rm sparkle_private_key.txt

Then GitHub > the repo > Settings > Secrets and variables > Actions > New repository secret, name
`SPARKLE_PRIVATE_KEY`, paste. Never lose this key: without it no installed copy can be updated.

Plan as written before it was built:

- Added as a Swift package. `bundle.sh` copies `Sparkle.framework` into `Contents/Frameworks` and signs
  it before the app.
- One EdDSA key pair (Sparkle's `generate_keys`): the public key goes in Info.plist (`SUPublicEDKey`),
  the private key in a GitHub secret. Every update is signed with it, so nobody can push a fake update
  even if the website were hacked.
- Feed: `https://skydriftmac.app/appcast.xml` (`SUFeedURL`). Checks once a day in the background and installs
  on quit, with "Check for Updates…" in the panel and in Settings.
- Each release in the appcast carries its release notes, which Sparkle shows in its update window.
- All future updates are free (owner, 14 Dec 2026: the site and Terms say "all future updates included",
  so a paid 2.0 is off the table unless the Terms change first).

## 4. What's New

One source, three places. `Sources/CozyApp/Resources/WhatsNew.json` lists each version's changes
(title, SF Symbol, one sentence, optional short clip):

1. **In the app**: after an update, the first time the panel opens it shows a small "What's new in
   1.2" sheet (3–5 items, each with an icon), once per version. Settings > About has "What's New" to
   see it again, and the full history.
2. **Sparkle's update window**: CI turns the same entries into the appcast's release notes.
3. **Website changelog page**: CI renders the same file.

## 5. Website and downloads (Cloudflare and GitHub)

The site's source lives in this GitHub repo under `site/` (static HTML, no build step). Cloudflare
serves everything:

- **Cloudflare Workers (static assets)**, connected to the GitHub repo: every push publishes the site
  (`wrangler.jsonc` points it at `site/`). No token is needed: Cloudflare's GitHub app does it.
- **Cloudflare R2** for the DMG downloads, at `download.skydriftmac.app`. Cloudflare caps a single
  site file at 25 MB and the DMG is close to that; R2 has no such cap and no download fees.
- `appcast.xml` (the update feed) lives in the site, so it is published with it.

### Owner: one-time Cloudflare setup

Cloudflare now sets new Git-connected sites up as **Workers** with static assets (the newer form of
Pages). `wrangler.jsonc` at the repo root tells it to serve `site/` as it is.

1. **Site**: Workers & Pages > Create > **Import a repository** > `milan458/xmas-mac`. Set:
   - Project name: `skydrift`
   - Build command: empty. Deploy command: `npx wrangler deploy` (the default).
   - It builds the repo's default branch (today `claude/festive-bardeen-4ieasa`, the only branch), on
     every push.
2. **Domain**: in the Worker > Settings > Domains & Routes > Add > Custom domain: `skydriftmac.app`,
   then again for `www.skydriftmac.app`. The domain is in the same Cloudflare account, so DNS is made
   for you.
3. **R2**: R2 > **Create bucket** `skydrift-downloads`. In its Settings > Custom Domains, add
   `download.skydriftmac.app`.
4. **R2 token for CI**: R2 > **Manage API tokens** > Create API token, permission **Object Read &
   Write**, only the `skydrift-downloads` bucket. Add to GitHub secrets: `R2_ACCOUNT_ID`,
   `R2_ACCESS_KEY_ID`, `R2_SECRET_ACCESS_KEY`.

### Pages on the site

- **Home**: a hero loop (the screen recordings made for Reels/TikTok), the features as short muted
  loops (snow on windows, plough, Santa, bury and frost, seasons, wallpapers, screen saver), and the two
  plans side by side: Personal $9.99 for 2 Macs and Family Pack $19.99
  for 6 Macs, each with its Dodo checkout button.
- **Thanks** (`/thanks`, where Dodo returns buyers): the download button and the activation steps.
  Dodo shows the key on its page after payment (and adds it to the redirect); the site does not promise
  an email with the key.
- Built 13 Dec 2026: `site/privacy.html`, `site/terms.html` and `site/thanks.html`. Refund wording
  (3 days, any reason) was added on 17 Dec 2026.
- **Download** (for people who already bought), **Changelog** (from What's New), **Privacy** (no
  account, no analytics; location only for live weather, rounded to about a kilometre, sent only to MET
  Norway and Open-Meteo; no screen recording, ever), **Terms** (3-day refund), **Support**
  (business@inertiaprojects.info, and how to move a licence to a new Mac).

## 6. The release workflow (one tag, everything else automatic)

**How releases work now (14 Dec 2026).** 1.0.0 shipped this way (build 4).

1. Changes are pushed; CI makes a test build; the owner tries it.
2. Add the version's entry to `Packaging/WhatsNew.json` (3-5 short lines; they are the update window's notes).
3. Actions > Release > Run workflow, version `1.0.1` (fixes) or `1.1.0` (features). Or push a tag `v1.0.1`.
4. The workflow tests, builds, signs, notarises, signs the DMG for Sparkle, uploads it to R2
   (`SkyDrift-1.0.1.dmg` and `SkyDrift.dmg`), makes the GitHub release, and commits the appcast entry;
   Cloudflare republishes the site within a minute or two. Installed copies offer the update within a
   day, or at once from Check for Updates.

**Repositories (14 Dec 2026, owner: "same process as FileCaddy").** `milan458/xmas-mac` is private: the
source, the site and the workflows. `milan458/skydrift-releases` is public: each version as a GitHub release
with its DMG and notes, published by the Release workflow with the `RELEASES_TOKEN` secret (a fine-grained
token with Contents read and write on that repo only). The owner created it on 14 Dec 2026, after 1.0.2;
the "Post a release to skydrift-releases" workflow posts a version released before that from R2. Buyers still download from R2 and update through
the appcast on the site; the DMG needs a licence key, so the public copy gives nothing away. CI builds
only when app code changes (site, docs and Markdown pushes are skipped) to save Actions minutes.

Build numbers come from the run number, so they always go up. Never reuse a version number.
`Copy a release to R2` (`.github/workflows/r2-upload.yml`) moves a release that went to GitHub (before
R2 existed, like 1.0.0) onto R2 and points its appcast entry there.

The plan as first written:

`git tag v1.2.0 && git push --tags` runs `.github/workflows/release.yml`:

1. Run the tests.
2. Build universal, sign with Developer ID, notarise and staple the app.
3. Make, sign, notarise and staple the DMG.
4. Sign the update with Sparkle's key; add the entry to `appcast.xml` with release notes from
   WhatsNew.json.
5. Upload the DMG to R2 (`download.skydriftmac.app/SkyDrift-1.2.0.dmg`, plus `SkyDrift.dmg` for
   the latest).
6. Commit the new `site/appcast.xml` and changelog; Cloudflare publishes them.
7. Tag a GitHub release with the notes, for the record.

Version numbers: `VERSION` from the tag; `BUILD_NUMBER` from the CI run number (bundle.sh already takes
both).

## 7. Order of work

1. Owner: start the Apple enrolment (it can take days); the Cloudflare setup in section 5.
2. ~~Rename from the placeholder to SkyDrift~~ (done).
3. ~~Dodo test-mode brand and products~~ (done); the licence window in the app, tested end to end.
4. Website in `site/` on Cloudflare with the policy pages; then the Dodo live brand and products.
5. Once Apple approves: secrets in GitHub, the release workflow, a notarised DMG checked on a clean Mac.
6. Sparkle and the appcast; ship 1.0.1 to yourself to test an update end to end.
7. What's New sheet and the changelog.
8. Record the launch clips, then launch.
