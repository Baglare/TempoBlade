"""TempoBlade Asset Studio - Animation Factory V2 cozucusu.

Uc katman, sirayla:
1. GOVDE: donorden (gercek hareket, zamanda bukulmus) gelen kalca / omurga / boyun / bas, ustune
   anahtarli katmanlar (kalca, kalca donusu, gogus, kopru). Kalca gogusten, gogus koldan ONCE
   acilir (style.chain: kinetik zincir). Bas, bakis hedefine (ileri) doner.
2. AYAK: dunyaya kilitli top (ball) noktalari. Bacak yetismiyorsa once TOPUK kalkar, sonra kalca iner.
3. KOL: anatomik 9 serbestlik (kopru 2, omuz 3, dirsek 1, burulma 1, bilek 2). Bicak anahtarlarinda
   tutus noktasi, bicak yonu ve kenar, eklem limitleri icinde en kucuk karelerle cozulur; anahtarlar
   arasi EKLEM UZAYINDA gecilir. Donor kollari varsa cozum donorden sapma olarak tutulur ve sapma
   zamanda yumusak yayilir (displacement mapping): yay, ivme ve gecikme gercek hareketten kalir.

Kare kare IK yoktur (iki elli tutusun sol eli haric; o da onceki kareden baslayan surekli cozumdur),
bu yuzden dirsek dal degistirip sicrayamaz. Butun hesap dinlenmeye gore dunya donusleriyle (D) yapilir.
"""
import math

import numpy as np
from mathutils import Matrix, Quaternion, Vector

import anim_donor
import tb_rig as tr
from tb_rig import bn, clamp, perp, smoothstep

# --- anatomik sinirlar (derece) ------------------------------------------------------
PRON_LIMIT = 85.0               # on kol pronasyon / supinasyon
PRON_SOFT = 70.0
DEV_LIMIT = (-22.0, 40.0)       # bilek: basparmak tarafi (-) / serce tarafi (+)
WFLEX_LIMIT = 45.0
WRIST_TOTAL = 44.0              # iki bilek ekseninin birlesik bukulmesi
FLOOR_CLEAR = 0.03              # bicak ucu bu yukseklikten (m) asagi inmez
ELBOW_LIMIT = (6.0, 142.0)
HUMERAL_TWIST = (-75.0, 80.0)   # ust kolun kendi ekseninde donusu (dinlenmeye gore)
CLAV_ELEV = (-8.0, 30.0)
CLAV_PROT = (-18.0, 26.0)
FORE_SHARE = 0.5                # burulmanin on kol kemigine dusen payi (kalani el bilegi)
LEG_MAX = 0.988
HEEL_MAX = 52.0


# =====================================================================================
# kucuk matematik: anahtarli egriler
# =====================================================================================

def qexp(v):
    a = v.length
    return Quaternion(v / a, a) if a > 1e-9 else Quaternion()


def qlog(q):
    if q.w < 0:
        q = -q
    s = math.sqrt(max(0.0, 1.0 - q.w * q.w))
    if s < 1e-7:
        return Vector((2 * q.x, 2 * q.y, 2 * q.z))
    a = 2.0 * math.atan2(s, q.w)
    return Vector((q.x, q.y, q.z)) * (a / s)


class Curve:
    """Anahtarli egri (vektor ya da kuaterniyon). Her anahtarin akis (flow) degeri vardir:
    0 = orada dur, 1 = duz gec, >1 = oradan hizlanarak gec (darbe). Kubik Hermite / Bezier."""

    def __init__(self, keys, closed_len=None):
        """keys: [(t, deger, akis)]. closed_len verilirse egri o uzunlukta periyodiktir."""
        ks = sorted(keys, key=lambda k: k[0])
        self.quat = isinstance(ks[0][1], Quaternion)
        self.closed = closed_len
        if closed_len and len(ks) > 1:
            if abs(ks[-1][0] - ks[0][0] - closed_len) < 1e-6:
                ks = ks[:-1]
            first, last = ks[0], ks[-1]
            ks = [(k[0] - closed_len, k[1], k[2]) for k in ks[-2:]] + ks + [(k[0] + closed_len, k[1], k[2]) for k in ks[:2]]
        self.t = [k[0] for k in ks]
        self.v = [k[1].copy() if hasattr(k[1], "copy") else float(k[1]) for k in ks]
        self.flow = [k[2] for k in ks]
        n = len(ks)
        if self.quat:
            for i in range(1, n):
                if self.v[i].dot(self.v[i - 1]) < 0:
                    self.v[i].negate()
        self.slope = []
        for i in range(n - 1):
            h = max(self.t[i + 1] - self.t[i], 1e-6)
            d = qlog(self.v[i].inverted() @ self.v[i + 1]) if self.quat else self.v[i + 1] - self.v[i]
            self.slope.append(d * (1.0 / h))
        self.m = []
        for i in range(n):
            if n == 1:
                self.m.append(None)
            elif i == 0 or i == n - 1:
                self.m.append((self.slope[0] if i == 0 else self.slope[-1]) * 0.0)
            else:
                h0, h1 = self.t[i] - self.t[i - 1], self.t[i + 1] - self.t[i]
                s = (self.slope[i - 1] * h1 + self.slope[i] * h0) * (1.0 / max(h0 + h1, 1e-6))
                self.m.append(s * self.flow[i])

    def __call__(self, t):
        n = len(self.t)
        if n == 1:
            return self.v[0].copy() if hasattr(self.v[0], "copy") else self.v[0]
        if self.closed:
            t = t % self.closed
            if t < self.t[0]:
                t += self.closed
        if t <= self.t[0]:
            return self.v[0].copy() if hasattr(self.v[0], "copy") else self.v[0]
        if t >= self.t[-1]:
            return self.v[-1].copy() if hasattr(self.v[-1], "copy") else self.v[-1]
        i = next(j for j in range(n - 1) if t <= self.t[j + 1])
        h = max(self.t[i + 1] - self.t[i], 1e-6)
        u = (t - self.t[i]) / h
        m0, m1 = self.m[i], self.m[i + 1]
        if self.quat:
            a, b = m0 * (h / 3.0), m1 * (h / 3.0)
            lim = 0.95 * (self.slope[i] * h).length
            if a.length > lim and a.length > 1e-9:
                a = a * (lim / a.length)
            if b.length > lim and b.length > 1e-9:
                b = b * (lim / b.length)
            p0, p3 = self.v[i], self.v[i + 1]
            p1, p2 = p0 @ qexp(a), p3 @ qexp(b * -1.0)
            q01, q12, q23 = _sl(p0, p1, u), _sl(p1, p2, u), _sl(p2, p3, u)
            return _sl(_sl(q01, q12, u), _sl(q12, q23, u), u)
        u2, u3 = u * u, u * u * u
        return (self.v[i] * (2 * u3 - 3 * u2 + 1) + m0 * (h * (u3 - 2 * u2 + u)) +
                self.v[i + 1] * (-2 * u3 + 3 * u2) + m1 * (h * (u3 - u2)))


def _sl(a, b, u):
    if a.dot(b) < 0:
        b = -b
    return a.slerp(b, u)


def rot(axis, deg):
    return Matrix.Rotation(math.radians(deg), 3, axis)


# =====================================================================================
# kol modeli
# =====================================================================================

class ArmState:
    __slots__ = ("clav", "sh", "flex", "pron", "dev", "wf")

    def __init__(self, clav=None, sh=None, flex=30.0, pron=0.0, dev=0.0, wf=0.0):
        self.clav = clav or Quaternion()
        self.sh = sh or Quaternion()
        self.flex, self.pron, self.dev, self.wf = flex, pron, dev, wf

    def copy(self):
        return ArmState(self.clav.copy(), self.sh.copy(), self.flex, self.pron, self.dev, self.wf)

    def scalars(self):
        return Vector((self.flex, self.pron, self.dev, self.wf))


class Arm:
    """Bir kolun anatomik ileri kinematigi. Butun yonler dinlenme pozunun dunya yonleridir."""

    def __init__(self, rig, side, sockets):
        self.rig, self.side, self.sn = rig, side, tr.side_name(side)
        sn, sp = self.sn, rig.space
        self.out = 1.0 if side == "R" else -1.0
        h = rig.head
        self.c0 = h(sn + "Shoulder") - h("Spine2")
        self.v_clav = h(sn + "Arm") - h(sn + "Shoulder")
        self.v_ua = h(sn + "ForeArm") - h(sn + "Arm")
        self.v_fa = h(sn + "Hand") - h(sn + "ForeArm")
        self.y1, self.y2 = self.v_ua.normalized(), self.v_fa.normalized()
        self.k = self.y1.cross(self.y2).normalized()
        self.flex0 = math.degrees(tr.angle_between(self.y1, self.y2))
        ws = sockets["world" + side]
        self.s0 = ws.translation - h(sn + "Hand")
        r = tr.rot3(ws)
        self.x0, self.y0, self.z0 = r.col[0].copy(), r.col[1].copy(), r.col[2].copy()
        n, e1, e2 = sockets["palmWorld"][side]
        self.ax_dev = perp(self.z0.cross(self.y2), self.y2).normalized()
        self.ax_wf = self.ax_dev.cross(self.y2).normalized()
        self.up = Vector((0, 0, 1))
        self.fwd = sp.vec((0, 1, 0))
        self.outv = sp.vec((self.out, 0, 0))
        # kopru eksenleri: + yukseltme omzu kaldirir, + one alma omzu one getirir
        self.ax_elev = self.v_clav.normalized().cross(self.up).normalized()
        self.ax_prot = self.v_clav.normalized().cross(self.fwd).normalized()
        self.reach = self.v_ua.length + self.v_fa.length

    def clav_rot(self, base, elev, prot):
        return rot(self.ax_prot, prot) @ rot(self.ax_elev, elev) @ base.to_matrix()

    def fk(self, chest, chest_head, st, clav_m=None):
        cm = st.clav.to_matrix() if clav_m is None else clav_m
        dc = chest @ cm
        sh = chest_head + chest @ self.c0 + dc @ self.v_clav
        du = chest @ st.sh.to_matrix()
        el = sh + du @ self.v_ua
        df = du @ rot(self.k, st.flex - self.flex0)
        wr = el + df @ self.v_fa
        dh = df @ rot(self.y2, st.pron) @ rot(self.ax_dev, st.dev) @ rot(self.ax_wf, st.wf)
        return {"dc": dc, "sh": sh, "du": du, "el": el, "df": df, "wr": wr, "dh": dh,
                "grip": wr + dh @ self.s0, "z": dh @ self.z0, "x": dh @ self.x0}

    def decompose(self, rots, prev=None):
        """Donor dunya donuslerinden (D) anatomik durum."""
        sn = self.sn
        chest = rots["Spine2"].to_matrix()
        ci = chest.transposed()
        du, df, dh = (rots[sn + b].to_matrix() for b in ("Arm", "ForeArm", "Hand"))
        u, f = (du @ self.y1).normalized(), (df @ self.y2).normalized()
        flex = math.degrees(tr.angle_between(u, f))
        kb = perp(du @ self.k, u).normalized()
        kg = u.cross(f)
        w = smoothstep(0.10, 0.40, kg.length)
        k = kb * (1.0 - w) + (kg.normalized() * w if kg.length > 1e-5 else Vector((0, 0, 0)))
        k = perp(k, u)
        k = k.normalized() if k.length > 1e-4 else kb
        dun = tr.basis_yk(u, k) @ tr.basis_yk(self.y1, self.k).transposed()
        dfn = dun @ rot(self.k, flex - self.flex0)
        rel = dfn.transposed() @ dh
        pron = tr.twist_angle(rel, self.y2)
        if pron > math.pi:
            pron -= 2 * math.pi
        if pron < -math.pi:
            pron += 2 * math.pi
        if prev is not None:
            pron = tr.unwrap(pron, math.radians(prev.pron))
        sw = qlog((Matrix.Rotation(-pron, 3, self.y2) @ rel).to_quaternion())
        st = ArmState((ci @ rots[sn + "Shoulder"].to_matrix()).to_quaternion(), (ci @ dun).to_quaternion(),
                      flex, math.degrees(pron), math.degrees(sw.dot(self.ax_dev)), math.degrees(sw.dot(self.ax_wf)))
        if prev is not None:
            for a, b in ((st.clav, prev.clav), (st.sh, prev.sh)):
                if a.dot(b) < 0:
                    a.negate()
        return st

    def humeral(self, st):
        """(ust kol yonu: dis, ileri, yukari; kendi ekseninde burulma derece), gogus uzayinda."""
        u = st.sh @ self.y1
        d = (u.dot(self.outv), u.dot(self.fwd), u.z)
        swing = self.y1.rotation_difference(u)
        tw = math.degrees(tr.twist_angle((swing.inverted() @ st.sh).to_matrix(), self.y1))
        tw = (tw + 180.0) % 360.0 - 180.0
        return d, tw * self.out


def soft_limit(v, soft, hard):
    """|v| soft'a kadar degismez, sonra hard'a yumusak yaklasir."""
    a = abs(v)
    if a <= soft:
        return v
    return math.copysign(soft + (hard - soft) * math.tanh((a - soft) / (hard - soft)), v)


def joint_state(base, delta_q, delta_s):
    st = ArmState((delta_q[0] @ base.clav), (delta_q[1] @ base.sh))
    s = base.scalars() + delta_s
    st.flex = clamp(s[0], ELBOW_LIMIT[0], ELBOW_LIMIT[1])
    st.pron = soft_limit(s[1], PRON_SOFT, PRON_LIMIT)
    st.dev = clamp(s[2], DEV_LIMIT[0] - 4, DEV_LIMIT[1] + 2)
    st.wf = soft_limit(s[3], 30.0, WFLEX_LIMIT)
    tot = math.hypot(st.dev, st.wf)
    if tot > WRIST_TOTAL:
        st.wf = math.copysign(math.sqrt(max(WRIST_TOTAL ** 2 - st.dev ** 2, 0.0)), st.wf)
    return st


# =====================================================================================
# anahtar cozucu (Levenberg-Marquardt, sayisal Jacobian)
# =====================================================================================

def over(v, lo, hi, scale):
    return (v - hi) / scale if v > hi else ((v - lo) / scale if v < lo else 0.0)


def levenberg(fun, x0, iters=30, step=None):
    x = np.array(x0, dtype=float)
    r = np.array(fun(x))
    c = float(r @ r)
    lam = 1e-2
    h = np.full(len(x), 1e-3) if step is None else step
    for _ in range(iters):
        J = np.empty((len(r), len(x)))
        for i in range(len(x)):
            xx = x.copy()
            xx[i] += h[i]
            J[:, i] = (np.array(fun(xx)) - r) / h[i]
        A, g = J.T @ J, J.T @ r
        improved = False
        for _try in range(5):
            try:
                dx = -np.linalg.solve(A + lam * (np.diag(np.diag(A)) + 1e-6 * np.eye(len(x))), g)
            except np.linalg.LinAlgError:
                lam *= 10
                continue
            rn = np.array(fun(x + dx))
            cn = float(rn @ rn)
            if cn < c:
                gain = c - cn
                x, r, c = x + dx, rn, cn
                lam = max(lam * 0.4, 1e-7)
                improved = True
                break
            lam *= 4
        if not improved or gain < 1e-5 * max(c, 1e-6):
            break
    return x, c


class ArmProblem:
    """Tek kolun artik (residual) vektoru. x: [elev, prot, sx, sy, sz (rad), flex, pron, dev, wf] (aci/30)."""
    U = 30.0

    def __init__(self, arm, chest, chest_head, base, seed, capsules, ref_w=0.0):
        self.arm, self.chest, self.ch = arm, chest, chest_head
        self.base, self.seed, self.caps, self.ref_w = base, seed, capsules, ref_w

    def state(self, x):
        a, s = self.arm, self.seed
        st = ArmState()
        st.clav = a.clav_rot(self.base.clav, x[0] * self.U, x[1] * self.U).to_quaternion()
        st.sh = qexp(Vector((x[2], x[3], x[4]))) @ s.sh
        st.flex, st.pron, st.dev, st.wf = (x[5] * self.U, x[6] * self.U, x[7] * self.U, x[8] * self.U)
        return st

    def x0(self):
        s = self.seed
        return [0, 0, 0, 0, 0, s.flex / self.U, s.pron / self.U, s.dev / self.U, s.wf / self.U]

    def limits(self, x, st, k):
        a = self.arm
        (do, df, du), tw = a.humeral(st)
        e, p = x[0] * self.U, x[1] * self.U
        r = [over(e, CLAV_ELEV[0], CLAV_ELEV[1], 5), over(p, CLAV_PROT[0], CLAV_PROT[1], 5),
             over(st.flex, ELBOW_LIMIT[0] + 6, ELBOW_LIMIT[1] - 6, 6), over(st.pron, -PRON_SOFT, PRON_SOFT, 7),
             over(st.dev, DEV_LIMIT[0] + 4, DEV_LIMIT[1] - 6, 5), over(st.wf, -30, 30, 7),
             over(math.hypot(st.dev, st.wf), 0, WRIST_TOTAL - 4, 3),
             over(tw, HUMERAL_TWIST[0], HUMERAL_TWIST[1], 10),
             over(df, -0.72, 9, 0.08), over(do, -0.72, 9, 0.08),
             # kucuk rahatlik terimleri
             e / 45, p / 45, st.pron / 130, st.dev / 70, st.wf / 60, tw / 150]
        # dirsek ve on kol govdeye girmesin
        for (ca, cb, rad) in self.caps:
            d = seg_dist(k["el"], k["wr"], ca, cb)
            r.append(max(0.0, rad + 0.045 - d) / 0.02)
        if self.ref_w > 0:
            q = qlog(st.sh @ self.base.sh.inverted())
            w = self.ref_w
            r += [q.x * w * 2, q.y * w * 2, q.z * w * 2, (st.flex - self.base.flex) * w / 25,
                  (st.pron - self.base.pron) * w / 40, (st.dev - self.base.dev) * w / 30, (st.wf - self.base.wf) * w / 30]
        return r


def seg_dist(p1, q1, p2, q2):
    d1, d2, r = q1 - p1, q2 - p2, p1 - p2
    a, e, f = d1.dot(d1), d2.dot(d2), d2.dot(r)
    if a <= 1e-12:
        s, t = 0.0, clamp(f / max(e, 1e-12), 0.0, 1.0)
    else:
        c = d1.dot(r)
        b = d1.dot(d2)
        den = a * e - b * b
        s = clamp((b * f - c * e) / den, 0.0, 1.0) if den > 1e-12 else 0.0
        t = (b * s + f) / max(e, 1e-12)
        if t < 0.0:
            t, s = 0.0, clamp(-c / a, 0.0, 1.0)
        elif t > 1.0:
            t, s = 1.0, clamp((b - c) / a, 0.0, 1.0)
    return ((p1 + d1 * s) - (p2 + d2 * t)).length


def seeds_for(arm):
    """Omuz yonu ve burulma tohumlari (gogus uzayi)."""
    out = []
    dirs = [(0.35, 0.35, -0.85), (0.3, 0.85, -0.3), (0.85, 0.15, -0.35), (0.1, 0.7, 0.6),
            (-0.45, 0.8, -0.2), (0.6, 0.1, 0.75), (0.45, -0.45, -0.7)]
    for d in dirs:
        v = (arm.outv * d[0] + arm.fwd * d[1] + arm.up * d[2]).normalized()
        sw = arm.y1.rotation_difference(v)
        for tw in (-45.0, 35.0):
            q = sw @ Quaternion(arm.y1, math.radians(tw * arm.out))
            for pr in (-50.0, 50.0):
                out.append(ArmState(Quaternion(), q, 70.0, pr, 8.0, 0.0))
    return out


# =====================================================================================
# govde
# =====================================================================================

class Body:
    """Kare basina cekirdek: kalca konumu, D[kemik] (dunya), ayak cozumleri."""

    def __init__(self, rig, n, fps):
        self.rig, self.n, self.fps = rig, n, fps
        self.D = [dict() for _ in range(n + 1)]
        self.hips = [Vector((0, 0, 0)) for _ in range(n + 1)]   # karakter uzayi kaymasi
        self.pose = [None] * (n + 1)


def layer_rot(sp, v):
    """[yaw (+ sag), yana yatis (+ sag), one egilme] derece -> 3x3 dunya."""
    yaw = v[0] if len(v) > 0 else 0.0
    side = v[1] if len(v) > 1 else 0.0
    fwd = v[2] if len(v) > 2 else 0.0
    return sp.yaw(math.radians(yaw)) @ sp.tilt(math.radians(side), math.radians(fwd))


DEFAULT_V2_STYLE = {
    "chain": 0.030,       # kinetik zincir: kalca gogusten, gogus koldan bu kadar sn once
    "gaze": 0.65,         # basin ileri bakisa donme agirligi
    "gazePitch": 6.0,     # bakis egimi (derece, + asagi)
    "armLag": 0.012,      # kol icinde gecikme: omuz -> dirsek -> bilek (sn; darbe karesinde sifirlanir)
    "rootComp": 0.0,      # attackStep'in ne kadari dunya kilitli ayaklarla telafi edilir
    "breath": 0.0,
    "donorArms": 1.0,
    "carry": 1.0,         # darbe sonrasi momentum: kalca suzulur, gogus donmeyi surdurur (0 = kapali)
    "refWeight": 0.35,    # anahtar cozumu donor kollarina ne kadar yakin kalir
}

ROLE_FLOW = {"start": 0.0, "end": 0.0, "impact": 1.35}


class Motion:
    """Bir klibin tamami. at(text) zaman cozer (kare, kesirli)."""

    def __init__(self, rig, spec, sockets, parts, n, fps, at, impact=None, loop=False, resolve=None, active_end=None, shield=None):
        self.rig, self.sp, self.spec = rig, rig.space, spec
        self.n, self.fps, self.at, self.impact, self.loop = n, fps, at, impact, loop
        self.style = dict(DEFAULT_V2_STYLE, **spec.get("style", {}))
        self.sockets, self.parts = sockets, parts
        self.grip = spec.get("grip", "oneHand")
        self.arm = {s: Arm(rig, s, sockets) for s in "RL"}
        self.warnings = []
        self.key_report = []
        self.period = float(n) if loop else None
        self.active_end = active_end if active_end is not None else impact
        self._frames = None
        self.shield = shield
        self.handle_off = parts["main"]["gripOff"] if parts and "main" in parts else None
        rad_r = parts["main"]["gripRadius"] if parts and "main" in parts else tr.GRIP_HANDLE_RADIUS
        rad_l = parts["off"]["gripRadius"] if parts and "off" in parts else rad_r
        self.fist = {}
        self.static = tr.fist_pose(rig, "R", sockets["worldR"], 1.0, rad_r, self.fist)
        both = self.grip in ("twoHand", "dual", "shield")
        self.static.update(tr.fist_pose(rig, "L", sockets["worldL"], 1.0 if both else 0.45, rad_l, self.fist))
        # kopru: klip onceki adimin (ya da durusun) pozundan ve hizindan baslar, durus pozunda biter
        self.snap_start = self.snap_end = None
        self.bridge_clips = {}
        if resolve is not None and not loop:
            for key in ("startFrom", "endAt"):
                b = spec.get(key)
                if b:
                    other = resolve(b["clip"])
                    snap = other.snapshot(float(b.get("at", 0.0)))
                    self.bridge_clips[key] = (other, float(b.get("at", 0.0)))
                    if key == "startFrom":
                        self.snap_start = snap
                    else:
                        self.snap_end = snap
        self.walk = spec.get("walk")
        if self.walk:
            if n % 2 or not loop:
                raise ValueError("walk: dongu ve cift kare sayisi gerekir (%s)" % spec.get("clip"))
            # sol basmanin ortasi kosu donoruyle ayni evrede (0,452): yuruyus-kosu gecisinde ayak degismez
            self.walk_on = {"L": int(round((float(self.walk.get("mid", 0.452)) - 0.25) * n)) % n}
            self.walk_on["R"] = (self.walk_on["L"] + n // 2) % n
        self._donor()
        self._layers()
        self._root_path()
        self._feet()
        self._core()
        self._arms()

    # --- kopru -----------------------------------------------------------------------

    def _off_point(self, k):
        """Iki elli tutusta sol elin hedefi: GripOff silah cercevesinin uc ekseniyle (bas sap ekseninden
        yana cikan silahlarda GripOff yalniz z'de degildir; denetim de tam vektoru olcer)."""
        o = self.handle_off
        return k["grip"] + k["x"] * o.x + k["z"].cross(k["x"]) * o.y + k["z"] * o.z

    def snapshot(self, seconds):
        """Verilen andaki poz (cekirdek, kollar, ayaklar) ve saniyelik hizi."""
        def at(t):
            t = t % self.n if self.loop else clamp(t, 0.0, float(self.n))
            i = min(int(t), self.n - 1)
            u = t - i
            a, b = self.core[i], self.core[i + 1]
            rots = {k: _sl(a["rots"][k], b["rots"][k], u) for k in a["rots"]}
            hip = a["hip"].lerp(b["hip"], u) - Vector((0, 0, self.hip_drop[i] * (1 - u) + self.hip_drop[i + 1] * u))
            arms = {}
            for s in "RL":
                x, y = self.states[s][i], self.states[s][i + 1]
                st = ArmState(_sl(x.clav, y.clav, u), _sl(x.sh, y.sh, u))
                st.flex, st.pron, st.dev, st.wf = x.scalars().lerp(y.scalars(), u)
                arms[s] = st
            return rots, hip, arms
        t = seconds * self.fps
        rots, hip, arms = at(t)
        back = t - 1.0 if (self.loop or t >= 1.0) else t
        r0, h0, a0 = at(back)
        k = self.fps if back != t else 0.0
        vel = {"hip": (hip - h0) * k,
               "rots": {b: qlog(rots[b] @ r0[b].inverted()) * k for b in rots},
               "arms": {s: (qlog(arms[s].clav @ a0[s].clav.inverted()) * k, qlog(arms[s].sh @ a0[s].sh.inverted()) * k,
                            (arms[s].scalars() - a0[s].scalars()) * k) for s in "RL"}}
        feet = None
        if not self.feet_from_donor:
            i = int(round(t)) % self.n if self.loop else int(clamp(round(t), 0, self.n))
            feet = {s: (self.feet[s]["pos"][i].copy(), self.feet[s]["yaw"][i], self.feet[s]["heel"][i], self.feet[s]["lift"][i]) for s in "LR"}
        return {"rots": rots, "hip": hip, "arms": arms, "vel": vel, "feet": feet}

    def bridge_len(self):
        """Baslangic kopru suresi (kare): vurus baslamadan kapanir, darbe karesi etkilenmez."""
        return max(3.0, 0.62 * self.impact) if self.impact is not None else max(3.0, min(0.16 * self.fps, 0.4 * self.n))

    def end_from(self):
        fa = self.active_end
        base = fa if fa is not None else 0.45 * self.n
        return base + 0.30 * (self.n - base)

    def _bridge_core(self):
        n, c = self.n, self.core
        if self.snap_start:
            sn, T = self.snap_start, self.bridge_len()
            off = {"hip": sn["hip"] - c[0]["hip"]}
            vh = sn["vel"]["hip"] - (c[1]["hip"] - c[0]["hip"]) * self.fps
            q0, qv = {}, {}
            for b in c[0]["rots"]:
                q0[b] = qlog(sn["rots"][b] @ c[0]["rots"][b].inverted())
                qv[b] = limit_vec(sn["vel"]["rots"][b] - qlog(c[1]["rots"][b] @ c[0]["rots"][b].inverted()) * self.fps, 10.0)
            for f in range(0, int(math.ceil(T)) + 1):
                a, v = decay(f, T, self.fps)
                c[f]["hip"] = c[f]["hip"] + off["hip"] * a + limit_vec(vh, 2.5) * v
                for b in q0:
                    c[f]["rots"][b] = qexp(q0[b] * a + qv[b] * v) @ c[f]["rots"][b]
        if self.snap_end:
            sn, f0 = self.snap_end, self.end_from()
            eh = sn["hip"] - c[n]["hip"]
            eq = {b: qlog(sn["rots"][b] @ c[n]["rots"][b].inverted()) for b in c[n]["rots"]}
            for f in range(int(f0), n + 1):
                w = smoothstep(f0, float(n), f)
                c[f]["hip"] = c[f]["hip"] + eh * w
                for b in eq:
                    c[f]["rots"][b] = qexp(eq[b] * w) @ c[f]["rots"][b]

    def _bridge_arms(self):
        n = self.n
        for s in "RL":
            st = self.states[s]
            if self.snap_start:
                sn, vel, T = self.snap_start["arms"][s], self.snap_start["vel"]["arms"][s], self.bridge_len()
                a0, a1 = st[0].copy(), st[1].copy()
                dq = [qlog(sn.clav @ a0.clav.inverted()), qlog(sn.sh @ a0.sh.inverted())]
                vq = [limit_vec(vel[0] - qlog(a1.clav @ a0.clav.inverted()) * self.fps, 6.0),
                      limit_vec(vel[1] - qlog(a1.sh @ a0.sh.inverted()) * self.fps, 14.0)]
                ds = sn.scalars() - a0.scalars()
                vs = vel[2] - (a1.scalars() - a0.scalars()) * self.fps
                vs = Vector([clamp(x, -700.0, 700.0) for x in vs])
                for f in range(0, int(math.ceil(T)) + 1):
                    a, v = decay(f, T, self.fps)
                    st[f] = joint_state(st[f], (qexp(dq[0] * a + vq[0] * v), qexp(dq[1] * a + vq[1] * v)), ds * a + vs * v)
            if self.snap_end:
                sn, f0 = self.snap_end["arms"][s], self.end_from()
                e = st[n]
                dq = [qlog(sn.clav @ e.clav.inverted()), qlog(sn.sh @ e.sh.inverted())]
                ds = sn.scalars() - e.scalars()
                for f in range(int(f0), n + 1):
                    w = smoothstep(f0, float(n), f)
                    st[f] = joint_state(st[f], (qexp(dq[0] * w), qexp(dq[1] * w)), ds * w)

    def _carry(self):
        """Darbe sonrasi momentum: darbedeki hizin, govdenin zaten surdurmedigi kismi sonerek devam eder."""
        fw, k = self.impact, float(self.style["carry"])
        if fw is None or k <= 0 or fw < 3 or self.loop:
            return
        n, c = self.n, self.core
        tau = 0.10 * self.fps
        e = min(n, fw + 4)
        vh = (c[fw]["hip"] - c[fw - 2]["hip"]) * 0.5 - (c[e]["hip"] - c[fw]["hip"]) * (1.0 / (e - fw))
        vh.z *= 0.5
        vh = limit_vec(vh, 0.11 / tau) * k
        w0 = qlog(c[fw]["rots"]["Spine2"] @ c[fw - 2]["rots"]["Spine2"].inverted()) * 0.5
        w1 = qlog(c[e]["rots"]["Spine2"] @ c[fw]["rots"]["Spine2"].inverted()) * (1.0 / (e - fw))
        wq = limit_vec(w0 - w1, math.radians(13.0) / tau) * k
        fa = self.active_end
        r0, r1 = fa + 0.20 * (n - fa), fa + 0.85 * (n - fa)
        for f in range(fw + 1, n + 1):
            g = tau * (1.0 - math.exp(-(f - fw) / tau)) * (1.0 - smoothstep(r0, r1, f))
            c[f]["hip"] = c[f]["hip"] + vh * g
            for b, w in (("Spine", 0.25), ("Spine1", 0.6), ("Spine2", 1.0), ("Neck", 0.6), ("Head", 0.25)):
                c[f]["rots"][b] = qexp(wq * (g * w)) @ c[f]["rots"][b]

    # --- zaman yardimcilari --------------------------------------------------------
    def curve(self, keys):
        return Curve(keys, self.period)

    def flow_of(self, k, i, count):
        if "flow" in k:
            return float(k["flow"])
        if not self.loop:
            if i == 0 or i == count - 1:
                return 0.0
            if k.get("at") == "impact":
                return ROLE_FLOW["impact"]
        return 1.0 if k.get("ease") == "pass" else (0.0 if k.get("ease") == "hold" else 0.6)

    # --- donor -----------------------------------------------------------------------
    def _donor(self):
        d = self.spec.get("donor")
        self.donor = None
        n = self.n
        if not d:
            return
        self.donor_spec = d
        self.donor = dn = anim_donor.load(self.rig, d["clip"])
        pairs = d.get("warp")
        if pairs:
            ks = [(self.at(a), float(v), 1.0) for a, v in pairs]
            tau = _monotone(ks, n)
        else:
            a, b = d.get("range", [0, dn.n])
            tau = [a + (b - a) * f / n for f in range(n + 1)]
        self.tau = tau
        self.d_rot, self.d_hips, self.d_ankle = [], [], []
        mirror = bool(d.get("mirror", False))
        for t in tau:
            r, h, a = dn.at(t)
            if mirror:
                r, h, a = mirror_pose(r, h, a)
            self.d_rot.append(r)
            self.d_hips.append(h)
            self.d_ankle.append(a)
        strip = d.get("strip")           # "linear": ileri kaymayi dogrusal cikar (kosu), "all": yatay kalcayi sifirla
        if strip == "linear":
            v = (self.d_hips[-1] - self.d_hips[0]) / n
            self.stride = math.hypot(v.x, v.y) * self.fps
            base = self.d_hips[0].copy()
            for f in range(n + 1):
                off = Vector((v.x * f, v.y * f, 0.0))
                self.d_hips[f] -= off + Vector((base.x * 0, 0, 0))
                for s in "LR":
                    self.d_ankle[f][s] -= off
            cx = sum(h.x for h in self.d_hips) / (n + 1)
            cy = sum(h.y for h in self.d_hips) / (n + 1)
            for f in range(n + 1):
                for v3 in (self.d_hips[f], self.d_ankle[f]["L"], self.d_ankle[f]["R"]):
                    v3.x -= cx
                    v3.y -= cy
        elif strip == "start":
            o = self.d_hips[0].copy()
            for f in range(n + 1):
                for v3 in (self.d_hips[f], self.d_ankle[f]["L"], self.d_ankle[f]["R"]):
                    v3.x -= o.x
                    v3.y -= o.y
        if self.loop:
            self._close_loop()
        # kollari onceden cozumle
        self.d_arm = {"R": [], "L": []}
        for s in "RL":
            prev = None
            for f in range(n + 1):
                prev = self.arm[s].decompose(self.d_rot[f], prev)
                self.d_arm[s].append(prev)

    def _close_loop(self):
        """Donor dongusunun dikisini kapatir: son karedeki fark klip boyunca dogrusal geri dagitilir."""
        n = self.n
        dq = {b: self.d_rot[0][b] @ self.d_rot[n][b].inverted() for b in self.d_rot[0]}
        dh = self.d_hips[0] - self.d_hips[n]
        da = {s: self.d_ankle[0][s] - self.d_ankle[n][s] for s in "LR"}
        for f in range(n + 1):
            w = f / n
            for b in dq:
                self.d_rot[f][b] = qexp(qlog(dq[b]) * w) @ self.d_rot[f][b]
            self.d_hips[f] = self.d_hips[f] + dh * w
            for s in "LR":
                self.d_ankle[f][s] = self.d_ankle[f][s] + da[s] * w

    # --- katmanlar ----------------------------------------------------------------------
    def _layers(self):
        self.layer = {}
        keys = sorted(self.spec.get("layers", []), key=lambda k: self.at(k["at"]))
        chans = {}
        for k in keys:
            for c, v in k.items():
                if c in ("at", "flow", "ease"):
                    continue
                chans.setdefault(c, []).append((k, v))
        for c, lst in chans.items():
            ks = []
            for i, (k, v) in enumerate(lst):
                vec = list(v) if isinstance(v, (list, tuple)) else [v]
                ks.append((self.at(k["at"]), Vector((vec + [0, 0, 0])[:3]), self.flow_of(k, i, len(lst))))
            self.layer[c] = self.curve(ks)

    def lay(self, chan, t):
        c = self.layer.get(chan)
        v = c(t) if c else Vector((0, 0, 0))
        return v + self._walk_layer(chan, t) if self.walk else v

    def _walk_layer(self, chan, t):
        """Yuruyusun govdesi: agirlik basan ayaga kayar, basma ortasinda yukselir, kalca ve gogus zit doner."""
        w = self.walk
        a = 2 * math.pi * ((t - self.walk_on["L"]) / self.n - 0.25)      # 0 = sol basmanin ortasi
        c, s, c2 = math.cos(a), math.sin(a), math.cos(2 * a)
        if chan == "hips":
            return Vector((-w.get("sway", 0.02) * c, w.get("surge", 0.0) * math.sin(2 * a), w.get("bob", 0.015) * c2))
        if chan == "hipRot":
            return Vector((-w.get("hipYaw", 4.0) * s, w.get("hipRoll", 2.0) * c, 0.0))
        if chan == "chest":
            return Vector((w.get("chestYaw", 4.0) * s, -w.get("chestRoll", 2.0) * c, w.get("nod", 0.0) * c2))
        return Vector((0, 0, 0))

    def _walk_feet(self):
        """Yuruyus ayaklari: basma payi tam %50. Basan ayak zeminle esit hizda geri gider; bir ayagin kalktigi kare
        otekinin bastigi karedir. Iki ayak birlikte yerde kalmadigi icin olay sirasi kosuyla aynidir (GaitSync).

        walk: {speed, L/R: [sag, aci, merkez], lift, heel, hover}. hover > 0: ayak erken uzanir, basmadan once havada bekler."""
        w, n, half = self.walk, self.n, self.n // 2
        v = float(w["speed"]) / self.fps
        self.stride = float(w["speed"])
        self.root = [Vector((0, v * f, 0)) for f in range(n + 1)]        # olcum: basan ayak dunyada sabit
        sweep, hover = v * half, float(w.get("hover", 0.0))
        lift_h, heel_h = float(w.get("lift", 0.09)), float(w.get("heel", 24.0))
        for s in "LR":
            x, yaw_, cy = w[s]
            pos, yaw, heel, lift, planted = [], [], [], [], []
            for f in range(n + 1):
                u = (f - self.walk_on[s]) % n
                on = u <= half
                if on:
                    y = cy + sweep * 0.5 - v * u
                    hl, lf = heel_h * smoothstep(0.55, 1.0, u / half), 0.0
                else:
                    q = (u - half) / float(n - half)
                    raw_q = q
                    # kalkisin ve basisin ilk kareleri: ayak zeminle esit hizda kalir, yalniz yukselir / alcalir
                    g = 2.0 / (n - half)
                    if q <= g:
                        y = cy - sweep * 0.5 - v * q * (n - half)
                    elif q >= 1.0 - g:
                        y = cy + sweep * 0.5 + v * (1.0 - q) * (n - half)
                    else:
                        p = (q - g) / (1.0 - 2 * g)
                        p += hover * math.sin(math.pi * p) ** 2 * (1.0 - p)
                        y0, y1 = cy - sweep * 0.5 - 2 * v, cy + sweep * 0.5 + 2 * v
                        m = -v * (n - half) * (1.0 - 2 * g)
                        p2, p3 = p * p, p * p * p
                        y = y0 * (2 * p3 - 3 * p2 + 1) + m * (p3 - 2 * p2 + p) + y1 * (3 * p2 - 2 * p3) + m * (p3 - p2)
                    q = raw_q
                    lf = lift_h * math.sin(math.pi * q) ** 0.6
                    hl = heel_h * (1.0 - smoothstep(0.25, 0.9, q))
                pos.append(Vector((x, y, 0)))
                yaw.append(yaw_)
                heel.append(hl)
                lift.append(lf)
                planted.append(on)
            self.feet[s] = {"pos": pos, "yaw": yaw, "heel": heel, "lift": lift, "planted": planted, "drag": [False] * (n + 1)}

    def _root_path(self):
        """Oyunun govdeyi ilerlettigi yol (karakter uzayi, m): attackStep."""
        n = self.n
        self.root = [Vector((0, 0, 0)) for _ in range(n + 1)]
        self.root_step = None
        mech = self.spec.get("mechanics", {})
        step = mech.get("attackStep")
        comp = float(self.style["rootComp"])
        if not step or comp <= 0 or self.impact is None:
            return
        wind = float(mech.get("windup", self.impact / self.fps))
        t0 = wind * float(step.get("startAt01", 0.35)) * self.fps
        t1 = t0 + float(step.get("duration", 0.1)) * self.fps
        lat = math.radians(step.get("lateralDegrees", 0.0))
        d = Vector((-math.sin(lat), math.cos(lat), 0.0)) * float(step["distance"]) * comp
        for f in range(n + 1):
            self.root[f] = d * clamp((f - t0) / max(t1 - t0, 1e-6), 0.0, 1.0)
        self.root_step = (t0, t1, d)

    # --- ayaklar ---------------------------------------------------------------------------
    def _feet(self):
        """feet anahtarlari: {"at", "L": [sag, ileri, aci, topuk], "R": [...], "liftL": m, "worldL": true}.
        Konum ayagin TOP noktasidir (ball). Konum degisiyorsa ayak havadan gider; yalniz aci/topuk
        degisiyorsa top noktasi uzerinde doner. "world": onceki anahtardan buraya ayak dunyaya kilitlidir
        (oyun govdeyi ilerletirken ayak klip uzayinda geriye kalir)."""
        n = self.n
        self.feet = {}
        keys = sorted(self.spec.get("feet", []), key=lambda k: self.at(k["at"]))
        self.feet_from_donor = not keys and not self.walk
        if self.walk:
            self._walk_feet()
            return
        if self.feet_from_donor:
            return
        plan = {}
        for s in "LR":
            ks = [(self.at(k["at"]), k) for k in keys if s in k]
            lift0 = 0.0
            if self.snap_start and self.snap_start["feet"]:
                p, y, h, lift0 = self.snap_start["feet"][s]
                keep = 0.5 * self.impact if self.impact is not None else 0.12 * n
                ks = [(0.0, {s: [p.x, p.y, y, h]})] + [e for e in ks if e[0] >= keep]
            if self.snap_end and self.snap_end["feet"]:
                p, y, h, _l = self.snap_end["feet"][s]
                last = max(self.end_from() + 1.0, ks[-1][0]) if len(ks) > 1 else 0.96 * n
                last = min(last, n - 1.0)
                ks = [e for e in ks if e[0] < last - 0.5] + [(last, {s: [p.x, p.y, y, h]})]
            vals = []
            for i, (t, k) in enumerate(ks):
                v = list(k[s]) + [0.0] * (4 - len(k[s]))
                if k.get("world" + s) and i > 0:
                    r0, r1 = self._root_at(ks[i - 1][0]), self._root_at(t)
                    pv = vals[-1]
                    v = [pv[0] - (r1.x - r0.x), pv[1] - (r1.y - r0.y), v[2], v[3]]
                vals.append(v)
            plan[s] = (ks, vals, lift0)
        windows = self._step_windows(plan)
        for s in "LR":
            ks, vals, lift0 = plan[s]
            pos = [None] * (n + 1)
            yaw, heel, lift, planted = [0.0] * (n + 1), [0.0] * (n + 1), [0.0] * (n + 1), [True] * (n + 1)
            drag = [False] * (n + 1)
            for f in range(n + 1):
                if f <= ks[0][0] or len(ks) == 1:
                    v = vals[0]
                    pos[f], yaw[f], heel[f] = Vector((v[0], v[1], 0)), v[2], v[3]
                    continue
                if f >= ks[-1][0]:
                    v = vals[-1]
                    pos[f], yaw[f], heel[f] = Vector((v[0], v[1], 0)), v[2], v[3]
                    continue
                i = next(j for j in range(len(ks) - 1) if f <= ks[j + 1][0])
                (t0, _k0), (t1, k1) = ks[i], ks[i + 1]
                a, b = vals[i], vals[i + 1]
                u = (f - t0) / max(t1 - t0, 1e-6)
                dist = math.hypot(b[0] - a[0], b[1] - a[1])
                if dist > 0.01 and not k1.get("world" + s) and not k1.get("drag" + s):
                    # havadaki adim kisadir (0,16-0,22 sn): ayak once yerde bekler, sonra hizla basar
                    w0, w1 = windows[(s, i)]
                    if self.root_step:
                        r0, r = self._root_at(t0), self._root_at(min(float(f), w0))
                        a = [a[0] - (r.x - r0.x), a[1] - (r.y - r0.y), a[2], a[3]]
                    u = clamp((f - w0) / max(w1 - w0, 1e-6), 0.0, 1.0)
                e = u * u * (3 - 2 * u)
                yaw[f] = a[2] + (b[2] - a[2]) * e
                heel[f] = a[3] + (b[3] - a[3]) * e
                if k1.get("world" + s):
                    r0, r = self._root_at(t0), self._root_at(float(f))
                    pos[f] = Vector((a[0] - (r.x - r0.x), a[1] - (r.y - r0.y), 0))
                else:
                    pos[f] = Vector((a[0] + (b[0] - a[0]) * e, a[1] + (b[1] - a[1]) * e, 0))
                    if dist > 0.01 and k1.get("drag" + s):
                        planted[f] = not (0.0 < u < 1.0)      # parmak ucu yerde suruklenir (temas var, kilit yok)
                        drag[f] = 0.0 < u < 1.0
                    elif dist > 0.01:
                        h = float(k1.get("lift" + s, min(0.11, 0.035 + 0.14 * dist)))
                        lift[f] = h * math.sin(math.pi * u) ** 0.8 if 0 < u < 1 else 0.0
                        heel[f] += 24.0 * math.sin(math.pi * u) * (1 - u) * min(1.0, dist / 0.25)
                        planted[f] = not (0.0 < u < 1.0)
            if lift0 > 0.005:
                for f in range(0, 6):
                    lift[f] = max(lift[f], lift0 * (1.0 - smoothstep(0.0, 5.0, f)))
                    planted[f] = False
            self.feet[s] = {"pos": pos, "yaw": yaw, "heel": heel, "lift": lift, "planted": planted, "drag": drag}

    def _step_windows(self, plan):
        """Adimlarin havada kaldigi sureler. Sicrama ("leap") disinda iki ayak ayni anda havada olmaz:
        sonra kalkan ayak, oteki basana kadar bekler; gerekirse onceki adim kisalir (en az 5 kare)."""
        steps = []
        for s, (ks, vals, lift0) in plan.items():
            if lift0 > 0.005:
                steps.append({"key": None, "s": s, "a": 0.0, "b": 6.0, "lo": 0.0, "hi": 6.0})
            for i in range(len(ks) - 1):
                (t0, _k), (t1, k1) = ks[i], ks[i + 1]
                dist = math.hypot(vals[i + 1][0] - vals[i][0], vals[i + 1][1] - vals[i][1])
                if dist > 0.01 and not k1.get("world" + s) and not k1.get("drag" + s):
                    span = min(t1 - t0, (0.15 + 0.12 * min(dist, 0.6)) * self.fps)
                    steps.append({"key": (s, i), "s": s, "a": t1 - span, "b": t1, "lo": t0, "hi": t1})
        if not self.spec.get("leap"):
            least = 5.0 * self.fps / 60.0
            for _pass in range(3):
                steps.sort(key=lambda e: (e["a"], e["b"]))
                for p, q in zip(steps, steps[1:]):
                    if p["s"] == q["s"] or q["a"] >= math.ceil(p["b"]) - 1e-6:
                        continue
                    q["a"] = min(float(math.ceil(p["b"])), q["b"] - least)
                    if q["a"] < math.ceil(p["b"]) and p["key"] is not None:      # sigmiyor: onceki adim erken biter
                        p["b"] = max(p["a"] + least, math.floor(q["a"]))
        return {e["key"]: (e["a"], e["b"]) for e in steps if e["key"] is not None}

    def _root_at(self, t):
        if not self.root_step:
            return Vector((0, 0, 0))
        t0, t1, d = self.root_step
        return d * clamp((t - t0) / max(t1 - t0, 1e-6), 0.0, 1.0)

    # --- cekirdek poz ------------------------------------------------------------------------
    def _core(self):
        rig, sp, n, st = self.rig, self.sp, self.n, self.style
        chain = float(st["chain"]) * self.fps
        self.core = []
        self.heel_auto = {"L": [0.0] * (n + 1), "R": [0.0] * (n + 1)}
        self.hip_drop = [0.0] * (n + 1)
        ident = Quaternion()
        hips_scale = self.spec.get("donor", {}).get("hips", [1, 1, 1]) if self.donor else [1, 1, 1]
        body_w = float(self.spec.get("donor", {}).get("body", 1.0)) if self.donor else 0.0
        rest_hip = Vector(self.spec.get("donor", {}).get("hipsOffset", [0, 0, 0])) if self.donor else Vector((0, 0, 0))
        for f in range(n + 1):
            t = float(f)
            d = self.d_rot[f] if self.donor else {}

            def D(b):
                q = d.get(b)
                return ident.slerp(q, body_w) if (q is not None and body_w < 0.999) else (q or ident)
            breath = float(st["breath"])
            br = math.sin(2 * math.pi * f / n) if (breath and self.loop) else 0.0
            br2 = math.sin(2 * math.pi * f / n - 0.7) if (breath and self.loop) else 0.0
            hip = self.lay("hips", t + 2 * chain)
            if self.donor:
                dh = self.d_hips[f]
                hip = hip + Vector((dh.x * hips_scale[0], dh.y * hips_scale[1], dh.z * hips_scale[2])) + rest_hip
            hip = hip + Vector((0, 0, 0.007 * breath * br))
            dh_rot = layer_rot(sp, self.lay("hipRot", t + 2 * chain)) @ D("Hips").to_matrix()
            chest_l = self.lay("chest", t + chain) + Vector((0, 0, -1.6 * breath * br2))
            # omurga: katman kalcadan gogse artar; kalca katmaninin bir kismi ilk omura tasinir
            hl = self.lay("hipRot", t + 2 * chain)
            rots = {"Hips": dh_rot.to_quaternion()}
            for b, w in (("Spine", 0.34), ("Spine1", 0.70), ("Spine2", 1.0)):
                lv = hl * (1.0 - w) + chest_l * w
                rots[b] = (layer_rot(sp, lv) @ D(b).to_matrix()).to_quaternion()
            head_l = self.lay("head", t)
            look = (sp.yaw(math.radians(head_l.x)) @ sp.tilt(0.0, math.radians(float(st["gazePitch"]) + head_l.y))).to_quaternion()
            gaze = clamp(float(st["gaze"]), 0.0, 1.0)
            chest_dn = rots["Spine2"] @ (D("Spine2").inverted() @ D("Head")) if self.donor else rots["Spine2"].slerp(ident, 0.5)
            hd = _sl(chest_dn, look, gaze)
            rots["Head"] = hd
            rots["Neck"] = _sl(rots["Spine2"], hd, 0.5)
            self.core.append({"hip": hip, "rots": rots})
        self._carry()
        self._bridge_core()
        self._solve_legs()

    def _hips_matrix(self, f, drop=0.0):
        rig = self.rig
        c = self.core[f]
        m = (c["rots"]["Hips"].to_matrix() @ rig.rest_rot[bn("Hips")]).to_4x4()
        m.translation = rig.head("Hips") + self.sp.vec(c["hip"]) - Vector((0, 0, drop))
        return m

    def _foot_target(self, f, s, extra_heel=0.0):
        """(bilek dunya konumu, D_ayak, D_parmak)."""
        rig, sp, sn = self.rig, self.sp, tr.side_name(s)
        ft = self.feet[s]
        yaw = sp.yaw(math.radians(ft["yaw"][f]))
        heel = clamp(ft["heel"][f] + extra_heel, 0.0, HEEL_MAX + 12.0)
        lateral = sp.vec((1, 0, 0))
        pitch = Matrix.Rotation(math.radians(heel), 3, lateral)
        # + aci topugu kaldirir
        if (pitch @ (rig.head(sn + "Foot") - rig.head(sn + "ToeBase"))).z < (rig.head(sn + "Foot") - rig.head(sn + "ToeBase")).z:
            pitch = pitch.transposed()
        d = yaw @ pitch
        ball = sp.point(ft["pos"][f])
        ball.z = rig.head(sn + "ToeBase").z + ft["lift"][f]
        ankle = ball + d @ (rig.head(sn + "Foot") - rig.head(sn + "ToeBase"))
        toe = yaw if ft["lift"][f] < 1e-4 else yaw @ (Matrix.Identity(3).lerp(pitch, min(1.0, ft["lift"][f] / 0.05)))
        return ankle, d, toe

    def _solve_legs(self):
        rig, sp, n = self.rig, self.sp, self.n
        self.leg = {s: rig.chain_rest(tr.side_name(s) + "UpLeg", tr.side_name(s) + "Leg", tr.side_name(s) + "Foot") for s in "RL"}
        if self.feet_from_donor:
            self._donor_contacts()
            return
        heel = {s: [0.0] * (n + 1) for s in "LR"}
        drops = [0.0] * (n + 1)
        for f in range(n + 1):
            m = self._hips_matrix(f)
            for s in "LR":
                sn = tr.side_name(s)
                j = (m @ rig.rel[bn(sn + "UpLeg")]).translation
                lim = (self.leg[s]["l1"] + self.leg[s]["l2"]) * LEG_MAX
                h = 0.0
                while h < HEEL_MAX:
                    a, _d, _t = self._foot_target(f, s, h)
                    if (a - j).length <= lim:
                        break
                    h += 1.0
                heel[s][f] = h
        for s in "LR":
            raw = heel[s]
            heel[s] = smooth_max(raw, 1.6 * self.fps / 60.0, self.loop)
            if self.snap_start:                  # yumusatma zarfi kopru karesini degistirmesin
                heel[s] = [a + (b - a) * smoothstep(0.0, 3.0, f) for f, (a, b) in enumerate(zip(raw, heel[s]))]
        for f in range(n + 1):
            m = self._hips_matrix(f)
            dz = 0.0
            for s in "LR":
                sn = tr.side_name(s)
                j = (m @ rig.rel[bn(sn + "UpLeg")]).translation
                a = self._foot_target(f, s, heel[s][f])[0]
                lim = (self.leg[s]["l1"] + self.leg[s]["l2"]) * LEG_MAX
                hh = math.hypot(j.x - a.x, j.y - a.y)
                dz = max(dz, (j.z - a.z) - math.sqrt(max(lim * lim - hh * hh, 0.0)))
            drops[f] = max(0.0, dz)
        self.hip_drop = smooth_max(drops, 2.0 * self.fps / 60.0, self.loop)
        self.heel_auto = heel
        for f in range(n + 1):
            self.core[f]["feet"] = {s: self._foot_target(f, s, heel[s][f]) for s in "LR"}

    def _gait(self, data, floor):
        """Adimi istenen zemin hizina gore yeniden kurar (sprint). gait: {speed, contact (sn), center, lift}

        Her bacagin zamani AYRI bukulur: donorun basma suresi kisa basmaya sikisir, havadaki salinim uzar. Basmanin
        ortasi yerinde kaldigi icin butun hizlar ayni evrededir ve calisma aninda karistirilabilir."""
        g = self.spec["gait"]
        n, sp = self.n, self.sp
        v0 = self.stride / self.fps
        v1 = float(g["speed"]) / self.fps
        L1 = max(4, int(round(float(g["contact"]) * self.fps)) + 1)
        self.gait_runs = {}
        for s in "LR":
            balls, ds, toes = data[s]
            cont = [balls[f].z - floor < 0.030 and
                    (sp.to_char(balls[(f + 1) % n]).y - sp.to_char(balls[f]).y) < -0.35 * v0 for f in range(n)]
            runs = _runs([f for f in range(n) if cont[f]], n)
            if not runs:
                raise ValueError("gait: donorda temas bulunamadi (%s)" % s)
            r = max(runs, key=len)
            mid = r[0] + (len(r) - 1) * 0.5
            h0, h1, half = (len(r) - 1) * 0.5, (L1 - 1) * 0.5, n * 0.5
            shift = []
            for f in range(n):
                u = (f - mid + half) % n - half
                if abs(u) <= h1:
                    w = u * h0 / h1
                else:
                    w = math.copysign(h0 + (abs(u) - h1) * (half - h0) / (half - h1), u)
                shift.append(w - u)
            shift = [sum(shift[(f + d) % n] * c for d, c in ((-1, .25), (0, .5), (1, .25))) for f in range(n)]

            def samp(a, t):
                t %= n
                i = int(t)
                return a[i], a[(i + 1) % n], t - i
            nb, nd, nt = [], [], []
            for f in range(n):
                t = f + shift[f]
                p, q, w = samp(balls, t)
                nb.append(sp.to_char(p.lerp(q, w)))
                for src, dst in ((ds, nd), (toes, nt)):
                    p, q, w = samp(src, t)
                    dst.append(p.to_quaternion().slerp(q.to_quaternion(), w).to_matrix())
            m_i = int(round(mid)) % n
            y0 = nb[m_i].y
            amp = clamp(v1 * (L1 - 1) / max(v0 * (len(r) - 1), 1e-6), 0.8, float(g.get("ampMax", 1.6)))
            cy, lift = float(g.get("center", -0.10)), float(g.get("lift", 0.0))
            for f in range(n):
                u = abs((f - mid + half) % n - half)
                nb[f].y = cy + (nb[f].y - y0) * amp
                if u > h1:
                    nb[f].z += lift * math.sin(math.pi * clamp((u - h1) / (half - h1), 0, 1)) ** 2
            first = int(round(mid - h1))
            self.gait_runs[s] = [(first + i) % n for i in range(L1)]
            world = [sp.point(p) for p in nb]
            data[s][0][:] = world + [world[0].copy()]
            data[s][1][:] = nd + [nd[0]]
            data[s][2][:] = nt + [nt[0]]
        self.stride = float(g["speed"])

    def _donor_contacts(self):
        """Ayak donordan gelir (kosu, atilma). Kosuda temas evresinde top noktasi sabit hizla geriye gider."""
        rig, sp, n = self.rig, self.sp, self.n
        run = self.spec.get("donor", {}).get("strip") == "linear"
        self.contact = {s: [False] * (n + 1) for s in "LR"}
        data = {}
        for s in "LR":
            sn = tr.side_name(s)
            off = rig.head(sn + "ToeBase") - rig.head(sn + "Foot")
            balls, ds, toes = [], [], []
            for f in range(n + 1):
                D = self.d_rot[f][sn + "Foot"].to_matrix()
                ank = sp.point(self.d_ankle[f][s])
                balls.append(ank + D @ off)
                ds.append(D)
                toes.append(self.d_rot[f].get(sn + "ToeBase", self.d_rot[f][sn + "Foot"]).to_matrix())
            data[s] = [balls, ds, toes]
        floor = min(b.z for s in "LR" for b in data[s][0])
        rest_z = rig.head("LeftToeBase").z
        self.gait_runs = None
        if run and self.spec.get("gait"):
            self._gait(data, floor)
        if run:
            v = self.stride / self.fps        # m / kare, geriye
            spec_speed = self.spec.get("strideSpeed")
            self.contact_info = {}
            for s in "LR":
                balls = data[s][0]
                low = [b.z - floor < 0.030 for b in balls]
                cont = [low[f] and (sp.to_char(balls[(f + 1) % n if f == n else f + 1 if f < n else 1]).y -
                                    sp.to_char(balls[f]).y) < -0.35 * v for f in range(n + 1)]
                idx = [f for f in range(n) if cont[f]]
                runs = _runs(idx, n)
                if not runs and not self.gait_runs:
                    continue
                r = self.gait_runs[s] if self.gait_runs else max(runs, key=len)
                mid = r[len(r) // 2]
                anchor = sp.to_char(balls[mid])
                fixed = [None] * n
                for k, f in enumerate(r):
                    dk = k - len(r) // 2
                    fixed[f] = Vector((anchor.x, anchor.y - v * dk, rest_z))
                # duzeltme: temas disinda yumusak soner
                corr = [None] * n
                # pencerenin bir kare disi: zeminle esit hizda ama yerden kesik
                for f_, dk in ((r[0] - 1, -1 - len(r) // 2), (r[-1] + 1, len(r) - len(r) // 2)):
                    f_ %= n
                    z = max(sp.to_char(balls[f_]).z, rest_z + 0.018)
                    corr[f_] = Vector((anchor.x, anchor.y - v * dk, z)) - sp.to_char(balls[f_])
                for f in r:
                    corr[f] = fixed[f] - sp.to_char(balls[f])
                    self.contact[s][f] = True
                edge = 1
                L = len(r) + 2 * edge
                e0, e1 = (r[0] - edge) % n, (r[-1] + edge) % n
                for f in range(n):
                    if corr[f] is not None:
                        continue
                    da = (f - e1) % n
                    db = (e0 - f) % n
                    w_a = 1 - smoothstep(0, (n - L) * 0.5, da)
                    w_b = 1 - smoothstep(0, (n - L) * 0.5, db)
                    corr[f] = corr_at(corr, e1) * w_a + corr_at(corr, e0) * w_b
                for f in range(n + 1):
                    balls[f] = sp.point(sp.to_char(balls[f]) + corr[f % n])
                self.contact[s][n] = self.contact[s][0]
                self.contact_info[s] = [r[0], r[-1]]
            if spec_speed:
                self.stride_target = spec_speed
        else:
            for s in "LR":
                for f in range(n + 1):
                    data[s][0][f].z = max(data[s][0][f].z, rest_z)
        for f in range(n + 1):
            self.core[f]["feet"] = {}
            for s in "LR":
                sn = tr.side_name(s)
                balls, ds, toes = data[s]
                ank = balls[f] - ds[f] @ (rig.head(sn + "ToeBase") - rig.head(sn + "Foot"))
                self.core[f]["feet"][s] = (ank, ds[f], toes[f])
        # kalca: bacak yetismezse in
        drops = []
        for f in range(n + 1):
            m = self._hips_matrix(f)
            dz = 0.0
            for s in "LR":
                sn = tr.side_name(s)
                j = (m @ rig.rel[bn(sn + "UpLeg")]).translation
                a = self.core[f]["feet"][s][0]
                lim = (self.leg[s]["l1"] + self.leg[s]["l2"]) * 0.997
                hh = math.hypot(j.x - a.x, j.y - a.y)
                dz = max(dz, (j.z - a.z) - math.sqrt(max(lim * lim - hh * hh, 0.0)))
            drops.append(max(0.0, dz))
        self.hip_drop = smooth_max(drops, 2.0 * self.fps / 60.0, self.loop)

    def core_pose(self, f):
        """Kalca + bacaklar + omurga + bas cozulmus Pose."""
        rig, sp = self.rig, self.sp
        pose = tr.Pose(rig)
        pose.set_world("Hips", self._hips_matrix(f, self.hip_drop[f]))
        rots = self.core[f]["rots"]
        for s in "LR":
            sn = tr.side_name(s)
            ankle, d, toe = self.core[f]["feet"][s]
            j = pose.joint(sn + "UpLeg")
            out = 0.20 if s == "R" else -0.20
            if self.feet_from_donor:
                kn = self.d_rot[f][sn + "UpLeg"].to_matrix() @ (rig.head(sn + "Leg") - rig.head(sn + "UpLeg"))
                pole = kn + self.d_rot[f][sn + "UpLeg"].to_matrix() @ sp.vec((0, 0.6, 0))
            else:
                fy = sp.yaw(math.radians(self.feet[s]["yaw"][f]))
                hip_f = rots["Hips"].to_matrix() @ sp.vec((0, 1, 0))
                pole = fy @ sp.vec((out, 1.0, 0.0)) * 0.75 + hip_f * 0.25 + Vector((0, 0, 0.1))
            mid, end, k, _ = tr.two_bone_ik(j, ankle, self.leg[s]["l1"], self.leg[s]["l2"], pole, soft_from=0.994)
            tr.apply_chain(pose, rig, sn + "UpLeg", sn + "Leg", j, mid, end, k, self.leg[s])
            pose.set_rot(sn + "Foot", d @ rig.rest_rot[bn(sn + "Foot")])
            pose.set_rot(sn + "ToeBase", toe @ rig.rest_rot[bn(sn + "ToeBase")])
        for b in ("Spine", "Spine1", "Spine2", "Neck", "Head"):
            pose.set_rot(b, rots[b].to_matrix() @ rig.rest_rot[bn(b)])
        return pose

    def capsules(self, pose):
        rig = self.rig
        hips, sp2 = pose.head("Hips"), pose.head("Spine2")
        top = pose.joint("Neck")
        head = pose.head("Head")
        return [(hips, sp2, 0.135), (sp2, top, 0.12), (head, head + pose.rot("Head") @ Vector((0, 0.16, 0)), 0.10)]

    def leg_capsules(self, pose):
        out = []
        for sn in ("Left", "Right"):
            out.append((pose.head(sn + "UpLeg"), pose.head(sn + "Leg"), 0.085))
            out.append((pose.head(sn + "Leg"), pose.head(sn + "Foot"), 0.06))
        return out

    # --- kollar ---------------------------------------------------------------------------------
    def _base(self, s, f):
        if self.donor and float(self.style["donorArms"]) > 0 and s in self.donor_spec.get("arms", "RL"):
            return self.d_arm[s][int(f)]
        return self._rest_state(s)

    def _rest_state(self, s):
        a = self.arm[s]
        return ArmState(Quaternion(), Quaternion(), a.flex0, 0.0, 0.0, 0.0)

    def uses_donor_arm(self, s):
        return bool(self.donor and float(self.style["donorArms"]) > 0 and s in self.donor_spec.get("arms", "RL"))

    def _arms(self):
        n = self.n
        self.poses = [self.core_pose(f) for f in range(n + 1)]
        self.states = {"R": [None] * (n + 1), "L": [None] * (n + 1)}
        jobs = [("R", self.spec.get("bladeKeys", []), "main")]
        if self.grip == "dual":
            jobs.append(("L", self.spec.get("offKeys", []), "off"))
        elif self.spec.get("offHand"):
            jobs.append(("L", self.spec["offHand"], None))
        done = set()
        for s, keys, role in jobs:
            if keys:
                self._solve_track(s, keys, role)
                done.add(s)
        for s in "RL":
            if s in done:
                continue
            for f in range(n + 1):
                b = self._base(s, f)
                self.states[s][f] = joint_state(b, (Quaternion(), Quaternion()), Vector((0, 0, 0, 0)))
        self._bridge_arms()
        self._floor_guard()
        if self.grip == "twoHand":
            self._left_on_handle()

    def _floor_guard(self):
        """Bicak ucu yere girmesin: ust kol, ucu kaldiracak kadar (zamanda yumusatilmis) dondurulur."""
        n = self.n
        self.floor_lift = {}
        for s, role in (("R", "main"), ("L", "off")):
            part = self.parts.get(role) if self.parts else None
            if part is None or (role == "off" and self.grip != "dual"):
                continue
            arm = self.arm[s]
            need = []
            for f in range(n + 1):
                chest = self.core[f]["rots"]["Spine2"].to_matrix()
                k = arm.fk(chest, self.poses[f].head("Spine2"), self.states[s][f])
                tip = k["grip"] + k["z"] * part["length"]
                lever = math.hypot(tip.x - k["sh"].x, tip.y - k["sh"].y)
                need.append(math.degrees(math.atan2(max(0.0, FLOOR_CLEAR - tip.z), max(lever, 0.25))) * 1.15)
            env = smooth_max(need, 2.5 * self.fps / 60.0, self.loop)
            if self.snap_start:
                env = [v * smoothstep(0.0, 3.0, f) for f, v in enumerate(env)]
            if self.snap_end:
                env = [v * smoothstep(0.0, 4.0, n - f) for f, v in enumerate(env)]
            self.floor_lift[s] = max(env)
            if max(env) < 1e-3:
                continue
            for f in range(n + 1):
                if env[f] < 1e-3:
                    continue
                chest = self.core[f]["rots"]["Spine2"].to_matrix()
                for _it in range(3):
                    st = self.states[s][f]
                    k = arm.fk(chest, self.poses[f].head("Spine2"), st)
                    tip = k["grip"] + k["z"] * part["length"]
                    v = tip - k["sh"]
                    v.z = 0.0
                    if v.length < 0.05 or (_it > 0 and tip.z >= FLOOR_CLEAR):
                        break
                    ax = v.normalized().cross(Vector((0, 0, 1)))
                    ang = env[f] if _it == 0 else math.degrees(math.atan2(FLOOR_CLEAR - tip.z, max(v.length, 0.25))) * 1.1
                    st = st.copy()
                    st.sh = (chest.transposed() @ Matrix.Rotation(math.radians(ang), 3, ax) @ chest).to_quaternion() @ st.sh
                    self.states[s][f] = st

    def _edge_dir(self, keys, i):
        """Kesis yonu: komsu anahtarlarin bicak yonlerinden."""
        def dd(k):
            return self.sp.direction(k.get("az", 0.0), k.get("el", 0.0))
        a = dd(keys[max(i - 1, 0)])
        b = dd(keys[min(i + 1, len(keys) - 1)])
        z = dd(keys[i])
        v = perp(b - a, z)
        return v.normalized() if v.length > 0.05 else None

    def _solve_track(self, s, keys, role):
        n, arm, sp = self.n, self.arm[s], self.sp
        keys = sorted(keys, key=lambda k: self.at(k["at"]))
        if self.loop and len(keys) > 1 and abs(self.at(keys[-1]["at"]) - n) < 1e-6:
            keys = keys[:-1]
        part = self.parts.get(role) if (role and self.parts) else None
        two = self.grip == "twoHand" and s == "R"
        donor_arm = self.uses_donor_arm(s)
        cands = []
        for i, k in enumerate(keys):
            f = int(clamp(round(self.at(k["at"])), 0, n))
            pose = self.poses[f]
            chest = self.core[f]["rots"]["Spine2"].to_matrix()
            ch = pose.head("Spine2")
            base = self._base(s, f)
            if k.get("free"):
                cands.append([(0.0, joint_state(base, (Quaternion(), Quaternion()), Vector((0, 0, 0, 0))))])
                continue
            frame_rel = k.get("space") == "chest"
            z_t = sp.direction(k["az"], k["el"]) if "az" in k else None
            g_t = sp.point(k["grip"]) if "grip" in k else None
            if frame_rel:
                o = ch
                if g_t is not None:
                    g_t = o + chest @ (g_t - (self.rig.head("Spine2")))
                if z_t is not None:
                    z_t = chest @ z_t
            else:
                # tutus noktasi kalca ile birlikte tasinir ("follow" 0..1): pozlar govdeye gore yazilabilir
                fol = float(k.get("follow", self.style.get("gripFollow", 0.0)))
                if g_t is not None and fol > 0:
                    g_t = g_t + sp.vec(self.core[f]["hip"]) * fol
            face = None
            if "face" in k and self.shield and s == "L":
                # kalkan on kol kemigine baglidir: yuzu istenen yone, ustu yukari
                face = (sp.direction(*k["face"]), Vector(self.shield["out"]), Vector(self.shield["up"]), float(k.get("wf", 1.0)))
            edge = self._edge_dir(keys, i) if z_t is not None else None
            ew = float(k.get("edge", 1.0 if k.get("at") == "impact" else 0.0))
            wp = float(k.get("wp", 1.0))
            wz = float(k.get("wz", 1.0))
            caps = self.capsules(pose)
            legs = self.leg_capsules(pose)
            lim_caps = [caps[0], caps[1]]
            seeds = [base] if donor_arm else []
            if not donor_arm or k.get("reseed"):
                seeds += seeds_for(arm)
            sols = []
            allow_flip = str(self.style.get("edge", "auto")) != "x"
            signs = (1.0, -1.0) if (ew > 0 and edge is not None and allow_flip and not donor_arm) else (1.0,)
            jobs = []
            for sign in signs:
                for sd in seeds:
                    pr = ArmProblem(arm, chest, ch, base, sd, lim_caps, float(self.style["refWeight"]) if donor_arm else 0.0)
                    lp = None
                    if two:
                        lp = ArmProblem(self.arm["L"], chest, ch, self._rest_state("L"), LEFT_SEED(self.arm["L"]), lim_caps)

                    def fun(x, pr=pr, lp=lp, sign=sign):
                        st = pr.state(x[:9])
                        kf = arm.fk(chest, ch, st)
                        r = pr.limits(x[:9], st, kf)
                        if g_t is not None:
                            e = (kf["grip"] - g_t) * (wp / 0.02)
                            r += [e.x, e.y, e.z]
                        if z_t is not None:
                            e = (kf["z"] - z_t) * (wz / 0.010)
                            r += [e.x, e.y, e.z]
                        if edge is not None and ew > 0:
                            e = kf["x"] - edge * sign
                            m = max(0.0, e.length - 0.45)
                            r.append(m * ew / 0.18)
                        if face is not None:
                            fr_ = kf["df"] @ rot(arm.y2, st.pron * FORE_SHARE)
                            e = (fr_ @ face[1] - face[0]) * (face[3] / 0.25)
                            r += [e.x, e.y, e.z, (1.0 - (fr_ @ face[2]).z) * face[3] / 0.25]
                        if part is not None:
                            a0 = kf["grip"] + kf["z"] * 0.10
                            a1 = kf["grip"] + kf["z"] * part["length"]
                            r.append(max(0.0, 0.05 - a1.z) / 0.015)
                            for (ca, cb, rad) in caps + legs:
                                r.append(max(0.0, rad + 0.035 - seg_dist(a0, a1, ca, cb)) / 0.02)
                        if lp is not None:
                            stl = lp.state(x[9:])
                            kl = self.arm["L"].fk(chest, ch, stl)
                            r += lp.limits(x[9:], stl, kl)
                            g2 = self._off_point(kf)
                            e = (kl["grip"] - g2) / 0.02
                            ez = (kl["z"] - kf["z"]) / 0.16
                            r += [e.x, e.y, e.z, ez.x, ez.y, ez.z]
                        return r
                    x0 = pr.x0() + (lp.x0() if lp else [])
                    # kaba tur: butun tohumlar birkac adim; ince tur yalniz en iyilerde
                    x, c = levenberg(fun, x0, 5 if len(seeds) > 4 else 26)
                    jobs.append((c, len(jobs), x, fun, pr))
            jobs.sort(key=lambda e: e[:2])
            for c, _i, x, fun, pr in (jobs[:9] if len(jobs) > 8 else []):
                x, c = levenberg(fun, x, 24)
                sols.append((c, pr.state(x[:9])))
            if not sols:
                sols = [(c, pr.state(x[:9])) for c, _i, x, _f, pr in jobs]
            sols.sort(key=lambda e: e[0])
            uniq = []
            for c, st in sols:
                if c > sols[0][0] + 25 and uniq:
                    break
                if all(state_dist(st, u) > 0.35 for _c, u in uniq):
                    uniq.append((c, st))
                if len(uniq) >= 6:
                    break
            cands.append(uniq)
        # anahtarlar arasi dal secimi (dinamik programlama): kucuk eklem yolu
        m = len(keys)
        cost = [[c for c, _ in cands[0]]]
        back = [[0] * len(cands[0])]
        for i in range(1, m):
            row, bk = [], []
            for c, st in cands[i]:
                opts = [cost[-1][j] + 1.6 * state_dist(cands[i - 1][j][1], st) ** 2 for j in range(len(cands[i - 1]))]
                j = int(np.argmin(opts))
                row.append(opts[j] + c)
                bk.append(j)
            cost.append(row)
            back.append(bk)
        j = int(np.argmin(cost[-1]))
        pick = [0] * m
        for i in range(m - 1, -1, -1):
            pick[i] = j
            j = back[i][j]
        chosen = [cands[i][pick[i]][1] for i in range(m)]
        # sapma egrileri (donor varsa donorden, yoksa dinlenmeden)
        qc, qs, sc = [], [], []
        for i, k in enumerate(keys):
            t = float(int(clamp(round(self.at(k["at"])), 0, n)))
            b = self._base(s, t)
            fl = self.flow_of(k, i, m)
            c = chosen[i]
            qc.append((t, c.clav @ b.clav.inverted(), fl))
            qs.append((t, c.sh @ b.sh.inverted(), fl))
            sc.append((t, c.scalars() - b.scalars(), fl))
        cc, cs, cv = self.curve(qc), self.curve(qs), self.curve(sc)
        lag = float(self.style["armLag"]) * self.fps
        for f in range(n + 1):
            w = 1.0
            if self.impact is not None:
                w = smoothstep(0.0, 5.0 * self.fps / 60.0, abs(f - self.impact)) * smoothstep(0, 4, f) * smoothstep(0, 4, n - f)
            elif not self.loop:
                w = smoothstep(0, 4, f) * smoothstep(0, 4, n - f)
            w = 0.0 if donor_arm else w
            t0, t1 = f + lag * w, f - lag * w
            s0, s1 = cv(float(f)), cv(t1)
            sv = Vector((s0[0], s1[1], s1[2], s1[3]))
            self.states[s][f] = joint_state(self._base(s, f), (cc(t0), cs(t0)), sv)
        for i, k in enumerate(keys):
            f = int(clamp(round(self.at(k["at"])), 0, n))
            st = self.states[s][f]
            kf = arm.fk(self.core[f]["rots"]["Spine2"].to_matrix(), self.poses[f].head("Spine2"), st)
            az, el = sp.az_el(kf["z"])
            g = sp.to_char(kf["grip"])
            rep = {"side": s, "at": k["at"], "frame": f, "cost": round(cands[i][pick[i]][0], 2),
                   "az": round(az, 1), "el": round(el, 1), "grip": [round(v, 3) for v in g],
                   "flex": round(st.flex, 1), "pron": round(st.pron, 1), "dev": round(st.dev, 1), "wf": round(st.wf, 1),
                   "humeral": round(arm.humeral(st)[1], 1), "branches": len(cands[i])}
            if "grip" in k and not k.get("free") and k.get("space") != "chest":
                tgt = Vector(k["grip"]) + self.core[f]["hip"] * float(k.get("follow", self.style.get("gripFollow", 0.0)))
                rep["gripMiss"] = round((g - tgt).length, 3)
            self.key_report.append(rep)

    def _left_on_handle(self):
        """Iki elli tutus: sol el her karede kabzadaki ikinci noktaya; onceki kareden surekli cozum."""
        n, arm = self.n, self.arm["L"]
        start = self.impact if self.impact is not None else 0
        sol = [None] * (n + 1)

        T, fe = self.bridge_len(), self.end_from()
        snap_a = self.snap_start["arms"]["L"] if self.snap_start else None
        snap_b = self.snap_end["arms"]["L"] if self.snap_end else None
        if snap_a is not None:
            start = 0                            # zincir: onceki klibin kol cozumunden ileri dogru

        def anchors(f):
            out = []
            if snap_a is not None:
                out.append((snap_a, 6.0 * (1.0 - smoothstep(0.0, T, f))))
            if snap_b is not None:
                out.append((snap_b, 6.0 * smoothstep(fe, float(n), f)))
            return [(a, w) for a, w in out if w > 1e-3]

        def solve(f, seed, prev, iters=14):
            refs = anchors(f)
            chest = self.core[f]["rots"]["Spine2"].to_matrix()
            ch = self.poses[f].head("Spine2")
            kr = self.arm["R"].fk(chest, ch, self.states["R"][f])
            g2 = self._off_point(kr)
            caps = self.capsules(self.poses[f])[:2]
            pr = ArmProblem(arm, chest, ch, self._rest_state("L"), seed, caps)

            def fun(x):
                st = pr.state(x)
                k = arm.fk(chest, ch, st)
                r = pr.limits(x, st, k)
                e = (k["grip"] - g2) / 0.0015
                ez = (k["z"] - kr["z"]) / 0.14
                r += [e.x, e.y, e.z, ez.x, ez.y, ez.z]
                for ref, w in refs:
                    q = qlog(st.sh @ ref.sh.inverted())
                    qk = qlog(st.clav @ ref.clav.inverted())
                    r += [q.x * w, q.y * w, q.z * w, qk.x * w, qk.y * w, qk.z * w, (st.flex - ref.flex) * w / 60,
                          (st.pron - ref.pron) * w / 45, (st.dev - ref.dev) * w / 35, (st.wf - ref.wf) * w / 35]
                if prev is not None:
                    q = qlog(st.sh @ prev.sh.inverted())
                    qk = qlog(st.clav @ prev.clav.inverted())
                    w = 2.2
                    r += [q.x * w, q.y * w, q.z * w, qk.x * 3 * w, qk.y * 3 * w, qk.z * 3 * w,
                          (st.flex - prev.flex) * w / 120, (st.pron - prev.pron) * w / 45,
                          (st.dev - prev.dev) * w / 35, (st.wf - prev.wf) * w / 35]
                return r
            x0 = pr.x0()
            if prev is not None:
                # kopru acisi tabandan olculur: onceki karenin koprusune yakin basla
                qk = qlog(prev.clav)
                x0[0] = math.degrees(qk.dot(arm.ax_elev)) / pr.U
                x0[1] = math.degrees(qk.dot(arm.ax_prot)) / pr.U
            x, c = levenberg(fun, x0, iters)
            return c, pr.state(x)
        best = None
        for sd in ([snap_a] if snap_a is not None else [LEFT_SEED(arm)] + seeds_for(arm)):
            c, st = solve(start, sd, sd if snap_a is not None else None, 30)
            if best is None or c < best[0]:
                best = (c, st)
        sol[start] = best[1]
        for f in range(start + 1, n + 1):
            sol[f] = solve(f, sol[f - 1], sol[f - 1])[1]
        for f in range(start - 1, -1, -1):
            sol[f] = solve(f, sol[f + 1], sol[f + 1])[1]
        if self.loop:
            # dongu dikisi: ikinci tur, ilk karenin son kareden baslatilmasiyla
            for f in range(0, n + 1):
                sol[f] = solve(f, sol[f - 1] if f else sol[n], sol[f - 1] if f else sol[n])[1]
            sol[0] = sol[n]
        self.states["L"] = sol

    def cached_frames(self):
        if self._frames is None:
            self._frames = self.frames()
        return self._frames

    # --- sonuc --------------------------------------------------------------------------------------
    def frames(self):
        rig = self.rig
        out = []
        for f in range(self.n + 1):
            pose = self.core_pose(f)
            chest = self.core[f]["rots"]["Spine2"].to_matrix()
            for s in "RL":
                a, st = self.arm[s], self.states[s][f]
                k = a.fk(chest, pose.head("Spine2"), st)
                sn = a.sn
                pose.set_rot(sn + "Shoulder", k["dc"] @ rig.rest_rot[bn(sn + "Shoulder")])
                pose.set_rot(sn + "Arm", k["du"] @ rig.rest_rot[bn(sn + "Arm")])
                pose.set_rot(sn + "ForeArm", k["df"] @ rot(a.y2, st.pron * FORE_SHARE) @ rig.rest_rot[bn(sn + "ForeArm")])
                pose.set_rot(sn + "Hand", k["dh"] @ rig.rest_rot[bn(sn + "Hand")])
            pose.fill(self.static)
            out.append(pose.basis)
        if self.loop:
            out[-1] = out[0]
        return out


def limit_vec(v, m):
    return v * (m / v.length) if v.length > m else v


def decay(f, T, fps):
    """Hiz koruyan sonme: (konum katsayisi, hiz katsayisi [sn]). f=0'da (1, 0), f>=T'de (0, 0); uclarda egim surekli."""
    if f >= T:
        return 0.0, 0.0
    u = f / T
    return 1 - 3 * u * u + 2 * u ** 3, (u - 2 * u * u + u ** 3) * T / fps


def LEFT_SEED(arm):
    v = (arm.outv * 0.15 + arm.fwd * 0.75 + arm.up * -0.6).normalized()
    return ArmState(Quaternion(), arm.y1.rotation_difference(v), 80.0, 10.0, 8.0, 0.0)


def state_dist(a, b):
    q = qlog(a.sh @ b.sh.inverted()).length
    return math.sqrt(q * q + ((a.flex - b.flex) / 90) ** 2 + ((a.pron - b.pron) / 60) ** 2 +
                     ((a.dev - b.dev) / 60) ** 2 + ((a.wf - b.wf) / 60) ** 2)


def corr_at(corr, f):
    return corr[f]


def _runs(idx, n):
    """Dairesel ardisik kare gruplari."""
    if not idx:
        return []
    out, cur = [], [idx[0]]
    for a in idx[1:]:
        if a == cur[-1] + 1:
            cur.append(a)
        else:
            out.append(cur)
            cur = [a]
    out.append(cur)
    if len(out) > 1 and out[0][0] == 0 and out[-1][-1] == n - 1:
        out[0] = out.pop() + out[0]
    return out


def smooth_max(v, sigma, loop=False):
    """Ust zarfi koruyan yumusatma: sonuc hicbir karede girdinin altina inmez."""
    n = len(v)
    if max(v) <= 1e-9:
        return list(v)
    rad = max(1, int(math.ceil(sigma * 2)))

    def at(i):
        return v[i % (n - 1)] if loop else v[clamp(i, 0, n - 1)]
    env = [max(at(i + k) for k in range(-rad, rad + 1)) for i in range(n)]

    def ea(i):
        return env[i % (n - 1)] if loop else env[clamp(i, 0, n - 1)]
    w = [1.0 - abs(k) / (rad + 1.0) for k in range(-rad, rad + 1)]
    tot = sum(w)
    return [max(v[i], sum(ea(i + k) * w[k + rad] for k in range(-rad, rad + 1)) / tot) for i in range(n)]


def _monotone(ks, n):
    """(t, deger) anahtarlarindan monoton kubik (Fritsch-Carlson) zaman bukme."""
    ks = sorted(ks)
    t = [k[0] for k in ks]
    v = [k[1] for k in ks]
    m = len(t)
    d = [(v[i + 1] - v[i]) / max(t[i + 1] - t[i], 1e-6) for i in range(m - 1)]
    s = [d[0]] + [0.0 if d[i - 1] * d[i] <= 0 else 2 * d[i - 1] * d[i] / (d[i - 1] + d[i]) for i in range(1, m - 1)] + [d[-1]]
    out = []
    for f in range(n + 1):
        if f <= t[0]:
            out.append(v[0])
            continue
        if f >= t[-1]:
            out.append(v[-1])
            continue
        i = next(j for j in range(m - 1) if f <= t[j + 1])
        h = t[i + 1] - t[i]
        u = (f - t[i]) / h
        u2, u3 = u * u, u * u * u
        out.append(v[i] * (2 * u3 - 3 * u2 + 1) + s[i] * h * (u3 - 2 * u2 + u) +
                   v[i + 1] * (-2 * u3 + 3 * u2) + s[i + 1] * h * (u3 - u2))
    return out


def mirror_pose(rots, hips, ankle):
    """Donoru karakterin orta duzlemine gore aynalar (solak hareket -> sag elli)."""
    def mq(q):
        return Quaternion((q.w, q.x, -q.y, -q.z))
    out = {}
    for b, q in rots.items():
        o = b.replace("Left", "#").replace("Right", "Left").replace("#", "Right")
        out[o] = mq(q)
    return out, Vector((-hips.x, hips.y, hips.z)), {
        "L": Vector((-ankle["R"].x, ankle["R"].y, ankle["R"].z)), "R": Vector((-ankle["L"].x, ankle["L"].y, ankle["L"].z))}
