using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-03C bakiye satiri (Dukkan, Demirci): ustte altin simgesi + "Kesende" ve simdiki bakiye, altta islemden sonra kalacak
/// bakiye buyuk Cinzel rakamla. Eksiye dusecekse kizil yazar. Gercek islemden sonra simdiki bakiye degisince rakam kisa
/// bir sure yesilden altina doner (islemin sonucunu gosterir; normal durumda parlama yok). Degerleri ekran verir.
/// </summary>
public class AtelierBalance : MonoBehaviour
{
    private const float PulseSeconds = 0.9f;

    private TextMeshProUGUI nowText, afterLabel, afterText;
    private int shownNow = int.MinValue;
    private float pulse = 1f;
    private Color pulseFrom;

    public int Now { get; private set; }
    public int After { get; private set; }

    public static AtelierBalance Create(RectTransform parent)
    {
        GameObject go = new GameObject("Balance", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        VerticalLayoutGroup v = go.GetComponent<VerticalLayoutGroup>();
        v.spacing = 2f;
        v.padding = new RectOffset(0, 0, 4, 6);
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        RectTransform rt = (RectTransform)go.transform;

        AtelierBalance b = go.AddComponent<AtelierBalance>();
        AtelierKit.IconPair(rt, AtelierKit.Coin, null, "Kesende", string.Empty, out b.nowText);
        b.nowText.color = AtelierKit.Gold;
        AtelierKit.Pair(rt, string.Empty, string.Empty, out b.afterLabel, out b.afterText);
        b.afterLabel.color = AtelierKit.Dim;
        b.afterLabel.fontSize = 15f;
        b.afterLabel.alignment = TextAlignmentOptions.MidlineLeft;
        b.afterText.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Title);
        b.afterText.fontSize = 26f;
        b.afterText.alignment = TextAlignmentOptions.MidlineRight;
        ((RectTransform)b.afterText.transform.parent).GetComponent<LayoutElement>().minHeight = 36f;
        return b;
    }

    /// <summary>Simdiki ve islemden sonraki bakiye; afterCaption "Alımdan sonra" gibi.</summary>
    public void Set(int now, int after, string afterCaption)
    {
        Now = now;
        After = after;
        if (shownNow != int.MinValue && now != shownNow)
        {
            pulseFrom = now > shownNow ? AtelierKit.Good : AtelierKit.Crimson;
            pulse = 0f;
        }
        shownNow = now;
        nowText.text = AtelierKit.Amount(now);
        afterLabel.text = afterCaption;
        afterText.text = AtelierKit.Amount(after);
        afterText.color = after < 0 ? AtelierKit.Crimson : TempoUITheme.GoldBright;
        if (pulse >= 1f) nowText.color = AtelierKit.Gold;
    }

    private void Update()
    {
        if (pulse >= 1f) return;
        pulse = Mathf.Min(1f, pulse + Time.unscaledDeltaTime / PulseSeconds);
        nowText.color = Color.Lerp(pulseFrom, AtelierKit.Gold, pulse * pulse);
    }
}
