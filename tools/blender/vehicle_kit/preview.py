"""Pictures of a built vehicle file, drawn from the file itself (what the game will load), in Blender:  python -m vehicle_kit.preview <id>.bytes <out prefix> [view ...]"""
from __future__ import annotations
import math, os, struct, sys
from pathlib import Path
import bpy, numpy as np
from mathutils import Vector
from . import core as K
from .pack import ROLES, unplanes, unpack_idx


def read(path):
    b = Path(path).read_bytes(); o = 6; assert b[:4] == b"AROV"
    def s():
        nonlocal o
        n = b[o]; t = b[o + 1:o + 1 + n].decode(); o += 1 + n; return t
    def u(fmt):
        nonlocal o
        r = struct.unpack_from("<" + fmt, b, o); o += struct.calcsize("<" + fmt); return r
    def a(dt, n):
        nonlocal o
        r = np.frombuffer(b, dt, n, o); o += r.nbytes; return r
    v = dict(id=s(), name=s(), credit=s(), points={}, wheels=[], meshes=[], bones=[], images={})
    for _ in range(u("H")[0]): n = s(); p = u("5f"); v["points"][n] = (p[:3], p[3:])
    for _ in range(u("H")[0]): w = u("3B5f"); v["wheels"].append(dict(left=w[0], steer=w[1], drive=w[2], hub=w[3:6], radius=w[6], width=w[7]))
    for _ in range(u("H")[0]):
        m = dict(node=s()); r, l = u("BB"); f = u("6f"); nv, ni, sk = u("IIB"); ext = u("f")[0]; m.update(role=ROLES[r], lod=l, pivot=f[:3], axis=f[3:])
        q, o = unplanes(b, o, nv, 3, 16, True); m["pos"] = ext * q / 16383.0; q, o = unplanes(b, o, nv, 3, 8, True); m["nrm"] = q / 127.0; q, o = unplanes(b, o, nv, 4, 8, False); m["col"] = q / 255.0; q, o = unplanes(b, o, nv, 4, 8, False); m["par"] = q / 255.0
        m["uv"] = a("<f2", nv * 2).reshape(-1, 2) if u("B")[0] else None
        if sk: m["bone"], o = unplanes(b, o, nv, 4, 8, False); m["weight"], o = unplanes(b, o, nv, 4, 8, False)
        q, o = unpack_idx(b, o, ni); m["idx"] = q.reshape(-1, 3); v["meshes"].append(m)
    for _ in range(u("H")[0]): v["bones"].append((s(), u("3f")))
    for _ in range(u("H")[0]): n = s(); k = u("I")[0]; v["images"][n] = b[o:o + k]; o += k
    assert o == len(b), (o, len(b)); return v


def lin(c): c = np.asarray(c, float); return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def material(role, img=None):
    m = bpy.data.materials.new(role); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; L = nt.links.new
    if role == "glass":
        b.inputs["Base Color"].default_value = (0.25, 0.3, 0.32, 1); b.inputs["Roughness"].default_value = 0.0
        t = nt.nodes.new("ShaderNodeBsdfTransparent"); t.inputs[0].default_value = (0.62, 0.68, 0.68, 1); g = nt.nodes.new("ShaderNodeBsdfGlossy"); g.inputs["Roughness"].default_value = 0.02; f = nt.nodes.new("ShaderNodeFresnel"); f.inputs[0].default_value = 1.5; x = nt.nodes.new("ShaderNodeMixShader")
        geo = nt.nodes.new("ShaderNodeNewGeometry"); mu = nt.nodes.new("ShaderNodeMath"); mu.operation = "MULTIPLY"; iv = nt.nodes.new("ShaderNodeMath"); iv.operation = "SUBTRACT"; iv.inputs[0].default_value = 1; L(geo.outputs["Backfacing"], iv.inputs[1]); L(f.outputs[0], mu.inputs[0]); L(iv.outputs[0], mu.inputs[1])
        L(mu.outputs[0], x.inputs[0]); L(t.outputs[0], x.inputs[1]); L(g.outputs[0], x.inputs[2]); L(x.outputs[0], nt.nodes["Material Output"].inputs[0]); return m
    at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = "rgb"; pa = nt.nodes.new("ShaderNodeAttribute"); pa.attribute_name = "par"; se = nt.nodes.new("ShaderNodeSeparateColor"); L(pa.outputs["Color"], se.inputs[0])
    L(at.outputs["Color"], b.inputs["Base Color"]); L(se.outputs[0], b.inputs["Metallic"]); L(se.outputs[1], b.inputs["Roughness"]); L(se.outputs[2], b.inputs["Coat Weight"]); b.inputs["Coat Roughness"].default_value = 0.03
    if role in ("screen", "display") and img:
        p = Path(f"/tmp/_{role}_{os.getpid()}.png"); p.write_bytes(img); t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(str(p), check_existing=False); L(t.outputs[0], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = 1.2; L(t.outputs[0], b.inputs["Base Color"])
    glow = {"head": ((1, 0.97, 0.9), 2.0), "brake": ((0.9, 0.02, 0.01), 0.5), "left": ((1, 0.4, 0.02), 0.3), "right": ((1, 0.4, 0.02), 0.3)}.get(role)
    if glow: b.inputs["Emission Color"].default_value = (*glow[0], 1); b.inputs["Emission Strength"].default_value = glow[1]
    return m


def scene(v, lod=0, hide_head=False):
    P = v["points"]; masks = np.array([[1, 1, 1], P["paint1"][0], P["paint2"][0], P["accent"][0]]); mats = {}
    for m in v["meshes"]:
        best = max((x["lod"] for x in v["meshes"] if x["node"] == m["node"] and x["lod"] <= lod))
        if m["lod"] != best or (hide_head and m["role"] == "driver_head"): continue
        pos = m["pos"] + (0 if "bone" in m else np.array(m["pivot"])); b = lambda x: np.column_stack([-x[:, 0], -x[:, 2], x[:, 1]])
        me = bpy.data.meshes.new(m["node"]); me.from_pydata(b(pos).tolist(), [], m["idx"].tolist()); o = bpy.data.objects.new(m["node"], me); bpy.context.scene.collection.objects.link(o)
        me.normals_split_custom_set_from_vertices(b(m["nrm"]).tolist())
        mk = np.round(m["par"][:, 2] * 3).astype(int); rgb = m["col"][:, :3] * masks[mk]; ao = 0.35 + 0.65 * m["col"][:, 3:4]; rgb = lin(rgb) * ao
        a = me.color_attributes.new("rgb", "FLOAT_COLOR", "POINT"); a.data.foreach_set("color", np.column_stack([rgb, np.ones(len(rgb))]).astype(np.float32).ravel())
        a = me.color_attributes.new("par", "FLOAT_COLOR", "POINT"); a.data.foreach_set("color", np.column_stack([m["par"][:, 0], 1 - m["par"][:, 1], m["par"][:, 3] > 0.9, np.ones(len(rgb))]).astype(np.float32).ravel())
        uv = me.uv_layers.new(name="UVMap"); uv.data.foreach_set("uv", (m["uv"][m["idx"].reshape(-1)] if m["uv"] is not None else np.zeros((m["idx"].size, 2))).astype(np.float32).ravel())
        if m["role"] not in mats: mats[m["role"]] = material(m["role"], v["images"].get("display") if m["role"] == "display" else v["images"].get("dash") or v["images"].get("dash50"))
        me.materials.append(mats[m["role"]])


def stage():
    s = bpy.context.scene; w = bpy.data.worlds.new("w"); s.world = w; w.use_nodes = True; nt = w.node_tree; sky = nt.nodes.new("ShaderNodeTexSky"); sky.sky_type = "MULTIPLE_SCATTERING"; sky.sun_elevation = math.radians(46); sky.sun_rotation = math.radians(150); sky.sun_intensity = 0.4
    nt.links.new(sky.outputs[0], nt.nodes["Background"].inputs[0]); nt.nodes["Background"].inputs[1].default_value = 0.2
    bpy.ops.mesh.primitive_plane_add(size=300); g = bpy.context.object; m = bpy.data.materials.new("g"); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (0.14, 0.12, 0.10, 1); b.inputs["Roughness"].default_value = 0.8; g.data.materials.append(m)


def shot(path, loc, look, lens, w=960, h=540, spp=int(os.environ.get("ARO_SPP", "20"))):
    """Camera in the game's axes."""
    b = lambda p: Vector((-p[0], -p[2], p[1])); s = bpy.context.scene; c = bpy.data.cameras.new("c"); o = bpy.data.objects.new("c", c); s.collection.objects.link(o); o.location = b(loc); o.rotation_euler = (b(look) - b(loc)).to_track_quat("-Z", "Y").to_euler(); c.lens = lens; c.clip_start = 0.05; s.camera = o
    s.render.engine = "CYCLES"; s.cycles.samples = spp; s.cycles.use_denoising = True; s.cycles.max_bounces = 5; s.render.resolution_x, s.render.resolution_y = w, h; s.view_settings.view_transform = "AgX"; s.view_settings.exposure = 0.35; s.render.filepath = str(path); bpy.ops.render.render(write_still=True)


def direction(pitch, yaw): p, y = math.radians(pitch), math.radians(yaw); return np.array([math.sin(y) * math.cos(p), -math.sin(p), math.cos(y) * math.cos(p)])


def main(argv):
    v = read(argv[0]); out = argv[1]; views = argv[2:] or ["front", "rear", "cockpit", "cabin"]
    for name in views:
        lod = int(name[-1]) if name[-1].isdigit() else 0; nm = name.rstrip("0123456789"); K.clear(); stage(); scene(v, lod, nm == "cockpit"); W, H, Lz = v["points"]["size"][0]; r = max(Lz, 4.0)
        if nm in ("cockpit", "cabin"): p, (pi, ya) = v["points"][nm]; p = np.array(p); shot(f"{out}_{name}.png", p, p + direction(pi, ya), {"cockpit": 21, "cabin": 22}[nm])
        elif nm == "home": p = np.array([-0.05, 2.62, 2.86]); shot(f"{out}_{name}.png", p, p + direction(6, 172), 17)                      # from the windscreen of a long nose to the room behind the seats
        else:
            a = {"front": (0.62, 0.30, 0.85), "rear": (-0.70, 0.36, -0.80), "side": (-1.05, 0.22, 0.0), "wheel": (-0.42, 0.12, 0.42), "face": (0.42, 0.02, 0.86), "tail": (0.55, 0.10, -0.95)}[nm]; mid = np.array([0, H * 0.42, (v["points"]["box_min"][0][2] + v["points"]["box_max"][0][2]) / 2])
            if nm == "wheel": mid = np.array(v["wheels"][0]["hub"])
            shot(f"{out}_{name}.png", mid + np.array(a) * r * (1.25 if nm != "wheel" else 0.45), mid, 42)


if __name__ == "__main__":
    main(sys.argv[1:])
