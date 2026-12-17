"""TempoBlade Character Factory - FBX dogrulama.

Uretilen FBX'i ve Hero.fbx'i AYNI ice aktarma ayarlariyla acar; 52 kemigin ad, ebeveyn, bas, kuyruk
ve dinlenme matrisi farkini olcer. Ag denetimi: ucgen, malzeme, agirlik (en cok 4, toplam 1), bos
agirlik, UV, dejenere yuz, manifest eslesmesi, doku dosyalari.

  blender -b --factory-startup --python char_verify.py -- --manifest <id.char.json> [--report <json>]
"""
import json
import os
import sys

import bpy
import numpy as np

sys.dont_write_bytecode = True
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import tb_common as tb

REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
REF = os.path.join(REPO, "Assets/_Project/Art/Models/Hero/Hero.fbx")


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    mw = rig.matrix_world
    bones = {b.name: dict(parent=b.parent.name if b.parent else None, head=np.array(mw @ b.head_local), tail=np.array(mw @ b.tail_local),
                          rest=np.array(mw @ b.matrix_local)) for b in rig.data.bones}
    return rig, bones


def main():
    a = tb.script_args()
    mp = a[a.index("--manifest") + 1]
    man = tb.load_json(mp)
    root = os.path.dirname(mp)
    errors, warns = [], []
    _, ref = load(REF)
    rig, cur = load(os.path.join(root, man["fbx"]))
    missing = [n for n in ref if n not in cur]
    extra = [n for n in cur if n not in ref]
    cloth = {c["name"] for c in man["clothBones"]}
    helper = {h["name"] for h in man.get("extraBones", [])}
    if len(ref) != 52:
        errors.append("referans iskelet 52 kemik degil: %d" % len(ref))
    if not man["modules"] or not man["materials"]:
        errors.append("manifestte modul ya da malzeme yok")
    if missing:
        errors.append("eksik kemik: %s" % missing)
    if set(extra) != cloth | helper:
        errors.append("ek kemikler manifestle eslesmiyor: %s" % sorted(set(extra) ^ (cloth | helper)))
    if cloth and not man.get("colliders"):
        errors.append("kumas var, collider yok")
    for c in man.get("colliders", []):
        if c["bone"] not in cur:
            errors.append("collider kemigi yok: " + c["bone"])
    common = [n for n in ref if n in cur]
    parents = [n for n in common if ref[n]["parent"] != cur[n]["parent"]]
    if parents:
        errors.append("ebeveyn farki: %s" % parents)

    def mx(k):
        return max((float(np.abs(ref[n][k] - cur[n][k]).max()), n) for n in common)
    skel = dict(bones=len(common), extra=len(extra), maxHeadMm=round(mx("head")[0] * 1000, 5), maxTailMm=round(mx("tail")[0] * 1000, 5),
                maxRestMatrix=round(mx("rest")[0], 7), worst=mx("rest")[1], rootName=rig.name, scale=[round(s, 6) for s in rig.scale])
    # NaN hicbir esigin altinda sayilmasin diye kosul ters yazilir
    if not (skel["maxHeadMm"] <= 0.1 and skel["maxRestMatrix"] <= 1e-3):
        errors.append("dinlenme pozu farki buyuk ya da olculemedi")
    moved = {n: dict(v) for n, v in cur.items()}      # negatif kontrol: 2 mm kayan kemik yakalanmali
    moved[common[-1]]["head"] = moved[common[-1]]["head"] + np.array([0.002, 0, 0])
    if not max(float(np.abs(ref[n]["head"] - moved[n]["head"]).max()) for n in common) > 0.0001:
        errors.append("iskelet denetimi negatif kontrolu yakalamadi")
    meta = {m["name"]: m for m in man["modules"]}
    meshes = {}
    mats = set()
    driven = set()
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        me = o.data
        n = len(me.vertices)
        cnt = np.zeros(n, int)
        tot = np.zeros(n)
        if not n or not len(me.polygons):
            errors.append("bos ag: " + o.name)
            continue
        if not any(md.type == 'ARMATURE' for md in o.modifiers):
            errors.append("skinned degil: " + o.name)
        gname = {g.index: g.name for g in o.vertex_groups}
        for v in me.vertices:
            for g in v.groups:
                if g.weight > 0:
                    driven.add(gname.get(g.group))
                    cnt[v.index] += 1
                    tot[v.index] += g.weight
        deg = sum(1 for p in me.polygons if p.area < 1e-10)
        co = np.array([(o.matrix_world @ v.co)[:] for v in me.vertices])
        uv = np.empty(len(me.loops) * 2, np.float32)
        me.uv_layers[0].data.foreach_get("uv", uv)
        mats |= {m.name.split(".")[0] for m in me.materials}
        meshes[o.name] = dict(tris=tb.tri_count(o), maxInfluence=int(cnt.max()), unweighted=int((cnt == 0).sum()),
                              weightSumError=round(float(np.abs(tot - 1).max()), 4), degenerate=deg, uvLayers=len(me.uv_layers),
                              uvOut=int(((uv < -1e-3) | (uv > 1.001)).sum()), min=[round(x, 3) for x in co.min(0)], max=[round(x, 3) for x in co.max(0)])
        r = meshes[o.name]
        if o.name not in meta:
            errors.append("manifestte olmayan ag: " + o.name)
        elif meta[o.name]["tris"] != r["tris"]:
            warns.append("%s ucgen farki %d/%d" % (o.name, meta[o.name]["tris"], r["tris"]))
        if r["maxInfluence"] > 4 or r["unweighted"] or r["weightSumError"] > 0.01:
            errors.append("%s agirlik sorunu" % o.name)
        if deg:
            warns.append("%s: %d dejenere yuz" % (o.name, deg))
        if r["uvOut"]:
            errors.append("%s UV 0-1 disinda" % o.name)
    dead = sorted((cloth | helper) - driven)
    if dead:
        errors.append("hicbir koseyi surmeyen ek kemik: %s" % dead)
    for f in man["forms"]:
        if not any(f in m["forms"] and m["tierMin"] <= 0 <= m["tierMax"] for m in man["modules"]):
            errors.append("T0'da gorunen modulu olmayan form: " + f)
    if cloth and not any("skirt" in m["tags"] for m in man["modules"]):
        errors.append("kumas var ama 'skirt' etiketli modul yok (bacak denetimi olculemez)")
    if man["kind"] == "enemy":
        if not man["weaponObjects"] or not man["glowObjects"]:
            errors.append("dusman manifestinde silah ya da isik imzasi nesnesi yok")
        e = man.get("elite")
        em = [m for m in man["modules"] if m.get("elite")]
        # Tek durumlu elit LOD'unda dönen yardımcı yerine hale doğrudan başa bağlanır.
        fixed = bool(e and e.get("fixedReview"))
        if fixed and (len(cur) != 52 or e["spinBone"] != "mixamorig:Head" or e["degPerSec"] != 0 or
                      not man["source"]["state"].get("elite") or not man["id"].startswith(("ch_elite_", "ch_seal_"))):
            errors.append("sabit elit inceleme iskeleti gecersiz")
        if not e or not em or {m["name"] for m in em} != set(e["modules"]) or (not fixed and e["spinBone"] not in helper):
            errors.append("elit modulu/blogu eksik ya da tutarsiz")
        elif e["defaultOn"] or any(m.get("defaultVisible", True) or m["tierMin"] <= 4 for m in em):
            errors.append("elit modulu varsayilan kapali degil")
    for m in meta:
        if m not in meshes:
            errors.append("FBX'te eksik modul: " + m)
    for w in man["weaponObjects"] + man["glowObjects"]:
        if w not in meshes:
            errors.append("eksik rol nesnesi: " + w)
    if mats != {m["slot"] for m in man["materials"]}:
        errors.append("malzeme adlari farkli: %s" % sorted(mats))
    for m in man["materials"]:
        if not {"baseColor", "normal", "mra"} <= set(m["textures"]):
            errors.append("eksik doku anahtari: " + m["slot"])
        if not m.get("bakedFill", 0) >= m["uvFill"] * 0.6:
            errors.append("atlas bake'i bos gorunuyor: " + m["slot"])
        for f in m["textures"].values():
            if not os.path.exists(os.path.join(root, f)):
                errors.append("eksik doku: " + f)
    out = dict(ok=not errors, id=man["id"], skeleton=skel, meshes=meshes, totalTris=sum(m["tris"] for m in meshes.values()),
               materials=sorted(mats), errors=errors, warnings=warns)
    if "--report" in a:
        tb.save_json(a[a.index("--report") + 1], out)
    out["meshes"] = len(meshes)
    print("TB_RESULT " + json.dumps(out, ensure_ascii=False))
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
