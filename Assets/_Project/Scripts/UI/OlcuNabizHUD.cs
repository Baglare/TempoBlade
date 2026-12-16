using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Savas HUD'u tamamlayicilari (UI-03, konsept 3: normal savas). Calisma aninda kurulur, kendi tuvali vardir; yalniz
/// ComboPatternTracker ve PulseRingController olan bir PlayerCombat varken gorunur.
///  - Sol alt (Tempo kilicinin sagi): gercek Nabiz halkalari (Iblis / Insan Kalbi), jeton yuvalari, sira, dinlenme, muhur.
///  - Alt orta-sag: "Olcu" uc ayri kalip yuvasi; notalar savas eylemi ikonlari (Es muzikal sus isareti), ilerleme tik,
///    siradaki nota vurgulu; Vurgu (ComboPatternTracker.OnAccent) kartta kendiliginden parlar.
///  - Sag alt: kilidi acik silah yetenegi, gercek bekleme suresi ve gercek tus.
///  - Ust: oncelikli mesaj seridi (HudMessageQueue: Uyari &gt; Odul &gt; Ogretici); kaynak: Muhur seviye atlama.
/// Ikonlar UIIconCatalog kimliklerinden (P7/P8); dosya yoksa kalici prosedurel glif. Uydurma deger gosterilmez.
/// </summary>
public class OlcuNabizHUD : MonoBehaviour
{
    private const int MaxRingSlots = 8;
    private const int PatternSlotCount = 3;
    private const int MaxNotes = 6;
    private const float RingRadius = 45f;
    private const float PollSeconds = 0.5f;
    private const float FlashSeconds = 0.2f;
    private const float AccentSeconds = 0.9f;
    private const float CardW = 214f, CardH = 104f, CardGap = 12f;
    private const float AbilityReserve = 196f;
    private static readonly Color CardRest = new Color(0.36f, 0.33f, 0.42f, 1f), CardLive = new Color(0.60f, 0.50f, 0.32f, 1f);

    private static OlcuNabizHUD instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("OlcuNabizHUD");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<OlcuNabizHUD>();
    }

    /// <summary>HUD ust mesaj seridine gonderir (UI-04/05 kaynaklari da bunu kullanir).</summary>
    public static void PostMessage(string id, HudMessageKind kind, string text, float seconds = 3.5f)
    {
        if (instance == null) return;
        instance.messages.Post(id, kind, text, seconds, Time.unscaledTime);
    }

    // ---- bagli sistemler
    private PlayerCombat combat;
    private ComboPatternTracker tracker;
    private PulseRingController pulse;
    private WeaponKitController kit;
    private SkillTreeManager tree;
    private float nextPoll;

    // ---- arayuz
    private GameObject widget;

    /// <summary>Bir kalbin halka gorunumu (Iblis ve Insan).</summary>
    private sealed class RingView
    {
        public RectTransform root;
        public CanvasGroup group;
        public TextMeshProUGUI title;
        public Image frame;
        public Image lockIcon;
        public readonly Image[] bg = new Image[MaxRingSlots];
        public readonly Image[] glow = new Image[MaxRingSlots];
        public readonly Image[] icon = new Image[MaxRingSlots];
        public readonly TextMeshProUGUI[] glyph = new TextMeshProUGUI[MaxRingSlots];
        public readonly RectTransform[] rt = new RectTransform[MaxRingSlots];
        public readonly PulseTokenId[] token = new PulseTokenId[MaxRingSlots];
        public readonly bool[] known = new bool[MaxRingSlots];
        public int shownCount = -1;
        public int flashIndex = -1;
        public float flashUntil;
    }

    private readonly RingView[] rings = new RingView[2];
    private float awakenPopUntil;

    private sealed class PatternCard
    {
        public RectTransform root;
        public TempoFrame frame;
        public TextMeshProUGUI name;
        public TextMeshProUGUI noteLabel;
        public readonly RectTransform[] slot = new RectTransform[MaxNotes];
        public readonly Image[] slotFrame = new Image[MaxNotes];
        public readonly Image[] icon = new Image[MaxNotes];
        public readonly Image[] tick = new Image[MaxNotes];
        public TextMeshProUGUI accent;
        public ComboPattern shown;
        public int shownProgress = -1;
        public int shownState = -1;
        public float accentUntil;
    }

    private readonly PatternCard[] cards = new PatternCard[PatternSlotCount];
    private RectTransform olcuRoot;
    private TextMeshProUGUI olcuTitle;
    private OlcuKarti lesson;
    /// <summary>Olcu ve Vurgu ogretici karti (kabul okur).</summary>
    public static OlcuKarti Lesson => instance != null ? instance.lesson : null;

    private RectTransform abilityRoot;
    private Image abilityIcon, abilityShade;
    private TextMeshProUGUI abilityName, abilityKey, abilityTime;
    private Image abilityClock;
    private string abilityKit;

    private TextMeshProUGUI crossText;
    private float crossUntil;
    private const float CrossCueSeconds = 1.4f;

    private readonly HudMessageQueue messages = new HudMessageQueue();
    private RectTransform laneTop, laneTutorial;
    private TextMeshProUGUI laneTopText, laneTutorialText, laneTutorialTitle;
    private Image laneTopIcon;
    private TempoFrame laneTopFrame;

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        BuildUi();
        widget.SetActive(false);
        CrossPulseRuntime.OnCrossPulse += HandleCrossPulse;
    }

    private void OnDestroy()
    {
        Unbind();
        CrossPulseRuntime.OnCrossPulse -= HandleCrossPulse;
        if (instance == this) instance = null;
    }

    private void HandleCrossPulse(CrossPulseEffect e)
    {
        if (crossText == null) return;
        crossText.text = "Çapraz Nabız · " + CrossPulseRules.NameOf(e);
        crossUntil = Time.unscaledTime + CrossCueSeconds;
    }

    private void UpdateCrossCue()
    {
        float left = crossUntil - Time.unscaledTime;
        bool on = left > 0f;
        if (crossText.gameObject.activeSelf != on) crossText.gameObject.SetActive(on);
        if (on) crossText.alpha = Mathf.Clamp01(left / 0.4f);
    }

    // ================================================================ baglama / gorunurluk
    private void Unbind()
    {
        if (pulse != null)
        {
            pulse.OnHeartStep -= HandleStep;
            pulse.OnHumanHeartAwakened -= HandleAwakened;
        }
        if (tracker != null) tracker.OnAccent -= HandleAccent;
        if (tree != null) tree.OnLevelUp -= HandleLevelUp;
        combat = null; tracker = null; pulse = null; kit = null; tree = null;
    }

    private void Poll()
    {
        bool menu = SceneManager.GetActiveScene().name == "MainMenu";
        PlayerCombat found = menu ? null : FindAnyObjectByType<PlayerCombat>();
        if (found != combat || combat == null)
        {
            Unbind();
            messages.Clear();
            if (found != null)
            {
                var t = found.GetComponent<ComboPatternTracker>();
                var p = found.GetComponent<PulseRingController>();
                // Bilesenler PlayerCombat.Start'ta eklenir; yoksa sonraki yoklamada yeniden denenir.
                if (t != null && p != null)
                {
                    combat = found; tracker = t; pulse = p;
                    kit = found.GetComponent<WeaponKitController>();
                    pulse.OnHeartStep += HandleStep;
                    pulse.OnHumanHeartAwakened += HandleAwakened;
                    tracker.OnAccent += HandleAccent;
                    tree = SkillTreeManager.Instance;
                    if (tree != null) tree.OnLevelUp += HandleLevelUp;
                    for (int r = 0; r < rings.Length; r++)
                    {
                        rings[r].shownCount = -1;
                        rings[r].flashIndex = -1;
                        for (int i = 0; i < MaxRingSlots; i++) rings[r].known[i] = false;
                    }
                    foreach (var c in cards) { c.shown = null; c.shownProgress = -1; c.shownState = -1; c.accentUntil = 0f; }
                }
            }
        }
        else if (kit == null && combat != null) kit = combat.GetComponent<WeaponKitController>();

        bool show = combat != null && tracker != null && pulse != null;
        if (widget.activeSelf != show) widget.SetActive(show);
    }

    private void HandleStep(PulseHeart heart, int newHead, PulseTokenId token)
    {
        int n = pulse != null ? pulse.GetSteps(heart).Count : 0;
        if (n <= 0) return;
        RingView v = rings[(int)heart];
        // Adimlanan yuva halkanin yonune baglidir: ileri yonde Head'in bir oncesi, Ters Nabiz'da (C15) bir sonrasi (K57).
        v.flashIndex = PulseRing.SteppedSlot(newHead, pulse.GetDirection(heart), n);
        v.flashUntil = Time.unscaledTime + FlashSeconds;
    }

    private void HandleAwakened() => awakenPopUntil = Time.unscaledTime + 1.2f;

    private void HandleAccent(ComboPattern p)
    {
        lesson.OnAccent(p);
        foreach (var c in cards)
            if (c.shown == p) { c.accentUntil = Time.unscaledTime + AccentSeconds; return; }
        // Kalip kartlarda degilse (ilk uc disi) en ustteki karta yazilir: Vurgu bilgisi kaybolmaz.
        if (cards[0].shown != null) cards[0].accentUntil = Time.unscaledTime + AccentSeconds;
    }

    private void HandleLevelUp(string treeId, int level)
    {
        string name = SkillTreeIds.TreeDisplayName(treeId);
        if (string.IsNullOrEmpty(name)) return;
        messages.Post("levelup:" + treeId, HudMessageKind.Reward, $"{name} Mührü · Seviye {level}", 3.2f, Time.unscaledTime);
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
        UpdatePatterns();
        UpdateAbility();
        UpdateCrossCue();
        UpdateMessages();
    }

    private void UpdateRing()
    {
        bool humanAwake = pulse.HumanHeartAwake;
        UpdateRingView(PulseHeart.Demon, humanAwake);
        UpdateRingView(PulseHeart.Human, humanAwake);
    }

    private void UpdateRingView(PulseHeart heart, bool humanAwake)
    {
        RingView v = rings[(int)heart];
        PulseHeartStatus status = pulse.GetStatus(heart);
        bool visible = status != PulseHeartStatus.Dormant;
        if (v.root.gameObject.activeSelf != visible) v.root.gameObject.SetActive(visible);
        if (!visible) return;

        bool sealedHeart = status == PulseHeartStatus.Sealed;
        bool secondary = sealedHeart || pulse.IsSecondary(heart);
        float t = Time.unscaledTime;

        float scale = secondary ? 0.86f : 1f;
        if (heart == PulseHeart.Human && t < awakenPopUntil && !UIFractureDirector.ReducedMotion)
            scale *= 1f + 0.35f * Mathf.Clamp01((awakenPopUntil - t) / 1.2f);
        v.root.localScale = new Vector3(scale, scale, 1f);
        v.group.alpha = sealedHeart ? 0.45f : (secondary ? 0.75f : 1f);

        v.title.text = !humanAwake ? "Nabız" : (heart == PulseHeart.Demon ? "İblis Nabzı" : "İnsan Nabzı");
        Color formTone = heart == PulseHeart.Demon ? TempoUITheme.BloodBright : TempoUITheme.Ivory;
        v.frame.color = sealedHeart ? TempoUITheme.WithAlpha(TempoUITheme.Crimson, 0.8f) : TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.62f);
        v.title.color = sealedHeart ? TempoUITheme.Crimson : TempoUITheme.Ivory;
        v.lockIcon.gameObject.SetActive(sealedHeart);

        IReadOnlyList<PulseTokenId> steps = pulse.GetSteps(heart);
        int n = Mathf.Min(steps.Count, MaxRingSlots);
        if (n != v.shownCount)
        {
            v.shownCount = n;
            for (int i = 0; i < MaxRingSlots; i++)
            {
                v.rt[i].gameObject.SetActive(i < n);
                if (i < n)
                {
                    float ang = (90f - i * 360f / n) * Mathf.Deg2Rad;
                    v.rt[i].anchoredPosition = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * RingRadius;
                }
                v.known[i] = false;
            }
        }

        int head = pulse.GetHead(heart);
        for (int i = 0; i < n; i++)
        {
            PulseTokenId token = steps[i];
            if (!v.known[i] || v.token[i] != token)
            {
                v.token[i] = token;
                v.known[i] = true;
                Sprite s = UIIconCatalog.Get(UIIconIds.Pulse(token));
                v.icon[i].sprite = s;
                v.icon[i].enabled = s != null;
                v.glyph[i].text = s != null ? string.Empty : PulseTokens.Glyph(token);
                v.glow[i].color = TempoUITheme.WithAlpha(token == PulseTokenId.Es ? formTone : PulseTokens.GetColor(token), 0.8f);
            }

            bool resting = !sealedHeart && token != PulseTokenId.Es && pulse.GetRest(heart, i) > 0;
            bool isNext = i == head && !sealedHeart;
            bool flashing = i == v.flashIndex && t < v.flashUntil;
            float slotScale = isNext ? 1.24f : 1f;
            Color tint = token == PulseTokenId.Es ? TempoUITheme.TextDim : PulseTokens.GetColor(token);
            float alpha = isNext ? 1f : 0.88f; // UI-03E: siradaki olmayan jetonlar da okunur; sira olcek ve halkayla ayrilir
            if (resting)
            {
                // Dinlenen yuva: soluk ve gri; sirasi gelse de ates etmeyecek.
                tint = Color.Lerp(tint, TempoUITheme.Disabled, 0.7f);
                alpha = isNext ? 0.6f : 0.4f;
                if (isNext) slotScale = 1.12f;
            }
            if (flashing && !UIFractureDirector.ReducedMotion)
            {
                float k = (v.flashUntil - t) / FlashSeconds;
                slotScale = 1f + 0.5f * k;
                if (!resting) tint = Color.Lerp(tint, Color.white, k);
                alpha = Mathf.Max(alpha, resting ? 0.5f : 1f);
            }
            v.rt[i].localScale = new Vector3(slotScale, slotScale, 1f);
            v.glyph[i].color = TempoUITheme.WithAlpha(tint, alpha);
            v.icon[i].color = TempoUITheme.WithAlpha(Color.white, alpha);
            v.bg[i].color = TempoUITheme.WithAlpha(TempoUITheme.Obsidian, (isNext || flashing) && !resting ? 1f : 0.92f);
            v.glow[i].enabled = (isNext || flashing) && !resting;
        }
    }

    private void UpdatePatterns()
    {
        // Yalniz kilidi acik kaliplarin ilerlemesi; en ilerlemis uc kalip ayri yuvada.
        IReadOnlyList<ComboPattern> patterns = tracker.ActivePatterns;
        ComboPatternMatcher m = tracker.Matcher;
        float now = Time.time;
        ComboPattern completing = m.MatchAttack(now, patterns);
        bool restOpen = tracker.IsRestWindowOpen;
        float t = Time.unscaledTime;

        int used = 0;
        int visibleCards = 0, leadProgress = 0;
        ComboPattern lead = null;
        for (int line = 0; line < PatternSlotCount; line++)
        {
            PatternCard c = cards[line];
            int best = -1, bestProgress = -1;
            for (int i = 0; i < patterns.Count && i < 31; i++)
            {
                if ((used & (1 << i)) != 0) continue;
                ComboPattern p = patterns[i];
                if (p == null || p.notes == null || p.notes.Length == 0) continue;
                int prog = m.GetProgress(p, now);
                if (prog > bestProgress) { bestProgress = prog; best = i; }
            }

            if (best < 0)
            {
                if (c.root.gameObject.activeSelf) c.root.gameObject.SetActive(false);
                c.shown = null;
                continue;
            }
            if (line == 0) { lead = patterns[best]; leadProgress = bestProgress; }
            visibleCards++;
            if (!c.root.gameObject.activeSelf) c.root.gameObject.SetActive(true);
            used |= 1 << best;
            ComboPattern pat = patterns[best];
            int state = pat == completing ? 2 : (bestProgress > 0 ? 1 : 0);
            if (c.shown != pat || c.shownProgress != bestProgress || c.shownState != state)
            {
                c.shown = pat;
                c.shownProgress = bestProgress;
                c.shownState = state;
                FillCard(c, pat, bestProgress, state);
            }

            // Es penceresi acik ve siradaki nota Es ise sus isareti nabiz atar.
            int nextIdx = Mathf.Clamp(bestProgress, 0, pat.notes.Length - 1);
            bool restCue = restOpen && pat.notes[nextIdx] == ComboNote.Es && nextIdx < MaxNotes;
            if (restCue)
            {
                float k = UIFractureDirector.ReducedMotion ? 1f : 0.5f + 0.5f * Mathf.Sin(t * 9f);
                c.icon[nextIdx].color = Color.Lerp(TempoUITheme.Cyan, TempoUITheme.Ivory, k);
            }

            bool accent = t < c.accentUntil;
            c.accent.gameObject.SetActive(accent);
            if (accent)
            {
                float k = Mathf.Clamp01((c.accentUntil - t) / AccentSeconds);
                c.accent.alpha = Mathf.Min(1f, k * 2.5f);
                c.frame.SetStateLayers(0f, 0f, UIFractureDirector.ReducedMotion ? 0.6f : k, 0f, TempoUITheme.GoldBright, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.38f * k));
            }
            else if (state == 2)
                c.frame.SetStateLayers(0f, 0f, 0.5f, 0f, TempoUITheme.Cyan, TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.28f));
            else
                // Parlama yalniz tamamlanan kalibin ve Vurgu'nun isareti; bekleyen kartin cercevesi sakin metaldir.
                c.frame.SetStateLayers(0f, 0f, 0f, state == 0 ? 0.35f : 0f, state == 1 ? CardLive : CardRest, Color.clear);
        }
        olcuRoot.gameObject.SetActive(visibleCards > 0);
        LayoutCards(visibleCards);
        lesson.Feed(lead, leadProgress);
    }

    private void FillCard(PatternCard c, ComboPattern pat, int progress, int state)
    {
        c.name.text = pat.displayName;
        c.name.color = state == 0 ? TempoUITheme.TextMuted : TempoUITheme.Ivory;
        int n = Mathf.Min(pat.notes.Length, MaxNotes);
        float step = Mathf.Min(40f, (CardW - 24f) / Mathf.Max(1, n));
        float x0 = (CardW - step * n) * 0.5f;
        int next = Mathf.Clamp(progress, 0, n - 1);
        for (int i = 0; i < MaxNotes; i++)
        {
            bool on = i < n;
            c.slot[i].gameObject.SetActive(on);
            if (!on) continue;
            ComboNote note = pat.notes[i];
            TempoCanvasFactory.Place(c.slot[i], x0 + i * step + (step - 34f) * 0.5f, 34f, 34f, 34f);
            c.icon[i].sprite = UIIconCatalog.Action(note);
            bool done = i < progress;
            bool isNext = i == next && state != 2 && progress < pat.notes.Length;
            c.icon[i].color = done ? TempoUITheme.GoldBright : isNext ? TempoUITheme.Cyan : TempoUITheme.WithAlpha(TempoUITheme.Ivory, 0.55f);
            c.slotFrame[i].color = isNext ? TempoUITheme.Cyan : done ? TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.8f) : TempoUITheme.WithAlpha(TempoUITheme.Steel, 0.6f);
            c.tick[i].enabled = done || state == 2;
        }
        ComboNote label = pat.notes[next];
        c.noteLabel.text = state == 2 ? "Tamam" : progress >= pat.notes.Length ? "" : (label == ComboNote.Es ? "Sırada: Es (dinlen)" : "Sırada: " + UIIconIds.ActionLabel(label));
        c.noteLabel.color = state == 2 ? TempoUITheme.Cyan : TempoUITheme.TextMuted;
    }

    private void LayoutCards(int visible)
    {
        // Saga dayali (yetenek yuvasinin solu); 5:4'te de Nabiz halkalarina degmez.
        float total = visible * CardW + Mathf.Max(0, visible - 1) * CardGap;
        olcuRoot.sizeDelta = new Vector2(Mathf.Max(total, 1f), CardH + 40f);
        int k = 0;
        for (int i = 0; i < PatternSlotCount; i++)
        {
            if (!cards[i].root.gameObject.activeSelf) continue;
            cards[i].root.anchoredPosition = new Vector2(k * (CardW + CardGap), 0f);
            k++;
        }
    }

    /// <summary>Kitin yetenek ikonu (beyaz + alfa); yoksa null.</summary>
    public static Sprite WeaponAbilityIcon(string kitId) => string.IsNullOrEmpty(kitId) ? null : Resources.Load<Sprite>("UI/WeaponAbilities/" + kitId);

    /// <summary>Kabul: yetenek yuvasinin gercek hali (ad, saat ve ikon dikdortgenleri ekran pikselinde).</summary>
    public static bool ProbeAbility(out string kitId, out string spriteName, out Rect socket, out Rect name, out Rect time, out Rect icon)
    {
        kitId = spriteName = null; socket = name = time = icon = default;
        if (instance == null || instance.abilityRoot == null || !instance.abilityRoot.gameObject.activeInHierarchy) return false;
        kitId = instance.abilityKit;
        spriteName = instance.abilityIcon.sprite != null ? instance.abilityIcon.sprite.name : null;
        socket = ScreenRect((RectTransform)instance.abilityRoot.Find("Socket"));
        name = ScreenRect(instance.abilityName.rectTransform);
        time = ScreenRect(instance.abilityTime.rectTransform);
        icon = ScreenRect(instance.abilityIcon.rectTransform);
        return true;
    }

    private static Rect ScreenRect(RectTransform rt)
    {
        var c = new Vector3[4];
        rt.GetWorldCorners(c);
        Vector2 min = c[0], max = c[0];
        for (int i = 1; i < 4; i++) { min = Vector2.Min(min, c[i]); max = Vector2.Max(max, c[i]); }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private void UpdateAbility()
    {
        bool on = kit != null && kit.AbilityUnlocked;
        if (abilityRoot.gameObject.activeSelf != on) abilityRoot.gameObject.SetActive(on);
        if (!on) return;
        abilityName.text = string.IsNullOrEmpty(kit.AbilityName) ? TempoKeybinds.ExtraLabel(TempoKeybinds.ExtraKey.Ability) : kit.AbilityName;
        if (abilityKit != kit.ActiveKitId)
        {
            // P32: yetenek ikonu kit kimligiyle gelir; iki ebeveyn silahinin Alinan/Verilen hali ayni kiti paylasir.
            abilityKit = kit.ActiveKitId;
            Sprite glyph = WeaponAbilityIcon(abilityKit);
            abilityIcon.sprite = glyph != null ? glyph : UIGlyphs.Get(UIGlyphs.Kind.Strike);
        }
        abilityKey.text = TempoKeybinds.KeyName(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Ability));
        float left = kit.AbilityRemaining;
        float total = Mathf.Max(0.01f, kit.AbilityCooldownTotal);
        bool cooling = left > 0.01f;
        abilityShade.fillAmount = cooling ? Mathf.Clamp01(left / total) : 0f;
        abilityIcon.color = cooling ? TempoUITheme.WithAlpha(TempoUITheme.VioletSoft, 0.55f) : TempoUITheme.Ivory;
        abilityTime.text = cooling ? (left >= 10f ? $"{Mathf.CeilToInt(left)} sn" : $"{left:0.0} sn") : "Hazır";
        abilityTime.color = cooling ? TempoUITheme.TextMuted : TempoUITheme.GoldBright;
        abilityClock.enabled = cooling;
    }

    private void UpdateMessages()
    {
        messages.Tick(Time.unscaledTime);
        bool has = messages.HasCurrent;
        HudMessageQueue.Message m = messages.Current;
        bool top = has && m.kind != HudMessageKind.Tutorial;
        bool tut = has && m.kind == HudMessageKind.Tutorial;
        if (laneTop.gameObject.activeSelf != top) laneTop.gameObject.SetActive(top);
        if (laneTutorial.gameObject.activeSelf != tut) laneTutorial.gameObject.SetActive(tut);
        if (top)
        {
            laneTopText.text = m.text;
            bool warn = m.kind == HudMessageKind.Warning;
            laneTopIcon.sprite = UIGlyphs.Get(warn ? UIGlyphs.Kind.Warning : UIGlyphs.Kind.Diamond);
            laneTopIcon.color = warn ? TempoUITheme.BloodBright : TempoUITheme.GoldBright;
            laneTopFrame.SetStateLayers(0f, 0f, 0f, 0f, warn ? TempoUITheme.Crimson : TempoUITheme.Gold);
        }
        else if (tut)
            laneTutorialText.text = m.text;
    }

    // ================================================================ kurulum
    private void BuildUi()
    {
        var canvas = TempoCanvasFactory.Create("Canvas", UILayers.Hud, transform);
        widget = new GameObject("Widget", typeof(RectTransform));
        var wrt = (RectTransform)widget.transform;
        wrt.SetParent(canvas.transform, false);
        TempoCanvasFactory.Stretch(wrt);

        BuildRings(wrt);
        BuildOlcu(wrt);
        BuildAbility(wrt);
        BuildLanes(wrt);
        lesson = OlcuKarti.Create(wrt);
    }

    private void BuildRings(RectTransform parent)
    {
        // Tempo kilicinin sagi (sol HUD ~440 birim); Iblis solda, Insan Kalbi uyaninca yaninda.
        var group = TempoCanvasFactory.Rect("Nabiz", parent);
        group.anchorMin = group.anchorMax = new Vector2(0f, 0f);
        group.pivot = new Vector2(0f, 0f);
        group.sizeDelta = new Vector2(290f, 170f);
        group.anchoredPosition = new Vector2(452f, 22f);
        rings[(int)PulseHeart.Human] = BuildRing(group, "HumanRing", new Vector2(72f, 72f));
        rings[(int)PulseHeart.Demon] = BuildRing(group, "DemonRing", new Vector2(218f, 72f));
        rings[(int)PulseHeart.Human].root.gameObject.SetActive(false);

        crossText = TempoCanvasFactory.Text(group, "", TempoUITheme.FontRole.Title, 15f, TempoUITheme.VioletSoft, TextAlignmentOptions.Center, "CrossCue");
        crossText.textWrappingMode = TextWrappingModes.NoWrap;
        crossText.rectTransform.anchorMin = crossText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        crossText.rectTransform.pivot = new Vector2(0.5f, 0f);
        crossText.rectTransform.sizeDelta = new Vector2(340f, 22f);
        crossText.rectTransform.anchoredPosition = new Vector2(0f, 6f);
        crossText.gameObject.SetActive(false);
    }

    private RingView BuildRing(RectTransform parent, string name, Vector2 center)
    {
        var v = new RingView();
        v.root = TempoCanvasFactory.Rect(name, parent);
        v.root.anchorMin = v.root.anchorMax = new Vector2(0f, 0f);
        v.root.pivot = new Vector2(0.5f, 0.5f);
        v.root.sizeDelta = new Vector2(140f, 140f);
        v.root.anchoredPosition = center;
        v.group = v.root.gameObject.AddComponent<CanvasGroup>();
        v.group.blocksRaycasts = false;

        var disc = TempoCanvasFactory.Image(v.root, "Disc", UIGlyphs.Get(UIGlyphs.Kind.Disc), TempoUITheme.WithAlpha(TempoUITheme.Obsidian, 0.82f));
        TempoCanvasFactory.Anchor(disc.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(128f, 128f));
        v.frame = TempoCanvasFactory.Image(v.root, "Frame", UIGlyphs.Get(UIGlyphs.Kind.Ring), TempoUITheme.Gold);
        TempoCanvasFactory.Anchor(v.frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));
        var inner = TempoCanvasFactory.Image(v.root, "Inner", UIGlyphs.Get(UIGlyphs.Kind.Ring), TempoUITheme.WithAlpha(TempoUITheme.Steel, 0.45f));
        TempoCanvasFactory.Anchor(inner.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));

        v.title = TempoCanvasFactory.Text(v.root, "", TempoUITheme.FontRole.Title, 16f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Title");
        v.title.textWrappingMode = TextWrappingModes.NoWrap;
        TempoCanvasFactory.Anchor(v.title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 14f), new Vector2(150f, 22f));

        for (int i = 0; i < MaxRingSlots; i++)
        {
            var slot = TempoCanvasFactory.Rect("Slot" + i, v.root);
            slot.anchorMin = slot.anchorMax = new Vector2(0.5f, 0.5f);
            slot.sizeDelta = new Vector2(34f, 34f);
            v.rt[i] = slot;
            v.glow[i] = TempoCanvasFactory.Image(slot, "Glow", UIGlyphs.Get(UIGlyphs.Kind.Ring), Color.white);
            TempoCanvasFactory.Anchor(v.glow[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
            v.glow[i].enabled = false;
            v.bg[i] = TempoCanvasFactory.Image(slot, "Bg", UIGlyphs.Get(UIGlyphs.Kind.Disc), TempoUITheme.Obsidian);
            TempoCanvasFactory.Stretch(v.bg[i].rectTransform);
            v.icon[i] = TempoCanvasFactory.Image(slot, "Icon", null, Color.white);
            TempoCanvasFactory.Anchor(v.icon[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(33f, 33f));
            v.icon[i].preserveAspect = true;
            v.icon[i].enabled = false;
            v.glyph[i] = TempoCanvasFactory.Text(slot, "", TempoUITheme.FontRole.Title, 15f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Glyph");
            TempoCanvasFactory.Stretch(v.glyph[i].rectTransform);
            slot.gameObject.SetActive(false);
        }

        v.lockIcon = TempoCanvasFactory.Image(v.root, "Lock", UIGlyphs.Get(UIGlyphs.Kind.Lock), TempoUITheme.Crimson);
        TempoCanvasFactory.Anchor(v.lockIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
        v.lockIcon.gameObject.SetActive(false);
        return v;
    }

    private void BuildOlcu(RectTransform parent)
    {
        olcuRoot = TempoCanvasFactory.Rect("Olcu", parent);
        olcuRoot.anchorMin = olcuRoot.anchorMax = new Vector2(1f, 0f);
        olcuRoot.pivot = new Vector2(1f, 0f);
        olcuRoot.anchoredPosition = new Vector2(-AbilityReserve, 22f);

        olcuTitle = TempoCanvasFactory.Text(olcuRoot, "Ölçü", TempoUITheme.FontRole.Title, 22f, TempoUITheme.GoldBright, TextAlignmentOptions.Center, "Title");
        olcuTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
        olcuTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
        olcuTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
        olcuTitle.rectTransform.sizeDelta = new Vector2(0f, 28f);
        olcuTitle.rectTransform.anchoredPosition = Vector2.zero;
        for (int s = 0; s < 2; s++)
        {
            var line = TempoCanvasFactory.Image(olcuRoot, "TitleRule", TempoCanvasFactory.WhiteSprite, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.5f));
            line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(s == 0 ? 0f : 1f, 1f);
            line.rectTransform.pivot = new Vector2(s == 0 ? 0f : 1f, 0.5f);
            line.rectTransform.sizeDelta = new Vector2(0f, 1.5f);
            line.rectTransform.anchoredPosition = new Vector2(0f, -14f);
            var fit = line.gameObject.AddComponent<RuleFit>();
            fit.left = s == 0;
        }

        var row = TempoCanvasFactory.Rect("Cards", olcuRoot);
        row.anchorMin = row.anchorMax = new Vector2(0f, 0f);
        row.pivot = new Vector2(0f, 0f);
        row.sizeDelta = new Vector2(1f, CardH);
        row.anchoredPosition = Vector2.zero;
        for (int i = 0; i < PatternSlotCount; i++) cards[i] = BuildCard(row, i);
    }

    private PatternCard BuildCard(RectTransform parent, int index)
    {
        var c = new PatternCard();
        c.frame = TempoFrame.Create(parent, "Pattern" + index, FrameStyle.Compact, FrameTone.Default, false);
        c.root = (RectTransform)c.frame.transform;
        c.root.anchorMin = c.root.anchorMax = new Vector2(0f, 0f);
        c.root.pivot = new Vector2(0f, 0f);
        c.root.sizeDelta = new Vector2(CardW, CardH);

        c.name = TempoCanvasFactory.Text(c.root, "", TempoUITheme.FontRole.Title, 15f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Name");
        c.name.textWrappingMode = TextWrappingModes.NoWrap;
        c.name.overflowMode = TextOverflowModes.Ellipsis;
        TempoCanvasFactory.Place(c.name.rectTransform, 10f, 8f, CardW - 20f, 22f);
        for (int i = 0; i < MaxNotes; i++)
        {
            var slot = TempoCanvasFactory.Rect("Note" + i, c.root);
            c.slot[i] = slot;
            c.slotFrame[i] = TempoCanvasFactory.Image(slot, "Frame", TempoUITheme.RoundedFrame, TempoUITheme.Steel);
            c.slotFrame[i].type = Image.Type.Sliced;
            TempoCanvasFactory.Stretch(c.slotFrame[i].rectTransform);
            c.icon[i] = TempoCanvasFactory.Image(slot, "Icon", null, Color.white);
            TempoCanvasFactory.Anchor(c.icon[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
            c.icon[i].preserveAspect = true;
            c.tick[i] = TempoCanvasFactory.Image(slot, "Tick", UIGlyphs.Get(UIGlyphs.Kind.Check), TempoUITheme.GoldBright);
            TempoCanvasFactory.Anchor(c.tick[i].rectTransform, new Vector2(1f, 1f), new Vector2(-2f, -2f), new Vector2(14f, 14f));
            c.tick[i].enabled = false;
            slot.gameObject.SetActive(false);
        }
        c.noteLabel = TempoCanvasFactory.Text(c.root, "", TempoUITheme.FontRole.Text, 14f, TempoUITheme.TextMuted, TextAlignmentOptions.Center, "Next");
        c.noteLabel.textWrappingMode = TextWrappingModes.NoWrap;
        TempoCanvasFactory.Place(c.noteLabel.rectTransform, 6f, 74f, CardW - 12f, 20f);

        c.accent = TempoCanvasFactory.Text(c.root, "◆ VURGU ◆", TempoUITheme.FontRole.Title, 16f, TempoUITheme.GoldBright, TextAlignmentOptions.Center, "Accent");
        c.accent.characterSpacing = 4f;
        TempoCanvasFactory.Anchor(c.accent.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 16f), new Vector2(CardW, 22f));
        Sprite vurgu = UIIconCatalog.Get(UIIconIds.Accent); // P7 Vurgu: varsa yazinin solunda
        if (vurgu != null)
        {
            var vi = TempoCanvasFactory.Image(c.accent.rectTransform, "VurguIcon", vurgu, Color.white);
            vi.preserveAspect = true;
            vi.raycastTarget = false;
            TempoCanvasFactory.Anchor(vi.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-74f, 0f), new Vector2(24f, 24f));
        }
        c.accent.gameObject.SetActive(false);
        c.root.gameObject.SetActive(false);
        return c;
    }

    private void BuildAbility(RectTransform parent)
    {
        abilityRoot = TempoCanvasFactory.Rect("Ability", parent);
        abilityRoot.anchorMin = abilityRoot.anchorMax = new Vector2(1f, 0f);
        abilityRoot.pivot = new Vector2(1f, 0f);
        abilityRoot.sizeDelta = new Vector2(AbilityReserve - 24f, 168f);
        abilityRoot.anchoredPosition = new Vector2(-24f, 22f);

        abilityName = TempoCanvasFactory.Text(abilityRoot, "", TempoUITheme.FontRole.Title, 17f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Name");
        abilityName.textWrappingMode = TextWrappingModes.NoWrap;
        abilityName.overflowMode = TextOverflowModes.Ellipsis;
        TempoCanvasFactory.Place(abilityName.rectTransform, 0f, 0f, AbilityReserve - 24f, 24f);

        // Elmas yuva: dondurulmus cerceve, ikon dik.
        var diamond = TempoFrame.Create(abilityRoot, "Socket", FrameStyle.Compact, FrameTone.Karma, false);
        var drt = (RectTransform)diamond.transform;
        TempoCanvasFactory.Place(drt, 22f, 46f, 74f, 74f);
        drt.pivot = new Vector2(0.5f, 0.5f); // kosesinden donunce cerceve ada biniyor, simge disinda kaliyordu
        drt.anchoredPosition = new Vector2(59f, -83f);
        drt.localEulerAngles = new Vector3(0f, 0f, 45f);
        abilityIcon = TempoCanvasFactory.Image(abilityRoot, "Icon", UIGlyphs.Get(UIGlyphs.Kind.Strike), TempoUITheme.Ivory);
        TempoCanvasFactory.Place(abilityIcon.rectTransform, 37f, 61f, 44f, 44f);
        abilityShade = TempoCanvasFactory.Image(abilityRoot, "Cooldown", UIGlyphs.Get(UIGlyphs.Kind.Disc), TempoUITheme.WithAlpha(TempoUITheme.Black, 0.62f));
        TempoCanvasFactory.Place(abilityShade.rectTransform, 25f, 49f, 68f, 68f);
        abilityShade.type = Image.Type.Filled;
        abilityShade.fillMethod = Image.FillMethod.Radial360;
        abilityShade.fillOrigin = (int)Image.Origin360.Top;
        abilityShade.fillClockwise = false;

        var cap = TempoCanvasFactory.Image(abilityRoot, "KeyCap", TempoUITheme.RoundedFrame, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.85f));
        cap.type = Image.Type.Sliced;
        TempoCanvasFactory.Place(cap.rectTransform, 118f, 68f, 36f, 30f);
        abilityKey = TempoCanvasFactory.Text(cap.rectTransform, "", TempoUITheme.FontRole.Text, 15f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Key");
        TempoCanvasFactory.Stretch(abilityKey.rectTransform);

        abilityClock = TempoCanvasFactory.Image(abilityRoot, "Clock", UIGlyphs.Get(UIGlyphs.Kind.Hourglass), TempoUITheme.TextMuted);
        TempoCanvasFactory.Place(abilityClock.rectTransform, 50f, 140f, 16f, 16f);
        abilityTime = TempoCanvasFactory.Text(abilityRoot, "", TempoUITheme.FontRole.Text, 15f, TempoUITheme.TextMuted, TextAlignmentOptions.Left, "Time");
        TempoCanvasFactory.Place(abilityTime.rectTransform, 70f, 138f, 90f, 20f);
        abilityRoot.gameObject.SetActive(false);
    }

    private void BuildLanes(RectTransform parent)
    {
        laneTopFrame = TempoFrame.Create(parent, "MessageLane", FrameStyle.Compact, FrameTone.Default, true);
        laneTop = (RectTransform)laneTopFrame.transform;
        laneTop.anchorMin = laneTop.anchorMax = new Vector2(0.5f, 1f);
        laneTop.pivot = new Vector2(0.5f, 1f);
        laneTop.sizeDelta = new Vector2(480f, 52f);
        laneTop.anchoredPosition = new Vector2(0f, -28f);
        laneTopIcon = TempoCanvasFactory.Image(laneTop, "Icon", UIGlyphs.Get(UIGlyphs.Kind.Diamond), TempoUITheme.GoldBright);
        TempoCanvasFactory.Place(laneTopIcon.rectTransform, 18f, 14f, 24f, 24f);
        laneTopText = TempoCanvasFactory.Text(laneTop, "", TempoUITheme.FontRole.Title, 21f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Text");
        laneTopText.textWrappingMode = TextWrappingModes.NoWrap;
        TempoCanvasFactory.Place(laneTopText.rectTransform, 48f, 12f, 480f - 96f, 28f);
        laneTop.gameObject.SetActive(false);

        var tutFrame = TempoFrame.Create(parent, "TutorialLane", FrameStyle.Sub, FrameTone.Default, false);
        laneTutorial = (RectTransform)tutFrame.transform;
        laneTutorial.anchorMin = laneTutorial.anchorMax = new Vector2(1f, 1f);
        laneTutorial.pivot = new Vector2(1f, 1f);
        laneTutorial.sizeDelta = new Vector2(420f, 96f);
        laneTutorial.anchoredPosition = new Vector2(-24f, -24f);
        var info = TempoCanvasFactory.Image(laneTutorial, "Icon", UIGlyphs.Get(UIGlyphs.Kind.Info), TempoUITheme.GoldBright);
        TempoCanvasFactory.Place(info.rectTransform, 16f, 14f, 26f, 26f);
        laneTutorialTitle = TempoCanvasFactory.Text(laneTutorial, "Öğretici", TempoUITheme.FontRole.Title, 18f, TempoUITheme.GoldBright, TextAlignmentOptions.Left, "Title");
        TempoCanvasFactory.Place(laneTutorialTitle.rectTransform, 52f, 14f, 340f, 26f);
        laneTutorialText = TempoCanvasFactory.Text(laneTutorial, "", TempoUITheme.FontRole.Text, 16f, TempoUITheme.Ivory, TextAlignmentOptions.TopLeft, "Text");
        laneTutorialText.textWrappingMode = TextWrappingModes.Normal;
        TempoCanvasFactory.Place(laneTutorialText.rectTransform, 52f, 42f, 352f, 46f);
        laneTutorial.gameObject.SetActive(false);
    }

    /// <summary>"Olcu" basliginin iki yanindaki cizgi: baslik genisligine gore uzar.</summary>
    private sealed class RuleFit : MonoBehaviour
    {
        public bool left;
        private void LateUpdate()
        {
            var rt = (RectTransform)transform;
            var parent = (RectTransform)rt.parent;
            float w = Mathf.Max(0f, parent.rect.width * 0.5f - 48f);
            if (Mathf.Abs(rt.sizeDelta.x - w) > 0.5f) rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
        }
    }
}
