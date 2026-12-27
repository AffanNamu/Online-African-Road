"""The skeleton of the human base (MakeHuman's game rig: 53 bones, weights for every vertex of the base mesh and its helpers) and linear blend skinning, in numpy.
A pose names the direction a bone should point in the world; a bone that is not named follows its parent. How the people of the street
stand and walk is in gait.py, how a driver sits in vehicle_kit/driver.py."""
from __future__ import annotations
import json
from functools import lru_cache
import numpy as np
from .human import Human, base, data_dir


@lru_cache(maxsize=1)
def rig_data():
    r = json.loads((data_dir() / "rigs" / "standard" / "rig.game_engine.json").read_text())
    w = json.loads((data_dir() / "rigs" / "standard" / "weights.game_engine.json").read_text())["weights"]
    names = []; todo = dict(r)
    while todo:                                                               # parents before children
        for n in sorted(todo):
            if todo[n]["parent"] == "" or todo[n]["parent"] in names: names.append(n); del todo[n]; break
    n_verts = len(base()[0]); W = np.zeros((n_verts, len(names)), dtype=np.float32)
    for b, pairs in w.items():
        j = names.index(b)
        for v, x in pairs: W[v, j] = x
    s = W.sum(1, keepdims=True); s[s < 1e-9] = 1.0
    return r, names, W / s


def _rot_between(a, b):
    """The smallest rotation taking unit vector a to unit vector b."""
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b); v = np.cross(a, b); c = float(a @ b); s = np.linalg.norm(v)
    if s < 1e-9: return np.eye(3)
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]]) / s
    return np.eye(3) + s * k + (1 - c) * (k @ k)


def _joint(h: Human, spec):
    if spec.get("cube_name"): return h.joint(spec["cube_name"][len("joint-"):])
    if spec.get("vertex_indices"): return h.verts[spec["vertex_indices"]].mean(0)
    return np.array(spec.get("default_position", [0, 0, 0]), dtype=np.float64)


class Rig:
    def __init__(self, h: Human):
        self.h = h; r, self.names, self.W = rig_data(); self.index = {n: i for i, n in enumerate(self.names)}
        self.parent = [self.index.get(r[n]["parent"], -1) for n in self.names]
        self.head = np.array([_joint(h, r[n]["head"]) for n in self.names]); self.tail = np.array([_joint(h, r[n]["tail"]) for n in self.names])

    def rest_dir(self, bone):
        i = self.index[bone]; d = self.tail[i] - self.head[i]; return d / np.linalg.norm(d)

    def transforms(self, dirs: dict, root_offset=(0.0, 0.0, 0.0)):
        """World transform (rotation, translation) of every bone for a pose given as bone -> world direction."""
        R = [None] * len(self.names); T = [None] * len(self.names); off = np.array(root_offset, dtype=np.float64)
        for i, n in enumerate(self.names):
            p = self.parent[i]; Rp = R[p] if p >= 0 else np.eye(3); Tp = T[p] if p >= 0 else off
            if n in dirs:
                Wb = _rot_between(self.rest_dir(n), np.array(dirs[n], dtype=np.float64)); Rb = Rp.T @ Wb         # local rotation so that the bone points where asked
            else: Rb = np.eye(3)
            R[i] = Rp @ Rb; T[i] = Rp @ (self.head[i] - Rb @ self.head[i]) + Tp
        return np.array(R), np.array(T)

    def skin(self, verts, ids=None, bone=None, pose=None):
        """Posed positions of `verts` (rest positions, metres). `ids`: the base-mesh vertex each one was made from (its weights are used); or `bone`: one bone carries them all."""
        R, T = pose
        if bone is not None: i = self.index[bone]; return verts @ R[i].T + T[i]
        W = self.W[ids]; out = np.zeros_like(verts)
        for j in np.nonzero(W.sum(0) > 1e-6)[0]:
            out += W[:, j:j + 1] * (verts @ R[j].T + T[j])
        return out
