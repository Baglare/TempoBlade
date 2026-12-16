using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kilic bicimli tempo sayaci (Claude Design "Meter" bileseninin uGUI karsiligi).
/// Kabzadaki madalyon kademe rakamini, bicak tempo dolumunu, alt serit cani gosterir.
/// Boynuz, kanat, simsek ve kizil damarlar kademeye ve forma gore acilir.
/// Hiyerarsiyi calisma aninda kendisi kurar; sprite katmanlari Resources/UI/TempoMeter altindadir
/// (Docs/art/tools/gen_tempo_meter_sprites.py ile yeniden uretilebilir).
/// Kademe esikleri TempoManager'dan gelir; bu bilesen esik tanimlamaz.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class TempoBladeMeterUI : MonoBehaviour
{
    private const float DesignWidth = 680f;
    private const float DesignHeight = 220f;
    private const float FillX = 212f, FillY = 86f, FillW = 410f, FillH = 42f;
    private const string ResourceFolder = "UI/TempoMeter/";

    [Header("Form")]
    [SerializeField] private TempoBladeForm form = TempoBladeForm.None;
    [Tooltip("Acikken form HeroFormState'ten (kalici kayit) okunur; kapaliyken Inspector degeri kullanilir.")]
    [SerializeField] private bool followHeroForm = true;

    [Header("Boyut")]
    [Tooltip("1 = 680x220 px tasarim boyutu")]
    [SerializeField] private float meterScale = 0.6f;

    [Header("Can seridi")]
    [SerializeField] private Color healthColor = new Color32(0x4A, 0xDE, 0x80, 0xFF);

    [Header("Akis")]
    [Tooltip("Dolumun hedef degere yaklasma hizi (saniyede)")]
    [SerializeField] private float fillLerpSpeed = 8f;
    [SerializeField] private bool pulseAtTier3 = true;

    private static readonly Color Purple = Hex(0x8B5CF6);
    private static readonly Color Cyan = Hex(0x22D3EE);
    private static readonly Color Crimson = Hex(0xEF4444);
    private static readonly Color Steel = Hex(0x5A5A5A);
    private static readonly Color Silver = Hex(0xC9CED6);
    private static readonly Color Gold = Hex(0xB8963E);
    private static readonly Color Dim = Hex(0x3A3A3A);
    private static readonly Color BoltPurple = Hex(0x6D5DF6);

    private RectTransform content;
    private Image fillGlow, fill, runes, health, veins, bolt, wing, horn, stump, medalGlow, medalFill, medalRing, guard;
    private RectTransform fillMask;
    private TextMeshProUGUI digit, digitShadowA, digitShadowB;
    private Sprite fillWhite, fillDemonT2, fillDemonT3, fillHumanT3;

    // ── Alacak (bosluk parca) ve savunma butcesi centikleri ──
    private const int BudgetNotchCount = 12;
    private const float NotchW = 30f, NotchH = 5f, NotchY = 70f;
    private const float FlashSeconds = 0.5f;
    private RectTransform alacakRoot, alacakFlashRt;
    private Image alacakFrame, alacakTint, alacakFlash;
    private readonly Image[] notches = new Image[BudgetNotchCount];
    private Color alacakColor = Cyan;
    private float targetAlacak01, shownAlacak01, lastAlacakTarget;
    private float lastTempoRise = -99f, flashUntil = -99f, flashX, flashW;
    private float shownBudget01 = 1f, appliedBudget01 = -1f;
    private PerkResourceStrip perkStrip;

    private TempoManager tempoManager;
    private PlayerCombat player;
    private float targetTempo01;
    private float shownTempo01;
    private float targetHealth01 = 1f;
    private TempoManager.TempoTier tier = TempoManager.TempoTier.T0;
    private float glowBaseAlpha;
    private bool built;

    public TempoBladeForm Form => form;

    public void SetForm(TempoBladeForm newForm)
    {
        form = newForm;
        if (built) ApplyVisuals();
    }

    // ── UI-02 genisleme noktalari (mevcut gorunus ve davranis degismez) ──
    private readonly System.Collections.Generic.List<ITempoMeterLayer> extraLayers = new System.Collections.Generic.List<ITempoMeterLayer>();
    private bool legacyLayersVisible = true;
    private bool healthStripVisible = true;

    /// <summary>Hasar/iyilesme parlamasi ayri Can gostergesine de iletilir (UI-02: Can kilictan ayri bilesene tasindi).</summary>
    public System.Action<Color, float, float> HealthFlashForward;

    /// <summary>Kilicin alt seridindeki eski Can dolumu. Ayri Can gostergesi (HeartHealthView) kurulunca gizlenir; sprite silinmez.</summary>
    public void SetHealthStripVisible(bool visible)
    {
        healthStripVisible = visible;
        if (health != null) health.enabled = visible;
    }

    /// <summary>Tempo sayacinin olcegi (1 = 680x220). Can-Tempo olcek alternatifleri icin; perk seridi birlikte tasinir.</summary>
    public void SetMeterScale(float scale)
    {
        meterScale = Mathf.Clamp(scale, 0.3f, 1.2f);
        if (!built) return;
        var root = (RectTransform)transform;
        root.sizeDelta = new Vector2(DesignWidth * meterScale, DesignHeight * meterScale);
        content.localScale = new Vector3(meterScale, meterScale, 1f);
        if (perkStrip != null) ((RectTransform)perkStrip.transform).anchoredPosition = new Vector2(0f, -(DesignHeight * meterScale + 4f));
    }

    public float MeterScale => meterScale;

    /// <summary>Galeri/yakalama: Awake calismadan (editor) hiyerarsiyi kurar. Oyunda Awake zaten kurar.</summary>
    public void EnsureBuilt() => Build();

    /// <summary>Galeri: kalici formu (kayit) okumasin; form elle verilir. Start'tan once cagrilmali.</summary>
    public bool FollowHeroForm { get => followHeroForm; set => followHeroForm = value; }

    /// <summary>
    /// Galeri onizlemesi: TempoManager yokken gosterilecek doluluk ve kademe. Oyunda (TempoManager varken) etkisizdir;
    /// esik tanimlamaz, yalniz verilen kademeyi cizer.
    /// </summary>
    public void PreviewState(float tempo01, TempoManager.TempoTier previewTier, float health01 = 1f,
        float overflow01 = 0f, bool tier4 = false, float alacak01 = 0f, float budget01 = 1f, bool instant = true)
    {
        if (tempoManager != null) return;
        if (!built) Build();
        previewActive = true;
        tier = previewTier;
        previewOverflow01 = Mathf.Clamp01(overflow01);
        previewEffectiveTier = tier4 && previewTier == TempoManager.TempoTier.T3 ? 4 : (int)previewTier;
        previewAlacak01 = Mathf.Clamp01(alacak01);
        previewBudget01 = Mathf.Clamp01(budget01);
        targetTempo01 = Mathf.Clamp01(tempo01);
        targetHealth01 = Mathf.Clamp01(health01);
        ApplyVisuals();
        if (!instant) return;
        shownTempo01 = targetTempo01;
        health.fillAmount = targetHealth01;
        shownAlacak01 = lastAlacakTarget = previewAlacak01;
        shownBudget01 = previewBudget01;
        appliedBudget01 = -1f;
        shownOverflow01 = previewOverflow01;
        ApplyFill(shownTempo01);
        UpdateAlacakAndBudget(0f);
        UpdateOverflow(0f);
        TickExtraLayers(true);
    }

    // Galeri onizlemesi (TempoManager yokken); oyunda kullanilmaz.
    private bool previewActive;
    private float previewOverflow01, previewAlacak01, previewBudget01 = 1f;
    private int previewEffectiveTier;

    /// <summary>Astra P19 katmani ekler (bkz. ITempoMeterLayer). Ayni katman iki kez eklenmez.</summary>
    public void RegisterLayer(ITempoMeterLayer layer)
    {
        if (layer == null || extraLayers.Contains(layer)) return;
        if (!built) Build();
        extraLayers.Add(layer);
        extraLayers.Sort((a, b) => a.Order.CompareTo(b.Order));
        layer.Attach(content);
    }

    public void UnregisterLayer(ITempoMeterLayer layer)
    {
        if (layer != null && extraLayers.Remove(layer)) layer.Detach();
    }

    /// <summary>
    /// Mevcut 17 sprite katmani gorunur mu. Yalniz kullanici yeni Tempo HUD tasarimini onayladiktan sonra kapatilir;
    /// varsayilan acik ve varliklar silinmez.
    /// </summary>
    public bool LegacyLayersVisible
    {
        get => legacyLayersVisible;
        set
        {
            legacyLayersVisible = value;
            if (content == null) return;
            foreach (Transform child in content)
            {
                if (perkStrip != null && child == perkStrip.transform) continue;
                if (child.name.StartsWith("Ext:")) continue;
                // Alacak bos parcasi ve odeme parlamasi mekanik geri bildirimidir (sanat degil): her iki gorunumde de kalir.
                if (alacakRoot != null && (child == alacakRoot || child == alacakFlashRt)) continue;
                child.gameObject.SetActive(value);
            }
            if (value) SetHealthStripVisible(healthStripVisible);
        }
    }

    private void TickExtraLayers(bool instant = false)
    {
        if (extraLayers.Count == 0) return;
        float max = tempoManager != null && tempoManager.maxTempo > 0f ? tempoManager.maxTempo : 100f;
        var s = new TempoMeterState
        {
            shown01 = shownTempo01, target01 = targetTempo01, alacak01 = shownAlacak01, budget01 = shownBudget01,
            overflow01 = shownOverflow01, tier = (int)tier,
            effectiveTier = tempoManager != null ? tempoManager.EffectiveTierIndex : previewActive ? previewEffectiveTier : (int)tier,
            form = form, unscaledTime = UITween.Now, instant = instant,
            // Esikler TempoManager'dan; yoksa (galeri) katman kendi onizleme varsayilanini kullanir (0 = bilinmiyor).
            tier1At = tempoManager != null ? tempoManager.tier1Start / max : 0f,
            tier2At = tempoManager != null ? tempoManager.tier2Start / max : 0f,
            tier3At = tempoManager != null ? tempoManager.tier3Start / max : 0f,
        };
        for (int i = 0; i < extraLayers.Count; i++) extraLayers[i].Tick(s);
    }

    private void Awake()
    {
        Build();
    }

    private void Start()
    {
        tempoManager = TempoManager.Instance;
        if (tempoManager != null)
        {
            tempoManager.OnTempoChanged += HandleTempoChanged;
            tempoManager.OnTierChanged += HandleTierChanged;
            HandleTempoChanged(tempoManager.tempo);
            tier = tempoManager.CurrentTier;
            shownTempo01 = targetTempo01;
        }
        else
        {
            Debug.LogWarning("TempoBladeMeterUI: TempoManager bulunamadi; sayac bos kalacak.");
        }

        player = FindAnyObjectByType<PlayerCombat>();
        if (player != null)
        {
            player.OnHealthChanged += HandleHealthChanged;
            HandleHealthChanged(player.currentHealth, player.maxHealth);
        }

        if (followHeroForm)
        {
            HeroFormState.OnFormChanged += HandleHeroFormChanged;
            form = HeroFormState.Current;
        }

        ApplyVisuals();
        ApplyFill(shownTempo01);
    }

    private void HandleHeroFormChanged(TempoBladeForm previous, TempoBladeForm current)
    {
        SetForm(current);
    }

    private void OnDestroy()
    {
        HeroFormState.OnFormChanged -= HandleHeroFormChanged;

        if (tempoManager != null)
        {
            tempoManager.OnTempoChanged -= HandleTempoChanged;
            tempoManager.OnTierChanged -= HandleTierChanged;
        }

        if (player != null)
            player.OnHealthChanged -= HandleHealthChanged;
    }

    private void OnValidate()
    {
        if (built && Application.isPlaying) ApplyVisuals();
    }

    private void Update()
    {
        if (!built) return;

        float dt = Time.unscaledDeltaTime;
        if (!Mathf.Approximately(shownTempo01, targetTempo01))
        {
            shownTempo01 = Mathf.MoveTowards(shownTempo01, targetTempo01,
                Mathf.Max(0.01f, Mathf.Abs(targetTempo01 - shownTempo01)) * fillLerpSpeed * dt);
            ApplyFill(shownTempo01);
        }

        UpdateAlacakAndBudget(dt);
        UpdateOverflow(dt);

        health.fillAmount = Mathf.MoveTowards(health.fillAmount, targetHealth01, 2f * dt);
        UpdateHealthFeel();
        TickExtraLayers();

        if (pulseAtTier3 && tier == TempoManager.TempoTier.T3)
        {
            bool still = UIFractureDirector.ReducedMotion;
            float pulse = still ? 1f : 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
            SetAlpha(medalGlow, glowBaseAlpha * pulse);
            float jitter = !still && Mathf.Sin(Time.unscaledTime * 41f) > 0.93f ? 2f : 0f;
            digit.rectTransform.anchoredPosition = new Vector2(jitter, 0f);
        }
    }

    // ── Hissiyat: can seridi parlamasi ve sayac sarsintisi (GameFeelDirector cagirir) ──
    private static readonly Color LowHealthColor = new Color32(0xEF, 0x44, 0x44, 0xFF);
    private Color healthFlashColor;
    private float healthFlashStart = -99f, healthFlashEnd = -99f;
    private float shakeEnd = -99f, shakeStrength;
    private Vector2 contentBasePosition;
    private bool contentBaseKnown;

    /// <summary>Can seridini kisa sure renklendirir ve sayaci sarsar (hasar: kizil, iyilesme: yesil-cyan).</summary>
    public void FlashHealth(Color color, float seconds, float shake)
    {
        HealthFlashForward?.Invoke(color, seconds, shake);
        healthFlashColor = color;
        healthFlashStart = Time.unscaledTime;
        healthFlashEnd = Time.unscaledTime + Mathf.Max(0.05f, seconds);
        if (shake > 0f && !UIFractureDirector.ReducedMotion)
        {
            shakeEnd = Time.unscaledTime + 0.25f;
            shakeStrength = shake;
        }
    }

    private void UpdateHealthFeel()
    {
        if (health == null) return;
        float now = Time.unscaledTime;
        Color baseColor = targetHealth01 < 0.3f
            ? Color.Lerp(healthColor, LowHealthColor, UIFractureDirector.ReducedMotion ? 1f : 0.6f + 0.4f * Mathf.Sin(now * 6f))
            : healthColor;
        if (now < healthFlashEnd)
        {
            float t = Mathf.InverseLerp(healthFlashStart, healthFlashEnd, now);
            health.color = Color.Lerp(healthFlashColor, baseColor, t * t);
        }
        else
        {
            health.color = baseColor;
        }

        if (content == null) return;
        if (!contentBaseKnown) { contentBasePosition = content.anchoredPosition; contentBaseKnown = true; }
        if (now < shakeEnd)
        {
            float k = (shakeEnd - now) / 0.25f;
            content.anchoredPosition = contentBasePosition + Random.insideUnitCircle * shakeStrength * k;
        }
        else
        {
            content.anchoredPosition = contentBasePosition;
        }
    }

    private void HandleTempoChanged(float value)
    {
        float max = tempoManager != null && tempoManager.maxTempo > 0f ? tempoManager.maxTempo : 100f;
        float next = Mathf.Clamp01(value / max);
        if (next > targetTempo01 + 0.0005f) lastTempoRise = Time.unscaledTime;
        targetTempo01 = next;
    }

    /// <summary>
    /// Alacak: dolu kismin devaminda ici bos (yalniz cerceve) parca; odenince tempoya donusur, bos parca daralir ve
    /// odenen kisim kisa bir dolu parlamayla gorunur. Savunma butcesi: bicagin ustunde 12 centik (tam = 24/24).
    /// Olcekten bagimsiz zamanla animasyonlanir; kare basina ayirma yok.
    /// </summary>
    private void UpdateAlacakAndBudget(float dt)
    {
        float now = Time.unscaledTime;
        float max = tempoManager != null && tempoManager.maxTempo > 0f ? tempoManager.maxTempo : 100f;

        // --- Alacak
        bool alacakOn = tempoManager != null ? CombatCore.Rules.tempo.alacakEnabled : previewActive && previewAlacak01 > 0f;
        float target = !alacakOn ? 0f : tempoManager != null ? Mathf.Clamp01(tempoManager.Alacak / max) : previewAlacak01;
        if (target < lastAlacakTarget - 0.0005f && now - lastTempoRise < 0.1f)
        {
            // tahsil edildi (tempo ayni karede yukseldi): odenen aralik dolu parlar. Odeme sifirlanmasi (oda) parlamaz.
            float paidW = (lastAlacakTarget - target) * FillW;
            float startX = FillX + FillW * shownTempo01;
            if (now < flashUntil) { flashW += paidW; }
            else { flashX = startX; flashW = paidW; }
            flashUntil = now + FlashSeconds;
        }
        lastAlacakTarget = target;
        targetAlacak01 = target;
        if (!Mathf.Approximately(shownAlacak01, targetAlacak01))
            shownAlacak01 = Mathf.MoveTowards(shownAlacak01, targetAlacak01,
                Mathf.Max(0.01f, Mathf.Abs(targetAlacak01 - shownAlacak01)) * fillLerpSpeed * dt);

        float span = HudMath.AlacakSpan01(shownAlacak01 * max, max, shownTempo01);
        float spanW = span * FillW;
        bool showHollow = alacakOn && spanW >= 6f;
        if (alacakRoot.gameObject.activeSelf != showHollow) alacakRoot.gameObject.SetActive(showHollow);
        if (showHollow)
        {
            alacakRoot.anchoredPosition = new Vector2(FillX + FillW * shownTempo01, -FillY);
            alacakRoot.sizeDelta = new Vector2(spanW, FillH);
            float a = UIFractureDirector.ReducedMotion ? 0.85f : 0.6f + 0.25f * Mathf.Sin(now * 3f);
            alacakFrame.color = new Color(alacakColor.r, alacakColor.g, alacakColor.b, a);
            alacakTint.color = new Color(alacakColor.r, alacakColor.g, alacakColor.b, 0.07f);
        }

        bool flashing = now < flashUntil;
        if (alacakFlash.enabled != flashing) alacakFlash.enabled = flashing;
        if (flashing)
        {
            float k = (flashUntil - now) / FlashSeconds;
            alacakFlashRt.anchoredPosition = new Vector2(flashX, -FillY);
            alacakFlashRt.sizeDelta = new Vector2(Mathf.Max(4f, flashW), FillH);
            alacakFlash.color = new Color(alacakColor.r, alacakColor.g, alacakColor.b, 0.85f * k);
        }

        // --- Savunma butcesi centikleri
        float budget = tempoManager != null ? tempoManager.DefenseBudget01 : previewActive ? previewBudget01 : 0f;
        shownBudget01 = Mathf.MoveTowards(shownBudget01, budget, 3f * dt);
        if (Mathf.Abs(shownBudget01 - appliedBudget01) > 0.001f)
        {
            appliedBudget01 = shownBudget01;
            Color lit = budget <= 0.25f ? Crimson : Silver;
            for (int i = 0; i < BudgetNotchCount; i++)
            {
                float level = HudMath.NotchLevel(i, BudgetNotchCount, shownBudget01);
                Color c = Color.Lerp(new Color(Dim.r, Dim.g, Dim.b, 0.55f), lit, level);
                notches[i].color = c;
            }
        }
    }

    private void HandleTierChanged(TempoManager.TempoTier newTier)
    {
        tier = newTier;
        ApplyVisuals();
    }

    private void HandleHealthChanged(float current, float max)
    {
        targetHealth01 = max > 0f ? Mathf.Clamp01(current / max) : 0f;
    }

    private void ApplyFill(float t01)
    {
        float w = FillW * t01;
        fillMask.sizeDelta = new Vector2(w, FillH);
        fillGlow.fillAmount = t01 <= 0f ? 0f : (w + 48f) / (FillW + 48f);
    }

    private void ApplyVisuals()
    {
        int t = (int)tier;
        bool lit = t > 0;
        bool human = form == TempoBladeForm.Human;
        bool demon = form == TempoBladeForm.Demon;
        bool none = form == TempoBladeForm.None;

        // Bicak dolgusu
        Sprite fillSprite = fillWhite;
        Color fillColor;
        Color glowColor;
        if (demon)
        {
            fillColor = t == 0 ? Hex(0x4A3A66) : t == 1 ? Purple : Color.white;
            if (t == 2) fillSprite = fillDemonT2;
            if (t == 3) fillSprite = fillDemonT3;
            glowColor = t == 3 ? Crimson : Purple;
        }
        else if (human)
        {
            fillColor = t == 0 ? Steel : t == 1 ? Hex(0x6FA8B4) : t == 2 ? Cyan : Color.white;
            if (t == 3) fillSprite = fillHumanT3;
            glowColor = t == 1 ? Hex(0x6FA8B4) : Cyan;
        }
        else
        {
            fillColor = t == 0 ? Steel : t == 2 ? Purple : Cyan;
            glowColor = t == 2 ? Purple : Cyan;
        }

        fill.sprite = fillSprite != null ? fillSprite : fillWhite;
        fill.color = fillSprite == fillWhite ? fillColor : Color.white;
        fillGlow.color = new Color(glowColor.r, glowColor.g, glowColor.b, lit ? 0.35f + 0.15f * t : 0f);
        alacakColor = Color.Lerp(glowColor, Color.white, 0.35f);

        // Runler
        runes.enabled = t >= 2 && !human;
        runes.color = (t == 2 && !demon) ? Cyan : Purple;

        // Can seridi
        health.color = healthColor;

        // Katmanlar
        veins.enabled = (none && t == 3) || (demon && t >= 2);
        bolt.enabled = (!human && t >= 2) || (human && t == 3);
        bolt.color = human ? Cyan : BoltPurple;
        wing.enabled = (none && t == 3) || (demon && t >= 1);
        horn.enabled = (none && t >= 2) || demon;
        stump.enabled = human;

        // Madalyon
        Color bg = demon ? Hex(0x3B1E66) : human ? Hex(0x2E2E2E) : Hex(0x2A1F45);
        Color ring = demon ? Crimson : !lit ? Dim : human ? Silver : Purple;
        medalFill.color = bg;
        medalRing.color = ring;
        Color mg = demon ? Purple : glowColor;
        glowBaseAlpha = lit ? 0.45f + 0.15f * t : 0f;
        medalGlow.color = new Color(mg.r, mg.g, mg.b, glowBaseAlpha);

        digit.text = t.ToString();
        digit.color = t == 0 ? Hex(0x8A8A8A) : Hex(0xF5F5F5);
        bool chroma = t == 3;
        digitShadowA.enabled = chroma;
        digitShadowB.enabled = chroma;
        digitShadowA.text = digit.text;
        digitShadowB.text = digit.text;
        digit.rectTransform.anchoredPosition = Vector2.zero;

        guard.color = human ? Silver : Gold;
    }

    // ---------------------------------------------------------------- kurulum

    private void Build()
    {
        if (built) return;

        var root = (RectTransform)transform;
        root.sizeDelta = new Vector2(DesignWidth * meterScale, DesignHeight * meterScale);

        content = NewRect("Content", root);
        content.anchorMin = content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 1f);
        content.sizeDelta = new Vector2(DesignWidth, DesignHeight);
        content.anchoredPosition = Vector2.zero;
        content.localScale = new Vector3(meterScale, meterScale, 1f);

        fillWhite = LoadSprite("fill_white");
        fillDemonT2 = LoadSprite("fill_demon_t2");
        fillDemonT3 = LoadSprite("fill_demon_t3");
        fillHumanT3 = LoadSprite("fill_human_t3");

        FullLayer("Base", "base");

        fillGlow = Placed("FillGlow", "fill_glow", FillX - 24f, FillY - 24f, FillW + 48f, FillH + 48f);
        fillGlow.type = Image.Type.Filled;
        fillGlow.fillMethod = Image.FillMethod.Horizontal;
        fillGlow.fillOrigin = (int)Image.OriginHorizontal.Left;

        fillMask = NewRect("FillMask", content);
        PlaceRect(fillMask, FillX, FillY, 0f, FillH);
        fillMask.gameObject.AddComponent<RectMask2D>();
        fill = Placed("Fill", null, 0f, 0f, FillW, FillH, fillMask);
        fill.sprite = fillWhite;
        runes = Placed("Runes", "runes_white", 0f, 0f, FillW, FillH, fillMask);

        BuildAlacakAndBudget();
        BuildOverflow();

        health = Placed("Health", "health_white", FillX, 140f, FillW, 8f);
        health.type = Image.Type.Filled;
        health.fillMethod = Image.FillMethod.Horizontal;
        health.fillOrigin = (int)Image.OriginHorizontal.Left;

        veins = FullLayer("Veins", "veins");
        bolt = FullLayer("Bolt", "bolt");
        wing = FullLayer("Wing", "wing");
        horn = FullLayer("Horn", "horn");
        stump = FullLayer("Stump", "stump");
        medalGlow = FullLayer("MedalGlow", "medal_glow");
        medalFill = FullLayer("MedalFill", "medal_fill");
        medalRing = FullLayer("MedalRing", "medal_ring");

        var digitBox = NewRect("Digit", content);
        PlaceRect(digitBox, 88f, 46f, 124f, 124f);
        digitShadowA = NewDigit("DigitShadowPurple", digitBox, new Color(Purple.r, Purple.g, Purple.b, 0.9f), new Vector2(-3f, 0f));
        digitShadowB = NewDigit("DigitShadowCyan", digitBox, new Color(Cyan.r, Cyan.g, Cyan.b, 0.9f), new Vector2(3f, 0f));
        digit = NewDigit("DigitText", digitBox, Color.white, Vector2.zero);

        guard = FullLayer("Guard", "guard");

        // Perk kaynak seridi: sayacin altinda, ayni tuvalin parcasi (olcek ve cozunurluk sayaçla birlikte gelir).
        perkStrip = PerkResourceStrip.Create(root, new Vector2(0f, -(DesignHeight * meterScale + 4f)));

        built = true;
    }

    // ── Taskin (O06) ve T4: bicak dolgusunun UCUNUN OTESINDE kisa bir akkor parca; T4'ta nabiz gibi atar. ──
    private const float OverflowW = 64f, OverflowGap = 4f;
    private RectTransform overflowRoot;
    private Image overflowFrame, overflowFill;
    private float shownOverflow01;

    private void BuildOverflow()
    {
        overflowRoot = NewRect("TaskinOverflow", content);
        PlaceRect(overflowRoot, FillX + FillW + OverflowGap, FillY + FillH * 0.15f, OverflowW, FillH * 0.7f);
        overflowFrame = SlicedChild("Frame", overflowRoot, TempoUITheme.RoundedFrame);
        overflowFill = SlicedChild("Fill", overflowRoot, TempoUITheme.RoundedBox);
        overflowFill.type = Image.Type.Filled;
        overflowFill.fillMethod = Image.FillMethod.Horizontal;
        overflowFill.fillAmount = 0f;
        overflowRoot.gameObject.SetActive(false);
    }

    private void UpdateOverflow(float dt)
    {
        if (overflowRoot == null) return;
        float target = tempoManager != null ? tempoManager.Overflow01 : previewActive ? previewOverflow01 : 0f;
        bool t4 = tempoManager != null ? tempoManager.EffectiveTierIndex >= 4 : previewActive && previewEffectiveTier >= 4;
        shownOverflow01 = Mathf.MoveTowards(shownOverflow01, target, Mathf.Max(0.02f, Mathf.Abs(target - shownOverflow01)) * fillLerpSpeed * dt);
        // Yeni (P19) gorunumde taskin ucunu P19 katmani cizer; eski parca gizli kalir.
        bool show = legacyLayersVisible && (shownOverflow01 > 0.005f || t4);
        if (overflowRoot.gameObject.activeSelf != show) overflowRoot.gameObject.SetActive(show);
        if (!show) return;
        Color hot = new Color(1f, 0.55f, 0.25f);
        float pulse = t4 && !UIFractureDirector.ReducedMotion ? 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 10f) : 1f;
        overflowFill.fillAmount = shownOverflow01;
        overflowFill.color = new Color(hot.r, hot.g, hot.b, 0.9f * pulse);
        overflowFrame.color = t4 ? new Color(1f, 0.9f, 0.7f, pulse) : new Color(hot.r, hot.g, hot.b, 0.6f);
    }

    private void BuildAlacakAndBudget()
    {
        // Alacak: bicak dolgusunun devaminda ici bos parca (RoundedFrame = yalniz cerceve) + cok soluk ic ton.
        alacakRoot = NewRect("AlacakHollow", content);
        PlaceRect(alacakRoot, FillX, FillY, 0f, FillH);
        alacakTint = SlicedChild("Tint", alacakRoot, TempoUITheme.RoundedBox);
        alacakFrame = SlicedChild("Frame", alacakRoot, TempoUITheme.RoundedFrame);
        alacakRoot.gameObject.SetActive(false);

        alacakFlashRt = NewRect("AlacakPaid", content);
        PlaceRect(alacakFlashRt, FillX, FillY, 0f, FillH);
        alacakFlash = SlicedChild("Flash", alacakFlashRt, TempoUITheme.RoundedBox);
        alacakFlash.enabled = false;

        // Savunma butcesi: bicagin ustunde ince centik sirasi; sayi (dolu centik) renkten bagimsiz okunur.
        float gap = (FillW - BudgetNotchCount * NotchW) / (BudgetNotchCount - 1);
        for (int i = 0; i < BudgetNotchCount; i++)
        {
            var img = Placed("Notch" + i, null, FillX + i * (NotchW + gap), NotchY, NotchW, NotchH);
            img.color = Silver;
            notches[i] = img;
        }
    }

    private static Image SlicedChild(string name, RectTransform parent, Sprite sprite)
    {
        var rt = NewRect(name, parent);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.5f; // cerceve ince kalmasin (tasarim biriminde ~4 px)
        return img;
    }

    private Image FullLayer(string name, string sprite)
    {
        var rt = NewRect(name, content);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return AddImage(rt, sprite);
    }

    private Image Placed(string name, string sprite, float x, float y, float w, float h, RectTransform parent = null)
    {
        var rt = NewRect(name, parent != null ? parent : content);
        PlaceRect(rt, x, y, w, h);
        return AddImage(rt, sprite);
    }

    private static void PlaceRect(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private Image AddImage(RectTransform rt, string sprite)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        if (!string.IsNullOrEmpty(sprite)) img.sprite = LoadSprite(sprite);
        return img;
    }

    private static TextMeshProUGUI NewDigit(string name, RectTransform parent, Color color, Vector2 offset)
    {
        var rt = NewRect(name, parent);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.anchoredPosition = offset;
        var text = rt.gameObject.AddComponent<TextMeshProUGUI>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 78f;
        text.fontStyle = FontStyles.Bold;
        text.color = color;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.text = "0";
        return text;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static Sprite LoadSprite(string name)
    {
        // Proje varsayilani PNG'leri "Multiple" modda otomatik dilimleyebiliyor; o durumda
        // Resources.Load<Sprite> yalnizca ilk dilimi dondurur. Bu yuzden her zaman dokunun
        // tamamindan tek bir sprite uretiyoruz.
        var tex = Resources.Load<Texture2D>(ResourceFolder + name);
        if (tex == null)
        {
            Debug.LogWarning($"TempoBladeMeterUI: '{ResourceFolder}{name}' bulunamadi.");
            return null;
        }

        return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    private static void SetAlpha(Graphic g, float a)
    {
        var c = g.color;
        c.a = a;
        g.color = c;
    }

    private static Color Hex(uint rgb)
    {
        return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
