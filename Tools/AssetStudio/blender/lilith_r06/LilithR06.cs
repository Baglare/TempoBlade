// Geçici Editor derlemesi. Yalnız izole Asset Studio kopyası içindir.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class AstralGameplayPlaytest
{
    const string PilotDir = "Assets/StudioReview/Lilith_R06/";
    const string Previous = "Assets/R06Pilot/";
    const string PilotShots = "Library/R06Proof/";

    public static void StartLilithR06()
    {
        if (!Application.isBatchMode || Unsafe()!=null || !Environment.GetCommandLineArgs().Contains("-tbLilithR06"))
            throw new InvalidOperationException("CH-R06 yalnızca izole oyun kopyasında çalışır.");
        PrepareMaps(Previous, "R05_");
        PrepareMaps(PilotDir, "R06_");
        var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PilotDir+"Lilith.fbx"));
        go.name="Lilith_R06";
        AssignMaps(go,PilotDir);
        if (!HeroWeaponSocket.MeasureSockets(go.transform,out var right,out var left,out var message))
            throw new InvalidOperationException(message);
        Debug.Log(message);
        foreach (string side in new [] {"Right","Left"})
        {
            bool main=side=="Right";
            var hand=go.GetComponentsInChildren<Transform>().First(t=>t.name.EndsWith(side+"Hand"));
            var socket=new GameObject(main ? HeroWeaponSocket.RightSocketName : HeroWeaponSocket.LeftSocketName).transform;
            socket.SetParent(hand,false);
            var pose=main ? right : left;
            socket.SetLocalPositionAndRotation(pose.position,pose.rotation);
            var handle=new GameObject("WPN_Lilith_"+side);
            var weapon=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PilotDir+"Dagger_"+side+".fbx"));
            AssignMaps(weapon,PilotDir);
            var all=weapon.GetComponentsInChildren<Transform>();
            Transform Point(string name) => all.First(p=>p.name==name);
            var grip=Point("Grip");
            var tip=Point("BladeTip");
            var start=Point("BladeBase");
            var edge=Point("EdgeRef");
            var z=(tip.position-grip.position).normalized;
            var x=Vector3.ProjectOnPlane(edge.position-start.position,z).normalized;
            var inv=Quaternion.Inverse(Quaternion.LookRotation(z,Vector3.Cross(z,x)));
            var p=inv*(weapon.transform.position-grip.position);
            var rotation=inv*weapon.transform.rotation;
            weapon.transform.SetParent(handle.transform,false);
            weapon.transform.SetLocalPositionAndRotation(p,rotation);
            var v=handle.AddComponent<WeaponVisual>();
            v.weaponId="lilith_r06";
            v.role=main ? "main" : "off";
            v.bladeTip=tip;
            v.bladeBase=start;
            v.renderers=weapon.GetComponentsInChildren<Renderer>();
            if (grip.position.magnitude>.0002f || Mathf.Abs(tip.position.z-.46166f)>.002f)
                throw new InvalidOperationException("Hançer ölçeği veya tutuşu hatalı "+tip.position);
            var prefab=PrefabUtility.SaveAsPrefabAsset(handle,PilotDir+handle.name+".prefab");
            Object.DestroyImmediate(handle);
            PrefabUtility.InstantiatePrefab(prefab,socket);
        }
        if (!PrefabUtility.SaveAsPrefabAsset(go,PilotDir+"Lilith_R06.prefab"))
            throw new InvalidOperationException("Prefab üretilemedi");
        Object.DestroyImmediate(go);
        StartBatch();
    }

    static void AssignMaps(GameObject go,string dir)
    {
        foreach(var r in go.GetComponentsInChildren<Renderer>(true))
            r.sharedMaterials=r.sharedMaterials.Select(m=>AssetDatabase.LoadAssetAtPath<Material>(dir+m.name+".mat")
                ?? throw new InvalidOperationException(m.name)).ToArray();
    }

    static void PrepareMaps(string dir,string prefix)
    {
        foreach(string channel in new[]{"BaseColor","MRA","Normal","Emission"})
        {
            var ti=(TextureImporter)AssetImporter.GetAtPath(dir+"T_Lilith_"+channel+".png");
            ti.textureType=channel=="Normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture=channel=="BaseColor" || channel=="Emission";
            ti.alphaIsTransparency=false;
            ti.maxTextureSize=2048;
            ti.textureCompression=TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }
        foreach (string name in new[] { "Surface", "Visage", "Silk" })
        {
            string path = dir + prefix + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var create = mat == null;
            if (create) mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            foreach (var pair in new[] { ("_BaseMap","BaseColor"), ("_MetallicGlossMap","MRA"), ("_BumpMap","Normal"), ("_EmissionMap","Emission") })
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "T_Lilith_" + pair.Item2 + ".png");
                if (tex == null) throw new FileNotFoundException(pair.Item2);
                mat.SetTexture(pair.Item1,tex);
            }
            mat.SetFloat("_Smoothness", name=="Visage" ? .72f : name=="Silk" ? .83f : 1);
            mat.SetFloat("_BumpScale", name=="Visage" ? .55f : 1);
            mat.SetFloat("_Metallic",1);
            mat.SetColor("_EmissionColor",Color.white*.82f);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.EnableKeyword("_NORMALMAP");
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            if (create) AssetDatabase.CreateAsset(mat,path);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
        }
    }

    static IEnumerator LilithR06()
    {
        report["schema"]="tb.lilith-r06/1";
        var camera=IsoStage.ActiveCamera;
        if (camera == null || !AstralGameplayLook.IsOpen || camera.orthographic)
            throw new InvalidOperationException("IsoStage kamerası bulunamadı");
        report["camera"]=camera.name;
        report["fov"]=camera.fieldOfView;
        report["position"]=camera.transform.position.ToString("F4");
        report["angles"]=camera.transform.eulerAngles.ToString("F3");
        var root=new GameObject("R06");
        Vector3 at=Player().transform.position;
        at.z=Iso3DSettings.DepthForY(at.y);
        root.transform.SetPositionAndRotation(at,Iso3DSettings.Tilt);
        var clip=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Generated/Animations/Npc/Npc_Lilith_Talk.fbx")
            .OfType<AnimationClip>().First(c=>!c.name.StartsWith("__preview__"));
        var models=new [] { ("r05",Previous+"Lilith.fbx"),("r06",PilotDir+"Lilith_R06.prefab") };
        var objs=models.Select(m=>Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(m.Item2),root.transform,false)).ToArray();
        Directory.CreateDirectory(PilotShots);
        for (int i=0;i<models.Length;i++)
        {
            var go=objs[i];
            go.transform.localPosition=new Vector3(-3,0,-2);
            go.transform.localRotation=Quaternion.Euler(0,155,0);
            Iso3DLayer.ApplyRecursively(go);
            var animator=go.GetComponent<Animator>();
            if (animator!=null) { animator.enabled=false; animator.avatar=null; }
            var skins=go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var skin in skins) skin.updateWhenOffscreen=true;
            if (i==0) AssignMaps(go,Previous);
            else
            {
                var weapons=go.GetComponentsInChildren<WeaponVisual>();
                Check("ikiSilah",weapons.Length==2 && weapons.All(w=>w.bladeTip!=null && w.bladeBase!=null));
                Check("mimik",skins.Sum(s=>s.sharedMesh.blendShapeCount)>=3);
                report["daggerTriangles"]=go.GetComponentsInChildren<MeshFilter>().Sum(m=>
                    Enumerable.Range(0,m.sharedMesh.subMeshCount).Sum(j=>(int)m.sharedMesh.GetIndexCount(j)/3));
            }
            string id=models[i].Item1;
            Check(id+"/bind",skins.Length>0 && skins.All(r=>r.bones.Length==r.sharedMesh.bindposes.Length && r.bones.All(b=>b!=null)));
            Check(id+"/material",skins.All(r=>r.sharedMaterials.All(m=>m!=null)),string.Join(",",skins.SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Select(m=>m.name).Distinct()));
            report[id+"Triangles"]=skins.Sum(s=>Enumerable.Range(0,s.sharedMesh.subMeshCount).Sum(j=>(int)s.sharedMesh.GetIndexCount(j)/3));
            report[id+"Skins"]=skins.Length;
            go.SetActive(false);
        }
        yield return null;
        report["frame"]=Time.frameCount;
        report["clip"]=clip.name;
        report["clipLength"]=clip.length;
        for (int i=0;i<models.Length;i++)
        {
            var go=objs[i];
            var id=models[i].Item1;
            go.SetActive(true);
            var hand=go.GetComponentsInChildren<Transform>().First(t=>t.name.EndsWith("LeftHand"));
            var elbow=go.GetComponentsInChildren<Transform>().First(t=>t.name.EndsWith("RightForeArm"));
            var before=elbow.rotation;
            var preview=new DevClipPreview();
            var meshes=go.GetComponentsInChildren<SkinnedMeshRenderer>();
            byte[] prior=null;
            var initial=go.transform.localPosition;
            var rotation=go.transform.localRotation;
            var size=go.transform.localScale;
            var screen=camera.WorldToViewportPoint(hand.position);
            report[id+"Hand"]=screen.ToString("F4");
            var first=AnimationUtility.GetCurveBindings(clip).First(b=>b.path.Contains("Hips"));
            var target=go;
            if (go.transform.Find(first.path)==null)
                target=go.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.Find(first.path)!=null)?.gameObject ?? go;
            report[id+"Path"]=first.path+" @ "+target.name;
            foreach (float t in new[] {-1f,.1f,.51f})
            {
                if(t>=0)
                {
                    if (t==.1f)
                    {
                        if (!target.TryGetComponent<Animator>(out var anim)) anim=target.AddComponent<Animator>();
                        anim.enabled=true;
                        anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                        anim.Rebind();
                        if (!preview.Play(anim,clip,out var error)) throw new InvalidOperationException(error);
                    }
                    preview.SetNormalized(t);
                    go.transform.localPosition=initial;
                    go.transform.localRotation=rotation;
                    go.transform.localScale=size;
                }
                var view=t<0?"game":t<.4f?"talk1":"talk2";
                if (t==.1f) before=elbow.rotation;
                if (t==.51f) Check(id+"/talk",Quaternion.Angle(elbow.rotation,before)>.0001f,Quaternion.Angle(elbow.rotation,before));
                // Aynı oyun karesinde GPU deri önbelleği önceki pozu kullanabiliyor.
                // Konuşmada gerçek kemik pozunu BakeMesh ile dondur, sahneye kaydetme.
                var frozen=new System.Collections.Generic.List<GameObject>();
                if (t>=0)
                {
                    foreach (var renderer in meshes)
                    {
                        var mesh=new Mesh();
                        renderer.BakeMesh(mesh);
                        var child=new GameObject("Pose");
                        child.layer=renderer.gameObject.layer;
                        child.transform.SetParent(renderer.transform,false);
                        child.AddComponent<MeshFilter>().sharedMesh=mesh;
                        child.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
                        renderer.enabled=false;
                        frozen.Add(child);
                    }
                }
                string file=PilotShots+id+"-"+view+".png";
                var image=AssetStudioCapture.CaptureCamera(camera,1920,1080,file,1);
                var current=File.ReadAllBytes(file);
                if (prior!=null) Check(id+"/"+view+"/pixels",!current.SequenceEqual(prior));
                prior=current;
                foreach (var child in frozen)
                {
                    child.SetActive(false);
                    Object.Destroy(child.GetComponent<MeshFilter>().sharedMesh);
                    Object.Destroy(child);
                }
                foreach(var renderer in meshes) renderer.enabled=true;
                Check(id+"/"+view,image.ok && image.lumaStdDev>.004f,image.error??image.method);
            }
            preview.Dispose();
            go.SetActive(false);
        }
        Object.Destroy(root);
        Check("senaryoBitti",true);
    }
}
