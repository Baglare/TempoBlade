"""İzole R09 laboratuvar çıktılarından çevrimdışı karşılaştırma ve teslim üret."""
from pathlib import Path
import hashlib, sys, json, zipfile, re
import numpy as np
from html import escape

out=Path(sys.argv[1]).resolve()
if not __debug__:
    raise RuntimeError('Paket kontrolleri açık olmalı')
assert out.name=='CH-R09' and not out.is_relative_to(Path(__file__).resolve().parents[4])
def read(name):
    return json.loads((out/name).read_text('utf-8-sig'))
def digest(file):
    with file.open('rb') as stream:
        return hashlib.file_digest(stream,'sha256').hexdigest()
r=read('unity/report.json')
assert r['ok'] and r['completed'] and r['errors']==0 and r['frames']==150
ids=['tripo','r08','p2','r09']
names=['08 · Ham','08 · Düzenlenmiş','09 · Smart Low Poly','09 · Runtime']
modes={'front':'Ön','face':'Yüz','turn':'Üç çeyrek','side':'Profil','back':'Arka','hair':'Saç','armor':'Zırh','hands':'Tutuş','wire':'Tel kafes','clay':'Kil','game':'Oyun','aligned':'Kaynak pozu'}
def fmt(v):
    return f'{v:,.0f}'.replace(',','.')
def ms(v):
    return f'{v:.2f}'.replace('.',',')
rows=[]
for key,label in [('empty','Boş · önce'),*zip(ids,names),('speak','09 · Speak'),('moving','09 · CombatIdle + Speak'),('control','Boş · sonra')]:
    a=r[key+'FrameMs']
    assert len(a)==24
    median,p95=np.percentile(a,[50,95])
    cpu,gpu=[ms(np.median(r[key+k])) if r[key+k] else '—' for k in ('CPU','GPU')]
    rows.append([label,ms(median),ms(p95),cpu,gpu,str(sum(t>1000/60 for t in a))+'/24'])
headers=['Sahne','Ortanca','P95','CPU','GPU','>16,67 ms']
report=(out/'Rapor.md').read_text('utf-8')
table='| '+' | '.join(headers)+' |\n|---|---:|---:|---:|---:|---:|\n'+'\n'.join('| '+' | '.join(row)+' |' for row in rows)
report=report.split('## Ölçüm tablosu')[0].rstrip()+'\n\n## Ölçüm tablosu\n\n'+table+'\n'
(out/'Rapor.md').write_text(report,'utf-8')
html="""<!doctype html><html lang="tr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Lilith · TempoBlade / CH-R09</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#110f17;color:#f3e9e5;font:16px/1.55 system-ui}main{width:min(1520px,94%);margin:auto;padding:42px 0}
header{display:flex;align-items:end;justify-content:space-between;flex-wrap:wrap;border-bottom:1px solid #5b4448;padding-bottom:22px}
h1,h2{font:normal clamp(44px,6vw,86px)/1.1 Georgia;margin:12px 0}h2{font-size:34px;margin-top:52px}
small,b,a{color:#e0b38e}small{letter-spacing:.2em}p{max-width:98ch;color:#c8bed0}
nav{display:flex;gap:6px;flex-wrap:wrap;margin:22px 0}button,select{background:#201d28;color:#eee4f1;border:1px solid #473a4f;border-radius:5px;padding:10px 14px;cursor:pointer}
button.active,button:hover{background:#ebc9ab;color:#201721}figure{margin:0;background:#1c1926;border:1px solid #312a3b;min-width:0}
figcaption{padding:12px}img,video{width:100%;display:block}img{cursor:zoom-in}
.grid{display:grid;grid-template-columns:repeat(4,1fr);gap:10px}.duo{grid-template-columns:1fr 1fr}
video{max-width:960px}table{border-collapse:collapse;width:100%;max-width:1050px;font-variant-numeric:tabular-nums}
td,th{text-align:right;padding:12px;border-bottom:1px solid #413240}td:first-child,th:first-child{text-align:left}tr:nth-child(6),tr:nth-child(8){background:#322638}
dialog{margin:auto;padding:0;border:none;background:#110f17;max-width:98vw}dialog::backdrop{background:#000d}dialog img{max-height:94vh;object-fit:contain;cursor:zoom-out}
@media(max-width:830px){.grid{grid-template-columns:1fr 1fr}td,th{padding:6px;font-size:12px}}
</style><main><header><div><small>TEMPOBLADE　 /　 ASSET STUDIO　 •　 CH–R09</small><h1>Lilith</h1>Karakter incelemesi　 /　 Görsel kabul bekliyor</div>
<div><a href="Rapor.md">Teknik rapor</a>　<a href="manifest.json">Manifest</a>　<a href="license.json">Lisans</a></div></header>
<h2>Dört sürüm</h2><nav>"""
for k,v in modes.items():
    html+=f'<button onclick="view(this,\'{k}\')">{v}</button>'
html+='</nav><p id="hint"></p><div class="grid" id="models">'
for k,n in zip(ids,names):
    html+=f'<figure><figcaption><b>{n}</b><br>{fmt(r["ch_npc_"+k+"Triangles"])} üçgen</figcaption><img data-id="{k}" alt="{n}" src="unity/{k}-front.png"></figure>'
html+='''</div><p>Görsele tıklayarak büyütün. Kil karşılaştırmasında solda P2, sağda bağ öncesi yerel ağ var.</p>
<details><summary>Blender yüzey kontrolü</summary><img style="max-width:960px" src="compare.png"></details>
<h2>Hareket ve tutuş</h2><p>Beş NPC klibinin Generic kaynak iskeletinden Humanoid kaslarına aktarımı. Her bölüm 30 örnek içerir. Video saniyede 20 kare ile oynatılır.</p>
<video controls preload="metadata" poster="unity/frame013.png" src="Lilith-Motion.mp4"></video>
<p>Aynı klip fazında solda Tripo Mixamo, sağda Human.rig. Kamera için omuz ekseni hizalanır.</p>
<nav>'''
for i,k in enumerate(['Idle','Pause','Finish','CombatIdle','Talk']):
    html+=f'<button onclick="rig(this,{i})">{k}</button>'
html+='''</nav><div class="grid duo"><figure><figcaption>Tripo · P2</figcaption><img id="t" src="unity/rig-0.png"></figure>
<figure><figcaption>Human.rig · Yerel</figcaption><img id="h" src="unity/frame013.png"></figure></div>
<h2>Oyun kamerası</h2><img src="unity/r09-combat.png">
<h2>RTX 4060 Laptop · 1080p</h2><p>Unity Editör, gerçek oyun kamerası, 1920 × 1080 hedef doku. Satır başına 8 ısınma ve 24 örnek. Süreler milisaniye cinsinden tüm sahneyi kapsar. CPU ve GPU sütunları ortancayı gösterir. Çizgi ölçüm alınamadığı anlamına gelir.</p><table>'''
for row in [headers]+rows:
    html+='<tr>'+''.join('<td>'+v+'</td>' for v in row)+'</tr>'
html+='</table><p><a href="unity/report.json">Kare verileri ve kontroller</a></p>'
for line in report.split('## Ölçüm tablosu')[0].splitlines():
    if line.startswith('## '): html+='<h2>'+escape(line[3:])+'</h2>'
    elif line and not line.startswith('#'):html+='<p>'+escape(line)+'</p>'
html+='''<dialog onclick="this.close()"><img alt="Büyütülmüş görünüm"></dialog></main>
<script>
function active(b){for(const a of b.parentNode.children)a.classList.toggle('active',a===b)}
function view(b,k){active(b);for(const el of document.querySelectorAll('#models img'))el.src=k==='aligned'?'aligned-'+el.dataset.id+'.png':'unity/'+el.dataset.id+'-'+k+'.png';
document.getElementById('hint').textContent=k==='aligned'?'Bağ öncesi aynı poz, Blender Studio ışığı ve BaseColor. Düzenlenmiş 08 için deformasyon öncesi kaynak ağ ve düzenlenmiş renk, 09 için hançer ayrımı öncesi yerel ağ gösterilir. Bu görünüm PBR ve rig testi içermez.':'Unity Asset Lab. Aynı çekimde kamera ve ışık sabit. Ham ve P2 kaynak pozunda, iki bağlı sürüm iskeletin dinlenme pozunda. Tutuş için kadraj yüksekliği uyarlanır.'}
function rig(b,i){active(b);document.getElementById('t').src='unity/rig-'+i+'.png';document.getElementById('h').src='unity/frame'+String(i*30+13).padStart(3,'0')+'.png'}
for(const el of document.querySelectorAll('main img'))el.onclick=()=>{let d=document.querySelector('dialog');d.querySelector('img').src=el.src;d.showModal()}
document.querySelector('nav button').click();document.querySelectorAll('nav')[1].firstElementChild.click()
</script></html>'''
(out/'index.html').write_text(html,'utf-8')
for url in re.findall('(?:href|src)="([^"]+)"',html):
    if url!='manifest.json':assert (out/url).is_file(),url
for k in ids:
    for m in modes:assert (out/(f'aligned-{k}.png' if m=='aligned' else f'unity/{k}-{m}.png')).is_file()
files=[f for f in out.iterdir() if f.suffix in {'.md','.png','.fbx','.glb','.blend','.html','.mp4','.json'} and f.name not in {'manifest.json','first.json'} and not f.name.startswith('isolation-')]
files+=list((out/'Textures').glob('*.png'))
files+=[f for f in (out/'unity').iterdir() if not f.name.startswith('frame') or int(f.stem[5:])%30==13]
assert all((out/'unity'/f'rig-{i}.png').exists() for i in range(5))
manifest=dict(schema='TempoBlade.CH-R09.1',production=read('production.json'),license=read('license.json'),
    source_hashes={k:v for k,v in read('../CH-R08/manifest.json')['files'].items() if k.startswith('raw/Lilith.')},
    runtime=read('glb-audit.json'),geometry=read('deviation.json'),unity=rows,approved=False,
    files={f.relative_to(out).as_posix():digest(f) for f in files})
for k,v in manifest['source_hashes'].items():assert digest(out.parent/'CH-R08'/k)==v
(out/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),'utf-8')
files.append(out/'manifest.json')
dest=out/'TempoBlade-CH-R09-Lilith.zip'
with zipfile.ZipFile(dest,'w',compression=zipfile.ZIP_STORED) as z:
    for source in manifest['source_hashes']:z.write(out.parent/'CH-R08'/source,source)
    for file in files:z.write(file,file.relative_to(out).as_posix())
with zipfile.ZipFile(dest) as z:
    assert z.testzip() is None and len(z.namelist())==len(files)+len(manifest['source_hashes'])
print(len(files),dest.stat().st_size)
