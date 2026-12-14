using System;

/// <summary>Bir tetikleyicinin sonucu. Ilk ikisi SORGU etkisidir: olguyu isleyen sistem (TempoManager, Karsilik Gucu) sorar.</summary>
public enum PerkTriggerEffect
{
    /// <summary>Savunma Tempo'suna eklenen taban kazanc; Savunma Butcesinden gecer (basamak ve tavan gecerli).</summary>
    DefenseTempoBonus = 0,
    /// <summary>Karsilik Gucu kazancinin carpani (CounterPower.AddDefense extraMultiplier).</summary>
    CounterGainMult = 1,
    /// <summary>Saldiri kaynakli Tempo (butce disi), ikincil kapsamda verilir: kademe olgusu ikincil yayimlanir.</summary>
    OffenseTempo = 2,
    /// <summary>Bekleme suresinin bir orani iade edilir (CooldownLedger: alt sinir ve iade siniri gecerli).</summary>
    CooldownRefundFraction = 3,
    /// <summary>Sureli istatistik katkisi (PerkStatSet.AddTimed; ayni kaynak birikmez, yenilenir).</summary>
    TimedStat = 4,
}

/// <summary>
/// Veriyle tanimlanan perk: "olgu K (birincil, kosullar) olunca E etkisi, L siniriyla". Saf veri.
/// Kendi ciktisiyla dongu kuramaz: yalniz birincil (depth 0) olgulara bakar, OffenseTempo ikincil kapsamda verilir.
/// </summary>
[Serializable]
public sealed class PerkTriggerDef
{
    public CombatFactKind[] kinds = new CombatFactKind[0];
    /// <summary>Olgu gercek bir tehdide bagli olmali (quality != None).</summary>
    public bool requireThreat = true;
    /// <summary>0 = kademe sarti yok; aksi halde bu Tempo kademesi ve uzeri.</summary>
    public int minTier;
    public PerkTriggerEffect effect;
    public float value;
    public PerkStat stat;
    public float duration;
    public ActionKind cooldown = ActionKind.None;
    /// <summary>Her N gecerli olguda bir etki (1 = her seferinde). Ayni kok olay sayaci bir kez arttirir.</summary>
    public int everyN = 1;
    /// <summary>Iki etki arasinda en az bu kadar sn (0 = sinir yok).</summary>
    public float minInterval;

    public PerkTriggerDef() { }

    public PerkTriggerDef(PerkTriggerEffect effect, float value, params CombatFactKind[] kinds)
    {
        this.effect = effect; this.value = value; this.kinds = kinds ?? new CombatFactKind[0];
    }

    public bool Matches(CombatFactKind k)
    {
        if (kinds == null) return false;
        for (int i = 0; i < kinds.Length; i++) if (kinds[i] == k) return true;
        return false;
    }
}

/// <summary>
/// Tek tetikleyicinin calisma durumu ve tekrar siniri (saf C#). Accept true donerse etki uygulanir.
/// Kurallar: yalniz birincil olgu; ayni kok olay ikinci kez sayilmaz; kademe/tehdit sarti; N'de bir; en kisa aralik.
/// </summary>
public sealed class PerkTriggerGate
{
    private readonly PerkTriggerDef def;
    private readonly RepeatLimiter limiter = new RepeatLimiter();
    private int counter;
    private long lastRoot;
    /// <summary>
    /// Son sayilan koklerin kisa hafizasi. Kare sonunda gelen IndirectKill, ayni koke ait Kill'den sonra baska koklerin
    /// olgulari araya girdiginde de ikinci kez sayilmasin ("oldurme bonusu ikincil efektle cogaltilmaz").
    /// </summary>
    private const int RootMemory = 8;
    private readonly long[] recentRoots = new long[RootMemory];
    private int recentNext;

    public PerkTriggerGate(PerkTriggerDef def)
    {
        if (def == null) throw new ArgumentNullException("def");
        this.def = def;
    }

    public PerkTriggerDef Def { get { return def; } }
    public int Counter { get { return counter; } }

    public bool Accept(CombatFact fact, int tempoTier, float now)
    {
        if (!fact.IsPrimary) return false;
        if (!def.Matches(fact.kind)) return false;
        if (def.requireThreat && fact.quality == ThreatQuality.None) return false;
        // IndirectKill yalniz oldurme odulu olarak gecer (M/K S08/S09): sahibi oyuncuya yazilmamis olum tetik vermez.
        if (fact.kind == CombatFactKind.IndirectKill && !KillCreditRules.GrantsKillTempo(fact.kind, fact.killCredit)) return false;
        if (tempoTier < def.minTier) return false;
        if (fact.rootId != 0 && (fact.rootId == lastRoot || SeenRoot(fact.rootId))) return false;
        lastRoot = fact.rootId;
        if (fact.rootId != 0)
        {
            recentRoots[recentNext] = fact.rootId;
            recentNext = (recentNext + 1) % RootMemory;
        }

        counter++;
        int n = def.everyN < 1 ? 1 : def.everyN;
        if (counter < n) return false;
        if (def.minInterval > 0f && !limiter.TryInterval(1, def.minInterval, now))
        {
            counter = n - 1; // aralik dolmadi: hak bir sonraki gecerli olguya kalir
            return false;
        }
        counter = 0;
        return true;
    }

    private bool SeenRoot(long root)
    {
        for (int i = 0; i < RootMemory; i++) if (recentRoots[i] == root) return true;
        return false;
    }

    /// <summary>Oda/karsilasma degisimi.</summary>
    public void Reset()
    {
        counter = 0;
        lastRoot = 0;
        System.Array.Clear(recentRoots, 0, RootMemory);
        recentNext = 0;
        limiter.Reset();
    }
}
