using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Kosu sahnesinde yoldas akisi (3C). Sahne ve cekirdek dosyalari degismez: RoomManager'in oda durumunu izler.
/// - Kapi: oda temizlenip kapilar acilinca, sonraki oda savas odasiysa (boss/mini boss dahil) ve cagri hakki varsa ekranin
///   altinda "cagir" karti cikar; Etkilesim tusu yoldaslari sirayla secer (yarali olan sargili ve sonuk, secilemez).
///   Secim sonraki odaya tasinir; oda baslayinca cagri harcanir (kosu basina 1, yoldas seviyesi 3'te 2).
/// - Oda: yoldas odanin sonuna kadar kalir, sonraki odaya gecmez. Ayakta bitirdiyse birlikte bitirilen oda (bag +1, deneyim +1).
/// - Bag/ani: cagri +1, koruma +2 (kritik +3), kurtardi +3, senin icin dustu +5 (borc), fedakar olum +10 (kademe basina bir).
///   Sinirlar CompanionRunState'tedir (oda 3 / kosu 6 koruma...). Koruma ani yoldasin "beni koru" kirginligini bitirir.
/// - K35: oda Elyra'nin evi ise (ElyraMahalle, gorev kapisindan) dekor kurulur ve oda kapanisi isNareHomeRoom = true verir.
/// </summary>
public class CompanionField : MonoBehaviour
{
    public static CompanionField Current { get; private set; }

    /// <summary>Son savas satirlari (olay:satir); test icin, en fazla 32.</summary>
    public static readonly List<string> Barks = new List<string>();
    /// <summary>Bu oturumdaki yoldas olaylari (test icin): "koruma:elyra", "dustu:elyra", "oda:elyra"...</summary>
    public static readonly List<string> Events = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Barks.Clear(); Events.Clear(); Current = null; }

    private bool roomRunning;
    private bool roomStartedOnce;
    private CompanionAgent agent;
    private readonly KillTogetherLedger<EnemyBase> kills = new KillTogetherLedger<EnemyBase>();
    private readonly List<EnemyBase> killScratch = new List<EnemyBase>();
    private bool songSawYouThisRoom;
    private CombatFactBus bus;
    /// <summary>K35: bu oda Elyra'nin evi (gorev kapisindan secildi). Oda baslarken yazilir, kapaninca OnRoomCleared'a gider.</summary>
    private bool homeRoom;
    public bool HomeRoom => homeRoom;

    public CompanionAgent Agent => agent;
    public EnemyBase PlayerLastHit { get; private set; }

    // kapi karti
    private GameObject card;
    private Image cardFace;
    private TMP_Text cardInitial, cardName, cardInfo, cardLine;
    private string waitLine = "";

    public static void EnsureInScene(Scene scene)
    {
        if (Current != null || RoomManager.Instance == null) return;
        var go = new GameObject("YoldasAlani");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<CompanionField>();
    }

    private void Awake()
    {
        Current = this;
        EnemyBase.OnAnyDamageResolved += HandleDamage;
        EnemyBase.OnAnyEnemyKilled += HandleKilled;
        EconomyManager.OnRunEnded += HandleRunEnded;
    }

    private void OnDestroy()
    {
        EnemyBase.OnAnyDamageResolved -= HandleDamage;
        EnemyBase.OnAnyEnemyKilled -= HandleKilled;
        EconomyManager.OnRunEnded -= HandleRunEnded;
        if (bus != null) bus.OnFact -= HandleFact;
        if (Current == this) Current = null;
    }

    private void Update()
    {
        if (bus != CombatCore.Facts)
        {
            if (bus != null) bus.OnFact -= HandleFact;
            bus = CombatCore.Facts;
            if (bus != null) bus.OnFact += HandleFact;
        }
        RoomManager rm = RoomManager.Instance;
        if (rm == null) return;
        if (rm.isRoomActive && !roomRunning) BeginRoom();
        else if (!rm.isRoomActive && roomRunning) EndRoom();
        UpdateDoorCard(rm);
    }

    /// <summary>Kare sonu: oldurucu darbe olayi gelmeyen (ya da olumden once gelmis olan) bekleyen olumleri coz.</summary>
    private void LateUpdate() { FlushKills(); }

    // ---------------------------------------------------------------- oda

    private void BeginRoom()
    {
        roomRunning = true;
        roomStartedOnce = true;
        songSawYouThisRoom = false;
        // K35: odanin kararli kimligi, kosunun gorev kapisi secimi ve sirasi birlikte (ElyraMahalleRules.IsHomeRoom).
        homeRoom = ElyraMahalle.IsHomeRoom(RoomManager.Instance != null ? RoomManager.Instance.currentRoomData : null);
        if (homeRoom)
        {
            ElyraMahalle.Dress(gameObject.scene);
            ElyraMahalle.Events.Add("ev:" + (RunManager.Instance != null ? RunManager.Instance.roomsCleared : -1));
        }
        CompanionRunState run = IliskiService.Run;
        run.BeginRoom();
        string id = run.ConsumeCall();
        HideCard();
        if (string.IsNullOrEmpty(id)) return;
        IliskiSaveState all = IliskiService.Data;
        if (all == null || !CompanionRules.Available(all.Get(id), IliskiService.DayIndex)) { run.activeCompanion = ""; return; }
        IliskiRules.AddBond(all.Get(id), IliskiRules.BondCall);
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        Vector3 at = p != null ? p.transform.position + new Vector3(-1.5f, -0.8f, 0f) : Vector3.zero;
        agent = CompanionAgent.Spawn(id, this, at);
        run.roomCompanion = id; // bu odada gercekten sahada (K43: Ozan'in son boss odasinda bulunmasi buradan okunur)
        Events.Add("cagri:" + id);
    }

    private void EndRoom()
    {
        roomRunning = false;
        FlushKills(); // odanin son olumu yoldas ayrilmadan cozulsun
        CompanionRunState run = IliskiService.Run;
        IliskiSaveState all = IliskiService.Data;
        string id = run.activeCompanion;
        bool standing = agent != null && agent.Standing;
        if (all != null && !string.IsNullOrEmpty(id))
        {
            NpcBondState s = all.Get(id);
            if (standing && run.TryCountRoomTogether())
            {
                IliskiRules.AddBond(s, IliskiRules.BondRoomTogether);
                AddXp(s, CompanionRules.XpRoomTogether);
                Events.Add("oda:" + id);
            }
            if (standing) agent.Bark("oda-bitti", true);
            if (id == NpcIds.Lilith) LilithRoomEnd(all, s, run);
        }
        int cleared = RunManager.Instance != null ? RunManager.Instance.roomsCleared : 0;
        int common = RunManager.Instance != null && RunManager.Instance.roomSequence != null ? RunManager.Instance.roomSequence.Count : 0;
        // K35: evde temizlenen oda mahalle bayragini acar (kosullar IliskiDirector'da: gorev adimi, Elyra ayakta, oda bitti).
        IliskiService.RoomCleared(cleared, id, standing, homeRoom, cleared <= common);
        homeRoom = false;
        if (agent != null) StartCoroutine(Leave(agent));
        agent = null;
        run.activeCompanion = "";
        // Kosuyu bitiren oda son paneli olmadan kapandiysa (rota verisi olmayan duzen) kosu bitisinin tek kaydi bu
        // odanin kapanisindan ONCE yazilmistir: birlikte bitirilen odanin bagi ve deneyimi de diske girsin (K40).
        if (all != null && EconomyManager.Instance != null && EconomyManager.Instance.RunEndCommitted)
            SaveManager.Instance?.Save();
    }

    private static void LilithRoomEnd(IliskiSaveState all, NpcBondState s, CompanionRunState run)
    {
        // "Beni sus diye mi getirdin?": Lilith'le uc oda ve hic bitirme birakmamak.
        if (run.finishesThisRoom > 0) { s.idleFinisherStreak = 0; return; }
        s.idleFinisherStreak++;
        if (s.idleFinisherStreak >= CompanionRules.StreakForGrudge)
        {
            s.idleFinisherStreak = 0;
            if (IliskiRules.StartGrudge(s, "sus", IliskiService.DayIndex)) Events.Add("kirgin:lilith:sus");
        }
    }

    private IEnumerator Leave(CompanionAgent a)
    {
        yield return new WaitForSeconds(1.4f);
        if (a != null) Destroy(a.gameObject);
    }

    private void AddXp(NpcBondState s, float xp)
    {
        int before = CompanionRules.Level(s);
        int after = CompanionRules.AddXp(s, xp);
        if (after > before)
        {
            Events.Add("seviye:" + s.id + ":" + after);
            if (agent != null && agent.id == s.id) { agent.level = after; agent.Bark("kademe", true); }
        }
    }

    // ---------------------------------------------------------------- yoldas olaylari

    public void OnGuardMoment(CompanionAgent a, EnemyBase attacker, bool critical)
    {
        IliskiSaveState all = IliskiService.Data;
        if (all == null) return;
        NpcBondState s = all.Get(a.id);
        int day = IliskiService.DayIndex;
        Events.Add("koruma:" + a.id);
        if (!IliskiService.Run.TryCountGuard()) return;
        IliskiRules.AddBond(s, critical ? IliskiRules.BondGuardCritical : IliskiRules.BondGuard);
        string enemy = attacker != null && attacker.EnemyData != null ? attacker.EnemyData.enemyName : "";
        IliskiRules.Remember(s, MemoryKinds.Koruma, day, enemy: enemy, context: critical ? "kritik" : "");
        AddXp(s, CompanionRules.XpGuardSurvived);
        // Yoldasin "beni koru" kirginliklari bir koruma aniyla biter.
        if (s.Grudging && CompanionRules.GuardForgives(s.grudge) && IliskiRules.Forgive(all, s, day, out bool breakup))
            Events.Add((breakup ? "ayrilik:" : "barisma:") + a.id);
    }

    public void OnCompanionSaved(CompanionAgent a, EnemyBase attacker)
    {
        IliskiSaveState all = IliskiService.Data;
        if (all == null || !IliskiService.Run.TryCountSave()) return;
        NpcBondState s = all.Get(a.id);
        IliskiRules.AddBond(s, IliskiRules.BondSaved);
        IliskiRules.Remember(s, MemoryKinds.Kurtardi, IliskiService.DayIndex, enemy: attacker != null && attacker.EnemyData != null ? attacker.EnemyData.enemyName : "");
        IliskiRules.Queue(s, "gumus:kurtardi");
        Events.Add("kurtardi:" + a.id);
        a.Bark("kurtardi", true);
    }

    public void OnCompanionDown(CompanionAgent a, bool forPlayer)
    {
        IliskiSaveState all = IliskiService.Data;
        if (all == null) return;
        NpcBondState s = all.Get(a.id);
        int day = IliskiService.DayIndex;
        bool firstFall = !IliskiRules.HasMemory(s, MemoryKinds.Dustu);
        IliskiService.Run.companionDownThisRoom = true;
        if (CompanionRules.Fall(s, day)) Events.Add("kirgin:" + a.id + ":hep-one-atiyorsun");
        if (firstFall) IliskiRules.Queue(s, "gumus:ilk-dusus");
        Events.Add("dustu:" + a.id);
        if (forPlayer)
        {
            // Senin icin dustu: kademe basina bir kez bag +5 ve borc.
            string tier = IliskiRules.TierKey(s.Tier);
            bool already = false;
            foreach (NpcMemory m in s.memories) if (m.kind == MemoryKinds.SeninIcinDustu && m.context == tier) already = true;
            IliskiRules.Remember(s, MemoryKinds.SeninIcinDustu, day, context: tier);
            if (!already) IliskiRules.AddBond(s, IliskiRules.BondFellForYou);
            IliskiRules.Remember(s, MemoryKinds.Borc, day);
            IliskiRules.Queue(s, "altin:borc");
            Events.Add("senin-icin-dustu:" + a.id);
        }
        IliskiService.NotifyChanged();
    }

    public void OnFinisher(CompanionAgent a, EnemyBase e, bool joint)
    {
        CompanionRunState run = IliskiService.Run;
        run.finishesThisRoom++;
        Events.Add((joint ? "duraksama:" : "bitirdi:") + a.id);
        IliskiSaveState all = IliskiService.Data;
        if (all == null || a.id != NpcIds.Lilith) return;
        NpcBondState s = all.Get(a.id);
        if (run.finishesThisRoom == 1 && s.promises.Remove("lilith-bitirsin"))
        {
            IliskiRules.AddBond(s, IliskiRules.BondPromiseKept);
            Events.Add("soz:lilith");
        }
        if (s.Grudging && s.grudge == "sus" && IliskiRules.Forgive(all, s, IliskiService.DayIndex, out bool breakup))
            Events.Add((breakup ? "ayrilik:" : "barisma:") + a.id);
    }

    public void NoteCompanionHit(EnemyBase e) { if (e != null) kills.NoteCompanionHit(e, Time.time); }

    public void NoteBark(string id, string battleEvent, string line)
    {
        Barks.Add(id + ":" + battleEvent + ":" + line);
        while (Barks.Count > 32) Barks.RemoveAt(0);
    }

    // ---------------------------------------------------------------- dovus olaylari

    private void HandleDamage(EnemyBase e, EnemyDamageResult r)
    {
        if (e == null) return;
        GameObject inst = r.payload.instigator;
        bool byPlayer = inst != null ? inst.CompareTag("Player") || inst.GetComponentInParent<PlayerCombat>() != null
            : r.payload.damageSource == EnemyDamageSource.PlayerAttack || r.payload.damageSource == EnemyDamageSource.PlayerFinisher;
        if (byPlayer)
        {
            PlayerLastHit = e;
            kills.NotePlayerHit(e, Time.time);
            if (agent != null) agent.OnPlayerHit(e);
        }
        // Olum olayi oldurucu darbenin olayindan ONCE gelebilir: son temas yazildiktan sonra coz.
        if (r.killed) ResolveKill(e);
    }

    private void HandleKilled(EnemyBase e)
    {
        if (e == null || agent == null || !agent.Standing) return;
        // Karar burada verilmez: oyuncunun oldurucu darbesinin olayi (son oyuncu temasi) bu olaydan sonra gelebilir.
        // Oldurucu darbenin olayi gelince (HandleDamage), gelmezse kare sonunda (LateUpdate) cozulur.
        kills.NoteKilled(e, Time.time);
    }

    private void FlushKills()
    {
        if (kills.PendingCount == 0) return;
        killScratch.Clear();
        kills.CollectPending(killScratch);
        for (int i = 0; i < killScratch.Count; i++) ResolveKill(killScratch[i]);
        killScratch.Clear();
    }

    private void ResolveKill(EnemyBase e)
    {
        if (!kills.TryResolve(e, out bool together, out bool playerStole) || agent == null) return;
        if (together && IliskiService.Run.TryCountKillTogether())
        {
            IliskiSaveState all = IliskiService.Data;
            if (all != null) AddXp(all.Get(agent.id), CompanionRules.XpKillTogether);
            Events.Add("birlikte:" + agent.id);
            // Son odanin son olumu: karar oldurucu darbenin olayini bekledigi icin kosu bitisinin tek kaydindan SONRA
            // verilir (EnemyBase.Die -> RoomManager.OnEnemyDied -> EndRun). Bu XP de diske girsin.
            if (all != null && EconomyManager.Instance != null && EconomyManager.Instance.RunEndCommitted)
                SaveManager.Instance?.Save();
        }
        // Elyra: "Bu benimdi." (son darbeyi oyuncu vurdu, Elyra az once vurmustu)
        if (agent.id == NpcIds.Elyra && playerStole) agent.Bark("bu-benimdi", false);
    }

    private void HandleFact(CombatFact f)
    {
        if (agent == null || !agent.Standing || agent.id != NpcIds.Ozan || songSawYouThisRoom || !f.IsPrimary) return;
        if (f.kind != CombatFactKind.PerfectParry && f.kind != CombatFactKind.LastMomentDodge) return;
        // Ozan: sarkinin Onsezi kipirtisi tam o saldirida: "sarkim seni gordu" (bag vermez, gumus acar).
        songSawYouThisRoom = true;
        IliskiSaveState all = IliskiService.Data;
        if (all == null) return;
        NpcBondState s = all.Get(NpcIds.Ozan);
        if (!IliskiRules.HasMemory(s, MemoryKinds.SarkimSeniGordu))
        {
            IliskiRules.Remember(s, MemoryKinds.SarkimSeniGordu, IliskiService.DayIndex);
            IliskiRules.Queue(s, "gumus:sarkim-seni-gordu");
            Events.Add("sarkim:ozan");
        }
    }

    private void HandleRunEnded(RunEndInfo info)
    {
        if (info.completed || info.abandoned || agent == null) return;
        // Fedakar olum: son 4 sn icinde koruma ani ve o sirada yoldas kritik candaydi.
        if (!CompanionRules.IsSacrificialDeath(Time.time, agent.LastGuardTime, agent.CriticalAtLastGuard, false)) return;
        IliskiSaveState all = IliskiService.Data;
        if (all == null) return;
        NpcBondState s = all.Get(agent.id);
        string tier = IliskiRules.TierKey(s.Tier);
        bool already = false;
        foreach (NpcMemory m in s.memories) if (m.kind == MemoryKinds.Fedakar && m.context == tier) already = true;
        IliskiRules.Remember(s, MemoryKinds.Fedakar, IliskiService.DayIndex, context: tier, permanent: true);
        if (!already) IliskiRules.AddBond(s, IliskiRules.BondSacrifice);
        s.seen.Remove("altin:fedakar");
        IliskiRules.Queue(s, "altin:fedakar");
        Events.Add("fedakar:" + agent.id);
    }

    // ---------------------------------------------------------------- kapi karti

    private static bool NextRoomIsCombat()
    {
        RoomSO next = RunManager.Instance != null ? RunManager.Instance.GetNextRoom() : null;
        if (next == null) return false;
        return next.isBossRoom || next.encounterType == EncounterType.MiniBoss || (next.waves != null && next.waves.Count > 0);
    }

    private static bool DoorsOpen()
    {
        foreach (RewardDoor d in FindObjectsByType<RewardDoor>(FindObjectsSortMode.None))
            if (d.State == RewardDoor.DoorState.Unlocked) return true;
        return false;
    }

    /// <summary>Cagrilabilir yoldaslar (kilidi acik, yarali degil).</summary>
    public static List<string> Callable()
    {
        var list = new List<string>();
        IliskiSaveState all = IliskiService.Data;
        if (all == null) return list;
        foreach (string id in NpcIds.Companions)
            if (CompanionRules.Available(all.Get(id), IliskiService.DayIndex)) list.Add(id);
        return list;
    }

    /// <summary>Kapidaki secimi bir sonrakine gecirir (yok -> ilk -> ... -> yok). Test de cagirir.</summary>
    public static string CycleCall()
    {
        CompanionRunState run = IliskiService.Run;
        List<string> ids = Callable();
        if (!run.CanCall || ids.Count == 0) { run.pendingCall = ""; return ""; }
        int i = ids.IndexOf(run.pendingCall);
        run.pendingCall = i + 1 < ids.Count ? ids[i + 1] : "";
        return run.pendingCall;
    }

    public static bool DoorCardVisible => Current != null && Current.card != null && Current.card.activeSelf;

    private void UpdateDoorCard(RoomManager rm)
    {
        CompanionRunState run = IliskiService.Run;
        IliskiSaveState all = IliskiService.Data;
        bool show = all != null && !rm.isRoomActive && roomStartedOnce && run.CanCall && DoorsOpen() && NextRoomIsCombat()
            && HasAnyCompanion(all);
        if (!show) { HideCard(); return; }
        if (card == null) BuildCard();
        if (!card.activeSelf)
        {
            card.SetActive(true);
            List<string> ids = Callable();
            waitLine = "";
            if (ids.Count > 0)
            {
                // Hatirlatma (mekanik degil): "Ben burada beklerim, biri cagirirsa..."
                string w = DialoguePicker.PickBattle(IliskiService.Book(ids[0]), all.Get(ids[0]), all, "bekler", Random.Range(0, 999), null);
                if (!string.IsNullOrEmpty(w)) waitLine = NpcIds.DisplayName(ids[0]) + ": " + w;
            }
        }
        if (TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.Interact)) CycleCall();
        RefreshCard(all, run);
    }

    private static bool HasAnyCompanion(IliskiSaveState all)
    {
        foreach (string id in NpcIds.Companions) if (all.Get(id).unlocked) return true;
        return false;
    }

    private void HideCard() { if (card != null && card.activeSelf) card.SetActive(false); }

    private void RefreshCard(IliskiSaveState all, CompanionRunState run)
    {
        string key = TempoKeybinds.KeyName(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Interact));
        string id = run.pendingCall;
        int day = IliskiService.DayIndex;
        if (string.IsNullOrEmpty(id))
        {
            cardFace.color = TempoUITheme.WithAlpha(TempoUITheme.Graphite, 0.9f);
            cardInitial.text = "?";
            cardName.text = "Yoldaş çağır";
            var injured = new List<string>();
            foreach (string c in NpcIds.Companions)
                if (all.Get(c).unlocked && CompanionRules.IsInjured(all.Get(c), day)) injured.Add(NpcIds.DisplayName(c) + " yaralı (" + CompanionRules.InjuredDaysLeft(all.Get(c), day) + " gün)");
            cardInfo.text = "[" + key + "] seç   ·   çağrı " + (run.callsAllowed - run.callsUsed) + " / " + run.callsAllowed
                + (injured.Count > 0 ? "   ·   " + string.Join(", ", injured) : "");
            cardLine.text = waitLine;
        }
        else
        {
            NpcBondState s = all.Get(id);
            cardFace.color = NpcBody.BodyColor(id);
            cardInitial.text = NpcIds.DisplayName(id).Substring(0, 1);
            cardName.text = NpcIds.DisplayName(id) + "  ·  seviye " + CompanionRules.Level(s);
            cardInfo.text = "Sıradaki odada yanında.   [" + key + "] değiştir";
            cardLine.text = "";
        }
    }

    private void BuildCard()
    {
        card = new GameObject("YoldasKarti", typeof(RectTransform));
        card.transform.SetParent(transform, false);
        var canvas = card.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 140;
        var scaler = card.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var box = new GameObject("Kart", typeof(RectTransform)).GetComponent<RectTransform>();
        box.SetParent(card.transform, false);
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f);
        box.pivot = new Vector2(0.5f, 0f);
        box.anchoredPosition = new Vector2(0f, 120f);
        box.sizeDelta = new Vector2(640f, 112f);
        var img = box.gameObject.AddComponent<Image>();
        img.sprite = TempoUITheme.RoundedBox;
        img.type = Image.Type.Sliced;
        img.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.85f);
        img.raycastTarget = false;

        var face = new GameObject("Yuz", typeof(RectTransform)).GetComponent<RectTransform>();
        face.SetParent(box, false);
        face.anchorMin = face.anchorMax = new Vector2(0f, 0.5f);
        face.pivot = new Vector2(0f, 0.5f);
        face.anchoredPosition = new Vector2(18f, 0f);
        face.sizeDelta = new Vector2(76f, 76f);
        cardFace = face.gameObject.AddComponent<Image>();
        cardFace.sprite = TempoUITheme.SoftGlow;
        cardFace.raycastTarget = false;
        cardInitial = Text(face, 40f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright, Vector2.zero, new Vector2(76f, 76f));
        cardInitial.alignment = TextAlignmentOptions.Center;
        var ir = cardInitial.rectTransform;
        ir.anchorMin = Vector2.zero; ir.anchorMax = Vector2.one; ir.offsetMin = ir.offsetMax = Vector2.zero;

        cardName = Text(box, 24f, TempoUITheme.FontRole.Heading, TempoUITheme.TextBright, new Vector2(112f, -14f), new Vector2(510f, 30f));
        cardInfo = Text(box, 16f, TempoUITheme.FontRole.Body, TempoUITheme.TextMuted, new Vector2(112f, -48f), new Vector2(510f, 22f));
        cardLine = Text(box, 16f, TempoUITheme.FontRole.Body, TempoUITheme.VioletSoft, new Vector2(112f, -76f), new Vector2(510f, 22f));
        cardLine.fontStyle = FontStyles.Italic;
        card.SetActive(false);
    }

    private static TMP_Text Text(RectTransform parent, float size, TempoUITheme.FontRole role, Color color, Vector2 at, Vector2 wh)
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
}
