using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Mevcut Generic Animator sürücü kalır. Bağ uzayları arasındaki dönüş aktarılır.
/// Hançer ve eldiven aynı rijit ağırlıkta. Kemik uzunluğu ve gövde ölçeği animasyonla değişmez.</summary>
internal sealed class LilithAppearance
{
    private const string Folder = "Iliski/LilithR11/";
    internal const string LegacyKey = "TempoBlade.CH11.Legacy";
    private readonly Transform root, sourceHip, hip;
    private readonly Vector3 hipOrigin, sourceOrigin;
    private readonly List<Link> spine = new List<Link>();
    private readonly Limb[] limbs = new Limb[2];
    private readonly Material surface;
    private readonly Animator animator;
    private float action, talk, combat, run, down, pause;

    private sealed class Link
    {
        public readonly Transform source, target;
        private readonly Quaternion offset;

        public Link(Transform a, Transform b)
        {
            source = a;
            target = b;
            offset = Quaternion.Inverse(a.rotation) * b.rotation;
        }

        public void Follow() => target.rotation = source.rotation * offset;
    }

    private sealed class Limb
    {
        public Link arm, elbow, hand, thigh, shin, foot;
        public Vector3 bladeAxis;
        public Quaternion armRest, elbowRest, handRest;
        public Vector3 upper, lower;

        public Limb(string side, Dictionary<string, Transform> src, Dictionary<string, Transform> dst, Transform root)
        {
            Link Pair(string part)
            {
                string key = "mixamorig:" + side + part;
                return new Link(src[key], dst[key]);
            }
            arm = Pair("Arm");
            elbow = Pair("ForeArm");
            hand = Pair("Hand");
            thigh = Pair("UpLeg");
            shin = Pair("Leg");
            foot = Pair("Foot");
            upper = root.InverseTransformDirection(elbow.target.position - arm.target.position).normalized;
            lower = root.InverseTransformDirection(hand.target.position - elbow.target.position).normalized;
            armRest = Quaternion.Inverse(root.rotation) * arm.target.rotation;
            elbowRest = Quaternion.Inverse(root.rotation) * elbow.target.rotation;
            handRest = Quaternion.Inverse(root.rotation) * hand.target.rotation;
            // Kaynak ağın kabza ve uç kesitlerinden, model uzayında.
            float sign = Mathf.Sign(upper.x);
            bladeAxis = (side == "Left" ? new Vector3(sign*.003f,-.208f,.125f) : new Vector3(sign*.125f,-.18f,.087f)).normalized;
        }
    }

    private static Dictionary<string, Transform> Bones(Transform node)
    {
        var map = new Dictionary<string, Transform>();
        foreach (Transform t in node.GetComponentsInChildren<Transform>(true)) map[t.name] = t;
        return map;
    }

    public static LilithAppearance Attach(NpcModel model, out AstralClothChains motion)
    {
        motion = null;
#if UNITY_EDITOR
        if (UnityEditor.SessionState.GetBool(LegacyKey, false)) return null;
#endif
        var asset = Resources.Load<GameObject>(Folder + "Lilith");
        if (!asset || !model.animator) return null;
        GameObject instance = Object.Instantiate(asset, model.transform, false);
        try
        {
            return new LilithAppearance(model, instance, out motion);
        }
        catch (System.Exception e)
        {
            instance.SetActive(false);
            Object.Destroy(instance);
            Debug.LogWarning("CH-R11 yüklenemedi, mevcut Lilith korunuyor. " + e.Message);
            motion = null;
            return null;
        }
    }

    private LilithAppearance(NpcModel model, GameObject instance, out AstralClothChains motion)
    {
        root = model.transform;
        animator = model.animator;
        instance.name = "LilithR11";
        var unused = instance.GetComponent<Animator>();
        if (unused) unused.enabled = false;
        instance.transform.localRotation = Quaternion.Euler(0,90,0) * instance.transform.localRotation;
        instance.transform.localScale *= 1.9f / .98153f;
        var src = Bones(animator.transform);
        var dst = Bones(instance.transform);
        foreach (string part in new[]{"Hips","Spine","Spine1","Spine2","Neck","Head","LeftShoulder","RightShoulder"})
        {
            string key = "mixamorig:" + part;
            spine.Add(new Link(src[key], dst[key]));
        }
        sourceHip = spine[0].source;
        hip = spine[0].target;
        sourceOrigin = root.InverseTransformPoint(sourceHip.position);
        hipOrigin = root.InverseTransformPoint(hip.position);
        limbs[0] = new Limb("Left",src,dst,root);
        limbs[1] = new Limb("Right",src,dst,root);
        var data = new CharacterVisualCatalogSO.Entry();
        foreach (string chain in new[]{"Mane","TrainL","TrainR","Sash"})
        {
            bool hair = chain == "Mane";
            float length = Vector3.Distance(dst[chain+"0"].position,dst[chain+"1"].position);
            for (int i=0;i<3;i++)
            {
                if (!dst.ContainsKey(chain+i)) throw new System.ArgumentException(chain);
                data.cloth.Add(new CharacterVisualCatalogSO.ClothBone {
                    name=chain+i, chain=chain, index=i, length=length, stiffness=hair?.24f:.16f,
                    damping=hair?.14f:.18f, gravity=hair?.44f:.9f, maxAngle=hair?13:18
                });
            }
        }
        foreach (string side in new[]{"Left","Right"})
            data.colliders.Add(new CharacterVisualCatalogSO.BodyCollider {bone="mixamorig:"+side+"UpLeg",radius=.105f});
        data.colliders.Add(new CharacterVisualCatalogSO.BodyCollider {bone="mixamorig:Spine1",radius=.16f});
        motion = new AstralClothChains(data,dst,root);
        var levels = new LOD[3];
        var renderers = new Renderer[3];
        for (int i=0;i<3;i++)
        {
            var skin = dst["Detail"+i].GetComponent<SkinnedMeshRenderer>();
            if (!skin || !skin.sharedMesh || skin.bones.Length == 0) throw new System.ArgumentException("LOD"+i);
            renderers[i] = skin;
            skin.updateWhenOffscreen = false;
            levels[i] = new LOD(i==0?.36f:i==1?.14f:.001f,new Renderer[]{skin});
        }
        var group = instance.AddComponent<LODGroup>();
        group.SetLODs(levels);
        group.localReferencePoint = instance.transform.InverseTransformPoint(root.TransformPoint(Vector3.up*.95f));
        group.size = 1.9f / instance.transform.lossyScale.y;
        var color = Resources.Load<Texture2D>(Folder+"BaseColor");
        var normal = Resources.Load<Texture2D>(Folder+"Normal");
        var mra = Resources.Load<Texture2D>(Folder+"MRA");
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!color || !normal || !mra || !shader) throw new System.ArgumentException("PBR");
        surface = new Material(shader) {name="Lilith R11"};
        surface.SetTexture("_BaseMap",color);
        surface.SetTexture("_BumpMap",normal);
        surface.SetTexture("_MetallicGlossMap",mra);
        surface.SetFloat("_Metallic",1f);
        surface.SetFloat("_Smoothness",1f);
        surface.EnableKeyword("_NORMALMAP");
        surface.EnableKeyword("_METALLICSPECGLOSSMAP");
        foreach (Renderer r in renderers) r.sharedMaterial = surface;
        foreach (Renderer r in model.renderers) if (r) r.enabled = false;
        model.renderers = renderers;
        model.hair = null;
    }

    public void Dispose() { if (surface) Object.Destroy(surface); }

    public void Tick(float dt)
    {
        var state = animator.GetCurrentAnimatorStateInfo(0);
        var next = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : state;
        float Weight(float previous,string name) => Mathf.MoveTowards(previous,next.IsName(name)?1:0,dt*8);
        talk = Weight(talk,"Talk");
        combat = Weight(combat,"CombatIdle");
        run = Weight(run,"Run");
        pause = Weight(pause,"Pause");
        down = Weight(down,"Down");
        action = Weight(action,"Act");
        float phase = Mathf.Clamp01(next.normalizedTime);
        float strike = action * Mathf.Sin(phase * Mathf.PI);
        hip.position = root.TransformPoint(hipOrigin + root.InverseTransformPoint(sourceHip.position) - sourceOrigin);
        foreach (var link in spine) link.Follow();
        for (int i=0;i<2;i++)
        {
            var l = limbs[i];
            l.thigh.Follow();
            l.shin.Follow();
            l.foot.Follow();
            float s = Mathf.Sign(l.upper.x);
            Vector3 Direction(Link a,Link b) => root.InverseTransformDirection(b.source.position-a.source.position).normalized;
            Vector3 upper = Direction(l.arm,l.elbow);
            Vector3 lower = Direction(l.elbow,l.hand);
            // Avuçlar için iki ayrı hareket düzlemi. Konuşma kolu göğüslüğün önünde,
            // bitirici sağ bıçak dış koridorda kalır. Geçişler Animator zamanını izler.
            float guard = combat*.45f + pause*.28f + (i==0 ? talk*.82f : talk*.18f);
            float attack = i==1 ? strike : 0;
            Vector3 a = new Vector3(s*(.36f+.13f*guard),-.91f+.25f*guard,.13f+.42f*guard);
            Vector3 b = new Vector3(s*(.19f-.51f*guard),-.79f+1.26f*guard,.48f+.5f*guard);
            a = Vector3.Lerp(a,new Vector3(s*.48f,-.12f,.9f),attack);
            b = Vector3.Lerp(b,new Vector3(-s*.31f,.05f,1),attack);
            float follow = .21f+.35f*run+.35f*down;
            a = Vector3.Lerp(a,upper,follow);
            b = Vector3.Lerp(b,lower,follow);
            a.x = s*Mathf.Max(.35f,s*a.x);
            b.x = s*Mathf.Max(.06f-.4f*(guard+attack),s*b.x);
            b.z = Mathf.Max(.24f,b.z);
            Vector3 blade = new Vector3(s*.35f,-.86f+guard*.51f,.59f+guard*.28f);
            blade = Vector3.Lerp(blade,new Vector3(s*.48f,-.18f,1),attack);
            blade += lower*.12f;
            l.arm.target.rotation = root.rotation * Quaternion.FromToRotation(l.upper,a) * l.armRest;
            l.elbow.target.rotation = root.rotation * Quaternion.FromToRotation(l.lower,b) * l.elbowRest;
            l.hand.target.rotation = root.rotation * Quaternion.FromToRotation(l.bladeAxis,blade) * l.handRest;
        }
    }
}
