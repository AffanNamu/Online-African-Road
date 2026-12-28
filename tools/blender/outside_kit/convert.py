"""One outside model -> one game asset. Whatever it was made in, it leaves here the way every built-in asset is: real size in metres, standing on z = 0 with its front at -Y, three levels of detail inside the game's budget, one painted
texture per level (its own colours and relief are baked onto the lighter meshes), box collision, names the Unity importer knows."""
from __future__ import annotations
import math
from pathlib import Path
import bpy, bmesh, numpy as np
from mathutils import Matrix, Vector
from aro_blender import materials as AM
from kano_kit import geo
from transport_kit import surface as SB
from .specs import KINDS

SIZES = {"buildings": (1024, 512, 256), "props": (512, 256, 128)}


def _read(p: Path):
    t = p.suffix.lower(); before = set(bpy.data.objects)
    if t in (".glb", ".gltf"): bpy.ops.import_scene.gltf(filepath=str(p))
    elif t == ".fbx": bpy.ops.import_scene.fbx(filepath=str(p))
    else: bpy.ops.wm.obj_import(filepath=str(p))
    return [o for o in bpy.data.objects if o not in before]


def _join(objs, name):
    """All meshes as one object in world space; cameras, lights, empties and armatures are dropped."""
    dg = bpy.context.evaluated_depsgraph_get(); bm = bmesh.new(); mats = []
    for o in objs:
        if o.type != "MESH" or o.name.lower().startswith(("col_", "ucx_", "collision")) or "_lod1" in o.name.lower() or "_lod2" in o.name.lower() or "_lod3" in o.name.lower(): continue
        ev = o.evaluated_get(dg); me = bpy.data.meshes.new_from_object(ev, depsgraph=dg); me.transform(o.matrix_world)
        if o.matrix_world.determinant() < 0: me.flip_normals()
        base = len(mats); mats += [s.material for s in o.material_slots] or [None]
        for f in me.polygons: f.material_index += base
        if me.uv_layers and me.uv_layers.active.name != "UVMap": me.uv_layers.active.name = "UVMap"
        bm.from_mesh(me); bpy.data.meshes.remove(me)
    if not bm.faces: raise SystemExit("the file holds no mesh")
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o


def _place(o, m):
    """Real height, front at -Y, standing on the ground, centred."""
    P = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get("co", P); P = P.reshape(-1, 3); h = float(np.ptp(P[:, 2]))
    if h < 1e-6: raise SystemExit("the model has no height: is it lying flat?")
    s = m["heightM"] / h; o.data.transform(Matrix.Rotation(math.radians(float(m.get("turnDeg", 0.0))), 4, "Z") @ Matrix.Scale(s, 4)); o.data.vertices.foreach_get("co", P.reshape(-1)); P = P.reshape(-1, 3)
    P = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get("co", P); P = P.reshape(-1, 3); lo, hi = P.min(0), P.max(0); o.data.transform(Matrix.Translation((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])))


def _lighter(src, name, target):
    o = src.copy(); o.data = src.data.copy(); o.name = name; bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.004); bmesh.ops.dissolve_degenerate(bm, dist=0.002, edges=bm.edges); bmesh.ops.triangulate(bm, faces=bm.faces); loose = [v for v in bm.verts if not v.link_faces]
    if loose: bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(o.data); bm.free()
    for _ in range(4):
        n = len(o.data.polygons)
        if n <= target: break
        d = o.modifiers.new("light", "DECIMATE"); d.ratio = max(0.001, target / n * 0.985); d.use_collapse_triangulate = True
        with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]): bpy.ops.object.modifier_apply(modifier=d.name)
    if len(o.data.polygons) > target:                                       # many small separate parts do not collapse: the coarsest level becomes the model's own envelope
        _envelope(o, target)
    o.data.validate(); return o


def _plain(o):
    """Only the plain colour is baked: a metal, see-through or glass surface would otherwise come out black, because it has no diffuse colour of its own."""
    for m in o.data.materials:
        for n in (m.node_tree.nodes if m and m.use_nodes else []):
            if n.type == "TEX_IMAGE" and n.image: n.image.alpha_mode = "CHANNEL_PACKED"      # an alpha that carries something else must not darken the colour
            if n.type != "BSDF_PRINCIPLED": continue
            for k, v in (("Alpha", 1.0), ("Metallic", 0.0), ("Transmission Weight", 0.0), ("Transmission", 0.0)):
                i = n.inputs.get(k)
                if i is None: continue
                for l in list(i.links): m.node_tree.links.remove(l)
                i.default_value = v


def _outward(o):
    """A closed part that arrived inside out is turned the right way round (an open part has no inside, so it is left as its maker drew it)."""
    bm = bmesh.new(); bm.from_mesh(o.data); seen = set()
    for f0 in bm.faces:
        if f0 in seen: continue
        part, todo = [], [f0]; seen.add(f0)
        while todo:
            f = todo.pop(); part.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g not in seen: seen.add(g); todo.append(g)
        if any(len(e.link_faces) != 2 for f in part for e in f.edges): continue
        c = part[0].verts[0].co.copy(); vol = sum((f.verts[0].co - c).dot((f.verts[i].co - c).cross(f.verts[i + 1].co - c)) for f in part for i in range(1, len(f.verts) - 1))
        if vol < 0: bmesh.ops.reverse_faces(bm, faces=part)
    bm.to_mesh(o.data); bm.free()


def _envelope(o, target):
    """A box per storey-high slice of the model: always light enough, always the right silhouette."""
    P = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get("co", P); P = P.reshape(-1, 3); H = P[:, 2].max(); n = max(1, min(6, target // 10)); bm = bmesh.new(); last = None
    for k in range(n):
        a, b = H * k / n, H * (k + 1) / n; q = P[(P[:, 2] >= a - 1e-4) & (P[:, 2] <= b + 1e-4)]
        if len(q) < 3: q = P if last is None else last
        last = q; x0, y0, x1, y1 = q[:, 0].min(), q[:, 1].min(), q[:, 0].max(), q[:, 1].max(); v = [bm.verts.new(c) for c in ((x0, y0, a), (x1, y0, a), (x1, y1, a), (x0, y1, a), (x0, y0, b), (x1, y0, b), (x1, y1, b), (x0, y1, b))]
        for f in ((0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7)): bm.faces.new([v[i] for i in f])
    bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free()


def _bake(src, o, size, reach):
    """The original's colours and relief onto the lighter mesh, in its own unwrapped texture."""
    me = o.data
    while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap"); me.materials.clear(); m = bpy.data.materials.new("bake"); m.use_nodes = True; me.materials.append(m)
    for f in me.polygons: f.material_index = 0
    for x in bpy.context.view_layer.objects: x.select_set(False)
    o.select_set(True); bpy.context.view_layer.objects.active = o; bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=2.0 / size); bpy.ops.object.mode_set(mode="OBJECT")
    sc = bpy.context.scene; sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.cycles.samples = 4; sc.cycles.use_denoising = False; b = sc.render.bake; b.use_selected_to_active = True; b.use_clear = True; b.margin = 6; b.max_ray_distance = reach * 2; b.cage_extrusion = reach; src.select_set(True); out = []
    node = m.node_tree.nodes.new("ShaderNodeTexImage"); m.node_tree.nodes.active = node
    for kind, linear in (("DIFFUSE", False), ("NORMAL", True), ("ROUGHNESS", True)):
        img = bpy.data.images.new("bake_" + kind, size, size); img.colorspace_settings.name = "Non-Color" if linear else "sRGB"; node.image = img
        bpy.ops.object.bake(type=kind, **({"pass_filter": {"COLOR"}} if kind == "DIFFUSE" else {})); px = np.empty(size * size * 4, np.float32); img.pixels.foreach_get(px); out.append(px.reshape(size, size, 4)[:, :, :3].astype(np.float64)); bpy.data.images.remove(img)
    bpy.data.materials.remove(m); base, normal, rough = out; hole = base.sum(2) < 1e-4                # a ray that met nothing: the average colour instead of a black speck
    if hole.any() and (~hole).any(): base[hole] = np.median(base[~hole], axis=0)
    normal[np.abs(normal).sum(2) < 1e-4] = (0.5, 0.5, 1.0); return np.concatenate([base, np.clip(1.0 - rough[:, :, :1], 0.02, 0.9)], axis=2), normal


def _material(o, asset_id, lod, version, base, normal):
    key = SB.material_key(asset_id, lod, version); bn, nn = SB.texture_names(asset_id, lod, version); AM.LIBRARY[key] = ((0.8, 0.8, 0.8), 0.8, 0.0, 0.0, f"outside model {asset_id} LOD{lod}: its own colours and relief baked on ({base.shape[0]} px)")
    AM.TEXTURED[key] = {"texture": bn, "normal": nn, "smoothness_alpha": True}; m = AM.get(key, bpy); nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]
    for n in list(nt.nodes):
        if n.type in ("TEX_NOISE", "VALTORGB", "TEX_COORD", "TEX_IMAGE", "UVMAP", "NORMAL_MAP", "MATH"): nt.nodes.remove(n)
    t1, t2, nm = nt.nodes.new("ShaderNodeTexImage"), nt.nodes.new("ShaderNodeTexImage"), nt.nodes.new("ShaderNodeNormalMap"); t1.image = SB._image(bn, base, alpha=True); t2.image = SB._image(nn, SB._half(normal), linear=True)
    nt.links.new(t1.outputs["Color"], bsdf.inputs["Base Color"]); nt.links.new(t2.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"]); o.data.materials.clear(); o.data.materials.append(m)


def scene(m: dict, path: Path, version: int, sp: dict):
    """The asset of one models.json entry, built in an empty scene (the shape transport_kit.build_transport.produce works on)."""
    a = geo.Asset(m["id"], m["kind"]); a.version = version; a.bake = {}; read = _read(path); src = _join(read, "source")
    for o in read: bpy.data.objects.remove(o, do_unlink=True)
    _place(src, m); _outward(src); _plain(src); full, s1, s2 = KINDS[m["kind"]]; bmt = sum(len(p.vertices) - 2 for p in src.data.polygons); t0 = min(int(full * 0.98), max(60, bmt)); reach = max(0.05, 0.012 * max(src.dimensions)); targets = (t0, max(24, int(t0 * s1)), max(12, int(t0 * s2)))
    for lv, (t, size) in enumerate(zip(targets, SIZES[m["kind"]])):
        o = _lighter(src, f"{m['id']}_lod{lv}_mesh", t); base, normal = _bake(src, o, size, reach * (1.0, 1.6, 4.0)[lv]); _material(o, m["id"], lv, version, base, normal)
        e = bpy.data.objects.new(f"{m['id']}_lod{lv}", None); bpy.context.scene.collection.objects.link(e); e.parent = a.root; o.parent = e; a.lods[lv] = o; a.tris[lv] = len(o.data.polygons); a.bake[lv] = {"size": size, "source_triangles": bmt}
    if m.get("solid", True): x, y, z = src.dimensions; sp["cols"] = [(-x / 2, -y / 2, 0.0, x / 2, y / 2, z)]; a.collision(*sp["cols"][0])
    bpy.data.objects.remove(src, do_unlink=True)
    for x in list(bpy.data.materials):
        if x.users == 0: bpy.data.materials.remove(x)
    return a
