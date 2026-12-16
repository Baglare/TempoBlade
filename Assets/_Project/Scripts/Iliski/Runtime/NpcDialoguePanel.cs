using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Hub NPC konusma seridi (3C, UI-05 R18). Gercek Hub sahnesi gorunur kalir; altta portre, ad ve tek ortak plaka durur. Dort
/// gorunum ailesi vardir (HikayeRules.Aile): gundelik, ani (Gumus), donum noktasi (Altin), romantik secim. Bag puani, kademe,
/// yol ve kirginlik GOSTERILMEZ. Ilerleme: Etkilesim tusu, Bosluk, Enter ya da tiklama; secenek: tiklama ya da 1-4. Romantik
/// secenegin bulundugu adimda secim once adaydir, ayri Onayla ile uygulanir; Vazgec ve Esc adayi dusurur. Aday yokken Esc
/// kapatir: secim yapilmadiysa sahne bekleyen kalir, yapildiysa tamamlanmis sayilir (NpcConversation.Abandon).
/// Akis saf NpcConversation'dadir; panel yalniz gosterir. Konusma bitince kayit yazilir ve NPC isaretleri yenilenir.
/// </summary>
public class NpcDialoguePanel : MonoBehaviour
{
    private const string ModalId = "npc_konusma";

    private static NpcDialoguePanel instance;
    private static int closedFrame = -1;

    public static bool IsOpen => instance != null && instance.conversation != null;
    /// <summary>Acik konusma (test icin).</summary>
    public static NpcConversation Current => instance != null ? instance.conversation : null;
    /// <summary>Son kapanan konusma (test icin).</summary>
    public static NpcConversation Last { get; private set; }

    private NpcConversation conversation;
    private int openedFrame;

    private GameObject root;
    private RectTransform stage, view;
    // Gecilen son satirlar secenegin ustunde kalir: oyuncu neye cevap verdigini gorur.
    private string lastLine = "", lastNarration = "";
    private HikayeKarari karar;
    private readonly List<HikayeButon> rows = new List<HikayeButon>();
    private readonly List<Image> marks = new List<Image>();
    private HikayeButon confirmButton, cancelButton;

    /// <summary>Gorunen aile ve romantik aday (kabul okur; aday yoksa -1).</summary>
    public static DiyalogAilesi Family { get; private set; }
    public static int Candidate => instance != null && instance.karar != null ? instance.karar.Aday : -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { closedFrame = -1; Last = null; }

    public static bool Open(string npc)
    {
        if (Time.frameCount == closedFrame || IsOpen) return false;
        IliskiSaveState all = IliskiService.Data;
        if (all == null) return false;
        if (instance == null)
        {
            var go = new GameObject("NpcDialoguePanel");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<NpcDialoguePanel>();
        }
        int day = IliskiService.DayIndex;
        bool injured = CompanionRules.IsInjured(all.Get(npc), day);
        NpcConversation c = NpcConversation.Begin(IliskiService.Book(npc), all, npc, day, UnityEngine.Random.Range(0, 100000), injured);
        if (c == null) return false;
        return instance.Show(c);
    }

    public static void Close()
    {
        if (instance != null) instance.Hide();
    }

    // ---------------------------------------------------------------- yasam dongusu

    private void Awake()
    {
        Build();
        root.SetActive(false);
        SceneManager.activeSceneChanged += HandleSceneChanged;
    }

    private void OnDestroy()
    {
        SceneManager.activeSceneChanged -= HandleSceneChanged;
        if (instance == this) instance = null;
    }

    private void HandleSceneChanged(Scene a, Scene b) { if (conversation != null) Hide(); }

    private bool Show(NpcConversation c)
    {
        if (!ModalUIManager.Instance.TryOpenModal(ModalId, root)) return false;
        conversation = c;
        openedFrame = Time.frameCount;
        SetPlayerMovement(false);
        TempoCanvasFactory.EnsureEventSystem();
        EscapeRouter.Push(this, Back);
        lastLine = lastNarration = "";
        root.SetActive(true);
        if (c.Done) { Finish(); return true; }
        Refresh();
        return true;
    }

    private void Hide()
    {
        if (conversation == null) return;
        // Yarida kapatma (Esc, sahne degisimi): secimi yapilmis sahne kesinlesir, zincir bekleyenlere yazilir (K36).
        conversation.Abandon();
        Last = conversation;
        conversation = null;
        closedFrame = Time.frameCount;
        EscapeRouter.Pop(this);
        root.SetActive(false);
        ModalUIManager.Release(ModalId);
        SetPlayerMovement(true);
        HubInteractable.ShowAllPrompts();
        IliskiService.Save();
        IliskiService.NotifyChanged();
    }

    private void Finish() { Hide(); }

    /// <summary>Esc: once romantik aday duser; aday yoksa konusma kapanir.</summary>
    private void Back()
    {
        if (!CancelCandidate()) Hide();
    }

    private bool CancelCandidate()
    {
        if (karar == null || !karar.Vazgec()) return false;
        RefreshCandidate();
        return true;
    }

    /// <summary>Oyuncunun secimi: olagan secenek hemen, romantik adimda once aday.</summary>
    private void Pick(int i)
    {
        if (conversation == null) return;
        if (karar == null) { Choose(i); return; }
        if (karar.Sec(i, Time.unscaledTime)) RefreshCandidate();
    }

    private void ConfirmPick()
    {
        if (conversation == null || karar == null) return;
        int i = karar.Onayla(Time.unscaledTime);
        if (i >= 0) Choose(i);
    }

    private void Update()
    {
        if (conversation == null || Time.frameCount == openedFrame) return;
        DialogueStep step = conversation.Current;
        if (step == null) { Finish(); return; }
        Keyboard kb = Keyboard.current;
        if (step.IsChoice)
        {
            if (kb == null) return;
            if (karar != null && karar.Aday >= 0 && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) { ConfirmPick(); return; }
            for (int i = 0; i < step.choices.Count && i < 4; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) { Pick(i); return; }
            return;
        }
        bool next = TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.Interact)
            || (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame));
        if (next) Next();
    }

    /// <summary>Satiri gecer (test ve tiklama).</summary>
    public static void Next()
    {
        if (instance == null || instance.conversation == null) return;
        if (!instance.conversation.Advance()) instance.Finish();
        else instance.Refresh();
    }

    /// <summary>Secenegi uygular (test ve onaylanan secim; romantik adimda panel once aday ister, bkz. Pick).</summary>
    public static void Choose(int i)
    {
        if (instance == null || instance.conversation == null) return;
        if (!instance.conversation.Choose(i)) instance.Finish();
        else instance.Refresh();
    }

    // ---------------------------------------------------------------- gosterim

    private void Refresh()
    {
        NpcConversation c = conversation;
        DialogueStep step = c != null ? c.Current : null;
        if (step == null) return;
        bool romantic = false;
        if (step.IsChoice) foreach (DialogueChoice ch in step.choices) romantic |= ch.Romantic;
        Family = HikayeRules.Aile(c.IsCasual, IliskiRules.IsGold(c.SceneId), romantic);
        karar = romantic ? new HikayeKarari() : null;
        if (!step.IsChoice)
        {
            if (step.narration) lastNarration = step.text;
            else { lastLine = step.text; }
        }
        Draw(c, step);
        if (!step.IsChoice && !step.narration) lastNarration = ""; // anlati yalniz ardindan gelen replige eslik eder
    }

    private void RefreshCandidate()
    {
        int c = karar.Aday;
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].Selected = i == c;
            marks[i].enabled = i == c;
        }
        confirmButton.gameObject.SetActive(c >= 0);
        cancelButton.gameObject.SetActive(c >= 0);
    }

    private static void SetPlayerMovement(bool enabled)
    {
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc == null) return;
        pc.canMove = enabled;
        Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
        if (rb != null && !enabled) rb.linearVelocity = Vector2.zero;
    }

    // ---------------------------------------------------------------- kurulum (Entegrasyon.json, R18)

    private void Build()
    {
        Canvas canvas = TempoCanvasFactory.Create("Canvas", UILayers.Dialogue, transform);
        RectTransform rt = TempoCanvasFactory.Stretch(TempoCanvasFactory.Rect("Root", canvas.transform));
        root = rt.gameObject;
        UIGradients.Layer(rt, "Golge", UIGradients.Vertical, Vector2.zero, new Vector2(1f, 0.52f), TempoUITheme.WithAlpha(TempoUITheme.Hex(0x060409), 0.78f));
        stage = KosuKit.Stage(rt);
    }

    private static (Color accent, string corner) Look(DiyalogAilesi f)
    {
        switch (f)
        {
            case DiyalogAilesi.Romantik: return (HikayeKit.Romantik, UIArtSlots.CornerViolet);
            case DiyalogAilesi.Altin: return (HikayeKit.Altin, UIArtSlots.CornerGold);
            default: return (HikayeKit.Gumus, UIArtSlots.CornerSilver);
        }
    }

    private void Draw(NpcConversation c, DialogueStep step)
    {
        if (view != null) { view.gameObject.SetActive(false); Destroy(view.gameObject); }
        rows.Clear();
        marks.Clear();
        confirmButton = cancelButton = null;
        view = TempoCanvasFactory.Stretch(TempoCanvasFactory.Rect("View", stage));

        const float left = 41f, width = 1838f, bottom = 1041f, textX = 739f, rowH = 54f, rowGap = 8f;
        (Color accent, string corner) = Look(Family);
        bool casual = Family == DiyalogAilesi.Gundelik;
        int n = step.IsChoice ? step.choices.Count : 0;
        float prompt = (lastNarration != "" ? 44f : 0f) + (lastLine != "" ? 82f : 0f);
        float need = step.IsChoice ? 34f + prompt + n * (rowH + rowGap) + (karar != null ? 74f : 22f) : 0f;
        float h = Mathf.Max(casual ? 300f : 387f, need); // cok secenekte plaka yukari buyur
        float top = bottom - h;

        RectTransform panel = HikayeKit.Panel(view, "Serit", left, top, width, h, corner, accent, 85f);
        if (!step.IsChoice)
        {
            Image hit = panel.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            Button b = panel.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(Next);
        }

        // Portre plakanin ustune tasar; Ebe'nin saci gercek gunune gore renklenir.
        float size = casual ? 453f : 456f;
        Image face = HikayeKit.Art(view, HikayeRules.Portre(c.npc), 46f, bottom - 15f - size, size, size);
        if (c.npc == NpcIds.Ebe)
        {
            Color hair = NpcBody.EbeHair(IliskiRules.EbeLook(IliskiService.DayIndex, IliskiService.Data != null ? IliskiService.Data.nameWrittenDay : -1));
            HikayeKit.Mask(face, "p42_ebe_hair", 0f, false, false, hair);
        }

        KosuKit.Name(view, NpcIds.DisplayName(c.npc), 465f, top + 38f, 226f, 42f, TempoUITheme.Ivory);
        KosuKit.Hair(view, 441f, top + 106f, 250f, 0.6f, accent);
        KosuKit.Text(view, HikayeRules.AileAdi(Family), 465f, top + 122f, 240f, 36f, 25f, accent, TextAlignmentOptions.MidlineLeft);
        Image divider = TempoCanvasFactory.Image(view, "Ayirac", TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(accent, 0.45f));
        TempoCanvasFactory.Place(divider.rectTransform, 732f, top + 60f, 1.5f, h - 120f);

        if (step.IsChoice) DrawChoices(step, top, textX, rowH, rowGap, accent, bottom);
        else DrawLine(step, top, h, textX);
    }

    private void DrawLine(DialogueStep step, float top, float h, float textX)
    {
        TextMeshProUGUI t = KosuKit.Text(view, step.text, textX + 41f, top + 44f, 1040f, h - 118f, 33f,
            step.narration ? KosuKit.Soft : TempoUITheme.Ivory, TextAlignmentOptions.Left);
        t.gameObject.name = "Satir";
        t.richText = false;
        t.fontStyle = step.narration ? FontStyles.Italic : FontStyles.Normal;
        t.enableAutoSizing = true;
        t.fontSizeMax = 33f;
        t.fontSizeMin = 20f;
        string key = TempoKeybinds.KeyName(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Interact));
        KosuKit.KeyHint(view, key, "Devam", 1640f, top + h - 62f);
        KosuKit.KeyHint(view, "Esc", "Kapat", 1440f, top + h - 62f);
    }

    private void DrawChoices(DialogueStep step, float top, float textX, float rowH, float rowGap, Color accent, float bottom)
    {
        float y = top + 26f;
        if (lastNarration != "")
        {
            TextMeshProUGUI s = KosuKit.Text(view, lastNarration, textX + 41f, y, 1040f, 38f, 24f, KosuKit.Soft, TextAlignmentOptions.MidlineLeft);
            s.richText = false;
            s.fontStyle = FontStyles.Italic;
            s.enableAutoSizing = true;
            s.fontSizeMax = 24f;
            s.fontSizeMin = 16f;
            y += 44f;
        }
        if (lastLine != "")
        {
            TextMeshProUGUI l = KosuKit.Text(view, lastLine, textX + 41f, y, 1040f, 74f, 30f, TempoUITheme.Ivory, TextAlignmentOptions.MidlineLeft);
            l.gameObject.name = "Satir";
            l.richText = false;
            l.enableAutoSizing = true;
            l.fontSizeMax = 30f;
            l.fontSizeMin = 18f;
            y += 82f;
        }
        for (int i = 0; i < step.choices.Count; i++)
        {
            int index = i;
            DialogueChoice ch = step.choices[i];
            HikayeButon b = HikayeKit.Buton(view, ch.text, ch.Romantic ? HikayeKit.Romantik : KosuKit.Soft, false, textX + 45f, y, 1030f, rowH, () => Pick(index), 25f);
            b.Label.font = TempoUITheme.GetFont(TempoUITheme.FontRole.Text);
            b.Label.alignment = TextAlignmentOptions.MidlineLeft;
            b.Label.rectTransform.offsetMin = new Vector2(74f, 4f);
            TextMeshProUGUI num = KosuKit.Text(b.transform, (i + 1).ToString(), 22f, 0f, 40f, rowH, 20f, TempoUITheme.WithAlpha(accent, 0.75f), TextAlignmentOptions.Midline);
            num.gameObject.name = "Tus";
            Image star = KosuKit.Pic(b.transform, UIArtSlots.Get(UIArtSlots.StarGold), 21f, 6f, 42f, 42f);
            star.enabled = false;
            marks.Add(star);
            rows.Add(b);
            y += rowH + rowGap;
        }
        if (karar == null) return;
        confirmButton = HikayeKit.Buton(view, "Onayla", HikayeKit.Romantik, false, 1392f, bottom - 72f, 196f, 50f, ConfirmPick, 23f);
        cancelButton = HikayeKit.Buton(view, "Vazgeç", KosuKit.Soft, false, 1608f, bottom - 72f, 196f, 50f, () => CancelCandidate(), 23f);
        RefreshCandidate();
    }
}
