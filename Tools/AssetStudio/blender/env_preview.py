"""Environment Factory onizleme (Blender EEVEE, bassiz). Bu goruntuler UNITY CIKTISI DEGILDIR.

  ... --python env_preview.py -- gallery <cikti_klasoru> [modul,modul]
  ... --python env_preview.py -- scene <layout.json> <cikti_klasoru> [gorus,gorus] [genislik]

Goruntu adi: blender_<sahne>_<gorus>.png. Isik esleme: Unity URP I -> Blender nokta P = 39.5 I (W), gunes S = pi I.
Sis, bloom ve ton egrisi motor kurulumuna yakin basit karsiliklardir (gercek hacimsel isik kullanilmaz).
"""
import json
import math
import os
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

import env_common as ec  # noqa: E402
import tb_common as tb  # noqa: E402

P = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))      # sahne (x,y,z) <-> blender (x,z,y)


def lin(h):
    return tb.srgb_to_linear(ec.hex_rgb(h))


def unity_matrix(pos, rot, scale):
    x, y, z = (math.radians(v) for v in rot)
    R = Matrix.Rotation(y, 4, 'Y') @ Matrix.Rotation(x, 4, 'X') @ Matrix.Rotation(z, 4, 'Z')
    S = Matrix.Diagonal((*scale, 1))
    return P @ Matrix.Translation(pos) @ R @ S @ P


def img(path, non_color=False):
    im = bpy.data.images.load(path, check_existing=True)
    if non_color:
        im.colorspace_settings.name = 'Non-Color'
    return im


class Nodes:
    def __init__(self, mat):
        mat.use_nodes = True
        self.t = mat.node_tree
        self.t.nodes.clear()

    def n(self, kind, **kw):
        nd = self.t.nodes.new(kind)
        for k, v in kw.items():
            setattr(nd, k, v)
        return nd

    def link(self, a, b):
        self.t.links.new(a, b)

    def math(self, op, a, b=None, clamp=False):
        nd = self.n('ShaderNodeMath', operation=op, use_clamp=clamp)
        for k, v in enumerate((a, b)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                nd.inputs[k].default_value = v
            else:
                self.link(v, nd.inputs[k])
        return nd.outputs[0]

    def maprange(self, v, a, b, c, d, smooth=True):
        nd = self.n('ShaderNodeMapRange', interpolation_type='SMOOTHSTEP' if smooth else 'LINEAR')
        self.link(v, nd.inputs[0])
        for k, q in enumerate((a, b, c, d)):
            nd.inputs[k + 1].default_value = q
        return nd.outputs[0]

    def tex(self, path, non_color=False, uv=None):
        nd = self.n('ShaderNodeTexImage', image=img(path, non_color))
        if uv:
            u = self.n('ShaderNodeUVMap', uv_map=uv)
            self.link(u.outputs[0], nd.inputs[0])
        return nd

    def mul_color(self, col, val):
        nd = self.n('ShaderNodeMix', data_type='RGBA', blend_type='MULTIPLY')
        nd.inputs['Factor'].default_value = 1.0
        cs = [i for i in nd.inputs if i.type == 'RGBA']
        self.link(col, cs[0])
        self.link(val, cs[1])
        return next(o for o in nd.outputs if o.type == 'RGBA')


def fogged(nd, shader, atm):
    """Mesafe + yukseklik sisi."""
    out = nd.n('ShaderNodeOutputMaterial')
    if not atm:
        nd.link(shader, out.inputs[0])
        return
    f, hf = atm["fog"], atm["heightFog"]
    cam = nd.n('ShaderNodeCameraData')
    geo = nd.n('ShaderNodeNewGeometry')
    sep = nd.n('ShaderNodeSeparateXYZ')
    nd.link(geo.outputs['Position'], sep.inputs[0])
    a = nd.maprange(cam.outputs['View Distance'], f["start"], f["end"], 0, f["max"], False)
    b = nd.maprange(sep.outputs['Z'], hf["bottom"], hf["top"], hf["max"], 0)
    lp = nd.n('ShaderNodeLightPath')
    for fac, col in ((a, f["color"]), (b, hf["color"])):
        em = nd.n('ShaderNodeEmission')
        em.inputs[0].default_value = (*lin(col), 1)
        mix = nd.n('ShaderNodeMixShader')
        nd.link(nd.math('MULTIPLY', fac, lp.outputs['Is Camera Ray']), mix.inputs[0])
        nd.link(shader, mix.inputs[1])
        nd.link(em.outputs[0], mix.inputs[2])
        shader = mix.outputs[0]
    nd.link(shader, out.inputs[0])


def build_material(rec, atm, macro=None, tier=0, color=None, alpha=1.0, suffix=""):
    name = rec["slot"] + suffix
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    nd = Nodes(mat)
    p, tex = rec["params"], rec["textures"]

    def path(k):
        return ec.KIT_DIR + "/" + tex[k]
    sh = rec["shader"]
    if sh in ("fog", "skycard"):
        t = nd.tex(path("baseColor"))
        em = nd.n('ShaderNodeEmission')
        tint = nd.n('ShaderNodeRGB')
        tint.outputs[0].default_value = (*lin(color or "#FFFFFF"), 1)
        nd.link(nd.mul_color(t.outputs[0], tint.outputs[0]), em.inputs[0])
        em.inputs[1].default_value = p.get("emissionStrength", 1.0)
        if sh == "skycard":
            out = nd.n('ShaderNodeOutputMaterial')
            nd.link(em.outputs[0], out.inputs[0])
            return mat
        tr = nd.n('ShaderNodeBsdfTransparent')
        a = nd.math('MULTIPLY', t.outputs[1], alpha)
        out = nd.n('ShaderNodeOutputMaterial')
        if p.get("blend") == "additive":
            nd.link(nd.math('MULTIPLY', a, p.get("emissionStrength", 1.0)), em.inputs[1])
            add = nd.n('ShaderNodeAddShader')
            nd.link(em.outputs[0], add.inputs[0])
            nd.link(tr.outputs[0], add.inputs[1])
            nd.link(add.outputs[0], out.inputs[0])
        else:
            mix = nd.n('ShaderNodeMixShader')
            nd.link(a, mix.inputs[0])
            nd.link(tr.outputs[0], mix.inputs[1])
            nd.link(em.outputs[0], mix.inputs[2])
            nd.link(mix.outputs[0], out.inputs[0])
        mat.surface_render_method = 'BLENDED'
        mat.use_transparent_shadow = True
        return mat

    if sh == "foreground":                      # AstralForeground'un sade karsiligi: koyu yuzey + dar kenar isigi
        t, e = nd.tex(path("baseColor")), nd.tex(path("emission"))
        bsf = nd.n('ShaderNodeBsdfPrincipled')
        nd.link(t.outputs[0], bsf.inputs['Base Color'])
        bsf.inputs['Roughness'].default_value = .7
        nd.link(e.outputs[0], bsf.inputs['Emission Color'])
        bsf.inputs['Emission Strength'].default_value = p["emissionStrength"]
        tr, mx, out = nd.n('ShaderNodeBsdfTransparent'), nd.n('ShaderNodeMixShader'), nd.n('ShaderNodeOutputMaterial')
        nd.link(nd.math('GREATER_THAN', t.outputs[1], p["alphaCutoff"]), mx.inputs[0])
        nd.link(tr.outputs[0], mx.inputs[1])
        nd.link(bsf.outputs[0], mx.inputs[2])
        nd.link(mx.outputs[0], out.inputs[0])
        mat.surface_render_method = 'DITHERED'
        return mat
    bs = nd.n('ShaderNodeBsdfPrincipled')
    estr = p.get("emissionStrength", 0.0)
    if "tierEmission" in p:
        estr = p["tierEmission"][tier]
    if "baseColor" not in tex:
        bs.inputs['Base Color'].default_value = (*lin(p["baseColor"]), 1)
        bs.inputs['Roughness'].default_value = 1 - p["smoothness"]
        bs.inputs['Emission Color'].default_value = (*lin(p["emissionColor"]), 1)
        bs.inputs['Emission Strength'].default_value = estr
        fogged(nd, bs.outputs[0], atm)
        return mat
    tb_ = nd.tex(path("baseColor"))
    col = tb_.outputs[0]
    nmap = nd.n('ShaderNodeNormalMap')
    nd.link(nd.tex(path("normal"), True).outputs[0], nmap.inputs['Color'])
    nmap.inputs['Strength'].default_value = p.get("normalStrength", 1.0)
    mra = nd.tex(path("mra"), True)
    mra.image.alpha_mode = 'CHANNEL_PACKED'
    sep = nd.n('ShaderNodeSeparateColor')
    nd.link(mra.outputs[0], sep.inputs[0])
    smooth = mra.outputs[1]
    ao = sep.outputs[1]
    if sh == "floor" and macro:
        mt = nd.tex(macro, True, "UVArena")
        ms = nd.n('ShaderNodeSeparateColor')
        nd.link(mt.outputs[0], ms.inputs[0])
        # TempoBlade/AstralFloor ile ayni formul
        edge = nd.math('ADD', ms.outputs[0], nd.math('MULTIPLY', nd.math('SUBTRACT', sep.outputs[2], .5), .28))
        wet = nd.maprange(edge, .42, .72, 0, 1)
        damp = nd.math('MULTIPLY', nd.maprange(sep.outputs[2], 0, 1, .65, 1, False), p["damp"])
        soak = nd.math('MAXIMUM', wet, damp)
        inv = nd.math('SUBTRACT', 1.0, wet)
        smooth = nd.math('ADD', nd.math('MULTIPLY', smooth, inv), nd.math('MULTIPLY', wet, p["wetSmoothness"]))
        wk = nd.math('MULTIPLY', soak, .8)
        smooth = nd.math('ADD', nd.math('MULTIPLY', smooth, nd.math('SUBTRACT', 1.0, wk)),
                         nd.math('MULTIPLY', nd.math('MAXIMUM', smooth, .78), wk))
        nd.link(nd.maprange(wet, 0, 1, 1.0, .15, False), nmap.inputs['Strength'])
        f0 = math.sqrt(p["wetF0"])                       # su filmi: F0 -> IOR
        nd.link(nd.maprange(soak, 0, 1, 1.5, (1 + f0) / (1 - f0)), bs.inputs['IOR'])
        k = nd.math('MULTIPLY', nd.maprange(ms.outputs[1], 0, 1, .45, 1.0, False),
                    nd.maprange(ms.outputs[2], 0, 1, .75, 1.25, False))
        k = nd.math('MULTIPLY', k, nd.maprange(soak, 0, 1, 1.0, p["wetDarken"], False))
        comb = nd.n('ShaderNodeCombineColor')
        for i in range(3):
            nd.link(k, comb.inputs[i])
        col = nd.mul_color(col, comb.outputs[0])
    aoc = nd.n('ShaderNodeCombineColor')
    for i in range(3):
        nd.link(ao, aoc.inputs[i])
    nd.link(nd.mul_color(col, aoc.outputs[0]), bs.inputs['Base Color'])
    if p.get("metallic"):
        nd.link(sep.outputs[0], bs.inputs['Metallic'])
    nd.link(nd.math('SUBTRACT', 1.0, smooth, True), bs.inputs['Roughness'])
    nd.link(nmap.outputs[0], bs.inputs['Normal'])
    if "emission" in tex:
        te = nd.tex(path("emission"))
        tint = nd.n('ShaderNodeRGB')
        tint.outputs[0].default_value = (*lin(p["emissionColor"]), 1)
        nd.link(nd.mul_color(te.outputs[0], tint.outputs[0]), bs.inputs['Emission Color'])
        bs.inputs['Emission Strength'].default_value = estr
    elif estr > 0:
        bs.inputs['Emission Color'].default_value = (*lin(p["emissionColor"]), 1)
        bs.inputs['Emission Strength'].default_value = estr
    shader = bs.outputs[0]
    if sh == "foliage":
        tl = nd.n('ShaderNodeBsdfTranslucent')
        nd.link(col, tl.inputs[0])
        m1 = nd.n('ShaderNodeMixShader')
        m1.inputs[0].default_value = .35
        nd.link(shader, m1.inputs[1])
        nd.link(tl.outputs[0], m1.inputs[2])
        tr = nd.n('ShaderNodeBsdfTransparent')
        m2 = nd.n('ShaderNodeMixShader')
        nd.link(nd.math('GREATER_THAN', tb_.outputs[1], p["alphaCutoff"]), m2.inputs[0])
        nd.link(tr.outputs[0], m2.inputs[1])
        nd.link(m1.outputs[0], m2.inputs[2])
        shader = m2.outputs[0]
        mat.surface_render_method = 'DITHERED'
    elif "alphaCutoff" in p:
        tr, m2 = nd.n('ShaderNodeBsdfTransparent'), nd.n('ShaderNodeMixShader')
        nd.link(nd.math('GREATER_THAN', tb_.outputs[1], p["alphaCutoff"]), m2.inputs[0])
        nd.link(tr.outputs[0], m2.inputs[1])
        nd.link(shader, m2.inputs[2])
        shader = m2.outputs[0]
        mat.surface_render_method = 'DITHERED'
    fogged(nd, shader, atm)
    return mat


def setup_render(samples=48):
    sc = bpy.context.scene
    tb.set_engine(sc, samples)
    ee = sc.eevee
    for k, v in (("use_raytracing", True), ("ray_tracing_method", 'SCREEN'), ("use_fast_gi", True), ("use_shadows", True),
                 ("shadow_ray_count", 1), ("shadow_pool_size", '512')):
        try:
            setattr(ee, k, v)
        except Exception:
            pass
    try:
        o = ee.ray_tracing_options
        o.resolution_scale = '1'
        o.trace_max_roughness = 0.6
        o.screen_trace_quality = .5
    except Exception:
        pass
    sc.view_settings.view_transform = 'Raw'
    sc.render.image_settings.file_format = 'OPEN_EXR'
    sc.render.image_settings.color_depth = '16'
    return sc


def blur_down(a, levels, scatter):
    """Piramit bloom: kucult, biriktir, buyut."""
    def half(x):
        h, w = x.shape[0] // 2 * 2, x.shape[1] // 2 * 2
        x = x[:h, :w]
        return (x[0::2, 0::2] + x[1::2, 0::2] + x[0::2, 1::2] + x[1::2, 1::2]) / 4

    def smooth(x):
        for ax in (0, 1):
            pad = [(0, 0)] * 3
            pad[ax] = (2, 2)
            q = np.pad(x, pad, mode='edge')
            idx = [slice(None)] * 3
            acc = 0
            for k, w in enumerate((1, 4, 6, 4, 1)):
                idx[ax] = slice(k, k + x.shape[ax])
                acc = acc + q[tuple(idx)] * w
            x = acc / 16
        return x
    pyr = [smooth(half(a))]
    for _ in range(levels - 1):
        pyr.append(smooth(half(pyr[-1])))
    cur = pyr[-1]
    for lv in reversed(pyr[:-1]):
        up = np.repeat(np.repeat(cur, 2, 0), 2, 1)
        up = np.pad(up, ((0, max(0, lv.shape[0] - up.shape[0])), (0, max(0, lv.shape[1] - up.shape[1])), (0, 0)), mode='edge')
        cur = lv * (1 - scatter) + smooth(up[:lv.shape[0], :lv.shape[1]]) * scatter
    up = np.repeat(np.repeat(cur, 2, 0), 2, 1)
    up = np.pad(up, ((0, max(0, a.shape[0] - up.shape[0])), (0, max(0, a.shape[1] - up.shape[1])), (0, 0)), mode='edge')
    return smooth(up[:a.shape[0], :a.shape[1]])


def post(exr, png, atm):
    im = bpy.data.images.load(exr, check_existing=False)
    w, h = im.size
    buf = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(buf)
    bpy.data.images.remove(im)
    a = np.clip(buf.reshape(h, w, 4)[..., :3], 0, 60) * atm.get("exposure", 1.0)
    b = atm.get("bloom")
    if b:
        lum = a.max(-1, keepdims=True)
        bright = a * np.clip(lum - b["threshold"], 0, None) / np.maximum(lum, 1e-4)
        a = a + blur_down(np.minimum(bright, 12), 7, b["scatter"]) * b["intensity"]
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    r2 = ((x / w - .5) ** 2 + ((y / h - .5) * h / w) ** 2) * 4
    a = a * (1 - atm.get("vignette", 0) * np.clip(r2, 0, 1.3))[..., None]
    a = (a * (2.51 * a + .03)) / (a * (2.43 * a + .59) + .14)            # ACES yaklasimi
    a = np.clip(a, 0, 1)
    a = np.where(a <= .0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - .055)
    out = bpy.data.images.new("out", w, h, alpha=False)
    out.colorspace_settings.name = 'Non-Color'
    rgba = np.ones((h, w, 4), np.float32)
    rgba[..., :3] = a
    out.pixels.foreach_set(rgba.ravel())
    out.filepath_raw = png
    out.file_format = 'PNG'
    out.save()
    bpy.data.images.remove(out)


def shoot(cam, name, out, res, atm):
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = res
    exr = "%s/exr/%s.exr" % (ec.WORK, name)
    os.makedirs(os.path.dirname(exr), exist_ok=True)
    os.makedirs(out, exist_ok=True)
    sc.render.filepath = exr
    bpy.ops.render.render(write_still=True)
    png = "%s/%s.png" % (out, name)
    post(exr, png, atm)
    os.remove(exr)
    return png


def set_world(top, horizon, ground, strength=1.0, refl=None):
    w = bpy.data.worlds.new("EnvWorld")
    bpy.context.scene.world = w
    nd = Nodes(w)
    tc = nd.n('ShaderNodeTexCoord')
    sep = nd.n('ShaderNodeSeparateXYZ')
    nd.link(tc.outputs['Generated'], sep.inputs[0])
    ramp = nd.n('ShaderNodeValToRGB')
    nd.link(nd.math('MULTIPLY', nd.math('ADD', sep.outputs[2], 1.0), .5), ramp.inputs[0])
    e = ramp.color_ramp.elements
    e[0].position, e[0].color = 0.2, (*lin(ground), 1)
    e[1].position, e[1].color = 0.95, (*lin(top), 1)
    m = ramp.color_ramp.elements.new(.52)
    m.color = (*lin(horizon), 1)
    bg = nd.n('ShaderNodeBackground')
    nd.link(ramp.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = strength
    out = nd.n('ShaderNodeOutputWorld')
    if not refl:
        nd.link(bg.outputs[0], out.inputs[0])
        return
    # yansima ortami (motorun yansima kup haritasi): EEVEE'de ortam ve yansima ayni dunyayi kullanir
    e = ramp.color_ramp.elements
    while len(e) > 1:
        e.remove(e[-1])
    e[0].position, e[0].color = 0.30, (*lin(ground), 1)
    for pos, col in ((.52, refl["horizon"]), (.76, refl["mid"]), (.97, refl["top"])):
        e.new(pos).color = (*lin(col), 1)
    bg.inputs[1].default_value = refl["intensity"]
    nd.link(bg.outputs[0], out.inputs[0])


def load_objects(blend, names=None):
    with bpy.data.libraries.load(blend, link=False) as (src, dst):
        dst.objects = [o for o in src.objects if names is None or o in names]
    return {o.name.split(".")[0]: o for o in dst.objects if o}


def collapse_materials():
    """Kutuphaneden gelen EnvX.001 kopyalarini EnvX'e baglar."""
    for me in bpy.data.meshes:
        for k, m in enumerate(me.materials):
            if m and "." in m.name:
                base = bpy.data.materials.get(m.name.split(".")[0])
                if base:
                    me.materials[k] = base


def gallery(out, only=None):
    tb.reset_scene()
    for rec in ec.MATERIALS:
        build_material(rec, None, tier=0)
    obs = load_objects(ec.KIT_BLEND)
    collapse_materials()
    setup_render(24)
    set_world("#5A5482", "#3A3554", "#15121E", 1.0)
    paths = []
    sc = bpy.context.scene
    atm = {"exposure": 1.25, "bloom": {"threshold": 1.0, "intensity": .35, "scatter": .6}}
    cam = tb.add_camera("cam", (0, -5, 3), (0, 0, 0), 60)
    cam.data.clip_end = 500
    lights = []
    for name in sorted(obs):
        if only and name not in only:
            continue
        ob = obs[name]
        sc.collection.objects.link(ob)
        bpy.context.view_layer.update()
        mn, mx = tb.world_bounds([ob])
        c = (mn + mx) / 2
        r = max((mx - mn).length / 2, .5)
        for lt in lights:
            bpy.data.objects.remove(lt)
        lights = [tb.add_light("k", 'AREA', c + Vector((-2 * r, -2.4 * r, 2.6 * r)), 420 * r * r, (.85, .86, 1), 1.2 * r, c),
                  tb.add_light("r", 'AREA', c + Vector((2.4 * r, 1.6 * r, 1.6 * r)), 420 * r * r, tb.PALETTE["violet"], 1.5 * r, c)]
        cam.location = c + Vector((.9, -2.6, 1.45)).normalized() * r * 3.6
        tb.look_at(cam, c)
        paths.append(shoot(cam, "blender_mod_" + name, ec.WORK + "/gallery", (480, 480), atm))
        sc.collection.objects.unlink(ob)
    sheet = out + "/blender_modul_tablosu.png"
    sc.view_settings.view_transform = 'Raw'
    tb.contact_sheet(paths, sheet, 8 if len(paths) > 12 else 4)
    return {"sheet": sheet, "modules": len(paths)}


def mannequin(x, z, yaw, mats):
    """1.87 m olcek referansi (oyun karakteri degil)."""
    import bmesh
    bm = bmesh.new()

    def blob(c, s):
        bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=10, radius=1,
                                  matrix=Matrix.Translation(c) @ Matrix.Diagonal((*s, 1)))
    for s in (-1, 1):
        blob((s * .12, 0, .45), (.09, .10, .46))
        blob((s * .30, 0, 1.18), (.07, .08, .34))
    blob((0, 0, 1.22), (.24, .16, .36))
    blob((0, 0, 1.73), (.11, .13, .145))
    me = bpy.data.meshes.new("Olcek")
    bm.to_mesh(me)
    bm.free()
    for q in me.polygons:
        q.use_smooth = True
    me.materials.append(mats)
    o = bpy.data.objects.new("Olcek", me)
    o.location = (x, z, 0)
    o.rotation_euler.z = yaw
    bpy.context.scene.collection.objects.link(o)


VIEWS = {   # ad: (hedef x, z, gercek bakis acisi)
    "merkez_30": (0, 0, 30), "merkez_35": (0, 0, 35), "merkez_40": (0, 0, 40), "merkez_45": (0, 0, 45),
    "revak_30": (-6, 7, 30), "revak_35": (-6, 7, 35), "revak_40": (-6, 7, 40), "revak_45": (-6, 7, 45),
    "kule_35": (6, 8, 35), "kule_30": (6, 8, 30), "on_35": (3, -9, 35), "on_40": (3, -9, 40), "sol_35": (-9, -5, 35),
    # oyuncu on kenarda: ucurumun alti kadraja girer
    "dip_30": (0, -15.7, 30), "dip_35": (0, -15.7, 35), "dip_40": (0, -15.7, 40), "dip_45": (0, -15.7, 45),
    "dipsag_35": (13, -15.7, 35), "dipsol_45": (-13, -15.7, 45),
    # oyun kadraji denetimi: kahraman merkezde ve yurunebilir alanin dort kosesinde; on plan seti ekranda
    "oyun_merkez": (0, -3.2, 35), "oyun_kb": (-9.0, 9.6, 35), "oyun_kd": (6.6, 14.2, 35), "oyun_gd": (12.0, -11.0, 35),
    "oyun_gb": (-15.0, -14.6, 35),
}
FOREGROUND = {"oyun_merkez": ("Fore_L_Bough", "Fore_R_Crystal"), "oyun_kb": ("Fore_L_Chain", "Fore_R_Bough"),
              "oyun_kd": ("Fore_L_Bough", "Fore_R_Bough"), "oyun_gd": ("Fore_L_Chain", "Fore_R_Crystal"),
              "oyun_gb": ("Fore_L_Bough", "Fore_R_Crystal")}


def scene(layout_path, out, views, width=1920):
    L = ec.read_json(layout_path)
    base = os.path.dirname(os.path.abspath(layout_path)).replace("\\", "/")
    atm = L["atmosphere"]
    tb.reset_scene()
    if len({v.endswith("_T3") for v in views}) > 1:
        raise SystemExit("T0 ve _T3 gorusleri ayni kosuda karistirilamaz (kademe malzemeye yazilir)")
    tier = 3 if views[0].endswith("_T3") else 0
    macro = base + "/" + L["floor"]["macro"]
    for rec in ec.MATERIALS:
        build_material(rec, atm, macro=macro, tier=tier)
    obs = load_objects(ec.KIT_BLEND)
    obs.update(load_objects("%s/room_%s.blend" % (ec.WORK, L["scene"])))
    collapse_materials()
    sc = setup_render(64)
    tris = 0
    missing = set()
    for it in L["instances"]:
        src = obs.get(it["module"])
        if not src:
            missing.add(it["module"])
            continue
        o = bpy.data.objects.new(it["module"], src.data)
        o.matrix_world = unity_matrix(it["pos"], it["rot"], it["scale"])
        sc.collection.objects.link(o)
        if it["group"] == "far":
            o.visible_shadow = False
        tris += sum(len(q.vertices) - 2 for q in src.data.polygons)
    if missing:
        raise RuntimeError("eksik modul: %s" % sorted(missing))
    recs = {r["slot"]: r for r in ec.MATERIALS}
    for k, f in enumerate(L["fogCards"]):
        slot = {"mist": "EnvMist", "shaft": "EnvShaft"}[f["kind"]]
        m = build_material(recs[slot], atm, color=f["color"], alpha=f["alpha"], suffix="_%d" % k)
        me = bpy.data.meshes.new("card")
        w, h = f["size"][0] / 2, f["size"][1] / 2
        me.from_pydata([(-w, 0, -h), (w, 0, -h), (w, 0, h), (-w, 0, h)], [], [(0, 1, 2, 3)])
        uv = me.uv_layers.new()
        for i, q in enumerate(((0, 0), (1, 0), (1, 1), (0, 1))):
            uv.data[i].uv = q
        me.materials.append(m)
        o = bpy.data.objects.new("card", me)
        o.matrix_world = unity_matrix(f["pos"], f["rot"], (1, 1, 1))
        o.visible_shadow = False
        sc.collection.objects.link(o)
    sk = atm["sky"]
    me = bpy.data.meshes.new("sky")
    s = sk["size"] / 2
    me.from_pydata([(-s, -s + 40, sk["y"]), (s, -s + 40, sk["y"]), (s, s + 40, sk["y"]), (-s, s + 40, sk["y"])], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new()
    t = sk["size"] / sk["tileMeters"]
    for i, q in enumerate(((0, 0), (t, 0), (t, t), (0, t))):
        uv.data[i].uv = q
    me.materials.append(build_material(recs["EnvSky"], atm, color=sk["color"], suffix="_plane"))
    o = bpy.data.objects.new("sky", me)
    o.visible_shadow = False
    sc.collection.objects.link(o)
    set_world(atm["ambientSky"], atm["ambientEquator"], atm["ambientGround"], atm["ambientIntensity"], atm.get("reflection"))
    for lt in L["lights"]:
        kind = {"point": 'POINT', "spot": 'SPOT', "directional": 'SUN'}[lt["type"]]
        d = bpy.data.lights.new(lt["tag"], kind)
        d.color = lin(lt["color"])
        o = bpy.data.objects.new(lt["tag"], d)
        x, y, z = lt["pos"]
        o.location = (x, z, y)
        if kind == 'SUN':
            d.energy = math.pi * lt["intensity"]
            d.angle = math.radians(3 if lt.get("shadows") else 7)
            d.use_shadow = bool(lt.get("shadows"))
        else:
            d.energy = 39.5 * lt["intensity"]
            d.shadow_soft_size = .5
            d.use_custom_distance = True
            d.cutoff_distance = lt["range"]
            if kind == 'SPOT':
                d.spot_size = math.radians(lt["angle"])
                d.spot_blend = .6
        if "rot" in lt:
            M = unity_matrix((0, 0, 0), lt["rot"], (1, 1, 1))
            fwd = (M.to_3x3() @ Vector((0, 1, 0)))
            o.rotation_euler = fwd.to_track_quat('-Z', 'Y').to_euler()
        sc.collection.objects.link(o)
    sm = bpy.data.materials.new("Olcek")
    nd = Nodes(sm)
    b = nd.n('ShaderNodeBsdfPrincipled')
    b.inputs['Base Color'].default_value = (.30, .28, .27, 1)
    b.inputs['Roughness'].default_value = .5
    nd.link(b.outputs[0], nd.n('ShaderNodeOutputMaterial').inputs[0])
    for x, z in ((0.5, -1.2), (-6.5, 4.5), (5.2, 3.5), (-2.5, -8.5)):
        mannequin(x, z, 0, sm)
    res = (width, round(width * 9 / 16))
    made = []
    dist = 13.5 / (2 * math.tan(math.radians(12)))
    allv = dict(VIEWS)
    allv.update({k: tuple(v) for k, v in L.get("views", {}).items()})     # niyetin kendi gorusleri: (x, z, aci[, uzaklik orani])
    for v in views:
        spec = allv[v.replace("_T3", "")]
        tx, tz, pitch = spec[:3]
        a = math.radians(pitch)
        dd = dist * (spec[3] if len(spec) > 3 else 1.0)
        cam = tb.add_camera("cam_" + v, (tx, tz - dd * math.cos(a), dd * math.sin(a)), (tx, tz, 0))
        cam.data.sensor_fit = 'VERTICAL'
        cam.data.angle = math.radians(24)
        cam.data.clip_end = 400
        cam.data.clip_start = .5
        extra = []
        for name in FOREGROUND.get(v.replace("_T3", ""), ()):
            o = bpy.data.objects.new(name, obs[name].data)
            hh = ec.FIT_DISTANCE * math.tan(math.radians(12))
            sx = -1 if "_L_" in name else 1
            bpy.context.view_layer.update()
            # yerel (x, y uzaga, z yukari) -> kamera (x, z, -y)
            o.matrix_world = cam.matrix_world @ Matrix.Translation((sx * hh * 16 / 9, -hh, -ec.FIT_DISTANCE)) @ \
                Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1)))
            o.visible_shadow = False
            sc.collection.objects.link(o)
            extra.append(o)
        if v.startswith("oyun_"):
            mannequin(tx, tz, 0, sm)
            extra.append(bpy.context.scene.collection.objects[-1])
        made.append(shoot(cam, "blender_%s_%s" % (L["scene"], v), out, res, atm))
        for o in extra:
            bpy.data.objects.remove(o)
    return {"scene": L["scene"], "instancedTris": tris, "objects": len(L["instances"]), "images": made}


if __name__ == "__main__":
    a = tb.script_args()
    if a[0] == "gallery":
        r = gallery(a[1], a[2].split(",") if len(a) > 2 else None)
    else:
        vs = a[3].split(",") if len(a) > 3 and a[3] != "all" else list(VIEWS)
        r = scene(a[1], a[2], vs, int(a[4]) if len(a) > 4 else 1920)
    print("TB_RESULT " + json.dumps(r))
