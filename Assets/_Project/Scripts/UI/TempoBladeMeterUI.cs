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

        health.fillAmount = Mathf.MoveTowards(health.fillAmount, targetHealth01, 2f * dt);
        UpdateHealthFeel();

        if (pulseAtTier3 && tier == TempoManager.TempoTier.T3)
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
            SetAlpha(medalGlow, glowBaseAlpha * pulse);
            float jitter = Mathf.Sin(Time.unscaledTime * 41f) > 0.93f ? 2f : 0f;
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
        healthFlashColor = color;
        healthFlashStart = Time.unscaledTime;
        healthFlashEnd = Time.unscaledTime + Mathf.Max(0.05f, seconds);
        if (shake > 0f)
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
            ? Color.Lerp(healthColor, LowHealthColor, 0.6f + 0.4f * Mathf.Sin(now * 6f))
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
        targetTempo01 = Mathf.Clamp01(value / max);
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

        built = true;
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
