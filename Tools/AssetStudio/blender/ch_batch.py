"""CH-01–08 | Asset Studio .blend kaynaklarından sabit inceleme durumları çıkarır.
blender -b -P ch_batch.py -- IS_ADI [kimlikler...]
"""
from pathlib import Path
import sys
import re
import traceback
import math

import bpy
import bmesh
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import ch_costume as costume
from ch_gallery import read, write, sha, ART, SOURCE, ROOT, JOB, load, save, bind_images, factory
import char_verify

KEEP = {"footman","duelist","shade","warden"}
BOSSES = {"anvil","commander","knight","keeper","demonking","heroine","echo","greatdemon","mirror_human","mirror_demon"}
FAMILIES = ("shell","claw","void")
SO = ROOT / "Assets/_Project/ScriptableObjects/Enemies"
PROJ = ROOT / "Assets/_Project"
SPECS = ROOT / "Tools/AssetStudio/specs/characters"


def states():
    for mp in sorted(ART.glob("*/*.char.json")):
        man = read(mp)
        base = man["id"]
        k = base.split("_",1)[1]
        if k=="esik":
            for f in man["forms"]:
                for t in range(5):
                    yield base,f"edge_{f}_t{t}",dict(form=f,tier=t)
            for family in FAMILIES:
                for stage in (1,2,3):
                    for secondary in ([None]+[s for s in FAMILIES if s!=family] if stage==3 else [None]):
                        yield base, "i26_" + family + str(stage) + ("_"+secondary if secondary else ""), dict(
                            form="demon",family=family,stage=stage,second=secondary)
        elif k in BOSSES:
            for phase in range(1,4 if k in ("heroine","demonking") else 3):
                yield base,f"{k}_p{phase}",dict(phase=phase)
        else:
            yield base,base,{}
            if man["kind"]=="enemy":
                yield base,"elite_"+k,dict(elite=True)
                # Dört işaretin her biri ayrı ağdır, başa bağlıdır. Türden bağımsızdır.
                seals = dict(footman="clock",warden="anvil",bell="choir",warlock="well")
                if k in seals:
                    yield base,"seal_"+seals[k],dict(elite=True,seal=seals[k])
    yield "enemy_footman","training_dummy",dict(dummy=True)


def cleanup_rig(rig, objects, man, fixed):
    def parent(b):
        while not b.name.startswith("mixamorig:"):
            b = b.parent
        return b.name
    extra = {b.name:parent(b) for b in rig.data.bones if not b.name.startswith("mixamorig:")}
    if not fixed:
        driven = {o.vertex_groups[g.group].name for o in objects for v in o.data.vertices for g in v.groups if g.weight>0}
        extra = {n:p for n,p in extra.items() if n not in driven}
    for o in objects:
        if not extra:
            break
        groups = [g for g in o.vertex_groups if g.name in extra]
        if fixed:
            for v in o.data.vertices:
                weights = {}
                for g in v.groups:
                    key = o.vertex_groups[g.group].name
                    key = extra.get(key,key)
                    weights[key] = weights.get(key,0)+g.weight
                for key,w in weights.items():
                    vg = o.vertex_groups.get(key) or o.vertex_groups.new(name=key)
                    vg.add([v.index],w,"REPLACE")
        for g in groups:
            o.vertex_groups.remove(g)
    if extra:
        bpy.context.view_layer.objects.active = rig
        bpy.ops.object.mode_set(mode="EDIT")
        bones = rig.data.edit_bones
        for key in extra:
            bones.remove(bones[key])
        bpy.ops.object.mode_set(mode="OBJECT")
    for field in ("clothBones","extraBones"):
        man[field] = [r for r in man[field] if r["name"] not in extra]
    man["colliders"] = [c for c in man["colliders"] if c["bone"] not in extra]


def reduce_elite(objs):
    # Silah, yüz ve mühür korunur. Skinning, sadeleştirme sonrası tekrar sınırlandırılır.
    tris = factory.tb.tri_count
    pool = [o for o in objs if tris(o)>1000 and "Weapon" not in o.name and o.name!="Shade_Rags"]
    total = sum(map(tris,objs))
    ratio = 1-(total-13400)/max(1,sum(map(tris,pool)))
    if ratio<1:
        for ob in pool:
            bpy.context.view_layer.objects.active = ob
            mod = ob.modifiers.new("EliteLOD","DECIMATE")
            mod.ratio = max(.22,ratio)
            bpy.ops.object.modifier_move_to_index(modifier=mod.name,index=0)
            bpy.ops.object.modifier_apply(modifier=mod.name)
            for v in ob.data.vertices:
                weights = sorted([(g.group,g.weight) for g in v.groups],key=lambda a:-a[1])
                for i,_ in weights[4:]:
                    ob.vertex_groups[i].remove([v.index])
                s = sum(w for _,w in weights[:4])
                for i,w in weights[:4]:
                    ob.vertex_groups[i].add([v.index],w/s,"REPLACE")


def audit(objects, rig):
    result = {}
    for o in objects:
        me = o.data
        bm = bmesh.new()
        bm.from_mesh(me)
        result[o.name] = dict(boundary=sum(e.is_boundary for e in bm.edges),
                              multiple=sum(len(e.link_faces)>2 for e in bm.edges),
                              winding=sum(e.is_manifold and not e.is_contiguous for e in bm.edges),
                              degenerate=sum(f.calc_area()<1e-10 for f in bm.faces),
                              zeroNormals=sum(v.normal.length<.5 for v in bm.verts),
                              uv=len(me.uv_layers))
        bm.free()
        assert all(math.isfinite(x) for v in me.vertices for x in v.co)
        assert all(math.isfinite(x) for u in me.uv_layers.active.data for x in u.uv)
    return result


def build(base,k,opt,version):
    cid = "ch_"+k
    mp = ART / base / (base+".char.json")
    m = read(mp)
    src = SOURCE / "Base" / (base+".blend")
    rig,objects = load(src)
    bind_images(base)
    rig.data.pose_position = "REST"
    who = base.split("_",1)[1]
    hero,elite,dummy = who=="esik",opt.get("elite",False),opt.get("dummy",False)
    form,tier = opt.get("form","base"),opt.get("tier",0)
    mm = {o["name"]:o for o in m["modules"]}
    for ob in objects[:]:
        mod = mm[ob.name]
        remove = hero and (form not in mod["forms"] or not mod["tierMin"]<=tier<=mod["tierMax"])
        if hero and (ob.name in ("Demon_Shards","Shards_T3") or (form=="human" and ob.name.startswith("Seams"))):
            remove = True
        if dummy and ob.name not in ("Body","Armor","Tabard","Foot_Helmet","Sleeves"):
            remove = True
        if who=="demonking" and opt.get("phase",0)>1 and ob.name=="DK_Crown":
            remove = True
        if remove:
            bpy.data.objects.remove(ob,do_unlink=True)
            objects.remove(ob)
    obs = {o.name:o for o in objects}
    p = costume.Pattern(rig,objects)
    if hero:
        costume.edge(p,obs,form,tier,opt.get("family"),opt.get("stage",0),opt.get("second"))
    elif opt.get("phase"):
        costume.boss(p,who,opt["phase"],obs)
    elif dummy:
        costume.enemy(p,"dummy",obs)
        m.update(kind="training",displayName="Talim mankeni",enemyType="Dummy",prefab="Enemy_Dummy",
                 elite=None,weaponObjects=[],glowObjects=[])
    elif m["kind"]=="npc":
        costume.town(p,who,obs)
    else:
        costume.enemy(p,who,obs)
    extra = p.finish("CH_"+who)
    if extra:
        objects.append(extra)
    if who=="elyra":
        # Sabit köşegenler, Unity ve Blender'ın çokgenleri farklı bölmesini önler.
        for o in objects:
            mesh = bmesh.new()
            mesh.from_mesh(o.data)
            bmesh.ops.triangulate(mesh,faces=list(mesh.faces))
            mesh.to_mesh(o.data)
            mesh.free()
    if elite:
        p.mantle(-1 if m["faction"]=="human" else 1,2,.153,"steel","light",.059)
        if who=="warlock":
            p.arc((0,.102,1.804),.244,44,141,.014,"light","Head")
        if sum(map(factory.tb.tri_count,objects))<9700:
            p.mantle(1,2,.153,"steel","light",.062)
            p.seal((0,-.201,1.438),.086,"light",split=True)
        objects.append(p.finish("CH_Elite"))
        if opt.get("seal"):
            costume.insignia(p,opt["seal"])
            objects.append(p.finish("Seal_"+opt["seal"]))
        m["unityScale"] = round(m["unityScale"] * m["elite"]["scaleMultiplier"],4)
        m["height"] = round(m["height"] * m["elite"]["scaleMultiplier"],4)
        m["elite"]["spinBone"] = "mixamorig:Head"
        m["elite"]["fixedReview"] = True
        m["elite"]["degPerSec"] = 0
        reduce_elite(objects)
    cleanup_rig(rig,objects,m,elite)
    # Ortak kemik veya el konumu değişmez. Çekim örneğinin tüm aktif parçaları tek durumda saklanır.
    tags = lambda name:mm.get(name,{}).get("tags",["costume"])
    modules = []
    for o in objects:
        flag = o.name=="Elite_Halo"
        md = dict(name=o.name,forms=[form],tags=tags(o.name),tierMin=99 if flag else 0,
                  tierMax=99 if flag else 4,tris=factory.tb.tri_count(o))
        if flag:
            md.update(elite=True,defaultVisible=False)
        modules.append(md)
    m["forms"] = [form]
    m["modules"] = modules
    m["id"], m["fbx"] = cid,cid+".fbx"
    m["source"] = dict(base=base,recipe="Tools/AssetStudio/blender/ch_batch.py",state=opt)
    if not hero or tier!=4:
        m["t4"] = None
    slots = {mat.name for o in objects for mat in o.data.materials}
    m["materials"] = [r for r in m["materials"] if r["slot"] in slots]

    count = sum(o["tris"] for o in modules)
    m["totals"] = dict(tris=count,materials=len(slots),bones=len(rig.data.bones),
                       visible={form+"_T"+str(tier):sum(r["tris"] for r in modules if elite or not r.get("elite"))})
    budget = 14000 if elite else 45000 if hero or m["kind"]=="npc" else 40000 if who in BOSSES else 25000
    folder = JOB / "export" / cid
    folder.mkdir(parents=True,exist_ok=True)
    template = ART/base/(base+".fbx")
    recipe = SOURCE/"Recipes"/(cid+".json")
    blend = SOURCE/"Review"/(cid+".blend")
    rig.data.pose_position = "POSE"
    for o in objects:
        o.hide_render = o.name=="Elite_Halo" and not elite
        o.hide_set(o.hide_render)
    save(blend)
    rig,objs = load(blend)
    for o in objs:
        o.hide_set(False)
    native = audit(objs,rig)
    rig.data.pose_position = "REST"
    factory.export_character(str(folder/m["fbx"]),rig,objs)
    manifest = folder/(cid+".char.json")
    report = folder/"check.json"
    import shutil
    for mat in m["materials"]:
        for f in mat["textures"].values():
            (folder/f).parent.mkdir(parents=True,exist_ok=True)
            if not (folder/f).exists():
                shutil.copyfile(ART/base/f,folder/f)
    write(manifest,m)
    argv = sys.argv
    try:
        sys.argv = ["blender","--","--manifest",str(manifest),"--report",str(report)]
        char_verify.main()
    except SystemExit:
        if not report.exists():
            raise
    finally:
        sys.argv = argv
    check = read(report)
    reimported = next(o for o in bpy.data.objects if o.type=="ARMATURE")
    endpoints = {n:tuple(round(x,5) for x in reimported.matrix_world @ reimported.data.bones["mixamorig:"+n].head_local)
                 for n in ("Head","Spine2","LeftHand","RightHand","Hips","RightFoot","LeftFoot")}
    rel = lambda path:path.relative_to(ROOT).as_posix()
    deps = [src,blend,mp,SPECS/(base+".json"),ROOT/"ArtSource/Hero/hero_base.blend",
            PROJ/"Art/Models/Hero/Hero.fbx"]
    deps += [Path(__file__).with_name(f+".py") for f in ("ch_batch","ch_costume","char_factory","char_verify","ch_gallery","tb_common")]
    deps += [ART/base/f for mat in m["materials"] for f in mat["textures"].values()]
    if m["enemyType"]:
        so = next(SO.glob("*/Enemy_"+m["enemyType"]+".asset"))
        prefab = PROJ / "Prefabs/Enemies" / (m["prefab"]+".prefab")
        guid = re.search(r"^guid: (\w+)",Path(str(prefab)+".meta").read_text(),re.M)[1]
        assert re.search(r"^  prefab: .*"+guid,so.read_text(encoding="utf-8"),re.M),so
        deps += [so,Path(str(prefab)+".meta")]
    else:
        prefab = PROJ / ("Prefabs/Player.prefab" if hero else "AstralSlice/Resources/Iliski/Npc/"+who+".prefab")
        deps.append(Path(str(prefab)+".meta"))
    # Kamera ve kostüm, hareket sözleşmesinden bağımsız kalır.
    tech = dict(base=base,prefab=rel(prefab),enemyType=m["enemyType"],pivot="feet",maxTris=budget,
                maxMaterials=3 if elite else 4,elite=elite,variant=opt)
    if who in BOSSES:
        tech["textureLimit"] = 1024
        deps.append(ROOT/"Tools/AssetStudio/ch_maps.py")
    write(recipe,dict(schema="tb.ch/1",id=cid,version=version,technical=tech,sockets=endpoints,
                      rig="mixamorig52",source=rel(blend),sourceSHA256=sha(blend),native=native))
    root = "export/"+cid+"/"
    row = dict(id=cid,kind="character",version=version,source=rel(recipe),technical=tech,
               references=["Docs/ArtBible/AstralFracture/ART_BIBLE.md"],dependencies=[rel(d) for d in deps],
               template=rel(template),model=root+m["fbx"],manifest=root+manifest.name,inspection=root+report.name,
               license="TempoBlade iç incelemesi. Ana gövde, atlas, konsept ve dağıtım hakları onay bekliyor.",licenseStatus="pending")
    write(folder/"row.json",row)
    print("DONE",k,count,check["errors"],check["warnings"],flush=True)


if __name__=="__main__":
    names = sys.argv[sys.argv.index("--")+2:]
    failure = []
    allrows = list(states())
    for base,k,opt in allrows:
        if names and k not in names:
            continue
        try:
            build(base,k,opt,2)
        except Exception:
            traceback.print_exc()
            failure.append(k)
    files = [JOB/"export"/("ch_"+k)/"row.json" for _,k,_ in allrows]
    write(JOB/"plan.json",[read(f) for f in files if f.exists()])
    if failure:
        raise RuntimeError(failure)
