#!/usr/bin/env python3
"""What an Android app of the game holds, how large it is, and whether it meets what Google Play asks (docs/PHONE_APPS.md). Exit 1 when a rule is broken.
Usage: python3 tools/phones/check_apk.py <app.apk> [--json out.json]      (aapt2 and apksigner from the Android SDK are used when they are there)"""
import argparse, glob, json, os, re, struct, subprocess, zipfile

ALLOWED = {"android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE", "android.permission.WAKE_LOCK", "android.permission.VIBRATE"}


def load_align(data):
    """The largest page size every loaded part of a 64-bit library is laid out for."""
    if data[:4] != b"\x7fELF" or data[4] != 2: return None
    off, size, n = struct.unpack_from("<Q", data, 32)[0], struct.unpack_from("<H", data, 54)[0], struct.unpack_from("<H", data, 56)[0]
    aligns = [struct.unpack_from("<Q", data, off + i * size + 48)[0] for i in range(n) if struct.unpack_from("<I", data, off + i * size)[0] == 1]
    return min(aligns) if aligns else None


def tool(name):
    found = sorted(glob.glob(os.path.join(os.environ.get("ANDROID_HOME", "/usr/local/lib/android/sdk"), "build-tools", "*", name))); return found[-1] if found else None


def main():
    p = argparse.ArgumentParser(); p.add_argument("apk"); p.add_argument("--json"); a = p.parse_args()
    z = zipfile.ZipFile(a.apk); out = {"file": os.path.basename(a.apk), "download_mb": round(os.path.getsize(a.apk) / 1048576, 1)}; bad = []; groups = {}
    for i in z.infolist():
        n = i.filename; g = "the engine and the game's code" if n.startswith("lib/") else "models, pictures, sounds" if n.startswith("assets/bin/Data") else "road photographs and songs" if n.startswith("assets/") else "the rest"
        groups[g] = groups.get(g, 0) + i.compress_size
    out["parts_mb"] = {k: round(v / 1048576, 1) for k, v in sorted(groups.items(), key=lambda kv: -kv[1])}
    out["largest_files_mb"] = {i.filename: round(i.compress_size / 1048576, 1) for i in sorted(z.infolist(), key=lambda i: -i.compress_size)[:10]}
    libs = {i.filename: load_align(z.read(i)) for i in z.infolist() if re.match(r"lib/(arm64-v8a|x86_64)/.*\.so$", i.filename)}
    if not libs: bad.append("no 64-bit code: Google Play refuses it")
    small = [n for n, al in libs.items() if al is not None and al < 16384]; out["ready_for_16kb_pages"] = not small
    if small: bad.append("not laid out for 16 KB pages: " + ", ".join(small))
    if tool("aapt2"):
        t = subprocess.run([tool("aapt2"), "dump", "badging", a.apk], capture_output=True, text=True).stdout; g = lambda rx: (re.search(rx, t) or [None, None])[1]
        out.update(name=g(r"application-label:'([^']*)'"), app_id=g(r"package: name='([^']*)'"), version=g(r"versionName='([^']*)'"), number=g(r"versionCode='([^']*)'"), oldest_android_api=g(r"(?:minSdkVersion|sdkVersion):'([^']*)'"), made_for_android_api=g(r"targetSdkVersion:'([^']*)'"),
                   asks_for=sorted(set(re.findall(r"uses-permission: name='([^']*)'", t))))
        own = [x for x in out["asks_for"] if x not in ALLOWED and not x.startswith(out["app_id"] or "?")]
        if own: bad.append("asks the player for more than a game needs: " + ", ".join(own))
        if int(out["made_for_android_api"] or 0) < 36: bad.append("made for an older Android than Google Play takes (36)")
    if tool("apksigner"):
        s = subprocess.run([tool("apksigner"), "verify", "--print-certs", a.apk], capture_output=True, text=True); out["signed_by"] = (re.search(r"certificate DN: (.*)", s.stdout) or [None, "?"])[1]
        out["signature"] = (re.search(r"SHA-256 digest: (\w{16})", s.stdout) or [None, "?"])[1]
        if s.returncode: bad.append("the signature is not valid: " + s.stderr[:200])
    out["problems"] = bad; print(json.dumps(out, indent=1))
    if a.json: json.dump(out, open(a.json, "w"), indent=1)
    raise SystemExit(1 if bad else 0)


if __name__ == "__main__":
    main()
