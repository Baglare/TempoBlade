"""Blender 5.3 · CH-R07. Yerel araştırma çalışması. Düzenleme birimi mm, teslim birimi m."""
import bpy, bmesh, sys, json, math
from pathlib import Path
from math import pi, sin, cos, exp
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
import numpy as np

if not __debug__:
    raise RuntimeError("Doğrulamalar açık olmalı. Python -O kullanmayın.")
repo=Path(__file__).resolve().parents[4]
args=sys.argv[sys.argv.index('--')+1:]
out=Path(args[0]).resolve()
assert not out.is_relative_to(repo) and (out/'regions.json').exists()
bpy.ops.wm.open_mainfile(filepath=str(repo/'ArtSource/Characters/CH-R06/Lilith.blend'),load_ui=False)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene['rights']='CH-R07 / Tripo H2.5 / RESEARCH ONLY / Commercial license unverified'
rig=bpy.data.objects['Human.rig']
rig.animation_data_clear()
for bone in rig.pose.bones:
    bone.matrix_basis.identity()
for ob in list(scene.objects):
    if ob==rig or ob.name.startswith(('01 ','02 ','04 ','05 ','11 ','15 ','Dagger_')) or ob.type=='EMPTY':
        continue
    bpy.data.objects.remove(ob,do_unlink=True)
bpy.context.view_layer.update()


def shader(name,atlas):
    mat=bpy.data.materials.new(name)
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    link=mat.node_tree.links.new
    bs=nodes.get('Principled BSDF')
    def node(kind,x,y):
        n=nodes.new(kind)
        n.location=(x,y)
        return n
    def sample(channel,y,srgb=False):
        img=bpy.data.images.load(str(out/'Textures'/(atlas+'_'+channel+'.png')),check_existing=True)
        if not srgb:
            img.colorspace_settings.name='Non-Color'
        n=node('ShaderNodeTexImage',-840,y)
        n.image=img
        return n.outputs[0]
    link(sample('BaseColor',540,True),bs.inputs['Base Color'])
    sep=node('ShaderNodeSeparateColor',-460,220)
    link(sample('ORM',220),sep.inputs[0])
    link(sep.outputs[1],bs.inputs['Roughness'])
    link(sep.outputs[2],bs.inputs['Metallic'])
    nm=node('ShaderNodeNormalMap',-470,-100)
    nm.inputs['Strength'].default_value=.64
    link(sample('Normal',-110),nm.inputs['Color'])
    link(nm.outputs['Normal'],bs.inputs['Normal'])
    if atlas=='Detail':
        link(sample('Emission',-440,True),bs.inputs['Emission Color'])
        bs.inputs['Emission Strength'].default_value=.6
    if name=='R07_Skin':
        bs.inputs['Subsurface Weight'].default_value=.082
        bs.inputs['Subsurface Scale'].default_value=.0034
    if name=='R07_Silk':
        bs.inputs['Anisotropic'].default_value=.38
        bs.inputs['Coat Weight'].default_value=.09
    return mat


detail=shader('R07_Detail','Detail')
skin=shader('R07_Skin','Detail')
silk=shader('R07_Silk','Detail')
relic=shader('R07_Relic','Relic')
for ob in scene.objects:
    for slot in ob.material_slots:
        slot.material={'R06_Surface':detail,'R06_Visage':skin,'R06_Silk':silk}[slot.name]


def restrict(ob,condition):
    bm=bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if condition(*(v.co*1000))],context='VERTS')
    bm.to_mesh(ob.data)
    bm.free()


def smooth(ob,levels=1):
    mod=ob.modifiers.new('Sculpt finish','SUBSURF')
    mod.levels=mod.render_levels=levels
    bpy.context.view_layer.objects.active=ob
    if ob.data.shape_keys:
        bpy.ops.object.modifier_move_to_index(modifier=mod.name,index=0)
        return
    bpy.ops.object.modifier_apply(modifier=mod.name)


face=next(o for o in scene.objects if o.name.startswith('01 '))
# Sadece boyun, yüz, omuz başları. Göğüs ve bel H2.5'ten gelir.
restrict(face,lambda x,y,z:z<1390 or (abs(x)<143 and z<1460) or (abs(x)<126 and y<-58 and z<1515))
def bell(x,s):
    return exp(-(x/s)**2)
for key in face.data.shape_keys.key_blocks:
    for p in key.data:
        x,y,z=p.co*1000
        a=abs(x)
        if y>-56 or z<1610:
            continue
        lip=bell(z-1673,11)*bell(x,23)
        malar=bell(a-39,21)*bell(z-1714,17)
        chin=bell(z-1643,31)
        upper=bell(z-1704,7)*bell(x,13)
        # Dolgun alt dudak, daha dar burun ucu, çene ve elmacık geçişi.
        p.co=Vector((x*(1-.071*chin-.088*upper),
                     y-2.7*malar-3.4*lip-1.7*upper+1.35*chin,
                     z+lip*(.005*x*x+.033*x)-1.2*chin))*.001
face.data.shape_keys.key_blocks['Smirk'].value=.21
smooth(face)
for ob in list(scene.objects):
    if ob.name.startswith(('04 ','05 ')):
        for v in ob.data.vertices:
            x,y,z=v.co*1000
            v.co.y+=.001*bell(z-1795,47)*bell(x,70)*7
            v.co.z+=.001*bell(z-1830,25)*5
        smooth(ob,2)
    if ob.name.startswith(('11 ','15 ')):
        if ob.name.startswith('15 '):
            # Boğum ve parmak uçlarına hacim ver. Kavrama elde kalır.
            for v in ob.data.vertices:
                x,y,z=v.co*1000
                if abs(x)>513:
                    v.co.y+=.001*1.8*sin(z*.24+x*.095)
        smooth(ob,1)


def chain(x,*pairs):
    for (a,first),(b,last) in zip(pairs,pairs[1:]):
        if x<=b:
            t=max(0,min(1,(x-a)/(b-a)))
            t=t*t*(3-2*t)
            if first==last:
                return {first:1.}
            return {first:1-t,last:t}
    return {pairs[-1][1]:1.}


def spine(x,y,z):
    return chain(z,(1060,'Hips'),(1170,'Spine'),(1280,'Spine1'),(1420,'Spine2'))


def legs(x,y,z):
    side='Left' if x>0 else 'Right'
    return chain(z,(80,side+'Foot'),(167,side+'Leg'),(453,side+'Leg'),(624,side+'UpLeg'))


def train(x,y,z):
    k='CoatB_'+('A' if x>94 else 'C' if x<-94 else 'B')+'_'
    return chain(z,(375,k+'3'),(677,k+'2'),(876,k+'1'),(1018,'Hips'))


def hair(x,y,z):
    return chain(z,(1130,'HairLong_3'),(1340,'HairLong_2'),(1500,'HairLong_1'),(1645,'Head'))


def panel(x,y,z):
    k='SkirtL_'+('A' if x>0 else 'B')+'_'
    return chain(z,(685,k+'2'),(895,k+'1'),(1055,'Hips'))


def mesh(name,coords,faces,uv,mat,fn,clean=False):
    me=bpy.data.meshes.new(name)
    me.from_pydata(coords,[],faces)
    me.update()
    layer=me.uv_layers.new(name='UVMap')
    layer.data.foreach_set('uv',np.ascontiguousarray(uv,dtype='f').ravel())
    me.materials.append(mat)
    ob=bpy.data.objects.new(name,me)
    scene.collection.objects.link(ob)
    ob.parent=rig
    bm=bmesh.new()
    bm.from_mesh(me)
    if clean:
        bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.000004)
        bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    if clean:
        # Ters komşuluğa sahip kirli H2.5 bağlantılarını ayır.
        bad=[e for e in bm.edges if not e.is_boundary and not e.is_contiguous]
        if bad:
            bmesh.ops.split_edges(bm,edges=bad)
    for face in bm.faces:
        face.smooth=True
    bm.to_mesh(me)
    bm.free()
    me.update()
    groups={}
    for v in me.vertices:
        w=fn(*(v.co*1000)) if callable(fn) else {fn:1}
        for key,value in w.items():
            if value<=0:
                continue
            if key not in groups:
                bone=key if key in rig.data.bones else 'mixamorig:'+key
                assert bone in rig.data.bones,bone
                groups[key]=ob.vertex_groups.new(name=bone)
            groups[key].add([v.index],value,'REPLACE')
    ob.modifiers.new('Human.rig','ARMATURE').object=rig
    return ob


for name,fn in [('Cuirass',spine),('Boot',legs),('Mane',hair),('Train',train)]:
    data=np.load(out/(name+'.npz'))
    ob=mesh('H25_'+name,data['v'],data['f'],data['uv'],relic,fn,True)
    if name=='Cuirass':
        torso=ob
        # Zırha boyanmış eksik teni çıkar. Dekolteye kumaş içlik gelir.
        restrict(ob,lambda x,y,z:z>1391 and abs(x)<124 and y<-56 and z>1407+.30*abs(x))
    if name=='Mane':
        for v in ob.data.vertices:
            x,y,z=v.co*1000
            v.co.x*=.91
            h=max(0,min(1,(z-1440)/270))
            v.co.y=.061+.73*v.co.y-h*.132
            v.co.x*=1-h*.31
    if name=='Train':
        for v in ob.data.vertices:
            v.co.y*=.82
    if name in ('Train','Cuirass','Boot'):
        # Eski ten ve saç izlerinin kaldığı yüzlere dokuma veya koyu metal UV'si.
        me=ob.data
        me.materials.append(detail)
        pixels=np.empty(2048*2048*4,dtype='f')
        bpy.data.images['Relic_BaseColor.png'].pixels.foreach_get(pixels)
        pixels=pixels.reshape(2048,2048,4)
        layer=me.uv_layers.active.data
        for p in me.polygons:
            a,b=layer[p.loop_start].uv
            r,g,blue,_=pixels[min(2047,int(b*2048)),min(2047,int(a*2048))]
            if name=='Cuirass' and 1.06<p.center.z<1.38 and max(r,g,blue)<.52:
                continue
            if name!='Cuirass' and (g<.32 or name=='Boot'):
                continue
            cell=6 if name=='Train' else 3
            p.material_index=1
            for i in p.loop_indices:
                x,y,z=me.vertices[me.loops[i].vertex_index].co
                layer[i].uv=((cell%4+.5+.69*x+.18*y)/4,(cell//4+.5+.45*(z-.94))/4)
    print('CH-R07',ob.name,len(ob.data.polygons),flush=True)

# Konseptteki keskin yüzey geçişleri için atlas üzerinde kapalı kesitler.
def begin():
    global verts,faces,tex
    verts,faces,tex=[],[],[]


def finish(name,fn,mat=detail):
    ob=mesh(name,verts,faces,tex,mat,fn)
    begin()
    return ob


begin()
def rows_mesh(rows,cell):
    count=len(rows[0])
    start=len(verts)
    def coord(u,v):
        return ((cell%4+.025+.95*u)/4,(cell//4+.025+.95*v)/4)
    for i,row in enumerate(rows):
        verts.extend([tuple(Vector(p)*.001) for p in row])
        if not i:
            continue
        for j in range(count):
            a=start+(i-1)*count+j
            b=start+(i-1)*count+(j+1)%count
            faces.append((a,b,b+count,a+count))
            tex.extend([coord(k/count,h/(len(rows)-1)) for k,h in
                        [(j,i-1),(j+1,i-1),(j+1,i),(j,i)]])
    for i in (0,len(rows)-1):
        ring=[start+i*count+j for j in range(count)]
        faces.append(ring if i else ring[::-1])
        tex.extend([coord(.5+.42*cos(j*2*pi/count),.5+.42*sin(j*2*pi/count)) for j in range(count)])


def curve(ctrl,steps):
    p=np.array(ctrl,dtype=float)
    pad=np.vstack((p[0],p,p[-1]))
    arr=[]
    for j in range(len(p)-1):
        a,b,c,d=pad[j:j+4]
        for t in np.arange(steps)/steps:
            arr.append(b+.5*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a))))
    return np.vstack((arr,p[-1]))


def tube(path,cell,n=10,steps=3,axis=(1,0,0),facet=0):
    p=curve(path,steps)
    axis=Vector(axis)
    rows=[]
    for i,q in enumerate(p):
        tang=Vector(p[min(i+1,len(p)-1),:3]-p[max(0,i-1),:3]).normalized()
        cross=tang.cross(axis).normalized()
        if cross.length<.5:
            cross=tang.orthogonal().normalized()
        axis=cross.cross(tang).normalized()
        row=[]
        for a in np.arange(n)*2*pi/n:
            offset=axis*(cos(a)*max(q[3],.095))+cross*(sin(a)*max(q[-1],.095))
            row.append(Vector(q[:3])+offset*(1+facet*cos(3*a+i*.11)))
        rows.append(row)
    rows_mesh(rows,cell)


def jewel(x,y,z,r):
    for factor,d,cell in [(1,0,4),(.72,-3,7)]:
        tube([(x,y+d,z-r*1.9*factor,.2,.15),(x,y+d,z,r*factor,r*.52),
              (x,y+d,z+r*1.9*factor,.2,.15)],cell,4,1)


for s in [-1,1]:
    # Kavis boyunca bindirmeli keratin halkaları, mor uç ve dikenler.
    arc=curve([(s*x,y,z,r) for x,y,z,r in [(65,-7,1797,27),(107,0,1828,29),(149,36,1819,24),
            (177,54,1788,19),(191,46,1753,14),(212,16,1734,10),(244,-13,1734,4),(259,-14,1744,.12)]],6)
    for j in range(0,len(arc)-1,3):
        a,b,c,d=arc[j:j+4]
        tube([(*q[:3],q[3]*w) for q,w in ((a,.98),(b,1.025),(c,1.085),(d,1.13))],5,14,2,(0,1,0),.055)
        if j<36:
            tube([(*q[:3],q[3]*w) for q,w in ((c,1.04),(.28*c+.72*d,1.175),(d,1.135))],
                 3 if j<21 else 12,14,1,(0,1,0),.052)
    for j in [6,10,14,18,23,27]:
        x,y,z,r=arc[j]
        tube([(x,y,z+r*.7,r*.34),(x+s*3,y+1,z+r*1.16,r*.21),(x-s*4,y+6,z+1.66*r,.15)],5,8)
    tusk=[(s*x,y,z,r) for x,y,z,r in [(147,7,1805,16),(175,-12,1826,15),(182,-7,1858,10),
                                     (166,8,1886,5),(146,16,1905,.12)]]
    tube(tusk,5,15,5)
    tube([(x,y-r,z,r*.087) for x,y,z,r in tusk],12,7)
    # Nerede bittiği görülen tek tek üst kirpik kılları.
    for k in range(10):
        x=33+k*1.68
        z=1745.3-.009*(x-39)**2
        y=-105+.016*(x-30)**2
        tube([(s*x,y,z,.49),(s*(x+2),y-2,z+.6,.34),(s*(x+4+k*.36),y-4,z+2+k*.19,.1)],10,5)
finish('R07_Crown','Head')
# Yüz çevresi ve ense. Gerçek iplik kesitleri, birincil ve ikincil dalga.
rng=np.random.default_rng(782)
for s in [-1,1]:
    for k in range(12):
        q=k/11
        d=rng.uniform(-22,22)
        length=rng.uniform(1060,1290)
        path=[(s*8,4,1859,8,4),(s*(45+38*q),60,1812,21,9),
              (s*(84+24*q),105,1697,24,13),(s*(115+79*q),171+48*q,1530+d,25,12),
              (s*(122+144*q),276+44*q,1420+d,20,10),(s*(83+194*q),309+49*q,1303+d,16,9),
              (s*(68+175*q),306+47*q,length+73,10,5),(s*(104+205*q),342+38*q,length,.12,.1)]
        if k%3==0:
            path=path[:4]+[(s*(165+120*q),258,1428+d,18,8),(s*(193+146*q),246,1310+d,10,5),
                           (s*(161+151*q),215,1262+d,.13,.1)]
        tube(path,1,10,5,facet=.11)
        for h in (-1,1):
            tube([(x+h*r*1.1+s*d*.6,y+w+.34*d,z+3,max(.13,r*.078),max(.11,w*.075))
                  for x,y,z,r,w in path],1,5,5)
    for k in range(5):
        h=k/4
        path=[(s*(6+4*h),-14,1858,3,2),(s*(44+14*h),-53,1811,10,6),
              (s*(74+17*h),-63,1745,9,4),(s*(96+22*h),-51,1665,8,4),
              (s*(106+33*h),-82-39*h,1598,6,3),(s*(74+46*h),-105-29*h,1504+84*h+15*sin(k*5),.18,.11)]
        tube(path,1,8,5,facet=.08)
        for j in (1,):
            tube([(x+s*j*r,y-6*j,z+9*j,max(.1,r*.086)) for x,y,z,r,w in path],1,5,5)
    for k in range(14):
        q=k/13
        L=854+249*q+63*cos(k*1.7+2*s)
        drift=24*cos(k*2+3*s)
        path=[(s*(6+41*q),3,1858-12*q,5,3),(s*(8+72*q),91,1770,19,10),
              (s*(16+142*q),178+drift,1621,26,14),(s*(12+172*q),249+drift,1480+drift,29,19),
              (s*(-28+229*q),320+drift,1350+drift,26,14),(s*(32+169*q)+38,354+drift,1217+drift,23,12),
              (s*(24+185*q)-23,335+drift,L+68,14,7),(s*(-37+261*q)-33,305+drift,L,.16,.1)]
        tube(path,1,12,5,facet=.094)
        tube([(x+r*1.07,y+w+8,z+drift,max(.09,r*.047)) for x,y,z,r,w in path],1,5,5)
    for k in range(4):
        h=k/3
        path=[(s*3,-71,1846,5,4),(s*(12+h*13),-93,1843+13*h,9,6),
              (s*(26+11*h),-110,1818+7*h,9,5),(s*(38+16*h),-121,1788+6*h,6,3),
              (s*(50+19*h),-117,1755+15*h,3,2),(s*(47+31*h),-114,1709+36*h,.15,.1)]
        tube(path,1,9,5,facet=.1)
        tube([(x-s*9,y-3,z+2,max(.11,r*.056)) for x,y,z,r,w in path],1,5,4)
finish('R07_Filaments',hair,silk)

# İç astar, dik yaka, katmanlı yan plakalar ve göğüslük üstündeki metal nervürler.
def shell(profile,cell,n=48):
    rows_mesh([[(rx*sin(a),cy-ry*cos(a),z+dz*cos(2*a)) for a in np.arange(n)*2*pi/n]
               for z,rx,ry,cy,dz in profile],cell)
shell([(900,165,98,0,0),(970,179,122,-4,0),(1070,159,108,-12,-20),
       (1170,108,77,-9,0),(1250,95,74,-12,0),(1350,126,88,-16,0),
       (1410,147,112,-25,0),(1470,145,97,-21,-13),(1510,117,67,-15,-16)],2)
shell([(935,180,117,0,0),(966,219,165,-9,0),(1001,220,168,-9,-8),
       (1035,202,162,-12,-15),(1051,177,152,-9,-14)],5)
shell([(1487,112,89,-9,-8),(1520,94,79,-11,-22),(1567,65,61,-11,0),
       (1618,57,57,-10,2),(1632,61,58,-10,0)],5)
for z,rx,ry in [(1628,62,59),(1575,66,64),(1056,198,163),(1024,209,167)]:
    tube([(rx*sin(a),-11-ry*cos(a),z-(41 if z<1200 else 6)*cos(a)**6,2.7)
          for a in np.linspace(0,2*pi,53)],4,8,1)
tree=BVHTree.FromPolygons([v.co*1000 for v in torso.data.vertices],[p.vertices[:] for p in torso.data.polygons])
def trace(x,z,fallback):
    hit=tree.ray_cast(Vector((x,-390,z)),Vector((0,1,0)))[0]
    return min(hit.y-2,-76) if hit else fallback
for s in (-1,1):
    for path in [[(0,1013,-160),(60,1080,-144),(124,1137,-100),(140,1145,-69)],
                 [(0,1066,-153),(57,1119,-115),(81,1204,-73),(125,1272,-62)],
                 [(0,1094,-140),(21,1179,-99),(23,1257,-91),(0,1335,-143)],
                 [(0,1348,-146),(41,1395,-147),(93,1435,-118),(128,1470,-72),(116,1514,-70)],
                 [(0,1343,-137),(62,1295,-119),(104,1283,-76),(141,1311,-47)]]:
        p=[(s*x,trace(s*x,z,y),z,r) for (x,z,y),r in zip(curve(path,7),np.linspace(3,1.2,7*(len(path)-1)+1))]
        tube(p,4,7,1)
    tube([(s*120,-93,1434,22,6),(s*133,-83,1481,18,6),(s*122,-53,1537,15,5),
          (s*110,8,1558,14,5),(s*95,64,1524,16,5),(s*86,81,1439,22,7)],5,10,4)
    for j in range(3):
        path=[(s*41,-161,1036-j*19,2,2),(s*116,-136,1063-j*33,18,10),
              (s*197,-78,1047-j*39,25,12),(s*229,10,989-j*63,18,9),(s*242,52,944-j*67,1,1)]
        tube(path,3,10,4,(0,0,1))
        tube([(x,y-7,z+w*.84,2.2) for x,y,z,w,r in path],4,7,4)
    for j in range(3):
        points=[(s*8,-126,1092+35*j,1,1),(s*67,-123+j*8,1103+42*j,11,5),
                (s*113,-71+j*9,1156+37*j,9,5),(s*114,6,1190+34*j,.25,.25)]
        tube(points,5,8,4,(0,0,1))
        tube([(x,y-3,z+w*.96,1.6) for x,y,z,w,d in points],4,7)
    tube([(s*5,-144,1376,3),(s*56,-147,1416,8),(s*108,-104,1447,8),(s*129,-63,1495,4)],3,10,5)
    tube([(0,-108,1509,1.9),(s*58,-99,1521,2.7),(s*114,-66,1544,2)],4,8)
    jewel(s*101,-154,1040,12)
jewel(0,-182,1021,28)
jewel(0,-154,1339,12)
jewel(0,-83,1577,13)
finish('R07_Armour',spine)

def drape(rows):
    rows_mesh([row+[(x,y+3,z) for x,y,z in row[::-1]] for row in rows],6)
    for k in (0,-1):
        tube([(*row[k],1.7) for row in rows],12,6,1)
for s in (-1,1):
    for j in range(2):
        rows=[]
        for t in np.linspace(0,1,29):
            row=[]
            for w in np.linspace(-1,1,13):
                a=.94+j*.45+.44*t+w*(.37-.366*t**3)+.13*sin(t*6+j)
                x=s*(208+173*t+24*sin(7*t+j)+12*cos(w*6))*sin(a)
                y=-171*cos(a)+134*t*t+21*sin(7*t+3*w)+60*j*t
                z=1012-t*(615+j*230)+39*w+22*sin(7*t+w)
                row.append((x,y,z))
            rows.append(row)
        drape(rows)
finish('R07_SplitSilk',panel)
# H2.5 arka panellerinin kesim hattından kalçaya uzanan kıvrımlı üst kat.
for k in range(7):
    q=(k-3)/3
    rows=[]
    for t in np.linspace(0,1,32):
        row=[]
        for u in np.linspace(-1,1,11):
            a=q*1.13+.29*u*(1-.99*t**3)+.13*sin(7*t+q*4)
            x=(201+265*t+13*sin(6*u))*sin(a)+51*t*sin(8*t+k)
            y=(157+300*t+14*sin(6*u+7*t))*cos(a)+130*t*t
            z=1027-(755-278*abs(q)+85*cos(7*q))*t+25*u+14*cos(a*4+t*3)
            row.append((x,y,z))
        rows.append(row)
    drape(rows)
finish('R07_Mantle',train)
rows=[]
for t in np.linspace(0,1,28):
    rows.append([(u*88*(1-.996*t**3)+26*sin(t*5),-179-43*t+13*cos(9*u+4*t)+18*sin(8*t),
                  1020-568*t+42*abs(u)*(1-t)) for u in np.linspace(-1,1,17)])
drape(rows)
finish('R07_Brocade',lambda x,y,z:chain(z,(560,'TabardF_3'),(747,'TabardF_2'),(906,'TabardF_1'),(1050,'Hips')))
for s in (-1,1):
    for z,x,y,w,d in [(538,155,-39,65,79),(748,137,-25,79,98),(176,196,-11,53,72)]:
        tube([(s*(x+w*sin(a)),y-d*cos(a),z-19*cos(2*a),2.8) for a in np.linspace(0,2*pi,36)],4,8,1)
        if z==748:
            continue
        for h in (-1,1):
            p=[(s*x+h*w,y-18,z+68,1),(s*x+h*w*.72,y-d*.77,z+28,11),
               (s*x+h*13,y-d-5,z-11,9),(s*x,y-d-6,z-65,.3)]
            tube(p,3,7,3)
            tube([(a+h*b*.84,c-6,e,2.3) for a,c,e,b in p],4,6,3)
        jewel(s*x,y-d-9,z-7,11)
finish('R07_Greaves',legs)
# Diz büküldüğünde tarama kesitinin arkasından görünen astar ve aşil köprüsü.
for s in (-1,1):
    tube([(s*x,y,z,w,d) for x,y,z,w,d in [
        (205,-5,69,26,31),(200,-6,132,35,42),(190,-10,218,30,39),
        (181,-11,344,43,52),(165,-21,429,51,56),(155,-37,525,52,62),
        (149,-28,603,56,66),(135,-19,703,70,82),(133,-15,774,78,90)]],5,20,4)
    tube([(s*206,34,1,6,6),(s*206,26,32,10,10),(s*204,20,74,23,25),
          (s*203,10,108,32,30)],5,12,3)
    tube([(s*(132+80*sin(a)),-16-93*cos(a),770+9*cos(2*a),2.1) for a in np.linspace(0,2*pi,37)],4,7,1)
finish('R07_Lining',legs)
# Üst kol astarı ayrı zincirle dirseğe kadar devam eder.
def sleeve(x,y,z):
    side='Left' if x>0 else 'Right'
    return chain(abs(x),(159,side+'Shoulder'),(213,side+'Arm'),(338,side+'Arm'),
                 (420,side+'ForeArm'),(492,side+'ForeArm'),(537,side+'Hand'))
for s in (-1,1):
    tube([(s*x,y,z,w,d) for x,y,z,w,d in [
        (181,-10,1495,36,38),(213,-15,1479,51,49),(258,-8,1432,53,51),
        (296,-10,1384,49,53),(343,-18,1322,32,34),(383,-30,1287,28,30)]],2,18,4)
    for k in range(2):
        tube([(s*(501+6*k),-189-8*k,1173-6*k,34,33),(s*(507+6*k),-196-8*k,1167-6*k,35,34)],4,20,1)
    tube([(s*204,-57,1485,2),(s*234,-63,1457,8),(s*255,-65,1428,5),(s*291,-63,1392,.15)],3,9)
finish('R07_Sleeve',sleeve)

# Silah çerçevelerini ve kavramayı koru. Hasar sözleşmesine dokunma.
def export(path,objects):
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objects:
        ob.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.export_scene.fbx(filepath=str(out/(path+'.fbx')),use_selection=True,add_leaf_bones=False,
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',use_mesh_modifiers=False,bake_anim=False,
        axis_forward='-Z',axis_up='Y',path_mode='STRIP')
    bpy.ops.export_scene.gltf(filepath=str(out/(path+'.glb')),use_selection=True,export_format='GLB',
        export_animations=False,export_tangents=True,export_extras=True)

# Çokgen kapakları köşe UV'leriyle böl. Teğetleri alıcı tahmin etmesin.
for ob in [o for o in scene.objects if o.type=='MESH']:
    bm=bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm,faces=[p for p in bm.faces if len(p.verts)>4])
    bm.to_mesh(ob.data)
    bm.free()
    me=ob.data
    # Subdivision sonrası tekli ağırlıkta kayan nokta yuvarlamasını düzelt.
    for v in me.vertices:
        for g in v.groups:
            if g.weight>1:
                ob.vertex_groups[g.group].add([v.index],1.0,"REPLACE")
    me.validate(verbose=False,clean_customdata=False)
    me.update()
    uv=me.uv_layers.active.data
    me.calc_loop_triangles()
    repair=set()
    for tri in me.loop_triangles:
        a,b,c=[uv[i].uv.copy() for i in tri.loops]
        if abs((b-a).cross(c-a))<1e-10:
            repair.add(tri.polygon_index)
    for index in repair:
        p=me.polygons[index]
        pts=[uv[i].uv.copy() for i in p.loop_indices]
        # Tek renge çöken texellerin çevresinde küçük bir UV yüzeyi.
        center=sum(pts,Vector((0,0)))/len(pts)
        for j,i in enumerate(p.loop_indices):
            angle=j*2*pi/len(pts)
            uv[i].uv=center+Vector((cos(angle),sin(angle)))*.00023
    me.update()
actor=[rig]+[o for o in scene.objects if o.type=='MESH' and not o.name.startswith('Dagger_')]
for side in ['Left','Right']:
    dagger=bpy.data.objects['Dagger_'+side]
    # Hançerin kenar ve uç işaretleri dışarı aktarılan bağımsız dosyada yerel uzaydadır.
    for v in dagger.data.vertices:
        if v.co.z>.111:
            t=(v.co.z-.111)/.347
            v.co.x-=.012*sin(pi*t)
            v.co.y*=1.12
    dagger['rights']=scene['rights']
    old=dagger.matrix_world.copy()
    dagger.parent=None
    dagger.matrix_world=Matrix.Identity(4)
    frames=list(dagger.children)
    for o in frames:
        o.name=o.name.removesuffix('_'+side)
    export(dagger.name,[dagger]+frames)
    for o in frames:
        o.name+='_'+side
    dagger.parent=rig
    dagger.parent_type='BONE'
    dagger.parent_bone='mixamorig:'+side+'Hand'
    bpy.context.view_layer.update()
    dagger.matrix_world=old
rig['rights']=scene['rights']
for o in actor[1:]:
    bad=sum(abs(sum(g.weight for g in v.groups)-1)>.001 or len(v.groups)>4 for v in o.data.vertices)
    print('Weight',o.name,bad,flush=True)
    assert not bad
bpy.ops.object.select_all(action='DESELECT')
bpy.context.view_layer.objects.active=rig
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Lilith.blend'),compress=True)
export('Lilith',actor)
