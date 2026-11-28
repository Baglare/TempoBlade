using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Yetim Celik kiti ("sword_rhythm"): oyuncunun kendi ritmine akort olan kilic.
/// Akort (Nadir) / Ses (Destansi) / Yemin + Kanon (Efsanevi) / Bitmeyen Olcu (Mitik). Butun ek hasar ikincil hasardir.
/// </summary>
public sealed class SwordRhythmKit : WeaponKitBehaviour
{
    private static readonly int[] Degrees = { 0, 3, 5, 7, 10 };

    private readonly RhythmTracker rhythm = new RhythmTracker();
    private readonly List<EnemyBase> enemyBuffer = new List<EnemyBase>();

    private int lastAttackId = -1;
    private bool lastAttackTuned;
    private bool mythicActive;
    private KanonSession kanon;
    private bool kanonShownArmed;

    public override string KitId => WeaponKitDefaults.SwordKitId;
    public override string AbilityName => "Kanon";
    public override float DefaultAbilityCooldown => WeaponKitDefaults.SwordAbilityCooldown;

    private AudioSource Audio => host != null ? host.KitAudio : null;

    private float Tolerance
    {
        get
        {
            float tol = P("akort_tolerance", 0.18f);
            if (layers.ses && TierIndex >= 3) tol *= P("ses_t3_tolerance_mult", 2f);
            return tol;
        }
    }

    protected override void OnInitialized()
    {
        rhythm.MinInterval = P("akort_min_interval", 0.25f);
        rhythm.MaxInterval = P("akort_max_interval", 1.6f);
        EnsureKanon();
        RefreshStatus();
    }

    private void EnsureKanon()
    {
        if (!layers.ability)
        {
            if (kanon != null) { kanon.Dispose(); kanon = null; }
            return;
        }
        if (kanon == null)
        {
            kanon = new KanonSession(combat, fxRoot, Audio, P("ability_replay_delay", 1.5f), P("ability_replay_damage", 0.6f),
                Mathf.RoundToInt(P("ability_record_attacks", 3f)), P("ability_record_window", 5f));
        }
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        EnsureKanon();
        if (!layers.akort) rhythm.Reset();
        UpdateMythic();
        RefreshStatus();
    }

    public override void HandleAttackStarted(PlayerAttackFeedbackData d)
    {
        if (kanon != null) kanon.RecordAttackStarted(d, Time.time);
    }

    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        if (kanon != null) kanon.RecordHit(d);
        if (!layers.akort || d.enemy == null) return;

        float now = Time.time;
        bool first = d.attackId != lastAttackId;
        if (first)
        {
            // Saldirinin ilk isabeti: ritim buradan olculur (ayni saldirinin sonraki vuruslari ve MultiHit tikleri sayilmaz).
            lastAttackId = d.attackId;
            RhythmTracker.LandResult r = rhythm.RegisterLanded(now, Tolerance);
            lastAttackTuned = r.inTune;
            if (r.inTune) OnTuned(d, r);
            UpdateMythic();
            RefreshStatus();
        }

        if (lastAttackTuned && d.attackId == lastAttackId)
        {
            // Akortlu saldirinin her vurusu ek denge hasari alir.
            float bonus = d.healthDamage * P("akort_stability_bonus", 0.6f);
            if (bonus > 0f) d.enemy.TakeSecondaryDamage(0f, bonus, PlayerObject);
        }
    }

    private void OnTuned(PlayerAttackHitFeedbackData d, RhythmTracker.LandResult r)
    {
        int chain = r.chain;
        if (TempoManager.Instance != null)
        {
            TempoManager.Instance.AddTempo(P("akort_tempo", 3f));
            if (layers.ses && TierIndex >= 3) TempoManager.Instance.FreezeDecay(P("ses_t3_freeze", 1f));
        }

        // Zincir basamagi basina yukselen nota (HitMelody ile ayni gam).
        int idx = Mathf.Min(chain - 1, 9);
        KitFx.PlayNote(Audio, 12 + Degrees[idx % Degrees.Length] + 12 * (idx / Degrees.Length), 0.3f);
        if (chain >= 2)
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "AKORT ×" + chain, KitFx.Cyan, 5.5f);

        if (layers.ses && TierIndex >= P("ses_min_tier", 2f)) SendWave(d);

        if (layers.yemin && layers.oathId == WeaponKitDefaults.SwordOathCadence)
        {
            int step = Mathf.Max(1, Mathf.RoundToInt(P("oath_cadence_step", 4f)));
            if (chain % step == 0 && tracker != null && tracker.LastAccentPattern != null)
            {
                tracker.QueueForcedAccent(tracker.LastAccentPattern);
                KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.9f, "NAKARAT", KitFx.Violet, 6f);
            }
        }
    }

    private void SendWave(PlayerAttackHitFeedbackData d)
    {
        Vector2 aim = combat.CurrentAimDirection;
        if (aim.sqrMagnitude < 0.0001f) aim = Vector2.right;
        aim.Normalize();
        Vector2 pos = PlayerPos;
        float range = P("ses_wave_range", 2.2f);
        float arc = P("ses_wave_arc", 120f);
        float damage = d.healthDamage * P("ses_wave_damage", 0.35f);

        var o = new Vec2f(pos.x, pos.y);
        var dir = new Vec2f(aim.x, aim.y);
        KitFx.SnapshotEnemies(enemyBuffer);
        for (int i = 0; i < enemyBuffer.Count; i++)
        {
            EnemyBase en = enemyBuffer[i];
            if (en == null || en.IsDying) continue;
            Vector3 p = en.transform.position;
            if (!SeamGeometry.InCone(o, dir, new Vec2f(p.x, p.y), range, arc)) continue;
            en.TakeSecondaryDamage(damage, 0f, PlayerObject);
        }
        KitArcFlash.Spawn(fxRoot, pos, aim, range, arc, KitFx.Violet, 0.25f, 0.8f);
    }

    public override void HandleSwingFinished(PlayerSwingResult r)
    {
        if (!layers.akort || r.anyHit) return;
        if (rhythm.RegisterMiss())
        {
            UpdateMythic();
            RefreshStatus();
        }
    }

    public override void HandleParrySuccess(bool isRanged)
    {
        if (layers.yemin && layers.oathId == WeaponKitDefaults.SwordOathParry)
        {
            rhythm.ForceNextInTune(Time.time, P("oath_parry_window", 1.2f));
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "SÖZ KESMEM", KitFx.Cyan, 5.5f);
        }
    }

    public override void Tick(float now)
    {
        if (kanon != null)
        {
            kanon.Tick(now);
            if (kanon.IsArmed != kanonShownArmed)
            {
                kanonShownArmed = kanon.IsArmed;
                RefreshStatus();
            }
        }
        if (layers.akort && rhythm.Expire(now, Tolerance))
        {
            UpdateMythic();
            RefreshStatus();
        }
    }

    public override bool TryActivateAbility(float now)
    {
        if (kanon == null || kanon.IsArmed) return false;
        kanon.Arm(now);
        KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.6f, "KANON", KitFx.Cyan, 7f);
        KitFx.PlayNote(Audio, 7, 0.3f);
        RefreshStatus();
        return true;
    }

    /// <summary>Bitmeyen Olcu: zincir esikte ya da ustundeyken nota hafizasi vurgudan sonra korunur. Yalniz bu guc kapanir/acilir.</summary>
    private void UpdateMythic()
    {
        bool want = layers.mythic && rhythm.Chain >= Mathf.RoundToInt(P("mythic_chain", 6f));
        if (want == mythicActive) return;
        mythicActive = want;
        if (tracker != null) tracker.RetainNotesOnAccent = want;
        if (PlayerObject != null)
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.9f, want ? "BİTMEYEN ÖLÇÜ" : "ÖLÇÜ KAPANDI", want ? KitFx.Violet : KitFx.Cyan, 6f);
    }

    private void RefreshStatus()
    {
        string s = string.Empty;
        if (layers.akort) s = rhythm.Chain > 0 ? "Akort ×" + rhythm.Chain : "Akort";
        if (mythicActive) s += " · Bitmeyen Ölçü";
        if (kanon != null && kanon.IsArmed) s += " · Kanon kayıtta";
        SetStatus(s);
    }

    public override void Dispose()
    {
        if (mythicActive && tracker != null) tracker.RetainNotesOnAccent = false;
        mythicActive = false;
        if (kanon != null) { kanon.Dispose(); kanon = null; }
    }
}
