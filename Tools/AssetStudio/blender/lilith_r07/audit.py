"""Blender arka plan süreci. Girdi salt okunur, türevlerin yeri depo dışında."""
import bpy, sys, json, hashlib, math, bmesh
from pathlib import Path
import numpy as np
from mathutils import Vector

args = sys.argv[sys.argv.index('--')+1:]
src, out = map(Path, args[:2])
mode = args[2] if len(args)>2 else 'raw'
if not __debug__:
    raise RuntimeError("Doğrulamalar açık olmalı. Python -O kullanmayın.")
repo=Path(__file__).resolve().parents[4]
src, out = src.resolve(), out.resolve()
if mode not in ('raw','final') or out.is_relative_to(repo):
    raise ValueError('raw / final modu ve depo dışı çıktı gerekli')
if mode=='raw' and (out.is_relative_to(src) or any(len(list(src.glob(ext)))!=1 for ext in ('*.glb','*.fbx'))):
    raise ValueError('Tek GLB ve FBX içeren girdi ile ayrı çıktı klasörü gerekli')
out.mkdir(exist_ok=True, parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)


def read_mesh(o):
    m = o.data
    bm = bmesh.new()
    bm.from_mesh(m)
    v = np.empty(len(m.vertices)*3,'f')
    m.vertices.foreach_get('co',v)
    v = v.reshape(-1,3)
    mat = np.array(o.matrix_world)
    v = v @ mat[:3,:3].T + mat[:3,3]
    f = np.empty(len(m.loops),'i')
    m.loops.foreach_get('vertex_index',f)
    uv = np.zeros((len(f),2),'f')
    if m.uv_layers.active:
        m.uv_layers.active.data.foreach_get('uv',uv.ravel())
    m.calc_loop_triangles()
    loops = np.empty((len(m.loop_triangles),3),'i')
    m.loop_triangles.foreach_get('loops',loops.ravel())
    a,b,c=uv[loops].transpose(1,0,2)
    det=(b[:,0]-a[:,0])*(c[:,1]-a[:,1])-(c[:,0]-a[:,0])*(b[:,1]-a[:,1])
    data = dict(name=o.name,verts=len(v),faces=len(m.polygons),triangles=len(loops),
                bounds=[v.min(0).tolist(),v.max(0).tolist()],uvLayers=len(m.uv_layers),
                uvFlipped=int((det<0).sum()),uvZero=int((det==0).sum()),
                openEdges=sum(e.is_boundary for e in bm.edges),
                nonManifold=sum(not e.is_manifold for e in bm.edges),
                winding=sum(e.is_manifold and not e.is_contiguous for e in bm.edges),
                degenerate=sum(p.calc_area()<1e-12 for p in bm.faces),
                materials=[s.name for s in o.material_slots],groups=len(o.vertex_groups))
    bm.free()
    if mode=='raw':
        np.savez(out/(ext+'.npz'),v=v,f=f[loops],uv=uv[loops])
    return data


report = {}
for ext in (['fbx','glb'] if mode=='raw' else ['fbx','glb','blend']):
    file=next(src.glob('*.'+ext)) if mode=='raw' else src/('Lilith.'+ext)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if ext=='fbx':
        bpy.ops.import_scene.fbx(filepath=str(file),use_image_search=False)
    elif ext=='glb':
        bpy.ops.import_scene.gltf(filepath=str(file),merge_vertices=(mode=='raw'))
    else:
        bpy.ops.wm.open_mainfile(filepath=str(file),load_ui=False)
    bpy.context.view_layer.update()
    report[ext] = dict(file=file.name,sha256=hashlib.sha256(file.read_bytes()).hexdigest(),
                       blender=bpy.app.version_string,
                       meshes=[read_mesh(o) for o in bpy.context.scene.objects if o.type=='MESH' and not o.name.startswith('Icosphere')],
                       bones={o.name:len(o.data.bones) for o in bpy.context.scene.objects if o.type=='ARMATURE'},
                       images={i.name:list(i.size) for i in bpy.data.images if i.type=='IMAGE'})
    print(ext, str(report[ext])[:900],flush=True)
    (out/(mode+'.json')).write_text(json.dumps(report,indent=2))
if 'video' not in args:
    sys.exit()
scene=bpy.context.scene
sc=1 if mode=='raw' else 1.85
prefs=bpy.context.preferences.addons['cycles'].preferences
prefs.compute_device_type='OPTIX'
prefs.refresh_devices()
for dev in prefs.devices:
    dev.use=dev.type=='OPTIX'
    print('Device',dev.name,dev.use)
assert any(d.use for d in prefs.devices)
scene.render.engine='CYCLES'
scene.cycles.device='GPU'
scene.cycles.samples=4
scene.cycles.max_bounces=2
scene.cycles.use_denoising=True
scene.render.use_persistent_data=True
scene.world=bpy.data.worlds.new("Slate")
scene.world.color=(.14,.12,.17)
scene.render.resolution_percentage=100
scene.render.resolution_x=448
scene.render.resolution_y=600
scene.render.image_settings.file_format='PNG'
scene.view_settings.view_transform='AgX'
bpy.ops.object.camera_add()
cam=scene.camera=bpy.context.object
cam.data.type='ORTHO'
cam.data.ortho_scale=1.12*sc
def aim(o,pos,z):
    o.location=Vector(pos)*sc
    o.rotation_euler=(Vector((0,0,z*sc))-o.location).to_track_quat('-Z','Y').to_euler()
for pos,color,power in [((-.8,-1,1.5),(1,.84,.74),45),((1,-1,.9),(.65,.75,1),23),((0,.8,1.4),(.95,.65,1),60)]:
    bpy.ops.object.light_add(type='AREA')
    light=bpy.context.object
    light.data.energy=power*sc*sc
    light.data.size=.8*sc
    light.data.color=color
    aim(light,pos,.6)
def shot(angle,z,name):
    a=math.radians(angle)
    aim(cam,(3*math.sin(a),-3*math.cos(a),z),z)
    scene.render.filepath=str(out/(mode+name+'.png'))
    bpy.ops.render.render(write_still=True)
for i in range(36):
    shot(i*10,.5,'%02d'%i)
cam.data.ortho_scale=.285*sc
scene.cycles.samples=12
scene.render.resolution_x=scene.render.resolution_y=800
for i in (0,45,90,-45):
    shot(i,.868 if mode=='raw' else .936,'face'+str(i))
