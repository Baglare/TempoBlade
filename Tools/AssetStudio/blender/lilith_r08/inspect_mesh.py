"""FBX dünya koordinatları ve mevcut deformasyon iskeleti."""
import sys, bpy, numpy as np, json
from pathlib import Path
out=Path(sys.argv[-1])
repo=Path(__file__).resolve().parents[4]
bpy.ops.wm.open_mainfile(filepath=str(repo/'ArtSource/Characters/CH-R06/Lilith.blend'),load_ui=False)
rig=bpy.data.objects['Human.rig']
bones={b.name:list(rig.matrix_world@b.head_local) for b in rig.data.bones}
(out/'work/bones.json').write_text(json.dumps(bones))
print([(o.name,len(o.data.vertices)) for o in bpy.context.scene.objects if o.type=='MESH'])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(out/'raw/Lilith.fbx'),use_anim=False,use_image_search=False)
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
print([(o.name,len(o.data.polygons),o.dimensions[:]) for o in meshes])
o=max(meshes,key=lambda m:len(m.data.vertices))
m=o.data
v=np.empty((len(m.vertices),3),'f')
m.vertices.foreach_get('co',v.ravel())
a=np.array(o.matrix_world,dtype='f')
v=v@a[:3,:3].T+a[:3,3]
f=np.empty((len(m.polygons),3),'i')
m.loops.foreach_get('vertex_index',f.ravel())
uv=np.empty((len(m.loops),2),'f')
m.uv_layers.active.data.foreach_get('uv',uv.ravel())
print(v.min(0),v.max(0),len(f),len(v))
np.savez(out/'work/mesh.npz',v=v,f=f,uv=uv)
