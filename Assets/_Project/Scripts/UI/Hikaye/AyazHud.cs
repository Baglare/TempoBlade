using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ayaz egitiminin gostergesi (UI-05 R25): tek ince seritte savunma, form ve sekiz elmas, temiz seri; altta formun cumlesi.
/// Canli egitim alani gorunur kalir; girdi almaz. Uc bilgi ayri okunur: simdiki form (altin halka), kalici ogrenilenler
/// (dolu mor elmas ve sayi) ve temiz seri (yalniz bu oturum). Veri TrainingSession ve kayittaki formsLearned'dir.
/// </summary>
[DisallowMultipleComponent]
public sealed class AyazHud : MonoBehaviour
{
    private const float StripX = 217f, StripW = 1486f, StripH = 118f, TopY = 14f, LowY = 624f;

    private Canvas canvas;
    private RectTransform stage, strip, row;
    private bool isLow, placed;
    private float since;
    private TextMeshProUGUI form, learned, streak, sentence;
    private int formCount;

    public string FormText => form.text;
    public string LearnedText => learned.text;
    public string StreakText => streak.text;
    public string SentenceText => sentence.text;

    public static AyazHud Create(Transform parent, int formCount)
    {
        Canvas canvas = TempoCanvasFactory.Create("EgitimHud", UILayers.Training, parent);
        canvas.GetComponent<GraphicRaycaster>().enabled = false;
        var hud = canvas.gameObject.AddComponent<AyazHud>();
        hud.formCount = formCount;
        hud.canvas = canvas;
        hud.Build();
        return hud;
    }

    private void Build()
    {
        stage = KosuKit.Stage(transform);
        strip = TempoCanvasFactory.Rect("Serit", stage);
        TempoCanvasFactory.Place(strip, StripX, TopY, StripW, StripH);

        RectTransform left = HikayeKit.Panel(strip, "Savunma", 0f, 0f, 250f, StripH, UIArtSlots.CornerGold, TempoUITheme.Gold, 40f);
        KosuKit.Pic(left, KosuKit.Art("p7_action_savusturma"), 20f, 33f, 52f, 52f);
        KosuKit.Section(left, "SAVUNMA", 78f, 24f, 160f, 18f);
        KosuKit.Name(left, HikayeRules.Savunma((int)HeroFormState.Current), 78f, 55f, 160f, 22f, TempoUITheme.Ivory, TextAlignmentOptions.Center);

        RectTransform mid = HikayeKit.Panel(strip, "Form", 262f, 0f, 760f, StripH, UIArtSlots.CornerViolet, TempoUITheme.VioletSoft, 40f);
        form = KosuKit.Name(mid, "", 40f, 8f, 680f, 28f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        row = TempoCanvasFactory.Rect("Elmaslar", mid);
        TempoCanvasFactory.Place(row, 30f, 50f, 470f, 60f);
        KosuKit.Section(mid, "AYAZ EĞİTİMİ", 506f, 48f, 230f, 17f);
        learned = KosuKit.Text(mid, "", 506f, 74f, 230f, 32f, 23f, HikayeKit.Romantik, TextAlignmentOptions.Center);

        RectTransform right = HikayeKit.Panel(strip, "Seri", 1034f, 0f, 220f, StripH, UIArtSlots.CornerGold, TempoUITheme.Gold, 40f);
        KosuKit.Section(right, "TEMİZ SERİ", 0f, 14f, 220f, 18f);
        streak = KosuKit.Title(right, "0", 20f, 42f, 180f, 46f, TempoUITheme.Ivory, TextAlignmentOptions.Center);

        RectTransform exit = HikayeKit.Panel(strip, "Cikis", 1266f, 30f, 220f, 58f, UIArtSlots.CornerGold, TempoUITheme.Gold, 26f);
        KosuKit.KeyHint(exit, "Esc", "Eğitimi bırak", 20f, 14f);

        UIGradients.Layer(stage, "Golge", UIGradients.Radial, new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.36f), TempoUITheme.WithAlpha(TempoUITheme.Black, 0.72f));
        // Kompozisyonda y 945'tir; canli Nabiz ve Olcu seridi orada durdugu icin hemen ustunde yazilir.
        sentence = HikayeKit.Anlati(stage, "", 460f, 754f, 1000f, 74f, 32f);
        strip.SetAsLastSibling();
    }

    // ---------------------------------------------------------------- dinamik yer

    /// <summary>Serit ust kenarda durur; orada bir karakteri ortecekse cumlenin ustundeki yere iner. Kisa kararlilik suresi titremeyi onler.</summary>
    private void LateUpdate()
    {
        float top = Cover(TopY), low = Cover(LowY);
        bool want = isLow ? !(top <= 0f || top < low * 0.5f) : top > 0f && low < top * 0.5f;
        if (want == isLow) since = Time.unscaledTime;
        else if (!placed || Time.unscaledTime - since > 0.25f) { isLow = want; since = Time.unscaledTime; }
        float y = -(isLow ? LowY : TopY);
        Vector2 at = strip.anchoredPosition;
        at.y = placed && !UIFractureDirector.ReducedMotion ? Mathf.MoveTowards(at.y, y, 2600f * Time.unscaledDeltaTime) : y;
        strip.anchoredPosition = at;
        placed = true;
    }

    private float Cover(float y)
    {
        Rect r = EgitimYerlesim.FromStage(stage, StripX, y, StripW, StripH);
        float sum = 0f;
        foreach (Transform t in TrainingArea.Actors) sum += EgitimYerlesim.Overlap(r, EgitimYerlesim.Actor(t, canvas));
        return sum;
    }

    public Canvas Canvas => canvas;
    public bool IsLow => isLow;
    /// <summary>Seridin ve cumlenin tuvaldeki yeri (balon bunlardan kacinir).</summary>
    public Rect StripRect => EgitimYerlesim.FromStage(stage, StripX, -strip.anchoredPosition.y, StripW, StripH);
    public Rect SentenceRect => EgitimYerlesim.FromStage(stage, 460f, 754f, 1000f, 74f);

    public void Refresh(TrainingSession s, int learnedCount)
    {
        learned.text = "Öğrenilen " + learnedCount + " / " + formCount;
        streak.text = s.cleanStreak.ToString();
        if (!s.Finished)
        {
            HeroineFormInfo f = HeroineForms.AttackForm(HeroineForms.Current, s.formIndex);
            form.text = (s.formIndex + 1) + ". Form · " + TurkishCase.Upper(f.name);
            sentence.text = "“" + f.sentence + "”";
        }
        DrawDiamonds(s.formIndex, learnedCount);
    }

    public void Say(string text) => sentence.text = text;

    private void DrawDiamonds(int current, int learnedCount)
    {
        KosuKit.Clear(row);
        const float step = 58f, size = 28f;
        float x0 = 235f - step * (formCount - 1) * 0.5f;
        for (int i = 0; i < formCount; i++)
        {
            FormElmasi st = HikayeRules.Elmas(i, current, learnedCount);
            bool now = st == FormElmasi.Simdiki || st == FormElmasi.SimdikiOgrenilmis;
            bool known = st == FormElmasi.Ogrenildi || st == FormElmasi.SimdikiOgrenilmis;
            float cx = x0 + i * step, s = now ? size + 8f : size;
            Sprite d = UIGlyphs.Get(UIGlyphs.Kind.Diamond);
            KosuKit.Pic(row, d, cx - s * 0.5f, 17f - s * 0.5f, s, s, now ? TempoUITheme.GoldBright : known ? HikayeKit.Romantik : KosuKit.Soft).name = "Kenar";
            float inner = s - 5f;
            KosuKit.Pic(row, d, cx - inner * 0.5f, 17f - inner * 0.5f, inner, inner, known ? TempoUITheme.Hex(0x7A48C8) : TempoUITheme.Obsidian).name = known ? "Dolu" : "Bos";
            KosuKit.Text(row, HikayeRules.Roman(i), cx - 29f, 35f, 58f, 25f, 18f, now ? TempoUITheme.GoldBright : known ? TempoUITheme.Ivory : KosuKit.Soft, TextAlignmentOptions.Center);
        }
    }
}
