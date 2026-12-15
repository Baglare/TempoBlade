#!/usr/bin/env python3
"""UI-03E: Astra'nin UI03D_FinalArt paketini (P26-P32) denetler ve projeye alir.

Kaynak paket SALT OKUNUR (git disi). Her PNG'nin boyutu ve SHA-256'si Entegrasyon.json ile, kimlikleri oyun kataloglariyla
(WeaponSO varliklari + WeaponIds, PerkCatalog, SkillTreeIds, WeaponKitCatalog) eslestirilir; sonra hedefe kopyalanir ve
sozlesmedeki ice aktarma ayarlariyla .meta yazilir (GUID hedef yoldan turetilir: tekrar calistirmak ayni sonucu verir).
Silah ikonlari WeaponSO.icon / iconEmission alanlarina baglanir.

  py -3 Tools/AssetStudio/ui03e_import.py            denetle + al
  py -3 Tools/AssetStudio/ui03e_import.py --check    yalniz denetle (kopya da paketle ayni mi)
"""
import hashlib, json, re, shutil, struct, sys, uuid
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PACK = ROOT / "Docs/UIReferences/Production/UI03D_FinalArt"
SCRIPTS = ROOT / "Assets/_Project/Scripts"
TEMPLATE = ROOT / "Assets/_Project/Resources/UI/ScreenArt/P25/p25_ruin.png.meta"
EXPECT = {"P26": 32, "P27": 48, "P28": 12, "P29": 36, "P30": 7, "P31": 2, "P32": 14}
# Sozlesme mip istemiyor; ama bu aileler ekranda kaynaginin 4-12 kati kucuk ciziliyor ve mip'siz kirpisiyor.
MIP = {"P26", "P27", "P30", "P32"}


def guid(rel):
    return uuid.uuid5(uuid.NAMESPACE_URL, "tempoblade/" + rel).hex


def sub(text, key, value, count=0):
    out, n = re.subn(rf"^(\s*){key}: .*$", rf"\g<1>{key}: {value}", text, count=count, flags=re.M)
    assert n, key
    return out


def meta_for(x, rel):
    imp, t = x["import"], TEMPLATE.read_text(encoding="utf-8")
    sprite = imp["textureType"].startswith("Sprite")
    mip = x["family"] in MIP
    for k, v in (("guid", guid(rel)), ("textureType", 8 if sprite else 0), ("spriteMode", 1 if sprite else 0),
                 ("alignment", 0), ("sRGBTexture", int(imp["sRGB"])), ("alphaIsTransparency", int(imp["alphaIsTransparency"])),
                 ("alphaUsage", 0 if imp["alpha"] == "None" else 1), ("maxTextureSize", imp["maxSize"]),
                 ("enableMipMap", int(mip)), ("filterMode", 2 if mip else 1), ("isReadable", 0), ("nPOTScale", 0),
                 ("spriteID", uuid.uuid5(uuid.NAMESPACE_URL, "sprite/" + rel).hex if sprite else "")):
        t = sub(t, k, v)
    return t


def folder_metas(path):
    """Yeni klasorlere kalici .meta (Unity her makinede baska GUID uretmesin)."""
    while path != ROOT / "Assets/_Project" and not Path(str(path) + ".meta").exists():
        rel = path.relative_to(ROOT).as_posix()
        Path(str(path) + ".meta").write_text(
            f"fileFormatVersion: 2\nguid: {guid(rel)}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n"
            "  userData: \n  assetBundleName: \n  assetBundleVariant: \n", encoding="utf-8", newline="\n")
        path = path.parent


def main():
    check_only = "--check" in sys.argv
    files = list(json.loads((PACK / "Entegrasyon.json").read_text(encoding="utf-8"))["files"].values())
    errors = []
    count = Counter(x["family"] for x in files)
    if dict(count) != EXPECT:
        errors.append(f"aile sayilari {dict(count)}")

    for x in files:
        p = PACK / x["file"]
        data = p.read_bytes() if p.exists() else b""
        if hashlib.sha256(data).hexdigest() != x["sha256"]:
            errors.append(f"SHA-256: {x['file']}")
        elif struct.unpack(">II", data[16:24]) != (x["width"], x["height"]):
            errors.append(f"boyut: {x['file']}")

    # --- oyun kataloglari
    cs = lambda rel: (SCRIPTS / rel).read_text(encoding="utf-8")
    weapon_ids = set(re.findall(r'const string \w+ = "(w_\w+)"', cs("ScriptableObjects_Data/WeaponIds.cs")))
    specs = set(re.findall(r'const string \w+ = "((?:dash|parry|cadence|overdrive|human|demon)_\w+)"', cs("Progression/SkillTree/SkillTreeIds.cs")))
    kit_cs = cs("Player/Kits/WeaponKitCatalog.cs")
    names = dict(re.findall(r'const string (\w+) = "([a-z_]+)"', kit_cs))
    kits = {names[n] for n in re.search(r"AllKitIds =\s*\{(.*?)\}", kit_cs, re.S).group(1).replace(",", " ").split()}
    perk_src = "\n".join(f.read_text(encoding="utf-8") for f in (SCRIPTS / "Progression/SkillTree").glob("PerkCatalog*.cs"))
    by_role = lambda fam, role: {x["id"]: x for x in files if x["family"] == fam and x["role"] == role}

    icons, emis = by_role("P26", "icon"), by_role("P26", "emission")
    for got, want, what in ((set(icons), weapon_ids, "silah"), (set(emis), weapon_ids, "silah emisyon"),
                            (set(by_role("P29", "art")), specs, "uzmanlasma"), (set(by_role("P29", "edge")), specs, "uzmanlasma maske"),
                            (set(by_role("P32", "glyph")), kits, "kit")):
        if got != want:
            errors.append(f"{what} kimlikleri: fark {sorted(got ^ want)}")
    for pid, x in by_role("P27", "icon").items():
        if f'"{pid}|{x["name"]}|' not in perk_src:
            errors.append(f"perk kimligi ya da adi katalogda yok: {pid} {x['name']}")
    for wid, x in icons.items():
        asset = ROOT / x["detail"]["p"]
        body = asset.read_text(encoding="utf-8")
        if f"weaponId: {wid}\n" not in body:
            errors.append(f"{wid}: varlik kimligi farkli ({asset.name})")
        if f"guid: {x['detail']['guid']}" not in Path(str(asset) + ".meta").read_text(encoding="utf-8"):
            errors.append(f"{wid}: GUID farkli")

    print("kaynak:", len(files), dict(count), "| silah", len(icons), "perk", count["P27"], "dal", len(specs), "kit", len(kits))
    if errors:
        print("HATA\n  " + "\n  ".join(errors))
        return 1

    for x in files:
        dst = ROOT / x["target"]
        if check_only:
            if not dst.exists() or hashlib.sha256(dst.read_bytes()).hexdigest() != x["sha256"]:
                errors.append(f"hedef farkli: {x['target']}")
            continue
        dst.parent.mkdir(parents=True, exist_ok=True)
        folder_metas(dst.parent)
        shutil.copyfile(PACK / x["file"], dst)
        Path(str(dst) + ".meta").write_text(meta_for(x, x["target"]), encoding="utf-8", newline="\n")

    for wid, x in icons.items():
        asset = ROOT / x["detail"]["p"]
        body = asset.read_text(encoding="utf-8")
        lines = (f"  icon: {{fileID: 21300000, guid: {guid(x['target'])}, type: 3}}\n"
                 f"  iconEmission: {{fileID: 2800000, guid: {guid(emis[wid]['target'])}, type: 3}}\n")
        if check_only:
            if lines not in body:
                errors.append(f"ikon bagli degil: {wid}")
            continue
        body, n = re.subn(r"^  icon: .*\n(?:  iconEmission: .*\n)?", lambda m: lines, body, count=1, flags=re.M)
        assert n == 1, wid
        asset.write_text(body, encoding="utf-8", newline="\n")
    print("HATA\n  " + "\n  ".join(errors) if errors else "TAMAM: " + ("denetlendi" if check_only else "alindi ve baglandi"))
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
