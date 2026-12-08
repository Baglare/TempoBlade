using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Onsezi (yol haritasi asama 6, kullanici secimi 2026-12-02): Tempo gelecegi gosterir. Prototip, ilk adim:
///  - Hayalet: Tempo T1 ve ustundeyken, vurusuna kademenin suresi kadar kalmis yakin dovus saldirisinin yeri onceden
///    gorunur: dusmanin yari saydam mor kopyasi saldiri yonune konur ve vurus izi (yer yayi) mor cizilir. Menzil ayari
///    kapaliyken (varsayilan) saldiri alanini gormenin tek yolu budur.
///  - Dash: hayaletin vurus izinin icindeyken dusmana DOGRU atilan Dash dusmanin arkasina yonlenir (govdelerden gecer).
///  - Saldiri: hayaleti gorunen dusmana vurmak saldirisini keser (zirh kurallariyla), ek hasar verir (pusu / erken carpisma).
///  - Parry / Kanli Kabul: hayaleti gorunen saldiriyi karsilamak okuma sayilir.
///  - Can: hayaleti dogru okumak (her yolla) az can verir; ayni saldiri en cok bir kez (asama 3'teki tek odul kurali).
///    Tempo'nun kendiliginden can doldurmasi yoktur (TempoManager); bu oyun kuralidir, goruntu ayarina bagli degildir (K05).
///  - T3 Kehanet: zincirin sonraki hamlesi soluk ikinci hayalet olarak gorunur. Etkilesim tusu fareye en yakin gorunen
///    hayaleti muhurler: dusman o hamleyi yapmak zorunda kalir (hedef izlemez, sahte hamle yapmaz); hayalet altina doner.
///    Muhur Tempo harcar (SealTempoCost): T3'un sinirindaysan seni T2'ye dusurur. Muhur hazirken hedef hayaletin
///    yaninda tus ipucu yazar (OnseziHintView).
///  - Parry kolayligi: hayaleti gorunen saldirida kusursuz Parry / Kanli Kabul penceresi ReadPerfectBonus kadar uzar.
///  - His: bir saldirinin hayaleti ilk belirdiginde oyun cok kisa ve hafif yavaslar (vurus duraklamasi ayarina bagli).
/// Yalniz gorunus ve Dash yonu: saldirinin zamani, alani ve hasari degismez. Ayarlar > Oynanis > "Onsezi (deneme)".
/// Kademe sureleri ve can deneme degerleridir; denge sonra (kullanici karari).
/// </summary>
[DefaultExecutionOrder(-60)] // uyarilarin LateUpdate'inden once: ayni karede yay gorunur
public partial class OnseziSystem : MonoBehaviour
{
    public static readonly Color GhostColor = new Color(0.66f, 0.55f, 0.98f, 1f);

    /// <summary>Hayaletin vurustan once gorundugu sure (sn), T0..T3.</summary>
    public static readonly float[] Window = { 0f, 0.3f, 0.5f, 0.8f };

    /// <summary>Hayaleti dogru okuyan her eylemin verdigi can (deneme degeri).</summary>
    public const float HealPerRead = 3f;

    /// <summary>Hayaleti gorunen dusmana vurusta ek hasar orani ve kesme (sersem) suresi (deneme degerleri).</summary>
    public const float ReadHitBonus = 0.35f;
    public const float ReadHitStun = 0.5f;
    /// <summary>Vurus aninda hayalet kapanmis olabilir: bu kadar once gorunen saldiri da okunmus sayilir.</summary>
    public const float RecentSeconds = 0.25f;
    /// <summary>Muhurler arasi bekleme (deneme degeri).</summary>
    public const float SealCooldown = 3f;
    public static readonly Color SealColor = new Color(0.92f, 0.76f, 0.42f, 1f);
    /// <summary>Muhurun Tempo bedeli (deneme degeri; T3 esigi 90, en cok 100).</summary>
    public const float SealTempoCost = 6f;
    /// <summary>Hayaleti gorunen saldirida kusursuz savunma penceresinin eki (sn; temel pencere 0,06).</summary>
    public const float ReadPerfectBonus = 0.06f;
    /// <summary>Hayalet ilk belirdiginde yavaslama: hiz ve gercek zamanli sure; iki yavaslama arasi en az bekleme.</summary>
    public const float GlimpseScale = 0.55f;
    public const float GlimpseSeconds = 0.07f;
    public const float GlimpseGap = 0.6f;
    private const int GlimpseTag = 0x0A5E21;

    /// <summary>Yalniz test: kalici ayara dokunmadan acar/kapatir (goruntuyu de kurali da). null = oyun: goruntu ayardan, kural acik.</summary>
    public static bool? Override;
    /// <summary>
    /// Goruntu tercihi (Ayarlar > Oynanis): YALNIZ hayaletlerin cizimi (dusman hayaleti, mor vurus izi, mermi hayaleti,
    /// krater, bosluk izleri, kendi hayaletin). Oyun kurali degildir (K05): kapaliyken de saldirilar "gorulur", okuma odulleri (can, saldiri
    /// kesme, ek hasar, pencere eki, Gedik, Merkez, Yutma, onceden saptirma, Kehanet) aynen isler; yalniz cizilmez.
    /// </summary>
    public static bool Enabled => SealOfferRules.OnseziVisible(Override, TempoSettings.Onsezi);
    /// <summary>
    /// Onsezi oyun kurali (K05, kullanici kararlari 2026-12-08 ve 2026-12-09: goruntu tercihi ile kural ayri, ayri oyun modu
    /// yok): oyunda her zaman acik; ayar degistirmez. Butun okuma kurallari, Tempo'nun kendiliginden can doldurmamasi
    /// (TempoManager) ve Onsezi isteyen armaganlarin teklif havuzunda olmasi (SealBoonRun) buna baglidir. Yalniz test
    /// Override'i kapatir.
    /// </summary>
    public static bool RulesActive => SealOfferRules.OnseziRules(Override);

    private static GameObject visualRoot;

    /// <summary>
    /// Hayalet gorsellerinin ortak koku (sahne nesnesi; sahneyle birlikte yok olur, gerekince yeniden kurulur). Goruntu
    /// tercihi kapaliyken kok kapatilir: hayaletler kurulur ve kurallar onlarla calisir, yalniz cizilmezler (K05).
    /// </summary>
    internal static Transform VisualRoot()
    {
        if (visualRoot == null)
        {
            visualRoot = new GameObject("OnseziGorseller");
            visualRoot.SetActive(Enabled);
        }
        return visualRoot.transform;
    }

    /// <summary>Test ve olcum: hayaletler su an ciziliyor mu (gorsel kok acik ve altinda en az bir hayalet var).</summary>
    public static bool GhostsDrawn => visualRoot != null && visualRoot.activeInHierarchy && visualRoot.transform.childCount > 0;
    /// <summary>Test ve olcum: kurulu hayalet gorseli sayisi (cizilsin ya da cizilmesin).</summary>
    public static int GhostObjects => visualRoot != null ? visualRoot.transform.childCount : 0;
    /// <summary>Test ve olcum: gorsel kok kurulu ve acik mi (goruntu tercihini bir guncelleme gecikmeyle izler).</summary>
    public static bool VisualsActive => visualRoot != null && visualRoot.activeSelf;

    /// <summary>Test ve olcum: bu oturumda arkaya gecen Dash sayisi ve verilen toplam can.</summary>
    public static int PhaseDashes { get; private set; }
    public static float Healed { get; private set; }
    public static int Reads { get; private set; }
    public static int Interrupts { get; private set; }
    public static int DefenseReads { get; private set; }
    public static int Seals { get; private set; }
    public static int ChainGhosts { get; private set; }
    public static EnemyBrain LastSealed { get; private set; }
    public static int Glimpses { get; private set; }
    public static int ParryAssists { get; private set; }
    /// <summary>Muhur hazirken ipucunun gosterildigi dusman (yoksa null).</summary>
    public static EnemyBrain HintTarget { get; private set; }
    public static bool SealReady => Time.time >= sealReadyAt;
    private static float sealReadyAt;
    private static float lastGlimpse = -10f;

    private static readonly HashSet<EnemyAttackTelegraph> revealed = new HashSet<EnemyAttackTelegraph>();
    private static readonly Dictionary<EnemyAttackTelegraph, Ghost> ghosts = new Dictionary<EnemyAttackTelegraph, Ghost>();
    // Kimliksiz uyarinin (eski yol; tehdit kimligi 0) odul kaydi: yaklasik darbe ani. Kimligi olan saldiri rewardedThreats'te.
    private static readonly Dictionary<EnemyAttackTelegraph, float> rewarded = new Dictionary<EnemyAttackTelegraph, float>();
    /// <summary>Hayaleti gorulen yakin dovus saldirisi: son gorulme ani ve saldirinin uyarida verilen tehdit kimligi (yoksa 0).</summary>
    private struct SeenAttack
    {
        public float at;
        public int threatId;
    }
    private static readonly Dictionary<EnemyAttackTelegraph, SeenAttack> seenAt = new Dictionary<EnemyAttackTelegraph, SeenAttack>();
    // Okumasi odullendirilmis tehditler (yakin dovus saldirisi ve gorulen atisin mermisi): tek tehdit tek okuma odulu.
    private static readonly HashSet<int> rewardedThreats = new HashSet<int>();
    private static OnseziSystem instance;
    private static Material ghostMaterial;

    private PlayerController hooked;
    private PlayerCombat hookedCombat;
    private OnseziHintView hint;
    private readonly List<EnemyAttackTelegraph> drop = new List<EnemyAttackTelegraph>();

    public static bool Reveals(EnemyAttackTelegraph telegraph) => telegraph != null && revealed.Contains(telegraph);
    /// <summary>
    /// Bu saldirinin Onsezi GORUNTUSU ciziliyor mu (mor vurus izi ve menzil): kural "goruyor" ve goruntu tercihi acik.
    /// Cizim kodu buna, kural kodu Reveals'a bakar (K05).
    /// </summary>
    public static bool Draws(EnemyAttackTelegraph telegraph) => Enabled && Reveals(telegraph);
    public static int RevealedCount => revealed.Count;
    public static int GhostCount => ghosts.Count;

    /// <summary>Kademe penceresi + Muhurdar ekleri (Erken Can, Asili An, On-Tempo).</summary>
    public static float WindowFor(int tier) => tier <= 0 ? 0f : Window[Mathf.Clamp(tier, 0, 3)] + SealBoonRun.OnseziWindowBonus();

    /// <summary>Dusmanin saldirisi su an (ya da az once) Onsezi ile gorunuyor mu (yakin dovus hayaleti ya da atis).</summary>
    public static bool IsForeseen(EnemyBase e)
    {
        if (e == null) return false;
        if (e.TryGetComponent(out EnemyAttackTelegraph t) && RecentlySeen(t)) return true;
        return e is EnemyBrain b && ShotSeenRecently(b, RecentSeconds);
    }

    public static int Tier => TempoManager.Instance != null ? Mathf.Clamp((int)TempoManager.Instance.CurrentTier, 0, 3) : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Override = null;
        PhaseDashes = 0;
        Healed = 0f;
        Reads = 0;
        Interrupts = 0;
        DefenseReads = 0;
        Seals = 0;
        ChainGhosts = 0;
        LastSealed = null;
        Glimpses = 0;
        ParryAssists = 0;
        HintTarget = null;
        sealReadyAt = 0f;
        lastGlimpse = -10f;
        ResetRanged();
        ResetArea();
        Converges = 0;
        ImpactPoses = 0;
        LastPoseShift = 0f;
        fading.Clear();
        seenAt.Clear();
        revealed.Clear();
        ghosts.Clear();
        rewarded.Clear();
        rewardedThreats.Clear();
        nextPruneAt = 0f;
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("OnseziSystem");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<OnseziSystem>();
        instance.hint = go.AddComponent<OnseziHintView>();
        instance.hint.enabled = false;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>Okuma gecmisinin (gorulme, odul, isaret kayitlari) en uzun okuma penceresinden sonra tutuldugu pay (sn).</summary>
    private const float HistorySlackSeconds = 0.5f;
    private const float PruneInterval = 1f;
    private static float nextPruneAt;
    private static readonly List<EnemyAttackTelegraph> telegraphScratch = new List<EnemyAttackTelegraph>();
    private static readonly List<int> idScratch = new List<int>();

    /// <summary>
    /// Yeni oda / sahne (Gameplay her oda icin yeniden yuklenir): onceki karsilasmanin okuma gecmisi atilir. Tehdit defteri
    /// de ayni anda temizlenir (CombatCore.ResetEncounter); kimlikler oturum boyunca yeniden kullanilmaz. Yalniz gecici
    /// calisma kayitlari: sayaclar (test/olcum) ve hayalet gorselleri kendi yasam dongusunde kalir; hicbiri kayda yazilmaz.
    /// </summary>
    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (mode != UnityEngine.SceneManagement.LoadSceneMode.Single) return;
        seenAt.Clear();
        rewarded.Clear();
        rewardedThreats.Clear();
        ClearRangedHistory();
        ClearAreaHistory();
        ClearPendingSwing();
    }

    /// <summary>
    /// Kapanan tehditlerin ve okuma penceresi gecmis kayitlarin temizligi (uzun oturumda birikmesin): yok olan dusmanin
    /// anahtari, RecentSeconds'i coktan gecmis gorulme ve tehdit defterinden silinmis kimlikler. Hicbir okuma kurali bu
    /// kayitlara penceresi kapandiktan sonra bakmaz.
    /// </summary>
    private static void PruneHistory(float now)
    {
        if (now < nextPruneAt) return;
        nextPruneAt = now + PruneInterval;
        telegraphScratch.Clear();
        foreach (KeyValuePair<EnemyAttackTelegraph, SeenAttack> pair in seenAt)
            if (pair.Key == null || now - pair.Value.at > RecentSeconds + HistorySlackSeconds) telegraphScratch.Add(pair.Key);
        foreach (EnemyAttackTelegraph t in telegraphScratch) seenAt.Remove(t);
        telegraphScratch.Clear();
        // rewarded degeri darbe anidir (gelecekte olabilir): darbe + okuma penceresi gectiyse ayni saldiri artik okunamaz.
        foreach (KeyValuePair<EnemyAttackTelegraph, float> pair in rewarded)
            if (pair.Key == null || now - pair.Value > RecentSeconds + HistorySlackSeconds) telegraphScratch.Add(pair.Key);
        foreach (EnemyAttackTelegraph t in telegraphScratch) rewarded.Remove(t);
        telegraphScratch.Clear();
        OnseziReadRules.ForgetClosedThreats(rewardedThreats, CombatCore.Threats, idScratch);
        PruneRangedHistory(now);
        PruneAreaHistory();
    }

    private void Update()
    {
        HookPlayer();
        revealed.Clear();
        int tier = Tier;
        // K05: kurallar RulesActive ile calisir; goruntu tercihi yalniz hayalet kokunu acip kapatir.
        bool rules = RulesActive;
        if (visualRoot != null && visualRoot.activeSelf != Enabled) visualRoot.SetActive(Enabled);
        if (rules && tier > 0)
        {
            float window = WindowFor(tier);
            IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase e = enemies[i];
                if (e == null || e.IsDying || !e.TryGetComponent(out EnemyAttackTelegraph t) || !t.HasWedge) continue;
                if (IsAreaOrVolley(e)) continue; // alan darbesi ve mermi halkasi kendi hayaletini alir (krater, bosluk)
                float left = t.SecondsUntilHit;
                if (left <= 0f || left > window) continue;
                revealed.Add(t);
                seenAt[t] = new SeenAttack { at = Time.time, threatId = e.CurrentThreatId };
                if (!ghosts.ContainsKey(t))
                {
                    bool chain = tier >= 3 && e is EnemyBrain b && !string.IsNullOrEmpty(b.NextMoveId);
                    ghosts[t] = Ghost.Make(e, t, chain);
                    if (chain) ChainGhosts++;
                    Glimpse();
                    OnseziSound.Play(OnseziSound.Kind.EchoMelee, 0.3f);
                }
                ghosts[t].Show(left / Mathf.Max(0.01f, window));
                ghosts[t].LastLeft = left;
            }
        }
        UpdateRanged(rules ? tier : 0);
        UpdateArea(rules ? tier : 0);
        PruneHistory(Time.time);
        HintTarget = rules && tier >= SealBoonRun.SealMinTier && (revealed.Count > 0 || foreseen.Count > 0 || areaOwners.Count > 0) && SealReady ? SealCandidate() : null;
        if (HintTarget != null && TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.Interact))
            TrySeal();
        if (hint != null) hint.enabled = HintTarget != null; // kapaliyken OnGUI cagrilmaz
        drop.Clear();
        foreach (KeyValuePair<EnemyAttackTelegraph, Ghost> pair in ghosts)
            if (pair.Key == null || !revealed.Contains(pair.Key)) drop.Add(pair.Key);
        foreach (EnemyAttackTelegraph t in drop)
        {
            Ghost g = ghosts[t];
            ghosts.Remove(t);
            // Cakisma: gercek darbe hayaletin ustune indi (kesilmeden vurus anina geldi): kisa parlama ve cam tiki.
            EnemyBase owner = t != null ? t.GetComponent<EnemyBase>() : null;
            if (owner != null && !owner.IsDying && g.LastLeft <= 0.08f)
            {
                Converges++;
                OnseziSound.Play(OnseziSound.Kind.Converge, 0.35f);
                fading.Add((g, Time.time));
            }
            else g.Destroy();
        }
        for (int i = fading.Count - 1; i >= 0; i--)
        {
            float k = (Time.time - fading[i].at) / ConvergeSeconds;
            if (k >= 1f) { fading[i].ghost.Destroy(); fading.RemoveAt(i); continue; }
            fading[i].ghost.Flash(1f - k);
        }
    }

    /// <summary>Cakisma parlamasinin suresi (sn).</summary>
    public const float ConvergeSeconds = 0.15f;
    public static int Converges { get; private set; }
    /// <summary>Darbe pozu: kac hayalet saldirinin darbe anindaki pozla kuruldu; son pozun ortalama kayma miktari (m).</summary>
    public static int ImpactPoses { get; private set; }
    public static float LastPoseShift { get; private set; }
    private static readonly List<(Ghost ghost, float at)> fading = new List<(Ghost ghost, float at)>();

    private bool factsHooked;

    /// <summary>Muhurlenebilecek, fareye en yakin gorunen hayaletin dusmani.</summary>
    private static EnemyBrain SealCandidate()
    {
        Vector2 aim = UnityEngine.InputSystem.Mouse.current != null ? IsoView.ScreenToGameplay(UnityEngine.InputSystem.Mouse.current.position.ReadValue()) : Vector2.zero;
        EnemyBrain best = null;
        float bestDist = float.MaxValue;
        foreach (EnemyAttackTelegraph t in revealed)
        {
            if (t == null || !(t.GetComponent<EnemyBase>() is EnemyBrain b) || b.IsSealed) continue;
            float d = Vector2.Distance(aim, t.transform.position);
            if (d < bestDist) { bestDist = d; best = b; }
        }
        foreach (EnemyBrain b in foreseen)
        {
            if (b == null || b.IsSealed) continue;
            float d = Vector2.Distance(aim, b.transform.position);
            if (d < bestDist) { bestDist = d; best = b; }
        }
        foreach (KeyValuePair<EnemyBrain, Vector2> pair in areaOwners)
        {
            if (pair.Key == null || pair.Key.IsSealed) continue;
            float d = Mathf.Min(Vector2.Distance(aim, pair.Key.transform.position), Vector2.Distance(aim, pair.Value));
            if (d < bestDist) { bestDist = d; best = pair.Key; }
        }
        return best;
    }

    /// <summary>Kehanet: fareye en yakin gorunen hayaletin hamlesini muhurler; Tempo harcar.</summary>
    private static void TrySeal()
    {
        EnemyBrain brain = SealCandidate();
        if (brain == null || !brain.SealCurrentMove()) return;
        Seals++;
        LastSealed = brain;
        sealReadyAt = Time.time + SealCooldown;
        TempoManager tm = TempoManager.Instance;
        if (tm != null && !SealBoonRun.SealFree) tm.SetTempoImmediate(Mathf.Max(0f, tm.tempo - SealTempoCost), true, TempoChangeCause.Spend);
        if (brain.TryGetComponent(out EnemyAttackTelegraph t) && ghosts.TryGetValue(t, out Ghost g)) g.MarkSealed();
        if (shotGhosts.TryGetValue(brain, out ShotGhost sg)) sg.MarkSealed();
        Popup(brain, "MÜHÜR");
        OnseziSound.Play(OnseziSound.Kind.Seal);
    }

    /// <summary>Hayalet ilk belirdi: cok kisa, hafif yavaslama (sik tekrar etmez; vurus duraklamasi ayari olcekler).</summary>
    private static void Glimpse()
    {
        if (Time.unscaledTime - lastGlimpse < GlimpseGap) return;
        float seconds = GlimpseSeconds * GameFeel.HitStopMultiplier;
        if (seconds <= 0f) return;
        lastGlimpse = Time.unscaledTime;
        Glimpses++;
        HitStopManager.EnsureInstance().RequestSlowMotion(GlimpseScale, seconds, GlimpseTag);
    }

    /// <summary>
    /// Parry kolayligi: tehdidin sahibi hayaleti gorunen (ya da az once gorunmus) dusmansa kusursuz pencere eki.
    /// ParrySystem ve Kanli Kabul cagirir; perk ekinden ayri, onun tavanina sayilmaz.
    /// </summary>
    public static float PerfectBonus(int threatId)
    {
        if (threatId == 0 || !RulesActive || Tier == 0 || seenAt.Count == 0 && shotSeenAt.Count == 0) return 0f;
        ThreatRecord rec = CombatCore.Threats.Get(threatId);
        if (rec == null || rec.info.ownerId == 0) return 0f;
        // Mermi yalniz gorulen atisin mermisiyse, yakin dovus tehdidi yalniz hayaleti gorulen saldirinin tehdidiyse (K02):
        // ayni sahibin baska tehdidi (zincirin oteki adimi, govde temasi, baska mermi) pencere eki almaz.
        if (rec.info.isProjectile)
        {
            if (!ShotForeseenBy(rec.info.ownerId, threatId)) return 0f;
            ParryAssists++;
            return ReadPerfectBonus;
        }
        foreach (KeyValuePair<EnemyAttackTelegraph, SeenAttack> pair in seenAt)
        {
            EnemyAttackTelegraph t = pair.Key;
            if (t == null || !RecentlySeen(t)) continue;
            if (ThreatBridge.EntityId(t.GetComponent<EnemyBase>()) != rec.info.ownerId) continue;
            if (!IsSeenAttackThreat(threatId, pair.Value)) return 0f;
            ParryAssists++;
            return ReadPerfectBonus;
        }
        return 0f;
    }

    private void HookPlayer()
    {
        if (!factsHooked)
        {
            CombatCore.AddFactListener(OnFact);
            factsHooked = true;
        }
        if (hooked != null) return;
        hooked = FindAnyObjectByType<PlayerController>();
        if (hooked != null) hooked.OnDodgeStarted += OnDash;
        if (hookedCombat == null)
        {
            hookedCombat = FindAnyObjectByType<PlayerCombat>();
            if (hookedCombat != null) hookedCombat.OnAttackStarted += OnPlayerSwing;
        }
    }

    private void OnDestroy()
    {
        if (hooked != null) hooked.OnDodgeStarted -= OnDash;
        if (hookedCombat != null) hookedCombat.OnAttackStarted -= OnPlayerSwing;
        if (factsHooked) CombatCore.RemoveFactListener(OnFact);
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private static bool RecentlySeen(EnemyAttackTelegraph t) =>
        t != null && (revealed.Contains(t) || seenAt.TryGetValue(t, out SeenAttack seen) && Time.time - seen.at <= RecentSeconds);

    /// <summary>Tehdit, hayaleti gorulen saldirinin tehdidi mi (kimlik yoksa ya da gorulen kimlik dolduysa eski eslesme).</summary>
    private static bool IsSeenAttackThreat(int threatId, SeenAttack seen)
    {
        return OnseziReadRules.MeleeFactIsSeenAttack(threatId, seen.threatId,
            seen.threatId != 0 && CombatCore.Threats.IsLive(seen.threatId));
    }

    /// <summary>
    /// Savunma olgusu hayaleti gorulen yakin dovus saldirisina mi ait (K02): olgunun tehdit kimligi gorulen saldirininkiyle
    /// ayni olmali. Mermi savunmasi yakin dovus hayaletinin okumasi degildir (atis okumasi OnShotFact'te).
    /// </summary>
    private static bool DefenseFactIsSeenAttack(CombatFact f, EnemyAttackTelegraph t)
    {
        if (f.threatId == 0) return true;
        ThreatRecord rec = CombatCore.Threats.Get(f.threatId);
        if (rec != null && rec.info.isProjectile) return false;
        seenAt.TryGetValue(t, out SeenAttack seen);
        return IsSeenAttackThreat(f.threatId, seen);
    }

    /// <summary>Saldiri ve savunma okumalari: olgulardan (oyuncunun isabeti, Parry, Kanli Kabul).</summary>
    private static void OnFact(CombatFact f)
    {
        if (!f.IsPrimary) return;
        // K04: oyuncu savurusunun mekanik sonucu taahhutte (AttackStarted, ayni kok); taahhutten once iptal edilen
        // saldirinin (AttackCancelled) adaylari hic uygulanmaz.
        if (f.kind == CombatFactKind.AttackStarted)
        {
            if (swingGate.TryCommit(f.rootId)) CommitSwing();
            return;
        }
        if (f.kind == CombatFactKind.AttackCancelled)
        {
            if (swingGate.Cancel(f.rootId)) ClearPendingSwing();
            return;
        }
        if (!RulesActive || Tier == 0) return;
        if (OnShotFact(f)) return;
        if (!(f.subject is EnemyBase enemy) || enemy == null || !enemy.TryGetComponent(out EnemyAttackTelegraph t) || !RecentlySeen(t)) return;
        switch (f.kind)
        {
            case CombatFactKind.HitLanded:
                if (!Reward(t)) return; // ayni saldiriya ikinci vurus kesmez, ek hasar vermez
                Interrupts++;
                if (!enemy.IsDying) enemy.Stun(ReadHitStun); // zirhli/super zirhli hamle kurallari Stun icinde
                if (!enemy.IsDying && f.magnitude > 0f) enemy.TakeDamage(f.magnitude * ReadHitBonus);
                Popup(enemy, "ÖNSEZİ");
                OnseziSound.Play(OnseziSound.Kind.Strike);
                break;
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
            case CombatFactKind.BloodAccept:
                if (!DefenseFactIsSeenAttack(f, t)) return; // ayni dusmanin baska tehdidi: bu hayaletin okumasi degil
                if (Reward(t)) { DefenseReads++; Popup(enemy, "ÖNSEZİ"); OnseziSound.Play(OnseziSound.Kind.Guard); }
                break;
        }
        if (ghosts.TryGetValue(t, out Ghost g)) g.MarkRead();
    }

    private static void Popup(EnemyBase enemy, string text)
    {
        CombatCallout.ShowDynamic(CalloutCatalog.OnseziPrefix, enemy.transform.position + Vector3.up * 1.6f, text, new Color(0.66f, 0.55f, 0.98f));
    }

    /// <summary>Dash basladi: hayaletin vurus izinin icinden dusmana dogru ise dusmanin arkasina yonlenir.</summary>
    private void OnDash(Vector2 dir)
    {
        if (hooked == null) return;
        if (revealed.Count == 0) { TryRide(dir); return; }
        Vector2 p = hooked.transform.position;
        EnemyAttackTelegraph best = null;
        float bestDist = float.MaxValue;
        foreach (EnemyAttackTelegraph t in revealed)
        {
            if (t == null) continue;
            Vector2 e = t.transform.position;
            Vector2 toPlayer = p - e;
            float dist = toPlayer.magnitude;
            if (dist > t.WedgeReach + 0.4f) continue;
            if (dist > 0.05f && Vector2.Angle(toPlayer, t.WedgeDirection) > t.WedgeArc * 0.5f + 15f) continue;
            if (dist > 0.05f && Vector2.Dot(dir.normalized, -toPlayer / dist) < 0.3f) continue; // dusmana dogru degil
            if (dist < bestDist) { bestDist = dist; best = t; }
        }
        if (best == null) { TryRide(dir); return; }
        Vector2 at = best.transform.position;
        Vector2 behind = at - best.WedgeDirection.normalized * 1.2f;
        if (!hooked.PhaseDashTo(behind)) return;
        PhaseDashes++;
        if (ghosts.TryGetValue(best, out Ghost g)) g.MarkRead();
        Reward(best);
        OnseziSound.Play(OnseziSound.Kind.Dash);
    }

    /// <summary>Saldiri basina bir kez can; ilk okuma true doner.</summary>
    private static bool Reward(EnemyAttackTelegraph t)
    {
        bool known = seenAt.TryGetValue(t, out SeenAttack seen);
        if (known && seen.threatId != 0)
        {
            // Saldirinin kimligi belli (uyarida verilen tehdit): ayni tehdit bir kez (K02; darbe ani kaysa da, zincirin
            // sonraki adimi yakin zamanda gelse de karismaz).
            if (!rewardedThreats.Add(seen.threatId)) return false;
        }
        else
        {
            // Kimliksiz uyari (eski yol): yaklasik darbe aniyla eslesme korunur.
            float hitAt = t.SecondsUntilHit > -0.5f ? Time.time + t.SecondsUntilHit : (known ? seen.at : Time.time);
            if (rewarded.TryGetValue(t, out float last) && Mathf.Abs(last - hitAt) < 0.05f) return false; // ayni saldiri: bir kez
            rewarded[t] = hitAt;
        }
        GrantRead();
        return true;
    }

    /// <summary>Okuma sayaci ve can (her okuma yolu ortak).</summary>
    private static void GrantRead()
    {
        Reads++;
        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        if (combat == null || combat.IsDead) return;
        float before = combat.currentHealth;
        combat.Heal(HealPerRead);
        Healed += Mathf.Max(0f, combat.currentHealth - before);
    }

    internal static Material GhostMaterial()
    {
        if (ghostMaterial != null) return ghostMaterial;
        Shader shader = Shader.Find("Sprites/Default");
        ghostMaterial = new Material(shader) { name = "OnseziGhost", renderQueue = 3100 };
        return ghostMaterial;
    }

    /// <summary>Dusmanin o anki pozunun yari saydam mor kopyasi; saldiri yonune kaydirilmis.</summary>
    private sealed class Ghost
    {
        private GameObject root;
        private readonly List<Renderer> parts = new List<Renderer>();
        private readonly List<float> strengths = new List<float>();
        private bool sealedLook;
        private readonly List<Mesh> meshes = new List<Mesh>();
        private MaterialPropertyBlock block;
        private bool read;
        public float LastLeft = 99f;

        public static Ghost Make(EnemyBase enemy, EnemyAttackTelegraph t, bool chain)
        {
            var g = new Ghost { block = new MaterialPropertyBlock() };
            g.root = new GameObject("OnseziGhost_" + enemy.name);
            g.root.transform.SetParent(VisualRoot(), false);
            Vector2 from = enemy.transform.position;
            Vector2 to = from + t.WedgeDirection.normalized * Mathf.Min(1.0f, t.WedgeReach * 0.4f);
            Vector3 shift = World(to) - World(from);
            PoseAtImpact(enemy); // darbe pozu: canli iskelet bu kare saldirinin vurus anina orneklenir
            g.Copy(enemy, shift, 1f);
            if (chain)
            {
                // Kehanet: zincirin sonraki hamlesi, biraz daha ileride ve soluk.
                Vector2 next = to + t.WedgeDirection.normalized * Mathf.Min(1.0f, t.WedgeReach * 0.4f);
                g.Copy(enemy, World(next) - World(from), 0.45f);
            }
            return g;
        }

        /// <summary>
        /// Darbe pozu: dusmanin uyarili saldirisinin klibi darbe anina orneklenir ve yeni govde ayni kareye esitlenir.
        /// Animator ayni karenin sonunda kendi pozunu yeniden yazar (gorunen dusman degismez). Kok konumu korunur.
        /// </summary>
        private static void PoseAtImpact(EnemyBase enemy)
        {
            EnemyAnimatorDriver drv = enemy.GetComponentInChildren<EnemyAnimatorDriver>(true);
            if (drv == null || drv.animator == null || drv.ForeseenClip == null || Time.time - drv.ForeseenAt > 1.5f) return;
            SkinnedMeshRenderer probe = null;
            foreach (SkinnedMeshRenderer smr in enemy.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                if (smr.enabled && smr.sharedMesh != null) { probe = smr; break; }
            Mesh before = null;
            if (probe != null) { before = new Mesh(); probe.BakeMesh(before, true); }
            Transform a = drv.animator.transform;
            Vector3 lp = a.localPosition;
            Quaternion lr = a.localRotation;
            drv.ForeseenClip.SampleAnimation(a.gameObject, drv.ForeseenImpactSeconds);
            a.localPosition = lp;
            a.localRotation = lr;
            AstralCharacterVisual vis = enemy.GetComponentInChildren<AstralCharacterVisual>(true);
            if (vis != null) vis.FollowLiveNow();
            ImpactPoses++;
            if (before != null)
            {
                var after = new Mesh();
                probe.BakeMesh(after, true);
                Vector3[] v0 = before.vertices, v1 = after.vertices;
                double sum = 0;
                int n = Mathf.Min(v0.Length, v1.Length);
                for (int i = 0; i < n; i++) sum += probe.transform.TransformVector(v1[i] - v0[i]).magnitude;
                LastPoseShift = n > 0 ? (float)(sum / n) : 0f;
                Object.Destroy(before);
                Object.Destroy(after);
            }
        }

        /// <summary>Cakisma parlamasi: k 1'den 0'a; acik mor-beyaz, hizla soner.</summary>
        public void Flash(float k)
        {
            Color c = new Color(0.88f, 0.82f, 1f, Mathf.Clamp01(k) * 0.85f);
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] == null) continue;
                Color ci = c;
                ci.a *= strengths[i];
                block.SetColor("_Color", ci);
                parts[i].SetPropertyBlock(block);
            }
            if (root != null) root.transform.localScale = Vector3.one * (1f + (1f - k) * 0.06f);
        }

        /// <summary>Kendi hayaletin: oyuncunun o anki pozu, kameraya gore yana yigilmis (alan darbesinin icindeyken).</summary>
        public static Ghost MakeSelf(Component player)
        {
            var g = new Ghost { block = new MaterialPropertyBlock() };
            Vector3 pivot = World(player.transform.position);
            g.root = new GameObject("OnseziSelfGhost");
            g.root.transform.SetParent(VisualRoot(), false);
            g.root.transform.position = pivot;
            g.Copy(player, Vector3.zero, 1f);
            Camera cam = IsoStage.ActiveCamera != null ? IsoStage.ActiveCamera : Camera.main;
            Vector3 axis = cam != null ? cam.transform.forward : Vector3.forward;
            g.root.transform.RotateAround(pivot, axis, 78f);
            return g;
        }

        private void Copy(Component enemy, Vector3 shift, float strength)
        {
            Ghost g = this;
            foreach (SkinnedMeshRenderer smr in enemy.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (!smr.enabled || smr.sharedMesh == null) continue;
                var mesh = new Mesh { name = "OnseziGhostMesh" };
                smr.BakeMesh(mesh, true);
                g.Add(mesh, smr.transform.position + shift, smr.transform.rotation, Vector3.one, true, strength);
            }
            foreach (MeshRenderer mr in enemy.GetComponentsInChildren<MeshRenderer>(false))
            {
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (!mr.enabled || mf == null || mf.sharedMesh == null || mr.gameObject.name.StartsWith("Wedge")) continue;
                if (!(mr.GetComponentInParent<Iso3DVisual>() != null)) continue; // yalniz 3B model (yer yayi ve isaret degil)
                g.Add(mf.sharedMesh, mr.transform.position + shift, mr.transform.rotation, mr.transform.lossyScale, false, strength);
            }
        }

        private void Add(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, bool owned, float strength)
        {
            var go = new GameObject("Part");
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = GhostMaterial();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            parts.Add(r);
            strengths.Add(strength);
            if (owned) meshes.Add(mesh);
        }

        internal static Vector3 World(Vector2 p) =>
            IsoStage.ActiveCamera != null ? new Vector3(p.x, p.y, Iso3DSettings.DepthForY(p.y)) : new Vector3(p.x, p.y, 0f);

        /// <summary>left01: vurusa kalan oran (1 = yeni belirdi, 0 = vurus ani). Hayalet vurusa yaklastikca belirginlesir.</summary>
        public void Show(float left01) => Show(left01, sealedLook ? SealColor : read ? new Color(0.55f, 0.95f, 1f, 1f) : GhostColor);

        public void Show(float left01, Color c)
        {
            float a = Mathf.Lerp(0.55f, 0.18f, Mathf.Clamp01(left01));
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i] == null) continue;
                c.a = a * strengths[i];
                block.SetColor("_Color", c);
                parts[i].SetPropertyBlock(block);
            }
        }

        public void MarkSealed() => sealedLook = true;
        public void MarkRead() => read = true;

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
            foreach (Mesh m in meshes) if (m != null) Object.Destroy(m);
        }
    }
}
