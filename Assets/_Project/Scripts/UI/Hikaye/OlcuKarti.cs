using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Olcu ve Vurgu ogretici karti (UI-05 R26). OlcuNabizHUD'un en ilerlemis kalibini buyuk ve acik yazar: yapilan eylemler,
/// siradaki eylem, ilerleme ve Vurgu'nun silah verisindeki gercek katkilari. Vurgu kendiliginden tetiklenir; kart girdi
/// istemez. Mevcut ogretici sayaciyla yasar (CombatCallout, "olcu:vurgu"): ilk bes Vurgudan sonra bir daha acilmaz.
/// </summary>
[DisallowMultipleComponent]
public sealed class OlcuKarti : MonoBehaviour
{
    public const string LessonId = "olcu:vurgu";
    private const float W = 666f, H = 608f, AccentHold = 1.8f, IdleHold = 1.2f;

    private CanvasGroup group;
    private RectTransform body;
    private ComboPattern shown, accented;
    private int shownProgress = -1;
    private bool shownAccent;
    private float accentUntil, liveUntil;

    public bool Visible => group.alpha > 0.5f;
    public string Progress { get; private set; } = "";
    public string Values { get; private set; } = "";

    public static OlcuKarti Create(RectTransform hud)
    {
        RectTransform rt = TempoCanvasFactory.Rect("OlcuKarti", hud);
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
        rt.sizeDelta = new Vector2(W, H);
        rt.anchoredPosition = new Vector2(-24f, -150f);
        rt.localScale = Vector3.one * 0.74f; // canli savas alani acik kalsin; oranlar kompozisyondaki gibi
        var c = rt.gameObject.AddComponent<OlcuKarti>();
        c.group = rt.gameObject.AddComponent<CanvasGroup>();
        c.group.alpha = 0f;
        c.group.blocksRaycasts = false;
        RectTransform panel = HikayeKit.Panel(rt, "Plaka", 0f, 0f, W, H, UIArtSlots.CornerViolet, TempoUITheme.VioletSoft, 78f);
        KosuKit.Title(panel, "ÖLÇÜ VE VURGU", 40f, 44f, W - 80f, 40f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        KosuKit.Hair(panel, 120f, 108f, W - 240f, 0.7f);
        c.body = TempoCanvasFactory.Stretch(TempoCanvasFactory.Rect("Govde", panel));
        return c;
    }

    /// <summary>Vurgu gercekten tetiklendi (ComboPatternTracker.OnAccent).</summary>
    public void OnAccent(ComboPattern p)
    {
        if (p == null || !Teaching) return;
        accented = p;
        accentUntil = Time.unscaledTime + AccentHold;
        CombatCallout.Record(LessonId);
    }

    /// <summary>Her kare: en ilerlemis kalip ve yapilan nota sayisi (kalip yoksa null).</summary>
    public void Feed(ComboPattern best, int progress)
    {
        float now = Time.unscaledTime;
        bool accent = now < accentUntil && accented != null;
        if (best != null && progress > 0) liveUntil = now + IdleHold;
        bool show = accent && !TrainingArea.Running || (now < liveUntil && Teaching);
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 7f);
        if (!show) return;
        ComboPattern p = accent ? accented : best != null && progress > 0 ? best : shown;
        int k = accent ? p.notes.Length : best != null && progress > 0 ? progress : shownProgress;
        if (p == null || (p == shown && k == shownProgress && accent == shownAccent)) return;
        shown = p; shownProgress = k; shownAccent = accent;
        Draw(p, k, accent);
    }

    private static bool Teaching => !TrainingArea.Running && CombatCallout.StageOf(LessonId) == CalloutStage.Full; // egitimin kendi gostergesi var

    private void Draw(ComboPattern p, int done, bool accent)
    {
        KosuKit.Clear(body);
        var names = new List<string>();
        foreach (ComboNote n in p.notes) names.Add(UIIconIds.ActionLabel(n));
        Progress = HikayeRules.KalipIlerlemesi(done, names);
        ComboAccent a = p.accent;
        Values = a == null ? "" : HikayeRules.VurguDegerleri(a.damageMultiplier, a.stabilityMultiplier, a.rangeBonus, a.tempoGain, a.breaksGuard);

        KosuKit.Name(body, TurkishCase.Upper(p.displayName), 40f, 128f, W - 80f, 34f, HikayeKit.Altin, TextAlignmentOptions.Center);
        TextMeshProUGUI s = KosuKit.Text(body, HikayeRules.KalipCumlesi(names), 60f, 184f, W - 120f, 60f, 25f, KosuKit.Soft, TextAlignmentOptions.Center);
        s.enableAutoSizing = true;
        s.fontSizeMax = 25f;
        s.fontSizeMin = 18f;

        int count = p.notes.Length;
        float step = Mathf.Min(158f, (W - 160f) / Mathf.Max(1, count - 1)), x0 = W * 0.5f - step * (count - 1) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            bool isDone = i < done, next = i == done;
            Color c = next ? TempoUITheme.Hex(0xFFCE84) : isDone ? TempoUITheme.Hex(0xD9BBFF) : TempoUITheme.WithAlpha(KosuKit.Soft, 0.45f);
            float cx = x0 + i * step;
            KosuKit.Pic(body, UIGlyphs.Get(UIGlyphs.Kind.Ring), cx - 46f, 262f, 92f, 92f, TempoUITheme.WithAlpha(c, next ? 1f : 0.6f));
            KosuKit.Pic(body, UIIconCatalog.Action(p.notes[i]), cx - 34f, 274f, 68f, 68f, c);
            if (i < count - 1) KosuKit.Pic(body, UIGlyphs.Get(UIGlyphs.Kind.ArrowRight), cx + step * 0.5f - 13f, 295f, 26f, 26f, TempoUITheme.Gold);
            KosuKit.Text(body, names[i], cx - 78f, 362f, 156f, 32f, 21f, c, TextAlignmentOptions.Center);
        }

        KosuKit.Text(body, Progress, 40f, 410f, W - 80f, 38f, 26f, accent ? TempoUITheme.GoldBright : TempoUITheme.Ivory, TextAlignmentOptions.Center);
        KosuKit.Hair(body, 160f, 462f, W - 320f, 0.6f);
        KosuKit.Text(body, accent ? "Vurgu tetiklendi" : "Vurgu otomatik tetiklenir.", 40f, 476f, W - 80f, 36f, 24f, accent ? TempoUITheme.GoldBright : HikayeKit.Romantik, TextAlignmentOptions.Center);
        KosuKit.Text(body, Values, 40f, 520f, W - 80f, 40f, 27f, HikayeKit.Altin, TextAlignmentOptions.Center);
    }
}
