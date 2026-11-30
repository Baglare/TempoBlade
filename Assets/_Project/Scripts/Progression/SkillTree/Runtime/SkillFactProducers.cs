using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// XP defterinin bekledigi ama dogal bir ureticisi olmayan olgular (belge 4.2): PeakHeld, VariedActionChain, OpeningUsed.
/// HardPatternCompleted ve PatternCompleted PlayerCombat'ta, vurgu gercek bir hedefe indiginde yayimlanir.
/// Hepsi birincil basari olgusudur ama gercek tehdide baglanir (kalite None ise yayimlanmaz: XP x0 zaten).
/// Sinirlar (aralik, aciklik basina bir kez) PerkRules'taki saf siniflardadir. SkillTreeManager kurar ve her kare Tick eder.
/// </summary>
public sealed class SkillFactProducers
{
    /// <summary>Aktif savas: son basarili birincil eylemden bu kadar sn icinde.</summary>
    public float activeCombatSeconds = 3f;
    /// <summary>Konumsal aciklik: Dash bittikten bu kadar sn icinde dusmanin arkasindan isabet.</summary>
    public float positionalSeconds = 0.8f;
    /// <summary>Arka yari-uzay esigi: dusmanin bakis yonu ile oyuncuya yonun ic carpimi bundan kucukse arka.</summary>
    public float behindDot = -0.25f;

    private readonly PeakHoldTracker peak = new PeakHoldTracker();
    private readonly VariedChainTracker varied = new VariedChainTracker();
    private readonly OpeningTracker opening = new OpeningTracker();
    // Ikinci dalga: kacis sonrasi ve Kanli Kabul sonrasi karsilik (tehdit basina bir), Dash sonrasi tuzak cezasi.
    private readonly CounterWindowTracker dodgeCounter = new CounterWindowTracker { window = 1.2f };
    private readonly CounterWindowTracker bloodCounter = new CounterWindowTracker { window = 1.2f };
    // V3 (P2, tasarim 4.4) manuel Riposte: basarili Parry o dusman icin pencere acar; oyuncunun kendi saldirisinin o dusmana
    // ilk gercek isabeti Riposte olgusudur (tehdit basina bir). Otomatik karsi vurus yoktur.
    private readonly CounterWindowTracker parryCounter = new CounterWindowTracker { window = 1f };
    private static readonly HazardDashTracker hazard = new HazardDashTracker { window = 1.0f };
    private float lastActive = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { hazard.Reset(0); }

    /// <summary>
    /// Oyuncu bir tuzaga yakalandi (TrapArea patlamasi onu tuttu; inceleme 5, madde 13). Dash ile iliski BU anda karar verilir:
    /// Dash suruyorsa ya da kisa sure once bittiyse TrapCaught (Dash -3), tuzak temasi basina bir kez. Sonraki zehir vuruslari
    /// ve sonradan yapilan Dash'ler ceza uretmez.
    /// </summary>
    public static void NotifyTrapCaught(int trapId, float amount)
    {
        PerkContext ctx = PerkHooks.Context;
        float now = CombatCore.Now;
        if (!hazard.OnTrapCaught(trapId, now, amount, ctx.DashSerial, ctx.Dashing, ctx.LastDashEnd)) return;
        CombatCore.Publish(CombatFactKind.TrapCaught, CombatCore.Facts.NewRoot(), amount);
    }
    private bool listening;

    public void Enable()
    {
        if (listening) return;
        listening = true;
        CombatCore.AddFactListener(HandleFact);
    }

    public void Disable()
    {
        if (!listening) return;
        listening = false;
        CombatCore.RemoveFactListener(HandleFact);
    }

    public void ResetEncounter()
    {
        peak.Reset();
        varied.Reset();
        opening.Reset();
        dodgeCounter.Reset();
        bloodCounter.Reset();
        parryCounter.Reset();
        hazard.Reset(PerkHooks.Context.DashSerial);
        lastActive = float.NegativeInfinity;
    }

    public void Tick(float now)
    {
        TempoManager tm = TempoManager.Instance;
        bool atPeak = tm != null && tm.CurrentTier == TempoManager.TempoTier.T3;
        bool active = now - lastActive <= activeCombatSeconds;
        if (!peak.Update(atPeak, active, now)) return;

        EnemyBase strongest = StrongestLiveEnemy();
        ThreatQuality q = ThreatBridge.QualityOf(strongest);
        if (q == ThreatQuality.None) return;
        CombatCore.Publish(CombatFactKind.PeakHeld, CombatCore.Facts.NewRoot(), 3f, 0, ThreatBridge.EntityId(strongest), q, strongest);
    }

    /// <summary>Savasilan en guclu canli gercek dusman (kaliteye gore); yoksa null. Hedefsiz olgularin XP kokeni.</summary>
    public static EnemyBase StrongestLiveEnemy()
    {
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        EnemyBase best = null;
        if (enemies == null) return null;
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyBase e = enemies[i];
            if (e == null || e.IsDying) continue;
            if (best == null || (int)ThreatBridge.QualityOf(e) > (int)ThreatBridge.QualityOf(best)) best = e;
        }
        return best;
    }

    private void HandleFact(CombatFact fact)
    {
        if (!fact.IsPrimary) return;
        CombatFactKind k = fact.kind;

        if (VariedChainTracker.Breaks(k))
        {
            varied.Break();
            return;
        }

        ActionFamily family = VariedChainTracker.FamilyOf(k);
        bool real = fact.quality != ThreatQuality.None;
        if (family != ActionFamily.None && real)
        {
            lastActive = fact.time;
            if (varied.Push(family, fact.time))
                CombatCore.Publish(CombatFactKind.VariedActionChain, fact.rootId, varied.required, fact.threatId, fact.enemyId, fact.quality, fact.subject);
        }
        else if ((k == CombatFactKind.GuardBroken || k == CombatFactKind.BalanceBroken || k == CombatFactKind.Kill) && real)
        {
            lastActive = fact.time;
        }

        if ((k == CombatFactKind.Dodge || k == CombatFactKind.LastMomentDodge) && real && fact.threatId != 0)
        {
            dodgeCounter.Open(fact.enemyId, fact.threatId, fact.rootId, fact.time);
            // Tehlikeli alan saldirisindan kacinma: ayni kokte ek nitelik (Dash agacinda en yuksek odul gecer).
            ThreatRecord r = CombatCore.Threats.Get(fact.threatId);
            if (r != null && Wave2XpRules.IsAreaDodge(r.info.weight, r.info.isProjectile)
                && CombatCore.Facts.TryConsume(fact.rootId, "areaDodge"))
                CombatCore.Publish(CombatFactKind.AreaDodge, fact.rootId, 0f, fact.threatId, fact.enemyId, fact.quality, fact.subject);
            return;
        }
        if (k == CombatFactKind.BloodAccept && real && fact.threatId != 0)
        {
            bloodCounter.Open(fact.enemyId, fact.threatId, fact.rootId, fact.time);
            return;
        }

        // Manuel Riposte penceresi (yalniz yakin dovus Parry'si; mermi saptirmanin karsiligi yansiyan isabettir).
        if ((k == CombatFactKind.Parry || k == CombatFactKind.PerfectParry) && real && fact.threatId != 0)
        {
            ThreatRecord pr = CombatCore.Threats.Get(fact.threatId);
            if (pr == null || !pr.info.isProjectile)
            {
                parryCounter.window = Mathf.Max(0.05f, CombatCore.Rules.action.riposteWindowSeconds);
                parryCounter.Open(fact.enemyId, fact.threatId, fact.rootId, fact.time);
            }
        }

        if (OpeningTracker.Opens(k) && real)
        {
            opening.Open(fact.enemyId, fact.rootId, fact.time);
            return;
        }

        if (k == CombatFactKind.HitLanded && real && fact.magnitude > 0f)
        {
            bool used = opening.TryUse(fact.enemyId, fact.rootId, fact.time) || IsPositionalOpening(fact);
            if (used && CombatCore.Facts.TryConsume(fact.rootId, "opening"))
                CombatCore.Publish(CombatFactKind.OpeningUsed, fact.rootId, fact.magnitude, 0, fact.enemyId, fact.quality, fact.subject);

            // Karsi saldirilar yalniz oyuncunun kendi saldirisiyla (infaz/jeton/ikincil degil).
            PlayerCombat pc = PerkHooks.Context.Combat;
            if (pc != null && fact.rootId != 0 && fact.rootId == pc.CurrentAttackRoot)
            {
                int dodged = dodgeCounter.TryUse(fact.enemyId, fact.rootId, fact.time);
                if (dodged != 0 && CombatCore.Facts.TryConsume(fact.rootId, "dodgeCounter"))
                    CombatCore.Publish(CombatFactKind.DodgeCounterHit, fact.rootId, fact.magnitude, dodged, fact.enemyId, fact.quality, fact.subject);
                int accepted = bloodCounter.TryUse(fact.enemyId, fact.rootId, fact.time);
                if (accepted != 0 && CombatCore.Facts.TryConsume(fact.rootId, "bloodCounter"))
                    CombatCore.Publish(CombatFactKind.BloodCounterHit, fact.rootId, fact.magnitude, accepted, fact.enemyId, fact.quality, fact.subject);
                int parried = parryCounter.TryUse(fact.enemyId, fact.rootId, fact.time);
                if (parried != 0 && CombatCore.Facts.TryConsume(fact.rootId, "riposte"))
                {
                    ThreatRecord pr = CombatCore.Threats.Get(parried);
                    CombatCore.Publish(CombatFactKind.Riposte, fact.rootId, fact.magnitude, parried, fact.enemyId, fact.quality, fact.subject);
                    if (pc.TryGetComponent<HeroFormController>(out var form))
                        form.NotifyManualRiposte(pr != null && pr.outcome == ThreatOutcome.PerfectParried);
                }
            }
        }
    }

    /// <summary>Dash ile acilan aci: Dash yakin zamanda bitti ve oyuncu dusmanin arkasinda.</summary>
    private bool IsPositionalOpening(CombatFact fact)
    {
        PerkContext ctx = PerkHooks.Context;
        if (ctx.Player == null) return false;
        if (!ctx.Dashing && CombatCore.Now - ctx.LastDashEnd > positionalSeconds) return false;
        EnemyBase enemy = fact.subject as EnemyBase;
        if (enemy == null) return false;
        Vector2 facing = enemy.FacingDirection;
        if (facing.sqrMagnitude < 0.0001f) return false;
        Vector2 toPlayer = (Vector2)ctx.Player.transform.position - (Vector2)enemy.transform.position;
        if (toPlayer.sqrMagnitude < 0.0001f) return false;
        return Vector2.Dot(facing.normalized, toPlayer.normalized) < behindDot;
    }
}
