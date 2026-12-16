using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Kim olacaksin?" ekrani (Docs/design/form-sistemi.md, UI-05 R16): buyuk seytan bossu yenilince, form henuz secilmemisse
/// acilir. Insan ve Iblis esit agirliktadir. Kart dugmesi yalniz aday secer; karar ayri Onayla girdisidir ve bir kez uygulanir
/// (HikayeKarari). Vazgec ve Esc adayi dusurur; ekran karar verilmeden kapanmaz, duraklatma menusu de acilmaz.
/// Gorunum her acilista kurulur, kapaninca sanatiyla birlikte birakilir.
/// </summary>
public class FormChoiceUI : MonoBehaviour
{
    private const string ModalId = "FormChoice";

    public static FormChoiceUI Instance { get; private set; }

    private Canvas canvas;
    private GameObject root;
    private HikayeKarari karar;
    private HikayeButon humanButton, demonButton, confirmButton;
    private Image humanEdge, demonEdge;
    private GameObject confirmPanel, hint;
    private Action closeCallback;
    private bool isShowing;

    public bool IsShowing => isShowing;
    /// <summary>Secili aday (karar degildir).</summary>
    public TempoBladeForm Candidate => karar == null || karar.Aday < 0 ? TempoBladeForm.None : karar.Aday == 0 ? TempoBladeForm.Human : TempoBladeForm.Demon;

    /// <summary>Bu oda temizlenince secim ekrani acilmali mi?</summary>
    public static bool ShouldOfferAfter(RoomSO room)
    {
        return RouteFlow.IsFormChoiceRoom(room) && !HeroFormState.HasChosen;
    }

    public static FormChoiceUI EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        GameObject go = new GameObject("FormChoiceUI");
        Instance = go.AddComponent<FormChoiceUI>();
        DontDestroyOnLoad(go);
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        canvas = TempoCanvasFactory.Create("FormChoiceCanvas", UILayers.FormChoice, transform);
        canvas.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        EscapeRouter.Pop(this);
        GamePause.Release(this);
        if (Instance == this)
            Instance = null;
    }

    public void Show(Action onChosen)
    {
        if (isShowing) return;
        closeCallback = onChosen;
        karar = new HikayeKarari();
        TempoCanvasFactory.EnsureEventSystem();
        canvas.gameObject.SetActive(true);
        Build();
        Refresh();
        isShowing = true;
        GamePause.Hold(this);
        EscapeRouter.Push(this, Cancel);
        ModalUIManager.Instance.TryOpenModal(ModalId, root);
    }

    private void Choose(TempoBladeForm form)
    {
        if (!isShowing || form == TempoBladeForm.None)
            return;

        // Yalniz aday; ayni karta yeniden tiklamak karar vermez.
        karar.Sec(form == TempoBladeForm.Human ? 0 : 1, Time.unscaledTime);
        Refresh();
    }

    /// <summary>Vazgec ve Esc: aday duser, ekran acik kalir.</summary>
    private void Cancel()
    {
        if (isShowing && karar.Vazgec()) Refresh();
    }

    private void ConfirmChoice()
    {
        if (!isShowing) return;
        int pick = karar.Onayla(Time.unscaledTime);
        if (pick < 0) return;

        HeroFormState.SetForm(pick == 0 ? TempoBladeForm.Human : TempoBladeForm.Demon);
        isShowing = false;
        EscapeRouter.Pop(this);
        canvas.gameObject.SetActive(false);
        Destroy(root);
        root = null;
        UIScreenArt.Release("p40_", "p41_");

        ModalUIManager.Release(ModalId);
        GamePause.Release(this);

        Action callback = closeCallback;
        closeCallback = null;
        callback?.Invoke();
    }

    private void Refresh()
    {
        TempoBladeForm c = Candidate;
        bool any = c != TempoBladeForm.None;
        humanButton.Selected = c == TempoBladeForm.Human;
        demonButton.Selected = c == TempoBladeForm.Demon;
        // Aday one cikar, oteki yol sonuk kalir; aday yokken ikisi esittir.
        Color dim = new Color(0.52f, 0.50f, 0.58f, 1f);
        humanEdge.color = c == TempoBladeForm.Demon ? dim : Color.white;
        demonEdge.color = c == TempoBladeForm.Human ? dim : Color.white;
        confirmPanel.SetActive(any);
        hint.SetActive(!any);
        if (any) confirmButton.Label.text = c == TempoBladeForm.Human ? "Onayla · İNSAN" : "Onayla · İBLİS";
    }

    // ---------------------------------------------------------------- kurulum (Entegrasyon.json, R16)

    private void Build()
    {
        RectTransform ground = HikayeKit.Ground(canvas.transform, "Root");
        root = ground.gameObject;

        RectTransform art = HikayeKit.Cover(ground);
        HikayeKit.Full(art, "p41_crossing");
        humanEdge = HikayeKit.Art(art, "p40_edge_human", 226f, 98f, 685f, 1028f, null, true);
        demonEdge = HikayeKit.Art(art, "p40_edge_demon", 1030f, 127f, 666f, 999f);
        HikayeKit.EdgeWind(humanEdge, false, 0.0026f);
        HikayeKit.EdgeWind(demonEdge, true, 0.0026f);
        HikayeKit.Full(art, "p40_prism", new Color(1f, 1f, 1f, 0.8f));
        HikayeKit.Shade(ground, 0.55f, 0.80f);

        RectTransform stage = KosuKit.Stage(ground);
        Transform head = HikayeKit.Baslik(stage, "KİM OLACAKSIN?").transform.parent;
        HikayeKit.Anlati(head, "Şeytan yere serildi. Herkes sana bakıyor.", 560f, 142f, 800f, 44f, 27f);
        KosuKit.Text(head, "Bu seçim kalıcıdır.", 560f, 190f, 800f, 36f, 25f, HikayeKit.Altin, TextAlignmentOptions.Center);

        KosuKit.Pic(stage, KosuKit.Art("p24_stat_rim"), 791f, 303f, 338f, 338f);
        KosuKit.Pic(stage, KosuKit.Art("ui_p3_heart_human_large"), 778f, 346f, 211f, 235f);
        KosuKit.Pic(stage, KosuKit.Art("ui_p3_heart_demon_large"), 936f, 377f, 207f, 231f);

        Card(stage, 21f, "İNSAN", "Kırık Boynuz", HikayeKit.Insan, UIArtSlots.CornerSilver, "Şeytan Kalesi",
            ("p7_action_vurus", "Ritimli Vuruşlar"), ("p7_action_savusturma", "Genişletilmiş Parry"), ("p7_action_atilma", "Adım"), ("p12_seal_cadence", "İstikrarlı Tempo"));
        Card(stage, 1501f, "İBLİS", "Kana Teslim", HikayeKit.Iblis, UIArtSlots.CornerViolet, "İnsan Krallığı",
            ("p12_seal_overdrive", "Hızlanan Zincir Kombo"), ("p12_seal_demon", "Kanlı Kabul"), ("p12_seal_dash", "Gölge Atılması"), ("p7_action_vurgu", "Hızlı Tempo Akışı"));

        humanButton = HikayeKit.Buton(stage, "BOYNUZU KIR", HikayeKit.Insan, false, 133f, 900f, 534f, 72f, () => Choose(TempoBladeForm.Human));
        demonButton = HikayeKit.Buton(stage, "KANINA TESLİM OL", HikayeKit.Iblis, false, 1253f, 900f, 534f, 72f, () => Choose(TempoBladeForm.Demon));

        TextMeshProUGUI h = KosuKit.Text(stage, "Önce bir yol seç", 694f, 910f, 532f, 52f, 26f, KosuKit.Soft, TextAlignmentOptions.Center);
        hint = h.gameObject;

        RectTransform box = HikayeKit.Panel(stage, "Onay", 694f, 698f, 532f, 317f, UIArtSlots.CornerGold, TempoUITheme.Gold);
        confirmPanel = box.gameObject;
        KosuKit.Section(box, "SEÇİLDİ", 0f, 32f, 532f, 27f);
        confirmButton = HikayeKit.Buton(box, "Onayla", TempoUITheme.Gold, true, 68f, 98f, 396f, 72f, ConfirmChoice);
        HikayeKit.Buton(box, "Vazgeç", KosuKit.Soft, false, 68f, 194f, 396f, 72f, Cancel);
        HikayeOdak.Ver(ground, humanButton.gameObject);
    }

    private static void Card(RectTransform stage, float x, string title, string sub, Color accent, string corner, string target, params (string icon, string text)[] lines)
    {
        RectTransform p = HikayeKit.Panel(stage, "Kart " + title, x, 296f, 398f, 498f, corner, accent);
        KosuKit.Name(p, title, 20f, 30f, 358f, 46f, accent, TextAlignmentOptions.Center);
        HikayeKit.Anlati(p, sub, 20f, 92f, 358f, 48f, 28f);
        KosuKit.Hair(p, 44f, 160f, 310f, 0.6f, accent);
        for (int i = 0; i < lines.Length; i++)
        {
            float y = 190f + i * 59f;
            KosuKit.Pic(p, KosuKit.Art(lines[i].icon), 36f, y, 41f, 41f);
            TextMeshProUGUI t = KosuKit.Text(p, lines[i].text, 92f, y - 2f, 290f, 45f, 25f, TempoUITheme.Ivory, TextAlignmentOptions.MidlineLeft);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMax = 25f;
            t.fontSizeMin = 18f;
        }
        KosuKit.Hair(p, 44f, 420f, 310f, 0.6f, accent);
        KosuKit.Name(p, TurkishCase.Upper(target), 20f, 434f, 358f, 27f, accent, TextAlignmentOptions.Center);
    }
}
