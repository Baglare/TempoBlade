"""CH-R08 pozuna özgü kesitlerden bağlı yüzeyleri ayır."""
import sys,json
from pathlib import Path
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
out=Path(sys.argv[1])
work=out/'work'
d=np.load(work/'mesh.npz')
v,f,uv=d['v'],d['f'],d['uv']
v-=((v.min(0)+v.max(0))/2)
v*=1900/np.ptp(v[:,2])
v=np.stack([v[:,1],-v[:,0],v[:,2]+950],1)
x,y,z=v.T
adj=coo_matrix((np.ones(f.size,'f'),(f.ravel(),f[:,[1,2,0]].ravel())),shape=(len(v),)*2).tocsr()
def region(mask,point):
    ids=np.flatnonzero(mask)
    n,l=connected_components(adj[ids][:,ids],directed=False)
    k=np.argmin(((v[ids]-point)**2).sum(1))
    r=np.zeros(len(v),bool)
    r[ids[l==l[k]]]=True
    print(point,r.sum(),v[r].min(0).round(),v[r].max(0).round(),flush=True)
    return r
arms=[region((z<1430)&(x<np.interp(z,[800,960,1220,1430],[-281,-215,-128,-96]))&(y<np.interp(z,[1060,1180],[54,12])),(-200,-80,1230)),
      region((z<1420)&(x>np.interp(z,[850,990,1220,1420],[310,294,196,161]))&(y<np.interp(z,[810,920,1130,1420],[-160,-65,1,16])),(260,-60,1230))]
legs=[region((z<839)&(y<-100),(-50,-270,540)),region((z<839)&(y>-206),(83,56,450))]
hair=region((z<1550)&(y>-28),(0,142,1300))

def ramp(t):
    t=np.clip(t,0,1)
    return t*t*(3-2*t)
def interp(t,pairs):
    return np.interp(t,*zip(*pairs)).astype('f')
def gauss(t,s):
    return np.exp(-.5*(t/s)**2)
# Gövde merkez çizgisi, omuz ve boyun hizası
X=x-interp(z,[(0,0),(900,28),(1100,31),(1390,44),(1540,27),(1660,10),(1740,-6)])
Y=y+interp(z,[(0,148),(920,125),(1120,155),(1310,152),(1450,124),(1550,78),(1650,34),(1800,27)])
Z=interp(z,[(0,0),(610,542),(940,898),(1130,1080),(1430,1414),(1620,1615),(1900,1900)])
X+=np.sign(X)*ramp((abs(X)-77)/80)*gauss(z-1490,104)*24
Y-=gauss(z-1440,140)*ramp((abs(X)-110)/65)*30
# Baş eğimi, göz çevresi, dudak ve burun sırtı
head=ramp((z-1585)/100)
u=x+9
w=z-1719
X+=head*(.135*w-.009*u)
Z-=head*(.135*u+.009*w)
Y+=head*.085*w
Z+=head*.085*(y+65)
face=ramp((-y-96)/30)*gauss(u,70)*head
eye=gauss(abs(u)-34,14)*gauss(w-.14*u,7)
Y+=face*(1.8*eye-2.25*gauss(u-7,5)*gauss(w+25,11)-1.4*gauss(u-11,14)*gauss(w+49,4))
Z+=face*.9*eye*np.tanh((w-.14*u)/2)
# Boynuz uçlarının dışa açılması ve arka saç kütlesinin omuzdan uzaklaşması
X+=np.sign(x)*ramp((abs(x)-120)/90)*ramp((z-1650)/95)*15
Y+=ramp((y+32)/74)*ramp((1590-z)/260)*ramp((z-705)/140)*45
# Kalça çevresinde sürekli bir geçiş ile iki bacağı ayır
shoulders=[]
for i,(a,l,sgn) in enumerate(zip(arms,legs,[-1,1])):
    def line(points): return interp(z,points)
    ax=line([(910,-309),(987,-295),(1250,-178),(1420,-145)]) if not i else line([(927,373),(1000,360),(1250,257),(1420,210)])
    ay=line([(915,-32),(987,-42),(1250,-76),(1420,-105)]) if not i else line([(927,-129),(1000,-117),(1250,-56),(1420,-40)])
    # Omuzun önündeki göğüslüğü kol hareketinden ayır.
    radial=np.hypot((x-ax)*.88,y-ay)
    proximity=ramp((108-radial)/44)*ramp((sgn*(x-35)-86)/58)
    upper=proximity*ramp((z-1320)/45)*ramp((1540-z)/166)
    shoulders.append((a|((proximity>.46)&(z>=1370)&(z<1530)))&~hair)
    t=np.maximum(ramp((1430-z)/90)*a,upper)
    X+=(sgn*line([(880,565),(991,520),(1250,381),(1420,238),(1510,194)])+(x-ax)*.88-X)*t
    Y+=(line([(880,-310),(991,-219),(1250,-22),(1420,-20)])+(y-ay)*.88-Y)*t
    Z+=(line([(860,1062),(991,1154),(1250,1290),(1420,1425),(1530,1526)])+.48*sgn*(x-ax)-.27*(y-ay)-Z)*t
    lx=line([(0,-23),(250,-30),(600,-50),(840,-36)]) if not i else line([(0,48),(200,45),(550,96),(840,119)])
    ly=line([(0,-242),(275,-253),(430,-239),(615,-277),(840,-220)]) if not i else line([(0,165),(205,157),(415,70),(620,-36),(840,-112)])
    t=l*ramp((839-z)/254)
    X+=(sgn*line([(0,205),(100,204),(610,155),(840,136)])+x-lx-X)*t
    Y+=(line([(0,-10),(105,-12),(610,-35),(840,-16)])+y-ly-Y)*t
    Z-=t*i*10
cloth=(z<1040)&~(arms[0]|arms[1]|legs[0]|legs[1]|hair)
X+=cloth*np.sign(X)*ramp((1020-z)/460)*ramp((abs(X)-100)/90)*58
Y+=cloth*ramp((1000-z)/235)*(89-174*ramp((-y-189)/101))
# İki bıçak ayrı ağlar ve bağımsız tutuş eksenleri
cuts=[arms[0]&(z<862),arms[1]&(z<902)]
labels=np.zeros(len(v),'i')
names=[]
weights=np.zeros(len(v),'f')
other=np.zeros(len(v),'i')
def bind(mask,chain):
    prev=-1
    for key,h,width in chain:
        if key not in names:names.append(key)
        k=names.index(key)
        if prev<0:
            labels[mask]=other[mask]=k
            weights[mask]=0
        else:
            t=ramp(.5+(z-h)/width)
            m=mask&(t>0)
            labels[m]=prev
            other[m]=k
            weights[m]=t[m]
        prev=k
def body(name):return 'mixamorig:'+name
bind(z>=0,[(body(k),h,w) for k,h,w in [('Hips',0,1),('Spine',1180,105),('Spine1',1280,90),('Spine2',1390,105),('Neck',1575,65),('Head',1630,44)]])
bind(hair,[('HairLong_3',0,1),('HairLong_2',1280,175),('HairLong_1',1480,160)])
bind(cloth&(y<-240)&(abs(x)<140),[('TabardF_3',0,1),('TabardF_2',610,240),('TabardF_1',880,180),(body('Hips'),1010,77)])
for i,side in enumerate(['Right','Left']):
    b=lambda part:body(side+part)
    bind(legs[i],[(b('Foot'),0,1),(b('Leg'),101,82),(b('UpLeg'),610,172)])
    bind(arms[i],[(b('Hand'),0,1),(b('ForeArm'),995,81),(b('Arm'),1250,140)])
    s=1 if i else -1
    bind(shoulders[i]&(z>=1330),[(b('Arm'),0,1),(b('Shoulder'),1495,62)])
    bind((z>=835)&(z<1020)&(X*s>0)&(abs(X)<194)&(y>-248)&~hair&~arms[i],[(b('UpLeg'),0,1),(body('Hips'),941,148)])
# Sınırdaki ağırlık ve yer değiştirmeleri yalnız komşu yüzeylerde yay
from scipy.sparse import diags
P=np.stack([X,Y,Z],1)
a,b=f[:,0],f[:,1]
edge=np.flatnonzero((labels[a]!=labels[b])|(other[a]!=other[b])|(np.linalg.norm((P[a]-v[a])-(P[b]-v[b]),axis=1)>5))
mask=np.zeros(len(v),bool)
mask[f[edge].ravel()]=True
for _ in range(8): mask|=adj@mask.astype('f')>0
idx=np.flatnonzero(mask)
nbr=np.unique(adj[idx].indices)
mix=adj[idx][:,nbr]
mix=diags(1/np.maximum(mix.sum(1).A1,1))@mix
delta=P-v
for _ in range(48):
    delta[idx]=mix@delta[nbr]
P=delta+v
ids=np.stack([labels,other,labels,labels],1)
ws=np.stack([1-weights,weights,weights*0,weights*0],1)
w=np.zeros((len(nbr),len(names)),'f')
np.add.at(w,(np.arange(len(nbr))[:,None],ids[nbr]),ws[nbr])
row=np.searchsorted(nbr,idx)
for _ in range(54):w[row]=mix@w
ids[idx]=np.argsort(-w[row],axis=1)[:,:4]
ws[idx]=np.take_along_axis(w[row],ids[idx],1)
ws/=ws.sum(1,keepdims=True)
(out/'regions.json').write_text(json.dumps(dict(sourceTriangles=len(f),bodyTriangles=len(f)-sum(int((c[f].sum(1)>=2).sum()) for c in cuts),bones=names),indent=2))
print('ağırlık',len(idx),P.min(0),P.max(0),np.isfinite(ws).all())
weapon=np.zeros(len(f),'i')
for i,c in enumerate(cuts):weapon[c[f].sum(1)>=2]=i+1
for i,key in enumerate(['Lilith','Right','Left']):
    keep=weapon==i
    used,inv=np.unique(f[keep].ravel(),return_inverse=True)
    coords=P[used] if not i else v[used]
    np.savez(work/(key+'.npz'),v=coords/1000,f=inv.astype('i').reshape(-1,3),uv=uv.reshape(-1,3,2)[keep],
             names=names,ids=ids[used],ws=ws[used])
np.save(work/'posed.npy',P)
