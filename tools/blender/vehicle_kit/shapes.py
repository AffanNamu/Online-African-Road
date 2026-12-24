"""Shapes for vehicles modelled by our own code: shells cut open for windows and doors, bevelled parts, tubes, turned wheels, seats. Blender axes: metres, front at -Y, up +Z, the driver's left +X.
A material is only a name here (SURF says what it is); the game's look travels in the vertices (core.py)."""
from __future__ import annotations
import math
import bmesh, bpy, numpy as np
from mathutils import Matrix, Vector
from . import core as K

s = K.surf
SURF = {
    "paint": s((1, 1, 1), 0.25, 0.86, K.PAINT1, K.COAT), "paint2": s((1, 1, 1), 0.2, 0.84, K.PAINT2, K.COAT), "accent": s((1, 1, 1), 0.0, 0.42, K.ACCENT, K.LEATHER), "accent_cloth": s((1, 1, 1), 0.0, 0.12, K.ACCENT, K.CLOTH),
    "map_ground": s((0.13, 0.17, 0.20), 0.0, 0.8), "map_street": s((0.46, 0.50, 0.54), 0.0, 0.8), "map_way": s((0.10, 0.62, 0.95), 0.0, 0.8), "canvas": s((0.05, 0.05, 0.055), 0.0, 0.10, 0, K.CLOTH), "white": s((0.88, 0.88, 0.86), 0.0, 0.70, 0, K.PLAIN), "black": s((0.055, 0.055, 0.06), 0.0, 0.42), "gloss_black": s((0.03, 0.03, 0.035), 0.1, 0.90, 0, K.COAT), "plastic": s((0.10, 0.10, 0.105), 0.0, 0.34), "plastic_grey": s((0.27, 0.275, 0.28), 0.0, 0.32),
    "frame": s((0.075, 0.075, 0.08), 0.2, 0.30), "rubber": s((0.08, 0.078, 0.077), 0.0, 0.18, 0, K.RUBBER), "seal": s((0.045, 0.045, 0.045), 0.0, 0.22), "steel": s((0.60, 0.61, 0.63), 0.9, 0.62), "chrome": s((0.90, 0.91, 0.93), 1.0, 0.93), "alloy": s((0.74, 0.75, 0.77), 1.0, 0.76),
    "rim_white": s((0.80, 0.80, 0.78), 0.1, 0.55), "rim_dark": s((0.07, 0.07, 0.075), 0.6, 0.72), "rust": s((0.24, 0.13, 0.08), 0.3, 0.2), "disc": s((0.42, 0.42, 0.43), 0.9, 0.5), "caliper": s((0.70, 0.06, 0.04), 0.1, 0.66),
    "dash": s((0.095, 0.095, 0.10), 0.0, 0.30, 0, K.LEATHER), "dash_light": s((0.42, 0.40, 0.37), 0.0, 0.30, 0, K.LEATHER), "beige": s((0.62, 0.55, 0.45), 0.0, 0.34, 0, K.LEATHER), "lining": s((0.55, 0.53, 0.50), 0.0, 0.08, 0, K.CLOTH), "lining_dark": s((0.13, 0.13, 0.135), 0.0, 0.08, 0, K.CLOTH), "carpet": s((0.085, 0.085, 0.09), 0.0, 0.05, 0, K.CLOTH),
    "suede": s((0.105, 0.108, 0.118), 0.0, 0.14, 0, K.CLOTH), "ivory": s((0.80, 0.765, 0.70), 0.0, 0.34, 0, K.LEATHER), "glass_black": s((0.012, 0.013, 0.016), 0.0, 0.80), "satin": s((0.74, 0.72, 0.68), 1.0, 0.62), "crystal": s((0.78, 0.86, 0.90), 0.6, 0.97), "glow": s((0.25, 0.78, 0.95), 1.0, 0.0), "glow_trim": s((0.62, 0.05, 0.04), 0.0, 0.35, 0, K.LEATHER),
    "seat": s((0.13, 0.13, 0.14), 0.0, 0.36, 0, K.LEATHER), "seat_cloth": s((0.17, 0.18, 0.21), 0.0, 0.08, 0, K.CLOTH), "wood": s((0.33, 0.16, 0.07), 0.0, 0.88, 0, K.COAT), "mirror": s((0.92, 0.93, 0.95), 1.0, 1.0), "glass": s((1, 1, 1), 0, 1), "floor_metal": s((0.40, 0.41, 0.42), 0.7, 0.35), "belt": s((0.06, 0.06, 0.065), 0.0, 0.2, 0, K.CLOTH),
    "lamp_white": s((0.93, 0.94, 0.95), 0.0, 0.93), "lamp_red": s((0.72, 0.03, 0.03), 0.0, 0.92), "lamp_amber": s((0.92, 0.42, 0.05), 0.0, 0.92), "reflector": s((0.86, 0.88, 0.90), 1.0, 0.88), "screen": s((0.02, 0.02, 0.025), 0.0, 0.8), "green": s((0.02, 0.36, 0.16), 0.0, 0.5), "yellow": s((0.93, 0.66, 0.03), 0.0, 0.7, 0, K.PLAIN), "red": s((0.68, 0.04, 0.04), 0.0, 0.5), "gold": s((0.83, 0.60, 0.20), 0.9, 0.75), "fur": s((0.60, 0.10, 0.10), 0.0, 0.03, 0, K.CLOTH), "wool": s((0.86, 0.82, 0.74), 0.0, 0.03, 0, K.CLOTH), "aluminium": s((0.68, 0.69, 0.70), 0.7, 0.48),
}


def mat(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name); assert name in SURF, name; return m


def obj(name, verts, faces, m, smooth=38.0):
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(map(float, v)) for v in verts], [], [list(map(int, f)) for f in faces]); me.validate(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    for x in ([m] if isinstance(m, str) else m): me.materials.append(mat(x))
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
    if smooth: K.shade(o, smooth)
    return o


def apply(o, kind, **kw):
    bpy.context.view_layer.objects.active = o; m = o.modifiers.new("m", kind)
    for k, v in kw.items(): setattr(m, k, v)
    bpy.ops.object.modifier_apply(modifier="m"); return o


def place(o, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    """Moves the mesh itself (degrees, X then Y then Z)."""
    M = Matrix.Translation(Vector(loc)) @ Matrix.Rotation(math.radians(rot[2]), 4, "Z") @ Matrix.Rotation(math.radians(rot[1]), 4, "Y") @ Matrix.Rotation(math.radians(rot[0]), 4, "X") @ Matrix.Diagonal((*scale, 1)); o.data.transform(M)
    if scale[0] * scale[1] * scale[2] < 0: o.data.flip_normals()
    return o


def copy(o, mirror=False, loc=(0, 0, 0)):
    c = o.copy(); c.data = o.data.copy(); bpy.context.scene.collection.objects.link(c); place(c, loc, scale=(-1, 1, 1) if mirror else (1, 1, 1)); return c


def both(o): return [o, copy(o, True)]


def box(lo, hi, m, bevel=0.01, seg=2, rot=None, name="box", taper=None):
    """A bevelled box; `taper` = (x, y) scale of the top against the bottom."""
    lo, hi = np.array(lo, float), np.array(hi, float); c = (lo + hi) / 2; h = np.abs(hi - lo) / 2; t = taper or (1, 1)
    v = [((-1 if i in (0, 3, 4, 7) else 1) * h[0] * (t[0] if i > 3 else 1), (-1 if i in (0, 1, 4, 5) else 1) * h[1] * (t[1] if i > 3 else 1), (-1 if i < 4 else 1) * h[2]) for i in range(8)]
    o = obj(name, v, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], m, 0)
    if bevel: apply(o, "BEVEL", width=min(bevel, min(h) * 0.95), segments=seg, limit_method="ANGLE", harden_normals=False)
    place(o, c, rot or (0, 0, 0)); K.shade(o, 40); return o


def soft(lo, hi, m, r=0.05, rot=None, levels=1, name="soft", shape=None):
    """A cushion: a box with rounded edges through subdivision; `shape(p in -1..1) -> p` bends it."""
    lo, hi = np.array(lo, float), np.array(hi, float); c = (lo + hi) / 2; h = np.abs(hi - lo) / 2; bm = bmesh.new(); bmesh.ops.create_cube(bm, size=2.0); n = 3
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=n, use_grid_fill=True)
    for v in bm.verts:
        p = np.array(v.co)
        for i in range(3):                                                                          # pull the loops to the edges so the rounding stays `r`
            a = abs(p[i]); k = 1 - min(r / max(h[i], 1e-4), 0.75)
            if 0.45 < a < 0.95: p[i] = math.copysign(k, p[i])
        if shape: p = np.array(shape(p))
        v.co = p * h
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.materials.append(mat(m)); apply(o, "SUBSURF", levels=levels, render_levels=levels); place(o, c, rot or (0, 0, 0)); K.shade(o, 60); return o


def cyl(p0, p1, r, m, n=24, bevel=0.0, r1=None, name="cyl"):
    """A round bar from p0 to p1."""
    p0, p1 = np.array(p0, float), np.array(p1, float); d = p1 - p0; L = np.linalg.norm(d); d = d / L; a = np.cross(d, [0, 0, 1.0]) if abs(d[2]) < 0.9 else np.cross(d, [1.0, 0, 0]); a /= np.linalg.norm(a); b = np.cross(d, a); r1 = r if r1 is None else r1
    rings = [(0, r), (L, r1)] if not bevel else [(0, r - bevel), (bevel, r), (L - bevel, r1), (L, r1 - bevel)]; v, f = [], []
    for t, q in rings: v += [p0 + d * t + (a * math.cos(2 * math.pi * i / n) + b * math.sin(2 * math.pi * i / n)) * q for i in range(n)]
    for k in range(len(rings) - 1): f += [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for i in range(n)]
    f += [tuple(range(n))[::-1], tuple((len(rings) - 1) * n + i for i in range(n))]; return obj(name, v, f, m)


def smooth_path(pts, per=8, closed=False):
    """A Catmull-Rom line through the points."""
    P = [np.array(p, float) for p in pts]; n = len(P); out = []
    for i in range(n if closed else n - 1):
        a, b, c, d = (P[(i - 1) % n], P[i], P[(i + 1) % n], P[(i + 2) % n]) if closed else (P[max(i - 1, 0)], P[i], P[i + 1], P[min(i + 2, n - 1)])
        for k in range(per): t = k / per; out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    if not closed: out.append(P[-1])
    return out


def tube(path, r, m, n=10, closed=False, name="tube", flat=1.0, up=(0, 0, 1)):
    """A round (or flattened) bar along a path."""
    P = np.array(path, float); N = len(P); v, f = [], []; ref = np.array(up, float); pa = None
    for i in range(N):
        t = P[(i + 1) % N] - P[i - 1] if closed else P[min(i + 1, N - 1)] - P[max(i - 1, 0)]; t = t / np.linalg.norm(t); a = np.cross(ref, t)
        if np.linalg.norm(a) < 0.15: a = pa if pa is not None else np.cross([1.0, 0.2, 0], t)
        a = a / np.linalg.norm(a); pa = a; b = np.cross(t, a); q = r[i] if hasattr(r, "__len__") else r; v += [P[i] + (a * math.cos(2 * math.pi * k / n) + b * flat * math.sin(2 * math.pi * k / n)) * q for k in range(n)]
    for i in range(N if closed else N - 1): j = (i + 1) % N; f += [(i * n + k, i * n + (k + 1) % n, j * n + (k + 1) % n, j * n + k) for k in range(n)]
    if not closed: f += [tuple(range(n))[::-1], tuple((N - 1) * n + k for k in range(n))]
    return obj(name, v, f, m, 50)


def lathe(profile, m, n=48, axis="x", name="lathe", closed=True):
    """Turns a profile of (along the axis, radius) round the axis."""
    v, f = [], []; k = len(profile)
    for i in range(n): a = 2 * math.pi * i / n; v += [(t, r * math.cos(a), r * math.sin(a)) for t, r in profile]
    for i in range(n):
        j = (i + 1) % n
        for q in range(k if closed else k - 1): w = (q + 1) % k; f.append((i * k + q, j * k + q, j * k + w, i * k + w))
    o = obj(name, v, f, m, 35)
    if axis == "y": o.data.transform(Matrix.Rotation(math.radians(90), 4, "Z"))
    if axis == "z": o.data.transform(Matrix.Rotation(math.radians(90), 4, "Y"))
    return o


def round_poly(pts, r, n=5):
    """A polygon with rounded corners: `r` one radius or one per corner."""
    P = [np.array(p, float) for p in pts]; out = []; N = len(P); R = r if hasattr(r, "__len__") else [r] * N
    for i in range(N):
        a, b, c = P[i - 1], P[i], P[(i + 1) % N]; u, w = (a - b) / np.linalg.norm(a - b), (c - b) / np.linalg.norm(c - b); ang = math.acos(max(-1, min(1, u @ w))); d = min(R[i] / math.tan(ang / 2), 0.48 * np.linalg.norm(a - b), 0.48 * np.linalg.norm(c - b)); p, q = b + u * d, b + w * d
        out += [(1 - t) ** 2 * p + 2 * t * (1 - t) * b + t * t * q for t in np.linspace(0, 1, n + 1)] if R[i] > 1e-6 else [b]
    return out


def prism(outline, axis, t0, t1, m="seal", name="prism", t0_top=None):
    """An outline pushed along an axis: axis x -> outline in (y, z), y -> (x, z), z -> (x, y)."""
    n = len(outline); g = {"x": lambda p, t: (t, p[0], p[1]), "y": lambda p, t: (p[0], t, p[1]), "z": lambda p, t: (p[0], p[1], t)}[axis]
    v = [g(p, t0) for p in outline] + [g(p, t1) for p in outline]; f = [tuple(range(n))[::-1], tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]; return obj(name, v, f, m, 30)


def ring(outline, w, axis, t0, t1, m="seal", name="ring"):
    """A frame along an outline (a window gasket, or the cutter of a door gap): `w` wide, inwards."""
    n = len(outline); P = np.array(outline, float); d1 = P - np.roll(P, 1, 0); d2 = np.roll(P, -1, 0) - P; d1 /= np.maximum(np.linalg.norm(d1, axis=1, keepdims=True), 1e-9); d2 /= np.maximum(np.linalg.norm(d2, axis=1, keepdims=True), 1e-9)
    area = 0.5 * np.sum(P[:, 0] * np.roll(P[:, 1], -1) - np.roll(P[:, 0], -1) * P[:, 1]); nn = np.column_stack([-(d1 + d2)[:, 1], (d1 + d2)[:, 0]]); nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9); Q = P + nn * w * (1 if area > 0 else -1)
    g = {"x": lambda p, t: (t, p[0], p[1]), "y": lambda p, t: (p[0], t, p[1]), "z": lambda p, t: (p[0], p[1], t)}[axis]; v = [g(p, t) for t in (t0, t1) for p in P] + [g(p, t) for t in (t0, t1) for p in Q]; f = []
    for i in range(n): j = (i + 1) % n; f += [(i, j, n + j, n + i), (2 * n + j, 2 * n + i, 3 * n + i, 3 * n + j), (j, i, 2 * n + i, 2 * n + j), (n + i, n + j, 3 * n + j, 3 * n + i)]
    return obj(name, v, f, m, 30)


def cut(o, cutters, op="DIFFERENCE", keep=False):
    """Boolean with every cutter; the cut faces take the cutter's material."""
    for c in cutters if isinstance(cutters, (list, tuple)) else [cutters]:
        names = [x.name for x in o.data.materials]
        for x in c.data.materials:
            if x.name not in names: o.data.materials.append(x); names.append(x.name)
        apply(o, "BOOLEAN", object=c, operation=op, solver="EXACT", material_mode="TRANSFER")
        if not keep: bpy.data.objects.remove(c, do_unlink=True)
    return o


def slices(rows, m, name="shell"):
    """A solid from loops of the same number of points stacked on one another."""
    n = len(rows[0]); v = [p for r in rows for p in r]; f = [tuple(range(n))[::-1], tuple((len(rows) - 1) * n + i for i in range(n))]
    for k in range(len(rows) - 1): f += [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for i in range(n)]
    return obj(name, v, f, m, 40)


def text(t, m, size, loc, rot, depth=0.004, font=None, align="CENTER"):
    c = bpy.data.curves.new("t", "FONT"); c.body = t; c.size = size; c.extrude = depth / 2; c.align_x = align; c.align_y = "CENTER"; c.resolution_u = 2
    if font: c.font = bpy.data.fonts.load(str(font), check_existing=True)
    o = bpy.data.objects.new("t", c); bpy.context.scene.collection.objects.link(o); dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); bpy.data.objects.remove(o, do_unlink=True)
    r = bpy.data.objects.new("text", me); bpy.context.scene.collection.objects.link(r); me.materials.clear(); me.materials.append(mat(m)); place(r, loc, rot); K.shade(r, 30); return r


def fine(o, size=0.35):
    """Splits long triangles: the baked shadow lives in the vertices, so a big flat panel needs some in its middle."""
    bm = bmesh.new(); bm.from_mesh(o.data)
    for _ in range(5):
        e = [x for x in bm.edges if x.calc_length() > size and any(f.calc_area() > size * size * 0.12 for f in x.link_faces)]
        if not e: break
        bmesh.ops.triangulate(bm, faces=list({f for x in e for f in x.link_faces if len(f.verts) > 3})); e = [x for x in bm.edges if x.calc_length() > size and any(f.calc_area() > size * size * 0.12 for f in x.link_faces)]; bmesh.ops.subdivide_edges(bm, edges=e, cuts=1)
    bm.to_mesh(o.data); bm.free()


def painted(objs):
    """Turns material names into the vertex look; call once per object when it is finished."""
    out = []
    for o in objs:
        if o is None: continue
        fine(o)
        K.paint_object(o, [SURF[x.name] for x in o.data.materials]); out.append(o)
    return out


# ------------------------------------------------------------------------------------------------ parts every vehicle has
def tyre(r, w, rim, tread="road", n=56):
    """A tyre with a rounded shoulder, side wall steps and tread: `tread` road (grooves round it) or truck (grooves and cross cuts)."""
    h = w / 2; P = [(-h * 0.80, rim), (-h * 0.98, rim + 0.012), (-h * 1.04, rim + (r - rim) * 0.42), (-h * 1.02, r - (r - rim) * 0.32), (-h * 0.97, r - 0.018), (-h * 0.86, r - 0.004)]
    g = [-0.52, 0.0, 0.52] if tread == "truck" else [-0.45, -0.15, 0.15, 0.45]; gw, gd = (0.010, 0.013) if tread == "truck" else (0.006, 0.007)
    for x in g: P += [(x * h - gw, r), (x * h - gw * 0.7, r - gd), (x * h + gw * 0.7, r - gd), (x * h + gw, r)]
    P += [(-a, b) for a, b in P[5::-1]]; o = lathe(P, "rubber", n, name="tyre", closed=False)
    if tread == "truck":                                                                            # blocks: every second cell of the shoulder ribs sits a little lower
        me = o.data; k = len(P)
        for i in range(0, n, 2):
            for q in (5, 6, k - 7, k - 6): v = me.vertices[i * k + q]; c = Vector((v.co.x, v.co.y, v.co.z)); l = math.hypot(c.y, c.z); v.co = (c.x, c.y * (l - 0.007) / l, c.z * (l - 0.007) / l)
        K.shade(o, 30)
    return o


def truck_wheel(r, w, out=1, dual=False, rim=0.285, face="rim_white", front=False):
    """A steel truck wheel standing at the origin, its outer side towards +X (out=1): dished disc, hand holes, nuts, hub. A front wheel bulges out, a rear pair sinks in."""
    parts = [tyre(r, w, rim, "truck")]; h = w / 2
    parts.append(lathe([(-h * 0.8, rim), (-h * 0.86, rim + 0.016), (-h * 0.7, rim - 0.006), (-h * 0.3, rim - 0.035), (h * 0.3, rim - 0.035), (h * 0.7, rim - 0.006), (h * 0.86, rim + 0.016), (h * 0.8, rim), (h * 0.66, rim - 0.018), (h * 0.3, rim - 0.048), (-h * 0.3, rim - 0.048), (-h * 0.66, rim - 0.018)], face, 48))
    d = h * 0.55 if front else -h * 0.25; R = rim - 0.04
    disc = lathe([(d - 0.10 if front else d + 0.09, R), (d - 0.02 if front else d + 0.05, R * 0.86), (d, R * 0.72), (d, 0.0), (d - 0.012, 0.0), (d - 0.012, R * 0.70), (d - 0.034 if front else d + 0.036, R * 0.85), (d - 0.112 if front else d + 0.078, R)], face, 48, closed=True)
    cut(disc, [cyl((-0.4, R * 0.80 * math.cos(a), R * 0.80 * math.sin(a)), (0.4, R * 0.80 * math.cos(a), R * 0.80 * math.sin(a)), 0.026, "rim_dark", 12) for a in [2 * math.pi * i / 8 for i in range(8)]]); K.shade(disc, 35); parts.append(disc)
    hb = 0.105; hl = 0.055 if front else 0.13; parts.append(lathe([(d, hb), (d + hl * 0.8, hb * 0.94), (d + hl, hb * 0.78), (d + hl, 0.0)], "steel" if front else "frame", 28, closed=False)); parts.append(lathe([(d + hl - 0.001, hb * 0.45), (d + hl + 0.012, hb * 0.40), (d + hl + 0.012, 0.0)], "frame", 20, closed=False))
    for i in range(10): a = 2 * math.pi * (i + 0.5) / 10; y, z = 0.150 * math.cos(a), 0.150 * math.sin(a); parts.append(cyl((d - 0.002, y, z), (d + 0.030, y, z), 0.0135, "steel", 6))
    if dual:                                                                                        # the inner tyre of the pair
        off = -(w + 0.055); t = tyre(r, w, rim, "road", 36); place(t, (off, 0, 0)); parts.append(t); parts.append(place(lathe([(-h * 0.8, rim), (h * 0.8, rim), (h * 0.8, rim - 0.04), (-h * 0.8, rim - 0.04)], face, 32), (off, 0, 0)))
    if out < 0: [place(p, scale=(-1, 1, 1)) for p in parts]
    return parts


def car_wheel(r, w, rim, out=1, spokes=5, face="alloy", twin=True, back="rim_dark"):
    """An alloy wheel, outer side towards +X."""
    h = w / 2; parts = [tyre(r, w, rim, "road")]; parts.append(lathe([(-h * 0.8, rim + 0.004), (-h * 0.7, rim - 0.012), (h * 0.72, rim - 0.012), (h * 0.84, rim + 0.010), (h * 0.88, rim + 0.004), (h * 0.80, rim - 0.018), (h * 0.60, rim - 0.024), (-h * 0.6, rim - 0.022)], face, 56)); f = h * 0.62
    for i in range(spokes):
        a0 = 2 * math.pi * i / spokes
        for sd in ((-1, 1) if twin else (0,)):
            pts = []
            for t in np.linspace(0, 1, 6): rr = 0.045 + (rim - 0.014 - 0.045) * t; a = a0 + sd * (0.10 + 0.10 * t); pts.append((f - 0.034 * math.sin(math.pi * min(t * 1.1, 1)) - 0.012 * (1 - t) + 0.006 * t, rr * math.cos(a), rr * math.sin(a), 0.017 - 0.004 * t + (0 if twin else 0.010)))
            v, fc = [], []
            for x, y, z, hw in pts:
                l = math.hypot(y, z); ty, tz = -z / l, y / l; v += [(x, y + ty * hw, z + tz * hw), (x + 0.006, y + ty * hw * 0.5, z + tz * hw * 0.5), (x + 0.006, y - ty * hw * 0.5, z - tz * hw * 0.5), (x, y - ty * hw, z - tz * hw), (x - 0.03, y - ty * hw * 0.7, z - tz * hw * 0.7), (x - 0.03, y + ty * hw * 0.7, z + tz * hw * 0.7)]
            for q in range(5): fc += [(q * 6 + k, q * 6 + (k + 1) % 6, q * 6 + 6 + (k + 1) % 6, q * 6 + 6 + k) for k in range(6)]
            fc += [tuple(range(6)), tuple(30 + k for k in range(6))]; parts.append(obj("spoke", v, fc, face, 32))
    parts.append(lathe([(f - 0.05, 0.062), (f - 0.004, 0.060), (f + 0.002, 0.052), (f + 0.002, 0.030), (f + 0.008, 0.028), (f + 0.008, 0.0)], face, 28, closed=False))
    for i in range(5): a = 2 * math.pi * (i + 0.5) / 5; parts.append(cyl((f - 0.01, 0.043 * math.cos(a), 0.043 * math.sin(a)), (f + 0.004, 0.043 * math.cos(a), 0.043 * math.sin(a)), 0.0065, "steel", 6))
    parts.append(lathe([(f - 0.10, rim * 0.78), (f - 0.085, rim * 0.78), (f - 0.085, 0.05), (f - 0.10, 0.05)], "disc", 40)); parts.append(lathe([(-h * 0.5, rim - 0.02), (-h * 0.5, 0.0)], back, 24, closed=False))
    if out < 0: [place(p, scale=(-1, 1, 1)) for p in parts]
    return parts


def steering(centre, tilt, r, m="dash", spoke="plastic", accent=None, tube_r=0.0155, spokes=((-1, 0.10), (1, 0.10), (0, -1)), pad=0.075, flat_bottom=False):
    """A steering wheel: rim, spokes, padded boss, column. `tilt` degrees: 0 upright facing the driver, 90 flat like a table. Returns (rim object, the rest)."""
    n = 56; path = []
    for i in range(n): a = 2 * math.pi * i / n; x, z = r * math.cos(a), r * math.sin(a); z = max(z, -r * 0.80) if flat_bottom else z; path.append((x, 0, z))
    rim = tube(path, tube_r, m, 12, True, "rim", up=(0, 1, 0)); rest = []
    if accent:
        for a0, a1 in ((60, 120),): rest.append(tube([(r * math.cos(math.radians(a)), 0, r * math.sin(math.radians(a))) for a in np.linspace(a0, a1, 14)], tube_r * 1.04, accent, 12, name="inlay", up=(0, 1, 0)))
    rest.append(soft((-pad * 1.25, -0.035, -pad), (pad * 1.25, 0.012, pad * 0.85), m, 0.03, name="pad"))
    for sx, sz in spokes:
        d = np.array([sx, 0, sz], float); d /= np.linalg.norm(d); a = np.array([d[2], 0, -d[0]]); p, q = d * pad * 0.8, d * (r - 0.004)
        for off in ((-0.016, 0.016) if sx else (-0.02, 0.02)): rest.append(tube([p + a * off * 1.3 + [0, -0.012, 0], (p + q) / 2 + a * off + [0, -0.008, 0], q + a * off * 0.8], 0.0075, spoke, 8, flat=0.7))
    column = [cyl((0, -0.03, 0), (0, -0.34, 0), 0.036, "plastic", 20, 0.006), soft((-0.06, -0.20, -0.055), (0.06, -0.06, 0.05), "plastic", 0.03)]
    M = Matrix.Translation(Vector(centre)) @ Matrix.Rotation(math.radians(tilt), 4, "X")
    for o in [rim] + rest + column: o.data.transform(M)
    return rim, rest, column


def seat(centre, w=0.52, back=0.66, recline=12, m="seat", mid="seat_cloth", trim=None, head=True, base=0.30, depth=0.50, side=0.55):
    """A seat facing the front, `centre` = the middle of the cushion's top at the back rest."""
    c = np.array(centre, float); out = []; h = w / 2
    def cushion(p): x, y, z = p; b = max(0, abs(x) - side) / (1 - side); return (x, y, z + (0.45 * b * b if z > 0 else 0) - (0.10 * (1 + y) * 0 if z > 0 else 0))
    out.append(soft((c[0] - h, c[1] - depth, c[2] - 0.14), (c[0] + h, c[1] + 0.03, c[2]), m, 0.05, (4, 0, 0), shape=cushion)); out.append(soft((c[0] - h * side, c[1] - depth * 0.93, c[2] - 0.05), (c[0] + h * side, c[1] - 0.02, c[2] + 0.012), mid, 0.03, (4, 0, 0)))
    def rest(p): x, y, z = p; b = max(0, abs(x) - side) / (1 - side); t = (1 + z) / 2; return (x * (1 - 0.14 * t * t), y - (0.7 * b * b * (1 - 0.6 * t) if y < 0 else 0) + 0.15 * math.sin(t * math.pi) * (-1 if y < 0 else 0), z)
    bk = [soft((-h, -0.06, 0.0), (h, 0.075, back), m, 0.05, shape=rest), soft((-h * side, -0.078, 0.05), (h * side, 0.0, back * 0.88), mid, 0.03, shape=rest)]
    if trim: bk.append(tube([(-h * 0.62, -0.075, 0.08), (-h * 0.58, -0.09, back * 0.5), (-h * 0.50, -0.07, back * 0.88)], 0.006, trim, 6)); bk.append(copy(bk[-1], True))
    if head: bk += [soft((-0.135, -0.075, back + 0.03), (0.135, 0.045, back + 0.22), m, 0.05), cyl((-0.06, 0, back - 0.05), (-0.06, 0, back + 0.08), 0.007, "chrome", 8), cyl((0.06, 0, back - 0.05), (0.06, 0, back + 0.08), 0.007, "chrome", 8)]
    for o in bk: place(o, (0, 0, 0), (-recline, 0, 0)); place(o, (c[0], c[1] + 0.02, c[2] - 0.02))
    out += bk; out.append(box((c[0] - h * 0.8, c[1] - depth * 0.85, c[2] - base), (c[0] + h * 0.8, c[1] - 0.05, c[2] - 0.12), "plastic", 0.02)); return out


def leaf_spring(x, y, z, length=1.3): return [tube([(x, y - length / 2 * k, z + 0.10 * (1 - (i % 2) * 0) - 0.02 * i), (x, y, z - 0.02 * i), (x, y + length / 2 * k, z + 0.10 - 0.02 * i)] if False else smooth_path([(x, y - length / 2 * k, z + 0.10 * k - 0.016 * i), (x, y, z - 0.016 * i), (x, y + length / 2 * k, z + 0.10 * k - 0.016 * i)], 5), 0.012, "frame", 6, flat=0.55) for i, k in enumerate((1.0, 0.8, 0.6, 0.4))]


def uv_ball(c, r, m, n=8):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=n, v_segments=max(4, n // 2 + 1), radius=r); me = bpy.data.meshes.new("ball"); bm.to_mesh(me); bm.free(); o = bpy.data.objects.new("ball", me); bpy.context.scene.collection.objects.link(o); me.materials.append(mat(m)); place(o, c); K.shade(o, 80); return o


def outside_only(o, centre):
    """Keeps the faces of a glass shell that look away from `centre`: from inside a window is not drawn, so the road stays sharp."""
    bm = bmesh.new(); bm.from_mesh(o.data); c = Vector(centre); bmesh.ops.delete(bm, geom=[f for f in bm.faces if abs(f.normal.dot((f.calc_center_median() - c).normalized())) < 0.25 or f.normal.dot(f.calc_center_median() - c) < 0], context="FACES"); bm.to_mesh(o.data); bm.free(); return o


class Hull:
    """A one-box body (bus, van) given by its outline at a few heights: how far the front and the back reach, how wide it is. Everything on its skin is laid on with the same numbers."""
    def __init__(self, z, front, back, wide, crown=0.05, rf=0.22, rb=0.12): self.z, self.f, self.b, self.w, self.crown, self.rf, self.rb = z, front, back, wide, crown, rf, rb
    def at(self, z, c): return float(np.interp(z, self.z, c))
    def front(self, x, z): w = self.at(z, self.w); return self.at(z, self.f) - self.crown * (1 - min(abs(x) / w, 1) ** 2)
    def back(self, x, z): w = self.at(z, self.w); return self.at(z, self.b) + self.crown * 0.5 * (1 - min(abs(x) / w, 1) ** 2)
    def side(self, z): return self.at(z, self.w)

    def loop(self, z, inset=0.0):
        w, f, b = self.at(z, self.w) - inset, self.at(z, self.f) + inset, self.at(z, self.b) - inset; rf, rb = min(self.rf, w * 0.9), min(self.rb, w * 0.9)
        p = round_poly([(-w, f), (w, f), (w, b), (-w, b)], [rf, rf, rb, rb], 7); L = lambda a, c, n: [np.array(a) + (np.array(c) - np.array(a)) * t for t in np.linspace(0, 1, n)[1:-1]]
        q = p[:8] + L(p[7], p[8], 11) + p[8:16] + L(p[15], p[16], 12) + p[16:24] + L(p[23], p[24], 9) + p[24:] + L(p[31], p[0], 12); out = []
        for x, y in q: out.append((x, y - self.crown * (1 - (x / w) ** 2) * max(0.0, 1 - (y - f) / rf) + self.crown * 0.5 * (1 - (x / w) ** 2) * max(0.0, 1 - (b - y) / rb), z))
        return out

    def solid(self, inset=0.0, z0=None, z1=None, m="paint", step=0.10):
        lo, hi = self.z[0] if z0 is None else z0, self.z[-1] if z1 is None else z1; zs = [z for z in np.unique(np.concatenate([self.z, np.arange(lo, hi, step)])) if lo + 1e-3 < z < hi - 1e-3]; return slices([self.loop(z, inset) for z in [lo] + zs + [hi]], m)

    def band(self, z0, z1, off, m, n=3, keep=None):
        """A stripe round the body, `off` in front of the skin; `keep(x, y)` leaves parts out (doors, arches)."""
        R = [self.loop(z, -off) for z in np.linspace(z0, z1, n)]; k = len(R[0]); v = [p for r in R for p in r]; f = [(j * k + i, j * k + (i + 1) % k, (j + 1) * k + (i + 1) % k, (j + 1) * k + i) for j in range(n - 1) for i in range(k)]
        if keep: f = [q for q in f if keep(*np.mean([v[i][:2] for i in q], 0))]
        return obj("band", v, f, m, 40)

    def on_front(self, o, off=0.0): [setattr(v.co, "y", self.front(v.co.x, v.co.z) - off + v.co.y) for v in o.data.vertices]; K.shade(o, 34); return o
    def on_back(self, o, off=0.0): [setattr(v.co, "y", self.back(v.co.x, v.co.z) + off + v.co.y) for v in o.data.vertices]; K.shade(o, 34); return o
    def on_side(self, o, sg=1, off=0.0):
        """`o` was made near x = 0 (outwards +x)."""
        [setattr(v.co, "x", self.side(v.co.z) + off + v.co.x) for v in o.data.vertices]
        if sg < 0: place(o, scale=(-1, 1, 1))
        K.shade(o, 34); return o


def grid_panel(x0, x1, z0, z1, t, m, r=0.0, nx=12, nz=6, axis="y"):
    """A flat panel with enough points to be bent onto a skin (Hull.on_front, on_back, on_side): thickness from 0 to t."""
    v = [((x0 + (x1 - x0) * i / nx), k * t, z0 + (z1 - z0) * j / nz) for k in (0, 1) for j in range(nz + 1) for i in range(nx + 1)]; n = nx + 1; m0 = n * (nz + 1); f = []
    for j in range(nz):
        for i in range(nx): a = j * n + i; f += [(a, a + 1, a + n + 1, a + n), (m0 + a, m0 + a + n, m0 + a + n + 1, m0 + a + 1)]
    e = list(range(n)) + [j * n + nx for j in range(1, nz + 1)] + [nz * n + i for i in range(nx - 1, -1, -1)] + [j * n for j in range(nz - 1, 0, -1)]
    for a, b in zip(e, e[1:] + e[:1]): f.append((a, m0 + a, m0 + b, b))
    if axis == "x": v = [(p[1], p[0], p[2]) for p in v]
    return obj("panel", v, f, m, 0)


def binnacle(x0, y, z, m, back=0.32):
    """The hood over the dials and the dial face, `y` its edge towards the driver, `z` the middle of the dials."""
    hood = soft((x0 - 0.27, y - back, z - 0.045), (x0 + 0.27, y, z + 0.150), m, 0.05, (6, 0, 0), shape=lambda p: (p[0] * (1 - 0.10 * (p[2] + 1) / 2), p[1], p[2] - 0.35 * p[0] ** 2 * (1 if p[2] > 0 else 0)))
    cut(hood, prism(round_poly([(x0 - 0.225, z - 0.09), (x0 + 0.225, z - 0.09), (x0 + 0.205, z + 0.090), (x0 - 0.205, z + 0.090)], 0.045), "y", y - 0.080, y + 0.13, "gloss_black")); K.shade(hood, 40)
    s = obj("screen", [(x0 - 0.205, y - 0.040, z - 0.080), (x0 + 0.205, y - 0.040, z - 0.080), (x0 + 0.205, y - 0.073, z + 0.074), (x0 - 0.205, y - 0.073, z + 0.074)], [(0, 1, 2, 3)], "screen", 0); apply(s, "SUBSURF", subdivision_type="SIMPLE", levels=2); return hood, s


EYE = [0.4, 0.0, 1.2]                                                                              # where the driver's eyes are (build.py sets it), so that the mirrors can be aimed


def mirror_glass(at, w, h, side=0, r=0.02, bend=1.1, frame="gloss_black", t=0.012):
    """A mirror turned the way a driver would turn it: from EYE it shows the road behind, a little outwards for a `side` mirror (+1 left, -1 right); slightly domed. Answers its frame and its glass."""
    at = Vector(at); n = ((Vector(EYE) - at).normalized() + Vector((side * 0.20, 1.0, -0.03)).normalized()).normalized(); x = Vector((0, 0, 1)).cross(n).normalized() * -1; z = n.cross(x) * -1
    if z.z < 0: z = -z
    M = Matrix((x, n, z)).transposed().to_4x4(); M.translation = at; ol = round_poly([(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)], r, 5); k = len(ol); v = [(0.0, 0.0012, 0.0)]; f = []; R = (0.25, 0.5, 0.75, 0.95)
    for q in R: v += [(a * q, 0.0012 - ((a * q) ** 2 + (b * q) ** 2) / (2 * bend), b * q) for a, b in ol]
    f = [(0, 1 + i, 1 + (i + 1) % k) for i in range(k)] + [(1 + j * k + i, 1 + (j + 1) * k + i, 1 + (j + 1) * k + (i + 1) % k, 1 + j * k + (i + 1) % k) for j in range(len(R) - 1) for i in range(k)]
    g = obj("mirror", v, f, "mirror", 80); fr = prism(ol, "y", -t, -((w / 2) ** 2 + (h / 2) ** 2) / (2 * bend) * 0.86, frame)
    for o in (g, fr): o.data.transform(M)
    if sum((p.normal.dot(n) for p in g.data.polygons)) < 0: g.data.flip_normals()
    K.shade(g, 80); return [fr, g]


def tablet(at, w=0.27, tilt=10.0, yaw=8.0, edge="chrome", stand=None, frame="gloss_black"):
    """The cabin's screen: a thin sheet of black glass, always 16:10, with the surface the game draws on. `at` its middle, `w` the width of the picture, `tilt` leaning back, `yaw` turned to the driver (degrees).
    Answers (the frame's parts, the surface). The surface has exact picture places: u to the driver's right, v up."""
    h = w / 1.6; m = 0.007; o = round_poly([(-w / 2 - m, -h / 2 - m), (w / 2 + m, -h / 2 - m), (w / 2 + m, h / 2 + m), (-w / 2 - m, h / 2 + m)], 0.014, 6); rot = (tilt, 0, -yaw)
    b = [prism(o, "y", -0.0075, 0.0, frame)]; b.append(tube([(x, -0.0040, z) for x, z in o], 0.0022, edge, 6, True, up=(0, 1, 0)))
    for q in b: place(q, at, rot)
    if stand: b.append(tube(smooth_path([tuple(at[i] + (0, -0.012, 0)[i] for i in range(3)), tuple((at[i] + stand[i]) / 2 + (0, -0.012, 0)[i] for i in range(3)), tuple(stand)], 5), 0.013, "black", 10, flat=0.6, up=(0, 1, 0)))
    v = [(-w / 2, 0.0012, -h / 2), (w / 2, 0.0012, -h / 2), (w / 2, 0.0012, h / 2), (-w / 2, 0.0012, h / 2)]; d = obj("display", v, [(0, 1, 2, 3)], "screen", 0); uv = d.data.uv_layers.new(name="UVMap")
    for l in d.data.loops: x, _, z = d.data.vertices[l.vertex_index].co; uv.data[l.index].uv = (0.5 - x / w, 0.5 + z / h)
    place(d, at, rot); return b, d
