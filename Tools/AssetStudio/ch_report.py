"""CH denetim kanıtlarından çevrimdışı galeri, durum tablosu ve arşiv."""
import json
from pathlib import Path
import shutil
import sys
import zipfile
import html

from PIL import Image, ImageDraw, ImageFont
import production as p

ROOT = p.st.REPO
MEDIA = ROOT/"Docs/AssetStudio/CH"
ART = ROOT/"ArtSource/Characters/CH"
JOB = p.inside(p.st.WORK/"jobs",p.key(sys.argv[1]))
UNITY = p.st.WORK/"unity/TempoBlade/Docs/AssetStudio"
SHOTS = UNITY/"onizleme/characters"
MEDIA.mkdir(parents=True,exist_ok=True)
read = p.st.load_json
sha = p.st.sha256_file
names = dict(npc_ayaz="Ayaz",npc_ebe="Ebe",npc_elyra="Elyra",npc_lilith="Lilith",npc_ozan="Ozan",npc_silahtar="Silahtar",
    footman="Piyade",duelist="Düellocu",warden="Muhafız",shade="Gölge",bell="Çatlak Çan",imp="Kapanan Halka",
    lockface="Kilit Yüzlü",mainspring="Zemberek",marksman="Yatay Göz",shoveler="Kıyıcı",skirmisher="Kıymık Sırtlı",
    stitcher="Dikişçi",warlock="Başsız Kâhin",training_dummy="Talim mankeni",commander="Kralın Komutanı",knight="Heroine’in Şövalyesi",
    anvil="Örs Parçası",demonking="Demon King",heroine="Heroine",greatdemon="Büyük Şeytan",echo="Büyük Şeytan’ın Yankısı",
    keeper="Saniye Bekçisi",mirror_human="Reddedilen Yarı · İnsan",mirror_demon="Reddedilen Yarı · İblis",
    human="İnsan",demon="İblis",mixed="Karma",claw="Yırtıcı Uzuvlar",shell="Kemik Kabuk",void="Gölge Damarları",
    clock="Saat",choir="Koro",well="Kuyu")
groups = dict(edge="Edge   /   Üç yol",i26="Edge   /   Başkalaşım",npc="Hub ve hikâye",enemy="Normal düşmanlar",elite="Elitler",
              seal="Elit mühürleri",boss="Bosslar",anvil="Mini boss",training="Eğitim")
kept = {"ch_enemy_"+n for n in ("footman","warden","duelist","shade")}
bg,field,ink,sub,gold = "#11111c","#222331","#f0ede7","#b7b8d0","#e8c588"


def title(key):
    n = key[3:]
    g,rest = n.split("_",1)
    if g == "edge":
        form,t = rest.split("_")
        return g,"Edge · "+names[form]+" "+t.upper()
    if g == "i26":
        x,*more = rest.split("_")
        return g,names[x[:-1]]+" "+x[-1]+(" + "+names[more[0]] if more else "")
    if g in ("npc","training"):
        return g,names[n]
    if g in ("seal","elite","enemy"):
        if g=="seal":
            return g,dict(clock="Çatlak Saat",anvil="Kızıl Örs",choir="Yankı Korosu",well="Dipsiz Kuyu")[rest]
        return g,("Elit · " if g=="elite" else "")+names[rest]
    base,phase = n.rsplit("_p",1)
    return ("anvil" if base=="anvil" else "boss"), names[base]+" · F"+phase


def font(sz,bold=False):
    return ImageFont.truetype("C:/Windows/Fonts/segoeui"+("b" if bold else "")+".ttf",sz)


def label(draw,x,y,msg,size=24,color=ink,width=1900,bold=False):
    while size>12 and draw.textlength(msg,font=font(size,bold))>width:
        size -= 1
    draw.text((x,y),msg,fill=color,font=font(size,bold))


def place(im,file,x,y,w,h):
    with Image.open(file) as src:
        pic = src.convert("RGB")
        pic.thumbnail((w,h),Image.Resampling.LANCZOS)
        im.paste(pic,(x+(w-pic.width)//2,y+(h-pic.height)//2))


def page(cid,caption,tech,record):
    d = JOB/"after"/cid
    dst = MEDIA/cid
    dst.mkdir(exist_ok=True)
    source = SHOTS/cid
    img = Image.new("RGB",(2080,1228),bg)
    draw = ImageDraw.Draw(img)
    label(draw,36,17,caption,36,ink,970,True)
    label(draw,1070,28,f"{cid}    /    {tech['tris']} üçgen    /    {tech['materials']} materyal    /    {tech['bones']} kemik",24,gold,956)
    views = [("13","Önce   /   taban"),("00","Ön"),("12","Üç çeyrek"),("03","Yan"),("06","Arka"),("face","Portre")]
    if not (d/"face.png").exists():
        views[-1] = ("09","Diğer yan")
    if cid=="ch_training_dummy":
        views[0] = ("13","Türetildiği piyade")
    for i,(pic,text) in enumerate(views):
        x = 12+343*i
        place(img,d/(pic+".png"),x,84,336,420)
        label(draw,x+4,512,text,22,sub)
    for i,(name,txt) in enumerate([("game","Oyun kamerası   /   aday solda"),("lab","Asset Lab   /   "+record)]):
        x = 16+i*1032
        label(draw,x,564,txt,23,gold,998,True)
        file = source/(name+".png")
        if file.exists():
            with Image.open(file) as shot:
                assert shot.size==(1280,720)
            place(img,file,x,608,1016,572)
            with Image.open(file) as shot:
                shot.convert("RGB").save(dst/(name+".jpg"),quality=92,subsampling=0)
        else:
            label(draw,x,653,"Doğrulanmadı")
    img.save(dst/"kart.jpg",quality=93,subsampling=0)
    if (d/"face.png").exists():
        shutil.copyfile(d/"face.png",dst/"face.png")
    shutil.copyfile(d/"orbit.mp4",dst/"orbit.mp4")
    shutil.copyfile(d/"12.png",dst/"model.png")


def sheet(stem,heading,items,cols=4,pic="00"):
    isface = pic=="face"
    w,h=(449,449) if isface else (352,420)
    im = Image.new("RGB",(64+cols*w,145+((len(items)+cols-1)//cols)*(h+63)),bg)
    draw = ImageDraw.Draw(im)
    label(draw,35,20,"TEMPOBLADE    /    ASTRAL FRACTURE                                     CH     •     02",17,gold,cols*w)
    label(draw,33,50,heading,34,ink,cols*w,True)
    for i,(cid,name) in enumerate(items):
        x,y=32+(i%cols)*w,119+(i//cols)*(h+63)
        place(im,JOB/"after"/cid/(pic+".png"),x,y,w-10,h)
        label(draw,x+9,y+h+8,name,21,sub,w-18)
    im.save(MEDIA/(stem+".jpg"),quality=93,subsampling=0)

def build():
    unity = UNITY/"raporlar/characters.json"
    report = read(unity)
    checks = {c["name"]:c for c in report["checks"]}
    assert report["completed"] and len(read(JOB/"plan.json"))==89
    lines = ["| Durum ve görüntü | Kimlik · SO / prefab | Üçgen | Materyal yuvaları | Ortak + ek | Kuyruk mm | Klip | Üretim | Blender / Unity | Kaynak |",
             "|---|---|---:|---|---:|---:|---|---|---|---|"]
    sections = {g:[] for g in groups}
    cards = []
    # Tam FBX çıktıları kanıt ZIP'inden ayrı kalır. Her kayıt doğrudan açılabilir.
    models = ART/"FBX"
    models.mkdir(exist_ok=True)
    rows = sorted(read(JOB/"plan.json"),key=lambda r:(list(groups).index(title(r["id"])[0]),r["id"]))
    coverage = set()
    aliases = set()
    with zipfile.ZipFile(MEDIA/"kanit.zip","w",zipfile.ZIP_DEFLATED,compresslevel=6) as z:
        z.write(JOB/"plan.json","plan.json")
        z.write(unity,"unity.json")
        z.write(JOB/"unity-first.json","unity-v1.json")
        for row in rows:
            cid = row["id"]
            g,name = title(cid)
            version = row["version"]
            folder = p.asset_path(cid,version)
            package,state = p.verify(folder)
            assert state=="pending" and package["licenseStatus"]=="pending"
            t = package["technical"]
            if t["enemyType"]:
                coverage.add(t["enemyType"])
            aliases.add(t["base"])
            source = read(ROOT/row["source"])
            model = folder/"export"/(cid+".fbx")
            check = read(folder/"export/inspection.json")
            sk = check["skeleton"]
            native = source["native"]
            assert all(not any(m[k] for k in ("degenerate","winding","multiple","zeroNormals")) and m["uv"] for m in native.values()),cid
            assert check["ok"] and not check["errors"] and not check["warnings"] and sk["bones"]==52
            assert 0<t["tris"]<=t["maxTris"] and t["materials"]<=t["maxMaterials"]
            if g in ("boss","anvil"):
                assert t["tris"]>=25000
            if g in ("elite","seal"):
                assert t["tris"]>=10000 and t["bones"]==52
            orbit = JOB/"after"/cid
            stamp = read(orbit/"orbit.json")
            assert stamp["sha"]==source["sourceSHA256"]==sha(ROOT/source["source"]),cid
            assert stamp["movie"]==sha(orbit/"orbit.mp4") and int(stamp["nb_frames"])==12
            assert len(set(sha(orbit/("turn%02d.png"%i)) for i in range(12)))==12
            for file in [folder/"manifest.json",folder/"review-1.json",*sorted((folder/"export").glob("*.json")),
                         *sorted((folder/"export").glob("*.meta")),*sorted((folder/"export").glob("*.mat"))]:
                z.write(file,cid+"/"+file.relative_to(folder).as_posix())
            z.write(orbit/"orbit.json",cid+"/orbit.json")
            shutil.copyfile(model,models/model.name)
            assert sha(models/model.name)==package["exports"][model.name]
            expected = "record uv tris material prefab skin source game show avatar sockets clip motion lab retarget".split()
            if g in ("edge","i26"):
                expected.append("equipment")
            if g in ("boss","anvil"):
                expected.append("atlas")
            if g=="npc":
                expected.append("generic")
            status = "PASS"
            if any(cid+"/"+k not in checks for k in expected):
                status = "EKSİK"
            if any(not c["ok"] for k,c in checks.items() if k.startswith(cid+"/")):
                status = "FAIL"
            clip = checks.get(cid+"/clip",{}).get("value") or "—"
            page(cid,name,t,clip)
            sections[g].append((cid,name))
            labeltext = "Koru" if cid in kept else "Taban" if cid in ("ch_mirror_demon_p1","ch_mirror_human_p1") else "Yeni" if g=="training" else "Revize"
            link = "../../ArtSource/Characters/CH/"
            prefab = t["enemyType"] or Path(t["prefab"]).stem
            lines.append(f"| [{name}](CH/{cid}/kart.jpg) | [{cid}](CH/{cid}/orbit.mp4) · {prefab} | {t['tris']} | "
                         +", ".join(check["materials"])+f" | 52 + {sk['extra']} | {sk['maxTailMm']:.2f} | {clip} | {labeltext} | PASS / {status} | "
                         +f"[BLEND]({link}Review/{cid}.blend) · [FBX]({link}FBX/{cid}.fbx) · [Tarif]({link}Recipes/{cid}.json) |")
            cards.append(dict(id=cid,group=g,name=name,status=status,count=t["tris"],bones=t["bones"],
                         mats=", ".join(check["materials"]),clip=clip,face=(orbit/"face.png").exists()))
    assert len(coverage)==24 and len(aliases)==30 and len(cards)==89
    for g,items in sections.items():
        cols = dict(edge=5,i26=5,npc=3,anvil=2,boss=4,training=1).get(g,4)
        sheet(g,groups[g],items,cols)
    sheet("yuzler","Hub   /   Portreler",sections["npc"],3,"face")
    sheet("soyaile","Aile ve aynalar",[(cid,title(cid)[1]) for cid in
        ("ch_edge_mixed_t0","ch_heroine_p1","ch_demonking_p1","ch_mirror_human_p1","ch_mirror_demon_p1","ch_knight_p1")],3,"face")
    pairs = [x for normal,elite in zip(sections["enemy"],sections["elite"]) for x in (normal,elite)]
    sheet("esler","Normal ve elit   /   Aynı poz",pairs,4)
    gallery(cards)
    return "\n".join(lines)+"\n"


def gallery(cards):
    buttons = '<button data-group="" aria-pressed="true">Tümü</button>'+''.join(
        f'<button data-group="{g}" aria-pressed="false">{text}</button>' for g,text in groups.items())
    blocks = []
    for card in cards:
        cid = card["id"]
        face = f'<a href="{cid}/face.png">Portre</a>' if card["face"] else ""
        blocks.append(f"""<article data-id="{cid}" data-group="{card['group']}">
<a href="{cid}/kart.jpg"><img loading="lazy" width="336" height="420" alt="{card['name']} · Karşılaştırmayı aç" src="{cid}/model.png"></a>
<div><h2>{card['name']}</h2><code>{cid}</code><p>{card['count']:,} üçgen · {card['bones']} kemik</p>
<small>{html.escape(card['mats'])}<br>{html.escape(card['clip'])}</small>
<nav><a href="{cid}/kart.jpg">Önce ve sonra</a> <a href="{cid}/orbit.mp4">360°</a> {face}
<a href="{cid}/game.jpg">Oyun</a> <a href="{cid}/lab.jpg">Lab</a>
<a href="../../../ArtSource/Characters/CH/Review/{cid}.blend">Blender</a></nav></div></article>""".replace(f"{card['count']:,}",f"{card['count']:,}".replace(",",".")))
    output = """<!doctype html><html lang="tr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>TempoBlade · Karakter galerisi</title>
<style>
*{box-sizing:border-box}body{background:#10111b;color:#f6f2ed;font:16px/1.5 "Segoe UI",sans-serif;max-width:1540px;margin:auto;padding:3vw}
header{max-width:850px}h1{font:normal clamp(34px,4vw,68px)/1.18 Georgia,serif;margin:.3em 0}
h2{font-size:20px;line-height:1.22;margin:0 0 6px}p,small{color:#c3c4d9}small{display:block;overflow-wrap:anywhere}
a,code,strong{color:#efc98b}strong{font-size:13px;letter-spacing:2px}a{text-underline-offset:4px}
input,button{background:#1e1e33;border:1px solid #484862;color:inherit;border-radius:4px;font:inherit;padding:7px 12px}
button{cursor:pointer}button[aria-pressed=true],button:hover{background:#f3d59e;color:#221322}
aside,nav{display:flex;flex-wrap:wrap;gap:8px;align-items:center;margin:18px 0}nav{gap:8px 15px;font-size:15px}
main{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(275px,100%),1fr));gap:18px}
article{background:#1b1b2a;border-bottom:2px solid #6a5374;max-width:480px}article div{padding:16px}
article p{margin:.55em 0}img{width:100%;height:auto;display:block;background:#292938}code{font-size:13px}
</style><header><strong>ASTRAL FRACTURE　 /　 CH 01–08　 /　 v2</strong><h1>Karakter galerisi</h1>
<p>30 karakter ve bir talim mankeni için 89 aday görünüm. Görsele tıklayarak önceki modeli, dört açıyı ve Unity çekimlerini karşılaştır. Oyun kamerasında aday solda, önceki model sağda. T4 tutulması Unity karelerinde görünür.</p>
<p>Toplu görsel kabul ve lisans incelemesi bekleniyor. <a href="../CH-01-08.md">Üretim raporu</a>　<a href="esler.jpg">Normal ve elitler</a>　<a href="yuzler.jpg">NPC yüzleri</a></p></header>
<aside>""" + buttons + """</aside>
<aside><input id="search" type="search" aria-label="Karakter adı veya kimliği" placeholder="Karakter ara"><span aria-live="polite"></span></aside>
<main>""" + "".join(blocks) + """</main><script>
const input=document.querySelector('input'),buttons=document.querySelectorAll('button')
let group=''
function render(){
 let count=0
 const norm=s=>s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g,'').replaceAll('ı','i')
 for(const el of document.querySelectorAll('article')){
   el.hidden=(group && group!==el.dataset.group)||!norm(el.textContent).includes(norm(input.value.trim()))
   if(!el.hidden) count++
 }
 document.querySelector('span').textContent=count+' görünüm'
}
for(const b of buttons)b.onclick=()=>{group=b.dataset.group;for(const x of buttons)x.setAttribute('aria-pressed',x===b);render()}
input.oninput=render;render()
</script></html>"""
    (MEDIA/"index.html").write_text("\n".join(s.rstrip() for s in output.splitlines())+"\n",encoding="utf8")


if __name__=="__main__":
    table = build()
    md = MEDIA.parent/"CH-01-08.md"
    marker = "## 89 görünümün teknik dökümü"
    head = md.read_text(encoding="utf8").split(marker)[0] if md.exists() else ""
    md.write_text(head.rstrip()+"\n\n"+marker+"\n\n"+table,encoding="utf8")
    print("89 görünüm ve kaynak zinciri doğrulandı.")
