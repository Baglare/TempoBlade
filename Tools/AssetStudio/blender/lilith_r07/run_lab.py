"""Var olan yalıtılmış Asset Studio kopyasına yalnız pilotu ekle. Sonunda geçici girdileri geri al."""
from pathlib import Path
import re, shutil, subprocess, sys, os, uuid
from time import time

if not __debug__:
    raise RuntimeError("Doğrulamalar açık olmalı. Python -O kullanmayın.")
here=Path(__file__).resolve().parent
repo=here.parents[3]
src,out,lab=map(lambda s:Path(s).resolve(),sys.argv[1:4])
if out.is_relative_to(repo) or out.is_relative_to(src) or out.is_relative_to(lab):
    raise ValueError("Türevleri proje, kaynak ve Unity kopyasının dışında tutun")
for directory in ('Assets','Library','Assets/_Project/Scripts/Editor/AssetStudio'):
    base=lab/directory
    if not base.is_dir() or base.resolve()!=base:
        raise ValueError("Ayrı fiziksel Unity kopyası gerekli")
editor=lab/'Assets/_Project/Scripts/Editor/AssetStudio'
play=editor/'AstralGameplayPlaytest.cs'
pilot=editor/'LilithR07.cs'
data=lab/'Assets/ResearchR07'
shots=lab/'Library/ResearchR07'
unity=Path(os.getenv('TB_UNITY','C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Unity.exe'))
runner=Path(os.getenv('CODEX_HOME',Path.home()/'.codex'))/'tools/isolated-test.py'
assert lab!=repo and repo not in lab.parents and not (lab/'Temp/UnityLockfile').exists()
assert 'productName: TempoBlade_AstralTest' in (lab/'ProjectSettings/ProjectSettings.asset').read_text()
assert 'FOLDER_NAME = "TempoBlade_AstralTest' in (lab/'Assets/_Project/Scripts/Managers/SaveManager.cs').read_text()
assert not any(os.path.lexists(p) for p in (data,shots,pilot,Path(str(pilot)+'.meta'),Path(str(data)+'.meta')))
assert (lab/'Assets/StudioReview/Lilith_R06/Lilith_R06.prefab').exists()
assert unity.is_file() and runner.is_file()
native='--r10' in sys.argv
runtime=native or '--r09' in sys.argv
premium=runtime or '--r08' in sys.argv
prior=out.parent/'CH-R07'
if runtime: prior=out.parent/'CH-R08'
stamp=str(int(time()))
log=out/('lab-'+stamp+'.log')
orig=play.read_bytes()
def replace(blob,old,new):
    assert blob.count(old)==1
    return blob.replace(old,new)
patch=replace(orig,b'routine = ProductionReview ?',b'routine = Array.IndexOf(args, "-tbLilithR07") >= 0 ? R7Scenario() : ProductionReview ?')
patch=replace(patch,b'string output = ProductionReview ? ProductionReport : ReportPath;',b'string output = R7Shots+"report.json";')
target=out/'unity'
assert not target.exists()
saved={}
data.mkdir()
try:
    shutil.copy2(here/'LilithR07.cs',pilot)
    if native:
        extra=here.parent/'lilith_r10/LilithR10.cs'
        pilot.write_bytes(pilot.read_bytes()+b'\n'+extra.read_bytes())
        patch=replace(patch,b'? R7Scenario()',b'? R10Scenario()')
    shutil.copy2(here/'Wire.shader',data)
    play.write_bytes(patch)
    old=repo/'ArtSource/Characters/CH-R05'
    if native:
        previous=out.parent/'CH-R09'
        for key,path in [('r09',previous/'Lilith.fbx'),('p2',out/'p.fbx'),('rig',out/'rig.fbx'),('glb',out/'glb.fbx')]:
            shutil.copy2(path,data/(key+'.fbx'))
        for f in previous.glob('Dagger_*.fbx'):
            shutil.copy2(f,data)
    elif runtime:
        for key,path in [('r08',prior/'Lilith.fbx'),('p2',out/'p.fbx'),('rig',out/'rig.fbx')]:
            shutil.copy2(path,data/(key+'.fbx'))
        for f in prior.glob('Dagger_*.fbx'):
            shutil.copy2(f,data/('Old'+f.name))
    elif premium:
        shutil.copy2(prior/'Lilith.fbx',data/'r07.fbx')
        for f in prior.glob('Dagger_*.fbx'):
            shutil.copy2(f,data/('Old'+f.name))
    else:
        shutil.copy2(old/'Lilith.fbx',data/'r05.fbx')
    shutil.copy2(next(src.glob('*.fbx')),data/'tripo.fbx')
    # Yeni GUID ile yalnız yalıtılmış hedefe. Gömülü insan avatarı yerine Generic yollar.
    def meta(template,target):
        text=Path(str(template)+'.meta').read_text(encoding='utf-8-sig')
        text=re.sub(r'(?m)^guid: .+$','guid: '+uuid.uuid4().hex,text)
        if target.suffix=='.png':
            text=re.sub(r'textureCompression: [0-9]+','textureCompression: 0',text)
            if runtime or premium and target.name.startswith(('Source_', 'R08_')):
                text=text.replace('maxTextureSize: 2048','maxTextureSize: 4096')
        if target.parent.name=='Motion':
            text=re.sub(r'(?ms)^    clipAnimations:.*?(?=^    [a-zA-Z]+:)', '    clipAnimations: []\n',text)
        Path(str(target)+'.meta').write_text(text,encoding='utf-8')
    animation=repo/'Assets/_Project/Art'
    (data/'Motion').mkdir()
    for f in [] if premium else ['Enemy/Enemy_Assassin_Walk','Hero/Hero_DualBlades_Run','Hero/Hero_DualBlades_LTR']:
        file=animation/'Animations/AstralV2'/(f+'.fbx')
        new=data/'Motion'/file.name
        shutil.copy2(file,new)
        meta(animation/'Generated/Animations/Npc/Npc_Lilith_Talk.fbx',new)
    shutil.copy2(out/'Lilith.fbx',data/('r10.fbx' if native else 'r09.fbx' if runtime else 'r08.fbx' if premium else 'r07.fbx'))
    for p in out.glob('Dagger_*.fbx'):
        shutil.copy2(p,data)
    folders=[out/'Textures',(prior if premium else old)/'Textures']
    if native: folders.append(previous/'Textures')
    for folder in folders:
        for f in folder.glob('*.png'):
            if native and (f.name.startswith('R08_') or folder.parent==previous and not f.name.startswith('R09_')):
                continue
            if not runtime and premium and folder.parent==prior and f.name.startswith('Source_'):
                continue
            if f.stem.split('_')[-1] in ('BaseColor','MRA','Emission','Normal'):
                shutil.copy2(f,data)
                channel=f.stem.split('_')[-1]
                meta(lab/'Assets/StudioReview/Lilith_R06'/('T_Lilith_'+channel+'.png'),data/f.name)
    for suffix in ['Characters','Production']:
        file='AstralGameplayPlaytest.'+suffix+'.cs'
        # Kopyanın bu iki kaynağı farklıysa yalnız beklenen eski sürümü güncelle.
        p=editor/file
        current=(repo/p.relative_to(lab)).read_bytes()
        if p.read_bytes()!=current:
            base=subprocess.check_output(['git','show','HEAD:'+p.relative_to(lab).as_posix()],cwd=repo)
            if p.read_bytes().replace(b'\r\n',b'\n')==base.replace(b'\r\n',b'\n'):
                saved[p]=(p.read_bytes(),current)
                p.write_bytes(current)
    cmd=[sys.executable,str(runner),'--log',str(out/('isolate-'+stamp+'.log')),'--cwd',str(lab),'--timeout','275','--',
         str(unity),'-batchmode','-projectPath',str(lab),'-executeMethod','AstralGameplayPlaytest.StartR07',
         '-logFile',str(log),'-tbGameplayLook','-tbLilithR07','-screen-width','1920','-screen-height','1080']
    if runtime: cmd.append('-tbR09')
    if premium: cmd.append('-tbR08')
    print(log,flush=True)
    result=subprocess.run(cmd,capture_output=True,text=True,encoding='utf-8')
    print(result.stdout,result.stderr,flush=True)
    (out/('isolation-'+stamp+'.json')).write_text(result.stdout)
    if shots.is_dir():
        shutil.copytree(shots,target)
    if result.returncode:
        sys.exit(result.returncode)
    import json
    report=json.loads((target/'report.json').read_text(encoding='utf-8-sig'))
    if not report['ok'] or not report['completed'] or report['errors']:
        raise RuntimeError('Unity kontrolü başarısız. unity/report.json dosyasını inceleyin.')
finally:
    for p,(previous,ours) in saved.items():
        if p.read_bytes()==ours:
            p.write_bytes(previous)
    if play.read_bytes()==patch:
        play.write_bytes(orig)
    for p in (pilot,Path(str(pilot)+'.meta'),Path(str(data)+'.meta')):
        if p.exists() and p.resolve().is_relative_to(lab):
            p.unlink()
    for folder in (data,shots):
        if folder.exists() and folder.resolve()==folder and folder.parent in (lab/'Assets',lab/'Library'):
            shutil.rmtree(folder)
