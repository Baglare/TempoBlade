using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Onsezi (yol haritasi asama 6, kullanici secimi 2026-12-02): Tempo gelecegi gosterir. Prototip, ilk adim:
///  - Hayalet: Tempo T1 ve ustundeyken, vurusuna kademenin suresi kadar kalmis yakin dovus saldirisinin yeri onceden
///    gorunur: dusmanin yari saydam mor kopyasi saldiri yonune konur ve vurus izi (yer yayi) mor cizilir. Menzil ayari
///    kapaliyken (varsayilan) saldiri alanini gormenin tek yolu budur.
///  - Dash: hayaletin vurus izinin icindeyken dusmana DOGRU atilan Dash dusmanin arkasina yonlenir (govdelerden gecer).
///  - Can: hayaleti dogru okumak az can verir; ayni saldiri en cok bir kez (asama 3'teki tek odul kurali).
/// Yalniz gorunus ve Dash yonu: saldirinin zamani, alani ve hasari degismez. Ayarlar > Oynanis > "Onsezi (deneme)".
/// Kademe sureleri ve can deneme degerleridir; denge sonra (kullanici karari).
/// </summary>
[DefaultExecutionOrder(-60)] // uyarilarin LateUpdate'inden once: ayni karede yay gorunur
public class OnseziSystem : MonoBehaviour
{
    public static readonly Color GhostColor = new Color(0.66f, 0.55f, 0.98f, 1f);

    /// <summary>Hayaletin vurustan once gorundugu sure (sn), T0..T3.</summary>
    public static readonly float[] Window = { 0f, 0.3f, 0.5f, 0.8f };

    /// <summary>Hayaleti dogru okuyan her eylemin verdigi can (deneme degeri).</summary>
    public const float HealPerRead = 3f;

    /// <summary>Yalniz test: kalici ayara dokunmadan acar/kapatir. null = ayar.</summary>
    public static bool? Override;
    public static bool Enabled => Override ?? TempoSettings.Onsezi;

    /// <summary>Test ve olcum: bu oturumda arkaya gecen Dash sayisi ve verilen toplam can.</summary>
    public static int PhaseDashes { get; private set; }
    public static float Healed { get; private set; }

    private static readonly HashSet<EnemyAttackTelegraph> revealed = new HashSet<EnemyAttackTelegraph>();
    private static readonly Dictionary<EnemyAttackTelegraph, Ghost> ghosts = new Dictionary<EnemyAttackTelegraph, Ghost>();
    private static readonly Dictionary<EnemyAttackTelegraph, float> rewarded = new Dictionary<EnemyAttackTelegraph, float>();
    private static OnseziSystem instance;
    private static Material ghostMaterial;

    private PlayerController hooked;
    private readonly List<EnemyAttackTelegraph> drop = new List<EnemyAttackTelegraph>();

    public static bool Reveals(EnemyAttackTelegraph telegraph) => telegraph != null && revealed.Contains(telegraph);
    public static int RevealedCount => revealed.Count;
    public static int GhostCount => ghosts.Count;

    public static int Tier => TempoManager.Instance != null ? Mathf.Clamp((int)TempoManager.Instance.CurrentTier, 0, 3) : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Override = null;
        PhaseDashes = 0;
        Healed = 0f;
        revealed.Clear();
        ghosts.Clear();
        rewarded.Clear();
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("OnseziSystem");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<OnseziSystem>();
    }

    private void Update()
    {
        HookPlayer();
        revealed.Clear();
        int tier = Tier;
        if (Enabled && tier > 0)
        {
            float window = Window[tier];
            IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase e = enemies[i];
                if (e == null || e.IsDying || !e.TryGetComponent(out EnemyAttackTelegraph t) || !t.HasWedge) continue;
                float left = t.SecondsUntilHit;
                if (left <= 0f || left > window) continue;
                revealed.Add(t);
                if (!ghosts.ContainsKey(t)) ghosts[t] = Ghost.Make(e, t);
                ghosts[t].Show(left / Mathf.Max(0.01f, window));
            }
        }
        drop.Clear();
        foreach (KeyValuePair<EnemyAttackTelegraph, Ghost> pair in ghosts)
            if (pair.Key == null || !revealed.Contains(pair.Key)) drop.Add(pair.Key);
        foreach (EnemyAttackTelegraph t in drop)
        {
            ghosts[t].Destroy();
            ghosts.Remove(t);
        }
    }

    private void HookPlayer()
    {
        if (hooked != null) return;
        hooked = FindAnyObjectByType<PlayerController>();
        if (hooked != null) hooked.OnDodgeStarted += OnDash;
    }

    private void OnDestroy()
    {
        if (hooked != null) hooked.OnDodgeStarted -= OnDash;
    }

    /// <summary>Dash basladi: hayaletin vurus izinin icinden dusmana dogru ise dusmanin arkasina yonlenir.</summary>
    private void OnDash(Vector2 dir)
    {
        if (hooked == null || revealed.Count == 0) return;
        Vector2 p = hooked.transform.position;
        EnemyAttackTelegraph best = null;
        float bestDist = float.MaxValue;
        foreach (EnemyAttackTelegraph t in revealed)
        {
            if (t == null) continue;
            Vector2 e = t.transform.position;
            Vector2 toPlayer = p - e;
            float dist = toPlayer.magnitude;
            if (dist > t.WedgeReach + 0.4f) continue;
            if (dist > 0.05f && Vector2.Angle(toPlayer, t.WedgeDirection) > t.WedgeArc * 0.5f + 15f) continue;
            if (dist > 0.05f && Vector2.Dot(dir.normalized, -toPlayer / dist) < 0.3f) continue; // dusmana dogru degil
            if (dist < bestDist) { bestDist = dist; best = t; }
        }
        if (best == null) return;
        Vector2 at = best.transform.position;
        Vector2 behind = at - best.WedgeDirection.normalized * 1.2f;
        if (!hooked.PhaseDashTo(behind)) return;
        PhaseDashes++;
        if (ghosts.TryGetValue(best, out Ghost g)) g.MarkRead();
        Reward(best);
    }

    private static void Reward(EnemyAttackTelegraph t)
    {
        float hitAt = Time.time + t.SecondsUntilHit;
        if (rewarded.TryGetValue(t, out float last) && Mathf.Abs(last - hitAt) < 0.05f) return; // ayni saldiri: bir kez
        rewarded[t] = hitAt;
        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        if (combat == null || combat.IsDead) return;
        float before = combat.currentHealth;
        combat.Heal(HealPerRead);
        Healed += Mathf.Max(0f, combat.currentHealth - before);
    }

    private static Material GhostMaterial()
    {
        if (ghostMaterial != null) return ghostMaterial;
        Shader shader = Shader.Find("Sprites/Default");
        ghostMaterial = new Material(shader) { name = "OnseziGhost", renderQueue = 3100 };
        return ghostMaterial;
    }

    /// <summary>Dusmanin o anki pozunun yari saydam mor kopyasi; saldiri yonune kaydirilmis.</summary>
    private sealed class Ghost
    {
        private GameObject root;
        private readonly List<Renderer> parts = new List<Renderer>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private MaterialPropertyBlock block;
        private bool read;

        public static Ghost Make(EnemyBase enemy, EnemyAttackTelegraph t)
        {
            var g = new Ghost { block = new MaterialPropertyBlock() };
            g.root = new GameObject("OnseziGhost_" + enemy.name);
            Vector2 from = enemy.transform.position;
            Vector2 to = from + t.WedgeDirection.normalized * Mathf.Min(1.0f, t.WedgeReach * 0.4f);
            Vector3 shift = World(to) - World(from);
            foreach (SkinnedMeshRenderer smr in enemy.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (!smr.enabled || smr.sharedMesh == null) continue;
                var mesh = new Mesh { name = "OnseziGhostMesh" };
                smr.BakeMesh(mesh, true);
                g.Add(mesh, smr.transform.position + shift, smr.transform.rotation, Vector3.one, true);
            }
            foreach (MeshRenderer mr in enemy.GetComponentsInChildren<MeshRenderer>(false))
            {
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (!mr.enabled || mf == null || mf.sharedMesh == null || mr.gameObject.name.StartsWith("Wedge")) continue;
                if (!(mr.GetComponentInParent<Iso3DVisual>() != null)) continue; // yalniz 3B model (yer yayi ve isaret degil)
                g.Add(mf.sharedMesh, mr.transform.position + shift, mr.transform.rotation, mr.transform.lossyScale, false);
            }
            return g;
        }

        private void Add(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, bool owned)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = GhostMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            parts.Add(r);
            if (owned) meshes.Add(mesh);
        }

        private static Vector3 World(Vector2 p) =>
            IsoStage.ActiveCamera != null ? new Vector3(p.x, p.y, Iso3DSettings.DepthForY(p.y)) : new Vector3(p.x, p.y, 0f);

        /// <summary>left01: vurusa kalan oran (1 = yeni belirdi, 0 = vurus ani). Hayalet vurusa yaklastikca belirginlesir.</summary>
        public void Show(float left01)
        {
            Color c = read ? new Color(0.55f, 0.95f, 1f, 1f) : GhostColor;
            c.a = Mathf.Lerp(0.55f, 0.18f, Mathf.Clamp01(left01));
            block.SetColor("_Color", c);
            for (int i = 0; i < parts.Count; i++) if (parts[i] != null) parts[i].SetPropertyBlock(block);
        }

        public void MarkRead() => read = true;

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
            foreach (Mesh m in meshes) if (m != null) Object.Destroy(m);
        }
    }
}
