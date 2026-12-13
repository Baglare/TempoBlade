#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyun alani ustune gercek veriden cizim (salt okunur; normal oyunda da acilabilir, oynanisa etki etmez):
///  - oyuncu ve dusman Collider2D'leri (hasar alan govde),
///  - oyuncunun prosedurel savurus alani: ic yaricap PlayerCombat.sweepInnerRadius, dis yaricap silahin attackOffset+range
///    (WeaponUpgradeResolver ile cozulen istatistik; Olcu Vurgusu/perk erisim eki saldiri ANINDA eklenir, burada yok),
///    yay acisi PlayerCombat.GetAttackArcDegrees(),
///  - etkin bicaklar: BladeSweep.ActiveSweeps (oyuncu ve EnemyBladeSwing) onceki ve simdiki bicak parcasi,
///  - nisan: CurrentAimDirection ve saldiri kilidi suren yon (AttackAimDirection).
/// </summary>
public static class DevHitboxView
{
    public static bool Enabled;
    public static bool ShowPlayerColliders = true;
    public static bool ShowEnemyColliders = true;
    public static bool ShowAttackArea = true;
    public static bool ShowActiveBlades = true;
    public static bool ShowAim = true;
    public static bool ShowLabels = true;

    private static readonly List<Collider2D> cols = new List<Collider2D>(16);
    private static readonly Color PlayerBody = new Color(0.13f, 0.83f, 0.93f, 0.9f);
    private static readonly Color PlayerArc = new Color(0.545f, 0.361f, 0.965f, 0.85f);
    private static readonly Color EnemyBody = new Color(1f, 0.6f, 0.25f, 0.9f);
    private static readonly Color EnemyBlade = new Color(0.94f, 0.27f, 0.27f, 1f);
    private static readonly Color PlayerBlade = new Color(1f, 1f, 1f, 1f);
    private static readonly Color AimColor = new Color(0.45f, 0.9f, 0.55f, 0.9f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Enabled = false; }

    /// <summary>Eski uzmanlasma secimi (PlayerWeaponRuntime.CurrentSpecializationId ile ayni kural: yalniz legacyOathId doluysa).</summary>
    public static string SpecializationOf(WeaponSO w)
    {
        if (w == null || SaveManager.Instance == null || SaveManager.Instance.data == null) return string.Empty;
        string key = WeaponKeyResolver.KeyOf(w);
        if (string.IsNullOrWhiteSpace(WeaponProgressionService.GetLegacyOathId(key))) return string.Empty;
        return SaveManager.Instance.data.GetWeaponSpecializationChoice(key);
    }

    /// <summary>Oyuncunun kullandigi cozulmus silah istatistigi (PlayerWeaponRuntime.GetResolvedStats ile ayni girdiler).</summary>
    public static WeaponResolvedStats ResolvedStats(PlayerCombat pc)
    {
        return WeaponUpgradeResolver.Resolve(pc.currentWeapon, pc.CurrentWeaponLevel, SpecializationOf(pc.currentWeapon));
    }

    /// <summary>Kesin erisim: silahin cozulmus attackOffset+range (kalici seviye ve uzmanlikla).</summary>
    public static bool TryPlayerReach(PlayerCombat pc, out float inner, out float outer, out float arc)
    {
        inner = outer = arc = 0f;
        if (pc == null) return false;
        WeaponResolvedStats st = ResolvedStats(pc);
        inner = pc.sweepInnerRadius;
        outer = pc.currentWeapon != null ? st.attackOffset + st.range : 1f + pc.GetEffectiveRange();
        arc = pc.GetAttackArcDegrees();
        return true;
    }

    public static void Draw()
    {
        if (!Enabled) return;
        PlayerCombat pc = DevPlayer.Combat;
        if (pc != null)
        {
            Vector2 p = pc.transform.position;
            if (ShowPlayerColliders)
            {
                pc.GetComponentsInChildren(false, cols);
                foreach (Collider2D c in cols) DevDraw.Collider(c, PlayerBody);
            }
            if (ShowAttackArea && TryPlayerReach(pc, out float inner, out float outer, out float arc))
            {
                Vector2 dir = pc.AttackAimDirection.sqrMagnitude > 0.0001f ? pc.AttackAimDirection.normalized : DevPlayer.Aim;
                DevDraw.Arc(p, dir, arc, outer, PlayerArc);
                DevDraw.Circle(p, inner, new Color(PlayerArc.r, PlayerArc.g, PlayerArc.b, 0.4f), 20);
                if (ShowLabels) DevDraw.Label(p + dir * outer, "erişim " + outer.ToString("0.00") + " · yay " + arc.ToString("0") + "°", PlayerArc);
            }
            if (ShowAim)
            {
                DevDraw.Line(p, p + pc.CurrentAimDirection.normalized * 2.2f, AimColor);
                if (pc.IsAttackActionActive) DevDraw.Line(p, p + pc.AttackAimDirection.normalized * 2.6f, PlayerBlade);
            }
        }
        if (ShowEnemyColliders)
            foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            {
                if (e == null || e.IsDying) continue;
                e.GetComponentsInChildren(false, cols);
                foreach (Collider2D c in cols) DevDraw.Collider(c, EnemyBody);
            }
        if (ShowActiveBlades)
        {
            GameObject player = pc != null ? pc.gameObject : null;
            foreach (BladeSweep s in BladeSweep.ActiveSweeps)
            {
                if (s == null || !s.IsActive) continue;
                s.GetSweptBlade(out Vector2 a0, out Vector2 b0, out Vector2 a1, out Vector2 b1);
                bool mine = player != null && s.Owner == player;
                Color c = mine ? PlayerBlade : EnemyBlade;
                Color faint = new Color(c.r, c.g, c.b, 0.45f);
                DevDraw.Line(a0, b0, faint);
                DevDraw.Line(a1, b1, c);
                DevDraw.Line(b0, b1, faint);
                DevDraw.Circle(b1, s.bladeRadius, c, 12);
                if (ShowLabels && !mine && s.threatId != 0) DevDraw.Label(b1, "tehdit#" + s.threatId + (s.unparryable ? " (parry'lenemez)" : ""), c);
            }
        }
    }
}
#endif
