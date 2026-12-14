using System;
using System.Collections.Generic;

/// <summary>Bir olgu turunun bir agaca verdigi taban XP (belge 4.2).</summary>
[Serializable]
public class SkillXpSource
{
    public CombatFactKind kind;
    public string treeId;
    public int xp;
    /// <summary>0 = kademe sartı yok; aksi halde bu kademe ve uzeri (Tempo kademesi, T0-T3).</summary>
    public int minTier;

    public SkillXpSource() { }
    public SkillXpSource(CombatFactKind kind, string treeId, int xp, int minTier = 0)
    {
        this.kind = kind; this.treeId = treeId; this.xp = xp; this.minTier = minTier;
    }
}

/// <summary>Bir hata turunun agaca verdigi negatif XP (belge 4.3). xp negatif yazilir.</summary>
[Serializable]
public class SkillXpPenalty
{
    public CombatFactKind kind;
    public string treeId;
    public int xp;

    public SkillXpPenalty() { }
    public SkillXpPenalty(CombatFactKind kind, string treeId, int xp)
    {
        this.kind = kind; this.treeId = treeId; this.xp = xp;
    }
}

/// <summary>
/// XP tablolari ve sabitleri. Kod varsayilanlari belge 4.2/4.3 orneklerinden; bir ScriptableObject ileride bu sinifi sarip degistirebilir.
/// Form agaci satirlari yalniz o form aktifken islenir; tehdit kalitesi carpani yalniz pozitif XP'ye uygulanir.
/// </summary>
[Serializable]
public class SkillXpRules
{
    public float multNormal = 1f;
    public float multStrong = 1.2f;
    public float multElite = 1.5f;
    public float multMiniBoss = 1.75f;
    public float multBoss = 2f;

    /// <summary>Bir dusmandan bu kadar XP olayi tam deger verir; sonrasi azalir (mini boss ve boss muaf).</summary>
    public int diminishFreeEvents = 5;
    /// <summary>Serbest olaylardan sonra her olay basina dusus.</summary>
    public float diminishStep = 0.08f;
    /// <summary>Azalmanin tabani (carpan bunun altina inmez).</summary>
    public float diminishFloor = 0.3f;

    // V3 P9 (tasarim 12, B.4): (rakip, hamle) tekrar anahtari. Ayni rakibin ayni hamlesine verilen savunma/karsilik XP'si
    // repeatFreeEventsV3 olaydan sonra azalir; boss/mini boss dusman basi azalmadan muaftir ama hamle tekrarina tabidir.
    // Yeni alanlar (asset'te yok, kod varsayilani). Asistan varsayimi.
    public int repeatFreeEventsV3 = 2;
    public float repeatStepV3 = 0.2f;
    public float repeatFloorV3 = 0.3f;

    public SkillXpSource[] sources = DefaultSources();
    public SkillXpPenalty[] penalties = DefaultPenalties();

    public static SkillXpRules CreateDefault() { return new SkillXpRules(); }

    public float QualityMultiplier(ThreatQuality q)
    {
        switch (q)
        {
            case ThreatQuality.Normal: return multNormal;
            case ThreatQuality.Strong: return multStrong;
            case ThreatQuality.Elite: return multElite;
            case ThreatQuality.MiniBoss: return multMiniBoss;
            case ThreatQuality.Boss: return multBoss;
            default: return 0f;
        }
    }

    public static bool IsDiminishExempt(ThreatQuality q) { return q == ThreatQuality.MiniBoss || q == ThreatQuality.Boss; }

    /// <summary>V3: ayni (rakip, hamle) anahtarindan onceden uretilmis "prior" sayida olaydan sonraki olayin carpani.</summary>
    public float RepeatFactor(int prior)
    {
        int over = prior - repeatFreeEventsV3 + 1;
        if (over <= 0) return 1f;
        float f = 1f - repeatStepV3 * over;
        return f < repeatFloorV3 ? repeatFloorV3 : f;
    }

    /// <summary>Ayni dusmandan onceden uretilmis "ordinal" sayida XP olayindan sonraki olayin carpani.</summary>
    public float DiminishFactor(int priorEvents)
    {
        int over = priorEvents - diminishFreeEvents;
        if (over <= 0) return 1f;
        float f = 1f - diminishStep * over;
        return f < diminishFloor ? diminishFloor : f;
    }

    public static SkillXpSource[] DefaultSources()
    {
        string D = SkillTreeIds.Dash, P = SkillTreeIds.Parry, C = SkillTreeIds.Cadence, O = SkillTreeIds.Overdrive;
        string H = SkillTreeIds.Human, M = SkillTreeIds.Demon;
        return new[]
        {
            // Dash
            new SkillXpSource(CombatFactKind.Dodge, D, 10),
            new SkillXpSource(CombatFactKind.LastMomentDodge, D, 18),
            new SkillXpSource(CombatFactKind.OpeningUsed, D, 8),
            // Alan saldirisindan kacinma: Dodge (10) ile ayni kokte en yuksek odul 15; son an (18) zaten kapsar.
            new SkillXpSource(CombatFactKind.AreaDodge, D, 15),
            // Kacis sonrasi karsi saldiri: isabet kokunde; ayni isabetin OpeningUsed'i (8) varsa o kapsar.
            new SkillXpSource(CombatFactKind.DodgeCounterHit, D, 6),
            // Parry (Clash dahil)
            new SkillXpSource(CombatFactKind.Parry, P, 10),
            new SkillXpSource(CombatFactKind.PerfectParry, P, 18),
            new SkillXpSource(CombatFactKind.ProjectileReflectHit, P, 8),
            new SkillXpSource(CombatFactKind.ClashWon, P, 14),
            new SkillXpSource(CombatFactKind.ClashOverwhelm, P, 14),
            new SkillXpSource(CombatFactKind.ClashEven, P, 7),
            new SkillXpSource(CombatFactKind.BloodCounterHit, P, 14),
            // V3 P9 manuel karsilik (tasarim 4.4, 12 "Parry ardisik savunma/Clash/manuel karsilik"): otomatik Riposte yok.
            new SkillXpSource(CombatFactKind.Riposte, P, 8),
            // Cadence
            new SkillXpSource(CombatFactKind.PatternCompleted, C, 12),
            new SkillXpSource(CombatFactKind.HardPatternCompleted, C, 22),
            new SkillXpSource(CombatFactKind.PulseOverlap, C, 16),
            new SkillXpSource(CombatFactKind.PulseFullTurn, C, 10),
            new SkillXpSource(CombatFactKind.VariedActionChain, C, 8),
            // Overdrive (yuksek Tempo = T2 ve uzeri; T3 koruma = T3)
            new SkillXpSource(CombatFactKind.TierUp, O, 10),
            new SkillXpSource(CombatFactKind.PeakHeld, O, 15, 3),
            new SkillXpSource(CombatFactKind.GuardBroken, O, 8, 2),
            new SkillXpSource(CombatFactKind.Kill, O, 10, 2),
            new SkillXpSource(CombatFactKind.Execution, O, 18),
            // Insan formu
            new SkillXpSource(CombatFactKind.RhythmHit, H, 6),
            new SkillXpSource(CombatFactKind.LastMomentDodge, H, 12),
            new SkillXpSource(CombatFactKind.Riposte, H, 12),
            new SkillXpSource(CombatFactKind.HeartTriggered, H, 5),
            // Iblis formu
            new SkillXpSource(CombatFactKind.BloodAccept, M, 12),
            new SkillXpSource(CombatFactKind.ShadowLungeHit, M, 8),
            new SkillXpSource(CombatFactKind.ChainSustained, M, 10),
            new SkillXpSource(CombatFactKind.HeartTriggered, M, 5),
            new SkillXpSource(CombatFactKind.Execution, M, 18),
        };
    }

    public static SkillXpPenalty[] DefaultPenalties()
    {
        return new[]
        {
            new SkillXpPenalty(CombatFactKind.DodgeFailed, SkillTreeIds.Dash, -4),
            new SkillXpPenalty(CombatFactKind.TrapCaught, SkillTreeIds.Dash, -3),
            new SkillXpPenalty(CombatFactKind.RhythmMissed, SkillTreeIds.Human, -2),
            new SkillXpPenalty(CombatFactKind.ParryFailed, SkillTreeIds.Parry, -5),
            new SkillXpPenalty(CombatFactKind.ClashLost, SkillTreeIds.Parry, -4),
            // V3 hata olgulari eski karsiliklarinin cezasini alir (ayni kokte en buyuk ceza; ikisi birden yayimlansa da toplanmaz).
            // P2: ParryWhiffed XP cezasi yok (tasarim B.4.3: bosluga Parry notr; ceza yalniz "zamanlamayi kacirip hasar almak").
            // Bosa Parry + gercek hasar ParryFailed (-5) olur; bosa Parry'nin kendi bedeli uzun beklemedir.
            new SkillXpPenalty(CombatFactKind.ParryWrongDirection, SkillTreeIds.Parry, -5),
            new SkillXpPenalty(CombatFactKind.ClashCrushed, SkillTreeIds.Parry, -4),
            new SkillXpPenalty(CombatFactKind.PatternBroken, SkillTreeIds.Cadence, -2),
            // V3 P9: okunur ritim rakibe Parry / Perfect Parry verdi (dogrulanabilir hata). Blok olagan baskidir: ceza yok.
            // Ayni kokte PatternBroken (-2) ile ust uste binmez (kok ve agac basina en buyuk ceza).
            new SkillXpPenalty(CombatFactKind.AttackParriedByEnemy, SkillTreeIds.Cadence, -2),
            new SkillXpPenalty(CombatFactKind.AttackPerfectParriedByEnemy, SkillTreeIds.Cadence, -3),
            new SkillXpPenalty(CombatFactKind.TierDown, SkillTreeIds.Overdrive, -4),
            // TierCrash ayni olayda TierDown ile ust uste binmez: ayni kok icin en buyuk ceza gecerlidir
            new SkillXpPenalty(CombatFactKind.TierCrash, SkillTreeIds.Overdrive, -8),
            new SkillXpPenalty(CombatFactKind.BloodAcceptFailed, SkillTreeIds.Demon, -5),
            new SkillXpPenalty(CombatFactKind.ChainLost, SkillTreeIds.Demon, -3),
        };
    }
}

/// <summary>Bir XP degisiminin ozeti (HUD ve rapor icin).</summary>
public struct SkillXpEvent
{
    public string treeId;
    public CombatFactKind kind;
    /// <summary>Bu olayin ledger tarafindan verdigi/kesinti isaretli miktar (tekrar eden kapsayici odulde yalniz fark).</summary>
    public int requested;
    /// <summary>AddXp'nin gercekte uyguladigi isaretli degisim.</summary>
    public int applied;
    public bool leveledUp;
    public int enemyId;
}

/// <summary>Bir agacin run istatistikleri (belge 4.4).</summary>
public sealed class TreeRunStats
{
    public string treeId;
    /// <summary>Brut pozitif XP (azami seviyede uygulanamayan kisim dahil).</summary>
    public int grossPositive;
    /// <summary>Nominal ceza buyuklugu (pozitif sayi).</summary>
    public int nominalPenalty;
    /// <summary>Taban korumasi sonrasi gercekten kaybedilen XP (pozitif sayi).</summary>
    public int actuallyLost;
    /// <summary>Gercekten uygulanan net XP degisimi.</summary>
    public int net;
    public int levelsGained;
    public int successCount;
    public int failureCount;

    public float SuccessRate
    {
        get { int t = successCount + failureCount; return t == 0 ? 0f : (float)successCount / t; }
    }
}

public struct FactKindCount
{
    public CombatFactKind kind;
    public int count;
}

/// <summary>Bir olgu turunun run boyunca urettigi XP (tum agaclar toplami): kazanilan (brut) ve nominal ceza (pozitif).</summary>
public struct FactKindXp
{
    public CombatFactKind kind;
    public int gained;
    public int penalty;
}

/// <summary>BuildReport sonucu: duz veri nesnesi.</summary>
public sealed class SkillRunReport
{
    public List<TreeRunStats> trees = new List<TreeRunStats>();
    public List<FactKindCount> kindCounts = new List<FactKindCount>();
    /// <summary>Olgu turu basina XP dokumu (Savasin Yankilari "nereden kazandin" icin); yalniz XP/ceza uretenler.</summary>
    public List<FactKindXp> kindXp = new List<FactKindXp>();
    public int secondaryFacts;
    public int totalLevelsGained;
    /// <summary>S27: Dodge sayisinin icinden kit yer degistirmesiyle (Ikiz Gecis) gelenler (birincil).</summary>
    public int relocationDodges;
}

/// <summary>
/// Savas olgularini skill XP'sine ve run istatistigine ceviren saf sinif (belge 4 ve 12.1 "Skill XP Manager").
/// Sonradan CombatFactBus.OnFact'e baglanir; burada Handle dogrudan cagrilir.
/// Kurallar:
///  - Yalniz birincil (depth 0) olgular XP uretir/keser; ikincil olgular yalniz sayilir.
///  - Pozitif XP gercek tehdide baglidir (quality None = x0) ve kalite carpani alir; cezalar tehdit kalitesinden bagimsiz sabittir.
///  - Ayni kok olay ve ayni agac icin kapsayici oduller yigilmaz: en yuksek odul gecer (sonradan gelen daha yuksek odul farki ekler).
///    Cezalarda da ayni: bir kok icin en buyuk ceza (TierDown + TierCrash ust uste binmez).
///  - Dusman basina tekrar azalan getiri (mini boss/boss muaf).
///  - Negatif XP SkillTreeRules.AddXp ile seviye tabanina kisitlanir; nominal ceza ile gercek kayip ayri raporlanir.
/// </summary>
public sealed class SkillXpLedger
{
    private const int TrackerLimit = 4096;

    private readonly SkillTreeSaveState state;
    private readonly SkillTreeRules rules;
    private readonly SkillXpRules xpRules;

    public event Action<SkillXpEvent> OnXp;

    /// <summary>
    /// V3 P7 yogunluk: olum olgusunun (Kill) dusman basi odul carpani (kucultulen dalgada oda toplami korunur; 1 alti yok
    /// sayilir). Calisma katmani dusmanin EnemyBase.DensityRewardScale degerini verir; null = 1.
    /// </summary>
    public Func<CombatFact, float> KillXpScale;

    /// <summary>
    /// V3 P9: olgunun tehdidinin hamle adi (ThreatInfo.attackKey; calisma katmani tehdit defterinden verir). Bilinmiyorsa
    /// null: o olgu (rakip, hamle) tekrar azalmasina girmez.
    /// </summary>
    public Func<CombatFact, string> AttackKeyOf;

    // Run
    private readonly Dictionary<string, TreeRunStats> stats = new Dictionary<string, TreeRunStats>();
    private readonly Dictionary<CombatFactKind, int> kindCounts = new Dictionary<CombatFactKind, int>();
    private readonly Dictionary<CombatFactKind, int> kindGained = new Dictionary<CombatFactKind, int>();
    private readonly Dictionary<CombatFactKind, int> kindPenalty = new Dictionary<CombatFactKind, int>();
    private int secondaryFacts;
    private int relocationDodges;

    // Karsilasma
    private readonly Dictionary<long, int> granted = new Dictionary<long, int>();        // (kok, agac, isaret) -> verilen miktar
    private readonly Dictionary<int, int> enemyEvents = new Dictionary<int, int>();       // dusman -> XP olayi sayisi
    private readonly Dictionary<long, int> rootOrdinal = new Dictionary<long, int>();     // (kok, dusman) -> olayin sirasi
    private readonly Dictionary<long, int> repeatEvents = new Dictionary<long, int>();    // V3 (dusman, hamle) -> olay sayisi
    private readonly Dictionary<long, int> rootRepeat = new Dictionary<long, int>();      // V3 kok -> (dusman, hamle) sirasi

    public SkillXpLedger(SkillTreeSaveState state, SkillTreeRules rules = null, SkillXpRules xpRules = null)
    {
        if (state == null) throw new ArgumentNullException("state");
        this.state = state;
        this.rules = rules ?? new SkillTreeRules();
        this.xpRules = xpRules ?? SkillXpRules.CreateDefault();
        ResetRun();
    }

    public SkillXpRules Rules { get { return xpRules; } }

    /// <summary>Yeni run: sayaclar ve karsilasma bellegi sifirlanir (kalici XP'ye dokunulmaz).</summary>
    public void ResetRun()
    {
        stats.Clear();
        for (int i = 0; i < SkillTreeIds.AllTrees.Length; i++)
            stats[SkillTreeIds.AllTrees[i]] = new TreeRunStats { treeId = SkillTreeIds.AllTrees[i] };
        kindCounts.Clear();
        kindGained.Clear();
        kindPenalty.Clear();
        secondaryFacts = 0;
        relocationDodges = 0;
        ResetEncounter();
    }

    /// <summary>Yeni karsilasma/oda: dusman basina azalan getiri ve kok olay bellegi sifirlanir.</summary>
    public void ResetEncounter()
    {
        granted.Clear();
        enemyEvents.Clear();
        rootOrdinal.Clear();
        repeatEvents.Clear();
        rootRepeat.Clear();
    }

    /// <summary>Bir olguyu isler. Donus: XP degisimi uygulanan satir (agac) sayisi.</summary>
    public int Handle(CombatFact fact, SkillFormKind activeForm, int tempoTier)
    {
        if (!fact.IsPrimary)
        {
            secondaryFacts++;
            return 0;
        }
        int c;
        kindCounts.TryGetValue(fact.kind, out c);
        kindCounts[fact.kind] = c + 1;
        if (fact.relocationDodge) relocationDodges++;

        int touched = 0;
        // K08.2: dolayli oldurme XP tablosunda Kill satirlarini kullanir (ayni tutar, ayni kademe sarti; yeni satir yok).
        CombatFactKind sourceKind = KillCreditRules.XpSourceKind(fact.kind);

        // ── oduller ──
        float qmul = xpRules.QualityMultiplier(fact.quality);
        if (qmul > 0f && xpRules.sources != null)
        {
            bool exempt = SkillXpRules.IsDiminishExempt(fact.quality);
            // V3 P9 (rakip, hamle) tekrari: boss dahil; ayni kok icin ilk sira sabit.
            long repKey = 0;
            int repOrdinal = -1;
            if (fact.threatId != 0 && AttackKeyOf != null)
            {
                string ak = AttackKeyOf(fact);
                if (!string.IsNullOrEmpty(ak))
                {
                    repKey = RepeatKey(fact.enemyId, ak);
                    repOrdinal = RepeatOrdinalFor(fact.rootId, repKey);
                }
            }
            float repFactor = repOrdinal >= 0 ? xpRules.RepeatFactor(repOrdinal) : 1f;
            for (int i = 0; i < xpRules.sources.Length; i++)
            {
                SkillXpSource src = xpRules.sources[i];
                if (src.kind != sourceKind || src.xp <= 0) continue;
                if (tempoTier < src.minTier) continue;
                if (!FormAllows(src.treeId, activeForm)) continue;

                int ordinal = 0;
                if (!exempt && fact.enemyId != 0) ordinal = OrdinalFor(fact);
                float dim = Math.Min(exempt ? 1f : xpRules.DiminishFactor(ordinal), repFactor);
                // V3 P7 yogunluk: kucultulen dalganin dusman basi olum odulu (oda toplami korunur).
                float density = sourceKind == CombatFactKind.Kill && KillXpScale != null ? Math.Max(1f, KillXpScale(fact)) : 1f;
                int amount = (int)Math.Round(src.xp * qmul * dim * density, MidpointRounding.AwayFromZero);
                if (amount < 1) amount = 1;

                long key = TrackKey(fact.rootId, src.treeId, false);
                int already = 0;
                bool tracked = fact.rootId != 0;
                if (tracked) granted.TryGetValue(key, out already);
                int delta = amount - already;
                if (delta <= 0) continue;

                if (tracked) { PruneTracker(); granted[key] = amount; }
                if (!exempt && fact.enemyId != 0) RegisterEnemyEvent(fact, ordinal);
                if (repOrdinal >= 0) RegisterRepeat(fact.rootId, repKey, repOrdinal);

                XpApplied r = rules.AddXp(state, src.treeId, delta);
                TreeRunStats st = stats[src.treeId];
                st.grossPositive += delta;
                AddTo(kindGained, fact.kind, delta);
                st.net += r.applied;
                st.levelsGained += r.levelsGained;
                if (already == 0) st.successCount++;
                Emit(src.treeId, fact, delta, r);
                touched++;
            }
        }

        // ── cezalar ──
        if (xpRules.penalties != null)
        {
            for (int i = 0; i < xpRules.penalties.Length; i++)
            {
                SkillXpPenalty pen = xpRules.penalties[i];
                if (pen.kind != fact.kind || pen.xp >= 0) continue;
                if (!FormAllows(pen.treeId, activeForm)) continue;

                long key = TrackKey(fact.rootId, pen.treeId, true);
                int already = 0;
                bool tracked = fact.rootId != 0;
                if (tracked) granted.TryGetValue(key, out already);   // negatif tutulur
                int delta = pen.xp - already;
                if (delta >= 0) continue;
                if (tracked) { PruneTracker(); granted[key] = pen.xp; }

                XpApplied r = rules.AddXp(state, pen.treeId, delta);
                TreeRunStats st = stats[pen.treeId];
                st.nominalPenalty += -delta;
                AddTo(kindPenalty, fact.kind, -delta);
                st.actuallyLost += -r.applied;
                st.net += r.applied;
                if (already == 0) st.failureCount++;
                Emit(pen.treeId, fact, delta, r);
                touched++;
            }
        }
        return touched;
    }

    /// <summary>Run sonu raporu (belge 4.4). Her cagrida yeni, bagimsiz bir nesne dondurur.</summary>
    public SkillRunReport BuildReport()
    {
        SkillRunReport rep = new SkillRunReport();
        for (int i = 0; i < SkillTreeIds.AllTrees.Length; i++)
        {
            TreeRunStats s = stats[SkillTreeIds.AllTrees[i]];
            rep.trees.Add(new TreeRunStats
            {
                treeId = s.treeId, grossPositive = s.grossPositive, nominalPenalty = s.nominalPenalty, actuallyLost = s.actuallyLost,
                net = s.net, levelsGained = s.levelsGained, successCount = s.successCount, failureCount = s.failureCount,
            });
            rep.totalLevelsGained += s.levelsGained;
        }
        foreach (KeyValuePair<CombatFactKind, int> kv in kindCounts)
            rep.kindCounts.Add(new FactKindCount { kind = kv.Key, count = kv.Value });
        rep.kindCounts.Sort(delegate (FactKindCount a, FactKindCount b) { return ((int)a.kind).CompareTo((int)b.kind); });
        HashSet<CombatFactKind> xpKinds = new HashSet<CombatFactKind>(kindGained.Keys);
        xpKinds.UnionWith(kindPenalty.Keys);
        foreach (CombatFactKind k in xpKinds)
        {
            int g, pn;
            kindGained.TryGetValue(k, out g);
            kindPenalty.TryGetValue(k, out pn);
            rep.kindXp.Add(new FactKindXp { kind = k, gained = g, penalty = pn });
        }
        rep.kindXp.Sort(delegate (FactKindXp a, FactKindXp b) { return ((int)a.kind).CompareTo((int)b.kind); });
        rep.secondaryFacts = secondaryFacts;
        rep.relocationDodges = relocationDodges;
        return rep;
    }

    private static void AddTo(Dictionary<CombatFactKind, int> map, CombatFactKind kind, int amount)
    {
        int c;
        map.TryGetValue(kind, out c);
        map[kind] = c + amount;
    }

    // ───────────────────────── yardimcilar ─────────────────────────

    private static bool FormAllows(string treeId, SkillFormKind activeForm)
    {
        if (!SkillTreeIds.IsFormTree(treeId)) return true;
        return SkillTreeIds.FormOfTree(treeId) == activeForm;
    }

    private static long TrackKey(long rootId, string treeId, bool penalty)
    {
        return rootId * 16 + SkillTreeIds.TreeIndex(treeId) * 2 + (penalty ? 1 : 0);
    }

    private static long OrdinalKey(CombatFact f) { return f.rootId * 100003L + f.enemyId; }

    /// <summary>Bu olgunun dusmandan kacinci XP olayi oldugu (ayni kok olay icin ilk deger sabit kalir).</summary>
    private int OrdinalFor(CombatFact f)
    {
        int ord;
        if (f.rootId != 0 && rootOrdinal.TryGetValue(OrdinalKey(f), out ord)) return ord;
        int n;
        enemyEvents.TryGetValue(f.enemyId, out n);
        return n;
    }

    private void RegisterEnemyEvent(CombatFact f, int ordinal)
    {
        if (f.rootId != 0)
        {
            long k = OrdinalKey(f);
            if (rootOrdinal.ContainsKey(k)) return;
            rootOrdinal[k] = ordinal;
        }
        int n;
        enemyEvents.TryGetValue(f.enemyId, out n);
        enemyEvents[f.enemyId] = n + 1;
    }

    private static long RepeatKey(int enemyId, string attackKey)
    {
        unchecked { return ((long)enemyId << 32) ^ (uint)attackKey.GetHashCode(); }
    }

    private int RepeatOrdinalFor(long rootId, long key)
    {
        int ord;
        if (rootId != 0 && rootRepeat.TryGetValue(rootId, out ord)) return ord;
        repeatEvents.TryGetValue(key, out ord);
        return ord;
    }

    private void RegisterRepeat(long rootId, long key, int ordinal)
    {
        if (rootId != 0)
        {
            if (rootRepeat.ContainsKey(rootId)) return;
            rootRepeat[rootId] = ordinal;
        }
        int n;
        repeatEvents.TryGetValue(key, out n);
        repeatEvents[key] = n + 1;
    }

    private void PruneTracker()
    {
        if (rootRepeat.Count > TrackerLimit) rootRepeat.Clear();
        if (granted.Count > TrackerLimit) granted.Clear();
        if (rootOrdinal.Count > TrackerLimit) rootOrdinal.Clear();
    }

    private void Emit(string treeId, CombatFact fact, int requested, XpApplied r)
    {
        Action<SkillXpEvent> h = OnXp;
        if (h == null) return;
        h(new SkillXpEvent { treeId = treeId, kind = fact.kind, requested = requested, applied = r.applied, leveledUp = r.LeveledUp, enemyId = fact.enemyId });
    }
}
