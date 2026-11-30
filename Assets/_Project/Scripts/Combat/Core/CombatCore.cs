using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Dovus omurgasinin calisma ani erisim noktasi. Butun parcalar burada tek kopya yasar:
/// olgu yolu, tehdit defteri, oyuncunun eylem cozucusu, Savunma Butcesi ve Karsilik Gucu.
/// Sahne her oda icin yeniden yuklendiginden (Gameplay), karsilasmaya ozgu durum sahne yuklenince sifirlanir;
/// run boyunca tasinmasi gereken hicbir sey burada tutulmaz (run durumu RunManager'da, kalici durum SaveManager'da).
/// </summary>
public static class CombatCore
{
    private static CombatCoreRules rules;
    private static bool hooked;

    public static CombatCoreRules Rules
    {
        get
        {
            if (rules == null)
            {
                CombatCoreRulesSO so = Resources.Load<CombatCoreRulesSO>(CombatCoreRulesSO.ResourcePath);
                rules = so != null && so.rules != null ? so.rules : new CombatCoreRules();
            }
            return rules;
        }
    }

    public static CombatFactBus Facts { get; private set; }
    public static ThreatLedger Threats { get; private set; }
    public static ActionResolver Actions { get; private set; }
    public static DefenseBudget Budget { get; private set; }
    public static CounterPower Counter { get; private set; }
    /// <summary>V3 P5 rakibe ozgu Clash momentumu (karsilasma basina; rakip olunce kaydi silinir).</summary>
    public static ClashMomentumLedger Momentum { get; private set; }
    public static ImpactLimiter ImpactLimit { get; private set; }

    /// <summary>Olcekli oyun zamani: butun oynanis pencereleri bununla olculur (yavas cekim sure kazandirmaz).</summary>
    public static float Now { get { return Time.time; } }

    static CombatCore() { Rebuild(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        rules = null;
        hooked = false;
        listeners = null;
        Rebuild();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        if (hooked) return;
        hooked = true;
        SceneManager.sceneLoaded += (scene, mode) => { if (mode == LoadSceneMode.Single) ResetEncounter(); };
    }

    // Olgu dinleyicileri: olgu yolu yeniden kurulsa da (kural yenileme, domain reload) aboneler kaybolmasin.
    private static Action<CombatFact> listeners;

    /// <summary>Olgu yoluna abone olur; yol yeniden kurulsa da abonelik korunur. Ayni isleyici iki kez eklenmez.</summary>
    public static void AddFactListener(Action<CombatFact> handler)
    {
        if (handler == null) return;
        listeners -= handler;
        listeners += handler;
    }

    public static void RemoveFactListener(Action<CombatFact> handler)
    {
        if (handler != null) listeners -= handler;
    }

    private static void Forward(CombatFact fact)
    {
        Action<CombatFact> h = listeners;
        if (h == null) return;
        foreach (Delegate d in h.GetInvocationList())
        {
            try { ((Action<CombatFact>)d)(fact); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    private static void Rebuild()
    {
        CombatCoreRules r = Rules;
        Facts = new CombatFactBus();
        Facts.OnFact += Forward;
        // Momentum oynanis durumudur (odul degil): Parry onu azaltir, oldurme kaydi siler. Clash sonucu BladeClash'ten yazilir.
        Facts.OnFact += f => { if (Momentum != null) Momentum.OnFact(f); };
        Threats = new ThreatLedger();
        Actions = new ActionResolver(r.action);
        Budget = new DefenseBudget(r.tempo);
        Counter = new CounterPower(r.tempo);
        Momentum = new ClashMomentumLedger(r.clashMomentum);
        ImpactLimit = new ImpactLimiter(r.impact);
    }

    /// <summary>
    /// Yeni oda / yeni karsilasma: tehditler, eylem durumu, butce ve Karsilik Gucu sifirlanir.
    /// Olgu yolunun ABONELERI korunur (yoneticiler DontDestroyOnLoad olabilir); yalniz kok hafizasi temizlenir.
    /// </summary>
    public static void ResetEncounter()
    {
        CombatCoreRules r = Rules;
        // Eski cozucu degistirilmeden once kesilir ve iptal olaylari yurutuculere dagitilir: yasayan bir oyuncu kalirsa
        // yerel Parry/Dash/saldiri durumu eski calismaya bagli kalmaz (acik savurus kapanir). Normal akista oyuncu
        // sahneyle birlikte yok olur (PlayerSpawnPoint her Gameplay yuklemesinde prefab'dan dogurur; DontDestroyOnLoad yok):
        // o zaman dagitilacak yurutucu yoktur ve Interrupt yalniz eski cozucuyu temiz kapatir.
        ActionResolver old = Actions;
        if (old != null)
        {
            old.Interrupt(Now);
            GameObject player = GameObject.FindWithTag("Player");
            PlayerActionDriver driver = player != null ? player.GetComponent<PlayerActionDriver>() : null;
            if (driver != null) driver.Flush();
            old.Drain(null); // dagitilamayan (yurutucu yok / ic ice cagri) olaylar eski cozucuyle birlikte atilir
        }
        ThreatBridge.ResetEncounter();
        Threats.Clear();
        Actions = new ActionResolver(r.action);
        Budget.ResetEncounter();
        Counter.Reset();
        Momentum.Reset();
        ImpactLimit = new ImpactLimiter(r.impact);
        Facts.Reset();
    }

    /// <summary>Developer Ayarlari asset'i degistirdiginde cagrilir.</summary>
    public static void ReloadRules()
    {
        rules = null;
        Rebuild();
    }

    /// <summary>Kisa yol: birincil olgu yayimla.</summary>
    public static void Publish(CombatFactKind kind, long rootId, float magnitude = 0f, int threatId = 0, int enemyId = 0,
        ThreatQuality quality = ThreatQuality.None, object subject = null)
    {
        CombatFact f = Facts.Primary(kind, rootId, Now);
        f.magnitude = magnitude;
        f.threatId = threatId;
        f.enemyId = enemyId;
        f.quality = quality;
        f.subject = subject;
        Facts.Publish(f);
    }
}
