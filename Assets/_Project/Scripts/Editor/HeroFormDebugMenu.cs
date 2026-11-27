using UnityEditor;
using UnityEngine;

/// <summary>
/// Form sistemini denemek icin test menusu (yalniz Play Mode'da calisir).
/// Formu degistirir ve kalici kayda (Belgelerim/TempoBlade/save.json) yazar.
/// Sahne veya asset degistirmez.
/// </summary>
public static class HeroFormDebugMenu
{
    private const string Root = "TempoBlade/Form (Test)/";

    [MenuItem(Root + "Insan yap (Kirik Boynuz)", false, 10)]
    private static void MakeHuman() => Apply(TempoBladeForm.Human);

    [MenuItem(Root + "Iblis yap (Kana Teslim)", false, 11)]
    private static void MakeDemon() => Apply(TempoBladeForm.Demon);

    [MenuItem(Root + "Secimi sifirla (Karma)", false, 30)]
    private static void Reset() => Apply(TempoBladeForm.None);

    [MenuItem(Root + "Mevcut formu yazdir", false, 50)]
    private static void Print()
    {
        bool saved = SaveManager.Instance != null;
        Debug.Log($"[HeroForm] Mevcut form: {HeroFormState.Current} ({(saved ? "kalici kayit" : "yalniz oturum, SaveManager yok")})");
    }

    [MenuItem(Root + "Insan yap (Kirik Boynuz)", true)]
    [MenuItem(Root + "Iblis yap (Kana Teslim)", true)]
    [MenuItem(Root + "Secimi sifirla (Karma)", true)]
    [MenuItem(Root + "Mevcut formu yazdir", true)]
    private static bool IsPlaying() => Application.isPlaying;

    private const string TuningAssetPath = "Assets/_Project/Resources/" + HeroFormTuningSO.ResourcePath + ".asset";

    /// <summary>
    /// Form ayar asset'ini olusturur (yoksa). Varsa yalniz secer; ustune yazmaz.
    /// Asset yokken oyun kod varsayilanlarini kullanir.
    /// </summary>
    [MenuItem(Root + "Ayar Asset'ini Olustur veya Sec", false, 70)]
    private static void CreateOrSelectTuningAsset()
    {
        var existing = AssetDatabase.LoadAssetAtPath<HeroFormTuningSO>(TuningAssetPath);
        if (existing != null)
        {
            Selection.activeObject = existing;
            EditorGUIUtility.PingObject(existing);
            return;
        }

        if (!EditorUtility.DisplayDialog("Form ayarlari",
                $"{TuningAssetPath} olusturulacak (kod varsayilanlariyla). Devam edilsin mi?", "Olustur", "Vazgec"))
            return;

        var asset = ScriptableObject.CreateInstance<HeroFormTuningSO>();
        AssetDatabase.CreateAsset(asset, TuningAssetPath);
        Undo.RegisterCreatedObjectUndo(asset, "Form ayar asset'i olustur");
        AssetDatabase.SaveAssets();
        Selection.activeObject = asset;
        EditorGUIUtility.PingObject(asset);
    }

    private static void Apply(TempoBladeForm form)
    {
        HeroFormState.SetForm(form);
        Print();
    }
}
