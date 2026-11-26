# TempoBlade insan krallığı düşmanları için Blender parça kurucusu.
# MPFB gövdesi ("Human") ve mixamo iskeleti ("Human.rig") hazırken çalıştırılır:
#   exec(open(r".../enemy_builder.py", encoding="utf-8").read())
# Sonra build_*(prefix) fonksiyonları zırh, kıyafet ve silahları ekler; export_fbx() dışa aktarır.
# Footman (footman.blend) bu fonksiyonlardan önce elle kurulmuştu; aynı yaklaşım.
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

RIG = lambda: bpy.data.objects["Human.rig"]
BODY = lambda: bpy.data.objects["Human"]


def lin(h):
    c = [((h >> s) & 255) / 255 for s in (16, 8, 0)]
    return tuple((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def mat(name, hexc, rough=0.7, metal=0.0, emit=None, strength=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*lin(hexc), 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emit:
        b.inputs["Emission Color"].default_value = (*lin(emit), 1)
        b.inputs["Emission Strength"].default_value = strength
    return m


def bone_world(name):
    b = RIG().data.bones[name]
    return RIG().matrix_world @ b.head_local, RIG().matrix_world @ b.tail_local


def body_paint(cloth, skin):
    """Gövde tamamen kıyafet; baş/boyun ten."""
    body = BODY()
    body.data.materials.clear()
    body.data.materials.append(cloth)
    body.data.materials.append(skin)
    vg = {g.index: g.name for g in body.vertex_groups}
    head = set()
    for v in body.data.vertices:
        w = {vg[g.group]: g.weight for g in v.groups if g.group in vg}
        if w.get("mixamorig:Head", 0) + w.get("mixamorig:Neck", 0) > 0.5:
            head.add(v.index)
    for p in body.data.polygons:
        p.material_index = 1 if all(i in head for i in p.vertices) else 0


def _bodyset():
    body = BODY()
    gi = body.vertex_groups["body"].index
    return {v.index for v in body.data.vertices if any(g.group == gi and g.weight > 0.5 for g in v.groups)}


def shell(name, keep, offset, material, thick=0.012):
    """Gövdeden türetilen skinned kabuk (yalnız gerçek gövde köşeleri; MPFB yardımcı geometrisi hariç)."""
    body = BODY()
    bodyset = _bodyset()
    ob = body.copy(); ob.data = body.data.copy(); ob.name = name; ob.data.name = name
    bpy.context.scene.collection.objects.link(ob)
    for md in list(ob.modifiers):
        if md.type != 'ARMATURE':
            ob.modifiers.remove(md)
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.verts.ensure_lookup_table()
    mw = ob.matrix_world
    kill = [f for f in bm.faces if not all(v.index in bodyset and keep(mw @ v.co) for v in f.verts)]
    bmesh.ops.delete(bm, geom=kill, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    for v in bm.verts:
        v.co += v.normal * offset
    bm.to_mesh(ob.data); bm.free()
    ob.data.materials.clear(); ob.data.materials.append(material)
    for p in ob.data.polygons:
        p.material_index = 0
    so = ob.modifiers.new("Solidify", 'SOLIDIFY'); so.thickness = thick; so.offset = 1
    bpy.context.view_layer.objects.active = ob
    while ob.modifiers[0].name != "Solidify":
        bpy.ops.object.modifier_move_up(modifier="Solidify")
    return ob


def panel(name, y, sign, top, bot, w_top, w_bot, material, rows=10, cols=6, ragged=0.04, flare=0.0):
    """Ön/arka sarkan kumaş paneli (tabar, pelerin eteği). Ağırlıklar gövde/kalça/bacak."""
    rig = RIG()
    bm = bmesh.new()
    grid = []
    for r in range(rows + 1):
        t = r / rows; z = top + (bot - top) * t
        w = w_top + (w_bot - w_top) * t
        bulge = 0.03 * math.sin(math.pi * min(1, t * 1.6))
        row = []
        for c in range(cols + 1):
            s = c / cols * 2 - 1
            x = s * w
            yy = y + sign * (-bulge) + sign * (0.02 + flare * t) * (s * s)
            zz = z - (ragged * abs(math.sin(c * 1.7)) if r == rows else 0)
            row.append(bm.verts.new((x, yy, zz)))
        grid.append(row)
    for r in range(rows):
        for c in range(cols):
            q = (grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c])
            bm.faces.new(q if sign < 0 else tuple(reversed(q)))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    me.materials.append(material)
    names = ("mixamorig:Spine2", "mixamorig:Spine1", "mixamorig:Spine", "mixamorig:Hips", "mixamorig:LeftUpLeg", "mixamorig:RightUpLeg",
             "mixamorig:LeftLeg", "mixamorig:RightLeg")
    groups = {n: ob.vertex_groups.new(name=n) for n in names}

    def ss(a, b, x):
        t = max(0, min(1, (x - a) / (b - a))); return t * t * (3 - 2 * t)
    for v in me.vertices:
        z, x = v.co.z, v.co.x
        if z > 1.25: wts = {"mixamorig:Spine2": 1}
        elif z > 1.1: wts = {"mixamorig:Spine1": 1}
        elif z > 0.98: wts = {"mixamorig:Spine": 1}
        else:
            side = "Left" if x > 0 else "Right"
            k = min(1, abs(x) / 0.08 + 0.3)
            if z > 0.5:
                leg = ss(0.95, 0.6, z) * 0.55 * k
                wts = {"mixamorig:Hips": 1 - leg, f"mixamorig:{side}UpLeg": leg}
            else:  # uzun etekler dizin altında bacağı izler
                low = ss(0.5, 0.2, z) * 0.5 * k
                wts = {"mixamorig:Hips": 0.45 - low * 0.3, f"mixamorig:{side}UpLeg": 0.55 - low * 0.7 + 0.0, f"mixamorig:{side}Leg": low}
        for n, wt in wts.items():
            groups[n].add([v.index], max(0.0, wt), 'REPLACE')
    so = ob.modifiers.new("Solidify", 'SOLIDIFY'); so.thickness = 0.008
    am = ob.modifiers.new("Armature", 'ARMATURE'); am.object = rig
    return ob


def rigid(name, bm, mats, bone, bevel=0.004):
    """Bir kemiğe bağlı katı parça (dünya konumu korunur)."""
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    for m in mats: me.materials.append(m)
    if bevel:
        md = ob.modifiers.new("Bevel", 'BEVEL'); md.width = bevel; md.segments = 1; md.limit_method = 'ANGLE'
    mw = ob.matrix_world.copy()
    ob.parent = RIG(); ob.parent_type = 'BONE'; ob.parent_bone = bone
    ob.matrix_world = mw
    return ob


def box(bm, c, s, mi, rot=None):
    vs = bmesh.ops.create_cube(bm, size=1.0)["verts"]
    for v in vs:
        p = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
        if rot: p = rot @ p
        v.co = Vector(c) + p
    for f in {f for v in vs for f in v.link_faces}: f.material_index = mi
    return vs


def cyl(bm, c, r0, r1, h, seg, mi, rot=None):
    vs = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r0, radius2=r1, depth=h)["verts"]
    for v in vs:
        p = v.co.copy()
        if rot: p = rot @ p
        v.co = Vector(c) + p
    for f in {f for v in vs for f in v.link_faces}: f.material_index = mi
    return vs


def x_eyes(bm, center, y, mi, spread=0.045, size=0.042):
    """Yüksek tempoda yanan neon X gözler."""
    for sx in (-spread, spread):
        for a in (45, -45):
            box(bm, center + Vector((sx, y, 0)), (size, 0.004, 0.008), mi, Matrix.Rotation(math.radians(a), 3, 'Y'))


def helmet(name, hc, kind, M):
    """kind: 'knight' (siperlikli), 'great' (kova, kalın), mats: steel, dark, trim, eyes."""
    bm = bmesh.new()
    if kind == "great":
        cyl(bm, hc, 0.128, 0.122, 0.24, 16, 0)
        r = bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=8, radius=0.123)
        for v in r["verts"]: v.co = hc + Vector((0, 0, 0.12)) + Vector((v.co.x, v.co.y, max(0, v.co.z) * 0.7))
        box(bm, hc + Vector((0, -0.124, 0.045)), (0.19, 0.02, 0.026), 1)
        box(bm, hc + Vector((0, -0.13, -0.01)), (0.03, 0.012, 0.16), 2)       # haç yüzlük
        box(bm, hc + Vector((0, -0.128, 0.045)), (0.2, 0.01, 0.012), 2)
        x_eyes(bm, hc + Vector((0, 0, 0.045)), -0.136, 3)
    else:
        r = bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=0.118)
        for v in r["verts"]: v.co = hc + Vector((v.co.x, v.co.y * 1.08, v.co.z * 1.12))
        box(bm, hc + Vector((0, -0.118, 0.02)), (0.16, 0.03, 0.022), 1)        # göz yarığı
        box(bm, hc + Vector((0, -0.11, -0.06)), (0.13, 0.05, 0.08), 0)         # çene siperi
        box(bm, hc + Vector((0, 0.0, 0.118)), (0.022, 0.22, 0.035), 2)        # tepe sırtı
        x_eyes(bm, hc + Vector((0, 0, 0.02)), -0.135, 3)
    return rigid(name, bm, [M["steel"], M["dark"], M["trim"], M["eyes"]], "mixamorig:Head")


def pauldrons(prefix, M, size=0.11, layers=1):
    for side, bn in ((1, "mixamorig:LeftArm"), (-1, "mixamorig:RightArm")):
        a0, _ = bone_world(bn)
        bm = bmesh.new()
        for k in range(layers):
            r = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=size * (1 - 0.12 * k))
            for v in r["verts"]:
                v.co = Vector((v.co.x * 1.05, v.co.y * 0.95, max(-0.01, v.co.z) * 0.85))
            for v in r["verts"]:
                v.co = a0 + Vector((side * (0.03 + 0.025 * k), 0, 0.04 - 0.045 * k)) + Matrix.Rotation(-side * math.radians(30 + 10 * k), 3, 'Y') @ v.co
        box(bm, a0 + Vector((side * 0.07, 0, -0.005)), (0.03, 0.2, 0.025), 1, Matrix.Rotation(-side * math.radians(30), 3, 'Y'))
        rigid(f"{prefix}_Pauldron_{'L' if side > 0 else 'R'}", bm, [M["steel"], M["trim"]], bn)


def belt(prefix, M):
    bm = bmesh.new()
    ring = bmesh.ops.create_circle(bm, cap_ends=False, segments=20, radius=1.0)["verts"]
    for v in ring: v.co = Vector((v.co.x * 0.175, v.co.y * 0.13 - 0.01, 0.98))
    ext = bmesh.ops.extrude_edge_only(bm, edges=list({e for v in ring for e in v.link_edges}))
    for v in [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]: v.co.z += 0.055
    for f in bm.faces: f.material_index = 0
    box(bm, (0, -0.145, 1.005), (0.06, 0.02, 0.05), 1)
    ob = rigid(f"{prefix}_Belt", bm, [M["leather"], M["trim"]], "mixamorig:Hips", 0)
    ob.modifiers.new("Solidify", 'SOLIDIFY').thickness = 0.015


def hand_frame(bone="mixamorig:RightHand"):
    g0, g1 = bone_world(bone)
    return g1 + Vector((0, -0.01, -0.02))


def forearm_frame(bone="mixamorig:LeftForeArm"):
    f0, f1 = bone_world(bone)
    mid = (f0 + f1) / 2
    fdir = (f1 - f0).normalized()
    out = Vector((1 if "Left" in bone else -1, 0, 0)); out = (out - fdir * out.dot(fdir)).normalized()
    up = fdir.cross(out).normalized()
    return mid, Matrix((up, fdir, out)).transposed(), out


def sword(name, M, length=0.78, bone="mixamorig:RightHand"):
    grip = hand_frame(bone)
    axis = Matrix.Rotation(math.radians(75), 3, 'X')
    bm = bmesh.new()
    cyl(bm, Vector((0, 0, 0)), 0.016, 0.016, 0.16, 8, 1)                     # kabza (deri)
    box(bm, (0, 0, 0.09), (0.2, 0.035, 0.03), 2)                                 # balçak
    cyl(bm, Vector((0, 0, -0.09)), 0.025, 0.025, 0.03, 8, 2)                     # topuz
    vs = box(bm, (0, 0, 0.105 + length / 2), (0.07, 0.016, length), 0)           # bıçak (izometrik ölçekte okunsun diye kalın)
    for v in vs:
        if v.co.z > 0.105 + length * 0.9: v.co.x *= 0.15                         # uç
    for v in bm.verts: v.co = grip + axis @ (v.co + Vector((0, 0, 0.0)))
    return rigid(name, bm, [M["steel"], M["leather"], M["trim"]], bone, 0.002)


def round_shield(name, M, radius=0.3, bone="mixamorig:LeftForeArm", offset=0.07):
    mid, basis, out = forearm_frame(bone)
    bm = bmesh.new()
    cyl(bm, Vector((0, 0, 0)), radius, radius, 0.03, 20, 0)
    cyl(bm, Vector((0, 0, 0.02)), radius, radius * 0.9, 0.012, 20, 1)
    cyl(bm, Vector((0, 0, 0.03)), radius * 0.25, radius * 0.12, 0.05, 12, 1)
    for v in bm.verts: v.co = mid + out * offset + basis @ v.co
    return rigid(name, bm, [M["shieldface"], M["trim"]], bone, 0.003)


def tower_shield(name, M, bone="mixamorig:LeftForeArm"):
    mid, basis, out = forearm_frame(bone)
    bm = bmesh.new()
    w, h = 0.5, 1.05
    box(bm, (0, -0.12, 0), (w, h, 0.04), 0)                                       # gövde (kola göre aşağı uzar)
    box(bm, (0, -0.12, 0.025), (w + 0.03, 0.04, 0.02), 1)                          # kenar şeritleri
    box(bm, (-(w / 2), -0.12, 0.025), (0.035, h, 0.02), 1)
    box(bm, ((w / 2), -0.12, 0.025), (0.035, h, 0.02), 1)
    box(bm, (0, -0.12 + h / 2, 0.025), (w, 0.035, 0.02), 1)
    box(bm, (0, -0.12 - h / 2, 0.025), (w, 0.035, 0.02), 1)
    for k in range(8):                                                             # güneş arması
        a = k * math.pi / 4
        box(bm, (math.cos(a) * 0.1, -0.05 + math.sin(a) * 0.1, 0.03), (0.16 if k % 2 == 0 else 0.1, 0.02, 0.008), 1,
            Matrix.Rotation(a, 3, 'Z'))
    cyl(bm, Vector((0, -0.05, 0.035)), 0.05, 0.03, 0.03, 12, 1)
    for v in bm.verts: v.co = mid + out * 0.08 + basis @ v.co
    return rigid(name, bm, [M["shieldface"], M["trim"]], bone, 0.004)


def mace(name, M, bone="mixamorig:RightHand"):
    grip = hand_frame(bone)
    axis = Matrix.Rotation(math.radians(75), 3, 'X')
    bm = bmesh.new()
    cyl(bm, Vector((0, 0, 0.12)), 0.018, 0.018, 0.5, 8, 1)
    cyl(bm, Vector((0, 0, 0.42)), 0.07, 0.07, 0.12, 8, 0)
    for k in range(6):
        a = k * math.pi / 3
        box(bm, (math.cos(a) * 0.07, math.sin(a) * 0.07, 0.42), (0.025, 0.025, 0.13), 0, Matrix.Rotation(a, 3, 'Z'))
    for v in bm.verts: v.co = grip + axis @ v.co
    return rigid(name, bm, [M["steel"], M["leather"]], bone, 0.003)


def crossbow(name, M, bone="mixamorig:RightHand"):
    grip = hand_frame(bone)
    axis = Matrix.Rotation(math.radians(80), 3, 'X')
    bm = bmesh.new()
    box(bm, (0, 0, 0.18), (0.05, 0.06, 0.62), 0)                                   # gövde (ahşap)
    box(bm, (0, -0.02, 0.45), (0.62, 0.035, 0.04), 1)                              # yay kolları
    for s in (-1, 1):
        box(bm, (s * 0.3, -0.005, 0.42), (0.04, 0.03, 0.08), 1)
    box(bm, (0, 0.03, 0.2), (0.012, 0.012, 0.5), 2)                                # kiriş/ok
    box(bm, (0, 0.0, -0.06), (0.05, 0.09, 0.12), 0)                                # dipçik
    for v in bm.verts: v.co = grip + axis @ v.co
    return rigid(name, bm, [M["wood"], M["steel"], M["trim"]], bone, 0.003)


def wide_hat(name, hc, M):
    bm = bmesh.new()
    cyl(bm, hc + Vector((0, 0, 0.06)), 0.27, 0.25, 0.012, 20, 0)                  # geniş kenar
    cyl(bm, hc + Vector((0, 0, 0.13)), 0.115, 0.095, 0.13, 16, 0)                 # tepe
    cyl(bm, hc + Vector((0, 0, 0.085)), 0.118, 0.118, 0.025, 16, 1)               # bant
    vs = box(bm, hc + Vector((0.1, 0.05, 0.2)), (0.03, 0.008, 0.26), 2,
             Matrix.Rotation(math.radians(-35), 3, 'Y'))                            # tüy
    return rigid(name, bm, [M["leather"], M["trim"], M["feather"]], "mixamorig:Head", 0.003)


def face_mask(name, hc, M):
    """Atkı maske + gölgeli göz bölgesinde X gözler."""
    bm = bmesh.new()
    r = bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=8, radius=0.105)
    for v in r["verts"]:
        v.co = hc + Vector((0, -0.01, -0.035)) + Vector((v.co.x * 1.02, v.co.y * 1.08, min(v.co.z, 0.015)))
    x_eyes(bm, hc + Vector((0, 0, 0.03)), -0.112, 1, 0.038, 0.034)
    return rigid(name, bm, [M["dark"], M["eyes"]], "mixamorig:Head", 0)


def export_fbx(blend_name, fbx_name):
    root = r"C:\AvenoxBrain\Projects\TempoBlade"
    os.makedirs(root + r"\ArtSource\Enemies", exist_ok=True)
    os.makedirs(root + r"\Assets\_Project\Art\Models\Enemies", exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=root + rf"\ArtSource\Enemies\{blend_name}.blend")
    bpy.ops.object.select_all(action='SELECT')
    path = root + rf"\Assets\_Project\Art\Models\Enemies\{fbx_name}.fbx"
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'},
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False)
    return os.path.getsize(path)
