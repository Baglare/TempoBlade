using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rotaya gore dusman tarafi (Docs/design/form-sistemi.md, bolum 7):
/// Insan rotasi cogunlukla seytanlarla, Iblis rotasi cogunlukla insanlarla savasir.
/// Form secilmisse, kahramanin "kendi" tarafindaki dusman HeroFormTuningSO.routeEnemySwapChance olasilikla
/// EnemySO.routeCounterpart ile degistirilir. Boss odalari ve tarafi/karsiligi olmayan dusmanlar dokunulmaz.
/// Elit profilleri gruba/dusman tipine ozel oldugu icin degisen dusman normal dogar.
/// </summary>
public static class RouteEnemySubstitution
{
    public static int Apply(List<EliteSpawnPlanEntry> plan, RoomSO room)
    {
        if (plan == null || room == null || room.isBossRoom)
            return 0;

        TempoBladeForm form = HeroFormState.Current;
        if (form == TempoBladeForm.None)
            return 0;

        // Insan rotasinda insan dusmanlar, Iblis rotasinda seytan dusmanlar azalir.
        EnemyFaction ownSide = form == TempoBladeForm.Human ? EnemyFaction.Human : EnemyFaction.Demon;
        float chance = HeroFormTuning.Asset.routeEnemySwapChance;
        int swapped = 0;

        foreach (EliteSpawnPlanEntry entry in plan)
        {
            EnemySO type = entry?.enemyType;
            if (type == null || type.faction != ownSide || type.routeCounterpart == null || type.routeCounterpart.prefab == null)
                continue;
            if (RoomRng.Value > chance)
                continue;

            entry.enemyType = type.routeCounterpart;
            if (entry.isElite)
                entry.ApplyElite(null);
            swapped++;
        }

        return swapped;
    }
}
