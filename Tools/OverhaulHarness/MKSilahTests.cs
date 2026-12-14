using System;

// M/K silah hatti (M18, K20, K49): temas ani tahmini ve kombo penceresi (WeaponContactTiming), saf.
public static partial class Program
{
    private static void MKSilahGroups()
    {
        Group("MK-Silah K49 beklenen ilk temas (yay acisi, atilma vurusu)", MKSilahTemas);
        Group("MK-Silah M18 kombo penceresi agir silahta yasal andan once kapanmaz", MKSilahKomboPenceresi);
    }

    private static void MKSilahTemas()
    {
        // Olcum (k12-k49-olcum-2026-12-09): ilk temas ~ hazirlik + savurus x (yay/2 - 30)/yay; dar yayda savurus basi.
        NearEq("K49: Mizrak (35 derece) savurus basinda temas", 0f, WeaponContactTiming.ContactFraction(35f, false));
        NearEq("K49: cift bicak (70) savurusun ~%7'si", (35f - 30f) / 70f, WeaponContactTiming.ContactFraction(70f, false));
        NearEq("K49: Kilic (100) savurusun %20'si", 0.2f, WeaponContactTiming.ContactFraction(100f, false));
        NearEq("K49: Tirpan (160) savurusun ~%31'i", 50f / 160f, WeaponContactTiming.ContactFraction(160f, false));
        NearEq("K49: atilma vurusu savurus basinda", 0f, WeaponContactTiming.ContactFraction(160f, true));
        Check("K49: hicbir yayda eski 'yarisi'ni asmaz", WeaponContactTiming.ContactFraction(3600f, false) <= 0.5f
            && WeaponContactTiming.ContactFraction(0f, false) >= 0f);
        // Olculen gercek isabetle karsilastirma (Kilic hazirlik 0,11 sn, savurus 0,14): olcum ~0,13; eski bildirim 0,18.
        float sword = WeaponContactTiming.ExpectedContact(0.11f, 0.14f, 100f, false);
        Check("K49: Kilic bildirimi olcume 15 ms icinde (eski 50 ms gec)", Math.Abs(sword - 0.13f) <= 0.015f, sword.ToString("F3"));
        float spear = WeaponContactTiming.ExpectedContact(0.122f, 0.14f, 35f, false);
        NearEq("K49: Mizrak bildirimi hazirlik sonu", 0.122f, spear);
        NearEq("K49: negatif hazirlik 0'a kirpilir", 0f, WeaponContactTiming.ExpectedContact(-1f, 0.14f, 35f, false));
    }

    private static void MKSilahKomboPenceresi()
    {
        // Savas Cekici (Coken Yildiz / Babanin Boynuzu) ilk adimi: hazirlik 0,08 x 1,18 + 0,18; savurus 0,14;
        // ritim max(0,6; 1,24) x 1,08 x 1,18; pencere 0,8 x 0,85 (WeaponArchetypeDefaults).
        float windup = 0.08f * 1.18f + 0.18f, active = 0.14f, cadence = 1.24f * 1.08f * 1.18f;
        float recovery = ActionSpec.RecoveryForCadence(cadence, windup, active, 0.6f, 0.12f);
        float legal = windup + active + 0.6f * recovery;
        NearEq("M18: model sonraki saldiriyi ritimde yasal yapar", cadence, legal, 0.002f);
        float untilLegal = legal - windup; // pencere darbede (etkin baslangici) acilir
        float own = 0.8f * 0.85f;
        Check("M18 hata kaniti: eski pencere yasal andan once kapaniyordu", own < untilLegal, own.ToString("F3") + " < " + untilLegal.ToString("F3"));
        float w = WeaponContactTiming.ComboWindow(own, untilLegal, 0.18f);
        Check("M18: yeni pencere yasal andan sonra en az girdi tamponu kadar acik", w >= untilLegal + 0.18f - 1e-4f, w.ToString("F3"));
        // Buyuk Kilic (Dikilitas, hiz 0,8): ritim 1,0195 > 0,954 (ayni hata).
        float gsCad = 0.8f * 1.08f * 1.18f;
        float gsLegal = windup + active + 0.6f * ActionSpec.RecoveryForCadence(gsCad, windup, active, 0.6f, 0.12f);
        Check("M18: Dikilitas da eski pencerede kaliyordu", windup + own < gsLegal, (windup + own).ToString("F3") + " < " + gsLegal.ToString("F3"));
        // Hafif silahta pencere zaten uzunsa degismez.
        NearEq("M18: kendi penceresi yeterliyse aynen kalir", 0.7875f, WeaponContactTiming.ComboWindow(0.7875f, 0.44f, 0.18f));
        NearEq("M18: serit bittiyse (yasal) kendi penceresi", 0.6f, WeaponContactTiming.ComboWindow(0.6f, 0f, 0.18f));
    }
}
