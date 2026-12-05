"""TempoBlade Character Factory - bas, yuz boyama, sac, migfer, silah ve beden disi parcalar."""
import math

import numpy as np
from mathutils import Vector

import char_core as cc
from char_core import strip, shell, hull_solid, unit, smoothstep, interp_rows
from char_parts import part, PanelRef, finish_panel, solid_face, part_weights, panel_line, expand, cloth_weights

HC = np.array([0.0, -0.058, 1.742])          # kafa merkezi (kuresel harita)


# ------------------------------------------------------------ kuresel kafa haritasi

class HeadMap:
    """Kafa yuzeyi: yon (az derece, el derece) -> yaricap. MPFB kafasindan olculur,
    gerilmis goz cukuru/dudak/kulak ayrintisi alinir, stilize oranlar uygulanir."""

    def __init__(self, body, spec):
        self.spec = spec
        faces = body.face_filter(include=["Head", "Neck"])
        tree, _ = body.bvh(faces)
        self.az = np.linspace(-180, 180, 121)
        self.el = np.linspace(-80, 90, 86)
        R = np.full((len(self.el), len(self.az)), np.nan)
        for i, e in enumerate(self.el):
            for j, a in enumerate(self.az[:-1]):
                d = self.dir(a, e)
                o = HC + d * 0.6
                h = tree.ray_cast(Vector(o), Vector(-d), 0.6)
                if h[0] is not None:
                    R[i, j] = 0.6 - h[3]
        R[:, -1] = R[:, 0]
        for _ in range(100):
            bad = np.isnan(R)
            if not bad.any():
                break
            st = np.stack([np.roll(R, 1, 1), np.roll(R, -1, 1), np.vstack([R[:1], R[:-1]]), np.vstack([R[1:], R[-1:]])])
            cnt = (~np.isnan(st)).sum(0)
            R = np.where(bad, np.where(cnt > 0, np.nansum(st, 0) / np.maximum(cnt, 1), np.nan), R)
        Rp = R[:, :-1]
        # kulak: yandaki cikinti medyanla silinir
        AZ, EL = np.meshgrid(self.az[:-1], self.el)
        ear = np.exp(-((np.abs(AZ) - 98) / 24) ** 2 - ((EL + 4) / 24) ** 2)
        m1 = cc.gauss_smooth(cc.gauss_smooth(Rp, 4, 0, False), 7, 1, True)
        low = np.minimum(Rp, m1 - 0.004)
        low = cc.gauss_smooth(cc.gauss_smooth(low, 3, 0, False), 5, 1, True)
        R1 = Rp * (1 - np.clip(ear * 1.6, 0, 1)) + low * np.clip(ear * 1.6, 0, 1)
        sm = cc.gauss_smooth(cc.gauss_smooth(R1, 3.2, 0, False), 3.8, 1, True)
        face = np.exp(-(AZ / 42) ** 2 - ((EL + 14) / 30) ** 2)
        lite = cc.gauss_smooth(cc.gauss_smooth(R1, 1.2, 0, False), 1.5, 1, True)
        k = np.clip(face * 1.8, 0, 1)
        R2 = lite * (1 - k) + sm * k
        # cene altinda isin boyna kacmasin: alt sinir duzlemi
        lim = np.where(self.el < -40, (HC[2] - spec.get("under", 1.617)) / np.maximum(np.sin(np.radians(-self.el)), 0.1), 9.0)
        R2 = np.minimum(R2, lim[:, None])
        R2 = cc.gauss_smooth(R2, 0.8, 0, False)
        low = cc.gauss_smooth(cc.gauss_smooth(R2, 3.0, 0, False), 5.0, 1, True)    # cene alti ile boyun gecisi puruzsuz
        kl = (1 - smoothstep(-60, -46, self.el))[:, None]
        R2 = R2 * (1 - kl) + low * kl
        self.R = np.hstack([R2, R2[:, :1]])

    @staticmethod
    def dir(a, e):
        a, e = np.radians(a), np.radians(e)
        return np.stack([np.sin(a) * np.cos(e), -np.cos(a) * np.cos(e), np.sin(e) * np.ones_like(a)], -1)

    def raw(self, a, e):
        a = (np.asarray(a, float) + 180) % 360 - 180
        e = np.clip(np.asarray(e, float), self.el[0], self.el[-1])
        x = np.interp(a, self.az, np.arange(len(self.az)))
        y = np.interp(e, self.el, np.arange(len(self.el)))
        j = np.minimum(x.astype(int), len(self.az) - 2)
        i = np.minimum(y.astype(int), len(self.el) - 2)
        fx, fy = x - j, y - i
        R = self.R
        return (R[i, j] * (1 - fx) + R[i, j + 1] * fx) * (1 - fy) + (R[i + 1, j] * (1 - fx) + R[i + 1, j + 1] * fx) * fy

    def pos(self, a, e, off=0.0):
        a, e = np.broadcast_arrays(np.asarray(a, float), np.asarray(e, float))
        P = HC + self.dir(a, e) * (self.raw(a, e) + off)[..., None]
        return self.warp(P)

    def warp(self, P):
        """Stilize anime oranlari: sivri cene, kucuk burun, sakin goz duzlemi, buyuk kafatasi."""
        s = self.spec
        P = P.copy()
        x, y, z = P[..., 0], P[..., 1], P[..., 2]
        fr = 1 - smoothstep(-0.13, -0.02, y)
        # cene daralmasi
        j = 1 - smoothstep(1.625, 1.735, z)
        P[..., 0] = x * (1 - s.get("jaw", 0.21) * j * (0.75 + 0.25 * fr)) * s.get("width", 0.97)
        chin = np.exp(-((z - 1.636) / 0.014) ** 2) * np.exp(-(x / 0.026) ** 2) * fr
        P[..., 1] -= chin * s.get("chin", 0.0070)
        P[..., 2] -= chin * s.get("chinDown", 0.002)
        # agiz cevresi duzlugu
        mth = np.exp(-((z - 1.668) / 0.018) ** 2) * np.exp(-(x / 0.035) ** 2) * fr
        P[..., 1] += mth * s.get("mouthIn", 0.0)
        # profil: alin-burun koku girintisi, dudak cikintisi, cene ustu kivrim
        mid = lambda z0, sz, sx_: np.exp(-((z - z0) / sz) ** 2) * np.exp(-(P[..., 0] / sx_) ** 2) * fr
        P[..., 1] += mid(1.744, 0.010, 0.014) * s.get("nasion", 0.0045)
        P[..., 1] += mid(1.683, 0.006, 0.013) * s.get("philtrum", 0.0010)
        P[..., 1] -= mid(1.6725, 0.0048, 0.015) * s.get("upperLip", 0.0020) + mid(1.6640, 0.0046, 0.013) * s.get("lowerLip", 0.0018)
        P[..., 1] += mid(1.6535, 0.0055, 0.020) * s.get("lipFold", 0.0028)
        # cene kosesi ve elmacik alti
        for sx in (-1, 1):
            hol = np.exp(-((x - sx * 0.052) / 0.016) ** 2 - ((z - 1.678) / 0.018) ** 2) * fr
            P[..., 0] -= sx * hol * s.get("hollow", 0.0026)
            gon = np.exp(-((x - sx * 0.056) / 0.016) ** 2 - ((z - 1.664) / 0.013) ** 2) * np.exp(-((y + 0.065) / 0.030) ** 2)
            P[..., 0] += sx * gon * s.get("jawCorner", 0.0065)          # cene kosesi
            P[..., 2] -= gon * 0.002
            crn = np.exp(-((x - sx * 0.017) / 0.010) ** 2 - ((z - 1.632) / 0.010) ** 2) * fr
            P[..., 0] += sx * crn * s.get("chinWide", 0.0035)            # cene ucu kuttur
        # burun: kucuk, sivri; kopru
        x = P[..., 0]
        tip = np.exp(-((z - 1.700) / 0.0105) ** 2) * np.exp(-(x / 0.0090) ** 2) * fr
        bridge = smoothstep(1.695, 1.705, z) * (1 - smoothstep(1.735, 1.76, z)) * np.exp(-(x / 0.0075) ** 2) * fr
        P[..., 1] -= tip * s.get("noseTip", 0.0085) + bridge * s.get("noseBridge", 0.0078)
        # goz cukurlari
        for sx in (-1, 1):
            eye = np.exp(-((x - sx * 0.033) / 0.019) ** 2 - ((z - 1.737) / 0.011) ** 2) * fr
            P[..., 1] += eye * s.get("socket", 0.0045)
            brow = np.exp(-((x - sx * 0.033) / 0.024) ** 2 - ((z - 1.760) / 0.008) ** 2) * fr
            P[..., 1] -= brow * s.get("brow", 0.002)
            chk = np.exp(-((x - sx * 0.047) / 0.018) ** 2 - ((z - 1.705) / 0.016) ** 2) * fr
            P[..., 1] -= chk * s.get("cheek", 0.002)
        # kafatasi
        up = smoothstep(1.76, 1.88, z)
        P[..., 2] += up * s.get("crown", 0.006)
        return P


def head_map(ctx):
    if not hasattr(ctx, "hmap"):
        ctx.hmap = HeadMap(ctx.body, ctx.spec.get("head", {}))
    return ctx.hmap


def face_uv(P):
    """Yuz dokusunun duzlemsel izdusumu: x +-0.10 m, z 1.60..1.80 m."""
    return np.stack([P[..., 0] / 0.20 + 0.5, (P[..., 2] - 1.60) / 0.20], -1)


@part("head")
def make_head(ctx, mod, p):
    h = head_map(ctx)
    # onde yogun sutunlar
    g = np.linspace(-1, 1, p.get("cols", 52) + 1)
    az = 180 * (0.42 * g + 0.58 * np.sign(g) * np.abs(g) ** 2.4)
    el = np.concatenate([np.linspace(-78, -42, 7)[:-1], np.linspace(-42, 22, p.get("rows", 30))[:-1], np.linspace(22, 88, 8)])[::-1]
    A, E = np.meshgrid(az, el)
    P = h.pos(A, E)
    P[:, -1] = P[:, 0]
    hint = HeadMap.dir(A, E)
    n, sgn = cc.grid_normals(P, hint)
    nv, nu = P.shape[:2]
    idx = np.arange(nv * nu).reshape(nv, nu)
    W = ctx.source("neck").sample(P)
    hd = ctx.body.bw("Head")
    k = smoothstep(1.60, 1.665, P[..., 2].ravel())[:, None]   # yuz tamamen Head kemigine bagli
    Wh = np.zeros_like(W)
    Wh[:, hd] = 1
    W = W * (1 - k) + Wh * k
    ua = np.radians(A) * 0.105
    U = ua + 0.045 * np.sin(np.radians(A))
    Vv = np.radians(E) * 0.115
    F, uv, nuv, dim = [], [], [], []
    FU = face_uv(P)
    s = p.get("uvs", 1.0)
    for i in range(nv - 1):
        for j in range(nu - 1):
            q = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]
            if sgn < 0:
                q = q[::-1]
            F.append([idx[a] for a in q])
            uv.append([(U[a] * s, Vv[a] * s) for a in q])
            nuv.append([tuple(FU[a]) for a in q])           # Part katmani burada yuz izdusumu tasir
            dim.append([(1.0 if abs(A[a]) < 100 else 0.0, 1.0) for a in q])
    mod.add(P.reshape(-1, 3), W, F, p.get("look", "skin_face"), uv, nuv, dim)
    # boyun
    c = ctx.ch["neck"]
    th = np.linspace(0, 360, 19)
    ts = np.linspace(1.690, p.get("neckTo", 1.555), 7)
    TH, T = np.meshgrid(th, ts)
    Pn = c.pos(TH, T, p.get("neckOff", -0.007) - 0.016 * smoothstep(1.60, 1.65, T) - 0.012 * smoothstep(1.65, 1.69, T))
    Pn[:, -1] = Pn[:, 0]
    _, hint = c.dirs(TH, T)
    Wn = ctx.source("neck").sample(Pn).reshape(Pn.shape[:2] + (-1,))
    shell(mod, Pn, Wn, "skin", hint=hint, inner=False, closed_u=True, uvs=0.6)
    if p.get("ears", True):
        for sx in (-1, 1):
            base = h.pos(np.array(96.0 * sx), np.array(-2.0))
            out = np.array([sx, 0.25, 0.0])
            up = np.array([0, 0.18, 1.0])
            fw = np.array([0, -1.0, 0.18])
            prof = [(-0.026, 0.004), (-0.020, 0.013), (0.0, 0.016), (0.018, 0.020), (0.030, 0.012), (0.030, -0.004), (0.010, -0.010), (-0.018, -0.006)]
            rim = np.array([base + up * a - fw * b + unit(out) * (0.013 if b > 0.005 else 0.004) for a, b in prof])
            inn = np.array([base + up * a * 0.55 - fw * (b * 0.55) + unit(out) * 0.005 for a, b in prof])
            back = np.array([base + up * a * 0.8 - fw * (b * 0.5) - unit(out) * 0.006 for a, b in prof])
            Wr = ctx.body.wrow({"Head": 1})
            G = np.stack([back, rim, inn])
            G = np.concatenate([G, G[:, :1]], 1)
            hintg = G - (base - unit(out) * 0.01)
            Wg = np.broadcast_to(Wr, G.shape[:2] + (cc.MAX_BONES,))
            shell(mod, G, Wg, "skin", hint=hintg, inner=False, closed_u=True, uvs=0.8)
            cen = inn.mean(0) - unit(out) * 0.003
            for k2 in range(len(inn)):
                solid_face(mod, [inn[k2], inn[(k2 + 1) % len(inn)], cen], Wr, "skin", out)


# ------------------------------------------------------------ yuz boyama (2B, prosedurel)

def paint_face(size, spec):
    """Yuz izdusum dokusu: goz, kas, kirpik, dudak, golge, allik. RGBA; alfa = boya orani.
    Ikinci cikti: goz isigi maskesi (emission)."""
    S = size * 2
    img = np.zeros((S, S, 3)) + np.array(spec.get("ink", [0.80, 0.66, 0.66]))
    alp = np.zeros((S, S))
    glow = np.zeros((S, S))

    def to_px(x, z):
        return (np.asarray(x) / 0.20 + 0.5) * S, (np.asarray(z) - 1.60) / 0.20 * S
    yy, xx = np.mgrid[0:S, 0:S] + 0.5

    def blend(mask, col, a=1.0):
        m = np.clip(mask * a, 0, 1)
        k = m > 0.003
        q = m[k][:, None]
        img[k] = img[k] * (1 - q) + np.array(col) * q
        alp[k] = alp[k] * (1 - q[:, 0]) + q[:, 0]

    def poly(pts):
        px, py = to_px([q[0] for q in pts], [q[1] for q in pts])
        x0, x1 = int(max(px.min() - 2, 0)), int(min(px.max() + 3, S))
        y0, y1 = int(max(py.min() - 2, 0)), int(min(py.max() + 3, S))
        X, Y = xx[y0:y1, x0:x1], yy[y0:y1, x0:x1]
        ins = np.zeros(X.shape, bool)
        n = len(px)
        for i in range(n):
            j = (i + 1) % n
            if py[i] == py[j]:
                continue
            c = ((py[i] > Y) != (py[j] > Y)) & (X < (px[j] - px[i]) * (Y - py[i]) / (py[j] - py[i]) + px[i])
            ins ^= c
        m = np.zeros((S, S))
        m[y0:y1, x0:x1] = ins
        return m

    def curve(pts, n=40):
        return interp_rows(pts, n, smooth=True)

    def stroke(pts, w0, w1, wm):
        """Kalinligi degisen firca cizgisi (ucgen profil)."""
        c = curve(pts, 48)
        t = np.linspace(0, 1, len(c))
        w = np.where(t < 0.5, w0 + (wm - w0) * smoothstep(0, 0.5, t), wm + (w1 - wm) * smoothstep(0.5, 1, t))
        d = unit(np.gradient(c, axis=0))
        nrm = np.stack([-d[:, 1], d[:, 0]], 1)
        return poly(np.concatenate([c + nrm * w[:, None] / 2, (c - nrm * w[:, None] / 2)[::-1]]))

    def soft(cx, cz, rx, rz, sx=1):
        X = (xx / S - 0.5) * 0.20
        Z = yy / S * 0.20 + 1.60
        return np.exp(-((X - cx) / rx) ** 2 - ((Z - cz) / rz) ** 2)
    sh = spec.get("shade", [0.58, 0.40, 0.46])
    dark = spec.get("line", [0.07, 0.045, 0.075])
    iris0, iris1 = spec.get("iris", [0.44, 0.40, 0.60]), spec.get("irisDark", [0.14, 0.11, 0.24])
    blend(soft(0, 1.690, 0.011, 0.0035), sh, 0.75)                 # burun alti
    blend(soft(0.0065, 1.712, 0.004, 0.020), sh, 0.16)
    blend(soft(0, 1.6585, 0.013, 0.0028), sh, 0.45)                # alt dudak golgesi
    blend(soft(0, 1.627, 0.05, 0.006), sh, 0.35)                   # cene alti
    warm = spec.get("warm", [0.74, 0.50, 0.47])
    blend(soft(0, 1.800, 0.085, 0.028), sh, 0.62)                  # perçem golgesi
    blend(soft(0.030, 1.772, 0.020, 0.012), sh, 0.30)
    for sx in (-1, 1):
        blend(soft(sx * 0.074, 1.705, 0.022, 0.060), sh, 0.62)     # yan yuz / sakak
        blend(soft(sx * 0.054, 1.672, 0.018, 0.018), sh, 0.22)     # elmacik alti
        blend(soft(sx * 0.0135, 1.728, 0.0045, 0.016), sh, 0.40)   # burun koku yani
        blend(soft(sx * 0.0115, 1.703, 0.0050, 0.0075), sh, 0.42)  # burun kanadi
        blend(soft(sx * 0.037, 1.712, 0.016, 0.008), warm, spec.get("blush", 0.16))   # sicak yanak
    blend(soft(0, 1.6525, 0.016, 0.0035), sh, 0.45)                # cene ustu kivrim
    blend(soft(-0.0015, 1.7040, 0.0035, 0.0050), [0.96, 0.84, 0.80], 0.55)   # burun ucu isigi
    blend(soft(0, 1.6370, 0.010, 0.0060), [0.94, 0.81, 0.77], 0.30)
    for sx in (-1, 1):
        ez = 1.7375
        es = spec.get("eyeScale", 1.16)
        e = lambda pts: [(sx * (0.0325 + (a - 0.0325) * es), ez + (b - ez) * es) for a, b in pts]
        blend(soft(sx * 0.031, ez + 0.0105, 0.021, 0.0058), sh, 0.85)      # goz kapagi golgesi
        blend(soft(sx * 0.0155, ez + 0.005, 0.006, 0.012), sh, 0.55)
        blend(soft(sx * 0.034, ez - 0.0115, 0.015, 0.0034), sh, 0.45)
        blend(soft(sx * 0.052, 1.702, 0.014, 0.010), [0.80, 0.55, 0.58], 0.08)
        # goz bicimi: ic kose -> dis kose (keskin, hafif yukari)
        upper = curve([(0.0168, ez - 0.0030), (0.0225, ez + 0.0036), (0.0315, ez + 0.0062), (0.0410, ez + 0.0052), (0.0485, ez + 0.0012)], 24)
        lower = curve([(0.0485, ez + 0.0012), (0.0425, ez - 0.0044), (0.0330, ez - 0.0064), (0.0240, ez - 0.0058), (0.0168, ez - 0.0030)], 24)
        eye = poly(e([tuple(q) for q in np.concatenate([upper, lower])]))
        blend(eye, [0.80, 0.78, 0.86])
        blend(eye * soft(sx * 0.032, ez + 0.0095, 0.03, 0.0055), [0.30, 0.26, 0.40], 0.85)   # kapak golgesi
        ix, iz, ir = sx * (0.0325 - 0.0007 * es), ez + 0.0009, 0.0079 * es
        X = (xx / S - 0.5) * 0.20 - ix
        Z = yy / S * 0.20 + 1.60 - iz
        rr = np.sqrt((X / 0.94) ** 2 + (Z / 1.10) ** 2) / ir
        iris = (rr < 1) * eye
        k = np.clip((Z / ir + 1) / 2, 0, 1)
        col = np.array(iris0) * (1 - k[..., None]) * 1.25 + np.array(iris1) * k[..., None]
        m = iris
        img[:] = img * (1 - m[..., None]) + col * m[..., None]
        alp[:] = np.maximum(alp, m)
        blend(((rr > 0.84) & (rr < 1.02)) * eye, iris1, 0.9)
        blend((rr < 0.40) * eye, [0.04, 0.03, 0.08])
        blend(eye * iris * soft(ix, iz - 0.0048, 0.0045, 0.0020), [0.78, 0.72, 0.98], 0.7)
        hl = ((((X + 0.0028) / 0.0021) ** 2 + ((Z - 0.0036) / 0.0025) ** 2) < 1) * eye
        blend(hl, [1, 1, 1])
        glow += iris * (rr > 0.36) * (0.55 + 0.45 * (1 - k))
        # ust kirpik (kalin, dis uca dogru kanat), alt kirpik
        lw = spec.get("lash", 1.0)                    # kirpik kalinligi (kadin yuzlerde > 1)
        lash = stroke(e([(0.0158, ez - 0.0040), (0.0220, ez + 0.0042), (0.0315, ez + 0.0072), (0.0415, ez + 0.0060), (0.0495, ez + 0.0016),
                         (0.0525 + 0.004 * (lw - 1), ez + 0.0016 + 0.004 * (lw - 1))]), 0.0010, 0.0006, 0.0046 * lw)
        blend(lash, dark)
        blend(stroke(e([(0.0290, ez - 0.0076), (0.0380, ez - 0.0074), (0.0465, ez - 0.0030)]), 0.0003, 0.0010, 0.0009), dark, 0.75)
        blend(stroke(e([(0.0200, ez + 0.0070), (0.0310, ez + 0.0105), (0.0430, ez + 0.0088)]), 0.0002, 0.0003, 0.0009), [0.36, 0.22, 0.30], 0.8)
        # kas: ice dogru alcalan, kararli
        bw = spec.get("browW", 1.0)                   # kas kalinligi (ince kas < 1)
        blend(stroke(e([(0.0120, ez + 0.0100), (0.0220, ez + 0.0124), (0.0380, ez + 0.0172), (0.0545, ez + 0.0150)]), 0.0060 * bw, 0.0008, 0.0084 * bw), dark, 0.95)
    if spec.get("eyeshadow"):                                       # goz kapagi boyasi (istege bagli): [renk, alfa]
        ec, ea = spec["eyeshadow"]
        for sx in (-1, 1):
            blend(soft(sx * 0.036, 1.7375 + 0.010 * spec.get("eyeScale", 1.16), 0.019, 0.0065), ec, ea)
            blend(soft(sx * 0.050, 1.7400, 0.008, 0.0050), ec, ea * 0.8)
    if spec.get("tears"):                                           # goz altindan yanaga inen iz (iblis isareti): [renk, alfa]
        tc, ta = spec["tears"]
        for sx in (-1, 1):
            blend(stroke([(sx * 0.040, 1.7270), (sx * 0.043, 1.7160), (sx * 0.047, 1.7020), (sx * 0.049, 1.6900)], 0.0016, 0.0002, 0.0024), tc, ta)
            blend(stroke([(sx * 0.047, 1.7280), (sx * 0.052, 1.7180), (sx * 0.056, 1.7080)], 0.0012, 0.0002, 0.0016), tc, ta * 0.8)
    if spec.get("freckles"):                                        # cil: burun koku ve elmacik ustunde tohumlu noktalar
        rng = np.random.default_rng(7)
        fc = spec.get("freckleColor", [0.55, 0.32, 0.24])
        for _ in range(int(spec["freckles"])):
            sx = rng.choice([-1, 1])
            fx, fz = sx * abs(rng.normal(0.022, 0.012)), rng.normal(1.712, 0.007)
            blend(soft(fx, fz, 0.0011 * rng.uniform(0.8, 1.4), 0.0011 * rng.uniform(0.8, 1.4)), fc, rng.uniform(0.35, 0.7))
    # burun cizgisi, dudaklar (smile > 0: agiz koseleri yukari, gamze golgesi)
    sm = spec.get("smile", 0.0) * 0.0032
    blend(stroke([(0.0005, 1.6950), (0.0030, 1.6920), (0.0058, 1.6932)], 0.0004, 0.0004, 0.0012), [0.42, 0.26, 0.32], 0.9)
    blend(stroke([(-0.0150, 1.6695 + sm), (-0.006, 1.6708 - sm * 0.35), (0, 1.6698 - sm * 0.5), (0.006, 1.6708 - sm * 0.35), (0.0150, 1.6695 + sm)], 0.0003, 0.0003, 0.0016), [0.30, 0.15, 0.20], 0.95)
    blend(soft(0, 1.6655, 0.010, 0.0022), [0.76, 0.48, 0.52], 0.5)
    if sm:
        for sx in (-1, 1):
            blend(soft(sx * 0.0185, 1.6705 + sm, 0.0022, 0.0030), sh, 0.55)
    if spec.get("lip"):                                             # dolgun renkli dudak (istege bagli)
        lc = spec["lip"]
        up = [(-0.0165, 1.6697 + sm), (-0.009, 1.6732 - sm * 0.2), (-0.003, 1.6722 - sm * 0.4), (0, 1.6728 - sm * 0.4), (0.003, 1.6722 - sm * 0.4), (0.009, 1.6732 - sm * 0.2), (0.0165, 1.6697 + sm), (0, 1.6700 - sm * 0.5)]
        lo = [(-0.0165, 1.6697 + sm), (-0.008, 1.6662 - sm * 0.3), (0, 1.6650 - sm * 0.5), (0.008, 1.6662 - sm * 0.3), (0.0165, 1.6697 + sm), (0, 1.6700 - sm * 0.5)]
        blend(poly(up), [c * 0.85 for c in lc], 0.9)
        blend(poly(lo), lc, 0.9)
        blend(soft(0.003, 1.6668 - sm * 0.4, 0.004, 0.0012), [1, 0.9, 0.92], 0.35)
        blend(stroke([(-0.0160, 1.6697 + sm), (-0.006, 1.6703 - sm * 0.35), (0, 1.6699 - sm * 0.5), (0.006, 1.6703 - sm * 0.35), (0.0160, 1.6697 + sm)], 0.0003, 0.0003, 0.0011), [c * 0.4 for c in lc], 0.9)
    if spec.get("scar"):                                            # yara izi: sol kastan yanaga, sarap rengi
        sc = spec["scar"] if isinstance(spec["scar"], list) else [0.50, 0.10, 0.20]
        blend(stroke([(0.022, 1.772), (0.030, 1.750), (0.037, 1.726), (0.044, 1.700), (0.048, 1.684)], 0.0012, 0.0004, 0.0030), sc, 0.9)
    ds = lambda a: a.reshape(size, 2, size, 2, *a.shape[2:]).mean((1, 3))
    prem = ds(img * alp[..., None])
    al = ds(alp)
    rgb = prem / np.maximum(al, 1e-4)[..., None]
    return np.dstack([rgb, al]).astype(np.float32), ds(glow).astype(np.float32)


# ------------------------------------------------------------ sac

def lock(ctx, mod, hm, pts, width, height, look, W, n=7, curl=0.0, seed=0):
    """Tek sac tutami: kafa haritasinda egri [[az, el, off], ...], mercek kesitli, sivri uclu."""
    q = interp_rows(pts, n, smooth=True)
    P = hm_ext(hm, q[:, 0], q[:, 1], q[:, 2])
    if curl:
        t = np.linspace(0, 1, n)
        T = unit(np.gradient(P, axis=0))
        out = unit(P - (HC + [0, 0, 0.0]))
        side = unit(np.cross(T, out))
        P = P + side * (curl * t ** 2.2)[:, None]
    T = unit(np.gradient(P, axis=0))
    out = P - HC
    out[:, 2] *= 0.6
    N = unit(out - T * (out * T).sum(1, keepdims=True))
    S = unit(np.cross(N, T))
    t = np.linspace(0, 1, n)
    w = width * np.interp(t, [0, 0.15, 0.35, 0.62, 0.84, 1.0], [0.60, 0.92, 1.0, 0.78, 0.36, 0.0])
    h = height * np.interp(t, [0, 0.2, 0.6, 1.0], [0.5, 0.9, 0.8, 0.0])
    prof = [(-0.5, -0.25), (-0.27, 0.42), (0.10, 0.72), (0.30, 0.48), (0.5, -0.25), (0.0, -0.35)]
    G = np.stack([P + S * (a * w)[:, None] + N * (b * h)[:, None] for a, b in prof + prof[:1]], 1)
    hint = G - P[:, None]
    hint[-1] = hint[-2]
    Wg = W(G) if callable(W) else np.broadcast_to(W, G.shape[:2] + (cc.MAX_BONES,))
    shell(mod, G, Wg, look, hint=hint, inner=False, closed_u=True, uvs=0.75)


def hm_ext(hm, a, e, off):
    """Kafa haritasi; cene altinda yaricap daralmasin diye sac icin alt sinir uygulanir."""
    a, e = np.asarray(a, float), np.asarray(e, float)
    R = hm.raw(a, np.maximum(e, -25))
    dz = np.minimum(e + 25, 0)
    P = HC + HeadMap.dir(a, np.maximum(e, -25)) * (R + off)[..., None]
    P = P + np.stack([0 * dz, 0 * dz, dz * 0.0021], -1)      # -25 derecenin altinda dikey iner
    return P


@part("hair")
def make_hair(ctx, mod, p):
    hm = head_map(ctx)
    rng = np.random.default_rng(p.get("seed", 11))
    b = ctx.body
    Wh = b.wrow({"Head": 1})
    lk, hl = p.get("look", "hair"), p.get("streakLook", "hair_white")
    # sac derisi kabugu (kel bosluk kalmasin)
    az = np.linspace(-180, 180, 29)
    hair_el = np.interp(np.abs(az), [0, 25, 50, 68, 80, 100, 120, 180], [46, 44, 36, 22, 2, -6, -28, -40])
    rows = []
    for k in np.linspace(1, 0, 8):
        el = 88 - (88 - hair_el) * (1 - k)
        rows.append(hm_ext(hm, az, el, 0.004 + 0.008 * k))
    G = np.array(rows)
    G[:, -1] = G[:, 0]
    hint = G - HC
    shell(mod, G, np.broadcast_to(Wh, G.shape[:2] + (cc.MAX_BONES,)), lk, hint=hint, inner=False, closed_u=True, uvs=0.5)

    def weight_for(group):
        if not group or group not in ctx.groups:
            return Wh

        def f(G):
            return cloth_weights(ctx, group, G, None, None, np.broadcast_to(Wh, G.shape[:2] + (cc.MAX_BONES,)))
        return f
    for row in p["rows"]:
        n = row["n"]
        a0, a1 = row["az"]
        for k in range(n):
            f = (k + 0.5) / n
            az0 = a0 + (a1 - a0) * f + rng.normal(0, row.get("jitter", 3))
            sw = row.get("sweep", 0.0)
            sweep = (sw[0] + (sw[1] - sw[0]) * f if isinstance(sw, list) else sw) + rng.normal(0, row.get("sjit", 5))
            e0 = row["el"][0] + rng.normal(0, 2)
            e1 = row["el"][1] + rng.normal(0, row.get("ejit", 5))
            L = row.get("lift", [0.012, 0.026, 0.022, 0.030])
            m = len(L)
            pts = [[az0 + sweep * (i / (m - 1)) ** 1.3, e0 + (e1 - e0) * (i / (m - 1)), L[i] * (1 + rng.normal(0, 0.10))] for i in range(m)]
            w = row["w"] * (1 + rng.normal(0, 0.14))
            lock(ctx, mod, hm, pts, w, row.get("h", 0.012), row.get("look", lk), weight_for(row.get("group")),
                 n=row.get("seg", 6), curl=rng.normal(row.get("curl", 0), row.get("cjit", 0.008)))
    for lo in p.get("locks", []):
        lock(ctx, mod, hm, lo["pts"], lo["w"], lo.get("h", 0.012), hl if lo.get("streak") else lo.get("look", lk),
             weight_for(lo.get("group")), n=lo.get("seg", 8), curl=lo.get("curl", 0))


# ------------------------------------------------------------ loft (migfer, govde kabugu, serbest kati)

def loft_grid(p):
    """rows: [[z, on, yan, arka, yMerkez?], ...] -> kapali yatay kesitler; on sirt 'crease'."""
    rows = np.array([list(r) + [p.get("cy", -0.058)] * (5 - len(r)) for r in p["rows"]], float)
    R = interp_rows(rows, (len(rows) - 1) * p.get("sub", 1) + 1, smooth=p.get("smooth", False))
    nth = p.get("nth", 16)
    th = np.linspace(0, 2 * math.pi, nth + 1) + math.radians(p.get("phase", 0))
    c, s = np.cos(th), np.sin(th)
    e = p.get("exp", 1.0)
    cc_, ss_ = np.sign(c) * np.abs(c) ** e, np.sign(s) * np.abs(s) ** e
    fy = np.where(c > 0, 1, 0)
    cre = p.get("crease", 0.0)
    G = np.empty((len(R), nth + 1, 3))
    for i, (z, f, w, bk, cy) in enumerate(R):
        yy = np.where(fy > 0, f, bk) * cc_
        d = np.abs((np.degrees(th) + 180) % 360 - 180)
        yy = yy + cre * np.clip(1 - d / 30, 0, 1) * min(1, f / 0.05)
        G[i] = np.stack([w * ss_, cy - yy, np.full(nth + 1, z)], 1)
    G[:, -1] = G[:, 0]
    return G


@part("loft")
def make_loft(ctx, mod, p):
    G = loft_grid(p)
    if p.get("facet"):
        rng = np.random.default_rng(p.get("seed", 2))
        r = rng.normal(0, p["facet"], G.shape)
        r[:, -1] = r[:, 0]
        r[0] = r[-1] = 0
        G = G + r
    if p.get("at") is not None:
        G = G + np.array(p["at"], float)
    hint = G - G[:, :-1].mean(1, keepdims=True)
    for i in (0, -1):
        if np.abs(hint[i]).max() < 1e-6:
            hint[i] = hint[1 if i == 0 else -2]
    w = p.get("weights", {"Head": 1})
    W = part_weights(ctx, {"weights": w}, G, None, None, p.get("source", "neck")) if not isinstance(w, dict) else np.broadcast_to(ctx.body.wrow(w), G.shape[:2] + (cc.MAX_BONES,))
    shell(mod, G, W, p["look"], p.get("inner"), None, p.get("thick", 0.004), hint, inner=p.get("inner") is not None, closed_u=True, uvs=p.get("uvs", 1.0))
    n, _ = cc.grid_normals(G, hint)
    ref = PanelRef(np.linspace(0, 1, G.shape[1]), np.linspace(0, 1, len(G)), G, n, np.array(W))
    if p.get("name"):
        ctx.panels[p["name"]] = ref
    for ln in p.get("lines", []):
        panel_line(mod, ref, ln)


@part("blade_ridge")
def make_ridge(ctx, mod, p):
    """Tepe sirti / sorgucu: yan profil cokgeni [[y,z],...] x kalinligi ile (migfer tepesi, omuz dikeni)."""
    pts = np.array(p["profile"], float)
    t = p.get("thick", 0.012)
    W = ctx.body.wrow(p.get("weights", {"Head": 1}))
    for sgn in ([1, -1] if p.get("mirror") else [1]):
        o = np.array(p.get("at", [0, 0, 0]), float) * [sgn, 1, 1]
        dirx = np.array(p.get("axisU", [0, 1, 0]), float) * [sgn, 1, 1]
        dirz = np.array(p.get("axisV", [0, 0, 1]), float) * [sgn, 1, 1]
        nrm = unit(np.cross(dirx, dirz))
        V2 = [o + dirx * a + dirz * b for a, b in pts]
        V = []
        c = np.mean(V2, 0)
        for v in V2:
            V.append(v)
        V += [c + (v - c) * 0.45 + nrm * t / 2 for v in V2] + [c + (v - c) * 0.45 - nrm * t / 2 for v in V2]
        hull_solid(mod, V, W, p.get("look", "gold"))


@part("hood")
def make_hood(ctx, mod, p):
    """Basa oturan onu acik kukuleta. open: [[el, yarim aciklik derece], ...]; push: yuzu golgeleyen one cikinti."""
    hm = head_map(ctx)
    op = np.array(p.get("open", [[70, 8], [45, 30], [10, 44], [-30, 40], [-60, 24]]), float)
    el = np.array(p.get("el", [88, 72, 56, 40, 24, 8, -8, -24, -40, -56]), float)
    n = p.get("cols", 16)
    half = np.interp(-el, -op[:, 0], op[:, 1])
    u = np.linspace(0, 1, n + 1)
    rng = np.random.default_rng(p.get("seed", 3))
    rows = []
    for k, e in enumerate(el):
        az = half[k] + (360 - 2 * half[k]) * u
        off = np.interp(e, [-60, -20, 30, 88], p.get("off", [0.035, 0.045, 0.040, 0.030]))
        P = hm_ext(hm, az, np.full_like(az, e), off + rng.normal(0, p.get("crumple", 0.003), n + 1))
        edge = np.maximum(0, 1 - np.minimum(u, 1 - u) / 0.22)
        P[:, 1] -= p.get("push", 0.045) * edge * np.interp(e, [-60, 0, 60, 88], [0.2, 0.8, 1.0, 0.6])
        up = smoothstep(30, 88, e)
        P[:, 2] += p.get("peak", 0.05) * up
        P[:, 1] += p.get("peakBack", 0.0) * up
        rows.append(P)
    G = np.array(rows)
    hint = G - HC
    W = np.broadcast_to(ctx.body.wrow(p.get("weights", {"Head": 1})), G.shape[:2] + (cc.MAX_BONES,)).copy()
    low = 1 - smoothstep(1.58, 1.66, G[..., 2])
    W = W * (1 - low)[..., None] + ctx.body.wrow({"Neck": 0.5, "Spine2": 0.5}) * low[..., None]
    finish_panel(ctx, mod, {"thick": 0.006, **p, "name": p.get("name")}, u, np.linspace(0, 1, len(el)), G, W, hint)


@part("eyes")
def make_eyes(ctx, mod, p):
    """Isiyan iki goz: ince badem katilar (kafa uzayinda sabit)."""
    W = ctx.body.wrow({"Head": 1})
    w, h, d = p.get("size", [0.030, 0.011, 0.006])
    for sx in (1, -1):
        c = np.array([sx * p.get("x", 0.032), p.get("y", -0.150), p.get("z", 1.735)])
        t = math.radians(p.get("slant", 16)) * sx
        ex, ez = np.array([math.cos(t), 0.12 * sx, math.sin(t)]), np.array([-math.sin(t), 0, math.cos(t)])
        pts = [c - ex * w / 2, c + ex * w / 2, c + ez * h / 2, c - ez * h / 2, c + np.array([0, -d, 0]), c + np.array([0, d, 0])]
        hull_solid(mod, pts, W, p.get("look", "glow_violet"))


@part("emblem")
def make_emblem(ctx, mod, p):
    """Muhur armasi: halka + dort koseli yildiz (Muhurlu Duzen motifi)."""
    from char_parts import PARTS
    chart, at, off, r = p.get("chart", "torso"), p["at"], p.get("off", 0.03), p.get("r", 0.04)
    w = p.get("weights", "plate")
    R = float(ctx.ch[chart].radius(np.array(float(at[0])), np.array(float(at[1])))) + off
    n = 16
    pts = [[at[0] + math.degrees(math.sin(a) * r / R), at[1] + math.cos(a) * r] for a in np.arange(n) * 2 * math.pi / n]
    PARTS["chartline"](ctx, mod, {"chart": chart, "pts": pts, "sub": 1, "n": n, "off": off, "w": r * 0.22, "h": 0.004, "look": p.get("look", "gold"),
                                  "closed": True, "weights": w})
    PARTS["star"](ctx, mod, {"chart": chart, "at": at, "off": off, "n": 4, "r": [r * 1.55, r * 1.55, r * 0.30], "sy": p.get("sy", 1.2), "h": 0.007,
                             "look": p.get("look", "gold"), "weights": w})


# ------------------------------------------------------------ silah ve kalkanlar (kemige bagli modul)

def hand_frame(ctx, side="Right"):
    """SOZLESMELER bolum 3 cekic tutusu: (koken, x kenar, y, z bicak)."""
    H = ctx.body.head
    hand, mid, idx, pky = (H[side + "Hand" + k] for k in ("", "Middle1", "Index1", "Pinky1"))
    v1, v2 = mid - hand, idx - pky
    n = unit(np.cross(v1, v2))
    if n @ (H["Hips"] - hand) < 0:
        n = -n
    e1 = unit(v1 - n * (v1 @ n))
    e2 = unit(np.cross(n, e1))
    if e2 @ v2 < 0:
        e2 = -e2
    a = math.radians(25)
    z = unit(math.cos(a) * e2 + math.sin(a) * e1)
    x = unit(e1 - z * (e1 @ z))
    o = hand + 0.72 * np.linalg.norm(v1) * e1 + 0.024 * n
    return o, x, np.cross(z, x), z


def arm_frame(ctx, side="Left"):
    """Kalkan cercevesi: on kolun disina bakan normal, yukari = kol yonunun tersine dik."""
    H, T = ctx.body.head, ctx.body.tail
    a, b = H[side + "ForeArm"], H[side + "Hand"]
    d = unit(b - a)
    out = np.array([1.0 if side == "Left" else -1.0, 0, 0.15])
    out = unit(out - d * (out @ d))
    up = np.cross(out, d)
    if up[2] < 0:
        up = -up
    return (a * 0.45 + b * 0.55), d, up, out


@part("weapon")
def make_weapon(ctx, mod, p):
    """Govdeye gomulu dusman silahi. kind: axe | sword | needle | chain | staff | mace | dagger | crossbow | cleaver | shovel | sledge. Koken el soketi, z bicak."""
    side = p.get("side", "Right")
    o, x, y, z = hand_frame(ctx, side)
    W = ctx.body.wrow({side + "Hand": 1})
    L = lambda a, b, c: o + x * a + y * b + z * c

    def rod(z0, z1, r0, r1, look, m=8):
        rows = []
        for t in (0, 1):
            zz, rr = (z0, r0) if t == 0 else (z1, r1)
            rows.append([L(math.cos(k) * rr, math.sin(k) * rr, zz) for k in np.linspace(0, 2 * math.pi, m + 1)])
        G = np.array(rows)
        G[:, -1] = G[:, 0]
        hint = G - np.array([[o + z * z0], [o + z * z1]])
        shell(mod, G, np.broadcast_to(W, G.shape[:2] + (cc.MAX_BONES,)), look, hint=hint, inner=False, closed_u=True)
        for row, s in ((0, -1), (1, 1)):
            solid_face(mod, G[row][:-1], W, look, z * s * (1 if z1 > z0 else -1))

    def blade(prof, th, look, edge=0.25):
        """prof: [(zeta, on kenar, sirt)], mercek kesitli bicak."""
        rows = []
        for zz, f, b in prof:
            m = (f + b) / 2
            k = th * min(1.0, abs(f - b) / 0.03)
            rows.append([L(f, 0, zz), L(m + (f - m) * edge, k / 2, zz), L(m - (m - b) * 0.6, k / 2, zz), L(b, 0, zz),
                         L(m - (m - b) * 0.6, -k / 2, zz), L(m + (f - m) * edge, -k / 2, zz), L(f, 0, zz)])
        G = np.array(rows)
        hint = G - G[:, :-1].mean(1, keepdims=True)
        hint[-1] = hint[-2]
        hint[0] = hint[1]
        shell(mod, G, np.broadcast_to(W, G.shape[:2] + (cc.MAX_BONES,)), look, hint=hint, inner=False, closed_u=True)
        return G
    k = p["kind"]
    s = p.get("length", 1.0)
    if k == "sword":
        g0 = p.get("guard", 0.058)                    # balcak yumrugun ustune oturur (el z ust siniri ~0,06-0,09)
        rod(-0.10, g0 + 0.02, 0.0145, 0.0145, "leather")
        for zz in (-0.06, -0.015, 0.03):              # kabza sargisi: koyu eldivende kabza okunsun
            rod(zz, zz + 0.008, 0.0165, 0.0165, "gold", 8)
        rod(-0.135, -0.10, 0.012, 0.022, "gold", 6)
        hull_solid(mod, [L(a * 0.105, 0, g0 + 0.030) for a in (-1, 1)] + [L(a * 0.02, b, g0) for a in (-1, 1) for b in (-.018, .018)]
                   + [L(a * 0.02, b, g0 + 0.045) for a in (-1, 1) for b in (-.014, .014)], W, "gold")
        w = p.get("width", 0.045)
        G = blade([(g0 + 0.035, w * .5, -w * .5), (g0 + 0.08, w * .58, -w * .58), (s * .5, w * .5, -w * .5), (s * .86, w * .42, -w * .42), (s, 0.001, -0.001)], 0.013, p.get("look", "steel_bright"))
        for q in (1, -1):
            P = np.array([L(0, q * 0.0072, zz) for zz in np.linspace(g0 + 0.08, s * 0.8, 5)])
            strip(mod, P, np.repeat((y * q)[None], 5, 0), np.repeat(W[None], 5, 0), 0.006, 0.0015, p.get("glow", "glow_violet"), taper=True)
    elif k == "needle":
        # Dikisci ignesi: balcaksiz; sap uzerinde ince uzun konik bicak, sap ucunda altin igne deligi (halka).
        rod(-0.11, 0.06, 0.012, 0.012, "leather")
        rod(0.06, 0.085, 0.016, 0.011, "gold", 8)
        w = p.get("width", 0.016)
        blade([(0.08, w * .5, -w * .5), (s * .45, w * .42, -w * .42), (s * .85, w * .2, -w * .2), (s, 0.0008, -0.0008)], 0.012,
              p.get("look", "steel_bright"), 0.4)
        rod(-0.135, -0.11, 0.011, 0.016, "gold", 8)
        eye = np.array([L(math.cos(a) * 0.022, 0, -0.165 + math.sin(a) * 0.03) for a in np.linspace(0, 2 * math.pi, 11)])
        strip(mod, eye, np.repeat(y[None], 11, 0), np.repeat(W[None], 11, 0), 0.008, 0.006, "gold")
        for q in (1, -1):
            P = np.array([L(0, q * 0.0062, zz) for zz in np.linspace(0.1, s * 0.75, 5)])
            strip(mod, P, np.repeat((y * q)[None], 5, 0), np.repeat(W[None], 5, 0), 0.005, 0.0015, p.get("glow", "glow_violet"), taper=True)
    elif k in ("chain", "staff"):
        def torus(c, ax_u, ax_v, R, r, look, a0=0.0, a1=360.0, n=20, m=6):
            """c merkezli, (ax_u, ax_v) duzleminde halka; a0-a1 acik yay (derece)."""
            full = abs(a1 - a0) >= 359
            rows = []
            for t in np.radians(np.linspace(a0, a1, n + 1)):
                d = ax_u * math.cos(t) + ax_v * math.sin(t)
                pn = np.cross(ax_u, ax_v)
                rows.append([c + d * (R + r * math.cos(b)) + pn * r * math.sin(b) for b in np.linspace(0, 2 * math.pi, m + 1)])
            G = np.array(rows)
            G[:, -1] = G[:, 0]
            if full:
                G[-1] = G[0]
            ctr = np.array([c + (ax_u * math.cos(t) + ax_v * math.sin(t)) * R for t in np.radians(np.linspace(a0, a1, n + 1))])
            shell(mod, G, np.broadcast_to(W, G.shape[:2] + (cc.MAX_BONES,)), look, hint=G - ctr[:, None], inner=False, closed_u=True)
        if k == "chain":
            # Buyuk Seytan: kisa sap, 3 kopuk halka, ucta tek dev halka (gurz gibi savrulur). Isik yalniz dev halkanin icinde.
            rod(-0.12, 0.08, 0.02, 0.02, "leather")
            rod(-0.15, -0.12, 0.016, 0.03, "plate_dark", 6)
            r = p.get("link", 0.05)
            zc = 0.08 + r * 0.8
            for i in range(3):
                au, av = (y, z) if i % 2 == 0 else (x, z)
                torus(o + z * zc, av, au, r * (1.0 - 0.06 * i), r * 0.22, "plate_dark", n=12, m=5)
                zc += r * 1.5
            big = p.get("ring", 0.18)
            cbig = o + z * (zc + big * 0.75)
            torus(cbig, z, y, big, big * 0.2, p.get("look", "plate_dark"), a0=24, a1=336, n=24, m=6)
            torus(cbig, z, y, big * 0.78, big * 0.05, p.get("glow", "glow_violet"), a0=30, a1=330, n=20, m=4)
        else:
            # Demon King asasi: uzun sap, tepede tam halka (tac halkasinin kucugu), halkanin icinde isik.
            rod(-s * 0.45, s, 0.018, 0.016, "plate_dark", 8)
            for zz in (-s * 0.45, -0.1, 0.12, s - 0.04):
                rod(zz, zz + 0.03, 0.024, 0.024, "gold", 8)
            ring = p.get("ring", 0.13)
            c = o + z * (s + ring)
            torus(c, z, y, ring, 0.018, "gold", n=26, m=6)
            torus(c, z, y, ring * 0.72, 0.006, p.get("glow", "glow_violet"), n=22, m=4)
            hull_solid(mod, [L(a, b, -s * 0.45 - 0.1) for a in (0,) for b in (0,)] + [L(math.cos(t) * 0.022, math.sin(t) * 0.022, -s * 0.45)
                                                                               for t in np.linspace(0, 5.2, 6)], W, "gold")
    elif k == "dagger":
        rod(-0.09, 0.075, 0.013, 0.013, "leather")
        hull_solid(mod, [L(a, 0, zz) for a, zz in ((-.05, .078), (.07, .048))] + [L(0, b, .06) for b in (-.018, .018)] + [L(0, 0, .095)], W, "plate")
        blade([(0.09, .020, -.024), (0.16, .030, -.020), (s * .6, .020, -.014), (s, -0.030, -0.034)], 0.014, "plate", 0.3)
        for q in (1, -1):
            P = np.array([L(-0.004 - 0.018 * (f ** 2), q * 0.0078, 0.12 + f * (s * 0.72 - 0.12)) for f in np.linspace(0, 1, 5)])
            strip(mod, P, np.repeat((y * q)[None], 5, 0), np.repeat(W[None], 5, 0), 0.007, 0.0015, "glow_violet", taper=True)
    elif k == "talon":
        # Kavisli hancer: kabza (hiltLook), dikenli balcak (guardLook, guardSpikes), sirta dogru kivrilan bicak (curve),
        # istege bagli bicak ici isik (glow), halka topuz (ring) ve topuzdan sarkan kurdele (ribbon: look).
        hl, gl = p.get("hiltLook", "leather"), p.get("guardLook", "plate")
        rod(-0.085, 0.07, 0.0125, 0.0125, hl)
        for zz in (-0.05, -0.01, 0.03):
            rod(zz, zz + 0.007, 0.0145, 0.0145, gl, 8)
        sp = p.get("guardSpikes", 0.0)
        hull_solid(mod, [L(a * (0.045 + sp), 0, 0.074 + abs(a) * sp * 0.6) for a in (-1, 1)] + [L(a * 0.016, b, 0.066) for a in (-1, 1) for b in (-.016, .016)]
                   + [L(0, 0, 0.092)], W, gl)
        cv = p.get("curve", 0.05)
        w = p.get("width", 0.034)
        prof = []
        for f in np.linspace(0, 1, 7):
            zz = 0.09 + f * (s - 0.09)
            c = cv * f ** 2
            half = w * (0.55 + 0.45 * math.sin(math.pi * min(f * 1.15, 1.0))) * (1 - f ** 3) + 0.0008
            prof.append((zz, c + half * 0.55, c - half * 0.45))
        blade(prof, 0.011, p.get("look", "steel_bright"), 0.3)
        if p.get("glow"):
            for q in (1, -1):
                P = np.array([L(cv * f ** 2 + 0.002, q * 0.0062, 0.11 + f * (s * 0.82 - 0.11)) for f in np.linspace(0, 1, 6)])
                strip(mod, P, np.repeat((y * q)[None], 6, 0), np.repeat(W[None], 6, 0), 0.006, 0.0015, p["glow"], taper=True)
        if p.get("ring"):
            ring = np.array([L(math.cos(a) * 0.018, 0, -0.105 + math.sin(a) * 0.018) for a in np.linspace(0, 2 * math.pi, 11)])
            strip(mod, ring, np.repeat(y[None], 11, 0), np.repeat(W[None], 11, 0), 0.006, 0.006, gl)
        if p.get("ribbon"):
            P = np.array([L(0.004 * f, 0, -0.12 - 0.09 * f) for f in np.linspace(0, 1, 5)])
            strip(mod, P, np.repeat(y[None], 5, 0), np.repeat(W[None], 5, 0), 0.012, 0.002, p["ribbon"], taper=True)
    elif k == "mace":
        rod(-0.16, s - 0.12, 0.016, 0.016, "leather")
        rod(-0.20, -0.16, 0.014, 0.028, "gold", 6)
        rod(0.10, 0.135, 0.026, 0.020, "gold", 8)
        rod(s - 0.19, s + 0.02, 0.034, 0.030, "plate", 8)
        for q in range(6):
            a = q * math.pi / 3
            d, e = x * math.cos(a) + y * math.sin(a), -x * math.sin(a) + y * math.cos(a)
            c0 = o + z * (s - 0.08)
            hull_solid(mod, [c0 - z * .11 + d * .02, c0 + z * .10 + d * .02, c0 + d * .105, c0 + z * .05 + d * .085, c0 - z * .05 + d * .075] + [c0 + e * b + d * .03 for b in (-.012, .012)], W, "plate")
        hull_solid(mod, [o + z * (s + .02) + (x * math.cos(a) + y * math.sin(a)) * .03 for a in np.linspace(0, 5.2, 6)] + [o + z * (s + 0.11)], W, "gold")
    elif k == "sledge":
        # Kisa sapli demirci balyozu (Ors Parcasi): sap z boyunca, kare bas sapa dik x yonunde; vuran yuzde (+x) isik catlagi.
        hw, hd, hh = p.get("headWidth", 0.17), p.get("headDepth", 0.08), p.get("headHeight", 0.09)
        rod(-0.14, s - 0.1, 0.02, 0.018, "leather", 6)
        rod(-0.17, -0.14, 0.017, 0.026, "plate_dark", 6)
        zc = s - 0.02
        box = [L(sx * hw * (0.9 if sx < 0 else 1.0), sy * hd, zc + sz * hh) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
        hull_solid(mod, box, W, p.get("look", "plate_dark"))
        face = [L(hw + 0.012, sy * hd * 0.82, zc + sz * hh * 0.82) for sy in (-1, 1) for sz in (-1, 1)] + [L(hw, sy * hd * 0.9, zc + sz * hh * 0.9) for sy in (-1, 1) for sz in (-1, 1)]
        hull_solid(mod, face, W, "plate")
        crack = np.array([L(hw + 0.014, b, zc + c) for b, c in ((-0.05, 0.06), (-0.01, 0.02), (0.02, 0.03), (0.05, -0.05))])
        strip(mod, crack, np.repeat(x[None], len(crack), 0), np.repeat(W[None], len(crack), 0), 0.012, 0.003, "glow_violet", taper=True)
    elif k == "crossbow":
        # Agir arbalet (Yatay Goz): kundak bicak yonunde (z), yay kollari el duzlemine dik (y) yatay acilir.
        # Isik yalniz rayda ve kiris ortasinda; uclar altin (Insan tarafi: isik kabin icinde).
        span = p.get("span", 0.42)
        rod(-0.16, s, 0.024, 0.02, p.get("look", "plate_dark"), 6)
        rod(-0.20, -0.16, 0.018, 0.026, "gold", 6)
        rail = np.array([L(0.024, 0, zz) for zz in np.linspace(0.02, s - 0.06, 6)])
        strip(mod, rail, np.repeat(x[None], 6, 0), np.repeat(W[None], 6, 0), 0.008, 0.002, "glow_violet")
        zc = s - 0.05
        for q in (1, -1):
            pts = [(0.0, 0.03, zc + 0.03), (0.0, 0.03, zc - 0.04), (0.0, span * 0.55, zc - 0.02), (0.0, span, zc - 0.12)]
            hull_solid(mod, [L(a + 0.014, q * b, c) for a, b, c in pts] + [L(a - 0.014, q * b, c) for a, b, c in pts], W, "plate_dark")
            hull_solid(mod, [L(e, q * (span + d), zc - 0.12 + f) for e in (-0.016, 0.016) for d, f in ((-0.03, 0.02), (0.02, -0.03), (0.0, 0.03))], W, "gold")
            cord = np.array([L(0.0, q * span * t, zc - 0.12 - (1 - t) * 0.16) for t in np.linspace(1, 0, 5)])
            strip(mod, cord, np.repeat(x[None], 5, 0), np.repeat(W[None], 5, 0), 0.004, 0.002, "bone_hard")
        hull_solid(mod, [L(a, b, zc + c) for a in (-0.03, 0.03) for b in (-0.03, 0.03) for c in (-0.02, 0.04)] + [L(0, 0, zc + 0.08)], W, "gold")
    elif k == "cleaver":
        # Zemberek (Vahsi): uzun sapli, genis dikdortgen agizli satir. Sirtta zemberek mandal disleri (altin), agiz boyunca
        # ince isik. Uc kesik (kare), boylece yuz siluetinde balta ve kilictan ayrilir.
        rod(-0.30, 0.17, 0.0155, 0.0155, "leather")
        rod(-0.335, -0.30, 0.012, 0.024, "gold", 6)
        for zz in (-0.14, 0.04, 0.15):
            rod(zz, zz + 0.02, 0.019, 0.019, "gold", 8)
        w = p.get("width", 0.16)
        blade([(0.15, 0.022, -0.026), (0.21, w * 0.86, -0.03), (s * 0.6, w, -0.03), (s - 0.05, w * 1.06, -0.03),
               (s, w * 0.62, -0.026), (s + 0.012, 0.004, -0.022)], 0.022, p.get("look", "plate"), 0.22)
        for zz in np.linspace(0.3, s - 0.12, 5):
            hull_solid(mod, [L(-0.028, b, zz + c) for b in (-0.009, 0.009) for c in (-0.026, 0.026)] + [L(-0.07, 0, zz + 0.022)], W, "gold")
        for q in (1, -1):
            P = np.array([L(w * 0.84, q * 0.0075, zz) for zz in np.linspace(0.24, s - 0.07, 5)])
            strip(mod, P, np.repeat((y * q)[None], 5, 0), np.repeat(W[None], 5, 0), 0.007, 0.0015, p.get("glow", "glow_violet"), taper=True)
    elif k == "shovel":
        # Kiyici (Dev): kisa kalin sap, ucta genis yassi tas kurek. Kurek yuzunde boydan boya tek isik catlagi; agiz koyu.
        top = s - p.get("bladeLength", 0.46)
        th = p.get("thick", 0.05)
        rod(-0.28, top + 0.04, 0.022, 0.022, p.get("haft", "plate_dark"), 8)
        rod(-0.32, -0.28, 0.02, 0.034, "plate_dark", 6)
        rod(top - 0.02, top + 0.06, 0.034, 0.04, "plate_dark", 8)
        w = p.get("width", 0.36)
        blade([(top + 0.02, 0.05, -0.05), (top + 0.08, w * 0.5, -w * 0.5), (s - 0.06, w * 0.54, -w * 0.54), (s, w * 0.4, -w * 0.4),
               (s + 0.01, 0.01, -0.01)], th, p.get("look", "plate"), 0.5)
        for q in (1, -1):
            P = np.array([L(0.012 * math.sin(f * 7.0), q * th * 0.5, top + 0.1 + f * (s - top - 0.16)) for f in np.linspace(0, 1, 6)])
            strip(mod, P, np.repeat((y * q)[None], 6, 0), np.repeat(W[None], 6, 0), 0.01, 0.002, p.get("glow", "glow_violet"), taper=True)
    elif k == "axe":
        rod(-0.22, s, 0.0145, 0.0145, "leather")
        rod(-0.25, -0.22, 0.012, 0.022, "gold", 6)
        for zz in (0.12, s - 0.23, s - 0.005):
            rod(zz, zz + 0.025, 0.021, 0.021, "gold", 8)
        c = s - 0.11
        T = 0.026
        prof = [(0.012, .055), (0.07, .045), (0.12, .11), (0.175, .165), (0.205, .05), (0.208, -.05), (0.185, -.15), (0.12, -.10), (0.07, -.05), (0.012, -.055)]
        for q in (1, -1):
            top = [L(a, q * T * max(0.0, 1 - a / 0.19) / 2 + q * 0.001, c + b) for a, b in prof]
            cen = [L(0.075, q * T * 0.62, c + b) for b in (.03, -.03)]
            mid = len(prof) // 2
            for i in range(len(prof) - 1):
                tgt = cen[0] if i < mid - 1 else cen[1]
                solid_face(mod, [top[i], top[i + 1], tgt], W, "plate" if 0.03 < prof[i][0] and not (3 <= i <= 5) else "plate", y * q)
            solid_face(mod, [top[mid - 1], cen[1], cen[0]], W, "plate", y * q)
            solid_face(mod, [top[-1], top[0], cen[0], cen[1]], W, "plate", y * q)
            # parlak agiz
            ed = [L(a, q * 0.0035, c + b) for a, b in prof[3:7]]
            ein = [L(a - 0.030, q * (T * 0.16 + 0.003), c + b * 0.86) for a, b in prof[3:7]]
            for i in range(3):
                solid_face(mod, [ed[i], ed[i + 1], ein[i + 1], ein[i]], W, "steel_bright", y * q)
        hull_solid(mod, [L(-0.010, b, c + zz) for b in (-.012, .012) for zz in (.03, -.03)] + [L(-0.10, 0, c - 0.01), L(-0.05, 0, c + .03)], W, "plate")


@part("shield")
def make_shield(ctx, mod, p):
    """Faset yuzlu kalkan. outline: [[yatay, dikey], ...] metre; dome: gobek yuksekligi."""
    side = p.get("side", "Left")
    c0, d, up, out = arm_frame(ctx, side)
    if p.get("out"):                                  # bekleme klibinden olculen dunya yonleri (dinlenme uzayinda)
        out = unit(np.array(p["out"], float))
        up = np.array(p["up"], float)
        up = unit(up - out * (up @ out))
    ex = unit(np.cross(up, out))
    ey = up
    r = math.radians(p.get("rot", 0))
    ex, ey = ex * math.cos(r) + ey * math.sin(r), -ex * math.sin(r) + ey * math.cos(r)
    o = c0 + out * p.get("stand", 0.075) + ex * p.get("shift", [0, 0])[0] + ey * p.get("shift", [0, 0])[1]
    W = ctx.body.wrow({side + "ForeArm": 1})
    if p.get("round"):
        n = p.get("seg", 20)
        outl = [(p["round"] * math.sin(2 * math.pi * k / n), p["round"] * math.cos(2 * math.pi * k / n)) for k in range(n)]
    else:
        outl = [tuple(q) for q in p["outline"]]
        outl = outl + [(-a, b) for a, b in reversed(outl) if abs(a) > 1e-6]
    outl = np.array(outl)
    dome = p.get("dome", 0.06)
    R = np.abs(outl).max()
    rng = np.random.default_rng(p.get("seed", 4))

    def at(q, jit=0.0, extra=0.0):
        rr = min(1.0, math.hypot(q[0] / np.abs(outl[:, 0]).max(), q[1] / np.abs(outl[:, 1]).max()))
        return o + ex * q[0] + ey * q[1] + out * (dome * (1 - rr ** 2) + jit + extra)
    m = len(outl)
    rings = [outl * k for k in p.get("rings", [1.0, 0.78, 0.5, 0.22])]
    pts = []
    for ri, rg in enumerate(rings):
        rot = 0.5 if ri % 2 else 0
        rg2 = rg if not rot else (rg + np.roll(rg, -1, 0)) / 2
        jitter = 0.0 if ri == 0 else p.get("facet", 0.006)
        if ri and p.get("scatter", 0.1):
            rg2 = rg2 * (1 + rng.normal(0, p.get("scatter", 0.1), (m, 1)))
        if ri:                                       # icerde kose sayisini azalt
            rg2 = rg2[::2] if ri == 1 else rg2[::3]
        pts.append((rg2, [at(q, rng.normal(0, jitter) if jitter else 0) for q in rg2]))
    from mathutils.geometry import delaunay_2d_cdt
    P2 = [Vector((float(q[0]), float(q[1]))) for rg, _ in pts for q in rg] + [Vector((0.0, 0.0))]
    P3 = np.array([x for _, ps in pts for x in ps] + [at((0, 0), 0)])
    tri = delaunay_2d_cdt(P2, [(i, (i + 1) % m) for i in range(m)], [], 1, 1e-6)
    vmap = [orig[0] for orig in tri[3]]
    back = P3 - out * p.get("thick", 0.016)
    s = 0.8
    Fs, uv, Fb, ub = [], [], [], []
    for f in tri[2]:
        ids = [vmap[i] for i in f]
        a, b, c = P3[ids[0]], P3[ids[1]], P3[ids[2]]
        if np.cross(b - a, c - a) @ out < 0:
            ids = ids[::-1]
        Fs.append(ids)
        uv.append([(P2[i].x * s, P2[i].y * s) for i in ids])
        Fb.append(ids[::-1])
        ub.append([(P2[i].x * s * 0.5, P2[i].y * s * 0.5) for i in ids[::-1]])
    ext0 = min(np.ptp(outl[:, 0]), np.ptp(outl[:, 1])) * 0.5
    for k_, (y0, wd) in enumerate(((0.36, 0.034), (-0.36, 0.034), (0.0, 0.020)) if p.get("straps", True) else ()):       # arka yuz: iki kol kayisi + kabza
        qq = np.array([o + ex * (ext0 * f) + ey * (ext0 * y0) + out * (dome * 0.35 - p.get("thick", 0.016) - 0.004 - 0.030 * math.cos(f * 1.9)) for f in np.linspace(-0.62, 0.62, 7)])
        strip(mod, qq, np.repeat(-out[None], 7, 0), np.repeat(W[None], 7, 0), wd, 0.008, "leather" if k_ < 2 else "gold", profile="strap")
    Wn = np.repeat(W[None], len(P3), 0)
    ext = max(np.ptp(outl[:, 0]), np.ptp(outl[:, 1]))
    nq = [[(u[0] / s / ext + 0.5, u[1] / s / ext + 0.5) for u in q] for q in uv]
    # faset: yuz basina ayri kose -> keskin
    for f, u, nn in zip(Fs, uv, nq):
        mod.add(P3[f], Wn[:3], [[0, 1, 2]], p.get("look", "plate_face"), [u], [nn], [[(ext, ext)] * 3], island=False)
    mod._isl += 1
    mod.add(back, Wn, Fb, "leather", ub)
    ring = P3[:m]
    inn = unit((o + out * 0) - ring)
    inn = unit(inn - out * (inn @ out)[:, None])
    w = p.get("rimW", 0.028)
    q = ring + inn * (w / 2 - 0.006) - out * 0.004
    strip(mod, q, np.repeat(out[None], m, 0), Wn[:m], w, p.get("rimH", 0.020), "gold", closed=True, uvs=0.7)
    rb = ring - out * p.get("thick", 0.016) * 0.5
    strip(mod, rb, -inn, Wn[:m], p.get("thick", 0.016) * 1.8, 0.005, "gold", closed=True, uvs=0.7)

    def cut(a, b, w, h, look, taper=False, n=7, prof="ridge"):
        ts = np.linspace(0, 1, n)
        Q = np.array([at((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t), 0, p.get("lift", 0.009)) for t in ts])
        strip(mod, Q, np.repeat(out[None], n, 0), Wn[:n], w, h, look, taper=taper, profile=prof, uvs=0.7)
    for ln in p.get("bars", []):
        cut(ln[0], ln[1], ln[2], ln[3], ln[4] if len(ln) > 4 else "gold", taper=len(ln) > 5 and ln[5])
    for c_ in p.get("cracks", []):
        Q = np.array([at(q_, 0, p.get("lift", 0.009) * 0.9) for q_ in c_])
        strip(mod, Q, np.repeat(out[None], len(Q), 0), np.repeat(W[None], len(Q), 0), p.get("crackW", 0.009), 0.004,
              p.get("crackLook", "glow_violet"), taper=True, profile="ridge")
    for rd in p.get("circles", []):                   # [yaricap, en, yukseklik, look]
        k = 20
        Q = np.array([at((rd[0] * math.sin(a) + (rd[4] if len(rd) > 4 else 0), rd[0] * math.cos(a) + (rd[5] if len(rd) > 5 else 0)), 0, p.get("lift", 0.009))
                      for a in np.arange(k) * 2 * math.pi / k])
        strip(mod, Q, np.repeat(out[None], k, 0), np.repeat(W[None], k, 0), rd[1], rd[2], rd[3], closed=True, uvs=0.7)
    if p.get("boss"):
        rb_, hb, lkb = p["boss"]
        top = at((0, 0), 0, hb)
        poly = [(rb_ * (1 if j % 2 == 0 else 0.42) * math.sin(j * math.pi / 4), rb_ * (1 if j % 2 == 0 else 0.42) * math.cos(j * math.pi / 4)) for j in range(8)]
        rp = [at(q_, 0, p.get("lift", 0.009)) for q_ in poly]
        for j in range(8):
            solid_face(mod, [rp[j], rp[(j + 1) % 8], top], W, lkb, out)
        if p.get("bossCore"):
            hull_solid(mod, [at((0, 0), 0, hb + 0.022), at((0, 0), 0, hb - 0.02)] + [at((math.sin(a) * .022, math.cos(a) * .022), 0, hb - 0.002) for a in np.arange(6) * math.pi / 3], W, p["bossCore"])


# ------------------------------------------------------------ nesne (NPC imza nesneleri)

def prop_frame(ctx, frame):
    """'world' (dinlenme pozu, ayak tabani koken), 'hand:Right|Left' (silah soketi) ya da 'bone:<Kemik>' (kemik basi, dunya eksenleri)."""
    if frame.startswith("hand:"):
        return hand_frame(ctx, frame[5:])
    o = np.zeros(3)
    if frame.startswith("bone:"):
        o = np.array(ctx.body.head[frame[5:]], float)
    return o, np.array([1.0, 0, 0]), np.array([0, 1.0, 0]), np.array([0, 0, 1.0])


@part("prop")
def make_prop(ctx, mod, p):
    """Dis bukey ilkel parcalardan nesne (defter, def, saz, kin, pervaz). shapes: [{shape: box|cyl|ell, c, size|r/r2/h, rot, look, taper}].
    Koordinatlar 'frame' uzayindadir (varsayilan dunya). Agirlik: weights (sozluk) ya da sekil basina 'weights'."""
    from mathutils import Euler
    o, x, y, z = prop_frame(ctx, p.get("frame", "world"))
    B = np.stack([x, y, z], 1)
    W0 = ctx.body.wrow(p.get("weights", {"Hips": 1}))
    for s in p["shapes"]:
        M = np.array(Euler([math.radians(a) for a in s.get("rot", [0, 0, 0])]).to_matrix())
        kind = s.get("shape", "box")
        if kind == "box":
            sx, sy, sz = (np.array(s["size"], float) / 2)
            tp = s.get("taper", 1.0)
            loc = [[a * sx * (tp if c > 0 else 1), b * sy * (s.get("taperY", tp) if c > 0 else 1), c * sz] for a in (-1, 1) for b in (-1, 1) for c in (-1, 1)]
        elif kind == "cyl":
            n = s.get("n", 10)
            r0 = s["r"]
            r1 = s.get("r2", r0)
            h = s["h"] / 2
            sq = s.get("squash", 1.0)
            loc = [[math.cos(a) * r, math.sin(a) * r * sq, zz] for zz, r in ((-h, r0), (h, r1)) for a in np.linspace(0, 2 * math.pi, n, endpoint=False)]
            if r1 < 1e-5:
                loc = loc[:n] + [[0, 0, h]]
        else:                                          # ell: elipsoid
            rx, ry, rz = s["size"]
            loc = [[rx * math.cos(e) * math.cos(a), ry * math.cos(e) * math.sin(a), rz * math.sin(e)]
                   for e in np.radians([-70, -35, 0, 35, 70]) for a in np.linspace(0, 2 * math.pi, s.get("n", 10), endpoint=False)]
            loc += [[0, 0, -rz], [0, 0, rz]]
        loc = np.array(loc) @ M.T + np.array(s.get("c", [0, 0, 0]), float)
        V = o + loc @ B.T
        W = ctx.body.wrow(s["weights"]) if "weights" in s else W0
        hull_solid(mod, V, W, s.get("look", p.get("look", "plate")))
