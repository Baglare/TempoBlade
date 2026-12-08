using System;
using System.Collections.Generic;

// Mimari bulgu duzeltmeleri, Ilerleme hatti (kaynak kod incelemesi 2026-12-07): K29 demirci tas hesabi, K06 armagan esitlemesi.
public static partial class Program
{
    // ───────────────────────── K29 ─────────────────────────

    /// <summary>Beklenen tas: kalan yuzde puani / tas basina puan, yukari yuvarlanir (sayilar koddaki sabitlerden).</summary>
    private static int ExpectedStones(float baseChance, float bonus)
    {
        int basePct = (int)Math.Round(baseChance * 100.0);
        int bonusPct = basePct > 0 ? (int)Math.Round(bonus * 100.0) : 0;
        int left = 100 - basePct - bonusPct;
        return left <= 0 ? 0 : (left + WeaponUpgradeRules.StoneBonusPercent - 1) / WeaponUpgradeRules.StoneBonusPercent;
    }

    private static void MimariIlerlemeTas()
    {
        var pull = new IliskiSaveState { doorframeChoice = 1 };
        float bonus = IliskiRules.SmithSuccessBonus(pull);
        Check("Demirci bonusu tanimli (eli cekme karari)", bonus > 0f, "bonus=" + bonus);
        Eq("karar yokken bonus 0", 0f, IliskiRules.SmithSuccessBonus(new IliskiSaveState()));

        // Uyandirma tabanlari tablodan: Nadir -> Destansi ve Efsanevi -> Mitik (incelemedeki iki ornek).
        float toDestansi = WeaponUpgradeRules.GetAwakenBaseChance(WeaponRarity.Nadir);
        float toMitik = WeaponUpgradeRules.GetAwakenBaseChance(WeaponRarity.Efsanevi);
        int oldDestansi = WeaponUpgradeRules.StonesNeededFor100(toDestansi);
        int oldMitik = WeaponUpgradeRules.StonesNeededFor100(toMitik);
        int newDestansi = WeaponProgressionService.StonesNeededFor100(toDestansi, bonus);
        int newMitik = WeaponProgressionService.StonesNeededFor100(toMitik, bonus);
        Eq("Destansi uyandirma + bonus: gereken tas", ExpectedStones(toDestansi, bonus), newDestansi);
        Eq("Mitik uyandirma + bonus: gereken tas", ExpectedStones(toMitik, bonus), newMitik);
        Check("Destansi: bonus bir tas eksiltir (eski " + oldDestansi + ", yeni " + newDestansi + ")", newDestansi == oldDestansi - 1);
        Check("Mitik: bonus bir tas eksiltir (eski " + oldMitik + ", yeni " + newMitik + ")", newMitik == oldMitik - 1);
        Eq("Destansi: gereken tasla sans kesin", 1f, WeaponProgressionService.GetEffectiveSuccessChance(toDestansi, newDestansi, bonus));
        Check("Destansi: bir eksik tasla kesin degil", WeaponProgressionService.GetEffectiveSuccessChance(toDestansi, newDestansi - 1, bonus) < 1f);
        // Eski hata: taahhut siniri bonussuz sayidan geliyordu; fazladan tas sansi artirmadan harcaniyordu.
        Eq("fazla tas sansi degistirmez (eski sinirdaki tas bosa giderdi)",
            WeaponProgressionService.GetEffectiveSuccessChance(toDestansi, newDestansi, bonus),
            WeaponProgressionService.GetEffectiveSuccessChance(toDestansi, oldDestansi, bonus));

        float[] bases = { 0f, 0.05f, 0.1f, 0.25f, 0.33f, 0.45f, 0.5f, 0.6f, 0.75f, 0.9f, 0.95f, 0.96f, 1f };
        bool reaches = true, minimal = true, same0 = true, never = true, expected = true;
        string bad = "";
        foreach (float b in bases)
        {
            int n = WeaponProgressionService.StonesNeededFor100(b, bonus);
            if (WeaponProgressionService.GetEffectiveSuccessChance(b, n, bonus) < 1f) { reaches = false; bad += " ulasmaz:" + b; }
            if (n > 0 && WeaponProgressionService.GetEffectiveSuccessChance(b, n - 1, bonus) >= 1f) { minimal = false; bad += " asgari degil:" + b; }
            if (n > WeaponUpgradeRules.StonesNeededFor100(b)) { never = false; bad += " artti:" + b; }
            if (n != ExpectedStones(b, bonus)) { expected = false; bad += " beklenen " + ExpectedStones(b, bonus) + " gelen " + n + ":" + b; }
            if (WeaponProgressionService.StonesNeededFor100(b, 0f) != WeaponUpgradeRules.StonesNeededFor100(b)) { same0 = false; bad += " bonussuz farkli:" + b; }
            for (int s = 0; s <= 12; s++)
                if (WeaponProgressionService.GetEffectiveSuccessChance(b, s, 0f) != WeaponUpgradeRules.GetSuccessChance(b, s)) { same0 = false; bad += " sans farkli:" + b + "/" + s; }
        }
        Check("bonuslu gereken tas her tabanda %100'e ulasir", reaches, bad);
        Check("bonuslu gereken tas her tabanda asgari", minimal, bad);
        Check("bonuslu gereken tas beklenen sayi (kalan puan / tas puani)", expected, bad);
        Check("bonus gereken tasi hic artirmaz", never, bad);
        Check("bonus yokken sans ve gereken tas WeaponUpgradeRules ile ayni", same0, bad);

        Check("ara deger: taban + tas + bonus toplanir", Near(WeaponProgressionService.GetEffectiveSuccessChance(0.45f, 2, bonus),
            0.45f + 2 * WeaponUpgradeRules.StoneBonusPercent / 100f + bonus));
        Eq("sifir sansa bonus eklenmez (onceki davranis)", 0f, WeaponProgressionService.GetEffectiveSuccessChance(0f, 0, bonus));
        Eq("tavan 1", 1f, WeaponProgressionService.GetEffectiveSuccessChance(0.99f, 3, bonus));
        Eq("taban zaten %100: tas gerekmez", 0, WeaponProgressionService.StonesNeededFor100(1f, bonus));
    }

    // ───────────────────────── K06 ─────────────────────────

    private sealed class FakeBoon
    {
        public BoonId id;
        public BoonRarity rarity;
        public int counter; // ornege ait durum (sayac, bekleyen etki) yerine
    }

    private static void MimariIlerlemeArmagan()
    {
        var owned = new Dictionary<BoonId, BoonRarity>();
        var live = new List<FakeBoon>();
        var kept = new List<FakeBoon>();
        int created = 0;
        Func<BoonId, BoonRarity, FakeBoon> create = (id, r) => { created++; return new FakeBoon { id = id, rarity = r }; };
        Action sync = () => SealBoonSync.Reconcile(live, owned, b => b.id, b => b.rarity, create, kept);

        owned[BoonId.AsiliAn] = BoonRarity.Siradan;
        owned[BoonId.Kutle] = BoonRarity.Nadir;
        sync();
        Check("ilk kurulum: iki ornek, korunan yok", live.Count == 2 && kept.Count == 0 && created == 2);
        FakeBoon asili = live[0], kutle = live[1];
        asili.counter = 7;
        kutle.counter = 3;

        // Yeni armagan: eskilerin ornegi ve durumu kalir.
        owned[BoonId.GecikmisSes] = BoonRarity.Siradan;
        sync();
        Check("yeni armagan: yalniz bir ornek kuruldu", created == 3 && live.Count == 3);
        Check("yeni armagan: eski ornekler ayni nesne", ReferenceEquals(live[0], asili) && ReferenceEquals(live[1], kutle));
        Check("yeni armagan: eski durum korundu", live[0].counter == 7 && live[1].counter == 3);
        Check("yeni armagan: korunan listesi yalniz eskiler", kept.Count == 2 && kept.Contains(asili) && kept.Contains(kutle));
        Check("sira sahiplik sirasi", live[0].id == BoonId.AsiliAn && live[1].id == BoonId.Kutle && live[2].id == BoonId.GecikmisSes);
        FakeBoon ses = live[2];
        ses.counter = 5;

        // Derinlestirme: yalniz nadirligi degisen yeniden kurulur.
        owned[BoonId.Kutle] = BoonRarity.Destansi;
        sync();
        Check("derinlestirme: yalniz bir ornek kuruldu", created == 4 && live.Count == 3);
        Check("derinlestirme: degisen armagan taze ornek", !ReferenceEquals(live[1], kutle) && live[1].rarity == BoonRarity.Destansi && live[1].counter == 0);
        Check("derinlestirme: digerleri ayni nesne ve durum", ReferenceEquals(live[0], asili) && ReferenceEquals(live[2], ses) && asili.counter == 7 && ses.counter == 5);
        Check("derinlestirme: degisen korunanlarda degil", kept.Count == 2 && !kept.Contains(live[1]) && !kept.Contains(kutle));

        // Degisiklik yokken hicbir sey yeniden kurulmaz.
        sync();
        Check("degisiklik yok: ornek kurulmaz, hepsi korunur", created == 4 && kept.Count == 3);

        // Kaldirma ve tam sifirlama (yeni kosu).
        owned.Remove(BoonId.AsiliAn);
        sync();
        Check("kaldirilan armagan listeden duser", live.Count == 2 && !live.Contains(asili) && !kept.Contains(asili) && created == 4);
        owned.Clear();
        sync();
        Check("yeni kosu: butun ornekler duser", live.Count == 0 && kept.Count == 0);
        owned[BoonId.GecikmisSes] = BoonRarity.Siradan;
        sync();
        Check("sifirlamadan sonra ayni armagan taze ornek alir", live.Count == 1 && !ReferenceEquals(live[0], ses) && live[0].counter == 0 && created == 5);

        // Davranisi olmayan kimlik (Create null doner) listeye girmez.
        var none = new List<FakeBoon>();
        SealBoonSync.Reconcile(none, owned, b => b.id, b => b.rarity, (id, r) => null, kept);
        Check("ornek kurulamayan armagan listeye girmez", none.Count == 0 && kept.Count == 0);

        // K27: ikiz muhur nadirlik basamaginda gosterilmez; teklifteki (Destansi) ve verilen (Siradan) deger ayni etiketi verir.
        BoonDef twin = SealBoonCatalog.Get(BoonId.Dun);
        BoonDef single = SealBoonCatalog.Get(BoonId.Kutle);
        Check("Dun ikiz, Kutle tek muhur", twin != null && twin.IsTwin && single != null && !single.IsTwin);
        Check("ikiz: teklif ve odul ayni etiket", SealBoonCatalog.RarityLabel(twin, BoonRarity.Destansi) == SealBoonCatalog.TwinLabel
            && SealBoonCatalog.RarityLabel(twin, BoonRarity.Siradan) == SealBoonCatalog.TwinLabel);
        Check("tek muhur: nadirlik adi", SealBoonCatalog.RarityLabel(single, BoonRarity.Destansi) == SealBoonCatalog.RarityNames[(int)BoonRarity.Destansi]);
    }
}
