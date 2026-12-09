using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Son Cinlama kiti ("son_cinlama", katana): hassas zamanlama ve kusursuz karsilik.
/// Kusursuz An (Nadir) / Geciken Cinlama (Destansi) / Yemin + Tek Cizgi (Efsanevi) / Zamanin Disinda (Mitik).
/// Tetikler yalniz birincil savunma olgularindan (Perfect Parry, kazanilan Clash; Aclikta sıradan Parry) ve gercek
/// isabetten. Etkiler tek hedefe ya da dar cizgiye: koni / daire alan etkisi yok. Kurallar: SonCinlamaKitRules.
/// </summary>
public sealed class SonCinlamaKit : WeaponKitBehaviour
{
    private readonly SonCinlamaKitRules rules = new SonCinlamaKitRules();
    private readonly List<EnemyBase> lineBuffer = new List<EnemyBase>();
    private int lastCounterAttackId = int.MinValue;
    private bool shownMythic;

    public override string KitId => WeaponKitCatalog.SonCinlama;

    // ───────────── test okumalari (Play Mode denetimi; oynanis bunlari okumaz) ─────────────
    public SonCinlamaKitRules RulesState => rules;
    public int CounterCount { get; private set; }
    public float LastCounterDamage { get; private set; }
    public float LastCounterStability { get; private set; }
    public int EchoCount { get; private set; }
    public float LastEchoDamage { get; private set; }
    public int LineCount { get; private set; }
    public int LastLineVictims { get; private set; }
    public float LastLineMarkedDamage { get; private set; }
    public float LastLinePlainDamage { get; private set; }
    public int CancelledCount { get; private set; }

    /// <summary>Test: gercek isabet yolunu verilen saldiri kokuyle calistirir (HandleAttackHit ile ayni kod).</summary>
    public void TestHit(PlayerAttackHitFeedbackData d, long rootId) { ProcessHit(d, rootId); }

    protected override void OnInitialized()
    {
        Configure();
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) rules.Reset();
        Configure();
        RefreshStatus();
    }

    private void Configure()
    {
        rules.markCap = Mathf.Max(1, Mathf.RoundToInt(P("akort_mark_cap")));
        rules.mythicGap = P("mythic_gap");
        rules.mythicChain = Mathf.Max(1, Mathf.RoundToInt(P("mythic_chain")));
        rules.chainCap = Mathf.Max(rules.mythicChain, Mathf.RoundToInt(P("mythic_chain_cap")));
        rules.mythicLayer = layers.mythic;
    }

    private static int IdOf(EnemyBase e) => e != null ? ThreatBridge.EntityId(e) : 0;

    // ================================================================ olgular: cinlatma, zincir kirilmasi
    public override void HandleFact(CombatFact fact)
    {
        if (!layers.akort) return;
        CombatFactKind k = fact.kind;
        if (k == CombatFactKind.DamageTaken || k == CombatFactKind.HeavyDamageTaken || CombatFact.IsDefenseFailure(k))
        {
            if (rules.Chain > 0) { rules.BreakChain(); RefreshStatus(); }
            return;
        }

        bool perfect = k == CombatFactKind.PerfectParry || k == CombatFactKind.ClashWon || k == CombatFactKind.ClashOverwhelm;
        bool plainParry = k == CombatFactKind.Parry && rules.MythicActiveAt(Time.time);
        bool pattern = k == CombatFactKind.PatternCompleted && OathIs(SonCinlamaKitDef.OathCadence);
        if (!perfect && !plainParry && !pattern) return;

        EnemyBase e = fact.subject as EnemyBase;
        if (e == null || e.IsDying) return;
        if (!Once(fact.rootId, "mark")) return;

        float duration;
        if (pattern) duration = P("oath_cadence_window");
        else duration = P("akort_window") * (OathIs(SonCinlamaKitDef.OathParry) ? P("oath_parry_window_mult") : 1f);
        int hits = OathIs(SonCinlamaKitDef.OathOverdrive) && TierIndex >= P("oath_overdrive_tier")
            ? Mathf.Max(1, Mathf.RoundToInt(P("oath_overdrive_hits"))) : 1;
        rules.MarkEnemy(IdOf(e), fact.rootId, Time.time, duration, hits);

        // Cinlama halkasi: hedefin cevresinde kisa bir daire (gorsel; oynanis okumaz).
        KitArcFlash.Spawn(fxRoot, e.transform.position, Vector2.up, 0.55f, 359f, KitFx.Cyan, 0.3f, 0.8f);
        KitFx.PlayNote(pattern ? 17 : 24, 0.25f);
        RefreshStatus();
    }

    // ================================================================ isabet: karsilik
    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        ProcessHit(d, combat != null ? combat.CurrentAttackRoot : 0);
    }

    private void ProcessHit(PlayerAttackHitFeedbackData d, long rootId)
    {
        if (!layers.akort || d.enemy == null || d.healthDamage <= 0f) return;
        if (d.attackId == lastCounterAttackId) return; // bir saldiri en cok bir karsilik
        float now = Time.time;
        int id = IdOf(d.enemy);
        if (!rules.CanCounter(id, rootId, now)) return; // once uygunluk: kendi kokunun isareti kok hakkini harcamaz
        if (!Once(rootId, "counter")) return;
        bool mythicBefore = rules.MythicActiveAt(now);
        if (!rules.TryCounter(id, rootId, now)) return;
        lastCounterAttackId = d.attackId;

        float share = P("akort_bonus") + (mythicBefore ? P("mythic_bonus") : 0f);
        float damage = d.healthDamage * share;
        float stability = OathIs(SonCinlamaKitDef.OathParry) ? d.healthDamage * P("oath_parry_stability") : 0f;
        EnemyBase target = d.enemy;
        Hurt(target, damage, stability);
        CounterCount++;
        LastCounterDamage = damage;
        LastCounterStability = stability;
        Vector2 tp = target.transform.position;
        Vector2 toTarget = tp - PlayerPos;
        KitArcFlash.Spawn(fxRoot, PlayerPos, toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Aim, toTarget.magnitude + 0.4f, 2f,
            KitFx.Cyan, 0.2f, 0.9f);
        KitFx.PlayNote(12 + Mathf.Min(rules.Chain, 4) * 3, 0.3f);

        // Ses: Geciken Cinlama (T2+): ayni hedefte gecikmeli ikinci kesik; hasar alinirsa soner.
        if (layers.ses && TierIndex >= P("ses_min_tier"))
        {
            float echo = d.healthDamage * P("ses_echo");
            Schedule(P("ses_delay"), () =>
            {
                if (target == null || target.IsDying || !Hurt(target, echo)) return;
                EchoCount++;
                LastEchoDamage = echo;
                KitArcFlash.Spawn(fxRoot, (Vector2)target.transform.position + new Vector2(-0.6f, 0.6f), new Vector2(1f, -1f).normalized,
                    1.7f, 2f, KitFx.Violet, 0.22f, 0.9f);
                KitFx.PlayNote(24, 0.25f);
            }, false, true);
        }
        RefreshStatus();
    }

    // ================================================================ aktif: Tek Cizgi
    public override bool TryActivateAbility(float now)
    {
        if (!PlayerAlive) return false;
        Vector2 origin = PlayerPos;
        Vector2 dir = Aim;
        float length = P("ability_length");
        if (InLine(origin, dir, length, P("ability_half_width")).Count == 0)
        {
            Say("Çizgide düşman yok", KitFx.Cyan);
            return false; // bekleme baslamaz
        }
        // Hazirlik: nisan yonu kilitlenir; Dash ya da hasar kesigi dusurur (bekleme yine isler: taahhut).
        KitArcFlash.Spawn(fxRoot, origin, dir, length, 2f, KitFx.WithA(KitFx.Cyan, 0.5f), Mathf.Max(0.05f, P("ability_windup")), 0.5f);
        Schedule(P("ability_windup"), () => FireLine(dir), true, true);
        return true;
    }

    private void FireLine(Vector2 dir)
    {
        Vector2 origin = PlayerPos;
        float length = P("ability_length");
        lineBuffer.Clear();
        lineBuffer.AddRange(InLine(origin, dir, length, P("ability_half_width")));
        lineBuffer.Sort((a, b) => ((Vector2)a.transform.position - origin).sqrMagnitude
            .CompareTo(((Vector2)b.transform.position - origin).sqrMagnitude));
        int max = Mathf.Max(1, Mathf.RoundToInt(P("ability_max_targets")));
        float baseDamage = BaseHit * P("ability_damage");
        float now = Time.time;
        int hit = 0;
        for (int i = 0; i < lineBuffer.Count && hit < max; i++)
        {
            EnemyBase e = lineBuffer[i];
            bool marked = rules.IsMarked(IdOf(e), now);
            float damage = baseDamage * (marked ? P("ability_marked_mult") : 1f);
            if (!Hurt(e, damage)) continue;
            hit++;
            if (marked) LastLineMarkedDamage = damage;
            else LastLinePlainDamage = damage;
        }
        LineCount++;
        LastLineVictims = hit;
        KitArcFlash.Spawn(fxRoot, origin, dir, length, 2f, KitFx.Violet, 0.25f, 1f);
        Say("TEK ÇİZGİ", KitFx.Violet);
        KitFx.PlayNote(26, 0.35f);
    }

    protected override void OnPendingCancelled()
    {
        CancelledCount++;
        Say("Çınlama söndü", KitFx.Cyan);
    }

    // ================================================================ yasam dongusu
    public override void Tick(float now)
    {
        if (rules.Tick(now)) RefreshStatus();
    }

    private void RefreshStatus()
    {
        string s = string.Empty;
        if (layers.akort)
        {
            s = rules.Chain > 0 ? "Çınlama ×" + rules.Chain : "Çınlama";
            if (rules.MythicActive) s += " · Zamanın Dışında";
        }
        SetStatus(s);

        bool mythic = rules.MythicActive;
        if (mythic == shownMythic) return;
        shownMythic = mythic;
        if (PlayerObject != null) Say(mythic ? "ZAMANIN DIŞINDA" : "AN KAPANDI", mythic ? KitFx.Violet : KitFx.Cyan, 1.9f);
    }

    public override void Dispose()
    {
        rules.Reset();
        lineBuffer.Clear();
        lastCounterAttackId = int.MinValue;
        shownMythic = false;
    }
}
