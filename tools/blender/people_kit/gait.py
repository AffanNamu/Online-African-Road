"""How a person of the street stands and walks: a full rotation for every bone (not only a direction), so hands hang with the palm to the thigh and the fingers a little curled, feet roll from heel to toe,
hips and shoulders turn against each other. The joint angles of the walk are those of a real gait; the body's height follows from the foot that is on the ground."""
from __future__ import annotations
import math
import numpy as np
from .rig import Rig, _rot_between

FINGERS = ["index", "middle", "ring", "pinky"]
X, Y = np.array([1.0, 0, 0]), np.array([0, 1.0, 0])


def unit(v): v = np.asarray(v, float); return v / np.linalg.norm(v)


def rot(axis, deg):
    a = unit(axis); t = math.radians(deg); k = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]]); return np.eye(3) + math.sin(t) * k + (1 - math.cos(t)) * k @ k


class Pose:
    """Forward kinematics with a full rotation per bone: `g[bone]` in the world (from rest), `local[bone]` on top of what it has; a bone that is not set follows its parent."""
    def __init__(self, rig): self.r = rig; self.g = {}; self.local = {}; self.off = np.zeros(3)

    def solve(self):
        r = self.r; R, T = [None] * len(r.names), [None] * len(r.names)
        for i, n in enumerate(r.names):
            p = r.parent[i]; Rp, Tp = (R[p], T[p]) if p >= 0 else (np.eye(3), self.off); G = self.g.get(n, Rp)
            if n in self.local: G = G @ self.local[n]
            R[i] = G; T[i] = Rp @ r.head[i] + Tp - G @ r.head[i]
        return np.array(R), np.array(T)


def hand_frame(rig, k):
    """Rest frame of a hand: d along the fingers, u from the little finger to the index, n out of the palm."""
    h = {n: rig.head[rig.index[n]] for n in rig.names}; w = h[f"hand_{k}"]; kn = np.mean([h[f"{f}_01_{k}"] for f in FINGERS], 0); d = unit(kn - w); u = h[f"index_01_{k}"] - h[f"pinky_01_{k}"]; u = unit(u - d * (u @ d)); n = np.cross(d, u)
    tip = rig.tail[rig.index[f"middle_03_{k}"]] - h[f"middle_01_{k}"]; return (d, u, -n) if n @ (tip - d * (tip @ d)) < 0 else (d, u, n)


def _curve(ph, pts):
    """A smooth closed curve through (phase, value) points."""
    x = np.array([p[0] for p in pts]); y = np.array([p[1] for p in pts], float); ph = ph % 1.0; n = len(x); xx = np.concatenate([x - 1, x, x + 1]); yy = np.concatenate([y, y, y]); i = int(np.searchsorted(xx, ph, "right")) - 1
    h = xx[i + 1] - xx[i]; t = (ph - xx[i]) / h; m0 = (yy[i + 1] - yy[i - 1]) / (xx[i + 1] - xx[i - 1]) * h; m1 = (yy[i + 2] - yy[i]) / (xx[i + 2] - xx[i]) * h
    return (2 * t**3 - 3 * t**2 + 1) * yy[i] + (t**3 - 2 * t**2 + t) * m0 + (-2 * t**3 + 3 * t**2) * yy[i + 1] + (t**3 - t**2) * m1


HIP = [(0.0, 31), (0.10, 27), (0.30, 5), (0.50, -18), (0.60, -12), (0.75, 17), (0.87, 33)]
KNEE = [(0.0, 5), (0.13, 15), (0.30, 7), (0.42, 8), (0.50, 28), (0.60, 46), (0.72, 60), (0.87, 24), (0.95, 5)]
FOOT = [(0.0, 16), (0.09, 0), (0.30, 0), (0.43, -4), (0.58, -42), (0.70, -34), (0.86, 6), (0.95, 16)]      # the sole against the ground: toes up is positive


def _arm(P, rig, s, k, upper, fore, out=0.13, inn=0.05):
    """An arm that hangs: `upper` and `fore` are the angles forward, the palm looks at the thigh and a little back, the fingers rest half open."""
    a = math.radians(upper); b = math.radians(fore); u = unit([s * out, -math.cos(a), math.sin(a)]); f = unit([s * inn, -math.cos(b), math.sin(b)]); G = P.g.get("spine_03", np.eye(3))
    P.g[f"upperarm_{k}"] = _rot_between(rig.rest_dir(f"upperarm_{k}"), u); P.g[f"lowerarm_{k}"] = _rot_between(rig.rest_dir(f"lowerarm_{k}"), f)
    d0, u0, n0 = hand_frame(rig, k); d = unit(f + np.array([0, 0, 0.10])); n = np.array([-s * 1.0, 0, -0.45]); n = unit(n - d * (n @ d)); H = np.column_stack([d, np.cross(n, d), n]) @ np.column_stack([d0, np.cross(n0, d0), n0]).T
    P.g[f"hand_{k}"] = H
    ref = np.cross(f, [0.0, 0.0, 1.0]); ref = unit(ref); g = P.g[f"lowerarm_{k}"]; v = H @ (g.T @ ref); v = v - f * (v @ f)                       # the forearm takes half of the hand's roll, the upper arm a little
    if np.linalg.norm(v) > 1e-3: ang = max(-130.0, min(130.0, math.degrees(math.atan2(np.cross(ref, unit(v)) @ f, ref @ unit(v))))); P.g[f"lowerarm_{k}"] = rot(f, ang * 0.55) @ g; P.g[f"upperarm_{k}"] = rot(u, ang * 0.18) @ P.g[f"upperarm_{k}"]
    ax = np.cross(d0, n0)
    for i, q in enumerate(FINGERS):
        for j, c in ((1, 16 + 4 * i), (2, 24 + 4 * i), (3, 14)): P.local[f"{q}_0{j}_{k}"] = rot(ax, c)
    P.local[f"thumb_02_{k}"] = rot(ax, 12)


def _legs(P, rig, s, k, hip, knee, foot, spread=0.03):
    a, b = math.radians(hip), math.radians(hip - knee); P.g[f"thigh_{k}"] = _rot_between(rig.rest_dir(f"thigh_{k}"), unit([s * spread, -math.cos(a), math.sin(a)])); P.g[f"calf_{k}"] = _rot_between(rig.rest_dir(f"calf_{k}"), unit([s * 0.012, -math.cos(b), math.sin(b)]))
    P.g[f"foot_{k}"] = rot(Y, s * 6) @ rot(X, -foot); P.g[f"ball_{k}"] = rot(Y, s * 6) @ rot(X, -max(foot, foot * 0.35))


def walking(rig: Rig, phase, stride=1.0, arms=1.0):
    P = Pose(rig); tw = math.cos(2 * math.pi * phase); P.g["pelvis"] = rot(Y, -4.0 * tw * stride) @ rot([0, 0, 1], 1.6 * math.sin(2 * math.pi * phase)); P.g["spine_01"] = rot(Y, -1.5 * tw) @ rot(X, 2); P.g["spine_02"] = rot(Y, 2.0 * tw) @ rot(X, 2); P.g["spine_03"] = rot(Y, 4.5 * tw * arms) @ rot(X, 1); P.g["neck_01"] = rot(X, 2); P.g["head"] = np.eye(3)
    for s, k, ph in ((1.0, "l", phase), (-1.0, "r", phase + 0.5)):
        _legs(P, rig, s, k, _curve(ph, HIP) * stride, _curve(ph, KNEE) * (0.35 + 0.65 * stride), _curve(ph, FOOT) * stride); sw = -math.cos(2 * math.pi * (ph - 0.02)); _arm(P, rig, s, k, sw * 17 * arms - 2, sw * 19 * arms + 17, 0.15, 0.06)
    return P


def standing(rig: Rig, sway=0.0, seed=0):
    """At ease: the weight on one leg, the other knee a little bent; the arms hang. `sway` -1..1 shifts it slightly, as people do."""
    side = 1 if seed % 2 == 0 else -1; P = Pose(rig); P.g["pelvis"] = rot([0, 0, 1], side * (2.6 + 0.5 * sway)); P.g["spine_01"] = rot([0, 0, 1], side * 0.6) @ rot(X, 1); P.g["spine_02"] = rot([0, 0, 1], -side * (1.2 + 0.4 * sway)); P.g["spine_03"] = rot(Y, 1.5 * sway) @ rot([0, 0, 1], -side * 1.4); P.g["neck_01"] = rot(X, 3); P.g["head"] = rot(Y, 7 * side + 5 * sway) @ rot(X, 2)
    for s, k in ((1.0, "l"), (-1.0, "r")): free = s != side; _legs(P, rig, s, k, 9 if free else -1, 15 if free else 1, 0, 0.07 if free else -0.01); _arm(P, rig, s, k, -3 + sway * 1.2, 15 + 4 * (s > 0) + sway * 1.5, 0.15, 0.03)
    return P


def grounded(P, soles, down=0.0):
    """Solves a pose with its lowest sole on the ground. `soles` = [(points at rest, bone)] of the shoes."""
    P.off = np.zeros(3); R, T = P.solve(); low = min(float((v @ R[P.r.index[b]].T + T[P.r.index[b]])[:, 1].min()) for v, b in soles); P.off = np.array([0.0, down - low, 0.0]); return P.solve()
