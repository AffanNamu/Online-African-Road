"""The driver at the wheel: a person of people_kit (CC0 MakeHuman base, dress by our code) seated, both hands closed round the rim, arms solved from the shoulders to the wrists.
Everything is computed in the axes (x left, y up, z forward) of a person facing forward; `bones` are the joints the game bends when the wheel turns (VehicleAnimator does the same arm solve)."""
from __future__ import annotations
import math
import numpy as np
from people_kit import figure as F
from people_kit.human import Human
from people_kit.rig import Rig, _rot_between
from . import core as K

FINGERS = ["index", "middle", "ring", "pinky"]
THUMB = [0.034, 0.064, 0.30]                  # where the thumb's last joint and its tip lie along the rim from the middle of the grip (metres), and how far to the outside the joint sits
BONES = ["body", "upper_l", "fore_l", "hand_l", "upper_r", "fore_r", "hand_r"]


def rot(axis, deg):
    a = np.asarray(axis, float); a = a / np.linalg.norm(a); t = math.radians(deg); K_ = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]])
    return np.eye(3) + math.sin(t) * K_ + (1 - math.cos(t)) * K_ @ K_


def unit(v): v = np.asarray(v, float); return v / np.linalg.norm(v)


# ------------------------------------------------------------------------------------------------ outfits
def cuffs(f, colour, at=1.90, wide=0.012, long=0.045):
    """A cuff round each wrist: a short turned band in the direction of the forearm, over the end of the sleeve."""
    h = f.h
    for kk in ("l", "r"):
        el, wr = h.joint(f"{kk}-elbow"), h.joint(f"{kk}-hand"); ax = unit(wr - el); c = el + (wr - el) * (at - 1.0); a = unit(np.cross(ax, [0.0, 0.0, 1.0])); b = np.cross(ax, a)
        m = f._arm_param(h.verts); on = (np.abs(m - at) < 0.10) & h.mask("body") & (np.sign(h.verts[:, 0]) == (1 if kk == "l" else -1)); q = h.verts[on] - c; q = q[np.linalg.norm(q, axis=1) < 0.09]; q = q - np.outer(q @ ax, ax); ra, rb = np.abs(q @ a).max() + wide, np.abs(q @ b).max() + wide
        v, fc = [], []; n = 20; prof = [(-long, 0.92), (-long * 0.5, 1.0), (0.0, 1.0), (0.012, 0.99), (0.016, 0.93), (0.006, 0.86)]
        for t, k in prof: v += [c + ax * t + a * ra * k * math.cos(2 * math.pi * i / n) + b * rb * k * math.sin(2 * math.pi * i / n) for i in range(n)]
        for r in range(len(prof) - 1): fc += [[r * n + i, r * n + (i + 1) % n, (r + 1) * n + (i + 1) % n, (r + 1) * n + i] for i in range(n)]
        v = np.array(v); nn = F._normals(v, fc)
        if (nn[n:2 * n] * (v[n:2 * n] - c)).sum() < 0: fc = [x[::-1] for x in fc]
        f._add(f"cuff_{kk}", v, fc, colour, "cloth", bone=f"lowerarm_{kk}")


def glasses(f):
    """Dark glasses: two curved lenses, a bridge and the arms to the ears."""
    k = f.k; v, fc = [], []; zf = max(f.eye_l[2], f.eye_r[2]) + 0.019 * k; hw = f.head_hw
    def z_at(x): return zf - 1.9 * x * x / k
    for s, e in ((1, f.eye_l), (-1, f.eye_r)):
        base = len(v); n = 20; rings = (0.0, 0.55, 1.0)
        for r in rings:
            for i in range(n):
                a = 2 * math.pi * i / n; ca, sa = math.cos(a), math.sin(a); x = e[0] + s * 0.002 + 0.029 * k * r * math.copysign(abs(ca) ** 0.8, ca); y = e[1] - 0.002 + 0.021 * k * r * math.copysign(abs(sa) ** 0.8, sa); v.append([x, y, z_at(x)])
        for r in range(2): fc += [[base + r * n + i, base + r * n + (i + 1) % n, base + (r + 1) * n + (i + 1) % n, base + (r + 1) * n + i][::-1] for i in range(n)]
    v = np.array(v); nn = F._normals(v, fc)
    if nn[:, 2].sum() < 0: fc = [x[::-1] for x in fc]
    f._add("lenses", v, fc, (0.03, 0.03, 0.035), "eye", bone="head")
    bv, bf = [], []
    def bar(p, q, t):
        o = len(bv); p, q = np.array(p), np.array(q); d = unit(q - p); a = unit(np.cross(d, [0.0, 1.0, 0.0])) if abs(d[1]) < 0.9 else np.array([1.0, 0, 0]); b = np.cross(d, a)
        for e in (p, q): bv.extend([e + a * t * x + b * t * 1.3 * y for x, y in ((1, 1), (-1, 1), (-1, -1), (1, -1))])
        bf.extend([[o + i, o + (i + 1) % 4, o + 4 + (i + 1) % 4, o + 4 + i] for i in range(4)])
    y = f.eye_y + 0.008 * k; bar([-0.010, y, z_at(0) + 0.001], [0.010, y, z_at(0) + 0.001], 0.0016)
    for s in (1, -1): x0 = s * (abs(f.eye_l[0]) + 0.029 * k); bar([x0, y, z_at(x0)], [s * (hw + 0.004), y, zf - 0.03 * k], 0.0016); bar([s * (hw + 0.004), y, zf - 0.03 * k], [s * (hw + 0.002), y - 0.004, f.head_c[2] - 0.012], 0.0016)
    f._add("frame", np.array(bv), bf, (0.03, 0.03, 0.03), "eye", bone="head")


def racer(seed, skin, c=((0.09, 0.09, 0.10), (0.11, 0.13, 0.19), (0.75, 0.75, 0.74), (0.62, 0.05, 0.04))):
    f = F.Figure(Human(gender=1.0, age=0.48, weight=0.48, muscle=0.62, height=0.50, seed=seed, face_strength=0.35), skin)
    f.add_body(f.head | F._region(F.HANDS) | (f._arm_param(f.h.verts) > 1.62), f.skin_colours()); f.add_eyes()
    f.garment("top", ["spine", "clavicle", "upperarm", "lowerarm", "pelvis", "neck"], c[0], 0.016, hem=f.hip_y - 0.06 * f.k, neck=0.066 * f.k, sleeve=1.88, smoothing=2)
    f.garment("trousers", ["pelvis", "thigh", "calf", "spine_01"], c[1], 0.018, top=f.waist_y, leg_to=f.ankle_y + 0.012, smoothing=2, straight_leg=0.07)
    cuffs(f, c[3]); glasses(f); f.shoes(c[2]); return f


def kaftan(seed, skin, c=((0.88, 0.87, 0.83), (0.45, 0.10, 0.12), (0.16, 0.10, 0.07))):
    f = F.Figure(Human(gender=1.0, age=0.56, weight=0.58, height=0.46, seed=seed, face_strength=0.4), skin)
    f.add_body(f.head | F._region(F.HANDS) | (f._arm_param(f.h.verts) > 1.62), f.skin_colours(beard=(0.05, 0.045, 0.04))); f.add_eyes()
    n = f.h.joint("neck")
    f.garment("top", ["spine", "clavicle", "upperarm", "lowerarm", "pelvis", "neck"], c[0], 0.022, hem=f.hip_y - 0.10 * f.k, neck=0.068 * f.k, sleeve=1.84, smoothing=3, sleeve_flare=0.12)
    f.garment("trousers", ["pelvis", "thigh", "calf", "spine_01"], c[0], 0.028, top=f.waist_y, leg_to=f.ankle_y + 0.012, smoothing=3, straight_leg=0.085)
    cuffs(f, c[0], wide=0.026, long=0.11); f.kufi(c[1], pattern=F.lattice((0.92, 0.88, 0.74), f.eye_y + 0.07 * f.k, f.eye_y + 0.105 * f.k)); f.shoes(c[2]); return f


def shirt(seed, skin, c=((0.24, 0.42, 0.62), (0.14, 0.15, 0.20), (0.08, 0.06, 0.05))):
    f = F.Figure(Human(gender=1.0, age=0.5, weight=0.55, muscle=0.6, height=0.48, seed=seed, face_strength=0.4), skin)
    f.add_body(f.head | F._region(F.HANDS + ["lowerarm"]) | (f._arm_param(f.h.verts) > 0.55), f.skin_colours()); f.add_eyes()
    f.garment("top", ["spine", "clavicle", "upperarm", "pelvis", "neck"], c[0], 0.022, hem=f.hip_y - 0.04 * f.k, neck=0.072 * f.k, sleeve=0.72, smoothing=3)
    f.garment("trousers", ["pelvis", "thigh", "calf", "spine_01"], c[1], 0.022, top=f.waist_y, leg_to=f.ankle_y + 0.012, smoothing=3, straight_leg=0.08)
    f.shoes(c[2]); return f


OUTFITS = {"racer": racer, "kaftan": kaftan, "shirt": shirt}


# ------------------------------------------------------------------------------------------------ the pose
class Pose:
    """Forward kinematics with a full rotation per bone. `g[bone]` is a world rotation (from rest); a bone that is not set follows its parent."""
    def __init__(self, rig): self.r = rig; self.g = {}; self.local = {}; self.off = np.zeros(3)

    def solve(self):
        r = self.r; R, T = [None] * len(r.names), [None] * len(r.names)
        for i, n in enumerate(r.names):
            p = r.parent[i]; Rp, Tp = (R[p], T[p]) if p >= 0 else (np.eye(3), self.off)
            G = self.g.get(n, Rp)
            if n in self.local: G = G @ self.local[n]
            R[i] = G; T[i] = Rp @ r.head[i] + Tp - G @ r.head[i]
        return np.array(R), np.array(T)

    def head(self, bone, tr=None):
        tr = tr or self.solve(); i = self.r.index[bone]; return tr[0][i] @ self.r.head[i] + tr[1][i]


def hand_frame(rig, k):
    """Rest frame of a hand: d along the fingers, u from the little finger to the index, n out of the palm; and the middle of the knuckles."""
    h = {n: rig.head[rig.index[n]] for n in rig.names}; w = h[f"hand_{k}"]; kn = np.mean([h[f"{f}_01_{k}"] for f in FINGERS], 0)
    d = unit(kn - w); u = h[f"index_01_{k}"] - h[f"pinky_01_{k}"]; u = unit(u - d * (u @ d)); n = np.cross(d, u)
    tip = rig.tail[rig.index[f"middle_03_{k}"]] - h[f"middle_01_{k}"]
    if n @ (tip - d * (tip @ d)) < 0: n = -n                                                       # the fingers of the rest pose already lean a little towards the palm
    return d, u, n, kn


PALM = [0.020, 0.0135]                        # the rim's middle lies this far behind the knuckle joints, its surface this far out of the palm (metres)


def close_finger(P, rig, f_, k, ax, u, c, reach):
    """Closes a finger round the rim the way a hand does: each bone turns until it lies against the rim (its axis `reach` from the rim's middle), then the next one goes on round it."""
    names = [f"{f_}_0{j}_{k}" for j in (1, 2, 3)]; q = [rig.head[rig.index[n]] for n in names] + [rig.tail[rig.index[names[2]]]]; flat = lambda v: v - u * (v @ u); at, turned = q[0], 0.0
    for j, (n, most) in enumerate(zip(names, (100, 110, 85))):
        bone = q[j + 1] - q[j]; best = most
        for a in range(0, most + 1, 1):
            b = rot(ax, turned + a) @ bone; w = flat(c - at); e = flat(b); t = max(0.0, min(1.0, (w @ e) / max(e @ e, 1e-9)))
            if np.linalg.norm(w - e * t) <= reach and a > 0: best = a; break
        P.local[n] = rot(ax, best); turned += best; at = at + rot(ax, turned) @ bone


def seated(fig, hip, recline, wheel, thigh_up=12.0, calf_down=52.0, hands_deg=14.0, grip_beta=32.0, lean=0.0, knee_out=0.10, wave=False, reach=None):
    """Seats the figure: `hip` = the middle of the hip joints; `wheel` = dict(c=centre, a=axis towards the driver, up=in-plane up, point(phi) -> (rim point, tube radius))."""
    rig = Rig(fig.h); P = Pose(rig); left = np.array([1.0, 0, 0])
    P.g["pelvis"] = rot(left, -(recline + 8)); P.g["spine_01"] = rot(left, -recline); P.g["spine_02"] = rot(left, -recline + 2 + lean); P.g["spine_03"] = rot(left, -recline + 5 + lean)
    P.g["neck_01"] = rot(left, -recline * 0.45); P.g["head"] = rot(left, -recline * 0.12 + 2)
    mid = (rig.head[rig.index["thigh_l"]] + rig.head[rig.index["thigh_r"]]) / 2
    P.off = np.zeros(3); tr = P.solve(); now = (P.head("thigh_l", tr) + P.head("thigh_r", tr)) / 2; P.off = np.asarray(hip, float) - now
    Gp = P.g["pelvis"]
    for s, k in ((1, "l"), (-1, "r")):
        t = unit([s * knee_out, math.sin(math.radians(thigh_up)), math.cos(math.radians(thigh_up))]); c = unit([s * 0.02, -math.sin(math.radians(calf_down)), math.cos(math.radians(calf_down))])
        P.g[f"thigh_{k}"] = _rot_between(Gp @ rig.rest_dir(f"thigh_{k}"), t) @ Gp
        g = P.g[f"thigh_{k}"]; P.g[f"calf_{k}"] = _rot_between(g @ rig.rest_dir(f"calf_{k}"), c) @ g
        P.g[f"foot_{k}"] = rot(left, -28)
    A, U = unit(wheel["a"]), unit(wheel["up"]); grips = {}
    for s, k in ((1, "l"), (-1, "r")):
        P.g[f"clavicle_{k}"] = rot([0, 1, 0], -s * 10) @ P.g["spine_03"]                             # the shoulders come a little forward
        phi = math.radians(hands_deg); L = np.cross(U, A) if np.cross(U, A)[0] > 0 else -np.cross(U, A)
        O = math.cos(phi) * s * L + math.sin(phi) * U; Tn = -math.sin(phi) * s * L + math.cos(phi) * U
        b = math.radians(grip_beta)
        if "grips" in wheel:                                                                        # handlebars: each hand has its own bar, thumbs inwards
            pt, tube, d, n = wheel["grips"][k]; d, n = unit(d), unit(n); A, O, Tn = -d * math.cos(b) + n * math.sin(b), -d * math.sin(b) - n * math.cos(b), np.array([-float(s), 0.0, 0.0])
        else: pt, tube = wheel["point"](O)
        d = -A * math.cos(b) - O * math.sin(b); n = -O * math.cos(b) + A * math.sin(b)
        d0, u0, n0, kn = hand_frame(rig, k); G = np.column_stack([d, Tn, n]) @ np.column_stack([d0, u0, n0]).T
        assert np.linalg.det(G) > 0.9, "a mirrored hand"
        ax = np.cross(d0, n0); seat = kn + n0 * (PALM[1] + tube) - d0 * PALM[0]                     # where the rim lies in the closed hand, at rest: across the palm, just behind the knuckles
        for f_, thick in zip(FINGERS, (0.0088, 0.0090, 0.0086, 0.0078)): close_finger(P, rig, f_, k, ax, u0, seat, tube + thick)
        wrist = pt + G @ (rig.head[rig.index[f"hand_{k}"]] - seat); grips[k] = (G, wrist)
        if reach is not None and k == "r":                                                          # the hand that takes the selector: palm down on it, fingers over its far side
            d2 = unit([0.10, -0.42, 0.90]); n2 = np.array([0.0, -1.0, 0.0]); n2 = unit(n2 - d2 * (n2 @ d2)); u2 = np.cross(n2, d2); G2 = np.column_stack([d2, u2, n2]) @ np.column_stack([d0, u0, n0]).T
            if np.linalg.det(G2) < 0: G2 = np.column_stack([d2, -u2, n2]) @ np.column_stack([d0, u0, n0]).T
            taken = (np.asarray(reach, float) + G2 @ (rig.head[rig.index["hand_r"]] - seat), G2 @ G.T)
        # the thumb lies along the front of the rim, a little up it: three bones laid on two points of the rim's surface
        w0 = rig.head[rig.index[f"hand_{k}"]]; j = [rig.head[rig.index[f"thumb_0{i}_{k}"]] for i in (1, 2, 3)] + [rig.tail[rig.index[f"thumb_03_{k}"]]]; ln = [np.linalg.norm(j[i + 1] - j[i]) for i in range(3)]
        J1 = wrist + G @ (j[0] - w0); F_ = unit(A * 0.86 + O * THUMB[2]); J3 = pt + Tn * THUMB[0] + F_ * (tube + 0.013); tip = pt + Tn * THUMB[1] + unit(A * 0.9 - O * 0.1) * (tube + 0.007)
        J2 = elbow(J1, J3, ln[0], ln[1], unit(A * 0.8 + O * 0.9)); J3 = J2 + unit(J3 - J2) * ln[1]
        for i, (p, q) in enumerate(((J1, J2), (J2, J3), (J3, tip))): P.g[f"thumb_0{i + 1}_{k}"] = _rot_between(G @ unit(j[i + 1] - j[i]), unit(q - p)) @ G
    # the arms: shoulder to wrist with the elbow down and out
    info = {}
    if reach is not None: info["reach"] = taken
    for s, k in ((1, "l"), (-1, "r")):
        tr = P.solve(); S = P.head(f"upperarm_{k}", tr); G, W = grips[k]; e0, w0, s0 = rig.head[rig.index[f"lowerarm_{k}"]], rig.head[rig.index[f"hand_{k}"]], rig.head[rig.index[f"upperarm_{k}"]]
        a, b = np.linalg.norm(e0 - s0), np.linalg.norm(w0 - e0); E = elbow(S, W, a, b, np.array([s * 0.55, -1.0, -0.25]))
        reach = np.linalg.norm(W - S); info[k] = dict(reach=float(reach), arm=float(a + b))
        Gc = P.g[f"clavicle_{k}"]; P.g[f"upperarm_{k}"] = _rot_between(Gc @ unit(e0 - s0), unit(E - S)) @ Gc
        g = P.g[f"upperarm_{k}"]; fore = _rot_between(g @ unit(w0 - e0), unit(W - E)) @ g
        P.g[f"lowerarm_{k}"] = _half_twist(fore, G, unit(W - E)); P.g[f"hand_{k}"] = G
        if wave and k == "l":                                                                       # the left hand off the wheel and out over the door, palm to the road ahead: "what is it now?"
            up, fw = unit([0.86, -0.42, 0.30]), unit([0.34, 0.92, 0.16]); P.g["upperarm_l"] = _rot_between(Gc @ unit(e0 - s0), up) @ Gc; g = P.g["upperarm_l"]; fore = _rot_between(g @ unit(w0 - e0), fw) @ g
            d0, u0, n0, _ = hand_frame(rig, k); d = unit([0.20, 0.95, -0.10]); n = np.array([-0.25, 0.10, 0.96]); n = unit(n - d * (n @ d)); G = np.column_stack([d, np.cross(n, d), n]) @ np.column_stack([d0, u0, n0]).T
            if np.linalg.det(G) < 0: G = np.column_stack([d, np.cross(d, n), n]) @ np.column_stack([d0, u0, n0]).T
            P.g["lowerarm_l"] = _half_twist(fore, G, fw); P.g["hand_l"] = G
            for q in [q for q in P.local if q.endswith("_l")]: del P.local[q]
            for q in [q for q in P.g if q.startswith("thumb") and q.endswith("_l")]: del P.g[q]
    return rig, P, info


def _half_twist(fore, hand, axis):
    """The forearm takes half of the hand's roll about its own axis, as a real forearm does."""
    ref = np.cross(axis, [0.0, 1.0, 0.0]); ref = unit(ref) if np.linalg.norm(ref) > 1e-3 else np.array([1.0, 0, 0])
    r0 = fore.T @ ref; v = hand @ r0; v = v - axis * (v @ axis)
    if np.linalg.norm(v) < 1e-3: return fore
    v = unit(v); ang = math.degrees(math.atan2(np.cross(ref, v) @ axis, ref @ v)); ang = max(-120.0, min(120.0, ang))
    return rot(axis, ang * 0.5) @ fore


def elbow(S, W, a, b, pole):
    d = W - S; l = min(np.linalg.norm(d), (a + b) * 0.999); x = unit(d); y = pole - x * (pole @ x); y = unit(y); c = (a * a + l * l - b * b) / (2 * a * l); c = max(-1.0, min(1.0, c))
    return S + x * a * c + y * a * math.sqrt(1 - c * c)


# ------------------------------------------------------------------------------------------------ the meshes
def weights(rig, part, fig):
    """Rig weights of a part's vertices. A sleeve's end was cut from the hand's surface, so it is given back to the forearm (it must not bend with the hand)."""
    if part["ids"] is None: return None
    W = rig.W[part["ids"]].copy()
    if part["name"] == "top":
        m = fig._arm_param(part["verts"])
        for k, side in (("l", 1), ("r", -1)): on = (m > 1.72) & (np.sign(part["verts"][:, 0]) == side); W[on] = 0; W[on, rig.index[f"lowerarm_{k}"]] = 1
    return W


def skin_part(rig, part, W, pose):
    if W is None: return rig.skin(part["verts"], bone=part["bone"], pose=pose)
    R, T = pose; v = part["verts"]; out = np.zeros_like(v)
    for j in np.nonzero(W.sum(0) > 1e-6)[0]: out += W[:, j:j + 1] * (v @ R[j].T + T[j])
    return out


def _bones_of(rig, part, W):
    n = len(part["verts"]); out = np.zeros((n, len(BONES)), np.float32)
    if W is None:
        k = part["bone"]; out[:, {"lowerarm_l": 2, "lowerarm_r": 5}.get(k, 0)] = 1.0; return out
    for j, nme in enumerate(rig.names):
        side = nme[-2:]; base = nme[:-2]
        if base == "upperarm": b = 1
        elif base == "lowerarm": b = 2
        elif base == "hand" or base.split("_")[0] in FINGERS + ["thumb"]: b = 3
        else: b = 0
        if b and side == "_r": b += 3
        out[:, b] += W[:, j]
    return out / np.maximum(out.sum(1, keepdims=True), 1e-6)


KIND = {"skin": (0.0, 0.40, 0.0, K.PLAIN), "cloth": (0.0, 0.10, 0.0, K.CLOTH), "eye": (0.0, 0.9, 0.0, K.PLAIN)}


def thin(d, ratio):
    """Fewer triangles for the clothes and the head (the hands, which the player looks at, keep all of theirs). Skin weights and colours are interpolated."""
    import bpy
    me = bpy.data.meshes.new("d"); me.from_pydata(d["pos"].tolist(), [], d["idx"].reshape(-1, 3).tolist()); o = bpy.data.objects.new("d", me); bpy.context.scene.collection.objects.link(o)
    W = np.zeros((len(d["pos"]), len(BONES)), np.float32); np.add.at(W, (np.repeat(np.arange(len(W)), 4), d["bone"].reshape(-1)), d["weight"].reshape(-1) / 255.0)
    hand = W[:, 3] + W[:, 6]; g = o.vertex_groups.new(name="_in"); g.add(np.nonzero(hand < 0.05)[0].tolist(), 1.0, "REPLACE")
    for b in range(len(BONES)):
        q = o.vertex_groups.new(name=str(b)); 
        for i in np.nonzero(W[:, b] > 0)[0].tolist(): q.add([i], float(W[i, b]), "REPLACE")
    for n in ("col", "par"): me.color_attributes.new(n, "FLOAT_COLOR", "POINT").data.foreach_set("color", (d[n] / 255.0).astype(np.float32).ravel())
    a = me.attributes.new("n", "FLOAT_VECTOR", "POINT"); a.data.foreach_set("vector", (d["nrm"] / 127.0).astype(np.float32).ravel())
    bpy.context.view_layer.objects.active = o; m = o.modifiers.new("d", "DECIMATE"); m.ratio = ratio; m.use_collapse_triangulate = True; m.vertex_group = "_in"; bpy.ops.object.modifier_apply(modifier="d"); me = o.data; nv = len(me.vertices)
    P = np.zeros(nv * 3, np.float32); me.vertices.foreach_get("co", P); out = dict(pos=P.reshape(-1, 3)); N = np.zeros(nv * 3, np.float32); me.attributes["n"].data.foreach_get("vector", N); N = N.reshape(-1, 3); N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-6); out["nrm"] = np.round(N * 127).astype(np.int8)
    for n in ("col", "par"): c = np.zeros(nv * 4, np.float32); me.color_attributes[n].data.foreach_get("color", c); out[n] = np.clip(np.round(c.reshape(-1, 4) * 255), 0, 255).astype(np.uint8)
    w = np.zeros((nv, len(BONES)), np.float32)
    for v in me.vertices:
        for e in v.groups:
            if e.group > 0: w[v.index, e.group - 1] = e.weight
    w[w.sum(1) < 1e-6, 0] = 1; w /= w.sum(1, keepdims=True); out["bone"], out["weight"] = top4(w); me.calc_loop_triangles(); t = np.zeros(len(me.loop_triangles) * 3, np.int32); me.loop_triangles.foreach_get("vertices", t); out["idx"] = t.astype(np.uint32); out["uv"] = np.zeros((nv, 2), np.float32)
    bpy.data.objects.remove(o, do_unlink=True); return out


def top4(W):
    o = np.argsort(-W, 1)[:, :4]; ww = np.take_along_axis(W, o, 1); ww = ww / ww.sum(1, keepdims=True); wb = np.round(ww * 255).astype(np.int32); wb[:, 0] += 255 - wb.sum(1); return o.astype(np.uint8), wb.astype(np.uint8)


def _finer_cloth(v, faces, *more):
    """Every face cut into quads through its middle, with the other values of the corners carried along; the new surface is relaxed a little, its open edges stay."""
    n = len(v); mid, F2 = {}, []; ids = []
    for f in faces:
        for a, b in zip(f, f[1:] + f[:1]):
            k = (a, b) if a < b else (b, a)
            if k not in mid: mid[k] = n + len(mid)
    ne = len(mid); E = np.array(list(mid), np.int64)
    for i, f in enumerate(faces):
        c = n + ne + i; m = [mid[(a, b) if a < b else (b, a)] for a, b in zip(f, f[1:] + f[:1])]; F2 += [[f[j], m[j], c, m[j - 1]] for j in range(len(f))]
    out = [np.vstack([x, (x[E[:, 0]] + x[E[:, 1]]) / 2, np.array([x[f].mean(0) for f in faces])]) for x in (v, *more)]
    Q = np.array(F2); e = np.vstack([Q[:, [0, 1]], Q[:, [1, 2]], Q[:, [2, 3]], Q[:, [3, 0]]]); u, k = np.unique(np.sort(e, 1), axis=0, return_counts=True); edge = np.zeros(len(out[0]), bool); edge[u[k == 1].ravel()] = True
    for _ in range(2):
        a = np.zeros_like(out[0]); c = np.zeros(len(a)); [np.add.at(a, u[:, i], out[0][u[:, 1 - i]]) for i in (0, 1)]; [np.add.at(c, u[:, i], 1) for i in (0, 1)]; w = out[0] + 0.5 * (a / np.maximum(c, 1)[:, None] - out[0]); w[edge] = out[0][edge]; out[0] = w
    return out[0], F2, out[1:]


def _creases(q, seed):
    """Folds between 0 and 1: soft ridges of a wandering field, as cloth throws them. `q` already carries how often they come in each direction."""
    q = np.asarray(q) * 2.3; r = np.random.default_rng(seed); w = lambda k, g: sum(np.sin(q @ (r.normal(size=3) * k) + r.uniform(0, 6.3)) for _ in range(g)) / math.sqrt(g)
    bend = np.column_stack([w(0.35, 3), w(0.35, 3), w(0.35, 3)]); q = q + 0.55 * bend; return np.clip(1.0 - np.abs(w(1.0, 4)) * 1.15, 0, 1) ** 1.7


def folded(fig, p, v, rw, seed):
    """Shirt and trousers with the folds of a seated driver: hanging ones down the chest and back, a bunch across the belly, rings where the elbows and knees bend. `v` seated, p["verts"] standing."""
    h = fig.h; faces = [list(map(int, f)) for f in p["faces"]]; rest, col = np.asarray(p["verts"], float), np.asarray(p["colours"], float); W = np.asarray(rw, float)
    for _ in range(2): v, faces, (rest, col, W) = _finer_cloth(v, faces, rest, col, W)
    n = F._normals(v, faces); bell = lambda x, w: np.exp(-(x / w) ** 2); lift = np.zeros(len(v)); hip = (h.joint("l-upper-leg") + h.joint("r-upper-leg")) / 2; sh = fig.shoulder_y
    if p["name"] == "top":
        t = fig._arm_param(rest); arm = np.clip((t - 0.10) / 0.25, 0, 1); y = (rest[:, 1] - hip[1]) / (sh - hip[1])
        hang = _creases(rest * [15, 3.2, 15], seed) * (0.25 + 0.75 * np.clip(1.15 - y, 0, 1)); bunch = _creases(rest * [4, 30, 4], seed + 1) * bell(y - 0.12, 0.26); pull = _creases(rest * [11, 11, 7], seed + 2) * bell(y - 0.78, 0.16) * np.clip(np.abs(rest[:, 0]) / 0.16 - 0.3, 0, 1)
        lift += (1 - arm) * (0.0075 * hang + 0.0085 * bunch + 0.006 * pull)
        for k in ("l", "r"):
            a, e, w = h.joint(f"{k}-shoulder"), h.joint(f"{k}-elbow"), h.joint(f"{k}-hand"); on = arm * (np.sign(rest[:, 0]) == np.sign(a[0])); ax = unit(w - a); along = (rest - a) @ ax; side = rest - a - np.outer(along, ax)
            ring = _creases(np.column_stack([along * 34, side[:, 1] * 9, side[:, 2] * 9]), seed + 5); ln = _creases(np.column_stack([along * 7, side[:, 1] * 24, side[:, 2] * 24]), seed + 6); el = (e - a) @ ax
            lift += on * (0.0072 * ring * (0.25 + 0.75 * bell(along - el, 0.10)) + 0.0045 * ln)
    else:
        for k in ("l", "r"):
            a, e, w = h.joint(f"{k}-upper-leg"), h.joint(f"{k}-knee"), h.joint(f"{k}-ankle"); on = (np.sign(rest[:, 0]) == np.sign(a[0])).astype(float); ax = unit(w - a); along = (rest - a) @ ax; side = rest - a - np.outer(along, ax); kn = (e - a) @ ax
            ring = _creases(np.column_stack([along * 26, side[:, 0] * 7, side[:, 2] * 7]), seed + 8); ln = _creases(np.column_stack([along * 5, side[:, 0] * 17, side[:, 2] * 17]), seed + 9); lift += on * (0.0062 * ring * (bell(along, 0.11) + bell(along - kn, 0.09)) + 0.0036 * ln)
    lift *= 1.55; v = v + n * lift[:, None]; low = lift - lift.mean(); return v, faces, np.clip(col * (1 + np.clip(low * 22, -0.17, 0.05))[:, None], 0, 1), W, F._normals(v, faces)


def build(outfit, seed, skin, hip, recline, wheel, top=None, folds=True, **kw):
    """Returns (body mesh, head mesh, bone joints, info): meshes as buffers in the game's axes, the head apart so that the driver's own eyes do not look through it."""
    fig = OUTFITS[outfit](seed, skin, **({"c": (tuple(top),) + OUTFITS[outfit].__defaults__[0][1:]} if top else {})); rig, P, info = seated(fig, hip, recline, wheel, **kw); tr = P.solve()
    buckets = {"body": [], "head": []}
    for p in fig.parts:
        rw = weights(rig, p, fig); v = skin_part(rig, p, rw, tr); w = _bones_of(rig, p, rw); faces = p["faces"]; col = np.asarray(p["colours"], np.float32); nrm = None
        if p["name"] in ("top", "trousers") and folds: v, faces, col, w, nrm = folded(fig, p, v, w, seed)
        f = [t for q in faces for t in ([(q[0], q[i], q[i + 1]) for i in range(1, len(q) - 1)])]
        f = np.array(f, np.int64); par = np.tile(np.array(KIND[p["kind"]], np.float32), (len(v), 1)); nrm = F._normals(v, faces) if nrm is None else nrm; col = np.asarray(col, np.float32)
        if p["kind"] == "skin": par[col.max(1) < 0.17, 1] = 0.08                                      # close-cropped hair does not shine
        if p["name"] == "body":                                                                     # split the head from the hands
            up = p["verts"][:, 1] > fig.shoulder_y - 0.06 * fig.k; hd = up & (np.abs(p["verts"][:, 0]) < 0.14 * fig.k); fh = hd[f].all(1)
            buckets["head"].append((v, f[fh], nrm, col, par, w)); buckets["body"].append((v, f[~fh], nrm, col, par, w))
        else: buckets["head" if p["bone"] == "head" or p["kind"] == "eye" else "body"].append((v, f, nrm, col, par, w))
    out = {}
    for name, parts in buckets.items():
        V, N, C, Q, W, I = [], [], [], [], [], []; base = 0
        for v, f, n, c, q, w in parts:
            use = np.unique(f); m = np.full(len(v), -1); m[use] = np.arange(len(use)); V.append(v[use]); N.append(n[use]); C.append(c[use]); Q.append(q[use]); W.append(w[use]); I.append(m[f] + base); base += len(use)
        V, N, C, Q, W, I = map(np.concatenate, (V, N, C, Q, W, I)); g = lambda x: x * np.array([-1.0, 1.0, 1.0])                 # left-positive to the game's right-positive x
        bo, wb = top4(W)
        out[name] = dict(pos=g(V).astype(np.float32), nrm=np.clip(np.round(g(N) * 127), -127, 127).astype(np.int8), col=np.column_stack([np.clip(np.round(C * 255), 0, 255), np.full(len(V), 255)]).astype(np.uint8),
                         par=np.clip(np.round(Q * 255), 0, 255).astype(np.uint8), uv=np.zeros((len(V), 2), np.float32), idx=I.astype(np.uint32).reshape(-1), bone=bo, weight=wb)
        out[name] = thin(out[name], (0.19 if folds else 0.55) if name == "body" else 0.6)
    J = {"upper": "upperarm", "fore": "lowerarm", "hand": "hand"}
    joints = [(b, tuple(P.head(J[b[:-2]] + b[-2:], tr) * np.array([-1, 1, 1])) if b != "body" else (0.0, 0.0, 0.0)) for b in BONES]
    he = P.head("head", tr); i = rig.index["head"]; eye = (fig.eye_l + fig.eye_r) / 2; eye = tr[0][i] @ eye + tr[1][i]
    return out["body"], out["head"], joints, dict(info, eye=(float(-eye[0]), float(eye[1]), float(eye[2])))
