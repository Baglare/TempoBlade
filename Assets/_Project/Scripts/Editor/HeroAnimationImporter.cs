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

    private bool IsHeroAnimation => (assetPath.Replace('\\', '/').StartsWith(Folder) || assetPath.Replace('\\', '/').StartsWith(EnemyFolder)) &&
                                    assetPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase);

    private void OnPreprocessModel()
    {
        if (!IsHeroAnimation) return;
        var mi = (ModelImporter)assetImporter;

        // Mixamo dosyalarinin kok nesnesi (orn. "Hero_Idle1") kahramaninkinden ("Human.rig") farkli oldugu icin
        // avatar KOPYALAMA hiyerarsi uyusmazligi verir. Her klip kendi Humanoid avatarini olusturur;
        // Humanoid hedefleme kemik adlariyla kahramana aktarir.
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.sourceAvatar = null;

        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importBlendShapes = false;
        mi.importAnimation = true;
    }

    private void OnPreprocessAnimation()
    {
        if (!IsHeroAnimation) return;
        var mi = (ModelImporter)assetImporter;

        var clips = mi.defaultClipAnimations;
        if (clips == null || clips.Length == 0) return;

        string fileName = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
        bool loop = LoopKeywords.Any(fileName.Contains);

        foreach (var c in clips)
        {
            c.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            c.loopTime = loop;
            c.loopPose = loop;
            c.lockRootRotation = true;
            c.keepOriginalOrientation = true;
            c.lockRootHeightY = true;
            c.keepOriginalPositionY = true;
            c.lockRootPositionXZ = loop;
            c.keepOriginalPositionXZ = true;
        }

        mi.clipAnimations = clips;
    }
}
