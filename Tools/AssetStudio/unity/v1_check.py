#!/usr/bin/env python3
"""V1 dokunulmazligi denetimi (V2_SOZLESMESI.md 4b). Yalniz okur; git'te yalniz ls-tree, cat-file ve diff kullanir.

  py -3 -B Tools/AssetStudio/unity/v1_check.py [--base 1b6e93c] [--copy D:/TempoBladeStudio/unity/TempoBlade]

- V1 yollarindaki her checkpoint dosyasini worktree'de ve (varsa) izole kopyada checkpoint icerigiyle karsilastirir.
  Metin dosyasinda yalniz satir sonu farki fark sayilmaz (worktree CRLF, kopya LF olabilir).
- V1 klasorlerinde checkpoint'te olmayan dosyalari listeler.
- "hiddenByGit": skip-worktree / assume-unchanged isaretli dosyalar. `git diff` bunlarin farkini HIC gostermez. Icerik
  checkpoint'ten farkliysa burada listelenir; hata sayilmaz (kullanicinin degisiklikleri olabilir), kaynagi ayrica dogrulanmali.
- Assets altinda checkpoint'e gore degisen izlenen dosyalari siniflandirir.
Cikis: 0 temiz, 1 V1 farki ya da siniflandirilamayan degisiklik var. Ortak kod degisikliginin dilim kapili oldugunu bu
betik KANITLAMAZ; bunu kod incelemesi ve Unity regresyon kosusu gosterir.
"""
from __future__ import annotations

import argparse
import json
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[3]
V1_ROOTS = [
    "Assets/_Project/Art/Generated/Weapons/",
    "Assets/_Project/Art/Animations/Hero/",
    "Assets/_Project/Art/Models/",
    "Assets/_Project/Prefabs/",
    "Assets/_Project/Materials/",
    "Assets/_Project/Resources/",
    "Assets/_Project/ScriptableObjects/",
    "Assets/_Project/Scenes/",
    "Assets/Settings/",
    "ProjectSettings/",
    "Packages/",
]
# Kopyada bilerek yamali (isolated.py) ya da Play'in yeniden yazdigi dosyalar: yalniz kopyada bilgi olarak raporlanir.
COPY_EXPECTED = {"ProjectSettings/ProjectSettings.asset"}


def git(*args: str, data: bytes | None = None) -> bytes:
    return subprocess.run(["git", "-C", str(REPO), *args], input=data, capture_output=True, check=True).stdout


def normal(data: bytes) -> bytes:
    return data if b"\x00" in data else data.replace(b"\r\n", b"\n")


def base_files(base: str) -> dict[str, str]:
    out = {}
    for line in git("ls-tree", "-r", "-z", base).split(b"\x00"):
        if not line:
            continue
        meta, path = line.split(b"\t", 1)
        out[path.decode("utf-8")] = meta.split()[2].decode()
    return out


def blobs(ids: list[str]) -> dict[str, bytes]:
    """git cat-file --batch ile hepsini tek surecte okur."""
    raw = git("cat-file", "--batch", data=("\n".join(ids) + "\n").encode())
    result, i = {}, 0
    for sha in ids:
        end = raw.index(b"\n", i)
        size = int(raw[i:end].split()[2])
        result[sha] = raw[end + 1:end + 1 + size]
        i = end + 1 + size + 1
    return result


def classify(path: str) -> str:
    if path.startswith("Assets/_Project/Scripts/"):
        return "kod (dilim kapisi incelenmeli)"
    if any(path.startswith(r) for r in V1_ROOTS):
        return "V1 VARLIGI (hata)"
    return "DIGER (incele)"


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--base", default="1b6e93c")
    ap.add_argument("--copy", default="D:/TempoBladeStudio/unity/TempoBlade")
    a = ap.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")

    files = base_files(a.base)
    v1 = {p: s for p, s in files.items() if any(p.startswith(r) for r in V1_ROOTS)}
    content = blobs(sorted(set(v1.values())))
    report: dict = {"schema": "tb.v1-check/1", "base": a.base, "v1Files": len(v1)}

    hidden = {line[2:] for line in git("ls-files", "-v", "-z").decode("utf-8").split("\x00") if line and line[0] != "H"}
    report["hiddenByGit"] = []
    copy = Path(a.copy)
    targets = {"worktree": REPO}
    if (copy / "Assets").is_dir():
        targets["copy"] = copy
    ok = True
    for label, root in targets.items():
        changed, missing = [], []
        for path, sha in sorted(v1.items()):
            f = root / path
            if not f.is_file():
                missing.append(path)
            elif normal(f.read_bytes()) != normal(content[sha]):
                if path in hidden:
                    if label == "worktree":
                        report["hiddenByGit"].append(path)
                else:
                    changed.append(path)
        if label == "copy":
            info = [p for p in changed if p in COPY_EXPECTED]
            changed = [p for p in changed if p not in COPY_EXPECTED]
            report["copyExpected"] = info
        report[label] = {"changed": changed, "missing": missing}
        if label == "worktree" and (changed or missing):
            ok = False

    extra = []
    for root in ("Assets/_Project/Art/Generated/Weapons", "Assets/_Project/Art/Animations/Hero",
                 "Assets/_Project/Prefabs/Weapons", "Assets/_Project/Materials/Weapons",
                 "Assets/_Project/Resources/AssetStudio", "Assets/_Project/ScriptableObjects/Animations/Combat"):
        base = REPO / root
        if base.is_dir():
            extra += [p.relative_to(REPO).as_posix() for p in base.rglob("*")
                      if p.is_file() and p.relative_to(REPO).as_posix() not in files]
    report["extraInV1Folders"] = sorted(extra)

    diff = git("diff", "--name-only", "-z", a.base, "--", "Assets").decode("utf-8").split("\x00")
    groups: dict[str, list[str]] = {}
    for path in sorted(p for p in diff if p):
        groups.setdefault(classify(path), []).append(path)
    report["trackedChanges"] = groups
    if any(k != "kod (dilim kapisi incelenmeli)" for k in groups):
        ok = False
    if extra:
        ok = False
    report["ok"] = ok
    print(json.dumps(report, ensure_ascii=False, indent=1))
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
