"""Aynı poz için yerleştirilmiş Mixamo iskeletini koru. Yalnız yüzey ve bağ değişir."""
from pathlib import Path
import sys, bpy, numpy as np

out = Path(sys.argv[-1])
data = np.load(out/'work/reduced.npz')
skin = np.load(out/'work/bind.npz')
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(out/'rig.fbx'), use_anim=False, use_image_search=False)
obj, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
arm = obj.find_armature()
assert [g.name for g in obj.vertex_groups] == list(skin['names'])
v = data['v'].copy()
v[:,1] += .000306
mesh = bpy.data.meshes.new('CH-R10')
mesh.from_pydata(v.tolist(), [], data['f'].tolist())
mesh.transform(obj.matrix_world.inverted())
mesh.uv_layers.new().data.foreach_set('uv', data['uv'].ravel())
mesh.polygons.foreach_set('use_smooth', np.ones(len(mesh.polygons), bool))
obj.data = mesh
obj.vertex_groups.clear()
groups = [obj.vertex_groups.new(name=str(n)) for n in skin['names']]
for j, (ids, ws) in enumerate(zip(skin['ids'], skin['weights'])):
    for i, weight in zip(ids, ws):
        if weight > 0:
            groups[i].add([j], float(weight), 'REPLACE')
assert obj.find_armature() == arm
mat = bpy.data.materials.new('Source')
mat.use_nodes = True
mesh.materials.append(mat)
tree = mat.node_tree
bs = tree.nodes.get('Principled BSDF')
def image(channel):
    node = tree.nodes.new('ShaderNodeTexImage')
    node.image = bpy.data.images.load(str(out.parent/'CH-R08/Textures'/('Source_'+channel+'.png')))
    if channel != 'BaseColor':
        node.image.colorspace_settings.name = 'Non-Color'
    node.image.pack()
    return node.outputs[0]
link = tree.links.new
link(image('BaseColor'), bs.inputs['Base Color'])
normal = tree.nodes.new('ShaderNodeNormalMap')
link(image('Normal'), normal.inputs['Color'])
link(normal.outputs[0], bs.inputs['Normal'])
split = tree.nodes.new('ShaderNodeSeparateColor')
link(image('ORM'), split.inputs[0])
link(split.outputs[1], bs.inputs['Roughness'])
link(split.outputs[2], bs.inputs['Metallic'])
bpy.ops.export_scene.fbx(filepath=str(out/'Lilith.fbx'), bake_anim=False, add_leaf_bones=False,
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         use_mesh_modifiers=False, path_mode='COPY', embed_textures=True)
