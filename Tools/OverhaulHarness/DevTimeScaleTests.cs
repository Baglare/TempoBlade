// Developer Mode zaman tabani (TimeScaleRules.Decide baseScale): taban 1 iken eski kural, degilse taban uygulanir,
// istekler tabanla carpilir, duraklatma dokunulmaz, taban 1'e donunce kendi degeri birakilir.
public static partial class Program
{
    private static void DevZamanTabani()
    {
        TimeScaleRules.Decision a = TimeScaleRules.Decide(1f, false, 1f, true, 0.12f, 1f);
        TimeScaleRules.Decision b = TimeScaleRules.Decide(1f, false, 1f, true, 0.12f);
        Check("taban 1: eski kural", a.write == b.write && System.Math.Abs(a.scale - b.scale) < 1e-6f);
        TimeScaleRules.Decision slow = TimeScaleRules.Decide(1f, false, 1f, false, 1f, 0.25f);
        Check("istek yokken taban yazilir ve sahiplenilir", slow.write && System.Math.Abs(slow.scale - 0.25f) < 1e-6f && slow.owning);
        TimeScaleRules.Decision hs = TimeScaleRules.Decide(0.25f, true, 0.25f, true, 0.12f, 0.25f);
        Check("istek tabanla carpilir", System.Math.Abs(hs.scale - 0.03f) < 1e-5f);
        TimeScaleRules.Decision fast = TimeScaleRules.Decide(1f, false, 1f, false, 1f, 2f);
        Check("hizlandirma 1'in ustune cikar", System.Math.Abs(fast.scale - 2f) < 1e-6f);
        TimeScaleRules.Decision paused = TimeScaleRules.Decide(0f, true, 0.25f, false, 1f, 0.25f);
        Check("duraklatma dokunulmaz", !paused.write);
        TimeScaleRules.Decision back = TimeScaleRules.Decide(0.25f, true, 0.25f, false, 1f, 1f);
        Check("taban 1'e donunce kendi degeri birakilir", back.write && System.Math.Abs(back.scale - 1f) < 1e-6f && !back.owning);
    }
}
