using System;

// M19 (S04 B): yoldaslarin rol bazli konumu (Iliski/CompanionPositioning, saf). Gercek oda ve hareket Unity Play Mode
// senaryosundadir (AstralGameplayPlaytest.MKYoldas: mky:konum:*).
public static partial class Program
{
    private static CompanionPoint Mkp(float x, float y) { return new CompanionPoint(x, y); }

    private static float MkpDot(CompanionPoint a, CompanionPoint b) { return a.x * b.x + a.y * b.y; }

    private static void MKYoldasKonum()
    {
        CompanionPoint player = Mkp(0f, 0f), enemy = Mkp(5f, 0f);
        foreach (int side in new[] { 1, -1 })
        {
            // Elyra: oyuncunun gerisinde (dusmanin karsi yonu), eksenden yana kayik, menzil icinde.
            CompanionPoint e = CompanionPositioning.Post(CompanionRole.ArkadanHasar, player, true, enemy, side);
            Check("Elyra oyuncunun gerisinde (" + side + ")", MkpDot(e - player, enemy - player) < 0f, e.x + "," + e.y);
            Check("Elyra oyuncudan atis mesafesinde (" + side + ")", Math.Abs(CompanionPoint.Distance(e, player) - CompanionPositioning.ElyraBackDistance) < 0.01f);
            Check("Elyra eksenden yana kayik: bicak hatti oyuncunun govdesinden gecmez (" + side + ")", Math.Abs(e.y) > 1.2f && Math.Sign(e.y) != Math.Sign(CompanionPositioning.Post(CompanionRole.ArkadanHasar, player, true, enemy, -side).y));
            Check("Elyra odagi menzilde (" + side + ")", CompanionPoint.Distance(e, enemy) <= CompanionPositioning.ElyraMaxToFocus + 0.01f);

            // Lilith: dusmanin yaninda, oyuncunun karsi kanadinda (kiskac); oyuncuyla dusman arasinda degil.
            CompanionPoint l = CompanionPositioning.Post(CompanionRole.Bitirici, player, true, enemy, side);
            Check("Lilith dusmana yakin (" + side + ")", Math.Abs(CompanionPoint.Distance(l, enemy) - CompanionPositioning.LilithFlankDistance) < 0.01f);
            Check("Lilith kanatta, oyuncu-dusman arasinda degil (" + side + ")", MkpDot(l - enemy, player - enemy) <= 0.05f * CompanionPositioning.LilithFlankDistance * 5f
                && Math.Abs(l.y) > 1.5f, l.x + "," + l.y);

            // Ozan: oyuncunun gerisinde yanda (tehdidin agirlik merkezinden uzak).
            CompanionPoint o = CompanionPositioning.Post(CompanionRole.HafifDestek, player, true, enemy, side);
            Check("Ozan tehditten oyuncudan daha uzak (" + side + ")", CompanionPoint.Distance(o, enemy) > CompanionPoint.Distance(player, enemy));
            Check("Ozan sarki mesafesinde (" + side + ")", Math.Abs(CompanionPoint.Distance(o, player) - CompanionPositioning.OzanShelterDistance) < 0.01f);
        }

        // Uc rol ayni durumda uc farkli yerde (eskiden hepsi oyuncuya sabit ofsetti, dusmana bakmiyordu).
        CompanionPoint pe = CompanionPositioning.Post(CompanionRole.ArkadanHasar, player, true, enemy, 1);
        CompanionPoint pl = CompanionPositioning.Post(CompanionRole.Bitirici, player, true, enemy, 1);
        CompanionPoint po = CompanionPositioning.Post(CompanionRole.HafifDestek, player, true, enemy, -1);
        Check("rollerin yerleri ayrisir", CompanionPoint.Distance(pe, pl) > 2f && CompanionPoint.Distance(pe, po) > 1f && CompanionPoint.Distance(pl, po) > 2f);

        // Dusman tarafi degisince yer de taraf degistirir (sabit ofset bunu yapmazdi).
        CompanionPoint left = CompanionPositioning.Post(CompanionRole.ArkadanHasar, player, true, Mkp(-5f, 0f), 1);
        Check("dusman soldayken Elyra sagda (gerisinde)", left.x > 0.5f && pe.x < -0.5f, left.x + " / " + pe.x);

        // Uzak odak: Elyra menzile girer.
        CompanionPoint far = CompanionPositioning.Post(CompanionRole.ArkadanHasar, player, true, Mkp(20f, 0f), 1);
        Check("uzak odak: atis yeri menzilde", CompanionPoint.Distance(far, Mkp(20f, 0f)) <= CompanionPositioning.ElyraMaxToFocus + 0.01f);

        // Odak yok: eski dinlenme ofsetleri (rol kimligi).
        Check("odaksiz Elyra eski yerde", CompanionPoint.Distance(CompanionPositioning.Post(CompanionRole.ArkadanHasar, Mkp(1f, 1f), false, enemy, 1), Mkp(2.8f, 2.6f)) < 0.01f);
        Check("ust uste dusen odak NaN uretmez", !float.IsNaN(CompanionPositioning.Post(CompanionRole.Bitirici, player, true, player, 1).x)
            && !float.IsNaN(CompanionPositioning.Post(CompanionRole.ArkadanHasar, player, true, player, -1).y));

        // Kanat: eksenin yanina gore.
        Eq("kanat ust", 1, CompanionPositioning.SideOf(player, enemy, Mkp(2f, 1f)));
        Eq("kanat alt", -1, CompanionPositioning.SideOf(player, enemy, Mkp(2f, -1f)));

        // Lilith bitirme noktasi: dusmanin yaninda, sabit -0,9/+0,2 yerine kanatta.
        CompanionPoint spot = CompanionPositioning.StrikeSpot(enemy, player, 1);
        Check("bitirme noktasi dusmana yakin", Math.Abs(CompanionPoint.Distance(spot, enemy) - CompanionPositioning.LilithStrikeDistance) < 0.01f);
    }

    private static void MKYoldasKipirti()
    {
        CompanionPoint cur = Mkp(0f, 0f);
        Check("ilk yer hemen", CompanionPositioning.ShouldRepost(false, 0f, 0f, cur, Mkp(0.1f, 0f)));
        Check("aralik dolmadan kucuk kayma yok", !CompanionPositioning.ShouldRepost(true, 0.3f, 0f, cur, Mkp(1.5f, 0f)));
        Check("aralik dolunca bile esik alti kayma yok (oyuncunun her adimi kopyalanmaz)", !CompanionPositioning.ShouldRepost(true, 5f, 0f, cur, Mkp(0.5f, 0f)));
        Check("aralik + esik: yer degisir", CompanionPositioning.ShouldRepost(true, CompanionPositioning.RepostInterval, 0f, cur, Mkp(1f, 0f)));
        Check("buyuk kayma (atilma) beklemez", CompanionPositioning.ShouldRepost(true, 0.05f, 0f, cur, Mkp(CompanionPositioning.RepostUrgentShift, 0f)));

        // Varis: olu bolgede durur, yaklastikca yavaslar, azami hizi asmaz.
        Eq("olu bolgede hiz 0", 0f, CompanionPositioning.ArriveSpeed(0.2f, 5.2f));
        Check("yakinda yavas", CompanionPositioning.ArriveSpeed(0.5f, 5.2f) < 2f);
        Eq("uzakta azami hiz", 5.2f, CompanionPositioning.ArriveSpeed(10f, 5.2f));
        Check("Lilith Elyra'dan, Elyra Ozan'dan hizli", CompanionPositioning.MaxSpeed(CompanionRole.Bitirici) > CompanionPositioning.MaxSpeed(CompanionRole.ArkadanHasar)
            && CompanionPositioning.MaxSpeed(CompanionRole.ArkadanHasar) > CompanionPositioning.MaxSpeed(CompanionRole.HafifDestek));

        // Benzetim: oyuncu 4 sn boyunca saga sabit yurur (her kare 0,05); eski sabit ofset her kare yer degistirirdi.
        // Yeni kural en cok RepostInterval'da bir yer degistirir.
        float t = 0f; int reposts = 0; bool has = false; float postedAt = 0f; CompanionPoint post = Mkp(0f, 0f);
        CompanionPoint enemyFixed = Mkp(8f, 2f);
        for (int i = 0; i < 240; i++, t += 1f / 60f)
        {
            CompanionPoint pl = Mkp(i * 0.05f, 0f);
            int side = 1;
            CompanionPoint want = CompanionPositioning.Post(CompanionRole.ArkadanHasar, pl, true, enemyFixed, side);
            if (CompanionPositioning.ShouldRepost(has, t, postedAt, post, want)) { if (has) reposts++; post = want; postedAt = t; has = true; }
        }
        Check("yurume boyunca yer degisimi sinirli (<= 4 sn / aralik)", reposts <= (int)(4f / CompanionPositioning.RepostInterval) + 1 && reposts >= 1, "yer degisimi " + reposts);
    }
}
