"""The vehicle file (<id>.bytes) read by ARO.NetCore.VehicleAsset. Little-endian, VERSION 1:
"AROV", u16 version, str id, str name, str credit;
u16 points: str name, f32 x y z, f32 pitch yaw (degrees);
u16 wheels: u8 left, u8 steer, u8 drive, f32 x y z (hub), f32 radius, f32 width;
u16 meshes: str node, u8 role, u8 lod, f32 pivot x y z, f32 axis x y z, u32 vertices, u32 indices, u8 skinned; f32 size (half extent); i16 pos[3v] (x size/32767); i8 nrm[3v]; u8 col[4v]; u8 par[4v]; u8 has uv, then u16 half uv[2v]; when skinned u8 bone[4v], u8 weight[4v]; u16 or u32 idx;
u16 bones: str name, f32 x y z (joint in the vehicle);
u16 images: str name, u32 bytes, PNG.
str = u8 length and UTF-8. Axes of the game: x right, y up, z forward, metres."""
from __future__ import annotations
import struct
import numpy as np

VERSION = 1
ROLES = ["body", "glass", "wheel", "steering", "head", "brake", "reverse", "left", "right", "driver", "driver_head", "screen", "hub", "needle_speed", "needle_rpm"]


def _s(t):
    b = t.encode(); assert len(b) < 256, t; return struct.pack("<B", len(b)) + b


def write(path, v):
    b = bytearray(b"AROV" + struct.pack("<H", VERSION) + _s(v["id"]) + _s(v["name"]) + _s(v["credit"]))
    b += struct.pack("<H", len(v["points"]))
    for name, p, r in v["points"]: b += _s(name) + struct.pack("<5f", *p, *r)
    b += struct.pack("<H", len(v["wheels"]))
    for w in v["wheels"]: b += struct.pack("<3B5f", bool(w["left"]), bool(w["steer"]), bool(w["drive"]), *w["hub"], w["radius"], w["width"])
    b += struct.pack("<H", len(v["meshes"]))
    for m in v["meshes"]:
        d = m["data"]; n = len(d["pos"]); skinned = "bone" in d
        b += _s(m["node"]) + struct.pack("<BB6fIIB", ROLES.index(m["role"]), m["lod"], *m.get("pivot", (0, 0, 0)), *m.get("axis", (0, 0, 1)), n, len(d["idx"]), skinned)
        ext = float(max(np.abs(d["pos"]).max(), 0.01)); uv = m["role"] == "screen"
        b += struct.pack("<f", ext) + np.round(d["pos"] / ext * 32767).astype("<i2").tobytes(); b += d["nrm"].astype(np.int8).tobytes(); b += d["col"].tobytes(); b += d["par"].tobytes(); b += struct.pack("<B", uv)
        if uv: b += d["uv"].astype("<f2").tobytes()
        if skinned: b += d["bone"].astype(np.uint8).tobytes() + d["weight"].astype(np.uint8).tobytes()
        b += d["idx"].astype("<u2" if n < 65536 else "<u4").tobytes()
    b += struct.pack("<H", len(v["bones"]))
    for name, p in v["bones"]: b += _s(name) + struct.pack("<3f", *p)
    b += struct.pack("<H", len(v["images"]))
    for name, png in v["images"]: b += _s(name) + struct.pack("<I", len(png)) + png
    open(path, "wb").write(bytes(b)); return len(b)
