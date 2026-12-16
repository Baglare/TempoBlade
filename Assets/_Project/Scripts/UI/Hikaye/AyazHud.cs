using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ayaz egitiminin gostergesi (UI-05 R25): ortada form ve sekiz elmas, solda savunma, sagda temiz seri, altta formun cumlesi.
/// Canli egitim alani gorunur kalir; girdi almaz. Uc bilgi ayri okunur: simdiki form (altin halka), kalici ogrenilenler
/// (dolu mor elmas ve sayi) ve temiz seri (yalniz bu oturum). Veri TrainingSession ve kayittaki formsLearned'dir.
/// </summary>
[DisallowMultipleComponent]
public sealed class AyazHud : MonoBehaviour
{
    private RectTransform row;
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
        hud.Build();
        return hud;
    }

    private void Build()
    {
        RectTransform stage = KosuKit.Stage(transform);

        RectTransform mid = HikayeKit.Panel(stage, "Form", 535f, 18f, 850f, 298f, UIArtSlots.CornerViolet, TempoUITheme.VioletSoft, 66f);
        KosuKit.Section(mid, "EĞİTİM ALANI · AYAZ", 0f, 26f, 850f, 23f);
        form = KosuKit.Name(mid, "", 60f, 74f, 730f, 37f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        row = TempoCanvasFactory.Rect("Elmaslar", mid);
        TempoCanvasFactory.Place(row, 0f, 140f, 850f, 90f);
        learned = KosuKit.Text(mid, "", 60f, 240f, 730f, 34f, 23f, HikayeKit.Romantik, TextAlignmentOptions.Center);

        RectTransform left = HikayeKit.Panel(stage, "Savunma", 73f, 42f, 412f, 221f, UIArtSlots.CornerGold, TempoUITheme.Gold, 60f);
        KosuKit.Section(left, "SAVUNMA", 0f, 28f, 412f, 25f);
        KosuKit.Pic(left, KosuKit.Art("p7_action_savusturma"), 164f, 72f, 84f, 84f);
        KosuKit.Name(left, HikayeRules.Savunma((int)HeroFormState.Current), 20f, 168f, 372f, 24f, TempoUITheme.Ivory, TextAlignmentOptions.Center);

        RectTransform right = HikayeKit.Panel(stage, "Seri", 1435f, 42f, 412f, 221f, UIArtSlots.CornerGold, TempoUITheme.Gold, 60f);
        KosuKit.Section(right, "TEMİZ SERİ", 0f, 28f, 412f, 25f);
        streak = KosuKit.Title(right, "0", 20f, 84f, 372f, 78f, TempoUITheme.Ivory, TextAlignmentOptions.Center);

        UIGradients.Layer(stage, "Golge", UIGradients.Radial, new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.36f), TempoUITheme.WithAlpha(TempoUITheme.Black, 0.72f));
        // Kompozisyonda y 945'tir; canli Nabiz ve Olcu seridi orada durdugu icin hemen ustunde yazilir.
        sentence = HikayeKit.Anlati(stage, "", 460f, 754f, 1000f, 74f, 32f);
        KosuKit.KeyHint(stage, "Esc", "Eğitimi bırak", 1600f, 282f);
    }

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
        const float step = 84f, size = 46f;
        float x0 = 425f - step * (formCount - 1) * 0.5f;
        for (int i = 0; i < formCount; i++)
        {
            FormElmasi st = HikayeRules.Elmas(i, current, learnedCount);
            bool now = st == FormElmasi.Simdiki || st == FormElmasi.SimdikiOgrenilmis;
            bool known = st == FormElmasi.Ogrenildi || st == FormElmasi.SimdikiOgrenilmis;
            float cx = x0 + i * step, s = now ? size + 14f : size;
            Sprite d = UIGlyphs.Get(UIGlyphs.Kind.Diamond);
            KosuKit.Pic(row, d, cx - s * 0.5f, 30f - s * 0.5f, s, s, now ? TempoUITheme.GoldBright : known ? HikayeKit.Romantik : KosuKit.Soft).name = "Kenar";
            float inner = s - 7f;
            KosuKit.Pic(row, d, cx - inner * 0.5f, 30f - inner * 0.5f, inner, inner, known ? TempoUITheme.Hex(0x7A48C8) : TempoUITheme.Obsidian).name = known ? "Dolu" : "Bos";
            KosuKit.Text(row, HikayeRules.Roman(i), cx - 40f, 60f, 80f, 30f, 20f, now ? TempoUITheme.GoldBright : known ? TempoUITheme.Ivory : KosuKit.Soft, TextAlignmentOptions.Center);
        }
    }
}
