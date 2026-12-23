"""An outside 3D model (GLB) becomes a vehicle of the game. A spec file (specs/<id>.json) says where the model comes from, under which licence, and what its parts are; nothing else is needed.
The model itself is never committed: it is downloaded at build time and must match the recorded SHA-256."""
from __future__ import annotations
import hashlib, json, math, os, urllib.request
from pathlib import Path
import bpy, numpy as np
from mathutils import Matrix, Vector
from . import core as K

SPECS = Path(__file__).parent / "specs"
MASKS = {"paint1": K.PAINT1, "paint2": K.PAINT2, "accent": K.ACCENT}
KINDS = {"plain": K.PLAIN, "leather": K.LEATHER, "cloth": K.CLOTH, "rubber": K.RUBBER, "coat": K.COAT}


def fetch(src, cache) -> Path:
    cache = Path(cache); cache.mkdir(parents=True, exist_ok=True)
    if src.get("file"): return Path(src["file"])
    p = cache / (src["sha256"][:16] + ".glb")
    if not p.is_file():
        req = urllib.request.Request(src["url"], headers={"User-Agent": "game-asset-fetch/1.0"})
        with urllib.request.urlopen(req, timeout=180) as r: p.write_bytes(r.read())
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
    world = {o: xf @ o.matrix_world for o in meshes}
    parts = {}; owner = {}
    for w in spec["wheels"]:
        for o in descendants(ob[w["node"]]): owner[o] = ("hub" if K.match(o.name, w.get("still", [])) else "wheel", w["node"])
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
        surfs = [material_surface(m, surface_of(spec, m.name if m else "none")) for m in mats]
        for pat, s in spec.get("node_surfaces", {}).items():
            if K.match(o.name, [pat]): surfs = [material_surface(m, s) for m in mats]
        ratio = next((r for pat, r in spec.get("detail", {}).items() if K.match(o.name, [pat])), 1.0)
        if o.data.users > 1: o.data = o.data.copy()
        K.paint_object(o, surfs); K.decimate(o, ratio)
        parts.setdefault(role, []).append(o)
    for o, mid, n, r, look in plates:
        bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=r, depth=0.006); d = bpy.context.object; d.matrix_world = Matrix.Translation(Vector(mid)) @ Vector((0, 0, 1)).rotation_difference(Vector(n)).to_matrix().to_4x4(); bpy.context.view_layer.update()
        K.paint_object(d, material_surface(None, look)); K.shade(d, 40); parts.setdefault(owner.get(o, ("body", "body")), []).append(d)
    for o in gone: bpy.data.objects.remove(o, do_unlink=True)
    if spec.get("extras"): from . import extras; bpy.context.view_layer.update(); getattr(extras, spec["extras"])(parts)
    return parts


def read_spec(vid):
    s = json.loads((SPECS / f"{vid}.json").read_text()); assert s["id"] == vid; return s
