"""Lilith · CH-R06. Proje kökünden Blender arka plan kipinde çalışır. Ölçüler mm. Geometri yardımcıları CH-R05’ten uyarlanmıştır."""
from pathlib import Path
from math import atan2, sin, cos, pi, sqrt, exp, asin, radians
import sys
import bpy
import bmesh
from mathutils import Vector as V
import numpy as np

root = Path(__file__).resolve().parents[4]
out = root / "ArtSource/Characters/CH-R06"
out.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
with bpy.data.libraries.load(str(root/"ArtSource/Characters/CH/Review/ch_npc_lilith.blend")) as (_, dst):
    dst.objects = ["Human.rig"]
rig = dst.objects[0]
scene = bpy.context.scene
scene.collection.objects.link(rig)
rig.animation_data_clear()
for bone in rig.pose.bones:
    bone.matrix_basis.identity()
bpy.context.preferences.filepaths.save_version = 0
H = 'Head'
L = 'Left'
R = 'Right'
sides = [(1,L,'A'),(-1,R,'C')]
# Birim malzemeler aynı UV atlasının farklı hücrelerini kullanır.
SK, HA, SU, ST, ME, OB, WI, GL, EY, IR, IN, LI, MA, IL, BR, PE = range(16)
parts = {}
def part(name):
    global verts, faces, tex, weights
    verts,faces,tex,weights = parts.setdefault(name, ([],[],[],[]))

def sat(v):
    return max(0,min(1,v))

def mix(a,b,t):
    return a*(1-t)+b*t

def sm(t):
    t=sat(t)
    return t*t*(3-2*t)

def chain(z,keys):
    if z<=keys[0][0]: return keys[0][1]
    for (a,k),(b,j) in zip(keys,keys[1:]):
        if z<=b:
            if k==j: return k
            t=sm((z-a)/(b-a))
            return {k:1-t,j:t}
    return keys[-1][1]

def body(p):
    return chain(p.z,[(1060,'Hips'),(1190,'Spine'),(1330,'Spine1'),(1450,'Spine2'),(1550,'Spine2'),(1620,'Neck'),(1660,H)])

def spline(rows,steps):
    pts=np.array(rows,float)
    seq=[]
    for i in range(len(pts)-1):
        a,b,c,d=pts[[max(i-1,0),i,i+1,min(i+2,len(pts)-1)]]
        for j in range(steps):
            t=j/steps
            seq.append(b+.5*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a))))
    return [*seq,pts[-1]]

def surface(rows,cell,bone=H,closed=True,caps=True,uv=None):
    # UV kesiti kapalı halka üzerinde yalnız döngüde ayrılır.
    n=len(rows[0])
    first=len(verts)
    def poly(ids,uvs):
        faces.append(ids)
        tex.append((cell,uvs))
    for i,row in enumerate(rows):
        for j,p in enumerate(row):
            v=V(p)
            verts.append(v*.001)
            weights.append(bone(v) if callable(bone) else bone)
            if i and (j or closed):
                idx=first+i*n
                low=idx+(j-1)%n
                high=idx+j
                u=(j-1)%n
                def coord(k,m):
                    return uv(k,m) if uv else (m/(n-int(not closed)),k/(len(rows)-1))
                poly([low-n,high-n,high,low],[coord(i-1,u),coord(i-1,u+1),coord(i,u+1),coord(i,u)])
    if closed and caps:
        for i in (0,len(rows)-1):
            poly([first+i*n+j for j in range(n)],[(.5+.46*cos(2*pi*j/n),.5+.46*sin(2*pi*j/n)) for j in range(n)])

def fabric(rows,cell,bone,thickness=3):
    # İki yüz ve çevre dikişi. Yalnız ön ve arka birbirinin UV alanını paylaşır.
    def uv(i,j):
        return j/(len(rows[0])-1),i/(len(rows)-1)
    start=len(verts)
    surface(rows,cell,bone,False,uv=uv)
    n=len(rows[0])
    m=len(rows)
    back=[]
    for i,row in enumerate(rows):
        line=[]
        for j,p in enumerate(row):
            across=V(row[min(j+1,n-1)])-V(row[max(0,j-1)])
            along=V(rows[min(i+1,m-1)][j])-V(rows[max(0,i-1)][j])
            line.append(V(p)+across.cross(along).normalized()*thickness)
        back.append(line)
    surface(back,cell,bone,False,uv=uv)
    ring=[*range(n),*(i*n+n-1 for i in range(1,m)),*range(n*m-2,n*(m-1)-1,-1),*(i*n for i in range(m-2,0,-1))]
    for i,k in enumerate(ring):
        a,b=start+ring[i-1],start+k
        faces.append([a,b,b+m*n,a+m*n])
        tex.append((cell,[(.1,.1),(.18,.1),(.18,.13),(.1,.13)]))

def tube(pts,cell,bone=H,n=8,steps=2,axis=None,detail=None):
    path=spline(pts,steps)
    rows=[]
    last=None
    for i,item in enumerate(path):
        p=V(item[:3])
        t=i/(len(path)-1)
        d=V(path[min(i+1,len(path)-1)][:3]-path[max(i-1,0)][:3]).normalized()
        up=V(axis) if axis else (last if last is not None else d.orthogonal())
        w=(up-d*d.dot(up)).normalized()
        if w.length<.01: w=d.orthogonal().normalized()
        if last is not None and w.dot(last)<0: w=-w
        last=w
        h=d.cross(w)
        a=max(.13,item[3])
        b=max(.13,item[4]) if len(item)>4 else a
        row=[]
        for j in range(n):
            f=2*pi*j/n
            r=detail(t,f) if detail else 1
            row.append(p+float(r)*(float(cos(f)*a)*w+float(sin(f)*b)*h))
        rows.append(row)
    surface(rows,cell,bone)

def line(pts,r,cell=ME,bone=H,n=4,steps=2):
    tube([(*p,r) for p in pts],cell,bone,n,steps)

def gem(center,w,h,depth,cell=GL,bone=H):
    x,y,z=center
    surface([[(x+r*w,y+v,z),(x,y+v,z+r*h),(x-r*w,y+v,z),(x,y+v,z-r*h)]
             for v,r in [(depth,.32),(0,1),(-depth,.38)]],cell,bone)

def star(x,y,z,w,h,bone=H):
    for s in (-1,1):
        tube([(x,y,z+h,1),(x+s*w*.42,y-2,z+h*.34,w*.15),(x+s*w,y,z,1.1),
              (x+s*w*.39,y-2,z-h*.31,w*.19),(x,y,z-h,1)],ME,bone,4,2)
    gem((x,y-2,z),w*.43,h*.55,w*.35,GL,bone)

def loop(c,rx,ry,zoff,cell,bone,r=2,n=18):
    x,y,z=c
    line([(x+rx*sin(t),y-ry*cos(t),z+zoff(t)) for t in np.linspace(0,2*pi,n+1)],r,cell,bone,4,1)

def mirror(s,pts):
    return [(s*x,*q) for x,*q in pts]

def loft(profile,cell,bone=body,n=20,steps=2,shift=None):
    rows=[]
    for z,x,y,w,d in spline(profile,steps):
        row=[]
        for a in np.arange(n)*(2*pi/n):
            p=V((x+w*sin(a),y-d*cos(a),z))
            if shift: p=shift(p,a)
            row.append(p)
        rows.append(row)
    surface(rows,cell,bone)

def gauss(x,w):
    return exp(-(x/w)**2)

import gzip, os
mp=Path(os.environ['APPDATA'])/'Blender Foundation/Blender/5.3/extensions/blender_org/mpfb/data'
source=(mp/'3dobjs/base.obj').read_text().splitlines()
base=np.array([line.split()[1:] for line in source if line.startswith('v ')],float)
polys=[[int(x.split('/')[0])-1 for x in line.split()[1:]] for line in source if line.startswith('f ') and all(int(x.split('/')[0])<=13380 for x in line.split()[1:])]
def morph(name,amount):
    path=mp/'targets'/(name+'.target.gz')
    data=np.loadtxt(gzip.open(path))
    base[data[:,0].astype(int)]+=data[:,1:4]*amount
morph('macrodetails/caucasian-female-young',.72)
morph('macrodetails/asian-female-young',.28)

for side in 'lr':
    for param,val in [('eye-scale-incr',.57),('eye-height2-incr',.26),('eye-corner1-up',.42)]:
        morph('eyes/'+side+'-'+param,val)
for param,val in [('chin/chin-width-decr',.38),('chin/chin-triangle',.28),('mouth/mouth-scale-horiz-decr',.29),
              ('mouth/mouth-angles-up',.14),('nose/nose-width1-decr',.37),('nose/nose-point-width-decr',.36),
              ('nose/nose-nostrils-width-decr',.4),('nose/nose-point-up',.14),('nose/nose-scale-horiz-decr',.26)]:
    morph(param,val)

for side in 'lr': morph('ears/'+side+'-ear-shape-pointed',1.2)

def reshape(raw):
    x,y,z=raw[:13380,[0,2,1]].T*np.array([[100],[-100],[100]])
    def curve(t):
        t=np.clip(t,0,1)
        return t*t*(3-2*t)
    head=curve((z-500)/58)
    eye=np.exp(-((z-652)/24)**2-((np.abs(x)-29)/25)**4)*curve((-y-75)/26)
    ear=curve((np.abs(x)-65)/29)*head*curve((y+92)/33)*curve((z-617)/49)
    lip=np.exp(-((z-597)/28)**2-((x)/32)**4)*curve((-y-90)/25)
    # Çenede daralma, şakakta yukarı kıvrılan göz çizgisi, ince dudak yayı.
    X=x*(1.11-.085*head-.085*head*np.exp(-((z-578)/36)**2)) + np.sign(x)*(
        .20*(np.abs(x)-25)*eye+65*ear+np.maximum(0,np.abs(x)-180)*.15)
    Y=(y+30)*1.06 - 3*eye-1.8*lip-32*ear
    Z=1000+1.12*z + 11*head + ((np.abs(x)-29)*.245-.19*(z-651))*eye + 5*ear +.002*x*x*lip+1.1*np.sign(x)*np.clip(np.abs(x)/18,0,1)*lip
    return np.stack((X,Y,Z),axis=1)

nodes=reshape(base)
def upper(v):
    side=L if v.x>0 else R
    if abs(v.x)<110 or v.z<1390 or v.z>1570: return body(v)
    return chain(abs(v.x),[(110,'Spine2'),(166,side+'Shoulder'),(236,side+'Arm')])
part('01 · Portre ve omuzlar')
lookup={}
for f in polys:
    mid=nodes[f].mean(axis=0)
    x,y,z=mid
    if z<1335 or abs(x)>304 or abs(x)>175 and z<1378: continue
    if z<1400 and abs(x)<165 and y<-60:
        for i in f:
            nodes[i,1]=max(nodes[i,1],-99-.8*(nodes[i,2]-1335))
    for i in f:
        if i not in lookup:
            lookup[i]=len(verts)
            verts.append(V(nodes[i])*.001)
            weights.append(upper(V(nodes[i])))
    faces.append([lookup[i] for i in f])
    # Önden portre projeksiyonu. Vücut aynı paletin işlenmemiş üst kenarını kullanır.
    coords=[(sat(.5+a/160),sat((c-1620)/220)) for a,b,c in nodes[f]] if z>1615 and y<-47 else [(.03+.001*k,.99) for k in range(len(f))]
    tex.append((SK,coords))
# Yüz hedeflerinde kaynak sıra korunur. Kaş ve göz dışı geometri ayrı kalır.
expressions={}
rest=base.copy()
for label,keys in [('Smirk',[('mouth-corner-puller',.58)]), ('Speak',[('mouth-open',.34)]),
                   ('Focus',[('eyebrows-left-down',.42),('eyebrows-right-down',.53),('eye-left-slit',.21),('eye-right-slit',.21)])]:
    base[:]=rest
    for key,val in keys:
        for group,factor in [('caucasian',.72),('asian',.28)]:
            morph('expression/units/'+group+'/'+key,val*factor)
    expressions[label]=(reshape(base)-reshape(rest))[list(lookup)]*.001

part('02 · Bakış')
def fh(x,z):
    # Deriye yaslanan yüz süslemesi. Üçgenin ön yüzündeki derinliği kullan.
    y=0
    for f in face_triangles:
        a,b,c=f
        det=(b.x-a.x)*(c.z-a.z)-(c.x-a.x)*(b.z-a.z)
        if x<min(a.x,b.x,c.x) or x>max(a.x,b.x,c.x): continue
        if abs(det)<1e-6: continue
        u=((x-a.x)*(c.z-a.z)-(c.x-a.x)*(z-a.z))/det
        v=((b.x-a.x)*(z-a.z)-(x-a.x)*(b.z-a.z))/det
        if min(u,v,1-u-v)>=-1e-5: y=min(y,a.y*(1-u-v)+b.y*u+c.y*v)
    return y
face_triangles=[]
for f in polys:
    if nodes[f[0],2]>1400 and nodes[f[0],1]<-6 and nodes[f[0],0]>-10:
        for j in range(2,len(f)): face_triangles.append([V(nodes[k]) for k in [f[0],f[j-1],f[j]]])
for s,side,_ in sides:
    # Kornea, iris ve ışık yakalayan iki küçük yansıma.
    def cap(rad,offset,cell):
        rows=[]
        for r in np.linspace(.08,rad,4):
            row=[]
            for a in np.arange(18)*(pi/9):
                dx,dz=r*cos(a),r*sin(a)
                row.append((s*(30+dx),-105.1+.013*dx*dx+.022*dz*dz+.095*dx-offset,1741.2+dz))
            rows.append(row)
        def circular(i,j):
            r=(.08+(rad-.08)*i/3)/rad*.49
            return (.5+cos(j*pi/9)*r,.5+sin(j*pi/9)*r)
        first=len(verts)
        surface(rows,cell,H,caps=False,uv=circular)
        faces.append([first+j for j in range(18)])
        tex.append((cell,[circular(0,j) for j in range(18)]))
    cap(17,0,EY)
    cap(8.2,.42,IR)
    cap(3.8,.71,IN)
    for dx,dz,r in [(-2.8,1.2,1.43),(2,-3,.69)]:
        gem((s*30+dx,-106.66,1741.2+dz),r,r,.34,PE)
    for path,color in [
        ([(10,1755,1),(18,1757+s,2.2),(32,1762+s*1.8,2.6),(46,1764+s,2.1),(58,1759,.16)],BR),
        ([(14,1738,.19),(22,1743,1.1),(31,1745,1.62),(40,1745.5,2.28),(48,1744,1.6),(55,1748,.1)],IN),
        ([(32,1735,.16),(40,1737,.44),(46,1740,.74),(50,1743,.2)],IN),
        ([(44,1737,.85),(44,1726,.67),(46,1716,.16)],MA)]:
        pts=[]
        for x,z,r in spline(path,3):
            y=fh(x,z)
            if y>-83 or 1737<z<1746 and x<44 and y>-101: y=-104+.018*(x-30)**2+.08*(x-30)
            pts.append((s*x,y-.49,z,r,r*.53))
        tube(pts,color,H,5,1,(0,0,1))
    for k in range(3):
        x=43+2*k
        y=fh(x,1744)
        tube([(s*x,y-1,1744,.87),(s*(x+4),y-3,1746,.48),(s*(x+7),y-3,1750-k,.1)],IN,H,4,1)
    gem((s*75,-22,1703),4,5,3,ME)
    line(mirror(s,[(75,-22,1703),(83,-29,1677),(82,-31,1664)]),1.2,ME)
    star(s*82,-31,1650,10,24)


part('03 · Hilal boynuzlar')
for s,side,_ in sides:
    path=spline(mirror(s,[(66,-25,1802,24),(103,0,1828,27),(132,38,1825,23),(162,64,1790,19),
        (179,59,1750,14),(201,14,1725,10),(229,-4,1725,5),(246,-12,1737,.12)]),4)
    for i in range(0,28,2):
        a,b,c=path[i:i+3]
        tube([(*p[:3],p[3]*r) for p,r in [(a,1.01),(b,1),(c,1.145)]],OB,H,7,1)
        if i<24:
            q=.8*c+.2*b
            tube([(*q[:3],q[3]*1.16),(*c[:3],c[3]*1.18)],ST if i<17 else MA,H,7,1)
    for x,y,z,w,h in [(99,1,1841,12,26),(125,29,1844,10,33),(149,57,1821,14,50),(168,72,1793,9,29),
                      (185,69,1754,7,24),(201,29,1730,6,20)]:
        tube([(s*x,y,z-7,w),(s*(x+4),y+4,z+h*.37,w*.56),(s*(x-4),y,z+h,.17)],OB if h>28 else ST,H,6,2)
    # Birincil yayın önündeki koyu diken yukarı döner.
    tube(mirror(s,[(132,32,1814,13),(163,27,1832,12),(169,16,1860,9),
                   (158,-3,1887,5),(134,-22,1910,.13)]),OB,H,8,3,detail=lambda t,a:1+.078*cos(t*42+a*.22))
    line(mirror(s,[(165,16,1831),(170,6,1858),(157,-9,1886),(137,-21,1907)]),1.35,MA)

part('04 · Orta ayrım')
def hair(p):
    return chain(p.z,[(1120,'HairLong_3'),(1340,'HairLong_2'),(1540,'HairLong_1'),(1660,H)])
def front(p):
    return chain(p.z,[(1390,'HairF_2'),(1540,'HairF_1'),(1670,H)])
def lock(pts,bone=H,ax=(1,0,0),n=7,steps=2):
    tube(pts,HA,bone,n,steps,ax,detail=lambda t,a:1+.072*cos(3*a+t*3)+.038*sin(5*a-4*t))
loft([(1692,0,26,65,54),(1750,0,2,82,88),(1797,0,-8,83,78),(1841,0,-15,65,71),(1868,0,-11,18,34)],HA,H,18,2)
for s,side,_ in sides:
    part('05 · Perçem '+side)
    for k in range(5):
        lock(mirror(s,[(2,-76+27*k,1869-3*(k-2)**2,12,9),(19,-86+28*k,1874-3.6*(k-1.8)**2,20,13),(48,-87+27*k,1858-2*(k-2)**2,21,17),
             (74,-66+28*k,1818-3*k,26,15),(83,-14+25*k,1761,27,17),
             (89,21+28*k,1696,29,16),(87,29+25*k,1630,39,20),(95,68+25*k,1555,18,10),
             (110,105+15*k,1503,.3,.35)]),hair,(0,1,0),5)
    for k in range(3):
        lock(mirror(s,[(2,-76+9*k,1853,6,9),(12+9*k,-96+17*k,1868-3*k+3*s,15,11),
             (26+14*k,-115+13*k,1846-2*k,18,10),(35+14*k+3*s,-121+12*k,1806+s*5,16,9),
             (54+16*k+3*s,-115+11*k,1776,14,7),(85+15*k,-99+9*k,1752,11,6),
             (116+11*k,-82+10*k,1744+3*k+s*7,5,3),(159+7*k,-69+14*k,1746+8*k+9*s,.16,.15)]),H,(1,.5*s,0),7,3)
    lock(mirror(s,[(3,-85,1862,2,2),(16,-113,1866,5,4),(27,-127,1838,4,3),(41,-130,1794,2,1.5),
                   (56,-122,1756,2,1),(62,-112,1708,.18,.12)]))
    lock(mirror(s,[(19,-99,1861,1,1),(44,-115,1847,2,1),(68,-130,1795,2,1),(107,-107,1753,1,.6),
                    (151,-66,1760,.2,.1)]))
    for k in range(2):
        lock(mirror(s,[(70,-49+23*k,1802,11,7),(84,8+28*k,1720,11,8),(87,13+21*k,1668,12,6),
            (103,-43+30*k,1612,12,6),(130,-63+41*k,1573,8,4),(146,-92+47*k,1526,4,2),
            (142,-115+52*k,1490,.18,.15)]),front)
    for k in range(3):
        lock(mirror(s,[(9+7*k,-78,1859,1.3,1),(32+11*k,-124,1840-9*k,2.3,1.7),
            (51+14*k,-127,1789-7*k,2.8,1.3),(74+17*k,-104,1752,1.7,1),
            (87+25*k,-108,1723+7*k,1,.6),(81+27*k,-106,1688+12*k,.12,.12)]),H,(1,0,0),4,2)
    part('06 · Sırt dalgası '+side)
    # Ense altına doğru üç derinlikte genişleyen, farklı uzunlukta S kesitleri.
    for k in (0,1,2,3,4,5,7,8,9):
        a=(k%5)/4
        v=k//5
        f=k*2.47+1.3*s
        Y=85+68*v-52*a
        W=42+7*sin(f)
        tip=913+214*a+49*cos(f)+100*v
        pts=[(12+62*a,40+18*v,1819,W*.47,18),(21+62*a,56+39*v-40*a,1720,W*.76,25),
             (12+86*a,Y-11,1630,W,27),(18+98*a,Y+46,1532,W,32),
             (18+143*a+18*sin(f),Y+83,1412,W*1.2,29),(30+157*a+24*cos(f),Y+106+17*sin(f),1301,W,23),
             (32+172*a+20*sin(f),Y+157+22*cos(f),mix(tip,1290,.64),W*.79,19),
             (28+187*a+25*cos(f),Y+164+32*sin(f),tip+55,14,7),
             (25+169*a+41*cos(f),Y+141+54*sin(f),tip,.35,.25)]
        lock(mirror(s,pts),hair,(1,-.48*s,0),6,2)
        if k in (3,9):
            curl=[(x+23*sin(i*.94+f)+14,y+34*v-15,z+10*cos(i*.9),w*.19,d*.16) for i,(x,y,z,w,d) in enumerate(pts)]
            lock(mirror(s,curl),hair,(1,-.68*s,0),4,2)
lock([(0,-66,1854,2,2),(-8,-85,1881,4,2),(-22,-90,1893,2,1),(-43,-75,1886,.16,.12)])


part('07 · Boğazlık ve göğüslük')
loft([(1484,0,4,99,87),(1522,0,3,82,71),(1556,0,1,58,59),(1609,0,0,56,56),(1618,0,0,59,59)],SU,body,20,2,
     lambda p,a:p+V((0,-6,-13*cos(a)*gauss(p.z-1617,26)+26*(1-abs(cos(a)))*gauss(p.z-1484,18))))
loop((0,-6,1617),59,59,lambda a:-13*cos(a),ME,body,1.6)
star(0,-82,1507,25,42,body)
# Alt kat yeleğin beli üst gövde ile aynı omurga ağırlıklarına sahip.
loft([(930,0,0,181,115),(1006,0,1,194,130),(1060,0,1,184,122),(1137,0,-6,134,93),
      (1185,0,-9,119,88),(1240,0,-8,130,95),(1320,0,-3,161,113),
      (1380,0,-3,169,118),(1420,0,-2,163,115)],SU,body,20)
for s,side,_ in sides:
    strap=[(18,-84,1502,14,6),(63,-75,1517,14,5),(117,-58,1494,16,6),
           (149,-73,1448,14,6),(160,-70,1392,14,6),(151,-66,1343,15,6),(133,-70,1286,21,8)]
    tube(mirror(s,strap),OB,upper,7,2,(0,0,1))
    line(mirror(s,[(16,-91,1509),(57,-81,1527),(123,-66,1512),(162,-81,1449),
                   (174,-70,1385),(153,-67,1323)]),2,ME,upper)
    plate=[(1280,77,-68,38,26),(1299,78,-76,68,51),(1338,79,-79,83,74),(1377,80,-80,83,83),
           (1420,80,-73,74,71),(1452,86,-66,49,49)]
    def edge(p,a):
        p.z+=(15*sin(a)-22*cos(a))*sm((p.z-1370)/72)
        return p
    loft([(z,x*s,y,w,d) for z,x,y,w,d in plate],ST,body,16,2,
         lambda p,a:edge(p,a*s))
    line(mirror(s,[(4,-121,1374),(17,-141,1408),(45,-148,1426),(94,-138,1439),(130,-109,1459),
                   (151,-75,1467)]),3.7,ME,body)
    line(mirror(s,[(15,-129,1379),(45,-151,1404),(89,-153,1419),(126,-133,1434),(154,-85,1455)]),1.4,OB,body)
    line(mirror(s,[(66,-123,1295),(86,-147,1326),(100,-161,1374),(109,-148,1411),(118,-131,1433)]),1.6,OB,body)
    for k in range(3):
        pts=[(6,-120+6*k,1279-k*66,3,2),(63,-132+18*k,1306-47*k,19,6),
             (133-k*10,-95+14*k,1321-48*k,19,8),(160-13*k,-20,1347-51*k,13,4),
             (132-9*k,74,1376-56*k,15,5)]
        tube(mirror(s,pts),ST,body,7,2,(0,0,1))
        line(mirror(s,[(x,y-4,z+w*.82) for x,y,z,w,h in pts]),1.65,ME,body)
    line(mirror(s,[(78,-131,1304),(54,-112,1245),(50,-97,1186),(70,-97,1124),(112,-102,1071)]),3,ST,body)
star(0,-140,1335,29,64,body)
star(0,118,1393,42,66,body)
loft([(1010,0,0,202,140),(1035,0,0,200,142),(1081,0,0,185,131)],OB,'Hips',26,1,
     lambda p,a:p+V((0,0,21-44*abs(cos(a))**8)))
for z in (1011,1080):
    loop((0,0,z+21),201 if z<1020 else 186,141 if z<1020 else 132,lambda a:-44*abs(cos(a))**8,ME,'Hips',3,28)
star(0,-181,1050,44,82,'Hips')

for s,side,tail in sides:
    def leg(p):
        return chain(p.z,[(60,side+'Foot'),(110,side+'Leg'),(477,side+'Leg'),(592,side+'UpLeg'),
                          (954,side+'UpLeg'),(1050,'Hips')])
    part('11 · Uyluk '+side)
    loft([(566,s*151,-33,58,67),(649,s*144,-24,63,74),(766,s*135,-20,76,87),
          (899,s*116,-8,95,105),(954,s*99,0,96,104),(981,s*93,0,80,92)],SK,leg,12,1)
    loft([(861,s*123,-9,98,113),(905,s*115,-4,102,119),(963,s*99,0,111,122),
          (1026,s*92,0,101,114)],SU,leg,12,1,lambda p,a:p+V((0,0,34*cos(a))))

    z=821 if s<0 else 781
    loft([(z-17,s*130,-16,90,103),(z+16,s*130,-16,91,104)],OB,leg,16,1,
         lambda p,a:p+V((0,0,s*13*sin(a))))
    line(mirror(s,[(107,-118,z-15),(107,-119,z+17),(149,-121,z+17),(149,-121,z-15),(107,-118,z-15)]),3,ME,leg,4,1)
    part('12 · Savaş çizmesi '+side)
    loft([(82,s*203,-12,40,57),(144,s*199,-10,39,50),(239,s*186,-3,43,54),
          (344,s*175,2,62,76),(402,s*168,-10,60,71),(478,s*160,-26,50,61),
          (525,s*155,-36,56,66),(576,s*152,-37,61,73),(671,s*144,-28,75,87),
          (738,s*139,-20,80,93)],SU,leg,14,2,lambda p,a:p+V((0,0,15*cos(a)*sm((p.z-600)/120))))
    foot=side+'Foot'
    # Önden sivrilen burun, kavisli taban ve ayrı ökçe.
    tube([(s*205,-235,13,1,4),(s*205,-197,23,33,19),(s*205,-149,31,46,29),
          (s*205,-93,61,42,34),(s*204,-41,98,41,47),(s*203,8,93,42,46),(s*203,39,87,30,32)],OB,foot,12,2,(1,0,0))
    tube([(s*205,24,3,7),(s*205,21,45,11),(s*205,13,77,34)],ST,foot,8,1)
    tube([(s*205,-237,15,2,4),(s*205,-193,34,39,18),(s*205,-148,57,34,9),(s*205,-113,88,1,2)],ST,foot,6,1,(1,0,0))
    for h in (-1,1):
        line([(s*205,-237,17),(s*205+h*39,-186,37),(s*205+h*28,-141,65),(s*205,-113,89)],2,ME,foot,4,1)
    for z,x,y,w,d in [(717,141,-20,80,94),(529,155,-37,61,71),(158,197,-8,45,54)]:
        loop((s*x,y,z),w,d,lambda a:-27*cos(2*a),ME,leg,2.1,16)
        if z>600: continue
        for h in (-1,1):
            plate=[(s*x+h*w*.95,y-d*.22,z+45,2),(s*x+h*w*.81,y-d*.78,z+16,11),
                   (s*x+h*w*.25,y-d-6,z-17,10),(s*x,y-d-8,z-74,1)]
            tube(plate,ST,leg,5,2)
            line([(a+h*r*.67,b-5,c) for a,b,c,r in plate],2.6,ME,leg,4,2)
        gem((s*x,y-d-12,z-11),11,27,6,ME,leg)
    tube(mirror(s,[(154,-102,510,6,4),(168,-93,433,47,15),(176,-84,340,39,10),
                   (193,-60,201,22,8),(201,-65,132,3,3)]),ST,leg,7,2,(1,0,0))
    part('13 · Yırtmaç ve arka kuyruk '+side)
    for idx in range(4):
        def panel(p):
            key='CoatB_'+('B' if idx==3 else tail)+'_' if idx>0 else ('SkirtL_A_' if s>0 else 'SkirtL_B_')
            return chain(p.z,[(480,key+('3' if idx>0 else '2')),(715,key+'2'),(922,key+'1'),(1060,'Hips')])
        rows=[]
        for t in np.linspace(0,1,10):
            row=[]
            for f in np.linspace(-1,1,5):
                a=.83+.64*idx+f*(.43-.41*t**2)+(.48 if idx==0 else .18)*t+.064*sin(8*t+idx)
                z=1027-[487,963,721,790][idx]*t-52*f*(1-t)+26*abs(f)*t+19*sin(6*t+f)
                r=198+[151,145,185,250][idx]*t+14*sin(8*t+idx*4)+14*cos(6*f+2*t)
                row.append((s*r*sin(a),-(147+157*t+6*idx)*cos(a)+98*t*t+11*cos(6*f),z))
            rows.append(row)
        fabric(rows,WI if idx in [1,3] else SU,panel)
        if idx==0: line([row[0] for row in rows],2.5,ME,panel,4,1)
    for k in range(3):
        tube(mirror(s,[(80,-138,1063-33*k,3,4),(156,-118,1058-44*k,31,14),
              (205,-64,1045-45*k,28,13),(231+9*k,14,1000-66*k,3,2)]),ST,'Hips',7,2,(0,0,1))
        line(mirror(s,[(83,-141,1066-33*k),(155,-124,1083-44*k),(206,-70,1072-45*k),
                     (231+9*k,14,1001-66*k)]),2.4,ME,'Hips')
    star(s*102,-153,1052,21,40,'Hips')
part('14 · Mor brokar')
def train(p):
    return chain(p.z,[(600,'TabardF_3'),(780,'TabardF_2'),(942,'TabardF_1'),(1060,'Hips')])
rows=[]
for t in np.linspace(0,1,12):
    rows.append([(f*(87-27*t)*(1-.98*t**3)+13*sin(t*6),
                  -166-29*t+11*cos(8*f+t*4)+9*sin(11*t),1034-544*t+43*abs(f)*(1-t)) for f in np.linspace(-1,1,8)])
fabric(rows,WI,train)
for j in (0,-1): line([row[j] for row in rows],2,MA,train,4,1)


from mathutils import Matrix
sockets={}
for s,side,_ in sides:
    part('15 · Gantelet '+side)
    def arm(p):
        return chain(abs(p.x),[(150,side+'Shoulder'),(236,side+'Arm'),(344,side+'Arm'),
                               (415,side+'ForeArm'),(497,side+'ForeArm'),(532,side+'Hand')])
    tube(mirror(s,[(259,1,1439,59),(302,-5,1381,55),(347,-25,1331,38),(378,-26,1300,36),
        (390,-38,1278,37),(417,-70,1248,45),(462,-139,1207,36),(503,-193,1168,27),(524,-225,1149,28)]),SU,arm,10,2)
    for x,y,z,r in [(271,1,1428,65),(294,-6,1395,59),(514,-207,1162,36)]:
        tube(mirror(s,[(x-10,y+4,z+13,r-3),(x,y,z,r),(x+14,y-5,z-17,r+4)]),OB,arm,8,1)
        tube(mirror(s,[(x-12,y+4,z+16,r-2),(x-8,y+4,z+11,r-1)]),ME,arm,8,1)
    for pts in [[(293,-36,1496,1,1),(302,-50,1445,25,12),(317,-59,1409,39,12),(362,-41,1380,1,2)],
                [(422,9,1332,1,2),(437,-36,1279,36,10),(482,-106,1219,26,8),(534,-213,1153,2,2)]]:
        tube(mirror(s,pts),ST,arm,7,2,(0,0,1))
        line(mirror(s,[(x,y-8,z+w*.6) for x,y,z,w,h in pts]),2.3,ME,arm)
    gem((s*309,-73,1426),12,24,5,GL,arm)
    for branch in [[(184,1521,.2),(204,1500,2),(219,1481,3.1),(232,1453,.2)],
                   [(219,1481,2.5),(225,1494,1.5),(225,1504,.18)],[(217,1486,2.1),(202,1487,1.5),(194,1478,.15)]]:
        mark=[(s*x,fh(x,z)-.65,z,w,.85) for x,z,w in spline(branch,4) if fh(x,z)<-10]
        if len(mark)>2: tube(mark,MA,upper,4,1,(1,0,0))
    hand=side+'Hand'
    def joint(name):
        return rig.data.bones['mixamorig:'+hand+name].head_local*1000
    wrist=joint('')
    v=joint('Middle1')-wrist
    e1=v.normalized()
    across=joint('Index1')-joint('Pinky1')
    normal=v.cross(across).normalized()
    if normal.dot(V((0,0,1058))-wrist)<0: normal=-normal
    e2=(across-e1*e1.dot(across)).normalized()
    z=e2*cos(radians(25))+e1*sin(radians(25))
    x=(e1-z*z.dot(e1)).normalized()
    pivot=wrist+.72*v+24*normal
    frame=Matrix((x,z.cross(x),z)).transposed().to_4x4()
    frame.translation=pivot*.001
    sockets[side]=frame
    def palm(a,b,c):
        return pivot+x*a+normal*b+z*c
    tube([(*wrist,28,26),(*(wrist+.35*v),37,22),(*(wrist+.68*v),44,20),
          (*palm(13,-18,0),41,18),(*palm(25,-12,0),34,12)],SU,hand,10,2,e2)
    # Sabit kapalı el. Parmak köklerine gelen hareket mevcut Hand dönüşünü iki kez uygulamaz.
    for i,c in enumerate((29,10,-9,-27)):
        def finger(a,b):
            return palm(a,b,c)
        tube([(*finger(a,b),r) for a,b,r in [(5,-20,12),(23,-12,11),(22,8,10),(12,19,9)]],SU,hand,6,1,z)
        tube([(*finger(a,b),r) for a,b,r in [(19,12,8.5),(10,18,8.4),(-4,20,8),(-14,14,6),(-16,11,3.4)]],SK,hand,6,1,z)
    tube([(*(wrist+.26*v+e2*20),16),(*palm(-30,2,29),15),(*palm(-24,19,23),12),(*palm(-6,27,15),9)],SU,hand,8,2)
    tube([(*palm(-12,25,18),9),(*palm(2,29,14),9),(*palm(13,26,9),5)],SK,hand,7,2)

for s,side,_ in sides:
    part('Dagger_'+side)
    loft([(-110,0,0,1,1),(-79,0,0,18,15),(-61,0,0,12,11),(0,0,0,14,13),(68,0,0,12,11),
          (84,0,0,21,17),(109,0,0,13,10)],OB,H,9,1)
    line([(14*cos(t),14*sin(t),-64+t*4.55) for t in np.linspace(0,9*pi,25)],1.6,ST,H,3,1)
    for h in (-1,1):
        tube([(0,0,58,4),(h*15,0,78,11),(h*44,0,91,5),(h*57,0,80,1)],ME,H,5,2)
        tube([(h*41,0,91,1),(h*22,0,109,7),(h*14,0,138,9),(h*28,0,182,1)],ST,H,5,1)
        gem((0,h*17,93),10,24,6,GL)
        gem((0,h*13,-76),8,16,4,MA)
    blade=[(111,0,9),(159,-5,20),(222,-7,25),(290,0,22),(352,13,16),(409,33,8),(458,58,.18)]
    loft([(a,b,0,w,1+w*.29) for a,b,w in blade],IL,H,4,2)
    line([(b+w,0,a) for a,b,w in blade],1.5,ME,H,4,2)
    for h in (-1,1):
        tube([(b-w*.36,h*w*.19,a,w*.27,.9) for a,b,w in blade],GL,H,4,2,(1,0,0))
        line([(b+w*.09,h*(1+w*.28),a) for a,b,w in blade[:5]],1.2,PE,H,3,1)


def shader(mat,bs,nm):
    nodes=mat.node_tree.nodes
    link=mat.node_tree.links.new
    def sample(channel,socket,y):
        image=bpy.data.images.load(str(out/'Textures'/('T_Lilith_'+channel+'.png')),check_existing=True)
        if channel not in ('BaseColor','Emission'): image.colorspace_settings.name='Non-Color'
        node=nodes.new('ShaderNodeTexImage')
        node.location=(-1100,y)
        node.image=image
        if socket: link(node.outputs['Color'],bs.inputs[socket])
        return node.outputs['Color']
    sample('BaseColor','Base Color',710)
    sample('Roughness','Roughness',385)
    mask=nodes.new('ShaderNodeSeparateColor')
    mask.location=(-580,20)
    link(sample('MRA',None,55),mask.inputs[0])
    link(mask.outputs[0],bs.inputs['Metallic'])
    normal=nodes.new('ShaderNodeNormalMap')
    normal.location=(-596,-304)
    link(sample('Normal',None,-283),normal.inputs['Color'])
    link(normal.outputs[0],bs.inputs['Normal'])
    sample('Emission','Emission Color',-630)
    bs.inputs['Emission Strength'].default_value=.82
    if nm=='Visage':
        bs.inputs['Subsurface Weight'].default_value=.095
        bs.inputs['Subsurface Scale'].default_value=.006
        bs.inputs['Specular IOR Level'].default_value=.29
    if nm=='Silk':
        bs.inputs['Anisotropic'].default_value=.56
        bs.inputs['Sheen Weight'].default_value=.26
        tangent=nodes.new('ShaderNodeTangent')
        tangent.direction_type='UV_MAP'
        tangent.location=(-570,-637)
        link(tangent.outputs[0],bs.inputs['Tangent'])


def build():
    mats=[]
    textured='--paint' in sys.argv
    for nm in (['Surface','Visage','Silk'] if textured else ['Gray']):
        mat=bpy.data.materials.new('R06_'+nm)
        mat.use_nodes=True
        bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        bs.inputs['Base Color'].default_value=(.44,.44,.44,1)
        bs.inputs['Roughness'].default_value=.62
        if textured:
            shader(mat,bs,nm)
        mats.append(mat)
    def export(filename,objects):
        bpy.ops.object.select_all(action='DESELECT')
        for obj in objects: obj.select_set(True)
        bpy.ops.export_scene.fbx(filepath=str(out/(filename+'.fbx')),use_selection=True,
            add_leaf_bones=False,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',
            use_mesh_modifiers=False,bake_anim=False,axis_forward='-Z',axis_up='Y',path_mode='STRIP')
    actor=[rig]
    for name,(vs,fs,uvs,ws) in parts.items():
        me=bpy.data.meshes.new(name)
        me.from_pydata(vs,[],fs)
        me.update()
        ob=bpy.data.objects.new(name,me)
        scene.collection.objects.link(ob)
        ob.parent=rig
        layer=me.uv_layers.new(name='UVMap')
        used={}
        for poly,(cell,coords) in zip(me.polygons,uvs):
            mode=(1 if cell==SK else 2 if cell==HA else 0) if textured else 0
            if mode not in used:
                used[mode]=len(used)
                me.materials.append(mats[mode])
            poly.material_index=used[mode]
            poly.use_smooth=cell not in [GL,IL,PE]
            for k,(u,v) in zip(poly.loop_indices,coords):
                if cell==SK and not name.startswith('01 '): v=.86+.12*v
                layer.data[k].uv=((cell%4+.025+.95*u)/4,(cell//4+.025+.95*v)/4)
        bm=bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(me)
        bm.free()
        if name.startswith('Dagger_'):
            side=name.split('_')[-1]
            ob.parent=None
            frames=[]
            for label,p in [('Grip',(0,0,0)),('BladeBase',(0,0,.111)),('BladeTip',(.058,0,.458)),('EdgeRef',(.1,0,.111))]:
                frame=bpy.data.objects.new(label,None)
                scene.collection.objects.link(frame)
                frame.location=p
                frame.parent=ob
                frame.empty_display_size=.018
                frames.append(frame)
            if textured: export(name,[ob,*frames])
            for child in frames: child.name=child.name+'_'+side
            ob.parent=rig
            ob.parent_type='BONE'
            ob.parent_bone='mixamorig:'+side+'Hand'
            bpy.context.view_layer.update()
            ob.matrix_world=sockets[side]
            continue
        actor.append(ob)
        for i,w in enumerate(ws):
            if isinstance(w,str): w={w:1}
            for key,val in w.items():
                if val<=0: continue
                key=key if key in rig.data.bones else 'mixamorig:'+key
                assert key in rig.data.bones,key
                g=ob.vertex_groups.get(key) or ob.vertex_groups.new(name=key)
                g.add([i],float(val),'REPLACE')
        if name.startswith('01 '):
            ob.shape_key_add(name='Basis')
            for label,deltas in expressions.items():
                key=ob.shape_key_add(name=label,from_mix=False)
                key.value=0
                for i,d in enumerate(deltas): key.data[i].co+=V(d)
        mod=ob.modifiers.new('Human.rig','ARMATURE')
        mod.object=rig
    if textured:
        export('Lilith',actor)
    if textured:
        for image in bpy.data.images:
            if image.source=='FILE': image.filepath='//Textures/'+Path(image.filepath).name
    name='Lilith' if textured else 'Sculpt'
    bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')),compress=True,relative_remap=False)
    print('BODY',sum(len(p.vertices)-2 for o in actor[1:] for p in o.data.polygons))
    print('TRI',sum(len(p.vertices)-2 for m in bpy.data.meshes for p in m.polygons))

build()
