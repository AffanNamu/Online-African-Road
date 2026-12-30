#!/usr/bin/env bash
# The app for a pretend iPhone, from the Xcode project that Unity made (docs/PHONE_APPS.md). Runs on GitHub's Mac; leaves the app under dd/Build/Products.
# Usage: tools/phones/build_simulator_app.sh <ios-simulator.tar.zst>
set -euo pipefail
zstd -dc "$1" | tar -xf -; rm -f "$1"; cd ios-simulator
find . -name '*.sh' -exec chmod +x {} +; find . -path '*IL2CPP/build*' -type f ! -name '*.*' -exec chmod +x {} +; chmod +x usymtool* 2>/dev/null || true
xcodebuild build -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release -sdk iphonesimulator -destination 'generic/platform=iOS Simulator' -derivedDataPath ../dd ARCHS=arm64 ONLY_ACTIVE_ARCH=NO \
  CODE_SIGNING_ALLOWED=NO COMPILER_INDEX_STORE_ENABLE=NO > ../xcode-sim.log 2>&1 || { grep -E 'error:|fatal|FAILED' ../xcode-sim.log | head -40; tail -40 ../xcode-sim.log; exit 1; }
ls -d ../dd/Build/Products/*-iphonesimulator/*.app
