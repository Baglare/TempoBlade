#!/usr/bin/env python3
"""TempoBlade Asset Studio - Weapon Factory V2 kosucusu (Blender DISINDA calisir; yalniz standart kutuphane).

studio.py henuz tb.weapon/2'yi ve dokulari tanimadigi icin V2 silahlari bu betikle uretilir. Asamalar:
  1) uretim    her tarif D:/TempoBladeStudio/work/weapon/stage/<id>/ altina
  2) denetim   ayni turden butun silahlar (bu kosu + daha once uretilenler) siluetle karsilastirilir
  3) tasima    denetimden gecen ve previewOnly OLMAYAN silah: FBX + dokular + manifest
               Assets/_Project/Art/Generated/WeaponsV2/<id>/ altina (V2_SOZLESMESI.md 4b: V1 klasorune yazilmaz), .blend
               work/weapons/<id>/ altina, onizleme ve denetim raporu Docs/AssetStudio/onizleme/silahlar/<id>/ altina
     previewOnly silahlar yalniz work/weapon/preview/<id>/ altina kopyalanir; Assets'e asla yazilmaz.

Hicbir dosya silinmez, .meta dosyalarina dokunulmaz (Unity GUID'leri korunur). Dosyalar atomik degistirilir.

Kullanim:
  py -3 -B weapon_run.py <id ya da tarif.json> [...] [--fast] [--no-promote] [--stage-only] [--skip-build] [--preview-only]
"""
import json
import os
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
REPO = os.path.dirname(os.path.dirname(TOOLS))
SPECS = os.path.join(TOOLS, "specs", "weapons")
STUDIO = os.environ.get("TB_STUDIO_WORK", "D:/TempoBladeStudio")
WORK = os.path.join(STUDIO, "work", "weapon")
BLENDS = os.path.join(STUDIO, "work", "weapons")
BLENDER = os.environ.get("TB_BLENDER", "D:/SteamLibrary/steamapps/common/Blender/blender.exe")
ASSET_FOLDER = "Assets/_Project/Art/Generated/WeaponsV2"      # V1 klasoru (.../Weapons) dokunulmazdir
ASSETS = os.path.join(REPO, *ASSET_FOLDER.split("/"))
V1_ASSETS = os.path.join(REPO, "Assets", "_Project", "Art", "Generated", "Weapons")
PREVIEWS = os.path.join(REPO, "Docs", "AssetStudio", "onizleme", "silahlar")


def load(path):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


def save(path, data):
    guard_v1(path)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8", newline="\n") as fh:
        json.dump(data, fh, ensure_ascii=False, indent=2)
    os.replace(tmp, path)


def guard_v1(path):
    """V1 dokunulmazligi (sozlesme 4b): V1 silah klasorune yazma girisimi hatadir."""
    full, root = os.path.normcase(os.path.abspath(path)), os.path.normcase(os.path.abspath(V1_ASSETS)) + os.sep
    if full.startswith(root):
        raise RuntimeError("V1 klasorune yazilamaz (V2_SOZLESMESI.md 4b): " + path)


def stamp(man, wid):
    """Manifestin tasidigi konumlar: Unity klasoru ve animasyonun okudugu .blend."""
    man["assetFolder"] = ASSET_FOLDER + "/" + wid
    man["blend"] = os.path.join(BLENDS, wid, wid + ".blend").replace("\\", "/")
    return man


def put(src, dst):
    guard_v1(dst)
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copyfile(src, dst + ".tmp")
    os.replace(dst + ".tmp", dst)


def blender(script, args, log):
    argv = [sys.executable, "-B", os.path.join(TOOLS, "slot.py"), "blender", "--", BLENDER, "-b", "--factory-startup",
            "--python", os.path.join(HERE, script), "--"] + [os.fspath(a) for a in args]
    os.makedirs(os.path.dirname(log), exist_ok=True)
    p = subprocess.run(argv, capture_output=True, text=True, encoding="utf-8", errors="replace", stdin=subprocess.DEVNULL)
    text = (p.stdout or "") + "\n" + (p.stderr or "")
    with open(log, "w", encoding="utf-8") as fh:
        fh.write(text)
    res = None
    for line in text.splitlines():
        if line.startswith("TB_RESULT "):
            res = json.loads(line[10:])
    if res is None:
        err = [ln for ln in text.splitlines() if "Error" in ln][-2:]
        return {"ok": False, "error": "TB_RESULT yok: " + " | ".join(err), "log": log}
    return res


def find_spec(name):
    for p in (name, os.path.join(SPECS, name + ".json"), os.path.join(SPECS, "preview", name + ".json")):
        if os.path.isfile(p):
            return os.path.abspath(p)
    raise SystemExit("tarif bulunamadi: " + name)


def ensure_silhouettes(spec):
    """Tarifin kullandigi siluet JSON'u yoksa .ref.json'dan cikarir."""
    for part in spec["parts"]:
        ref = part.get("blade", {}).get("silhouetteRef")
        if ref and not os.path.isfile(os.path.join(SPECS, "silhouettes", ref["file"] + ".json")):
            subprocess.run([sys.executable, "-B", os.path.join(HERE, "weapon_silhouette.py"),
                            os.path.join(SPECS, "silhouettes", ref["file"] + ".ref.json")], check=True)


def peers_of(wid, wtype, stages):
    """Ayni turden silahlar: once bu kosunun sahnelemesi, sonra onizleme silahlari ve Assets'tekiler."""
    found = {}
    roots = [(m, b) for oid, (m, b) in stages.items()]
    for base in (os.path.join(WORK, "preview"), ASSETS):
        if os.path.isdir(base):
            for oid in sorted(os.listdir(base)):
                roots.append((os.path.join(base, oid, oid + ".weapon.json"), None))
    for mpath, blend in roots:
        if not os.path.isfile(mpath):
            continue
        man = load(mpath)
        b = blend or man.get("blend", "")
        if man["id"] == wid or man["id"] in found or man.get("weaponType") != wtype or not os.path.isfile(b):
            continue
        found[man["id"]] = (b, mpath)
    return found


def promote(wid, stage, man):
    """FBX, doku ve manifesti Assets'e; .blend'i animasyonun okudugu yere; onizlemeyi Docs'a tasir."""
    dst = os.path.join(ASSETS, wid)
    files = [p["fbx"] for p in man["parts"]] + [man["textures"][k] for k in ("baseColor", "normal", "mra", "emission")]
    for f in files:
        put(os.path.join(stage, f), os.path.join(dst, f))
    blend = os.path.join(BLENDS, wid, wid + ".blend").replace("\\", "/")
    put(os.path.join(stage, wid + ".blend"), blend)
    save(os.path.join(dst, wid + ".weapon.json"), stamp(man, wid))
    return dst, files


def copy_previews(wid, stage, dst):
    prev = os.path.join(stage, "onizleme")
    for f in sorted(os.listdir(prev)) if os.path.isdir(prev) else []:
        put(os.path.join(prev, f), os.path.join(dst, f))
    rep = os.path.join(stage, wid + ".inspect.json")
    if os.path.isfile(rep):
        put(rep, os.path.join(dst, wid + ".inspect.json"))


def main():
    flags = {a for a in sys.argv[1:] if a.startswith("--")}
    names = [a for a in sys.argv[1:] if not a.startswith("--")]
    if not names:
        raise SystemExit(__doc__)
    if "--fast" in flags:
        flags.add("--no-promote")      # 512 px deneme ciktisi Assets'e gitmez
    stages, specs, out = {}, {}, {}
    for n in names:
        path = find_spec(n)
        spec = load(path)
        wid = spec["id"]
        ensure_silhouettes(spec)
        stage = os.path.join(WORK, "stage", wid)
        blend = os.path.join(stage, wid + ".blend")
        out[wid] = {"stage": stage}
        if "--skip-build" not in flags:
            args = ["--spec", path, "--out", stage, "--blend", blend, "--preview-dir", os.path.join(stage, "onizleme")]
            args += ["--fast"] if "--fast" in flags else []
            args += ["--preview-only"] if "--preview-only" in flags else []
            res = blender("weapon_factory.py", args, os.path.join(stage, "uretim.log"))
            out[wid].update(build=res)
            print("uretim  %-26s %s" % (wid, json.dumps(res, ensure_ascii=False)), flush=True)
            if not res.get("ok"):
                continue
        specs[wid] = spec
        stages[wid] = (os.path.join(stage, wid + ".weapon.json"), blend)
    ok = len(stages) == len(names)
    for wid, (mpath, blend) in stages.items():
        stage = os.path.dirname(mpath)
        man = load(mpath)
        args = ["--kind", "weapon", "--manifest", mpath, "--blend", blend, "--out", os.path.join(stage, wid + ".inspect.json"),
                "--mask-dir", os.path.join(stage, "maske")]
        peers = peers_of(wid, man["weaponType"], stages)
        for b, _ in peers.values():
            args += ["--compare", b]
        for _, m in peers.values():
            args += ["--compare-manifest", m]
        res = blender("inspector.py", args, os.path.join(stage, "denetim.log"))
        print("denetim %-26s %s" % (wid, json.dumps(res, ensure_ascii=False)), flush=True)
        out[wid]["inspect"] = res
        if not res.get("ok"):
            ok = False
            continue
        if "--stage-only" in flags:
            continue
        if man.get("fast"):      # --skip-build, sahnelemede kalan 512 px denemeyi tasiyamaz
            print("DURDU   %-26s sahnelemedeki surum --fast denemesi; once tam kalitede uret" % wid, flush=True)
            ok = False
            continue
        if man.get("previewOnly"):
            dst = os.path.join(WORK, "preview", wid)
            for f in [p["fbx"] for p in man["parts"]] + [man["textures"][k] for k in ("baseColor", "normal", "mra", "emission")]:
                put(os.path.join(stage, f), os.path.join(dst, f))
            put(blend, os.path.join(dst, wid + ".blend"))
            man["blend"] = os.path.join(dst, wid + ".blend").replace("\\", "/")
            save(os.path.join(dst, wid + ".weapon.json"), man)
            copy_previews(wid, stage, os.path.join(dst, "onizleme"))
            out[wid]["preview"] = dst
        elif "--no-promote" not in flags:
            dst, files = promote(wid, stage, man)
            copy_previews(wid, stage, os.path.join(PREVIEWS, wid))
            out[wid]["promoted"] = {"dir": dst, "files": files}
        print("sonuc   %-26s %s" % (wid, out[wid].get("preview") or out[wid].get("promoted") or "sahnelemede"), flush=True)
    print("TB_RESULT " + json.dumps({"ok": ok, "weapons": out}, ensure_ascii=False))
    sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
