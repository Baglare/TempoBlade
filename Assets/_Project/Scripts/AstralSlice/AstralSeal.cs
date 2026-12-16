using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Kirilan muhur kapisi (YALNIZ editor, yalniz gorunum). Kemer gozunde kapali, koyu bir muhur durur. Oda temizlenip
/// RewardDoor acilinca son dusmanin oldugu yerden muhre dogru ODUL RENGINDE bir catlak kosar (yol gosterir), vardiginda
/// muhur icten disa kirilir ve odul renginde bir yarik acilir; odul simgesi ustunde belirir.
///
/// Kapinin acilma ANI ve gecisi RewardDoor'undur: efekt onu geciktirmez, yalniz State, odul rengi ve simgesi okunur.
/// Parcalar calisma aninda, sabit tohumla uretilir (yeni varlik yok).
/// </summary>
[DisallowMultipleComponent]
public class AstralSeal : MonoBehaviour
{
    private const float HalfWidth = 1.1f, Bottom = 0.75f, Spring = 2.4f, Apex = 4.1f, Thickness = 0.1f;
    private const float BreakSeconds = 0.9f;
    private const float CrackSpeed = 28f;
    private const float DarkIcon = 0.28f; // ortalama parlaklik bunun altindaysa simge siluete cevrilir

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly Color Stone = new Color(0.19f, 0.165f, 0.25f), Gold = new Color(0.72f, 0.56f, 0.26f);
    private static readonly Color Sleep = new Color(0.16f, 0.09f, 0.34f);
    private static readonly Color Night = new Color(0.62f, 0.5f, 0.95f), Bone = new Color(0.93f, 0.88f, 0.8f), Void = new Color(0.022f, 0.014f, 0.045f);
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

    /// <summary>Sivri kemer (yerel XY, saat yonunun tersine, on yuz +z).</summary>
    private static readonly Vector2[] Arch =
    {
        new Vector2(-HalfWidth, Bottom), new Vector2(-0.36f, Bottom), new Vector2(0.36f, Bottom), new Vector2(HalfWidth, Bottom),
        new Vector2(HalfWidth, 1.6f), new Vector2(HalfWidth, Spring), new Vector2(0.93f, 3.05f), new Vector2(0.58f, 3.62f),
        new Vector2(0f, Apex),
        new Vector2(-0.58f, 3.62f), new Vector2(-0.93f, 3.05f), new Vector2(-HalfWidth, Spring), new Vector2(-HalfWidth, 1.6f)
    };

    private sealed class Shard
    {
        public Transform transform;
        public Vector3 rest, move, spin;
        public float delay, phase, scale;
    }

    private readonly List<Shard> shards = new List<Shard>();
    private readonly List<Object> owned = new List<Object>();
    private AstralRoom room;
    private RewardDoor door;
    private Material core, rift, crack;
    private Transform medal;
    private Sprite iconSource;
    private Transform riftShape;
    private SpriteRenderer icon;
    private Light glow;
    private Mesh crackMesh, fissureMesh;
    private readonly List<int> crackEnds = new List<int>(); // her adimin sonundaki indeks sayisi (yan dallar dahil)
    private float openedAt = -1f, arrival;
    private bool grown, lit;
    private Color tint = Color.white;

    // UI-04 (R07): P33 tas kemeri, gozundeki Muhurdar akisi ve tepe armasi. Kemer pivotu (0,5 · 0,04); goz 462x798 piksel.
    private const float ArchScale = 0.49f, ArchBase = 0.35f, FlowStep = 1f / 12f;
    private const int FlowW = 44, FlowH = 76;
    private static readonly Dictionary<RewardDoor, AstralSeal> Dressed = new Dictionary<RewardDoor, AstralSeal>();
    private SpriteRenderer aperture, flow, crest, arch;
    private Texture2D flowTexture;
    private Color32[] flowPixels;
    private int keeper = -1;
    private float nextFlow;

    /// <summary>Bu kapinin 3B kemeri var mi (varsa arma kemerde durur, kapi yazisi tekrar etmez).</summary>
    public static bool Has(RewardDoor door) => door != null && Dressed.ContainsKey(door);

    /// <summary>Kapinin 3B kemeri (yoksa null).</summary>
    public static AstralSeal Of(RewardDoor door) => door != null && Dressed.TryGetValue(door, out AstralSeal s) ? s : null;

    /// <summary>Kemerin ve onundeki madalyonun ekrandaki kutusu (piksel). Kamera arkasindaysa false.</summary>
    public bool ScreenBounds(Camera cam, out Vector2 min, out Vector2 max)
    {
        min = new Vector2(float.MaxValue, float.MaxValue);
        max = -min;
        if (cam == null || arch == null) return false;
        // Kemer sanatinin saydam payi disarida kalsin: gorunen alan tuvalin ~%94'u.
        Vector3 e = arch.sprite.bounds.extents * 0.94f;
        bool ok = Include(cam, arch.transform.TransformPoint(new Vector3(-e.x, -e.y, 0f)), ref min, ref max)
                  & Include(cam, arch.transform.TransformPoint(new Vector3(e.x, -e.y, 0f)), ref min, ref max)
                  & Include(cam, arch.transform.TransformPoint(new Vector3(-e.x, e.y, 0f)), ref min, ref max)
                  & Include(cam, arch.transform.TransformPoint(new Vector3(e.x, e.y, 0f)), ref min, ref max);
        if (medal != null && medal.localScale.x > 0.1f)
            ok &= Include(cam, medal.position - (cam.transform.up + cam.transform.right) * 0.62f, ref min, ref max)
                  & Include(cam, medal.position + (cam.transform.up + cam.transform.right) * 0.62f, ref min, ref max);
        return ok;
    }

    private static bool Include(Camera cam, Vector3 world, ref Vector2 min, ref Vector2 max)
    {
        Vector3 s = cam.WorldToScreenPoint(world);
        min = Vector2.Min(min, s);
        max = Vector2.Max(max, s);
        return s.z > 0f;
    }

    /// <summary>Kemer duvarin yonunden kameraya cevrildi mi (yalniz yan duvar).</summary>
    public bool Turned { get; private set; }
    /// <summary>Gosterilen Muhurdar (-1: T0 ya da muhur disi odul; kimlik sizmaz).</summary>
    public int ShownKeeper => keeper;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Dressed.Clear();

    /// <summary>0 kapali, 1 tam acik (test icin).</summary>
    public float Opening { get; private set; }
    public bool IconShown => icon != null && icon.enabled && icon.sprite != null;

    public static AstralSeal Create(Transform parent, Vector3 position, Vector3 inward, AstralRoom room, RewardDoor door, int index)
    {
        var go = new GameObject("AstralSeal_" + (index + 1));
        go.transform.SetParent(parent, false);
        // Yan duvarda kemer kameraya dik kalip ince cizgiye donuyordu: yalniz GORSEL doner. RewardDoor, tetigi ve giris
        // noktasi AstralRoom'da duvarin kendi yonuyle kurulur ve buradan etkilenmez.
        bool turned = SealFacingRules.Turn(inward.x, inward.z, out float faceX, out float faceZ, out float shift);
        go.transform.localPosition = position + inward * shift;
        go.transform.localRotation = Quaternion.LookRotation(turned ? new Vector3(faceX, 0f, faceZ) : inward, Vector3.up); // yerel +z odaya bakar
        AstralSeal seal = go.AddComponent<AstralSeal>();
        seal.Turned = turned;
        seal.room = room;
        seal.door = door;
        seal.BuildParts(index);
        seal.BuildArch();
        if (door != null) Dressed[door] = seal;
        Iso3DLayer.ApplyRecursively(go);
        return seal;
    }

    // ------------------------------------------------------------------ kurulum

    private void BuildParts(int index)
    {
        var random = new System.Random(7301 + index * 97);
        float Next(float a, float b) => a + (b - a) * (float)random.NextDouble();

        Material stone = NewMaterial("Universal Render Pipeline/Lit", Stone);
        stone.SetFloat("_Smoothness", 0.78f);
        stone.SetFloat("_Metallic", 0.25f);
        Material gold = NewMaterial("Universal Render Pipeline/Lit", Gold);
        gold.SetFloat("_Smoothness", 0.6f);
        gold.SetFloat("_Metallic", 0.85f);
        core = NewMaterial("Universal Render Pipeline/Unlit", Sleep);
        rift = NewMaterial("Universal Render Pipeline/Unlit", Sleep);
        crack = NewMaterial("Universal Render Pipeline/Unlit", Color.black);

        int n = Arch.Length;
        var center = new Vector2(Next(-0.1f, 0.1f), 2.3f + Next(-0.1f, 0.1f));
        var middle = new Vector2[n];
        for (int i = 0; i < n; i++) middle[i] = Vector2.Lerp(center, Arch[i], Next(0.5f, 0.68f));

        Part("Core", Prism(Arch, 0.02f), core, new Vector3(0f, 0f, -0.14f));
        Part("Rim", Band(Arch, center, 1f, 1.06f), gold, new Vector3(0f, 0f, 0.07f));

        // Yarik: boydan boya ince, tirtikli bir isik. Kapaliyken gorunmez (olcek 0).
        const int teeth = 9;
        var slit = new List<Vector2>();
        for (int side = 1; side >= -1; side -= 2)
            for (int i = 0; i < teeth; i++)
            {
                float k = (float)i / teeth; // sagda yukari, solda asagi
                float width = Mathf.Sin(Mathf.Max(0.02f, k) * Mathf.PI) * Next(0.06f, 0.15f);
                slit.Add(new Vector2(side * width, side * Mathf.Lerp(-1.1f, 1.1f, k)));
            }
        riftShape = Part("Rift", Prism(slit.ToArray(), 0.01f), rift, new Vector3(center.x, center.y, -0.08f));
        riftShape.localScale = Vector3.zero;

        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            AddShard(new[] { center, middle[i], middle[j] }, center, stone, gold, true, Next);
            AddShard(new[] { middle[i], Arch[i], Arch[j], middle[j] }, center, stone, null, false, Next);
        }

        // Odul madalyonu: koyu disk, altin cerceve, acik renkli simge. Alcakta durur ki kadrajdan cikmasin.
        medal = new GameObject("Medal").transform;
        medal.SetParent(transform, false);
        medal.localPosition = new Vector3(0f, 1.05f, 1.25f);
        var disc = new Vector2[24];
        for (int i = 0; i < disc.Length; i++)
            disc[i] = new Vector2(Mathf.Cos(Mathf.PI * 2f * i / disc.Length), Mathf.Sin(Mathf.PI * 2f * i / disc.Length)) * 0.56f;
        Material dark = NewMaterial("Universal Render Pipeline/Unlit", Void);
        Part("Disc", Prism(disc, 0.04f), dark, Vector3.zero).SetParent(medal, false);
        Material rim = NewMaterial("Universal Render Pipeline/Unlit", Gold * 0.9f); // portal isigi altini boyamasin
        Part("DiscRim", Band(disc, Vector2.zero, 0.94f, 1.1f), rim, new Vector3(0f, 0f, 0.03f)).SetParent(medal, false);
        var iconGo = new GameObject("Icon");
        iconGo.transform.SetParent(medal, false);
        iconGo.transform.localPosition = new Vector3(0f, 0f, 0.07f);
        iconGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // madalyonun on yuzu +z, sprite'inki -z
        icon = iconGo.AddComponent<SpriteRenderer>();
        icon.enabled = false;
        medal.localScale = Vector3.zero;

        var lightGo = new GameObject("Glow");
        lightGo.transform.SetParent(transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 2.2f, 1.3f);
        glow = lightGo.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.range = 7f;
        glow.intensity = 0f;
        glow.shadows = LightShadows.None;
        glow.enabled = false;
    }

    private SpriteRenderer Art(string partName, Sprite sprite, Vector3 at, float scale, int order, Color color)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // sprite'in on yuzu -z, muhrunki +z
        go.transform.localScale = new Vector3(scale, scale, 1f);
        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        r.color = color;
        r.sortingOrder = order; // negatif: sahnedeki diger saydam etkiler kemerin ustunde kalir
        return r;
    }

    private void BuildArch()
    {
        Sprite portal = UIScreenArt.Get("p33_portal");
        if (portal == null) return;
        // UIScreenArt merkez pivotludur; kemer 896x1120, sozlesme pivotu (0,5 · 0,04).
        float mid = ArchBase + 1120f * (0.5f - 0.04f) * 0.01f * ArchScale;
        aperture = Art("Aperture", UIScreenArt.Get("p33_aperture"), new Vector3(0f, mid, 0.02f), ArchScale, -4, Color.clear);
        flowTexture = new Texture2D(FlowW, FlowH, TextureFormat.RGBA32, false, false)
            { name = "AstralSealFlow (runtime)", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
        owned.Add(flowTexture);
        flowPixels = new Color32[FlowW * FlowH];
        Sprite cloth = Sprite.Create(flowTexture, new Rect(0f, 0f, FlowW, FlowH), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        cloth.hideFlags = HideFlags.DontSave;
        owned.Add(cloth);
        // Goz ust soldan 217,269 · 462x798 px: merkezi kemer merkezinin 108 px altinda.
        flow = Art("Flow", cloth, new Vector3(0f, mid - 1.08f * ArchScale, 0.05f), 462f / FlowW * ArchScale, -3, Color.clear);
        flow.enabled = false;
        arch = Art("Arch", portal, new Vector3(0f, mid, 0.25f), ArchScale, -2, new Color(0.82f, 0.8f, 0.9f));
        Sprite locked = UIScreenArt.Get("p21_locked");
        crest = Art("Crest", locked, new Vector3(0f, ArchBase + 1120f * (0.848f - 0.04f) * 0.01f * ArchScale, 0.3f), 1f, -1, Color.white);
        FitCrest(locked, 0.62f);
    }

    private void FitCrest(Sprite s, float size)
    {
        crest.sprite = s;
        crest.enabled = s != null;
        if (s != null) crest.transform.localScale = Vector3.one * (size / Mathf.Max(0.01f, Mathf.Max(s.bounds.size.x, s.bounds.size.y)));
    }

    /// <summary>Acilan kapinin kimligi: yalniz Muhur teklifinde ve T1 gorusten sonra Muhurdar; aksi halde notr.</summary>
    private void Identify()
    {
        keeper = -1;
        if (SealBoonRun.Doors.TryGetValue(door, out SealBoonRun.DoorInfo info) && info.offer == SealBoonRun.Offer.Seal && info.vision >= 1)
        {
            BoonDef b = SealBoonCatalog.Get(info.boon);
            if (b != null) keeper = (int)b.keeper;
        }
        if (crest != null) FitCrest(KosuKit.Crest(keeper), 0.95f);
    }

    private void DrawFlow(float open, float bright)
    {
        if (flow == null) return;
        Color c = keeper >= 0 ? SealBoonCatalog.KeeperColors[keeper] : tint;
        aperture.color = new Color(c.r, c.g, c.b, 0.3f * open);
        flow.enabled = open > 0.05f;
        flow.color = new Color(1f, 1f, 1f, Mathf.Min(1f, open * bright));
        if (Time.time < nextFlow) return;
        nextFlow = Time.time + FlowStep;
        Color hot = Color.Lerp(c, Color.white, 0.45f);
        for (int y = 0; y < FlowH; y++)
            for (int x = 0; x < FlowW; x++)
            {
                float k = SealFlowRules.Sample(keeper, (x + 0.5f) / FlowW * 2f - 1f, (y + 0.5f) / FlowH, Time.time);
                Color p = Color.Lerp(c, hot, k);
                p.a = k * 0.9f;
                flowPixels[y * FlowW + x] = p;
            }
        flowTexture.SetPixels32(flowPixels);
        flowTexture.Apply(false, false);
    }

    private void AddShard(Vector2[] polygon, Vector2 center, Material material, Material inlay, bool inner, System.Func<float, float, float> next)
    {
        Vector2 middle = Vector2.zero;
        foreach (Vector2 p in polygon) middle += p / polygon.Length;
        var local = new Vector2[polygon.Length];
        for (int i = 0; i < local.Length; i++) local[i] = (polygon[i] - middle) * 0.965f; // aradaki cizgiden cekirdek gorunur
        Transform t = Part(inner ? "Inner" : "Outer", Prism(local, Thickness), material, middle);
        Vector2 outward = (middle - center).sqrMagnitude > 1e-5f ? (middle - center).normalized : Vector2.up;
        if (inlay != null)
        {
            // Altin yildizin bir kolu: ic parcaya baglidir, muhurle birlikte dagilir.
            var across = new Vector2(-outward.y, outward.x) * 0.035f;
            float reach = Vector2.Distance(middle, center);
            Part("Ray", Prism(new[] { -outward * (reach * 0.92f), -across, outward * 0.16f, across }, 0.012f), inlay,
                new Vector3(0f, 0f, Thickness * 0.5f + 0.01f)).SetParent(t, false);
        }
        shards.Add(new Shard
        {
            transform = t,
            rest = middle,
            move = (Vector3)(outward * (inner ? next(0.75f, 1.05f) : next(0.06f, 0.16f)))
                   + Vector3.forward * (inner ? next(0.35f, 0.8f) : next(0.04f, 0.16f)),
            spin = new Vector3(next(-1f, 1f), next(-1f, 1f), next(-1f, 1f)) * (inner ? 55f : 9f),
            delay = inner ? next(0f, 0.12f) : next(0.12f, 0.3f),
            phase = next(0f, 6.28f),
            scale = inner ? next(0.45f, 0.65f) : 1f
        });
    }

    private Material NewMaterial(string shader, Color color)
    {
        var m = new Material(Shader.Find(shader)) { name = "AstralSeal (runtime)", hideFlags = HideFlags.DontSave };
        m.SetColor(BaseColor, color);
        owned.Add(m);
        return m;
    }

    private Transform Part(string partName, Mesh mesh, Material material, Vector3 position)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = position;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return go.transform;
    }

    private Mesh NewMesh(List<Vector3> vertices, List<int> triangles)
    {
        var mesh = new Mesh { name = "AstralSeal (runtime)", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        var uv = new List<Vector2>(vertices.Count); // kemere gore; yalniz cekirdek dokusu kullanir
        foreach (Vector3 p in vertices) uv.Add(new Vector2(p.x / HalfWidth * 0.5f + 0.5f, (p.y - Bottom) / (Apex - Bottom)));
        mesh.SetUVs(0, uv);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        owned.Add(mesh);
        return mesh;
    }

    /// <summary>Merkezinden yelpazelenen cokgenin (saat yonunun tersine) on yuzu ve yan yuzleri.</summary>
    private Mesh Prism(Vector2[] polygon, float thickness)
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        Vector2 middle = Vector2.zero;
        foreach (Vector2 p in polygon) middle += p / polygon.Length;
        float z = thickness * 0.5f;
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Length];
            Triangle(v, t, new Vector3(middle.x, middle.y, z), new Vector3(a.x, a.y, z), new Vector3(b.x, b.y, z));
            Quad(v, t, new Vector3(a.x, a.y, -z), new Vector3(b.x, b.y, -z), new Vector3(b.x, b.y, z), new Vector3(a.x, a.y, z));
        }
        return NewMesh(v, t);
    }

    private Mesh Band(Vector2[] polygon, Vector2 center, float inner, float outer)
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector2 a = polygon[i] - center, b = polygon[(i + 1) % polygon.Length] - center;
            Quad(v, t, center + a * inner, center + a * outer, center + b * outer, center + b * inner);
        }
        return NewMesh(v, t);
    }

    private static void Triangle(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c)
    {
        int n = v.Count;
        v.Add(a); v.Add(b); v.Add(c);
        t.Add(n); t.Add(n + 1); t.Add(n + 2);
    }

    private static void Quad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Triangle(v, t, a, b, c);
        Triangle(v, t, a, c, d);
    }

    // ------------------------------------------------------------------ acilis

    /// <summary>
    /// Son olumun yerinden muhrun onune: koyu bir zemin yarigi, icinde ince kor ve kisa yan dallar. Adim adim cizilir.
    /// Duz, parlak bir serit degildir ki dusman uyarisi sanilmasin.
    /// </summary>
    private void BeginCrack()
    {
        Vector3 from = transform.parent.InverseTransformPoint(Iso3DSettings.Tilt * AstralRoom.ToScene(room.LastKill));
        Vector3 to = transform.localPosition + transform.localRotation * Vector3.forward * 0.1f;
        from.y = to.y = 0f;
        float distance = Vector3.Distance(from, to);
        arrival = Mathf.Clamp(distance / CrackSpeed, 0.2f, 0.75f);
        int steps = Mathf.Clamp(Mathf.CeilToInt(distance / 0.55f), 3, 60);
        Vector3 along = distance > 0.01f ? (to - from) / distance : Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, along);
        var random = new System.Random(4099 + transform.GetSiblingIndex() * 31);
        float Next(float a, float b) => a + (b - a) * (float)random.NextDouble();

        var ember = new List<Vector3>();
        var emberTriangles = new List<int>();
        var fissure = new List<Vector3>();
        var fissureTriangles = new List<int>();
        void Segment(Vector3 a, Vector3 b, float wa, float wb)
        {
            Vector3 across = Vector3.Cross(Vector3.up, (b - a).normalized);
            Vector3 low = Vector3.up * 0.045f, high = Vector3.up * 0.056f; // kakmanin (2,2 cm) ustunde
            Quad(fissure, fissureTriangles, low + a - across * wa, low + b - across * wb, low + b + across * wb, low + a + across * wa);
            Quad(ember, emberTriangles, high + a - across * (wa * 0.3f), high + b - across * (wb * 0.3f), high + b + across * (wb * 0.3f), high + a + across * (wa * 0.3f));
        }

        Vector3 previous = from;
        for (int i = 1; i <= steps; i++)
        {
            float k = (float)i / steps;
            Vector3 point = Vector3.Lerp(from, to, k) + side * (i == steps ? 0f : Next(-0.3f, 0.3f));
            float w0 = Mathf.Lerp(0.035f, 0.1f, (float)(i - 1) / steps), w1 = Mathf.Lerp(0.035f, 0.1f, k);
            Segment(previous, point, w0, w1);
            if (i < steps && Next(0f, 1f) < 0.4f)
            {
                Vector3 direction = Quaternion.AngleAxis(Next(28f, 62f) * (Next(0f, 1f) < 0.5f ? -1f : 1f), Vector3.up) * along;
                Vector3 elbow = point + direction * Next(0.25f, 0.5f);
                Segment(point, elbow, w1 * 0.7f, w1 * 0.4f);
                Segment(elbow, elbow + Vector3.Slerp(direction, along, 0.5f) * Next(0.15f, 0.4f), w1 * 0.4f, 0.004f);
            }
            crackEnds.Add(emberTriangles.Count);
            previous = point;
        }

        fissureMesh = NewMesh(fissure, fissureTriangles);
        crackMesh = NewMesh(ember, emberTriangles);
        Ground("Fissure", fissureMesh, NewMaterial("Universal Render Pipeline/Unlit", Void));
        Ground("Ember", crackMesh, crack);
        Grow(0f);
    }

    private void Ground(string partName, Mesh mesh, Material material)
    {
        Transform t = Part("AstralSeal" + partName, mesh, material, Vector3.zero);
        t.SetParent(transform.parent, false);
        t.localRotation = Quaternion.identity;
        t.gameObject.layer = gameObject.layer;
    }

    private void Grow(float run)
    {
        int step = Mathf.RoundToInt(crackEnds.Count * run);
        var range = new SubMeshDescriptor(0, step > 0 ? crackEnds[step - 1] : 0);
        const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
        crackMesh.SetSubMesh(0, range, flags);
        fissureMesh.SetSubMesh(0, range, flags);
    }

    /// <summary>Portalin ici: kenarda karanlik, iceride odul renginde bulutsu, seyrek yildizlar.</summary>
    private Texture2D Nebula()
    {
        const int w = 64, h = 128;
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false, false)
            { name = "AstralSeal (runtime)", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color[w * h];
        var random = new System.Random(911 + transform.GetSiblingIndex());
        float seed = transform.GetSiblingIndex() * 13.7f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h * 2f - 0.85f;
                float d = Mathf.Sqrt(u * u + v * v * 0.85f);
                float turn = Mathf.Atan2(v, u) + d * 2.6f; // hafif girdap
                float sx = Mathf.Cos(turn) * d, sy = Mathf.Sin(turn) * d;
                float cloud = Mathf.PerlinNoise(seed + sx * 2.2f + 9f, sy * 2.2f + 5f) * 0.65f + Mathf.PerlinNoise(sx * 5.5f + 31f, seed + sy * 5.5f + 17f) * 0.35f;
                float k = Mathf.Pow(Mathf.Clamp01(1.08f - d), 1.5f) * Mathf.Lerp(0.2f, 1.45f, Mathf.Clamp01((cloud - 0.25f) * 1.8f));
                Color c = Color.Lerp(Void, tint, Mathf.Clamp01(k));
                c = Color.Lerp(c, Bone, Mathf.Clamp01(k - 0.75f) * 0.7f);
                if (random.NextDouble() < 0.006) c = Color.Lerp(c, Color.white, 0.75f);
                c.a = 1f;
                pixels[y * w + x] = c;
            }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        owned.Add(texture);
        return texture;
    }

    /// <summary>
    /// Simgenin kopyasi. Koyu (siyah) simgeler koyu madalyonda gorunmez: YALNIZ onlar acik renkli siluete cevrilir; renkli
    /// simgeler ic cizgilerini kaybetmesin diye aynen kalir. Kaynak doku okunabilir olmak zorunda degildir ve degismez.
    /// </summary>
    private Sprite ReadableIcon(Sprite source, out bool silhouette)
    {
        Texture2D original = source.texture;
        Rect r = source.textureRect;
        RenderTexture target = RenderTexture.GetTemporary(original.width, original.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        Graphics.Blit(original, target);
        RenderTexture.active = target;
        int w = Mathf.Max(1, Mathf.RoundToInt(r.width)), h = Mathf.Max(1, Mathf.RoundToInt(r.height));
        var copy = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = "AstralSealIcon (runtime)", hideFlags = HideFlags.DontSave };
        copy.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0, false);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);
        Color32[] pixels = copy.GetPixels32();
        float light = 0f, weight = 0f;
        foreach (Color32 c in pixels)
        {
            light += (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f * c.a;
            weight += c.a;
        }
        silhouette = weight <= 0f || light / weight < DarkIcon;
        if (silhouette)
        {
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, pixels[i].a);
            copy.SetPixels32(pixels);
        }
        copy.Apply(true, true);
        owned.Add(copy);
        Sprite sprite = Sprite.Create(copy, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontSave;
        owned.Add(sprite);
        return sprite;
    }

    private void Update()
    {
        if (door == null) return;
        if (openedAt < 0f)
        {
            float breath = 0.75f + 0.25f * Mathf.Sin(Time.time * 1.3f);
            core.SetColor(BaseColor, Sleep * breath);
            if (door.State != RewardDoor.DoorState.Unlocked) return;
            openedAt = Time.time;
            Color c = door.doorReward != null ? door.doorReward.tintColor : new Color(0.65f, 0.5f, 1f);
            float top = Mathf.Max(0.01f, c.maxColorComponent); // koyu odul rengi de parlasin, tonu ayni kalsin
            // Odulun tonu kalir ama gecenin moruna yaklasir: doygun kirmizi dusman uyarisi sanilmaz.
            tint = Color.Lerp(new Color(c.r / top, c.g / top, c.b / top), Night, 0.3f) * 0.88f;
            tint.a = 1f;
            BeginCrack();
        }

        float age = Time.time - openedAt;
        float run = Mathf.Clamp01(age / arrival);
        if (!grown)
        {
            Grow(run);
            grown = run >= 1f;
        }
        crack.SetColor(BaseColor, Color.Lerp(tint, Bone, 0.4f) * Mathf.Lerp(2.2f, 0.85f, Mathf.Clamp01((age - arrival) / 1.6f)));

        float since = age - arrival;
        if (since < 0f) return;
        Opening = Mathf.Clamp01(since / BreakSeconds);
        if (!lit)
        {
            lit = true;
            Identify();
            core.SetTexture(BaseMap, Nebula());
        }
        bool used = door.State == RewardDoor.DoorState.Used;
        float flash = Mathf.Exp(-since * 4f);
        float pulse = 1f + 0.12f * Mathf.Sin(Time.time * 2.1f);
        core.SetColor(BaseColor, Color.white * ((used ? 2.2f : 1.15f) + flash * 1.2f) * pulse);
        core.SetTextureOffset(BaseMap, new Vector2(Mathf.Sin(Time.time * 0.31f), Mathf.Cos(Time.time * 0.23f)) * 0.018f);
        rift.SetColor(BaseColor, Color.Lerp(tint, Color.white, 0.5f) * ((used ? 3.4f : 1.7f) + flash * 2f) * pulse);
        float open = Mathf.SmoothStep(0f, 1f, Opening);
        riftShape.localScale = new Vector3(open * (0.8f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 1.7f))), open, 1f);
        glow.enabled = true;
        glow.color = tint;
        glow.intensity = (6f + flash * 12f) * open;

        for (int i = 0; i < shards.Count; i++)
        {
            Shard s = shards[i];
            float k = Mathf.Clamp01((since - s.delay) / (BreakSeconds - 0.3f));
            k = 1f - (1f - k) * (1f - k) * (1f - k);
            Vector3 drift = new Vector3(0f, Mathf.Sin(Time.time * 1.1f + s.phase) * 0.035f, 0f) * k;
            s.transform.localPosition = s.rest + s.move * k + drift;
            s.transform.localRotation = Quaternion.Euler(s.spin * k);
            s.transform.localScale = Vector3.one * Mathf.Lerp(1f, s.scale, k);
        }
        DrawFlow(open, used ? 1.2f : 0.85f);
        ShowIcon(open);
    }

    private void ShowIcon(float open)
    {
        Sprite sprite = door.doorReward != null ? door.doorReward.icon : null;
        icon.enabled = sprite != null && open > 0.2f;
        medal.localScale = Vector3.one * (icon.enabled ? open : 0f); // simgesiz odulde (mini boss cikisi) madalyon da yok
        if (!icon.enabled) return;
        if (iconSource != sprite)
        {
            iconSource = sprite;
            bool silhouette = false;
            Sprite seal = KosuKit.Crest(keeper); // Muhurdar belliyse madalyonda da P33 armasi durur
            icon.sprite = seal != null ? seal : ReadableIcon(sprite, out silhouette);
            icon.color = silhouette ? Color.Lerp(tint, Bone, 0.55f) : Color.white;
            float size = Mathf.Max(0.01f, Mathf.Max(icon.sprite.bounds.size.x, icon.sprite.bounds.size.y));
            icon.transform.localScale = Vector3.one * (0.76f / size);
        }
        Camera cam = IsoStage.ActiveCamera;
        if (cam != null) medal.rotation = Quaternion.LookRotation(-cam.transform.forward, cam.transform.up);
    }

    private void OnDestroy()
    {
        if (!ReferenceEquals(door, null)) Dressed.Remove(door);
        foreach (Object o in owned)
            if (o != null) Destroy(o);
        owned.Clear();
    }
}
