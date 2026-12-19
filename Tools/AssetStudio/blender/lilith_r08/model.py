"""İzole Blender ile CH-R08 araştırma kaynağı, gövde ve iki silah."""
from pathlib import Path
import bpy,sys,numpy as np
from mathutils import Vector,Matrix
from math import pi
out=Path(sys.argv[-1]).resolve()
repo=Path(__file__).resolve().parents[4]
assert not out.is_relative_to(repo)
bpy.ops.wm.open_mainfile(filepath=str(repo/'ArtSource/Characters/CH-R06/Lilith.blend'),load_ui=False)
runtime='--runtime' in sys.argv
scene=bpy.context.scene
scene['rights']='CH-R08 / RESEARCH ONLY / Private visibility not independently verified'
if runtime: scene['rights']='CH-R09 / Pro / see manifest.json'
bpy.context.preferences.filepaths.save_version=0
rig=bpy.data.objects['Human.rig']
rig.animation_data_clear()
for bone in rig.pose.bones: bone.matrix_basis.identity()
for o in list(scene.objects):
    if o!=rig:bpy.data.objects.remove(o,do_unlink=True)
bpy.context.view_layer.update()
mat=bpy.data.materials.new('R09_Moon' if runtime else 'R08_Moon')
mat.use_nodes=True
nodes=mat.node_tree.nodes
link=mat.node_tree.links.new
bs=nodes.get('Principled BSDF')
def sample(key,y):
    img=bpy.data.images.load(str(out/'Textures'/(('R09_' if runtime else 'R08_')+key+'.png')))
    if key!='BaseColor': img.colorspace_settings.name='Non-Color'
    img.pack()
    n=nodes.new('ShaderNodeTexImage')
    n.image=img
    n.location=(-820,y)
    return n.outputs[0]
link(sample('BaseColor',470),bs.inputs['Base Color'])
sep=nodes.new('ShaderNodeSeparateColor')
sep.location=(-460,105)
link(sample('ORM',100),sep.inputs[0])
link(sep.outputs[1],bs.inputs['Roughness'])
link(sep.outputs[2],bs.inputs['Metallic'])
nm=nodes.new('ShaderNodeNormalMap')
nm.location=(-460,-250)
link(sample('Normal',-250),nm.inputs['Color'])
link(nm.outputs['Normal'],bs.inputs['Normal'])
def export(name,objects):
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objects:ob.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,add_leaf_bones=False,
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',use_mesh_modifiers=False,bake_anim=False,
        axis_forward='-Z',axis_up='Y',path_mode='COPY',embed_textures=True)
    bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),use_selection=True,export_format='GLB',
        export_morph_normal=False,export_animations=False,export_tangents=True,export_extras=True)
def build(name,d,v):
    f=d['f']
    m=bpy.data.meshes.new(name)
    m.vertices.add(len(v))
    m.vertices.foreach_set('co',np.ascontiguousarray(v,'f').ravel())
    m.loops.add(f.size)
    m.loops.foreach_set('vertex_index',f.ravel())
    m.polygons.add(len(f))
    m.polygons.foreach_set('loop_start',np.arange(0,f.size,3,dtype='i'))
    m.update(calc_edges=True)
    # Kaynak FBX'te 1/4096 ızgarasına düşmüş UV üçgenleri var.
    uv=d['uv']
    # Aynı tepeye aynı küçük ofseti vererek gereksiz UV dikişlerini azalt.
    rng=np.random.default_rng(8)
    delta=rng.integers(-48,49,(len(v),2)).astype('f')/np.float32(16777216)
    uv+=delta[f]
    a,b,c=uv.transpose(1,0,2)
    det=(b-a)[:,0]*(c-a)[:,1]-(c-a)[:,0]*(b-a)[:,1]
    bad=np.flatnonzero(det==0)
    print('UV',name,len(bad))
    step=1/131072
    for j in range(3):
        edge=uv[bad,(j+2)%3]-uv[bad,(j+1)%3]
        size=np.linalg.norm(edge,axis=1)
        ok=size>0
        uv[bad[ok],j]+=step*edge[ok,::-1]*[-1,1]/size[ok,None]
        bad=bad[~ok]
    uv[bad,1,0]+=step
    uv[bad,2,1]+=step
    m.uv_layers.new().data.foreach_set('uv',uv.ravel())
    m.polygons.foreach_set('use_smooth',np.ones(len(f),bool))
    m.materials.append(mat)
    ob=bpy.data.objects.new(name,m)
    scene.collection.objects.link(ob)
    ob['rights']=scene['rights']
    return ob
for side in ['Left','Right']:
    d=np.load(out/'work'/(side+'.npz'))
    v=d['v']
    tip=v[v[:,2].argmin()]
    throat=v[v[:,2]>v[:,2].max()-.008].mean(0)
    axis=Vector(tip-throat).normalized()
    rotation=axis.rotation_difference(Vector((0,0,1))).to_matrix()
    local=(v-tip)@np.array(rotation).T
    local*=.379/np.linalg.norm(tip-throat)
    local[:,2]+=.462
    blade=build('Dagger_'+side,d,local)
    # Bağımsız kabza, kesilen tutuş hattından elin içinden geçer.
    bpy.ops.mesh.primitive_cylinder_add(vertices=24,end_fill_type="TRIFAN",radius=.013,depth=.204,location=(0,0,.010))
    handle=bpy.context.object
    handle.data.materials.append(mat)
    for loop in handle.data.uv_layers.active.data:loop.uv=loop.uv*.003+Vector((.51,.50))
    blade.select_set(True)
    bpy.context.view_layer.objects.active=blade
    bpy.ops.object.join()
    tri=blade.modifiers.new('Grip Triangles','TRIANGULATE')
    bpy.ops.object.modifier_apply(modifier=tri.name)
    frames=[]
    for k,pt in [('Grip',(0,0,0)),('BladeBase',(0,0,.098)),('BladeTip',(0,0,.462)),('EdgeRef',(.021,0,.098))]:
        o=bpy.data.objects.new(k,None)
        scene.collection.objects.link(o)
        o.empty_display_size=.012
        o.parent=blade
        o.location=pt
        frames.append(o)
    if runtime:
        dec=blade.modifiers.new('Blade QEM','DECIMATE')
        dec.ratio=.055
        dec.use_collapse_triangulate=True
        bpy.ops.object.modifier_apply(modifier=dec.name)
    export(blade.name,[blade]+frames)
    for o in frames:o.name+='_'+side
    blade.parent=rig
    blade.parent_type='BONE'
    blade.parent_bone='mixamorig:'+side+'Hand'
    bpy.context.view_layer.update()
    sign=1 if side=='Left' else -1
    blade.matrix_world=Matrix.Translation((.561*sign,-.273,1.10))@Vector((0,0,1)).rotation_difference(Vector((sign*.46,-.46,-.76))).to_matrix().to_4x4()
d=np.load(out/('work/Runtime.npz' if runtime else 'work/Lilith.npz'))
# İfade verisini yalnız başta tut. Dikişte ortak konum ve ağırlıkları kopyala.
points,faces=d['v'],d['f']
head=(points[:,2]>1.612)&(points[:,1]<.155)
portrait=head[faces].sum(1)>=2
actor=[rig]
for is_head,name in [(False,'Lilith_R08'),(True,'Portrait_R08')]:
    if runtime: name=name.replace('R08','R09')
    keep=portrait==is_head
    used,inv=np.unique(faces[keep].ravel(),return_inverse=True)
    part=dict(v=points[used],f=inv.reshape(-1,3).astype('i'),uv=d['uv'][keep],
              ids=d['ids'][used],ws=d['ws'][used],names=d['names'])
    ob=build(name,part,part['v'])
    actor.append(ob)
    if is_head:
        # Çene hareketi için düşük genlikli, düzenlenebilir ifade.
        ob.shape_key_add(name='Basis')
        speech=ob.shape_key_add(name='Speak')
        pos=part['v'].copy()
        x,y,z=pos.T
        area=np.exp(-.5*((x/.021)**2+((y+.127)/.027)**2+((z-1.648)/.019)**2))
        pos[:,2]-=.007*area*np.clip((1.669-z)/.008,0,1)
        speech.data.foreach_set('co',pos.ravel())
    ob.parent=rig
    ob.matrix_parent_inverse=rig.matrix_world.inverted()
    arm=ob.modifiers.new('Human.rig','ARMATURE')
    arm.object=rig
    ws=part['ws']
    assert np.isfinite(ws).all() and np.allclose(ws.sum(1),1)
    # Ağırlıkları toplamı sabit 1024 adıma yuvarlayarak toplu Blender çağrıları.
    q=np.diff(np.rint(np.cumsum(ws,axis=1)*1024).astype('i'),axis=1,prepend=0)
    vid,slot=np.nonzero(q)
    groups=[ob.vertex_groups.new(name=str(n)) for n in part['names']]
    assert all(g.name in rig.data.bones for g in groups)
    key=part['ids'][vid,slot]*1025+q[vid,slot]
    order=np.argsort(key)
    for block in np.split(order,np.flatnonzero(np.diff(key[order]))+1):
        i,w=divmod(key[block[0]],1025)
        groups[i].add(vid[block].tolist(),w/1024,'REPLACE')
    print('Skin OK',len(ob.data.vertices),len(ob.data.polygons),flush=True)
bpy.ops.object.select_all(action='DESELECT')
bpy.context.view_layer.objects.active=rig
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Lilith.blend'),compress=True)
export('Lilith',actor)
