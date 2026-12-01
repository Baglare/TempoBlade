using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>AstralFX shader'indaki turler (UV1.x).</summary>
public enum AstralFxKind
{
    Shard = 0,
    Flare = 1,
    Seal = 2,
    Shock = 3,
    ClashLine = 4,
    Implosion = 5,
    AccentLine = 6,
    Halo = 7,
    Arc = 8
}

/// <summary>
/// Butun anlik efektlerin tek dinamik agi: sabit boyutlu havuz, tek malzeme, tek cizim. Calisirken cop uretmez
/// (listeler bir kez ayrilir). Doluysa yeni kiymikler atlanir, ana bicimler en eski kiymigin yerine gecer.
/// </summary>
public sealed class AstralFxBatch
{
    private const int Capacity = 320;
    private const int ArcSegments = 48;

    private struct Item
    {
        public bool alive;
        public AstralFxKind kind;
        public bool billboard;
        public Vector3 position;
        public Vector3 axisX;   // yari boyut dahil
        public Vector3 axisY;
        public Vector3 velocity;
        public float drag;
        public float gravity;
        public float spin;
        public Color color;
        public Color color2;
        public float age;
        public float life;
        public float seed;
        public Vector3 p;
        // Yay
        public float angleStart;
        public float angleSweep;
        public float inner;
        public float outer;
        public float sweepStart;
        public float sweepTime;
        public Transform follow;
        public Vector3 followOffset;
    }

    private readonly Item[] items = new Item[Capacity];
    private int cursor;

    private readonly GameObject go;
    private readonly Mesh mesh;
    private readonly MeshRenderer renderer;
    private readonly List<Vector3> vertices = new List<Vector3>(Capacity * 24);
    private readonly List<Vector3> normals = new List<Vector3>(Capacity * 24);
    private readonly List<Color> colors = new List<Color>(Capacity * 24);
    private readonly List<Vector4> uv0 = new List<Vector4>(Capacity * 24);
    private readonly List<Vector4> uv1 = new List<Vector4>(Capacity * 24);
    private readonly List<Vector4> uv2 = new List<Vector4>(Capacity * 24);
    private readonly List<int> indices = new List<int>(Capacity * 36);

    private bool haloOn;
    private Vector3 haloPosition;
    private float haloRadius;
    private Vector2 haloParams;
    private Color haloColor, haloGlow;

    public Vector3 Up = Vector3.up;
    public int AliveCount { get; private set; }
    /// <summary>Yalniz olcum: zemindeki mekanik yay cizilmez (kopuk gorunen parcanin kaynagini gostermek icin).</summary>
    public bool MuteArcs;
    public int VertexCount => vertices.Count;

    public AstralFxBatch(Transform parent, Material material, int layer)
    {
        go = new GameObject("AstralFxBatch") { hideFlags = HideFlags.DontSave, layer = Mathf.Max(0, layer) };
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        mesh = new Mesh { name = "AstralFxBatch", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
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
        for (int i = 0; i < Capacity; i++) items[i].alive = false;
        haloOn = false;
    }

    // ------------------------------------------------------------------ ekleme

    private int Take(bool important)
    {
        for (int n = 0; n < Capacity; n++)
        {
            cursor = (cursor + 1) % Capacity;
            if (!items[cursor].alive) return cursor;
        }
        if (!important) return -1;
        int oldest = -1;
        float best = -1f;
        for (int i = 0; i < Capacity; i++)
        {
            if (items[i].kind != AstralFxKind.Shard) continue;
            float k = items[i].age / Mathf.Max(0.01f, items[i].life);
            if (k > best) { best = k; oldest = i; }
        }
        return oldest;
    }

    /// <summary>Kameraya bakan ya da verilen eksenlerde duran dortgen. axisX/axisY yari boyutu da tasir.</summary>
    public void AddQuad(AstralFxKind kind, Vector3 position, Vector3 axisX, Vector3 axisY, bool billboard,
        Color a, Color b, float life, Vector3 p, float seed)
    {
        int i = Take(true);
        if (i < 0) return;
        items[i] = new Item
        {
            alive = true, kind = kind, billboard = billboard, position = position, axisX = axisX, axisY = axisY,
            color = a, color2 = b, life = Mathf.Max(0.02f, life), p = p, seed = seed
        };
    }

    public void AddShard(Vector3 position, Vector3 velocity, float length, Color a, Color b, float life, float gravity, float seed)
    {
        int i = Take(false);
        if (i < 0) return;
        items[i] = new Item
        {
            alive = true, kind = AstralFxKind.Shard, position = position, velocity = velocity,
            axisX = new Vector3(length, 0f, 0f), color = a, color2 = b, life = Mathf.Max(0.05f, life),
            drag = 5.5f, gravity = gravity, spin = (seed - 0.5f) * 14f, seed = seed
        };
    }

    /// <summary>
    /// Mekanik yay: merkez, dis yaricap (erisim) ve aci prosedurel hasar yayiyla birebir aynidir. Oynanis XY duzleminde
    /// cizilir (oyun biriminde daire), sonra zemin derinligine tasinir; yani ekranda gercek isabet alaniyla ust ustedir.
    /// sweepSign: +1 artan aci yonunde (saat yonunun tersi), -1 ters. sweepStart, savurusun basladigi sn.
    /// </summary>
    public void AddArc(Transform follow, Vector2 origin, Vector2 direction, float range, float arcDegrees, float innerRatio,
        float sweepSign, float sweepStart, float sweepTime, float life, float height, Color a, Color b, float brush, float seed)
    {
        int i = Take(true);
        if (i < 0) return;
        float centre = Mathf.Atan2(direction.y, direction.x);
        float half = arcDegrees * 0.5f * Mathf.Deg2Rad;
        Vector3 followOffset = follow != null ? new Vector3(origin.x - follow.position.x, origin.y - follow.position.y, height)
            : new Vector3(origin.x, origin.y, height);
        items[i] = new Item
        {
            alive = true, kind = AstralFxKind.Arc, follow = follow, followOffset = followOffset,
            angleStart = centre - half * sweepSign, angleSweep = half * 2f * sweepSign,
            outer = range, inner = range * innerRatio, sweepStart = sweepStart, sweepTime = Mathf.Max(0.01f, sweepTime),
            color = a, color2 = b, life = Mathf.Max(0.05f, life), p = new Vector3(0f, brush, 0f), seed = seed
        };
    }

    /// <summary>T4 halesi (kalici oge; her kare yazilir, gorunurluk 0 ise kapanir).</summary>
    public void SetHalo(bool on, Vector3 position, float radius, float remaining01, float thickness, Color ring, Color glow)
    {
        haloOn = on;
        haloPosition = position;
        haloRadius = radius;
        haloParams = new Vector2(remaining01, thickness);
        haloColor = ring;
        haloGlow = glow;
    }

    // ------------------------------------------------------------------ adim ve ag

    public void Step(float dt, Camera cam)
    {
        AliveCount = 0;
        for (int i = 0; i < Capacity; i++)
        {
            if (!items[i].alive) continue;
            items[i].age += dt;
            if (items[i].age >= items[i].life)
            {
                items[i].alive = false;
                items[i].follow = null;
                continue;
            }
            AliveCount++;
            if (items[i].kind != AstralFxKind.Shard) continue;
            items[i].velocity *= Mathf.Exp(-items[i].drag * dt);
            items[i].velocity -= Up * (items[i].gravity * dt);
            items[i].position += items[i].velocity * dt;
        }
        Build(cam);
    }

    private void Build(Camera cam)
    {
        vertices.Clear();
        normals.Clear();
        colors.Clear();
        uv0.Clear();
        uv1.Clear();
        uv2.Clear();
        indices.Clear();

        Vector3 camRight = cam != null ? cam.transform.right : Vector3.right;
        Vector3 camUp = cam != null ? cam.transform.up : Up;
        Vector3 camForward = cam != null ? cam.transform.forward : Vector3.forward;

        for (int i = 0; i < Capacity; i++)
        {
            if (!items[i].alive) continue;
            switch (items[i].kind)
            {
                case AstralFxKind.Shard: BuildShard(ref items[i], camForward); break;
                case AstralFxKind.Arc:
                    if (!MuteArcs) BuildArc(ref items[i]);
                    break;
                default: BuildQuad(ref items[i], camRight, camUp); break;
            }
        }

        if (haloOn)
        {
            AppendQuad(haloPosition, camRight * haloRadius, camUp * haloRadius, haloColor, haloGlow,
                new Vector2(0.5f, 0f), new Vector4((float)AstralFxKind.Halo, haloParams.x, haloParams.y, 0f));
        }

        bool any = vertices.Count > 0;
        if (renderer.enabled != any) renderer.enabled = any;
        if (!any) return;

        mesh.Clear(true);
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uv0);
        mesh.SetUVs(1, uv1);
        mesh.SetUVs(2, uv2);
        mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
    }

    private void BuildQuad(ref Item it, Vector3 camRight, Vector3 camUp)
    {
        Vector3 x = it.axisX;
        Vector3 y = it.axisY;
        if (it.billboard)
        {
            x = camRight * it.axisX.x + camUp * it.axisX.y;
            y = camRight * it.axisY.x + camUp * it.axisY.y;
        }
        AppendQuad(it.position, x, y, it.color, it.color2, new Vector2(it.age / it.life, it.seed),
            new Vector4((float)it.kind, it.p.x, it.p.y, it.p.z));
    }

    private void AppendQuad(Vector3 c, Vector3 x, Vector3 y, Color a, Color b, Vector2 lifeSeed, Vector4 kind)
    {
        int start = vertices.Count;
        Vector3 n = Vector3.Cross(x, y).normalized;
        Add(c - x - y, n, a, b, new Vector4(0f, 0f, lifeSeed.x, lifeSeed.y), kind);
        Add(c + x - y, n, a, b, new Vector4(1f, 0f, lifeSeed.x, lifeSeed.y), kind);
        Add(c + x + y, n, a, b, new Vector4(1f, 1f, lifeSeed.x, lifeSeed.y), kind);
        Add(c - x + y, n, a, b, new Vector4(0f, 1f, lifeSeed.x, lifeSeed.y), kind);
        indices.Add(start);
        indices.Add(start + 2);
        indices.Add(start + 1);
        indices.Add(start);
        indices.Add(start + 3);
        indices.Add(start + 2);
    }

    private void Add(Vector3 position, Vector3 normal, Color a, Color b, Vector4 t0, Vector4 t1)
    {
        vertices.Add(position);
        normals.Add(normal);
        colors.Add(a);
        uv0.Add(t0);
        uv1.Add(t1);
        uv2.Add(b);
    }

    // Uzun, dort yuzlu, sivri bir elmas: on ucu uzun, arkasi kisa. Yuzeyler duz normallidir (cam kiymigi).
    private void BuildShard(ref Item it, Vector3 camForward)
    {
        float k = it.age / it.life;
        float length = it.axisX.x * (1f - k * k * 0.75f);
        float speed = it.velocity.magnitude;
        Vector3 dir = speed > 0.01f ? it.velocity / speed : Up;
        Vector3 side = Vector3.Cross(dir, camForward);
        if (side.sqrMagnitude < 1e-5f) side = Vector3.Cross(dir, Vector3.up);
        side.Normalize();
        Quaternion roll = Quaternion.AngleAxis((it.spin * it.age + it.seed * 6.28f) * Mathf.Rad2Deg, dir);
        side = roll * side;
        Vector3 other = Vector3.Cross(dir, side);
        float w = length * (0.10f + 0.06f * it.seed);
        Vector3 tip = it.position + dir * (length * 0.72f);
        Vector3 tail = it.position - dir * (length * 0.28f);
        Vector3 s0 = it.position + side * w;
        Vector3 s1 = it.position + other * (w * 0.45f);
        Vector3 s2 = it.position - side * w;
        Vector3 s3 = it.position - other * (w * 0.45f);

        Color a = it.color;
        a.a *= 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
        Vector4 t0 = new Vector4(0.5f, 0.5f, k, it.seed);
        Vector4 t1 = Vector4.zero;
        Triangle(tip, s0, s1, a, it.color2, t0, t1);
        Triangle(tip, s1, s2, a, it.color2, t0, t1);
        Triangle(tip, s2, s3, a, it.color2, t0, t1);
        Triangle(tip, s3, s0, a, it.color2, t0, t1);
        Triangle(tail, s1, s0, a, it.color2, t0, t1);
        Triangle(tail, s2, s1, a, it.color2, t0, t1);
        Triangle(tail, s3, s2, a, it.color2, t0, t1);
        Triangle(tail, s0, s3, a, it.color2, t0, t1);
    }

    private void Triangle(Vector3 p0, Vector3 p1, Vector3 p2, Color a, Color b, Vector4 t0, Vector4 t1)
    {
        int start = vertices.Count;
        Vector3 n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
        Add(p0, n, a, b, t0, t1);
        Add(p1, n, a, b, t0, t1);
        Add(p2, n, a, b, t0, t1);
        indices.Add(start);
        indices.Add(start + 1);
        indices.Add(start + 2);
    }

    private void BuildArc(ref Item it)
    {
        if (it.age < it.sweepStart - 0.02f) return; // hazirlikta gorunmez
        Vector2 origin = it.follow != null
            ? new Vector2(it.follow.position.x + it.followOffset.x, it.follow.position.y + it.followOffset.y)
            : new Vector2(it.followOffset.x, it.followOffset.y);
        float head = Mathf.Clamp01((it.age - it.sweepStart) / it.sweepTime);
        head = head * head * (3f - 2f * head) * 1.02f;
        float fadeLife = Mathf.Clamp01((it.age - it.sweepStart) / Mathf.Max(0.02f, it.life - it.sweepStart));
        Vector4 kind = new Vector4((float)AstralFxKind.Arc, head, it.p.y, 0f);

        int start = vertices.Count;
        for (int s = 0; s <= ArcSegments; s++)
        {
            float u = s / (float)ArcSegments;
            float angle = it.angleStart + it.angleSweep * u;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            AddGround(origin.x + cos * it.inner, origin.y + sin * it.inner, it.followOffset.z, ref it, new Vector4(u, 0f, fadeLife, it.seed), kind);
            AddGround(origin.x + cos * it.outer, origin.y + sin * it.outer, it.followOffset.z, ref it, new Vector4(u, 1f, fadeLife, it.seed), kind);
        }
        for (int s = 0; s < ArcSegments; s++)
        {
            int v = start + s * 2;
            indices.Add(v);
            indices.Add(v + 1);
            indices.Add(v + 3);
            indices.Add(v);
            indices.Add(v + 3);
            indices.Add(v + 2);
        }
    }

    private void AddGround(float x, float y, float height, ref Item it, Vector4 t0, Vector4 t1)
    {
        Vector3 p = new Vector3(x, y, Iso3DSettings.DepthForY(y)) + Up * height;
        Add(p, Up, it.color, it.color2, t0, t1);
    }
}
