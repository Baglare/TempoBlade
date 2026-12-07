using System;
using System.Collections.Generic;

// Kaynak kod incelemesi (2026-12-07) Nabiz hatti, K19: Bestekar C08 Dogaclama hakki ve C10 Buyuk Beste ilerlemesi Vurgu
// cozumunde (saldirinin Hazirligi) degisir. Saldiri taahhutten once iptal edilirse cozumden onceki durum geri yuklenir;
// taahhut edilen iska / yanlis / affedilmis kalibin cezasi aynen kalir. Saf kurallar; calisma katmani EdgeComposerPerk.
public static partial class Program
{
    private static void MimariNabizBestekar()
    {
        // ── C08: erken iptal hakki beklemeye sokmaz ──
        ImproviseCharge ch = new ImproviseCharge { cooldown = 4f };
        float before = ch.Capture();
        Check("K19 C08: hak kullanilir", ch.TryUse(10f) && !ch.Ready(10.3f));
        ch.Restore(before);
        Check("K19 C08: erken iptalde hak geri gelir", ch.Ready(10.3f) && ch.TryUse(10.3f));
        Check("K19 C08: taahhut edilen kullanimda bekleme kalir", !ch.Ready(12f) && !ch.TryUse(14.2f) && ch.TryUse(14.31f));

        // Hak zaten beklemedeyken (cozum hakki kullanmadi) geri yukleme beklemeyi silmez.
        ImproviseCharge cd = new ImproviseCharge { cooldown = 4f };
        cd.TryUse(0f);
        float mid = cd.Capture();
        Check("K19 C08: beklemedeki hak kullanilamaz", !cd.TryUse(1f));
        cd.Restore(mid);
        Check("K19 C08: geri yukleme surmekte olan beklemeyi kisaltmaz", !cd.Ready(3.9f) && cd.Ready(4f));

        // ── C10: erken iptal edilen yanlis kalip ilerlemeyi sifirlamaz ──
        SuiteTracker s = new SuiteTracker { window = 10f, cooldown = 14f };
        s.Configure(new[] { "a", "b", "c" });
        s.OnAccentStarted("a", false, 1, 0f); s.OnAccentLanded(1, 0.1f);
        Eq("K19 C10: ilk adim indi", 1, s.Progress);
        SuiteTracker.State st = s.Capture();
        s.OnAccentStarted("c", false, 2, 1f);
        Eq("K19 C10: yanlis kalip cozumde sifirlar", 0, s.Progress);
        s.Restore(st);
        Eq("K19 C10: erken iptalde ilerleme geri gelir", 1, s.Progress);
        Check("K19 C10: iptal edilen kokun Vurgusu ilerletmez", !s.OnAccentLanded(2, 1.2f) && s.Progress == 1);
        Check("K19 C10: iptalden sonra dogru adim surer", !s.OnAccentStarted("b", false, 3, 2f) && !s.OnAccentLanded(3, 2.1f) && s.Progress == 2);

        // ── C10: erken iptal edilen affedilmis (C08) Vurgu ilerlemeyi sifirlamaz ──
        st = s.Capture();
        s.OnAccentStarted("c", true, 4, 3f);
        Eq("K19 C10: affedilmis Vurgu cozumde sifirlar", 0, s.Progress);
        s.Restore(st);
        Eq("K19 C10: erken iptalde affin sifirlamasi geri alinir", 2, s.Progress);

        // ── C10: erken iptal edilen final adayi finali ve beklemeyi tuketmez ──
        st = s.Capture();
        Check("K19 C10: final adayi guclenir", s.OnAccentStarted("c", false, 5, 4f));
        s.Restore(st);
        Check("K19 C10: iptal edilen finalin koku inemez", !s.OnAccentLanded(5, 4.1f) && s.Progress == 2);
        Check("K19 C10: final yeniden denenebilir ve iner", s.OnAccentStarted("c", false, 6, 5f) && s.OnAccentLanded(6, 5.1f) && s.Progress == 0);

        // ── Gercek hata (taahhut edildi, geri yukleme yok): mevcut ceza aynen ──
        SuiteTracker r = new SuiteTracker { window = 10f, cooldown = 14f };
        r.Configure(new[] { "a", "b", "c" });
        r.OnAccentStarted("a", false, 1, 0f); r.OnAccentLanded(1, 0.1f);
        r.OnAccentStarted("c", false, 2, 1f);
        Eq("K19 C10: taahhut edilen yanlis kalip sirayi bozar", 0, r.Progress);
        r.OnAccentStarted("a", false, 3, 2f); r.OnAccentLanded(3, 2.1f);
        r.OnAccentStarted("b", false, 4, 3f); // iska: inmedi
        Eq("K19 C10: inmeyen (iska) Vurgu ilerletmez", 1, r.Progress);
        r.OnAccentStarted("b", true, 5, 4f);
        Eq("K19 C10: taahhut edilen affedilmis Vurgu sifirlar", 0, r.Progress);

        // ── Bekleyen onceki kok geri yuklenir (onceki Vurgu henuz inmediyse kaybolmaz) ──
        SuiteTracker p = new SuiteTracker { window = 10f, cooldown = 14f };
        p.Configure(new[] { "a", "b", "c" });
        p.OnAccentStarted("a", false, 1, 0f);          // kok 1 bekliyor (henuz inmedi)
        SuiteTracker.State ps = p.Capture();
        p.OnAccentStarted("c", false, 2, 0.5f);        // yeni saldiri: bekleyen kok silinir
        p.Restore(ps);
        Check("K19 C10: iptalde onceki bekleyen kok geri gelir", !p.OnAccentLanded(1, 0.6f) && p.Progress == 1);

        // ── Sinir: bozuk durum ilerlemeyi 0..2 disina tasimaz ──
        SuiteTracker b = new SuiteTracker();
        b.Configure(new[] { "a", "b", "c" });
        b.Restore(new SuiteTracker.State { progress = 9 });
        Eq("K19 C10: geri yukleme ust siniri", 2, b.Progress);
        b.Restore(new SuiteTracker.State { progress = -3 });
        Eq("K19 C10: geri yukleme alt siniri", 0, b.Progress);
    }
}
