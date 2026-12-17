"""Lilith · CH-R05. Proje kökünden Blender arka plan kipinde çalışır. Ölçüler mm."""
from pathlib import Path
from math import sin, cos, pi, sqrt, exp, asin, radians
import sys
import bpy
import bmesh
from mathutils import Vector as V
import numpy as np

root = Path(__file__).resolve().parents[4]
out = root / "ArtSource/Characters/CH-R05"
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

# Yüz profili, çene altından tepeye. +Y arka, -Y ön.
profile=spline([(1631,5,-91,9),(1635,19,-84,26),(1645,31,-69,46),
                (1661,48,-52,66),(1680,60,-46,75),(1704,71,-45,79),
                (1724,77,-42,84),(1744,78,-39,88),(1763,79,-38,92),
                (1795,80,-33,97),(1825,75,-29,88),(1849,58,-26,70),
                (1866,30,-26,40),(1870,5,-26,8)],4)
def shape(x,z):
    u=abs(x)
    cheek=5*gauss(u-40,21)*gauss(z-1714,17)
    orbit=-7*gauss(u-34,23)*gauss(z-1742,13)+3.7*gauss(u-29,24)*gauss(z-1759,10)
    nose=gauss(u,8.2)*(11*gauss(z-1726,25)+13.5*gauss(z-1706,8.4))
    wing=5.8*gauss(u-8,5)*gauss(z-1701,5.3)
    lips=5.6*gauss(u,22)*gauss(z-1681,13)+2*gauss(u,13)*gauss(z-1651,8)
    return cheek+orbit+nose+wing+lips

def front(x,z):
    _,w,y,d=[np.interp(z,*np.array(profile)[:,[0,k]].T) for k in range(4)]
    c=sqrt(max(0,1-(x/w)**2))
    return y-d*c**.74-shape(x,z)*c

part('01 · Çene, burun ve elmacık')
rows=[]
for z,w,y,d in profile:
    row=[]
    for j in range(56):
        a=((j+28)%56-28)*pi/28
        # Buruna sık, enseye seyrek kesit.
        a=a*(.43+.57*abs(a)/pi)
        x=w*sin(a)
        c=cos(a)
        row.append((x,front(x,z) if c>=0 else y-d*c,z))
    rows.append(row)
surface(rows,SK,uv=lambda i,j:(j/56,(profile[i][0]-1631)/239))
# Üst ve alt dudak, açık ağız çizgisi, burun kanatları.
part('02 · İfade')
for top in (1,-1):
    rows=[]
    for k in range(6):
        v=k/5
        row=[]
        for t in np.linspace(-1,1,19):
            x=t*24
            b=max(.01,1-t*t)
            z=1678.2+.5*t*t+top*b*(.64+v*(4.8+1.7*gauss(abs(x)-6,4) if top>0 else 7.2))
            row.append((x,front(x,z)--.48-b*(2.45*(1-v)+2.8*sin(pi*v)),z))
        rows.append(row)
    surface(rows,LI,H,False)
tube([(t*24,front(t*24,1678+.5*t*t)-1.9,1678+.5*t*t,.2+1.65*(1-t*t)) for t in np.linspace(-1,1,11)],IN,H,6,1)
for s,side,_ in sides:
    tube([(s*x,front(x,z)+.36,z,r) for x,z,r in [(4.8,1698,.18),(7,1699,.86),(10,1700,.82),(12,1699,.18)]],BR,H,5)
    # Mimik çizgisi gözün iç köşesinden dışa doğru yükselir.
    def eyept(t,v,offset=0):
        x=14+t*41
        b=max(.001,sin(pi*t))**.78
        z=1736.2+6.2*t+b*(6.05*v if v>=0 else 5.45*v)
        return (s*x,front(x,z)-.65-b*(6.6-4.7*v*v)-offset,z)
    def lens(x,z,off):
        t=(x-14)/41
        dz=z-1736.2-6.2*t
        return eyept(t,dz/((6.05 if dz>=0 else 5.45)*sin(pi*t)**.78),off)
    surface([[eyept(t,v) for t in np.linspace(.001,.999,16)] for v in np.linspace(-1,1,7)],EY,H,False)
    for radius,col,off in [(8.6,IN,.41),(7.76,IR,.76),(3.45,IN,1.05)]:
        rings=[]
        for r in (.03,.53,1):
            rings.append([lens(31.5+r*radius*cos(a),1739.75+r*radius*sin(a)*.71,off+.22*(1-r*r)) for a in np.arange(16)*pi/8])
        surface(rings,col,H,True,False,lambda i,j:(.5+.49*[.03,.53,1][i]*cos(j*pi/8),.5+.49*[.03,.53,1][i]*sin(j*pi/8)))
    for x,z,sz in [(31-s*2.3,1742,1.21),(31+s*3,1738,.56)]:
        gem(lens(x,z,1.54),sz,sz,.6,PE)
    for v in (-1,1):
        lid=[]
        for t in np.linspace(0,1,16):
            x,y,z=eyept(t,v)
            lid.append((x,y+.65,z+v*.97,.5+sin(pi*t)**.6*(1.7 if v==1 else 1)))
        tube(lid,SK,H,7,1)
        lash=[(*eyept(t,v,1.55),.18+(.48 if v<0 else 2.18)*sin(pi*t*.78)**1.3) for t in np.linspace(.01,1,18)]
        if v>0: lash.extend([(s*61,-106,1746,1.48),(s*67,-102,1751,.12)])
        tube(lash,IN,H,6,1)
    for t in [.63,.74,.84,.92]:
        x,y,z=eyept(t,1,1)
        tube([(x,y,z,.85),(x+s*3,y-2,z+1,.57),(x+s*5,y-3,z+5,.13)],IN,H,4)
    for zoff,col,width in [(0,BR,2.9),(-.9,IN,1.45)]:
        tube([(s*x,front(x,z)-.7,z+zoff,r*width,r*1.25) for x,z,r in [(12,1753,.31),(20,1755,.91),(38,1761,.87),(48,1761,.61),(60,1756,.06)]],col,H,6,2,(0,0,1))
    tube([(s*x,front(x,z)-.45,z,r,.53) for x,z,r in [(37,1734,2),(39,1731,2.4),(40,1727,1.53),(42,1711,.88),(43,1695,.12)]],MA,H,5,3,(1,0,0))
    # Kulak kepçesi ve dış kenarı.
    part('03 · Kulak ve küpeler')
    tube(mirror(s,[(67,-34,1695,10,8),(78,-34,1703,15,10),(87,-32,1716,15,7),(101,-23,1732,6,4),(107,-18,1741,.3,.3)]),SK,H,8,2,(0,0,1))
    tube(mirror(s,[(78,-43,1699,1),(79,-45,1716,3),(86,-41,1726,2.7),(101,-29,1734,.4)]),SK)
    gem((s*83,-44,1693),3.6,6,3,ME)
    line(mirror(s,[(83,-45,1690),(86,-51,1679),(86,-54,1672)]),.95)
    star(s*86,-54,1650,10,24)
    part('02 · İfade')


part('04 · Obsidyen taç')
for s,side,_ in sides:
    horn=mirror(s,[(61,-54,1795,25),(91,-37,1834,25),(133,-22,1847,22),
                   (178,-18,1828,20),(210,-22,1796,17),(216,-37,1762,13),
                   (194,-67,1733,8),(172,-101,1728,4),(164,-133,1738,.16)])
    tube(horn,OB,H,9,5,detail=lambda t,a:1+.054*cos(4*a)+.048*cos(t*2*pi*14))
    curve=spline(horn,5)
    for k in range(2,33,3):
        tube([(*p[:3],p[3]*factor) for p,factor in zip(curve[k-1:k+2],[.94,1.185,.99])],ST,H,7,1)
    for x,y,z,size in [(125,-22,1857,26),(153,-20,1851,29),(186,-16,1833,78),(209,-22,1801,37)]:
        tube(mirror(s,[(x,y,z-8,.19*size+3),(x+size*.08,y+6,z+size*.32,.1*size+2),
                 (x-size*.25,y+4,z+size*.76,.05*size+1),(x-size*.63,y,z+size,.15)]),OB,H,7)
    line(mirror(s,[(98,-51,1851),(137,-40,1859),(171,-35,1842),(205,-34,1812),(226,-43,1773)]),.86,MA)
part('05 · Saç kökleri')
loft([(1696,0,19,68,64),(1760,0,0,90,90),(1827,0,-11,94,98),
      (1870,0,-20,61,74),(1884,0,-22,9,12)],HA,H,20,2)
def hair(p):
    return chain(p.z,[(1240,'HairLong_3'),(1420,'HairLong_2'),(1570,'HairLong_1'),(1700,H)])
def lock(pts,bone=H,ax=(1,0,0),n=9):
    tube(pts,HA,bone,n,2,ax,detail=lambda t,a:1+.059*cos(a*5+sin(t*5)))
for s,side,_ in sides:
    part('06 · Perçem '+side)
    lock(mirror(s,[(4,-49,1872,10,6),(15,-98,1872,21,13),(27,-128,1847,25,12),
                   (54,-141,1800,23,11),(81,-137,1768,19,9),(117,-120,1743,11,5),
                   (150,-103,1729,5,3),(170,-86,1736,.25,.2)]))
    lock(mirror(s,[(10,-56,1877,11,6),(34,-105,1852,22,12),(57,-123,1814,17,10),
                   (83,-120,1783,16,8),(119,-99,1757,9,4),(164,-54,1754,.3,.2)]))
    lock(mirror(s,[(16,-102,1869,3,2),(24,-141,1833,4,3),(47,-145,1785,3,2),
                   (59,-138,1731,1.6,1),(74,-122,1689,.14,.14)]))
    lock(mirror(s,[(9,-92,1862,5,4),(32,-130,1812,9,5),(69,-143,1760,6,3),
                   (106,-147,1738,4,2),(129,-159,1713,.3,.2)]))
    lock(mirror(s,[(30,-40,1863,14,9),(69,-80,1826,20,15),(81,-83,1785,19,14),(94,-76,1754,11,8),
                   (72,-90,1711,7,4),(64,-102,1662,3,2),(77,-109,1640,.18,.16)]))
    lock(mirror(s,[(41,-48,1851,14,11),(81,16,1818,25,19),(98,8,1758,23,14),
                   (112,-29,1689,21,12),(120,-87,1613,18,9),(105,-149,1541,14,7),
                   (122,-165,1481,8,5),(113,-192,1448,.17,.16)]),body)
    lock(mirror(s,[(102,32,1757,12,6),(126,-8,1677,10,5),(143,-102,1595,6,4),
                   (128,-144,1535,3,1),(149,-179,1494,.14,.14)]),body)
    part('07 · Sırma '+side)
    for i in range(8):
        f=i/7
        j=sin(i*7+s)
        q=cos(i*5-s)
        y=40+f*99
        x=1-f
        lock(mirror(s,[(8+x*42,-29+f*38,1864,26,18),(24+x*54,22+f*48,1832,33,21),
                       (15+x*79,34+f*67,1742,34,23),(19+x*100+15*q,46+98*f+16*j,1635,33,20),
                       (32+x*131+31*j,y+40+18*q,1530+q*27,31,16),(28+x*172+34*j,y+75,1412+41*q,25,13),
                       (25+x*158-18*q,y+96+26*j,1277+81*q,20,11),
                       (35+x*151+j*31,y+104,1158+114*q,11,6),
                       (20+x*193-54*j,y+132+24*q,1060+117*q,.26,.2)]),hair,n=8)
    for i in range(3):
        b=52*i
        lock(mirror(s,[(48,36,1823,8,5),(97,51,1756,11,8),(144,57,1664-b,11,5),
                       (185,101,1594-b*2,8,4),(226,135,1540-b*2,4,2),(268,153,1553-b*2,.15,.15)]),hair,n=6)


part('08 · Boyun ve göğüs kafesi')
loft([(1460,0,-8,80,73),(1522,0,-9,126,74),(1561,0,-12,94,69),
      (1600,0,-15,47,51),(1650,0,-13,47,55),(1690,0,-16,54,60)],SK)
def bust(p,a):
    z=p.z
    p.y-=max(0,cos(a))**.5*gauss(z-1409,73)*(52*gauss(abs(p.x)-72,60)+8)
    return p
loft([(1296,0,-9,117,93),(1365,0,-5,154,111),(1412,0,-8,168,116),
      (1470,0,-10,159,92),(1514,0,-9,160,81),(1545,0,-8,151,64),
      (1561,0,-8,122,60),(1578,0,-13,66,54)],SK,body,24,2,bust)
part('09 · Korse ve yaka')
loft([(922,0,0,144,103),(997,0,0,188,122),(1060,0,0,178,114),
      (1176,0,-6,122,88),(1263,0,-7,126,94),(1321,0,-9,148,110),
      (1376,0,-7,170,121),(1414,0,-10,176,122),(1466,0,-12,172,106)],SU,body,32,2,bust)
loft([(1452,0,-17,171,115),(1497,0,-14,172,108),(1530,0,-13,164,98),
      (1573,0,-12,92,75),(1604,0,-14,55,57),(1628,0,-12,55,61)],OB,body,24,2)
for z,w,d in [(1626,56,61),(1596,66,61),(1555,131,90),(1528,166,100)]:
    loop((0,-13,z),w,d,lambda t:-5*max(0,cos(t))**5,ME,body,1.9)
for s,side,_ in sides:
    # Dikişler gövde kesitini izler.
    for a in [.23,.82,1.38]:
        seam=[]
        for z,w,d,y in [(1060,178,114,0),(1176,122,88,-6),(1263,126,94,-7),(1321,148,110,-9),
                        (1376,170,121,-7),(1414,176,122,-10),(1466,172,106,-12)]:
            seam.append(bust(V((s*(w+2)*sin(a),y-(d+3)*cos(a),z)),a))
        line(seam,1.5,ME,body)
    tube(mirror(s,[(0,-128,1468,3,2),(36,-141,1465,7,3),(87,-133,1464,5,3),
                   (143,-103,1465,4,2),(170,-47,1465,3,3)]),ME,body,6,3,(0,0,1))
    line(mirror(s,[(1,-149,1375),(56,-141,1340),(111,-91,1329),(158,-36,1362)]),3,ST,body)
    for i in range(3):
        z=1109+i*59
        tube(mirror(s,[(12,-108,z-22,2,2),(73,-93,z+2,15,5),(112,-65,z+25,20,6),(134,-9,z+32,10,6)]),
             ST,body,6,2,(0,0,1))
    line(mirror(s,[(0,-137,1465),(61,-144,1467),(124,-91,1495),(149,-60,1530),
                   (106,-79,1552),(49,-68,1584)]),2.8,ME,body)
    line(mirror(s,[(0,-137,1465),(27,-124,1507),(44,-111,1540),(38,-70,1580)]),2,ME,body)
star(0,-124,1502,22,49,body)
star(0,-145,1352,15,38,body)
part('10 · Çift kemer')
for z,w,d in [(1084,173,117),(1055,191,129)]:
    loft([(z-16,0,0,w,d),(z-11,0,0,w+5,d+4),(z+12,0,0,w,d),(z+16,0,0,w-6,d-5)],ST,'Hips',20,1)
    loop((0,0,z+8),w+2,d+1,lambda t:-12*cos(2*t),ME,'Hips',3)
star(0,-156,1055,51,82,'Hips')
for s,side,tail in sides:
    def leg(p):
        return chain(p.z,[(60,side+'Foot'),(110,side+'Leg'),(477,side+'Leg'),(592,side+'UpLeg'),
                          (954,side+'UpLeg'),(1050,'Hips')])
    part('11 · Uyluk '+side)
    loft([(566,s*151,-33,58,67),(649,s*144,-24,63,74),(766,s*135,-20,76,87),
          (899,s*116,-8,95,105),(954,s*99,0,96,104),(981,s*93,0,80,92)],SK,leg,14)
    loft([(861,s*123,-9,98,113),(905,s*115,-4,102,119),(963,s*99,0,111,122),
          (1026,s*92,0,101,114)],SU,leg,14)
    for z,x,w,d,y in [(797,133,88,99,-16),(716,139,81,92,-19)]:
        loft([(z-12,s*x,y,w,d),(z+12,s*x,y,w,d)],OB,leg,14,1)
        loop((s*x,y,z+12),w,d,lambda t:0,ME,leg,1.6)
        gem((s*x,y-d-2,z),13,14,3,ME,leg)
    part('12 · Çizme '+side)
    loft([(48,s*206,-8,48,60),(109,s*202,-11,41,49),(202,s*191,-3,43,55),
          (344,s*175,2,62,79),(413,s*168,-9,60,73),(478,s*160,-26,51,62),
          (525,s*155,-36,57,67),(576,s*152,-37,62,75),(677,s*144,-28,76,88),
          (735,s*139,-20,78,92)],SU,leg,15,2)
    foot=side+'Foot'
    loft([(2,s*205,-182,39,87),(21,s*205,-164,48,109),(44,s*205,-97,48,142),
          (69,s*205,-55,49,102),(98,s*203,-26,42,66),(132,s*201,-14,34,42)],OB,foot,14,2)
    tube([(s*205,18,2,9),(s*205,18,25,12),(s*205,9,61,32)],ST,foot,8,1)
    for z,x,w,d,y in [(724,141,79,94,-20),(529,155,61,72,-37),(162,197,46,54,-8)]:
        loop((s*x,y,z),w,d,lambda t:-13*cos(2*t),ME,leg,3)
        star(s*x,y-d-4,z-16,24,42,leg)
    tube(mirror(s,[(154,-102,510,6,4),(168,-93,433,47,15),(176,-84,340,39,10),
                   (193,-60,201,22,8),(201,-65,132,3,3)]),ST,leg,7,2,(1,0,0))
    line(mirror(s,[(155,-109,510),(168,-108,433),(176,-94,340),(193,-70,201),(201,-67,132)]),2,ME,leg)
    # Ayrılmış katmanlar. Arka üç zincir ve iki yan zincir özgün bağ pozundadır.
    part('13 · Kırık etek '+side)
    for idx in range(4):
        def panel(p):
            key='CoatB_'+tail+'_' if idx>0 else ('SkirtL_A_' if s>0 else 'SkirtL_B_')
            return chain(p.z,[(480,key+('3' if idx>0 else '2')),(715,key+'2'),(922,key+'1'),(1060,'Hips')])
        rows=[]
        for t in np.linspace(0,1,11):
            row=[]
            for f in np.linspace(-1,1,6):
                a=.91+.634*idx+f*(.355-.342*t**2)+.17*t+.07*sin(8*t+idx)
                z=1060-(479+144*idx)*t-54*f*(1-t)+26*abs(f)*t+21*sin(6*t+f)
                r=218+267*t-15*cos(6*t)+12*cos(6*f+2*t)
                row.append((s*r*sin(a),-(144+180*t+8*idx)*cos(a)+140*t*t+13*cos(7*f),z))
            rows.append(row)
        fabric(rows,SU if idx%2==0 else WI,panel)
        for j in [0,-1]:
            line([row[j] for row in rows],2.1,ME if idx%2==0 else MA,panel,4,1)
    for k in range(3):
        tube(mirror(s,[(119,-103,1072-k*44,7,5),(181,-82,1060-k*47,33,13),
                       (218,-42,1027-k*50,29,14),(256,14,984-k*56,2,2)]),ST,'Hips',7,2,(0,0,1))
        line(mirror(s,[(115,-110,1072-k*44),(180,-90,1088-k*47),(218,-53,1053-k*50),(256,14,984-k*56)]),2,ME,'Hips')
part('14 · Duraksama')
def train(p):
    return chain(p.z,[(600,'TabardF_3'),(780,'TabardF_2'),(942,'TabardF_1'),(1060,'Hips')])
rows=[]
for t in np.linspace(0,1,13):
    rows.append([(f*(72+18*sin(t*6))*(1-t**4*.97)+24*sin(5*t),
                  -139-56*t+12*cos(6*f+t*5),1045-498*t+54*abs(f)*(1-t)) for f in np.linspace(-1,1,9)])
fabric(rows,WI,train)
for j in (0,8):
    line([row[j] for row in rows],2,ME,train,4,1)
star(6,-166,866,34,103,train)


for s,side,_ in sides:
    part('15 · Kol ve eldiven '+side)
    def arm(p):
        return chain(abs(p.x),[(125,'Spine2'),(171,side+'Shoulder'),(242,side+'Arm'),
                 (339,side+'Arm'),(421,side+'ForeArm'),(495,side+'ForeArm'),(534,side+'Hand')])
    tube(mirror(s,[(128,-11,1512,38,34),(166,-12,1514,53,51),(207,-17,1496,59,58),
        (243,-15,1464,52,53),(286,-17,1409,48,50),(330,-22,1365,42,46),(372,-23,1303,35,37)]),SK,arm,14,2,(0,1,0))
    tube(mirror(s,[(268,-14,1433,61),(298,-15,1396,52),(343,-22,1351,48),
        (374,-23,1300,43),(388,-31,1283,42),(406,-55,1264,48),(453,-124,1217,42),
        (508,-193,1169,29),(524,-227,1149,31),(546,-265,1124,36),(565,-295,1095,33),(569,-308,1080,26)]),SU,arm,12,2)
    for (x,y,z,r) in [(267,-15,1430,69),(300,-16,1396,55),(385,-26,1290,46),(514,-207,1162,39)]:
        tube(mirror(s,[(x-10,y+3,z+12,r+3),(x,y,z,r),(x+13,y-5,z-14,r-7)]),ST,arm,9,1)
        tube(mirror(s,[(x-11,y+4,z+13,r+4),(x-8,y+3,z+10,r+4)]),ME,arm,9,1)
    tube(mirror(s,[(380,0,1320,4),(428,-33,1291,32),(470,-112,1237,21),(533,-221,1157,3)]),OB,arm,6,2)
    for i in range(3):
        tube(mirror(s,[(196,-73,1514-i*12,1),(223,-75,1500-i*12,3),(251,-70,1471-i*10,2),
                       (280,-75,1446-i*8,.5)]),MA,arm,5,2)
    hand=side+'Hand'
    for digit in ['Index','Middle','Ring','Pinky','Thumb']:
        bones=[rig.data.bones['mixamorig:'+hand+digit+str(i)] for i in (1,2,3)]
        pts=[b.head_local*1000 for b in bones]+[bones[-1].tail_local*1000]
        for i,amount in enumerate((.05,.26,.53,.86)):
            pts[i]=pts[i].lerp(V((s*550,pts[i].y,1083)),amount)
        pts.insert(0,pts[0].lerp(V((s*549,-267,1120)),.56))
        def finger(v):
            k=min(range(4),key=lambda i:(v-pts[i+1]).length)
            return hand+digit+str(min(k+1,3))
        tube([(*p,r) for p,r in zip(pts,[18,13,10,9,6])],SU,finger,6,2)
    part('16 · Hançer '+side)
    tube(mirror(s,[(591,-220,1065,12),(563,-293,1080,16),(540,-398,1105,11)]),OB,hand,9,1)
    tube(mirror(s,[(491,-377,1170,1),(521,-391,1122,14),(540,-397,1105,27),
                   (560,-399,1078,13),(584,-425,1035,1)]),ME,hand,5,2)
    blade=mirror(s,[(540,-400,1105,16,6),(527,-437,1109,31,10),(531,-531,1100,28,7),
                    (607,-636,1060,16,6),(708,-733,987,.2,.2)])
    tube(blade,ST,hand,4,3,(.69,0,1))
    tube([(x+s*6,y,z,w*.48,d*.73) for x,y,z,w,d in blade],IL,hand,4,3,(.69,0,1))
    gem((s*540,-418,1106),13,24,12,GL,hand)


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
        mat=bpy.data.materials.new('R05_'+nm)
        mat.use_nodes=True
        bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
        bs.inputs['Base Color'].default_value=(.44,.44,.44,1)
        bs.inputs['Roughness'].default_value=.62
        if textured:
            shader(mat,bs,nm)
        mats.append(mat)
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
                layer.data[k].uv=((cell%4+.025+.95*u)/4,(cell//4+.025+.95*v)/4)
        bm=bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(me)
        bm.free()
        for i,w in enumerate(ws):
            if isinstance(w,str): w={w:1}
            for key,val in w.items():
                if val<=0: continue
                key=key if key in rig.data.bones else 'mixamorig:'+key
                assert key in rig.data.bones,key
                g=ob.vertex_groups.get(key) or ob.vertex_groups.new(name=key)
                g.add([i],float(val),'REPLACE')
        mod=ob.modifiers.new('Human.rig','ARMATURE')
        mod.object=rig
    if textured:
        bpy.ops.export_scene.fbx(filepath=str(out/'Lilith.fbx'),object_types={'MESH','ARMATURE'},add_leaf_bones=False,
                                 apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',
                                 bake_anim=False,axis_forward='-Z',axis_up='Y',path_mode='STRIP',use_tspace=False)
    if textured:
        for image in bpy.data.images:
            if image.source=='FILE': image.filepath='//Textures/'+Path(image.filepath).name
    name='Lilith' if textured else 'Sculpt'
    bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')),compress=True,relative_remap=False)
    print('TRI',sum(len(p.vertices)-2 for m in bpy.data.meshes for p in m.polygons))

build()
