"""py -3 run_hub.py OUT LAB. Ayrı ürün ve kayıt kökü olan fiziksel Asset Studio kopyası gerekir."""
import json, os, shutil, subprocess, sys, time
from pathlib import Path

here = Path(__file__).resolve().parent
repo = here.parents[3]
out, lab = map(lambda p:Path(p).resolve(),sys.argv[1:3])
scripts = Path('Assets/_Project/Scripts')
runtime = scripts/'Iliski/Runtime'
editor = scripts/'Editor/AssetStudio'
data = Path('Assets/_Project/AstralSlice/Resources/Iliski/LilithR11')
shots = lab/'Library/LilithR11'
runner = Path(os.getenv('CODEX_HOME',Path.home()/'.codex'))/'tools/isolated-test.py'
unity = Path(os.getenv('TB_UNITY','C:/Program Files/Unity/Hub/Editor/6000.6.5f1/Editor/Unity.exe'))
if not __debug__:
    raise RuntimeError("Güvenlik denetimleri kapatılamaz")
assert not lab.is_relative_to(repo) and not out.is_relative_to(lab) and not out.is_relative_to(repo)
assert not (lab/'Temp/UnityLockfile').exists()
assert 'productName: TempoBlade_AstralTest' in (lab/'ProjectSettings/ProjectSettings.asset').read_text()
assert 'FOLDER_NAME = "TempoBlade_AstralTest' in (lab/scripts/'Managers/SaveManager.cs').read_text()
inputs = {runtime/'LilithAppearance.cs':repo/runtime/'LilithAppearance.cs',
          editor/'LilithHubMenu.cs':repo/editor/'LilithHubMenu.cs',
          editor/'LilithHubReview.cs':here/'LilithHubReview.cs'}
for p in [*inputs,data,Path('Library/LilithR11')]:
    target = lab/p
    if target.resolve()!=target or os.path.lexists(target) or os.path.lexists(str(target)+'.meta'):
        raise FileExistsError(target)
play = lab/editor/'AstralGameplayPlaytest.cs'
model = lab/runtime/'NpcModel.cs'
assert play.resolve()==play and model.resolve()==model
old = play.read_bytes()
patched = old.replace(b'routine = ProductionReview ?',b'routine = Array.IndexOf(args,"-tbR11") >= 0 ? R11Hub() : ProductionReview ?')
patched = patched.replace(b'string output = ProductionReview ? ProductionReport : ReportPath;',b'string output = "Library/LilithR11/report.json";')
assert patched.count(b'R11Hub()')==1 and b'LilithR11/report.json' in patched
prior = model.read_bytes()
current = (repo/runtime/'NpcModel.cs').read_bytes()
if prior.replace(b'\r\n',b'\n') not in [current.replace(b'\r\n',b'\n'),subprocess.check_output(
        ['git','show','7aff1f7c:'+model.relative_to(lab).as_posix()],cwd=repo)]:
    raise ValueError('Kopyadaki NpcModel değişmiş')
stamp = str(int(time.time()))
dest = out/('unity-'+stamp)
dest.mkdir()
try:
    shutil.copytree(repo/data,lab/data)
    for p,f in inputs.items(): shutil.copy2(f,lab/p)
    model.write_bytes(current)
    play.write_bytes(patched)
    print(dest,flush=True)
    run = subprocess.run([sys.executable,str(runner),'--cwd',str(lab),'--log',str(dest/'isolate.log'),
        '--timeout','240','--',str(unity),'-projectPath',str(lab),'-batchmode','-logFile',str(dest/'editor.log'),
        '-executeMethod','AstralGameplayPlaytest.StartBatch','-tbGameplayLook','-tbR11','-tbDev','bagimsiz',
        '-screen-width','1920','-screen-height','1080'],capture_output=True)
    (dest/'isolation.json').write_bytes(run.stdout)
    print(run.stdout.decode(),run.stderr.decode())
    if shots.exists(): shutil.copytree(shots,dest,dirs_exist_ok=True)
    run.check_returncode()
    results=json.loads((dest/'report.json').read_text(encoding='utf-8-sig'))
    assert results['ok'] and results['completed'] and not results['errors']
finally:
    if play.read_bytes()==patched: play.write_bytes(old)
    if model.read_bytes()==current: model.write_bytes(prior)
    for p in [*inputs,data]:
        file=lab/p
        if p in inputs and file.exists() and file.read_bytes()==inputs[p].read_bytes(): file.unlink()
        if p==data or not file.exists(): Path(str(file)+'.meta').unlink(missing_ok=True)
    for folder in [lab/data,shots]:
        if folder.exists() and folder.resolve()==folder and folder.is_relative_to(lab): shutil.rmtree(folder)
