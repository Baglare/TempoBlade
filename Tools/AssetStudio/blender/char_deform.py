"""TempoBlade Character Factory - hareketli deformasyon testi.

Gercek klipleri (Mixamo ya da studyo klibi) ve uc pozlari karaktere oynatir, kumas zincirlerini
Unity'deki AstralClothChains ile AYNI cozucuyle (90 Hz, ayni sabitler) simule eder, kare dizisi + video + olcum uretir.

  blender -b --factory-startup --python char_deform.py -- --blend <work.blend> --manifest <id.char.json>
      --out <klasor> [--state mixed:0] [--clips Hero_Run,Hero_Slash1] [--extremes 1] [--every 2]
      [--contact auto|none|Cape,Rag] [--require-contact] [--res 440] [--measure-forearm] [--no-render]

NOT: Mixamo klipleri 65 kemikli ve T-poz dinlenmelidir; studyo klipleri (Hero_<Tur>_...) ortak 52 kemikle
birebir aynidir. Unity ilkini Humanoid ile retarget eder; burada dunya donus farki + T-poz hizasi kullanilir
(Unity'nin kas uzayi cozumunun yaklasigi, birebir aynisi degil).
"""
import json
import math
import os
import shutil
import subprocess
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import tb_common as tb
import char_preview as pv

REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
ANIM = os.path.join(REPO, "Assets/_Project/Art/Animations")
CLIP_DIRS = ["AstralV2/Hero", "AstralV2/Enemy", "Hero", "Enemies"]     # ilk bulunan kazanir
P = "mixamorig:"


class Rig:
    """Kemik matrislerini elle cozer: kare basina depsgraph guncellemesi gerekmez."""

    def __init__(self, rig, man):
        self.rig = rig
        self.order = []

        def walk(b):
            self.order.append(b.name)
            for c in b.children:
                walk(c)
        for b in rig.data.bones:
            if b.parent is None:
                walk(b)
        self.rest = {b.name: b.matrix_local.copy() for b in rig.data.bones}
        self.parent = {b.name: (b.parent.name if b.parent else None) for b in rig.data.bones}
        self.rel = {n: (self.rest[self.parent[n]].inverted() @ self.rest[n]) if self.parent[n] else self.rest[n] for n in self.order}
        self.length = {b.name: b.length for b in rig.data.bones}
        self.chains = {}
        for c in man["clothBones"]:
            self.chains.setdefault(c["chain"], []).append(c)
        for v in self.chains.values():
            v.sort(key=lambda c: c["index"])
        self.cloth = {c["name"] for c in man["clothBones"]}
        self.colliders = man.get("colliders", [])
        self.state = {}
        missing = [c["bone"] for c in self.colliders if c["bone"] not in self.rest] + [c["name"] for c in man["clothBones"] if c["name"] not in self.rest]
        if missing:
            raise RuntimeError("manifestteki kemik iskelette yok: %s" % missing)
        if self.chains and not self.colliders:
            raise RuntimeError("kumas var ama collider yok: carpisma testi bosuna gecerdi")
        self.first_child = {b.name: self.capsule_child(b) for b in rig.data.bones}
        spine = {n: self.first_child.get(P + n) for n in ("Hips", "Spine2")}
        if spine != {"Hips": P + "Spine", "Spine2": P + "Neck"}:      # denetim: govde kapsulu bacaga/omuza yonelmesin
            raise RuntimeError("omurga kapsulu yanlis yonde: %s" % spine)
        self.prepare_cloth(None)

    @staticmethod
    def capsule_child(b):
        """AstralClothChains.SkeletonChild ile ayni: once Neck/Spine, yoksa ilk iskelet cocugu."""
        kids = [c.name for c in b.children if c.name.startswith(P)]
        return next((n for n in kids if n == P + "Neck" or n.startswith(P + "Spine")), kids[0] if kids else None)

    def solve(self, rot, hips=None):
        """rot: kemik -> istenen armatur uzayi donusu (3x3); verilmeyen kemik ebeveyni izler."""
        pose = {}
        for n in self.order:
            p = self.parent[n]
            base = (pose[p] @ self.rel[n]) if p else self.rest[n].copy()
            if n in rot:
                m = rot[n].to_4x4()
                m.translation = base.translation
                if p is None and hips is not None:
                    m.translation = hips
                pose[n] = m
            else:
                pose[n] = base
        return pose

    # --- AstralClothChains.cs ile AYNI kural ve sabitler (orasi degisirse burasi da degisir) ---
    STEP, ITER, GROUND, CAND, RINGS = 1 / 90.0, 8, 0.02, 8, 4

    def _capsules(self, pose):
        out = []
        for c in self.colliders:
            n = c["bone"]
            kid = self.first_child.get(n)
            a = pose[n].translation
            out.append((a, pose[kid].translation if kid else a, c["radius"]))
        return out

    def _rest(self, pose, bones):
        joints, tips = [], []
        m = pose[bones[0]["parent"]]
        for b in bones:
            m = m @ self.rel[b["name"]]
            joints.append(m.translation.copy())
            tips.append(m @ Vector((0, self.length[b["name"]], 0)))
        return joints, tips

    @staticmethod
    def _closest(a, b, p):
        ab = b - a
        l2 = ab.length_squared
        return a if l2 < 1e-8 else a + ab * max(0.0, min(1.0, (p - a).dot(ab) / l2))

    def _solve(self, name, i, anchor, p, rest_dir, caps, bend, bones):
        allow = self.allowed[name][i]
        ln = self.length[bones[i]["name"]]
        pb = bend[i - 1] if i else Quaternion()
        rest = pb @ rest_dir.normalized()
        lim = math.radians(bones[i]["maxAngle"])

        def depth(q):
            return max([allow[k] - (q - self._closest(x, y, q)).length for k, (x, y, _) in enumerate(caps)] + [0.0])
        for _ in range(self.ITER):
            for k, (x, y, _r) in enumerate(caps):
                away = p - self._closest(x, y, p)
                d = away.length
                if 1e-5 < d < allow[k]:
                    p = p + away * ((allow[k] - d) / d)
            if p.z < self.GROUND:
                p = Vector((p.x, p.y, self.GROUND))
            d = p - anchor
            d = d.normalized() if d.length > 1e-5 else Vector((0, 0, -1))
            q = rest.rotation_difference(d)
            if q.angle > lim:
                d = Quaternion(q.axis, lim) @ rest
            p = anchor + d * ln
        dp = depth(p)
        if dp > 0.001:                                # aci konisi icinde girisi olmayan en yakin yon
            frm = (p - anchor) / ln
            best, cost0 = p, dp * 1000
            side = rest.cross(Vector((0, 0, 1)) if abs(rest.z) < 0.9 else Vector((1, 0, 0))).normalized()
            oth = rest.cross(side)
            for ring in range(self.RINGS + 1):
                an = lim * ring / self.RINGS
                cnt = 1 if ring == 0 else self.CAND * 2
                for k in range(cnt):
                    t = 2 * math.pi * k / cnt
                    d = rest * math.cos(an) + (side * math.cos(t) + oth * math.sin(t)) * math.sin(an)
                    c = anchor + d * ln
                    if c.z < 0:
                        continue
                    cost = max(0.0, depth(c) - 0.001) * 1000 + math.degrees(frm.angle(d, 0.0)) * 0.001
                    if cost < cost0:
                        best, cost0 = c, cost
            p = best
        bend[i] = rest.rotation_difference((p - anchor).normalized()) @ pb
        return p

    def prepare_cloth(self, pose):
        """Dinlenme uzakligi kapsul yaricapindan kucukse parcacik disari firlatilmaz (Unity: allowed[])."""
        rest = {n: self.rest[n] for n in self.order}
        caps = self._capsules(rest)
        self.allowed = {}
        for name, bones in self.chains.items():
            _, tips = self._rest(rest, bones)
            self.allowed[name] = [[min(r, (t - self._closest(x, y, t)).length) for x, y, r in caps] for t in tips]

    def simulate(self, pose, dt=1 / 30.0, warm=False):
        caps = self._capsules(pose)
        steps = max(1, int(round(dt / self.STEP)))
        for name, bones in self.chains.items():
            J, T = self._rest(pose, bones)
            st = self.state.get(name)
            if st is None or warm:
                st = self.state[name] = dict(p=[t.copy() for t in T], l=[t.copy() for t in T], J=J, T=T, caps=caps)
            x, last = st["p"], st["l"]
            bend = [Quaternion()] * len(bones)
            for sn in range(1, steps + 1):
                f = sn / steps
                for i, b in enumerate(bones):
                    joint, tip = st["J"][i].lerp(J[i], f), st["T"][i].lerp(T[i], f)
                    anchor = joint if i == 0 else x[i - 1]
                    vel = (x[i] - last[i]) * (1 - b["damping"] * 0.35)
                    last[i] = x[i].copy()
                    q = x[i] + vel - Vector((0, 0, 9.81 * b["gravity"] * self.STEP ** 2))
                    q = q.lerp(anchor + (tip - joint), min(1.0, b["stiffness"] * 0.2))
                    x[i] = self._solve(name, i, anchor, q, tip - joint, caps, bend, bones)
            st["J"], st["T"] = J, T
            for i in range(len(bones)):               # cizilen poz son kez cozulur (hiz uretmez)
                anchor = J[0] if i == 0 else x[i - 1]
                q = self._solve(name, i, anchor, x[i], T[i] - J[i], caps, bend, bones)
                last[i] += q - x[i]
                x[i] = q
            cur = pose[bones[0]["parent"]]
            for i, b in enumerate(bones):
                base = cur @ self.rel[b["name"]]
                have = base.to_3x3().normalized() @ Vector((0, 1, 0))
                want = x[i] - base.translation
                rq = have.rotation_difference(want.normalized()) if want.length > 1e-6 else Quaternion()
                m = (rq.to_matrix() @ base.to_3x3().normalized()).to_4x4()
                m.translation = base.translation
                pose[b["name"]] = m
                cur = m

    def apply(self, pose):
        for n in self.order:
            p = self.parent[n]
            base = (pose[p] @ self.rel[n]) if p else self.rest[n]
            self.rig.pose.bones[n].matrix_basis = base.inverted() @ pose[n]
        bpy.context.view_layer.update()


CHILD = {"Shoulder": "Arm", "Arm": "ForeArm", "ForeArm": "Hand", "Hand": "HandMiddle1", "UpLeg": "Leg", "Leg": "Foot"}


def child_of(short):
    for S in ("Left", "Right"):
        if short.startswith(S):
            k = short[len(S):]
            if k in CHILD:
                return S + CHILD[k]
            if k.startswith("Hand") and k[-1] in "12":
                return S + k[:-1] + str(int(k[-1]) + 1)
    return None


def clip_path(name):
    for d in CLIP_DIRS:
        p = os.path.join(ANIM, d, name + ".fbx")
        if os.path.exists(p):
            return p
    raise FileNotFoundError("klip yok: %s (aranan: %s)" % (name, CLIP_DIRS))


class Clip:
    def __init__(self, name, R):
        before = set(bpy.data.objects)
        self.path = clip_path(name)
        bpy.ops.import_scene.fbx(filepath=self.path)
        self.objs = [o for o in bpy.data.objects if o not in before]
        self.src = next(o for o in self.objs if o.type == 'ARMATURE')
        self.range = [int(round(v)) for v in self.src.animation_data.action.frame_range]
        mw = self.src.matrix_world
        self.names = [n for n in R.order if n in self.src.data.bones]
        if len(self.names) < 50:
            raise RuntimeError("%s: klipte yalniz %d ortak kemik var (hareketsiz klip basarili sayilmasin)" % (name, len(self.names)))
        srest = {n: (mw @ self.src.data.bones[n].matrix_local) for n in self.names}
        self.srest = {n: m.to_3x3().normalized() for n, m in srest.items()}
        same = max((np.abs(np.array(self.srest[n]) - np.array(R.rest[n].to_3x3())).max() for n in self.names), default=9)
        self.native = bool(same < 1e-3)
        self.D = {}
        for n in self.names:
            p = R.parent[n]
            dp = self.D.get(p, Matrix.Identity(3))
            c = child_of(n[len(P):])
            cn = P + c if c else None
            if self.native:
                self.D[n] = Matrix.Identity(3)
            elif cn and cn in srest:
                d0 = dp @ (R.rest[cn].translation - R.rest[n].translation)
                d1 = srest[cn].translation - srest[n].translation
                self.D[n] = d0.rotation_difference(d1).to_matrix() @ dp
            elif "Hand" in n:
                self.D[n] = dp
            else:
                self.D[n] = Matrix.Identity(3)        # govde, bas, ayak: dunya hizasi ayni
        self.hip0 = srest[P + "Hips"].translation
        self.scale = R.rest[P + "Hips"].translation.z / max(self.hip0.z, 1e-6)

    def pose(self, frame, R):
        bpy.context.scene.frame_set(int(frame), subframe=frame - int(frame))
        mw = self.src.matrix_world
        rot = {}
        for n in self.names:
            m = (mw @ self.src.pose.bones[n].matrix).to_3x3().normalized()
            rot[n] = m @ self.srest[n].transposed() @ self.D[n] @ R.rest[n].to_3x3()
        hp = (mw @ self.src.pose.bones[P + "Hips"].matrix).translation
        hips = Vector((0, 0, 0)) + R.rest[P + "Hips"].translation
        dlt = (hp - self.hip0) * self.scale
        hips += Vector((dlt.x * 0.0, dlt.y * 0.0, dlt.z))   # yerinde oynat
        return R.solve(rot, hips)

    def free(self):
        for o in self.objs:
            bpy.data.objects.remove(o)


def rx(axis, deg):
    return Matrix.Rotation(math.radians(deg), 3, Vector(axis))


def extreme(kind, k):
    """Uc pozlar: kemik -> dunya donusu (dinlenmeye gore), kalca dususu. k 0..1 ile hareket ederek girilir."""
    z = 0.0
    r = {}
    for S, s in (("Left", 1), ("Right", -1)):
        if kind == "kollar_yukari":
            r[S + "Shoulder"] = rx((0, 1, 0), -22 * s * k)
            r[S + "Arm"] = rx((0, 1, 0), -118 * s * k)
            r[S + "ForeArm"] = rx((0, 1, 0), -118 * s * k) @ rx((1, 0, 0), 30 * k)
        elif kind == "derin_comelme":
            r[S + "UpLeg"] = rx((0, 1, 0), -22 * s * k) @ rx((1, 0, 0), -100 * k)
            r[S + "Leg"] = rx((0, 1, 0), -14 * s * k) @ rx((1, 0, 0), 32 * k)
            r[S + "Arm"] = rx((1, 0, 0), -40 * k)
            z = -0.50 * k
        elif kind == "genis_adim":
            f = 1 if S == "Left" else -1
            r[S + "UpLeg"] = rx((1, 0, 0), -62 * k if f > 0 else 42 * k)
            r[S + "Leg"] = rx((1, 0, 0), 18 * k if f > 0 else 66 * k)
            r[S + "Foot"] = rx((1, 0, 0), 0 if f > 0 else 48 * k)
            z = -0.24 * k
        elif kind == "burulma":
            r[S + "Shoulder"] = rx((0, 0, 1), 58 * k)
            r[S + "Arm"] = rx((0, 0, 1), 58 * k) @ rx((1, 0, 0), -55 * k)
            r[S + "ForeArm"] = rx((0, 0, 1), 58 * k) @ rx((1, 0, 0), -80 * k)
    if kind == "burulma":
        for i, b in enumerate(("Spine", "Spine1", "Spine2")):
            r[b] = rx((0, 0, 1), 58 * k * (i + 1) / 3)
        r["Neck"] = r["Head"] = rx((0, 0, 1), -10 * k)
    if kind == "derin_comelme":
        for i, b in enumerate(("Spine", "Spine1", "Spine2")):
            r[b] = rx((1, 0, 0), 24 * k * (i + 1) / 3)
    return r, z


def extreme_pose(kind, k, R):
    r, z = extreme(kind, k)
    rot = {P + n: m @ R.rest[P + n].to_3x3() for n, m in r.items()}
    rot[P + "Hips"] = R.rest[P + "Hips"].to_3x3()
    return R.solve(rot, R.rest[P + "Hips"].translation + Vector((0, 0, z)))


class NotMeasured(RuntimeError):
    """Olculemeyen denetim asla 0 ya da 'gecti' sayilmaz."""


class Meter:
    """Kenar uzamasi ve etegin bacaga girmesi.

    Bacak yaricapi sabit degil: 'body' etiketli agin uyluk/baldir koselerinden kemik basina olculur
    (medyanin %80'i). Etek ya da beden etiketi yoksa olcum NotMeasured verir.
    """
    LEGS = ("LeftUpLeg", "RightUpLeg", "LeftLeg", "RightLeg")

    def __init__(self, objs, R, tags):
        self.R, self.tags = R, tags
        self.data = []
        R.rig.data.pose_position = 'REST'
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        self.best = {}
        self.has_cloth_skirt = [o for o in objs if "skirt" in tags[o.name]]
        rad = {n: [] for n in self.LEGS}
        for o in objs:
            V = self.coords(o, dg)
            E = np.empty(len(o.data.edges) * 2, int)
            o.data.edges.foreach_get("vertices", E)
            E = E.reshape(-1, 2)
            L = np.linalg.norm(V[E[:, 0]] - V[E[:, 1]], axis=1)
            ok = L > 0.004
            if not ok.any():
                raise NotMeasured("%s: 4 mm'den uzun kenar yok, uzama olculemez" % o.name)
            cloth = self.cloth_mask(o)
            self.data.append((o, E[ok], L[ok], cloth))
            self.best[o.name] = (0, "", 0)
            if "body" in tags[o.name]:
                names = [g.name for g in o.vertex_groups]
                for v in o.data.vertices:
                    if not v.groups:
                        continue
                    g = max(v.groups, key=lambda q: q.weight)
                    n = names[g.group].replace(P, "")
                    if n in rad and g.weight > 0.8:
                        a, d, t = self.bone(R.rest, n, V[v.index][None])
                        if 0.2 < t[0] < 0.85:
                            rad[n].append(float(np.linalg.norm(V[v.index] - (a + t[0] * d))))
        R.rig.data.pose_position = 'POSE'
        short = [n for n, r in rad.items() if len(r) < 8]
        self.leg_error = None
        if not self.has_cloth_skirt:
            self.leg_error = "'skirt' etiketli gorunen modul yok"
        elif not sum(int(c.sum()) for o, _, _, c in self.data if o in self.has_cloth_skirt):
            self.leg_error = "'skirt' modullerinde kumas kemigine bagli kose yok"
        elif short:
            self.leg_error = "bacak yaricapi olculemedi ('body' etiketi/agirligi): %s" % short
        if not self.leg_error:
            thin = {n: round(float(np.median(r)), 4) for n, r in rad.items() if not 0.028 <= np.median(r) <= 0.20}
            if thin:
                self.leg_error = "bacak yaricapi inandirici degil (ag kemikten kaymis olabilir): %s" % thin
        self.radius = {} if self.leg_error else {n: float(np.median(r)) * 0.80 for n, r in rad.items()}
        self.base = None
        if not self.leg_error:
            # negatif kontrol: kumas koseleri uyluk eksenine tasinirsa olcum bunu YAKALAMALI
            o = self.has_cloth_skirt[0]
            a, d, _ = self.bone(R.rest, "LeftUpLeg", np.zeros((1, 3)))
            fake = np.repeat((a + 0.5 * d)[None], 10, 0)
            if self.inside(R.rest, fake).sum() != 10:
                raise NotMeasured("bacak denetimi negatif kontrolu yakalamadi")

    def bone(self, pose, n, V):
        m = pose[P + n]
        a = np.array(m.translation)
        d = np.array(m.to_3x3().normalized() @ Vector((0, self.R.length[P + n], 0)))
        return a, d, np.clip((V - a) @ d / (d @ d), 0.12, 1)

    def cloth_mask(self, o):
        idx = {g.index for g in o.vertex_groups if g.name in self.R.cloth}
        m = np.zeros(len(o.data.vertices), bool)
        for v in o.data.vertices:
            m[v.index] = sum(g.weight for g in v.groups if g.group in idx) > 0.15
        return m

    def inside(self, pose, V):
        hit = np.zeros(len(V), bool)
        for n, r in self.radius.items():
            a, d, t = self.bone(pose, n, V)
            hit |= np.linalg.norm(V - (a + t[:, None] * d), axis=1) < r
        return hit

    @staticmethod
    def coords(o, dg):
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        a = np.empty(len(me.vertices) * 3, np.float32)
        me.vertices.foreach_get("co", a)
        ev.to_mesh_clear()
        a = a.reshape(-1, 3)
        if not np.isfinite(a).all():
            raise NotMeasured("%s: sonlu olmayan kose" % o.name)
        M = np.array(o.matrix_world)
        return a @ M[:3, :3].T + M[:3, 3]

    def measure(self, pose, label):
        dg = bpy.context.evaluated_depsgraph_get()
        pen = tot = 0
        worst = (0.0, "")
        self.last = {}
        for o, E, L, cloth in self.data:
            V = self.last[o.name] = self.coords(o, dg)
            ratio = np.linalg.norm(V[E[:, 0]] - V[E[:, 1]], axis=1) / L
            p = float(np.percentile(ratio, 99.5))
            if p > self.best[o.name][0]:
                self.best[o.name] = (round(p, 3), label, round(float(ratio.max()), 2))
            if p > worst[0]:
                worst = (p, o.name)
            if not self.leg_error and o in self.has_cloth_skirt:
                pen += int(self.inside(pose, V[cloth]).sum())
                tot += int(cloth.sum())
        return dict(label=label, stretch995=round(worst[0], 3), module=worst[1],
                    legPenetration=None if self.leg_error else round(pen / tot, 4))


def long_groups(man):
    """Sirttan sarkan uzun kumas gruplari: koku Spine* olan ve zinciri 0,5 m'den uzun olanlar."""
    total, root = {}, {}
    for c in man["clothBones"]:
        total[c["chain"]] = total.get(c["chain"], 0.0) + c["length"]
        if c["index"] == 0:
            root[c["chain"]] = (c["group"], c["parent"])
    return sorted({g for ch, (g, par) in root.items() if par.startswith(P + "Spine") and total[ch] > 0.5})


class Contact:
    """Uzun kumas (pelerin) ile bacak/cizme AGININ temasi. Kapsul degil, cizilen ucgenler.

    tris : kumas ucgeniyle kesisen bacak ucgeni (cizme iki kumas kosesi arasindan gecse de yakalanir)
    verts: bacak kemigi ile bacak kosesi arasina kumas giren kose (kumas bacagi kesiyor) ve en buyuk derinlik
    axis : kumasi delen bacak kemigi sayisi (bacak tumuyle disari cikmis olsa da yakalanir)
    Parcalar: thigh, calf, foot. Olculemezse error dolar, sonuc null olur.
    """
    SEG = [("thigh", "UpLeg", "Leg"), ("calf", "Leg", "Foot"), ("foot", "Foot", "ToeBase")]

    def __init__(self, objs, R, man, tags, groups, dg):
        self.R, self.error, self.groups = R, None, groups
        self.cloth, self.leg, self.hits = [], [], {}
        known = {c["group"] for c in man["clothBones"]}
        missing = sorted(set(groups) - known)
        if not groups or missing:
            self.error = "kumas grubu yok: %s (manifestte: %s)" % (missing or "bos secim", sorted(known))
            return
        bones = {c["name"] for c in man["clothBones"] if c["group"] in groups}
        seg_of = {}
        for k, (_, b, _c) in enumerate(self.SEG):
            for S in ("Left", "Right"):
                seg_of[P + S + b] = (S, k)
                if b == "Foot":
                    seg_of[P + S + "ToeBase"] = (S, k)
        count = {}
        for o in objs:
            if {"weapon", "elite"} & set(tags[o.name]):
                continue
            me = o.data
            me.calc_loop_triangles()
            T = np.empty(len(me.loop_triangles) * 3, int)
            me.loop_triangles.foreach_get("vertices", T)
            T = T.reshape(-1, 3)
            names = {g.index: g.name for g in o.vertex_groups}
            cw, allc = np.zeros(len(me.vertices)), np.zeros(len(me.vertices))
            lab = np.full((len(me.vertices), 2), -1)
            for v in me.vertices:
                part = {}
                for g in v.groups:
                    n = names[g.group]
                    cw[v.index] += g.weight if n in bones else 0.0
                    allc[v.index] += g.weight if n in R.cloth else 0.0
                    if n in seg_of:
                        part[seg_of[n]] = part.get(seg_of[n], 0.0) + g.weight
                if part and sum(part.values()) > 0.6:
                    S, k = max(part, key=part.get)
                    lab[v.index] = (0 if S == "Left" else 1, k)
            ct = T[(cw[T] > 0.02).any(1)]
            if len(ct):
                self.cloth.append((o, ct))
            ok = (lab[T, 1] >= 0).all(1) & (allc[T] < 0.01).all(1) & (lab[T, 0] == lab[T[:, :1], 0]).all(1)
            lt = T[ok]
            if len(lt):
                tl = np.stack([lab[lt[:, 0], 0], lab[lt].max(1)[:, 1]], 1)
                self.leg.append((o, lt, tl, lab))
                for a_, b_ in map(tuple, tl):
                    count[(a_, b_)] = count.get((a_, b_), 0) + 1
        empty = [self.SEG[k][0] + "_" + "LR"[i] for i in (0, 1) for k in range(3) if count.get((i, k), 0) < 10]
        if sum(len(t) for _, t in self.cloth) < 50:
            self.error = "secilen grupta yeterli kumas ucgeni yok: %s" % groups
        elif empty:
            self.error = "bacak agi parcasi bulunamadi: %s" % empty
        if self.error:
            return
        self.legTris = {self.SEG[k][0]: int(sum(count.get((i, k), 0) for i in (0, 1))) for k in range(3)}
        self.rest_uv()
        self.controls(dg)

    def rest_uv(self):
        """Kumas ucgenlerinin dinlenme (aci, z) konumu: temas haritasi tarife geri yazilabilsin."""
        out = []
        for o, t in self.cloth:
            V = np.array([v.co[:] for v in o.data.vertices])
            c = V[t].mean(1)
            out.append(np.stack([np.degrees(np.arctan2(c[:, 0], -(c[:, 1] + 0.03))) % 360, c[:, 2]], 1))
        self.uv = np.concatenate(out)

    @staticmethod
    def soup(parts):
        V, T, n = [], [], 0
        for v, t in parts:
            V.append(v)
            T.append(t + n)
            n += len(v)
        return np.concatenate(V), np.concatenate(T)

    def controls(self, dg):
        """Olcum aracinin kendisi: kesin temas yakalanmali, kesin temassizlik yakalanmamali."""
        V, T = self.soup([(Meter.coords(o, dg), t) for o, t in self.cloth])
        tree = BVHTree.FromPolygons(V.tolist(), T.tolist())
        area = np.linalg.norm(np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]), axis=1)
        t = T[int(np.argmax(area))]
        c = V[t].mean(0)
        n = np.cross(V[t[1]] - V[t[0]], V[t[2]] - V[t[0]])
        n /= np.linalg.norm(n)
        e = (V[t[1]] - V[t[0]]) * 0.02
        # koseleri kumasin iki yaninda, kumas kosesine degmeyen ince ucgen: yalniz UCGEN gecisi
        cross = [(c + n * 0.03).tolist(), (c - n * 0.03).tolist(), (c + n * 0.03 + e).tolist()]
        far = [[x + 5.0 for x in q] for q in cross]
        hit = BVHTree.FromPolygons(cross, [(0, 1, 2)]).overlap(tree)
        miss = BVHTree.FromPolygons(far, [(0, 1, 2)]).overlap(tree)
        ray = self.through(tree, c - n * 0.05, c + n * 0.03)
        no_ray = self.through(tree, c + n * 5.0, c + n * 5.05)
        if not hit or miss or ray is None or no_ray is not None:
            raise NotMeasured("temas denetimi kontrolu basarisiz: kesisen %d, uzak %d, isin %s, bos isin %s" % (len(hit), len(miss), ray, no_ray))

    @staticmethod
    def through(tree, a, b):
        a, b = Vector(a), Vector(b)
        d = b - a
        L = d.length
        if L < 1e-5:
            return None
        h = tree.ray_cast(a, d / L, L)
        return None if h[0] is None else L - h[3]

    def measure(self, pose, coords, label):
        if self.error:
            return None
        V, T = self.soup([(coords[o.name], t) for o, t in self.cloth])
        tree = BVHTree.FromPolygons(V.tolist(), T.tolist())
        out = {n: dict(tris=0, verts=0, depthMm=0.0, axis=0) for n, _, _ in self.SEG}
        for o, t, tl, lab in self.leg:
            lv = coords[o.name]
            used = np.unique(t)
            mp = np.full(len(lv), -1)
            mp[used] = np.arange(len(used))
            pairs = BVHTree.FromPolygons(lv[used].tolist(), mp[t].tolist()).overlap(tree)
            for i in {x for x, _ in pairs}:
                out[self.SEG[tl[i, 1]][0]]["tris"] += 1
            for i, j in set(pairs):
                if tl[i, 1] > 0:
                    self.hits[j] = self.hits.get(j, 0) + 1
            for i in used:
                S, k = ("Left", "Right")[lab[i, 0]], lab[i, 1]
                name, b0, b1 = self.SEG[k]
                a = np.array(pose[P + S + b0].translation)
                d = np.array(pose[P + S + b1].translation) - a
                q = a + d * float(np.clip((lv[i] - a) @ d / (d @ d), 0, 1))
                dep = self.through(tree, q, lv[i])
                if dep is not None:
                    out[name]["verts"] += 1
                    out[name]["depthMm"] = max(out[name]["depthMm"], round(dep * 1000, 1))
        for name, b0, b1 in self.SEG:
            for S in ("Left", "Right"):
                if self.through(tree, pose[P + S + b0].translation, pose[P + S + b1].translation) is not None:
                    out[name]["axis"] += 1
        low = [out["calf"], out["foot"]]
        out["lowerLeg"] = dict(tris=sum(x["tris"] for x in low), verts=sum(x["verts"] for x in low),
                               depthMm=max(x["depthMm"] for x in low), axis=sum(x["axis"] for x in low))
        out["label"] = label
        return out

    def summary(self, report, rest):
        if self.error:
            return None
        clips = {}
        for q in report:
            c = clips.setdefault(q["label"].split("#")[0], dict(frames=0, lowerLegFrames=0, thighFrames=0, maxTris=0, maxVerts=0, maxDepthMm=0.0, axisFrames=0, worst=""))
            l, t = q["lowerLeg"], q["thigh"]
            c["frames"] += 1
            c["lowerLegFrames"] += bool(l["tris"] or l["verts"] or l["axis"])
            c["thighFrames"] += bool(t["tris"] or t["verts"] or t["axis"])
            c["axisFrames"] += bool(l["axis"])
            if l["tris"] > c["maxTris"]:
                c["worst"] = q["label"]
            c["maxTris"] = max(c["maxTris"], l["tris"])
            c["maxVerts"] = max(c["maxVerts"], l["verts"])
            c["maxDepthMm"] = max(c["maxDepthMm"], l["depthMm"])
        if not clips:
            raise NotMeasured("temas icin hic kare olculmedi")
        top = sorted(self.hits.items(), key=lambda x: -x[1])
        m = np.array([self.uv[j] for j, _ in top]) if top else np.zeros((0, 2))
        region = None if not len(m) else dict(thetaMin=round(float(m[:, 0].min()), 1), thetaMax=round(float(m[:, 0].max()), 1),
                                              zMin=round(float(m[:, 1].min()), 3), zMax=round(float(m[:, 1].max()), 3), triangles=len(m))
        bad = {k: v for k, v in clips.items() if v["lowerLegFrames"]}
        return dict(groups=self.groups, clothTris=int(sum(len(t) for _, t in self.cloth)), legTris=self.legTris, restPose=rest,
                    passed=not bad and not (rest["lowerLeg"]["tris"] or rest["lowerLeg"]["verts"] or rest["lowerLeg"]["axis"]), clips=clips,
                    contactRegion=region, hitMap=[[round(float(self.uv[j][0]), 1), round(float(self.uv[j][1]), 3), n] for j, n in top[:400]])


def main():
    a = tb.script_args()

    def get(k, d=None):
        return a[a.index(k) + 1] if k in a else d
    known = {"--blend", "--manifest", "--out", "--state", "--clips", "--extremes", "--every", "--res", "--samples",
             "--measure-forearm", "--no-render", "--contact", "--require-contact"}
    odd = [x for x in a if x.startswith("--") and x not in known]
    if odd:                                           # yok sayilan bir denetim secenegi 'gecti' gibi gorunmesin
        raise SystemExit("bilinmeyen secenek: %s" % odd)
    man = tb.load_json(get("--manifest"))
    out = get("--out")
    os.makedirs(out, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=get("--blend"))
    rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    objs = [o for o in bpy.data.objects if o.type == 'MESH']
    form, tier, elite = pv.parse_state(get("--state", man["forms"][0] + ":0"))
    pv.set_modules(objs, man["modules"], form, tier, elite)
    vis = [o for o in objs if not o.hide_render]
    for o in objs:
        o.hide_set(o.hide_render)
    rig.data.pose_position = 'POSE'
    pv.clear_pose(rig)
    R = Rig(rig, man)
    bpy.context.scene.render.fps = 30
    if "--measure-forearm" in a:
        res = {}
        for name in get("--clips", "Hero_Idle1,Hero_Idle3,Hero_Run").split(","):
            c = Clip(name, R)
            ups = []
            for f in np.linspace(c.range[0], c.range[1], 9):
                pose = c.pose(f, R)
                n = P + "LeftForeArm"
                inv = R.rest[n].to_3x3() @ pose[n].to_3x3().normalized().transposed()
                ups.append([list(inv @ Vector((0, 0, 1))), list(inv @ Vector((0, -1, 0))), list(inv @ Vector((1, 0, 0))),
                            list(pose[n].to_3x3() @ Vector((0, 1, 0)))])
            m = np.array(ups).mean(0).round(3).tolist()
            res[name] = dict(native=c.native, frames=[[round(v, 3) for v in u[0] + u[1]] for u in ups], upInRest=m[0], forwardInRest=m[1], leftInRest=m[2], forearmDirPosed=m[3])
            c.free()
        print("TB_RESULT " + json.dumps(res))
        return
    tags = {m["name"]: m["tags"] for m in man["modules"]}
    meter = Meter(vis, R, tags)
    want = get("--contact", "auto")
    contact, contact_report = None, []
    if want != "none":
        dg = bpy.context.evaluated_depsgraph_get()
        contact = Contact(vis, R, man, tags, long_groups(man) if want == "auto" else want.split(","), dg)
    rest_contact = None
    if contact and not contact.error:
        rest = {n: m.copy() for n, m in R.rest.items()}
        R.apply(rest)
        meter.measure(rest, "dinlenme")
        rest_contact = contact.measure(rest, meter.last, "dinlenme")
        contact.hits.clear()
    render = "--no-render" not in a
    if render:
        pv.scene_setup(int(get("--samples", "10")))
        pv.floor((0.05, 0.045, 0.065))
    res = int(get("--res", "440"))
    every = int(get("--every", "2"))
    frames_dir = os.path.join(out, "kareler")
    shutil.rmtree(frames_dir, ignore_errors=True)
    os.makedirs(frames_dir)
    seqs = []
    if get("--extremes", "1") == "1":
        for kind in ("kollar_yukari", "derin_comelme", "genis_adim", "burulma"):
            n = 26
            ks = [0.5 - 0.5 * math.cos(math.pi * min(1.0, i / 12)) if i < 17 else 0.5 + 0.5 * math.cos(math.pi * (i - 16) / 10) for i in range(n)]
            seqs.append((kind, None, ks))
    for name in [c for c in get("--clips", "Hero_Run,Hero_Slash1").split(",") if c]:
        seqs.append((name, Clip(name, R), None))
    report, sheet, idx = [], [], 0
    cams = [(24, 14), (205, 14)]
    for label, clip, ks in seqs:
        R.state.clear()
        frames = list(range(clip.range[0], clip.range[1] + 1)) if clip else list(range(len(ks)))
        loops = 2 if clip and "Run" in label else 1
        frames = frames * loops
        for j in range(14):                           # zincir oturma suresi
            R.simulate(clip.pose(frames[0], R) if clip else extreme_pose(label, ks[0], R), warm=(j == 0))
        picks = set(np.linspace(0, len(frames) - 1, 6).astype(int)) if clip else {0, 6, 9, 12, 16, 21}
        for i, f in enumerate(frames):
            pose = clip.pose(f, R) if clip else extreme_pose(label, ks[f], R)
            R.simulate(pose)
            if i % every and i not in picks:
                continue
            R.apply(pose)
            report.append(meter.measure(pose, "%s#%d" % (label, i)))
            if contact and not contact.error:
                contact_report.append(contact.measure(pose, meter.last, "%s#%d" % (label, i)))
            if render:
                tiles = []
                for c, (yaw, pitch) in enumerate(cams):
                    tiles.append(pv.view("f%05d_%d" % (idx, c), yaw, (0, 0, 0.95), 2.35, frames_dir, (res, res), pitch=pitch))
                if i in picks:
                    sheet.append((label, i, tiles))
            idx += 1
        if clip:
            clip.free()
    if not report:
        raise NotMeasured("hic kare olculmedi")
    errors = ["legPenetration olculmedi: " + meter.leg_error] if meter.leg_error else []
    csum = None
    if contact:
        if contact.error:
            errors.append("pelerin-bacak temasi olculmedi: " + contact.error)
        else:
            csum = contact.summary(contact_report, rest_contact)
            if "--require-contact" in a and not csum["passed"]:
                errors.append("pelerin baldir/cizme ile kesisiyor: %s" % {k: (v["lowerLegFrames"], v["maxTris"]) for k, v in csum["clips"].items() if v["lowerLegFrames"]})
    elif "--require-contact" in a:
        errors.append("pelerin-bacak temasi istenmedi ama zorunlu")
    summary = dict(ok=not errors, errors=errors, solver="AstralClothChains 90 Hz", legRadius={k: round(v, 4) for k, v in meter.radius.items()}, contact=csum, id=man["id"], state="%s:%s" % (form, tier), frames=len(report),
                   maxStretch995=max(r["stretch995"] for r in report), maxLegPenetration=None if meter.leg_error else max(r["legPenetration"] for r in report),
                   worstStretch=sorted(report, key=lambda r: -r["stretch995"])[:5], worstPenetration=[] if meter.leg_error else sorted(report, key=lambda r: -r["legPenetration"])[:5],
                   perModule={k: dict(p995=v[0], at=v[1], max=v[2]) for k, v in meter.best.items()},
                   clips={s[0]: ("studyo/yerel" if s[1] and s[1].native else "Mixamo/retarget" if s[1] else "uc poz") for s in seqs})
    if render:
        rows = [t for _, _, ts in sheet for t in ts[:1]] + [t for _, _, ts in sheet for t in ts[1:]]
        n = 6
        order = []
        for s in range(len(seqs)):
            block = sheet[s * n:(s + 1) * n]
            order += [b[2][0] for b in block] + [b[2][1] for b in block]
        summary["sheet"] = tb.contact_sheet(order or rows, os.path.join(out, "deformasyon_serit.png"), columns=n)
        ff = shutil.which("ffmpeg")
        if ff:
            vid = os.path.join(out, "deformasyon.mp4")
            cmd = [ff, "-y", "-loglevel", "error"]
            for c in (0, 1):
                cmd += ["-framerate", str(30 / every), "-i", os.path.join(frames_dir, "f%%05d_%d.png" % c)]
            cmd += ["-filter_complex", "hstack=inputs=2,format=yuv420p", "-c:v", "libx264", "-crf", "20", vid]
            try:
                subprocess.run(cmd, check=True, timeout=180)
                summary["video"] = vid
            except (subprocess.SubprocessError, OSError) as ex:
                summary["videoError"] = str(ex)[:200]
        else:
            summary["videoError"] = "ffmpeg yok"
    tb.save_json(os.path.join(out, "deformasyon.json"), dict(summary, all=report, contactFrames=contact_report))
    print("TB_RESULT " + json.dumps(summary, ensure_ascii=False))
    if errors:
        sys.exit(3)


if __name__ == "__main__":
    try:
        main()
    except Exception as ex:                           # Blender yakalanmamis hatada 0 ile cikar: bos gecis olmasin
        import traceback
        traceback.print_exc()
        print("TB_RESULT " + json.dumps({"ok": False, "errors": ["%s: %s" % (type(ex).__name__, ex)]}, ensure_ascii=False), flush=True)
        sys.exit(4)
