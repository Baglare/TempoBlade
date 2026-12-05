"""TempoBlade NPC klip fabrikasi (tb.npcclip/1): silahsiz NPC'lerin bekleme, konusma ve yoldas hareketleri.

Kahraman iskeleti (52 kemik) uzerinde anahtarlanan FK pozlari; ayaklar yerde kilitlidir (iki kemikli IK). Silah
cozucusu (anim_factory / anim_v2) bicak hedefi ister; bos elli bir dinleme ya da konusma pozunda bicak yoktur. Bu yuzden
NPC klipleri bu kucuk hatta uretilir, ayni FBX yazimi ve ayni geri okuma denetimi kullanilir (tb_rig).

Uretim (hero_esik.blend ACIK; dosya ASLA kaydedilmez):
  blender -b --factory-startup ArtSource/Hero/hero_esik.blend --python anim_npc.py -- build
          --specs "Tools/AssetStudio/specs/npc_clips/*.json" --out-dir Assets/_Project/Art/Generated/Animations/Npc
Onizleme (karakterin tam uretim .blend'i acik; kaydedilmez):
  blender -b --factory-startup <work>/<id>/<id>.blend --python anim_npc.py -- preview
          --clips <fbx1,fbx2,...> --out <klasor> [--times 0,0.25,0.5,0.75] [--views 0,35]

Tarif alanlari (acilar derece, karakter uzayinda donus vektoru: x = sag ekseni, y = ileri ekseni, z = yukari):
  pose           {kemik: [x, y, z]}  temel poz. Her kemigin donusu ebeveyninden miras alinir (FK).
  hips           [sag, ileri, yukari] m: kalcanin temel kaymasi
  keys           [{at, bones: {...}, hips: [...], feet: {L: [...], R: [...]}, footRot: {L: [...], R: [...]}}]
                 at 0..1. Eksik kemik 0 sayilir. Dongude Catmull-Rom periyodik, degilse uclar sabit.
  arms           {L|R: {hand: [x,y,z] karakter uzayi konum, pole: dirsek yonu}} (anahtarda da): iki kemikli kol IK
  aim            {L|R: {fingers: yon, palm: avucun baktigi yon}} (anahtarda da): el yonelimi; yoksa el on koldan miras
  curl           {L|R: 0..1} parmak bukulmesi (anahtarda da; varsayilan 0.35)
  life           {breath, breaths, sway, head, heads}: tam dongu sayisi kadar sinus (dikis yoktur)
  feet           "plant" (varsayilan; ayaklar dinlenme yerinde + anahtar kaymasi) ya da "free"
  events         {ad: 0..1}  oyunun olay anlari (or. bicagin elden ciktigi an)
Isaret: +x donusu ileri bakan kemigi yukari, dik kemigi ARKAYA yatirir; -x one egilir.
"""
import argparse
import glob
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tb_common as tb
import tb_rig as tr

SCHEMA = "tb.npcclip/1"
LEGS = (("L", "LeftUpLeg", "LeftLeg", "LeftFoot"), ("R", "RightUpLeg", "RightLeg", "RightFoot"))


def rotvec(rig, v):
    """Karakter uzayi donus vektoru (derece) -> dunya 3x3."""
    w = rig.space.vec(Vector(v))
    ang = math.radians(w.length)
    return Matrix.Rotation(ang, 3, w.normalized()) if ang > 1e-9 else Matrix.Identity(3)


def _cr(p0, p1, p2, p3, s):
    s2, s3 = s * s, s * s * s
    return 0.5 * ((2 * p1) + (-p0 + p2) * s + (2 * p0 - 5 * p1 + 4 * p2 - p3) * s2 + (-p0 + 3 * p1 - 3 * p2 + p3) * s3)


def sample(keys, u, loop):
    """keys: [(at, Vector)] artan at. u: 0..1. Catmull-Rom (dongu periyodik)."""
    if not keys:
        return None
    if len(keys) == 1:
        return keys[0][1].copy()
    ats = [k[0] for k in keys]
    vals = [k[1] for k in keys]
    n = len(keys)
    if loop:
        u = u % 1.0
        i = max(j for j in range(n) if ats[j] <= u) if u >= ats[0] else n - 1
        a0 = ats[i]
        a1 = ats[(i + 1) % n] + (1.0 if i + 1 >= n else 0.0)
        uu = u if u >= a0 else u + 1.0
        s = (uu - a0) / max(a1 - a0, 1e-6)
        return _cr(vals[(i - 1) % n], vals[i], vals[(i + 1) % n], vals[(i + 2) % n], s)
    if u <= ats[0]:
        return vals[0].copy()
    if u >= ats[-1]:
        return vals[-1].copy()
    i = max(j for j in range(n) if ats[j] <= u)
    s = (u - ats[i]) / max(ats[i + 1] - ats[i], 1e-6)
    s = s * s * (3 - 2 * s) if (i == 0 or i + 1 == n - 1) else s     # uclarda yumusak cikis/varis
    return _cr(vals[max(i - 1, 0)], vals[i], vals[i + 1], vals[min(i + 2, n - 1)], s)


ARMS = (("L", "LeftArm", "LeftForeArm", "LeftHand"), ("R", "RightArm", "RightForeArm", "RightHand"))
FINGERS = ("Index", "Middle", "Ring", "Pinky")


class Clip:
    def __init__(self, spec):
        self.spec = spec
        self.loop = bool(spec.get("loop", True))
        self.fps = int(spec.get("fps", 30))
        self.n = max(2, int(round(spec["length"] * self.fps)))
        keys = sorted(spec.get("keys", []), key=lambda k: k["at"])
        if not keys:
            keys = [{"at": 0.0}]
        bones = set(spec.get("pose", {}))
        for k in keys:
            bones |= set(k.get("bones", {}))
        self.bones = bones
        V = lambda x: Vector(x)
        Z = (0, 0, 0)
        self.tracks = {b: [(k["at"], V(k.get("bones", {}).get(b, Z))) for k in keys] for b in bones}
        self.hips = [(k["at"], V(k.get("hips", Z))) for k in keys]
        self.feet = {s: [(k["at"], V(k.get("feet", {}).get(s, Z))) for k in keys] for s in "LR"}
        self.foot_rot = {s: [(k["at"], V(k.get("footRot", {}).get(s, Z))) for k in keys] for s in "LR"}
        # kol IK: anahtarda yoksa temel 'arms' degeri; hic yoksa o kol FK kalir
        base_arms = spec.get("arms", {})
        self.arms = {}
        for s in "LR":
            if s not in base_arms and not any(s in k.get("arms", {}) for k in keys):
                continue
            hb = base_arms.get(s, {})
            hand = [(k["at"], V(k.get("arms", {}).get(s, {}).get("hand", hb.get("hand")))) for k in keys]
            pole = [(k["at"], V(k.get("arms", {}).get(s, {}).get("pole", hb.get("pole", (0, -1, 0))))) for k in keys]
            self.arms[s] = (hand, pole)
        ab = spec.get("aim", {})
        self.aim = {}
        for s in "LR":
            if s not in ab and not any(s in k.get("aim", {}) for k in keys):
                continue
            b0 = ab.get(s, {})
            self.aim[s] = ([(k["at"], V(k.get("aim", {}).get(s, {}).get("fingers", b0.get("fingers")))) for k in keys],
                           [(k["at"], V(k.get("aim", {}).get(s, {}).get("palm", b0.get("palm")))) for k in keys])
        cb = spec.get("curl", {})
        self.curl = {s: [(k["at"], Vector((k.get("curl", {}).get(s, cb.get(s, 0.35)), 0, 0))) for k in keys] for s in "LR"}

    def rot_at(self, bone, u):
        base = Vector(self.spec.get("pose", {}).get(bone, (0, 0, 0)))
        v = sample(self.tracks.get(bone, []), u, self.loop)
        return base + v if v is not None else base

    def life(self, u):
        """Nefes, agirlik salinimi, bas gezinmesi: tam dongu sayisi kadar sinus (dongude dikis yok)."""
        L = self.spec.get("life", {})
        out, hips = {}, Vector((0, 0, 0))
        tau = 2 * math.pi
        if L.get("breath"):
            b = L["breath"] * math.sin(tau * u * L.get("breaths", 1))
            out["Spine1"] = Vector((0.5 * b, 0, 0))
            out["Spine2"] = Vector((0.7 * b, 0, 0))
            out["Neck"] = Vector((-0.6 * b, 0, 0))
            out["LeftShoulder"] = Vector((0, -0.6 * b, 0))
            out["RightShoulder"] = Vector((0, 0.6 * b, 0))
        if L.get("sway"):
            s = L["sway"]
            hips += Vector((s * math.sin(tau * u), 0, -0.25 * s * abs(math.sin(tau * u))))
            out["Spine"] = out.get("Spine", Vector((0, 0, 0))) + Vector((0, -120 * s * math.sin(tau * u), 0))
        if L.get("head"):
            h, k = L["head"], L.get("heads", 1)
            out["Head"] = Vector((0.5 * h * math.sin(tau * u * 2 * k + 0.7), 0.3 * h * math.sin(tau * u * k + 1.9),
                                  h * math.sin(tau * u * k)))
        return out, hips


class Hands:
    """Parmak bukme eksenleri (dinlenme, dunya): avuc normali ve parmak yonunden."""

    def __init__(self, rig):
        self.axis = {}
        self.frame = {}
        for s, side in (("L", "Left"), ("R", "Right")):
            if not rig.has(side + "HandMiddle1"):
                continue
            hand = rig.head(side + "Hand")
            along = (rig.head(side + "HandMiddle1") - hand).normalized()
            lateral = (rig.head(side + "HandIndex1") - rig.head(side + "HandPinky1")).normalized()
            palm = along.cross(lateral).normalized()
            # avuc, basparmagin oldugu yuzdur: isaret basparmak ucuyla secilir
            thumb = rig.head(side + "HandThumb2") - hand
            if palm.dot(thumb) < 0:
                palm = -palm
            self.frame[tr.bn(side + "Hand")] = (along, palm)
            for f in FINGERS:
                for j in (1, 2, 3):
                    b = side + "Hand" + f + str(j)
                    if rig.has(b):
                        d = rig.dir(b)
                        self.axis[tr.bn(b)] = (d.cross(palm).normalized(), (1.0, 1.15, 0.8)[j - 1])
            for j in (1, 2, 3):
                b = side + "HandThumb" + str(j)
                if rig.has(b):
                    d = rig.dir(b)
                    self.axis[tr.bn(b)] = (d.cross(palm).normalized(), (0.25, 0.45, 0.5)[j - 1])


def pose_frame(rig, clip, u, hands=None):
    """u (0..1) anindaki poz. Tek gecis: kok -> uclar; kol ve bacak zincirleri kendi kemigine gelince IK ile cozulur."""
    life, life_hips = clip.life(u)
    pose = tr.Pose(rig)
    acc = {}
    plant_on = clip.spec.get("feet", "plant") == "plant"
    arm_of = {tr.bn(a[1]): a for a in ARMS if a[0] in clip.arms}
    leg_of = {tr.bn(l[1]): l for l in LEGS} if plant_on else {}
    done = set()
    curl = {s: sample(clip.curl[s], u, clip.loop).x for s in "LR"}

    def D_of(short):
        v = clip.rot_at(short, u) if short in clip.bones else Vector((0, 0, 0))
        if short in life:
            v = v + life[short]
        return rotvec(rig, v) if v.length > 1e-9 else Matrix.Identity(3)

    def keep_acc(name):
        acc[name] = pose.rot(name[len(tr.PREFIX):]) @ rig.rest_rot[name].transposed()

    for name in rig.order:
        if name in done:
            continue
        p = rig.parent[name]
        if not name.startswith(tr.PREFIX):            # kahraman disi ek kemik: dinlenme
            acc[name] = acc.get(p, Matrix.Identity(3)) if p else Matrix.Identity(3)
            pose.set_basis(name, Matrix.Identity(4))
            continue
        short = name[len(tr.PREFIX):]
        parent_acc = acc.get(p, Matrix.Identity(3)) if p else Matrix.Identity(3)
        if name in arm_of:
            s, up, lo, hd = arm_of[name]
            hand_t, pole_t = clip.arms[s]
            target = rig.space.point(sample(hand_t, u, clip.loop))
            pole = rig.space.vec(sample(pole_t, u, clip.loop))
            chain = rig.chain_rest(up, lo, hd)
            sh = pose.joint(up)
            mid, end, k, _ = tr.two_bone_ik(sh, target, chain["l1"], chain["l2"], pole)
            tr.apply_chain(pose, rig, up, lo, sh, mid, end, k, chain)
            keep_acc(tr.bn(up))
            keep_acc(tr.bn(lo))
            done |= {tr.bn(up), tr.bn(lo)}
            continue
        if name in leg_of:
            s, up, lo, ft = leg_of[name]
            off = sample(clip.feet[s], u, clip.loop)
            target = rig.head(ft) + rig.space.vec(off)
            chain = rig.chain_rest(up, lo, ft)
            side = 1.0 if s == "R" else -1.0
            pole = rig.space.vec(Vector((0.12 * side, 1.0, 0.0)))
            hip = pose.joint(up)
            mid, end, k, _ = tr.two_bone_ik(hip, target, chain["l1"], chain["l2"], pole, soft_from=0.995)
            tr.apply_chain(pose, rig, up, lo, hip, mid, end, k, chain)
            keep_acc(tr.bn(up))
            keep_acc(tr.bn(lo))
            fr = sample(clip.foot_rot[s], u, clip.loop)
            R = rotvec(rig, fr) if fr.length > 1e-9 else Matrix.Identity(3)
            pose.set_rot(ft, R @ rig.rest_rot[tr.bn(ft)])         # ayak yere paralel (kalcadan miras almaz)
            acc[tr.bn(ft)] = R
            done |= {tr.bn(up), tr.bn(lo), tr.bn(ft)}
            continue
        side = "L" if short.startswith("Left") else "R"
        if hands is not None and name in hands.frame and side in clip.aim:
            fd = rig.space.vec(sample(clip.aim[side][0], u, clip.loop)).normalized()
            pd = rig.space.vec(sample(clip.aim[side][1], u, clip.loop))
            r_along, r_palm = hands.frame[name]
            R = tr.basis_yk(fd, fd.cross(pd).normalized()) @ tr.basis_yk(r_along, r_along.cross(r_palm).normalized()).transposed()
            R = R @ D_of(short)
            acc[name] = R
            pose.set_rot(short, R @ rig.rest_rot[name])
            continue
        D = D_of(short)
        if hands is not None and name in hands.axis:
            ax, w = hands.axis[name]
            c = curl["L" if short.startswith("Left") else "R"]
            D = D @ Matrix.Rotation(math.radians(70.0 * c * w), 3, ax)
        C = parent_acc @ D
        acc[name] = C
        rot = C @ rig.rest_rot[name]
        if p is None:
            off = Vector(clip.spec.get("hips", (0, 0, 0))) + sample(clip.hips, u, clip.loop) + life_hips
            m = rot.to_4x4()
            m.translation = rig.rest[name].translation + rig.space.vec(off)
            pose.set_world(short, m)
        else:
            pose.set_rot(short, rot)
    return pose


def measure(rig, clip, poses):
    """Ayak kaymasi (planlanan disinda), dikis farki ve yere girme."""
    out = {"frames": len(poses)}
    worst_slide, worst_floor = 0.0, 0.0
    for s, up, lo, ft in LEGS:
        for i, p in enumerate(poses):
            u = i / clip.n
            off = sample(clip.feet[s], u, clip.loop)
            want = rig.head(ft) + rig.space.vec(off if off is not None else Vector((0, 0, 0)))
            if clip.spec.get("feet", "plant") == "plant":
                worst_slide = max(worst_slide, (p.head(ft) - want).length)
            worst_floor = min(worst_floor, p.head(ft).z - rig.head(ft).z)
    out["footMissMax"] = round(worst_slide, 4)
    out["footBelowRest"] = round(-worst_floor, 4)
    if clip.loop:
        a, b = poses[0], poses[-1]
        out["loopSeamDeg"] = round(max(tr.rot_diff_deg(a.world[n], b.world[n]) for n in rig.order), 3)
    # gecici hiz siniri: kare basina en hizli kemik donusu (60 fps esdegeri)
    fast, fast_at = 0.0, ""
    for i in range(1, len(poses)):
        for n in rig.order:
            d = tr.rot_diff_deg(poses[i - 1].world[n], poses[i].world[n]) * clip.fps / 60.0
            if d > fast:
                fast, fast_at = d, "%s@%d" % (n[len(tr.PREFIX):], i)
    out["maxDegPerFrame60"] = round(fast, 2)
    out["fastest"] = fast_at
    errs = []
    if out["footMissMax"] > 0.012:
        errs.append("ayak hedefe ulasmiyor: %.3f m" % out["footMissMax"])
    if clip.loop and out["loopSeamDeg"] > 1.0:
        errs.append("dongu dikisi %.2f derece" % out["loopSeamDeg"])
    if out["maxDegPerFrame60"] > clip.spec.get("maxDegPerFrame60", 30.0):
        errs.append("kare basina %.1f derece donus (sicrama)" % out["maxDegPerFrame60"])
    out["errors"] = errs
    return out


def build(args):
    arm = bpy.data.objects.get(tr.ARM_NAME)
    if arm is None:
        raise RuntimeError("Sahne hero_esik.blend degil: %s bulunamadi" % tr.ARM_NAME)
    for o in bpy.data.objects:
        if o.type == 'ARMATURE' and o is not arm:
            o.hide_viewport = True
    arm.data.pose_position = 'POSE'
    rig = tr.Rig(arm)
    hands = Hands(rig)
    scene = bpy.context.scene
    paths = []
    for item in args.specs.split(","):
        paths += sorted(glob.glob(item)) or [item]
    results = []
    for path in paths:
        spec = tb.load_json(path)
        if spec.get("schema") != SCHEMA:
            continue
        try:
            clip = Clip(spec)
        except TypeError as exc:
            results.append({"clip": spec.get("clip"), "ok": False, "error": "tarif eksik (anahtarsiz kol/aim degeri icin temel deger yok): %s" % exc})
            print("NPCKLIP", spec.get("clip"), "HATA", results[-1]["error"])
            continue
        poses = [pose_frame(rig, clip, i / clip.n, hands) for i in range(clip.n + 1)]
        if clip.loop:          # son kare ilk kareyle ayni olur (u = 1 = 0); dongude tekrar oynamaz
            poses[-1] = pose_frame(rig, clip, 0.0, hands)
        frames = []
        for p in poses:
            p.fill()
            frames.append({n: p.basis[n] for n in rig.order})
        m = measure(rig, clip, poses)
        name = spec["clip"]
        action = tr.bake_action(rig, frames, name)
        fbx = os.path.join(args.out_dir, name + ".fbx")
        res = {"clip": name, "metrics": m}
        if not args.no_export:
            tr.export_clip_fbx(fbx, rig, scene, clip.n, name, clip.fps)
            real = tr.sample_world(rig, scene, range(clip.n + 1))
            res["exportCheck"] = verify(rig, scene, fbx, real)
            man = {
                "schema": "tb.npcclip.manifest/1", "clip": name, "character": spec.get("character"),
                "role": spec.get("role", ""), "length": clip.n / clip.fps, "fps": clip.fps, "frames": clip.n,
                "loop": clip.loop, "events": spec.get("events", {}), "metrics": m, "exportCheck": res["exportCheck"],
                "identity": spec.get("identity", ""), "spec": os.path.relpath(path, args.repo).replace("\\", "/"),
            }
            man["ok"] = not m["errors"] and res["exportCheck"].get("ok", False)
            tb.save_json(os.path.join(args.out_dir, name + ".npcclip.json"), man)
            res["ok"] = man["ok"]
        else:
            res["ok"] = not m["errors"]
        arm.animation_data.action = None
        bpy.data.actions.remove(action)
        results.append(res)
        print("NPCKLIP", name, "ok" if res["ok"] else "HATA", json.dumps(m))
    return {"ok": all(r["ok"] for r in results), "clips": results}


def verify(rig, scene, fbx, real):
    before = set(bpy.data.objects)
    try:
        other, _ = tr.import_fbx_armature(fbx)
        if other is None:
            return {"ok": False, "error": "FBX'te armatur yok"}
        out = tr.compare_rest(rig, other)
        out.update(tr.compare_animation(real, other, scene))
        out["ok"] = bool(out["restPosMax"] < 1e-3 and out["animPosMax"] < 2e-3 and out["animRotMaxDeg"] < 0.5
                         and not out["missing"] and out["hierarchyMatch"])
        for k, v in list(out.items()):
            if isinstance(v, float):
                out[k] = round(v, 5)
        return out
    finally:
        for o in [o for o in bpy.data.objects if o not in before]:
            data = o.data
            bpy.data.objects.remove(o)
            if data is not None and data.users == 0 and isinstance(data, bpy.types.Armature):
                bpy.data.armatures.remove(data)


# --- onizleme -----------------------------------------------------------------------------------

def preview(args):
    import char_preview as cp
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE' and any(b.name == tr.bn("Hips") for b in o.data.bones))
    for o in bpy.data.objects:
        if o.type == 'MESH' and (o.name.startswith("Elite") or "_elite" in o.name.lower()):
            o.hide_render = True
    sc = cp.scene_setup(samples=args.samples, cycles=not args.eevee)
    cp.floor()
    os.makedirs(args.out, exist_ok=True)
    times = [float(t) for t in args.times.split(",")]
    views = [int(v) for v in args.views.split(",")]
    tiles = []
    for fbx in args.clips.split(","):
        before = set(bpy.data.objects)
        src, _ = tr.import_fbx_armature(fbx)
        act = src.animation_data.action
        for o in [o for o in bpy.data.objects if o not in before]:
            if o is not src:
                bpy.data.objects.remove(o)
        src.hide_render = True                       # gorunur kalmali: gizli nesnenin animasyonu degerlendirilmez
        name = os.path.splitext(os.path.basename(fbx))[0]
        n = int(round(act.frame_range[1]))
        for t in times:
            sc.frame_set(int(round(t * n)))
            bpy.context.view_layer.update()
            for pb in arm.pose.bones:
                q = src.pose.bones.get(pb.name)
                pb.matrix_basis = q.matrix_basis.copy() if q is not None else Matrix()
            bpy.context.view_layer.update()
            for y in views:
                tiles.append(cp.view("%s_%03d_%03d" % (name, int(t * 100), y), y, (0, 0, 1.0), 2.25, args.out, (420, 640),
                                     pitch=args.pitch))
        bpy.data.objects.remove(src)
    sheet = tb.contact_sheet(tiles, os.path.join(args.out, "tabaka.png"), columns=len(times) * len(views))
    return {"ok": True, "sheet": sheet, "tiles": len(tiles)}


def main():
    argv = tb.script_args()
    ap = argparse.ArgumentParser()
    ap.add_argument("mode", choices=["build", "preview"])
    ap.add_argument("--specs", default="")
    ap.add_argument("--out-dir", default="")
    ap.add_argument("--repo", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..")))
    ap.add_argument("--no-export", action="store_true")
    ap.add_argument("--clips", default="")
    ap.add_argument("--out", default="")
    ap.add_argument("--times", default="0,0.25,0.5,0.75")
    ap.add_argument("--views", default="0,35")
    ap.add_argument("--pitch", type=float, default=8.0)
    ap.add_argument("--samples", type=int, default=24)
    ap.add_argument("--eevee", action="store_true")
    args = ap.parse_args(argv)
    try:
        res = build(args) if args.mode == "build" else preview(args)
    except Exception as exc:
        import traceback
        traceback.print_exc()
        res = {"ok": False, "error": "%s: %s" % (type(exc).__name__, exc)}
    print("TB_RESULT " + json.dumps(res))


main()
