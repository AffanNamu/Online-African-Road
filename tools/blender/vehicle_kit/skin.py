"""A picture of its own for a model whose looks are pictures (ARO 3D Studio, scanners). Colours kept per corner are enough for modelled cars, whose parts have one colour each; on a generated model, where the lamps, the
signs and the seams are only painted on, they smear as soon as triangles go. So the near level gets a new, small picture: the light mesh is laid out flat, and every dot of the picture takes the colour of the nearest
place on the original."""
from __future__ import annotations
import io, math
import bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree


class Source:
    """The original surface: triangles in the vehicle's metres, their places in the pictures, and the pictures. Collected by intake.py before the parts are joined."""
    def __init__(self): self.v, self.uv, self.im, self.images = [], [], [], []

    def add(self, o, world, images):
        me = o.data; me.calc_loop_triangles(); nt = len(me.loop_triangles)
        if not nt or not me.uv_layers: return
        lt = np.empty(nt * 3, np.int32); me.loop_triangles.foreach_get("loops", lt); vt = np.empty(nt * 3, np.int32); me.loop_triangles.foreach_get("vertices", vt); mt = np.empty(nt, np.int32); me.loop_triangles.foreach_get("material_index", mt)
        co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); mw = np.array(world); co = co.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]; uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", uv)
        base = len(self.images); self.images += images; self.v.append(co[vt].reshape(-1, 3, 3)); self.uv.append(uv.reshape(-1, 2)[lt].reshape(-1, 3, 2)); self.im.append(mt + base)

    def __bool__(self): return any(i is not None for i in self.images)


def tidy(o, gap=0.0015, crumb=0.05):
    """A generated skin is full of hairline cracks and loose crumbs: cracks close, crumbs smaller than `crumb` metres go. Otherwise thinning it tears it, and every crumb wants a place on the picture."""
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data); lay = next((l for l in list(bm.loops.layers.float_color) if l.name == "col"), None)
    if lay is not None:                                                                                # what no light reaches lies between two skins: nobody sees it, and thinned it would come out through the paint in black flecks
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if max(l[lay][3] for l in f.loops) < 0.04], context="FACES")
        for f in bm.faces:
            for l in f.loops: c = l[lay]; c[3] = 0.4 + 0.6 * c[3]; l[lay] = c
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=gap); bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=gap * 0.1); bm.verts.ensure_lookup_table(); seen = [False] * len(bm.verts); gone = []
    for v in bm.verts:
        if seen[v.index]: continue
        seen[v.index] = True; part, todo = [v], [v]
        while todo:
            for e in todo.pop().link_edges:
                for w in e.verts:
                    if not seen[w.index]: seen[w.index] = True; part.append(w); todo.append(w)
        c = np.array([w.co for w in part]); 
        if np.linalg.norm(c.max(0) - c.min(0)) < crumb: gone += part
    bmesh.ops.delete(bm, geom=gone, context="VERTS"); bm.to_mesh(o.data); bm.free(); return len(gone)


def lay_out(objs, side):
    """New places for all of the objects together on one square picture."""
    for o in objs: o.data.uv_layers[0].active = True
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(80), island_margin=1.2 / side, area_weight=0.3, correct_aspect=False, scale_to_bounds=False); bpy.ops.object.mode_set(mode="OBJECT")


def bake(objs, src, side=1024, quality=88):
    """Lays `objs` out and paints their picture from the original. Answers the picture as JPEG bytes (rows from the top, as image files have them)."""
    from PIL import Image
    lay_out(objs, side); pos = np.zeros((side, side, 3), np.float32); has = np.zeros((side, side), bool)
    for o in objs:
        me = o.data; me.calc_loop_triangles(); nt = len(me.loop_triangles); lt = np.empty(nt * 3, np.int32); me.loop_triangles.foreach_get("loops", lt); vt = np.empty(nt * 3, np.int32); me.loop_triangles.foreach_get("vertices", vt)
        co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); mw = np.array(o.matrix_world); co = co.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]; uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", uv)
        P, U = co[vt].reshape(-1, 3, 3), uv.reshape(-1, 2)[lt].reshape(-1, 3, 2) * side
        for p, t in zip(P, U):
            x0, y0 = np.maximum(np.floor(t.min(0) - 1), 0).astype(int); x1, y1 = np.minimum(np.ceil(t.max(0) + 1), side).astype(int)
            if x1 <= x0 or y1 <= y0: continue
            X, Y = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5); a, b, c = t; den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
            if abs(den) < 1e-9: continue
            u = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Y - c[1])) / den; v = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Y - c[1])) / den; w = 1 - u - v
            tol = 0.75 / max(1.0, math.sqrt(abs(den))); m = np.minimum(np.minimum(u, v), w) >= -tol; box = (slice(y0, y1), slice(x0, x1)); inside = np.minimum(np.minimum(u, v), w) >= 0; m &= inside | ~has[box]          # a little over the edge, but never over a neighbour
            q = np.clip(np.stack([u, v, w], -1), 0, 1); q /= q.sum(-1, keepdims=True); pos[box][m] = (q @ p)[m]; has[box][m] = True
    V, T, I = np.concatenate(src.v), np.concatenate(src.uv), np.concatenate(src.im); tree = BVHTree.FromPolygons([Vector(x) for x in V.reshape(-1, 3).tolist()], np.arange(len(V) * 3).reshape(-1, 3).tolist(), all_triangles=True)
    at = pos[has]; hit = np.zeros(len(at), np.int64); near = at.copy()
    for k, p in enumerate(at.tolist()):
        loc, _, i, _ = tree.find_nearest(p)
        if i is not None: hit[k] = i; near[k] = loc
    a, b, c = V[hit, 0], V[hit, 1], V[hit, 2]; e0, e1, e2 = b - a, c - a, near - a; d00, d01, d11, d20, d21 = [(x * y).sum(1) for x, y in ((e0, e0), (e0, e1), (e1, e1), (e2, e0), (e2, e1))]; den = np.maximum(d00 * d11 - d01 * d01, 1e-14)
    v, w = (d11 * d20 - d01 * d21) / den, (d00 * d21 - d01 * d20) / den; q = np.clip(np.stack([1 - v - w, v, w], 1), 0, 1); q /= q.sum(1, keepdims=True); uv = (T[hit] * q[:, :, None]).sum(1); im = I[hit]; col = np.full((len(at), 3), 0.5, np.float32)
    for k, img in enumerate(src.images):
        m = im == k
        if img is None or not m.any(): continue
        h, wd = img.shape[:2]; x = np.floor((uv[m, 0] % 1.0) * wd).astype(int) % wd; y = np.floor((uv[m, 1] % 1.0) * h).astype(int) % h; col[m] = img[y, x, :3]
    out = np.zeros((side, side, 3), np.float32); out[has] = col
    for _ in range(6):                                                                                 # the colours run on into the empty space between the pieces, or the smaller copies of the picture would show seams
        s, n = np.zeros_like(out), np.zeros((side, side, 1), np.float32)
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)): r = np.roll(has, (dy, dx), (0, 1))[..., None]; s += np.roll(out, (dy, dx), (0, 1)) * r; n += r
        grow = ~has & (n[..., 0] > 0); out[grow] = (s / np.maximum(n, 1))[grow]; has = has | grow
    out[~has] = out[has].mean(0); f = io.BytesIO(); Image.fromarray((np.clip(out[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).save(f, "JPEG", quality=quality, subsampling=0); return f.getvalue()
