using System.Collections.Generic;

/// <summary>Bir nadirlik katmaninin oyuncuya gorunen metni (kod varsayilani ya da WeaponKitSO'dan).</summary>
public struct KitLayerText
{
    /// <summary>Katman adi: Akort / Ses / Yemin / Açlık (Normal icin Çelik).</summary>
    public string layerName;
    /// <summary>Gucun adi (Akort/Ses/Mitik adi; Efsanevi'de "Yemin").</summary>
    public string title;
    public string description;
    /// <summary>Yalniz Efsanevi: aktif yetenek adi ve aciklamasi (digerlerinde bos).</summary>
    public string abilityName;
    public string abilityDescription;
}

/// <summary>
/// Silah kitlerinin kod varsayilanlari: kit kimligi, katman adlari/aciklamalari, yeminler. WeaponKitSO yoksa (ya da alani bossa)
/// bunlar kullanilir; demirci arayuzu ve editor kurulum araci da buradan okuyabilir. Saf veri, sahne bagimliligi yok.
/// </summary>
public static class WeaponKitDefaults
{
    public const string SwordKitId = "sword_rhythm";
    public const string DaggerKitId = "dagger_seam";

    public const string SwordOathParry = "sword_oath_parry";
    public const string SwordOathCadence = "sword_oath_cadence";
    public const string DaggerOathDash = "dagger_oath_dash";
    public const string DaggerOathCadence = "dagger_oath_cadence";

    public const float SwordAbilityCooldown = 14f;
    public const float DaggerAbilityCooldown = 12f;

    // ───────────── K20: silaha gore okuma (arayuz bunlari kullanir) ─────────────
    // Kit, silahin kalici kimliginden gelir (WeaponKitCatalog). Tur tabanli eski yontemler yalniz mevcut iki kitin
    // metin yolu ve editor kurulum araci icin durur; yeni kod silah alan asiri yuklemeleri cagirir.

    /// <summary>Silahin kit kimligi (kit yoksa bos).</summary>
    public static string KitIdOf(WeaponSO weapon)
    {
        return weapon != null ? WeaponKitCatalog.KitIdForWeapon(weapon.weaponId) : string.Empty;
    }

    /// <summary>Silaha bagli kit verisi, yalniz bu silahin kitine aitse (yanlis baglanmis veri yok sayilir).</summary>
    public static WeaponKitSO DataOf(WeaponSO weapon)
    {
        if (weapon == null || weapon.kit == null) return null;
        string kitId = KitIdOf(weapon);
        return !string.IsNullOrEmpty(kitId) && weapon.kit.kitId == kitId ? weapon.kit : null; // kitsiz silah, bos kimlikli veriyle eslesmez
    }

    private static WeaponType LegacyType(string kitId)
    {
        return kitId == SwordKitId ? WeaponType.Sword : (kitId == DaggerKitId ? WeaponType.DualBlades : WeaponType.Unknown);
    }

    public static string GetAbilityName(WeaponSO weapon)
    {
        WeaponKitSO so = DataOf(weapon);
        if (so != null && !string.IsNullOrEmpty(so.abilityName)) return so.abilityName;
        WeaponKitDef def = WeaponKitCatalog.Get(KitIdOf(weapon));
        return def != null ? def.abilityName : string.Empty;
    }

    public static float GetAbilityCooldown(WeaponSO weapon)
    {
        WeaponKitSO so = DataOf(weapon);
        if (so != null && so.abilityCooldown > 0f) return so.abilityCooldown;
        WeaponKitDef def = WeaponKitCatalog.Get(KitIdOf(weapon));
        return def != null ? def.abilityCooldown : 0f;
    }

    /// <summary>Silahin Yemin secenekleri: kit verisinde varsa o, yoksa kit tanimi. Kitsiz silahta bos liste.</summary>
    public static List<OathOption> GetOaths(WeaponSO weapon)
    {
        string id = KitIdOf(weapon);
        WeaponKitDef def = WeaponKitCatalog.Get(id);
        if (def == null) return new List<OathOption>();
        WeaponKitSO so = DataOf(weapon);
        if (def.legacyTexts) return GetOaths(so, LegacyType(id));
        if (so != null && so.oaths != null && so.oaths.Count > 0) return new List<OathOption>(so.oaths);
        var list = new List<OathOption>(def.oaths.Length);
        for (int i = 0; i < def.oaths.Length; i++)
        {
            KitOathDef o = def.oaths[i];
            list.Add(new OathOption { id = o.id, displayName = o.displayName, description = o.description, axisId = o.axisId });
        }
        return list;
    }

    /// <summary>Silahin, verilen nadirligin actigi katman metni. Kitsiz silahta yalniz katman adi dolar.</summary>
    public static KitLayerText GetLayerText(WeaponSO weapon, WeaponRarity rarity)
    {
        string id = KitIdOf(weapon);
        WeaponKitDef def = WeaponKitCatalog.Get(id);
        WeaponKitSO so = DataOf(weapon);
        if (def != null && def.legacyTexts) return GetLayerText(so, LegacyType(id), rarity);

        var t = new KitLayerText
        {
            layerName = WeaponRarityRules.GetLayerName(rarity),
            title = string.Empty, description = string.Empty, abilityName = string.Empty, abilityDescription = string.Empty
        };
        if (def == null) return t;
        switch (rarity)
        {
            case WeaponRarity.Nadir:
                t.title = Pick(so != null ? so.akortName : null, def.akortName);
                t.description = Pick(so != null ? so.akortDescription : null, def.akortDescription);
                break;
            case WeaponRarity.Destansi:
                t.title = Pick(so != null ? so.sesName : null, def.sesName);
                t.description = Pick(so != null ? so.sesDescription : null, def.sesDescription);
                break;
            case WeaponRarity.Efsanevi:
                t.title = "Yemin";
                t.description = "Silaha özgü bir Yemin seç.";
                t.abilityName = Pick(so != null ? so.abilityName : null, def.abilityName);
                t.abilityDescription = Pick(so != null ? so.abilityDescription : null, def.abilityDescription);
                break;
            case WeaponRarity.Mitik:
                t.title = Pick(so != null ? so.mythicName : null, def.mythicName);
                t.description = Pick(so != null ? so.mythicDescription : null, def.mythicDescription);
                break;
        }
        return t;
    }

    private static string Pick(string overrideText, string fallback)
    {
        return !string.IsNullOrEmpty(overrideText) ? overrideText : (fallback ?? string.Empty);
    }

    /// <summary>Silah turunun varsayilan kiti: Sword -> sword_rhythm, DualBlades/DualSwords -> dagger_seam, digerleri bos.</summary>
    public static string GetKitId(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Sword: return SwordKitId;
            case WeaponType.DualBlades:
            case WeaponType.DualSwords: return DaggerKitId;
            default: return string.Empty;
        }
    }

    public static string GetAbilityName(WeaponType type)
    {
        string id = GetKitId(type);
        return id == SwordKitId ? "Kanon" : (id == DaggerKitId ? "Sök" : string.Empty);
    }

    public static float GetAbilityCooldown(WeaponType type)
    {
        string id = GetKitId(type);
        return id == SwordKitId ? SwordAbilityCooldown : DaggerAbilityCooldown;
    }

    /// <summary>Silah turunun varsayilan yeminleri (yeni liste; bos kit icin bos).</summary>
    public static List<OathOption> GetOaths(WeaponType type)
    {
        var list = new List<OathOption>();
        string id = GetKitId(type);
        if (id == SwordKitId)
        {
            list.Add(new OathOption
            {
                id = SwordOathParry, displayName = "Söz Kesmem", axisId = "parry",
                description = "Başarılı savuşturma akort zincirini bozmaz; sonraki isabet 1,2 sn içinde otomatik akortlu sayılır."
            });
            list.Add(new OathOption
            {
                id = SwordOathCadence, displayName = "Nakarat", axisId = "cadence",
                description = "Akort zinciri 4'ün katına ulaşınca bir sonraki saldırı son kullanılan kalıbın vurgusunu notasız tekrarlar."
            });
        }
        else if (id == DaggerKitId)
        {
            list.Add(new OathOption
            {
                id = DaggerOathDash, displayName = "Makas", axisId = "dash",
                description = "Atılmanla bir dikişi kesmek atılma bekleme süresini sıfırlar (dikiş başına 1 sn)."
            });
            list.Add(new OathOption
            {
                id = DaggerOathCadence, displayName = "Teyel", axisId = "cadence",
                description = "Dikişli düşmana vurgulu vuruş hasarının %50'sini yansıtır ve diğer düğümlere vuruş hasarı kadar denge hasarı verir."
            });
        }
        return list;
    }

    /// <summary>Kit verisinde yemin varsa onu, yoksa tur varsayilanini dondurur.</summary>
    public static List<OathOption> GetOaths(WeaponKitSO kit, WeaponType type)
    {
        if (kit != null && kit.oaths != null && kit.oaths.Count > 0)
            return new List<OathOption>(kit.oaths);
        return GetOaths(type);
    }

    /// <summary>Nadirligin actigi katmanin varsayilan metni. Normal ve kitsiz turler icin bos aciklama.</summary>
    public static KitLayerText GetLayerText(WeaponType type, WeaponRarity rarity)
    {
        return GetLayerText(null, type, rarity);
    }

    /// <summary>Kit verisindeki dolu alanlar kod varsayilaninin yerine gecer.</summary>
    public static KitLayerText GetLayerText(WeaponKitSO kit, WeaponType type, WeaponRarity rarity)
    {
        string id = kit != null && !string.IsNullOrEmpty(kit.kitId) ? kit.kitId : GetKitId(type);
        var t = new KitLayerText
        {
            layerName = WeaponRarityRules.GetLayerName(rarity),
            title = string.Empty, description = string.Empty, abilityName = string.Empty, abilityDescription = string.Empty
        };

        bool sword = id == SwordKitId;
        bool dagger = id == DaggerKitId;
        if (!sword && !dagger && kit == null) return t;

        switch (rarity)
        {
            case WeaponRarity.Nadir:
                t.title = sword ? "Akort" : (dagger ? "Dikiş" : string.Empty);
                t.description = sword
                    ? "Son iki isabetinin aralığını hatırlar. Sonraki isabet aynı aralıkta (±%18) gelirse akortlu olur: +%60 denge hasarı, +3 tempo; zincir uzar. Iskalama ya da bozuk aralık zinciri sıfırlar."
                    : (dagger ? "1,5 sn içinde iki farklı saldırıyla iki farklı düşmana (ya da aynı düşmana ters yönlerden) vurursan aralarına 4 sn'lik bir dikiş atılır; vuruş hasarının %25'i diğer düğümlere yansır."
                              : string.Empty);
                if (kit != null)
                {
                    if (!string.IsNullOrEmpty(kit.akortName)) t.title = kit.akortName;
                    if (!string.IsNullOrEmpty(kit.akortDescription)) t.description = kit.akortDescription;
                }
                break;
            case WeaponRarity.Destansi:
                t.title = sword ? "Yankı" : (dagger ? "Gergin İp" : string.Empty);
                t.description = sword
                    ? "T2+: akortlu isabet ileri 120°'lik kısa bir yay dalgası gönderir (hasarın %35'i). T3: tolerans iki katına çıkar ve her akortlu isabet tempo düşüşünü 1 sn dondurur."
                    : (dagger ? "T2+: yansıyan hasar %40. T3: atılma yolun bir dikişi keserse dikiş sıkılır; düğümler merkeze 1 birim çekilir ve 0,35 sn sendeler."
                              : string.Empty);
                if (kit != null)
                {
                    if (!string.IsNullOrEmpty(kit.sesName)) t.title = kit.sesName;
                    if (!string.IsNullOrEmpty(kit.sesDescription)) t.description = kit.sesDescription;
                }
                break;
            case WeaponRarity.Efsanevi:
                t.title = "Yemin";
                t.description = "Silaha özgü bir Yemin seç.";
                t.abilityName = GetAbilityName(type);
                t.abilityDescription = sword
                    ? "Sonraki 3 saldırını (ya da 5 sn) kaydeder; hayaletin her saldırını 1,5 sn sonra aynı yerden, hasarın %60'ıyla tekrarlar."
                    : (dagger ? "Bütün dikişleri söker: her dikişli düşman, dikişten yansıyan toplam hasarın %50'sini yer; düğüm başına +4 tempo."
                              : string.Empty);
                if (kit != null)
                {
                    if (!string.IsNullOrEmpty(kit.abilityName)) t.abilityName = kit.abilityName;
                    if (!string.IsNullOrEmpty(kit.abilityDescription)) t.abilityDescription = kit.abilityDescription;
                }
                break;
            case WeaponRarity.Mitik:
                t.title = sword ? "Bitmeyen Ölçü" : (dagger ? "Mekik" : string.Empty);
                t.description = sword
                    ? "Akort zinciri 6 ve üstündeyken vurgudan sonra nota hafızası sıfırlanmaz. Zincir 6'nın altına inince yalnız bu güç kapanır."
                    : (dagger ? "3 düğümlü bir dikiş varken atılmanla dikişi kesmek saldırı sayılır: dikişteki her düşman silahın vuruş hasarının %80'ini alır. Dikiş başına 1 sn bekleme."
                              : string.Empty);
                if (kit != null)
                {
                    if (!string.IsNullOrEmpty(kit.mythicName)) t.title = kit.mythicName;
                    if (!string.IsNullOrEmpty(kit.mythicDescription)) t.description = kit.mythicDescription;
                }
                break;
        }
        return t;
    }
}
