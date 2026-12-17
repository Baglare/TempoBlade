"""Yalnız yerel Lilith karşılaştırması. Önce tek renk, sonra aynı koşullarda materyalli."""
import sys, subprocess, json, hashlib
from pathlib import Path
from math import cos, pi
import bpy, bmesh
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here.parent))
import char_preview as pv
root=here.parents[3]
out=root/'Docs/AssetStudio/CH-R05'
art=root/'ArtSource/Characters'
args=sys.argv[sys.argv.index('--')+1:]
files={'r05':art/'CH-R05/Lilith.blend','cage':art/'CH-R05/Sculpt.blend',
       'ch':art/'CH/Review/ch_npc_lilith.blend','r04':Path('D:/TempoBladeStudio/work/CH-R01-04/Lilith.blend')}
def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

def shoot(label):
    dest=out/label
    dest.mkdir(exist_ok=True,parents=True)
    src=files[label]
    bpy.ops.wm.open_mainfile(filepath=str(src))
    rig=bpy.data.objects['Human.rig']
    pv.model_pose(rig)
    sc=pv.scene_setup(5,bg=(.042,.035,.066))
    devices=[d.name for d in bpy.context.preferences.addons['cycles'].preferences.devices if d.use]
    print('GPU',devices,flush=True)
    assert devices and sc.cycles.device=='GPU'
    sc.cycles.max_bounces=3
    sc.render.use_persistent_data=True
    sc.view_settings.view_transform='AgX'
    sc.view_settings.exposure=.45
    sc.render.film_transparent=False
    for name,power in [('Key',158),('Fill',59),('KeyBack',160),('RimL',93)]:
        bpy.data.objects[name].data.energy=power
    def shot(n,y,face=False,pitch=0):
        pv.view(n,y,(0,-.04,1.737) if face else (0,0,.96),
                .49 if face else 2.09,str(dest),(864,864) if face else (704,1024),pitch)
    if 'quick' in args:
        shot('face',17,True,-5)
        shot('profile',82,True)
        shot('front',0)
        return
    info=dict(source=sha(src),gpu=devices,blender=bpy.app.version_string,meshes={})
    for ob in sc.objects:
        if ob.type!='MESH': continue
        bm=bmesh.new()
        bm.from_mesh(ob.data)
        info['meshes'][ob.name]=dict(tris=sum(len(p.verts)-2 for p in bm.faces),
            boundary=sum(e.is_boundary for e in bm.edges),
            bad=sum(not e.is_manifold and not e.is_boundary for e in bm.edges),
            zero=sum(f.calc_area()<1e-13 for f in bm.faces),
            uv=len(ob.data.uv_layers),loose=sum(not v.link_faces for v in bm.verts),
            weights=max(abs(sum(g.weight for g in v.groups)-1) for v in ob.data.vertices))
        bm.free()
    for image in {n.image for ob in sc.objects if ob.type=='MESH' for m in ob.data.materials
                  for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image}:
        if image.source=='FILE' and not image.packed_file and not Path(bpy.path.abspath(image.filepath)).exists():
            fixed=src.parent/Path(image.filepath).name
            if not fixed.exists(): raise FileNotFoundError(image.filepath)
            image.filepath=str(fixed)
    sc.cycles.samples=6
    sc.cycles.denoiser="OPTIX"
    sc.cycles.use_denoising=True
    for i in range(12):
        pv.view('%02d'%i,i*30,(0,0,.96),2.09,str(dest),(384,560))
    movie=dest/'orbit.mp4'
    subprocess.run(['ffmpeg','-v','error','-y','-framerate','4','-i',str(dest/'%02d.png'),
                    '-frames:v','12','-pix_fmt','yuv420p','-crf','14',str(movie)],check=True)
    info['video']=sha(movie)
    info['probe']=json.loads(subprocess.check_output(['ffprobe','-v','error','-select_streams','v:0',
        '-show_entries','stream=duration,nb_frames','-of','json',str(movie)]))['streams'][0]
    assert int(info['probe']['nb_frames'])==12
    subprocess.run(['ffmpeg','-v','error','-y','-i',str(movie),'-vf','tile=4x3','-frames:v','1',str(dest/'sheet.jpg')],check=True)
    (dest/'audit.json').write_text(json.dumps(info,ensure_ascii=False,indent=2),encoding='utf8')
    sc.cycles.use_denoising=True
    sc.cycles.denoiser='OPTIX'
    sc.cycles.samples=8
    if label!='cage':
        for name,y in [('front',0),('side',90),('back',180),('turn',35)]:
            shot(name,y)
        shot('face',17,True,-5)
        shot('profile',82,True)
        shot('portrait',-25,True,-12)
        motion=root/'Library/R05'/label
        motion.mkdir(exist_ok=True,parents=True)
        sc.cycles.samples=5
        for i in range(24):
            pv.model_pose(rig)
            t=(1-cos(i*pi/12))/2
            pv.rot(rig,'LeftArm',(1,0,0),32*t)
            pv.rot(rig,'RightUpLeg',(1,0,0),-26*t)
            pv.rot(rig,'RightLeg',(1,0,0),38*t)
            pv.rot(rig,'LeftForeArm',(1,0,0),-46*t)
            pv.rot(rig,'Head',(0,0,1),23*t)
            pv.view('%02d'%i,26,(0,0,.96),2.09,str(motion),(448,660))
        subprocess.run(['ffmpeg','-v','error','-y','-framerate','12','-i',str(motion/'%02d.png'),
                        '-frames:v','24','-pix_fmt','yuv420p','-crf','15',str(dest/'motion.mp4')],check=True)
        pv.model_pose(rig)
        sc.cycles.samples=8
    gray=bpy.data.materials.new('Clay')
    gray.use_nodes=True
    bs=next(n for n in gray.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    bs.inputs['Base Color'].default_value=(.44,.44,.44,1)
    bs.inputs['Roughness'].default_value=.62
    for ob in sc.objects:
        if ob.type=='MESH':
            for slot in ob.material_slots: slot.material=gray
    shot('gray',17,True,-5)
    shot('gray-profile',82,True)
    for name,y in [('front',0),('side',90),('back',180),('turn',35)]:
        shot('gray-'+name,y)
    if label=='r05':
        wire=gray.node_tree.nodes.new('ShaderNodeWireframe')
        wire.inputs['Size'].default_value=.00042
        ramp=gray.node_tree.nodes.new('ShaderNodeValToRGB')
        ramp.color_ramp.elements[0].color=(.43,.38,.48,1)
        ramp.color_ramp.elements[1].color=(.009,.004,.024,1)
        gray.node_tree.links.new(wire.outputs[0],ramp.inputs[0])
        link=gray.node_tree.links.new(ramp.outputs[0],bs.inputs['Base Color'])
        shot('wire',17,True,-5)
        shot('wire-body',35)
        gray.node_tree.links.remove(link)
    pv.rot(rig,'LeftArm',(1,0,0),32)
    pv.rot(rig,'RightUpLeg',(1,0,0),-26)
    pv.rot(rig,'RightLeg',(1,0,0),38)
    pv.rot(rig,'LeftForeArm',(1,0,0),-46)
    pv.rot(rig,'Head',(0,0,1),23)
    shot('pose',26)
    pv.model_pose(rig)
    sc.cycles.use_denoising=False
    sc.cycles.samples=3
    for ob in sc.objects:
        if ob.type=='LIGHT': ob.hide_render=True
    bs.inputs['Base Color'].default_value=(0,0,0,1)
    bs.inputs['Specular IOR Level'].default_value=0
    bg=next(node for node in sc.world.node_tree.nodes if node.type=='BACKGROUND')
    bg.inputs[0].default_value=(1,1,1,1)
    bg.inputs[1].default_value=4
    shot('black',0)

for label in args:
    if label in files: shoot(label)
