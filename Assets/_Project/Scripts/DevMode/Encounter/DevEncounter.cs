#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum DevSpawnVariant { Normal = 0, Elite = 1, SealedElite = 2 }

/// <summary>
/// Gercek odalarda karsilasma (ayri kum havuzu arena yok): test oturumunda var olan herhangi bir RoomSO, Gameplay sahnesi
/// yeniden yuklenerek kurulur. Oda, RunManager.SetDetour ile ayni siradaki odanin yerine gecer; boylece RoomManager.Start
/// odayi kendi gercek yolundan tek kez kurar (dalgalar, elit donusumu, yogunluk plani, direktor sifirlamasi). Istege bagli
/// tohum RunManager.EncounterSeedPin (yogunluk plani) ve RunRng.ReplaySeed (dogus noktasi, elit, rota dusmani zarlari)
/// olarak ignelenir. "Karsilasmayi yeniden baslat" ayni odayi ayni tohum, ayni oda sirasi ve ilk baslatmadaki oyuncu
/// can/Tempo/hasar carpaniyla (RunManager.saved* -> LoadPlayerState gercek yolu) yeniden kurar.
/// Butun degisiklikler DevSession.Mutable kapisindan gecer.
/// </summary>
public static class DevEncounter
{
    public const string GameplayScene = "Gameplay";

    public sealed class Config
    {
        public RoomSO room;
        /// <summary>Ignelenen tohum (EncounterSeedPin + ReplaySeed); null = ignesiz (zarlar her baslatmada farkli olabilir).</summary>
        public int? seed;
        /// <summary>RunManager.roomsCleared (oda sirasi): yogunluk plani ve RoomRng bunu okur; 0'da elit gecmisi temizlenir.</summary>
        public int roomIndex;
        public bool playerSnapshot;
        public float playerHealth, playerMaxHealth, playerDamageMult, tempo;
        public int encounterSeedSeen;
        public int? replaySeedSeen;
        public int starts;
        public bool usedDetour;
        public float startedAtGame;

        public override string ToString()
        {
            if (room == null) return "yok";
            return room.name + " · tohum " + (seed.HasValue ? seed.Value + " (iğneli)" : "iğnesiz") + " · oda sırası " + roomIndex
                   + " · karşılaşma tohumu " + encounterSeedSeen + " · tekrar tohumu " + (replaySeedSeen.HasValue ? replaySeedSeen.Value.ToString() : "yok")
                   + (playerSnapshot ? " · oyuncu " + playerHealth.ToString("0") + "/" + playerMaxHealth.ToString("0") + " can, Tempo " + tempo.ToString("0") : "")
                   + " · başlatma " + starts;
        }
    }

    public static Config Current { get; private set; }
    public static string LastResult { get; private set; } = "";
    public static bool Busy
    {
        get { if (busy && Time.realtimeSinceStartup - busySince > 40f) busy = false; return busy; } // bekci: yarim kalan kurulum kilitlemesin
        private set { busy = value; }
    }
    private static bool busy;
    private static float busySince;
    /// <summary>Developer Mode'un dogurdugu dusmanlar (oda dalgasina girmez).</summary>
    public static readonly List<EnemyBase> Spawned = new List<EnemyBase>();
    public static CompanionAgent DevCompanion { get; private set; }
    private static bool pinnedByUs;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Current = null; LastResult = ""; busy = false; Spawned.Clear(); DevCompanion = null; pinnedByUs = false;
    }

    public static PlayerCombat Player() => UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
    public static bool InGameplayRoom => SceneManager.GetActiveScene().name == GameplayScene && RoomManager.Instance != null;

    // ───────────────────────── baslatma ─────────────────────────

    public static bool StartRoom(RoomSO room, int? seed) => StartRoom(room, seed, 0, out _);

    public static bool StartRoom(RoomSO room, int? seed, int roomIndex, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (Busy) { reason = "Önceki karşılaşma kurulumu sürüyor."; return false; }
        if (room == null) { reason = "Oda seçilmedi."; return false; }
        if (room.roomPrefab == null) { reason = room.name + ": odanın prefab'ı yok; RoomManager boş odayı hemen temizlenmiş sayar."; return false; }
        Current = new Config { room = room, seed = seed, roomIndex = Mathf.Max(0, roomIndex) };
        Runner.Instance.StartCoroutine(StartRoutine(Current, false));
        reason = "";
        return true;
    }

    public static bool StartRoomByName(string roomName, int? seed, out string reason)
    {
        RoomSO r = DevCatalog.FindRoom(roomName);
        if (r == null) { reason = "Katalogda oda yok: " + roomName; return false; }
        return StartRoom(r, seed, 0, out reason);
    }

    public static bool Restart() => Restart(out _);

    /// <summary>Ayni yapilandirmayla (oda, tohum, oda sirasi, oyuncu anlik goruntusu) karsilasmayi bastan kurar.</summary>
    public static bool Restart(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (Busy) { reason = "Kurulum sürüyor."; return false; }
        if (Current == null || Current.room == null) { reason = "Yeniden başlatılacak karşılaşma yok (önce bir oda başlat)."; return false; }
        Runner.Instance.StartCoroutine(StartRoutine(Current, true));
        reason = "";
        return true;
    }

    /// <summary>Bu sinifin igneledigi tohumlari birakir (senaryo yalitimi); baska yerden (tekrar kaydi) igneli olana dokunmaz.</summary>
    public static void ClearSeedPin()
    {
        if (!pinnedByUs) return;
        RunManager.EncounterSeedPin = null;
        RunRng.ReplaySeed = null;
        pinnedByUs = false;
    }

    private static void ApplySeed(int? seed)
    {
        if (seed.HasValue)
        {
            RunManager.EncounterSeedPin = seed.Value;
            RunRng.ReplaySeed = seed.Value;
            pinnedByUs = true;
        }
        else if (pinnedByUs)
        {
            RunManager.EncounterSeedPin = null;
            RunRng.ReplaySeed = null;
            pinnedByUs = false;
        }
    }

    private static IEnumerator StartRoutine(Config c, bool restart)
    {
        Busy = true;
        busySince = Time.realtimeSinceStartup;
        DevForced.ReleaseAll("karşılaşma yeniden kuruluyor");
        Spawned.Clear();
        DevCompanion = null;
        ApplySeed(c.seed);
        string fromScene = SceneManager.GetActiveScene().name;
        RunManager run = RunManager.Instance;
        if (fromScene != GameplayScene && !restart)
        {
            // HubManager.BeginRun ile ayni hazirlik (yeni kosu), kosu baslatma kancasi (pakt vb. pencere) haric.
            if (run != null) run.ResetRunData();
            if (EconomyManager.Instance != null) EconomyManager.Instance.ResetRunGold();
        }
        if (run != null)
        {
            run.roomsCleared = c.roomIndex;
            if (restart && c.playerSnapshot)
            {
                // Gercek yol: Gameplay yuklenince oyuncu LoadPlayerState ile bu degerleri alir.
                run.isNewRun = false;
                run.savedMaxHealth = c.playerMaxHealth;
                run.savedCurrentHealth = c.playerHealth;
                run.savedDamageMultiplier = c.playerDamageMult;
                run.savedTempo = c.tempo;
            }
            run.SetDetour(c.roomIndex, c.room);
            c.usedDetour = run.DetourRoom == c.room && run.DetourIndex == c.roomIndex;
        }
        else c.usedDetour = false;
        if (GameManager.Instance != null) GameManager.Instance.SetState(GameManager.GameState.Gameplay);
        SceneManager.LoadScene(GameplayScene);

        float until = Time.realtimeSinceStartup + 25f;
        yield return null;
        while ((SceneManager.GetActiveScene().name != GameplayScene || RoomManager.Instance == null) && Time.realtimeSinceStartup < until)
            yield return null;
        RoomManager rm = RoomManager.Instance;
        if (rm == null)
        {
            Fail(c, "Gameplay yüklendi ama RoomManager yok.");
            yield break;
        }
        yield return null; // RoomManager.Start
        yield return null;
        if (rm.currentRoomData != c.room)
        {
            // SetDetour yazilamadi (kosu sirasi bos ya da RunManager yok): oda RoomManager uzerinden yeniden kurulur.
            run = RunManager.Instance;
            if (run != null) run.roomsCleared = c.roomIndex;
            rm.currentRoomData = c.room;
            rm.StartRoom();
            c.usedDetour = false;
        }
        while (!rm.isRoomActive && Time.realtimeSinceStartup < until) yield return null;
        // Oyuncu dogsun (PlayerSpawnPoint).
        while (Player() == null && Time.realtimeSinceStartup < until) yield return null;
        run = RunManager.Instance;
        c.encounterSeedSeen = run != null ? run.EncounterSeed : 0;
        c.replaySeedSeen = RunRng.ReplaySeed;
        c.startedAtGame = Time.time;
        c.starts++;
        PlayerCombat pc = Player();
        if (!restart && pc != null)
        {
            c.playerSnapshot = true;
            c.playerHealth = pc.currentHealth;
            c.playerMaxHealth = pc.maxHealth;
            c.playerDamageMult = pc.damageMultiplier;
            c.tempo = TempoManager.Instance != null ? TempoManager.Instance.tempo : 0f;
        }
        LastResult = (restart ? "Yeniden başlatıldı: " : "Başlatıldı: ") + c + (c.usedDetour ? "" : " · (oda sırası yerine geçme yazılamadı; RoomManager.StartRoom ile ikinci kez kuruldu)");
        DevEventLog.Add(DevEventLog.Cat.Dev, "Karşılaşma " + LastResult);
        Busy = false;
    }

    private static void Fail(Config c, string why)
    {
        LastResult = "Başarısız: " + why;
        DevEventLog.Add(DevEventLog.Cat.Dev, "Karşılaşma " + c.room.name + " " + LastResult);
        Busy = false;
    }

    // ───────────────────────── dogurma, oldurme, kaldirma ─────────────────────────

    /// <summary>Oyuncunun onunde (ya da yakininda) yurunebilir bir nokta.</summary>
    public static bool NearPlayer(float distance, out Vector2 at)
    {
        at = default;
        PlayerCombat pc = Player();
        if (pc == null) return false;
        Vector2 p = pc.transform.position;
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad;
            Vector2 c = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * distance;
            if (EnemyLineOfSightUtility.IsPointNavigable(c, 0.35f)) { at = c; return true; }
        }
        return false;
    }

    public static EnemyBase Spawn(EnemySO so, Vector2 at, DevSpawnVariant variant, Sealkeeper keeper, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return null;
        if (!InGameplayRoom) { reason = "Gameplay odasında değil: önce bir oda başlat."; return null; }
        if (so == null || so.prefab == null) { reason = "Türün prefab'ı yok."; return null; }
        if (!EnemyLineOfSightUtility.IsPointNavigable(at, 0.3f)) { reason = "Nokta yürünemez (engel içinde): " + at.ToString("F1"); return null; }
        GameObject go = UnityEngine.Object.Instantiate(so.prefab, new Vector3(at.x, at.y, 0f), Quaternion.identity);
        EnemyBase eb = go.GetComponent<EnemyBase>();
        if (eb == null) { UnityEngine.Object.Destroy(go); reason = "Prefab'da EnemyBase yok."; return null; }
        // RoomManager ile ayni sira: veri, elit profili, muhur (Start'tan once).
        eb.enemyData = so;
        eb.ClearEliteProfile();
        string tag = "normal";
        reason = "";
        if (variant != DevSpawnVariant.Normal)
        {
            EliteProfileSO p = DevCatalog.EliteProfileFor(so, out string why);
            if (p == null) reason = "Elit olamadı (" + why + "); normal doğdu.";
            else
            {
                eb.ApplyEliteProfile(p);
                tag = "elit (" + p.name + ")";
                if (variant == DevSpawnVariant.SealedElite)
                {
                    EliteSeal.Attach(eb, keeper);
                    tag = "Mühürlü elit · " + keeper + " (" + p.name + ")";
                }
            }
        }
        Spawned.Add(eb);
        DevEventLog.Add(DevEventLog.Cat.Dev, "Doğuruldu: " + so.name + " · " + tag + " · " + at.ToString("F1") + " (oda dalgasına girmez, yoğunluk çarpanı yok)");
        return eb;
    }

    /// <summary>Test surucusu: EnemySO adi / enemyName / prefab adi ile; at null ise oyuncunun 3 birim yanina.</summary>
    public static EnemyBase SpawnByName(string name, Vector2? at = null, DevSpawnVariant variant = DevSpawnVariant.Normal, Sealkeeper keeper = Sealkeeper.Saat)
    {
        DevCatalog.EnemyEntry e = DevCatalog.FindEnemy(name);
        if (e == null) { LastResult = "Katalogda tür yok: " + name; return null; }
        Vector2 p;
        if (at.HasValue) p = at.Value;
        else if (!NearPlayer(3f, out p)) { LastResult = "Oyuncunun yanında yürünebilir nokta yok."; return null; }
        EnemyBase eb = Spawn(e.so, p, variant, keeper, out string why);
        LastResult = eb != null ? "Doğuruldu: " + DevEnemyProbe.Name(eb) + (why.Length > 0 ? " · " + why : "") : why;
        return eb;
    }

    /// <summary>
    /// Gercek oldurme: EnemyBase.TakeDamage (sahipsiz hasar; savunma cozumunden gecer, gard yutabilir: birkac deneme).
    /// Odul olumu gercektir: altin, OnEnemyRewardDeath (ganimet/XP aboneleri), oda dalga bildirimi. Silah darbesi olmadigi
    /// icin Kill olgusu ve sahipli dolayli oldurme odulu yoktur. Boss'ta faz esikleri ve senaryo can kilidi isler.
    /// </summary>
    public static bool Kill(EnemyBase e, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (e == null || e.IsDying) { reason = "Hedef yok ya da zaten ölüyor."; return false; }
        DevEventLog.Add(DevEventLog.Cat.Dev, "ZORLANMIŞ gerçek öldürme (TakeDamage): " + DevEnemyProbe.Name(e));
        Runner.Instance.StartCoroutine(KillRoutine(e));
        return true;
    }

    private static IEnumerator KillRoutine(EnemyBase e)
    {
        float until = Time.realtimeSinceStartup + 4f;
        while (e != null && !e.IsDying && Time.realtimeSinceStartup < until)
        {
            e.TakeDamage(Mathf.Max(1000f, e.CurrentHealth * 4f));
            yield return null;
        }
        if (e != null && !e.IsDying)
        {
            LastResult = DevEnemyProbe.Name(e) + " 4 sn içinde ölmedi (senaryolu ara, can kilidi ya da faz geçişi hasarı yuttu).";
            DevEventLog.Add(DevEventLog.Cat.Dev, LastResult);
        }
    }

    /// <summary>
    /// Odulsuz kaldirma: direktor kirasi ve adalet cizelgesi birakilir, odanin dalga listesindeyse RoomManager.OnEnemyDied
    /// ile dalga bekcisi ilerler (bu cagri odul vermez), nesne yok edilir. Altin, XP, ganimet, Kill/IndirectKill yok.
    /// </summary>
    public static bool Remove(EnemyBase e, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (e == null) { reason = "Hedef yok."; return false; }
        string n = DevEnemyProbe.Name(e);
        DevForced.Release(e, null);
        e.SetSuppressDeathRewards(true);
        CombatDirector.ReleaseFor(e);
        CombatDirector.CancelStrikesFor(e, false);
        RoomManager rm = RoomManager.Instance;
        bool inWave = rm != null && rm.activeEnemies.Contains(e.gameObject);
        e.gameObject.SetActive(false); // once oyundan cik (OnDisable: kira, cizelge, aktif liste)
        if (inWave) rm.OnEnemyDied(e.gameObject);
        UnityEngine.Object.Destroy(e.gameObject);
        Spawned.Remove(e);
        DevEventLog.Add(DevEventLog.Cat.Dev, "Kaldırıldı (ödülsüz): " + n + (inWave ? " · oda dalgası bekçisine bildirildi" : ""));
        return true;
    }

    /// <summary>Gercek sersemletme (EnemyBase.Stun): dusmanin kurali reddedebilir (super zirh, boss araligi).</summary>
    public static bool Stun(EnemyBase e, float seconds, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (e == null || e.IsDying) { reason = "Hedef yok."; return false; }
        e.Stun(seconds);
        if (!e.IsStunned) { reason = "Sersemletme düşmanın kuralınca reddedildi (süper zırh / boss kuralı / senaryolu ara)."; return false; }
        DevForced.Mark(e, "sersemletildi " + seconds.ToString("0.#") + " sn (gerçek Stun)", null, () => e == null || !e.IsStunned);
        return true;
    }

    /// <summary>
    /// AI dondurma (Developer Mode araci, oyunda karsiligi yok): dusman bileseni kapatilir. OnDisable kirasini ve cizelgesini
    /// birakir, aktif dusman listesinden cikar (oyuncu nisani ve yoldas onu hedef almaz). Govde fizikte kalir.
    /// </summary>
    public static bool Freeze(EnemyBase e, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (e == null || e.IsDying) { reason = "Hedef yok."; return false; }
        if (!e.enabled) { reason = "Zaten donuk."; return false; }
        e.enabled = false;
        Rigidbody2D rb = e.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;
        DevForced.Mark(e, "AI donduruldu (bileşen kapalı; aktif listede değil)", () => { if (e != null) e.enabled = true; }, null);
        return true;
    }

    // ───────────────────────── yoldas ─────────────────────────

    /// <summary>
    /// Yoldasi dogrudan odaya cikarir (CompanionAgent.Spawn; CompanionField'in kapi cagrisi, cagri hakki ve bag yazimi
    /// kullanilmaz). Alan (CompanionField) gercek oldurme sahipligini ve hasar olaylarini dinler. Oda yeniden baslarken sahne
    /// yeniden yuklendigi icin yoldas da kalkar.
    /// </summary>
    public static CompanionAgent SpawnCompanion(string id, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return null;
        if (!InGameplayRoom) { reason = "Gameplay odasında değil."; return null; }
        if (CompanionField.Current == null) { reason = "Yoldaş alanı (CompanionField) bu sahnede yok."; return null; }
        PlayerCombat pc = Player();
        Vector3 at = pc != null ? pc.transform.position + new Vector3(-1.5f, -0.8f, 0f) : Vector3.zero;
        if (DevCompanion != null) UnityEngine.Object.Destroy(DevCompanion.gameObject);
        DevCompanion = CompanionAgent.Spawn(id, CompanionField.Current, at);
        DevEventLog.Add(DevEventLog.Cat.Dev, "Yoldaş doğrudan çıkarıldı: " + id + " sv" + DevCompanion.Level + " (kapı çağrısı/hak kullanılmadı)");
        return DevCompanion;
    }

    // ───────────────────────── calistirici ─────────────────────────

    /// <summary>Gorunmez, sahneler arasi kalan calistirici: eszamanli kurulumlar ve olcum karesi.</summary>
    public sealed class Runner : MonoBehaviour
    {
        private static Runner instance;
        public static event Action Ticked;

        public static Runner Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("DevEncounterRunner") { hideFlags = HideFlags.HideInHierarchy };
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<Runner>();
                }
                return instance;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; Ticked = null; }

        private void Update()
        {
            Spawned.RemoveAll(e => e == null);
            DevForced.Tick();
            try { Ticked?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }
    }
}

/// <summary>
/// Zorlanmis durumlar: dogal davranistan ayri tutulur, arayuzde ve olay kaydinda "ZORLANMIŞ" etiketiyle gorunur;
/// "Dogal davranisa birak" geri alma eylemini calistirir.
/// </summary>
public static class DevForced
{
    public sealed class Entry
    {
        public EnemyBase target;
        public string what;
        public float since;
        public Action release;
        public Func<bool> expired;
    }

    private static readonly List<Entry> all = new List<Entry>();
    public static IReadOnlyList<Entry> All => all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => all.Clear();

    public static void Mark(EnemyBase e, string what, Action release, Func<bool> expired)
    {
        all.Add(new Entry { target = e, what = what, since = Time.time, release = release, expired = expired });
        DevEventLog.Add(DevEventLog.Cat.AI, "ZORLANMIŞ: " + DevEnemyProbe.Name(e) + " · " + what);
    }

    public static bool IsForced(EnemyBase e, out string what)
    {
        what = null;
        foreach (Entry x in all)
            if (x.target == e) what = what == null ? x.what : what + "; " + x.what;
        return what != null;
    }

    /// <summary>Bu dusmanin butun zorlamalarini geri alir (null neden: sessiz).</summary>
    public static void Release(EnemyBase e, string note = "doğal davranışa bırakıldı")
    {
        for (int i = all.Count - 1; i >= 0; i--)
        {
            if (all[i].target != e) continue;
            Entry x = all[i];
            all.RemoveAt(i);
            try { x.release?.Invoke(); } catch (Exception ex) { Debug.LogException(ex); }
            if (note != null && e != null) DevEventLog.Add(DevEventLog.Cat.AI, "Doğal: " + DevEnemyProbe.Name(e) + " · " + x.what + " → " + note);
        }
    }

    public static void ReleaseAll(string note)
    {
        for (int i = all.Count - 1; i >= 0; i--)
        {
            Entry x = all[i];
            all.RemoveAt(i);
            try { x.release?.Invoke(); } catch (Exception ex) { Debug.LogException(ex); }
        }
        if (note != null) DevEventLog.Add(DevEventLog.Cat.AI, "Bütün zorlamalar bırakıldı: " + note);
    }

    internal static void Tick()
    {
        for (int i = all.Count - 1; i >= 0; i--)
        {
            Entry x = all[i];
            bool gone = x.target == null || x.target.IsDying;
            bool done = false;
            if (!gone && x.expired != null) { try { done = x.expired(); } catch { done = true; } }
            if (!gone && !done) continue;
            all.RemoveAt(i);
            if (done && x.target != null) DevEventLog.Add(DevEventLog.Cat.AI, "Zorlama bitti: " + DevEnemyProbe.Name(x.target) + " · " + x.what);
        }
    }
}
#endif
