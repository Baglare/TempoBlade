# TempoBlade: kalan düşmanlar için ek parçalar (şeytan diyarı + Trapper/Inquisitor).
# Önce enemy_builder.py yüklenir:
#   exec(open(r".../enemy_builder.py", encoding="utf-8").read())
#   exec(open(r".../demon_builder.py", encoding="utf-8").read())
import bpy, bmesh, math
from mathutils import Vector, Matrix


def head_center():
    h0, _ = bone_world("mixamorig:Head")
    return Vector((0, h0.y - 0.007, h0.z + 0.12))


def horns(name, hc, M, length=0.32, spread=0.09, rise=1.0, curl=1.0, mat="horn", tip="neon"):
    """İki yana çıkıp yukarı kıvrılan boynuzlar (Head kemiği). Uçlar neon."""
    bm = bmesh.new()
    for side in (-1, 1):
        segs = 7
        prev = None
        for i in range(segs):
            t = i / (segs - 1)
            r = 0.034 * (1 - t * 0.85)
            ang = t * math.radians(80) * curl
            pos = hc + Vector((side * (spread + math.sin(ang) * length * 0.55),
                               0.01 + t * 0.02,
                               0.08 + (1 - math.cos(ang)) * 0.02 + t * length * 0.75 * rise))
            cyl(bm, pos, r, r * 0.8, length / segs * 1.25, 8, 1 if t > 0.75 else 0,
                Matrix.Rotation(-side * (math.radians(55) - ang * 0.6), 3, 'Y'))
    return rigid(name, bm, [M[mat], M[tip]], "mixamorig:Head", 0)


def demon_mask(name, hc, M, eyes=True, bone_white=False):
    """Yüzü kapatan sivri maske + X gözler (her zaman neon, tempoyla güçlenir)."""
    bm = bmesh.new()
    r = bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=0.118)
    for v in r["verts"]:
        v.co = hc + Vector((v.co.x * 0.98, v.co.y * 1.12 - 0.008, v.co.z * 1.15 - 0.015))
        if v.co.z < hc.z - 0.06 and v.co.y < hc.y - 0.04:
            v.co.y -= 0.025                      # sivri çene
    box(bm, hc + Vector((0, -0.122, 0.02)), (0.17, 0.02, 0.03), 1)
    if eyes:
        x_eyes(bm, hc + Vector((0, 0, 0.02)), -0.136, 2)
    mats = [M["bone"] if bone_white else M["mask"], M["dark"], M["eyes"]]
    return rigid(name, bm, mats, "mixamorig:Head", 0)


def hood(name, hc, M):
    bm = bmesh.new()
    r = bmesh.ops.create_uvsphere(bm, u_segments=18, v_segments=10, radius=0.16)
    kill = []
    for v in r["verts"]:
        v.co = hc + Vector((v.co.x * 1.0, v.co.y * 1.05 + 0.02, v.co.z * 1.15 + 0.01))
    for f in list(bm.faces):
        c = f.calc_center_median()
        if c.y < hc.y - 0.06 and c.z < hc.z + 0.1 and abs(c.x) < 0.11:
            kill.append(f)                       # yüz açıklığı
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    ob = rigid(name, bm, [M["robe"]], "mixamorig:Head", 0)
    ob.modifiers.new("Solidify", 'SOLIDIFY').thickness = 0.012
    return ob


def robe(prefix, M, n0, ankle=0.1, w_top=0.17, w_bot=0.3, front_split=False):
    """Bileğe inen cüppe: ön (isteğe bağlı ortası açık) ve arka paneller + kollar."""
    if front_split:
        for side, nm in ((1, f"{prefix}_RobeFrontL"), (-1, f"{prefix}_RobeFrontR")):
            ob = panel(nm, -0.16, -1, n0 - 0.06, ankle, w_top * 0.55, w_bot * 0.55, M["robe"], rows=12, ragged=0.07, flare=0.05)
            for v in ob.data.vertices: v.co.x += side * w_top * 0.5
    else:
        panel(f"{prefix}_RobeFront", -0.16, -1, n0 - 0.06, ankle, w_top, w_bot, M["robe"], rows=12, ragged=0.07, flare=0.05)
    panel(f"{prefix}_RobeBack", 0.14, 1, n0 - 0.04, ankle, w_top + 0.02, w_bot + 0.04, M["robe"], rows=12, ragged=0.09, flare=0.07)
    a0, _ = bone_world("mixamorig:LeftArm")
    shell(f"{prefix}_Sleeves", lambda p: abs(p.x) > a0.x * 1.0 and p.z > 0.9, 0.03, M["robe"], 0.01)


def rune_strip(prefix, M, n0, y=-0.172):
    """Cüppe önünde dikey neon rün şeridi (Spine ağırlıklı)."""
    bm = bmesh.new()
    for i in range(7):
        z = n0 - 0.2 - i * 0.12
        box(bm, (0, y, z), (0.03, 0.006, 0.06), 0)
        box(bm, (0, y, z - 0.05), (0.06, 0.006, 0.012), 0)
    return rigid(f"{prefix}_Runes", bm, [M["neon"]], "mixamorig:Spine1", 0)


def orb(name, bone, M, radius=0.08, mat="neon"):
    _, t = bone_world(bone)
    bm = bmesh.new()
    r = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=radius)
    for v in r["verts"]: v.co = t + Vector((0, -0.08, 0.06)) + v.co
    return rigid(name, bm, [M[mat]], bone, 0)


def shard_blade(name, M, bone="mixamorig:RightHand", length=0.42, mat="neon2"):
    """Kristal kıymık/hançer (elde ileri bakar)."""
    grip = hand_frame(bone)
    axis = Matrix.Rotation(math.radians(75), 3, 'X')
    bm = bmesh.new()
    cyl(bm, Vector((0, 0, 0)), 0.018, 0.018, 0.12, 6, 1)
    vs = cyl(bm, Vector((0, 0, 0.06 + length / 2)), 0.04, 0.0, length, 4, 0)
    for v in bm.verts: v.co = grip + axis @ v.co
    return rigid(name, bm, [M[mat], M["dark"]], bone, 0)


def halo(name, hc, M, radius=0.32):
    """Başın arkasında iki ince neon halka (Chanter)."""
    bm = bmesh.new()
    for k, (r, mi) in enumerate(((radius, 0), (radius * 0.72, 1))):
        ring = bmesh.ops.create_circle(bm, cap_ends=False, segments=32, radius=r)["verts"]
        ext = bmesh.ops.extrude_edge_only(bm, edges=list({e for v in ring for e in v.link_edges}))
        for v in [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]:
            v.co *= 0.93
        for f in bm.faces:
            if all(v in ring or v in ext["geom"] for v in f.verts): f.material_index = mi
        for v in ring + [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]:
            v.co = Matrix.Rotation(math.radians(90), 3, 'X') @ v.co + hc + Vector((0, 0.16 + 0.03 * k, 0.05))
    return rigid(name, bm, [M["neon2"], M["neon"]], "mixamorig:Head", 0)


def spikes(name, center, M, count=7, length=0.18, bone="mixamorig:Spine2", spread=0.18, back=True):
    bm = bmesh.new()
    for i in range(count):
        t = i / max(1, count - 1) * 2 - 1
        base = center + Vector((t * spread, 0.1 if back else 0, -abs(t) * 0.06))
        dirv = Vector((t * 0.5, 0.8 if back else 0.2, 0.6)).normalized()
        rot = Vector((0, 0, 1)).rotation_difference(dirv).to_matrix()
        cyl(bm, base + dirv * length * 0.5, 0.03, 0.0, length * (1 - abs(t) * 0.3), 5, 0, rot)
    return rigid(name, bm, [M["horn"]], bone, 0)


def claws(prefix, M, length=0.09):
    for side in ("Left", "Right"):
        _, t = bone_world(f"mixamorig:{side}Hand")
        bm = bmesh.new()
        sx = 1 if side == "Left" else -1
        for i in range(4):
            base = t + Vector((sx * 0.01, -0.02 + i * 0.015, -0.02))
            cyl(bm, base + Vector((0, -0.03, -length * 0.4)), 0.012, 0.0, length, 5, 0,
                Matrix.Rotation(math.radians(160), 3, 'X'))
        rigid(f"{prefix}_Claws_{side[0]}", bm, [M["horn"]], f"mixamorig:{side}Hand", 0)


def chain(name, start, end, M, bone, links=12, size=0.05):
    bm = bmesh.new()
    d = end - start
    for i in range(links):
        t = i / max(1, links - 1)
        p = start + d * t + Vector((0, 0, -math.sin(t * math.pi) * 0.12))
        rot = Matrix.Rotation(math.radians(90 if i % 2 else 0), 3, 'Z') @ Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix()
        r = bmesh.ops.create_circle(bm, cap_ends=False, segments=8, radius=size)["verts"]
        ext = bmesh.ops.extrude_edge_only(bm, edges=list({e for v in r for e in v.link_edges}))
        for v in [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]: v.co *= 0.65
        for v in r + [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]:
            v.co = p + rot @ Matrix.Rotation(math.radians(90), 3, 'X') @ v.co
    ob = rigid(name, bm, [M["chain"]], bone, 0)
    ob.modifiers.new("Solidify", 'SOLIDIFY').thickness = 0.015
    return ob


def censer(name, bone, M):
    """Zincirli buhurdan (Inquisitor): elden sarkan altın fener, içi sıcak ışık."""
    _, t = bone_world(bone)
    bm = bmesh.new()
    for i in range(5):
        box(bm, t + Vector((0, -0.02, -0.04 - i * 0.05)), (0.012, 0.012, 0.035), 0)
    c = t + Vector((0, -0.02, -0.34))
    cyl(bm, c, 0.07, 0.05, 0.12, 8, 0)
    cyl(bm, c + Vector((0, 0, 0.09)), 0.04, 0.0, 0.08, 8, 0)
    r = bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=6, radius=0.045)
    for v in r["verts"]: v.co = c + v.co
    for f in {f for v in r["verts"] for f in v.link_faces}: f.material_index = 1
    return rigid(name, bm, [M["trim"], M["glow"]], bone, 0)


def net(name, M, bone="mixamorig:LeftHand"):
    """Elden sarkan ağ (Trapper)."""
    _, t = bone_world(bone)
    bm = bmesh.new()
    rows, cols = 6, 6
    for r in range(rows + 1):
        for c in range(cols + 1):
            pass
    for i in range(cols + 1):
        s = i / cols * 2 - 1
        box(bm, t + Vector((s * 0.16, -0.05, -0.3)), (0.008, 0.008, 0.55), 0, Matrix.Rotation(s * 0.25, 3, 'Y'))
    for j in range(rows + 1):
        z = -0.05 - j * 0.09
        box(bm, t + Vector((0, -0.05, z)), (0.06 + j * 0.05, 0.008, 0.008), 0)
    return rigid(name, bm, [M["rope"]], bone, 0)


def scale_rig(factor):
    """Tüm karakteri (iskelet + parçalar) ölçekler; dışa aktarmadan önce uygulanır."""
    rig = RIG()
    rig.scale = (factor, factor, factor)
    bpy.context.view_layer.update()


def demon_mats():
    return dict(skin=mat("Dem_Skin", 0x17121c, 0.55), cloth=mat("Dem_Skin", 0x17121c, 0.55), horn=mat("Dem_Horn", 0x2a2233, 0.35, 0.6),
        mask=mat("Dem_Mask", 0x1d1826, 0.4, 0.5), robe=mat("Dem_Robe", 0x241a33, 0.85), dark=mat("Dem_Dark", 0x0c0a10, 0.9),
        neon=mat("Dem_Neon", 0x8b5cf6, 0.4, 0.0, 0x8b5cf6, 6.0), neon2=mat("Dem_Neon2", 0x22d3ee, 0.4, 0.0, 0x22d3ee, 6.0),
        eyes=mat("Dem_Eyes", 0x22d3ee, 0.4, 0.0, 0x22d3ee, 5.0), bone=mat("Dem_Bone", 0xcfc6b6, 0.6), chain=mat("Dem_Chain", 0x3a3540, 0.4, 0.85),
        trim=mat("Dem_Trim", 0x6b5a7a, 0.4, 0.7), leather=mat("Dem_Leather", 0x221a26, 0.8), steel=mat("Dem_Horn", 0x2a2233, 0.35, 0.6))
