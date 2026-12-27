"""A dressed person from the shaped human base: what is seen of the body (head, hands, feet), painted skin, hair, brows, lips and eyes, and the clothes that sit close on it, fitted
from the base mesh's own "tights" helper (trousers, shorts) or sized on this very head and foot (caps, shoes). What hangs (gowns, shirts, sleeves, scarves) is in cloth.py; the ten people are in street.py.
Pure numpy: a figure is a list of parts (name, vertices in metres, faces, vertex colours in sRGB 0..1). Blender only turns them into meshes."""
from __future__ import annotations
import json
from functools import lru_cache
import numpy as np
from .human import Human, base, data_dir

SKIN = [(0.27, 0.17, 0.125), (0.37, 0.24, 0.17), (0.48, 0.32, 0.225)]             # deep, medium and lighter brown
HAIR = (0.035, 0.03, 0.028); GREY_HAIR = (0.62, 0.61, 0.60)


@lru_cache(maxsize=1)
def bone_of():
    """For every vertex of the body: the index of its strongest bone in the game rig, and the bone names."""
    w = json.loads((data_dir() / "rigs" / "standard" / "weights.game_engine.json").read_text())["weights"]; names = sorted(w)
    n = len(base()[0]); best = np.full(n, -1); bw = np.zeros(n)
    for i, b in enumerate(names):
        for v, x in w[b]:
            if x > bw[v]: bw[v] = x; best[v] = i
    return best, names


def _region(names_wanted):
    best, names = bone_of(); want = {i for i, n in enumerate(names) if any(n.startswith(p) for p in names_wanted)}
    return np.isin(best, list(want))


def _normals(verts, faces):
    n = np.zeros_like(verts)
    for f in faces:
        p = verts[f]; fn = np.cross(p[1] - p[0], p[2] - p[0])
        for i in f: n[i] += fn
    l = np.linalg.norm(n, axis=1, keepdims=True); l[l < 1e-12] = 1.0
    return n / l


def _sub(verts, faces, keep_vertex, colours=None):
    """The faces whose vertices are all kept, re-indexed."""
    idx = -np.ones(len(verts), dtype=np.int64); ids = np.nonzero(keep_vertex)[0]; idx[ids] = np.arange(len(ids))
    out = [[int(idx[i]) for i in f] for f in faces if all(keep_vertex[i] for i in f)]
    return verts[ids].copy(), out, (colours[ids].copy() if colours is not None else None), ids


def _nearest_bone(points, body_pts, body_bone, chunk=400):
    out = np.empty(len(points), dtype=np.int64)
    for a in range(0, len(points), chunk):
        d = ((points[a:a + chunk, None, :] - body_pts[None, :, :]) ** 2).sum(-1); out[a:a + chunk] = body_bone[d.argmin(1)]
    return out


def _mask_at_uv(name, h: Human):
    """A UV mask of the base data (lips, eyelids, fingernails) sampled at every vertex: 0..1."""
    from PIL import Image
    im = np.asarray(Image.open(data_dir() / "textures" / name).convert("L"), dtype=np.float64) / 255.0
    vt = np.zeros((len(h.verts), 2))
    for f, fu in zip(h.faces, h.fuv):
        for v, u in zip(f, fu):
            if u >= 0: vt[v] = h.uvs[u]
    x = np.clip((vt[:, 0] * (im.shape[1] - 1)).astype(int), 0, im.shape[1] - 1); y = np.clip(((1.0 - vt[:, 1]) * (im.shape[0] - 1)).astype(int), 0, im.shape[0] - 1)
    return im[y, x]


def lathe(rings, sides=20, cap_top=True, cap_bottom=False):
    """A turned shape about a vertical axis: rings of (y, cx, cz, rx, rz) from the bottom up. Returns (verts, faces)."""
    v = []; f = []
    for (y, cx, cz, rx, rz) in rings:
        for i in range(sides):
            a = 2 * np.pi * (i + 0.5) / sides; v.append([cx + np.sin(a) * rx, y, cz + np.cos(a) * rz])
    for r in range(len(rings) - 1):
        for i in range(sides):
            a0, c0, a1, c1 = r * sides + i, r * sides + (i + 1) % sides, (r + 1) * sides + i, (r + 1) * sides + (i + 1) % sides; f.append([a0, c0, c1, a1])
    if cap_top:
        y, cx, cz, _, _ = rings[-1]; v.append([cx, y, cz]); c = len(v) - 1; k = (len(rings) - 1) * sides
        for i in range(sides): f.append([c, k + i, k + (i + 1) % sides])
    if cap_bottom:
        y, cx, cz, _, _ = rings[0]; v.append([cx, y, cz]); c = len(v) - 1
        for i in range(sides): f.append([c, (i + 1) % sides, i])
    return np.array(v), f


def smooth(verts, faces, iterations=3, lam=0.5, keep=None):
    """Laplacian smoothing: every vertex moves towards the mean of its neighbours. `keep` vertices (a boolean mask) stay where they are (hems, collars)."""
    n = len(verts); nb = [set() for _ in range(n)]
    for f in faces:
        for a, b in zip(f, f[1:] + f[:1]): nb[a].add(b); nb[b].add(a)
    v = verts.copy()
    for _ in range(iterations):
        m = np.array([v[list(x)].mean(0) if x else v[i] for i, x in enumerate(nb)]); nv = v + lam * (m - v)
        if keep is not None: nv[keep] = v[keep]
        v = nv
    return v


class Figure:
    """A person in the rest pose: `parts` is a list of dicts (name, verts, faces, colours, kind = skin | cloth | eye, and `ids` = the base-mesh vertex each vertex was made from, or `bone`)."""
    def __init__(self, h: Human, skin=1, hair=HAIR):
        self.h = h; self.parts = []; self.skin = np.array(SKIN[skin]); self.hair = np.array(hair)
        self.best, self.names = bone_of()
        self.eye_l, self.eye_r = h.joint("l-eye"), h.joint("r-eye"); self.eye_y = float((self.eye_l[1] + self.eye_r[1]) / 2)
        self.head = _region(["head", "neck"]) & h.mask("body")
        hp = h.verts[_region(["head"]) & h.mask("body")]
        self.head_c = np.array([0.0, 0.0, float((hp[:, 2].max() + hp[:, 2].min()) / 2)]); self.head_hw = float(np.abs(hp[:, 0]).max()); self.head_hd = float((hp[:, 2].max() - hp[:, 2].min()) / 2)
        self.top = float(hp[:, 1].max()); self.k = h.stature / 1.75                                            # sizes of garments scale with the person
        self.body_faces = [f for f in h.faces if max(f) < 13380]
        n = np.zeros_like(h.verts); bn = _normals(h.verts, self.body_faces); n[:] = bn; self.body_n = n
        self.shoulder_y = float(h.joint("l-shoulder")[1]); self.waist_y = float(h.joint("spine-4")[1]); self.hip_y = float(h.joint("l-upper-leg")[1])
        self.knee_y = float(h.joint("l-knee")[1]); self.ankle_y = float(h.joint("l-ankle")[1])

    def _add(self, name, verts, faces, colour, kind, ids=None, bone=None, pattern=None):
        c = np.tile(np.array(colour, dtype=np.float64), (len(verts), 1)) if np.ndim(colour) == 1 else colour
        if pattern is not None and np.ndim(colour) == 1: c = pattern(np.asarray(verts, dtype=np.float64), c)   # previews show the pattern per vertex; the texture bake evaluates it per texel
        self.parts.append(dict(name=name, verts=verts, faces=faces, colours=c, kind=kind, ids=ids, bone=bone, pattern=pattern, colour=(np.array(colour, dtype=np.float64) if np.ndim(colour) == 1 else None)))

    # ------------------------------------------------------------------------------------------ the posed body, for clothes that hang on it (cloth.py)
    def at(self, joint, bone, tr):
        """A joint of the rest body where a pose (R, T of every bone) puts it."""
        i = self._rig().index[bone]; return tr[0][i] @ self.h.joint(joint) + tr[1][i]

    def at_y(self, y, bone, tr):
        r = self._rig(); i = r.index[bone]; return float((tr[0][i] @ np.array([0.0, y, r.head[i][2]]) + tr[1][i])[1])

    def _rig(self):
        if getattr(self, "_r", None) is None:
            from .rig import Rig
            self._r = Rig(self.h)
        return self._r

    def body_at(self, tr):
        """Every vertex of the body in a pose (kept for the last pose asked for)."""
        if getattr(self, "_bt", None) is not tr: ids = np.arange(13380); self._bv = self._rig().skin(self.h.verts[:13380], ids=ids, pose=tr); self._bt = tr
        return self._bv

    def neck_points(self, tr):
        if not hasattr(self, "_np"): v = self.h.verts[:13380]; n = self.h.joint("neck"); self._np = np.nonzero(self.h.mask("body")[:13380] & (np.hypot(v[:, 0] - n[0], v[:, 2] - n[2]) < 0.085 * self.k) & (v[:, 1] > n[1] - 0.05) & (v[:, 1] < n[1] + 0.10))[0]
        return self.body_at(tr)[self._np]

    def arm_points(self, kk, tr):
        if not hasattr(self, "_ap"):
            m = self._arm_param(self.h.verts)[:13380]; on = _region(["upperarm", "lowerarm"])[:13380] & self.h.mask("body")[:13380]; side = np.sign(self.h.verts[:13380, 0]); self._ap = {k: np.nonzero(on & (side == s))[0] for k, s in (("l", 1), ("r", -1))}; self._am = m
        i = self._ap[kk]; return self._am[i], self.body_at(tr)[i]

    def cloth_support(self, legs=True, arms=0.03, extra=None):
        """What a hanging garment lies on: a function of the pose that gives points (torso, legs, the arms up to `arms`) and the triangles under its shoulders. `extra(tr)`: clothes already on, as (points, triangles)."""
        h = self.h; n = 13380; body = h.mask("body")[:n]; am = self._arm_param(h.verts)[:n]; arm = _region(["upperarm", "lowerarm"])[:n]; torso = _region(["spine", "clavicle", "pelvis", "neck"])[:n] | (arm & (am < arms)); leg = _region(["thigh", "calf"])[:n]; keep = body & (torso | (leg if legs else False)) & (h.verts[:n, 1] < self.shoulder_y + 0.09 * self.k)
        faces = np.array([[f[0], f[i], f[i + 1]] for f in self.body_faces for i in range(1, len(f) - 1) if all(keep[v] and torso[v] for v in f)]); used = np.unique(faces); m = np.full(n, -1); m[used] = np.arange(len(used)); tri = m[faces]
        def support(tr):
            v = self.body_at(tr); P, T = [v[keep]], [(v[used], tri)]
            if extra:
                for q, t in extra(tr): P.append(q); T.append((q, t))
            base = 0; V, F = [], []
            for q, t in T: V.append(q); F.append(np.asarray(t) + base); base += len(q)
            return np.concatenate(P), (np.concatenate(V), np.concatenate(F))
        return support

    # ------------------------------------------------------------------------------------------ the body that shows
    def skin_colours(self, hair_painted=True, beard=None):
        h = self.h; n = len(h.verts); c = np.tile(self.skin, (n, 1)).astype(np.float64); v = h.verts; k = self.k
        lips = _mask_at_uv("mpfb_lips.jpg", h)[:, None]; c = c * (1 - 0.5 * lips) + np.array([0.36, 0.15, 0.14]) * 0.5 * lips
        lids = _mask_at_uv("mpfb_eyelids.jpg", h)[:, None]; c = c * (1 - 0.25 * lids)
        nails = _mask_at_uv("mpfb_fingernails.jpg", h)[:, None]; c = c * (1 - 0.5 * nails) + np.array([0.80, 0.64, 0.57]) * 0.5 * nails
        head = self.head; only_head = _region(["head"])
        for e in (self.eye_l, self.eye_r):                                                                     # eyebrows: an arc above each eye
            dx = (v[:, 0] - e[0]) / (0.031 * k); arc = e[1] + (0.027 - 0.006 * dx * dx) * k
            w = np.clip(1 - np.abs(dx), 0, 1) ** 0.5 * np.clip(1 - np.abs(v[:, 1] - arc) / (0.0065 * k), 0, 1) * (v[:, 2] > e[2] - 0.015) * head
            c = c * (1 - 0.9 * w[:, None]) + self.hair * 0.9 * w[:, None]
        if hair_painted:                                                                                       # cropped hair: the scalp above a hairline that falls from the forehead to the nape
            back = np.clip((self.eye_l[2] - 0.02 - v[:, 2]) / (self.head_hd * 1.1), 0, 1)
            line = self.eye_y + (0.066 - 0.115 * back ** 1.2) * k
            w = np.clip((v[:, 1] - line) / (0.008 * k), 0, 1) * head * only_head
            ear = (np.abs(v[:, 0]) > self.head_hw * 0.9) & (v[:, 1] < self.eye_y + 0.03 * k); w = w * ~ear
            c = c * (1 - w[:, None]) + self.hair * w[:, None]
        if beard is not None:                                                                                  # a short beard along the jaw and the chin, not on the neck
            lo, hi = self.eye_y - 0.128 * k, self.eye_y - 0.078 * k; front = np.clip((v[:, 2] - (self.head_c[2] + self.head_hd * 0.05)) / (0.03 * k), 0, 1)
            w = np.clip((hi - v[:, 1]) / (0.012 * k), 0, 1) * np.clip((v[:, 1] - lo) / (0.010 * k), 0, 1) * front * only_head * (1 - lips[:, 0])
            c = c * (1 - 0.8 * w[:, None]) + np.array(beard) * 0.8 * w[:, None]
        return c

    def add_body(self, show, colours):
        """The skin that shows: the named regions, and the base of the neck down to just under the neckline (so no gap opens between the neck and a collar)."""
        v0 = self.h.verts; n0 = self.h.joint("neck")
        throat = (v0[:, 1] > self.shoulder_y - 0.045 * self.k) & ~(self._arm_param(v0) > 0.12) & (np.hypot(v0[:, 0] - n0[0], v0[:, 2] - n0[2]) < 0.085 * self.k)   # round the neck only: under a shoulder it pokes through
        v, f, c, ids = _sub(self.h.verts, self.body_faces, (show | throat) & self.h.mask("body"), colours)
        self._add("body", v, f, c, "skin", ids=ids)

    def add_eyes(self):
        h = self.h
        for g in ("helper-l-eye", "helper-r-eye"):
            m = h.mask(g); v, f, _, ids = _sub(h.verts, h.faces, m); ctr = v.mean(0); d = v - ctr; d /= np.linalg.norm(d, axis=1, keepdims=True) + 1e-9
            ang = np.degrees(np.arccos(np.clip(d[:, 2], -1, 1)))
            c = np.tile(np.array([0.92, 0.90, 0.87]), (len(v), 1)); c[ang < 27] = (0.17, 0.09, 0.05); c[ang < 11] = (0.01, 0.01, 0.01)
            self._add(g, v, f, c, "eye", ids=ids)

    # ------------------------------------------------------------------------------------------ clothes from the helpers
    def _tights(self):
        h = self.h; m = h.mask("helper-tights"); faces = [f for f in h.faces if all(m[i] for i in f)]
        ids = np.nonzero(m)[0]; body = h.mask("body"); bone = _nearest_bone(h.verts[ids], h.verts[body], self.best[body])
        vb = np.full(len(h.verts), -1); vb[ids] = bone
        return m, faces, vb, _normals(h.verts, faces)

    def _arm_param(self, v):
        """How far along the arm a point lies: 0 at the shoulder, 1 at the elbow, 2 at the wrist (each side by its own joints); -1 for points that are not on an arm."""
        h = self.h; out = np.full(len(v), -1.0)
        for side, k in ((1, "l"), (-1, "r")):
            sh, el, wr = h.joint(f"{k}-shoulder"), h.joint(f"{k}-elbow"), h.joint(f"{k}-hand")
            a = (v - sh) @ (el - sh) / ((el - sh) @ (el - sh)); b = (v - el) @ (wr - el) / ((wr - el) @ (wr - el))
            p = np.where(a <= 1.0, a, 1.0 + b); on = (np.sign(v[:, 0]) == side) & (np.abs(v[:, 0]) > abs(sh[0]) * 0.9)
            out = np.where(on, p, out)
        return out

    def garment(self, name, bones, colour, offset, hem=None, top=None, neck=None, sleeve=None, loosen=0.0, smoothing=2, leg_to=None, straight_leg=0.0, kind="cloth", sleeve_flare=0.0, pattern=None):
        """
        A fitted piece: the tights helper over the named bones, pushed out along its normals by `offset` metres (and sideways by `loosen`), with clean edges: `hem` (nothing below this
        height), `top` (nothing above it: a waistband), `neck` (a round neckline of this radius about the neck), `sleeve` (nothing beyond this arm position: 1 = elbow, 2 = wrist),
        `leg_to` (trouser legs end at this height). Vertices just beyond an edge are moved onto it, so every edge is a clean line. `straight_leg` gives trouser legs at least that radius.
        """
        m, faces, vb, nrm = self._tights(); names = self.names; h = self.h; k = self.k
        want = np.array([any(names[b].startswith(p) for p in bones) if b >= 0 else False for b in vb]) & m
        v = h.verts.copy(); v += nrm * offset
        if loosen: v[:, [0, 2]] += nrm[:, [0, 2]] * loosen
        if straight_leg:
            for kk in ("l", "r"):                                                                              # a trouser leg hangs straight: no narrower than this below the thigh
                hip, knee, ank = h.joint(f"{kk}-upper-leg"), h.joint(f"{kk}-knee"), h.joint(f"{kk}-ankle")
                leg = np.array([names[b].startswith((f"thigh_{kk}", f"calf_{kk}")) if b >= 0 else False for b in vb]) & (v[:, 1] < hip[1] - 0.10 * k)
                t = np.clip((knee[1] - v[:, 1]) / (knee[1] - ank[1]), 0, 1); u = np.clip((hip[1] - v[:, 1]) / (hip[1] - knee[1]), 0, 1)
                axis = np.where((v[:, 1] > knee[1])[:, None], hip[[0, 2]] + (knee[[0, 2]] - hip[[0, 2]]) * u[:, None], knee[[0, 2]] + (ank[[0, 2]] - knee[[0, 2]]) * t[:, None])
                d = v[:, [0, 2]] - axis; r = np.linalg.norm(d, axis=1); r[r < 1e-6] = 1e-6; grow = np.maximum(r, straight_leg * k * np.clip(u * 1.5, 0, 1)) / r
                v[leg] = np.column_stack([axis[:, 0] + d[:, 0] * grow, v[:, 1], axis[:, 1] + d[:, 1] * grow])[leg]
        arm_bone = np.array([names[b].startswith(("upperarm", "lowerarm", "hand")) if b >= 0 else False for b in vb])
        arm = np.where(arm_bone, self._arm_param(h.verts), -1.0); on_arm = arm > 0.25                    # only what the rig moves with an arm is sleeve (a thigh beside the hip is not)
        if sleeve_flare:                                                                                       # a wide sleeve: it opens out from the shoulder to the wrist
            for side, kk in ((1, "l"), (-1, "r")):
                s0, el, wr = h.joint(f"{kk}-shoulder"), h.joint(f"{kk}-elbow"), h.joint(f"{kk}-hand"); on = (arm > 0.3) & (np.sign(h.verts[:, 0]) == side)
                ap = np.where((arm <= 1)[:, None], s0 + (el - s0) * np.clip(arm, 0, 1)[:, None], el + (wr - el) * np.clip(arm - 1, 0, 1)[:, None])
                v[on] = (ap + (v - ap) * (1 + sleeve_flare * np.clip(arm / 2.0, 0, 1))[:, None])[on]
        lo = hem if hem is not None else leg_to
        keep = want.copy(); edge = np.zeros(len(v), dtype=bool)
        if lo is not None:
            below = (v[:, 1] < lo) & ~on_arm; band = below & (v[:, 1] > lo - 0.035); v[band, 1] = lo; edge |= band; keep &= ~(below & ~band)
        if top is not None:
            above = v[:, 1] > top; band = above & (v[:, 1] < top + 0.035); v[band, 1] = top; edge |= band; keep &= ~(above & ~band)
        if neck is not None:                                                                                   # a round neckline: a cylinder about the neck
            n0 = h.joint("neck"); d = v[:, [0, 2]] - n0[[0, 2]]; r = np.linalg.norm(d, axis=1); r[r < 1e-6] = 1e-6
            inside = (r < neck) & (v[:, 1] > self.shoulder_y - 0.03 * k); band = inside & (r > neck - 0.035)
            v[band, 0] = n0[0] + d[band, 0] / r[band] * neck; v[band, 2] = n0[2] + d[band, 1] / r[band] * neck; edge |= band; keep &= ~(inside & ~band)
        if sleeve is not None:
            for side, kk in ((1, "l"), (-1, "r")):
                a0, a1 = (h.joint(f"{kk}-shoulder"), h.joint(f"{kk}-elbow")) if sleeve <= 1 else (h.joint(f"{kk}-elbow"), h.joint(f"{kk}-hand"))
                t = sleeve if sleeve <= 1 else sleeve - 1; d = a1 - a0; cut = a0 + d * t; beyond = (arm > sleeve) & (np.sign(h.verts[:, 0]) == side); band = beyond & (arm < sleeve + 0.2)
                v[band] -= np.outer((v[band] - cut) @ d / (d @ d), d); edge |= band; keep &= ~(beyond & ~band)
        faces = [f for f in faces if not all(edge[i] for i in f)]                                              # no faces lying in a cut itself
        pv, pf, _, ids = _sub(v, faces, keep)
        used = np.zeros(len(pv), dtype=bool); used[[i for f in pf for i in f]] = True
        if smoothing: pv = smooth(pv, pf, smoothing, 0.5, keep=edge[ids])
        self._add(name, pv, pf, colour, kind, ids=ids, pattern=pattern)

    def shoes(self, colour, height_extra=0.008):
        """Closed shoes: for each foot a smooth shell from heel to toe (flat sole, rounded upper) sized on the foot itself at eight stations along it. One rigid piece per foot."""
        h = self.h; v = h.verts; feet = _region(["foot", "ball"]) & h.mask("body") & (v[:, 1] < self.ankle_y + 0.01)
        for side, kk in ((1, "l"), (-1, "r")):
            fv = v[feet & (np.sign(v[:, 0]) == side)]
            if len(fv) == 0: continue
            z0, z1 = fv[:, 2].min() - 0.004, fv[:, 2].max() + 0.006; n = 9; arc = 8; rings = []
            for i in range(n):
                z = z0 + (z1 - z0) * i / (n - 1); slab = fv[np.abs(fv[:, 2] - z) < 0.016]
                if len(slab) < 3: slab = fv[np.argsort(np.abs(fv[:, 2] - z))[:12]]
                xc = (slab[:, 0].max() + slab[:, 0].min()) / 2; hw = (slab[:, 0].max() - slab[:, 0].min()) / 2 + 0.006; top = min(slab[:, 1].max() + height_extra, self.ankle_y + 0.02)
                if i == 0 or i == n - 1: hw *= 0.55; top *= 0.75                                                # rounded heel and toe
                rings.append([(xc + hw * np.cos(a), 0.004 + (top - 0.004) * np.sin(a) ** 0.8, z) for a in np.linspace(0, np.pi, arc)])
            pts = np.array([p for r in rings for p in r]); faces = []
            for i in range(n - 1):
                for a in range(arc - 1): faces.append([i * arc + a, (i + 1) * arc + a, (i + 1) * arc + a + 1, i * arc + a + 1])
                faces.append([i * arc + arc - 1, (i + 1) * arc + arc - 1, (i + 1) * arc, i * arc])              # the sole
            faces.append(list(range(arc))); faces.append(list(range((n - 1) * arc + arc - 1, (n - 1) * arc - 1, -1)))
            faces = [f[::-1] for f in faces]                                                                # outward (the rings run over the top from +x to -x)
            self._add(f"shoe_{kk}", pts, faces, colour, "cloth", bone=f"foot_{kk}")

    # ------------------------------------------------------------------------------------------ headwear
    def kufi(self, colour, pattern=None):
        from .cloth import hull, reach, round_smooth
        k = self.k; y0 = self.eye_y + 0.062 * k; hv = self.h.verts[self.head]; q = hv[np.abs(hv[:, 1] - y0) < 0.010 * k][:, [0, 2]]; c = (q.min(0) + q.max(0)) / 2; n = 24; a = 2 * np.pi * np.arange(n) / n
        r = round_smooth(reach(hull(q), c, a), 2) + 0.004; d = np.column_stack([np.sin(a), np.cos(a)]); y1 = self.top + 0.012 * k; rows = [(y0 + 0.004, 0.90), (y0, 1.0), (y0 + 0.5 * (y1 - y0), 0.995), (y1 - 0.010 * k, 0.955), (y1, 0.90), (y1 + 0.003 * k, 0.45)]   # a cap that sits on this very head
        v = [np.column_stack([c[0] + d[:, 0] * r * w, np.full(n, y), c[1] + d[:, 1] * r * w]) for y, w in rows]; v = np.concatenate(v + [np.array([[c[0], y1 + 0.004 * k, c[1]]])]); f = []
        for j in range(len(rows) - 1): f += [[j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i] for i in range(n)]
        f += [[(len(rows) - 1) * n + i, (len(rows) - 1) * n + (i + 1) % n, len(v) - 1] for i in range(n)]
        self._add("kufi", v, f, colour, "cloth", bone="head", pattern=pattern)

    def head_tie(self, colour, pattern=None):
        """A head-tie: a turban of cloth wound round the head above the brow, wider than the head and closed on top."""
        k = self.k; c = self.head_c; y0 = self.eye_y + 0.046 * k; hw, hd = self.head_hw, self.head_hd
        v, f = lathe([(y0, 0, c[2] - 0.004, hw + 0.006, hd + 0.008), (y0 + 0.035 * k, 0, c[2] - 0.008, hw + 0.022, hd + 0.024), (self.top - 0.005 * k, 0, c[2] - 0.016, hw + 0.030, hd + 0.030),
                      (self.top + 0.035 * k, 0, c[2] - 0.024, hw + 0.012, hd + 0.014), (self.top + 0.058 * k, 0, c[2] - 0.028, hw * 0.62, hd * 0.62)], sides=24)
        self._add("head_tie", v, f, colour, "cloth", bone="head", pattern=pattern); return self.top + 0.058 * k

    def basin(self, y, colour=(0.93, 0.93, 0.90), rim=(0.16, 0.30, 0.62), goods=(0.80, 0.22, 0.10)):
        """An enamel basin carried on the head, heaped with produce."""
        k = self.k; c = self.head_c; z = c[2] - 0.02
        v, f = lathe([(y, 0, z, 0.10 * k, 0.10 * k), (y + 0.025 * k, 0, z, 0.165 * k, 0.165 * k), (y + 0.105 * k, 0, z, 0.235 * k, 0.235 * k), (y + 0.112 * k, 0, z, 0.245 * k, 0.245 * k),
                      (y + 0.118 * k, 0, z, 0.215 * k, 0.215 * k), (y + 0.150 * k, 0, z, 0.15 * k, 0.15 * k), (y + 0.170 * k, 0, z, 0.06 * k, 0.06 * k)], sides=24, cap_bottom=True)
        y_rim = y + 0.105 * k; rim = np.array(rim); goods = np.array(goods)
        def pat(p, c0):
            out = c0.copy(); out[(p[:, 1] > y_rim - 0.004) & (p[:, 1] < y_rim + 0.012 * k)] = rim; top = p[:, 1] >= y_rim + 0.012 * k
            cell = np.floor(p[:, 0] / 0.045) * 7.0 + np.floor(p[:, 2] / 0.045) * 13.0; shade = 0.78 + 0.3 * (np.sin(cell * 12.9898) * 0.5 + 0.5)
            out[top] = (goods[None, :] * shade[:, None])[top]; return out
        self._add("basin", v, f, colour, "cloth", bone="head", pattern=pat)

    def bag(self, colour):
        """A school bag on the back."""
        h = self.h; k = self.k; v = h.verts; sh = self.shoulder_y; torso = _region(["spine", "clavicle"]) & h.mask("body"); slab = v[torso & (np.abs(v[:, 1] - (sh - 0.16 * k)) < 0.05 * k)]
        zb = float(slab[:, 2].min()) - 0.045 * k; y0, y1 = sh - 0.36 * k, sh - 0.02 * k
        bv, bf = lathe([(y0, 0, zb, 0.105 * k, 0.045 * k), (y0 + 0.05 * k, 0, zb, 0.135 * k, 0.066 * k), (y1 - 0.06 * k, 0, zb, 0.135 * k, 0.066 * k), (y1, 0, zb, 0.10 * k, 0.045 * k)], sides=14, cap_bottom=True)
        self._add("bag", bv, bf, colour, "cloth", bone="spine_03")


# ---------------------------------------------------------------------------------------------- cloth patterns
# A pattern gives the colour of points of a part (rest positions in metres, base colour rows) so the texture bake can evaluate it at every texel: prints and thread work are sharper than the mesh.
def ankara(c2, c3, cell=0.085, radius=0.17, fold=None):
    """A wax print: staggered rows of rings (c2) with a dot (c3) in each, over the base colour."""
    c2 = np.array(c2); c3 = np.array(c3)
    def f(p, c):
        v = p[:, 1] / cell; row = np.floor(v); u = np.arctan2(p[:, 0], p[:, 2]) * radius / cell + 0.5 * (row % 2); du = u - np.floor(u) - 0.5; dv = v - row - 0.5; r = np.hypot(du, dv)
        out = c.copy(); out[(r < 0.42) & (r > 0.28)] = c2; out[r < 0.16] = c3; out[(np.abs(du) > 0.46) & (np.abs(dv) < 0.12)] = c3
        return fold(p, out) if fold else out
    return f


def embroidery(colour, centre, half_w, depth):
    """Thread work on the chest of a gown, the Hausa way: a panel under the neckline, pointed at the bottom, with a solid border, a spine down the middle and chevrons either side
    (lines 6 to 8 mm wide, so they still read in a 256 px tile)."""
    colour = np.array(colour)
    def f(p, c):
        dx = (p[:, 0] - centre[0]) / half_w; dy = (centre[1] - p[:, 1]) / depth; q = np.abs(dx) + np.clip(dy, 0, 1) * 0.55
        inside = (p[:, 2] > centre[2]) & (dy > -0.15) & (dy < 1) & (q < 1.0)
        border = q > 0.86; spine = np.abs(dx) < 0.07; chev = (np.abs(((np.abs(dx) * half_w + (centre[1] - p[:, 1])) / 0.034) % 1.0 - 0.5) < 0.13) & (np.abs(dx) > 0.16) & (q < 0.74)
        out = c.copy(); out[inside & (border | spine | chev)] = colour; return out
    return f


def placket(colour, shoulder_y, long=0.60):
    """The strip down the front of a shirt with its buttons."""
    colour = np.array(colour)
    def f(p, c):
        front = p[:, 2] > 0.02; on = front & (p[:, 1] > shoulder_y - long); out = c.copy(); x = np.abs(p[:, 0]); out[on & (np.abs(x - 0.017) < 0.0028)] = colour
        row = ((shoulder_y - p[:, 1]) / 0.085) % 1.0 - 0.5; out[on & (np.hypot(x, row * 0.085) < 0.0065)] = colour * 0.75; return out
    return f


def lattice(colour, y0, y1, period=0.028):
    """A woven band round a cap between two heights: a diamond lattice."""
    colour = np.array(colour)
    def f(p, c):
        ang = np.arctan2(p[:, 0], p[:, 2]) * 0.09 / period; t = (p[:, 1] - y0) / period
        m = (p[:, 1] > y0) & (p[:, 1] < y1) & ((np.abs(((ang + t) % 1.0) - 0.5) < 0.16) | (np.abs(((ang - t) % 1.0) - 0.5) < 0.16))
        out = c.copy(); out[m] = colour; return out
    return f


HANDS = ["hand", "thumb", "index", "middle", "ring", "pinky"]
