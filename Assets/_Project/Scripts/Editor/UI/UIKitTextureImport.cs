using UnityEditor;
using UnityEngine;

/// <summary>
/// Astra UI varliklarinin ice aktarma sozlesmesi (Docs/design/ui-asset-sozlesmesi.md §Unity ice aktarma). Yalniz
/// Resources/UI/Kit, Resources/UI/TempoMeterV2 ve Resources/UI/Icons altina ILK kez gelen PNG'ye uygulanir (importSettingsMissing): elle
/// yapilmis ayar ezilmez. Projenin varsayilan "Multiple" dilimlemesi bu klasorlerde kapanir; mip yok, Bilinear,
/// FullRect, yuksek kalite sikistirma (PC'de BC7). P2 dokulari Default + Repeat, kirilma maskesi dogrusal.
/// </summary>
public sealed class UIKitTextureImport : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        string p = assetPath.Replace('\\', '/');
        bool kit = p.Contains("/Resources/UI/Kit/");
        bool meter = p.Contains("/Resources/UI/TempoMeterV2/") || p.Contains("/Resources/UI/Icons/"); // UI-03: P5/P7/P8/P10/P12 ikonlari
        if (!kit && !meter) return;
        if (!assetImporter.importSettingsMissing) return;

        var ti = (TextureImporter)assetImporter;
        string name = System.IO.Path.GetFileNameWithoutExtension(p);
        bool tile = name.StartsWith("ui_p2_");

        ti.mipmapEnabled = false;
        ti.filterMode = FilterMode.Bilinear;
        ti.maxTextureSize = 2048;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.sRGBTexture = name != "ui_p2_fracture_mask";
        ti.isReadable = name == "ui_p4_bar_fill_veins"; // Can dolgusu calisma aninda kizila esleniyor (UIArtSlots.HealthFill)

        if (tile)
        {
            ti.textureType = TextureImporterType.Default;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.alphaIsTransparency = false;
            return;
        }

        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.alphaIsTransparency = true;
        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteGenerateFallbackPhysicsShape = false;
        settings.spriteBorder = name.StartsWith("ui_p4_bar_body_") ? new Vector4(48, 0, 48, 0)
            : name == "ui_p1_divider_gold" ? new Vector4(96, 0, 96, 0) : Vector4.zero;
        ti.SetTextureSettings(settings);
    }
}
