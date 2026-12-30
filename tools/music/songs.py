"""The game's own songs, written for African Roads Online (docs/CAR_SCREEN.md, "Music"). Each function returns the finished sound as (2, n). The tunes are new; no recording and no known melody is used.
Usage: python3 songs.py <out-dir> [song ...]       writes <song>.mp3 (needs numpy and ffmpeg) and manifest.json"""
import hashlib, json, os, subprocess, sys
import numpy as np
from band import *


def tune(song, part, make, bar, notes, v=1.0, up=0, **k):
    """notes: (step, note, length in steps[, loudness]); steps may run over several bars."""
    for q in notes: song.note(part, bar, q[0], make, q[1] + up, q[2], v=v * (q[3] if len(q) > 3 else 1), **k)
def chord(song, part, make, bar, s, notes, steps, v=1.0, roll=0.0, **k):
    for i, n in enumerate(notes): song.note(part, bar, s + i * roll, make, n, steps, v=v, **k)


def eko_by_evening():
    """Afrobeats: a warm evening drive over the water."""
    s = Song(103, 54, 0.10, 11)
    for a in (('kick', 1.0, 0, 0.02), ('snare', 0.62, 0.05, 0.16), ('rim', 0.50, -0.28, 0.14), ('shaker', 0.62, 0.38, 0.05), ('perc', 0.58, -0.42, 0.18), ('bell', 0.34, 0.5, 0.18)): s.part(*a)
    s.part('bass', 0.92, 0, 0.0, 0.45); s.part('keys', 0.60, -0.15, 0.22, 0.35); s.part('pad', 0.62, 0.1, 0.35, 0.6); s.part('gtr', 0.60, 0.42, 0.24); s.part('mar', 0.52, -0.48, 0.26); s.part('flute', 0.66, 0.06, 0.34); s.part('lead', 0.42, -0.08, 0.30)
    ch = [(53, 57, 60, 64), (55, 59, 62, 64), (57, 60, 64, 67), (52, 55, 59, 62)]; root = [41, 43, 45, 40]
    hook = [(0, 76, 2), (3, 79, 2), (6, 81, 3), (10, 79, 2), (12, 76, 3), (16, 74, 2), (19, 76, 3), (24, 74, 2), (26, 72, 2), (28, 69, 4), (32, 72, 2), (35, 74, 2), (38, 76, 4), (44, 79, 2), (46, 81, 2), (49, 79, 2), (52, 76, 2), (56, 74, 2), (58, 76, 5)]
    reply = [(6, 72, 2), (8, 74, 2), (10, 76, 4), (22, 74, 2), (24, 71, 2), (26, 74, 4), (38, 76, 2), (40, 74, 2), (42, 72, 2), (44, 69, 4), (54, 67, 2), (56, 69, 2), (58, 71, 5)]
    verse = [(2, 69, 2), (4, 72, 2), (7, 72, 1), (8, 74, 3), (12, 72, 3), (18, 71, 2), (20, 74, 2), (23, 74, 1), (24, 76, 3), (28, 74, 3), (34, 76, 2), (36, 79, 2), (39, 76, 1), (40, 74, 3), (44, 72, 3), (50, 71, 2), (52, 69, 2), (54, 67, 2), (56, 69, 6)]
    for b in range(54):
        c, r = ch[b % 4], root[b % 4]; intro, brk, out = b < 4, 28 <= b < 32, b >= 50; full = not intro and not brk
        if full or b == 3:
            for q, v in ((0, 1), (7, 0.62), (8, 0.9), (14, 0.45)): s.hit('kick', b, q, kick, v=v)
            for q, v in ((4, 0.55), (12, 1)): s.hit('snare', b, q, snare, v=v); s.hit('snare', b, q, clap, v=v * 0.7)
        if b >= 2 and not out:
            for q, v in ((0, 1), (3, 0.8), (6, 0.95), (10, 0.8), (12, 0.9)): s.hit('rim', b, q, rim, v=v)
        for q in range(16): s.hit('shaker', b, q, shaker, 1.0, 0.075, q % 4, v=(0.45, 0.32, 0.95, 0.4)[q % 4] * (0.6 if intro or brk else 1))
        if b >= 4:
            for q, n, v, sl in ((2, 62, 0.6, True), (5, 57, 0.7, False), (9, 62, 0.5, True), (11, 57, 0.8, False), (13, 55, 0.7, False), (15, 62, 0.5, True)): s.hit('perc', b, q, conga, n, 1.0, sl, v=v)
        if b % 8 == 7: tune(s, 'perc', lambda n, d: talking(n, n + 6), b, [(8, 55, 2), (10, 55, 2, 0.8), (12, 58, 2), (14, 60, 2)], 0.8)
        if full:
            for q, n, d, v in ((0, r, 3, 1), (3, r, 2, 0.7), (6, r + 7, 2, 0.8), (8, r + 12, 2, 0.75), (10, r, 3, 0.95), (14, r + 7, 1.6, 0.7)): s.note('bass', b, q, bass, n, d, v)
        chord(s, 'pad', pad, b, 0, c, 15.5, 0.9 if intro or brk else 0.6)
        for q, d, v in ((0, 2.5, 0.8), (3, 1.2, 0.5), (6, 3, 0.75), (11, 1.2, 0.5), (14, 2, 0.6)): chord(s, 'keys', keys, b, q, c, d, v * 0.55, 0.04)
        if b >= 12 and not brk:
            for i, q in enumerate((0, 2, 3, 5, 6, 8, 10, 11, 13, 14)): s.note('gtr', b, q, guitar, c[(i * 2 + 1) % 4] + 12, 1.5, 0.62 if i % 3 else 0.85)
        if 20 <= b < 28 or 36 <= b < 50:
            for i, q in enumerate((1, 4, 7, 9, 12, 15)): s.note('mar', b, q, marimba, c[(3 - i) % 4] + 24 - (12 if i % 2 else 0), 1, 0.6)
    for b in (4, 36): tune(s, 'flute', flute, b, verse, 0.9, slide=0.5)
    for b in (12, 20, 32, 40, 44): tune(s, 'flute', flute, b, hook, 1.0, slide=0.6)
    for b in (20, 40, 44): tune(s, 'lead', lead, b, hook, 0.55, -12)
    for b in (8, 16, 24): tune(s, 'lead', lead, b, reply, 0.75)
    tune(s, 'flute', flute, 28, reply, 0.9, 0, slide=0.8); tune(s, 'flute', flute, 50, [(0, 76, 3), (4, 74, 3), (8, 72, 3), (12, 69, 12)], 0.8, slide=0.6)
    return s.mix(tilt=8.5)


def palm_wine_road():
    """Highlife: two guitars that talk to each other, a walking bass and horns."""
    s = Song(114, 58, 0.06, 12)
    for a in (('kick', 0.66, 0, 0.03), ('snare', 0.34, 0.08, 0.16), ('shaker', 0.55, 0.45, 0.06), ('conga', 0.62, -0.38, 0.16), ('bell', 0.42, 0.52, 0.16)): s.part(*a)
    s.part('bass', 0.90, 0, 0.0, 0.2); s.part('g1', 0.74, -0.46, 0.20); s.part('g2', 0.66, 0.46, 0.20); s.part('organ', 0.34, 0.12, 0.25); s.part('horn', 0.60, 0.10, 0.26); s.part('horn2', 0.46, -0.16, 0.26)
    G, C, D = (67, 71, 74, 76), (67, 72, 76, 79), (69, 74, 78, 81); way = [G, C, D, G]; root = [43, 48, 50, 43]
    one = {0: [(0, 74, 2), (2, 71, 2), (4, 67, 2), (6, 71, 2), (8, 74, 2), (10, 76, 2), (12, 74, 2), (14, 71, 2)], 1: [(0, 76, 2), (2, 72, 2), (4, 67, 2), (6, 72, 2), (8, 76, 2), (10, 79, 2), (12, 76, 2), (14, 72, 2)], 2: [(0, 78, 2), (2, 74, 2), (4, 69, 2), (6, 74, 2), (8, 78, 2), (10, 81, 2), (12, 78, 2), (14, 76, 2)], 3: [(0, 74, 2), (2, 71, 2), (4, 74, 2), (6, 76, 2), (8, 74, 2), (10, 71, 2), (12, 69, 2), (14, 71, 2)]}
    two = {0: [(1, 59, 1), (3, 62, 1), (6, 67, 2), (9, 59, 1), (11, 62, 1), (14, 64, 2)], 1: [(1, 60, 1), (3, 64, 1), (6, 67, 2), (9, 60, 1), (11, 64, 1), (14, 69, 2)], 2: [(1, 62, 1), (3, 66, 1), (6, 69, 2), (9, 62, 1), (11, 66, 1), (14, 67, 2)], 3: [(1, 59, 1), (3, 62, 1), (6, 67, 2), (9, 64, 1), (11, 62, 1), (14, 59, 2)]}
    song = [(0, 74, 3), (4, 74, 1), (6, 76, 2), (8, 79, 4), (14, 78, 2), (16, 76, 4), (22, 74, 2), (24, 72, 5), (32, 74, 3), (36, 76, 1), (38, 78, 2), (40, 81, 4), (46, 79, 2), (48, 79, 3), (52, 76, 2), (54, 74, 2), (56, 71, 2), (58, 74, 5)]
    answer = [(6, 79, 1), (7, 79, 1), (8, 83, 3), (12, 81, 2), (14, 79, 2), (22, 79, 1), (23, 79, 1), (24, 84, 3), (28, 83, 2), (30, 81, 2), (38, 81, 1), (39, 81, 1), (40, 86, 3), (44, 84, 2), (46, 81, 2), (48, 83, 2), (50, 81, 2), (52, 79, 6)]
    solo = [(0, 83, 1), (1, 81, 1), (2, 79, 2), (4, 81, 1), (5, 79, 1), (6, 76, 2), (8, 74, 2), (10, 76, 2), (12, 79, 4), (16, 84, 1), (17, 83, 1), (18, 81, 2), (20, 79, 2), (22, 76, 2), (24, 79, 2), (26, 81, 2), (28, 79, 3), (32, 86, 2), (34, 84, 1), (35, 83, 1), (36, 81, 2), (38, 78, 2), (40, 81, 2), (42, 83, 2), (44, 81, 3), (48, 83, 2), (50, 79, 2), (52, 76, 1), (53, 74, 1), (54, 71, 2), (56, 74, 2), (58, 67, 5)]
    for b in range(58):
        i = b % 4; r = root[i]; intro, brk, out = b < 4, 34 <= b < 38, b >= 56
        if not intro and not out:
            for q in (0, 4, 8, 12): s.hit('kick', b, q, kick, 1.0, 52, 0.22, v=0.8 if not brk else 0.4)
            for q, v in ((4, 0.8), (12, 0.9), (15, 0.35)): s.hit('snare', b, q, rim if brk else snare, v=v)
        if not out:
            for q, v in ((0, 1), (3, 0.8), (6, 0.9), (10, 0.8), (12, 0.95)): s.hit('bell', b, q, bell, 81 if q in (0, 6, 12) else 86, v=v)
            for q in range(0, 16): s.hit('shaker', b, q, shekere if q % 4 == 2 else shaker, v=(0.35, 0.28, 0.8, 0.3)[q % 4])
        if b >= 2 and not out:
            for q, n, v, sl in ((0, 58, 0.6, False), (3, 63, 0.6, True), (4, 58, 0.45, False), (6, 63, 0.9, False), (7, 63, 0.8, False), (10, 63, 0.6, True), (12, 58, 0.5, False), (14, 65, 0.85, False), (15, 65, 0.7, False)): s.hit('conga', b, q, conga, n, 1.0, sl, v=v)
        if b >= 4 and not out: tune(s, 'bass', bass, b, [(0, r, 3), (4, r + 7, 2, 0.85), (6, r + 4, 1.6, 0.7), (8, r + 7, 2.4, 0.9), (11, r + 9, 1, 0.65), (12, r + 7, 2, 0.8), (14, r + 4, 1.6, 0.7)], 0.95, dirt=1.0, cut=520)
        if not out: tune(s, 'g1', guitar, b, one[i], 0.8)
        if b >= 2 and not out: tune(s, 'g2', guitar, b, two[i], 0.9)
        if b >= 12 and not brk and not out: chord(s, 'organ', organ, b, 2, way[i][:3], 1.2, 0.5); chord(s, 'organ', organ, b, 10, way[i][:3], 1.2, 0.5)
    for b in (8, 16, 38, 46, 50): tune(s, 'horn', horns, b, song, 1.0); tune(s, 'horn2', horns, b, song, 0.8, -12)
    for b in (12, 20, 42): tune(s, 'horn', horns, b, answer, 0.9, -12)
    for b in (24, 30): tune(s, 'g1', guitar, b, solo, 1.25)
    chord(s, 'g1', guitar, 56, 0, (55, 62, 67, 71, 74), 20, 0.9, 0.35); chord(s, 'horn', horns, 56, 0, (62, 67, 71), 8, 0.6); s.note('bass', 56, 0, bass, 43, 10, 0.9)
    return s.mix()


def arewa_lights():
    """The north: talking drums, calabash and a one-string fiddle over a slow modern beat."""
    s = Song(94, 48, 0.0, 13)
    for a in (('kick', 0.95, 0, 0.03), ('clap', 0.56, 0, 0.26), ('cala', 0.62, 0.30, 0.18), ('talk', 0.86, -0.30, 0.20), ('talk2', 0.62, 0.40, 0.22), ('shaker', 0.48, 0.48, 0.08)): s.part(*a)
    s.part('bass', 0.90, 0, 0, 0.4); s.part('pad', 0.74, 0, 0.45, 0.35); s.part('fid', 0.72, 0.08, 0.32); s.part('flute', 0.60, -0.22, 0.42); s.part('gtr', 0.62, -0.44, 0.24); s.part('keys', 0.44, 0.34, 0.30)
    ch = [(50, 57, 62, 65), (50, 57, 60, 64), (48, 55, 60, 64), (46, 53, 58, 65)]; root = [38, 38, 36, 34]
    call = [(0, 74, 3), (3, 77, 1), (4, 74, 2), (6, 72, 2), (8, 74, 6), (16, 69, 2), (18, 72, 2), (20, 74, 2), (22, 72, 2), (24, 69, 6), (32, 77, 3), (35, 79, 1), (36, 77, 2), (38, 74, 2), (40, 72, 2), (42, 74, 5), (48, 72, 2), (50, 69, 2), (52, 67, 2), (54, 65, 2), (56, 62, 7)]
    high = [(0, 81, 4), (4, 79, 2), (6, 77, 2), (8, 79, 3), (11, 77, 1), (12, 74, 4), (18, 77, 2), (20, 79, 2), (22, 81, 2), (24, 79, 6), (32, 84, 4), (36, 81, 2), (38, 79, 2), (40, 81, 4), (44, 79, 2), (46, 77, 2), (48, 79, 2), (50, 77, 2), (52, 74, 4), (56, 74, 7)]
    rolls = [[(0, 52, 58, .9), (3, 57, 57, .6), (4, 57, 52, .7), (6, 52, 59, .9), (8, 59, 59, .55), (9, 59, 59, .5), (10, 59, 53, .8), (12, 52, 57, .9), (14, 57, 57, .5), (15, 57, 57, .5)], [(0, 52, 60, 1), (2, 60, 60, .5), (3, 60, 54, .7), (6, 52, 58, .85), (7, 58, 58, .5), (10, 58, 52, .8), (11, 52, 52, .5), (12, 52, 60, 1), (13, 60, 60, .55), (14, 60, 60, .6), (15, 60, 55, .7)]]
    for b in range(48):
        i = b % 4; c, r = ch[i], root[i]; beat = 8 <= b < 26 or 30 <= b < 46; soft = b < 8 or 26 <= b < 30
        if b < 46:
            for q, x, y, v in rolls[b % 2]:
                if b >= 2: s.hit('talk', b, q, talking, x, y, v=v)
            if b >= 12 and b % 2: [s.hit('talk2', b, q, talking, 64, 64 + k, 1.0, 0.24, v=0.8) for q, k in ((1, 3), (2.5, 0), (5, 4), (11, 3), (12.5, 0), (13.5, 5))]
            for q, n, v in ((0, 45, 1), (4, 57, 0.45), (6, 45, 0.7), (10, 45, 0.85), (12, 57, 0.5), (14, 57, 0.35)): s.hit('cala', b, q, conga, n, v=v * (0.8 if soft else 1))
            for q in range(0, 16, 1 if beat else 2): s.hit('shaker', b, q, shekere if q % 8 == 4 else shaker, v=(0.7, 0.28, 0.5, 0.3)[q % 4])
        if beat:
            for q, v in ((0, 1), (6, 0.7), (10, 0.85)): s.hit('kick', b, q, kick, 1.0, 44, 0.42, v=v)
            for q in (4, 12): s.hit('clap', b, q, clap, v=1)
            tune(s, 'bass', bass, b, [(0, r, 5), (6, r, 2, 0.75), (10, r + 12, 1.6, 0.6), (12, r + 7, 2, 0.7), (14, r + 10, 1.6, 0.6)], 0.95, cut=420)
        chord(s, 'pad', pad, b, 0, c, 15.5, 0.9 if soft else 0.62)
        if b >= 8 and b < 46:
            for k, q in enumerate((0, 3, 6, 8, 11, 14)): s.note('gtr', b, q, pluck, c[(k * 3 + 1) % 4] + 12, 2.5, 0.62, bright=0.55)
        if b >= 16 and beat: chord(s, 'keys', keys, b, 2, c[1:], 1.4, 0.5); chord(s, 'keys', keys, b, 8, c[1:], 1.4, 0.45)
    for b in (4, 12, 20, 34): tune(s, 'fid', fiddle, b, call, 1.0)
    for b in (16, 38): tune(s, 'fid', fiddle, b, high, 0.9, -12, slide=1.4); tune(s, 'flute', flute, b, high, 0.75, slide=0.8)
    for b in (26, 42): tune(s, 'flute', flute, b, call, 1.0, 12, slide=1.0)
    for b in (30,): tune(s, 'flute', flute, b, high, 0.9, slide=0.8)
    tune(s, 'fid', fiddle, 46, [(0, 74, 3), (3, 72, 2), (5, 69, 3), (8, 74, 12)], 0.9)
    return s.mix(tilt=8)


def danfo_rush():
    """Afro-funk of the seventies' kind: a guitar that never stops, organ stabs and a horn line."""
    s = Song(112, 56, 0.08, 14)
    for a in (('kick', 0.86, 0, 0.03), ('snare', 0.56, -0.06, 0.15), ('hat', 0.46, 0.34, 0.05), ('conga', 0.62, -0.46, 0.15), ('bell', 0.30, 0.55, 0.16), ('shek', 0.50, 0.44, 0.10)): s.part(*a)
    s.part('bass', 0.98, 0, 0, 0.2); s.part('g1', 0.66, -0.36, 0.12); s.part('g2', 0.56, 0.52, 0.14); s.part('organ', 0.44, -0.14, 0.22); s.part('h1', 0.62, 0.14, 0.24); s.part('h2', 0.50, -0.14, 0.24); s.part('sax', 0.60, 0.05, 0.28)
    line = [(0, 40, 2), (3, 40, 1, .7), (4, 43, 2), (7, 45, 2), (10, 47, 1.5), (12, 45, 1.5), (14, 43, 1.5), (16, 40, 2), (19, 40, 1, .7), (20, 45, 2), (23, 47, 2), (26, 50, 2), (29, 47, 1), (30, 45, 1.5)]
    chop = [(0, 64, 1), (2, 67, 1), (3, 64, 1, .6), (5, 71, 1), (6, 69, 1), (8, 67, 1), (10, 64, 1), (11, 62, 1, .6), (13, 64, 1), (14, 67, 1)]
    riff = [(0, 76, 1), (2, 76, 1), (3, 79, 2), (6, 78, 1), (7, 76, 3), (14, 74, 1), (15, 76, 1), (16, 78, 1), (18, 78, 1), (19, 81, 2), (22, 79, 1), (23, 76, 5)]
    riff2 = [(4, 83, 2), (6, 81, 1), (7, 79, 1), (8, 81, 4), (20, 79, 2), (22, 78, 1), (23, 76, 1), (24, 74, 1), (25, 76, 4)]
    solo = [(0, 76, 3), (3, 79, 1), (4, 81, 4), (10, 83, 1), (11, 81, 1), (12, 79, 2), (14, 76, 2), (17, 74, 1), (18, 76, 4), (24, 71, 2), (26, 74, 2), (28, 76, 3), (34, 83, 2), (36, 86, 3), (40, 83, 1), (41, 81, 1), (42, 79, 2), (44, 81, 4), (50, 79, 1), (51, 78, 1), (52, 76, 2), (54, 74, 2), (56, 71, 2), (58, 76, 5)]
    for b in range(56):
        brk, out = 32 <= b < 36, b >= 54; drums = b >= 2 and not out
        if drums:
            for q, v in ((0, 1), (3, 0.4), (6, 0.75), (10, 0.9), (13, 0.4)) if b % 2 == 0 else ((0, 1), (5, 0.45), (6, 0.7), (11, 0.85), (14, 0.5)): s.hit('kick', b, q, kick, 1.0, 50, 0.26, v=v)
            for q, v in ((4, 1), (7, 0.28), (9, 0.3), (12, 0.95), (15, 0.35)): s.hit('snare', b, q, snare, 1.0, 208, v=v * (0.5 if brk else 1))
            for q in range(16): s.hit('hat', b, q, hat, 1.0, q == 14 and b % 2 == 1, v=(0.8, 0.35, 0.6, 0.45)[q % 4])
        if not out:
            for q, v in ((0, 1), (2, 0.7), (4, 0.8), (7, 0.9), (9, 0.7), (11, 0.8), (14, 0.7)): s.hit('bell', b, q, bell, 88 if q in (0, 4, 7) else 83, v=v)
            for q in (0, 4, 8, 12): s.hit('shek', b, q, shekere, 1.0, q % 3, v=0.9); s.hit('shek', b, q + 2, shaker, v=0.7)
            for q, n, v, sl in ((1, 62, 0.4, True), (2, 62, 0.7, False), (4, 57, 0.7, False), (6, 62, 0.5, True), (8, 62, 0.6, False), (10, 57, 0.85, False), (11, 57, 0.7, False), (13, 62, 0.5, True), (15, 62, 0.8, False)): s.hit('conga', b, q, conga, n, 1.0, sl, v=v)
            tune(s, 'g1', guitar, b, chop, 0.78 if b % 2 == 0 else 0.7)
        if b % 2 == 0 and b >= 4 and not out: tune(s, 'bass', bass, b, line, 1.0, dirt=1.7, cut=800)
        if b >= 8 and not out:
            c = (59, 62, 64, 67) if b % 4 < 2 else (57, 61, 64, 67)
            for q, d, v in ((2, 1, 0.7), (5, 0.8, 0.5), (10, 1, 0.7), (13, 0.8, 0.5)): chord(s, 'g2', guitar, b, q, [n + 12 for n in c[1:]], d, v * 0.6, 0.03)
            if b >= 12: chord(s, 'organ', organ, b, 4, c, 1.2, 0.55); chord(s, 'organ', organ, b, 12, c, 2.6 if b % 2 else 1, 0.5)
    for b in list(range(12, 20, 2)) + list(range(28, 32, 2)) + list(range(44, 54, 2)): tune(s, 'h1', horns, b, riff, 0.95); tune(s, 'h2', horns, b, riff, 0.85, -12)
    for b in list(range(16, 20, 2)) + list(range(48, 54, 2)): tune(s, 'h1', horns, b, riff2, 0.7)
    for b in (20, 24, 36, 40): tune(s, 'sax', horns, b, solo, 1.05, -12 if b in (20, 36) else 0)
    chord(s, 'h1', horns, 54, 0, (64, 67, 71, 76), 6, 0.6); s.note('bass', 54, 0, bass, 40, 8, 1.0); chord(s, 'organ', organ, 54, 0, (52, 59, 64, 67), 14, 0.5)
    return s.mix(tilt=8.5)


def third_mainland():
    """A night on the long bridge: log drums, soft keys and shakers."""
    s = Song(112, 56, 0.12, 15)
    for a in (('kick', 0.92, 0, 0.02), ('clap', 0.36, 0.05, 0.22), ('rim', 0.36, -0.40, 0.20), ('shaker', 0.70, 0.36, 0.05), ('perc', 0.46, -0.46, 0.22)): s.part(*a)
    s.part('log', 1.0, 0, 0.05, 0.25); s.part('keys', 0.78, 0.0, 0.30, 0.45); s.part('pad', 0.66, 0, 0.45, 0.65); s.part('mar', 0.56, 0.44, 0.34); s.part('flute', 0.58, -0.12, 0.45); s.part('lead', 0.40, 0.14, 0.40)
    ch = [(50, 57, 61, 64, 66), (52, 56, 59, 62, 66), (49, 56, 59, 64), (54, 57, 61, 64, 68)]; root = [38, 40, 37, 42]
    logs = [[(0, 0, 1.6), (3, 0, 1), (6, 0, 1.6), (9, 12, 1), (10, 7, 1.6), (13, 0, 1), (14, 0, 1.6)], [(0, 0, 1.6), (3, 12, 1), (4, 0, 1.2), (7, 0, 1), (10, 7, 1.6), (12, 12, 1), (13, 10, 1), (14, 7, 1.6)]]
    air = [(0, 73, 4), (6, 76, 2), (8, 78, 6), (16, 76, 3), (20, 73, 2), (22, 71, 2), (24, 73, 7), (32, 69, 3), (36, 71, 2), (38, 73, 2), (40, 76, 6), (48, 73, 3), (52, 71, 2), (54, 69, 2), (56, 66, 7)]
    dance = [(0, 78, 1), (3, 76, 1), (6, 73, 2), (10, 76, 1), (12, 78, 2), (16, 80, 1), (19, 78, 1), (22, 76, 2), (26, 73, 1), (28, 76, 2), (32, 78, 1), (35, 76, 1), (38, 73, 2), (42, 71, 1), (44, 73, 2), (48, 76, 1), (51, 73, 1), (54, 71, 2), (58, 69, 1), (60, 73, 2)]
    for b in range(56):
        i = b % 4; c, r = ch[i], root[i]; drop = 12 <= b < 28 or 36 <= b < 52; intro, brk, out = b < 4, 28 <= b < 36, b >= 52
        if not intro and not (28 <= b < 32) and not out:
            for q in (0, 4, 8, 12): s.hit('kick', b, q, kick, 1.0, 46, 0.3, v=0.9)
        for q in range(16): s.hit('shaker', b, q, shaker, 1.0, 0.085, q % 4, v=(0.35, 0.4, 0.95, 0.5)[q % 4] * (0.5 if out or b < 2 else 1))
        if b >= 8 and not out:
            for q in (4, 12): s.hit('clap', b, q, clap, v=0.9)
            for q, v in ((3, 0.8), (6, 0.6), (11, 0.9), (14, 0.7)): s.hit('rim', b, q, rim, v=v)
            for q, n, v in ((2, 64, 0.6), (5, 59, 0.7), (7, 64, 0.5), (10, 59, 0.8), (15, 67, 0.6)): s.hit('perc', b, q, conga, n, v=v)
        if drop: tune(s, 'log', logdrum, b, [(q, r + n, d) for q, n, d in logs[b % 2]], 0.95)
        elif 6 <= b < 12 or 32 <= b < 36: tune(s, 'log', logdrum, b, [(0, r, 3), (10, r, 2)], 0.8)
        chord(s, 'pad', pad, b, 0, c, 15.5, 0.85 if intro or brk or out else 0.5)
        for q, d, v in ((0, 3.5, 0.8), (6, 2, 0.6), (11, 3, 0.65)): chord(s, 'keys', keys, b, q, c, d, v * 0.55, 0.06)
        if b >= 4 and not out:
            for k, q in enumerate((0, 3, 6, 8, 11, 14)): s.note('mar', b, q, marimba, c[(k * 2 + i) % len(c)] + 12, 1, 0.55)
    for b in (4, 20, 28, 44): tune(s, 'flute', flute, b, air, 0.95, slide=0.7)
    for b in (12, 16, 36, 40, 48): tune(s, 'lead', lead, b, dance, 0.8)
    for b in (24, 44): tune(s, 'lead', lead, b, air, 0.5, -12)
    return s.mix(tilt=11)


SONGS = {'eko-by-evening': (eko_by_evening, 'Eko by Evening'), 'palm-wine-road': (palm_wine_road, 'Palm Wine Road'), 'arewa-lights': (arewa_lights, 'Arewa Lights'), 'danfo-rush': (danfo_rush, 'Danfo Rush'), 'third-mainland': (third_mainland, 'Third Mainland')}
ARTIST = 'ARO Radio'


def make(name, out):
    f, title = SONGS[name]; x = f(); path = os.path.join(out, name + '.mp3')
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '2', '-i', '-', '-c:a', 'libmp3lame', '-b:a', '80k', '-metadata', 'title=' + title, '-metadata', 'artist=' + ARTIST, path], input=x.T.astype('<f4').tobytes(), check=True)
    # players pay for their data: small files, and a name that changes with the sound, so that a browser may keep a song for good
    final = name + '-' + hashlib.sha256(open(path, 'rb').read()).hexdigest()[:8] + '.mp3'; os.replace(path, os.path.join(out, final)); path = os.path.join(out, final)
    s = x.shape[1] / SR; print(f'{name}: {s:.0f} s, {os.path.getsize(path) / 1e6:.2f} MB'); return dict(file=final, title=title, artist=ARTIST, licence='Made for African Roads Online (tools/music)', source='tools/music/songs.py', seconds=round(s))


if __name__ == '__main__':
    from concurrent.futures import ProcessPoolExecutor
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); names = sys.argv[2:] or list(SONGS)
    with ProcessPoolExecutor() as ex: rows = list(ex.map(make, names, [out] * len(names)))
    json.dump({'songs': rows}, open(os.path.join(out, 'manifest.json'), 'w'), indent=1)
