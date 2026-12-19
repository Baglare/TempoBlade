"""Yerel araştırma teslimini dosya izin listesi ile paketle ve doğrula."""
import json,sys,hashlib,zipfile,re
from pathlib import Path
out=Path(sys.argv[1]).resolve()
assert not out.is_relative_to(Path(__file__).resolve().parents[4])
manifest=json.loads((out/'manifest.json').read_text(encoding='utf-8'))
files=[out/p for p in ('index.html','wire-Lilith.png','wire-mesh.png','Rapor.md','Lilith.blend','Lilith-Motion.mp4','glb-audit.json','regions.json','unity/report.json')]
for stem in ['Lilith','Dagger_Right','Dagger_Left','raw/Lilith']:
    for typ in ['fbx','glb']:files.append(out/(stem+'.'+typ))
files.extend(out/'raw'/p for p in ['BaseColor.jpeg','Normal.png','MetalRough.jpeg'])
files.extend(sorted((out/'Textures').glob('*.png')))
files.extend(sorted((out/'unity').glob('*-*.png')))
names={p.relative_to(out).as_posix() for p in files}
for target in re.findall(r'(?:href|src)="([^"]+)"',(out/'index.html').read_text(encoding='utf-8')):
    assert target.startswith('#') or target=='manifest.json' or target in names,target
assert not manifest['license']['commercial_approved']
def digest(p):
    with p.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
manifest['files']={name:digest(out/name) for name in sorted(names)}
manifest['unity']=json.loads((out/'unity/report.json').read_text(encoding='utf-8-sig'))['schema']
assert all(p.stat().st_size>0 for p in files)
path=out/'manifest.json'
path.write_text(json.dumps(manifest,indent=2,ensure_ascii=False),encoding='utf-8')
archive=out/'TempoBlade-CH-R08-Lilith.zip'
with zipfile.ZipFile(archive,'w',zipfile.ZIP_STORED) as z:
    for p in [path]+files:z.write(p,p.relative_to(out).as_posix())
with zipfile.ZipFile(archive) as z:
    assert z.testzip() is None
    assert len(z.namelist())==len(names)+1
print(archive,archive.stat().st_size,len(files)+1,digest(archive))
