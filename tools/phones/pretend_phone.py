#!/usr/bin/env python3
"""Installs the game's app on a pretend Android phone, opens it the way a player does, drives with a thumb on the glass, and takes pictures (docs/PHONE_APPS.md).
The pretend phone draws with the machine's processor, about a picture a second: its times say whether something broke, not how fast a real phone is.
Usage: python3 tools/phones/pretend_phone.py <app.apk> open|kano|lagos --out <folder>      (after the workflow made an emulator called "phone")"""
import argparse, json, os, re, subprocess, sys, time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from scenes import SCENES, address

SDK = os.environ.get("ANDROID_HOME", "/usr/local/lib/android/sdk"); ADB = f"{SDK}/platform-tools/adb"
results = []; READY = r"\[Drive\] ground ready|\[Race\] "


def adb(*a, text=True, timeout=120): return subprocess.run([ADB, *a], capture_output=True, text=text, timeout=timeout, **({"errors": "replace"} if text else {})).stdout
def check(name, ok, more=""): results.append({"check": name, "ok": bool(ok), "more": str(more)}); print(("PASS " if ok else "FAIL ") + name + (f" ({more})" if more else ""), flush=True); return ok


class Phone:
    def __init__(self, out, gpu):
        self.gpu = gpu; self.out = out; os.makedirs(out, exist_ok=True); self.log_path = os.path.join(out, "phone.log"); self.scale = 2.0; self.height = 720; self.places = {}

    def boot(self):
        self.emu = subprocess.Popen([f"{SDK}/emulator/emulator", "-avd", "phone", "-no-window", "-no-audio", "-no-boot-anim", "-no-snapshot", "-gpu", self.gpu, "-memory", "4096", "-cores", "4"], stdout=open(os.path.join(self.out, "emulator.log"), "w"), stderr=subprocess.STDOUT)
        for _ in range(100):
            if adb("shell", "getprop", "sys.boot_completed").strip() == "1": break
            if self.emu.poll() is not None: raise SystemExit("the pretend phone stopped: " + open(os.path.join(self.out, "emulator.log")).read()[-3000:])
            time.sleep(3)
        else: raise SystemExit("the pretend phone never started: " + open(os.path.join(self.out, "emulator.log")).read()[-3000:])
        time.sleep(8); adb("shell", "settings", "put", "global", "window_animation_scale", "0"); adb("shell", "settings", "put", "secure", "immersive_mode_confirmations", "confirmed"); adb("logcat", "-G", "16M")

    def install(self, apk):
        t = time.time(); r = subprocess.run([ADB, "install", "-r", "-g", apk], capture_output=True, text=True, timeout=600); check("the app installs", "Success" in r.stdout, (r.stdout + r.stderr).strip()[-200:]); return time.time() - t

    def log(self): return adb("logcat", "-d", "-v", "epoch", "-s", "Unity:V", "AndroidRuntime:E", "DEBUG:F", "ActivityTaskManager:I", "ActivityManager:W", timeout=60)

    def open(self, app, url=None, extra=None):
        adb("shell", "am", "force-stop", app); adb("logcat", "-c"); self.app = app; t = time.time()
        if url: cmd = f"am start -a android.intent.action.VIEW -d '{url}' -p {app}"
        else: cmd = f"am start -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -n {app}/com.unity3d.player.UnityPlayerActivity"
        if extra: cmd += f" -e unity '{extra}'"
        r = adb("shell", cmd); print(r.strip(), flush=True); return t

    def wait(self, pattern, seconds):
        end = time.time() + seconds
        while time.time() < end:
            m = re.search(pattern, self.log())
            if m: return m
            if self.emu.poll() is not None: raise SystemExit(f"the pretend phone itself stopped (code {self.emu.returncode}): the app had no part in that")
            if not adb("shell", "pidof", self.app).strip() and time.time() > end - seconds + 20: print("the app is no longer running", flush=True); return None
            time.sleep(2)
        return None

    def picture(self, name):
        data = adb("exec-out", "screencap", "-p", text=False)
        if not data: check(f"picture {name}", False, f"the pretend phone gave none (its program: {self.emu.poll()})"); return 0
        with open(os.path.join(self.out, f"android-{name}.png"), "wb") as f: f.write(data)
        print(f"  picture {name}: {len(data) // 1024} KB", flush=True); return len(data)

    def read_places(self):
        log = self.log(); s = re.findall(r"\[Touch\] screen (\d+)x(\d+) = (\d+)x(\d+) points", log); l = re.findall(r"\[Touch\] places (.*)", log)
        if s: self.height = int(s[-1][1]); self.scale = int(s[-1][0]) / int(s[-1][2])
        if l: self.places = {m[0]: tuple(map(int, m[1:3])) for m in re.findall(r"(\w+)=([-\d]+),([-\d]+),([-\d]+),([-\d]+)", l[-1])}
        return self.places

    def finger(self, what, place, up=0):
        x, y = self.places[place]; adb("shell", "input", "motionevent", what, str(int(x * self.scale)), str(int(self.height - (y + up) * self.scale)))


def main():
    p = argparse.ArgumentParser(); p.add_argument("apk"); p.add_argument("part"); p.add_argument("--out", default="pics"); p.add_argument("--gpu", default="lavapipe", help="how the pretend phone draws"); p.add_argument("--with", dest="extra", default=None, help="words for the engine, such as force-vulkan"); a = p.parse_args()
    phone = Phone(a.out, a.gpu); phone.boot(); numbers = {}; phone.install(a.apk)
    app = adb("shell", "pm", "list", "packages", "africanroads").strip().split(":")[-1] or "com.africanroadsonline.test"; extra = "-" + a.extra if a.extra else None
    try:
        if a.part == "first":
            # the very first start after installing is the one every new player sees: install, open, remove, eight times; the phone itself says why an app ended
            times = []
            for n in range(8):
                if n: adb("uninstall", app); phone.install(a.apk)
                phone.open(app); m = phone.wait(r"\[Phone\] first pictures after ([\d.]+) s", 60); times.append(float(m[1]) if m else None); why = adb("shell", "dumpsys", "activity", "exit-info", app)
                open(os.path.join(a.out, f"first-{n + 1}.log"), "w").write(why + "\n" + adb("logcat", "-d", "-v", "epoch", timeout=60))
                if not m: print(why[:1500], flush=True)
            check("the first start after installing works every time", all(times), times); numbers["first_starts_seconds"] = times
        elif a.part == "open":
            t = phone.open(app); m = phone.wait(r"\[Phone\] first pictures after ([\d.]+) s", 240)
            if not m:      # the software Vulkan of a pretend phone is not a real phone's: try the older way of drawing before calling it broken
                open(os.path.join(a.out, "phone-first-try.log"), "w").write(phone.log()); extra = "-force-gles"; t = phone.open(app, extra=extra); m = phone.wait(r"\[Phone\] first pictures after ([\d.]+) s", 240)
            check("the app opens from its icon", m, m and m[1] + " s on the pretend phone"); numbers["opened_seconds_pretend_phone"] = float(m[1]) if m else None
            for w in (2, 10, 25): time.sleep(w); phone.picture(f"open-{w}")
            log = phone.log(); check("it knows the game's server", "backend configured" in log); check("no error on the way", not re.search(r"Unity .*Exception: |FATAL|Fatal signal|GLSL link error", log), "; ".join(re.findall(r".*(?:Unity .*Exception: |FATAL|Fatal signal|GLSL link error).*", log)[:3])[:400])
            print("\n".join(re.findall(r"\[(?:Phone|Render)\].*", log)[:6]), flush=True); mem = adb("shell", "dumpsys", "meminfo", app); mm = re.search(r"TOTAL PSS:\s+(\d+)", mem); numbers["memory_mb_first_screen"] = int(mm[1]) // 1024 if mm else None
            adb("shell", "input", "keyevent", "HOME"); time.sleep(6); adb("shell", "input", "swipe", "360", "1300", "360", "300", "300"); time.sleep(4); phone.picture("icon-on-the-phone")
            phone_t = time.time(); adb("shell", "am", "start", "-n", f"{app}/com.unity3d.player.UnityPlayerActivity"); time.sleep(8); check("it is still there after leaving and coming back", adb("shell", "pidof", app).strip()); phone.picture("back-again")
            times = []      # a start that hangs once in a while is worse than a slow one: open it again and again from nothing
            for n in range(10):
                phone.open(app, extra=extra); m = phone.wait(r"\[Phone\] first pictures after ([\d.]+) s", 60); times.append(float(m[1]) if m else None)
                if not m: open(os.path.join(a.out, f"start-{n + 1}-hung.log"), "w").write(phone.log() + "\n" + adb("logcat", "-d", "-t", "400"))
            check("it opens every time", all(times), times); numbers["ten_starts_seconds"] = times
        else:
            for name, query in SCENES[a.part].items():
                phone.open(app, address(query), extra)
                ok = phone.wait(READY, 420)
                if not ok and extra is None:
                    open(os.path.join(a.out, f"{name}-first-try.log"), "w").write(phone.log()); extra = "-force-gles"; phone.open(app, address(query), extra); ok = phone.wait(READY, 420)
                check(f"{name}: the road is there", ok); phone.wait(r"\[Touch\] places", 60); time.sleep(20); phone.picture(name); phone.read_places()
                if "Gas" in phone.places:
                    phone.finger("DOWN", "Gas", 20); time.sleep(25); phone.picture(name + "-driving"); speeds = [float(x) for x in re.findall(r"kmh=([\d.]+)", phone.log())]; phone.finger("UP", "Gas", 20)
                    if name != "race": check(f"{name}: the thumb drives it", speeds and max(speeds) > 10, f"{max(speeds or [0]):.0f} km/h")
                else: check(f"{name}: the buttons are there", False)
                log = phone.log(); numbers["drawn_with_" + name] = (re.findall(r"graphicsApi=(\w+)", log) or [None])[-1]; perf = re.findall(r"\[Perf\].*", log); print("\n".join(perf[-1:]), flush=True); check(f"{name}: no error", not re.search(r"Unity .*Exception: |FATAL|Fatal signal|GLSL link error", log), "; ".join(re.findall(r".*(?:Unity .*Exception: |FATAL|Fatal signal|GLSL link error).*", log)[:3])[:400])
                mm = re.search(r"TOTAL PSS:\s+(\d+)", adb("shell", "dumpsys", "meminfo", app)); numbers[f"memory_mb_{name}"] = int(mm[1]) // 1024 if mm else None
                open(os.path.join(a.out, f"android-{name}.log"), "w").write(log)
    finally:
        try: open(os.path.join(a.out, f"android-{a.part}-last.log"), "w").write(phone.log())
        except Exception: pass
        json.dump({"checks": results, "numbers": numbers, "drawing": extra or "the phone's own choice"}, open(os.path.join(a.out, f"android-{a.part}-report.json"), "w"), indent=1); print(json.dumps(numbers)); phone.emu.terminate()
    raise SystemExit(0 if all(r["ok"] for r in results) else 1)


if __name__ == "__main__":
    main()
