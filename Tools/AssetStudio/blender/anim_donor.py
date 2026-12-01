"""TempoBlade Asset Studio - govde donoru (gercek hareket) okuyucu.

Donor = insan hareketi (Mixamo FBX ya da lisansi temiz BVH/FBX). Burada hareket kahramanin
iskeletine (Human.rig, 52 kemik) aktarilir ve DINLENME POZUNA GORE DUNYA DONUSU (delta)
olarak tutulur; uretici bunlari zamanda buker, katmanlar ve bicak yolunu ustune cozer.

Aktarma (retarget): her kemikte D_kahraman = D_donor * F_donor_dinlenme * F_kahraman_dinlenme^T.
F: kemik yonu + mentese ekseni (kol: dirsegin one bukuldugu eksen, bacak: sag-sol ekseni,
el: avuc cercevesi). Govde, boyun, bas, kopru ve ayakta F ayni kabul edilir (yalniz delta),
boylece kahramanin kendi durus egrisi korunur. Donorun parmaklari kullanilmaz.

Donor kayit defteri: specs/moves/donors/donors.json (kimlik, dosya, lisans, kullanim notu).
Hicbir donor verisi repoya ham olarak yazilmaz.
"""
import json
import os

import bpy
from mathutils import Matrix, Vector

import tb_rig as tr
from tb_rig import bn

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
REGISTRY = os.path.join(HERE, "..", "specs", "moves", "donors", "donors.json")

BODY = ["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head"]
ARMS = ["Shoulder", "Arm", "ForeArm", "Hand"]
LEGS = ["UpLeg", "Leg", "Foot", "ToeBase"]


def all_bones():
    return BODY + [s + b for s in ("Left", "Right") for b in ARMS + LEGS]


def palm_basis(head, sn):
    """Elin avuc cercevesi [e1, n, e1 x n] (iki iskelette ayni fiziksel noktalardan)."""
    hand = head(sn + "Hand")
    v1 = head(sn + "HandMiddle1") - hand
    v2 = head(sn + "HandIndex1") - head(sn + "HandPinky1")
    n = v1.cross(v2).normalized()
    if sn == "Left":
        n = -n
    e1 = tr.perp(v1, n).normalized()
    return Matrix((e1, n, e1.cross(n))).transposed()


class Donor:
    """Kare basina: rot[kemik] = dinlenmeye gore dunya donusu (Quaternion), hips = karakter uzayi kaymasi,
    ankle[L/R] = karakter uzayi bilek konumu (kahraman olcegine getirilmis)."""

    def __init__(self, rig, path, name=None):
        self.name = name or os.path.splitext(os.path.basename(path))[0]
        self.path = path
        scene = bpy.context.scene
        fps0, base0 = scene.render.fps, scene.render.fps_base
        scene.render.fps, scene.render.fps_base = 30, 1.0      # donor kareleri her zaman 30 fps sayilir
        if path.lower().endswith(".bvh"):
            before = set(bpy.data.objects)
            bpy.ops.import_anim.bvh(filepath=path, axis_forward='-Z', axis_up='Y')
            new = [o for o in bpy.data.objects if o not in before]
            arm = next(o for o in new if o.type == 'ARMATURE')
        else:
            arm, new = tr.import_fbx_armature(path)
        act = arm.animation_data.action
        f0, f1 = (int(round(v)) for v in act.frame_range)
        self.fps = scene.render.fps / scene.render.fps_base
        mw = arm.matrix_world.copy()
        rest = {b.name: mw @ b.matrix_local for b in arm.data.bones}

        def dh(short):
            return rest[bn(short)].translation.copy()

        align = {b: Matrix.Identity(3) for b in all_bones()}
        fwd, side = Vector((0, -1, 0)), Vector((1, 0, 0))
        for sn in ("Left", "Right"):
            y1 = (dh(sn + "ForeArm") - dh(sn + "Arm")).normalized()
            y2 = (dh(sn + "Hand") - dh(sn + "ForeArm")).normalized()
            k = y1.cross(fwd).normalized()                  # T-poz: dirsek one bukulur
            hy1 = (rig.head(sn + "ForeArm") - rig.head(sn + "Arm")).normalized()
            hy2 = (rig.head(sn + "Hand") - rig.head(sn + "ForeArm")).normalized()
            hk = hy1.cross(hy2).normalized()
            align[sn + "Arm"] = tr.basis_yk(y1, k) @ tr.basis_yk(hy1, hk).transposed()
            align[sn + "ForeArm"] = tr.basis_yk(y2, k) @ tr.basis_yk(hy2, hk).transposed()
            align[sn + "Hand"] = palm_basis(dh, sn) @ palm_basis(rig.head, sn).transposed()
            for a, c in (("UpLeg", "Leg"), ("Leg", "Foot")):
                dy = (dh(sn + c) - dh(sn + a)).normalized()
                hy = (rig.head(sn + c) - rig.head(sn + a)).normalized()
                align[sn + a] = tr.basis_yk(dy, side) @ tr.basis_yk(hy, side).transposed()
        leg_d = (dh("LeftUpLeg") - dh("LeftLeg")).length + (dh("LeftLeg") - dh("LeftFoot")).length
        leg_h = (rig.head("LeftUpLeg") - rig.head("LeftLeg")).length + (rig.head("LeftLeg") - rig.head("LeftFoot")).length
        s = self.scale = leg_h / leg_d
        hips_rest = dh("Hips")
        sp = rig.space
        rest_inv = {n: tr.rot3(m).transposed() for n, m in rest.items()}
        self.rot, self.hips, self.ankle = [], [], {"L": [], "R": []}
        for f in range(f0, f1 + 1):
            scene.frame_set(f)
            fr = {}
            for b in all_bones():
                pb = arm.pose.bones.get(bn(b))
                if pb is not None:
                    d = tr.rot3(mw @ pb.matrix) @ rest_inv[bn(b)]
                    fr[b] = (d @ align[b]).to_quaternion()
            self.rot.append(fr)
            hp = (mw @ arm.pose.bones[bn("Hips")].matrix).translation
            self.hips.append(sp.vec_to_char((hp - hips_rest) * s))
            for sd in "LR":
                name = bn(tr.side_name(sd) + "Foot")
                p = (mw @ arm.pose.bones[name].matrix).translation
                q = sp.vec_to_char(Vector(((p.x - hips_rest.x) * s, (p.y - hips_rest.y) * s, 0.0)))
                q.z = rig.head(tr.side_name(sd) + "Foot").z + (p.z - rest[name].translation.z) * s
                self.ankle[sd].append(q)
        for q0, q1 in zip(self.rot, self.rot[1:]):
            for b in q1:
                if q1[b].dot(q0[b]) < 0:
                    q1[b].negate()
        self.n = len(self.rot) - 1
        for o in new:
            bpy.data.objects.remove(o)
        for a in list(bpy.data.actions):
            if a.users == 0:
                bpy.data.actions.remove(a)
        scene.render.fps, scene.render.fps_base = fps0, base0

    def at(self, t):
        """Kesirli donor karesi -> (rot sozlugu, kalca, {L/R: bilek})."""
        t = tr.clamp(t, 0.0, float(self.n))
        i = min(int(t), self.n - 1) if self.n > 0 else 0
        u = t - i
        if self.n == 0 or u < 1e-9:
            return ({k: q.copy() for k, q in self.rot[i].items()}, self.hips[i].copy(),
                    {s: self.ankle[s][i].copy() for s in "LR"})
        a, b = self.rot[i], self.rot[i + 1]
        return ({k: a[k].slerp(b[k], u) for k in a}, self.hips[i].lerp(self.hips[i + 1], u),
                {s: self.ankle[s][i].lerp(self.ankle[s][i + 1], u) for s in "LR"})


_cache = {}


def registry():
    with open(REGISTRY, encoding="utf-8") as fh:
        return json.load(fh)


def load(rig, name):
    """Kayit defterindeki donoru yukler (surec icinde onbellekli)."""
    if name in _cache:
        return _cache[name]
    reg = registry()["donors"]
    if name not in reg:
        raise KeyError("Donor kayitli degil: %s (specs/moves/donors/donors.json)" % name)
    rec = reg[name]
    if not rec.get("license") or not rec.get("allowed", False):
        raise PermissionError("Donorun lisansi dogrulanmamis: %s" % name)
    path = rec["file"]
    if not os.path.isabs(path):
        path = os.path.join(REPO, path)
    _cache[name] = Donor(rig, path, name)
    return _cache[name]
