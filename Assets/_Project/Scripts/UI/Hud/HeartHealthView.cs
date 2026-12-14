using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ayri Can gostergesi (UI-K01/K02, M10): kalp madalyonu + Can bari. Karma siyah/kizil cift kalp, Insan siyah, Iblis kizil;
/// her formda TEK HP havuzu (PlayerCombat.currentHealth/maxHealth). Kalp atimi cana gore hizlanir; hasar ve iyilesme
/// parlamasi GameFeelDirector → TempoBladeMeterUI.FlashHealth uzerinden gelir. Form degisiminde kalp bir kez kirilarak
/// gecer. Kalp ve bar parcalari Astra P3/P4 yuvalarindan; yoksa belirgin yer tutucu.
/// </summary>
public sealed class HeartHealthView : MonoBehaviour
{
    private HudScalePreset preset;
    private RectTransform root, medal, heartRt;
    private Image heart, fill, trail, flash, medalRing;
    private TempoFrame barFrame, medalFrame;
    private TextMeshProUGUI label;
    private CanvasGroup group;

    private readonly UIScope scope = new UIScope();
    private PlayerCombat player;
    private float nextFind;
    private bool followPlayer;
    private bool followForm;

    private float current = 100f, max = 100f;
    private float shown01 = 1f, trail01 = 1f, trailHold;
    private HeartVariant variant = HeartVariant.KarmaDual;
    private float flashStart = -99f, flashEnd = -99f;
    private Color flashColor;
    private float beatPhase;
    private UITween.Handle popHandle;
    private Color ringColor = TempoUITheme.Violet;

    public HeartVariant Variant => variant;
    public HudScalePreset Preset => preset;
    public RectTransform Root => root;

    /// <summary>Blok yuksekligi (sayacin asagi kaydirilmasi icin).</summary>
    public float BlockHeight => preset.heartDiameter + 8f;

    public static HeartHealthView Create(Transform parent, HudScalePreset preset, bool followPlayer, bool followForm)
    {
        var rt = TempoCanvasFactory.Rect("HeartHealthView", parent);
        rt.gameObject.AddComponent<TempoThemeIgnore>();
        var v = rt.gameObject.AddComponent<HeartHealthView>();
        v.preset = preset;
        v.followPlayer = followPlayer;
        v.followForm = followForm;
        v.Build(rt);
        return v;
    }

    private void Build(RectTransform rt)
    {
        root = rt;
        float d = preset.heartDiameter, bw = preset.barWidth, bh = preset.barHeight;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(d + bw + 24f, d);
        group = rt.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        // Bar (madalyonun arkasindan cikar)
        barFrame = TempoFrame.Create(rt, "Bar", FrameStyle.Bar, FrameTone.Default, false);
        var barRt = (RectTransform)barFrame.transform;
        TempoCanvasFactory.Place(barRt, d * 0.62f, d * 0.5f - bh * 0.5f + bh * 0.15f, bw + d * 0.38f, bh);
        var bodyMask = TempoCanvasFactory.Rect("FillArea", barRt);
        TempoCanvasFactory.Stretch(bodyMask, 3f);
        bodyMask.offsetMin = new Vector2(d * 0.4f, 3f);
        trail = TempoCanvasFactory.Image(bodyMask, "Trail", null, TempoUITheme.WithAlpha(TempoUITheme.GoldBright, 0.55f));
        Filled(trail);
        fill = TempoCanvasFactory.Image(bodyMask, "Fill", UIArtSlots.Get(UIArtSlots.BarFillVeins), Color.white);
        Filled(fill);
        flash = TempoCanvasFactory.Image(bodyMask, "Flash", null, Color.clear);
        TempoCanvasFactory.Stretch(flash.rectTransform);

        // Etiket "Can 78 / 100" (bar ustu, serif)
        label = TempoCanvasFactory.Text(rt, "", TempoUITheme.FontRole.Title, Mathf.Round(bh * 0.95f + 4f), TempoUITheme.Ivory, TextAlignmentOptions.BottomLeft, "Label");
        label.fontStyle = FontStyles.Normal;
        label.characterSpacing = 1f;
        TempoCanvasFactory.Place(label.rectTransform, d + 6f, -2f, bw, d * 0.5f - bh * 0.4f);

        // Madalyon: cerceve halkasi + kalp
        medal = TempoCanvasFactory.Rect("Medal", rt);
        TempoCanvasFactory.Place(medal, 0f, 0f, d, d);
        medalFrame = TempoFrame.Create(medal, "MedalFrame", FrameStyle.Compact, FrameTone.Default, false);
        TempoCanvasFactory.Stretch((RectTransform)medalFrame.transform, d * 0.08f);
        medalRing = TempoCanvasFactory.Image(medal, "Ring", UIGlyphs.Get(UIGlyphs.Kind.Ring), TempoUITheme.Steel);
        TempoCanvasFactory.Stretch(medalRing.rectTransform, -d * 0.06f);
        heart = TempoCanvasFactory.Image(medal, "Heart", null, Color.white);
        heartRt = heart.rectTransform;
        TempoCanvasFactory.Stretch(heartRt, d * 0.16f);
        heart.preserveAspect = true;

        ApplyVariant(true);
        ApplyFill(true);
    }

    private static void Filled(Image img)
    {
        TempoCanvasFactory.Stretch(img.rectTransform);
        if (img.sprite == null) img.sprite = TempoCanvasFactory.WhiteSprite;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
    }

    private void OnEnable()
    {
        if (followForm)
        {
            scope.Subscribe(() => HeroFormState.OnFormChanged += HandleForm, () => HeroFormState.OnFormChanged -= HandleForm);
            SetVariant(HeartHealthRules.VariantFor((int)HeroFormState.Current), true);
        }
    }

    private void OnDisable()
    {
        scope.Dispose();
        player = null;
    }

    private void OnDestroy() => scope.Dispose();

    private void HandleForm(TempoBladeForm previous, TempoBladeForm next) => SetVariant(HeartHealthRules.VariantFor((int)next), false);

    private void HandleHealth(float c, float m)
    {
        bool? damage = HeartHealthRules.IsDamage(current, c);
        current = c;
        max = m;
        if (damage == true) trailHold = 0.35f;
        ApplyFill(false);
    }

    // ---------------------------------------------------------------- dis arayuz

    /// <summary>Galeri ve test: gercek oyuncu olmadan deger yazar.</summary>
    public void SetValues(float currentHealth, float maxHealth)
    {
        HandleHealth(currentHealth, maxHealth);
        shown01 = trail01 = HeartHealthRules.Fill01(current, max);
        ApplyFill(true);
    }

    public void SetVariant(HeartVariant v, bool instant)
    {
        if (v == variant && !instant) return;
        variant = v;
        ApplyVariant(instant);
    }

    /// <summary>Hasar (kizil) / iyilesme parlamasi.</summary>
    public void Flash(Color color, float seconds, float shake)
    {
        flashColor = color;
        flashStart = UITween.Now;
        flashEnd = flashStart + Mathf.Max(0.05f, seconds);
    }

    // ---------------------------------------------------------------- gorunus

    private void ApplyVariant(bool instant)
    {
        heart.sprite = UIArtSlots.Get(UIArtSlots.HeartHud(variant));
        Color ring = variant == HeartVariant.HumanBlack ? TempoUITheme.Steel : variant == HeartVariant.DemonCrimson ? TempoUITheme.BloodBright : TempoUITheme.Violet;
        medalRing.color = ring;
        ringColor = ring;
        FrameTone tone = variant == HeartVariant.HumanBlack ? FrameTone.Human : variant == HeartVariant.DemonCrimson ? FrameTone.Demon : FrameTone.Karma;
        barFrame.SetStyle(FrameStyle.Bar, tone);
        barFrame.SetStateLayers(0f, 0f, 0f, 0f, Color.Lerp(TempoUITheme.Steel, ring, 0.35f), TempoUITheme.WithAlpha(ring, 0.35f));
        if (!instant)
        {
            // Form secimi: tek gecis (kirilma, savasta en fazla II), sonra sakin.
            UIFractureDirector.Play(barFrame, FractureLevel.Interaction, FractureFamily.CrystalShatter);
            popHandle = UITween.To(this, "formPop", 1.25f, 1f, UITokens.DurAction, s => heartRt.localScale = new Vector3(s, s, 1f), UITween.Ease.OutBack);
        }
    }

    private void ApplyFill(bool instant)
    {
        if (label != null) label.text = HeartHealthRules.Label(current, max);
        if (instant)
        {
            shown01 = trail01 = HeartHealthRules.Fill01(current, max);
            fill.fillAmount = shown01;
            trail.fillAmount = trail01;
        }
    }

    private void Update()
    {
        if (followPlayer) FindPlayer();

        float dt = Time.unscaledDeltaTime;
        float now = UITween.Now;
        float target = HeartHealthRules.Fill01(current, max);
        shown01 = Mathf.MoveTowards(shown01, target, Mathf.Max(0.02f, Mathf.Abs(target - shown01)) * 10f * dt);
        trail01 = BossBarRules.Trail(trail01, shown01, dt, trailHold, out trailHold, 0.5f);
        fill.fillAmount = shown01;
        trail.fillAmount = trail01;

        // Kalp atimi (cana gore hizlanir); dusuk canda bar kizil nabiz
        beatPhase += HeartHealthRules.BeatRate(shown01) * dt;
        float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(beatPhase * Mathf.PI * 2f)), 6f);
        if (!UITween.IsRunning(popHandle))
            heartRt.localScale = Vector3.one * (1f + 0.06f * beat);
        bool low = shown01 <= HeartHealthRules.LowHealth01 && shown01 > 0f;
        Color edge = low ? TempoUITheme.BloodBright : Color.Lerp(TempoUITheme.Steel, ringColor, 0.35f);
        Color glow = low ? TempoUITheme.WithAlpha(TempoUITheme.BloodBright, 0.7f) : TempoUITheme.WithAlpha(ringColor, 0.35f);
        barFrame.SetStateLayers(0f, 0f, low ? 0.6f + 0.4f * beat : 0f, 0f, edge, glow);

        if (now < flashEnd)
        {
            float k = Mathf.InverseLerp(flashStart, flashEnd, now);
            flash.color = TempoUITheme.WithAlpha(flashColor, 0.65f * (1f - k) * (1f - k));
            heart.color = Color.Lerp(flashColor, Color.white, k);
        }
        else if (flash.color.a > 0f)
        {
            flash.color = Color.clear;
            heart.color = Color.white;
        }
    }

    private void FindPlayer()
    {
        if (player != null || UITween.Now < nextFind) return;
        nextFind = UITween.Now + 0.5f;
        player = FindAnyObjectByType<PlayerCombat>();
        if (player == null) return;
        PlayerCombat p = player;
        scope.Subscribe(() => p.OnHealthChanged += HandleHealth, () => { if (p != null) p.OnHealthChanged -= HandleHealth; });
        current = p.currentHealth;
        max = p.maxHealth;
        ApplyFill(true);
    }
}
