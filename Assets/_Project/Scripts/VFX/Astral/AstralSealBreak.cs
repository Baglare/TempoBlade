using UnityEngine;

/// <summary>
/// Dilimin olum ("muhur kirilmasi") ve oyuncu hasari efektlerinin tek kapisi. Sonuc false ya da null ise cagiran taraf
/// (slice kancalari) eski efekti oynatir. Kapi kapaliyken hepsi false/null doner; oynanisa hicbir sey yazmaz.
/// </summary>
public static class AstralSealBreak
{
    private static AstralVfxDirector Director
    {
        get
        {
            AstralVfxDirector d = AstralSlice.Active ? AstralVfxDirector.Instance : null;
            return d != null && d.IsReady ? d : null;
        }
    }

    /// <summary>DeathSlice govde malzemesi (BodyFX ile ayni MPB alanlari). Kullanilamazsa null.</summary>
    public static Material Material
    {
        get
        {
            AstralVfxDirector d = Director;
            Material m = d != null && d.library != null ? d.library.sealBreakMaterial : null;
            return m != null && m.shader != null && m.shader.isSupported ? m : null;
        }
    }

    /// <summary>
    /// Olum: az sayida iri kemik/mor kiymik; halka yoktur (bosluk ozunu govde malzemesi gosterir). energyTarget verilirse enerji parcaciklari
    /// ona ucar. position oyun duzlemindedir, scale FeelBurst.Death ile ayni anlamdadir. true: eski efekti oynatma.
    /// </summary>
    public static bool TryDeath(Vector2 position, float scale, EnemyFaction faction, Transform energyTarget = null)
    {
        AstralVfxDirector d = Director;
        return d != null && d.EmitSealBreak(position, scale, faction, energyTarget);
    }

    /// <summary>
    /// Oyuncu hasari: yonlu, keskin, kisa kemik/mor sok. direction saldirgandan oyuncuyadir; verilmezse en yakin
    /// dusmandan hesaplanir (yalniz okuma). true: eski efekti oynatma.
    /// </summary>
    public static bool TryHurt(Vector2 position, float strength01, Vector2 direction = default)
    {
        AstralVfxDirector d = Director;
        return d != null && d.EmitHurt(position, strength01, direction);
    }
}
