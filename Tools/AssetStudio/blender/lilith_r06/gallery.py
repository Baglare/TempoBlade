"""Yalnız yerel Lilith karşılaştırması. Önce tek renk, sonra aynı koşullarda materyalli."""
import sys, subprocess, json, hashlib
from pathlib import Path
from math import cos, pi
import bpy, bmesh
here=Path(__file__).resolve().parent
sys.path.insert(0,str(here.parent))
import char_preview as pv
root=here.parents[3]
out=root/'Docs/AssetStudio/CH-R06'
art=root/'ArtSource/Characters'
args=sys.argv[sys.argv.index('--')+1:]
files={'r05':art/'CH-R05/Lilith.blend','r06':art/'CH-R06/Lilith.blend','cage':art/'CH-R06/Sculpt.blend'}
def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

def relaxed(rig):
    pv.model_pose(rig)
    for side,s in [('Left',1),('Right',-1)]:
        pv.rot(rig,side+'Arm',(0,1,0),-4*s)
        pv.rot(rig,side+'Hand',(0,1,0),-28*s)
        pv.rot(rig,side+'Hand',(1,0,0),28)

def shoot(label):
    dest=out/label
    dest.mkdir(exist_ok=True,parents=True)
    src=files[label]
    bpy.ops.wm.open_mainfile(filepath=str(src))
    rig=bpy.data.objects['Human.rig']
    relaxed(rig)
    sc=pv.scene_setup(5,bg=(.042,.035,.066))
    devices=[d.name for d in bpy.context.preferences.addons['cycles'].preferences.devices if d.use]
    print('GPU',devices,flush=True)
    assert devices and sc.cycles.device=='GPU'
    sc.cycles.max_bounces=4
    sc.cycles.denoiser='OPTIX'
    sc.cycles.use_denoising=True
    sc.render.use_persistent_data=True
    sc.view_settings.view_transform='AgX'
    sc.view_settings.exposure=.14
    sc.render.film_transparent=False
    for name,power in [('Key',138),('Fill',28),('KeyBack',204),('RimL',94)]:
        bpy.data.objects[name].data.energy=power
    def shot(n,y,face=False,pitch=0):
        pv.view(n,y,(0,-.04,1.747) if face else (0,0,.96),
                .444 if face else 2.09,str(dest),(864,864) if face else (864,1024),pitch)
    if 'quick' in args:
        shot('face',17,True,-5)
        shot('profile',82,True)
        shot('front',0)
        shot('back',180)
        shot('turn',35)
        shot('side',90)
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
            weights=None if ob.parent_type=="BONE" else max(abs(sum(g.weight for g in v.groups)-1) for v in ob.data.vertices))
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
        pv.view('%02d'%i,i*30,(0,0,.96),2.09,str(dest),(472,560))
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
        hand=rig.pose.bones['mixamorig:LeftHand']
        pv.view('grip',46,hand.head.lerp(hand.tail,.86),.38,str(dest),(744,744),-8)
        pv.view('grip2',-54,rig.pose.bones['mixamorig:RightHand'].head.lerp(rig.pose.bones['mixamorig:RightHand'].tail,.86),.39,str(dest),(744,744),6)
        if label=='r06':
            shape=next(o for o in sc.objects if o.name.startswith("01 ")).data.shape_keys.key_blocks
            for name in ('Smirk','Speak','Focus'):
                shape[name].value=.62
                shot(name,17,True,-5)
                shape[name].value=0
            for o in sc.objects:
                if o.type=='MESH': o.hide_render=not o.name.startswith('Dagger_')
            for s,side in [(-1,'Right'),(1,'Left')]:
                ob=bpy.data.objects['Dagger_'+side]
                saved=ob.matrix_world.copy()
                from mathutils import Matrix
                ob.matrix_world=Matrix.Translation((s*.103,0,.77))
                if s<0: first=(ob,saved)
            pv.view('weapons',0,(0,0,.94),.68,str(dest),(724,892))
            ob.matrix_world=saved
            first[0].matrix_world=first[1]
            for o in sc.objects:
                if o.type=='MESH': o.hide_render=False
        motion=root/'Library/CH-R06'/label
        motion.mkdir(exist_ok=True,parents=True)
        sc.cycles.samples=5
        for i in ([24] if 'stills' in args else range(48)):
            relaxed(rig)
            t=(1-cos(i*pi/24))/2
            pv.rot(rig,'LeftArm',(1,0,0),32*t)
            pv.rot(rig,'RightUpLeg',(1,0,0),-26*t)
            pv.rot(rig,'RightLeg',(1,0,0),38*t)
            pv.rot(rig,'LeftForeArm',(1,0,0),-46*t)
            pv.rot(rig,'Head',(0,0,1),23*t)
            for key,amount in [('HairLong_1',10),('HairLong_2',12),('HairLong_3',9),('HairF_1',-5),
                               ('CoatB_A_1',7),('CoatB_C_1',7),('CoatB_B_2',9),('TabardF_2',-6)]:
                pv.rot(rig,key,(0,1,0),amount*(1-cos((i-5)*pi/24))*.5)
            pv.rot(rig,'TabardF_1',(1,0,0),-14*t)
            pv.rot(rig,'SkirtL_B_1',(1,0,0),-16*t)
            if i==24:
                shot('move',26)
                shot('swing',166)
            if 'stills' in args: continue
            pv.view('%02d'%i,26,(0,0,.96),2.09,str(motion),(690,818))
            pv.view('rear%02d'%i,166,(0,0,.96),2.09,str(motion),(690,818))
        if 'stills' not in args:
            subprocess.run(['ffmpeg','-v','error','-y','-framerate','12','-i',str(motion/'%02d.png'),
                        '-framerate','12','-i',str(motion/'rear%02d.png'),'-filter_complex','hstack=inputs=2',
                        '-frames:v','48','-pix_fmt','yuv420p','-crf','15',str(dest/'motion.mp4')],check=True)
        relaxed(rig)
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
    if label=='r06':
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
    relaxed(rig)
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
