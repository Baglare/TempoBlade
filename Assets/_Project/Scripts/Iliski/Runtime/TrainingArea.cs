using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Ayaz'in Egitim Alani (3C, yazi-masasi-2 §1.3). Hub'da Ayaz'in yaninda bir halka; etkilesim egitimi baslatir/birakir.
/// Bir yanki (Enemy_Melee'nin hasarsiz, yavaslatilmis kopyasi; TempoPediaTrials ile ayni yol) Heroine'in saldiri formlarini
/// sirayla oynar: formun araligi yankinin saldiri araligidir. Her Parry ya da kacis (Clash kazanci dahil) siradaki formu acar
/// ve formu kayda yazar (IliskiRules.LearnForm); vurulursan ayni form tekrarlar, temiz seri sifirlanir. Sekiz form art arda
/// temiz giderse Ayaz'in "Sozunu kestin" kirginligi biter. Formlar IHeroineFormChain'den gelir: Heroine faz 3'un (3F) Dokuz Ay
/// zinciriyle ayni veri (HeroineForms.Current).
/// </summary>
public class TrainingArea : MonoBehaviour
{
    public const string EchoAsset = "Enemy_Melee";
    public const float EchoSpeedScale = 0.6f;
    public const float GapPadding = 0.6f;
    public const float Radius = 1.4f;

    private static TrainingArea instance;
    private static Sprite ringSprite;

    public static bool Running => instance != null && instance.session != null;
    public static TrainingSession Session => instance != null ? instance.session : null;
    public static EnemyBase Echo => instance != null ? instance.echo : null;
    public static HeroineFormInfo CurrentForm => instance != null && instance.session != null && !instance.session.Finished
        ? HeroineForms.AttackForm(HeroineForms.Current, instance.session.formIndex) : default;

    /// <summary>Hub'da saldiri tusunun vurdugu alan: halka ve yankinin dogdugu yer (merkezden).</summary>
    public const float AttackRadius = 2.4f;

    /// <summary>
    /// Hub saldiri tusu kurali (kullanici karari 2026-12-05): Hub'da saldiri tusu yalniz Egitim Alani halkasinda vurur.
    /// Hub oyun durumu Menu'dur ve dovus girdisini (saldiri, Parry, Dash) zaten kapatir; oyuncu halkaya girince durum
    /// Gameplay'e gecer, cikinca Menu'ye doner. Hub disinda her zaman serbest.
    /// </summary>
    public static bool AttackAllowed(Vector2 at)
    {
        if (SceneManager.GetActiveScene().name != IliskiService.HubScene) return true;
        return instance != null && Vector2.Distance(at, instance.transform.position) <= AttackRadius;
    }

    private bool combatOpened;
    private bool gateArmed;
    private Transform playerTransform;

    /// <summary>
    /// Halkada dovus girdisini acar, cikinca Hub'in Menu durumunu geri koyar (yalniz kendi actigini kapatir). Kapi yalniz
    /// oyuncu halkaya disaridan YURUYUNCE acilir: Hub'a halkanin icinde dogmak (eski Hub dogus noktasi halkaya 1,6 birim) ya da
    /// Ayaz yerine otururken halkanin oyuncunun ustune kaymasi dovus durumunu acmaz (entegrasyon bulgusu 2026-12-05).
    /// </summary>
    private void UpdateCombatGate(bool ringMoved)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        if (playerTransform == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) return;
            playerTransform = p.transform;
        }
        bool inside = Vector2.Distance(playerTransform.position, transform.position) <= AttackRadius;
        if (!inside) gateArmed = true;
        else if (ringMoved && !combatOpened) gateArmed = false;
        if (inside && gateArmed && !combatOpened && gm.CurrentState == GameManager.GameState.Menu)
        {
            gm.SetState(GameManager.GameState.Gameplay);
            combatOpened = true;
        }
        else if (!inside && combatOpened)
        {
            combatOpened = false;
            if (gm.CurrentState == GameManager.GameState.Gameplay) gm.SetState(GameManager.GameState.Menu);
        }
    }

    public static bool IsTrainingEcho(EnemyBase e) => e != null && e.GetComponent<TrainingEchoMark>() != null;

    private TrainingSession session;
    private EnemyBase echo;
    private EnemySO echoData;
    // Bu egitimde kurulan butun yankilarin kimlikleri (olup yeniden kurulanlar dahil). Dene alistirmasi egitim surerken
    // baslatilabildigi icin Hub'da iki yanki durabilir: yalniz kendi yankimizin olgulari formu ilerletir (K63'un aynasi).
    private readonly HashSet<int> echoIds = new HashSet<int>();
    private readonly List<int> otherIds = new List<int>();
    private CombatFactBus bus;
    private SpriteRenderer ring;
    private GameObject hud;
    private TMP_Text hudTitle, hudForm, hudSentence, hudCount;
    private bool finishing;

    // ---------------------------------------------------------------- istasyon

    public static void SpawnStation(Scene scene)
    {
        if (instance != null) return;
        var go = new GameObject("EgitimAlani");
        SceneManager.MoveGameObjectToScene(go, scene);
        instance = go.AddComponent<TrainingArea>();
        var interact = go.AddComponent<HubInteractable>();
        interact.interactionType = HubInteractable.InteractionType.OpenTraining;
        interact.interactionRadius = Radius;
        instance.PlaceNearAyaz();
    }

    private void PlaceNearAyaz()
    {
        HubNpc ayaz = HubNpc.Find(NpcIds.Ayaz);
        Vector2 p = ayaz != null ? (Vector2)ayaz.transform.position : Vector2.zero;
        Vector2 at = HubNpc.Separate(p + new Vector2(0.4f, -2.2f), new Vector2(0.2f, -1f), Radius, this);
        transform.position = new Vector3(at.x, at.y, 0f);
    }

    private void Awake()
    {
        var go = new GameObject("Halka");
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.one * 2.2f;
        ring = go.AddComponent<SpriteRenderer>();
        ring.sprite = RingSprite();
        ring.sortingOrder = -5;
        ring.color = new Color(0.55f, 0.75f, 0.95f, 0.55f);
    }

    private void OnDestroy()
    {
        if (session != null) Stop();
        if (instance == this) instance = null;
    }

    private void Update()
    {
        Vector3 before = transform.position;
        if (!Running) PlaceNearAyaz();
        UpdateCombatGate((transform.position - before).sqrMagnitude > 0.0004f);
        if (ring != null)
        {
            float pulse = Running ? 0.75f + 0.2f * Mathf.Sin(Time.unscaledTime * 6f) : 0.45f + 0.1f * Mathf.Sin(Time.unscaledTime * 1.5f);
            ring.color = new Color(0.55f, 0.75f, 0.95f, pulse);
        }
        // Olgu yolu yeniden kurulduysa yeniden baglan.
        if (Running && bus != CombatCore.Facts) Subscribe();
    }

    // ---------------------------------------------------------------- akis

    public static void Toggle()
    {
        if (instance == null) return;
        if (Running) instance.Stop();
        else Begin();
    }

    /// <summary>Egitimi baslatir. Hub disinda, Dene alistirmasi surerken ya da yanki verisi yoksa false.</summary>
    public static bool Begin()
    {
        if (instance == null || Running || !TempoPediaBook.InHub || TempoPediaTrials.Active) return false;
        IliskiSaveState all = IliskiService.Data;
        TempoPediaTuningSO asset = TempoPediaBook.Asset;
        EnemySO src = asset != null ? asset.Echo(EchoAsset) : null;
        PlayerCombat player = FindAnyObjectByType<PlayerCombat>();
        if (all == null || src == null || src.prefab == null || player == null)
        {
            Debug.LogWarning("[Egitim] Baslatilamadi: kayit, yanki verisi (" + EchoAsset + ") ya da oyuncu yok.");
            return false;
        }
        instance.Run(src, player);
        return true;
    }

    private void Run(EnemySO src, PlayerCombat player)
    {
        int count = HeroineForms.AttackFormCount(HeroineForms.Current);
        session = new TrainingSession(0, count);
        finishing = false;
        echoIds.Clear();
        echoData = Instantiate(src);
        echoData.name = src.name;
        echoData.damage = 0f;
        echoData.goldDrop = 0;
        echoData.countsForProgression = false;
        echoData.moveSpeed *= EchoSpeedScale;
        ApplyForm();
        Subscribe();
        EscapeRouter.Push(this, Stop);
        BuildHud();
        Spawn(player.transform.position);
        HubNpc ayaz = HubNpc.Find(NpcIds.Ayaz);
        if (ayaz != null) IliskiBubble.Show(ayaz.transform, "Bir. Dinle, sonra kes.", 2.6f, new Color(0.75f, 0.85f, 1f));
        RefreshHud();
    }

    private void ApplyForm()
    {
        if (session == null || echoData == null || session.Finished) return;
        HeroineFormInfo f = HeroineForms.AttackForm(HeroineForms.Current, session.formIndex);
        echoData.attackCooldown = Mathf.Max(0.4f, f.gapSeconds) + GapPadding;
    }

    private void Subscribe()
    {
        if (bus != null) bus.OnFact -= HandleFact;
        bus = CombatCore.Facts;
        if (bus != null) bus.OnFact += HandleFact;
    }

    private void Spawn(Vector3 near)
    {
        Vector3 at = transform.position + new Vector3(1.6f, 0.4f, 0f);
        var holder = new GameObject("EgitimKabi");
        holder.SetActive(false);
        GameObject go = Instantiate(echoData.prefab, at, Quaternion.identity, holder.transform);
        go.name = "Egitim_" + echoData.name;
        EnemyBase e = go.GetComponent<EnemyBase>();
        if (e != null) e.enemyData = echoData;
        go.AddComponent<TrainingEchoMark>();
        go.AddComponent<TempoPediaEcho>(); // defter saymaz, odul yok
        go.transform.SetParent(null, true);
        SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        Destroy(holder);
        go.SetActive(true);
        echo = e;
        if (echo != null)
        {
            echoIds.Add(ThreatBridge.EntityId(echo));
            echo.SetSuppressDeathRewards(true);
        }
        EnemyBase.OnAnyEnemyKilled -= HandleEchoKilled;
        EnemyBase.OnAnyEnemyKilled += HandleEchoKilled;
    }

    private void HandleEchoKilled(EnemyBase e)
    {
        if (e == null || e != echo || finishing) return;
        echo = null;
        StartCoroutine(Respawn());
    }

    private IEnumerator Respawn()
    {
        yield return new WaitForSecondsRealtime(1.0f);
        if (session == null || finishing) yield break;
        PlayerCombat player = FindAnyObjectByType<PlayerCombat>();
        if (player != null) Spawn(player.transform.position);
    }

    /// <summary>Savunma olgusu formu gecirir, hata olgusu formu tekrarlatir (olay aninda islenir).</summary>
    private void HandleFact(CombatFact f)
    {
        if (session == null || finishing || !f.IsPrimary || !FromOwnEcho(f)) return;
        switch (f.kind)
        {
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge:
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
                Defended();
                break;
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
            case CombatFactKind.ParryFailed:
            case CombatFactKind.DodgeFailed:
            case CombatFactKind.ClashLost:
                session.Hit();
                RefreshHud();
                break;
        }
    }

    /// <summary>
    /// Olgu bu egitimin yankisina mi ait (TempoPediaTrials.FromOwnEcho ile ayni kural, PediaRules.TrialFactCounts):
    /// olgunun dusmani ya da cozulen tehdidin sahibi sahnedeki BASKA bir dusmansa (Dene yankisi) sayilmaz; sahibi
    /// bilinmeyen olgu eskisi gibi sayilir.
    /// </summary>
    private bool FromOwnEcho(CombatFact f)
    {
        int owner = 0;
        if (f.threatId != 0)
        {
            ThreatRecord r = CombatCore.Threats.Get(f.threatId);
            if (r != null) owner = r.info.ownerId;
        }
        otherIds.Clear();
        IReadOnlyList<EnemyBase> list = EnemyBase.ActiveEnemies;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == null) continue;
            int id = ThreatBridge.EntityId(list[i]);
            if (!echoIds.Contains(id)) otherIds.Add(id);
        }
        return PediaRules.TrialFactCounts(echoIds, otherIds, f.enemyId, owner);
    }

    /// <summary>Form savunuldu (test de cagirabilir).</summary>
    public static void Defended()
    {
        if (instance == null || instance.session == null || instance.finishing) return;
        instance.OnDefended();
    }

    private void OnDefended()
    {
        IliskiSaveState all = IliskiService.Data;
        if (all == null) return;
        HeroineFormInfo done = HeroineForms.AttackForm(HeroineForms.Current, session.formIndex);
        bool wasGrudging = all.Get(NpcIds.Ayaz).Grudging;
        bool learned = session.Defended(all, IliskiService.DayIndex);
        HubNpc ayaz = HubNpc.Find(NpcIds.Ayaz);
        if (learned)
        {
            IliskiService.NotifyChanged();
            foreach (string q in IliskiDirector.OnFormLearned(all)) IliskiService.Log.Add(q);
            if (ayaz != null) IliskiBubble.Show(ayaz.transform, done.name + ". Bunu artık biliyorsun.", 2.4f, new Color(0.75f, 0.85f, 1f));
        }
        if (wasGrudging && !all.Get(NpcIds.Ayaz).Grudging)
        {
            IliskiService.Log.Add(NpcIds.Ayaz + ":barisma");
            if (ayaz != null) IliskiBubble.Show(ayaz.transform, "Sekiz. Sözümü bitirdin.", 3f, new Color(0.75f, 0.85f, 1f));
        }
        ApplyForm();
        RefreshHud();
        if (session.Finished) StartCoroutine(Complete());
    }

    private IEnumerator Complete()
    {
        finishing = true;
        IliskiService.Save();
        IliskiService.NotifyChanged();
        if (hudSentence != null) hudSentence.text = "Zincir bitti. Ayaz bir şey demiyor; başını sallıyor.";
        yield return new WaitForSecondsRealtime(1.4f);
        Stop();
    }

    private void Stop()
    {
        if (bus != null) bus.OnFact -= HandleFact;
        bus = null;
        EnemyBase.OnAnyEnemyKilled -= HandleEchoKilled;
        EscapeRouter.Pop(this);
        StopAllCoroutines();
        if (echo != null) Destroy(echo.gameObject);
        echo = null;
        if (echoData != null) Destroy(echoData);
        echoData = null;
        echoIds.Clear();
        bool hadSession = session != null;
        session = null;
        finishing = false;
        if (hud != null) Destroy(hud);
        hud = null;
        if (hadSession) IliskiService.Save();
    }

    // ---------------------------------------------------------------- serit

    private void BuildHud()
    {
        if (hud != null) return;
        hud = new GameObject("EgitimHud", typeof(RectTransform));
        hud.transform.SetParent(transform, false);
        var canvas = hud.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;
        var scaler = hud.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var box = new GameObject("Band", typeof(RectTransform)).GetComponent<RectTransform>();
        box.SetParent(hud.transform, false);
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 1f);
        box.pivot = new Vector2(0.5f, 1f);
        box.anchoredPosition = new Vector2(0f, -36f);
        box.sizeDelta = new Vector2(820f, 130f);
        var img = box.gameObject.AddComponent<Image>();
        img.sprite = TempoUITheme.RoundedBox;
        img.type = Image.Type.Sliced;
        img.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.82f);
        img.raycastTarget = false;

        hudTitle = HudText(box, 15f, TempoUITheme.FontRole.Heading, new Color(0.6f, 0.8f, 1f), new Vector2(28f, -14f), new Vector2(620f, 22f));
        hudTitle.characterSpacing = 6f;
        hudForm = HudText(box, 26f, TempoUITheme.FontRole.Body, TempoUITheme.TextBright, new Vector2(28f, -40f), new Vector2(600f, 34f));
        hudSentence = HudText(box, 17f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted, new Vector2(28f, -78f), new Vector2(620f, 24f));
        hudCount = HudText(box, 40f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright, new Vector2(650f, -22f), new Vector2(140f, 50f));
        hudCount.alignment = TextAlignmentOptions.TopRight;
        TMP_Text hint = HudText(box, 13f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim, new Vector2(28f, -104f), new Vector2(760f, 18f));
        hint.text = "Parry ya da kaçış formu geçirir. Bırakmak için Esc.";
    }

    private void RefreshHud()
    {
        if (session == null || hudTitle == null) return;
        int learned = IliskiService.Data != null ? IliskiService.Data.formsLearned : 0;
        hudTitle.text = "EĞİTİM ALANI · AYAZ · ÖĞRENİLEN " + learned + " / " + session.formCount;
        if (!session.Finished)
        {
            HeroineFormInfo f = HeroineForms.AttackForm(HeroineForms.Current, session.formIndex);
            hudForm.text = (session.formIndex + 1) + ". form: " + f.name;
            hudSentence.text = "“" + f.sentence + "”";
        }
        hudCount.text = "seri " + session.cleanStreak;
    }

    private static TMP_Text HudText(RectTransform parent, float size, TempoUITheme.FontRole role, Color color, Vector2 at, Vector2 wh)
    {
        var rt = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = at;
        rt.sizeDelta = wh;
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(t, role, color);
        t.fontSize = size;
        t.raycastTarget = false;
        t.richText = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private static Sprite RingSprite()
    {
        if (ringSprite != null) return ringSprite;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "EgitimHalka" };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                // iki ince halka: dis cember ve ic "form" cemberi
                float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.88f) / 0.04f) + 0.6f * Mathf.Clamp01(1f - Mathf.Abs(r - 0.6f) / 0.025f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return ringSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}

/// <summary>Egitim yankisi isareti (boss/olum sayimlarina girmez).</summary>
[DisallowMultipleComponent]
public class TrainingEchoMark : MonoBehaviour { }
