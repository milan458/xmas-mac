#!/usr/bin/env bash
# Signed, notarised, stapled release: build/<APP_NAME>.app and build/<APP_NAME>.dmg.
#
# Needs, on a Mac with Xcode command line tools:
#   SIGN_IDENTITY   "Developer ID Application: Your Name (TEAMID)"   (from your keychain)
#   NOTARY_PROFILE  a notarytool keychain profile, made once with:
#                   xcrun notarytool store-credentials <profile> --apple-id <id> --team-id <TEAMID>
# Optional: BUNDLE_ID, VERSION, BUILD_NUMBER (passed to bundle.sh).
#
# The product name, bundle id, licence checks and update feed (Sparkle) are still open
# (docs/PLAN.md, section 9); this script only signs and notarises what bundle.sh builds.
set -euo pipefail
cd "$(dirname "$0")/.."

: "${SIGN_IDENTITY:?Set SIGN_IDENTITY to your Developer ID Application identity}"
: "${NOTARY_PROFILE:?Set NOTARY_PROFILE to a notarytool keychain profile}"
APP_NAME="CozyApp"
APP="build/${APP_NAME}.app"
DMG="build/${APP_NAME}.dmg"

SIGN_IDENTITY="$SIGN_IDENTITY" scripts/bundle.sh
codesign --verify --strict --deep --verbose=2 "$APP"

# Notarise the app, then staple the ticket so it opens offline.
ZIP="build/${APP_NAME}-notarize.zip"
ditto -c -k --keepParent "$APP" "$ZIP"
xcrun notarytool submit "$ZIP" --keychain-profile "$NOTARY_PROFILE" --wait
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
xcrun notarytool submit "$DMG" --keychain-profile "$NOTARY_PROFILE" --wait
xcrun stapler staple "$DMG"

spctl --assess --type open --context context:primary-signature --verbose "$DMG" || true
spctl --assess --type execute --verbose "$APP"
echo "Released $DMG"
