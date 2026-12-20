// Yalnızca run_hub.py ile izole Asset Studio kopyasında derlenir.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static partial class AstralGameplayPlaytest
{
    const string R11Dir = "Library/LilithR11/";
    const string R11Legacy = "TempoBlade.CH11.Legacy";

    static void R11Snap(Camera cam,string id,int w=1920,int h=1080)
    {
        var shot=AssetStudioCapture.CaptureCamera(cam,w,h,R11Dir+id+".png",id.StartsWith("f-")?0:1);
        if(!id.StartsWith("f-") || !shot.ok) Check("capture/"+id,shot.ok && shot.lumaStdDev>.004,shot.error);
    }

    static IEnumerator R11Perf(Camera cam,string name)
    {
        var target=RenderTexture.GetTemporary(1920,1080,24);
        var old=cam.targetTexture;
        var timings=new FrameTiming[1];
        var ms=new List<double>();
        var gpu=new List<double>();
        double last=0;
        cam.targetTexture=target;
        for(int i=-10;i<40;i++)
        {
            FrameTimingManager.CaptureFrameTimings();
            yield return null;
            double now=Time.realtimeSinceStartupAsDouble;
            if(i>=0)
            {
                ms.Add(1000*(now-last));
                if(FrameTimingManager.GetLatestTimings(1,timings)>0 && timings[0].gpuFrameTime>0)
                    gpu.Add(timings[0].gpuFrameTime);
            }
            last=now;
        }
        Check(name+"/1080",cam.pixelWidth==1920 && cam.pixelHeight==1080 && cam.isActiveAndEnabled,cam.pixelWidth);
        cam.targetTexture=old;
        RenderTexture.ReleaseTemporary(target);
        report[name+"Ms"]=ms.ToArray();
        report[name+"Gpu"]=gpu.ToArray();
    }

    static IEnumerator R11Hub()
    {
        report["schema"]="tb.lilith-hub/1";
        report["gpu"]=SystemInfo.graphicsDeviceName;
        Directory.CreateDirectory(R11Dir);
        yield return Until(()=>Player() && SaveManager.Instance,20);
        Check("sandbox",DevSession.IsTest && DevSession.Kind==DevProfileKind.Bagimsiz && Unsafe()==null);
        if (!DevSession.IsTest || DevSession.Kind!=DevProfileKind.Bagimsiz || Unsafe()!=null) yield break;
        keepAlive=true;
        SceneManager.LoadScene("Hub");
        yield return Until(()=>HubManager.Instance && Player() && IliskiService.Data!=null,15);
        yield return Seconds(.8);
        AstralGameplayLook.SetWanted(true);
        yield return Until(()=>AstralHub.Current && AstralHub.Current.Modern && IsoStage.ActiveCamera,8);
        yield return Seconds(.9);
        var cam=IsoStage.ActiveCamera;
        Check("realHub",SceneManager.GetActiveScene().name=="Hub" && AstralHub.Current.Modern && cam);
        report["camera"]=cam.name;
        report["fov"]=cam.fieldOfView;
        report["lodBias"]=QualitySettings.lodBias;
        var state=IliskiService.Data.Get(NpcIds.Lilith);
        Check("storyGate",state.unlocked==(HubNpc.Find(NpcIds.Lilith)!=null));
        state.unlocked=true;
        SessionState.SetBool(R11Legacy,true);
        HubNpc.SpawnAll(SceneManager.GetActiveScene());
        var npc=HubNpc.Find(NpcIds.Lilith);
        PlacePlayer((Vector2)npc.transform.position+new Vector2(1.2f,-.30f));
        SnapHubCamera();
        yield return Seconds(1);
        Check("legacy",!npc.Body.GetComponentInChildren<LODGroup>());
        var controller=npc.Body.animator.runtimeAnimatorController;
        R11Snap(cam,"before");
        yield return R11Perf(cam,"before");
        SessionState.EraseBool(R11Legacy);
        Object.Destroy(npc.gameObject);
        yield return null;
        HubNpc.SpawnAll(SceneManager.GetActiveScene());
        npc=HubNpc.Find(NpcIds.Lilith);
        var body=npc.Body;
        var lod=body.GetComponentInChildren<LODGroup>();
        Check("integrated",lod && body.HasCloth && body.animator.runtimeAnimatorController==controller &&
              body.renderers.Length==3 && body.renderers.Select(r=>r.sharedMaterial).Distinct().Count()==1);
        if(!lod) yield break;
        Check("clips",new[]{"Idle","Talk","Act","CombatIdle","Pause","Down","Run"}.All(body.Has));
        var bones=lod.GetComponentsInChildren<Transform>().GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
        var skins=body.renderers.Cast<SkinnedMeshRenderer>().ToArray();
        report["triangles"]=skins.Select(s=>(int)s.sharedMesh.GetIndexCount(0)/3).ToArray();
        Check("rig",skins.All(s=>s.bones.All(t=>t && t.IsChildOf(lod.transform)) && s.bones.Length==s.sharedMesh.bindposes.Length));
        yield return Seconds(1);
        R11Snap(cam,"after");
        yield return R11Perf(cam,"auto");
        report["visible"]=skins.Select(s=>s.isVisible?1:0).ToArray();
        for(int i=0;i<3;i++)
        {
            lod.ForceLOD(i);
            yield return R11Perf(cam,"lod"+i);
        }
        lod.ForceLOD(-1);
        var mark=npc.GetComponent<HubInteractable>();
        Check("interact",mark.interactionType==HubInteractable.InteractionType.TalkNpc &&
            Vector2.Distance(Player().transform.position,npc.transform.position)<=mark.interactionRadius);
        AstralSliceInputRig.Tap(UnityEngine.InputSystem.Key.E);
        yield return Until(()=>NpcDialoguePanel.IsOpen,1);
        Check("talkE",NpcDialoguePanel.IsOpen && NpcDialoguePanel.Current.npc==NpcIds.Lilith);
        if(!NpcDialoguePanel.IsOpen) npc.Talk();
        yield return Seconds(.3);
        Check("talkState",body.Playing=="Talk",body.Playing);
        NpcDialoguePanel.Close();
        yield return Seconds(.35);
        Check("idleReturn",body.Playing=="Idle",body.Playing);
        state.injuredThroughDay=IliskiService.DayIndex+1;
        npc.Refresh(true);
        yield return null;
        Check("injury",body.Playing=="Down" && body.Tint.r<1,body.Playing);
        state.injuredThroughDay=-1;
        npc.Refresh(true);
        yield return Seconds(.5);
        var root=body.transform;
        var close=new GameObject("R11 Lens",typeof(Camera)).GetComponent<Camera>();
        close.enabled=false;
        int idx=(int)typeof(Iso3DCamera).GetMethod("FindUniversalRendererIndex",Hidden).Invoke(null,null);
        if(idx>=0) close.GetUniversalAdditionalCameraData().SetRenderer(idx);
        close.clearFlags=CameraClearFlags.SolidColor;
        close.backgroundColor=new Color(.105f,.085f,.14f);
        close.cullingMask=1<<30;
        foreach(var r in skins) r.gameObject.layer=30;
        var lamp=new GameObject("Studio").AddComponent<Light>();
        lamp.type=LightType.Directional;
        lamp.cullingMask=1<<30;
        lamp.intensity=1.45f;
        lamp.color=new Color(1,.92f,.87f);
        lamp.transform.rotation=Quaternion.LookRotation(root.TransformDirection(new Vector3(-.5f,-.5f,-1)));
        close.orthographic=true;
        void View(float yaw,float height,float size)
        {
            Vector3 focus=root.TransformPoint(0,height,.075f);
            close.transform.position=focus+root.TransformDirection(Quaternion.Euler(0,yaw,0)*Vector3.forward)*5;
            close.transform.LookAt(focus,root.up);
            close.orthographicSize=size;
        }
        // Kopya yalnız bağ pozundaki uç ve kabza noktalarını el uzayına taşır.
        var bind=Object.Instantiate(Resources.Load<GameObject>("Iliski/LilithR11/Lilith"),root,false);
        bind.SetActive(false);
        bind.transform.localRotation=lod.transform.localRotation;
        bind.transform.localScale=lod.transform.localScale;
        Transform B(string part)=>bones["mixamorig:"+part];
        var hand=bind.GetComponentsInChildren<Transform>(true).First(t=>t.name=="mixamorig:RightHand");
        float sign=Mathf.Sign(root.InverseTransformPoint(hand.position).x);
        Vector3 Point(float x,float y,float z)=>hand.InverseTransformPoint(root.TransformPoint(new Vector3(sign*x,y,z)*(1.9f/.98153f)));
        var grip=Point(.158f,.459f,.014f);
        var tip=Point(.2825f,.2801f,.1013f);
        Object.Destroy(bind);
        float forearm=10,blade=10;
        View(0,.95f,1.08f);
        yield return null;
        for(int i=0;i<3;i++)
        {
            lod.ForceLOD(i);
            View(0,.95f,1.08f);
            R11Snap(close,"full"+i,900,1200);
            View(0,1.684f,.286f);
            R11Snap(close,"face"+i,900,900);
            View(170,1.06f,1.05f);
            R11Snap(close,"back"+i,900,1200);
        }
        lod.ForceLOD(0);
        npc.enabled=false;
        Time.captureDeltaTime=1f/24;
        var mane=bones["Mane1"];
        var train=bones["TrainL1"];
        var initialHair=mane.localRotation;
        var initialCloth=train.localRotation;
        float hair=0,cloth=0;
        int frame=0;
        foreach(var take in new[]{("Idle",24),("Talk",66),("Pause",30),("CombatIdle",24),("Act",20),("Talk",48)})
        {
            if(take.Item1=="Act" || take.Item1=="Pause") body.PlayOnce(take.Item1);
            else body.SetBase(take.Item1);
            bool playing=false;

            for(int i=0;i<take.Item2;i++)
            {
                yield return null;
                var info=body.animator.GetCurrentAnimatorStateInfo(0);
                playing|=info.IsName(take.Item1);
                if(take.Item1=="Talk")
                    forearm=Mathf.Min(forearm,Gap(B("LeftForeArm").position,B("LeftHand").position,
                        B("Spine").position,B("Spine2").position));
                if(take.Item1=="Act")
                {
                    Transform wrist=B("RightHand");
                    var a=wrist.TransformPoint(grip);
                    var b=wrist.TransformPoint(tip);
                    blade=Mathf.Min(blade,Gap(a,b,B("LeftForeArm").position,B("LeftHand").position),
                        Gap(a,b,B("RightForeArm").position,wrist.position));
                }
                hair=Mathf.Max(hair,Quaternion.Angle(initialHair,mane.localRotation));
                cloth=Mathf.Max(cloth,Quaternion.Angle(initialCloth,train.localRotation));
                float yaw=frame>=164?Mathf.Lerp(125,212,(frame-164)/47f):frame<90?Mathf.Lerp(-14,32,frame/89f):12;
                View(yaw,1.0f,1.08f);
                R11Snap(close,"f-"+frame.ToString("D3"),1152,1080);
                if(frame==62 || frame==152)
                {
                    View(frame==62?-75:70,1.13f,1.05f);
                    close.transform.position+=root.forward*.30f;
                    R11Snap(close,"side"+frame,1000,1050);
                    if(frame==152)
                    {
                        for(int detail=0;detail<3;detail++)
                        {
                            lod.ForceLOD(detail);
                            R11Snap(close,"strike"+detail,1000,1050);
                        }
                        lod.ForceLOD(0);
                    }
                }
                frame++;
            }
            Check("motion/"+take.Item1,playing);
            if(take.Item1=="Pause") body.EndOnce();
        }
        Time.captureDeltaTime=0;
        report["frames"]=frame;
        report["talkArmSpineAxisMin"]=forearm;
        report["finishBladeArmAxisMin"]=blade;
        Check("hair",hair>.1f,hair);
        Check("cloth",cloth>.1f,cloth);
        Check("save",DevSession.VerifyRealUntouched(out _));
        Check("senaryoBitti",true);
    }

    static float Gap(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
    {
        float min=float.PositiveInfinity;
        for(int i=0;i<=20;i++)
        {
            var p=Vector3.Lerp(a,b,i/20f);
            var t=Mathf.Clamp01(Vector3.Dot(p-c,d-c)/(d-c).sqrMagnitude);
            min=Mathf.Min(min,Vector3.Distance(p,Vector3.Lerp(c,d,t)));
        }
        return min;
    }
}
