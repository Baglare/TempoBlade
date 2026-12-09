using System;
using System.Collections.Generic;

/// <summary>Bir Yemin seceneginin saf tanimi (WeaponKitSO.OathOption'in Unity'siz karsiligi).</summary>
public sealed class KitOathDef
{
    public string id;
    public string displayName;
    public string description;
    /// <summary>Yeminin baglandigi skill tree ekseni (parry, dash, cadence, overdrive, demon ...).</summary>
    public string axisId;

    public KitOathDef(string id, string displayName, string axisId, string description)
    {
        this.id = id;
        this.displayName = displayName;
        this.axisId = axisId;
        this.description = description;
    }
}

/// <summary>
/// Bir silah kitinin saf tanimi (K20): katman adlari ve aciklamalari, aktif yetenek, Yeminler ve BUTUN sayisal baslangic
/// degerleri. Davranis kodu sayi tasimaz; her sayi burada bir anahtarla durur (WeaponKitSO ayni anahtari ezebilir).
/// Sayilar ilk uygulama degeridir, nihai denge onayi degildir.
/// </summary>
public sealed class WeaponKitDef
{
    public string kitId;

    public string akortName = string.Empty;
    public string akortDescription = string.Empty;
    public string sesName = string.Empty;
    public string sesDescription = string.Empty;
    public string abilityName = string.Empty;
    public string abilityDescription = string.Empty;
    public float abilityCooldown = 12f;
    public string mythicName = string.Empty;
    public string mythicDescription = string.Empty;

    public KitOathDef[] oaths = new KitOathDef[0];

    /// <summary>Danisman taslagi (ebeveyn silahlari): calisir prototip, kullanici karari degil.</summary>
    public bool advisorDraft;

    /// <summary>Metinleri eski kod yolundan gelen kit (Yetim Celik, Igne): WeaponKitDefaults kendi metnini kullanir.</summary>
    public bool legacyTexts;

    private readonly Dictionary<string, float> parameters = new Dictionary<string, float>();
    private readonly Dictionary<string, string> rationale = new Dictionary<string, string>();

    public WeaponKitDef(string kitId) { this.kitId = kitId; }

    /// <summary>Baslangic degeri tanimlar. why: degerin gerekcesi (rapora ve denge incelemesine gider).</summary>
    public WeaponKitDef Param(string key, float value, string why)
    {
        parameters[key] = value;
        rationale[key] = why ?? string.Empty;
        return this;
    }

    public bool Has(string key) { return key != null && parameters.ContainsKey(key); }

    public float Get(string key, float fallback)
    {
        float v;
        return key != null && parameters.TryGetValue(key, out v) ? v : fallback;
    }

    /// <summary>Tanimli olmasi ZORUNLU parametre: eksikse hata firlatir (sessiz varsayilan yok).</summary>
    public float Require(string key)
    {
        float v;
        if (key == null || !parameters.TryGetValue(key, out v))
            throw new InvalidOperationException("Kit '" + kitId + "' parametresi tanimli degil: " + key);
        return v;
    }

    public IEnumerable<KeyValuePair<string, float>> Parameters { get { return parameters; } }
    public string RationaleOf(string key) { string s; return key != null && rationale.TryGetValue(key, out s) ? s : string.Empty; }

    public KitOathDef FindOath(string oathId)
    {
        if (string.IsNullOrEmpty(oathId)) return null;
        for (int i = 0; i < oaths.Length; i++) if (oaths[i] != null && oaths[i].id == oathId) return oaths[i];
        return null;
    }
}

/// <summary>
/// K20: silah -> kit eslemesi ve kit tanimlarinin tek kaydi. Esleme silahin kalici kimligiyle (WeaponIds, K22) yapilir;
/// silah turu ya da gorunen ad kit secmez. Bilinmeyen silah ya da kit SESSIZCE kilica dusmez: kit yoktur ve cagiran
/// uyari yazar. Ebeveyn silahlarinin Alinan ve Verilen varyantlari ayni kiti kullanir (mekanik esitlik).
/// </summary>
public static class WeaponKitCatalog
{
    public const string SwordRhythm = "sword_rhythm";   // Yetim Celik
    public const string DaggerSeam = "dagger_seam";     // Igne
    public const string FayHatti = "fay_hatti";
    public const string KirikAkor = "kirik_akor";
    public const string IkizKiymik = "ikiz_kiymik";
    public const string SonCinlama = "son_cinlama";
    public const string Dikilitas = "dikilitas";
    public const string OndenGiden = "onden_giden";
    public const string KalanIplik = "kalan_iplik";
    public const string CokenYildiz = "coken_yildiz";
    public const string BirbiriniArayan = "birbirini_arayan";
    public const string DogumPencesi = "dogum_pencesi";
    public const string AnneninKilici = "annenin_kilici";
    public const string BabaninBoynuzu = "babanin_boynuzu";

    /// <summary>On dort mekanik kimlik (iki mevcut + on iki yeni).</summary>
    public static readonly string[] AllKitIds =
    {
        SwordRhythm, DaggerSeam, FayHatti, KirikAkor, IkizKiymik, SonCinlama, Dikilitas, OndenGiden, KalanIplik, CokenYildiz,
        BirbiriniArayan, DogumPencesi, AnneninKilici, BabaninBoynuzu
    };

    private static Dictionary<string, WeaponKitDef> defs;

    /// <summary>Silahin kalici kimliginden kit kimligi; bilinmeyen kimlik icin bos (kit yok).</summary>
    public static string KitIdForWeapon(string weaponId)
    {
        switch (weaponId)
        {
            case WeaponIds.YetimCelik: return SwordRhythm;
            case WeaponIds.Igne: return DaggerSeam;
            case WeaponIds.FayHatti: return FayHatti;
            case WeaponIds.KirikAkor: return KirikAkor;
            case WeaponIds.IkizKiymik: return IkizKiymik;
            case WeaponIds.SonCinlama: return SonCinlama;
            case WeaponIds.Dikilitas: return Dikilitas;
            case WeaponIds.OndenGiden: return OndenGiden;
            case WeaponIds.KalanIplik: return KalanIplik;
            case WeaponIds.CokenYildiz: return CokenYildiz;
            case WeaponIds.BirbiriniArayan: return BirbiriniArayan;
            case WeaponIds.DogumPencesi: return DogumPencesi;
            case WeaponIds.AnneninKiliciAlinan:
            case WeaponIds.AnneninKiliciVerilen: return AnneninKilici;
            case WeaponIds.BabaninBoynuzuAlinan:
            case WeaponIds.BabaninBoynuzuVerilen: return BabaninBoynuzu;
            default: return string.Empty;
        }
    }

    /// <summary>Kit tanimi; bilinmeyen kimlik icin null.</summary>
    public static WeaponKitDef Get(string kitId)
    {
        if (string.IsNullOrEmpty(kitId)) return null;
        if (defs == null) defs = Build();
        WeaponKitDef d;
        return defs.TryGetValue(kitId, out d) ? d : null;
    }

    public static WeaponKitDef ForWeapon(string weaponId) { return Get(KitIdForWeapon(weaponId)); }

    private static Dictionary<string, WeaponKitDef> Build()
    {
        var map = new Dictionary<string, WeaponKitDef>();
        Add(map, new WeaponKitDef(SwordRhythm) { legacyTexts = true, abilityName = "Kanon", abilityCooldown = 14f });
        Add(map, new WeaponKitDef(DaggerSeam) { legacyTexts = true, abilityName = "Sök", abilityCooldown = 12f });
        Add(map, FayHattiKitDef.Build());
        Add(map, KirikAkorKitDef.Build());
        Add(map, IkizKiymikKitDef.Build());
        Add(map, SonCinlamaKitDef.Build());
        Add(map, DikilitasKitDef.Build());
        Add(map, OndenGidenKitDef.Build());
        Add(map, KalanIplikKitDef.Build());
        Add(map, CokenYildizKitDef.Build());
        Add(map, BirbiriniArayanKitDef.Build());
        Add(map, DogumPencesiKitDef.Build());
        Add(map, AnneninKiliciKitDef.Build());
        Add(map, BabaninBoynuzuKitDef.Build());
        return map;
    }

    private static void Add(Dictionary<string, WeaponKitDef> map, WeaponKitDef def)
    {
        if (def == null || string.IsNullOrEmpty(def.kitId))
            throw new InvalidOperationException("Kit tanimi kimliksiz.");
        if (map.ContainsKey(def.kitId))
            throw new InvalidOperationException("Kit kimligi iki kez tanimli: " + def.kitId);
        map[def.kitId] = def;
    }
}
