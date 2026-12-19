"""150 gerçek Unity karesini beş bölüm halinde kodla."""
from pathlib import Path
import sys, subprocess, json
if not __debug__:
    raise RuntimeError("Doğrulamalar açık olmalı. Python -O kullanmayın.")
repo=Path(__file__).resolve().parents[4]
out=Path(sys.argv[1]).resolve()
if out.is_relative_to(repo):
    raise ValueError("Çıktı depo dışında olmalı")
labels=['Bekleyiş','Yürüyüş','Koşu','Çift hançer','Konuşma']
data=json.loads((out/'unity/report.json').read_text())
assert data['frames']==150 and len(list((out/'unity').glob('frame*.png')))==150
edition='CH-R07'
if data['schema'] in ('tb.lilith-r08/1','tb.lilith-r09/1'):
    labels=['Bekleyiş','Duraklama','Bitiş','Savaş bekleyişi','Konuşma']
    edition='CH-R09' if data['schema']=='tb.lilith-r09/1' else 'CH-R08'
filters=["pad=1440:960:480:0:color=0x14111c","drawbox=x=64:y=116:w=58:h=3:color=0xe2b495:t=fill"]
def label(text,y,size,col='f3e2d6',font='georgia',cond='1'):
    filters.append(f"drawtext=fontfile='C\\:/Windows/Fonts/{font}.ttf':text='{text}':fontsize={size}:fontcolor=0x{col}:x=64:y={y}:enable='{cond}'")
label('T E M P O B L A D E',68,18,'deb191','segoeui')
label('Lilith',171,86)
label(edition+'    /    ASSET LAB',291,20,'c3aecf','segoeui')
for i,title in enumerate(labels):
    active=f'between(n,{30*i},{30*i+29})'
    label(f'0{i+1}   /   05',457,20,'deb191','segoeui',active)
    label(title,509,45,'f4e4e6','georgia',active)
    label(data['clip'+str(i)],593,20,'b9abc8','segoeui',active)
    filters.append(f"drawbox=x={64+i*64}:y=670:w=49:h=3:color=0xc984a1:t=fill:enable='{active}'")
label('Humanoid   ·   Kas aktarımı' if edition=='CH-R09' else 'Generic   ·   Yerinde önizleme',816,21,'d4cad9','segoeui')
label('Yalnız araştırma amaçlı',854,19,'b7a3c3','segoeui')
subprocess.run(['ffmpeg','-loglevel','error','-y','-framerate','20','-i',str(out/'unity/frame%03d.png'),
                '-vf',','.join(filters),'-c:v','libx264','-threads','6','-preset','fast','-crf','15',
                '-pix_fmt','yuv420p','-movflags','+faststart',str(out/'Lilith-Motion.mp4')],check=True)
