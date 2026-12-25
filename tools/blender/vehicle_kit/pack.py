"""The vehicle file (<id>.bytes) read by ARO.NetCore.VehicleAsset. Little-endian, VERSION 2:
"AROV", u16 version, str id, str name, str credit;
u16 points: str name, f32 x y z, f32 pitch yaw (degrees);
u16 wheels: u8 left, u8 steer, u8 drive, f32 x y z (hub), f32 radius, f32 width;
u16 meshes: str node, u8 role, u8 lod, f32 pivot x y z, f32 axis x y z, u32 vertices, u32 indices, u8 skinned; f32 size (half extent); then the vertices and triangles as differences, which the
  web server's gzip squeezes to about half of what plain numbers need: planes(pos i16[v,3], x size/16383), planes(nrm i8[v,3]), planes(col u8[v,4]), planes(par u8[v,4]); u8 has uv, then u16 half uv[2v];
  when skinned planes(bone u8[v,4]), planes(weight u8[v,4]); indices u24, column by column, byte plane by byte plane, each as (the next unused vertex) - index, which is 0 for a new vertex.
  planes(a[v,c]) = column by column the difference to the vertex before, zigzag, low bytes first and then high bytes;
u16 bones: str name, f32 x y z (joint in the vehicle);
u16 images: str name, u32 bytes, PNG or JPEG ("dash" the dials or "dash50" the digital ones, "display" what the cabin screen shows until the game draws on it, "skin" the picture of a model that brought its looks as pictures: its near meshes have uv, -1 where a corner keeps its own colour).
str = u8 length and UTF-8. Axes of the game: x right, y up, z forward, metres."""
from __future__ import annotations
import struct
import numpy as np

VERSION = 2
ROLES = ["body", "glass", "wheel", "steering", "head", "brake", "reverse", "left", "right", "driver", "driver_head", "screen", "hub", "needle_speed", "needle_rpm", "display", "selector"]


def _s(t):
    b = t.encode(); assert len(b) < 256, t; return struct.pack("<B", len(b)) + b


def planes(a, bits):
    """Differences from one vertex to the next, small numbers with the sign folded in, stored column by column and byte by byte."""
    a = np.asarray(a).astype(np.int64); half, full = 1 << (bits - 1), 1 << bits; d = np.diff(a, axis=0, prepend=np.zeros((1, a.shape[1]), np.int64)); d = (d + half) % full - half; z = ((d << 1) ^ (d >> 63)).T.ravel()
    return b"".join(((z >> k) & 255).astype(np.uint8).tobytes() for k in range(0, bits, 8))


def unplanes(b, o, n, c, bits, signed):
    k = n * c; z = sum(np.frombuffer(b, np.uint8, k, o + i * k).astype(np.int64) << (8 * i) for i in range(bits // 8)); d = ((z >> 1) ^ -(z & 1)).reshape(c, n).T; a = np.cumsum(d, 0) % (1 << bits)
    if signed: a = np.where(a >= 1 << (bits - 1), a - (1 << bits), a)
    return a, o + k * (bits // 8)


def order(idx, n):
    """The vertices in the order the triangles first use them (unused ones go), and the triangles renumbered."""
    u, first = np.unique(idx, return_index=True); o = u[np.argsort(first)]; m = np.zeros(n, np.int64); m[o] = np.arange(len(o)); return o, m[idx]


def pack_idx(j):
    seen = np.maximum.accumulate(np.concatenate([[-1], j]))[:-1] + 1; t = (seen - j).reshape(-1, 3).T.ravel(); assert t.min() >= 0
    return b"".join(((t >> k) & 255).astype(np.uint8).tobytes() for k in (0, 8, 16))


def unpack_idx(b, o, ni):
    t = sum(np.frombuffer(b, np.uint8, ni, o + i * ni).astype(np.int64) << (8 * i) for i in range(3)).reshape(3, -1).T.ravel(); out = np.empty(ni, np.int64); nxt = 0
    for i, d in enumerate(t.tolist()):
        out[i] = nxt - d
        if d == 0: nxt += 1
    return out, o + 3 * ni


def write(path, v):
    b = bytearray(b"AROV" + struct.pack("<H", VERSION) + _s(v["id"]) + _s(v["name"]) + _s(v["credit"]))
    b += struct.pack("<H", len(v["points"]))
    for name, p, r in v["points"]: b += _s(name) + struct.pack("<5f", *p, *r)
    b += struct.pack("<H", len(v["wheels"]))
    for w in v["wheels"]: b += struct.pack("<3B5f", bool(w["left"]), bool(w["steer"]), bool(w["drive"]), *w["hub"], w["radius"], w["width"])
    b += struct.pack("<H", len(v["meshes"]))
    for m in v["meshes"]:
        d = m["data"]; skinned = "bone" in d; o, idx = order(np.asarray(d["idx"]).ravel(), len(d["pos"])); n = len(o)
        b += _s(m["node"]) + struct.pack("<BB6fIIB", ROLES.index(m["role"]), m["lod"], *m.get("pivot", (0, 0, 0)), *m.get("axis", (0, 0, 1)), n, len(idx), skinned)
        ext = float(max(np.abs(d["pos"]).max(), 0.01)); uv = m["role"] in ("screen", "display") or m.get("skin", False)
        b += struct.pack("<f", ext) + planes(np.round(d["pos"][o] / ext * 16383), 16) + planes(d["nrm"][o], 8) + planes(d["col"][o], 8) + planes(d["par"][o], 8) + struct.pack("<B", uv)
        if uv: b += d["uv"][o].astype("<f2").tobytes()
        if skinned: b += planes(d["bone"][o], 8) + planes(d["weight"][o], 8)
        b += pack_idx(idx)
    b += struct.pack("<H", len(v["bones"]))
    for name, p in v["bones"]: b += _s(name) + struct.pack("<3f", *p)
    b += struct.pack("<H", len(v["images"]))
    for name, png in v["images"]: b += _s(name) + struct.pack("<I", len(png)) + png
    open(path, "wb").write(bytes(b)); return len(b)
