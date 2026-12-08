using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Iliski sisteminin Unity koprusu (3C). Oyun olaylarini IliskiDirector'a iletir, diyalog verisini yukler, Hub'a girince
/// NPC'leri ve Egitim Alani'ni kurar, kosu basinda yoldas sayacini sifirlar. Sahne dosyasi degismez.
/// Dinlenen olaylar: sahne yuklenmesi (Hub giris / kosu cikisi), EconomyManager.OnRunEnded (olum, son), EnemyBase.OnAnyEnemyKilled
/// (boss -> Ozan dizesi), HikayeOlaylari.OnEvent (3A/3F), HeroFormState.OnFormChanged (form secimi), TempoPediaBook.Changed.
/// </summary>
public static class IliskiService
{
    public const string HubScene = "Hub";

    private static readonly Dictionary<string, DialogueBook> books = new Dictionary<string, DialogueBook>(StringComparer.Ordinal);
    private static bool inHub;
    private static bool pendingRebirth;
    private static string lastScene = "";

    /// <summary>Kosu ici yoldas sayaci (kosu basinda yenilenir).</summary>
    public static CompanionRunState Run { get; private set; } = new CompanionRunState();
    /// <summary>Son olaylarda kuyruga giren konusmalar ("npc:sahne"); test ve rapor icin, en fazla 64.</summary>
    public static readonly List<string> Log = new List<string>();
    /// <summary>Iliski durumu degisti (NPC isaretleri yenilenir).</summary>
    public static event Action Changed;
    /// <summary>Son yenilen boss anahtari (3F icin bilgi).</summary>
    public static string LastBossKey { get; private set; } = "";

    public static IliskiSaveState Data
    {
        get
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.data : null;
            if (d == null) return null;
            if (d.iliski == null) d.iliski = new IliskiSaveState();
            d.iliski.Ensure();
            return d.iliski;
        }
    }

    public static int DayIndex => SaveManager.Instance != null && SaveManager.Instance.data != null ? SaveManager.Instance.data.dayIndex : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        books.Clear();
        Log.Clear();
        inHub = false;
        pendingRebirth = false;
        lastScene = "";
        Run = new CompanionRunState();
        Changed = null;
        LastBossKey = "";
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        EconomyManager.OnRunEnded -= HandleRunEnded;
        EconomyManager.OnRunEnded += HandleRunEnded;
        EnemyBase.OnAnyEnemyKilled -= HandleEnemyKilled;
        EnemyBase.OnAnyEnemyKilled += HandleEnemyKilled;
        HikayeOlaylari.OnEvent -= HandleStoryEvent;
        HikayeOlaylari.OnEvent += HandleStoryEvent;
        HeroFormState.OnFormChanged -= HandleFormChanged;
        HeroFormState.OnFormChanged += HandleFormChanged;
        TempoPediaBook.Changed -= HandlePediaChanged;
        TempoPediaBook.Changed += HandlePediaChanged;
    }

    // ---------------------------------------------------------------- veri

    /// <summary>NPC'nin diyalog kitabi (Resources/Iliski/&lt;npc&gt;.txt; bir kez ayristirilir).</summary>
    public static DialogueBook Book(string npc)
    {
        if (string.IsNullOrEmpty(npc)) return null;
        if (books.TryGetValue(npc, out DialogueBook b)) return b;
        TextAsset asset = Resources.Load<TextAsset>("Iliski/" + npc);
        b = DialogueBook.Parse(npc, asset != null ? asset.text : "");
        if (asset == null) Debug.LogWarning("[Iliski] Diyalog verisi yok: Resources/Iliski/" + npc + ".txt");
        foreach (string e in b.errors) Debug.LogWarning("[Iliski] " + npc + ": " + e);
        books[npc] = b;
        return b;
    }

    public static void Save()
    {
        if (SaveManager.Instance != null) SaveManager.Instance.Save();
    }

    public static void NotifyChanged() => Changed?.Invoke();

    private static void Record(List<string> queued)
    {
        if (queued == null || queued.Count == 0) return;
        foreach (string q in queued) Log.Add(q);
        while (Log.Count > 64) Log.RemoveAt(0);
        Changed?.Invoke();
    }

    // ---------------------------------------------------------------- sahne akisi

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        string previous = lastScene;
        lastScene = scene.name;
        IliskiSaveState all = Data;
        if (all == null) return;

        if (scene.name == HubScene)
        {
            inHub = true;
            Run = new CompanionRunState();
            EnterHub(all);
            HubNpc.SpawnAll(scene);
            TrainingArea.SpawnStation(scene);
            return;
        }

        if (scene.name == "MainMenu") { inHub = false; return; }

        // Hub'dan oyun sahnesine: kosu basladi.
        if (previous == HubScene || inHub)
        {
            inHub = false;
            if (IliskiDirector.OnRunStart(all, DayIndex)) Record(new List<string> { NpcIds.Ozan + ":kirgin" });
            Run = new CompanionRunState { callsAllowed = CompanionRules.CallsPerRun(all) };
        }
        Run.roomCompanion = ""; // yeni oda sahnesi: yoldas ancak bu oda baslayinca dogarsa "odada" sayilir (K43)
        CompanionField.EnsureInScene(scene);
    }

    /// <summary>Hub'a giris: director olaylari ve (olumden sonra) Ebe'nin yeniden dogus satiri.</summary>
    public static void EnterHub(IliskiSaveState all)
    {
        Record(IliskiDirector.OnHubEnter(all, DayIndex));
        if (pendingRebirth)
        {
            pendingRebirth = false;
            RebirthLine = RebirthText(all);
        }
        Save();
    }

    /// <summary>Hub'a olumden donuste Ebe'nin soyleyecegi satir (bos = soylenmeyecek). HubNpc bir kez okur ve temizler.</summary>
    public static string RebirthLine { get; set; } = "";

    /// <summary>
    /// Yeniden dogus: ad yazilana dek Ebe "tuttu" (havuzdan satir); ad yazildiktan sonraki ilk dogusta bir kez "kendin
    /// dogdun" (gumus sahne siraya girer); sonra Ebe artik tutmaz (satir yok).
    /// </summary>
    public static string RebirthText(IliskiSaveState all)
    {
        string kind = IliskiRules.RebirthScene(all);
        NpcBondState ebe = all.Get(NpcIds.Ebe);
        if (kind == "kendin")
        {
            all.selfBirthSeen = true;
            IliskiRules.Queue(ebe, "gumus:dogus-kendin");
            Record(new List<string> { NpcIds.Ebe + ":gumus:dogus-kendin" });
            return "";
        }
        if (kind == "yok") return "";
        return DialoguePicker.PickBattle(Book(NpcIds.Ebe), ebe, all, "dogus", UnityEngine.Random.Range(0, 9999), null) ?? "";
    }

    // ---------------------------------------------------------------- olaylar

    private static void HandleRunEnded(RunEndInfo info)
    {
        IliskiSaveState all = Data;
        if (all == null || info.abandoned) return;
        RoomSO room = RoomManager.Instance != null ? RoomManager.Instance.currentRoomData : null;
        if (info.completed)
        {
            RunCompleted(all, room);
            return;
        }
        // Olum: RunEndRules gunu zaten ilerletti; olum onceki gunde oldu.
        string killer = "";
        if (room != null && (room.isBossRoom || room.encounterType == EncounterType.MiniBoss)) killer = room.name;
        Record(IliskiDirector.OnDeath(all, Mathf.Max(0, DayIndex - 1), killer));
        pendingRebirth = true;
    }

    /// <summary>
    /// Kosu gecerli sonla bitti (form x ikinci secim): son kaydedilir. Ozan o kosunun son boss odasinda (finalRoom:
    /// kosuyu bitiren oda) gercekten bulunduysa bu son gorevinin sonudur (K43); baska bir odada cagrilmis olmasi yetmez.
    /// HandleRunEnded cagirir; test de cagirir.
    /// </summary>
    public static void RunCompleted(IliskiSaveState all, RoomSO finalRoom)
    {
        if (all == null) return;
        string form = HeroFormState.IsDemon ? "Demon" : "Human";
        string second = RunManager.Instance != null ? RunManager.Instance.routeSecondChoice.ToString() : "";
        bool ozan = CompanionRules.InFinalBossRoom(Run, NpcIds.Ozan, finalRoom != null && finalRoom.isBossRoom);
        Record(IliskiDirector.OnStoryEvent(all, HikayeOlaylari.SonGoruldu, IliskiRules.EndingKey(form, second), DayIndex, ozan));
    }

    private static void HandleEnemyKilled(EnemyBase e)
    {
        if (e == null || inHub || TempoPediaTrials.IsEcho(e) || TrainingArea.IsTrainingEcho(e)) return;
        if (e.GetComponent<EnemyBoss>() == null) return;
        IliskiSaveState all = Data;
        if (all == null) return;
        LastBossKey = e.EnemyData != null ? e.EnemyData.name : e.name;
        Record(IliskiDirector.OnBossDefeated(all, LastBossKey));
    }

    private static void HandleStoryEvent(string id, string arg)
    {
        IliskiSaveState all = Data;
        if (all == null) return;
        // Olay yolu kosu sonunun olgularini tasimaz: Ozan'in son boss odasinda bulundugu yalniz RunCompleted'da bilinir.
        Record(IliskiDirector.OnStoryEvent(all, id, arg, DayIndex));
    }

    private static void HandleFormChanged(TempoBladeForm from, TempoBladeForm to)
    {
        if (from != TempoBladeForm.None || to == TempoBladeForm.None) return;
        IliskiSaveState all = Data;
        if (all == null) return;
        // Insan formu boynuzu kirarak secilir (form-sistemi): Lilith bir sure uzak durur.
        Record(IliskiDirector.OnFormChosen(all, to == TempoBladeForm.Human));
    }

    private static void HandlePediaChanged()
    {
        IliskiSaveState all = Data;
        TempoPediaSaveState pedia = SaveManager.Instance != null && SaveManager.Instance.data != null ? SaveManager.Instance.data.pedia : null;
        if (all == null || pedia == null) return;
        // Queue tekrar etmez: her degisimde sormak guvenli.
        if (pedia.trialsDone != null && pedia.trialsDone.Count > 0) Record(IliskiDirector.OnFirstTrial(all));
        if (pedia.readLines != null) Record(IliskiDirector.OnPediaPagesOpened(all, pedia.readLines.Count));
    }

    // ---------------------------------------------------------------- yoldas (CompanionField cagirir)

    /// <summary>Oda temizlendi: Elyra'nın kesfi ve harita adimlari.</summary>
    public static void RoomCleared(int roomsCleared, string active, bool standing, bool elyraHome, bool commonAorB)
    {
        IliskiSaveState all = Data;
        if (all == null) return;
        Record(IliskiDirector.OnRoomCleared(all, roomsCleared, active, standing, elyraHome, commonAorB));
    }

    public static void Queue(string npc, string sceneId)
    {
        IliskiSaveState all = Data;
        if (all != null && IliskiRules.Queue(all.Get(npc), sceneId)) Record(new List<string> { npc + ":" + sceneId });
    }
}
