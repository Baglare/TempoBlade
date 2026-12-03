"""Zemin levhalari ve yassi zemin ayrintilari (saf Python). Ag (env_kit) ile makro harita (env_textures) ayni veriyi okur."""
import math
import random

import env_channels as ch

FLOOR_TOP = 0.004          # levha ustunun en yuksek noktasi (m); kakma cercevesi 0.005'te, altin serit 0.010+ 'da
DETAIL_TOP = 0.0222        # ayrintinin en yuksek noktasi (m). Dilimin GroundDrop payi 2,5 cm: uyari katmani ustte kalir.


def clip(poly, a, b):
    """Cokgeni a-b dogrusunun soluyla keser."""
    out = []
    nx, ny = -(b[1] - a[1]), b[0] - a[0]

    def side(p):
        return (p[0] - a[0]) * nx + (p[1] - a[1]) * ny
    for i in range(len(poly)):
        p, q = poly[i], poly[(i + 1) % len(poly)]
        sp, sq = side(p), side(q)
        if sp >= 0:
            out.append(p)
        if sp * sq < 0:
            t = sp / (sp - sq)
            out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return out


def area(p):
    return .5 * sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p)))


def wobble(x, y):
    """Konuma bagli yumusak sapma (-1..1, iki eksen). mathutils.noise her surecte baska tohumla baslar; bu her zaman ayni."""
    def lattice(i, j, k):
        h = (i * 374761393 + j * 668265263 + k * 2147483647) & 0xFFFFFFFF
        h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
        return ((h ^ (h >> 16)) & 0xFFFF) / 32767.5 - 1.0
    i, j = math.floor(x), math.floor(y)
    u, v = x - i, y - j
    u, v = u * u * (3 - 2 * u), v * v * (3 - 2 * v)
    out = []
    for k in (1, 2):
        a = lattice(i, j, k) * (1 - u) + lattice(i + 1, j, k) * u
        b = lattice(i, j + 1, k) * (1 - u) + lattice(i + 1, j + 1, k) * u
        out.append(a * (1 - v) + b * v)
    return out


def richness(layout, p):
    """0 = sakin dovus alani, 1 = zengin dis halka."""
    calm = layout["floor"].get("calm")
    if not calm:
        return 1.0
    d = math.dist(p, calm["pos"])
    t = max(0.0, min(1.0, (d - calm["radius"]) / calm.get("fade", 3.0)))
    return t * t * (3 - 2 * t)


def hole_at(layout, p, pad=0.0):
    """Zemindeki yarik (floor.holes): kenari tirtikli daire; pad > 0 kenardan o kadar disariyi da sayar."""
    for h in layout["floor"].get("holes", []):
        dx, dz = p[0] - h["pos"][0], p[1] - h["pos"][1]
        a = math.atan2(dz, dx)
        jag = h.get("jag", .18) * h["radius"]
        k = h.get("seed", 0)
        r = h["radius"] + jag * (math.sin(3 * a + k) * .55 + math.sin(7 * a + 2.3 * k) * .3 + math.sin(13 * a + k * 5.1) * .15)
        if math.hypot(dx, dz) < r + pad:
            return True
    return False


def cells(layout):
    """[{poly, drop, tone, piece}]: uzun derzler, T birlesimler. Dis halkada bazi levha koseleri kopar."""
    fl = layout["floor"]
    outline = [tuple(p) for p in fl["outline"]]
    if area(outline) < 0:
        outline.reverse()
    rg = random.Random(layout["seed"] * 31 + 5)
    sp = fl["slabSize"]
    axes = [math.radians(a) for a in fl["jointAxes"]]
    polys = []

    def cut(poly, depth):
        A = area(poly)
        cx, cy = sum(p[0] for p in poly) / len(poly), sum(p[1] for p in poly) / len(poly)
        calm = 1.0 + .35 * max(0.0, 1 - math.hypot(cx, cy) / 12)
        if A < sp * sp * calm * rg.choice((.35, .8, 1.0, 1.3, 1.7)) or depth > 14:
            polys.append(poly)
            return
        best, bl = 0.0, -1
        for k in range(12):
            a = math.pi * k / 12
            pr = [p[0] * math.cos(a) + p[1] * math.sin(a) for p in poly]
            if max(pr) - min(pr) > bl:
                bl, best = max(pr) - min(pr), a
        want = best + math.pi / 2
        ax = min(axes, key=lambda q: abs(math.sin(q - want)))
        a = (ax if abs(math.sin(ax - want)) < .62 else want) + rg.gauss(0, .13)
        t = rg.uniform(-.17, .17) * bl
        ox, oy = cx + math.cos(best) * t, cy + math.sin(best) * t
        b = (ox + math.cos(a), oy + math.sin(a))
        for c in (clip(poly, (ox, oy), b), clip(poly, b, (ox, oy))):
            if len(c) > 2 and area(c) > .12:
                cut(c, depth + 1)
    cut(outline, 0)
    # kopan koseler ayri tohumla: derz duzeni degismez
    rc = random.Random(layout["seed"] * 53 + 11)
    graph = ch.build(layout)
    out = []
    if fl.get("holes"):                 # yarik: merkezi delikteki levha yok; kenardaki levha ikiye bolunur
        sub = []
        for poly in polys:
            n = len(poly)
            ctr = (sum(p[0] for p in poly) / n, sum(p[1] for p in poly) / n)
            if area(poly) > 1.2 and hole_at(layout, ctr, 1.2):
                h = fl["holes"][0]
                d = (ctr[0] - h["pos"][0], ctr[1] - h["pos"][1])
                o = (ctr[0] + d[1], ctr[1] - d[0])
                for c in (clip(poly, ctr, o), clip(poly, o, ctr)):
                    if len(c) > 2 and area(c) > .12:
                        sub.append(c)
            else:
                sub.append(poly)
        polys = []
        for poly in sub:
            n = len(poly)
            ctr = (sum(p[0] for p in poly) / n, sum(p[1] for p in poly) / n)
            if not hole_at(layout, ctr):
                polys.append(poly)
    for poly in polys:
        n = len(poly)
        ctr = (sum(p[0] for p in poly) / n, sum(p[1] for p in poly) / n)
        rich = richness(layout, ctr)
        tone = rc.uniform(-1.0, .45) * (.25 + .75 * rich)         # acik ton yarida kalir: genis acik leke yok
        body, pieces = poly, []
        for _ in range(2):
            if rc.random() > fl.get("chips", 0) * rich or len(body) < 3:
                continue
            k = rc.randrange(len(body))
            a, p, b = body[k - 1], body[k], body[(k + 1) % len(body)]
            la, lb = math.dist(a, p), math.dist(b, p)
            if min(la, lb) < .9 or ch.distance_to_lines(p, graph) < .75:
                continue
            da, db = rc.uniform(.16, .42), rc.uniform(.16, .42)
            q = (p[0] + (a[0] - p[0]) * da / la, p[1] + (a[1] - p[1]) * da / la)
            r = (p[0] + (b[0] - p[0]) * db / lb, p[1] + (b[1] - p[1]) * db / lb)
            rest = body[:k] + [q, r] + body[k + 1:]
            if area(rest) < area(body) * .6:
                continue
            body = rest
            if rc.random() < .72:                                  # kalani bos: sig cukur
                pieces.append([q, p, r])
        out.append({"poly": body, "drop": 0.0, "tone": tone, "piece": False})
        for pc in pieces:
            out.append({"poly": pc, "drop": rc.uniform(.014, .034), "tone": tone - .25, "piece": True})
    return out


def in_convex(p, poly, pad=0.0):
    """Saat yonu tersi disbukey cokgenin icinde ve kenardan en az pad uzakta mi."""
    for a, b in zip(poly, poly[1:] + poly[:1]):
        L = math.dist(a, b)
        if ((b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0])) / L < pad:
            return False
    return True


def details(layout):
    """Yassi ayrinti listesi: arma, catlak, kiymik, yaprak. Hicbiri kakma cizgisini ortmez."""
    spec = layout["floor"].get("detailSpec")
    if not spec:
        return []
    rg = random.Random(layout["seed"] * 71 + 29)
    walk = [tuple(p) for p in layout["arena"]["walkable"]]
    graph = ch.build(layout)
    hard = [(b["pos"], b["radius"] + .5) for b in layout["arena"]["blockers"] if b["shape"] == "circle"]
    xs, ys = [p[0] for p in walk], [p[1] for p in walk]
    out, taken = [], []

    def free(p, pad, clear):
        return in_convex(p, walk, pad) and not hole_at(layout, p, pad + .4) and all(math.dist(p, q) > r + pad for q, r in hard) \
            and ch.distance_to_lines(p, graph) > clear

    def scatter(kind, count, size, clear, gap, calm_rate, pad):
        made, tries = 0, 0
        while made < count and tries < count * 400:
            tries += 1
            p = (rg.uniform(min(xs), max(xs)), rg.uniform(min(ys), max(ys)))
            s = rg.uniform(*size)
            if rg.random() > max(calm_rate, richness(layout, p)):
                continue
            if not free(p, pad, clear + s * .5) or any(math.dist(p, q) < (s + t) * .5 + gap for q, t in taken):
                continue
            if gap > 0:
                taken.append((p, s))
            out.append({"kind": kind, "pos": [round(p[0], 3), round(p[1], 3)], "rot": round(rg.uniform(0, 360), 1),
                        "size": round(s, 3), "var": rg.randrange(8)})
            made += 1
        return made
    scatter("crest", spec.get("crests", 0), (1.5, 2.1), .25, .8, 0.0, 1.4)
    scatter("crack", spec.get("cracks", 0), (.9, 1.7), .12, .2, .06, .9)
    # kiymik: levha kirigi gibi kucuk obekler
    seeds = len(out)
    scatter("shardSeed", spec.get("shardGroups", 0), (.3, .5), .2, .4, 0.0, .5)
    for s in [o for o in out[seeds:] if o["kind"] == "shardSeed"]:
        for _ in range(rg.randint(3, 6)):
            a, d = rg.uniform(0, 6.28), rg.uniform(.05, .5)
            p = (s["pos"][0] + math.cos(a) * d, s["pos"][1] + math.sin(a) * d)
            size = rg.uniform(.05, .17)
            if free(p, .3, .12 + size):
                out.append({"kind": "shard", "pos": [round(p[0], 3), round(p[1], 3)], "rot": round(rg.uniform(0, 360), 1),
                            "size": round(size, 3), "var": rg.randrange(8)})
    out = [o for o in out if o["kind"] != "shardSeed"]
    # yaprak: duvara dogru artan kumeler + merkezde tek tuk
    for _ in range(spec.get("leafDrifts", 0)):
        for _try in range(200):
            c = (rg.uniform(min(xs), max(xs)), rg.uniform(min(ys), max(ys)))
            if rg.random() < richness(layout, c) and free(c, .6, 0.0):
                break
        ang, n = rg.uniform(0, 6.28), rg.randint(10, 22)
        for _k in range(n):
            u, v = rg.gauss(0, .85), rg.gauss(0, .28)
            p = (c[0] + math.cos(ang) * u - math.sin(ang) * v, c[1] + math.sin(ang) * u + math.cos(ang) * v)
            size = rg.uniform(.20, .34)
            if free(p, .1, size * .45) and richness(layout, p) > .15:
                out.append({"kind": "leaf", "pos": [round(p[0], 3), round(p[1], 3)], "rot": round(rg.uniform(0, 360), 1),
                            "size": round(size, 3), "var": rg.randrange(4)})
    scatter("leaf", spec.get("looseLeaves", 0), (.18, .28), .10, 0, .10, .2)
    return out
