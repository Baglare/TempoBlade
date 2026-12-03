"""Paket 5 (oda cesitliligi) modulleri: savas odalari ve boss arenalarinin kendine ozgu parcalari.

env_kit.py bu dosyayi register(module, yardimcilar) ile cagirir; ayni kit, malzeme ve trim sheet kullanilir.
Modul yerel uzayi env_kit ile aynidir: x sag, y kameradan uzaga, z yukari; on yuz -y. Koken taban ortasidir.
"""
import math

from mathutils import Matrix, Vector

from env_geo import RX, RY, RZ, T


def drum(mb, x0, x1, r, tf, broken_end=None):
    """Yatik yivli sutun parcasi: ekseni x, x0..x1, yaricap r; yere oturur (z = r)."""
    L = x1 - x0
    prof = [(r * .97, 0), (r, .08), (r * .99, L * .5), (r * .98, L - .08), (r * .95, L)]
    M = tf @ T(x0, 0, r) @ RY(90)
    mb.lathe(prof, 40, "EnvStone", flutes=12, depth=.13, fl=(.06, L - .06), tf=M, cap=True)
    if broken_end is not None:
        rg = mb.rng
        xe = x1 if broken_end > 0 else x0
        for k in range(7):
            a = k * 2.2
            mb.rock(tuple(tf @ Vector((xe + rg.uniform(-.12, .12), math.cos(a) * r * .55, r + math.sin(a) * r * .55))),
                    (.28, .32, .32), 10, "EnvStone", .015)


def link(mb, c, axis_deg, tilt, size=.34, mat="EnvMetal"):
    """Zincir halkasi: kapali oval suprurme."""
    w, h = size * .55, size
    path = [(math.cos(2 * math.pi * k / 12) * w, 0, math.sin(2 * math.pi * k / 12) * h) for k in range(12)]
    prof = [(math.cos(2 * math.pi * k / 6) * .045, math.sin(2 * math.pi * k / 6) * .045) for k in range(7)]
    M = T(*c) @ RZ(axis_deg) @ RX(tilt)
    mb.sweep(path, prof, mat, None, (0, -1, 0), closed=True, tf=M, smooth=70)


def chain(mb, pts, size=.34, mat="EnvMetal"):
    """pts boyunca halka dizisi; ardisik halkalar 90 derece doner."""
    acc = 0.0
    out = []
    for a, b in zip(pts, pts[1:]):
        d = Vector(b) - Vector(a)
        L = d.length
        n = max(1, int(L / (size * 1.05)))
        yaw = math.degrees(math.atan2(d.y, d.x)) - 90
        pitch = math.degrees(math.atan2(d.z, math.hypot(d.x, d.y)))
        for k in range(n):
            p = Vector(a) + d * ((k + .5) / n)
            out.append((p, yaw, pitch))
    for i, (p, yaw, pitch) in enumerate(out):
        M = T(*p) @ RZ(yaw) @ RX(90 - pitch) @ RY(90 if i % 2 else 0)
        w, h = size * .55, size
        path = [(math.cos(2 * math.pi * k / 10) * w, 0, math.sin(2 * math.pi * k / 10) * h) for k in range(10)]
        prof = [(math.cos(2 * math.pi * k / 5) * .042, math.sin(2 * math.pi * k / 5) * .042) for k in range(6)]
        mb.sweep(path, prof, mat, None, (0, -1, 0), closed=True, tf=M, smooth=70)
    acc += 0


def register(module, h):

    @module("Column_Fallen", 301, ["column", "broken", "cover"], "yatik govdenin ortasi, zemin; eksen x (5.6 m)")
    def _(mb):
        """Devrilmis sutun: kaide bir uca yatmis, govde uc kopuk tambur, aralarinda kirik ve kristal."""
        rg = mb.rng
        I = Matrix.Identity(4)
        mb.box((-2.55, 0, 0), (1.0, 1.7, 1.24), .04, "EnvStone", row="quatre", tf=RY(-9))       # kaide (devrilmis)
        mb.box((-2.55, 0, 1.2), (1.12, 1.82, .12), .02, "EnvGold", tf=RY(-9))
        drum(mb, -2.0, -.35, .6, I @ RZ(3), broken_end=1)
        drum(mb, -.15, 1.55, .58, T(0, .12, 0) @ RZ(-6), broken_end=-1)
        drum(mb, 1.8, 2.75, .55, T(0, -.1, 0) @ RZ(11) @ T(0, 0, -.08), broken_end=1)
        for k in range(9):                                        # kirik kenarinda dokulen taslar
            x = rg.choice((-.25, 1.65, 2.9)) + rg.uniform(-.4, .4)
            s = rg.uniform(.15, .38)
            mb.rock((x, rg.uniform(-.9, .9), s * .35), (s, s * .9, s * .6), 10, "EnvRock" if k % 3 else "EnvStone", .015)
        for x, d in ((-.25, (0, -.4, 1)), (1.7, (.3, .3, 1)), (2.9, (.6, -.2, 1))):
            mb.crystal((x, 0, .55), Vector(d).normalized(), rg.uniform(.7, 1.1), .09, 5, "EnvCrystal")

    @module("Throne_Broken", 302, ["monument", "throne", "broken"], "oturagin on alt kenari ortasi; arka -> +y")
    def _(mb):
        """Kirik taht: genis oturak, iki parcaya ayrilmis yuksek sirtlik; yarikta isik, kollarda altin, cevresinde kristal."""
        rg = mb.rng
        mb.stack([(3.6, 2.6, .35, "dentil"), (3.2, 2.3, .3)], cy=.9)
        mb.box((0, .85, .65), (2.4, 1.6, .55), .05, "EnvStone", row="quatre")                        # oturak
        mb.box((0, .06, 1.17), (2.5, .14, .06), .01, "EnvGold")
        for s in (-1, 1):                                                                           # kollar
            mb.box((s * 1.35, .85, .65), (.42, 1.7, 1.0), .05, "EnvStone")
            mb.box((s * 1.35, .05, 1.6), (.5, .3, .14), .02, "EnvGold")
            mb.star((s * 1.35, -.02, 1.35), .13, .3, .08)
        for s, lean in ((-1, -7), (1, 9)):                                                          # kirik sirtlik iki yari
            M = T(s * .62, 1.55, 1.2) @ RY(lean) @ T(-s * .62, -1.55, -1.2)
            mb.box((s * .62, 1.55, 1.2), (1.18, .4, 4.4), .05, "EnvStone", row="tracery", tf=M, taper=.85)
            mb.box((s * .62, 1.45, 5.5), (1.24, .5, .22), .03, "EnvGold", tf=M)
            for k in range(3):
                mb.crystal(tuple(M @ Vector((s * 1.2, 1.55, 2.4 + k * 1.1))), Vector((s, rg.uniform(-.3, .3), .5)).normalized(),
                           rg.uniform(.5, .9), .08, 5, "EnvCrystal")
        pts = []                                                                                    # sirtliktaki isik yarigi
        for i in range(12):
            t = i / 11
            pts.append(((rg.uniform(-.06, .06)) * (1 - t), 1.36, 1.35 + 4.3 * t))
        poly = [(x - .05 * math.sin(math.pi * (z - 1.35) / 4.3), z) for x, _, z in pts] + \
               [(x + .07 * math.sin(math.pi * (z - 1.35) / 4.3), z) for x, _, z in pts[::-1]]
        mb.prism(poly, 1.3, 1.4, .005, "EnvGlowViolet", plane="xz")
        for k in range(6):                                                                          # basamak kristalleri
            a = rg.uniform(-2.6, -.5)
            mb.crystal((math.cos(a) * 2.1, .9 + math.sin(a) * 1.4, .3), Vector((math.cos(a), math.sin(a), 1.4)).normalized(),
                       rg.uniform(.6, 1.3), .1, 5, "EnvCrystal")

    @module("Chain_Anchor", 303, ["monument", "chain", "wall"], "tasin taban ortasi; zincir -y yonunde yere uzanir")
    def _(mb):
        """Zincir capasi: altin bantli kalin dikilitas, tepesinde halka; kopuk zincir halkasindan yere, arenaya dogru uzanir."""
        rg = mb.rng
        mb.stack([(1.9, 1.9, .35, "dentil"), (1.6, 1.6, .25)])
        mb.box((0, 0, .6), (1.15, 1.15, 3.1), .05, "EnvStone", row="quatre", taper=.82)
        for z in (1.0, 2.6):
            mb.box((0, 0, z), (1.24 - (z - 1) * .08, 1.24 - (z - 1) * .08, .16), .02, "EnvGold")
        mb.box((0, 0, 3.7), (.8, .8, .5), .04, "EnvStone", taper=.6)
        mb.crystal((0, 0, 4.15), (0, 0, 1), .9, .2, 6, "EnvCrystal")
        R = T(0, -.62, 3.0)
        path = [(math.cos(2 * math.pi * k / 16) * .42, 0, math.sin(2 * math.pi * k / 16) * .42) for k in range(16)]
        prof = [(math.cos(2 * math.pi * k / 6) * .07, math.sin(2 * math.pi * k / 6) * .07) for k in range(7)]
        mb.sweep(path, prof, "EnvGold", None, (0, -1, 0), closed=True, tf=R @ RX(90), smooth=70)
        sag = [(0, -.75, 2.6), (0, -1.1, 1.4), (.15, -1.6, .35), (.3, -2.6, .08), (.1, -3.8, .08), (-.25, -4.6, .08)]
        chain(mb, sag, .42, "EnvMetal")
        mb.rock((-.4, -4.95, .12), (.35, .3, .2), 10, "EnvRock", .01)                              # kopuk uc

    @module("Fountain_Frozen", 304, ["monument", "fountain", "sealed"], "havuz merkezi, zemin")
    def _(mb):
        """Donmus cesme: sekizgen havuz, ortada kademeli ayak; su, sicradigi anda kristale donmus."""
        rg = mb.rng
        mb.lathe([(2.05, 0), (2.05, .5), (1.95, .58), (1.78, .58), (1.78, .2), (0, .2)], 8, "EnvStone", cap=False, smooth=20)
        mb.lathe([(2.08, .5), (2.08, .56), (1.96, .6)], 8, "EnvGold", cap=False, smooth=20)
        mb.lathe([(1.76, .38), (0, .38)], 24, "EnvCrystal", cap=False)                               # donmus su yuzu
        mb.lathe([(.42, .2), (.36, .7), (.3, 1.4), (.72, 1.55), (.72, 1.66), (.2, 1.72), (.18, 2.3), (.42, 2.42), (0, 2.5)], 16,
                 "EnvStone", flutes=8, depth=.08, fl=(.3, 1.3))
        mb.lathe([(.74, 1.6), (.74, 1.64), (.7, 1.66)], 16, "EnvGold", cap=False)
        for k in range(14):                                                                         # donmus sicrama
            a = 2 * math.pi * k / 14 + rg.uniform(-.1, .1)
            up = rg.uniform(.2, .9)
            d = Vector((math.cos(a), math.sin(a), up)).normalized()
            base = (math.cos(a) * .6, math.sin(a) * .6, 1.66) if k % 2 else (math.cos(a) * .25, math.sin(a) * .25, 2.45)
            mb.crystal(base, d, rg.uniform(.6, 1.3), rg.uniform(.05, .09), 5, "EnvCrystal")
        for k in range(8):
            a = rg.uniform(0, 2 * math.pi)
            mb.crystal((math.cos(a) * 1.3, math.sin(a) * 1.3, .38), (math.cos(a) * .3, math.sin(a) * .3, 1), rg.uniform(.25, .6), .06,
                       5, "EnvCrystal")

    @module("Anchor_Nail", 305, ["interactable", "frozen"], "civinin zemine girdigi nokta")
    def _(mb):
        """Asili levhanin zemindeki civisi: altin halka, ortada ince kristal civi, cevresinde ucu yukari dort kiymik.
        Oyunda vurulur; levha duser."""
        rg = mb.rng
        mb.lathe([(.62, 0), (.62, .03), (.5, .045), (.5, 0)], 24, "EnvGold", cap=False)
        mb.lathe([(.36, 0), (.36, .02), (.0, .02)], 16, "EnvStone", cap=False)
        mb.crystal((0, 0, 0), (0, 0, 1), .8, .06, 4, "EnvGlowViolet", foot=.9)
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            mb.crystal((math.cos(a) * .3, math.sin(a) * .3, 0), (math.cos(a) * .5, math.sin(a) * .5, 1), rg.uniform(.3, .45), .04, 4,
                       "EnvCrystal")
