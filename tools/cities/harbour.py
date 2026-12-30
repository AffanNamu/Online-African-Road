"""The furniture of a working harbour for a city generator, from the port kit (tools/blender/lagos_kit/port.py): cranes and ships along the quays, gantries over the stacks, lighting masts, the gate, the boats. Any harbour city can use it: it only needs
its quays as lines with the water on their LEFT when walked in the given order (docs/LAGOS_PORT_AND_RAIL.md)."""
import math
from citygen import Curve, Y
import abuja as AB

DRAFT, BEAM = 1.0, 15.5; PARTS = {"a": ("port_ship_bow_a", "port_ship_mid_box_a", "port_ship_stern_a"), "b": ("port_ship_bow_b", "port_ship_mid_bulk_b", "port_ship_stern_b")}


def block(c, xz, w, d, yaw):
    """Keeps the ground of a yard free: w across, d deep, its front looking to `yaw`."""
    import numpy as np
    a = math.radians(yaw); f, r = (math.sin(a), math.cos(a)), (math.cos(a), -math.sin(a)); u, v = np.meshgrid(np.arange(-w / 2, w / 2, 1.5), np.arange(-d / 2, d / 2, 1.5)); c._mark(xz[0] + r[0] * u + f[0] * v, xz[1] + r[1] * u + f[1] * v, 4)


def apron(c, port):
    """The floor of the quays: concrete with the painted ways of the cranes and the trucks, some boxes just landed, a machine to fetch them."""
    out = []
    for q in port["quays"]:
        for n, (a, b) in enumerate(zip(q["line"], q["line"][1:])):
            l = math.dist(a, b); parts = max(1, math.ceil(l / 245.0)); w = l / parts
            if l < 120.0: continue
            dx, dz = (b[0] - a[0]) / l, (b[1] - a[1]) / l; yaw = math.degrees(math.atan2(-dz, dx))
            for k in range(parts):
                t = (k + 0.5) * w; W = round(w - (14.0 if parts == 1 else 8.0), 1); xz = (a[0] + dx * t + dz * 28.0, a[1] + dz * t - dx * 28.0); mark = lambda kind, x, z, l_, w_, an=90.0, y=True: dict(kind=kind, x=round(x, 1), z=z, angleDeg=an, length=round(l_, 1), width=w_, count=1, closed=False, yellow=y)
                ps = [("port_stack_c", round(-W * 0.28, 1), -3.0, 0.0), ("port_reach_stacker_a", round(-W * 0.28 + 24.0, 1), 1.0, 20.0 + 40.0 * k)] if (k + n) % 2 == 0 else [("port_trucks_parked_a", round(W * 0.22, 1), -4.5, 0.0)]
                out.append(dict(AB.plate(c, "apron_%s%d_%d" % (q["id"], n, k), "quay floor", xz, yaw, W, 22.0, "concrete", ps), kerb="none", marks=[mark("line", -W / 2 + 2, 9.8, W - 4, 0.35), mark("line", -W / 2 + 2, 6.4, W - 4, 0.2, y=False), mark("line", -W / 2 + 2, -9.6, W - 4, 0.2, y=False), mark("hatch", W * 0.05, 1.0, 26.0, 5.0)]))
    return out


def _at(line, s, inland):
    """A point `inland` metres from the water's edge at station s, and the compass angle that looks to the water."""
    (x, z), (dx, dz) = line.at(s), line.dir(s); return (round(x + dz * inland, 2), round(z - dx * inland, 2)), math.degrees(math.atan2(-dz, dx))


def edge(q):
    """The quay as the straight walls it is made of (the road curve would round its corners)."""
    p = [q[0]]
    for a, b in zip(q, q[1:]): n = max(1, round(math.dist(a, b) / 16.0)); p += [(a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n) for k in range(1, n + 1)]
    return Curve(p)


def reserve(c, port):
    """The apron of every quay stays free of buildings."""
    import numpy as np
    for q in port["quays"]:
        line = edge(q["line"])
        for s in np.arange(0.0, line.length, 1.5): (x, z), (dx, dz) = line.at(s), line.dir(s); o = np.arange(-2.0, 41.0, 1.5); c._mark(x + dz * o, z - dx * o, 4)


def ships(fleets, port, water):
    """The ships that lie at the quays."""
    for q in port["quays"]:
        line = edge(q["line"])
        for k, (kind, s, mids) in enumerate(q["ships"]):
            bow, mid, stern = PARTS[kind]; length = 90.0 + 50.0 * mids; a, b = line.at(s - length), line.at(s); dx, dz = (b[0] - a[0]) / math.dist(a, b), (b[1] - a[1]) / math.dist(a, b)
            stick = max((line.at(s - t)[0] - b[0]) * -dz + (line.at(s - t)[1] - b[1]) * dx for t in range(0, int(length), 10)); off = BEAM + 2.0 + max(0.0, stick); x, z = round(b[0] - dz * off, 2), round(b[1] + dx * off, 2)          # alongside, clear of every bend of the quay
            at = [25.0] + [75.0 + 50.0 * i for i in range(mids)] + [70.0 + 50.0 * mids]
            fleets.append(dict(id="ship_%s%d" % (q["id"], k), kind="ship", props=[bow] + [mid] * mids + [stern], at=at, path=[x, z], y=water - DRAFT, yaw=round(math.degrees(math.atan2(dx, dz)), 2), speed=0.0, loop=False, count=1, phase=0.13 * k, dwell=0.0, cull=3500.0))


def furnish(c, r, port, boats, water, main):
    put = lambda i, prop, xz, yaw: AB.free(c, i, prop, xz, yaw); props = r.setdefault("props", []) or []; r["props"] = props; fleets = r.setdefault("fleets", [])
    for q in port["quays"]:
        line = edge(q["line"])
        for k, s in enumerate(q["cranes"]):
            s = next((s + t for t in sorted(range(-30, 31, 3), key=abs) if AB.beside(c, _at(line, s + t, 13.0)[0])), s)      # a crane opposite a gap in the yard road (a junction, a roundabout) moves along the quay until the road is squarely beside it
            xz, yaw = _at(line, s, 13.0); props.append(put("crane_%s%d" % (q["id"], k), "port_crane_harbour_a", xz, yaw))
    ships(fleets, port, water)
    for k, xz in enumerate(port["masts"]): props.append(put("mast_%d" % k, "port_light_mast_a", xz, 0.0))
    for k, (xz, yaw) in enumerate(port["gantries"]): props.append(put("gantry_%d" % k, "port_crane_rtg_a", xz, yaw))
    sail(fleets, boats, water)


def sail(fleets, boats, water):
    """The boats on their rounds."""
    for k, b in enumerate(boats): fleets.append(dict(dict(kind="boat", at=[0.0], y=water - DRAFT, yaw=0.0, loop=True, phase=round(0.17 * k % 1, 2), dwell=0.0, cull=900.0 if "canoe" in b["props"][0] or "banana" in b["props"][0] else 1600.0), **dict(b, path=[v for p in b["path"] for v in p])))


def vista(r, port, boats, water):
    """The harbour as another district sees it across the water: its ships and boats, and its cranes and container stacks as distant shapes."""
    fleets = r.setdefault("fleets", []); ships(fleets, port, water); sail(fleets, boats, water); cranes, stacks = [], []
    for q in port["quays"]:
        line = edge(q["line"])
        for s in q["cranes"]: (x, z), yaw = _at(line, s, 23.0); cranes += [x, Y, z, round(yaw)]
        for s in range(60, int(line.length) - 40, 26):
            for row in (75.0, 95.0): (x, z), yaw = _at(line, s, row); stacks += [round(x, 1), Y, round(z, 1), round(yaw)]
    r["skyline"] = r["skyline"] + [dict(prop="port_crane_harbour_a", beyond=True, at=cranes), dict(prop="port_stack_b", beyond=True, at=stacks)]
