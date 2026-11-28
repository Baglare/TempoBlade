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
    private float lastActive = float.NegativeInfinity;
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
