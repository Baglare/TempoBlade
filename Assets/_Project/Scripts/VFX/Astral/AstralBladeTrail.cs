using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Bir bicagin gercek 3D izi. Her karede BladeBase ve BladeTip dunya konumlari kaydedilir. Kayitlar arasi, kahramanin
/// govde merkezi cevresinde kutupsal Catmull-Rom ile altorneklenir (yon ve uzaklik ayri): karede 60 derece donen
/// bicakta duz kiris yerine yay cizilir. Ornekler bicagin gercek noktalarindan gecer. Gorunurluk uc HIZINDAN gelir: hazirlikta iz
/// yoktur, vurusta belirir, toparlanmada kendiliginden soner. Sabit tamponlar kullanilir, cop uretmez.
///
/// Olcum: savurus boyunca ucun oynanis duzlemindeki (XY) taradigi aci ve en buyuk erisim tutulur; mekanik yayla
/// karsilastirma icindir (MeasuredSweep). Hasar yetkisi prosedurel yaydadir, iz yalniz gorunumdur.
/// </summary>
public sealed class AstralBladeTrail
{
    private const int MaxSamples = 72;
    private const int SubSteps = 8;
    private const float MinStep = 0.015f;

    private struct Sample
    {
        public Vector3 bas;
        public Vector3 tip;
        public Vector3 pivot;
        public float time;
        public float distance;
        public float strength;
    }

    /// <summary>Son savurusun olcumu. Acilar derece, nisan yonune gore; erisim oyun birimi.</summary>
    public struct SweepMeasure
    {
        public bool valid;
        public float minAngle;
        public float maxAngle;
        public float reach;
        public int samples;
        public float Span => maxAngle - minAngle;
    }

    private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
    private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
    private static readonly int HotId = Shader.PropertyToID("_ColorHot");
    private static readonly int ShapeId = Shader.PropertyToID("_Shape");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private static readonly int BreakupId = Shader.PropertyToID("_Breakup");
    private static readonly int BrushLengthId = Shader.PropertyToID("_BrushLength");
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

    private readonly Sample[] samples = new Sample[MaxSamples]; // halka tampon
    private int newest = -1;
    private int count;

    private readonly GameObject go;
    private readonly Mesh mesh;
    private readonly MeshRenderer renderer;
    private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
    private readonly List<Vector3> vertices = new List<Vector3>(MaxSamples * SubSteps * 2);
    private readonly List<Color> colors = new List<Color>(MaxSamples * SubSteps * 2);
    private readonly List<Vector4> uvs = new List<Vector4>(MaxSamples * SubSteps * 2);
    private readonly List<int> indices = new List<int>(MaxSamples * SubSteps * 6);

    private AstralTrailStyle style;
    private float clock;
    private float seed;
    private float boost = 1f;
    private Vector3 lastTip;
    private Vector3 pivot;
    private bool hasPivot;
    private bool hasSector;
    private Vector2 sectorOrigin;
    private float sectorAim;
    private float sectorHalf;
    private float sectorRange;

    /// <summary>Mekanik yay disinda kalan ornegin gorunurluk payi.</summary>
    public const float OutsideSector = 0.7f;
    private const float SectorSoftness = 14f;
    private bool hasLast;

    private bool measuring;
    private Vector2 measureOrigin;
    private float measureAim;
    private SweepMeasure measure;

    public SweepMeasure Measured => measure;
    public int VertexCount => vertices.Count;
    /// <summary>Yalniz olcum: seridi o an gizler ya da gosterir (bir sonraki adimda normale doner).</summary>
    public void SetDrawn(bool on) => renderer.enabled = on && indices.Count > 0;
    /// <summary>Bu karede uc hizi (m/sn).</summary>
    public float TipSpeed { get; private set; }

    public AstralBladeTrail(Transform parent, Material material, int layer)
    {
        go = new GameObject("AstralBladeTrail") { hideFlags = HideFlags.DontSave, layer = Mathf.Max(0, layer) };
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        mesh = new Mesh { name = "AstralBladeTrail", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.enabled = false;
    }

    public void Dispose()
    {
        if (Application.isPlaying)
        {
            Object.Destroy(mesh);
            Object.Destroy(go);
        }
        else
        {
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(go);
        }
    }

    public void Clear()
    {
        count = 0;
        newest = -1;
        hasLast = false;
        renderer.enabled = false;
    }

    /// <summary>Yeni savurus: renk ve bicim. tier ikinci rengi acar (T2'de iz ikinci renk alir), accent beyaza iter.</summary>
    /// <param name="second">Ikinci bicak: kendi izini ayirmak icin renk biraz camgobegine kayar (yalniz cift bicakta verilir).</param>
    public void Begin(AstralTrailStyle s, float tier, bool accent, bool dashAttack, float newSeed, bool second = false)
    {
        style = s;
        seed = newSeed;
        boost = (accent ? 1.45f : 1f) * Mathf.Lerp(0.8f, 1.35f, Mathf.Clamp01(tier / 3f));
        Color a = dashAttack ? Color.Lerp(s.colorA, s.colorB, 0.55f) : s.colorA;
        if (accent) a = Color.Lerp(a, new Color(1.0f, 0.62f, 1.9f), 0.25f); // vurgu govdeyi beyazlatmaz
        if (second) a = Color.Lerp(a, s.colorB, 0.30f);
        Color b = s.colorB;
        b.a = s.secondary * Mathf.Clamp01((tier - 0.6f) / 1.4f);

        renderer.GetPropertyBlock(block);
        // Degerler dogrusaldir: MPB.SetColor sRGB sayip bir kez daha cevirir, bu yuzden SetVector.
        block.SetVector(ColorAId, a);
        block.SetVector(ColorBId, b);
        block.SetVector(HotId, s.hot);
        block.SetFloat(ShapeId, (float)s.shape);
        block.SetFloat(IntensityId, s.intensity * boost);
        block.SetFloat(BreakupId, s.breakup);
        block.SetFloat(BrushLengthId, s.brushLength);
        block.SetFloat(OpacityId, s.opacity);
        renderer.SetPropertyBlock(block);
    }

    /// <summary>
    /// Mekanik hasar yayi. Iz bunun icinde tam parlak, disinda OutsideSector kadar gorunur: gercek bicak hareketi
    /// yaydan genis olabilir ve isabet alani sanilmamalidir. 360 ve uzeri aci sinirsizdir.
    /// </summary>
    public void SetSector(Vector2 origin, Vector2 aim, float arcDegrees, float range = 0f)
    {
        sectorRange = range;
        hasSector = arcDegrees > 0.5f && arcDegrees < 359f;
        sectorOrigin = origin;
        sectorAim = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        sectorHalf = arcDegrees * 0.5f;
    }

    public void ClearSector() => hasSector = false;

    private float SectorWeight(Vector3 tip, Vector3 up)
    {
        if (!hasSector) return 1f;
        Vector3 ground = tip - up * Vector3.Dot(tip, up);
        Vector2 rel = new Vector2(ground.x, ground.y) - sectorOrigin;
        if (rel.sqrMagnitude < 0.04f) return OutsideSector;
        float off = Mathf.Abs(Mathf.DeltaAngle(sectorAim, Mathf.Atan2(rel.y, rel.x) * Mathf.Rad2Deg)) - sectorHalf;
        return Mathf.Lerp(1f, OutsideSector, Mathf.SmoothStep(0f, 1f, off / SectorSoftness));
    }

    /// <summary>Aci olcumunu baslatir (oynanis duzleminde, nisan yonune gore).</summary>
    public void BeginMeasure(Vector2 origin, Vector2 aim)
    {
        measuring = true;
        measureOrigin = origin;
        measureAim = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        measure = default;
    }

    public SweepMeasure EndMeasure()
    {
        measuring = false;
        return measure;
    }

    /// <summary>Savurusun govde merkezi (dunya). Verilmezse ara deger dogrudan konumdan hesaplanir.</summary>
    public void SetPivot(Vector3 world)
    {
        pivot = world;
        hasPivot = true;
    }

    /// <summary>
    /// Bir kare. emit kapaliyken yalniz kuyruk soner. dt efekt zamanidir; 0 ise (tam duraklama) iz donar.
    /// </summary>
    public void Step(Transform bladeBase, Transform bladeTip, bool emit, float dt, Vector3 up)
    {
        clock += dt;
        if (bladeBase != null && bladeTip != null && style != null)
        {
            Vector3 tip = bladeTip.position;
            Vector3 bas = bladeBase.position;
            Vector3 blade = tip - bas;
            float moved = hasLast ? (tip - lastTip).magnitude : 0f;
            if (dt > 0.0001f) TipSpeed = hasLast ? moved / dt : 0f;
            float strength = emit ? Mathf.Clamp01((TipSpeed - style.speedRange.x) / Mathf.Max(0.1f, style.speedRange.y - style.speedRange.x)) : 0f;

            bool idle = strength <= 0f && (count == 0 || samples[newest].strength <= 0f);
            if (!idle && (count == 0 || moved >= MinStep))
            {
                float distance = count > 0 ? samples[newest].distance + moved : 0f;
                Vector3 outer = LimitReach(tip, blade * (style.tipExtend + style.speedWidth * strength * strength), up);
                newest = (newest + 1) % MaxSamples;
                count = Mathf.Min(count + 1, MaxSamples);
                samples[newest] = new Sample
                {
                    bas = bas + blade * (style.innerCut * (1f - 0.35f * strength)),
                    tip = outer,
                    pivot = pivot,
                    time = clock,
                    distance = distance,
                    strength = strength * SectorWeight(tip, up)
                };
                if (measuring && strength > 0.15f) Measure(tip, up);
            }
            lastTip = tip;
            hasLast = true;
        }

        float life = style != null ? Mathf.Max(0.03f, style.life) : 0.1f;
        // Yuksek dt'de bile en az dort kare gorunur kalsin.
        life = Mathf.Max(life, 4.5f * dt);
        while (count > 0 && clock - samples[Oldest].time > life) count--;
        Build(life);
    }

    // Genislik menzili abartmaz: dis kenarin zemindeki uzakligi, mekanik menzil ile ucun GERCEK uzakliginin buyugunu
    // asamaz. Menzil henuz bilinmiyorsa (saldirinin ilk karesi) ucun kendisi sinirdir.
    private Vector3 LimitReach(Vector3 tip, Vector3 extension, Vector3 up)
    {
        if (sectorRange <= 0.01f) return tip;
        float limit = Mathf.Max(sectorRange, GroundDistance(tip, up));
        if (GroundDistance(tip + extension, up) <= limit + 0.001f) return tip + extension;
        float lo = 0f, hi = 1f;
        for (int i = 0; i < 6; i++)
        {
            float mid = (lo + hi) * 0.5f;
            if (GroundDistance(tip + extension * mid, up) <= limit) lo = mid;
            else hi = mid;
        }
        return tip + extension * lo;
    }

    private float GroundDistance(Vector3 p, Vector3 up)
    {
        Vector3 ground = p - up * Vector3.Dot(p, up);
        return (new Vector2(ground.x, ground.y) - sectorOrigin).magnitude;
    }

    private int Oldest => (newest - count + 1 + MaxSamples) % MaxSamples;

    private void Measure(Vector3 tip, Vector3 up)
    {
        // Ucun zemine izdusumu: yukseklik cikarilir, kalan noktanin (x, y) bileseni oynanis konumudur.
        Vector3 ground = tip - up * Vector3.Dot(tip, up);
        Vector2 rel = new Vector2(ground.x, ground.y) - measureOrigin;
        if (rel.sqrMagnitude < 0.04f) return;
        float angle = Mathf.DeltaAngle(measureAim, Mathf.Atan2(rel.y, rel.x) * Mathf.Rad2Deg);
        if (!measure.valid)
        {
            measure.valid = true;
            measure.minAngle = measure.maxAngle = angle;
        }
        measure.minAngle = Mathf.Min(measure.minAngle, angle);
        measure.maxAngle = Mathf.Max(measure.maxAngle, angle);
        measure.reach = Mathf.Max(measure.reach, rel.magnitude);
        measure.samples++;
    }

    private Sample At(int orderFromOldest)
    {
        int i = Mathf.Clamp(orderFromOldest, 0, count - 1);
        return samples[(Oldest + i) % MaxSamples];
    }

    private void Build(float life)
    {
        vertices.Clear();
        colors.Clear();
        uvs.Clear();
        indices.Clear();

        if (count >= 2)
        {
            for (int i = 0; i < count - 1; i++)
            {
                Sample p0 = At(i - 1);
                Sample p1 = At(i);
                Sample p2 = At(i + 1);
                Sample p3 = At(i + 2);
                int last = i == count - 2 ? SubSteps : SubSteps - 1;
                for (int s = 0; s <= last; s++)
                {
                    float t = s / (float)SubSteps;
                    Vector3 bas;
                    Vector3 tip;
                    if (hasPivot)
                    {
                        Vector3 c = Vector3.Lerp(p1.pivot, p2.pivot, t);
                        bas = c + Arc(p0.bas - p0.pivot, p1.bas - p1.pivot, p2.bas - p2.pivot, p3.bas - p3.pivot, t);
                        tip = c + Arc(p0.tip - p0.pivot, p1.tip - p1.pivot, p2.tip - p2.pivot, p3.tip - p3.pivot, t);
                    }
                    else
                    {
                        bas = CatmullRom(p0.bas, p1.bas, p2.bas, p3.bas, t);
                        tip = CatmullRom(p0.tip, p1.tip, p2.tip, p3.tip, t);
                    }
                    float age = Mathf.Clamp01((clock - Mathf.Lerp(p1.time, p2.time, t)) / life);
                    // Hilal: ic kenar kuyruga ve bas ucuna dogru dis kenara yaklasir; dis kenar (gercek uc) yerinde kalir.
                    float taper = Mathf.Max(Mathf.Pow(age, 1.5f) * 0.94f, (1f - Mathf.SmoothStep(0f, 1f, age * 9f)) * 0.30f);
                    bas = Vector3.Lerp(bas, tip, taper);
                    float distance = Mathf.Lerp(p1.distance, p2.distance, t);
                    var color = new Color(1f, 1f, 1f, Mathf.Lerp(p1.strength, p2.strength, t));
                    vertices.Add(bas);
                    vertices.Add(tip);
                    colors.Add(color);
                    colors.Add(color);
                    uvs.Add(new Vector4(age, 0f, distance, seed));
                    uvs.Add(new Vector4(age, 1f, distance, seed));
                }
            }
            for (int v = 0; v + 3 < vertices.Count; v += 2)
            {
                indices.Add(v);
                indices.Add(v + 1);
                indices.Add(v + 3);
                indices.Add(v);
                indices.Add(v + 3);
                indices.Add(v + 2);
            }
        }

        bool any = indices.Count > 0 && AstralFeatures.Trails;
        if (renderer.enabled != any) renderer.enabled = any;
        if (!any) return;
        mesh.Clear(true);
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uvs);
        mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
    }

    // Merkeze gore: yon kuresel (slerp) ile egri yon arasinda, uzunluk dogrusal. Uc noktalar tam korunur.
    private static Vector3 Arc(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float lb = b.magnitude;
        float lc = c.magnitude;
        if (lb < 0.05f || lc < 0.05f) return CatmullRom(a, b, c, d, t);
        Vector3 nb = b / lb;
        Vector3 nc = c / lc;
        Vector3 spline = CatmullRom(a.normalized, nb, nc, d.normalized, t);
        Vector3 sphere = Vector3.Slerp(nb, nc, t);
        Vector3 dir = spline.sqrMagnitude > 0.04f ? Vector3.Slerp(spline.normalized, sphere, 0.5f) : sphere;
        return dir * Mathf.Lerp(lb, lc, t);
    }

    private static Vector3 CatmullRom(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t2 + (3f * b - a - 3f * c + d) * t3);
    }
}
