# Release plan: notarisation, payments, updates, What's New, website

Written 13 Dec 2026. Nothing here is built yet except where it says so. "CozyApp" and
`com.example.cozyapp` are still placeholders: the name, bundle id and domain come first, because the
certificate, the Dodo brand, the update feed and the website all carry them.

## 0. Decisions only the owner can make (blocking)

| # | Decision | Why it blocks | Suggested default |
|---|---|---|---|
| 1 | Product name, bundle id, domain | Signed into the app, the update feed URL and the website; changing them later breaks updates | Name first; bundle id `com.<yourcompany>.<name>`; a `.app` or `.com` domain |
| 2 | Apple Developer Program ($99/year) | No notarisation without it; buyers would have to bypass Gatekeeper | Join as an organisation if you have one (the name shows as the developer) |
| 3 | Trial | Decides the first-run flow | 7 days, everything works, then snow pauses with a "Buy" sheet |
| 4 | Macs per key | Dodo activation limit | 3 (your other products use 3 and 5) |
| 5 | Refund window | Website terms and Dodo settings | 14 days, no questions |
| 6 | Intel Macs | The build is universal today; dropping Intel halves the test matrix | Keep universal: it costs nothing so far |
| 7 | Support email | Website, Dodo brand, MET Norway weather contact | One address used for all three |

## 1. Notarisation (Apple)

What the owner does once:
1. Join the Apple Developer Program.
2. In Xcode > Settings > Accounts (or developer.apple.com), create a **Developer ID Application**
   certificate. Export it with its private key as a .p12 with a password.
3. In App Store Connect > Users and Access > Integrations, create an **App Store Connect API key**
   (role Developer) for `notarytool`. Download the .p8 once; note the Key ID and Issuer ID.
4. Add GitHub Actions secrets: `DEVELOPER_ID_P12` (base64), `DEVELOPER_ID_P12_PASSWORD`,
   `NOTARY_KEY_P8` (base64), `NOTARY_KEY_ID`, `NOTARY_ISSUER_ID`.

What CI then does on every release tag (I build this):
1. Import the certificate into a temporary keychain.
2. `scripts/bundle.sh` with `SIGN_IDENTITY="Developer ID Application: …"`: it already signs with the
   hardened runtime and a timestamp, the screen saver first, then the app. Sparkle's framework gets
   signed inside-out too (section 3).
3. `xcrun notarytool submit CozyApp.zip --wait`, then `xcrun stapler staple CozyApp.app`.
4. Make the DMG (app plus an Applications link and a background), sign it, notarise it, staple it.
5. Check with `spctl -a -vv` and `codesign --verify --deep --strict` before publishing.

Entitlements stay minimal: location only (live weather). The app is not sandboxed, which is fine for
direct sale and needed for reading window positions and setting the desktop picture.

## 2. Payments and licences (Dodo Payments)

Same pattern as your other products in the Dodo account (one-time price, licence-key entitlement with
automatic fulfilment and an activation limit):

1. **Brand** for this app (name, support email, website URL), so the card statement and emails say the
   app's name.
2. **Product**: one-time $9.99, tax category digital products, licence-key entitlement, automatic
   fulfilment, activation limit from decision 4, and an activation message such as "Open the app,
   click Enter Licence, and paste this key."
3. **Checkout link** on the website's Buy button. Dodo is the merchant of record, so it handles tax/VAT,
   receipts and refunds.
4. **In the app** (I build this):
   - First launch starts the trial; the panel shows "Trial: N days left · Buy · Enter licence".
   - Enter licence: the key goes to Dodo's public licence **activate** endpoint with the Mac's name as
     the instance name. The key and the returned instance id go into the Keychain.
   - On launch, at most once a week, **validate**. Offline is fine for 30 days, so a Mac without a
     network never loses the app.
   - Settings > Licence: shows the key's last 4 characters, and **Deactivate this Mac**, which frees the
     seat for another Mac.
   - A refunded or disabled key fails validation; the app goes back to the "Buy" state, but keeps the
     user's settings.
   - All of it is tested against `test.dodopayments.com` first, then switched to live.
5. Later, optional: a Dodo webhook to a tiny Netlify function for "lost my key" emails. Dodo's own
   customer portal may be enough.

The licence logic is platform independent, so it lives in CozyKit (key format, grace period, trial
clock) with tests; the network and Keychain parts go in CozyApp.

## 3. Updates (Sparkle 2)

Sparkle is the standard for apps sold outside the App Store.

- Added as a Swift package. `bundle.sh` copies `Sparkle.framework` into `Contents/Frameworks` and signs
  it before the app.
- One EdDSA key pair (Sparkle's `generate_keys`): the public key goes in Info.plist (`SUPublicEDKey`),
  the private key in a GitHub secret. Every update is signed with it, so nobody can push a fake update
  even if the website were hacked.
- Feed: `https://<domain>/appcast.xml` (`SUFeedURL`). Checks once a day in the background and installs
  on quit, with "Check for Updates…" in the panel menu and in Settings.
- Each release in the appcast carries its release notes (HTML), which Sparkle shows in its update
  window.
- Licences: every 1.x update is free (matches "pay once"). A future 2.0 could be a paid upgrade; the
  appcast can mark 2.0 as needing a new key, so 1.x owners are not upgraded by surprise.

## 4. What's New

One source, three places. `Sources/CozyApp/Resources/WhatsNew.json` lists each version's changes
(title, SF Symbol, one sentence, optional short clip):

1. **In the app**: after an update, the first time the panel opens it shows a small "What's new in
   1.2" sheet (3–5 items, each with an icon), once per version. Settings > About has "What's New" to
   see it again, and the full history.
2. **Sparkle's update window**: CI turns the same entries into the appcast's release notes.
3. **Website changelog page**: CI renders the same file.

## 5. Website

A static site on Netlify (as your other brands use), in this repo under `site/`, deployed by CI:

- **Home**: a hero loop (the screen recordings made for Reels/TikTok), the features as short muted
  loops (snow on windows, plough, Santa, bury and frost, seasons, screen saver), price, **Buy $9.99**
  (Dodo checkout) and **Download free trial** (the DMG).
- **Changelog** (from What's New), **Privacy** (no account, no analytics; location only for live
  weather and rounded to about a kilometre; no screen recording, ever), **Terms and refunds**,
  **Support** (email, and how to move a licence to a new Mac).
- Hosts `appcast.xml` and the DMG. A DMG is about 20 MB, which Netlify serves fine. Move to a CDN
  bucket only if traffic needs it.
- Dodo's brand verification wants the website live with the policies on it, so the site goes up
  before the live switch.

## 6. The release workflow (one tag, everything else automatic)

`git tag v1.2.0 && git push --tags` runs `.github/workflows/release.yml`:

1. Run the tests.
2. Build universal, sign with Developer ID, notarise and staple the app.
3. Make, sign, notarise and staple the DMG.
4. Sign the update with Sparkle's key; add the entry to `appcast.xml` with release notes from
   WhatsNew.json.
5. Render the changelog page and deploy the site (Netlify token in a secret).
6. Attach the DMG to a GitHub release, for the record.

Version numbers: `VERSION` from the tag; `BUILD_NUMBER` from the CI run number (bundle.sh already takes
both).

## 7. Order of work

1. Owner: decisions 1–7, Apple Developer account and the secrets in section 1.
2. Rename from the placeholder to the real name and bundle id (one commit).
3. Release workflow with signing and notarisation; check a notarised DMG opens on a clean Mac with no
   warnings.
4. Sparkle and the appcast; ship 1.0.1 to yourself to test an update end to end.
5. Licence and trial against Dodo test mode; then the Dodo brand and product.
6. What's New sheet and the changelog.
7. Website on Netlify; Dodo live mode once the site and policies are up.
8. Record the launch clips, then launch.
