using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ayri Can gostergesi (UI-K01/K02, M10): kalp madalyonu + Can bari. Karma siyah/kizil cift kalp, Insan siyah, Iblis kizil;
/// her formda TEK HP havuzu (PlayerCombat.currentHealth/maxHealth). Kalp atimi cana gore hizlanir; hasar ve iyilesme
/// parlamasi GameFeelDirector → TempoBladeMeterUI.FlashHealth uzerinden gelir. Form degisiminde kalp bir kez kirilarak
/// gecer.
/// UI-02B: Astra P3 kalp + P4 yuva, govde (9-slice 48/0/48/0), sag uc ve gri damar dolgusu (kizil ton haritasi). Insan
/// kalbi koyu zeminde #0C0A10 arka disk ve yuvanin gumus konturuyla ayrisir. P4 govdesi yoksa eski shader cubugu
/// (TempoFrame Bar) yedek olarak kurulur.
/// </summary>
/// <summary>Kalp ustu durum katmani (P3).</summary>
public enum HeartOverlay { None, Sleep, Sealed }

public sealed class HeartHealthView : MonoBehaviour
{
    private HudScalePreset preset;
    private RectTransform root, medal, heartRt;
    private Image heart, fill, trail, flash, medalRing, socket, backing, body, cap, overlay, heal;
    private RectTransform barRt;
    private TempoFrame barFrame, medalFrame;
    private bool art;
    private HeartOverlay overlayKind;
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
    private float healUntil = -99f, healTo01;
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

        art = !UIArtSlots.IsPlaceholder(UIArtSlots.BarBody(HeartVariant.KarmaDual)) && UIArtSlots.Get(UIArtSlots.BarBody(HeartVariant.KarmaDual)) != null;
        if (art) { BuildArt(rt, d, bw, bh); ApplyVariant(true); ApplyFill(true); return; }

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
        label = TempoCanvasFactory.Text(rt, "", TempoUITheme.FontRole.Title, Mathf.Round(bh * 0.4f + 10f), TempoUITheme.Ivory, TextAlignmentOptions.BottomLeft, "Label");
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

    /// <summary>
    /// Astra P3/P4 kurulumu (Entegrasyon.json: Denge yuva 58 · kalp 39 · Can 300x14). Govde yuvanin arkasindan cikar,
    /// sag uc 24x24 (kaynak 64), dolum govde kanalinda soldan kirpilir.
    /// </summary>
    private void BuildArt(RectTransform rt, float d, float bw, float bh)
    {
        // UI-03E: parlak zemin ve savas isiklarinda yazi ile kanali ayiran yumusak koyu zemin
        Image shade = TempoCanvasFactory.Image(rt, "Shade", TempoUITheme.SoftGlow, TempoUITheme.WithAlpha(TempoUITheme.Hex(0x050308), 0.72f));
        TempoCanvasFactory.Place(shade.rectTransform, d * 0.3f, -18f, bw + d * 0.7f + 40f, d + 30f);
        // Bar govdesi: yuvanin yarisindan baslar
        barRt = TempoCanvasFactory.Rect("Bar", rt);
        float barX = d * 0.5f, barW = bw + d * 0.5f;
        TempoCanvasFactory.Place(barRt, barX, d * 0.5f - bh * 0.5f + bh * 0.15f, barW, bh);
        // Kanal: govdenin ic raylari arasi (kaynakta ~%25..%72 yukseklik); sol uc susunun ve yuvanin sagindan baslar
        var bodyMask = TempoCanvasFactory.Rect("FillArea", barRt);
        TempoCanvasFactory.Stretch(bodyMask);
        bodyMask.offsetMin = new Vector2(d * 0.5f + 2f, bh * 0.27f);
        bodyMask.offsetMax = new Vector2(-bh * 0.55f, -bh * 0.24f);
        trail = TempoCanvasFactory.Image(bodyMask, "Trail", null, TempoUITheme.WithAlpha(TempoUITheme.Hex(0xE66559), 0.6f));
        Filled(trail);
        fill = TempoCanvasFactory.Image(bodyMask, "Fill", UIArtSlots.HealthFill(out bool ramp), ramp ? Color.white : TempoUITheme.Blood);
        Filled(fill);
        heal = TempoCanvasFactory.Image(bodyMask, "Heal", null, Color.clear);
        Filled(heal);
        flash = TempoCanvasFactory.Image(bodyMask, "Flash", null, Color.clear);
        TempoCanvasFactory.Stretch(flash.rectTransform);
        body = TempoCanvasFactory.Image(barRt, "Body", null, Color.white);
        TempoCanvasFactory.Stretch(body.rectTransform);
        body.type = Image.Type.Sliced;
        body.pixelsPerUnitMultiplier = 64f / Mathf.Max(1f, bh); // 64 px kaynak boyu → bh; 48 px sinir orantili incelir
        cap = TempoCanvasFactory.Image(barRt, "Cap", null, Color.white);
        float cs = Mathf.Round(bh * 24f / 14f);
        TempoCanvasFactory.Anchor(cap.rectTransform, new Vector2(1f, 0.5f), new Vector2(cs * 0.35f, 0f), new Vector2(cs, cs));
        cap.preserveAspect = true;

        label = TempoCanvasFactory.Text(rt, "", TempoUITheme.FontRole.Title, Mathf.Round(bh * 0.4f + 10f), TempoUITheme.Ivory, TextAlignmentOptions.BottomLeft, "Label");
        label.fontStyle = FontStyles.Normal;
        label.characterSpacing = 1f;
        TempoCanvasFactory.Place(label.rectTransform, d + 6f, -2f, bw, d * 0.5f - bh * 0.4f);

        // Madalyon: koyu arka disk + kalp + yuva halkasi (on planda; gumus kontur Insan kalbini ayirir)
        medal = TempoCanvasFactory.Rect("Medal", rt);
        TempoCanvasFactory.Place(medal, 0f, 0f, d, d);
        backing = TempoCanvasFactory.Image(medal, "Backing", UIGlyphs.Get(UIGlyphs.Kind.Disc), TempoUITheme.Hex(0x0C0A10));
        TempoCanvasFactory.Stretch(backing.rectTransform, d * 0.1f);
        heart = TempoCanvasFactory.Image(medal, "Heart", null, Color.white);
        heartRt = heart.rectTransform;
        float hd = d * 0.68f; // Astra: kalp tuvali yuvanin %68'i (58 → 39)
        TempoCanvasFactory.Anchor(heartRt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(hd, hd));
        heart.preserveAspect = true;
        overlay = TempoCanvasFactory.Image(medal, "Overlay", null, Color.white);
        TempoCanvasFactory.Anchor(overlay.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(hd, hd));
        overlay.preserveAspect = true;
        overlay.enabled = false;
        socket = TempoCanvasFactory.Image(medal, "Socket", null, Color.white);
        TempoCanvasFactory.Stretch(socket.rectTransform);
        socket.preserveAspect = true;
        medalRing = socket;
    }

    /// <summary>Kalp ustu durum katmani (P3): uyku (soluk kalp) ve muhur. Oynanis baglantisi yok; galeri ve ileride ekranlar.</summary>
    public void SetOverlay(HeartOverlay o)
    {
        overlayKind = o;
        if (overlay == null) return;
        overlay.enabled = o != HeartOverlay.None;
        if (o == HeartOverlay.Sleep) overlay.sprite = UIArtSlots.Get(UIArtSlots.HeartSleepOverlay);
        else if (o == HeartOverlay.Sealed) overlay.sprite = UIArtSlots.Get(UIArtSlots.HeartSealedOverlay);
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
        if (damage == false) { healUntil = UITween.Now + 0.6f; healTo01 = HeartHealthRules.Fill01(c, m); }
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

    /// <summary>Galeri canli deneme: degeri oyundaki gibi (hasar izi / iyilesme parlamasi ile) gunceller.</summary>
    public void SetValuesAnimated(float currentHealth, float maxHealth) => HandleHealth(currentHealth, maxHealth);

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
        if (art)
        {
            socket.sprite = UIArtSlots.Get(UIArtSlots.BarSocket(variant));
            body.sprite = UIArtSlots.Get(UIArtSlots.BarBody(variant));
            cap.sprite = UIArtSlots.Get(UIArtSlots.BarCap(variant));
            ringColor = variant == HeartVariant.HumanBlack ? TempoUITheme.Steel : variant == HeartVariant.DemonCrimson ? TempoUITheme.BloodBright : TempoUITheme.Violet;
            if (!instant)
                popHandle = UITween.To(this, "formPop", 1.25f, 1f, UITokens.DurAction, s => heartRt.localScale = new Vector3(s, s, 1f), UITween.Ease.OutBack);
            return;
        }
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
            heartRt.localScale = Vector3.one * (UIFractureDirector.ReducedMotion ? 1f : 1f + 0.06f * beat);
        if (UIFractureDirector.ReducedMotion) beat = 1f; // dusuk can uyarisi kalir, nabiz gibi yanip sonmez
        bool low = shown01 <= HeartHealthRules.LowHealth01 && shown01 > 0f;
        if (art)
        {
            // Dusuk can: dolum ve yuva kalp atimiyla kizil nabiz; normalde sakin
            float k = low ? 0.55f + 0.45f * beat : 0f;
            fill.color = Color.Lerp(Color.white, TempoUITheme.Hex(0xFF8A7A), k * 0.5f);
            socket.color = Color.Lerp(Color.white, TempoUITheme.BloodBright, k * 0.6f);
            // Iyilesme: kazanilan aralik kisa sure acik parlar (hasar izi gibi, ters yonde)
            float healA = Mathf.Clamp01((healUntil - now) / 0.6f);
            heal.fillAmount = healTo01;
            heal.color = TempoUITheme.WithAlpha(TempoUITheme.Hex(0xF7D9C4), 0.55f * healA);
            if (overlayKind == HeartOverlay.Sleep && !(now < flashEnd)) heart.color = new Color(0.78f, 0.7f, 0.72f, 1f);
        }
        else
        {
            Color edge = low ? TempoUITheme.BloodBright : Color.Lerp(TempoUITheme.Steel, ringColor, 0.35f);
            Color glow = low ? TempoUITheme.WithAlpha(TempoUITheme.BloodBright, 0.7f) : TempoUITheme.WithAlpha(ringColor, 0.35f);
            barFrame.SetStateLayers(0f, 0f, low ? 0.6f + 0.4f * beat : 0f, 0f, edge, glow);
        }

        if (now < flashEnd)
        {
            float k = Mathf.InverseLerp(flashStart, flashEnd, now);
            flash.color = TempoUITheme.WithAlpha(flashColor, 0.65f * (1f - k) * (1f - k));
            heart.color = Color.Lerp(flashColor, Color.white, k);
        }
        else if (flash.color.a > 0f)
        {
            flash.color = Color.clear;
            heart.color = overlayKind == HeartOverlay.Sleep ? new Color(0.78f, 0.7f, 0.72f, 1f) : Color.white;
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
