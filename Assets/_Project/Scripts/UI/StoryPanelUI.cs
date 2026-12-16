using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Panelin hangi sahneyi cizecegi. Metin RouteChapter'dan gelir; burada yalniz gorsel kimlik vardir.</summary>
public readonly struct HikayeSunumu
{
    public readonly HikayeSahnesi sahne;
    public readonly bool iblis;
    public readonly bool oldurdu;

    private HikayeSunumu(HikayeSahnesi s, TempoBladeForm form, bool kill) { sahne = s; iblis = form == TempoBladeForm.Demon; oldurdu = kill; }

    public static HikayeSunumu Karar(TempoBladeForm form) => new HikayeSunumu(HikayeSahnesi.Karar, form, false);
    public static HikayeSunumu Yansima(TempoBladeForm form) => new HikayeSunumu(HikayeSahnesi.Yansima, form, false);
    public static HikayeSunumu Son(TempoBladeForm form, bool kill) => new HikayeSunumu(HikayeSahnesi.Son, form, kill);
}

/// <summary>
/// Rota bolumunun hikaye paneli (UI-05 R22–R24): ikinci buyuk karar, Reddedilen Yari girisi ve dort son. Kararda secenek
/// yalniz aday yapar, Onayla ayri girdidir, Vazgec ve Esc adayi dusurur (HikayeKarari); ara metin ve son yalniz tek dugmeyle
/// kapanir, kendiliginden kapanmaz ve Esc'yi yutar. Geri cagirim bir kez calisir ve hemen yeni bir panel acabilir.
/// Gorunum her acilista kurulur, kapaninca sanatiyla birlikte birakilir.
/// </summary>
public class StoryPanelUI : MonoBehaviour
{
    private const string ModalId = "StoryPanel";
    private static readonly string[] ArtFamilies = { "p40_", "p43_", "p44_", "p45_", "p46_" };

    public static StoryPanelUI Instance { get; private set; }

    private Canvas canvas;
    private GameObject root;
    private HikayeButon optionA, optionB, confirmButton;
    private GameObject confirmRow;
    private HikayeKarari karar;
    private Action<bool> choiceCallback;
    private Action messageCallback;
    private CanvasGroup reflection;
    private float openedAt;
    private bool isShowing;

    public bool IsShowing => isShowing;
    /// <summary>Acik panelin sunumu (kabul okur).</summary>
    public HikayeSunumu Presentation { get; private set; }
    /// <summary>Karar ekraninda aday: 0 oldur, 1 birak, -1 yok.</summary>
    public int Candidate => isShowing && karar != null ? karar.Aday : -1;

    public static StoryPanelUI EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        GameObject go = new GameObject("StoryPanelUI");
        Instance = go.AddComponent<StoryPanelUI>();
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
        canvas = TempoCanvasFactory.Create("StoryPanelCanvas", UILayers.Story, transform);
        canvas.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        EscapeRouter.Pop(this);
        GamePause.Release(this);
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Iki secenekli, geri alinamaz karar. Callback: true = A (oldur), false = B (birak).</summary>
    public void ShowChoice(string title, string body, string labelA, string labelB, HikayeSunumu sunum, Action<bool> onChosen)
    {
        choiceCallback = onChosen;
        messageCallback = null;
        karar = new HikayeKarari();
        Open(sunum);
        BuildChoice(title, body, string.IsNullOrEmpty(labelA) ? "ÖLDÜR" : labelA, string.IsNullOrEmpty(labelB) ? "BIRAK" : labelB);
        RefreshChoice();
    }

    /// <summary>Tek dugmeli metin (Reddedilen Yari girisi, son).</summary>
    public void ShowMessage(string title, string body, string buttonLabel, HikayeSunumu sunum, Action onClosed)
    {
        choiceCallback = null;
        messageCallback = onClosed;
        karar = null;
        Open(sunum);
        BuildMessage(title, body, string.IsNullOrEmpty(buttonLabel) ? "Devam" : buttonLabel);
    }

    private void Open(HikayeSunumu sunum)
    {
        Presentation = sunum;
        TempoCanvasFactory.EnsureEventSystem();
        canvas.gameObject.SetActive(true);
        if (root != null) { root.SetActive(false); Destroy(root); }
        reflection = null;
        optionA = optionB = confirmButton = null;
        confirmRow = null;
        root = HikayeKit.Ground(canvas.transform, "Root").gameObject;
        openedAt = Time.unscaledTime;
        if (!isShowing)
        {
            isShowing = true;
            GamePause.Hold(this);
            EscapeRouter.Push(this, Cancel); // ara metin ve sonda yutulur: Cancel yalniz adayi dusurur
        }
        ModalUIManager.Instance.TryOpenModal(ModalId, root);
    }

    private void Update()
    {
        if (reflection == null) return;
        // Yansima oyuncudan biraz sonra belirir: zaman once durur, sonra oteki yari gorunur.
        float k = UIFractureDirector.ReducedMotion ? 1f : Mathf.Clamp01((Time.unscaledTime - openedAt - 0.35f) / 0.6f);
        reflection.alpha = k * k * (3f - 2f * k);
    }

    private void Choose(int index)
    {
        if (!isShowing || karar == null) return;
        karar.Sec(index, Time.unscaledTime);
        RefreshChoice();
    }

    private void Cancel()
    {
        if (isShowing && karar != null && karar.Vazgec()) RefreshChoice();
    }

    private void ConfirmChoice()
    {
        if (!isShowing || karar == null) return;
        int pick = karar.Onayla(Time.unscaledTime);
        if (pick < 0) return;
        Action<bool> cb = choiceCallback;
        Close();
        cb?.Invoke(pick == 0);
    }

    private void Continue()
    {
        if (!isShowing || karar != null) return;
        Action cb = messageCallback;
        Close();
        cb?.Invoke();
    }

    private void Close()
    {
        isShowing = false;
        EscapeRouter.Pop(this);
        canvas.gameObject.SetActive(false);
        if (root != null) Destroy(root);
        root = null;
        reflection = null;
        karar = null;
        choiceCallback = null;
        messageCallback = null;
        UIScreenArt.Release(ArtFamilies);

        ModalUIManager.Release(ModalId);
        GamePause.Release(this);
    }

    private void RefreshChoice()
    {
        int c = karar.Aday;
        optionA.Selected = c == 0;
        optionB.Selected = c == 1;
        confirmRow.SetActive(c >= 0);
        if (c >= 0) confirmButton.Label.text = "Onayla · " + (c == 0 ? optionA : optionB).Label.text;
    }

    // ---------------------------------------------------------------- sahneler (Entegrasyon.json, R22–R24)

    private void BuildChoice(string title, string body, string labelA, string labelB)
    {
        bool demon = Presentation.iblis;
        RectTransform art = HikayeKit.Cover(root.transform, "Art", true);
        HikayeKit.Full(art, "p44_paths");
        // Soldaki ebeveyn ani parcasidir: levhanin kirik siniriyla kirpilir, sahnede yoktur.
        HikayeKisi other = HikayeRules.DigerEbeveyn(demon);
        float ph = other == HikayeKisi.Heroine ? 785f : 697f;
        Image parent = HikayeKit.Art(art, other == HikayeKisi.Heroine ? "p43_heroine" : "p43_demon_king", 26f, 104f, 523f, ph, new Color(1f, 1f, 1f, 0.86f));
        HikayeKit.Mask(parent, "p44_facet", 0f, true, false, null,
            new Vector4(26f / 1920f, 1f - (104f + ph) / 1080f, 523f / 1920f, ph / 1080f));
        Image edge = HikayeKit.Art(art, demon ? "p40_edge_demon" : "p40_edge_human", 580f, demon ? 143f : 87f, 760f, 1140f);
        HikayeKit.EdgeWind(edge, demon, 0.0024f);
        HikayeKit.Full(art, "p40_prism", new Color(1f, 1f, 1f, 0.76f));
        HikayeKit.Shade(root.transform, 0.60f, 0.92f);

        RectTransform stage = KosuKit.Stage(root.transform);
        HikayeKit.Baslik(stage, title);
        RectTransform p = HikayeKit.Panel(stage, "Metin", 403f, 522f, 1114f, 340f, UIArtSlots.CornerGold, TempoUITheme.Gold);
        HikayeKit.Anlati(p, body, 56f, 34f, 1002f, 214f);
        KosuKit.Hair(p, 278f, 262f, 558f, 0.6f);
        KosuKit.Text(p, "Bu seçim geri alınamaz.", 57f, 276f, 1000f, 40f, 26f, HikayeKit.Iblis, TextAlignmentOptions.Center);

        // Iki yol ayni boyda ve ayni agirlikta; renk yalniz ayirt etmek icindir.
        optionA = HikayeKit.Buton(stage, labelA, HikayeKit.Iblis, false, 360f, 888f, 558f, 70f, () => Choose(0));
        optionB = HikayeKit.Buton(stage, labelB, HikayeKit.Insan, false, 1002f, 888f, 558f, 70f, () => Choose(1));
        KosuKit.Pic(stage, UIArtSlots.Get(UIArtSlots.StarGold), 933f, 896f, 54f, 54f);

        RectTransform row = TempoCanvasFactory.Rect("OnaySatiri", stage);
        TempoCanvasFactory.Place(row, 480f, 982f, 960f, 62f);
        confirmRow = row.gameObject;
        confirmButton = HikayeKit.Buton(row, "Onayla", TempoUITheme.Gold, true, 0f, 0f, 660f, 62f, ConfirmChoice, 25f);
        HikayeKit.Buton(row, "Vazgeç", KosuKit.Soft, false, 690f, 0f, 270f, 62f, Cancel, 25f);
        HikayeOdak.Ver(root.transform, optionA.gameObject);
    }

    private void BuildMessage(string title, string body, string label)
    {
        RectTransform art = HikayeKit.Cover(root.transform, "Art", true);
        bool demon = Presentation.iblis, reflect = Presentation.sahne == HikayeSahnesi.Yansima;
        string plate = HikayeRules.SonLevhasi(demon, Presentation.oldurdu);
        float cx = !reflect && plate == "p46_kimsenin_silahi" ? 1070f : 960f;
        if (reflect)
        {
            // Oyuncu daima solda: Iblis rotasinda zemin ve cift figur cevrilir, kadran cevrilmez.
            HikayeKit.Full(art, "p45_obsidian", null, demon);
            HikayeKit.Art(art, "p36_lens", 746f, 94f, 428f, 428f, new Color(1f, 1f, 1f, 0.72f));
            HikayeKit.Art(art, "p43_dial", 746f, 94f, 428f, 428f, TempoUITheme.WithAlpha(TempoUITheme.Hex(0xFFDDAB), 0.9f));
            Half(art, demon, false);
            reflection = Half(art, demon, true).gameObject.AddComponent<CanvasGroup>();
            reflection.alpha = 0f;
            HikayeKit.Full(art, "p40_prism", new Color(1f, 1f, 1f, 0.72f));
        }
        else HikayeKit.Full(art, plate);
        HikayeKit.Shade(root.transform, reflect ? 0.45f : 0.55f, 0.80f);

        RectTransform stage = KosuKit.Stage(root.transform);
        HikayeKit.Baslik(stage, title, cx, reflect ? 324f : 374f);
        RectTransform p = reflect
            ? HikayeKit.Panel(stage, "Metin", 384f, 740f, 1152f, 195f, UIArtSlots.CornerGold, TempoUITheme.Gold, 60f)
            : HikayeKit.Panel(stage, "Metin", 367f, 749f, 1186f, 190f, UIArtSlots.CornerGold, TempoUITheme.Gold, 60f);
        HikayeKit.Anlati(p, body, 74f, 24f, p.sizeDelta.x - 148f, p.sizeDelta.y - 48f, 28f);
        HikayeButon next = HikayeKit.Buton(stage, label, TempoUITheme.Gold, true, 785f, reflect ? 960f : 965f, 350f, 72f, Continue);
        HikayeOdak.Ver(root.transform, next.gameObject);
    }

    /// <summary>Cift figurun bir yarisi. Maskenin A'si kaynakta soldaki Edge'dir; cevrilen levhada o sagda kalir.</summary>
    private static Image Half(RectTransform art, bool flip, bool reflectionSide)
    {
        Image img = HikayeKit.Full(art, "p45_halves", null, flip);
        HikayeKit.Mask(img, "p45_side", 0f, true, reflectionSide != flip);
        return img;
    }
}
