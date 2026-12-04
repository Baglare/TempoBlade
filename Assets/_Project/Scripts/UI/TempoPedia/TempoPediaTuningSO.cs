using UnityEngine;

/// <summary>
/// TempoPedia sayilari ve baglantilari (Resources/TempoPedia/TempoPediaAyar). Esikler deneme degeridir (oneri 5/15/30);
/// varlik yoksa PediaTuning.Default kullanilir. Yeni oyun kurali yok: yalniz defterin ne zaman yazacagi.
/// </summary>
[CreateAssetMenu(fileName = "TempoPediaAyar", menuName = "TempoBlade/TempoPedia Ayarlari")]
public class TempoPediaTuningSO : ScriptableObject
{
    public const string ResourcePath = "TempoPedia/TempoPediaAyar";

    [Tooltip("Dusman sayfasinin kademeleri: 1 'seni nasil okur', 2 'zaaf ve karsilik', 3 'hikaye'. Artan olmali.")]
    public int[] killTiers = { 5, 15, 30 };
    [Tooltip("Bir dusmanin sayfasina olumden dusebilecek en cok ipucu.")]
    [Range(0, 5)] public int deathHintCap = 2;
    [Tooltip("Olumcul darbe bu sureden eskiyse olum hicbir dusmana yazilmaz (gercek saniye).")]
    public float deathBlameSeconds = 6f;

    [Header("Baglantilar")]
    [Tooltip("'Dene' alistirmalarinin yanki kopyalari (EnemySO varlik adiyla eslesir).")]
    public EnemySO[] echoEnemies;
    [Tooltip("Silah sayfalari bu listeden kurulur.")]
    public WeaponDatabase weaponDatabase;

    public PediaTuning ToTuning()
    {
        return new PediaTuning { killTiers = killTiers, deathHintCap = deathHintCap, deathBlameSeconds = deathBlameSeconds }.Sanitized();
    }

    public EnemySO Echo(string assetName)
    {
        if (echoEnemies == null || string.IsNullOrEmpty(assetName)) return null;
        foreach (EnemySO e in echoEnemies)
            if (e != null && e.name == assetName) return e;
        return null;
    }
}
