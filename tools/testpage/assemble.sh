#!/usr/bin/env bash
# The test site from a WebGL build: tools/testpage/assemble.sh <build-dir> <pictures-dir> <out-dir>
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$3/cars"; cp -r "$1" "$3/play"; cp "$2"/*.webp "$3/cars/"; cp "$here/index.html" "$here/manifest.webmanifest" "$3/"; cp "$here/play.js" "$3/play/"; printf 'User-agent: *\nDisallow: /\n' > "$3/robots.txt"
size=$(( $(du -sm "$3/play/Build" | cut -f1) + $(du -sm "$3/play/StreamingAssets" 2>/dev/null | cut -f1 || echo 0) )); sed -i "s/SIZE_MB/$size/" "$3/index.html"
sed -i '0,/<head>/s//<head>\n    <script src="play.js"><\/script>\n    <meta name="mobile-web-app-capable" content="yes"><meta name="apple-mobile-web-app-capable" content="yes"><meta name="apple-mobile-web-app-status-bar-style" content="black-translucent">/' "$3/play/index.html"
grep -q 'play.js' "$3/play/index.html"; find "$3" -type f -size +1M -exec ls -la {} +; du -sh "$3"
