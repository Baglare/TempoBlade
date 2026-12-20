// Yalnızca kayıt ve ürün adı ayrılmış Asset Studio kopyasına, run_lab.py ile yüklenir.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class AstralGameplayPlaytest
{
    const string R7 = "Assets/ResearchR07/";
    const string R7Shots = "Library/ResearchR07/";
    static readonly bool Premium = Environment.GetCommandLineArgs().Contains("-tbR08");
    static readonly bool RuntimePilot = Environment.GetCommandLineArgs().Contains("-tbR09");
    static readonly string[] R7Ids = RuntimePilot ? new[]{"tripo","r08","p2","r09"} : Premium ? new[]{"r07","r06","tripo","r08"} : new[] { "r05", "r06", "tripo", "r07" };

    public static void StartR07()
    {
        if (!Application.isBatchMode || Unsafe()!=null || !Environment.GetCommandLineArgs().Contains("-tbLilithR07"))
            throw new InvalidOperationException("İzole araştırma kopyası gerekiyor");
        Directory.CreateDirectory(R7Shots);
        foreach(var file in Directory.GetFiles(R7,"*.png"))
        {
            var t=(TextureImporter)AssetImporter.GetAtPath(file.Replace('\\','/'));
            bool srgb=file.EndsWith("_BaseColor.png") || file.EndsWith("_Emission.png");
            if(!t || t.sRGBTexture!=srgb || (t.textureType==TextureImporterType.NormalMap)!=file.EndsWith("_Normal.png"))
                throw new Exception("Doku ayarı yanlış "+file);
        }
        StartBatch();
    }

    static Material R7Lit(string name,string atlas)
    {
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit")) {name=name};
        foreach(var pair in new[] { ("_BaseMap","BaseColor"), ("_MetallicGlossMap","MRA"), ("_BumpMap","Normal"), ("_EmissionMap","Emission") })
        {
            if (pair.Item2=="Emission" && (RuntimePilot || atlas=="R08" || atlas=="Relic" || atlas=="Source")) continue;
            var path=R7+atlas+"_"+pair.Item2+".png";
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!tex || tex.width!=(RuntimePilot || Premium && (atlas=="Source" || atlas=="R08") ? 4096 : 2048)) throw new InvalidOperationException(path);
            m.SetTexture(pair.Item1,tex);
        }
        m.SetFloat("_Smoothness",name=="R05_Visage"?.72f:name=="R05_Silk"?.83f:1);
        m.SetFloat("_BumpScale",name=="R05_Visage"?.55f:name.StartsWith("R07_")?.64f:1);
        m.SetFloat("_Metallic",1);
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.EnableKeyword("_NORMALMAP");
        if(atlas=="Detail" || atlas=="T_Lilith")
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor",Color.white*(atlas=="Detail"?.6f:.82f));
        }
        return m;
    }

    static void R7Weapons(GameObject go, Material mat, string prefix="")
    {
        if (!HeroWeaponSocket.MeasureSockets(go.transform,out var right,out var left,out var message))
            throw new InvalidOperationException(message);
        foreach(string side in new[]{"Right","Left"})
        {
            var main=side=="Right";
            var hand=go.GetComponentsInChildren<Transform>().First(t=>t.name.EndsWith(side+"Hand"));
            var socket=new GameObject(main?HeroWeaponSocket.RightSocketName:HeroWeaponSocket.LeftSocketName).transform;
            socket.SetParent(hand,false);
            var pose=main?right:left;
            socket.SetLocalPositionAndRotation(pose.position,pose.rotation);
            var weapon=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(R7+prefix+"Dagger_"+side+".fbx"));
            var points=weapon.GetComponentsInChildren<Transform>();
            Transform Pt(string key)=>points.First(t=>t.name==key);
            var grip=Pt("Grip");
            var z=(Pt("BladeTip").position-grip.position).normalized;
            var x=Vector3.ProjectOnPlane(Pt("EdgeRef").position-Pt("BladeBase").position,z).normalized;
            var inv=Quaternion.Inverse(Quaternion.LookRotation(z,Vector3.Cross(z,x)));
            var position=inv*(weapon.transform.position-grip.position);
            var rot=inv*weapon.transform.rotation;
            weapon.transform.SetParent(socket,false);
            weapon.transform.SetLocalPositionAndRotation(position,rot);
            var visual=weapon.AddComponent<WeaponVisual>();
            visual.weaponId="research_"+go.name;
            visual.role=main?"main":"off";
            visual.bladeBase=Pt("BladeBase");
            visual.bladeTip=Pt("BladeTip");
            visual.renderers=weapon.GetComponentsInChildren<Renderer>();
            foreach(var r in visual.renderers) r.sharedMaterial=mat;
            Check("grip/"+side,Vector3.Distance(grip.position,socket.position)<.001f &&
                Mathf.Abs(Vector3.Distance(grip.position,Pt("BladeTip").position)-.462f)<.003f);
        }
    }

    static GameObject R7Make(string id,Transform parent)
    {
        string file=id=="r06" ? "Assets/StudioReview/Lilith_R06/Lilith_R06.prefab" : R7+id+".fbx";
        var model=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(file),parent,false);
        model.name="ch_npc_"+id;
        model.transform.localPosition=Vector3.zero;
        if(id=="tripo" || id=="p2" || id=="glb")
        {
            // Tek ağlı kaynakta eksen düzeltmesi FBX kökünde kalabilir.
            var mount=new GameObject("ch_npc_"+id);
            mount.transform.SetParent(parent,false);
            model.transform.SetParent(mount.transform,false);
            if(Premium) model.transform.localRotation=Quaternion.Euler(0,90,0)*model.transform.localRotation;
            var bounds=model.GetComponentsInChildren<Renderer>()[0].bounds;
            mount.transform.localScale=Vector3.one*(1.905f/bounds.size.y);
            model=mount;
        }
        var mats=new Dictionary<string,Material>();
        Material Map(Material m)
        {
            if(id=="r06") return m;
            string name=id=="tripo"?"Raw":m.name;
            string atlas=id=="r09"?"R09":id=="p2" || id=="rig" || id=="glb"?"P2":id=="r08"?"R08":id=="r05"?"T_Lilith":id=="tripo" || id=="r10"?"Source":name=="R07_Relic"?"Relic":"Detail";
            if(!mats.ContainsKey(name)) mats[name]=R7Lit(name,atlas);
            return mats[name];
        }
        foreach(var r in model.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterials=r.sharedMaterials.Select(Map).ToArray();
            if(r is SkinnedMeshRenderer skin) skin.updateWhenOffscreen=true;
        }
        if(id=="r07") R7Weapons(model,mats["R07_Detail"],Premium?"Old":"");
        if(id=="r08" || id=="r09") R7Weapons(model,mats.Values.First(),RuntimePilot && id=="r08"?"Old":"");
        Iso3DLayer.ApplyRecursively(model);
        var anim=model.GetComponent<Animator>();
        if(anim) anim.enabled=false;
        return model;
    }

    static void R7Snap(Camera cam,string name,int w=800,int h=1120,int warm=1)
    {
        var result=AssetStudioCapture.CaptureCamera(cam,w,h,R7Shots+name+".png",warm);
        if(name.StartsWith("frame") && result.ok) return;
        Check("capture/"+name,result.ok && result.lumaStdDev>.004,result.error??result.method);
    }

    static Avatar R8Avatar(GameObject actor)
    {
        var nodes=actor.GetComponentsInChildren<Transform>();
        var bones=new List<HumanBone>();
        for(int i=0;i<HumanTrait.BoneCount;i++)
        {
            string human=HumanTrait.BoneName[i];
            string joint=human.Replace(" ","").Replace("UpperArm","Arm").Replace("LowerArm","ForeArm")
                .Replace("UpperLeg","UpLeg").Replace("LowerLeg","Leg").Replace("Toes","ToeBase");
            if(human=="Chest") joint="Spine1";
            if(human=="UpperChest") joint="Spine2";
            var t=nodes.FirstOrDefault(n=>n.name=="mixamorig:"+joint);
            if(t) bones.Add(new HumanBone{humanName=human,boneName=t.name,limit=new HumanLimit{useDefaultValues=true}});
        }
        var desc=new HumanDescription{human=bones.ToArray(),skeleton=nodes.Select(t=>new SkeletonBone{
            name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray(),
            upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,armStretch=.05f,legStretch=.05f};
        var avatar=AvatarBuilder.BuildHumanAvatar(actor,desc);
        report["humanBones"]=bones.Count;
        report["humanValid"]=avatar && avatar.isHuman && avatar.isValid;
        if(avatar && avatar.isValid && avatar.isHuman)
        {
            using(var handler=new HumanPoseHandler(avatar,actor.transform))
            {
                HumanPose pose=new HumanPose();
                handler.GetHumanPose(ref pose);
                report["humanMuscles"]=pose.muscles.Length;
                Check("humanoidPose",pose.muscles.Length==HumanTrait.MuscleCount && pose.muscles.All(v=>!float.IsNaN(v) && !float.IsInfinity(v)));
            }
        }
        return avatar;
    }

    static IEnumerator R7Scenario()
    {
        report["schema"]=RuntimePilot?"tb.lilith-r09/1":Premium?"tb.lilith-r08/1":"tb.lilith-r07/1";
        report["gpu"]=SystemInfo.graphicsDeviceName;
        report["resolution"]=Screen.width+"x"+Screen.height;
        yield return Until(()=>Player()!=null && SaveManager.Instance!=null && RoomManager.Instance!=null,20);
        keepAlive=true;
        yield return StartRoom("Room_01.asset",null);
        AstralGameplayLook.SetWanted(true);
        yield return Until(()=>AstralGameplayLook.IsOpen && IsoStage.ActiveCamera!=null,8);
        yield return Seconds(.6);
        Camera cam=IsoStage.ActiveCamera;
        if (!cam || !AstralGameplayLook.IsOpen || cam.orthographic) throw new Exception("IsoStage yok");
        report["camera"]=cam.name;
        report["fov"]=cam.fieldOfView;
        report["position"]=cam.transform.position.ToString("F4");
        report["angles"]=cam.transform.eulerAngles.ToString("F3");
        var root=new GameObject("R07");
        // Boyut, IsoStage eğiminden önce dik modelde ölçülür.
        var models=R7Ids.Select(id=>R7Make(id,root.transform)).ToArray();
        foreach(var actor in models)
        {
            var renderers=actor.GetComponentsInChildren<Renderer>();
            var skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>();
            var meshes=renderers.Select(r=>r is SkinnedMeshRenderer s?s.sharedMesh:r.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var id=actor.name;
            report[id+"Triangles"]=meshes.Sum(m=>Enumerable.Range(0,m.subMeshCount).Sum(j=>(int)m.GetIndexCount(j)/3));
            Check(id+"/uv",meshes.All(m=>m.vertexCount>0 && m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)));
            var materials=renderers.SelectMany(r=>r.sharedMaterials).Distinct().ToArray();
            report[id+"Materials"]=materials.Length;
            if(id==(RuntimePilot?"ch_npc_r09":"ch_npc_r08")) Object.Destroy(R8Avatar(actor));
            if(RuntimePilot)
            {
                report[id+"Vertices"]=meshes.Sum(m=>m.vertexCount);
                report[id+"BlendShapes"]=meshes.Sum(m=>m.blendShapeCount);
                report[id+"Skins"]=skins.Length;
                report[id+"Bones"]=skins.SelectMany(s=>s.bones).Distinct().Count();
            }
            Check(id+"/pbr",materials.All(m=>m && m.shader.isSupported && m.GetTexture("_BaseMap") &&
                m.GetTexture("_BumpMap") && m.GetTexture("_MetallicGlossMap")),string.Join(",",materials.Select(m=>m.name)));
            if(!id.EndsWith("tripo") && !id.EndsWith("p2"))
                Check(id+"/bind",skins.Length>0 && skins.All(s=>s.bones.Length==s.sharedMesh.bindposes.Length && s.bones.All(b=>b!=null)),skins.Length);
            actor.SetActive(false);
        }
        var at=Player().transform.position;
        at.z=Iso3DSettings.DepthForY(at.y);
        root.transform.SetPositionAndRotation(at,Iso3DSettings.Tilt);
        foreach(var actor in models)
        {
            actor.transform.localPosition=new Vector3(-2.6f,0,-1.8f);
            actor.transform.localRotation=Quaternion.Euler(0,155,0);
        }
        yield return null;
        report["gameFrame"]=Time.frameCount;
        for(int i=0;i<models.Length;i++)
        {
            models[i].SetActive(true);
            R7Snap(cam,R7Ids[i]+"-game",1920,1080);
            models[i].SetActive(false);
        }
        if(RuntimePilot)
        {
            var rt=RenderTexture.GetTemporary(1920,1080,24);
            var saved=cam.targetTexture;
            cam.targetTexture=rt;
            foreach(int i in new[]{-1,0,1,2,3,4,5,6})
            {
                var actor=i<0?null:models[Math.Min(i,3)];
                if(actor) actor.SetActive(true);
                var skins=actor?actor.GetComponentsInChildren<SkinnedMeshRenderer>():Array.Empty<SkinnedMeshRenderer>();
                string key=i<0?"empty":i==4?"speak":i==5?"moving":i==6?"control":R7Ids[i];
                if(i==6) actor.SetActive(false);
                var watch=new List<float>();
                var cpu=new List<double>();
                var gpu=new List<double>();
                var timings=new FrameTiming[1];
                DevClipPreview motion=null;
                Transform[] measured=null;
                Quaternion[] initial=null;
                float maxChange=0;
                if(i==5)
                {
                    string path="Assets/_Project/Art/Generated/Animations/Npc/Npc_Lilith_CombatIdle.fbx";
                    var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
                    var hip=actor.GetComponentsInChildren<Transform>().First(t=>t.name=="mixamorig:Hips");
                    string prefix=AnimationUtility.CalculateTransformPath(hip,actor.transform);
                    var mapped=new AnimationClip { name="CombatIdle",frameRate=clip.frameRate };
                    foreach(var b in AnimationUtility.GetCurveBindings(clip))
                    {
                        int index=b.path.IndexOf("mixamorig:Hips",StringComparison.Ordinal);
                        if(index<0 || b.type!=typeof(Transform)) continue;
                        mapped.SetCurve(prefix+b.path.Substring(index+"mixamorig:Hips".Length),b.type,b.propertyName,AnimationUtility.GetEditorCurve(clip,b));
                    }
                    mapped.EnsureQuaternionContinuity();
                    if(!actor.TryGetComponent<Animator>(out var anim)) anim=actor.AddComponent<Animator>();
                    anim.enabled=true;
                    anim.avatar=null;
                    anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                    anim.Rebind();
                    motion=new DevClipPreview();
                    if(!motion.Play(anim,mapped,out string reason)) throw new Exception(reason);
                    measured=actor.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("mixamorig:")).ToArray();
                }
                double last=0;
                for(int k=-8;k<24;k++)
                {
                    if(i==4 || i==5)
                    {
                        foreach(var skin in skins)
                            if(skin.sharedMesh.blendShapeCount>0) skin.SetBlendShapeWeight(0,40+35*Mathf.Sin(k*.6f));
                        if(i==5)
                        {
                            motion.SetNormalized((k+8)/32f);
                            if(initial==null) initial=measured.Select(t=>t.localRotation).ToArray();
                            for(int j=0;j<measured.Length;j++)
                                maxChange=Mathf.Max(maxChange,Quaternion.Angle(initial[j],measured[j].localRotation));
                        }
                    }
                    FrameTimingManager.CaptureFrameTimings();
                    yield return null;
                    double now=Time.realtimeSinceStartupAsDouble;
                    if(k>=0)
                    {
                        watch.Add((float)((now-last)*1000));
                        if(FrameTimingManager.GetLatestTimings(1,timings)>0)
                        {
                            if(timings[0].cpuFrameTime>0) cpu.Add(timings[0].cpuFrameTime);
                            if(timings[0].gpuFrameTime>0) gpu.Add(timings[0].gpuFrameTime);
                        }
                    }
                    last=now;
                }
                if(i==5)
                {
                    report["movingMaxJointDegrees"]=maxChange;
                    Check("CombatIdle/game",maxChange>.001f,maxChange);
                    R7Snap(cam,"r09-combat",1920,1080);
                    motion.Dispose();
                }
                report[key+"FrameMs"]=watch.ToArray();
                report[key+"CPU"]=cpu.ToArray();
                report[key+"GPU"]=gpu.ToArray();
                if(actor) actor.SetActive(false);
            }
            report["target"]="1920x1080";
            cam.targetTexture=saved;
            RenderTexture.ReleaseTemporary(rt);
        }
        else
        // Ardışık oyun kareleri. PNG yazımı ve ilk 6 ısınma karesi hariç.
        foreach(int i in (Premium?new[]{-1,0,1,2,3}:new[]{-1,1,3}))
        {
            if(i>=0) models[i].SetActive(true);
            for(int k=0;k<6;k++) yield return null;
            var times=new List<float>();
            double last=Time.realtimeSinceStartupAsDouble;
            for(int k=0;k<24;k++)
            {
                yield return null;
                double now=Time.realtimeSinceStartupAsDouble;
                times.Add((float)((now-last)*1000));
                last=now;
            }
            report[(i<0?"empty":R7Ids[i])+"FrameMs"]=times.ToArray();
            if(i>=0) models[i].SetActive(false);
        }
        Object.Destroy(root);
        SceneManager.LoadScene("Hub");
        yield return Until(()=>HubManager.Instance!=null && SceneManager.GetActiveScene().name=="Hub",20);
        yield return Seconds(.75);
        Check("test",DevSession.EnterTest(DevProfileKind.GercekKopya,out string why),why);
        yield return Until(()=>HubManager.Instance!=null && SceneManager.GetActiveScene().name=="Hub",15);
        yield return Seconds(.75);
        Check("lab",DevAssetLab.Enter(out why),why);
        yield return Seconds(.7);
        var stage=DevAssetLab.Stage;
        if(stage==null) yield break;
        DevModeRoot.Instance.SetOpen(false);
        stage.enabled=false;
        cam=stage.Cam;
        cam.rect=new Rect(0,0,1,1);
        cam.backgroundColor=new Color(.115f,.099f,.151f);
        cam.orthographic=true;
        stage.Pivot.Find("LabGround")?.gameObject.SetActive(false);
        var lamp=stage.transform.Find("LabLight").GetComponent<Light>();
        lamp.transform.rotation=stage.Pivot.rotation*Quaternion.Euler(34,-33,0);
        lamp.color=new Color(1,.89f,.81f);
        lamp.intensity=1.39f;
        var rim=new GameObject("SilverRim").AddComponent<Light>();
        rim.type=LightType.Directional;
        rim.intensity=1.12f;
        rim.color=new Color(.62f,.71f,1);
        rim.transform.rotation=stage.Pivot.rotation*Quaternion.Euler(28,137,0);
        RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.52f,.5f,.6f);
        void View(float height,float size)
        {
            cam.transform.SetPositionAndRotation(stage.Pivot.TransformPoint(new Vector3(0,height,-5)),stage.Pivot.rotation);
            cam.orthographicSize=size;
        }
        root=new GameObject("R07Stand");
        models=R7Ids.Select(id=>R7Make(id,root.transform)).ToArray();
        root.transform.SetParent(stage.Pivot,false);
        foreach(var m in models) m.SetActive(false);
        var grey=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        grey.SetColor("_BaseColor",new Color(.69f,.66f,.72f));
        var wire=new Material(Shader.Find("Hidden/CH-R07/Wire"));
        for(int i=0;i<models.Length;i++)
        {
            var go=models[i];
            var id=R7Ids[i];
            go.SetActive(true);
            View(.96f,1.055f);
            foreach(var shot in new[]{("front",180),("side",90),("back",0),("turn",145)})
            {
                go.transform.localRotation=Quaternion.Euler(0,shot.Item2,0);
                yield return null;
                R7Snap(cam,id+"-"+shot.Item1);
            }
            go.transform.localRotation=Quaternion.Euler(0,180,0);
            yield return null;
            View(1.723f,.257f);
            R7Snap(cam,id+"-face",960,960);
            if(Premium)
            {
                View(1.48f,.48f);
                go.transform.localRotation=Quaternion.Euler(0,32,0);
                yield return null;
                R7Snap(cam,id+"-hair",1120,1120);
                go.transform.localRotation=Quaternion.Euler(0,164,0);
                View(1.28f,.38f);
                yield return null;
                R7Snap(cam,id+"-armor",1120,1120);
                go.transform.localRotation=Quaternion.Euler(0,180,0);
                go.transform.localRotation=Quaternion.Euler(0,135,0);
                View(id=="tripo"?.8f:1.105f,.49f);
                yield return null;
                R7Snap(cam,id+"-hands",2000,1100);
            }
            View(.96f,1.055f);
            var rs=go.GetComponentsInChildren<Renderer>();
            var save=rs.Select(r=>r.sharedMaterials).ToArray();
            foreach(var mat in new[]{grey,wire})
            {
                foreach(var r in rs) r.sharedMaterials=Enumerable.Repeat(mat,r.sharedMaterials.Length).ToArray();
                R7Snap(cam,id+(mat==grey?"-clay":"-wire"),1000,1400);
            }
            for(int j=0;j<rs.Length;j++) rs[j].sharedMaterials=save[j];
            R7Stride(go,id);
            yield return null;
            R7Snap(cam,id+"-stride");
            go.SetActive(false);
        }
        foreach(var go in models) Object.Destroy(go);
        yield return null;
        View(1.02f,1.24f);
        yield return R7Motion(cam,root.transform);
        Check("senaryoBitti",true);
    }
    // Kaynakta animasyon yok. Üç rig üzerinde aynı sabit adım pozu, orijinal için yalnız yön.
    static void R7Stride(GameObject go,string id)
    {
        if(id=="tripo" || id=="p2") return;
        var all=go.GetComponentsInChildren<Transform>();
        Transform Joint(string name)=>all.First(t=>t.name.EndsWith(":"+name));
        void Aim(string bone,string child,float x,float y,float z)
        {
            var b=Joint(bone);
            var axis=go.transform.TransformDirection(new Vector3(x,y,z).normalized);
            b.rotation=Quaternion.FromToRotation(Joint(child).position-b.position,axis)*b.rotation;
        }
        go.transform.localRotation=Quaternion.Euler(0,151,0);
        Aim("RightUpLeg","RightLeg",.08f,-.91f,.4f);
        Aim("RightLeg","RightFoot",.08f,-1,.03f);
        Aim("LeftUpLeg","LeftLeg",-.12f,-1,-.36f);
        Aim("LeftLeg","LeftFoot",-.08f,-1,-.42f);
        Aim("RightArm","RightForeArm",.42f,-1,-.12f);
        Aim("RightForeArm","RightHand",.48f,-1,-.05f);
        Aim("LeftArm","LeftForeArm",-.4f,-1,.15f);
        Aim("LeftForeArm","LeftHand",-.47f,-1,.18f);
        Joint("Head").rotation=go.transform.rotation*Quaternion.Euler(-14,0,0)*Quaternion.Inverse(go.transform.rotation)*Joint("Head").rotation;
    }

    // Yalnız inceleme kökünün yönünü ayarla. Eklem dönüşlerine dokunma.
    static void R9FaceCamera(GameObject actor,Transform parent,float yaw)
    {
        var joints=actor.GetComponentsInChildren<Transform>();
        Vector3 Arm(string side)=>joints.First(t=>t.name=="mixamorig:"+side+"Arm").position;
        var across=Vector3.ProjectOnPlane(Arm("Right")-Arm("Left"),parent.up);
        var desired=parent.TransformDirection(Quaternion.Euler(0,yaw,0)*Vector3.left);
        actor.transform.rotation=Quaternion.AngleAxis(Vector3.SignedAngle(across,desired,parent.up),parent.up)*actor.transform.rotation;
    }

    static Animator R7Driver(GameObject driver,ref AnimationClip clip,string name)
    {
        var animator=driver.GetComponent<Animator>();
        if(animator) { animator.enabled=false; animator.avatar=null; }
        GameObject target=driver;
        if(clip.isHumanMotion) throw new InvalidOperationException("Generic gerekli "+name);
        var sources=driver.GetComponentsInChildren<Transform>();
        var first=AnimationUtility.GetCurveBindings(clip).First(b=>b.path.Contains("Hips"));
        var hip=sources.First(t=>t.name=="mixamorig:Hips");
        if(!sources.Any(t=>t.Find(first.path)!=null))
        {
            // FBX tek köke indirgendiğinde yalnız ortak iskeletin bağlama önekini düzelt.
            string prefix=AnimationUtility.CalculateTransformPath(hip,driver.transform);
            var mapped=new AnimationClip { name=name,frameRate=clip.frameRate };
            foreach(var b in AnimationUtility.GetCurveBindings(clip))
            {
                int index=b.path.IndexOf("mixamorig:Hips",StringComparison.Ordinal);
                if(index<0 || b.type!=typeof(Transform)) continue;
                var mappedPath=prefix+b.path.Substring(index+"mixamorig:Hips".Length);
                mapped.SetCurve(mappedPath,b.type,b.propertyName,AnimationUtility.GetEditorCurve(clip,b));
            }
            mapped.EnsureQuaternionContinuity();
            clip=mapped;
        }
        else target=sources.First(t=>t.Find(first.path)!=null).gameObject;
        if(!target.TryGetComponent(out animator)) animator=target.AddComponent<Animator>();
        animator.avatar=null;
        Check(name+"/generic",!clip.isHumanMotion && clip.length>0,first.path);
        animator.enabled=true;
        animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        animator.Rebind();
        return animator;
    }

    static IEnumerator R7Motion(Camera cam,Transform parent)
    {
        const string hero="Animations/AstralV2/Hero/Hero_DualBlades_";
        const string npc="Generated/Animations/Npc/Npc_Lilith_";
        var paths=new[]{npc+"Idle","Animations/AstralV2/Enemy/Enemy_Assassin_Walk",
                        hero+"Run",hero+"LTR",npc+"Talk"};
        if(Premium) paths=new[]{npc+"Idle",npc+"Pause",npc+"Finish",npc+"CombatIdle",npc+"Talk"};
        int count=0;
        for(int i=0;i<paths.Length;i++)
        {
            var go=R7Make(RuntimePilot?"r09":Premium?"r08":"r07",parent);
            go.transform.localRotation=Quaternion.Euler(0,i==4?165:142,0);
            var skins=go.GetComponentsInChildren<SkinnedMeshRenderer>();
            var path=paths[i].StartsWith("Animations/")?R7+"Motion/"+Path.GetFileName(paths[i])+".fbx":"Assets/_Project/Art/"+paths[i]+".fbx";
            var clip=AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
            string name=Path.GetFileNameWithoutExtension(path);
            report["clip"+i]=name;
            var driver=go;
            Avatar input=null,output=null,third=null;
            HumanPoseHandler reader=null,writer=null,other=null;
            HumanPose pose=new HumanPose();
            GameObject tripoRig=null;
            float muscleDelta=0;
            float[] firstPose=null;
            if(RuntimePilot)
            {
                driver=Object.Instantiate(go,parent,false);
                foreach(var r in driver.GetComponentsInChildren<Renderer>()) r.enabled=false;
                input=R8Avatar(driver);
                output=R8Avatar(go);
                reader=new HumanPoseHandler(input,driver.transform);
                writer=new HumanPoseHandler(output,go.transform);
                tripoRig=R7Make("rig",parent);
                tripoRig.transform.localRotation=go.transform.localRotation*Quaternion.Euler(0,90,0)*tripoRig.transform.localRotation;
                tripoRig.transform.localScale*=1.90f/tripoRig.GetComponentInChildren<Renderer>().bounds.size.y;
                third=R8Avatar(tripoRig);
                report["tripoAvatar"]=third && third.isHuman && third.isValid;
                if(third && third.isValid && third.isHuman)
                    other=new HumanPoseHandler(third,tripoRig.transform);
                tripoRig.SetActive(false);
            }
            var transforms=go.GetComponentsInChildren<Transform>();
            var elbow=transforms.First(t=>t.name.EndsWith("RightForeArm"));
            var knee=transforms.First(t=>t.name.EndsWith("LeftLeg"));
            var head=transforms.First(t=>t.name.EndsWith("Head"));
            var animator=R7Driver(driver,ref clip,name);
            var target=animator.gameObject;
            var pos=target.transform.localPosition;
            var rot=target.transform.localRotation;
            var scale=target.transform.localScale;
            var preview=new DevClipPreview();
            if(!preview.Play(animator,clip,out string error)) throw new Exception(error);
            var before=elbow.rotation;
            var leg=knee.rotation;
            var skull=head.rotation;
            var delta=0f;
            float maxWrist=-10;
            var wrist=transforms.First(t=>t.name.EndsWith("RightHand"));
            var boundsMax=0f;
            var probe=new Mesh();
            bool valid=true;
            var flex=transforms.Where(t=>t.name.StartsWith("HairLong_") || t.name.StartsWith("TabardF_")).ToArray();
            var hipCentre=transforms.First(t=>t.name.EndsWith(":Hips"));
            var otherKnee=transforms.First(t=>t.name.EndsWith(":RightLeg"));
            var rest=flex.Select(t=>t.localRotation).ToArray();
            var face=skins.FirstOrDefault(s=>Enumerable.Range(0,s.sharedMesh.blendShapeCount).Any(j=>s.sharedMesh.GetBlendShapeName(j).EndsWith("Speak")));
            int speech=!face?-1:Enumerable.Range(0,face.sharedMesh.blendShapeCount).First(j=>face.sharedMesh.GetBlendShapeName(j).EndsWith("Speak"));
            if(Premium && i==4) Check("Speak",speech>=0);
            for(int k=0;k<30;k++)
            {
                float phase=k/30f;
                preview.SetNormalized(phase);
                target.transform.localPosition=pos;
                target.transform.localRotation=rot;
                target.transform.localScale=scale;
                if(RuntimePilot)
                {
                    reader.GetHumanPose(ref pose);
                    if(firstPose==null) firstPose=(float[])pose.muscles.Clone();
                    for(int j=0;j<pose.muscles.Length;j++)
                        muscleDelta=Mathf.Max(muscleDelta,Mathf.Abs(firstPose[j]-pose.muscles[j]));
                    writer.SetHumanPose(ref pose);
                    if(k==0) R9FaceCamera(go,parent,i==4?0:14);
                    if(k==13 && other!=null)
                    {
                        go.SetActive(false);
                        tripoRig.SetActive(true);
                        other.SetHumanPose(ref pose);
                        R9FaceCamera(tripoRig,parent,i==4?0:14);
                        R7Snap(cam,"rig-"+i,960,960);
                        tripoRig.SetActive(false);
                        go.SetActive(true);
                    }
                }
                if(i==4 && speech>=0) face.SetBlendShapeWeight(speech,52*Mathf.Abs(Mathf.Sin(phase*15.708f)));
                float reach=Mathf.Max(go.transform.InverseTransformVector(knee.position-hipCentre.position).z,
                                      go.transform.InverseTransformVector(otherKnee.position-hipCentre.position).z);
                for(int j=0;j<flex.Length;j++)
                {
                    float wave=(i==2?5:2)*Mathf.Sin(phase*6.283f-.6f*j);
                    flex[j].localRotation=rest[j]*Quaternion.Euler(wave,0,0);
                    if(flex[j].name=="TabardF_1")
                        flex[j].rotation=Quaternion.AngleAxis(-Mathf.Clamp((reach-.08f)*90,0,36),go.transform.right)*flex[j].rotation;
                }
                yield return null;
                maxWrist=Mathf.Max(maxWrist,parent.InverseTransformPoint(wrist.position).y-parent.InverseTransformPoint(head.position).y);
                delta=Mathf.Max(delta,Quaternion.Angle(before,elbow.rotation),Quaternion.Angle(leg,knee.rotation),Quaternion.Angle(skull,head.rotation));
                if(k%10==0)
                {
                    foreach(var skin in skins)
                    {
                        skin.BakeMesh(probe);
                        var size=Vector3.Scale(probe.bounds.size,skin.transform.lossyScale).magnitude;
                        valid &= probe.vertexCount==skin.sharedMesh.vertexCount && size>0 && size<3.8f;
                        boundsMax=Mathf.Max(size,boundsMax);
                    }
                }
                R7Snap(cam,"frame"+count.ToString("D3"),960,960,0);
                count++;
            }
            if(!Premium && (i==1 || i==2)) Check(name+"/wrist",maxWrist<0,maxWrist);
            Check(name+"/motion",delta>.001f,delta);
            Check(name+"/bake",valid,boundsMax);
            if(RuntimePilot)
            {
                report["muscleDelta"+i]=muscleDelta;
                Check(name+"/muscleTransfer",muscleDelta>.00001f && delta>.001f,muscleDelta);
                reader.Dispose();
                writer.Dispose();
                other?.Dispose();
                Object.Destroy(input);
                Object.Destroy(output);
                if(third) Object.Destroy(third);
                Object.Destroy(driver);
                Object.Destroy(tripoRig);
            }
            preview.Dispose();
            Object.Destroy(probe);
            Object.Destroy(go);
            yield return null;
        }
        report["frames"]=count;
    }
}
