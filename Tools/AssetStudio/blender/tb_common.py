"""TempoBlade Asset Studio - Blender ortak yardimcilari.

Bu dosya Blender'in icinde (bpy) calisir. Oyun calisma zamanindan bagimsizdir.
Tum uretim betikleri bunu kullanir: sahne sifirlama, Astral Fracture onizleme
malzemeleri, studyo isigi, kamera, render ve kontakt tabakasi (contact sheet).
"""
import json
import math
import os
import sys

import bpy
from mathutils import Vector

# --- Astral Fracture paleti (Art Bible ile ayni) -----------------------------
PALETTE = {
    "void": (0.039, 0.039, 0.039),       # #0A0A0A
    "graphite": (0.161, 0.161, 0.161),   # #292929
    "violet": (0.545, 0.361, 0.965),     # #8B5CF6
    "cyan": (0.133, 0.827, 0.933),       # #22D3EE
    "red": (0.937, 0.267, 0.267),        # #EF4444
    "bone": (0.86, 0.84, 0.80),          # soluk kumas / kemik beyazi
    "brass": (0.62, 0.50, 0.30),         # soluk altin / pirinc
    "wine": (0.36, 0.05, 0.13),          # sarap kirmizisi sancak
}

# Malzeme yuvasi adlari. Unity Bridge bu adlarla paylasilan malzemelere esler.
SLOT_OBSIDIAN = "AF_Obsidian"
SLOT_METAL = "AF_DarkMetal"
SLOT_CORE = "AF_Core"
SLOT_TRIM = "AF_Trim"
SLOT_WRAP = "AF_Wrap"
SLOT_CRYSTAL = "AF_Crystal"
ALL_SLOTS = [SLOT_OBSIDIAN, SLOT_METAL, SLOT_CORE, SLOT_TRIM, SLOT_WRAP, SLOT_CRYSTAL]


def srgb_to_linear(c):
    def f(v):
        return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return tuple(f(v) for v in c)


def script_args():
    """'--' sonrasindaki argumanlar."""
    argv = sys.argv
    return argv[argv.index("--") + 1:] if "--" in argv else []


def load_json(path):
    with open(path, "r", encoding="utf-8") as fh:
        return json.load(fh)


def save_json(path, data):
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "w", encoding="utf-8") as fh:
        json.dump(data, fh, ensure_ascii=False, indent=2)


def reset_scene():
    """Bos sahne. Fabrika ayarlarini okur ki kullanicinin acilis dosyasi karismasin."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    return scene


def _principled(mat):
    mat.use_nodes = True
    return next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def _set_input(node, names, value):
    """Surumler arasi girdi adi farklarina dayanikli atama."""
    for name in names:
        if name in node.inputs:
            node.inputs[name].default_value = value
            return True
    return False


def make_material(name, base, metallic=0.0, roughness=0.5, emission=None, emission_strength=0.0):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    bsdf = _principled(mat)
    lin = srgb_to_linear(base)
    _set_input(bsdf, ["Base Color"], (*lin, 1.0))
    _set_input(bsdf, ["Metallic"], metallic)
    _set_input(bsdf, ["Roughness"], roughness)
    if emission is not None:
        _set_input(bsdf, ["Emission Color", "Emission"], (*srgb_to_linear(emission), 1.0))
        _set_input(bsdf, ["Emission Strength"], emission_strength)
    mat.diffuse_color = (*base, 1.0)
    return mat


def astral_materials(core="violet", core_strength=3.2):
    """Onizleme icin Astral Fracture malzeme seti. Dondurulen sozluk: yuva adi -> malzeme."""
    core_col = PALETTE.get(core, PALETTE["violet"]) if isinstance(core, str) else tuple(core)
    mats = {
        SLOT_OBSIDIAN: make_material(SLOT_OBSIDIAN, (0.016, 0.014, 0.024), metallic=0.55, roughness=0.14),
        SLOT_METAL: make_material(SLOT_METAL, (0.060, 0.060, 0.075), metallic=0.95, roughness=0.34),
        SLOT_CORE: make_material(SLOT_CORE, core_col, metallic=0.0, roughness=0.3,
                                 emission=core_col, emission_strength=core_strength),
        SLOT_TRIM: make_material(SLOT_TRIM, PALETTE["brass"], metallic=1.0, roughness=0.32),
        SLOT_WRAP: make_material(SLOT_WRAP, (0.11, 0.07, 0.09), metallic=0.0, roughness=0.85),
        SLOT_CRYSTAL: make_material(SLOT_CRYSTAL, core_col, metallic=0.1, roughness=0.08,
                                    emission=core_col, emission_strength=core_strength * 0.45),
    }
    return mats


def set_engine(scene, samples=32):
    """Once EEVEE, olmazsa Cycles. Motor kimligini sabit yazmak yerine dener."""
    chosen = None
    for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "CYCLES"):
        try:
            scene.render.engine = eng
            chosen = eng
            break
        except TypeError:
            continue
    if chosen and chosen.startswith("BLENDER_EEVEE"):
        ee = scene.eevee
        for attr, val in (("taa_render_samples", samples), ("use_raytracing", True)):
            if hasattr(ee, attr):
                try:
                    setattr(ee, attr, val)
                except Exception:
                    pass
    elif chosen == "CYCLES":
        scene.cycles.samples = samples
        scene.cycles.use_denoising = True
    scene.render.film_transparent = False
    try:
        scene.view_settings.view_transform = 'Standard'   # AgX parlak moru beyaza cekiyor; oz rengi okunmali
    except TypeError:
        pass
    return chosen


def setup_world(scene, color=(0.012, 0.010, 0.020), strength=1.0):
    world = bpy.data.worlds.new("AF_World")
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (*color, 1.0)
    bg.inputs[1].default_value = strength
    scene.world = world


def add_light(name, kind, loc, energy, color=(1, 1, 1), size=2.0, target=(0, 0, 0)):
    data = bpy.data.lights.new(name, kind)
    data.energy = energy
    data.color = color
    if kind == 'AREA':
        data.size = size
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = loc
    look_at(obj, Vector(target))
    return obj


def look_at(obj, target):
    direction = Vector(target) - Vector(obj.location)
    obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()


def studio_lights(center=(0, 0, 0), radius=1.0):
    """Astral Fracture onizleme isigi: soguk anahtar, mor kenar, camgobegi karsi kenar."""
    c = Vector(center)
    r = radius
    lights = [
        add_light("AF_Key", 'AREA', c + Vector((1.4 * r, -2.6 * r, 1.6 * r)), 300 * r * r, (0.86, 0.88, 1.0), 1.4 * r, c),
        add_light("AF_Strip", 'AREA', c + Vector((-0.9 * r, -2.2 * r, 0.2 * r)), 160 * r * r, (0.80, 0.76, 1.0), 0.5 * r, c),
        add_light("AF_RimViolet", 'AREA', c + Vector((-2.2 * r, 1.8 * r, 1.4 * r)), 520 * r * r, PALETTE["violet"], 1.6 * r, c),
        add_light("AF_RimCyan", 'AREA', c + Vector((2.4 * r, 1.9 * r, -0.4 * r)), 90 * r * r, PALETTE["cyan"], 1.2 * r, c),
        add_light("AF_Fill", 'AREA', c + Vector((-1.4 * r, -2.2 * r, -0.8 * r)), 50 * r * r, (0.7, 0.66, 0.9), 3.0 * r, c),
    ]
    return lights


def add_camera(name, loc, target, lens=70.0, ortho_scale=None):
    data = bpy.data.cameras.new(name)
    data.lens = lens
    if ortho_scale is not None:
        data.type = 'ORTHO'
        data.ortho_scale = ortho_scale
    data.clip_start = 0.01
    data.clip_end = 200.0
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = loc
    look_at(obj, Vector(target))
    return obj


def render_to(path, camera, res=(640, 640), scene=None):
    scene = scene or bpy.context.scene
    scene.camera = camera
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.filepath = path
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    bpy.ops.render.render(write_still=True)
    return path


def contact_sheet(paths, out_path, columns=4, pad=6, bg=(0.02, 0.02, 0.03)):
    """PNG'leri tek tabakada birlestirir (numpy, Blender ile gelir)."""
    import numpy as np
    tiles = []
    for p in paths:
        img = bpy.data.images.load(p, check_existing=False)
        w, h = img.size
        arr = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
        tiles.append(arr)
        bpy.data.images.remove(img)
    if not tiles:
        return None
    th = max(t.shape[0] for t in tiles)
    tw = max(t.shape[1] for t in tiles)
    rows = math.ceil(len(tiles) / columns)
    sheet = np.zeros((rows * th + (rows + 1) * pad, columns * tw + (columns + 1) * pad, 4), dtype=np.float32)
    sheet[..., 0], sheet[..., 1], sheet[..., 2], sheet[..., 3] = bg[0], bg[1], bg[2], 1.0
    for i, t in enumerate(tiles):
        r = rows - 1 - (i // columns)   # pikseller alttan baslar; ilk karo ust satira
        c = i % columns
        y0 = pad + r * (th + pad)
        x0 = pad + c * (tw + pad)
        sheet[y0:y0 + t.shape[0], x0:x0 + t.shape[1], :] = t
    out = bpy.data.images.new("sheet", width=sheet.shape[1], height=sheet.shape[0], alpha=True)
    out.pixels = sheet.ravel().tolist()
    out.filepath_raw = out_path
    out.file_format = 'PNG'
    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    out.save()
    bpy.data.images.remove(out)
    return out_path


def world_bounds(objs):
    pts = []
    for o in objs:
        if o.type != 'MESH':
            continue
        pts += [o.matrix_world @ Vector(c) for c in o.bound_box]
    if not pts:
        return Vector((0, 0, 0)), Vector((0, 0, 0))
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def tri_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def export_fbx(path, objects, bake_anim=False, **extra):
    """Unity icin FBX. Secili nesneleri yazar."""
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    kwargs = dict(
        filepath=path,
        use_selection=True,
        apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z',
        axis_up='Y',
        bake_space_transform=True,
        object_types={'MESH', 'EMPTY', 'ARMATURE'},
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
        bake_anim=bake_anim,
        colors_type='SRGB',
        use_custom_props=False,
    )
    kwargs.update(extra)
    valid = {p.identifier for p in bpy.ops.export_scene.fbx.get_rna_type().properties}
    kwargs = {k: v for k, v in kwargs.items() if k in valid}
    bpy.ops.export_scene.fbx(**kwargs)
    return path
