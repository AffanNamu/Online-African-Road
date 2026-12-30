"""The shared half of the vehicle kit: every opaque surface of a vehicle becomes ONE mesh whose look travels in its vertices (colour, baked occlusion, metal, smoothness, paint mask, surface kind),
so a whole car is a handful of draw calls on a phone and needs no texture atlas. Blender axes: metres, front at -Y, up +Z, ground at z = 0 (the game's rule for every asset).

A corner carries  col = (r, g, b in sRGB 0..1, occlusion)   and   par = (metallic, smoothness, paint mask, surface kind).
Paint mask: 0 the surface's own colour, 1/3 main paint, 2/3 second paint, 1 interior accent. Surface kind: 0 plain, 0.25 leather, 0.5 cloth or carpet, 0.75 tyre rubber, 1 clear-coated paint."""
from __future__ import annotations
import math, re
import bpy, numpy as np
from mathutils import Matrix, Vector

PAINT1, PAINT2, ACCENT = 1 / 3, 2 / 3, 1.0
PLAIN, LEATHER, CLOTH, RUBBER, COAT = 0.0, 0.25, 0.5, 0.75, 1.0


def srgb(c):
    """Linear to sRGB (the game shades in the gamma colour space, so colours are stored display-referred)."""
    return [12.92 * x if x <= 0.0031308 else 1.055 * max(x, 0.0) ** (1 / 2.4) - 0.055 for x in c[:3]]


def surf(rgb, metal=0.0, smooth=0.5, mask=0.0, kind=PLAIN):
    """A surface description: colour in sRGB."""
    return dict(rgb=tuple(rgb), metal=float(metal), smooth=float(smooth), mask=float(mask), kind=float(kind))


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def tris_of(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def paint_object(o, surfaces):
    """Writes the corner attributes from a surface per material slot (a list, or one surface for all)."""
    me = o.data; n = len(me.loops); col = np.ones((n, 4), np.float32); par = np.zeros((n, 4), np.float32)
    if isinstance(surfaces, dict): surfaces = [surfaces]
    ls = np.zeros(len(me.polygons), np.int32); lt = np.zeros(len(me.polygons), np.int32); mi = np.zeros(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_start", ls); me.polygons.foreach_get("loop_total", lt); me.polygons.foreach_get("material_index", mi)
    slot = np.repeat(mi, lt); order = np.concatenate([np.arange(a, a + b) for a, b in zip(ls, lt)]) if len(ls) else np.zeros(0, int)
    for k, s in enumerate(surfaces):
        m = order[slot == k]; col[m, :3] = s["rgb"]; par[m] = (s["metal"], s["smooth"], s["mask"], s["kind"])
    for name, data in (("col", col), ("par", par)):
        if name in me.color_attributes: me.color_attributes.remove(me.color_attributes[name])
        me.color_attributes.new(name, "FLOAT_COLOR", "CORNER").data.foreach_set("color", data.ravel())
    if not me.uv_layers: me.uv_layers.new(name="UVMap")
    me.uv_layers.active.name = "UVMap"


def join(objs, name):
    """Joins painted objects into one with a single material slot and applied transforms."""
    objs = [o for o in objs if o is not None and len(o.data.polygons)]
    if not objs: return None
    for o in objs:
        if o.data.users > 1: o.data = o.data.copy()
        for u in list(o.data.uv_layers)[1:]: o.data.uv_layers.remove(u)
        mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = Matrix.Identity(4)
        flip = mw.determinant() < 0; o.data.transform(mw)
        if flip: o.data.flip_normals()
        o.data.materials.clear(); o.data.polygons.foreach_set("material_index", np.zeros(len(o.data.polygons), np.int32))
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.hide_set(False); o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name; o.data.name = name; return o


def laid_on(o, out):
    """Marks lettering and thin panels that lie on a bigger surface, with the way they face: in the coarser levels they keep their shape longer and stand a little further off, because the surface under them wanders
    by a centimetre or two there and would break through them in patches."""
    at = o.data.attributes.new("laid_on", "FLOAT_VECTOR", "POINT"); at.data.foreach_set("vector", np.tile(np.array(out, np.float32), len(o.data.vertices))); return o


def apart(o):
    """The marked parts of `o` as an object of their own (None when it has none); `o` keeps the rest."""
    at = o.data.attributes.get("laid_on")
    if at is None: return None
    import bmesh
    n = len(o.data.vertices); v = np.empty(n * 3, np.float32); at.data.foreach_get("vector", v); on = np.abs(v.reshape(-1, 3)).sum(1) > 0.5
    if not on.any() or on.all(): return None
    c = o.copy(); c.data = o.data.copy(); bpy.context.scene.collection.objects.link(c)
    for q, gone in ((o, on), (c, ~on)): bm = bmesh.new(); bm.from_mesh(q.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.verts[i] for i in np.flatnonzero(gone)], context="VERTS"); bm.to_mesh(q.data); bm.free()
    return c


def decimate(o, ratio, weld=True, keep_edges=False, inward=0.0, normals=True):
    """Collapses to `ratio` of the triangles in place (UVs and corner attributes are interpolated, sharp edges are kept by the normals of the source)."""
    if ratio >= 0.999: return
    top = apart(o)
    if top is not None:
        decimate(o, ratio, weld, keep_edges, inward, normals); at = top.data.attributes["laid_on"]; n = len(top.data.vertices); v = np.empty(n * 3, np.float32); at.data.foreach_get("vector", v); co = np.empty(n * 3, np.float32); top.data.vertices.foreach_get("co", co)
        top.data.vertices.foreach_set("co", co + v * (0.010 if ratio > 0.2 else 0.022 if ratio > 0.08 else 0.045)); top.data.attributes.remove(at); decimate(top, min(1.0, ratio * 1.7 if ratio > 0.2 else 0.45 if ratio > 0.08 else ratio * 2.0), weld, keep_edges, 0.0, normals)
        for q in (o, top): q.select_set(False)
        bpy.ops.object.select_all(action="DESELECT"); o.hide_set(False); top.select_set(True); o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.join(); return
    bpy.context.view_layer.objects.active = o
    if weld:
        w = o.modifiers.new("w", "WELD"); w.merge_threshold = 1e-5; bpy.ops.object.modifier_apply(modifier="w")
    if inward > 0.0: tuck(o, inward)
    if keep_edges:                                                                                  # panel gaps and cut lines keep their exact shape: only the inside of a surface gives up triangles
        import bmesh
        bm = bmesh.new(); bm.from_mesh(o.data); inner = [v.index for v in bm.verts if not v.is_boundary]; share = len(inner) / max(len(bm.verts), 1); bm.free()
        g = o.vertex_groups.new(name="_in"); g.add(inner, 1.0, "REPLACE")
        if share < 0.35: o.vertex_groups.remove(g); g = None
    else: g = None
    src = o.copy(); src.data = o.data.copy(); bpy.context.scene.collection.objects.link(src)        # the light keeps the smooth shape of the source: its normals are carried over below
    m = o.modifiers.new("d", "DECIMATE"); m.ratio = ratio; m.use_collapse_triangulate = True
    if g: m.vertex_group = g.name; m.vertex_group_factor = 1.0
    bpy.ops.object.modifier_apply(modifier="d")
    if g: o.vertex_groups.remove(o.vertex_groups["_in"])
    if ratio >= 0.1 and normals:
        t = o.modifiers.new("n", "DATA_TRANSFER"); t.object = src; t.use_loop_data = True; t.data_types_loops = {"CUSTOM_NORMAL"}; t.loop_mapping = "NEAREST_POLYNOR"; bpy.ops.object.modifier_apply(modifier="n")
    bpy.data.objects.remove(src, do_unlink=True)


def face_out(o):
    """A panel of paint that came out of the cutting inside out (its faces look into the vehicle, with nothing but open air behind their backs) is turned round. Drawn from both sides it looks right near by, but
    the light on its coarser levels breaks up. Returns how many faces were turned."""
    from mathutils.bvhtree import BVHTree
    me = o.data; mw = o.matrix_world; V = [mw @ v.co for v in me.vertices]; F = [tuple(p.vertices) for p in me.polygons]; tree = BVHTree.FromPolygons(V, F); R = mw.to_3x3(); root = list(range(len(F))); seen = {}
    def find(i):
        while root[i] != i: root[i] = root[root[i]]; i = root[i]
        return i
    for i, f in enumerate(F):                                                                       # faces that share an edge and are wound the same way belong together
        for a, b in zip(f, f[1:] + f[:1]):
            j = seen.get((b, a))
            if j is not None: root[find(i)] = find(j)
            seen[(a, b)] = i
    ys = [v.y for v in V]; zs = [v.z for v in V]; mid = Vector((0.0, 0.0, (min(zs) + max(zs)) / 2)); y0, y1 = min(ys) + 1.0, max(ys) - 1.0; area, wrong = {}, {}
    for p in me.polygons:
        g = find(p.index); area[g] = area.get(g, 0.0) + p.area; c = mw @ p.center; m = (R @ p.normal).normalized(); mid.y = min(max(c.y, y0), y1) if y0 < y1 else c.y
        if m.dot((mid - c).normalized()) > 0.0 and tree.ray_cast(c - m * 0.003, -m, 20.0)[0] is None: wrong[g] = wrong.get(g, 0.0) + p.area
    turn = {g for g, w in wrong.items() if w > 0.6 * area[g] and area[g] > 0.05}; idx = [p.index for p in me.polygons if find(p.index) in turn]
    if idx:
        import bmesh
        bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); bmesh.ops.reverse_faces(bm, faces=[bm.faces[i] for i in idx]); bm.to_mesh(me); bm.free()
        if me.has_custom_normals: me.free_normals_split() if hasattr(me, "free_normals_split") else None
    return len(idx)


def tuck(o, depth, thin=0.09):
    """Before a double skin (body panel and lining, a few centimetres apart) gives up triangles, its inner side moves `depth` further in. Otherwise the coarser lining comes out through the coarser paint in
    patches. A face belongs to the inner side when it looks towards the middle of the vehicle and another skin lies close behind its back; points that also belong to the outside stay. Only shells the size of
    a cab or a body count: a roof rail is thin too."""
    from mathutils.bvhtree import BVHTree
    me = o.data; mw = o.matrix_world; V = [mw @ v.co for v in me.vertices]; tree = BVHTree.FromPolygons(V, [tuple(p.vertices) for p in me.polygons]); n = len(V); inside = np.zeros(n, bool); other = np.zeros(n, bool); push = np.zeros((n, 3)); R = mw.to_3x3()
    ys = [v.y for v in V]; zs = [v.z for v in V]; y0, y1 = min(ys) + 1.0, max(ys) - 1.0; zc = (min(zs) + max(zs)) / 2 + 0.1; y0, y1 = (y0, y1) if y0 < y1 else ((y0 + y1) / 2,) * 2
    root = list(range(n))
    def find(i):
        while root[i] != i: root[i] = root[root[i]]; i = root[i]
        return i
    for e in me.edges: root[find(e.vertices[0])] = find(e.vertices[1])
    lo, hi = {}, {}
    for i, v in enumerate(V): r = find(i); q = np.array(v); lo[r] = np.minimum(lo[r], q) if r in lo else q; hi[r] = np.maximum(hi[r], q) if r in hi else q
    big = {r for r in lo if sorted(hi[r] - lo[r])[1] > 0.8 and min(hi[r] - lo[r]) > 0.3}
    for p in me.polygons:
        if find(p.vertices[0]) not in big: continue
        c = mw @ p.center; m = (R @ p.normal).normalized(); mid = Vector((0.0, min(max(c.y, y0), y1), zc)); idx = list(p.vertices); hit = None
        if m.dot(mid - c) > 0.0: _, q, _, _ = tree.ray_cast(c - m * 0.002, -m, thin); hit = q is not None and q.dot(m) < -0.4
        if hit: inside[idx] = True; push[idx] += np.array(m) * p.area
        elif m.dot((mid - c).normalized()) < -0.3: other[idx] = True
    w = np.nonzero(inside & ~other)[0]; Ri = R.inverted()
    for i in w: d = Vector(push[i]); me.vertices[int(i)].co += Ri @ (d.normalized() * depth) if d.length > 1e-9 else Vector()
    me.update(); return len(w)


def shade(o, angle=38.0):
    """Smooth shading with hard edges above an angle."""
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle), keep_sharp_edges=True)


def _buried(me, s, dark=0.22, rounds=5):
    """A corner that lies inside another piece (a panel behind the steering column) sees no light at all and would draw a dirty star on the open surface round it: it takes the light of the corners beside it."""
    e = np.zeros(len(me.edges) * 2, np.int64); me.edges.foreach_get("vertices", e); e = e.reshape(-1, 2); s = s.copy(); bad = s < dark
    for _ in range(rounds):
        ok = ~bad; a = np.zeros(len(s)); n = np.zeros(len(s))
        for i, j in ((0, 1), (1, 0)): m = ok[e[:, j]]; np.add.at(a, e[m, i], s[e[m, j]]); np.add.at(n, e[m, i], 1)
        fix = bad & (n > 0); s[fix] = a[fix] / n[fix] * 0.92; bad &= ~fix
    co = np.zeros(len(s) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3); e = e[np.linalg.norm(co[e[:, 0]] - co[e[:, 1]], axis=1) < 0.05]      # the light is computed from few rays: neighbours a few centimetres apart share theirs, or a plain panel looks stained
    for _ in range(3):
        a = np.zeros(len(s)); n = np.zeros(len(s)); np.add.at(a, e[:, 0], s[e[:, 1]]); np.add.at(a, e[:, 1], s[e[:, 0]]); np.add.at(n, e.ravel(), 1); s = np.where(n > 0, 0.5 * s + 0.5 * a / np.maximum(n, 1), s)
    return s


def _open_panels(me, vi, ao, big=0.012):
    """On big flat panels a vertex that lies under a rib or a rivet would throw a dark fan across the whole panel: there the shadow is taken from the open neighbours. So it is all
    over painted bodywork: a joint or a trim strip must not smudge the paint beside it."""
    nv = len(ao); area = np.zeros(len(me.polygons), np.float32); me.polygons.foreach_get("area", area); lt = np.zeros(len(me.polygons), np.int32); me.polygons.foreach_get("loop_total", lt); a = np.zeros(nv); np.maximum.at(a, vi, np.repeat(area, lt)); on = a > big
    if "par" in me.color_attributes: q = np.zeros(len(me.loops) * 4, np.float32); me.color_attributes["par"].data.foreach_get("color", q); coat = np.zeros(nv, bool); coat[vi[q.reshape(-1, 4)[:, 3] > 0.9]] = True; on = on | (coat & (a > 0.0004))
    e = np.zeros(len(me.edges) * 2, np.int32); me.edges.foreach_get("vertices", e); e = e.reshape(-1, 2); e = e[on[e[:, 0]] & on[e[:, 1]]]; s = ao.copy()
    for _ in range(3): t = s.copy(); np.maximum.at(t, e[:, 0], s[e[:, 1]] * 0.97); np.maximum.at(t, e[:, 1], s[e[:, 0]] * 0.97); s = np.where(on, t, s)
    for _ in range(2):
        n = np.ones(nv); t = s.copy(); np.add.at(t, e[:, 0], s[e[:, 1]]); np.add.at(t, e[:, 1], s[e[:, 0]]); np.add.at(n, e[:, 0], 1); np.add.at(n, e[:, 1], 1); s = np.where(on, t / n, s)
    return s


def bake_ao(objs, hidden=(), samples=48, distance=0.7, floor=True):
    """Ambient occlusion of every object into the alpha of `col`, with everything visible as occluder (glass goes in `hidden`)."""
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.samples = samples; sc.cycles.use_denoising = False
    if sc.world is None: sc.world = bpy.data.worlds.new("w")
    sc.world.light_settings.distance = distance
    for h in hidden: h.hide_render = True
    ground = None
    if floor:
        bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0)); ground = bpy.context.object
    mat = bpy.data.materials.new("ao"); mat.use_nodes = True
    for o in objs:
        o.data.materials.clear(); o.data.materials.append(mat)
        a = o.data.color_attributes.new("ao", "FLOAT_COLOR", "CORNER"); o.data.color_attributes.active_color = a; o.data.color_attributes.render_color_index = list(o.data.color_attributes).index(a)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.bake(type="AO", target="VERTEX_COLORS")
    for o in objs:
        me = o.data; n = len(me.loops); ao = np.zeros(n * 4, np.float32); me.color_attributes["ao"].data.foreach_get("color", ao); ao = ao.reshape(-1, 4)[:, 0]
        vi = np.zeros(n, np.int32); me.loops.foreach_get("vertex_index", vi); nv = len(me.vertices)                               # a vertex shares its occlusion: no seams, less noise
        s = np.bincount(vi, ao, nv) / np.maximum(np.bincount(vi, minlength=nv), 1); s = _buried(me, _open_panels(me, vi, s)); ao = s[vi]
        col = np.zeros(n * 4, np.float32); me.color_attributes["col"].data.foreach_get("color", col); col = col.reshape(-1, 4); col[:, 3] = np.clip(ao, 0.0, 1.0); me.color_attributes["col"].data.foreach_set("color", col.ravel())
        me.color_attributes.remove(me.color_attributes["ao"]); me.materials.clear()
    if ground: bpy.data.objects.remove(ground, do_unlink=True)
    for h in hidden: h.hide_render = False


def buffers(o, origin=(0.0, 0.0, 0.0), keep_uv=False):
    """The object's triangles as arrays in the GAME's axes (x right, y up, z forward), relative to `origin` (Blender axes): pos, nrm, col, par, uv, idx with shared vertices merged."""
    me = o.data; me.calc_loop_triangles(); nt = len(me.loop_triangles); lt = np.zeros(nt * 3, np.int32); me.loop_triangles.foreach_get("loops", lt)
    n = len(me.loops); vi = np.zeros(n, np.int32); me.loops.foreach_get("vertex_index", vi); co = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    nr = np.zeros(n * 3, np.float32); me.corner_normals.foreach_get("vector", nr); nr = nr.reshape(-1, 3)
    col = np.zeros(n * 4, np.float32); me.color_attributes["col"].data.foreach_get("color", col); par = np.zeros(n * 4, np.float32); me.color_attributes["par"].data.foreach_get("color", par)
    uv = np.zeros(n * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", uv)
    mw = np.array(o.matrix_world); p = co[vi] @ mw[:3, :3].T + mw[:3, 3] - np.array(origin); R = np.array(o.matrix_world.to_3x3().normalized()); nr = nr @ R.T
    g = lambda v: np.column_stack([-v[:, 0], v[:, 2], -v[:, 1]])
    P = g(p).astype(np.float32); N = np.clip(np.round(g(nr) * 127), -127, 127).astype(np.int8); C = np.clip(np.round(col.reshape(-1, 4) * 255), 0, 255).astype(np.uint8); Q = np.clip(np.round(par.reshape(-1, 4) * 255), 0, 255).astype(np.uint8)
    U = uv.reshape(-1, 2).astype(np.float32)
    key = np.concatenate([np.round(P * 5000).astype(np.int32), N.astype(np.int32) // 6, C.astype(np.int32) // 4, Q.astype(np.int32) // 4, np.round(U * (256 if keep_uv else 0)).astype(np.int32)], 1)[lt]
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); sel = lt[first]; idx = inv.reshape(-1).astype(np.uint32)
    t = idx.reshape(-1, 3); t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    # vertex order follows first use, which phones' vertex caches like
    order = np.full(len(sel), -1, np.int64); seq = []; k = 0
    for v in t.ravel():
        if order[v] < 0: order[v] = k; k += 1; seq.append(v)
    seq = np.array(seq, np.int64); s = sel[seq]
    return dict(pos=P[s], nrm=N[s], col=C[s], par=Q[s], uv=U[s], idx=order[t].astype(np.uint32).reshape(-1))


def to_game(v):
    return (-float(v[0]), float(v[2]), -float(v[1]))


def match(name, patterns):
    return any(re.fullmatch(p, name or "") for p in patterns)
