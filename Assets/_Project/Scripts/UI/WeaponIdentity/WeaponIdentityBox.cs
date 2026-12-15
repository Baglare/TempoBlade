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

    private const float ChartHeight = 296f; // UI-03C: eksen etiketleri iki satir (ad + sayi)

    private WeaponIdentityChart chart;
    private TextMeshProUGUI legend, sentence, numbers;

    public ViewMode Mode { get; private set; } = ViewMode.Hidden;
    public string Sentence => sentence != null ? sentence.text : string.Empty;
    /// <summary>Sayisal karsilastirma satirlari (hasar, aralik, menzil): test icin.</summary>
    public string Numbers => numbers != null && numbers.gameObject.activeSelf ? numbers.text : string.Empty;
    public WeaponIdentityChart Chart => chart;

    public static WeaponIdentityBox Create(RectTransform aside, int siblingIndex = -1, float chartHeight = ChartHeight)
    {
        RectTransform box = AtelierKit.Box(aside, "SİLAH KİMLİĞİ", out _);
        box.name = "WeaponIdentityBox";
        if (siblingIndex >= 0) box.SetSiblingIndex(siblingIndex);
        WeaponIdentityBox b = box.gameObject.AddComponent<WeaponIdentityBox>();
        b.chart = WeaponIdentityChart.Create(box, chartHeight);
        b.legend = AtelierKit.Text(box, string.Empty, 13.5f, AtelierKit.Dim);
        b.numbers = AtelierKit.Text(box, string.Empty, 15f, AtelierKit.Fore);
        b.numbers.lineSpacing = 6f;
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
        // Sayilar adayin (anlatilan silahin) degeri; fark obur silaha gore.
        Show(list, told, compare ? ViewMode.Compare : ViewMode.Single, otherTold ? 1 : 0, otherTold ? 1 : 0, compare ? (otherTold ? 0 : 1) : -1);
        WeaponSO candidate = otherTold ? other : main, reference = compare ? (otherTold ? main : other) : null;
        numbers.text = StatRows(candidate, reference, otherTold ? otherColor : mainColor);
        numbers.gameObject.SetActive(numbers.text.Length > 0);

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
        Show(list, now, grows ? ViewMode.Growth : ViewMode.Single, 0, grows ? 1 : 0, grows ? 0 : -1);
        numbers.gameObject.SetActive(false); // Demirci sonraki degerleri ayrinti basliginda yazar

        int axis = grows ? WeaponIdentityMath.MostGrown(now, next, out _) : -1;
        legend.text = Swatch(AtelierKit.Cyan, false) + " +" + level + " şimdi"
                      + (grows ? "    " + Swatch(AtelierKit.Gold, false) + " +" + targetLevel + " dövülürse" : string.Empty);
        sentence.text = axis >= 0
            ? "Bu dövüş en çok " + WeaponIdentityMath.AxisAccusative[axis] + " büyütür. " + WeaponIdentity.Describe(now)
            : WeaponIdentity.Describe(now);
    }

    private void Show(List<WeaponIdentityChart.Series> list, in WeaponIdentityMath.Profile told, ViewMode mode, int toldSeries, int valueSeries, int deltaBase)
    {
        WeaponIdentityMath.StrongestAndWeakest(told, WeaponIdentity.Measure, out int strong, out int weak, out _, out _);
        Mode = mode;
        gameObject.SetActive(true);
        chart.SetSeries(list, weak, strong, toldSeries, valueSeries, deltaBase);
    }

    /// <summary>
    /// UI-03C sayisal karsilastirma: hasar, saldiri araligi ve menzil (kayittaki seviye ve uzmanlasma ile). Aralikta kucuk
    /// deger iyidir. Karsilastirma yoksa yalniz degerler.
    /// </summary>
    private static string StatRows(WeaponSO candidate, WeaponSO reference, Color candidateColor)
    {
        if (candidate == null) return string.Empty;
        WeaponResolvedStats a = Resolved(candidate);
        bool cmp = reference != null && reference != candidate;
        WeaponResolvedStats b = cmp ? Resolved(reference) : a;
        return Row("Hasar", a.damage, b.damage, "F1", string.Empty, true, cmp, candidateColor) + "\n"
             + Row("Saldırı aralığı", a.attackRate, b.attackRate, "F2", " sn", false, cmp, candidateColor) + "\n"
             + Row("Menzil", a.range, b.range, "F1", string.Empty, true, cmp, candidateColor);
    }

    private static string Row(string label, float v, float reference, string fmt, string unit, bool higherIsBetter, bool cmp, Color c)
    {
        string dim = AtelierKit.Hex(AtelierKit.Dim);
        string s = "<color=" + dim + ">" + label + "</color><pos=48%><b><color=" + AtelierKit.Hex(c) + ">" + v.ToString(fmt) + unit + "</color></b>";
        if (!cmp) return s;
        float d = v - reference;
        string ds = d.ToString(fmt);
        if (Mathf.Abs(d) < 0.005f || ds == (0f).ToString(fmt) || ds == "-" + (0f).ToString(fmt))
            return s + "<pos=74%><color=" + dim + ">=</color>";
        bool good = higherIsBetter ? d > 0f : d < 0f;
        return s + "<pos=74%><color=" + AtelierKit.Hex(good ? AtelierKit.Good : AtelierKit.Crimson) + ">" + (d > 0f ? "+" : "") + ds + "</color>";
    }

    private static WeaponResolvedStats Resolved(WeaponSO w)
    {
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        string key = WeaponKeyResolver.KeyOf(w);
        return WeaponUpgradeResolver.Resolve(w, data != null ? data.GetWeaponLevel(key) : 0, data != null ? data.GetWeaponSpecializationChoice(key) : null);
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
