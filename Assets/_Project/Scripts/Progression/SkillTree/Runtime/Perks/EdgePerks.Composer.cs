using System.Collections.Generic;
using UnityEngine;

// Cadence agaci: Bestekar uzmanlasmasi (C06-C10). C06 Bagli Nota saf istatistiktir (ComboPatternTracker okur).

/// <summary>
/// Bestekar ortak davranisi (ilk acik ornek surucu).
///  C07 Cift Yorum: Hub'da Kalip Defteri'nden secilen alternatif dizi (ComposerRules.GenerateAlternates listesinden) ayni
///      Vurgu'yu verir; asil dizi de calismaya devam eder. Gecersizlesen secim yok sayilir.
///  C08 Dogaclama: tam eslesme yoksa tek yanlis notayi affeder (ForgivingMatch); Vurgu zayiflar, Motif/Beste sayilmaz;
///      bekleme ImproviseCharge.
///  C09 Motif: gercek hedefe inen uc farkli Vurgu -> sonraki Vurgu'nun kalan toparlanmasi kisalir (ActionResolver alt siniri).
///  C10 Buyuk Beste: Hub'da siralanan uc kalip sirayla gercek hedefe inerse ucuncu Vurgu guclenir ve hedefin cevresine
///      ikincil bir sok dalgasi yayar (gard/denge kiramaz; birincil odul yok); bekleme.
/// Vurgu kopyalari: paylasilan ComboAccent nesnesine yazilmaz.
/// </summary>
public sealed class EdgeComposerPerk : PerkBehaviour
{
    private static readonly List<EdgeComposerPerk> live = new List<EdgeComposerPerk>();
    private static readonly PerkResourceMeter motifMeter = new PerkResourceMeter { perkId = "C09", name = "Motif", color = TempoUITheme.VioletSoft };
    private static readonly PerkResourceMeter suiteMeter = new PerkResourceMeter { perkId = "C10", name = "Büyük Beste", color = TempoUITheme.Violet };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { live.Clear(); }

    private readonly ImproviseCharge improvise = new ImproviseCharge { cooldown = PerkRegistry.C08Cooldown };
    private readonly MotifCounter motif = new MotifCounter { lifetime = PerkRegistry.C09Lifetime, rebuildLock = PerkRegistry.C09RebuildLock };
    private readonly SuiteTracker suite = new SuiteTracker { window = PerkRegistry.C10Window, cooldown = PerkRegistry.C10Cooldown };

    // C07: secilen alternatif diziler (kalip kopyasi -> asil kalip).
    private readonly List<ComboPattern> altPatterns = new List<ComboPattern>();
    private readonly Dictionary<ComboPattern, ComboPattern> altToOriginal = new Dictionary<ComboPattern, ComboPattern>();
    private readonly List<ComboNote> stream = new List<ComboNote>(10);
    private readonly List<ComboNote[]> forgivePool = new List<ComboNote[]>();
    private readonly List<ComboPattern> forgiveOwners = new List<ComboPattern>();
    private string altSignature;
    private string suiteSignature;

    // Kaynak kod incelemesi K19: Vurgu cozumu saldirinin Hazirliginda calisir. Saldiri taahhutten once iptal edilirse
    // (AttackCancelled, ayni kok) C08 hakki ve C10 beste durumu cozumden onceki haline doner: erken vazgecme hak ya da
    // ilerleme kaybettirmez (Olcu'nun gecici V notasiyla ayni kural). Taahhut edilen saldirinin iskasi, yanlis ya da
    // affedilmis kalibi icin mevcut ceza aynen kalir: geri alma yalniz AttackCancelled'da.
    private long resolvedRoot;
    private float improviseBefore;
    private SuiteTracker.State suiteBefore;
    private bool suiteTouched;

    private bool Driver { get { return live.Count > 0 && live[0] == this; } }
    private static bool Has(string id) { return PerkHooks.IsActive(id); }

    protected override void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
        if (!Driver) return;
        if (Has("C09") && !PerkHooks.ResourceMeters.Contains(motifMeter)) PerkHooks.ResourceMeters.Add(motifMeter);
        if (Has("C10") && !PerkHooks.ResourceMeters.Contains(suiteMeter)) PerkHooks.ResourceMeters.Add(suiteMeter);
        altSignature = null;
        suiteSignature = null;
    }

    protected override void OnDisable()
    {
        live.Remove(this);
        if (live.Count > 0) return;
        PerkHooks.ResourceMeters.Remove(motifMeter);
        PerkHooks.ResourceMeters.Remove(suiteMeter);
        altPatterns.Clear();
        altToOriginal.Clear();
    }

    // ───────────────────────── kayit (Hub secimleri) ─────────────────────────

    private static ComposerSaveState Save
    {
        get { return SaveManager.Instance != null && SaveManager.Instance.data != null ? SaveManager.Instance.data.composer : null; }
    }

    /// <summary>Kalip Defteri ve beste anahtari: silah turu.</summary>
    public static string WeaponKey(WeaponSO weapon) { return WeaponArchetypeDefaults.ResolveWeaponType(weapon).ToString(); }

    /// <summary>Silahin diger kaliplarinin nota dizileri (alternatif kurallari icin).</summary>
    public static List<ComboNote[]> NotesOf(IReadOnlyList<ComboPattern> patterns)
    {
        List<ComboNote[]> l = new List<ComboNote[]>();
        for (int i = 0; patterns != null && i < patterns.Count; i++)
            if (patterns[i] != null && patterns[i].notes != null) l.Add(patterns[i].notes);
        return l;
    }

    /// <summary>Kayitli alternatif bu kalip icin hala gecerliyse dizisi (yoksa null).</summary>
    public static ComboNote[] StoredAlternate(ComboPattern p, IReadOnlyList<ComboPattern> all)
    {
        ComposerSaveState s = Save;
        if (s == null || p == null || p.notes == null) return null;
        string stored = s.GetAlternate(p.id);
        if (string.IsNullOrEmpty(stored) || !ComposerRules.IsStoredChoiceValid(p.notes, stored, NotesOf(all))) return null;
        return ComposerRules.Decode(stored);
    }

    private void RebuildAlternates(ComboPatternTracker tracker)
    {
        ComposerSaveState s = Save;
        string sig = (s != null && s.alternates != null ? string.Join(";", s.alternates) : "") + "|" + (tracker.Weapon != null ? tracker.Weapon.GetEntityId().ToString() : "-")
                     + "|" + tracker.ActivePatterns.Count;
        if (sig == altSignature) return;
        altSignature = sig;
        altPatterns.Clear();
        altToOriginal.Clear();
        IReadOnlyList<ComboPattern> all = tracker.Patterns;
        IReadOnlyList<ComboPattern> act = tracker.ActivePatterns;
        for (int i = 0; act != null && i < act.Count; i++)
        {
            ComboPattern p = act[i];
            ComboNote[] alt = StoredAlternate(p, all);
            if (alt == null) continue;
            ComboPattern copy = new ComboPattern { id = p.id, displayName = p.displayName, notes = alt, accent = p.accent, requiredRarity = p.requiredRarity, requiredWeaponLevel = p.requiredWeaponLevel };
            altPatterns.Add(copy);
            altToOriginal[copy] = p;
        }
    }

    private void RebuildSuite(ComboPatternTracker tracker)
    {
        ComposerSaveState s = Save;
        string key = WeaponKey(tracker.Weapon);
        List<string> ids = s != null ? s.GetSuite(key) : new List<string>();
        string sig = key + "|" + string.Join(",", ids);
        if (sig == suiteSignature) return;
        suiteSignature = sig;
        List<string> available = new List<string>();
        IReadOnlyList<ComboPattern> act = tracker.ActivePatterns;
        for (int i = 0; act != null && i < act.Count; i++) if (act[i] != null) available.Add(act[i].id);
        suite.Configure(SuiteTracker.IsValidSuite(ids, available) ? ids : null);
    }

    // ───────────────────────── vurgu cozumu ─────────────────────────

    public override void ResolveAccent(ComboPatternTracker tracker, float now, ref PerkAccentResolution res)
    {
        if (!Driver || tracker == null) return;

        // K19: bu saldirinin cozumden onceki durumu (kok 0 ise geri alma yok: iptal olgusu eslesmez).
        resolvedRoot = res.rootId;
        improviseBefore = improvise.Capture();
        suiteTouched = false;

        // C07: secilen alternatif dizi asil kalibin Vurgusunu verir (en uzun eslesme kazanir).
        if (Has("C07"))
        {
            RebuildAlternates(tracker);
            if (altPatterns.Count > 0)
            {
                ComboPattern altHit = tracker.Matcher.MatchAttack(now, altPatterns);
                ComboPattern orig;
                if (altHit != null && altToOriginal.TryGetValue(altHit, out orig)
                    && (res.pattern == null || altHit.notes.Length > res.pattern.notes.Length))
                {
                    res.pattern = orig;
                    res.accent = orig.accent;
                    res.perkSourced = true; // alternatif dizinin Vurgusu perk urunu: Tempo payi ikincil
                }
            }
        }

        // C08: tam eslesme yoksa tek yanlis nota affedilir (zayif Vurgu).
        if (res.pattern == null && Has("C08") && improvise.Ready(now) && EdgeFx.LiveEnemies() > 0)
        {
            forgivePool.Clear();
            forgiveOwners.Clear();
            IReadOnlyList<ComboPattern> act = tracker.ActivePatterns;
            for (int i = 0; act != null && i < act.Count; i++)
                if (act[i] != null && act[i].notes != null) { forgivePool.Add(act[i].notes); forgiveOwners.Add(act[i]); }
            for (int i = 0; i < altPatterns.Count; i++) { forgivePool.Add(altPatterns[i].notes); forgiveOwners.Add(altToOriginal[altPatterns[i]]); }
            tracker.Matcher.BuildAttackStream(now, stream);
            int wrong;
            int idx = ForgivingMatch.Find(stream, forgivePool, out wrong);
            if (idx >= 0 && improvise.TryUse(now))
            {
                ComboPattern p = forgiveOwners[idx];
                res.pattern = p;
                res.accent = Weakened(p.accent);
                res.forgiven = true;
                res.perkSourced = true; // affedilen Vurgu perk urunu: Tempo payi ikincil
                EdgeWave.Popup(Ctx != null ? Ctx.Player : null, "DOĞAÇLAMA", TempoUITheme.VioletSoft, 4f);
            }
        }

        // C10: siradaki beste adimi; final Vurgusu guclenir.
        if (res.pattern != null && Has("C10"))
        {
            RebuildSuite(tracker);
            suiteBefore = suite.Capture();
            suiteTouched = true;
            if (suite.OnAccentStarted(res.pattern.id, res.forgiven, res.rootId, now))
                res.accent = Finale(res.accent ?? res.pattern.accent);
        }
    }

    private static ComboAccent Clone(ComboAccent a)
    {
        if (a == null) return new ComboAccent();
        return new ComboAccent
        {
            damageMultiplier = a.damageMultiplier, stabilityMultiplier = a.stabilityMultiplier, rangeBonus = a.rangeBonus,
            motion = a.motion, breaksGuard = a.breaksGuard, tempoGain = a.tempoGain,
        };
    }

    private static ComboAccent Weakened(ComboAccent a)
    {
        ComboAccent c = Clone(a);
        c.damageMultiplier = ForgivingMatch.Weaken(c.damageMultiplier, PerkRegistry.C08Keep);
        c.stabilityMultiplier = ForgivingMatch.Weaken(c.stabilityMultiplier, PerkRegistry.C08Keep);
        c.tempoGain *= PerkRegistry.C08Keep;
        c.breaksGuard = false; // affedilen Vurgu gard kirmaz
        return c;
    }

    private static ComboAccent Finale(ComboAccent a)
    {
        ComboAccent c = Clone(a);
        c.damageMultiplier = 1f + (c.damageMultiplier - 1f) * PerkRegistry.C10DamageBoost + 0.15f;
        c.stabilityMultiplier *= PerkRegistry.C10BalanceBoost;
        c.breaksGuard = true; // boss/elit yeniden kirma kilidi savunma tarafinda gecerli
        // Tempo kazanci artmaz: final ikincil bir odul degildir.
        return c;
    }

    // ───────────────────────── olgular ─────────────────────────

    public override void OnFact(CombatFact fact)
    {
        if (!Driver) return;
        // K19: Hazirlikta vazgecilen (ya da kesilen) saldiri: Vurgu cozumunun C08 / C10 etkisi geri alinir.
        if (fact.kind == CombatFactKind.AttackCancelled)
        {
            if (fact.IsPrimary) RevertCancelledAccent(fact.rootId);
            return;
        }
        if (fact.kind != CombatFactKind.AccentLanded || !EdgeFx.Real(fact) || Ctx == null) return;
        ComboPatternTracker t = EdgeFx.Tracker(Ctx);
        if (t == null || t.LastAccentPattern == null || t.LastAccentRoot != fact.rootId) return;
        float now = fact.time;

        if (Has("C09") && motif.OnAccentLanded(t.LastAccentPattern.id, t.LastAccentForgiven, now))
        {
            float cut = CombatCore.Actions.ShortenRecovery(ActionKind.Attack, PerkRegistry.C09RecoveryCut, CombatCore.Now);
            if (cut > 0f) EdgeWave.Popup(Ctx.Player, "MOTİF", TempoUITheme.VioletSoft, 4f);
        }

        if (Has("C10") && suite.OnAccentLanded(fact.rootId, now))
        {
            EnemyBase target = fact.subject as EnemyBase;
            Vector2 at = target != null ? (Vector2)target.transform.position : (Vector2)Ctx.Player.transform.position;
            // Ikincil sok dalgasi: birincil hedef haric; gard/denge kiramaz, olgu/odul uretmez.
            EdgeWave.Pulse(at, PerkRegistry.C10WaveRadius, PerkRegistry.C10WaveDamage, PerkRegistry.C10WaveBalance, target, Ctx.Player, TempoUITheme.Violet);
            EdgeWave.Popup(Ctx.Player, "BÜYÜK BESTE", TempoUITheme.Violet, 6f);
            EdgeFx.Cue(Ctx.Player, 12, 0.22f, 2);
        }
    }

    private void RevertCancelledAccent(long rootId)
    {
        if (rootId == 0 || rootId != resolvedRoot) return;
        resolvedRoot = 0;
        improvise.Restore(improviseBefore);
        if (suiteTouched) suite.Restore(suiteBefore);
        suiteTouched = false;
    }

    public override void Tick(float now, float dt)
    {
        if (!Driver) return;
        motifMeter.fill01 = motif.IsReady(now) ? 1f : motif.Count / 3f;
        motifMeter.highlighted = motif.IsReady(now);
        suiteMeter.fill01 = suite.Configured ? suite.Progress / 3f : 0f;
        suiteMeter.name = suite.Configured ? "Büyük Beste " + suite.Progress + "/3" : "Büyük Beste (Hub'da seç)";
        suiteMeter.highlighted = suite.Configured && suite.Progress == 2;
    }

    public override void OnRoomStarted()
    {
        if (!Driver) return;
        motif.Reset();
        suite.Reset();
        improvise.Reset();
        resolvedRoot = 0; // onceki odanin cozumu yeni odaya geri yuklenmez
        suiteTouched = false;
        altSignature = null;
        suiteSignature = null;
    }
}
