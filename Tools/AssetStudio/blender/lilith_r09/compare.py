"""Ham yüzey örneklerinden en yakın üçgene uzaklık ve aynı eksende kil önizleme."""
from pathlib import Path
import bpy, sys, numpy as np, json
from mathutils.bvhtree import BVHTree
from mathutils import Vector
out=Path(sys.argv[-1])
v=np.load(out/'work/mesh.npz')['v'][::31]
result={}
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
for name in ['p','reduced']:
    d=np.load(out/'work'/(name+'.npz'))
    bvh=BVHTree.FromPolygons(d['v'].tolist(),d['f'].tolist(),all_triangles=True)
    dist=np.array([bvh.find_nearest(co)[3] for co in v])*1900/.981506
    result[name]={k:np.percentile(dist[mask],[50,95,99,100]).round(3).tolist() for k,mask in
        [('all',v[:,2]>=0),('face',(v[:,2]>.835)&(v[:,2]<.94)&(v[:,0]>.04)&(abs(v[:,1])<.055)),('hair',v[:,0]<-.07)]}
    print(name,result[name])
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(d['v'].tolist(),[],d['f'].tolist())
    ob=bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(ob)
    ob.location.y=.32 if name=='reduced' else -.32
    mesh.polygons.foreach_set('use_smooth',np.ones(len(mesh.polygons),bool))
(out/'deviation.json').write_text(json.dumps(result,indent=2))
bpy.ops.object.camera_add(location=(3,0,.49))
cam=bpy.context.object
scene.camera=cam
cam.rotation_euler=Vector((-1,0,0)).to_track_quat('-Z','Y').to_euler()
cam.data.type='ORTHO'
cam.data.ortho_scale=1.32
scene.render.engine='BLENDER_WORKBENCH'
scene.display.shading.show_cavity=True
scene.render.resolution_x=960
scene.render.resolution_y=760
scene.render.resolution_percentage=100
scene.render.filepath=str(out/'compare.png')
bpy.ops.render.render(write_still=True)
