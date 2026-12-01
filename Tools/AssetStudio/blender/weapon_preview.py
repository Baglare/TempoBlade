"""TempoBlade Asset Studio - Weapon Factory V2 onizlemesi (Blender icinde calisir).

Ciktilar (<id>_*.png):
  yuz, kenar, uc_ceyrek, arka_ceyrek, kirilma_000/050/100, siluet, tabaka   (v1 adlari korunur)
  detay          balcak yakin cekimi
  oyun_gercek    1080p oyun olceginde (80 px/m) dort bakis acisi 30/35/40/45, 1:1 piksel
  oyun           ayni goruntunun 4 kat (en yakin komsu) buyutulmusu
  kiyas          solda referans gorsel, sagda Blender onizlemesi (referans motor ciktisi DEGILDIR)
Goruntuler Blender EEVEE onizlemesidir, Bloom yoktur; Unity goruntusu degildir.
"""
import math
import os

import bpy
import numpy as np
from mathutils import Matrix, Vector

import tb_common as tb
import weapon_surface as ws

PX_PER_M = 80.0
PITCHES = (30, 35, 40, 45)


def load_px(path):
    """(H, W, 3) uint8, satir 0 en ust."""
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = 'Non-Color'
    w, h = img.size
    buf = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(buf)
    bpy.data.images.remove(img)
    return (np.clip(buf.reshape(h, w, 4)[::-1, :, :3], 0, 1) * 255 + 0.5).astype(np.uint8)


def resize_h(a, h):
    """Alan ortalamali (kucultme) / dogrusal (buyutme) yeniden boyutlandirma."""
    H, W = a.shape[:2]
    w = max(1, int(round(W * h / H)))
    ys = (np.arange(h) + 0.5) * H / h - 0.5
    xs = (np.arange(w) + 0.5) * W / w - 0.5
    y0, x0 = np.clip(np.floor(ys).astype(int), 0, H - 1), np.clip(np.floor(xs).astype(int), 0, W - 1)
    y1, x1 = np.minimum(y0 + 1, H - 1), np.minimum(x0 + 1, W - 1)
    fy, fx = np.clip(ys - y0, 0, 1)[:, None, None], np.clip(xs - x0, 0, 1)[None, :, None]
    f = a.astype(np.float32)
    top = f[y0][:, x0] * (1 - fx) + f[y0][:, x1] * fx
    bot = f[y1][:, x0] * (1 - fx) + f[y1][:, x1] * fx
    return (top * (1 - fy) + bot * fy + 0.5).astype(np.uint8)


def hstack(imgs, pad=6, bg=(10, 10, 14)):
    h = max(i.shape[0] for i in imgs)
    w = sum(i.shape[1] for i in imgs) + pad * (len(imgs) + 1)
    out = np.empty((h + 2 * pad, w, 3), np.uint8)
    out[:] = bg
    x = pad
    for i in imgs:
        out[pad:pad + i.shape[0], x:x + i.shape[1]] = i
        x += i.shape[1] + pad
    return out


def add_fracture_shape_key(obj):
    """Yalniz onizleme icin: shader'in yapacagi suruklenmeyi shape key ile taklit eder."""
    mesh = obj.data
    n = len(mesh.loops)
    d1, d2, lv = np.empty(n * 2, np.float32), np.empty(n * 2, np.float32), np.empty(n, np.int32)
    mesh.uv_layers["Drift1"].data.foreach_get("uv", d1)
    mesh.uv_layers["Drift2"].data.foreach_get("uv", d2)
    mesh.loops.foreach_get("vertex_index", lv)
    co = np.empty(len(mesh.vertices) * 3, np.float32)
    mesh.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    co[lv] = co[lv]
    off = np.zeros_like(co)
    off[lv] = np.column_stack([d1.reshape(-1, 2), d2.reshape(-1, 2)[:, 0]])
    obj.shape_key_add(name="Basis")
    key = obj.shape_key_add(name="Fracture")
    key.data.foreach_set("co", (co + off).ravel())
    key.value = 0.0
    return key


def simple_mat(name, color, rough=0.7, metallic=0.0):
    return tb.make_material(name, color, metallic, rough)


def studio(center, size):
    """tb_common isiklari + yuzeyi okutan ek genis anahtar (koyu metal siyaha dusmesin)."""
    lights = tb.studio_lights(center, radius=size * 0.9)
    c, r = Vector(center), size * 0.9
    for lt in lights:       # ortak isiklar parlak yuzeyde beyaza patliyor: kisilir, anahtar isik yana alinir
        lt.data.energy *= {"AF_Key": 0.14, "AF_Strip": 0.18, "AF_RimViolet": 0.16, "AF_RimCyan": 0.18}.get(lt.name.split(".")[0], 0.6)
    lights.append(tb.add_light("WF_Front", 'AREA', c + Vector((-2.1 * r, -2.6 * r, 1.9 * r)), 62 * r * r, (0.94, 0.92, 1.0), 2.6 * r, c))
    lights.append(tb.add_light("WF_Side", 'AREA', c + Vector((3.0 * r, -0.9 * r, 0.5 * r)), 34 * r * r, (0.85, 0.85, 1.0), 1.6 * r, c))
    lights.append(tb.add_light("WF_Back", 'AREA', c + Vector((1.4 * r, 3.0 * r, 1.4 * r)), 45 * r * r, (0.85, 0.85, 1.0), 2.2 * r, c))
    return lights


def game_scene(objs):
    """Koyu zemin + 1,87 m manken olcusu; silah uc pozda: dik, yatay savurus, capraz yere dogru."""
    made = []
    floor = bpy.data.meshes.new("floor")
    floor.from_pydata([(-8, -8, 0), (8, -8, 0), (8, 8, 0), (-8, 8, 0)], [], [(0, 1, 2, 3)])
    fo = bpy.data.objects.new("floor", floor)
    floor.materials.append(simple_mat("WF_Floor", (0.055, 0.05, 0.075), 0.35))
    bpy.context.scene.collection.objects.link(fo)
    made.append(fo)
    import weapon_geo as g
    prof = [(0.0, 0.0), (0.13, 0.02), (0.10, 0.5), (0.17, 0.95), (0.15, 1.05), (0.21, 1.45), (0.07, 1.56), (0.10, 1.7), (0.09, 1.82), (0.0, 1.87)]
    body = g.lathe("dummy", prof, 12, 0, squash=0.7, smooth=60)
    me = bpy.data.meshes.new("dummy")
    me.from_pydata([tuple(v) for v in body.v], [], [list(f) for f in body.f])
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), dtype=bool))
    me.materials.append(simple_mat("WF_Dummy", (0.16, 0.15, 0.19), 0.8))
    poses = [(-2.45, Matrix.Rotation(math.radians(8), 4, 'Y'), Vector((0.36, -0.15, 1.05))),
             (-0.55, Matrix.Rotation(math.radians(90), 4, 'Y') @ Matrix.Rotation(math.radians(90), 4, 'Z'), Vector((0.32, -0.32, 1.1))),
             (2.15, Matrix.Rotation(math.radians(135), 4, 'Y') @ Matrix.Rotation(math.radians(35), 4, 'Z'), Vector((0.32, -0.15, 0.98)))]
    for px, rot, off in poses:
        d = bpy.data.objects.new("dummy", me)
        d.location = (px, 0, 0)
        bpy.context.scene.collection.objects.link(d)
        made.append(d)
        for k, src in enumerate(objs):
            c = src.copy()
            bpy.context.scene.collection.objects.link(c)
            c.parent = None
            c.matrix_world = Matrix.Translation(Vector((px, 0, 0)) + (off if k == 0 else Vector((-off.x, off.y, off.z)))) @ \
                (rot if k == 0 else Matrix.Diagonal((-1, 1, 1, 1)) @ rot @ Matrix.Diagonal((-1, 1, 1, 1)))
            made.append(c)
    return made


def render_all(spec, manifest, objs, out_dir, repo, fast=False):
    os.makedirs(out_dir, exist_ok=True)
    wid = spec["id"]
    scene = bpy.context.scene
    engine = tb.set_engine(scene, samples=16 if fast else 48)
    tb.setup_world(scene, color=(0.0105, 0.0095, 0.0150))
    for i, o in enumerate(objs):
        o.location.x = (i - (len(objs) - 1) / 2) * 0.34
    bpy.context.view_layer.update()
    keys = [add_fracture_shape_key(o) for o in objs]
    mn, mx = tb.world_bounds(objs)
    center = (mn + mx) / 2
    height, width = mx.z - mn.z, max(mx.x - mn.x, 0.12)
    size = max(height, 0.3)
    lights = studio(center, size)
    dist = size * 2.0
    res = 520 if fast else 1000
    aspect = max(0.34, min(1.0, width * 1.25 / (height * 1.06)))
    ortho = height * 1.06
    rx, ry = int(res * aspect), res
    p = lambda n: os.path.join(out_dir, "%s_%s.png" % (wid, n))
    views = {"yuz": Vector((0, -1, 0.0)), "kenar": Vector((1, -0.08, 0.0)),
             "uc_ceyrek": Vector((0.62, -0.74, 0.25)), "arka_ceyrek": Vector((-0.62, 0.70, 0.22))}
    paths = []
    for n, d in views.items():
        cam = tb.add_camera("cam_" + n, center + d.normalized() * dist, center, ortho_scale=ortho)
        paths.append(tb.render_to(p(n), cam, (rx, ry)))
    fc = center + Vector((0, 0, 0.07))
    cam = tb.add_camera("cam_frac", fc + Vector((0.3, -1, 0.08)).normalized() * dist, fc, ortho_scale=ortho * 1.2)
    for val in (0.0, 0.5, 1.0):
        for k in keys:
            k.value = val
        paths.append(tb.render_to(p("kirilma_%03d" % int(val * 100)), cam, (rx, ry)))
    for k in keys:
        k.value = 0.0
    # balcak yakin cekimi (ana parca)
    base = objs[0].matrix_world @ Vector(manifest["parts"][0]["frames"]["BladeBase"])
    span = 0.34 if height < 0.9 else 0.46
    cam = tb.add_camera("cam_det", base + Vector((0.45, -1, 0.25)).normalized() * dist, base, ortho_scale=span)
    detail = tb.render_to(p("detay"), cam, (res, res))
    # siluet (renksiz, oyun kamerasi egimi)
    scene.render.film_transparent = True
    cam = tb.add_camera("cam_sil", center + Vector((0.0, -0.82, 0.57)).normalized() * dist, center, ortho_scale=size * 1.15)
    sil = tb.render_to(p("siluet"), cam, (192, 192))
    scene.render.film_transparent = False
    sheet_px = hstack([resize_h(load_px(q), min(ry, 760)) for q in paths])
    sheet = ws.write_png(p("tabaka"), sheet_px)

    # referansla yan yana
    ref = spec.get("reference")
    kiyas = None
    if ref and os.path.isfile(os.path.join(repo, ref["image"])):
        r = load_px(os.path.join(repo, ref["image"]))
        if ref.get("crop"):
            x0, y0, x1, y1 = ref["crop"]
            r = r[y0:y1, x0:x1]
        tiles = [resize_h(r, 1000)] + [resize_h(load_px(p(n)), 1000) for n in ("yuz", "uc_ceyrek", "detay")]
        kiyas = ws.write_png(p("kiyas"), hstack(tiles, pad=10))

    # oyun olcegi: 80 px/m, dort bakis acisi
    for lt in lights:
        bpy.data.objects.remove(lt, do_unlink=True)
    keep_loc = [o.location.copy() for o in objs]
    made = game_scene(objs)
    for o in objs:
        o.hide_render = True
    c = Vector((0.0, 0, 0.85))
    sun = bpy.data.lights.new("WF_Sun", 'SUN')
    sun.energy, sun.color = 1.6, (0.80, 0.82, 1.0)
    so = bpy.data.objects.new("WF_Sun", sun)
    so.rotation_euler = (math.radians(42), math.radians(-24), 0)
    scene.collection.objects.link(so)
    rl = bpy.data.lights.new("WF_GRim", 'SUN')
    rl.energy, rl.color = 0.7, tb.PALETTE["violet"]
    rim = bpy.data.objects.new("WF_GRim", rl)
    rim.rotation_euler = (math.radians(-58), math.radians(18), 0)
    scene.collection.objects.link(rim)
    W, H = 600, 250
    tiles = []
    for pitch in PITCHES:
        a = math.radians(pitch)
        cam = tb.add_camera("cam_game%d" % pitch, c + Vector((0, -math.cos(a), math.sin(a))) * 12, c, ortho_scale=W / PX_PER_M)
        tiles.append(load_px(tb.render_to(os.path.join(out_dir, "_g%d.png" % pitch), cam, (W, H))))
        os.remove(os.path.join(out_dir, "_g%d.png" % pitch))
    top, bot = np.concatenate(tiles[:2], axis=1), np.concatenate(tiles[2:], axis=1)
    real = np.concatenate([top, bot], axis=0)
    real_path = ws.write_png(p("oyun_gercek"), real)
    big = ws.write_png(p("oyun"), np.concatenate([np.repeat(np.repeat(t[15:225, :], 3, 0), 3, 1) for t in (tiles[1], tiles[3])], axis=0))
    for o in made + [so, rim]:
        bpy.data.objects.remove(o, do_unlink=True)
    for o, l in zip(objs, keep_loc):
        o.hide_render = False
        o.location = l
        o.shape_key_clear()
    out = {"engine": engine, "note": "Blender onizlemesi; Unity goruntusu degil, Bloom yok", "sheet": os.path.basename(sheet),
           "silhouette": os.path.basename(sil), "detail": os.path.basename(detail), "gameScale": os.path.basename(real_path),
           "gameScaleZoom": os.path.basename(big), "images": [os.path.basename(x) for x in paths + [detail, sil]]}
    if kiyas:
        out["reference"] = os.path.basename(kiyas)
    return out
