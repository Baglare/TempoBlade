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
    /// Calisma aninda kurulan katman (UI-04, R12; sahne dosyasi yok). Mor perde tehdidin cevresinde bir goz birakir, altin
    /// P36 mercek o goze kapanir; mor kenarli kart tehdidin bos yaninda durur ve mercege ince bir cizgiyle baglanir.
    /// </summary>
    private sealed class View
    {
        // 3F SecondMoment ile ayni ton (Hub'in donmus ani): koyu mor, yari saydam.
        private static readonly Color Tint = new Color(0.16f, 0.09f, 0.34f, 0.62f);
        private const float VeilSize = 5200f;    // perde dokusunun boyu (referans 1920x1080 tuval birimi)
        private const float LensSize = 470f;     // p36_lens; ic acikligi genisliginin ~%33 yaricapi (155 birim)
        private const float LensRadius = 196f;   // altin halkanin dis yaricapi
        private static readonly Vector2 CardSize = new Vector2(640f, 212f);

        private readonly GameObject root;
        public readonly Canvas Canvas;
        public bool Visible => root != null && root.activeSelf;
        private readonly RectTransform canvasRect, veil, lens, leader, card;
        private readonly Image veilImg, lensImg, leaderImg, timer;
        private readonly CanvasGroup cardGroup;
        private readonly TextMeshProUGUI title, line, hint;
        private static Texture2D veilTex;

        public View(Transform parent)
        {
            Canvas = TempoCanvasFactory.Create("DonanSaniyeCanvas", UILayers.DonanSaniye, parent); // hikaye panelinin altinda, HUD'un ustunde
            canvasRect = (RectTransform)Canvas.transform;
            root = TempoCanvasFactory.Rect("Root", canvasRect).gameObject;
            TempoCanvasFactory.Stretch((RectTransform)root.transform);

            veilImg = TempoCanvasFactory.Image(root.transform, "Perde", Sprite.Create(VeilTexture(), new Rect(0, 0, 512, 512), new Vector2(0.5f, 0.5f)), Tint);
            veil = Center(veilImg.rectTransform, new Vector2(VeilSize, VeilSize));
            lensImg = TempoCanvasFactory.Image(root.transform, "Mercek", UIScreenArt.Get("p36_lens"), Color.white);
            lens = Center(lensImg.rectTransform, new Vector2(LensSize, LensSize));
            leaderImg = TempoCanvasFactory.Image(root.transform, "Cizgi", null, TempoUITheme.Gold);
            leader = Center(leaderImg.rectTransform, new Vector2(10f, 2f));
            leader.pivot = new Vector2(0f, 0.5f);

            TempoFrame frame = TempoFrame.Create(root.transform, "Kart", FrameStyle.Plate, FrameTone.Default, true);
            KosuKit.Tint(frame, TempoUITheme.VioletSoft);
            card = Center((RectTransform)frame.transform, CardSize);
            cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            cardGroup.blocksRaycasts = cardGroup.interactable = false; // an, herhangi bir bilincli girdiyle ilerler
            KosuKit.Title(card, "Donan saniye", 38f, 24f, 460f, 18f, TempoUITheme.Gold).characterSpacing = 8f;
            title = KosuKit.Name(card, "", 38f, 50f, 470f, 28f, TempoUITheme.Ivory);
            line = KosuKit.Text(card, "", 38f, 92f, 564f, 76f, 24f, TempoUITheme.Ivory);
            line.enableAutoSizing = true;
            line.fontSizeMax = 24f;
            line.fontSizeMin = 18f;
            hint = KosuKit.Text(card, "Bir tuşa bas: devam  ·  Deftere yazıldı  ·  Ayarlar → Donan saniye", 38f, 172f, 564f, 24f, 16f, KosuKit.Soft);
            KosuKit.Pic(card, UIScreenArt.Get("p35_quill"), 530f, -22f, 110f, 110f).gameObject.name = "Quill";

            timer = TempoCanvasFactory.Image(card, "Sure", TempoCanvasFactory.WhiteSprite, TempoUITheme.VioletSoft);
            TempoCanvasFactory.Place(timer.rectTransform, 38f, 200f, 564f, 2f);
            timer.type = Image.Type.Filled;
            timer.fillMethod = Image.FillMethod.Horizontal;
            root.SetActive(false);
        }

        public void Show(DonanSaniyeAn a)
        {
            title.text = a.title;
            line.text = a.line;
            line.maxVisibleCharacters = 0;
            root.SetActive(true);
        }

        public void Hide() => root.SetActive(false);

        /// <param name="k">0..1 otomatik surenin ilerlemesi (elle ilerlemede hep 0: an kendiliginden sonmez).</param>
        /// <param name="t">gercek saniye.</param>
        /// <param name="ticked">3F saniyesi ilerledi: mercek bir adim doner.</param>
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

            // Perde ve mercek birlikte genis acilir, sonra tehdide kapanir (goz oraya gider).
            veil.anchoredPosition = lens.anchoredPosition = local;
            float close = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.35f));
            veil.localScale = lens.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, close);
            veilImg.color = TempoUITheme.WithAlpha(Tint, Tint.a * a);
            lensImg.color = new Color(1f, 1f, 1f, a * close);
            lens.localRotation = Quaternion.Euler(0f, 0f, ticked ? -6f : 0f);

            // Kart: tehdidi de oyuncuyu da ortmeyen ilk yerde (saf kural); cizgi mercekten karta.
            DonanSaniyeRules.CardAnchor(local.x / size.x + 0.5f, local.y / size.y + 0.5f, playerLocal.x / size.x + 0.5f,
                playerLocal.y / size.y + 0.5f, CardSize.x / size.x, CardSize.y / size.y, LensRadius / size.x,
                LensRadius / size.y, 50f / size.x, out float cx, out float cy);
            Vector2 cardPos = new Vector2((cx - 0.5f) * size.x, (cy - 0.5f) * size.y);
            card.anchoredPosition = cardPos + new Vector2(0f, (1f - fadeIn) * -14f);
            cardGroup.alpha = a;
            // Cizgi kartin mercege en yakin noktasina gider (kart yanda, altta ya da ustte olabilir).
            Vector2 edge = new Vector2(Mathf.Clamp(local.x, cardPos.x - CardSize.x * 0.5f, cardPos.x + CardSize.x * 0.5f),
                Mathf.Clamp(local.y, cardPos.y - CardSize.y * 0.5f, cardPos.y + CardSize.y * 0.5f));
            Vector2 from = local + (edge - local).normalized * LensRadius;
            Vector2 d = edge - from;
            leader.anchoredPosition = from;
            leader.sizeDelta = new Vector2(Mathf.Max(0f, d.magnitude) * Mathf.Clamp01((t - 0.3f) / 0.2f), 2f);
            leader.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            leaderImg.color = TempoUITheme.WithAlpha(TempoUITheme.Gold, 0.85f * a);

            // Elle ilerlemede sure cizgisi yok; an oyuncuyu beklerken ipucu hafifce atar ki donmus ekran "takildi" sanilmasin.
            float wait = !auto && textDone ? 0.72f + 0.28f * Mathf.Sin(t * 4f) : 0.85f;
            hint.alpha = wait * Mathf.Clamp01((t - 0.6f) / 0.3f);
            // Not murekkeple yazilir gibi harf harf (0,55 sn); ilk bilincli girdi yaziyi tamamlar (K59).
            line.maxVisibleCharacters = Mathf.CeilToInt(line.text.Length * Mathf.Clamp01(typed));
            timer.fillAmount = auto ? 1f - k : 0f;
        }

        private static RectTransform Center(RectTransform rt, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Ortasi saydam perde: gecis altin halkanin altinda kalir (ic yaricap ~150, dis ~185 birim).</summary>
        private static Texture2D VeilTexture()
        {
            if (veilTex != null) return veilTex;
            const int n = 512;
            veilTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DonanSaniyePerde" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float v = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.0285f, 0.0355f, Mathf.Sqrt(dx * dx + dy * dy)));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(v * 255f));
                }
            veilTex.SetPixels32(px);
            veilTex.Apply();
            return veilTex;
        }
    }
}
