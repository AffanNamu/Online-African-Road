"""Exports the crowd figures for the game: one file of meshes and pre-posed frames (people.bytes) and one texture atlas (people_atlas.png).

For every design of street.DESIGNS:
  * three levels of detail (about 3,500, 1,150 and 380 triangles). The skinned pieces (head, hands, trousers, shoes, cap) are reduced by Blender's collapse decimation, each to its own share; the hanging
    clothes (cloth.py) are grids that are simply laid with fewer rings and sides, so their hems stay clean. All levels share one texture;
  * a texture: the skin and the skinned clothes painted from the FULL figure, texel by texel (the face, lips, brows, hair and eyes of its vertices, prints and thread work evaluated at that very point),
    the hanging clothes with their pattern, their folds drawn as light and shade, a stitched hem and the shade where something stands close. The face gets a larger share than its size;
  * one tile per skin tone (the skin, the hair, the eyes) and one per colourway (the clothes), in a 2048 x 2048 atlas of 256 px tiles: a person is any skin tone with any colourway;
  * 8 walk frames and 4 idle frames, and for the two nearer levels 6 of running and 2 of stumbling (gait.py), the clothes hung on the body again in every one of them, positions and normals, in the game's axes (Unity: x right, y up, z forward; faces +z).
Deterministic: the same code and the same MakeHuman data give the same bytes.

Run under Blender's Python (bpy):  PYTHONPATH=tools/blender python -m people_kit.export --out <dir> [design ids]
The file format is read by ARO.NetCore.PeopleAsset (Assets/_Project/Scripts/NetCore/PeopleAsset.cs); the two must change together (VERSION)."""
from __future__ import annotations
import argparse, math, os, pickle, struct, subprocess, sys, tempfile
from pathlib import Path
import numpy as np
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from . import street as STREET
from .cloth import creases, quads

VERSION = 2
LOD_TRIS = (3400, 1150, 380)                                # a person near the player, across the street, and further away
SHARE = {"head": 0.30, "hand": 0.055, "calf": 0.045, "ankle": 0.014, "trousers": 0.11, "shorts": 0.055, "shoe": 0.028, "kufi": 0.045, "head_tie": 0.05, "basin": 0.07, "bag": 0.03, "eye": 0.012}      # of LOD 0, by the start of the part's name
WALK_FRAMES, IDLE_FRAMES = 8, 4
RUN_FRAMES, FALL_FRAMES = 6, 2                              # getting out of the way of a car, and pushed off balance: only for the two nearer levels
TILE, ATLAS = 256, 2048
POS_SCALE = 0.0005                                          # positions in half millimetres (int16)
AO_RAYS, AO_DIST, AO_STRENGTH = 28, 0.24, 0.62
AO_SKIP, AO_FLOOR = 0.015, 0.35                            # hits nearer than this are the layer under a garment, not occlusion; nothing bakes darker than the floor
HEAD_UV_SCALE = 1.9                                         # the face gets this much more texture (linear) than its size alone would give

COLOURWAYS = {                                              # three per design (the game's CrowdAgent.Colourway is 0..2), colours in sRGB
    "man_kaftan_cap": [((0.90, 0.89, 0.86), (0.55, 0.12, 0.14), (0.22, 0.14, 0.09)), ((0.55, 0.72, 0.86), (0.12, 0.16, 0.34), (0.20, 0.13, 0.08)), ((0.86, 0.80, 0.66), (0.40, 0.10, 0.12), (0.24, 0.15, 0.09))],
    "man_babban_riga": [((0.16, 0.28, 0.62), (0.92, 0.92, 0.90), (0.82, 0.66, 0.30)), ((0.92, 0.91, 0.88), (0.90, 0.88, 0.84), (0.78, 0.62, 0.28)), ((0.10, 0.40, 0.42), (0.86, 0.84, 0.80), (0.82, 0.66, 0.30))],
    "man_shirt_trousers": [((0.30, 0.48, 0.70), (0.13, 0.15, 0.22), (0.07, 0.055, 0.05)), ((0.90, 0.90, 0.88), (0.25, 0.25, 0.27), (0.22, 0.13, 0.08)), ((0.82, 0.45, 0.18), (0.55, 0.48, 0.34), (0.20, 0.13, 0.08))],
    "man_kaftan_plain": [((0.55, 0.57, 0.58), (0.92, 0.92, 0.90), (0.22, 0.14, 0.09)), ((0.86, 0.80, 0.66), (0.40, 0.26, 0.15), (0.22, 0.14, 0.09)), ((0.24, 0.42, 0.28), (0.92, 0.92, 0.90), (0.22, 0.14, 0.09))],
    "woman_hijab_wrapper": [((0.12, 0.45, 0.25), (0.86, 0.66, 0.18), (0.08, 0.08, 0.08)), ((0.42, 0.20, 0.50), (0.88, 0.52, 0.66), (0.08, 0.08, 0.08)), ((0.50, 0.12, 0.14), (0.88, 0.48, 0.16), (0.08, 0.08, 0.08))],
    "woman_hijab_long": [((0.10, 0.36, 0.38), (0.86, 0.80, 0.68), (0.06, 0.06, 0.06)), ((0.80, 0.50, 0.60), (0.42, 0.20, 0.50), (0.06, 0.06, 0.06)), ((0.12, 0.16, 0.34), (0.55, 0.72, 0.86), (0.06, 0.06, 0.06))],
    "woman_abaya": [((0.05, 0.05, 0.06), (0.06, 0.06, 0.07), (0.05, 0.05, 0.05)), ((0.08, 0.10, 0.20), (0.05, 0.05, 0.06), (0.05, 0.05, 0.05)), ((0.20, 0.20, 0.22), (0.05, 0.05, 0.06), (0.05, 0.05, 0.05))],
    "woman_market_headload": [((0.80, 0.36, 0.10), (0.86, 0.66, 0.18), (0.10, 0.20, 0.45)), ((0.12, 0.45, 0.25), (0.86, 0.66, 0.18), (0.50, 0.12, 0.14)), ((0.42, 0.20, 0.50), (0.88, 0.48, 0.16), (0.10, 0.20, 0.45))],
    "boy_school": [((0.93, 0.93, 0.91), (0.12, 0.16, 0.34), (0.30, 0.18, 0.10)), ((0.62, 0.55, 0.38), (0.36, 0.25, 0.15), (0.08, 0.08, 0.08)), ((0.55, 0.72, 0.86), (0.12, 0.16, 0.34), (0.40, 0.10, 0.12))],
    "girl_school_hijab": [((0.12, 0.18, 0.36), (0.94, 0.94, 0.93), (0.06, 0.06, 0.06)), ((0.18, 0.40, 0.24), (0.94, 0.94, 0.93), (0.06, 0.06, 0.06)), ((0.40, 0.12, 0.14), (0.94, 0.94, 0.93), (0.06, 0.06, 0.06))],
}
CHILD = {"boy_school", "girl_school_hijab"}
SKINS = 3


# ------------------------------------------------------------------------------------------------------------------------------------------ Blender helpers
def _object(name, verts, faces):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(map(float, p)) for p in verts], [], [list(map(int, f)) for f in faces]); me.validate(); me.update()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob); return ob


def _read(ob, evaluated=True):
    """Vertices (N, 3) and triangles (M, 3) of an object (with its modifiers applied), plus per-loop UVs if it has them."""
    src = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()) if evaluated else ob
    me = src.to_mesh(); me.calc_loop_triangles()
    v = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get("co", v); v = v.reshape(-1, 3)
    t = np.zeros(len(me.loop_triangles) * 3, dtype=np.int64); me.loop_triangles.foreach_get("vertices", t); t = t.reshape(-1, 3)
    uv = None
    if me.uv_layers.active is not None:
        lt = np.zeros(len(me.loop_triangles) * 3, dtype=np.int64); me.loop_triangles.foreach_get("loops", lt)
        lu = np.zeros(len(me.loops) * 2); me.uv_layers.active.data.foreach_get("uv", lu); uv = lu.reshape(-1, 2)[lt].reshape(-1, 3, 2)
    src.to_mesh_clear(); return v, t, uv


def _decimate(verts, faces, ratio, name="dec"):
    ob = _object(name, verts, faces)
    if ratio < 0.999:
        m = ob.modifiers.new("dec", "DECIMATE"); m.decimate_type = "COLLAPSE"; m.ratio = float(ratio); m.use_collapse_triangulate = True
    v, t, _ = _read(ob); bpy.data.objects.remove(ob, do_unlink=True); return v, t


def _unwrap(verts, tris, unwrap_verts):
    """Smart UV projection of the mesh (computed on `unwrap_verts`, the same topology with the head scaled up) packed into 0..1. Returns per-corner UVs (M, 3, 2)."""
    ob = _object("uv", unwrap_verts, tris)
    for o in bpy.data.objects:
        if o is not None and o.name in bpy.context.view_layer.objects: o.select_set(False)
    bpy.context.view_layer.objects.active = ob; ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.006, area_weight=0.0, scale_to_bounds=False)
    bpy.ops.uv.pack_islands(rotate=True, margin=0.008)
    bpy.ops.object.mode_set(mode="OBJECT")
    _, t2, uv = _read(ob, evaluated=False); bpy.data.objects.remove(ob, do_unlink=True)
    assert np.array_equal(np.sort(t2, axis=1), np.sort(np.asarray(tris), axis=1)) or len(t2) == len(tris)
    # loop_triangles may rotate the corners of a triangle: match the corner order to `tris`
    out = np.zeros((len(tris), 3, 2))
    for i, (a, b) in enumerate(zip(np.asarray(tris), t2)):
        for k in range(3): out[i, k] = uv[i, list(b).index(a[k])]
    return out


def _decimate_uv(verts, tris, uv, ratio):
    """Decimates a mesh that already carries UVs (Blender interpolates them and keeps the seams): LOD 1 from LOD 0, sharing its texture."""
    me = bpy.data.meshes.new("lod1"); me.from_pydata([tuple(map(float, p)) for p in verts], [], [list(map(int, f)) for f in tris]); me.update()
    layer = me.uv_layers.new(name="uv"); flat = np.zeros((len(me.loops), 2))
    for p in me.polygons:
        for k, li in enumerate(range(p.loop_start, p.loop_start + p.loop_total)): flat[li] = uv[p.index, k]
    layer.data.foreach_set("uv", flat.ravel()); ob = bpy.data.objects.new("lod1", me); bpy.context.scene.collection.objects.link(ob)
    m = ob.modifiers.new("dec", "DECIMATE"); m.decimate_type = "COLLAPSE"; m.ratio = float(ratio); m.use_collapse_triangulate = True
    v, t, u = _read(ob); bpy.data.objects.remove(ob, do_unlink=True); return v, t, u


# ------------------------------------------------------------------------------------------------------------------------------------------ geometry of a design
def _groups(fig):
    """The parts painted in the skin tile (the body that shows, the eyes) and in the cloth tile (everything else)."""
    return [i for i, p in enumerate(fig.parts) if p["kind"] in ("skin", "eye")], [i for i, p in enumerate(fig.parts) if p["kind"] not in ("skin", "eye")]


def _clean(p):
    """A part's vertices and faces without loose vertices (faces re-indexed); `keep` maps the new vertices to the old."""
    used = np.zeros(len(p["verts"]), dtype=bool); used[[i for f in p["faces"] for i in f]] = True; idx = -np.ones(len(used), dtype=np.int64); keep = np.nonzero(used)[0]; idx[keep] = np.arange(len(keep))
    return p["verts"][keep], [[int(idx[i]) for i in f] for f in p["faces"]], keep


def _head_scale(fig, v):
    """Positions with the head scaled up about its centre (smoothly from the base of the neck), so the face gets more texture."""
    c = np.array([0.0, fig.eye_y, fig.head_c[2]]); y0, y1 = fig.shoulder_y + 0.03 * fig.k, fig.eye_y - 0.10 * fig.k
    t = np.clip((v[:, 1] - y0) / (y1 - y0), 0, 1); s = 1 + (HEAD_UV_SCALE - 1) * t * t * (3 - 2 * t)
    return c + (v - c) * s[:, None]


class Lod:
    """A level of detail of one design: welded positions (rest pose), triangles, per-corner UVs, the part and the source vertex of every vertex, and the group (0 skin, 1 cloth) of every triangle."""
    def __init__(self, v, t, uv, part, group):
        self.v, self.t, self.uv, self.part, self.group = v, np.asarray(t, dtype=np.int64), uv, part, group


def _share(p):
    for k, v in SHARE.items():
        if p["name"].startswith(k) or p["kind"] == k: return v
    return 0.03


def build_lods(person, box):
    """The skinned pieces (head, hands, trousers, shoes, cap ...) at the three levels: reduced part by part, every part to its own share of the triangles, then the lighter levels from the first one with
    its texture places. `box` = where in the cloth tile the skinned clothes are painted (x, y, w, h in 0..1); the skin has a tile of its own."""
    fig = person.fig; groups = _groups(fig); V, T, UV, PART, GROUP = [], [], [], [], []
    for gi, g in enumerate(groups):
        gv, gt, gp = [], [], []
        for i in g:
            pv, pf, _ = _clean(fig.parts[i]); n = sum(len(f) - 2 for f in pf); dv, dt = _decimate(pv, pf, min(1.0, _share(fig.parts[i]) * LOD_TRIS[0] / max(1, n)))
            gt.append(dt + sum(len(x) for x in gv)); gv.append(dv); gp.append(np.full(len(dv), i))
        if not gv: continue
        gv = np.concatenate(gv); gt = np.concatenate(gt); gp = np.concatenate(gp); uv = _unwrap(gv, gt, _head_scale(fig, gv) if gi == 0 else gv)
        if gi == 1: uv = np.array([box[0], box[1]]) + uv * np.array([box[2], box[3]])
        T.append(gt + sum(len(x) for x in V)); V.append(gv); UV.append(uv); PART.append(gp); GROUP.append(np.full(len(gt), gi))
    l0 = Lod(np.concatenate(V), np.concatenate(T), np.concatenate(UV), np.concatenate(PART), np.concatenate(GROUP)); lods = [l0]; whole = len(l0.t)
    for li in (1, 2):
        V, T, UV, PART, GROUP = [], [], [], [], []; hang = sum((g.size[li][0]) * (len(g.places(g.size[li][1])) - 1) * 2 for g in person.grids); ratio = min(1.0, max(150, LOD_TRIS[li] - hang) / whole)
        for pi in np.unique(l0.part):                                    # part by part: a shoe never melts into a hand
            sel = l0.part[l0.t[:, 0]] == pi; tt = l0.t[sel]; used = np.unique(tt); idx = -np.ones(len(l0.v), dtype=np.int64); idx[used] = np.arange(len(used))
            if fig.parts[pi]["kind"] == "eye" and li == 2: continue
            dv, dt, du = _decimate_uv(l0.v[used], idx[tt], l0.uv[sel], max(ratio, 8 / len(tt)))
            if len(dt) == 0: continue
            T.append(dt + sum(len(x) for x in V)); V.append(dv); UV.append(du); PART.append(np.full(len(dv), pi)); GROUP.append(np.full(len(dt), l0.group[sel][0]))
        lods.append(Lod(np.concatenate(V), np.concatenate(T), np.concatenate(UV), np.concatenate(PART), np.concatenate(GROUP)))
    return lods


def source_vertices(fig, lod):
    """For every LOD vertex: the nearest vertex of the full figure in the same part (its skin weights pose the LOD vertex)."""
    src = np.zeros(len(lod.v), dtype=np.int64)
    for pi in np.unique(lod.part):
        pv = fig.parts[pi]["verts"]; kd = KDTree(len(pv))
        for j, p in enumerate(pv): kd.insert(Vector(p), j)
        kd.balance(); sel = np.nonzero(lod.part == pi)[0]
        for j in sel: src[j] = kd.find(Vector(lod.v[j]))[1]
    return src


def pose_lod(person, lod, src, tr):
    """Posed positions of the skinned pieces: each vertex follows the skin weights (or the one bone) of its source vertex."""
    out = np.zeros_like(lod.v)
    for pi in np.unique(lod.part):
        p = person.fig.parts[pi]; sel = np.nonzero(lod.part == pi)[0]
        out[sel] = person.rig.skin(lod.v[sel], ids=(p["ids"][src[sel]] if p["bone"] is None else None), bone=p["bone"], pose=tr)
    return out


def vertex_normals(v, t):
    fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]); n = np.zeros_like(v)
    for k in range(3): np.add.at(n, t[:, k], fn)
    l = np.linalg.norm(n, axis=1, keepdims=True); l[l < 1e-12] = 1.0; return n / l


# ------------------------------------------------------------------------------------------------------------------------------------------ the texture
def _rasterize(uv, size):
    """Texel centres covered by each triangle of a UV layout: (triangle index, barycentric weights, texel x, texel y)."""
    T, B, X, Y = [], [], [], []
    for i, tri in enumerate(uv):
        p = tri * size; x0, y0 = np.floor(p.min(0)).astype(int); x1, y1 = np.ceil(p.max(0)).astype(int)
        xs, ys = np.meshgrid(np.arange(max(x0, 0), min(x1 + 1, size)), np.arange(max(y0, 0), min(y1 + 1, size))); xs = xs.ravel(); ys = ys.ravel()
        if len(xs) == 0: continue
        q = np.column_stack([xs + 0.5, ys + 0.5]); a, b, c = p; d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-12: continue
        w0 = ((b[1] - c[1]) * (q[:, 0] - c[0]) + (c[0] - b[0]) * (q[:, 1] - c[1])) / d; w1 = ((c[1] - a[1]) * (q[:, 0] - c[0]) + (a[0] - c[0]) * (q[:, 1] - c[1])) / d; w2 = 1 - w0 - w1
        e = -0.02; ok = (w0 >= e) & (w1 >= e) & (w2 >= e)
        if not ok.any(): continue
        T.append(np.full(ok.sum(), i)); B.append(np.column_stack([w0, w1, w2])[ok]); X.append(xs[ok]); Y.append(ys[ok])
    return np.concatenate(T), np.concatenate(B), np.concatenate(X), np.concatenate(Y)


def _dilate(img, filled, steps=6):
    """Spreads the painted texels a few texels into the empty space round every island, so filtering and mipmaps do not bleed the background into the seams."""
    img = img.copy(); f = filled.copy()
    for _ in range(steps):
        acc = np.zeros_like(img); cnt = np.zeros(f.shape)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            acc += np.roll(img * f[..., None], (dy, dx), (0, 1)); cnt += np.roll(f.astype(float), (dy, dx), (0, 1))
        new = ~f & (cnt > 0); img[new] = acc[new] / cnt[new][:, None]; f = f | new
    if (~f).any(): img[~f] = img[f].mean(0)
    return img


class Painter:
    """Paints the LOD 0 layout of a design: where every texel lies on the full figure (once), then the colours of any skin tone or colourway."""
    def __init__(self, fig, lod, ao):
        self.fig = fig; self.lod = lod; self.tiles = {}
        for gi in (0, 1):
            sel = np.nonzero(lod.group == gi)[0]
            if len(sel) == 0: continue
            ti, bw, xs, ys = _rasterize(lod.uv[sel], TILE); tri = lod.t[sel][ti]
            pts = (lod.v[tri] * bw[:, :, None]).sum(1); part = lod.part[tri[:, 0]]; occ = (ao[tri] * bw).sum(1)
            hits = []                                                    # per texel: (part, hi-res triangle, barycentric) on the full model
            for pi in np.unique(part):
                p = fig.parts[pi]; pv = np.asarray(p["verts"], dtype=np.float64); tris = np.array([[f[0], f[k], f[k + 1]] for f in p["faces"] for k in range(1, len(f) - 1)])
                bvh = BVHTree.FromPolygons([tuple(x) for x in pv], [tuple(x) for x in tris], all_triangles=True); idx = np.nonzero(part == pi)[0]
                for j in idx:
                    loc, _, fi, _ = bvh.find_nearest(Vector(pts[j]))
                    if fi is None: hits.append((j, pi, -1, None, pts[j])); continue
                    a, b, c = pv[tris[fi]]; l = np.array(loc); v0, v1, v2 = b - a, c - a, l - a
                    d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1; den = d00 * d11 - d01 * d01 or 1e-12
                    w1 = (d11 * d20 - d01 * d21) / den; w2 = (d00 * d21 - d01 * d20) / den
                    hits.append((j, pi, tris[fi], np.array([1 - w1 - w2, w1, w2]), l))
            self.tiles[gi] = (xs, ys, occ, hits)

    def paint(self, gi, figc):
        """The tile of group gi coloured from figure `figc` (the same design built with another skin tone or colourway): (TILE, TILE, 3) sRGB."""
        xs, ys, occ, hits = self.tiles[gi]; col = np.zeros((len(xs), 3)); by_part = {}
        for j, pi, tri, w, loc in hits: by_part.setdefault(pi, []).append((j, tri, w, loc))
        for pi, lst in by_part.items():
            p = figc.parts[pi]; js = np.array([x[0] for x in lst]); locs = np.array([x[3] for x in lst])
            if p.get("pattern") is not None and p.get("colour") is not None:
                col[js] = p["pattern"](locs, np.tile(p["colour"], (len(js), 1)))
            else:
                c = p["colours"]; col[js] = np.array([(c[tri] * w[:, None]).sum(0) if w is not None else c.mean(0) for _, tri, w, _ in lst])
        col *= (1 - AO_STRENGTH * (1 - occ))[:, None]
        img = np.zeros((TILE, TILE, 3)); filled = np.zeros((TILE, TILE), dtype=bool); img[TILE - 1 - ys, xs] = col; filled[TILE - 1 - ys, xs] = True
        return img, filled


def _open(bvh, pts, nrm):
    """How open the space in front of every point is: 1 open, AO_FLOOR enclosed (under the arms, inside a sleeve, between the legs, under a scarf)."""
    rng = np.random.default_rng(7); d = rng.normal(size=(AO_RAYS, 3)); d /= np.linalg.norm(d, axis=1, keepdims=True); out = np.ones(len(pts))
    for i, (p, nn) in enumerate(zip(pts, nrm)):
        hit = 0.0; cnt = 0
        for q in d:
            if q @ nn < 0: q = -q
            c = q @ nn; cnt += c; h = bvh.ray_cast(Vector(p + q * AO_SKIP), Vector(q), AO_DIST)                 # rays start past the layer underneath
            if h[0] is not None: hit += c * (1 - (h[3] / AO_DIST) ** 2)
        out[i] = max(AO_FLOOR, 1 - hit / max(cnt, 1e-6))
    return out


def _dressed(person, tr):
    """The whole person in a pose, dressed, as something light has to get past."""
    V, F = [], []; off = 0
    for p in person.fig.parts:
        pv = person.rig.skin(np.asarray(p["verts"], float), ids=p["ids"], bone=p["bone"], pose=tr); V.append(pv); F += [[off + f[0], off + f[k], off + f[k + 1]] for f in p["faces"] for k in range(1, len(f) - 1)]; off += len(pv)
    for g in person.grids: q = g.make(tr, *g.size[0]); V.append(q.reshape(-1, 3)); F += (quads(q.shape[0], q.shape[1], g.flip) + off).tolist(); off += q.shape[0] * q.shape[1]
    return BVHTree.FromPolygons([tuple(x) for x in np.concatenate(V)], F, all_triangles=True)


def _resize(a, h, w):
    """Bilinear resampling of a grid of values (rows, columns, ...)."""
    y = np.linspace(0, a.shape[0] - 1, h); x = np.linspace(0, a.shape[1] - 1, w); i = np.minimum(y.astype(int), a.shape[0] - 2); j = np.minimum(x.astype(int), a.shape[1] - 2); e = (1,) * (a.ndim - 2); fy = (y - i).reshape((-1, 1) + e); fx = (x - j).reshape((1, -1) + e)
    return (a[i][:, j] * (1 - fy) + a[i + 1][:, j] * fy) * (1 - fx) + (a[i][:, j + 1] * (1 - fy) + a[i + 1][:, j + 1] * fy) * fx


def grid_normals(q, flip=False, closed=True):
    n = vertex_normals(q.reshape(-1, 3), quads(q.shape[0], q.shape[1], flip)).reshape(q.shape)
    if closed: m = n[:, 0] + n[:, -1]; m /= np.maximum(np.linalg.norm(m, axis=1, keepdims=True), 1e-9); n[:, 0] = n[:, -1] = m
    return n


def layout(person):
    """Where every hanging piece is painted in the cloth tile, and the box of the skinned clothes: as large as they fit, each in proportion to its size. Texel boxes (x, y, w, h)."""
    others = sum(1 for p in person.fig.parts if p["kind"] not in ("skin", "eye")); want = [(g.metres[0], g.metres[1]) for g in person.grids] + ([(0.66, 0.66)] if others else [(0.05, 0.05)]); order = sorted(range(len(want)), key=lambda i: -want[i][1]); best = None
    lo, hi = 20.0, 900.0
    for _ in range(30):
        s = (lo + hi) / 2; x = y = h = 0; out = {}; ok = True
        for i in order:
            w, t = max(6, int(want[i][0] * s)), max(6, int(want[i][1] * s))
            if x + w > TILE: x = 0; y += h; h = 0
            if w > TILE or y + t > TILE: ok = False; break
            out[i] = (x, y, w, t); x += w; h = max(h, t)
        if ok: best = out; lo = s
        else: hi = s
    return [best[i] for i in range(len(want))]


PAD = 2                                                      # texels kept free round every piece


class GridPainter:
    """Paints one hanging piece: its pattern, the folds of the cloth (drawn as light and shade, so a phone needs no second texture) and the shade where something stands close."""
    def __init__(self, person, grid, box, bvh, seed):
        self.g = grid; self.box = box; x, y, w, h = box; w -= 2 * PAD; h -= 2 * PAD; tr = person.neutral(); n = 24; rows = max(6, grid.size[0][1]); q = grid.make(tr, 40, rows); t = grid.places(rows); at = np.interp(np.linspace(0, 1, 40), t, np.arange(len(t)))
        i = np.minimum(at.astype(int), len(q) - 2); f = (at - i)[:, None, None]; q = q[i] * (1 - f) + q[i + 1] * f; self.pos = _resize(q, h, w); c = _resize(q, n, n); nn = grid_normals(c, grid.flip, grid.closed); self.occ = _resize(_open(bvh, c.reshape(-1, 3), nn.reshape(-1, 3)).reshape(n, n), h, w)
        a = np.linspace(0, 2 * np.pi, w); v = np.linspace(0, 1, h) * grid.metres[1]; rad = grid.metres[0] / (2 * np.pi); hood = grid.name in ("hood", "veil"); long = 1.6 if hood else (2.6 if grid.name.startswith("sleeve") else 1.5)
        P = np.stack([np.broadcast_to(np.sin(a) * rad * 9.0, (h, w)), np.broadcast_to(v[:, None] * long, (h, w)), np.broadcast_to(np.cos(a) * rad * 9.0, (h, w))], -1).reshape(-1, 3)
        H = (creases(P, seed) * 0.0050 + creases(P * 2.1 + 3.0, seed + 1) * 0.0018).reshape(h, w); dx, dy = grid.metres[0] / w, grid.metres[1] / h; gy, gx = np.gradient(H, dy, dx); grow = np.interp(np.linspace(0, 1, h), [0, 0.12, 1], [0.35, 0.9, 1.0])[:, None]
        z = 1 / np.sqrt(1 + (gx ** 2 + gy ** 2) * grow ** 2); lit = (0.22 * gx * grow + 0.50 * gy * grow + 0.84) * z / 0.84; self.fold = np.clip(1 + (lit - 1) * 1.1, 0.62, 1.26) * (0.90 + 0.10 * np.clip(H / 0.004, 0, 1.0)); hem = np.ones(h); m = grid.metres[1]
        if h > 24 and grid.name != "hood": e = max(1, round(0.012 / dy)); hem[-1 - e] = 0.80; hem[-2 - e] = 0.92                            # the stitched hem
        self.fold = self.fold * hem[:, None]

    def paint(self, img, filled, colour, pattern):
        x, y, w, h = self.box; q = self.pos.reshape(-1, 3); col = np.tile(np.asarray(colour, float), (len(q), 1)); col = pattern(q, col) if pattern is not None else col; col = col.reshape(self.pos.shape) * self.fold[..., None] * (1 - AO_STRENGTH * (1 - self.occ))[..., None]
        img[y + PAD:y + h - PAD, x + PAD:x + w - PAD] = np.clip(col, 0, 1); filled[y + PAD:y + h - PAD, x + PAD:x + w - PAD] = True

    def uv(self, sides, rows):
        x, y, w, h = self.box; u = (x + PAD + 0.5 + np.linspace(0, 1, sides + 1) * (w - 2 * PAD - 1)) / TILE; v = 1 - (y + PAD + 0.5 + self.g.places(rows) * (h - 2 * PAD - 1)) / TILE; return np.stack(np.meshgrid(u, v), -1)


# ------------------------------------------------------------------------------------------------------------------------------------------ output
def tile_xy(index):
    n = ATLAS // TILE; return (index % n) * TILE, (index // n) * TILE


def export_design(design, d_index, log=print):
    """One of the ten: its meshes and frames, and its six tiles {tile index: picture}."""
    make = STREET.DESIGNS[design]; cws = COLOURWAYS[design]; person = make(c=cws[0]); fig = person.fig; boxes = layout(person); ox, oy, ow, oh = boxes[-1]; box = ((ox + PAD) / TILE, 1 - (oy + oh - PAD) / TILE, (ow - 2 * PAD) / TILE, (oh - 2 * PAD) / TILE)
    lods = build_lods(person, box); src = [source_vertices(fig, l) for l in lods]; tr = person.neutral(); bvh = _dressed(person, tr); pv = pose_lod(person, lods[0], src[0], tr); painter = Painter(fig, lods[0], _open(bvh, pv, vertex_normals(pv, lods[0].t)))
    sheets = [GridPainter(person, g, b, bvh, d_index * 17 + i) for i, (g, b) in enumerate(zip(person.grids, boxes))]; tiles = {}; pics = {}
    for s in range(SKINS): i = d_index * 6 + s; img, on = painter.paint(0, make(skin=s, c=cws[0]).fig); pics[i] = np.clip(_dilate(img, on), 0, 1); tiles[("skin", s)] = i
    for c in range(3):
        other = make(c=cws[c]) if c else person; i = d_index * 6 + 3 + c; img, on = painter.paint(1, other.fig) if 1 in painter.tiles else (np.zeros((TILE, TILE, 3)), np.zeros((TILE, TILE), dtype=bool))
        for sh, g in zip(sheets, other.grids): sh.paint(img, on, g.colour, g.pattern)
        pics[i] = np.clip(_dilate(img, on, 4), 0, 1); tiles[("cloth", c)] = i
    poses = person.poses(WALK_FRAMES, IDLE_FRAMES, RUN_FRAMES, FALL_FRAMES); out = []
    for li, (l, sv) in enumerate(zip(lods, src)):
        # one game vertex per (vertex, UV, group): the welded vertices are split along the UV seams
        key = {}; vid = np.zeros((len(l.t), 3), dtype=np.int64); welded = []; uvs = []; grp = []
        for ti in range(len(l.t)):
            for k in range(3):
                kk = (int(l.t[ti, k]), int(round(l.uv[ti, k, 0] * 65535)), int(round(l.uv[ti, k, 1] * 65535)), int(l.group[ti]))
                if kk not in key: key[kk] = len(welded); welded.append(kk[0]); uvs.append(kk[1:3]); grp.append(kk[3])
                vid[ti, k] = key[kk]
        welded = np.array(welded); tris = [vid]; n = len(welded); uvs = [np.array(uvs)]; grp = [np.array(grp)]
        for g, sh in zip(person.grids, sheets): m = sh.uv(*g.size[li]); tris.append(quads(m.shape[0], m.shape[1], g.flip) + n); uvs.append(np.round(m.reshape(-1, 2) * 65535).astype(int)); grp.append(np.ones(m.shape[0] * m.shape[1], int)); n += m.shape[0] * m.shape[1]
        frames = []
        for pose in poses if li < 2 else poses[:WALK_FRAMES + IDLE_FRAMES]:
            pv = pose_lod(person, l, sv, pose); nv = vertex_normals(pv, l.t); P, N = [pv[welded]], [nv[welded]]
            for g in person.grids: q = g.make(pose, *g.size[li]); P.append(q.reshape(-1, 3)); N.append(grid_normals(q, g.flip, g.closed).reshape(-1, 3))
            frames.append((np.concatenate(P) * [-1, 1, 1], np.concatenate(N) * [-1, 1, 1]))               # Unity's axes: x mirrored (left-handed)
        tris = np.concatenate(tris); out.append(dict(uv=np.clip(np.concatenate(uvs), 0, 65535), group=np.concatenate(grp), tris=tris[:, ::-1], frames=frames))   # mirroring turns the faces: reverse the winding
        log(f"  {design} LOD{li}: {len(tris)} triangles, {n} vertices")
    return dict(id=design, height=float(fig.h.stature), child=design in CHILD, tiles=tiles, lods=out), pics


def _planes(d):
    """Small whole numbers (n, 3) in the order that packs best: all x, all y, all z; low bytes, then high bytes; the sign in the lowest bit."""
    d = d.T.astype(np.int32); u = ((d << 1) ^ (d >> 31)).astype(np.uint16); return (u & 255).astype(np.uint8).tobytes() + (u >> 8).astype(np.uint8).tobytes()


def write(designs, path):
    """The file. A frame holds what has changed since the frame before it (the first: since the vertex before it): the same size here, but the download packs to about half."""
    b = bytearray(); b += b"APPL"; b += struct.pack("<HHHHHHHH", VERSION, len(designs), WALK_FRAMES, IDLE_FRAMES, ATLAS, TILE, RUN_FRAMES, FALL_FRAMES)
    for d in designs:
        name = d["id"].encode(); b += struct.pack("<B", len(name)) + name
        b += struct.pack("<BfBB", 1 if d["child"] else 0, d["height"], SKINS, 3)
        for s in range(SKINS): b += struct.pack("<H", d["tiles"][("skin", s)])
        for c in range(3): b += struct.pack("<H", d["tiles"][("cloth", c)])
        b += struct.pack("<B", len(d["lods"]))
        for l in d["lods"]:
            n = len(l["group"]); b += struct.pack("<II", n, len(l["tris"]) * 3)
            b += l["group"].astype(np.uint8).tobytes(); b += l["uv"].astype(np.uint16).tobytes(); b += l["tris"].astype(np.uint16 if n < 65536 else np.uint32).ravel().tobytes()
            b += struct.pack("<B", len(l["frames"])); p0 = q0 = None
            for pos, nrm in l["frames"]:
                p = np.clip(np.round(pos / POS_SCALE), -8000, 8000).astype(np.int32); q = np.clip(np.round(nrm * 127), -127, 127).astype(np.int32)
                b += _planes(np.diff(p, axis=0, prepend=np.zeros((1, 3), int)) if p0 is None else p - p0); b += (np.diff(q, axis=0, prepend=np.zeros((1, 3), int)) if q0 is None else q - q0).T.astype(np.int8).tobytes(); p0, q0 = p, q      # normals wrap round in 8 bits
    Path(path).write_bytes(bytes(b)); return len(b)


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(); ap.add_argument("--out", required=True); ap.add_argument("--one", type=int, default=-1, help="(used by the export itself) builds one design, number ONE, into a file of its own"); ap.add_argument("designs", nargs="*"); a = ap.parse_args(argv)
    names = a.designs or list(STREET.DESIGNS); out = Path(a.out); out.mkdir(parents=True, exist_ok=True)
    if a.one >= 0:
        bpy.ops.wm.read_factory_settings(use_empty=True); (out / f"{a.one}.part").write_bytes(pickle.dumps(export_design(names[0], a.one))); return 0
    atlas = np.zeros((ATLAS, ATLAS, 3)); res = []; env = {**os.environ, "OMP_NUM_THREADS": "1", "OPENBLAS_NUM_THREADS": "1"}; work = min(4, os.cpu_count() or 1)
    with tempfile.TemporaryDirectory() as tmp:                                                        # each person in a process of its own (Blender keeps one scene per process)
        from concurrent.futures import ThreadPoolExecutor
        with ThreadPoolExecutor(work) as pool: done = list(pool.map(lambda x: subprocess.run([sys.executable, "-m", "people_kit.export", "--out", tmp, "--one", str(x[0]), x[1]], env=env, cwd=Path(__file__).resolve().parents[1], capture_output=True, text=True), enumerate(names)))
        for i, (n, q) in enumerate(zip(names, done)):
            if q.returncode: print(q.stdout[-2000:], q.stderr[-4000:], file=sys.stderr); return 1
            print(f"[people] {n}\n" + "\n".join(l for l in q.stdout.splitlines() if l.startswith("  ")), flush=True); d, pics = pickle.loads((Path(tmp) / f"{i}.part").read_bytes()); res.append(d)
            for t, pic in pics.items(): x, y = tile_xy(t); atlas[y:y + TILE, x:x + TILE] = pic
    size = write(res, out / "people.bytes")
    from PIL import Image
    Image.fromarray((atlas * 255 + 0.5).astype(np.uint8)).save(out / "people_atlas.png", optimize=True)
    print(f"[people] {len(res)} designs, people.bytes {size / 1e6:.2f} MB, atlas {ATLAS} px")
    return 0


def read(path):
    """Reads people.bytes back (the same layout ARO.NetCore.PeopleAsset reads): a list of designs with their LODs, UVs in the atlas and frames in metres."""
    b = Path(path).read_bytes(); o = 4
    assert b[:4] == b"APPL"
    ver, nd, wf, idf, atlas, tile, rf, ff = struct.unpack_from("<HHHHHHHH", b, o); o += 16; out = []; assert ver == VERSION
    for _ in range(nd):
        ln = b[o]; o += 1; name = b[o:o + ln].decode(); o += ln
        child, height, ns, nc = struct.unpack_from("<BfBB", b, o); o += 7
        skin = list(struct.unpack_from(f"<{ns}H", b, o)); o += 2 * ns; cloth = list(struct.unpack_from(f"<{nc}H", b, o)); o += 2 * nc
        nl = b[o]; o += 1; lods = []
        for _ in range(nl):
            n, ni = struct.unpack_from("<II", b, o); o += 8
            grp = np.frombuffer(b, np.uint8, n, o); o += n; uv = np.frombuffer(b, np.uint16, 2 * n, o).reshape(-1, 2) / 65535.0; o += 4 * n
            it = np.uint16 if n < 65536 else np.uint32; tris = np.frombuffer(b, it, ni, o).reshape(-1, 3).astype(np.int64); o += ni * np.dtype(it).itemsize
            frames = []; nf = b[o]; o += 1; p = q = None
            for _ in range(nf):
                lo = np.frombuffer(b, np.uint8, 3 * n, o).astype(np.int32); o += 3 * n; hi = np.frombuffer(b, np.uint8, 3 * n, o).astype(np.int32); o += 3 * n; u = lo | hi << 8; d = ((u >> 1) ^ -(u & 1)).reshape(3, -1).T; e = np.frombuffer(b, np.int8, 3 * n, o).reshape(3, -1).T.astype(np.int32); o += 3 * n
                p = np.cumsum(d, 0) if p is None else p + d; q = np.cumsum(e, 0) if q is None else q + e; q = (q + 128) % 256 - 128; frames.append((p * POS_SCALE, q / 127.0))
            lods.append(dict(group=grp, uv=uv, tris=tris, frames=frames))
        out.append(dict(id=name, child=bool(child), height=height, skin_tiles=skin, cloth_tiles=cloth, lods=lods))
    assert o == len(b), "trailing bytes"
    return dict(version=ver, atlas=atlas, tile=tile, walk=wf, idle=idf, run=rf, fall=ff, designs=out)


def atlas_uv(asset, uv, group, skin_tile, cloth_tile):
    """Atlas UVs (v up, as Unity and Blender sample) of a LOD's vertices for one skin tone and colourway."""
    n = asset["atlas"] // asset["tile"]; t = np.where(group == 0, skin_tile, cloth_tile); tx = (t % n) * asset["tile"]; ty = (t // n) * asset["tile"]
    u = (tx + uv[:, 0] * asset["tile"]) / asset["atlas"]; v = 1.0 - (ty + asset["tile"]) / asset["atlas"] + uv[:, 1] * asset["tile"] / asset["atlas"]
    return np.column_stack([u, v])


if __name__ == "__main__":
    sys.exit(main())
