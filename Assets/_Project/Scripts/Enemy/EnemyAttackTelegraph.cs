using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dusman saldiri uyarisi (telegraph): oyuncu vurusun NE ZAMAN ve NEREYE gelecegini gorsun.
/// - Bas ustu isaret: saldiri hazirlanirken dolan kizil elmas; vurus aninda beyaz parlar, sonra soner.
/// - Yer yayi (yakin dovus): vurulacak alani gosteren kizil dilim; ici vurus anina kadar merkezden disa dolar.
/// EnemyBase calisma aninda ekler; sahne/prefab degismez. Warn(...) ile acik sure verilir.
/// Sure verilmeyen saldirilarda (EmitCombatAction) yalnizca kisa bir bas ustu uyari gosterilir.
/// </summary>
[DisallowMultipleComponent]
public class EnemyAttackTelegraph : MonoBehaviour
{
    public static bool Enabled = true;

    [Tooltip("Sure verilmeyen saldirilarda bas ustu uyarinin suresi (sn).")]
    public float fallbackDuration = 0.45f;
    public float markerSize = 0.42f;
    [Tooltip("Parry'lenebilir saldiri uyarisi (mor).")]
    public Color warnColor = new Color(0.65f, 0.55f, 0.98f, 1f);
    [Tooltip("Parry'lenemez agir saldiri uyarisi (kizil): kac ya da carpis.")]
    public Color heavyColor = new Color(0.94f, 0.27f, 0.27f, 1f);

    /// <summary>Uyari suruyor ve vurus henuz gelmedi.</summary>
    public bool IsWarning => active && Time.time < hitTime;
    /// <summary>Vurusa kalan sure (sn).</summary>
    public float TimeUntilHit => Mathf.Max(0f, hitTime - Time.time);
    /// <summary>Su anki uyari parry'lenemez agir saldiri mi.</summary>
    public bool IsHeavy => heavy && active;

    private bool heavy;
    private Color CurrentColor => heavy ? heavyColor : warnColor;
    /// <summary>Yay yalniz Onsezi ile gorunuyorsa hayalet rengi (mor), yoksa tehdit rengi.</summary>
    private Color WedgeColor => !AttackRangeDisplay.Visible && OnseziSystem.Reveals(this) ? OnseziSystem.GhostColor : CurrentColor;

    /// <summary>Bu karede cizilen yer yayinin durumu (salt okunur; yay neyse odur).</summary>
    public struct WedgeState
    {
        public Vector2 direction;
        public float inner, reach, arcDegrees, fill, alpha;
        public bool striking, heavy;
        public Color color;
    }

    private WedgeState wedgeState;
    private int wedgeFrame = -1;

    /// <summary>Vurusa kalan sure (sn); uyari yoksa ya da vurus gectiyse negatif.</summary>
    public float SecondsUntilHit => active ? hitTime - Time.time : -1f;
    /// <summary>Uyarinin yer yayi var mi (yakin dovus; menzil ve yon bilinir).</summary>
    public bool HasWedge => active && hasWedge;
    public Vector2 WedgeDirection => wedgeDir;
    public float WedgeReach => wedgeReach;
    public float WedgeArc => wedgeArc;

    /// <summary>Yay bu karede gorunuyorsa durumu. Baska karenin durumu verilmez.</summary>
    public bool TryGetWedge(out WedgeState state)
    {
        state = wedgeState;
        return active && hasWedge && wedgeFrame == Time.frameCount;
    }

    /// <summary>
    /// Dilim cizicisi bu yayi BU KAREDE cizdi: eski ag yalniz bu kare gizlenir. Eski ag her LateUpdate'te yeniden acildigi
    /// icin onay gelmezse (shader yok, cizici kapali, hata) gorunur kalir. Kalici ya da statik bir anahtar yoktur.
    /// </summary>
    public void ConfirmWedgeDrawn()
    {
        if (AstralSlice.Active && wedgeFrame == Time.frameCount && wedgeRenderer != null) wedgeRenderer.enabled = false;
    }

    private Transform marker;
    private SpriteRenderer markerRenderer;
    private GameObject wedgeObject;
    private Mesh wedgeMesh;
    private MeshRenderer wedgeRenderer;

    private float startTime;
    private float hitTime;
    private float fadeUntil;
    private bool active;
    private bool hasWedge;
    private Vector2 wedgeDir;
    private float wedgeInner, wedgeReach, wedgeArc;
    private int fallbackFrame = -1;
    private int explicitFrame = -1;

    private static Sprite diamondSprite;
    private static Material sharedMaterial;

    /// <summary>
    /// Saldiri uyarisini baslatir. secondsUntilHit sonra vurus gelir.
    /// reach > 0 ise yerde nisan yonune dogru arcDegrees genisliginde, reach menzilinde bir yay da cizilir.
    /// </summary>
    public void Warn(float secondsUntilHit, Vector2 aim = default, float reach = 0f, float arcDegrees = 0f, float inner = 0.25f, bool isHeavy = false)
    {
        if (!Enabled) return;
        explicitFrame = Time.frameCount;
        Begin(Mathf.Max(0.05f, secondsUntilHit));
        heavy = isHeavy;
        hasWedge = reach > 0.05f && arcDegrees > 1f;
        if (hasWedge)
        {
            wedgeDir = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
            wedgeReach = reach;
            wedgeArc = Mathf.Min(arcDegrees, 360f);
            wedgeInner = Mathf.Clamp(inner, 0f, reach * 0.8f);
        }
    }

    /// <summary>Sinirli hedef izleme (F3): uyari yayi nisanla birlikte doner. Sure degismez.</summary>
    public void SetAim(Vector2 aim)
    {
        if (!hasWedge || aim.sqrMagnitude <= 0.0001f) return;
        wedgeDir = aim.normalized;
    }

    /// <summary>Sure bilinmeyen saldirilar icin: ayni karede acik bir Warn yoksa kisa bas ustu uyari.</summary>
    public void WarnFallback()
    {
        if (!Enabled) return;
        fallbackFrame = Time.frameCount;
    }

    /// <summary>Uyariyi hemen kaldirir (sersemleme, olum, parry).</summary>
    public void Cancel()
    {
        active = false;
        fadeUntil = 0f;
        hasWedge = false;
        if (markerRenderer != null) markerRenderer.enabled = false;
        if (wedgeRenderer != null) wedgeRenderer.enabled = false;
    }

    private void Begin(float seconds)
    {
        EnsureVisuals();
        startTime = Time.time;
        hitTime = startTime + seconds;
        fadeUntil = hitTime + 0.18f;
        active = true;
        hasWedge = false;
        heavy = false;
    }

    private void LateUpdate()
    {
        // Ayni karede acik Warn gelmediyse kisa uyari ver (Warn, EmitCombatAction'dan sonra cagriliyor).
        if (fallbackFrame >= 0 && fallbackFrame != explicitFrame && Time.frameCount > fallbackFrame)
        {
            if (!active || Time.time > hitTime) Begin(fallbackDuration);
            fallbackFrame = -1;
        }
        else if (fallbackFrame == explicitFrame)
        {
            fallbackFrame = -1;
        }

        if (!active || markerRenderer == null) return;

        float now = Time.time;
        if (now > fadeUntil)
        {
            Cancel();
            return;
        }

        float duration = Mathf.Max(0.01f, hitTime - startTime);
        float t = Mathf.Clamp01((now - startTime) / duration);
        bool striking = now >= hitTime;
        float after = striking ? Mathf.Clamp01((now - hitTime) / 0.18f) : 0f;

        // Bas ustu isaret
        marker.position = MarkerPosition();
        float pulse = 1f + Mathf.Sin(now * Mathf.Lerp(8f, 26f, t)) * 0.12f * t;
        Color wc = CurrentColor;
        float s = markerSize * (heavy ? 1.45f : 1f) * (striking ? Mathf.Lerp(1.5f, 0.6f, after) : Mathf.Lerp(0.6f, 1f, t) * pulse);
        marker.localScale = new Vector3(s, s, 1f);
        Color c = striking ? Color.Lerp(Color.white, wc, after) : Color.Lerp(new Color(wc.r, wc.g, wc.b, 0.35f), wc, t);
        c.a *= striking ? 1f - after : 1f;
        markerRenderer.color = c;
        markerRenderer.enabled = true;

        // Yer yayi
        if (hasWedge)
        {
            float fill = striking ? 1f : t;
            float alpha = striking ? 1f - after : 1f;
            BuildWedge(fill, alpha, striking);
            wedgeObject.transform.position = transform.position;
            // Durum (wedgeState) her zaman yazilir: bakis, ekran korumasi ve analiz onu okur. Yalniz cizim ayara bagli.
            wedgeRenderer.enabled = AttackRangeDisplay.VisibleFor(this);
            wedgeState = new WedgeState
            {
                direction = wedgeDir, inner = wedgeInner, reach = wedgeReach, arcDegrees = wedgeArc,
                fill = fill, alpha = alpha, striking = striking, heavy = heavy, color = WedgeColor
            };
            wedgeFrame = Time.frameCount;
        }
        else if (wedgeRenderer != null)
        {
            wedgeRenderer.enabled = false;
        }
    }

    /// <summary>Bas ustu isaretin konumu: 3D modelin ekrandaki tepesinin biraz ustu (model ~1.8 m, 35 derece yatik).</summary>
    private const float MarkerHeight = 1.6f;

    private Vector3 MarkerPosition()
    {
        return new Vector3(transform.position.x, transform.position.y + MarkerHeight, 0f);
    }

    // ------------------------------------------------------------ gorseller

    private void EnsureVisuals()
    {
        if (markerRenderer != null) return;

        var go = new GameObject("AttackTelegraphMarker");
        go.hideFlags = HideFlags.DontSave;
        marker = go.transform;
        markerRenderer = go.AddComponent<SpriteRenderer>();
        markerRenderer.sprite = DiamondSprite;
        markerRenderer.sharedMaterial = SharedMaterial;
        SetSorting(markerRenderer, "WorldUI", 50);
        markerRenderer.enabled = false;

        wedgeObject = new GameObject("AttackTelegraphWedge");
        wedgeObject.hideFlags = HideFlags.DontSave;
        wedgeMesh = new Mesh { name = "AttackTelegraphWedge" };
        wedgeMesh.MarkDynamic();
        wedgeObject.AddComponent<MeshFilter>().sharedMesh = wedgeMesh;
        wedgeRenderer = wedgeObject.AddComponent<MeshRenderer>();
        wedgeRenderer.sharedMaterial = SharedMaterial;
        wedgeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        wedgeRenderer.receiveShadows = false;
        SetSorting(wedgeRenderer, "GroundVFX", 10);
        wedgeRenderer.enabled = false;
    }

    private static void SetSorting(Renderer r, string layer, int order)
    {
        int id = SortingLayer.NameToID(layer);
        if (SortingLayer.IsValid(id)) r.sortingLayerID = id;
        r.sortingOrder = order;
    }

    private readonly List<Vector3> verts = new List<Vector3>();
    private readonly List<Color> cols = new List<Color>();
    private readonly List<int> tris = new List<int>();

    private void BuildWedge(float fill, float alpha, bool striking)
    {
        verts.Clear(); cols.Clear(); tris.Clear();
        const int seg = 20;
        float half = wedgeArc * 0.5f;
        float baseAngle = Mathf.Atan2(wedgeDir.y, wedgeDir.x) * Mathf.Rad2Deg;
        float fillR = Mathf.Lerp(wedgeInner, wedgeReach, fill);

        Color wc = WedgeColor;
        Color area = new Color(wc.r, wc.g, wc.b, (heavy ? 0.24f : 0.16f) * alpha);
        Color filled = striking ? new Color(1f, 0.9f, 0.9f, 0.55f * alpha) : new Color(wc.r, wc.g, wc.b, 0.38f * alpha);
        Color edge = new Color(wc.r, wc.g, wc.b, 0.85f * alpha);

        AddBand(baseAngle, half, seg, wedgeInner, wedgeReach, area, area);           // tum alan (soluk)
        AddBand(baseAngle, half, seg, wedgeInner, fillR, filled, filled);            // dolan kisim
        AddBand(baseAngle, half, seg, wedgeReach - (heavy ? 0.14f : 0.06f), wedgeReach, edge, edge);   // dis kenar (agirda kalin)

        wedgeMesh.Clear();
        wedgeMesh.SetVertices(verts);
        wedgeMesh.SetColors(cols);
        wedgeMesh.SetTriangles(tris, 0);
        wedgeMesh.RecalculateBounds();
    }

    private void AddBand(float baseAngle, float half, int seg, float r0, float r1, Color c0, Color c1)
    {
        if (r1 <= r0 + 0.001f) return;
        int start = verts.Count;
        for (int i = 0; i <= seg; i++)
        {
            float a = (baseAngle - half + wedgeArc * i / seg) * Mathf.Deg2Rad;
            var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            verts.Add(d * r0); cols.Add(c0);
            verts.Add(d * r1); cols.Add(c1);
        }
        for (int i = 0; i < seg; i++)
        {
            int v = start + i * 2;
            tris.Add(v); tris.Add(v + 1); tris.Add(v + 3);
            tris.Add(v); tris.Add(v + 3); tris.Add(v + 2);
        }
    }

    private static Material SharedMaterial
    {
        get
        {
            if (sharedMaterial != null) return sharedMaterial;
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            sharedMaterial = new Material(shader) { name = "AttackTelegraph", hideFlags = HideFlags.DontSave };
            return sharedMaterial;
        }
    }

    private static Sprite DiamondSprite
    {
        get
        {
            if (diamondSprite != null) return diamondSprite;
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "TelegraphDiamond", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - size * 0.5f), dy = Mathf.Abs(y + 0.5f - size * 0.5f);
                float d = (dx + dy) / (size * 0.5f); // elmas mesafesi
                float a = Mathf.Clamp01((1f - d) * size * 0.5f);
                float inner = Mathf.Clamp01((0.55f - d) * size * 0.5f);
                byte v = (byte)Mathf.RoundToInt(Mathf.Lerp(255f, 255f, inner));
                px[y * size + x] = new Color32(v, v, v, (byte)Mathf.RoundToInt(Mathf.Max(a * 0.85f, inner) * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            diamondSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            diamondSprite.hideFlags = HideFlags.DontSave;
            return diamondSprite;
        }
    }

    private void OnDisable() => Cancel();

    private void OnDestroy()
    {
        if (marker != null) Destroy(marker.gameObject);
        if (wedgeObject != null) Destroy(wedgeObject);
        if (wedgeMesh != null) Destroy(wedgeMesh);
    }
}
