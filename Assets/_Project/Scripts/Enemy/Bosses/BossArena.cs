using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Hat 3F: boss senaryolarinin Astral oda ile tek temas noktasi. Astral oda (Paket 5) yalniz editorde kuruldugu icin
/// (AstralRoom) arena degisimi ve yarik verisi editor disinda yok sayilir: dovus ayni odada surer, kurallar ayni kalir.
/// </summary>
public static class BossArena
{
    /// <summary>Gecerli arenanin sahne adi (Astral oda yoksa null).</summary>
    public static string CurrentScene
    {
        get
        {
#if UNITY_EDITOR
            return AstralRoom.Current != null ? AstralRoom.Current.ArenaScene : null;
#else
            return null;
#endif
        }
    }

    /// <summary>Arena degisim sayisi (test).</summary>
    public static int ShiftCount
    {
        get
        {
#if UNITY_EDITOR
            return AstralRoom.Current != null ? AstralRoom.Current.ShiftCount : 0;
#else
            return 0;
#endif
        }
    }

    public static bool Exists(string scene)
    {
#if UNITY_EDITOR
        return AstralRoom.ArenaExists(scene);
#else
        return false;
#endif
    }

    /// <summary>Odayi arenaya cevirir; boss ve oyuncu yeni noktalarina konur. Olmadiysa false.</summary>
    public static bool Shift(string scene, Transform boss, Transform player)
    {
#if UNITY_EDITOR
        if (AstralRoom.Current == null || !ArenaShiftRules.Wants(CurrentScene, scene)) return false;
        return AstralRoom.Current.ShiftTo(scene, boss, player);
#else
        return false;
#endif
    }

    /// <summary>Yurunebilir sinir kutusu (oyun duzlemi). Astral oda yoksa oda geometrisinin kabaca kutusu.</summary>
    public static Rect Bounds
    {
        get
        {
#if UNITY_EDITOR
            if (AstralRoom.Current != null) return AstralRoom.Current.WalkableBounds;
#endif
            return new Rect(-14f, -7f, 28f, 14f);
        }
    }

    /// <summary>Boss dogus noktasi (oyun duzlemi).</summary>
    public static Vector2 BossSpawn
    {
        get
        {
#if UNITY_EDITOR
            if (AstralRoom.Current != null && AstralRoom.Current.Arena != null) return AstralRoom.Current.Arena.bossSpawn;
#endif
            return new Vector2(0f, 1f);
        }
    }

    /// <summary>Kapi noktasi (Dokuz Ay capasi "kapi"); yoksa sinirin ust ortasi.</summary>
    public static Vector2 DoorPoint
    {
        get
        {
#if UNITY_EDITOR
            AstralRoom room = AstralRoom.Current;
            if (room != null && room.Doors != null && room.Doors.Length > 0) return room.DoorPoint(0) + room.DoorInward(0) * 1.6f;
#endif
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
#if UNITY_EDITOR
            var catalog = AssetDatabase.LoadAssetAtPath<AstralArenaCatalog>(AstralArenaCatalog.AssetPath);
            if (catalog != null && catalog.rift != null) heavyThreshold = catalog.rift.heavyPressure01;
#endif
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
