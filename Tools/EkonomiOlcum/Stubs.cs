// K30/K33 olcumu: Unity/oyun tiplerinin en kucuk vekilleri. Yalniz derlenen gercek saf dosyalarin (LootDefaults,
// LootRoller, ItemIds, ...) ihtiyac duydugu alanlar. Degerler ve enum siralari gercek tanimlarla ayni birakildi.
// ScriptableObject'ten TURETILMEZ: Unity disinda ornek olusturulabilsin diye duz siniflar.
using System.Collections.Generic;

// ScriptableObjects_Data/WeaponCombatDefinitions.cs (enum sirasi ayni; LootTableSO ve ItemIds kullanir)
public enum WeaponType { Unknown, Sword, DualBlades, Greatsword, Spear, Katana, Scythe, DemonHand, WarHammer, DualSwords }

// ScriptableObjects_Data/EnemySO.cs:69 ve :82
public enum EnemyFaction { Unassigned, Human, Demon }
public enum EnemyCombatClass { Normal, Elite, MiniBoss, Boss }

// ScriptableObjects_Data/BossProfileSO.cs (yalniz LootDefaults.ResolveRole'un okudugu alan)
public class BossProfileSO { public bool isMirror; }

// ScriptableObjects_Data/EnemySO.cs vekili: LootDefaults.BuildFor/ResolveRole'un okudugu alanlar. Ad (name) olcumde kimliktir.
public class EnemySO
{
    public string name;
    public string enemyName;
    public EnemyCombatClass combatClass;
    public EnemyFaction faction;
    public BossProfileSO bossProfile;
    public LootTableSO lootTable; // olcumde hep null: asset tablosu Veri.cs'te LootRollTable'a cevrilir (LootTableAdapter.FromSO ile ayni alanlar)
}

// ScriptableObjects_Data/RoomSO.cs vekili (LootDefaults.RoomHasEnemy icin dalga/grup/dusman zinciri)
public class EnemySpawn { public EnemySO enemyType; }
public class RoomWave { public List<EnemySpawn> enemyGroups = new List<EnemySpawn>(); }
public class RoomSO { public string name; public List<RoomWave> waves = new List<RoomWave>(); }

// ScriptableObjects_Data/RouteChapterSO.cs vekili (LootDefaults bossun rolunu bolum odalarindan cozer)
public class RouteDefinition { public RoomSO parentBossRoom; public RoomSO otherParentBossRoom; }
public class RouteChapterSO
{
    public RoomSO formChoiceBossRoom;
    public RoomSO echoBossRoom;
    public RouteDefinition human;
    public RouteDefinition demon;
}

// Core/RouteFlow.cs vekili: Chapter, Resources yerine olcum verisinden kurulur (Program.BuildChapterStub).
public static class RouteFlow
{
    public static RouteChapterSO Chapter;
}
