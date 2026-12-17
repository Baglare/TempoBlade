"""CH-08. Aynı pozun 12 gerçek 3B dönüşü, 45° ve referans aynı OptiX karesinde.
Sabit güneşler, paralel izdüşüm. Ek ışık saçılmasını önlemek için dolaylı sekme kapalı.
"""
import sys
import os
import math
from pathlib import Path
import subprocess
import json
import bpy
from mathutils import Matrix, Vector
sys.path.insert(0,str(Path(__file__).resolve().parent))
from ch_gallery import JOB, read, write, sha, pv, load, SOURCE, ART, VIEWS


def evaluated_meshes(objects):
    graph = bpy.context.evaluated_depsgraph_get()
    meshes = []
    for o in objects:
        if not o.hide_render:
            me = bpy.data.meshes.new_from_object(o.evaluated_get(graph),depsgraph=graph)
            me.transform(o.matrix_world)
            meshes.append(me)
        o.hide_render = True
    return meshes


def previous(base, form):
    with bpy.data.libraries.load(str(SOURCE/"Base"/(base+".blend")),link=False) as (src,dst):
        dst.objects = src.objects
    objects = [o for o in dst.objects if o.type in ("ARMATURE","MESH")]
    for o in objects:
        bpy.context.scene.collection.objects.link(o)
    m = read(ART/base/(base+".char.json"))
    mods = {v["name"]:v for v in m["modules"]}
    for o in objects:
        if o.type=="MESH":
            mod = mods[o.name.rsplit(".",1)[0]]
            o.hide_render = not (form in mod["forms"] and mod["tierMin"]==0)
    pv.model_pose(next(o for o in objects if o.type=="ARMATURE"))
    return evaluated_meshes([o for o in objects if o.type=="MESH"])


def shoot(row):
    name = row["id"]
    path = SOURCE / "Review" / (name+".blend")
    dest = JOB / "after" / name
    dest.mkdir(exist_ok=True,parents=True)
    digest = sha(path)
    stamp = dest/"orbit.json"
    if stamp.exists() and read(stamp)["sha"]==digest and read(stamp).get("renderer")=="OptiX6":
        return
    rig, objs = load(path)
    pv.model_pose(rig)
    sc = pv.scene_setup(6, bg=(.023,.024,.038))
    devices = [d.name for d in bpy.context.preferences.addons["cycles"].preferences.devices if d.use]
    assert devices and sc.cycles.device=="GPU"
    sc.cycles.max_bounces = 0
    sc.cycles.use_denoising = True
    sc.cycles.denoiser = "OPTIX"
    sc.render.image_settings.color_mode = "RGB"
    sc.render.image_settings.compression = 8
    sc.render.use_persistent_data = True
    for o in list(bpy.data.objects):
        if o.type=="LIGHT":
            bpy.data.objects.remove(o,do_unlink=True)
    for pos,power,color in [((.5,-1,.8),3.0,(1,.93,.89)), ((-.8,-1,.1),1.6,(.75,.81,1)),
                            ((-.25,1,.62),2.85,(.96,.84,1)), ((1,.42,.2),1.6,(.6,.38,1))]:
        data = bpy.data.lights.new("CH","SUN")
        data.energy = power
        data.color = color
        data.use_shadow = False
        light = bpy.data.objects.new("CH",data)
        sc.collection.objects.link(light)
        light.rotation_euler = Vector(pos).to_track_quat("Z","Y").to_euler()
    cur = evaluated_meshes(objs)
    prev = previous(row["technical"]["base"],row["technical"]["variant"].get("form","base"))
    points = [v.co for m in cur+prev for v in m.vertices]
    radius = max(math.hypot(v.x,v.y) for v in points)
    lo,hi = min(v.z for v in points),max(v.z for v in points)
    height = max(2.28,1.08*(hi-lo),2.1*radius*560/448)
    width = height*.8
    for i,angle in enumerate(VIEWS[:13]+[0,45,180]):
        shift = Vector(((i%4-1.5)*width,0,(1.5-i//4)*height-(hi+lo)*.5))
        for me in (cur if i<13 else prev):
            ob = bpy.data.objects.new("Pose",me)
            sc.collection.objects.link(ob)
            ob.matrix_world = Matrix.Translation(shift) @ Matrix.Rotation(-math.radians(angle),4,"Z")
    pv.view("sheet",0,(0,0,0),height*4,str(dest),(1344,1680),dist=12)
    # Orijinal 3B çekimi kayıpsız olarak hücrelerine ayır.
    movie = dest/"orbit.mp4"
    subprocess.run(["ffmpeg","-v","error","-y","-i",str(dest/"sheet.png"),"-vf","untile=4x4",
                    "-fps_mode","passthrough","-start_number","0",str(dest/"%02d.png")],check=True)
    subprocess.run(["ffmpeg","-v","error","-y","-framerate","6","-i",str(dest/"%02d.png"),
                    "-frames:v","12","-pix_fmt","yuv420p","-crf","15",str(movie)],check=True)
    probe = json.loads(subprocess.check_output(["ffprobe","-v","error","-select_streams","v:0",
                       "-show_entries","stream=duration,nb_frames","-of","json",str(movie)]))["streams"][0]
    assert int(probe["nb_frames"])==12 and float(probe["duration"])==2
    subprocess.run(["ffmpeg","-v","error","-y","-i",str(movie),"-start_number","0",
                    str(dest/"turn%02d.png")],check=True)
    if name.startswith(("ch_edge_","ch_i26_","ch_npc_")) or row["technical"]["variant"].get("phase"):
        for ob in list(sc.objects):
            if ob.type=="MESH":
                ob.hide_render = True
        for me in cur:
            sc.collection.objects.link(bpy.data.objects.new("Face",me))
        pv.view("face",12,(0,-.04,1.747),.47 if name.startswith(("ch_npc_","ch_edge_","ch_i26_","ch_heroine")) else .694,
                str(dest),(560,560))
    write(stamp,dict(sha=digest,movie=sha(movie),gpu=devices,blender=bpy.app.version_string,scale=height,renderer="OptiX6",
                     views=VIEWS[:13],limits=[lo,hi],seam="330→0",**probe))
    print("ORBIT",name,devices,flush=True)


if __name__=="__main__":
    targets = sys.argv[sys.argv.index("--")+2:]
    for folder in sorted((JOB/"export").glob("ch_*/row.json")):
        row = read(folder)
        if not targets or row["id"][3:] in targets:
            shoot(row)
