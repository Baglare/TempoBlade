using UnityEngine;

/// <summary>
/// Dilimde kesik govde (DeathSlice) olumun gorselidir; ortak beyaz parcacik (deathVFX) yalniz o GERCEKTEN kurulduysa atlanir.
/// DeathSlice ayni olum olayinda es zamanli calisir ve modelin butun renderer'larini kapatir: bu yuzden "gorunen govde
/// kalmadi" kurulduguna isarettir. Kapi kapaliyken, DeathSlice kapaliyken ya da kurulamadiginda eski efekt aynen cikar.
/// </summary>
public static class SliceDeathVfx
{
    public static bool Replaces(EnemyBase enemy)
    {
        if (!AstralSlice.Active || !DeathSlice.Enabled || enemy == null) return false;
        Iso3DVisual visual = enemy.GetComponentInChildren<Iso3DVisual>(true);
        if (visual == null) return false;
        bool any = false;
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
            if (r.enabled) return false;
            any = true;
        }
        return any;
    }
}
