// UI-02 HUD cekirdegi saf kurallari: ayri Can gostergesi, boss can bari ve faz elmaslari, Can-Tempo olcek alternatifleri,
// ortak katman tablosu. Unity bagimliligi yoktur; Tools/UIHarness dogrudan derler.
using System;

// ---------------------------------------------------------------- katmanlar

/// <summary>
/// Ortak katman (sortingOrder) tablosu. Degerler UI-01 §1.1'de olculen mevcut sayilarin aynisidir; yeni kod sayi yazmaz,
/// buradan okur. Eski paneller kendi sayilarini UI-03..05'te yeniden giydirilirken bu tabloya baglar.
/// </summary>
public static class UILayers
{
    public const int Hud = 15;
    public const int HudBoss = 16;
    public const int Bubble = 120;
    public const int CompanionField = 140;
    public const int Training = 150;
    public const int Dialogue = 190;
    public const int Codex = 195;
    public const int SkillTree = 196;
    public const int DonanSaniye = 205;
    public const int FormChoice = 220;
    public const int Story = 225;
    public const int RunReport = 230;
    public const int Modal = 400;
    public const int Toast = 450;
    public const int Tooltip = 480;
    public const int Notice = 500;
    public const int Transition = 999;
}

// ---------------------------------------------------------------- Can gostergesi

/// <summary>Kalp motifi: Karma siyah/kizil cift kalp, Insan siyah kalp, Iblis kizil kalp (UI-K02).</summary>
public enum HeartVariant { KarmaDual, HumanBlack, DemonCrimson }

/// <summary>
/// Ayri Can gostergesinin saf kurali. Her formda tek HP havuzu: gosterge yalniz current/max okur, forma gore yalniz motif
/// degisir. Esik ve sayi oynanis kodundadir (PlayerCombat); burada yalniz gorunum orani.
/// </summary>
public static class HeartHealthRules
{
    public const float LowHealth01 = 0.3f;
    public const float CriticalHealth01 = 0.15f;

    /// <summary>TempoBladeForm sirasi: 0 None (Karma), 1 Human, 2 Demon.</summary>
    public static HeartVariant VariantFor(int formIndex)
    {
        switch (formIndex)
        {
            case 1: return HeartVariant.HumanBlack;
            case 2: return HeartVariant.DemonCrimson;
            default: return HeartVariant.KarmaDual;
        }
    }

    public static string VariantLabel(HeartVariant v)
    {
        switch (v)
        {
            case HeartVariant.HumanBlack: return "İnsan";
            case HeartVariant.DemonCrimson: return "İblis";
            default: return "Karma";
        }
    }

    public static float Fill01(float current, float max)
    {
        if (max <= 0f || float.IsNaN(current)) return 0f;
        float v = current / max;
        return v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>
    /// Ekrandaki sayi: yukari yuvarlanir (0.4 can kalan oyuncu "0" gormez; olum yalniz gercek 0'da). Ust sinir max.
    /// </summary>
    public static int DisplayValue(float current, float max)
    {
        if (current <= 0f) return 0;
        int c = (int)Math.Ceiling(current - 1e-4f);
        int m = (int)Math.Ceiling(max - 1e-4f);
        return c > m ? m : c;
    }

    public static string Label(float current, float max) => "Can " + DisplayValue(current, max) + " / " + DisplayValue(max, max);

    /// <summary>Kalp atim sikligi (atim/sn): tam canda sakin 1.0, kritik canda 2.4; arada dogrusal.</summary>
    public static float BeatRate(float health01)
    {
        float h = health01 < 0f ? 0f : (health01 > 1f ? 1f : health01);
        return 2.4f - 1.4f * h;
    }

    /// <summary>Iki deger arasinda hasar mi (true), iyilesme mi (false). Esitse null.</summary>
    public static bool? IsDamage(float previous, float next)
    {
        if (Math.Abs(previous - next) < 1e-4f) return null;
        return next < previous;
    }
}

/// <summary>
/// Can bari dolgusu ton haritasi (Astra teslimi, P4): gri doku tonlari 0/94/156/190/225/255 sirasiyla #1F060F, #480813,
/// #870B1B, #AF111F, #CD2B31, #E66559 olur; arasi dogrusal. Can miktari soldan kirpilir, gorsele gomulu deger yok.
/// </summary>
public static class HealthFillRamp
{
    private static readonly int[] Stops = { 0, 94, 156, 190, 225, 255 };
    private static readonly int[] Colors = { 0x1F060F, 0x480813, 0x870B1B, 0xAF111F, 0xCD2B31, 0xE66559 };

    public static void Evaluate(int gray, out float r, out float g, out float b)
    {
        int v = gray < 0 ? 0 : (gray > 255 ? 255 : gray);
        int i = 0;
        while (i < Stops.Length - 2 && v > Stops[i + 1]) i++;
        float t = (v - Stops[i]) / (float)(Stops[i + 1] - Stops[i]);
        if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
        int a = Colors[i], c = Colors[i + 1];
        r = Lerp((a >> 16) & 255, (c >> 16) & 255, t) / 255f;
        g = Lerp((a >> 8) & 255, (c >> 8) & 255, t) / 255f;
        b = Lerp(a & 255, c & 255, t) / 255f;
    }

    private static float Lerp(int a, int b, float t) => a + (b - a) * t;
}

// ---------------------------------------------------------------- Can-Tempo olcegi

/// <summary>
/// Can ve Tempo icin iki gercek ekran olcegi (UI-K02); nihai oran gorsel kabulde secilir. Olcekler 1080p tasarim
/// birimindedir; kilic sayacinin kendi olcegi (meterScale 0.6) "Denge"de degismez.
/// </summary>
public struct HudScalePreset
{
    public string id;
    public string label;
    /// <summary>Kilic Tempo sayacinin olcegi (1 = 680x220 tasarim).</summary>
    public float tempoScale;
    /// <summary>Kalp madalyonunun capi (px).</summary>
    public float heartDiameter;
    /// <summary>Can bari govdesinin uzunlugu ve yuksekligi (px).</summary>
    public float barWidth;
    public float barHeight;

    public static readonly HudScalePreset Balanced = new HudScalePreset
    {
        // UI-03: kalp madalyonu olculu buyudu (58 → 64); A dengesi korunur. UI-03E: can kanali uzaktan secilmiyordu, bar 17 → 27 (dolum 8 → 13).
        id = "A", label = "A · Denge (kalp ≈ madalyonun %86'sı)", tempoScale = 0.6f, heartDiameter = 64f, barWidth = 300f, barHeight = 27f
    };

    public static readonly HudScalePreset HealthForward = new HudScalePreset
    {
        id = "B", label = "B · Can önde (kalp madalyondan büyük)", tempoScale = 0.52f, heartDiameter = 80f, barWidth = 360f, barHeight = 18f
    };

    public static HudScalePreset ById(string id) => id == HealthForward.id ? HealthForward : Balanced;

    /// <summary>Kalp madalyonunun kilic madalyonuna orani (madalyon tasarimda 124 px).</summary>
    public float HeartToMedalRatio => tempoScale > 0f ? heartDiameter / (124f * tempoScale) : 0f;
}

// ---------------------------------------------------------------- boss bari

/// <summary>Faz elmasinin durumu.</summary>
public enum PhaseDiamond { Cleared, Active, Pending }

/// <summary>
/// Boss can bari kurallari (M06): yalniz gercek boss savasinda gorunur, normal savasta yok. Faz elmaslari bossun gercek faz
/// listesinden (PhaseCount, PhaseIndex). Giris senaryosu suresince bar gizlidir (Reddedilen Yari girisi: bar girisle gelmez).
/// </summary>
public static class BossBarRules
{
    /// <summary>
    /// Dar ekranda (5:4) boss bari sol ust Can/Tempo blogunun altina girmesin: ortali bar, sol rezerv + pay disinda kalan
    /// yariya sigacak sekilde kuculur (en fazla 1, en az <paramref name="minScale"/>). Genis ekranda 1.
    /// </summary>
    public static float FitScale(float canvasWidth, float leftReserve, float barWidth, float margin = 16f, float minScale = 0.6f)
    {
        if (canvasWidth <= 0f || barWidth <= 0f) return 1f;
        float half = canvasWidth * 0.5f - leftReserve - margin;
        float s = half * 2f / barWidth;
        return s >= 1f ? 1f : s < minScale ? minScale : s;
    }

    public static bool Visible(bool bossPresent, bool bossDead, bool inIntro)
    {
        return bossPresent && !bossDead && !inIntro;
    }

    public static PhaseDiamond Diamond(int index, int phaseIndex)
    {
        if (index < phaseIndex) return PhaseDiamond.Cleared;
        return index == phaseIndex ? PhaseDiamond.Active : PhaseDiamond.Pending;
    }

    /// <summary>Faz sayisi en az 1; tek fazli boss elmas gostermez.</summary>
    public static int DiamondCount(int phaseCount) => phaseCount > 1 ? phaseCount : 0;

    public static string Roman(int n)
    {
        if (n <= 0) return string.Empty;
        string[] r = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };
        return n < r.Length ? r[n] : n.ToString();
    }

    /// <summary>"Faz II / III" (sira 0 tabanli gelir).</summary>
    public static string PhaseLabel(int phaseIndex, int phaseCount)
    {
        if (phaseCount <= 1) return string.Empty;
        int p = phaseIndex < 0 ? 0 : (phaseIndex >= phaseCount ? phaseCount - 1 : phaseIndex);
        return "Faz " + Roman(p + 1) + " / " + Roman(phaseCount);
    }

    /// <summary>Faz gecisi duyurusu: "Faz II — Yeni Biçim".</summary>
    public static string TransitionLabel(int phaseIndex) => "Faz " + Roman(phaseIndex + 1) + " — Yeni Biçim";

    /// <summary>Gecikmeli "hasar izi": gercek doluluga dogru gecikmeyle iner, iyilesmede hemen ceker.</summary>
    public static float Trail(float trail01, float fill01, float dt, float holdLeft, out float nextHoldLeft, float speed = 0.6f)
    {
        nextHoldLeft = holdLeft;
        if (fill01 >= trail01) { nextHoldLeft = 0f; return fill01; }
        if (holdLeft > 0f) { nextHoldLeft = holdLeft - dt; return trail01; }
        float next = trail01 - speed * dt;
        return next < fill01 ? fill01 : next;
    }
}
