"""Pictures of a head with a body behind it, drawn from the finished files as the game will hang them together:
python -m vehicle_kit.combination <head>.bytes <body>.bytes[:load] <out.png> [view] [angle] [gap]     (angle: how far the body is turned behind the head; gap: metres still open before it is coupled, the legs down)"""
from __future__ import annotations
import math, os, sys
import bpy, numpy as np
from mathutils import Matrix, Vector
from . import core as K, preview as P

VIEWS = {"long": ((-12.5, 3.3, 13.5), (0.2, 1.65, -1.6), 40), "front": ((-9.6, 3.1, 9.4), (0.3, 1.75, -3.0), 40), "side": ((-21, 2.6, -3.7), (0, 1.9, -3.7), 38), "rear": ((-8.4, 3.6, -19.5), (0.2, 1.8, -5.2), 40), "high": ((-13, 9.5, 8.5), (0, 1.0, -4.0), 36), "couple": ((-6.4, 2.7, 1.2), (0.0, 1.3, -2.6), 34), "right": ((11.2, 2.9, 8.2), (-0.3, 1.8, -3.4), 38), "roof": ((-3.4, 4.3, 5.2), (-0.7, 3.3, 3.1), 60), "nose": ((-1.6, 1.0, 7.2), (0.1, 1.45, 3.2), 34), "back": ((3.6, 2.1, -20.5), (0, 2.0, -8), 45)}


def put(path, M=None, load=None, lift=0.0, drop=()):
    v = P.read(path); before = set(bpy.data.objects); v["meshes"] = [m for m in v["meshes"] if not (m["node"].startswith("load_") and m["node"] != "load_" + (load or "")) and m["node"] not in drop]
    P.scene(v); new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        o.matrix_world = (M or Matrix()) @ Matrix.Translation((0, 0, lift if o.name.split(".")[0] == "legs" else 0.0))
    return v


def main(a):
    head, (body, _, load), out = a[0], a[1].partition(":"), a[2]; view, ang, gap = (a[3] if len(a) > 3 else "front"), float(a[4]) if len(a) > 4 else 0.0, float(a[5]) if len(a) > 5 else 0.0
    K.clear(); P.stage(); v = put(head, drop=("hoses",) if gap == 0 else ()); k = v["points"]["king"][0]; M = Matrix.Translation(Vector((-k[0], -k[2] + gap, 0))) @ Matrix.Rotation(math.radians(ang), 4, "Z"); t = put(body, M, load, 0.42 if gap == 0 else 0.0)
    if gap == 0:                                                                                      # the air lines, plugged in
        G = lambda p: Vector((-p[0], -p[2], p[1])); cols = ((0.55, 0.02, 0.02), (0.02, 0.02, 0.02), (0.85, 0.60, 0.02))
        for i in range(3):
            c = bpy.data.curves.new("hose", "CURVE"); c.dimensions = "3D"; c.bevel_depth = 0.012; s = c.splines.new("BEZIER"); s.bezier_points.add(1); p0, p1 = G(v["points"][f"hose_{i}"][0]), M @ G(t["points"][f"hose_{i}"][0])
            for q, p in zip(s.bezier_points, (p0, p1)): q.co = p; q.handle_left = q.handle_right = p + Vector((0, 0.25 if p is p0 else -0.25, -0.45))
            m = bpy.data.materials.new("h"); m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*cols[i], 1); c.materials.append(m); bpy.context.scene.collection.objects.link(bpy.data.objects.new("hose", c))
    loc, look, lens = VIEWS[view]; P.shot(out, loc, look, lens, int(os.environ.get("ARO_W", "1280")), int(os.environ.get("ARO_H", "720")))


if __name__ == "__main__":
    main(sys.argv[1:])
