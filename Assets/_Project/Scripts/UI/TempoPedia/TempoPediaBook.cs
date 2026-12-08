using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// TempoPedia calisma katmani: Ebe'nin defterini mevcut olaylardan besler (yeni oynanis kurali yok, yalniz sayar).
///  - Ilk karsilasma: EnemyBase.ActiveEnemies taranir; gorulen tur "seen:" bayragi alir, sayfasi acilir.
///  - Oldurme: EnemyBase.OnAnyEnemyKilled (yariga dusen dusman da bu yoldan olur). Egitim kuklasi ve yanki kopyasi sayilmaz.
///  - Savunma olgulari (CombatCore olgu yolu, birincil): Parry, Kusursuz Parry, Dash, son an kacinma, kazanilan/esit
///    carpisma, Kanli Kabul, saptirma isabeti, cifte kirilma. Onsezi okumasi: OnseziSystem.Reads artisi (duyuru ayarindan bagimsiz).
///  - Olum: son hasar olgusunun sahibi ve hamlesi tutulur; kosu olumle bitince (EconomyManager.OnRunEnded) PediaRules.RecordDeath.
///  - Muhurdar ve armagan: SealBoonRun.Owned taranir. T3: TempoManager kademesi.
///  - Donan saniye anlari (K60): cozulen gercek tehdit anini "karsilasildi" yapar; tehdide karsi dogru karsilik (anin
///    "Dene"sinin saydigi olgu) anin basari sayacini arttirir ("ogrenildi" bundan okunur, oldurme sayisindan degil).
/// Yeni satir yazilinca "DEFTERE YAZILDI" anı tek duyuru servisinden (CombatCallout) gecer; ayni yazi butcesi.
/// Kayit SaveManager'in olagan kaydiyla diske gider (SaveData.pedia).
/// </summary>
[DefaultExecutionOrder(-50)]
public class TempoPediaBook : MonoBehaviour
{
    public const string CalloutLine = "pedia.line";
    public const string CalloutTrialStart = "pedia.trial.start";
    public const string CalloutTrialDone = "pedia.trial.done";
    private const float ScanSeconds = 0.25f;

    private static TempoPediaBook instance;
    private static TempoPediaTuningSO asset;
    private static bool assetLoaded;
    private static readonly TempoPediaSaveState scratch = new TempoPediaSaveState(); // kayitsiz sahne (deneme)

    /// <summary>Defterde bir sey degisti (panel yeniden cizer).</summary>
    public static event Action Changed;
    /// <summary>
    /// Savunma/sayac olgusu: anahtar ve sayilan olgu (Onsezi okumasinda olgu yoktur: bos). "Dene" alistirmasi bunu dinler ve
    /// olgunun kendi yankisina ait olup olmadigina bakar.
    /// </summary>
    public static event Action<string, CombatFact> Counted;

    public static TempoPediaTuningSO Asset
    {
        get
        {
            if (!assetLoaded)
            {
                assetLoaded = true;
                asset = Resources.Load<TempoPediaTuningSO>(TempoPediaTuningSO.ResourcePath);
            }
            return asset;
        }
    }

    public static PediaTuning Tuning => Asset != null ? Asset.ToTuning() : PediaTuning.Default;

    public static TempoPediaSaveState State
    {
        get
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.data : null;
            if (d == null) return scratch;
            if (d.pedia == null) d.pedia = new TempoPediaSaveState();
            return d.pedia;
        }
    }

    public static bool InHub => SceneManager.GetActiveScene().name == "Hub";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        asset = null;
        assetLoaded = false;
        Changed = null;
        Counted = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        RegisterCallouts();
        if (instance != null) return;
        var go = new GameObject("TempoPediaBook");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<TempoPediaBook>();
    }

    /// <summary>Defterin anlari tek duyuru servisinin katalogunda (geri-bildirim-dili.md; 2B genislemesi).</summary>
    public static void RegisterCallouts()
    {
        CalloutCatalog.Register(CalloutSpec.Of(CalloutLine, "DEFTERE YAZILDI", CalloutCatalog.VioletSoft, 22, CalloutKind.Lesson, CalloutAudience.Progress, "¶"));
        CalloutCatalog.Register(CalloutSpec.Of(CalloutTrialStart, "YANKI UYANDI", CalloutCatalog.Cyan, 70, CalloutKind.Announcement, CalloutAudience.World, ""));
        CalloutCatalog.Register(CalloutSpec.Of(CalloutTrialDone, "ALIŞTIRMA TAMAM", CalloutCatalog.Amber, 80, CalloutKind.Announcement, CalloutAudience.Progress, ""));
    }

    // ---------------------------------------------------------------- yasam dongusu

    private readonly Dictionary<int, string> idToKey = new Dictionary<int, string>();
    private float nextScan;
    private readonly HashSet<int> sealSeen = new HashSet<int>();
    private int lastTier = -1;
    private int lastReads = -1;
    private PlayerCombat player;
    private HashSet<string> openBefore;

    // Son hasar (olum ipucu icin). Gercek zaman: olum aninda yavas cekim olabilir.
    private readonly PediaHurtMemory lastHurt = new PediaHurtMemory();

    private void OnEnable()
    {
        EnemyBase.OnAnyEnemyKilled += HandleKilled;
        CombatCore.AddFactListener(HandleFact);
        EconomyManager.OnRunEnded += HandleRunEnded;
        SceneManager.activeSceneChanged += HandleScene;
    }

    private void OnDisable()
    {
        EnemyBase.OnAnyEnemyKilled -= HandleKilled;
        CombatCore.RemoveFactListener(HandleFact);
        EconomyManager.OnRunEnded -= HandleRunEnded;
        SceneManager.activeSceneChanged -= HandleScene;
    }

    private void HandleScene(Scene from, Scene to)
    {
        idToKey.Clear();
        // Oturum ici kimlikler sahneyle olur ve yeniden kullanilabilir: eski odanin muhurlu elitleri yeni odadakini
        // "goruldu" saydirmasin. Kalici bilgi (bayrak, sayac) kayittadir; bu yalniz oda ici tekrar sayimi onler.
        sealSeen.Clear();
        lastHurt.Clear(); // eski sahnenin dusmani artik yok: darbesi sonraki olumun ipucu olamaz
        player = null;
        lastTier = -1;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + ScanSeconds;
        Scan();
    }

    /// <summary>Gorulen dusmanlar, armaganlar ve Tempo kademesi.</summary>
    public void Scan()
    {
        PollOnsezi();
        TempoPediaSaveState s = State;
        bool changed = false;
        BeginChange();
        IReadOnlyList<EnemyBase> list = EnemyBase.ActiveEnemies;
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            string key = KeyOf(e);
            if (key == null) continue;
            idToKey[ThreatBridge.EntityId(e)] = key;
            if (e.IsAlive && s.SetFlag(PediaRules.SeenFlag(key))) changed = true;
        }

        // Mühürlü elit (3A): elit basina bir kez (Muhurdar sayaci), sayfa bayragi.
        IReadOnlyList<EliteSeal> seals = EliteSeal.Live;
        for (int i = 0; i < seals.Count; i++)
        {
            EliteSeal seal = seals[i];
            if (seal == null || seal.Owner == null || !sealSeen.Add(ThreatBridge.EntityId(seal.Owner))) continue;
            s.SetFlag(PediaRules.SealedEliteFlag);
            s.Add(PediaRules.SealedSeenKey((int)seal.Keeper));
            changed = true;
        }

        foreach (KeyValuePair<BoonId, BoonRarity> pair in SealBoonRun.Owned)
        {
            BoonDef def = SealBoonCatalog.Get(pair.Key);
            if (def == null) continue;
            changed |= s.SetFlag(PediaRules.BoonFlag(pair.Key.ToString()));
            changed |= s.SetFlag(PediaRules.KeeperFlag((int)def.keeper));
            if (def.IsTwin) changed |= s.SetFlag(PediaRules.KeeperFlag((int)def.partner));
        }

        int tier = TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : -1;
        if (tier >= 3 && lastTier >= 0 && lastTier < 3 && !TempoPediaTrials.Active)
        {
            s.Add(PediaRules.KeyTierT3);
            changed = true;
        }
        if (tier >= 0) lastTier = tier;
        EndChange(changed);
    }

    /// <summary>Dusmanin defter anahtari (EnemySO varlik adi); kukla, yanki kopyasi ve verisiz dusman icin null.</summary>
    public static string KeyOf(EnemyBase e)
    {
        if (e == null || e.EnemyData == null) return null;
        if (!e.EnemyData.countsForProgression || TempoPediaTrials.IsEcho(e)) return null;
        string n = e.EnemyData.name;
        int clone = n.IndexOf("(Clone)", StringComparison.Ordinal);
        return clone > 0 ? n.Substring(0, clone).Trim() : n;
    }

    private void HandleKilled(EnemyBase e)
    {
        string key = KeyOf(e);
        if (key == null) return;
        BeginChange();
        TempoPediaSaveState s = State;
        s.SetFlag(PediaRules.SeenFlag(key)); // gormeden olduren (tek vurusta, taramadan once) da gormus sayilir
        s.Add(PediaRules.KillKey(key));
        if (EliteSeal.Of(e) != null) s.Add(PediaRules.SealedEliteKills);
        EndChange(true);
    }

    private void HandleFact(CombatFact f)
    {
        string key = null;
        switch (f.kind)
        {
            case CombatFactKind.Parry: key = PediaRules.KeyParry; break;
            case CombatFactKind.PerfectParry: key = PediaRules.KeyPerfectParry; break;
            case CombatFactKind.Dodge: key = PediaRules.KeyDodge; break;
            case CombatFactKind.LastMomentDodge: key = PediaRules.KeyLastMomentDodge; break;
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.ClashEven: key = PediaRules.KeyClash; break;
            case CombatFactKind.BloodAccept: key = PediaRules.KeyBloodAccept; break;
            case CombatFactKind.ProjectileReflectHit: key = PediaRules.KeyDeflect; break;
            case CombatFactKind.DoubleBreak: key = PediaRules.KeyDoubleBreak; break; // her zaman ikincil olgu
            case CombatFactKind.BalanceBroken: key = PediaRules.KeyBalanceBreak; break; // 3B: Muhafiz alistirmasi
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
                if (f.depth == 0)
                {
                    NoteHurt(f);
                    NoteMoment(f, null, null); // isabet eden tehdit de "karsilasildi" (basari degil)
                }
                return;
            default: return;
        }
        if (f.depth != 0 && f.kind != CombatFactKind.DoubleBreak) return; // yalniz birincil olgu (tek tehdit, tek sayi)
        Count(key, f);
        // 3B alistirmalari: Dash'in neyden kacirdigi (kizil yakin darbe ya da alan). Ayni olgunun ikinci okunusu, yeni olay degil.
        string derived = null;
        if ((f.kind == CombatFactKind.Dodge || f.kind == CombatFactKind.LastMomentDodge) && f.threatId != 0)
        {
            ThreatRecord r = CombatCore.Threats.Get(f.threatId);
            if (r == null) return;
            if (r.info.weight == ThreatWeight.Area) derived = PediaRules.KeyDodgeArea;
            else if (!r.info.parryable && !r.info.isProjectile) derived = PediaRules.KeyDodgeRed;
            if (derived != null) Count(derived, f);
        }
        if (f.depth == 0) NoteMoment(f, key, derived);
    }

    /// <summary>
    /// K60: olguyu donan saniye anlarina isler (DonanSaniyeRules.NoteFact). Yalniz ilerlemeye sayilan gercek dusmanin
    /// tehdidi/olgusu (kukla ve yanki KeyOf ile elenir; "Dene" surerken hic). Tehdit kimligi verilmis ama kaydi defterden
    /// dusmusse sahip bilinmez: bir sey yazilmaz (tahmin yok). Batch gerileme kosularinda donan saniye kapaliyken
    /// (DonanSaniye.SuppressedInBatch) defter de anlara dokunmaz: o kosularin olctugu defter durumu degismesin.
    /// </summary>
    private void NoteMoment(CombatFact f, string key, string key2)
    {
        if (DonanSaniye.SuppressedInBatch || TempoPediaTrials.Active) return;
        ThreatRecord r = f.threatId != 0 && CombatCore.Threats != null ? CombatCore.Threats.Get(f.threatId) : null;
        if (f.threatId != 0 && r == null) return;
        int ownerId = r != null ? r.info.ownerId : f.enemyId;
        if (ownerId == 0) return;
        EnemyBase owner = null;
        IReadOnlyList<EnemyBase> list = EnemyBase.ActiveEnemies;
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null && ThreatBridge.EntityId(list[i]) == ownerId) { owner = list[i]; break; }
        string ownerKey = owner != null ? KeyOf(owner) : null;
        if (owner == null) idToKey.TryGetValue(ownerId, out ownerKey); // olen sahibin (patlayan Kor) son bilinen turu
        if (ownerKey == null) return;
        var t = new DonanSaniyeTehdit
        {
            ownerKey = ownerKey,
            parryable = r != null && r.info.parryable,
            projectile = r != null && r.info.isProjectile,
            area = r != null && r.info.weight == ThreatWeight.Area,
            sealedElite = owner != null && EliteSeal.Of(owner) != null,
        };
        SaveData d = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        bool autoClosed = !TempoSettings.DonanSaniye
                          || DonanSaniyeRules.AutoExhausted(State, DonanSaniye.Ayar, d != null ? d.totalRunsPlayed : 0);
        BeginChange();
        EndChange(DonanSaniyeRules.NoteFact(State, DonanSaniyeRules.Anlar, t, r != null, key, key2, autoClosed));
    }

    /// <summary>Onsezi okumalari: sistemin kendi sayacindaki artis (sayac kosu basinda sifirlanir; dusus yeni taban olur).</summary>
    private void PollOnsezi()
    {
        int reads = OnseziSystem.Reads;
        if (lastReads < 0 || reads < lastReads)
        {
            lastReads = reads;
            return;
        }
        int gained = Mathf.Min(reads - lastReads, 50);
        lastReads = reads;
        for (int i = 0; i < gained; i++) Count(PediaRules.KeyOnsezi, default);
    }

    /// <summary>Sayaci arttirir. "Dene" sirasinda (Hub) yalniz alistirmaya gider: Hub'da defter sayaci biriktirilmez.</summary>
    private void Count(string key, CombatFact f)
    {
        if (TempoPediaTrials.Active)
        {
            Counted?.Invoke(key, f);
            return;
        }
        BeginChange();
        State.Add(key);
        EndChange(true);
        Counted?.Invoke(key, f);
    }

    private void NoteHurt(CombatFact f)
    {
        if (!idToKey.TryGetValue(f.enemyId, out string key))
        {
            // Tarama olmeden once gelen darbe (ilk karede dogan dusman): canlilar arasinda ara.
            foreach (EnemyBase e in EnemyBase.ActiveEnemies)
                if (e != null && ThreatBridge.EntityId(e) == f.enemyId) { key = KeyOf(e); break; }
        }
        ThreatRecord r = f.threatId != 0 ? CombatCore.Threats.Get(f.threatId) : null;
        lastHurt.Note(key, r != null ? r.info.attackKey : null, Time.unscaledTime);
    }

    private void HandleRunEnded(RunEndInfo info)
    {
        // Tamamlanan ya da terk edilen kosu deftere olum yazmaz ama hasar baglami yine temizlenir (sonraki kosuya tasinmaz).
        bool death = !info.completed && !info.abandoned;
        if (death) BeginChange();
        lastHurt.EndRun(State, death, Time.unscaledTime, Tuning);
        if (death) EndChange(true, false); // kosu sonu: duyuru yok (olum ekrani acik); Hub'da defter isaretli
    }

    // ---------------------------------------------------------------- yeni satir algisi

    private void BeginChange()
    {
        openBefore = PediaRules.OpenLines(TempoPediaCatalog.Pages, State, Tuning);
    }

    private void EndChange(bool changed, bool announce = true)
    {
        if (!changed) return;
        HashSet<string> after = PediaRules.OpenLines(TempoPediaCatalog.Pages, State, Tuning);
        string fresh = null;
        if (openBefore != null)
            foreach (string id in after)
                if (!openBefore.Contains(id)) { fresh = id; break; }
        openBefore = null;
        Changed?.Invoke();
        if (fresh == null || !announce || InHub) return;
        if (player == null) player = FindAnyObjectByType<PlayerCombat>();
        if (player == null) return;
        PediaPage page = TempoPediaCatalog.Get(fresh.Split('#')[0]);
        string title = page != null ? page.title.ToUpperInvariant() : null;
        CombatCallout.Show(CalloutLine, player.transform.position + Vector3.up * 2.7f, title != null ? "DEFTERE YAZILDI · " + title : null);
    }

    /// <summary>Dis kaynaklarin (panel, alistirma) degisiklik bildirimi.</summary>
    public static void NotifyChanged() => Changed?.Invoke();

    /// <summary>
    /// Dis kaynagin deftere yazmasi (3B donan saniye): yeni yazilan satir olagan yoldan duyurulur ("DEFTERE YAZILDI").
    /// Defter calismiyorsa (kayitsiz sahne) yalniz yazar.
    /// </summary>
    public static void Write(Action<TempoPediaSaveState> change, bool announce = true)
    {
        if (change == null) return;
        if (instance == null)
        {
            change(State);
            Changed?.Invoke();
            return;
        }
        instance.BeginChange();
        change(State);
        instance.EndChange(true, announce);
    }
}
