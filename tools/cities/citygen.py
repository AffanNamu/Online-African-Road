"""A free-form city generator: a city is a list of named streets drawn as polylines, roundabouts, landmarks and districts; this module cuts the streets where they meet, joins them the way the road engine wants (docs/ROAD_ENGINE_E5.md),
lays buildings along every kerb where there is room for them, and writes a route file (NetCore/RouteSpec.cs). Kano has its own generator (tools/kano/make_city.py, a plan of rings and radials); every later city uses this one.

Order matters: a street given earlier runs through, a later one is cut at it. Coordinates are metres in the city's own frame (x east, z north)."""
from __future__ import annotations
import json, math, re, sys
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools" / "e5")); sys.path.insert(0, str(ROOT / "tools" / "kano"))
import ring_islands as RI                                              # noqa: E402  what stands on the roundabouts
import gen_e5_routes as E                                              # noqa: E402  profiles, roundabout sizes
ROUTES = ROOT / "Assets" / "_Project" / "Resources" / "Routes"
MASTER = ROOT / "tools" / "cities" / "routes"                             # the readable route files of the cities made here; the game ships them packed (Resources/Routes/<id>.route.bytes, NetCore/PackedText.cs)
CATALOG = ROOT / "Assets" / "_Project" / "Resources" / "Props" / "prop_catalog.json"
Y = 10.0
TAU = 2.0 * math.pi


class Curve:
    """The engine's own road curve (NetCore/RoadSpline.cs: centripetal Catmull-Rom through the control points, 4 m chords), so a station computed here is the station the game uses."""
    def __init__(self, pts, ys=None):
        P = [(float(a), float(b)) for a, b in pts]; n = len(P); X, Z, K = [], [], []
        for i in range(n - 1):
            p1, p2 = P[i], P[i + 1]; p0 = P[i - 1] if i else (2 * p1[0] - p2[0], 2 * p1[1] - p2[1]); p3 = P[i + 2] if i + 2 < n else (2 * p2[0] - p1[0], 2 * p2[1] - p1[1])
            c = math.dist(p1, p2); t1 = max(math.sqrt(math.dist(p0, p1)), 1e-3); t2 = t1 + math.sqrt(c); t3 = t2 + max(math.sqrt(math.dist(p2, p3)), 1e-3); st = max(4, math.ceil(c / 4.0)); K.append(len(X))
            for k in range(st):
                t = t1 + (t2 - t1) * k / st; L = lambda a, b, u, v: (a[0] + (b[0] - a[0]) * (t - u) / (v - u), a[1] + (b[1] - a[1]) * (t - u) / (v - u))
                A, B, C = L(p0, p1, 0.0, t1), L(p1, p2, t1, t2), L(p2, p3, t2, t3); D, F = L(A, B, 0.0, t2), L(B, C, t1, t3); q = L(D, F, t1, t2); X.append(q[0]); Z.append(q[1])
        K.append(len(X)); X.append(P[-1][0]); Z.append(P[-1][1])
        self.x, self.z = np.array(X), np.array(Z); d = np.hypot(np.diff(self.x), np.diff(self.z)); self.s = np.concatenate([[0.0], np.cumsum(d)]); self.knots = self.s[K]; self.length = float(self.s[-1])
        self.y = np.interp(self.s, self.knots, ys) if ys is not None else np.full(len(X), Y)
    def at(self, s): return float(np.interp(s, self.s, self.x)), float(np.interp(s, self.s, self.z))
    def height(self, s): return float(np.interp(s, self.s, self.y))
    def dir(self, s):
        a, b = self.at(max(0.0, s - 2.0)), self.at(min(self.length, s + 2.0)); l = math.dist(a, b); return (b[0] - a[0]) / l, (b[1] - a[1]) / l
    def nearest(self, p):
        """(station, distance, side) of the nearest point; side +1 = right of travel."""
        ax, az, bx, bz = self.x[:-1], self.z[:-1], self.x[1:], self.z[1:]; dx, dz = bx - ax, bz - az; t = np.clip(((p[0] - ax) * dx + (p[1] - az) * dz) / np.maximum(dx * dx + dz * dz, 1e-9), 0, 1)
        d = np.hypot(ax + dx * t - p[0], az + dz * t - p[1]); i = int(d.argmin()); s = self.s[i] + t[i] * (self.s[i + 1] - self.s[i]); cr = dx[i] * (p[1] - az[i]) - dz[i] * (p[0] - ax[i]); return float(s), float(d[i]), (-1 if cr > 0 else 1)
    def crossings(self, o):
        """Stations (self, other) where two curves cross."""
        out = []
        if self.x.max() < o.x.min() or o.x.max() < self.x.min() or self.z.max() < o.z.min() or o.z.max() < self.z.min(): return out      # their boxes do not touch
        ax, az = self.x[:-1, None], self.z[:-1, None]; rx, rz = np.diff(self.x)[:, None], np.diff(self.z)[:, None]; cx, cz = o.x[None, :-1], o.z[None, :-1]; sx, sz = np.diff(o.x)[None, :], np.diff(o.z)[None, :]
        den = rx * sz - rz * sx
        with np.errstate(divide="ignore", invalid="ignore"): t = ((cx - ax) * sz - (cz - az) * sx) / den; u = ((cx - ax) * rz - (cz - az) * rx) / den
        for i, j in zip(*np.where((np.abs(den) > 1e-9) & (t >= 0) & (t < 1) & (u >= 0) & (u < 1))): out.append((float(self.s[i] + t[i, j] * (self.s[i + 1] - self.s[i])), float(o.s[j] + u[i, j] * (o.s[j + 1] - o.s[j]))))
        return sorted(out)


def offset(curve, s0, s1, d, step=60.0):
    """Points of a line d metres to the LEFT of a curve between two stations."""
    n = max(2, int(round((s1 - s0) / step)) + 1); out = []
    for k in range(n): s = s0 + (s1 - s0) * k / (n - 1); (x, z), (dx, dz) = curve.at(s), curve.dir(s); out.append((x - dz * d, z + dx * d))
    return out


def checker(e, n, turn, us, vs):
    """The streets of a checkerboard quarter along its own axes: (kind, number, points). `turn` in degrees clockwise, us and vs the distances of the streets from the corner; the inner streets run on past the outer ones."""
    a = math.radians(turn); q = lambda u, v: (round(e + u * math.cos(a) + v * math.sin(a), 1), round(n - u * math.sin(a) + v * math.cos(a), 1)); out = []
    for i, u in enumerate(us): out.append(("ns", i, [q(u, vs[0] - 6)] + [q(u + 0.4 * (-1) ** j, v) for j, v in enumerate(vs[1:-1])] + [q(u, vs[-1] + 6)]))
    for i, v in enumerate(vs): k = 60 * (0 < i < len(vs) - 1) + 7; out.append(("ew", i, [q(us[0] - k, v)] + [q(u, v + 0.4 * (-1) ** j) for j, u in enumerate(us[1:-1])] + [q(us[-1] + k, v)]))
    return out


class Street:
    def __init__(self, sid, name, pts, profile, ys=None, decks=(), zone="urban", role="road", left=None, right=None, main=False, surface="good"):
        self.id, self.name, self.pts, self.profile, self.ys, self.decks, self.zone, self.role, self.main, self.surface = sid, name, [tuple(p) for p in pts], profile, ys, list(decks), zone, role, main, surface
        self.left, self.right = left, right; self.curve = Curve(self.pts, ys); self.joins = []; self.joined = []; self.src = sid


class City:
    def __init__(self, route_id, profiles, bounds):
        self.id = route_id; self.prof = {p["id"]: p for p in profiles}; self.geo = {k: E.geom(p) for k, p in self.prof.items()}; self.streets = []; self.rings = []; self.warn = []; self.bounds = bounds; self.rules = []; self.res = 2.0
        x0, z0, x1, z1 = bounds; self.occ = np.zeros((int((z1 - z0) / self.res) + 1, int((x1 - x0) / self.res) + 1), np.uint8)
        self.mixes = {}

    # ---------------------------------------------------------------- streets
    def street(self, *a, **k): s = Street(*a, **k); self.streets.append(s); return s
    def ring(self, rid, name, xz, design): self.rings.append(dict(id=rid, name=name, xz=xz, design=design, connect=[], r=E.ring_dims(design["profile"], design["radius"])[1])); return self.rings[-1]

    def roundabouts(self, most=8, apart=650.0):
        """Roundabouts where two big streets cross (owner, 27 December 2026: "if there is some junction which have crossed we should put something like roundabout"), with flowers, running water and bold designs in turn
        (ring_islands.py). Only where nothing else is near: no other street within reach of the ring, both streets level, long enough on every side and close to a right angle. The main road never passes through a ring
        (docs/ROAD_ENGINE_E5.md), so its own crossings stay as they are; streets that carry a road to the next city keep their pieces' names."""
        net = json.loads((ROOT / "Assets" / "_Project" / "Resources" / "WorldMap" / "road_network.json").read_text())["links"]; keep = {re.sub(r"_\d+$", "", q["corridor"]) for l in net for q in (l["a"], l["b"]) if q["route"] == self.id and q["corridor"]} | {q["corridor"] for l in net for q in (l["a"], l["b"]) if q["route"] == self.id}
        rank = lambda st: 2 if self.prof[st.profile].get("medianWidth", 0) > 0 else 1 if "local" not in st.profile and "market" not in st.profile else 0; found = []; S = [st for st in self.streets if not st.main and not st.decks and st.id not in getattr(self, "no_ring", ())]
        for i, a in enumerate(S):
            for b in S[i + 1:]:
                if min(rank(a), rank(b)) < 1 and rank(a) + rank(b) < 2: continue
                for sa, sb in a.curve.crossings(b.curve):
                    if a.id in keep or b.id in keep or abs(a.curve.height(sa) - Y) > 0.05 or abs(b.curve.height(sb) - Y) > 0.05: continue
                    da, db = a.curve.dir(sa), b.curve.dir(sb); ang = math.asin(min(1.0, abs(da[0] * db[1] - da[1] * db[0])))
                    if ang < math.radians(62): continue
                    prof, p = "ring_landmark", a.curve.at(sa); ok = False; radius = 19.0
                    while not ok and radius < 34.0:                                                # the smallest ring that holds the four mouths, every leg straight enough to meet it squarely and long enough
                        radius += 1.0; r = E.ring_dims(prof, radius)[1]; legs = []; ok = True
                        for st, s in ((a, sa), (b, sb)):
                            for sg in (-1, 1):
                                if not 0.0 < s + sg * (r + 60.0) < st.curve.length: ok = False; break
                                e = s + sg * r
                                while math.dist(st.curve.at(e), p) < r and 0.0 < e < st.curve.length: e += sg * 0.25
                                q, d = st.curve.at(e), st.curve.dir(e); u = ((q[0] - p[0]) / r * sg, (q[1] - p[1]) / r * sg); v = st.curve.at(e + sg * 45.0); ok &= u[0] * d[0] + u[1] * d[1] > math.cos(math.radians(5.5)) and ((v[0] - q[0]) * u[0] + (v[1] - q[1]) * u[1]) * sg > 45.0 * math.cos(math.radians(5.5)); legs.append((math.atan2(q[1] - p[1], q[0] - p[0]), self.geo[st.profile]["formation"]))
                        if len(legs) < 4: ok = False; break
                        legs.sort(); ok &= all((legs[(k + 1) % 4][0] - legs[k][0]) % TAU * r > 1.8 * (legs[k][1] + legs[(k + 1) % 4][1]) + 3.0 for k in range(4))          # 1.8: the width of a leg's mouth
                    if ok and any(o.curve.nearest(p)[1] < r + self.geo[o.profile]["formation"] + 34.0 for o in self.streets if o is not a and o is not b): ok = False
                    if ok and any(math.dist(p, g["xz"]) < 250.0 for g in self.rings): ok = False
                    if ok: found.append((rank(a) + rank(b), min(math.dist(p, q) for q in zip(self.main.x[::10], self.main.z[::10])) if self.main is not None else 0.0, p, radius, prof, a, b))
        found.sort(key=lambda f: (f[1] > 900.0, -f[0], f[1])); taken = []
        for _, near, p, radius, prof, a, b in found:
            if len(taken) >= most: break
            if any(math.dist(p, q) < apart for q in taken): continue
            n = len(taken); taken.append(p); g = self.ring("rbt_%d" % (n + 1), "%s roundabout" % a.name, (round(p[0], 2), round(p[1], 2)), dict(design="landmark", profile=prof, radius=radius, apron=0.0, island="grass", splitter=(14.0, 3.0), flare=0.0, mouth=1.8,
                props=[(q[0], q[1], round(q[2], 2), round(q[3], 2), q[4]) for q in RI.island(n + sum(map(ord, self.id)) % 5, radius)])); g["auto"] = True
        return taken

    @property
    def main(self): return next((st.curve for st in self.streets if st.main), None)

    def network(self, snap=45.0, shortest=42.0):
        self.made = self.roundabouts(); done, bad = [], self.warn
        for st in self.streets:
            c = st.curve; cuts = []                                                                      # (station, kind, other, extra): remove [station - a, station + b]
            if not st.main:
                for g in self.rings:
                    s, d, _ = c.nearest(g["xz"])
                    if d < 8.0: cuts.append((s, "ring", g))
                for o in done:
                    for a, b in c.crossings(o.curve):
                        if abs(c.height(a) - o.curve.height(b)) > 5.0: continue                          # over or under it on a deck
                        cuts.append((a, "road", o, b))
                for end, s in (("start", 0.0), ("end", c.length)):                                       # an end that stops just short of an earlier street is run into it
                    p = c.at(s); best = None
                    for o in done:
                        so, d, _ = o.curve.nearest(p)
                        if abs(c.height(s) - o.curve.height(so)) < 1.0 and d < snap and 6.0 < so < o.curve.length - 6.0 and (best is None or d < best[0]): best = (d, o, so)
                    if best and not any(abs(x[0] - s) < (snap + 25.0 if best[0] > 1.0 else 20.0) for x in cuts): cuts.append((s, "road", best[1], best[2], "snap"))
            cuts.sort(key=lambda x: x[0]); merged = []
            for x in cuts:
                if merged and x[0] - merged[-1][0] < shortest: bad.append("%s: two crossings %.0f m apart at %.0f (%s, %s); the second is skipped" % (st.id, x[0] - merged[-1][0], x[0], merged[-1][2]["id"] if isinstance(merged[-1][2], dict) else merged[-1][2].id, x[2]["id"] if isinstance(x[2], dict) else x[2].id)); continue
                merged.append(x)
            done += self._cut(st, merged, shortest)
        self.streets = done; return self

    def _edge(self, c, s, o, away, limit=140.0):
        """The station of c, going away from s in the direction `away`, where c is clear of o's paved edge."""
        want = self.geo[o.profile]["paved"] + 0.3; k = 0.0
        while k < limit:
            if not 0.0 <= s + away * k <= c.length: return s + away * k
            if o.curve.nearest(c.at(min(max(s + away * k, 0.0), c.length)))[1] >= want: return s + away * k
            k += 0.25
        self.warn.append("%s never clears %s" % (c, o.id)); return s + away * want

    def _cut(self, st, cuts, shortest):
        c = st.curve
        if not cuts: return [st]
        out, a, start = [], 0.0, None; k = 0
        def piece(s0, s1, start, end):
            nonlocal k
            if s1 - s0 < shortest: self.warn.append("%s: a piece of %.0f m is dropped" % (st.id, s1 - s0)); return
            keep = [s for s in c.knots if s0 + 24.0 < s < s1 - 24.0]; ss = [s0] + keep + [s1]; pts = [c.at(s) for s in ss]
            if start and start.get("p"): pts[0] = start["p"]
            if end and end.get("p"): pts[-1] = end["p"]
            n = Street(st.id if len(cuts) == 0 else "%s_%d" % (st.id, k), st.name, pts, st.profile, None if st.ys is None else [c.height(s) for s in ss], [], st.zone, st.role, st.left, st.right, surface=st.surface); n.src = st.id; k += 1
            for d in st.decks:
                lo, hi = max(d[0], s0) - s0, min(d[1], s1) - s0
                if hi - lo > 12.0: n.decks.append((lo, min(hi, n.curve.length)))
            for e, w in ((start, "start"), (end, "end")):
                if e is None: continue
                if e["kind"] == "ring": e["ring"]["connect"].append(n.id)
                else:
                    o, so = e["road"], e["s"]; q = n.curve.at(12.0 if w == "start" else n.curve.length - 12.0); side = o.curve.nearest(q)[2]; d = n.curve.dir(0.0 if w == "start" else n.curve.length); od = o.curve.dir(so); ang = math.degrees(math.asin(min(1.0, abs(d[0] * od[1] - d[1] * od[0]))))
                    if ang < 48.0: self.warn.append("%s meets %s at only %.0f degrees" % (n.id, o.id, ang))
                    sj = o.curve.nearest(n.curve.at(0.0 if w == "start" else n.curve.length))[0]
                    n.joins.append(dict(end=w, corridor=self.id if o.main else o.id, s=round(sj, 2), side=side, gap=round(max(12.0, self.geo[n.profile]["paved"] + 8.0) / max(0.75, math.sin(math.radians(max(ang, 45)))), 1))); o.joined.append((sj, side, n))
            out.append(n)
        for x in cuts:
            s = x[0]
            if x[1] == "ring":
                g = x[2]; lo = s
                while lo > 0 and math.dist(c.at(lo), g["xz"]) < g["r"]: lo -= 0.25
                hi = s
                while hi < c.length and math.dist(c.at(hi), g["xz"]) < g["r"]: hi += 0.25
                e = dict(kind="ring", ring=g)
                if lo > 0: piece(a, lo, start, e)
                a, start = (hi, dict(kind="ring", ring=g)) if hi < c.length else (None, None)
            elif len(x) > 4:                                                                             # an end run into the street it stops short of
                o, so = x[2], x[3]; foot = o.curve.at(so); atstart = s < 1.0; p = c.at(s); d = math.dist(p, foot); want = self.geo[o.profile]["paved"] + 0.3
                if d > want: e = dict(kind="road", road=o, s=so, p=(foot[0] + (p[0] - foot[0]) / d * want, foot[1] + (p[1] - foot[1]) / d * want)); cutat = s
                else: e = dict(kind="road", road=o, s=so); cutat = self._edge(c, s, o, 1 if atstart else -1)
                if atstart: a, start = cutat, e
                else: piece(a, cutat, start, e); a = None
            else:
                o, so = x[2], x[3]; lo, hi = self._edge(c, s, o, -1), self._edge(c, s, o, +1); e = dict(kind="road", road=o, s=so)
                if lo > shortest: piece(a, lo, start, e)
                a, start = (hi, dict(kind="road", road=o, s=so)) if hi < c.length - shortest * 0.6 else (None, None)
            if a is None: break
        if a is not None and c.length - a > 1.0: piece(a, c.length, start, None)
        return out

    # ---------------------------------------------------------------- room for buildings
    def _ij(self, x, z): return ((np.asarray(z) - self.bounds[1]) / self.res).round().astype(int), ((np.asarray(x) - self.bounds[0]) / self.res).round().astype(int)
    def _free(self, x, z):
        i, j = self._ij(x, z); ok = (i >= 0) & (j >= 0) & (i < self.occ.shape[0]) & (j < self.occ.shape[1]); i, j = np.clip(i, 0, self.occ.shape[0] - 1), np.clip(j, 0, self.occ.shape[1] - 1); return ok & (self.occ[i, j] == 0)
    def _mark(self, x, z, v=1):
        i, j = self._ij(np.ravel(x), np.ravel(z)); ok = (i >= 0) & (j >= 0) & (i < self.occ.shape[0]) & (j < self.occ.shape[1]); self.occ[i[ok], j[ok]] = np.maximum(self.occ[i[ok], j[ok]], v)

    def water(self, rings, margin=9.0):
        """Everything outside the land rings (positive area = a hole in the land) is closed to buildings, with a margin along the shore."""
        from PIL import Image, ImageDraw, ImageFilter
        h, w = self.occ.shape; im = Image.new("L", (w, h), 0); d = ImageDraw.Draw(im); px = lambda r: [((x - self.bounds[0]) / self.res, (z - self.bounds[1]) / self.res) for x, z in r]
        area = lambda r: 0.5 * sum(r[i][0] * r[(i + 1) % len(r)][1] - r[(i + 1) % len(r)][0] * r[i][1] for i in range(len(r)))
        for r in sorted(rings, key=lambda r: -abs(area(r))): d.polygon(px(r), fill=255 if area(r) < 0 else 0)
        k = int(margin / self.res) * 2 + 1; im = im.filter(ImageFilter.MinFilter(k)); self.land = np.array(im) > 0; self.occ[~self.land] = 2

    def close_roads(self, extra=1.0):
        for st in self.streets:
            c = st.curve; f = self.geo[st.profile]["formation"] + extra; ss = np.arange(0.0, c.length, 1.5); x, z = np.interp(ss, c.s, c.x), np.interp(ss, c.s, c.z); dx, dz = np.gradient(x), np.gradient(z); l = np.hypot(dx, dz); dx, dz = dx / l, dz / l
            for o in np.arange(-f, f + 0.1, 1.4): self._mark(x + dz * o, z - dx * o, 3)
        for g in self.rings:
            r = g["r"] + 5.0; t = np.arange(-r, r, 1.5); gx, gz = np.meshgrid(t, t); k = gx ** 2 + gz ** 2 < r * r; self._mark(g["xz"][0] + gx[k], g["xz"][1] + gz[k], 3)

    def reserve(self, poly_x0z0x1z1): x0, z0, x1, z1 = poly_x0z0x1z1; gx, gz = np.meshgrid(np.arange(x0, x1, 1.5), np.arange(z0, z1, 1.5)); self._mark(gx, gz, 4)

    def _strips(self, st, ss, side, near, far):
        """_strip for many stations at once: one row of points per station (the same points, twenty times faster)."""
        c = st.curve; ss = np.asarray(ss, float); at = lambda q: (np.interp(q, c.s, c.x), np.interp(q, c.s, c.z)); x, z = at(ss); (ax, az), (bx, bz) = at(np.maximum(0.0, ss - 2.0)), at(np.minimum(c.length, ss + 2.0)); l = np.hypot(bx - ax, bz - az)
        rx, rz = (bz - az) / l * side, -(bx - ax) / l * side; o = np.arange(near, far, 1.6)[None, :]; return x[:, None] + rx[:, None] * o, z[:, None] + rz[:, None] * o

    def _strip(self, st, s, side, near, far):
        (x, z), (dx, dz) = st.curve.at(s), st.curve.dir(s); rx, rz = dz * side, -dx * side; o = np.arange(near, far, 1.6); return x + rx * o, z + rz * o

    def landmark(self, prop, w, d, street, near, side, setback, tag, clear=2.0):
        """One building at the station of `street` nearest to a point, facing the street: a frontage rule of exactly one lot."""
        best = None
        for st in self.streets:
            if st.src != street and st.id != street: continue
            s, dist, _ = st.curve.nearest(near)
            if best is None or dist < best[1]: best = (st, dist, s)
        st, _, s = best; f = self.geo[st.profile]["formation"]; w2 = w / 2 + clear; s = min(max(s, w2 + 14.0), st.curve.length - w2 - 14.0)
        for shift in sorted(np.arange(-90, 91, 3.0), key=abs):
            a = s + shift
            if a < w2 + 12 or a > st.curve.length - w2 - 12: continue
            if all(self._free(*self._strip(st, a + k, side, f + 3.3, f + setback + d + 2.0)).all() for k in np.arange(-w2, w2 + 0.1, 2.0)): break
        else: self.warn.append("no room for %s on %s" % (prop, street)); return None
        for k in np.arange(-w2, w2 + 0.1, 1.5): self._mark(*self._strip(st, a + k, side, f, f + setback + d + 2.0), 5)
        rid = "lm_" + tag; mix = [dict(prop=prop, weight=1.0, widthM=round(w, 2), depthM=round(d, 2), tag=tag)]
        self.rules.append(dict(id=rid, corridor=self.id if st.main else st.id, side="right" if side > 0 else "left", sFrom=round(a - w / 2 - 0.6, 1), sTo=round(a + w / 2 + 0.6, 1), setbackMin=setback, setbackMax=setback, gapMin=0.0, gapMax=0.0, blockLength=600.0, blockMargin=0.0, presence=1.0, clearance=0.5, yawJitterDeg=0.0, fixedDensity=True, mix=mix))
        return st.curve.at(a)

    def fuel(self, most=9, apart=1300.0):
        """Petrol stations with working pumps (the game refuels at any prop with fuel sockets): along the main road and the big streets, on both sides, never closer together than `apart`. Placed before the houses, so each has its whole lot."""
        size = {"kano_fuel_station_large_a": (46.82, 36.15), "kano_fuel_station_medium_a": (32.44, 26.14), "rg_ngn_fuel_station_small_a": (20.44, 16.12)}; got = []
        big = sorted((st for st in self.streets if (st.left or st.right or st.main) and st.curve.length > 400.0), key=lambda st: (not st.main, -self.geo[st.profile]["formation"], -st.curve.length))
        for st in big:
            s, side, room = 260.0, 1 if len(got) % 2 == 0 else -1, len(got) + (5 if st.main else 2)
            while s < st.curve.length - 200.0 and len(got) < min(most, room):
                xz = st.curve.at(s); flat = all(abs(st.curve.height(s + k) - Y) < 0.3 for k in range(-130, 131, 26)); far = all(math.hypot(xz[0] - x, xz[1] - z) > apart for x, z in got); placed = None
                if flat and far:
                    for sd in (side, -side):
                        for prop in [list(size)[(len(got) + k) % 3] for k in (0, 1, 2)] if len(got) % 3 else list(size):
                            n = len(self.warn); placed = self.landmark(prop, *size[prop], st.id, xz, sd, 4.0, "fuel_%d" % len(got)); del self.warn[n:]
                            if placed: break
                        if placed: break
                if placed: got.append(placed); side = -side; s += apart
                else: s += 90.0
        if len(got) < 3: self.warn.append("only %d petrol stations" % len(got))
        return got

    def fabric(self, styles, shortest=24.0):
        """Buildings along both sides of every street whose `left`/`right` names a style: a dict(mix, setback, gap, block, presence, anchors, every). Streets given earlier choose first; a stretch is used where the whole depth is free."""
        self.stations = self.fuel()
        for st in self.streets:
            for side, key in ((1, st.right), (-1, st.left)):
                for style in (key if isinstance(key, (list, tuple)) else [key]):
                    if not style: continue
                    style, stretch = (style[0], style[1:]) if isinstance(style, tuple) else (style, None)     # ("ikoyi", from, to): this style only between two stations
                    deep = styles[style].get("rows", 1)
                    for rows in range(min(4, deep + 1) if deep > 1 else 1, 0, -1): self._line(st, side, style, styles[style], shortest, rows, stretch)

    def infill(self, styles, name, shortest=24.0):
        """Fills what is still open along every street with the houses of one style: the gaps between the named stretches, and the sides that have no style (owner, 27 December 2026: a city shows buildings, not open ground). Reserved ground (parks, lawns, yards) stays open."""
        q = dict(styles[name], anchors=None); q["margin"] = q.get("margin", 1.0) + 3.0      # a little further from the neighbours: these stretches end where another one begins
        for st in self.streets:
            if st.profile == "kano_expressway": continue
            for side in (1, -1):
                for rows in (2, 1): self._line(st, side, name, q, shortest, rows)

    def _line(self, st, side, name, q, shortest, rows=1, stretch=None):
        f = self.geo[st.profile]["formation"]; lots = q["mix"] + (q.get("anchors") or []); depth = max(l["depthM"] for l in lots); far = f + q["setback"][1] + depth * rows + 3.0 * (rows - 1) + 1.5; near = f + 3.3; L = st.curve.length
        grid = np.arange(0.0, L + 0.1, 2.0); ok = (np.abs(np.interp(grid, st.curve.s, st.curve.y) - Y) < 0.6) & self._free(*self._strips(st, grid, side, near, far)).all(axis=1); i = 0; n = 0
        if stretch: ok &= (grid >= stretch[0]) & (grid <= stretch[1])
        d = lambda q: np.array([np.interp(np.minimum(L, q + 2.0), st.curve.s, v) - np.interp(np.maximum(0.0, q - 2.0), st.curve.s, v) for v in (st.curve.x, st.curve.z)]); a, b = d(np.maximum(0.0, grid - 14.0)), d(np.minimum(L, grid + 14.0)); a, b = a / np.hypot(*a), b / np.hypot(*b)
        t = a[0] * b[1] - a[1] * b[0]; bend = np.maximum(0.0, t * -side / 28.0)
        for k in np.flatnonzero((t * -side > 0) & (np.abs(t) > 28.0 / (far * 2.0 + 30.0))): ok[max(0, k - 5):k + 6] = False                                     # inside a tight bend the lots of neighbouring stretches would turn into each other
        need = max(shortest, min(l["widthM"] for l in q["mix"]) + 4.0)
        while i < len(grid):
            if not ok[i]: i += 1; continue
            j = i
            while j + 1 < len(grid) and ok[j + 1]: j += 1
            trim = 1.0 if rows < 3 else 5.0      # the back rows of two deep stretches on either side of a bend come towards each other: their ends stay further apart
            s0, s1 = grid[i] + trim, grid[j] - trim
            if rows > max(2, q.get("rows", 1)) and float(bend[max(0, i - 40):j + 41].max()) > 0.0022: i = j + 1; continue      # the extra row only on straight streets: round a bend the back rows of two stretches would meet
            if s1 - s0 >= need:
                over = 12.0 if rows > 1 else 0.0      # the back rows reach past the end of their stretch where the road bends: that ground is theirs too
                self._mark(*self._strips(st, np.arange(max(0.0, s0 - over), min(L, s1 + over), 1.5), side, f, far - 1.0), 6)
                anch = q.get("anchors") if s1 - s0 > 1.3 * q["block"] else None
                turn = round(min(38.0 - q["gap"][1], max(0.0, 1.7 * (0.5 + 0.5 * rows) * float(bend[i:j + 1].max()) * depth * max(l["widthM"] for l in q["mix"]) - q["gap"][0])), 1)      # on the inside of a bend the backs of wide lots lean towards each other: they stand further apart there
                r = dict(id="fr%d" % len(self.rules), corridor=self.id if st.main else st.id, side="right" if side > 0 else "left", sFrom=round(s0, 1), sTo=round(s1, 1), setbackMin=q["setback"][0], setbackMax=q["setback"][1], gapMin=q["gap"][0] + turn, gapMax=q["gap"][1] + turn, blockLength=float(q["block"]), blockMargin=round(q.get("margin", 1.0) + 11.0 * far * float(bend[i:j + 1].max()), 1), presence=q["presence"], clearance=min(2.5, q["setback"][0] - 0.5), fixedDensity=bool(q.get("fixed")), maxHeightRange=1.6, yawJitterDeg=q.get("jitter", 0.8), mix=q["mix"])
                if rows > 1: r["rows"] = rows; r["rowGap"] = 3.0
                if anch: r["anchors"] = anch; r["anchorEveryBlocks"] = q["every"]
                self.rules.append(r); n += 1
            i = j + 1

    # ---------------------------------------------------------------- the file
    def cp(self, st, i, x, z, y): return dict(id="%s_%d" % (st.id, i), x=round(x, 2), z=round(z, 2), elevation=round(y, 2), zone=st.zone, surface=st.surface, profile=st.profile)

    def roads(self):
        out = []
        for st in self.streets:
            if st.main: continue
            out.append(dict(id=st.id, name=st.name, role=st.role, controlPoints=[self.cp(st, i, x, z, Y if st.ys is None else st.ys[i]) for i, (x, z) in enumerate(st.pts)],
                            decks=[dict(id="%s_deck%d" % (st.id, i), name=st.name, startS=round(a, 1), endS=round(b - 0.2, 1), valleyDepth=0.0, deckThickness=1.4, pierSpacing=30.0, pierGaps=[], overRoad=True) for i, (a, b) in enumerate(st.decks)], joins=st.joins))
        return out

    def ring_lights(self):
        """Street lights round the roundabouts made by `roundabouts`."""
        out = []
        for g in self.rings:
            if not g.get("auto"): continue
            q = self.geo[g["design"]["profile"]]; L = 2 * math.pi * (g["design"]["radius"] + q["formation"]); n = max(6, round(L / 34.0))
            out += [dict(id="%s_light%d" % (g["id"], k), prop="aro_streetlight_arm_single_a", text="", corridor=g["id"], s=round((k + 0.5) * L / n, 2), lateral=round(q["formation"] + 0.6, 2), yawDeg=-90.0, scale=1.0) for k in range(n)]
        return out

    def ring_specs(self):
        out = []
        for g in self.rings:
            q = g["design"]; y = round(Y - self.geo[q["profile"]]["edge_drop"], 4)
            out.append(dict(id=g["id"], name=g["name"], design=q["design"], profile=q["profile"], x=round(g["xz"][0], 3), z=round(g["xz"][1], 3), elevation=y, attachTo="", attachEnd="end", radius=q["radius"], apron=q["apron"], island=q["island"], zone="urban", surface="good", flare=q["flare"], mouthScale=q["mouth"],
                            splitterLength=q["splitter"][0], splitterWidth=q["splitter"][1], yieldLines=True, zebra=True, legs=[], connect=g["connect"], props=[dict(id=a, prop=b, text="", x=x, z=z, yawDeg=w, scale=1.0) for a, b, x, z, w in q.get("props", [])]))
        return out


FRONTAGE_DEFAULTS = dict(zones="", profiles="", side="both", setbackMin=5.0, setbackMax=9.0, gapMin=1.5, gapMax=6.0, blockLength=120.0, blockMargin=3.0, presence=0.9, clearance=2.5, maxHeightRange=1.6, yawJitterDeg=1.5, fixedDensity=False, rows=1, rowGap=8.0, anchorEveryBlocks=0, anchorPhase=-1)


def write(route, path):
    """Packs the building lists (each list once, rules name it), leaves out the engine's defaults, writes one compact line."""
    ids, mixes = {}, []
    def name(lots):
        key = json.dumps(lots, sort_keys=True)
        if key not in ids: ids[key] = "m%02d" % len(ids); mixes.append(dict(id=ids[key], lots=lots))
        return ids[key]
    fr = []
    for f in route["frontage"]:
        g = {k: v for k, v in f.items() if k not in ("mix", "anchors") and not (k in FRONTAGE_DEFAULTS and FRONTAGE_DEFAULTS[k] == v)}; g["mixId"] = name(f["mix"])
        if f.get("anchors"): g["anchorsId"] = name(f["anchors"])
        fr.append(g)
    route = dict(route, frontage=fr, mixes=mixes)
    # the far skyline to the metre: it is only seen from beyond the loaded chunks, and it is the biggest part of a city's file
    if route.get("skyline"): route["skyline"] = [dict(q, at=[round(v, 1) if i % 4 == 1 else round(v) for i, v in enumerate(q["at"])]) for q in route["skyline"]]
    text = json.dumps(route, separators=(",", ":"), ensure_ascii=False) + "\n"; Path(path).write_text(text); pack(path); return len(text)


def pack(path):
    """The shipped copy beside the game's other routes: gzip without a date or a name, so the same text always gives the same file here."""
    import gzip
    out = ROUTES / (Path(path).name[:-len(".json")] + ".bytes"); data = Path(path).read_bytes()
    if out.is_file() and gzip.decompress(out.read_bytes()) == data: return
    out.write_bytes(gzip.compress(data, 9, mtime=0))


def picture(city, path, scale=0.5, extra=()):
    """A plan of what was generated, for checking: water, roads, building strips by rule."""
    from PIL import Image, ImageDraw
    x0, z0, x1, z1 = city.bounds; col = {0: (196, 190, 170), 1: (0, 0, 0), 2: (120, 165, 200), 3: (90, 90, 95), 4: (160, 200, 140), 5: (200, 60, 60), 6: (170, 120, 90)}; a = np.zeros(city.occ.shape + (3,), np.uint8)
    for k, v in col.items(): a[city.occ == k] = v
    im = Image.fromarray(a[::-1]).convert("RGB"); im = im.resize((int((x1 - x0) * scale), int((z1 - z0) * scale))); d = ImageDraw.Draw(im); q = lambda p: ((p[0] - x0) * scale, (z1 - p[1]) * scale)
    for st in city.streets:
        d.line([q(p) for p in zip(st.curve.x, st.curve.z)], fill=(255, 220, 60) if st.main else (255, 255, 255), width=3 if st.main else 1)
        for j in st.joins: p = q(st.curve.at(0 if j["end"] == "start" else st.curve.length)); d.ellipse((p[0] - 2, p[1] - 2, p[0] + 2, p[1] + 2), fill=(255, 0, 0))
    for g in city.rings: p = q(g["xz"]); r = g["r"] * scale; d.ellipse((p[0] - r, p[1] - r, p[0] + r, p[1] + r), outline=(255, 255, 255))
    for t, p in extra: p = q(p); d.text(p, t, fill=(255, 0, 0))
    im.save(path)
