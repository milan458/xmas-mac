#!/usr/bin/env bash
# Build a universal release binary and wrap it in a .app bundle at build/<APP_NAME>.app.
# Signs ad hoc unless SIGN_IDENTITY is set (Developer ID signing and notarisation come in step 13).
set -euo pipefail
cd "$(dirname "$0")/.."

APP_NAME="CozyApp"                                   # placeholder until the owner picks a name
BUNDLE_ID="${BUNDLE_ID:-com.example.cozyapp}"        # placeholder until the owner picks one
VERSION="${VERSION:-0.1.0}"
BUILD_NUMBER="${BUILD_NUMBER:-1}"
SIGN_IDENTITY="${SIGN_IDENTITY:--}"
ARCH_FLAGS=(--arch arm64 --arch x86_64)              # Intel support is still an open question

swift build -c release "${ARCH_FLAGS[@]}"
BIN_DIR="$(swift build -c release "${ARCH_FLAGS[@]}" --show-bin-path)"

APP="build/${APP_NAME}.app"
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp "$BIN_DIR/$APP_NAME" "$APP/Contents/MacOS/$APP_NAME"
# Finished pictures and clips (docs/assets.md). Loaded from Contents/Resources/Toys.
cp -R Sources/CozyApp/Resources/Toys "$APP/Contents/Resources/Toys"
sed -e "s/__APP_NAME__/${APP_NAME}/g" \
    -e "s/__BUNDLE_ID__/${BUNDLE_ID}/g" \
    -e "s/__VERSION__/${VERSION}/g" \
    -e "s/__BUILD__/${BUILD_NUMBER}/g" \
    Packaging/Info.plist > "$APP/Contents/Info.plist"

# A secure timestamp is needed for notarisation; ad hoc signatures cannot have one.
TIMESTAMP=()
if [[ "$SIGN_IDENTITY" != "-" ]]; then TIMESTAMP=(--timestamp); fi
codesign --force --options runtime --entitlements Packaging/CozyApp.entitlements \
    "${TIMESTAMP[@]+"${TIMESTAMP[@]}"}" --sign "$SIGN_IDENTITY" "$APP"
echo "Built $APP"
