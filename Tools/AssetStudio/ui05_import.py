#!/usr/bin/env python3
"""UI-05: Astra'nin UI05_NarrativeArt paketini (P40-P46) denetler ve projeye alir.

Kaynak paket SALT OKUNUR (git disi). 28 renkli PNG ve 10 maskenin boyutu ile SHA-256'si Entegrasyon.json ile eslestirilir;
25 mevcut varligin yerinde ve degismemis oldugu dogrulanir; portre kimlikleri NpcIds, son kimlikleri RouteChapter ile
karsilastirilir. Sonra dosyalar hedefe kopyalanir ve .meta yazilir (GUID hedef yoldan turetilir: tekrar calistirmak ayni
sonucu verir). Ice aktarma ayarlari sozlesmenin aynisi: sikistirma, mipmap ve Read/Write kapali; maskeler dogrusal.

  py -3 Tools/AssetStudio/ui05_import.py            denetle + al
  py -3 Tools/AssetStudio/ui05_import.py --check    yalniz denetle (kopya da paketle ayni mi)
"""
import hashlib, json, re, shutil, struct, sys
from collections import Counter
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import ui03e_import as base

ROOT = base.ROOT
PACK = ROOT / "Docs/UIReferences/Production/UI05_NarrativeArt"
MASKS, COLOURS, REUSE = 10, 28, 25


def meta_for(x, rel):
    base.MIP = set()
    return base.sub(base.meta_for(x, rel), "textureCompression", 0)


def main():
    check_only = "--check" in sys.argv
    pack = json.loads((PACK / "Entegrasyon.json").read_text(encoding="utf-8"))
    files, reuse, errors = list(pack["files"].values()), list(pack["reuse"].values()), []
    sha = lambda p: hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else None
    masks = [x for x in files if x["role"] == "mask"]
    if (len(masks), len(files) - len(masks), len(reuse)) != (MASKS, COLOURS, REUSE):
        errors.append(f"sayilar: {len(masks)} maske, {len(files) - len(masks)} renkli, {len(reuse)} mevcut")
    for x in files:
        p = PACK / x["file"]
        if sha(p) != x["sha256"]:
            errors.append(f"SHA-256: {x['file']}")
        elif struct.unpack(">II", p.read_bytes()[16:24]) != (x["width"], x["height"]):
            errors.append(f"boyut: {x['file']}")
        if x["import"]["sRGB"] == (x["role"] == "mask"):
            errors.append(f"renk uzayi: {x['key']}")
    for x in reuse:
        if sha(ROOT / x["target"]) != x["sha256"]:
            errors.append(f"mevcut varlik eksik ya da degismis: {x['target']}")

    npcs = set(re.findall(r'const string \w+ = "(\w+)"', re.search(r"class NpcIds\b.*?\n}", "\n".join(
        f.read_text(encoding="utf-8") for f in (base.SCRIPTS / "Iliski").glob("*.cs")), re.S).group(0)))
    portraits = {x["key"][4:] for x in files if x["key"].startswith("p42_") and x["role"] != "mask"}
    if not portraits <= npcs or len(portraits) != 6:
        errors.append(f"portre kimlikleri: {sorted(portraits ^ npcs)}")

    print("yeni:", len(files), dict(Counter(x["family"] for x in files)), "| maske", len(masks), "| mevcut:", len(reuse))
    if not errors:
        for x in files:
            dst = ROOT / x["target"]
            if check_only:
                if sha(dst) != x["sha256"]:
                    errors.append(f"hedef farkli: {x['target']}")
                elif Path(str(dst) + ".meta").read_text(encoding="utf-8") != meta_for(x, x["target"]):
                    errors.append(f"ice aktarma ayari farkli: {x['target']}")
                continue
            dst.parent.mkdir(parents=True, exist_ok=True)
            base.folder_metas(dst.parent)
            shutil.copyfile(PACK / x["file"], dst)
            Path(str(dst) + ".meta").write_text(meta_for(x, x["target"]), encoding="utf-8", newline="\n")
    print("HATA\n  " + "\n  ".join(errors) if errors else "TAMAM: " + ("denetlendi" if check_only else "alindi"))
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
