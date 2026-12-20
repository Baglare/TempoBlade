"""py -3 prepare.py OUT BLENDER_EXE • OUT yeni, CH-R08 ve CH-R09 ile kardeş olmalı.
Sonra py -3 ../lilith_r07/run_lab.py CH-R08/raw OUT LAB --r10 ve py -3 publish.py OUT.
"""
import hashlib, json, os, shutil, subprocess, sys
from pathlib import Path

here = Path(__file__).resolve().parent
repo = here.parents[3]
out, blender = [Path(p).resolve() for p in sys.argv[1:]]
r8, r9 = (out.parent/k for k in ('CH-R08','CH-R09'))
runner = Path(os.getenv('CODEX_HOME', Path.home()/'.codex'))/'tools/isolated-test.py'
if not __debug__ or out.is_relative_to(repo) or not runner.is_file() or not blender.is_file():
    raise ValueError('İzole çalıştırıcı, Blender ve depo dışında yeni hedef gerekli')
manifest = json.loads((r9/'manifest.json').read_text(encoding='utf-8-sig'))
inputs = [r8/'raw/Lilith.fbx', r9/'p.fbx', r9/'rig.fbx', r9/'p.glb']
for p in inputs:
    digest = hashlib.sha256(p.read_bytes()).hexdigest()
    expected = manifest['files'][p.name] if p.parent==r9 else manifest['source_hashes']['raw/Lilith.fbx']
    if digest != expected:
        raise ValueError(p)
out.mkdir()
(out/'work').mkdir()
(out/'raw').mkdir()
for p in inputs:
    shutil.copy2(p, out if p.parent==r9 else out/'raw')

def run(script, *args):
    subprocess.run([sys.executable, str(here/script), str(out), *args], check=True)

def build(script):
    tool = (here/script).resolve()
    info = subprocess.check_output([sys.executable, str(runner), '--cwd', str(here),
        '--log', str(out/(tool.stem+'.log')), '--timeout','240','--',str(blender),
        '-b','--factory-startup','-t','8','--python-exit-code','1','-P',str(tool),'--','--r10',str(out)])
    status = json.loads(info)
    print(tool.name, status)
    if status['exit_code'] or status['input_desktop_was_test'] or status['foreground_changes']['test_job']:
        raise RuntimeError(status)

build('../lilith_r08/inspect_mesh.py')
build('../lilith_r09/inspect_tripo.py')
build('source.py')
run('../lilith_r08/maps.py', '--p2')
build('../lilith_r09/reduce.py')
build('../lilith_r09/compare.py')
run('bind.py')
build('export.py')
