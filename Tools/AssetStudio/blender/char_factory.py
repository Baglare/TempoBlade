"""TempoBlade Character Factory - orkestrasyon: tarif -> moduller -> atlas/bake -> FBX + manifest.

  blender -b --factory-startup --python char_factory.py -- --spec <id.json> --stage draft|full
          [--out <Art/Generated/Characters>] [--work D:/TempoBladeStudio/work/character]
          [--only Head,Hair] [--states mixed:0,demon:3] [--views 0,90,180] [--no-face] [--samples 32] [--cams gogus:0:1.4:0.8]

draft: prosedurel gorunuslerle hizli Cycles onizleme (bake yok, FBX yok).
full : atlas paketleme, bake, FBX, manifest, calisma .blend dosyasi.
Son satir: TB_RESULT {json}
"""
import json
import math
import os
import shutil
import sys

import bpy
import numpy as np

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import tb_common as tb
import char_core as cc
import char_parts as cp
import char_head                # noqa: F401  (parca kayitlari)
import char_looks as cl
import char_preview as pv

REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
WORK = os.environ.get("TB_STUDIO_WORK", "D:/TempoBladeStudio") + "/work/character"
BASE = "hero_base.blend"
ATLAS = {"skin": "skin", "skin_face": "skin", "hair": "hair", "hair_white": "hair"}
SHADER = {"main": "cloth", "skin": "skin", "hair": "cloth", "astral": "crystal"}


def atlas_of(look):
    if look in ATLAS:
        return ATLAS[look]
    return "astral" if look.startswith(("glow", "void")) else "main"


def slot_atlas(slot):
    return atlas_of(slot.material.name[3:])           # LK_<look>


def load_base():
    """ArtSource yalniz okunur: kopya calisma alaninda acilir."""
    src = os.path.join(REPO, "ArtSource", "Hero", BASE)
    dst = os.path.join(WORK, "src", BASE)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    if not os.path.exists(dst) or os.path.getsize(dst) != os.path.getsize(src):
        shutil.copyfile(src, dst)
    bpy.ops.wm.open_mainfile(filepath=dst)
    for o in list(bpy.data.objects):
        if o.name not in ("Human", "Human.rig"):
            bpy.data.objects.remove(o)
    return bpy.data.objects["Human"], bpy.data.objects["Human.rig"]


def load_spec(path):
    """'extends' zinciri: alt tarif ustunkinin alanlarini ezer, moduller ada gore birlesir."""
    spec = tb.load_json(path)
    if not spec.get("extends"):
        return spec
    base = load_spec(os.path.join(os.path.dirname(path), spec["extends"] + ".json"))
    mods = {m["name"]: m for m in base.get("modules", [])}
    for m in spec.get("modules", []):
        mods[m["name"]] = m
    for n in spec.get("removeModules", []):
        mods.pop(n, None)
    out = {**base, **spec}
    out["modules"] = list(mods.values())
    out["partSets"] = {**base.get("partSets", {}), **spec.get("partSets", {})}
    return out


ELITE = dict(opening=75, openingDir=180, radius=0.215, width=0.040, height=0.030, clearance=0.055, tilt=10, splinters=3,
             look="plate_face", glow="glow_violet", spin=28.0, scale=1.10, emission=2.0)


def add_elite(ctx, spec, mods):
    """Her dusmana uygulanan elit isareti (Art Bible 6.3): basin ustunde TAMAMLANMAMIS, donen hale.
    opening: aciklik (derece), openingDir: acikligin yonu (0 on, 90 karakterin solu, 180 arka). Varsayilan KAPALI."""
    e = {**ELITE, **(spec.get("elite") or {})}
    if not 30 <= e["opening"] <= 200:
        raise ValueError("elite.opening 30-200 derece olmali: hale kirik kalmali ve halka okunmali")
    tops = [v[:, 2].max() for m in mods if "head" in m.meta.get("tags", []) for v in m.V]
    if not tops:
        raise RuntimeError("elit hale icin 'head' etiketli modul yok")
    c = [0.0, -0.045, float(max(tops)) + e["clearance"]]
    cc.add_helper_bone(ctx.body, "Elite_HaloSpin", c, [c[0], c[1], c[2] + 0.08], "Head", role="spin", axis="y", degPerSec=e["spin"], module="Elite_Halo")
    half, mid = e["opening"] / 2, e["openingDir"]
    start, end = mid + half, mid + 360 - half        # dolu yay
    cut = start + (end - start) * 0.58               # iki parcali: arada ince fay
    arcs = [[start, cut - 4, 0, 0], [cut + 4, end, 0.004, 0.004]]
    n = e["splinters"]
    for k in range(n):                                # acikliktaki kopuk parcalar (araliklari esit degil)
        a = mid - half + e["opening"] * (k + 0.62) / (n + 0.3)
        w = 5.5 - 1.2 * k
        arcs.append([a - w / 2, a + w / 2, 0.018 * (k + 1), 0.016 * (k % 2) - 0.004])
    mod = cc.Module("Elite_Halo", tags=["elite", "glow"], smooth=12)
    cp.PARTS["halo"](ctx, mod, dict(center=c, rot=[-e["tilt"], 0, 0], r=e["radius"], w=e["width"], h=e["height"], step=11, look=e["look"],
                                    glow=e["glow"], weights={"Elite_HaloSpin": 1}, arcs=arcs))
    mods.append(mod)
    spec["modules"] = [m for m in spec["modules"] if m["name"] != "Elite_Halo"] + [
        dict(name="Elite_Halo", parts=[], tags=["elite", "glow"], tierMin=99, tierMax=99, elite=True)]
    spec["_elite"] = dict(defaultOn=False, modules=["Elite_Halo"], spinBone="Elite_HaloSpin", degPerSec=e["spin"], scaleMultiplier=e["scale"],
                          emissionMultiplier=e["emission"], opening=e["opening"], openingDir=e["openingDir"], centerZ=round(c[2], 3))


def build(spec):
    human, rig = load_base()
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()
    rest = {b.name: np.array(b.matrix_local) for b in rig.data.bones}
    body = cc.Body(human, rig, spec.get("body", {}))
    if spec.get("rigOps"):
        import char_exotic
        char_exotic.apply(body, spec["rigOps"])
    charts = cc.make_charts(body)
    ctx = cp.Ctx(body, charts, spec)
    cp.define_groups(ctx)
    mods = []
    shared = spec.get("partSets", {})
    for m in spec["modules"]:
        mod = cc.Module(m["name"], **{k: v for k, v in m.items() if k != "name"})
        for p in m["parts"]:
            if "use" in p:                            # ortak parca takimi + yerel gecersiz kilmalar
                plist = [{**q, **{k: v for k, v in p.items() if k != "use"}} for q in shared[p["use"]]]
            else:
                plist = [p]
            for q in plist:
                if q.get("skip") or "type" not in q:
                    continue
                try:
                    cp.PARTS[q["type"]](ctx, mod, q)
                except Exception:
                    print("PARCA HATASI:", m["name"], json.dumps(q)[:400])
                    raise
        if spec.get("headScale", 1.0) != 1.0 and {"head", "horn"} & set(m.get("tags", [])):
            mod.V = [cc.scale_head(v, spec["headScale"]) for v in mod.V]
        mods.append(mod)
    if spec["kind"] == "enemy" and spec.get("elite") is not False and not spec.get("experimental"):
        add_elite(ctx, spec, mods)
    bpy.data.objects.remove(human)
    looks = cl.Looks(spec)
    objs = []
    for mod in mods:
        ob = cc.to_object(mod, body, looks)
        objs.append(ob)
        me = ob.data                                  # Met: paketlenmeden onceki metre UV'si (ada basina kaydirilmis)
        met = me.uv_layers.new(name="Met")
        buf = np.empty(len(me.loops) * 2, np.float32)
        me.uv_layers["UVMap"].data.foreach_get("uv", buf)
        reps = [len(f) for f in mod.F]
        if sum(reps) == len(me.loops):
            isl = np.repeat(np.array(mod.island, float), reps)
            buf = buf + np.stack([np.sin(isl * 12.9898) * 7.0, np.cos(isl * 78.233) * 7.0], 1).ravel()
        met.data.foreach_set("uv", buf.astype(np.float32))
    cc.build_cloth_bones(body)
    rig.data.pose_position = 'POSE'
    now = {b.name: np.array(b.matrix_local) for b in rig.data.bones}
    drift = None if spec.get("rigOps") else float(max(np.abs(now[n] - rest[n]).max() for n in rest))
    return body, rig, mods, objs, drift


def cloth_records(body):
    return [dict(name=c["name"], parent=c["parent"], chain=c["chain"], group=c["group"], index=c["index"],
                 length=round(float(np.linalg.norm(c["tail"] - c["head"])), 4), stiffness=c["stiffness"],
                 damping=c["damping"], gravity=c["gravity"], radius=c["radius"], maxAngle=c["maxAngle"]) for c in body.cloth]


def manifest_modules(spec, objs):
    by = {o.name: o for o in objs}
    return [dict(name=m["name"], forms=m.get("forms", spec.get("forms", ["mixed"])), tierMin=m.get("tierMin", 0),
                 tierMax=m.get("tierMax", 4), tris=tb.tri_count(by[m["name"]]), tags=m.get("tags", []),
                 **({"elite": True, "defaultVisible": False} if m.get("elite") else {})) for m in spec["modules"]]


def pack(objs, sizes):
    """Her atlas icin gecici birlesik agda Blender paketleyicisi; UV'ler geri yazilir."""
    info = {}
    for atlas in sorted({slot_atlas(s) for o in objs for s in o.material_slots}):
        V, F, UV, refs = [], [], [], []
        for o in objs:
            me = o.data
            mine = [slot_atlas(s) == atlas for s in o.material_slots]
            uvd = me.uv_layers["UVMap"].data
            base = len(V)
            V += [v.co[:] for v in me.vertices]
            for p in me.polygons:
                if mine[p.material_index]:
                    F.append([base + i for i in p.vertices])
                    UV.append([tuple(uvd[li].uv) for li in p.loop_indices])
                    refs.append((o, list(p.loop_indices)))
        me = bpy.data.meshes.new("pack")
        me.from_pydata(V, [], F)
        layer = me.uv_layers.new(name="UVMap")
        layer.data.foreach_set("uv", [c for f in UV for q in f for c in q])
        ob = bpy.data.objects.new("pack", me)
        bpy.context.scene.collection.objects.link(ob)
        for o in bpy.data.objects:
            o.select_set(o == ob)
        bpy.context.view_layer.objects.active = ob
        size = sizes.get(atlas, 1024)
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.select_all(action='SELECT')
        bpy.ops.uv.pack_islands(rotate=True, rotate_method='CARDINAL', scale=True, margin_method='FRACTION',
                                margin=2.5 / size, shape_method='CONCAVE')
        bpy.ops.object.mode_set(mode='OBJECT')
        me = ob.data
        new = np.empty(len(me.loops) * 2, np.float32)
        me.uv_layers[0].data.foreach_get("uv", new)
        new = new.reshape(-1, 2)
        a3 = a2 = 0.0
        i = 0
        for f, (o, lis) in zip(me.polygons, refs):
            q = new[i:i + len(lis)]
            i += len(lis)
            a2 += abs((q[:, 0] * np.roll(q[:, 1], -1) - q[:, 1] * np.roll(q[:, 0], -1)).sum()) / 2
            a3 += f.area
            uvd = o.data.uv_layers["UVMap"].data
            for k, li in enumerate(lis):
                uvd[li].uv = q[k]
        info[atlas] = dict(size=size, texelsPerMeter=round(math.sqrt(a2 / max(a3, 1e-9)) * size, 1), fill=round(float(a2), 3))
        bpy.data.objects.remove(ob)
    return info


def bake_groups(spec, objs, mm):
    """Ortak govde tek basina, her formun kendi takimi ortak govdeyle birlikte AO alir."""
    forms = spec.get("forms", ["mixed"])
    base = [o for o, m in zip(objs, mm) if set(m["forms"]) >= set(forms) and m["tierMin"] == 0]
    groups, done = [(base, base)], set(base)
    for f in forms:
        extra = [o for o, m in zip(objs, mm) if f in m["forms"] and o not in done]
        if extra:
            groups.append((extra, [o for o, m in zip(objs, mm) if f in m["forms"] and m["tierMin"] == 0]))
            done |= set(extra)
    return groups


def full_stage(spec, cid, body, rig, objs, mm, res, work, out_root):
    out = os.path.join(out_root, cid)
    rig.data.pose_position = 'REST'
    info = pack(objs, spec.get("textures", {"main": 2048, "skin": 1024, "hair": 1024, "astral": 512}))
    print("atlas:", info)
    groups = bake_groups(spec, objs, mm)
    materials, finals = [], {}
    for atlas, inf in info.items():
        subset = [o for o in objs if any(slot_atlas(s) == atlas for s in o.material_slots)]
        cl.JUNK = {s.material.name for o in subset for s in o.material_slots if slot_atlas(s) != atlas}
        baked = cl.bake_set(subset, inf["size"], groups)
        filled = float((baked["color"][..., :3].max(-1) > 1e-4).mean())
        if filled < inf["fill"] * 0.6:                # siyah/bos bake basarili sayilmasin
            raise RuntimeError("%s atlasi bos gorunuyor: dolu %.3f, beklenen en az %.3f" % (atlas, filled, inf["fill"] * 0.6))
        inf["baked"] = round(filled, 3)
        files = cl.write_textures(baked, os.path.join(out, "Textures", "T_%s_%s" % (cid, atlas)))
        slot = "%s_%s" % (spec.get("matPrefix", cid), atlas.capitalize())
        finals[atlas] = cl.final_material(slot, files, rim=spec.get("previewRim", 0.55), emission=1.6 if atlas == "astral" else 0.0 if atlas == "skin" else 1.0)
        rel = {k: os.path.relpath(v, out).replace("\\", "/") for k, v in files.items()}
        params = {"baseColor": [1, 1, 1, 1], "metallic": 1.0, "smoothness": 1.0, "normalStrength": 1.0, "tiling": [1, 1],
                  "rim": spec.get("rim", 0.55), "rimColor": "#8B5CF6", "alphaCutoff": 0.0, "doubleSided": False,
                  "emissionColor": [1, 1, 1], "emissionStrength": 1.0 if "emission" in rel else 0.0}
        if atlas == "skin" and "emission" in rel:
            params["emissionStrength"] = 0.0
            params["emissionByTier"] = spec.get("eyeGlowByTier", [0.0, 0.9, 1.8, 3.2, 4.0])
        if atlas == "astral":
            params["emissionStrength"] = 3.0
        materials.append(dict(slot=slot, shader=SHADER[atlas], textures=rel, params=params,
                              texelsPerMeter=inf["texelsPerMeter"], size=inf["size"], uvFill=inf["fill"], bakedFill=inf["baked"]))
    for o in objs:                                    # look malzemeleri -> atlas malzemeleri
        me = o.data
        al = [slot_atlas(s) for s in o.material_slots]
        order = [k for k in info if k in al]
        idx = np.empty(len(me.polygons), np.int32)
        me.polygons.foreach_get("material_index", idx)
        me.materials.clear()
        for k in order:
            me.materials.append(finals[k])
        me.polygons.foreach_set("material_index", np.array([order.index(k) for k in al], np.int32)[idx])
        for nm in ("Part", "Dim", "Met"):
            me.uv_layers.remove(me.uv_layers[nm])
        if "aux" in me.attributes:
            me.attributes.remove(me.attributes["aux"])
        me.update()
    fbx = os.path.join(out, cid + ".fbx")
    export_character(fbx, rig, objs)
    rig.data.pose_position = 'POSE'
    blend = os.path.join(work, cid + ".blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=True)
    man = dict(
        schema="tb.char.manifest/1", id=cid, displayName=spec.get("displayName", cid), kind=spec["kind"],
        enemyType=spec.get("enemyType"), prefab=spec.get("prefab"), faction=spec.get("faction"),
        height=round(spec.get("meshHeight", 1.87) * spec.get("unityScale", 1.0), 3), unityScale=spec.get("unityScale", 1.0),
        fbx=cid + ".fbx", skeleton="mixamorig52", rootObject="Human.rig", forms=spec.get("forms", ["mixed"]),
        modules=mm, materials=materials, lightSignature=spec.get("lightSignature"),
        weaponObjects=spec.get("weaponObjects", []), glowObjects=spec.get("glowObjects", []),
        eyeGlowByTier=spec.get("eyeGlowByTier", [0.0, 0.9, 1.8, 3.2, 4.0]),
        clothBones=cloth_records(body),
        extraBones=[dict(name=h["name"], parent=h["parent"], **{k: v for k, v in h.items() if k not in ("name", "parent", "head", "tail")}) for h in body.helpers],
        elite=spec.get("_elite"), t4=spec.get("t4"),
        colliders=spec.get("colliders", []), shieldFrames=spec.get("shieldFrames", []),
        totals=dict(tris=res["total"], visible=res["visibleTris"], bones=res["bones"], materials=len(materials)),
        restDrift=res["restDrift"],
        source=dict(spec="Tools/AssetStudio/specs/characters/%s.json" % cid, base="ArtSource/Hero/hero_base.blend"))
    tb.save_json(os.path.join(out, cid + ".char.json"), man)
    res.update(fbx=fbx, manifest=os.path.join(out, cid + ".char.json"), blend=blend, atlases=info)
    print("TB_RESULT " + json.dumps(res))


def export_character(path, rig, objs):
    """Hero.fbx ile ayni eksen/olcek: FBX_SCALE_ALL, -Z ileri, Y yukari, yaprak kemik ve animasyon yok."""
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for o in bpy.data.objects:
        o.hide_render = False
        o.select_set(o == rig or o in objs)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', add_leaf_bones=False, bake_anim=False,
        mesh_smooth_type='OFF', use_mesh_modifiers=False, use_tspace=False, use_custom_props=False)


def main():
    a = tb.script_args()

    def get(k, d=None):
        return a[a.index(k) + 1] if k in a else d
    spec = load_spec(get("--spec"))
    cid = spec["id"]
    if get("--only"):                                 # hizli taslak: yalniz bu moduller
        spec["modules"] = [m for m in spec["modules"] if m["name"] in get("--only").split(",")]
    work = os.path.join(get("--work", WORK), cid)
    os.makedirs(work, exist_ok=True)
    body, rig, mods, objs, drift = build(spec)
    mm = manifest_modules(spec, objs)

    def visible(form, tier):
        return sum(m["tris"] for m in mm if form in m["forms"] and m["tierMin"] <= tier <= m["tierMax"])
    forms = spec.get("forms", ["mixed"])
    res = dict(ok=True, id=cid, tris={m["name"]: m["tris"] for m in mm}, total=sum(m["tris"] for m in mm),
               bones=len(rig.data.bones), clothBones=len(body.cloth), restDrift=drift,
               visibleTris={"%s_T%d" % (f, t): visible(f, t) for f in forms for t in (0, 3, 4)})
    if get("--stage", "draft") == "full":
        full_stage(spec, cid, body, rig, objs, mm, res, work, get("--out", os.path.join(REPO, "Assets/_Project/Art/Generated/Characters")))
        return
    pv.scene_setup(int(get("--samples", "32")))
    yaws = [int(x) for x in get("--views", "0,90,180").split(",") if x]
    views, sheet = {}, []
    for k, st in enumerate(get("--states", forms[0] + ":0").split(",")):
        form, tier, elite = pv.parse_state(st)
        pv.set_modules(objs, mm, form, tier, elite)
        if spec.get("previewClip") and "--sheet-pose" not in a:
            pv.clip_pose(rig, cloth_records(body), spec["previewClip"], colliders=spec.get("colliders", []))
        else:
            pv.model_pose(rig)
        full, face = pv.full_set(os.path.join(work, "taslak_%s_%s%s" % (form, tier, "_elit" if elite else "")), h=spec.get("previewHeight", 1.98),
                                 head_z=spec.get("previewHead", 1.755), yaws=yaws, face="--no-face" not in a and k == 0)
        for cam in [c for c in get("--cams", "").split(",") if c]:    # ad:yaw:z:olcek yakin cekim
            nm, y, z, sc = cam.split(":")
            full.append(pv.view("yakin_" + nm, float(y), (0, 0, float(z)), float(sc), os.path.join(work, "taslak_%s_%s%s" % (form, tier, "_elit" if elite else "")), (640, 640)))
        views[st] = full + face
        sheet += full
    res["views"] = views
    res["sheet"] = tb.contact_sheet(sheet, os.path.join(work, "taslak.png"), columns=min(6, len(sheet)))
    faces = [v for vs in views.values() for v in vs if "yuz_" in v]
    if faces:
        res["faces"] = tb.contact_sheet(faces, os.path.join(work, "taslak_yuz.png"), columns=3)
    tb.save_json(os.path.join(work, cid + "_taslak.char.json"), dict(
        id=cid, forms=forms, modules=mm, clothBones=cloth_records(body), colliders=spec.get("colliders", []), height=spec.get("meshHeight", 1.87), kind=spec["kind"]))
    pv.clear_pose(rig)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(work, cid + "_taslak.blend"), compress=True)
    print("TB_RESULT " + json.dumps(res))


if __name__ == "__main__":
    try:
        main()
    except Exception as ex:                           # Blender yakalanmamis hatada 0 ile cikar: bos gecis olmasin
        import traceback
        traceback.print_exc()
        print("TB_RESULT " + json.dumps({"ok": False, "errors": ["%s: %s" % (type(ex).__name__, ex)]}, ensure_ascii=False), flush=True)
        sys.exit(4)
