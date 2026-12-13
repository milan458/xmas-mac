#!/usr/bin/env bash
# Build the bundle and launch it, quitting any copy that is already running.
set -euo pipefail
cd "$(dirname "$0")/.."
./scripts/bundle.sh
pkill -x SkyDrift 2>/dev/null || true
open build/SkyDrift.app
