using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bir Nabiz tokeninin verisi. Alanlarin anlami tokene gore degisir (asagidaki ozet); Cakisma alanlari 0 ise
/// ilgili taban deger kullanilir (Value/Radius/Ticks/EchoCount yardimcilari).
/// Kivilcim: value = tempo. Yarik: value = vurus hasarinin denge katsayisi. Patlama: value = hasar orani, radius = yaricap.
/// Kanatma: value = toplam hasar orani, ticks = darbe sayisi, duration = tum darbelerin suresi (aralik duration/ticks sabit kalir).
/// Yanki: value = hasar orani, delay = yankilar arasi sure, echoCount = yanki sayisi. Aclik/Nefes: value = iyilesme.
/// Durus: value = azaltma orani, duration = en cok kac saniye bekler. Okuma: value = sonraki parry penceresi carpani.
/// Sogukkanlilik: value = tempo dususunun donma suresi (sn).
/// </summary>
[Serializable]
public class PulseTokenDefinition
{
    [Tooltip("PulseTokenId enum ADI (kayitta bu saklanir).")]
    public string id;
    public string displayName;
    [TextArea(1, 3)] public string description;
    [TextArea(1, 3)] public string conflictDescription;
    public string glyph;
    public Color color = Color.white;
    public PulseHeartAffinity heart = PulseHeartAffinity.Demon;
    public ItemRarity rarity = ItemRarity.Normal;
    [Tooltip("Ates ettikten sonra yuva bu kadar halka turu boyunca sessiz kalir (0 = dinlenme yok).")]
    [Min(0)] public int restSteps;

    [Header("Buyukluk")]
    public float value;
    public float radius;
    public float duration;
    public float delay;
    [Min(1)] public int ticks = 1;
    [Min(1)] public int echoCount = 1;

    [Header("Cakisma (0 = taban deger)")]
    public float conflictValue;
    public float conflictRadius;
    [Min(0)] public int conflictTicks;
    [Min(0)] public int conflictEchoCount;

    public float Value(bool conflict) => conflict && conflictValue > 0f ? conflictValue : value;
    public float Radius(bool conflict) => conflict && conflictRadius > 0f ? conflictRadius : radius;
    public int Ticks(bool conflict) => Mathf.Max(1, conflict && conflictTicks > 0 ? conflictTicks : ticks);
    public int EchoCount(bool conflict) => Mathf.Max(1, conflict && conflictEchoCount > 0 ? conflictEchoCount : echoCount);

    /// <summary>Token Iblis listesine acilabilir mi.</summary>
    public bool UsableByDemon => heart == PulseHeartAffinity.Demon || heart == PulseHeartAffinity.Both;
    /// <summary>Token Insan listesine acilabilir mi.</summary>
    public bool UsableByHuman => heart == PulseHeartAffinity.Human || heart == PulseHeartAffinity.Both;

    public bool UsableBy(PulseHeart h) => h == PulseHeart.Demon ? UsableByDemon : UsableByHuman;
}

/// <summary>
/// Nabiz token kutuphanesi. Resources/"PulseTokenLibrary" altindan yuklenir ve onbellege alinir; asset hic olmayabilir:
/// o durumda (ya da asset bir tokeni icermiyorsa) GetDefaultDefinitions() kod varsayilanlari kullanilir.
/// </summary>
[CreateAssetMenu(fileName = "PulseTokenLibrary", menuName = "TempoBlade/Pulse Token Library")]
public class PulseTokenLibrarySO : ScriptableObject
{
    public const string ResourcePath = "PulseTokenLibrary";

    public List<PulseTokenDefinition> tokens = new List<PulseTokenDefinition>();

    private static PulseTokenLibrarySO cached;
    private static bool loadAttempted;
    private static Dictionary<PulseTokenId, PulseTokenDefinition> defaults;
    private static Dictionary<PulseTokenId, PulseTokenDefinition> lookup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        loadAttempted = false;
        defaults = null;
        lookup = null;
    }

    /// <summary>Yuklenmis kutuphane asseti; yoksa null.</summary>
    public static PulseTokenLibrarySO Instance
    {
        get
        {
            if (!loadAttempted || (cached == null && !Application.isPlaying))
            {
                cached = Resources.Load<PulseTokenLibrarySO>(ResourcePath);
                loadAttempted = true;
                lookup = null;
            }
            return cached;
        }
    }

    /// <summary>
    /// Token verisi: once asset, sonra kod varsayilani. Es icin bos bir kayit doner. Hic null donmez.
    /// Donen nesne ortak veridir; degistirme.
    /// </summary>
    public static PulseTokenDefinition Get(PulseTokenId id)
    {
        PulseTokenLibrarySO lib = Instance;
        if (lib != null && lib.tokens != null)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<PulseTokenId, PulseTokenDefinition>();
                for (int i = 0; i < lib.tokens.Count; i++)
                {
                    PulseTokenDefinition d = lib.tokens[i];
                    if (d == null || string.IsNullOrEmpty(d.id)) continue;
                    PulseTokenId parsed = PulseTokens.Parse(d.id);
                    if (parsed != PulseTokenId.Es) lookup[parsed] = d;
                }
            }
            if (lookup.TryGetValue(id, out PulseTokenDefinition found)) return found;
        }

        EnsureDefaults();
        if (defaults.TryGetValue(id, out PulseTokenDefinition def)) return def;
        return defaults[PulseTokenId.Es];
    }

    /// <summary>Kod varsayilanlari (Es haric butun tokenlar); editor araci bunu asset'e isler. Her cagri yeni kopyalar uretir.</summary>
    public static List<PulseTokenDefinition> GetDefaultDefinitions()
    {
        var list = new List<PulseTokenDefinition>();
        for (int i = 0; i < PulseTokens.All.Length; i++)
        {
            PulseTokenId id = PulseTokens.All[i];
            if (id == PulseTokenId.Es) continue;
            list.Add(BuildDefault(id));
        }
        return list;
    }

    private static void EnsureDefaults()
    {
        if (defaults != null) return;
        defaults = new Dictionary<PulseTokenId, PulseTokenDefinition>();
        for (int i = 0; i < PulseTokens.All.Length; i++)
        {
            PulseTokenId id = PulseTokens.All[i];
            defaults[id] = BuildDefault(id);
        }
    }

    private static PulseTokenDefinition BuildDefault(PulseTokenId id)
    {
        var d = new PulseTokenDefinition { id = id.ToString() };
        switch (id)
        {
            case PulseTokenId.Kivilcim:
                d.displayName = "Kıvılcım"; d.glyph = "K"; d.color = TempoUITheme.Cyan;
                d.heart = PulseHeartAffinity.Demon; d.rarity = ItemRarity.Nadir;
                d.value = 4f; d.conflictValue = 8f;
                d.description = "Vuruş +4 tempo kazandırır.";
                d.conflictDescription = "Çakışma: iki katı tempo (+8).";
                break;
            case PulseTokenId.Yarik:
                d.displayName = "Yarık"; d.glyph = "Y"; d.color = TempoUITheme.Violet;
                d.heart = PulseHeartAffinity.Demon; d.rarity = ItemRarity.Nadir;
                d.value = 2.5f; d.conflictValue = 7.5f;
                d.description = "Hedefe vuruş hasarının 2,5 katı kadar ek denge hasarı verir.";
                d.conflictDescription = "Çakışma: denge hasarı üç katına çıkar (7,5 kat).";
                break;
            case PulseTokenId.Patlama:
                d.displayName = "Patlama"; d.glyph = "P"; d.color = TempoUITheme.Crimson;
                d.heart = PulseHeartAffinity.Demon; d.rarity = ItemRarity.Nadir;
                d.value = 0.5f; d.radius = 1.6f; d.conflictRadius = 2.56f;
                d.description = "Hedefin 1,6 birim çevresindeki diğer düşmanlara hasarın %50'sini yayar.";
                d.conflictDescription = "Çakışma: patlama alanı 1,6 kat genişler, hasar aynı kalır.";
                break;
            case PulseTokenId.Kanatma:
                d.displayName = "Kanatma"; d.glyph = "Kn"; d.color = TempoUITheme.Crimson;
                d.heart = PulseHeartAffinity.Demon; d.rarity = ItemRarity.Destansi;
                d.value = 0.3f; d.ticks = 3; d.duration = 1.5f; d.conflictTicks = 5;
                d.description = "Hasarın %30'unu 1,5 saniyede 3 darbe olarak işletir.";
                d.conflictDescription = "Çakışma: iki ek kanama darbesi (5 darbe).";
                break;
            case PulseTokenId.Yanki:
                d.displayName = "Yankı"; d.glyph = "Yk"; d.color = TempoUITheme.VioletSoft;
                d.heart = PulseHeartAffinity.Demon; d.rarity = ItemRarity.Destansi;
                d.value = 0.4f; d.delay = 0.25f; d.echoCount = 1; d.conflictEchoCount = 2;
                d.description = "Vuruş 0,25 saniye sonra %40 hasarla tekrar eder.";
                d.conflictDescription = "Çakışma: ikinci bir yankı daha gelir.";
                break;
            case PulseTokenId.Aclik:
                d.displayName = "Açlık"; d.glyph = "A"; d.color = TempoUITheme.Crimson;
                d.heart = PulseHeartAffinity.Demon; d.rarity = ItemRarity.Efsanevi;
                d.value = 2f; d.conflictValue = 4f; d.restSteps = 1;
                d.description = "Oyuncuyu 2 can iyileştirir. Ateşledikten sonra 1 tur dinlenir.";
                d.conflictDescription = "Çakışma: iyileşme iki katına çıkar (4 can).";
                break;
            case PulseTokenId.Nefes:
                d.displayName = "Nefes"; d.glyph = "N"; d.color = TempoUITheme.Cyan;
                d.heart = PulseHeartAffinity.Human; d.rarity = ItemRarity.Destansi;
                d.value = 3f; d.conflictValue = 6f;
                d.description = "Oyuncuyu 3 can iyileştirir.";
                d.conflictDescription = "Çakışma: iyileşme iki katına çıkar (6 can).";
                break;
            case PulseTokenId.Durus:
                d.displayName = "Duruş"; d.glyph = "D"; d.color = TempoUITheme.VioletSoft;
                d.heart = PulseHeartAffinity.Human; d.rarity = ItemRarity.Destansi;
                d.value = 0.3f; d.duration = 6f; d.conflictValue = 0.6f;
                d.description = "Alacağın bir sonraki darbe %30 azalır (en çok 6 saniye bekler).";
                d.conflictDescription = "Çakışma: azaltma %60'a çıkar.";
                break;
            case PulseTokenId.Okuma:
                d.displayName = "Okuma"; d.glyph = "O"; d.color = TempoUITheme.Cyan;
                d.heart = PulseHeartAffinity.Human; d.rarity = ItemRarity.Efsanevi;
                d.value = 1.5f; d.conflictValue = 2f;
                d.description = "Bir sonraki parry penceresi %50 uzar.";
                d.conflictDescription = "Çakışma: pencere iki katına uzar.";
                break;
            case PulseTokenId.Sogukkanlilik:
                d.displayName = "Soğukkanlılık"; d.glyph = "S"; d.color = TempoUITheme.VioletSoft;
                d.heart = PulseHeartAffinity.Human; d.rarity = ItemRarity.Efsanevi;
                d.value = 2f; d.conflictValue = 4f; d.restSteps = 1;
                d.description = "Tempo düşüşünü 2 saniye dondurur. Ateşledikten sonra 1 tur dinlenir.";
                d.conflictDescription = "Çakışma: dondurma 4 saniyeye çıkar.";
                break;
            default:
                d.id = PulseTokenId.Es.ToString();
                d.displayName = "Es"; d.glyph = "–"; d.color = new Color(0.55f, 0.55f, 0.58f, 1f);
                d.heart = PulseHeartAffinity.Both;
                d.description = "Boş adım: bu vuruşta etki yok.";
                d.conflictDescription = string.Empty;
                break;
        }
        return d;
    }
}
