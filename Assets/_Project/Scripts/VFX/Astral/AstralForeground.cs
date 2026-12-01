using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Kadrajin alt koselerinde iki koyu on plan silueti. Parcalar sahneye degil KAMERAYA baglidir: pivotlari kadraj
/// kosesidir, +x sag, +y yukari, on yuz -z (sag parca modelde aynalidir). Kamera yalniz okunur; yalniz sahne
/// kamerasinda cizilir (yansima ve 2D yakalama kameralarinda gizlidir). Collider, golge ve isik yoktur.
///
/// Parcanin ekran dikdortgenine kahraman, dusman, uyari yayi ya da yaysiz uyari girerse parca yumusakca solar.
/// Baska korunacak noktalar Protect ile verilebilir. Dilim kapisi ya da AstralFeatures.Foreground kapaliyken cizilmez.
/// </summary>
[DefaultExecutionOrder(700)] // SliceTelegraphs'tan (600) sonra: bu karenin yay durumu okunur
[DisallowMultipleComponent]
public class AstralForeground : MonoBehaviour
{
    [Tooltip("Sol alt kose parcasi (prefab ya da model).")]
    public GameObject leftPrefab;
    [Tooltip("Sag alt kose parcasi (modelde aynali).")]
    public GameObject rightPrefab;
    [Tooltip("Kameradan uzaklik (m); modelin fitDistance degeri.")]
    public float distance = 6f;
    [Tooltip("Solma ve geri gelme hizi (1/sn).")]
    public float fadeOut = 7f;
    public float fadeIn = 1.8f;
    [Tooltip("Ekran dikdortgenine eklenen pay (ekran orani).")]
    [Range(0f, 0.1f)] public float margin = 0.025f;

    public static AstralForeground Instance { get; private set; }

    private sealed class Piece
    {
        public Transform root;
        public Renderer[] renderers;
        public Bounds local;
        public bool right;
        public float fade;
        public bool blocked;
    }

    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private const int MaxPoints = 256;

    private readonly List<Piece> pieces = new List<Piece>(2);
    private readonly Vector2[] points = new Vector2[MaxPoints];
    private int pointCount;
    private readonly Vector3[] extra = new Vector3[32];
    private int extraCount;
    private MaterialPropertyBlock block;
    private Camera stage;

    /// <summary>Parcanin gorunurlugu (0 gizli, 1 tam). Test icin.</summary>
    public float Fade(bool right)
    {
        for (int i = 0; i < pieces.Count; i++)
            if (pieces[i].right == right) return pieces[i].fade;
        return 0f;
    }

    /// <summary>Bu karede korunacak ek bir oyun konumu (LateUpdate'ten once cagrilir; her kare yeniden verilir).</summary>
    public void Protect(Vector2 gameplay, float height = 0f)
    {
        if (extraCount < extra.Length) extra[extraCount++] = new Vector3(gameplay.x, gameplay.y, height);
    }

    private void OnEnable()
    {
        Instance = this;
        block = new MaterialPropertyBlock();
        Add(leftPrefab, false);
        Add(rightPrefab, true);
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        for (int i = 0; i < pieces.Count; i++)
            if (pieces[i].root != null) Destroy(pieces[i].root.gameObject);
        pieces.Clear();
        if (Instance == this) Instance = null;
    }

    private void Add(GameObject prefab, bool right)
    {
        if (prefab == null) return;
        GameObject go = Instantiate(prefab, transform);
        go.name = right ? "Foreground_Right" : "Foreground_Left";
        go.hideFlags = HideFlags.DontSave;
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        int layer = Mathf.Max(0, Iso3DLayer.Index);
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        var piece = new Piece { root = go.transform, renderers = go.GetComponentsInChildren<Renderer>(true), right = right };
        for (int i = 0; i < piece.renderers.Length; i++)
        {
            Renderer r = piece.renderers[i];
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.forceRenderingOff = true;
            if (i == 0) piece.local = r.bounds; // kok kokende oldugu icin dunya siniri yerel sinirdir
            else piece.local.Encapsulate(r.bounds);
        }
        pieces.Add(piece);
    }

    private void LateUpdate()
    {
        stage = AstralSlice.Active && AstralFeatures.Foreground ? IsoStage.ActiveCamera : null;
        if (stage == null || stage.orthographic)
        {
            stage = null;
            for (int i = 0; i < pieces.Count; i++)
            {
                pieces[i].fade = 0f;
                Show(pieces[i], false);
            }
            extraCount = 0;
            return;
        }

        Collect();
        for (int i = 0; i < pieces.Count; i++)
        {
            Piece p = pieces[i];
            Place(p, stage);
            p.blocked = Blocked(ScreenRect(p));
            float target = p.blocked ? 0f : 1f;
            p.fade = Mathf.MoveTowards(p.fade, target, Time.unscaledDeltaTime * (p.blocked ? fadeOut : fadeIn));
            block.SetFloat(FadeId, p.fade);
            for (int r = 0; r < p.renderers.Length; r++)
                if (p.renderers[r] != null) p.renderers[r].SetPropertyBlock(block);
        }
        extraCount = 0;
    }

    // Yalniz sahne kamerasi: yansima kamerasinda ya da 2D yakalamada gorunmez.
    private void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        bool draw = stage != null && camera == stage;
        for (int i = 0; i < pieces.Count; i++)
        {
            if (draw) Place(pieces[i], camera);
            Show(pieces[i], draw && pieces[i].fade > 0.01f);
        }
    }

    private static void Show(Piece p, bool on)
    {
        for (int i = 0; i < p.renderers.Length; i++)
            if (p.renderers[i] != null && p.renderers[i].forceRenderingOff == on) p.renderers[i].forceRenderingOff = !on;
    }

    private void Place(Piece p, Camera cam)
    {
        if (p.root == null) return;
        float halfHeight = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * distance;
        float halfWidth = halfHeight * cam.aspect;
        Transform t = cam.transform;
        p.root.SetPositionAndRotation(
            t.position + t.forward * distance - t.up * halfHeight + t.right * (p.right ? halfWidth : -halfWidth), t.rotation);
    }

    private Rect ScreenRect(Piece p)
    {
        Vector3 min = new Vector3(9f, 9f), max = new Vector3(-9f, -9f);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = p.local.center + Vector3.Scale(p.local.extents,
                new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            Vector3 vp = stage.WorldToViewportPoint(p.root.TransformPoint(corner));
            min = Vector3.Min(min, vp);
            max = Vector3.Max(max, vp);
        }
        return Rect.MinMaxRect(min.x - margin, min.y - margin, max.x + margin, max.y + margin);
    }

    private bool Blocked(Rect rect)
    {
        for (int i = 0; i < pointCount; i++)
            if (rect.Contains(points[i])) return true;
        return false;
    }

    private void Collect()
    {
        pointCount = 0;
        Transform hero = AstralTempoDriver.Instance != null ? AstralTempoDriver.Instance.Hero : null;
        if (hero != null) Body(hero.position);

        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyBase enemy = enemies[i];
            if (enemy == null) continue;
            Vector2 at = enemy.transform.position;
            Body(World(at, 0f));
            if (!enemy.TryGetComponent(out EnemyAttackTelegraph warning)) continue;
            if (warning.TryGetWedge(out EnemyAttackTelegraph.WedgeState w)) Wedge(at, w);
            else if (warning.IsWarning) Point(World(at, 3.2f)); // yaysiz uyari: basustu isaret
        }
        for (int i = 0; i < extraCount; i++) Point(World(extra[i], extra[i].z));
    }

    // Ayak, govde, bas ve basustu cubugu.
    private void Body(Vector3 foot)
    {
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        Point(foot);
        Point(foot + up);
        Point(foot + up * 2f);
        Point(foot + up * 2.8f);
        Point(foot + Vector3.right * 0.8f + up);
        Point(foot - Vector3.right * 0.8f + up);
    }

    private void Wedge(Vector2 origin, EnemyAttackTelegraph.WedgeState w)
    {
        float aim = Mathf.Atan2(w.direction.y, w.direction.x);
        float half = Mathf.Min(w.arcDegrees, 360f) * 0.5f * Mathf.Deg2Rad;
        for (int a = 0; a <= 6; a++)
        {
            float angle = aim + Mathf.Lerp(-half, half, a / 6f);
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            for (int r = 1; r <= 3; r++) Point(World(origin + dir * Mathf.Lerp(w.inner, w.reach, r / 3f), 0f));
        }
    }

    private void Point(Vector3 world)
    {
        if (pointCount >= MaxPoints) return;
        Vector3 vp = stage.WorldToViewportPoint(world);
        if (vp.z > 0f) points[pointCount++] = vp;
    }

    private static Vector3 World(Vector2 gameplay, float height)
        => new Vector3(gameplay.x, gameplay.y, Iso3DSettings.DepthForY(gameplay.y)) + Iso3DSettings.Tilt * Vector3.up * height;
}
