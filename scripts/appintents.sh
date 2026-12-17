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

# One arm64 build in its own folder, with the CozyApp module's constant values written out, and the
# linker's dependency info: the processor reads that to see the app links AppIntents.framework.
CONST="$PWD/$WORK/CozyApp.swiftconstvalues"
swift build -c release --arch arm64 --scratch-path "$WORK/build" --product CozyApp \
    -Xswiftc -emit-const-values-path -Xswiftc "$CONST" \
    -Xswiftc -Xfrontend -Xswiftc -const-gather-protocols-file -Xswiftc -Xfrontend -Xswiftc "$PWD/$WORK/protocols.json" \
    -Xlinker -dependency_info -Xlinker "$PWD/$WORK/link_dependency_info.dat"
BIN="$(swift build -c release --arch arm64 --scratch-path "$WORK/build" --show-bin-path)/CozyApp"
[[ -s "$CONST" ]] || { echo "no constant values were written" >&2; exit 1; }
[[ -s "$WORK/link_dependency_info.dat" ]] || { echo "the linker wrote no dependency info" >&2; exit 1; }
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
    --dependency-file "$WORK/link_dependency_info.dat" \
    --stringsdata-file "$WORK/ExtractedAppShortcutsMetadata.stringsdata" \
    --source-file-list "$WORK/sources.txt" \
    --metadata-file-list "$WORK/metadata.txt" \
    --static-metadata-file-list "$WORK/static-metadata.txt" \
    --swift-const-vals-list "$WORK/constvalues.txt" \
    --compile-time-extraction \
    --deployment-aware-processing

# What Shortcuts will see, for the build log.
/usr/bin/python3 - "$APP/Contents/Resources/Metadata.appintents/extract.actionsdata" <<'PY'
import json, sys
data = json.load(open(sys.argv[1]))
actions = data.get("actions", {})
print("Shortcuts actions:", ", ".join(sorted(actions)) or "none")
print("Enums:", ", ".join(sorted(e.get("identifier", "?") for e in data.get("enums", []))) or "none")
print("App shortcuts:", len(data.get("autoShortcuts", [])))
PY
