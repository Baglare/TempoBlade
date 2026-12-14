// UI-02B · P19 forma bagli premium Tempo HUD'un saf kurallari (Astra Entegrasyon.json v2). Unity bagimliligi yoktur;
// Tools/UIHarness dogrudan derler. Esik, dolum ve kademe MEKANIGI burada tanimlanmaz: esikler TempoManager'dan gelir,
// bu sinif yalniz hangi katmanin hangi form/kademede gorunecegini ve tasarim birimindeki konumlari soyler.
using System;

/// <summary>P19 katmanlari (cizim sirasiyla).</summary>
public enum TempoV2Part
{
    Base, Fill, Veins, Energy, Corona, Wing, Crest, Stump, Frame, Inlay, Point, Light, Notch, Eclipse, OverflowMask, OverflowFrame
}

public static class TempoMeterV2Rules
{
    // Ortak tuval: 680x220 tasarim birimi, sol ust koken, kaynak 2x (1360x440).
    public const float DesignW = 680f, DesignH = 220f, SourceScale = 2f;
    public const float MedalX = 150f, MedalY = 108f;
    public const float ChannelX = 212f, ChannelY = 86f, ChannelW = 410f, ChannelH = 42f;
    public const float StoneY = 133f;
    /// <summary>Insan (B) cercevesinde ust tas isigi alt isigin 109 kaynak pikseli yukarisinda.</summary>
    public const float HumanUpperStoneDy = 109f / SourceScale;
    public const float TemplateCenterX = 703f / SourceScale, TemplateCenterY = 266f / SourceScale;
    public const float NotchX = 212f, NotchY = 70f, NotchW = 30f, NotchH = 5f;
    public const int NotchCount = 12;
    public const float NotchStep = 380f / 11f;
    public const float OverflowInnerX = 626f, OverflowInnerY = 92.3f, OverflowInnerW = 64f, OverflowInnerH = 29.4f;
    /// <summary>Taskin cercevesi ve maskesi dosyadaki konumundan bu kadar saga tasinir (tasarim birimi).</summary>
    public const float OverflowLayerDx = 20f;

    /// <summary>Astra'nin ornek esikleri; Insan (B) cercevesindeki gomulu tas yuvalari bu oranlarda cizildi.</summary>
    public static readonly float[] SampleThresholds = { 0.34f, 0.67f, 0.90f };

    /// <summary>Ornek dolum parlakligi ve damar alfasi (T0..T4).</summary>
    private static readonly float[] FillFactors = { 0.5f, 0.77f, 0.95f, 1.1f, 0.79f };
    private static readonly float[] VeinAlphas = { 0f, 0.33f, 0.74f, 0.96f, 0.38f };

    /// <summary>TempoBladeForm sirasi: 0 None (Karma) → A Restorasyon, 1 Human → B Astral Ihtisam, 2 Demon → C Yasayan Kilic.</summary>
    public static char Direction(int formIndex) => formIndex == 1 ? 'b' : formIndex == 2 ? 'c' : 'a';

    public static string DirectionLabel(int formIndex) =>
        formIndex == 1 ? "B · Astral İhtişam" : formIndex == 2 ? "C · Yaşayan Kılıç" : "A · Restorasyon";

    /// <summary>Etkin kademe (0..4) sinirlanir; T4 yalniz Taskin (TempoManager.EffectiveTierIndex).</summary>
    public static int ClampTier(int effectiveTier) => effectiveTier < 0 ? 0 : (effectiveTier > 4 ? 4 : effectiveTier);

    /// <summary>
    /// Katman bu form ve etkin kademede gorunur mu (Entegrasyon.json forms tablosu). Forma ozgu parcalar (kanat, tepe,
    /// cerceve, kakma, kutuk) yalniz o formun yonunde cizilir; ayni anda tek cerceve/kanat/tepe ailesi.
    /// </summary>
    public static bool Shows(int formIndex, int effectiveTier, TempoV2Part part)
    {
        int t = ClampTier(effectiveTier);
        char d = Direction(formIndex);
        bool t4 = t == 4;
        switch (part)
        {
            case TempoV2Part.Base:
            case TempoV2Part.Fill:
            case TempoV2Part.Veins:
            case TempoV2Part.Energy:
            case TempoV2Part.Frame:
            case TempoV2Part.Notch:
            case TempoV2Part.Light:
                return true;
            case TempoV2Part.Corona: return !t4;
            case TempoV2Part.Eclipse:
            case TempoV2Part.OverflowMask:
            case TempoV2Part.OverflowFrame:
                return t4;
            case TempoV2Part.Point: return d != 'b'; // B'nin tas yuvalari cercevenin ozgun parcasi; fazladan elmas cizilmez
            case TempoV2Part.Stump: return d == 'b' && t <= 1;
            case TempoV2Part.Crest: return d == 'c' || t >= 2;
            case TempoV2Part.Wing: return d == 'c' ? t >= 1 : t >= 3;
            case TempoV2Part.Inlay: return d == 'a' ? t >= 3 : d == 'c' && t >= 2; // tempo_b_inlay istege bagli, varsayilan kapali
        }
        return false;
    }

    /// <summary>Taskin ucu: T4'te ya da taskin bos degilken gorunur; bosken sahte dolum yok.</summary>
    public static bool ShowOverflow(float overflow01, int effectiveTier) => overflow01 > 0.005f || ClampTier(effectiveTier) == 4;

    /// <summary>Madalyondaki rakam: kademe (T4'te 3 kalir).</summary>
    public static int Digit(int tier) => tier < 0 ? 0 : (tier > 3 ? 3 : tier);

    /// <summary>Kademe tasi (i = 0..2) yanik mi: kademe i+1'e ulasildiysa.</summary>
    public static bool StoneLit(int index, int tier) => tier > index;

    /// <summary>Tas merkezi x (tasarim birimi) = 212 + 410 × etkin esik orani.</summary>
    public static float StoneX(float threshold01) => ChannelX + ChannelW * Clamp01(threshold01);

    public static float NotchXAt(int i) => NotchX + i * NotchStep;

    /// <summary>Dolum parlakligi 0..1 (ornek carpanin en buyugune bolunmus; T0 sonuk, T3 tam, T4 tutulmada geri cekilir).</summary>
    public static float FillBrightness(int effectiveTier) => FillFactors[ClampTier(effectiveTier)] / 1.1f;

    public static float VeinAlpha(int effectiveTier) => VeinAlphas[ClampTier(effectiveTier)];

    /// <summary>
    /// Insan (B) cercevesinin agiz seridi parcali esleme ankrajlari (kaynak pikseli): 424 / 703 / 973 / 1162 / 1244
    /// gercek esiklere tasinir. Madalyon (x &lt; 424) ve uc (x &gt; 1244) yerinde kalir. Esikler sirali degilse ya da kanal
    /// disina tasarsa ornek konuma dusulur (bozuk cizim yerine guvenli gorunum).
    /// </summary>
    public static float[] HumanFrameAnchors(float t1, float t2, float t3, out float[] target)
    {
        float[] source = { 0f, 424f, 703f, 973f, 1162f, 1244f, 1360f };
        bool ok = t1 > 0.02f && t2 > t1 + 0.02f && t3 > t2 + 0.02f && t3 < 0.98f;
        if (!ok) { t1 = SampleThresholds[0]; t2 = SampleThresholds[1]; t3 = SampleThresholds[2]; }
        const float a = 424f, w = 820f;
        target = new[] { 0f, a, a + w * t1, a + w * t2, a + w * t3, 1244f, 1360f };
        return source;
    }

    /// <summary>Parcali esleme: kaynak x'i (piksel) hedef x'e tasir (dogrusal, ankrajlar arasi).</summary>
    public static float MapX(float x, float[] source, float[] target)
    {
        if (x <= source[0]) return target[0] + (x - source[0]);
        for (int i = 0; i < source.Length - 1; i++)
        {
            if (x > source[i + 1]) continue;
            float k = (x - source[i]) / (source[i + 1] - source[i]);
            return target[i] + (target[i + 1] - target[i]) * k;
        }
        return target[target.Length - 1] + (x - source[source.Length - 1]);
    }

    /// <summary>Katman gecisi: gorunur alfasini hedefe sabit hizla tasir (form ve kademe gecisleri ust uste binmez).</summary>
    public static float StepAlpha(float current, bool visible, float dt, float seconds, bool instant)
    {
        float target = visible ? 1f : 0f;
        if (instant || seconds <= 0f) return target;
        float step = dt / seconds;
        if (Math.Abs(target - current) <= step) return target;
        return current + (target > current ? step : -step);
    }

    /// <summary>Kanat acilimi: alfa 0..1 → olcek 0.55..1 (madalyon merkezinden), yumusak cikis.</summary>
    public static float WingUnfold(float alpha01)
    {
        float a = Clamp01(alpha01);
        float e = 1f - (1f - a) * (1f - a) * (1f - a);
        return 0.55f + 0.45f * e;
    }

    private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
}
