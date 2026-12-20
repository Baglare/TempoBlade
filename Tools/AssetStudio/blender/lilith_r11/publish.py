"""Gerçek Hub çekimini yerel karşılaştırma paketi haline getir."""
import json, math, shutil, statistics, subprocess, sys, html
import numpy as np
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont

src = Path(sys.argv[1]).resolve()
out = src.parent
d = json.loads((src/'report.json').read_text(encoding='utf-8-sig'))
if not d['ok'] or not d['completed'] or d['errors']:
    raise RuntimeError('Eksik Hub incelemesi')
video=out/'Lilith-Hub.mp4'
same_run=(out/'report.json').exists() and (out/'report.json').read_bytes()==(src/'report.json').read_bytes()
if video.exists() and not same_run:
    raise FileExistsError("Önce önceki çekimin galerisini ve videosunu arşivleyin")
views = ['before','after','side62','side152']+[f'{v}{i}' for v in ('full','back','face','strike') for i in range(3)]
for name in views:
    with Image.open(src/(name+'.png')) as im:
        im.verify()
    shutil.copy2(src/(name+'.png'),out)
for f in ['report.json','isolation.json']:
    shutil.copy2(src/f,out)
# Tek renkli inceleme fonundan ayrılan piksellerin kesişim / birleşim oranı.
def silhouette(name):
    with Image.open(out/(name+'.png')) as im:
        rgb=np.asarray(im.convert('RGB'),dtype=np.int16)
    return np.max(np.abs(rgb-rgb[0,0]),axis=2)>6
overlap={}
for view in ('full','back','strike'):
    masks=[silhouette(view+str(i)) for i in range(3)]
    overlap[view]=[round(100*np.sum(a & b)/np.sum(a | b),2) for a,b in zip(masks,masks[1:])]
(out/'siluet.json').write_text(json.dumps(overlap,indent=2))
labels = ['Eski Lilith','CH-R11 · Otomatik','LOD0','LOD1','LOD2']
rows = []
def fmt(t):
    return f'{t:.2f}'.replace('.',',')
for key,title in zip(['before','auto','lod0','lod1','lod2'],labels):
    t=sorted(d[key+'Ms'])
    gpu=d[key+'Gpu']
    rows.append([title,str(len(t)),fmt(statistics.median(t)),fmt(t[math.ceil(len(t)*.95)-1]),
                 fmt(statistics.median(gpu)) if gpu else 'Ölçülemedi'])
table=[['Görünüm','Kare','Medyan (ms)','P95 (ms)','GPU medyan (ms)'],*rows]
print(table)
(out/'Performans.md').write_text('\n'.join('| '+' | '.join(row)+' |' for row in
    [table[0],['---']*5,*rows])+'\n',encoding='utf8')
poster=Image.new('RGB',(1440,704),'#181521')
draw=ImageDraw.Draw(poster)
for i,tris in enumerate(d['triangles']):
    draw.text((24+480*i,18),f'LOD{i}   /   {tris:,}'.replace(',','.'),font=ImageFont.truetype('segoeuib.ttf',24),fill='#e7c59a')
    poster.paste(Image.open(out/f'full{i}.png').resize((480,640),Image.Resampling.LANCZOS),(480*i,64))
poster.save(out/'LOD.png')
if not video.exists():
    filters=['pad=1152:1152:0:72:color=0x16131d']
    for start,end,label in [(0,23,'Bekleme'),(24,89,'Konuşma'),(90,119,'Duraksama'),(120,143,'Savaş duruşu'),
                            (144,163,'Bitirici'),(164,211,'Konuşma   /   Saç ve kumaş')]:
        filters.append(f"drawtext=fontfile='C\\:/Windows/Fonts/segoeuib.ttf':text='Lilith    /    {label}':x=36:y=18:fontsize=28:fontcolor=0xeac8a1:enable='between(n,{start},{end})'")
    subprocess.run(['ffmpeg','-n','-v','error','-framerate','24','-i',str(src/'f-%03d.png'),
        '-vf',','.join(filters),'-c:v','libx264','-threads','6','-crf','15','-pix_fmt','yuv420p','-movflags','+faststart',str(video)],check=True)
if int(subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0','-show_entries','stream=nb_frames','-of','csv=p=0',str(video)]))!=d['frames']:
    raise ValueError('Kare sayısı')
def group(title,items):
    return f'<h2>{title}</h2><section>'+''.join(
        f'<a href="{key}.png">{label}<img alt="{label}" src="{key}.png"></a>' for key,label in items)+'</section>'
page="""<!doctype html><html lang=tr><meta charset=utf-8><meta name=viewport content="width=device-width, initial-scale=1">
<title>Lilith · Hub</title><style>
body{margin:4vw auto;width:92%;max-width:1520px;background:#121019;color:#e8e4ee;font:17px/1.55 "Segoe UI",sans-serif}
h1,h2{font:normal 40px Georgia;color:#f5e1c9;margin:.8em 0 .45em}h2{font-size:30px}
section{display:flex;gap:10px}a{color:#e8bf91;flex:1;text-decoration:none}
img,video{display:block;width:100%;margin-top:10px}video{max-height:80vh;background:#1c1724}
table{border-collapse:collapse;width:100%}td{border-bottom:1px solid #413749;padding:9px}
article{white-space:pre-wrap;max-width:95ch}small{letter-spacing:3px}
@media(max-width:720px){section{display:block}td{padding:3px;font-size:13px}}
</style><small>TEMPOBLADE / CH–R11</small><h1>Lilith · Hub</h1>
<a href="Test.md">Play yönergesi</a>　<a href="report.json">Ölçümler</a>　<a href="Lilith-Hub.mp4">Video</a>"""
page+=group('Oyun kamerası · 1080p',[('before','Önce'),('after','Sonra')])
page+='<h2>Hareket · 24 kare/sn</h2><video controls loop src="Lilith-Hub.mp4"></video>'
page+=group('Yandan kontrol',[('side62','Talk'),('side152','Finish')])
for view,label in [('full','Siluet'),('face','Yüz'),('back','Arka görünüm'),('strike','Finish · Aynı animasyon karesi')]:
    page+=group(label,[(view+str(i),f'LOD{i} · {n:,}'.replace(',','.')) for i,n in enumerate(d['triangles'])])
page+='<h2>Hub performansı</h2><table>'+''.join('<tr>'+''.join(f'<td>{x}</td>' for x in row)+'</tr>' for row in table)+'</table>'
page+='<h2>Siluet örtüşmesi</h2><table><tr><td>Piksel kesişimi / birleşimi</td><td>LOD0 → 1</td><td>LOD1 → 2</td></tr>'
for view,label in [('full','Ön'),('back','Arka'),('strike','Bitirici')]:
    page+=f'<tr><td>{label}</td>'+''.join(f'<td>%{fmt(x)}</td>' for x in overlap[view])+'</tr>'
page+='</table>'
for file in ('Rapor.md','Test.md'):
    if (out/file).exists():
        page+='<article>'+html.escape((out/file).read_text(encoding='utf-8'))+'</article>'
(out/'index.html').write_text(page+'</html>',encoding='utf-8')
