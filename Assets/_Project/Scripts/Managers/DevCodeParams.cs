using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Developer Ayarlari: kodda sabit duran ve sahnedeki yoneticilerde tutulan ayarlarin kaydi (Docs/design/developer-ayarlari.md).
/// Degerler DevTuningSO.overrides'ta saklanir; oyun acilisinda ve her sahne yuklenisinde uygulanir (derlemede de).
/// Asset ve prefab ayarlari burada degil; onlari Developer Ayarlari penceresi dogrudan kaynaginda duzenler.
/// </summary>
public static class DevCodeParams
{
    public class Param
    {
        public string key;
        public string category;
        public string label;
        public float defaultValue;
        public float min, max;
        public bool isInt, isBool;
        public Func<bool> available;
        public Func<float> get;
        public Action<float> set;
    }

    private static List<Param> all;
    private static DevTuningSO tuning;

    public static IReadOnlyList<Param> All
    {
        get
        {
            if (all == null) Build();
            return all;
        }
    }

    public static DevTuningSO Tuning
    {
        get
        {
            if (tuning == null) tuning = Resources.Load<DevTuningSO>(DevTuningSO.ResourcePath);
            return tuning;
        }
    }

    public static Param Find(string key)
    {
        foreach (Param p in All) if (p.key == key) return p;
        return null;
    }

    private static void Add(string category, string key, string label, Func<float> get, Action<float> set,
        float min = 0f, float max = 0f, bool isInt = false, bool isBool = false, Func<bool> available = null)
    {
        all.Add(new Param
        {
            key = "code:" + key, category = category, label = label, get = get, set = set,
            min = min, max = max, isInt = isInt, isBool = isBool,
            available = available ?? (() => true),
            defaultValue = available == null || available() ? get() : 0f
        });
    }

    private static void Build()
    {
        all = new List<Param>();

        // Kilic carpismasi (BladeClash statik alanlari). Varsayilanlar kod degerleridir (override uygulanmadan once okunur).
        const string clash = "Kılıç çarpışması";
        Add(clash, "clash.tempoGain", "Tempo kazancı", () => BladeClash.TempoGain, v => BladeClash.TempoGain = v, 0f, 50f);
        Add(clash, "clash.stability", "Denge hasarı (gard kırma)", () => BladeClash.StabilityDamage, v => BladeClash.StabilityDamage = v, 0f, 3000f);
        Add(clash, "clash.riposte", "Sonraki vuruş bonusu", () => BladeClash.RiposteBonus, v => BladeClash.RiposteBonus = v, 0f, 3f);
        Add(clash, "clash.enemyStagger", "Düşman sendeleme (sn)", () => BladeClash.EnemyStagger, v => BladeClash.EnemyStagger = v, 0f, 2f);
        Add(clash, "clash.enemyPush", "Düşmanı itme", () => BladeClash.EnemyPush, v => BladeClash.EnemyPush = v, 0f, 5f);
        Add(clash, "clash.playerPush", "Oyuncuyu itme", () => BladeClash.PlayerPush, v => BladeClash.PlayerPush = v, 0f, 10f);
        Add(clash, "clash.hitStop", "Duraklama (sn)", () => BladeClash.HitStopSeconds, v => BladeClash.HitStopSeconds = v, 0f, 0.5f);
        Add(clash, "clash.guard", "Çarpışma koruması (sn)", () => BladeClash.ClashGuardSeconds, v => BladeClash.ClashGuardSeconds = v, 0f, 1.5f);
        Add(clash, "clash.chainBase", "Zincir penceresi (sn)", () => BladeClash.ChainBaseWindow, v => BladeClash.ChainBaseWindow = v, 0f, 1.5f);
        Add(clash, "clash.chainExtend", "Zincir uzatma (sn)", () => BladeClash.ChainExtend, v => BladeClash.ChainExtend = v, 0f, 1f);
        Add(clash, "clash.chainMax", "Zincir en uzun (sn)", () => BladeClash.ChainMaxDuration, v => BladeClash.ChainMaxDuration = v, 0f, 5f);
        Add(clash, "clash.echoRadius", "Çelik Yankısı yarıçapı", () => BladeClash.EchoRadius, v => BladeClash.EchoRadius = v, 0f, 8f);
        Add(clash, "clash.bloodSpark", "Kan Kıvılcımı iyileşme", () => BladeClash.BloodSparkHeal, v => BladeClash.BloodSparkHeal = v, 0f, 30f);
        Add(clash, "clash.stormCount", "Çelik Fırtınası için çarpışma", () => BladeClash.StormClashCount, v => BladeClash.StormClashCount = Mathf.RoundToInt(v), 1f, 10f, isInt: true);
        Add(clash, "clash.stormDuration", "Çelik Fırtınası süresi (sn)", () => BladeClash.StormDuration, v => BladeClash.StormDuration = v, 0f, 20f);

        // Saldiri sirasi
        const string slots = "Düşman saldırı sırası";
        Add(slots, "slots.enabled", "Saldırı sırası açık", () => EnemyAttackCoordinator.Enabled ? 1f : 0f, v => EnemyAttackCoordinator.Enabled = v > 0.5f, isBool: true);
        Add(slots, "slots.ranged", "Uzak saldırganlar da sıraya girsin", () => EnemyAttackCoordinator.RangedSlotsEnabled ? 1f : 0f, v => EnemyAttackCoordinator.RangedSlotsEnabled = v > 0.5f, isBool: true);
        for (int i = 0; i < 4; i++)
        {
            int t = i;
            Add(slots, $"slots.melee{t}", $"Yakın dövüş sınırı T{t}", () => EnemyAttackCoordinator.MeleeLimitByTier[t], v => EnemyAttackCoordinator.MeleeLimitByTier[t] = Mathf.Max(1, Mathf.RoundToInt(v)), 1f, 8f, isInt: true);
        }
        for (int i = 0; i < 4; i++)
        {
            int t = i;
            Add(slots, $"slots.ranged{t}", $"Uzak saldırı sınırı T{t}", () => EnemyAttackCoordinator.RangedLimitByTier[t], v => EnemyAttackCoordinator.RangedLimitByTier[t] = Mathf.Max(1, Mathf.RoundToInt(v)), 1f, 8f, isInt: true);
        }

        // Tempo (sahnedeki TempoManager). Varsayilanlar koddaki alan degerleri.
        const string tempo = "Tempo";
AddTempo(tempo, "tempo.t1", "T1 eşiği", 40f, m => m.tier1Start, (m, v) => m.tier1Start = v, 0f, 100f);
        AddTempo(tempo, "tempo.t2", "T2 eşiği", 70f, m => m.tier2Start, (m, v) => m.tier2Start = v, 0f, 100f);
        AddTempo(tempo, "tempo.t3", "T3 eşiği", 90f, m => m.tier3Start, (m, v) => m.tier3Start = v, 0f, 100f);
        AddTempo(tempo, "tempo.max", "En yüksek tempo", 100f, m => m.maxTempo, (m, v) => m.maxTempo = v, 10f, 300f);
        AddTempo(tempo, "tempo.decay", "Düşüş (saniyede)", 6f, m => m.decayPerSecond, (m, v) => m.decayPerSecond = v, 0f, 40f);
        AddTempo(tempo, "tempo.perfectParry", "Mükemmel parry kazancı", 20f, m => m.gainOnPerfectParry, (m, v) => m.gainOnPerfectParry = v, 0f, 60f);
        AddTempo(tempo, "tempo.decayOn", "Tempo düşüşü açık", 1f, m => m.enableDecay ? 1f : 0f, (m, v) => m.enableDecay = v > 0.5f, isBool: true);
    }

    private static void AddTempo(string category, string key, string label, float codeDefault, Func<TempoManager, float> get, Action<TempoManager, float> set,
        float min = 0f, float max = 0f, bool isBool = false)
    {
        all.Add(new Param
        {
            key = "code:" + key, category = category, label = label, defaultValue = codeDefault,
            min = min, max = max, isBool = isBool,
            available = () => TempoManager.Instance != null,
            get = () => TempoManager.Instance != null ? get(TempoManager.Instance) : codeDefault,
            set = v => { if (TempoManager.Instance != null) set(TempoManager.Instance, v); }
        });
    }

    /// <summary>Kayitli butun override'lari uygular (acilista ve sahne yuklenince).</summary>
    public static void ApplyAll()
    {
        DevTuningSO t = Tuning;
        if (t == null) return;
        foreach (Param p in All)
        {
            if (!p.available()) continue;
            if (t.TryGetOverride(p.key, out float v))
                p.set(v);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        all = null;
        tuning = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        _ = All; // varsayilanlari override uygulanmadan once yakala
        ApplyAll();
        SceneManager.sceneLoaded += (s, m) => ApplyAll();
    }
}
