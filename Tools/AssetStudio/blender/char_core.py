"""TempoBlade Character Factory - cekirdek: beden, yuzey haritalari (chart), kabuk, agirlik.

Blender icinde calisir. Ana fikir: MPFB bedeni tek dogruluk kaynagidir. Bedenin her
bolgesi bir eksen etrafinda (aci th, konum t) haritasina cevrilir; yaricap bedene atilan
isinlardan OLCULUR. Giysi, zirh, kayis ve kumas bu haritalar ustunde dusuk cozunurluklu,
temiz kenarli, gercek kalinlikli kabuklar olarak kurulur. Agirliklar bedenin en yakin
ucgeninden barisentrik okunur; hicbir agirlik elle boyanmaz.

Uzay: Blender, karakter -Y'ye bakar, sagi -X, yukari +Z. th=0 on, th=+90 karakterin solu (+X).
"""
import math

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

PREFIX = "mixamorig:"
MAX_BONES = 220          # 52 + ek kumas kemikleri icin sabit sutun sayisi
ARMS = ("Arm", "ForeArm", "Hand")


# ---------------------------------------------------------------- matematik

def unit(a, axis=-1):
    n = np.linalg.norm(a, axis=axis, keepdims=True)
    return a / np.maximum(n, 1e-9)


def smoothstep(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a if b != a else 1e-9), 0, 1)
    return t * t * (3 - 2 * t)


def interp_rows(rows, n=None, ts=None, smooth=False):
    """Satir listesini (K x C) n satira ornekler. smooth: Catmull-Rom."""
    rows = np.asarray(rows, float)
    k = len(rows)
    if ts is None:
        ts = np.linspace(0, 1, n)
    x = np.clip(np.asarray(ts) * (k - 1), 0, k - 1)
    i = np.minimum(x.astype(int), max(k - 2, 0))
    f = (x - i)[:, None]
    if k == 1:
        return np.repeat(rows, len(ts), 0)
    a, b = rows[i], rows[i + 1]
    if not smooth:
        return a + (b - a) * f
    p = rows[np.maximum(i - 1, 0)]
    q = rows[np.minimum(i + 2, k - 1)]
    return 0.5 * ((2 * a) + (-p + b) * f + (2 * p - 5 * a + 4 * b - q) * f * f + (-p + 3 * a - 3 * b + q) * f ** 3)


def gauss_smooth(a, sig, axis, periodic):
    if sig <= 0:
        return a
    r = int(math.ceil(sig * 3))
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sig) ** 2)
    k /= k.sum()
    a = np.moveaxis(a, axis, 0)
    p = np.concatenate([a[-r:], a, a[:r]]) if periodic else np.concatenate([np.repeat(a[:1], r, 0), a, np.repeat(a[-1:], r, 0)])
    out = sum(k[j] * p[j:j + len(a)] for j in range(2 * r + 1))
    return np.moveaxis(out, 0, axis)


# ---------------------------------------------------------------- beden

class Body:
    """MPFB bedeni: sekil anahtarlari uygulanmis, yardimci geometri atilmis, ucgenlenmis."""

    def __init__(self, obj, rig, spec):
        self.rig = rig
        self.bones = [b.name for b in rig.data.bones]
        self.bidx = {n: i for i, n in enumerate(self.bones)}
        self.head = {b.name[len(PREFIX):]: np.array(b.head_local) for b in rig.data.bones if b.name.startswith(PREFIX)}
        self.tail = {b.name[len(PREFIX):]: np.array(b.tail_local) for b in rig.data.bones if b.name.startswith(PREFIX)}
        rig.data.pose_position = 'REST'
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        me = obj.evaluated_get(dg).to_mesh()
        # degerlendirilmis ag MASK ile yardimcilarindan arinmis gelir (13380 kose)
        vg = {g.index: self.bidx[g.name] for g in obj.vertex_groups if g.name in self.bidx}
        n = len(me.vertices)
        self.V = np.array([v.co[:] for v in me.vertices])
        self.W = np.zeros((n, MAX_BONES))
        for v in me.vertices:
            for g in v.groups:
                if g.group in vg:
                    self.W[v.index, vg[g.group]] = g.weight
        s = self.W.sum(1)
        self.W /= np.maximum(s, 1e-9)[:, None]
        self.faces = [tuple(p.vertices) for p in me.polygons]
        uvl = me.uv_layers[0].data
        self.face_uv = [[tuple(uvl[li].uv) for li in p.loop_indices] for p in me.polygons]
        obj.evaluated_get(dg).to_mesh_clear()
        self.dom = np.argmax(self.W, 1)
        self.dom_name = [self.bones[i][len(PREFIX):] for i in self.dom]
        self.reshape(spec)
        self.next_bone = len(self.bones)
        self.cloth = []          # clothBones kayitlari
        self.helpers = []        # donen hale/yorunge gibi yardimci kemikler (kumas cozucusu surmez)

    def bw(self, name):
        """Kisa kemik adindan agirlik sutunu."""
        i = self.bidx.get(PREFIX + name, self.bidx.get(name))
        return i

    def wrow(self, weights):
        r = np.zeros(MAX_BONES)
        for k, v in weights.items():
            r[self.bw(k)] = v
        return r / r.sum()

    def reshape(self, spec):
        """Oranlar: kemik ekseninden yaricap olcegi + govde icin z'ye bagli en/derinlik tablosu."""
        V = self.V
        V0 = V.copy()
        rad = spec.get("radial", {})
        out = np.zeros_like(V)
        wsum = np.zeros(len(V))
        for name, s in rad.items():
            for side in (("Left", "Right") if not name.startswith("=") else ("",)):
                bn = side + name.lstrip("=")
                if bn not in self.head:
                    continue
                s0, s1 = (s, s) if not isinstance(s, (list, tuple)) else s
                a, b = self.head[bn], self.tail[bn]
                d = b - a
                L = np.linalg.norm(d)
                d = d / L
                t = np.clip((V - a) @ d / L, 0, 1)
                proj = a + ((V - a) @ d)[:, None] * d
                sc = (s0 + (s1 - s0) * t)[:, None]
                w = self.W[:, self.bw(bn)]
                out += w[:, None] * (proj + (V - proj) * sc)
                wsum += w
        V = out + (1 - wsum)[:, None] * V
        tab = spec.get("torso")          # [[z, sx, sy], ...] artan z
        if tab:
            tab = np.array(tab, float)
            arm = sum(self.W[:, self.bidx[b]] for b in self.bones if any(k in b for k in ("Arm", "Hand")))
            sx = np.interp(V[:, 2], tab[:, 0], tab[:, 1])
            sy = np.interp(V[:, 2], tab[:, 0], tab[:, 2])
            # bacaklar govde tablosundan etkilenmez: yoksa ag kemik ekseninden yana kayar
            leg = sum(self.W[:, self.bidx[b]] for b in self.bones if any(q in b for q in ("UpLeg", "Leg", "Foot", "Toe")))
            k = 1 - np.clip(arm + leg, 0, 1)
            cy = -0.03
            V[:, 0] *= 1 + (sx - 1) * k
            V[:, 1] = cy + (V[:, 1] - cy) * (1 + (sy - 1) * k)
        bumps = spec.get("bumps")        # [{x, z, r, rz, amt, side: front|back, lift}] iki yana aynalanan yumusak kabarti (gogus, kalca)
        if bumps:
            arm = sum(self.W[:, self.bidx[b]] for b in self.bones if any(q in b for q in ("Arm", "Hand", "UpLeg", "Leg", "Foot", "Toe")))
            k = 1 - np.clip(arm, 0, 1)
            cy = -0.03
            for bp in bumps:
                sgn = -1.0 if bp.get("side", "front") == "front" else 1.0
                face = np.clip((V[:, 1] - cy) * sgn / 0.06, 0, 1)
                for sxs in (-1, 1):
                    g = np.exp(-((V[:, 0] - sxs * bp["x"]) / bp["r"]) ** 2 - ((V[:, 2] - bp["z"]) / bp.get("rz", bp["r"])) ** 2) * face * k
                    V[:, 1] += sgn * bp["amt"] * g
                    V[:, 2] -= bp.get("lift", 0.0) * g
        self.V = V
        for S in ("Left", "Right"):                  # denetim: oran degisimi bacagi kemikten yana kaydirmasin
            for n in (S + "UpLeg", S + "Leg"):
                m = self.W[:, self.bw(n)] > 0.8
                if m.sum() < 20:
                    raise RuntimeError("bacak merkez denetimi olculemedi: " + n)
                shift = abs(float((V[m, 0] - V0[m, 0]).mean()))
                if not shift <= 0.008:
                    raise RuntimeError("%s agi kemik ekseninden %.1f mm kaydi" % (n, shift * 1000))

    def face_filter(self, include=None, exclude=None):
        """Baskin kemik adina gore yuz secimi (kok adlari, orn. 'Arm')."""
        keep = []
        for fi, f in enumerate(self.faces):
            names = [self.dom_name[i] for i in f]
            ok = True
            if include is not None:
                ok = all(any(n == k or (k.startswith("*") and k[1:] in n) for k in include) for n in names)
            if ok and exclude is not None:
                ok = not any(any(n == k or (k.startswith("*") and k[1:] in n) for k in exclude) for n in names)
            if ok:
                keep.append(fi)
        return keep

    def bvh(self, face_ids):
        tris = []
        for fi in face_ids:
            f = self.faces[fi]
            for k in range(1, len(f) - 1):
                tris.append((f[0], f[k], f[k + 1]))
        tree = BVHTree.FromPolygons([tuple(v) for v in self.V], tris)
        return tree, np.array(tris)

    def skin_source(self, include=None, exclude=None):
        return SkinSource(self, *self.bvh(self.face_filter(include, exclude)))

    def add_cloth_chain(self, name, pts, parent="Hips", **meta):
        """Kumas zinciri: pts = eklem noktalari (n+1). Kemik indekslerini dondurur."""
        ids = []
        for k in range(len(pts) - 1):
            bn = "%s_%d" % (name, k + 1)
            par = (PREFIX + parent if PREFIX + parent in self.bidx else parent) if k == 0 else ids_name
            ids_name = bn
            self.bidx[bn] = self.next_bone
            self.bones.append(bn)
            self.cloth.append(dict(name=bn, parent=par, head=np.array(pts[k]), tail=np.array(pts[k + 1]),
                                   chain=name, index=k, **meta))
            ids.append(self.next_bone)
            self.next_bone += 1
            assert self.next_bone < MAX_BONES
        return ids


def add_helper_bone(body, name, head, tail, parent, **meta):
    """Kumas OLMAYAN ek kemik (hale, yorunge). Manifestte extraBones olarak yayimlanir."""
    par = PREFIX + parent if PREFIX + parent in body.bidx else parent
    body.bidx[name] = body.next_bone
    body.bones.append(name)
    body.next_bone += 1
    body.helpers.append(dict(name=name, parent=par, head=np.array(head, float), tail=np.array(tail, float), **meta))


class SkinSource:
    def __init__(self, body, tree, tris):
        self.body, self.tree, self.tris = body, tree, tris

    def sample(self, P):
        P = np.asarray(P, float).reshape(-1, 3)
        out = np.zeros((len(P), MAX_BONES))
        V, W = self.body.V, self.body.W
        for i, p in enumerate(P):
            loc, nrm, idx, dist = self.tree.find_nearest(Vector(p))
            a, b, c = self.tris[idx]
            pa, pb, pc = V[a], V[b], V[c]
            q = np.array(loc)
            v0, v1, v2 = pb - pa, pc - pa, q - pa
            d00, d01, d11 = v0 @ v0, v0 @ v1, v1 @ v1
            d20, d21 = v2 @ v0, v2 @ v1
            den = d00 * d11 - d01 * d01
            if abs(den) < 1e-14:
                out[i] = W[a]
                continue
            v = np.clip((d11 * d20 - d01 * d21) / den, 0, 1)
            w = np.clip((d00 * d21 - d01 * d20) / den, 0, 1)
            u = max(0.0, 1 - v - w)
            out[i] = (u * W[a] + v * W[b] + w * W[c]) / (u + v + w)
        return out


# ---------------------------------------------------------------- yuzey haritalari

class Chart:
    """Eksen etrafinda (th derece, t) -> yuzey. R[nt, nth] bedenden olculmus yaricap."""

    def __init__(self, ts, C, E0, E1, R):
        self.ts, self.C, self.E0, self.E1, self.R = map(np.asarray, (ts, C, E0, E1, R))
        self.nth = self.R.shape[1]

    @staticmethod
    def measure(ts, C, E0, E1, tree, nth=72, sm=(1.2, 1.2), hull=None, far=0.9, pad=None):
        nt = len(ts)
        th = np.arange(nth) * 2 * math.pi / nth
        R = np.full((nt, nth), np.nan)
        for i in range(nt):
            for j in range(nth):
                d = math.cos(th[j]) * E0[i] + math.sin(th[j]) * E1[i]
                o = C[i] + d * far
                hit = tree.ray_cast(Vector(o), Vector(-d), far)
                if hit[0] is not None:
                    R[i, j] = far - hit[3]
        # bosluklari komsudan doldur
        for _ in range(200):
            bad = np.isnan(R)
            if not bad.any():
                break
            st = np.stack([np.roll(R, 1, 1), np.roll(R, -1, 1),
                           np.vstack([R[:1], R[:-1]]), np.vstack([R[1:], R[-1:]])])
            cnt = (~np.isnan(st)).sum(0)
            m = np.where(cnt > 0, np.nansum(st, 0) / np.maximum(cnt, 1), np.nan)
            R = np.where(bad, m, R)
        if hull is not None:                      # dis bukey zarf (bacaklar arasi gibi)
            cs, sn = np.cos(th), np.sin(th)
            for i in range(nt):
                if not hull(ts[i]):
                    continue
                pts = np.stack([R[i] * cs, R[i] * sn], 1)
                # destek fonksiyonu -> kutupsal yaricap
                H = np.array([(pts @ np.array([cs[j], sn[j]])).max() for j in range(nth)])
                R2 = np.empty(nth)
                for j in range(nth):
                    dots = cs * cs[j] + sn * sn[j]
                    ok = dots > 0.05
                    R2[j] = (H[ok] / dots[ok]).min()
                R[i] = R2
        R = gauss_smooth(R, sm[0], 0, False)
        R = gauss_smooth(R, sm[1], 1, True)
        if pad:
            R = R + pad
        return Chart(ts, C, E0, E1, R)

    def _t(self, t):
        x = np.interp(t, self.ts, np.arange(len(self.ts)))
        i = np.clip(x.astype(int), 0, len(self.ts) - 2)
        return i, x - i

    def radius(self, th, t):
        th, t = np.broadcast_arrays(np.asarray(th, float), np.asarray(t, float))
        i, f = self._t(t)
        y = (th / 360.0 * self.nth) % self.nth
        j = y.astype(int) % self.nth
        g = y - np.floor(y)
        j2 = (j + 1) % self.nth
        R = self.R
        a = R[i, j] * (1 - g) + R[i, j2] * g
        b = R[i + 1, j] * (1 - g) + R[i + 1, j2] * g
        return a * (1 - f) + b * f

    def frame(self, t):
        i, f = self._t(np.asarray(t, float))
        f = f[..., None]
        mix = lambda A: A[i] * (1 - f) + A[i + 1] * f
        return mix(self.C), mix(self.E0), mix(self.E1)

    def dirs(self, th, t):
        th, t = np.broadcast_arrays(np.asarray(th, float), np.asarray(t, float))
        c, e0, e1 = self.frame(t)
        a = np.radians(th)[..., None]
        return c, np.cos(a) * e0 + np.sin(a) * e1

    def pos(self, th, t, off=0.0):
        th, t = np.broadcast_arrays(np.asarray(th, float), np.asarray(t, float))
        c, d = self.dirs(th, t)
        return c + d * (self.radius(th, t) + off)[..., None]

    def normal(self, th, t):
        h, k = 3.0, 0.01
        du = self.pos(th + h, t) - self.pos(th - h, t)
        dv = self.pos(th, t + k) - self.pos(th, t - k)
        n = unit(np.cross(du, dv))
        _, d = self.dirs(th, t)
        s = np.sign((n * d).sum(-1, keepdims=True))
        s[s == 0] = 1
        return n * s


def arm_chart(body, S, sx, x=""):
    """Bir kolun haritasi; x: kopya kolun sonek'i (char_exotic)."""
    H = body.head
    Z = np.array([0.0, 0.0, 1.0])
    # kol: s = -0.6..0 omuz ustu, 0..1 ust kol, 1..2 on kol
    key = [(-0.6, H[S + "Arm" + x] + (H[S + "Shoulder" + x] - H[S + "Arm" + x]) * 0.55 + Z * 0.0),
           (0.0, H[S + "Arm" + x]), (0.5, (H[S + "Arm" + x] + H[S + "ForeArm" + x]) / 2), (1.0, H[S + "ForeArm" + x]),
           (1.5, (H[S + "ForeArm" + x] + H[S + "Hand" + x]) / 2), (2.0, H[S + "Hand" + x])]
    ss = np.linspace(-0.6, 2.0, 66)
    kp = np.array([k[0] for k in key])
    C = np.stack([np.interp(ss, kp, [k[1][d] for k in key]) for d in range(3)], 1)
    C = np.vstack([C[:1], gauss_smooth(C, 2.5, 0, False)[1:-1], C[-1:]])
    T = unit(np.gradient(C, axis=0))
    T = unit(gauss_smooth(T, 2.0, 0, False))
    ref = np.array([0.75 * sx, 0.0, 0.66])
    E0 = []
    for k in range(len(ss)):                     # minimum donmeli cerceve
        ref = ref - T[k] * (ref @ T[k])
        ref = ref / np.linalg.norm(ref)
        E0.append(ref.copy())
    E0 = np.array(E0)
    E1 = np.cross(T, E0) * sx                   # iki kolda da th=+90 one bakar
    fr = np.sign(E1[10][1])
    if fr > 0:
        E1 = -E1
    tree, _ = body.bvh(body.face_filter(include=[S + "Arm" + x, S + "ForeArm" + x, S + "Shoulder" + x, S + "Hand" + x]))
    c = Chart.measure(ss, C, E0, E1, tree, nth=48, sm=(1.2, 1.2), far=0.35)
    return c


def make_charts(body):
    """Ortak 52 kemikli insansi beden icin harita seti."""
    H = body.head
    ch = {}
    X, Y, Z = np.eye(3)
    # robe: govde + etek zarfi, yatay dilimler, t = z
    ts = np.linspace(0.04, 1.64, 81)
    cy = np.interp(ts, [0.0, 0.5, 0.95, 1.2, 1.4, 1.55, 1.64], [-0.03, -0.03, -0.015, -0.045, -0.035, -0.015, -0.015])
    C = np.stack([np.zeros_like(ts), cy, ts], 1)
    E0 = np.repeat([-Y], len(ts), 0)
    E1 = np.repeat([X], len(ts), 0)
    tree, _ = body.bvh(body.face_filter(exclude=["LeftArm", "RightArm", "*ForeArm", "*Hand", "Head", "*Foot", "*Toe"]))
    ch["robe"] = Chart.measure(ts, C, E0, E1, tree, sm=(1.5, 1.6), hull=lambda z: z < 1.02)
    tb = np.linspace(0.92, 1.64, 49)
    sel = np.interp(tb, ts, np.arange(len(ts)))
    ch["torso"] = Chart.measure(tb, np.stack([np.zeros_like(tb), np.interp(tb, ts, cy), tb], 1),
                                np.repeat([-Y], len(tb), 0), np.repeat([X], len(tb), 0), tree, sm=(1.6, 1.4))
    # boyun
    tn = np.linspace(1.50, 1.70, 21)
    tree, _ = body.bvh(body.face_filter(include=["Neck", "Spine2", "LeftShoulder", "RightShoulder"]))   # cene haric
    cn = np.stack([np.zeros_like(tn), np.interp(tn, [1.5, 1.6, 1.7], [-0.012, -0.022, -0.028]), tn], 1)
    ch["neck"] = Chart.measure(tn, cn, np.repeat([-Y], len(tn), 0), np.repeat([X], len(tn), 0), tree, sm=(1, 1.2))
    ch["neck"].R = np.minimum(ch["neck"].R, 0.13)
    for side, sx in (("L", 1), ("R", -1)):
        S = "Left" if sx > 0 else "Right"
        for nm, x in getattr(body, "arm_sets", [("arm", "")]):
            ch[nm + side] = arm_chart(body, S, sx, x)
        # bacak: t = z
        tz = np.linspace(0.05, 1.0, 58)
        hip, knee, ank = H[S + "UpLeg"], H[S + "Leg"], H[S + "Foot"]
        zz = np.array([ank[2] - 0.05, ank[2], knee[2], hip[2]])
        P = np.array([ank + (ank - knee) * 0.1, ank, knee, hip])
        C = np.stack([np.interp(tz, zz, P[:, 0]), np.interp(tz, zz, P[:, 1]) + np.interp(tz, [0.05, 0.1, 0.3, 0.45, 0.8], [0.0, 0.0, 0.015, 0.012, 0.0]), tz], 1)
        C = np.vstack([C[:1], gauss_smooth(C, 1.5, 0, False)[1:-1], C[-1:]])
        tree, _ = body.bvh(body.face_filter(include=[S + "UpLeg", S + "Leg", "Hips"]))   # ayak sirti konci siskinlestirmesin
        c = Chart.measure(tz, C, np.repeat([-Y], len(tz), 0), np.repeat([X * sx], len(tz), 0), tree, nth=48, sm=(1.2, 1.0), far=0.16)
        ch["leg" + side] = c                         # th=+90 dis yan (iki bacakta da)
        # ayak: eksen topuktan (+y) buruna (-y); th=0 yukari, +90 dis yan
        ty = np.linspace(0.0, 1.0, 22)
        y0, y1 = 0.055, -0.245
        cx = np.interp(ty, [0, 1], [H[S + "Foot"][0], H[S + "ToeBase"][0] + 0.0])
        C = np.stack([cx, y0 + (y1 - y0) * ty, np.full_like(ty, 0.03)], 1)
        tree, _ = body.bvh(body.face_filter(include=[S + "Foot", S + "ToeBase", S + "Leg"]))
        c = Chart.measure(ty, C, np.repeat([Z], len(ty), 0), np.repeat([X * sx], len(ty), 0), tree, nth=32, sm=(1.3, 1.2), far=0.12)
        ch["foot" + side] = c
    return ch


# ---------------------------------------------------------------- modul (ag biriktirici)

class Module:
    """Bir FBX agi. Parcalar eklenir; her yuz bir 'gorunus' (look) ve uc UV katmani tasir."""

    def __init__(self, name, **meta):
        self.name, self.meta = name, meta
        self.V, self.W, self.F, self.look = [], [], [], []
        self.uv, self.nuv, self.dim, self.aux = [], [], [], []
        self.nv = 0
        self.smooth_angle = meta.get("smooth", 34.0)
        self.material = meta.get("material", "main")
        self.island = []          # yuz basina ada kimligi
        self._isl = 0

    def add(self, V, W, faces, look, uv, nuv=None, dim=None, aux=None, island=True):
        """faces: kose indeks listesi; uv/nuv/dim: yuz basina kose listesi."""
        V = np.asarray(V, float)
        base = self.nv
        self.V.append(V)
        self.W.append(np.asarray(W, float))
        self.aux.append(np.zeros(len(V)) if aux is None else np.asarray(aux, float))
        self.nv += len(V)
        if island:
            self._isl += 1
        for k, f in enumerate(faces):
            idx = []
            for c in range(len(f)):                  # cakisik koseleri at (sivri uclar)
                p, q = V[f[c]], V[f[(c + 1) % len(f)]]
                if np.abs(p - q).max() > 1e-6:
                    idx.append(c)
            if len(idx) < 3:
                continue
            self.F.append([base + f[c] for c in idx])
            self.look.append(look if isinstance(look, str) else look[k])
            self.island.append(self._isl)
            self.uv.append([tuple(uv[k][c]) for c in idx])
            self.nuv.append([tuple(nuv[k][c]) for c in idx] if nuv is not None else [(0.5, 0.5)] * len(idx))
            self.dim.append([tuple(dim[k][c]) for c in idx] if dim is not None else [(1.0, 1.0)] * len(idx))
        return base


def grid_metric(P):
    """Izgaranin metre cinsinden UV'si: satir basina yay uzunlugu (ortalanmis)."""
    du = np.linalg.norm(np.diff(P, axis=1), axis=2)
    U = np.concatenate([np.zeros((P.shape[0], 1)), np.cumsum(du, 1)], 1)
    W = U[:, -1:].copy()
    U = U - W / 2
    dv = np.linalg.norm(np.diff(P, axis=0), axis=2).mean(1)
    Vv = np.concatenate([[0], np.cumsum(dv)])
    L = Vv[-1]
    return U, np.repeat((L - Vv)[:, None], P.shape[1], 1), np.repeat(W, P.shape[1], 1), L


def grid_normals(P, hint=None):
    du = np.gradient(P, axis=1)
    dv = np.gradient(P, axis=0)
    n = np.cross(du, dv)
    ln = np.linalg.norm(n, axis=2)
    if hint is not None:
        s = np.sign((n * hint).sum(2))
        tot = np.sign((s * ln).sum())
        n = n * (tot if tot != 0 else 1)
    bad = ln < 1e-10
    n = unit(n)
    if bad.any():                                    # sivri uc: ustteki satirin normali
        for i, j in zip(*np.where(bad)):
            src = n[max(i - 1, 0), j] if not bad[max(i - 1, 0), j] else (hint[i, j] if hint is not None else np.array([0, 0, 1.0]))
            n[i, j] = src
    return n, (tot if hint is not None else 1)


def insert_border(arrs, d):
    """Pahli kenar icin sinirdan d metre iceriye ek satir/sutun koyar."""
    def ins(A_list, axis):
        P0 = A_list[0]
        for end in (0, -1):
            a = np.take(P0, 0 if end == 0 else -1, axis)
            b = np.take(P0, 1 if end == 0 else -2, axis)
            ln = np.linalg.norm(b - a, axis=-1, keepdims=True)
            f = np.clip(d / np.maximum(ln, 1e-6), 0, 0.45)
            out = []
            for A in A_list:
                x = np.take(A, 0 if end == 0 else -1, axis)
                y = np.take(A, 1 if end == 0 else -2, axis)
                m = x + (y - x) * f
                pos = 1 if end == 0 else A.shape[axis] - 1
                out.append(np.insert(A, pos, m, axis))
            A_list = out
            P0 = A_list[0]
        return A_list
    return ins(ins(list(arrs), 0), 1)


def shell(mod, P, W, look, look_in=None, look_rim=None, thick=0.005, hint=None, bevel=0.0,
          uvs=1.0, inner=True, inner_uvs=0.45, closed_u=False, aux=None):
    """P[nv,nu,3] dis yuzey izgarasi -> kapali, kalinlikli kabuk. W[nv,nu,B]."""
    P, W = np.asarray(P, float), np.asarray(W, float)
    if hint is None:
        hint = P - P.mean((0, 1))
    hint = np.array(np.broadcast_to(hint, P.shape))
    if bevel > 0 and not closed_u:
        P, W, hint = insert_border([P, W, hint], bevel)
    nv, nu = P.shape[:2]
    n, sgn = grid_normals(P, np.broadcast_to(hint, P.shape))
    if closed_u:                                     # ilk ve son sutun ayni nokta
        m = unit(n[:, 0] + n[:, -1])
        n[:, 0] = m
        n[:, -1] = m
    outer = P.copy()
    if bevel > 0 and not closed_u:
        drop = np.zeros((nv, nu))
        drop[0, :] = drop[-1, :] = 1
        drop[:, 0] = drop[:, -1] = 1
        outer = P - n * (drop * min(bevel, thick * 0.8))[..., None]
    innerP = P - n * thick
    U, Vv, Wd, L = grid_metric(P)
    idx = np.arange(nv * nu).reshape(nv, nu)
    nuvU = np.repeat(np.linspace(0, 1, nu)[None], nv, 0)
    wrow = np.maximum(Wd, 1e-6)
    nuvU = U / wrow + 0.5
    nuvV = np.where(L > 0, Vv / max(L, 1e-6), 0)
    faces, uv, nuv, dim, looks = [], [], [], [], []

    def quad(a, b, c, d, uvq, nq, dq, lk):
        q = [a, b, c, d]
        if sgn < 0:
            q, uvq, nq, dq = q[::-1], uvq[::-1], nq[::-1], dq[::-1]
        faces.append(q), uv.append(uvq), nuv.append(nq), dim.append(dq), looks.append(lk)

    for i in range(nv - 1):
        for j in range(nu - 1):
            ij = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]
            quad(*[idx[a] for a in ij], [(U[a] * uvs, Vv[a] * uvs) for a in ij],
                 [(nuvU[a], nuvV[a]) for a in ij], [(Wd[a], L) for a in ij], look if isinstance(look, str) else look(nuvU[i, j], nuvV[i, j]))
    off = nv * nu
    Vall = [outer.reshape(-1, 3)]
    Wall = [W.reshape(nv * nu, -1)]
    if inner:
        rim = look_rim or look
        Vall.append(innerP.reshape(-1, 3))
        Wall.append(W.reshape(nv * nu, -1))
        lo = look_in or look

        def rimq(a, b, oa, ob):
            # a->b dis kenar; UV disa dogru kalinlik kadar uzar
            quad(idx[b], idx[a], idx[a] + off, idx[b] + off,
                 [(U[b] * uvs, Vv[b] * uvs), (U[a] * uvs, Vv[a] * uvs),
                  (U[a] * uvs + oa[0], Vv[a] * uvs + oa[1]), (U[b] * uvs + ob[0], Vv[b] * uvs + ob[1])],
                 [(nuvU[b], nuvV[b]), (nuvU[a], nuvV[a])] * 2, [(Wd[a], L)] * 4, rim)
        t = thick * uvs
        for j in range(nu - 1):
            rimq((0, j), (0, j + 1), (0, t), (0, t))
            rimq((nv - 1, j + 1), (nv - 1, j), (0, -t), (0, -t))
        if not closed_u:
            for i in range(nv - 1):
                rimq((i + 1, 0), (i, 0), (-t, 0), (-t, 0))
                rimq((i, nu - 1), (i + 1, nu - 1), (t, 0), (t, 0))
    ax = None if aux is None else np.concatenate([np.ravel(aux)] * (2 if inner else 1))
    mod.add(np.concatenate(Vall), np.concatenate(Wall), faces, looks, uv, nuv, dim, aux=ax)
    if inner:
        faces2, uv2, nuv2, dim2 = [], [], [], []
        s = inner_uvs * uvs
        for i in range(nv - 1):
            for j in range(nu - 1):
                ij = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                if sgn < 0:
                    ij = ij[::-1]
                faces2.append([idx[a] for a in ij])
                uv2.append([(-U[a] * s, Vv[a] * s) for a in ij])
                nuv2.append([(nuvU[a], nuvV[a]) for a in ij])
                dim2.append([(Wd[a], L) for a in ij])
        mod.add(innerP.reshape(-1, 3), W.reshape(nv * nu, -1), faces2, look_in or look, uv2, nuv2, dim2,
                aux=None if aux is None else np.ravel(aux))
    return outer, n


def strip(mod, P, N, W, width, height, look, closed=False, profile="bar", uvs=0.8, taper=False, side=None):
    """Egri boyunca kabartma serit (altin bordur, dikis, kayis, isik damari).
    P[n,3], N[n,3] yuzey normali, W[n,B]."""
    P, N, W = np.asarray(P, float), unit(np.asarray(N, float)), np.asarray(W, float)
    n = len(P)
    if closed:
        T = np.roll(P, -1, 0) - np.roll(P, 1, 0)
    else:
        T = np.gradient(P, axis=0)
    T = unit(T)
    S = unit(np.cross(N, T)) if side is None else unit(np.asarray(side, float))
    wd = np.full(n, width) if np.isscalar(width) else np.asarray(width, float)
    # gonye: keskin donuslerde genisligi koru
    if side is None and n > 2:
        seg = unit(np.roll(P, -1, 0) - P)
        cosh = np.ones(n)
        for i in range(n if closed else n - 1):
            if i == 0 and not closed:
                continue
            c = np.clip(seg[i - 1] @ seg[i], -0.2, 1)
            cosh[i] = math.sqrt((1 + c) / 2)
        wd = wd / np.maximum(cosh, 0.6)
    ht = np.full(n, height)
    if taper:
        e = np.ones(n)
        e[0] = e[-1] = 0.02
        wd, ht = wd * e, ht * np.maximum(e, 0.3)
    if profile == "ridge":
        prof = [(-0.5, 0.0), (-0.42, 0.45), (0, 1.0), (0.42, 0.45), (0.5, 0.0)]
    elif profile == "strap":
        prof = [(-0.5, 0.0), (-0.47, 1.0), (0.47, 1.0), (0.5, 0.0)]
    elif profile == "flat":
        prof = [(-0.5, 0.0), (-0.5, 1.0), (0.5, 1.0), (0.5, 0.0)]
    else:
        prof = [(-0.5, 0.0), (-0.36, 1.0), (0.36, 1.0), (0.5, 0.0)]
    m = len(prof)
    rows = []
    for a, b in prof:
        rows.append(P + S * (a * wd)[:, None] + N * (b * ht)[:, None])
    G = np.stack(rows, 1)                             # n x m x 3
    seglen = np.linalg.norm(np.diff(P, axis=0), axis=1)
    if closed:
        seglen = np.append(seglen, np.linalg.norm(P[0] - P[-1]))
    s = np.concatenate([[0], np.cumsum(seglen)])
    pl = np.concatenate([[0], np.cumsum(np.hypot(np.diff([p[0] for p in prof]) * wd.max(), np.diff([p[1] for p in prof]) * height))])
    pl = pl - pl[-1] / 2
    faces, uv, nuv, dim = [], [], [], []
    cnt = n if closed else n - 1
    tot = s[cnt]
    for i in range(cnt):
        i2 = (i + 1) % n
        for k in range(m - 1):
            faces.append([i * m + k, i * m + k + 1, i2 * m + k + 1, i2 * m + k])
            uv.append([(pl[k] * uvs, s[i] * uvs), (pl[k + 1] * uvs, s[i] * uvs),
                       (pl[k + 1] * uvs, s[i + 1] * uvs), (pl[k] * uvs, s[i + 1] * uvs)])
            a, b = k / (m - 1), (k + 1) / (m - 1)
            nuv.append([(a, s[i] / tot), (b, s[i] / tot), (b, s[i + 1] / tot), (a, s[i + 1] / tot)])
            dim.append([(width if np.isscalar(width) else wd.max(), tot)] * 4)
    V = G.reshape(-1, 3)
    # yon: yuz normali N ile ayni yonde olsun
    f = faces[(m - 1) // 2]
    fn = np.cross(V[f[1]] - V[f[0]], V[f[2]] - V[f[0]])
    if fn @ N[0] < 0:
        faces = [q[::-1] for q in faces]
        uv, nuv, dim = [q[::-1] for q in uv], [q[::-1] for q in nuv], [q[::-1] for q in dim]
    if not closed:
        for i0, rev in ((0, False), (n - 1, True)):
            cap = [i0 * m + k for k in range(m)]
            c0 = np.cross(V[cap[1]] - V[cap[0]], V[cap[2]] - V[cap[0]])
            want = -T[0] if i0 == 0 else T[-1]
            if c0 @ want < 0:
                cap = cap[::-1]
            faces.append(cap)
            yy = 0 if i0 == 0 else tot * uvs
            uv.append([(pl[k % m] * uvs * 0.3, yy + (0.2 * height * uvs if k % 2 else 0)) for k in range(m)])
            nuv.append([(0.5, 0.5)] * m)
            dim.append([(width if np.isscalar(width) else wd.max(), tot)] * m)
    mod.add(V, np.repeat(W, m, 0), faces, look, uv, nuv, dim)


def solid(mod, V, faces, W, look, uvs=0.8):
    """Serbest katı: yuz basina izdusum UV'si (kucuk parcalar: toka, kristal, boynuz ucu)."""
    V = np.asarray(V, float)
    W = np.asarray(W, float)
    if W.ndim == 1:
        W = np.repeat(W[None], len(V), 0)
    c = V.mean(0)
    out, uv = [], []
    shift = 0.0
    for f in faces:
        f = list(f)
        p = V[f]
        n = np.cross(p[1] - p[0], p[2] - p[0])
        if n @ (p.mean(0) - c) < 0:
            f = f[::-1]
            p = V[f]
            n = -n
        n = unit(n)
        a = unit(p[1] - p[0])
        b = np.cross(n, a)
        q = np.stack([(p - p[0]) @ a, (p - p[0]) @ b], 1) * uvs
        q -= q.min(0)
        out.append(f)
        uv.append([(x + shift, y) for x, y in q])
        shift += q[:, 0].max() + 0.004
    for f, u in zip(out, uv):
        mod.add(V[f], W[f], [list(range(len(f)))], look, [u])


def hull_solid(mod, pts, W, look, uvs=0.8):
    """Noktalarin dis bukey katisi (faset plakalar, kristaller). Yuz koseleri ayri -> keskin faset."""
    import bmesh
    bm = bmesh.new()
    for p in pts:
        bm.verts.new(tuple(p))
    r = bmesh.ops.convex_hull(bm, input=bm.verts)
    bmesh.ops.delete(bm, geom=[g for g in r["geom_unused"] if isinstance(g, bmesh.types.BMVert)], context='VERTS')
    bmesh.ops.dissolve_limit(bm, angle_limit=0.02, verts=bm.verts, edges=bm.edges)
    bm.verts.ensure_lookup_table()
    bm.verts.index_update()
    V = np.array([v.co[:] for v in bm.verts])
    F = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    solid(mod, V, F, W, look, uvs)


def body_region(mod, body, face_ids, offset, look, cuts=(), smooth=0, smooth_keep=None, uvs=1.0, decimate=None, aux_fn=None, disp=None):
    """Bedenden yuz bolgesi cikarir; duzlem kesimleriyle temiz kenar, normal boyunca ofset."""
    import bmesh
    bm = bmesh.new()
    used = sorted({i for fi in face_ids for i in body.faces[fi]})
    mp = {}
    dl = bm.verts.layers.deform.new()
    for i in used:
        v = mp[i] = bm.verts.new(tuple(body.V[i]))
        for c in np.nonzero(body.W[i] > 1e-4)[0]:
            v[dl][int(c)] = float(body.W[i, c])
    uvl = bm.loops.layers.uv.new("u")
    for fi in face_ids:
        f = body.faces[fi]
        try:
            bf = bm.faces.new([mp[i] for i in f])
        except ValueError:
            continue
        for lp, u in zip(bf.loops, body.face_uv[fi]):
            lp[uvl].uv = u
    for co, no in cuts:                               # no yonundeki taraf silinir
        geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=tuple(co), plane_no=tuple(no), clear_outer=True, dist=1e-5)
    for _ in range(smooth):
        bmesh.ops.smooth_vert(bm, verts=[v for v in bm.verts if not v.is_boundary and (smooth_keep is None or not smooth_keep(v.co))], factor=0.5,
                              use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()
    nrm = {v: v.normal.copy() for v in bm.verts}
    for v in bm.verts:
        o = offset(np.array(v.co)) if callable(offset) else offset
        v.co += nrm[v] * o
    if disp:
        bm.normal_update()
        nrm = {v: v.normal.copy() for v in bm.verts}
        for v in bm.verts:
            v.co += nrm[v] * disp(np.array(v.co))
    me = bpy.data.meshes.new("tmp")
    bm.to_mesh(me)
    bm.free()
    if decimate:
        ob = bpy.data.objects.new("tmp", me)
        for c in range(body.next_bone):              # sutun sirasi = grup sirasi
            ob.vertex_groups.new(name=str(c))
        bpy.context.scene.collection.objects.link(ob)
        md = ob.modifiers.new("d", 'DECIMATE')
        md.ratio = decimate
        md.use_collapse_triangulate = False
        dg = bpy.context.evaluated_depsgraph_get()
        me2 = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
        bpy.data.objects.remove(ob)
        me = me2
    V = np.array([v.co[:] for v in me.vertices])
    ul = me.uv_layers[0].data
    faces = [list(p.vertices) for p in me.polygons]
    uv = [[np.array(ul[li].uv) for li in p.loop_indices] for p in me.polygons]
    # metrik olcek: toplam alan orani
    a3 = sum(p.area for p in me.polygons)

    def a2(q):
        q = np.array(q)
        x, y = q[:, 0], q[:, 1]
        return abs((x * np.roll(y, -1) - y * np.roll(x, -1)).sum()) / 2
    au = sum(a2(q) for q in uv)
    k = math.sqrt(a3 / max(au, 1e-9)) * uvs
    uv = [[tuple(c * k) for c in q] for q in uv]
    W = np.zeros((len(V), MAX_BONES))
    for v in me.vertices:
        for g in v.groups:
            W[v.index, g.group] = g.weight
    lost = W.sum(1) < 1e-6
    if lost.any():
        raise RuntimeError("beden bolgesinde agirligi tasinmayan kose: %d" % int(lost.sum()))
    W /= W.sum(1, keepdims=True)
    return V, faces, uv, W


def smooth_weights(W, faces, n, iters=4, keep=0.5):
    """Ag komsulugu boyunca agirlik yumusatma: koltuk altinda komsu koseler birbirinden kopmasin."""
    E = sorted({tuple(sorted((f[k], f[(k + 1) % len(f)]))) for f in faces for k in range(len(f))})
    E = np.array(E)
    deg = np.bincount(E.ravel(), minlength=n).astype(float)
    for _ in range(iters):
        acc = np.zeros_like(W)
        np.add.at(acc, E[:, 0], W[E[:, 1]])
        np.add.at(acc, E[:, 1], W[E[:, 0]])
        W = W * keep + acc / np.maximum(deg, 1)[:, None] * (1 - keep)
    return W / np.maximum(W.sum(1, keepdims=True), 1e-9)


def transfer(body, V, src=None):
    src = src or body.skin_source()
    return src.sample(V)


# ---------------------------------------------------------------- Blender agina cevirme

def scale_head(P, s, pivot=(0.0, -0.045, 1.765)):
    """Bas uzayindaki her seyi (yuz, sac, boynuz, migfer) tek noktadan olcekler; boyun kokunde etkisi sifirlanir.
    Kemikler degismez."""
    P = np.asarray(P, float)
    c = np.array(pivot)
    k = smoothstep(1.585, 1.650, P[..., 2])[..., None]
    f = 1 + (s - 1) * k
    return c + (P - c) * f if P.ndim == 1 else c * (1 - f) + P * f


def limit_weights(W, k=4):
    W = np.maximum(W, 0)
    if W.shape[1] > k:
        part = np.partition(W, -k, axis=1)[:, -k][:, None]
        W = np.where(W >= np.maximum(part, 1e-4), W, 0)
        # esitlikte fazla kalanlari kes
        over = (W > 0).sum(1) > k
        for i in np.where(over)[0]:
            o = np.argsort(W[i])[::-1]
            W[i, o[k:]] = 0
    W = np.where(W < 0.01, 0, W)
    return W / np.maximum(W.sum(1, keepdims=True), 1e-9)


def to_object(mod, body, mats, parent_rig=True):
    """Module -> bpy nesnesi. Katmanlar: UVMap (metre, paketlenmemis), Part (parca 0..1; "N" adi Cycles normaliyle cakisir), Dim + 'aux' niteligi."""
    V = np.concatenate(mod.V)
    W = limit_weights(np.concatenate(mod.W))
    me = bpy.data.meshes.new(mod.name)
    me.from_pydata([tuple(v) for v in V], [], mod.F)
    looks = sorted(set(mod.look))
    for lk in looks:
        me.materials.append(mats(lk))
    li = {lk: i for i, lk in enumerate(looks)}
    me.polygons.foreach_set("material_index", [li[l] for l in mod.look])
    for nm, data in (("UVMap", mod.uv), ("Part", mod.nuv), ("Dim", mod.dim)):
        layer = me.uv_layers.new(name=nm)
        layer.data.foreach_set("uv", [c for f in data for uvc in f for c in uvc])
    at = me.attributes.new("aux", 'FLOAT', 'POINT')
    at.data.foreach_set("value", np.concatenate(mod.aux).astype(np.float32))
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.validate(clean_customdata=False)
    me.set_sharp_from_angle(angle=math.radians(mod.smooth_angle))
    ob = bpy.data.objects.new(mod.name, me)
    bpy.context.scene.collection.objects.link(ob)
    used = np.where(W.max(0) > 0)[0]
    for b in used:
        vg = ob.vertex_groups.new(name=body.bones[b])
        col = W[:, b]
        for val_i in np.where(col > 0)[0]:
            vg.add([int(val_i)], float(col[val_i]), 'REPLACE')
    if parent_rig:
        ob.parent = body.rig
        am = ob.modifiers.new("Armature", 'ARMATURE')
        am.object = body.rig
    return ob


def build_cloth_bones(body):
    rig = body.rig
    bpy.context.view_layer.objects.active = rig
    for o in bpy.data.objects:
        o.select_set(o == rig)
    bpy.ops.object.mode_set(mode='EDIT')
    eb = rig.data.edit_bones
    for c in body.cloth + body.helpers:
        b = eb.new(c["name"])
        b.head, b.tail = Vector(c["head"]), Vector(c["tail"])
        b.parent = eb[c["parent"]]
        b.use_connect = False
        b.align_roll(Vector((0, -1, 0)))
    bpy.ops.object.mode_set(mode='OBJECT')
