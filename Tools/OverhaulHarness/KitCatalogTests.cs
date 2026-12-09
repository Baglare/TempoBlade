using System;
using System.Collections.Generic;
using System.Linq;

// K20: kit katalogunun ortak sozlesmesi (silah -> kit eslemesi, her kitin tanimi, Yeminler, parametre gerekceleri).
// Kitlerin kendi kural testleri Kit<Ad>Tests.cs dosyalarindadir.
public static partial class Program
{
    private static readonly string[] KitNewIds =
    {
        WeaponKitCatalog.FayHatti, WeaponKitCatalog.KirikAkor, WeaponKitCatalog.IkizKiymik, WeaponKitCatalog.SonCinlama,
        WeaponKitCatalog.Dikilitas, WeaponKitCatalog.OndenGiden, WeaponKitCatalog.KalanIplik, WeaponKitCatalog.CokenYildiz,
        WeaponKitCatalog.BirbiriniArayan, WeaponKitCatalog.DogumPencesi, WeaponKitCatalog.AnneninKilici, WeaponKitCatalog.BabaninBoynuzu
    };

    private static void KitGroups()
    {
        Group("K20 katalog: silah -> kit eslemesi", KitCatalogMapping);
        Group("K20 katalog: kit tanimlarinin ortak sozlesmesi", KitCatalogContract);
        Group("K20 Fay Hatti", KitFayHattiTests);
        Group("K20 Kirik Akor", KitKirikAkorTests);
        Group("K20 Ikiz Kiymik", KitIkizKiymikTests);
        Group("K20 Son Cinlama", KitSonCinlamaTests);
        Group("K20 Dikilitas", KitDikilitasTests);
        Group("K20 Onden Giden", KitOndenGidenTests);
        Group("K20 Kalan Iplik", KitKalanIplikTests);
        Group("K20 Coken Yildiz", KitCokenYildizTests);
        Group("K20 Birbirini Arayan", KitBirbiriniArayanTests);
        Group("K20 Dogum Pencesi", KitDogumPencesiTests);
        Group("K20 Annenin Kilici (danisman taslagi)", KitAnneninKiliciTests);
        Group("K20 Babanin Boynuzu (danisman taslagi)", KitBabaninBoynuzuTests);
    }

    private static void KitCatalogMapping()
    {
        Eq("on alti silah kimligi", 16, WeaponIds.All.Length);
        Eq("kimlikler benzersiz", 16, WeaponIds.All.Distinct().Count());
        foreach (string id in WeaponIds.All)
        {
            string kit = WeaponKitCatalog.KitIdForWeapon(id);
            Check("silahin kiti var: " + id, !string.IsNullOrEmpty(kit) && WeaponKitCatalog.Get(kit) != null, "kit=" + kit);
        }
        Eq("on dort mekanik kimlik", 14, WeaponIds.All.Select(WeaponKitCatalog.KitIdForWeapon).Distinct().Count());
        Eq("katalog listesi on dort", 14, WeaponKitCatalog.AllKitIds.Distinct().Count());
        Eq("Annenin Kilici: Alinan ve Verilen ayni kit", WeaponKitCatalog.KitIdForWeapon(WeaponIds.AnneninKiliciAlinan),
            WeaponKitCatalog.KitIdForWeapon(WeaponIds.AnneninKiliciVerilen));
        Eq("Babanin Boynuzu: Alinan ve Verilen ayni kit", WeaponKitCatalog.KitIdForWeapon(WeaponIds.BabaninBoynuzuAlinan),
            WeaponKitCatalog.KitIdForWeapon(WeaponIds.BabaninBoynuzuVerilen));
        Eq("mevcut kit korunur: Yetim Celik", WeaponKitCatalog.SwordRhythm, WeaponKitCatalog.KitIdForWeapon(WeaponIds.YetimCelik));
        Eq("mevcut kit korunur: Igne", WeaponKitCatalog.DaggerSeam, WeaponKitCatalog.KitIdForWeapon(WeaponIds.Igne));
        // Yanlis atamalar kalkti: kilic turundeki oteki silahlar Yetim Celik'in kitini, Ikiz Kiymik Igne'nin kitini kullanmaz.
        foreach (string id in WeaponIds.All)
        {
            if (id == WeaponIds.YetimCelik || id == WeaponIds.Igne) continue;
            string kit = WeaponKitCatalog.KitIdForWeapon(id);
            Check("baska silah mevcut iki kiti odunc almaz: " + id, kit != WeaponKitCatalog.SwordRhythm && kit != WeaponKitCatalog.DaggerSeam, kit);
        }
        Eq("bilinmeyen silah kimligi kit vermez (kilica dusmez)", string.Empty, WeaponKitCatalog.KitIdForWeapon("w_bilinmeyen"));
        Eq("bos kimlik kit vermez", string.Empty, WeaponKitCatalog.KitIdForWeapon(string.Empty));
        Eq("null kimlik kit vermez", string.Empty, WeaponKitCatalog.KitIdForWeapon(null));
        Check("bilinmeyen kit kimligi tanim vermez", WeaponKitCatalog.Get("yok_boyle_kit") == null && WeaponKitCatalog.Get(null) == null);
    }

    private static void KitCatalogContract()
    {
        string[] axes = { SkillTreeIds.Parry, SkillTreeIds.Dash, SkillTreeIds.Cadence, SkillTreeIds.Overdrive, SkillTreeIds.Human, SkillTreeIds.Demon };
        var allOaths = new HashSet<string>();
        foreach (string kitId in KitNewIds)
        {
            WeaponKitDef d = WeaponKitCatalog.Get(kitId);
            if (d == null) { Check("tanim var: " + kitId, false); continue; }
            Eq("kimlik tutarli: " + kitId, kitId, d.kitId);
            Check("Akort adi ve aciklamasi: " + kitId, Filled(d.akortName) && Filled(d.akortDescription));
            Check("Ses adi ve aciklamasi: " + kitId, Filled(d.sesName) && Filled(d.sesDescription));
            Check("aktif yetenek adi ve aciklamasi: " + kitId, Filled(d.abilityName) && Filled(d.abilityDescription));
            Check("Aclik adi ve aciklamasi: " + kitId, Filled(d.mythicName) && Filled(d.mythicDescription));
            Check("yetenek beklemesi makul (6-30 sn): " + kitId, d.abilityCooldown >= 6f && d.abilityCooldown <= 30f, "bekleme=" + d.abilityCooldown);
            Eq("uc Yemin: " + kitId, 3, d.oaths.Length);
            Eq("Yeminler uc ayri eksende: " + kitId, d.oaths.Length, d.oaths.Select(o => o.axisId).Distinct().Count());
            foreach (KitOathDef o in d.oaths)
            {
                Check("Yemin kimligi kit onekli: " + o.id, o.id != null && o.id.StartsWith(kitId + "_oath_", StringComparison.Ordinal));
                Check("Yemin kimligi butun kitlerde benzersiz: " + o.id, allOaths.Add(o.id));
                Check("Yemin adi ve aciklamasi: " + o.id, Filled(o.displayName) && Filled(o.description));
                Check("Yemin ekseni gecerli: " + o.id, axes.Contains(o.axisId), "eksen=" + o.axisId);
            }
            int n = 0;
            foreach (KeyValuePair<string, float> p in d.Parameters)
            {
                n++;
                Check("parametre gerekceli: " + kitId + "." + p.Key, Filled(d.RationaleOf(p.Key)));
                Check("parametre sonlu: " + kitId + "." + p.Key, !float.IsNaN(p.Value) && !float.IsInfinity(p.Value));
            }
            Check("sayisal baslangic degerleri tanimda: " + kitId, n >= 6, "parametre=" + n);
        }
        Check("ebeveyn kitleri danisman taslagi isaretli", WeaponKitCatalog.Get(WeaponKitCatalog.AnneninKilici).advisorDraft
            && WeaponKitCatalog.Get(WeaponKitCatalog.BabaninBoynuzu).advisorDraft);
        // Mevcut iki kit: eski Yemin kimlikleri ve metin yolu aynen durur.
        Check("mevcut kitler eski metin yolunda", WeaponKitCatalog.Get(WeaponKitCatalog.SwordRhythm).legacyTexts
            && WeaponKitCatalog.Get(WeaponKitCatalog.DaggerSeam).legacyTexts);
        bool threw = false;
        try { WeaponKitCatalog.Get(WeaponKitCatalog.SwordRhythm).Require("yok_boyle_parametre"); }
        catch (InvalidOperationException) { threw = true; }
        Check("tanimsiz zorunlu parametre sessizce varsayilana dusmez", threw);
    }

    private static bool Filled(string s) { return !string.IsNullOrWhiteSpace(s); }
}
