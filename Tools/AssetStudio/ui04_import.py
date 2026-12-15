#!/usr/bin/env python3
"""UI-04: Astra'nin UI04_RunArt paketini (P33-P39) denetler ve projeye alir.

Kaynak paket SALT OKUNUR (git disi). Her PNG'nin boyutu ve SHA-256'si Entegrasyon.json ile, kimlikleri oyun kataloglariyla
(BoonId, Enemy prefab adlari, Sealkeeper) eslestirilir; "reuse" listesindeki mevcut varliklarin yerinde ve degismemis oldugu
dogrulanir; sonra yeni dosyalar hedefe kopyalanir ve .meta yazilir (GUID hedef yoldan turetilir: tekrar calistirmak ayni sonucu verir).

  py -3 Tools/AssetStudio/ui04_import.py            denetle + al
  py -3 Tools/AssetStudio/ui04_import.py --check    yalniz denetle (kopya da paketle ayni mi)
"""
import hashlib, json, re, shutil, struct, sys
from collections import Counter
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import ui03e_import as base

ROOT = base.ROOT
PACK = ROOT / "Docs/UIReferences/Production/UI04_RunArt"
EXPECT = {"P33": 6, "P34": 18, "P35": 26, "P36": 1, "P37": 6, "P38": 6, "P39": 2}
# Sozlesme mip istemiyor; kucuk cizilen aileler (arma, armagan, murekkep dusman, tarz) UI-03E'deki gibi mip alir.
MIP = {"P33", "P34", "P35", "P37"}


def meta_for(x, rel):
    base.MIP = MIP
    t = base.meta_for(x, rel)
    # Sozlesme: kemer maskesi sikistirilmaz (duz alfa gecisi bloklanmasin).
    return base.sub(t, "textureCompression", 0) if "aperture" in rel else t


def main():
    check_only = "--check" in sys.argv
    pack = json.loads((PACK / "Entegrasyon.json").read_text(encoding="utf-8"))
    as_list = lambda v: list(v.values()) if isinstance(v, dict) else v
    files, reuse, errors = as_list(pack["files"]), as_list(pack["reuse"]), []
    sha = lambda p: hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else None
    count = Counter(x["family"] for x in files)
    if dict(count) != EXPECT:
        errors.append(f"aile sayilari {dict(count)}")
    for x in files:
        p = PACK / x["file"]
        if sha(p) != x["sha256"]:
            errors.append(f"SHA-256: {x['file']}")
        elif struct.unpack(">II", p.read_bytes()[16:24]) != (x["width"], x["height"]):
            errors.append(f"boyut: {x['file']}")
    for x in reuse:
        if sha(ROOT / x["target"]) != x["sha256"]:
            errors.append(f"mevcut varlik eksik ya da degismis: {x['target']}")

    src = (base.SCRIPTS / "Progression/SealBoons/SealBoonCatalog.cs").read_text(encoding="utf-8")
    boons = {b.lower() for b in re.findall(r"\w+", re.search(r"enum BoonId\s*\{(.*?)\}", src, re.S).group(1))}
    keys = {x["key"] for x in files}
    got = {k[4:] for k in keys if k.startswith("p34_")}
    if got != boons:
        errors.append(f"armagan kimlikleri: fark {sorted(got ^ boons)}")
    keepers = {k[4:] for k in keys if k.startswith("p33_")} - {"aperture", "portal"}
    if keepers != {"saat", "ors", "koro", "kuyu"}:
        errors.append(f"muhurdarlar {keepers}")
    pedia = "\n".join(f.read_text(encoding="utf-8") for f in (base.SCRIPTS / "UI/TempoPedia").glob("*.cs")).lower()
    for k in sorted(k for k in keys if k.startswith("p35_enemy_")):
        if "enemy_" + k[10:] not in pedia:
            errors.append(f"dusman kimligi defterde yok: {k}")

    print("yeni:", len(files), dict(count), "| mevcut:", len(reuse), "| armagan", len(got))
    if not errors:
        for x in files:
            dst = ROOT / x["target"]
            if check_only:
                if sha(dst) != x["sha256"]:
                    errors.append(f"hedef farkli: {x['target']}")
                continue
            dst.parent.mkdir(parents=True, exist_ok=True)
            base.folder_metas(dst.parent)
            shutil.copyfile(PACK / x["file"], dst)
            Path(str(dst) + ".meta").write_text(meta_for(x, x["target"]), encoding="utf-8", newline="\n")
    print("HATA\n  " + "\n  ".join(errors) if errors else "TAMAM: " + ("denetlendi" if check_only else "alindi"))
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
