using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// Omurga dalgasi saf-mantik kontrolleri. Gercek kaynaklar yoluyla derlenir (bkz. run.sh); Unity acilmaz.
public static partial class Program
{
    private static int pass, fail;

    private static void Check(string name, bool ok, string detail = null)
    {
        if (ok) pass++; else fail++;
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (!ok && detail != null ? "  -> " + detail : ""));
    }

    private static void Eq<T>(string name, T expected, T actual)
    {
        bool ok = EqualityComparer<T>.Default.Equals(expected, actual);
        Check(name, ok, "beklenen=" + expected + " gelen=" + actual);
    }

    private static bool Near(float a, float b, float eps = 1e-4f) { return Math.Abs(a - b) <= eps; }

    private static void Group(string title, Action body)
    {
        Console.WriteLine("--- " + title);
        try { body(); }
        catch (Exception e)
        {
            fail++;
            Console.WriteLine("FAIL " + title + " [istisna]  -> " + e.GetType().Name + ": " + e.Message);
        }
    }

    public static int Main()
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        Group("1 WeaponRarity", Rarity);
        Group("2 WeaponUpgradeRules", UpgradeRules);
        Group("3 InventoryState", Inventory);
        Group("5 RunEndRules", RunEnd);
        Group("6 SaveMigrations", Migrations);
        Group("6b Test Weapon -> Dikilitas", GreatswordMigration);
        Group("7 SaveFileIO", FileIO);
        Group("8 ComboPatternMatcher", Combo);
        Group("9 LootRoller", Loot);
        Group("10 ShopStockResolver", Shop);
        Group("11 PulseRing", Pulse);
        Group("12 RhythmTracker", Rhythm);
        Group("13 SeamGeometry", Seam);
        Group("14 SkillTree kayit yapisi", SkillTreeMigration);
        Group("15 Edge ikinci dalga: halka yonu ve Bestekar kaydi", EdgeWave2);
        Group("16 Inceleme 4: Senkop tur kapanisi ve oda gecisi maskesi", ReviewFix4Pulse);
        Group("17 Combat V3 P9: Olcu gecici V, zorunlu bekleme, kalip bozan olgular", CombatV3Olcu);
        Group("18 Combat V3 P9: Insan Kalbi yuklem tablosu", CombatV3Heart);
        Group("19 Combat V3 P9 inceleme: iptal edilen saldirinin zorla vurgusu geri gelir", CombatV3AccentRevert);
        Group("20 1C: yazi asamalari ve dinamik anahtar", CalloutStages);
        Group("21 1C: iki yazilik ekran butcesi", CalloutBudgetRules);
        Group("22 1C: ogrenme sayaci", CalloutMemoryRules);
        Group("23 1C: sayac kaydi ve eski kayit uyumu", CalloutSaveCompat);
        Group("24 1C: duyuru katalogu", CalloutCatalogRules);
        Group("25 1C: ses yonlendirmesi ve Parry katmanlari", AudioRoutingRules);
        Group("26 1C: ses siniri ve varyasyon", AudioBudgetRules);
        Group("27 2C: ses olaylari, vurus katmanlari, Tempo kademe sesi", SesIcerigiRules);
        Group("28 2C: muzik katmani kurallari", MusicLayerRulesTests);
        Group("29 2C: ses katalogu butunlugu", SesKatalogButunlugu);
        Group("30 2B: TempoPedia sayac esikleri", PediaThresholds);
        Group("31 2B: olum de ogretir (sinirli ipucu)", PediaDeathHints);
        Group("32 2B: Dene alistirmalari sira sira", PediaTrials);
        Group("33 2B: defter kaydi ve eski kayit gocu", PediaSaveCompat);
        Group("34 2B: sayfa katalogu", PediaCatalogRules);
        Group("35 2A: kosu kalibi ve boss sayisi", KosuKalibi);
        Group("36 2A: kosu suresi tahmini", KosuSuresi);
        Group("37 2A: elit can carpani (standardin x1,8'i)", ElitCarpani);
        Group("38 2A: rota verisi kaliba uyar, yer tutucu boss'lar", KosuVerisi);
        Group("39 3D: yarik zekasi (dolasma, kenar, atilma, sikistirma, toplanma)", RiftFieldRules);
        Group("40 3D: Vahsi denge bandi ve Vahsi/Dev oda yerlesimi", VahsiDevData);
        Group("41 3C: iliski kademeleri ve ani kapilari", IliskiKademeler);
        Group("42 3C: kirginlik, barisma, romantizm, secenek etkileri", IliskiKirginlikRomantizm);
        Group("43 3C: Ebe, Silahtar, Ayaz, Ozan", IliskiHubNpcleri);
        Group("44 3C: yoldas seviyesi, yara, cagri, sinirlar", IliskiYoldaslar);
        Group("45 3C: diyalog verisi ve secici", IliskiDiyalogVerisi);
        Group("46 3C: olay yoneticisi", IliskiYonetici);
        Group("47 3C: kayit uyumu", IliskiKayit);
        Group("48 3C: konusma akisi ve oyun kancalari", IliskiKonusma);
        Group("49 3A: Ors Parcasi sayaci, yanki ve Muhurlu elit", OrsMuhur);
        Group("3F-1 Pencere: can kilidi, aciklik, 2-3 agir darbe", BossPencere);
        Group("3F-2 Pencere: dal karari ve run kaydi", BossDalKarari);
        Group("3F-3 saniye ani cumlesi ve arena degisimi", BossSaniyeAni);
        Group("3F-4 Saniye Bekcisi: ritim ve donan alan", BossBekci);
        Group("3F-5 ebeveynler: Dokuz Ay, Bes Yuk, donmus halk", BossEbeveyn);
        Group("3F-6 rota bosslari: Komutan emirleri, Sovalye cemberi", BossRota);
        Group("3B-1 donan saniye: an secimi ve ozel olanin onceligi", DonanSecim);
        Group("3B-2 donan saniye: tavanlar, ilk kosular, yeniden goster", DonanTavan);
        Group("3B-3 donan saniye: eski kayitta bilinen tehdit", DonanBilinen);
        Group("3B-4 donan saniye: defter notu, Dene, kart yeri", DonanDefter);
        Group("M-Nabiz K17 Insan Cakismasi: taahhutte kesinlesir, erken iptal hak tuketmez", MimariNabizCakisma);
        Group("M-Nabiz K57 HUD: ters yonde gercek adimlanan yuva", MimariNabizHudYuvasi);
        Group("M-Kosu K09: ileri surumlu kaydin ustune yazilmaz", MimariKosuIleriSurum);
        Group("M-Kosu K32: tamamlanan ve olunen kosuda ulasilan oda", MimariKosuUlasilanOda);
        Group("M-Kosu K58: run sonu ganimet goruntusu", MimariKosuGanimetGoruntusu);
        Group("M-Ilerleme K29 demirci: bonus dahil gereken tas", MimariIlerlemeTas);
        Group("M-Ilerleme K06 armagan esitlemesi: degismeyen ornek korunur", MimariIlerlemeArmagan);
        Group("M-Iliski K36: yarida kapatilan konusma", MimariIliskiYaridaKapatma);
        Group("M-Iliski K37: secilemeyen romantik secenek", MimariIliskiRomantikSecenek);
        Group("M-Iliski K39: Ozan'in koruma barismasi", MimariIliskiOzanBarisma);
        Group("M-Iliski K40: ortak oldurmede olay sirasi", MimariIliskiOrtakOldurme);
        Group("M-Iliski K41: kapi anisi budanmaz", MimariIliskiKapiAnisi);
        Group("M-Arayuz K56: tus atama cakismasi", MimariTusCakismasi);
        Group("M-Arayuz K62: olum ipucunun hasar baglami", MimariOlumBaglami);
        Group("M-Arayuz K63: Dene alistirmasinin olgu sahibi", MimariDeneOlguSahibi);
        Group("M-Gorsel K45 derleme yoklamasi: basari sozlesmesi ve cikis kodu", MimariGorselSmokeKarar);
        Group("M-Gorsel K44 derleme yoklamasi: cikti kayit klasorune yazilmaz", MimariGorselSmokeCikti);
        Group("K-Teklif K05: Onsezi goruntu tercihi kurali degistirmez", KararTeklifOnsezi);
        Group("K-Teklif K07: tekrar verilen armagan yukselmez, sahip olunan teklif edilmez", KararTeklifTekrar);
        Group("K-Teklif K26: kapida kazanma kosulu", KararTeklifKazanim);
        Group("K-Teklif K28: garantili Muhur kapisinin yeri", KararTeklifKapiYeri);
        Group("K-Arayuz K51 derleme yoklamasi: build'e ozel simge", KararArayuzSmokeSimge);
        Group("K-Arayuz K51 derleme yoklamasi: yayin build'inden ayrilan kaynak yapisi", KararArayuzSmokeKaynak);
        Group("K-Iliski K42: romantik ayrilik sayaci romantizm oncesinden ayri", KararIliskiAyrilikSayaci);
        Group("K-Iliski K42: eski kayit gocu (kanitli gecmis, bitmis romantizm acilmaz)", KararIliskiAyrilikGocu);
        Group("K-Iliski K43: Ozan son boss odasinda ve gecerli son", KararIliskiOzanSonBoss);
        Group("K-Iliski K43.2: ilk gorev sonu kalici (dizeler once/sonra, eski kayit)", KararIliskiIlkGorevSonu);
        Group("K-Iliski K40: ortak oldurme deneyimi bir kez, kosu sonuna etkisiz", KararIliskiOrtakOldurmeKaydi);
        Group("K-Son K43.2: besinci dize gorev sonundan sonra gelirse sahne siraya uyar", KararSonDizeSirasi);
        Group("K-Son K60: Muhurlu esik 0 bilgi anidir, ogrenildi olamaz", KararSonMuhurluEsik);
        Group("K-Egitim K59 donan saniye: elle/otomatik ilerleme, iki adimli bilincli girdi", KararEgitimIlerleme);
        Group("K-Egitim K60 karsilasildi / gosterildi / ogrenildi ayri", KararEgitimUcDurum);
        Group("K-Egitim K60 ogrenme mekanik basari olgusundan", KararEgitimBasariOlgusu);
        Group("K-Egitim K60 sonradan karsilasilan tehdide defter yardimi", KararEgitimSonradanYardim);
        Group("K-Kosu K18: Ters Nabiz yonu oda gecisinde korunur", KararKosuTersNabiz);
        Group("K-Kosu K09: korunan kayit silinmez", KararKosuKayitSilme);
        Group("K-Kosu K10/K31: run bitisinde banka bir kez yatar", KararKosuBitisSirasi);
        Group("K22-1 silah kimligi: 16 kimlik, eski ad ve alias tablosu", KararK22Kimlikler);
        Group("K22-2 silah kimligi: gercekci eski kayit gocu (+15, Yemin, ebeveyn, dukkan, defter)", KararK22GercekciGoc);
        Group("K22-3 silah kimligi: tekrar calisma, JSON gidis-donus ve hash", KararK22TekrarVeGidisDonus);
        Group("K22-4 silah kimligi: gorunen ad degisimi ve kimlikle okuma", KararK22GorunenAd);
        Group("K22-5 silah kimligi: taninmayan anahtar ve cakisma kurali", KararK22CakismaVeBilinmeyen);
        Group("K22-6 silah kimligi: ileri surum korumasi ve surum zinciri", KararK22IleriSurum);
        Group("K35 Elyra'nin mahallesi: ortak bolumde gorev yuvasi", KararK35Yuva);
        Group("K35 Elyra'nin mahallesi: gorev kapisinin cikma kosulu", KararK35Kapi);
        Group("K35 Elyra'nin mahallesi: bayragin uc kosulu ve eksik kombinasyonlar", KararK35Bayrak);
        Group("K35 Elyra'nin mahallesi: tek seferlik basari", KararK35TekSefer);
        Group("K35 Elyra'nin mahallesi: basarisizlik, terk ve tekrar", KararK35BasarisizlikTekrar);
        Group("K35 Elyra'nin mahallesi: iki formdan bagimsiz", KararK35Formlar);
        Group("K35 Elyra'nin mahallesi: cagri butcesi", KararK35CagriButcesi);
        Group("K35 Elyra'nin mahallesi: normal kosuda bayrak yok", KararK35NormalKosu);
        Group("DevMode guvenli nokta", DevModeGuvenliNokta);
        Group("DevMode gecici denge defteri", DevModeDengeDefteri);
        Group("DevMode kare istatistigi", DevModeKareIstatistigi);
        Group("DevMode kosu saatleri", DevModeKosuSaati);
        Group("DevMode tekrar sapma raporu", DevModeTekrarSapmasi);
        Group("DevMode kayit parmak izi", DevModeParmakIzi);
        Group("DevMode Demirci zari ve onizleme", DevModeDemirciZari);
        Group("DevMode olculen kosu ekonomisi", DevModeOlculenEkonomi);
        Group("MK-Yoldas M19 rol bazli konum", MKYoldasKonum);
        Group("MK-Yoldas M19 kipirti kesici ve varis", MKYoldasKipirti);
        Console.WriteLine();
        Console.WriteLine("TOPLAM: PASS=" + pass + " FAIL=" + fail);
        return fail == 0 ? 0 : 1;
    }

    // ───────────────────────── 1 ─────────────────────────
    private static void Rarity()
    {
        WeaponRarity[] r = { WeaponRarity.Normal, WeaponRarity.Nadir, WeaponRarity.Destansi, WeaponRarity.Efsanevi, WeaponRarity.Mitik };
        int[] caps = { 2, 5, 8, 11, 15 };
        int[] floors = { 0, 2, 5, 8, 11 };
        for (int i = 0; i < 5; i++)
        {
            Eq("cap " + r[i], caps[i], WeaponRarityRules.GetLevelCap(r[i]));
            Eq("floor " + r[i], floors[i], WeaponRarityRules.GetLevelFloor(r[i]));
        }
        int[] lv = { 0, 2, 3, 5, 6, 8, 9, 11, 12, 15 };
        WeaponRarity[] ex = { WeaponRarity.Normal, WeaponRarity.Normal, WeaponRarity.Nadir, WeaponRarity.Nadir, WeaponRarity.Destansi,
            WeaponRarity.Destansi, WeaponRarity.Efsanevi, WeaponRarity.Efsanevi, WeaponRarity.Mitik, WeaponRarity.Mitik };
        for (int i = 0; i < lv.Length; i++)
            Eq("FromLegacyLevel(" + lv[i] + ")", ex[i], WeaponRarityRules.FromLegacyLevel(lv[i]));
        Eq("Parse bos", WeaponRarity.Normal, WeaponRarityRules.Parse(""));
        Eq("Parse null", WeaponRarity.Normal, WeaponRarityRules.Parse(null));
        Eq("Parse bilinmeyen", WeaponRarity.Normal, WeaponRarityRules.Parse("Zorlu"));
        Eq("Parse Destansi", WeaponRarity.Destansi, WeaponRarityRules.Parse("Destansi"));
        Eq("Parse bosluklu Mitik", WeaponRarity.Mitik, WeaponRarityRules.Parse(" Mitik "));
        bool rt = true;
        foreach (WeaponRarity x in r) rt &= WeaponRarityRules.Parse(WeaponRarityRules.ToKey(x)) == x;
        Check("ToKey/Parse gidis-donus", rt);
        // Her nadirligin tabani, bir alttaki nadirligin tavanina esit olmali (yeni gecen silah tavanda baslar)
        bool chain = true;
        for (int i = 1; i < 5; i++) chain &= WeaponRarityRules.GetLevelFloor(r[i]) <= WeaponRarityRules.GetLevelCap(r[i - 1]);
        Check("taban <= alttaki nadirligin tavani", chain);
    }

    // ───────────────────────── 2 ─────────────────────────
    private static void UpgradeRules()
    {
        WeaponRarity[] all = { WeaponRarity.Normal, WeaponRarity.Nadir, WeaponRarity.Destansi, WeaponRarity.Efsanevi, WeaponRarity.Mitik };
        bool noOver = true, capOk = true, invalidAtCap = true;
        foreach (WeaponRarity ra in all)
        {
            int cap = WeaponRarityRules.GetLevelCap(ra);
            noOver &= !WeaponUpgradeRules.CanLevelUp(cap, ra) && !WeaponUpgradeRules.CanLevelUp(cap + 3, ra);
            capOk &= WeaponUpgradeRules.CanLevelUp(cap - 1, ra);
            LevelAttemptResult res = WeaponUpgradeRules.ResolveLevelAttempt(cap, ra, 0f, 1f);
            invalidAtCap &= res.outcome == WeaponAttemptOutcome.Invalid && res.newLevel == cap;
        }
        Check("seviye tavanin ustune cikmaz", noOver);
        Check("tavanin bir altinda yukseltilebilir", capOk);
        Check("tavanda deneme Invalid ve seviye ayni", invalidAtCap);

        // Uyandirma
        bool awakenOk = true, noKey = true, below = true;
        for (int i = 0; i < 4; i++)
        {
            int cap = WeaponRarityRules.GetLevelCap(all[i]);
            awakenOk &= WeaponUpgradeRules.CanAwaken(cap, all[i], true);
            noKey &= !WeaponUpgradeRules.CanAwaken(cap, all[i], false);
            below &= !WeaponUpgradeRules.CanAwaken(cap - 1, all[i], true);
            awakenOk &= WeaponUpgradeRules.GetNextAction(cap, all[i]) == WeaponNextAction.Awaken;
        }
        Check("uyandirma tavanda ve anahtarla", awakenOk);
        Check("anahtarsiz uyandirma yok", noKey);
        Check("tavanin altinda uyandirma yok", below);
        Check("Mitik +15 uyandirilamaz", !WeaponUpgradeRules.CanAwaken(15, WeaponRarity.Mitik, true));
        Eq("Mitik +15 Maxed", WeaponNextAction.Maxed, WeaponUpgradeRules.GetNextAction(15, WeaponRarity.Mitik));
        Eq("Mitik uyandirma Invalid", WeaponAttemptOutcome.Invalid, WeaponUpgradeRules.ResolveAwakenAttempt(WeaponRarity.Mitik, 0f, 1f).outcome);
        Eq("Normal +0 yukseltme eylemi", WeaponNextAction.LevelUp, WeaponUpgradeRules.GetNextAction(0, WeaponRarity.Normal));

        // Basarisiz seviye denemesi: hedef 1..8 seviyeyi korur
        bool keep = true;
        foreach (WeaponRarity ra in all)
            for (int level = 0; level <= 7; level++)
            {
                if (!WeaponUpgradeRules.CanLevelUp(level, ra)) continue;
                LevelAttemptResult res = WeaponUpgradeRules.ResolveLevelAttempt(level, ra, 0.99f, 0.5f);
                keep &= res.newLevel == level && res.outcome == WeaponAttemptOutcome.FailedMaterialsLost && !res.heldByFloor;
            }
        Check("basarisiz hedef 1..8 seviyeyi korur", keep);

        // Hedef 9..15: tam bir seviye duser ama tabanin altina inmez
        bool dropOk = true, neverBelow = true, heldOk = true;
        string firstBad = null;
        foreach (WeaponRarity ra in all)
        {
            int floor = WeaponRarityRules.GetLevelFloor(ra);
            for (int level = 8; level <= 14; level++)
            {
                if (!WeaponUpgradeRules.CanLevelUp(level, ra)) continue;
                LevelAttemptResult res = WeaponUpgradeRules.ResolveLevelAttempt(level, ra, 0.99f, 0.5f);
                bool shouldDrop = level - 1 >= floor;
                if (shouldDrop)
                {
                    bool ok = res.newLevel == level - 1 && res.outcome == WeaponAttemptOutcome.FailedLevelDropped && !res.heldByFloor;
                    dropOk &= ok; if (!ok && firstBad == null) firstBad = ra + "+" + level;
                }
                else
                {
                    bool ok = res.newLevel == level && res.outcome == WeaponAttemptOutcome.FailedMaterialsLost && res.heldByFloor;
                    heldOk &= ok; if (!ok && firstBad == null) firstBad = ra + "+" + level;
                }
                neverBelow &= res.newLevel >= Math.Min(level, floor);
            }
        }
        Check("hedef 9+ basarisizlik tam bir seviye dusurur", dropOk, firstBad);
        Check("tabanda tutulan seviye korunur ve heldByFloor", heldOk, firstBad);
        Check("seviye hicbir zaman tabanin altina inmez", neverBelow);
        LevelAttemptResult m = WeaponUpgradeRules.ResolveLevelAttempt(11, WeaponRarity.Mitik, 0.99f, 0.5f);
        Check("Mitik +11 -> +12 basarisiz: +11 kalir", m.newLevel == 11 && m.heldByFloor, "newLevel=" + m.newLevel);
        m = WeaponUpgradeRules.ResolveLevelAttempt(12, WeaponRarity.Mitik, 0.99f, 0.5f);
        Check("Mitik +12 -> +13 basarisiz: +11'e duser", m.newLevel == 11 && m.outcome == WeaponAttemptOutcome.FailedLevelDropped, "newLevel=" + m.newLevel);
        m = WeaponUpgradeRules.ResolveLevelAttempt(8, WeaponRarity.Efsanevi, 0.99f, 0.5f);
        Check("Efsanevi +8 -> +9 basarisiz: +8 kalir (taban 8)", m.newLevel == 8 && m.heldByFloor, "newLevel=" + m.newLevel);

        // Basari ve zar siniri
        float chance = 0.5f;
        Eq("zar chance-eps -> basari", WeaponAttemptOutcome.Success, WeaponUpgradeRules.ResolveLevelAttempt(3, WeaponRarity.Mitik, chance - 1e-6f, chance).outcome);
        Eq("zar == chance -> basarisiz", WeaponAttemptOutcome.FailedMaterialsLost, WeaponUpgradeRules.ResolveLevelAttempt(3, WeaponRarity.Mitik, chance, chance).outcome);
        Eq("zar chance+eps -> basarisiz", WeaponAttemptOutcome.FailedMaterialsLost, WeaponUpgradeRules.ResolveLevelAttempt(3, WeaponRarity.Mitik, chance + 1e-6f, chance).outcome);
        Eq("basari seviyeyi +1 yapar", 4, WeaponUpgradeRules.ResolveLevelAttempt(3, WeaponRarity.Mitik, 0f, chance).newLevel);
        Check("chance 1: zar 0.9999 basari", WeaponUpgradeRules.ResolveLevelAttempt(3, WeaponRarity.Mitik, 0.9999f, 1f).outcome == WeaponAttemptOutcome.Success);

        // Uyandirma
        bool aFail = true, aSucc = true;
        for (int i = 0; i < 4; i++)
        {
            AwakenAttemptResult f = WeaponUpgradeRules.ResolveAwakenAttempt(all[i], 0.99f, 0.5f);
            aFail &= f.newRarity == all[i] && f.outcome == WeaponAttemptOutcome.FailedMaterialsLost;
            AwakenAttemptResult s = WeaponUpgradeRules.ResolveAwakenAttempt(all[i], 0f, 0.5f);
            aSucc &= s.newRarity == all[i + 1] && s.outcome == WeaponAttemptOutcome.Success;
        }
        Check("basarisiz uyandirma nadirligi korur", aFail);
        Check("basarili uyandirma bir ust nadirlik", aSucc);

        // Basari sansi
        Check("sans: 0.45 + 5 tas = 0.95", Near(WeaponUpgradeRules.GetSuccessChance(0.45f, 5), 0.95f));
        Eq("sans: 0.45 + 6 tas -> 1", 1f, WeaponUpgradeRules.GetSuccessChance(0.45f, 6));
        Eq("sans: buyuk tas sayisi -> 1", 1f, WeaponUpgradeRules.GetSuccessChance(0.9f, 100));
        Check("sans: negatif tas 0 sayilir", Near(WeaponUpgradeRules.GetSuccessChance(0.5f, -3), 0.5f));
        Eq("sans: negatif taban -> 0", 0f, WeaponUpgradeRules.GetSuccessChance(-0.5f, 0));
        float[] bases = { 0f, 0.05f, 0.1f, 0.25f, 0.33f, 0.45f, 0.5f, 0.6f, 0.75f, 0.9f, 0.95f, 1f };
        foreach (float b in bases)
        {
            int n = WeaponUpgradeRules.StonesNeededFor100(b);
            bool reaches = WeaponUpgradeRules.GetSuccessChance(b, n) >= 1f;
            bool minimal = n == 0 || WeaponUpgradeRules.GetSuccessChance(b, n - 1) < 1f;
            Check("StonesNeededFor100(" + b + ")=" + n + " 1'e ulasir", reaches, "GetSuccessChance=" + WeaponUpgradeRules.GetSuccessChance(b, n).ToString("R"));
            Check("StonesNeededFor100(" + b + ")=" + n + " asgari", minimal);
        }
        Eq("StonesNeededFor100(0.45)", 6, WeaponUpgradeRules.StonesNeededFor100(0.45f));
        Eq("StonesNeededFor100(1)", 0, WeaponUpgradeRules.StonesNeededFor100(1f));
    }

    // ───────────────────────── 3 ─────────────────────────
    private static void Inventory()
    {
        InventoryState inv = new InventoryState();
        inv.Add("a", 3);
        Eq("add -> count", 3, inv.GetCount("a"));
        inv.Add("a", 2);
        Eq("add birlesir", 5, inv.GetCount("a"));
        Eq("tek satir", 1, inv.entries.Count);
        Check("has 5", inv.Has("a", 5));
        Check("has 6 yok", !inv.Has("a", 6));
        Check("has varsayilan 1", inv.Has("a"));
        Check("olmayan has yok", !inv.Has("zz"));
        Check("has n<=0 hep true", inv.Has("zz", 0));
        Check("fazla cikarilamaz", !inv.TryRemove("a", 6));
        Eq("basarisiz cikarma degistirmez", 5, inv.GetCount("a"));
        Check("kismi cikarma", inv.TryRemove("a", 2));
        Eq("kalan 3", 3, inv.GetCount("a"));
        Check("tam cikarma", inv.TryRemove("a", 3));
        Eq("sifir adetli satir saklanmaz", 0, inv.entries.Count);
        Check("olmayani cikarma false", !inv.TryRemove("a", 1));
        Check("bos kimlik cikarma false", !inv.TryRemove("", 1) && !inv.TryRemove(null, 1));
        inv.Add("", 4); inv.Add(null, 4); inv.Add("b", 0); inv.Add("b", -5);
        Eq("bos kimlik/sifir/negatif eklenmez", 0, inv.entries.Count);
        Check("IsEmpty", inv.IsEmpty);
        inv.Add("max", int.MaxValue); inv.Add("max", 10);
        Eq("tasma int.MaxValue'ya kirpilir", int.MaxValue, inv.GetCount("max"));
        inv.Clear();
        Eq("Clear", 0, inv.entries.Count);

        InventoryState a = new InventoryState(), b = new InventoryState();
        a.Add("x", 1); a.Add("y", 2);
        b.Add("y", 3); b.Add("z", 4);
        a.MergeFrom(b);
        Check("MergeFrom toplar", a.GetCount("x") == 1 && a.GetCount("y") == 5 && a.GetCount("z") == 4);
        Check("MergeFrom digerini degistirmez", b.GetCount("y") == 3 && b.GetCount("z") == 4 && b.GetCount("x") == 0);
        a.MergeFrom(a);
        Eq("kendini birlestirme etkisiz", 5, a.GetCount("y"));
        a.MergeFrom(null);
        Eq("null birlestirme etkisiz", 5, a.GetCount("y"));
        InventoryState dirty = new InventoryState();
        dirty.entries.Add(null);
        dirty.entries.Add(new InventoryEntry { itemId = "", count = 5 });
        dirty.entries.Add(new InventoryEntry { itemId = "q", count = 0 });
        dirty.entries.Add(new InventoryEntry { itemId = "k", count = 2 });
        a.MergeFrom(dirty);
        Check("bozuk satirlar birlestirilince yok sayilir", a.GetCount("q") == 0 && a.GetCount("k") == 2);
        dirty.Sanitize();
        Eq("Sanitize bozuk satirlari temizler", 1, dirty.entries.Count);
    }

    // ───────────────────────── 5 ─────────────────────────
    private static SaveData RunEndSave()
    {
        SaveData d = new SaveData();
        d.dayIndex = 5; d.shopStockDay = 2;
        d.shopPurchasedSlots = new List<string> { "d0:1", "s0:1" };
        return d;
    }

    private static void RunEnd()
    {
        SaveData d = RunEndSave();
        RunEndRules.Apply(d, new RunEndInfo { roomsCleared = 4, completed = false, abandoned = true });
        Check("terk: gun ayni", d.dayIndex == 5);
        Check("terk: stok gunu ve satin alimlar ayni", d.shopStockDay == 2 && d.shopPurchasedSlots.Count == 2);

        d = RunEndSave();
        RunEndRules.Apply(d, new RunEndInfo { roomsCleared = 0, completed = false, abandoned = false });
        Check("0 oda olum: gun +1", d.dayIndex == 6, "dayIndex=" + d.dayIndex);
        Check("0 oda olum: stok gunu ayni", d.shopStockDay == 2);
        Check("0 oda olum: satin alimlar korunur", d.shopPurchasedSlots.Count == 2);

        d = RunEndSave();
        RunEndRules.Apply(d, new RunEndInfo { roomsCleared = 1, completed = false, abandoned = false });
        Check("1 oda: gun +1", d.dayIndex == 6);
        Check("1 oda: stok gunu = gun", d.shopStockDay == d.dayIndex, "shopStockDay=" + d.shopStockDay);
        Check("1 oda: satin alimlar temizlenir", d.shopPurchasedSlots.Count == 0);

        d = RunEndSave();
        RunEndRules.Apply(d, new RunEndInfo { roomsCleared = 7, completed = true, abandoned = false });
        Check("tamamlanan run: stok yenilenir", d.dayIndex == 6 && d.shopStockDay == 6 && d.shopPurchasedSlots.Count == 0);

        d = RunEndSave(); d.shopPurchasedSlots = null;
        RunEndRules.Apply(d, new RunEndInfo { roomsCleared = 2 });
        Check("null satin alim listesi guvenli", d.shopPurchasedSlots != null && d.shopPurchasedSlots.Count == 0 && d.shopStockDay == 6);

        d = RunEndSave();
        RunEndRules.Apply(d, new RunEndInfo { roomsCleared = 2, abandoned = true });
        RunEndRules.Apply(null, new RunEndInfo { roomsCleared = 2 });
        Check("null kayit istisna atmaz", true);
    }

    // ───────────────────────── 6 ─────────────────────────
    private static string Snapshot(SaveData d)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("v=").Append(d.saveVersion).Append(";seed=").Append(d.saveSeed).Append(";gold=").Append(d.totalGold);
        sb.Append(";day=").Append(d.dayIndex).Append(',').Append(d.shopStockDay);
        foreach (ProgressionResourceEntry e in d.persistentResourceWallet.entries) sb.Append(";w:").Append(e.resourceType).Append('=').Append(e.amount);
        foreach (InventoryEntry e in d.inventory.entries) sb.Append(";i:").Append(e.itemId).Append('=').Append(e.count);
        foreach (string t in d.pulseRing.unlockedTokens) sb.Append(";t:").Append(t);
        foreach (WeaponUpgradeEntry e in d.weaponUpgrades) sb.Append(";u:").Append(e.weaponName).Append('=').Append(e.upgradeLevel);
        foreach (WeaponProgressionEntry e in d.weaponProgressionState.entries)
            sb.Append(";p:").Append(e.weaponName).Append(',').Append(e.rarity).Append(',').Append(e.legacyOathId).Append(',').Append(e.highestUpgradeLevel);
        return sb.ToString();
    }

    private static void Migrations()
    {
        foreach (int v in new[] { 0, 1 })
        {
            SaveData old = new SaveData { saveVersion = v, totalGold = 77 };
            string before = Snapshot(old);
            Check("v" + v + " cok eski: tasinmaz, dokunulmaz", SaveMigrations.IsTooOld(old) && !SaveMigrations.NeedsMigration(old)
                && SaveMigrations.Apply(old).Count == 0 && Snapshot(old) == before);
        }
        SaveData v2 = new SaveData { saveVersion = 2 };
        Check("v2 tasinir, eski sayilmaz", !SaveMigrations.IsTooOld(v2) && SaveMigrations.NeedsMigration(v2));

        SaveData fresh = new SaveData();
        SaveMigrations.InitializeNewSave(fresh);
        Check("yeni kayit: guncel surum, tohum, 3 token", fresh.saveVersion == SaveMigrations.CurrentVersion && fresh.saveSeed != 0 && fresh.pulseRing.unlockedTokens.Count == 3);
        string freshSnap = Snapshot(fresh);
        Check("yeni kayit gecis istemez", !SaveMigrations.NeedsMigration(fresh) && !SaveMigrations.IsTooOld(fresh) && SaveMigrations.Apply(fresh).Count == 0 && freshSnap == Snapshot(fresh));
    }

    // ───────────────────────── 7 ─────────────────────────
    private static void FileIO()
    {
        string dir = Path.Combine(Path.GetTempPath(), "omurga-harness-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "sub", "save.json");   // dizin yoksa olusturulmali
            SaveFileIO.WriteAtomic(path, "bir");
            Check("WriteAtomic olusturur", File.Exists(path) && File.ReadAllText(path) == "bir");
            Check("WriteAtomic .tmp birakmaz (yeni)", !File.Exists(path + ".tmp"));
            SaveFileIO.WriteAtomic(path, "iki");
            Check("WriteAtomic degistirir", File.ReadAllText(path) == "iki");
            Check("WriteAtomic .tmp/.old birakmaz (degistirme)", !File.Exists(path + ".tmp") && !File.Exists(path + ".old"));
            SaveFileIO.WriteAtomic(path, null);
            Check("null metin bos dosya yazar", File.ReadAllText(path) == "");

            // Kurtarma
            string p2 = Path.Combine(dir, "r1.json");
            File.WriteAllText(p2 + ".old", "eski");
            Check("Recover .old -> true", SaveFileIO.RecoverInterruptedWrite(p2));
            Check("Recover .old icerigi ve tasima", File.ReadAllText(p2) == "eski" && !File.Exists(p2 + ".old"));
            string p3 = Path.Combine(dir, "r2.json");
            File.WriteAllText(p3 + ".tmp", "yari");
            Check("Recover .tmp -> true", SaveFileIO.RecoverInterruptedWrite(p3));
            Check("Recover .tmp icerigi", File.ReadAllText(p3) == "yari" && !File.Exists(p3 + ".tmp"));
            string p4 = Path.Combine(dir, "r3.json");
            File.WriteAllText(p4 + ".old", "saglam"); File.WriteAllText(p4 + ".tmp", "yari");
            SaveFileIO.RecoverInterruptedWrite(p4);
            Check(".old varsa .tmp'ye tercih edilir", File.ReadAllText(p4) == "saglam");
            Check("ana dosya varsa Recover false ve dokunmaz", !SaveFileIO.RecoverInterruptedWrite(p2) && File.ReadAllText(p2) == "eski");
            Check("hicbiri yoksa false", !SaveFileIO.RecoverInterruptedWrite(Path.Combine(dir, "yok.json")));

            // Yedek
            string src = Path.Combine(dir, "b.json"), bak = Path.Combine(dir, "b.bak");
            File.WriteAllText(src, "v1");
            Check("Backup ilk kez kopyalar", SaveFileIO.Backup(src, bak) && File.ReadAllText(bak) == "v1");
            File.WriteAllText(src, "v2");
            Check("Backup mevcut yedegi ezmez", !SaveFileIO.Backup(src, bak) && File.ReadAllText(bak) == "v1");
            Check("kaynak yoksa Backup false", !SaveFileIO.Backup(Path.Combine(dir, "yok"), Path.Combine(dir, "yok.bak")));

            // Karantina
            string q = Path.Combine(dir, "save.json");
            File.WriteAllText(q, "bozuk");
            string moved = SaveFileIO.Quarantine(q);
            Check("Quarantine yeni yolu dondurur", moved != null && File.Exists(moved) && File.ReadAllText(moved) == "bozuk");
            Check("Quarantine kaynagi tasir", !File.Exists(q));
            Check("Quarantine adi save.corrupt-*.json", moved != null && Path.GetFileName(moved).StartsWith("save.corrupt-") && moved.EndsWith(".json"));
            File.WriteAllText(q, "bozuk2");
            string moved2 = SaveFileIO.Quarantine(q);
            Check("ikinci karantina ilkini ezmez (benzersiz yol)", moved2 != null && moved2 != moved && File.ReadAllText(moved) == "bozuk" && File.ReadAllText(moved2) == "bozuk2");
            Check("dosya yoksa Quarantine null", SaveFileIO.Quarantine(q) == null);
            string txt;
            Check("TryRead mevcut", SaveFileIO.TryRead(moved, out txt) && txt == "bozuk");
            Check("TryRead yok", !SaveFileIO.TryRead(q, out txt) && txt == null);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (Exception) { }
        }
    }

    // ───────────────────────── 8 ─────────────────────────
    private static ComboPattern Pat(string id, params ComboNote[] notes)
    {
        return new ComboPattern { id = id, notes = notes };
    }

    private const ComboNote V = ComboNote.Vurus, A = ComboNote.Atilma, E = ComboNote.Es, S = ComboNote.Savusturma;

    private static ComboPatternMatcher NewMatcher(float maxGap = 1.1f, float restOpen = 0.15f, float restWindow = 0.6f)
    {
        ComboPatternMatcher m = new ComboPatternMatcher();
        m.SetTiming(maxGap, restOpen, restWindow);
        return m;
    }

    private static void Combo()
    {
        ComboPattern av = Pat("sokul", A, V);
        ComboPattern vav = Pat("uclu", V, A, V);
        ComboPattern vev = Pat("esli", V, E, V);

        ComboPatternMatcher m = NewMatcher();
        m.Push(A, 0f);
        Check("A V: Sokul benzeri eslesir", m.MatchAttack(0.1f, new[] { av }) == av);
        Check("A + Es penceresinde V: A V eslesmez (araya Es girer)", m.MatchAttack(0.4f, new[] { av }) == null);
        Check("tek basina V eslesmez", NewMatcher().MatchAttack(0f, new[] { av }) == null);
        Check("MatchAttack tamponu degistirmez", m.Count == 1);

        // En uzun kalip kazanir (her iki liste sirasinda)
        m = NewMatcher();
        m.Push(V, 0f); m.Push(A, 0.1f);
        Check("en uzun kalip (kisa once)", m.MatchAttack(0.2f, new[] { av, vav }) == vav);
        Check("en uzun kalip (uzun once)", m.MatchAttack(0.2f, new[] { vav, av }) == vav);
        ComboPattern av2 = Pat("esit", A, V);
        Check("esit uzunlukta listede onceki kazanir", m.MatchAttack(0.2f, new[] { av, av2 }) == av);
        Check("gecersiz kalip yok sayilir", m.MatchAttack(0.2f, new[] { Pat("kotu", A, A) }) == null);

        // Es: anchor = max(savurus bitisi, hazir zamani)
        m = NewMatcher();
        m.Push(V, 0f);
        m.NotifySwingFinished(0.3f, 0.4f);
        Check("anchor = max(bitis, hazir)", Near(m.Anchor, 0.4f));
        Eq("anchor + 0.05 -> Chain", ComboPatternMatcher.RestPhase.Chain, m.GetRestPhase(0.45f));
        Eq("anchor + 0.4 -> Open", ComboPatternMatcher.RestPhase.Open, m.GetRestPhase(0.8f));
        Eq("anchor + 0.9 -> Grace", ComboPatternMatcher.RestPhase.Grace, m.GetRestPhase(1.3f));
        Eq("anchor + 1.2 -> Expired", ComboPatternMatcher.RestPhase.Expired, m.GetRestPhase(1.6f));
        Check("Es penceresinde V E V eslesir", m.MatchAttack(0.8f, new[] { vev }) == vev);
        Check("pencere disi (Grace) V E V eslesmez", m.MatchAttack(1.3f, new[] { vev }) == null);
        Check("Chain'de V E V eslesmez", m.MatchAttack(0.45f, new[] { vev }) == null);

        // Pencerede Push tek bir Es uretir
        m.Push(V, 0.8f);
        Eq("Open'da Push: V Es V (3 nota)", 3, m.Count);
        Check("sira V Es V", m.GetNote(0) == V && m.GetNote(1) == E && m.GetNote(2) == V);
        Check("Es zamani <= anchor+restOpen", m.GetTime(1) <= 0.4f + 0.15f + 1e-4f);

        // Hemen saldirmak Es uretmez
        m = NewMatcher();
        m.Push(V, 0f); m.Push(V, 0.1f);
        Check("hemen saldiri: V V, Es yok", m.Count == 2 && m.GetNote(1) == V);
        m = NewMatcher();
        m.Push(V, 0f); m.NotifySwingFinished(0.3f, 0.4f); m.Push(V, 0.45f);
        Check("hazir zamaninda saldiri: Es yok", m.Count == 2 && m.GetNote(1) == V);
        m = NewMatcher();
        m.Push(V, 0f);
        Eq("savurus bitmeden her zaman Chain", ComboPatternMatcher.RestPhase.Chain, m.GetRestPhase(2f));

        // Grace: tampon korunur, Es yok
        m = NewMatcher();
        m.Push(V, 0f); m.NotifySwingFinished(0.3f, 0.4f); m.Push(V, 1.3f);
        Check("Grace'te nota eklenir Es'siz, tampon korunur", m.Count == 2 && m.GetNote(0) == V && m.GetNote(1) == V);

        // Gecen sure tamponu bosaltir
        m = NewMatcher();
        m.Push(V, 0f); m.NotifySwingFinished(0.3f, 0.4f);
        Check("ClearAfter = max(maxGap, restOpen+restWindow)", Near(m.ClearAfter, 1.1f));
        Check("Expired: IsExpired", m.IsExpired(1.6f) && !m.IsExpired(1.0f));
        m.Push(V, 1.6f);
        Eq("bekleme tamponu bosaltir (yalniz yeni nota)", 1, m.Count);
        Check("Expired iken eslesme sayilmaz", NewMatcher().MatchAttack(5f, new[] { av }) == null);
        m = NewMatcher();
        m.Push(A, 0f); m.NotifySwingFinished(0f, 0f);
        Check("Atilma sonrasi 5 sn bekle -> A V eslesmez", m.MatchAttack(5f, new[] { av }) == null);

        // Es disaridan eklenemez; iki ardisik Es gecersiz
        m = NewMatcher();
        m.Push(E, 0f);
        Eq("Es notasi disaridan eklenemez", 0, m.Count);
        Check("V Es Es V gecersiz", !ComboPatternMatcher.IsValidPattern(Pat("x", V, E, E, V)));
        Check("V Es V gecerli", ComboPatternMatcher.IsValidPattern(vev));
        Check("son nota Vurus degilse gecersiz", !ComboPatternMatcher.IsValidPattern(Pat("x", V, A)));
        Check("tek notali gecersiz", !ComboPatternMatcher.IsValidPattern(Pat("x", V)));
        Check("null gecersiz", !ComboPatternMatcher.IsValidPattern(null));
        Check("ardisik Es'li kalip hic eslesmez", NewMatcher().MatchAttack(0f, new[] { Pat("x", V, E, E, V) }) == null);
        // Hic Es'siz iki Es eklenemedigi icin ardisik Es olusamaz: uzun akis boyunca tamponda Es-Es yok
        m = NewMatcher();
        float t = 0f; bool noDoubleRest = true;
        for (int i = 0; i < 30; i++)
        {
            m.Push(V, t); m.NotifySwingFinished(t + 0.2f, t + 0.3f);
            t += 0.3f + 0.15f + 0.3f;   // Es penceresinin ortasi
            for (int j = 1; j < m.Count; j++) noDoubleRest &= !(m.GetNote(j) == E && m.GetNote(j - 1) == E);
        }
        Check("akis boyunca ardisik iki Es olusmaz", noDoubleRest);
        Check("tampon 8 ile sinirli", m.Count <= ComboPatternMatcher.Capacity);

        // Yavas silah: maxGap 1.8, restOpen 0.2, restWindow 0.9, bekleme 1.4 sn
        m = NewMatcher(1.8f, 0.2f, 0.9f);
        ComboPattern vv = Pat("vv", V, V);
        m.Push(V, 0f);
        m.NotifySwingFinished(0.5f, 1.4f);
        Check("yavas silah anchor = hazir zamani 1.4", Near(m.Anchor, 1.4f));
        Check("yavas silah: hazir olunca V V zorunlu Es'siz eslesir", m.MatchAttack(1.4f, new[] { vv }) == vv);
        Check("yavas silah: hazir + 0.1 hala Chain", m.GetRestPhase(1.5f) == ComboPatternMatcher.RestPhase.Chain && m.MatchAttack(1.5f, new[] { vv }) == vv);
        m.Push(V, 1.5f);
        Check("yavas silah: V V (Es eklenmez)", m.Count == 2 && m.GetNote(1) == V);
        // Hazir olmadan once (savurus bitmis, bekleme suruyor) de Chain
        m = NewMatcher(1.8f, 0.2f, 0.9f);
        m.Push(V, 0f); m.NotifySwingFinished(0.5f, 1.4f);
        Eq("yavas silah: hazir olmadan once Chain", ComboPatternMatcher.RestPhase.Chain, m.GetRestPhase(1.0f));
        // Es penceresi hazir zamanindan 0.2..1.1 sonra
        Eq("yavas silah: pencere hazir+0.5 Open", ComboPatternMatcher.RestPhase.Open, m.GetRestPhase(1.9f));
        Check("yavas silah: Open'da V Es V eslesir", m.MatchAttack(1.9f, new[] { vev }) == vev);
        Eq("yavas silah: hazir+1.9 -> Expired", ComboPatternMatcher.RestPhase.Expired, m.GetRestPhase(3.3f));
        Check("yavas silah ClearAfter = max(1.8, 1.1) = 1.8", Near(m.ClearAfter, 1.8f));
        // Varsayilan zamanlama ayni akista (bekleme 1.4 sn) Es'i kacirirdi: yavas profilin gerekcesi
        ComboPatternMatcher def = NewMatcher();
        def.Push(V, 0f); def.NotifySwingFinished(0.5f, 1.4f);
        Eq("varsayilan profil + 1.4 sn bekleme: hazir+0.1 hala Chain", ComboPatternMatcher.RestPhase.Chain, def.GetRestPhase(1.5f));
        // Ilerleme
        m = NewMatcher();
        m.Push(V, 0f); m.Push(A, 0.1f);
        Eq("GetProgress V A V -> 2", 2, m.GetProgress(vav, 0.2f));
        Check("CanContinueWithRest kapaliyken false", !m.CanContinueWithRest(0.2f, new[] { vev }));
        m = NewMatcher();
        m.Push(V, 0f); m.NotifySwingFinished(0.3f, 0.4f);
        Check("CanContinueWithRest Open'da true", m.CanContinueWithRest(0.8f, new[] { vev }));
        // SetTiming kirpmalari
        m.SetTiming(0f, -1f, 0f);
        Check("SetTiming kirpar", Near(m.MaxGap, 0.1f) && m.RestOpen == 0f && Near(m.RestWindow, 0.05f));
    }

    // ───────────────────────── 9 ─────────────────────────
    private static LootRollTable BiasTable()
    {
        LootRollTable t = new LootRollTable { dropChance = 0.03f, maxBiasMultiplier = 4f };
        t.entries.Add(new LootRollEntry("a", 1f).BiasWeapon(WeaponType.Sword, 4f));
        t.entries.Add(new LootRollEntry("b", 1f));
        t.entries.Add(new LootRollEntry("c", 1f));
        return t;
    }

    private static void Loot()
    {
        LootRollTable t = BiasTable();
        LootRollContext biased = new LootRollContext { weaponType = WeaponType.Sword };
        LootRollContext plain = new LootRollContext { weaponType = WeaponType.Katana };
        float[] d1 = LootRoller.GetConditionalDistribution(t, biased);
        float[] d2 = LootRoller.GetConditionalDistribution(t, plain);
        Check("yanlilikli dagilim 2/3, 1/6, 1/6", Near(d1[0], 2f / 3f) && Near(d1[1], 1f / 6f) && Near(d1[2], 1f / 6f), d1[0] + "," + d1[1] + "," + d1[2]);
        Check("yanliliksiz dagilim 1/3 x3", Near(d2[0], 1f / 3f) && Near(d2[1], 1f / 3f) && Near(d2[2], 1f / 3f));
        Check("a icin tur basina sans = 0.03*2/3", Near(LootRoller.GetItemChancePerRoll(t, biased, "a"), 0.02f, 1e-5f));
        Check("tabloda olmayan esya sansi 0", LootRoller.GetItemChancePerRoll(t, biased, "zzz") == 0f);
        Check("Unknown silah turu yanliligi tetiklemez", Near(LootRoller.GetConditionalDistribution(t, new LootRollContext { weaponType = WeaponType.Unknown })[0], 1f / 3f));

        foreach (bool useBias in new[] { true, false })
        {
            LootRollContext ctx = useBias ? biased : plain;
            Random rnd = new Random(20260101 + (useBias ? 1 : 2));
            const int N = 1000000;
            int drops = 0; int[] per = new int[3];
            for (int i = 0; i < N; i++)
            {
                List<LootDrop> res = LootRoller.Roll(t, ctx, rnd);
                for (int j = 0; j < res.Count; j++)
                {
                    drops++;
                    if (res[j].itemId == "a") per[0]++; else if (res[j].itemId == "b") per[1]++; else if (res[j].itemId == "c") per[2]++; else per[0] -= 1000000000;
                }
            }
            double rate = drops / (double)N;
            Check("1M tur: toplam dusme orani " + (useBias ? "(yanlilik var)" : "(yanlilik yok)") + " = " + rate.ToString("F5"), Math.Abs(rate - 0.03) <= 0.002);
            float[] exp = useBias ? d1 : d2;
            bool condOk = true;
            for (int i = 0; i < 3; i++) condOk &= Math.Abs(per[i] / (double)drops - exp[i]) < 0.01;
            Check("1M tur: kosullu dagilim " + (useBias ? "2/3,1/6,1/6" : "1/3 x3") + " (" + per[0] + "," + per[1] + "," + per[2] + ")", condOk);
        }

        // Yanlilik carpimi maxBiasMultiplier'a kirpilir
        LootRollTable ct = new LootRollTable { dropChance = 1f, maxBiasMultiplier = 4f };
        LootRollEntry big = new LootRollEntry("big", 1f).BiasWeapon(WeaponType.Sword, 4f).Bias(LootBiasKey.DashHit, 4f);
        LootRollEntry tiny = new LootRollEntry("tiny", 1f).Bias(LootBiasKey.DashHit, 0.1f);
        ct.entries.Add(big); ct.entries.Add(tiny);
        LootRollContext both = new LootRollContext { weaponType = WeaponType.Sword, dashHit = true };
        float w = LootRoller.GetEffectiveWeight(ct, big, both, out LootRollBias strongest, out float tm);
        Check("carpim 16 -> 4'e kirpilir", Near(w, 4f) && Near(tm, 4f), "w=" + w);
        w = LootRoller.GetEffectiveWeight(ct, tiny, both, out strongest, out tm);
        Check("carpim 0.1 -> 1/max = 0.25'e kirpilir", Near(w, 0.25f), "w=" + w);
        ct.maxBiasMultiplier = 2f;
        w = LootRoller.GetEffectiveWeight(ct, big, both, out strongest, out tm);
        Check("maxBiasMultiplier 2 ise 2'ye kirpilir", Near(w, 2f));
        ct.maxBiasMultiplier = 4f;
        List<LootDrop> one = LootRoller.Roll(ct, new LootRollContext { weaponType = WeaponType.Sword, dashHit = true }, () => 0.0);
        Check("drop.biasMultiplier <= max, totalMultiplier kirpik", one.Count == 1 && one[0].itemId == "big" && one[0].hasBias && one[0].biasMultiplier <= 4f + 1e-4f && Near(one[0].totalMultiplier, 4f));
        LootRollTable always = new LootRollTable { dropChance = 1f };
        always.entries.Add(new LootRollEntry("p", 1f));
        List<LootDrop> nb = LootRoller.Roll(always, plain, () => 0.0);
        Check("yanlilik yokken hasBias false ve carpan 1", nb.Count == 1 && !nb[0].hasBias && Near(nb[0].totalMultiplier, 1f));

        // Tabloda olmayan esya asla dusmez
        Random r2 = new Random(7);
        HashSet<string> seen = new HashSet<string>();
        LootRollTable hi = BiasTable(); hi.dropChance = 1f; hi.rolls = 3;
        for (int i = 0; i < 100000; i++)
            foreach (LootDrop dr in LootRoller.Roll(hi, biased, r2)) seen.Add(dr.itemId);
        Check("yalniz tablodaki esyalar duser", seen.SetEquals(new[] { "a", "b", "c" }));

        // Garantili dusus ve sahiplik
        LootRollTable g = new LootRollTable { dropChance = 0f };
        g.entries.Add(new LootRollEntry("x", 1f));
        g.guaranteed.Add(new LootRollGuaranteed { itemId = "key", count = 1, onlyIfNotOwned = true });
        Check("sahip degilse garantili duser", LootRoller.Roll(g, plain, () => 0.5, id => false).Count == 1);
        Check("sahipse garantili dusmez", LootRoller.Roll(g, plain, () => 0.5, id => id == "key").Count == 0);
        Check("isOwned null ise duser", LootRoller.Roll(g, plain, () => 0.5, null).Count == 1);
        g.guaranteed[0].onlyIfNotOwned = false;
        List<LootDrop> gd = LootRoller.Roll(g, plain, () => 0.5, id => true);
        Check("onlyIfNotOwned=false sahipken de duser, garantili isaretli", gd.Count == 1 && gd[0].guaranteed);
        Check("dropChance 0 -> normal dusus yok", LootRoller.Roll(BiasTableWith(0f), plain, () => 0.0).Count == 0);
        Check("bos tablo/null guvenli", LootRoller.Roll(null, plain, () => 0.0).Count == 0 && LootRoller.Roll(new LootRollTable(), plain, () => 0.0).Count == 0);
        // dropChance siniri: rng == chance dusmez
        Check("rng == dropChance -> dusmez", LootRoller.Roll(BiasTableWith(0.03f), plain, () => 0.03).Count == 0);
    }

    private static LootRollTable BiasTableWith(float chance) { LootRollTable t = BiasTable(); t.dropChance = chance; return t; }

    // ───────────────────────── 10 ─────────────────────────
    private static ShopLookups Lookups(string ownedWeaponSellDummy = null)
    {
        return new ShopLookups
        {
            ItemBuyPrice = id => 100 + id.Length * 7,
            ItemSellPrice = id => id == ItemIds.HamDemir ? 500 : 30,   // ham_demir'in satis fiyati alisin ustunde: ayar gerekmeli
            WeaponPrice = n => n == "Buyuk Kilic" ? 900 : n == "Igne" ? 10 : 0
        };
    }

    private static string OfferKey(List<ShopOffer> o)
    {
        StringBuilder sb = new StringBuilder();
        foreach (ShopOffer x in o) sb.Append(x.slotId).Append('/').Append(x.itemId ?? x.weaponName).Append('/').Append(x.totalQuantity).Append('/').Append(x.unitPrice).Append('|');
        return sb.ToString();
    }

    private static string DailyKey(List<ShopOffer> o)
    {
        StringBuilder sb = new StringBuilder();
        foreach (ShopOffer x in o) if (x.layer == ShopLayer.Daily) sb.Append(x.slotId).Append('/').Append(x.itemId).Append('/').Append(x.totalQuantity).Append('|');
        return sb.ToString();
    }

    private static void Shop()
    {
        ShopStockData stock = ShopStockDefaults.Create();
        ShopLookups lk = Lookups();
        string[] noOwned = new string[0];
        const int seed = 123456789;

        string k1 = OfferKey(ShopStockResolver.Resolve(stock, seed, 5, null, noOwned, lk));
        string k2 = OfferKey(ShopStockResolver.Resolve(ShopStockDefaults.Create(), seed, 5, null, noOwned, lk));
        Check("ayni tohum + gun -> ayni teklifler", k1 == k2 && k1.Length > 0);

        HashSet<string> distinct = new HashSet<string>();
        int diff = 0;
        string d0 = DailyKey(ShopStockResolver.Resolve(stock, seed, 0, null, noOwned, lk));
        for (int day = 1; day <= 30; day++)
        {
            string dk = DailyKey(ShopStockResolver.Resolve(stock, seed, day, null, noOwned, lk));
            distinct.Add(dk);
            if (dk != d0) diff++;
        }
        Check("farkli gunlerde gunluk teklifler cogunlukla farkli (" + diff + "/30)", diff >= 25 && distinct.Count >= 20);
        string s1 = DailyKey(ShopStockResolver.Resolve(stock, seed, 5, null, noOwned, lk));
        string s2 = DailyKey(ShopStockResolver.Resolve(stock, seed + 1, 5, null, noOwned, lk));
        Check("farkli tohum -> (buyuk olasilikla) farkli teklif", s1 != s2);

        // Yapi
        List<ShopOffer> offers = ShopStockResolver.Resolve(stock, seed, 5, null, noOwned, lk);
        int daily = 0; bool unique = true; HashSet<string> ids = new HashSet<string>();
        foreach (ShopOffer o in offers)
            if (o.layer == ShopLayer.Daily) { daily++; unique &= ids.Add(o.itemId); }
        Eq("gunluk yuva sayisi", 3, daily);
        Check("gunluk teklifler tekrarsiz", unique);
        Check("temel stok sinirsiz (b0 ham_demir)", offers[0].slotId == "b0" && offers[0].Unlimited && offers[0].itemId == ItemIds.HamDemir);

        // Satin alim: yalniz kalan adet azalir
        ShopOffer first = null;
        foreach (ShopOffer o in offers) if (o.layer == ShopLayer.Daily) { first = o; break; }
        List<string> bought = new List<string>();
        ShopStockResolver.RecordPurchase(bought, first.slotId, 1);
        List<ShopOffer> after = ShopStockResolver.Resolve(stock, seed, 5, bought, noOwned, lk);
        bool sameRoll = after.Count == offers.Count, remOk = true;
        for (int i = 0; i < offers.Count && sameRoll; i++)
        {
            sameRoll &= offers[i].slotId == after[i].slotId && offers[i].itemId == after[i].itemId && offers[i].totalQuantity == after[i].totalQuantity && offers[i].unitPrice == after[i].unitPrice;
            int expectRem = offers[i].slotId == first.slotId ? Math.Max(0, offers[i].totalQuantity - 1) : offers[i].remainingQuantity;
            remOk &= after[i].remainingQuantity == expectRem;
        }
        Check("satin alim secilen esyalari degistirmez", sameRoll);
        Check("satin alim kalan adedi 1 azaltir", remOk);
        ShopStockResolver.RecordPurchase(bought, first.slotId, 5);
        ShopOffer sold = null;
        foreach (ShopOffer o in ShopStockResolver.Resolve(stock, seed, 5, bought, noOwned, lk)) if (o.slotId == first.slotId) sold = o;
        Check("tukenince SoldOut, adet negatife dusmez", sold != null && sold.SoldOut && sold.remainingQuantity == 0);
        Eq("RecordPurchase tek satirda birlestirir", 1, bought.Count);
        Eq("anahtar bicimi", first.slotId + ":6", bought[0]);

        // Ozel stok: yalniz esya (Uyanis Ozu her 3 gun, offset 2)
        bool oreOk = true, itemsOnly = true; string oreBad = null;
        for (int day = -6; day <= 40; day++)
        {
            bool hasOre = false;
            foreach (ShopOffer x in ShopStockResolver.Resolve(stock, seed, day, null, noOwned, lk))
            {
                if (x.slotId == "s0") hasOre = x.itemId == ItemIds.UyanisOzu;
                if (x.layer != ShopLayer.Weapon && x.kind != ShopOfferKind.Item) itemsOnly = false;
            }
            if (hasOre != (((day - 2) % 3 + 3) % 3 == 0)) { oreOk = false; oreBad = oreBad ?? "gun " + day; }
        }
        Check("Uyanis Ozu yalniz (gun-2)%3==0 gunlerinde", oreOk, oreBad);
        Check("silah katmani disinda silah satilmaz", itemsOnly);

        // Silahlar: tek liste, her gun, birer adet
        ShopStockData ws = ShopStockDefaults.Create();
        ws.weaponNames.AddRange(new[] { "Buyuk Kilic", "Igne", "Buyuk Kilic", "", null, "Olmayan Silah" });
        bool everyDay = true, sameDaily = true;
        for (int day = 0; day < 20; day++)
        {
            List<ShopOffer> all = ShopStockResolver.Resolve(ws, seed, day, null, noOwned, lk);
            List<ShopOffer> w = all.FindAll(x => x.kind == ShopOfferKind.Weapon);
            everyDay &= w.Count == 2 && w[0].weaponName == "Buyuk Kilic" && w[1].weaponName == "Igne";
            sameDaily &= DailyKey(all) == DailyKey(ShopStockResolver.Resolve(stock, seed, day, null, noOwned, lk));
        }
        Check("silahlar her gun, tekrarsiz; fiyati olmayan atlanir", everyDay);
        Check("silah listesi gunluk cekimi degistirmez", sameDaily);
        ShopOffer sword = ShopStockResolver.Resolve(ws, seed, 7, null, noOwned, lk).Find(x => x.weaponName == "Buyuk Kilic");
        Check("silah teklifi: yuva, katman, fiyat 900, adet 1", sword != null && sword.slotId == "w:Buyuk Kilic"
            && sword.layer == ShopLayer.Weapon && sword.unitPrice == 900 && sword.remainingQuantity == 1);
        ShopOffer ownedSword = ShopStockResolver.Resolve(ws, seed, 7, null, new[] { "Buyuk Kilic" }, lk).Find(x => x.weaponName == "Buyuk Kilic");
        Check("sahip olunan silah listede, alinamaz", ownedSword != null && ownedSword.SoldOut);
        Check("silah aramasi yoksa silah satilmaz", !ShopStockResolver.Resolve(ws, seed, 7, null, noOwned, new ShopLookups()).Exists(x => x.kind == ShopOfferKind.Weapon));
        Check("bos silah listesi guvenli", ShopStockResolver.Resolve(new ShopStockData { weaponNames = null }, seed, 7, null, noOwned, lk).Count == 0);

        // Alis > satis
        bool buyGtSell = true; string bad = null; bool ironClamp = false;
        for (int day = 0; day < 60; day++)
            foreach (ShopOffer x in ShopStockResolver.Resolve(stock, seed, day, null, noOwned, lk))
            {
                if (x.kind != ShopOfferKind.Item) continue;
                int sell = ShopPricing.GetSellPrice(lk.ItemSellPrice(x.itemId));
                if (!(x.unitPrice > sell)) { buyGtSell = false; bad = bad ?? ("gun " + day + " " + x.itemId + " alis " + x.unitPrice + " satis " + sell); }
                if (x.itemId == ItemIds.HamDemir && x.unitPrice == 501) ironClamp = true;
            }
        Check("her esya teklifinde alis fiyati > satis fiyati", buyGtSell, bad);
        Check("satis fiyati alisin ustundeyse alis = satis+1 (501)", ironClamp);
        // Alis zaten yuksekse dokunulmaz
        bool plainPrice = true;
        foreach (ShopOffer x in ShopStockResolver.Resolve(stock, seed, 3, null, noOwned, lk))
            if (x.kind == ShopOfferKind.Item && x.itemId != ItemIds.HamDemir) plainPrice &= x.unitPrice == 100 + x.itemId.Length * 7;
        Check("normal fiyat katalog alisina esit", plainPrice);
        Check("MixSeed belirlenimci ve negatif olmayan", ShopStockResolver.MixSeed(1, 2) == ShopStockResolver.MixSeed(1, 2) && ShopStockResolver.MixSeed(-5, -9) >= 0 && ShopStockResolver.MixSeed(1, 2) != ShopStockResolver.MixSeed(2, 1));
        Check("null stok bos liste", ShopStockResolver.Resolve(null, 1, 1, null, null).Count == 0);
    }

    // ───────────────────────── 6b: v2 -> v3 ─────────────────────────
    private static SaveData V2Greatsword()
    {
        SaveData d = new SaveData();
        SaveMigrations.InitializeNewSave(d);
        d.saveVersion = 2;
        d.unlockedWeapons = new List<string> { "Starting Weapon", "Test Weapon", "Combo Dagger" };
        d.equippedWeaponName = "Test Weapon";
        d.weaponUpgrades.Add(new WeaponUpgradeEntry { weaponName = "Combo Dagger", upgradeLevel = 2 });
        d.weaponUpgrades.Add(new WeaponUpgradeEntry { weaponName = "Test Weapon", upgradeLevel = 7 });
        d.weaponSpecializations.Add(new WeaponSpecializationEntry { weaponName = "Test Weapon", specializationChoiceId = "secim" });
        WeaponProgressionEntry e = new WeaponProgressionEntry { weaponName = "Test Weapon" }; d.weaponProgressionState.entries.Add(e); // K22: GetOrCreateEntry kimlikle yazar; v2 satiri ham adla kurulur
        e.highestUpgradeLevel = 8; e.highestMilestoneLevel = 6; e.failureCount = 3;
        e.rarity = "Destansi"; e.oathId = "yemin"; e.legacyOathId = "eski";
        d.shopPurchasedSlots.AddRange(new[] { "d1:2", "s0:1", "s1:2" });
        d.totalGold = 321;
        d.persistentResourceWallet.SetAmount(ProgressionResourceType.Gold, 321);
        return d;
    }

    private static string FullSnapshot(SaveData d)
    {
        StringBuilder sb = new StringBuilder(Snapshot(d));
        sb.Append(";own=").Append(string.Join(",", d.unlockedWeapons)).Append(";eq=").Append(d.equippedWeaponName);
        sb.Append(";slots=").Append(string.Join(",", d.shopPurchasedSlots));
        foreach (WeaponSpecializationEntry s in d.weaponSpecializations) sb.Append(";s:").Append(s.weaponName).Append('=').Append(s.specializationChoiceId);
        foreach (WeaponProgressionEntry e in d.weaponProgressionState.entries)
            sb.Append(";x:").Append(e.weaponName).Append(',').Append(e.highestMilestoneLevel).Append(',').Append(e.failureCount).Append(',').Append(e.oathId);
        return sb.ToString();
    }

    private static void GreatswordMigration()
    {
        const string N = "Dikilita\u015F";
        SaveData d = V2Greatsword();
        string expected = FullSnapshot(d).Replace("Test Weapon", N).Replace("v=2;", "v=3;").Replace("s0:1,s1:2", "s0:2");
        List<string> notices = SaveMigrations.ApplyUpTo(d, 3);
        Eq("v2 -> v3: yalniz silah adi, surum ve ozel yuva degisir", expected, FullSnapshot(d));
        Check("sahiplik sirasi ve kusanma tasinir", d.unlockedWeapons.Count == 3 && d.unlockedWeapons[1] == N && d.equippedWeaponName == N);
        Eq("seviye tasinir", 7, d.GetWeaponLevel(N));
        Eq("uzmanlasma tasinir", "secim", d.GetWeaponSpecializationChoice(N));
        WeaponProgressionEntry e = d.weaponProgressionState.FindEntry(N);
        Check("nadirlik, yemin ve sayaclar tasinir", e != null && e.rarity == "Destansi" && e.oathId == "yemin" && e.legacyOathId == "eski"
            && e.highestUpgradeLevel == 8 && e.highestMilestoneLevel == 6 && e.failureCount == 3);
        Eq("tek bildirim", 1, notices.Count);
        string once = FullSnapshot(d);
        Check("ikinci Apply degistirmez", SaveMigrations.ApplyUpTo(d, 3).Count == 0 && once == FullSnapshot(d));

        SaveData none = new SaveData(); SaveMigrations.InitializeNewSave(none); none.saveVersion = 2;
        string before = FullSnapshot(none).Replace("v=2;", "v=3;");
        Check("silahi olmayan kayit: bildirim yok, yalniz surum", SaveMigrations.ApplyUpTo(none, 3).Count == 0 && FullSnapshot(none) == before);

        // Sahip degil ama dovulmus (kayit satiri var): ilerleme yine tasinir, sahiplik uydurulmaz.
        SaveData forged = V2Greatsword(); forged.unlockedWeapons.Remove("Test Weapon"); forged.equippedWeaponName = "Starting Weapon";
        Check("sahiplik uydurulmaz", SaveMigrations.ApplyUpTo(forged, 3).Count == 0 && !forged.unlockedWeapons.Contains(N) && forged.GetWeaponLevel(N) == 7);

        // Yeni silah zaten kayitliysa satirlar birlesir, yuksek olan kalir.
        SaveData both = V2Greatsword();
        both.unlockedWeapons.Add(N);
        both.weaponUpgrades.Add(new WeaponUpgradeEntry { weaponName = N, upgradeLevel = 9 });
        WeaponProgressionEntry t = new WeaponProgressionEntry { weaponName = N }; both.weaponProgressionState.entries.Add(t); // K22: GetOrCreateEntry iki adi tek satira cozer
        t.highestUpgradeLevel = 9; t.rarity = "Nadir"; t.oathId = "yeni";
        SaveMigrations.ApplyUpTo(both, 3);
        WeaponProgressionEntry m = both.weaponProgressionState.FindEntry(N);
        Check("birlesme: tek satir, yuksek ilerleme, var olan yemin", both.unlockedWeapons.FindAll(x => x == N).Count == 1
            && both.weaponUpgrades.FindAll(x => x.weaponName == N).Count == 1 && both.GetWeaponLevel(N) == 9
            && both.weaponProgressionState.entries.FindAll(x => x.weaponName == N).Count == 1
            && m.highestUpgradeLevel == 9 && m.highestMilestoneLevel == 6 && m.rarity == "Destansi" && m.oathId == "yeni");
        Check("eski ad hicbir yerde kalmaz", !FullSnapshot(both).Contains("Test Weapon"));

    }

    // ───────────────────────── 11 ─────────────────────────
    private static void Pulse()
    {
        PulseRing ring = new PulseRing();
        Eq("varsayilan halka uzunlugu 4", 4, ring.Steps.Count);
        bool seq = ring.Steps[0] == PulseTokenId.Kivilcim && ring.Steps[1] == PulseTokenId.Es && ring.Steps[2] == PulseTokenId.Yarik && ring.Steps[3] == PulseTokenId.Patlama;
        Check("varsayilan halka Kivilcim Es Yarik Patlama", seq);
        PulseTokenId[] got = new PulseTokenId[9];
        for (int i = 0; i < 9; i++) got[i] = ring.Advance();
        Check("Advance 4'te sarar (K Es Y P K Es Y P K)", got[4] == PulseTokenId.Kivilcim && got[8] == PulseTokenId.Kivilcim && got[7] == PulseTokenId.Patlama);
        Eq("9 adim sonra Head = 1", 1, ring.Head);
        ring.Reset();
        for (int i = 0; i < 4; i++) ring.Step();
        Eq("Step 4 kez -> Head 0 (sarar)", 0, ring.Head);

        PulseRing r = new PulseRing(new[] { PulseTokenId.Kivilcim });
        Eq("tek adim 3'e tamamlanir", 3, r.Steps.Count);
        Check("eksik adimlar Es", r.Steps[1] == PulseTokenId.Es && r.Steps[2] == PulseTokenId.Es);
        PulseTokenId[] twelve = new PulseTokenId[12];
        for (int i = 0; i < 12; i++) twelve[i] = PulseTokenId.Kivilcim;
        r.SetSteps(twelve);
        Eq("12 adim 8'e kirpilir", 8, r.Steps.Count);
        r.SetSteps(null);
        Eq("null -> 3 Es", 3, r.Steps.Count);
        r.SetSteps(new[] { PulseTokenId.Yarik, PulseTokenId.Yarik, PulseTokenId.Yarik });
        Eq("tam 3 adim korunur", 3, r.Steps.Count);
        r.SetSteps(new PulseTokenId[8]);
        Eq("tam 8 adim korunur", 8, r.Steps.Count);

        // Dinlenme: Aclik 1 tur dinlenir (PulseTokenLibrarySO vekili: gercek varsayilan restSteps=1)
        PulseRing a = new PulseRing(new[] { PulseTokenId.Aclik, PulseTokenId.Es, PulseTokenId.Kivilcim });
        List<bool> fired0 = new List<bool>();
        List<bool> rest0 = new List<bool>();
        for (int rev = 0; rev < 5; rev++)
        {
            PulseStep s0 = a.Step(); a.Step(); PulseStep s2 = a.Step();
            fired0.Add(s0.fired); rest0.Add(s0.resting);
            if (!s2.fired) { fired0.Add(false); }
        }
        Check("Aclik: tur1 ates, tur2 sessiz(dinlenme), tur3 ates, tur4 sessiz, tur5 ates",
            fired0[0] && !fired0[1] && fired0[2] && !fired0[3] && fired0[4] && !rest0[0] && rest0[1] && !rest0[2] && rest0[3]);
        PulseRing b = new PulseRing(new[] { PulseTokenId.Kivilcim, PulseTokenId.Es, PulseTokenId.Yarik });
        bool always = true, esSilent = true;
        for (int rev = 0; rev < 4; rev++) { always &= b.Step().fired; PulseStep es = b.Step(); esSilent &= !es.fired && !es.resting; always &= b.Step().fired; }
        Check("dinlenmesiz tokenlar her turda atesler", always);
        Check("Es adimi hicbir zaman atesleme/dinlenme degil", esSilent);
        Check("rest sayaci ates sonrasi 1", Rest1());
        int[] saved = a.CopyRest();
        PulseRing c = new PulseRing(a.Steps);
        c.Restore(a.Head, saved);
        Check("Restore Head ve dinlenmeyi geri yukler", c.Head == a.Head && c.GetRest(0) == a.GetRest(0));
        c.Restore(-1, null);
        Check("Restore gecersiz Head sarar (negatif)", c.Head == 2);
        a.SetSteps(a.Steps);
        Check("SetSteps dinlenmeyi sifirlar", a.GetRest(0) == 0 && a.Head == 0);
    }

    private static bool Rest1()
    {
        PulseRing x = new PulseRing(new[] { PulseTokenId.Aclik, PulseTokenId.Es, PulseTokenId.Es });
        x.Step();
        return x.GetRest(0) == 1;
    }

    // ───────────────────────── 12 ─────────────────────────
    private static void Rhythm()
    {
        const float tol = 0.2f;
        RhythmTracker r = new RhythmTracker();
        RhythmTracker.LandResult a = r.RegisterLanded(0f, tol);
        Check("ilk isabet: akortsuz, referans yok", !a.inTune && !r.HasReference && a.chain == 0);
        RhythmTracker.LandResult b = r.RegisterLanded(0.5f, tol);
        Check("ikinci isabet referansi kurar (0.5)", r.HasReference && Near(r.ReferenceInterval, 0.5f) && !b.inTune && b.chain == 0);
        RhythmTracker.LandResult c = r.RegisterLanded(1.0f, tol);
        Check("ayni aralikta ucuncu isabet akortlu", c.inTune && c.chain == 1);
        RhythmTracker.LandResult d = r.RegisterLanded(1.55f, tol);
        Check("tolerans icinde (0.55) akortlu, zincir 2", d.inTune && d.chain == 2 && Near(r.ReferenceInterval, 0.55f));
        RhythmTracker.LandResult e = r.RegisterLanded(2.65f, tol);   // aralik 1.1: referans 0.55 -> tolerans disi
        Check("tolerans disi aralik zinciri sifirlar", !e.inTune && e.chain == 0 && e.chainBroken);
        Check("...ve yeni referans olur (1.1)", Near(r.ReferenceInterval, 1.1f));
        RhythmTracker.LandResult f = r.RegisterLanded(3.75f, tol);
        Check("yeni referansla akort (1.1)", f.inTune && f.chain == 1);
        Check("iskalama zinciri sifirlar, true doner", r.RegisterMiss() && r.Chain == 0);
        Check("ikinci iskalama false", !r.RegisterMiss());
        Check("iskalama referansi korur", Near(r.ReferenceInterval, 1.1f));
        RhythmTracker.LandResult g = r.RegisterLanded(4.85f, tol);
        Check("iskalamadan sonra ayni aralik akortlu (zincir 1)", g.inTune && g.chain == 1);

        // Uzun bekleyis: lapse. Referans = azami aralik (1.6) iken 5 sn bekle
        RhythmTracker p = new RhythmTracker();
        p.RegisterLanded(0f, tol); p.RegisterLanded(1.6f, tol);
        RhythmTracker.LandResult q = p.RegisterLanded(3.2f, tol);
        Check("1.6 araliklarla akort kurulur", q.inTune && q.chain == 1);
        RhythmTracker.LandResult lapse = p.RegisterLanded(8.2f, tol);   // ham 5 sn, kirpilmis 1.6 (referansa esit) ama lapse
        Check("cok uzun bekleyis akort tutmaz (lapse)", !lapse.inTune && lapse.chain == 0, "inTune=" + lapse.inTune);
        Check("lapse olcumu kirpilmis aralik", Near(lapse.interval, 1.6f));
        // Sinir: tam MaxInterval*(1+tol) icinde lapse degil
        RhythmTracker s = new RhythmTracker();
        s.RegisterLanded(0f, tol); s.RegisterLanded(1.6f, tol);
        Check("1.9 sn (lapse siniri 1.92 icinde) akortlu olabilir", s.RegisterLanded(3.5f, tol).inTune);
        Check("kucuk aralik MinInterval'a kirpilir", Near(new RhythmTracker().RegisterLanded(0f, tol).interval, 0f) && RegisterQuick());
        Check("IsInTune sinir: tam tolerans akortlu", RhythmTracker.IsInTune(0.59f, 0.5f, 0.2f) && !RhythmTracker.IsInTune(0.61f, 0.5f, 0.2f));
        Check("IsInTune referans yoksa false", !RhythmTracker.IsInTune(0.5f, 0f, 0.2f));

        // Expire
        RhythmTracker x = new RhythmTracker();
        x.RegisterLanded(0f, tol); x.RegisterLanded(0.5f, tol); x.RegisterLanded(1f, tol);
        Check("Expire: erken -> false, zincir korunur", !x.Expire(2f, tol) && x.Chain == 1);
        Check("Expire: gec -> true, zincir sifir", x.Expire(5f, tol) && x.Chain == 0);

        // Zorla akort
        RhythmTracker y = new RhythmTracker();
        y.RegisterLanded(0f, tol);
        y.ForceNextInTune(0.4f, 1f);
        RhythmTracker.LandResult fr = y.RegisterLanded(1.2f, tol);
        Check("ForceNextInTune: akortlu ve forced", fr.inTune && fr.forced && fr.chain == 1);
        Check("zorlama tek kullanimlik", !y.RegisterLanded(5f, tol).forced);
        y.Reset();
        Check("Reset", y.Chain == 0 && !y.HasReference);
    }

    private static bool RegisterQuick()
    {
        RhythmTracker t = new RhythmTracker();
        t.RegisterLanded(0f, 0.2f);
        return Near(t.RegisterLanded(0.01f, 0.2f).interval, t.MinInterval);
    }

    // ───────────────────────── 13 ─────────────────────────
    private static Vec2f P(float x, float y) { return new Vec2f(x, y); }

    private static void Seam()
    {
        Check("X kesisir", SeamGeometry.SegmentsIntersect(P(0, 0), P(2, 2), P(0, 2), P(2, 0)));
        Check("paralel kesismez", !SeamGeometry.SegmentsIntersect(P(0, 0), P(1, 0), P(0, 1), P(1, 1)));
        Check("kesismeyen (cizgiler kesisir, parcalar degil)", !SeamGeometry.SegmentsIntersect(P(0, 0), P(1, 1), P(2, 0), P(3, -5)) && !SeamGeometry.SegmentsIntersect(P(0, 0), P(1, 0), P(2, -1), P(2, 1)));
        Check("uc uca degme kesisir", SeamGeometry.SegmentsIntersect(P(0, 0), P(1, 1), P(1, 1), P(2, 0)));
        Check("T degmesi kesisir", SeamGeometry.SegmentsIntersect(P(0, 0), P(2, 0), P(1, 0), P(1, 1)));
        Check("T degmesi (uc cizgi uzerinde, ters sira)", SeamGeometry.SegmentsIntersect(P(1, 1), P(1, 0), P(2, 0), P(0, 0)));
        Check("ust uste binen eslikli parcalar kesisir", SeamGeometry.SegmentsIntersect(P(0, 0), P(2, 0), P(1, 0), P(3, 0)));
        Check("esdogrusal ayrik parcalar kesismez", !SeamGeometry.SegmentsIntersect(P(0, 0), P(1, 0), P(2, 0), P(3, 0)));
        Check("tek noktada esdogrusal degme kesisir", SeamGeometry.SegmentsIntersect(P(0, 0), P(1, 0), P(1, 0), P(3, 0)));
        Check("dik kesisim", SeamGeometry.SegmentsIntersect(P(-1, 0), P(1, 0), P(0, -1), P(0, 1)));
        Check("simetri: kesisim sirasi onemsiz", SeamGeometry.SegmentsIntersect(P(0, 2), P(2, 0), P(2, 2), P(0, 0)));
        Check("noktasal parca (a==b) uzerinde", SeamGeometry.SegmentsIntersect(P(1, 1), P(1, 1), P(0, 0), P(2, 2)));
        Check("noktasal parca disinda", !SeamGeometry.SegmentsIntersect(P(1, 2), P(1, 2), P(0, 0), P(2, 2)));

        Vec2f[] sq = { P(0, 0), P(2, 0), P(2, 2), P(0, 2) };
        Vec2f cen = SeamGeometry.Centroid(sq, 4);
        Check("karenin agirlik merkezi (1,1)", Near(cen.x, 1f) && Near(cen.y, 1f));
        Vec2f c2 = SeamGeometry.Centroid(sq, 2);
        Check("ilk 2 noktanin merkezi (1,0)", Near(c2.x, 1f) && Near(c2.y, 0f));
        Vec2f c0 = SeamGeometry.Centroid(sq, 0);
        Check("count 0 -> (0,0)", c0.x == 0f && c0.y == 0f);
        Vec2f cn = SeamGeometry.Centroid(null, 3);
        Check("null dizi -> (0,0)", cn.x == 0f && cn.y == 0f);
        Vec2f cb = SeamGeometry.Centroid(sq, 99);
        Check("count dizi boyuna kirpilir", Near(cb.x, 1f) && Near(cb.y, 1f));

        Check("zit yonler 180", Near(SeamGeometry.AngleBetweenDeg(P(1, 0), P(-1, 0)), 180f, 1e-3f));
        Check("dik yonler 90", Near(SeamGeometry.AngleBetweenDeg(P(1, 0), P(0, 1)), 90f, 1e-3f));
        Check("ayni yon 0", Near(SeamGeometry.AngleBetweenDeg(P(3, 3), P(1, 1)), 0f, 1e-2f));
        Check("45 derece", Near(SeamGeometry.AngleBetweenDeg(P(1, 0), P(1, 1)), 45f, 1e-2f));
        Check("sifir vektor -> 0", SeamGeometry.AngleBetweenDeg(P(0, 0), P(1, 0)) == 0f);
        Check("aci simetrik", Near(SeamGeometry.AngleBetweenDeg(P(1, 0), P(-1, 2)), SeamGeometry.AngleBetweenDeg(P(-1, 2), P(1, 0)), 1e-3f));

        // Bonus: koni ve MoveToward
        Check("koni: onde ve menzilde", SeamGeometry.InCone(P(0, 0), P(1, 0), P(1, 0.1f), 2f, 90f));
        Check("koni: arkada degil", !SeamGeometry.InCone(P(0, 0), P(1, 0), P(-1, 0), 2f, 90f));
        Check("koni: menzil disinda degil", !SeamGeometry.InCone(P(0, 0), P(1, 0), P(3, 0), 2f, 90f));
        Vec2f mv = SeamGeometry.MoveToward(P(0, 0), P(10, 0), 3f);
        Check("MoveToward 3 birim", Near(mv.x, 3f) && Near(mv.y, 0f));
        Vec2f mv2 = SeamGeometry.MoveToward(P(0, 0), P(1, 0), 3f);
        Check("MoveToward hedefi asmaz", Near(mv2.x, 1f));
    }
}
