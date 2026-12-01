"""Environment Factory geometri yardimcilari (Blender icinde).

MB (mesh builder): parca parca ag kurar, UV'yi metre cinsinden yazar (sabit texel yogunlugu),
normalleri alan agirlikli hesaplar (pahli kenar yuvarlak okunur, duz yuzey duz kalir).
Yerel uzay Blender'dir: x sag, y kameradan uzaga (sahne z), z yukari. Modulun on yuzu -y'ye bakar.
"""
import math
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

import env_common as ec

TILE = {"EnvFloor": 4.0, "EnvMasonry": 4.0, "EnvStone": 2.0, "EnvRock": 4.0, "EnvTrim": 4.0, "EnvMetal": 2.0, "EnvGold": 2.0,
        "EnvInlay": 2.0, "EnvBark": 2.0}
I4 = Matrix.Identity(4)


def T(x, y, z):
    return Matrix.Translation((x, y, z))


def RZ(deg):
    return Matrix.Rotation(math.radians(deg), 4, 'Z')


def RX(deg):
    return Matrix.Rotation(math.radians(deg), 4, 'X')


def RY(deg):
    return Matrix.Rotation(math.radians(deg), 4, 'Y')


def row_v(name):
    a, b = ec.TRIM_ROWS[name]
    return (a + 0.004) / ec.TRIM_SIZE, (b - 0.004) / ec.TRIM_SIZE


def face_normal(pts):
    n = Vector((0, 0, 0))
    for i in range(len(pts)):
        a, b = pts[i], pts[(i + 1) % len(pts)]
        n.x += (a.y - b.y) * (a.z + b.z)
        n.y += (a.z - b.z) * (a.x + b.x)
        n.z += (a.x - b.x) * (a.y + b.y)
    return n          # uzunluk = 2 * alan


class MB:
    def __init__(self, seed=0):
        self.v, self.f, self.uv, self.mat, self.nrm = [], [], [], [], []
        self.chan = []           # kose basina (mesafe, kol kimligi, enine -1..1, gecerli 0/1): Tempo Kanallari
        self.mats = []
        self.rng = random.Random(seed)
        self.m = I4.copy()       # gecerli donusum
        self.uvscale = 1.0       # uzak siluetler icin dokuyu buyutur

    def mat_index(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def part(self, verts, faces, mat, uvs=None, smooth=58.0, offset=None, tf=None, normals=None, mats=None,
             chan=None):
        """verts yerel noktalar; uvs: yuz basina kose UV listesi ya da None (kutu izdusumu).
        smooth: derece esigi (0 = duz). normals: kose noktasi basina ozel normal."""
        verts = [Vector(p) for p in verts]
        M = self.m @ (tf or I4)
        base = len(self.v)
        if offset is None:
            offset = (self.rng.random(), self.rng.random())
        self.v += [M @ p for p in verts]
        raw = [face_normal([verts[i] for i in f]) for f in faces]
        unit = [n.normalized() if n.length > 1e-12 else Vector((0, 0, 1)) for n in raw]
        nm = M.to_3x3().inverted_safe().transposed()
        flip = M.determinant() < 0
        ring = {}
        for fi, f in enumerate(faces):
            for i in f:
                ring.setdefault(i, []).append(fi)
        cosang = math.cos(math.radians(smooth)) if smooth else 2
        for fi, f in enumerate(faces):
            mname = mats[fi] if mats else mat
            n = unit[fi]
            if uvs and uvs[fi] is not None:
                fuv = list(uvs[fi])
            else:
                t = TILE.get(mname, 1.0) * self.uvscale
                ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
                fuv = []
                for i in f:
                    p = verts[i]
                    if az >= ax and az >= ay:
                        q = (p.x, p.y)
                    elif ax >= ay:
                        q = (p.y * (1 if n.x > 0 else -1), p.z)
                    else:
                        q = (p.x * (-1 if n.y > 0 else 1), p.z)
                    fuv.append((q[0] / t + offset[0], q[1] / t + offset[1]))
            ns = []
            for i in f:
                if normals is not None:
                    vn = Vector(normals[i])
                elif not smooth:
                    vn = n
                else:
                    vn = Vector((0, 0, 0))
                    for gj in ring[i]:
                        if unit[gj].dot(n) >= cosang:
                            vn += raw[gj]
                    if vn.length < 1e-12:
                        vn = n
                ns.append((nm @ vn).normalized())
            idx = [base + i for i in f]
            cv = [chan[i] for i in f] if chan else [(0.0, 0.0, 0.0, 0.0)] * len(f)
            if flip:
                idx, fuv, ns, cv = idx[::-1], fuv[::-1], ns[::-1], cv[::-1]
            self.chan.append(cv)
            self.f.append(idx)
            self.uv.append(fuv)
            self.nrm.append(ns)
            self.mat.append(self.mat_index(mname))

    # ------------------------------------------------------------ kutular
    def box(self, c, s, bevel=0.03, mat="EnvStone", row=None, vertical=False, tf=None, taper=1.0, uoff=None,
            smooth=58.0, jitter=0.0):
        """Pahli kutu. c = taban ortasi (z tabandan), s = (x, y, z). row: yan yuzler trim satirini kullanir
        (vertical: satir dikey uzanir). taper: ust kesit orani."""
        hx, hy, hz = s[0] / 2, s[1] / 2, s[2] / 2
        b = min(bevel, hx * .45, hy * .45, hz * .45)
        verts, key = [], {}
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    for a in range(3):
                        e = [hx, hy, hz]
                        p = [sx * (e[0] - (0 if a == 0 else b)), sy * (e[1] - (0 if a == 1 else b)),
                             sz * (e[2] - (0 if a == 2 else b))]
                        k = taper if sz > 0 else 1.0
                        if jitter:
                            p = [q + self.rng.uniform(-jitter, jitter) for q in p]
                        key[(sx, sy, sz, a)] = len(verts)
                        verts.append((c[0] + p[0] * k, c[1] + p[1] * k, c[2] + hz + p[2]))
        faces = []

        def quad(ids):
            pts = [Vector(verts[i]) for i in ids]
            ctr = sum(pts, Vector()) / len(pts) - Vector((c[0], c[1], c[2] + hz))
            faces.append(ids if face_normal(pts).dot(ctr) > 0 else ids[::-1])
        for a in range(3):
            o = [i for i in range(3) if i != a]
            for s1 in (-1, 1):
                ids = []
                for p, q in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                    sg = [0, 0, 0]
                    sg[a], sg[o[0]], sg[o[1]] = s1, p, q
                    ids.append(key[(*sg, a)])
                quad(ids)
        for a in range(3):
            o = [i for i in range(3) if i != a]
            for p in (-1, 1):
                for q in (-1, 1):
                    ids = []
                    for t, fa in ((-1, o[0]), (1, o[0]), (1, o[1]), (-1, o[1])):
                        sg = [0, 0, 0]
                        sg[a], sg[o[0]], sg[o[1]] = t, p, q
                        ids.append(key[(*sg, fa)])
                    quad(ids)
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1):
                    quad([key[(sx, sy, sz, a)] for a in range(3)])
        uvs = mats = None
        if row:
            v0, v1 = row_v(row)
            ou = self.rng.randrange(4) * 0.25 if uoff is None else uoff
            uvs, mats = [], []
            for f in faces:
                n = face_normal([Vector(verts[i]) for i in f]).normalized()
                if abs(n.z) > 0.8:
                    uvs.append(None)
                    mats.append("EnvStone")
                    continue
                fu = []
                for i in f:
                    x, y, z = verts[i][0] - c[0], verts[i][1] - c[1], verts[i][2] - c[2]
                    if abs(n.x) >= abs(n.y):
                        w, half = y * (1 if n.x > 0 else -1), hy
                    else:
                        w, half = x * (-1 if n.y > 0 else 1), hx
                    if vertical:
                        fu.append((z / ec.TRIM_SIZE + ou, v0 + (v1 - v0) * (w + half) / (2 * half)))
                    else:
                        fu.append((w / ec.TRIM_SIZE + ou, v0 + (v1 - v0) * z / s[2]))
                uvs.append(fu)
                mats.append("EnvTrim")
        self.part(verts, faces, mat, uvs, smooth, tf=tf, mats=mats)

    def stack(self, levels, cx=0.0, cy=0.0, z=0.0, tf=None, bevel=0.03):
        """Ust uste kutular: (gx, gy, yukseklik, satir ya da None). Bitis yuksekligini dondurur."""
        for lv in levels:
            gx, gy, h = lv[:3]
            row = lv[3] if len(lv) > 3 else None
            taper = lv[4] if len(lv) > 4 else 1.0
            self.box((cx, cy, z), (gx, gy, h), bevel, row=row, tf=tf, taper=taper)
            z += h
        return z

    # ------------------------------------------------------------ donel ve supurme
    def lathe(self, prof, n=16, mat="EnvStone", c=(0, 0, 0), flutes=0, depth=0.0, fl=(0, 1e9), tf=None, rows=None,
              smooth=50.0, cap=True, phase=0.0, wob=None, arc=360.0):
        """prof: (yaricap, z) alttan uste. rows: segment -> trim satiri. flutes: yiv sayisi, depth oran."""
        verts, faces, uvs, mats = [], [], [], []
        full = arc >= 359.9
        cols = n + 1
        for k, (r, z) in enumerate(prof):
            for j in range(cols):
                a = math.radians(arc) * j / n + phase
                rr = r
                if flutes and fl[0] <= z <= fl[1]:
                    rr = r * (1 - depth * (0.5 + 0.5 * math.cos(a * flutes)) ** 0.7)
                if wob:
                    rr *= wob(a, z)
                verts.append((c[0] + rr * math.cos(a), c[1] + rr * math.sin(a), c[2] + z))
        acc = 0.0
        t = TILE.get(mat, 1.0) * self.uvscale
        rmax = max(p[0] for p in prof)
        reps = max(1, round(math.radians(arc) * rmax / t * 2)) / 2
        treps = max(1, round(math.radians(arc) * rmax / ec.TRIM_SIZE * 4)) / 4
        for k in range(len(prof) - 1):
            seg = math.hypot(prof[k + 1][0] - prof[k][0], prof[k + 1][1] - prof[k][1])
            row = rows.get(k) if rows else None
            for j in range(n):
                a = k * cols + j
                faces.append([a, a + 1, a + cols + 1, a + cols])
                if row:
                    v0, v1 = row_v(row)
                    u0, u1 = j / n * treps, (j + 1) / n * treps
                    mats.append("EnvTrim")
                else:
                    v0, v1 = acc / t, (acc + seg) / t
                    u0, u1 = j / n * reps, (j + 1) / n * reps
                    mats.append(mat)
                uvs.append([(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
            acc += seg
        if cap:
            for k, rev in ((0, True), (len(prof) - 1, False)):
                if prof[k][0] > 1e-3 and full:
                    ids = [k * cols + j for j in range(n)]
                    faces.append(ids[::-1] if rev else ids)
                    uvs.append(None)
                    mats.append(mat)
        # dikis: ilk ve son sutun ayni yerde; normal birlessin diye indeks sarilir
        if full:
            faces = [[(i if i % cols != n else i - n) for i in f] for f in faces]
        self.part(verts, faces, mat, uvs, smooth, tf=tf, mats=mats)

    def sweep(self, path, prof, mat="EnvTrim", rows=None, binormal=(0, -1, 0), closed=False, tf=None, smooth=40.0,
              caps=True):
        """Duzlemsel yol boyunca profil. prof: (a, b): a yolun sol normali, b binormal yonunde."""
        path = [Vector(p) for p in path]
        B = Vector(binormal).normalized()
        n, m = len(path), len(prof)
        verts, lens = [], [0.0]
        for i, p in enumerate(path):
            if closed:
                a, b = path[i - 1], path[(i + 1) % n]
            else:
                a, b = path[max(i - 1, 0)], path[min(i + 1, n - 1)]
            d1 = (p - a).normalized() if (p - a).length > 1e-9 else (b - p).normalized()
            d2 = (b - p).normalized() if (b - p).length > 1e-9 else d1
            tan = (d1 + d2).normalized()
            N = B.cross(tan).normalized()
            k = 1.0 / max(0.5, tan.dot(d2))
            for q in prof:
                verts.append(p + N * q[0] * k + B * q[1])
            if i:
                lens.append(lens[-1] + (p - path[i - 1]).length)
        if closed:
            lens.append(lens[-1] + (path[0] - path[-1]).length)
        t = TILE.get(mat, 1.0) * self.uvscale
        faces, uvs, mats = [], [], []
        acc = [0.0]
        for j in range(m - 1):
            acc.append(acc[-1] + math.dist(prof[j], prof[j + 1]))
        for i in range(n if closed else n - 1):
            i2 = (i + 1) % n
            for j in range(m - 1):
                faces.append([i * m + j, i * m + j + 1, i2 * m + j + 1, i2 * m + j])
                u0, u1 = lens[i] / t, lens[i + 1] / t
                row = rows[j] if rows else None
                if row:
                    if isinstance(row, tuple):       # (satir, oran0, oran1)
                        a0, a1 = row_v(row[0])
                        v0, v1 = a0 + (a1 - a0) * row[1], a0 + (a1 - a0) * row[2]
                    else:
                        v0, v1 = row_v(row)
                    u0, u1 = lens[i] / ec.TRIM_SIZE, lens[i + 1] / ec.TRIM_SIZE
                    mats.append("EnvTrim")
                else:
                    v0, v1 = acc[j] / t, acc[j + 1] / t
                    mats.append(mat)
                uvs.append([(u0, v0), (u0, v1), (u1, v1), (u1, v0)])
        if caps and not closed and m > 2:
            faces.append([j for j in range(m)][::-1])
            faces.append([(n - 1) * m + j for j in range(m)])
            uvs += [None, None]
            mats += ["EnvStone" if mat == "EnvTrim" else mat] * 2
        # yuz yonu: profil sirasina gore ters cikabilir; ilk yuzu profil merkezinden disa cevir
        ctr = Vector((0, 0, 0))
        for j in range(m):
            ctr += verts[j]
        ctr /= m
        s = 0.0
        for f in faces[:m - 1]:
            pts = [verts[k] for k in f]
            s += face_normal(pts).dot(sum(pts, Vector()) / 4 - (ctr + (path[1] - path[0]) * 0.5))
        if s < 0:
            faces = [f[::-1] for f in faces]
            uvs = [u[::-1] if u else None for u in uvs]
        self.part(verts, faces, mat, uvs, smooth, tf=tf, mats=mats)

    def tube(self, path, radii, n=8, mat="EnvBark", lump=0.0, smooth=70.0):
        path = [Vector(p) for p in path]
        verts, faces, uvs = [], [], []
        ref = Vector((0.31, 0.17, 0.93))
        L = 0.0
        t = TILE.get(mat, 1.0)
        reps = max(1, round(2 * math.pi * radii[0] / t * 2)) / 2
        ls = []
        for i, p in enumerate(path):
            tan = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            X = tan.cross(ref)
            X = X.normalized() if X.length > 1e-4 else tan.orthogonal().normalized()
            Y = tan.cross(X)
            if i:
                L += (p - path[i - 1]).length
            ls.append(L)
            for j in range(n + 1):
                a = 2 * math.pi * (j % n) / n
                r = radii[i] * (1 + lump * math.sin(3 * a + i * 1.1) + lump * .6 * math.sin(5 * a - i * .7))
                verts.append(p + X * math.cos(a) * r + Y * math.sin(a) * r)
        c = n + 1
        for i in range(len(path) - 1):
            for j in range(n):
                f = [i * c + j, i * c + j + 1, (i + 1) * c + j + 1, (i + 1) * c + j]
                faces.append([(k if k % c != n else k - n) for k in f])
                uvs.append([(j / n * reps, ls[i] / t), ((j + 1) / n * reps, ls[i] / t),
                            ((j + 1) / n * reps, ls[i + 1] / t), (j / n * reps, ls[i + 1] / t)])
        tip = (len(path) - 1) * c
        faces.append([tip + j for j in range(n)])
        uvs.append(None)
        self.part(verts, faces, mat, uvs, smooth)

    def prism(self, poly, y0, y1, bevel=0.02, mat="EnvStone", tf=None, plane="xz", smooth=40.0, uvs_top=None):
        """Disbukey/yildiz cokgeni kalinlastirir. plane 'xz': cokgen on yuzde (y0 on, y1 arka); 'xy': y0 alt z, y1 ust z.
        On/ust kenar pahlidir."""
        poly = [Vector((p[0], p[1], 0)) for p in poly]
        if face_normal(poly).z < 0:
            poly.reverse()
        n = len(poly)
        inner = inset(poly, bevel)
        front, back = (y0, y1) if plane == "xz" else (y1, y0)
        step = bevel if back > front else -bevel

        def P(p, d):
            return (p.x, d, p.y) if plane == "xz" else (p.x, p.y, d)
        verts = [P(p, front) for p in inner] + [P(p, front + step) for p in poly] + [P(p, back) for p in poly]
        faces = [list(range(n))]
        for i in range(n):
            j = (i + 1) % n
            faces.append([i, n + i, n + j, j])
            faces.append([n + i, 2 * n + i, 2 * n + j, n + j])
        faces.append([2 * n + i for i in range(n)][::-1])
        fn = face_normal([Vector(verts[i]) for i in faces[0]])
        want = Vector((0, -1, 0)) if plane == "xz" else Vector((0, 0, 1))
        if front > back and plane == "xz":
            want = -want
        if fn.dot(want) < 0:
            faces = [f[::-1] for f in faces]
        self.part(verts, faces, mat, None, smooth, tf=tf)

    def hull(self, pts, mat="EnvRock", bevel=0.0, tf=None, smooth=0.0, mats_fn=None):
        """Nokta bulutunun disbukey kabugu: keskin yontulmus tas."""
        bm = bmesh.new()
        for p in pts:
            bm.verts.new(p)
        r = bmesh.ops.convex_hull(bm, input=bm.verts)
        bmesh.ops.delete(bm, geom=list({g for g in r["geom_interior"] + r["geom_unused"]
                                        if isinstance(g, bmesh.types.BMVert)}), context='VERTS')
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(4), verts=bm.verts, edges=bm.edges)
        if bevel:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect='EDGES', profile=0.5,
                            clamp_overlap=True)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.verts.ensure_lookup_table()
        bm.verts.index_update()
        verts = [v.co.copy() for v in bm.verts]
        faces = [[v.index for v in f.verts] for f in bm.faces]
        bm.free()
        self.part(verts, faces, mat, None, 48.0 if bevel else smooth, tf=tf,
                  mats=[mats_fn(verts, f) for f in faces] if mats_fn else None)

    def rock(self, c, size, n=16, mat="EnvRock", bevel=0.02, rot=None, down=1.0):
        """Elipsoit yuzeyinden rastgele noktalarla sivri kaya. down > 1: alti uzar (havada asili parca)."""
        r = self.rng
        pts = []
        for _ in range(n):
            v = Vector((r.gauss(0, 1), r.gauss(0, 1), r.gauss(0, 1))).normalized()
            v *= r.uniform(.78, 1.0)
            p = Vector((v.x * size[0] / 2, v.y * size[1] / 2, v.z * size[2] / 2))
            if p.z < 0 and down != 1.0:
                k = -p.z / (size[2] / 2)
                p = Vector((p.x * (1 - .5 * k), p.y * (1 - .5 * k), p.z * down))
            pts.append(p)
        M = T(*c) @ (rot or RZ(r.uniform(0, 360)))
        self.hull(pts, mat, bevel, tf=M)

    def crystal(self, base, direction, h, r, sides=6, mat="EnvCrystal", squash=1.0, foot=0.75):
        """Sivri uclu kristal prizma; v = 0 dip, 1 uc; yuz basina duz normal."""
        rg = self.rng
        d = Vector(direction).normalized()
        X = d.orthogonal().normalized()
        X = Matrix.Rotation(rg.uniform(0, 6.28), 3, d) @ X
        Y = d.cross(X)
        base = Vector(base)
        ang = [2 * math.pi * (j + rg.uniform(-.22, .22)) / sides for j in range(sides)]
        rad = [r * rg.uniform(.8, 1.12) for _ in range(sides)]
        verts = []
        for lvl in range(3):
            for j in range(sides):
                k = (foot, 1.0, 0.86)[lvl]
                z = (0, .30, .70 + .0)[lvl] * h
                if lvl == 2:
                    z = h * (.66 + .13 * math.sin(j * 2.4 + rad[0] * 9))
                verts.append(base + X * math.cos(ang[j]) * rad[j] * k + Y * math.sin(ang[j]) * rad[j] * k * squash + d * z)
        verts.append(base + d * h + X * r * rg.uniform(-.3, .3) + Y * r * rg.uniform(-.3, .3) * squash)
        tip = len(verts) - 1
        faces, uvs = [], []
        u0 = rg.random()
        w = min(0.3, max(0.08, 0.35 * r))
        for j in range(sides):
            k = (j + 1) % sides
            ua, ub = u0 + j * w, u0 + (j + 1) * w
            for lv in range(2):
                f = [lv * sides + j, lv * sides + k, (lv + 1) * sides + k, (lv + 1) * sides + j]
                faces.append(f)
                uvs.append([(ua if q in (0, 3) else ub, max(0.01, min(.99, (verts[i] - base).dot(d) / h)))
                            for q, i in enumerate(f)])
            f = [2 * sides + j, 2 * sides + k, tip]
            faces.append(f)
            uvs.append([(ua, (verts[f[0]] - base).dot(d) / h), (ub, (verts[f[1]] - base).dot(d) / h),
                        ((ua + ub) / 2, .99)])
        if face_normal([verts[i] for i in faces[0]]).dot(
                sum((verts[i] for i in faces[0]), Vector()) / 4 - (base + d * h * .15)) < 0:
            faces = [f[::-1] for f in faces]
            uvs = [u[::-1] for u in uvs]
        self.part(verts, faces, mat, uvs, 0)

    def star(self, c, a, b, depth, mat="EnvGold", tf=None, waist=0.16):
        """Dort koseli, sirtli yildiz rolyefi (xz duzlemi, -y'ye bakar). c merkez."""
        pts = []
        for k in range(8):
            t = k * math.pi / 4
            if k % 2 == 0:
                r = a if k % 4 == 0 else b
            else:
                r = waist * min(a, b) * 1.5
            pts.append((math.cos(t) * r, math.sin(t) * r))
        verts = [(c[0] + p[0], c[1], c[2] + p[1]) for p in pts] + [(c[0], c[1] - depth, c[2])]
        faces = [[k, (k + 1) % 8, 8] for k in range(8)]
        if face_normal([Vector(verts[i]) for i in faces[0]]).y > 0:
            faces = [f[::-1] for f in faces]
        self.part(verts, faces, mat, None, 0, tf=tf)

    def card(self, c, ux, vy, cell=None, mat="EnvFoliage", normal=None, uv=None):
        """Dortgen kart. ux, vy yarim kenar vektorleri."""
        c, ux, vy = Vector(c), Vector(ux), Vector(vy)
        u0, v0, u1, v1 = ec.LEAF_CELLS[cell] if cell else (uv or (0, 0, 1, 1))
        verts = [c - ux - vy, c + ux - vy, c + ux + vy, c - ux + vy]
        ns = None if normal is None else [normal] * 4
        self.part(verts, [[0, 1, 2, 3]], mat, [[(u0, v0), (u1, v0), (u1, v1), (u0, v1)]], 0, normals=ns)

    # ------------------------------------------------------------ bitis
    def tris(self):
        return sum(len(f) - 2 for f in self.f)

    def finish(self, name, uv2=None, channels=False):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v) for v in self.v], [], self.f)
        lay = me.uv_layers.new(name="UVMap")
        k = 0
        for fuv in self.uv:
            for q in fuv:
                lay.data[k].uv = q
                k += 1
        if uv2:
            lay2 = me.uv_layers.new(name="UVArena")
            k = 0
            for f in self.f:
                for i in f:
                    lay2.data[k].uv = uv2(self.v[i])
                    k += 1
        if channels:                          # FBX'te ucuncu UV katmani = Unity TEXCOORD2
            lay3 = me.uv_layers.new(name="UVChannel")
            k = 0
            for cv in self.chan:
                for q in cv:
                    lay3.data[k].uv = q[:2]
                    k += 1
            lay4 = me.uv_layers.new(name="UVAcross")       # dorduncu katman = Unity TEXCOORD3
            k = 0
            for cv in self.chan:
                for q in cv:
                    lay4.data[k].uv = (q[2], q[3])
                    k += 1
        for m in self.mats:
            me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
        for p, mi in zip(me.polygons, self.mat):
            p.material_index = mi
            p.use_smooth = True
        flat = [tuple(n) for ns in self.nrm for n in ns]
        me.normals_split_custom_set(flat)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def inset(poly, d):
    """Cokgeni (saat yonu tersi, 2B) kenar normalleriyle iceri ceker."""
    n = len(poly)
    out = []
    for i in range(n):
        a, p, b = poly[i - 1], poly[i], poly[(i + 1) % n]
        e1, e2 = (p - a), (b - p)
        e1 = e1.normalized() if e1.length > 1e-9 else e2.normalized()
        e2 = e2.normalized() if e2.length > 1e-9 else e1
        n1, n2 = Vector((-e1.y, e1.x, 0)), Vector((-e2.y, e2.x, 0))
        m = n1 + n2
        if m.length < 1e-6:
            out.append(p + n1 * d)
            continue
        m.normalize()
        out.append(p + m * (d / max(0.35, m.dot(n1))))
    return out


def lancet_path(w, spring, n=10, z0=0.0, k=2.0):
    """Sivri kemer ic egrisi (xz), sol alttan sag alta. k: yaricap / yarim genislik."""
    r = k * w
    rise = math.sqrt(r * r - (r - w) ** 2)
    a1 = math.asin(rise / r)
    left = [(-(math.cos(a1 * i / n) * r - (r - w)), spring + math.sin(a1 * i / n) * r) for i in range(n + 1)]
    left[-1] = (0.0, spring + rise)
    pts = [(-w, z0)] + left + [(-x, z) for x, z in reversed(left[:-1])] + [(w, z0)]
    return pts, spring + rise
