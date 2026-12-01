"""TempoBlade Asset Studio - Weapon Factory V2 (Blender icinde calisir).

Bir silah tarifini (tb.weapon/2; tb.weapon/1 de okunur) ve secilen ailenin tasarim gramerini
(specs/weapons/families/<aile>.json) birlestirip sunlari uretir:
  - Parca basina FBX (main / off) + adlandirilmis cerceveler: Grip, GripOff, BladeBase, BladeTip, EdgeRef
  - T_<id>_{BaseColor,Normal,MRA,Emission}.png (silah basina tek atlas; cift silahta iki parca ayni atlasi paylasir)
  - <id>.weapon.json manifesti ve istege bagli .blend
  - Onizleme tabakalari (weapon_preview.py)

Kose verisi sozlesmesi v1 ile aynidir (shader buna bagli):
  UV1 (Drift1) = (kenar ekseni, yuz ekseni)   UV2 (Drift2) = (boy ekseni, faz)
  Renk (Col)   = (isima maskesi, boy boyunca t, parca kimligi, 1)

Kullanim:
  blender -b --factory-startup --python weapon_factory.py -- --spec SPEC.json --out OUT_DIR
      [--blend X.blend] [--preview-dir DIR] [--no-preview] [--preview-only] [--fast]
  --preview-only  manifestte previewOnly=true yazar (weapon_run.py bunu Assets altina tasimaz)
  --fast          512 px atlas ve az ornek: yalniz hizli bicim denemesi
"""
import copy
import json
import os
import random
import sys

import bpy
import numpy as np
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tb_common as tb  # noqa: E402
import weapon_geo as g  # noqa: E402
import weapon_parts as wp  # noqa: E402
import weapon_surface as ws  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
SPEC_ROOT = os.path.abspath(os.path.join(HERE, "..", "specs", "weapons"))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
V1_GUARDS = ("none", "bar", "star", "claw", "halo")
V1_POMMELS = ("cap", "shard", "ring", "star")


# ----------------------------------------------------------------------------
# Tarif + aile
# ----------------------------------------------------------------------------
def merge(base, over):
    """Derin birlestirme: sozlukler birlesir, liste ve degerler ustteki tarafindan degistirilir."""
    if not isinstance(base, dict) or not isinstance(over, dict):
        return copy.deepcopy(over)
    out = copy.deepcopy(base)
    for k, v in over.items():
        out[k] = merge(out[k], v) if k in out else copy.deepcopy(v)
    return out


def load_family(name):
    path = os.path.join(SPEC_ROOT, "families", name + ".json")
    if not os.path.isfile(path):
        have = sorted(f[:-5] for f in os.listdir(os.path.dirname(path)) if f.endswith(".json"))
        raise RuntimeError("aile bulunamadi: %s (var olanlar: %s)" % (name, ", ".join(have)))
    fam = tb.load_json(path)
    if fam.get("extends"):
        fam = merge(load_family(fam["extends"]), {k: v for k, v in fam.items() if k != "extends"})
    return fam


def load_silhouette(name):
    path = os.path.join(SPEC_ROOT, "silhouettes", name + ".json")
    if not os.path.isfile(path):
        raise RuntimeError("siluet yok: %s; once weapon_silhouette.py %s.ref.json calistir" % (path, name))
    return tb.load_json(path)


def motif_ops(table, cfg, v1_names, kind):
    """{"motif": ad} -> aile tablosu; {"ops": [...]} -> tarifteki islemler; v1 "type" adlari aile tablosunda aranir."""
    if cfg is None:
        return []
    name = cfg.get("motif") or cfg.get("type")
    ops = []
    if name and name != "none":
        key = name if name in table else next((k for k in table if k.endswith("_" + name)), None)
        if key is None and name in v1_names and table:
            key = sorted(table)[0]      # v1 tarifi: ailenin ilk motifi
        if key is None:
            raise RuntimeError("%s motifi yok: %s (aile motifleri: %s)" % (kind, name, ", ".join(sorted(table))))
        ops = list(table[key])
    return ops + list(cfg.get("ops", []))


def rgb(c):
    return tb.PALETTE[c] if isinstance(c, str) else tuple(c)


def build_parts(spec, fam, part, pi):
    """Bir rolun butun Part'lari + olculer."""
    rarity = int(spec.get("rarity", 1))
    seed = int(spec.get("seed", 1)) * 101 + pi * 17
    bcfg = merge(fam.get("blade", {}), part["blade"])
    bcfg["features"] = list(bcfg.get("features", [])) + list(bcfg.get("featuresAdd", []))
    if "coreBlade" in part:
        bcfg["coreBlade"] = merge(bcfg.get("coreBlade", {}), part["coreBlade"])
    frac = merge(fam.get("fracture", {}), part["fracture"]) if "fracture" in part else copy.deepcopy(fam.get("fracture", {"pattern": "none"}))
    if "paths" in part.get("fracture", {}) and "cuts" not in part["fracture"]:
        frac["cuts"] = []          # catlagini kendi cizen silaha ailenin varsayilan kesikleri eklenmez
    grip = merge(fam.get("grip", {}), part.get("grip", {}))
    if "wrap" in grip and "turns" not in grip and spec.get("schema") == "tb.weapon/1":
        grip["turns"] = max(4, int(grip["wrap"]) * 2)
    defaults = fam.get("defaults", {})
    guard = part.get("guard") or defaults.get("guard") or {}
    pommel = part.get("pommel") or defaults.get("pommel") or {}

    blade = wp.Blade(bcfg, frac, seed, load_silhouette, fam.get("sections"))
    parts = blade.build()
    ctx = wp.Ctx(blade, seed + 1, rarity, guard.get("scale", 1.0), guard.get("at", (0, 0, 0)))
    parts += wp.run_ops(motif_ops(fam.get("guards", {}), guard, V1_GUARDS, "balcak"), ctx, "guard")
    glen = grip.get("length", 0.18)
    parts += wp.build_grip(grip)
    ctx = wp.Ctx(blade, seed + 2, rarity, pommel.get("scale", 1.0), (0, 0, -glen))
    parts += wp.run_ops(motif_ops(fam.get("pommels", {}), pommel, V1_POMMELS, "topuz"), ctx, "pommel")
    orn = part.get("ornaments", defaults.get("ornaments", []))
    for oi, o in enumerate(orn):
        o = {"motif": o} if isinstance(o, str) else o
        ctx = wp.Ctx(blade, seed + 30 + oi, rarity, o.get("scale", 1.0), o.get("at", (0, 0, 0)))
        parts += wp.run_ops(motif_ops(fam.get("ornaments", {}), o, (), "sus"), ctx, "orn%d" % oi)
    parts += wp.orbiters(part.get("orbiters", 0), blade, random.Random(seed + 9))
    return blade, frac, grip, [p for p in parts if p.f]


def add_frame(name, loc, parent):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = 'ARROWS'
    e.empty_display_size = 0.05
    bpy.context.scene.collection.objects.link(e)
    e.parent = parent
    e.location = loc
    return e


def frames_for(blade, grip, hands):
    anchor = grip.get("anchor", 0.07 if hands == 1 else 0.075)
    origin = Vector((0, 0, -anchor))
    tip = Vector(blade.tip_override) if blade.tip_override else Vector((blade.tip_x, 0, blade.L))
    fr = {
        "Grip": Vector((0, 0, 0)),
        "BladeBase": Vector((g.interp(blade.spine, 0.0), 0, 0.012)) - origin,
        "BladeTip": tip - origin,
        "EdgeRef": Vector((0.1, 0, 0.012)) - origin,
    }
    if hands >= 2:
        off = grip.get("offHand", min(grip.get("length", 0.3) - 0.05, anchor + 0.13))
        fr["GripOff"] = Vector((0, 0, -off)) - origin
    return origin, fr


# ----------------------------------------------------------------------------
# Uretim
# ----------------------------------------------------------------------------
def build(spec, out_dir, preview_dir=None, preview=True, blend_path=None, preview_only=False, fast=False):
    tb.reset_scene()
    fam = load_family(spec.get("family", "astral"))
    fam = merge(fam, {k: spec[k] for k in ("surfaces",) if k in spec})
    core = merge(fam.get("core", {}), spec.get("core", {}))
    core_rgb = rgb(core.get("color", "violet"))
    accent_rgb = rgb(core.get("accent", "cyan"))
    hands = int(spec.get("hands", 1))
    size = 512 if fast else int(spec.get("textureSize", 1024))

    built = []
    for pi, part in enumerate(spec["parts"]):
        blade, frac, grip, parts = build_parts(spec, fam, part, pi)
        origin, fr = frames_for(blade, grip, hands)
        built.append({"role": part.get("role", "main"), "blade": blade, "frac": frac, "grip": grip,
                      "parts": parts, "origin": origin, "frames": fr})
    groups = [b["parts"] for b in built]
    uv_of, ppm, atlas = ws.pack(groups, size)

    # --- pisirme -----------------------------------------------------------
    maps = [b["blade"].maps() for b in built]
    gap = 8
    W = sum(m["a"].shape[1] for m in maps) + gap * (len(maps) - 1)
    H = max(m["a"].shape[0] for m in maps)
    sheet = {k: np.zeros((H, W, 3), dtype=np.float32) for k in ("a", "b")}
    places, x = [], 0
    for m in maps:
        h, w = m["a"].shape[:2]
        for k in ("a", "b"):
            sheet[k][:h, x:x + w] = m[k]
        places.append((x, w, h))
        x += w + gap

    def map_uv(gi, bp):
        m, (px, pw, ph) = maps[gi], places[gi]
        u = min(1.0, max(0.0, (bp[0] - m["origin"][0]) / m["size"][0]))
        v = min(1.0, max(0.0, (bp[1] - m["origin"][1]) / m["size"][1]))
        return ((px + u * pw) / W, v * ph / H)

    surfaces = sorted({p.surf.get(mt, ws.SLOT_SURFACE[mt]) for parts in groups for p in parts for mt in set(p.fm)})
    missing = [s for s in surfaces if s not in fam["surfaces"]]
    if missing:
        raise RuntimeError("ailede tanimsiz yuzey: %s" % ", ".join(missing))
    bobjs = []
    for gi, b in enumerate(built):
        bobjs.append(ws.build_mesh("bake%d" % gi, b["parts"], gi, uv_of, b["origin"], b["blade"].L,
                                   offset=(gi * 2.0, 0, 0), bake={"surfaces": surfaces, "map": map_uv}))
    # Yuvalar birlestirmeden ONCE olusmali: malzemesiz ag birlesince butun yuz indeksleri 0'a duser.
    for s in surfaces:
        ph = bpy.data.materials.new("slot_" + s)
        for o in bobjs:
            o.data.materials.append(ph)
    if len(bobjs) > 1:      # tek ag: pisirme kenar payi obur parcanin adasina tasmasin
        bpy.ops.object.select_all(action='DESELECT')
        for o in bobjs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = bobjs[0]
        bpy.ops.object.join()
    baked = ws.bake(bobjs[0], surfaces, fam["surfaces"], core_rgb, accent_rgb, sheet, size, samples=6 if fast else 24)
    bpy.data.objects.remove(bobjs[0], do_unlink=True)
    os.makedirs(out_dir, exist_ok=True)
    tex_files, tex_stats = ws.save_textures(baked, out_dir, spec["id"])
    emission_strength = float(core.get("strength", 2.2))
    mats = ws.preview_materials(out_dir, tex_files, emission_strength)

    # --- oyun agi ------------------------------------------------------------
    manifest = {
        "schema": "tb.weapon.manifest/2",
        "id": spec["id"],
        "displayName": spec.get("displayName", spec["id"]),
        "weaponType": spec["weaponType"],
        "rarity": spec.get("rarity", 1),
        "hands": hands,
        "animationKey": spec.get("animationKey", ""),
        "family": fam["id"],
        "sealed": all(b["frac"].get("pattern", "shear") == "none" for b in built),
        "core": {"color": core.get("color", "violet"), "strength": emission_strength, "accent": core.get("accent", "cyan")},
        "coreBehavior": merge(fam.get("coreBehavior", {}), spec.get("coreBehavior", {})),
        "vfxProfile": spec.get("vfxProfile") or fam.get("vfxProfile", ""),
        "trail": merge(fam.get("trail", {}), spec.get("trail", {})),
        "craft": spec.get("craft", {}),
        "identity": spec.get("identity", {}),
        "parts": [],
        "frameConvention": "Blender: +Z bicak boyu, +X keskin kenar, +Y yuz normali; koken = ana tutus (Grip)",
        "shaderData": {"uv0": "atlas; aynali yuzler U+1 birimde (sarma modu Repeat olmali)", "uv1": "Drift1 (kenar, yuz) m",
                       "uv2": "Drift2 (boy, faz)", "color": "R isima, G boy t, B parca"},
    }
    if preview_only:
        manifest["previewOnly"] = True
    if fast:
        manifest["fast"] = True       # weapon_run.py bu ciktiyi tasimaz
    # Kopru manifest kokundeki "combat" anahtarini okur (hasCombat). Mekanik veri buradan tetiklenmesin
    # diye tarifteki blok baska adla ve yalniz olcum icin yazilir.
    cb = spec.get("combat")
    if cb:
        manifest["mechanicalReach"] = {"attackOffset": cb["attackOffset"], "range": cb["range"],
                                       "total": round(cb["attackOffset"] + cb["range"], 4), "source": cb.get("source", "")}
    objs = []
    for gi, b in enumerate(built):
        name = "%s_%s" % (spec["id"], b["role"])
        obj = ws.build_mesh(name, b["parts"], gi, uv_of, b["origin"], b["blade"].L)
        for slot in tb.ALL_SLOTS:
            obj.data.materials.append(mats[slot])
        for fname, loc in b["frames"].items():
            add_frame(fname, loc, obj)
        used = sorted({p.material_index for p in obj.data.polygons})
        info = {
            "role": b["role"], "object": name, "tris": tb.tri_count(obj), "verts": len(obj.data.vertices),
            "bladeLength": round(b["blade"].L, 4), "reach": round(b["frames"]["BladeTip"].length, 4),
            "gripLength": round(b["grip"].get("length", 0.18), 4), "gripRadius": round(b["grip"].get("radius", 0.0145), 4),
            "shardCount": sum(1 for p in b["parts"] if p.name.startswith("shard")),
            "faultLines": b["blade"].cut_ts,
            "materials": [tb.ALL_SLOTS[i] for i in used],
            "frames": {k: [round(c, 5) for c in v] for k, v in b["frames"].items()},
            "maxDrift": round(max((p.drift.length for p in b["parts"]), default=0.0), 4),
        }
        fbx = os.path.join(out_dir, name + ".fbx")
        tb.export_fbx(fbx, [obj] + list(obj.children))
        info["fbx"] = os.path.basename(fbx)
        manifest["parts"].append(info)
        objs.append(obj)
    manifest["totalTris"] = sum(p["tris"] for p in manifest["parts"])
    manifest["textures"] = dict(tex_files, size=size, texelDensityPxPerM=round(ppm, 1), **atlas, **tex_stats)
    manifest["materials"] = [{"slot": s, "shader": "weapon", "textures": dict(tex_files),
                              "params": merge({"baseColor": [1, 1, 1], "normalStrength": 1.0, "emissionColor": [1, 1, 1],
                                               "emissionStrength": emission_strength, "tiling": [1, 1]},
                                              fam.get("slotParams", {}).get(s, {}))}
                             for s in tb.ALL_SLOTS if any(s in p["materials"] for p in manifest["parts"])]
    if blend_path:
        # Animation Factory ve Inspector bu dosyadan silahi (ag + cerceveler) ekler; dokular icine paketlidir.
        os.makedirs(os.path.dirname(os.path.abspath(blend_path)), exist_ok=True)
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(blend_path), check_existing=False)
        manifest["blend"] = os.path.abspath(blend_path).replace("\\", "/")
    if preview:
        import weapon_preview as pv
        manifest["preview"] = pv.render_all(spec, manifest, objs, preview_dir or os.path.join(out_dir, "onizleme"), REPO, fast)
    tb.save_json(os.path.join(out_dir, spec["id"] + ".weapon.json"), manifest)
    print("TB_RESULT " + json.dumps({"ok": True, "id": spec["id"], "family": fam["id"], "totalTris": manifest["totalTris"],
                                     "parts": [p["role"] for p in manifest["parts"]], "texelDensity": round(ppm, 1)}))
    return manifest


def main():
    args = tb.script_args()

    def opt(flag):
        # Blender goreli render yolunu surucu kokune gore cozer; her yol mutlak olmali.
        return os.path.abspath(args[args.index(flag) + 1]) if flag in args else None

    spec = tb.load_json(opt("--spec"))
    build(spec, opt("--out"), opt("--preview-dir"), preview="--no-preview" not in args, blend_path=opt("--blend"),
          preview_only="--preview-only" in args or bool(spec.get("previewOnly")), fast="--fast" in args)


if __name__ == "__main__":
    main()
