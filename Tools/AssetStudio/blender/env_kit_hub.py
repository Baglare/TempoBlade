"""Hub "Duran Saniye" modulleri: yildizin kirildigi anin durdurulmus hali.

env_kit.py bu dosyayi register(module, yardimcilar) ile cagirir; moduller ayni kit, ayni malzeme ve ayni
trim sheet'i kullanir (savas odalariyla ayni gorunum kurali). Modul yerel uzayi env_kit ile aynidir:
x sag, y kameradan uzaga, z yukari; on yuz -y.
"""
import math

from mathutils import Matrix, Vector

from env_geo import RX, RY, RZ, T

SQ = [(-.012, -.012), (-.012, .012), (.012, .012), (.012, -.012), (-.012, -.012)]


def sq(r):
    return [(-r, -r), (-r, r), (r, r), (r, -r), (-r, -r)]


def torn_poly(rg, w, d, n=9):
    """Yildiz bicimli yirtik levha cokgeni (saat yonu tersi, merkez icerde)."""
    angs = sorted(rg.uniform(0, 2 * math.pi) for _ in range(n))
    out = []
    for a in angs:
        r = rg.uniform(.62, 1.0)
        out.append((math.cos(a) * w / 2 * r, math.sin(a) * d / 2 * r))
    return out


def frozen_slab(mb, w, d, deep, gold=0, chips=3):
    """Zeminden kopmus levha: ust yuz z = 0, altinda yirtik kaya. gold: ustten gecen kakma kirigi sayisi."""
    rg = mb.rng
    poly = torn_poly(rg, w, d)
    mb.prism(poly, -.24, 0.0, .035, "EnvStone", plane="xy")
    mb.rock((rg.uniform(-.1, .1) * w, rg.uniform(-.1, .1) * d, -.24 - deep * .32), (w * .72, d * .66, deep), 18, "EnvRock",
            .03, down=1.9)
    for k in range(gold):
        a = rg.uniform(0, math.pi)
        L = min(w, d) * rg.uniform(.55, .85)
        mb.box((rg.uniform(-.15, .15) * w, rg.uniform(-.15, .15) * d, -.006), (L, .10, .022), .005, "EnvGold", tf=RZ(math.degrees(a)))
    for k in range(chips):
        p = poly[rg.randrange(len(poly))]
        s = rg.uniform(.10, .26)
        mb.rock((p[0] * 1.08, p[1] * 1.08, -.12), (s, s * .8, s * .7), 10, "EnvStone", .012)


def weapon_proxy(mb, kind, M):
    """Dukkanda havada donmus silah vekili (onizleme). Oyunda gercek silah modeli asilir."""
    blade = [(-.05, -.006), (-.05, .006), (.05, .006), (.05, -.006), (-.05, -.006)]
    old = mb.m
    mb.m = old @ M
    if kind == "spear":
        mb.tube([(0, 0, -1.0), (0, 0, .9)], [.028, .028], 6, "EnvMetal", smooth=0)
        mb.box((0, 0, .82), (.16, .05, .05), .01, "EnvGold")
        mb.crystal((0, 0, .9), (0, 0, 1), .42, .06, 4, "EnvCrystal")
    elif kind == "katana":
        path = [(.06 * (t / 8) ** 2, 0, -.05 + .95 * t / 8) for t in range(9)]
        mb.sweep(path, [(-.032, -.005), (-.032, .005), (.024, .005), (.024, -.005), (-.032, -.005)], "EnvMetal", None, (0, -1, 0))
        mb.lathe([(.07, -.02), (.07, .0)], 8, "EnvGold", (0, 0, -.06), smooth=0)
        mb.tube([(0, 0, -.06), (0, 0, -.36)], [.022, .02], 6, "EnvMetal", smooth=0)
        mb.crystal((.05, 0, .9), (.1, 0, 1), .18, .022, 4, "EnvCrystal")
    elif kind == "scythe":
        mb.tube([(0, 0, -1.0), (.05, 0, .1), (0, 0, .85)], [.026, .026, .024], 6, "EnvMetal")
        arc = [(-.02 - .78 * math.sin(t * math.pi / 2 / 8), 0, .85 - .30 * (1 - math.cos(t * math.pi / 2 / 8))) for t in range(9)]
        mb.sweep(arc, [(-.07, -.006), (-.07, .006), (.04, .006), (.04, -.006), (-.07, -.006)], "EnvCrystal", None, (0, -1, 0))
    elif kind == "hammer":
        mb.tube([(0, 0, -.8), (0, 0, .55)], [.03, .03], 6, "EnvMetal", smooth=0)
        mb.box((0, 0, .5), (.46, .22, .26), .03, "EnvMetal")
        for s in (-1, 1):
            mb.box((s * .16, 0, .49), (.04, .24, .28), .006, "EnvGold")
        mb.crystal((0, -.115, .63), (0, -1, 0), .07, .05, 4, "EnvGlowViolet")
    elif kind == "dual":
        for s in (-1, 1):
            R = Matrix.Translation((s * .08, 0, 0)) @ RY(s * 14)
            mb.sweep([(0, 0, -.02), (0, 0, .62)], blade, "EnvCrystal" if s > 0 else "EnvMetal", None, (0, -1, 0), tf=R)
            mb.tube([(0, 0, -.02), (0, 0, -.24)], [.02, .018], 5, "EnvMetal", smooth=0)
    mb.m = old


def register(module, h):
    lantern = h["lantern"]

    # ------------------------------------------------------------ donmus parcalar
    @module("FrozenSlab_A", 201, ["frozen", "float"], "ust yuz ortasi")
    def _(mb):
        frozen_slab(mb, 2.3, 1.8, 1.1, gold=1)

    @module("FrozenSlab_B", 202, ["frozen", "float"], "ust yuz ortasi")
    def _(mb):
        frozen_slab(mb, 1.5, 1.2, .8)

    @module("FrozenSlab_C", 203, ["frozen", "float"], "ust yuz ortasi")
    def _(mb):
        frozen_slab(mb, 3.0, 2.2, 1.4, gold=2, chips=5)

    @module("FrozenShard", 204, ["frozen", "float"], "parca bulutunun merkezi")
    def _(mb):
        rg = mb.rng
        for k in range(7):
            p = (rg.uniform(-.6, .6), rg.uniform(-.5, .5), rg.uniform(-.5, .5))
            s = rg.uniform(.10, .30)
            mb.rock(p, (s, s * .8, s * .6), 10, "EnvStone" if k % 2 else "EnvRock", .01)
        for k in range(3):
            d = Vector((rg.uniform(-1, 1), rg.uniform(-1, 1), rg.uniform(-.2, 1))).normalized()
            mb.crystal(d * .2, d, rg.uniform(.35, .6), rg.uniform(.04, .07), 5, "EnvCrystal")

    # ------------------------------------------------------------ kirilma merkezi: Kosuyu Baslat
    @module("Hub_Epicenter", 211, ["landmark", "frozen", "station"], "merkez, zemin")
    def _(mb):
        """Yarik: kirilmanin durdugu yer. Basamakli halka disa dogru savrulurken donmus; ortada dikey isik yarigi."""
        rg = mb.rng
        mb.lathe([(2.05, 0), (2.05, .16), (2.0, .2), (1.6, .2), (1.6, .3), (0.0, .3)], 48, "EnvStone", cap=False, smooth=35)
        mb.lathe([(1.86, .205), (1.86, .216), (1.76, .216), (1.76, .205)], 48, "EnvGold", cap=False)
        prof = [(3.55, 0), (3.55, .16), (3.50, .19), (3.08, .19), (3.08, .34), (3.03, .37), (2.55, .37), (2.55, .52), (2.50, .55),
                (2.22, .55), (2.22, 0)]
        n_seg = 8
        for k in range(n_seg):
            span = 360 / n_seg - rg.uniform(7, 13)
            a0 = k * 360 / n_seg + rg.uniform(-3, 3)
            mid = math.radians(a0 + span / 2)
            rad = Vector((math.cos(mid), math.sin(mid), 0))
            tan = Vector((-math.sin(mid), math.cos(mid), 0))
            back = math.sin(mid) > -.5                                             # kameraya bakan yan az savrulur
            push = rg.uniform(.7, 1.7) * (1.0 if back else .4)
            lift = rg.uniform(.5, 1.9) * (1.0 if back else .3)
            tilt = math.radians(rg.uniform(14, 34) * (1.0 if back else .5))
            ctr = rad * 2.9
            M = T(*(rad * push + Vector((0, 0, lift)))) @ T(*ctr) @ Matrix.Rotation(-tilt, 4, tan) @ T(*(-ctr))
            mb.lathe(prof, 7, "EnvStone", arc=span, phase=math.radians(a0), tf=M, smooth=35)
            mb.lathe([(2.8, .555), (2.8, .566), (2.7, .566), (2.7, .555)], 7, "EnvGold", arc=span, phase=math.radians(a0), tf=M,
                     cap=False)
            for _ in range(3):                     # kopma yuzundeki kaya kiriklari
                b = math.radians(a0 + rg.choice((0, span)))
                p = Vector((math.cos(b) * 2.9, math.sin(b) * 2.9, .2))
                s = rg.uniform(.12, .3)
                mb.rock(tuple(M @ p), (s, s, s * .8), 10, "EnvRock", .015)
        # yarik: kameraya bakan, kirik kenarli dikey isik
        pts = []
        H, W = 6.4, .82
        n = 14
        for i in range(n + 1):
            t = i / n
            w = W * math.sin(math.pi * t) ** .8 * (1 + rg.uniform(-.35, .25))
            pts.append((w, .25 + H * t))
        left = [(-x * rg.uniform(.6, 1.1), z) for x, z in pts[1:-1]]
        poly = [pts[0]] + pts[1:-1] + [pts[-1]] + left[::-1]
        poly = [(x + .08 * math.sin(z * 2.1), z) for x, z in poly]
        mb.prism(poly, -.04, .04, .01, "EnvGlowViolet", plane="xz")
        for x, z in poly[1:-1]:
            if rg.random() < .7:
                d = Vector((math.copysign(1, x), rg.uniform(-.5, .5), rg.uniform(-.3, .5))).normalized()
                mb.crystal((x * 1.05, 0, z), d, rg.uniform(.22, .7), rg.uniform(.04, .09), 5, "EnvCrystal")
        for k in range(16):                        # yariktan firlayip donmus kaya ve kristal kiriklari
            a = rg.uniform(0, 2 * math.pi)
            r = rg.uniform(.9, 2.6)
            z = rg.uniform(.9, 4.8)
            d = Vector((math.cos(a), math.sin(a), rg.uniform(-.1, .4))).normalized()
            if k % 3:
                s = rg.uniform(.12, .32)
                mb.rock((math.cos(a) * r, math.sin(a) * r, z), (s, s * .8, s * .7), 10, "EnvRock", .012)
            else:
                mb.crystal((math.cos(a) * r, math.sin(a) * r, z), d, rg.uniform(.3, .6), rg.uniform(.04, .07), 5, "EnvCrystal")

    # ------------------------------------------------------------ Demirci: dusen levhada ors
    @module("Hub_Forge", 212, ["station", "frozen", "light"], "levhanin alt izdusumu ortasi, zemin")
    def _(mb):
        rg = mb.rng
        tilt = RY(-5) @ RX(3)
        top = .62
        mb.m = T(0, 0, top) @ tilt
        frozen_slab(mb, 3.9, 2.9, 1.0, gold=1, chips=6)
        # ors: tas kaide + metal govde (hull) + boynuz
        z = mb.stack([(.72, .56, .16), (.58, .44, .38, "quatre"), (.70, .52, .10)], cx=-.35, cy=-.1, bevel=.025)
        body = [(x, y, z + q) for x in (-.62, -.10) for y in (-.32, .02) for q in (0, .20)] + \
               [(x, y, z + .28) for x in (-.72, .02) for y in (-.33, .03)] + [(.38, -.15, z + .26), (.40, -.15, z + .22),
                                                                           (.02, -.25, z + .14), (.02, -.05, z + .14)]
        mb.hull(body, "EnvMetal", .02)
        mb.box((-.33, -.14, z + .29), (.62, .08, .03), .008, "EnvGlowAmber")   # oste soguyan kor bicak
        # ocak: tas govde, metal kase, kor ve alev
        hz = mb.stack([(1.15, .95, .18), (1.0, .82, .62, "panel"), (1.18, .98, .12, "cove")], cx=1.05, cy=.45, bevel=.03)
        mb.lathe([(.36, 0), (.44, .08), (.40, .16), (.30, .12)], 10, "EnvMetal", (1.05, .45, hz), cap=False, smooth=25)
        for k in range(9):
            a = k * 2.399
            d = .06 + .03 * k
            mb.rock((1.05 + math.cos(a) * d, .45 + math.sin(a) * d, hz + .1), (.13, .11, .09), 8, "EnvGlowAmber", .01)
        # donmus alev: savrulma aninda katilasmis kehribar diller (kart degil, kati kristal)
        for k, (ang, ln, lean) in enumerate([(0, .95, 0), (70, .7, .35), (150, .62, .45), (215, .78, .3), (290, .55, .5)]):
            a = math.radians(ang)
            off = .07 if k else 0
            mb.crystal((1.05 + math.cos(a) * off, .45 + math.sin(a) * off, hz + .1),
                       (math.cos(a) * lean + .25, math.sin(a) * lean, 1), ln, .11 if k else .14, 5, "EnvGlowAmber")
        # ocak bacasi: ince tas govde, ustte yildiz
        mb.stack([(.42, .36, 1.3, "quatre", .8), (.42, .36, .12)], cx=1.05, cy=.72, z=hz + .12, bevel=.02)
        mb.star((1.05, .53, hz + 1.0), .12, .22, .04)
        # havada donmus cekic: ors ustunde, inise gecmeden
        mb.m = T(0, 0, top) @ tilt @ T(-.30, -.15, 1.62) @ RY(-38)
        mb.tube([(0, 0, 0), (-.62, 0, 0)], [.03, .026], 6, "EnvMetal", smooth=0)
        mb.box((.04, 0, -.11), (.13, .16, .22), .02, "EnvMetal")
        mb.box((.04, 0, -.02), (.135, .165, .03), .006, "EnvGold")
        # donmus kivilcimlar
        mb.m = T(0, 0, top) @ tilt
        for k in range(14):
            d = Vector((rg.uniform(-1, 1), rg.uniform(-1, 1), rg.uniform(.2, 1))).normalized()
            p = Vector((-.33, -.14, z + .3)) + d * rg.uniform(.2, .75)
            mb.crystal(tuple(p), d, rg.uniform(.06, .14), .012, 3, "EnvGlowAmber")
        # alet askisi: iki direk, kiskaclar
        for s in (-1, 1):
            mb.box((-1.35 + s * .38, .85, 0), (.10, .10, 1.25), .015, "EnvMetal")
        mb.tube([(-1.82, .85, 1.18), (-.88, .85, 1.18)], [.025, .025], 6, "EnvMetal", smooth=0)
        for k in range(3):
            x = -1.6 + k * .26
            mb.tube([(x, .80, 1.16), (x + .03, .78, .62), (x - .02, .76, .48)], [.016, .014, .01], 5, "EnvMetal")
        mb.m = Matrix.Identity(4)

    # ------------------------------------------------------------ Dukkan: tezgah ve havada donmus silahlar
    @module("Hub_Stall", 213, ["station", "light"], "tezgah tabani ortasi, zemin")
    def _(mb):
        z = mb.stack([(3.4, 1.0, .14), (3.2, .86, .78, "quatre"), (3.5, 1.08, .12, "cove")], bevel=.03)
        for s in (-1, 1):
            mb.box((s * 1.25, -.55, .14), (.16, .04, .7), .01, "EnvGold")
        # arka cerceve: iki ayak, sivri kemer
        for s in (-1, 1):
            mb.stack([(.62, .62, .22), (.46, .46, 2.9, "panel"), (.56, .56, .14, "cove")], cx=s * 2.05, cy=.75, bevel=.03)
            mb.crystal((s * 2.05, .75, 3.26), (0, 0, 1), .55, .09, 5, "EnvGlowViolet")
        path, apex = h["lancet_path"](1.83, 3.1, 12, 3.1)
        mb.sweep([(x, .75, zz) for x, zz in path], [(-.13, -.16), (-.13, .16), (.13, .16), (.13, -.16), (-.13, -.16)], "EnvTrim",
                 [("tracery", .1, .9)] * 4, (0, -1, 0))
        mb.star((0, .58, apex - .25), .22, .40, .07)
        # kemerden sarkan iki fener
        for s in (-1, 1):
            mb.m = T(s * 1.55, .75, 0)
            for k in range(4):
                c = 2.95 - k * .15
                pts = [(math.cos(2 * math.pi * j / 8) * .045, math.sin(2 * math.pi * j / 8) * .09) for j in range(8)]
                mb.sweep([((0, p[0], c + p[1]) if k % 2 else (p[0], 0, c + p[1])) for p in pts], SQ, "EnvMetal", None,
                         (1, 0, 0) if k % 2 else (0, 1, 0), True)
            lantern(mb, 2.33)
            mb.m = Matrix.Identity(4)
        # havada donmus bes silah: tezgahin ustunde yay
        for k, kind in enumerate(("spear", "katana", "scythe", "hammer", "dual")):
            x = -1.45 + k * .72
            zc = z + 1.15 + .22 * math.sin(k * 1.7) + (.25 if k == 2 else 0)
            M = T(x, .05, zc) @ RY(-28 + 14 * k) @ RX(-8 + 4 * k)
            weapon_proxy(mb, kind, M)
            mb.sweep([(x + math.cos(2 * math.pi * j / 24) * .30, .30, zc + math.sin(2 * math.pi * j / 24) * .30) for j in range(24)],
                     sq(.008), "EnvGold", None, (0, -1, 0), True)

    # ------------------------------------------------------------ Nabiz Odasi: zincirlere asili kalp-can
    @module("Hub_HeartBell", 214, ["station", "landmark"], "iki ayagin ortasi, zemin")
    def _(mb):
        rg = mb.rng
        span = 2.7
        for s in (-1, 1):
            mb.stack([(1.0, 1.0, .3), (.86, .86, .22, "cove"), (.62, .62, 1.9, "panel"), (.80, .80, .18, "cove"),
                      (.70, .70, .3, "quatre")], cx=s * span, bevel=.035)
            mb.crystal((s * span, -.32, 1.6), (0, -.2, 1), .9, .1, 5, "EnvGlowViolet")
        path, apex = h["lancet_path"](span, 2.9, 14, 2.9, 1.15)
        mb.sweep([(x, 0, zz) for x, zz in path[1:-1]], [(-.16, -.22), (-.16, .22), (.16, .22), (.16, -.22), (-.16, -.22)], "EnvTrim",
                 [("tracery", .1, .9)] * 4, (0, -1, 0))
        mb.star((0, -.24, apex + .1), .26, .48, .08)
        bell_top = apex - .9
        # zincir
        for k in range(6):
            c = apex - .2 - k * .12
            pts = [(math.cos(2 * math.pi * j / 8) * .05, math.sin(2 * math.pi * j / 8) * .08) for j in range(8)]
            mb.sweep([((0, p[0], c + p[1]) if k % 2 else (p[0], 0, c + p[1])) for p in pts], sq(.016), "EnvMetal", None,
                     (1, 0, 0) if k % 2 else (0, 1, 0), True)
        # kalp-can: sol yari iblis (tas, catlak, mor), sag yari insan (altin, uykuda)
        prof = [(.05, 0), (.22, -.06), (.38, -.22), (.50, -.48), (.60, -.80), (.70, -1.10), (.86, -1.34), (.92, -1.44),
                (.88, -1.50), (.80, -1.46)]
        prof = [(r * 1.3, bell_top + z * 1.2) for r, z in prof]
        heart = lambda a, z: 1 + .10 * math.cos(2 * a) ** 2 * max(0, (z - bell_top + .5))
        mb.lathe(prof, 14, "EnvStone", phase=math.pi / 2, arc=180, wob=heart, cap=False, smooth=60)
        mb.lathe(prof, 14, "EnvGold", phase=-math.pi / 2, arc=180, wob=heart, cap=False, smooth=60)
        mb.lathe([(1.0, -1.68), (.7, -1.56), (.26, -1.46), (0, -1.44)], 14, "EnvMetal", (0, 0, bell_top), cap=False)
        # sol yarida catlak: dikey mor yarik ve kucuk kristaller
        for k in range(7):
            t = k / 6
            z = bell_top - .3 - 1.35 * t
            r = .42 + .72 * t
            a = math.radians(205 + 12 * math.sin(k * 2.2))
            mb.crystal((math.cos(a) * r, math.sin(a) * r, z), (math.cos(a), math.sin(a), .3), .14 + .1 * t, .03, 4, "EnvGlowViolet")
        mb.crystal((0, 0, bell_top - 1.5), (0, 0, -1), .8, .1, 6, "EnvCrystal")   # dil
        # zemin: dusuk platform ve iki yari halka
        mb.lathe([(1.7, 0), (1.7, .12), (1.62, .16), (0, .16)], 40, "EnvStone", cap=False)
        mb.lathe([(1.40, .165), (1.40, .176), (1.30, .176), (1.30, .165)], 20, "EnvGold", phase=-math.pi / 2, arc=180, cap=False)
        mb.lathe([(1.40, .165), (1.40, .176), (1.30, .176), (1.30, .165)], 20, "EnvGlowViolet", phase=math.pi / 2, arc=180, cap=False)
        _ = rg

    # ------------------------------------------------------------ Muhur Sunagi: dort Muhurdar tasi
    def sigil(mb, kind, x, y, z, M):
        old = mb.m
        mb.m = old @ M
        f, b = y - .03, y
        if kind == "saat":          # kum saati
            mb.prism([(-.20, .26), (.20, .26), (0, .02)], f, b, .006, "EnvGold", plane="xz", tf=T(x, 0, z - .02))
            mb.prism([(-.20, -.22), (0, -.02), (.20, -.22)], f, b, .006, "EnvGold", plane="xz", tf=T(x, 0, z - .02))
            mb.box((x, y - .02, z + .24), (.5, .03, .04), .006, "EnvGold")
            mb.box((x, y - .02, z - .28), (.5, .03, .04), .006, "EnvGold")
        elif kind == "ors":         # ors
            mb.prism([(-.26, .10), (.30, .10), (.20, -.02), (.08, -.04), (.10, -.18), (-.12, -.18), (-.10, -.04), (-.18, 0)], f, b,
                     .006, "EnvGold", plane="xz", tf=T(x, 0, z))
            mb.prism([(-.26, .10), (-.42, .14), (-.26, .02)], f, b, .006, "EnvGold", plane="xz", tf=T(x, 0, z))
        elif kind == "koro":        # uc halka
            for k in range(3):
                a = math.radians(90 + 120 * k)
                cx, cz = x + math.cos(a) * .12, z + math.sin(a) * .12
                mb.sweep([(cx + math.cos(2 * math.pi * j / 20) * .13, y - .02, cz + math.sin(2 * math.pi * j / 20) * .13)
                          for j in range(20)], sq(.016), "EnvGold", None, (0, -1, 0), True)
        else:                       # ic ice daire: Dipsiz Kuyu
            for r in (.27, .17, .07):
                mb.sweep([(x + math.cos(2 * math.pi * j / 24) * r, y - .02, z + math.sin(2 * math.pi * j / 24) * r) for j in range(24)],
                         sq(.016), "EnvGold", None, (0, -1, 0), True)
        mb.m = old

    @module("Hub_SealStones", 215, ["station", "landmark"], "yay merkezinin onu, zemin")
    def _(mb):
        rg = mb.rng
        mb.lathe([(1.5, 0), (1.5, .12), (1.44, .16), (0, .16)], 40, "EnvStone", cap=False)
        mb.lathe([(1.22, .165), (1.22, .176), (1.12, .176), (1.12, .165)], 40, "EnvGold", cap=False)
        mb.star((0, 0, 0), .5, .9, .02, tf=T(0, 0, .17) @ RX(-90))
        R = 3.1
        for k, kind in enumerate(("saat", "ors", "koro", "kuyu")):
            ang = math.radians(-48 + 32 * k)
            x, y = math.sin(ang) * R, math.cos(ang) * R - R * .55
            lean = (rg.uniform(-3, 3), rg.uniform(-2, 4))
            M = T(x, y, 0) @ RZ(-math.degrees(ang)) @ RX(lean[1]) @ RY(lean[0])
            old = mb.m
            mb.m = M
            z = mb.stack([(1.25, .8, .2), (1.08, .66, .16, "cove"), (.88, .44, 2.55, "panel", .92), (1.0, .52, .14, "dentil"),
                          (.82, .44, .5, None, .25)], bevel=.03)
            mb.crystal((0, 0, z - .1), (0, 0, 1), .42, .08, 5, "EnvGlowViolet")
            mb.box((0, -.235, 1.3), (.62, .03, .9), .01, "EnvMetal")
            mb.m = old
            sigil(mb, kind, 0, -.235, 1.75, M)
