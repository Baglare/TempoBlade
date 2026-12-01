using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kumas ve sac kemikleri icin yayli zincir. Sabit adimla calisir (FPS'den bagimsiz), kurulumdan sonra cop uretmez.
/// Animasyon bu kemikleri yazmaz; her kare dinlenme pozundan baslanir, sonra parcaciklar kemikleri cevirir.
/// Bacak ve govde kapsullerine ve zemine girmez. Dinlenme pozunda zaten kapsulun icinde olan parcacik disari FIRLATILMAZ:
/// izin verilen uzaklik, dinlenme uzakligi ile kapsul yaricapinin kucugudur.
/// Yalniz gorunum.
/// </summary>
public sealed class AstralClothChains
{
    private const float Step = 1f / 90f;
    private const int MaxSteps = 4;
    private const float TeleportDistance = 1.5f;
    private const float GroundMargin = 0.02f;
    private const int Iterations = 8;
    /// <summary>Govdenin yer degistirmesinin parcaciklara aninda gecen payi; kalani savrulma uretir.</summary>
    private const float RootFollow = 0.85f;

    private struct Bone
    {
        public Transform transform;
        public Quaternion restRotation;
        public Vector3 tipAxis;   // kemigin yerelinde uc yonu
        public float length;      // dunya metresi
        public float stiffness, damping, gravity;
        public float maxRadians;
        public int previous;      // ayni zincirde onceki kemik; kokte -1
    }

    private struct Capsule
    {
        public Transform a, b;
    }

    private readonly Bone[] bones;
    private readonly Capsule[] capsules;
    private readonly float[] allowed;        // [kemik * kapsul]
    private readonly Vector3[] position, last, jointNow, jointBefore, tipNow, tipBefore;
    /// <summary>Kemigin dinlenmeye gore dunya donusu; cocugun acisi buna gore olculur (ApplyRotations ile ayni kural).</summary>
    private readonly Quaternion[] bend;
    private readonly Transform ground;
    private float accumulator;
    private bool primed;
    private Vector3 rootBefore;

    public int BoneCount => bones.Length;

    /// <param name="find">Kemik adi -> canli iskeletteki Transform.</param>
    /// <param name="groundRoot">Ayak noktasindaki kok (zemin duzlemi buradan gecer).</param>
    public AstralClothChains(CharacterVisualCatalogSO.Entry entry, Dictionary<string, Transform> find, Transform groundRoot)
    {
        ground = groundRoot;
        var built = new List<Bone>();
        var chains = new SortedDictionary<string, List<CharacterVisualCatalogSO.ClothBone>>(System.StringComparer.Ordinal);
        foreach (CharacterVisualCatalogSO.ClothBone c in entry.cloth)
        {
            if (!chains.TryGetValue(c.chain, out List<CharacterVisualCatalogSO.ClothBone> list)) chains[c.chain] = list = new List<CharacterVisualCatalogSO.ClothBone>();
            list.Add(c);
        }
        foreach (List<CharacterVisualCatalogSO.ClothBone> chain in chains.Values)
        {
            chain.Sort((x, y) => x.index.CompareTo(y.index));
            int previous = -1;
            Vector3 axis = Vector3.up;
            for (int i = 0; i < chain.Count; i++)
            {
                if (!find.TryGetValue(chain[i].name, out Transform t)) break;
                // Uc yonu sonraki kemikten; son kemikte oncekinin yerel yonu kullanilir.
                if (i + 1 < chain.Count && find.TryGetValue(chain[i + 1].name, out Transform child) && child.parent == t
                    && child.localPosition.sqrMagnitude > 1e-10f)
                    axis = child.localPosition.normalized;
                built.Add(new Bone
                {
                    transform = t,
                    restRotation = t.localRotation,
                    tipAxis = axis,
                    length = Mathf.Max(0.005f, chain[i].length),
                    stiffness = Mathf.Clamp01(chain[i].stiffness),
                    damping = Mathf.Clamp01(chain[i].damping),
                    gravity = chain[i].gravity,
                    maxRadians = Mathf.Clamp(chain[i].maxAngle, 0f, 180f) * Mathf.Deg2Rad,
                    previous = previous
                });
                previous = built.Count - 1;
            }
        }
        bones = built.ToArray();

        var shapes = new List<Capsule>();
        var radii = new List<float>();
        foreach (CharacterVisualCatalogSO.BodyCollider c in entry.colliders)
        {
            if (!find.TryGetValue(c.bone, out Transform a)) continue;
            shapes.Add(new Capsule { a = a, b = SkeletonChild(a) });
            radii.Add(c.radius);
        }
        capsules = shapes.ToArray();

        int n = bones.Length;
        position = new Vector3[n];
        last = new Vector3[n];
        jointNow = new Vector3[n];
        jointBefore = new Vector3[n];
        tipNow = new Vector3[n];
        tipBefore = new Vector3[n];
        bend = new Quaternion[n];
        allowed = new float[n * capsules.Length];
        ReadRest();
        for (int i = 0; i < n; i++)
            for (int c = 0; c < capsules.Length; c++)
                allowed[i * capsules.Length + c] = Mathf.Min(radii[c], Vector3.Distance(tipNow[i], Closest(capsules[c], tipNow[i])));
    }

    // Uyluk -> baldir gibi: ayni iskeletin ilk cocugu (silah soketi ya da kumas kemigi degil).
    private static Transform SkeletonChild(Transform bone)
    {
        Transform first = null;
        for (int i = 0; i < bone.childCount; i++)
        {
            Transform child = bone.GetChild(i);
            if (!child.name.StartsWith("mixamorig:", System.StringComparison.Ordinal)) continue;
            if (child.name == "mixamorig:Neck" || child.name.StartsWith("mixamorig:Spine", System.StringComparison.Ordinal)) return child;
            if (first == null) first = child;
        }
        return first != null ? first : bone;
    }

    private static Vector3 Closest(in Capsule c, Vector3 p)
    {
        Vector3 a = c.a.position, ab = c.b.position - a;
        float lengthSq = ab.sqrMagnitude;
        return lengthSq < 1e-8f ? a : a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / lengthSq);
    }

    private void ReadRest()
    {
        for (int i = 0; i < bones.Length; i++) bones[i].transform.localRotation = bones[i].restRotation;
        for (int i = 0; i < bones.Length; i++)
        {
            Transform t = bones[i].transform;
            jointNow[i] = t.position;
            tipNow[i] = t.position + t.rotation * bones[i].tipAxis * bones[i].length;
        }
    }

    public void Reset() => primed = false;

    /// <summary>Animator pozu yazdiktan sonra (LateUpdate) cagrilir.</summary>
    public void Tick(float dt)
    {
        if (bones.Length == 0) return;
        ReadRest();
        Vector3 root = ground.position;
        if (!primed || (root - rootBefore).sqrMagnitude > TeleportDistance * TeleportDistance)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                position[i] = last[i] = tipNow[i];
                jointBefore[i] = jointNow[i];
                tipBefore[i] = tipNow[i];
            }
            accumulator = 0f;
            primed = true;
        }
        else
        {
            // Sabit adim kalani yuzunden parcaciklar hizli Dash'te govdenin gerisinde kalip icine girmesin.
            Vector3 carry = (root - rootBefore) * RootFollow;
            for (int i = 0; i < bones.Length; i++)
            {
                position[i] += carry;
                last[i] += carry;
            }
        }
        rootBefore = root;

        accumulator = Mathf.Min(accumulator + dt, Step * MaxSteps);
        int steps = (int)(accumulator / Step);
        accumulator -= steps * Step;
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        for (int s = 1; s <= steps; s++) Simulate((float)s / steps, up, root);

        if (steps > 0)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                jointBefore[i] = jointNow[i];
                tipBefore[i] = tipNow[i];
            }
        }
        // Cizilen poz bu karenin eklemlerine gore son kez cozulur (hiz uretmez).
        for (int i = 0; i < bones.Length; i++)
        {
            Vector3 anchor = bones[i].previous < 0 ? jointNow[i] : position[bones[i].previous];
            Vector3 solved = Solve(i, anchor, position[i], tipNow[i] - jointNow[i], up, root);
            last[i] += solved - position[i];
            position[i] = solved;
        }
        ApplyRotations();
    }

    /// <summary>
    /// Uzunluk ve carpisma birlikte, yinelemeli. Uzunluk HER yinelemenin sonunda saglanir; kemik bu noktaya dondugu icin
    /// cizilen uc, cozulen ucun aynisidir.
    /// </summary>
    private Vector3 Solve(int i, Vector3 anchor, Vector3 p, Vector3 restDirection, Vector3 up, Vector3 groundPoint)
    {
        float boneLength = bones[i].length;
        Quaternion parentBend = bones[i].previous < 0 ? Quaternion.identity : bend[bones[i].previous];
        Vector3 rest = parentBend * restDirection.normalized;
        for (int k = 0; k < Iterations; k++)
        {
            for (int c = 0; c < capsules.Length; c++)
            {
                float radius = allowed[i * capsules.Length + c];
                Vector3 away = p - Closest(capsules[c], p);
                float distance = away.magnitude;
                if (distance < radius && distance > 1e-5f) p += away * ((radius - distance) / distance);
            }
            float height = Vector3.Dot(p - groundPoint, up);
            if (height < GroundMargin) p += up * (GroundMargin - height);

            Vector3 direction = p - anchor;
            float length = direction.magnitude;
            direction = length > 1e-5f ? direction / length : -up;
            // Aci siniri en son: manifestteki en buyuk sapma her zaman saglanir (carpisma kalani Measure ile olculur).
            direction = Vector3.RotateTowards(rest, direction, bones[i].maxRadians, 0f);
            p = anchor + direction * boneLength;
        }
        float depth = Depth(i, p);
        if (depth > 0.001f)
        {
            Vector3 from = (p - anchor) / boneLength;
            Vector3 best = p;
            // Aci konisi (dinlenme yonu cevresinde halkalar) taranir: girisi olmayanlarin simdiki yone en yakini, yoksa en az giren.
            Vector3 side = Vector3.Cross(rest, Mathf.Abs(rest.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(rest, side);
            float bestCost = depth * 1000f;
            for (int ring = 0; ring <= Rings; ring++)
            {
                float angle = bones[i].maxRadians * ring / Rings;
                int count = ring == 0 ? 1 : Candidates * 2;
                for (int k = 0; k < count; k++)
                {
                    float turn = 2f * Mathf.PI * k / count;
                    Vector3 direction = rest * Mathf.Cos(angle) + (side * Mathf.Cos(turn) + other * Mathf.Sin(turn)) * Mathf.Sin(angle);
                    Vector3 candidate = anchor + direction * boneLength;
                    if (Vector3.Dot(candidate - groundPoint, up) < 0f) continue;
                    float cost = Mathf.Max(0f, Depth(i, candidate) - 0.001f) * 1000f + Vector3.Angle(from, direction) * 0.001f;
                    if (cost >= bestCost) continue;
                    bestCost = cost;
                    best = candidate;
                }
            }
            p = best;
        }
        bend[i] = Quaternion.FromToRotation(rest, p - anchor) * parentBend;
        return p;
    }

    private const int Candidates = 8, Rings = 4;

    private float Depth(int i, Vector3 p)
    {
        float worst = 0f;
        for (int c = 0; c < capsules.Length; c++)
            worst = Mathf.Max(worst, allowed[i * capsules.Length + c] - Vector3.Distance(p, Closest(capsules[c], p)));
        return worst;
    }

    private void Simulate(float blend, Vector3 up, Vector3 groundPoint)
    {
        for (int i = 0; i < bones.Length; i++)
        {
            ref Bone b = ref bones[i];
            Vector3 joint = Vector3.Lerp(jointBefore[i], jointNow[i], blend);
            Vector3 restTip = Vector3.Lerp(tipBefore[i], tipNow[i], blend);
            Vector3 anchor = b.previous < 0 ? joint : position[b.previous];

            Vector3 p = position[i];
            Vector3 velocity = (p - last[i]) * (1f - b.damping * 0.35f);
            last[i] = p;
            p += velocity - up * (9.81f * b.gravity * Step * Step);

            // Yay: animasyonun istedigi uc noktasina cekilir (manifest sertligi adim basina olceklenir).
            p = Vector3.Lerp(p, anchor + (restTip - joint), b.stiffness * 0.2f);

            position[i] = Solve(i, anchor, p, restTip - joint, up, groundPoint);
        }
    }

    private void ApplyRotations()
    {
        for (int i = 0; i < bones.Length; i++)
        {
            ref Bone b = ref bones[i];
            Vector3 anchor = b.previous < 0 ? b.transform.position : position[b.previous];
            Vector3 wanted = position[i] - anchor;
            if (wanted.sqrMagnitude < 1e-10f) continue;
            Vector3 current = b.transform.rotation * b.tipAxis;
            b.transform.rotation = Quaternion.FromToRotation(current, wanted) * b.transform.rotation;
        }
    }

    /// <summary>
    /// Denetim: kapsul icine giren en derin nokta (m), hangi kemik-kapsul cifti oldugu ve zeminin altina inen en derin nokta (m).
    /// </summary>
    /// <summary>Denetim: cizilen pozda manifest aci sinirini en cok asan eklem (derece; 0 = asim yok).</summary>
    public float AngleExcess()
    {
        float worst = 0f;
        for (int i = 0; i < bones.Length; i++)
        {
            Transform t = bones[i].transform;
            Vector3 rest = t.parent.rotation * bones[i].restRotation * bones[i].tipAxis;
            worst = Mathf.Max(worst, Vector3.Angle(rest, t.rotation * bones[i].tipAxis) - bones[i].maxRadians * Mathf.Rad2Deg);
        }
        return worst;
    }

    public void Measure(out float capsuleDepth, out float groundDepth, out string worst)
    {
        worst = "";
        capsuleDepth = groundDepth = 0f;
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        for (int i = 0; i < bones.Length; i++)
        {
            Vector3 tip = bones[i].transform.position + bones[i].transform.rotation * bones[i].tipAxis * bones[i].length;
            for (int c = 0; c < capsules.Length; c++)
            {
                float depth = allowed[i * capsules.Length + c] - Vector3.Distance(tip, Closest(capsules[c], tip));
                if (depth <= capsuleDepth) continue;
                capsuleDepth = depth;
                worst = bones[i].transform.name + " / " + capsules[c].a.name;
            }
            groundDepth = Mathf.Max(groundDepth, -Vector3.Dot(tip - ground.position, up));
        }
    }
}
