#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using UnityEngine;

/// <summary>
/// Test build'inin (TB_SMOKE / development) ve editorun ayni silah ve kukla verisine ulasmasi icin kayit. Egitim kuklasi
/// (Enemy_Dummy) ve Developer Mode'un kusanabilecegi ek silahlar burada listelenir; Developer Mode katalogu ve olcum
/// senaryolari bunu okur (Load). Oyun kodu bu kaydi okumaz.
/// S31: kayit Resources DISINDA durur (EditorPath); yayin build'ine hicbir yoldan girmez ve sinif yayin derlemesinde yoktur.
/// Yalniz test build'i (AstralPlayerBuild "-tbTestBuild") derleme suresince onu ResourcesPath'e tasir, bitince geri koyar
/// (TestBuildAssetStaging). Ayni dosya editorde AssetDatabase'ten okunur.
/// </summary>
[CreateAssetMenu(fileName = "TestBuildAssets", menuName = "TempoBlade/Test Build Varlik Kaydi")]
public sealed class TestBuildAssetRegistrySO : ScriptableObject
{
    public const string ResourcePath = "TestBuildAssets";
    /// <summary>Kaydin kalici yeri (Resources disi).</summary>
    public const string EditorPath = "Assets/_Project/ScriptableObjects/TestBuildAssets.asset";
    /// <summary>Yalniz test build'i suresince bulundugu yer.</summary>
    public const string StagedPath = "Assets/_Project/Resources/TestBuildAssets.asset";

    [Tooltip("Developer Mode'un ek olarak kusanabilmesi gereken silahlar (S30 sonrasi ucu de WeaponDatabase'te; liste yedek)")]
    public WeaponSO[] extraWeapons;

    [Tooltip("Olcum kuklasi (Enemy_Dummy EnemySO): editor ve test build'i ayni gercek kuklayi kullansin")]
    public EnemySO trainingDummy;

    /// <summary>Test build'inde Resources'tan, editorde kalici yerinden okur. Yoksa null.</summary>
    public static TestBuildAssetRegistrySO Load()
    {
        TestBuildAssetRegistrySO reg = Resources.Load<TestBuildAssetRegistrySO>(ResourcePath);
#if UNITY_EDITOR
        if (reg == null) reg = UnityEditor.AssetDatabase.LoadAssetAtPath<TestBuildAssetRegistrySO>(EditorPath);
#endif
        return reg;
    }
}
#endif
