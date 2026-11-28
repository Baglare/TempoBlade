using System;

// HUD saf mantigi: Alacak bosluk parcasi, butce centikleri, dokunus/basili tutma ayirici (Scripts/UI/HudMath.cs).
public static partial class Program
{
    static void HudGroups()
    {
        Group("H1 Alacak bosluk parcasi ve butce centikleri", HudSpan);
        Group("H2 Tus dokunus / basili tutma ayirici", HudTapHold);
    }

    private static void HudSpan()
    {
        NearEq("12/100 alacak, bos olcek: 0.12", 0.12f, HudMath.AlacakSpan01(12f, 100f, 0f));
        NearEq("olcek sonunu asmaz (dolu 0.95)", 0.05f, HudMath.AlacakSpan01(12f, 100f, 0.95f));
        NearEq("tam dolu olcekte parca yok", 0f, HudMath.AlacakSpan01(12f, 100f, 1f));
        NearEq("alacak 0: parca yok", 0f, HudMath.AlacakSpan01(0f, 100f, 0.3f));
        NearEq("max 0: parca yok", 0f, HudMath.AlacakSpan01(5f, 0f, 0.3f));
        NearEq("odeme: alacak azalinca parca daralir", 0.06f, HudMath.AlacakSpan01(6f, 100f, 0.5f));
        NearEq("shown01 sinirlanir (>1)", 0f, HudMath.AlacakSpan01(5f, 100f, 2f));

        NearEq("butce tam: her centik dolu", 1f, HudMath.NotchLevel(11, 12, 1f));
        NearEq("butce bos: ilk centik bos", 0f, HudMath.NotchLevel(0, 12, 0f));
        NearEq("butce yarim: 6. centik dolu", 1f, HudMath.NotchLevel(5, 12, 0.5f));
        NearEq("butce yarim: 7. centik bos", 0f, HudMath.NotchLevel(6, 12, 0.5f));
        NearEq("kismi centik", 0.5f, HudMath.NotchLevel(0, 12, 0.5f / 12f));
        int lit = 0;
        for (int i = 0; i < 12; i++) if (HudMath.NotchLevel(i, 12, 18f / 24f) >= 1f) lit++;
        Eq("18/24 butce = 9 dolu centik", 9, lit);
    }

    private static void HudTapHold()
    {
        var t = new TapHoldTracker();
        Eq("basmadan: yok", HudPress.None, t.Step(false, false, false, 0f, 0.4f));

        Eq("basis karesi: henuz yok", HudPress.None, t.Step(true, true, false, 1f, 0.4f));
        Eq("kisa tutus: yok", HudPress.None, t.Step(false, true, false, 1.2f, 0.4f));
        Eq("erken birakma: Tap", HudPress.Tap, t.Step(false, false, true, 1.25f, 0.4f));
        Eq("Tap sonrasi sessiz", HudPress.None, t.Step(false, false, false, 1.3f, 0.4f));

        Eq("ayni karede bas-birak: Tap", HudPress.Tap, t.Step(true, false, true, 2f, 0.4f));

        t.Step(true, true, false, 3f, 0.4f);
        Eq("esikte Hold (birakmadan)", HudPress.Hold, t.Step(false, true, false, 3.41f, 0.4f));
        Eq("Hold tekrar ates etmez", HudPress.None, t.Step(false, true, false, 3.6f, 0.4f));
        Eq("Hold sonrasi birakma Tap vermez", HudPress.None, t.Step(false, false, true, 3.7f, 0.4f));
        Check("Hold sonrasi bosta", !t.Active);

        t.Step(true, true, false, 5f, 0.4f);
        Eq("gec yakalanan birakma (esik asilmis): Hold, Tap degil", HudPress.Hold, t.Step(false, false, true, 5.9f, 0.4f));
        Check("sonra bosta", !t.Active);

        t.Step(true, true, false, 7f, 0.4f);
        t.Reset();
        Eq("Reset sonrasi birakma: yok", HudPress.None, t.Step(false, false, true, 7.1f, 0.4f));
    }
}
