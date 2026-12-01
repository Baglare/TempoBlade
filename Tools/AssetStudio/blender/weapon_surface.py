"""TempoBlade Asset Studio - Weapon Factory V2 yuzeyleri (Blender icinde calisir).

 - build_mesh(): Part listesini tek ag'a cevirir (UVMap + Drift1 + Drift2 + Col; pisirme icin ek nitelikler)
 - pack(): kaplama adalarini metre olceginde deterministik olarak 1024x1024 atlasa yerlestirir (aynali yuzler ayni adayi paylasir)
 - bake(): veriden (aile "surfaces" tablosu) Cycles dugum agi kurup BaseColor / Normal / MRA / Emission pisirir
 - preview_materials(): pisen dokularla onizleme malzemeleri

Normal haritasi yuksek poligon yerine Cycles Bevel dugumundan (yuvarlatilmis kenar) ve yordamsal kabartmadan gelir;
OpenGL +Y, MikkTSpace tanjant. MRA: R metalik, G AO, B kirik/detay maskesi, A puruzsuzluk.
"""
import math
import os
import random
import struct
import zlib

import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

import tb_common as tb
import weapon_geo as g

EMISSIVE_SLOTS = {g.CORE, g.CRY}
SLOT_SURFACE = {g.OBS: "obsidian", g.MET: "metal", g.CORE: "core", g.TRIM: "trim", g.WRAP: "wrap", g.CRY: "crystal"}

DEFAULTS = {
    "colorA": [0.03, 0.025, 0.045], "colorB": [0.10, 0.085, 0.14], "edgeColor": [0.36, 0.30, 0.52],
    "metallic": 0.2, "smooth": 0.75, "smoothVar": 0.15, "pattern": "none", "patternScale": 1.0, "patternColor": 0.35,
    "bump": 0.4, "facetVar": 0.5, "wear": 0.6, "wearRadius": 0.0014, "bevelRadius": 0.0009, "edgeBand": 0.35, "cavity": 0.7,
    "aoDistance": 0.03, "engraveDepth": 1.0, "engraveColor": None, "emission": [0, 0, 0], "emissionHot": None,
    "emissionBase": 0.0, "emissionFacet": 0.0, "emissionVein": 0.0, "edgeGlow": 0.0, "bandGlow": 0.0, "spill": 0.0, "engraveGlow": 1.0, "glowColor": None,
    "glassVein": 0.0, "glassVeinScale": 1.0, "bandSmooth": 0.0,
    "gradient": 0.0, "gradientColor": [0.2, 0.16, 0.3],
}


# ----------------------------------------------------------------------------
# PNG (bagimsiz ve deterministik)
# ----------------------------------------------------------------------------
def write_png(path, arr):
    """arr: (H, W, 3|4) uint8, ilk satir en ust."""
    h, w, c = arr.shape
    raw = np.concatenate([np.zeros((h, 1), np.uint8), arr.reshape(h, w * c)], axis=1).tobytes()

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6 if c == 4 else 2, 0, 0, 0))
                 + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))
    return path


def to_srgb(a):
    a = np.clip(a, 0, 1)
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * np.power(a, 1 / 2.4) - 0.055)


def u8(a):
    return (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)


# ----------------------------------------------------------------------------
# Atlas
# ----------------------------------------------------------------------------
def _skyline(rects, size):
    """rects: [(w, h, id)] piksel. Sigarsa {id: (x, y, rotated)}."""
    sky = [(0, 0, size)]         # (x, y, genislik)
    out = {}
    for w, h, rid in rects:
        best = None
        for rot in ((False, True) if w != h else (False,)):
            rw, rh = (h, w) if rot else (w, h)
            for i in range(len(sky)):
                x = sky[i][0]
                if x + rw > size:
                    break
                y, rem, j = 0, rw, i
                while rem > 0:
                    y = max(y, sky[j][1])
                    rem -= sky[j][2]
                    j += 1
                if y + rh <= size:
                    key = (y + rh, x)
                    if best is None or key < best[0]:
                        best = (key, i, x, y, rw, rh, rot)
        if best is None:
            return None
        _, i, x, y, rw, rh, rot = best
        out[rid] = (x, y, rot)
        new = [(x, y + rh, rw)]
        rest = []
        for sx, sy, sw in sky:
            if sx + sw <= x or sx >= x + rw:
                rest.append((sx, sy, sw))
            else:
                if sx < x:
                    rest.append((sx, sy, x - sx))
                if sx + sw > x + rw:
                    rest.append((x + rw, sy, sx + sw - x - rw))
        merged = []
        for s in sorted(rest + new):
            if merged and merged[-1][1] == s[1]:
                merged[-1] = (merged[-1][0], s[1], merged[-1][2] + s[2])
            else:
                merged.append(s)
        sky = merged
    return out


def pack(groups, size=1024, pad=5):
    """groups: rol basina Part listesi. Donus: {(grup, part, ada): (olcek_fn)} ve metre basina piksel."""
    boxes = {}
    for gi, parts in enumerate(groups):
        for pi, p in enumerate(parts):
            p.auto_charts()
            for uv, ch in zip(p.fuv, p.fch):
                k = (gi, pi, ch)
                us, vs = [a for a, _ in uv], [b for _, b in uv]
                b = boxes.get(k)
                nb = (min(us), min(vs), max(us), max(vs))
                boxes[k] = nb if b is None else (min(b[0], nb[0]), min(b[1], nb[1]), max(b[2], nb[2]), max(b[3], nb[3]))
    tex = {k: groups[k[0]][k[1]].texel for k in boxes}
    keys = sorted(boxes, key=lambda k: (-max(boxes[k][2] - boxes[k][0], boxes[k][3] - boxes[k][1]) * tex[k], k))

    def attempt(ppm):
        rects = []
        for k in keys:
            b, s = boxes[k], ppm * tex[k]
            rects.append((int(math.ceil((b[2] - b[0]) * s)) + 2 * pad, int(math.ceil((b[3] - b[1]) * s)) + 2 * pad, k))
        return _skyline(rects, size)

    lo, hi, best = 40.0, 3000.0, None
    for _ in range(15):
        mid = (lo + hi) * 0.5
        r = attempt(mid)
        if r:
            lo, best = mid, (mid, r)
        else:
            hi = mid
    if best is None:
        raise RuntimeError("atlas: adalar sigmiyor")
    ppm, place = best

    def uv_of(key, uv, mir):
        b, (x, y, rot) = boxes[key], place[key]
        s = ppm * tex[key]
        u, v = (uv[0] - b[0]) * s + pad, (uv[1] - b[1]) * s + pad
        if rot:      # 90 derece cevir; ada ayna olmaz
            h = (b[3] - b[1]) * s + 2 * pad
            u, v = h - v, u
        return ((x + u) / size + mir, (y + v) / size)

    used = sum((boxes[k][2] - boxes[k][0]) * (boxes[k][3] - boxes[k][1]) * (ppm * tex[k]) ** 2 for k in keys)
    return uv_of, ppm, {"charts": len(keys), "boxFill": round(used / size / size, 3)}


# ----------------------------------------------------------------------------
# Ag
# ----------------------------------------------------------------------------
def split_face(pts):
    """Yuzu tam n-2 ucgene boler; yon korunur ve hicbir kose atilmaz (atilan kose agda delik acar).
    Dortgen kisa kosegenden, disbukey cokgen yelpaze, icbukey cokgen tessellate ile bolunur."""
    n = len(pts)
    if n == 3:
        return [(0, 1, 2)]
    if n == 4:
        if (pts[0] - pts[2]).length_squared <= (pts[1] - pts[3]).length_squared + 1e-12:
            return [(0, 1, 2), (0, 2, 3)]
        return [(0, 1, 3), (1, 2, 3)]
    fan = [(0, i, i + 1) for i in range(1, n - 1)]
    nrm = Vector((0, 0, 0))
    for i in range(1, n - 1):
        nrm += (pts[i] - pts[0]).cross(pts[i + 1] - pts[0])
    if nrm.length < 1e-14:
        return fan
    nrm.normalize()
    concave = any((pts[i] - pts[i - 1]).cross(pts[(i + 1) % n] - pts[i]).dot(nrm) < -1e-9 for i in range(n))
    if not concave:
        return fan
    tris = [tuple(t) for t in tessellate_polygon([pts])]
    if len(tris) != n - 2:      # tessellate neredeyse dogrusal koseyi atabilir
        return fan
    total = sum(((pts[j] - pts[i]).cross(pts[k] - pts[i]).dot(nrm) for i, j, k in tris))
    return tris if total >= 0 else [t[::-1] for t in tris]


def build_mesh(name, parts, gi, uv_of, origin, length, offset=(0, 0, 0), bake=None):
    """bake=None: oyun agi (6 yuva). bake={"surfaces": [...], "map": fn}: pisirme agi (yuzey basina malzeme + nitelikler)."""
    verts, faces = [], []
    f_mat, f_smooth, l_uv, l_drift = [], [], [], []
    v_drift, v_phase, v_shard, v_edge, v_pos, v_map, v_rnd = [], [], [], [], [], [], []
    f_center = []
    off = Vector(offset)
    rng = random.Random(97)
    surf_index = {s: i for i, s in enumerate(bake["surfaces"])} if bake else None
    for pi, p in enumerate(parts):
        base = len(verts)
        prnd = rng.random()
        shift = Vector((rng.random(), rng.random(), rng.random())) * 3.0
        for v, e, bp in zip(p.v, p.edge, p.bp):
            q = v - origin
            verts.append(tuple(q + off))
            v_drift.append(p.drift)
            v_phase.append(p.phase)
            v_shard.append(p.shard)
            v_edge.append(e)
            v_rnd.append(prnd)
            v_pos.append(tuple(v + shift))
            v_map.append((*bake["map"](gi, bp), 1.0) if bake and p.blade_map and bp is not None else (0.0, 0.0, 0.0))
        for f, m, uv, ch, mir in zip(p.f, p.fm, p.fuv, p.fch, p.fmir):
            # Pisirme agi ile oyun agi AYNI kuralla ucgenlenir. Yoksa Unity dortgeni baska kosegenden boler ve
            # tanjant normal haritasi pisirildigi yuzeyle ortusmez.
            pts = [p.v[i] for i in f]
            cen = sum(pts, Vector()) / len(pts) - origin
            uvs = [uv_of((gi, pi, ch), q, mir) for q in uv]
            for t in split_face(pts):
                faces.append([base + f[i] for i in t])
                f_mat.append(surf_index[p.surf.get(m, SLOT_SURFACE[m])] if bake else m)
                f_smooth.append(p.smooth)
                l_uv += [uvs[i] for i in t]
                f_center.append(tuple(cen))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    n = len(me.loops)
    uv0 = me.uv_layers.new(name="UVMap")
    uv0.data.foreach_set("uv", np.array(l_uv, dtype=np.float32).ravel())
    lv = np.empty(n, dtype=np.int32)
    me.loops.foreach_get("vertex_index", lv)
    me.polygons.foreach_set("material_index", np.array(f_mat, dtype=np.int32))
    me.polygons.foreach_set("use_smooth", np.array([s is not None for s in f_smooth]))
    # sert kenar: yumusak parcalarda aciya gore
    if any(s is not None for s in f_smooth):
        sharp = np.zeros(len(me.edges), dtype=bool)
        e2f = {}
        for poly in me.polygons:
            for ek in poly.edge_keys:
                e2f.setdefault(ek, []).append(poly.index)
        for e in me.edges:
            fs = e2f.get(tuple(sorted(e.vertices)), [])
            if len(fs) == 2 and f_smooth[fs[0]] is not None:
                a, b = me.polygons[fs[0]].normal, me.polygons[fs[1]].normal
                sharp[e.index] = a.dot(b) < math.cos(math.radians(min(f_smooth[fs[0]], 89)))
            else:
                sharp[e.index] = True
        me.edges.foreach_set("use_edge_sharp", sharp)
    if bake:
        def attr(nm, typ, dom, arr, field):
            a = me.attributes.new(nm, typ, dom)
            a.data.foreach_set(field, np.asarray(arr, dtype=np.float32).ravel())
        zt = np.clip((np.array(verts)[:, 2] + origin.z) / max(1e-6, length), 0, 1)
        attr("tb_pos", 'FLOAT_VECTOR', 'POINT', v_pos, "vector")
        attr("tb_map", 'FLOAT_VECTOR', 'POINT', v_map, "vector")
        attr("tb_aux", 'FLOAT_VECTOR', 'POINT', np.column_stack([v_edge, zt, v_rnd]), "vector")
        # aynali yuzler ayni rastgele degeri almali: agirlik merkezinin |x|,|y| ozetinden turet
        cen = np.array(f_center)         # ucgenin degil, bolunmeden onceki yuzun merkezi: iki yarisi ayni tonu alir
        hsh = np.sin(np.round(np.abs(cen[:, 0]), 4) * 913.7 + np.round(np.abs(cen[:, 1]), 4) * 371.3
                     + np.round(cen[:, 2], 4) * 127.1) * 43758.5453
        frnd = hsh - np.floor(hsh)
        attr("tb_face", 'FLOAT', 'FACE', frnd, "value")
    else:
        d = np.array([tuple(x) for x in v_drift], dtype=np.float32)[lv]
        ph = np.array(v_phase, dtype=np.float32)[lv]
        uv1 = me.uv_layers.new(name="Drift1")
        uv1.data.foreach_set("uv", d[:, :2].ravel())
        uv2 = me.uv_layers.new(name="Drift2")
        uv2.data.foreach_set("uv", np.column_stack([d[:, 2], ph]).ravel())
        col = me.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
        mats = np.empty(len(me.polygons), dtype=np.int32)
        me.polygons.foreach_get("material_index", mats)
        tot = np.empty(len(me.polygons), dtype=np.int32)
        me.polygons.foreach_get("loop_total", tot)
        glow = np.repeat(np.isin(mats, list(EMISSIVE_SLOTS)).astype(np.float32), tot)
        zt = np.clip((np.array(verts, dtype=np.float32)[lv, 2] - off.z + origin.z) / max(1e-6, length), 0, 1)
        sh = np.array(v_shard, dtype=np.float32)[lv]
        col.data.foreach_set("color", np.column_stack([glow, zt, sh, np.ones(n, np.float32)]).astype(np.float32).ravel())
        me.uv_layers.active_index = 0
        uv0 = me.uv_layers["UVMap"]
        uv0.active_render = True
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


# ----------------------------------------------------------------------------
# Yuzey dugum agi
# ----------------------------------------------------------------------------
class NT:
    def __init__(self, mat):
        mat.use_nodes = True
        self.t = mat.node_tree
        self.t.nodes.clear()

    def node(self, kind, **props):
        n = self.t.nodes.new(kind)
        for k, v in props.items():
            setattr(n, k, v)
        return n

    def set(self, sock, v):
        if isinstance(v, bpy.types.NodeSocket):
            self.t.links.new(v, sock)
        elif isinstance(v, (tuple, list)) and len(v) == 3 and sock.type == 'RGBA':
            sock.default_value = (*v, 1.0)
        else:
            sock.default_value = v

    def math(self, op, a, b=0.0, clamp=False):
        n = self.node("ShaderNodeMath", operation=op, use_clamp=clamp)
        self.set(n.inputs[0], a)
        self.set(n.inputs[1], b)
        return n.outputs[0]

    def mix(self, f, a, b, blend='MIX'):
        n = self.node("ShaderNodeMix", data_type='RGBA', blend_type=blend, clamp_factor=True)
        self.set(n.inputs["Factor"], f)
        ins = [s for s in n.inputs if s.type == 'RGBA']
        self.set(ins[0], a)
        self.set(ins[1], b)
        return next(s for s in n.outputs if s.type == 'RGBA')

    def ramp(self, v, a, b, c=0.0, d=1.0):
        n = self.node("ShaderNodeMapRange", clamp=True, interpolation_type='SMOOTHSTEP')
        for i, x in enumerate((v, a, b, c, d)):
            self.set(n.inputs[i], x)
        return n.outputs[0]

    def attr(self, name):
        return self.node("ShaderNodeAttribute", attribute_name=name, attribute_type='GEOMETRY')

    def xyz(self, v):
        n = self.node("ShaderNodeSeparateXYZ")
        self.set(n.inputs[0], v)
        return n.outputs

    def scale(self, v, s):
        n = self.node("ShaderNodeVectorMath", operation='MULTIPLY')
        self.set(n.inputs[0], v)
        n.inputs[1].default_value = s if isinstance(s, (tuple, list)) else (s, s, s)
        return n.outputs[0]

    def noise(self, vec, scale, detail=3.0, rough=0.55, dist=0.0):
        n = self.node("ShaderNodeTexNoise")
        self.set(n.inputs["Vector"], vec)
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        n.inputs["Distortion"].default_value = dist
        return n.outputs[0]

    def voronoi(self, vec, scale, feature='F1', rand=1.0):
        n = self.node("ShaderNodeTexVoronoi", feature=feature)
        self.set(n.inputs["Vector"], vec)
        n.inputs["Scale"].default_value = scale
        n.inputs["Randomness"].default_value = rand
        return n.outputs["Distance"]

    def wave(self, vec, scale, kind='BANDS', direction='Z', dist=0.0, detail=2.0, dscale=1.0):
        n = self.node("ShaderNodeTexWave", wave_type=kind)
        if kind == 'BANDS':
            n.bands_direction = direction
        self.set(n.inputs["Vector"], vec)
        n.inputs["Scale"].default_value = scale
        n.inputs["Distortion"].default_value = dist
        n.inputs["Detail"].default_value = detail
        n.inputs["Detail Scale"].default_value = dscale
        return next(s for s in n.outputs if s.name in ("Factor", "Fac"))


def pattern_nodes(nt, kind, pos, k):
    """(yukseklik 0-1, renk maskesi 0-1)."""
    if kind == "ripples":          # volkanik cam: kabuksu kirilma halkalari
        big = nt.noise(pos, 7 * k, 2, 0.5)
        w = nt.wave(nt.scale(pos, (1, 1, 0.55)), 9 * k, 'RINGS', dist=7.0, detail=1.5, dscale=0.8)
        return nt.math('ADD', nt.math('MULTIPLY', w, 0.35), nt.math('MULTIPLY', big, 0.65)), nt.ramp(big, 0.35, 0.68)
    if kind == "hammered":
        v = nt.voronoi(pos, 95 * k, 'SMOOTH_F1')
        n = nt.noise(pos, 260 * k, 2)
        return nt.math('ADD', nt.math('MULTIPLY', v, 0.8), nt.math('MULTIPLY', n, 0.2)), nt.ramp(v, 0.15, 0.6)
    if kind == "brushed":
        n = nt.noise(nt.scale(pos, (1, 1, 0.03)), 900 * k, 2, 0.6)
        return n, nt.ramp(n, 0.3, 0.7)
    if kind == "satin":
        n = nt.noise(nt.scale(pos, (0.06, 1, 1)), 700 * k, 2, 0.6)
        b = nt.noise(pos, 18 * k, 2)
        return nt.math('MULTIPLY', n, 0.5), nt.ramp(b, 0.35, 0.65)
    if kind == "damascus":
        w = nt.wave(nt.scale(pos, (1, 1, 0.8)), 95 * k, 'BANDS', 'DIAGONAL', dist=16.0, detail=4.0, dscale=0.55)
        fine = nt.noise(nt.scale(pos, (1, 1, 0.1)), 900, 2)
        return nt.math('MULTIPLY', fine, 0.25), nt.math('MULTIPLY', nt.ramp(w, 0.45, 0.75), 0.8)
    if kind == "leather":
        v = nt.voronoi(pos, 620 * k, 'SMOOTH_F1')
        n = nt.noise(pos, 70 * k, 3)
        return nt.math('ADD', nt.math('MULTIPLY', v, 0.6), nt.math('MULTIPLY', n, 0.5)), nt.ramp(n, 0.35, 0.7)
    if kind == "weave":
        a = nt.wave(pos, 210 * k, 'BANDS', 'Z', dist=0.5)
        b = nt.wave(pos, 210 * k, 'BANDS', 'DIAGONAL', dist=0.5)
        n = nt.noise(pos, 60 * k, 2)
        return nt.math('MULTIPLY', nt.math('ADD', a, b), 0.5), nt.ramp(n, 0.35, 0.7)
    if kind == "stone":
        n = nt.noise(pos, 26 * k, 6, 0.65)
        v = nt.voronoi(pos, 20 * k, 'DISTANCE_TO_EDGE')
        crack = nt.ramp(v, 0.0, 0.035, 0.0, 1.0)
        return nt.math('ADD', nt.math('MULTIPLY', n, 0.6), nt.math('MULTIPLY', crack, 0.4)), nt.ramp(n, 0.3, 0.7)
    if kind == "bone":
        n = nt.noise(nt.scale(pos, (1, 1, 0.12)), 190 * k, 4, 0.6)
        p = nt.voronoi(pos, 240 * k)
        return nt.math('ADD', nt.math('MULTIPLY', n, 0.75), nt.math('MULTIPLY', nt.ramp(p, 0.0, 0.25), 0.25)), nt.ramp(n, 0.3, 0.7)
    if kind == "scales":
        v = nt.voronoi(nt.scale(pos, (1, 1, 0.6)), 120 * k)
        return nt.math('SUBTRACT', 1.0, v), nt.ramp(v, 0.2, 0.7)
    if kind == "circuit":
        v = nt.node("ShaderNodeTexVoronoi", feature='F1', distance='CHEBYCHEV')
        nt.set(v.inputs["Vector"], nt.scale(pos, (1, 1, 0.45)))
        v.inputs["Scale"].default_value = 60 * k
        v.inputs["Randomness"].default_value = 0.75
        d = v.outputs["Distance"]
        st = nt.math('SNAP', d, 0.16)
        return st, nt.ramp(d, 0.2, 0.6)
    if kind == "crystal":
        n = nt.noise(nt.scale(pos, (1, 1, 0.45)), 24 * k, 3, 0.5, 1.0)
        return nt.math('MULTIPLY', n, 0.5), nt.ramp(n, 0.35, 0.68)
    n = nt.noise(pos, 22 * k, 3)
    return n, nt.ramp(n, 0.35, 0.65)


def surface_material(name, params, core_rgb, accent_rgb, map_imgs, size):
    """Yuzey malzemesi ve pisirme ciktilari: {"base","orm","smooth","emit"} renk soketleri + normal BSDF."""
    s = dict(DEFAULTS, **params)
    mat = bpy.data.materials.new("bake_" + name)
    nt = NT(mat)
    lin = lambda c: tb.srgb_to_linear(tuple(c))

    def col(c):
        if isinstance(c, str):
            return lin({"core": core_rgb, "accent": accent_rgb}.get(c) or tb.PALETTE[c])
        return lin(c)

    pos = nt.attr("tb_pos").outputs["Vector"]
    aux = nt.xyz(nt.attr("tb_aux").outputs["Vector"])
    face = nt.attr("tb_face").outputs["Factor"]
    mapv = nt.attr("tb_map").outputs["Vector"]
    mapf = nt.xyz(mapv)[2]
    ma = nt.node("ShaderNodeTexImage", image=map_imgs[0], extension='EXTEND')
    mb = nt.node("ShaderNodeTexImage", image=map_imgs[1], extension='EXTEND')
    nt.set(ma.inputs[0], mapv)
    nt.set(mb.inputs[0], mapv)

    def ch(node):
        n = nt.node("ShaderNodeSeparateColor")
        nt.set(n.inputs[0], node.outputs["Color"])
        return [nt.math('MULTIPLY', o, mapf) for o in n.outputs]

    engrave, eglow, spill = ch(ma)
    eline, band, wline = ch(mb)
    edge_f = nt.math('ADD', nt.math('MULTIPLY', aux[0], nt.math('SUBTRACT', 1.0, mapf)), band, True)
    height, pmask = pattern_nodes(nt, s["pattern"], pos, s["patternScale"])

    # kenar asinmasi: yuvarlatilmis normal ile geometrik normal farki; AO oyuk golgesi
    bev = nt.node("ShaderNodeBevel", samples=8)
    bev.inputs["Radius"].default_value = s["wearRadius"]
    geo = nt.node("ShaderNodeNewGeometry")
    dot = nt.node("ShaderNodeVectorMath", operation='DOT_PRODUCT')
    nt.set(dot.inputs[0], bev.outputs[0])
    nt.set(dot.inputs[1], geo.outputs["Normal"])
    wear = nt.ramp(nt.math('SUBTRACT', 1.0, dot.outputs["Value"]), 0.004, 0.09)
    ao = nt.node("ShaderNodeAmbientOcclusion", samples=8)
    ao.inputs["Distance"].default_value = s["aoDistance"]
    occ = ao.outputs["AO"]
    wear = nt.math('MULTIPLY', wear, nt.ramp(occ, 0.35, 0.85))
    wear = nt.math('MULTIPLY', wear, nt.ramp(nt.noise(pos, 60, 3), 0.25, 0.55, 0.45, 1.0))

    base = nt.mix(nt.math('MULTIPLY', pmask, s["patternColor"]), col(s["colorA"]), col(s["colorB"]))
    if s["facetVar"]:
        base = nt.mix(nt.math('MULTIPLY', nt.ramp(face, 0.25, 1.0), s["facetVar"]), base, col(s["colorB"]))
    if s["gradient"]:
        base = nt.mix(nt.math('MULTIPLY', nt.math('POWER', aux[1], 1.6), s["gradient"]), base, col(s["gradientColor"]))
    gv = None
    if s["glassVein"]:       # cam ici damar: bukulmus, boya uzamis, seyrek kil cizgiler
        warp = nt.node("ShaderNodeVectorMath", operation='ADD')
        nw = nt.node("ShaderNodeTexNoise")
        nt.set(nw.inputs["Vector"], pos)
        nw.inputs["Scale"].default_value = 11.0 * s["glassVeinScale"]
        nt.set(warp.inputs[0], nt.scale(pos, (1, 1, 0.32)))
        nt.set(warp.inputs[1], nt.scale(nw.outputs["Color"], 0.055))
        vd = nt.voronoi(warp.outputs[0], 17.0 * s["glassVeinScale"], 'DISTANCE_TO_EDGE')
        gv = nt.math('MULTIPLY', nt.ramp(vd, 0.0, 0.010, 1.0, 0.0), nt.ramp(nt.noise(pos, 8.0, 2), 0.46, 0.64))
        gv = nt.math('MULTIPLY', gv, s["glassVein"])
        base = nt.mix(nt.math('MULTIPLY', gv, 0.8), base, col(s["edgeColor"]))
    base = nt.mix(nt.math('MULTIPLY', edge_f, s["edgeBand"]), base, col(s["edgeColor"]))
    base = nt.mix(nt.math('MULTIPLY', wear, s["wear"]), base, col(s["edgeColor"]))
    base = nt.mix(nt.math('MULTIPLY', nt.math('MAXIMUM', eline, wline), min(1.0, s["wear"] + 0.2)), base, col(s["edgeColor"]))
    if s["engraveColor"] is not None:
        base = nt.mix(engrave, base, col(s["engraveColor"]))
    else:
        base = nt.mix(nt.math('MULTIPLY', engrave, 0.75), base, (0.004, 0.004, 0.006))
    dark = nt.ramp(occ, 0.0, 0.75, 1.0 - s["cavity"], 1.0)
    cmul = nt.node("ShaderNodeCombineColor")
    for i in range(3):
        nt.set(cmul.inputs[i], dark)
    base = nt.mix(1.0, base, cmul.outputs[0], 'MULTIPLY')

    metal = s["metallic"]
    if s["engraveColor"] is not None and s.get("engraveMetallic") is not None:
        metal = nt.math('ADD', metal, nt.math('MULTIPLY', engrave, s["engraveMetallic"] - s["metallic"]))
    smo = nt.math('ADD', s["smooth"], nt.math('MULTIPLY', nt.math('SUBTRACT', pmask, 0.5), -s["smoothVar"]), True)
    smo = nt.math('ADD', smo, nt.math('MULTIPLY', wear, 0.12), True)
    smo = nt.math('ADD', smo, nt.math('MULTIPLY', edge_f, s["bandSmooth"]), True)
    smo = nt.math('MULTIPLY', smo, nt.ramp(occ, 0.0, 0.6, 0.65, 1.0))

    # isima
    ecol = col(s["emission"])
    hot = col(s["emissionHot"]) if s["emissionHot"] is not None else ecol
    emit = (0.0, 0.0, 0.0)
    strong = any(s[k] for k in ("emissionBase", "emissionFacet", "emissionVein"))
    if strong:
        vein = nt.ramp(nt.voronoi(nt.scale(pos, (1, 1, 0.5)), 34 * s.get("veinScale", 1.0), 'DISTANCE_TO_EDGE'), 0.0, 0.10, 1.0, 0.0)
        lvl = nt.math('ADD', s["emissionBase"], nt.math('MULTIPLY', face, s["emissionFacet"]))
        lvl = nt.math('ADD', lvl, nt.math('MULTIPLY', nt.ramp(nt.noise(pos, 20, 2), 0.35, 0.7), s["emissionFacet"] * 0.6))
        lvl = nt.math('ADD', lvl, nt.math('MULTIPLY', vein, s["emissionVein"]), True)
        lvl = nt.math('ADD', lvl, nt.math('MULTIPLY', wear, 0.35), True)
        emit = nt.mix(nt.ramp(lvl, 0.55, 1.0), ecol, hot)
        mul = nt.node("ShaderNodeVectorMath", operation='SCALE')
        nt.set(mul.inputs[0], emit)
        nt.set(mul.inputs["Scale"], lvl)
        emit = mul.outputs[0]
    glow_rgb = col(s["glowColor"]) if s["glowColor"] is not None else lin(core_rgb)
    lvl = nt.math('ADD', nt.math('MULTIPLY', eline, s["edgeGlow"]), nt.math('MULTIPLY', nt.math('MULTIPLY', spill, spill), s["spill"]))
    if gv is not None:
        lvl = nt.math('ADD', lvl, nt.math('MULTIPLY', gv, 0.22))
    lvl = nt.math('ADD', lvl, nt.math('MULTIPLY', band, s["bandGlow"]))
    lvl = nt.math('ADD', lvl, nt.math('MULTIPLY', eglow, s["engraveGlow"]), True)
    mul = nt.node("ShaderNodeVectorMath", operation='SCALE')
    mul.inputs[0].default_value = glow_rgb
    nt.set(mul.inputs["Scale"], lvl)
    emit = nt.mix(1.0, emit, mul.outputs[0], 'ADD')

    mask = 1.0 if strong else nt.math('MAXIMUM', spill, nt.math('MAXIMUM', eglow, eline))
    orm = nt.node("ShaderNodeCombineColor")
    nt.set(orm.inputs[0], metal)
    nt.set(orm.inputs[1], occ)
    nt.set(orm.inputs[2], mask)

    # normal: yuvarlatilmis kenar + kabartma - kazima
    bn = nt.node("ShaderNodeBevel", samples=12)
    bn.inputs["Radius"].default_value = s["bevelRadius"]
    h = nt.math('SUBTRACT', nt.math('MULTIPLY', height, s["bump"]),
                nt.math('MULTIPLY', nt.math('MAXIMUM', engrave, eglow), s["engraveDepth"]))
    bump = nt.node("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 1.0
    bump.inputs["Distance"].default_value = 0.0006
    nt.set(bump.inputs["Height"], h)
    nt.set(bump.inputs["Normal"], bn.outputs[0])
    bsdf = nt.node("ShaderNodeBsdfDiffuse")
    nt.set(bsdf.inputs["Normal"], bump.outputs[0])
    em = nt.node("ShaderNodeEmission")
    out = nt.node("ShaderNodeOutputMaterial")
    tex = nt.node("ShaderNodeTexImage")
    smo_s = smo
    socks = {"base": base, "orm": orm.outputs[0], "smooth": smo_s, "emit": emit}
    return {"mat": mat, "nt": nt, "socks": socks, "bsdf": bsdf, "em": em, "out": out, "tex": tex}


def bake(bake_obj, surfaces, family_surfaces, core_rgb, accent_rgb, maps, size, samples=16):
    """Donus: {"base","orm","smooth","emit","normal"} numpy (H, W, 4), satir 0 alt."""
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = samples
    scene.cycles.use_denoising = False
    scene.cycles.seed = 7
    imgs = []
    for k in ("a", "b"):
        arr = maps[k]
        im = bpy.data.images.new("tb_map_" + k, width=arr.shape[1], height=arr.shape[0], float_buffer=True, is_data=True, alpha=False)
        px = np.ones((arr.shape[0], arr.shape[1], 4), dtype=np.float32)
        px[..., :3] = arr
        im.pixels.foreach_set(px.ravel())
        im.update()
        imgs.append(im)
    entries = []
    if len(bake_obj.data.materials) != len(surfaces):
        raise RuntimeError("pisirme yuvasi sayisi yuzey sayisindan farkli")
    for i, name in enumerate(surfaces):
        e = surface_material(name, family_surfaces.get(name) or family_surfaces.get("metal", {}), core_rgb, accent_rgb, imgs, size)
        entries.append(e)
        bake_obj.data.materials[i] = e["mat"]
    bpy.ops.object.select_all(action='DESELECT')
    bake_obj.select_set(True)
    bpy.context.view_layer.objects.active = bake_obj
    out = {}
    for pas in ("base", "orm", "smooth", "emit", "normal"):
        img = bpy.data.images.new("bake_" + pas, width=size, height=size, float_buffer=True, is_data=True, alpha=False)
        for e in entries:
            nt = e["nt"].t
            e["tex"].image = img
            nt.nodes.active = e["tex"]
            if pas == "normal":
                nt.links.new(e["bsdf"].outputs[0], e["out"].inputs["Surface"])
            else:
                for l in list(e["em"].inputs["Color"].links):
                    nt.links.remove(l)
                e["nt"].set(e["em"].inputs["Color"], e["socks"][pas])
                nt.links.new(e["em"].outputs[0], e["out"].inputs["Surface"])
        scene.cycles.samples = samples if pas in ("base", "orm", "normal") else max(4, samples // 2)
        if pas == "normal":
            bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT', margin=6, margin_type='EXTEND', use_clear=True)
        else:
            bpy.ops.object.bake(type='EMIT', margin=6, margin_type='EXTEND', use_clear=True)
        buf = np.empty(size * size * 4, dtype=np.float32)
        img.pixels.foreach_get(buf)
        out[pas] = buf.reshape(size, size, 4)
    for e in entries:
        bpy.data.materials.remove(e["mat"])
    for im in imgs:
        bpy.data.images.remove(im)
    return out


def save_textures(baked, out_dir, name):
    """T_<ad>_{BaseColor,Normal,MRA,Emission}.png yazar; (dosya adlari, ham normal istatistigi) dondurur."""
    up = lambda a: a[::-1]
    files = {}
    files["baseColor"] = "T_%s_BaseColor.png" % name
    write_png(os.path.join(out_dir, files["baseColor"]), u8(to_srgb(up(baked["base"])[..., :3])))
    files["normal"] = "T_%s_Normal.png" % name
    nrm = up(baked["normal"])[..., :3].copy()
    empty = np.abs(nrm).sum(axis=2) < 1e-4
    nrm[empty] = (0.5, 0.5, 1.0)
    # Bevel isini ince geometride (ornegin sargi seridi) kendi arka yuzune carpip normali yuzeyin arkasina dusurebilir.
    # Asil cozum o yuzeyde bevelRadius = 0'dir. Kalan texellerde Z en az 0.15'e cekilir; HAM oran manifeste yazilir ve
    # denetim ona bakar (kirpilmis dokuya bakan denetim bu kusuru goremez).
    vec = nrm * 2 - 1
    bad = vec[..., 2] < 0.15
    stats = {"normalBackfacingPerMille": round(1000.0 * float(((vec[..., 2] < 0) & ~empty).sum()) / max(1, int((~empty).sum())), 3)}
    xy = vec[bad][:, :2]
    ln = np.maximum(np.linalg.norm(xy, axis=1, keepdims=True), 1e-6)
    vec[bad] = np.column_stack([xy / ln * math.sqrt(1 - 0.15 ** 2), np.full(len(xy), 0.15)])
    nrm = vec * 0.5 + 0.5
    write_png(os.path.join(out_dir, files["normal"]), u8(nrm))
    files["mra"] = "T_%s_MRA.png" % name
    write_png(os.path.join(out_dir, files["mra"]), u8(np.dstack([up(baked["orm"])[..., :3], up(baked["smooth"])[..., 0]])))
    files["emission"] = "T_%s_Emission.png" % name
    write_png(os.path.join(out_dir, files["emission"]), u8(to_srgb(up(baked["emit"])[..., :3])))
    return files, stats


def preview_materials(tex_dir, files, emission_strength):
    """Alti yuvanin onizleme malzemeleri (hepsi ayni atlasi okur). Gorseller .blend icine paketlenir."""
    imgs = {}
    for k, f in files.items():
        im = bpy.data.images.load(os.path.join(tex_dir, f), check_existing=False)
        im.colorspace_settings.name = 'sRGB' if k in ("baseColor", "emission") else 'Non-Color'
        im.alpha_mode = 'CHANNEL_PACKED'
        im.pack()
        imgs[k] = im
    mats = {}
    for slot in tb.ALL_SLOTS:
        mat = bpy.data.materials.new(slot)
        nt = NT(mat)
        bsdf = nt.node("ShaderNodeBsdfPrincipled")
        out = nt.node("ShaderNodeOutputMaterial")
        uvn = nt.node("ShaderNodeUVMap", uv_map="UVMap")
        t = {}
        for k, im in imgs.items():
            t[k] = nt.node("ShaderNodeTexImage", image=im)
            nt.set(t[k].inputs[0], uvn.outputs[0])
        sep = nt.node("ShaderNodeSeparateColor")
        nt.set(sep.inputs[0], t["mra"].outputs["Color"])
        nt.set(bsdf.inputs["Base Color"], t["baseColor"].outputs["Color"])
        nt.set(bsdf.inputs["Metallic"], sep.outputs[0])
        nt.set(bsdf.inputs["Roughness"], nt.math('SUBTRACT', 1.0, t["mra"].outputs["Alpha"]))
        nm = nt.node("ShaderNodeNormalMap", uv_map="UVMap")
        nt.set(nm.inputs["Color"], t["normal"].outputs["Color"])
        nt.set(bsdf.inputs["Normal"], nm.outputs[0])
        nt.set(bsdf.inputs["Emission Color"], t["emission"].outputs["Color"])
        bsdf.inputs["Emission Strength"].default_value = emission_strength
        nt.t.links.new(bsdf.outputs[0], out.inputs["Surface"])
        mat.diffuse_color = (0.2, 0.18, 0.25, 1)
        mats[slot] = mat
    return mats
