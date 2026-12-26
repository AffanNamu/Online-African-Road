"""An outside 3D model (GLB) becomes a vehicle of the game. A spec file (specs/<id>.json) says where the model comes from, under which licence, and what its parts are; nothing else is needed.
The model itself is never committed: it is downloaded at build time and must match the recorded SHA-256."""
from __future__ import annotations
import hashlib, json, math, os, time, urllib.error, urllib.request
from pathlib import Path
import bpy, numpy as np
from mathutils import Matrix, Vector
from . import core as K, skin

SPECS = Path(os.environ.get("ARO_VEHICLE_SPECS", Path(__file__).parent / "specs"))
MASKS = {"paint1": K.PAINT1, "paint2": K.PAINT2, "accent": K.ACCENT}
KINDS = {"plain": K.PLAIN, "leather": K.LEATHER, "cloth": K.CLOTH, "rubber": K.RUBBER, "coat": K.COAT}


def fetch(src, cache) -> Path:
    cache = Path(cache); cache.mkdir(parents=True, exist_ok=True)
    if src.get("file"): return Path(src["file"])
    p = cache / (src["sha256"][:16] + ".glb")
    if not p.is_file():
        req = urllib.request.Request(src["url"], headers={"User-Agent": "game-asset-fetch/1.0"})
        for wait in (5, 15, 30, 60, 120, None):                       # a host that is busy (5xx) or drops the line gets a few more chances; a plain "no" (4xx) does not
            try:
                with urllib.request.urlopen(req, timeout=180) as r: data = r.read()
                break
            except (urllib.error.URLError, OSError) as e:
                if wait is None or isinstance(e, urllib.error.HTTPError) and e.code < 500: raise
                print(f"[fetch] {e}; again in {wait} s", flush=True); time.sleep(wait)
        p.write_bytes(data)
    got = hashlib.sha256(p.read_bytes()).hexdigest()
    if got != src["sha256"]: p.unlink(); raise SystemExit(f"{src['url']}: the file is not the recorded one (sha256 {got})")
    return p


def material_surface(m, override):
    """The look of a glTF material as a vertex surface; `override` (from the spec) wins."""
    rgb, metal, smooth = (0.05, 0.05, 0.05), 0.0, 0.3
    if m is not None and m.use_nodes:
        b = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if b:
            rgb = K.srgb(b.inputs["Base Color"].default_value); metal = b.inputs["Metallic"].default_value if not b.inputs["Metallic"].is_linked else 0.0
            smooth = 1.0 - (b.inputs["Roughness"].default_value if not b.inputs["Roughness"].is_linked else 0.6)
    o = override or {}
    return K.surf(o.get("rgb", rgb), o.get("metal", metal), o.get("smooth", smooth), MASKS.get(o.get("mask"), 0.0), KINDS[o.get("kind", "plain")])


def surface_of(spec, name):
    for pat, s in spec.get("surfaces", {}).items():
        if K.match(name, [pat]): return s
    return None


def picture(sock):
    """The picture behind an input of a glTF material and the channel it takes (None for all), or (None, None)."""
    if not sock.is_linked: return None, None
    n, ch = sock.links[0].from_node, None
    if n.type in ("SEPARATE_COLOR", "SEPRGB"): ch = {"Red": 0, "Green": 1, "Blue": 2}.get(sock.links[0].from_socket.name, 1); n = n.inputs[0].links[0].from_node if n.inputs[0].is_linked else None
    while n is not None and n.type not in ("TEX_IMAGE",): n = next((i.links[0].from_node for i in n.inputs if i.is_linked), None)
    return (n.image, ch) if n is not None and n.image is not None else (None, None)


def pixels(img, side=1024):
    """A picture as rows of (r, g, b, a) as it is stored, brought down to `side` first: a corner of the mesh then takes the colour of its surroundings and not of one grain."""
    if max(img.size) > side: img = img.copy(); f = side / max(img.size); img.scale(max(1, int(img.size[0] * f)), max(1, int(img.size[1] * f)))
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a); return a.reshape(img.size[1], img.size[0], 4)


def paint_from_pictures(o, mats, surfs, own):
    """A model whose colours are pictures (what ARO 3D Studio and most scanners give): every corner takes the colour, metal and roughness of its place in them. What the spec says about a material still wins."""
    me = o.data
    if not me.uv_layers: return False
    n = len(me.loops); uv = np.empty(n * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", uv); uv = uv.reshape(-1, 2); lt = np.zeros(len(me.polygons), np.int32); mi = np.zeros(len(me.polygons), np.int32); ls = np.zeros(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_total", lt); me.polygons.foreach_get("loop_start", ls); me.polygons.foreach_get("material_index", mi); slot = np.repeat(mi, lt); order = np.concatenate([np.arange(a, a + b) for a, b in zip(ls, lt)]); done = False
    col = np.empty(n * 4, np.float32); par = np.empty(n * 4, np.float32); C, P = (next(a for a in me.color_attributes if a.name == k) for k in ("col", "par")); C.data.foreach_get("color", col); P.data.foreach_get("color", par); col = col.reshape(-1, 4); par = par.reshape(-1, 4)
    for k, m in enumerate(mats):
        b = next((q for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None) if m is not None and m.use_nodes else None
        if b is None: continue
        at = order[slot == k]
        def look(sock):
            img, ch = picture(b.inputs[sock])
            if img is None: return None
            a = pixels(img); h, w = a.shape[:2]; x = np.floor((uv[at, 0] % 1.0) * w).astype(int) % w; y = np.floor((uv[at, 1] % 1.0) * h).astype(int) % h; t = a[y, x]; return t if ch is None else t[:, ch]
        c, mt, ro = look("Base Color"), look("Metallic"), look("Roughness"); o_ = own[k] or {}
        if c is not None and "rgb" not in o_: col[at, :3] = c[:, :3]; done = True
        if mt is not None and "metal" not in o_: par[at, 0] = mt
        if ro is not None and "smooth" not in o_: par[at, 1] = 1.0 - ro
    C.data.foreach_set("color", col.ravel()); P.data.foreach_set("color", par.ravel()); return done


def cut_wheel(meshes, xf, w):
    """A wheel that is not a part of its own (a scanned or generated model is one skin): every face inside a drum round the wheel's place is taken off the body. `cut`: at (x, y, z in the game model's metres), radius, width."""
    import bmesh
    c = w["cut"]; at, r, half = np.array(c["at"], float), c["radius"], c["width"] / 2; got = []
    for o in meshes:
        mw = np.array(xf @ o.matrix_world); me = o.data; mid = np.empty(len(me.polygons) * 3, np.float32); me.polygons.foreach_get("center", mid); mid = mid.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]
        d = mid - at; hit = (np.abs(d[:, 0]) <= half) & (np.hypot(d[:, 1], d[:, 2]) <= r)
        if not hit.any(): continue
        n = o.copy(); n.data = me.copy(); bpy.context.scene.collection.objects.link(n); n.name = f"{w['node']}_cut"
        for q, drop in ((n, ~hit), (o, hit)):
            if q.data.users > 1: q.data = q.data.copy()
            bm = bmesh.new(); bm.from_mesh(q.data); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.nonzero(drop)[0]], context="FACES"); bm.to_mesh(q.data); bm.free()
        got.append(n)
    if not got: raise SystemExit(f"wheel {w['node']}: nothing of the model stands at {c['at']}")
    return got


def descendants(o):
    out = [o]
    for c in o.children: out += descendants(c)
    return out


def load(spec, cache):
    """Imports the model and returns its parts: dict role -> list of painted objects, plus wheels and the steering wheel."""
    K.clear(); bpy.ops.import_scene.gltf(filepath=str(fetch(spec["source"], cache)))
    ob = {o.name: o for o in bpy.data.objects}
    for name, deg in spec.get("set_rotation_deg", {}).items():
        o = ob[name]; m = o.matrix_world; new = Matrix.Translation(m.translation) @ Matrix.Rotation(math.radians(deg[2]), 4, "Z") @ Matrix.Rotation(math.radians(deg[1]), 4, "Y") @ Matrix.Rotation(math.radians(deg[0]), 4, "X") @ Matrix.Diagonal((*m.to_scale(), 1))
        o.matrix_world = new; bpy.context.view_layer.update()
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    gone = [o for o in meshes if K.match(o.name, spec.get("remove", []))]
    meshes = [o for o in meshes if o not in gone]
    xf = Matrix.Diagonal((spec.get("scale", 1.0),) * 3 + (1,)) @ Matrix.Rotation(math.radians(spec.get("yaw_deg", 0.0)), 4, "Z")
    low = min((xf @ o.matrix_world @ Vector(c)).z for o in meshes for c in o.bound_box); xf = Matrix.Translation((0, 0, -low)) @ xf
    parts = {}; owner = {}
    for w in spec["wheels"]:
        if "cut" in w:
            for o in cut_wheel(meshes, xf, w): meshes.append(o); owner[o] = ("wheel", w["node"])
            continue
        for o in [q for p in w.get("nodes", [w["node"]]) for q in descendants(ob[p])]: owner[o] = ("hub" if K.match(o.name, w.get("still", [])) else "wheel", w["node"])
    meshes = [o for o in meshes if len(o.data.polygons)]; world = {o: xf @ o.matrix_world for o in meshes}
    if "steering" in spec:
        for o in descendants(ob[spec["steering"]["node"]]): owner.setdefault(o, ("steering", "steering"))
    plates = []
    for c in spec.get("caps", []):                                                                  # a plain round plate where a badge was taken off (its place is read before the parts are taken apart)
        o = ob[c["node"]]; v = np.array([(xf @ o.matrix_world) @ q.co for q in o.data.vertices]); mid = (v.min(0) + v.max(0)) / 2; plates.append((o, mid, np.linalg.svd(v - v.mean(0), full_matrices=False)[2][2], float(np.linalg.norm(v - mid, axis=1).max()) * c.get("grow", 1.0), c["surface"]))
    for o in meshes:
        o.parent = None; o.matrix_world = world[o]
    for o in meshes:
        mats = [s.material for s in o.material_slots] or [None]; role = owner.get(o)
        for r, pats in spec.get("roles", {}).items():
            if K.match(o.name, pats): role = (r, r)
        if role is None: role = ("body", "body")
        glass = [K.match(m.name if m else "", spec.get("glass", [])) for m in mats]
        if all(glass) and role[0] == "body": role = ("glass", "glass")
        own = [surface_of(spec, m.name if m else "none") for m in mats]; surfs = [material_surface(m, q) for m, q in zip(mats, own)]
        for pat, s in spec.get("node_surfaces", {}).items():
            if K.match(o.name, [pat]): own = [s] * len(mats); surfs = [material_surface(m, s) for m in mats]
        ratio = next((r for pat, r in spec.get("detail", {}).items() if K.match(o.name, [pat])), 1.0)
        if o.data.users > 1: o.data = o.data.copy()
        K.paint_object(o, surfs)
        if role[0] in ("body", "wheel") and "skin" in spec:
            imgs = [next((picture(q.inputs["Base Color"])[0] for q in m.node_tree.nodes if q.type == "BSDF_PRINCIPLED"), None) if m is not None and m.use_nodes else None for m in mats]; parts.setdefault("source", skin.Source()).add(o, o.matrix_world, [pixels(i, 4096) if i is not None else None for i in imgs])
        paint_from_pictures(o, mats, surfs, own); K.decimate(o, ratio)
        parts.setdefault(role, []).append(o)
    for o, mid, n, r, look in plates:
        bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=r, depth=0.006); d = bpy.context.object; d.matrix_world = Matrix.Translation(Vector(mid)) @ Vector((0, 0, 1)).rotation_difference(Vector(n)).to_matrix().to_4x4(); bpy.context.view_layer.update()
        K.paint_object(d, material_surface(None, look)); K.shade(d, 40); parts.setdefault(owner.get(o, ("body", "body")), []).append(d)
    for o in gone: bpy.data.objects.remove(o, do_unlink=True)
    if spec.get("extras"): from . import extras; bpy.context.view_layer.update(); getattr(extras, spec["extras"])(parts, spec)
    return parts


def read_spec(vid):
    s = json.loads((SPECS / f"{vid}.json").read_text()); assert s["id"] == vid; return s
