using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Hub NPC konusma seridi (3C). Ekranin altinda; solda konusanin adi, kademesi ve bag cubugu (kirginsa nedeni), sagda satir
/// ya da secenekler. Romantik secenek mor ve "romantik" etiketli (iliski-sistemi §3.1). Ilerleme: Etkilesim tusu, Bosluk,
/// Enter ya da tiklama; secenek: tiklama ya da 1-4. Esc kapatir: secim yapilmadiysa sahne bekleyen kalir, yapildiysa
/// sahne tamamlanmis sayilir ve zincir sahnesi sonraki konusmaya kalir (NpcConversation.Abandon).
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
    private TMP_Text nameText, tierText, noteText, lineText, hintText;
    private Image bondFill;
    private RectTransform choiceBox;
    private readonly List<Button> choiceButtons = new List<Button>();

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
        EnsureEventSystem();
        EscapeRouter.Push(this, Hide);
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

    private void Update()
    {
        if (conversation == null || Time.frameCount == openedFrame) return;
        DialogueStep step = conversation.Current;
        if (step == null) { Finish(); return; }
        Keyboard kb = Keyboard.current;
        if (step.IsChoice)
        {
            if (kb == null) return;
            for (int i = 0; i < step.choices.Count && i < 4; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) { Choose(i); return; }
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

    /// <summary>Secenek secer (test ve tiklama).</summary>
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
        if (c == null) return;
        NpcBondState s = c.state;
        nameText.text = NpcIds.DisplayName(c.npc);
        BondTier tier = s.Tier;
        int next = tier < BondTier.Baglilik ? IliskiRules.Threshold(tier + 1) : 100;
        string path = s.path == (int)BondPath.Romantizm ? "  ·  romantizm" : s.path == (int)BondPath.Dostluk ? "  ·  dostluk" : "";
        tierText.text = TierName(tier) + "  " + s.bond + " / " + next + path;
        bondFill.fillAmount = Mathf.Clamp01(s.bond / (float)Mathf.Max(1, next));
        noteText.text = s.Grudging ? "Kırgın: " + GrudgeText(s.grudge) : (c.IsCasual ? "" : (IliskiRules.IsGold(c.SceneId) ? "ÖNEMLİ KONUŞMA" : "KONUŞMA"));
        noteText.color = s.Grudging ? TempoUITheme.Crimson : TempoUITheme.Cyan;

        foreach (Button b in choiceButtons) Destroy(b.gameObject);
        choiceButtons.Clear();
        DialogueStep step = c.Current;
        if (step == null) return;
        if (step.IsChoice)
        {
            lineText.text = "";
            for (int i = 0; i < step.choices.Count; i++)
            {
                DialogueChoice ch = step.choices[i];
                int index = i;
                string label = (i + 1) + ".  " + ch.text + (ch.Romantic ? "   — romantik" : "");
                Button b = MakeButton(choiceBox, label, ch.Romantic ? TempoButtonFX.Variant.Accent : TempoButtonFX.Variant.Solid, () => Choose(index));
                var rt = (RectTransform)b.transform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.offsetMin = new Vector2(0f, -(i + 1) * 54f + 4f);
                rt.offsetMax = new Vector2(0f, -i * 54f);
                if (ch.Romantic) b.GetComponentInChildren<TMP_Text>().color = TempoUITheme.VioletSoft;
                choiceButtons.Add(b);
            }
            hintText.text = "Seç: tıkla ya da 1–" + step.choices.Count + "   ·   Esc: kapat";
        }
        else
        {
            lineText.text = step.text;
            lineText.fontStyle = step.narration ? FontStyles.Italic : FontStyles.Normal;
            lineText.color = step.narration ? TempoUITheme.TextDim : TempoUITheme.TextBright;
            string key = TempoKeybinds.KeyName(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Interact));
            hintText.text = "[" + key + "] / Boşluk: devam   ·   Esc: kapat";
        }
    }

    public static string TierName(BondTier t)
    {
        switch (t)
        {
            case BondTier.Tanidik: return "Tanıdık";
            case BondTier.Guven: return "Güven";
            case BondTier.Yakinlik: return "Yakınlık";
            case BondTier.Baglilik: return "Bağlılık";
            default: return "Yabancı";
        }
    }

    private static string GrudgeText(string reason)
    {
        switch (reason)
        {
            case "sozunu-kestin": return "Sözünü kestin.";
            case "demiri-dinlemiyorsun": return "Demiri dinlemiyorsun.";
            case "sarkimi-dinlemedin": return "Şarkımı dinlemedin.";
            case "hep-one-atiyorsun": return "Hep öne atıyorsun.";
            case "yalan": return "Yalan söyledin.";
            case "sus": return "Beni süs diye getirdin.";
            case "heroine-oldu": return "Onu öldürdün.";
            case "demonking-oldu": return "Onu öldürdün.";
            default: return reason;
        }
    }

    private static void SetPlayerMovement(bool enabled)
    {
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc == null) return;
        pc.canMove = enabled;
        Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
        if (rb != null && !enabled) rb.linearVelocity = Vector2.zero;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
    }

    // ---------------------------------------------------------------- kurulum

    private void Build()
    {
        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 190;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(canvasGo.transform, false);
        var rootRt = (RectTransform)root.transform;
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;

        // Alt serit: tiklama ilerletir.
        var strip = NewRect("Serit", root.transform);
        strip.anchorMin = new Vector2(0.5f, 0f);
        strip.anchorMax = new Vector2(0.5f, 0f);
        strip.pivot = new Vector2(0.5f, 0f);
        strip.anchoredPosition = new Vector2(0f, 40f);
        strip.sizeDelta = new Vector2(1480f, 300f);
        var stripImg = strip.gameObject.AddComponent<Image>();
        stripImg.sprite = TempoUITheme.RoundedBox;
        stripImg.type = Image.Type.Sliced;
        stripImg.color = TempoUITheme.WithAlpha(TempoUITheme.Panel, 0.95f);
        var stripButton = strip.gameObject.AddComponent<Button>();
        stripButton.transition = Selectable.Transition.None;
        stripButton.onClick.AddListener(() =>
        {
            if (conversation != null && conversation.Current != null && !conversation.Current.IsChoice) Next();
        });

        var stripe = NewRect("Cizgi", strip);
        stripe.anchorMin = new Vector2(0f, 0f);
        stripe.anchorMax = new Vector2(0f, 1f);
        stripe.pivot = new Vector2(0f, 0.5f);
        stripe.sizeDelta = new Vector2(5f, 0f);
        stripe.gameObject.AddComponent<Image>().color = TempoUITheme.Violet;

        nameText = NewText(strip, 40f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright);
        Place(nameText.rectTransform, 40f, -28f, 380f, 50f);
        tierText = NewText(strip, 18f, TempoUITheme.FontRole.Heading, TempoUITheme.TextMuted);
        Place(tierText.rectTransform, 40f, -86f, 380f, 24f);

        var barBg = NewRect("BagCubugu", strip);
        Place(barBg, 40f, -118f, 330f, 8f);
        barBg.gameObject.AddComponent<Image>().color = TempoUITheme.PanelHigh;
        var fill = NewRect("Dolgu", barBg);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        bondFill = fill.gameObject.AddComponent<Image>();
        bondFill.color = TempoUITheme.Violet;
        bondFill.type = Image.Type.Filled;
        bondFill.fillMethod = Image.FillMethod.Horizontal;
        bondFill.sprite = TempoUITheme.RoundedBox;

        noteText = NewText(strip, 15f, TempoUITheme.FontRole.Heading, TempoUITheme.Cyan);
        noteText.characterSpacing = 4f;
        Place(noteText.rectTransform, 40f, -140f, 380f, 60f);
        noteText.textWrappingMode = TextWrappingModes.Normal;

        lineText = NewText(strip, 27f, TempoUITheme.FontRole.Body, TempoUITheme.TextBright);
        lineText.textWrappingMode = TextWrappingModes.Normal;
        Place(lineText.rectTransform, 460f, -34f, 980f, 200f);

        choiceBox = NewRect("Secenekler", strip);
        Place(choiceBox, 460f, -28f, 980f, 230f);

        hintText = NewText(strip, 15f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
        hintText.alignment = TextAlignmentOptions.BottomRight;
        var hr = hintText.rectTransform;
        hr.anchorMin = hr.anchorMax = new Vector2(1f, 0f);
        hr.pivot = new Vector2(1f, 0f);
        hr.anchoredPosition = new Vector2(-28f, 16f);
        hr.sizeDelta = new Vector2(700f, 22f);
    }

    private static Button MakeButton(Transform parent, string label, TempoButtonFX.Variant variant, Action onClick)
    {
        RectTransform rect = NewRect("Secenek", parent);
        rect.gameObject.AddComponent<Image>();
        var button = rect.gameObject.AddComponent<Button>();
        TMP_Text text = NewText(rect, 22f, TempoUITheme.FontRole.Body, TempoUITheme.TextBright);
        text.text = label;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform tr = text.rectTransform;
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(18f, 0f);
        tr.offsetMax = new Vector2(-8f, 0f);
        button.onClick.AddListener(() => onClick());
        TempoButtonFX.Apply(button, variant);
        return button;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static TMP_Text NewText(Transform parent, float size, TempoUITheme.FontRole role, Color color)
    {
        RectTransform rt = NewRect("Text", parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(t, role, color);
        t.fontSize = size;
        t.raycastTarget = false;
        t.richText = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.alignment = TextAlignmentOptions.TopLeft;
        return t;
    }
}
