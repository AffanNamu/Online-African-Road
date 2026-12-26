"""The furniture of a working harbour for a city generator, from the port kit (tools/blender/lagos_kit/port.py): cranes and ships along the quays, gantries over the stacks, lighting masts, the gate, the boats. Any harbour city can use it: it only needs
its quays as lines with the water on their LEFT when walked in the given order (docs/LAGOS_PORT_AND_RAIL.md)."""
import math
from citygen import Curve, Y
import abuja as AB

DRAFT, BEAM = 1.0, 15.5; PARTS = {"a": ("port_ship_bow_a", "port_ship_mid_box_a", "port_ship_stern_a"), "b": ("port_ship_bow_b", "port_ship_mid_bulk_b", "port_ship_stern_b")}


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
        for s in np.arange(0.0, line.length, 1.5): (x, z), (dx, dz) = line.at(s), line.dir(s); o = np.arange(-2.0, 32.0, 1.5); c._mark(x + dz * o, z - dx * o, 4)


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
        for k, s in enumerate(q["cranes"]): xz, yaw = _at(line, s, 13.0); props.append(put("crane_%s%d" % (q["id"], k), "port_crane_harbour_a", xz, yaw))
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
        for s in q["cranes"]: (x, z), yaw = _at(line, s, 13.0); cranes += [x, Y, z, round(yaw)]
        for s in range(60, int(line.length) - 40, 26):
            for row in (75.0, 95.0): (x, z), yaw = _at(line, s, row); stacks += [round(x, 1), Y, round(z, 1), round(yaw)]
    r["skyline"] = r["skyline"] + [dict(prop="port_crane_harbour_a", beyond=True, at=cranes), dict(prop="port_stack_b", beyond=True, at=stacks)]
