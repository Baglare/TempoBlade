using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Assets/_Project/Art/Animations/Hero/ altina giren animasyon FBX'lerini (Mixamo, "Without Skin") otomatik ayarlar:
/// - Humanoid, her klip kendi avatarini olusturur (Mixamo kemik adlari kahramanla ayni).
/// - Malzeme ve blend shape alinmaz.
/// - Adinda idle / run / walk / strafe / loop gecen klipler tekrarlanir; bunlarda kok hareketi kilitlenir (yerinde).
/// - Diger kliplerde (saldiri, dodge, parry...) yalnizca kok donusu ve yuksekligi kilitlenir.
/// Yalnizca bu klasoru etkiler; ayni dosya yeniden ice aktarilinca ayni ayarlar tekrar uygulanir.
/// </summary>
public class HeroAnimationImporter : AssetPostprocessor
{
    public const string Folder = "Assets/_Project/Art/Animations/Hero/";

    // Surum artinca Unity bu klasordeki dosyalari kendiliginden yeniden ice aktarir.
    public override uint GetVersion() => 2;

    private static readonly string[] LoopKeywords = { "idle", "run", "walk", "strafe", "loop" };

    /// <summary>Dusmanlara ozel Humanoid klipler (istege bagli; ad kurali CombatAnimationSetup'ta).</summary>
    public const string EnemyFolder = "Assets/_Project/Art/Animations/Enemies/";

    /// <summary>
    /// Asset Studio V2 klipleri (dilim): Hero/ ve Enemy/ alt klasorleri. Ayni ayarlar yalniz bu klasore de uygulanir; V1
    /// klasorlerinin kosulu ve surum numarasi degismedi (V1 klipleri yeniden ice aktarilmaz, sonuclari aynidir).
    /// </summary>
    public const string V2Folder = "Assets/_Project/Art/Animations/AstralV2/";

    private bool IsHeroAnimation => (assetPath.Replace('\\', '/').StartsWith(Folder) || assetPath.Replace('\\', '/').StartsWith(EnemyFolder) ||
                                     assetPath.Replace('\\', '/').StartsWith(V2Folder)) &&
                                    assetPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase);

    private void OnPreprocessModel()
    {
        if (!IsHeroAnimation) return;
        var mi = (ModelImporter)assetImporter;

        // Mixamo dosyalarinin kok nesnesi (orn. "Hero_Idle1") kahramaninkinden ("Human.rig") farkli oldugu icin
        // avatar KOPYALAMA hiyerarsi uyusmazligi verir. Her klip kendi Humanoid avatarini olusturur;
        // Humanoid hedefleme kemik adlariyla kahramana aktarir.
        mi.animationType = ModelImporterAnimationType.Human;
        // Asset Studio klibi (yaninda <klip>.move.json var): Blender'da kahramanin kendi iskeletiyle ("Human.rig")
        // uretildigi icin avatar Hero.fbx'ten KOPYALANIR (CopyFromOther). Mixamo klipleri eskisi gibi kendi avatarini kurar.
        Avatar heroAvatar = HasMoveSidecar(assetPath) ? LoadHeroAvatar() : null;
        if (heroAvatar != null)
        {
            context.DependsOnSourceAsset(HeroModelPath);
            // Klip FBX'inde tek ust nesne (Human.rig) var; Unity onu dosya kokuyle birlestirirse kalcanin ebeveyni
            // "Human.rig" yerine dosya adi olur ve avatar kopyalama hiyerarsi uyusmazligi verir. Koku koru.
            mi.preserveHierarchy = true;
            mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            mi.sourceAvatar = heroAvatar;
        }
        else
        {
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.sourceAvatar = null;
        }

        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importBlendShapes = false;
        mi.importAnimation = true;
    }

    /// <summary>Asset Studio avatar kaynagi (sozlesme bolum 3: 52 kemik, mixamorig onekli).</summary>
    public const string HeroModelPath = "Assets/_Project/Art/Models/Hero/Hero.fbx";

    /// <summary>Klip FBX'inin yaninda Asset Studio hamle manifesti (&lt;klip&gt;.move.json) var mi.</summary>
    public static bool HasMoveSidecar(string fbxPath)
    {
        string p = fbxPath.Replace('\\', '/');
        return (p.StartsWith(Folder) || p.StartsWith(V2Folder)) && System.IO.File.Exists(System.IO.Path.ChangeExtension(p, null) + ".move.json");
    }

    public static Avatar LoadHeroAvatar() =>
        AssetDatabase.LoadAllAssetsAtPath(HeroModelPath).OfType<Avatar>().FirstOrDefault(a => a != null && a.isValid && a.isHuman);

    private void OnPreprocessAnimation()
    {
        if (!IsHeroAnimation) return;
        var mi = (ModelImporter)assetImporter;

        var clips = mi.defaultClipAnimations;
        if (clips == null || clips.Length == 0) return;

        string fileName = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
        bool loop = LoopKeywords.Any(fileName.Contains);
        // Asset Studio klibi: kok hareketi yok, kalca yer degistirir ve ayaklar yere kilitlidir. Yatay kok hareketi poza
        // islenmezse (bake) Unity kalcanin kaymasini kok hareketine cevirir; oyunda kok hareketi uygulanmadigi icin govde
        // yerinde kalir ve AYAKLAR kayar. Bu yuzden bu kliplerde yatay konum da poza islenir.
        bool studio = HasMoveSidecar(assetPath);

        foreach (var c in clips)
        {
            c.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            c.loopTime = loop;
            c.loopPose = loop;
            c.lockRootRotation = true;
            c.keepOriginalOrientation = true;
            c.lockRootHeightY = true;
            c.keepOriginalPositionY = true;
            c.lockRootPositionXZ = loop || studio;
            c.keepOriginalPositionXZ = true;
        }

        mi.clipAnimations = clips;
    }
}
