// run_lab.py bu parçayı yalnız izole kopyada LilithR07.cs sonuna ekler.
public static partial class AstralGameplayPlaytest
{
    static Transform Joint10(GameObject model,string name) =>
        model.GetComponentsInChildren<Transform>(true).First(t=>t.name=="mixamorig:"+name);

    // Ölçeği yalnız bir kez, dik ve hareketsiz ağdan ölç. Skinned bounds animasyon payı içerir.
    static GameObject Mount10(string id,Transform parent)
    {
        var mount=new GameObject(id);
        mount.transform.SetParent(parent,false);
        var actor=R7Make(id,mount.transform);
        if(id=="rig" || id=="r10")
            actor.transform.localRotation=Quaternion.Euler(0,90,0)*actor.transform.localRotation;
        float low=float.PositiveInfinity,high=float.NegativeInfinity;
        int triangles=0;
        foreach(var r in actor.GetComponentsInChildren<Renderer>())
        {
            Mesh mesh;
            if(r is SkinnedMeshRenderer skin)
            {
                mesh=skin.sharedMesh;
                Check(id+"/skin",skin.bones.Length==skin.sharedMesh.bindposes.Length);
            }
            else mesh=r.GetComponent<MeshFilter>().sharedMesh;
            for(int i=0;i<mesh.subMeshCount;i++) triangles+=(int)mesh.GetIndexCount(i)/3;
            var m=mount.transform.worldToLocalMatrix*r.localToWorldMatrix;
            foreach(var p in mesh.vertices)
            {
                float y=m.MultiplyPoint3x4(p).y;
                low=Mathf.Min(low,y);
                high=Mathf.Max(high,y);
            }
        }
        report[id+"Triangles"]=triangles;
        report[id+"Height"]=high-low;
        if(!(high>low)) throw new Exception("Geçersiz boy "+id);
        Check(id+"/mesh",triangles>0 && (id!="r10" || Mathf.Abs(high-low-.9815f)<.005f));
        float scale=1.9f/(high-low);
        actor.transform.localScale*=scale;
        actor.transform.localPosition=Vector3.down*(scale*low);
        return mount;
    }

    // CH-R09'un açık kollarını ve bacaklarını ham pozun eklem yönlerine getir.
    // İskelet uzunlukları, omuz aralığı ve ağ korunur.
    static Action Match10(GameObject model,GameObject reference)
    {
        Action apply=null;
        foreach(string side in new[]{"Left","Right"})
        foreach(var pair in new[]{("Arm","ForeArm"),("ForeArm","Hand"),("UpLeg","Leg"),("Leg","Foot")})
        {
            var a=Joint10(model,side+pair.Item1);
            var b=Joint10(model,side+pair.Item2);
            var from=Joint10(reference,side+pair.Item1);
            var to=Joint10(reference,side+pair.Item2);
            apply+=()=>a.rotation=Quaternion.FromToRotation(b.position-a.position,to.position-from.position)*a.rotation;
        }
        return apply;
    }

    static IEnumerator R10Scenario()
    {
        report["schema"]="tb.lilith-r10/1";
        report["gpu"]=SystemInfo.graphicsDeviceName;
        yield return Until(()=>Player()!=null && SaveManager.Instance!=null && RoomManager.Instance!=null,20);
        keepAlive=true;
        yield return StartRoom("Room_01.asset",null);
        AstralGameplayLook.SetWanted(true);
        yield return Until(()=>AstralGameplayLook.IsOpen && IsoStage.ActiveCamera!=null,8);
        yield return Seconds(.6);
        var cam=IsoStage.ActiveCamera;
        report["camera"]=cam.name;
        report["fov"]=cam.fieldOfView;
        var root=new GameObject("Review10").transform;
        var ids=new[]{"tripo","r09","p2","glb","rig","r10"};
        var models=ids.Select(id=>Mount10(id,root)).ToArray();
        Match10(models[1],models[4])();
        foreach(var model in models) model.SetActive(false);
        var at=Player().transform.position;
        at.z=Iso3DSettings.DepthForY(at.y);
        root.SetPositionAndRotation(at,Iso3DSettings.Tilt);
        root.position=root.TransformPoint(-2.6f,0,-1.8f);
        root.localRotation*=Quaternion.Euler(0,155,0);
        yield return null;
        foreach(var model in models)
        {
            model.SetActive(true);
            R7Snap(cam,model.name+"-game",1920,1080);
            model.SetActive(false);
        }
        Object.DontDestroyOnLoad(root.gameObject);
        SceneManager.LoadScene("Hub");
        yield return Until(()=>HubManager.Instance!=null && SceneManager.GetActiveScene().name=="Hub",20);
        yield return Seconds(.75);
        Check("test",DevSession.EnterTest(DevProfileKind.GercekKopya,out string why),why);
        yield return Until(()=>HubManager.Instance!=null && SceneManager.GetActiveScene().name=="Hub",15);
        yield return Seconds(.75);
        Check("lab",DevAssetLab.Enter(out why),why);
        yield return Seconds(.7);
        var stage=DevAssetLab.Stage;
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
            cam.transform.SetPositionAndRotation(stage.Pivot.TransformPoint(0,height,-5),stage.Pivot.rotation);
            cam.orthographicSize=size;
        }
        root.SetParent(stage.Pivot,false);
        root.localPosition=Vector3.zero;
        foreach(var model in models)
        {
            model.SetActive(true);
            foreach(var shot in new[]{("front",180),("side",90),("back",0),("face",180),("torso",165)})
            {
                root.localRotation=Quaternion.Euler(0,shot.Item2,0);
                if(shot.Item1=="face") View(1.70f,.28f);
                else if(shot.Item1=="torso") View(1.33f,.43f);
                else View(.95f,1.06f);
                yield return null;
                R7Snap(cam,model.name+"-"+shot.Item1,1080,shot.Item1=="face" || shot.Item1=="torso"?1080:1440);
            }
            model.SetActive(false);
        }
        Object.Destroy(root.gameObject);
        yield return null;
        View(.96f,1.17f);
        yield return Motion10(cam,stage.Pivot);
        Check("senaryoBitti",true);
    }

    static IEnumerator Motion10(Camera cam,Transform pivot)
    {
        int frame=0;
        const int fps=24;
        report["fps"]=fps;
        foreach(var name in new[]{"Idle","Pause","Finish","CombatIdle","Talk"})
        {
            var root=new GameObject("Motion10").transform;
            root.SetParent(pivot,false);
            var targets=new[]{"r09","rig","r10"}.Select(id=>Mount10(id,root)).ToArray();
            var driver=R7Make("r09",root);
            foreach(var r in driver.GetComponentsInChildren<Renderer>()) r.enabled=false;
            var path="Assets/_Project/Art/Generated/Animations/Npc/Npc_Lilith_"+name+".fbx";
            var clip=AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
            var input=R8Avatar(driver);
            // İki farklı dinlenme pozunun farkını avatar kurulurken kemik dönüşleriyle al.
            // Bağ noktalarına ve ölçeklere dokunma.
            var nativePose=Match10(targets[1],targets[0]);
            var alternatePose=Match10(targets[2],targets[0]);
            nativePose();
            alternatePose();
            var avatars=targets.Select(t=>R8Avatar(t.transform.GetChild(0).gameObject)).ToArray();
            if(!input || !input.isValid || avatars.Any(a=>!a || !a.isHuman || !a.isValid)) throw new Exception("Avatar "+name);
            var reader=new HumanPoseHandler(input,driver.transform);
            var writers=targets.Select((t,i)=>new HumanPoseHandler(avatars[i],t.transform.GetChild(0))).ToArray();
            var animator=R7Driver(driver,ref clip,name);
            var driverRoot=animator.transform;
            var pos=driverRoot.localPosition;
            var rot=driverRoot.localRotation;
            var scale=driverRoot.localScale;
            var preview=new DevClipPreview { Loop=false };
            if(!preview.Play(animator,clip,out string error)) throw new Exception(error);
            HumanPose pose=new HumanPose();
            var elbows=targets.Select(t=>Joint10(t,"RightForeArm")).ToArray();
            var heads=targets.Select(t=>Joint10(t,"Head")).ToArray();
            void ApplyPose()
            {
                driverRoot.SetLocalPositionAndRotation(pos,rot);
                driverRoot.localScale=scale;
                reader.GetHumanPose(ref pose);
                if(pose.muscles.Any(x=>float.IsNaN(x) || float.IsInfinity(x))) throw new Exception("Kas "+name);
                foreach(var writer in writers) writer.SetHumanPose(ref pose);
                // Kas aktarımından sonra farklı yerel eksenlerin salınımını eşle.
                // Yalnız yön aktarılır, Humanoid burulması ve her karakterin kemik boyları korunur.
                nativePose();
                alternatePose();
            }
            ApplyPose();
            for(int i=0;i<3;i++)
            {
                var t=targets[i];
                R9FaceCamera(t,root,name=="Talk"?0:8);
                var hip=root.InverseTransformPoint(Joint10(t,"Hips").position);
                t.transform.localPosition=new Vector3((i-1)*1.38f-hip.x,1.01f-hip.y,-hip.z);
            }
            // Gerçek saat ile tam oynatım. PNG yazımı bu geçişi yavaşlatmaz.
            var first=elbows.Concat(heads).Select(t=>t.rotation).ToArray();
            float[] delta=new float[3];
            int samples=0;
            double start=Time.realtimeSinceStartupAsDouble,last=start;
            while(preview.Time<preview.Length)
            {
                yield return null;
                double now=Time.realtimeSinceStartupAsDouble;
                preview.Tick((float)(now-last));
                last=now;
                ApplyPose();
                samples++;
                for(int i=0;i<3;i++)
                    delta[i]=Mathf.Max(delta[i],Quaternion.Angle(first[i],elbows[i].rotation),Quaternion.Angle(first[i+3],heads[i].rotation));
            }
            report[name+"Live"]=samples;
            report[name+"Seconds"]=clip.length;
            report[name+"Elapsed"]=last-start;
            for(int i=0;i<3;i++)
                Check(name+"/"+targets[i].name,samples>1 && delta[i]>.001f,delta[i]);
            // Aynı sürücüden kare atlamadan, klibin gerçek süresinde video.
            int n=Mathf.Max(2,Mathf.RoundToInt(clip.length*fps));
            report[name+"Frames"]=n;
            for(int k=0;k<n;k++)
            {
                preview.SetTime(k/(float)fps);
                ApplyPose();
                yield return null;
                R7Snap(cam,"frame"+(frame++).ToString("D4"),1536,864,0);
            }
            preview.Dispose();
            reader.Dispose();
            foreach(var writer in writers) writer.Dispose();
            foreach(var avatar in avatars) Object.Destroy(avatar);
            Object.Destroy(input);
            Object.Destroy(root.gameObject);
            yield return null;
        }
        report["frames"]=frame;
    }
}
