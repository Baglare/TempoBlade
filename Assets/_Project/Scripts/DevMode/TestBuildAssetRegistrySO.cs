using UnityEngine;

/// <summary>
/// Test build'inin (TB_SMOKE / development) ve editorun ayni silah ve kukla verisine ulasmasi icin Resources kaydi
/// (Resources/TestBuildAssets). Yuklu WeaponDatabase'te olmayan silahlar (yalniz dilim sahnesinde bagli olanlar) ve egitim
/// kuklasi (Enemy_Dummy) burada listelenir; Developer Mode katalogu ve olcum senaryolari bunu okur. Yalniz veri: oyun kodu
/// bu kaydi okumaz, kayit yayin build'inde yalniz ek (erisilmeyen) veri olarak kalir. Yeni silah eklenince buraya da yazilir.
/// </summary>
[CreateAssetMenu(fileName = "TestBuildAssets", menuName = "TempoBlade/Test Build Varlik Kaydi")]
public sealed class TestBuildAssetRegistrySO : ScriptableObject
{
    public const string ResourcePath = "TestBuildAssets";

    [Tooltip("WeaponDatabase / ParentWeapons / ShopStock'ta olmayan ama test build'inde kusanilabilmesi gereken silahlar")]
    public WeaponSO[] extraWeapons;

    [Tooltip("Olcum kuklasi (Enemy_Dummy EnemySO): editor ve build ayni gercek kuklayi kullansin")]
    public EnemySO trainingDummy;
}
