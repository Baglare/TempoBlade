"""Blender 5.3 • CH-R10 kaynak ağına dokunmadan ortak iskeletli üç ayrıntı düzeyi."""
import bpy, sys, json, hashlib
import numpy as np
from pathlib import Path

out = Path(sys.argv[-1]).resolve()
if not __debug__ or out.name.casefold() in {'ch-r08','ch-r10'} or (out/'Lilith.fbx').exists():
    raise ValueError("Türev için ayrı, boş bir çıktı klasörü kullanın")
src = out.parent/'CH-R10'
fbx = src/'Lilith.fbx'
assert hashlib.sha256(fbx.read_bytes()).hexdigest() == json.loads((src/'manifest.json').read_text())['files'][fbx.name]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(fbx),use_anim=False,use_image_search=False)
body, = [o for o in bpy.context.scene.objects if o.type == 'MESH']
rig = body.find_armature()
assert len(body.data.polygons) == 486150
body.data.materials.clear()
body.data.materials.append(bpy.data.materials.new("Lilith"))
bpy.ops.object.select_all(action='DESELECT')
bpy.context.view_layer.objects.active = rig
rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
bones = rig.data.edit_bones
chains = [('Mane','Head',(-.055,0,.823),(-.036,0,-.133)),
          ('TrainL','Hips',(-.018,.10,.52),(-.032,.024,-.151)),
          ('TrainR','Hips',(-.018,-.08,.52),(-.032,-.024,-.151)),
          ('Sash','Hips',(.152,.012,.53),(.01,-.012,-.101))]
for chain,parent,start,step in chains:
    prev = bones['mixamorig:'+parent]
    for i in range(3):
        b = bones.new(chain+str(i))
        b.head = np.array(start)+np.array(step)*i
        b.tail = np.array(start)+np.array(step)*(i+1)
        b.parent = prev
        prev = b
bpy.ops.object.mode_set(mode='OBJECT')
for key,_,_,_ in chains:
    for i in range(3):
        body.vertex_groups.new(name=key+str(i))
groups = list(body.vertex_groups)
def ramp(t):
    t = min(1.,max(0.,t))
    return t*t*(3-2*t)
def replace(v, weights):
    for old in list(v.groups):
        groups[old.group].remove([v.index])
    for name,weight in weights.items():
        if weight > 0:
            body.vertex_groups[name].add([v.index],weight,'REPLACE')
hair = np.zeros(len(body.data.vertices),bool)
counts = dict.fromkeys([c[0] for c in chains],0)
for v in body.data.vertices:
    x,y,z = v.co
    main = groups[max(v.groups,key=lambda g:g.weight).group].name.split(':')[-1]
    if main in ('LeftHand','RightHand','RightHandPinky1','LeftHandThumb3'):
        if z < (.528 if y>0 else .51):
            replace(v,{'mixamorig:'+('LeftHand' if y>0 else 'RightHand'):1.})
        continue
    hair[v.index] = main=='Head' and (x<.036 or abs(y)>.052 or z>.9)
    if main=='Head' and z<.816 and x<.025:
        c = 0
    elif main=='Hips' and z<.51:
        c = 3 if x>.10 and abs(y)<.09 else (1 if y>0 else 2)
    else:
        continue
    name,anchor,start,step = chains[c]
    amount = ramp((start[2]-z)/.104)
    if c==0:
        amount *= ramp((.025-x)/.052)
    if not amount: continue
    counts[name]+=1
    t = min(1.999,max(0.,(start[2]-z)/-step[2]-.4))
    i = int(t)
    blend = ramp(t-i)
    replace(v,{'mixamorig:'+anchor:1-amount,name+str(i):amount*(1-blend),name+str(i+1):amount*blend})
print('chains',counts)
assert min(counts.values())>100
# Yakın duran yüzeylere taşan ağırlıklar, özellikle kalça ve saçta
# el hareketiyle sivri üçgen üretiyor. Bağlı ana kol adasını koru.
verts = body.data.vertices
edges = np.empty(len(body.data.edges)*2,'i')
body.data.edges.foreach_get('vertices',edges)
def clean_islands(side, parts):
    ids = {body.vertex_groups['mixamorig:'+side+p].index for p in parts}
    affected = {v.index for v in verts if any(g.group in ids and g.weight>0 for g in v.groups)}
    adjacent = {i:[] for i in affected}
    for a,b in edges.reshape(-1,2).tolist():
        if a in affected: adjacent[a].append(b)
        if b in affected: adjacent[b].append(a)
    islands = []
    while affected:
        island = [affected.pop()]
        for i in island:
            for j in adjacent[i]:
                if j in affected:
                    affected.remove(j)
                    island.append(j)
        islands.append(island)
    islands.sort(key=len,reverse=True)
    print(side,parts,'korunan',len(islands[0]),'ayrılan',sum(map(len,islands[1:])))
    for island in islands[1:]:
        for i in island:
            weights = {}
            for j in [i]+adjacent[i]:
                for g in verts[j].groups:
                    if g.group not in ids and g.weight>0:
                        key = groups[g.group].name
                        weights[key] = weights.get(key,0)+g.weight
                if j==i and weights: break
            if not weights:
                weights['mixamorig:Hips']=1.
            total = sum(weights.values())
            replace(verts[i],{k:value/total for k,value in weights.items()})
for side in ('Left','Right'):
    clean_islands(side,('Hand','ForeArm'))
    clean_islands(side,('Arm',))
uv = np.empty((len(body.data.loops),2),'f')
body.data.uv_layers.active.data.foreach_get('uv',uv.ravel())
indices = np.empty(len(uv),'i')
body.data.loops.foreach_get('vertex_index',indices)
np.save(out/'hair.npy',uv.reshape(-1,3,2)[hair[indices].reshape(-1,3).all(1)])
body.name = 'Detail0'
levels = [body]
for i,ratio in enumerate([.32,.095],1):
    lod = body.copy()
    lod.data = body.data.copy()
    lod.name = 'Detail'+str(i)
    bpy.context.collection.objects.link(lod)
    bpy.context.view_layer.objects.active=lod
    dec = lod.modifiers.new('QEM','DECIMATE')
    dec.ratio = ratio
    dec.use_collapse_triangulate = True
    bpy.ops.object.modifier_move_to_index(modifier=dec.name,index=0)
    bpy.ops.object.modifier_apply(modifier=dec.name)
    levels.append(lod)
print('triangles',[len(o.data.polygons) for o in levels])
bpy.ops.export_scene.fbx(filepath=str(out/'Lilith.fbx'),object_types={'ARMATURE','MESH'},
    use_mesh_modifiers=False,bake_anim=False,add_leaf_bones=False,
    apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL')
