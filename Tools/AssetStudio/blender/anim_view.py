"""TempoBlade Asset Studio - hareket halinde inceleme (MP4 + yogun kare tabakasi).

Her klip iki kameradan cizilir: 'on' (onden, hafif capraz) ve 'oyun' (oyun kamerasi, gercek
yere bakis acisi 37,5 derece). Her kareye numara, evre bandi ve olcum cubuklari basilir
(altta: uc hizi = mor, on kol burulmasi = turuncu); kareler hem MP4'e hem tabakaya gider.
"""
import math
import os
import shutil
import subprocess

import bpy
import numpy as np
from mathutils import Vector

import tb_common as tb
import tb_rig as tr

DIGITS = {
    "0": "111101101101111", "1": "010110010010111", "2": "111001111100111", "3": "111001111001111",
    "4": "101101111001001", "5": "111100111001111", "6": "111100111101111", "7": "111001001001001",
    "8": "111101111101111", "9": "111101111001111",
}
PHASE = {"windup": (0.55, 0.60, 0.72), "active": (1.0, 0.30, 0.30), "recovery": (0.25, 0.80, 0.90),
         "loop": (0.55, 0.36, 0.96), "blend": (0.95, 0.75, 0.2), "": (0.3, 0.3, 0.35)}
BAR_SPEED = (0.65, 0.45, 1.0)
BAR_TWIST = (1.0, 0.55, 0.15)

VIEW_DIRS = {"on": (0.45, 1.0, 0.16), "yan": (1.0, 0.08, 0.12), "arka": (0.4, -1.0, 0.3)}
GAME_PITCH = 37.5


def quick_render(scene, samples=8):
    for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            scene.render.engine = eng
            break
        except TypeError:
            continue
    ee = scene.eevee
    for attr, val in (("taa_render_samples", samples), ("use_raytracing", False)):
        if hasattr(ee, attr):
            try:
                setattr(ee, attr, val)
            except Exception:
                pass
    try:
        scene.view_settings.view_transform = 'Standard'
    except TypeError:
        pass


def boost_light(center):
    """Koyu kumaslar secilsin diye inceleme isigi (yalniz onizleme)."""
    if bpy.data.objects.get("TB_Inceleme"):
        return
    tb.add_light("TB_Inceleme", 'SUN', center + Vector((1.2, -3.0, 4.0)), 2.2, (0.95, 0.95, 1.0), target=center)
    tb.add_light("TB_IncelemeKenar", 'SUN', center + Vector((-2.5, 3.0, 2.0)), 2.0, (0.75, 0.6, 1.0), target=center)


def stamp(arr, frame, phase, impact, bars):
    h, w = arr.shape[:2]
    arr[h - 6:h, :, :3] = PHASE.get(phase, PHASE[""])
    if impact:
        arr[h - 13:h - 6, :, :3] = (1.0, 0.85, 0.2)
    scale, x = 4, 5
    text = str(frame)
    arr[h - 40:h - 14, 3:3 + 4 * scale * len(text) + 4, :3] *= 0.25
    for ch in text:
        bits = DIGITS.get(ch, "000000000000000")
        for r in range(5):
            for c in range(3):
                if bits[r * 3 + c] == "1":
                    y0 = h - (17 + (r + 1) * scale)
                    arr[y0:y0 + scale, x + c * scale:x + (c + 1) * scale, :3] = 1.0
        x += 4 * scale
    for i, (val, col) in enumerate(bars):
        y = 3 + i * 8
        arr[y:y + 6, 4:w - 4, :3] *= 0.35
        arr[y:y + 6, 4:4 + int((w - 8) * tr.clamp(val, 0.0, 1.0)), :3] = col
    return arr


def read_png(path):
    img = bpy.data.images.load(path, check_existing=False)
    w, h = img.size
    arr = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(arr)
    bpy.data.images.remove(img)
    return arr.reshape(h, w, 4)


def write_png(arr, path):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    h, w = arr.shape[:2]
    out = bpy.data.images.new("tb_out", width=w, height=h, alpha=True)
    out.pixels.foreach_set(arr.astype(np.float32).ravel())
    out.filepath_raw = path
    if path.lower().endswith(".jpg"):
        out.file_format = 'JPEG'
        out.save(quality=88)
    else:
        out.file_format = 'PNG'
        out.save()
    bpy.data.images.remove(out)


def sheet(tiles, path, columns, pad=3):
    th, tw = tiles[0].shape[:2]
    rows = math.ceil(len(tiles) / columns)
    s = np.zeros((rows * (th + pad) + pad, columns * (tw + pad) + pad, 4), dtype=np.float32)
    s[..., 3] = 1.0
    for i, t in enumerate(tiles):
        r, c = rows - 1 - i // columns, i % columns
        y, x = pad + r * (th + pad), pad + c * (tw + pad)
        s[y:y + th, x:x + tw] = t
    write_png(s, path)


def encode(tile_dir, pattern, path, fps):
    exe = shutil.which("ffmpeg")
    if not exe:
        return None
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    cmd = [exe, "-y", "-loglevel", "error", "-framerate", str(fps), "-i", os.path.join(tile_dir, pattern),
           "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "20", "-movflags", "+faststart", path]
    r = subprocess.run(cmd, capture_output=True, text=True)
    return path if r.returncode == 0 else None


def view_direction(space, view):
    if view == "oyun":
        a = math.radians(GAME_PITCH)
        flat = space.vec((0.55, 0.835, 0.0)).normalized()
        return flat * math.cos(a) + Vector((0, 0, math.sin(a)))
    return space.vec(VIEW_DIRS[view]).normalized()


def render_motion(scene, space, tag, out_dir, tile_dir, frames, phase_of, impact=None, bars=None,
                  views=("on", "oyun"), tile=(300, 300), columns=8, fps=60, video=True,
                  center=(0.0, 0.2, 0.95), extent=2.9, loops=1, max_tiles=48):
    """frames: klip kare listesi. bars(f) -> [(0..1, renk)]. Donus: yazilan dosyalar.

    Tabaka en cok max_tiles karo tasir (kare atlanir), MP4 butun kareleri tasir."""
    quick_render(scene)
    c = space.point(center)
    boost_light(c)
    out = {}
    for view in views:
        d = view_direction(space, view)
        cam = bpy.data.objects.get("TB_V_" + view) or tb.add_camera("TB_V_" + view, c + d * 9.0, c, ortho_scale=extent)
        cam.location = c + d * 9.0
        tb.look_at(cam, c)
        cam.data.ortho_scale = extent
        vdir = os.path.join(tile_dir, tag, view)
        if os.path.isdir(vdir):
            shutil.rmtree(vdir)
        os.makedirs(vdir)
        arrs = []
        for i, f in enumerate(frames):
            scene.frame_set(int(f))
            p = os.path.join(vdir, "f_%04d.png" % i)
            tb.render_to(p, cam, tile, scene)
            arr = stamp(read_png(p), int(f), phase_of(f), impact is not None and f == impact, bars(f) if bars else [])
            write_png(arr, p)
            arrs.append(arr)
        st = max(1, int(math.ceil(len(arrs) / max_tiles)))
        pick = set(range(0, len(arrs), st))
        if impact in frames:
            pick.add(frames.index(impact))
        path = os.path.join(out_dir, "%s_%s_yogun.jpg" % (tag, view))
        sheet([arrs[i] for i in sorted(pick)], path, columns)
        out[view] = os.path.basename(path)
        if video:
            n = len(frames)
            for k in range(1, loops):
                for i in range(n):
                    shutil.copy2(os.path.join(vdir, "f_%04d.png" % i), os.path.join(vdir, "f_%04d.png" % (k * n + i)))
            v = encode(vdir, "f_%04d.png", os.path.join(out_dir, "%s_%s.mp4" % (tag, view)), fps)
            if v:
                out[view + "Video"] = os.path.basename(v)
    return out
