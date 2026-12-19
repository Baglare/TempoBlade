"""Yerel Unity karşılaştırması. Orijinal boyutlu görselleri ayrı açmak için tıklayın."""
from pathlib import Path
from html import escape
import sys,json,statistics
out=Path(sys.argv[1])
u=out/'unity'
report=json.loads((u/'report.json').read_text(encoding='utf-8-sig'))
actors={'r06':'06 · Yerel','r07':'07 · Hibrit','tripo':'08 · Ham','r08':'08 · Düzenlenmiş'}
views={'front':'Ön','turn':'Üç çeyrek','side':'Yan','back':'Arka','face':'Yüz','hair':'Saç ve boynuz','armor':'Zırh ve kumaş','hands':'Eller ve hançerler','wire':'Tel kafes','clay':'Geometri','game':'Oyun kamerası'}
rows=[]
for k,title in actors.items():
    ms=report[k+'FrameMs']
    rows.append(f'<tr><th>{title}</th><td>{report["ch_npc_"+k+"Triangles"]:,}</td><td>{report["ch_npc_"+k+"Materials"]}</td><td>{statistics.median(ms):.2f}</td><td>{sorted(ms)[-2]:.2f}</td></tr>')
sections=[]
for k,title in views.items():
    panels=[]
    for a,label in actors.items():
        src=f'unity/{a}-{k}.png'
        assert (out/src).is_file(),src
        panels.append(f'<figure><figcaption>{label}</figcaption><a href="{src}" target="_blank"><img loading="lazy" src="{src}" alt="{label} · {title}"></a></figure>')
    sections.append(f'<section id="{k}"><h2>{title}</h2><div class="{"wide" if k=="game" else "grid"}">{"".join(panels)}</div></section>')
sections.append('<section id="mesh"><h2>Yüz · Ağ kesiti</h2><div class="wide">'+''.join(
    f'<figure><figcaption>{label}</figcaption><a target="_blank" href="wire-{key}.png"><img loading="lazy" alt="{label}" src="wire-{key}.png"></a></figure>'
    for key,label in [('mesh',actors['tripo']),('Lilith',actors['r08'])])+'</div></section>')
nav=''.join(f'<a href="#{k}">{v}</a>' for k,v in views.items())
css="""*{box-sizing:border-box}body{background:#100e16;color:#eae6ef;font:16px/1.6 Segoe UI,sans-serif;margin:0 auto;width:min(94%,1800px)}
header{padding:4vw 0;background:radial-gradient(ellipse at top right,#42233c,transparent 61%)}h1,h2{font:normal clamp(32px,4vw,72px) Georgia;margin:16px 0}h2{font-size:32px}
b,figcaption,th{color:#edc9a6}b{letter-spacing:.23em;font-size:13px}nav{position:sticky;top:0;background:#191620ed;padding:14px;z-index:1;display:flex;overflow:auto;gap:20px;white-space:nowrap}
a{color:#dcb9db;text-decoration:none}a:hover{color:white}section{scroll-margin:80px;padding:24px 0;border-bottom:1px solid #382839}
.grid,.wide{display:grid;grid-template-columns:repeat(4,1fr);gap:10px}.wide{grid-template-columns:repeat(2,1fr)}
figure{margin:0;background:#201b28}figcaption{padding:12px}img,video{width:100%;display:block}video{max-height:80vh;background:#14111c}table{border-collapse:collapse;width:100%;text-align:left}td,th{padding:10px;border-bottom:1px solid #443247}p{max-width:84ch}pre{white-space:pre-wrap;font:inherit;max-width:94ch}
@media(max-width:900px){.grid{grid-template-columns:repeat(2,1fr)}.wide{display:block}td,th{padding:4px;font-size:13px}}"""
notes=escape((out/'Rapor.md').read_text(encoding='utf-8'))
(out/'index.html').write_text(f"""<!doctype html><html lang="tr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Lilith · CH-R08</title><style>{css}</style>
<header><b>TEMPOBLADE　 /　 ASTRAL FRACTURE　 /　 CH–R08</b><h1>Lilith</h1>
<p>Dört aday · İzole Asset Studio incelemesi · Ticari onay yok</p>
<a href="Rapor.md">Teknik rapor ↗</a>　<a href="manifest.json">Üretim geçmişi ↗</a></header>
<nav><a href="#motion">Hareket</a><a href="#metrics">Ölçüm</a>{nav}<a href="#mesh">Y&#252;z a&#287;&#305;</a><a href="#notes">Bulgular</a></nav>
<section id="motion"><h2>Hareket incelemesi</h2><video controls muted playsinline preload="metadata" poster="unity/r08-turn.png" src="Lilith-Motion.mp4"></video>
<p>CH-R08 · Beş Generic klip. Her döngü 30 örnekle gösterilir. Oynatma hızı klip süresinden bağımsızdır. Ham model iskeletsizdir.</p></section>
<section id="metrics"><h2>Aynı kamerada ölçüm</h2><p>{escape(report['gpu'])} · {report['resolution']} · {escape(report['camera'])} · Unity Editor</p>
<table><tr><th>Aday</th><th>Üçgen</th><th>Materyal</th><th>Ortanca ms</th><th>P95 ms</th></tr>{''.join(rows)}</table>
<p>Boş sahne ortancası {statistics.median(report['emptyFrameMs']):.2f} ms. Her ölçüm altı ısınma karesinden sonra 24 kare içerir. Tüm sahnenin süresidir. Görselleri tam boy açmak için tıkla.</p></section>
{''.join(sections)}<section id="notes"><h2>Bulgular ve sınırlar</h2><pre>{notes}</pre></section></html>""",encoding='utf-8')
