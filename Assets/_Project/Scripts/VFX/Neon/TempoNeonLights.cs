using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Neon Tempo isiklari: oyuncu neon isigi, T2'den itibaren en yakin dusmanlarin faction isiklari ve
/// arena/karakter isiklarinin tempo ile modulasyonu. Yalnizca gorunum; unscaled zaman.
/// Toplam ek isik (oyuncu + dusman) en fazla 6.
/// </summary>
public sealed class TempoNeonLights : MonoBehaviour
{
    private const int EnemyLightCount = 5;
    private const float EnemyThreshold = 0.35f;

    private static TempoNeonLights instance;

    private sealed class EnemySlot
    {
        public Light light;
        public EnemyBase enemy;
        public Transform follow;
        public Vector3 lastPos;
        public Color color;
        public float weight;
        public float target;
    }

    private sealed class ArenaLight
    {
        public Light light;
        public Color color;
        public float intensity;
        public float phase;
        public bool sun;
    }

    // player
    private Light playerLight;
    private PlayerCombat player;
    private Transform playerVisual;
    private float nextPlayerFind;

    // enemies
    private readonly EnemySlot[] slots = new EnemySlot[EnemyLightCount];
    private float nextAssign;
    private readonly float[] pickDist = new float[EnemyLightCount];
    private readonly EnemyBase[] pickEnemy = new EnemyBase[EnemyLightCount];

    // arena
    private readonly List<ArenaLight> arenaLights = new List<ArenaLight>();
    private readonly List<Light> lightBuffer = new List<Light>();
    private float nextArenaScan;
    private bool arenaModified;

    // character directional light
    private Light isoLight;
    private Color isoColor;
    private float nextIsoFind;
    private bool isoModified;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("TempoNeonLights");
        DontDestroyOnLoad(go);
        go.AddComponent<TempoNeonLights>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        RestoreAll();
        instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Gameplay her oda icin yeniden yuklenir: onbellekleri sifirla.
        arenaLights.Clear();
        arenaModified = false;
        isoLight = null;
        isoModified = false;
        player = null;
        playerVisual = null;
        nextArenaScan = 0f;
        nextIsoFind = 0f;
        nextPlayerFind = 0f;
        for (int i = 0; i < slots.Length; i++)
        {
            var s = slots[i];
            if (s == null) continue;
            s.enemy = null;
            s.follow = null;
            s.target = 0f;
            s.weight = 0f;
            if (s.light != null) s.light.enabled = false;
        }
    }

    private static float SS(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // ------------------------------------------------------------ dongu

    private bool sliceSuspended;

    /// <summary>Astral dilimi: neon isiklari kapali; arena ve karakter isiklari ozgun degerlerine doner.</summary>
    private bool SuspendForSlice()
    {
        if (!AstralSlice.Active)
        {
            sliceSuspended = false;
            return false;
        }
        if (sliceSuspended) return true;
        sliceSuspended = true;
        RestoreAll();
        if (playerLight != null) playerLight.enabled = false;
        for (int i = 0; i < slots.Length; i++)
        {
            EnemySlot s = slots[i];
            if (s == null) continue;
            s.enemy = null;
            s.follow = null;
            s.weight = s.target = 0f;
            if (s.light != null) s.light.enabled = false;
        }
        return true;
    }

    private void Update()
    {
        if (SuspendForSlice()) return;
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;
        float I = TempoNeon.Intensity;
        float B = TempoNeon.Burst;
        Color tier = TempoNeon.Color;
        float beatSpeed = Mathf.Lerp(1.5f, 4f, I);

        UpdatePlayerLight(t, I, B, tier, beatSpeed);
        UpdateEnemyLights(t, dt, I);
        UpdateArena(t, I, B, tier, beatSpeed);
        UpdateIsoLight(t, I, tier);
    }

    // ------------------------------------------------------------ oyuncu isigi

    private Light CreateLight(string name, int mask)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.shadows = LightShadows.None;
        l.cullingMask = mask;
        l.enabled = false;
        return l;
    }

    private void UpdatePlayerLight(float t, float I, float B, Color tier, float beatSpeed)
    {
        int arena = Iso3DBackgroundCamera.LayerIndex;
        if (arena < 0) return;

        if (player == null || playerVisual == null)
        {
            if (t >= nextPlayerFind)
            {
                nextPlayerFind = t + 1f;
                player = FindAnyObjectByType<PlayerCombat>();
                playerVisual = null;
                if (player != null)
                {
                    var vis = player.GetComponentInChildren<Iso3DVisual>(true);
                    if (vis != null) playerVisual = vis.transform;
                }
            }
        }

        float beat = 1f + 0.1f * I * Mathf.Sin(t * beatSpeed);
        float intensity = Mathf.Lerp(0f, 4f, SS(0.1f, 1f, I)) * beat + B * 2f;

        if (playerVisual == null || intensity < 0.02f)
        {
            if (playerLight != null && playerLight.enabled) playerLight.enabled = false;
            return;
        }

        if (playerLight == null)
        {
            int mask = 1 << arena;
            int v = Iso3DLayer.Index;
            if (v >= 0) mask |= 1 << v;
            playerLight = CreateLight("TempoNeonPlayerLight", mask);
        }

        // modelin dunya konumu, modelin yukarisina ~1 birim, kameraya dogru biraz (kamera +Z'ye bakar -> -Z)
        playerLight.transform.position = playerVisual.position + playerVisual.up * 1f + new Vector3(0f, 0f, -0.4f);
        playerLight.color = tier;
        playerLight.intensity = intensity;
        playerLight.range = Mathf.Lerp(3f, 7f, I);
        if (!playerLight.enabled) playerLight.enabled = true;
    }

    // ------------------------------------------------------------ dusman isiklari

    private void UpdateEnemyLights(float t, float dt, float I)
    {
        int arena = Iso3DBackgroundCamera.LayerIndex;
        if (arena < 0) return;

        bool active = I > EnemyThreshold;
        if (active && t >= nextAssign)
        {
            nextAssign = t + 0.2f;
            Reassign(arena);
        }
        else if (!active)
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null) slots[i].target = 0f;
        }

        float maxIntensity = Mathf.Lerp(0f, 3f, SS(EnemyThreshold, 1f, I));
        float k = 1f - Mathf.Exp(-6f * dt);

        for (int i = 0; i < slots.Length; i++)
        {
            var s = slots[i];
            if (s == null || s.light == null) continue;

            // olen/yok olan dusman: hedefi birak, solarak kapan
            if (s.enemy == null || s.enemy.IsDying) s.target = 0f;

            s.weight = Mathf.Lerp(s.weight, s.target, k);
            if (s.target <= 0f && s.weight < 0.01f)
            {
                s.weight = 0f;
                if (s.light.enabled) s.light.enabled = false;
                s.enemy = null;
                s.follow = null;
                continue;
            }

            if (s.follow != null) s.lastPos = s.follow.position;
            float intensity = maxIntensity * s.weight;
            if (intensity < 0.02f)
            {
                if (s.light.enabled) s.light.enabled = false;
                continue;
            }

            s.light.transform.position = s.lastPos + new Vector3(0f, 0.9f, -0.3f);
            s.light.color = s.color;
            s.light.intensity = intensity;
            s.light.range = 3.5f;
            if (!s.light.enabled) s.light.enabled = true;
        }
    }

    private void Reassign(int arenaLayer)
    {
        if (player == null) return;

        // oyuncuya en yakin yasayan N dusman (basit eklemeli secim, ayirma yok)
        Vector2 pp = player.transform.position;
        for (int i = 0; i < EnemyLightCount; i++)
        {
            pickEnemy[i] = null;
            pickDist[i] = float.MaxValue;
        }

        var list = EnemyBase.ActiveEnemies;
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            if (e == null || e.IsDying) continue;
            float d = ((Vector2)e.transform.position - pp).sqrMagnitude;
            for (int j = 0; j < EnemyLightCount; j++)
            {
                if (d >= pickDist[j]) continue;
                for (int m = EnemyLightCount - 1; m > j; m--)
                {
                    pickDist[m] = pickDist[m - 1];
                    pickEnemy[m] = pickEnemy[m - 1];
                }
                pickDist[j] = d;
                pickEnemy[j] = e;
                break;
            }
        }

        // hala secilenler kalir, digerleri solar
        for (int i = 0; i < EnemyLightCount; i++)
        {
            var s = slots[i];
            if (s == null || s.enemy == null) continue;
            bool keep = false;
            for (int j = 0; j < EnemyLightCount; j++)
                if (pickEnemy[j] == s.enemy) { keep = true; break; }
            s.target = keep ? 1f : 0f;
        }

        // yeni dusmanlari bos (soluk) slotlara ver
        for (int j = 0; j < EnemyLightCount; j++)
        {
            var e = pickEnemy[j];
            if (e == null) continue;
            bool has = false;
            for (int i = 0; i < EnemyLightCount; i++)
                if (slots[i] != null && slots[i].enemy == e && slots[i].target > 0f) { has = true; break; }
            if (has) continue;

            EnemySlot free = null;
            for (int i = 0; i < EnemyLightCount; i++)
            {
                var s = slots[i];
                if (s == null)
                {
                    s = new EnemySlot();
                    s.light = CreateLight("TempoNeonEnemyLight" + i, 1 << arenaLayer);
                    slots[i] = s;
                }
                if (s.enemy == null && s.weight <= 0.01f) { free = s; break; }
            }
            if (free == null) continue; // sonraki turda

            var vis = e.GetComponentInChildren<Iso3DVisual>(true);
            free.enemy = e;
            free.follow = vis != null ? vis.transform : null;
            free.lastPos = free.follow != null ? free.follow.position : e.transform.position;
            free.color = TempoNeonShell.FactionColor(e);
            free.target = 1f;
        }
    }

    // ------------------------------------------------------------ arena isiklari

    private void UpdateArena(float t, float I, float B, Color tier, float beatSpeed)
    {
        // kesif: arena kurulana kadar ~1/sn, yok edilen isik olursa yeniden
        bool needScan = arenaLights.Count == 0;
        if (!needScan)
        {
            for (int i = 0; i < arenaLights.Count; i++)
                if (arenaLights[i].light == null) { needScan = true; break; }
        }
        if (needScan && t >= nextArenaScan)
        {
            nextArenaScan = t + 1f;
            ScanArena();
        }

        if (arenaLights.Count == 0) return;

        if (I < 0.001f && B < 0.001f)
        {
            if (arenaModified) RestoreArena();
            return;
        }

        arenaModified = true;
        float pulseWeight = SS(EnemyThreshold, 0.5f, I);
        for (int i = 0; i < arenaLights.Count; i++)
        {
            var a = arenaLights[i];
            var l = a.light;
            if (l == null) continue;
            if (a.sun)
            {
                l.intensity = a.intensity * Mathf.Lerp(1f, 0.55f, I);
                l.color = Color.Lerp(a.color, tier, 0.25f * I);
            }
            else
            {
                float pulse = 1f + 0.1f * I * Mathf.Sin(t * beatSpeed + a.phase) * pulseWeight;
                l.intensity = a.intensity * (1f + 0.8f * I + 0.5f * B) * pulse;
                l.color = Color.Lerp(a.color, tier, 0.4f * I);
            }
        }
    }

    private void ScanArena()
    {
        arenaLights.Clear();
        var arenas = FindObjectsByType<Iso3DArena>();
        for (int a = 0; a < arenas.Length; a++)
        {
            arenas[a].GetComponentsInChildren(true, lightBuffer);
            for (int i = 0; i < lightBuffer.Count; i++)
            {
                var l = lightBuffer[i];
                if (l == null) continue;
                bool sun = l.type == LightType.Directional;
                if (!sun && l.type != LightType.Point) continue;
                arenaLights.Add(new ArenaLight
                {
                    light = l,
                    color = l.color,
                    intensity = l.intensity,
                    phase = Random.value * 6.2831853f,
                    sun = sun
                });
            }
        }
        lightBuffer.Clear();
        arenaModified = false;
    }

    private void RestoreArena()
    {
        for (int i = 0; i < arenaLights.Count; i++)
        {
            var a = arenaLights[i];
            if (a.light == null) continue;
            a.light.color = a.color;
            a.light.intensity = a.intensity;
        }
        arenaModified = false;
    }

    // ------------------------------------------------------------ karakter yon isigi

    private void UpdateIsoLight(float t, float I, Color tier)
    {
        if (isoLight == null)
        {
            if (t < nextIsoFind) return;
            nextIsoFind = t + 1f;
            var go = GameObject.Find("Iso3DLight (runtime)");
            if (go == null) go = GameObject.Find("Iso3DLight");
            if (go == null) return;
            isoLight = go.GetComponent<Light>();
            if (isoLight == null) return;
            isoColor = isoLight.color;
            isoModified = false;
        }

        if (I < 0.001f)
        {
            if (isoModified)
            {
                isoLight.color = isoColor;
                isoModified = false;
            }
            return;
        }

        isoLight.color = Color.Lerp(isoColor, tier, 0.2f * I);
        isoModified = true;
    }

    private void RestoreAll()
    {
        if (arenaModified) RestoreArena();
        if (isoLight != null && isoModified) isoLight.color = isoColor;
    }
}
