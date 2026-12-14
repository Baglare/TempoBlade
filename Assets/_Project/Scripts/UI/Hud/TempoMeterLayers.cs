using UnityEngine;

/// <summary>
/// Kilic Tempo sayacinin bir karelik durumu (TempoBladeMeterUI yayimlar). Esikler TempoManager'dadir; burada yalniz
/// gosterilen degerler. Ek katmanlar esik ya da kural tanimlamaz, bunu okur.
/// </summary>
public struct TempoMeterState
{
    /// <summary>Gosterilen (yumusatilmis) Tempo 0..1 ve hedef deger.</summary>
    public float shown01, target01;
    public float alacak01, budget01, overflow01;
    /// <summary>Kademe 0..3 (T4 Taskin icin <see cref="effectiveTier"/>).</summary>
    public int tier, effectiveTier;
    public TempoBladeForm form;
    public float unscaledTime;
    /// <summary>Kademe esikleri 0..1 (TempoManager.tier1Start/2/3 ÷ maxTempo). Katman esik tanimlamaz, yalniz konum icin okur.</summary>
    public float tier1At, tier2At, tier3At;
    /// <summary>Gecis animasyonu olmadan hemen uygula (galeri onizlemesi ve yakalama).</summary>
    public bool instant;
}

/// <summary>
/// Tempo HUD premium iyilestirmesinin (Astra P19) baglanacagi genisleme noktasi. Mevcut 17 sprite katmani ve davranisi
/// degismeden calisir; onaylanan yeni sprite, malzeme, damar, enerji ve efekt katmanlari bu arayuzle sayacin 680x220
/// tasarim alanina eklenir. Eski katmanlar ancak yeni tasarim kullanici tarafindan onaylandiktan sonra
/// <see cref="TempoBladeMeterUI.LegacyLayersVisible"/> ile gizlenir; o zamana kadar dokunulmaz.
/// </summary>
public interface ITempoMeterLayer
{
    /// <summary>Cizim sirasi: negatif = mevcut katmanlarin altinda (taban/arka isik), pozitif = ustunde (efekt).</summary>
    int Order { get; }

    /// <summary>Katman sayacin icerik dikdortgenine (sol ust orijin, 680x220 tasarim birimi) baglanir.</summary>
    void Attach(RectTransform content);

    /// <summary>Her kare (olcekten bagimsiz zaman) cagrilir.</summary>
    void Tick(in TempoMeterState state);

    void Detach();
}
