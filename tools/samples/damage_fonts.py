#!/usr/bin/env python3
# The Damage Floaters sample's image fonts and sprites — com.xpturn.feedback/Samples~/GameFeelLabs/DamageFloaters/Fonts and
# Sprites are written here. A glyph is a centre-line skeleton (strokes of lines and arcs, or a 5 x 7 grid for the pixel
# skin); every layer of a skin (shadow, glow, outlines, fill, gloss, rim) is the skeleton swept by a pen of its own size,
# drawn at 4x and box-filtered down, and stacked into one RGBA picture. A skin's atlas holds the 42 characters of CHARS on
# shelves 1024 px wide with 4 px between glyphs; the digits share one advance (the widest digit's) and sit in its middle.
# The advance of a glyph keeps its fill clear of the next glyph's outline — TextMeshPro draws the glyph quads in order, so
# a later outline covers an earlier fill — and the tool refuses an atlas where any pair of glyphs breaks that. Inside a
# counter (a hole the fill closes round) the outlines together are INNER wide, so they do not fill it; the tool refuses an
# atlas where a vector glyph has fewer holes through its outlines that survive HOLE one-pixel peels than COUNTERS gives it.
#
#   damage_fonts.py [--out <DamageFloaters>] [--glyphs <dir>] [--check]
#   damage_fonts.py --assets [--unity <Unity binary>] [--project <dir>]
#
# Writing gives the PNGs and, in --glyphs, each skin's glyph table as JSON. --assets then makes the TMP font assets: a
# TextMeshPro-only Unity project (the dev project's TMP Essential Resources) runs DamageFonts/DamageFontsBuild.cs on the
# PNGs and tables, and the .asset files and the atlases' .meta come back beside the PNGs — an existing asset is rebuilt in
# place, so its GUID and its material's file ID stay. A sprite's .meta is the repository's (single sprite, the form
# 6000.3 and 6000.6 both leave as it is); a new sprite needs one.
#
# --check writes nothing: with Pillow 12.3.0 and numpy 2.2.6 the PNGs must be byte for byte the files; with other versions
# only their sizes are compared and a note says so. Either way each .asset's atlas size and glyph and character tables
# must match the tables made here. It lists what differs and exits 1.
#   pip3 install pillow==12.3.0 numpy==2.2.6
import argparse, io, json, math, os, re, shutil, subprocess, sys, tempfile

import numpy as np
import PIL
from PIL import Image, ImageDraw, ImageFilter

S = 4
CAP = 64
WIDTH = 1024
GUTTER = 4
SPRITE = 256
PILLOW, NUMPY = "12.3.0", "2.2.6"
LEFT = 0.0
GAP = 1.0
INNER = 0.04
HOLE = 3
CHARS = "0123456789,+-!% ABCDEFGHIJKLMNOPQRSTUVWXYZ"
# a 4's small triangle closes at these weights — its outline carries it
COUNTERS = dict(zip("0689ABDOPQR", (1, 1, 2, 1, 1, 2, 1, 1, 1, 1, 1)))
DIGITS = "0123456789"
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
SAMPLE = os.path.join(REPO, "com.xpturn.feedback", "Samples~", "GameFeelLabs", "DamageFloaters")
DEV_PROJECT = os.path.join(REPO, "tests", "FeedbackTests.6000.3")
BUILDER = os.path.join(HERE, "DamageFonts", "DamageFontsBuild.cs")
PREFS = "com.unity3d.UnityEditor5.x"
PREF_KEYS = ("LastUsedProjectPath", "kProjectBasePath", "kWorkspacePath")


def hexc(s, a=1.0):
    s = s.lstrip('#')
    return (int(s[0:2], 16) / 255, int(s[2:4], 16) / 255, int(s[4:6], 16) / 255, a)


def arc(cx, cy, rx, ry, a0, a1, n):
    return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + ry * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


# (width in cap heights, strokes) — y up from the baseline, the cap height is 1
def skeletons(fine):
    def A(cx, cy, rx, ry, a0, a1):
        per = 12 if fine else 2
        return arc(cx, cy, rx, ry, a0, a1, max(1, int(round(abs(a1 - a0) / 90.0 * per))))
    W = 0.62
    g = {}
    g['0'] = (W, [A(W / 2, 0.5, W / 2, 0.5, 90, 450)])
    g['1'] = (W, [[(W / 2 - 0.2, 0.78), (W / 2 + 0.03, 1.0), (W / 2 + 0.03, 0.0)]])
    g['2'] = (W, [A(W / 2, 0.70, W / 2, 0.30, 165, -20) + [(0.0, 0.0), (W, 0.0)]])
    g['3'] = (W, [A(W / 2, 0.755, W / 2 * 0.92, 0.245, 155, -90) + A(W / 2, 0.26, W / 2, 0.26, 90, -155)])
    g['4'] = (W, [[(W * 0.76, 0.0), (W * 0.76, 1.0), (0.0, 0.26), (W, 0.26)]])
    g['5'] = (W, [[(W * 0.95, 1.0), (W * 0.12, 1.0), (W * 0.06, 0.56)] + A(W / 2, 0.31, W / 2, 0.31, 125, -150)])
    six = [A(W / 2, 0.33, W / 2, 0.33, 0, 360), A(W * 0.98, 0.38, W * 0.98, 0.62, 95, 180)]
    g['6'] = (W, six)
    g['7'] = (W, [[(0.0, 1.0), (W, 1.0), (W * 0.32, 0.0)]])
    g['8'] = (W, [A(W / 2, 0.755, W * 0.45, 0.245, 0, 360), A(W / 2, 0.27, W / 2, 0.27, 0, 360)])
    g['9'] = (W, [[(W - x, 1.0 - y) for (x, y) in s] for s in six])
    g[','] = (0.10, [[(0.10, 0.06), (0.0, -0.16)]])
    g['+'] = (0.50, [[(0.0, 0.45), (0.50, 0.45)], [(0.25, 0.20), (0.25, 0.70)]])
    g['-'] = (0.36, [[(0.0, 0.45), (0.36, 0.45)]])
    g['!'] = (0.0, [[(0.0, 1.0), (0.0, 0.36)], [(0.0, 0.0)]])
    g['%'] = (0.70, [A(0.14, 0.82, 0.14, 0.18, 0, 360), A(0.56, 0.18, 0.14, 0.18, 0, 360), [(0.62, 1.0), (0.08, 0.0)]])
    g[' '] = (0.20, [])
    g['A'] = (0.78, [[(0.0, 0.0), (0.30, 1.0), (0.48, 1.0), (0.78, 0.0)], [(0.09, 0.28), (0.69, 0.28)]])
    g['B'] = (0.60, [[(0.0, 0.0), (0.0, 1.0), (0.27, 1.0)] + A(0.27, 0.755, 0.28, 0.245, 90, -90) + [(0.0, 0.51)],
                     [(0.0, 0.51), (0.31, 0.51)] + A(0.31, 0.255, 0.31, 0.255, 90, -90) + [(0.0, 0.0)]])
    g['C'] = (0.64, [A(0.34, 0.5, 0.34, 0.5, 42, 318)])
    g['D'] = (0.62, [[(0.0, 0.0), (0.0, 1.0), (0.24, 1.0)] + A(0.24, 0.5, 0.38, 0.5, 90, -90) + [(0.0, 0.0)]])
    g['E'] = (0.50, [[(0.50, 1.0), (0.0, 1.0), (0.0, 0.0), (0.50, 0.0)], [(0.0, 0.5), (0.40, 0.5)]])
    g['F'] = (0.48, [[(0.48, 1.0), (0.0, 1.0), (0.0, 0.0)], [(0.0, 0.52), (0.40, 0.52)]])
    g['G'] = (0.68, [A(0.34, 0.5, 0.34, 0.5, 42, 355) + [(0.68, 0.44)], [(0.40, 0.44), (0.68, 0.44)]])
    g['H'] = (0.60, [[(0.0, 0.0), (0.0, 1.0)], [(0.60, 0.0), (0.60, 1.0)], [(0.0, 0.5), (0.60, 0.5)]])
    g['I'] = (0.0, [[(0.0, 0.0), (0.0, 1.0)]])
    g['J'] = (0.50, [[(0.50, 1.0), (0.50, 0.30)] + A(0.25, 0.30, 0.25, 0.30, 0, -180)])
    g['K'] = (0.58, [[(0.0, 0.0), (0.0, 1.0)], [(0.58, 1.0), (0.04, 0.40)], [(0.22, 0.58), (0.60, 0.0)]])
    g['L'] = (0.48, [[(0.0, 1.0), (0.0, 0.0), (0.48, 0.0)]])
    g['M'] = (0.80, [[(0.0, 0.0), (0.0, 1.0), (0.40, 0.34), (0.80, 1.0), (0.80, 0.0)]])
    g['N'] = (0.62, [[(0.0, 0.0), (0.0, 1.0), (0.62, 0.0), (0.62, 1.0)]])
    g['O'] = (0.70, [A(0.35, 0.5, 0.35, 0.5, 90, 450)])
    g['P'] = (0.62, [[(0.0, 0.0), (0.0, 1.0), (0.30, 1.0)] + A(0.30, 0.71, 0.32, 0.29, 90, -90) + [(0.0, 0.42)]])
    g['Q'] = (0.72, [A(0.35, 0.5, 0.35, 0.5, 90, 450), [(0.44, 0.22), (0.72, -0.06)]])
    g['R'] = (0.64, [[(0.0, 0.0), (0.0, 1.0), (0.30, 1.0)] + A(0.30, 0.71, 0.32, 0.29, 90, -90) + [(0.0, 0.42)],
                     [(0.28, 0.42), (0.64, 0.0)]])
    g['S'] = (0.60, [A(0.30, 0.75, 0.28, 0.25, 25, 270) + A(0.30, 0.255, 0.30, 0.255, 90, -155)])
    g['T'] = (0.64, [[(0.0, 1.0), (0.64, 1.0)], [(0.32, 1.0), (0.32, 0.0)]])
    g['U'] = (0.62, [[(0.0, 1.0), (0.0, 0.31)] + A(0.31, 0.31, 0.31, 0.31, 180, 360) + [(0.62, 1.0)]])
    g['V'] = (0.70, [[(0.0, 1.0), (0.35, 0.0), (0.70, 1.0)]])
    g['W'] = (0.90, [[(0.0, 1.0), (0.22, 0.0), (0.45, 0.66), (0.68, 0.0), (0.90, 1.0)]])
    g['X'] = (0.64, [[(0.0, 1.0), (0.64, 0.0)], [(0.64, 1.0), (0.0, 0.0)]])
    g['Y'] = (0.66, [[(0.0, 1.0), (0.33, 0.5), (0.66, 1.0)], [(0.33, 0.5), (0.33, 0.0)]])
    g['Z'] = (0.58, [[(0.0, 1.0), (0.58, 1.0), (0.0, 0.0), (0.58, 0.0)]])
    return g


PIXEL = {
    '0': [".###.", "#...#", "#..##", "#.#.#", "##..#", "#...#", ".###."],
    '1': ["..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###."],
    '2': [".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####"],
    '3': ["####.", "....#", "....#", ".###.", "....#", "....#", "####."],
    '4': ["...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#."],
    '5': ["#####", "#....", "####.", "....#", "....#", "#...#", ".###."],
    '6': ["..##.", ".#...", "#....", "####.", "#...#", "#...#", ".###."],
    '7': ["#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..."],
    '8': [".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###."],
    '9': [".###.", "#...#", "#...#", ".####", "....#", "...#.", ".##.."],
    ',': ["..", "..", "..", "..", "..", ".#", "#."],
    '+': [".....", ".....", "..#..", ".###.", "..#..", ".....", "....."],
    '-': ["....", "....", "....", "####", "....", "....", "...."],
    '!': ["#", "#", "#", "#", "#", ".", "#"],
    '%': ["##...", "##..#", "...#.", "..#..", ".#...", "#..##", "...##"],
    ' ': ["..", "..", "..", "..", "..", "..", ".."],
    'A': [".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
    'B': ["####.", "#...#", "#...#", "####.", "#...#", "#...#", "####."],
    'C': [".###.", "#...#", "#....", "#....", "#....", "#...#", ".###."],
    'D': ["####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####."],
    'E': ["#####", "#....", "#....", "####.", "#....", "#....", "#####"],
    'F': ["#####", "#....", "#....", "####.", "#....", "#....", "#...."],
    'G': [".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".####"],
    'H': ["#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"],
    'I': ["###", ".#.", ".#.", ".#.", ".#.", ".#.", "###"],
    'J': ["..###", "...#.", "...#.", "...#.", "...#.", "#..#.", ".##.."],
    'K': ["#...#", "#..#.", "#.#..", "##...", "#.#..", "#..#.", "#...#"],
    'L': ["#....", "#....", "#....", "#....", "#....", "#....", "#####"],
    'M': ["#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#"],
    'N': ["#...#", "##..#", "#.#.#", "#.#.#", "#..##", "#...#", "#...#"],
    'O': [".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###."],
    'P': ["####.", "#...#", "#...#", "####.", "#....", "#....", "#...."],
    'Q': [".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#"],
    'R': ["####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#"],
    'S': [".####", "#....", "#....", ".###.", "....#", "....#", "####."],
    'T': ["#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.."],
    'U': ["#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###."],
    'V': ["#...#", "#...#", "#...#", "#...#", "#...#", ".#.#.", "..#.."],
    'W': ["#...#", "#...#", "#...#", "#.#.#", "#.#.#", "##.##", "#...#"],
    'X': ["#...#", "#...#", ".#.#.", "..#..", ".#.#.", "#...#", "#...#"],
    'Y': ["#...#", "#...#", ".#.#.", "..#..", "..#..", "..#..", "..#.."],
    'Z': ["#####", "....#", "...#.", "..#..", ".#...", "#....", "#####"],
}

# a vector skin: the pen (round · octagon · square, turned by ang, a rectangle aspect × r by r), its radius r for the fill,
# outlines from the inside out (width, color), fill (a color or vertical stops from the cap line down), shadow (dx, dy,
# (color, alpha), blur px), glow (blur px, (color, alpha)), gloss (offset, pen share, alpha), rim (inset, color, alpha),
# shear (x per y), xscale. A pixel skin: cell px, outline px, the fill's upper four rows and lower three, outline, shadow
SKINS = {
    'Sticker': dict(fine=True, pen='round', r=0.13, fill='#ffffff',
                    outlines=[(0.06, '#ffffff'), (0.085, '#27306a')], shadow=(0.03, -0.06, ('#000000', 0.35), 2)),
    'Bubble': dict(fine=True, pen='round', r=0.145, fill=[(0.0, '#fff7a0'), (0.45, '#ffd23a'), (1.0, '#ff8a1c')],
                   outlines=[(0.075, '#5a260c')], shadow=(0.02, -0.07, ('#3a1606', 0.55), 1), gloss=(0.04, 0.42, 0.55)),
    'Comic': dict(fine=False, pen='square', r=0.095, ang=8, shear=0.21, xscale=0.95, fill='#ffffff',
                  outlines=[(0.085, '#101010')], shadow=(0.075, -0.075, ('#e8262c', 1.0), 0)),
    'Gold': dict(fine=True, pen='octagon', r=0.13, fill=[(0.0, '#fff8cf'), (0.42, '#ffd447'), (0.5, '#e8a316'), (1.0, '#b8700a')],
                 outlines=[(0.06, '#4a2402')], rim=(0.035, '#fffbe0', 0.9), glow=(5, ('#ffcf40', 0.55))),
    'Pixel': dict(px=9, line=3, fill=('#ffffff', '#c3cde2'), outline='#14141c', shadow=('#000000', 0.55)),
    'Mono': dict(fine=True, pen='round', r=0.11, fill='#ffffff', outlines=[(0.07, '#111111')],
                 shadow=(0.03, -0.05, ('#000000', 0.45), 1)),
    'Strike': dict(fine=False, pen='square', r=0.125, aspect=0.38, ang=32, shear=0.12, xscale=0.86,
                   fill=[(0.0, '#ffffff'), (0.55, '#ffd08a'), (1.0, '#ff7a14')],
                   outlines=[(0.05, '#120804')], glow=(6, ('#ff3a12', 0.6))),
}

SPRITES = ('Circle', 'Starburst', 'Explosion', 'Speech', 'Diamond', 'Shield', 'Cracked Shield')


def pen(kind, r, ang=0.0, aspect=1.0):
    if kind == 'round':
        n = 40
        pts = [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n)) for i in range(n)]
    elif kind == 'octagon':
        pts = [(r * math.cos(math.pi / 8 + math.pi / 4 * i), r * math.sin(math.pi / 8 + math.pi / 4 * i)) for i in range(8)]
    else:
        a, b = r * aspect, r
        pts = [(-a, -b), (a, -b), (a, b), (-a, b)]
    c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
    return [(x * c - y * s, x * s + y * c) for (x, y) in pts]


def hull(points):
    pts = sorted(set(points))
    if len(pts) <= 2:
        return pts
    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, up = [], []
    for p in pts:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0:
            lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(up) >= 2 and cross(up[-2], up[-1], p) <= 0:
            up.pop()
        up.append(p)
    return lo[:-1] + up[:-1]


class Canvas:
    def __init__(self, width_units, extra):
        self.pad = extra + 0.15
        self.w = int(math.ceil((width_units + 0.35 + 2 * self.pad) * CAP)) + 8
        self.h = int(math.ceil((1.0 + 0.4 + 2 * self.pad) * CAP)) + 8
        self.ox = (self.pad + 0.05) * CAP + 4
        self.base = self.h - (self.pad + 0.25) * CAP - 4

    def sweep(self, strokes, pen_pts, shear, dx=0.0, dy=0.0):
        img = Image.new('L', (self.w * S, self.h * S), 0)
        d = ImageDraw.Draw(img)
        def P(x, y):
            return ((self.ox + (x + shear * y + dx) * CAP) * S, (self.base - (y + dy) * CAP) * S)
        pp = [(x * CAP * S, -y * CAP * S) for (x, y) in pen_pts]
        for st in strokes:
            pts = [P(x, y) for (x, y) in st]
            if len(pts) == 1:
                pts = pts * 2
            for a, b in zip(pts, pts[1:]):
                poly = hull([(a[0] + u, a[1] + v) for (u, v) in pp] + [(b[0] + u, b[1] + v) for (u, v) in pp])
                d.polygon(poly, fill=255)
        img = img.resize((self.w, self.h), Image.BOX)
        return np.asarray(img, dtype=np.float32) / 255.0


def over(dst, mask, color):
    if isinstance(color, np.ndarray):
        a = mask * color[..., 3]
        rgb = color[..., :3]
    else:
        a = mask * color[3]
        rgb = np.array(color[:3], dtype=np.float32)
    dst[..., :3] = rgb * a[..., None] + dst[..., :3] * (1 - a[..., None])
    dst[..., 3] = a + dst[..., 3] * (1 - a)


def vgrad(cv, stops):
    ys = np.arange(cv.h, dtype=np.float32)
    t = np.clip((ys - (cv.base - CAP)) / CAP, 0, 1)
    out = np.zeros((cv.h, 4), np.float32)
    pos = [p for p, _ in stops]
    for ch in range(4):
        out[:, ch] = np.interp(t, pos, [hexc(c)[ch] for _, c in stops])
    return np.broadcast_to(out[:, None, :], (cv.h, cv.w, 4)).copy()


def shift(m, dx, dy):
    out = np.zeros_like(m)
    h, w = m.shape
    xs, ys = int(round(dx)), int(round(dy))
    out[max(0, ys):h + min(0, ys), max(0, xs):w + min(0, xs)] = m[max(0, -ys):h - max(0, ys), max(0, -xs):w - max(0, xs)]
    return out


def blur(m, radius):
    img = Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8), 'L').filter(ImageFilter.GaussianBlur(radius))
    return np.asarray(img, dtype=np.float32) / 255.0


def grow(m, n):
    for _ in range(n):
        p = np.pad(m, 1)
        m = p[1:-1, 1:-1] | p[:-2, 1:-1] | p[2:, 1:-1] | p[1:-1, :-2] | p[1:-1, 2:]
    return m


# the pixels under half cover that the picture's border cannot reach through other such pixels
def enclosed(cover):
    free = cover < 0.5
    reach = np.zeros_like(free)
    reach[[0, -1], :] = free[[0, -1], :]
    reach[:, [0, -1]] = free[:, [0, -1]]
    while True:
        more = grow(reach, 1) & free
        if (more == reach).all():
            return free & ~reach
        reach = more


# each enclosed hole's depth: the one-pixel peels it survives
def holes(cover):
    left = enclosed(cover)
    depths = []
    while left.any():
        ys, xs = np.nonzero(left)
        hole = np.zeros_like(left)
        hole[ys[0], xs[0]] = True
        while True:
            more = grow(hole, 1) & left
            if (more == hole).all():
                break
            hole = more
        left &= ~hole
        depth = 0
        while hole.any():
            p = np.pad(hole, 1)
            hole = p[1:-1, 1:-1] & p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:]
            depth += 1
        depths.append(depth)
    return depths


# each row's right end of the fill and left end of the outermost outline, by row above the baseline, from the origin
def extents(fill, outer, ox, base):
    rows = {}
    for y in range(fill.shape[0]):
        f = np.nonzero(fill[y] >= 0.5)[0]
        o = np.nonzero(outer[y] >= 0.5)[0]
        if len(f) or len(o):
            rows[int(round(base - y))] = (float(f.max() + 1 - ox) if len(f) else None, float(o.min() - ox) if len(o) else None)
    return rows


def render_vector(skin, ch):
    k = skin
    w, strokes = skeletons(k['fine'])[ch]
    xs_ = k.get('xscale', 1.0)
    strokes = [[(x * xs_, y) for (x, y) in st] for st in strokes]
    outs = k['outlines']
    extra = k['r'] + sum(o[0] for o in outs) + 0.1
    cv = Canvas(w * xs_, extra)
    sh = k.get('shear', 0.0)
    def layer(rr):
        return cv.sweep(strokes, pen(k['pen'], rr, k.get('ang', 0.0), k.get('aspect', 1.0)), sh)
    img = np.zeros((cv.h, cv.w, 4), np.float32)
    total = k['r'] + sum(o[0] for o in outs)
    fillm = layer(k['r']) if strokes else np.zeros((cv.h, cv.w), np.float32)
    # inside a counter an outline reaches in from the fill by its share of INNER
    inside = grow(enclosed(fillm), 2)
    share = min(1.0, INNER / (total - k['r']))
    def outline(rr):
        m = layer(rr)
        if inside.any():
            m = np.where(inside, layer(k['r'] + (rr - k['r']) * share), m)
        return m
    outer = outline(total) if strokes else np.zeros((cv.h, cv.w), np.float32)
    if 'glow' in k and strokes:
        rad, col = k['glow']
        over(img, np.clip(blur(outer, rad) * 1.6, 0, 1), hexc(*col))
    if 'shadow' in k and strokes:
        dx, dy, col, b = k['shadow']
        m = shift(outer, dx * CAP, dy * CAP)
        if b:
            m = blur(m, b)
        over(img, m, hexc(*col))
    rr = total
    for width, col in outs:
        if strokes:
            over(img, outline(rr), hexc(col))
        rr -= width
    if strokes:
        fill = k['fill']
        over(img, fillm, vgrad(cv, fill) if isinstance(fill, list) else hexc(fill))
        if 'gloss' in k:
            off, rad, alpha = k['gloss']
            gm = cv.sweep(strokes, pen('round', k['r'] * rad), sh, -off, off) * fillm
            ys = np.arange(cv.h, dtype=np.float32)[:, None]
            gm *= np.clip((cv.base - CAP * 0.35 - ys) / (CAP * 0.15), 0, 1)
            over(img, gm, (1, 1, 1, alpha))
        if 'rim' in k:
            inset, col, alpha = k['rim']
            rim = np.clip(fillm - layer(k['r'] - inset), 0, 1)
            ys = np.arange(cv.h, dtype=np.float32)[:, None]
            rim *= np.clip(1.15 - (ys - (cv.base - CAP)) / CAP, 0.25, 1)
            over(img, rim, hexc(col, alpha))
    def ext(r, axis):
        return max(abs(p[axis]) for p in pen(k['pen'], r, k.get('ang', 0.0), k.get('aspect', 1.0)))
    # a row's fill reaches the skeleton's right end and the fill pen's x reach, and the shear moves it by the pen's y
    # reach; the next glyph's outline starts at its skeleton's left end (≥ LEFT) less the outer pen's reaches
    right = max([x for st in strokes for (x, y) in st] + [w * xs_])
    adv = (right - LEFT + ext(k['r'], 0) + ext(total, 0) + abs(sh) * (ext(k['r'], 1) + ext(total, 1))) * CAP + GAP
    if ch == ' ':
        adv = 0.32 * CAP
    made = finish(img, cv.ox, cv.base, adv, extents(fillm, outer, cv.ox, cv.base))
    made['holes'] = holes(outer)
    return made


def render_pixel(skin, ch):
    rows = PIXEL[ch]
    P, o = skin['px'], skin['line']
    cols = len(rows[0])
    pad = 2
    gw, gh = cols + 2 * pad, 7 + 2 * pad
    grid = np.zeros((gh, gw), np.float32)
    for y, row in enumerate(rows):
        for x, c in enumerate(row):
            if c == '#':
                grid[y + pad, x + pad] = 1
    fill = np.kron(grid, np.ones((P, P), np.float32))
    outl = fill.copy()
    for dy in range(-o, o + 1):
        for dx in range(-o, o + 1):
            outl = np.maximum(outl, np.roll(np.roll(fill, dy, 0), dx, 1))
    img = np.zeros((gh * P, gw * P, 4), np.float32)
    over(img, np.roll(np.roll(outl, o, 0), o, 1), hexc(*skin['shadow']))
    over(img, outl, hexc(skin['outline']))
    split = (pad + 4) * P
    top = np.zeros_like(fill)
    top[:split, :] = 1
    over(img, fill * top, hexc(skin['fill'][0]))
    over(img, fill * (1 - top), hexc(skin['fill'][1]))
    adv = cols * P + 2 * o + P // 2
    if ch == ' ':
        adv = 3 * P
    ox, base = pad * P, (pad + 7) * P
    return finish(img, ox, base, adv, extents(fill, outl, ox, base))


def finish(img, ox, base, adv, rows):
    a = img[..., 3]
    ys, xs = np.nonzero(a > 1 / 255)
    if len(xs) == 0:
        return {'rgba': np.zeros((1, 1, 4), np.uint8), 'bx': 0.0, 'by': 0.0, 'adv': float(adv), 'rows': rows}
    x0, x1, y0, y1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
    crop = img[y0:y1, x0:x1]
    out = np.zeros_like(crop)
    nz = crop[..., 3] > 0
    out[..., :3][nz] = crop[..., :3][nz] / crop[..., 3][nz][:, None]
    out[..., 3] = crop[..., 3]
    return {'rgba': (np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), 'bx': float(x0 - ox), 'by': float(base - y0),
            'adv': float(adv), 'rows': rows}


def glyphs(name):
    k = SKINS[name]
    made = {ch: (render_pixel(k, ch) if 'px' in k else render_vector(k, ch)) for ch in CHARS}
    # the digits share the widest digit's advance, each in its middle
    widest = max(made[d]['adv'] for d in DIGITS)
    for d in DIGITS:
        g = made[d]
        move = (widest - g['adv']) / 2
        g['bx'] += move
        g['rows'] = {y: (None if f is None else f + move, None if o is None else o + move) for y, (f, o) in g['rows'].items()}
        g['adv'] = widest
    return made


# every pair: the next glyph's outline starts at or after the fill of the one before it ends, row by row
def advance_faults(name, made):
    faults = []
    for a in CHARS:
        if a == ' ':
            continue
        ga = made[a]
        for b in CHARS:
            if b == ' ':
                continue
            for y, (fill_right, _) in ga['rows'].items():
                if fill_right is None or y not in made[b]['rows']:
                    continue
                outer_left = made[b]['rows'][y][1]
                if outer_left is not None and ga['adv'] + outer_left < fill_right - 0.5:
                    faults.append(f"{name}: '{b}' after '{a}' covers its fill by {fill_right - ga['adv'] - outer_left:.1f} px")
                    break
    return faults


# a vector glyph keeps each of its counters open through the outlines
def counter_faults(name, made):
    faults = []
    for ch, want in COUNTERS.items():
        depths = made[ch].get('holes')
        if depths is None:
            continue
        open_ = sum(d >= HOLE for d in depths)
        if open_ < want:
            faults.append(f"{name}: '{ch}' keeps {open_} of its {want} counters open {HOLE} px deep (holes {sorted(depths, reverse=True)})")
    return faults


def atlas(name):
    made = glyphs(name)
    items = [(ch, made[ch]) for ch in CHARS]
    order = sorted(range(len(items)), key=lambda i: -items[i][1]['rgba'].shape[0])
    x = y = GUTTER
    shelf = 0
    rects = {}
    for i in order:
        h, w = items[i][1]['rgba'].shape[:2]
        if x + w + GUTTER > WIDTH:
            x, y, shelf = GUTTER, y + shelf + GUTTER, 0
        rects[i] = (x, y, w, h)
        x += w + GUTTER
        shelf = max(shelf, h)
    height = (y + shelf + GUTTER + 3) // 4 * 4
    img = Image.new('RGBA', (WIDTH, height), (0, 0, 0, 0))
    table = []
    for i, (ch, g) in enumerate(items):
        rx, ry, w, h = rects[i]
        img.paste(Image.fromarray(g['rgba'], 'RGBA'), (rx, ry))
        table.append(dict(unicode=ord(ch), index=i + 1, x=rx, y=height - ry - h, w=w, h=h,
                          bearingX=round(g['bx'], 3), bearingY=round(g['by'], 3), advance=round(g['adv'], 3)))
    face = dict(pointSize=int(round(CAP / 0.72)), lineHeight=CAP * 1.6, ascentLine=CAP * 1.3, capLine=CAP,
                meanLine=CAP * 0.72, baseline=0.0, descentLine=-CAP * 0.3)
    return img, dict(name=name, atlasWidth=WIDTH, atlasHeight=height, padding=GUTTER, face=face, glyphs=table), \
        advance_faults(name, made) + counter_faults(name, made)


def sprite(kind):
    Z = SPRITE * S
    img = Image.new('RGBA', (Z, Z), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = Z / 2
    line = int(0.045 * Z)
    dark = (28, 28, 40, 255)
    white = (255, 255, 255, 255)
    def ring(n, ro, ri, jitter=None, rot=-90):
        pts = []
        for i in range(2 * n):
            rr = ro if i % 2 == 0 else ri
            if jitter:
                rr *= jitter[i % len(jitter)]
            a = math.radians(rot + 180.0 * i / n)
            pts.append((c + rr * Z * math.cos(a), c + rr * Z * math.sin(a)))
        return pts
    if kind == 'Circle':
        r = 0.42 * Z
        d.ellipse((c - r, c - r, c + r, c + r), fill=white, outline=dark, width=line)
    elif kind == 'Starburst':
        d.polygon(ring(12, 0.46, 0.36), fill=white, outline=dark, width=line)
    elif kind == 'Explosion':
        jit = [1.0, 0.9, 0.82, 1.0, 0.95, 0.78, 1.0, 0.88, 0.9, 1.0, 0.8, 0.92, 1.0, 0.86, 0.97, 0.8, 0.93, 1.0, 0.84, 0.9]
        d.polygon(ring(10, 0.48, 0.27, jit, -80), fill=white, outline=dark, width=line)
    elif kind == 'Speech':
        tail = [(c - 0.12 * Z, c + 0.26 * Z), (c - 0.30 * Z, c + 0.46 * Z), (c + 0.02 * Z, c + 0.32 * Z)]
        d.polygon(tail, fill=dark)
        d.ellipse((c - 0.44 * Z, c - 0.33 * Z, c + 0.44 * Z, c + 0.33 * Z), fill=dark)
        t2 = [(c - 0.10 * Z, c + 0.24 * Z), (c - 0.255 * Z, c + 0.405 * Z), (c + 0.0 * Z, c + 0.29 * Z)]
        d.polygon(t2, fill=white)
        d.ellipse((c - 0.44 * Z + line, c - 0.33 * Z + line, c + 0.44 * Z - line, c + 0.33 * Z - line), fill=white)
    elif kind == 'Diamond':
        pts = [(c, c - 0.44 * Z), (c + 0.32 * Z, c), (c, c + 0.44 * Z), (c - 0.32 * Z, c)]
        d.polygon(pts, fill=white, outline=dark, width=line)
        d.line([(c - 0.32 * Z, c), (c + 0.32 * Z, c)], fill=dark, width=line // 2)
        d.line([(c, c - 0.44 * Z), (c, c + 0.44 * Z)], fill=dark, width=line // 2)
    else:
        pts = [(c - 0.34 * Z, c - 0.38 * Z), (c + 0.34 * Z, c - 0.38 * Z), (c + 0.34 * Z, c), (c, c + 0.44 * Z), (c - 0.34 * Z, c)]
        d.polygon(pts, fill=white, outline=dark, width=line)
        if kind == 'Cracked Shield':
            crack = [(c + 0.04 * Z, c - 0.40 * Z), (c - 0.06 * Z, c - 0.14 * Z), (c + 0.08 * Z, c + 0.02 * Z), (c - 0.04 * Z, c + 0.30 * Z)]
            d.line(crack, fill=dark, width=int(line * 0.9), joint='curve')
    return img.resize((SPRITE, SPRITE), Image.BOX)


def png_bytes(img):
    buffer = io.BytesIO()
    img.save(buffer, format='PNG', optimize=False)
    return buffer.getvalue()


def make_all():
    files, tables, faults = {}, {}, []
    for name in SKINS:
        img, table, bad = atlas(name)
        files[os.path.join('Fonts', name + '.png')] = png_bytes(img)
        tables[name] = table
        faults += bad
    for kind in SPRITES:
        files[os.path.join('Sprites', kind + '.png')] = png_bytes(sprite(kind))
    return files, tables, faults


# the glyph and character tables and the atlas size the .asset holds
def asset_tables(path):
    text = open(path, encoding='utf-8').read()
    def num(key, block):
        m = re.search(r'\b' + key + r': (-?[0-9.eE+-]+)', block)
        return float(m.group(1)) if m else None
    head = {k: num(k, text) for k in ('m_AtlasWidth', 'm_AtlasHeight', 'm_AtlasPadding', 'm_AtlasRenderMode')}
    glyph_part = text.split('m_GlyphTable:', 1)[1].split('m_CharacterTable:', 1)[0]
    char_part = text.split('m_CharacterTable:', 1)[1].split('m_AtlasTextures:', 1)[0]
    found = {}
    for block in re.split(r'\n  - m_Index: ', glyph_part)[1:]:
        index = int(block.split('\n', 1)[0])
        found[index] = dict(w=num('m_Width', block), h=num('m_Height', block), bearingX=num('m_HorizontalBearingX', block),
                            bearingY=num('m_HorizontalBearingY', block), advance=num('m_HorizontalAdvance', block),
                            x=num('m_X', block), y=num('m_Y', block))
    chars = {int(u): int(g) for u, g in re.findall(r'm_Unicode: (\d+)\s+m_GlyphIndex: (\d+)', char_part)}
    return head, found, chars


def compare_asset(name, table, path):
    if not os.path.isfile(path):
        return [f"{name}: no font asset"]
    head, found, chars = asset_tables(path)
    out = []
    want = {'m_AtlasWidth': table['atlasWidth'], 'm_AtlasHeight': table['atlasHeight'], 'm_AtlasPadding': table['padding'],
            'm_AtlasRenderMode': 4118}
    for key, value in want.items():
        if head[key] != value:
            out.append(f"{name}: {key} {head[key]} (made {value})")
    if len(found) != len(table['glyphs']) or len(chars) != len(table['glyphs']):
        out.append(f"{name}: {len(found)} glyphs and {len(chars)} characters (made {len(table['glyphs'])})")
    for g in table['glyphs']:
        have = found.get(g['index'])
        if have is None or chars.get(g['unicode']) != g['index']:
            out.append(f"{name}: '{chr(g['unicode'])}' missing")
            continue
        for key in ('w', 'h', 'x', 'y', 'bearingX', 'bearingY', 'advance'):
            if have[key] is None or abs(have[key] - g[key]) > 1e-3:
                out.append(f"{name}: '{chr(g['unicode'])}' {key} {have[key]} (made {g[key]})")
                break
    return out


def check(args, files, tables):
    exact = PIL.__version__ == PILLOW and np.__version__ == NUMPY
    differ = []
    for rel, data in files.items():
        path = os.path.join(args.out, rel)
        if not os.path.isfile(path):
            differ.append(f"missing: {rel}")
        elif exact:
            if open(path, 'rb').read() != data:
                differ.append(f"differs: {rel}")
        elif Image.open(path).size != Image.open(io.BytesIO(data)).size:
            differ.append(f"size differs: {rel}")
    for name, table in tables.items():
        differ += compare_asset(name, table, os.path.join(args.out, 'Fonts', name + '.asset'))
    if not exact:
        print(f"note: Pillow {PIL.__version__} · numpy {np.__version__} — the files were made with Pillow {PILLOW} · "
              f"numpy {NUMPY}; their pixels were not compared, only sizes and glyph tables")
    for line in differ:
        print(line)
    print("damage fonts: %d files · %d font assets, %d differ" % (len(files), len(tables), len(differ)))
    return 1 if differ else 0


def unity_binary(args):
    if args.unity:
        return args.unity
    version = None
    with open(os.path.join(DEV_PROJECT, 'ProjectSettings', 'ProjectVersion.txt')) as f:
        for line in f:
            if line.startswith('m_EditorVersion:'):
                version = line.split(':', 1)[1].strip()
    return f"/Applications/Unity/Hub/Editor/{version}/Unity.app/Contents/MacOS/Unity"


def build_assets(args):
    unity = unity_binary(args)
    if not os.path.isfile(unity):
        sys.exit(f"Unity not found: {unity}")
    project = args.project or os.path.join(tempfile.gettempdir(), 'damage-fonts-project')
    fonts = os.path.join(project, 'Assets', 'DamageFonts')
    shutil.rmtree(os.path.join(project, 'Assets'), ignore_errors=True)
    os.makedirs(os.path.join(project, 'Assets', 'Editor'))
    os.makedirs(os.path.join(project, 'Packages'), exist_ok=True)
    os.makedirs(os.path.join(project, 'ProjectSettings'), exist_ok=True)
    shutil.copy(os.path.join(DEV_PROJECT, 'ProjectSettings', 'ProjectVersion.txt'), os.path.join(project, 'ProjectSettings'))
    os.makedirs(fonts)
    dev = json.load(open(os.path.join(DEV_PROJECT, 'Packages', 'manifest.json')))['dependencies']
    deps = {k: v for k, v in dev.items() if k.startswith('com.unity.modules.')}
    deps['com.unity.ugui'] = dev['com.unity.ugui']
    json.dump({'dependencies': deps}, open(os.path.join(project, 'Packages', 'manifest.json'), 'w'), indent=2)
    shutil.copytree(os.path.join(DEV_PROJECT, 'Assets', 'TextMesh Pro'), os.path.join(project, 'Assets', 'TextMesh Pro'))
    shutil.copy(os.path.join(DEV_PROJECT, 'Assets', 'TextMesh Pro.meta'), os.path.join(project, 'Assets'))
    shutil.copy(BUILDER, os.path.join(project, 'Assets', 'Editor'))
    source = os.path.join(args.out, 'Fonts')
    for name in SKINS:
        for ext in ('.png', '.png.meta', '.asset', '.asset.meta'):
            if os.path.isfile(os.path.join(source, name + ext)):
                shutil.copy(os.path.join(source, name + ext), fonts)
    log = os.path.join(project, 'build.log')
    env = dict(os.environ, DAMAGE_FONTS_GLYPHS=os.path.abspath(args.glyphs), DAMAGE_FONTS_SKINS=','.join(SKINS))
    # a batch editor writes its project into the editor's recent-project keys — they are put back
    kept = {key: subprocess.run(['defaults', 'read', PREFS, key], capture_output=True, text=True) for key in PREF_KEYS}
    try:
        rc = subprocess.call([unity, '-batchmode', '-nographics', '-projectPath', project, '-executeMethod',
                              'DamageFontsBuild.Run', '-quit', '-logFile', log], env=env)
    finally:
        for key, read in kept.items():
            if read.returncode == 0:
                subprocess.call(['defaults', 'write', PREFS, key, '-string', read.stdout.rstrip('\n')])
            else:
                subprocess.call(['defaults', 'delete', PREFS, key], stderr=subprocess.DEVNULL)
    result = os.path.join(project, 'DamageFontsBuild.txt')
    lines = open(result).read().splitlines() if os.path.isfile(result) else []
    for line in lines:
        print(line)
    if rc != 0 or not lines or lines[-1] != 'OK':
        sys.exit(f"the build failed (exit {rc}) — {log}")
    for name in SKINS:
        for ext in ('.png.meta', '.asset', '.asset.meta'):
            shutil.copy(os.path.join(fonts, name + ext), source)
    print("font assets: %d written to %s" % (len(SKINS), os.path.relpath(source, REPO)))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--out', default=SAMPLE)
    parser.add_argument('--glyphs', default=os.path.join(tempfile.gettempdir(), 'damage-fonts-glyphs'))
    parser.add_argument('--check', action='store_true')
    parser.add_argument('--assets', action='store_true')
    parser.add_argument('--unity')
    parser.add_argument('--project')
    args = parser.parse_args()
    files, tables, faults = make_all()
    if faults:
        for line in faults:
            print(line)
        print("damage fonts: a glyph above breaks the advance or the counters — nothing written")
        return 1
    if args.check:
        return check(args, files, tables)
    for rel, data in files.items():
        path = os.path.join(args.out, rel)
        if not (os.path.isfile(path) and open(path, 'rb').read() == data):
            os.makedirs(os.path.dirname(path), exist_ok=True)
            with open(path, 'wb') as f:
                f.write(data)
            print("wrote " + rel)
    os.makedirs(args.glyphs, exist_ok=True)
    for name, table in tables.items():
        with open(os.path.join(args.glyphs, name + '.json'), 'w') as f:
            json.dump(table, f, indent=1)
    if args.assets:
        build_assets(args)
    return 0


if __name__ == '__main__':
    sys.exit(main())
