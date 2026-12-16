using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boss can bari (M06, 1-04 konsepti): ust ortada gercek boss adi, gercek can (EnemyBoss.BossHealth01), bossun gercek faz
/// listesinden faz elmaslari (PhaseIndex/PhaseCount) ve faz gecisinde "Faz II — Yeni Biçim" duyurusu. Normal savasta
/// gorunmez: yalniz sahnede canli bir EnemyBoss varken ve giris senaryosu bittikten sonra (BossBarRules.Visible).
/// Oynanis koduna dokunmaz; bossu seyrek tarar ve OnPhaseBegan olayina abone olur.
/// UI-02B: Astra boss susu (840x120 kutunun 2x surumu, altin uclar dahil) varsa govde ve uclar ondan gelir; dolum
/// (43,47 · 754x14) kizil damar dokusu, faz elmaslari P1 elmas parcalari. Sus yoksa shader cubugu + elmas uclar kalir.
/// </summary>
public sealed class BossHealthBar : MonoBehaviour
{
    private const float BarWidth = 760f, BarHeight = 20f;

    private RectTransform root, diamondRow, banner;
    private CanvasGroup group, bannerGroup;
    private TempoFrame barFrame, bannerFrame;
    private Image fill, trail;
    private TextMeshProUGUI nameText, phaseText, bannerText;
    private readonly List<Image> diamonds = new List<Image>();

    private EnemyBoss boss;
    private readonly UIScope bossScope = new UIScope();
    private float nextScan;
    private bool live;
    private bool visible;
    private float shown01 = 1f, trail01 = 1f, trailHold;
    private int shownPhase = -1, shownCount = -1;

    // Galeri (demo) degerleri
    private bool demo;
    private float demo01;
    private int demoPhase, demoCount;

    public static BossHealthBar Create(Transform parent, bool followLiveBoss)
    {
        var rt = TempoCanvasFactory.Rect("BossHealthBar", parent);
        var bar = rt.gameObject.AddComponent<BossHealthBar>();
        bar.live = followLiveBoss;
        bar.Build(rt);
        return bar;
    }

    private void Build(RectTransform rt)
    {
        root = rt;
        TempoCanvasFactory.Anchor(rt, new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(BarWidth + 80f, 120f));
        group = rt.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        // Parlak arenada (Heroine) ad okunsun: can gostergesindeki yumusak koyu zeminin aynisi (UI-07).
        var shade = TempoCanvasFactory.Image(rt, "Shade", TempoUITheme.SoftGlow, TempoUITheme.WithAlpha(TempoUITheme.Hex(0x050308), 0.72f));
        TempoCanvasFactory.Place(shade.rectTransform, 200f, -34f, BarWidth - 320f, 104f);

        nameText = TempoCanvasFactory.Text(rt, "", TempoUITheme.FontRole.Title, 30f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Name");
        nameText.fontStyle = FontStyles.Normal;
        TempoCanvasFactory.Place(nameText.rectTransform, 40f, 0f, BarWidth, 38f);

        Sprite ornamentSprite = UIArtSlots.Get(UIArtSlots.BossOrnament);
        RectTransform area;
        if (ornamentSprite != null)
        {
            var ornament = TempoCanvasFactory.Image(rt, "Ornament", ornamentSprite, Color.white);
            TempoCanvasFactory.Stretch(ornament.rectTransform);
            ornament.transform.SetAsFirstSibling();
            area = TempoCanvasFactory.Rect("FillArea", rt);
            TempoCanvasFactory.Place(area, 43f, 47f, BarWidth - 6f, BarHeight - 6f);
            var under = TempoCanvasFactory.Image(area, "Under", null, TempoUITheme.Hex(0x14070B));
            TempoCanvasFactory.Stretch(under.rectTransform);
        }
        else
        {
            barFrame = TempoFrame.Create(rt, "Bar", FrameStyle.Bar, FrameTone.Default, false);
            TempoCanvasFactory.Place((RectTransform)barFrame.transform, 40f, 44f, BarWidth, BarHeight);
            barFrame.SetStateLayers(0f, 0f, 0f, 0f, TempoUITheme.Gold, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.35f));
            area = TempoCanvasFactory.Rect("FillArea", barFrame.transform);
            TempoCanvasFactory.Stretch(area, 3f);
            // Bar uclari (yedek: P1 elmas). Sus varken yerlesik uclar cizilmez (Entegrasyon: drawBuiltInTipsWithOverlay false).
            foreach (float x in new[] { 40f - 14f, 40f + BarWidth - 6f })
            {
                var tip = TempoCanvasFactory.Image(rt, "Tip", UIArtSlots.Get(UIArtSlots.DiamondGold), Color.white);
                TempoCanvasFactory.Place(tip.rectTransform, x, 44f - 4f, 20f, 28f);
                tip.preserveAspect = true;
            }
        }
        trail = TempoCanvasFactory.Image(area, "Trail", null, TempoUITheme.WithAlpha(TempoUITheme.GoldBright, 0.6f));
        Filled(trail);
        fill = TempoCanvasFactory.Image(area, "Fill", UIArtSlots.HealthFill(out bool ramp), ramp ? Color.white : TempoUITheme.Blood);
        Filled(fill);

        diamondRow = TempoCanvasFactory.Rect("Phases", rt);
        TempoCanvasFactory.Anchor(diamondRow, new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(200f, 18f));
        phaseText = TempoCanvasFactory.Text(rt, "", TempoUITheme.FontRole.Title, 17f, TempoUITheme.TextMuted, TextAlignmentOptions.Center, "PhaseLabel");
        phaseText.fontStyle = FontStyles.Normal;
        TempoCanvasFactory.Place(phaseText.rectTransform, 40f, 94f, BarWidth, 24f);

        // Faz gecisi duyurusu (sag ust; kisa)
        bannerFrame = TempoFrame.Create(rt, "PhaseBanner", FrameStyle.Critical, FrameTone.Default, false);
        banner = (RectTransform)bannerFrame.transform;
        TempoCanvasFactory.Anchor(banner, new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(340f, 46f));
        bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
        var warn = TempoCanvasFactory.Image(banner, "Icon", UIGlyphs.Get(UIGlyphs.Kind.Warning), TempoUITheme.Crimson);
        TempoCanvasFactory.Anchor(warn.rectTransform, new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(26f, 26f));
        warn.rectTransform.pivot = new Vector2(0f, 0.5f);
        bannerText = TempoCanvasFactory.Text(banner, "", TempoUITheme.FontRole.Title, 20f, TempoUITheme.Ivory, TextAlignmentOptions.Left, "BannerText");
        bannerText.fontStyle = FontStyles.Italic;
        TempoCanvasFactory.Place(bannerText.rectTransform, 52f, 8f, 280f, 30f);
        bannerGroup.alpha = 0f;

        group.alpha = 0f;
    }

    private static void Filled(Image img)
    {
        TempoCanvasFactory.Stretch(img.rectTransform);
        if (img.sprite == null) img.sprite = TempoCanvasFactory.WhiteSprite;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.fillOrigin = (int)Image.OriginHorizontal.Left;
    }

    // ---------------------------------------------------------------- galeri

    /// <summary>Galeri: gercek boss olmadan gosterir (ad, can, faz). Normal savas onizlemesinde cagrilmaz.</summary>
    public void SetDemo(string bossName, float health01, int phaseIndex, int phaseCount, bool showBanner)
    {
        demo = true;
        nameText.text = bossName;
        demo01 = Mathf.Clamp01(health01);
        demoPhase = phaseIndex;
        demoCount = phaseCount;
        shown01 = trail01 = demo01;
        fill.fillAmount = trail.fillAmount = demo01;
        ApplyPhases(phaseIndex, phaseCount);
        bannerText.text = BossBarRules.TransitionLabel(phaseIndex);
        bannerGroup.alpha = showBanner ? 1f : 0f;
        group.alpha = 1f;
        visible = true;
    }

    /// <summary>Galeri canli deneme: hasar (dolum + gecikmeli iz) ve faz ilerlemesi (duyuru + elmas). Oynanisa baglanmaz.</summary>
    public void DemoHit(float damage01)
    {
        if (!demo) return;
        demo01 = Mathf.Clamp01(demo01 - damage01);
        trailHold = Mathf.Max(trailHold, 0.4f);
    }

    public void DemoNextPhase()
    {
        if (!demo || demoCount <= 1) return;
        demoPhase = (demoPhase + 1) % demoCount;
        if (demoPhase == 0) demo01 = 1f;
        HandlePhaseBegan(demoPhase, 1.2f);
    }

    private void AnimateDemo()
    {
        float dt = Time.unscaledDeltaTime;
        shown01 = Mathf.MoveTowards(shown01, demo01, Mathf.Max(0.02f, Mathf.Abs(demo01 - shown01)) * 10f * dt);
        trail01 = BossBarRules.Trail(trail01, shown01, dt, trailHold, out trailHold);
        fill.fillAmount = shown01;
        trail.fillAmount = trail01;
    }

    // ---------------------------------------------------------------- canli boss

    /// <summary>Sol ust HUD blogunun sag kenari (tuval birimi). 0 = rezerv yok. Dar ekranda bar buna gore kuculur.</summary>
    public float LeftReserve { get; set; }
    private float fittedFor = -1f;

    /// <summary>Verilen tuval genisligine gore olcegi uygular (galeri onizlemesi de kullanir).</summary>
    public void FitTo(float canvasWidth)
    {
        fittedFor = canvasWidth;
        float s = BossBarRules.FitScale(canvasWidth, LeftReserve, BarWidth + 80f);
        root.localScale = new Vector3(s, s, 1f);
    }

    private void LateUpdate()
    {
        if (LeftReserve <= 0f || root == null) return;
        var parentRt = root.parent as RectTransform;
        if (parentRt == null) return;
        float w = parentRt.rect.width;
        if (!Mathf.Approximately(w, fittedFor)) FitTo(w);
    }

    private void Update()
    {
        if (demo) { AnimateDemo(); return; }
        if (!live) return;
        float now = UITween.Now;
        if (boss == null && now >= nextScan)
        {
            nextScan = now + 0.25f;
            Track(FindLiveBoss());
        }

        bool present = boss != null;
        bool inIntro = present && boss.IsInScriptedPause && boss.PhaseIndex == 0;
        bool show = BossBarRules.Visible(present, present && boss.IsDead, inIntro);
        if (show != visible)
        {
            visible = show;
            float from = group.alpha;
            UITween.To(this, "show", from, show ? 1f : 0f, UITokens.DurMenu * 2f, a => group.alpha = a);
        }
        if (!present) return;
        if (boss.IsDead) { Track(null); return; }

        float target = Mathf.Clamp01(boss.BossHealth01);
        float dt = Time.unscaledDeltaTime;
        if (target < shown01 - 0.001f) trailHold = Mathf.Max(trailHold, 0.4f);
        shown01 = Mathf.MoveTowards(shown01, target, Mathf.Max(0.02f, Mathf.Abs(target - shown01)) * 10f * dt);
        trail01 = BossBarRules.Trail(trail01, shown01, dt, trailHold, out trailHold);
        fill.fillAmount = shown01;
        trail.fillAmount = trail01;
        if (boss.PhaseIndex != shownPhase || boss.PhaseCount != shownCount) ApplyPhases(boss.PhaseIndex, boss.PhaseCount);
    }

    private static EnemyBoss FindLiveBoss()
    {
        foreach (EnemyBoss b in FindObjectsByType<EnemyBoss>(FindObjectsInactive.Exclude))
            if (b != null && !b.IsDead && b.isActiveAndEnabled) return b;
        return null;
    }

    private void Track(EnemyBoss next)
    {
        if (next == boss) return;
        bossScope.Dispose();
        boss = next;
        shownPhase = shownCount = -1;
        if (boss == null) return;
        EnemyBoss b = boss;
        bossScope.Subscribe(() => b.OnPhaseBegan += HandlePhaseBegan, () => { if (b != null) b.OnPhaseBegan -= HandlePhaseBegan; });
        nameText.text = BossName(b);
        shown01 = trail01 = Mathf.Clamp01(b.BossHealth01);
        ApplyPhases(b.PhaseIndex, b.PhaseCount);
    }

    private static string BossName(EnemyBoss b)
    {
        BossProfileSO p = b.Profile;
        if (p != null && !string.IsNullOrEmpty(p.displayName) && p.displayName != "Boss") return p.displayName;
        if (b.EnemyData != null && !string.IsNullOrEmpty(b.EnemyData.enemyName)) return b.EnemyData.enemyName;
        return "Boss";
    }

    private void HandlePhaseBegan(int phaseIndex, float transitionSeconds)
    {
        ApplyPhases(phaseIndex, boss != null ? boss.PhaseCount : demo ? demoCount : phaseIndex + 1);
        bannerText.text = BossBarRules.TransitionLabel(phaseIndex);
        // Olay seviyesi; savasta tavan II (FractureBudget). Kisa duyuru, sonra soner.
        UIFractureDirector.Play(barFrame != null ? barFrame : bannerFrame, FractureLevel.Event, FractureFamily.Displacement);
        UITween.To(this, "banner", 0f, 1f, UITokens.DurMenu, a => bannerGroup.alpha = a);
        // Bekleme sonunda soner; yeni faz gelirse eski bekleme gecersiz olur ve eski sonum calismaz (nesil sayaci).
        float hold = Mathf.Max(1.2f, transitionSeconds);
        UITween.To(this, "bannerHold", 0f, 1f, hold, _ => { }, UITween.Ease.Linear,
            () => UITween.To(this, "banner", bannerGroup.alpha, 0f, UITokens.DurPhase, a => bannerGroup.alpha = a));
    }

    private void ApplyPhases(int phaseIndex, int phaseCount)
    {
        shownPhase = phaseIndex;
        shownCount = phaseCount;
        int n = BossBarRules.DiamondCount(phaseCount);
        while (diamonds.Count < n)
        {
            var img = TempoCanvasFactory.Image(diamondRow, "Phase" + diamonds.Count, UIGlyphs.Get(UIGlyphs.Kind.Diamond), Color.white);
            img.preserveAspect = true;
            diamonds.Add(img);
        }
        float size = 18f, gap = 14f, total = n * size + (n - 1) * gap;
        for (int i = 0; i < diamonds.Count; i++)
        {
            Image d = diamonds[i];
            d.enabled = i < n;
            if (i >= n) continue;
            TempoCanvasFactory.Anchor(d.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-total * 0.5f + size * 0.5f + i * (size + gap), 0f), new Vector2(size, size));
            PhaseDiamond st = BossBarRules.Diamond(i, phaseIndex);
            // P1 elmas parcalari: aktif kizil, gecilen altin, bekleyen soluk (yoksa duz glif + renk)
            string slot = st == PhaseDiamond.Active ? UIArtSlots.DiamondCrimson : st == PhaseDiamond.Cleared ? UIArtSlots.DiamondGold : UIArtSlots.DiamondViolet;
            bool real = !UIArtSlots.IsPlaceholder(slot);
            if (real)
            {
                d.sprite = UIArtSlots.Get(slot);
                d.color = st == PhaseDiamond.Pending ? new Color(0.45f, 0.42f, 0.5f, 0.85f) : Color.white;
            }
            else
            {
                d.sprite = UIGlyphs.Get(UIGlyphs.Kind.Diamond);
                d.color = st == PhaseDiamond.Active ? TempoUITheme.BloodBright : st == PhaseDiamond.Cleared ? TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.85f)
                    : TempoUITheme.WithAlpha(TempoUITheme.SteelDark, 0.9f);
            }
            d.rectTransform.localScale = st == PhaseDiamond.Active ? new Vector3(1.25f, 1.25f, 1f) : Vector3.one;
        }
        phaseText.text = BossBarRules.PhaseLabel(phaseIndex, phaseCount);
    }

    private void OnDestroy() => bossScope.Dispose();
}
