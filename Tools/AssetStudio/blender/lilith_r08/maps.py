"""GLB içinden özgün baytları çıkar. URP ve Blender için ayrı kopyalar üret."""
from pathlib import Path
import json, struct, sys
import numpy as np
from PIL import Image

out=Path(sys.argv[1])
tex=out/'Textures'
tex.mkdir(exist_ok=True)
p2='--p2' in sys.argv
raw=(out/('p.glb' if p2 else 'raw/Lilith.glb')).read_bytes()
magic,version,size,n=struct.unpack_from('<4sIII',raw)
assert magic==b'glTF' and version==2 and size==len(raw)
doc=json.loads(raw[20:20+n])
mat=doc['materials'][0]
print(doc.get('extensionsUsed'),mat,doc['images'])
def read(index,name):
    im=doc['images'][doc['textures'][index]['source']]
    view=doc['bufferViews'][im['bufferView']]
    start=28+n+view.get('byteOffset',0)
    blob=raw[start:start+view['byteLength']]
    p=out/('work' if p2 else 'raw')/(name+'.'+im['mimeType'].split('/')[-1])
    if not p.exists():
        p.write_bytes(blob)
    assert p.read_bytes()==blob
    with Image.open(p) as bitmap:
        print(name,bitmap.size)
        return np.array(bitmap.convert('RGB'))

pbr=mat['pbrMetallicRoughness']
base=read(pbr['baseColorTexture']['index'],'BaseColor')
rm=read(pbr['metallicRoughnessTexture']['index'],'MetalRough')
normal=read(mat['normalTexture']['index'],'Normal')
assert base.shape==rm.shape==normal.shape
white=np.full(base.shape[:2],255,'uint8')
def pack(name,color,rough,metal):
    for suffix,data in [('Normal',normal),('BaseColor',color),('ORM',np.dstack([white,rough,metal])),
                        ('MRA',np.dstack([metal,white,white,255-rough]))]:
        Image.fromarray(data).save(tex/(name+'_'+suffix+'.png'),compress_level=2)

rough=rm[:,:,1]
metal=rm[:,:,2]
if p2:
    pack('P2',base,rough,metal)
    sys.exit(0)
pack('Source',base,rough,metal)
r,g,b=base.astype('float32').transpose(2,0,1)
# İpek, ten, saç ve karanlık zırh için yumuşak renk maskeleri.
def sat(v): return np.clip(v,0,1)
silk=sat((r-g-16)/27)*sat((b-g-5)/18)
skin=sat((r-b-8)/17)*sat((g-66)/38)
silver=sat((g-90)/60)*sat((b-r+22)/20)
plate=sat((95-g)/45)*(1-silk)*(1-skin)*(1-silver)
m=metal*(1-.87*np.maximum.reduce([silk,skin,silver]))
m=np.maximum(m,plate*121)
q=rough.astype('float32')
for w,target in [(plate,101),(silk,175),(skin,146),(silver,128)]:
    q+=w*.6*(target-q)
c=base.astype('float32')+silver[:,:,None]*[10,9,11]+silk[:,:,None]*[7,0,3]
pack('R08',np.clip(c,0,255).astype('uint8'),q.astype('uint8'),m.astype('uint8'))
