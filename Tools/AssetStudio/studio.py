#!/usr/bin/env python3
"""TempoBlade Asset Studio - Uretim Orkestratoru (Production Orchestrator).

Yalniz standart kutuphane, Python 3.10+. Veri bicimleri: Docs/AssetStudio/SOZLESMELER.md.
Yaratici adim (dogal dil istek -> tarif JSON) bir AI ajaninindir; bu arac deterministik
adimlari (dogrulama, uretim, denetim, terfi, muhasebe) yapar. Ajan kullanimi: AJAN_REHBERI.md.

Komutlar (her biri --json ile makine ciktisi verir):
  doctor
  validate <tarif.json> [...]
  weapon build <tarif.json> [--no-preview] [--allow-fail]
  move build <tarif.json> [--allow-fail]
  inspect weapon <id> [--against <id2> ...]
  inspect move <klip | yol.move.json>
  unity import | unity validate | unity pull [--dry-run] | unity status
  anim|stance build <tarif.json> | anim|stance inspect <klip | yol.move.json>     (V2, AstralV2/)
  char build <tarif.json> [--stage draft|full] | char inspect <id>
  env build <niyet.json> | env inspect <niyet.json>
  vfx build | vfx inspect                                      (izole kopyada Unity)
  (weapon build: tb.weapon/2 tarifi weapon_run.py'ye gider ve WeaponsV2/ altina yazar)
  slice build | slice play | slice render | slice perf   (izole kopya, dilim)
  job new "<istek>" [--ref gorsel ...] [--kind weapon|move|set] [--name kisa-ad]
  job add <is> <tarif.json>
  job run <is> [--max-attempts 3] [--no-preview]
  job status <is> | job report <is> | job list
  budget

Cikis kodlari:
  0 basarili | 1 dogrulama/denetim basarisiz | 2 kullanim/girdi hatasi |
  3 bagimlilik hazir degil | 4 arac calistirma hatasi (Blender/Unity cokmesi, zaman asimi) |
  5 insan karari gerekli (deneme siniri asildi)
"""
from __future__ import annotations

import argparse
import datetime as _dt
import hashlib
import json
import math
import os
import re
import shutil
import subprocess
import sys
import unicodedata
import urllib.request
from pathlib import Path

# ----------------------------------------------------------------------------
# Yollar ve sabitler
# ----------------------------------------------------------------------------
TOOLS = Path(__file__).resolve().parent
REPO = TOOLS.parents[1]
BLENDER_DIR = TOOLS / "blender"
WORK = Path(os.environ.get("TB_STUDIO_WORK", "D:/TempoBladeStudio"))
BLENDER_DEFAULT = "D:/SteamLibrary/steamapps/common/Blender/blender.exe"
GEN_WEAPONS = REPO / "Assets/_Project/Art/Generated/Weapons"
ANIM_OUT = REPO / "Assets/_Project/Art/Animations/Hero"
ANIM_V2 = REPO / "Assets/_Project/Art/Animations/AstralV2"
GEN_CHARS = REPO / "Assets/_Project/Art/Generated/Characters"
SPECS = TOOLS / "specs"
REPORTS = REPO / "Docs/AssetStudio/raporlar"
PREVIEWS = REPO / "Docs/AssetStudio/onizleme"
HERO_BLEND = REPO / "ArtSource/Hero/hero_esik.blend"
ART_BIBLE = REPO / "Docs/ArtBible/AstralFracture/ART_BIBLE.md"
LEDGER = REPO / "Docs/ArtBible/AstralFracture/referanslar/ledger.json"
CONTRACTS = REPO / "Docs/AssetStudio/SOZLESMELER.md"
ISOLATED = TOOLS / "unity/isolated.py"
SLOT = TOOLS / "slot.py"
SLOT_WAIT = 5400  # slot.py'nin varsayilan bekleme suresi (sn)
BRIDGE_CS = REPO / "Assets/_Project/Scripts/Editor/AssetStudio/AssetStudioBridge.cs"
JOBS = WORK / "jobs"
WORK_WEAPONS = WORK / "work/weapons"
STAGING = WORK / "tmp/orch/staging"
COMFY = Path("D:/ComfyUI_windows_portable")
BUDGET_CEILING = 7.50

EXIT_OK, EXIT_FAIL, EXIT_USAGE, EXIT_DEP, EXIT_TOOL, EXIT_HUMAN = 0, 1, 2, 3, 4, 5

WEAPON_TYPES = ["Sword", "DualBlades", "Greatsword", "Spear", "Katana", "Scythe", "WarHammer", "DualSwords"]
DUAL_TYPES = {"DualBlades", "DualSwords"}
TWO_HAND_TYPICAL = {"Greatsword", "Spear", "Scythe", "WarHammer"}
SLOTS = ["AF_Obsidian", "AF_DarkMetal", "AF_Core", "AF_Trim", "AF_Wrap", "AF_Crystal"]
PALETTE_NAMES = ["void", "graphite", "violet", "cyan", "red", "bone", "brass", "wine"]
SECTIONS = ["diamond", "hex", "single"]
FRACTURE_PATTERNS = ["none", "shear", "step", "shatter"]
GUARD_TYPES = ["none", "bar", "star", "claw", "halo"]
POMMEL_TYPES = ["cap", "shard", "ring", "star"]
NOTCH_SIDES = ["edge", "back", "both"]

# Hareket belirteci -> AttackMotion enum adi (Docs/design/animasyon-altyapisi.md)
MOTION_TOKENS = {"RTL": "SlashRightToLeft", "LTR": "SlashLeftToRight", "Overhead": "Overhead", "Rising": "Rising",
                 "Thrust": "Thrust", "Spin": "Spin", "Slam": "Slam", "Bash": "Bash", "Lunge": "Lunge",
                 "Cast": "Cast", "Shot": "Shot"}
MOVE_LAYERS = ["common", "weaponType", "weapon"]
MOVE_GRIPS = ["oneHand", "twoHand", "dual"]
PHASES = ["windup", "active", "recovery"]
BODY_KEYS = ["hips", "twist", "lean", "footL", "footR", "head"]
CLIP_RX = re.compile(r"^Hero_(?:(?P<type>[A-Za-z]+)_)?(?P<tok>" + "|".join(MOTION_TOKENS) +
                     r")(?P<n>\d*)(?:_(?P<key>[A-Za-z0-9]+))?$")

# Kabul esikleri (SOZLESMELER bolum 2, 4; inspector.py LIMITS ile ayni sayilar)
WEAPON_LIMITS = {"trisPerPart": 1500, "materialSlots": 6, "gripRadius": [0.011, 0.02], "gripLengthOneHand": 0.11,
                 "gripLengthTwoHand": 0.30, "handSpacingMin": 0.08, "maxDrift": [0.02, 0.35], "faultT": [0.2, 0.97],
                 "silhouetteIoUDistinct": 0.72, "pxPerUnit1080p": 79.4, "minReadablePx": 3.0}
# Hamle esikleri SOZLESMELER bolum 4 ile ve anim_factory.py (LIMIT_*) ile ayni sayilardir.
MOVE_LIMITS = {"impactAzimuthDeg": 12.0, "sweepRatioMin": 0.70, "elevationSwingMin": 70.0, "impactLevelDeg": 20.0,
               "thrustAdvanceMin": 0.25, "tipPeakFramesTolerance": 2, "footSlideMax": 0.01,
               "gripErrorMax": 0.02, "penetrationFrames": 0, "wristWarnDeg": 45.0, "wristFailDeg": 60.0,
               "playbackSpeed": [0.75, 8.0], "impactTimeClamp": [0.04, 0.40], "windupClamp": [0.04, 0.40],
               "cancelBladeSpeedWarn": 0.40}
# Hareket sinifi: kabul olcutu buna gore secilir (yatay supurme / dikey inis / saplama).
MOVE_CLASS = {"SlashRightToLeft": "horizontal", "SlashLeftToRight": "horizontal", "Spin": "horizontal",
              "Overhead": "vertical", "Slam": "vertical", "Rising": "vertical",
              "Thrust": "thrust", "Lunge": "thrust"}


# ----------------------------------------------------------------------------
# Cikti
# ----------------------------------------------------------------------------
class Out:
    """Insan ciktisi (Turkce satirlar) ve --json makine ciktisi."""

    def __init__(self, json_mode: bool):
        self.json_mode = json_mode
        self.lines: list[str] = []

    def say(self, text: str = ""):
        if self.json_mode:
            return
        print(text, flush=True)

    def note(self, text: str):
        """Ilerleme bilgisi: her zaman stderr (JSON kipinde stdout temiz kalir)."""
        sys.stderr.write(f"[studio] {text}\n")
        sys.stderr.flush()

    def done(self, data: dict, code: int) -> int:
        data = dict(data)
        data.setdefault("ok", code == EXIT_OK)
        data["exit"] = code
        if self.json_mode:
            print(json.dumps(data, ensure_ascii=False, indent=2), flush=True)
        return code


def now_iso() -> str:
    return _dt.datetime.now().strftime("%Y-%m-%dT%H:%M:%S")


def posix(p) -> str:
    return str(p).replace("\\", "/")


def rel(p) -> str:
    """Repo icindeyse repo goreli, degilse mutlak yol."""
    try:
        return posix(Path(p).resolve().relative_to(REPO))
    except (ValueError, OSError):
        return posix(p)


def load_json(path):
    with open(path, "r", encoding="utf-8") as fh:
        return json.load(fh)


def save_json(path, data):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(path.suffix + ".tmp")
    with open(tmp, "w", encoding="utf-8") as fh:
        json.dump(data, fh, ensure_ascii=False, indent=2)
    os.replace(tmp, path)


def sha256_file(path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as fh:
        for chunk in iter(lambda: fh.read(1 << 16), b""):
            h.update(chunk)
    return h.hexdigest()


def run_cmd(argv, timeout=20):
    """Kisa bir dis komut: (rc, stdout). Bulunamazsa (None, hata)."""
    try:
        p = subprocess.run(argv, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=timeout)
        return p.returncode, (p.stdout or "") + (p.stderr or "")
    except FileNotFoundError as exc:
        return None, str(exc)
    except subprocess.TimeoutExpired:
        return None, f"zaman asimi ({timeout} sn)"
    except OSError as exc:
        return None, str(exc)


def blender_path() -> str:
    return os.environ.get("TB_BLENDER", BLENDER_DEFAULT)


class ToolError(Exception):
    def __init__(self, msg, code=EXIT_TOOL, log=None):
        super().__init__(msg)
        self.code = code
        self.log = log


def slotted(kind: str, argv: list) -> tuple[list, int]:
    """Agir isi slot.py sirasina sokar; (komut, ek bekleme suresi) dondurur.

    Komutu zaten slot.py ile baslattiysan TB_STUDIO_NO_SLOT=1 ver: ayni yuvayi ikinci kez istemek kilitlenir.
    """
    if os.environ.get("TB_STUDIO_NO_SLOT") == "1" or not SLOT.is_file():
        return argv, 0
    return [sys.executable, "-B", str(SLOT), kind, "--wait", str(SLOT_WAIT), "--"] + argv, SLOT_WAIT


def run_blender(script: Path, args: list, blend: Path | None = None, log: Path | None = None, timeout=900, out=None):
    """Blender'i basiz calistirir, TB_RESULT satirini dondurur. Cikti log dosyasina yazilir."""
    guard_args(args or [])
    exe = blender_path()
    if not Path(exe).is_file():
        raise ToolError(f"Blender bulunamadi: {exe} (TB_BLENDER ile ayarla)", EXIT_DEP)
    if not script.is_file():
        raise ToolError(f"bagimlilik hazir degil: {rel(script)} yok", EXIT_DEP)
    argv = [exe, "-b", "--factory-startup"]
    if blend:
        argv.append(str(blend))
    argv += ["--python", str(script), "--"] + [str(a) for a in args]
    if out:
        out.note(f"Blender: {script.name} {' '.join(str(a) for a in args[:4])} ...")
    argv, waiting = slotted("blender", argv)
    try:
        p = subprocess.run(argv, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=timeout + waiting)
        text, rc = (p.stdout or "") + "\n" + (p.stderr or ""), p.returncode
    except subprocess.TimeoutExpired as exc:
        text, rc = (exc.stdout or "") if isinstance(exc.stdout, str) else "", None
        if log:
            log.parent.mkdir(parents=True, exist_ok=True)
            log.write_text(text, encoding="utf-8")
        raise ToolError(f"Blender zaman asimi ({timeout} sn): {script.name}", EXIT_TOOL, log)
    if log:
        log.parent.mkdir(parents=True, exist_ok=True)
        log.write_text(" ".join(argv) + "\n\n" + text, encoding="utf-8")
    result = None
    for line in text.splitlines():
        i = line.find("TB_RESULT ")
        if i >= 0:
            try:
                result = json.loads(line[i + len("TB_RESULT "):])
            except json.JSONDecodeError:
                pass
    if result is None:
        errs = [l for l in text.splitlines() if "Error" in l or "Traceback" in l or "Exception" in l][:8]
        raise ToolError(f"{script.name} TB_RESULT yazmadi (rc={rc}). Ilk hata satirlari: {errs}", EXIT_TOOL, log)
    return result, rc


# ----------------------------------------------------------------------------
# Dogrulama
# ----------------------------------------------------------------------------
class Issues:
    def __init__(self):
        self.items: list[dict] = []

    def add(self, level, path, msg, expected=None, got=None, hint=None):
        it = {"level": level, "path": path, "msg": msg}
        if expected is not None:
            it["expected"] = expected
        if got is not None:
            it["got"] = got
        if hint:
            it["hint"] = hint
        self.items.append(it)

    def err(self, *a, **k):
        self.add("error", *a, **k)

    def warn(self, *a, **k):
        self.add("warn", *a, **k)

    @property
    def errors(self):
        return [i for i in self.items if i["level"] == "error"]

    @property
    def warnings(self):
        return [i for i in self.items if i["level"] == "warn"]


def is_num(v):
    return isinstance(v, (int, float)) and not isinstance(v, bool) and math.isfinite(v)


def num_in(iss, obj, key, path, lo, hi, required=False, integer=False, hint=None):
    """obj[key] sayi ve [lo, hi] icinde mi. Deger ya da None dondurur."""
    p = f"{path}.{key}" if path else key
    if key not in obj or obj[key] is None:
        if required:
            iss.err(p, "zorunlu alan eksik", expected=f"{lo}..{hi}", hint=hint)
        return None
    v = obj[key]
    if not is_num(v) or (integer and not float(v).is_integer()):
        iss.err(p, "sayi olmali" + (" (tam sayi)" if integer else ""), expected=f"{lo}..{hi}", got=v, hint=hint)
        return None
    if not (lo <= v <= hi):
        iss.err(p, "aralik disinda", expected=f"{lo}..{hi}", got=v,
                hint=hint or f"{min(max(v, lo), hi)} gibi bir deger kullan")
    return v


def enum_in(iss, obj, key, path, allowed, required=False, default=None):
    p = f"{path}.{key}" if path else key
    if key not in obj:
        if required:
            iss.err(p, "zorunlu alan eksik", expected=allowed)
        return default
    v = obj[key]
    if v not in allowed:
        close = [a for a in allowed if isinstance(v, str) and a.lower() == v.lower()]
        iss.err(p, "izin verilen degerlerden biri olmali", expected=allowed, got=v,
                hint=f"buyuk/kucuk harf: '{close[0]}' kullan" if close else None)
        return default
    return v


def check_keys(iss, keys, path, lo, hi, need=True):
    """[[t, metre], ...] anahtarlari: t 0..1, sirali, deger aralikta."""
    if keys is None:
        if need:
            iss.err(path, "zorunlu anahtar listesi eksik", expected="[[t, metre], ...]")
        return []
    if is_num(keys):
        return [[0.0, keys], [1.0, keys]]
    if not isinstance(keys, list) or not keys:
        iss.err(path, "[[t, metre], ...] biciminde bos olmayan liste olmali", got=keys)
        return []
    good = []
    for i, k in enumerate(keys):
        if not (isinstance(k, list) and len(k) == 2 and is_num(k[0]) and is_num(k[1])):
            iss.err(f"{path}[{i}]", "[t, metre] cifti olmali", got=k)
            continue
        t, v = k
        if not (0.0 <= t <= 1.0):
            iss.err(f"{path}[{i}][0]", "t 0..1 arasi olmali", expected="0..1", got=t)
        if not (lo <= v <= hi):
            iss.err(f"{path}[{i}][1]", "deger aralik disinda (metre)", expected=f"{lo}..{hi}", got=v)
        good.append((t, v))
    ts = [t for t, _ in good]
    for i in range(1, len(ts)):
        if ts[i] <= ts[i - 1]:
            iss.err(f"{path}[{i}][0]", "anahtarlar t'ye gore kesin artan sirada olmali", expected=f"> {ts[i - 1]}",
                    got=ts[i], hint=f"listeyi t'ye gore sirala: {sorted(ts)}; ayni t'yi iki kez yazma")
            break
    if good and ts[0] > 0.0:
        iss.warn(f"{path}[0][0]", "ilk anahtar t=0'da degil; t<ilk deger icin ilk deger kullanilir", got=ts[0])
    if good and ts[-1] < 1.0:
        iss.warn(f"{path}[-1][0]", "son anahtar t=1'de degil; uca kadar son deger uzar", got=ts[-1])
    return sorted(good)


def interp(keys, t):
    if not keys:
        return 0.0
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        if t <= t1:
            return v0 + (v1 - v0) * (0 if t1 == t0 else (t - t0) / (t1 - t0))
    return keys[-1][1]


def validate_weapon(spec: dict, src: Path | None = None) -> Issues:
    iss = Issues()
    if spec.get("schema") != "tb.weapon/1":
        iss.err("schema", "sema adi hatali", expected="tb.weapon/1", got=spec.get("schema"))
    wid = spec.get("id")
    if not isinstance(wid, str) or not re.fullmatch(r"[a-z][a-z0-9_]{2,47}", wid or ""):
        iss.err("id", "kucuk harf, rakam ve alt cizgi; harfle baslar, 3-48 karakter", got=wid,
                hint="or. 'sword_ay_kirigi' (Turkce harf kullanma: c, g, i, o, s, u)")
    elif src is not None and src.stem != wid and not src.stem.startswith(wid):
        iss.warn("id", "dosya adi id ile ayni degil", expected=f"{wid}.json", got=src.name)
    if wid and isinstance(wid, str):
        wt0 = spec.get("weaponType")
        prefix = {"Sword": "sword_", "DualBlades": "dualblades_", "Greatsword": "greatsword_", "Spear": "spear_",
                  "Katana": "katana_", "Scythe": "scythe_", "WarHammer": "warhammer_", "DualSwords": "dualswords_"}.get(wt0)
        if prefix and not wid.startswith(prefix):
            iss.warn("id", "kimlik silah turu onekiyle baslamiyor (kural: <tur>_<ad>)", expected=prefix + "...", got=wid)
    if not isinstance(spec.get("displayName"), str) or not spec.get("displayName", "").strip():
        iss.err("displayName", "oyunda gorunen ad (bos olmayan metin) gerekli")
    wt = enum_in(iss, spec, "weaponType", "", WEAPON_TYPES, required=True)
    num_in(iss, spec, "rarity", "", 1, 5, required=True, integer=True)
    hands = num_in(iss, spec, "hands", "", 1, 2, required=True, integer=True)
    hands = int(hands) if hands else 1
    ak = spec.get("animationKey")
    if not isinstance(ak, str) or not re.fullmatch(r"[A-Za-z0-9]+", ak or ""):
        iss.err("animationKey", "yalniz harf ve rakam, alt cizgi yok (klip adinin son parcasi, Unity attackId)",
                got=ak, hint=f"or. '{re.sub(r'[^a-z0-9]', '', str(ak or wid or 'silah').lower()) or 'silah'}'")
    elif ak != ak.lower():
        iss.warn("animationKey", "mevcut kural kucuk harf", expected=ak.lower(), got=ak)
    num_in(iss, spec, "seed", "", 0, 2 ** 31 - 1, required=True, integer=True)
    core = spec.get("core")
    if not isinstance(core, dict):
        iss.err("core", "{color, strength} nesnesi gerekli", hint='"core": {"color": "violet", "strength": 2.2}')
    else:
        c = core.get("color")
        if isinstance(c, str):
            if c not in PALETTE_NAMES:
                iss.err("core.color", "palet adi ya da [r,g,b] (0..1) olmali", expected=PALETTE_NAMES, got=c)
            elif c not in ("violet", "cyan"):
                iss.warn("core.color", "Art Bible ozu mor (violet) ya da camgobegi (cyan) ister", got=c)
        elif not (isinstance(c, list) and len(c) == 3 and all(is_num(x) and 0 <= x <= 1 for x in c)):
            iss.err("core.color", "palet adi ya da [r,g,b] (0..1) olmali", got=c)
        num_in(iss, core, "strength", "core", 0.1, 12, required=True)
    if not isinstance(spec.get("identity"), dict) or not spec.get("identity"):
        iss.warn("identity", "fikir ve hareketKimligi metni yok; animasyon ve inceleme bunu kullanir",
                 hint='"identity": {"fikir": "...", "hareketKimligi": "..."}')

    parts = spec.get("parts")
    if not isinstance(parts, list) or not (1 <= len(parts) <= 2):
        iss.err("parts", "1 ya da 2 parcali liste olmali", got=type(parts).__name__ if not isinstance(parts, list) else len(parts))
        return iss
    roles = [p.get("role") if isinstance(p, dict) else None for p in parts]
    if "main" not in roles:
        iss.err("parts", "bir parca role='main' (sag el) olmali", got=roles)
    if len(set(roles)) != len(roles):
        iss.err("parts", "roller tekrar edemez", got=roles)
    if wt in DUAL_TYPES:
        if sorted(r for r in roles if r) != ["main", "off"]:
            iss.err("parts", f"{wt} iki parca ister: main ve off", got=roles,
                    hint="ikinci parcayi role='off' ile ekle (sol el)")
        if hands != 1:
            iss.err("hands", "cift silahta her el kendi silahini tutar; hands=1 olmali", expected=1, got=hands)
    elif len(parts) == 2:
        iss.err("parts", f"{wt} tek parcali olmali; iki parca yalniz DualBlades/DualSwords icin", got=roles)
    if hands == 2 and wt in DUAL_TYPES:
        pass
    elif hands == 1 and wt in TWO_HAND_TYPICAL:
        iss.warn("hands", f"{wt} genelde iki ellidir; tek el tutusu animasyonda alisilmadik gorunur", got=hands)
    elif hands == 2 and wt in ("Sword", "Katana"):
        iss.warn("hands", f"{wt} icin hands=2 alisilmadik; tur setindeki klipler tek el tutusla yazildi", got=hands)

    for i, part in enumerate(parts):
        if isinstance(part, dict):
            validate_weapon_part(iss, part, f"parts[{i}]", hands)
    return iss


def validate_weapon_part(iss: Issues, part: dict, P: str, hands: int):
    enum_in(iss, part, "role", P, ["main", "off"], required=True)
    blade = part.get("blade")
    if not isinstance(blade, dict):
        iss.err(f"{P}.blade", "bicak nesnesi gerekli")
        return
    B = f"{P}.blade"
    L = num_in(iss, blade, "length", B, 0.2, 2.0, required=True) or 0.8
    enum_in(iss, blade, "section", B, SECTIONS)
    st = num_in(iss, blade, "stations", B, 8, 48, integer=True)
    width = check_keys(iss, blade.get("width"), f"{B}.width", 0.0, 0.25)
    check_keys(iss, blade.get("backWidth"), f"{B}.backWidth", 0.0, 0.25, need=False)
    thick = check_keys(iss, blade.get("thickness"), f"{B}.thickness", 0.001, 0.05, need=False)
    check_keys(iss, blade.get("spine"), f"{B}.spine", -0.15, 0.15, need=False)
    if width and interp(width, 0.999) > 0.012:
        iss.warn(f"{B}.width", "t=1'de genislik sifira inmiyor; uc kut gorunur", got=round(interp(width, 1.0), 4),
                 hint="son anahtari [1.0, 0.0] yap")
    if width:
        mid = sorted(interp(width, t / 10) for t in range(1, 9))[4]
        px = mid * 2 * WEAPON_LIMITS["pxPerUnit1080p"] * (0.5 if blade.get("section") == "single" else 1.0)
        if px < WEAPON_LIMITS["minReadablePx"] + 1:
            iss.warn(f"{B}.width", "bicak oyun kamerasinda cok ince olabilir", got=f"~{px:.1f} px",
                     expected=f">= {WEAPON_LIMITS['minReadablePx']} px", hint="width anahtarlarini buyut")
    if thick and width:
        for t, th in thick:
            if th > interp(width, t) * 1.2 and t < 0.95:
                iss.warn(f"{B}.thickness", "kalinlik genislikten buyuk: kesit kare/yuvarlak cikar", got=[t, th])
                break
    num_in(iss, blade, "tipBias", B, -1.0, 1.0)
    for j, n in enumerate(blade.get("notches") or []):
        N = f"{B}.notches[{j}]"
        if not isinstance(n, dict):
            iss.err(N, "nesne olmali", got=n)
            continue
        t = num_in(iss, n, "t", N, 0.02, 0.98, required=True)
        d = num_in(iss, n, "depth", N, 0.001, 0.06, required=True)
        num_in(iss, n, "width", N, 0.005, 0.3)
        enum_in(iss, n, "side", N, NOTCH_SIDES)
        if t is not None and d is not None and width and d > interp(width, t) * 0.85:
            iss.warn(N, "centik derinligi o noktadaki genisligin %85'inden fazla; bicak kopuk gorunur",
                     got=d, expected=f"< {interp(width, t) * 0.85:.3f}")
    vein = blade.get("vein")
    if isinstance(vein, dict):
        f0 = num_in(iss, vein, "from", f"{B}.vein", 0.0, 1.0)
        f1 = num_in(iss, vein, "to", f"{B}.vein", 0.0, 1.0)
        if f0 is not None and f1 is not None and f1 <= f0:
            iss.err(f"{B}.vein", "vein.to vein.from'dan buyuk olmali", got=[f0, f1])
        num_in(iss, vein, "width", f"{B}.vein", 0.0005, 0.03)

    frac = part.get("fracture", {"pattern": "none"})
    F = f"{P}.fracture"
    n_cuts = 0
    if not isinstance(frac, dict):
        iss.err(F, "nesne olmali", got=frac)
        frac = {"pattern": "none"}
    pat = enum_in(iss, frac, "pattern", F, FRACTURE_PATTERNS, default="shear")
    lo, hi = WEAPON_LIMITS["faultT"]
    if pat and pat != "none":
        cuts = frac.get("cuts")
        if cuts is not None:
            if not isinstance(cuts, list) or not cuts:
                iss.err(f"{F}.cuts", "bos olmayan t listesi olmali", got=cuts)
            else:
                n_cuts = len(cuts)
                for j, t in enumerate(cuts):
                    if not is_num(t) or not (lo <= t <= hi):
                        iss.err(f"{F}.cuts[{j}]", "fay hatti t degeri aralik disinda", expected=f"{lo}..{hi}", got=t,
                                hint="kabzaya cok yakin kesik balcagi, uca cok yakin kesik sivri ucu bozar")
                for j in range(1, len(cuts)):
                    if is_num(cuts[j]) and is_num(cuts[j - 1]) and cuts[j] <= cuts[j - 1]:
                        iss.err(f"{F}.cuts[{j}]", "fay hatlari kesin artan sirada olmali", expected=f"> {cuts[j - 1]}",
                                got=cuts[j], hint=f"sirala: {sorted(c for c in cuts if is_num(c))}")
                        break
                    if is_num(cuts[j]) and is_num(cuts[j - 1]) and cuts[j] - cuts[j - 1] < 0.06:
                        iss.warn(f"{F}.cuts[{j}]", "iki fay hatti 0.06'dan yakin: ince serit parca okunmaz",
                                 got=round(cuts[j] - cuts[j - 1], 3))
        else:
            cnt = num_in(iss, frac, "count", F, 1, 8, integer=True)
            n_cuts = int(cnt or 3)
            zone = frac.get("zone", [0.45, 0.92])
            if not (isinstance(zone, list) and len(zone) == 2 and all(is_num(z) for z in zone)):
                iss.err(f"{F}.zone", "[t0, t1] olmali", got=zone)
            elif not (lo <= zone[0] < zone[1] <= hi):
                iss.err(f"{F}.zone", "zone t0 < t1 ve ikisi de aralikta olmali", expected=f"{lo}..{hi}", got=zone)
        num_in(iss, frac, "tilt", F, -80, 80)
        num_in(iss, frac, "tiltJitter", F, 0, 30)
        num_in(iss, frac, "gap", F, 0.0, 0.05)
        num_in(iss, frac, "restStep", F, 0.0, 0.05)
        dr = num_in(iss, frac, "drift", F, 0.01, 0.30)
        sp = num_in(iss, frac, "spread", F, 0.0, 0.30)
        if dr is not None and sp is not None and dr + sp > WEAPON_LIMITS["maxDrift"][1]:
            iss.warn(F, "drift + spread toplami maxDrift ust sinirini (0.35 m) asabilir", got=round(dr + sp, 3),
                     hint="spread'i dusur")
        split = num_in(iss, frac, "split", F, 0, 8, integer=True)
        if split and split > n_cuts:
            iss.err(f"{F}.split", "bolunecek parca sayisi fay hatti sayisini asamaz", expected=f"<= {n_cuts}", got=split)
    guard = part.get("guard", {"type": "bar"})
    if isinstance(guard, dict):
        gt = enum_in(iss, guard, "type", f"{P}.guard", GUARD_TYPES)
        num_in(iss, guard, "span", f"{P}.guard", 0.0, 0.4)
        if gt == "halo" and isinstance(guard.get("arcs"), list):
            for j, a in enumerate(guard["arcs"]):
                if not (isinstance(a, list) and len(a) == 2 and all(is_num(x) for x in a) and a[0] < a[1]):
                    iss.err(f"{P}.guard.arcs[{j}]", "[baslangic, bitis] derece, baslangic < bitis", got=a)
    else:
        iss.err(f"{P}.guard", "nesne olmali", got=guard)
    grip = part.get("grip", {})
    G = f"{P}.grip"
    if not isinstance(grip, dict):
        iss.err(G, "nesne olmali", got=grip)
        grip = {}
    need_len = WEAPON_LIMITS["gripLengthTwoHand"] if hands >= 2 else WEAPON_LIMITS["gripLengthOneHand"]
    glen = grip.get("length", 0.18)
    if not is_num(glen):
        iss.err(f"{G}.length", "sayi olmali", got=glen)
        glen = 0.18
    elif glen < need_len:
        iss.err(f"{G}.length", ("iki el" if hands >= 2 else "tek el") + " tutusu icin kabza kisa",
                expected=f">= {need_len}", got=glen, hint=f"grip.length'i en az {need_len} yap")
    elif glen > 0.7:
        iss.err(f"{G}.length", "kabza cok uzun", expected="<= 0.7", got=glen)
    gr = grip.get("radius", 0.0135)
    rlo, rhi = WEAPON_LIMITS["gripRadius"]
    if not is_num(gr) or not (rlo <= gr <= rhi):
        iss.err(f"{G}.radius", "kabza ele sigmiyor", expected=f"{rlo}..{rhi}", got=gr,
                hint="0.0135 (tek el) / 0.0165 (iki el) iyi baslangic")
    num_in(iss, grip, "wrap", G, 0, 12, integer=True)
    anchor = grip.get("anchor", 0.07 if hands == 1 else 0.075)
    if not is_num(anchor) or not (0.01 <= anchor <= glen - 0.02):
        iss.err(f"{G}.anchor", "ana el (Grip) kabza tupunun ustunde olmali (kabza ustunden asagi mesafe)",
                expected=f"0.01..{round(glen - 0.02, 3)}", got=anchor)
        anchor = 0.07
    if hands >= 2:
        off = grip.get("offHand", min(glen - 0.05, anchor + 0.13))
        if not is_num(off):
            iss.err(f"{G}.offHand", "sayi olmali", got=off)
        else:
            if off > glen - 0.02:
                iss.err(f"{G}.offHand", "sol el (GripOff) kabzanin ucundan en az 2 cm icerde olmali",
                        expected=f"<= {round(glen - 0.02, 3)}", got=off, hint="grip.offHand'i kucult ya da grip.length'i uzat")
            if off - anchor < WEAPON_LIMITS["handSpacingMin"]:
                iss.err(f"{G}.offHand", "iki avuc ust uste biniyor (offHand - anchor)",
                        expected=f">= {WEAPON_LIMITS['handSpacingMin']}", got=round(off - anchor, 3),
                        hint=f"grip.offHand'i en az {round(anchor + 0.08, 3)} yap")
    elif "offHand" in grip:
        iss.warn(f"{G}.offHand", "tek elli silahta offHand kullanilmaz (GripOff uretilmez)")
    pommel = part.get("pommel", {})
    if isinstance(pommel, dict):
        enum_in(iss, pommel, "type", f"{P}.pommel", POMMEL_TYPES)
        num_in(iss, pommel, "size", f"{P}.pommel", 0.005, 0.08)
    orb = num_in(iss, part, "orbiters", P, 0, 8, integer=True) or 0
    cb = part.get("coreBlade", {})
    if isinstance(cb, dict):
        num_in(iss, cb, "scale", f"{P}.coreBlade", 0.1, 0.9)
        num_in(iss, cb, "thickness", f"{P}.coreBlade", 0.1, 1.0)
        num_in(iss, cb, "until", f"{P}.coreBlade", 0.3, 1.0)
    # Ucgen butcesi kaba risk tahmini (gercek sayim inspector'da)
    stations = int(st or 28)
    split = int((frac.get("split") or 0) if isinstance(frac, dict) else 0)
    risk = stations * (n_cuts + 1 + split) / 4 + orb * 30
    if stations >= 34 and (n_cuts + split >= 5 or orb >= 3) or risk > 300:
        iss.warn(P, "ucgen butcesi riski (parca basina 1500): istasyon, fay hatti, bolme ve orbiter sayisi yuksek",
                 got={"stations": stations, "cuts": n_cuts, "split": split, "orbiters": orb},
                 hint="blade.stations'i 26-30'a, orbiters'i 0-2'ye indir ya da split'i azalt")


def parse_at(at, timing):
    """'start'|'end'|'impact'|'<evre>:<0-1>' -> saniye. Hata: (None, mesaj)."""
    w, a, r = (timing.get(k, 0) for k in PHASES)
    if at == "start":
        return 0.0, None
    if at == "end":
        return w + a + r, None
    if at == "impact":
        return w, None
    if isinstance(at, str) and ":" in at:
        ph, _, frac = at.partition(":")
        try:
            u = float(frac)
        except ValueError:
            return None, f"'{frac}' sayi degil"
        if ph not in PHASES:
            return None, f"evre '{ph}' bilinmiyor ({PHASES})"
        if not (0.0 <= u <= 1.0):
            return None, f"evre kesri 0..1 olmali ({u})"
        base = {"windup": 0.0, "active": w, "recovery": w + a}[ph]
        dur = {"windup": w, "active": a, "recovery": r}[ph]
        return base + dur * u, None
    return None, "start, end, impact ya da <evre>:<0-1> olmali"


def find_weapon(weapon_id: str):
    """Silah manifesti (uretilmis) ya da tarifi."""
    m = GEN_WEAPONS / weapon_id / f"{weapon_id}.weapon.json"
    if m.is_file():
        return load_json(m), m
    s = SPECS / "weapons" / f"{weapon_id}.json"
    if s.is_file():
        return load_json(s), s
    return None, None


def validate_keys(iss, keys, K, timing, required=True):
    if not isinstance(keys, list) or not keys:
        if required:
            iss.err(K, "en az start, impact ve end anahtari olan liste gerekli")
        return []
    times = []
    for j, k in enumerate(keys):
        KP = f"{K}[{j}]"
        if not isinstance(k, dict):
            iss.err(KP, "nesne olmali", got=k)
            continue
        t, why = parse_at(k.get("at"), timing)
        if t is None:
            iss.err(f"{KP}.at", why, got=k.get("at"), hint="or. 'windup:0.75', 'impact', 'recovery:0.4'")
        g = k.get("grip")
        if not (isinstance(g, list) and len(g) == 3 and all(is_num(x) for x in g)):
            iss.err(f"{KP}.grip", "[sag, ileri, yukari] metre olmali", got=g)
        else:
            if not (-1.2 <= g[0] <= 1.2 and -1.2 <= g[1] <= 1.6 and 0.0 <= g[2] <= 2.4):
                iss.err(f"{KP}.grip", "tutus noktasi karakterin erisimi disinda", got=g,
                        expected="sag -1.2..1.2, ileri -1.2..1.6, yukari 0..2.4",
                        hint="kol boyu ~0.65 m, omuz ~1.45 m yukseklikte")
        num_in(iss, k, "az", KP, -360, 360, required=True)
        num_in(iss, k, "el", KP, -90, 90, required=True)
        num_in(iss, k, "roll", KP, -360, 360)
        if t is not None:
            times.append((t, j, k.get("at")))
    ats = [k.get("at") for k in keys if isinstance(k, dict)]
    n_imp = ats.count("impact")
    if n_imp != 1:
        iss.err(K, "tam bir 'impact' anahtari olmali (darbe ani = windup saniyesi)", expected=1, got=n_imp)
    if ats and ats[0] != "start":
        iss.err(f"{K}[0].at", "ilk anahtar 'start' olmali", got=ats[0])
    if ats and ats[-1] != "end":
        iss.err(f"{K}[-1].at", "son anahtar 'end' olmali", got=ats[-1])
    for (t0, j0, a0), (t1, j1, a1) in zip(times, times[1:]):
        if t1 <= t0 + 1e-6:
            iss.err(f"{K}[{j1}].at", "anahtar zamanlari kesin artan olmali", got=f"{a1} ({t1:.3f} sn)",
                    expected=f"> {a0} ({t0:.3f} sn)", hint="anahtarlari zaman sirasina diz; ayni ani iki kez yazma")
            break
    good = [k for k in keys if isinstance(k, dict)]
    if len(good) >= 2 and good[0].get("at") == "start" and good[-1].get("at") == "end":
        s, e = good[0], good[-1]
        try:
            dg = math.dist(s["grip"], e["grip"])
            daz = abs(((e["az"] - s["az"]) + 180) % 360 - 180)
            de = abs(e["el"] - s["el"])
            if dg > 0.01 or daz > 1 or de > 1:
                iss.err(f"{K}[-1]", "start ve end pozu eslesmeli (klip duruşa doner, kombo zinciri ve iptal bunu varsayar)",
                        got={"gripFark_m": round(dg, 3), "azFark": round(daz, 1), "elFark": round(de, 1)},
                        expected="grip <= 0.01 m, az/el <= 1 derece", hint="end anahtarina start'in grip/az/el degerlerini kopyala")
        except (KeyError, TypeError):
            pass
    return good


def validate_move(spec: dict, src: Path | None = None) -> Issues:
    iss = Issues()
    if spec.get("schema") != "tb.move/1":
        iss.err("schema", "sema adi hatali", expected="tb.move/1", got=spec.get("schema"))
    clip = spec.get("clip")
    layer = enum_in(iss, spec, "layer", "", MOVE_LAYERS, required=True)
    wt = spec.get("weaponType")
    if layer != "common":
        enum_in(iss, spec, "weaponType", "", WEAPON_TYPES, required=True)
    motion = enum_in(iss, spec, "motion", "", list(MOTION_TOKENS.values()), required=True)
    weapon_id = spec.get("weaponId")
    weapon, wsrc = (find_weapon(weapon_id) if isinstance(weapon_id, str) else (None, None))
    m = CLIP_RX.match(clip) if isinstance(clip, str) else None
    if not m:
        iss.err("clip", "klip adi ad kuralina uymuyor", got=clip,
                expected="Hero_<Hareket>[N] | Hero_<Tur>_<Hareket>[N] | Hero_<Tur>_<Hareket>[N]_<animationKey>",
                hint=f"hareket belirtecleri: {list(MOTION_TOKENS)}; or. Hero_Sword_RTL_fayhatti")
    else:
        ctype, tok, n, key = m.group("type"), m.group("tok"), m.group("n"), m.group("key")
        if src is not None and src.stem != clip:
            iss.warn("clip", "dosya adi klip adiyla ayni olmali", expected=f"{clip}.json", got=src.name)
        if motion and MOTION_TOKENS[tok] != motion:
            iss.err("motion", f"klip belirteci '{tok}' ile motion uyusmuyor", expected=MOTION_TOKENS[tok], got=motion)
        if layer == "common" and (ctype or key):
            iss.err("clip", "ortak katman klibi tur ya da anahtar tasimaz", expected="Hero_<Hareket>[N]", got=clip)
        if layer == "weaponType":
            if not ctype or key:
                iss.err("clip", "tur katmani klibi: Hero_<Tur>_<Hareket>[N]", got=clip)
        if layer == "weapon":
            if not ctype or not key:
                iss.err("clip", "bireysel katman klibi: Hero_<Tur>_<Hareket>[N]_<animationKey>", got=clip)
            if not weapon_id:
                iss.err("weaponId", "bireysel katman icin weaponId zorunlu")
            elif weapon is None:
                iss.err("weaponId", "silah bulunamadi (ne uretilmis manifest ne tarif)", got=weapon_id,
                        hint=f"once 'studio.py weapon build specs/weapons/{weapon_id}.json'")
            elif key and weapon.get("animationKey") != key:
                iss.err("clip", "klibin son parcasi silahin animationKey'i olmali", expected=weapon.get("animationKey"), got=key)
        if ctype and wt and ctype != wt:
            iss.err("clip", "klipteki tur ile weaponType uyusmuyor", expected=wt, got=ctype)
        if n and is_num(spec.get("comboStep")) and int(spec["comboStep"]) != int(n) - 1:
            iss.warn("comboStep", "klip numarasi N ile comboStep (0 tabanli) uyusmuyor", expected=int(n) - 1, got=spec["comboStep"])
    if weapon is not None and wt and weapon.get("weaponType") != wt:
        iss.err("weaponType", "silahin turuyle ayni olmali", expected=weapon.get("weaponType"), got=wt)
    num_in(iss, spec, "comboStep", "", 0, 9, required=True, integer=True)
    grip = enum_in(iss, spec, "grip", "", MOVE_GRIPS, required=True)
    if weapon is not None:
        hands = int(weapon.get("hands", 1))
        dual = len(weapon.get("parts", [])) == 2
        want = "dual" if dual else ("twoHand" if hands == 2 else "oneHand")
        if grip and grip != want:
            iss.err("grip", "silahin tutusuyla uyusmuyor", expected=want, got=grip)
    elif wt in DUAL_TYPES and grip and grip != "dual":
        iss.err("grip", f"{wt} icin grip 'dual' olmali", got=grip)

    timing = spec.get("timing")
    T = {}
    if not isinstance(timing, dict):
        iss.err("timing", "{windup, active, recovery, fps} gerekli")
    else:
        for k in PHASES:
            v = num_in(iss, timing, k, "timing", 0.001, 3.0, required=True, hint="saniye, > 0")
            T[k] = v or 0.0
        fps = num_in(iss, timing, "fps", "timing", 12, 120, required=True, integer=True)
        if fps and fps != 30:
            iss.warn("timing.fps", "sozlesme 30 fps ister", expected=30, got=fps)
        if T.get("windup") and not (MOVE_LIMITS["windupClamp"][0] <= T["windup"] <= MOVE_LIMITS["windupClamp"][1]):
            iss.warn("timing.windup", "Unity hiz carpani windup'i 0.04-0.40'a sikistirir; klip mekanik saatten sapar",
                     got=T["windup"], expected="0.04..0.40")
        if fps and T.get("active") and T["active"] * fps < 2:
            iss.warn("timing.active", "etkin evre 2 kareden kisa; super hizli bicak izi gorunmez", got=T["active"])
    mech = spec.get("mechanics")
    if not isinstance(mech, dict):
        iss.err("mechanics", "oyun verisinin kopyasi gerekli (arcDegrees, reach, impactLead, cancel)")
    else:
        num_in(iss, mech, "arcDegrees", "mechanics", 5, 360, required=True)
        num_in(iss, mech, "reach", "mechanics", 0.3, 5.0, required=True)
        num_in(iss, mech, "impactLead", "mechanics", 0.0, 0.5)
        canc = mech.get("cancel", {})
        if isinstance(canc, dict):
            for k, v in canc.items():
                if not is_num(v) or not (0.0 <= v <= 1.0):
                    iss.err(f"mechanics.cancel.{k}", "0..1 (evre kesri) olmali", got=v)
        st = mech.get("attackStep")
        if isinstance(st, dict):
            num_in(iss, st, "distance", "mechanics.attackStep", 0.0, 3.0)
            num_in(iss, st, "duration", "mechanics.attackStep", 0.0, 1.5)
            num_in(iss, st, "startAt01", "mechanics.attackStep", 0.0, 1.0)
    if T:
        keys = validate_keys(iss, spec.get("bladeKeys"), "bladeKeys", T)
        imp = next((k for k in keys if k.get("at") == "impact"), None)
        if imp and motion in ("SlashRightToLeft", "SlashLeftToRight") and is_num(imp.get("az")) and abs(imp["az"]) > 45:
            iss.warn("bladeKeys.impact.az", "yatay savurusta darbe ani azimutu ileriye (0) yakin olmali", got=imp["az"])
        offk = spec.get("offKeys", [])
        if grip == "dual":
            validate_keys(iss, offk, "offKeys", T)
        elif offk:
            iss.err("offKeys", "yalniz cift silahta (grip=dual) verilir; iki elli tutusta sol el GripOff'a cozulur",
                    got=f"{len(offk)} anahtar")
    for j, b in enumerate(spec.get("body", []) or []):
        if not isinstance(b, dict):
            iss.err(f"body[{j}]", "nesne olmali", got=b)
            continue
        bad = [k for k in b if k not in BODY_KEYS + ["at", "ease"]]
        if bad:
            iss.err(f"body[{j}]", "bilinmeyen govde anahtari", expected=BODY_KEYS, got=bad)
        if T and "at" in b and parse_at(b["at"], T)[0] is None:
            iss.err(f"body[{j}].at", parse_at(b["at"], T)[1], got=b["at"])
    style = spec.get("style", {})
    if isinstance(style, dict):
        for k in ("anticipation", "snap", "overshoot", "settle"):
            num_in(iss, style, k, "style", 0.0, 1.0)
        enum_in(iss, style, "stop", "style", ["hard", "soft"])
    return iss


def validate_any(path: Path):
    """(tur, tarif, Issues). tur: weapon | move | None."""
    try:
        spec = load_json(path)
    except FileNotFoundError:
        iss = Issues()
        iss.err("$", "dosya yok", got=posix(path))
        return None, None, iss
    except json.JSONDecodeError as exc:
        iss = Issues()
        iss.err("$", f"JSON okunamadi: satir {exc.lineno}, sutun {exc.colno}: {exc.msg}",
                hint="sonda fazla virgul, tirnaksiz anahtar ya da yorum satiri olabilir")
        return None, None, iss
    if not isinstance(spec, dict):
        iss = Issues()
        iss.err("$", "kok bir JSON nesnesi olmali")
        return None, None, iss
    schema = spec.get("schema")
    if schema == "tb.weapon/1" or (schema is None and "parts" in spec):
        return "weapon", spec, validate_weapon(spec, path)
    if schema == "tb.move/1" or (schema is None and "bladeKeys" in spec):
        return "move", spec, validate_move(spec, path)
    iss = Issues()
    iss.err("schema", "bilinmeyen tarif semasi", expected=["tb.weapon/1", "tb.move/1"], got=schema)
    return None, spec, iss


def fmt_issue(i: dict) -> str:
    s = f"  {'HATA ' if i['level'] == 'error' else 'UYARI'} {i['path']}: {i['msg']}"
    if "expected" in i:
        s += f" | beklenen: {json.dumps(i['expected'], ensure_ascii=False)}"
    if "got" in i:
        s += f" | gelen: {json.dumps(i['got'], ensure_ascii=False)}"
    if i.get("hint"):
        s += f"\n        oneri: {i['hint']}"
    return s


# ----------------------------------------------------------------------------
# Hamle denetimi (Blender'siz, .move.json'dan)
# ----------------------------------------------------------------------------
def inspect_move_manifest(man: dict) -> dict:
    spec = man.get("spec") if isinstance(man.get("spec"), dict) else man
    clip = man.get("clip") or spec.get("clip")
    timing = spec.get("timing", {})
    mech = spec.get("mechanics", {})
    met = man.get("metrics", {}) or {}
    rep = {"schema": "tb.inspect/1", "id": clip, "kind": "move", "checks": [], "ok": True, "tool": "studio.py",
           "generatedAt": now_iso(), "limits": MOVE_LIMITS}

    def chk(name, ok, value=None, limit=None, note="", level="error", hint=None):
        c = {"name": name, "ok": bool(ok), "value": value, "limit": limit, "note": note, "level": level}
        if hint and not ok:
            c["hint"] = hint
        rep["checks"].append(c)
        if level == "error" and not ok:
            rep["ok"] = False

    def need(key):
        if key not in met or met[key] is None:
            chk(f"olcum.{key}", False, None, "var", "manifest.metrics icinde olcum yok", hint="anim_factory bu olcumu yazmali")
            return None
        return met[key]

    w, a, r = (float(timing.get(k, 0) or 0) for k in PHASES)
    fps = int(man.get("fps") or timing.get("fps") or 30)
    length = float(man.get("length") or (w + a + r))
    chk("zaman.uzunluk", abs(length - (w + a + r)) <= 1.0 / fps + 1e-6, round(length, 4), round(w + a + r, 4),
        "klip = windup + active + recovery (+-1 kare)")
    inorm = man.get("impactNormalized")
    if inorm is None:
        chk("zaman.impactNormalized", False, None, "var", "manifestte yok")
        inorm = w / length if length else 0
    else:
        chk("zaman.impactNormalized", abs(inorm - w / max(length, 1e-6)) <= 0.5 / fps / max(length, 1e-6) + 1e-3,
            round(inorm, 4), round(w / max(length, 1e-6), 4), "darbe ani tam windup saniyesinde olmali")
    ifr = man.get("impactFrame")
    if ifr is not None:
        chk("zaman.impactFrame", abs(ifr - round(w * fps)) <= 1, ifr, round(w * fps), "+-1 kare")
    # Unity hiz carpani: HeroAnimatorDriver klibin darbe anini oyunun darbe anina hizalar
    # (speed = clip.length * impactNormalized / clamp(impactTime, 0.04, 0.40), sonra 0.75..8 araligina kistirir).
    mit = mech.get("impactTime")
    lo, hi = MOVE_LIMITS["impactTimeClamp"]
    slo, shi = MOVE_LIMITS["playbackSpeed"]
    if is_num(mit) and mit > 0:
        speed = length * inorm / min(max(float(mit), lo), hi)
        chk("unity.hizCarpani", slo <= speed <= shi, round(speed, 3), [slo, shi],
            f"clip.length*impactNormalized / clamp(mechanics.impactTime {mit}, {lo}, {hi}); bant disinda surucu kistirir, darbe ani kayar",
            hint="timing.windup'i mechanics.impactTime'in 0.75-8 kati araliginda tut")
        if not (lo <= float(mit) <= hi):
            chk("unity.darbeAniKistirma", False, mit, [lo, hi],
                "mekanik darbe ani surucunun hizalama araliginin disinda; klip kistirilmis ana hizalanir", level="warn")
    else:
        chk("unity.hizCarpani", True, None, [slo, shi],
            "mechanics.impactTime yok: hiz carpani hesaplanamadi (bilgi)", level="info")
    # Kabul esikleri (SOZLESMELER bolum 4)
    target_az = None
    for k in spec.get("bladeKeys", []):
        if isinstance(k, dict) and k.get("at") == "impact":
            target_az = k.get("az")
    v = need("azimuthAtImpact")
    if v is not None and target_az is not None:
        d = abs(((v - target_az) + 180) % 360 - 180)
        chk("kabul.darbeAzimutu", d <= MOVE_LIMITS["impactAzimuthDeg"], round(v, 2), f"{target_az} +-{MOVE_LIMITS['impactAzimuthDeg']}",
            f"fark {d:.1f} derece", hint="impact anahtarinin az degerini ya da onceki anahtarin yonunu duzelt; style.snap'i artir")
    # Hareket sinifina gore: yatay supurme / dikey inis / saplama (SOZLESMELER bolum 4)
    cls = met.get("motionClass") or MOVE_CLASS.get(spec.get("motion"), "other")
    arc = mech.get("arcDegrees")
    if cls == "horizontal":
        v = need("sweepDegreesInActive")
        if v is not None and arc:
            chk("kabul.supurme", v > MOVE_LIMITS["sweepRatioMin"] * arc, round(v, 1), f"> {MOVE_LIMITS['sweepRatioMin'] * arc:.1f}",
                f"yatay hareket: etkin evrede supurme arcDegrees ({arc}) degerinin %70'inden fazla olmali",
                hint="active:1.0 anahtarinin az degerini impact'ten daha uzaga tasi")
    elif cls == "vertical":
        v = need("elevationSwing")
        if v is not None:
            chk("kabul.dikeyInis", v >= MOVE_LIMITS["elevationSwingMin"], round(v, 1), f">= {MOVE_LIMITS['elevationSwingMin']}",
                "dikey hareket: kurulum sonu ile etkin evre sonu arasinda bicagin yukselis acisi degisimi (derece)",
                hint="kurulum anahtarinin el degerini yukselt ya da active:1.0 anahtarinin el degerini dusur")
        v = need("elevationAtImpact")
        if v is not None:
            chk("kabul.darbeHizasi", abs(v) <= MOVE_LIMITS["impactLevelDeg"], round(v, 1), f"+-{MOVE_LIMITS['impactLevelDeg']}",
                "dikey hareket: darbe karesinde bicak yataya yakin (uc hedef hizasina inmis) olmali",
                hint="impact anahtarinin el degerini 0'a yaklastir; yere carpis darbeden SONRAKI anahtarda olsun")
        chk("bilgi.supurme", True, met.get("sweepDegreesInActive"), None,
            "dikey harekette arcDegrees (yatay vurus yayi) olcutu uygulanmaz", level="info")
        if met.get("tipHeightAtImpact") is not None:
            chk("bilgi.darbeUcYuksekligi", True, met.get("tipHeightAtImpact"), None,
                "darbe karesinde bicak ucunun yerden yuksekligi (m)", level="info")
    elif cls == "thrust":
        v = need("gripAdvanceInActive")
        if v is not None:
            chk("kabul.saplamaIlerleyisi", v >= MOVE_LIMITS["thrustAdvanceMin"], round(v, 3), f">= {MOVE_LIMITS['thrustAdvanceMin']} m",
                "saplama: etkin evrede tutus noktasi ileri yonde ilerlemeli",
                hint="active:1.0 anahtarinin grip ileri (y) degerini impact'ten en az 0.25 m ileri tasi")
        chk("bilgi.supurme", True, met.get("sweepDegreesInActive"), None, "saplamada supurme olcutu uygulanmaz", level="info")
    else:
        chk("bilgi.supurme", True, met.get("sweepDegreesInActive"), None,
            "bu hareket turu icin supurme / dikey / saplama olcutu tanimli degil", level="info")
    v = need("tipSpeedPeakFrame")
    if v is not None:
        f0 = round(w * fps) - MOVE_LIMITS["tipPeakFramesTolerance"]
        f1 = round((w + a) * fps) + MOVE_LIMITS["tipPeakFramesTolerance"]
        chk("kabul.ucHizTepesi", f0 <= v <= f1, v, [f0, f1], "en yuksek uc hizi etkin evrede ya da hemen oncesinde (+-2 kare)",
            hint="kurulum anahtarlari arasindaki mesafeyi kisalt ya da style.anticipation'i dusur")
    v = need("footSlideMax")
    if v is not None:
        chk("kabul.ayakKaymasi", v < MOVE_LIMITS["footSlideMax"], round(v, 4), f"< {MOVE_LIMITS['footSlideMax']} m", "",
            hint="body.footL/footR kilitlerini ver ya da kalça hareketini azalt")
    v = need("gripErrorMax")
    if v is not None:
        chk("kabul.tutusHatasi", v < MOVE_LIMITS["gripErrorMax"], round(v, 4), f"< {MOVE_LIMITS['gripErrorMax']} m",
            "IK tutus noktasina ulasamadi", hint="grip noktalarini omuzdan en cok ~0.62 m uzakta tut")
    if spec.get("grip") in ("twoHand", "dual") or met.get("offGripErrorMax") is not None:
        v = need("offGripErrorMax")
        if v is not None:
            chk("kabul.solElTutusHatasi", v < MOVE_LIMITS["gripErrorMax"], round(v, 4), f"< {MOVE_LIMITS['gripErrorMax']} m")
    v = need("penetrationFrames")
    if v is not None:
        n = len(v) if isinstance(v, list) else int(v)
        chk("kabul.govdeKesme", n == 0, v, 0, "silahin govdeyi kestigi kare olmamali",
            hint="ilgili karedeki anahtarin grip'ini govdeden uzaklastir ya da el (yukseklik) degerini artir")
    v = need("wristBendMax")
    if v is not None:
        where = f" (kare {met['wristBendMaxFrame']})" if met.get("wristBendMaxFrame") is not None else ""
        chk("kabul.bilekBukulmesi", v <= MOVE_LIMITS["wristFailDeg"], round(v, 1), f"<= {MOVE_LIMITS['wristFailDeg']}",
            "bilek bukulmesi (derece)" + where,
            hint="tutus noktasini bicagin kenar yonunun tersine kaydir ya da style.wristSnap / wristCock degerini kucult")
        chk("kabul.bilekRahatligi", v <= MOVE_LIMITS["wristWarnDeg"], round(v, 1), f"<= {MOVE_LIMITS['wristWarnDeg']}",
            "bilek bukulmesi 45 derecenin altinda olmali (uyari)" + where, level="warn")
    if met.get("trueEdgeLeads") is not None:
        chk("kabul.gercekKenar", bool(met["trueEdgeLeads"]), met.get("edgeAlignErrorAtImpact"), 90.0,
            "darbede gercek keskin kenar kesis yonunde olmali; tek agizli silah sirtiyla kesmemeli", level="warn",
            hint="style.edge = x ver; kol ceviremiyorsa tutus noktasini degistir")
    v = met.get("reachAtImpact")
    if v is not None and mech.get("reach"):
        gap = float(mech.get("reach")) - float(v)
        chk("bilgi.erisim", True, round(v, 3), mech.get("reach"),
            f"gorsel erisim (kalca izdusumu -> bicak ucu, yatay); mekanik erisimle fark {gap:.2f} m. "
            "Hasar erisimi oyun verisindedir: bilgi, zorlanmaz", level="info")
    # Iptal pencereleri: klipte gorsel olarak anlamli mi
    track = man.get("bladeTrack") or []
    speeds = []
    for i in range(1, len(track)):
        try:
            speeds.append(math.dist(track[i]["tip"], track[i - 1]["tip"]) * fps)
        except (KeyError, TypeError):
            speeds = []
            break
    peak = max(speeds) if speeds else 0
    canc = mech.get("cancel", {}) or {}
    lines = []
    for k, v in canc.items():
        if not is_num(v):
            continue
        if k.startswith("windup"):
            t = w * v
        else:
            t = w + a + r * v
        fr = int(round(t * fps))
        rel_speed = (speeds[min(fr, len(speeds) - 1)] / peak) if speeds and peak else None
        s = f"{k}={v} -> {t:.3f} sn (kare {fr})"
        if rel_speed is not None:
            s += f", uc hizi tepenin %{rel_speed * 100:.0f}'i"
            if rel_speed > MOVE_LIMITS["cancelBladeSpeedWarn"]:
                s += " (bicak hala hizli: iptal gorsel olarak sert kesilir)"
            elif k.startswith("recovery") and rel_speed < 0.05:
                s += " (bicak durmus: pencere gorselle uyumlu)"
        lines.append(s)
    chk("bilgi.iptalPencereleri", True, lines or None, None,
        "iptal pencereleri klipte nereye dusuyor" + ("" if speeds else " (bladeTrack yok: hiz olculemedi)"), level="info")
    return rep


# ----------------------------------------------------------------------------
# Silah uretimi ve denetimi
# ----------------------------------------------------------------------------
def weapon_paths(wid: str):
    return {"assetDir": GEN_WEAPONS / wid, "manifest": GEN_WEAPONS / wid / f"{wid}.weapon.json",
            "workDir": WORK_WEAPONS / wid, "blend": WORK_WEAPONS / wid / f"{wid}.blend",
            "preview": PREVIEWS / "silahlar" / wid, "report": REPORTS / f"{wid}.inspect.json"}


def run_inspector(manifest: Path, blend: Path, report: Path, against: list[tuple[Path, Path]], log: Path, out):
    args = ["--kind", "weapon", "--manifest", manifest, "--blend", blend, "--out", report,
            "--mask-dir", blend.parent / "maske"]
    for cblend, cman in against:
        args += ["--compare", cblend]
    for cblend, cman in against:
        args += ["--compare-manifest", cman]
    res, _ = run_blender(BLENDER_DIR / "inspector.py", args, blend=blend, log=log, timeout=600, out=out)
    rep = load_json(report) if report.is_file() else None
    if rep is None:
        raise ToolError(f"inspector raporu yazilmadi: {report}", EXIT_TOOL, log)
    return rep


def same_type_peers(wid: str, wtype: str):
    peers = []
    if not GEN_WEAPONS.is_dir():
        return peers
    for d in sorted(GEN_WEAPONS.iterdir()):
        if d.name == wid:
            continue
        m = d / f"{d.name}.weapon.json"
        if not m.is_file():
            continue
        try:
            man = load_json(m)
        except (OSError, json.JSONDecodeError):
            continue
        b = Path(man.get("blend") or weapon_paths(d.name)["blend"])
        if man.get("weaponType") == wtype and b.is_file():
            peers.append((b, m))
    return peers


def failed_checks(rep: dict, level="error"):
    return [c for c in rep.get("checks", []) if not c.get("ok") and c.get("level") == level]


def build_weapon(spec_path: Path, out, stage_root: Path, preview=True, promote=True, allow_fail=False):
    """Dogrula -> uret (sahneleme) -> denetle -> gecerse terfi. Sonuc sozlugu."""
    kind, spec, iss = validate_any(spec_path)
    res = {"kind": "weapon", "spec": posix(spec_path), "validation": iss.items}
    if kind != "weapon" or iss.errors:
        res.update(ok=False, stage="validate", error="tarif dogrulamadan gecmedi" if kind == "weapon" else "silah tarifi degil")
        return res, EXIT_FAIL
    wid = spec["id"]
    P = weapon_paths(wid)
    if promote:
        guard_v1([P["manifest"]], v2=False)  # uretimden once: bos yere Blender calismasin
    stage = stage_root / wid
    if stage.exists():
        shutil.rmtree(stage)
    stage.mkdir(parents=True)
    sblend = stage / f"{wid}.blend"
    sprev = stage / "onizleme"
    args = ["--spec", spec_path.resolve(), "--out", stage, "--blend", sblend]
    args += ["--preview-dir", sprev] if preview else ["--no-preview"]
    res.update(id=wid, stageDir=posix(stage))
    try:
        fres, _ = run_blender(BLENDER_DIR / "weapon_factory.py", args, log=stage / "uretim.log", timeout=900, out=out)
    except ToolError as exc:
        res.update(ok=False, stage="build", error=str(exc), log=posix(exc.log) if exc.log else None)
        return res, exc.code
    smanifest = stage / f"{wid}.weapon.json"
    if not fres.get("ok") or not smanifest.is_file():
        res.update(ok=False, stage="build", error=f"weapon_factory basarisiz: {fres}", log=posix(stage / "uretim.log"))
        return res, EXIT_TOOL
    res["factory"] = fres
    man = load_json(smanifest)
    peers = same_type_peers(wid, man.get("weaponType"))
    # Rapor once sahnelemeye yazilir; yalniz terfi eden varligin raporu Docs/AssetStudio/raporlar'a gider.
    report = stage / f"{wid}.inspect.json"
    try:
        rep = run_inspector(smanifest, sblend, report, peers, stage / "denetim.log", out)
    except ToolError as exc:
        res.update(ok=False, stage="inspect", error=str(exc), log=posix(exc.log) if exc.log else None)
        return res, exc.code
    rep["stagedFrom"] = posix(stage)
    res.update(report=rel(report), inspectOk=rep["ok"], failed=failed_checks(rep), warnings=failed_checks(rep, "warn"),
               compare=rep.get("compare", []), totalTris=man.get("totalTris"))
    if not rep["ok"] and not allow_fail:
        rep["promoted"] = False
        save_json(report, rep)
        res.update(ok=False, stage="inspect", promoted=False,
                   error="denetim basarisiz; cikti Assets'e TASINMADI (sahnelemede duruyor)")
        return res, EXIT_FAIL
    if promote:
        promo = promote_weapon(wid, stage, man)
        rep["promoted"] = True
        rep["promotedTo"] = promo
        report = P["report"]
        res.update(promoted=True, outputs=promo, report=rel(report))
    save_json(report, rep)
    res["ok"] = rep["ok"]
    return res, EXIT_OK if rep["ok"] else EXIT_FAIL


def is_v2_spec(spec: dict) -> bool:
    """anim_factory.is_v2 ve weapon_factory ile ayni kural (solver metin de olabilir)."""
    try:
        solver = int(spec.get("solver", 1) or 1)
    except (TypeError, ValueError):
        raise ToolError(f"solver sayi degil: {spec.get('solver')!r}", EXIT_USAGE)
    return spec.get("schema") in ("tb.stance/1", "tb.weapon/2") or solver >= 2


def is_v2_manifest(man: dict) -> bool:
    return man.get("schema") in ("tb.weapon.manifest/2", "tb.stance.manifest/1") or is_v2_spec({"solver": man.get("solver", 1)})


def is_v1_path(path) -> bool:
    """Dondurulmus V1 klasorlerinin ici (V2_SOZLESMESI.md 4b). '..' , baglanti ve buyuk/kucuk harf cozulur."""
    full = os.path.normcase(os.path.realpath(str(path)))

    def inside(root: Path) -> bool:
        base = os.path.normcase(os.path.realpath(str(root)))
        return full == base or full.startswith(base + os.sep)

    return inside(GEN_WEAPONS) or (inside(ANIM_V2.parent) and not inside(ANIM_V2))


def guard_v1(targets, v2: bool):
    """Merkezi V1 korumasi. Yola bakar: dosya henuz YOKSA da V1 klasorune yazilmaz. V2 ciktisi hicbir kosulda, V1 ciktisi
    yalniz bilincli uretimde (TB_ALLOW_V1=1) V1 klasorune yazar."""
    frozen = [rel(t) for t in targets if is_v1_path(t)]
    if not frozen:
        return
    if v2:
        raise ToolError("V2 ciktisi V1 klasorune yazilamaz (sozlesme 4b): " + ", ".join(frozen[:4]), EXIT_FAIL)
    if os.environ.get("TB_ALLOW_V1") != "1":
        raise ToolError("V1 klasorune yazilmaz (sozlesme 4b): " + ", ".join(frozen[:4]) +
                        ". Bilincli V1 uretimi icin TB_ALLOW_V1=1", EXIT_FAIL)


OUTPUT_FLAGS = {"--out", "--out-dir", "--blend", "--preview-dir", "--preview-root", "--stage"}


def guard_args(args):
    """Blender/arac cagrisinin cikti yollari: V1 klasorune dogrudan yazan arguman hic calistirilmaz (ayri deger ve --ad=deger)."""
    items = [str(x) for x in args]
    paths = [items[i + 1] for i, x in enumerate(items[:-1]) if x in OUTPUT_FLAGS]
    paths += [x.split("=", 1)[1] for x in items if "=" in x and x.split("=", 1)[0] in OUTPUT_FLAGS]
    guard_v1(paths, v2=True)


def promote_weapon(wid: str, stage: Path, man: dict):
    P = weapon_paths(wid)
    guard_v1([P["assetDir"] / part["fbx"] for part in man.get("parts", [])] + [P["manifest"]],
             v2=is_v2_manifest(man))
    P["assetDir"].mkdir(parents=True, exist_ok=True)
    P["workDir"].mkdir(parents=True, exist_ok=True)
    files = []
    for part in man.get("parts", []):
        src = stage / part["fbx"]
        shutil.copy2(src, P["assetDir"] / part["fbx"])
        files.append(rel(P["assetDir"] / part["fbx"]))
    shutil.copy2(stage / f"{wid}.blend", P["blend"])
    man["blend"] = posix(P["blend"])
    save_json(P["manifest"], man)
    files.append(rel(P["manifest"]))
    known = {p["fbx"] for p in man.get("parts", [])}
    stale = [f.name for f in P["assetDir"].glob(f"{wid}_*.fbx") if f.name not in known]
    prev = None
    if (stage / "onizleme").is_dir():
        if P["preview"].exists():
            shutil.rmtree(P["preview"])
        shutil.copytree(stage / "onizleme", P["preview"])
        prev = rel(P["preview"])
    for logname in ("uretim.log", "denetim.log"):
        if (stage / logname).is_file():
            shutil.copy2(stage / logname, P["workDir"] / logname)
    return {"files": files, "blend": posix(P["blend"]), "preview": prev, "staleFbx": stale}


def inspect_weapon(wid: str, against: list[str], out):
    P = weapon_paths(wid)
    if not P["manifest"].is_file():
        return {"ok": False, "id": wid, "error": f"manifest yok: {rel(P['manifest'])}",
                "hint": f"once 'studio.py weapon build specs/weapons/{wid}.json'"}, EXIT_USAGE
    man = load_json(P["manifest"])
    blend = Path(man.get("blend") or P["blend"])
    if not blend.is_file():
        return {"ok": False, "id": wid, "error": f".blend yok: {posix(blend)}"}, EXIT_USAGE
    peers = []
    for oid in against:
        OP = weapon_paths(oid)
        if not OP["manifest"].is_file():
            return {"ok": False, "id": wid, "error": f"karsilastirma silahi yok: {oid}"}, EXIT_USAGE
        oman = load_json(OP["manifest"])
        peers.append((Path(oman.get("blend") or OP["blend"]), OP["manifest"]))
    try:
        rep = run_inspector(P["manifest"], blend, P["report"], peers, P["workDir"] / "denetim.log", out)
    except ToolError as exc:
        return {"ok": False, "id": wid, "error": str(exc), "log": posix(exc.log) if exc.log else None}, exc.code
    return {"ok": rep["ok"], "id": wid, "report": rel(P["report"]), "failed": failed_checks(rep),
            "warnings": failed_checks(rep, "warn"), "compare": rep.get("compare", []),
            "parts": {k: {"tris": v.get("tris"), "gameCamera": v.get("gameCamera")} for k, v in rep.get("parts", {}).items()}}, \
        EXIT_OK if rep["ok"] else EXIT_FAIL


def print_inspect(out: Out, res: dict):
    out.say(f"Denetim: {res.get('id')}  ->  {'GECTI' if res.get('ok') else 'GECMEDI'}")
    if res.get("report"):
        out.say(f"  rapor: {res['report']}")
    for c in res.get("failed", []):
        out.say(f"  HATA  {c['name']}: deger {json.dumps(c.get('value'), ensure_ascii=False)} | sinir {json.dumps(c.get('limit'), ensure_ascii=False)} {c.get('note', '')}")
        if c.get("hint"):
            out.say(f"        oneri: {c['hint']}")
    for c in res.get("warnings", []):
        out.say(f"  UYARI {c['name']}: deger {json.dumps(c.get('value'), ensure_ascii=False)} | sinir {json.dumps(c.get('limit'), ensure_ascii=False)}")
        if c.get("hint"):
            out.say(f"        oneri: {c['hint']}")
    for c in res.get("compare", []):
        out.say(f"  siluet IoU {c['against']}[{c['role']}] = {c['iou']} (esik < {c['threshold']}, "
                f"{'ayirt edilebilir' if c['distinct'] else 'COK BENZER'}{'' if c.get('sameType') else ', farkli tur'})")
    for role, p in (res.get("parts") or {}).items():
        gc = p.get("gameCamera") or {}
        out.say(f"  {role}: {p.get('tris')} ucgen | oyun kamerasinda ~{gc.get('lengthPx')} px boy, "
                f"bicak ~{gc.get('bladeWidthPxMedian')} px genis")


# ----------------------------------------------------------------------------
# Hamle uretimi
# ----------------------------------------------------------------------------
def move_paths(clip: str):
    return {"fbx": ANIM_OUT / f"{clip}.fbx", "manifest": ANIM_OUT / f"{clip}.move.json",
            "preview": PREVIEWS / "hamleler" / clip, "report": REPORTS / f"{clip}.inspect.json"}


def build_move(spec_path: Path, out, stage_root: Path, promote=True, allow_fail=False):
    peek = load_json(spec_path) if Path(spec_path).is_file() else {}
    if is_v2_spec(peek):
        return {"kind": "move", "spec": posix(spec_path), "ok": False, "stage": "route",
                "error": "V2 klip tarifi: 'studio.py anim build' ya da 'stance build' kullan (AstralV2/ altina yazar)"}, EXIT_USAGE
    kind, spec, iss = validate_any(spec_path)
    res = {"kind": "move", "spec": posix(spec_path), "validation": iss.items}
    if kind != "move" or iss.errors:
        res.update(ok=False, stage="validate", error="tarif dogrulamadan gecmedi" if kind == "move" else "hamle tarifi degil")
        return res, EXIT_FAIL
    clip = spec["clip"]
    res["id"] = clip
    if promote:
        guard_v1([move_paths(clip)["fbx"], move_paths(clip)["manifest"]], v2=False)  # uretimden once
    script = BLENDER_DIR / "anim_factory.py"
    missing = [rel(p) for p in (script, HERO_BLEND) if not p.is_file()]
    if missing:
        res.update(ok=False, stage="dependency", error="bagimlilik hazir degil: " + ", ".join(missing),
                   hint="anim_factory.py / tb_rig.py baska bir ajan tarafindan yaziliyor; hazir olunca yeniden calistir")
        return res, EXIT_DEP
    stage = stage_root / clip
    if stage.exists():
        shutil.rmtree(stage)
    stage.mkdir(parents=True)
    args = ["--spec", spec_path.resolve(), "--weapons-dir", WORK_WEAPONS, "--out-dir", stage,
            "--preview-dir", stage / "onizleme"]
    try:
        fres, _ = run_blender(script, args, blend=HERO_BLEND, log=stage / "uretim.log", timeout=1200, out=out)
    except ToolError as exc:
        res.update(ok=False, stage="build", error=str(exc), log=posix(exc.log) if exc.log else None)
        return res, exc.code
    sman = stage / f"{clip}.move.json"
    if not fres.get("ok") or not sman.is_file():
        res.update(ok=False, stage="build", error=f"anim_factory basarisiz: {fres}", log=posix(stage / "uretim.log"))
        return res, EXIT_TOOL
    man = load_json(sman)
    rep = inspect_move_manifest(man)
    rep["manifest"] = posix(sman)
    P = move_paths(clip)
    report = stage / f"{clip}.inspect.json"
    res.update(report=rel(report), inspectOk=rep["ok"], failed=failed_checks(rep), warnings=failed_checks(rep, "warn"))
    if not rep["ok"] and not allow_fail:
        rep["promoted"] = False
        save_json(report, rep)
        res.update(ok=False, stage="inspect", promoted=False, error="denetim basarisiz; klip Assets'e TASINMADI")
        return res, EXIT_FAIL
    if promote:
        guard_v1([P["fbx"], P["manifest"]], v2=is_v2_manifest(man))
        ANIM_OUT.mkdir(parents=True, exist_ok=True)
        shutil.copy2(stage / f"{clip}.fbx", P["fbx"])
        shutil.copy2(sman, P["manifest"])
        prev = None
        if (stage / "onizleme").is_dir():
            if P["preview"].exists():
                shutil.rmtree(P["preview"])
            shutil.copytree(stage / "onizleme", P["preview"])
            prev = rel(P["preview"])
        rep["promoted"] = True
        rep["promotedTo"] = {"files": [rel(P["fbx"]), rel(P["manifest"])], "preview": prev}
        report = P["report"]
        res.update(promoted=True, outputs=rep["promotedTo"], report=rel(report))
    save_json(report, rep)
    res["ok"] = rep["ok"]
    return res, EXIT_OK if rep["ok"] else EXIT_FAIL


def print_build(out: Out, res: dict):
    what = "Silah" if res.get("kind") == "weapon" else "Hamle"
    out.say(f"{what} uretimi: {res.get('id', res.get('spec'))}  ->  {'BASARILI' if res.get('ok') else 'BASARISIZ'} "
            f"(asama: {res.get('stage', 'tamam')})")
    for i in res.get("validation", []):
        out.say(fmt_issue(i))
    if res.get("error"):
        out.say(f"  {res['error']}")
    if res.get("hint"):
        out.say(f"  oneri: {res['hint']}")
    if res.get("log"):
        out.say(f"  gunluk: {res['log']}")
    if "inspectOk" in res:
        print_inspect(out, {"id": res.get("id"), "ok": res["inspectOk"], "report": res.get("report"),
                            "failed": res.get("failed", []), "warnings": res.get("warnings", []),
                            "compare": res.get("compare", [])})
    o = res.get("outputs")
    if o:
        out.say("  ciktilar:")
        for f in o.get("files", []):
            out.say(f"    {f}")
        if o.get("blend"):
            out.say(f"    {o['blend']}")
        if o.get("preview"):
            out.say(f"    onizleme: {o['preview']}")
        if o.get("staleFbx"):
            out.say(f"  UYARI manifestte olmayan eski FBX'ler: {o['staleFbx']} (elle kaldir)")


# ----------------------------------------------------------------------------
# doctor
# ----------------------------------------------------------------------------
def unity_processes():
    rc, txt = run_cmd(["powershell", "-NoProfile", "-Command",
                       "Get-CimInstance Win32_Process -Filter \"Name='Unity.exe'\" | "
                       "ForEach-Object { $_.ProcessId.ToString() + '|' + $_.CommandLine }"], timeout=25)
    procs = []
    if rc == 0:
        for line in txt.splitlines():
            if "|" in line:
                pid, _, cmd = line.partition("|")
                m = re.search(r'-projectpath\s+"?([^"]+?)"?(\s+-|$)', cmd, re.I)
                procs.append({"pid": int(pid) if pid.strip().isdigit() else pid,
                              "project": posix(m.group(1)) if m else None})
    return procs


def file_locked(path: Path) -> bool:
    if not path.exists():
        return False
    try:
        with open(path, "a"):
            return False
    except OSError:
        return True


def http_json(url, timeout=1.5):
    try:
        with urllib.request.urlopen(url, timeout=timeout) as r:  # yalniz yerel adresler
            return json.loads(r.read().decode("utf-8", errors="replace"))
    except Exception:  # noqa: BLE001
        return None


def find_exe(name, extra=()):
    p = shutil.which(name)
    if p:
        return p
    for c in extra:
        c = os.path.expandvars(c)
        if Path(c).is_file():
            return c
    return None


def probe_tools(out):
    tools = {}
    # Blender
    exe = blender_path()
    b = {"path": posix(exe), "found": Path(exe).is_file(), "source": "TB_BLENDER" if "TB_BLENDER" in os.environ else "varsayilan"}
    if b["found"]:
        rc, txt = run_cmd([exe, "--version"], timeout=60)
        m = re.search(r"Blender\s+(\d+\.\d+(?:\.\d+)?)", txt or "")
        b["version"] = m.group(1) if m else None
    tools["blender"] = b
    # Unity
    ver = None
    pv = REPO / "ProjectSettings/ProjectVersion.txt"
    if pv.is_file():
        m = re.search(r"m_EditorVersion:\s*(\S+)", pv.read_text(encoding="utf-8", errors="replace"))
        ver = m.group(1) if m else None
    uexe = os.environ.get("TB_UNITY") or (f"C:/Program Files/Unity/Hub/Editor/{ver}/Editor/Unity.exe" if ver else None)
    procs = unity_processes()
    real_lock = REPO / "Temp/UnityLockfile"
    real_norm = posix(REPO).lower().rstrip("/")
    real_procs = [p for p in procs if p["project"] and posix(p["project"]).lower().rstrip("/") == real_norm]
    tools["unity"] = {"projectVersion": ver, "path": posix(uexe) if uexe else None, "found": bool(uexe and Path(uexe).is_file()),
                      "processes": procs,
                      "realProject": {"path": posix(REPO), "lockfile": real_lock.exists(), "lockfileHeld": file_locked(real_lock),
                                      "editorOpen": bool(real_procs) or file_locked(real_lock)}}
    # Izole kopya
    iso = {"script": rel(ISOLATED), "scriptFound": ISOLATED.is_file(), "copy": posix(WORK / "unity/TempoBlade"),
           "copyExists": (WORK / "unity/TempoBlade/Assets").is_dir(), "baseline": (WORK / "unity/baseline.json").is_file()}
    if ISOLATED.is_file():
        rc, txt = run_cmd([sys.executable, str(ISOLATED), "status"], timeout=30)
        try:
            st = json.loads(txt[txt.index("{"):]) if "{" in txt else None
        except (ValueError, json.JSONDecodeError):
            st = None
        if st:
            iso.update(prepared=st.get("prepared"), synced=st.get("synced"), openInUnity=st.get("copy_open_in_unity"),
                       lastRun=st.get("last_run"), copyLibrary=st.get("copy_library"))
    iso["bridgeFound"] = BRIDGE_CS.is_file()
    tools["isolatedUnity"] = iso
    # Node
    node = find_exe("node")
    tools["node"] = {"path": posix(node) if node else None, "found": bool(node)}
    if node:
        rc, txt = run_cmd([node, "--version"])
        tools["node"]["version"] = (txt or "").strip() or None
    # GPU
    rc, txt = run_cmd(["nvidia-smi", "--query-gpu=name,memory.total,memory.used,driver_version",
                       "--format=csv,noheader,nounits"], timeout=20)
    gpu = {"found": False}
    if rc == 0 and txt.strip():
        f = [x.strip() for x in txt.strip().splitlines()[0].split(",")]
        if len(f) >= 3:
            gpu = {"found": True, "name": f[0], "vramMiB": int(float(f[1])), "usedMiB": int(float(f[2])),
                   "driver": f[3] if len(f) > 3 else None}
    tools["gpu"] = gpu
    # ComfyUI
    cu = {"path": posix(COMFY), "found": COMFY.is_dir()}
    if cu["found"]:
        root = COMFY / "ComfyUI"
        cn = root / "custom_nodes"
        cu["customNodes"] = sorted(d.name for d in cn.iterdir() if d.is_dir() and not d.name.startswith("__")) if cn.is_dir() else []
        ck = root / "models/checkpoints"
        cu["checkpoints"] = sorted(f.name for f in ck.iterdir() if f.suffix in (".safetensors", ".ckpt")) if ck.is_dir() else []
        cu["running"] = http_json("http://127.0.0.1:8188/system_stats") is not None
        names = " ".join(cu["customNodes"]).lower()
        cu["imageTo3DNodes"] = [n for n in ("trellis", "hunyuan3d", "hunyuan", "triposr", "instantmesh", "stable-fast-3d", "sf3d")
                                if n in names]
    tools["comfyui"] = cu
    # Ollama
    ol = find_exe("ollama", [r"%LOCALAPPDATA%\Programs\Ollama\ollama.exe"])
    tags = http_json("http://127.0.0.1:11434/api/tags")
    tools["ollama"] = {"path": posix(ol) if ol else None, "found": bool(ol), "running": tags is not None,
                       "models": [m.get("name") for m in (tags or {}).get("models", [])]}
    # AI CLI'lari
    for name, extra in (("codex", [r"%APPDATA%\npm\codex.cmd"]), ("agy", []), ("gemini", [r"%APPDATA%\npm\gemini.cmd"])):
        p = find_exe(name, extra)
        tools[name] = {"path": posix(p) if p else None, "found": bool(p)}
    return tools


# Uretim yontemi kayit defteri. Yeni yontem: bir sozluk ekle; check(tools) -> (bool, neden).
def _p_parametric(t):
    if not t["blender"]["found"]:
        return False, "Blender bulunamadi"
    if not (BLENDER_DIR / "weapon_factory.py").is_file():
        return False, "blender/weapon_factory.py yok"
    return True, f"Blender {t['blender'].get('version')} + weapon_factory.py; tarif (tb.weapon/1) -> FBX + manifest"


def _p_blade_first(t):
    if not t["blender"]["found"]:
        return False, "Blender bulunamadi"
    miss = [rel(p) for p in (BLENDER_DIR / "anim_factory.py", HERO_BLEND) if not p.is_file()]
    if miss:
        return False, "bagimlilik hazir degil: " + ", ".join(miss)
    return True, "Blender + anim_factory.py + hero_esik.blend; hamle tarifi (tb.move/1) -> FBX klip + manifest"


def _p_openai_image(t):
    script = TOOLS / "imagegen/tb-imagegen.mjs"
    if not t["node"]["found"]:
        return False, "Node bulunamadi"
    if not script.is_file():
        return False, "imagegen/tb-imagegen.mjs yok"
    b = budget_summary()
    if not b["ledgerFound"]:
        return False, f"butce defteri yok ({rel(LEDGER)}); defter olmadan ucretli cagri yapilmaz"
    if b["remainingUsd"] <= 0.0:
        return False, f"butce tavani doldu (harcanan {b['spentUsd']:.4f} / {b['ceilingUsd']:.2f} USD)"
    return True, (f"yalniz butce defteriyle (kalan {b['remainingUsd']:.4f} USD); ucretli; API anahtari denetlenmedi "
                  "(sirlar okunmaz); referans gorsel uretir, 3B model degil")


def _p_img3d(t):
    g = t["gpu"]
    vram = g.get("vramMiB", 0) if g.get("found") else 0
    nodes = (t["comfyui"] or {}).get("imageTo3DNodes") or []
    reasons = []
    if vram < 16000:
        reasons.append(f"{round(vram / 1024)} GB VRAM (TRELLIS v1 resmi en az 16 GB, TRELLIS.2 ~24 GB; Hunyuan3D 2.1 doku 21 GB)")
    if not nodes:
        reasons.append("kurulu model yok (ComfyUI'de TRELLIS/Hunyuan3D/TripoSR dugumu ya da agirligi yok)")
    reasons.append("Hunyuan3D lisansi AB/UK/G.Kore'yi disliyor (arastirma 07)")
    ok = vram >= 16000 and bool(nodes)
    return ok, "; ".join(reasons) if not ok else f"ComfyUI dugumleri: {nodes}"


def _p_t2m(t):
    g = t["gpu"]
    vram = g.get("vramMiB", 0) if g.get("found") else 0
    return False, (f"{round(vram / 1024)} GB VRAM (HY-Motion 1.0 26 GB / Lite 24 GB); acik agirlikli MoMask/MDM/T2M-GPT "
                   "HumanML3D/AMASS ile egitildi -> ticari kullanim yok; hicbir modelde silah/kabza/bicak ucu temsili yok "
                   "(arastirma 07 bolum 2). Yerine: blade-first-solver")


PROVIDERS = [
    {"id": "parametric-blender", "produces": "weapon", "paid": False, "check": _p_parametric},
    {"id": "blade-first-solver", "produces": "move", "paid": False, "check": _p_blade_first},
    {"id": "openai-image", "produces": "reference-image", "paid": True, "check": _p_openai_image},
    {"id": "image-to-3d-local", "produces": "mesh-draft", "paid": False, "check": _p_img3d, "placeholder": True},
    {"id": "text-to-motion-local", "produces": "move", "paid": False, "check": _p_t2m, "placeholder": True},
]


def cmd_doctor(a, out: Out):
    t = probe_tools(out)
    provs = []
    for p in PROVIDERS:
        ok, why = p["check"](t)
        provs.append({"id": p["id"], "produces": p["produces"], "paid": p["paid"], "available": ok, "reason": why,
                      "placeholder": p.get("placeholder", False)})
    real = t["unity"]["realProject"]
    iso = t["isolatedUnity"]
    unity_ready = iso["scriptFound"] and iso["copyExists"] and iso["bridgeFound"] and t["unity"]["found"]
    caps = {"weaponBuild": provs[0]["available"], "moveBuild": provs[1]["available"],
            "unityBatch": unity_ready,
            "unityBatchReason": "hazir" if unity_ready else "eksik: " + ", ".join(
                n for n, ok in (("isolated.py", iso["scriptFound"]), ("izole kopya", iso["copyExists"]),
                                ("AssetStudioBridge.cs", iso["bridgeFound"]), ("Unity.exe", t["unity"]["found"])) if not ok),
            "realProjectBatchAllowed": False,
            "realProjectNote": "gercek projeye karsi Unity batchmode calistirilmaz; izole kopya kullanilir"}
    data = {"command": "doctor", "repo": posix(REPO), "work": posix(WORK), "tools": t, "providers": provs, "capabilities": caps}
    out.say("Asset Studio doktor raporu")
    out.say(f"  depo: {posix(REPO)} | calisma alani: {posix(WORK)}")
    b = t["blender"]
    out.say(f"  Blender: {'VAR ' + str(b.get('version')) if b['found'] else 'YOK'} ({b['path']}, {b['source']})")
    u = t["unity"]
    out.say(f"  Unity: {u['projectVersion']} {'VAR' if u['found'] else 'YOK'} ({u['path']}); calisan Unity sureci: {len(u['processes'])}")
    out.say(f"  Gercek proje: editor {'ACIK (kilitli)' if real['editorOpen'] else 'kapali'}; UnityLockfile "
            f"{'var' if real['lockfile'] else 'yok'}{' ve tutuluyor' if real['lockfileHeld'] else ''}")
    out.say(f"  Izole kopya: {'var' if iso['copyExists'] else 'YOK'} ({iso['copy']}), taban {'var' if iso['baseline'] else 'yok'}, "
            f"isolated.py {'var' if iso['scriptFound'] else 'YOK'}, AssetStudioBridge.cs {'var' if iso['bridgeFound'] else 'YOK'}"
            + (f", son kosu: {iso['lastRun'].get('verdict')}" if iso.get("lastRun") else ""))
    out.say(f"  Node: {t['node'].get('version') or 'YOK'}")
    g = t["gpu"]
    out.say(f"  GPU: {g['name'] + ', ' + str(g['vramMiB']) + ' MiB VRAM (' + str(g['usedMiB']) + ' dolu)' if g['found'] else 'nvidia-smi yok'}")
    c = t["comfyui"]
    out.say(f"  ComfyUI: {'VAR' if c['found'] else 'YOK'}" + (f", calisiyor: {'evet' if c['running'] else 'hayir'}, "
            f"dugumler: {c['customNodes']}, checkpoint: {len(c['checkpoints'])}" if c["found"] else ""))
    o = t["ollama"]
    out.say(f"  Ollama: {'VAR' if o['found'] else 'YOK'}, calisiyor: {'evet' if o['running'] else 'hayir'}"
            + (f", modeller: {o['models']}" if o["models"] else ""))
    out.say("  AI CLI: " + ", ".join(f"{n} {'VAR' if t[n]['found'] else 'YOK'}" for n in ("codex", "agy", "gemini")))
    out.say("Uretim yontemleri:")
    for p in provs:
        out.say(f"  {p['id']:<22} {'kullanilabilir' if p['available'] else 'kullanilamaz'}"
                f"{' (ucretli)' if p['paid'] else ''}{' (yer tutucu)' if p['placeholder'] else ''}: {p['reason']}")
    out.say(f"Unity toplu islem (izole kopya): {caps['unityBatchReason']}")
    code = EXIT_OK if caps["weaponBuild"] else EXIT_DEP
    return out.done(data, code)


# ----------------------------------------------------------------------------
# validate / weapon / move / inspect komutlari
# ----------------------------------------------------------------------------
def cmd_validate(a, out: Out):
    results, worst = [], EXIT_OK
    for f in a.files:
        p = Path(f)
        kind, spec, iss = validate_any(p)
        ok = kind is not None and not iss.errors
        results.append({"file": posix(p), "kind": kind, "ok": ok, "errors": len(iss.errors), "warnings": len(iss.warnings),
                        "issues": iss.items})
        out.say(f"{'GECERLI ' if ok else 'GECERSIZ'} [{kind or '?'}] {posix(p)}  ({len(iss.errors)} hata, {len(iss.warnings)} uyari)")
        for i in iss.items:
            out.say(fmt_issue(i))
        if not ok:
            worst = EXIT_FAIL
    return out.done({"command": "validate", "results": results}, worst)


def run_script(script: Path, args: list, timeout: int, out) -> tuple[int, dict | None, str]:
    """Sistem Python'uyla calisan uretici (Blender'i kendi slot.py sirasina sokar). Son TB_RESULT satirini da okur."""
    guard_args(args or [])
    if not script.is_file():
        raise ToolError(f"bagimlilik hazir degil: {rel(script)} yok", EXIT_DEP)
    argv = [sys.executable, "-B", str(script)] + [str(x) for x in args]
    out.note(" ".join(argv[2:]))
    try:
        # Betik icindeki slot.py beklemesi de sureye girer.
        r = subprocess.run(argv, cwd=REPO, capture_output=True, text=True, encoding="utf-8", errors="replace",
                           timeout=timeout + SLOT_WAIT)
    except subprocess.TimeoutExpired:
        raise ToolError(f"zaman asimi: {script.name}", EXIT_TOOL)
    text = (r.stdout or "") + NL_JOIN + (r.stderr or "")
    result = None
    for line in text.splitlines():
        if line.startswith("TB_RESULT "):
            try:
                result = json.loads(line[len("TB_RESULT "):])
            except json.JSONDecodeError:
                pass
    return r.returncode, result, text


NL_JOIN = chr(10)


def v2_done(out: Out, command: str, rc: int, result: dict | None, text: str) -> int:
    """Cikis kodu ve varsa TB_RESULT birlikte basarili olmali."""
    ok = rc == 0 and (result is None or result.get("ok", True) is not False)
    out.say(f"{command}: {'BASARILI' if ok else 'BASARISIZ'} (cikis {rc})")
    tail = [line for line in text.splitlines() if line.strip()][-12:]
    if not ok:
        for line in tail:
            out.say("  " + line[:220])
    return out.done({"command": command, "ok": ok, "returncode": rc, "result": result, "tail": tail},
                    EXIT_OK if ok else EXIT_FAIL)


def cmd_v2_clip(a, out: Out):
    command = f"{a.cmd} {a.sub}"
    if a.sub == "inspect":
        target = Path(a.target)
        if not target.suffix:
            found = sorted(ANIM_V2.rglob(a.target + ".move.json"))
            target = found[0] if found else target
        if not target.is_file():
            raise ToolError(f"AstralV2 manifesti yok: {a.target}", EXIT_USAGE)
        man = load_json(target)
        failed = [c for c in man.get("acceptance", []) if not c.get("ok") and c.get("level", "error") == "error"]
        fbx = target.parent / (man.get("clip", "") + ".fbx")
        ok = man.get("ok") is True and not failed and fbx.is_file()
        out.say(f"{man.get('clip')}: {'GECTI' if ok else 'KALDI'} ({len(failed)} hata, FBX {'var' if fbx.is_file() else 'YOK'})")
        for c in failed:
            out.say(f"  {c.get('name')}: {c.get('value')} (sinir {c.get('limit')})")
        return out.done({"command": command, "ok": ok, "manifest": rel(target), "failed": failed}, EXIT_OK if ok else EXIT_FAIL)

    spec_path = Path(a.target)
    if not spec_path.is_file():
        raise ToolError(f"tarif yok: {spec_path}", EXIT_USAGE)
    spec = load_json(spec_path)
    wanted = "tb.stance/1" if a.cmd == "stance" else "tb.move/1"
    if spec.get("schema") != wanted or not is_v2_spec(spec):
        raise ToolError(f"{a.cmd} build {wanted} (anim icin solver 2) bekler, gelen: {spec.get('schema')} solver {spec.get('solver')}",
                        EXIT_USAGE)
    return build_v2_clip(spec_path, spec, command, out)


def build_v2_clip(spec_path: Path, spec: dict, command: str, out: Out):
    clip = str(spec.get("clip", ""))
    if not re.fullmatch(r"[A-Za-z0-9_]+", clip):
        raise ToolError(f"gecersiz klip adi: {clip!r}", EXIT_USAGE)
    enemy = clip.startswith("Enemy_")  # anim_v2.output_dir ile ayni kural
    target = ANIM_V2 / ("Enemy" if enemy else "Hero")
    guard_v1([target / f"{clip}.fbx", target / f"{clip}.move.json"], v2=True)
    target.mkdir(parents=True, exist_ok=True)
    log = WORK / "work/slice/studio" / (spec.get("clip", spec_path.stem) + ".log")
    result, _ = run_blender(BLENDER_DIR / "anim_factory.py",
                            ["--specs", spec_path.resolve(), "--weapons-dir", WORK_WEAPONS, "--out-dir", target,
                             "--preview-root", PREVIEWS / "hamleler"],
                            blend=HERO_BLEND, log=log, timeout=1800, out=out)
    ok = bool(result.get("ok"))
    out.say(f"{command}: {'BASARILI' if ok else 'BASARISIZ'}; gunluk {posix(log)}")
    return out.done({"command": command, "ok": ok, "result": result, "log": posix(log)}, EXIT_OK if ok else EXIT_FAIL)


def cmd_char(a, out: Out):
    if a.sub == "build":
        spec = Path(a.target)
        if not spec.is_file():
            raise ToolError(f"tarif yok: {spec}", EXIT_USAGE)
        script, args = BLENDER_DIR / "char_factory.py", ["--spec", spec.resolve(), "--stage", a.stage]
    else:
        manifest = GEN_CHARS / a.target / f"{a.target}.char.json"
        if not manifest.is_file():
            raise ToolError(f"karakter manifesti yok: {rel(manifest)}", EXIT_USAGE)
        script, args = BLENDER_DIR / "char_verify.py", ["--manifest", manifest]
    log = WORK / "work/slice/studio" / f"char_{a.sub}_{Path(a.target).stem}.log"
    result, _ = run_blender(script, args, log=log, timeout=5400, out=out)
    ok = bool(result.get("ok"))
    out.say(f"char {a.sub}: {'BASARILI' if ok else 'BASARISIZ'}; gunluk {posix(log)}")
    return out.done({"command": f"char {a.sub}", "ok": ok, "result": result, "log": posix(log)}, EXIT_OK if ok else EXIT_FAIL)


def cmd_env(a, out: Out):
    intent = Path(a.target)
    if not intent.is_file():
        raise ToolError(f"niyet dosyasi yok: {intent}", EXIT_USAGE)
    rc, result, text = run_script(BLENDER_DIR / "env_factory.py", ["all" if a.sub == "build" else "check", intent], 7200, out)
    return v2_done(out, f"env {a.sub}", rc, result, text)


def cmd_vfx(a, out: Out):
    """Unity izole kopyada: build tarifleri kurar, inspect gercek render denetimini alir."""
    rc, sync, err = isolated(["sync"], 1800)
    if rc != 0:
        out.say(f"HATA: sync basarisiz (cikis {rc}) {err}")
        return out.done({"command": f"vfx {a.sub}", "stage": "sync", "result": sync}, EXIT_TOOL)
    method = "VfxSetup.BuildAllBatch" if a.sub == "build" else "VfxShowcase.RenderAllBatch"
    rc, run, err = isolated(["run", "--method", method, "--expect-result", "--timeout", "1800"], 2400)
    out.say(f"vfx {a.sub}: {'BASARILI' if rc == 0 else 'BASARISIZ'} - {(run or {}).get('verdict')}")
    return out.done({"command": f"vfx {a.sub}", "run": run, "stderr": err if rc else ""},
                    EXIT_OK if rc == 0 else (EXIT_FAIL if rc == 4 else EXIT_TOOL))


def cmd_weapon_build(a, out: Out):
    spec = load_json(Path(a.spec)) if Path(a.spec).is_file() else {}
    if spec.get("schema") == "tb.weapon/2":
        if a.allow_fail:
            raise ToolError("V2 silahta --allow-fail yok: denetimden gecmeyen silah WeaponsV2'ye yazilmaz", EXIT_USAGE)
        rc, result, text = run_script(BLENDER_DIR / "weapon_run.py",
                                      [Path(a.spec).resolve()] + (["--fast"] if a.no_preview else []), 5400, out)
        return v2_done(out, "weapon build (V2)", rc, result, text)
    res, code = build_weapon(Path(a.spec), out, STAGING / "weapons", preview=not a.no_preview,
                             allow_fail=a.allow_fail)
    print_build(out, res)
    return out.done(dict(res, command="weapon build"), code)


def cmd_move_build(a, out: Out):
    spec = load_json(Path(a.spec)) if Path(a.spec).is_file() else {}
    if isinstance(spec, dict) and is_v2_spec(spec):
        if a.allow_fail:
            raise ToolError("V2 klipte --allow-fail yok", EXIT_USAGE)
        out.say("V2 tarifi: cikti AstralV2/ altina yonlendirildi (sozlesme 4b)")
        return build_v2_clip(Path(a.spec), spec, "move build (V2)", out)
    res, code = build_move(Path(a.spec), out, STAGING / "moves", allow_fail=a.allow_fail)
    print_build(out, res)
    return out.done(dict(res, command="move build"), code)


def cmd_inspect(a, out: Out):
    if a.kind == "weapon":
        res, code = inspect_weapon(a.target, a.against or [], out)
        if "error" in res:
            out.say(f"HATA: {res['error']}" + (f"\n  oneri: {res['hint']}" if res.get("hint") else ""))
        else:
            print_inspect(out, res)
        return out.done(dict(res, command="inspect weapon"), code)
    # hamle
    p = Path(a.target)
    if not p.suffix:
        p = move_paths(a.target)["manifest"]
    if not p.is_file():
        out.say(f"HATA: hamle manifesti yok: {posix(p)}")
        return out.done({"command": "inspect move", "error": f"manifest yok: {posix(p)}"}, EXIT_USAGE)
    man = load_json(p)
    rep = inspect_move_manifest(man)
    rep["manifest"] = posix(p)
    report = REPORTS / f"{rep['id']}.inspect.json" if a.report is None else Path(a.report)
    save_json(report, rep)
    res = {"id": rep["id"], "ok": rep["ok"], "report": rel(report), "failed": failed_checks(rep),
           "warnings": failed_checks(rep, "warn")}
    print_inspect(out, res)
    for c in rep["checks"]:
        if c["level"] == "info" or c["ok"]:
            v = c["value"]
            if isinstance(v, list):
                out.say(f"  {'bilgi' if c['level'] == 'info' else 'tamam'} {c['name']}:")
                for line in v:
                    out.say(f"      {line}")
            else:
                out.say(f"  {'bilgi' if c['level'] == 'info' else 'tamam'} {c['name']}: {v} (sinir {c['limit']})")
    return out.done(dict(res, command="inspect move", checks=rep["checks"]), EXIT_OK if rep["ok"] else EXIT_FAIL)


# ----------------------------------------------------------------------------
# unity
# ----------------------------------------------------------------------------
def isolated(args, timeout=3600):
    argv, waiting = [sys.executable, str(ISOLATED)] + args, 0
    if args and args[0] == "run":
        argv, waiting = slotted("heavy", argv)
    p = subprocess.run(argv, capture_output=True, text=True, encoding="utf-8",
                       errors="replace", timeout=timeout + waiting)
    data = None
    txt = p.stdout or ""
    if "{" in txt:
        try:
            data = json.loads(txt[txt.index("{"):])
        except json.JSONDecodeError:
            data = {"raw": txt[-2000:]}
    return p.returncode, data, (p.stderr or "")[-3000:]


def cmd_unity(a, out: Out):
    action = a.action
    if not ISOLATED.is_file():
        out.say(f"HATA: bagimlilik hazir degil: {rel(ISOLATED)} yok")
        return out.done({"command": f"unity {action}", "error": "isolated.py yok"}, EXIT_DEP)
    if action == "status":
        rc, data, err = isolated(["status"], 60)
        out.say(json.dumps(data, ensure_ascii=False, indent=2) if data else err)
        return out.done({"command": "unity status", "status": data}, EXIT_OK if rc == 0 else EXIT_TOOL)
    if action == "pull":
        rc, data, err = isolated(["pull"] + (["--dry-run"] if a.dry_run else []), 600)
        out.say(f"Izole kopyadan geri alma{' (deneme)' if a.dry_run else ''}: cikis {rc}")
        if data:
            key = "would_pull" if a.dry_run else "pulled"
            for f in data.get(key, []):
                out.say(f"  {f}")
            for c in data.get("conflicts", []):
                out.say(f"  CAKISMA {c['path']}: {c['note']}")
        return out.done({"command": "unity pull", "result": data, "stderr": err if rc else ""},
                        EXIT_OK if rc == 0 else (EXIT_FAIL if rc == 6 else EXIT_TOOL))
    method = {"import": "AssetStudioBridge.ImportAllBatch", "validate": "AssetStudioBridge.ValidateAllBatch"}[action]
    missing = []
    if not BRIDGE_CS.is_file():
        missing.append(rel(BRIDGE_CS))
    if not (WORK / "unity/TempoBlade/Assets").is_dir():
        missing.append("izole kopya (isolated.py prepare)")
    if missing:
        out.say("HATA: bagimlilik hazir degil: " + ", ".join(missing))
        return out.done({"command": f"unity {action}", "error": "bagimlilik hazir degil", "missing": missing}, EXIT_DEP)
    out.note("izole kopya esitleniyor (sync)")
    rc, sync, err = isolated(["sync"], 1800)
    if rc != 0:
        out.say(f"HATA: sync basarisiz (cikis {rc}) {err}")
        return out.done({"command": f"unity {action}", "stage": "sync", "result": sync, "stderr": err}, EXIT_TOOL)
    out.note(f"Unity batchmode (izole kopya): {method}")
    rc, run, err = isolated(["run", "--method", method, "--timeout", str(a.timeout), "--expect-result"], a.timeout + 120)
    ok = rc == 0
    out.say(f"Unity {action} (izole kopya): {'BASARILI' if ok else 'BASARISIZ'} - {(run or {}).get('verdict')}")
    for k in ("compile_errors", "exceptions"):
        for line in (run or {}).get(k, [])[:10]:
            out.say(f"  {line}")
    if ok and action == "import":
        out.say("  Gercek projeye almak icin: studio.py unity pull --dry-run, sonra unity pull")
    code = EXIT_OK if ok else (EXIT_FAIL if rc == 4 else EXIT_TOOL)
    return out.done({"command": f"unity {action}", "sync": sync, "run": run}, code)


# ----------------------------------------------------------------------------
# slice (Astral Fracture dilimi)
# ----------------------------------------------------------------------------
SLICE_PLAY = "AstralSlicePlaytest.StartBatch"
SLICE_REPORT = "Docs/AssetStudio/raporlar/slice-playtest.json"
# play ve perf ayni kosudur (perf olcumu kalabalik asamasinda T3'te alinir); render goruntu matrisi ve video karelerini ekler.
SLICE_ARGS = {"play": [], "perf": [], "render": ["-tbSliceShots", "-tbSliceVideo"]}


def cmd_slice(a, out: Out):
    action = a.action
    if not ISOLATED.is_file() or not (WORK / "unity/TempoBlade/Assets").is_dir():
        out.say("HATA: isolated.py ya da izole kopya yok")
        return out.done({"command": f"slice {action}", "error": "izole ortam hazir degil"}, EXIT_DEP)
    rc, sync, err = isolated(["sync"], 1800)
    if rc != 0:
        out.say(f"HATA: sync basarisiz (cikis {rc}) {err}")
        return out.done({"command": f"slice {action}", "stage": "sync", "result": sync, "stderr": err}, EXIT_TOOL)
    if action == "build":
        args = ["run", "--method", "AstralSliceBuilder.BuildBatch", "--expect-result", "--timeout", str(a.timeout)]
    else:
        args = ["run", "--method", SLICE_PLAY, "--no-quit", "--expect-result", "--timeout", str(a.timeout),
                "--", "-tbSlicePlay"] + SLICE_ARGS[action]
    out.note(f"Unity batchmode (izole kopya): slice {action}")
    rc, run, err = isolated(args, a.timeout + 120)
    out.say(f"slice {action}: {'BASARILI' if rc == 0 else 'BASARISIZ'} - {(run or {}).get('verdict')}")
    for key in ("compile_errors", "shader_errors", "exceptions"):
        for line in (run or {}).get(key, [])[:10]:
            out.say(f"  {line}")
    report = None
    report_path = WORK / "unity/TempoBlade" / SLICE_REPORT
    # Onceki kosunun raporu bu kosununki sanilmasin: yalniz bu kosu bir TB_RESULT satiri urettiyse okunur.
    if action != "build" and (run or {}).get("results") and report_path.is_file():
        report = load_json(report_path)
        for note in report.get("notes", []):
            out.say(f"  {note}")
        if action == "perf":
            out.say(json.dumps(report.get("perfCrowdT3"), ensure_ascii=False, indent=2))
        out.say(f"  Rapor (izole kopyada): {posix(report_path)}")
    if rc == 0 and action == "build":
        out.say("  Worktree'ye almak icin: studio.py unity pull --dry-run, sonra unity pull")
    code = EXIT_OK if rc == 0 else (EXIT_FAIL if rc == 4 else EXIT_TOOL)
    return out.done({"command": f"slice {action}", "run": run, "report": report, "stderr": err if rc else ""}, code)


# ----------------------------------------------------------------------------
# budget
# ----------------------------------------------------------------------------
def budget_summary():
    if not LEDGER.is_file():
        return {"ledgerFound": False, "ledger": rel(LEDGER), "ceilingUsd": BUDGET_CEILING, "spentUsd": 0.0,
                "remainingUsd": BUDGET_CEILING, "entries": 0}
    led = load_json(LEDGER)
    entries = led.get("entries", [])
    spent = 0.0
    by_status = {}
    for e in entries:
        if e.get("actualUsd") is not None:
            spent += float(e["actualUsd"])
        elif e.get("status") in ("reserved", "failed"):
            spent += float(e.get("estimateUsd") or 0)
        by_status[e.get("status")] = by_status.get(e.get("status"), 0) + 1
    ceiling = min(float(led.get("ceilingUsd") or BUDGET_CEILING), BUDGET_CEILING)
    return {"ledgerFound": True, "ledger": rel(LEDGER), "ceilingUsd": ceiling, "spentUsd": round(spent, 6),
            "remainingUsd": round(ceiling - spent, 6), "entries": len(entries), "byStatus": by_status,
            "reserved": [e.get("id") for e in entries if e.get("status") == "reserved"],
            "last": [{"id": e.get("id"), "at": e.get("at"), "status": e.get("status"),
                      "usd": e.get("actualUsd") if e.get("actualUsd") is not None else e.get("estimateUsd")}
                     for e in entries[-5:]]}


def cmd_budget(a, out: Out):
    b = budget_summary()
    if not b["ledgerFound"]:
        out.say(f"Butce defteri yok: {b['ledger']} (tavan {BUDGET_CEILING:.2f} USD, harcama yok)")
    else:
        out.say(f"Butce defteri: {b['ledger']}")
        out.say(f"  harcanan: {b['spentUsd']:.4f} USD | tavan: {b['ceilingUsd']:.2f} USD | kalan: {b['remainingUsd']:.4f} USD")
        out.say(f"  kayit: {b['entries']} {b['byStatus']}")
        if b["reserved"]:
            out.say(f"  UYARI yarim kalmis 'reserved' kayitlar (faturalanmis olabilir): {b['reserved']}")
        for e in b["last"]:
            out.say(f"    {e['at']} {e['id']} {e['status']} {e['usd']}")
    out.say("  (bu komut deftere yazmaz; ucretli cagri yalniz imagegen/tb-imagegen.mjs ile)")
    return out.done(dict(b, command="budget"), EXIT_OK)


# ----------------------------------------------------------------------------
# job
# ----------------------------------------------------------------------------
TR_MAP = str.maketrans("çğıöşüÇĞİÖŞÜ", "cgiosuCGIOSU")


def slug(text: str, maxlen=32) -> str:
    t = unicodedata.normalize("NFKD", text.translate(TR_MAP)).encode("ascii", "ignore").decode()
    words = re.findall(r"[a-z0-9]+", t.lower())[:5]
    s = "-".join(words)[:maxlen].strip("-")
    return s or "is"


def resolve_job(ref: str) -> Path:
    p = Path(ref)
    if (p / "job.json").is_file():
        return p
    if ref == "son":
        jobs = sorted(d for d in JOBS.iterdir() if (d / "job.json").is_file()) if JOBS.is_dir() else []
        if jobs:
            return jobs[-1]
    if JOBS.is_dir():
        hits = [d for d in JOBS.iterdir() if (d / "job.json").is_file() and (d.name == ref or ref in d.name)]
        if len(hits) == 1:
            return hits[0]
        if len(hits) > 1:
            raise ToolError(f"is adi belirsiz '{ref}': {[h.name for h in hits]}", EXIT_USAGE)
    raise ToolError(f"is bulunamadi: {ref} ({posix(JOBS)})", EXIT_USAGE)


def job_log(job: dict, step: str, msg: str, **extra):
    e = {"at": now_iso(), "step": step, "msg": msg}
    e.update(extra)
    job.setdefault("log", []).append(e)


def save_job(jdir: Path, job: dict):
    job["updated"] = now_iso()
    save_json(jdir / "job.json", job)


def compact_json(obj, indent=2):
    """Sayi ciftlerini tek satirda tutan okunur JSON."""
    s = json.dumps(obj, ensure_ascii=False, indent=indent)
    return re.sub(r"\[\s+([-\d.eE]+),\s+([-\d.eE]+)\s+\]", r"[\1, \2]", s)


def write_brief(jdir: Path, job: dict):
    kind = job["kind"]
    examples = sorted((SPECS / "weapons").glob("*.json"))
    ex_lines = "\n".join(f"- `{rel(e)}`" for e in examples)
    sample = ""
    for e in examples:
        if e.stem == "sword_kirik_akor":
            sample = compact_json(load_json(e))
    if not sample and examples:
        sample = compact_json(load_json(examples[0]))
    refs = "\n".join(f"- `{r['path']}`{'' if r['exists'] else ' (BULUNAMADI)'}" for r in job["refs"]) or "- (yok)"
    b = budget_summary()
    gen = sorted(d.name for d in GEN_WEAPONS.iterdir() if d.is_dir()) if GEN_WEAPONS.is_dir() else []
    py = "py -3" if os.name == "nt" else "python3"
    st = f"{py} {posix(TOOLS / 'studio.py')}"
    move_part = ""
    if kind in ("move", "set"):
        move_part = f"""
## Hamle tarifi ozeti (tb.move/1, "once bicak")

- Tam ornek: `{rel(CONTRACTS)}` bolum 4. Dosya adi = `clip` + `.json`.
- `clip`: ortak `Hero_<Hareket>[N]`, tur `Hero_<Tur>_<Hareket>[N]`, bireysel `Hero_<Tur>_<Hareket>[N]_<animationKey>`.
  Hareket belirtecleri: {', '.join(MOTION_TOKENS)} (RTL=SlashRightToLeft, LTR=SlashLeftToRight).
- `layer`: common | weaponType | weapon; `grip`: oneHand | twoHand (hands=2) | dual (iki parcali silah, `offKeys` zorunlu).
- `timing` saniye (> 0), `fps` 30; darbe ani tam `windup` saniyesinde. windup 0.04..0.40 disinda Unity klibi hizlandirir.
- `bladeKeys`: ilk `start`, son `end`, tam bir `impact`; zamanlar kesin artan (`windup:0.75`, `active:1.0`, `recovery:0.4`);
  `end` pozu `start` ile ayni (grip <= 1 cm, az/el <= 1 derece). Karakter uzayi: (sag, ileri, yukari) metre; az 0 = ileri, + = sag.
- `mechanics`: oyun verisinin kopyasi (arcDegrees, reach, impactLead, cancel 0..1). Hamle animasyonu mekanik saate uyar, tersi degil.
- Hamle uretimi su an: {'hazir' if (BLENDER_DIR / 'anim_factory.py').is_file() else 'HAZIR DEGIL (blender/anim_factory.py yok) - yalniz validate calisir'}.
"""
    text = f"""# Is ozeti (BRIEF): {job['id']}

Bu dosyayi studio.py uretti. Sen (AI ajani) istegi tarif JSON'una cevirirsin; uretim, denetim ve muhasebeyi studio.py yapar.

## Istek

> {job['request']}

- Tur: `{kind}` (weapon = silah tarifi `tb.weapon/1`, move = hamle tarifi `tb.move/1`, set = birden cok tarif)
- Referans gorseller:
{refs}
- Deneme siniri: varlik basina {job['maxAttempts']} deneme; asilirsa is `insan-karari-gerekli` olur ve durursun.

## Okunacaklar (bu sirayla)

1. Sanat yonu: `{rel(ART_BIBLE)}` (Astral Fracture; "Kabuk ve Oz": obsidyen kabuk, isiktan oz, fay hatlari)
2. Veri sozlesmeleri: `{rel(CONTRACTS)}` (bolum 2 silah, bolum 4 hamle; baglayicidir)
3. Ajan rehberi: `{rel(TOOLS / 'AJAN_REHBERI.md')}`
4. Ornek silah tarifleri (yeni bir silah bunlardan BIRINE benzememeli; siluet IoU < 0.72 olmali):
{ex_lines}
5. Uretilmis silahlar (Assets/_Project/Art/Generated/Weapons): {', '.join(gen) or '(yok)'}

## Adimlar

1. Istegi ve referanslari oku; bir tasarim fikri sec (identity.fikir + identity.hareketKimligi yaz).
2. Tarifi bu klasorde yaz: `{posix(jdir / 'specs')}/<id>.json` (silah) ya da `<klip>.json` (hamle).
3. Dogrula, hatalari duzelt:      `{st} validate {posix(jdir / 'specs')}/<id>.json`
4. Ise ekle:                       `{st} job add {job['id']} {posix(jdir / 'specs')}/<id>.json`
5. Uret ve denetle:                `{st} job run {job['id']}`
6. Basarisizsa job.json'daki `hints` alanina gore tarifi duzelt, 4-5'i tekrarla (degismemis tarif yeniden denenmez).
7. Bitince:                        `{st} job report {job['id']}` ve RAPOR.md'deki onizlemelere bak.

## Silah tarifi ozeti (tb.weapon/1)

- `id` kucuk harf/rakam/alt cizgi, `<tur>_<ad>` (Turkce harf yok). `animationKey` yalniz harf+rakam (or. `fayhatti`).
- `weaponType`: {', '.join(WEAPON_TYPES)}. DualBlades/DualSwords: iki parca (`main` + `off`), `hands: 1`.
- `hands: 2` (iki elli): kabza `grip.length >= {WEAPON_LIMITS['gripLengthTwoHand']}`, `grip.offHand - grip.anchor >= {WEAPON_LIMITS['handSpacingMin']}`, `grip.offHand <= grip.length - 0.02`.
- Tek el: `grip.length >= {WEAPON_LIMITS['gripLengthOneHand']}`. Her zaman `grip.radius` {WEAPON_LIMITS['gripRadius'][0]}..{WEAPON_LIMITS['gripRadius'][1]}.
- `blade.width/backWidth/thickness/spine`: `[[t, metre], ...]`, t 0..1 kesin artan; `width` t=1'de 0.
- `fracture.pattern`: {', '.join(FRACTURE_PATTERNS)}; `cuts` t degerleri {WEAPON_LIMITS['faultT'][0]}..{WEAPON_LIMITS['faultT'][1]} ve artan; `drift` ~0.05-0.12.
- `guard.type`: {', '.join(GUARD_TYPES)}; `pommel.type`: {', '.join(POMMEL_TYPES)}; `core.color`: violet | cyan.

{move_part}
## Butceler ve kabul esikleri (inspector)

- Parca basina en cok {WEAPON_LIMITS['trisPerPart']} ucgen (istasyon, fay hatti, split ve orbiter sayisi ucgeni artirir), en cok {WEAPON_LIMITS['materialSlots']} malzeme yuvasi ({', '.join(SLOTS)}), doku yok.
- Cerceveler Grip (kokende), BladeBase, BladeTip, EdgeRef (+ iki elde GripOff); BladeTip-Grip = manifest reach (+-0.01 m).
- maxDrift {WEAPON_LIMITS['maxDrift'][0]}..{WEAPON_LIMITS['maxDrift'][1]} m (kirilmasiz silahta 0 serbest).
- Ayni turden silahla yuz silueti IoU < {WEAPON_LIMITS['silhouetteIoUDistinct']} (uyari; benzerlik bir sanat yonu kararidir).
- Oyun kamerasi: {WEAPON_LIMITS['pxPerUnit1080p']} px/birim (1080p); bicak genisligi >= {WEAPON_LIMITS['minReadablePx']} px.
- Hamle: darbe azimutu +-{MOVE_LIMITS['impactAzimuthDeg']} derece; yatay hareket (RTL, LTR, Spin) etkin evrede supurme > %70 arcDegrees;
  dikey hareket (Overhead, Slam, Rising) kurulum sonu -> etkin sonu yukselis degisimi >= {MOVE_LIMITS['elevationSwingMin']:.0f} derece ve darbe karesinde bicak
  yataya +-{MOVE_LIMITS['impactLevelDeg']:.0f} derece; saplama (Thrust, Lunge) etkin evrede tutus >= {MOVE_LIMITS['thrustAdvanceMin']} m ileri; uc hizi tepesi etkin
  evrede (+-2 kare); ayak kaymasi < 1 cm; tutus hatasi < 2 cm; govde kesme karesi yok; bilek bukulmesi < {MOVE_LIMITS['wristWarnDeg']:.0f} derece (uyari),
  > {MOVE_LIMITS['wristFailDeg']:.0f} basarisiz; Unity hiz carpani {MOVE_LIMITS['playbackSpeed'][0]}..{MOVE_LIMITS['playbackSpeed'][1]} (klip darbe ani / mechanics.impactTime). Gorsel erisim bilgidir.

## Ornek silah tarifi

```json
{sample}
```

## Kurallar

- Ucretli cagri: yalniz `Tools/AssetStudio/imagegen/tb-imagegen.mjs` ile ve defterle. Kalan butce: {b['remainingUsd']:.4f} / {b['ceilingUsd']:.2f} USD. Tavani asacaksan DUR, insana sor.
- Korunan dosyalara dokunma: Player.prefab, Scenes/*.unity, TextMesh Pro, Packages/manifest.json, ProjectSettings, ArtSource/**/*.blend (kaydetme).
- Gercek projede Unity batchmode calistirma; Unity islemleri `studio.py unity import` (izole kopya) ile.
- Insana sor: sanat yonu karari (or. siluet cok benzer ve fark etmek kimligi degistirir), butce tavani, {job['maxAttempts']} basarisiz deneme, korunan dosya gereksinimi.
"""
    (jdir / "BRIEF.md").write_text(text, encoding="utf-8")


def cmd_job(a, out: Out):
    try:
        return JOB_CMDS[a.job_cmd](a, out)
    except ToolError as exc:
        out.say(f"HATA: {exc}")
        return out.done({"command": f"job {a.job_cmd}", "error": str(exc)}, exc.code)


def job_new(a, out: Out):
    ts = _dt.datetime.now().strftime("%Y%m%d-%H%M%S")
    jid = f"{ts}-{slug(a.name or a.request)}"
    jdir = JOBS / jid
    (jdir / "specs").mkdir(parents=True, exist_ok=False)
    refs = [{"path": posix(Path(r).resolve()), "exists": Path(r).is_file()} for r in (a.ref or [])]
    job = {"schema": "tb.job/1", "id": jid, "created": now_iso(), "request": a.request, "kind": a.kind,
           "refs": refs, "status": "tarif-bekleniyor", "maxAttempts": a.max_attempts, "assets": [], "log": []}
    job_log(job, "new", "is olusturuldu")
    write_brief(jdir, job)
    save_job(jdir, job)
    out.say(f"Is olusturuldu: {jid}")
    out.say(f"  klasor: {posix(jdir)}")
    out.say(f"  ajan ozeti: {posix(jdir / 'BRIEF.md')}")
    for r in refs:
        if not r["exists"]:
            out.say(f"  UYARI referans bulunamadi: {r['path']}")
    return out.done({"command": "job new", "job": jid, "dir": posix(jdir), "brief": posix(jdir / "BRIEF.md"),
                     "refs": refs}, EXIT_OK)


def job_add(a, out: Out):
    jdir = resolve_job(a.job)
    job = load_json(jdir / "job.json")
    src = Path(a.spec)
    kind, spec, iss = validate_any(src)
    for i in iss.items:
        out.say(fmt_issue(i))
    if kind is None or iss.errors:
        out.say(f"EKLENMEDI: tarif gecersiz ({len(iss.errors)} hata). Duzeltip yeniden ekle.")
        return out.done({"command": "job add", "job": job["id"], "added": False, "issues": iss.items}, EXIT_FAIL)
    if job["kind"] in ("weapon", "move") and kind != job["kind"]:
        out.say(f"EKLENMEDI: bu is '{job['kind']}' turunde, tarif '{kind}'")
        return out.done({"command": "job add", "job": job["id"], "added": False, "error": "tur uyusmuyor"}, EXIT_USAGE)
    key = spec["id"] if kind == "weapon" else spec["clip"]
    dst = jdir / "specs" / f"{key}.json"
    if src.resolve() != dst.resolve():
        shutil.copy2(src, dst)
    sha = sha256_file(dst)
    asset = next((x for x in job["assets"] if x["key"] == key), None)
    if asset is None:
        asset = {"key": key, "kind": kind, "spec": posix(dst), "attempts": 0, "status": "bekliyor", "history": []}
        job["assets"].append(asset)
        job_log(job, "add", f"{key} eklendi", sha=sha[:12])
    else:
        if asset["status"] == "insan-karari-gerekli":
            out.say(f"UYARI {key} deneme sinirini asti; insan karari olmadan yeniden calistirilmaz")
        elif asset["status"] != "tamam":
            asset["status"] = "bekliyor"
        job_log(job, "add", f"{key} tarifi guncellendi", sha=sha[:12])
    asset["specSha"] = sha
    if job["status"] in ("tarif-bekleniyor", "duzeltme-bekleniyor", "tamam", "arac-hatasi"):
        job["status"] = "hazir"
    save_job(jdir, job)
    out.say(f"Eklendi: {key} ({kind}) -> {posix(dst)} | deneme {asset['attempts']}/{job['maxAttempts']}")
    return out.done({"command": "job add", "job": job["id"], "added": True, "key": key, "kind": kind,
                     "spec": posix(dst), "attempts": asset["attempts"], "warnings": iss.warnings}, EXIT_OK)


def fix_hints(res: dict):
    hints = []
    for i in res.get("validation", []):
        if i["level"] == "error":
            hints.append({"where": i["path"], "problem": i["msg"], "expected": i.get("expected"), "got": i.get("got"),
                          "hint": i.get("hint")})
    for c in res.get("failed", []):
        hints.append({"where": c["name"], "problem": c.get("note") or "denetim gecmedi", "expected": c.get("limit"),
                      "got": c.get("value"), "hint": c.get("hint")})
    if res.get("stage") in ("build", "dependency") and res.get("error"):
        hints.append({"where": res["stage"], "problem": res["error"], "hint": res.get("hint") or
                      f"gunluge bak: {res.get('log')}" if res.get("log") else res.get("hint")})
    return hints


def job_run(a, out: Out):
    jdir = resolve_job(a.job)
    job = load_json(jdir / "job.json")
    if a.max_attempts:
        job["maxAttempts"] = a.max_attempts
    maxa = job["maxAttempts"]
    if not job["assets"]:
        out.say("Iste tarif yok: once 'job add'.")
        return out.done({"command": "job run", "job": job["id"], "error": "tarif yok"}, EXIT_USAGE)
    job["status"] = "calisiyor"
    save_job(jdir, job)
    ran, code = [], EXIT_OK
    for asset in job["assets"]:
        key = asset["key"]
        if asset["status"] == "tamam":
            continue
        if asset["status"] == "insan-karari-gerekli" or asset["attempts"] >= maxa:
            asset["status"] = "insan-karari-gerekli"
            job["status"] = "insan-karari-gerekli"
            job_log(job, "run", f"{key}: deneme siniri ({maxa}) doldu; insan karari gerekli")
            out.say(f"DUR: {key} {asset['attempts']}/{maxa} denemede gecmedi. Insan karari gerekli.")
            code = EXIT_HUMAN
            break
        spec = Path(asset["spec"])
        sha = sha256_file(spec)
        last = asset["history"][-1] if asset["history"] else None
        if last and not last.get("ok") and last.get("counted", True) and last.get("specSha") == sha:
            job["status"] = "duzeltme-bekleniyor"
            job_log(job, "run", f"{key}: tarif son basarisiz denemeden beri degismedi; calistirilmadi")
            out.say(f"ATLANDI: {key} tarifi degismedi (son deneme basarisiz). Once hints'e gore duzelt ve 'job add'.")
            code = EXIT_FAIL
            break
        asset["attempts"] += 1
        n = asset["attempts"]
        out.say(f"Deneme {n}/{maxa}: {key} ({asset['kind']})")
        job_log(job, "run", f"{key}: deneme {n} basladi", sha=sha[:12])
        save_job(jdir, job)
        stage_root = jdir / "out" / f"deneme{n}"
        if asset["kind"] == "weapon":
            res, rc = build_weapon(spec, out, stage_root, preview=not a.no_preview)
        else:
            res, rc = build_move(spec, out, stage_root)
        print_build(out, res)
        entry = {"attempt": n, "at": now_iso(), "ok": bool(res.get("ok")), "stage": res.get("stage", "tamam"),
                 "exit": rc, "specSha": sha, "report": res.get("report"), "error": res.get("error"),
                 "failed": [c["name"] for c in res.get("failed", [])],
                 "warnings": [c["name"] for c in res.get("warnings", [])]}
        if res.get("outputs"):
            entry["outputs"] = res["outputs"]
        asset["history"].append(entry)
        asset["lastResult"] = entry
        ran.append({"key": key, "attempt": n, "ok": entry["ok"], "exit": rc})
        if res.get("ok"):
            asset["status"] = "tamam"
            asset["hints"] = []
            asset["outputs"] = res.get("outputs")
            asset["warnings"] = [{"where": c["name"], "got": c.get("value"), "expected": c.get("limit"),
                                  "hint": c.get("hint")} for c in res.get("warnings", [])]
            job_log(job, "run", f"{key}: deneme {n} BASARILI")
            continue
        asset["hints"] = fix_hints(res)
        if rc in (EXIT_DEP, EXIT_TOOL):
            # Arac/bagimlilik sorunu tarifin hatasi degil: deneme hakki yakilmaz.
            asset["attempts"] -= 1
            entry["counted"] = False
            asset["status"] = "arac-hatasi"
            job["status"] = "arac-hatasi"
            job_log(job, "run", f"{key}: arac/bagimlilik hatasi (deneme sayilmadi): {res.get('error')}")
            code = rc
            break
        if asset["attempts"] >= maxa:
            asset["status"] = "insan-karari-gerekli"
            job["status"] = "insan-karari-gerekli"
            job_log(job, "run", f"{key}: {n}. deneme de basarisiz; deneme siniri doldu, insan karari gerekli")
            out.say(f"DUR: {key} {n}/{maxa} denemede gecmedi. Insan karari gerekli; daha fazla denenmeyecek.")
            code = EXIT_HUMAN
        else:
            asset["status"] = "basarisiz"
            job["status"] = "duzeltme-bekleniyor"
            job_log(job, "run", f"{key}: deneme {n} basarisiz ({res.get('stage')}); duzeltme bekleniyor")
            out.say(f"Tarifi duzelt (job.json -> assets[{key}].hints) ve 'job add' + 'job run' ile yeniden dene "
                    f"({maxa - n} hak kaldi).")
            code = EXIT_FAIL
        break
    else:
        if all(x["status"] == "tamam" for x in job["assets"]):
            job["status"] = "tamam"
            job_log(job, "run", "tum varliklar tamam")
    save_job(jdir, job)
    out.say(f"Is durumu: {job['status']}")
    return out.done({"command": "job run", "job": job["id"], "status": job["status"], "ran": ran,
                     "assets": [{k: x.get(k) for k in ("key", "kind", "status", "attempts", "hints")} for x in job["assets"]]},
                    code)


def job_status(a, out: Out):
    jdir = resolve_job(a.job)
    job = load_json(jdir / "job.json")
    out.say(f"Is {job['id']}: {job['status']} (tur {job['kind']}, deneme siniri {job['maxAttempts']})")
    out.say(f"  istek: {job['request']}")
    for x in job["assets"]:
        out.say(f"  - {x['key']} [{x['kind']}] {x['status']} deneme {x['attempts']}/{job['maxAttempts']}")
        for h in x.get("hints", []) or []:
            out.say(f"      ipucu {h['where']}: {h['problem']} | beklenen {h.get('expected')} | gelen {h.get('got')}"
                    + (f" -> {h['hint']}" if h.get("hint") else ""))
    return out.done({"command": "job status", "job": job}, EXIT_OK)


def job_report(a, out: Out):
    jdir = resolve_job(a.job)
    job = load_json(jdir / "job.json")
    L = [f"# Is raporu: {job['id']}", "", f"- Istek: {job['request']}", f"- Tur: {job['kind']}",
         f"- Durum: **{job['status']}**", f"- Olusturma: {job['created']} | Son guncelleme: {job.get('updated')}",
         f"- Deneme siniri: {job['maxAttempts']}"]
    if job["refs"]:
        L.append("- Referanslar: " + ", ".join(f"`{r['path']}`" + ("" if Path(r["path"]).is_file() else " (BULUNAMADI)")
                                               for r in job["refs"]))
    L += ["", "## Varliklar", "", "| Varlik | Tur | Durum | Deneme | Denetim raporu |", "|---|---|---|---|---|"]
    for x in job["assets"]:
        lr = x.get("lastResult") or {}
        L.append(f"| `{x['key']}` | {x['kind']} | {x['status']} | {x['attempts']}/{job['maxAttempts']} | "
                 f"{('`' + lr['report'] + '`') if lr.get('report') else '-'} |")
    open_issues = []
    for x in job["assets"]:
        L += ["", f"### {x['key']}", ""]
        o = x.get("outputs")
        if o:
            L.append("Uretilenler:")
            L += [f"- `{f}`" for f in o.get("files", [])]
            if o.get("blend"):
                L.append(f"- `{o['blend']}`")
            if o.get("preview"):
                prev = REPO / o["preview"]
                L.append(f"- Onizleme klasoru: `{o['preview']}`")
                sheets = sorted(prev.glob("*_tabaka.png")) if prev.is_dir() else []
                for s in sheets:
                    L.append(f"- Onizleme tabakasi: `{rel(s)}`")
        L.append("")
        L.append("Denemeler:")
        for h in x.get("history", []):
            L.append(f"- {h['attempt']}. deneme ({h['at']}): {'BASARILI' if h['ok'] else 'BASARISIZ'}, asama {h['stage']}"
                     + (f", hatalar: {', '.join(h['failed'])}" if h.get("failed") else "")
                     + (f", uyarilar: {', '.join(h['warnings'])}" if h.get("warnings") else "")
                     + (f" - {h['error']}" if h.get("error") and not h["ok"] else "")
                     + (" (sayilmadi: arac hatasi)" if h.get("counted") is False else ""))
        for h in x.get("hints", []) or []:
            open_issues.append(f"`{x['key']}` {h['where']}: {h['problem']} (beklenen {h.get('expected')}, gelen {h.get('got')})"
                               + (f" -> {h['hint']}" if h.get("hint") else ""))
        for w in x.get("warnings", []) or []:
            open_issues.append(f"`{x['key']}` uyari {w['where']}: gelen {w.get('got')}, beklenen {w.get('expected')}"
                               + (f" -> {w['hint']}" if w.get("hint") else ""))
        if x["status"] == "insan-karari-gerekli":
            open_issues.append(f"`{x['key']}`: deneme siniri doldu; insan karari gerekli (tarif, esik ya da sanat yonu)")
    L += ["", "## Acik sorunlar", ""]
    L += [f"- {s}" for s in open_issues] or ["- yok"]
    L += ["", "## Gunluk", ""]
    L += [f"- {e['at']} [{e['step']}] {e['msg']}" for e in job.get("log", [])]
    path = jdir / "RAPOR.md"
    path.write_text("\n".join(L) + "\n", encoding="utf-8")
    out.say(f"Rapor yazildi: {posix(path)}")
    if not out.json_mode:
        print("\n".join(L))
    return out.done({"command": "job report", "job": job["id"], "report": posix(path), "status": job["status"],
                     "openIssues": open_issues}, EXIT_OK)


def job_list(a, out: Out):
    rows = []
    if JOBS.is_dir():
        for d in sorted(JOBS.iterdir()):
            if (d / "job.json").is_file():
                j = load_json(d / "job.json")
                rows.append({"id": j["id"], "status": j["status"], "kind": j["kind"], "assets": len(j["assets"])})
                out.say(f"  {j['id']}  {j['status']}  ({j['kind']}, {len(j['assets'])} varlik)")
    if not rows:
        out.say("Is yok.")
    return out.done({"command": "job list", "jobs": rows}, EXIT_OK)


JOB_CMDS = {"new": job_new, "add": job_add, "run": job_run, "status": job_status, "report": job_report, "list": job_list}


# ----------------------------------------------------------------------------
# Giris
# ----------------------------------------------------------------------------
class Parser(argparse.ArgumentParser):
    def error(self, message):
        self.print_usage(sys.stderr)
        sys.stderr.write(f"studio.py: hata: {message}\n")
        sys.exit(EXIT_USAGE)


def build_parser():
    ap = Parser(prog="studio.py", description="TempoBlade Asset Studio orkestratoru (--json: makine ciktisi)")
    sub = ap.add_subparsers(dest="cmd", required=True, parser_class=Parser)
    import production
    production.parser(sub)
    sub.add_parser("doctor", help="arac kesfi ve yetenek raporu")
    p = sub.add_parser("validate", help="tarif dogrula (tb.weapon/1, tb.move/1)")
    p.add_argument("files", nargs="+")
    p = sub.add_parser("weapon", help="silah islemleri")
    ws = p.add_subparsers(dest="sub", required=True, parser_class=Parser)
    q = ws.add_parser("build", help="dogrula -> uret -> denetle -> terfi")
    q.add_argument("spec")
    q.add_argument("--no-preview", action="store_true")
    q.add_argument("--allow-fail", action="store_true", help="denetim gecmese de Assets'e tasi (insan karariyla)")
    p = sub.add_parser("move", help="hamle islemleri")
    ms = p.add_subparsers(dest="sub", required=True, parser_class=Parser)
    q = ms.add_parser("build")
    q.add_argument("spec")
    q.add_argument("--allow-fail", action="store_true")
    p = sub.add_parser("inspect", help="denetim raporu (tb.inspect/1)")
    p.add_argument("kind", choices=["weapon", "move"])
    p.add_argument("target", help="silah id | klip adi ya da .move.json yolu")
    p.add_argument("--against", action="append", help="siluet karsilastirmasi icin diger silah id (tekrarlanabilir)")
    p.add_argument("--report", help="hamle raporu icin cikti yolu (varsayilan Docs/AssetStudio/raporlar/<klip>.inspect.json)")
    p = sub.add_parser("unity", help="izole Unity kopyasi uzerinden kopru")
    p.add_argument("action", choices=["import", "validate", "pull", "status"])
    p.add_argument("--dry-run", action="store_true")
    p.add_argument("--timeout", type=float, default=1800)
    for name, text in (("anim", "V2 hamle klibi (solver 2)"), ("stance", "V2 durus klibi (tb.stance/1)")):
        p = sub.add_parser(name, help=text)
        p.add_argument("sub", choices=["build", "inspect"])
        p.add_argument("target", help="build: tarif yolu | inspect: klip adi ya da .move.json")
    p = sub.add_parser("char", help="V2 karakter (tb.char)")
    p.add_argument("sub", choices=["build", "inspect"])
    p.add_argument("target", help="build: tarif yolu | inspect: karakter kimligi")
    p.add_argument("--stage", choices=["draft", "full"], default="draft")
    p = sub.add_parser("env", help="V2 cevre (niyet -> doku, kit, oda)")
    p.add_argument("sub", choices=["build", "inspect"])
    p.add_argument("target", help="niyet dosyasi (specs/environments/<sahne>.json)")
    p = sub.add_parser("vfx", help="V2 efekt ve goruntu (izole kopyada Unity)")
    p.add_argument("sub", choices=["build", "inspect"])
    p = sub.add_parser("slice", help="Astral Fracture dilimi (izole kopyada)")
    p.add_argument("action", choices=["build", "play", "render", "perf"])
    p.add_argument("--timeout", type=int, default=1800)
    p = sub.add_parser("job", help="is (job) akisi")
    js = p.add_subparsers(dest="job_cmd", required=True, parser_class=Parser)
    q = js.add_parser("new")
    q.add_argument("request")
    q.add_argument("--ref", action="append")
    q.add_argument("--kind", choices=["weapon", "move", "set"], default="weapon")
    q.add_argument("--name", help="klasor adi icin kisa ad")
    q.add_argument("--max-attempts", type=int, default=3)
    q = js.add_parser("add")
    q.add_argument("job")
    q.add_argument("spec")
    q = js.add_parser("run")
    q.add_argument("job")
    q.add_argument("--max-attempts", type=int)
    q.add_argument("--no-preview", action="store_true")
    for n in ("status", "report"):
        q = js.add_parser(n)
        q.add_argument("job")
    js.add_parser("list")
    sub.add_parser("budget", help="butce defteri ozeti (yazmaz)")
    return ap


def main(argv=None):
    try:
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    except (AttributeError, ValueError):
        pass
    argv = list(sys.argv[1:] if argv is None else argv)
    json_mode = "--json" in argv
    argv = [x for x in argv if x != "--json"]
    a = build_parser().parse_args(argv)
    out = Out(json_mode)
    try:
        if a.cmd == "production":
            import production
            return production.run(a, out)
        if a.cmd == "doctor":
            return cmd_doctor(a, out)
        if a.cmd == "validate":
            return cmd_validate(a, out)
        if a.cmd == "weapon":
            return cmd_weapon_build(a, out)
        if a.cmd == "move":
            return cmd_move_build(a, out)
        if a.cmd == "inspect":
            return cmd_inspect(a, out)
        if a.cmd == "unity":
            return cmd_unity(a, out)
        if a.cmd in ("anim", "stance"):
            return cmd_v2_clip(a, out)
        if a.cmd == "char":
            return cmd_char(a, out)
        if a.cmd == "env":
            return cmd_env(a, out)
        if a.cmd == "vfx":
            return cmd_vfx(a, out)
        if a.cmd == "slice":
            return cmd_slice(a, out)
        if a.cmd == "job":
            return cmd_job(a, out)
        if a.cmd == "budget":
            return cmd_budget(a, out)
    except ToolError as exc:
        out.say(f"HATA: {exc}")
        return out.done({"command": a.cmd, "error": str(exc), "log": posix(exc.log) if exc.log else None}, exc.code)
    return EXIT_USAGE


if __name__ == "__main__":
    sys.exit(main())
