"""TempoBlade Asset Studio - Weapon Factory (Blender icinde calisir).

Bir "silah DNA'si" (tb.weapon/1 JSON) okur ve su ciktilari uretir:
  - Parca basina FBX (main / off), adlandirilmis cerceveler: Grip, GripOff, BladeBase, BladeTip, EdgeRef
  - <id>.weapon.json manifesti (olculer, ucgen sayisi, malzeme yuvalari, parca tablosu)
  - Onizleme tabakasi: 4 aci + kirilma durumlari (0 / 0.5 / 1) + siluet

Sanat doktrini "Kabuk ve Oz": her silahin gercek govdesi isiktan bir ozdur (AF_Core);
obsidyen kabuk onu sarar ve fay hatlarindan kirilir. Kirilma miktari tek bir
shader parametresidir (_Fracture); parca basina suruklenme vektoru silah cercevesi
bilesenleri olarak UV kanallarina yazilir:
  UV1 (Drift1) = (kenar ekseni, yuz ekseni)   UV2 (Drift2) = (boy ekseni, faz)
  Renk (Col)   = (isima maskesi, boy boyunca t, parca kimligi, 1)

Kullanim:
  blender -b --python weapon_factory.py -- --spec SPEC.json --out OUT_DIR [--preview-dir DIR] [--no-preview]
"""
import math
import os
import random
import sys

import bpy
import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tb_common as tb  # noqa: E402

MAT_INDEX = {name: i for i, name in enumerate(tb.ALL_SLOTS)}
OBS, MET, CORE, TRIM, WRAP, CRY = (MAT_INDEX[n] for n in tb.ALL_SLOTS)
EMISSIVE_SLOTS = {CORE, CRY}


# ----------------------------------------------------------------------------
# Yardimcilar
# ----------------------------------------------------------------------------
def interp(keys, t, default=0.0):
    """[[t, deger], ...] parcali dogrusal ara degerleme."""
    if not keys:
        return default
    if isinstance(keys, (int, float)):
        return float(keys)
    keys = sorted(keys, key=lambda k: k[0])
    if t <= keys[0][0]:
        return keys[0][1]
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        if t <= t1:
            u = 0.0 if t1 == t0 else (t - t0) / (t1 - t0)
            return v0 + (v1 - v0) * u
    return keys[-1][1]


def smooth01(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


class Piece:
    """Tek bir kati parca + shader icin tasidigi veriler."""

    def __init__(self, bm, drift=(0, 0, 0), phase=0.0, shard=0.0, smooth=False, name=""):
        self.bm = bm
        self.drift = Vector(drift)   # silah cercevesi: (kenar X, yuz Y, boy Z), metre
        self.phase = phase
        self.shard = shard
        self.smooth = smooth
        self.name = name


def sweep_tube(points, radii, sides=8, mat=MET, cap=True, up_hint=Vector((0, 1, 0))):
    """Bir cizgi boyunca tup. radii: tek deger ya da nokta basina liste."""
    bm = bmesh.new()
    pts = [Vector(p) for p in points]
    if isinstance(radii, (int, float)):
        radii = [radii] * len(pts)
    rings = []
    prev_n = None
    for i, p in enumerate(pts):
        if i == 0:
            tan = (pts[1] - pts[0])
        elif i == len(pts) - 1:
            tan = (pts[-1] - pts[-2])
        else:
            tan = (pts[i + 1] - pts[i - 1])
        tan.normalize()
        n = up_hint - tan * up_hint.dot(tan)
        if n.length < 1e-5:
            n = Vector((1, 0, 0)) - tan * tan.x
        n.normalize()
        if prev_n is not None and n.dot(prev_n) < 0:
            n = -n
        prev_n = n
        b = tan.cross(n)
        ring = []
        for k in range(sides):
            a = 2 * math.pi * k / sides
            ring.append(bm.verts.new(p + (n * math.cos(a) + b * math.sin(a)) * radii[i]))
        rings.append(ring)
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(sides):
            f = bm.faces.new((r0[k], r0[(k + 1) % sides], r1[(k + 1) % sides], r1[k]))
            f.material_index = mat
    if cap:
        for ring in (rings[0], rings[-1]):
            try:
                f = bm.faces.new(ring)
                f.material_index = mat
            except ValueError:
                pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def bipyramid(base, tip, radius, sides=5, mat=CRY, waist=0.35, tail=0.25, twist=0.0):
    """Kristal: bel noktasindan iki uca sivrilen cok yuzlu."""
    bm = bmesh.new()
    base, tip = Vector(base), Vector(tip)
    axis = tip - base
    length = axis.length
    axis.normalize()
    n = Vector((0, 1, 0)) - axis * axis.y
    if n.length < 1e-5:
        n = Vector((1, 0, 0))
    n.normalize()
    b = axis.cross(n)
    mid = base + axis * length * waist
    ring = []
    for k in range(sides):
        a = twist + 2 * math.pi * k / sides
        ring.append(bm.verts.new(mid + (n * math.cos(a) + b * math.sin(a)) * radius))
    v_tip = bm.verts.new(tip)
    v_tail = bm.verts.new(base - axis * length * tail * 0.0)
    for k in range(sides):
        bm.faces.new((ring[k], ring[(k + 1) % sides], v_tip)).material_index = mat
        bm.faces.new((ring[(k + 1) % sides], ring[k], v_tail)).material_index = mat
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def prism(outline_xz, depth, mat=TRIM, y=0.0):
    """XZ duzleminde bir cevre cizgisini Y boyunca kalinlastirir."""
    bm = bmesh.new()
    front = [bm.verts.new((x, y - depth / 2, z)) for x, z in outline_xz]
    back = [bm.verts.new((x, y + depth / 2, z)) for x, z in outline_xz]
    n = len(outline_xz)
    bm.faces.new(front).material_index = mat
    bm.faces.new(list(reversed(back))).material_index = mat
    for k in range(n):
        bm.faces.new((front[k], back[k], back[(k + 1) % n], front[(k + 1) % n])).material_index = mat
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def star_outline(rx, rz_up, rz_down, waist, cx=0.0, cz=0.0):
    """Dort koseli yildiz (sancaklardaki motif)."""
    w = waist
    return [
        (cx + rx, cz), (cx + w, cz + w), (cx, cz + rz_up), (cx - w, cz + w),
        (cx - rx, cz), (cx - w, cz - w), (cx, cz - rz_down), (cx + w, cz - w),
    ]


# ----------------------------------------------------------------------------
# Bicak
# ----------------------------------------------------------------------------
def section_points(kind, w_edge, w_back, th):
    """Kesit: +X keskin kenar, -X sirt. Saat yonunun tersine (x, y)."""
    if kind == "single":       # tek agizli: sirt kalin ve duz
        return [(w_edge, 0.0), (w_edge * 0.15, th), (-w_back, th * 0.85), (-w_back, -th * 0.85), (w_edge * 0.15, -th)]
    if kind == "hex":          # ortasi duz, kenarlari pahli
        k = 0.5
        return [(w_edge, 0.0), (w_edge * k, th), (-w_back * k, th), (-w_back, 0.0), (-w_back * k, -th), (w_edge * k, -th)]
    return [(w_edge, 0.0), (0.0, th), (-w_back, 0.0), (0.0, -th)]   # diamond


def notch_offset(notches, t, side):
    total = 0.0
    for n in notches or []:
        if n.get("side", "edge") != side and n.get("side") != "both":
            continue
        width = max(1e-4, n.get("width", 0.05))
        d = abs(t - n["t"]) / (width * 0.5)
        if d < 1.0:
            shape = 1.0 - d if n.get("shape", "v") == "v" else 1.0
            total += n.get("depth", 0.01) * shape
    return total


def build_blade(blade, scale_w=1.0, scale_th=1.0, t0=0.0, t1=1.0, mat=OBS, with_notches=True):
    """Bicak govdesini uretir. z=0 kabza dibi, z=length uc.

    blade["facet"] (0-0.5): yontulmus obsidyen. Kesit koseleri istasyondan istasyona
    hafifce oynar; duz kalan dortgenler buyuk, kasitli fasetlere donusur. Ucgen sayisi artmaz.
    """
    L = blade["length"]
    kind = blade.get("section", "diamond")
    n = int(blade.get("stations", 28))
    facet = float(blade.get("facet", 0.0)) if with_notches else 0.0
    frng = random.Random(int(blade.get("facetSeed", 7)))
    bm = bmesh.new()
    rings = []
    tip_t = min(t1, 1.0)
    for i in range(n + 1):
        u = i / n
        if facet > 0.0 and 0 < i < n:
            u += frng.uniform(-0.32, 0.32) / n      # fasetler esit aralikli olmasin
        t = t0 + (t1 - t0) * u
        w = interp(blade["width"], t) * scale_w
        wb = interp(blade.get("backWidth", blade["width"]), t) * scale_w
        th = interp(blade.get("thickness", [[0, 0.01], [1, 0.004]]), t) * scale_th
        sx = interp(blade.get("spine", [[0, 0], [1, 0]]), t)
        if with_notches:
            w = max(w * 0.15, w - notch_offset(blade.get("notches"), t, "edge") * scale_w)
            wb = max(wb * 0.15, wb - notch_offset(blade.get("notches"), t, "back") * scale_w)
        last = (i == n and tip_t >= 0.999)
        if last:
            bias = blade.get("tipBias", 0.0)
            prev_w = interp(blade["width"], t - (t1 - t0) / n) * scale_w
            rings.append([bm.verts.new((sx + bias * prev_w, 0.0, L * t))])
        else:
            pts = section_points(kind, w, wb, max(th, 1e-4))
            if facet > 0.0 and i > 0:
                chipped = []
                for x, y in pts:
                    if abs(y) > 1e-7:      # yuzdeki sirt koseleri: iceri/disari ve yana oynar
                        y *= 1.0 + facet * frng.uniform(-0.9, 1.0)
                        x += (w + wb) * 0.5 * facet * 0.35 * frng.uniform(-1.0, 1.0)
                    else:                  # keskin kenar: yer yer centik
                        x *= 1.0 + facet * 0.28 * frng.uniform(-1.0, 0.25)
                    chipped.append((x, y))
                pts = chipped
            rings.append([bm.verts.new((sx + x, y, L * t)) for x, y in pts])
    for r0, r1 in zip(rings, rings[1:]):
        m = len(r0)
        if len(r1) == 1:
            for k in range(m):
                bm.faces.new((r0[k], r0[(k + 1) % m], r1[0])).material_index = mat
        else:
            for k in range(m):
                bm.faces.new((r0[k], r0[(k + 1) % m], r1[(k + 1) % m], r1[k])).material_index = mat
    bm.faces.new(rings[0]).material_index = mat
    if len(rings[-1]) > 1:
        bm.faces.new(rings[-1]).material_index = mat
    vein = blade.get("vein") if with_notches else None
    if vein:
        add_vein(bm, blade, vein)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def add_vein(bm, blade, vein):
    """Bicak yuzunde isiyan damar: iki yuzde de ince, kapali bir serit (oz malzemesi).
    Bicakla ayni bmesh'te durur; fay kesikleri onu da boler."""
    L = blade["length"]
    t0, t1 = vein.get("from", 0.06), vein.get("to", 0.6)
    half = vein.get("width", 0.004)
    lift = vein.get("lift", 0.0012)
    off = vein.get("offset", 0.0)
    n = 12
    for sign in (1, -1):
        rings = []
        for i in range(n + 1):
            u = i / n
            t = t0 + (t1 - t0) * u
            th = interp(blade.get("thickness", [[0, 0.01], [1, 0.004]]), t)
            sx = interp(blade.get("spine", [[0, 0], [1, 0]]), t) + off * interp(blade["width"], t)
            w = half * (0.25 + 0.75 * math.sin(math.pi * min(1.0, u * 1.15 + 0.08)))
            y_in = sign * th * 0.45
            y_out = sign * (th * (1.0 + float(blade.get("facet", 0.0))) + lift)
            z = L * t
            rings.append([bm.verts.new((sx - w, y_in, z)), bm.verts.new((sx - w, y_out, z)),
                          bm.verts.new((sx + w, y_out, z)), bm.verts.new((sx + w, y_in, z))])
        for r0, r1 in zip(rings, rings[1:]):
            for k in range(4):
                bm.faces.new((r0[k], r0[(k + 1) % 4], r1[(k + 1) % 4], r1[k])).material_index = CORE
        bm.faces.new(rings[0]).material_index = CORE
        bm.faces.new(rings[-1]).material_index = CORE


def cut(bm, co, no, keep_positive, cap_mat=CORE):
    """Duzlemle keser, bir tarafi atar, kesigi kapatir (kapak = oz malzemesi)."""
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    res = bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-6, plane_co=co, plane_no=no,
                                 clear_outer=not keep_positive, clear_inner=keep_positive)
    edges = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
    if not edges:
        return bm
    before = set(bm.faces)
    try:
        bmesh.ops.edgeloop_fill(bm, edges=edges)
    except Exception:
        bmesh.ops.holes_fill(bm, edges=edges)
    for f in bm.faces:
        if f not in before:
            f.material_index = cap_mat
    return bm


def fracture_planes(blade, frac, rng):
    """Fay hatlari: [(nokta, normal, t)]. Normal uca dogru bakar."""
    L = blade["length"]
    pattern = frac.get("pattern", "shear")
    if pattern == "none":
        return []
    cuts = frac.get("cuts")
    if not cuts:
        count = int(frac.get("count", 3))
        z0, z1 = frac.get("zone", [0.45, 0.92])
        cuts = []
        for i in range(count):
            base = z0 + (z1 - z0) * (i + 0.5) / count
            cuts.append(base + rng.uniform(-0.25, 0.25) * (z1 - z0) / count)
    cuts = sorted(cuts)
    planes = []
    for i, t in enumerate(cuts):
        tilt = math.radians(frac.get("tilt", 30.0))
        jit = math.radians(frac.get("tiltJitter", 10.0))
        if pattern == "step":
            ang = 0.0
            lean = 0.0
        elif pattern == "shatter":
            ang = rng.uniform(-1, 1) * (tilt + jit)
            lean = rng.uniform(-1, 1) * math.radians(14)
        else:   # shear: ayni yone egik, zarif kesikler
            ang = tilt * (1 if frac.get("alternate", False) and i % 2 else 1) + rng.uniform(-jit, jit)
            if frac.get("alternate", False) and i % 2:
                ang = -ang
            lean = rng.uniform(-1, 1) * math.radians(5)
        no = Vector((math.sin(ang), math.sin(lean), math.cos(ang) * math.cos(lean))).normalized()
        co = Vector((interp(blade.get("spine", [[0, 0], [1, 0]]), t), 0.0, L * t))
        planes.append((co, no, t))
    return planes


def shard_pieces(blade, frac, rng):
    """Bicagi fay hatlarindan ayirip parca listesi dondurur."""
    L = blade["length"]
    planes = fracture_planes(blade, frac, rng)
    gap = frac.get("gap", 0.006)
    pieces = []
    full = build_blade(blade)
    count = len(planes) + 1
    for k in range(count):
        bm = full.copy()
        if k > 0:
            co, no, _ = planes[k - 1]
            cut(bm, co + no * gap * 0.5, no, keep_positive=True)
        if k < len(planes):
            co, no, _ = planes[k]
            cut(bm, co - no * gap * 0.5, no, keep_positive=False)
        if not bm.verts:
            bm.free()
            continue
        halves = [bm]
        split_from = count - int(frac.get("split", 0))
        if frac.get("split", 0) and k >= split_from and k > 0:
            # uca yakin parcalari boyuna ikiye bol
            c = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
            lean = rng.uniform(-0.25, 0.25)
            no = Vector((math.cos(lean), 0.0, math.sin(lean))).normalized()
            a, b = bm.copy(), bm
            cut(a, c + no * gap * 0.5, no, keep_positive=True)
            cut(b, c - no * gap * 0.5, no, keep_positive=False)
            halves = [h for h in (a, b) if h.verts]
        for hi, h in enumerate(halves):
            c = sum((v.co for v in h.verts), Vector()) / len(h.verts)
            tc = c.z / L
            if k == 0:
                drift = Vector((0, 0, 0))
                rest = Vector((0, 0, 0))
            else:
                amount = frac.get("drift", 0.08)
                spread = frac.get("spread", 0.10)
                side = (1 if hi == 0 else -1) if len(halves) > 1 else rng.choice((-1, 1))
                weight = 0.35 + 0.65 * smooth01((k) / max(1, count - 1))
                drift = Vector((
                    side * amount * rng.uniform(0.35, 1.0),
                    amount * rng.uniform(-0.55, 0.55),
                    spread * weight * rng.uniform(0.6, 1.1),
                )) * weight
                step = frac.get("restStep", 0.0)
                pattern = frac.get("pattern", "shear")
                if pattern == "step":
                    rest = Vector((step * (1 if k % 2 else -1), 0, 0))
                elif pattern == "shatter":
                    rest = Vector((rng.uniform(-1, 1) * step, rng.uniform(-1, 1) * step * 0.5, 0))
                else:
                    rest = Vector((side * step * 0.5, 0, 0))
            for v in h.verts:
                v.co += rest
            pieces.append(Piece(h, drift=drift, phase=rng.random(), shard=(k + 1 + hi * 0.5) / (count + 1),
                                name=f"shard{k}{'ab'[hi] if len(halves) > 1 else ''}"))
    full.free()
    return pieces, planes


# ----------------------------------------------------------------------------
# Kabza, balcak, topuz
# ----------------------------------------------------------------------------
def guard_pieces(guard, blade, rng):
    kind = guard.get("type", "bar")
    span = guard.get("span", 0.10)
    out = []
    base_w = interp(blade["width"], 0.0)
    if kind == "none":
        return out
    if kind == "bar":
        droop = guard.get("droop", 0.0)
        pts = [(-span, 0, -droop * span), (-span * 0.5, 0, 0.0), (0, 0, 0.004), (span * 0.5, 0, 0.0), (span, 0, -droop * span)]
        r = guard.get("radius", 0.011)
        out.append(Piece(sweep_tube(pts, [r * 0.55, r, r * 1.25, r, r * 0.55], sides=6, mat=MET), name="guard"))
    elif kind == "star":
        depth = guard.get("depth", 0.016)
        out.append(Piece(prism(star_outline(span, guard.get("up", span * 0.55), guard.get("down", span * 0.35),
                                            guard.get("waist", span * 0.16)), depth, mat=MET), name="guard"))
        out.append(Piece(prism(star_outline(span * 0.42, span * 0.24, span * 0.16, span * 0.07), depth * 1.5, mat=TRIM),
                         name="guardInlay"))
    elif kind == "claw":
        r = guard.get("radius", 0.010)
        reach = guard.get("reach", span * 0.9)
        for s in (-1, 1):
            pts = []
            for i in range(7):
                u = i / 6
                a = u * math.radians(guard.get("curl", 110))
                pts.append((s * (base_w * 0.6 + span * math.sin(a)), 0, -0.004 + reach * (1 - math.cos(a)) * 0.9))
            radii = [r * (1.2 - 0.95 * (i / 6)) for i in range(7)]
            out.append(Piece(sweep_tube(pts, radii, sides=5, mat=MET), name=f"claw{s}"))
        out.append(Piece(sweep_tube([(-base_w * 1.2, 0, 0), (base_w * 1.2, 0, 0)], r * 1.4, sides=6, mat=MET), name="guardCore"))
    elif kind == "halo":
        # Kirik hale: bicak dibini saran, bilerek tamamlanmamis halka
        radius = guard.get("radius", span)
        tube = guard.get("tube", 0.006)
        cz = guard.get("lift", radius * 0.55)
        arcs = guard.get("arcs", [[200, 330], [20, 150]])
        for ai, (a0, a1) in enumerate(arcs):
            seg = max(6, int(abs(a1 - a0) / 12))
            pts = []
            for i in range(seg + 1):
                a = math.radians(a0 + (a1 - a0) * i / seg)
                pts.append((radius * math.cos(a), 0, cz + radius * math.sin(a)))
            radii = [tube * (0.35 + 0.65 * math.sin(math.pi * i / seg)) for i in range(seg + 1)]
            out.append(Piece(sweep_tube(pts, radii, sides=5, mat=TRIM), name=f"halo{ai}",
                             drift=Vector((0, 0, 0)), phase=rng.random()))
        r = guard.get("barRadius", 0.010)
        out.append(Piece(sweep_tube([(-span * 0.55, 0, 0), (0, 0, 0.003), (span * 0.55, 0, 0)],
                                    [r * 0.6, r * 1.2, r * 0.6], sides=6, mat=MET), name="guardCore"))
    return out


def grip_pieces(grip, pommel, rng):
    out = []
    length = grip.get("length", 0.18)
    r = grip.get("radius", 0.0135)
    out.append(Piece(sweep_tube([(0, 0, 0.0), (0, 0, -length)], [r, r * 0.92], sides=8, mat=WRAP), smooth=True, name="grip"))
    wraps = int(grip.get("wrap", 4))
    for i in range(wraps):
        z = -length * (i + 0.5) / wraps
        out.append(Piece(sweep_tube([(0, 0, z + 0.004), (0, 0, z - 0.004)], r * 1.09, sides=8, mat=MET), name=f"wrap{i}"))
    out.append(Piece(sweep_tube([(0, 0, 0.006), (0, 0, -0.012)], [r * 1.5, r * 1.2], sides=8, mat=MET), name="ferrule"))
    kind = pommel.get("type", "cap")
    size = pommel.get("size", 0.028)
    z = -length
    if kind == "shard":
        out.append(Piece(bipyramid((0, 0, z + size * 0.2), (0, 0, z - size * 2.4), size * 0.62, sides=5, mat=CRY, waist=0.3),
                         name="pommel", phase=rng.random()))
        out.append(Piece(sweep_tube([(0, 0, z + 0.004), (0, 0, z - size * 0.5)], [r * 1.35, r * 0.9], sides=6, mat=MET), name="pommelSeat"))
    elif kind == "ring":
        pts = [(size * math.cos(a), 0, z - size + size * math.sin(a)) for a in [math.radians(15 * i) for i in range(25)]]
        out.append(Piece(sweep_tube(pts, size * 0.2, sides=5, mat=TRIM, cap=False), name="pommel"))
    elif kind == "star":
        out.append(Piece(prism(star_outline(size, size * 1.1, size * 1.6, size * 0.28, cz=z - size * 0.8), 0.012, mat=TRIM), name="pommel"))
    else:
        out.append(Piece(sweep_tube([(0, 0, z + 0.003), (0, 0, z - size * 0.5), (0, 0, z - size)],
                                    [r * 1.3, r * 1.55, r * 0.5], sides=8, mat=MET), name="pommel"))
    return out


def orbiter_pieces(count, blade, frac, rng):
    """Bicagin cevresinde serbest duran kucuk kristaller (yuksek nadirlik)."""
    out = []
    L = blade["length"]
    for i in range(int(count)):
        t = rng.uniform(0.35, 0.95)
        side = rng.choice((-1, 1))
        w = interp(blade["width"], t)
        base = Vector((side * (w + rng.uniform(0.02, 0.05)), rng.uniform(-0.012, 0.012), L * t))
        size = rng.uniform(0.018, 0.036)
        tip = base + Vector((side * size * 0.3, 0, size * 2.2))
        bm = bipyramid(base, tip, size * 0.34, sides=4, mat=CRY, waist=0.4, twist=rng.random())
        drift = Vector((side * rng.uniform(0.04, 0.09), rng.uniform(-0.05, 0.05), rng.uniform(0.02, 0.08)))
        out.append(Piece(bm, drift=drift, phase=rng.random(), shard=0.95, name=f"orbiter{i}"))
    return out


# ----------------------------------------------------------------------------
# Parcalari tek ag'a (mesh) birlestir
# ----------------------------------------------------------------------------
def assemble(name, pieces, origin, length):
    verts, faces, face_mat, face_smooth = [], [], [], []
    v_drift, v_phase, v_shard = [], [], []
    for p in pieces:
        bm = p.bm
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bm.verts.ensure_lookup_table()
        bm.verts.index_update()
        base = len(verts)
        for v in bm.verts:
            verts.append(tuple(v.co - origin))
            v_drift.append(p.drift)
            v_phase.append(p.phase)
            v_shard.append(p.shard)
        for f in bm.faces:
            faces.append([base + v.index for v in f.verts])
            face_mat.append(f.material_index)
            face_smooth.append(p.smooth)
        bm.free()
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    uv0 = mesh.uv_layers.new(name="UVMap")
    uv1 = mesh.uv_layers.new(name="Drift1")
    uv2 = mesh.uv_layers.new(name="Drift2")
    col = mesh.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
    zs = [v[2] for v in verts]
    zmin, zmax = min(zs), max(zs)
    for poly in mesh.polygons:
        poly.material_index = face_mat[poly.index]
        poly.use_smooth = face_smooth[poly.index]
        emissive = 1.0 if face_mat[poly.index] in EMISSIVE_SLOTS else 0.0
        for li in poly.loop_indices:
            vi = mesh.loops[li].vertex_index
            x, y, z = verts[vi]
            uv0.data[li].uv = (0.5 + x / 0.4, (z - zmin) / max(1e-6, zmax - zmin))
            d = v_drift[vi]
            uv1.data[li].uv = (d.x, d.y)
            uv2.data[li].uv = (d.z, v_phase[vi])
            t = max(0.0, min(1.0, (z + origin.z) / max(1e-6, length)))
            col.data[li].color = (emissive, t, v_shard[vi], 1.0)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj, v_drift


def add_frame(name, loc, parent):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = 'ARROWS'
    e.empty_display_size = 0.05
    bpy.context.scene.collection.objects.link(e)
    e.parent = parent
    e.location = loc
    return e


def build_part(spec, part, mats, rng):
    blade = part["blade"]
    frac = part.get("fracture", {"pattern": "none"})
    grip = part.get("grip", {})
    pommel = part.get("pommel", {})
    guard = part.get("guard", {"type": "bar"})
    L = blade["length"]

    pieces, planes = shard_pieces(blade, frac, rng)
    core_cfg = part.get("coreBlade", {})
    if core_cfg.get("enabled", True):
        core = build_blade(blade, scale_w=core_cfg.get("scale", 0.38), scale_th=core_cfg.get("thickness", 0.55),
                           t0=0.02, t1=core_cfg.get("until", 0.985), mat=CORE, with_notches=False)
        pieces.append(Piece(core, name="core"))
    pieces += guard_pieces(guard, blade, rng)
    pieces += grip_pieces(grip, pommel, rng)
    pieces += orbiter_pieces(part.get("orbiters", 0), blade, frac, rng)

    hands = int(spec.get("hands", 1))
    grip_len = grip.get("length", 0.18)
    anchor = grip.get("anchor", 0.07 if hands == 1 else 0.075)
    origin = Vector((0, 0, -anchor))
    role = part.get("role", "main")
    name = f"{spec['id']}_{role}"
    shard_count = sum(1 for p in pieces if p.name.startswith("shard"))
    obj, drifts = assemble(name, pieces, origin, L)
    for slot in tb.ALL_SLOTS:
        obj.data.materials.append(mats[slot])

    tip_x = interp(blade.get("spine", [[0, 0], [1, 0]]), 1.0)
    frames = {
        "Grip": Vector((0, 0, 0)),
        "BladeBase": Vector((interp(blade.get("spine", [[0, 0], [1, 0]]), 0.0), 0, 0.012)) - origin,
        "BladeTip": Vector((tip_x, 0, L)) - origin,
        "EdgeRef": Vector((0.1, 0, 0.012)) - origin,
    }
    if hands >= 2:
        off = grip.get("offHand", min(grip_len - 0.05, anchor + 0.13))
        frames["GripOff"] = Vector((0, 0, -off)) - origin
    for fname, loc in frames.items():
        add_frame(fname, loc, obj)

    used = sorted({p.material_index for p in obj.data.polygons})
    info = {
        "role": role,
        "object": name,
        "tris": tb.tri_count(obj),
        "verts": len(obj.data.vertices),
        "bladeLength": round(L, 4),
        "reach": round((frames["BladeTip"]).length, 4),
        "gripLength": round(grip_len, 4),
        "shardCount": shard_count,
        "faultLines": [round(t, 3) for _, _, t in planes],
        "materials": [tb.ALL_SLOTS[i] for i in used],
        "frames": {k: [round(c, 5) for c in v] for k, v in frames.items()},
        "maxDrift": round(max((d.length for d in drifts), default=0.0), 4),
    }
    return obj, info


# ----------------------------------------------------------------------------
# Onizleme
# ----------------------------------------------------------------------------
def add_fracture_shape_key(obj):
    """Yalniz onizleme icin: shader'in yapacagi suruklenmeyi shape key ile taklit eder."""
    mesh = obj.data
    obj.shape_key_add(name="Basis")
    key = obj.shape_key_add(name="Fracture")
    d1 = mesh.uv_layers["Drift1"].data
    d2 = mesh.uv_layers["Drift2"].data
    done = set()
    for loop in mesh.loops:
        vi = loop.vertex_index
        if vi in done:
            continue
        done.add(vi)
        dx, dy = d1[loop.index].uv
        dz = d2[loop.index].uv[0]
        key.data[vi].co = mesh.vertices[vi].co + Vector((dx, dy, dz))
    key.value = 0.0
    return key


def render_previews(spec, objs, out_dir, res=640):
    scene = bpy.context.scene
    engine = tb.set_engine(scene, samples=32)
    tb.setup_world(scene)
    keys = [add_fracture_shape_key(o) for o in objs]
    mn, mx = tb.world_bounds(objs)
    center = (mn + mx) / 2
    height = mx.z - mn.z
    width = max(mx.x - mn.x, 0.12)
    size = max(height, 0.3)
    tb.studio_lights(center, radius=size * 0.9)
    dist = size * 2.0
    aspect = 0.5 if len(objs) == 1 else 0.85   # cift silahta iki parca yan yana sigsin
    ortho = max(height * 1.12, width * 1.25 / aspect)
    rx, ry = int(res * aspect), res
    views = {
        "yuz": Vector((0, -1, 0.0)),
        "kenar": Vector((1, -0.08, 0.0)),
        "uc_ceyrek": Vector((0.72, -0.62, 0.32)),
        "arka_ceyrek": Vector((-0.66, 0.62, 0.28)),
    }
    paths = []
    for vname, d in views.items():
        cam = tb.add_camera(f"cam_{vname}", center + d.normalized() * dist, center, ortho_scale=ortho)
        paths.append(tb.render_to(os.path.join(out_dir, f"{spec['id']}_{vname}.png"), cam, (rx, ry)))
    # Kirilma durumlari: shader'daki _Fracture 0 / 0.5 / 1
    fcenter = center + Vector((0, 0, 0.09))
    cam = tb.add_camera("cam_frac", fcenter + Vector((0.3, -1, 0.08)).normalized() * dist, fcenter, ortho_scale=ortho * 1.22)
    for val in (0.0, 0.5, 1.0):
        for k in keys:
            k.value = val
        paths.append(tb.render_to(os.path.join(out_dir, f"{spec['id']}_kirilma_{int(val * 100):03d}.png"), cam, (rx, ry)))
    for k in keys:
        k.value = 0.0
    # Siluet: oyun kamerasina yakin acidan, kucuk boyutta alfa maskesi (ayirt edilebilirlik olcumu icin)
    scene.render.film_transparent = True
    scam = tb.add_camera("cam_sil", center + Vector((0.0, -0.82, 0.57)).normalized() * dist, center, ortho_scale=size * 1.15)
    sil = tb.render_to(os.path.join(out_dir, f"{spec['id']}_siluet.png"), scam, (192, 192))
    scene.render.film_transparent = False
    sheet = tb.contact_sheet(paths, os.path.join(out_dir, f"{spec['id']}_tabaka.png"), columns=7)
    for o in objs:
        o.shape_key_clear()
    return {"engine": engine, "sheet": sheet, "silhouette": sil, "images": paths + [sil]}


# ----------------------------------------------------------------------------
# Giris noktasi
# ----------------------------------------------------------------------------
def build(spec, out_dir, preview_dir=None, preview=True, blend_path=None):
    tb.reset_scene()
    rng = random.Random(spec.get("seed", 1))
    core = spec.get("core", {})
    mats = tb.astral_materials(core.get("color", "violet"), core.get("strength", 9.0))
    manifest = {
        "schema": "tb.weapon.manifest/1",
        "id": spec["id"],
        "displayName": spec.get("displayName", spec["id"]),
        "weaponType": spec["weaponType"],
        "rarity": spec.get("rarity", 1),
        "hands": spec.get("hands", 1),
        "animationKey": spec.get("animationKey", ""),
        "core": core,
        "identity": spec.get("identity", {}),
        "parts": [],
        "frameConvention": "Blender: +Z bicak boyu, +X keskin kenar, +Y yuz normali; koken = ana tutus (Grip)",
        "shaderData": {"uv1": "Drift1 (kenar, yuz) m", "uv2": "Drift2 (boy, faz)", "color": "R isima, G boy t, B parca"},
    }
    objs = []
    for part in spec["parts"]:
        obj, info = build_part(spec, part, mats, rng)
        fbx = os.path.join(out_dir, f"{spec['id']}_{info['role']}.fbx")
        children = [c for c in obj.children]
        tb.export_fbx(fbx, [obj] + children)
        info["fbx"] = os.path.basename(fbx)
        manifest["parts"].append(info)
        objs.append(obj)
    manifest["totalTris"] = sum(p["tris"] for p in manifest["parts"])
    if blend_path:
        # Animation Factory ve Inspector bu dosyadan silahi (ag + cerceveler) ekler.
        os.makedirs(os.path.dirname(os.path.abspath(blend_path)), exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(blend_path), check_existing=False)
        manifest["blend"] = os.path.abspath(blend_path).replace("\\", "/")
    if preview:
        # onizlemede parcalari yan yana diz
        for i, o in enumerate(objs):
            o.location.x = (i - (len(objs) - 1) / 2) * 0.28
        manifest["preview"] = render_previews(spec, objs, preview_dir or os.path.join(out_dir, "onizleme"))
        manifest["preview"] = {k: (os.path.basename(v) if isinstance(v, str) else [os.path.basename(x) for x in v])
                               for k, v in manifest["preview"].items() if v}
    tb.save_json(os.path.join(out_dir, f"{spec['id']}.weapon.json"), manifest)
    print("TB_RESULT " + __import__("json").dumps({"ok": True, "id": spec["id"], "totalTris": manifest["totalTris"],
                                                   "parts": [p["role"] for p in manifest["parts"]]}))
    return manifest


def main():
    args = tb.script_args()
    spec_path = args[args.index("--spec") + 1]
    out_dir = args[args.index("--out") + 1]
    preview_dir = args[args.index("--preview-dir") + 1] if "--preview-dir" in args else None
    blend_path = args[args.index("--blend") + 1] if "--blend" in args else None
    # Blender goreli render yolunu surucu kokune gore cozer; her yolu calisma dizinine gore mutlak yap.
    spec_path = os.path.abspath(spec_path)
    out_dir = os.path.abspath(out_dir)
    preview_dir = os.path.abspath(preview_dir) if preview_dir else None
    blend_path = os.path.abspath(blend_path) if blend_path else None
    spec = tb.load_json(spec_path)
    build(spec, out_dir, preview_dir, preview="--no-preview" not in args, blend_path=blend_path)


if __name__ == "__main__":
    main()
