# TempoBlade hub ve oda yapilari (2.5D) - Blender betigi. Docs/design/varliklar-2-5d.md
# Arka planda calistirilir (acik Blender oturumuna dokunmaz):
#   blender.exe -b --factory-startup -P ArtSource/Props/props_builder.py
# Her yapi ayri FBX olarak Assets/_Project/Art/Models/Props/ altina, hepsi ArtSource/Props/props.blend'e yazilir.
# Malzeme adlari "TB_*": Unity tarafi (TempoBlade/2.5D/8) bu adlara gore URP malzemesi kurar; "Glow" icerenler isik yayar.
# Olcu: 1 Blender birimi = 1 oyun birimi. On yuz -Y (Unity'de kameraya bakar). Zemin z=0.
import bpy, bmesh, math, os
from mathutils import Vector

ROOT = r"C:\AvenoxBrain\Projects\TempoBlade"
OUT = os.path.join(ROOT, r"Assets\_Project\Art\Models\Props")
SRC = os.path.join(ROOT, r"ArtSource\Props")

PALETTE = {
    "TB_Stone": ("1B1B21", 0.85, 0.0, None, 0),
    "TB_StoneDark": ("0F0F13", 0.9, 0.0, None, 0),
    "TB_Graphite": ("292929", 0.7, 0.2, None, 0),
    "TB_Iron": ("3A3D44", 0.45, 0.85, None, 0),
    "TB_Gold": ("B8963E", 0.35, 0.9, None, 0),
    "TB_Wood": ("3B2A22", 0.8, 0.0, None, 0),
    "TB_Cloth": ("2A1B47", 0.9, 0.0, None, 0),
    "TB_Leather": ("2B211C", 0.75, 0.0, None, 0),
    "TB_Silver": ("C9CED6", 0.3, 0.9, None, 0),
    "TB_GlowViolet": ("8B5CF6", 0.4, 0.0, "8B5CF6", 6.0),
    "TB_GlowCyan": ("22D3EE", 0.4, 0.0, "22D3EE", 6.0),
    "TB_GlowCrimson": ("EF4444", 0.4, 0.0, "EF4444", 6.0),
    "TB_GlowEmber": ("FF6A2A", 0.4, 0.0, "FF6A2A", 8.0),
    "TB_GlowDim": ("5F7C8A", 0.5, 0.0, "6FA8B8", 1.5),
}


def lin(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple((x / 12.92) if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def mat(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    hexc, rough, metal, emit, strength = PALETTE[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*lin(hexc), 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emit:
        b.inputs["Emission Color"].default_value = (*lin(emit), 1)
        b.inputs["Emission Strength"].default_value = strength
    return m


def link(obj, coll):
    for c in obj.users_collection:
        c.objects.unlink(obj)
    coll.objects.link(obj)
    return obj


def finish(obj, coll, material, name):
    obj.name = name
    obj.data.materials.clear()
    obj.data.materials.append(mat(material))
    return link(obj, coll)


def box(coll, name, size, loc, material, rot=(0, 0, 0), bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel > 0:
        m = o.modifiers.new("Bevel", "BEVEL")
        m.width = bevel
        m.segments = 2
    return finish(o, coll, material, name)


def cyl(coll, name, r, depth, loc, material, rot=(0, 0, 0), verts=16, r2=None):
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=r2, depth=depth, location=loc, rotation=rot)
    return finish(bpy.context.active_object, coll, material, name)


def cone(coll, name, r, depth, loc, material, rot=(0, 0, 0), verts=8):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=0, depth=depth, location=loc, rotation=rot)
    return finish(bpy.context.active_object, coll, material, name)


def torus(coll, name, major, minor, loc, material, rot=(math.pi / 2, 0, 0), half=False):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor, major_segments=40, minor_segments=8,
                                     location=loc, rotation=rot)
    o = bpy.context.active_object
    if half:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        # yerel uzayda alt yariyi sil (kemer)
        kill = [v for v in bm.verts if v.co.y < -0.02]
        bmesh.ops.delete(bm, geom=kill, context="VERTS")
        bm.to_mesh(o.data)
        bm.free()
    return finish(o, coll, material, name)


def disc(coll, name, rx, rz, loc, material):
    bpy.ops.mesh.primitive_circle_add(vertices=40, radius=1, fill_type="NGON", location=loc, rotation=(math.pi / 2, 0, 0))
    o = bpy.context.active_object
    o.scale = (rx, 1, rz)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(o, coll, material, name)


def new_collection(name):
    c = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(c)
    return c


# ═══════════ Yapilar ═══════════

def build_portal(name, height, width, energy, accent, crown):
    c = new_collection(name)
    pw = 0.38
    half = width / 2
    box(c, "Base", (width + 1.0, 1.4, 0.18), (0, 0, 0.09), "TB_StoneDark", bevel=0.03)
    box(c, "Step", (width + 0.4, 1.0, 0.12), (0, -0.5, 0.06), "TB_Stone", bevel=0.02)
    for side in (-1, 1):
        x = side * (half + pw / 2)
        box(c, f"Pillar_{'L' if side < 0 else 'R'}", (pw, pw * 1.2, height - 0.6), (x, 0, 0.18 + (height - 0.6) / 2), "TB_Stone", bevel=0.04)
        box(c, f"Cap_{'L' if side < 0 else 'R'}", (pw * 1.35, pw * 1.5, 0.16), (x, 0, height - 0.34), "TB_Graphite", bevel=0.02)
        # run seritleri
        for i in range(3):
            box(c, f"Rune_{side}_{i}", (0.05, 0.02, 0.32), (x, -pw * 0.62, 0.6 + i * (height - 1.2) / 3), "TB_Glow" + energy)
    # kemer
    torus(c, "Arch", half + pw / 2, pw * 0.45, (0, 0, height - 0.42), "TB_Stone", half=True)
    torus(c, "ArchInner", half - 0.05, 0.06, (0, -0.05, height - 0.42), "TB_Glow" + accent, half=True)
    # enerji yuzeyi (Swirl: Unity tarafinda doner/nabiz atar)
    disc(c, "Swirl", half - 0.1, (height - 0.6) / 2 + 0.1, (0, 0, 0.18 + (height - 0.6) / 2 + 0.1), "TB_Glow" + energy)
    disc(c, "SwirlCore", (half - 0.1) * 0.45, ((height - 0.6) / 2) * 0.45, (0, -0.03, 0.18 + (height - 0.6) / 2 + 0.1), "TB_Glow" + accent)
    if crown:
        for side in (-1, 1):
            cone(c, f"Horn_{side}", 0.14, 0.9, (side * (half * 0.55), 0, height + 0.25), "TB_GlowCrimson" if crown == "crimson" else "TB_Graphite",
                 rot=(0, side * -0.45, 0))
        cone(c, "Crown", 0.12, 0.6, (0, 0, height + 0.15), "TB_Gold")
    return c


def build_reward_door():
    c = new_collection("Door_Reward")
    w, h, pw = 1.6, 2.3, 0.32
    box(c, "Base", (w + 1.0, 1.0, 0.14), (0, 0, 0.07), "TB_StoneDark", bevel=0.02)
    for side in (-1, 1):
        x = side * (w / 2 + pw / 2)
        box(c, f"Pillar_{side}", (pw, pw, h), (x, 0, 0.14 + h / 2), "TB_Stone", bevel=0.03)
        cone(c, f"Spike_{side}", 0.12, 0.45, (x, 0, h + 0.36), "TB_Iron")
    box(c, "Lintel", (w + pw * 2 + 0.2, pw * 1.1, 0.26), (0, 0, h + 0.13), "TB_Graphite", bevel=0.03)
    for side in (-1, 1):
        box(c, f"Leaf_{side}", (w / 2 - 0.03, 0.12, h - 0.1), (side * (w / 4), 0.05, 0.14 + (h - 0.1) / 2), "TB_Wood", bevel=0.02)
        box(c, f"Band_{side}", (w / 2 - 0.03, 0.14, 0.08), (side * (w / 4), 0.05, 0.8), "TB_Iron")
        box(c, f"Band2_{side}", (w / 2 - 0.03, 0.14, 0.08), (side * (w / 4), 0.05, 1.8), "TB_Iron")
    box(c, "Glyph", (0.42, 0.04, 0.42), (0, -0.04, 1.35), "TB_GlowViolet", rot=(0, math.radians(45), 0))
    box(c, "Seam", (0.04, 0.04, h - 0.2), (0, -0.03, 0.14 + (h - 0.1) / 2), "TB_GlowViolet")
    return c


def build_blacksmith():
    c = new_collection("Blacksmith")
    # ocak
    box(c, "Forge", (1.3, 1.0, 0.9), (-0.7, 0.2, 0.45), "TB_Stone", bevel=0.05)
    box(c, "Coals", (1.05, 0.75, 0.08), (-0.7, 0.2, 0.92), "TB_GlowEmber")
    cyl(c, "Chimney", 0.42, 1.8, (-0.7, 0.45, 1.8), "TB_StoneDark", verts=8, r2=0.26)
    box(c, "Hood", (1.4, 1.0, 0.18), (-0.7, 0.2, 1.05), "TB_Iron", bevel=0.02)
    # ors
    box(c, "AnvilBase", (0.55, 0.4, 0.3), (0.75, -0.1, 0.15), "TB_Iron", bevel=0.03)
    box(c, "AnvilWaist", (0.32, 0.25, 0.3), (0.75, -0.1, 0.45), "TB_Iron")
    box(c, "AnvilTop", (0.85, 0.32, 0.18), (0.75, -0.1, 0.69), "TB_Iron", bevel=0.02)
    cone(c, "AnvilHorn", 0.14, 0.45, (1.38, -0.1, 0.69), "TB_Iron", rot=(0, math.radians(90), 0))
    box(c, "HotBlade", (0.6, 0.06, 0.03), (0.72, -0.12, 0.8), "TB_GlowCrimson")
    # cekic
    cyl(c, "HammerHandle", 0.035, 0.7, (1.1, 0.25, 0.4), "TB_Wood", rot=(math.radians(25), 0, 0), verts=8)
    box(c, "HammerHead", (0.24, 0.12, 0.12), (1.1, 0.4, 0.72), "TB_Iron")
    # fici
    cyl(c, "Barrel", 0.32, 0.7, (0.1, 0.55, 0.35), "TB_Wood", verts=12)
    cyl(c, "Water", 0.29, 0.02, (0.1, 0.55, 0.7), "TB_GlowDim", verts=12)
    # zemin
    box(c, "Floor", (3.0, 1.8, 0.06), (0, 0.15, 0.03), "TB_StoneDark")
    return c


def build_shop():
    c = new_collection("Shop")
    box(c, "Counter", (2.4, 0.8, 0.12), (0, -0.2, 0.9), "TB_Wood", bevel=0.02)
    for x in (-1.1, 1.1):
        for y in (-0.5, 0.1):
            box(c, f"Leg_{x}_{y}", (0.1, 0.1, 0.85), (x, y, 0.42), "TB_Wood")
    box(c, "Front", (2.4, 0.06, 0.6), (0, -0.6, 0.55), "TB_Cloth")
    box(c, "FrontTrim", (2.4, 0.08, 0.06), (0, -0.62, 0.84), "TB_Gold")
    # tente
    for x in (-1.25, 1.25):
        cyl(c, f"Pole_{x}", 0.05, 2.4, (x, 0.35, 1.2), "TB_Iron", verts=8)
    box(c, "Canopy", (2.8, 1.4, 0.06), (0, -0.05, 2.35), "TB_Cloth", rot=(math.radians(-14), 0, 0))
    box(c, "CanopyTrim", (2.8, 0.06, 0.12), (0, -0.74, 2.2), "TB_GlowViolet")
    # fener
    cyl(c, "LanternRod", 0.02, 0.4, (1.0, -0.7, 2.0), "TB_Iron", verts=6)
    cyl(c, "Lantern", 0.11, 0.24, (1.0, -0.7, 1.72), "TB_GlowCyan", verts=8)
    # sandiklar ve mallar
    box(c, "Crate1", (0.5, 0.5, 0.5), (-1.5, 0.3, 0.25), "TB_Wood", bevel=0.02)
    box(c, "Crate2", (0.4, 0.4, 0.4), (-1.45, 0.25, 0.7), "TB_Wood", rot=(0, 0, math.radians(18)), bevel=0.02)
    cyl(c, "Potion1", 0.07, 0.2, (-0.6, -0.3, 1.06), "TB_GlowCrimson", verts=8)
    cyl(c, "Potion2", 0.07, 0.2, (-0.4, -0.3, 1.06), "TB_GlowCyan", verts=8)
    box(c, "Blade", (0.7, 0.05, 0.08), (0.5, -0.35, 1.0), "TB_Silver", rot=(0, 0, math.radians(10)))
    # kukuletali tuccar
    cyl(c, "Robe", 0.38, 1.4, (0, 0.45, 0.7), "TB_Leather", verts=12, r2=0.18)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=0.22, location=(0, 0.42, 1.55))
    finish(bpy.context.active_object, c, "TB_StoneDark", "Head")
    cone(c, "Hood", 0.3, 0.55, (0, 0.47, 1.72), "TB_Cloth", verts=10)
    for x in (-0.07, 0.07):
        box(c, f"Eye_{x}", (0.05, 0.02, 0.025), (x, 0.22, 1.56), "TB_GlowCyan")
    return c


def export(coll, fname):
    bpy.ops.object.select_all(action="DESELECT")
    for o in coll.all_objects:
        o.select_set(True)
    path = os.path.join(OUT, fname + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", bake_anim=False)
    return os.path.getsize(path)


def main():
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(SRC, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)

    builds = [
        (lambda: build_portal("Portal_Run", 3.2, 2.0, "Violet", "Cyan", "crimson"), "Portal_Run"),
        (lambda: build_portal("Portal_Menu", 2.7, 1.7, "Dim", "Cyan", "iron"), "Portal_Menu"),
        (lambda: build_portal("Portal_Exit", 2.8, 1.6, "Cyan", "Violet", None), "Portal_Exit"),
        (build_reward_door, "Door_Reward"),
        (build_blacksmith, "Blacksmith"),
        (build_shop, "Shop"),
    ]
    report = []
    for build, fname in builds:
        coll = build()
        size = export(coll, fname)
        tris = 0
        for o in coll.all_objects:
            if o.type == "MESH":
                dg = bpy.context.evaluated_depsgraph_get()
                me = o.evaluated_get(dg).to_mesh()
                tris += sum(len(p.vertices) - 2 for p in me.polygons)
                o.evaluated_get(dg).to_mesh_clear()
        report.append(f"{fname}: {len(coll.all_objects)} parca, ~{tris} ucgen, {size} bayt")
        # sonraki yapi dunyada ust uste binmesin
        coll.hide_viewport = False
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SRC, "props.blend"))
    print("PROPS_OK")
    for r in report:
        print(r)


main()
