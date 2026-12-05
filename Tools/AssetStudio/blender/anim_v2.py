"""TempoBlade Asset Studio - Animation Factory V2: tarif -> klip + olcum + hareketli inceleme.

Girdi: tb.move/1 ("solver": 2) saldirilari ve tb.stance/1 klipleri (bekleme, kosu, savunma, tepki,
atilma, carpisma). Cozucu anim_body.py, donor anim_donor.py, cizim anim_view.py. anim_factory.py
bu modulu cagirir; komut satiri degismez.
"""
import math
import os

import bpy
from mathutils import Vector

import anim_body as ab
import anim_character
import anim_view as av
import tb_common as tb
import tb_rig as tr
from tb_rig import bn, clamp, perp

HERE = os.path.dirname(os.path.abspath(__file__))
STUDIO_WORK = os.environ.get("TB_STUDIO_WORK", "D:/TempoBladeStudio")

# --- V2 sinirlari (hepsi manifestte acceptance[] altinda) ---------------------------------
LIMITS = {
    "forearmTwist": 85.0,        # derece, hata
    "elbowJump": 30.0,           # kare basina (60 fps) dirsek yonu degisimi, hata
    "elbowJumpWarn": 20.0,
    "footSlide": 0.01,           # m, kilitli top noktasi (dunya), hata
    "footSlideRun": 0.02,        # m, kosuda temas evresi (nominal hizda)
    "grip": 0.02,                # m
    "wristWarn": 46.0, "wristFail": 60.0,
    "handSpeedWarn": 4200.0,     # derece/sn, el kemiginin acisal hizi (savurusun tepe ani)
    "upperArmSpeedWarn": 3000.0,
    "spineSpeedWarn": 1250.0,
    "bladeFloor": 0.0,           # m, bicak ucunun en alcak noktasi
    "loopSeam": 1.0,             # derece, hata (dongu: ilk ve son kare)
    "loopVel": 1.8,              # dikiste eklem hizi sicramasi (derece/kare), uyari
    "comOut": 0.14,              # m, govde merkezi destek cokgeninin disinda (savurus sirasinda, uyari)
    "comOutEnd": 0.02,           # m, klip sonunda (hata): hamle dengede biter
    "legAngle": 62.0,            # derece, kalca-bilek dogrusunun dikeyle acisi (hata)
    "legAngleWarn": 56.0,
    "footMiss": 0.012,           # m, temas eden ayagin hedefine uzakligi: bacak yetismiyorsa temas sahtedir (hata)
    "contactHeight": 0.015,      # m, temas sayilan top noktasinin zeminden yuksekligi (hata)
    # oyun kamerasi ~80 px/m: 0,15 m/sn = karede 0,2 piksel; altindaki hareket gozle donmus gorunur
    "freezeHip": 0.12,           # m/sn; kalca VE omuzlar bu hizlarin altinda
    "freezeShoulder": 0.18,      #   freezeFrames kareden (60 fps) uzun kalirsa donmadir (hata)
    "freezeFrames": 3,
    "bridgePose": 5.0,           # derece, klip basi/sonu ile kopru pozu arasi en buyuk yerel fark (hata)
    "bridgeHip": 0.01,           # m
    "speedBand": (0.9, 1.15),    # Unity hiz carpani
    "selfHit": 0.030,            # m, gercek agda silah-govde / silah-kalkan kesisme derinligi (hata)
    "selfHitWarn": 0.012,
    # kalkan her karede: ustunun dikeyden, yuzunun karakterin onunden sapmasi (derece). Darbe/sendelemede yalniz uyari.
    "shieldTilt": 30.0, "shieldFront": 60.0,
    "retargetShield": 3.0, "retargetFoot": 0.02,    # eski iskelet zincirinden sonra: ek kalkan sapmasi (derece), ayak yuksekligi (m)
    "shieldFace": 40.0,          # derece, "face" istenen anda kalkan yuzunun hedeften sapmasi (hata)
    # toparlanmada govde VE bicak birlikte yavas: en uzun kesintisiz surenin toparlanmaya orani (uyari)
    "slowBody": 0.35, "slowTip": 0.9,
    # hiz tek basina yetmez: kucuk ileri geri hareket hizlidir ama poz bir yere gitmez. Noktalarin bu caplarin
    # (m) icinde birlikte kaldigi en uzun sure de "tutma"dir (oyun kamerasinda 80 px/m)
    "holdDiameter": {"Hips": 0.10, "LeftArm": 0.16, "RightArm": 0.16, "Head": 0.18, "tip": 0.40},
    "slowShare": {"light": 0.22, "medium": 0.28, "heavy": 0.28},
    "bladesGap": 0.012,          # m, cift silahta iki silah arasi
    "clashGap": 0.06,            # m, kilitte bicaklar arasi mesafe
    "azimuth": 12.0, "sweepRatio": 0.70, "elevationSwing": 70.0, "impactLevel": 20.0, "thrust": 0.25,
    "peakFrames": 2,
}
MOTION_CLASS = {
    "SlashRightToLeft": "horizontal", "SlashLeftToRight": "horizontal", "Spin": "horizontal",
    "Overhead": "vertical", "Slam": "vertical", "Rising": "vertical", "Thrust": "thrust", "Lunge": "thrust", "Bash": "bash",
}
COM_W = {"Hips": 0.22, "Spine2": 0.28, "Head": 0.08, "LeftUpLeg": 0.0, "LeftLeg": 0.14, "RightLeg": 0.14,
         "LeftForeArm": 0.05, "RightForeArm": 0.05, "LeftFoot": 0.02, "RightFoot": 0.02}


class Phases:
    def __init__(self, spec):
        t = spec["timing"]
        self.fps = int(t.get("fps", 60))
        self.loop = bool(t.get("loop", False))
        self.fw = self.fa = None
        if "windup" in t:
            self.fw = max(1, int(round(t["windup"] * self.fps)))
            self.fa = self.fw + max(1, int(round(t["active"] * self.fps)))
            self.n = self.fa + max(1, int(round(t["recovery"] * self.fps)))
        else:
            self.n = max(2, int(round(t["length"] * self.fps)))

    def at(self, x):
        """'start' | 'end' | 'impact' | '<evre>:<0-1>' | 0-1 orani (sayi) | 'f<kare>'."""
        if isinstance(x, (int, float)):
            return float(x) * self.n
        x = str(x).strip()
        if x == "start":
            return 0.0
        if x == "end":
            return float(self.n)
        if x == "impact":
            return float(self.fw)
        if x.startswith("f"):
            return float(x[1:])
        phase, _, frac = x.partition(":")
        u = float(frac)
        if phase == "windup":
            return u * self.fw
        if phase == "active":
            return self.fw + u * (self.fa - self.fw)
        if phase == "recovery":
            return self.fa + u * (self.n - self.fa)
        raise ValueError("Bilinmeyen 'at': %s" % x)

    def phase(self, f):
        if self.fw is None:
            return "loop" if self.loop else ""
        return "windup" if f < self.fw else ("active" if f <= self.fa else "recovery")


# =====================================================================================
# olcum
# =====================================================================================

def outside_hull(p, pts):
    """Noktanin dis bukey ortunun disina uzakligi (iceride 0)."""
    pts = sorted(set((round(x, 5), round(y, 5)) for x, y in pts))

    def cross(o, a, b):
        return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    hull = []
    for seq in (pts, pts[::-1]):
        part = []
        for q in seq:
            while len(part) >= 2 and cross(part[-2], part[-1], q) <= 0:
                part.pop()
            part.append(q)
        hull += part[:-1]
    if len(hull) >= 3 and all(cross(hull[i], hull[(i + 1) % len(hull)], p) >= -1e-9 for i in range(len(hull))):
        return 0.0
    best = 1e9
    for i in range(len(hull)):
        a, b = hull[i], hull[(i + 1) % len(hull)]
        dx, dy = b[0] - a[0], b[1] - a[1]
        u = clamp(((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / max(dx * dx + dy * dy, 1e-12), 0.0, 1.0)
        best = min(best, math.hypot(p[0] - a[0] - dx * u, p[1] - a[1] - dy * u))
    return best


def longest_hold(tracks, diameters, f0, f1):
    """Butun noktalarin kendi capinin icinde BIRLIKTE kaldigi en uzun aralik: (kare sayisi, ilk kare)."""
    best, where, a = 0, f0, f0
    for b in range(f0, f1 + 1):
        while a < b and any((tracks[k][b] - tracks[k][g]).length > d for k, d in diameters.items() for g in range(a, b)):
            a += 1
        if b - a > best:
            best, where = b - a, a
    return best, where


def weight_class(spec):
    if spec.get("weightClass"):
        return spec["weightClass"]
    if spec.get("weaponType") in ("Greatsword", "WarHammer") or spec.get("enemyType") == "Warden":
        return "heavy"
    return "light" if spec.get("weaponType") in ("DualBlades", "DualSwords") or spec.get("enemyType") == "Assassin" else "medium"


def ang_speed(real, bones, n, fps):
    out = {}
    for b in bones:
        v = [tr.rot_diff_deg(real[f][bn(b)], real[f + 1][bn(b)]) * fps for f in range(n)]
        out[b] = v
    return out


def measure(rig, real, ph, motion, weapons, spec, sockets):
    sp, n, fps = rig.space, ph.n, ph.fps
    m = {}
    blades = {}
    for label, side, part in weapons:
        hand = bn(tr.side_name(side) + "Hand")
        fr = [real[f][hand] @ sockets[side] for f in range(n + 1)]
        blades[label] = {"frame": fr, "base": [w @ part["base"] for w in fr], "tip": [w @ part["tip"] for w in fr],
                         "side": side, "part": part}
    series = {"speed": [0.0] * (n + 1), "twist": [0.0] * (n + 1)}
    # --- kollar
    wrist, twist, elbow_jump, jump_f = [0.0] * (n + 1), [0.0] * (n + 1), 0.0, 0
    jump_s = None
    per_side = {}
    for s in "RL":
        a = motion.arm[s]
        prev, tw_max = None, 0.0
        for f in range(n + 1):
            st = motion.states[s][f]
            twist[f] = max(twist[f], abs(st.pron))
            tw_max = max(tw_max, abs(st.pron))
            sn = a.sn
            sh, el, wr = (real[f][bn(sn + b)].translation for b in ("Arm", "ForeArm", "Hand"))
            armed = s == "R" or motion.grip in ("twoHand", "dual")
            if armed:
                fa = (wr - el).normalized()
                hd = tr.rot3(real[f][bn(sn + "Hand")]) @ (rig.rest_rot[bn(sn + "Hand")].transposed() @ a.y2)
                wrist[f] = max(wrist[f], math.degrees(tr.angle_between(fa, hd)))
            ax = wr - sh
            off = perp(el - sh, ax.normalized()) if ax.length > 1e-6 else Vector((0, 0, 0))
            chest = tr.rot3(real[f][bn("Spine2")]) @ rig.rest_rot[bn("Spine2")].transposed()
            if off.length > 0.07:
                d = chest.transposed() @ off.normalized()
                if prev is not None and prev[0] == f - 1:
                    # omuz-bilek ekseninin kendi donusu cikarilir: geriye dirsegin ekseni cevresindeki donmesi kalir
                    q = prev[2].rotation_difference((chest.transposed() @ ax).normalized())
                    j = math.degrees(tr.angle_between(q @ prev[1], d)) * fps / 60.0
                    if j > elbow_jump:
                        elbow_jump, jump_f, jump_s = j, f, s
                prev = (f, d, (chest.transposed() @ ax).normalized())
            else:
                prev = None
        per_side[s] = round(tw_max, 1)
    wp = max(range(n + 1), key=lambda f: wrist[f])
    series["twist"] = [t / 90.0 for t in twist]
    m.update({"forearmTwistMax": round(max(twist), 1), "forearmTwistPerHand": per_side,
              "elbowJumpMax": round(elbow_jump, 1), "elbowJumpFrame": jump_f, "elbowJumpSide": jump_s,
              "wristBendMax": round(wrist[wp], 1), "wristBendMaxFrame": wp})
    # --- acisal hizlar
    av_ = ang_speed(real, ["RightHand", "LeftHand", "RightArm", "LeftArm", "Spine2", "Hips", "Head"], n, fps)
    m["angularSpeedMax"] = {b: round(max(v), 0) for b, v in av_.items()}
    acc = max((abs(a - b) * fps for v in (av_["Spine2"], av_["Hips"]) for a, b in zip(v, v[1:])), default=0.0)
    m["bodyAngularAccelMax"] = round(acc, 0)
    # --- ayak kaymasi (dunya = klip + oyunun govde yolu)
    slide, slide_f = 0.0, 0
    if not motion.feet_from_donor:
        for s in "LR":
            ft = motion.feet[s]
            anchor = None
            for f in range(n + 1):
                if ft["planted"][f]:
                    p = sp.to_char(real[f][bn(tr.side_name(s) + "ToeBase")].translation) + motion.root[f]
                    if anchor is None:
                        anchor = p
                    d = (p - anchor).length
                    if d > slide:
                        slide, slide_f = d, f
                else:
                    anchor = None
    else:
        v = getattr(motion, "stride", 0.0) / fps
        for s in "LR":
            fs = [f for f in range(n) if motion.contact[s][f]]
            for r in ab._runs(fs, n):
                p0 = None
                for k, f in enumerate(r):
                    p = sp.to_char(real[f][bn(tr.side_name(s) + "ToeBase")].translation)
                    p = Vector((p.x, p.y + v * k, p.z))
                    if p0 is None:
                        p0 = p
                    slide = max(slide, math.hypot(p.x - p0.x, p.y - p0.y))
    # temas sayisi kaymadan AYRI olculur: temas yoksa kayma olculmemistir (0 degil, null) ve hata verir
    src = motion.contact if motion.feet_from_donor else {s: motion.feet[s]["planted"] for s in "LR"}
    m["contactFrames"] = {s: sum(1 for v in src[s][:n] if v) for s in "LR"}
    m["contactNeeded"] = 6 if motion.feet_from_donor else 2
    if spec.get("walk"):
        m["contactNeeded"] = 6
    if spec.get("gait"):
        m["contactNeeded"] = 4            # sprintte basma 60 fps'te 5-8 karedir
    # tam temas pencereleri [ilk, son]; dongude basa saran pencerede ilk > son
    m["contacts"] = {s: [[r[0], r[-1]] for r in ab._runs([f for f in range(n) if src[s][f]], n)] for s in "LR"}
    measured = min(m["contactFrames"].values()) >= m["contactNeeded"]
    m["footSlideMax"] = round(slide, 5) if measured else None
    m["footSlideFrame"] = slide_f
    low = min(real[f][bn(sn + "ToeBase")].translation.z for f in range(n + 1) for sn in ("Left", "Right"))
    m["toeFloorMin"] = round(low - rig.head("LeftToeBase").z, 4)
    # --- temas gercekligi: hedefe ulasiyor mu, yerde mi
    miss, miss_f, high, leg_max, leg_f = 0.0, 0, 0.0, 0.0, 0
    touch = {"L": [], "R": []}
    for f in range(n + 1):
        for s in "LR":
            sn = tr.side_name(s)
            if motion.feet_from_donor:
                on = motion.contact[s][f]
            else:
                on = motion.feet[s]["planted"][f] or motion.feet[s]["drag"][f]
            touch[s].append(on)
            ank = real[f][bn(sn + "Foot")].translation
            if on:
                d = (ank - motion.core[f]["feet"][s][0]).length
                if d > miss:
                    miss, miss_f = d, f
                high = max(high, abs(real[f][bn(sn + "ToeBase")].translation.z - rig.head(sn + "ToeBase").z))
                v = ank - real[f][bn(sn + "UpLeg")].translation
                ang = math.degrees(math.atan2(math.hypot(v.x, v.y), max(-v.z, 1e-4)))
                if ang > leg_max:
                    leg_max, leg_f = ang, f
    m["contactFootMiss"], m["contactFootMissFrame"] = round(miss, 4), miss_f
    m["contactHeightMax"] = round(high, 4)
    m["legAngleMax"], m["legAngleFrame"] = round(leg_max, 1), leg_f
    air = [f for f in range(n + 1) if not touch["L"][f] and not touch["R"][f]]
    m["bothFeetAir"], m["bothFeetAirFrames"] = len(air), air[:12]
    # adim atan ayagin az sonra (0,24 sn icinde) basacagi nokta da destektir: insan adiminda govde oraya duser
    look = int(round(0.24 * fps))       # ureticinin en uzun adimi ~0,22 sn
    land = {s: [None] * (n + 1) for s in "LR"}
    if not motion.feet_from_donor:
        for s in "LR":
            for f in range(n + 1):
                if not touch[s][f]:
                    g = next((h for h in range(f + 1, min(n, f + look) + 1) if touch[s][h]), None)
                    if g is not None:
                        p = real[g][bn(tr.side_name(s) + "ToeBase")].translation
                        land[s][f] = (p.x, p.y)
    # --- denge: govde merkezinin destek cokgenine uzakligi (cokgen: yerdeki ayaklarin topuk / top / parmak ucu noktalari)
    com_out, com_f, com_end = 0.0, 0, None
    for f in range(n + 1):
        c, tot = Vector((0, 0, 0)), 0.0
        for b, w in COM_W.items():
            if w > 0:
                c += real[f][bn(b)].translation * w
                tot += w
        c /= tot
        pts = []
        for s in "LR":
            if touch[s][f]:
                sn = tr.side_name(s)
                toe, foot = real[f][bn(sn + "ToeBase")], real[f][bn(sn + "Foot")]
                tipv = tr.rot3(toe) @ Vector((0, rig.length[bn(sn + "ToeBase")], 0))
                side = tr.rot3(foot).col[0] * 0.04
                for p in (toe.translation, toe.translation + tipv):
                    pts += [(p.x + side.x, p.y + side.y), (p.x - side.x, p.y - side.y)]
                if foot.translation.z - rig.head(sn + "Foot").z < 0.03:
                    back = (foot.translation - toe.translation) * 0.35
                    pts.append((foot.translation.x + back.x, foot.translation.y + back.y))
            elif land[s][f]:
                x, y = land[s][f]
                pts += [(x - .05, y - .08), (x + .05, y - .08), (x - .05, y + .08), (x + .05, y + .08)]
        if not pts:
            continue                      # havada: destek yok, olculmez
        d = outside_hull((c.x, c.y), pts)
        if d > com_out:
            com_out, com_f = d, f
        if f == n:
            com_end = d
    m["comOutsideSupportMax"], m["comOutsideFrame"] = round(com_out, 3), com_f
    m["comOutsideAtEnd"] = None if com_end is None else round(com_end, 3)
    # --- donma: darbeden sonra (surucunun klibi biraktigi 0,86'ya kadar) govde durmasin
    clash_from = ph.at(spec["contactAt"]) if spec.get("kind") == "clash" else None
    if ph.fw is not None or clash_from is not None:
        def sp_of(b, f):
            return (real[f + 1][bn(b)].translation - real[f][bn(b)].translation).length * fps
        run, worst, wf = 0, 0, 0
        for f in range(ph.fw if clash_from is None else int(clash_from), min(n, int(0.86 * n))):
            still = sp_of("Hips", f) < LIMITS["freezeHip"] and max(sp_of("LeftArm", f), sp_of("RightArm", f)) < LIMITS["freezeShoulder"]
            run = run + 1 if still else 0
            if run > worst:
                worst, wf = run, f - run + 1
        m["freezeFramesMax"], m["freezeFrom"] = round(worst * 60.0 / fps), wf
        if "main" in blades:
            lead_b = blades.get(spec.get("lead", "main"), blades["main"])["tip"]
            r0 = ph.fa if ph.fw is not None else int(clash_from)
            r1 = min(n, int(0.86 * n))
            run, worst, wf = 0, 0, r0
            for f in range(r0, r1):
                slow = (max(sp_of("Hips", f), sp_of("LeftArm", f), sp_of("RightArm", f)) < LIMITS["slowBody"] and
                        (lead_b[f + 1] - lead_b[f]).length * fps < LIMITS["slowTip"])
                run = run + 1 if slow else 0
                if run > worst:
                    worst, wf = run, f - run + 1
            m["slowSpeedFrames"] = worst
            tracks = {b: [real[f][bn(b)].translation for f in range(n + 1)] for b in LIMITS["holdDiameter"] if b != "tip"}
            tracks["tip"] = lead_b
            hold, hf = longest_hold(tracks, LIMITS["holdDiameter"], r0, r1)
            m["poseHoldFrames"], m["poseHoldFrom"] = hold, hf
            if hold >= worst:
                worst, wf = hold, hf
            m["slowHoldShare"] = round(worst / max(1, n - r0), 3)
            m["slowHoldFrames"], m["slowHoldFrom"] = worst, wf
            m["weightClass"] = weight_class(spec)
    # --- kopru: klip basi / sonu ile bagli oldugu poz
    for key, label, fr in (("startFrom", "start", 0), ("endAt", "end", n)):
        if key in motion.bridge_clips:
            other, t = motion.bridge_clips[key]
            x = t * other.fps
            x = int(round(x)) % other.n if other.loop else int(clamp(round(x), 0, other.n))
            A, Bm = other.cached_frames()[x], motion.cached_frames()[fr]
            m[label + "PoseGap"] = round(max(tr.rot_diff_deg(A[b], Bm[b]) for b in A), 2)
            m[label + "HipGap"] = round((A[bn("Hips")].translation - Bm[bn("Hips")].translation).length, 4)
            m[label + "PoseGapBone"] = max(A, key=lambda b: tr.rot_diff_deg(A[b], Bm[b])).split(":")[-1]
    m["hipDropAuto"] = round(max(motion.hip_drop), 3)
    m["heelRaiseAuto"] = round(max(max(motion.heel_auto["L"]), max(motion.heel_auto["R"])), 1)
    # --- tutus
    grip_err, off_err = 0.0, 0.0
    pen, gpen = {}, {}
    for label, b in blades.items():
        s = b["side"]
        for f in range(n + 1):
            chest = motion.core[f]["rots"]["Spine2"].to_matrix()
            k = motion.arm[s].fk(chest, motion.poses[f].head("Spine2"), motion.states[s][f])
            grip_err = max(grip_err, (b["frame"][f].translation - k["grip"]).length)
            caps = motion.capsules(motion.poses[f]) + motion.leg_capsules(motion.poses[f])
            for ci, (ca, cb, rad) in enumerate(caps):
                if ab.seg_dist(b["base"][f], b["tip"][f], ca, cb) < rad * 0.92:
                    pen.setdefault(f, []).append(ci)
                if ci < 3:
                    w = b["frame"][f]
                    if any(ab.seg_dist(w @ q, w @ q, ca, cb) < rad * 0.85 for q in b["part"]["guardPts"]):
                        gpen.setdefault(f, []).append(ci)
            # balcak onkollara girmesin (tutan elin bilegine yakin son ucte bir haric)
            for sn in ("Right", "Left"):
                el, wr = real[f][bn(sn + "ForeArm")].translation, real[f][bn(sn + "Hand")].translation
                end = el.lerp(wr, 0.66)
                w = b["frame"][f]
                if any(ab.seg_dist(w @ q, w @ q, el, end) < 0.032 for q in b["part"]["guardPts"]):
                    gpen.setdefault(f, []).append(10 if sn == "Right" else 11)
    # cift silah: bicaklar ve balcaklar birbirinden gecmesin
    if len(blades) == 2:
        A, Bl = blades["main"], blades["off"]
        near, nf = 1e9, 0

        def segs(b, f):
            w = b["frame"][f]
            return [(w @ Vector((0, 0, -0.04)), b["tip"][f])] + [(w @ Vector((0, 0, q.z)), w @ q) for q in b["part"]["guardPts"]]
        for f in range(n + 1):
            for p0, p1 in segs(A, f):
                for q0, q1 in segs(Bl, f):
                    d = ab.seg_dist(p0, p1, q0, q1)
                    if d < near:
                        near, nf = d, f
        m["bladesMinGap"], m["bladesMinGapFrame"] = round(near, 4), nf
    if motion.grip == "twoHand" and "main" in blades:
        for f in range(n + 1):
            lw = real[f][bn("LeftHand")] @ sockets["L"]
            off_err = max(off_err, (lw.translation - blades["main"]["frame"][f] @ blades["main"]["part"]["gripOff"]).length)
    m["gripErrorMax"] = round(grip_err, 5)
    m["offGripErrorMax"] = round(off_err, 5)
    m["penetrationFrames"] = len(pen)
    m["penetrationFrameList"] = sorted(pen)
    m["guardFrames"] = len(gpen)
    m["guardParts"] = {str(f): sorted(set(v)) for f, v in gpen.items()}
    m["penetrationParts"] = {str(f): sorted(set(v)) for f, v in pen.items()}
    if "main" in blades:
        tip = blades["main"]["tip"]
        sv = [(tip[min(f + 1, n)] - tip[max(f - 1, 0)]).length * fps / max(min(f + 1, n) - max(f - 1, 0), 1) for f in range(n + 1)]
        pk = max(range(n + 1), key=lambda f: sv[f])
        m["tipSpeedPeak"], m["tipSpeedPeakFrame"] = round(sv[pk], 2), pk
        m["bladeLowestZ"] = round(min(min(p.z for p in b["tip"]) for b in blades.values()), 3)
        series["speed"] = [v / 45.0 for v in sv]
        series["speedRaw"] = sv
    # --- dongu dikisi
    if ph.loop:
        m["loopSeam"] = round(max(tr.rot_diff_deg(real[0][b], real[n][b]) for b in real[0]), 3)
        steps = {b: [tr.rot_diff_deg(real[f][b], real[f + 1][b]) for f in range(n)] for b in real[0]}
        m["loopVelJump"] = round(max(abs(v[0] - v[-1]) for v in steps.values()), 2)
        m["loopVelJumpInterior"] = round(max(abs(a - b) for v in steps.values() for a, b in zip(v, v[1:])), 2)
    else:
        m["startEndPoseDiff"] = round(max(tr.rot_diff_deg(real[0][b], real[n][b]) for b in real[0]), 2)
    if ph.fw is not None and "main" in blades:
        lead = blades.get(spec.get("lead", "main"), blades["main"])
        attack_metrics(m, sp, real, ph, lead, spec)
        if spec.get("motion") == "Bash":
            # vuran kalkan elidir (sol): hizi ve ilerlemesi ondan olculur
            lh = [sp.to_char(real[f][bn("LeftHand")].translation) for f in range(n + 1)]
            hv = [(lh[min(f + 1, n)] - lh[max(f - 1, 0)]).length * fps / 2.0 for f in range(n + 1)]
            m["strikeHand"] = "L"
            m["strikeSpeedPeakFrame"] = max(range(n + 1), key=lambda f: hv[f])
            m["strikeAdvance"] = round(max(p.y for p in lh[ph.fw:ph.fa + 1]) - min(p.y for p in lh[:ph.fw + 1]), 3)
        if lead is not blades["main"]:
            tip = lead["tip"]
            sv = [(tip[min(f + 1, n)] - tip[max(f - 1, 0)]).length * fps / 2.0 for f in range(n + 1)]
            m["tipSpeedPeakFrame"] = max(range(n + 1), key=lambda f: sv[f])
            m["tipSpeedPeak"] = round(max(sv), 2)
    return m, blades, series


def attack_metrics(m, sp, real, ph, main, spec):
    fw, fa, n = ph.fw, ph.fa, ph.n
    dirs = [(tr.rot3(w) @ Vector((0, 0, 1))).normalized() for w in main["frame"]]
    az, el = sp.az_el(dirs[fw])
    lead_keys = spec["offKeys"] if spec.get("lead") == "off" else spec["bladeKeys"]
    key = next((k for k in lead_keys if k.get("at") == "impact"), {})
    target = float(key.get("az", 0.0))
    els = [sp.az_el(d)[1] for d in dirs]
    # dikey hareket: bicagin yan duzlemdeki (ileri-yukari) acisi, bas ustunden gecerken de surekli sayilir
    pitch, prev = [], 0.0
    for d in dirs:
        c = sp.vec_to_char(d)
        if math.hypot(c.y, c.z) > 0.35:
            prev = tr.unwrap(math.atan2(c.z, c.y), prev)
        pitch.append(math.degrees(prev))
    pitch = [p - 360.0 * round(pitch[fw] / 360.0) for p in pitch]
    cock = max(range(0, fw + 1), key=lambda f: -pitch[f] if spec.get("motion") == "Rising" else pitch[f])
    grips = [sp.to_char(w.translation) for w in main["frame"]]
    cut = perp(dirs[min(fw + 1, n)] - dirs[max(fw - 1, 0)], dirs[fw])
    xa = tr.rot3(main["frame"][fw]).col[0]
    err = math.degrees(tr.angle_between(xa, cut)) if cut.length > 1e-6 else 0.0
    hips = real[fw][bn("Hips")].translation
    tip = main["tip"][fw]
    reach = math.hypot(tip.x - hips.x, tip.y - hips.y)
    mech = float(spec.get("mechanics", {}).get("reach", 0.0))
    m.update({
        "motionClass": MOTION_CLASS.get(spec.get("motion"), "other"),
        "azimuthAtImpact": round(az, 2), "azimuthTarget": target,
        "azimuthError": round((az - target + 180) % 360 - 180, 2),
        "elevationAtImpact": round(el, 2), "cockFrame": cock,
        "elevationAtCock": round(els[cock], 1), "elevationAtActiveEnd": round(els[fa], 1),
        "elevationSwing": round(abs(pitch[cock] - pitch[fa]), 1),
        "sweepDegreesInActive": round(sum(math.degrees(tr.angle_between(dirs[f], dirs[f + 1])) for f in range(fw, fa)), 1),
        "sweepDegreesCut": round(sum(math.degrees(tr.angle_between(dirs[f], dirs[f + 1])) for f in range(max(0, fw - 6), fa)), 1),
        "gripAdvanceInActive": round(max(g.y for g in grips[fw:fa + 1]) - grips[fw].y, 4),
        "gripAdvanceCut": round(max(g.y for g in grips[fw:fa + 1]) - min(g.y for g in grips[:fw + 1]), 4),
        "tipHeightAtImpact": round(sp.to_char(tip).z, 3), "gripHeightAtImpact": round(grips[fw].z, 3),
        "trueEdgeLeads": bool(err < 90.0), "edgeAlignErrorAtImpact": round(min(err, 180 - err), 1),
        "reachAtImpact": round(reach, 3), "reachMechanic": mech, "reachGap": round(mech - reach, 3),
    })


def acceptance(m, spec, ph, motion):
    out = []

    def chk(name, ok, value, limit, note, level="error"):
        out.append({"name": name, "ok": bool(ok), "value": value, "limit": limit, "note": note, "level": level})

    L = LIMITS
    chk("forearmTwist", m["forearmTwistMax"] <= L["forearmTwist"], m["forearmTwistMax"], L["forearmTwist"], "on kol burulmasi (derece)")
    chk("elbowJump", m["elbowJumpMax"] <= L["elbowJump"], m["elbowJumpMax"], L["elbowJump"],
        "dirsegin omuz-bilek ekseni cevresinde kare basina (60 fps) donmesi; kare %d" % m["elbowJumpFrame"])
    chk("elbowJumpComfort", m["elbowJumpMax"] <= L["elbowJumpWarn"], m["elbowJumpMax"], L["elbowJumpWarn"], "dirsek yonu yumusakligi", "warn")
    run = getattr(motion, "stride", 0) > 0
    fl = L["footSlideRun"] if run and motion.feet_from_donor else L["footSlide"]
    cf, need = m["contactFrames"], m["contactNeeded"]
    found = m["footSlideMax"] is not None
    chk("contactFound", found, cf, need, "ayak basina temas karesi" if found else "TEMAS BULUNAMADI: ayak kaymasi olculemedi, gecmis sayilmaz")
    chk("footSlide", found and m["footSlideMax"] < fl, m["footSlideMax"], fl,
        "temas eden top noktasinin dunyada kaymasi (m)" if found else "TEMAS BULUNAMADI: olcum yok")
    chk("toeFloor", m["toeFloorMin"] > -0.03, m["toeFloorMin"], -0.03, "parmak kokunun yere gomulmesi (m)", "warn")
    chk("gripError", max(m["gripErrorMax"], m["offGripErrorMax"]) < L["grip"], max(m["gripErrorMax"], m["offGripErrorMax"]), L["grip"], "tutus hatasi (m)")
    chk("penetration", m["penetrationFrames"] == 0, m["penetrationFrames"], 0, "bicagin govdeyi ya da bacagi kestigi kare")
    chk("guardPenetration", m["guardFrames"] == 0, m["guardFrames"], 0, "balcagin govdeye, basa ya da onkola girdigi kare (0-2 govde/bas, 10-11 onkol)")
    if "bladesMinGap" in m:
        chk("bladesGap", m["bladesMinGap"] >= L["bladesGap"], m["bladesMinGap"], L["bladesGap"],
            "iki silahin (bicak ve balcak) en yakin mesafesi (m); kare %d" % m["bladesMinGapFrame"])
    if "bladeLowestZ" in m:
        chk("bladeFloor", m["bladeLowestZ"] >= L["bladeFloor"], m["bladeLowestZ"], L["bladeFloor"], "bicak ucu yere girmez (m)")
    chk("wristBend", m["wristBendMax"] <= L["wristFail"], m["wristBendMax"], L["wristFail"], "bilek bukulmesi (derece)")
    chk("wristBendComfort", m["wristBendMax"] <= L["wristWarn"], m["wristBendMax"], L["wristWarn"], "bilek 46 derecenin altinda", "warn")
    sp_ = m["angularSpeedMax"]
    chk("handSpeed", max(sp_["RightHand"], sp_["LeftHand"]) <= L["handSpeedWarn"], max(sp_["RightHand"], sp_["LeftHand"]),
        L["handSpeedWarn"], "el acisal hizi (derece/sn)", "warn")
    chk("upperArmSpeed", max(sp_["RightArm"], sp_["LeftArm"]) <= L["upperArmSpeedWarn"], max(sp_["RightArm"], sp_["LeftArm"]),
        L["upperArmSpeedWarn"], "ust kol acisal hizi", "warn")
    chk("spineSpeed", sp_["Spine2"] <= L["spineSpeedWarn"], sp_["Spine2"], L["spineSpeedWarn"], "gogus acisal hizi", "warn")
    if spec.get("walk"):
        chk("bothFeetAir", m["bothFeetAir"] == 0, m["bothFeetAir"], 0, "yuruyuste iki ayagin birden havada oldugu kare")
    if not run:
        chk("balance", m["comOutsideSupportMax"] <= L["comOut"], m["comOutsideSupportMax"], L["comOut"],
            "govde merkezinin destek cokgeni (yerdeki ayaklar + 0,24 sn icinde basacak ayak) disina tasmasi (m); kare %d" % m["comOutsideFrame"], "warn")
        e = m["comOutsideAtEnd"]
        chk("balanceAtEnd", e is not None and e <= L["comOutEnd"], e, L["comOutEnd"], "klip sonunda govde merkezi destek cokgeninde")
        if not spec.get("leap"):
            chk("bothFeetAir", m["bothFeetAir"] == 0, m["bothFeetAir"], 0, "iki ayagin birden havada oldugu kare (sicrama degilse): %s" % m["bothFeetAirFrames"])
        chk("legAngle", m["legAngleMax"] <= L["legAngle"], m["legAngleMax"], L["legAngle"],
            "temas eden bacagin dikeyle acisi; yatay bacak agirlik tasiyamaz (kare %d)" % m["legAngleFrame"])
        chk("legAngleComfort", m["legAngleMax"] <= L["legAngleWarn"], m["legAngleMax"], L["legAngleWarn"], "bacak acisi", "warn")
    chk("contactReached", m["contactFootMiss"] <= L["footMiss"], m["contactFootMiss"], L["footMiss"],
        "temas sayilan ayak hedefine ulasiyor (kare %d)" % m["contactFootMissFrame"])
    chk("contactHeight", m["contactHeightMax"] <= L["contactHeight"], m["contactHeightMax"], L["contactHeight"], "temas sayilan top noktasi yerde")
    if "freezeFramesMax" in m:
        chk("freeze", m["freezeFramesMax"] <= L["freezeFrames"], m["freezeFramesMax"], L["freezeFrames"],
            "darbe sonrasi kalca ve omuzlarin birlikte durdugu en uzun sure (60 fps kare; %d. kareden)" % m["freezeFrom"])
    if "slowHoldShare" in m:
        lim = L["slowShare"][m["weightClass"]]
        chk("slowHold", m["slowHoldShare"] <= lim, m["slowHoldShare"], lim,
            "toparlanmada (carpismada kilitte) poz hacminin ya da govde+bicak hizinin dusuk kaldigi en uzun bolumun orani (%d kare, %d. kareden; %s)" %
            (m["slowHoldFrames"], m["slowHoldFrom"], m["weightClass"]), "warn")
    for label, rec in m.get("selfHits", {}).items():
        worn = label == "kalkan-govde"            # kalkan govdeye yaslanabilir: yalniz uyari
        note = "gercek ag kesisimi %s (m; en derin kare %d; %s)" % (label, rec["worstFrame"], rec["bones"])
        chk("selfHit:" + label, worn or rec["depth"] <= L["selfHit"], rec["depth"], L["selfHit"], note)
        chk("selfHitComfort:" + label, rec["depth"] <= L["selfHitWarn"], rec["depth"], L["selfHitWarn"], note, "warn")
    if m.get("shield"):
        lv = "warn" if spec.get("kind") in ("hit", "stagger") else "error"
        sh = m["shield"]
        chk("shieldTilt", sh["tiltMax"] <= L["shieldTilt"], sh["tiltMax"], L["shieldTilt"], "kalkanin ustunun dikeyden sapmasi (derece); kare %d" % sh["tiltFrame"], lv)
        chk("shieldFront", sh["frontMax"] <= L["shieldFront"], sh["frontMax"], L["shieldFront"], "kalkan yuzunun onden yatay sapmasi (derece); kare %d" % sh["frontFrame"], lv)
    if m.get("retarget"):
        rt = m["retarget"]
        chk("retargetShield", rt["shieldDelta"] <= L["retargetShield"], rt["shieldDelta"], L["retargetShield"], "eski iskelet (%s) zincirinden sonra kalkanin ek sapmasi (derece)" % rt["live"])
        chk("retargetFoot", rt["footDelta"] <= L["retargetFoot"], rt["footDelta"], L["retargetFoot"], "eski iskelet zincirinden sonra ayak yuksekligi farki (m); kare %d" % rt["footFrame"])
    if m.get("shieldFaceError") is not None:
        chk("shieldFace", m["shieldFaceError"] <= L["shieldFace"], m["shieldFaceError"], L["shieldFace"], "istenen anda kalkan yuzunun yonu (derece)")
    for label, note in (("start", "klip basi onceki adimin / durusun pozuna esit"), ("end", "klip sonu durus pozuna esit")):
        if label + "PoseGap" in m:
            g, h = m[label + "PoseGap"], m[label + "HipGap"]
            chk(label + "Continuity", g <= L["bridgePose"] and h <= L["bridgeHip"], [g, h], [L["bridgePose"], L["bridgeHip"]],
                "%s (derece, kalca m; en buyuk: %s)" % (note, m[label + "PoseGapBone"]))
    if ph.loop:
        chk("loopSeam", m["loopSeam"] <= L["loopSeam"], m["loopSeam"], L["loopSeam"], "dongu dikisi (derece)")
        chk("loopVelocity", m["loopVelJump"] <= max(L["loopVel"], m["loopVelJumpInterior"]),
            m["loopVelJump"], max(L["loopVel"], m["loopVelJumpInterior"]), "dikisteki hiz sicramasi klip icindeki en buyukten fazla olmasin (derece/kare)", "warn")
    mech = spec.get("mechanics", {})
    if ph.fw is not None:
        it = mech.get("impactTime")
        if it:
            speed = (ph.fw / ph.fps) / float(it)
            m["playbackSpeed"] = round(speed, 3)
            chk("playbackSpeed", L["speedBand"][0] <= speed <= L["speedBand"][1], round(speed, 3), list(L["speedBand"]),
                "oyundaki hiz carpani = klip darbe ani / mechanics.impactTime")
        if "azimuthError" not in m:
            return out
        if m["motionClass"] == "bash":
            pk = m["strikeSpeedPeakFrame"]
            chk("strikeAdvance", m["strikeAdvance"] >= L["thrust"], m["strikeAdvance"], L["thrust"], "kalkan eli one ilerlemeli (m)")
            chk("strikeSpeedPeak", ph.fw - L["peakFrames"] - 1 <= pk <= ph.fa, pk, [ph.fw - L["peakFrames"] - 1, ph.fa], "kalkan elinin hiz tepesi darbede")
            return out
        chk("azimuthAtImpact", abs(m["azimuthError"]) <= L["azimuth"], m["azimuthError"], L["azimuth"], "darbede azimut sapmasi")
        cls, arc = m["motionClass"], float(mech.get("arcDegrees", 0))
        if cls == "horizontal":
            chk("sweepInActive", m["sweepDegreesInActive"] > L["sweepRatio"] * arc, m["sweepDegreesInActive"], round(L["sweepRatio"] * arc, 1),
                "etkin evrede supurme > arcDegrees %70")
        elif cls == "vertical":
            chk("elevationSwing", m["elevationSwing"] >= L["elevationSwing"], m["elevationSwing"], L["elevationSwing"], "dikey inis (derece)")
            chk("impactLevel", abs(m["elevationAtImpact"]) <= L["impactLevel"], m["elevationAtImpact"], L["impactLevel"], "darbede bicak yatay +-20")
        elif cls == "thrust":
            chk("thrustAdvance", m["gripAdvanceInActive"] >= L["thrust"], m["gripAdvanceInActive"], L["thrust"], "etkin evrede tutus ilerlemesi (m)")
        chk("tipSpeedPeak", ph.fw - L["peakFrames"] - 1 <= m["tipSpeedPeakFrame"] <= ph.fa, m["tipSpeedPeakFrame"],
            [ph.fw - L["peakFrames"] - 1, ph.fa], "uc hizi tepesi etkin evrede ya da hemen oncesinde")
        chk("visualReach", True, m["reachAtImpact"], m["reachMechanic"], "gorsel erisim bilgidir; hasar erisimi oyun verisindedir", "info")
        chk("trueEdgeLeads", m["trueEdgeLeads"] or str(spec.get("style", {}).get("edge", "auto")) != "x", m["edgeAlignErrorAtImpact"], 90.0,
            "darbede gercek kenar kesis yonunde (tek agizli silahta zorunlu)", "warn")
    return out


# =====================================================================================
# uretim
# =====================================================================================

class Stage:
    """Sahne: iskelet, soketler ve silah onbellegi (bir Blender surecinde cok klip)."""

    def __init__(self, weapons_dir, model=None):
        self.scene = bpy.context.scene
        self.arm = bpy.data.objects.get(tr.ARM_NAME)
        if self.arm is None:
            raise RuntimeError("Sahne hero_esik.blend degil: %s bulunamadi" % tr.ARM_NAME)
        self.arm.animation_data_clear()
        self.scene.frame_set(0)
        bpy.context.view_layer.update()
        self.rig = tr.Rig(self.arm)
        self.sockets = tr.calibrate_sockets(self.rig)
        self.weapons_dir = weapons_dir
        self.objs = []
        self.solved = {}
        self.shown, self.shown_objs = None, []
        self.model_arm = None
        sword = bpy.data.objects.get(tr.SWORD_NAME)
        if sword:
            sword.hide_render = sword.hide_viewport = True
        for o in self.scene.objects:
            if o.type == 'CAMERA':
                o.hide_render = True
        if model:
            self.use_model(model)

    def use_model(self, path, form="mixed", tier=0):
        """Onizlemede baska bir karakter (ayni 52 kemik, ek kumas kemikleri olabilir). Model KENDI iskeletiyle
        oynar (ayni klip ona da yazilir); modul ve malzeme secimi <id>.char.json'dan gelir. Yalniz onizleme."""
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=path, use_anim=False, automatic_bone_orientation=False, ignore_leaf_bones=False)
        new = [o for o in bpy.data.objects if o not in before]
        for o in self.scene.objects:
            if o.type == 'MESH' and o not in new and o.name != "Zemin":
                o.hide_render = o.hide_viewport = True
        self.model_arm = next(o for o in new if o.type == 'ARMATURE')
        self.model_check = tr.compare_rest(self.rig, self.model_arm)
        self.dress(new, path, form, tier)
        return new

    @staticmethod
    def dress(new, path, form, tier=0):
        """Modul secimi ve dokulu onizleme malzemeleri (<id>.char.json)."""
        man_path = os.path.splitext(path)[0] + ".char.json"
        man = tb.load_json(man_path) if os.path.isfile(man_path) else {"modules": [], "materials": []}
        mods = {m["name"]: m for m in man.get("modules", [])}
        for o in new:
            m = mods.get(o.name.split(".")[0])
            if o.type == 'MESH' and m:
                on = form in (m.get("forms") or [form]) and int(m.get("tierMin") or 0) <= tier
                o.hide_render = not on
        folder = os.path.dirname(path)
        for rec in man.get("materials", []):
            tex = (rec.get("textures") or {}).get("baseColor")
            for mat in [m for m in bpy.data.materials if m.name.split(".")[0] == rec["slot"]]:
                mat.use_nodes = True
                nt = mat.node_tree
                nt.nodes.clear()
                out, bsdf = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeBsdfPrincipled")
                bsdf.inputs["Roughness"].default_value = 0.6
                nt.links.new(bsdf.outputs[0], out.inputs[0])
                if tex and os.path.isfile(os.path.join(folder, tex)):
                    img = nt.nodes.new("ShaderNodeTexImage")
                    img.image = bpy.data.images.load(os.path.join(folder, tex), check_existing=True)
                    nt.links.new(img.outputs[0], bsdf.inputs["Base Color"])

    def mirror_action(self):
        """Iskelete yazilan klibi onizleme modelinin iskeletine de baglar (ayni kemik adlari)."""
        if self.model_arm is None:
            return
        for pb in self.model_arm.pose.bones:
            pb.rotation_mode = 'QUATERNION'
        src = self.arm.animation_data
        ad = self.model_arm.animation_data_create()
        ad.action = src.action
        if getattr(src, "action_slot", None) is not None:
            ad.action_slot = src.action_slot

    def parts_for(self, spec, wid):
        """Silah parcalari: "character" verilirse V2 karakterin kendi silahi, yoksa silah .blend'i."""
        if spec.get("character"):
            char = anim_character.load(self, spec["character"])
            return {"main": char.part}, char
        return (self.weapon(wid) if wid else {}), None

    def show_character(self, cid):
        """Onizlemede yalniz bu karakteri (kendi silahiyla) gosterir."""
        if self.shown == cid:
            return
        for o in self.shown_objs:
            bpy.data.objects.remove(o)
        self.shown_objs = self.use_model(os.path.join(anim_character.CHARS, cid, cid + ".fbx"), form="base")
        self.shown = cid

    def weapon(self, weapon_id):
        before = set(bpy.data.objects)
        parts = tr.append_weapon(tr.weapon_blend_path(self.weapons_dir, weapon_id), weapon_id)
        self.objs = [o for o in bpy.data.objects if o not in before]
        return parts

    def clear(self):
        for o in self.objs:
            try:
                bpy.data.objects.remove(o)
            except ReferenceError:
                pass
        self.objs = []
        self.arm.animation_data_clear()
        if self.model_arm is not None:
            self.model_arm.animation_data_clear()
        for a in list(bpy.data.actions):
            bpy.data.actions.remove(a)


SPEC_DIRS = (os.path.join("moves", "astral"), "stances", os.path.join("moves", "enemies"), os.path.join("stances", "enemies"))


def find_spec(clip):
    for d in SPEC_DIRS:
        p = os.path.join(HERE, "..", "specs", d, clip + ".json")
        if os.path.isfile(p):
            return tb.load_json(p)
    raise FileNotFoundError("Tarif yok: %s" % clip)


def solve(stage, spec, weapon_override=None):
    """Klibi cozer. Kopru icin gereken oteki klipler ayni silahla cozulup surec boyunca onbellekte tutulur."""
    wid = spec["character"] if spec.get("character") else (weapon_override or spec.get("weaponId") or spec.get("previewWeaponId"))
    key = (spec["clip"], wid)
    parts, char = stage.parts_for(spec, wid)
    hit = stage.solved.get(key)
    if hit and hit[2] == spec:
        return hit[0], parts, hit[1], wid

    def resolve(clip):
        k = (clip, wid)
        if k not in stage.solved:
            keep = list(stage.objs)
            other = find_spec(clip)
            # Kopru klibi kopruyu kuranin karakteriyle cozulur: oyunda o karakter ayni klibi kendi govdesiyle oynar
            # (Ors Parcasi, Boss setindeki beklemeyi enemy_anvil govdesiyle oynar).
            if spec.get("character") and other.get("character") and other["character"] != spec["character"]:
                other = dict(other, character=spec["character"])
            solve(stage, other, wid)
            for o in [o for o in stage.objs if o not in keep]:
                bpy.data.objects.remove(o)
            stage.objs = keep
        return stage.solved[k][1]
    ph = Phases(spec)
    motion = ab.Motion(stage.rig, spec, stage.sockets, parts, ph.n, ph.fps, ph.at, impact=ph.fw, loop=ph.loop,
                       resolve=resolve, active_end=ph.fa, shield=char.shield_frame if char else None)
    stage.solved[key] = (ph, motion, spec)
    return ph, parts, motion, wid


def attach(stage, motion, parts):
    weapons = []
    if "main" in parts and parts["main"].get("embedded"):
        return [("main", "R", parts["main"])]
    if "main" in parts:
        tr.attach_weapon(stage.rig, parts["main"], "R", stage.sockets["R"])
        weapons.append(("main", "R", parts["main"]))
    if "off" in parts:
        if motion.grip == "dual":
            tr.attach_weapon(stage.rig, parts["off"], "L", stage.sockets["L"])
            weapons.append(("off", "L", parts["off"]))
        else:
            parts["off"]["obj"].hide_render = True
    return weapons


REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
ANIMATIONS = os.path.join(REPO, "Assets", "_Project", "Art", "Animations")


def output_dir(clip, asked):
    """V2 ciktisi AstralV2/Hero ya da AstralV2/Enemy'dir (V2_SOZLESMESI 4b). V1 klasorlerine yazmak reddedilir."""
    out = asked or os.path.join(ANIMATIONS, "AstralV2", "Enemy" if clip.startswith("Enemy_") else "Hero")
    full = os.path.normcase(os.path.abspath(out))
    v1 = os.path.normcase(os.path.abspath(ANIMATIONS))
    v2 = os.path.normcase(os.path.abspath(os.path.join(ANIMATIONS, "AstralV2")))
    if (full == v1 or full.startswith(v1 + os.sep)) and not (full == v2 or full.startswith(v2 + os.sep)):
        raise PermissionError("V2 klip V1 klasorune yazilamaz (V2_SOZLESMESI 4b): %s" % out)
    return out


def build_clip(stage, spec, args):
    clip = spec["clip"]
    if not args.no_export:
        output_dir(clip, args.out_dir)           # cozumden once reddet
    stage.clear()
    ph, parts, motion, wid = solve(stage, spec, args.preview_weapon)
    rig, scene = stage.rig, stage.scene
    frames = motion.cached_frames()
    tr.bake_action(rig, frames, clip)
    stage.mirror_action()
    weapons = attach(stage, motion, parts)
    real = tr.sample_world(rig, scene, range(ph.n + 1))
    char = anim_character.load(stage, spec["character"]) if spec.get("character") else None
    metrics, blades, series = measure(rig, real, ph, motion, weapons, spec, stage.sockets)
    if char:
        metrics["characterScale"] = char.scale
        metrics["selfHits"] = char.self_hits(real)
        sh = char.shield_angles(real, rig)
        if sh:
            metrics["shield"] = sh
        rt = char.retarget(real, rig)
        if rt:
            metrics["retarget"] = rt
        if "reachAtImpact" in metrics:
            metrics["reachAtImpactScaled"] = round(metrics["reachAtImpact"] * char.scale, 3)
        faces = [k for k in spec.get("offHand", []) if "face" in k]
        if faces and char.shield_frame:
            err = 0.0
            for k in faces:
                f = int(clamp(round(ph.at(k["at"])), 0, ph.n))
                o, _up = char.shield_dirs(real[f], rig)
                err = max(err, math.degrees(tr.angle_between(o, rig.space.direction(*k["face"]))))
            metrics["shieldFaceError"] = round(err, 1)
    checks = acceptance(metrics, spec, ph, motion)
    ok = all(c["ok"] for c in checks if c["level"] == "error")
    sp = rig.space
    stance = spec.get("schema") == "tb.stance/1"
    man = {
        "schema": "tb.stance.manifest/1" if stance else "tb.move.manifest/1",
        "solver": 2,
        "clip": clip,
        "spec": spec,
        "length": round(ph.n / ph.fps, 6), "fps": ph.fps, "frameCount": ph.n,
        "character": spec.get("character"), "characterScale": char.scale if char else 1.0,
        "weaponId": None if char else wid, "weaponType": spec.get("weaponType"), "layer": spec.get("layer"),
        "attackId": spec.get("attackId") or spec.get("animationKey") or
                    (clip.split("_")[-1] if (spec.get("layer") == "weapon" and not stance) else ""),
        "metrics": metrics, "acceptance": checks, "ok": ok,
        "anatomy": {"pronationLimit": ab.PRON_LIMIT, "wristDeviation": list(ab.DEV_LIMIT), "wristFlexLimit": ab.WFLEX_LIMIT,
                    "elbow": list(ab.ELBOW_LIMIT), "humeralTwist": list(ab.HUMERAL_TWIST), "foreShare": ab.FORE_SHARE},
        "donor": ({"clip": motion.donor_spec["clip"], "arms": motion.donor_spec.get("arms", "RL"),
                   "warp": [round(t, 2) for t in motion.tau[:: max(1, ph.n // 12)]]} if motion.donor else None),
        "keySolve": motion.key_report,
        "rootStep": ([round(motion.root_step[0], 2), round(motion.root_step[1], 2), [round(v, 3) for v in motion.root_step[2]]]
                     if motion.root_step else None),
        "socket": {"constants": stage.sockets["constants"],
                   "rightHandLocal": [[round(v, 6) for v in row] for row in stage.sockets["R"]],
                   "leftHandLocal": [[round(v, 6) for v in row] for row in stage.sockets["L"]]},
        "fist": motion.fist, "warnings": motion.warnings,
        "generator": "Tools/AssetStudio/blender/anim_factory.py (anim_v2)",
    }
    if stance:
        man["kind"] = spec.get("kind", "idle")
        man["contacts"] = metrics.get("contacts")
        man["loop"] = ph.loop
        man["enemyType"] = spec.get("enemyType")
        if getattr(motion, "stride", 0):
            man["strideSpeed"] = round(motion.stride, 4)
            # oyunda model unityScale ile olceklenir: zemin hizi da olceklenir (kayitta BU deger kullanilir)
            man["strideSpeedScaled"] = round(motion.stride * (char.scale if char else 1.0), 4)
        if "contactAt" in spec:
            man["contactNormalized"] = round(ph.at(spec["contactAt"]) / ph.n, 5)
    else:
        man.update({
            "impactFrame": ph.fw, "impactNormalized": round(ph.fw / ph.n, 6),
            "phases01": {"windupEnd": round(ph.fw / ph.n, 6), "activeEnd": round(ph.fa / ph.n, 6)},
            "timingFrames": {"windup": ph.fw, "active": ph.fa - ph.fw, "recovery": ph.n - ph.fa},
            "motion": spec.get("motion"), "comboStep": spec.get("comboStep", 0), "motionClass": metrics.get("motionClass"),
            "enemyType": spec.get("enemyType"),
        })
    if blades:
        tb_ = []
        for f in range(ph.n + 1):
            e = {}
            for label, b in blades.items():
                pre = "" if label == "main" else "off"
                for k in ("base", "tip"):
                    key = (pre + k.capitalize()) if pre else k
                    e[key] = [round(c, 4) for c in sp.to_char(b[k][f])]
            tb_.append(e)
        man["bladeTrack"] = tb_

    out_dir = args.out_dir if args.no_export else output_dir(clip, args.out_dir)
    fbx = os.path.join(out_dir, clip + ".fbx")
    if not args.no_export and not args.preview_weapon:
        tr.export_clip_fbx(fbx, rig, scene, ph.n, clip, ph.fps)
    prev_dir = args.preview_dir or os.path.join(STUDIO_WORK, "work", "animation", "out")
    if args.preview_root:
        prev_dir = os.path.join(args.preview_root, clip)
    preview = {}
    tag = clip if not args.preview_weapon else "%s__%s" % (clip, wid)
    if not args.no_preview:
        if char:
            stage.show_character(char.id)
            stage.mirror_action()
        os.makedirs(prev_dir, exist_ok=True)
        ext = float(spec.get("viewExtent", 2.9))
        tiles = args.tiles or 40
        preview = av.render_motion(
            scene, sp, tag, prev_dir, os.path.join(args.debug_dir or os.path.join(STUDIO_WORK, "work", "animation", "tiles")),
            list(range(ph.n if ph.loop else ph.n + 1)), ph.phase, ph.fw,
            lambda f: [(series["speed"][f], av.BAR_SPEED), (series["twist"][f], av.BAR_TWIST)],
            views=tuple(args.views.split(",")), tile=(args.tile, args.tile), fps=ph.fps, video=not args.no_video,
            extent=ext, loops=3 if ph.loop else 1, max_tiles=tiles, center=tuple(spec.get("viewCenter", (0.0, 0.25, 0.92))))
        man["preview"] = preview
    if not args.no_export and not args.preview_weapon:
        if not args.no_verify:
            man["exportCheck"] = args.verify(rig, scene, fbx, real, ph)
        tb.save_json(os.path.join(out_dir, clip + ".move.json"), man)
    return {
        "ok": ok, "clip": clip, "fbx": fbx, "manifest": os.path.join(out_dir, clip + ".move.json"),
        "exported": not args.no_export, "frameCount": ph.n, "impactFrame": ph.fw,
        "metrics": {k: v for k, v in metrics.items() if k not in ("penetrationFrameList", "bladeTrack")},
        "strideSpeed": man.get("strideSpeed"),
        "keySolve": motion.key_report,
        "failed": [c["name"] for c in checks if not c["ok"] and c["level"] == "error"],
        "warned": [c["name"] for c in checks if not c["ok"] and c["level"] == "warn"],
        "preview": preview, "previewDir": prev_dir, "exportCheck": man.get("exportCheck"),
    }
