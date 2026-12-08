using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 3B "donan saniye" (Docs/design/donan-saniye.md). Tehdit defterini (CombatCore.Threats) izler; yeni bir tehdit ilk kez
/// uyarisini verdiginde ve isaret ekranda okunur oldugunda dunya durur (GamePause; Hub'in donmus aninin ve 3F saniye aninin
/// mor tonu). Ekran tehdidin cevresi disinda kararir; Ebe tehdidin cevresine murekkeple halka cizer, ustune durmus bir ibre
/// iner ve tek satirlik notu kartta yazilir. Ilerleme varsayilan ELLE (K59, kullanici karari 2026-12-08): an kendiliginden
/// kapanmaz; not yazilirken ilk bilincli girdi yaziyi tamamlar, sonraki ayri girdi kapatir (DonanSaniyeAkis). Ayarlardan
/// otomatik ilerleme secilirse okuma suresi dolunca da kapanir. Kapanirken ibre bir kez tik atar ve saniye
/// "cozulur": zaman kisa bir yavas akisla geri gelir (uyarinin adil suresinden bir sey eksilmedi; donus yalniz yumusar).
/// Not ayni anda defterdeki sayfaya Ebe'nin kenar notu olarak yazilir ("DEFTERE YAZILDI"), sayfa kendi "Dene"sini tasir.
/// Kurallar saf: DonanSaniyeRules. Hub'da, alistirmada, saniye aninda ve duraklatilmis oyunda calismaz.
/// </summary>
[DefaultExecutionOrder(-40)]
public class DonanSaniye : MonoBehaviour
{
    private static DonanSaniye instance;

    /// <summary>Sayilar (testler degistirebilir; varsayilan DonanSaniyeAyar.Default).</summary>
    public static DonanSaniyeAyar Ayar = DonanSaniyeAyar.Default;
    /// <summary>Su an bir an suruyor mu.</summary>
    public static bool Active => instance != null && instance.current != null;
    public static DonanSaniyeAn Current => instance != null ? instance.current : null;
    /// <summary>Son karede kuralin nerede durdugu (test ve hata ayiklama icin).</summary>
    public static string Durum { get; private set; } = "";
    /// <summary>Bu oturumda oynanan an sayisi, son an ve nasil bittigi (test okur). LastSkipped: oyuncu girdiyle kapatti.</summary>
    public static int PlayCount { get; private set; }
    public static string LastId { get; private set; }
    public static bool LastSkipped { get; private set; }
    public static float LastRealSeconds { get; private set; }
    /// <summary>Suren anin notu tamamen yazili mi ve an otomatik ilerlemeyle mi acildi (test okur).</summary>
    public static bool TextComplete => instance != null && instance.current != null
                                       && instance.akis.TextComplete(Time.unscaledTime - instance.startReal, Ayar);
    public static bool AutoAdvance => instance != null && instance.current != null && instance.autoAdvance;
    /// <summary>Bu kosuda gosterilen an sayisi (kosu tavani).</summary>
    public static int ShownThisRun => instance != null ? instance.shownThisRun : 0;
    /// <summary>Kart ve halka ekranda mi; tuval (test goruntusu kamerayla cizer).</summary>
    public static bool ViewVisible => instance != null && instance.view != null && instance.view.Visible;
    public static Canvas ViewCanvas => instance != null && instance.view != null ? instance.view.Canvas : null;
    /// <summary>
    /// Batch testleri (izole Unity) anlari yalniz -tbDonanSaniye ile gorur: diger gerileme kosularinin olculen zamanlamalari
    /// (Parry pencereleri, Ors darbeleri) bir donmayla bozulmasin. Oyuncu derlemesi batch degildir; etkisi yok.
    /// </summary>
    public static bool SuppressedInBatch { get; private set; }
    /// <summary>An basladi (kimlik) / bitti (kimlik, atlandi mi).</summary>
    public static event Action<string> Started;
    public static event Action<string, bool> Finished;

    private readonly List<ThreatRecord> open = new List<ThreatRecord>();
    private readonly Dictionary<int, EnemyBase> owners = new Dictionary<int, EnemyBase>();
    private DonanSaniyeAn current;
    private EnemyBase focus;
    private Vector2 focusPoint;
    private Transform player;
    private float startReal = -1f, lastEndReal = -1f;
    private int shownThisRun;
    private bool ticked;
    private bool menuWasOpen; // duraklatma menusu onceki karede acikti
    private bool autoAdvance;
    private readonly DonanSaniyeAkis akis = new DonanSaniyeAkis();
    private View view;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        Ayar = DonanSaniyeAyar.Default;
        PlayCount = 0;
        LastId = null;
        LastSkipped = false;
        Started = null;
        Finished = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        SuppressedInBatch = Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(), "-tbDonanSaniye") < 0;
        var go = new GameObject("DonanSaniye");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DonanSaniye>();
    }

    private void OnEnable() => SceneManager.activeSceneChanged += HandleScene;
    private void OnDisable() => SceneManager.activeSceneChanged -= HandleScene;

    private void HandleScene(Scene from, Scene to)
    {
        if (current != null) Finish(false, true);
        owners.Clear();
        // Hub'a donus kosunun bittigi andir: kosu tavani yeniden baslar.
        if (to.name == "Hub") shownThisRun = 0;
    }

    private void OnDestroy()
    {
        GamePause.Release(this);
        EscapeRouter.Pop(this);
        if (instance == this) instance = null;
    }

    // ---------------------------------------------------------------- izleme

    private void Update()
    {
        if (current != null)
        {
            Tick();
            return;
        }
        if (!CanWatch()) return;
        Durum = "izliyor";
        TempoPediaSaveState s = TempoPediaBook.State;
        SaveData d = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        float since = lastEndReal < 0f ? -1f : Time.unscaledTime - lastEndReal;
        if (!DonanSaniyeRules.Eligible(true, s, Ayar, d != null ? d.totalRunsPlayed : 0, shownThisRun, since)) { Durum = "uygun degil"; return; }

        open.Clear();
        CombatCore.Threats.CollectOpen(open);
        if (open.Count == 0) { Durum = "tehdit yok"; return; }
        Durum = "tehdit " + open.Count;
        owners.Clear();
        IReadOnlyList<EnemyBase> live = EnemyBase.ActiveEnemies;
        for (int i = 0; i < live.Count; i++)
            if (live[i] != null && live[i].IsAlive) owners[ThreatBridge.EntityId(live[i])] = live[i];

        float now = CombatCore.Now;
        foreach (ThreatRecord r in open)
        {
            if (r == null || !owners.TryGetValue(r.info.ownerId, out EnemyBase owner)) { Durum += " sahipsiz"; continue; }
            string key = TempoPediaBook.KeyOf(owner);
            if (key == null) { Durum += " anahtarsiz"; continue; } // kukla, yanki, verisiz
            var t = new DonanSaniyeTehdit
            {
                ownerKey = key,
                parryable = r.info.parryable,
                projectile = r.info.isProjectile,
                area = r.info.weight == ThreatWeight.Area,
                sealedElite = EliteSeal.Of(owner) != null,
                age = now - r.issuedAt,
                timeToHit = r.hitAt - now,
            };
            DonanSaniyeAn known = DonanSaniyeRules.KnownMatch(DonanSaniyeRules.Anlar, t, s, Ayar);
            if (known != null)
            {
                // K60: oyuncu bu tehdide dogru karsiligi dovuste zaten verdi (oldurme sayisi degil). An gosterilmeden
                // kapanir, defter notu sessizce yazilir.
                TempoPediaBook.Write(st => DonanSaniyeRules.MarkKnown(st, known), false);
                continue;
            }
            DonanSaniyeAn a = DonanSaniyeRules.Pick(DonanSaniyeRules.Anlar, t, s, Ayar);
            if (a == null) { Durum += " " + key + (t.parryable ? "/p" : "/k") + ":an yok"; continue; }
            if (!DonanSaniyeRules.Ready(t, Ayar)) { Durum += " " + a.id + ":erken/gec"; continue; }
            Begin(a, owner);
            return;
        }
    }

    private static bool CanWatch()
    {
        if (!TempoSettings.DonanSaniye || SuppressedInBatch) { Durum = "kapali"; return false; }
        if (TempoPediaBook.InHub || TempoPediaTrials.Active || SecondMoment.Active) { Durum = "hub/deneme/saniye"; return false; }
        if (GamePause.IsPaused || EscapeRouter.HasOpenPanel || Time.timeScale <= 0f) { Durum = "durakli/panel"; return false; }
        if (CombatCore.Threats == null) { Durum = "defter yok"; return false; }
        return true;
    }

    // ---------------------------------------------------------------- an

    /// <summary>Test icin: verilen ani verilen dusmanin uzerinde hemen baslatir (kurallar ve tavanlar atlanir).</summary>
    public static bool PlayForTest(string id, EnemyBase owner)
    {
        DonanSaniyeAn a = DonanSaniyeRules.Get(id);
        if (instance == null || a == null || instance.current != null) return false;
        instance.Begin(a, owner);
        return true;
    }

    /// <summary>Suren ani hemen kapatir (Esc ile ayni yol; yazinin tamamlanmasi beklenmez).</summary>
    public static void Skip()
    {
        if (instance != null && instance.current != null) instance.Finish(true, false);
    }

    private void Begin(DonanSaniyeAn a, EnemyBase owner)
    {
        current = a;
        focus = owner;
        focusPoint = owner != null ? (Vector2)owner.transform.position : Vector2.zero;
        PlayerCombat pc = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
        player = pc != null ? pc.transform : null;
        startReal = Time.unscaledTime;
        ticked = false;
        menuWasOpen = false;
        autoAdvance = TempoSettings.DonanSaniyeOtomatik;
        akis.Reset();
        PlayCount++;
        LastId = a.id;
        GamePause.Hold(this);
        EscapeRouter.Push(this, () => Finish(true, false));
        if (view == null) view = new View(transform);
        view.Show(a);
        AudioManager.Play(AudioEventId.BossSecondFreeze, gameObject, null, 0.8f);
        Started?.Invoke(a.id);
        Tick();
    }

    private void Tick()
    {
        // Duraklatma menusu anin ustune acildiysa (odak kaybi) anin saati durur: yazi ve otomatik sure menunun arkasinda
        // ilerlemez (K59: otomatik kipte okunabilir sure korunur).
        bool menuOpen = PauseManager.Instance != null && PauseManager.Instance.IsMenuOpen;
        if (menuOpen) startReal += Time.unscaledDeltaTime;
        float t = Time.unscaledTime - startReal;
        float hold = DonanSaniyeRules.AutoHold(Ayar);
        // Saniye anina (boss) yol ver: iki donma ust uste binmez.
        if (SecondMoment.Active) { Finish(false, true); return; }
        // K59: ilk bilincli girdi yaziyi tamamlar, sonraki ayri girdi kapatir; sure yalniz otomatik ilerlemede dolar.
        // Menudeki tiklama ve menuyu kapatan basis (ayni karede gelir) anin devam girdisi sayilmaz.
        DonanSaniyeAdim adim = akis.Step(t, !menuOpen && !menuWasOpen && AnyPress(), autoAdvance, Ayar);
        menuWasOpen = menuOpen;
        if (adim == DonanSaniyeAdim.Kapat) { Finish(true, false); return; }
        if (autoAdvance && !ticked && t >= hold - 0.25f)
        {
            ticked = true;
            AudioManager.Play(AudioEventId.BossClockTick, gameObject, null, 0.7f);
        }
        if (focus != null) focusPoint = focus.transform.position;
        Vector3 threatScreen = IsoView.GameplayToScreen(focusPoint, 0.9f);
        bool textDone = akis.TextComplete(t, Ayar);
        view.Draw(autoAdvance ? Mathf.Clamp01(t / hold) : 0f, t, ticked, threatScreen,
            player != null ? IsoView.GameplayToScreen(player.position, 0.9f) : threatScreen,
            textDone ? 1f : DonanSaniyeRules.TypeProgress(t, Ayar), autoAdvance, textDone);
        if (adim == DonanSaniyeAdim.SureDoldu) Finish(false, false);
    }

    /// <summary>
    /// Bu karede YENI basilan bir devam girdisi var mi. Tus bazinda bakilir: basili tutulan tus (an acilirken basili
    /// saldiri ya da yurume tusu) sayilmaz, birakilip yeniden basilmasi gerekir; baska bir tus basiliyken gelen yeni basis
    /// sayilir. Esc buraya girmez (EscapeRouter ani hemen kapatir).
    /// </summary>
    private static bool AnyPress()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            foreach (UnityEngine.InputSystem.Controls.KeyControl k in kb.allKeys)
                if (k != null && k.keyCode != Key.Escape && k.wasPressedThisFrame) return true;
        }
        Mouse m = Mouse.current;
        if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
        Gamepad g = Gamepad.current;
        if (g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame
                          || g.buttonNorth.wasPressedThisFrame || g.startButton.wasPressedThisFrame)) return true;
        return false;
    }

    /// <param name="skipped">Oyuncu girdiyle kapatti (devam girdisi ya da Esc); false: otomatik sure doldu ya da sessiz kapanis.</param>
    /// <param name="silent">Sahne degisti / boss ani geldi: cozulme yok, duyuru yok (an yine yazilir).</param>
    private void Finish(bool skipped, bool silent)
    {
        DonanSaniyeAn a = current;
        if (a == null) return;
        current = null;
        focus = null;
        LastSkipped = skipped;
        LastRealSeconds = Time.unscaledTime - startReal;
        lastEndReal = Time.unscaledTime;
        shownThisRun++;
        view?.Hide();
        EscapeRouter.Pop(this);
        GamePause.Release(this);
        if (!silent)
        {
            if (!ticked) AudioManager.Play(AudioEventId.BossClockTick, gameObject, null, 0.7f);
            // Cozulme: saniye bir anda degil, iki basamakta geri akar (0,3 sonra 0,6 hiz; toplam 0,6 gercek saniye).
            HitStopManager hs = HitStopManager.EnsureInstance();
            if (hs != null)
            {
                hs.RequestSlowMotion(0.3f, 0.3f);
                hs.RequestSlowMotion(0.6f, 0.6f);
            }
        }
        TempoPediaBook.Write(st => DonanSaniyeRules.MarkShown(st, a), !silent);
        Finished?.Invoke(a.id, skipped);
    }

    // ---------------------------------------------------------------- gorunum

    /// <summary>
    /// Calisma aninda kurulan katman (sahne dosyasi yok). Mor ton tehdidin cevresinde bir mercek birakir; murekkep halkasi
    /// tehdidi cevreler ve yazilir gibi dolar; halkanin tepesinde 3F saniye anindaki durmus ibre; kart tehdidin bos yaninda.
    /// </summary>
    private sealed class View
    {
        // 3F SecondMoment ile ayni ton (Hub'in donmus ani): koyu mor, yari saydam.
        private static readonly Color Tint = new Color(0.16f, 0.09f, 0.34f, 0.58f);
        private static readonly Color Ink = new Color(0.78f, 0.66f, 1f, 0.95f);
        private static readonly Color Ivory = new Color(0.96f, 0.93f, 0.86f, 1f);
        private const float LensSize = 5200f;     // mercek dokusunun boyu (referans 1920x1080 tuval birimi)
        private const float RingSize = 250f;
        private static readonly Vector2 CardSize = new Vector2(660f, 168f);

        private readonly GameObject root;
        public readonly Canvas Canvas;
        public bool Visible => root != null && root.activeSelf;
        private readonly RectTransform canvasRect, lens, ring, ring2, hand, leader, card;
        private readonly Image lensImg, ringImg, ring2Img, handImg, leaderImg, cardImg, timer;
        private readonly TMP_Text title, line, hint;
        private static Texture2D lensTex, ringTex;

        public View(Transform parent)
        {
            var canvasGo = new GameObject("DonanSaniyeCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(parent, false);
            Canvas canvas = Canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 205; // saniye aninin (210) ve hikaye panelinin altinda, HUD'un ustunde
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect = (RectTransform)canvasGo.transform;

            root = new GameObject("Root", typeof(RectTransform));
            root.transform.SetParent(canvasGo.transform, false);
            Stretch((RectTransform)root.transform);

            lens = NewRect("Mercek", root.transform, new Vector2(LensSize, LensSize));
            lensImg = lens.gameObject.AddComponent<Image>();
            lensImg.sprite = Sprite.Create(LensTexture(), new Rect(0, 0, 512, 512), new Vector2(0.5f, 0.5f));

            ring2 = NewRect("Halka2", root.transform, new Vector2(RingSize * 1.09f, RingSize * 1.09f));
            ring2Img = RingImage(ring2);
            ring = NewRect("Halka", root.transform, new Vector2(RingSize, RingSize));
            ringImg = RingImage(ring);

            hand = NewRect("Ibre", root.transform, new Vector2(5f, 74f));
            hand.pivot = new Vector2(0.5f, 0f);
            handImg = hand.gameObject.AddComponent<Image>();
            handImg.raycastTarget = false;

            leader = NewRect("Cizgi", root.transform, new Vector2(10f, 2.5f));
            leader.pivot = new Vector2(0f, 0.5f);
            leaderImg = leader.gameObject.AddComponent<Image>();
            leaderImg.raycastTarget = false;

            card = NewRect("Kart", root.transform, CardSize);
            cardImg = card.gameObject.AddComponent<Image>();
            cardImg.sprite = TempoUITheme.RoundedBox;
            cardImg.type = Image.Type.Sliced;
            cardImg.raycastTarget = false;

            title = CardText("Baslik", 15f, TempoUITheme.FontRole.Heading, TempoUITheme.VioletSoft, new Vector2(26f, -16f), new Vector2(608f, 22f));
            title.characterSpacing = 6f;
            line = CardText("Not", 27f, TempoUITheme.FontRole.Body, Ivory, new Vector2(26f, -44f), new Vector2(608f, 78f));
            line.fontStyle = FontStyles.Italic;
            line.textWrappingMode = TextWrappingModes.Normal;
            hint = CardText("Ipucu", 13f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim, new Vector2(26f, -132f), new Vector2(608f, 20f));
            hint.text = "Bir tuşa bas: devam  ·  Deftere yazıldı  ·  Ayarlar → Donan saniye";

            RectTransform bar = NewRect("Sure", card, new Vector2(608f, 2f));
            bar.anchorMin = bar.anchorMax = new Vector2(0f, 0f);
            bar.pivot = new Vector2(0f, 0f);
            bar.anchoredPosition = new Vector2(26f, 10f);
            timer = bar.gameObject.AddComponent<Image>();
            timer.raycastTarget = false;
            timer.type = Image.Type.Filled;
            timer.fillMethod = Image.FillMethod.Horizontal;
            timer.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            root.SetActive(false);
        }

        public void Show(DonanSaniyeAn a)
        {
            title.text = "DONAN SANİYE  ·  " + a.title.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            line.text = a.line;
            line.maxVisibleCharacters = 0;
            root.SetActive(true);
        }

        public void Hide() => root.SetActive(false);

        /// <param name="k">0..1 otomatik surenin ilerlemesi (elle ilerlemede hep 0: an kendiliginden sonmez).</param>
        /// <param name="t">gercek saniye.</param>
        /// <param name="typed">0..1 notun yazilan orani (girdiyle tamamlandiysa 1).</param>
        /// <param name="auto">Otomatik ilerleme: sure cizgisi gorunur.</param>
        /// <param name="textDone">Not tamamen yazili: elle ilerlemede ipucu satiri nabiz gibi atar (an oyuncuyu bekliyor).</param>
        public void Draw(float k, float t, bool ticked, Vector3 screen, Vector3 playerScreen, float typed, bool auto, bool textDone)
        {
            float fadeIn = Mathf.Clamp01(t / 0.14f), fadeOut = Mathf.Clamp01((1f - k) / 0.06f);
            float a = Mathf.Min(fadeIn, fadeOut);
            Vector2 local = Vector2.zero;
            Camera uiCam = Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : Canvas.worldCamera; // test goruntusu
            if (screen.z >= 0f) RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, uiCam, out local);
            Vector2 playerLocal = local;
            if (playerScreen.z >= 0f) RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, playerScreen, uiCam, out playerLocal);
            Vector2 size = canvasRect.rect.size;

            lens.anchoredPosition = local;
            // Mercek once genis acilir, sonra tehdide kapanir (goz oraya gider).
            float close = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.35f));
            lens.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, close);
            lensImg.color = new Color(Tint.r, Tint.g, Tint.b, Tint.a * a);

            // Murekkep halkasi yazilir gibi dolar; ikinci halka biraz geriden ve egik (elle cizilmis iz).
            ring.anchoredPosition = ring2.anchoredPosition = local;
            ringImg.fillAmount = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.08f) / 0.4f));
            ring2Img.fillAmount = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.2f) / 0.5f));
            ring2.localRotation = Quaternion.Euler(0f, 0f, 17f);
            ringImg.color = new Color(Ink.r, Ink.g, Ink.b, Ink.a * a);
            ring2Img.color = new Color(Ink.r, Ink.g, Ink.b, 0.4f * a);

            // Durmus ibre (3F): halkanin tepesinden cikar; sonda bir saniye ilerler.
            hand.anchoredPosition = local + new Vector2(0f, RingSize * 0.5f - 8f);
            hand.localRotation = Quaternion.Euler(0f, 0f, ticked ? -12f : -6f);
            handImg.color = new Color(Ivory.r, Ivory.g, Ivory.b, 0.85f * a);

            // Kart: tehdidi de oyuncuyu da ortmeyen ilk yerde (saf kural); cizgi halkadan karta.
            DonanSaniyeRules.CardAnchor(local.x / size.x + 0.5f, local.y / size.y + 0.5f, playerLocal.x / size.x + 0.5f,
                playerLocal.y / size.y + 0.5f, CardSize.x / size.x, CardSize.y / size.y, (RingSize * 0.5f + 10f) / size.x,
                (RingSize * 0.5f + 10f) / size.y, 60f / size.x, out float cx, out float cy);
            Vector2 cardPos = new Vector2((cx - 0.5f) * size.x, (cy - 0.5f) * size.y);
            card.anchoredPosition = cardPos + new Vector2(0f, (1f - fadeIn) * -14f);
            cardImg.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.8f * a);
            // Cizgi kartin halkaya en yakin noktasina gider (kart yanda, altta ya da ustte olabilir).
            Vector2 edge = new Vector2(Mathf.Clamp(local.x, cardPos.x - CardSize.x * 0.5f, cardPos.x + CardSize.x * 0.5f),
                Mathf.Clamp(local.y, cardPos.y - CardSize.y * 0.5f, cardPos.y + CardSize.y * 0.5f));
            Vector2 from = local + (edge - local).normalized * (RingSize * 0.5f + 6f);
            Vector2 d = edge - from;
            leader.anchoredPosition = from;
            leader.sizeDelta = new Vector2(Mathf.Max(0f, d.magnitude) * Mathf.Clamp01((t - 0.3f) / 0.2f), 2.5f);
            leader.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            leaderImg.color = new Color(Ink.r, Ink.g, Ink.b, 0.8f * a);

            title.alpha = a;
            // Elle ilerlemede sure cizgisi yok; an oyuncuyu beklerken ipucu hafifce atar ki donmus ekran "takildi" sanilmasin.
            float wait = !auto && textDone ? 0.72f + 0.28f * Mathf.Sin(t * 4f) : 0.85f;
            hint.alpha = wait * a * Mathf.Clamp01((t - 0.6f) / 0.3f);
            line.alpha = a;
            // Not murekkeple yazilir gibi harf harf (0,55 sn); ilk bilincli girdi yaziyi tamamlar (K59).
            line.maxVisibleCharacters = Mathf.CeilToInt(line.text.Length * Mathf.Clamp01(typed));
            timer.fillAmount = auto ? 1f - k : 0f;
            timer.color = new Color(Ink.r, Ink.g, Ink.b, 0.55f * a);
        }

        private TMP_Text CardText(string name, float size, TempoUITheme.FontRole role, Color color, Vector2 at, Vector2 wh)
        {
            RectTransform rt = NewRect(name, card, wh);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = at;
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            TempoUITheme.StyleText(t, role, color);
            t.fontSize = size;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        private static Image RingImage(RectTransform rt)
        {
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = Sprite.Create(RingTexture(), new Rect(0, 0, 256, 256), new Vector2(0.5f, 0.5f));
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            img.raycastTarget = false;
            return img;
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            return rt;
        }

        private static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
        }

        /// <summary>Ortasi saydam, disi dolu yumusak mercek (yaricap dokunun ~%3'u: 1080p'de ~160 px).</summary>
        private static Texture2D LensTexture()
        {
            if (lensTex != null) return lensTex;
            const int n = 512;
            lensTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DonanSaniyeMercek" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float v = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, 0.075f, r));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(v * 255f));
                }
            lensTex.SetPixels32(px);
            lensTex.Apply();
            return lensTex;
        }

        /// <summary>Murekkep halkasi: kenari hafif titrek, kalinligi degisen tek cizgi.</summary>
        private static Texture2D RingTexture()
        {
            if (ringTex != null) return ringTex;
            const int n = 256;
            ringTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DonanSaniyeHalka" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float mid = 0.455f + 0.008f * Mathf.Sin(ang * 3f + 0.7f);
                    float w = 0.014f + 0.008f * (0.5f + 0.5f * Mathf.Sin(ang * 2f));
                    float v = Mathf.Clamp01(1f - Mathf.Abs(r - mid) / w);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.SmoothStep(0f, 1f, v) * 255f));
                }
            ringTex.SetPixels32(px);
            ringTex.Apply();
            return ringTex;
        }
    }
}
