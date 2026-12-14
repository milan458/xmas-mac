#!/usr/bin/env bash
# Signed, notarised, stapled release: build/<APP_NAME>.app and build/<APP_NAME>.dmg.
#
# Needs, on a Mac with Xcode command line tools:
#   SIGN_IDENTITY   "Developer ID Application: Your Name (TEAMID)", or its SHA-1 (from your keychain)
# and one way to reach the notary service, either
#   NOTARY_PROFILE  a notarytool keychain profile, made once with:
#                   xcrun notarytool store-credentials <profile> --apple-id <id> --team-id <TEAMID>
# or an App Store Connect API key (what .github/workflows/release.yml uses):
#   NOTARY_KEY_PATH (the .p8 file), NOTARY_KEY_ID, NOTARY_ISSUER_ID
# Optional: BUNDLE_ID, VERSION, BUILD_NUMBER (passed to bundle.sh).
#
# Optional: SPARKLE_PUBLIC_KEY, so the app can update itself (bundle.sh). Signing the update and the
# appcast happen in .github/workflows/release.yml.
set -euo pipefail
cd "$(dirname "$0")/.."

: "${SIGN_IDENTITY:?Set SIGN_IDENTITY to your Developer ID Application identity}"
if [[ -n "${NOTARY_KEY_PATH:-}" ]]; then
    : "${NOTARY_KEY_ID:?Set NOTARY_KEY_ID}" "${NOTARY_ISSUER_ID:?Set NOTARY_ISSUER_ID}"
    NOTARY_AUTH=(--key "$NOTARY_KEY_PATH" --key-id "$NOTARY_KEY_ID" --issuer "$NOTARY_ISSUER_ID")
else
    : "${NOTARY_PROFILE:?Set NOTARY_PROFILE, or NOTARY_KEY_PATH, NOTARY_KEY_ID and NOTARY_ISSUER_ID}"
    NOTARY_AUTH=(--keychain-profile "$NOTARY_PROFILE")
fi
APP_NAME="SkyDrift"
APP="build/${APP_NAME}.app"
DMG="build/${APP_NAME}.dmg"

# Sends a file to Apple and waits. On anything but Accepted, prints Apple's log and stops.
notarize() {
    local file="$1" result id status
    result="$(xcrun notarytool submit "$file" "${NOTARY_AUTH[@]}" --wait --output-format json)"
    echo "$result"
    id="$(python3 -c 'import json,sys; print(json.load(sys.stdin).get("id", ""))' <<<"$result")"
    status="$(python3 -c 'import json,sys; print(json.load(sys.stdin).get("status", ""))' <<<"$result")"
    if [[ "$status" != "Accepted" ]]; then
        echo "Notarisation of $file: $status" >&2
        xcrun notarytool log "$id" "${NOTARY_AUTH[@]}" >&2 || true
        exit 1
    fi
}

SIGN_IDENTITY="$SIGN_IDENTITY" scripts/bundle.sh
codesign --verify --strict --deep --verbose=2 "$APP"

# Notarise the app, then staple the ticket so it opens offline.
ZIP="build/${APP_NAME}-notarize.zip"
ditto -c -k --keepParent "$APP" "$ZIP"
notarize "$ZIP"
xcrun stapler staple "$APP"
rm -f "$ZIP"

# Disk image with the app and a link to Applications.
STAGING="$(mktemp -d)"
cp -R "$APP" "$STAGING/"
ln -s /Applications "$STAGING/Applications"
rm -f "$DMG"
hdiutil create -volname "$APP_NAME" -srcfolder "$STAGING" -ov -format UDZO "$DMG"
rm -rf "$STAGING"
codesign --force --timestamp --sign "$SIGN_IDENTITY" "$DMG"
notarize "$DMG"
xcrun stapler staple "$DMG"

spctl --assess --type open --context context:primary-signature --verbose "$DMG"
spctl --assess --type execute --verbose "$APP"
echo "Released $DMG"
