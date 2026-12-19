"""Aynı kaynak pozunda, bağ öncesi UV ve ayrıntı kontrolü. Unity ölçümünden ayrı."""
import bpy,sys,numpy as np
from pathlib import Path
from mathutils import Vector
out=Path(sys.argv[-1])
prior=out.parent/'CH-R08'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
bpy.ops.object.camera_add(location=(3,0,.49))
cam=bpy.context.object
scene.camera=cam
cam.rotation_euler=Vector((-1,0,0)).to_track_quat('-Z','Y').to_euler()
cam.data.type='ORTHO'
cam.data.ortho_scale=1.055
scene.render.engine='BLENDER_WORKBENCH'
scene.display.shading.color_type='TEXTURE'
scene.display.shading.light='STUDIO'
scene.display.shading.show_specular_highlight=False
scene.render.resolution_x=850
scene.render.resolution_y=1300
scene.render.resolution_percentage=100
scene.view_settings.view_transform='Standard'
for name,tex in [('tripo','Source'),('r08','R08'),('p2','P2'),('r09','R09')]:
    if name=='p2':
        bpy.ops.import_scene.fbx(filepath=str(out/'p.fbx'),use_anim=False,use_image_search=False)
        ob=next(o for o in scene.objects if o.type=='MESH')
        m=ob.data
        m.materials.clear()
    elif name!='r08':
        d=np.load(out/'work'/('mesh.npz' if name=='tripo' else 'reduced.npz'))
        v,f=d['v'],d['f']
        m=bpy.data.meshes.new(name)
        m.vertices.add(len(v))
        m.vertices.foreach_set('co',v.ravel())
        m.loops.add(f.size)
        m.loops.foreach_set('vertex_index',f.ravel())
        m.polygons.add(len(f))
        m.polygons.foreach_set('loop_start',np.arange(0,f.size,3,dtype='i'))
        m.update(calc_edges=True)
        m.uv_layers.new().data.foreach_set('uv',d['uv'].ravel())
        ob=bpy.data.objects.new(name,m)
        scene.collection.objects.link(ob)
    m.polygons.foreach_set('use_smooth',np.ones(len(m.polygons),bool))
    mat=bpy.data.materials.new(name)
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    img=nodes.new('ShaderNodeTexImage')
    img.image=bpy.data.images.load(str((prior if name in ['tripo','r08'] else out)/'Textures'/(tex+'_BaseColor.png')))
    nodes.active=img
    mat.node_tree.links.new(img.outputs[0],nodes.get('Principled BSDF').inputs['Base Color'])
    m.materials.clear()
    m.materials.append(mat)
    scene.render.filepath=str(out/('aligned-'+name+'.png'))
    bpy.ops.render.render(write_still=True)
    if name!='tripo':
        bpy.data.objects.remove(ob,do_unlink=True)
        bpy.data.meshes.remove(m)
