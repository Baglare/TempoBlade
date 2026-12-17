"""CH-08. Asset Studio stüdyo ışığıyla sabit pozda gerçek kamera turu."""
from pathlib import Path
import sys
import subprocess
import json
import hashlib
import os
import math
import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import char_factory as factory
import char_preview as pv

ROOT = HERE.parents[2]
ART = ROOT / "Assets/_Project/Art/Generated/Characters"
SOURCE = ROOT / "ArtSource/Characters/CH"
WORK = Path(os.getenv("TB_STUDIO_WORK", "D:/TempoBladeStudio"))
JOB = WORK / "jobs" / sys.argv[sys.argv.index("--") + 1]
VIEWS = [*range(0, 360, 30), 45, "face"]


def read(p):
    return json.loads(p.read_text(encoding="utf-8-sig"))


def write(p, data):
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def load(path):
    bpy.ops.wm.open_mainfile(filepath=str(path))
    bpy.context.preferences.filepaths.save_version = 0
    return bpy.data.objects["Human.rig"], [o for o in bpy.data.objects if o.type == "MESH"]


def bind_images(base):
    for ob in bpy.data.objects:
        if ob.type != "MESH":
            continue
        for mat in ob.data.materials:
            for n in mat.node_tree.nodes:
                if n.type == "TEX_IMAGE" and n.image:
                    img = n.image
                    target = ART / base / "Textures" / Path(img.filepath).name
                    if not target.is_file():
                        raise FileNotFoundError(target)
                    img.filepath = str(target)


def save(path):
    path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(path), compress=True, relative_remap=False)
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_as_mainfile(filepath=str(path), compress=True)


def orbit(path, name, folder, form="base", tier=0, elite=False):
    dest = JOB / folder / name
    dest.mkdir(parents=True, exist_ok=True)
    digest = sha(path)
    stamp = dest / "orbit.json"
    if stamp.exists() and read(stamp)["sha"] == digest:
        return
    rig, objs = load(path)
    for o in objs:
        for mat in o.data.materials:
            for n in mat.node_tree.nodes:
                if n.type == "TEX_IMAGE" and n.image and not Path(bpy.path.abspath(n.image.filepath)).is_file():
                    raise FileNotFoundError(n.image.filepath)
    if folder == "before":
        m = read(ART / path.stem / (path.stem + ".char.json"))
        pv.set_modules(objs, m["modules"], form, tier, elite)
    pv.model_pose(rig)
    scene = pv.scene_setup(5, bg=(.019, .019, .032))
    devices = [d.name for d in bpy.context.preferences.addons["cycles"].preferences.devices if d.use]
    assert devices and scene.cycles.device == "GPU"
    scene.render.use_persistent_data = True
    scene.cycles.max_bounces = 2
    scene.cycles.use_denoising = True
    scene.view_settings.exposure = .5
    dg = bpy.context.evaluated_depsgraph_get()
    coords = [o.matrix_world @ v.co for o in objs if not o.hide_render
              for v in o.evaluated_get(dg).data.vertices]
    radius = max(math.hypot(v.x, v.y) for v in coords)
    low, high = min(v.z for v in coords), max(v.z for v in coords)
    scale = max(2.28, 1.07 * (high - low), 2.05 * radius * 560 / 448)
    for idx, yaw in enumerate(VIEWS):
        face = yaw == "face"
        pv.view(f"{idx:02}", 13 if face else yaw,
                (0, -.045, 1.746) if face else (0, 0, (high + low) / 2),
                .48 if face else scale, str(dest), (488, 488) if face else (448, 560))
    movie = dest / "orbit.mp4"
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", "6", "-i", str(dest / "%02d.png"),
                    "-frames:v", "12", "-pix_fmt", "yuv420p", "-crf", "15", str(movie)], check=True)
    details = json.loads(subprocess.check_output(["ffprobe", "-v", "error", "-select_streams", "v:0",
                         "-show_entries", "stream=duration,nb_frames", "-of", "json", str(movie)]))["streams"][0]
    assert int(details["nb_frames"]) == 12 and float(details["duration"]) == 2
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(movie), "-start_number", "0",
                    str(dest / "turn%02d.png")], check=True)
    write(stamp, dict(sha=digest, movie=sha(movie), gpu=devices, blender=bpy.app.version_string,
                      views=VIEWS, scale=scale, bounds=[low, high], **details))
    print("ORBIT", name, devices, flush=True)


def originals():
    for manifest in sorted(ART.glob("*/*.char.json")):
        m = read(manifest)
        base = m["id"]
        path = SOURCE / "Base" / (base + ".blend")
        if not path.exists():
            rig, objs = load(WORK / "work/character" / base / path.name)
            assert {o.name: factory.tb.tri_count(o) for o in objs} == {o["name"]: o["tris"] for o in m["modules"]}, base
            bind_images(base)
            save(path)
        for form in m["forms"]:
            name = base + ("_" + form if base == "hero_esik" else "")
            orbit(path, name, "before", form)


if __name__ == "__main__":
    if "before" in sys.argv:
        originals()
    else:
        for row in read(JOB / "plan.json"):
            k = row["id"]
            orbit(SOURCE / "Review" / (k + ".blend"), k, "after")
