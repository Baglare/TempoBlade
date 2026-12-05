using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Yeni gorunumun (Astral oda, Hub "Duran Saniye", oyun gorunumu) varliklarini yol ile yukler. Editorde AssetDatabase
/// (degismeyen davranis); oyun derlemesinde Resources'taki AstralAssetRegistry (build oncesi kendiliginden kurulur,
/// AstralAssetRegistryBuilder). Kayit varliklari dogrudan tuttugu icin derlemeye girerler (shader'lar dahil).
/// </summary>
public static class AstralAssets
{
    public const string RegistryResource = "AstralAssetRegistry";

    /// <summary>Derlemeye girmesi gereken sabit yollar (ArenaPrefabFolder'daki arenalar ayrica eklenir).</summary>
    public static readonly string[] RequiredPaths =
    {
        AstralGameplayLook.RigPath, AstralGameplayLook.CharactersPath, AstralGameplayLook.WeaponsPath,
        AstralGameplayLook.AnimationsPath, AstralGameplayLook.TelegraphPath,
        AstralHub.EnvironmentPath, AstralHub.MaskPath, AstralHub.Kit + "Fore_L_Bough.fbx", AstralHub.Kit + "Fore_R_Crystal.fbx",
        AstralRoom.RoomPath, AstralRoom.EnvironmentPath, AstralRoom.DoorPath, AstralRoom.ArenaKitPath,
        AstralArenaCatalog.AssetPath,
    };

    private static AstralAssetRegistry registry;
    private static bool searched;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { registry = null; searched = false; }

    /// <summary>Test: editorde de derlemedeki yolu (kaydi) kullan.</summary>
    public static bool ForceRegistry { get; set; }

    public static T Load<T>(string path) where T : Object
    {
#if UNITY_EDITOR
        if (!ForceRegistry) return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#endif
        if (!searched) { registry = Resources.Load<AstralAssetRegistry>(RegistryResource); searched = true; }
        return registry != null ? registry.Find<T>(path) : null;
    }
}
