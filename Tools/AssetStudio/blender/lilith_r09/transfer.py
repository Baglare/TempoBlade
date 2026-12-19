"""UV koruyan yerel türeve omuz geçişleri yumuşatılmış Human.rig bağı aktar."""
import sys
from pathlib import Path
import numpy as np
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix, diags
from PIL import Image

out=Path(sys.argv[1]).resolve()
work=out/'work'
ref=out.parent/'CH-R08'
d=np.load(work/'reduced.npz')
hp=np.load(work/'mesh.npz')
v,f=d['v'],d['f']
p=hp['v']
def local(a):
    s=(a-(p.min(0)+p.max(0))/2)*1.9/np.ptp(p[:,2])
    return np.column_stack((s[:,1],-s[:,0],s[:,2]+.95))
raw=local(v)
posed=np.load(work/'posed.npy')*.001
dist,near=cKDTree(p).query(v,workers=4)
dest=posed[near]
skin=np.load(work/'Lilith.npz')
err,idx=cKDTree(skin['v']).query(dest,workers=4)
# Silah yüzeylerini kaynak ayrımına göre çıkar.
keep=(err[f]<.0001).sum(1)>=2
used,inv=np.unique(f[keep],return_inverse=True)
f=inv.reshape(-1,3).astype('i')
raw=raw[used]
dest=dest[used]
idx=idx[used]
delta=dest-local(p[near[used]])
x,y,z=raw.T
def ramp(u):
    t=np.clip(u,0,1)
    return t*t*(3-2*t)
# Portre ve boynuzlar rijit. Yüz anatomisine yeniden şekil verme uygulanmaz.
h=ramp((z-1.54)/.095)[:,None]
delta=delta*(1-h)+np.array([.007,.029,-.004])*h
a=coo_matrix((np.ones(f.size),(f.ravel(),f[:,[1,2,0]].ravel())),shape=(len(raw),)*2).tocsr()
a=a+a.T
a=diags(1/np.maximum(a.sum(1).A1,1))@a
blend=(.12+.81*np.exp(-((z-1.427)/.125)**2))[:,None]*(1-h)
for i in range(14):
    delta+=(a@delta-delta)*blend
names=skin['names']
w=np.zeros((len(raw),len(names)))
np.add.at(w,(np.arange(len(raw))[:,None],skin['ids'][idx]),skin['ws'][idx])
for i in range(4):
    w+=(a@w-w)*blend*.65
ids=np.argsort(-w,axis=1)[:,:4]
ws=np.take_along_axis(w,ids,1)
ws/=ws.sum(1,keepdims=True)
assert np.isfinite(ws).all()
# Özgün atlası ve ağız çevresinin köşe UV'lerini koru.
uv=d['uv'][keep]
np.savez(work/'Runtime.npz',v=(raw+delta).astype('f'),f=f,uv=uv,ids=ids,ws=ws,names=names)
print('Gövde',len(raw),len(f),'Yakınlık mm',np.percentile(dist*1900,[50,95,99]))
tex=out/'Textures'
tex.mkdir(exist_ok=True)
base=np.array(Image.open(ref/'Textures/Source_BaseColor.png'))
orm=np.array(Image.open(ref/'Textures/Source_ORM.png'))
r,g,b=base.astype('f').transpose(2,0,1)
sat=lambda x: np.clip(x,0,1)
hair=sat((g-90)/65)*sat((b-r+24)/24)
skin=sat((r-b-8)/24)*sat((g-60)/45)
cloth=sat((r-g-12)/30)*sat((b-g+3)/20)
metal=orm[:,:,2].astype('f')
leather=(1-sat(metal/105))*sat((82-g)/52)*(1-cloth)
rough=orm[:,:,1].astype('f')
for mask,floor in [(leather,125),(cloth,162),(skin,135),(hair,140)]:
    if mask is skin: continue  # Referans yüzeyin ten yansımalarını koru.
    rough+=mask*np.maximum(floor-rough,0)
    metal*=1-mask*(.70 if mask is hair else .92)
orm[:,:,1]=rough
orm[:,:,2]=metal
for name,im in [('ORM',orm),('MRA',np.dstack([orm[:,:,2],orm[:,:,0],orm[:,:,0],255-orm[:,:,1]]))]:
    Image.fromarray(im).save(tex/('R09_'+name+'.png'),compress_level=2)
import shutil
for name in ['BaseColor','Normal']:
    shutil.copy2(ref/'Textures'/('Source_'+name+'.png'),tex/('R09_'+name+'.png'))
