using System;
using System.Collections.Generic;

// Onaylanmis tasarim kararlari 2026-12-08, Arayuz hatti. K24 (M22): Skill Tree'de cift tiklama bugunku "Satin al"
// eylemine baglanir; aninda satin alma korunur, taslak / geri alma / toplu uygulama yoktur.
// PerkDoubleClick yalniz "bu tik ikinci tik mi" kararidir (saf). SkillTreePanel.OnNodeClick true gorunce Buy(id) cagirir;
// Buy -> SkillTreeManager.Unlock -> SkillTreeRules.Unlock. Ikinci grup bu zinciri gercek kuralla, panelin yaptigi gibi kurar.
// (K51 derleme yoklamasi ayrimi Omurga harness'inde: Tools/OmurgaHarness/KararArayuzTests.cs)
public static partial class Program
{
    private static void KararArayuzCiftTik()
    {
        float w = PerkDoubleClick.WindowSeconds;
        Check("cift tik suresi makul aralikta (0,15 - 0,5 sn): " + w, w >= 0.15f && w <= 0.5f);

        var c = new PerkDoubleClick();
        Check("ilk tik acmaz", !c.Register("D01", 10f));
        Check("ayni dugume sure icinde ikinci tik acar", c.Register("D01", 10f + w * 0.5f));
        Check("ucuncu tik yeni bir ilk tiktir (ikinci satin alma degil)", !c.Register("D01", 10f + w * 0.6f));
        Check("dorduncu tik yeni bir cift tiktir", c.Register("D01", 10f + w * 0.7f));

        c = new PerkDoubleClick();
        c.Register("D01", 0f);
        Check("tam surede gelen ikinci tik acar", c.Register("D01", w));
        c = new PerkDoubleClick();
        c.Register("D01", 0f);
        Check("sure gecince ikinci tik acmaz", !c.Register("D01", w + 0.01f));
        Check("gec kalan tik ilk tik sayilir: ardindan gelen acar", c.Register("D01", w + 0.02f));

        c = new PerkDoubleClick();
        c.Register("D01", 3f);
        Check("ayni karede (ayni an) ikinci tik acar", c.Register("D01", 3f));

        c = new PerkDoubleClick();
        c.Register("D01", 1f);
        Check("ikinci tik baska dugume denk geldi: acmaz", !c.Register("D02", 1.05f));
        Check("o dugume bir tik daha: acar (ilk tiki ikinci dugumdu)", c.Register("D02", 1.1f));
        c = new PerkDoubleClick();
        c.Register("D01", 1f);
        c.Register("D02", 1.05f);
        Check("A, B, A: ucuncu tik A icin ilk tiktir", !c.Register("D01", 1.1f));

        c = new PerkDoubleClick();
        c.Register("D01", 1f);
        c.Reset(); // surukleme, tekerlek, sag tik, bos alan, agac degisimi, plan kipi
        Check("araya giren hareket (Reset) bekleyen tiki unutturur", !c.Register("D01", 1.05f));
        Check("Reset'ten sonraki tik ilk tiktir: ardindan gelen acar", c.Register("D01", 1.1f));

        c = new PerkDoubleClick();
        c.Register("D01", 5f);
        Check("zaman geri giderse acmaz", !c.Register("D01", 4.9f));

        c = new PerkDoubleClick();
        Check("bos kimlik hic acmaz", !c.Register(null, 1f) && !c.Register(null, 1f) && !c.Register("", 1f) && !c.Register("", 1f));
        c.Register("D01", 2f);
        c.Register(null, 2.01f);
        Check("bos kimlik bekleyen tiki de unutturur", !c.Register("D01", 2.02f));

        c = new PerkDoubleClick();
        Check("yeni sayac sifir aninda da ilk tiki acmaz", !c.Register("D01", 0f));
    }

    /// <summary>
    /// Panelin zinciri: sol tik -> (cift tiksa) mevcut satin alma. Kural SkillTreeRules.Unlock'tur; cift tiklama ona hicbir
    /// sey eklemez ve hicbir denetimini atlamaz.
    /// </summary>
    private static void KararArayuzCiftTikSatinAlma()
    {
        SkillTreeRules rules = new SkillTreeRules { behaviourCheck = PerkRegistry.Has };
        SkillTreeSaveState s = SkState(2);
        var dc = new PerkDoubleClick();
        bool canEdit = true;
        int unlockCalls = 0;
        UnlockReason last = UnlockReason.UnknownPerk;
        float t = 100f;
        // SkillTreePanel.OnNodeClick'in sol tik dali: secim her tikta, satin alma yalniz cift tikta.
        Action<string> click = id =>
        {
            if (!dc.Register(id, t)) return;
            unlockCalls++;
            last = rules.Unlock(s, id, SkillFormKind.None, canEdit);
        };
        Func<string> snapshot = () => string.Join(",", s.Book("dash").unlockedPerkIds) + "|" + rules.AvailablePoints(s, "dash");

        Eq("baslangic: D01 alinabilir", UnlockReason.Ok, rules.CanUnlock(s, "D01", SkillFormKind.None, true));
        string before = snapshot();
        click("D01");
        Check("tek tik satin almaz, satin alma yoluna girmez", unlockCalls == 0 && snapshot() == before);
        t += PerkDoubleClick.WindowSeconds + 0.1f;
        click("D01");
        Check("sure gectikten sonraki tek tik de satin almaz", unlockCalls == 0 && snapshot() == before);
        t += 0.05f;
        click("D01");
        Check("cift tik acilabilir dugumu acar", unlockCalls == 1 && last == UnlockReason.Ok && s.Book("dash").Has("D01"));
        Eq("cift tik puani bir kez dusurur (Temel: 1 puan)", 1, rules.AvailablePoints(s, "dash"));

        before = snapshot();
        click("D01"); click("D01");
        Check("zaten acik dugumde cift tik: mevcut ret (AlreadyUnlocked), durum degismez",
            unlockCalls == 2 && last == UnlockReason.AlreadyUnlocked && snapshot() == before, last.ToString());

        click("D02"); click("D03");
        Check("ikinci tik baska dugume denk geldi: hicbiri acilmaz", unlockCalls == 2 && snapshot() == before);
        t += PerkDoubleClick.WindowSeconds + 0.1f;

        click("D07"); click("D07");
        Check("on kosulu eksik dugumde cift tik: mevcut ret, durum degismez",
            unlockCalls == 3 && last != UnlockReason.Ok && last == rules.CanUnlock(s, "D07", SkillFormKind.None, true) && snapshot() == before, last.ToString());

        click("D02"); click("D02");
        Check("son puanla cift tik: acar", unlockCalls == 4 && last == UnlockReason.Ok && rules.AvailablePoints(s, "dash") == 0);
        before = snapshot();
        click("D03"); click("D03");
        Check("puani yetmeyen dugumde cift tik: mevcut ret (NotEnoughPoints), durum degismez",
            unlockCalls == 5 && last == UnlockReason.NotEnoughPoints && snapshot() == before, last.ToString());

        // Hub disi (yalniz inceleme): kural ayni yerden reddeder. Panelde Buy bu durumda Unlock'a hic gitmeden durum yazar.
        SkillTreeSaveState other = SkState(3);
        s = other;
        canEdit = false;
        before = snapshot();
        click("D01"); click("D01");
        Check("Hub disinda cift tik: mevcut ret (NotEditableHere), durum degismez",
            last == UnlockReason.NotEditableHere && snapshot() == before, last.ToString());
    }
}
