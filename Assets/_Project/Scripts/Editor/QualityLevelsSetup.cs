#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// TempoBlade/Kurulum/Grafik Kalitesi Seviyelerini Kur (Docs/design/ayarlar.md).
/// Sorun: alti kalite seviyesinin hepsi ayni URP asset'ini kullaniyordu; goruntuyu belirleyen ayarlar (cozunurluk olcegi,
/// kenar yumusatma, golge, HDR) seviyeye gore degismiyordu.
/// Yapilan:
/// - Assets/Settings/UniversalRP.asset'ten uc kopya: UniversalRP_Dusuk / _Orta / _Yuksek (renderer listesi aynen korunur).
/// - ProjectSettings/QualitySettings: seviyeler Dusuk / Orta / Yuksek olarak uce indirilir, her biri kendi URP asset'ine baglanir,
///   VSync seviyeden kaldirilir (oyuncu ayari yonetir), platform varsayilanlari en fazla Yuksek olur.
/// Onay ister; Undo destekli. Tekrar calistirmada var olan kopyalar guncellenir, seviyeler yeniden duzenlenmez (zaten 3 ise).
/// </summary>
public static class QualityLevelsSetup
{
    private const string Source = "Assets/Settings/UniversalRP.asset";

    private struct Level
    {
        public string name, file;
        public float renderScale;
        public int msaa;
        public bool hdr, shadows, softShadows;
        public int shadowResolution, cascades, additionalLights;
        public float shadowDistance;
        public int mipLimit, anisotropic;
    }

    private static readonly Level[] Levels =
    {
        new Level { name = "Düşük", file = "UniversalRP_Dusuk", renderScale = 0.75f, msaa = 1, hdr = false, shadows = false, softShadows = false,
            shadowResolution = 512, cascades = 1, shadowDistance = 20f, additionalLights = 2, mipLimit = 1, anisotropic = 0 },
        new Level { name = "Orta", file = "UniversalRP_Orta", renderScale = 1f, msaa = 2, hdr = true, shadows = true, softShadows = false,
            shadowResolution = 1024, cascades = 1, shadowDistance = 35f, additionalLights = 4, mipLimit = 0, anisotropic = 1 },
        new Level { name = "Yüksek", file = "UniversalRP_Yuksek", renderScale = 1f, msaa = 4, hdr = true, shadows = true, softShadows = true,
            shadowResolution = 2048, cascades = 2, shadowDistance = 50f, additionalLights = 8, mipLimit = 0, anisotropic = 2 },
    };

    [MenuItem("TempoBlade/Kurulum/Grafik Kalitesi Seviyelerini Kur")]
    private static void Setup()
    {
        if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(Source) == null)
        {
            EditorUtility.DisplayDialog("Grafik kalitesi", $"{Source} bulunamadı.", "Tamam");
            return;
        }

        if (!EditorUtility.DisplayDialog("Grafik kalitesi",
                "Şunlar yapılacak:\n\n" +
                "- Assets/Settings altında 3 URP ayar dosyası (Düşük / Orta / Yüksek) oluşturulur ya da güncellenir.\n" +
                "- ProjectSettings/QualitySettings: kalite seviyeleri 6'dan 3'e iner (Düşük, Orta, Yüksek), her biri kendi URP dosyasına bağlanır; " +
                "VSync seviyelerden kaldırılır (oyuncu ayarı yönetir); varsayılan Yüksek olur.\n\n" +
                "Ctrl+Z ile geri alınabilir. Devam edilsin mi?", "Kur", "Vazgeç"))
            return;

        Undo.SetCurrentGroupName("Grafik kalitesi seviyeleri");
        int group = Undo.GetCurrentGroup();

        var assets = new Object[Levels.Length];
        for (int i = 0; i < Levels.Length; i++)
            assets[i] = EnsureUrpCopy(Levels[i]);

        ConfigureQualitySettings(assets);

        Undo.CollapseUndoOperations(group);
        AssetDatabase.SaveAssets();
        Debug.Log("<color=green>[QualityLevelsSetup] Kalite seviyeleri: Düşük / Orta / Yüksek, her biri kendi URP ayarıyla.</color>");
    }

    private static Object EnsureUrpCopy(Level level)
    {
        string path = $"Assets/Settings/{level.file}.asset";
        var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
        if (asset == null)
        {
            if (!AssetDatabase.CopyAsset(Source, path))
            {
                Debug.LogError($"[QualityLevelsSetup] {path} kopyalanamadi.");
                return null;
            }
            AssetDatabase.ImportAsset(path);
            asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            Undo.RegisterCreatedObjectUndo(asset, "URP kopyasi");
        }

        var so = new SerializedObject(asset);
        SetFloat(so, "m_RenderScale", level.renderScale);
        SetInt(so, "m_MSAA", level.msaa);
        SetBool(so, "m_SupportsHDR", level.hdr);
        SetBool(so, "m_MainLightShadowsSupported", level.shadows);
        SetInt(so, "m_MainLightShadowmapResolution", level.shadowResolution);
        SetFloat(so, "m_ShadowDistance", level.shadowDistance);
        SetInt(so, "m_ShadowCascadeCount", level.cascades);
        SetBool(so, "m_SoftShadowsSupported", level.softShadows);
        SetInt(so, "m_AdditionalLightsPerObjectLimit", level.additionalLights);
        so.ApplyModifiedProperties();
        return asset;
    }

    private static void ConfigureQualitySettings(Object[] urpAssets)
    {
        Object qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
        var so = new SerializedObject(qs);
        SerializedProperty levels = so.FindProperty("m_QualitySettings");

        // 6 seviyeyi 3'e indir: Low (1), Medium (2), Very High (4) kalir; digerleri silinir.
        if (levels.arraySize == 6)
        {
            foreach (int index in new[] { 5, 3, 0 })
                levels.DeleteArrayElementAtIndex(index);
        }
        while (levels.arraySize > Levels.Length)
            levels.DeleteArrayElementAtIndex(levels.arraySize - 1);
        while (levels.arraySize < Levels.Length)
            levels.InsertArrayElementAtIndex(levels.arraySize - 1);

        for (int i = 0; i < Levels.Length; i++)
        {
            SerializedProperty e = levels.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("name").stringValue = Levels[i].name;
            e.FindPropertyRelative("customRenderPipeline").objectReferenceValue = urpAssets[i];
            e.FindPropertyRelative("vSyncCount").intValue = 0;
            e.FindPropertyRelative("antiAliasing").intValue = 0; // URP'de MSAA URP ayarindan gelir
            e.FindPropertyRelative("globalTextureMipmapLimit").intValue = Levels[i].mipLimit;
            e.FindPropertyRelative("anisotropicTextures").intValue = Levels[i].anisotropic;
        }

        so.FindProperty("m_CurrentQuality").intValue = Levels.Length - 1;

        // Platform varsayilanlari: en fazla son seviye.
        SerializedProperty defaults = so.FindProperty("m_PerPlatformDefaultQuality");
        if (defaults != null && defaults.isArray)
        {
            for (int i = 0; i < defaults.arraySize; i++)
            {
                SerializedProperty second = defaults.GetArrayElementAtIndex(i).FindPropertyRelative("second");
                if (second != null) second.intValue = Mathf.Clamp(second.intValue >= 4 ? Levels.Length - 1 : second.intValue >= 2 ? 1 : 0, 0, Levels.Length - 1);
            }
        }

        so.ApplyModifiedProperties();
    }

    private static void SetFloat(SerializedObject so, string name, float v) { var p = so.FindProperty(name); if (p != null) p.floatValue = v; }
    private static void SetInt(SerializedObject so, string name, int v) { var p = so.FindProperty(name); if (p != null) p.intValue = v; }
    private static void SetBool(SerializedObject so, string name, bool v) { var p = so.FindProperty(name); if (p != null) p.boolValue = v; }
}
#endif
