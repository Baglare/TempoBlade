using System.Collections.Generic;

/// <summary>Bir dusmanin ganimet acisindan rolu (boss kimligi veriden cozulur).</summary>
public enum LootEnemyRole
{
    Normal,
    Elite,
    MiniBoss,
    /// <summary>Boss ama ozel garantisi yok (ayna golgeler, tanimsiz boss).</summary>
    Boss,
    /// <summary>Buyuk Seytan ve yankisi (ortak bolum sonu).</summary>
    BigBoss,
    /// <summary>Ebeveyn bosslari (Demon King, Heroine).</summary>
    ParentBoss
}

/// <summary>
/// EnemySO.lootTable bos oldugunda kullanilan kod varsayilan ganimet tablolari.
/// BuildFor saf veri dondurur; bir editor araci bunlari LootTableAdapter.ApplyTo ile LootTableSO'ya pisirebilir.
/// </summary>
public static class LootDefaults
{
    private static readonly WeaponType[] TypeMaterialWeapons =
    {
        WeaponType.Sword, WeaponType.DualBlades, WeaponType.Katana, WeaponType.Greatsword,
        WeaponType.Scythe, WeaponType.Spear, WeaponType.WarHammer, WeaponType.DualSwords
    };

    private static readonly string[] DemonTokens = { "Kanatma", "Yanki", "Aclik" };
    private static readonly string[] HumanTokens = { "Nefes", "Durus", "Okuma", "Sogukkanlilik" };

    /// <summary>Dusman verisinden ve elite durumundan varsayilan tabloyu kurar (her cagrida yeni nesne).</summary>
    public static LootRollTable BuildFor(EnemySO enemy, bool isElite)
    {
        LootEnemyRole role = ResolveRole(enemy, isElite);
        EnemyFaction faction = enemy != null ? enemy.faction : EnemyFaction.Unassigned;
        return Build(role, faction);
    }

    public static LootRollTable Build(LootEnemyRole role, EnemyFaction faction)
    {
        LootRollTable t = new LootRollTable { maxBiasMultiplier = 4f };
        switch (role)
        {
            case LootEnemyRole.Normal:
                t.dropChance = 0.08f;
                AddPool(t, 3f, 1f, 0.6f, 0.15f, 0f, 1, 1, faction);
                break;
            case LootEnemyRole.Elite:
                t.dropChance = 0.4f;
                AddPool(t, 3f, 1.5f, 1.5f, 0.4f, 0.25f, 1, 2, faction);
                t.guaranteed.Add(new LootRollGuaranteed { itemId = ItemIds.OrsParcasi, count = 1, onlyIfNotOwned = true });
                break;
            case LootEnemyRole.MiniBoss:
                t.dropChance = 0.75f;
                t.rolls = 2;
                AddPool(t, 3f, 1.5f, 1.5f, 0.4f, 0.3f, 1, 2, faction);
                t.guaranteed.Add(new LootRollGuaranteed { itemId = ItemIds.OrsParcasi, count = 1, onlyIfNotOwned = true });
                break;
            default: // Boss, BigBoss, ParentBoss
                t.dropChance = 1f;
                t.rolls = 3;
                AddPool(t, 4f, 2f, 3f, 1f, 0.6f, 2, 4, faction);
                if (role == LootEnemyRole.BigBoss)
                    t.guaranteed.Add(new LootRollGuaranteed { itemId = ItemIds.SeytanBoynuzu, count = 1, onlyIfNotOwned = true });
                else if (role == LootEnemyRole.ParentBoss)
                    t.guaranteed.Add(new LootRollGuaranteed { itemId = ItemIds.EbeveynMuhru, count = 1, onlyIfNotOwned = true });
                break;
        }
        return t;
    }

    /// <summary>
    /// Rol cozumu. Boss: EnemySO.bossProfile (ya da combatClass = Boss); ayna golgeler profil.isMirror ile ayrilir.
    /// Buyuk Seytan/yanki ve ebeveynler, RouteChapterSO odalarinin dalgalarinda bu EnemySO'nun gecmesiyle taninir
    /// (isim eslestirmesi yok). Rota bolumu asseti yoksa her ayna olmayan boss Buyuk Seytan sayilir (run orada biter).
    /// </summary>
    public static LootEnemyRole ResolveRole(EnemySO enemy, bool isElite)
    {
        if (enemy == null)
            return isElite ? LootEnemyRole.Elite : LootEnemyRole.Normal;

        // Mini boss verisi boss govdesi ve hamle profili tasiyabilir (kosu yapisi yer tutucusu): once sinif.
        if (enemy.combatClass == EnemyCombatClass.MiniBoss)
            return LootEnemyRole.MiniBoss;

        bool boss = enemy.bossProfile != null || enemy.combatClass == EnemyCombatClass.Boss;
        if (boss)
        {
            if (enemy.bossProfile != null && enemy.bossProfile.isMirror)
                return LootEnemyRole.Boss;

            RouteChapterSO chapter = RouteFlow.Chapter;
            if (chapter == null)
                return LootEnemyRole.BigBoss;
            if (RoomHasEnemy(chapter.formChoiceBossRoom, enemy) || RoomHasEnemy(chapter.echoBossRoom, enemy))
                return LootEnemyRole.BigBoss;
            if (IsParentBoss(chapter.human, enemy) || IsParentBoss(chapter.demon, enemy))
                return LootEnemyRole.ParentBoss;
            return LootEnemyRole.Boss;
        }

        if (isElite || enemy.combatClass == EnemyCombatClass.Elite)
            return LootEnemyRole.Elite;
        return LootEnemyRole.Normal;
    }

    private static bool IsParentBoss(RouteDefinition route, EnemySO enemy)
    {
        return route != null && (RoomHasEnemy(route.parentBossRoom, enemy) || RoomHasEnemy(route.otherParentBossRoom, enemy));
    }

    private static bool RoomHasEnemy(RoomSO room, EnemySO enemy)
    {
        if (room == null || room.waves == null) return false;
        for (int w = 0; w < room.waves.Count; w++)
        {
            RoomWave wave = room.waves[w];
            if (wave == null || wave.enemyGroups == null) continue;
            for (int g = 0; g < wave.enemyGroups.Count; g++)
            {
                EnemySpawn s = wave.enemyGroups[g];
                if (s != null && s.enemyType == enemy) return true;
            }
        }
        return false;
    }

    /// <summary>Ortak havuz: ham demir, tur malzemeleri (kendi silah turune x4), tavlama, uyanis ozu ve (plakWeight > 0 ise) plaklar.</summary>
    private static void AddPool(LootRollTable t, float ham, float typeWeight, float tavlama, float uyanis, float plakWeight,
        int hamMin, int hamMax, EnemyFaction faction)
    {
        t.entries.Add(new LootRollEntry(ItemIds.HamDemir, ham, hamMin, hamMax));

        for (int i = 0; i < TypeMaterialWeapons.Length; i++)
        {
            WeaponType wt = TypeMaterialWeapons[i];
            t.entries.Add(new LootRollEntry(ItemIds.TypeMaterialFor(wt), typeWeight).BiasWeapon(wt, 4f));
        }

        t.entries.Add(new LootRollEntry(ItemIds.TavlamaTasi, tavlama)
            .Bias(LootBiasKey.Parried, 2f).Bias(LootBiasKey.Clashed, 2f));
        t.entries.Add(new LootRollEntry(ItemIds.UyanisOzu, uyanis)
            .Bias(LootBiasKey.AccentHit, 3f).Bias(LootBiasKey.Finisher, 3f));

        if (plakWeight <= 0f) return;
        AddPlaks(t, DemonTokens, plakWeight * (faction == EnemyFaction.Demon ? 1.5f : 1f));
        AddPlaks(t, HumanTokens, plakWeight * (faction == EnemyFaction.Human ? 1.5f : 1f));
    }

    private static void AddPlaks(LootRollTable t, string[] tokens, float weight)
    {
        for (int i = 0; i < tokens.Length; i++)
            t.entries.Add(new LootRollEntry(ItemIds.PlakFor(tokens[i]), weight).Bias(LootBiasKey.HighTempo, 2f));
    }
}
