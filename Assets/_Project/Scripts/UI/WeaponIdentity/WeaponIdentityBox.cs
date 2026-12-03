using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Atolye pencerelerinin yan sutununda Silah Kimligi kutusu: baslik, cizelge, kucuk bir lejant ve tek cumle.
/// Dukkan (secilen mal ve elindeki silah), Istatistik rafi (elindeki ve hayalet) ve Demirci (simdiki ve sonraki seviye) kullanir.
/// Durum testten okunabilir: Mode, Sentence, Chart.
/// </summary>
public class WeaponIdentityBox : MonoBehaviour
{
    public enum ViewMode { Hidden, Single, Compare, Growth }

    private const float ChartHeight = 264f;

    private WeaponIdentityChart chart;
    private TextMeshProUGUI legend, sentence;

    public ViewMode Mode { get; private set; } = ViewMode.Hidden;
    public string Sentence => sentence != null ? sentence.text : string.Empty;
    public WeaponIdentityChart Chart => chart;

    public static WeaponIdentityBox Create(RectTransform aside, int siblingIndex = -1)
    {
        RectTransform box = AtelierKit.Box(aside, "SİLAH KİMLİĞİ", out _);
        box.name = "WeaponIdentityBox";
        if (siblingIndex >= 0) box.SetSiblingIndex(siblingIndex);
        WeaponIdentityBox b = box.gameObject.AddComponent<WeaponIdentityBox>();
        b.chart = WeaponIdentityChart.Create(box, ChartHeight);
        b.legend = AtelierKit.Text(box, string.Empty, 12.5f, AtelierKit.Dim);
        b.sentence = AtelierKit.Text(box, string.Empty, 14f, AtelierKit.Fore);
        b.Hide();
        return b;
    }

    public void Hide()
    {
        Mode = ViewMode.Hidden;
        gameObject.SetActive(false);
    }

    /// <summary>
    /// Ana silah dolgulu, karsilastirilan silah ustunde ince (kesik istenirse kesik) kenar. other null ya da ayni silahsa
    /// tek cokgen. Cumle ve zaaf catlagi ana silahindir; describeOther ise karsilastirilanin (Istatistik: raftaki hayalet).
    /// </summary>
    public void ShowCompare(WeaponSO main, string mainLabel, Color mainColor,
        WeaponSO other, string otherLabel, Color otherColor, bool otherDashed, bool describeOther = false)
    {
        if (main == null) { Hide(); return; }
        WeaponIdentityMath.Profile p = WeaponIdentity.ForOwned(main);
        bool compare = other != null && other != main;
        var list = new List<WeaponIdentityChart.Series> { Filled(p, mainColor) };
        WeaponIdentityMath.Profile told = p;
        if (compare)
        {
            WeaponIdentityMath.Profile q = WeaponIdentity.ForOwned(other);
            list.Add(Edge(q, otherColor, otherDashed));
            if (describeOther) told = q;
        }
        bool otherTold = compare && describeOther;
        Show(list, told, compare ? ViewMode.Compare : ViewMode.Single, otherTold ? 1 : 0);

        legend.text = Swatch(mainColor, false) + " " + mainLabel
                      + (compare ? "    " + Swatch(otherColor, otherDashed) + " " + otherLabel : string.Empty);
        sentence.text = (otherTold ? "<color=" + AtelierKit.Hex(otherColor) + ">" + other.DisplayName + ":</color> " : string.Empty)
                        + WeaponIdentity.Describe(told);
    }

    /// <summary>Demirci: simdiki seviye dolgulu, hedef seviye altin kenar; cumle buyuyen ekseni soyler.</summary>
    public void ShowGrowth(WeaponSO weapon, int level, int targetLevel, string specializationId)
    {
        if (weapon == null) { Hide(); return; }
        WeaponIdentityMath.Profile now = WeaponIdentity.Compute(weapon, level, specializationId);
        bool grows = targetLevel > level;
        var list = new List<WeaponIdentityChart.Series> { Filled(now, AtelierKit.Cyan) };
        WeaponIdentityMath.Profile next = now;
        if (grows)
        {
            next = WeaponIdentity.Compute(weapon, targetLevel, specializationId);
            list.Add(Edge(next, AtelierKit.Gold, false));
        }
        Show(list, now, grows ? ViewMode.Growth : ViewMode.Single);

        int axis = grows ? WeaponIdentityMath.MostGrown(now, next, out _) : -1;
        legend.text = Swatch(AtelierKit.Cyan, false) + " +" + level + " şimdi"
                      + (grows ? "    " + Swatch(AtelierKit.Gold, false) + " +" + targetLevel + " dövülürse" : string.Empty);
        sentence.text = axis >= 0
            ? "Bu dövüş en çok " + WeaponIdentityMath.AxisAccusative[axis] + " büyütür. " + WeaponIdentity.Describe(now)
            : WeaponIdentity.Describe(now);
    }

    private void Show(List<WeaponIdentityChart.Series> list, in WeaponIdentityMath.Profile told, ViewMode mode, int toldSeries = 0)
    {
        WeaponIdentityMath.StrongestAndWeakest(told, WeaponIdentity.Measure, out int strong, out int weak, out _, out _);
        Mode = mode;
        gameObject.SetActive(true);
        chart.SetSeries(list, weak, strong, toldSeries);
    }

    private static WeaponIdentityChart.Series Filled(in WeaponIdentityMath.Profile p, Color c) => new WeaponIdentityChart.Series
    {
        axes = p.axes,
        fill = new Color(c.r, c.g, c.b, 0.26f),
        edge = c,
        edgeWidth = 2.2f,
    };

    private static WeaponIdentityChart.Series Edge(in WeaponIdentityMath.Profile p, Color c, bool dashed) => new WeaponIdentityChart.Series
    {
        axes = p.axes,
        fill = new Color(c.r, c.g, c.b, 0f),
        edge = new Color(c.r, c.g, c.b, 0.95f),
        dashed = dashed,
        edgeWidth = 1.6f,
    };

    /// <summary>Lejant cizgisi: duz ya da kesik (cizelgedeki kenarla ayni).</summary>
    private static string Swatch(Color c, bool dashed) => "<color=" + AtelierKit.Hex(c) + "><b>" + (dashed ? "- -" : "——") + "</b></color>";
}
