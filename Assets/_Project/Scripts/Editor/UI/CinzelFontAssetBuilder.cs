using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// G01 (Cinzel baslik): Resources/Fonts/Cinzel.ttf'ten STATIK TMP font varligi uretir → Resources/Fonts/SDF/Cinzel SDF.asset
/// (TempoUITheme.GetFontByFile once bunu arar). Glif seti: yazdirilabilir ASCII + Turkce harfler + UI noktalama. Eksik
/// glif varsa raporlar; atlas statiktir (oyunda yeni glif eklenmez, ilk "İ/ş/ğ" kullaniminda takilma olmaz).
/// Tekrarlanabilir: varlik varsa silinip yeniden olusturulur (Resources adiyla yuklenir; GUID baglantisi yok). Sahne veya
/// proje ayari degismez.
/// </summary>
public static class CinzelFontAssetBuilder
{
    public const string FontPath = "Assets/_Project/Resources/Fonts/Cinzel.ttf";
    public const string AssetDir = "Assets/_Project/Resources/Fonts/SDF";
    public const string AssetPath = AssetDir + "/Cinzel SDF.asset";
    public const string ExtraGlyphs = "—–·×’‘“”…•«»°₺";

    public static string Charset()
    {
        var sb = new System.Text.StringBuilder();
        for (char c = ' '; c <= '~'; c++) sb.Append(c);
        foreach (char c in TurkishCase.GlyphSet + ExtraGlyphs) if (sb.ToString().IndexOf(c) < 0) sb.Append(c);
        return sb.ToString();
    }

    [MenuItem("TempoBlade/UI/Cinzel Statik TMP Üret", priority = 50)]
    private static void Menu()
    {
        if (!EditorUtility.DisplayDialog("Cinzel statik TMP",
                AssetPath + " üretilecek (varsa yeniden yazılır). Sahne ve proje ayarı değişmez.", "Üret", "Vazgeç")) return;
        string missing = Build(out int glyphs);
        EditorUtility.DisplayDialog("Cinzel statik TMP", glyphs + " glif yazıldı." + (missing.Length > 0 ? "\nEksik: " + missing : "\nEksik glif yok."), "Tamam");
    }

    /// <summary>Varligi uretir; eksik karakterleri dondurur (bos = tam).</summary>
    public static string Build(out int glyphCount)
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font == null) throw new FileNotFoundException(FontPath);
        var fresh = TMP_FontAsset.CreateFontAsset(font, 72, 7, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
        fresh.name = "Cinzel SDF";
        fresh.TryAddCharacters(Charset(), out string missing);
        fresh.atlasPopulationMode = AtlasPopulationMode.Static;
        glyphCount = fresh.characterTable.Count;

        if (!AssetDatabase.IsValidFolder(AssetDir)) AssetDatabase.CreateFolder("Assets/_Project/Resources/Fonts", "SDF");
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
        if (existing != null) AssetDatabase.DeleteAsset(AssetPath); // ic varliklar (atlas, malzeme) birlikte yenilenir
        AssetDatabase.CreateAsset(fresh, AssetPath);
        Texture2D atlas = fresh.atlasTextures[0];
        atlas.name = "Cinzel SDF Atlas";
        AssetDatabase.AddObjectToAsset(atlas, fresh);
        fresh.material.name = "Cinzel SDF Material";
        AssetDatabase.AddObjectToAsset(fresh.material, fresh);
        EditorUtility.SetDirty(fresh);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(AssetPath);
        return missing ?? string.Empty;
    }
}
