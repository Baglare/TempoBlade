"""Asset Studio aday sürümleri. Mevcut fabrika çıktılarını oyun kataloğuna yazmadan paketler."""
import hashlib
import json
import math
import os
import re
import shutil
import subprocess
import tempfile
import uuid
import wave
from pathlib import Path

import studio as st
from unity.isolated import copy_locked

ROOT = st.WORK / "jobs/production"
KINDS = {"character", "weapon", "environment", "animation", "vfx", "sfx", "music"}
TRANSITIONS = {"draft": {"pending", "revision"}, "pending": {"approved", "revision"}}
SHELF = "Assets/StudioReview"


def require(ok, msg):
    if not ok:
        raise ValueError(msg)


def inside(root, name):
    path = (root / name).resolve()
    require(path.is_relative_to(root.resolve()) and path != root.resolve(), f"Kapsam dışı: {name}")
    return path


def key(value):
    require(re.fullmatch("[a-z][a-z0-9_]{1,62}", value) and
            not re.fullmatch("con|prn|aux|nul|com[1-9]|lpt[1-9]", value), f"Kimlik: {value}")
    return value


def asset_path(aid, version):
    require(type(version) is int and version > 0, "Pozitif sürüm gerekli")
    return inside(ROOT, f"{key(aid)}/v{version}")


def digest(root, names):
    return {name: st.sha256_file(inside(root, name)) for name in names}


def audio(src, dst, tech):
    # Ses bankası hiçbir zaman hedef değildir. FFmpeg yalnız yerel tek ses dosyasını çözer.
    require(src.suffix.lower() in {".wav", ".ogg", ".flac", ".mp3"}, "Ses biçimi")
    start, gain = tech["start"], tech["gainDb"]
    require(math.isfinite(start) and start >= 0 and -60 <= gain <= 6 and type(tech["loop"]) is bool,
            "Kırpma, seviye veya döngü geçersiz")
    duration = tech.get("duration")
    args = ["ffmpeg", "-v", "error", "-nostdin", "-n", "-protocol_whitelist", "file",
            "-i", str(src), "-ss", str(start)]
    if duration is not None:
        require(math.isfinite(duration) and duration > 0, "Süre geçersiz")
        args += ["-t", str(duration)]
    subprocess.run(args + ["-vn", "-af", f"volume={gain}dB", "-c:a", "pcm_s16le", str(dst)],
                   check=True, timeout=40)
    with wave.open(str(dst)) as sound:
        peak = 0
        while block := sound.readframes(32768):
            peak = max(peak, max(map(abs, memoryview(block).cast("h"))))
        require(0 < peak < 32767, "Sessiz veya kırpılmış örnek")
        tech.update(peakDb=round(20 * math.log10(peak / 32768), 3), rate=sound.getframerate(),
                    seconds=sound.getnframes() / sound.getframerate(), channels=sound.getnchannels())


def export_models(plan, name, out):
    """Üreticileri tek kullanımlık bir iş dizininde çalıştır. Canlı Assets'e terfi yok."""
    job = inside(st.WORK / "jobs", key(name))
    require(name != "production", "Ayrılmış iş adı")
    rows = [r for r in st.load_json(plan) if r["kind"] in {"weapon", "character", "environment"}]
    require(rows and len({r["id"] for r in rows}) == len(rows), "Boş veya yinelenen model")
    job.mkdir(parents=True)

    def blender(script, *args):
        result, rc = st.run_blender(st.BLENDER_DIR / script, args, log=job / (aid + "-" + script + ".log"),
                                    timeout=420, out=out)
        require(rc == 0 and result.get("ok", False), f"{aid} üretim hatası: {result}")

    # Ayrı Blender süreçleri bu yolları başlangıçta okur.
    os.environ["TB_STUDIO_WORK"] = job.as_posix()
    for row in rows:
        aid = key(row["id"])
        src = inside(st.REPO, row["source"])
        model = inside(job, row["model"])
        manifest = inside(job, row["manifest"])
        require(not model.exists() and not manifest.exists(), "Çıktı çakışması")
        if row["kind"] == "environment":
            module = model.stem
            require(re.fullmatch("[A-Za-z0-9_]+", module), "Modül adı")
            kit = manifest.parent
            require(model.parent == kit / "Models", "Kit yolu")
            model.parent.mkdir(parents=True, exist_ok=True)
            os.environ["TB_ENV_WORK"] = (job / "work" / aid).as_posix()
            os.environ["TB_ENV_KIT_DIR"] = kit.as_posix()
            result, rc = st.run_blender(st.BLENDER_DIR / "env_kit.py", ["module", module],
                                        log=job / (aid + ".log"), timeout=90, out=out)
            require(rc == 0 and result.get("written") == [module], "Modül dışa aktarılmadı")
        else:
            spec = st.load_json(src)
            require(key(spec["id"]) == aid, "Model ve tarif kimliği")
            inspection = inside(job, row["inspection"])
            if row["kind"] == "character":
                require(model.parent.name == aid, "Karakter klasörü")
                blender("char_factory.py", "--spec", src, "--stage", "full", "--out", model.parent.parent)
                blender("char_verify.py", "--manifest", manifest, "--report", inspection)
            else:
                model.parent.mkdir(parents=True, exist_ok=True)
                blend = model.parent / (aid + ".blend")
                blender("weapon_factory.py", "--spec", src, "--out", model.parent,
                        "--blend", blend, "--no-preview")
                blender("inspector.py", "--kind", "weapon", "--manifest", manifest, "--blend", blend,
                        "--out", inspection, "--mask-dir", model.parent / "maske")
        require(model.is_file() and manifest.is_file(), "FBX veya manifest üretilmedi")
    return str(job)


def prepare(row, job, folder):
    aid, kind, tech = key(row["id"]), row["kind"], row["technical"]
    require(kind in KINDS and isinstance(tech, dict) and tech and row["license"].strip()
            and row["references"] and row["dependencies"] and row["licenseStatus"] in {"pending", "cleared"}, f"Eksik sözleşme: {aid}")
    inputs = [row["source"], *row["references"], *row["dependencies"]]
    src = inside(st.REPO, row["source"])
    target = folder / "export"
    target.mkdir()
    if kind in {"sfx", "music"}:
        if kind == "sfx":
            ids = (st.REPO / "Assets/_Project/Scripts/Managers/AudioTypes.cs").read_text(encoding="utf-8-sig")
            event = tech["event"]
            match = re.search(r"^\s*" + re.escape(event) + r"\s*=\s*(\d+)\s*,?", ids, re.M)
            require(match and int(match[1]) and "Parry" not in event, "Geçersiz veya korunan olay")
            tech["eventId"] = int(match[1])
        audio(src, target / (aid + ".wav"), tech)
    elif kind in {"animation", "vfx"}:
        require(src.suffix == ".json" and src.name != "review.json", "Tarif .json olmalı")
        spec = st.load_json(src)
        if kind == "animation":
            require(spec["schema"] == "tb.move/1" and spec["timing"]["fps"] > 0 and
                    spec["timing"]["active"] > 0 and tech["rootMotion"] is False and
                    type(tech["loop"]) is bool and all(e["function"] and 0 <= e["time01"] <= 1
                                                       for e in tech["events"]), "Hamle zamanlaması veya olay")
        else:
            require(spec["schema"] == "tb.vfx/1" and 0 < spec["trail"]["life"] <= 2 and
                    0 <= spec["trail"]["opacity"] <= 1 and 0 <= spec["events"]["hit"]["shards"] <= 64,
                    "VFX bütçesi")
        shutil.copyfile(src, target / src.name)
    else:
        model = inside(job, row["model"])
        template = inside(st.REPO, row["template"])
        require(model.suffix.lower() == ".fbx" and template.suffix.lower() == ".fbx" and template.is_file(),
                "FBX ile hedef model adı eşleşmeli")
        inputs.extend([row["template"], row["template"] + ".meta"])
        raw = inside(job, row["manifest"])
        require(raw.suffix == ".json" and raw.name not in {"review.json", "inspection.json"}, "Manifest adı")
        man = st.load_json(raw)
        if kind != "environment":
            inspection = inside(job, row["inspection"])
            result = st.load_json(inspection)
            require(result["ok"] and result.get("id", man["id"]) == man["id"], "Fabrika denetimi")
            shutil.copyfile(inspection, target / "inspection.json")
        if kind == "environment":
            mod = next(m for m in man["modules"] if m["name"] == model.stem)
            require(tech["grid"] > 0 and tech["span"] % tech["grid"] == 0 and abs(mod["size"][0] - tech["span"]) < .03,
                    "Izgara açıklığı")
            tech.update(tris=mod["tris"], materials=mod["materials"], size=mod["size"])
        else:
            spec = st.load_json(src)
            require(man["id"] == aid and man["id"] == spec["id"] and not man.get("previewOnly"), "Model kimliği/taslak")
            if kind == "character":
                require(result["totalTris"] == man["totals"]["tris"] and result["skeleton"]["bones"] == 52
                        and not result["errors"], "Karakter denetim raporu")
                require(man["fbx"] == model.name and man["skeleton"] == "mixamorig52" and
                        man["totals"]["bones"] >= 52, "Karakter hiyerarşisi")
                tech.update(man["totals"], height=man["height"], scale=man["unityScale"])
            else:
                part = next(p for p in man["parts"] if p["object"] == model.stem)
                require(set(part["frames"]) >= {"Grip", "BladeBase", "BladeTip", "EdgeRef"} and
                        math.dist(part["frames"]["Grip"], [0, 0, 0]) < .001, "Tutuş çerçevesi")
                require(result["checks"] and any(c["name"] == part["role"] + ".ucgen" and
                        c["value"] == part["tris"] and c["ok"] for c in result["checks"]), "Silah denetim raporu")
                reach = man["mechanicalReach"]
                so = inside(st.REPO, tech["weaponSO"]).read_text(encoding="utf-8-sig")
                for field in ("range", "attackOffset"):
                    actual = re.search(r"^  " + field + r": (\S+)", so, re.M)
                    require(actual and abs(float(actual[1]) - reach[field]) < .0001, "WeaponSO menzili")
                require(re.search(r"^\s*weaponId: " + re.escape(tech["weaponId"]) + r"\s*$",
                                  so, re.M),
                        "WeaponSO kimliği")
                inputs.append(tech["weaponSO"])
                tech.update(tris=part["tris"], reach=part["reach"], materials=part["materials"],
                            preview=bool(man.get("fast")))
        require(type(tech["tris"]) is int and tech["tris"] > 0, "Geçersiz üçgen sayısı")
        if kind != "character":
            require(tech["tris"] <= tech["maxTris"], "Üçgen bütçesi")
        if "maxMaterials" in tech:
            slots = tech["materials"]
            require(0 < (len(slots) if isinstance(slots, list) else slots) <= tech["maxMaterials"],
                    "Malzeme bütçesi")
        shutil.copyfile(raw, target / raw.name)
        shutil.copyfile(model, target / model.name)
        # İnceleme kopyası, projenin ortak malzemelerini kullanır. GUID çakışmasını önle.
        meta = Path(str(template) + ".meta").read_text(encoding="utf-8-sig")
        if kind == "character":
            required_slots = [m["slot"] for m in man["materials"]]
        else:
            required_slots = tech["materials"]
        remapped = {name.strip() for name in re.findall(r"^      name: (.+)$", meta, re.M)}
        require(required_slots and set(required_slots) <= remapped, "Şablonda eksik malzeme yuvası")
        if kind == "character" and aid.startswith("ch_") and tech.get("textureLimit") == 1024:
            from ch_maps import limit_maps
            meta = limit_maps(st.REPO, row, template, meta, man, target, inputs)
        guid = uuid.uuid5(uuid.NAMESPACE_URL, f"tempoblade/{aid}/{row['version']}").hex
        meta, count = re.subn(r"^guid: [a-f0-9]{32}$", "guid: " + guid, meta, flags=re.M)
        require(count == 1 and "ModelImporter:" in meta, "Model meta")
        (target / (model.name + ".meta")).write_text(meta, encoding="utf-8")
    st.save_json(target / "review.json", dict(id=aid, kind=kind, version=row["version"],
                                             technical=tech, file=row.get("model", "").split("/")[-1]))
    row.update(schema="tb.production/1", state="draft", inputs=digest(st.REPO, inputs),
               exports=digest(target, sorted(p.name for p in target.iterdir())),
               unity=f"{SHELF}/{aid}/v{row['version']}")
    st.save_json(folder / "manifest.json", row)


def pack(plan, job):
    rows = st.load_json(plan)
    require(rows and len({r["id"] for r in rows}) == len(rows), "Boş veya yinelenen kimlik")
    ROOT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=ROOT) as tmp:
        pending = []
        for row in rows:
            dst = asset_path(row["id"], row["version"])
            dst.parent.mkdir(exist_ok=True)
            for old in dst.parent.glob("v*/manifest.json"):
                previous = st.load_json(old)
                require(previous["version"] < row["version"] and previous["kind"] == row["kind"],
                        f"Sürüm veya tür çakışması: {dst}")
            src = Path(tmp) / row["id"]
            src.mkdir()
            prepare(row, job, src)
            pending.append((src, dst))
        for src, dst in pending:
            src.rename(dst)  # Windows'ta mevcut dizini asla değiştirmez
    return [str(dst) for _, dst in pending]


def verify(folder):
    file = folder / "manifest.json"
    row = st.load_json(file)
    require(asset_path(row["id"], row["version"]) == folder and row["schema"] == "tb.production/1"
            and row["state"] == "draft" and row["unity"] == f"{SHELF}/{folder.parent.name}/{folder.name}",
            "Kimlik veya yol bozuk")
    require(digest(st.REPO, row["inputs"]) == row["inputs"], "Kaynak veya bağımlılık değişti")
    files = folder / "export"
    require(row["exports"] and digest(files, [p.name for p in files.iterdir()]) == row["exports"],
            "Dışa aktarım değişti")
    state = "draft"
    for path in sorted(folder.glob("review-*.json")):
        event = st.load_json(path)
        require(event["from"] == state and event["to"] in TRANSITIONS.get(state, set()) and
                event["sha256"] == st.sha256_file(file), "İnceleme zinciri bozuk")
        state = event["to"]
    return row, state


def review(folder, expected, new, reason):
    row, state = verify(folder)
    require(expected == state and new in TRANSITIONS.get(state, set()) and reason.strip(), "Durum çakışması")
    if new == "approved":
        require(not row["technical"].get("preview") and not row["technical"].get("suno") and
                row["licenseStatus"] == "cleared", "Taslak, Suno veya lisans incelemesi açık")
    with (folder / f"review-{1 if state == 'draft' else 2}.json").open("x", encoding="utf-8") as out:
        json.dump({"sha256": st.sha256_file(folder / "manifest.json"), "from": state,
                   "to": new, "reason": reason}, out, ensure_ascii=False, indent=2)


def send(folder):
    row, state = verify(folder)
    copy = (st.WORK / "unity/TempoBlade").resolve()
    require(copy != st.REPO and (copy.parent / "baseline.json").is_file() and
            "productName: TempoBlade_AstralTest\n" in (copy / "ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8")
            and not copy_locked(copy) and state in {"pending", "approved"}, "İzole proje veya durum uygun değil")
    dest = inside(copy, row["unity"])
    require(dest == copy / row["unity"], "Hedef yolu başka bir dizine yönlendirilmiş")
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists():
        require(digest(dest, row["exports"]) == row["exports"], "İnceleme kopyası farklı, yeni sürüm gerekli")
    else:
        with tempfile.TemporaryDirectory(dir=copy.parent) as tmp:
            stage = shutil.copytree(folder / "export", Path(tmp) / "assets")
            require(digest(stage, row["exports"]) == row["exports"], "Kopya doğrulanamadı")
            stage.rename(dest)
    return str(dest)

def parser(sub):
    p = sub.add_parser("production", help="Sürümlü inceleme paketleri")
    commands = p.add_subparsers(dest="action", required=True)
    export_cmd = commands.add_parser("export")
    export_cmd.add_argument("plan", type=Path)
    export_cmd.add_argument("name")
    pack_cmd = commands.add_parser("pack")
    pack_cmd.add_argument("plan", type=Path)
    pack_cmd.add_argument("job", type=Path)
    for name in ("verify", "review", "send"):
        cmd = commands.add_parser(name)
        cmd.add_argument("id")
        cmd.add_argument("version", type=int)
        if name == "review":
            cmd.add_argument("expected")
            cmd.add_argument("state")
            cmd.add_argument("reason")


def run(args, out):
    try:
        if args.action == "export":
            keys = ("TB_STUDIO_WORK", "TB_ENV_WORK", "TB_ENV_KIT_DIR")
            before = {k: os.environ.get(k) for k in keys}
            try:
                data = {"job": export_models(args.plan, args.name, out)}
            finally:
                for k, value in before.items():
                    if value is None:
                        os.environ.pop(k, None)
                    else:
                        os.environ[k] = value
        elif args.action == "pack":
            data = {"packages": pack(args.plan, args.job)}
        else:
            folder = asset_path(args.id, args.version)
            if args.action == "review":
                review(folder, args.expected, args.state, args.reason)
            row, state = verify(folder)
            data = {"id": row["id"], "version": row["version"], "state": state}
            if args.action == "send":
                data["copy"] = send(folder)
        out.say(json.dumps(data, ensure_ascii=False))
        return out.done(data, 0)
    except (ValueError, OSError, StopIteration, TypeError, KeyError, subprocess.SubprocessError, st.ToolError) as exc:
        message = str(exc) or "Manifestte beklenen parça bulunamadı"
        out.say(message)
        return out.done({"error": message}, st.EXIT_FAIL)
