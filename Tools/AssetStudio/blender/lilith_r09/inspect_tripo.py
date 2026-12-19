"""Tripo dışa aktarımını Blender'da incele. Ölçümleri dosyaya yaz."""
import bpy, sys, json, numpy as np
from pathlib import Path
out=Path(sys.argv[-1])
for name in ['p','rig']:
    file=out/(name+'.fbx')
    if not file.exists():continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(file),use_anim=False,use_image_search=False)
    objects=list(bpy.context.scene.objects)
    o=max((o for o in objects if o.type=='MESH'),key=lambda o:len(o.data.vertices))
    m=o.data
    v=np.empty((len(m.vertices),3),'f')
    m.vertices.foreach_get('co',v.ravel())
    a=np.array(o.matrix_world)
    v=v@a[:3,:3].T+a[:3,3]
    print(name,v.min(0),v.max(0))
    m.calc_loop_triangles()
    f=np.empty((len(m.loop_triangles),3),'i')
    m.loop_triangles.foreach_get('vertices',f.ravel())
    np.savez(out/'work'/(name+'.npz'),v=v,f=f)
    record=dict(faces=len(m.polygons),quads=sum(p.loop_total==4 for p in m.polygons),triangles=len(f),
        vertices=len(v),uv=len(m.uv_layers),images=[list(i.size) for i in bpy.data.images],
        bones=[b.name for arm in objects if arm.type=='ARMATURE' for b in arm.data.bones],
        unweighted=sum(not v.groups for v in m.vertices),groups=len(o.vertex_groups))
    print(record)
    (out/(name+'.json')).write_text(json.dumps(record,indent=2))
    assert np.isfinite(v).all() and len(m.uv_layers)>0
