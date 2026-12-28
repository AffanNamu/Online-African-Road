"""Clothes that hang (instead of being skinned to the bones): a gown, a shirt, a sleeve or a cape is a grid of points that is laid over the POSED body, frame by frame, the way cloth lies on a person: over the
shoulders, straight down from the hips, pushed out by a leg that steps forward, with as much cloth in every ring as was cut for it; what is left over falls in folds. The grid has the same points in every
frame and the same places in the texture at every level of detail, so its hems stay clean lines however few triangles it gets."""
from __future__ import annotations
import math
import numpy as np
import bpy  # noqa: F401  (mathutils comes with it)
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from .rig import _rot_between


def creases(q, seed):
    """Folds between 0 and 1: soft ridges of a wandering field. `q` carries how often they come in each direction."""
    q = np.asarray(q) * 2.3; r = np.random.default_rng(seed); w = lambda k, g: sum(np.sin(q @ (r.normal(size=3) * k) + r.uniform(0, 6.3)) for _ in range(g)) / math.sqrt(g)
    bend = np.column_stack([w(0.35, 3), w(0.35, 3), w(0.35, 3)]); q = q + 0.55 * bend; return np.clip(1.0 - np.abs(w(1.0, 4)) * 1.15, 0, 1) ** 1.7


def hull(p):
    """Convex hull of points in the plane, counter-clockwise."""
    p = np.unique(np.round(p, 5), axis=0); p = p[np.lexsort((p[:, 1], p[:, 0]))]
    if len(p) < 3: return p
    def half(q):
        h = []
        for a in q:
            while len(h) >= 2 and (h[-1][0] - h[-2][0]) * (a[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (a[0] - h[-2][0]) <= 0: h.pop()
            h.append(a)
        return h
    a, b = half(list(p)), half(list(p[::-1])); return np.array(a[:-1] + b[:-1])


def reach(h, c, ang):
    """How far the hull reaches from `c` in every direction `ang` (0 = +z, a quarter turn = +x)."""
    d = np.column_stack([np.sin(ang), np.cos(ang)]); a = h - c; b = np.roll(a, -1, 0) - a; out = np.zeros(len(ang))
    for i, q in enumerate(d):
        den = q[0] * b[:, 1] - q[1] * b[:, 0]; ok = np.abs(den) > 1e-12; t = np.full(len(a), -1.0); s = np.full(len(a), -1.0); t[ok] = (a[ok, 0] * b[ok, 1] - a[ok, 1] * b[ok, 0]) / den[ok]; s[ok] = (a[ok, 0] * q[1] - a[ok, 1] * q[0]) / den[ok]
        m = ok & (s >= -1e-6) & (s <= 1 + 1e-6) & (t > 0); out[i] = t[m].max() if m.any() else 0.0
    return out


def round_smooth(r, n=1):
    for _ in range(n): r = (np.roll(r, 1, -1) + 2 * r + np.roll(r, -1, -1)) / 4
    return r


FINE = 72                                                                    # directions in which the hanging cloth is worked out


class Hang:
    """A gown, shirt or cape. `cut`: the length of cloth in a ring, as [(t, metres)] from the chest (t = 0) to the hem (t = 1); `support(tr)`: the points it lies on (torso, and legs or arms), and the
    triangles its shoulders lie on. A figure's `k` scales it."""
    ELEV = [66, 52, 38, 25, 13, 4]

    def __init__(self, neck, hem, cut, support, off=0.014, folds=9, depth=1.0, seed=0, top=None, over_arms=False): self.over_arms = over_arms; self.neck, self.hem, self.cut, self.support, self.off, self.folds, self.depth, self.seed, self.top = neck, hem, cut, support, off, folds, depth, seed, top

    def rows(self, fig, tr, dense=44, sides=26):
        k = fig.k; pts, tri = self.support(tr); n0, sh = fig.at("neck", "neck_01", tr), fig.at_y(fig.shoulder_y, "spine_03", tr); ang = 2 * np.pi * np.arange(FINE) / FINE; dirs = np.column_stack([np.sin(ang), np.cos(ang)])
        bvh = BVHTree.FromPolygons([tuple(p) for p in tri[0]], [tuple(int(i) for i in f) for f in tri[1]], all_triangles=True); y0 = sh - 0.075 * k; ch = pts[np.abs(pts[:, 1] - y0) < 0.03 * k]; c0 = np.array([(ch[:, 0].min() + ch[:, 0].max()) / 2, (ch[:, 2].min() + ch[:, 2].max()) / 2]); C = Vector((c0[0], y0, c0[1]))
        R, Yy, Cc = [], [], []                                                # polar rows: distance, height and middle of every point
        nk = self.top(tr) if self.top else None
        if nk is None:
            yn = n0[1] + self.neck[1] * k; q = fig.neck_points(tr); q = q[np.abs(q[:, 1] - yn) < 0.016 * k][:, [0, 2]]; cn = (q.min(0) + q.max(0)) / 2; nk = np.array([cn[0], yn, cn[1]]), np.maximum(round_smooth(reach(hull(q), cn, ang), 4) + 0.005, self.neck[0] * k * 0.85)
        P = [np.column_stack([nk[0][0] + dirs[:, 0] * nk[1], np.full(FINE, nk[0][1]) + (nk[2] if self.top else -0.016 * k * np.cos(ang)), nk[0][2] + dirs[:, 1] * nk[1]])]
        shoulder = []; side = 9.0 if self.over_arms else abs(float(fig.at("l-shoulder", "upperarm_l", tr)[0] - C.x)) * 0.5 + abs(float(fig.at("r-shoulder", "upperarm_r", tr)[0] - C.x)) * 0.5 - 0.004 * k      # the gown ends at the shoulder seam: the sleeve goes on from there
        for e in self.ELEV:
            ce, se = math.cos(math.radians(e)), math.sin(math.radians(e)); r = np.zeros(FINE)
            for i, d in enumerate(dirs):
                v = Vector((d[0] * ce, se, d[1] * ce)); hit = bvh.ray_cast(C + v * 0.7, -v, 0.7); r[i] = 0.7 - hit[3] if hit[0] is not None else np.nan
            bad = np.isnan(r); r[bad] = np.interp(np.nonzero(bad)[0], np.nonzero(~bad)[0], r[~bad], period=FINE) if (~bad).any() else 0.12 * k
            r = np.maximum(round_smooth(r, 6), r - 0.004) + self.off; r = round_smooth(r, 3); r = np.minimum(r, side / np.maximum(1e-3, ce * np.abs(dirs[:, 0]))); shoulder.append(r); P.append(np.column_stack([C.x + dirs[:, 0] * ce * r, np.full(FINE, y0 + se * 0.0) + se * r, C.z + dirs[:, 1] * ce * r]))
        pts = pts[(np.abs(pts[:, 0] - C.x) < side) | (pts[:, 1] < y0 - 0.25 * k)]; self.under = pts; hy = fig.at_y(fig.hip_y, "pelvis", tr); hem = self.hem + (sh - fig.shoulder_y if self.over_arms else (hy - fig.hip_y) * min(1.0, max(0.0, self.hem / fig.hip_y * 1.35 - 0.35)))      # a cape goes down with the shoulders, a shirt with the hips, a skirt to the ankles hardly
        ys = np.linspace(y0 - 0.012 * k, min(hem, y0 - 0.15 * k), dense); H, per, cen = [], [], []; hip = None
        for y in ys:
            q = pts[np.abs(pts[:, 1] - y) < 0.020 * k][:, [0, 2]]
            if hip is not None and y < hy: q = np.vstack([q, hip]) if len(q) else hip
            h = hull(q) if len(q) > 2 else H[-1]; H.append(h); per.append(np.linalg.norm(np.roll(h, -1, 0) - h, axis=1).sum()); cen.append((h.min(0) + h.max(0)) / 2)
            if y >= hy - 0.02 * k: m = h.mean(0); hip = m + (h - m) * 0.90        # below the hips the cloth falls from the hips, whatever the legs do inside it
        cen = np.array(cen); ker = np.hanning(9); ker /= ker.sum(); pad = lambda a: np.pad(a, [(4, 4)] + [(0, 0)] * (a.ndim - 1), mode="edge"); sm = lambda a: np.apply_along_axis(lambda x: np.convolve(x, ker, "valid"), 0, pad(a)); cen = sm(cen)
        S = np.array([reach(h, c, ang) for h, c in zip(H, cen)]); S = np.maximum(sm(S), S - 0.002); w = max(1, round(FINE / sides / 2)); S = round_smooth(np.max([np.roll(S, j, 1) for j in range(-w, w + 1)], 0), 2); t = np.linspace(0, 1, dense); cut = np.interp(t, [a for a, _ in self.cut], [b * k for _, b in self.cut]); per = sm(np.array(per)); spare = np.maximum((cut - per) / (2 * np.pi), self.off * (0.7 + 0.3 * t))
        rng = np.random.default_rng(self.seed); f = self.folds; wave = sum(a * np.sin(ang * m + p) for a, m, p in ((0.55, f, rng.uniform(0, 6.3)), (0.40, f - 2, rng.uniform(0, 6.3)), (0.35, f + 3, rng.uniform(0, 6.3)), (0.25, 3, rng.uniform(0, 6.3))))
        grow = np.clip(t * 1.25 - 0.12, 0, 1); deep = np.clip(spare * 0.62 - 0.004, 0, 0.034 * k) * grow * self.depth; R = S + spare[:, None] * 0.92 + deep[:, None] * wave[None, :]; R = np.maximum(R, S + self.off * 0.45); r1 = np.linalg.norm(P[-1][:, [0, 2]] - cen[0], axis=1)
        for i in range(min(5, dense)): w = (i + 1) / 6; R[i] = np.maximum(R[i] * w + r1 * (1 - w), S[i] + self.off * 0.7)        # the shoulders run into the chest without a step
        for y, c, r in zip(ys, cen, R): P.append(np.column_stack([c[0] + dirs[:, 0] * r, np.full(FINE, y), c[1] + dirs[:, 1] * r]))
        return np.array(P)

    DENSE = 44

    def at(self, rows, show=None):
        """Which of the dense rows a grid of `rows` rings is made of (0 the neck, the last the hem): the same places in the texture at every level of detail. `show` = the share of the way
        down from which the garment is seen under the one above it."""
        top = len(self.ELEV); last = top + self.DENSE
        if show is not None: return top + (last - top) * (show + (1 - show) * np.linspace(0, 1, rows + 1))
        n = max(3, round(rows * (0.46 if self.over_arms else 0.30))); return np.concatenate([np.linspace(0, top, n), top + (last - top) * np.linspace(0, 1, rows - n + 1)[1:] ** 0.92])

    def places(self, rows, show=None): a = self.at(rows, show); z = self.at(rows, show)[0]; return (a - z) / (a[-1] - z)

    def grid(self, fig, tr, sides, rows, show=None):
        """(rows, sides + 1, 3): the neckline, the shoulders, then rings to the hem; or only the part that is seen."""
        D = self.rows(fig, tr, self.DENSE, sides); at = self.at(rows, show); i = np.clip(at.astype(int), 0, len(D) - 2); w = (at - i)[:, None, None]; G = D[i] * (1 - w) + D[i + 1] * w
        a = np.linspace(0, FINE, sides + 1); j = a.astype(int) % FINE; w = (a - a.astype(int))[None, :, None]; return clear(G[:, j] * (1 - w) + G[:, (j + 1) % FINE] * w, self.under, self.off * 0.6)


def clear(G, pts, gap, rounds=4, flip=False, hem=True):
    """Lifts a coarse grid of cloth wherever something under it would show through: every point of what it covers ends at least `gap` below the nearest cloth."""
    n, m = G.shape[:2]; T = quads(n, m, flip); pts = pts if not hem else pts[(pts[:, 1] < G[1:, :, 1].max() + 0.02) & (pts[:, 1] > G[-1, :, 1].min() - 0.01)]; pts = pts[:: max(1, len(pts) // 3500)]
    for _ in range(rounds):
        V = G.reshape(-1, 3); b = BVHTree.FromPolygons([tuple(p) for p in V], [tuple(int(i) for i in t) for t in T], all_triangles=True); move = np.zeros(len(V)); dirs = np.zeros_like(V); any_ = False
        for p in pts:
            loc, nn, fi, d = b.find_nearest(Vector(p), 0.06)
            if loc is None: continue
            e = p - np.array(loc); nn = np.array(nn); h = float(e @ nn)
            if h < -gap or np.linalg.norm(e - h * nn) > 0.003: continue
            any_ = True
            for i in T[fi]:
                if h + gap > move[i]: move[i] = h + gap; dirs[i] = nn
        if not any_: break
        D = (dirs * move[:, None]).reshape(n, m, 3); D[0] = 0; seam = np.where((np.linalg.norm(D[:, 0], axis=1) > np.linalg.norm(D[:, -1], axis=1))[:, None], D[:, 0], D[:, -1]); D[:, 0] = D[:, -1] = seam; D[-1] *= [1, 0 if hem else 1, 1]; G = G + D * 1.05
    return G


class Sleeve:
    """A sleeve (or a cuff of one) round an arm, from inside the shoulder to `end` (1 the elbow, 2 the wrist). `wide`: [(t, metres of air)]; a wide sleeve hangs below the arm."""
    def __init__(self, side, end, wide, start=-0.37, folds=1.0, seed=0): self.side, self.end, self.wide, self.start, self.folds, self.seed = side, end, wide, start, folds, seed

    def ts(self, rows):
        dome = 3 if rows > 5 else 2; return np.concatenate([np.linspace(self.start, 0.09, dome), np.linspace(0.09, self.end, rows - dome)[1:]]) if self.start < 0 else np.linspace(self.start, self.end, rows - 1)

    def places(self, rows): t = self.ts(rows); return np.append((t - t[0]) / (t[-1] - t[0]) * 0.96, 1.0)

    def grid(self, fig, tr, sides, rows):
        s, kk = (1, "l") if self.side > 0 else (-1, "r"); k = fig.k; S, E, W = fig.at(f"{kk}-shoulder", f"upperarm_{kk}", tr), fig.at(f"{kk}-elbow", f"lowerarm_{kk}", tr), fig.at(f"{kk}-hand", f"lowerarm_{kk}", tr); ts = self.ts(rows); u1, u2 = E - S, W - E; out = []
        A = fig.arm_points(kk, tr); arm_t, arm_p = A; ang = 2 * np.pi * np.arange(sides + 1) / sides; d1, d2 = u1 / np.linalg.norm(u1), u2 / np.linalg.norm(u2); down = np.array([0, -1.0, 0])
        for t in ts:
            c = S + u1 * t if t <= 1 else E + u2 * (t - 1); b = np.clip((t - 0.80) / 0.40, 0, 1); b = b * b * (3 - 2 * b); d = d1 * (1 - b) + d2 * b; d /= np.linalg.norm(d); tu = _rot_between(down, d); a, e = tu[:, 0], tu[:, 2]            # the ring turns with the arm, however far it is raised: never inside out
            m = np.abs(arm_t - np.clip(t, 0.12, 1.86)) < 0.09; q = arm_p[m] - (S + u1 * np.clip(t, 0.12, 1.86) if t <= 1 else E + u2 * (np.clip(t, 0.12, 1.86) - 1)); q = q - np.outer(q @ d, d); mx, mz = (q @ a), (q @ e); ca, ce = (mx.max() + mx.min()) / 2, (mz.max() + mz.min()) / 2; ra, re = (mx.max() - mx.min()) / 2, (mz.max() - mz.min()) / 2
            air = float(np.interp(t, [x for x, _ in self.wide], [y for _, y in self.wide])) * k; g = down - d * (down @ d); mid = c + a * ca + e * ce + g * max(0.0, air - 0.016 * k) * 0.9
            q0 = np.clip((t + 0.385) / 0.50, 0, 1); q0 = math.sqrt(1 - (1 - q0) ** 2); ring = (np.sin(ang)[:, None] * a * (ra + air) + np.cos(ang)[:, None] * e * (re + air)) * q0;  f = creases(np.column_stack([np.full(sides + 1, t * 9.0 * 0.45 + 3 * s), np.sin(ang) * 1.1, np.cos(ang) * 1.1]), self.seed + 5) - 0.35; bend = math.exp(-((t - 1.0) / 0.35) ** 2)
            ring *= (1 + self.folds * f * (0.10 + 0.14 * bend) * min(1.0, air / 0.012))[:, None]; out.append(mid + ring); inner = c + a * ca + e * ce - d * 0.012 * k + np.sin(ang)[:, None] * a * ra * 0.85 + np.cos(ang)[:, None] * e * re * 0.85
        return np.array(out + [inner])                                          # the end is closed round the arm, a little inside


def quads(rows, cols, flip=False):
    """Triangles of a grid of (rows, cols) points whose rows run downwards and whose columns run from +z to +x: facing out."""
    i = np.arange(rows - 1)[:, None] * cols + np.arange(cols - 1)[None, :]; i = i.ravel(); a, b, c, d = i, i + 1, i + cols, i + cols + 1; t = np.concatenate([np.column_stack([a, c, d]), np.column_stack([a, d, b])]); return t[:, ::-1] if flip else t
