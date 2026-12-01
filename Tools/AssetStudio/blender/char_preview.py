"""TempoBlade Character Factory - onizleme: poz, isik, kamera, tabaka.

Modul olarak (char_factory taslak asamasi) ya da tek basina calisir:
  blender -b --factory-startup --python char_preview.py -- --blend <work.blend> --spec <id.json>
          --manifest <id.char.json> --out <klasor> [--states mixed:0,human:0] [--samples 48]
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tb_common as tb

P = "mixamorig:"


def rot(rig, bone, axis, deg):
    """Kemigi basi etrafinda dunya ekseninde dondurur."""
    pb = rig.pose.bones.get(P + bone) or rig.pose.bones.get(bone)
    h = pb.head.copy()
    R = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, Vector(axis)) @ Matrix.Translation(-h)
    pb.matrix = R @ pb.matrix
    bpy.context.view_layer.update()


def clear_pose(rig):
    for pb in rig.pose.bones:
        pb.matrix_basis = Matrix()
    bpy.context.view_layer.update()


def model_pose(rig):
    """Model tabakasi durusu: kollar asagi, dirsek acik, bacaklar kapali (kr-01 ile ayni)."""
    rig.data.pose_position = 'POSE'
    clear_pose(rig)
    for S, s in (("Left", 1), ("Right", -1)):
        rot(rig, S + "Arm", (0, 1, 0), 17 * s)
        rot(rig, S + "ForeArm", (1, 0, 0), 34)
        rot(rig, S + "ForeArm", (0, 1, 0), 6 * s)
        rot(rig, S + "Hand", (1, 0, 0), 14)
        rot(rig, S + "UpLeg", (0, 1, 0), 3.0 * s)
        rot(rig, S + "Foot", (0, 1, 0), -3.0 * s)
        for pb in rig.pose.bones:                     # kola bagli kumas yercekimine doner
            if not pb.name.startswith(P) and pb.parent and pb.parent.name == P + S + "Arm":
                rot(rig, pb.name, (0, 1, 0), -17 * s)


def clip_pose(rig, cloth, clip="Hero_Idle3", at=0.3, colliders=()):
    """Oyunun gercek bekleme klibinden poz (retarget + oturmus kumas)."""
    import char_deform as cd
    rig.data.pose_position = 'POSE'
    clear_pose(rig)
    R = cd.Rig(rig, {"clothBones": cloth, "colliders": list(colliders)})
    c = cd.Clip(clip, R)
    pose = c.pose(c.range[0] + (c.range[1] - c.range[0]) * at, R)
    for k in range(40):
        R.simulate(pose, warm=(k == 0))
    R.apply(pose)
    c.free()


def scene_setup(samples=48, cycles=True, bg=(0.0075, 0.0070, 0.0125)):
    sc = bpy.context.scene
    if cycles:
        from char_looks import use_gpu
        use_gpu(sc)
        sc.cycles.samples = samples
        sc.cycles.use_denoising = True
        sc.view_settings.view_transform = 'Standard'
    else:
        tb.set_engine(sc, samples)
    tb.setup_world(sc, bg, 1.0)
    for o in [o for o in bpy.data.objects if o.type in ('LIGHT', 'CAMERA')]:
        bpy.data.objects.remove(o)
    c = Vector((0, 0, 1.0))
    vio = tb.PALETTE["violet"]
    tb.add_light("Key", 'AREA', (0.9, -3.6, 2.9), 105, (0.95, 0.94, 1.0), 1.8, (0, 0, 1.15))
    tb.add_light("Fill", 'AREA', (-2.2, -3.2, 1.3), 40, (0.90, 0.88, 1.0), 2.6, c)
    tb.add_light("KeyBack", 'AREA', (-0.9, 3.6, 2.9), 95, (0.95, 0.94, 1.0), 1.8, (0, 0, 1.15))
    tb.add_light("RimL", 'AREA', (2.6, 1.2, 1.6), 52, vio, 1.0, c)
    tb.add_light("RimR", 'AREA', (-2.6, 1.2, 1.6), 52, vio, 1.2, c)
    tb.add_light("RimLF", 'AREA', (2.9, -0.7, 0.9), 5, vio, 1.0, c)
    tb.add_light("RimRF", 'AREA', (-2.9, -0.7, 0.9), 5, vio, 1.0, c)
    return sc


def floor(color=(0.030, 0.027, 0.040)):
    me = bpy.data.meshes.new("Floor")
    me.from_pydata([(-9, -9, 0), (9, -9, 0), (9, 9, 0), (-9, 9, 0)], [], [(0, 1, 2, 3)])
    ob = bpy.data.objects.new("Floor", me)
    bpy.context.scene.collection.objects.link(ob)
    m = bpy.data.materials.new("FloorMat")
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = 0.95
    me.materials.append(m)
    return ob


def view(name, yaw, target, scale, out, res, pitch=0.0, persp=None, dist=8.0):
    """yaw 0 = on (kamera -Y tarafinda), 90 = karakterin solu (+X)."""
    a, b = math.radians(yaw), math.radians(pitch)
    d = Vector((math.sin(a) * math.cos(b), -math.cos(a) * math.cos(b), math.sin(b)))
    t = Vector(target)
    cam = tb.add_camera("Cam_" + name, t + d * dist, t, ortho_scale=scale if persp is None else None)
    if persp:
        cam.data.type = 'PERSP'
        cam.data.angle = math.radians(persp)
    r = tb.render_to(os.path.join(out, name + ".png"), cam, res)
    bpy.data.objects.remove(cam)
    return r


def full_set(out, h=1.98, res=(600, 1000), head_z=1.755, yaws=(0, 90, 180), face=True):
    os.makedirs(out, exist_ok=True)
    s = h * 1.08
    full = [view("tam_%03d" % y, y, (0, 0, h * 0.5), s, out, res) for y in yaws]
    fs = []
    if face:
        for nm, y in (("yuz_on", 0), ("yuz_3c", 38), ("yuz_yan", 90)):
            fs.append(view(nm, y, (0, -0.05, head_z), 0.46, out, (600, 600)))
    return full, fs


def parse_state(st):
    """'mixed:3' ya da 'base:0:elite'."""
    a = st.split(":")
    if len(a) < 2 or (len(a) > 2 and a[2] != "elite"):
        raise ValueError("durum bicimi form:kademe[:elite] olmali: " + st)
    return a[0], int(a[1]), len(a) > 2


def set_modules(objs, modules, form, tier, elite=False):
    """Form, kademe ve elit durumuna gore gorunurluk. Bos ya da taninmayan secim hata verir."""
    meta = {m["name"]: m for m in modules}
    shown = 0
    for o in objs:
        m = meta.get(o.name)
        if m is None:
            raise RuntimeError("manifestte olmayan ag: " + o.name)
        on = elite if m.get("elite") else form in m["forms"] and m["tierMin"] <= tier <= m["tierMax"]
        o.hide_render = not on
        shown += on
    if not shown:
        raise RuntimeError("bu durumda gorunen modul yok: %s T%d" % (form, tier))


def game_set(out, pitches=(30, 35, 40, 45), px=150, h=1.87, yaw=25):
    """Oyun kamerasi: FOV 24, karakter boyu ~px piksel."""
    ps = []
    fl = floor()
    res = int(px * 1.75)
    for p in pitches:
        dist = (res / px * h * math.cos(math.radians(p))) / 2 / math.tan(math.radians(12))
        ps.append(view("oyun_%d" % p, yaw, (0, 0, h * 0.42), None, out, (res, res), pitch=p, persp=24, dist=dist))
    bpy.data.objects.remove(fl)
    return ps


def main():
    a = tb.script_args()

    def get(k, d=None):
        return a[a.index(k) + 1] if k in a else d
    spec = tb.load_json(get("--spec"))
    man = tb.load_json(get("--manifest"))
    out = get("--out")
    bpy.ops.wm.open_mainfile(filepath=get("--blend"))
    rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    objs = [o for o in bpy.data.objects if o.type == 'MESH']
    scene_setup(int(get("--samples", "48")))
    H = spec.get("previewHeight", 1.98)
    res = {}
    states = get("--states", "mixed:0").split(",")
    for k, st in enumerate(states):
        form, tier, elite = parse_state(st)
        set_modules(objs, man["modules"], form, tier, elite)
        for m in bpy.data.materials:                  # goz isigi kademeyle acilir
            n = m.node_tree.nodes.get("EMIT_GAIN") if m.node_tree else None
            if n:
                n.inputs["Scale"].default_value = man.get("eyeGlowByTier", [0, 0.9, 1.8, 3.2, 4.0])[tier] if m.name.endswith("Skin") else n["base"]
        d = os.path.join(out, "%s_T%d%s" % (form, tier, "_elit" if elite else ""))
        model_pose(rig)
        full, face = full_set(d, h=H, head_z=spec.get("previewHead", 1.755), face=(k == 0))
        if k == 0:                                    # savas beklemesi: silah/kalkan gercek pozda
            clip_pose(rig, man["clothBones"], spec.get("previewClip", "Hero_Sword_Idle"), colliders=man["colliders"])
            for y in (-30, 35, 150):
                view("bekleme_%d" % y, y, (0, 0, H * 0.46), H * 1.25, d, (760, 760), pitch=8)
        res[st] = dict(full=full, face=face)
        if k == 0:
            res[st]["game"] = game_set(d, h=spec.get("meshHeight", 1.87))
    print("TB_RESULT " + json.dumps({"ok": True, "views": res}))


if __name__ == "__main__":
    try:
        main()
    except Exception as ex:                           # Blender yakalanmamis hatada 0 ile cikar: bos gecis olmasin
        import traceback
        traceback.print_exc()
        print("TB_RESULT " + json.dumps({"ok": False, "errors": ["%s: %s" % (type(ex).__name__, ex)]}, ensure_ascii=False), flush=True)
        sys.exit(4)
