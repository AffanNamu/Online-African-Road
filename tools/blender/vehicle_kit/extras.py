"""Pieces of our own added to a model from outside that lacks them (a spec names its function here with "extras"). They are laid on the model by rays, in its finished place: Blender axes, x left, y backwards, z up."""
from __future__ import annotations
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from . import cabin50, shapes as S
from .car import Skin, dense
from .shapes import box, soft, place, tube, ring, round_poly, text, grid_panel
from .truck import FONT


class Over(Skin):
    """The skin of several objects at once."""
    def __init__(self, objs):
        v, f = [], []
        for o in objs: b = len(v); v += [o.matrix_world @ q.co for q in o.data.vertices]; f += [tuple(i + b for i in p.vertices) for p in o.data.polygons]
        self.t = BVHTree.FromPolygons(v, f)


def car_sport_01(parts, spec):
    """A number plate, a light bar across the back, and what a driver sees of a windscreen from inside: its pillars, the front edge of the roof with its lining, and a mirror."""
    body, glass = Over(parts[("body", "body")]), Over(parts[("glass", "glass")]); b, brake, ind, rev = [], [], [], []
    # the back: a black band with a bar of lamps on each side, and the plate between them and the lower edge
    for sg in (1, -1):
        a, d = sorted((sg * 0.26, sg * 0.90)); b.append(body.lay(grid_panel(a, d, 0.838, 0.902, 0.006, "gloss_black", nx=26, nz=3), "back", 0.0, near=False)); 
        for q0, q1, stuff, to in ((0.272, 0.372, "lamp_white", rev), (0.384, 0.716, "lamp_red", brake), (0.728, 0.888, "lamp_amber", ind)):      # reversing lamp, brake and tail, turning lamp
            x0, x1 = sorted((sg * q0, sg * q1)); to.append(body.lay(grid_panel(x0, x1, 0.852, 0.888, 0.014, stuff, nx=max(5, int(round((q1 - q0) / 0.024))), nz=2), "back", 0.0, near=False))
    b.append(body.lay(grid_panel(-0.26, 0.26, 0.838, 0.902, 0.006, "gloss_black", nx=12, nz=3), "back", 0.0)); b.append(body.lay(text("ZUMA GT", "chrome", 0.045, (0, 0, 0.856), (90, 0, 180), 0.003, FONT / "Montserrat-Bold.ttf"), "back", 0.007))
    q = max(body.by(0, 0.62), body.by(0.24, 0.57), body.by(-0.24, 0.67)) + 0.004; b.append(box((-0.26, q - 0.05, 0.560), (0.26, q, 0.680), "black", 0.004)); b.append(box((-0.245, q, 0.568), (0.245, q + 0.006, 0.672), "white", 0.003)); b.append(text("ARO-001 GT", "green", 0.066, (0, q + 0.0075, 0.597), (90, 0, 180), 0.002, FONT / "Montserrat-Bold.ttf"))
    # inside, under the glass
    under = lambda x, y, d: (x, y, (glass.tz(x, y) or 1.2) - d)
    for sg in (1, -1): b.append(tube([under(sg * float(np.interp(y, [-1.32, -0.76, 0.0], [0.66, 0.61, 0.58])), y, 0.022) for y in np.linspace(-1.32, 0.0, 16)], 0.030, "dash", 10, flat=0.5))
    b.append(tube([under(x, -0.76, 0.020) for x in np.linspace(-0.61, 0.61, 15)], 0.030, "dash", 10, flat=0.55, up=(0, 0, 1)))
    nx, ny = 14, 10; v = [under(x * float(np.interp(y, [-0.76, 0.0], [0.61, 0.58])), y, 0.014) for y in np.linspace(-0.76, 0.0, ny + 1) for x in np.linspace(-1, 1, nx + 1)]; b.append(S.obj("lining", v, [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i) for j in range(ny) for i in range(nx)], "lining_dark", 60))
    z = under(0, -0.84, 0.0)[2]; b.append(tube([(0, -0.82, z - 0.012), (0, -0.84, z - 0.040)], 0.007, "black", 8)); b.append(soft((-0.105, -0.860, z - 0.075), (0.105, -0.835, z - 0.035), "black", 0.012)); b.append(box((-0.096, -0.836, z - 0.070), (0.096, -0.832, z - 0.040), "mirror", 0.002))
    # the instruments of 2050 in place of the two old dials: a sheet of glass over the wheel, and a small tray with the selector where the right hand falls
    if cabin50.wanted(spec):
        for o in parts.pop(("screen", "screen"), []): bpy.data.objects.remove(o, do_unlink=True)
        y, z, lean = -1.165, 0.938, 13.0; w, h = 0.400, 0.150; W, H = w / 2 + 0.014, h / 2 + 0.012; edge = round_poly([(-W, -H), (W, -H), (W, H), (-W, H)], 0.022, 6); at = lambda o: place(o, (0, y, z), (lean, 0, 0))
        b.append(at(S.slices([[(x, d, q) for x, q in edge] for d in (-0.014, 0.0)], "glass_black", "dials"))); b.append(at(tube([(x, -0.003, q) for x, q in edge], 0.0022, "satin", 6, True, up=(0, 1, 0)))); b.append(at(tube([(x, -0.004, -H - 0.006) for x in np.linspace(-W + 0.02, W - 0.02, 12)], 0.0022, "glow", 6, up=(0, 1, 0))))
        b.append(soft((-0.05, y - 0.10, z - 0.12), (0.05, y - 0.012, z - 0.03), "black", 0.02)); scr = S.obj("screen", [(sx * w / 2, 0.0015, sz * h / 2) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))], [(0, 1, 2, 3)], "screen", 0); parts[("screen", "screen")] = S.painted([at(scr)])
        c = dict(metal="satin", dash2="suede", look=dict(knob="crystal")); cabin50.tray(b, c, -0.285, -1.00, -0.835, 0.775, 0.70); parts[("selector", "selector")] = S.painted(c["selector"]["parts"]); spec["selector"] = c["selector"]["at"]
    parts[("body", "body")] += S.painted(b); parts[("brake", "brake")] += S.painted(brake); parts[("indicators", "indicators")] += S.painted(ind); parts[("reverse", "reverse")] = parts.get(("reverse", "reverse"), []) + S.painted(rev)
