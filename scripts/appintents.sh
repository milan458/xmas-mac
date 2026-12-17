#!/usr/bin/env bash
# Shortcuts and Siri find an app's actions (Sources/CozyApp/System/Intents.swift) through
# Contents/Resources/Metadata.appintents, which Xcode makes and `swift build` does not. This makes it
# the way Xcode does: compile once more with the constant values written out, then run Apple's
# appintentsmetadataprocessor. Called by bundle.sh; if it fails the app still works, and skydrift://
# links still do everything, but the actions don't appear in Shortcuts.
set -euo pipefail
cd "$(dirname "$0")/.."

APP="$1"
BUNDLE_ID="$2"
WORK=".build/appintents"
rm -rf "$WORK"
mkdir -p "$WORK"

cat > "$WORK/protocols.json" <<'JSON'
["AppIntent", "EntityQuery", "AppEntity", "TransientEntity", "AppEnum", "AppShortcutProviding",
 "AppShortcutsProvider", "AnyResolverProviding", "AppIntentsPackage", "DynamicOptionsProvider",
 "SetFocusFilterIntent", "_IntentValueRepresentable", "_AssistantIntentsProvider"]
JSON

# First choice: let Xcode build the app target once with constant values on. Its own "Extract app
# intents metadata" step then writes Metadata.appintents, exactly as for an Xcode project. The app's
# binary still comes from bundle.sh; the metadata names types, which are the same in both builds.
if xcodebuild -scheme CozyApp -destination 'generic/platform=macOS' -configuration Release \
       -derivedDataPath "$WORK/xcode" ARCHS=arm64 ONLY_ACTIVE_ARCH=NO \
       SWIFT_ENABLE_EMIT_CONST_VALUES=YES CODE_SIGNING_ALLOWED=NO build -quiet; then
    FOUND="$(find "$WORK/xcode" -type d -name Metadata.appintents | head -1)"
    if [[ -n "$FOUND" ]]; then
        echo "Found $FOUND"
        rm -rf "$APP/Contents/Resources/Metadata.appintents"
        ditto "$FOUND" "$APP/Contents/Resources/Metadata.appintents"
        ls -la "$APP/Contents/Resources/Metadata.appintents"
        exit 0
    fi
    echo "xcodebuild made no Metadata.appintents; const values it wrote:" >&2
    find "$WORK/xcode" -name '*.swiftconstvalues' | head -5 >&2
else
    echo "xcodebuild could not build the app target" >&2
fi

# Fallback: one arm64 build in its own folder, with the CozyApp module's constant values written out.
CONST="$PWD/$WORK/CozyApp.swiftconstvalues"
swift build -c release --arch arm64 --scratch-path "$WORK/build" --product CozyApp \
    -Xswiftc -emit-const-values-path -Xswiftc "$CONST" \
    -Xswiftc -Xfrontend -Xswiftc -const-gather-protocols-file -Xswiftc -Xfrontend -Xswiftc "$PWD/$WORK/protocols.json"
BIN="$(swift build -c release --arch arm64 --scratch-path "$WORK/build" --show-bin-path)/CozyApp"
[[ -s "$CONST" ]] || { echo "no constant values were written" >&2; exit 1; }
echo "Constant values: $(wc -c < "$CONST") bytes; AppIntents in them: $(grep -c AppIntent "$CONST" || true)"
otool -L "$BIN" | grep -i appintents || echo "the binary does not link AppIntents.framework" >&2

find "$PWD/Sources/CozyApp" -name '*.swift' > "$WORK/sources.txt"
echo "$CONST" > "$WORK/constvalues.txt"
: > "$WORK/metadata.txt"
: > "$WORK/static-metadata.txt"

DEVELOPER_DIR="$(xcode-select -p)"
XCODE_BUILD="$(xcodebuild -version | awk '/Build version/ {print $3}')"
xcrun appintentsmetadataprocessor \
    --toolchain-dir "$DEVELOPER_DIR/Toolchains/XcodeDefault.xctoolchain" \
    --module-name CozyApp \
    --sdk-root "$(xcrun --sdk macosx --show-sdk-path)" \
    --xcode-version "$XCODE_BUILD" \
    --platform-family macOS \
    --deployment-target 14.0 \
    --bundle-identifier "$BUNDLE_ID" \
    --output "$APP/Contents/Resources" \
    --target-triple arm64-apple-macos14.0 \
    --binary-file "$BIN" \
    --dependency-file "$WORK/appintents.d" \
    --stringsdata-file "$WORK/ExtractedAppShortcutsMetadata.stringsdata" \
    --source-file-list "$WORK/sources.txt" \
    --metadata-file-list "$WORK/metadata.txt" \
    --static-metadata-file-list "$WORK/static-metadata.txt" \
    --swift-const-vals-list "$WORK/constvalues.txt" \
    --compile-time-extraction \
    --deployment-aware-processing

ls "$APP/Contents/Resources/Metadata.appintents"
