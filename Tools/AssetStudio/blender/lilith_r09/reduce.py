"""CH-R08 kabuğundan UV korumalı, bölgesel ağırlıklı çalışma ağı."""
from pathlib import Path
import bpy, sys, numpy as np
out=Path(sys.argv[-1])
src=np.load(out/'work/mesh.npz')
v,f=src['v'],src['f']
bpy.ops.wm.read_factory_settings(use_empty=True)
m=bpy.data.meshes.new("Kaynak")
m.vertices.add(len(v))
m.vertices.foreach_set('co',v.ravel())
m.loops.add(f.size)
m.loops.foreach_set('vertex_index',f.ravel())
m.polygons.add(len(f))
m.polygons.foreach_set('loop_start',np.arange(0,f.size,3,dtype='i'))
m.update(calc_edges=True)
m.uv_layers.new().data.foreach_set('uv',src['uv'].ravel())
ob=bpy.data.objects.new("Lilith",m)
bpy.context.collection.objects.link(ob)
bpy.context.view_layer.objects.active=ob
# Sıfır ağırlık yüz çekirdeğini korur. Yüz ve el bölgelerinde ayrıntı koru.
x,y,z=v.T
g=ob.vertex_groups.new(name='Reduce')
native='--r10' in sys.argv
face=(z>.824)&(z<.941)&(x>.039)&(abs(y)<.052)
# R10'da geniş el/saç kutularını kilitlemek omuz ve kumaş bütçesini tüketiyor.
regions=[(z>=0,1.),(face,0.)] if native else [
    (z>=0,1.),(z>.81,.72),(face,0.),((abs(y)>.13)&(z>.42)&(z<.55),.56)]
for mask,w in regions:
    g.add(np.flatnonzero(mask).tolist(),w,'REPLACE')
mod=ob.modifiers.new("QEM","DECIMATE")
mod.vertex_group=g.name
mod.vertex_group_factor=3
mod.ratio=.098 if native else .043
mod.use_collapse_triangulate=True
bpy.ops.object.modifier_apply(modifier=mod.name)
m=ob.data
v=np.empty((len(m.vertices),3),'f')
m.vertices.foreach_get('co',v.ravel())
f=np.empty((len(m.polygons),3),'i')
m.loops.foreach_get('vertex_index',f.ravel())
uv=np.empty((len(m.loops),2),'f')
m.uv_layers.active.data.foreach_get('uv',uv.ravel())
print('QEM',len(v),len(f))
np.savez(out/'work/reduced.npz',v=v,f=f,uv=uv.reshape(-1,3,2))
