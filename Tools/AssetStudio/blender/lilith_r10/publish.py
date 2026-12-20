"""Unity karelerinden yan yana video ve çevrimdışı karşılaştırma galerisi."""
from pathlib import Path
import html, json, shutil, subprocess, sys
from PIL import Image, ImageDraw, ImageFont

out = Path(sys.argv[1]).resolve()
shots = out/'unity'
report = json.loads((shots/'report.json').read_text(encoding='utf-8-sig'))
if not report['ok'] or not report['completed'] or report['errors']:
    raise RuntimeError('Unity doğrulaması tamamlanmadı')
for channel in ('BaseColor','MRA','Normal','ORM'):
    shutil.copy2(out.parent/'CH-R08/Textures'/f'Source_{channel}.png', out/'Textures')
clips = ['Idle','Pause','Finish','CombatIdle','Talk']
fps = report['fps']
assert len(list(shots.glob('frame*.png'))) == report['frames']
names = dict(tripo='CH-R08 · Ham', r09='CH-R09 · Runtime', rig='P2 · Mixamo', r10='CH-R10 · Alternatif',
             p2='P2 · FBX', glb='P2 · GLB aktarımı')
views = dict(front='Tam vücut',face='Yüz',torso='Omuz ve bel',side='Profil',back='Arka',game='Oyun kamerası')
chapters = []
frame = 0
filters = ['pad=1536:1008:0:72:color=0x121018']
for i, clip in enumerate(clips):
    count = report[clip+'Frames']
    chapters.append(f'<button data-time="{frame/fps:.4f}">{clip}</button>')
    filters.append(f"drawtext=fontfile='C\\:/Windows/Fonts/segoeuib.ttf':text='0{i+1}    /    {clip}':x=42:y=18:fontsize=30:fontcolor=0xe8c299:enable='between(n,{frame},{frame+count-1})'")
    frame += count
assert frame == report['frames']
for i, key in enumerate(['r09','rig','r10']):
    filters.append(f"drawtext=fontfile='C\\:/Windows/Fonts/segoeui.ttf':text='{names[key]}':x={256+i*512}-text_w/2:y=953:fontsize=25:fontcolor=white")
video = out/'Lilith-R10.mp4'
if video.exists() and video.stat().st_mtime < (shots/'report.json').stat().st_mtime:
    raise RuntimeError('Başka koşunun videosu var')
if not video.exists():
    subprocess.run(['ffmpeg','-v','error','-n','-framerate',str(fps),'-i',str(shots/'frame%04d.png'),
                    '-vf',','.join(filters),'-c:v','libx264','-threads','6','-crf','15','-pix_fmt','yuv420p',
                    '-movflags','+faststart',str(video)], check=True)
info = json.loads(subprocess.check_output(['ffprobe','-v','error','-show_streams','-of','json',str(video)]))
assert int(info['streams'][0]['nb_frames']) == frame
for key in names:
    for view in views:
        with Image.open(shots/f'{key}-{view}.png') as im:
            im.verify()
font = ImageFont.truetype('segoeuib.ttf', 23)
sheet = Image.new('RGB',(1680,1044),'#14121c')
draw = ImageDraw.Draw(sheet)
for i,key in enumerate(list(names)[:4]):
    x = i*420
    draw.text((x+18,15),names[key],font=font,fill='#f5d3ab')
    for view,y in [('face',62),('front',484)]:
        with Image.open(shots/f'{key}-{view}.png') as im:
            sheet.paste(im.resize((418,round(418*im.height/im.width)),Image.Resampling.LANCZOS),(x,y))
sheet.save(out/'Lilith.png')
summary = html.escape((out/'Rapor.md').read_text(encoding='utf8')) if (out/'Rapor.md').exists() else ''
page = """<!doctype html><html lang="tr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Lilith · TempoBlade CH-R10</title>
<style>
*{box-sizing:border-box} body{background:#100f15;color:#eae5ef;font:16px/1.55 'Segoe UI',sans-serif;margin:3vw auto;width:94%;max-width:1700px}
header,nav,footer{display:flex;align-items:center;flex-wrap:wrap;gap:10px}header{justify-content:space-between;border-bottom:1px solid #453846}
h1,h2{font:normal 48px Georgia;margin:12px 0 20px}h2{font-size:32px;margin-top:40px}
small,figcaption,a{color:#edc79c}small{letter-spacing:.18em}p,article{color:#c2bcca}button,select{font:inherit;color:inherit;border:1px solid #504355;border-radius:6px;padding:7px 14px;background:#211e2b;cursor:pointer}
button:hover,button[aria-pressed=true]{color:#18131b;background:#edc79c}section{display:grid;grid-template-columns:repeat(4,1fr);gap:5px}figure{margin:0;min-width:0}figcaption{padding:14px 0 7px}img,video{width:100%;display:block}video{max-height:78vh;margin:14px 0;background:black}
section.game{grid-template-columns:repeat(2,1fr)}article{white-space:pre-wrap;max-width:92ch} footer{margin:30px 0}a{margin-right:16px}
@media(max-width:900px){section{grid-template-columns:repeat(2,1fr)}section.game{grid-template-columns:1fr}}
</style>
<header><div><small>TEMPOBLADE &nbsp; / &nbsp; CH–R10</small><h1>Lilith</h1></div>
<div><a href="#motion">Beş animasyon ↓</a><a href="#notes">İnceleme ↓</a></div></header>
<p>Görsel kabul bekliyor. Ayrıntıyı özgün çözünürlükte görmek için görsele tıkla.</p>
<nav id="tabs"></nav><section id="grid"></section>
<p>CH-R09’un kol ve bacak yönleri kaynak poza yaklaştırıldı. İskelet farkları nedeniyle pozlar birebir örtüşmüyor. Oyun kamerasında Lilith, oyuncunun sol altında.</p>
<details><summary>Tripo dosyalarını karşılaştır</summary><section id="native"></section></details>
<h2 id="motion">Hareket karşılaştırması</h2>
<nav>CHAPTERS</nav><video controls loop playsinline preload="metadata" src="Lilith-R10.mp4"></video>
<h2 id="notes">İnceleme</h2><article>SUMMARY</article>
<footer><a href="Lilith.fbx">CH-R10 FBX</a><a href="unity/report.json">Unity ölçümleri</a><a href="deviation.json">Yüzey ölçümleri</a></footer>
<script>
const names=NAMES, views=VIEWS, tabs=document.querySelector('#tabs'), video=document.querySelector('video');
function show(view){
 for(const button of tabs.children)button.setAttribute('aria-pressed',button.value===view);
 for(const [id,keys] of [['grid',['tripo','r09','rig','r10']],['native',['p2','glb','rig']]]){
  const el=document.getElementById(id); el.className=view==='game'?'game':'';
  el.innerHTML=keys.map(k=>{const path='unity/'+k+'-'+view+'.png';
  return '<figure><figcaption>'+names[k]+'</figcaption><a target="_blank" href="'+path+'"><img src="'+path+'" alt="'+names[k]+' '+views[view]+'"></a></figure>'}).join('');
 }
}
for(const [key,title] of Object.entries(views)){let b=document.createElement('button');b.value=key;b.textContent=title;b.onclick=()=>show(key);tabs.append(b)}
for(const b of document.querySelectorAll('[data-time]')) b.onclick=()=>{video.currentTime=Number(b.dataset.time);video.play()};
show('front');
</script></html>"""
(out/'index.html').write_text(page.replace('NAMES',json.dumps(names)).replace('VIEWS',json.dumps(views))
                              .replace('CHAPTERS',''.join(chapters)).replace('SUMMARY',summary), encoding='utf8')
