"""Facade patterns of the Lagos kit for the surface bake (transport_kit.surface). A tower has hundreds of windows per face: modelled one by one they would cost thousands of triangles, so ONE large wall face is painted
with its storeys and bays in world metres (floor lines, window panes with their own reflection and blinds, spandrels, fins, air conditioners, stains) and only what throws a real shadow (slab edges, fins, balconies,
crowns) is geometry. The storeys start at height `z0` and are `sh` high; bays are `bay` wide, so the pattern lines up with the modelled slabs and fins of lagos_kit.towers.
Everything is generic: colours and proportions follow photographs of Lagos Island looked at for this kit (docs/LAGOS_CITY.md, references), no brand, no text."""
from __future__ import annotations
import numpy as np
from aro_blender import materials as AM
from transport_kit import surface as SB

STYLES: dict = {}


def _glass(X, pid_a, pid_b, pv, dark, light, seed):
    """Per-pane glass: a dark base, a sky reflection that grows with height on the building, a slight tilt per pane, blinds and a few lit rooms."""
    z = X["P"][:, 2]; h = SB.smooth(0.0, 70.0, z); r = SB.cell_hash(pid_a, pid_b, X["fid"], seed); r2 = SB.cell_hash(pid_a, pid_b, X["fid"] + 7, seed)
    refl = np.clip(0.18 + 0.42 * h + 0.30 * (r - 0.5) + 0.25 * (pv - 0.4), 0.0, 1.0)
    cloud = SB.fbm(np.stack([X["along"] * 0.05, z * 0.05, X["fid"] * 3.1], axis=1), 1.0, 3, seed + 3); refl = np.clip(refl + 0.5 * (cloud - 0.5), 0.0, 1.0)
    g = np.asarray(dark)[None, :] * (1.0 - refl[:, None]) + np.asarray(light)[None, :] * refl[:, None]
    blind = (r2 > 0.80) * (pv > 0.35 + 0.5 * r); g = g * (1.0 - 0.45 * blind[:, None]) + np.array([0.66, 0.63, 0.55])[None, :] * (0.45 * blind[:, None])
    return g * (1.0 - 0.35 * SB.smooth(0.82, 1.0, pv))[:, None]                      # the head of the opening shades the top of the pane


def _facade(X, c, s):
    P = X["P"]; z = P[:, 2] - s["z0"]; a = X["along"]; n = len(z); sh = s["sh"]; bay = s["bay"]; seed = s["seed"]
    rgb, hgt, smo = SB._plaster(X, np.asarray(s["wall"], dtype=np.float64), seed, 0.06, 0.03, 0.25, 0.22)
    fl = np.floor(z / sh); fz = z / sh - fl; bi = np.floor(a / bay); fa = a / bay - bi; vert = np.abs(X["nz"]) < 0.5; body = vert & (z >= 0.0)
    # window opening inside its storey and bay
    wx0, wx1, wz0, wz1 = s["win"]                                                     # shares of the bay and of the storey
    inx = (fa > wx0) & (fa < wx1); inz = (fz > wz0) & (fz < wz1); win = inx & inz & body & (X["edge"] > s.get("margin", 0.25))
    pw = max(1, s.get("panes", 1)); u = (fa - wx0) / (wx1 - wx0); pu = np.floor(u * pw); pv = np.clip((fz - wz0) / (wz1 - wz0), 0.0, 1.0)
    g = _glass(X, bi * 8 + pu, fl, pv, s["glass_dark"], s["glass_light"], seed + 11)
    lw = 0.05 / (bay * (wx1 - wx0)); lh = 0.05 / (sh * (wz1 - wz0)); fr = (u < lw) | (u > 1 - lw) | (pv < lh) | (pv > 1 - lh) | (np.abs((u * pw) % 1.0 - 0.5) > 0.5 - lw * pw * 0.5)
    if s.get("transom"): fr |= np.abs(pv - s["transom"]) < lh * 0.6
    g = np.where(fr[:, None], np.asarray(s["frame"])[None, :], g)
    # which rooms are lit in the evening: a few whole office floors, single rooms elsewhere; the colour is per room (bay), the panes and the frame show in it
    floor_on = SB.cell_hash(fl, X["fid"], 9, seed) > 0.86; lamp = SB.room_light(np.where(floor_on, 0.5, 1.0) * SB.cell_hash(bi, fl, X["fid"], seed + 61), s.get("lit", 0.26)); X["lit"] = lamp * (win & ~fr)[:, None] * (0.75 + 0.35 * pv)[:, None]
    rgb = np.where(win[:, None], g, rgb); hgt = np.where(win, np.where(fr, -0.03, -0.048), hgt); smo = np.where(win, np.where(fr, 0.4, 0.88), smo)
    # spandrel panel under or between the windows
    if s.get("spandrel") is not None:
        sp = inx & ~inz & body & (X["edge"] > 0.25); m = SB.fbm(P, 0.7, 2, seed + 21) - 0.5; q = np.asarray(s["spandrel"])[None, :] * (1.0 + 0.12 * m + 0.06 * (SB.cell_hash(bi, fl, 1, seed) - 0.5))[:, None]
        rgb = np.where(sp[:, None], q, rgb); smo = np.where(sp, s.get("spandrel_smooth", 0.35), smo)
    # the slab edge at every floor and the pier at every bay (a paler or darker line with a drip stain under it)
    fline = body & (np.abs(fz) < s.get("slab", 0.05)); rgb = np.where(fline[:, None], np.asarray(s.get("slab_col", s["wall"]))[None, :] * 0.93, rgb); hgt = np.where(fline, 0.03, hgt)
    drip = body & ~win * (fz > wz0 - 0.22) * (fz < wz0) * inx; k = SB.fbm(np.stack([a * 4.0, z * 0.3, a * 0.0], axis=1), 1.0, 2, seed + 31); rgb = rgb * (1.0 - 0.22 * drip * SB.smooth(0.45, 0.8, k))[:, None]
    # air-conditioner units under some windows (Lagos offices and flats of the 1970s)
    if s.get("ac", 0.0) > 0.0:
        r = SB.cell_hash(bi, fl, X["fid"], seed + 41); u0 = 0.30 + 0.35 * SB.cell_hash(bi, fl, 5, seed + 43); w = 0.85 / bay; h = 0.55 / sh; top = wz0 - 0.03
        ac = body & (r < s["ac"]) & (np.abs(fa - u0) < w / 2) & (fz > top - h) & (fz < top); gr = 0.5 + 0.5 * np.cos((fz * sh) * 60.0)
        rgb = np.where(ac[:, None], np.array([0.78, 0.77, 0.73])[None, :] * (0.72 + 0.2 * gr)[:, None], rgb); hgt = np.where(ac, 0.048, hgt)
        st = body & (r < s["ac"]) & (np.abs(fa - u0) < w / 3) & (fz < top - h); rgb = rgb * (1.0 - 0.18 * (st & ~win))[:, None]
    return rgb, hgt, smo


def style(key, **s):
    d = dict(z0=0.0, sh=3.5, bay=3.0, win=(0.1, 0.9, 0.25, 0.85), panes=2, wall=(0.72, 0.70, 0.64), frame=(0.22, 0.23, 0.24), glass_dark=(0.05, 0.07, 0.09), glass_light=(0.34, 0.45, 0.56), seed=3); d.update(s)
    STYLES[key] = d; AM.LIBRARY.setdefault(key, (tuple(d["wall"]), 0.7, 0.0, 0.0, "surface bake only: a painted Lagos facade, " + key)); SB.PATTERN[key] = lambda X, c, _d=d: _facade(X, c, _d); return key


# plain wall colours of the old quarters (Isale Eko, Idumota, Ebute Ero): faded, sun-bleached render
RENDER = {"lag_green": (0.43, 0.52, 0.44), "lag_mint": (0.60, 0.67, 0.58), "lag_brown": (0.32, 0.22, 0.20), "lag_oxblood": (0.34, 0.18, 0.16), "lag_pink": (0.65, 0.50, 0.46), "lag_yellow": (0.73, 0.64, 0.42),
          "lag_blue": (0.43, 0.50, 0.57), "lag_grey": (0.50, 0.49, 0.47), "lag_sand": (0.65, 0.58, 0.49), "lag_white": (0.77, 0.76, 0.73), "cathedral_grey": (0.44, 0.46, 0.46), "cathedral_trim": (0.80, 0.80, 0.78),
          "mosque_ochre": (0.68, 0.58, 0.41), "church_cream": (0.82, 0.76, 0.62), "church_brick": (0.52, 0.25, 0.18), "board_stone": (0.13, 0.13, 0.14), "crown_red": (0.55, 0.09, 0.09)}
for _k, _c in RENDER.items():
    AM.LIBRARY.setdefault(_k, (_c, 0.85, 0.0, 0.0, "surface bake only: weathered render, " + _k))
    SB.PATTERN[_k] = (lambda X, c, _s=len(_k) * 7: SB._plaster(X, c, 3 + _s, 0.13, 0.045, 0.9, 0.12)) if _k.startswith("lag_") else (lambda X, c: SB._plaster(X, c, 5, 0.05, 0.03, 0.2, 0.2))


def _rust_roof(X, c, seed=23):
    """Old corrugated roofing: sheets of different ages, some gone fully brown, some patched with a newer sheet."""
    P = X["P"]; rib = 0.5 + 0.5 * np.cos(2 * np.pi * X["u"] / 0.20); si = np.floor(X["u"] / 0.9); sj = np.floor(X["v"] / 2.4); r = SB.cell_hash(si, sj, X["fid"], seed); m = SB.fbm(P, 0.7, 3, seed)
    old = np.array([0.30, 0.17, 0.11]); mid = np.array([0.42, 0.29, 0.21]); zinc = np.array([0.50, 0.49, 0.47])
    t = np.clip(m * 1.3 - 0.15 + 0.5 * (r - 0.5), 0.0, 1.0)[:, None]; rgb = np.where(t < 0.5, zinc + (mid - zinc) * t * 2, mid + (old - mid) * (t - 0.5) * 2); rgb = np.where((r > 0.94)[:, None], zinc * 1.15, rgb)
    return rgb * (0.80 + 0.24 * rib)[:, None], 0.012 * rib, 0.12 + 0.25 * (t[:, 0] < 0.3)


AM.LIBRARY.setdefault("roof_lagos_rust", ((0.36, 0.23, 0.16), 0.8, 0.0, 0.0, "surface bake only: old corrugated roofing of Lagos Island")); SB.PATTERN["roof_lagos_rust"] = _rust_roof
for _k, _c in {"roof_lagos_blue": (0.10, 0.36, 0.66), "roof_lagos_green": (0.16, 0.38, 0.30), "roof_lagos_red": (0.50, 0.16, 0.13)}.items():
    AM.LIBRARY.setdefault(_k, (_c, 0.5, 0.0, 0.0, "surface bake only: coated aluminium roofing, " + _k)); SB.PATTERN[_k] = lambda X, c: SB._sheet(X, c, 23, 0.25, 0.10)


def _clock(X, c, seed=5):
    """A clock face inside its own square face."""
    u = X["u"] / np.maximum(X["fw"], 1e-6) - 0.5; v = X["v"] / np.maximum(X["fh"], 1e-6) - 0.5; r = np.hypot(u, v); th = np.arctan2(v, u); n = len(u); rgb = np.repeat(_c4()[None, :], n, axis=0)
    face = r < 0.48; rgb = np.where(face[:, None], np.array([0.86, 0.86, 0.83])[None, :], rgb)
    tick = (r > 0.38) & (r < 0.45) & (np.abs(((th / (np.pi / 6)) + 0.5) % 1.0 - 0.5) < 0.13); rim = (r > 0.455) & (r < 0.48)
    def hand(ang, ln, w): d = u * np.cos(ang) + v * np.sin(ang); o = np.abs(-u * np.sin(ang) + v * np.cos(ang)); return (d > -0.03) & (d < ln) & (o < w)
    ink = tick | rim | hand(0.35, 0.22, 0.022) | hand(1.9, 0.33, 0.014); rgb = np.where(ink[:, None], np.array([0.06, 0.06, 0.07])[None, :], rgb); return rgb, np.zeros(n), np.full(n, 0.4)


def _c4(): return np.array([0.44, 0.46, 0.46])


AM.LIBRARY.setdefault("clock_face", ((0.86, 0.86, 0.83), 0.4, 0.0, 0.0, "surface bake only: a clock face")); SB.PATTERN["clock_face"] = _clock; SB.WINDOWS.add("clock_face")


def _pointed(X, c, frame=(0.82, 0.82, 0.80), dark=(0.07, 0.08, 0.10), louvre=False):
    """A pointed (lancet) opening painted inside its rectangular face: the frame is a raised white moulding, the corners outside the arch keep the wall colour."""
    fw = np.maximum(X["fw"], 1e-6); fh = np.maximum(X["fh"], 1e-6); u = X["u"] - fw / 2; v = X["v"]; w = fw * 0.5 - 0.10; spring = fh - 1.75 * w - 0.08; R = 2.0 * w
    def inside(m):
        ww = w - m; rr = 2.0 * w - m; dy = np.maximum(v - spring, 0.0); arch = np.where(v > spring, (np.hypot(u + w, dy) < rr) & (np.hypot(u - w, dy) < rr), np.abs(u) < ww); return arch & (v > m * 0.6)
    o = inside(0.0); i = inside(0.11); n = len(u); wall = np.asarray(_c4())[None, :] if frame[0] > 0.8 and not louvre else np.asarray(c)[None, :]; rgb = np.repeat(np.asarray(c)[None, :], n, axis=0)
    rgb = np.where(o[:, None], np.asarray(frame)[None, :], rgb); g = np.asarray(dark)[None, :] * (1.0 + 0.9 * SB.smooth(0.0, 1.0, v / fh))[:, None]
    bar = (np.abs(u) < 0.035) | (np.abs((v / 0.55) % 1.0 - 0.5) > 0.46)
    g = np.where(bar[:, None], np.asarray(frame)[None, :] * 0.8, g); rgb = np.where(i[:, None], g, rgb); return rgb, np.where(i, -0.048, np.where(o, 0.03, 0.0)), np.where(i & ~bar, 0.8, 0.25)


for _k, _c in {"lancet_grey": RENDER["cathedral_grey"], "lancet_cream": RENDER["church_cream"], "lancet_brick": RENDER["church_brick"], "lancet_white": RENDER["lag_white"]}.items():
    AM.LIBRARY.setdefault(_k, (_c, 0.5, 0.0, 0.0, "surface bake only: a pointed church window in a wall of its colour")); SB.PATTERN[_k] = _pointed; SB.WINDOWS.add(_k)


def _round_arch(X, c, wall):
    """A round-headed opening (Brazilian houses, the Central Mosque's arcade): dark inside, a pale moulding, the wall colour outside."""
    fw = np.maximum(X["fw"], 1e-6); fh = np.maximum(X["fh"], 1e-6); u = X["u"] - fw / 2; v = X["v"]; w = fw * 0.5 - 0.06; spring = fh - w - 0.05
    def ins(m): return np.where(v > spring, np.hypot(u, np.maximum(v - spring, 0)) < w - m, np.abs(u) < w - m)
    o = ins(0.0); i = ins(0.14); rgb = np.repeat(np.asarray(wall)[None, :], len(u), axis=0); rgb = np.where(o[:, None], np.array([0.83, 0.79, 0.68])[None, :], rgb)
    rgb = np.where(i[:, None], np.array([0.07, 0.065, 0.06])[None, :] * (1.5 - 0.6 * v / fh)[:, None], rgb); return rgb, np.where(i, -0.048, np.where(o, 0.02, 0.0)), np.full(len(u), 0.2)


for _k, _w in {"arch_ochre": RENDER["mosque_ochre"], "arch_pink": RENDER["lag_pink"], "arch_sand": RENDER["lag_sand"], "arch_white": RENDER["lag_white"], "arch_green": RENDER["lag_green"], "arch_yellow": RENDER["lag_yellow"]}.items():
    AM.LIBRARY.setdefault(_k, (_w, 0.5, 0.0, 0.0, "surface bake only: a round-headed opening in a wall of its colour")); SB.PATTERN[_k] = lambda X, c, _w=_w: _round_arch(X, c, _w); SB.WINDOWS.add(_k)
AM.LIBRARY.setdefault("gold_dome", ((0.80, 0.62, 0.12), 0.35, 0.0, 0.0, "surface bake only: gold-sheeted dome")); SB.PATTERN["gold_dome"] = lambda X, c: SB._dome(X, c, 59)
