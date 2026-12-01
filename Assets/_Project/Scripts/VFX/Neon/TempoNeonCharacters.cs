using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Neon kabuk parcasi isareti: ayni renderer iki kez kopyalanmasin, diger sistemler tanisin.</summary>
[DisallowMultipleComponent]
public sealed class TempoNeonShellPart : MonoBehaviour { }

/// <summary>
/// Neon Tempo karakter yoneticisi: yaklasik saniyede 4 kez dusmanlari ve oyuncuyu tarar,
/// Iso3DVisual'i olan karakterlere TempoNeonShell ekler. Yalnizca gorunum.
/// </summary>
public sealed class TempoNeonCharacters : MonoBehaviour
{
    private const float ScanInterval = 0.25f;
    private const int MaxMiss = 8;

    private static TempoNeonCharacters instance;

    private readonly Dictionary<EnemyBase, int> state = new Dictionary<EnemyBase, int>(); // -1 = tamam, >=0 = basarisiz deneme
    private readonly List<EnemyBase> pruneBuffer = new List<EnemyBase>();
    private float nextScan;
    private float nextPrune;
    private PlayerCombat player;
    private bool playerDone;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        TempoNeonShell.ResetStatics();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("TempoNeonCharacters");
        DontDestroyOnLoad(go);
        go.AddComponent<TempoNeonCharacters>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (AstralSlice.Active) return; // dilimde yeni kabuk kurulmaz
        float t = Time.unscaledTime;
        if (t < nextScan) return;
        nextScan = t + ScanInterval;

        if (TempoNeon.LoadShader("TempoNeonShell") == null) return;

        ScanPlayer();
        ScanEnemies();

        if (t >= nextPrune)
        {
            nextPrune = t + 5f;
            Prune();
        }
    }

    private void ScanPlayer()
    {
        if (player == null)
        {
            player = FindAnyObjectByType<PlayerCombat>();
            playerDone = false;
        }
        if (player == null || playerDone) return;

        var vis = player.GetComponentInChildren<Iso3DVisual>(true);
        if (vis == null) return;
        if (vis.GetComponent<TempoNeonShell>() == null)
            vis.gameObject.AddComponent<TempoNeonShell>();
        playerDone = true;
    }

    private void ScanEnemies()
    {
        var list = EnemyBase.ActiveEnemies;
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            if (e == null) continue;
            int n;
            if (state.TryGetValue(e, out n) && (n < 0 || n >= MaxMiss)) continue;

            var vis = e.GetComponentInChildren<Iso3DVisual>(true);
            if (vis == null)
            {
                state[e] = n + 1;
                continue;
            }
            if (vis.GetComponent<TempoNeonShell>() == null)
                vis.gameObject.AddComponent<TempoNeonShell>();
            state[e] = -1;
        }
    }

    private void Prune()
    {
        pruneBuffer.Clear();
        foreach (var kv in state)
            if (kv.Key == null) pruneBuffer.Add(kv.Key);
        for (int i = 0; i < pruneBuffer.Count; i++) state.Remove(pruneBuffer[i]);
        pruneBuffer.Clear();
    }
}

/// <summary>
/// Karakter basina neon "enerji kabugu": her mesh renderer'in bir kopyasi (ek renderer), tempo ile guclenir.
/// Dusmanlar tempo yukseldikce fraksiyon renginden tempo rengine kayar ve bozulur (corrupt).
/// </summary>
[DisallowMultipleComponent]
public sealed class TempoNeonShell : MonoBehaviour
{
    private static Material sharedMaterial;

    private static readonly int ShellColorId = Shader.PropertyToID("_ShellColor");
    private static readonly int ShellColor2Id = Shader.PropertyToID("_ShellColor2");
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");
    private static readonly int CorruptId = Shader.PropertyToID("_Corrupt");
    private static readonly int ExtrudeId = Shader.PropertyToID("_Extrude");

    private static readonly Color Silver = new Color(0.85f, 0.88f, 0.95f, 1f);

    private EnemyBase enemy;
    private bool isPlayer;
    private bool setupDone;
    private int setupTries;
    private float nextSetupTry;
    private float phase;
    private float offset;

    private readonly List<Renderer> sources = new List<Renderer>();
    private readonly List<Renderer> shells = new List<Renderer>();
    private readonly List<SkinnedMeshRenderer> skinnedSources = new List<SkinnedMeshRenderer>();
    private readonly List<GameObject> shellObjects = new List<GameObject>();
    private MaterialPropertyBlock block;
    private bool lastOn;
    private bool alphaHidden;
    private float deathTime = -1f;
    private TempoNeonAfterimage afterimage;

    public static void ResetStatics()
    {
        sharedMaterial = null;
    }

    public static Material GetMaterial()
    {
        if (sharedMaterial != null) return sharedMaterial;
        var shader = TempoNeon.LoadShader("TempoNeonShell");
        if (shader == null) return null;
        sharedMaterial = new Material(shader) { name = "TempoNeonShell (runtime)", hideFlags = HideFlags.DontSave };
        return sharedMaterial;
    }

    // ------------------------------------------------------------ faction renkleri (isiklar da kullanir)

    public static EnemyFaction FactionOf(EnemyBase e)
    {
        return e != null && e.enemyData != null ? e.enemyData.faction : EnemyFaction.Unassigned;
    }

    public static Color FactionColor(EnemyBase e)
    {
        switch (FactionOf(e))
        {
            case EnemyFaction.Human: return TempoUITheme.Cyan;
            case EnemyFaction.Demon: return TempoUITheme.Crimson;
            default: return TempoUITheme.Violet;
        }
    }

    public static Color FactionColor2(EnemyBase e)
    {
        switch (FactionOf(e))
        {
            case EnemyFaction.Human: return Silver;
            case EnemyFaction.Demon: return TempoUITheme.Violet;
            default: return TempoUITheme.Cyan;
        }
    }

    private static float SS(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // ------------------------------------------------------------ yasam dongusu

    private void Awake()
    {
        enemy = GetComponentInParent<EnemyBase>();
        isPlayer = enemy == null;
        phase = Random.value * 100f;
        offset = (Random.value * 2f - 1f) * 0.1f;
        block = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        if (enemy != null) enemy.OnVisualAlphaChanged += HandleAlpha;
    }

    private void OnDisable()
    {
        if (enemy != null) enemy.OnVisualAlphaChanged -= HandleAlpha;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < shellObjects.Count; i++)
            if (shellObjects[i] != null) Destroy(shellObjects[i]);
        shellObjects.Clear();
        if (afterimage != null) afterimage.Dispose();
        afterimage = null;
    }

    private void HandleAlpha(float alpha)
    {
        alphaHidden = alpha < 0.5f;
    }

    // ------------------------------------------------------------ kurulum

    private bool TrySetup()
    {
        var mat = GetMaterial();
        if (mat == null) return false;

        var srcSkinned = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        for (int i = 0; i < srcSkinned.Length; i++)
        {
            var src = srcSkinned[i];
            if (src == null || src.sharedMesh == null) continue;
            if (src.GetComponent<TempoNeonShellPart>() != null) continue;
            if (src.GetComponentInParent<TempoNeonShellPart>() != null) continue;
            if (src.gameObject.hideFlags != HideFlags.None) continue;

            var go = NewShellObject(src.transform, src.gameObject.layer);
            var sk = go.AddComponent<SkinnedMeshRenderer>();
            sk.sharedMesh = src.sharedMesh;
            sk.bones = src.bones;
            sk.rootBone = src.rootBone;
            sk.localBounds = src.localBounds;
            sk.updateWhenOffscreen = src.updateWhenOffscreen;
            sk.quality = src.quality;
            ConfigureShell(sk, mat, src.sharedMesh.subMeshCount);
            sources.Add(src);
            shells.Add(sk);
            skinnedSources.Add(src);
        }

        var srcMeshes = GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < srcMeshes.Length; i++)
        {
            var src = srcMeshes[i];
            if (src == null) continue;
            if (src.GetComponent<TempoNeonShellPart>() != null) continue;
            if (src.GetComponentInParent<TempoNeonShellPart>() != null) continue;
            if (src.gameObject.hideFlags != HideFlags.None) continue;
            var mf = src.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0) continue;

            var go = NewShellObject(src.transform, src.gameObject.layer);
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            var mr = go.AddComponent<MeshRenderer>();
            ConfigureShell(mr, mat, mf.sharedMesh.subMeshCount);
            sources.Add(src);
            shells.Add(mr);
        }

        if (shells.Count == 0) return false;
        for (int i = 0; i < shells.Count; i++) shells[i].enabled = false;
        lastOn = false;

        if (isPlayer && skinnedSources.Count > 0)
            afterimage = new TempoNeonAfterimage();
        return true;
    }

    private GameObject NewShellObject(Transform parent, int layer)
    {
        var go = new GameObject("NeonShell");
        go.layer = layer;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        go.AddComponent<TempoNeonShellPart>();
        shellObjects.Add(go);
        return go;
    }

    private static void ConfigureShell(Renderer r, Material mat, int subMeshCount)
    {
        var mats = new Material[Mathf.Max(1, subMeshCount)];
        for (int i = 0; i < mats.Length; i++) mats[i] = mat;
        r.sharedMaterials = mats;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
    }

    // ------------------------------------------------------------ guncelleme

    private void HideForSlice()
    {
        for (int i = 0; i < shells.Count; i++)
            if (shells[i] != null && shells[i].enabled) shells[i].enabled = false;
        lastOn = false;
        // Yeni hayalet dogmaz, yasayanlar solarak kapanir.
        if (afterimage != null) afterimage.Tick(0f, 0f, skinnedSources, sharedMaterial, Color.black, Color.black);
    }

    private void Update()
    {
        if (AstralSlice.Active)
        {
            HideForSlice();
            return;
        }
        float t = Time.unscaledTime;
        if (!setupDone)
        {
            if (t < nextSetupTry || setupTries >= 12) return;
            nextSetupTry = t + 0.5f;
            setupTries++;
            setupDone = TrySetup();
            if (!setupDone) return;
        }

        float I = TempoNeon.Intensity;
        float G = TempoNeon.Glitch;
        float B = TempoNeon.Burst;

        Color c1, c2;
        float strength, corrupt, extrude;

        if (isPlayer)
        {
            c1 = TempoNeon.Color;
            c2 = TempoNeon.Color2;
            strength = SS(0.05f, 0.7f, I) * 0.6f + B * 0.25f;
            corrupt = SS(0.75f, 1f, I) * 0.35f;
            extrude = 0.015f + 0.03f * I;
        }
        else
        {
            float shift = SS(0.5f, 1f, I) * 0.6f;
            c1 = Color.Lerp(FactionColor(enemy), TempoNeon.Color, shift);
            c2 = Color.Lerp(FactionColor2(enemy), TempoNeon.Color2, shift);
            float mult = 1f;
            switch (enemy.CombatClass)
            {
                case EnemyCombatClass.Elite: mult = 1.25f; break;
                case EnemyCombatClass.MiniBoss: mult = 1.3f; break;
                case EnemyCombatClass.Boss: mult = 1.4f; break;
            }
            strength = Mathf.Min(1.2f, SS(0.1f, 0.8f, I) * 0.75f * mult);
            corrupt = Mathf.Clamp01(SS(0.4f, 1f, I) + offset + 0.3f * G);
            extrude = 0.02f + 0.05f * I;
            // kararsiz titresim: her dusmanin kendi fazi var
            if (I > 0.35f)
            {
                float n = Mathf.PerlinNoise(phase, t * 7f);
                strength *= 1f - 0.12f * I * (n > 0.8f ? 1f : 0f);
            }
        }

        bool on = strength >= 0.01f && !alphaHidden;

        if (enemy != null && enemy.IsDying)
        {
            if (deathTime < 0f) deathTime = t;
            float dt = t - deathTime;
            if (dt >= 0.4f) on = false;
            else
            {
                strength = Mathf.Max(strength, (1f - dt / 0.4f) * Mathf.Clamp01(I * 3f));
                on = on || strength >= 0.01f && !alphaHidden;
            }
        }

        if (on != lastOn) lastOn = on;

        var mat = sharedMaterial;
        for (int i = 0; i < shells.Count; i++)
        {
            var sh = shells[i];
            if (sh == null) continue;
            var src = sources[i];
            bool show = on && src != null && src.enabled && src.gameObject.activeInHierarchy;
            if (sh.enabled != show) sh.enabled = show;
            if (!show) continue;

            // EnemyAnimatorDriver golge degisimi malzemeyi/golgeyi degistirmis olabilir: geri koy.
            if (mat != null && (sh.sharedMaterial != mat || sh.shadowCastingMode != ShadowCastingMode.Off))
            {
                ConfigureShell(sh, mat, sh is SkinnedMeshRenderer smr && smr.sharedMesh != null ? smr.sharedMesh.subMeshCount : 1);
            }
        }

        if (on)
        {
            block.SetColor(ShellColorId, c1);
            block.SetColor(ShellColor2Id, c2);
            block.SetFloat(StrengthId, strength);
            block.SetFloat(CorruptId, corrupt);
            block.SetFloat(ExtrudeId, extrude);
            for (int i = 0; i < shells.Count; i++)
            {
                var sh = shells[i];
                if (sh != null && sh.enabled) sh.SetPropertyBlock(block);
            }
        }

        if (afterimage != null)
            afterimage.Tick(I, B, skinnedSources, mat, c1, c2);
    }
}

/// <summary>
/// T3 artcikilar (hayalet): oyuncunun skinned mesh'lerini periyodik kaydeder, 0.3 sn'de solar.
/// Havuzlu; en fazla 5 hayalet. Hata olursa kendini kapatir.
/// </summary>
public sealed class TempoNeonAfterimage
{
    public static bool EnableAfterimages = true;

    private const int MaxGhosts = 5;
    private const float Interval = 0.09f;
    private const float Life = 0.3f;

    private static readonly int ShellColorId = Shader.PropertyToID("_ShellColor");
    private static readonly int ShellColor2Id = Shader.PropertyToID("_ShellColor2");
    private static readonly int StrengthId = Shader.PropertyToID("_Strength");
    private static readonly int CorruptId = Shader.PropertyToID("_Corrupt");
    private static readonly int ExtrudeId = Shader.PropertyToID("_Extrude");

    private sealed class Part
    {
        public GameObject go;
        public MeshFilter filter;
        public MeshRenderer renderer;
        public Mesh mesh;
        public int matCount;
    }

    private sealed class Ghost
    {
        public readonly List<Part> parts = new List<Part>();
        public bool alive;
        public float born;
        public Color c1, c2;
    }

    private readonly Ghost[] ghosts = new Ghost[MaxGhosts];
    private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
    private GameObject holder;
    private int next;
    private float nextBake;

    public TempoNeonAfterimage()
    {
        for (int i = 0; i < ghosts.Length; i++) ghosts[i] = new Ghost();
    }

    public void Dispose()
    {
        for (int g = 0; g < ghosts.Length; g++)
            for (int p = 0; p < ghosts[g].parts.Count; p++)
                if (ghosts[g].parts[p].mesh != null) Object.Destroy(ghosts[g].parts[p].mesh);
        if (holder != null) Object.Destroy(holder);
        holder = null;
    }

    public void Tick(float intensity, float burst, List<SkinnedMeshRenderer> sources, Material mat, Color c1, Color c2)
    {
        if (!EnableAfterimages || mat == null)
        {
            HideAll();
            return;
        }

        float t = Time.unscaledTime;

        for (int g = 0; g < ghosts.Length; g++)
        {
            var gh = ghosts[g];
            if (!gh.alive) continue;
            float age = t - gh.born;
            if (age >= Life)
            {
                Deactivate(gh);
                continue;
            }
            float fade = 1f - age / Life;
            block.SetColor(ShellColorId, gh.c1);
            block.SetColor(ShellColor2Id, gh.c2);
            block.SetFloat(StrengthId, 0.7f * fade * fade);
            block.SetFloat(CorruptId, 0.25f);
            block.SetFloat(ExtrudeId, 0.01f);
            for (int p = 0; p < gh.parts.Count; p++)
            {
                var part = gh.parts[p];
                if (part.go != null && part.go.activeSelf) part.renderer.SetPropertyBlock(block);
            }
        }

        if (intensity > 0.8f && t >= nextBake)
        {
            nextBake = t + Interval;
            try
            {
                Bake(sources, mat, c1, c2, t);
            }
            catch (System.Exception e)
            {
                EnableAfterimages = false;
                Debug.LogWarning("TempoNeonAfterimage kapatildi: " + e.Message);
                HideAll();
            }
        }
    }

    private void Bake(List<SkinnedMeshRenderer> sources, Material mat, Color c1, Color c2, float t)
    {
        if (holder == null)
        {
            holder = new GameObject("TempoNeonGhosts");
            holder.hideFlags = HideFlags.DontSave;
        }

        var gh = ghosts[next];
        next = (next + 1) % MaxGhosts;
        Deactivate(gh);

        int used = 0;
        for (int i = 0; i < sources.Count; i++)
        {
            var src = sources[i];
            if (src == null || !src.enabled || !src.gameObject.activeInHierarchy || src.sharedMesh == null) continue;

            Part part;
            if (used < gh.parts.Count) part = gh.parts[used];
            else
            {
                part = new Part();
                part.go = new GameObject("NeonGhost");
                part.go.transform.SetParent(holder.transform, false);
                part.filter = part.go.AddComponent<MeshFilter>();
                part.renderer = part.go.AddComponent<MeshRenderer>();
                part.renderer.shadowCastingMode = ShadowCastingMode.Off;
                part.renderer.receiveShadows = false;
                part.renderer.lightProbeUsage = LightProbeUsage.Off;
                part.renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                part.mesh = new Mesh { name = "NeonGhostMesh", hideFlags = HideFlags.DontSave };
                part.mesh.MarkDynamic();
                gh.parts.Add(part);
            }
            used++;

            src.BakeMesh(part.mesh, true);
            part.filter.sharedMesh = part.mesh;
            int subs = Mathf.Max(1, part.mesh.subMeshCount);
            if (part.matCount != subs)
            {
                var mats = new Material[subs];
                for (int m = 0; m < subs; m++) mats[m] = mat;
                part.renderer.sharedMaterials = mats;
                part.matCount = subs;
            }
            else if (part.renderer.sharedMaterial != mat)
            {
                var mats = new Material[subs];
                for (int m = 0; m < subs; m++) mats[m] = mat;
                part.renderer.sharedMaterials = mats;
            }

            part.go.layer = src.gameObject.layer;
            // BakeMesh(useScale: true) olcegi mesh'e isler; konum/donus kaynaktan, olcek 1.
            part.go.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
            part.go.transform.localScale = Vector3.one;
            part.go.SetActive(true);
        }

        for (int p = used; p < gh.parts.Count; p++)
            if (gh.parts[p].go != null) gh.parts[p].go.SetActive(false);

        gh.alive = used > 0;
        gh.born = t;
        gh.c1 = c1;
        gh.c2 = c2;
    }

    private static void Deactivate(Ghost gh)
    {
        gh.alive = false;
        for (int p = 0; p < gh.parts.Count; p++)
            if (gh.parts[p].go != null) gh.parts[p].go.SetActive(false);
    }

    private void HideAll()
    {
        for (int g = 0; g < ghosts.Length; g++)
            if (ghosts[g].alive) Deactivate(ghosts[g]);
    }
}
