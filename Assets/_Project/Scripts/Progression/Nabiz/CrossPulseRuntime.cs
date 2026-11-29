using System;
using UnityEngine;

/// <summary>
/// Capraz Nabiz calisma katmani (belge 5.3). PulseRingController her DOGAL kalp tetiklemesinden (jeton atesledi, ikincil
/// yol degil) sonra bildirir; kural CrossPulseTracker'da. Etkiler ikincildir: olgu, XP, Tempo kazanci ya da kalp adimi
/// uretmez (denge darbesi TakeSecondaryDamage ile gider, iyilesme oda butcesinden). Ikinci kalp diger form agacini acmaz;
/// burada agac ya da perk sorgusu yok, Rezonans (C16/C18) yalniz pencere ve gucu biraz arttirir.
/// </summary>
public static class CrossPulseRuntime
{
    public const float SarsintiBalance01 = 0.05f;
    public const float SarsintiBossBalance01 = 0.025f;
    public const float KabukReduction = 0.08f;
    public const float KabukSeconds = 3f;
    public const float SukunetSeconds = 1.5f;
    public const float KanBagiHeal01 = 0.025f;

    private static readonly CrossPulseTracker tracker = new CrossPulseTracker();
    private static EnemyBase lastDemonTarget;

    /// <summary>Capraz Nabiz dogdu (HUD ipucu icin; oynanis buna bagli degil).</summary>
    public static event Action<CrossPulseEffect> OnCrossPulse;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        tracker.Reset();
        lastDemonTarget = null;
        OnCrossPulse = null;
    }

    public static void ResetRoom()
    {
        tracker.Reset();
        lastDemonTarget = null;
    }

    private static bool BothHeartsActive()
    {
        return PulseRingRules.GetStatus(PulseHeart.Demon) == PulseHeartStatus.Active
            && PulseRingRules.GetStatus(PulseHeart.Human) == PulseHeartStatus.Active;
    }

    private static bool Resonance()
    {
        return PerkHooks.IsActive("C16") || PerkHooks.IsActive("C18");
    }

    /// <summary>Dogal kalp tetiklemesi (jeton atesledi). rootId: tetikleyen olayin koku; target: Iblis'te isabet alan dusman.</summary>
    public static void OnHeartFired(GameObject player, PulseHeart heart, PulseTokenId token, long rootId, EnemyBase target)
    {
        float now = CombatCore.Now;
        if (heart == PulseHeart.Demon && target != null) lastDemonTarget = target;
        float power;
        CrossPulseEffect e = tracker.OnFire(heart == PulseHeart.Human, (int)token, rootId, now, BothHeartsActive(), Resonance(), out power);
        if (e == CrossPulseEffect.None) return;
        Apply(player, e, power, rootId, now);
    }

    private static void Apply(GameObject player, CrossPulseEffect e, float power, long rootId, float now)
    {
        PerkContext ctx = PerkHooks.Context;
        switch (e)
        {
            case CrossPulseEffect.Sarsinti:
            {
                EnemyBase t = lastDemonTarget;
                if (t == null || t.IsDying) t = SkillFactProducers.StrongestLiveEnemy();
                if (t == null) return;
                bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(t));
                GuardUtil.SecondaryBalance(t, (boss ? SarsintiBossBalance01 : SarsintiBalance01) * power, player);
                GuardMarker.Flash(t.transform.position, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.8f), 0.35f, 0.7f);
                break;
            }
            case CrossPulseEffect.Kabuk:
                PerkHooks.Stats.AddTimed(PerkStat.IncomingDamageMult, 1f - KabukReduction * power, now + KabukSeconds, "cross.kabuk");
                break;
            case CrossPulseEffect.Sukunet:
                if (TempoManager.Instance != null) TempoManager.Instance.FreezeDecay(SukunetSeconds * power);
                break;
            case CrossPulseEffect.KanBagi:
                if (!GuardHeal.TryHeal(ctx, 0, KanBagiHeal01 * power, null)) return;
                break;
        }
        if (player != null)
            GuardUtil.Popup(player.transform.position, "ÇAPRAZ NABIZ · " + CrossPulseRules.NameOf(e).ToUpperInvariant(), TempoUITheme.VioletSoft, 5f);
        OnCrossPulse?.Invoke(e);
    }
}
