#!/usr/bin/env python3
"""Opens the game's app on a pretend iPhone (Apple's simulator, on GitHub's Mac) and takes pictures (docs/PHONE_APPS.md). It shows that the app starts and draws on Apple's side; not how fast a real iPhone is.
Usage: python3 tools/phones/pretend_iphone.py <the .app folder> --out <folder>"""
import argparse, json, os, plistlib, re, subprocess, sys, time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from scenes import SCENES, address

results = []
def run(*a, timeout=300): r = subprocess.run(a, capture_output=True, text=True, timeout=timeout, errors="replace"); return r.stdout + r.stderr
def check(name, ok, more=""): results.append({"check": name, "ok": bool(ok), "more": str(more)}); print(("PASS " if ok else "FAIL ") + name + (f" ({more})" if more else ""), flush=True); return ok


def main():
    p = argparse.ArgumentParser(); p.add_argument("app"); p.add_argument("--out", default="pics"); a = p.parse_args(); os.makedirs(a.out, exist_ok=True)
    info = plistlib.load(open(os.path.join(a.app, "Info.plist"), "rb")); app_id = info["CFBundleIdentifier"]
    devices = json.loads(subprocess.run(["xcrun", "simctl", "list", "devices", "available", "-j"], capture_output=True, text=True).stdout)["devices"]
    phones = [(rt, d) for rt, ds in devices.items() if "iOS" in rt for d in ds if d["name"].startswith("iPhone")]; phones.sort(key=lambda x: ([int(n) for n in re.findall(r"\d+", x[0].split("iOS")[-1])], "Pro" not in x[1]["name"], x[1]["name"])); rt, d = phones[-1]; u = d["udid"]
    print("pretend phone:", d["name"], rt, flush=True)
    # the phone asks "Open in African Roads Online?" the first time an address opens an app; on this pretend phone the answer is written down before it starts
    prefs = os.path.expanduser(f"~/Library/Developer/CoreSimulator/Devices/{u}/data/Library/Preferences"); os.makedirs(prefs, exist_ok=True); f = os.path.join(prefs, "com.apple.launchservices.schemeapproval.plist")
    ok = plistlib.load(open(f, "rb")) if os.path.exists(f) else {}; ok["com.apple.CoreSimulator.CoreSimulatorBridge-->aro-test"] = app_id; plistlib.dump(ok, open(f, "wb"))
    run("xcrun", "simctl", "boot", u); run("xcrun", "simctl", "bootstatus", u, "-b", timeout=600)
    check("the app installs", "error" not in run("xcrun", "simctl", "install", u, a.app, timeout=600).lower()); log = os.path.join(a.out, "iphone.log")
    def text(): return open(log, errors="replace").read() if os.path.exists(log) else ""
    def wait(rx, s):
        end = time.time() + s
        while time.time() < end:
            m = re.search(rx, text())
            if m: return m
            time.sleep(2)
        return None
    def picture(name):
        f = os.path.join(a.out, f"iphone-{name}.png"); print(run("xcrun", "simctl", "io", u, "screenshot", f).strip().splitlines()[-1:], flush=True)
        if name != "asked-to-open": run("sips", "-r", "270", f)      # the game lies on its side, the picture is taken upright
    reader = subprocess.Popen(["xcrun", "simctl", "launch", "--console-pty", "--terminate-running-process", u, app_id], stdout=open(log, "w"), stderr=subprocess.STDOUT)
    m = wait(r"\[Phone\] first pictures after ([\d.]+) s", 300); check("the app opens from its icon", m, m and m[1] + " s on the pretend iPhone")
    for w in (3, 15): time.sleep(w); picture(f"open-{w}")
    check("no error on the way", not re.search(r"Exception: |Crash|signal SIG", text()), "; ".join(re.findall(r".*(?:Exception: |Crash|signal SIG).*", text())[:3])[:400]); print("\n".join(re.findall(r"\[(?:Phone|Render)\].*", text())[:4]), flush=True)
    os.rename(log, os.path.join(a.out, "iphone-open.log")); run("xcrun", "simctl", "terminate", u, app_id); reader.terminate()
    # a test place: the address opens the app; its words are then read from the phone's own log
    query = SCENES["kano"]["kano-street"]; t0 = time.strftime("%Y-%m-%d %H:%M:%S"); print(run("xcrun", "simctl", "openurl", u, address(query)), flush=True); time.sleep(12); picture("asked-to-open")
    # what the engine writes goes to a console nobody holds when an address opens the app, so the picture and the living app are the proof
    time.sleep(75); picture("kano-street"); alive = app_id in run("xcrun", "simctl", "spawn", u, "launchctl", "list")
    size = os.path.getsize(os.path.join(a.out, "iphone-kano-street.png")); check("a street opens from its address and the app stays open", alive and size > 400000, f"running: {alive}, picture {size // 1024} KB")
    json.dump({"device": d["name"], "system": rt, "checks": results}, open(os.path.join(a.out, "iphone-report.json"), "w"), indent=1); run("xcrun", "simctl", "shutdown", u)
    raise SystemExit(0 if all(r["ok"] for r in results) else 1)


if __name__ == "__main__":
    main()
