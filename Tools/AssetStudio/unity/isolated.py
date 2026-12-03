#!/usr/bin/env python3
"""TempoBlade Asset Studio: izole Unity kopyasi kosucusu.

Gercek proje kullanicinin editorunde acik ve kilitli oldugu icin Asset Studio'nun Unity adimlari
ayri bir proje kopyasinda (varsayilan D:/TempoBladeStudio/unity/TempoBlade) calisir.

Komutlar:
  prepare   kopyayi kurar (robocopy), yalitim yamalarini uygular, taban anlik goruntusu yazar
  sync      gercek projedeki degisiklikleri kopyaya tasir (yalniz degisenler)
  run       Unity'yi kopyada batchmode'da calistirir, gunlugu ozetler (JSON)
  pull      kopyada olusan/degisen, izin listesindeki dosyalari gercek projeye geri tasir
  status    kopya, taban ve son kosu durumu

Yalniz standart kutuphane, Python 3.10+. Ayrinti: Docs/AssetStudio/IZOLE_UNITY.md
"""
from __future__ import annotations

import argparse
import datetime as _dt
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import time
from pathlib import Path

# ---------------------------------------------------------------------------
# Varsayilanlar
# ---------------------------------------------------------------------------

SCRIPT_DIR = Path(__file__).resolve().parent
DEFAULT_REAL = SCRIPT_DIR.parents[2]  # Tools/AssetStudio/unity -> proje koku
DEFAULT_WORK = Path(os.environ.get("TB_STUDIO_WORK", "D:/TempoBladeStudio"))
DEFAULT_UNITY = os.environ.get(
    "TB_UNITY", "C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Unity.exe")

DEFAULT_CONFIG: dict = {
    # Anlik goruntu ve sync kapsamindaki koklar (proje kokune gore).
    "roots": ["Assets", "Packages", "ProjectSettings", "Docs/AssetStudio"],
    # Kopyalanmayan klasorler (proje kokunde).
    "skip_top_dirs": ["Temp", "Logs", "Builds", "obj", ".git", "UserSettings"],
    # Library kopyasinin ust siniri (GB); asilirsa Library kopyalanmaz.
    "library_max_gb": 25,
    # pull izin listesi. mode: any | new_meta_with_move | new_meta_for_new_file
    "pull_allow": [
        {"pattern": "Assets/_Project/Prefabs/Weapons/Generated/**", "mode": "any"},
        {"pattern": "Assets/_Project/Prefabs/Weapons/Generated.meta", "mode": "new_meta_for_new_file"},
        {"pattern": "Assets/_Project/Materials/Weapons/Generated/**", "mode": "any"},
        {"pattern": "Assets/_Project/Materials/Weapons/Generated.meta", "mode": "new_meta_for_new_file"},
        {"pattern": "Assets/_Project/Resources/AssetStudio/**", "mode": "any"},
        {"pattern": "Assets/_Project/Resources/AssetStudio.meta", "mode": "new_meta_for_new_file"},
        {"pattern": "Assets/_Project/ScriptableObjects/Weapons/Generated/**", "mode": "any"},
        {"pattern": "Assets/_Project/ScriptableObjects/Weapons/Generated.meta", "mode": "new_meta_for_new_file"},
        # V2 silah verileri (V1 Generated klasoru dondurulmus; V2 yalniz bu klasore yazar).
        {"pattern": "Assets/_Project/ScriptableObjects/Weapons/GeneratedV2/**", "mode": "any"},
        {"pattern": "Assets/_Project/ScriptableObjects/Weapons/GeneratedV2.meta", "mode": "new_meta_for_new_file"},
        {"pattern": "Assets/_Project/ScriptableObjects/Animations/Combat/**", "mode": "any"},
        {"pattern": "Assets/_Project/Resources/CombatAnimationLibrary.asset", "mode": "any"},
        {"pattern": "Assets/_Project/Resources/CombatAnimationLibrary.asset.meta", "mode": "any"},
        {"pattern": "Assets/_Project/Art/Generated/**/*.meta", "mode": "any"},
        {"pattern": "Assets/_Project/Art/Generated.meta", "mode": "new_meta_for_new_file"},
        {"pattern": "Assets/_Project/Art/Animations/Hero/*.meta", "mode": "new_meta_with_move"},
        # V2 klipleri: yalniz agacta asil dosyasi olan ve agacta hic .meta'si olmayanlar (ustune yazma yok).
        {"pattern": "Assets/_Project/Art/Animations/AstralV2/**/*.meta", "mode": "new_meta_for_new_file"},
        {"pattern": "Assets/_Project/Scripts/**/*.meta", "mode": "new_meta_for_new_file"},
        {"pattern": "Assets/_Project/Resources/Shaders/*.meta", "mode": "new_meta_for_new_file"},
        # Astral Fracture dilimi (Settings ve Textures klasorlerini render-vfx uretir; .meta'lari da gelir).
        {"pattern": "Assets/_Project/AstralSlice/**", "mode": "any"},
        {"pattern": "Assets/_Project/AstralSlice.meta", "mode": "new_meta_for_new_file"},
        {"pattern": "Docs/AssetStudio/**", "mode": "any"},
    ],
    # Asla geri yazilmayan dosyalar (izin listesinden once uygulanir).
    "protected": [
        "Assets/_Project/Prefabs/Player.prefab",
        "Assets/_Project/Prefabs/Player.prefab.meta",
        "Assets/_Project/Scenes/**",
        "Assets/TextMesh Pro/**",
        "ProjectSettings/**",
        "Packages/**",
        "**/Enemy_Berserker*",
        "**/Enemy_Colossus*",
        "ArtSource/**",
    ],
    # V1 dokunulmazligi (V2_SOZLESMESI.md 4b): pull bu yollara yalniz --allow-v1 ile yazar.
    "v1_frozen": [
        "Assets/_Project/Art/Generated/Weapons/**",
        "Assets/_Project/Art/Animations/Hero/**",
        "Assets/_Project/Prefabs/Weapons/**",
        "Assets/_Project/Materials/Weapons/**",
        "Assets/_Project/Resources/AssetStudio/**",
        "Assets/_Project/Resources/CombatAnimationLibrary.asset",
        "Assets/_Project/Resources/CombatAnimationLibrary.asset.meta",
        "Assets/_Project/ScriptableObjects/Weapons/Generated/**",
        "Assets/_Project/ScriptableObjects/Animations/Combat/**",
    ],
    # Kopyada uygulanan yalitim yamalari: kayit klasoru ve urun adi (PlayerPrefs, persistentDataPath).
    # Play Mode kosulari kullanicinin Documents/TempoBlade kayitlarina dokunmasin diye.
    "isolate": True,
    "patches": [
        {"path": "Assets/_Project/Scripts/Managers/SaveManager.cs",
         "find": 'FOLDER_NAME = "TempoBlade"', "replace": 'FOLDER_NAME = "TempoBlade_Izole"'},
        {"path": "ProjectSettings/ProjectSettings.asset",
         "find": "productName: TempoBlade\n", "replace": "productName: TempoBlade_Izole\n"},
    ],
}


# Library'den kopyalanmayan, kopyada da kosu oncesi temizlenen dosyalar (surece/ornege ozgu).
LIBRARY_VOLATILE = ["*-lock", "EditorInstance.json", "ilpp.pid", "burst.pid", "uds.lock"]
# Icerigi baska bir surecin PID'i olan dosyalar: kopyada gercek projeninkiyle ayniysa silinir.
LIBRARY_PID_FILES = ["ilpp.pid", "burst.pid"]


def scrub_inherited_pids(ctx: "Ctx") -> list[str]:
    """Kopyanin Library'sindeki PID dosyalari gercek projeden miras kaldiysa siler.

    Unity acilista Library/ilpp.pid'deki sureci 'artakalan' sayip oldurur; miras PID kullanicinin
    acik editorune ait IL Post Processing surecidir. Kopyanin kendi onceki kosusundan kalan PID
    (gercekten farkli) dokunulmadan birakilir.
    """
    removed = []
    for name in LIBRARY_PID_FILES:
        c = ctx.copy / "Library" / name
        if not c.is_file():
            continue
        r = ctx.real / "Library" / name
        try:
            cval = c.read_text(encoding="utf-8", errors="replace").strip()
            rval = r.read_text(encoding="utf-8", errors="replace").strip() if r.is_file() else None
        except OSError:
            continue
        if rval is not None and cval == rval:
            try:
                c.unlink()
                removed.append(name)
            except OSError as e:
                note(f"silinemedi Library/{name}: {e}")
    return removed


class Ctx:
    """Komutlarin paylastigi yollar ve yapilandirma."""

    def __init__(self, args: argparse.Namespace):
        self.real = Path(args.real or os.environ.get("TB_REAL_PROJECT", DEFAULT_REAL)).resolve()
        self.state_dir = Path(args.state_dir or (DEFAULT_WORK / "unity")).resolve()
        self.copy = Path(args.copy or (self.state_dir / "TempoBlade")).resolve()
        self.unity = args.unity or DEFAULT_UNITY
        self.config = dict(DEFAULT_CONFIG)
        cfg_path = Path(args.config) if args.config else self.state_dir / "isolated.json"
        if cfg_path.is_file():
            user = json.loads(cfg_path.read_text(encoding="utf-8"))
            self.config.update(user)
            self.config_path = str(cfg_path)
        else:
            self.config_path = None
        self.baseline_path = self.state_dir / "baseline.json"
        self.state_path = self.state_dir / "state.json"
        self.runs_dir = self.state_dir / "runs"


# ---------------------------------------------------------------------------
# Yardimcilar
# ---------------------------------------------------------------------------

def now_iso() -> str:
    return _dt.datetime.now().astimezone().isoformat(timespec="seconds")


def stamp() -> str:
    return _dt.datetime.now().strftime("%Y%m%d-%H%M%S")


def emit(obj) -> None:
    sys.stdout.write(json.dumps(obj, ensure_ascii=False, indent=2) + "\n")
    sys.stdout.flush()


def note(msg: str) -> None:
    sys.stderr.write(f"[isolated] {msg}\n")
    sys.stderr.flush()


_GLOB_CACHE: dict[str, re.Pattern] = {}


def glob_re(pattern: str) -> re.Pattern:
    """'**' klasor sinirini asan, '*' asmayan glob; buyuk/kucuk harf duyarsiz (Windows)."""
    rx = _GLOB_CACHE.get(pattern)
    if rx is not None:
        return rx
    p = pattern.replace("\\", "/")
    out, i = "", 0
    while i < len(p):
        c = p[i]
        if c == "*":
            if p.startswith("**/", i):
                out += "(?:.*/)?"
                i += 3
                continue
            if p.startswith("**", i):
                out += ".*"
                i += 2
                continue
            out += "[^/]*"
        elif c == "?":
            out += "[^/]"
        else:
            out += re.escape(c)
        i += 1
    rx = re.compile("^" + out + "$", re.IGNORECASE)
    _GLOB_CACHE[pattern] = rx
    return rx


def matches(rel: str, patterns) -> bool:
    return any(glob_re(p).match(rel) for p in patterns)


def sha1_of(path: Path) -> str:
    h = hashlib.sha1()
    with open(path, "rb") as f:
        while True:
            chunk = f.read(1 << 20)
            if not chunk:
                break
            h.update(chunk)
    return h.hexdigest()


def same_content(a: Path, b: Path) -> bool:
    """Iki dosya ayni mi; metin dosyasinda yalniz satir sonu (CRLF/LF) farki fark sayilmaz.

    Git worktree'si (autocrlf) CRLF, Unity ve eski kopya LF yazar. Bu fark degisiklik sayilirsa
    ilk sync iki binden cok dosyayi yeniden yazar ve Unity hepsini yeniden ice aktarir.
    """
    da, db = a.read_bytes(), b.read_bytes()
    if da == db:
        return True
    nul, crlf, lf = bytes([0]), bytes([13, 10]), bytes([10])
    if nul in da or nul in db:
        return False  # ikili dosya: bayt bayt ayni olmali
    return da.replace(crlf, lf) == db.replace(crlf, lf)


def png_complete(path: Path) -> bool:
    """PNG bitis blogu (IEND) var mi: baska surecin hala yazdigi yarim doku kopyaya gitmesin (zemin metal cizilmisti)."""
    try:
        with open(path, "rb") as f:
            f.seek(0, 2)
            if f.tell() < 20:
                return False
            f.seek(-12, 2)
            return f.read(12)[4:8] == b"IEND"
    except OSError:
        return False


def same_dir(a: Path, b: Path) -> bool:
    """Iki klasor (junction dahil) ayni yeri mi gosteriyor."""
    try:
        return a.exists() and b.exists() and os.path.samefile(a, b)
    except OSError:
        return False


def scan(project: Path, roots) -> dict[str, tuple[int, int]]:
    """rel yol -> (boyut, mtime_ns). rel '/' ayracli, proje kokune gore."""
    out: dict[str, tuple[int, int]] = {}
    for root in roots:
        base = project / root
        if not base.is_dir():
            continue
        stack = [base]
        while stack:
            d = stack.pop()
            try:
                entries = list(os.scandir(d))
            except OSError:
                continue
            for e in entries:
                if e.is_dir(follow_symlinks=False):
                    stack.append(Path(e.path))
                elif e.is_file(follow_symlinks=False):
                    st = e.stat()
                    rel = Path(e.path).relative_to(project).as_posix()
                    out[rel] = (st.st_size, st.st_mtime_ns)
    return out


def stat_of(path: Path):
    try:
        st = path.stat()
        return (st.st_size, st.st_mtime_ns)
    except OSError:
        return None


def load_json(path: Path, default):
    if path.is_file():
        return json.loads(path.read_text(encoding="utf-8"))
    return default


def save_json(path: Path, obj) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(path.suffix + ".tmp")
    tmp.write_text(json.dumps(obj, ensure_ascii=False, indent=1), encoding="utf-8")
    os.replace(tmp, path)


def load_state(ctx: Ctx) -> dict:
    return load_json(ctx.state_path, {"schema": "tb.unityenv.state/1", "excludes": []})


def load_baseline(ctx: Ctx) -> dict:
    b = load_json(ctx.baseline_path, None)
    if b is None:
        raise SystemExit(fail("taban yok: once 'prepare' calistir", code=5))
    return b


def fail(msg: str, code: int = 1, **extra) -> int:
    emit({"ok": False, "error": msg, **extra})
    return code


def copy_locked(copy: Path) -> bool:
    """Kopya baska bir Unity orneginde acik mi? (Temp/UnityLockfile kilitliyse evet)."""
    lock = copy / "Temp" / "UnityLockfile"
    if not lock.exists():
        return False
    try:
        with open(lock, "r+b"):
            pass
        return False
    except PermissionError:
        return True
    except OSError:
        return False


def baseline_entry(copy_file: Path, real_file: Path, patched: bool = False) -> dict:
    s = stat_of(copy_file)
    r = stat_of(real_file)
    e = {"size": s[0], "mtime": s[1], "sha1": sha1_of(copy_file)}
    if r is not None:
        e["src_size"], e["src_mtime"] = r
        # Yamasiz dosyada kopya gercegin aynisidir (cagri aninda); yamalida gercegin ozeti ayrica alinir.
        # Satir sonu farkli olabildigi icin kaynagin ozeti her zaman kaynaktan alinir.
        e["src_sha1"] = sha1_of(real_file)
    if patched:
        e["patched"] = True
    return e


def copy_changed(copy_file: Path, entry: dict | None) -> bool:
    """Kopyadaki dosya tabandan beri degisti mi (yeni dosya da degismis sayilir)."""
    s = stat_of(copy_file)
    if s is None:
        return False
    if entry is None:
        return True
    if s == (entry.get("size"), entry.get("mtime")):
        return False
    return sha1_of(copy_file) != entry.get("sha1")


def apply_patches(ctx: Ctx, only_paths=None) -> list[dict]:
    """Yalitim yamalarini kopyaya uygular. Donus: uygulanan/atlanan raporu."""
    report = []
    if not ctx.config.get("isolate", True):
        return report
    for p in ctx.config.get("patches", []):
        rel = p["path"]
        if only_paths is not None and rel not in only_paths:
            continue
        f = ctx.copy / rel
        if not f.is_file():
            report.append({"path": rel, "patched": False, "note": "dosya yok"})
            continue
        raw = f.read_bytes()
        text = raw.decode("utf-8", errors="surrogateescape")
        crlf = "\r\n" in text
        find = p["find"].replace("\n", "\r\n") if crlf else p["find"]
        repl = p["replace"].replace("\n", "\r\n") if crlf else p["replace"]
        if repl in text:
            report.append({"path": rel, "patched": True, "note": "zaten yamali"})
            continue
        if find not in text:
            report.append({"path": rel, "patched": False, "note": "aranan metin yok; yama uygulanmadi"})
            continue
        f.write_bytes(text.replace(find, repl, 1).encode("utf-8", errors="surrogateescape"))
        report.append({"path": rel, "patched": True})
    return report


def patched_paths(ctx: Ctx) -> set[str]:
    if not ctx.config.get("isolate", True):
        return set()
    return {p["path"] for p in ctx.config.get("patches", [])}


def remove_matching(copy: Path, roots, patterns) -> list[str]:
    """Kopyadan desene uyan dosyalari siler (yalniz kopyada). Bos klasorleri temizler."""
    removed = []
    if not patterns:
        return removed
    for rel in sorted(scan(copy, roots)):
        if matches(rel, patterns):
            try:
                (copy / rel).unlink()
                removed.append(rel)
            except OSError as e:
                note(f"silinemedi {rel}: {e}")
    for root in roots:
        base = copy / root
        if not base.is_dir():
            continue
        for d, _dirs, _files in sorted(os.walk(base), key=lambda t: -len(t[0])):
            if Path(d) != base and not os.listdir(d):
                rel = Path(d).relative_to(copy).as_posix()
                if matches(rel + "/x", patterns) or matches(rel, patterns):
                    os.rmdir(d)
    return removed


def robocopy(src: Path, dst: Path, log_path: Path, extra=None) -> int:
    cmd = ["robocopy", str(src), str(dst), "/E", "/COPY:DAT", "/DCOPY:DAT",
           "/R:1", "/W:1", "/MT:16", "/NP", "/NFL", "/NDL"] + (extra or [])
    proc = subprocess.run(cmd, capture_output=True, text=True, encoding="oem", errors="replace")
    log_path.parent.mkdir(parents=True, exist_ok=True)
    with open(log_path, "a", encoding="utf-8") as f:
        f.write(f"$ {' '.join(cmd)}\n{proc.stdout}\n{proc.stderr}\nexit={proc.returncode}\n\n")
    return proc.returncode


def dir_size(path: Path) -> int:
    total = 0
    for d, _dirs, files in os.walk(path):
        for n in files:
            try:
                total += os.path.getsize(os.path.join(d, n))
            except OSError:
                pass
    return total


def build_baseline(ctx: Ctx, excludes) -> dict:
    roots = ctx.config["roots"]
    files = {}
    pp = patched_paths(ctx)
    for rel in sorted(scan(ctx.copy, roots)):
        files[rel] = baseline_entry(ctx.copy / rel, ctx.real / rel, patched=rel in pp)
    return {"schema": "tb.unityenv.baseline/1", "created": now_iso(), "updated": now_iso(),
            "real": str(ctx.real), "copy": str(ctx.copy), "roots": roots,
            "excludes": list(excludes), "files": files}


# ---------------------------------------------------------------------------
# prepare
# ---------------------------------------------------------------------------

def cmd_prepare(ctx: Ctx, a) -> int:
    if not (ctx.real / "Assets").is_dir():
        return fail(f"gercek proje bulunamadi: {ctx.real}", 5)
    if ctx.copy == ctx.real or ctx.real in ctx.copy.parents:
        return fail("kopya gercek projenin icinde olamaz", 5)
    if (ctx.copy / "Assets").exists() and not a.force:
        return fail(f"kopya zaten var: {ctx.copy} (degisiklik icin 'sync'; bastan kurmak icin --force)", 5)
    if copy_locked(ctx.copy):
        return fail("kopya baska bir Unity orneginde acik (Temp/UnityLockfile kilitli)", 5)

    t0 = time.time()
    state = load_state(ctx)
    excludes = list(dict.fromkeys(list(a.exclude or [])))
    log_path = ctx.state_dir / "logs" / f"prepare-{stamp()}.log"
    ctx.copy.mkdir(parents=True, exist_ok=True)
    report = {"ok": True, "command": "prepare", "real": str(ctx.real), "copy": str(ctx.copy),
              "robocopy": {}, "log": str(log_path)}

    # Proje kokundeki kucuk dosyalar (.gitignore vb. degil; Unity icin gerekmez) kopyalanmaz.
    for root in ctx.config["roots"]:
        src = ctx.real / root
        if not src.is_dir():
            report["robocopy"][root] = "kaynak yok"
            continue
        extra = ["/MIR"] if a.mirror else []
        rc = robocopy(src, ctx.copy / root, log_path, extra)
        report["robocopy"][root] = rc
        if rc >= 8:
            report["ok"] = False
            report["error"] = f"robocopy {root} basarisiz (cikis {rc}); ayrinti: {log_path}"
            emit(report)
            return 1

    # Library: hiz icin. Kilitli dosya ya da boyut sorununda atlanir, Unity yeniden ice aktarir.
    lib_src = ctx.real / "Library"
    lib_dst = ctx.copy / "Library"
    if a.no_library:
        report["library"] = "istenmedi (--no-library)"
    elif not lib_src.is_dir():
        report["library"] = "gercek projede yok"
    elif same_dir(lib_src, lib_dst):
        # Worktree'nin Library'si kopyaninkine junction: kendi ustune kopyalamak (ve hatada silmek) yikicidir.
        report["library"] = "kaynak Library bu kopyaya bagli (junction); dokunulmadi"
    elif lib_dst.is_dir() and not a.force:
        report["library"] = "kopyada zaten var"
    else:
        size_gb = dir_size(lib_src) / (1 << 30)
        report["library_gb"] = round(size_gb, 2)
        if size_gb > float(ctx.config.get("library_max_gb", 25)):
            report["library"] = f"atlandi: {size_gb:.1f} GB > sinir"
        else:
            # Kilit, editor ornegi ve yardimci surec PID dosyalari kopyalanmaz; LMDB veritabanlari kopyalanir.
            # ONEMLI: ilpp.pid/burst.pid kopyalanirsa kopyadaki Unity "lingering runner" sanip
            # KULLANICININ editorunun IL Post Processing / Burst surecini oldurur (yasandi).
            rc = robocopy(lib_src, lib_dst, log_path,
                          ["/XF", *LIBRARY_VOLATILE, "/XD", "TempArtifacts"])
            if rc >= 8:
                shutil.rmtree(lib_dst, ignore_errors=True)
                report["library"] = (f"atlandi: robocopy cikis {rc} (kilitli dosya?); "
                                     "Unity ilk acilista yeniden ice aktaracak")
            else:
                report["library"] = f"kopyalandi (robocopy {rc})"
    report["library_pid_scrubbed"] = scrub_inherited_pids(ctx)

    removed = remove_matching(ctx.copy, ctx.config["roots"], excludes)
    report["excluded_removed"] = removed
    report["patches"] = apply_patches(ctx)
    note("taban anlik goruntusu hesaplaniyor (sha1)...")
    baseline = build_baseline(ctx, excludes)
    save_json(ctx.baseline_path, baseline)
    state.update({"prepared": now_iso(), "excludes": excludes, "library": report.get("library"),
                  "real": str(ctx.real), "copy": str(ctx.copy)})
    save_json(ctx.state_path, state)
    report["baseline"] = {"path": str(ctx.baseline_path), "files": len(baseline["files"])}
    report["seconds"] = round(time.time() - t0, 1)
    emit(report)
    return 0


# ---------------------------------------------------------------------------
# sync
# ---------------------------------------------------------------------------

def cmd_sync(ctx: Ctx, a) -> int:
    if not (ctx.copy / "Assets").is_dir():
        return fail("kopya yok: once 'prepare'", 5)
    if copy_locked(ctx.copy):
        return fail("kopya Unity'de acik; kosu bitince yeniden dene", 5)
    baseline = load_baseline(ctx)
    state = load_state(ctx)
    excludes = list(state.get("excludes", []))
    for r in a.release or []:
        excludes = [e for e in excludes if e != r]
    if a.release_all:
        excludes = []
    for e in a.exclude or []:
        if e not in excludes:
            excludes.append(e)
    only = list(a.only or [])
    roots = baseline.get("roots", ctx.config["roots"])
    files = baseline["files"]
    pp = patched_paths(ctx)
    rebased_from = None
    if not same_dir(Path(baseline.get("real", "")), ctx.real):
        if only:
            return fail("kopya baska bir kaynaktan kurulmus; once --only olmadan sync calistir", 5,
                        baseline_real=baseline.get("real"), real=str(ctx.real))
        rebased_from = baseline.get("real")

    def in_scope(rel: str) -> bool:
        if matches(rel, excludes):
            return False
        return not only or matches(rel, only)

    real_scan = scan(ctx.real, roots)
    copied, conflicts, deleted, same = [], [], [], 0
    for rel, rstat in sorted(real_scan.items()):
        if not in_scope(rel):
            continue
        entry = files.get(rel)
        cfile, rfile = ctx.copy / rel, ctx.real / rel
        cstat = stat_of(cfile)
        if entry and cstat and (entry.get("src_size"), entry.get("src_mtime")) == rstat:
            continue  # gercekte degismemis
        rsha = sha1_of(rfile)
        if entry and entry.get("src_sha1") == rsha and cstat:
            entry["src_size"], entry["src_mtime"] = rstat
            continue
        if cstat and rel not in pp and same_content(cfile, rfile):
            files[rel] = baseline_entry(cfile, rfile)
            same += 1
            continue
        # Kopyada Unity (ya da kosu) bu dosyayi degistirdi mi?
        if cstat and rel not in pp and copy_changed(cfile, entry) and not a.force:
            conflicts.append({"path": rel, "note": "kopyada da degismis (Unity uretimi?); --force ile gercek surum yazilir"})
            continue
        if rel.lower().endswith(".png") and not png_complete(rfile):
            conflicts.append({"path": rel, "note": "kaynak PNG yarim (IEND yok); yazimi bitince sync'i yinele"})
            continue
        if a.dry_run:
            copied.append(rel)
            continue
        cfile.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(rfile, cfile)
        if rel in pp:
            apply_patches(ctx, {rel})
        files[rel] = baseline_entry(cfile, rfile, patched=rel in pp)
        copied.append(rel)

    if not a.no_delete:
        for rel in sorted(list(files)):
            e = files[rel]
            if "src_size" not in e or rel in real_scan or not in_scope(rel):
                continue
            cfile = ctx.copy / rel
            if cfile.exists() and not copy_changed(cfile, e):
                if not a.dry_run:
                    cfile.unlink()
                    del files[rel]
                deleted.append(rel)

    if not a.dry_run:
        baseline["updated"] = now_iso()
        baseline["excludes"] = excludes
        if rebased_from and not conflicts:
            # Cakisma kaldikca eski kaynak kayitli kalir: pull hazir olmayan tabanla calismaz.
            baseline["real"] = state["real"] = str(ctx.real)
        save_json(ctx.baseline_path, baseline)
        state["excludes"] = excludes
        state["synced"] = now_iso()
        save_json(ctx.state_path, state)
    emit({"ok": not conflicts, "command": "sync", "dry_run": bool(a.dry_run), "only": only,
          "rebased_from": rebased_from, "excludes": excludes, "copied": copied, "deleted": deleted,
          "already_same": same, "conflicts": conflicts})
    return 0 if not conflicts else 6


# ---------------------------------------------------------------------------
# restore-v1
# ---------------------------------------------------------------------------

def cmd_restore_v1(ctx: Ctx, a) -> int:
    """Kopyadaki V1 dosyalarini kaynaktakiyle ayni yapar (yalniz KOPYAYA yazar).

    sync, kaynagi degismemis dosyaya bakmaz; Unity'nin kopyada yeniden yazdigi V1 .meta ve prefab'i eski hâlde kalir ve
    "V1 degismedi" regresyonu karisik bir durumu olcer. Yamali ve diger dosyalara dokunulmaz.
    """
    if copy_locked(ctx.copy):
        return fail("kopya Unity'de acik", 5)
    baseline = load_baseline(ctx)
    if not same_dir(Path(baseline.get("real", "")), ctx.real):
        return fail("taban baska bir kaynaga ait (once sync)", 5)
    patterns = list(ctx.config.get("v1_frozen", [])) + ["Assets/_Project/Prefabs/**"]
    pp, files, restored = patched_paths(ctx), baseline["files"], []
    for rel in sorted(scan(ctx.real, ["Assets"])):
        if rel in pp or not matches(rel, patterns):
            continue
        rfile, cfile = ctx.real / rel, ctx.copy / rel
        if cfile.is_file() and same_content(cfile, rfile):
            continue
        if not a.dry_run:
            cfile.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(rfile, cfile)
            files[rel] = baseline_entry(cfile, rfile)
        restored.append(rel)
    if not a.dry_run:
        save_json(ctx.baseline_path, baseline)
    emit({"ok": True, "command": "restore-v1", "dry_run": bool(a.dry_run), "restored": restored})
    return 0


# ---------------------------------------------------------------------------
# run
# ---------------------------------------------------------------------------

RX_CS = re.compile(r"error CS\d{4}")
RX_EXC = re.compile(r"^\s*(?:[A-Za-z_][\w]*\.)*[A-Za-z_]\w*Exception\b(?::|$)")
FATAL_MARKERS = (
    "Scripts have compiler errors",
    "Aborting batchmode due to failure",
    "executeMethod method",
    "could not be found",
    "Couldn't find method",
    "another Unity instance is running",
    "No valid Unity Editor license",
    "License is not active",
    "Failed to activate",
)


def parse_log(text: str) -> dict:
    compile_errors, shader_errors, exceptions, fatal, results = [], [], [], [], []
    seen = set()

    def add(lst, line, limit=60):
        key = (id(lst), line)
        if key in seen or len(lst) >= limit:
            return
        seen.add(key)
        lst.append(line)

    for raw in text.splitlines():
        line = raw.strip()
        if not line:
            continue
        i = line.find("TB_RESULT ")
        if i >= 0 and "Debug.Log" not in line:
            payload = line[i + len("TB_RESULT "):].strip()
            try:
                results.append(json.loads(payload))
            except json.JSONDecodeError:
                results.append({"ok": False, "parse_error": True, "raw": payload[:500]})
            continue
        if RX_CS.search(line):
            add(compile_errors, line)
        elif "Shader error" in line:
            add(shader_errors, line)
        elif RX_EXC.match(line):
            add(exceptions, line, 40)
        if any(m in line for m in FATAL_MARKERS):
            add(fatal, line, 20)
    return {"compile_errors": compile_errors, "shader_errors": shader_errors,
            "exceptions": exceptions, "fatal": fatal, "results": results,
            "exited_ok_marker": "Exiting batchmode successfully now!" in text}


def tail(path: Path, n: int = 4096) -> str:
    try:
        with open(path, "rb") as f:
            f.seek(0, 2)
            size = f.tell()
            f.seek(max(0, size - n))
            data = f.read().decode("utf-8", errors="replace")
        lines = [l for l in data.splitlines() if l.strip()]
        return lines[-1][:200] if lines else ""
    except OSError:
        return ""


def kill_tree(pid: int) -> None:
    subprocess.run(["taskkill", "/PID", str(pid), "/T", "/F"], capture_output=True)


def cmd_run(ctx: Ctx, a) -> int:
    if not (ctx.copy / "Assets").is_dir():
        return fail("kopya yok: once 'prepare'", 5)
    if copy_locked(ctx.copy):
        return fail("kopya zaten bir Unity orneginde acik", 5)
    if not Path(ctx.unity).is_file():
        return fail(f"Unity bulunamadi: {ctx.unity}", 5)

    scrubbed = scrub_inherited_pids(ctx)
    if scrubbed:
        note(f"gercek projeden miras PID dosyalari silindi: {scrubbed}")
    ts = stamp()
    log = ctx.copy / "Logs" / f"studio-{ts}.log"
    log.parent.mkdir(parents=True, exist_ok=True)
    cmd = [ctx.unity, "-batchmode", "-projectPath", str(ctx.copy),
           "-executeMethod", a.method, "-logFile", str(log)]
    if not a.no_quit:
        cmd.append("-quit")
    if a.no_quit_on_compile_error:
        cmd.append("-ignorecompilererrors")
    if a.nographics:
        cmd.append("-nographics")
    extra = list(a.unity_args or [])
    if extra and extra[0] == "--":
        extra = extra[1:]
    cmd += extra

    note(f"Unity basliyor: {a.method} (zaman asimi {a.timeout} sn), gunluk: {log}")
    t0 = time.time()
    proc = subprocess.Popen(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    timed_out = False
    last_beat = t0
    while True:
        try:
            rc = proc.wait(timeout=2)
            break
        except subprocess.TimeoutExpired:
            pass
        now = time.time()
        if now - t0 > a.timeout:
            timed_out = True
            note("zaman asimi: Unity sureci olduruluyor")
            kill_tree(proc.pid)
            try:
                rc = proc.wait(timeout=30)
            except subprocess.TimeoutExpired:
                rc = None
            break
        if now - last_beat >= a.heartbeat:
            last_beat = now
            note(f"{int(now - t0)} sn | {tail(log)}")
    secs = round(time.time() - t0, 1)

    text = log.read_text(encoding="utf-8", errors="replace") if log.is_file() else ""
    parsed = parse_log(text)
    results = parsed["results"]
    results_ok = all(r.get("ok", True) is not False for r in results)

    if timed_out:
        code, verdict = 3, "zaman asimi"
    elif parsed["compile_errors"] and not a.no_quit_on_compile_error:
        code, verdict = 2, "derleme hatasi"
    elif not results_ok:
        code, verdict = 4, "TB_RESULT ok=false"
    elif a.expect_result and not results:
        code, verdict = 4, "TB_RESULT satiri yok"
    elif rc != 0:
        code, verdict = 1, f"Unity cikis kodu {rc}"
    else:
        code, verdict = 0, "basarili"

    summary = {
        "ok": code == 0, "command": "run", "verdict": verdict, "exit": code,
        "method": a.method, "unity_exit": rc, "timed_out": timed_out, "seconds": secs,
        "log": str(log), "argv": cmd,
        "compile_errors": parsed["compile_errors"], "shader_errors": parsed["shader_errors"],
        "exceptions": parsed["exceptions"], "fatal": parsed["fatal"],
        "exited_ok_marker": parsed["exited_ok_marker"], "results": results,
        "time": now_iso(),
    }
    save_json(ctx.runs_dir / f"run-{ts}.json", summary)
    state = load_state(ctx)
    state["last_run"] = {k: summary[k] for k in ("time", "method", "exit", "verdict", "seconds", "log")}
    save_json(ctx.state_path, state)
    emit(summary)
    return code


# ---------------------------------------------------------------------------
# pull
# ---------------------------------------------------------------------------

def clip_has_move(ctx: Ctx, rel: str) -> bool:
    base = rel[:-5]  # ".meta"
    p = Path(base)
    name = p.name
    stem = name[:-len(".move.json")] if name.lower().endswith(".move.json") else p.stem
    move_rel = (p.parent / f"{stem}.move.json").as_posix()
    return (ctx.copy / move_rel).is_file() or (ctx.real / move_rel).is_file()


def rule_for(ctx: Ctx, rel: str):
    for rule in ctx.config["pull_allow"]:
        if glob_re(rule["pattern"]).match(rel):
            return rule
    return None


def cmd_pull(ctx: Ctx, a) -> int:
    if not (ctx.copy / "Assets").is_dir():
        return fail("kopya yok: once 'prepare'", 5)
    baseline = load_baseline(ctx)
    if not same_dir(Path(baseline.get("real", "")), ctx.real):
        return fail("taban baska bir kaynaga ait; pull yapilmadi (once sync)", 5,
                    baseline_real=baseline.get("real"), real=str(ctx.real))
    files = baseline["files"]
    roots = baseline.get("roots", ctx.config["roots"])
    protected = list(ctx.config["protected"])
    if not a.allow_v1:
        protected += ctx.config.get("v1_frozen", [])
    only = list(a.only or [])

    changed = []
    for rel in sorted(scan(ctx.copy, roots)):
        e = files.get(rel)
        if e and e.get("patched"):
            continue
        if copy_changed(ctx.copy / rel, e):
            changed.append(rel)

    plan, conflicts, prot, skipped, not_allowed, same = [], [], [], [], [], []
    for rel in changed:
        if only and not matches(rel, only):
            continue
        if matches(rel, protected):
            prot.append(rel)
            continue
        rule = rule_for(ctx, rel)
        if rule is None:
            not_allowed.append(rel)
            continue
        mode = rule.get("mode", "any")
        rfile, cfile = ctx.real / rel, ctx.copy / rel
        if mode in ("new_meta_with_move", "new_meta_for_new_file"):
            if not rel.endswith(".meta"):
                skipped.append({"path": rel, "note": "yalniz .meta"})
                continue
            if rfile.exists():
                skipped.append({"path": rel, "note": "gercek projede .meta zaten var"})
                continue
            if mode == "new_meta_with_move" and not clip_has_move(ctx, rel):
                skipped.append({"path": rel, "note": ".move.json'u olmayan klip"})
                continue
            if mode == "new_meta_for_new_file" and not (ctx.real / rel[:-5]).exists():
                skipped.append({"path": rel, "note": "asil dosya gercek projede yok (sahipsiz .meta)"})
                continue
        csha = sha1_of(cfile)
        if rfile.exists():
            rsha = sha1_of(rfile)
            if rsha == csha or same_content(rfile, cfile):
                same.append(rel)
                continue
            e = files.get(rel)
            if not e or rsha not in (e.get("sha1"), e.get("src_sha1")):
                conflicts.append({"path": rel, "note": "gercek projede daha yeni/farkli surum var; yazilmadi"})
                continue
        plan.append(rel)

    pulled = []
    if not a.dry_run:
        for rel in plan:
            rfile, cfile = ctx.real / rel, ctx.copy / rel
            rfile.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(cfile, rfile)
            files[rel] = baseline_entry(cfile, rfile)
            pulled.append(rel)
        for rel in same:
            files[rel] = baseline_entry(ctx.copy / rel, ctx.real / rel)
        baseline["updated"] = now_iso()
        save_json(ctx.baseline_path, baseline)

    out = {"ok": not conflicts, "command": "pull", "dry_run": bool(a.dry_run),
           ("would_pull" if a.dry_run else "pulled"): plan if a.dry_run else pulled,
           "conflicts": conflicts, "protected_skipped": prot, "rule_skipped": skipped,
           "already_same": same, "not_allowed_count": len(not_allowed),
           "not_allowed": not_allowed if a.verbose else not_allowed[:25]}
    emit(out)
    return 0 if not conflicts else 6


# ---------------------------------------------------------------------------
# status
# ---------------------------------------------------------------------------

def cmd_status(ctx: Ctx, a) -> int:
    state = load_json(ctx.state_path, {})
    b = load_json(ctx.baseline_path, None)
    emit({
        "ok": True, "command": "status",
        "real": str(ctx.real), "copy": str(ctx.copy),
        "copy_exists": (ctx.copy / "Assets").is_dir(),
        "copy_library": (ctx.copy / "Library").is_dir(),
        "copy_open_in_unity": copy_locked(ctx.copy),
        "prepared": state.get("prepared"), "synced": state.get("synced"),
        "baseline_created": b and b.get("created"), "baseline_updated": b and b.get("updated"),
        "baseline_files": b and len(b.get("files", {})),
        "excludes": state.get("excludes", []), "library": state.get("library"),
        "last_run": state.get("last_run"), "config": ctx.config_path or "varsayilan",
        "unity": ctx.unity,
    })
    return 0


# ---------------------------------------------------------------------------

def main(argv=None) -> int:
    ap = argparse.ArgumentParser(prog="isolated.py", description="TempoBlade izole Unity kopyasi kosucusu")
    ap.add_argument("--real", help="gercek proje koku (varsayilan: bu betigin deposu)")
    ap.add_argument("--copy", help="kopya yolu (varsayilan: <state-dir>/TempoBlade)")
    ap.add_argument("--state-dir", help="taban/durum klasoru (varsayilan: D:/TempoBladeStudio/unity)")
    ap.add_argument("--config", help="yapilandirma JSON'u (varsayilan: <state-dir>/isolated.json)")
    ap.add_argument("--unity", help="Unity.exe yolu (TB_UNITY)")
    sub = ap.add_subparsers(dest="cmd", required=True)

    p = sub.add_parser("prepare", help="kopyayi kur ve taban yaz")
    p.add_argument("--force", action="store_true", help="kopya varsa uzerine kur")
    p.add_argument("--mirror", action="store_true", help="robocopy /MIR: kopyadaki fazla dosyalari sil")
    p.add_argument("--no-library", action="store_true", help="Library'yi kopyalama")
    p.add_argument("--exclude", action="append", metavar="DESEN", help="kopyada tutulmayacak yol deseni (tekrarlanabilir)")

    p = sub.add_parser("sync", help="gercek projedeki degisiklikleri kopyaya tasi")
    p.add_argument("--only", action="append", metavar="DESEN", help="yalniz bu desenler (tekrarlanabilir)")
    p.add_argument("--exclude", action="append", metavar="DESEN", help="kalici dislama ekle")
    p.add_argument("--release", action="append", metavar="DESEN", help="kalici dislamayi kaldir")
    p.add_argument("--release-all", action="store_true", help="tum dislamalari kaldir")
    p.add_argument("--no-delete", action="store_true", help="gercekte silinenleri kopyadan silme")
    p.add_argument("--force", action="store_true", help="kopyada da degismis dosyalarin ustune gercek surumu yaz")
    p.add_argument("--dry-run", action="store_true")

    p = sub.add_parser("run", help="Unity'yi kopyada batchmode'da calistir")
    p.add_argument("--method", required=True, help="Sinif.Metot (static)")
    p.add_argument("--timeout", type=float, default=1800, help="saniye (varsayilan 1800)")
    p.add_argument("--heartbeat", type=float, default=60, help="ilerleme satiri araligi (sn)")
    p.add_argument("--no-quit", action="store_true", help="-quit verme (Play Mode: metot EditorApplication.Exit cagirir)")
    p.add_argument("--no-quit-on-compile-error", action="store_true",
                   help="-ignorecompilererrors ver; derleme hatalari uyari sayilir")
    p.add_argument("--nographics", action="store_true", help="grafik gerektirmeyen isler icin -nographics")
    p.add_argument("--expect-result", action="store_true", help="TB_RESULT satiri yoksa basarisiz say")
    p.add_argument("unity_args", nargs=argparse.REMAINDER, help="-- sonrasi ek Unity argumanlari")

    p = sub.add_parser("pull", help="izinli uretimleri gercek projeye geri tasi")
    p.add_argument("--dry-run", action="store_true")
    p.add_argument("--only", action="append", metavar="DESEN")
    p.add_argument("--verbose", action="store_true", help="izin disi listesinin tamamini yaz")
    p.add_argument("--allow-v1", action="store_true",
                   help="V1 varliklarina da yaz (yalniz bilincli V1 uretimi; dilim kosularinda verilmez)")

    p = sub.add_parser("restore-v1", help="kopyadaki V1 dosyalarini kaynaktan geri yukle (yalniz kopyaya yazar)")
    p.add_argument("--dry-run", action="store_true")

    sub.add_parser("status", help="durum")

    a = ap.parse_args(argv)
    ctx = Ctx(a)
    return {"prepare": cmd_prepare, "sync": cmd_sync, "run": cmd_run, "restore-v1": cmd_restore_v1,
            "pull": cmd_pull, "status": cmd_status}[a.cmd](ctx, a)


if __name__ == "__main__":
    try:
        sys.exit(main())
    except SystemExit:
        raise
    except KeyboardInterrupt:
        sys.exit(130)
