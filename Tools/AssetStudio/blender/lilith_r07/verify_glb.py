"""GLB dosyasındaki gerçek ilkel veriyi kontrol et. Blender'ın yardımcı kemik nesneleri sayılmaz."""
import sys, struct, json, hashlib
import numpy as np
from pathlib import Path

if not __debug__:
    raise RuntimeError("Doğrulamalar açık olmalı. Python -O kullanmayın.")
repo=Path(__file__).resolve().parents[4]
out=Path(sys.argv[1]).resolve()
if out.is_relative_to(repo):
    raise ValueError("Çıktı depo dışında olmalı")
records={}
for name in ['Lilith','Dagger_Left','Dagger_Right']:
    raw=bytearray((out/(name+'.glb')).read_bytes())
    fixes=0
    n=struct.unpack_from('<I',raw,12)[0]
    d=json.loads(raw[20:20+n])
    def read(i):
        a=d['accessors'][i]
        v=d['bufferViews'][a['bufferView']]
        dims={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4}[a['type']]
        dt=np.dtype({5121:'u1',5123:'<u2',5125:'<u4',5126:'<f4'}[a['componentType']])
        return np.ndarray((a['count'],dims),dt,raw,28+n+v.get('byteOffset',0)+a.get('byteOffset',0),
                          strides=(v.get('byteStride',dims*dt.itemsize),dt.itemsize))
    tri=0
    tiny=0
    bad=0
    zero=0
    weightError=0.
    for m in d['meshes']:
        for p in m['primitives']:
            data=p['attributes']
            points=read(data['POSITION'])
            faces=read(p['indices']).reshape(-1,3)
            tri+=len(faces)
            assert max(faces.ravel())<len(points) and np.isfinite(points).all()
            a,b,c=points[faces].transpose(1,0,2)
            tiny+=int((np.linalg.norm(np.cross(b-a,c-a),axis=1)<2e-12).sum())
            tangents=read(data['TANGENT'])
            if '--repair' in sys.argv:
                # Blender MikkTSpace'in sıfır bıraktığı köşelere yerel UV türevinden
                # teğet ver. Konum, ağırlık, normal ve indeksler değişmez.
                uv=read(data['TEXCOORD_0'])
                norms=read(data['NORMAL'])
                q,r,s=uv[faces].transpose(1,0,2)
                det=(r-q)[:,0]*(s-q)[:,1]-(r-q)[:,1]*(s-q)[:,0]
                for triIndex in np.flatnonzero(det==0):
                    ids=faces[triIndex]
                    candidates=np.roll(ids,1)
                    for i,j,k in zip(candidates,ids,np.roll(ids,-1)):
                        e=uv[j]-uv[k]
                        if np.linalg.norm(e)>1e-7:
                            uv[i]+=np.array([-e[1],e[0]])*(.000004/np.linalg.norm(e))
                            fixes+=1
                            break
                for idx in np.flatnonzero(np.linalg.norm(tangents[:,:3],axis=1)<.5):
                    N=norms[idx]
                    for faceIndex in np.flatnonzero((faces==idx).any(axis=1)):
                        ia,ib,ic=faces[faceIndex]
                        u,v=uv[ib]-uv[ia],uv[ic]-uv[ia]
                        D=u[0]*v[1]-v[0]*u[1]
                        if abs(D)<1e-14:
                            continue
                        T=((points[ib]-points[ia])*v[1]-(points[ic]-points[ia])*u[1])/D
                        T-=N*np.dot(T,N)
                        if np.linalg.norm(T)>1e-8:
                            tangents[idx,:3]=T/np.linalg.norm(T)
                            fixes+=1
                            break
            bad+=int((~np.isfinite(tangents).all(axis=1)|(np.linalg.norm(tangents[:,:3],axis=1)<.5)).sum())
            a,b,c=read(data['TEXCOORD_0'])[faces].transpose(1,0,2)
            zero+=int((((b-a)[:,0]*(c-a)[:,1]-(c-a)[:,0]*(b-a)[:,1])==0).sum())
            if name=='Lilith':
                weights=read(data['WEIGHTS_0'])
                assert np.isfinite(weights).all() and weights.min()>=0 and read(data['JOINTS_0']).max()<len(d['skins'][0]['joints'])
                weightError=max(weightError,float(abs(weights.sum(1)-1).max()))
            assert 'normalTexture' in d['materials'][p['material']]
    if fixes:
        assert not bad and not zero, (name,bad,zero)
        assert (out/'regions.json').is_file() and (out/'Lilith.blend').is_file()
        marker='CH-R09 / Pro / see manifest.json' if '--runtime' in sys.argv else 'RESEARCH ONLY'
        assert any(marker in str(node.get('extras','')) for node in d['nodes'])
        tmp=out/(name+'.glb.tmp')
        tmp.write_bytes(raw)
        tmp.replace(out/(name+'.glb'))
        print('Onarım',name,fixes)
    assert not bad and not zero and weightError<.001, (name,bad,zero,weightError)
    records[name]=dict(triangles=tri,meshes=len(d['meshes']),images=len(d['images']),tiny=tiny,
                       invalidTangents=bad,zeroUV=zero,maxWeightError=weightError,sha256=hashlib.sha256(raw).hexdigest())
    print(name,records[name])
(out/'glb-audit.json').write_text(json.dumps(records,indent=2))
