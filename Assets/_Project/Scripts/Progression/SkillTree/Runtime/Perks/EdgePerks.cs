using System.Collections.Generic;
using UnityEngine;

// F6 "Edge" dalgasi davranislari: fabrika, ortak yardimcilar ve Cadence Yan perk'leri.
// Virtuoz: EdgePerks.Virtuoso.cs, Overdrive + Hazne: EdgePerks.Overdrive.cs, Iblis + Kan Ayini: EdgePerks.Blood.cs.
// Kural: birincil oduller yalniz birincil olgulardan; perk Tempo'su Ctx.AddOffenseTempo (ikincil kapsam); bekleme iadesi
// yalniz CooldownLedger; toparlanma kisaltmasi yalniz ActionResolver.ShortenRecovery/ShiftWindows (alt sinirlar orada).
public static partial class PerkBehaviours
{
    static partial void CreateEdge(string key, ref PerkBehaviour result)
    {
        switch (key)
        {
            case PerkRegistry.BehaviourC11: result = new EdgeLastNotePerk(); break;
            case PerkRegistry.BehaviourC12: result = new EdgeForesightPerk(); break;
            case PerkRegistry.BehaviourC13: result = new EdgeFlawedScorePerk(); break;
            case PerkRegistry.BehaviourC20: result = new EdgeSilentBeatPerk(); break;
            case PerkRegistry.BehaviourC21: result = new EdgeClosingBeatPerk(); break;
            case PerkRegistry.BehaviourC27: result = new EdgeCleanFinishPerk(); break;
            case PerkRegistry.BehaviourC28: result = new EdgeCounterRhythmPerk(); break;
            case PerkRegistry.BehaviourC29: result = new EdgeQuietStartPerk(); break;
            case PerkRegistry.BehaviourVirtuoso: result = new EdgeVirtuosoPerk(); break;
            case PerkRegistry.BehaviourO11: result = new EdgeCrimsonWarningPerk(); break;
            case PerkRegistry.BehaviourO12: result = new EdgeLastEmberPerk(); break;
            case PerkRegistry.BehaviourO13: result = new EdgeLimitReflexPerk(); break;
            case PerkRegistry.BehaviourO19: result = new EdgeBeforeBattlePerk(); break;
            case PerkRegistry.BehaviourO20: result = new EdgeLostSparkPerk(); break;
            case PerkRegistry.BehaviourO21: result = new EdgeDeepBreathPerk(); break;
            case PerkRegistry.BehaviourO27: result = new EdgeAwePerk(); break;
            case PerkRegistry.BehaviourO28: result = new EdgeBrittleCouragePerk(); break;
            case PerkRegistry.BehaviourO29: result = new EdgeLastStandPerk(); break;
            case PerkRegistry.BehaviourReserve: result = new EdgeReservePerk(); break;
            case PerkRegistry.BehaviourBloodRite: result = new EdgeBloodRitePerk(); break;
            case PerkRegistry.BehaviourI11: result = new EdgePainMemoryPerk(); break;
            case PerkRegistry.BehaviourI12: result = new EdgeLastDropPerk(); break;
            case PerkRegistry.BehaviourI13: result = new EdgeBloodScentPerk(); break;
            case PerkRegistry.BehaviourI19: result = new EdgeResidualEssencePerk(); break;
            case PerkRegistry.BehaviourI20: result = new EdgePreyMemoryPerk(); break;
            case PerkRegistry.BehaviourI21: result = new EdgePoisonedMorselPerk(); break;
            case PerkRegistry.BehaviourI27: result = new EdgeHornSensePerk(); break;
            case PerkRegistry.BehaviourI28: result = new EdgeBoneRegrowthPerk(); break;
            case PerkRegistry.BehaviourI29: result = new EdgeShadowMemoryPerk(); break;
            // ikinci dalga: uzmanlasma basina ortak davranis
            case PerkRegistry.BehaviourComposer: result = new EdgeComposerPerk(); break;
            case PerkRegistry.BehaviourResonance: result = new EdgeResonancePerk(); break;
            case PerkRegistry.BehaviourOverflow: result = new EdgeOverflowPerk(); break;
            case PerkRegistry.BehaviourDominion: result = new EdgeDominionPerk(); break;
            case PerkRegistry.BehaviourDevourer: result = new EdgeDevourerPerk(); break;
            case PerkRegistry.BehaviourMetamorph: result = new EdgeMetamorphPerk(); break;
        }
    }
}

/// <summary>Edge davranislarinin ortak kucuk yardimcilari (ses ipucu, vurgu parlamasi, savas durumu).</summary>
internal static class EdgeFx
{
    private static AudioSource cueSource;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { cueSource = null; }

    /// <summary>Prosedurel nota ipucu (yeni ses dosyasi yok). semitone: ProceduralSfx.GetNote; tier 0..1 tini.</summary>
    public static void Cue(GameObject host, int semitone, float volume, int tone = 0)
    {
        float v = volume * TempoSettings.SfxVolume;
        if (host == null || v <= 0.0001f) return;
        if (cueSource == null)
        {
            GameObject go = new GameObject("EdgePerkCue");
            go.transform.SetParent(host.transform, false);
            cueSource = go.AddComponent<AudioSource>();
            cueSource.playOnAwake = false;
            cueSource.spatialBlend = 0f;
        }
        AudioClip clip = ProceduralSfx.GetNote(semitone, Mathf.Clamp(tone, 0, 3));
        if (clip != null) cueSource.PlayOneShot(clip, v);
    }

    /// <summary>Dusman modelini kisa parlatir (okunurluk ipucu; oynanisa etkisi yok).</summary>
    public static void Mark(EnemyBase e, Color c, float seconds)
    {
        if (e == null || e.IsDying) return;
        ModelHitFlash.Flash(e.gameObject, c, Mathf.Clamp(seconds, 0.05f, 1.2f));
    }

    /// <summary>Birincil ve gercek tehdide bagli olgu.</summary>
    public static bool Real(CombatFact f) { return f.IsPrimary && f.quality != ThreatQuality.None; }

    /// <summary>Canli (olmeyen) dusman sayisi; except haric.</summary>
    public static int LiveEnemies(EnemyBase except = null)
    {
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        int n = 0;
        if (all == null) return 0;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e != null && !e.IsDying && e != except) n++;
        }
        return n;
    }

    public static bool IsBossLike(EnemyBase e)
    {
        if (e == null) return false;
        EnemyCombatClass c = e.CombatClass;
        return c == EnemyCombatClass.Boss || c == EnemyCombatClass.MiniBoss;
    }

    public static bool IsBossQuality(ThreatQuality q) { return q == ThreatQuality.Boss || q == ThreatQuality.MiniBoss; }

    public static ComboPatternTracker Tracker(PerkContext ctx)
    {
        return ctx != null && ctx.Player != null ? ctx.Player.GetComponent<ComboPatternTracker>() : null;
    }

    /// <summary>Etkin kaliplar icin en iyi ilerleme ve "bir nota kala" durumu.</summary>
    public static int BestProgress(ComboPatternTracker t, float now, out bool oneLeft)
    {
        oneLeft = false;
        if (t == null) return 0;
        IReadOnlyList<ComboPattern> pats = t.ActivePatterns;
        int best = 0;
        if (pats == null) return 0;
        for (int i = 0; i < pats.Count; i++)
        {
            ComboPattern p = pats[i];
            if (p == null || p.notes == null || p.notes.Length < 2) continue;
            int prog = t.Matcher.GetProgress(p, now);
            if (prog > best) best = prog;
            if (prog > 0 && prog == p.notes.Length - 1) oneLeft = true;
        }
        return best;
    }
}

// ═══════════════════════════════ Cadence: Yan ═══════════════════════════════

/// <summary>C11 Son Nota: Vurgu ile oldurme Olcu hafizasini kisa sure uzatir. Boss: Vurgu ile denge kirma (daha seyrek).</summary>
public sealed class EdgeLastNotePerk : PerkBehaviour
{
    private readonly RepeatLimiter limiter = new RepeatLimiter();
    private long accentRoot;

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary || Ctx == null) return;
        switch (fact.kind)
        {
            case CombatFactKind.AccentLanded:
                if (fact.quality != ThreatQuality.None) accentRoot = fact.rootId;
                break;
            case CombatFactKind.Kill:
                if (EdgeFx.Real(fact) && fact.rootId != 0 && fact.rootId == accentRoot && limiter.TryInterval(1, PerkRegistry.C11Interval, fact.time))
                    Grant(fact.time);
                break;
            case CombatFactKind.BalanceBroken:
                if (EdgeFx.IsBossQuality(fact.quality) && fact.rootId == accentRoot && limiter.TryInterval(2, PerkRegistry.C11BossInterval, fact.time))
                    Grant(fact.time);
                break;
        }
    }

    private void Grant(float now)
    {
        PerkHooks.Stats.AddTimed(PerkStat.NoteMemoryMult, PerkRegistry.C11NoteMemory, now + PerkRegistry.C11Seconds, PerkId);
    }

    public override void OnRoomStarted() { limiter.Reset(); accentRoot = 0; }
}

/// <summary>C12 On Sezi: kalibin bitmesine bir nota kala kisa sesli ipucu (kalip zinciri basina bir kez).</summary>
public sealed class EdgeForesightPerk : PerkBehaviour
{
    private readonly RisingEdge edge = new RisingEdge();
    private ComboPatternTracker tracker;
    private float nextPoll;

    protected override void OnEnable()
    {
        tracker = EdgeFx.Tracker(Ctx);
        if (tracker != null) tracker.OnNotesChanged += Evaluate;
    }

    protected override void OnDisable()
    {
        if (tracker != null) tracker.OnNotesChanged -= Evaluate;
        tracker = null;
        edge.Reset();
    }

    public override void Tick(float now, float dt)
    {
        if (now < nextPoll) return;
        nextPoll = now + 0.1f; // Es penceresi ve tampon suresi olaysiz da degisir
        Evaluate();
    }

    private void Evaluate()
    {
        if (tracker == null || Ctx == null) return;
        bool oneLeft;
        EdgeFx.BestProgress(tracker, Time.time, out oneLeft);
        if (edge.Observe(oneLeft)) EdgeFx.Cue(Ctx.Player, 14, 0.16f, 1);
    }
}

/// <summary>C13 Kusurlu Beste: savasta bozulan kalip (en az 2 nota) sonraki Es penceresini kisa sure genisletir.</summary>
public sealed class EdgeFlawedScorePerk : PerkBehaviour
{
    private readonly PatternBreakWatch watch = new PatternBreakWatch { minNotes = PerkRegistry.C13MinNotes, cooldown = PerkRegistry.C13Cooldown };
    private ComboPatternTracker tracker;
    private float nextPoll;

    protected override void OnEnable()
    {
        tracker = EdgeFx.Tracker(Ctx);
        if (tracker != null) tracker.OnAccent += HandleAccent;
    }

    protected override void OnDisable()
    {
        if (tracker != null) tracker.OnAccent -= HandleAccent;
        tracker = null;
    }

    private void HandleAccent(ComboPattern p) { watch.OnAccent(); }

    public override void Tick(float now, float dt)
    {
        if (tracker == null || now < nextPoll) return;
        nextPoll = now + 0.05f;
        bool oneLeft;
        int progress = EdgeFx.BestProgress(tracker, Time.time, out oneLeft);
        // Savas disi bos savuruslar sarj vermez.
        if (EdgeFx.LiveEnemies() == 0) { watch.OnAccent(); return; }
        if (watch.Observe(progress, now))
            PerkHooks.Stats.AddTimed(PerkStat.RestWindowMult, PerkRegistry.C13RestWindow, now + PerkRegistry.C13Seconds, PerkId);
    }

    public override void OnRoomStarted() { watch.Reset(); }
}

/// <summary>C20 Sessiz Atim: bilincli Es penceresi acilinca yakindaki hazirlanan saldirilar kisa parlar (yalniz okunurluk).</summary>
public sealed class EdgeSilentBeatPerk : PerkBehaviour
{
    private ComboPatternTracker tracker;
    private float readyAt;

    protected override void OnEnable()
    {
        tracker = EdgeFx.Tracker(Ctx);
        if (tracker != null) tracker.OnRestWindowOpened += HandleRest;
    }

    protected override void OnDisable()
    {
        if (tracker != null) tracker.OnRestWindowOpened -= HandleRest;
        tracker = null;
    }

    private void HandleRest()
    {
        if (Ctx == null || Ctx.Player == null) return;
        float now = Ctx.Now;
        if (now < readyAt) return;
        Vector2 p = Ctx.Player.transform.position;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        bool any = false;
        float r2 = PerkRegistry.C20Radius * PerkRegistry.C20Radius;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e.IsDying || e.CurrentThreatId == 0) continue;
            ThreatRecord r = CombatCore.Threats.Get(e.CurrentThreatId);
            if (r == null || !r.IsOpen) continue;
            if (((Vector2)e.transform.position - p).sqrMagnitude > r2) continue;
            EdgeFx.Mark(e, TempoUITheme.Cyan, PerkRegistry.C20Seconds);
            any = true;
        }
        if (any) readyAt = now + PerkRegistry.C20Cooldown;
    }
}

/// <summary>C21 Son Atim: odanin son dusmaninin olumune denk gelen iyilestirme jetonu daha etkili (oda basina bir kez).</summary>
public sealed class EdgeClosingBeatPerk : PerkBehaviour
{
    private readonly ClosingBeat rule = new ClosingBeat { window = PerkRegistry.C21Window };

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary || Ctx == null || Ctx.Combat == null) return;
        float bonusBase = 0f;
        if (fact.kind == CombatFactKind.HeartTriggered)
        {
            PulseTokenId token = (PulseTokenId)Mathf.RoundToInt(fact.magnitude);
            if (token != PulseTokenId.Nefes && token != PulseTokenId.Aclik) return;
            PulseTokenDefinition d = PulseTokenLibrarySO.Get(token);
            bonusBase = rule.OnHealToken(d != null ? d.Value(false) : 0f, fact.time);
        }
        else if (fact.kind == CombatFactKind.Kill && EdgeFx.Real(fact))
        {
            if (EdgeFx.LiveEnemies(fact.subject as EnemyBase) > 0) return;
            bonusBase = rule.OnFinalKill(fact.time);
        }
        if (bonusBase > 0f) Ctx.Combat.Heal(Mathf.Min(PerkRegistry.C21HealCap, bonusBase * PerkRegistry.C21HealBonus));
    }

    public override void OnRoomStarted() { rule.ResetRoom(); }
}

/// <summary>
/// C27 Temiz Kapanis: normal zincirin son adimiyla oldurme o saldirinin kalan toparlanmasini kisaltir (alt sinir korunur).
/// Boss/mini boss: kapanis vurusuyla gard ya da denge kirmak (bekleme suresiyle).
/// </summary>
public sealed class EdgeCleanFinishPerk : PerkBehaviour
{
    private readonly RepeatLimiter limiter = new RepeatLimiter();

    public override void OnFact(CombatFact fact)
    {
        if (!EdgeFx.Real(fact) || Ctx == null || Ctx.Combat == null) return;
        if (fact.rootId == 0 || fact.rootId != Ctx.Combat.CurrentAttackRoot || !Ctx.Combat.CurrentAttackIsChainFinisher) return;
        bool kill = fact.kind == CombatFactKind.Kill;
        bool bossBreak = (fact.kind == CombatFactKind.GuardBroken || fact.kind == CombatFactKind.BalanceBroken) && EdgeFx.IsBossQuality(fact.quality);
        if (!kill && !bossBreak) return;
        if (bossBreak && !limiter.TryInterval(2, PerkRegistry.C27BossCooldown, fact.time)) return;
        if (!CombatCore.Facts.TryConsume(fact.rootId, "edgeC27")) return;
        CombatCore.Actions.ShortenRecovery(ActionKind.Attack, PerkRegistry.C27RecoveryCut, CombatCore.Now);
    }

    public override void OnRoomStarted() { limiter.Reset(); }
}

/// <summary>
/// C28 Karsi Ritim: basarili yakin dovus Parry'si (yakinda baska darbe yoksa) pencereyi hemen kapatir ve Dash'e farkli tur
/// gecisini erkene ceker; Kanli Kabul'de gecis kaymasi. Bekleme suresine dokunmaz (iade yok); Parry basina bir kez.
/// </summary>
public sealed class EdgeCounterRhythmPerk : PerkBehaviour
{
    private bool pending;

    public override void OnParryResolved(ParryEventData data)
    {
        if (data.isRanged || Ctx == null) return;
        pending = true; // ParrySystem cozum icindeyken pencere kapatilmaz: sonraki karede
    }

    public override void OnFact(CombatFact fact)
    {
        if (fact.kind == CombatFactKind.BloodAccept && EdgeFx.Real(fact))
            CombatCore.Actions.ShiftWindows(ActionKind.BloodAccept, 0f, PerkRegistry.C28ParryShift);
    }

    public override void Tick(float now, float dt)
    {
        if (!pending || Ctx == null) return;
        pending = false;
        if (Ctx.Parry == null || CombatCore.Threats.AnyOpen(now, PerkRegistry.C28ThreatClear)) return;
        if (Ctx.Parry.TryCloseWindowAfterSuccess())
            CombatCore.Actions.ShiftWindows(ActionKind.Parry, 0f, PerkRegistry.C28ParryShift);
    }

    protected override void OnDisable() { pending = false; }
}

/// <summary>C29 Sessiz Baslangic: savas disindan (2.5 sn etkinlik yok ya da oda girisi) ilk saldirinin hazirligi kisalir.</summary>
public sealed class EdgeQuietStartPerk : PerkBehaviour
{
    private readonly QuietStart rule = new QuietStart { quietSeconds = PerkRegistry.C29QuietSeconds };

    public override void ModifyAttack(ref PerkAttackInfo info)
    {
        if (Ctx == null) return;
        if (rule.TryConsume(Ctx.Now)) info.windupMult *= PerkRegistry.C29Windup; // alt sinir ActionSpec.Scaled'da
    }

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary) return;
        switch (fact.kind)
        {
            case CombatFactKind.HitLanded:
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
                rule.Activity(fact.time);
                break;
            default:
                if (CombatFact.IsDefenseSuccess(fact.kind)) rule.Activity(fact.time);
                break;
        }
    }

    public override void OnRoomStarted() { rule.ResetRoom(); }
}
