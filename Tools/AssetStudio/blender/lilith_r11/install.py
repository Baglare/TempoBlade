"""CH-R10 dokularından yerel Unity paketi oluştur. Kaynakları değiştirme."""
import re, sys, uuid, shutil
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

repo = Path(__file__).resolve().parents[4]
out = Path(sys.argv[1]).resolve()
source = out.parent/'CH-R10/Textures'
target = repo/'Assets/_Project/AstralSlice/Resources/Iliski/LilithR11'
template = repo/'Assets/_Project/Art/Generated/Characters/npc_lilith/Textures'
base = np.asarray(Image.open(source/'Source_BaseColor.png').convert('RGB'))
mra = np.array(Image.open(source/'Source_MRA.png').convert('RGBA'))
assert base.shape[:2] == mra.shape[:2] == (4096,4096)
mask = Image.new('L',(4096,4096))
draw = ImageDraw.Draw(mask)
for tri in np.load(out/'hair.npy'):
    draw.polygon((tri*[4096,-4096]+[0,4096]).astype(int).ravel().tolist(),fill=255)
# Maske ve renk birlikte sınırlasın. Boynuz, ten, metal ve kumaş özgün kalır.
r,g,b = base.astype('f').transpose(2,0,1)
amount = np.asarray(mask.filter(ImageFilter.GaussianBlur(1.2)),dtype='f')/255
amount *= np.clip((g-74)/52,0,1)*np.clip((b-r+20)/24,0,1)
print('hair pixels',int((amount>.25).sum()))
mra[:,:,0] = mra[:,:,0]*(1-.30*amount)
mra[:,:,3] = mra[:,:,3]*(1-.105*amount)
Image.fromarray(mra).save(out/'MRA.png')
if target.exists():
    raise FileExistsError(target)
target.mkdir()
shutil.copy2(out/'Lilith.fbx',target)
for key in ('BaseColor','Normal','MRA'):
    path=target/(key+'.png')
    shutil.copy2(out/'MRA.png' if key=='MRA' else source/('Source_'+key+'.png'),path)
    meta=(template/('T_npc_lilith_main_'+key+'.png.meta')).read_text()
    meta=re.sub(r'(?m)^guid: .+$','guid: '+uuid.uuid4().hex,meta)
    meta=meta.replace('maxTextureSize: 2048','maxTextureSize: 4096')
    meta=meta.replace('textureCompression: 1','textureCompression: 0')
    path.with_suffix('.png.meta').write_text(meta)
