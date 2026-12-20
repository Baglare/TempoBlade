"""GLB üçgenlerini Meshopt ile aç, FBX rig'inin kaynak uzayındaki bağını oku."""
from pathlib import Path
import sys, bpy, numpy as np
out = Path(sys.argv[-1])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(out/'rig.fbx'), use_anim=False, use_image_search=False)
obj, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
arm = obj.find_armature()
bones = {b.name.split(':')[-1]: list(arm.matrix_world @ b.head_local) for b in arm.data.bones}
print({k: np.round(v, 3).tolist() for k,v in bones.items() if not k[-1].isdigit() or k.startswith('Spine')})
w = np.zeros((len(obj.data.vertices), len(obj.vertex_groups)), 'f')
for v in obj.data.vertices:
    for g in v.groups:
        w[v.index, g.group] = g.weight
np.savez(out/'work/skin.npz', weights=w, names=[g.name for g in obj.vertex_groups])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(out/'p.glb'), merge_vertices=False)
mesh, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
print('GLB', mesh.dimensions[:], len(mesh.data.vertices), len(mesh.data.polygons))
assert len(mesh.data.polygons) == 23487 and .98 < mesh.dimensions.z < .99
mesh.data.materials.clear()
mesh.data.materials.append(bpy.data.materials.new('P2'))
bpy.ops.export_scene.fbx(filepath=str(out/'glb.fbx'), bake_anim=False, use_mesh_modifiers=False)
