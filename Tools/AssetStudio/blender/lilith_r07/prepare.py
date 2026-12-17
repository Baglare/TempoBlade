"""CH-R07 · Gözlem uzayında seç, UV'yi koruyarak nötr poza taşı. Python + NumPy/SciPy/Pillow."""
from pathlib import Path
import json, io, sys, struct
import numpy as np
from PIL import Image
from scipy.sparse import coo_matrix, diags
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

if not __debug__:
    raise RuntimeError("Doğrulamalar açık olmalı. Python -O kullanmayın.")
repo=Path(__file__).resolve().parents[4]
src, out=map(Path,sys.argv[1:3])
if out.resolve().is_relative_to(repo) or out.resolve().is_relative_to(src.resolve()):
    raise ValueError("Çıktı depo ve kaynak dışında olmalı")
tex=out/'Textures'
tex.mkdir(exist_ok=True)
d=np.load(out/'glb.npz')
other=np.load(out/'fbx.npz')
v,f,uv=d['v'],d['f'],d['uv']
def centered(p):
    return p-(p.min(0)+p.max(0))*.5
distance=cKDTree(centered(v)).query(centered(other['v']))[0]
assert distance.max()<1e-5 and len(other['f'])==len(f)
stats=dict(maxVertexDelta=float(distance.max()), faces=len(f))
# GLB'nin gömülü normal haritasını JPEG'e dönüştürmeden oku.
raw=next(src.glob('*.glb')).read_bytes()
n=struct.unpack_from('<I',raw,12)[0]
doc=json.loads(raw[20:20+n])
images={}
for im in doc['images']:
    buf=doc['bufferViews'][im['bufferView']]
    off=28+n+buf.get('byteOffset',0)
    images[im['name'].split('_')[-1].split('.')[0]]=Image.open(io.BytesIO(raw[off:off+buf['byteLength']])).convert('RGB')
base=np.asarray(images['basecolor'])
rm=np.asarray(images['rm'])
normal=np.asarray(images['normal'])
assert base.shape==rm.shape==normal.shape
# URP'nin kırmızı metal, alfa pürüzsüzlük paketlemesi ve glTF'nin G/B kanalları.
def maps(name,color,metal,rough,nor,emission=None):
    white=np.full_like(metal,255)
    for suffix,ch in [('BaseColor',color),('Normal',nor),('MRA',np.dstack((metal,white,white,255-rough))),
                      ('ORM',np.dstack((white,rough,metal))),('Emission',emission)]:
        if ch is not None:
            Image.fromarray(np.clip(ch,0,255).astype('uint8')).save(tex/(name+'_'+suffix+'.png'),compress_level=2)
maps('Source',base,rm[:,:,2],rm[:,:,1],normal)
x,y,z=base.astype('f').transpose(2,0,1)
silk=(x>y*1.47)&(z>y*1.37)&(z>x*.53)
skin=(x>117)&(x>z*1.12)&(y>z*.95)
ash=(x>125)&(z>=x*.95)
rough=np.clip(rm[:,:,1],68,189)
rough=np.where(silk,178,np.where(skin,139,np.where(ash,122,rough)))
metal=np.where(silk|skin|ash,0,np.clip(rm[:,:,2]*1.2,22,214))
color=(base.astype('f')-60)*1.12+53
color[ash]=base[ash]*[1.02,1.02,1.09]
color[skin]=base[skin]*[1.08,1.02,1.01]
color[silk]=base[silk]*[1.17,.96,1.06]
maps('Relic',color,metal,rough,normal)
# CH-R06 portre UV’sinin yerleşimi korunur. Göz, ten ve saçta yeni yüzey yanıtı.
def atlas(key):
    return np.asarray(Image.open(repo/'ArtSource/Characters/CH-R06/Textures'/('T_Lilith_'+key+'.png'))).copy()
paint,mask,bump,emit=[atlas(k) for k in ('BaseColor','MRA','Normal','Emission')]
def cell(a,i):
    r,c=divmod(i,4)
    return a[(3-r)*512:(4-r)*512,c*512:(c+1)*512]
row,col=np.mgrid[:512,:512]/511
u=(col-.025)/.95
w=(1-row-.025)/.95
X=abs(u-.5)*160
Z=1620+220*w
def gauss(x,r):
    return np.exp(-(x/r)**2)
def tint(i,colour,t):
    im=cell(paint,i)
    im[:]=np.clip(im*(1-t[:,:,None])+np.array(colour)*t[:,:,None],0,255)
tint(0,(133,65,96),.24*gauss(X-60,10)*gauss(Z-1730,60))
tint(0,(82,29,58),.54*gauss(X-39,19)*gauss(Z-1748-.26*(X-32),6))
tint(0,(173,65,75),.13*gauss(X-36,21)*gauss(Z-1720,10))
tint(0,(126,24,53),.42*gauss(X,19)*gauss(Z-1674,5))
tint(0,(255,196,177),.47*gauss(X,9)*gauss(Z-1669,1.2))
cell(mask,0)[:,:,3]=np.clip(107+57*gauss(X,16)*gauss(Z-1672,5)+25*gauss(X,8)*gauss(Z-1710,12),0,255)
rng=np.random.default_rng(7007)
a=np.arctan2(w-.5,u-.5)
r=np.hypot(w-.5,u-.5)
iris=(.41+.5*gauss(r-.32,.105)+.08*np.sin(93*a+29*r)+.09*np.sin(57*a-7*r)+.16*(.5-w))*(1-.86*gauss(r-.49,.04))
cell(paint,9)[:]=np.clip(iris[:,:,None]*[217,58,247],0,255)
cell(emit,9)[:]=cell(paint,9)*.38
cell(paint,1)[:]=np.clip(143+cell(paint,1)*.43+np.array([1,-4,6])-48*gauss(w-1,.17)[:,:,None],0,255)
cell(bump,1)[:,:,:2]=np.clip(128+(cell(bump,1)[:,:,:2].astype(float)-128)*.48,0,255)
cell(paint,0)[:]=np.clip(cell(paint,0)+rng.normal(0,1.6,(512,512,1)),0,255)
maps('Detail',paint,mask[:,:,0],255-mask[:,:,3],bump,emit)

def lerp(z,*pairs):
    return np.interp(z,*zip(*pairs))

def select(name,keep,warp,minimum=100,mirror=False):
    faces=f[keep]
    ids,ind=np.unique(faces,return_inverse=True)
    g=ind.reshape(-1,3)
    n=len(ids)
    graph=coo_matrix((np.ones(g.size),(g.ravel(),np.roll(g,-1,axis=1).ravel())),shape=(n,n)).tocsr()
    graph=graph+graph.T
    _,label=connected_components(graph,directed=False)
    use=np.bincount(label)[label[g[:,0]]] >= minimum
    if name=='Train':
        # Bel hattına bağlanmayan tekil silah, saç ve topuk kırıntılarını ayıkla.
        use &= np.isin(label[g[:,0]],np.argsort(-np.bincount(label))[:3])
    selected=np.flatnonzero(keep)[use]
    orig,j=np.unique(f[selected],return_inverse=True)
    triangles=j.reshape(-1,3)
    local=v[orig]
    pts=np.stack(warp(*local.T),axis=1)
    # Yalnız kesim kenarlarını düzenle. Dolu alanlar ve UV köşeleri aynen korunur.
    mat=graph[np.searchsorted(ids,orig)][:,np.searchsorted(ids,orig)]
    boundary=(mat==1).sum(axis=1).A1>0
    avg=diags(1/np.maximum(1,mat.sum(axis=1).A1))@mat
    for i in range(5):
        pts[boundary]=(.52*pts+.48*(avg@pts))[boundary]
    cc=uv[selected].copy()
    if mirror:
        triangles=np.vstack((triangles,triangles[:,::-1]+len(orig)))
        cc=np.vstack((cc,cc[:,::-1,:]))
        pts=np.vstack((pts,pts*[-1,1,1]))
    np.savez(out/(name+'.npz'),v=pts*.001,f=triangles,uv=cc)
    stats[name]=dict(sourceFaces=len(selected),resultFaces=len(triangles))
    print(name,len(selected),np.round(pts.min(0)),np.round(pts.max(0)))

# Bu koordinatlar yalnız H2.5 pozuna ait. Birim, kaynak boyunun binde biri.
v=(v*1000-[11,-120,0])@np.array([[.8660254,-.5,0],[.5,.8660254,0],[0,0,1]])
x,y,z=v[f].mean(1).T
def foot(x,y,z):
    cx=lerp(z,(0,-45),(110,-48),(260,-59),(335,-67),(450,-77),(510,-76))
    cy=lerp(z,(0,-100),(110,-100),(260,-79),(335,-96),(430,-92),(510,-77))
    h=lerp(z,(0,0),(115,183),(335,532),(482,790),(520,850))
    width=lerp(z,(0,2.12),(260,2.16),(330,2.04),(450,2.28),(510,2.33))
    return ((x-cx)*width+lerp(h,(0,-205),(530,-155),(820,-126)),
            (y-cy)*width+lerp(h,(0,-25),(150,-7),(530,-36),(820,-15)),h)
inboot=(x<-15)&(x>-121)&(y<-39)&(z<480)&(x<-27+.05*(350-z).clip(0,200))
select('Boot',inboot&(y<(-44-.22*(z-390).clip(0,95)))&(x<-32),foot,800,True)
def torso(x,y,z):
    h=lerp(z,(539,918),(643,1067),(702,1215),(766,1372),(840,1534),(866,1607))
    return ((x+lerp(z,(550,7),(650,10),(750,5),(855,7)))*1.85,
            (y+lerp(z,(550,31),(640,48),(700,55),(760,40),(860,10)))*1.91-14,h)
tx,ty,tz=torso(x,y,z)
vest=(z>557)&(z<852)&(abs(tx)<lerp(z,(550,222),(620,201),(685,132),(740,146),(790,151),(851,90)))&(ty<lerp(z,(550,158),(670,122),(742,96),(850,46)))
vest &= ((z>641)|(abs(tx)>102)|(ty>-119))&((z<783)|(ty<12)|(abs(tx)<87))
select('Cuirass',vest,torso,430)
def trail(x,y,z):
    t=np.clip((620-z)/450,0,1)
    join=np.clip((z-346)/174,0,1)
    return ((x+10-38*t)*(1.73-.91*join),(y+45)*(1.19-.81*join)+120*t,1030+(z-520)*1.93)
cape=(z<520)&(z>51)&(y>lerp(z,(50,76),(250,42),(420,57),(520,68),(615,32))-np.maximum(0,abs(x)-98)*.66)
cape &= ~((x>24)&(x<125)&(y<lerp(z,(60,230),(320,138),(440,79),(560,48))))
cape &= ~((abs(x)>145)&(y<43)&(z>470))&~((x>197)&(y<-18)&(z>313))
cape &= (x>-236)&(y>62)&((x<213)|(y>99))&~((x>37)&(x<139)&(y<150)&(z<372))
select('Train',cape,trail,520)
def mane(x,y,z):
    t=np.clip((850-z)/330,0,1)
    return ((x-64*t)*1.02,(y-83*t)*.81+80,1640+(z-850)*1.84)
hair=(z>493)&(z<902)&(y>lerp(z,(493,178),(580,111),(630,60),(680,32),(735,37),(820,24),(902,18)))
hair &= ~((z<636)&(y<185)&(x<77))
select('Mane',hair,mane,2000)
(out/'regions.json').write_text(json.dumps(stats,indent=2))
