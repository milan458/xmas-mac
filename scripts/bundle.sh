#!/usr/bin/env bash
# Build a universal release binary and wrap it in a .app bundle at build/<APP_NAME>.app.
# Signs ad hoc unless SIGN_IDENTITY is set (Developer ID signing and notarisation come in step 13).
set -euo pipefail
cd "$(dirname "$0")/.."

APP_NAME="SkyDrift"
BUNDLE_ID="${BUNDLE_ID:-app.skydriftmac.skydrift}"
VERSION="${VERSION:-0.1.0}"
BUILD_NUMBER="${BUILD_NUMBER:-1}"
SIGN_IDENTITY="${SIGN_IDENTITY:--}"
ARCH_FLAGS=(--arch arm64 --arch x86_64)              # Intel support is still an open question

swift build -c release "${ARCH_FLAGS[@]}"
BIN_DIR="$(swift build -c release "${ARCH_FLAGS[@]}" --show-bin-path)"

APP="build/${APP_NAME}.app"
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
# The Swift target keeps its internal name, CozyApp; the binary takes the product name.
cp "$BIN_DIR/CozyApp" "$APP/Contents/MacOS/$APP_NAME"
# Finished pictures and clips (docs/assets.md). Loaded from Contents/Resources/Toys.
cp -R Sources/CozyApp/Resources/Toys "$APP/Contents/Resources/Toys"
# App icon, made by design/logo (brand.py, render.js, pack.py).
cp Packaging/AppIcon.icns "$APP/Contents/Resources/AppIcon.icns"
sed -e "s/__APP_NAME__/${APP_NAME}/g" \
    -e "s/__BUNDLE_ID__/${BUNDLE_ID}/g" \
    -e "s/__VERSION__/${VERSION}/g" \
    -e "s/__BUILD__/${BUILD_NUMBER}/g" \
    Packaging/Info.plist > "$APP/Contents/Info.plist"

# A secure timestamp is needed for notarisation; ad hoc signatures cannot have one.
TIMESTAMP=()
if [[ "$SIGN_IDENTITY" != "-" ]]; then TIMESTAMP=(--timestamp); fi

# The screen saver, offered from Settings > Holidays. Signed before the app that contains it.
SAVER="$APP/Contents/Resources/${APP_NAME}.saver"
mkdir -p "$SAVER/Contents/MacOS"
cp "$BIN_DIR/libCozySaver.dylib" "$SAVER/Contents/MacOS/CozySaver"
# Painted scenes (Assets/SaverScenes, <season>_<name>.jpg) and the petals and leaves that fall over them.
mkdir -p "$SAVER/Contents/Resources/Scenes" "$SAVER/Contents/Resources/Particles"
cp Assets/SaverScenes/*.jpg "$SAVER/Contents/Resources/Scenes/"
cp Sources/CozyApp/Resources/Toys/{leaf,petal,blossom}_*.png "$SAVER/Contents/Resources/Particles/"
sed -e "s/__BUNDLE_ID__/${BUNDLE_ID}.saver/g" \
    -e "s/__VERSION__/${VERSION}/g" \
    -e "s/__BUILD__/${BUILD_NUMBER}/g" \
    Packaging/Saver-Info.plist > "$SAVER/Contents/Info.plist"
codesign --force --options runtime "${TIMESTAMP[@]+"${TIMESTAMP[@]}"}" --sign "$SIGN_IDENTITY" "$SAVER"
codesign --force --options runtime --entitlements Packaging/SkyDrift.entitlements \
    "${TIMESTAMP[@]+"${TIMESTAMP[@]}"}" --sign "$SIGN_IDENTITY" "$APP"
echo "Built $APP"
