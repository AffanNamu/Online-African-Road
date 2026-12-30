"""The instruments of the game's own songs (docs/CAR_SCREEN.md, "Music"): every sound is made here from numbers, so nothing in the songs belongs to anybody else. Needs numpy only."""
import numpy as np

SR = 44100
_seed = 7


def rng(k=0): return np.random.default_rng(_seed * 1000 + k)
def hz(m): return 440.0 * 2 ** ((m - 69) / 12)
def t_(sec): return np.arange(int(sec * SR)) / SR
def fade(x, a=0.002, r=0.006):
    n, m = max(1, int(a * SR)), max(1, int(r * SR)); x = x.copy()
    if len(x) > n + m: x[:n] *= np.linspace(0, 1, n); x[-m:] *= np.linspace(1, 0, m)
    return x


def band(x, lo=None, hi=None, order=2):
    """A soft band filter in the frequency domain."""
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR); g = np.ones_like(f)
    if lo: g *= 1 / np.sqrt(1 + (lo / np.maximum(f, 1e-3)) ** (2 * order))
    if hi: g *= 1 / np.sqrt(1 + (f / hi) ** (2 * order))
    return np.fft.irfft(X * g, len(x))


# ------------------------------------------------------------------ drums
def kick(v=1.0, deep=47, length=0.34):
    t = t_(length); f = deep + 95 * np.exp(-t * 42) + 30 * np.exp(-t * 11); x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 9.5)
    c = band(rng(1).standard_normal(len(t)), 1500, 6000) * np.exp(-t * 320) * 0.35; return fade(np.tanh(1.5 * (x + c)) * 0.8 * v, 0.0006, 0.02)
def snare(v=1.0, tone=196):
    t = t_(0.22); n = band(rng(2).standard_normal(len(t)), 1100, 9000); return fade((0.55 * np.sin(2 * np.pi * tone * t * (1 + 0.25 * np.exp(-t * 60))) * np.exp(-t * 28) + 0.33 * n * np.exp(-t * 21)) * v, 0.0006)
def clap(v=1.0):
    t = t_(0.25); n = band(rng(3).standard_normal(len(t)), 900, 5200); e = sum(np.where(t >= d, np.exp(-(t - d) * k), 0) for d, k in ((0, 190), (0.011, 190), (0.022, 190), (0.031, 26))); return fade(0.34 * n * e * v, 0.0005)
def rim(v=1.0):
    t = t_(0.09); return fade((0.6 * np.sin(2 * np.pi * 1720 * t) * np.exp(-t * 95) + 0.5 * np.sin(2 * np.pi * 455 * t) * np.exp(-t * 70)) * 0.75 * v, 0.0004)
def shaker(v=1.0, long=0.075, k=0):
    t = t_(long); return fade(band(rng(20 + k).standard_normal(len(t)), 5200, 13000) * np.sin(np.pi * np.minimum(t / long, 1)) ** 1.6 * 0.30 * v, 0.003, 0.01)
def shekere(v=1.0, k=0):
    t = t_(0.16); r = rng(40 + k); g = np.zeros(len(t))
    for _ in range(26): i = int(abs(r.normal(0.012, 0.022)) * SR); g[i:i + 90] += r.uniform(0.3, 1)
    return fade(band(r.standard_normal(len(t)) * np.minimum(g, 1.6), 2600, 9500) * np.exp(-t * 17) * 0.42 * v, 0.001)
def hat(v=1.0, open_=False):
    t = t_(0.24 if open_ else 0.05); x = sum(np.sign(np.sin(2 * np.pi * f * t)) for f in (3170, 4283, 5417, 6229, 7351, 8623)) / 6; return fade(band(x + 0.4 * rng(5).standard_normal(len(t)), 7200, 15000) * np.exp(-t * (15 if open_ else 80)) * 0.30 * v, 0.0005)
def conga(note=60, v=1.0, slap=False):
    t = t_(0.16 if slap else 0.42); f = hz(note) * (1 + 0.16 * np.exp(-t * 48)); p = 2 * np.pi * np.cumsum(f) / SR; x = (np.sin(p) + 0.32 * np.sin(p * 1.59) * np.exp(-t * 26) + 0.18 * np.sin(p * 2.3) * np.exp(-t * 40)) * np.exp(-t * (30 if slap else 10.5))
    return fade((x * 0.55 + band(rng(6).standard_normal(len(t)), 700, 4800) * np.exp(-t * 110) * (0.75 if slap else 0.28)) * v, 0.0006)
def bell(note=84, v=1.0):
    t = t_(0.32); f = hz(note); x = sum(a * np.sin(2 * np.pi * f * r * t) * np.exp(-t * d) for r, a, d in ((1, 1, 13), (1.506, 0.62, 16), (2.44, 0.34, 26), (3.71, 0.22, 40))); return fade(x * 0.24 * v, 0.0006)
def talking(a=55, b=62, v=1.0, length=0.36):
    """A talking drum: the pitch is squeezed from a to b."""
    t = t_(length); m = a + (b - a) * np.clip((t - 0.015) / (length * 0.38), 0, 1) ** 0.8; p = 2 * np.pi * np.cumsum(hz(m)) / SR
    return fade((np.sin(p) * np.exp(-t * 7.5) + 0.38 * np.sin(2.02 * p) * np.exp(-t * 15) + 0.12 * np.sin(3.1 * p) * np.exp(-t * 30) + 0.4 * band(rng(8).standard_normal(len(t)), 500, 3800) * np.exp(-t * 120)) * 0.62 * v, 0.0008, 0.02)


# ------------------------------------------------------------------ strings, keys, winds
def pluck(note, dur, v=1.0, bright=0.5, pick=0.17, ring=1.0):
    """A plucked string: a burst of noise goes round and loses its edge each time. The averaging makes every round a little later (`late`): taken back at the end, so that the string is in tune."""
    f = hz(note); N = max(8, int(SR / f)); r = rng(int(note) * 7 + 3); b = r.uniform(-1, 1, N); k = max(1, int(N * pick)); b = b - np.roll(b, k); m = 1 + int((1 - bright) * 6)
    for _ in range(m): b = 0.5 * (b + np.roll(b, 1))
    b /= np.max(np.abs(b)) + 1e-9; n = int((dur + 0.25) * SR); per = int(n * 1.05) // N + 3; loss = 0.5 ** (N / SR / (0.42 * ring * (110 / f) ** 0.32)); out = np.empty(per * N); prev = b
    for i in range(per): out[i * N:(i + 1) * N] = prev; prev = loss * (0.5 * prev + 0.5 * np.roll(prev, 1)) if bright < 0.8 else loss * (0.62 * prev + 0.38 * np.roll(prev, 1))
    late = 0.5 if bright < 0.8 else 0.38; x = np.interp(np.arange(n) * (f * (N + late) / SR), np.arange(len(out)), out); e = np.ones(n); d = int(dur * SR); e[d:] = np.exp(-np.arange(n - d) / SR * 26); return fade(x * e * 0.5 * v, 0.0008, 0.02)
def guitar(note, dur, v=1.0):
    """Two strings a hair apart, as a clean highlife guitar through a small amplifier."""
    a, b = pluck(note, dur, 1, 0.62, 0.13), pluck(note + 0.055, dur, 1, 0.5, 0.24); return np.tanh(1.3 * band(a + 0.7 * b, 160, 5200)) * 0.52 * v
def bass(note, dur, v=1.0, dirt=1.3, cut=700):
    n = int((dur + 0.05) * SR); t = np.arange(n) / SR; f = hz(note); x = np.sin(2 * np.pi * f * t) * 0.9
    for k in range(2, 13): x += np.sin(2 * np.pi * f * k * t + k) / k * 0.75 * np.exp(-t * (1.5 + k * 1.7)) / (1 + (f * k / cut) ** 2)
    e = np.exp(-t * 1.6); d = int(dur * SR); e[d:] *= np.exp(-np.arange(n - d) / SR * 90); return fade(np.tanh(dirt * x * e) * 0.6 * v, 0.004, 0.012)
def logdrum(note, dur, v=1.0):
    n = int((dur + 0.08) * SR); t = np.arange(n) / SR; f = hz(note) * (1 + 0.55 * np.exp(-t * 55)); p = 2 * np.pi * np.cumsum(f) / SR; x = np.sin(p) * np.exp(-t * 4.2) + 0.5 * np.sin(2 * p) * np.exp(-t * 13) + 0.2 * np.sin(3.01 * p) * np.exp(-t * 30); d = int(dur * SR); x[d:] *= np.exp(-np.arange(n - d) / SR * 60); return fade(np.tanh(2.1 * x) * 0.55 * v, 0.001, 0.015)
def keys(note, dur, v=1.0):
    """An electric piano."""
    n = int((dur + 0.3) * SR); t = np.arange(n) / SR; f = hz(note); m = np.sin(2 * np.pi * f * t) * 1.15 * np.exp(-t * 3.2); x = np.sin(2 * np.pi * f * t + m) * np.exp(-t * 1.5) + 0.10 * np.sin(2 * np.pi * f * 14 * t) * np.exp(-t * 32); e = np.ones(n); d = int(dur * SR); e[d:] = np.exp(-np.arange(n - d) / SR * 15); return fade(x * e * 0.34 * v, 0.0015, 0.02)
def marimba(note, dur, v=1.0):
    t = t_(0.7); f = hz(note); return fade((np.sin(2 * np.pi * f * t) * np.exp(-t * 7) + 0.34 * np.sin(2 * np.pi * f * 3.93 * t) * np.exp(-t * 25) + 0.14 * np.sin(2 * np.pi * f * 9.6 * t) * np.exp(-t * 60)) * 0.5 * v, 0.001, 0.05)
def _saws(note, n, bright, spread=0.07, voices=3, vib=0.0, seed=0):
    t = np.arange(n) / SR; x = np.zeros(n); r = rng(900 + seed)
    for i in range(voices):
        f = hz(note + spread * (i - (voices - 1) / 2)); p = 2 * np.pi * f * t + vib * np.sin(2 * np.pi * 5.3 * t + i) * np.clip(t / 0.35, 0, 1) + r.uniform(0, 6)
        for k in range(1, min(26, int(9000 / f)) + 1): x += np.sin(k * p) / k * np.exp(-k * bright)
    return x / voices
def horns(note, dur, v=1.0):
    n = int((dur + 0.09) * SR); t = np.arange(n) / SR; b = 0.16 + 0.55 * np.exp(-t * 26) + 0.05 * t / max(dur, 0.1); x = _saws(note, n, b, 0.09, 3, 0.10, int(note)); e = 1 - np.exp(-t * 60); d = int(dur * SR); e[d:] *= np.exp(-np.arange(n - d) / SR * 55); return fade(np.tanh(1.4 * x * e) * 0.36 * v, 0.004, 0.02)
def organ(note, dur, v=1.0):
    n = int((dur + 0.05) * SR); t = np.arange(n) / SR; f = hz(note); x = sum(a * np.sin(2 * np.pi * f * r * t + 0.12 * np.sin(2 * np.pi * 6.1 * t)) for r, a in ((0.5, 0.5), (1, 1), (1.5, 0.45), (2, 0.6), (3, 0.3), (4, 0.22))); return fade(np.tanh(0.6 * x) * 0.30 * v, 0.004, 0.03)
def pad(note, dur, v=1.0):
    n = int((dur + 0.7) * SR); t = np.arange(n) / SR; x = _saws(note, n, 0.42, 0.13, 4, 0.05, int(note) + 50); e = np.clip(t / 0.45, 0, 1); d = int(dur * SR); e[d:] *= np.exp(-np.arange(n - d) / SR * 5.5); return fade(x * e * 0.17 * v, 0.01, 0.05)
def flute(note, dur, v=1.0, slide=0.0):
    n = int((dur + 0.12) * SR); t = np.arange(n) / SR; m = note - slide * np.exp(-t * 26); p = 2 * np.pi * np.cumsum(hz(m) * (1 + 0.0055 * np.sin(2 * np.pi * 5.1 * t) * np.clip((t - 0.12) / 0.3, 0, 1))) / SR
    x = np.sin(p) + 0.26 * np.sin(2 * p) + 0.09 * np.sin(3 * p) + 0.16 * band(rng(int(note)).standard_normal(n), hz(note) * 0.9, hz(note) * 2.4) * (0.35 + np.exp(-t * 30)); e = 1 - np.exp(-t * 42); d = int(dur * SR); e[d:] *= np.exp(-np.arange(n - d) / SR * 32); return fade(x * e * 0.33 * v, 0.004, 0.02)
def fiddle(note, dur, v=1.0, slide=1.0):
    """A one-string fiddle in the manner of the north: nasal, sliding into the note."""
    n = int((dur + 0.08) * SR); t = np.arange(n) / SR; m = note - slide * np.exp(-t * 22) + 0.16 * np.sin(2 * np.pi * 6.2 * t) * np.clip((t - 0.09) / 0.2, 0, 1); p = 2 * np.pi * np.cumsum(hz(m)) / SR; f = hz(note); x = np.zeros(n)
    for k in range(1, 20):
        q = f * k; g = 0.25 + 1.3 * np.exp(-((q - 950) / 420) ** 2) + 0.9 * np.exp(-((q - 2300) / 600) ** 2); x += np.sin(k * p) / k ** 0.8 * g if q < 8000 else 0
    e = 1 - np.exp(-t * 38); d = int(dur * SR); e[d:] *= np.exp(-np.arange(n - d) / SR * 45); return fade(np.tanh(0.9 * x * e) * 0.27 * v, 0.005, 0.02)
def lead(note, dur, v=1.0):
    n = int((dur + 0.14) * SR); t = np.arange(n) / SR; x = _saws(note, n, 0.30, 0.05, 2, 0.13, int(note) + 9) * 0.6 + 0.6 * np.sin(2 * np.pi * hz(note) * t); e = 1 - np.exp(-t * 70); d = int(dur * SR); e[d:] *= np.exp(-np.arange(n - d) / SR * 26); return fade(x * e * 0.30 * v, 0.003, 0.03)


# ------------------------------------------------------------------ the desk
class Song:
    """Notes on a grid of sixteenths; every part has its own place left to right, its loudness and its share of the room."""
    def __init__(self, bpm, bars, swing=0.0, seed=1):
        self.step = 60 / bpm / 4; self.bars = bars; self.swing = swing; self.n = int((bars * 16 * self.step + 3.2) * SR); self.parts = {}; self.kicks = []; self.r = np.random.default_rng(seed); self.memo = {}

    def at(self, bar, s): i = bar * 16 + s; whole = int(np.floor(i)); return (i + (self.swing if whole % 2 == 1 else 0)) * self.step
    def part(self, name, gain=1.0, pan=0.0, room=0.12, duck=0.0): self.parts[name] = dict(x=np.zeros(self.n), g=gain, pan=pan, room=room, duck=duck); return name

    def hit(self, part, bar, s, make, *a, v=1.0, loose=0.004, **k):
        key = (make.__name__, a, tuple(sorted(k.items()))); w = self.memo.get(key)
        if w is None: w = self.memo[key] = make(*a, **k)
        t = max(0.0, self.at(bar, s) + (self.r.normal(0, loose) if loose else 0)); i = int(t * SR); x = self.parts[part]['x']; m = min(len(w), self.n - i); x[i:i + m] += w[:m] * v * (1 + self.r.uniform(-0.09, 0.09))
        if part == 'kick': self.kicks.append((t, v))

    def note(self, part, bar, s, make, note, steps, v=1.0, loose=0.005, **k): self.hit(part, bar, s, make, note, round(steps * self.step, 4), v=v, loose=loose, **k)

    @staticmethod
    def lift(x, db):
        X = np.fft.rfft(x); f = np.maximum(np.fft.rfftfreq(len(x), 1 / SR), 1); return np.fft.irfft(X * 10 ** (db * (1 / (1 + (850 / f) ** 1.3) - 0.35) / 20), len(x))

    def mix(self, loud=0.145, tilt=6.0):
        """`tilt`: how many decibels the upper half stands over the lower, for the small loudspeakers of a phone."""
        duck = np.ones(self.n)
        for t, v in self.kicks:
            i = int(t * SR); m = min(int(0.26 * SR), self.n - i); duck[i:i + m] = np.minimum(duck[i:i + m], 1 - 0.75 * min(1, v) * np.exp(-np.arange(m) / SR * 15))
        L, R, send = np.zeros(self.n), np.zeros(self.n), np.zeros(self.n)
        for p in self.parts.values():
            x = p['x'] * p['g'] * (1 - p['duck'] * (1 - duck)); a = (p['pan'] + 1) * np.pi / 4; L += x * np.cos(a) * 1.414; R += x * np.sin(a) * 1.414; send += x * p['room']
        m = int(1.5 * SR); t = np.arange(m) / SR; size = 1 << int(np.ceil(np.log2(self.n + m))); S = np.fft.rfft(band(send, 260, 7500), size)
        for side, k in ((L, 71), (R, 72)):
            h = band(rng(k).standard_normal(m), 250, 6500) * np.exp(-t * 4.8) * np.clip(t / 0.012, 0, 1); h /= np.sqrt(np.sum(h ** 2)); side += np.fft.irfft(S * np.fft.rfft(h, size), size)[:self.n]
        x = np.stack([L, R]); x = np.stack([self.lift(band(c, 34, 17000), tilt) for c in x]); mid, side = (x[0] + x[1]) / 2, band((x[0] - x[1]) / 2, 170); x = np.stack([mid + side, mid - side])       # the lowest notes stay in the middle
        x *= loud / np.sqrt(np.mean(x[:, int(8 * SR):-int(8 * SR)] ** 2)); x = np.tanh(x * 1.05) / 1.05
        w = int(0.004 * SR); peak = np.max(np.abs(x), axis=0); pad_ = np.pad(peak, (w, w), mode='edge'); env = np.max(np.lib.stride_tricks.sliding_window_view(pad_, 2 * w + 1), axis=1); g = np.minimum(1, 0.88 / np.maximum(env, 1e-6)); c = np.cumsum(np.concatenate([np.ones(w), g, np.full(w + 1, g[-1])])); g = (c[2 * w + 1:] - c[:-(2 * w + 1)])[:self.n] / (2 * w + 1); x = x * g
        e = np.ones(self.n); o = int(2.6 * SR); e[-o:] = np.cos(np.linspace(0, np.pi / 2, o)) ** 1.5; return x * e
