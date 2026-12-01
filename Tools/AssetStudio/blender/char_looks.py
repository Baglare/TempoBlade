"""TempoBlade Character Factory - prosedurel gorunusler (look) ve Cycles bake.

Her look bir Blender malzemesidir ve uc sey uretir: renk, veri (metalik, kenar maskesi,
puruzluluk) ve isima. Bake bu soketleri sirayla Emission'a baglar; normal ve AO ayri gecistir.
Kenar parlakligi/asinmasi Bevel dugumunden (gercek geometri kenari) okunur.
"""
import math
import os

import bpy
import numpy as np

import tb_common as tb

REG = {}           # malzeme adi -> cikis soketleri
JUNK = set()       # bu bake'te cop goruntuye yazilan malzemeler (baska atlasin yuzleri)


def lin(c):
    if isinstance(c, str):
        c = tuple(int(c[i:i + 2], 16) / 255 for i in (1, 3, 5))
    return tb.srgb_to_linear(c)


class NB:
    """Kucuk dugum kurucu."""

    def __init__(self, mat):
        self.t = mat.node_tree
        self.t.nodes.clear()

    def n(self, kind, **kw):
        nd = self.t.nodes.new(kind)
        for k, v in kw.items():
            setattr(nd, k, v)
        return nd

    def link(self, a, b):
        if hasattr(a, "outputs"):
            a = a.outputs[0]
        self.t.links.new(a, b)

    def put(self, sock, v):
        if v is None:
            return
        if isinstance(v, (int, float)):
            sock.default_value = v
        elif isinstance(v, (tuple, list)):
            n = len(sock.default_value)
            sock.default_value = (tuple(v) + (1.0,))[:n]
        else:
            self.link(v, sock)

    def m(self, op, a, b=None, c=None):
        nd = self.n("ShaderNodeMath", operation=op)
        for s, v in zip(nd.inputs, (a, b, c)):
            self.put(s, v)
        return nd.outputs[0]

    def vm(self, op, a, b=None, out=0):
        nd = self.n("ShaderNodeVectorMath", operation=op)
        self.put(nd.inputs[0], a)
        self.put(nd.inputs[1], b)
        return nd.outputs[out]

    def mix(self, f, a, b):
        nd = self.n("ShaderNodeMix", data_type='RGBA')
        self.put(nd.inputs[0], f)
        self.put(nd.inputs[6], a)
        self.put(nd.inputs[7], b)
        return nd.outputs[2]

    def mul(self, col, f):
        nd = self.n("ShaderNodeVectorMath", operation='SCALE')
        self.put(nd.inputs[0], col)
        self.put(nd.inputs["Scale"], f)
        return nd.outputs[0]

    def rng(self, v, a, b, c=0.0, d=1.0, smooth=False):
        nd = self.n("ShaderNodeMapRange")
        nd.clamp = True
        if smooth:
            nd.interpolation_type = 'SMOOTHSTEP'
        for s, x in zip(nd.inputs, (v, a, b, c, d)):
            self.put(s, x)
        return nd.outputs[0]

    def uv(self, layer):
        return self.n("ShaderNodeUVMap", uv_map=layer).outputs[0]

    def xyz(self, v):
        nd = self.n("ShaderNodeSeparateXYZ")
        self.link(v, nd.inputs[0])
        return nd.outputs[0], nd.outputs[1], nd.outputs[2]

    def comb(self, x, y, z=0.0):
        nd = self.n("ShaderNodeCombineXYZ")
        for s, v in zip(nd.inputs, (x, y, z)):
            self.put(s, v)
        return nd.outputs[0]

    def noise(self, vec, scale, detail=3.0, rough=0.5):
        nd = self.n("ShaderNodeTexNoise")
        self.put(nd.inputs["Vector"], vec)
        nd.inputs["Scale"].default_value = scale
        nd.inputs["Detail"].default_value = detail
        nd.inputs["Roughness"].default_value = rough
        return nd.outputs[0]

    def voronoi(self, vec, scale, feature='F1'):
        nd = self.n("ShaderNodeTexVoronoi", feature=feature)
        self.put(nd.inputs["Vector"], vec)
        nd.inputs["Scale"].default_value = scale
        return nd


def common(nb, bevel=0.004):
    """Ortak alanlar: normal, kenar maskesi, sinir uzakligi, faset tonu."""
    geo = nb.n("ShaderNodeNewGeometry")
    bv = nb.n("ShaderNodeBevel", samples=8)
    bv.inputs["Radius"].default_value = bevel
    d = nb.vm('DOT_PRODUCT', bv.outputs[0], geo.outputs["Normal"], out=1)
    edge = nb.rng(d, 0.997, 0.86, 0.0, 1.0)
    u, v, _ = nb.xyz(nb.uv("Part"))
    w, l, _ = nb.xyz(nb.uv("Dim"))
    du = nb.m('MULTIPLY', nb.m('MINIMUM', u, nb.m('SUBTRACT', 1.0, u)), w)
    dv = nb.m('MULTIPLY', nb.m('MINIMUM', v, nb.m('SUBTRACT', 1.0, v)), l)
    bd = nb.m('MINIMUM', du, dv)
    tn = geo.outputs["True Normal"]
    top = nb.vm('DOT_PRODUCT', tn, (0.35, -0.25, 0.75), out=1)
    f2 = nb.vm('DOT_PRODUCT', tn, (-6.3, 4.1, 5.2), out=1)
    fac = nb.m('PINGPONG', nb.m('MULTIPLY', nb.m('FRACT', nb.m('MULTIPLY', f2, 0.9)), 2.0), 1.0)
    return dict(geo=geo, pos=geo.outputs["Position"], bev=bv.outputs[0], edge=edge, u=u, v=v, w=w, l=l, bd=bd,
                top=top, fac=fac, met=nb.uv("Met"))


def finish(nb, mat, color, metal, rough, normal, emit, mask, preview_e=3.0):
    out = nb.n("ShaderNodeOutputMaterial")
    bsdf = nb.n("ShaderNodeBsdfPrincipled")
    nb.put(bsdf.inputs["Base Color"], color)
    nb.put(bsdf.inputs["Metallic"], metal)
    nb.put(bsdf.inputs["Roughness"], rough)
    if normal is not None:
        nb.link(normal, bsdf.inputs["Normal"])
    if emit is not None:
        nb.put(bsdf.inputs["Emission Color"], emit)
        bsdf.inputs["Emission Strength"].default_value = preview_e
    nb.link(bsdf.outputs[0], out.inputs[0])
    em = nb.n("ShaderNodeEmission")
    data = nb.n("ShaderNodeCombineColor")
    for s, v in zip(data.inputs, (metal, mask, rough)):
        nb.put(s, v)

    def const(c):
        r = nb.n("ShaderNodeRGB")
        r.outputs[0].default_value = (tuple(c) + (1.0,))[:4]
        return r.outputs[0]
    col_s = color if hasattr(color, "node") else const(color)
    emit_s = const((0, 0, 0)) if emit is None else (emit if hasattr(emit, "node") else const(emit))
    REG[mat.name] = dict(out=out, bsdf=bsdf, em=em, color=col_s, data=data.outputs[0], emit=emit_s, glows=emit is not None)


def cloth(nb, mat, p):
    c = common(nb, p.get("bevel", 0.005))
    base, hi = lin(p["base"]), lin(p["hi"])
    ct = p.get("cellTone", 0.28)
    # cokgen kumas: voronoi hucresi basina ton + egim (referanstaki duzlemsel kivrim)
    warp = nb.vm('ADD', c["met"], nb.mul(nb.comb(nb.noise(c["met"], 6.0, 2.0), nb.noise(c["met"], 5.0, 2.0)), 0.012))
    st = nb.vm('MULTIPLY', warp, (1.0, 0.42, 1.0))
    vo = nb.voronoi(st, p.get("cell", 11.0))
    cr, _, _ = nb.xyz(vo.outputs["Color"])
    ve = nb.voronoi(st, p.get("cell", 11.0), 'DISTANCE_TO_EDGE')
    line = nb.rng(ve.outputs["Distance"], 0.0, 0.020, 1.0, 0.0)
    tone = nb.m('ADD', nb.m('MULTIPLY', cr, ct), 1.0 - ct * 0.5)
    tone = nb.m('MULTIPLY', tone, nb.rng(c["top"], -0.9, 0.9, p.get("shade", 0.72), 1.22))
    tone = nb.m('MULTIPLY', tone, nb.rng(nb.noise(c["met"], 34.0, 4.0), 0.3, 0.7, 0.93, 1.07))
    col = nb.mul(base, tone)
    col = nb.mix(nb.m('MULTIPLY', line, p.get("lineMix", 0.07)), col, hi)
    col = nb.mix(nb.rng(c["edge"], 0.05, 1.0, 0.0, p.get("edgeMix", 0.65)), col, hi)
    col = nb.mix(nb.rng(c["v"], 0.0, 0.5, p.get("hem", 0.12), 0.0, True), col, lin(p.get("hemColor", p["hi"])))
    mx, my, _ = nb.xyz(c["met"])
    seam = 0.0
    if p.get("stitch"):                               # kenardan 11 mm iceride kesik dikis
        wide = nb.m('GREATER_THAN', c["w"], 0.030)
        dash = nb.m('LESS_THAN', nb.m('FRACT', nb.m('MULTIPLY', nb.m('ADD', mx, my), 55.0)), 0.62)
        on = nb.m('MULTIPLY', nb.m('LESS_THAN', nb.m('ABSOLUTE', nb.m('SUBTRACT', c["bd"], 0.0115)), 0.0016), dash)
        col = nb.mix(nb.m('MULTIPLY', nb.m('MULTIPLY', on, wide), p["stitch"]), col, lin(p.get("stitchColor", "#8d7c9a")))
        seam = nb.m('MULTIPLY', nb.rng(nb.m('ABSOLUTE', nb.m('SUBTRACT', c["bd"], 0.0165)), 0.0, 0.004, 1.0, 0.0), wide)
    tilt = nb.vm('SUBTRACT', vo.outputs["Color"], (0.5, 0.5, 0.5))
    nrm = nb.vm('NORMALIZE', nb.vm('ADD', c["bev"], nb.mul(tilt, p.get("tilt", 0.20))))
    pk = 2 * math.pi / p.get("pitch", 0.0075)
    tw = nb.m('SINE', nb.m('MULTIPLY', nb.m('ADD', mx, nb.m('MULTIPLY', my, 0.7)), pk))
    tw2 = nb.m('SINE', nb.m('MULTIPLY', nb.m('SUBTRACT', mx, nb.m('MULTIPLY', my, 1.3)), pk))
    hgt = nb.m('ADD', nb.m('MULTIPLY', nb.m('ADD', tw, tw2), 0.12), nb.m('MULTIPLY', seam, -0.8))
    bp = nb.n("ShaderNodeBump")
    bp.inputs["Strength"].default_value = p.get("weave", 0.16)
    bp.inputs["Distance"].default_value = 0.002
    nb.put(bp.inputs["Height"], hgt)
    nb.link(nrm, bp.inputs["Normal"])
    r = p.get("rough", 0.78)
    finish(nb, mat, col, 0.0, nb.rng(c["edge"], 0.0, 1.0, r, r - 0.18), bp.outputs[0], None, c["edge"])


def metal(nb, mat, p):
    c = common(nb, p.get("bevel", 0.004))
    base, hi = lin(p["base"]), lin(p["hi"])
    fc = p.get("facet", 0.28)
    tone = nb.m('MULTIPLY', nb.rng(c["top"], -0.9, 0.9, p.get("shade", 0.65), 1.3), nb.rng(c["fac"], 0.0, 1.0, 1 - fc, 1 + fc))
    nz = nb.noise(c["pos"], 26.0, 6.0, 0.62)
    tone = nb.m('MULTIPLY', tone, nb.rng(nz, 0.3, 0.7, 0.90, 1.10))
    col = nb.mul(base, tone)
    wear = nb.m('MULTIPLY', nb.rng(c["edge"], 0.04, 0.8, 0.0, 1.0), nb.rng(nb.noise(c["pos"], 60.0, 5.0, 0.7), 0.30, 0.60, 0.45, 1.0))
    col = nb.mix(nb.m('MULTIPLY', wear, p.get("wear", 0.85)), col, hi)
    scr = nb.noise(nb.vm('MULTIPLY', c["pos"], (9.0, 9.0, 120.0)), 4.0, 2.0)
    r = p.get("rough", 0.36)
    rough = nb.m('ADD', nb.rng(scr, 0.3, 0.7, r - 0.06, r + 0.10), nb.m('MULTIPLY', wear, -0.08))
    g = 0.0
    if p.get("inset"):                                # kenara paralel oyma cizgi
        g = nb.rng(nb.m('ABSOLUTE', nb.m('SUBTRACT', c["bd"], p["inset"])), 0.0, 0.0022, 1.0, 0.0)
        g = nb.m('MULTIPLY', g, nb.m('MULTIPLY', nb.m('GREATER_THAN', c["w"], 0.06), nb.m('GREATER_THAN', c["l"], 0.05)))
        col = nb.mix(nb.m('MULTIPLY', g, 0.5), col, hi)
    bp = nb.n("ShaderNodeBump")
    bp.inputs["Strength"].default_value = 0.22
    bp.inputs["Distance"].default_value = 0.0015
    nb.put(bp.inputs["Height"], nb.m('ADD', nb.m('MULTIPLY', nz, 0.6), nb.m('MULTIPLY', g, -0.8)))
    nb.link(c["bev"], bp.inputs["Normal"])
    finish(nb, mat, col, p.get("metal", 0.8), rough, bp.outputs[0], None, c["edge"])


def skin(nb, mat, p):
    c = common(nb, 0.002)
    nz = nb.noise(c["pos"], 18.0, 3.0)
    col = nb.mix(nb.rng(nz, 0.35, 0.75, 0.0, 0.10), lin(p.get("base", "#dcbab0")), lin(p.get("warm", "#b9807c")))
    col = nb.mul(col, nb.rng(c["top"], -0.9, 0.6, 0.80, 1.04))
    emit = None
    if p.get("face"):
        img, glow_img = p["face"]
        tx = nb.n("ShaderNodeTexImage", image=img, interpolation='Cubic', extension='CLIP')
        nb.link(nb.uv("Part"), tx.inputs[0])
        ny = nb.xyz(c["geo"].outputs["Normal"])[1]
        fr = nb.m('MULTIPLY', nb.rng(ny, -0.05, -0.30, 0.0, 1.0), c["w"])
        col = nb.mix(nb.m('MULTIPLY', tx.outputs[1], fr), col, tx.outputs[0])
        gx = nb.n("ShaderNodeTexImage", image=glow_img, interpolation='Linear', extension='CLIP')
        nb.link(nb.uv("Part"), gx.inputs[0])
        emit = nb.mul(lin(p.get("eyeGlow", "#8B5CF6")), nb.m('MULTIPLY', nb.xyz(gx.outputs[0])[0], fr))
    finish(nb, mat, col, 0.0, p.get("rough", 0.52), None, emit, 0.0, preview_e=p.get("eyePreview", 0.0))


def glove(nb, mat, p):
    """Parmaksiz eldiven: 'aux' niteligi (parmak boyunca 0..1) esigi -> temiz sinir."""
    c = common(nb, 0.002)
    cut = p.get("cut", 0.50)
    aux = nb.n("ShaderNodeAttribute", attribute_name="aux").outputs["Fac"]
    nz = nb.noise(c["pos"], 70.0, 4.0)
    le = nb.mul(lin(p.get("base", "#1d1922")), nb.m('MULTIPLY', nb.rng(nz, 0.3, 0.7, 0.8, 1.25), nb.rng(c["top"], -0.9, 0.9, 0.75, 1.3)))
    if p.get("full"):
        col = le
    else:
        cuff = nb.rng(nb.m('ABSOLUTE', nb.m('SUBTRACT', aux, cut - 0.03)), 0.0, 0.022, 1.0, 0.0)
        le = nb.mix(nb.m('MULTIPLY', cuff, 0.5), le, lin("#5a4d68"))
        sk = nb.mul(lin(p.get("skin", "#d6b4ab")), nb.rng(c["top"], -0.9, 0.6, 0.8, 1.04))
        col = nb.mix(nb.rng(aux, cut, cut + 0.015, 0.0, 1.0), le, sk)
    finish(nb, mat, col, p.get("metal", 0.0), 0.55, None, None, 0.0)


def hair(nb, mat, p):
    c = common(nb, 0.0025)
    base, mid, tip = lin(p["base"]), lin(p["mid"]), lin(p["tip"])
    st = nb.noise(nb.comb(nb.m('MULTIPLY', c["u"], 16.0), nb.m('MULTIPLY', c["v"], 1.1), nb.m('MULTIPLY', c["l"], 37.0)), 1.6, 3.0, 0.6)
    col = nb.mix(nb.m('MULTIPLY', nb.rng(st, 0.36, 0.66, 0.0, 1.0), 0.75), base, mid)
    band = nb.m('MULTIPLY', nb.rng(nb.m('ABSOLUTE', nb.m('SUBTRACT', c["v"], 0.56)), 0.02, 0.20, 1.0, 0.0, True), nb.rng(st, 0.40, 0.62, 0.15, 1.0))
    col = nb.mix(nb.m('MULTIPLY', band, p.get("band", 0.10)), col, tip)
    col = nb.mix(nb.rng(c["v"], 0.42, 0.0, 0.0, 0.50, True), col, tip)
    col = nb.mix(nb.rng(c["edge"], 0.1, 1.0, 0.0, 0.16), col, tip)
    col = nb.mul(col, nb.rng(c["v"], 0.55, 1.0, 1.0, 0.55, True))
    col = nb.mul(col, nb.rng(c["top"], -0.9, 0.8, 0.62, 1.25))
    bp = nb.n("ShaderNodeBump")
    bp.inputs["Strength"].default_value = 0.20
    bp.inputs["Distance"].default_value = 0.0015
    nb.put(bp.inputs["Height"], st)
    nb.link(c["bev"], bp.inputs["Normal"])
    finish(nb, mat, col, 0.0, p.get("rough", 0.66), bp.outputs[0], None, c["edge"])


def glow(nb, mat, p):
    c = common(nb, 0.002)
    col = lin(p["base"])
    core = nb.mix(nb.rng(nb.m('ABSOLUTE', nb.m('SUBTRACT', c["u"], 0.5)), 0.0, 0.35, p.get("core", 0.45), 0.0, True),
                  col, lin(p.get("coreColor", "#efe4ff")))
    finish(nb, mat, tuple(x * 0.35 for x in col), 0.0, 0.3, None, core, 1.0, preview_e=p.get("strength", 1.5))


def void(nb, mat, p):
    """Astral bosluk: gece laciverti + bulutsu + yildizlar (sonuk isima)."""
    c = common(nb, 0.002)
    neb = nb.noise(c["pos"], p.get("neb", 5.0), 5.0, 0.6)
    n2 = nb.noise(nb.vm('ADD', c["pos"], (3.1, 1.7, 0.4)), 9.0, 4.0)
    col = nb.mix(nb.rng(neb, 0.42, 0.72, 0.0, 1.0), lin("#07040f"), lin("#3b1d86"))
    col = nb.mix(nb.rng(n2, 0.60, 0.80, 0.0, 0.8), col, lin("#8B5CF6"))
    v1, v2 = nb.voronoi(c["pos"], 34.0), nb.voronoi(c["pos"], 15.0)
    star = nb.m('MAXIMUM', nb.rng(v1.outputs["Distance"], 0.07, 0.16, 1.0, 0.0), nb.rng(v2.outputs["Distance"], 0.05, 0.12, 1.0, 0.0))
    em = nb.mix(star, nb.mul(col, 0.8), (1.0, 0.95, 1.0, 1.0))
    em = nb.mix(nb.m('MULTIPLY', c["edge"], 0.6), em, lin("#8B5CF6"))
    finish(nb, mat, nb.mul(col, 0.4), 0.1, 0.35, None, em, star, preview_e=1.3)


KINDS = dict(cloth=cloth, metal=metal, skin=skin, glove=glove, hair=hair, glow=glow, void=void)

DEFAULT = {
    "cloth_dark": dict(kind="cloth", base="#1d1925", hi="#8e82a3", stitch=0.30, cellTone=0.80, tilt=0.50, lineMix=0.16, hem=0.05),
    "cloth_coat": dict(kind="cloth", base="#231e2d", hi="#9b8fb2", stitch=0.30, cellTone=0.95, tilt=0.62, cell=7.0, lineMix=0.20, hem=0.06),
    "cloth_black": dict(kind="cloth", base="#17141d", hi="#62547a", cellTone=0.30, tilt=0.14, cell=14.0, hem=0.0),
    "cloth_trouser": dict(kind="cloth", base="#1b1822", hi="#675d7c", cellTone=0.55, tilt=0.34, cell=12.0, hem=0.0),
    "cloth_bone": dict(kind="cloth", base="#cfc5cb", hi="#f4eef2", hemColor="#a99cae", hem=0.30, stitch=0.25, stitchColor="#9a8fa0",
                       cellTone=0.16, tilt=0.20, edgeMix=0.5, lineMix=0.10, shade=0.80, cell=8.0),
    "cloth_wine": dict(kind="cloth", base="#701640", hi="#c04a80", hemColor="#8d2355", hem=0.35, cellTone=0.36, tilt=0.26, cell=8.0, edgeMix=0.5),
    "cloth_wine_dark": dict(kind="cloth", base="#4d1029", hi="#93345c", hemColor="#6b1a3c", hem=0.25, stitch=0.3, cellTone=0.30, tilt=0.20,
                            cell=8.0, edgeMix=0.5),
    "leather": dict(kind="cloth", base="#1a171f", hi="#6c5f7c", cellTone=0.12, tilt=0.05, weave=0.06, rough=0.5, stitch=0.5, hem=0.0,
                    cell=20.0, lineMix=0.0),
    "plate": dict(kind="metal", base="#37323f", hi="#b3a9c4", metal=0.45, rough=0.36, facet=0.30, inset=0.013),
    "plate_dark": dict(kind="metal", base="#25222c", hi="#9288a6", metal=0.45, rough=0.34, facet=0.28, inset=0.013),
    "plate_face": dict(kind="metal", base="#3a3549", hi="#9c90b8", metal=0.55, rough=0.26, facet=0.45, wear=0.7),
    "steel": dict(kind="metal", base="#8d879d", hi="#eee8f8", metal=0.45, rough=0.32, facet=0.24, inset=0.013),
    "steel_bright": dict(kind="metal", base="#c4c0ce", hi="#ffffff", metal=0.45, rough=0.24, facet=0.18),
    "gold": dict(kind="metal", base="#b8965c", hi="#f4e2b8", metal=0.60, rough=0.30, facet=0.16, bevel=0.0018, wear=0.75),
    "horn": dict(kind="metal", base="#1d1826", hi="#6d5c8c", metal=0.25, rough=0.34, facet=0.35),
    "bone_hard": dict(kind="metal", base="#cdbfc4", hi="#fff7f5", metal=0.0, rough=0.55, facet=0.12),
    "skin": dict(kind="skin"),
    "skin_face": dict(kind="skin", face=True),
    "glove": dict(kind="glove"),
    "glove_full": dict(kind="glove", full=True),
    "hair": dict(kind="hair", base="#0f0c16", mid="#1f192c", tip="#54456f"),
    "hair_white": dict(kind="hair", base="#9d93ab", mid="#d6cfdd", tip="#f6f2f8", band=0.15),
    "glow_violet": dict(kind="glow", base="#8B5CF6"),
    "glow_cyan": dict(kind="glow", base="#22D3EE", coreColor="#e6fbff"),
    "glow_red": dict(kind="glow", base="#b3203f", coreColor="#ff8a9c"),
    "glow_gold": dict(kind="glow", base="#cdb274", coreColor="#fff2cc", core=0.35),   # yalniz T4 hale (Art Bible 3.2)
    "void": dict(kind="void"),
}


class Looks:
    def __init__(self, spec):
        self.spec = spec
        self.face = None

    def __call__(self, name):
        m = bpy.data.materials.get("LK_" + name)
        if m:
            return m
        over = self.spec.get("looks", {}).get(name, {})
        cfg = dict(DEFAULT.get(over.get("from", name), {}))
        cfg.update(over)
        if "kind" not in cfg:
            raise KeyError("tanimsiz gorunus: " + name)
        m = bpy.data.materials.new("LK_" + name)
        m.use_nodes = True
        nb = NB(m)
        if cfg.get("face"):
            cfg["face"] = self.face_images()
        KINDS[cfg["kind"]](nb, m, cfg)
        return m

    def face_images(self):
        if self.face is None:
            from char_head import paint_face
            size = 1024
            rgba, gl = paint_face(size, self.spec.get("face", {}))
            d = os.path.join(os.environ.get("TB_STUDIO_WORK", "D:/TempoBladeStudio"), "work", "character", self.spec["id"])
            fa, fb = os.path.join(d, "face_paint.png"), os.path.join(d, "face_glow.png")
            save_png(fa, rgba)
            save_png(fb, np.dstack([gl, gl, gl]).astype(np.float32))
            im = bpy.data.images.load(fa)
            im.alpha_mode = 'CHANNEL_PACKED'
            g = bpy.data.images.load(fb)
            g.colorspace_settings.name = 'Non-Color'
            self.face = (im, g)
        return self.face


# ------------------------------------------------------------ bake

def use_gpu(scene):
    scene.render.engine = 'CYCLES'
    if hasattr(scene.render, "use_texture_cache"):
        scene.render.use_texture_cache = False        # 5.3: onbellek yuz boyasini dusuk mip'ten okuyor
    if os.environ.get("TB_CYCLES") == "CPU":
        scene.cycles.device = 'CPU'
        return "CPU"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA"):
            try:
                prefs.compute_device_type = kind
            except TypeError:
                continue
            prefs.get_devices()
            if any(d.type == kind for d in prefs.devices):
                for d in prefs.devices:
                    d.use = d.type == kind
                scene.cycles.device = 'GPU'
                return kind
    except Exception as ex:
        print("GPU yok:", ex)
    return "CPU"


def set_pass(kind):
    for name, r in REG.items():
        m = bpy.data.materials.get(name)
        if not m:
            continue
        t = m.node_tree
        for l in list(r["out"].inputs[0].links):
            t.links.remove(l)
        if kind in ("color", "data", "emit"):
            for l in list(r["em"].inputs[0].links):
                t.links.remove(l)
            t.links.new(r[kind], r["em"].inputs[0])
            t.links.new(r["em"].outputs[0], r["out"].inputs[0])
        else:
            t.links.new(r["bsdf"].outputs[0], r["out"].inputs[0])


def bake_set(objs, size, groups, samples=12, ao_samples=48, margin=6):
    """objs: ayni atlasi paylasan nesneler. groups: [(hedefler, gorunenler)] (form takimlari ayri AO alir)."""
    scene = bpy.context.scene
    print("bake aygiti:", use_gpu(scene))
    scene.cycles.use_denoising = False
    out = {}
    all_mesh = [o for o in bpy.data.objects if o.type == 'MESH']
    glows = any(REG[s.material.name]["glows"] for o in objs for s in o.material_slots if s.material.name not in JUNK)
    junk = bpy.data.images.new("bake_junk", 16, 16, float_buffer=True)
    for kind in ("color", "data", "emit", "normal", "ao"):
        if kind == "emit" and not glows:
            continue
        img = bpy.data.images.new("bake_" + kind, size, size, alpha=True, float_buffer=True)
        img.colorspace_settings.name = 'Non-Color'
        fill = {"normal": (0.5, 0.5, 1.0, 0.0), "ao": (1, 1, 1, 0.0)}.get(kind, (0, 0, 0, 0.0))
        img.pixels.foreach_set(np.tile(np.array(fill, np.float32), size * size))
        set_pass(kind)
        for o in objs:
            for sl in o.material_slots:
                t = sl.material.node_tree
                nd = t.nodes.get("BAKE") or t.nodes.new("ShaderNodeTexImage")
                nd.name = "BAKE"
                nd.image = junk if sl.material.name in JUNK else img
                for n in t.nodes:
                    n.select = False
                nd.select = True
                t.nodes.active = nd
            o.data.uv_layers.active = o.data.uv_layers["UVMap"]
            o.data.uv_layers["UVMap"].active_render = True
        scene.cycles.samples = ao_samples if kind == "ao" else samples
        for targets, visible in groups:
            targets = [o for o in targets if o in objs]
            if not targets:
                continue
            for o in all_mesh:
                o.hide_render = not (o in visible or o in targets)
            for o in bpy.data.objects:
                o.select_set(o in targets)
            bpy.context.view_layer.objects.active = targets[0]
            bt = {"normal": 'NORMAL', "ao": 'AO'}.get(kind, 'EMIT')
            kw = dict(type=bt, margin=margin, use_clear=False, use_selected_to_active=False)
            if bt == 'NORMAL':
                kw.update(normal_space='TANGENT')
            bpy.ops.object.bake(**kw)
        buf = np.empty(size * size * 4, np.float32)
        img.pixels.foreach_get(buf)
        out[kind] = buf.reshape(size, size, 4).copy()
        bpy.data.images.remove(img)
    bpy.data.images.remove(junk)
    for o in all_mesh:
        o.hide_render = False
    set_pass("bsdf")
    return out


def to_srgb(a):
    a = np.clip(a, 0, 1)
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * np.power(a, 1 / 2.4) - 0.055)


def save_png(path, arr):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    h, w = arr.shape[:2]
    alpha = arr.shape[2] == 4
    if not alpha:
        arr = np.dstack([arr, np.ones((h, w), np.float32)])
    im = bpy.data.images.new("save", w, h, alpha=alpha, float_buffer=False)
    im.colorspace_settings.name = 'Non-Color'          # degerler oldugu gibi yazilir
    if alpha:
        im.alpha_mode = 'CHANNEL_PACKED'
    im.pixels.foreach_set(arr.astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


def write_textures(baked, prefix, ao_in_color=0.45):
    """Sozlesme bolum 3: BaseColor (sRGB), Normal (OpenGL), MRA (R metalik, G AO, B maske, A puruzsuzluk), Emission."""
    files = {}
    ao = baked["ao"][..., 0]
    col = baked["color"][..., :3] * (1 - ao_in_color * (1 - ao))[..., None]     # boyanmis temas golgesi
    save_png(prefix + "_BaseColor.png", to_srgb(col))
    files["baseColor"] = prefix + "_BaseColor.png"
    save_png(prefix + "_Normal.png", np.clip(baked["normal"][..., :3], 0, 1))
    files["normal"] = prefix + "_Normal.png"
    d = baked["data"]
    save_png(prefix + "_MRA.png", np.clip(np.dstack([d[..., 0], ao, d[..., 1], 1 - d[..., 2]]), 0, 1))
    files["mra"] = prefix + "_MRA.png"
    if "emit" in baked and baked["emit"][..., :3].max() > 0.02:
        save_png(prefix + "_Emission.png", to_srgb(baked["emit"][..., :3]))
        files["emission"] = prefix + "_Emission.png"
    return files


def final_material(name, files, rim=0.55, emission=1.0, rim_color="#8B5CF6"):
    """Onizleme malzemesi: bake dokulari + mor kenar isigi (Unity shader'inin karsiligi)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nb = NB(m)
    out = nb.n("ShaderNodeOutputMaterial")
    b = nb.n("ShaderNodeBsdfPrincipled")

    def tex(key, cs):
        im = bpy.data.images.load(files[key], check_existing=True)
        im.colorspace_settings.name = cs
        if key == "mra":
            im.alpha_mode = 'CHANNEL_PACKED'
        t = nb.n("ShaderNodeTexImage", image=im)
        nb.link(nb.uv("UVMap"), t.inputs[0])
        return t
    nb.link(tex("baseColor", 'sRGB').outputs[0], b.inputs["Base Color"])
    d = tex("mra", 'Non-Color')
    sp = nb.n("ShaderNodeSeparateColor")
    nb.link(d.outputs[0], sp.inputs[0])
    nb.link(sp.outputs[0], b.inputs["Metallic"])
    nb.link(nb.m('SUBTRACT', 1.0, d.outputs[1]), b.inputs["Roughness"])
    nm = nb.n("ShaderNodeNormalMap")
    nm.uv_map = "UVMap"
    nb.link(tex("normal", 'Non-Color').outputs[0], nm.inputs["Color"])
    nb.link(nm.outputs[0], b.inputs["Normal"])
    lw = nb.n("ShaderNodeLayerWeight")
    nb.link(nm.outputs[0], lw.inputs["Normal"])
    e = nb.mul(lin(rim_color), nb.m('MULTIPLY', nb.m('POWER', lw.outputs["Facing"], 5.0), rim))
    if "emission" in files:
        g = nb.n("ShaderNodeVectorMath", operation='SCALE')
        g.name, g["base"] = "EMIT_GAIN", emission
        nb.link(tex("emission", 'sRGB').outputs[0], g.inputs[0])
        g.inputs["Scale"].default_value = emission
        e = nb.vm('ADD', e, g.outputs[0])
    nb.link(e, b.inputs["Emission Color"])
    b.inputs["Emission Strength"].default_value = 1.0
    nb.link(b.outputs[0], out.inputs[0])
    return m
