using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Olcu (kalip seridi) + Nabiz (halka) gostergesi. Tamamen calisma aninda kurulur; kendi ScreenSpaceOverlay canvas'i vardir.
/// Yalniz hem ComboPatternTracker hem PulseRingController olan bir PlayerCombat varken gorunur.
/// </summary>
public class OlcuNabizHUD : MonoBehaviour
{
    private const int MaxRingSlots = 8;
    private const int NoteBoxCount = 4;
    private const int PatternLineCount = 3;
    private const float RingRadius = 46f;
    private const float PollSeconds = 0.5f;
    private const float FlashSeconds = 0.2f;

    private static OlcuNabizHUD instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("OlcuNabizHUD");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<OlcuNabizHUD>();
    }

    // ---- bagli sistemler
    private PlayerCombat combat;
    private ComboPatternTracker tracker;
    private PulseRingController pulse;
    private float nextPoll;

    // ---- arayuz
    private GameObject widget;
    private RectTransform ringRoot;
    private readonly Image[] slotBg = new Image[MaxRingSlots];
    private readonly Image[] slotGlow = new Image[MaxRingSlots];
    private readonly TextMeshProUGUI[] slotGlyph = new TextMeshProUGUI[MaxRingSlots];
    private readonly RectTransform[] slotRt = new RectTransform[MaxRingSlots];
    private readonly PulseTokenId[] slotToken = new PulseTokenId[MaxRingSlots];
    private readonly bool[] slotTokenKnown = new bool[MaxRingSlots];
    private int shownSlotCount = -1;

    private readonly Image[] noteBg = new Image[NoteBoxCount];
    private readonly TextMeshProUGUI[] noteText = new TextMeshProUGUI[NoteBoxCount];
    private readonly int[] noteShown = new int[NoteBoxCount];

    private readonly TextMeshProUGUI[] lineText = new TextMeshProUGUI[PatternLineCount];
    private readonly ComboPattern[] lineShownPattern = new ComboPattern[PatternLineCount];
    private readonly int[] lineShownProgress = new int[PatternLineCount];
    private readonly int[] lineShownState = new int[PatternLineCount];

    private Image restGlow;
    private RectTransform restGlowRt;
    private bool restGlowOn;

    private int flashIndex = -1;
    private float flashUntil;

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        BuildUi();
        widget.SetActive(false);
    }

    private void OnDestroy()
    {
        Unbind();
        if (instance == this) instance = null;
    }

    // ================================================================ baglama / gorunurluk
    private void Unbind()
    {
        if (pulse != null) pulse.OnStep -= HandleStep;
        combat = null; tracker = null; pulse = null;
    }

    private void Poll()
    {
        bool menu = SceneManager.GetActiveScene().name == "MainMenu";
        PlayerCombat found = menu ? null : FindAnyObjectByType<PlayerCombat>();
        if (found != combat || combat == null)
        {
            Unbind();
            if (found != null)
            {
                var t = found.GetComponent<ComboPatternTracker>();
                var p = found.GetComponent<PulseRingController>();
                // Bilesenler PlayerCombat.Start'ta eklenir; yoksa sonraki yoklamada yeniden denenir.
                if (t != null && p != null)
                {
                    combat = found; tracker = t; pulse = p;
                    pulse.OnStep += HandleStep;
                    shownSlotCount = -1;
                    for (int i = 0; i < MaxRingSlots; i++) slotTokenKnown[i] = false;
                    for (int i = 0; i < NoteBoxCount; i++) noteShown[i] = -2;
                    for (int i = 0; i < PatternLineCount; i++) { lineShownPattern[i] = null; lineShownProgress[i] = -1; lineShownState[i] = -1; }
                }
            }
        }

        bool show = combat != null && tracker != null && pulse != null;
        if (widget.activeSelf != show) widget.SetActive(show);
    }

    private void HandleStep(int newHead, PulseTokenId token)
    {
        int n = pulse != null ? pulse.Steps.Count : 0;
        if (n <= 0) return;
        flashIndex = (newHead - 1 + n) % n;
        flashUntil = Time.unscaledTime + FlashSeconds;
    }

    // ================================================================ guncelleme
    private void Update()
    {
        if (Time.unscaledTime >= nextPoll)
        {
            nextPoll = Time.unscaledTime + PollSeconds;
            Poll();
        }
        if (!widget.activeSelf || combat == null || tracker == null || pulse == null) return;

        UpdateRing();
        UpdateNotes();
        UpdateRestPulse();
        UpdatePatterns();
    }

    private void UpdateRing()
    {
        IReadOnlyList<PulseTokenId> steps = pulse.Steps;
        int n = Mathf.Min(steps.Count, MaxRingSlots);
        if (n != shownSlotCount)
        {
            shownSlotCount = n;
            for (int i = 0; i < MaxRingSlots; i++)
            {
                slotRt[i].gameObject.SetActive(i < n);
                if (i < n)
                {
                    float ang = (90f - i * 360f / n) * Mathf.Deg2Rad;
                    slotRt[i].anchoredPosition = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * RingRadius;
                }
                slotTokenKnown[i] = false;
            }
        }

        float t = Time.unscaledTime;
        int head = pulse.Head;
        for (int i = 0; i < n; i++)
        {
            PulseTokenId token = steps[i];
            if (!slotTokenKnown[i] || slotToken[i] != token)
            {
                slotToken[i] = token;
                slotTokenKnown[i] = true;
                slotGlyph[i].text = PulseTokens.Glyph(token);
                slotGlow[i].color = TempoUITheme.WithAlpha(PulseTokens.GetColor(token), 0.8f);
            }

            bool isNext = i == head;
            bool flashing = i == flashIndex && t < flashUntil;
            float scale = isNext ? 1.35f : 1f;
            Color glyph = PulseTokens.GetColor(token);
            float alpha = isNext ? 1f : 0.55f;
            if (flashing)
            {
                float k = (flashUntil - t) / FlashSeconds;
                scale = 1f + 0.6f * k;
                glyph = Color.Lerp(glyph, Color.white, k);
                alpha = 1f;
            }
            slotRt[i].localScale = new Vector3(scale, scale, 1f);
            slotGlyph[i].color = TempoUITheme.WithAlpha(glyph, alpha);
            slotBg[i].color = new Color(0.06f, 0.06f, 0.06f, isNext || flashing ? 0.95f : 0.6f);
            slotGlow[i].enabled = isNext || flashing;
        }
    }

    private static string NoteLetter(int code)
    {
        switch ((ComboNote)code)
        {
            case ComboNote.Vurus: return "V";
            case ComboNote.Atilma: return "A";
            case ComboNote.Savusturma: return "S";
            case ComboNote.Carpisma: return "Ç";
            default: return "–";
        }
    }

    private static Color NoteColor(int code)
    {
        switch ((ComboNote)code)
        {
            case ComboNote.Vurus: return TempoUITheme.TextBright;
            case ComboNote.Atilma: return TempoUITheme.Cyan;
            case ComboNote.Savusturma: return TempoUITheme.VioletSoft;
            case ComboNote.Carpisma: return TempoUITheme.Violet;
            default: return TempoUITheme.TextDim;
        }
    }

    private void UpdateNotes()
    {
        ComboPatternMatcher m = tracker.Matcher;
        float now = Time.time;
        int count = m.IsExpired(now) ? 0 : m.Count;
        for (int b = 0; b < NoteBoxCount; b++)
        {
            // b = 0 en eski gorunen, NoteBoxCount-1 en yeni
            int idx = count - 1 - (NoteBoxCount - 1 - b);
            if (idx < 0)
            {
                if (noteShown[b] != -1)
                {
                    noteShown[b] = -1;
                    noteText[b].text = string.Empty;
                    noteBg[b].enabled = false;
                }
                continue;
            }

            int code = (int)m.GetNote(idx);
            if (noteShown[b] != code)
            {
                noteShown[b] = code;
                noteText[b].text = NoteLetter(code);
                noteBg[b].enabled = true;
            }
            float age = Mathf.Clamp01((now - m.GetTime(idx)) / m.ClearAfter);
            float a = 1f - 0.75f * age;
            noteText[b].color = TempoUITheme.WithAlpha(NoteColor(code), a);
            noteBg[b].color = new Color(0.09f, 0.09f, 0.09f, 0.9f * a);
        }
    }

    /// <summary>Es penceresi acikken nota seridinin arkasinda yumusak bir nabiz.</summary>
    private void UpdateRestPulse()
    {
        bool open = tracker.IsRestWindowOpen;
        if (open != restGlowOn)
        {
            restGlowOn = open;
            restGlow.enabled = open;
        }
        if (!open) return;
        float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f);
        restGlow.color = TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.18f + 0.32f * k);
        float sc = 1f + 0.06f * k;
        restGlowRt.localScale = new Vector3(sc, sc, 1f);
    }

    private void UpdatePatterns()
    {
        // Yalniz kilidi acik kaliplarin ilerlemesi gosterilir.
        IReadOnlyList<ComboPattern> patterns = tracker.ActivePatterns;
        ComboPatternMatcher m = tracker.Matcher;
        float now = Time.time;
        ComboPattern completing = m.MatchAttack(now, patterns);

        int used = 0; // en fazla 31 kalip
        for (int line = 0; line < PatternLineCount; line++)
        {
            int best = -1, bestProgress = -1;
            for (int i = 0; i < patterns.Count && i < 31; i++)
            {
                if ((used & (1 << i)) != 0) continue;
                ComboPattern p = patterns[i];
                if (p == null || p.notes == null) continue;
                int prog = m.GetProgress(p, now);
                if (prog > bestProgress) { bestProgress = prog; best = i; }
            }

            if (best < 0)
            {
                if (lineShownPattern[line] != null || lineShownState[line] != 0)
                {
                    lineShownPattern[line] = null;
                    lineShownState[line] = 0;
                    lineText[line].text = string.Empty;
                }
                continue;
            }

            used |= 1 << best;
            ComboPattern pat = patterns[best];
            int state = pat == completing ? 2 : (bestProgress > 0 ? 1 : 0);
            if (lineShownPattern[line] != pat || lineShownProgress[line] != bestProgress || lineShownState[line] != state)
            {
                lineShownPattern[line] = pat;
                lineShownProgress[line] = bestProgress;
                lineShownState[line] = state;
                lineText[line].text = BuildLine(pat, bestProgress);
                lineText[line].color = state == 2 ? TempoUITheme.Cyan
                    : state == 1 ? TempoUITheme.TextBright : TempoUITheme.TextDim;
            }
        }
    }

    private static string BuildLine(ComboPattern p, int progress)
    {
        var sb = new System.Text.StringBuilder(32);
        sb.Append(p.displayName).Append("  ");
        for (int i = 0; i < p.notes.Length; i++)
        {
            sb.Append(i < progress ? "●" : "○");
            if (i < p.notes.Length - 1) sb.Append(' ');
        }
        return sb.ToString();
    }

    // ================================================================ kurulum
    private void BuildUi()
    {
        var canvasGo = new GameObject("Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 15;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        widget = new GameObject("Widget", typeof(RectTransform));
        var wrt = (RectTransform)widget.transform;
        wrt.SetParent(canvasGo.transform, false);
        wrt.anchorMin = wrt.anchorMax = new Vector2(0.5f, 0f);
        wrt.pivot = new Vector2(0.5f, 0f);
        wrt.sizeDelta = new Vector2(420f, 140f);
        wrt.anchoredPosition = new Vector2(0f, 150f);

        // ---- halka (sol)
        ringRoot = NewRect("Ring", wrt);
        ringRoot.anchorMin = ringRoot.anchorMax = new Vector2(0f, 0.5f);
        ringRoot.pivot = new Vector2(0.5f, 0.5f);
        ringRoot.anchoredPosition = new Vector2(76f, 0f);
        ringRoot.sizeDelta = new Vector2(10f, 10f);

        var title = NewText("RingTitle", ringRoot, 11f, TempoUITheme.FontRole.Heading, TempoUITheme.TextDim);
        title.text = "NABIZ";
        title.alignment = TextAlignmentOptions.Center;
        Center(title.rectTransform, new Vector2(60f, 16f));

        for (int i = 0; i < MaxRingSlots; i++)
        {
            RectTransform slot = NewRect("Slot" + i, ringRoot);
            Center(slot, new Vector2(26f, 26f));
            slotRt[i] = slot;

            var glowRt = NewRect("Glow", slot);
            Center(glowRt, new Vector2(64f, 64f));
            slotGlow[i] = glowRt.gameObject.AddComponent<Image>();
            slotGlow[i].sprite = TempoUITheme.SoftGlow;
            slotGlow[i].raycastTarget = false;

            var bgRt = NewRect("Bg", slot);
            Center(bgRt, new Vector2(26f, 26f));
            slotBg[i] = bgRt.gameObject.AddComponent<Image>();
            slotBg[i].sprite = TempoUITheme.RoundedBox;
            slotBg[i].type = Image.Type.Sliced;
            slotBg[i].raycastTarget = false;

            slotGlyph[i] = NewText("Glyph", slot, 13f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright);
            slotGlyph[i].alignment = TextAlignmentOptions.Center;
            slotGlyph[i].characterSpacing = 0f;
            Center(slotGlyph[i].rectTransform, new Vector2(26f, 26f));
        }

        // ---- olcu seridi (sag)
        RectTransform strip = NewRect("Strip", wrt);
        strip.anchorMin = strip.anchorMax = new Vector2(0f, 1f);
        strip.pivot = new Vector2(0f, 1f);
        strip.anchoredPosition = new Vector2(170f, -8f);
        strip.sizeDelta = new Vector2(240f, 32f);

        restGlowRt = NewRect("RestGlow", strip);
        restGlowRt.anchorMin = restGlowRt.anchorMax = new Vector2(0f, 0.5f);
        restGlowRt.pivot = new Vector2(0.5f, 0.5f);
        restGlowRt.sizeDelta = new Vector2(190f, 60f);
        restGlowRt.anchoredPosition = new Vector2(NoteBoxCount * 18f, 0f);
        restGlow = restGlowRt.gameObject.AddComponent<Image>();
        restGlow.sprite = TempoUITheme.SoftGlow;
        restGlow.raycastTarget = false;
        restGlow.enabled = false;

        for (int b = 0; b < NoteBoxCount; b++)
        {
            RectTransform box = NewRect("Note" + b, strip);
            box.anchorMin = box.anchorMax = new Vector2(0f, 0.5f);
            box.pivot = new Vector2(0f, 0.5f);
            box.sizeDelta = new Vector2(30f, 30f);
            box.anchoredPosition = new Vector2(b * 36f, 0f);
            noteBg[b] = box.gameObject.AddComponent<Image>();
            noteBg[b].sprite = TempoUITheme.RoundedBox;
            noteBg[b].type = Image.Type.Sliced;
            noteBg[b].raycastTarget = false;
            noteBg[b].enabled = false;

            noteText[b] = NewText("Letter", box, 16f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright);
            noteText[b].alignment = TextAlignmentOptions.Center;
            noteText[b].characterSpacing = 0f;
            Center(noteText[b].rectTransform, new Vector2(30f, 30f));
            noteShown[b] = -2;
        }

        var label = NewText("StripLabel", strip, 11f, TempoUITheme.FontRole.Heading, TempoUITheme.TextDim);
        label.text = "ÖLÇÜ";
        label.alignment = TextAlignmentOptions.MidlineLeft;
        RectTransform lr = label.rectTransform;
        lr.anchorMin = lr.anchorMax = new Vector2(0f, 0.5f);
        lr.pivot = new Vector2(0f, 0.5f);
        lr.sizeDelta = new Vector2(60f, 16f);
        lr.anchoredPosition = new Vector2(NoteBoxCount * 36f + 4f, 0f);

        for (int l = 0; l < PatternLineCount; l++)
        {
            var line = NewText("Pattern" + l, wrt, 15f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim);
            line.alignment = TextAlignmentOptions.MidlineLeft;
            line.textWrappingMode = TextWrappingModes.NoWrap;
            line.overflowMode = TextOverflowModes.Overflow;
            RectTransform r = line.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.sizeDelta = new Vector2(250f, 22f);
            r.anchoredPosition = new Vector2(170f, -48f - l * 24f);
            lineText[l] = line;
            lineShownProgress[l] = -1;
            lineShownState[l] = -1;
        }
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Center(RectTransform rt, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, float size, TempoUITheme.FontRole role, Color color)
    {
        RectTransform rt = NewRect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(t, role, color);
        t.fontSize = size;
        t.raycastTarget = false;
        t.richText = false;
        return t;
    }
}
