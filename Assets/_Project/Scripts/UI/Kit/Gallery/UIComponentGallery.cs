using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// UI-02/02B bilesen galerisi. Kayitsiz gecici sahnede calisir (TempoBlade/UI/Bilesen Galerisi menusu); oyun kaydina, uretim
/// sahnelerine ve prefab'lara dokunmaz: HUD parcalari gercek oyuncu/TempoManager yerine elle verilen degerlerle cizilir,
/// form kayittan okunmaz. Sayfalar 3.7'nin alti paftasini, Can-Tempo olceklerini, boss barini, dort ekran oranini ve P19
/// forma bagli Tempo HUD'unu (3 form × T0–T4, canli deneme, eski↔yeni) gosterir. Astra varligi olmayan yuva "GEÇİCİ"
/// etiketiyle cizilir. Gorsel kabul kullaniciya aittir; galeri otomatik kabul degildir.
/// Klavye: 1-8 sayfa, N 9-slice karsilastirmasi, R azaltilmis hareket. HUD/Tempo sayfalarinda canli deneme tuslari altta.
/// </summary>
public sealed class UIComponentGallery : MonoBehaviour
{
    public enum Page { Paneller, Dugmeler, Bilgi, Modal, Kirilma, Hud, Yerlesim, Tempo, Ayarlar, Kontroller, Duraklatma }

    public static readonly string[] PageTitles =
        { "Panel ve Çerçeve", "Düğmeler ve Durumlar", "Tooltip, Bildirim, İlerleme", "Modal ve Onay", "Astral Kırılma", "Can ve Boss HUD", "Ekran Oranları",
          "Tempo HUD · P19 Forma Bağlı", "UI-03 Ayarlar · Görüntü", "UI-03 Ayarlar · Kontroller", "UI-03 Hub Duraklatma" };

    private Camera captureCamera;
    private Canvas canvas;
    private RectTransform pageRoot;
    private Page page;
    private TempoWidgets.Tabs tabs;
    private readonly List<TempoFrame> fractureDemo = new List<TempoFrame>();
    private float nextAuto;

    public static UIComponentGallery Create(Page start, Camera cam = null)
    {
        var go = new GameObject("UIComponentGallery");
        var g = go.AddComponent<UIComponentGallery>();
        g.captureCamera = cam;
        g.page = start;
        g.Build();
        return g;
    }

    private void Build()
    {
        if (captureCamera == null) TempoCanvasFactory.EnsureEventSystem();
        canvas = TempoCanvasFactory.Create("GalleryCanvas", UILayers.Codex, transform, captureCamera);
        var bg = TempoCanvasFactory.Image(canvas.transform, "Background", null, TempoUITheme.Hex(0x08070B));
        TempoCanvasFactory.Stretch(bg.rectTransform);
        bg.raycastTarget = false;

        var title = TempoCanvasFactory.Text(canvas.transform, "TempoBlade", TempoUITheme.FontRole.Title, 44f, TempoUITheme.Ivory, TextAlignmentOptions.Center, "Brand");
        TempoCanvasFactory.Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(900f, 54f));
        var sub = TempoCanvasFactory.Text(canvas.transform, "UI-02 Bileşen Galerisi · " + PageTitles[(int)page], TempoUITheme.FontRole.Title, 18f,
            TempoUITheme.GoldBright, TextAlignmentOptions.Center, "Subtitle");
        sub.name = "PageSubtitle";
        TempoCanvasFactory.Anchor(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(1200f, 26f));

        var tabRow = TempoCanvasFactory.Rect("PageTabs", canvas.transform);
        TempoCanvasFactory.Anchor(tabRow, new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(1820f, 40f));
        tabs = TempoWidgets.TabGroup(tabRow, new[] { "1 Paneller", "2 Düğmeler", "3 Bilgi", "4 Modal", "5 Kırılma", "6 Can · Boss", "7 Oranlar", "8 Tempo", "9 Ayarlar", "0 Kontroller", "- Duraklatma" }, 160f, 38f, 8f);
        TempoCanvasFactory.Place(tabs.items[0].transform.parent as RectTransform, 5f, 1f, 1810f, 38f);
        tabs.items.ForEach(t => t.Label.fontSize = 18f);
        tabs.Select((int)page);
        tabs.OnChanged += i => Show((Page)i);

        var foot = TempoCanvasFactory.Text(canvas.transform,
            "1–9, 0, - sayfa · N 9-slice karşılaştırması · R azaltılmış hareket" + (UIFractureDirector.ReducedMotion ? " (açık)" : "") +
            " · Astra P1–P4 ve P19 entegre · Görsel kabul kullanıcıya aittir",
            TempoUITheme.FontRole.Text, 15f, TempoUITheme.TextDim, TextAlignmentOptions.Center, "Footer");
        TempoCanvasFactory.Anchor(foot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(1800f, 22f));

        Show(page);
    }

    public void Show(Page p)
    {
        page = p;
        fractureDemo.Clear();
        liveMeter = compareNew = null;
        liveHeart = null;
        liveBoss = null;
        liveLayer = null;
        if (pageRoot != null) DestroySafe(pageRoot.gameObject);
        pageRoot = TempoCanvasFactory.Rect("Page " + p, canvas.transform);
        TempoCanvasFactory.Place(pageRoot, 0f, 150f, 1920f, 900f);
        var sub = canvas.transform.Find("PageSubtitle")?.GetComponent<TextMeshProUGUI>();
        if (sub != null) sub.text = TurkishCase.Upper("UI-02 Bileşen Galerisi · " + PageTitles[(int)p]);
        switch (p)
        {
            case Page.Paneller: BuildPanels(); break;
            case Page.Dugmeler: BuildButtons(); break;
            case Page.Bilgi: BuildInfo(); break;
            case Page.Modal: BuildModals(); break;
            case Page.Kirilma: BuildFracture(); break;
            case Page.Hud: BuildHud(); break;
            case Page.Yerlesim: BuildLayouts(); break;
            case Page.Tempo: BuildTempo(); break;
            case Page.Ayarlar: BuildSettingsPage(0); break;
            case Page.Kontroller: BuildSettingsPage(3); break;
            case Page.Duraklatma: TempoPausePanel.BuildPreview(pageRoot); break;
        }
        Canvas.ForceUpdateCanvases();
        TempoFrame.RefreshAll();
    }

    private static void DestroySafe(GameObject go) { if (Application.isPlaying) Destroy(go); else DestroyImmediate(go); }

    // ---------------------------------------------------------------- yardimcilar

    private TextMeshProUGUI Caption(Transform parent, string text, float x, float y, float w, float size = 16f, Color? c = null,
        TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var t = TempoCanvasFactory.Text(parent, text, TempoUITheme.FontRole.Text, size, c ?? TempoUITheme.TextMuted, align, "Caption");
        TempoCanvasFactory.Place(t.rectTransform, x, y, w, size + 8f);
        return t;
    }

    private void Section(string text, float x, float y, float w)
    {
        var s = TempoWidgets.SectionTitle(pageRoot, text, w);
        TempoCanvasFactory.Place(s, x, y, w, 34f);
    }

    private RectTransform Placed(Component c, float x, float y, float w, float h) => TempoCanvasFactory.Place((RectTransform)c.transform, x, y, w, h);

    private void PlaceholderTag(Transform parent, float x, float y)
    {
        var t = TempoCanvasFactory.Text(parent, "GEÇİCİ", TempoUITheme.FontRole.Text, 12f, TempoUITheme.Warning, TextAlignmentOptions.Left, "PlaceholderTag");
        t.characterSpacing = 4f;
        TempoCanvasFactory.Place(t.rectTransform, x, y, 80f, 16f);
    }

    // ---------------------------------------------------------------- 1 paneller

    private void BuildPanels()
    {
        Section("Panel aileleri", 40f, 0f, 1180f);
        var styles = new[] { FrameStyle.Main, FrameStyle.Sub, FrameStyle.Narrative, FrameStyle.Compact, FrameStyle.Success, FrameStyle.Critical };
        string[] names = { "01 — Ana Panel", "02 — Alt Panel", "03 — Anlatı Paneli", "04 — Kompakt Panel", "05 — Başarı Paneli", "06 — Kritik Panel" };
        for (int i = 0; i < styles.Length; i++)
        {
            float x = 60f + (i % 3) * 390f, y = 60f + (i / 3) * 250f;
            Caption(pageRoot, names[i], x, y, 350f, 18f, TempoUITheme.Ivory);
            var f = TempoFrame.Create(pageRoot, names[i], styles[i]);
            Placed(f, x, y + 40f, 350f, 170f);
        }

        Section("Form tonları (Ana Panel)", 1250f, 0f, 630f);
        var tones = new[] { (FrameTone.Karma, "Karma"), (FrameTone.Human, "İnsan"), (FrameTone.Demon, "İblis") };
        for (int i = 0; i < 3; i++)
        {
            Caption(pageRoot, tones[i].Item2, 1270f + i * 205f, 60f, 190f, 18f, TempoUITheme.Ivory);
            var f = TempoFrame.Create(pageRoot, "Tone " + tones[i].Item2, FrameStyle.Main, tones[i].Item1);
            Placed(f, 1275f + i * 205f, 100f, 180f, 120f);
        }

        Section("Shader iskeleti ↔ 9-slice yedeği", 1250f, 260f, 630f);
        var shaderF = TempoFrame.Create(pageRoot, "ShaderFrame", FrameStyle.Main);
        Placed(shaderF, 1275f, 320f, 280f, 150f);
        Caption(pageRoot, shaderF.IsNineSlice ? "Shader yok → 9-slice" : "SDF shader + P1/P2 yuvaları", 1275f, 476f, 280f, 14f);
        bool prev = TempoFrame.UseNineSliceFallback;
        TempoFrame.UseNineSliceFallback = true;
        var nine = TempoFrame.Create(pageRoot, "NineSliceFrame", FrameStyle.Main);
        TempoFrame.UseNineSliceFallback = prev;
        Placed(nine, 1585f, 320f, 280f, 150f);
        Caption(pageRoot, "9-slice yedeği (tek anahtar)", 1585f, 476f, 280f, 14f);

        Section("Tipografi (G01): Cinzel başlık · Inter gövde", 1250f, 520f, 630f);
        var title = TempoCanvasFactory.Text(pageRoot, TurkishCase.Upper("İki Yarı, Tek Kader · Kırık Taç Muhafızı"), TempoUITheme.FontRole.Title, 26f,
            TempoUITheme.Ivory, TextAlignmentOptions.Left, "TitleSample");
        TempoCanvasFactory.Place(title.rectTransform, 1270f, 576f, 610f, 36f);
        var glyphs = TempoCanvasFactory.Text(pageRoot, "ŞĞÜÇÖİ · şğüçöı · 0123456789 — ·×", TempoUITheme.FontRole.Title, 22f, TempoUITheme.GoldBright,
            TextAlignmentOptions.Left, "GlyphSample");
        TempoCanvasFactory.Place(glyphs.rectTransform, 1270f, 618f, 610f, 32f);
        bool staticTmp = Resources.Load<TMP_FontAsset>("Fonts/SDF/Cinzel SDF") != null;
        Caption(pageRoot, staticTmp ? "Cinzel statik TMP varlığı (Fonts/SDF) · OFL 1.1" : "Cinzel dinamik atlas (statik varlık üretilmedi) · OFL 1.1",
            1270f, 656f, 610f, 14f, TempoUITheme.TextDim, TextAlignmentOptions.Left);
        var body = TempoCanvasFactory.Text(pageRoot, "Gövde metni Inter: Kusursuz Savuşturma, Tempo'yu korur; ığüşöç İĞÜŞÖÇ 0123456789.",
            TempoUITheme.FontRole.Text, 17f, TempoUITheme.Text, TextAlignmentOptions.TopLeft, "BodySample");
        body.textWrappingMode = TextWrappingModes.Normal;
        TempoCanvasFactory.Place(body.rectTransform, 1270f, 700f, 610f, 52f);

        Section("Kompakt köşeler (22 px · tooltip ve küçük paneller)", 40f, 540f, 1180f);
        var ctones = new[] { (FrameTone.Default, "Altın"), (FrameTone.Karma, "Karma · mor"), (FrameTone.Human, "İnsan · gümüş"), (FrameTone.Demon, "İblis · kızıl") };
        for (int i = 0; i < ctones.Length; i++)
        {
            float x = 60f + i * 290f;
            var f = TempoFrame.Create(pageRoot, "Compact " + ctones[i].Item2, FrameStyle.Compact, ctones[i].Item1);
            Placed(f, x, 600f, 260f, 110f);
            Caption(f.transform, ctones[i].Item2, 0f, 44f, 260f, 16f, TempoUITheme.Ivory);
        }
        Caption(pageRoot, "Köşe, tepe, elmas, doku: Astra P1/P2 · iskelet, ışıma ve kırılma: shader (hibrit) · normal ışıma ~%50 kısıldı, güçlü ışık seçim ve olaya ayrıldı.",
            60f, 740f, 1160f, 14f, TempoUITheme.TextDim, TextAlignmentOptions.Left);
        if (UIArtSlots.IsPlaceholder(UIArtSlots.CornerCompact(UIArtSlots.CornerGold))) PlaceholderTag(pageRoot, 60f, 770f);
    }

    // ---------------------------------------------------------------- 2 dugmeler

    private void BuildButtons()
    {
        Section("Düğme türleri × etkileşim durumları", 40f, 0f, 1840f);
        var kinds = new[] { ButtonKind.Primary, ButtonKind.Secondary, ButtonKind.Critical, ButtonKind.Icon, ButtonKind.Menu };
        string[] kindNames = { "Birincil", "İkincil", "Kritik", "İkonlu", "Menü" };
        string[] labels = { "Devam Et", "Ayarlar", "Koşuyu Terk Et", "Sesi Önizle", "Oyuna Başla" };
        var states = (InteractionState[])Enum.GetValues(typeof(InteractionState));
        string[] stateNames = { "Normal", "Hover", "Klavye odağı", "Seçili", "Basılı", "Devre dışı", "Kilitli" };
        for (int s = 0; s < states.Length; s++) Caption(pageRoot, stateNames[s], 220f + s * 236f, 46f, 220f, 16f, TempoUITheme.Ivory);
        for (int k = 0; k < kinds.Length; k++)
        {
            Caption(pageRoot, kindNames[k], 30f, 92f + k * 70f, 170f, 18f, TempoUITheme.GoldBright, TextAlignmentOptions.Right);
            for (int s = 0; s < states.Length; s++)
            {
                Button b = TempoWidgets.Button(pageRoot, labels[k], kinds[k], null, 220f, 50f);
                Placed(b, 220f + s * 236f, 80f + k * 70f, 220f, 50f);
                var v = b.GetComponent<TempoSelectableVisual>();
                if (states[s] == InteractionState.Disabled) b.interactable = false;
                v.Force(states[s]);
            }
        }

        Section("Sekmeler", 40f, 450f, 880f);
        var t = TempoWidgets.TabGroup(pageRoot, new[] { "Görüntü", "Ses", "Oynanış", "Kontroller" }, 200f, 44f, 10f);
        TempoCanvasFactory.Place(t.items[0].transform.parent as RectTransform, 60f, 500f, 830f, 44f);
        t.Select(1);
        Caption(pageRoot, "Aktif sekme altın; geçiş ödül animasyonunu tekrar etmez.", 60f, 552f, 830f, 14f);

        Section("Etkileşim (canlı)", 40f, 600f, 880f);
        Button live = TempoWidgets.Button(pageRoot, "Üzerine gel / Tab ile odakla", ButtonKind.Primary, null, 380f, 52f);
        Placed(live, 60f, 650f, 380f, 52f);
        Button live2 = TempoWidgets.Button(pageRoot, "Kilitli: Mühür gerekli", ButtonKind.Secondary, null, 380f, 52f);
        Placed(live2, 470f, 650f, 380f, 52f);
        live2.GetComponent<TempoSelectableVisual>().Locked = true;
        AddTooltip(live2.gameObject, "Kilitli", "Koşul sağlanmadı: Ayaz'ın ilk mührü gerekir. Kilit simge ve metinle okunur, yalnız renkle değil.");

        Section("Kart ve liste satırları", 960f, 450f, 920f);
        var cards = new[]
        {
            ("Ham Demir", "Malzeme · Ortak", "×12", TempoWidgets.Badge.New),
            ("Annenin Kılıcı", "Kılıç · Efsanevi", "+7", TempoWidgets.Badge.Equipped),
            ("Ayaz'ın Yemini", "Yemin · Kademe II", "", TempoWidgets.Badge.Candidate),
            ("Mühürlü Kalp", "Nabız Plağı", "", TempoWidgets.Badge.Locked),
        };
        for (int i = 0; i < cards.Length; i++)
        {
            var c = TempoWidgets.Card(pageRoot, cards[i].Item1, cards[i].Item2, cards[i].Item3, cards[i].Item4, null, 440f, 80f);
            Placed(c, 980f + (i % 2) * 460f, 500f + (i / 2) * 96f, 440f, 80f);
            if (i == 2) c.Selected = true;
        }
        Caption(pageRoot, "Seçili = altın + elmas · kuşanılan = camgöbeği · kilitli = kilit + metin · ikonlar yer tutucu (baş harf).", 980f, 700f, 900f, 14f);
    }

    // ---------------------------------------------------------------- 3 bilgi

    private void BuildInfo()
    {
        Section("Tooltip ve terim bağlantıları", 40f, 0f, 900f);
        var svc = TooltipServiceFor();
        var text = TempoCanvasFactory.Text(pageRoot, "", TempoUITheme.FontRole.Text, 20f, TempoUITheme.Text, TextAlignmentOptions.TopLeft, "TermText");
        text.textWrappingMode = TextWrappingModes.Normal;
        text.richText = true;
        text.text = "Ebe'nin notu: " + TempoTermLinks.Styled("mekanik.parry", "Savuşturma") + " doğru anda yapılırsa " +
                    TempoTermLinks.Styled("mekanik.kusursuz", "Kusursuz Savuşturma") + " olur ve " + TempoTermLinks.Styled("mekanik.tempo", "Tempo") +
                    " kazandırır. (Bağlantıların üzerine gel.)";
        TempoCanvasFactory.Place(text.rectTransform, 60f, 50f, 860f, 90f);
        text.gameObject.AddComponent<TempoTermLinks>();

        var open = TooltipService.Term("mekanik.parry");
        var prevOpen = TooltipService.TermOpen;
        TooltipService.TermOpen = p => false;
        var locked = TooltipService.Term("mekanik.kusursuz");
        TooltipService.TermOpen = prevOpen;
        StaticTooltip("Açık terim", open, 60f, 160f);
        StaticTooltip("Keşfedilmemiş terim (spoiler yok)", locked, 500f, 160f);
        StaticTooltip("Eşya", new TooltipService.Content { title = "Ham Demir", body = "Dövme ve uyandırmada kullanılır. Dükkânda sınırsız stok.", footer = "Heybe: 12" }, 60f, 370f);
        StaticTooltip("Koşul", new TooltipService.Content { title = "Kilitli", body = "Bu Mühür için önce Parry ağacında 3 düğüm aç.", locked = true }, 500f, 370f);
        Caption(pageRoot, "Tek tooltip · 300 ms gecikme · fare ve klavye odağı aynı yoldan · tooltip içinde tooltip açılmaz · savaşta yalnız duraklatmada.",
            60f, 590f, 860f, 14f);
        _ = svc;

        Section("Bildirimler", 980f, 0f, 900f);
        var kinds = new[]
        {
            (TempoWidgets.ToastKind.Success, "Dövme başarılı", "Annenin Kılıcı +8"),
            (TempoWidgets.ToastKind.Resource, "Kaynak", "+3 Ham Demir"),
            (TempoWidgets.ToastKind.Failure, "Başarısız", "Yetersiz altın: 40 eksik"),
            (TempoWidgets.ToastKind.Codex, "Defter güncellendi", "Ebe'nin Defteri: Kızıl Saldırı"),
            (TempoWidgets.ToastKind.Warning, "Uyarı", "+9 üstünde seviye kaybı riski"),
            (TempoWidgets.ToastKind.NewTrial, "Yeni alıştırma", "DENE: Saptırma yankısı"),
        };
        for (int i = 0; i < kinds.Length; i++)
        {
            var f = TempoWidgets.Toast(pageRoot, kinds[i].Item1, kinds[i].Item2, kinds[i].Item3, 420f);
            Placed(f, 1000f + (i % 2) * 440f, 50f + (i / 2) * 92f, 420f, 72f);
        }

        Section("İlerleme göstergeleri", 980f, 340f, 900f);
        Caption(pageRoot, "Segmentli", 1000f, 390f, 160f, 15f, null, TextAlignmentOptions.Left);
        Placed(TempoWidgets.ProgressSegments(pageRoot, 10, 7, TempoUITheme.Cyan, 380f, 12f), 1180f, 396f, 380f, 12f);
        Caption(pageRoot, "Elmas sayaç", 1000f, 440f, 160f, 15f, null, TextAlignmentOptions.Left);
        Placed(TempoWidgets.ProgressDiamonds(pageRoot, 5, 3, TempoUITheme.Gold, 20f), 1180f, 440f, 140f, 20f);
        Caption(pageRoot, "Halka (bekleme)", 1000f, 500f, 160f, 15f, null, TextAlignmentOptions.Left);
        var ring = TempoWidgets.ProgressRing(pageRoot, 0.65f, TempoUITheme.VioletSoft, 60f);
        Placed(ring, 1180f, 480f, 60f, 60f);
        Caption(pageRoot, "Çizgi", 1000f, 570f, 160f, 15f, null, TextAlignmentOptions.Left);
        Placed(TempoWidgets.ProgressLine(pageRoot, 0.42f, TempoUITheme.GoldBright, 380f, 6f), 1180f, 578f, 380f, 6f);
        Caption(pageRoot, "Tempo kılıcı bu ailenin dışındadır (özgün bileşen, HUD sayfasında).", 1000f, 620f, 860f, 14f, null, TextAlignmentOptions.Left);
    }

    private TooltipService TooltipServiceFor() => captureCamera != null ? null : TooltipService.Instance;

    private void StaticTooltip(string caption, TooltipService.Content? content, float x, float y)
    {
        Caption(pageRoot, caption, x, y, 400f, 15f, TempoUITheme.GoldBright, TextAlignmentOptions.Left);
        var f = TempoFrame.Create(pageRoot, "TooltipSample", FrameStyle.Compact);
        Placed(f, x, y + 30f, 380f, 150f);
        TooltipService.Content c = content ?? new TooltipService.Content { title = "?", body = "Çözülemedi" };
        var t = TempoCanvasFactory.Text(f.transform, c.title, TempoUITheme.FontRole.Title, 20f, c.locked ? TempoUITheme.TextDim : TempoUITheme.GoldBright,
            TextAlignmentOptions.TopLeft, "Title");
        TempoCanvasFactory.Place(t.rectTransform, 18f, 14f, 344f, 28f);
        var b = TempoCanvasFactory.Text(f.transform, c.body, TempoUITheme.FontRole.Text, 16f, TempoUITheme.Text, TextAlignmentOptions.TopLeft, "Body");
        b.textWrappingMode = TextWrappingModes.Normal;
        TempoCanvasFactory.Place(b.rectTransform, 18f, 48f, 344f, 70f);
        if (!string.IsNullOrEmpty(c.footer))
        {
            var ft = TempoCanvasFactory.Text(f.transform, c.footer, TempoUITheme.FontRole.Text, 13f, TempoUITheme.TextDim, TextAlignmentOptions.BottomLeft, "Footer");
            TempoCanvasFactory.Place(ft.rectTransform, 18f, 120f, 344f, 20f);
        }
    }

    private static void AddTooltip(GameObject go, string title, string body)
    {
        var trg = go.AddComponent<TempoTooltipTrigger>();
        trg.content = new TooltipService.Content { title = title, body = body };
    }

    // ---------------------------------------------------------------- 4 modal

    private void BuildModals()
    {
        var specs = new[]
        {
            new TempoModal.Spec { kind = ModalKind.Standard, title = "Varsayılana dön?", body = "Bu sekmedeki ayarlar varsayılan değerlerine döner. Diğer sekmeler etkilenmez.", confirm = "Sıfırla" },
            new TempoModal.Spec { kind = ModalKind.Critical, title = "Koşuyu terk et?", body = "Ana menüye dönersen mevcut koşu sona erer. Bu işlem geri alınamaz.", confirm = "Terk Et" },
            new TempoModal.Spec { kind = ModalKind.Cost, title = "Satın al?", body = "Ham Demir · Adet: 1", confirm = "Satın Al",
                rows = { ("Mevcut altın", "500"), ("Maliyet", "−40"), ("Kalan altın", "460") } },
            new TempoModal.Spec { kind = ModalKind.Blocked, title = "Yetersiz kaynak", body = "Bu işlem için yeterli malzemen yok.", missing = "Eksik: 2 Ham Demir" },
        };
        string[] names = { "01 — Standart onay", "02 — Kritik onay (varsayılan Vazgeç)", "03 — İşlem ve maliyet", "04 — İşlem engeli" };
        for (int i = 0; i < specs.Length; i++)
        {
            float x = 120f + (i % 2) * 860f, y = (i / 2) * 300f;
            Caption(pageRoot, names[i], x, y, 560f, 18f, TempoUITheme.Ivory);
            var m = TempoModal.Preview(pageRoot, specs[i]);
            Placed(m, x, y + 34f, 560f, specs[i].kind == ModalKind.Cost ? 250f : 210f);
        }
        Caption(pageRoot, "05 — Hikâye kararı (iki aşamalı: aday → ayrı onay; Esc tüketilir)", 120f, 600f, 1700f, 18f, TempoUITheme.Ivory);
        var story = TempoModal.Preview(pageRoot, new TempoModal.Spec
        {
            kind = ModalKind.StoryDecision, title = "İki Yarı, Tek Kader", body = "Biriniz yoluna devam edecek. Diğeri ise kaderin gölgesine dönüşecek.",
            optionA = ("human", "İnsanı Seç", FrameTone.Human), optionB = ("demon", "İblisi Seç", FrameTone.Demon)
        });
        Placed(story, 510f, 634f, 900f, 250f);

        if (captureCamera == null)
        {
            Button openCritical = TempoWidgets.Button(pageRoot, "Canlı kritik onayı aç", ButtonKind.Critical, () =>
                TempoModal.Show(new TempoModal.Spec { kind = ModalKind.Critical, title = "Koşuyu terk et?", body = "Canlı deneme: varsayılan odak Vazgeç.", confirm = "Terk Et" }),
                300f, 46f);
            Placed(openCritical, 1560f, 600f, 300f, 46f);
        }
    }

    // ---------------------------------------------------------------- 5 kirilma

    private static readonly FractureLevel[] Levels = { FractureLevel.Ambient, FractureLevel.Interaction, FractureLevel.Event, FractureLevel.Cinematic };

    private void BuildFracture()
    {
        Section("Yoğunluk seviyeleri (ayar: Astral Efekt Yoğunluğu)", 40f, 0f, 1840f);
        string[] ln = { "I — Ambient", "II — Interaction", "III — Event", "IV — Cinematic" };
        for (int i = 0; i < 4; i++)
        {
            float x = 60f + i * 460f;
            Caption(pageRoot, ln[i], x, 46f, 420f, 20f, TempoUITheme.Ivory);
            var f = TempoFrame.Create(pageRoot, "Level" + i, FrameStyle.Main);
            Placed(f, x, 86f, 420f, 150f);
            UIFractureDirector.SetAmbient(f, Levels[i]);
            fractureDemo.Add(f);
            Caption(pageRoot, "Savaşta tavan: " + (i >= 2 ? "II'ye iner" : "aynı"), x, 246f, 420f, 14f);
        }

        Section("Efekt aileleri", 40f, 300f, 1840f);
        var fams = new[]
        {
            (FractureFamily.AstralCrack, "01 — Astral Kırılma"), (FractureFamily.Displacement, "02 — Displacement"),
            (FractureFamily.TemporalEcho, "03 — Zamansal Yankı"), (FractureFamily.EnergyFlow, "04 — Enerji Akışı"),
            (FractureFamily.CrystalShatter, "05 — Kristal Parçalanma"), (FractureFamily.Resonance, "06 — Rezonans")
        };
        for (int i = 0; i < fams.Length; i++)
        {
            float x = 60f + i * 305f;
            Caption(pageRoot, fams[i].Item2, x, 346f, 285f, 16f, TempoUITheme.Ivory);
            if (fams[i].Item1 == FractureFamily.TemporalEcho)
            {
                for (int e = 2; e >= 0; e--)
                {
                    var echo = TempoFrame.Create(pageRoot, "Echo" + e, FrameStyle.Sub, FrameTone.Default, e == 0);
                    Placed(echo, x + e * 14f, 384f - e * 8f, 260f, 120f);
                    echo.Graphic.color = new Color(1f, 1f, 1f, e == 0 ? 1f : 0.28f);
                }
                continue;
            }
            if (fams[i].Item1 == FractureFamily.Resonance)
            {
                var ringRoot = TempoCanvasFactory.Rect("Resonance", pageRoot);
                Placed(ringRoot, x, 384f, 270f, 130f);
                for (int r = 0; r < 3; r++)
                {
                    var ring = TempoCanvasFactory.Image(ringRoot, "Ring" + r, UIGlyphs.Get(UIGlyphs.Kind.Ring), TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.9f - r * 0.28f));
                    TempoCanvasFactory.Anchor(ring.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (60f + r * 34f));
                }
                var star = TempoCanvasFactory.Image(ringRoot, "Star", UIArtSlots.Get(UIArtSlots.StarGold), Color.white);
                TempoCanvasFactory.Anchor(star.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
                continue;
            }
            var f = TempoFrame.Create(pageRoot, "Family" + i, FrameStyle.Sub, FrameTone.Default, false);
            Placed(f, x, 384f, 270f, 120f);
            if (fams[i].Item1 == FractureFamily.EnergyFlow) f.SetStateLayers(1f, 0f, 0.6f, 0f, TempoUITheme.VioletSoft, TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.8f));
            else f.SetFracture(0.75f, fams[i].Item1 == FractureFamily.Displacement ? 1f : 0.2f, fams[i].Item1 == FractureFamily.Displacement ? 1f : 0f);
            fractureDemo.Add(f);
        }

        Section("Eğri: Başlangıç → Gelişme → Zirve → Sönüm", 40f, 560f, 1840f);
        string[] ph = { "Başlangıç", "Gelişme", "Zirve", "Sönüm" };
        float[] ts = { 0.1f, 0.3f, 0.5f, 0.8f };
        for (int i = 0; i < 4; i++)
        {
            float env = FractureBudget.Envelope(ts[i], out _);
            Caption(pageRoot, ph[i] + " (" + Mathf.RoundToInt(env * 100f) + "%)", 60f + i * 300f, 606f, 280f, 16f, TempoUITheme.Ivory);
            var f = TempoFrame.Create(pageRoot, "Phase" + i, FrameStyle.Compact, FrameTone.Default, false);
            Placed(f, 70f + i * 300f, 640f, 250f, 100f);
            f.SetFracture(env * FractureBudget.LevelStrength(FractureLevel.Event), env, env * 0.6f);
        }
        Caption(pageRoot, "Azaltılmış hareket: efekt kıpırdamaz, en fazla %25 iz kalır. Metin, yüz ve HUD telegrafı üstüne bozulma yok.",
            1280f, 640f, 580f, 15f, TempoUITheme.TextMuted, TextAlignmentOptions.TopLeft).textWrappingMode = TextWrappingModes.Normal;
        if (captureCamera == null)
        {
            Button play = TempoWidgets.Button(pageRoot, "Olay oynat (III)", ButtonKind.Icon, () => { foreach (var f in fractureDemo) UIFractureDirector.Play(f, FractureLevel.Event); }, 280f, 46f);
            Placed(play, 1280f, 720f, 280f, 46f);
        }
    }

    // ---------------------------------------------------------------- 6 HUD

    private TempoBladeMeterUI liveMeter, compareNew;
    private TempoMeterV2Layer liveLayer;
    private HeartHealthView liveHeart;
    private BossHealthBar liveBoss;
    private float liveHealth = 78f;

    /// <summary>Galeride sayac kurar (kayittan form okumaz, TempoManager'a baglanmaz). v2 = P19 forma bagli gorunum.</summary>
    private static TempoBladeMeterUI Meter(Transform parent, string name, float x, float y, float scale, bool v2, out TempoMeterV2Layer layer)
    {
        var meterRt = TempoCanvasFactory.Rect(name, parent);
        meterRt.anchorMin = meterRt.anchorMax = meterRt.pivot = new Vector2(0f, 1f);
        meterRt.anchoredPosition = new Vector2(x, -y);
        var meter = meterRt.gameObject.AddComponent<TempoBladeMeterUI>();
        meter.FollowHeroForm = false;
        meter.EnsureBuilt();
        meter.SetMeterScale(scale);
        meter.SetHealthStripVisible(false);
        layer = v2 ? TempoMeterV2Layer.Install(meter) : null;
        return meter;
    }

    private void BuildHud()
    {
        Section("Can–Tempo ölçeği (G02: A · Denge seçildi; B karşılaştırma için)", 40f, 0f, 1180f);
        var presets = new[] { HudScalePreset.Balanced, HudScalePreset.HealthForward };
        for (int i = 0; i < presets.Length; i++)
        {
            float x = 60f + i * 580f;
            Caption(pageRoot, presets[i].label + (i == 0 ? "  ← seçili" : ""), x, 46f, 560f, 17f, i == 0 ? TempoUITheme.GoldBright : TempoUITheme.TextMuted, TextAlignmentOptions.Left);
            var block = TempoCanvasFactory.Rect("HudBlock" + presets[i].id, pageRoot);
            Placed(block, x, 84f, 560f, 330f);
            var heart = HeartHealthView.Create(block, presets[i], false, false);
            heart.Root.anchoredPosition = Vector2.zero;
            heart.SetVariant(HeartVariant.KarmaDual, true);
            heart.SetValues(liveHealth, 100f);
            var meter = Meter(block, "TempoBladeMeter", 0f, heart.BlockHeight, presets[i].tempoScale, true, out _);
            meter.SetForm(TempoBladeForm.None);
            meter.PreviewState(0.62f, TempoManager.TempoTier.T1, 1f, 0f, false, 0.08f, 0.75f);
            if (i == 0) { liveHeart = heart; }
            Caption(pageRoot, "kalp/madalyon ≈ %" + Mathf.RoundToInt(presets[i].HeartToMedalRatio * 100f) + " · Tempo ölçeği " + presets[i].tempoScale.ToString("0.00"),
                x, 420f, 560f, 14f, TempoUITheme.TextDim, TextAlignmentOptions.Left);
        }

        Section("Üç form · tek HP havuzu · durum katmanları", 40f, 470f, 1180f);
        var forms = new[] { (HeartVariant.KarmaDual, 78f, HeartOverlay.None, ""), (HeartVariant.HumanBlack, 78f, HeartOverlay.None, ""),
            (HeartVariant.DemonCrimson, 24f, HeartOverlay.None, " · düşük can") };
        for (int i = 0; i < forms.Length; i++)
        {
            float y = 520f + i * 100f;
            Caption(pageRoot, HeartHealthRules.VariantLabel(forms[i].Item1) + forms[i].Item4, 60f, y + 22f, 150f, 18f, TempoUITheme.Ivory, TextAlignmentOptions.Left);
            var h = HeartHealthView.Create(pageRoot, HudScalePreset.Balanced, false, false);
            TempoCanvasFactory.Place(h.Root, 220f, y, h.Root.sizeDelta.x, h.Root.sizeDelta.y);
            h.SetVariant(forms[i].Item1, true);
            h.SetValues(forms[i].Item2, 100f);
        }
        var overlays = new[] { (HeartOverlay.Sleep, "Uyku"), (HeartOverlay.Sealed, "Mühür") };
        for (int i = 0; i < overlays.Length; i++)
        {
            var h = HeartHealthView.Create(pageRoot, HudScalePreset.HealthForward, false, false);
            TempoCanvasFactory.Place(h.Root, 700f + i * 120f, 530f, 80f, 80f);
            h.SetVariant(HeartVariant.HumanBlack, true);
            h.SetValues(60f, 100f);
            h.SetOverlay(overlays[i].Item1);
            foreach (Transform c in h.Root) if (c.name != "Medal") c.gameObject.SetActive(false);
            Caption(pageRoot, overlays[i].Item2, 690f + i * 120f, 616f, 100f, 14f, TempoUITheme.TextDim);
        }
        Caption(pageRoot, "İnsan kalbi koyu zeminde #0C0A10 disk + yuvanın gümüş konturuyla ayrışır. Can dolgusu Astra'nın gri damar dokusu, kızıl ton haritasıyla.",
            660f, 660f, 560f, 14f, TempoUITheme.TextDim, TextAlignmentOptions.TopLeft).textWrappingMode = TextWrappingModes.Normal;
        if (captureCamera == null)
            Caption(pageRoot, "Canlı: D hasar · H iyileş (A bloğu) · P boss fazı · B boss hasarı", 660f, 730f, 560f, 15f, TempoUITheme.GoldBright, TextAlignmentOptions.Left);

        Section("Boss barı · yalnız gerçek boss savaşında", 1250f, 0f, 630f);
        var bossHolder = TempoCanvasFactory.Rect("BossDemo", pageRoot);
        Placed(bossHolder, 1150f, 60f, 840f, 190f);
        var boss = BossHealthBar.Create(bossHolder, false);
        boss.SetDemo("Kırık Taç Muhafızı", 0.64f, 1, 3, true);
        boss.transform.localScale = new Vector3(0.82f, 0.82f, 1f);
        liveBoss = boss;

        Section("Normal savaş: boss barı yok", 1250f, 300f, 630f);
        var normal = TempoFrame.Create(pageRoot, "NormalCombat", FrameStyle.Sub, FrameTone.Default, false);
        Placed(normal, 1280f, 350f, 570f, 120f);
        var rule = Caption(normal.transform, "Boss yok → gizli · giriş sahnesi → gizli · boss öldü → gizli\n(BossBarRules.Visible)", 20f, 34f, 530f, 15f);
        rule.textWrappingMode = TextWrappingModes.Normal;
        TempoCanvasFactory.Place(rule.rectTransform, 20f, 30f, 530f, 60f);

        Section("Faz elmasları (P1)", 1250f, 520f, 630f);
        for (int p = 0; p < 3; p++)
        {
            var row = TempoCanvasFactory.Rect("PhaseRow" + p, pageRoot);
            Placed(row, 1300f, 570f + p * 50f, 520f, 40f);
            for (int d = 0; d < 3; d++)
            {
                PhaseDiamond st = BossBarRules.Diamond(d, p);
                string slot = st == PhaseDiamond.Active ? UIArtSlots.DiamondCrimson : st == PhaseDiamond.Cleared ? UIArtSlots.DiamondGold : UIArtSlots.DiamondViolet;
                var img = TempoCanvasFactory.Image(row, "D", UIArtSlots.Get(slot), st == PhaseDiamond.Pending ? new Color(0.45f, 0.42f, 0.5f, 0.85f) : Color.white);
                float sz = st == PhaseDiamond.Active ? 26f : 20f;
                TempoCanvasFactory.Place(img.rectTransform, d * 34f - (sz - 20f) * 0.5f, 8f - (sz - 20f) * 0.5f, sz, sz);
            }
            Caption(row, BossBarRules.PhaseLabel(p, 3), 120f, 6f, 300f, 16f, TempoUITheme.TextMuted, TextAlignmentOptions.Left);
        }
    }

    // ---------------------------------------------------------------- 8 Tempo (P19)

    private static readonly (TempoBladeForm form, string name)[] TempoForms =
        { (TempoBladeForm.None, "Karma"), (TempoBladeForm.Human, "İnsan"), (TempoBladeForm.Demon, "İblis") };

    // Galeri onizlemesi: kademe ve doluluk BAGIMSIZ secilir (esik tanimlanmaz; oyunda TempoManager belirler).
    private static readonly (float tempo, TempoManager.TempoTier tier, bool t4, float overflow, float alacak, float budget)[] TierSamples =
    {
        (0.24f, TempoManager.TempoTier.T0, false, 0f, 0f, 1f),
        (0.52f, TempoManager.TempoTier.T1, false, 0f, 0.1f, 0.75f),
        (0.80f, TempoManager.TempoTier.T2, false, 0f, 0f, 0.5f),
        (0.96f, TempoManager.TempoTier.T3, false, 0.3f, 0f, 0.2f),
        (1.00f, TempoManager.TempoTier.T3, true, 0.7f, 0f, 1f),
    };

    private int liveForm, liveTier = 2;
    private float liveTempo = 0.8f, liveOverflow, liveAlacak;
    private bool liveT4;

    private void BuildTempo()
    {
        Section("Üç form × T0–T4 (Karma A Restorasyon · İnsan B Astral İhtişam · İblis C Yaşayan Kılıç)", 40f, 0f, 1840f);
        string[] tierNames = { "T0", "T1 · alacak", "T2", "T3 · taşkın %30 · bütçe düşük", "T4 Sessiz Tutulma · taşkın %70" };
        for (int c = 0; c < 5; c++) Caption(pageRoot, tierNames[c], 230f + c * 335f, 44f, 320f, 15f, TempoUITheme.GoldBright, TextAlignmentOptions.Left);
        for (int r = 0; r < TempoForms.Length; r++)
        {
            float y = 72f + r * 120f;
            Caption(pageRoot, TempoForms[r].name, 50f, y + 18f, 170f, 20f, TempoUITheme.Ivory, TextAlignmentOptions.Left);
            Caption(pageRoot, TempoMeterV2Rules.DirectionLabel((int)TempoForms[r].form), 50f, y + 48f, 170f, 14f, TempoUITheme.TextDim, TextAlignmentOptions.Left);
            for (int c = 0; c < 5; c++)
            {
                var sm = TierSamples[c];
                var m = Meter(pageRoot, "Grid " + r + c, 230f + c * 335f, y, 0.44f, true, out _);
                m.SetForm(TempoForms[r].form);
                m.PreviewState(sm.tempo, sm.tier, 1f, sm.overflow, sm.t4, sm.alacak, sm.budget);
            }
        }

        Section("Canlı deneme · bağımsız Tempo, kademe ve Taşkın", 40f, 450f, 1060f);
        liveHeart = HeartHealthView.Create(pageRoot, HudScalePreset.Balanced, false, false);
        TempoCanvasFactory.Place(liveHeart.Root, 60f, 506f, liveHeart.Root.sizeDelta.x, liveHeart.Root.sizeDelta.y);
        liveHeart.SetVariant(HeartHealthRules.VariantFor(liveForm), true);
        liveHeart.SetValues(liveHealth, 100f);
        liveMeter = Meter(pageRoot, "LiveMeter", 60f, 506f + liveHeart.BlockHeight, 0.82f, true, out liveLayer);
        ApplyLive(true);
        var keys = Caption(pageRoot, captureCamera != null ? "Canlı tuşlar Play'de çalışır (galeri menüsü)."
            : "Q/E form geçişi · ↑/↓ kademe · ←/→ Tempo · T Taşkın · A alacak · D hasar · H iyileş · L eski/yeni · R azaltılmış hareket",
            60f, 790f, 1040f, 15f, TempoUITheme.GoldBright, TextAlignmentOptions.Left);
        keys.textWrappingMode = TextWrappingModes.Normal;
        TempoCanvasFactory.Place(keys.rectTransform, 60f, 790f, 1040f, 44f);

        Section("Eski ↔ yeni (aynı veri: Karma T2, %80, alacak)", 1140f, 450f, 740f);
        Caption(pageRoot, "Eski · 17 sprite (güvenli geri dönüş)", 1160f, 500f, 700f, 15f, TempoUITheme.TextMuted, TextAlignmentOptions.Left);
        var old = Meter(pageRoot, "CompareOld", 1160f, 528f, 0.6f, false, out _);
        old.SetForm(TempoBladeForm.None);
        old.PreviewState(0.8f, TempoManager.TempoTier.T2, 1f, 0f, false, 0.08f, 0.75f);
        Caption(pageRoot, "Yeni · P19 A Restorasyon", 1160f, 680f, 700f, 15f, TempoUITheme.GoldBright, TextAlignmentOptions.Left);
        compareNew = Meter(pageRoot, "CompareNew", 1160f, 708f, 0.6f, true, out _);
        compareNew.SetForm(TempoBladeForm.None);
        compareNew.PreviewState(0.8f, TempoManager.TempoTier.T2, 1f, 0f, false, 0.08f, 0.75f);
    }

    private void ApplyLive(bool instant)
    {
        if (liveMeter == null) return;
        liveMeter.SetForm(TempoForms[liveForm].form);
        var tier = (TempoManager.TempoTier)Mathf.Min(liveTier, 3);
        liveMeter.PreviewState(liveTempo, tier, 1f, liveOverflow, liveTier == 4, liveAlacak, 0.75f, instant);
    }

        // ---------------------------------------------------------------- 7 ekran oranlari

    /// <summary>UI-03 kabul: gercek Ayarlar paneli (gercek ayar degerleri okunur, yazilmaz; Esc ve odak yok).</summary>
    private void BuildSettingsPage(int tab)
    {
        var panel = TempoSettingsPanel.BuildPreview(pageRoot, tab);
        var rt = (RectTransform)panel.transform;
        rt.localScale = new Vector3(0.98f, 0.98f, 1f);
    }

    private void BuildLayouts()
    {
        var aspects = new[] { ("1920×1080 · 16:9", 1920f, 1080f), ("2560×1080 · 21:9", 2560f, 1080f), ("1920×1200 · 16:10", 1920f, 1200f), ("1350×1080 · 5:4", 1350f, 1080f) };
        float[] xs = { 40f, 980f, 40f, 980f };
        float[] ys = { 0f, 0f, 440f, 440f };
        for (int i = 0; i < aspects.Length; i++)
        {
            float pw = 860f, ph = 390f;
            Caption(pageRoot, aspects[i].Item1, xs[i], ys[i], pw, 17f, TempoUITheme.GoldBright, TextAlignmentOptions.Left);
            var holder = TempoCanvasFactory.Rect("Aspect " + i, pageRoot);
            Placed(holder, xs[i], ys[i] + 28f, pw, ph);
            BuildAspectPreview(holder, aspects[i].Item2, aspects[i].Item3, pw, ph);
        }
    }

    /// <summary>
    /// CanvasScaler (1920x1080, match 0.5) matematigiyle mantiksal tuval boyutunu hesaplar ve yerlesim kurallarini kucuk olcekte
    /// cizer: HUD koseleri tam genislik, paneller 16:9 guvenli cerceve icinde ortali.
    /// </summary>
    private void BuildAspectPreview(RectTransform holder, float w, float h, float pw, float ph)
    {
        float logW = Mathf.Log(w / UITokens.RefWidth, 2f), logH = Mathf.Log(h / UITokens.RefHeight, 2f);
        float scale = Mathf.Pow(2f, Mathf.Lerp(logW, logH, UITokens.MatchWidthOrHeight));
        Vector2 logical = new Vector2(w / scale, h / scale);
        float fit = Mathf.Min(pw / logical.x, ph / logical.y);

        var screen = TempoCanvasFactory.Rect("Screen", holder);
        screen.anchorMin = screen.anchorMax = screen.pivot = new Vector2(0f, 1f);
        screen.sizeDelta = logical;
        screen.localScale = new Vector3(fit, fit, 1f);
        var bg = TempoCanvasFactory.Image(screen, "Bg", null, TempoUITheme.Hex(0x131018));
        TempoCanvasFactory.Stretch(bg.rectTransform);

        // 16:9 guvenli cerceve
        float safeW = Mathf.Min(logical.x, logical.y * 16f / 9f);
        var safe = TempoCanvasFactory.Image(screen, "SafeFrame", TempoUITheme.RoundedFrame, TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.35f));
        safe.type = Image.Type.Sliced;
        TempoCanvasFactory.Anchor(safe.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(safeW, logical.y));

        // HUD: sol ust Can + Tempo
        var heart = HeartHealthView.Create(screen, HudScalePreset.Balanced, false, false);
        heart.Root.anchoredPosition = new Vector2(24f, -24f);
        heart.SetValues(78f, 100f);
        var meterBox = TempoFrame.Create(screen, "TempoSlot", FrameStyle.Bar, FrameTone.Default, false);
        TempoCanvasFactory.Place((RectTransform)meterBox.transform, 24f, 24f + heart.BlockHeight, 408f, 132f);
        Caption(meterBox.transform, "Tempo kılıcı", 0f, 50f, 408f, 22f, TempoUITheme.TextDim);

        // Boss bari ust orta
        var boss = BossHealthBar.Create(screen, false);
        boss.SetDemo("Kırık Taç Muhafızı", 0.64f, 1, 2, false);
        boss.LeftReserve = 24f + 408f;
        boss.FitTo(logical.x);

        // Alt koseler: Nabiz sol alt, Olcu alt orta, yetenek sag alt (UI-03 icerigi; burada yalniz yuva)
        Slot(screen, "Nabız", new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(280f, 140f));
        Slot(screen, "Ölçü", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(620f, 110f));
        Slot(screen, "Yetenek", new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(200f, 140f));

        // Orta modal (guvenli cerceve icinde)
        var modal = TempoFrame.Create(screen, "Modal", FrameStyle.Narrative);
        TempoCanvasFactory.Anchor((RectTransform)modal.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(Mathf.Min(900f, safeW - 120f), 300f));
        Caption(modal.transform, "Panel 16:9 güvenli çerçevede ortalanır", 0f, 130f, Mathf.Min(900f, safeW - 120f), 24f, TempoUITheme.Ivory);

        var info = TempoCanvasFactory.Text(holder, "mantıksal tuval " + Mathf.RoundToInt(logical.x) + "×" + Mathf.RoundToInt(logical.y) + " · ölçek " + scale.ToString("0.00"),
            TempoUITheme.FontRole.Text, 13f, TempoUITheme.TextDim, TextAlignmentOptions.BottomRight, "Info");
        TempoCanvasFactory.Place(info.rectTransform, pw - 360f, ph + 2f, 360f, 18f);
    }

    private void Slot(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var f = TempoFrame.Create(parent, name, FrameStyle.Sub, FrameTone.Default, false);
        var rt = (RectTransform)f.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Caption(rt, name, 0f, size.y * 0.5f - 12f, size.x, 18f, TempoUITheme.TextDim);
    }

    // ---------------------------------------------------------------- girdi

    private void Update()
    {
        if (captureCamera != null || Keyboard.current == null) return;
        var k = Keyboard.current;
        Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0, Key.Minus };
        for (int i = 0; i < keys.Length; i++)
            if (k[keys[i]].wasPressedThisFrame) tabs.Select(i);
        if (k.nKey.wasPressedThisFrame) { TempoFrame.UseNineSliceFallback = !TempoFrame.UseNineSliceFallback; Rebuild(); }
        if (k.rKey.wasPressedThisFrame) { UIFractureDirector.ReducedMotion = !UIFractureDirector.ReducedMotion; Rebuild(); return; }
        LiveKeys(k);

        // Kirilma sayfasi: aileler kendiliginden tekrar oynar (Etkilesim seviyesi)
        if (page == Page.Kirilma && UITween.Now >= nextAuto)
        {
            nextAuto = UITween.Now + 2.4f;
            for (int i = 4; i < fractureDemo.Count; i++) UIFractureDirector.Play(fractureDemo[i], FractureLevel.Interaction, FractureFamily.Displacement);
        }
    }

    /// <summary>HUD ve Tempo sayfalarinin canli deneme tuslari (yalniz galeri; oyun durumuna yazmaz).</summary>
    private void LiveKeys(Keyboard k)
    {
        if (liveHeart != null && k.dKey.wasPressedThisFrame)
        {
            liveHealth = Mathf.Max(0f, liveHealth - 17f);
            liveHeart.SetValuesAnimated(liveHealth, 100f);
            liveHeart.Flash(TempoUITheme.BloodBright, 0.35f, 0f);
        }
        if (liveHeart != null && k.hKey.wasPressedThisFrame)
        {
            liveHealth = Mathf.Min(100f, liveHealth + 20f);
            liveHeart.SetValuesAnimated(liveHealth, 100f);
            liveHeart.Flash(TempoUITheme.Hex(0xF7D9C4), 0.4f, 0f);
        }
        if (liveBoss != null && k.pKey.wasPressedThisFrame) liveBoss.DemoNextPhase();
        if (liveBoss != null && k.bKey.wasPressedThisFrame) liveBoss.DemoHit(0.08f);
        if (liveMeter == null) return;

        bool changed = false;
        if (k.qKey.wasPressedThisFrame) { liveForm = (liveForm + 2) % 3; changed = true; }
        if (k.eKey.wasPressedThisFrame) { liveForm = (liveForm + 1) % 3; changed = true; }
        if (k.upArrowKey.wasPressedThisFrame) { liveTier = Mathf.Min(4, liveTier + 1); changed = true; }
        if (k.downArrowKey.wasPressedThisFrame) { liveTier = Mathf.Max(0, liveTier - 1); changed = true; }
        if (k.rightArrowKey.wasPressedThisFrame) { liveTempo = Mathf.Min(1f, liveTempo + 0.1f); changed = true; }
        if (k.leftArrowKey.wasPressedThisFrame) { liveTempo = Mathf.Max(0f, liveTempo - 0.1f); changed = true; }
        if (k.tKey.wasPressedThisFrame) { liveOverflow = liveOverflow >= 0.95f ? 0f : liveOverflow + 0.25f; changed = true; }
        if (k.aKey.wasPressedThisFrame) { liveAlacak = liveAlacak > 0f ? 0f : 0.12f; changed = true; }
        if (k.lKey.wasPressedThisFrame)
        {
            if (liveLayer != null) { TempoMeterV2Layer.Uninstall(liveMeter, liveLayer); liveLayer = null; }
            else liveLayer = TempoMeterV2Layer.Install(liveMeter);
            changed = true;
        }
        if (!changed) return;
        if (k.qKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame) liveHeart?.SetVariant(HeartHealthRules.VariantFor(liveForm), false);
        ApplyLive(false);
    }

    private void Rebuild()
    {
        Page p = page;
        for (int i = transform.childCount - 1; i >= 0; i--) DestroySafe(transform.GetChild(i).gameObject);
        pageRoot = null;
        page = p;
        Build();
    }
}
