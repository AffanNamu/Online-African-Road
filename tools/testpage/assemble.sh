#!/usr/bin/env bash
# The test site from a WebGL build: tools/testpage/assemble.sh <build-dir> <pictures-dir> <out-dir>
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$3/cars"; cp -r "$1" "$3/play"; cp "$2"/*.webp "$3/cars/"; cp "$here/index.html" "$here/manifest.webmanifest" "$3/"; cp "$here/play.js" "$here/watch.js" "$here/store.js" "$3/play/"; cp "$here/store.js" "$3/"; printf 'User-agent: *\nDisallow: /\n' > "$3/robots.txt"
# the big files in pieces that a phone keeps; Unity's own second copy of them (its "data caching") is switched off, because it would hold the whole file in memory once more
node "$here/pack.js" "$3/play"; sed -i "s/var config = {/var config = { cacheControl: function () { return \"no-store\"; },/" "$3/play/index.html"; grep -q "no-store" "$3/play/index.html"
sed -i '0,/<head>/s//<head>\n    <script src="store.js"><\/script><script src="watch.js"><\/script><script src="play.js"><\/script>\n    <meta name="mobile-web-app-capable" content="yes"><meta name="apple-mobile-web-app-capable" content="yes"><meta name="apple-mobile-web-app-status-bar-style" content="black-translucent">/' "$3/play/index.html"
grep -q 'play.js' "$3/play/index.html"; find "$3" -type f -size +1M -exec ls -la {} +; du -sh "$3"
