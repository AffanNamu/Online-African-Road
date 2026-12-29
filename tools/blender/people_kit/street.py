"""The ten people of the street: a body and face of figure.py, clothes that hang (cloth.py). A `Person` holds its skinned pieces (head, hands, shoes, cap, trousers) and its hanging ones with the number of
rings and sides each gets at the three levels of detail."""
from __future__ import annotations
import math
import numpy as np
import bpy  # noqa: F401
import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from . import figure as F
from .cloth import FINE, Hang, Sleeve, clear, hull, quads, reach
from .gait import Pose, _arm, _legs, grounded, running, standing, stumbling, walking
from .human import Human
from .rig import Rig


class Grid:
    """A hanging piece. `size[level]` = (sides, rings); `metres` = about how wide and long it is laid flat (its share of the texture); `colour`, `pattern` as in figure.py."""
    def __init__(self, name, make, places, size, metres, colour, pattern=None, flip=False, closed=True): self.name, self.make, self.places, self.size, self.metres, self.colour, self.pattern, self.flip, self.closed = name, make, places, size, metres, np.array(colour, float), pattern, flip, closed


class Person:
    def __init__(self, fig, seed, stride=1.0, arms=1.0): self.fig, self.seed, self.stride, self.arms, self.grids, self.rig = fig, seed, stride, arms, [], Rig(fig.h); self.budget = {}

    def poses(self, walk=8, idle=4, run=0, fall=0):
        soles = [(np.asarray(p["verts"]), p["bone"]) for p in self.fig.parts if p["name"].startswith("shoe_")]
        return [grounded(walking(self.rig, i / walk, self.stride, self.arms), soles) for i in range(walk)] + [grounded(standing(self.rig, math.sin(2 * math.pi * i / idle), self.seed), soles) for i in range(idle)] \
            + [grounded(running(self.rig, i / run, self.stride), soles) for i in range(run)] + [grounded(stumbling(self.rig, low=i > 0), soles) for i in range(fall)]

    def neutral(self):
        """Upright with the arms hanging: the pose the texture is painted in."""
        if getattr(self, "_n", None) is None:
            P = Pose(self.rig)
            for s, k in ((1.0, "l"), (-1.0, "r")): _legs(P, self.rig, s, k, 0, 1, 0, 0.03); _arm(P, self.rig, s, k, -2, 14)
            self._n = P.solve()
        return self._n

    def gown(self, name, colour, neck, hem, cut, pattern=None, off=0.014, folds=9, depth=1.0, size=((26, 19), (14, 10), (8, 5)), extra=None, legs=True, arms=0.03, top=None, show=None):
        f = self.fig; y0 = f.shoulder_y - 0.09 * f.k; seen = None if show is None else (y0 - show) / (y0 - hem); long = (f.shoulder_y + 0.12 if show is None else show) - hem; hang = Hang(neck, hem, cut, f.cloth_support(legs, arms, extra), off, folds, depth, self.seed, top=top, over_arms=arms > 0.5); self.grids.append(Grid(name, lambda tr, s, r, hang=hang, full=False: hang.grid(f, tr, s, r, None if full else seen), lambda r: hang.places(r, seen), size, (cut[len(cut) // 2][1] * f.k, long), colour, pattern)); return hang

    def sleeves(self, name, colour, end, wide, pattern=None, size=((10, 10), (6, 6), (4, 4)), folds=1.0, start=-0.37, show=None):
        f = self.fig
        for s, kk in ((1, "l"), (-1, "r")):
            sl = Sleeve(s, end, wide, start, folds, self.seed); seen = Sleeve(s, end, wide, show if show is not None else start, folds, self.seed); self.grids.append(Grid(f"{name}_{kk}", lambda tr, a, r, sl=sl, seen=seen, full=False: (sl if full else seen).grid(f, tr, a, r), seen.places, size, (0.36 * f.k, 0.27 * (end - (show or -0.2)) * f.k), colour, pattern))

    def worn(self, *names):
        """Skinned pieces already on (trousers), as something the next garment lies on."""
        def at(tr): return [(self.rig.skin(np.asarray(p["verts"], float), ids=p["ids"], bone=p["bone"], pose=tr), np.zeros((0, 3), int)) for p in self.fig.parts if p["name"] in names]
        return at

    def collar(self, colour, low=0.020, out=0.020):
        """A shirt's folded collar, open in front."""
        f = self.fig; k = f.k
        def make(tr, s, r):
            n = f.at("neck", "neck_01", tr); q = f.neck_points(tr); a = np.linspace(0.16, 2 * np.pi - 0.16, s + 1); y = n[1] + 0.034 * k; q = q[np.abs(q[:, 1] - y) < 0.016 * k][:, [0, 2]]; c = (q.min(0) + q.max(0)) / 2; R = reach(hull(q), c, a) + 0.006; tip = np.exp(-(np.minimum(a, 2 * np.pi - a) / 0.45) ** 2); rows = []
            for dy, dr in ((-0.014, -0.001), (0.006, 0.001), (0.005, 0.005), (-low, out)): e = dr * (1 + 0.5 * tip * (dy < -0.015)); rows.append(np.column_stack([c[0] + np.sin(a) * (R + e * k), y + dy * k - 0.014 * k * np.cos(a) - 0.026 * k * tip * (dy == -low), c[1] + np.cos(a) * (R + e * k)]))
            return np.array(rows)[: r + 1]
        self.grids.append(Grid("collar", make, lambda r: np.linspace(0, 1, r + 1), ((16, 3), (8, 3), (5, 3)), (0.42 * k, 0.07 * k), colour, closed=False))

    def shell(self, names, size=(28, 40)):
        """Hanging clothes already on, the same way."""
        last = [None, None]
        def at(tr):
            if last[0] is tr: return last[1]
            out = []
            for g in self.grids:
                if g.name.rstrip("lr").rstrip("_") in names or g.name in names: q = g.make(tr, *size, full=True); out.append((q.reshape(-1, 3), quads(q.shape[0], q.shape[1])))
            last[:] = [tr, out]; return out
        return at


# ---------------------------------------------------------------------------------------------- the ten
SHOE = (0.10, 0.07, 0.06)


def _body(f, forearm=None, calf=False, **kw):
    """Head with the neck, and the hands (with the forearms from `forearm` on, and bare calves), each its own piece so that each gets its share of the triangles."""
    c = f.skin_colours(**kw); h = f.h; am = f._arm_param(h.verts); n0 = h.joint("neck"); v = h.verts
    neck = (v[:, 1] > f.shoulder_y - 0.045 * f.k) & ~(am > 0.12) & (np.hypot(v[:, 0] - n0[0], v[:, 2] - n0[2]) < 0.085 * f.k)
    def piece(name, on): q, fc, cc, ids = F._sub(v, f.body_faces, on & h.mask("body"), c); f._add(name, q, fc, cc, "skin", ids=ids)
    piece("head", f.head | neck); at = 1.72 if forearm is None else forearm
    for s, k in ((1, "l"), (-1, "r")): piece(f"hand_{k}", (F._region(F.HANDS) | (F._region(['upperarm', 'lowerarm']) & (am > at))) & (np.sign(v[:, 0]) == s))
    if not calf:
        for s, k in ((1, "l"), (-1, "r")): piece(f"ankle_{k}", F._region(["calf", "foot", "ball"]) & (np.sign(v[:, 0]) == s) & (v[:, 1] < f.ankle_y + 0.10) & (v[:, 1] > f.ankle_y - 0.02))
    if calf:
        for s, k in ((1, "l"), (-1, "r")): piece(f"calf_{k}", F._region(["thigh", "calf", "foot", "ball"]) & (np.sign(v[:, 0]) == s) & (v[:, 1] < f.knee_y + 0.11) & (v[:, 1] > f.ankle_y - 0.03))
    f.add_eyes()


def man_shirt_trousers(seed=1, skin=1, c=((0.30, 0.48, 0.70), (0.13, 0.15, 0.22), (0.07, 0.055, 0.05))):
    f = F.Figure(Human(gender=1.0, age=0.5, weight=0.5, muscle=0.55, height=0.46, seed=seed), skin); _body(f, forearm=0.50); k = f.k; p = Person(f, seed, 0.92)
    f.garment("trousers", ["pelvis", "thigh", "calf", "spine_01"], c[1], 0.022, top=f.waist_y + 0.02 * k, leg_to=f.ankle_y - 0.012, smoothing=3, straight_leg=0.088); f.shoes(c[2])
    p.gown("shirt", c[0], (0.066, 0.030), f.hip_y - 0.075 * k, [(0, 1.02), (0.5, 0.99), (1, 1.08)], off=0.012, folds=7, legs=True, size=((24, 13), (12, 8), (8, 4)), pattern=F.placket(np.array(c[0]) * 0.72, f.shoulder_y), extra=p.worn('trousers'))
    p.collar(np.array(c[0]) * 0.97); p.sleeves("sleeve", c[0], 0.70, [(0, 0.015), (0.7, 0.026)], size=((10, 7), (6, 4), (4, 3))); return p


def man_kaftan(seed=2, skin=0, c=((0.90, 0.89, 0.86), (0.55, 0.12, 0.14), (0.22, 0.14, 0.09)), elder=False):
    f = F.Figure(Human(gender=1.0, age=0.82 if elder else 0.55, weight=0.56, height=0.45, seed=seed), skin, hair=F.GREY_HAIR if elder else F.HAIR); _body(f, beard=F.GREY_HAIR if elder else None); k = f.k; p = Person(f, seed, 0.92); n0 = f.h.joint("neck")
    f.garment("trousers", ["calf"], np.array(c[0]) * 0.97, 0.016, leg_to=f.ankle_y - 0.008, smoothing=2, straight_leg=0.066); f.shoes(c[2]); y0 = f.eye_y + 0.062 * k; f.kufi(c[1], pattern=F.lattice(np.clip(np.array(c[1]) * 1.6 + 0.15, 0, 1), y0 + 0.004, y0 + 0.040 * k))
    p.gown("gown", c[0], (0.064, 0.036), f.knee_y - 0.16 * k, [(0, 1.12), (0.35, 1.14), (0.6, 1.24), (1, 1.52)], off=0.014, folds=8,
           pattern=F.placket(np.array(c[0]) * 0.80, f.shoulder_y, long=0.30) if elder else F.embroidery(np.array(c[0]) * 0.66 + np.array(c[2]) * 0.1, (0.0, f.shoulder_y + 0.03 * k, n0[2]), 0.075 * k, 0.24 * k))
    p.sleeves("sleeve", c[0], 1.90, [(0, 0.017), (1, 0.022), (1.9, 0.030)]); return p


def man_babban_riga(seed=4, skin=1, c=((0.16, 0.28, 0.62), (0.92, 0.92, 0.90), (0.82, 0.66, 0.30))):
    old = skin == 2                                                              # one of the three is an elder, with grey hair and beard
    f = F.Figure(Human(gender=1.0, age=0.6, weight=0.62, height=0.47, seed=seed), skin, hair=F.GREY_HAIR if old else F.HAIR); _body(f, beard=F.GREY_HAIR if old else None); k = f.k; p = Person(f, seed, 0.91, 0.8); n0 = f.h.joint("neck")
    f.garment("trousers", ["calf"], c[1], 0.018, leg_to=f.ankle_y - 0.008, smoothing=2, straight_leg=0.075); f.shoes((0.20, 0.13, 0.08)); y0 = f.eye_y + 0.062 * k; f.kufi(c[2], pattern=F.lattice(c[0], y0 + 0.004, f.top))
    p.gown("riga", c[0], (0.070, 0.030), f.knee_y - 0.20 * k, [(0, 1.34), (0.4, 1.62), (1, 2.10)], off=0.022, folds=8, depth=1.25, pattern=F.embroidery(c[2], (0.0, f.shoulder_y + 0.03 * k, n0[2]), 0.12 * k, 0.40 * k))
    p.sleeves("sleeve", c[0], 1.86, [(0, 0.030), (0.6, 0.060), (1.86, 0.125)], size=((12, 10), (7, 6), (4, 4))); return p


def woman_wrapper(seed=6, skin=2, c=((0.12, 0.45, 0.25), (0.86, 0.66, 0.18), (0.08, 0.08, 0.08)), head_load=False):
    f = F.Figure(Human(gender=0.0, age=0.60 if head_load else 0.45, weight=0.66 if head_load else 0.52, height=0.46, seed=seed), skin); _body(f, forearm=1.18 if head_load else None, hair_painted=False); k = f.k; p = Person(f, seed, 1.03, 0.7 if head_load else 0.9); f.shoes(SHOE)
    p.gown("wrapper", c[0], (0.066, 0.036), 0.075 * k, [(0, 1.04), (0.4, 1.10), (0.6, 1.18), (1, 1.36)], off=0.012, folds=6, depth=0.8, pattern=F.ankara(c[1], c[2], radius=0.19), show=f.hip_y + 0.07 * k, size=((26, 14), (14, 8), (8, 4)))
    p.gown("blouse", c[0], (0.064, 0.038), f.hip_y - 0.035 * k, [(0, 1.10), (0.6, 1.08), (1, 1.32)], off=0.020, folds=8, pattern=F.ankara(c[1], c[2], radius=0.17), size=((24, 11 if head_load else 6), (12, 7 if head_load else 4), (8, 4 if head_load else 2)), show=None if head_load else f.shoulder_y - 0.17 * k)
    p.sleeves("sleeve", c[0], 1.22 if head_load else 1.90, [(0, 0.017), (1, 0.024), (1.9, 0.034)], pattern=F.ankara(c[1], c[2], radius=0.06), show=None if head_load else 0.45)
    if head_load: y = f.head_tie(c[1], pattern=F.ankara(c[0], c[2], cell=0.05, radius=0.11)); f.basin(y - 0.01)
    else: veil(p, c[1] if sum(c[1]) < 2.4 else np.array(c[1]) * 0.9, f.shoulder_y - 0.27 * k, ("blouse", "sleeve"))
    return p


def woman_long(seed=3, skin=1, c=((0.10, 0.36, 0.38), (0.86, 0.80, 0.68), (0.06, 0.06, 0.06)), abaya=False, age=0.5, height=0.47):
    f = F.Figure(Human(gender=0.0, age=age, weight=0.5, height=height, seed=seed), skin); _body(f, hair_painted=False); k = f.k; child = age < 0.3; p = Person(f, seed, 0.88 if child else 1.03, 0.9); f.shoes(c[2])
    p.gown("dress", c[0], (0.064, 0.036), (0.16 if child else 0.055) * k, [(0, 1.10), (0.4, 1.16), (0.6, 1.26), (1, 1.78 if abaya else 1.62)], off=0.014, folds=9, depth=1.1 if abaya else 1.0, show=f.shoulder_y - (0.27 if abaya else 0.22) * k, size=((26, 17), (14, 9), (8, 5)))
    p.sleeves("sleeve", c[0], 1.92, [(0, 0.017), (1, 0.024), (1.92, 0.055 if abaya else 0.028)], show=0.50); veil(p, c[1], f.shoulder_y - (0.36 if abaya else 0.31) * k, ("dress", "sleeve")); return p


def veil(p, colour, drape_to, over):
    """A hijab: a hood that lies on the head with a clean oval left open for the face, and over its lower edge the part that falls over shoulders, chest and upper arms, laid on whatever the woman wears."""
    f = p.fig; k = f.k; h = f.h; v = h.verts; c = f.head_c; C = np.array([0.0, f.eye_y - 0.005 * k, c[2] - 0.005]); cy = f.eye_y - 0.026 * k; ex, ey = 0.0600 * k, 0.0860 * k; body = h.mask("body")
    head = f.head & body; fo = np.hypot(v[:, 0] / ex, (v[:, 1] - cy) / ey); front = v[:, 2] > c[2] + f.head_hd * 0.25; low = f.eye_y - 0.150 * k; pts = v[head & ~(front & (fo < 1.05)) & (v[:, 1] > low)]
    bm = bmesh.new(); [bm.verts.new(tuple(q)) for q in pts]; bmesh.ops.convex_hull(bm, input=bm.verts); shell = BVHTree.FromBMesh(bm); bm.free(); face = BVHTree.FromPolygons([tuple(q) for q in v], [tuple(int(i) for i in q) for q in f.body_faces if head[q[0]]])

    def rest(s, r):
        out = []
        for ph in np.linspace(0, 2 * np.pi, s + 1):
            x, y = ex * math.sin(ph), cy + ey * math.cos(ph); hit = face.ray_cast(Vector((x, y, 0.6)), Vector((0, 0, -1))); e = np.array([x, y, (hit[0].z if hit[0] is not None else c[2]) + 0.0015]); de = (e - C) / np.linalg.norm(e - C); re = np.linalg.norm(e - C); b = np.array([0, -0.10, -0.995]); col = [e]
            for t in np.linspace(0, 1, r)[1:]:
                t = t ** 0.8; w = min(1.0, t / 0.22); an = math.acos(float(np.clip(de @ b, -1, 1))); d = (math.sin((1 - t) * an) * de + math.sin(t * an) * b) / math.sin(an); hit = shell.ray_cast(Vector(C + d * 0.8), Vector(-d)); R = 0.8 - hit[3] if hit[0] is not None else re
                fold = 0.0035 * math.sin(t * 15 + 1.5 * math.sin(ph * 2)) * min(1, t * 3); col.append(C + d * ((R + 0.010 * k + fold) * w + (re + 0.004) * (1 - w)))
            out.append(col)
        return clear(np.array(out).transpose(1, 0, 2), pts, 0.004, flip=True, hem=False)
    keep = {}
    def hood(tr, s, r):
        if (s, r) not in keep: keep[(s, r)] = rest(s, r)
        G = keep[(s, r)]; return p.rig.skin(G.reshape(-1, 3), bone="head", pose=tr).reshape(G.shape)
    p.grids.append(Grid("hood", hood, lambda r: np.linspace(0, 1, r), ((26, 9), (14, 6), (8, 5)), (0.62 * k, 0.34 * k), colour, flip=True))
    def top(tr):
        q = hood(tr, 40, 20).reshape(-1, 3); n = f.at("neck", "neck_01", tr); a = 2 * np.pi * np.arange(FINE) / FINE; up = 0.5 - 0.5 * np.cos(a); y0 = n[1] + 0.050 * k; y1 = y0 + 0.045 * k; m = None; R = []
        for y in (y0, y1):
            h = q[np.abs(q[:, 1] - y) < 0.022 * k]; m = np.array([(h[:, 0].min() + h[:, 0].max()) / 2, y0, (h[:, 2].min() + h[:, 2].max()) / 2]) if m is None else m; R.append(reach(hull(h[:, [0, 2]]), m[[0, 2]], a) + 0.004 * k)
        return m, R[0] * (1 - up) + R[1] * up, (y1 - y0) * up
    p.gown("veil", colour, (0.07, 0.05), drape_to, [(0, 1.42), (0.5, 1.50), (1, 1.66)], off=0.016, folds=7, depth=0.9, legs=False, arms=1.05, extra=p.shell(over), top=top, size=((28, 15), (14, 9), (8, 5)))


def boy_school(seed=8, skin=0, c=((0.93, 0.93, 0.91), (0.12, 0.16, 0.34), (0.30, 0.18, 0.10))):
    f = F.Figure(Human(gender=1.0, age=0.19, weight=0.45, height=0.5, seed=seed, face_strength=0.3), skin); _body(f, forearm=0.48, calf=True); k = f.k; p = Person(f, seed, 0.82)
    f.garment("shorts", ["pelvis", "thigh", "spine_01"], c[1], 0.020, top=f.waist_y + 0.02 * k, leg_to=f.knee_y + 0.02, smoothing=3, straight_leg=0.082); f.bag(c[2]); f.shoes((0.05, 0.05, 0.05))
    p.gown("shirt", c[0], (0.064, 0.030), f.hip_y - 0.06 * k, [(0, 1.02), (0.5, 1.00), (1, 1.10)], off=0.011, folds=7, size=((22, 12), (12, 8), (8, 4)), pattern=F.placket(np.array(c[0]) * 0.80, f.shoulder_y), extra=p.worn('shorts'))
    p.collar(np.array(c[0]) * 0.97); p.sleeves("sleeve", c[0], 0.66, [(0, 0.015), (0.66, 0.026)], size=((9, 7), (6, 4), (4, 3))); return p


DESIGNS = {
    "man_kaftan_cap": man_kaftan, "man_babban_riga": man_babban_riga, "man_shirt_trousers": man_shirt_trousers,
    "man_kaftan_plain": lambda seed=5, skin=1, c=((0.55, 0.57, 0.58), (0.92, 0.92, 0.90), (0.22, 0.14, 0.09)): man_kaftan(seed, skin, c, elder=True),
    "woman_hijab_wrapper": woman_wrapper, "woman_hijab_long": woman_long,
    "woman_abaya": lambda seed=7, skin=0, c=((0.05, 0.05, 0.06), (0.06, 0.06, 0.07), (0.05, 0.05, 0.05)): woman_long(seed, skin, c, abaya=True),
    "woman_market_headload": lambda seed=9, skin=0, c=((0.80, 0.36, 0.10), (0.86, 0.66, 0.18), (0.10, 0.20, 0.45)): woman_wrapper(seed, skin, c, head_load=True),
    "boy_school": boy_school,
    "girl_school_hijab": lambda seed=10, skin=2, c=((0.12, 0.18, 0.36), (0.94, 0.94, 0.93), (0.06, 0.06, 0.06)): woman_long(seed, skin, c, age=0.19, height=0.5),
}
