using System;

// Asama 3: tehlikeler (patlama, tuzak bagi) savunma sistemine baglandi. Saf kurallar.
public static partial class Program
{
    static void HazardGroups()
    {
        Group("H3-1 Patlama tehdidi: Kamikaze ile ayni kural", H3Burst);
        Group("H3-2 Tuzak bagi: Dash ile gecis, Parry yok", H3Tether);
        Group("H3-3 Halkadan Dash ile cikis ve tek odul", H3AreaLeave);
        Group("H3-4 Kilic savurusu bagi keser", H3Sweep);
    }

    private static void H3Burst()
    {
        ThreatInfo i = ThreatInfo.Hazard(7, ThreatQuality.Elite, "unstableCore", true);
        Check("alan agirligi", i.weight == ThreatWeight.Area);
        Check("Parry ile sondurulur", ThreatLedger.Allows(i, ThreatOutcome.Parried));
        Check("Dash ile kacinilir", ThreatLedger.Allows(i, ThreatOutcome.Dodged));
        Check("Kanli Kabul calismaz", !ThreatLedger.Allows(i, ThreatOutcome.BloodAccepted));
        Check("Gard calismaz", !ThreatLedger.Allows(i, ThreatOutcome.Guarded));
        Check("Takas yok", !ThreatLedger.Allows(i, ThreatOutcome.Clashed));
        Check("mermi sayilmaz", !i.isProjectile);
    }

    private static void H3Tether()
    {
        ThreatInfo i = ThreatInfo.Hazard(7, ThreatQuality.Elite, "tether", false);
        Check("Parry yok", !ThreatLedger.Allows(i, ThreatOutcome.Parried) && !ThreatLedger.Allows(i, ThreatOutcome.PerfectParried));
        Check("Dash ile gecilir", ThreatLedger.Allows(i, ThreatOutcome.Dodged));
        Check("Kanli Kabul yok", !ThreatLedger.Allows(i, ThreatOutcome.BloodAccepted));
        ThreatLedger led = new ThreatLedger();
        int id = led.Issue(i, 0f, 0f);
        Check("Parry denemesi sonucu yazmaz", led.Defend(id, ThreatOutcome.Parried, 0f).outcome == ThreatOutcome.Pending);
        Check("tehdit hala acik", led.Get(id).IsOpen);
    }

    private static void H3AreaLeave()
    {
        ThreatLedger led = new ThreatLedger();
        ThreatRecord r = led.Get(led.Issue(ThreatInfo.Hazard(7, ThreatQuality.Elite, "unstableCore", true), 0f, 0.8f));
        r.areaCircle = true; r.areaCenterX = 0f; r.areaCenterY = 0f; r.areaRadius = 1.6f;
        Check("halkada durmak kacinma degil", !ThreatLedger.AreaLeaveDodge(r, true));
        Check("Dash'siz disarida durmak kacinma degil (odul yok)", !ThreatLedger.AreaLeaveDodge(r, false));
        r.dashStartedInside = true;
        Check("halkada Dash'e baslayip cikan kacinmis", ThreatLedger.AreaLeaveDodge(r, false));
        Check("ilk kacinma odullu", led.Defend(r.id, ThreatOutcome.Dodged, 0.8f).first);
        Check("ikinci cozum odulsuz", !led.Defend(r.id, ThreatOutcome.Dodged, 0.8f).first);
    }

    private static bool Sw(float a0x, float a0y, float b0x, float b0y, float a1x, float a1y, float b1x, float b1y, float px, float py, float qx, float qy)
    {
        return SweepGeometry.SweptBladeCrossesSegment(a0x, a0y, b0x, b0y, a1x, a1y, b1x, b1y, px, py, qx, qy);
    }

    private static void H3Sweep()
    {
        // Oyuncu orijinde, bicak 0.3-1.5 arasi; yukaridan saga 90 derece savurus.
        Check("bicak bagin ustunden gecer (kirisin icinde)", Sw(0f, 0.3f, 0f, 1.5f, 0.3f, 0f, 1.5f, 0f, 0.4f, 1.0f, 1.0f, 0.4f));
        // Gercek kare: ~20 derece; bag iki ucu da tarama disinda, ortasindan kesilir.
        Check("kare basina 20 derece savurus bagi keser", Sw(0f, 0.3f, 0f, 1.5f, 0.103f, 0.282f, 0.513f, 1.41f, -0.3f, 1.0f, 0.6f, 1.0f));
        Check("20 derecelik karenin onundeki bag bu karede kesilmez", !Sw(0f, 0.3f, 0f, 1.5f, 0.103f, 0.282f, 0.513f, 1.41f, 0.9f, 0.3f, 1.2f, 0.9f));
        Check("bagi kesen dik bag", Sw(0f, 0.3f, 0f, 1.5f, 0.3f, 0f, 1.5f, 0f, -1f, 1f, 3f, 1f));
        Check("menzil disindaki bag kesilmez", !Sw(0f, 0.3f, 0f, 1.5f, 0.3f, 0f, 1.5f, 0f, 2f, 2f, 3f, 2f));
        Check("arkadaki bag kesilmez", !Sw(0f, 0.3f, 0f, 1.5f, 0.3f, 0f, 1.5f, 0f, -1f, -1f, -2f, -1.5f));
        Check("tarama alaninin icindeki kisa bag kesilir", Sw(0f, 0.3f, 0f, 1.5f, 0.3f, 0f, 1.5f, 0f, 0.6f, 0.6f, 0.7f, 0.7f));
        Check("hareketsiz bicak bagi kesmez", !Sw(0f, 0.3f, 0f, 1.5f, 0f, 0.3f, 0f, 1.5f, 0.5f, 0.5f, 1f, 0.2f));
        Check("Crosses: carpraz", SweepGeometry.Crosses(0f, 0f, 2f, 2f, 0f, 2f, 2f, 0f));
        Check("Crosses: paralel degil", !SweepGeometry.Crosses(0f, 0f, 2f, 0f, 0f, 1f, 2f, 1f));
    }
}
