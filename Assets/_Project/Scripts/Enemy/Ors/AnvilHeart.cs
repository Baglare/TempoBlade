using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ors Parcasi'nin okunurlugu (yazi-masasi-2 3.1 "okunurluk ilk risk"): govdedeki kalp ISABET RITMINI CALAR. Sayac dolarken
/// kalp, oyuncunun Ors'e indirdigi vuruslarin araliklariyla dongude atar (AnvilTally.BeatPattern): oyuncu geri gelecek
/// zinciri vurmadan ONCE kendi ritmi olarak duyar/gorur. Ustte sayac kadar isik (en cok 6) yanar; faz 2'de yedinci isik
/// kizildir (fazlalik darbe). Zincir surerken isiklar her darbede birer soner; sendelemede kalp griye doner.
/// Ses (AnvilHeartSound): dongudeki her atis duyulur, sayac doldukca perdesi yukselir; faz 2'de kizil darbe bekliyorsa dongu
/// boguk bir vurusla kapanir. Zincir ve sendeleme sirasinda kalp susar (darbelerin kendi sesi var).
/// Gorsel: calisma aninda kurulan URP Unlit ilkelleri, Visual3D katmaninda modelin pozunu izler (modelin ModelHitFlash
/// malzemelerine dokunmaz; ayri kok).
/// </summary>
public sealed class AnvilHeart : MonoBehaviour
{
    [SerializeField] private Vector3 heartLocal = new Vector3(0f, 1.05f, 0.42f);
    [SerializeField] private float heartSize = 0.34f;
    [SerializeField] private float pipHeight = 2.45f;
    [Tooltip("Govde olculunce: kalp boyun bu oraninda (gogus), isiklar tepenin bu kadar ustunde.")]
    [SerializeField] private float heartHeight01 = 0.66f;
    [SerializeField] private float pipAboveTop = 0.35f;
    [SerializeField] private float pipSpacing = 0.24f;
    [SerializeField] private float pipSize = 0.15f;

    private static readonly Color Ember = new Color(1f, 0.42f, 0.12f, 1f);
    private static readonly Color Dim = new Color(0.25f, 0.1f, 0.06f, 1f);
    private static readonly Color Crimson = new Color(1f, 0.08f, 0.12f, 1f);
    private static readonly Color Ash = new Color(0.55f, 0.55f, 0.58f, 1f);

    private EnemyBoss boss;
    private Transform root;
    private Transform heart;
    private Material heartMat;
    private readonly List<Transform> pips = new List<Transform>();
    private readonly List<Material> pipMats = new List<Material>();
    private readonly List<float> beats = new List<float>();
    private float loopStart;
    private int lastCount;
    private float lastBlowAt = -9f;
    private float staggerFlashUntil = -9f;
    private int soundLoop = -1;
    private int soundBeat;

    /// <summary>Olcum ve test: yanan isik ve son kalp atis gucu (0..1).</summary>
    public int LitPips { get; private set; }
    public bool CrimsonPipLit { get; private set; }
    public float Pulse { get; private set; }

    private void Awake()
    {
        boss = GetComponent<EnemyBoss>();
        Build();
        EnemyBoss.OnAnvilBlow += OnBlow;
        EnemyBoss.OnAnvilVolleyEnd += OnVolleyEnd;
    }

    private void OnDestroy()
    {
        EnemyBoss.OnAnvilBlow -= OnBlow;
        EnemyBoss.OnAnvilVolleyEnd -= OnVolleyEnd;
        if (root != null) Destroy(root.gameObject);
    }

    private void OnBlow(EnemyBoss b, int index, ThreatOutcome o, bool crimson, float windup)
    {
        if (b == boss) lastBlowAt = Time.time;
    }

    private void OnVolleyEnd(EnemyBoss b, bool staggered, int parryable, int perfect, bool crimsonLanded)
    {
        if (b == boss && staggered) staggerFlashUntil = Time.time + EnemyBoss.AnvilStaggerSeconds;
    }

    private static Material Unlit(Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Sprites/Default");
        var m = new Material(s);
        Tint(m, c);
        return m;
    }

    private static void Tint(Material m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    private Transform Prim(PrimitiveType type, string name, float size, out Material mat, Color c)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        go.transform.SetParent(root, false);
        go.transform.localScale = Vector3.one * size;
        var r = go.GetComponent<Renderer>();
        mat = Unlit(c);
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    private void Build()
    {
        root = new GameObject("OrsKalbi").transform;
        heart = Prim(PrimitiveType.Sphere, "Kalp", heartSize, out heartMat, Dim);
        heart.localPosition = heartLocal;
        for (int i = 0; i < AnvilTally.MaxCountPhase2; i++)
        {
            Material m;
            Transform p = Prim(PrimitiveType.Cube, "Isik" + (i + 1), pipSize, out m, Dim);
            float x = (i - (AnvilTally.MaxCountPhase2 - 1) * 0.5f) * pipSpacing;
            p.localPosition = new Vector3(x, pipHeight, 0f);
            pips.Add(p);
            pipMats.Add(m);
        }
        int layer = Iso3DLayer.Index;
        if (layer >= 0)
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    private void LateUpdate()
    {
        if (boss == null || root == null) return;
        if (boss.IsDying) { root.gameObject.SetActive(false); return; }
        Follow();
        AnvilTally tally = boss.Anvil;
        if (tally == null) return;
        float now = Time.time;
        bool volley = boss.AnvilVolleyActive;
        bool phase2 = boss.AnvilPhase2;

        // Isiklar: sayac doluyorken sayac; zincirde kalan darbe (plan - oynanan).
        int count;
        bool crimsonPending;
        if (tally.HasPlan)
        {
            int crimsonInPlan = 0;
            for (int i = 0; i < tally.Plan.Count; i++) if (tally.Plan[i].crimson) crimsonInPlan++;
            count = tally.Plan.Count - crimsonInPlan;
            crimsonPending = crimsonInPlan > 0;
        }
        else
        {
            count = tally.Count;
            crimsonPending = phase2 && count > 0;
        }
        LitPips = count;
        CrimsonPipLit = crimsonPending;
        for (int i = 0; i < pips.Count; i++)
        {
            bool isCrimsonSlot = i == AnvilTally.MaxCount;
            bool lit = isCrimsonSlot ? crimsonPending : i < count;
            pips[i].gameObject.SetActive(lit || (!isCrimsonSlot && count > 0) || (isCrimsonSlot && phase2));
            Tint(pipMats[i], lit ? (isCrimsonSlot ? Crimson : Ember) : Dim);
        }

        // Kalp: biriken isabetlerin ritmi dongude; zincirde her darbede bir vurus; bosta yavas, sonuk atis.
        if (tally.Count != lastCount)
        {
            lastCount = tally.Count;
            AnvilTally.BeatPattern(tally.Hits, 0.12f, beats);
            loopStart = now;
            soundLoop = -1;
        }
        float pulse;
        if (now < staggerFlashUntil) pulse = 0f;
        else if (volley || tally.HasPlan) pulse = Spike(now - lastBlowAt);
        else if (beats.Count > 0)
        {
            float period = Mathf.Max(0.2f, beats[beats.Count - 1] + 0.55f);
            float t = (now - loopStart) % period;
            pulse = 0f;
            for (int i = 0; i < beats.Count; i++) pulse = Mathf.Max(pulse, Spike(t - beats[i]));
            Sound((int)((now - loopStart) / period), t, count, crimsonPending);
        }
        else pulse = 0.35f * Spike((now % 1.1f));
        Pulse = pulse;
        float fill = Mathf.Clamp01(count / (float)AnvilTally.MaxCount);
        Color c = now < staggerFlashUntil ? Ash : Color.Lerp(Dim, phase2 && count > 0 ? Crimson : Ember, 0.35f + 0.65f * Mathf.Max(fill, pulse));
        Tint(heartMat, c);
        heart.localScale = Vector3.one * heartSize * (1f + 0.15f * fill + 0.35f * pulse);
    }

    /// <summary>Dongunun gecilen atislarini calar; kizil vurus son atistan 0,3 sn sonra (dongu bosluguna duser).</summary>
    private void Sound(int loop, float t, int count, bool crimsonPending)
    {
        if (loop != soundLoop) { soundLoop = loop; soundBeat = 0; }
        while (soundBeat < beats.Count && t >= beats[soundBeat]) { AnvilHeartSound.PlayBeat(count); soundBeat++; }
        if (crimsonPending && soundBeat == beats.Count && t >= beats[beats.Count - 1] + 0.3f) { AnvilHeartSound.PlayCrimson(); soundBeat++; }
    }

    private static float Spike(float dt) => dt < 0f ? 0f : Mathf.Exp(-dt / 0.09f);

    private Iso3DVisual visual;
    private Animator model;
    private Camera viewCamera;
    private float measuredTop = -1f;

    /// <summary>
    /// Kok gorsel govdenin konumunda, donusu yok (dunya eksenleri). Kalp modelin baktigi yone (canli Animator'un ileri
    /// yonu) gogus hizasinda; isik dizisi Visual3D kamerasinin sag yonunde, tepenin ustunde: govde donse de isiklar
    /// kameraya yan donmez. Boy, gorunen deri agindan bir kez olculur (gorunum katalogundaki govde ya da eski model).
    /// </summary>
    private void Follow()
    {
        if (visual == null) visual = GetComponentInChildren<Iso3DVisual>();
        Transform at = visual != null ? visual.transform : transform;
        root.SetPositionAndRotation(at.position, Quaternion.identity);
        if (visual == null) return;
        if (measuredTop < 0f) Measure();
        if (model == null || !model.isActiveAndEnabled) model = ActiveModel();
        if (viewCamera == null || !viewCamera.isActiveAndEnabled) viewCamera = VisualCamera();

        float top = measuredTop > 0f ? measuredTop : pipHeight;
        float k = top / 2.4f;
        Vector3 fwd = model != null ? model.transform.forward : at.forward;
        fwd.y = 0f;
        fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
        heart.localPosition = Vector3.up * (measuredTop > 0f ? top * heartHeight01 : heartLocal.y) + fwd * (heartLocal.z * k);

        Vector3 right = viewCamera != null ? viewCamera.transform.right : Vector3.right;
        right.y = 0f;
        right = right.sqrMagnitude > 1e-4f ? right.normalized : Vector3.right;
        Quaternion face = viewCamera != null ? Quaternion.LookRotation(Vector3.Cross(right, Vector3.up), Vector3.up) : Quaternion.identity;
        float pipY = measuredTop > 0f ? top + pipAboveTop : pipHeight;
        for (int i = 0; i < pips.Count; i++)
        {
            float x = (i - (pips.Count - 1) * 0.5f) * pipSpacing;
            pips[i].localPosition = Vector3.up * pipY + right * x;
            pips[i].localRotation = face;
        }
    }

    private void Measure()
    {
        float top = 0f;
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || !(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
            if (r.transform.IsChildOf(root)) continue;
            top = Mathf.Max(top, r.bounds.max.y - visual.transform.position.y);
        }
        if (top < 0.5f) return;
        measuredTop = top;
        heartSize *= Mathf.Clamp(top / 2.4f, 0.75f, 1.5f);
    }

    private Animator ActiveModel()
    {
        foreach (Animator a in visual.GetComponentsInChildren<Animator>())
        {
            if (!a.isActiveAndEnabled) continue;
            foreach (Renderer r in a.GetComponentsInChildren<Renderer>())
                if (r.enabled && r.gameObject.activeInHierarchy) return a;
        }
        return visual.GetComponentInChildren<Animator>();
    }

    private static Camera VisualCamera()
    {
        int layer = Iso3DLayer.Index;
        if (layer >= 0)
            foreach (Camera c in Camera.allCameras)
                if (c.isActiveAndEnabled && (c.cullingMask & (1 << layer)) != 0) return c;
        return Camera.main;
    }
}
