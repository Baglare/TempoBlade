"""Environment Factory moduler kit ureteci (Blender, bassiz).

  blender -b --factory-startup --python env_kit.py -- kit              # ortak moduller -> FBX + kit .blend
  blender -b --factory-startup --python env_kit.py -- room <layout>    # odaya ozgu zemin, kakma, catlak

Modul yerel uzayi: x sag, y kameradan uzaga, z yukari; on yuz -y (sahne -z). FBX aktariminda 180 derece Z
donusu ISLENIR: Unity'nin FBX iceri aktarmasi (x, y, z)_blender -> (-x, z, -y) yaptigi icin sonuc dogrudan
sahne uzayidir (x, z, y): Unity'de kimlik donusle konan modul yerlesimle ayni yone bakar.
"""
import json
import math
import os
import random
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import env_channels as ch  # noqa: E402
import env_common as ec  # noqa: E402
import env_slabs as es  # noqa: E402
import tb_common as tb  # noqa: E402
from env_geo import MB, RX, RY, RZ, T, face_normal, inset, lancet_path  # noqa: E402

MODULES = {}


def module(name, seed, tags, origin="taban ortasi (zemin)", **kw):
    def deco(fn):
        MODULES[name] = dict(fn=fn, seed=seed, tags=tags, origin=origin, kw=kw)
        return fn
    return deco


# ================================================================ kemer ve sutunlar
BAY, WALL_H = 4.0, 7.6


def _colonnette(mb, x, y, h, r=0.11):
    mb.lathe([(r * 1.9, 0), (r * 1.9, .10), (r * 1.35, .16), (r * 1.5, .22), (r, .30), (r, h - .34), (r * 1.25, h - .30),
              (r * 1.05, h - .26), (r * 1.9, h - .06), (r * 2.0, h)], 10, "EnvStone", (x, y, 0), cap=False)


def _archivolt(mb, pts, y, sgn):
    """Kemer ic kenarindan disa dogru uc kademeli silme."""
    prof = [(-.10, -.02), (-.10, .10), (-.02, .20), (.07, .20), (.13, .10), (.17, .10), (.24, .24), (.34, .24),
            (.40, .12), (.46, .12), (.50, .0)]
    rows = [None, ("roll", .15, .5), ("roll", .5, .85), None, ("cove", 0, .3), ("cove", .3, .8), ("cove", .66, .98),
            ("cove", 0, .5), None, None]
    path = [(x, y, z) for x, z in pts]
    if sgn > 0:
        path = path[::-1]
    mb.sweep(path, prof, "EnvStone", rows, (0, sgn, 0), smooth=50)


def arch_bay(mb, broken=0.0, tracery=False):
    """4 m sivri kemer modulu. x = -2..2, kalinlik 1.1, tac 9.2 m. broken > 0: sag yarisi kirik."""
    w, spring, th = 1.36, 4.3, 0.55
    pts, apex = lancet_path(w, spring, 12)
    cut = 9.0 if not broken else 2.0 - 2.6 * broken
    # govde: kemer egrisini izleyen dikey seritler
    xs = [(-2.0, 0.0), (-w - 1e-4, 0.0)] + [(x, z) for x, z in pts[1:-1]] + [(w + 1e-4, 0.0), (2.0, 0.0)]
    rg = mb.rng
    strips = []
    for i in range(len(xs) - 1):
        a, b = xs[i], xs[i + 1]
        if abs(a[0] - b[0]) < 1e-3:
            continue
        strips.append((a, b))

    def top(x):
        if x <= cut:
            return WALL_H
        k = (x - cut)
        return WALL_H - k * 3.4 - .55 * abs(math.sin(x * 5.3)) - .25 * math.sin(x * 13)
    for a, b in strips:
        ta, tb_ = top(a[0]), top(b[0])
        if ta <= a[1] + .05 and tb_ <= b[1] + .05:
            continue
        ta, tb_ = max(ta, a[1] + .02), max(tb_, b[1] + .02)
        v = []
        for y in (-th, th):
            v += [(a[0], y, a[1]), (b[0], y, b[1]), (b[0], y, tb_), (a[0], y, ta)]
        faces = [[0, 1, 2, 3], [5, 4, 7, 6], [3, 2, 6, 7], [1, 0, 4, 5]]
        mb.part(v, faces, "EnvMasonry", None, 30, offset=(.13, .0))
    keep = [p for p in pts if top(p[0]) > p[1] + .3]
    n_keep = 0
    for p in pts:
        if top(p[0]) > p[1] + .3:
            n_keep += 1
        else:
            break
    seq = pts if not broken else pts[:n_keep]
    for sgn in (-1, 1):
        _archivolt(mb, seq, sgn * th, sgn)
        for sx in (-1, 1):
            if broken and sx > 0:
                continue
            mb.box((sx * (w + .18), sgn * (th + .10), spring - .12), (.72, .34, .26), .04)
            _colonnette(mb, sx * (w - .02), sgn * (th + .13), spring - .12)
            _colonnette(mb, sx * (w + .30), sgn * (th + .13), spring - .12, .085)
    # ic yuz (soffit)
    half = th
    prof = [(0, -half), (0, half)]
    if len(seq) > 2:
        mb.sweep([(x, 0, z) for x, z in seq], prof, "EnvStone", None, (0, -1, 0), caps=False)
    if tracery and not broken:
        _tracery(mb, w, spring, apex)
    # frizler ve tac
    x1 = min(cut, 2.0)
    width, cx = x1 + 2.0, (x1 - 2.0) / 2
    if width > .5:
        z = WALL_H
        mb.box((cx, 0, z - .28), (width, th * 2 + .16, .28), .03, row="dentil", uoff=0)
        mb.box((cx, 0, z), (width, th * 2 + .06, .5), .02, row="quatre", uoff=0)
        mb.box((cx, 0, z + .5), (width, th * 2 + .34, .22), .06, row="cove", uoff=0)
        mb.box((cx, 0, z + .72), (width, th * 2 + .18, .18), .04)
        k = int(width / 1.0)
        for i in range(k):
            xx = -2 + (i + .5) * width / k
            mb.box((xx, 0, z + .9), (.34, .5, .42), .04, taper=.8)
            mb.box((xx, 0, z + 1.3), (.24, .36, .5), .01, taper=.06)
    # kilit tasi ve altin yildiz
    if not broken:
        mb.prism([(-.16, apex - .12), (.16, apex - .12), (.30, apex + .62), (-.30, apex + .62)], -th - .30, th + .30, .03)
        for sgn in (-1, 1):
            M = T(0, sgn * (th + .31), apex + .28) @ (RZ(180) if sgn > 0 else Matrix.Identity(4))
            mb.star((0, 0, 0), .42, .62, .10, tf=M)
            ring = [(math.cos(t) * .30, 0, math.sin(t) * .30) for t in [2 * math.pi * k / 20 for k in range(20)]]
            mb.sweep(ring, [(-.025, 0), (-.025, .05), (.025, .05), (.025, 0)], "EnvGold", None, (0, -1, 0), True, tf=M)
    else:
        for i in range(9):                      # kopan taslar havada, kemerin devamini izler
            t = i / 8
            ang = math.radians(150 - 130 * t)
            p = (0.3 + t * 1.5 + rg.uniform(-.15, .15), rg.uniform(-.35, .35), 6.4 - t * 2.0 + math.sin(ang) * .8
                 + rg.uniform(-.2, .5))
            s = rg.uniform(.28, .62) * (1 - .3 * t)
            mb.rock(p, (s, s * .8, s * 1.1), 12, "EnvStone" if i % 3 else "EnvRock", .02)
        for i in range(5):
            mb.rock((rg.uniform(.6, 1.9), rg.uniform(-.4, .4), top(1.4) + rg.uniform(-.1, .25)), (.7, .9, .7), 12,
                    "EnvStone", .02)


def _tracery(mb, w, spring, apex):
    """Kemer basinda ince tas oya: iki alt kemer ve dort yaprakli goz."""
    prof = [(-.05, -.11), (-.05, .11), (.05, .11), (.05, -.11), (-.05, -.11)]
    hw = w / 2 - .02
    for sx in (-1, 1):
        pts, _ = lancet_path(hw, spring - .35, 7, z0=spring - .36)
        mb.sweep([(sx * (w / 2) + x, 0, z) for x, z in pts], prof, "EnvStone", None, (0, -1, 0))
    cz = spring + 1.08
    ring = [(math.cos(2 * math.pi * k / 24) * .46, 0, cz + math.sin(2 * math.pi * k / 24) * .46) for k in range(24)]
    mb.sweep(ring, prof, "EnvStone", None, (0, -1, 0), True)
    mb.star((0, -.06, cz), .40, .40, .07)
    mb.box((0, 0, 0), (.16, .24, spring - .34), .03)
    mb.lathe([(.16, 0), (.16, .18), (.1, .26), (.1, .3)], 10, "EnvStone", (0, 0, 0), cap=False)


@module("ArchBay_A", 11, ["arch", "wall", "sealed"])
def _(mb):
    arch_bay(mb)


@module("ArchBay_B", 12, ["arch", "wall", "sealed"])
def _(mb):
    arch_bay(mb, tracery=True)


@module("ArchBay_Broken", 13, ["arch", "wall", "broken"])
def _(mb):
    arch_bay(mb, broken=.8)


def pier(mb, glow="EnvGlowViolet", broken=0.0):
    """Kemerlerin arasindaki payandali ayak, 1.5 x 1.9 m taban, ~12 m."""
    z = mb.stack([(1.75, 2.1, .34), (1.6, 1.95, .16), (1.5, 1.85, 1.0, "tracery"), (1.62, 1.97, .25, "cove"),
                  (1.40, 1.74, .16)])
    body_h = 4.6 if not broken else 2.4
    mb.box((0, 0, z), (1.0, 1.36, body_h), .03, row="panel", vertical=True, uoff=.0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            mb.lathe([(.22, 0), (.22, .12), (.15, .22), (.17, .30), (.13, .38), (.13, body_h - .3), (.16, body_h - .24),
                      (.22, body_h - .02), (.22, body_h)] if not broken else
                     [(.22, 0), (.22, .12), (.15, .22), (.17, .30), (.13, .38), (.13, body_h - .5 - .5 * (sx > 0))],
                     12, "EnvStone", (sx * .56, sy * .74, z), flutes=6, depth=.18, fl=(.36, body_h - .31))
    if glow:
        mb.box((0, -.70, z + .45), (.05, .06, body_h - 1.0), .01, glow)
        mb.box((0, .70, z + .45), (.05, .06, body_h - 1.0), .01, glow)
        for s in (-1, 1):
            mb.star((0, s * .72, z + .32), .16, .30, s * -.05 if s > 0 else .05)
    z += body_h
    if not broken:
        z = mb.stack([(1.42, 1.78, .2), (1.5, 1.86, .5, "star"), (1.66, 2.02, .22, "dentil"), (1.5, 1.86, .18)], z=z)
        mb.box((0, 0, z), (.92, 1.2, 2.6), .03, row="panel", vertical=True, uoff=.25)
        for sx in (-1, 1):
            for sy in (-1, 1):
                mb.box((sx * .55, sy * .72, z), (.26, .26, 1.5), .03)
                mb.box((sx * .55, sy * .72, z + 1.5), (.34, .34, .12), .03)
                mb.box((sx * .55, sy * .72, z + 1.62), (.26, .26, .95), .01, taper=.05)
        z = mb.stack([(1.1, 1.4, .18), (1.2, 1.5, .25, "dentil"), (.95, 1.2, .2)], z=z + 2.6)
        mb.box((0, 0, z), (.8, 1.0, 2.3), .02, taper=.06)
        for k in range(4):                        # kivrim cikintilari
            zz, r = z + .35 + k * .48, (.40 - k * .082)
            for a in range(4):
                M = T(0, 0, zz) @ RZ(45 + a * 90)
                mb.hull([(r, -.05, 0), (r, .05, 0), (r + .17, 0, .16), (r + .02, 0, .22), (r - .05, 0, -.05)],
                        "EnvStone", tf=M)
    else:
        rg = mb.rng
        for _ in range(9):
            mb.rock((rg.uniform(-.42, .42), rg.uniform(-.6, .6), z + rg.uniform(-.15, .30)), (.7, .8, 1.1), 12,
                    "EnvStone", .02)
        mb.crystal((0.1, -.1, z), (.15, -.2, 1), 1.5, .16)
        mb.crystal((-.2, .2, z), (-.35, .1, 1), 1.0, .12)
        for k in range(6):
            s = rg.uniform(.35, .95)
            mb.rock((rg.uniform(-.5, .5), rg.uniform(-.5, .5), z + 1.5 + k * .72), (s, s, s * 1.3), 14,
                    "EnvStone" if k % 2 else "EnvRock", .025, down=1.3)


@module("Pier_Violet", 21, ["pier", "wall", "sealed"])
def _(mb):
    pier(mb)


@module("Pier_Cyan", 22, ["pier", "wall", "sealed"])
def _(mb):
    pier(mb, "EnvGlowCyan")


@module("Pier_Broken", 23, ["pier", "wall", "broken"])
def _(mb):
    pier(mb, None, 1.0)


def column(mb, broken=False):
    """Yivli kalin sutun, 8 m."""
    z = mb.stack([(1.9, 1.9, .3), (1.7, 1.7, .5, "quatre")])
    mb.lathe([(.86, 0), (.88, .10), (.80, .18), (.72, .22), (.74, .30), (.64, .40)], 32, "EnvStone", (0, 0, z), cap=False)
    z += .40
    h = 5.0 if not broken else 2.6
    prof = [(.62, 0), (.60, .12), (.595, h * .33), (.585, h * .66), (.565, h - .12), (.58, h)]
    mb.lathe(prof, 60, "EnvStone", (0, 0, z), flutes=12, depth=.15, fl=(.1, h - .1), cap=broken)
    z += h
    if broken:
        rg = mb.rng
        for k in range(11):
            a = k * 2.4
            mb.rock((math.cos(a) * .32, math.sin(a) * .32, z + rg.uniform(-.1, .35)), (.5, .5, .9), 11, "EnvStone", .02)
        mb.crystal((0, 0, z - .1), (.1, -.1, 1), 1.3, .15)
        mb.m = T(.12, 0, z + 1.9) @ RY(9) @ RX(-6)
        mb.lathe([(.50, -.1), (.60, .0), (.585, .6), (.58, 1.2), (.46, 1.32)], 48, "EnvStone", flutes=12, depth=.15)
        for k in range(5):
            mb.rock((rg.uniform(-.5, .5), rg.uniform(-.5, .5), -.55 + rg.uniform(-.4, .3)), (.3, .3, .5), 10, "EnvRock", .015)
        mb.m = Matrix.Identity(4)
        return
    mb.lathe([(.60, 0), (.66, .05), (.66, .12), (.60, .17)], 32, "EnvGold", (0, 0, z), cap=False)
    mb.lathe([(.60, .17), (.64, .3), (.78, .75), (1.0, 1.05)], 32, "EnvStone", (0, 0, z), flutes=8, depth=.14,
             fl=(.2, 1.0), cap=False)
    for k in range(4):
        mb.star((0, -.92, z + .62), .15, .36, .10, tf=RZ(k * 90))
    mb.stack([(1.9, 1.9, .25, "dentil"), (2.1, 2.1, .2)], z=z + 1.0)


@module("Column_Sealed", 31, ["column", "sealed"])
def _(mb):
    column(mb)


@module("Column_Broken", 32, ["column", "broken"])
def _(mb):
    column(mb, True)


@module("Buttress_Flying", 33, ["buttress", "wall"], "duvar dibi ortasi; kol -y yonunden +y yonune (disari) iner")
def _(mb):
    """Duvarin arkasina binen ucan payanda; +y yonunde 4.4 m."""
    mb.stack([(1.1, 1.5, .4), (.95, 1.35, 1.0, "tracery"), (1.1, 1.5, .25, "cove")], cy=4.4)
    mb.box((0, 4.4, 1.65), (.8, 1.2, 3.6), .03)
    mb.box((0, 4.4, 5.25), (.95, 1.35, .2), .04)
    mb.box((0, 4.4, 5.45), (.7, 1.0, 1.9), .02, taper=.06)
    path = [(0, 4.1 - 3.9 * (1 - math.cos(t)), 3.0 + 3.7 * math.sin(t))
            for t in [math.pi / 2 * k / 9 for k in range(10)]]
    mb.sweep(path, [(-.22, -.28), (-.22, .28), (.16, .34), (.34, .22), (.34, -.22), (.16, -.34), (-.22, -.28)],
             "EnvStone", None, (1, 0, 0))


# ================================================================ kenar ogeleri
@module("Parapet", 41, ["edge", "parapet"])
def _(mb):
    """4 m alcak agir korkuluk, 0.78 m."""
    rg = mb.rng
    x = -2.0
    for i, w in enumerate((1.1, .8, 1.25, .85)):
        mb.box((x + w / 2, rg.uniform(-.02, .02), 0), (w - .015, .74 + rg.uniform(0, .05), .50), .035, jitter=.008)
        x += w
    x = -2.0
    for w in (1.45, 1.2, 1.35):
        mb.box((x + w / 2, rg.uniform(-.015, .015), .50), (w - .012, .92, .25), .05, row="cove", jitter=.006)
        x += w


@module("Parapet_Broken", 42, ["edge", "parapet", "broken"])
def _(mb):
    rg = mb.rng
    mb.box((-1.5, 0, 0), (1.0, .76, .50), .035, jitter=.01)
    mb.box((-1.45, 0, .5), (1.05, .92, .25), .05, row="cove")
    mb.box((1.62, 0, 0), (.76, .76, .50), .035, jitter=.01)
    for k in range(11):
        s = rg.uniform(.22, .6)
        mb.rock((rg.uniform(-.95, 1.2), rg.uniform(-.3, .35), s * .25), (s * 1.2, s, s * .8), 12, "EnvStone", .02)
    for k in range(4):
        s = rg.uniform(.16, .34)
        mb.rock((rg.uniform(-.6, 1.0), rg.uniform(0, .5), .62 + .12 * k), (s, s, s), 10, "EnvRock", .012)


def post(mb, h=1.45, crystal=False):
    k = h - .97
    z = mb.stack([(1.18, 1.18, .22), (1.06, 1.06, .10), (.90, .90, k, "quatre" if k < .7 else "tracery"),
                  (1.04, 1.04, .12), (1.14, 1.14, .22, "cove")])
    if crystal:
        mb.box((0, 0, z), (.7, .7, .10), .03)
        mb.crystal((0, 0, z + .05), (0, 0, 1), .95, .17)
        for a in range(5):
            t = a * 1.257
            mb.crystal((math.cos(t) * .16, math.sin(t) * .16, z + .05), (math.cos(t) * .5, math.sin(t) * .5, 1), .42, .075)
    else:
        mb.box((0, 0, z), (.94, .94, .31), .03, taper=.45)


@module("Post_Tall", 43, ["edge", "post"])
def _(mb):
    post(mb, 1.62)


@module("Post_Low", 44, ["edge", "post", "low"])
def _(mb):
    z = mb.stack([(1.1, 1.1, .2), (.96, .96, .5, "quatre"), (1.1, 1.1, .16)])
    mb.box((0, 0, z), (.9, .9, .18), .03, taper=.5)


@module("Post_Crystal", 45, ["edge", "post", "light"])
def _(mb):
    post(mb, 1.45, True)


@module("Post_Block", 46, ["edge", "post"])
def _(mb):
    """05'teki iri basamakli blok."""
    mb.box((0, 0, 0), (1.5, 1.25, .85), .05, jitter=.01)
    mb.box((0, 0, .85), (1.62, 1.36, .25), .05, row="cove")
    mb.box((0, 0, 1.10), (1.25, 1.0, .24), .05)


def balustrade(mb, broken=False):
    """4 m balustrad, 1.02 m."""
    L = 4.0
    rg = mb.rng
    mb.box((0, 0, 0), (L, .58, .22), .04)
    mb.box((0, 0, .22), (L, .42, .07), .02)
    n = 8
    for i in range(n):
        x = -L / 2 + (i + .5) * L / n
        if broken and -.2 < x < 1.6:
            if rg.random() < .6:
                mb.lathe([(.075, 0), (.10, .05), (.05, .12), (.10, rg.uniform(.2, .3)), (.03, .36)], 10, "EnvStone", (x, 0, .29))
            continue
        mb.lathe([(.105, 0), (.105, .05), (.06, .08), (.055, .13), (.115, .25), (.105, .32), (.052, .45), (.065, .48),
                  (.105, .50), (.105, .55)], 10, "EnvStone", (x, 0, .29), cap=False)
    if not broken:
        mb.box((0, 0, .84), (L, .50, .20), .05, row="cove")
        mb.box((0, 0, 1.02), (L, .34, .05), .02)
    else:
        mb.box((-1.15, 0, .84), (1.7, .50, .20), .05, row="cove")
        mb.box((1.85, 0, .84), (.3, .50, .20), .05)
        for k in range(6):
            s = rg.uniform(.18, .4)
            mb.rock((-.2 + k * .34, rg.uniform(-.1, .2), .8 + .16 * math.sin(k * 1.7) + .08 * k), (s * 1.3, s, s * .7), 11,
                    "EnvStone", .015)


@module("Balustrade", 47, ["edge", "balustrade", "sealed"])
def _(mb):
    balustrade(mb)


@module("Balustrade_Broken", 48, ["edge", "balustrade", "broken"])
def _(mb):
    balustrade(mb, True)


@module("EdgeSlab_A", 51, ["edge", "tier2Shift"])
def _(mb):
    mb.box((0, 0, -.30), (1.7, 1.05, .36), .045, "EnvStone", jitter=.02)


@module("EdgeSlab_B", 52, ["edge", "tier2Shift"])
def _(mb):
    mb.prism([(-.8, -.5), (.75, -.55), (.9, .2), (.35, .6), (-.7, .5)], -.32, .07, .05, plane="xy")


@module("Rubble", 53, ["prop", "broken"])
def _(mb):
    rg = mb.rng
    for k in range(16):
        s = rg.uniform(.12, .55) * (1 if k else 1.4)
        a, d = rg.uniform(0, 6.28), rg.uniform(0, 1.2)
        mb.rock((math.cos(a) * d, math.sin(a) * d * .7, s * .22), (s * 1.2, s, s * .75), 12,
                "EnvStone" if k % 3 else "EnvRock", .015)


# ================================================================ isik kaplari, kristaller
def _flames(mb, z, r, h):
    for k in range(3):
        a = math.radians(60 * k + 12)
        ux = Vector((math.cos(a) * r, math.sin(a) * r, 0))
        mb.card((0, 0, z + h / 2), ux, (0, 0, h / 2), mat="EnvFlame", uv=(0, 0, 1, 1))


@module("Brazier", 61, ["light", "brazier"])
def _(mb):
    """Tas kaide + koyu metal kafes + mor kristal kor, 2.6 m."""
    z = mb.stack([(1.36, 1.36, .20), (1.20, 1.20, .12), (1.02, 1.02, .62, "quatre"), (1.16, 1.16, .12),
                  (1.30, 1.30, .24, "cove")], bevel=.035)
    for k in range(4):
        mb.star((0, -.525, .63), .13, .25, .05, tf=RZ(k * 90))
    mb.lathe([(.30, 0), (.34, .05), (.26, .12), (.30, .16), (.62, .34), (.70, .40), (.66, .44), (.5, .36)], 8, "EnvMetal",
             (0, 0, z), phase=math.pi / 8, smooth=25, cap=False)
    zb = z + .38
    R0, R1, hh = .66, .86, .42
    for k in range(8):
        a = math.pi / 8 + k * math.pi / 4
        p0 = Vector((math.cos(a) * R0, math.sin(a) * R0, zb))
        p1 = Vector((math.cos(a) * R1, math.sin(a) * R1, zb + hh))
        p2 = p1 + Vector((math.cos(a) * -.02, math.sin(a) * -.02, .22))
        mb.tube([p0, p1, p2], [.028, .030, .004], 5, "EnvMetal", smooth=0)
        b = a + math.pi / 4
        for rr, zz in ((R1, zb + hh), ((R0 + R1) / 2, zb + hh / 2)):
            mb.tube([(math.cos(a) * rr, math.sin(a) * rr, zz), (math.cos(b) * rr, math.sin(b) * rr, zz)],
                    [.024, .024], 5, "EnvMetal", smooth=0)
    mb.lathe([(.60, 0), (.35, .10), (.0, .14)], 12, "EnvRock", (0, 0, zb - .02), cap=False)
    rg = mb.rng
    mb.crystal((0, 0, zb), (.05, 0, 1), 1.20, .17)
    for k in range(9):
        a = k * 2.399
        d = .16 + .035 * k
        mb.crystal((math.cos(a) * d, math.sin(a) * d, zb), (math.cos(a) * .45, math.sin(a) * .45, 1),
                   rg.uniform(.42, .85) * (1.1 - .03 * k), rg.uniform(.07, .12))
    _flames(mb, zb, .52, 1.35)


def cluster(mb, n, h, spread, r):
    rg = mb.rng
    mb.crystal((0, 0, -.1), (rg.uniform(-.1, .1), rg.uniform(-.1, .1), 1), h, r)
    for k in range(n):
        a = k * 2.399 + rg.uniform(-.2, .2)
        t = (k + 1) / n
        d = spread * (.25 + .75 * t)
        hh = h * (1 - .72 * t) * rg.uniform(.8, 1.15)
        mb.crystal((math.cos(a) * d * .55, math.sin(a) * d * .55, -.1), (math.cos(a) * (.25 + .75 * t),
                   math.sin(a) * (.25 + .75 * t), 1), hh, r * (1 - .55 * t) * rg.uniform(.75, 1.1))
    for k in range(6):
        a = k * 1.05
        s = spread * rg.uniform(.28, .5)
        mb.rock((math.cos(a) * spread * .72, math.sin(a) * spread * .72, s * .1), (s, s, s * .8), 11, "EnvRock", .015)


@module("Crystal_A", 71, ["crystal"])
def _(mb):
    cluster(mb, 13, 2.6, 1.0, .26)


@module("Crystal_B", 72, ["crystal"])
def _(mb):
    cluster(mb, 9, 1.3, .6, .15)


@module("Crystal_C", 73, ["crystal"])
def _(mb):
    cluster(mb, 16, 4.6, 1.8, .44)


def lantern(mb, z):
    """Altigen fener govdesi; z = tepe halkasi."""
    mb.sweep([(math.cos(2 * math.pi * k / 14) * .09, 0, z - .09 + math.sin(2 * math.pi * k / 14) * .09) for k in range(14)],
             [(-.016, -.016), (-.016, .016), (.016, .016), (.016, -.016), (-.016, -.016)], "EnvGold", None, (0, -1, 0), True)
    mb.lathe([(.24, -.40), (.27, -.38), (.26, -.34), (.12, -.22), (.05, -.18), (.05, -.16)], 6, "EnvMetal", (0, 0, z), smooth=0)
    mb.lathe([(.15, -.80), (.19, -.42)], 6, "EnvGlowAmber", (0, 0, z), smooth=0)
    for k in range(6):
        a = k * math.pi / 3
        mb.tube([(math.cos(a) * .17, math.sin(a) * .17, z - .82), (math.cos(a) * .215, math.sin(a) * .215, z - .39)],
                [.016, .016], 5, "EnvGold", smooth=0)
    mb.lathe([(.02, -1.04), (.06, -.96), (.16, -.88), (.21, -.84), (.20, -.79), (.16, -.78)], 6, "EnvMetal", (0, 0, z), smooth=0)


@module("Lantern_Post", 81, ["light", "lantern"])
def _(mb):
    z = mb.stack([(.62, .62, .16), (.48, .48, .25, "cove"), (.36, .36, .12)], bevel=.025)
    mb.lathe([(.11, 0), (.07, .12), (.055, .3), (.05, 1.9), (.08, 1.95), (.08, 2.0), (.05, 2.05)], 8, "EnvMetal", (0, 0, z))
    top = z + 2.05
    mb.tube([(0, 0, top - .1), (0, -.10, top + .20), (0, -.34, top + .34), (0, -.52, top + .24), (0, -.55, top + .12)],
            [.035, .032, .028, .022, .015], 6, "EnvMetal")
    mb.star((0, -.02, top + .2), .10, .24, .05)
    mb.m = T(0, -.55, 0)
    lantern(mb, top + .16)
    mb.m = Matrix.Identity(4)


@module("Lantern_Hang", 82, ["light", "lantern"], "ust askı noktasi; fener asagi sarkar")
def _(mb):
    for k in range(6):
        c = -.09 - k * .15
        ax = (1, 0, 0) if k % 2 else (0, 1, 0)
        pts = [(math.cos(2 * math.pi * j / 8) * .045, math.sin(2 * math.pi * j / 8) * .09) for j in range(8)]
        path = [((0, p[0], c + p[1]) if k % 2 else (p[0], 0, c + p[1])) for p in pts]
        mb.sweep(path, [(-.012, -.012), (-.012, .012), (.012, .012), (.012, -.012), (-.012, -.012)], "EnvMetal", None, ax, True)
    lantern(mb, -.92)


@module("Banner", 91, ["banner", "cloth"], "ust cubugun ortasi; kumas asagi sarkar, on yuz -y")
def _(mb):
    W, H, nx, ny = 1.5, 4.0, 12, 26
    verts, uvs, faces = [], [], []
    for j in range(ny + 1):
        for i in range(nx + 1):
            s, t = i / nx, j / ny
            x = (s - .5) * W
            tail = .75 * (1 - abs(x) / (W / 2)) / H
            v = 1 - t * (1 - tail)
            z = -(1 - v) * H - .06
            d = 1 - v
            y = -.07 + .085 * d ** .7 * math.sin(s * 9.2 + d * 1.6) + .05 * d * math.sin(s * 17 + 2 - d * 2) \
                - .14 * d * math.sin(d * 3.0)
            verts.append((x * (1 - .07 * d * (1 - d) * 2) + .03 * math.sin(d * 5), y, z))
            uvs.append((s, v))
    for j in range(ny):
        for i in range(nx):
            a = j * (nx + 1) + i
            faces.append([a, a + nx + 1, a + nx + 2, a + 1])
    mb.part(verts, faces, "EnvBanner", [[uvs[k] for k in f] for f in faces], 80)
    mb.tube([(-1.02, 0, 0), (1.02, 0, 0)], [.04, .04], 8, "EnvMetal")
    for s in (-1, 1):
        mb.crystal((s * 1.0, 0, 0), (s, 0, 0), .26, .07, 4, "EnvGold")
        mb.box((s * .80, 0, -.065), (.07, .13, .13), .015, "EnvGold")
        mb.box((s * .80, .28, -.04), (.06, .55, .08), .01, "EnvMetal")
    mb.star((0, -.05, .10), .34, .30, .12)
    mb.crystal((0, -.10, -.06), (0, -.1, 1), .30, .05, 4, "EnvGlowViolet")


# ================================================================ platform, kule, anit
@module("StepRing", 101, ["platform"])
def _(mb):
    """Uc basamakli halka platform, dis yaricap 3.9, ust yaricap 3.0, yukseklik 0.54."""
    prof = [(3.92, 0), (3.92, .15), (3.88, .18), (3.50, .18), (3.50, .33), (3.46, .36), (3.08, .36), (3.08, .51), (3.04, .54),
            (2.5, .54), (2.47, .50), (2.40, .50), (2.37, .54), (0.0, .54)]
    mb.lathe(prof, 72, "EnvStone", cap=False, smooth=35)
    mb.lathe([(2.78, .545), (2.78, .556), (2.68, .556), (2.68, .545)], 72, "EnvInlay", cap=False)
    mb.lathe([(2.46, .512), (2.40, .512)], 72, "EnvGlowViolet", cap=False)
    for k in range(8):
        M = RZ(k * 45 + 22.5)
        mb.box((3.36, 0, .0), (1.12, .34, .62), .04, tf=M)
        mb.hull([(3.95, -.2, .02), (3.95, .2, .02), (3.1, -.17, .63), (3.1, .17, .63), (3.1, -.2, .5), (3.1, .2, .5),
                 (4.5, 0, .02)], "EnvStone", .02, tf=M)
        mb.star((0, 0, 0), .10, .34, .05, tf=M @ T(3.35, 0, .64) @ RZ(90) @ RX(-90))


@module("CrystalSpire", 102, ["tower", "crystal", "monument"], "platform ustu ortasi (StepRing +0.54 m)")
def _(mb):
    """Koyu dikili taslarin icinde yukselen kristal sutun, ~14 m; on yuzu (-y) aciktir."""
    rg = mb.rng
    mb.crystal((0, 0, -.1), (0.01, 0, 1), 13.5, .62, 7, foot=1.1)
    mb.crystal((.5, -.25, -.1), (.10, -.06, 1), 4.6, .28)
    mb.crystal((-.45, -.35, -.1), (-.14, -.12, 1), 3.2, .24)
    for k in range(14):
        a = k * 2.399
        d = .7 + .07 * k
        mb.crystal((math.cos(a) * d * .7, math.sin(a) * d * .7, -.08), (math.cos(a) * .6, math.sin(a) * .6, 1),
                   rg.uniform(.5, 1.4), rg.uniform(.08, .16))
    angs = [(-52, 10.2), (-8, 12.6), (30, 9.2), (70, 13.4), (110, 11.0), (150, 12.8), (190, 9.8), (232, 11.6)]
    for k, (a, h) in enumerate(angs):
        M = RZ(a) @ T(1.62, 0, 0) @ RY(1.6)
        mb.box((0, 0, 0), (.95, 1.16, .5), .05, row="star", tf=M)
        mb.box((0, 0, .5), (.80, 1.0, h * .62), .04, row="panel", vertical=True, tf=M, uoff=.25 * (k % 4))
        mb.box((0, 0, .5 + h * .62), (.92, 1.12, .25), .04, row="dentil", tf=M)
        mb.hull([(x * .40, y * .5, .75 + h * .62) for x in (-1, 1) for y in (-1, 1)] +
                [(x * .36, y * .42, h * (.78 + .05 * x)) for x in (-1, 1) for y in (-1, 1)] +
                [(-.1, rg.uniform(-.2, .2), h)], "EnvStone", .03, tf=M)
    for k in range(12):
        a, z = k * 2.1, 3 + k * .85
        s = rg.uniform(.25, .7)
        mb.rock((math.cos(a) * 2.5, math.sin(a) * 2.5, z), (s, s, s * 1.6), 12, "EnvRock", .02, down=1.6)


@module("Statue_Winged", 103, ["monument", "statue"])
def _(mb):
    """Kukuletali, kanatli muhafiz; kilicini one indirmis. Kaide dahil ~7.4 m."""
    z0 = mb.stack([(2.9, 2.6, .4), (2.6, 2.3, .22), (2.3, 2.0, 1.0, "tracery"), (2.5, 2.2, .25, "cove"), (2.2, 1.9, .2)], bevel=.05)
    mb.m = T(0, 0, z0)

    def robe(a, z):                                    # kumas kivrimlari asagi dogru acilir
        k = max(0.0, 1 - z / 3.2)
        fold = .16 * k * math.cos(a * 11 + math.sin(z * 1.3) * .8) + .07 * k * math.cos(a * 23 + z)
        oval = 1 + .16 * math.cos(2 * a)
        return oval * (1 + fold)
    mb.lathe([(1.06, 0), (1.00, .25), (.88, .8), (.76, 1.4), (.66, 2.0), (.60, 2.5), (.60, 2.8), (.66, 3.15), (.70, 3.4),
              (.62, 3.62), (.36, 3.82), (.22, 3.9)], 64, "EnvStone", wob=robe, smooth=70)
    # omuz pelerini
    mb.lathe([(.98, 2.55), (.94, 2.75), (.86, 3.1), (.80, 3.4), (.62, 3.68), (.30, 3.90)], 48, "EnvStone",
             wob=lambda a, z: (1 + .2 * math.cos(2 * a)) * (1 + .06 * max(0, (3.7 - z)) * math.cos(a * 9)), smooth=70, cap=False)
    # kukuleta ve yuz boslugu
    mb.lathe([(.25, 3.72), (.36, 3.86), (.40, 4.06), (.385, 4.28), (.30, 4.48), (.16, 4.62), (.02, 4.70)], 28, "EnvStone",
             wob=lambda a, z: 1 + .20 * max(0, -math.sin(a)) ** 2 * (1 if z < 4.5 else .4), smooth=70)
    mb.hull([(x * .19, -.40, 3.93) for x in (-1, 1)] + [(x * .22, -.45, 4.15) for x in (-1, 1)] +
            [(0, -.46, 4.42), (0, -.42, 3.86)] + [(x * .2, -.25, 4.15) for x in (-1, 1)], "EnvMetal")
    # kollar ve kilic
    for s in (-1, 1):
        mb.tube([(s * .72, -.05, 3.35), (s * .86, -.22, 2.95), (s * .72, -.55, 2.62), (s * .36, -.78, 2.62), (s * .07, -.86, 2.68)],
                [.24, .27, .26, .23, .13], 12, "EnvStone", lump=.05)
        mb.tube([(s * .42, -.74, 2.50), (s * .50, -.70, 2.0), (s * .44, -.66, 1.55)], [.20, .14, .02], 8, "EnvStone", lump=.12)
        mb.rock((s * .07, -.90, 2.72), (.20, .22, .26), 14, "EnvStone", .02, rot=RZ(0))
    mb.box((0, -.92, .10), (.17, .05, 2.45), .02, "EnvMetal")
    mb.box((0, -.92, 2.55), (.86, .10, .10), .03, "EnvGold")
    mb.tube([(0, -.92, 2.6), (0, -.92, 3.05)], [.045, .04], 8, "EnvMetal")
    mb.crystal((0, -.92, 3.02), (0, 0, 1), .20, .07, 6, "EnvGold")
    mb.star((0, -.975, 2.60), .16, .26, .05)
    # kanatlar: uc kat tuy
    for s in (-1, 1):
        root = Vector((s * .42, .42, 3.15))
        elbow = Vector((s * 1.45, .62, 4.35))
        wrist = Vector((s * 2.15, .55, 4.05))
        mb.tube([root, (root + elbow) / 2 + Vector((0, 0, .12)), elbow, wrist], [.20, .19, .17, .08], 10, "EnvStone", lump=.06)
        for layer, (n, ln, wd, dy) in enumerate(((13, 2.9, .20, .10), (11, 1.75, .19, .02), (9, .95, .17, -.06))):
            for k in range(n):
                t = k / (n - 1)
                p = root.lerp(elbow, min(1, t * 1.6)) if t < .62 else elbow.lerp(wrist, (t - .62) / .38)
                ang = math.radians(8 + 44 * t ** 1.5)
                L = ln * (.62 + .48 * math.sin(math.pi * (.18 + .68 * t)))
                d = Vector((s * math.sin(ang), .05, -math.cos(ang)))
                side = Vector((math.cos(ang) * s, 0, math.sin(ang)))
                o = p + Vector((0, dy, .06))
                q = []
                for f, w in ((0, .5), (.35, 1.0), (.75, .9), (.93, .5), (1.0, .02)):
                    q += [o + d * (L * f) + side * (wd * w * .55), o + d * (L * f) - side * (wd * w * .55)]
                verts, faces = [], []
                for i in range(0, 10, 2):
                    mid = (q[i] + q[i + 1]) / 2 + Vector((0, -.045, 0))
                    verts += [q[i], mid, q[i + 1]]
                for i in range(4):
                    b = i * 3
                    for j in range(2):
                        faces.append([b + j, b + j + 1, b + j + 4, b + j + 3])
                if face_normal([Vector(verts[i]) for i in faces[0]]).y > 0:
                    faces = [f[::-1] for f in faces]
                back = len(verts)
                verts += [v + Vector((0, .03, 0)) for v in verts]
                faces += [[i + back for i in f][::-1] for f in list(faces)]
                mb.part(verts, faces, "EnvStone", None, 35)
    # hale
    ring = [(math.cos(t) * .85, .34, 4.2 + math.sin(t) * .85) for t in [math.radians(-60 + 300 * k / 30) for k in range(31)]]
    mb.sweep(ring, [(-.035, -.025), (-.035, .025), (.035, .025), (.035, -.025), (-.035, -.025)], "EnvGold", None, (0, -1, 0))
    for k in range(9):
        t = math.radians(-50 + 280 * k / 8)
        mb.crystal((math.cos(t) * .86, .34, 4.2 + math.sin(t) * .86), (math.cos(t), 0, math.sin(t)), .28, .035, 4, "EnvGold")
    mb.m = Matrix.Identity(4)


# ================================================================ bitki
def tree(mb, h, spread, cards, trunk=.42, up=.55):
    """Budaklı govde, yatay acilan taç. cards: yaprak karti sayisi."""
    rg = mb.rng
    tips = []

    def grow(p, d, L, r, depth):
        n = 5 if depth < 2 else 4
        path, radii = [p], [r]
        for k in range(n):
            j = Vector((rg.gauss(0, 1), rg.gauss(0, 1), rg.gauss(0, .6))) * (.26 if depth else .20)
            d = (d + j + Vector((0, 0, .10 if depth else .2))).normalized()
            p = p + d * (L / n)
            path.append(p)
            radii.append(r * (1 - .42 * (k + 1) / n))
        mb.tube(path, radii, (12, 9, 6, 5)[min(depth, 3)], "EnvBark", lump=.10 if depth < 2 else .04)
        if depth >= 2:
            tips.extend([path[-1], path[-2]])
        if depth >= 3:
            return
        kids = (4, 3, 3)[depth]
        base = rg.uniform(0, 6.28)
        for k in range(kids):
            a = base + k * 6.283 / kids + rg.uniform(-.4, .4)
            out = Vector((math.cos(a), math.sin(a), up * rg.uniform(.5, 1.2)))
            nd = (d * .35 + out).normalized()
            at = path[-1] if k < 2 else path[-2]
            grow(at, nd, spread * (.62, .48, .34)[depth] * rg.uniform(.8, 1.15), radii[-1] * .74, depth + 1)
    grow(Vector((0, 0, -.1)), Vector((.12, 0, 1)), h, trunk, 0)
    for k in range(7):                               # kokler
        a = k * .9 + rg.uniform(-.2, .2)
        o = Vector((math.cos(a), math.sin(a), 0))
        mb.tube([o * trunk * .4 + Vector((0, 0, .45)), o * trunk * 1.3 + Vector((0, 0, .12)), o * trunk * 2.5 + Vector((0, 0, -.06))],
                [trunk * .42, trunk * .28, trunk * .05], 6, "EnvBark", lump=.08)
    ctr = sum(tips, Vector()) / len(tips)
    foliage(mb, tips, ctr, cards)


def foliage(mb, tips, ctr, cards, size=(.62, 1.0), flat=.45):
    rg = mb.rng
    for k in range(cards):
        tip = tips[k % len(tips)]
        p = tip + Vector((rg.gauss(0, .30), rg.gauss(0, .30), rg.gauss(.08, .18)))
        out = (p - ctr + Vector((0, 0, .9))).normalized()
        n = (Vector((rg.gauss(0, 1), rg.gauss(0, 1), rg.gauss(0, 1) + 1.1)).normalized() + out * flat).normalized()
        X = n.orthogonal().normalized()
        X = Matrix.Rotation(rg.uniform(0, 6.28), 3, n) @ X
        Y = n.cross(X)
        s = rg.uniform(*size) * .62
        mb.card(p, X * s, Y * s, rg.choice(("sprayA", "sprayB")), normal=(out * .8 + n * .35).normalized())


@module("Tree_A", 111, ["tree", "foliage"])
def _(mb):
    tree(mb, 2.5, 3.3, 620)


@module("Tree_B", 112, ["tree", "foliage"])
def _(mb):
    tree(mb, 1.7, 2.8, 460, .34, .4)


@module("Foliage_Bough", 113, ["foliage", "frame"], "dalin kokü; taç -y ve -z yonune sarkar (kadraj kenari)")
def _(mb):
    """Kadraj kenarina sarkan dal."""
    rg = mb.rng
    tips = []
    main = [Vector((0, 0, 0)), Vector((.5, -.5, .35)), Vector((1.1, -1.1, .45)), Vector((1.8, -1.6, .25)), Vector((2.5, -2.0, -.1))]
    mb.tube(main, [.16, .13, .10, .07, .03], 8, "EnvBark", lump=.08)
    for k in range(14):
        b = main[1 + k % 4]
        e = b + Vector((rg.gauss(.2, .6), rg.gauss(-.2, .6), rg.gauss(-.1, .35)))
        mb.tube([b, (b + e) / 2 + Vector((0, 0, .08)), e], [.045, .03, .01], 5, "EnvBark")
        tips += [e, (b + e) / 2]
    foliage(mb, tips, Vector((1.3, -1.0, -.6)), 190, (.55, .9))


def leaf_patch(mb, n_carpet, n_leaf, rx, ry, mound=0.0):
    """Yere dokulmus yapraklar. Ortada yogun, kenarda tek tek."""
    rg = mb.rng
    for k in range(n_carpet):
        t = math.sqrt((k + .5) / n_carpet)
        a = k * 2.399
        wob = .65 + .5 * math.sin(a * 2 + rx) * math.sin(a * 3.1)
        x, y = math.cos(a) * t * rx * wob, math.sin(a) * t * ry * wob
        z = .016 + .0022 * k + mound * max(0, 1 - t * 1.1) * rg.uniform(.2, 1)
        s = rg.uniform(.40, .62) * (1 if not mound else 1.1 - .5 * t)
        r = rg.uniform(0, 6.28)
        tilt = mound * rg.uniform(-.9, .9)
        X = Vector((math.cos(r), math.sin(r), tilt)) * s
        Y = Vector((-math.sin(r), math.cos(r), mound * rg.uniform(-.9, .9))) * s
        mb.card((x, y, z), X, Y, "carpet" if not mound or k % 4 == 0 else ("sprayA", "sprayB")[k % 2],
                normal=Vector((math.cos(a) * mound, math.sin(a) * mound, 1)).normalized())
    for k in range(n_leaf):
        t = rg.random() ** .6 * 1.25
        a = rg.uniform(0, 6.28)
        r, s = rg.uniform(0, 6.28), rg.uniform(.09, .17)
        X = Vector((math.cos(r), math.sin(r), rg.uniform(-.25, .25))) * s
        Y = Vector((-math.sin(r), math.cos(r), rg.uniform(-.25, .25))) * s
        mb.card((math.cos(a) * t * rx, math.sin(a) * t * ry, .035), X, Y, "leaf%d" % rg.randrange(4), normal=(0, 0, 1))


@module("Leaves_A", 121, ["leaves", "decal"])
def _(mb):
    leaf_patch(mb, 11, 110, 1.9, 1.2)


@module("Leaves_B", 122, ["leaves", "decal"])
def _(mb):
    leaf_patch(mb, 4, 80, 1.4, 1.4)


@module("Leaves_Drift", 123, ["leaves"])
def _(mb):
    """Korkuluk dibine yigilmis yapraklar (0.35 m)."""
    leaf_patch(mb, 52, 90, 1.9, .7, .46)


# ================================================================ bosluk: yuzen taslar, hale, uzak siluetler
def float_stone(mb, w, h, slab):
    rg = mb.rng
    if slab:
        mb.box((0, 0, 0), (w, w * .8, .22), .05, jitter=.03)
        mb.box((0, 0, .22), (w * .5, w * .42, .5), .03, row="quatre")
    mb.rock((0, 0, 0), (w, w * .85, h), 26, "EnvRock", .05, rot=RZ(20), down=2.2)
    for k in range(5):
        a, s = k * 1.3, rg.uniform(.12, .32) * w
        mb.rock((math.cos(a) * w * .7, math.sin(a) * w * .6, -rg.uniform(0, 1.3) * h), (s, s, s * 1.4), 11, "EnvRock", .02, down=1.5)


@module("FloatStone_A", 131, ["float", "tier3Rise"], "ust yuz ortasi")
def _(mb):
    float_stone(mb, 1.6, 1.2, False)


@module("FloatStone_B", 132, ["float", "tier3Rise"], "ust yuz ortasi")
def _(mb):
    float_stone(mb, 2.8, 1.8, True)


@module("FloatStone_C", 133, ["float", "tier3Rise"], "ust yuz ortasi")
def _(mb):
    mb.box((0, 0, -.5), (.9, .9, 2.4), .04, row="panel", vertical=True)
    mb.box((0, 0, 1.9), (1.1, 1.1, .25), .04, row="dentil")
    for k in range(6):
        mb.rock((mb.rng.uniform(-.3, .3), mb.rng.uniform(-.3, .3), -.5 - .15 * k), (.8 - .08 * k,) * 2 + (1.0,), 12,
                "EnvRock" if k % 2 else "EnvStone", .02, down=1.6)


@module("BrokenHalo", 141, ["halo", "float", "slowSpin"], "halka merkezi; halka xz duzleminde (dik)")
def _(mb):
    """Dev kirik halka, yaricap 6.5 m."""
    rg = mb.rng
    R = 6.5
    segs = [(5, 62), (66, 98), (104, 171), (178, 204), (214, 268), (290, 338)]
    for k, (a0, a1) in enumerate(segs):
        off = Vector((rg.uniform(-.35, .35), rg.uniform(-.5, .5), rg.uniform(-.35, .35)))
        n = max(3, int((a1 - a0) / 10))
        path = []
        for j in range(n + 1):
            t = math.radians(a0 + (a1 - a0) * j / n)
            path.append(Vector((math.cos(t) * R, 0, math.sin(t) * R)) + off)
        M = RX(rg.uniform(-4, 4))
        mb.sweep(path, [(-.50, -.30), (-.50, .30), (-.38, .42), (-.12, .42), (-.08, .34), (.12, .34), (.18, .46), (.42, .40), (.55, .22),
                        (.55, -.22), (.42, -.40), (-.38, -.42), (-.50, -.30)], "EnvStone",
                 [None, None, ("star", .1, .9), None, None, None, ("cove", .2, .9)] + [None] * 5, (0, -1, 0), tf=M, smooth=30)
        mb.sweep(path, [(-.03, .345), (-.03, .375), (.05, .375), (.05, .345)], "EnvGlowViolet", None, (0, -1, 0), tf=M)
        for e in (0, -1):
            for _ in range(3):
                s = rg.uniform(.35, .85)
                mb.rock(path[e] + Vector((rg.uniform(-.5, .5), rg.uniform(-.3, .3), rg.uniform(-.5, .5))), (s, s, s), 12, "EnvRock", .02)
    for k in range(4):
        t = math.radians(90 * k + 45)
        mb.star((math.cos(t) * R, -.45, math.sin(t) * R), .5, 1.1, .25, tf=None)


def far_tower(mb, base, h, tiers, n_spire):
    """Uzak gotik kule silueti: basamakli govde, payandalar, ince kuleler. Doku 3 kat buyuk."""
    rg = mb.rng
    mb.uvscale = 3.0
    z, w = 0.0, base
    for t in range(tiers):
        hh = h * (.40, .27, .20, .13)[t]
        mb.box((0, 0, z), (w, w, hh), .25, "EnvMasonry", taper=.94)
        for k in range(4):
            M = RZ(90 * k)
            for s in (-.36, .36):
                mb.box((s * w, -w * .5, z), (w * .10, w * .16, hh * .96), .1, tf=M)
                mb.box((s * w, -w * .5, z + hh * .96), (w * .10, w * .16, w * .5), .02, tf=M, taper=.05)
            for s in (-.19, .19):
                if rg.random() < .8:
                    mb.box((s * w, -w * .49, z + hh * .25), (w * .035, w * .05, hh * .5), .02,
                           "EnvGlowViolet" if rg.random() < .75 else "EnvMetal", tf=M)
        mb.box((0, 0, z + hh), (w * 1.06, w * 1.06, w * .06), .1)
        z += hh + w * .06
        for k in range(4):
            a = math.radians(45 + 90 * k)
            mb.box((math.cos(a) * w * .62, math.sin(a) * w * .62, z - hh * .3), (w * .16, w * .16, hh * .5), .08)
            mb.box((math.cos(a) * w * .62, math.sin(a) * w * .62, z + hh * .2), (w * .16, w * .16, w * .9), .02, taper=.04)
        w *= .70
    mb.box((0, 0, z), (w, w, h * .26), .05, taper=.03)
    for k in range(n_spire):
        a, d = rg.uniform(0, 6.28), base * rg.uniform(.55, 1.0)
        hh = h * rg.uniform(.35, .7)
        s = base * rg.uniform(.10, .18)
        mb.box((math.cos(a) * d, math.sin(a) * d, 0), (s, s, hh), .1)
        mb.box((math.cos(a) * d, math.sin(a) * d, hh), (s * 1.1, s * 1.1, s * 4), .02, taper=.04)


@module("FarTower_A", 151, ["far", "silhouette"], "taban ortasi (sis denizi)")
def _(mb):
    far_tower(mb, 8.0, 34.0, 4, 4)


@module("FarTower_B", 152, ["far", "silhouette"], "taban ortasi (sis denizi)")
def _(mb):
    far_tower(mb, 5.0, 24.0, 3, 5)


def _viaduct(mb, pts, w, pier_h, rise, tf=None):
    """Noktalar arasi kemerli kopru: her aralik bir acikilik. pts: (x, y) taban eksenleri."""
    for i in range(len(pts) - 1):
        a, b = Vector((*pts[i], 0)), Vector((*pts[i + 1], 0))
        d = b - a
        L = d.length
        M = T(a.x, a.y, 0) @ Matrix.Rotation(math.atan2(d.y, d.x), 4, 'Z')
        pw = L * .18
        hw = (L - pw) / 2
        arc, apex = lancet_path(hw, 0, 6, k=1.35)
        arc = arc[1:-1]
        top = apex + rise
        mb.box((0, 0, -pier_h), (pw, w, pier_h), .12, tf=M, taper=1.0)
        mb.box((0, 0, -.5), (pw * 1.25, w * 1.1, .5), .1, tf=M)
        for j in range(len(arc) - 1):
            p, q = arc[j], arc[j + 1]
            v = []
            for y in (-w / 2, w / 2):
                v += [(L / 2 + p[0], y, p[1]), (L / 2 + q[0], y, q[1]), (L / 2 + q[0], y, top), (L / 2 + p[0], y, top)]
            mb.part(v, [[0, 1, 2, 3], [5, 4, 7, 6], [1, 0, 4, 5]], "EnvMasonry", None, 30, tf=M)
        mb.box((0, 0, 0), (pw, w, top), .02, tf=M)
        mb.box((L / 2, 0, top), (L * 1.02, w * 1.15, .4), .08, tf=M)
        for s in (-1, 1):
            mb.box((L / 2, s * w * .52, top + .4), (L * 1.02, .3, .7), .06, tf=M)
        mb.box((0, -w * .56, -pier_h * .5), (pw * .12, .1, pier_h * .42), .02, "EnvGlowViolet", tf=M)


@module("FarBridge", 153, ["far", "silhouette"], "ilk ayagin ekseni, kemer baslangic kotu; +x yonunde 30 m")
def _(mb):
    mb.uvscale = 2.0
    _viaduct(mb, [(k * 6.0, 0) for k in range(6)], 2.6, 22, 1.0)
    mb.box((30, 0, -22), (1.08, 2.6, 25), .12)
    for k in range(6):
        mb.rock((31.5 + k * 1.1, mb.rng.uniform(-.8, .8), 3.6 - k * .3), (1.6, 1.4, 1.5), 14, "EnvRock", .05, down=1.5)


@module("FarRing", 154, ["far", "silhouette"], "halka merkezi, kemer baslangic kotu")
def _(mb):
    """05'teki sis icindeki yuvarlak kemerli kopru, yaricap 9 m."""
    mb.uvscale = 2.0
    n = 12
    pts = [(math.cos(2 * math.pi * k / n) * 9, math.sin(2 * math.pi * k / n) * 9) for k in range(n + 1)]
    _viaduct(mb, pts, 1.7, 20, .7)


@module("Cliff", 161, ["cliff"], "ust kenar ortasi (zemin kotu); +y arenanin alti, on yuz -y")
def _(mb):
    """8 m uzunlukta ucurum dilimi: ustte kesme tas kusak, altta parcalanan kaya."""
    rg = mb.rng
    mb.box((0, .55, -.95), (8.0, 1.1, .5), .06, row="quatre")
    mb.box((0, .50, -.45), (8.0, 1.25, .38), .07, row="cove")
    mb.box((0, .70, -2.2), (8.0, 1.0, 1.25), .06, "EnvMasonry")
    for k in range(5):
        mb.box((-3.2 + k * 1.6, .25, -2.4), (.5, .7, 1.5), .05)
        mb.hull([(-3.2 + k * 1.6 + x * .25, y, -2.4) for x in (-1, 1) for y in (-.1, .6)] + [(-3.2 + k * 1.6, .5, -3.6)],
                "EnvStone", .03)
    # arkadaki surekli kutle: on kayalarin arasinda bosluk kalmaz, asagi dogru daralir
    for k in range(5):
        mb.rock((-3.2 + k * 1.6, 2.7 + .25 * (k % 2), -4.9 - .5 * (k % 2)), (3.0, 2.6, 5.2), 18, "EnvRock", .06, rot=RZ(k * 40))
    for k in range(3):
        mb.rock((-2.5 + k * 2.5, 3.4, -8.6 - .8 * (k % 2)), (3.2, 2.8, 4.4), 18, "EnvRock", .06, rot=RZ(k * 65), down=1.8)
    for k in range(19):
        x = -3.8 + 7.6 * (k % 6) / 5 + rg.uniform(-.4, .4)
        lv = k // 6
        s = rg.uniform(1.5, 2.6) * (1 - .10 * lv)
        mb.rock((x, 1.0 + .7 * lv + rg.uniform(-.3, .2), -2.9 - lv * 2.0), (s, s * .9, s * 1.2), 16, "EnvRock", .05, down=1.7)


@module("CliffCrystals", 162, ["cliff", "crystal"], "ust kenar ortasi; kristaller kayaya gomulu, bosluktan yukari cikar")
def _(mb):
    rg = mb.rng
    for cx, n, h in ((-1.9, 5, 1.9), (.25, 8, 2.9), (2.0, 4, 1.5)):
        z = -3.1 - rg.uniform(0, .5)
        mb.rock((cx, .55, z - .35), (1.5, 2.3, 1.5), 16, "EnvRock", .04, rot=RZ(0), down=1.9)
        for k in range(n):
            t = k / max(1, n - 1)
            a = (t - .5) * 1.9
            hh = h * (1 - .62 * abs(t - .45) * 1.6) * rg.uniform(.8, 1.1)
            # dip kayanin icinde: 0.35 m gomulu
            mb.crystal((cx + a * .38, -.15 + rg.uniform(-.12, .2), z - .35), (a * .55, -.42 + rg.uniform(-.1, .1), 1), hh + .35,
                       .075 * hh + .05)


@module("Planter", 171, ["prop"])
def _(mb):
    """Agac kaidesi, yuvarlak, dis yaricap 1.35."""
    mb.lathe([(1.36, 0), (1.36, .16), (1.28, .20), (1.22, .24), (1.22, .56), (1.34, .62), (1.36, .74), (1.30, .78), (1.08, .78),
              (1.06, .62), (.0, .66)], 28, "EnvStone", rows={3: "quatre"}, cap=False, smooth=40)


# ================================================================ arka plan katmanlari
def back_arcade(mb, broken=False):
    """Kuzey boslugundaki iki katli kemer dizisi: 16 m genis, ~17 m. Dusuk ucgenli silüet, isik yariklari ve kristal."""
    mb.uvscale = 1.6
    rg = mb.rng
    bays, bw, th = 4, 4.0, .62
    for tier, (z0, hw, spring, top) in enumerate(((0.0, 1.45, 3.6, 6.6), (6.95, 1.50, 3.9, 6.9))):
        arc, apex = lancet_path(hw, spring, 6)
        for b in range(bays):
            if broken and tier == 1 and b >= 2:
                continue
            cx = (b - (bays - 1) / 2) * bw
            for q in range(1, len(arc) - 2):
                p, r = arc[q], arc[q + 1]
                v = []
                for y in (-th / 2, th / 2):
                    v += [(cx + p[0], y, z0 + p[1]), (cx + r[0], y, z0 + r[1]), (cx + r[0], y, z0 + top), (cx + p[0], y, z0 + top)]
                mb.part(v, [[0, 1, 2, 3], [5, 4, 7, 6], [1, 0, 4, 5]], "EnvMasonry", None, 30)
            mb.box((cx, 0, z0 + top), (bw, th * 1.2, .35), .06)
        for b in range(bays + 1):
            if broken and tier == 1 and b > 2:
                continue
            cx = (b - bays / 2) * bw
            mb.box((cx, 0, z0), (bw - 2 * hw, th * 1.35, top), .10)
            mb.box((cx, 0, z0 + spring - .2), (bw - 2 * hw + .35, th * 1.6, .4), .08)
            if (b + tier) % 2 == 0:
                mb.box((cx, -th * .70, z0 + .8), (.12, .10, spring - 1.0), .02, "EnvGlowViolet")
            if tier == 1:
                mb.box((cx, 0, z0 + top + .35), (.6, .6, .9), .05)
                mb.box((cx, 0, z0 + top + 1.25), (.46, .46, 2.4), .02, taper=.05)
    if broken:
        for k in range(7):
            s = rg.uniform(.6, 1.5)
            mb.rock((1.2 + k * 1.05, rg.uniform(-.6, .6), 8.4 + rg.uniform(0, 5.0)), (s, s * .8, s * 1.1), 12, "EnvStone", .03, down=1.4)
        for k in range(5):
            mb.crystal((2.6 + k * .9, rg.uniform(-.3, .3), 6.4), (rg.uniform(-.4, .4), -.2, 1), rg.uniform(1.2, 3.0), rg.uniform(.16, .32))


@module("BackArcade_A", 181, ["far", "silhouette", "backdrop"], "taban ortasi (sis icinde)")
def _(mb):
    back_arcade(mb)


@module("BackArcade_Broken", 182, ["far", "silhouette", "backdrop", "broken"], "taban ortasi (sis icinde)")
def _(mb):
    back_arcade(mb, True)


@module("BackCrystal", 183, ["far", "crystal", "backdrop"], "taban ortasi (sis icinde)")
def _(mb):
    """Sisten yukselen dev kristal demeti, ~12 m."""
    rg = mb.rng
    mb.crystal((0, 0, 0), (.04, 0, 1), 12.0, 1.0, 7)
    for k in range(8):
        a, t = k * 2.4, (k + 1) / 8
        mb.crystal((math.cos(a) * 1.1, math.sin(a) * .9, 0), (math.cos(a) * (.12 + .3 * t), math.sin(a) * .2, 1),
                   9.5 * (1 - .72 * t) * rg.uniform(.85, 1.15), .75 * (1 - .5 * t))
    for k in range(5):
        a = k * 1.256
        mb.rock((math.cos(a) * 1.9, math.sin(a) * 1.5, .2), (2.2, 1.8, 2.6), 13, "EnvRock", .05, down=1.5)


# ================================================================ kameraya bagli on plan (sahneye yerlestirilmez)
def _fore_uv(verts, faces, cell):
    """Kutu izdusumunu atlasin tek karesine sigdirir (0.5 m = bir kare)."""
    u0, v0, u1, v1 = ec.FORE_CELLS[cell]
    out = []
    for f in faces:
        n = face_normal([Vector(verts[i]) for i in f])
        ax = max(range(3), key=lambda q: abs(n[q]))
        o = [q for q in range(3) if q != ax]
        out.append([(u0 + (u1 - u0) * (.5 + max(-.98, min(.98, verts[i][o[0]])) * .5),
                     v0 + (v1 - v0) * (.5 + max(-.98, min(.98, verts[i][o[1]])) * .5)) for i in f])
    return out


def _fore_take(mb, start, cell):
    """start indeksinden sonraki yuzleri on plan malzemesine ve atlas karesine tasir."""
    mi = mb.mat_index("EnvForeground")
    for k in range(start, len(mb.f)):
        verts = [mb.v[i] for i in mb.f[k]]
        mb.uv[k] = _fore_uv(verts, [list(range(len(verts)))], cell)[0]
        mb.mat[k] = mi


def _fore_crystal(mb, base, d, h, r):
    """Yuz basina u 0..1: dar mor isima yalniz yuz kenarlarindadir."""
    start = len(mb.f)
    mb.crystal(base, d, h, r, 6)
    u0, v0, u1, v1 = ec.FORE_CELLS["crystal"]
    mi = mb.mat_index("EnvForeground")
    for k in range(start, len(mb.f)):
        m = len(mb.f[k])
        us = [q[0] for q in mb.uv[k]]
        lo, hi = min(us), max(us)
        mb.uv[k] = [(u0 + (u1 - u0) * ((q[0] - lo) / (hi - lo or 1)), v0 + (v1 - v0) * max(.02, min(.98, q[1]))) for q in mb.uv[k]][:m]
        mb.mat[k] = mi


def _fore_rail(mb, sx, post=(.17, .30), rail=.44, lean=0.0):
    """Kadraj kosesinde kirik korkuluk. sx: +1 sol parca, -1 sag parca."""
    start = len(mb.f)
    rg = mb.rng
    w, h = post
    mb.box((sx * .02, 0, -.14), (min(w * 1.25, .32), .24, .10), .015)
    mb.box((sx * .02, 0, -.06), (w, .19, h), .012)
    mb.box((sx * .02, 0, h - .06), (min(w * 1.3, .32), .24, .05), .014)
    mb.box((sx * .02, 0, h - .01), (w, .18, .055), .012, taper=.45)
    M = T(sx * .10, 0, .16) @ RY(sx * (6 + lean))
    mb.box((sx * rail / 2, 0, 0), (rail, .13, .055), .012, tf=M)
    mb.box((sx * rail / 2, 0, -.20), (rail * .92, .15, .05), .012, tf=M)
    for k in range(3):
        mb.lathe([(.020, 0), (.030, .04), (.016, .09), (.024, .15)], 7, "EnvStone", (sx * (.07 + k * rail * .3), 0, -.15), tf=M)
    for k in range(5):
        q = rg.uniform(.03, .065)
        mb.rock((sx * (.10 + rail + rg.uniform(-.03, .10)), rg.uniform(-.05, .05), .08 + rg.uniform(-.12, .06)), (q, q, q * .9), 10,
                "EnvStone", .004)
    _fore_take(mb, start, "stone")


def _fore_branch(mb, sx, reach, rise, sprays, size=(.085, .125), droop=.12):
    """Kadraj disindan giren dal; yapraklar kosede toplanir, iceri dogru seyrelir."""
    rg = mb.rng
    start = len(mb.f)
    path = [Vector((sx * (reach + .08) * t - sx * .08, .03 * math.sin(t * 5), rise * t ** .7 - droop * t ** 2.5)) for t in [k / 6 for k in range(7)]]
    mb.tube(path, [.020 * (1 - .75 * k / 6) for k in range(7)], 6, "EnvBark", lump=.08)
    _fore_take(mb, start, "stone")
    mi = mb.mat_index("EnvForeground")
    for k in range(sprays):
        t = (k + .5) / sprays * .98
        p = path[int(t * 6)].lerp(path[min(6, int(t * 6) + 1)], t * 6 % 1)
        p = p + Vector((rg.gauss(0, .045), rg.uniform(-.10, .10), rg.gauss(-.01, .045)))
        r, q = rg.uniform(0, 6.28), rg.uniform(*size) * (1.15 - .5 * t)
        ext = q * 1.42                              # kartin kosegeni: pivot disina en cok 0.145 m, yukari 0.74 m
        p.x = sx * min(.985 - ext, max(ext - .145, p.x * sx))
        p.z = min(.74 - ext, max(ext - .145, p.z))
        p.y = max(-.18 + q * .5, min(.18 - q * .5, p.y))
        yaw, tilt = rg.uniform(-.6, .6), rg.uniform(-.5, .5)
        X = Vector((math.cos(r), yaw * .6, math.sin(r))).normalized() * q
        Y = Vector((-math.sin(r), tilt * .6, math.cos(r))).normalized() * q
        mb.card(p, X, Y, mat="EnvForeground", uv=ec.FORE_CELLS["leaf%d" % rg.randrange(4) if k % 5 else "spray"],
                normal=(rg.uniform(-.5, .5), -1, rg.uniform(-.2, .7)))
        mb.mat[-1] = mi


def _fore_chain(mb, a, b, sag, links):
    start = len(mb.f)
    a, b = Vector(a), Vector(b)
    pts = [a.lerp(b, k / links) + Vector((0, 0, -sag * 4 * (k / links) * (1 - k / links))) for k in range(links + 1)]
    for k in range(links):
        c, d = (pts[k] + pts[k + 1]) / 2, (pts[k + 1] - pts[k])
        L = d.length * .72
        d.normalize()
        n = Vector((0, 1, 0)) if k % 2 else d.cross(Vector((0, 1, 0))).normalized()
        ring = [c + d * math.cos(6.283 * q / 8) * L + n * math.sin(6.283 * q / 8) * L * .52 for q in range(9)]
        mb.tube(ring, [.0095] * 9, 5, "EnvMetal")
    _fore_take(mb, start, "stone")


@module("Fore_L_Bough", 191, ["foreground"], "kadrajin sol alt kosesi; +x ve +y iceri", corner="left")
def _(mb, corner=None):
    _fore_rail(mb, 1, (.20, .36), .50)
    _fore_branch(mb, 1, .84, .66, 150, (.062, .100))


@module("Fore_R_Crystal", 192, ["foreground"], "kadrajin sag alt kosesi; -x ve +y iceri", corner="right")
def _(mb, corner=None):
    _fore_rail(mb, -1, (.20, .28), .60, 3)
    for k, (x, lean, h, r) in enumerate(((-.25, .04, .70, .078), (-.12, .13, .56, .062), (-.40, -.16, .54, .062),
                                         (-.52, -.36, .38, .048), (-.04, .12, .36, .046), (-.32, -.04, .40, .050),
                                         (-.62, -.50, .25, .036))):
        _fore_crystal(mb, (x, -.06 + .03 * (k % 3), -.06), (lean, -.04, 1), h + .03, r)


@module("Fore_L_Chain", 193, ["foreground"], "kadrajin sol alt kosesi; +x ve +y iceri", corner="left")
def _(mb, corner=None):
    _fore_rail(mb, 1, (.25, .56), .40)
    _fore_chain(mb, (.10, -.11, .46), (.95, -.11, -.04), .12, 14)
    _fore_branch(mb, 1, .56, .34, 60, (.055, .085))


@module("Fore_R_Bough", 194, ["foreground"], "kadrajin sag alt kosesi; -x ve +y iceri", corner="right")
def _(mb, corner=None):
    _fore_branch(mb, -1, .80, .64, 140, (.062, .100), .10)
    _fore_crystal(mb, (-.16, -.05, -.06), (-.06, 0, 1), .46, .052)
    _fore_crystal(mb, (-.06, -.02, -.06), (.06, 0, 1), .34, .044)

# ================================================================ Hub: Duran Saniye (env_kit_hub.py)
import env_kit_hub  # noqa: E402
env_kit_hub.register(module, {"lantern": lantern, "lancet_path": lancet_path})

# ================================================================ Paket 5: oda cesitliligi (env_kit_arena.py)
import env_kit_arena  # noqa: E402
env_kit_arena.register(module, {})



def silhouette_area(mb, tex_path, px=420):
    """On yuzden gorunen alan (m2, ortografik; yaprak alfasi sayilir; pivotun kadraj disinda kalan kismi sayilmaz)."""
    import numpy as np
    im = bpy.data.images.load(tex_path, check_existing=True)
    tw, th = im.size
    buf = np.empty(tw * th * 4, np.float32)
    im.pixels.foreach_get(buf)
    alpha = buf.reshape(th, tw, 4)[..., 3]
    W, H = int(1.1 * px), int(.9 * px)
    sign = 1 if sum(v.x for v in mb.v) >= 0 else -1
    mask = np.zeros((H, W), bool)
    for f, uv in zip(mb.f, mb.uv):
        for t in range(1, len(f) - 1):
            ids = (0, t, t + 1)
            P = np.array([(mb.v[f[q]].x * sign * px, mb.v[f[q]].z * px) for q in ids])
            U = np.array([uv[q] for q in ids])
            lo = np.maximum(np.floor(P.min(0)).astype(int), 0)
            hi = np.minimum(np.ceil(P.max(0)).astype(int), (W - 1, H - 1))
            if (hi < lo).any():
                continue
            gx, gy = np.meshgrid(np.arange(lo[0], hi[0] + 1) + .5, np.arange(lo[1], hi[1] + 1) + .5)
            (ax, ay), (bx, by), (cx, cy) = P
            den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
            if abs(den) < 1e-9:
                continue
            l0 = ((by - cy) * (gx - cx) + (cx - bx) * (gy - cy)) / den
            l1 = ((cy - ay) * (gx - cx) + (ax - cx) * (gy - cy)) / den
            l2 = 1 - l0 - l1
            ok = (l0 >= 0) & (l1 >= 0) & (l2 >= 0)
            u = l0 * U[0, 0] + l1 * U[1, 0] + l2 * U[2, 0]
            v = l0 * U[0, 1] + l1 * U[1, 1] + l2 * U[2, 1]
            a = alpha[np.clip((v * th).astype(int), 0, th - 1), np.clip((u * tw).astype(int), 0, tw - 1)]
            mask[lo[1]:hi[1] + 1, lo[0]:hi[0] + 1] |= ok & (a > .45)
    return float(mask.sum()) / px / px


# ================================================================ oda modulleri (yerlesimden)
def inside(p, poly):
    c = False
    for i in range(len(poly)):
        a, b = poly[i - 1], poly[i]
        if (a[1] > p[1]) != (b[1] > p[1]) and p[0] < (b[0] - a[0]) * (p[1] - a[1]) / (b[1] - a[1]) + a[0]:
            c = not c
    return c


def rough(poly, step=.45, amp=.03):
    """Kenarlari boler ve dunya konumuna bagli kucuk sapma verir (komsu levhalar ayni sapmayi alir)."""
    out = []
    for i in range(len(poly)):
        a, b = poly[i], poly[(i + 1) % len(poly)]
        n = max(1, int(math.dist(a, b) / step))
        for k in range(n):
            x, y = a[0] + (b[0] - a[0]) * k / n, a[1] + (b[1] - a[1]) * k / n
            wx, wy = es.wobble(x * 1.1, y * 1.1)
            out.append((x + wx * amp, y + wy * amp))
    return out


def build_floor(layout):
    fl = layout["floor"]
    outline = [tuple(p) for p in fl["outline"]]
    if es.area(outline) < 0:
        outline.reverse()
    rg = random.Random(layout["seed"] * 37 + 9)
    cells = es.cells(layout)
    mb = MB(layout["seed"])
    u0, v0, u1, v1 = fl["uvRect"]
    gap, bev = fl["joint"] / 2, .028
    for c in cells:
        pts = [Vector((p[0], p[1], 0)) for p in rough(c["poly"], .25 if c["piece"] else .45)]
        outer = inset(pts, gap)
        inner = inset(pts, gap + bev)
        if es.area([(p.x, p.y) for p in inner]) < (.004 if c["piece"] else .05):
            continue
        cx = sum((p for p in pts), Vector()) / len(pts)
        tk = .03 if c["piece"] else .0016          # kopan parca catlaga dogru yatar
        tilt = Vector((rg.gauss(0, tk), rg.gauss(0, tk)))
        dz = -abs(rg.gauss(0, .004)) - c["drop"]
        # uzun levhada egim yuksekligi sinirsiz artirir: levha, ust siniri asan kadar indirilir (egimi korunur)
        dz -= max(0.0, dz + max((p.x - cx.x) * tilt.x + (p.y - cx.y) * tilt.y for p in inner) - es.FLOOR_TOP)

        def zz(p):
            return dz + (p.x - cx.x) * tilt.x + (p.y - cx.y) * tilt.y
        n = len(pts)
        verts = [(p.x, p.y, zz(p)) for p in inner] + [(p.x, p.y, zz(p) - bev * .8) for p in outer] + \
                [(p.x, p.y, -.10) for p in outer]
        faces = [list(range(n))]
        for i in range(n):
            j = (i + 1) % n
            faces += [[n + i, n + j, j, i], [2 * n + i, 2 * n + j, n + j, n + i]]
        ang = rg.uniform(0, 6.28)
        ca, sa, ox, oy = math.cos(ang), math.sin(ang), rg.random(), rg.random()
        uv = [((v[0] * ca - v[1] * sa) / 4 + ox, (v[0] * sa + v[1] * ca) / 4 + oy) for v in verts]
        uvs = [[uv[i] for i in f] for f in faces]
        mb.part(verts, faces, "EnvFloor", uvs, 60)
    if not fl.get("holes"):
        base = [(p[0], p[1], -.065) for p in outline]
        mb.part(base, [list(range(len(base)))], "EnvRock")
    else:                                   # yarikli zemin: taban 0,5 m karelerden, yarigin altinda yok
        xs, ys = [p[0] for p in outline], [p[1] for p in outline]
        q = .5
        y = min(ys)
        while y < max(ys):
            x = min(xs)
            while x < max(xs):
                c = (x + q / 2, y + q / 2)
                if inside(c, outline) and not es.hole_at(layout, c, -.35):
                    mb.part([(x, y, -.065), (x + q, y, -.065), (x + q, y + q, -.065), (x, y + q, -.065)], [[0, 1, 2, 3]], "EnvRock")
                x += q
            y += q
        for c in cells:                       # yarik kenarindaki levhalar kalin kaya govdeyle biter
            n = len(c["poly"])
            ctr = (sum(p[0] for p in c["poly"]) / n, sum(p[1] for p in c["poly"]) / n)
            if not es.hole_at(layout, ctr, 1.6):
                continue
            ring = rough(c["poly"], .3)
            d = len(ring)
            vs = [(p[0], p[1], -.09) for p in ring] + [(p[0], p[1], -rg.uniform(.6, 1.4)) for p in ring]
            fs = [[i, (i + 1) % d, d + (i + 1) % d, d + i] for i in range(d)] + [list(range(2 * d - 1, d - 1, -1))]
            mb.part(vs, fs, "EnvRock")
    return mb, lambda v: ((v.x - u0) / (u1 - u0), (v.y - v0) / (v1 - v0))


def ribbon(mb, st, half, h, mat, values=None, cid=0.0):
    """Zemine gomulu pahli serit. half: nokta basina yarim genislik. values: Tempo Kanali mesafesi."""
    pts, closed = st["pts"], st["closed"]
    acc = [0.0]
    for k in range(1, len(pts)):
        acc.append(acc[-1] + math.dist(pts[k], pts[k - 1]))
    verts, faces, uvs, chan = [], [], [], []
    wmax = max(half) * 2
    for k, p in enumerate(pts):
        a, b = pts[max(k - 1, 0)], pts[min(k + 1, len(pts) - 1)]
        if closed and k in (0, len(pts) - 1):
            a, b = pts[-2], pts[1]
        d = Vector((b[0] - a[0], b[1] - a[1])).normalized()
        w = max(half[k], .002)
        e = min(.012, w * .35)
        for q, z in ((-w, -.02), (-w + e, h), (w - e, h), (w, -.02)):
            verts.append((p[0] - d.y * q, p[1] + d.x * q, z))
            chan.append((values[k], cid, q / w, 1.0) if values else (0.0, 0.0, 0.0, 0.0))      # enine -1..+1; 1 = kanal verisi var
    for k in range(len(pts) - 1):
        u0, u1 = acc[k] / 2, acc[k + 1] / 2
        for q in range(3):
            i0 = 4 * k + q
            faces.append([i0, i0 + 4, i0 + 5, i0 + 1])
            v0, v1 = q * wmax / 6, (q + 1) * wmax / 6
            uvs.append([(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
    if face_normal([Vector(verts[q]) for q in faces[1]]).z < 0:
        faces, uvs = [f[::-1] for f in faces], [u[::-1] for u in uvs]
    mb.part(verts, faces, mat, uvs, 30, offset=(0, 0), chan=chan)


def star_arm(mb, st):
    """Sirtli pusula kolu; boyuna bolunur ki mesafe dogru ara degerlensin."""
    pts, half = st["pts"], st["half"]
    d = Vector((pts[-1][0] - pts[0][0], pts[-1][1] - pts[0][1])).normalized()
    verts, chan = [], []
    for k, p in enumerate(pts):
        t = k / (len(pts) - 1)
        w = max(half[k], .0005)
        for q, z in ((-w, .010), (0, .010 + .012 * (1 - t)), (w, .010)):
            verts.append((p[0] - d.y * q, p[1] + d.x * q, z))
            chan.append((st["values"][k], st["id"], q / w, 1.0))
    faces = []
    for k in range(len(pts) - 1):
        for q in range(2):
            b = 3 * k + q
            faces.append([b, b + 3, b + 4, b + 1])
    if face_normal([Vector(verts[q]) for q in faces[0]]).z < 0:
        faces = [f[::-1] for f in faces]
    mb.part(verts, faces, "EnvInlay", None, 0, chan=chan)


def build_inlay(layout):
    mb = MB(layout["seed"] + 100)
    for st in ch.strokes(ch.build(layout)):
        if st["star"] is not None:
            star_arm(mb, st)
            continue
        if st["main"]:
            ratio = st["back"] / 2 / max(st["half"])
            ribbon(mb, st, [h * ratio for h in st["half"]], .005, "EnvMetal")
        ribbon(mb, st, st["half"], .012 if st["main"] else .010, "EnvInlay", st["values"], st["id"])
    return mb


def build_details(layout):
    """Yassi zemin ayrintisi: her sey es.DETAIL_TOP altinda kalir (uyari katmani ustte okunur)."""
    mb = MB(layout["seed"] + 300)
    rg = mb.rng
    for k, it in enumerate(es.details(layout)):
        x, y = it["pos"]
        s, a = it["size"], math.radians(it["rot"])
        X, Y = Vector((math.cos(a), math.sin(a), 0)) * s / 2, Vector((-math.sin(a), math.cos(a), 0)) * s / 2
        if it["kind"] in ("crest", "crack"):
            cell = ec.DECAL_CELLS["%s%d" % (it["kind"], it["var"] % 2)]
            mb.card((x, y, .0115 + .0004 * (k % 4)), X, Y, mat="EnvFloorDecal", uv=cell, normal=(0, 0, 1))
        elif it["kind"] == "leaf":
            mb.card((x, y, .0140 + .0006 * (k % 12)), X, Y, "leaf%d" % (it["var"] % 4), normal=(0, 0, 1))
        else:
            n = 4 + it["var"] % 3
            poly = [(math.cos(6.283 * q / n + rg.uniform(-.3, .3)) * s * rg.uniform(.35, .6),
                     math.sin(6.283 * q / n + rg.uniform(-.3, .3)) * s * rg.uniform(.25, .5)) for q in range(n)]
            mb.prism(poly, -.015, rg.uniform(.015, .0215), min(.007, s * .08), "EnvStone", tf=T(x, y, 0) @ RZ(it["rot"]), plane="xy")
    return mb


def build_cracks(layout):
    fl = layout["floor"]
    outline = [tuple(p) for p in fl["outline"]]
    mb = MB(layout["seed"] + 200)
    rg = random.Random(layout["seed"] * 17 + 3)

    def strand(p, ang, length, w, depth):
        pts, ws, base = [p], [w], ang
        L = 0
        while L < length:
            st = rg.uniform(.18, .55)
            ang = base + (ang - base) * .45 + rg.gauss(0, .62)
            p = (p[0] + math.cos(ang) * st, p[1] + math.sin(ang) * st)
            L += st
            if not inside(p, outline) or es.hole_at(layout, p, .15):
                break
            pts.append(p)
            ws.append(w * max(0.0, 1 - L / length) * rg.uniform(.6, 1.35) + .004)
            if depth < 3 and rg.random() < .30:
                strand(p, ang + rg.choice((-1, 1)) * rg.uniform(.5, 1.1), (length - L) * rg.uniform(.35, .7), ws[-1] * .7, depth + 1)
        if len(pts) < 2:
            return
        verts, faces = [], []
        for k, q in enumerate(pts):
            a, b = pts[max(k - 1, 0)], pts[min(k + 1, len(pts) - 1)]
            d = Vector((b[0] - a[0], b[1] - a[1]))
            d = d.normalized() if d.length > 1e-6 else Vector((1, 0))
            for s in (-1, 1):
                verts.append((q[0] - d.y * ws[k] * s, q[1] + d.x * ws[k] * s, .008 + .0006 * depth))
        for k in range(len(pts) - 1):
            i = 2 * k
            faces.append([i, i + 2, i + 3, i + 1])
        if face_normal([Vector(verts[i]) for i in faces[0]]).z < 0:
            faces = [f[::-1] for f in faces]
        uvs = [[(0, 0)] * 4 for _ in faces]
        mb.part(verts, faces, "EnvCrack", uvs, 0)
    for c in fl["cracks"]:
        strand(tuple(c["pos"]), math.radians(c["dir"]), c["length"], c.get("width", .035), 0)
    return mb


# ================================================================ cikti
def flatten_for_export(ob):
    """FBX icin: 180 derece Z donusu agin icine islenir (bkz. dosya basi)."""
    ob.data.transform(Matrix.Rotation(math.pi, 4, 'Z'))
    ob.data.update()


def export(ob, path):
    flatten_for_export(ob)
    tb.export_fbx(path, [ob], mesh_smooth_type='OFF')
    flatten_for_export(ob)


def record(ob, name, fbx, tags, origin):
    co = [v.co for v in ob.data.vertices]          # bound_box aktarim donusunden sonra bayat kalabiliyor
    mn = Vector([min(c[k] for c in co) for k in range(3)])
    mx = Vector([max(c[k] for c in co) for k in range(3)])
    tris = tb.tri_count(ob)
    return {
        "name": name, "fbx": fbx, "object": ob.name, "origin": origin,
        "size": [round(mx.x - mn.x, 3), round(mx.z - mn.z, 3), round(mx.y - mn.y, 3)],
        "boundsMin": [round(mn.x, 3), round(mn.z, 3), round(mn.y, 3)],
        "boundsMax": [round(mx.x, 3), round(mx.z, 3), round(mx.y, 3)],
        "tris": tris, "materials": [m.name for m in ob.data.materials], "tags": tags,
    }


def manifest_path():
    return "%s/%s.env.json" % (ec.KIT_DIR, ec.KIT)


def build_kit(only=None, *, standalone=False):
    """only: yalniz bu modullerin FBX'i yazilir (degismeyen FBX'ler Unity'de bosuna yeniden ice aktarilmasin)."""
    tb.reset_scene()
    recs, written = [], []
    if standalone and (not only or set(only) - MODULES.keys() or os.path.exists(manifest_path())):
        raise ValueError("Tekil modül için geçerli ad ve yeni bir kit klasörü gerekir.")
    for name, m in MODULES.items():
        if standalone and name not in only:
            continue
        mb = MB(m["seed"])
        m["fn"](mb, **m["kw"])
        ob = mb.finish(name)
        bpy.context.view_layer.update()
        path = "%s/%s.fbx" % (ec.FBX_DIR, name)
        if not only or name in only:
            export(ob, path)
            written.append(name)
        elif not os.path.exists(path):
            raise RuntimeError("FBX yok, kit --only listesine ekleyin: " + name)
        rec = record(ob, name, "Models/%s.fbx" % name, m["tags"], m["origin"])
        if "foreground" in m["tags"]:
            rec.update(corner=m["kw"]["corner"], fitDistance=ec.FIT_DISTANCE,
                       silhouetteArea=round(silhouette_area(mb, ec.TEX_DIR + "/T_EnvForeground_BaseColor.png"), 4))
        recs.append(rec)
    os.makedirs(ec.WORK, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=ec.KIT_BLEND, compress=True)
    old = ec.read_json(manifest_path()) if os.path.exists(manifest_path()) else {"modules": []}
    rooms = [r for r in old["modules"] if any(t.startswith("room:") for t in r["tags"])]
    write_manifest(recs + rooms)
    return {"modules": len(recs), "written": written, "tris": {r["name"]: r["tris"] for r in recs if r["name"] in written},
            "areas": {r["name"]: r["silhouetteArea"] for r in recs if "silhouetteArea" in r}}


def write_manifest(mods):
    ec.write_json(manifest_path(), {
        "schema": "tb.env.manifest/1", "kit": ec.KIT, "units": "m",
        "axes": "FBX, Unity'de kimlik donusle sahne uzayina oturur: x sag, y yukari, z kameradan uzaga; modul on yuzu -z.",
        "uv": {"UV0": "metre tabanli; doseme islenmis, malzeme tiling = 1", "UV1": "Floor_* ve Inlay_*: arena 0..1 (layout.floor.uvRect)",
               "UV2": "yalniz Inlay_*, EnvInlay yuvasi: x = Tempo Kanali mesafesi 0..1, y = kol kimligi; FBX'te ucuncu UV katmani",
               "UV3": "yalniz Inlay_*, EnvInlay yuvasi: x = serite enine koordinat -1..1 (orta 0), y = 1 (kanal verisi gecerli); dorduncu katman"},
        "modules": mods, "materials": ec.MATERIALS,
    })


def build_room(layout_path, only=None):
    """only: yalniz bu parcalarin (Floor, Inlay, Cracks, Details) FBX'i yeniden yazilir."""
    layout = ec.read_json(layout_path)
    scene = layout["scene"]
    out = os.path.dirname(os.path.abspath(layout_path)).replace("\\", "/")
    tb.reset_scene()
    recs, obs = [], []
    floor, uv2 = build_floor(layout)
    parts = [("Floor", floor, uv2, ["floor"]), ("Inlay", build_inlay(layout), uv2, ["inlay", "tier1Glow"]),
             ("Cracks", build_cracks(layout), None, ["crack", "tier3Crack"])]
    if layout["floor"].get("detailSpec"):
        parts.append(("Details", build_details(layout), None, ["floorDetail"]))
    for kind, mb, u, tags in parts:
        name = "%s_%s" % (kind, scene)
        ob = mb.finish(name, u, channels=kind == "Inlay")
        bpy.context.view_layer.update()
        if not only or kind in only:
            export(ob, "%s/Models/%s.fbx" % (out, name))
        recs.append(record(ob, name, "Models/%s.fbx" % name, tags + ["room:" + scene], "sahne kokeni"))
        obs.append(ob)
    bpy.ops.wm.save_as_mainfile(filepath="%s/room_%s.blend" % (ec.WORK, scene), compress=True)
    if os.path.normpath(out) == os.path.normpath(ec.KIT_DIR):
        old = ec.read_json(manifest_path())
        keep = [r for r in old["modules"] if "room:" + scene not in r["tags"]]
        if only:                                 # yazilmayan parcanin kaydi diskteki FBX'i anlatmaya devam eder
            on_disk = {r["name"]: r for r in old["modules"]}
            recs = [r if r["name"].split("_")[0] in only else on_disk[r["name"]] for r in recs]
        write_manifest(keep + recs)
    return {"room": scene, "tris": {r["name"]: r["tris"] for r in recs}}


if __name__ == "__main__":
    a = tb.script_args()
    res = build_kit(a[1].split(",") if len(a) > 1 else None, standalone=a[0] == "module") if a[0] in ("kit", "module") else build_room(a[1], a[2].split(",") if len(a) > 2 else None)
    print("TB_RESULT " + json.dumps(res))
