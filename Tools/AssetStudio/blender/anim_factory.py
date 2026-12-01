"""TempoBlade Asset Studio - Animation Factory ("once bicak").

Hamle tarifi (tb.move/1) -> FBX klip + <klip>.move.json (tb.move.manifest/1) + onizleme.
Animator govdeyi degil BICAGI canlandirir: tarif silahin uzaydaki yolunu ve mekanik
zamanlamayi verir; eller, kollar, omurga, kalca ve ayaklar bu yoldan cozulur.

Cagri (hero_esik.blend ACIK olarak; dosya ASLA kaydedilmez):
  blender -b --factory-startup ArtSource/Hero/hero_esik.blend --python anim_factory.py --
      --spec <tarif.json> --weapons-dir <.../work/weapons> --out-dir <.../Animations/Hero>
      --preview-dir <.../onizleme/hamleler/<klip>> [--no-preview] [--no-verify] [--debug-dir <klasor>]
      [--grip-preview] [--preview-weapon <silahId>] [--no-export] [--extra-frames 3,7]
Yalniz tutus yakin cekimi (dinlenme pozu, kollar onde):
  blender -b --factory-startup ArtSource/Hero/hero_esik.blend --python anim_factory.py --
      --grip-check --weapon-id <silahId> --weapons-dir <...> --preview-dir <klasor>
Son satir: TB_RESULT {json}
"""
import argparse
import json
import math
import os
import sys
import traceback

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import tb_common as tb  # noqa: E402
import tb_rig as tr     # noqa: E402
from tb_rig import bn, clamp, perp, smoothstep, soft_clamp  # noqa: E402

REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
HERO_FBX = os.path.join(REPO, "Assets", "_Project", "Art", "Models", "Hero", "Hero.fbx")
STUDIO_WORK = os.environ.get("TB_STUDIO_WORK", "D:/TempoBladeStudio")

# Kabul esikleri (SOZLESMELER bolum 4; studio.py MOVE_LIMITS ile ayni sayilar)
LIMIT_AZIMUTH = 12.0
LIMIT_SWEEP_RATIO = 0.70          # yatay hareket: etkin evrede supurme > arcDegrees * 0.70
LIMIT_ELEVATION_SWING = 70.0      # dikey hareket: kurulum sonu -> etkin evre sonu yukselis degisimi (derece)
LIMIT_IMPACT_LEVEL = 20.0         # dikey hareket: darbe karesinde bicak yataya +-20 derece
LIMIT_THRUST_ADVANCE = 0.25       # saplama: etkin evrede tutus noktasi ileri (m)
LIMIT_PEAK_FRAMES = 2
LIMIT_FOOT_SLIDE = 0.01
LIMIT_GRIP = 0.02
LIMIT_WRIST_WARN = 45.0           # bilek bukulmesi: ustu uyari
LIMIT_WRIST_FAIL = 60.0           # ustu basarisiz

MOTION_CLASS = {
    "SlashRightToLeft": "horizontal", "SlashLeftToRight": "horizontal", "Spin": "horizontal",
    "Overhead": "vertical", "Slam": "vertical", "Rising": "vertical",
    "Thrust": "thrust", "Lunge": "thrust",
}

DEFAULT_STYLE = {
    "anticipation": 0.6, "snap": 0.8, "overshoot": 0.15, "settle": 0.5, "stop": "soft",
    # istege bagli govde karakteri (sozlesme alanlarinin yaninda):
    "twist": 1.0, "lean": 1.0, "hips": 1.0, "crouch": 0.03, "bodyLead": 0.0,
    "lockFrames": 2.0, "edge": "auto", "edgeLimit": 80.0, "offhand": "guard", "stepVisual": 0.6,
    # bilek (anatomik tutus): kurulumda basparmak tarafina kurulur, darbede serce tarafina acilir
    "wristCock": 18.0, "wristSnap": 26.0, "wristRest": 6.0,
    # tarifteki grip bir hedeftir: kol rahat etmiyorsa bu yaricap icinde kaydirilir (m)
    "gripSlack": 0.12,
    # agirlik aktarimi (darbede on ayaga) ve bos elin dengeye katilimi (1 = varsayilan, 0 = kapali)
    "weight": 1.0, "balance": 1.0,
    # toparlanma: "fk" = silah kollari poz-poz doner (varsayilan), "ik" = bicak yolu sonuna kadar izlenir.
    # recoveryFrom ("recovery:0.3" gibi) FK'nin basladigi ani ezer; edgeUntil kesis penceresini erken kapatir.
    "recovery": "fk",
}

DEFAULT_STANCE = {"footL": [-0.20, 0.15, -12.0], "footR": [0.21, -0.13, 32.0]}


# =============================================================================
# Zaman cizelgesi
# =============================================================================

class Timeline:
    """Evre sinirlari kareye yuvarlanir; darbe ani tam bir karedir."""

    def __init__(self, timing):
        self.fps = int(timing.get("fps", 30))
        self.fw = max(1, int(round(timing["windup"] * self.fps)))
        self.fa = self.fw + max(1, int(round(timing["active"] * self.fps)))
        self.n = self.fa + max(1, int(round(timing["recovery"] * self.fps)))

    def at(self, text):
        text = str(text).strip()
        if text == "start":
            return 0.0
        if text == "end":
            return float(self.n)
        if text == "impact":
            return float(self.fw)
        phase, _, frac = text.partition(":")
        x = float(frac)
        if phase == "windup":
            return x * self.fw
        if phase == "active":
            return self.fw + x * (self.fa - self.fw)
        if phase == "recovery":
            return self.fa + x * (self.n - self.fa)
        raise ValueError("Bilinmeyen 'at': %s" % text)

    def phase(self, f):
        return "windup" if f < self.fw else ("active" if f <= self.fa else "recovery")


def gauss_smooth(values, sigma):
    """Skaler ya da Vector dizisini zaman icinde yumusatir (uclar sabit tutulur)."""
    if sigma <= 1e-6 or len(values) < 3:
        return list(values)
    rad = max(1, int(math.ceil(sigma * 2.5)))
    w = [math.exp(-0.5 * (k / sigma) ** 2) for k in range(-rad, rad + 1)]
    n = len(values)
    out = []
    for i in range(n):
        acc, tot = values[i] * 0.0, 0.0
        for j, wk in zip(range(i - rad, i + rad + 1), w):
            j = clamp(j, 0, n - 1)
            acc = acc + values[j] * wk
            tot += wk
        out.append(acc / tot)
    out[0], out[-1] = values[0], values[-1]
    return out


def keyed_curve(pairs, n, default=None):
    """(kare, deger) anahtarlarindan kare basina deger (anahtarlar arasi yumusak gecis)."""
    if not pairs:
        return None
    pairs = sorted(pairs, key=lambda p: p[0])
    out = []
    for f in range(n + 1):
        if f <= pairs[0][0]:
            out.append(pairs[0][1])
        elif f >= pairs[-1][0]:
            out.append(pairs[-1][1])
        else:
            for (t0, v0), (t1, v1) in zip(pairs, pairs[1:]):
                if t0 <= f <= t1:
                    u = smoothstep(t0, t1, f)
                    out.append(v0 * (1 - u) + v1 * u)
                    break
    return out


# =============================================================================
# Bicak yolu
# =============================================================================

def vslerp(a, b, t):
    """Birim vektorler arasi kuresel ara deger; t [0,1] disina tasabilir."""
    d = clamp(a.dot(b), -1.0, 1.0)
    ang = math.acos(d)
    if ang < 1e-6:
        return a.copy()
    axis = a.cross(b)
    if axis.length < 1e-6:
        axis = tr.any_perp(a)
    return (tr.rot_axis(axis.normalized(), ang * t) @ a).normalized()


def vlerp(a, b, t):
    return a + (b - a) * t


def catmull(p0, p1, p2, p3, t, mix):
    """Barry-Goldman piramidi: 'mix' lerp ise Catmull-Rom, vslerp ise kuresel karsiligi."""
    a1 = mix(p0, p1, t + 1.0)
    a2 = mix(p1, p2, t)
    a3 = mix(p2, p3, t - 1.0)
    b1 = mix(a1, a2, (t + 1.0) * 0.5)
    b2 = mix(a2, a3, t * 0.5)
    return mix(b1, b2, t)


def hermite01(u, m0, m1):
    """0'dan 1'e monoton kubik; uc egimleri m0, m1 (1 = dogrusal hiz)."""
    m0, m1 = max(m0, 0.0), max(m1, 0.0)
    mag = math.hypot(m0, m1)
    if mag > 3.0:
        m0, m1 = m0 * 3.0 / mag, m1 * 3.0 / mag
    u2, u3 = u * u, u * u * u
    return (u3 - 2 * u2 + u) * m0 + (-2 * u3 + 3 * u2) + (u3 - u2) * m1


class BladeTrack:
    """Tarifteki bladeKeys'ten kare basina silah cercevesi (dunya) uretir."""

    def __init__(self, keys, tl, style, space, label="main"):
        self.tl, self.style, self.sp, self.label = tl, style, space, label
        self.warnings = []
        ks = sorted(({"t": tl.at(k["at"]), "k": k} for k in keys), key=lambda e: e["t"])
        if not ks:
            raise ValueError("bladeKeys bos (%s)" % label)
        if ks[0]["t"] > 1e-6:
            ks.insert(0, {"t": 0.0, "k": dict(ks[0]["k"])})
        if ks[-1]["t"] < tl.n - 1e-6:
            ks.append({"t": float(tl.n), "k": dict(ks[-1]["k"])})
        self.times = [e["t"] for e in ks]
        self.keys = [e["k"] for e in ks]
        self.P = [space.point(k["grip"]) for k in self.keys]
        self.D = [space.direction(k.get("az", 0.0), k.get("el", 0.0)) for k in self.keys]
        n = len(ks)
        self.ii = next((i for i, t in enumerate(self.times) if abs(t - tl.fw) < 1e-6), None)
        if self.ii is None or self.ii == 0 or self.ii == n - 1:
            raise ValueError("Tarifte darbe ('impact') anahtari yok ya da ucta (%s)" % label)
        self.ie = self.ii + 1
        self.hard = str(style.get("stop", "soft")) == "hard"
        for i in range(n - 1):
            ang = math.degrees(tr.angle_between(self.D[i], self.D[i + 1]))
            if ang > 150.0:
                self.warnings.append("%s: anahtar %d-%d arasi yon farki %.0f derece; ara anahtar ekle" % (label, i, i + 1, ang))
        self._velocities()
        self._sample()
        self._overshoot()
        self._roll()

    # --- zamanlama -----------------------------------------------------------
    def _velocities(self):
        st, t, n = self.style, self.times, len(self.times)
        v = [0.0] * n
        for i in range(1, n - 1):
            v[i] = 2.0 / (t[i + 1] - t[i - 1])
        for i, k in enumerate(self.keys):
            ease = k.get("ease")
            if ease == "hold":
                v[i] = 0.0
            elif ease == "pass":
                v[i] = 2.0 / (t[min(i + 1, n - 1)] - t[max(i - 1, 0)])
        ii, ie = self.ii, self.ie
        if ii - 1 > 0 and self.keys[ii - 1].get("ease") != "pass":
            v[ii - 1] *= (1.0 - clamp(st["anticipation"], 0.0, 1.0))
        v[ii] = (1.0 + 2.0 * clamp(st["snap"], 0.0, 1.0)) / (t[ii] - t[ii - 1])
        if ie < n - 1:
            v[ie] = 0.0 if (self.hard or st["overshoot"] > 0.0) else v[ie] * (1.0 - 0.7 * clamp(st["settle"], 0.0, 1.0))
        for i in range(ie + 1, n - 1):
            if self.keys[i].get("ease") is None:
                v[i] *= (1.0 - 0.5 * clamp(st["settle"], 0.0, 1.0))
        self.v = v

    def _warp(self, i, u):
        dt = self.times[i + 1] - self.times[i]
        if i == self.ii and self.hard:
            lock = clamp(float(self.style.get("lockFrames", 2.0)), 0.5, dt)
            return min(1.0, u * dt / lock)       # sabit hizla gelir, ANIDEN durur
        return hermite01(u, self.v[i] * dt, self.v[i + 1] * dt)

    def eval(self, time):
        t = self.times
        time = clamp(time, 0.0, t[-1])
        i = len(t) - 2
        for j in range(len(t) - 1):
            if time <= t[j + 1]:
                i = j
                break
        u = (time - t[i]) / (t[i + 1] - t[i])
        s = self._warp(i, u)
        i0 = i - 1 if (i > 0 and self.v[i] > 0.0) else i
        i3 = i + 2 if (i + 2 < len(t) and self.v[i + 1] > 0.0) else i + 1
        pos = catmull(self.P[i0], self.P[i], self.P[i + 1], self.P[i3], s, vlerp)
        dire = catmull(self.D[i0], self.D[i], self.D[i + 1], self.D[i3], s, vslerp)
        return pos, dire.normalized()

    def _sample(self):
        self.pos, self.dir = [], []
        for f in range(self.tl.n + 1):
            p, d = self.eval(float(f))
            self.pos.append(p)
            self.dir.append(d)
        self.shift = [Vector((0, 0, 0)) for _ in range(self.tl.n + 1)]   # cozucunun tutus kaydirmasi (gripSlack)

    # --- tasma (overshoot) ----------------------------------------------------
    def _overshoot(self):
        amount = float(self.style.get("overshoot", 0.0))
        if self.hard or amount <= 1e-4:
            return
        te, n = self.times[self.ie], self.tl.n
        d0 = self.eval(self.times[self.ii] - 0.5)[1]
        d1 = self.eval(self.times[self.ii] + 0.5)[1]
        axis = d0.cross(d1)
        if axis.length < 1e-6:
            return
        axis.normalize()
        sweep = tr.angle_between(self.D[self.ii], self.D[self.ie])
        amp = amount * 0.45 * sweep
        pv = self.eval(te)[0] - self.eval(te - 0.75)[0]
        pv = pv.normalized() if pv.length > 1e-6 else Vector((0, 0, 0))
        start, peak = te - 1.5, 3.0
        for f in range(n + 1):
            tau = f - start
            if tau <= 0:
                continue
            g = (tau / peak) * math.exp(1.0 - tau / peak) * (1.0 - smoothstep(0.45, 1.0, tau / max(n - start, 1e-6)))
            self.dir[f] = (tr.rot_axis(axis, amp * g) @ self.dir[f]).normalized()
            self.pos[f] = self.pos[f] + pv * (amount * 0.12 * g)

    # --- kenar yonu (roll) ------------------------------------------------------
    def ref_edge(self, z):
        """Roll = 0 referansi: keskin kenar ileri-asagiya bakar."""
        r = self.sp.vec((0.0, 0.6, -0.8))
        x = perp(r, z)
        if x.length < 0.15:
            x = perp(self.sp.vec((0.0, 1.0, 0.0)), z)
        return x.normalized()

    def _roll(self):
        n = self.tl.n
        fc = int(math.ceil(self.times[self.ii - 1] - 1e-6))
        if self.style.get("edgeFrom") is not None:
            fc = int(round(self.tl.at(self.style["edgeFrom"])))
        fe = int(math.floor(self.times[self.ie] + 1e-6))
        if self.style.get("edgeUntil") is not None:
            # kesis penceresi erken kapanir: darbeden sonra bilek doner (follow-through'da kenar zorlanmaz)
            fe = max(int(round(self.tl.at(self.style["edgeUntil"]))), int(round(self.times[self.ii])))
        fc, fe = clamp(fc, 0, n), clamp(fe, 0, n)
        self.edge_mode = str(self.style.get("edge", "auto"))
        self.edge_sign = "-x" if self.edge_mode == "-x" else "x"
        flip = math.pi if self.edge_mode == "-x" else 0.0
        vel = []
        for f in range(n + 1):
            a, b = self.dir[max(f - 1, 0)], self.dir[min(f + 1, n)]
            vel.append(perp(b - a, self.dir[f]))
        peak = max((vel[f].length for f in range(fc, fe + 1)), default=0.0)
        phi = [None] * (n + 1)
        for f in range(fc, fe + 1):
            if peak > 1e-6 and vel[f].length >= 0.2 * peak:
                phi[f] = tr.signed_angle(self.ref_edge(self.dir[f]), vel[f].normalized(), self.dir[f]) + flip
        known = [f for f in range(n + 1) if phi[f] is not None]
        if not known:
            self.phi = [0.0] * (n + 1)
            self.w = [0.0] * (n + 1)
        else:
            prev = phi[known[0]]
            for f in known:                      # zaman icinde surekli olsun
                phi[f] = tr.unwrap(phi[f], prev)
                prev = phi[f]
            self.phi = []
            for f in range(n + 1):
                near = min(known, key=lambda k: abs(k - f))
                self.phi.append(phi[near])
            lead_in = max(2.0, min(5.0, fc * 0.8))
            lead_out = max(3.0, min(8.0, (n - fe) * 0.6))
            self.w = []
            for f in range(n + 1):
                if f < fc:
                    self.w.append(smoothstep(fc - lead_in, fc, f))
                elif f > fe:
                    self.w.append(1.0 - smoothstep(fe + 1.0, fe + 1.0 + lead_out, f))
                else:
                    self.w.append(1.0)
        # acik "roll" anahtarlari (derece, referans kenara gore): o karelerde kesin gecerli
        pairs = []
        for t, k in zip(self.times, self.keys):
            if "roll" in k:
                pairs.append((t, math.radians(float(k["roll"])) - self.phi[clamp(int(round(t)), 0, n)]))
        if pairs:
            ts = {round(p[0], 3) for p in pairs}
            for anchor in (0.0, float(n)):
                if round(anchor, 3) not in ts:
                    pairs.append((anchor, 0.0))
            delta = keyed_curve(pairs, n)
            self.phi = [a + b for a, b in zip(self.phi, delta)]
            for t, k in zip(self.times, self.keys):
                if "roll" in k:
                    for f in range(n + 1):
                        self.w[f] = max(self.w[f], 1.0 - smoothstep(0.0, 4.0, abs(f - t)))

    def flip_edge(self):
        """Onde giden kenari degistirir (+x <-> -x)."""
        self.phi = [a + math.pi for a in self.phi]
        self.edge_sign = "-x" if self.edge_sign == "x" else "x"

    def frame(self, f, comfort=None):
        """Silah cercevesi (dunya).

        comfort verilmezse kenar kesis yonundedir (saf plan). comfort (kollarin en rahat
        tuttugu kenar yonu) verilirse: vurus penceresi disinda ona doner, pencere icinde
        kesis yonune yonelir ama rahat yonden en cok style.edgeLimit derece sapar
        (kollarin ceviremeyecegi bir kenar hizasi zorlanmaz).
        """
        z = self.dir[f]
        x_cut = tr.rot_axis(z, self.phi[f]) @ self.ref_edge(z)
        if comfort is None:
            return tr.frame_from_zx(z, x_cut, self.pos[f])
        base = perp(comfort, z)
        if base.length < 1e-6:
            return tr.frame_from_zx(z, x_cut, self.pos[f])
        base.normalize()
        delta = tr.signed_angle(base, x_cut, z)
        limit = math.radians(float(self.style.get("edgeLimit", 80.0)))
        delta = clamp(delta, -limit, limit)
        return tr.frame_from_zx(z, tr.rot_axis(z, self.w[f] * delta) @ base, self.pos[f])


# =============================================================================
# Govde cozucu
# =============================================================================

class BodySolver:
    HIP_YAW, HIP_TILT = 0.22, 0.12
    SPINE_YAW = (0.45, 0.72, 1.0)
    SPINE_TILT = (0.40, 0.72, 1.0)
    LEG_MAX = 0.985
    WRIST_SLACK = 0.05          # ideal dirsek icin tolerans (m)

    def __init__(self, rig, spec, tl, style, sockets, parts, main, off):
        self.rig, self.spec, self.tl, self.style = rig, spec, tl, style
        self.sp = rig.space
        self.sock, self.parts, self.main, self.off = sockets, parts, main, off
        self.grip = spec.get("grip", "oneHand")
        self.warnings = []
        self.arm = {s: rig.chain_rest(tr.side_name(s) + "Arm", tr.side_name(s) + "ForeArm", tr.side_name(s) + "Hand") for s in "RL"}
        self.leg = {s: rig.chain_rest(tr.side_name(s) + "UpLeg", tr.side_name(s) + "Leg", tr.side_name(s) + "Foot") for s in "RL"}
        # dinlenmede on kolun el kemigine gore yonu ve elin on kola gore yonelimi
        self.fore_in_hand = {}
        self.hand_in_fore = {}
        for s in "RL":
            sn = tr.side_name(s)
            self.fore_in_hand[s] = rig.rest_rot[bn(sn + "Hand")].transposed() @ rig.dir(sn + "ForeArm")
            self.hand_in_fore[s] = rig.rest_rot[bn(sn + "ForeArm")].transposed() @ rig.rest_rot[bn(sn + "Hand")]
        self.static = {}
        self.fist_report = {}
        rad_r = parts["main"]["gripRadius"]
        rad_l = parts["off"]["gripRadius"] if "off" in parts else rad_r
        self.static.update(tr.fist_pose(rig, "R", sockets["worldR"], 1.0, rad_r, self.fist_report))
        self.static.update(tr.fist_pose(rig, "L", sockets["worldL"], 1.0 if self.grip in ("twoHand", "dual") else 0.5,
                                        rad_l, self.fist_report))
        # bilek: on kolun el cercevesindeki notr yonu avuc normali etrafinda dondurulur.
        # + aci = serce tarafina acilma (bicak on kolun uzantisina yaklasir), - aci = kurulma.
        self.dev_axis = {}
        for s in "RL":
            zl = (tr.rot3(sockets[s]) @ Vector((0, 0, 1))).normalized()
            ax = self.fore_in_hand[s].cross(zl)
            self.dev_axis[s] = ax.normalized() if ax.length > 1e-6 else Vector((0, 0, 1))
        self.dev = {"R": self._wrist_program(main), "L": self._wrist_program(off if off is not None else main)}
        self.frame_now = 0
        self.grip0 = self.sp.to_char(main.pos[0])
        self.prev_twist = {"R": 0.0, "L": 0.0}
        self.prev_elbow = {}
        self.comfort_cache = {}
        self.plan = []           # kare basina planlanan silah cerceveleri (kenar yonu cozulmus)
        self._plan_feet()
        self._derive()

    # --- bilek programi -------------------------------------------------------------
    def _wrist_program(self, trk):
        """Kare basina hedef bilek acilimi (radyan). Kurulum anahtarinda kurulur, darbede acilir."""
        st, n = self.style, self.tl.n
        rest = math.radians(float(st.get("wristRest", 6.0)))
        cock = -math.radians(float(st.get("wristCock", 18.0)))
        snap = math.radians(float(st.get("wristSnap", 26.0)))
        t_cock, t_imp, t_end = trk.times[trk.ii - 1], trk.times[trk.ii], trk.times[trk.ie]
        if t_cock < 1.0:
            t_cock = 0.6 * t_imp
        pairs = [(0.0, rest), (t_cock, cock), (t_imp, 0.7 * snap), (t_end, snap),
                 (t_end + 0.6 * (n - t_end), rest), (float(n), rest)]
        return keyed_curve(pairs, n)

    def _ideal_fore(self, s, rh):
        """O karedeki bilek programina gore on kolun (dirsek -> bilek) istenen dunya yonu."""
        d = tr.rot_axis(self.dev_axis[s], self.dev[s][self.frame_now]) @ self.fore_in_hand[s]
        return (rh @ d).normalized()

    # --- ayaklar -----------------------------------------------------------------
    def _plan_feet(self):
        rig, sp, tl, n = self.rig, self.sp, self.tl, self.tl.n
        stance = dict(DEFAULT_STANCE, **self.spec.get("stance", {}))
        ankle_h = {"L": rig.head("LeftFoot").z, "R": rig.head("RightFoot").z}
        self.feet = {}
        for s in "LR":
            st = stance["foot" + s]
            base = Vector((st[0], st[1], 0.0))
            yaw = math.radians(st[2] if len(st) > 2 else 0.0)
            self.feet[s] = {"pos": [base.copy() for _ in range(n + 1)], "yaw": [yaw] * (n + 1),
                            "lift": [0.0] * (n + 1), "planted": [True] * (n + 1), "h": ankle_h[s]}
        self.step_shift = [0.0] * (n + 1)
        mech = self.spec.get("mechanics", {})
        step = mech.get("attackStep")
        if step and abs(step.get("distance", 0.0)) > 1e-4 and self.style.get("stepVisual", 0.6) > 0:
            lead = "L" if stance["footL"][1] >= stance["footR"][1] else "R"
            dist = step["distance"] * float(self.style.get("stepVisual", 0.6))
            speed = float(mech.get("playbackSpeed", 1.0))
            f0 = step.get("startAt01", 0.35) * tl.fw
            f1 = min(float(tl.fw), f0 + max(3.0, step.get("duration", 0.1) * tl.fps * speed))
            f0 = min(f0, f1 - 3.0)
            r0 = tl.fa + 0.55 * (n - tl.fa)
            r1 = tl.fa + 0.95 * (n - tl.fa)
            lat = math.radians(step.get("lateralDegrees", 0.0))
            delta = Vector((-math.sin(lat) * dist, math.cos(lat) * dist, 0.0))
            foot = self.feet[lead]
            for f in range(n + 1):
                if f <= r0:
                    u = smoothstep(f0, f1, f)
                    moving = f0 < f < f1
                    arc = math.sin(math.pi * clamp((f - f0) / (f1 - f0), 0, 1)) if moving else 0.0
                else:
                    u = 1.0 - smoothstep(r0, r1, f)
                    moving = r0 < f < r1
                    arc = math.sin(math.pi * clamp((f - r0) / (r1 - r0), 0, 1)) if moving else 0.0
                foot["pos"][f] = foot["pos"][f] + delta * u
                foot["lift"][f] = 0.07 * arc * min(1.0, abs(dist) / 0.2)
                foot["planted"][f] = not moving
                self.step_shift[f] = u * dist
            self.step = {"foot": lead, "distance": dist, "from": f0, "to": f1, "returnFrom": r0, "returnTo": r1}
        else:
            self.step = None
        # body[] ayak anahtarlari: verilirse plani ezer
        for s in "LR":
            pairs_p, pairs_y = [], []
            for k in self.spec.get("body", []):
                v = k.get("foot" + s)
                if v is not None:
                    t = tl.at(k["at"])
                    pairs_p.append((t, Vector((v[0], v[1], 0.0))))
                    if len(v) > 2:
                        pairs_y.append((t, math.radians(v[2])))
            if pairs_p:
                foot = self.feet[s]
                foot["pos"] = keyed_curve(pairs_p, n)
                if pairs_y:
                    foot["yaw"] = keyed_curve(pairs_y, n)
                for f in range(n + 1):
                    a, b = foot["pos"][max(f - 1, 0)], foot["pos"][min(f + 1, n)]
                    moving = (b - a).length > 1e-4
                    foot["planted"][f] = not moving
                    foot["lift"][f] = 0.06 if moving else 0.0
                foot["lift"] = gauss_smooth(foot["lift"], 0.8)

    def ankle(self, s, f):
        foot = self.feet[s]
        p = self.sp.point(foot["pos"][f])
        p.z = foot["h"] + foot["lift"][f]
        return p

    # --- bicaktan govde sinyalleri -------------------------------------------------
    def _derive(self):
        sp, tl, st, n = self.sp, self.tl, self.style, self.tl.n
        tw_gain, lean_gain, hip_gain = float(st["twist"]), float(st["lean"]), float(st["hips"])
        tracks = [self.main] + ([self.off] if self.off is not None else [])
        tw, lean, hip = [], [], []
        prev_az = [None] * len(tracks)
        cock = self.main.times[self.main.ii - 1]
        for f in range(n + 1):
            a_tw, a_lr, a_lf, a_hr, a_hf = 0.0, 0.0, 0.0, 0.0, 0.0
            for ti, trk in enumerate(tracks):
                g = sp.to_char(trk.pos[f])
                d = sp.vec_to_char(trk.dir[f])
                rad = math.hypot(g.x, g.y)
                gaz = clamp(math.atan2(g.x, g.y), -2.2, 2.2) * smoothstep(0.10, 0.30, rad)
                baz = math.atan2(d.x, d.y)
                if prev_az[ti] is not None:
                    baz = tr.unwrap(baz, prev_az[ti])
                prev_az[ti] = baz
                horiz = math.hypot(d.x, d.y)
                baz_w = soft_clamp(baz * horiz, math.radians(115))
                a_tw += 0.34 * (0.5 * gaz + 0.5 * baz_w)
                a_lr += 0.38 * g.x
                a_lf += 0.50 * (g.y - 0.26)
                a_hr += 0.22 * g.x
                a_hf += 0.32 * (g.y - 0.22)
            k = 1.0 / len(tracks)
            wind = math.sin(math.pi * clamp(f / max(tl.fw, 1), 0, 1) ** 1.5) if f <= tl.fw else 0.0
            near_cock = math.exp(-0.5 * ((f - cock) / max(1.5, tl.fw * 0.3)) ** 2) * smoothstep(0.0, 2.0, f) if f <= tl.fw else 0.0
            drop = float(st["crouch"]) + 0.04 * float(st["anticipation"]) * hip_gain * max(wind * 0.5, near_cock)
            # agirlik aktarimi: kurulumda arka ayaga oturur, darbede on ayaga yuklenir ve toparlanmada geri gelir
            wgt = float(st.get("weight", 1.0))
            fwd = smoothstep(cock - 0.5, tl.fw, f) * (1.0 - 0.75 * smoothstep(tl.fa + 1.0, tl.fa + 0.7 * (n - tl.fa), f))
            press = wgt * (fwd - 0.55 * near_cock)
            drop += 0.030 * wgt * fwd
            tw.append(soft_clamp(a_tw * k * tw_gain, math.radians(55)))
            lean.append(Vector((soft_clamp(a_lr * k * lean_gain, 0.30), soft_clamp(a_lf * k * lean_gain + 0.10 * press, 0.42), 0.0)))
            hip.append(Vector((soft_clamp(a_hr * k * hip_gain, 0.16),
                               soft_clamp(a_hf * k * hip_gain, 0.20) + 0.42 * self.step_shift[f] + 0.085 * press, -drop)))
        # govde bicaktan agirdir: sinyalleri yumusat; bodyLead > 0 ise govde bicaktan ONCE hareket eder
        sig = 1.1
        tw, lean, hip = gauss_smooth(tw, sig), gauss_smooth(lean, sig), gauss_smooth(hip, sig)
        lead = float(st.get("bodyLead", 0.0))
        if abs(lead) > 1e-3:
            def shift(arr):
                out = []
                for f in range(n + 1):
                    x = clamp(f + lead, 0.0, float(n))
                    i = min(int(x), n - 1)
                    u = x - i
                    out.append(arr[i] * (1 - u) + arr[i + 1] * u)
                out[0], out[-1] = arr[0], arr[-1]
                return gauss_smooth(out, 0.6)
            tw, lean, hip = shift(tw), shift(lean), shift(hip)
        head_yaw = [0.22 * t for t in tw]
        head_pitch = [0.10 + 0.25 * l.y for l in lean]
        # body[] anahtarlari turetilmis degerleri ezer
        ov = {"hips": [], "twist": [], "lean": [], "head": []}
        for k in self.spec.get("body", []):
            t = tl.at(k["at"])
            if "hips" in k:
                ov["hips"].append((t, Vector(k["hips"])))
            if "twist" in k:
                ov["twist"].append((t, math.radians(k["twist"])))
            if "lean" in k:
                ov["lean"].append((t, Vector((math.radians(k["lean"][1]), math.radians(k["lean"][0]), 0.0))))
            if "head" in k:
                ov["head"].append((t, Vector((math.radians(k["head"][0]), -math.radians(k["head"][1]), 0.0))))
        if ov["hips"]:
            hip = keyed_curve(ov["hips"], n)
        if ov["twist"]:
            tw = keyed_curve(ov["twist"], n)
        if ov["lean"]:
            lean = keyed_curve(ov["lean"], n)
        if ov["head"]:
            hv = keyed_curve(ov["head"], n)
            head_yaw, head_pitch = [v.x for v in hv], [v.y for v in hv]
        self.sig = {"twist": tw, "lean": lean, "hip": hip, "head_yaw": head_yaw, "head_pitch": head_pitch}

    # --- tek kare ---------------------------------------------------------------------
    def _core(self, f, hip, lean, twist):
        """Kalca, bacaklar, omurga, bas. Donus: (poz, gogus donusu)."""
        rig, sp = self.rig, self.sp
        pose = tr.Pose(rig)
        d_h = sp.tilt(lean.x * self.HIP_TILT, lean.y * self.HIP_TILT) @ sp.yaw(twist * self.HIP_YAW)
        m = (d_h @ rig.rest_rot[bn("Hips")]).to_4x4()
        m.translation = rig.head("Hips") + sp.vec(hip)
        pose.set_world("Hips", m)
        drop = 0.0
        ankles = {s: self.ankle(s, f) for s in "LR"}
        for s in "LR":
            sn = tr.side_name(s)
            j = pose.joint(sn + "UpLeg")
            a = ankles[s]
            lim = (self.leg[s]["l1"] + self.leg[s]["l2"]) * self.LEG_MAX
            h = math.hypot(j.x - a.x, j.y - a.y)
            drop = max(drop, (j.z - a.z) - math.sqrt(max(lim * lim - h * h, 0.0)))
        if drop > 0.0:
            m.translation.z -= drop
            pose.set_world("Hips", m)
        for s in "LR":
            sn = tr.side_name(s)
            j = pose.joint(sn + "UpLeg")
            yaw = self.feet[s]["yaw"][f]
            out = 0.22 if s == "R" else -0.22
            pole = sp.yaw(yaw * 0.7) @ sp.vec((out, 1.0, 0.0))
            mid, end, k, _ = tr.two_bone_ik(j, ankles[s], self.leg[s]["l1"], self.leg[s]["l2"], pole, soft_from=0.992)
            tr.apply_chain(pose, rig, sn + "UpLeg", sn + "Leg", j, mid, end, k, self.leg[s])
            pose.set_rot(sn + "Foot", sp.yaw(yaw) @ rig.rest_rot[bn(sn + "Foot")])
        chest = None
        for i, b in enumerate(tr.SPINE):
            chest = sp.tilt(lean.x * self.SPINE_TILT[i], lean.y * self.SPINE_TILT[i]) @ sp.yaw(twist * self.SPINE_YAW[i])
            pose.set_delta(b, chest)
        hy, hp = self.sig["head_yaw"][f], self.sig["head_pitch"][f]
        pose.set_delta("Neck", sp.tilt(lean.x * 0.6, lean.y * 0.4 + hp * 0.4) @ sp.yaw(0.5 * (twist + hy)))
        pose.set_delta("Head", sp.tilt(lean.x * 0.3, hp) @ sp.yaw(hy))
        return pose, chest

    def _weapon_targets(self, trk, side, t_frame):
        """Silah cercevesinden el hedef(ler)i: [(taraf, 4x4)]."""
        out = [(side, t_frame @ self.sock[side].inverted())]
        if self.grip == "twoHand" and trk is self.main:
            out.append(("L", t_frame @ Matrix.Translation(self.parts["main"]["gripOff"]) @ self.sock["L"].inverted()))
        return out

    ROLL_STEPS = 18
    ELBOW_SMOOTH = 0.5          # DP: komsu kareler arasi dirsek yer degistirmesinin cezasi
    ROLL_SMOOTH = 12.0          # DP: komsu kareler arasi kenar donusunun cezasi (buyuk = yumusak gecis)

    def _comfort(self, f, trk, side, pose, chest, table=False, around=None, nxt=None):
        """Bicak yonu sabitken kollarin en rahat tuttugu kenar yonu (bicak ekseni etrafinda arama).

        table=True: DP icin roll basina (maliyet, kenar yonu) tablosu doner (onbellege yazmaz).
        around: verilirse arama yalniz o kenar yonunun cevresinde inceltilir (DP'nin sectigi dal korunur).
        nxt: bir sonraki karenin kenar yonu (sureklilik iki yonlu olur).
        """
        key = (trk.label, f)
        if key in self.comfort_cache and not table and around is None:
            return self.comfort_cache[key]
        z, pos = trk.dir[f], trk.pos[f]
        ref = trk.ref_edge(z)
        prev = self.comfort_cache.get((trk.label, f - 1))
        if prev is not None:
            prev = perp(prev, z)
            prev = prev.normalized() if prev.length > 1e-6 else None
        if nxt is not None:
            nxt = perp(nxt, z)
            nxt = nxt.normalized() if nxt.length > 1e-6 else None
        # klip sonu baslangic pozuna donsun: son karelerde ilk karenin tutusuna cekilir
        n = self.tl.n
        home, pull = self.comfort_cache.get((trk.label, 0)), smoothstep(0.65 * n, 0.95 * n, f)
        if home is not None and pull > 0.0:
            home = perp(home, z)
            home = home.normalized() if home.length > 1e-6 else None
        else:
            home = None

        def cost(rho):
            x = tr.rot_axis(z, rho) @ ref
            t = tr.frame_from_zx(z, x, pos)
            c = 0.0
            for sd, tgt in self._weapon_targets(trk, side, t):
                c += self._arm_best(pose, sd, chest, tgt, steps=16, refine=0, use_prev=False)[0]
            if prev is not None:
                c += 3.0 * (1.0 - x.dot(prev))
            if nxt is not None:
                c += 3.0 * (1.0 - x.dot(nxt))
            if home is not None:
                c += 6.0 * pull * (1.0 - x.dot(home))
            return c

        steps = self.ROLL_STEPS
        if table:
            # DP icin ham tablo: komsu kare ve "eve donus" terimleri olmadan, roll basina (maliyet, kenar yonu)
            prev = nxt = home = None
            return [(cost(2.0 * math.pi * i / steps), tr.rot_axis(z, 2.0 * math.pi * i / steps) @ ref) for i in range(steps)]
        if around is not None:
            best = tr.signed_angle(ref, perp(around, z).normalized(), z)
        else:
            best, best_c = 0.0, None
            for i in range(steps):
                rho = 2.0 * math.pi * i / steps
                c = cost(rho)
                if best_c is None or c < best_c:
                    best, best_c = rho, c
        lo, hi = best - 2.0 * math.pi / steps, best + 2.0 * math.pi / steps
        for _ in range(7):
            m1, m2 = lo + (hi - lo) / 3.0, hi - (hi - lo) / 3.0
            if cost(m1) < cost(m2):
                hi = m2
            else:
                lo = m1
        x = tr.rot_axis(z, 0.5 * (lo + hi)) @ ref
        self.comfort_cache[key] = x
        return x

    def _hand_targets(self, f, pose, chest, info=None):
        """El hedefleri (dunya 4x4). Sag el her zaman silahta; sol el tutusa gore."""
        self.frame_now = f
        self._shoulder(pose, "R", chest, self.main.pos[f])
        if self.grip == "twoHand":
            self._shoulder(pose, "L", chest, self.main.pos[f] + self.main.dir[f] * self.parts["main"]["gripOff"].z)
        elif self.grip == "dual":
            self._shoulder(pose, "L", chest, self.off.pos[f])
        t_main = self.main.frame(f, self._comfort(f, self.main, "R", pose, chest))
        targets = dict(self._weapon_targets(self.main, "R", t_main))
        self.last_frames = {"main": t_main}
        if self.grip == "dual":
            t_off = self.off.frame(f, self._comfort(f, self.off, "L", pose, chest))
            targets["L"] = t_off @ self.sock["L"].inverted()
            self.last_frames["off"] = t_off
        return targets

    def _shoulder(self, pose, s, chest, target_pos):
        sn = tr.side_name(s)
        rig = self.rig
        rest_r = chest @ rig.rest_rot[bn(sn + "Shoulder")]
        head = pose.joint(sn + "Shoulder")
        if target_pos is not None:
            cur = (rest_r @ Vector((0, 1, 0))).normalized()
            to = (target_pos - head)
            if to.length > 1e-6:
                to.normalize()
                ang = tr.angle_between(cur, to)
                axis = cur.cross(to)
                if axis.length > 1e-6 and ang > 1e-4:
                    rest_r = tr.rot_axis(axis.normalized(), min(ang * 0.22, math.radians(16))) @ rest_r
        pose.set_rot(sn + "Shoulder", rest_r)

    def _arm_need(self, pose, s, target):
        """Kolun hedefe ulasmasi icin omzun ne kadar/nereye kaymasi gerektigi (vektor)."""
        sn = tr.side_name(s)
        ch = self.arm[s]
        sh = pose.joint(sn + "Arm")
        p = target.translation
        need = Vector((0, 0, 0))
        v = p - sh
        lim = (ch["l1"] + ch["l2"]) * 0.955
        if v.length > lim:
            need = v * (1.0 - lim / v.length)
        e_star = p - self._ideal_fore(s, tr.rot3(target)) * ch["l2"]
        w = e_star - sh
        lim2 = ch["l1"] + self.WRIST_SLACK
        if w.length > lim2:
            n2 = w * (1.0 - lim2 / w.length)
            if n2.length > need.length:
                need = n2
        elif 1e-6 < w.length < ch["l1"] - self.WRIST_SLACK and need.length < 1e-6:
            # ideal dirsek omuza FAZLA yakin: dirsek oraya da gelemez (ust kol boyu sabit), bilek kirilir.
            # Omuz hedeften uzaklasmali (isaret ters): el disari itilir.
            need = w * (1.0 - (ch["l1"] - self.WRIST_SLACK) / w.length)
        return need

    def _arm_best(self, pose, s, chest, target, steps=48, refine=12, use_prev=True, table=False, around=None, prev_mid_override=None):
        """El hedefi sabit (silah soketi); serbest tek derece dirsegin omuz-bilek ekseni
        etrafindaki acisidir. Bilek kirilmasini ve on kol burulmasini en aza indiren aci aranir.
        Donus: (maliyet, (dirsek, uc, mentese, ulasilamayan, eksen, on kol donusu, burulma, bilek))."""
        sn = tr.side_name(s)
        rig, ch = self.rig, self.arm[s]
        sh = pose.joint(sn + "Arm")
        p = target.translation
        rh = tr.rot3(target)
        f_ideal = self._ideal_fore(s, rh)                       # bilek programina gore
        f_neutral = (rh @ self.fore_in_hand[s]).normalized()    # anatomik notr (gercek bukulme buna gore)
        out = 1.0 if s == "R" else -1.0
        n = (p - sh).normalized() if (p - sh).length > 1e-6 else Vector((0, 0, -1))
        dp = perp(chest @ self.sp.vec((0.45 * out, -0.45, -0.78)), n)
        u0 = dp.normalized() if dp.length > 1e-6 else tr.any_perp(n)
        w0 = n.cross(u0)
        rest2 = tr.basis_yk(ch["y2"], ch["k"]).transposed()
        fore_rest = rig.rest_rot[bn(sn + "ForeArm")]
        hand_fore_t = self.hand_in_fore[s].transposed()
        spine_a = pose.head("Hips")
        spine_b = pose.head("Spine2") + (pose.rot("Spine2") @ Vector((0, rig.length[bn("Spine2")], 0)))
        prev_mid = self.prev_elbow.get(s) if use_prev else None
        if prev_mid_override is not None:
            prev_mid = prev_mid_override

        def candidate(theta):
            pole = u0 * math.cos(theta) + w0 * math.sin(theta)
            mid, end, k, miss = tr.two_bone_ik(sh, p, ch["l1"], ch["l2"], pole)
            axis = (end - mid).normalized()
            fore_rot = tr.basis_yk(end - mid, k) @ rest2 @ fore_rest
            tw = tr.twist_angle(rh @ hand_fore_t @ fore_rot.transposed(), axis)
            off = math.degrees(tr.angle_between(f_ideal, axis))        # programdan sapma
            bend = math.degrees(tr.angle_between(f_neutral, axis))     # anatomik bilek bukulmesi
            twd = abs(math.degrees(tw))
            cost = (off / 32.0) ** 2 + (max(0.0, bend - 37.0) / 8.0) ** 2
            cost += (max(0.0, twd - 75.0) / 25.0) ** 2 + (twd / 200.0) ** 2
            cost += 0.18 * (1.0 - math.cos(theta)) + (miss / 0.02) ** 2
            body = seg_seg_distance(mid, mid, spine_a, spine_b)
            if body < 0.17:
                cost += ((0.17 - body) / 0.05) ** 2
            fore_body = seg_seg_distance(mid, end, spine_a, spine_b)   # on kol govdenin icinden gecmesin
            if fore_body < 0.15:
                cost += ((0.15 - fore_body) / 0.04) ** 2
            if prev_mid is not None:
                cost += 0.35 * ((mid - prev_mid).length / 0.16) ** 2
            return cost, (mid, end, k, miss, axis, fore_rot, tw, bend)

        if table:
            # DP icin: aci basina (aci, maliyet, veri); onceki kare terimi yok
            prev_mid = None
            return [(-math.pi + 2.0 * math.pi * i / steps,) + candidate(-math.pi + 2.0 * math.pi * i / steps) for i in range(steps)]
        best_t, best = 0.0, None
        if around is not None:
            best_t, best = around, candidate(around)
        else:
            for i in range(steps):
                t = -math.pi + 2.0 * math.pi * i / steps
                c = candidate(t)
                if best is None or c[0] < best[0]:
                    best_t, best = t, c
        if refine:
            lo, hi = best_t - 2.0 * math.pi / steps, best_t + 2.0 * math.pi / steps
            for _ in range(refine):
                a, b = lo + (hi - lo) / 3.0, hi - (hi - lo) / 3.0
                if candidate(a)[0] < candidate(b)[0]:
                    hi = b
                else:
                    lo = a
            best = candidate(0.5 * (lo + hi))
        return best

    def _solve_arm(self, pose, s, chest, target, info, best=None):
        sn = tr.side_name(s)
        rig, ch = self.rig, self.arm[s]
        sh = pose.joint(sn + "Arm")
        cost, (mid, end, k, miss, axis, fore_rot, tw, bend) = best if best is not None else self._arm_best(pose, s, chest, target)
        self.prev_elbow[s] = mid.copy()
        rest1 = tr.basis_yk(ch["y1"], ch["k"]).transposed()
        pose.set_rot(sn + "Arm", tr.basis_yk(mid - sh, k) @ rest1 @ rig.rest_rot[bn(sn + "Arm")])
        # on kol burulmasi: elin on kol eksenindeki donusunun yarisi on kola dagitilir
        twist = tr.unwrap(tw, self.prev_twist[s])
        if abs(twist) > math.pi * 1.25:
            twist = tw
        self.prev_twist[s] = twist
        pose.set_rot(sn + "ForeArm", tr.rot_axis(axis, 0.5 * twist) @ fore_rot)
        pose.set_rot(sn + "Hand", tr.rot3(target))
        info["miss" + s] = miss
        info["wrist" + s] = round(bend, 2)
        info["foreTwist" + s] = round(math.degrees(tw), 2)
        # tani: omuz, dirsek, bilek (karakter uzayi) ve elin avuc normali / parmak yonu
        c = self.sp.to_char
        rh = tr.rot3(target)
        info["arm" + s] = {
            "shoulder": [round(v, 3) for v in c(sh)], "elbow": [round(v, 3) for v in c(mid)], "wrist": [round(v, 3) for v in c(end)],
            "fore": [round(v, 2) for v in self.sp.vec_to_char(rh @ self.fore_in_hand[s])],
            "blade": [round(v, 2) for v in self.sp.vec_to_char(rh @ (tr.rot3(self.sock[s]) @ Vector((0, 0, 1))))],
            "palm": [round(v, 2) for v in self.sp.vec_to_char(rh @ (tr.rot3(self.sock[s]) @ Vector((0, 1 if s == "R" else -1, 0))))],
        }

    def _idle_arm(self, pose, s, chest, f, info):
        """Silahsiz el: gogse gore denge pozu; bicak sola giderken geri acilir."""
        sn = tr.side_name(s)
        rig, ch, sp = self.rig, self.arm[s], self.sp
        sh = pose.joint(sn + "Arm")
        d = sp.vec_to_char(self.main.dir[f])
        swing = clamp(math.atan2(d.x, d.y) / math.radians(100), -1.0, 1.0) * math.hypot(d.x, d.y)
        out = 1.0 if s == "R" else -1.0
        mode = str(self.style.get("offhand", "guard"))
        if mode == "back":
            base = Vector((0.22 * out, -0.08, -0.45))
        elif mode == "low":
            base = Vector((0.14 * out, 0.06, -0.47))
        else:
            base = Vector((0.05 * out, 0.24, -0.26))
        counter = Vector((0.10 * out, -0.20, -0.04)) * max(0.0, swing * out) + Vector((-0.04 * out, 0.10, 0.06)) * max(0.0, -swing * out)
        # denge: bos el silah elinin yer degistirmesine KARSI gider (silah ileri -> bos el geri, silah yukari -> asagi)
        bal = float(self.style.get("balance", 1.0))
        if bal > 1e-3:
            lag = clamp(f - 1, 0, self.tl.n)
            dg = sp.to_char(self.main.pos[lag]) - self.grip0
            counter = counter + Vector((clamp(0.30 * dg.x, -0.14, 0.14), clamp(-0.60 * dg.y, -0.24, 0.20), clamp(-0.35 * dg.z, -0.14, 0.10))) * bal
        p = sh + chest @ sp.vec(base + counter)
        pole = chest @ sp.vec((0.65 * out, -0.55, -0.50))
        mid, end, k, _ = tr.two_bone_ik(sh, p, ch["l1"], ch["l2"], pole)
        tr.apply_chain(pose, rig, sn + "Arm", sn + "ForeArm", sh, mid, end, k, ch)
        pose.keep_rest(sn + "Hand")

    def _auto_edge(self):
        """style.edge == "auto": darbe karesinde kollarin rahat tuttugu kenara yakin isareti sec.

        Sozlesmedeki soket tanimi keskin kenari (+x) basparmak tarafina koyar. Bazi kesislerde
        (ornegin soldan saga) bu kenarla kesmek on kolu 180 derece burar; cift agizli silahta
        karsi kenarla (-x) kesmek dogrudur. Tek agizli silahta tarif "edge": "x" ile zorlar.
        """
        f = self.tl.fw
        self.frame_now = f
        pose, chest = self._core(f, self.sig["hip"][f], self.sig["lean"][f], self.sig["twist"][f])
        jobs = [(self.main, "R")]
        if self.grip == "dual":
            jobs.append((self.off, "L"))
        for trk, side in jobs:
            self._shoulder(pose, side, chest, trk.pos[f])
            if self.grip == "twoHand":
                self._shoulder(pose, "L", chest, trk.pos[f] + trk.dir[f] * self.parts["main"]["gripOff"].z)
            comfort = self._comfort(f, trk, side, pose, chest)
            x_cut = tr.rot3(trk.frame(f)).col[0]
            if trk.edge_mode == "auto" and x_cut.dot(comfort) < 0.0:
                trk.flip_edge()
        self.comfort_cache = {}

    def _correct(self, f):
        """Kollarin hedefe rahat ulasmasi icin kalca kaymasi ve govde yatisini duzeltir.

        Tarifteki grip bir hedeftir: kol yine de rahat etmiyorsa tutus noktasi omuza dogru
        style.gripSlack yaricapi icinde kaydirilir (bicagin YONU degismez).
        """
        sig = self.sig
        hip, lean, twist = sig["hip"][f].copy(), sig["lean"][f].copy(), sig["twist"][f]
        slack = max(0.0, float(self.style.get("gripSlack", 0.12)))
        for it in range(7):
            self.comfort_cache.pop(("main", f), None)
            self.comfort_cache.pop(("off", f), None)
            pose, chest = self._core(f, hip, lean, twist)
            targets = self._hand_targets(f, pose, chest)
            need = Vector((0, 0, 0))
            cnt = 0
            per_track = {}
            for s, t in targets.items():
                v = self._arm_need(pose, s, t)
                if v.length > 1e-4:
                    need += v
                    cnt += 1
                    trk = self.off if (s == "L" and self.grip == "dual") else self.main
                    per_track.setdefault(trk.label, [trk, Vector((0, 0, 0)), 0])
                    per_track[trk.label][1] += v
                    per_track[trk.label][2] += 1
            if cnt == 0:
                break
            if slack > 0.0 and it >= 1:
                for trk, vsum, k in per_track.values():
                    sh = trk.shift[f] - (vsum / k) * 0.55
                    if sh.length > slack:
                        sh = sh * (slack / sh.length)
                    trk.pos[f] = trk.pos[f] - trk.shift[f] + sh
                    trk.shift[f] = sh
            need /= cnt
            c = self.sp.vec_to_char(need)
            # omzu hedefe tasimak icin: kalca kayar, govde yatar; hedef asagidaysa biraz comelir
            hip.x = clamp(hip.x + 0.45 * c.x, -0.26, 0.26)
            hip.y = clamp(hip.y + 0.45 * c.y, -0.26, 0.40)
            lean.x = clamp(lean.x + 0.9 * c.x / 0.45, -0.50, 0.50)
            lean.y = clamp(lean.y + 0.9 * c.y / 0.45, -0.45, 0.62)
            if c.z < 0:
                hip.z = max(hip.z + 0.6 * c.z, sig["hip"][f].z - 0.10)
        return hip, lean

    ARM_CHAIN = ("Shoulder", "Arm", "ForeArm", "Hand")

    def _recovery_start(self):
        """Toparlanmanin poz-poz (FK) basladigi kare; style.recovery == "ik" ise None.

        Varsayilan: etkin evre sonu anahtari (ve ayni pozda bekleyen "hold" anahtarlari) bittikten sonra;
        yumusak durusta tasma tepesini gecirmek icin 2 kare daha beklenir. style.recoveryFrom ile ezilir.
        """
        st, n = self.style, self.tl.n
        if str(st.get("recovery", "fk")) != "fk":
            return None
        if st.get("recoveryFrom") is not None:
            f0 = int(round(self.tl.at(st["recoveryFrom"])))
        else:
            f0 = 0
            for trk in [self.main] + ([self.off] if self.off is not None else []):
                j = trk.ie
                ref = trk.keys[j]
                while j + 1 < len(trk.keys) - 1 and trk.keys[j + 1].get("ease") == "hold" and all(
                        trk.keys[j + 1].get(k) == ref.get(k) for k in ("grip", "az", "el")):
                    j += 1
                extra = 0 if (trk.hard or float(st.get("overshoot", 0.0)) <= 1e-4) else 2
                f0 = max(f0, int(math.ceil(trk.times[j] - 1e-6)) + extra)
        f0 = max(f0, self.tl.fw + 1)
        return f0 if f0 <= n - 3 else None

    def _fk_recovery(self, ctx, last, infos, f0):
        """f0'dan klip sonuna: silah tutan kollarin eklem donusleri f0 pozundan ILK karenin pozuna
        kuresel ara degerle gider (klip basladigi pozda biter). Bicak yolu bunun sonucudur; plan
        kaydi gercek cerceveyle guncellenir. Iki elli tutusta sol el her karede yeniden GripOff'a cozulur.
        """
        n, rig = self.tl.n, self.rig
        sides = ["R"] + (["L"] if self.grip == "dual" else [])
        keys = {}
        for sd in sides:
            for b in self.ARM_CHAIN:
                name = bn(tr.side_name(sd) + b)
                q0 = ctx[f0][0].basis[name].to_quaternion()
                q1 = ctx[0][0].basis[name].to_quaternion()
                if q0.dot(q1) < 0.0:
                    q1.negate()
                keys[name] = (q0, q1)
        m0 = 0.0 if self.main.hard else 0.9          # yumusak durusta bicak hala hareketli: hiz surekli kalsin
        prev_mid = self.prev_elbow.get("L")
        if self.grip == "twoHand":
            prev_mid = (ctx[f0][0].world[bn("LeftForeArm")].translation).copy()
        for f in range(f0 + 1, n + 1):
            pose, chest = ctx[f]
            self.frame_now = f
            u = hermite01((f - f0) / float(n - f0), m0, 0.0)
            for sd in sides:
                for b in self.ARM_CHAIN:
                    name = bn(tr.side_name(sd) + b)
                    q0, q1 = keys[name]
                    pose.set_basis(name, q0.slerp(q1, u).to_matrix().to_4x4())
            info = infos[f]
            info["fk"] = True
            wm = pose.world[bn("RightHand")] @ self.sock["R"]
            last[f]["main"] = wm
            if self.grip == "dual":
                last[f]["off"] = pose.world[bn("LeftHand")] @ self.sock["L"]
            elif self.grip == "twoHand":
                tgt = wm @ Matrix.Translation(self.parts["main"]["gripOff"]) @ self.sock["L"].inverted()
                best = self._arm_best(pose, "L", chest, tgt, use_prev=False, prev_mid_override=prev_mid)
                self._solve_arm(pose, "L", chest, tgt, info, best=best)
                prev_mid = best[1][0]
            for sd in sides:
                sn = tr.side_name(sd)
                hm = pose.world[bn(sn + "Hand")]
                axis = hm.translation - pose.world[bn(sn + "ForeArm")].translation
                info["wrist" + sd] = round(math.degrees(tr.angle_between(axis, tr.rot3(hm) @ self.fore_in_hand[sd])), 2)
                info["foreTwist" + sd] = round(self._twist_of(pose, sd), 2)
                info["miss" + sd] = 0.0

    def _twist_of(self, pose, sd):
        """Verilen pozda elin on kol ekseni etrafindaki burulmasi (derece; dirsek mentesesine gore)."""
        sn = tr.side_name(sd)
        ch = self.arm[sd]
        sh = pose.world[bn(sn + "Arm")].translation
        mid = pose.world[bn(sn + "ForeArm")].translation
        end = pose.world[bn(sn + "Hand")].translation
        nrm = (end - sh)
        nrm = nrm.normalized() if nrm.length > 1e-6 else Vector((0, 0, -1))
        u = perp(mid - sh, nrm)
        u = u.normalized() if u.length > 1e-6 else tr.any_perp(nrm)
        k = nrm.cross(u).normalized()
        axis = (end - mid).normalized()
        fore_rot = tr.basis_yk(end - mid, k) @ tr.basis_yk(ch["y2"], ch["k"]).transposed() @ self.rig.rest_rot[bn(sn + "ForeArm")]
        tw = tr.twist_angle(pose.rot(sn + "Hand") @ self.hand_in_fore[sd].transposed() @ fore_rot.transposed(), axis)
        return math.degrees(tw)

    def _prep_shoulders(self, f, pose, chest):
        self.frame_now = f
        self._shoulder(pose, "R", chest, self.main.pos[f])
        if self.grip == "twoHand":
            self._shoulder(pose, "L", chest, self.main.pos[f] + self.main.dir[f] * self.parts["main"]["gripOff"].z)
        elif self.grip == "dual":
            self._shoulder(pose, "L", chest, self.off.pos[f])

    def _plan_comfort(self, ctx):
        """Rahat kenar yonunu butun klip icin secer (Viterbi) ve onbellege yazar."""
        n = self.tl.n
        jobs = [(self.main, "R")] + ([(self.off, "L")] if self.grip == "dual" else [])
        for f in range(n + 1):
            self._prep_shoulders(f, ctx[f][0], ctx[f][1])
        for trk, side in jobs:
            tables = []
            for f in range(n + 1):
                self.frame_now = f
                tables.append(self._comfort(f, trk, side, ctx[f][0], ctx[f][1], table=True))
            home = min(tables[0], key=lambda e: e[0])[1]      # klip sonu baslangic tutusuna donsun
            unary = []
            for f in range(n + 1):
                pull = smoothstep(0.65 * n, 0.95 * n, f)
                z = trk.dir[f]
                h = perp(home, z)
                h = h.normalized() if h.length > 1e-6 else None
                # vurus penceresinde kenar kesis yonune cevrilir: rahat yon orada kesise yakin daldan secilsin
                w = trk.w[f]
                x_cut = tr.rot3(trk.frame(f)).col[0] if w > 0.0 else None
                row = []
                for c, x in tables[f]:
                    if h is not None and pull > 0.0:
                        c += 6.0 * pull * (1.0 - x.dot(h))
                    if x_cut is not None:
                        c += 2.0 * w * (1.0 - x.dot(x_cut))
                    row.append(c)
                unary.append(row)

            def trans(f, i, j, tables=tables):
                return self.ROLL_SMOOTH * (1.0 - tables[f - 1][i][1].dot(tables[f][j][1]))

            path = viterbi(unary, trans)
            chosen = [tables[f][path[f]][1] for f in range(n + 1)]
            for f in range(n + 1):
                self.frame_now = f
                self.comfort_cache.pop((trk.label, f), None)
                self._comfort(f, trk, side, ctx[f][0], ctx[f][1], around=chosen[f],
                              nxt=chosen[f + 1] if f < n else None)

    def _plan_arm(self, ctx, all_targets, s):
        """Dirsek acisini butun klip icin secer (Viterbi). Donus: kare basina (maliyet, cozum)."""
        n = self.tl.n
        tables = []
        for f in range(n + 1):
            self.frame_now = f
            tables.append(self._arm_best(ctx[f][0], s, ctx[f][1], all_targets[f][s], steps=48, refine=0,
                                         use_prev=False, table=True))
        unary = [[e[1] for e in row] for row in tables]

        def trans(f, i, j):
            return self.ELBOW_SMOOTH * ((tables[f - 1][i][2][0] - tables[f][j][2][0]).length / 0.16) ** 2

        path = viterbi(unary, trans)
        out, prev_mid = [], None
        for f in range(n + 1):
            self.frame_now = f
            theta = tables[f][path[f]][0]
            best = self._arm_best(ctx[f][0], s, ctx[f][1], all_targets[f][s], steps=48, refine=8, use_prev=False,
                                  around=theta, prev_mid_override=prev_mid)
            prev_mid = best[1][0]
            out.append(best)
        return out

    def solve_all(self):
        """Butun kareler. Donus: (kare basina basis sozlukleri, tani listesi)."""
        n = self.tl.n
        self._auto_edge()
        hips, leans = [], []
        for f in range(n + 1):
            h, l = self._correct(f)
            hips.append(h)
            leans.append(l)
        hips, leans = gauss_smooth(hips, 1.0), gauss_smooth(leans, 1.0)
        # tutus kaydirmasi zamanda yumusatilir (kare kare sicramasin); ilk ve son kare ayni kalir
        self.grip_shift_max = 0.0
        for trk in [self.main] + ([self.off] if self.off is not None else []):
            raw = [trk.pos[f] - trk.shift[f] for f in range(n + 1)]
            sm = gauss_smooth(trk.shift, 1.2)
            sm[-1] = sm[0] = (sm[0] + sm[-1]) * 0.5
            for f in range(n + 1):
                trk.shift[f] = sm[f]
                trk.pos[f] = raw[f] + sm[f]
                self.grip_shift_max = max(self.grip_shift_max, sm[f].length)
        self.comfort_cache = {}
        frames, infos = [], []
        self.plan = []
        # Son gecis iki asamalidir; ikisi de BUTUN klip uzerinde dinamik programlamayla secilir
        # (kare kare acgozlu secim, iki rahat dal arasinda tek karede sicrayabiliyordu):
        #   A) vurus penceresi disindaki rahat kenar yonu (bicak ekseni etrafinda roll)
        #   B) dirsegin omuz-bilek ekseni etrafindaki acisi
        ctx = [self._core(f, hips[f], leans[f], self.sig["twist"][f]) for f in range(n + 1)]
        self._plan_comfort(ctx)
        all_targets, last = [], []
        for f in range(n + 1):
            pose, chest = ctx[f]
            all_targets.append(self._hand_targets(f, pose, chest))
            last.append(dict(self.last_frames))
        arm_path = {s: self._plan_arm(ctx, all_targets, s) for s in "RL" if s in all_targets[0]}
        for f in range(n + 1):
            pose, chest = ctx[f]
            self.frame_now = f
            info = {"frame": f}
            targets = all_targets[f]
            self.last_frames = last[f]
            x_now = tr.rot3(self.last_frames["main"]).col[0]
            x_cut = tr.rot3(self.main.frame(f)).col[0]
            info["edgeOff"] = round(math.degrees(tr.angle_between(x_now, x_cut)), 1)
            info["rollW"] = round(self.main.w[f], 2)
            for s in "RL":
                if s in targets:
                    self._solve_arm(pose, s, chest, targets[s], info, best=arm_path[s][f])
                else:
                    self._shoulder(pose, s, chest, None)
                    self._idle_arm(pose, s, chest, f, info)
            info["hip"] = [round(x, 4) for x in hips[f]]
            infos.append(info)
        # C) toparlanma: silah kollari poz-poz (eklem uzayinda) doner; bicak yolu IK ile zorlanmaz
        self.recovery_from = self._recovery_start()
        if self.recovery_from is not None:
            self._fk_recovery(ctx, last, infos, self.recovery_from)
        for f in range(n + 1):
            pose = ctx[f][0]
            self.plan.append(dict(last[f]))
            pose.fill(self.static)
            frames.append(pose.basis)
        return frames, infos


def viterbi(unary, trans):
    """unary[f][i] + trans(f, i_onceki, j) toplamini en kucuk yapan yol (kare basina secilen indis)."""
    n = len(unary)
    cost = list(unary[0])
    back = []
    for f in range(1, n):
        k_prev, k = len(cost), len(unary[f])
        new, arg = [0.0] * k, [0] * k
        for j in range(k):
            best_c, best_i = None, 0
            for i in range(k_prev):
                c = cost[i] + trans(f, i, j)
                if best_c is None or c < best_c:
                    best_c, best_i = c, i
            new[j], arg[j] = best_c + unary[f][j], best_i
        cost = new
        back.append(arg)
    j = min(range(len(cost)), key=lambda i: cost[i])
    path = [j]
    for arg in reversed(back):
        j = arg[j]
        path.append(j)
    path.reverse()
    return path


# =============================================================================
# Olcumler (bake SONRASI gercek pozlardan)
# =============================================================================

def seg_seg_distance(p1, q1, p2, q2):
    d1, d2, r = q1 - p1, q2 - p2, p1 - p2
    a, e, f = d1.dot(d1), d2.dot(d2), d2.dot(r)
    if a <= 1e-12 and e <= 1e-12:
        return (p1 - p2).length
    if a <= 1e-12:
        s, t = 0.0, clamp(f / e, 0.0, 1.0)
    else:
        c = d1.dot(r)
        if e <= 1e-12:
            t, s = 0.0, clamp(-c / a, 0.0, 1.0)
        else:
            b = d1.dot(d2)
            den = a * e - b * b
            s = clamp((b * f - c * e) / den, 0.0, 1.0) if den > 1e-12 else 0.0
            t = (b * s + f) / e
            if t < 0.0:
                t, s = 0.0, clamp(-c / a, 0.0, 1.0)
            elif t > 1.0:
                t, s = 1.0, clamp((b - c) / a, 0.0, 1.0)
    return ((p1 + d1 * s) - (p2 + d2 * t)).length


def body_capsules(rig, world):
    def head(n):
        return world[bn(n)].translation

    def tail(n):
        m = world[bn(n)]
        return m.translation + tr.rot3(m) @ Vector((0, rig.length[bn(n)], 0))

    caps = [
        ("govde", head("Hips"), tail("Spine2"), 0.135),
        ("bas", head("Head"), head("Head") + (tail("Head") - head("Head")) * 0.75, 0.095),
    ]
    for sn in ("Left", "Right"):
        caps.append(("ust bacak " + sn, head(sn + "UpLeg"), head(sn + "Leg"), 0.080))
        caps.append(("alt bacak " + sn, head(sn + "Leg"), head(sn + "Foot"), 0.055))
    return caps


def measure(rig, real, tl, sockets, weapons, solver, spec, tracks):
    """weapons: [(etiket, taraf, parca)], tracks: {etiket: BladeTrack}."""
    sp, n, fps = rig.space, tl.n, tl.fps
    blades = {}
    for label, side, part in weapons:
        hand = bn(tr.side_name(side) + "Hand")
        base, tip, frames = [], [], []
        for f in range(n + 1):
            w = real[f][hand] @ sockets[side]
            frames.append(w)
            base.append(w @ part["base"])
            tip.append(w @ part["tip"])
        blades[label] = {"base": base, "tip": tip, "frame": frames, "side": side, "part": part}
    main = blades["main"]
    dirs = [(tr.rot3(w) @ Vector((0, 0, 1))).normalized() for w in main["frame"]]
    sweep = sum(tr.angle_between(dirs[f], dirs[f + 1]) for f in range(tl.fw, tl.fa))
    speeds = []
    for f in range(n + 1):
        a, b = max(f - 1, 0), min(f + 1, n)
        speeds.append((main["tip"][b] - main["tip"][a]).length * fps / max(b - a, 1))
    peak_f = max(range(n + 1), key=lambda f: speeds[f])
    az, el = sp.az_el(dirs[tl.fw])
    key_imp = tracks["main"].keys[tracks["main"].ii]
    az_target = float(key_imp.get("az", 0.0))
    az_err = (az - az_target + 180.0) % 360.0 - 180.0
    dir_err = math.degrees(tr.angle_between(dirs[tl.fw], sp.direction(az_target, key_imp.get("el", 0.0))))
    hips = real[tl.fw][bn("Hips")].translation
    tipw = main["tip"][tl.fw]
    reach = math.hypot(tipw.x - hips.x, tipw.y - hips.y)
    reach_max = max(math.hypot(main["tip"][f].x - real[f][bn("Hips")].translation.x,
                               main["tip"][f].y - real[f][bn("Hips")].translation.y) for f in range(tl.fw, tl.fa + 1))
    # ayak kaymasi: kilitli araliklarda bilegin dunya konumu sapmasi
    slide = 0.0
    for s in "LR":
        foot = solver.feet[s]
        name = bn(tr.side_name(s) + "Foot")
        anchor = None
        for f in range(n + 1):
            if foot["planted"][f]:
                p = real[f][name].translation
                if anchor is None:
                    anchor = p.copy()
                slide = max(slide, (p - anchor).length)
            else:
                anchor = None
    # tutus hatasi: el soketi ile planlanan silah Grip noktasi arasi
    grip_err, grip_ang = 0.0, 0.0
    off_err = 0.0
    for f in range(n + 1):
        plan = solver.plan[f]["main"]
        w = main["frame"][f]
        grip_err = max(grip_err, (w.translation - plan.translation).length)
        grip_ang = max(grip_ang, tr.rot_diff_deg(w, plan))
        if spec.get("grip") == "twoHand":
            lw = real[f][bn("LeftHand")] @ sockets["L"]
            off_err = max(off_err, (lw.translation - (w @ main["part"]["gripOff"])).length)
        elif spec.get("grip") == "dual" and "off" in blades:
            plan_o = solver.plan[f]["off"]
            off_err = max(off_err, (blades["off"]["frame"][f].translation - plan_o.translation).length)
    # penetrasyon
    pen_frames, pen_detail = [], {}
    for f in range(n + 1):
        caps = body_capsules(rig, real[f])
        hit = False
        for label, b in blades.items():
            for cname, a, c, rad in caps:
                dist = seg_seg_distance(b["base"][f], b["tip"][f], a, c)
                if dist < rad:
                    hit = True
                    pen_detail.setdefault(cname, []).append(f)
        if hit:
            pen_frames.append(f)
    pose_diff = max(tr.rot_diff_deg(real[0][b], real[n][b]) for b in real[0])
    # bilek bukulmesi: gercek on kol ekseni ile elin anatomik notr yonu arasi (silah tutan eller)
    wrist_sides = ["R"] + (["L"] if spec.get("grip") in ("twoHand", "dual") else [])
    wrist = {sd: [] for sd in wrist_sides}
    for f in range(n + 1):
        for sd in wrist_sides:
            sn = tr.side_name(sd)
            hm = real[f][bn(sn + "Hand")]
            axis = hm.translation - real[f][bn(sn + "ForeArm")].translation
            wrist[sd].append(math.degrees(tr.angle_between(axis, tr.rot3(hm) @ solver.fore_in_hand[sd])))
    wrist_all = [max(wrist[sd][f] for sd in wrist_sides) for f in range(n + 1)]
    wrist_peak_f = max(range(n + 1), key=lambda f: wrist_all[f])
    # dikey hareket olculeri: yukselis acisi (el) kare kare
    els = [sp.az_el(d)[1] for d in dirs]
    trk = tracks["main"]
    cock_f = int(clamp(round(trk.times[trk.ii - 1]), 0, tl.fw))
    grip_c = [sp.to_char(w.translation) for w in main["frame"]]
    # kesen kenar: darbe karesinde gercek kenar (+x) kesis yonune mi bakiyor
    cut = perp(dirs[min(tl.fw + 1, n)] - dirs[max(tl.fw - 1, 0)], dirs[tl.fw])
    x_now = tr.rot3(main["frame"][tl.fw]).col[0]
    edge_err = math.degrees(tr.angle_between(x_now, cut)) if cut.length > 1e-6 else 0.0
    metrics = {
        "startEndPoseDiff": round(pose_diff, 2),
        "motionClass": MOTION_CLASS.get(spec.get("motion"), "other"),
        "cockFrame": cock_f,
        "elevationAtCock": round(els[cock_f], 2),
        "elevationAtActiveEnd": round(els[tl.fa], 2),
        "elevationSwing": round(abs(els[cock_f] - els[tl.fa]), 2),
        "elevationChangeFromImpact": round(abs(els[tl.fw] - els[tl.fa]), 2),
        "tipHeightAtImpact": round(sp.to_char(main["tip"][tl.fw]).z, 4),
        "gripHeightAtImpact": round(grip_c[tl.fw].z, 4),
        "gripAdvanceInActive": round(grip_c[tl.fa].y - grip_c[tl.fw].y, 4),
        "wristBendMax": round(wrist_all[wrist_peak_f], 1),
        "wristBendMaxFrame": wrist_peak_f,
        "wristBendAtImpact": round(wrist_all[tl.fw], 1),
        "wristBendPerHand": {sd: round(max(v), 1) for sd, v in wrist.items()},
        "trueEdgeLeads": bool(edge_err < 90.0),
        "edgeAlignErrorAtImpact": round(edge_err, 1),
        "reachMechanic": float(spec.get("mechanics", {}).get("reach", 0.0)),
        "sweepDegreesInActive": round(math.degrees(sweep), 2),
        "azimuthAtImpact": round(az, 2),
        "azimuthTarget": az_target,
        "azimuthError": round(az_err, 2),
        "elevationAtImpact": round(el, 2),
        "impactDirectionError": round(dir_err, 2),
        "tipSpeedPeakFrame": peak_f,
        "tipSpeedPeak": round(speeds[peak_f], 3),
        "tipSpeedAtImpact": round(speeds[tl.fw], 3),
        "reachAtImpact": round(reach, 4),
        "reachMaxInActive": round(reach_max, 4),
        "reachGap": round(float(spec.get("mechanics", {}).get("reach", 0.0)) - reach, 4),
        "footSlideMax": round(slide, 5),
        "gripErrorMax": round(grip_err, 5),
        "gripAngleErrorMax": round(grip_ang, 3),
        "offGripErrorMax": round(off_err, 5),
        "penetrationFrames": len(pen_frames),
        "penetrationFrameList": pen_frames,
        "penetrationParts": {k: sorted(set(v)) for k, v in pen_detail.items()},
    }
    return metrics, blades, speeds


def acceptance(metrics, spec, tl):
    """SOZLESMELER bolum 4 kabul esikleri. level: error (basarisiz), warn (uyari), info (bilgi)."""
    mech = spec.get("mechanics", {})
    arc = float(mech.get("arcDegrees", 0.0))
    peak = metrics["tipSpeedPeakFrame"]
    cls = metrics["motionClass"]
    checks = []

    def chk(name, ok, value, limit, note, level="error"):
        checks.append({"name": name, "ok": bool(ok), "value": value, "limit": limit, "note": note, "level": level})

    chk("azimuthAtImpact", abs(metrics["azimuthError"]) <= LIMIT_AZIMUTH, metrics["azimuthError"], LIMIT_AZIMUTH,
        "darbe karesinde azimut sapmasi (derece)")
    if cls == "horizontal":
        chk("sweepInActive", metrics["sweepDegreesInActive"] > LIMIT_SWEEP_RATIO * arc, metrics["sweepDegreesInActive"],
            round(LIMIT_SWEEP_RATIO * arc, 2), "yatay hareket: etkin evrede supurme > arcDegrees %70")
    elif cls == "vertical":
        chk("elevationSwing", metrics["elevationSwing"] >= LIMIT_ELEVATION_SWING, metrics["elevationSwing"], LIMIT_ELEVATION_SWING,
            "dikey hareket: kurulum sonu (kare %d) ile etkin evre sonu arasinda yukselis acisi degisimi" % metrics["cockFrame"])
        chk("impactLevel", abs(metrics["elevationAtImpact"]) <= LIMIT_IMPACT_LEVEL, metrics["elevationAtImpact"], LIMIT_IMPACT_LEVEL,
            "dikey hareket: darbe karesinde bicak yataya +-20 derece")
        chk("sweepInActive", True, metrics["sweepDegreesInActive"], None,
            "dikey harekette arcDegrees (yatay vurus yayi) uygulanmaz", "info")
        chk("tipHeightAtImpact", True, metrics["tipHeightAtImpact"], None,
            "darbe karesinde bicak ucunun yerden yuksekligi (m): hedef hizasi", "info")
    elif cls == "thrust":
        chk("thrustAdvance", metrics["gripAdvanceInActive"] >= LIMIT_THRUST_ADVANCE, metrics["gripAdvanceInActive"], LIMIT_THRUST_ADVANCE,
            "saplama: etkin evrede tutus noktasinin ileri gidisi (m)")
        chk("sweepInActive", True, metrics["sweepDegreesInActive"], None, "saplamada supurme olcutu uygulanmaz", "info")
    else:
        chk("sweepInActive", True, metrics["sweepDegreesInActive"], None,
            "bu hareket turu icin supurme/dikey/saplama olcutu tanimli degil", "info")
    chk("tipSpeedPeak", (tl.fw - LIMIT_PEAK_FRAMES) <= peak <= tl.fa, peak, [tl.fw - LIMIT_PEAK_FRAMES, tl.fa],
        "en yuksek uc hizi etkin evrede ya da hemen oncesinde")
    chk("footSlide", metrics["footSlideMax"] < LIMIT_FOOT_SLIDE, metrics["footSlideMax"], LIMIT_FOOT_SLIDE, "kilitli ayak kaymasi (m)")
    chk("gripError", metrics["gripErrorMax"] < LIMIT_GRIP and metrics["offGripErrorMax"] < LIMIT_GRIP,
        max(metrics["gripErrorMax"], metrics["offGripErrorMax"]), LIMIT_GRIP, "tutus hatasi (m)")
    chk("penetration", metrics["penetrationFrames"] == 0, metrics["penetrationFrames"], 0, "bicagin govdeyi kestigi kare sayisi")
    wb = metrics["wristBendMax"]
    chk("wristBend", wb <= LIMIT_WRIST_FAIL, wb, LIMIT_WRIST_FAIL, "bilek bukulmesi (derece); 60 ustu basarisiz (kare %d)" % metrics["wristBendMaxFrame"])
    chk("wristBendComfort", wb <= LIMIT_WRIST_WARN, wb, LIMIT_WRIST_WARN, "bilek bukulmesi 45 derecenin altinda olmali (uyari)", "warn")
    chk("visualReach", True, metrics["reachAtImpact"], metrics["reachMechanic"],
        "gorsel erisim (kalca izdusumu -> uc, yatay); mekanik erisimle fark %.2f m bilgidir, zorlanmaz" % metrics["reachGap"], "info")
    chk("trueEdgeLeads", metrics["trueEdgeLeads"], metrics["edgeAlignErrorAtImpact"], 90.0,
        "darbede gercek keskin kenar (+x) kesis yonunde; tek agizli silah sirtiyla kesmemeli", "warn")
    return checks


# =============================================================================
# Onizleme
# =============================================================================

DIGITS = {
    "0": "111101101101111", "1": "010110010010111", "2": "111001111100111", "3": "111001111001111",
    "4": "101101111001001", "5": "111100111001111", "6": "111100111101111", "7": "111001001001001",
    "8": "111101111101111", "9": "111101111001111",
}
PHASE_COLOR = {"windup": (0.55, 0.60, 0.72), "active": (1.0, 0.30, 0.30), "recovery": (0.25, 0.80, 0.90)}


def draw_number(arr, text, x, y, scale, color):
    """arr: (h, w, 4) numpy, koken sol-alt. (x, y) sol-ust kose (ustten piksel)."""
    h = arr.shape[0]
    for ch in str(text):
        bits = DIGITS.get(ch)
        if bits:
            for r in range(5):
                for c in range(3):
                    if bits[r * 3 + c] == "1":
                        y0 = h - (y + (r + 1) * scale)
                        arr[max(y0, 0):max(y0 + scale, 0), x + c * scale:x + (c + 1) * scale, :3] = color
        x += 4 * scale


def stamp_tile(path, frame, phase, is_impact):
    import numpy as np
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    arr = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    col = PHASE_COLOR[phase]
    arr[h - 10:h, :, :3] = col
    if is_impact:
        arr[h - 22:h - 10, :, :3] = (1.0, 0.85, 0.2)
    arr[h - 60:h - 26, 8:8 + 4 * 6 * 2 + 4, :3] *= 0.25
    draw_number(arr, "%02d" % frame, 12, 30, 6, (1.0, 1.0, 1.0))
    img.pixels = arr.ravel().tolist()
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)


def strip_frames(tl):
    fs = [0, int(round(tl.fw * 0.5)), max(tl.fw - 2, 0), tl.fw - 1, tl.fw, tl.fa,
          int(round(tl.fa + (tl.n - tl.fa) * 0.5)), tl.n]
    return [clamp(int(f), 0, tl.n) for f in fs]


def render_previews(rig, scene, tl, clip, blades, preview_dir, tile_dir, extra_frames=None):
    sp = rig.space
    engine = tb.set_engine(scene, 16)
    sword = bpy.data.objects.get(tr.SWORD_NAME)
    if sword:                                   # eski kilic yalniz gizlenir; soket tanimina girmez
        sword.hide_render = True
        sword.hide_viewport = True
    for o in scene.objects:
        if o.type == 'CAMERA':
            o.hide_render = True
    far = 1.0
    for b in blades.values():
        for p in b["tip"] + b["base"]:
            c = sp.to_char(p)
            far = max(far, math.hypot(c.x, c.y - 0.15), abs(c.z - 0.95) * 1.15)
    center = sp.point((0.0, 0.15, 0.95))
    scale = max(2.5, min(1.72 * far + 0.25, 4.4))
    cams = {
        "oyun": tb.add_camera("TB_Cam_Oyun", center + sp.vec((0.55, 1.0, 0.95)).normalized() * 8.0, center, ortho_scale=scale),
        "yan": tb.add_camera("TB_Cam_Yan", center + sp.vec((1.0, 0.10, 0.10)).normalized() * 8.0, center, ortho_scale=scale),
    }
    frames = strip_frames(tl)
    os.makedirs(tile_dir, exist_ok=True)
    out = {"engine": engine, "frames": frames}
    for view, cam in cams.items():
        tiles = []
        for i, f in enumerate(frames):
            scene.frame_set(f)
            path = os.path.join(tile_dir, "%s_%s_%d_f%02d.png" % (clip, view, i, f))
            tb.render_to(path, cam, (560, 560), scene)
            stamp_tile(path, f, tl.phase(f) if f != tl.fw else "active", f == tl.fw)
            tiles.append(path)
        sheet = os.path.join(preview_dir, "%s_%s.png" % (clip, view))
        tb.contact_sheet(tiles, sheet, columns=4)
        out[view] = os.path.basename(sheet)
    for f in (extra_frames or []):
        scene.frame_set(int(f))
        for view, cam in cams.items():
            tb.render_to(os.path.join(tile_dir, "%s_%s_ek_f%02d.png" % (clip, view, f)), cam, (720, 720), scene)
    return out


def draw_trajectory(path, rig, tl, blades, real, spec, speeds, tracks=None):
    """Ustten (sag-ileri) ve yandan (ileri-yukari) bicak ucu izi; mekanik yay ustte cizili."""
    import numpy as np
    sp = rig.space
    size = 720
    img = np.zeros((size, size * 2, 4), dtype=np.float32)
    img[..., :3] = (0.035, 0.035, 0.05)
    img[..., 3] = 1.0
    mech = spec.get("mechanics", {})
    arc, reach = float(mech.get("arcDegrees", 0.0)), float(mech.get("reach", 0.0))
    ext = 0.5
    for b in blades.values():
        for p in b["tip"]:
            c = sp.to_char(p)
            ext = max(ext, abs(c.x), abs(c.y), abs(c.z - 1.0))
    ext = max(ext, reach) * 1.12 + 0.1
    ppm = (size * 0.5 - 8) / ext

    def top(c):
        return size * 0.5 + c.x * ppm, size * 0.5 + c.y * ppm

    def side(c):
        return size + size * 0.5 + c.y * ppm, size * 0.5 + (c.z - 1.0) * ppm

    def dot(xy, r, col):
        x, y = int(round(xy[0])), int(round(xy[1]))
        x0, x1, y0, y1 = max(x - r, 0), min(x + r + 1, size * 2), max(y - r, 0), min(y + r + 1, size)
        if x0 >= x1 or y0 >= y1:
            return
        yy, xx = np.ogrid[y0:y1, x0:x1]
        mask = (xx - x) ** 2 + (yy - y) ** 2 <= r * r
        img[y0:y1, x0:x1, :3][mask] = col

    def line(a, b, r, col):
        steps = int(max(abs(b[0] - a[0]), abs(b[1] - a[1]))) + 1
        for i in range(steps + 1):
            u = i / steps
            dot((a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u), r, col)

    grid = (0.10, 0.10, 0.14)
    for proj, cz in ((top, 0.0), (side, 1.0)):
        k = -int(ext)
        while k <= int(ext):
            a = proj(Vector((k, -ext, cz))) if proj is top else proj(Vector((0, k, 1.0 - ext)))
            b = proj(Vector((k, ext, cz))) if proj is top else proj(Vector((0, k, 1.0 + ext)))
            line(a, b, 0, grid)
            a = proj(Vector((-ext, k, cz))) if proj is top else proj(Vector((0, -ext, 1.0 + k)))
            b = proj(Vector((ext, k, cz))) if proj is top else proj(Vector((0, ext, 1.0 + k)))
            line(a, b, 0, grid)
            k += 1
    img[:, size - 1:size + 1, :3] = (0.2, 0.2, 0.26)
    # mekanik yay (ustten): ileri eksen etrafinda arcDegrees, ic yaricap 0.25, dis yaricap reach
    if arc > 0 and reach > 0:
        yel = (0.95, 0.80, 0.20)
        half = math.radians(arc * 0.5)
        steps = 64
        prev_o = prev_i = None
        for i in range(steps + 1):
            a = -half + 2 * half * i / steps
            po = top(Vector((math.sin(a) * reach, math.cos(a) * reach, 0)))
            pi_ = top(Vector((math.sin(a) * 0.25, math.cos(a) * 0.25, 0)))
            if prev_o:
                line(prev_o, po, 1, yel)
                line(prev_i, pi_, 0, yel)
            prev_o, prev_i = po, pi_
        for a in (-half, half):
            line(top(Vector((math.sin(a) * 0.25, math.cos(a) * 0.25, 0))), top(Vector((math.sin(a) * reach, math.cos(a) * reach, 0))), 0, yel)
        line(side(Vector((0, 0.25, 0.0))), side(Vector((0, reach, 0.0))), 1, yel)
    # zemin ve govde
    line(side(Vector((0, -ext, 0.0))), side(Vector((0, ext, 0.0))), 0, (0.3, 0.3, 0.36))
    hips = sp.to_char(real[tl.fw][bn("Hips")].translation)
    head = sp.to_char(real[tl.fw][bn("Head")].translation)
    dot(top(hips), int(0.14 * ppm), (0.20, 0.20, 0.28))
    line(top(hips), top(hips + Vector((0, 0.3, 0))), 1, (0.5, 0.5, 0.6))
    line(side(Vector((0, hips.y, 0))), side(hips), 2, (0.20, 0.20, 0.28))
    line(side(hips), side(head), 3, (0.20, 0.20, 0.28))
    dot(side(head + Vector((0, 0, 0.12))), int(0.10 * ppm), (0.20, 0.20, 0.28))
    # bicak izleri
    for label, b in blades.items():
        dim = 1.0 if label == "main" else 0.6
        for proj in (top, side):
            for f in range(tl.n + 1):
                col = tuple(c * dim for c in PHASE_COLOR[tl.phase(f) if f != tl.fw else "active"])
                tc, bc = sp.to_char(b["tip"][f]), sp.to_char(b["base"][f])
                if f in (0, tl.fw, tl.fa, tl.n) or tl.fw - 3 <= f <= tl.fa:
                    line(proj(bc), proj(tc), 0, tuple(c * 0.55 for c in col))
                if f > 0:
                    line(proj(sp.to_char(b["tip"][f - 1])), proj(tc), 1, col)
                    line(proj(sp.to_char(b["base"][f - 1])), proj(bc), 0, tuple(c * 0.6 for c in col))
            for f in range(tl.n + 1):
                tc = sp.to_char(b["tip"][f])
                col = PHASE_COLOR[tl.phase(f) if f != tl.fw else "active"]
                dot(proj(tc), 3, tuple(c * dim for c in col))
            imp = sp.to_char(b["tip"][tl.fw])
            dot(proj(imp), 8, (1.0, 0.85, 0.2))
            dot(proj(imp), 5, (1.0, 1.0, 1.0))
            dot(proj(sp.to_char(b["tip"][0])), 5, (0.3, 1.0, 0.4))
    # planlanan yol (kare alti ornekleme): oyun kareler arasini buna yakin doldurur
    for label, trk in (tracks or {}).items():
        length = blades[label]["part"]["length"] if label in blades else 1.0
        for proj in (top, side):
            prev = None
            for i in range(int(trk.times[trk.ie] * 8) + 1):
                pos, dire = trk.eval(i / 8.0)
                cur = proj(sp.to_char(pos + dire * length))
                if prev is not None:
                    line(prev, cur, 0, (0.75, 0.75, 0.80))
                prev = cur
    main = blades["main"]
    for proj in (top, side):
        for f in range(0, tl.n + 1):
            if f % 2 == 0 or f in (tl.fw, tl.fa):
                x, y = proj(sp.to_char(main["tip"][f]))
                draw_number(img, str(f), int(x) + 7, int(size - y) - 6, 2, (0.85, 0.85, 0.9))
    out = bpy.data.images.new("yorunge", width=size * 2, height=size, alpha=True)
    out.pixels = img.ravel().tolist()
    out.filepath_raw = path
    out.file_format = 'PNG'
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    out.save()
    bpy.data.images.remove(out)
    return path


def render_hand_closeup(rig, scene, sockets, side, out_path, tile_dir, tag):
    """Elin yakin cekimi, 4 aci (soket cercevesine gore): avuc ici, el sirti, topuz ucundan, bicak tarafindan.

    Soru: kabza avucun icinde mi, parmaklar kabzayi sariyor mu, kabza bilegin/on kolun icinden geciyor mu.
    Sahne o anki karede ve pozda cekilir.
    """
    tb.set_engine(scene, 16)
    sword = bpy.data.objects.get(tr.SWORD_NAME)
    if sword:
        sword.hide_render = True
        sword.hide_viewport = True
    bpy.context.view_layer.update()
    hand = rig.arm.matrix_world @ rig.arm.pose.bones[bn(tr.side_name(side) + "Hand")].matrix
    w = hand @ sockets[side]
    r = tr.rot3(w)
    x, y, z = r.col[0].copy(), r.col[1].copy(), r.col[2].copy()
    palm = y if side == "R" else -y          # sag elde y = +avuc normali, sol elde tersi (ayna)
    center = w.translation + z * 0.01
    views = [("avuc", palm + z * 0.25 - x * 0.15), ("sirt", -palm + z * 0.2 + x * 0.15),
             ("topuz", -z + palm * 0.55 - x * 0.45), ("ustten", z + palm * 0.6 + x * 0.25)]
    sun_data = bpy.data.lights.new("TB_ElIsigi", 'SUN')
    sun_data.energy = 3.0
    sun = bpy.data.objects.new("TB_ElIsigi", sun_data)
    scene.collection.objects.link(sun)
    tiles = []
    os.makedirs(tile_dir, exist_ok=True)
    for name, d in views:
        d = d.normalized()
        # kamera ele yakin durur: araya govde ya da palto girmesin
        cam = tb.add_camera("TB_Cam_El_" + name, center + d * 0.30, center, ortho_scale=0.36)
        cam.data.clip_start = 0.005
        sun.location = center + d * 3.0 + Vector((0, 0, 1.0))
        tb.look_at(sun, center)
        path = os.path.join(tile_dir, "%s_el%s_%s.png" % (tag, side, name))
        tb.render_to(path, cam, (640, 640), scene)
        tiles.append(path)
        bpy.data.objects.remove(cam)
    bpy.data.objects.remove(sun)
    tb.contact_sheet(tiles, out_path, columns=4)
    return out_path


def handle_clearance(rig, world, sockets, side, part):
    """Kabzanin (topuz ucu -> bicak tabani) bilege ve on kola en kisa uzakligi (m)."""
    sn = tr.side_name(side)
    w = world[bn(sn + "Hand")] @ sockets[side]
    z = (tr.rot3(w) @ Vector((0, 0, 1))).normalized()
    a = w.translation + z * part["pommelZ"]
    b = w.translation + z * part["base"].z
    wrist = world[bn(sn + "Hand")].translation
    elbow = world[bn(sn + "ForeArm")].translation
    return {"wrist": seg_seg_distance(a, b, wrist, wrist), "forearm": seg_seg_distance(a, b, elbow, wrist + (elbow - wrist) * 0.12)}


def grip_check(args):
    """Yalniz tutus: dinlenme pozu + yumruk + silah. Yakin cekim tabakasi ve sayilar."""
    scene = bpy.context.scene
    arm = bpy.data.objects.get(tr.ARM_NAME)
    if arm is None:
        raise RuntimeError("Sahne hero_esik.blend degil: %s bulunamadi" % tr.ARM_NAME)
    arm.animation_data_clear()
    scene.frame_set(0)
    bpy.context.view_layer.update()
    rig = tr.Rig(arm)
    sockets = tr.calibrate_sockets(rig)
    weapon_id = args.weapon_id
    parts = tr.append_weapon(tr.weapon_blend_path(args.weapons_dir, weapon_id), weapon_id)
    radius = parts["main"]["gripRadius"]
    report = {}
    static = {}
    static.update(tr.fist_pose(rig, "R", sockets["worldR"], 1.0, radius, report))
    static.update(tr.fist_pose(rig, "L", sockets["worldL"], 1.0, parts.get("off", parts["main"])["gripRadius"], report))
    # kollar one kaldirilir: el govdeden ve paltodan uzakta, her acidan gorunur
    pose = tr.Pose(rig)
    for name in rig.order:
        short = name[len(tr.PREFIX):]
        if short in ("RightArm", "LeftArm"):
            sgn = 1.0 if short == "RightArm" else -1.0
            lift = rig.space.yaw(sgn * math.radians(-20)) @ tr.rot_axis(rig.space.vec((1, 0, 0)), math.radians(62))
            pose.set_delta(short, lift)
        elif short in ("RightForeArm", "LeftForeArm"):
            pose.set_delta(short, tr.rot3(pose.world[bn(short.replace("ForeArm", "Arm"))]) @ rig.rest_rot[bn(short.replace("ForeArm", "Arm"))].transposed())
        else:
            pose.set_basis(name, static.get(name, Matrix.Identity(4)))
    for pb in arm.pose.bones:
        pb.rotation_mode = 'QUATERNION'
        pb.matrix_basis = pose.basis[pb.name]
    tr.attach_weapon(rig, parts["main"], "R", sockets["R"])
    sides = ["R"]
    if "off" in parts:
        tr.attach_weapon(rig, parts["off"], "L", sockets["L"])
        sides.append("L")
    bpy.context.view_layer.update()
    world = {pb.name: arm.matrix_world @ pb.matrix for pb in arm.pose.bones}
    preview_dir = args.preview_dir or os.path.join(STUDIO_WORK, "tmp", "grip")
    tile_dir = os.path.join(args.debug_dir or os.path.join(STUDIO_WORK, "tmp", "grip", "kareler"), weapon_id)
    os.makedirs(preview_dir, exist_ok=True)
    sheets = {}
    for s in sides:
        sheets[s] = render_hand_closeup(rig, scene, sockets, s, os.path.join(preview_dir, "tutus_%s_%s.png" % (weapon_id, s)),
                                        tile_dir, "tutus_" + weapon_id)
    palm = sockets["palmWorld"]["R"]
    blade = (tr.rot3(sockets["worldR"]) @ Vector((0, 0, 1))).normalized()
    fore = rig.dir("RightForeArm")
    return {
        "ok": True, "weaponId": weapon_id, "gripRadius": round(radius, 4), "constants": sockets["constants"],
        "handToMiddle1": round(sockets["handToMiddle1"], 4),
        "fingers": report, "sheets": sheets,
        "clearance": {s: {k: round(v, 4) for k, v in handle_clearance(rig, world, sockets, s, parts["main" if s == "R" else "off"]).items()} for s in sides},
        "bladeToForearmDeg": round(math.degrees(tr.angle_between(blade, fore)), 1),
        "bladeToPalmNormalDeg": round(math.degrees(tr.angle_between(blade, palm[0])), 1),
        "socket": {"rightHandLocal": [[round(v, 6) for v in row] for row in sockets["R"]],
                   "leftHandLocal": [[round(v, 6) for v in row] for row in sockets["L"]]},
    }


# =============================================================================
# Ana akis
# =============================================================================

def parse_args():
    ap = argparse.ArgumentParser(prog="anim_factory")
    ap.add_argument("--spec", default=None)
    ap.add_argument("--weapons-dir", required=True)
    ap.add_argument("--out-dir", default=None)
    ap.add_argument("--grip-check", action="store_true", help="yalniz tutus yakin cekimi (dinlenme pozu); --weapon-id ister")
    ap.add_argument("--weapon-id", default=None)
    ap.add_argument("--grip-preview", action="store_true", help="klipte darbe karesinde el yakin cekimi de uret")
    ap.add_argument("--preview-weapon", default=None, help="onizlemede baska bir silahla goster (tur katmani denemesi)")
    ap.add_argument("--preview-dir", default=None)
    ap.add_argument("--no-preview", action="store_true")
    ap.add_argument("--no-verify", action="store_true")
    ap.add_argument("--no-export", action="store_true", help="FBX/manifest yazma (yalniz deneme)")
    ap.add_argument("--debug-dir", default=None, help="ek kare ve tani ciktilari")
    ap.add_argument("--extra-frames", default="", help="buyuk ek kareler: 3,7,9")
    # V2 (tarifte "solver": 2 ya da tb.stance/1)
    ap.add_argument("--specs", default="", help="V2: tek surecte cok tarif (virgulle ayrilmis yol ya da glob)")
    ap.add_argument("--preview-root", default=None, help="V2: onizlemeler <kok>/<klip>/ altina yazilir")
    ap.add_argument("--views", default="on,oyun", help="V2: on, oyun, yan, arka")
    ap.add_argument("--tile", type=int, default=300, help="V2: karo boyu (piksel)")
    ap.add_argument("--tiles", type=int, default=40, help="V2: tabakadaki en cok karo")
    ap.add_argument("--no-video", action="store_true", help="V2: MP4 yazma")
    ap.add_argument("--model", default=None, help="V2: onizlemede kullanilacak karakter FBX'i (ayni 52 kemik)")
    ap.add_argument("--sequence", default=None, help="V2: gecis incelemesi tarifi (tb.sequence/1)")
    ap.add_argument("--clash", default=None, help="V2: iki karakterli carpisma tarifi (tb.clash/1)")
    return ap.parse_args(tb.script_args())


def is_v2(spec):
    return spec.get("schema") == "tb.stance/1" or int(spec.get("solver", 1)) >= 2


def build_v2(args):
    """V2 hatti: anim_v2 (donor govde + anatomik anahtar cozucu + hareketli inceleme)."""
    import glob

    import anim_v2
    args.verify = verify_export
    if args.sequence or args.clash:
        import anim_scene
        return anim_scene.run(args)
    paths = []
    for item in (args.specs.split(",") if args.specs else [args.spec]):
        paths += sorted(glob.glob(item)) or [item]
    stage = anim_v2.Stage(args.weapons_dir, args.model)
    results = []
    for p in paths:
        spec = tb.load_json(p)
        if not is_v2(spec):
            continue
        try:
            results.append(anim_v2.build_clip(stage, spec, args))
        except Exception as exc:
            traceback.print_exc()
            results.append({"ok": False, "clip": spec.get("clip"), "error": "%s: %s" % (type(exc).__name__, exc)})
    if len(results) == 1:
        return results[0]
    return {"ok": all(r.get("ok") for r in results), "clips": results}


def build(args):
    spec = tb.load_json(args.spec)
    if spec.get("schema") != "tb.move/1":
        raise ValueError("Beklenen sema tb.move/1, gelen: %s" % spec.get("schema"))
    clip = spec["clip"]
    scene = bpy.context.scene
    arm = bpy.data.objects.get(tr.ARM_NAME)
    if arm is None:
        raise RuntimeError("Sahne hero_esik.blend degil: %s bulunamadi" % tr.ARM_NAME)
    arm.animation_data_clear()
    scene.frame_set(0)
    bpy.context.view_layer.update()
    rig = tr.Rig(arm)
    sockets = tr.calibrate_sockets(rig)          # anatomik cekic tutusu; Hero_Sword'a bagli degil
    tl = Timeline(spec["timing"])
    style = dict(DEFAULT_STYLE, **spec.get("style", {}))
    grip = spec.get("grip", "oneHand")
    weapon_id = spec["weaponId"]
    parts = tr.append_weapon(tr.weapon_blend_path(args.weapons_dir, weapon_id), weapon_id)
    if "main" not in parts:
        raise RuntimeError("Silahta 'main' parcasi yok: %s" % weapon_id)

    main = BladeTrack(spec["bladeKeys"], tl, style, rig.space, "main")
    off = None
    if grip == "dual":
        if "off" not in parts:
            raise RuntimeError("dual tutus icin silahta 'off' parcasi yok: %s" % weapon_id)
        if not spec.get("offKeys"):
            raise ValueError("dual tutusta offKeys zorunlu")
        off = BladeTrack(spec["offKeys"], tl, style, rig.space, "off")
    tracks = {"main": main}
    if off is not None:
        tracks["off"] = off

    solver = BodySolver(rig, spec, tl, style, sockets, parts, main, off)
    frames, infos = solver.solve_all()

    tr.bake_action(rig, frames, clip)
    tag = clip
    shown = parts
    if args.preview_weapon and args.preview_weapon != weapon_id:
        # tur katmani denemesi: ayni klip baska bir silahla gosterilir (yalniz onizleme ve olcum; yazilmaz)
        shown = tr.append_weapon(tr.weapon_blend_path(args.weapons_dir, args.preview_weapon), args.preview_weapon)
        for part in parts.values():
            part["obj"].hide_render = True
            part["obj"].hide_viewport = True
        tag = "%s__%s" % (clip, args.preview_weapon)
        args.no_export = True
    weapons = [("main", "R", shown["main"])]
    tr.attach_weapon(rig, shown["main"], "R", sockets["R"])
    if grip == "dual" and "off" in shown:
        tr.attach_weapon(rig, shown["off"], "L", sockets["L"])
        weapons.append(("off", "L", shown["off"]))
    real = tr.sample_world(rig, scene, range(tl.n + 1))
    metrics, blades, speeds = measure(rig, real, tl, sockets, weapons, solver, spec, tracks)
    metrics["forearmTwistMax"] = round(max(max(abs(i.get("foreTwistR", 0.0)), abs(i.get("foreTwistL", 0.0))) for i in infos), 1)
    metrics["edgePlanErrorAtImpact"] = infos[tl.fw].get("edgeOff", 0.0)
    metrics["reachMissMax"] = round(max(max(i.get("missR", 0.0), i.get("missL", 0.0)) for i in infos), 5)
    metrics["gripShiftMax"] = round(solver.grip_shift_max, 4)
    checks = acceptance(metrics, spec, tl)

    sp = rig.space
    track_out = []
    for f in range(tl.n + 1):
        e = {"base": [round(c, 4) for c in sp.to_char(blades["main"]["base"][f])],
             "tip": [round(c, 4) for c in sp.to_char(blades["main"]["tip"][f])]}
        if "off" in blades:
            e["offBase"] = [round(c, 4) for c in sp.to_char(blades["off"]["base"][f])]
            e["offTip"] = [round(c, 4) for c in sp.to_char(blades["off"]["tip"][f])]
        track_out.append(e)

    warnings = main.warnings + (off.warnings if off else []) + solver.warnings
    manifest = {
        "schema": "tb.move.manifest/1",
        "clip": clip,
        "spec": spec,
        "length": round(tl.n / tl.fps, 6),
        "fps": tl.fps,
        "frameCount": tl.n,
        "impactFrame": tl.fw,
        "impactNormalized": round(tl.fw / tl.n, 6),
        "phases01": {"windupEnd": round(tl.fw / tl.n, 6), "activeEnd": round(tl.fa / tl.n, 6)},
        "timingFrames": {"windup": tl.fw, "active": tl.fa - tl.fw, "recovery": tl.n - tl.fa},
        "weaponId": weapon_id,
        "motion": spec.get("motion"),
        "layer": spec.get("layer"),
        "comboStep": spec.get("comboStep", 0),
        "attackId": spec.get("animationKey") or (clip.split("_")[-1] if spec.get("layer") == "weapon" else ""),
        "bladeTrack": track_out,
        "metrics": metrics,
        "acceptance": checks,
        "ok": all(c["ok"] for c in checks if c.get("level", "error") == "error"),
        "motionClass": metrics["motionClass"],
        "footStep": solver.step,
        "leadingEdge": {k: t.edge_sign for k, t in tracks.items()},
        "socket": {
            "definition": "anatomik cekic tutusu (SOZLESMELER bolum 3)",
            "constants": sockets["constants"],
            "rightHandLocal": [[round(v, 6) for v in row] for row in sockets["R"]],
            "leftHandLocal": [[round(v, 6) for v in row] for row in sockets["L"]],
        },
        "fist": solver.fist_report,
        "recovery": {"mode": "fk" if solver.recovery_from is not None else "ik", "fromFrame": solver.recovery_from},
        "previewWeapon": args.preview_weapon or weapon_id,
        "warnings": warnings,
        "generator": "Tools/AssetStudio/blender/anim_factory.py",
    }

    fbx_path = os.path.join(args.out_dir, clip + ".fbx")
    json_path = os.path.join(args.out_dir, clip + ".move.json")
    if not args.no_export:
        tr.export_clip_fbx(fbx_path, rig, scene, tl.n, clip, tl.fps)

    preview = None
    preview_dir = args.preview_dir or os.path.join(STUDIO_WORK, "tmp", "anim", clip)
    tile_dir = os.path.join(args.debug_dir or os.path.join(STUDIO_WORK, "tmp", "anim", "kareler"), clip)
    os.makedirs(preview_dir, exist_ok=True)
    traj = draw_trajectory(os.path.join(preview_dir, tag + "_yorunge.png"), rig, tl, blades, real, spec, speeds, tracks)
    preview = {"trajectory": os.path.basename(traj)}
    if not args.no_preview:
        extra = [int(x) for x in args.extra_frames.split(",") if x.strip()]
        preview.update(render_previews(rig, scene, tl, tag, blades, preview_dir, tile_dir, extra))
    if args.grip_preview:
        scene.frame_set(tl.fw)
        bpy.context.view_layer.update()
        sides = ["R"] + (["L"] if grip in ("twoHand", "dual") else [])
        preview["grip"] = [os.path.basename(render_hand_closeup(rig, scene, sockets, sd, os.path.join(preview_dir, "%s_tutus_%s.png" % (tag, sd)),
                                                                tile_dir, tag)) for sd in sides]
    manifest["preview"] = preview

    if args.debug_dir:
        os.makedirs(args.debug_dir, exist_ok=True)
        tb.save_json(os.path.join(args.debug_dir, clip + ".tani.json"), {"infos": infos, "speeds": [round(s, 3) for s in speeds]})

    if not args.no_verify and not args.no_export:
        manifest["exportCheck"] = verify_export(rig, scene, fbx_path, real, tl)
    if not args.no_export:
        tb.save_json(json_path, manifest)

    return {
        "ok": manifest["ok"], "clip": clip, "fbx": fbx_path, "manifest": json_path, "exported": not args.no_export,
        "frameCount": tl.n, "impactFrame": tl.fw, "impactNormalized": manifest["impactNormalized"],
        "metrics": {k: v for k, v in metrics.items() if k not in ("penetrationFrameList", "penetrationParts")},
        "failed": [c["name"] for c in checks if not c["ok"] and c.get("level", "error") == "error"],
        "warned": [c["name"] for c in checks if not c["ok"] and c.get("level") == "warn"],
        "penetrationParts": metrics["penetrationParts"],
        "preview": preview, "previewDir": preview_dir,
        "exportCheck": manifest.get("exportCheck"),
        "leadingEdge": manifest["leadingEdge"],
        "warnings": warnings,
    }


def verify_export(rig, scene, fbx_path, real, tl):
    """Yazilan FBX'i ve Hero.fbx'i iceri alip iskeleti ve animasyonu karsilastirir."""
    out = {}
    before = set(bpy.data.objects)
    try:
        clip_arm, _ = tr.import_fbx_armature(fbx_path)
        if clip_arm is None:
            return {"ok": False, "error": "FBX'te armatur yok"}
        out["clip"] = tr.compare_rest(rig, clip_arm)
        out["clip"].update(tr.compare_animation(real, clip_arm, scene))
        act = clip_arm.animation_data.action if clip_arm.animation_data else None
        out["clip"]["take"] = act.name if act else None
        if os.path.isfile(HERO_FBX):
            hero_arm, _ = tr.import_fbx_armature(HERO_FBX)
            if hero_arm is not None:
                other = tr.Rig(hero_arm)
                cmp_arm = tr.compare_rest(other, clip_arm)
                out["vsHeroFbx"] = cmp_arm
        ok = out["clip"]["restPosMax"] < 1e-3 and out["clip"]["animPosMax"] < 2e-3 and out["clip"]["animRotMaxDeg"] < 0.5
        if "vsHeroFbx" in out:
            v = out["vsHeroFbx"]
            ok = ok and v["restPosMax"] < 1e-3 and v["restRotMaxDeg"] < 0.1 and not v["missing"] and not v["extra"] and v["hierarchyMatch"]
        out["ok"] = bool(ok)
        for sec in ("clip", "vsHeroFbx"):
            if sec in out:
                for k, v in list(out[sec].items()):
                    if isinstance(v, float):
                        out[sec][k] = round(v, 6)
    except Exception as exc:  # dogrulama uretimi dusurmesin; hata gizlenmez
        out = {"ok": False, "error": "%s: %s" % (type(exc).__name__, exc)}
    for o in [o for o in bpy.data.objects if o not in before]:
        bpy.data.objects.remove(o)               # ayni surecte sonraki klip temiz sahnede calissin
    return out


def main():
    try:
        args = parse_args()
        if args.grip_check:
            if not args.weapon_id:
                raise ValueError("--grip-check icin --weapon-id gerekli")
            result = grip_check(args)
        else:
            if args.sequence or args.clash:
                result = build_v2(args)
            else:
                if not (args.spec or args.specs):
                    raise ValueError("--spec gerekli")
                v2 = bool(args.specs) or is_v2(tb.load_json(args.spec))
                if not v2 and not args.out_dir:
                    raise ValueError("--spec ve --out-dir gerekli")
                args.out_dir = args.out_dir or ""    # V2'de bos = AstralV2/Hero ya da AstralV2/Enemy
                result = build_v2(args) if v2 else build(args)
    except Exception as exc:
        traceback.print_exc()
        result = {"ok": False, "error": "%s: %s" % (type(exc).__name__, exc)}
    print("TB_RESULT " + json.dumps(result, ensure_ascii=False))


if __name__ == "__main__":
    main()
