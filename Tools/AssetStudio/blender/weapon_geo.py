"""TempoBlade Asset Studio - Weapon Factory V2 geometri cekirdegi (Blender icinde calisir).

Iki temel ilke:
  relief()  Duzlemsel (x, z) bir cevreyi kisitli Delaunay (CDT) ile ucgenler ve yukseklik fonksiyonuyla iki yuze
            kabartir: pah halkasi, sirt, oluk, isik damari, pencere, kirik bandi ve yontma fasetleri gercek kenardir.
  sweep()   Bir kesiti egri boyunca supurur: pence, kanat, hale, filigran, sargi, zincir.

Her Part ag verisiyle birlikte metre cinsinden UV ve "harita koordinati" (bp: bicak duzlemi) tasir; doku pisirme
ve atlas paketleme bunlari kullanir. Cerceve: +X keskin kenar, +Y yuz normali, +Z bicak boyu.
"""
import math

import numpy as np
from mathutils import Matrix, Vector
from mathutils.geometry import delaunay_2d_cdt

OBS, MET, CORE, TRIM, WRAP, CRY = range(6)
MAT = {"obsidian": OBS, "shell": OBS, "metal": MET, "core": CORE, "trim": TRIM, "wrap": WRAP, "crystal": CRY}


# ----------------------------------------------------------------------------
# Egri ve anahtar yardimcilari
# ----------------------------------------------------------------------------
def interp(keys, t, default=0.0):
    """[[t, deger], ...] parcali dogrusal ara degerleme; tek sayi sabittir."""
    if keys is None or (isinstance(keys, (list, tuple)) and not len(keys)):
        return default
    if isinstance(keys, (int, float)):
        return float(keys)
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        if t <= t1:
            u = 0.0 if t1 == t0 else (t - t0) / (t1 - t0)
            return v0 + (v1 - v0) * u
    return keys[-1][1]


def interp_np(keys, t, default=0.0):
    if keys is None or (isinstance(keys, (list, tuple)) and not len(keys)):
        return np.full_like(t, default, dtype=float)
    if isinstance(keys, (int, float)):
        return np.full_like(t, float(keys), dtype=float)
    k = np.asarray(keys, dtype=float)
    return np.interp(t, k[:, 0], k[:, 1])


def smooth_keys(keys, n=24):
    """Anahtarlari Catmull-Rom (monoton zaman) ile yumusatir."""
    if not isinstance(keys, (list, tuple)) or len(keys) < 3:
        return keys
    k = [list(p) for p in keys]
    out = []
    for i in range(len(k) - 1):
        p0, p1, p2, p3 = k[max(0, i - 1)], k[i], k[i + 1], k[min(len(k) - 1, i + 2)]
        steps = max(1, int(round(n * (p2[0] - p1[0]) / max(1e-9, k[-1][0] - k[0][0]))))
        m1 = (p2[1] - p0[1]) / max(1e-9, p2[0] - p0[0]) * (p2[0] - p1[0])
        m2 = (p3[1] - p1[1]) / max(1e-9, p3[0] - p1[0]) * (p2[0] - p1[0])
        for s in range(steps):
            u = s / steps
            h = (2 * u ** 3 - 3 * u ** 2 + 1) * p1[1] + (u ** 3 - 2 * u ** 2 + u) * m1 \
                + (-2 * u ** 3 + 3 * u ** 2) * p2[1] + (u ** 3 - u ** 2) * m2
            out.append([p1[0] + (p2[0] - p1[0]) * u, h])
    out.append(list(k[-1]))
    return out


def spline(points, n, curve=True):
    """Noktalardan gecen egri, yay boyuna esit n+1 ornek (Vector listesi)."""
    P = [Vector(p) for p in points]
    if len(P) < 2:
        return P
    dense = []
    if curve and len(P) > 2:
        for i in range(len(P) - 1):
            p0, p1, p2, p3 = P[max(0, i - 1)], P[i], P[i + 1], P[min(len(P) - 1, i + 2)]
            for s in range(16):
                u = s / 16.0
                dense.append(0.5 * ((2 * p1) + (p2 - p0) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u
                                    + (3 * p1 - p0 - 3 * p2 + p3) * u ** 3))
        dense.append(P[-1])
    else:
        dense = P
        if not curve:
            return P
    cum = [0.0]
    for a, b in zip(dense, dense[1:]):
        cum.append(cum[-1] + (b - a).length)
    out, j = [], 0
    for k in range(n + 1):
        d = cum[-1] * k / n
        while j < len(cum) - 2 and cum[j + 1] < d:
            j += 1
        seg = cum[j + 1] - cum[j]
        u = 0.0 if seg < 1e-12 else (d - cum[j]) / seg
        out.append(dense[j].lerp(dense[j + 1], min(1.0, max(0.0, u))))
    return out


# ----------------------------------------------------------------------------
# Part: ag + kaplama + shader verisi
# ----------------------------------------------------------------------------
class Part:
    def __init__(self, name, smooth=None, texel=1.0):
        self.name = name
        self.smooth = smooth          # None = duz faset, sayi = bu aciya (derece) kadar yumusak
        self.texel = texel            # atlas yogunluk carpani
        self.v, self.edge, self.bp = [], [], []
        self.f, self.fm, self.fuv, self.fch, self.fmir = [], [], [], [], []
        self.charts = 0
        self.mir_levels = 1
        self.drift = Vector((0, 0, 0))
        self.phase = 0.0
        self.shard = 0.0
        self.surf = {}                # malzeme yuvasi -> yuzey adi (verilmezse yuvanin kendi yuzeyi)
        self.blade_map = 0.0          # 1: bicak haritasi (islik, kazima, isik tasmasi) bu parcaya uygulanir

    def vert(self, p, edge=0.0, bp=None):
        self.v.append(Vector(p))
        self.edge.append(edge)
        self.bp.append(bp)
        return len(self.v) - 1

    def face(self, idx, mat, uv=None, chart=-1, mir=0):
        self.f.append(tuple(idx))
        self.fm.append(mat)
        self.fuv.append(uv)
        self.fch.append(chart)
        self.fmir.append(mir)

    def new_chart(self):
        self.charts += 1
        return self.charts - 1

    def transform(self, m):
        self.v = [m @ p for p in self.v]
        if m.to_3x3().determinant() < 0:
            self.flip()
        return self

    def flip(self):
        self.f = [tuple(reversed(f)) for f in self.f]
        self.fuv = [list(reversed(u)) if u is not None else None for u in self.fuv]

    def join(self, other, share_charts=False):
        base, cbase = len(self.v), self.charts
        self.v += other.v
        self.edge += other.edge
        self.bp += other.bp
        mir_add = self.mir_levels if share_charts else 0
        for f, m, uv, c, mr in zip(other.f, other.fm, other.fuv, other.fch, other.fmir):
            self.f.append(tuple(base + i for i in f))
            self.fm.append(m)
            self.fuv.append(uv)
            self.fch.append(c if share_charts or c < 0 else c + cbase)
            self.fmir.append(mr + mir_add)
        if share_charts:
            self.mir_levels += other.mir_levels
        else:
            self.charts += other.charts
            self.mir_levels = max(self.mir_levels, other.mir_levels)
        return self

    def copy(self):
        p = Part(self.name, self.smooth, self.texel)
        p.v = [v.copy() for v in self.v]
        p.edge, p.bp = list(self.edge), list(self.bp)
        p.f, p.fm, p.fuv = list(self.f), list(self.fm), [list(u) if u is not None else None for u in self.fuv]
        p.fch, p.fmir = list(self.fch), list(self.fmir)
        p.charts, p.mir_levels = self.charts, self.mir_levels
        p.surf = dict(self.surf)
        p.drift, p.phase, p.shard, p.blade_map = self.drift.copy(), self.phase, self.shard, self.blade_map
        return p

    def with_mirror(self, axis):
        """Kendisi + aynasi tek Part olur; ayna ayni kaplama alanini paylasir (UV bir birim kaydirilir)."""
        self.auto_charts()
        s = {"x": (-1, 1, 1), "y": (1, -1, 1)}[axis]
        c = self.copy().transform(Matrix.Diagonal((*s, 1)))
        return self.join(c, share_charts=True)

    def center(self):
        return sum(self.v, Vector()) / max(1, len(self.v))

    def auto_charts(self, limit_deg=52.0):
        """UV'si olmayan yuzleri komsuluk ve normal yakinligina gore adalara ayirip duzleme izdusurur."""
        todo = [i for i, u in enumerate(self.fuv) if u is None]
        if not todo:
            return
        pos = {}
        key = []
        for p in self.v:
            k = (round(p.x, 6), round(p.y, 6), round(p.z, 6))
            key.append(pos.setdefault(k, len(pos)))
        edges = {}
        normals = {}
        for i in todo:
            f = self.f[i]
            n = Vector((0, 0, 0))
            p0 = self.v[f[0]]
            for a, b in zip(f[1:], f[2:]):
                n += (self.v[a] - p0).cross(self.v[b] - p0)
            normals[i] = n.normalized() if n.length > 1e-14 else Vector((0, 1, 0))
            for a, b in zip(f, f[1:] + f[:1]):
                edges.setdefault(frozenset((key[a], key[b])), []).append(i)
        nb = {i: set() for i in todo}
        for fs in edges.values():
            if len(fs) == 2 and self.fmir[fs[0]] == self.fmir[fs[1]]:
                nb[fs[0]].add(fs[1])
                nb[fs[1]].add(fs[0])
        cos_l = math.cos(math.radians(limit_deg))
        left = set(todo)
        for seed in todo:
            if seed not in left:
                continue
            n0 = normals[seed]
            comp, stack = [], [seed]
            left.discard(seed)
            while stack:
                i = stack.pop()
                comp.append(i)
                for j in sorted(nb[i]):
                    if j in left and normals[j].dot(n0) > cos_l:
                        left.discard(j)
                        stack.append(j)
            ref = Vector((0, 0, 1)) if abs(n0.z) < 0.9 else Vector((1, 0, 0))
            ax = ref.cross(n0).normalized()
            ay = n0.cross(ax)
            ch = self.new_chart()
            for i in comp:
                self.fuv[i] = [(self.v[k].dot(ax), self.v[k].dot(ay)) for k in self.f[i]]
                self.fch[i] = ch


# ----------------------------------------------------------------------------
# Supurme (sweep), torna (lathe), kristal, kat kat pahli tas (stack)
# ----------------------------------------------------------------------------
def _ngon(n, phase=0.0):
    return [(math.cos(phase + 2 * math.pi * k / n), math.sin(phase + 2 * math.pi * k / n)) for k in range(n)]


SECTIONS = {
    # (a, b): a = genislik ekseni, b = kalinlik ekseni; saat yonunun tersine, disbukey
    "diamond": [(1, 0), (0, 1), (-1, 0), (0, -1)],
    "hex": [(1, 0), (0.45, 1), (-0.45, 1), (-1, 0), (-0.45, -1), (0.45, -1)],
    "bevelbox": [(1, -0.55), (1, 0.55), (0.62, 1), (-0.62, 1), (-1, 0.55), (-1, -0.55), (-0.62, -1), (0.62, -1)],
    "box": [(1, -1), (1, 1), (-1, 1), (-1, -1)],
    "edge": [(1, 0), (-0.25, 1), (-0.85, 0.62), (-1, 0.0), (-0.85, -0.62), (-0.25, -1)],
    "talon": [(1, 0), (0.1, 0.9), (-0.7, 1), (-1, 0.35), (-1, -0.35), (-0.7, -1), (0.1, -0.9)],
    "half": [(1, -0.15), (0.6, 0.75), (0, 1), (-0.6, 0.75), (-1, -0.15)],
    "tri": [(1, -0.5), (0, 1), (-1, -0.5)],
    "round5": _ngon(5), "round6": _ngon(6), "round8": _ngon(8), "round12": _ngon(12),
}
SHARP = {"diamond": (0, 2), "hex": (0, 3), "edge": (0,), "talon": (0,)}


def sweep(name, path, section, sx, sy, mat, closed=False, up=(0, 1, 0), ups=None, twist=0.0, caps=True,
          smooth=None, texel=1.0):
    """Kesiti yol boyunca supurur. sx/sy: nokta basina yari genislik / yari kalinlik (ya da tek sayi)."""
    sec = SECTIONS[section] if isinstance(section, str) else section
    sharp = SHARP.get(section, ()) if isinstance(section, str) else ()
    n = len(path)
    sx = [sx] * n if isinstance(sx, (int, float)) else list(sx)
    sy = [sy] * n if isinstance(sy, (int, float)) else list(sy)
    p = Part(name, smooth, texel)
    m = len(sec)
    rings, arc, us = [], [0.0], []
    prev_b = None
    for i, c in enumerate(path):
        if closed:
            t = path[(i + 1) % n] - path[i - 1]
        elif i == 0:
            t = path[1] - path[0]
        elif i == n - 1:
            t = path[-1] - path[-2]
        else:
            t = (path[i + 1] - path[i]).normalized() + (path[i] - path[i - 1]).normalized()
        if t.length < 1e-9:
            t = Vector((0, 0, 1))
        t.normalize()
        u = Vector(ups[i]) if ups else Vector(up)
        b = u - t * u.dot(t)
        if b.length < 1e-4:
            b = prev_b - t * prev_b.dot(t) if prev_b is not None else Vector((1, 0, 0)) - t * t.x
        b.normalize()
        prev_b = b
        a = b.cross(t)
        if twist:
            ang = twist * i / max(1, n - 1)
            a, b = a * math.cos(ang) + b * math.sin(ang), b * math.cos(ang) - a * math.sin(ang)
        if i:
            arc.append(arc[-1] + (c - path[i - 1]).length)
        if max(abs(sx[i]), abs(sy[i])) < 1e-5 and not closed:
            rings.append([p.vert(c, 1.0)] * m)
            us.append([0.0] * (m + 1))
            continue
        pts = [c + a * (q[0] * sx[i]) + b * (q[1] * sy[i]) for q in sec]
        rings.append([p.vert(q, 1.0 if k in sharp else 0.0) for k, q in enumerate(pts)])
        cum = [0.0]
        for k in range(m):
            cum.append(cum[-1] + (pts[(k + 1) % m] - pts[k]).length)
        us.append([x - cum[-1] * 0.5 for x in cum])
    ch = p.new_chart()
    count = n if closed else n - 1
    total = arc[-1] + ((path[0] - path[-1]).length if closed else 0.0)
    for i in range(count):
        j = (i + 1) % n
        r0, r1 = rings[i], rings[j]
        v0, v1 = arc[i], (arc[j] if j else total)
        for k in range(m):
            k2 = (k + 1) % m
            idx = [r0[k], r0[k2], r1[k2], r1[k]]
            uv = [(us[i][k], v0), (us[i][k + 1], v0), (us[j][k + 1], v1), (us[j][k], v1)]
            fi, fu = [], []
            for a_, b_ in zip(idx, uv):
                if a_ not in fi:
                    fi.append(a_)
                    fu.append(b_)
            if len(fi) >= 3:
                p.face(fi, mat, fu, ch)
    if caps and not closed:
        if len(set(rings[0])) >= 3:
            p.face(list(reversed(rings[0])), mat)
        if len(set(rings[-1])) >= 3:
            p.face(rings[-1], mat)
    return p


def lathe(name, profile, sides, mat, squash=1.0, phase=0.0, smooth=40.0, texel=1.0, center=(0, 0, 0), lobes=0, lobe=0.0):
    """(r, z) profilini Z ekseni cevresinde dondurur. Profil yukaridan asagi ya da asagidan yukari olabilir."""
    prof = [(float(a), float(b)) for a, b in profile]
    if prof[0][1] > prof[-1][1]:
        prof = prof[::-1]
    p = Part(name, smooth, texel)
    c = Vector(center)
    rings, cum = [], [0.0]
    for i, (rad, z) in enumerate(prof):
        if i:
            cum.append(cum[-1] + math.hypot(rad - prof[i - 1][0], z - prof[i - 1][1]))
        if rad < 1e-5:
            rings.append([p.vert(c + Vector((0, 0, z)), 0.0)] * sides)
            continue
        ring = []
        for k in range(sides):
            a = phase + 2 * math.pi * k / sides
            rr = rad * (1.0 + (lobe * math.cos(lobes * a) if lobes else 0.0))
            ring.append(p.vert(c + Vector((rr * math.cos(a), rr * squash * math.sin(a), z)), 0.0))
        rings.append(ring)
    ch = p.new_chart()
    for i in range(len(prof) - 1):
        per0, per1 = 2 * math.pi * prof[i][0], 2 * math.pi * prof[i + 1][0]
        for k in range(sides):
            k2 = (k + 1) % sides
            idx = [rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]]
            f0, f1 = k / sides - 0.5, (k + 1) / sides - 0.5
            uv = [(per0 * f0, cum[i]), (per0 * f1, cum[i]), (per1 * f1, cum[i + 1]), (per1 * f0, cum[i + 1])]
            fi, fu = [], []
            for a_, b_ in zip(idx, uv):
                if a_ not in fi:
                    fi.append(a_)
                    fu.append(b_)
            if len(fi) >= 3:
                p.face(fi, mat, fu, ch)
    if prof[0][0] >= 1e-5:
        p.face(list(reversed(rings[0])), mat)
    if prof[-1][0] >= 1e-5:
        p.face(rings[-1], mat)
    return p


def crystal(name, base, tip, radius, rng, sides=6, mat=CRY, jitter=0.12, waist=(0.16, 0.62), tail=0.0, squash=1.0):
    """Dogal kristal: alti kenarli govde, egik uc fasetleri, iki ucu sivri."""
    base, tip = Vector(base), Vector(tip)
    axis = tip - base
    L = axis.length
    axis.normalize()
    ref = Vector((0, 1, 0)) if abs(axis.y) < 0.9 else Vector((1, 0, 0))
    b = (ref - axis * ref.dot(axis)).normalized()
    a = b.cross(axis)
    p = Part(name, None, 0.8)
    rings = []
    ph = rng.random() * math.pi
    for lev, (t, rs) in enumerate(((waist[0], 0.86 if tail <= 0 else 1.0), (waist[1], 1.0))):
        ring = []
        for k in range(sides):
            ang = ph + 2 * math.pi * k / sides
            rr = radius * rs * (1 + rng.uniform(-jitter, jitter))
            dz = rng.uniform(-jitter, jitter) * 0.8 * (L * 0.18)
            ring.append(p.vert(base + axis * (L * t + dz) + (a * math.cos(ang) + b * math.sin(ang) * squash) * rr, 1.0))
        rings.append(ring)
    v_tip = p.vert(tip + (a * rng.uniform(-1, 1)) * radius * jitter, 1.0)
    v_base = p.vert(base, 1.0)
    for k in range(sides):
        k2 = (k + 1) % sides
        p.face((rings[0][k], rings[0][k2], rings[1][k2]), mat)
        p.face((rings[0][k], rings[1][k2], rings[1][k]), mat)
        p.face((rings[1][k], rings[1][k2], v_tip), mat)
        p.face((rings[0][k2], rings[0][k], v_base), mat)
    return p


def named_outline(kind, rx, rz, rz_down=None, waist=0.2, n=4):
    """Hazir cevreler: rhombus, hexagon, oval, star4, kite, shield, gothic."""
    rd = rz if rz_down is None else rz_down
    if kind == "rhombus" or kind == "kite":
        return [(rx, 0), (0, rz), (-rx, 0), (0, -rd)]
    if kind == "hexagon":
        return [(rx, rz * 0.45), (0, rz), (-rx, rz * 0.45), (-rx, -rd * 0.45), (0, -rd), (rx, -rd * 0.45)]
    if kind == "octagon":
        k = 0.42
        return [(rx, rz * k), (rx * k, rz), (-rx * k, rz), (-rx, rz * k), (-rx, -rd * k), (-rx * k, -rd), (rx * k, -rd), (rx, -rd * k)]
    if kind == "oval":
        return [(rx * math.cos(a), (rz if math.sin(a) > 0 else rd) * math.sin(a)) for a in (2 * math.pi * k / 12 for k in range(12))]
    if kind == "star4":
        wx, wz = rx * waist, (rz + rd) * 0.5 * waist
        return [(rx, 0), (wx, wz), (0, rz), (-wx, wz), (-rx, 0), (-wx, -wz), (0, -rd), (wx, -wz)]
    if kind == "shield":
        return [(rx, rz * 0.8), (0, rz), (-rx, rz * 0.8), (-rx * 0.92, 0), (0, -rd), (rx * 0.92, 0)]
    if kind == "gothic":
        return [(rx, -rd), (rx, rz * 0.2), (rx * 0.72, rz * 0.62), (0, rz), (-rx * 0.72, rz * 0.62), (-rx, rz * 0.2), (-rx, -rd)]
    raise ValueError("bilinmeyen cevre: %s" % kind)


def ccw(pts):
    a = sum(x0 * z1 - x1 * z0 for (x0, z0), (x1, z1) in zip(pts, pts[1:] + pts[:1]))
    return list(pts) if a > 0 else list(pts)[::-1]


def stack(name, outline, levels, mat, y=0.0, both=True, center=(0.0, 0.0), edge_level=-1, smooth=None):
    """Cevrenin kuculen kopyalarindan pahli kabartma. levels: [(olcek, yari kalinlik), ...]; son olcek 0 = tepe noktasi.
    both=True: iki yuze aynali kapali govde (y duzleminde bitisik). both=False: yalniz -Y yuzunde, arkasi kapali."""
    o = ccw([(float(a), float(b)) for a, b in outline])
    m = len(o)
    cx, cz = center
    p = Part(name, smooth)

    def ring(s, h, sign, lev):
        if s < 1e-5:
            return [p.vert((cx, y + sign * h, cz), 1.0)] * m
        return [p.vert((cx + x * s, y + sign * h, cz + z * s), 1.0 if lev == edge_level else 0.0) for x, z in o]

    def side(sign):
        rings = []
        for lev, (s, h) in enumerate(levels):
            rings.append(ring(s, h, sign, lev))
        for r0, r1 in zip(rings, rings[1:]):
            for k in range(m):
                k2 = (k + 1) % m
                quad = [r0[k], r0[k2], r1[k2], r1[k]]
                fi = []
                for q in quad:
                    if q not in fi:
                        fi.append(q)
                if len(fi) >= 3:
                    p.face(fi if sign < 0 else fi[::-1], mat)
        if len(set(rings[-1])) >= 3:
            p.face(rings[-1] if sign < 0 else rings[-1][::-1], mat)
        return rings[0]

    front = side(-1)
    if both:
        back = side(1)
        for k in range(m):
            k2 = (k + 1) % m
            p.face((front[k2], front[k], back[k], back[k2]), mat)
    else:
        p.face(front[::-1], mat)
    return p


# ----------------------------------------------------------------------------
# 2B yardimcilar (numpy)
# ----------------------------------------------------------------------------
def dist_polylines(P, segs, chunk=20000):
    """P (N,2) noktalarinin (M,2,2) parcalara en kisa uzakligi; parca yoksa cok buyuk deger."""
    P = np.asarray(P, dtype=float)
    if segs is None or not len(segs):
        return np.full(len(P), 1e3)
    A, B = segs[:, 0], segs[:, 1]
    D = B - A
    L2 = np.maximum((D ** 2).sum(1), 1e-18)
    out = np.empty(len(P))
    for s in range(0, len(P), chunk):
        Q = P[s:s + chunk, None, :] - A[None]
        t = np.clip((Q * D[None]).sum(2) / L2[None], 0, 1)
        R = Q - t[..., None] * D[None]
        out[s:s + chunk] = np.sqrt((R ** 2).sum(2).min(1))
    return out


def dist_path(P, path, widths, chunk=20000):
    """Bir yola uzaklik ve en yakin noktadaki yari genislik."""
    P = np.asarray(P, dtype=float)
    A, B = np.asarray(path[:-1], float), np.asarray(path[1:], float)
    W0, W1 = np.asarray(widths[:-1], float), np.asarray(widths[1:], float)
    D = B - A
    L2 = np.maximum((D ** 2).sum(1), 1e-18)
    dist, wid = np.empty(len(P)), np.empty(len(P))
    for s in range(0, len(P), chunk):
        Q = P[s:s + chunk, None, :] - A[None]
        t = np.clip((Q * D[None]).sum(2) / L2[None], 0, 1)
        d = np.sqrt(((Q - t[..., None] * D[None]) ** 2).sum(2))
        k = d.argmin(1)
        r = np.arange(len(k))
        dist[s:s + chunk] = d[r, k]
        wid[s:s + chunk] = W0[k] + (W1[k] - W0[k]) * t[r, k]
    return dist, wid


def ring_segs(poly):
    a = np.asarray(poly, dtype=float)
    return np.stack([a, np.roll(a, -1, axis=0)], axis=1)


def point_in_poly(P, poly):
    P = np.asarray(P, dtype=float)
    inside = np.zeros(len(P), dtype=bool)
    q = np.asarray(poly, dtype=float)
    for (x0, y0), (x1, y1) in zip(q, np.roll(q, -1, axis=0)):
        cond = (y0 > P[:, 1]) != (y1 > P[:, 1])
        if cond.any():
            xi = (x1 - x0) * (P[:, 1] - y0) / ((y1 - y0) if abs(y1 - y0) > 1e-15 else 1e-15) + x0
            inside ^= cond & (P[:, 0] < xi)
    return inside


def densify(poly, max_seg, closed=True):
    out = []
    n = len(poly)
    for i in range(n if closed else n - 1):
        a, b = poly[i], poly[(i + 1) % n]
        L = math.hypot(b[0] - a[0], b[1] - a[1])
        k = max(1, int(math.ceil(L / max_seg)))
        for s in range(k):
            out.append((a[0] + (b[0] - a[0]) * s / k, a[1] + (b[1] - a[1]) * s / k))
    if not closed:
        out.append(tuple(poly[-1]))
    return out


def path_band(path, half):
    """Acik yolun iki yanina half (tek sayi ya da liste) kadar acilan kapali bant."""
    P = [Vector((p[0], p[1])) for p in path]
    n = len(P)
    H = [half] * n if isinstance(half, (int, float)) else list(half)
    left, right = [], []
    for i in range(n):
        d0 = (P[i] - P[i - 1]).normalized() if i else (P[1] - P[0]).normalized()
        d1 = (P[i + 1] - P[i]).normalized() if i < n - 1 else d0
        n0, n1 = Vector((-d0.y, d0.x)), Vector((-d1.y, d1.x))
        nn = n0 + n1
        nn = nn.normalized() if nn.length > 1e-6 else n0
        k = min(2.2, 1.0 / max(0.3, nn.dot(n0)))
        left.append(tuple(P[i] + nn * H[i] * k))
        right.append(tuple(P[i] - nn * H[i] * k))
    poly = []
    for q in left + right[::-1]:
        if not poly or math.hypot(q[0] - poly[-1][0], q[1] - poly[-1][1]) > 1e-6:
            poly.append(q)
    return poly


def inset_ring(poly, dist, segs, inward=True, jitter=None):
    """Cevrenin icindeki pah halkasi. Dar yerde orta eksene kadar iner (asla disari tasmaz). jitter: noktaya gore carpan."""
    P = ccw([tuple(q) for q in poly])
    n = len(P)
    out = []
    for i in range(n):
        a, b, c = Vector(P[i - 1]), Vector(P[i]), Vector(P[(i + 1) % n])
        d0, d1 = (b - a), (c - b)
        if d0.length < 1e-9 or d1.length < 1e-9:
            continue
        d0.normalize()
        d1.normalize()
        nn = Vector((-d0.y, d0.x)) + Vector((-d1.y, d1.x))
        if nn.length < 1e-5:
            nn = -d0 + d1
        nn.normalize()
        if not inward:
            nn = -nn
        target = dist * (jitter(i, n) if jitter else 1.0)
        steps = np.linspace(0, 1, 33)[1:] * target * 3.0
        Q = np.array([[b.x + nn.x * s, b.y + nn.y * s] for s in steps])
        D = dist_polylines(Q, segs)
        best, prev = 0.0, 0.0
        for s, dd in zip(steps, D):
            if dd >= target:
                u = (target - prev) / max(1e-12, dd - prev)
                best = best + (s - best) * u
                break
            if dd < prev + 1e-9:
                break
            best, prev = s, dd
        out.append((b.x + nn.x * best, b.y + nn.y * best))
    return out


# ----------------------------------------------------------------------------
# relief(): CDT tabanli iki yuzlu kabartma
# ----------------------------------------------------------------------------
def relief(name, outline, height_fn, mat_fn, holes=(), bands=(), lines=(), points=(), wall_mat=None, cut_wall_mat=CORE,
           max_seg=0.12, eps_h=4e-4, smooth=None, merge=6e-4, edge_fn=None):
    """Cevre - delikler - kirik bantlari bolgesini ucgenler ve parca basina bir Part dondurur.

    height_fn(P) -> yari kalinlik; mat_fn(C) -> yuz malzemesi; lines: kisit cizgileri; points: serbest ic noktalar.
    Yukseklik eps_h altinda olan sinir koseleri iki yuzde ortaktir (keskin agiz); digerlerinde duvar orulur.
    """
    V, E, index = [], [], {}

    def add(q):
        k = (round(q[0] / merge), round(q[1] / merge))
        for dx in (0, -1, 1):
            for dy in (0, -1, 1):
                j = index.get((k[0] + dx, k[1] + dy))
                if j is not None and (V[j][0] - q[0]) ** 2 + (V[j][1] - q[1]) ** 2 < merge * merge:
                    return j
        V.append((float(q[0]), float(q[1])))
        index[k] = len(V) - 1
        return len(V) - 1

    def add_line(pl, closed):
        ids = [add(q) for q in pl]
        n = len(ids)
        for i in range(n if closed else n - 1):
            a, b = ids[i], ids[(i + 1) % n]
            if a != b:
                E.append((a, b))

    outline = densify(ccw(outline), max_seg)
    add_line(outline, True)
    holes = [densify(ccw(h), max_seg) for h in holes]
    for h in holes:
        add_line(h, True)
    bands = [densify(b, max_seg) for b in bands]
    for b in bands:
        add_line(b, True)
    for ln, closed in lines:
        add_line(ln, closed)
    for q in points:
        add(q)
    res = delaunay_2d_cdt([Vector(q) for q in V], E, [], 0, 1e-7)
    P = np.array([[v.x, v.y] for v in res[0]])
    T = np.array([f for f in res[2] if len(f) == 3], dtype=int)
    tri = P[T]
    area = 0.5 * ((tri[:, 1, 0] - tri[:, 0, 0]) * (tri[:, 2, 1] - tri[:, 0, 1])
                  - (tri[:, 2, 0] - tri[:, 0, 0]) * (tri[:, 1, 1] - tri[:, 0, 1]))
    T[area < 0] = T[area < 0][:, ::-1]
    C = tri.mean(axis=1)
    keep = point_in_poly(C, outline) & (np.abs(area) > 2e-9)
    for h in holes:
        keep &= ~point_in_poly(C, h)
    for b in bands:
        keep &= ~point_in_poly(C, b)
    T, C = T[keep], C[keep]
    H = np.maximum(0.0, height_fn(P))
    mats = mat_fn(C)
    edge_v = edge_fn(P) if edge_fn else np.zeros(len(P))
    band_segs = np.concatenate([ring_segs(b) for b in bands]) if bands else None
    wall_mat = OBS if wall_mat is None else wall_mat

    # bilesenler
    e2t = {}
    for ti, t in enumerate(T):
        for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
            e2t.setdefault((min(a, b), max(a, b)), []).append(ti)
    comp = -np.ones(len(T), dtype=int)
    nc = 0
    for s in range(len(T)):
        if comp[s] >= 0:
            continue
        comp[s] = nc
        st = [s]
        while st:
            t = T[st.pop()]
            for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
                for o in e2t[(min(a, b), max(a, b))]:
                    if comp[o] < 0:
                        comp[o] = nc
                        st.append(o)
        nc += 1

    parts = []
    for ci in range(nc):
        tris = np.flatnonzero(comp == ci)
        if np.abs(0.5 * np.cross(np.c_[P[T[tris, 1]] - P[T[tris, 0]], np.zeros(len(tris))],
                                 np.c_[P[T[tris, 2]] - P[T[tris, 0]], np.zeros(len(tris))])[:, 2]).sum() < 4e-5:
            continue       # kirinti
        p = Part(name, smooth)
        bnd = {}
        for ti in tris:
            t = T[ti]
            for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
                a, b = int(a), int(b)
                if (b, a) in bnd:
                    del bnd[(b, a)]
                else:
                    bnd[(a, b)] = True
        on_bnd = {a for a, _ in bnd} | {b for _, b in bnd}
        fr, bk = {}, {}

        def front(i):
            if i not in fr:
                h = 0.0 if (H[i] < eps_h and i in on_bnd) else max(float(H[i]), eps_h)
                bp = (P[i, 0], P[i, 1])
                fr[i] = p.vert((P[i, 0], -h, P[i, 1]), float(edge_v[i]), bp)
                bk[i] = fr[i] if h == 0.0 else p.vert((P[i, 0], h, P[i, 1]), float(edge_v[i]), bp)
            return fr[i]

        ch = p.new_chart()
        p.mir_levels = 2
        for ti in tris:
            t = [int(x) for x in T[ti]]
            for i in t:
                front(i)
            uv = [(P[i, 0], P[i, 1]) for i in t]
            p.face([fr[i] for i in t], int(mats[ti]), uv, ch, 0)
            p.face([bk[i] for i in reversed(t)], int(mats[ti]), uv[::-1], ch, 1)
        # duvarlar: sinir kenarlarini zincirle, UV seridi ver
        nxt = {}
        for a, b in bnd:
            nxt.setdefault(a, []).append(b)
        used = set()
        for (a0, b0) in list(bnd):
            if (a0, b0) in used:
                continue
            a, b, s, wch = a0, b0, 0.0, None
            while (a, b) not in used:
                used.add((a, b))
                L = math.hypot(P[b, 0] - P[a, 0], P[b, 1] - P[a, 1])
                quad, quv = [], []
                ha, hb = p.v[bk[a]].y, p.v[bk[b]].y
                for vid, u, yy in ((fr[b], s + L, -hb), (fr[a], s, -ha), (bk[a], s, ha), (bk[b], s + L, hb)):
                    if vid not in quad:
                        quad.append(vid)
                        quv.append((u, yy))
                if len(quad) >= 3:
                    if wch is None or s > 0.28:
                        wch = p.new_chart()
                        shift = s
                        s = 0.0
                        quv = [(u - shift, yy) for u, yy in quv]
                    mid = np.array([[(P[a, 0] + P[b, 0]) / 2, (P[a, 1] + P[b, 1]) / 2]])
                    is_cut = band_segs is not None and dist_polylines(mid, band_segs)[0] < 3e-5
                    wm = wall_mat(*mid[0]) if callable(wall_mat) else wall_mat
                    p.face(quad, cut_wall_mat if is_cut else wm, quv, wch, 0)
                    s += L
                else:
                    wch = None
                    s = 0.0
                cand = [c for c in nxt.get(b, []) if (b, c) not in used]
                if not cand:
                    break
                a, b = b, cand[0]
        parts.append(p)
    return parts
