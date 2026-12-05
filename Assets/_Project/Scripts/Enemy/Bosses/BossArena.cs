using UnityEngine;

/// <summary>
/// Hat 3F: boss senaryolarinin Astral oda ile tek temas noktasi. Astral oda (AstralRoom) yoksa (eski gorunum)
/// arena degisimi ve yarik verisi yok sayilir: dovus ayni odada surer, kurallar ayni kalir.
/// </summary>
public static class BossArena
{
    /// <summary>Gecerli arenanin sahne adi (Astral oda yoksa null).</summary>
    public static string CurrentScene
    {
        get
        {
            return AstralRoom.Current != null ? AstralRoom.Current.ArenaScene : null;
        }
    }

    /// <summary>Arena degisim sayisi (test).</summary>
    public static int ShiftCount
    {
        get
        {
            return AstralRoom.Current != null ? AstralRoom.Current.ShiftCount : 0;
        }
    }

    public static bool Exists(string scene)
    {
        return AstralRoom.ArenaExists(scene);
    }

    /// <summary>Odayi arenaya cevirir; boss ve oyuncu yeni noktalarina konur. Olmadiysa false.</summary>
    public static bool Shift(string scene, Transform boss, Transform player)
    {
        if (AstralRoom.Current == null || !ArenaShiftRules.Wants(CurrentScene, scene)) return false;
        return AstralRoom.Current.ShiftTo(scene, boss, player);
    }

    /// <summary>Yurunebilir sinir kutusu (oyun duzlemi). Astral oda yoksa oda geometrisinin kabaca kutusu.</summary>
    public static Rect Bounds
    {
        get
        {
            if (AstralRoom.Current != null) return AstralRoom.Current.WalkableBounds;
            return new Rect(-14f, -7f, 28f, 14f);
        }
    }

    /// <summary>Boss dogus noktasi (oyun duzlemi).</summary>
    public static Vector2 BossSpawn
    {
        get
        {
            if (AstralRoom.Current != null && AstralRoom.Current.Arena != null) return AstralRoom.Current.Arena.bossSpawn;
            return new Vector2(0f, 1f);
        }
    }

    /// <summary>Kapi noktasi (Dokuz Ay capasi "kapi"); yoksa sinirin ust ortasi.</summary>
    public static Vector2 DoorPoint
    {
        get
        {
            AstralRoom room = AstralRoom.Current;
            if (room != null && room.Doors != null && room.Doors.Length > 0) return room.DoorPoint(0) + room.DoorInward(0) * 1.6f;
            Rect b = Bounds;
            return new Vector2(b.center.x, b.yMax - 1.5f);
        }
    }

    private static float heavyThreshold = -1f;

    /// <summary>Agir darbe esigi (yarik verisi: AstralArenaCatalog.rift.heavyPressure01).</summary>
    public static float HeavyPressure01
    {
        get
        {
            if (heavyThreshold > 0f) return heavyThreshold;
            var catalog = AstralAssets.Load<AstralArenaCatalog>(AstralArenaCatalog.AssetPath);
            if (catalog != null && catalog.rift != null) heavyThreshold = catalog.rift.heavyPressure01;
            if (heavyThreshold <= 0f) heavyThreshold = ParentWindowState.DefaultHeavyPressure01;
            return heavyThreshold;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => heavyThreshold = -1f;

    /// <summary>Agir darbe mi (yarikla ayni kural).</summary>
    public static bool IsHeavy(EnemyDamageResult r) =>
        ParentWindowState.IsHeavy(r.didBreak, r.balanceBroke, Mathf.Max(r.originalStabilityDamage, r.payload.stabilityDamage),
            r.maxStability, HeavyPressure01);
}
