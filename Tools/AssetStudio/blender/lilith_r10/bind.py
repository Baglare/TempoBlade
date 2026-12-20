"""CH-R08 noktalarını oynatmadan, aynı pozdaki Tripo rig'inden ağırlık al."""
import sys
from pathlib import Path
import numpy as np
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix, diags
from scipy.sparse.csgraph import connected_components

work = Path(sys.argv[-1])/'work'
data = np.load(work/'reduced.npz')
v, f = data['v'], data['f']
ref = np.load(work/'rig.npz')['v']
skin = np.load(work/'skin.npz')
names = list(skin['names'])
# İki FBX'in merkezleri arasındaki sabit fark.
d, idx = cKDTree(ref).query(v + [0, .000306, 0], k=6)
coef = 1 / (d*d + .000001)
w = np.einsum('ij,ijk->ik', coef / coef.sum(1, keepdims=True), skin['weights'][idx])
adj = coo_matrix((np.ones(f.size), (f.ravel(), f[:, [1,2,0]].ravel())), shape=(len(v),)*2).tocsr()
adj = adj + adj.T
avg = diags(1/np.maximum(adj.sum(1).A1, 1)) @ adj

def island(mask, seed):
    ids = np.flatnonzero(mask)
    _, labels = connected_components(adj[ids][:,ids], directed=False)
    k = np.linalg.norm(v[ids]-seed, axis=1).argmin()
    keep = np.zeros(len(v), bool)
    keep[ids[labels == labels[k]]] = True
    return keep

def rigid(mask, joint):
    w[mask] = 0
    w[mask, names.index('mixamorig:'+joint)] = 1
    print(joint, mask.sum())

x,y,z = v.T
# Silah ve eldiven tek parça hareket etsin. Bacaklardan kopuk kumaşı ayağa bağlama.
right = island((z<.65)&(y<-.11)&(x>-.023), (.02,-.15,.51))
left = island((z<.65)&(y>.135)&(x>.013), (.066,.18,.51))
hair = island((z<.80)&(x<.014), (-.07,0,.69))
legs = island((z<.43)&(x>.052), (.14,-.025,.28)) | island((z<.43)&(x<.106), (-.03,.04,.22))
rigid((z<.488)&~(legs|right|left|hair), 'Hips')
rigid(hair | (z>.835), 'Head')
rigid(right & (z<.509), 'RightHand')
rigid(left & (z<.535), 'LeftHand')
# Sol dirseğin arkasına değen saç, baş maskesine kolu da katabiliyor.
# Eldivenin bağlı bileşenini izle. Yalnız ağırlıkları değiştir.
sleeve = island((z<.735) &
                (y>np.interp(z,[.44,.51,.63,.735],[.16,.147,.1,.083])) &
                (x>np.interp(z,[.42,.49,.58,.735],[.08,.034,-.001,-.008])),
                (.025,.128,.642))
assert 9000 < sleeve.sum() < 11000
rigid(sleeve & (z>=.54) & (z<.642), 'LeftForeArm')
rigid(sleeve & (z>=.642), 'LeftArm')
for _ in range(8):
    w += .58*(avg @ w-w)
w[sleeve, names.index('mixamorig:Head')] = 0
ids = np.argsort(-w, axis=1)[:,:4]
ws = np.take_along_axis(w, ids, axis=1)
ws /= ws.sum(1, keepdims=True)
assert np.isfinite(ws).all() and 300000 < len(f) < 500000
assert not (ids[sleeve,0] == names.index('mixamorig:Head')).any()
np.savez(work/'bind.npz', ids=ids, weights=ws, names=names)
