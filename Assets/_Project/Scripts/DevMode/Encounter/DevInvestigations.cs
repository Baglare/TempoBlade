#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Inceleme senaryolari (yeniden uret ve OLC; duzeltme yok): gercek odada kurar, canli olcer, olay kaydina (AI) yazar.
/// M03-tuzakci: Tuzakci kendi tuzaginda takiliyor mu (konum izi, salinim/kipirtisizlik, hedef ve tuzak konumlari).
/// K13-sovalye: Sovalye boss'u neden vuramiyor (baslayan / taahhut / isabet / iska nedeni / adalet ertelemesi).
/// K13-heroine: Heroine neden saldiri baslatmiyor (ornek basina neden sinifi).
/// M19-elyra-bicak: Elyra'nin bicagi (atis / isabet / oldurme sahipligi).
/// Oyuncu girdisi surulmez: oyuncu bosta durur ya da elle oynanir (status bunu yazar).
/// </summary>
public static class DevInvestigations
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Register()
    {
        DevScenarios.Register(new DevScenarios.Scenario
        {
            id = "M03-tuzakci",
            title = "M03 · Tuzakçı kendi tuzağında takılıyor",
            what = "Room_01 (tuzakçılı gerçek oda) tohum 303 ile kurulur; tuzakçılar 0,2 sn'de bir izlenir: 2 sn pencerede yol / net yer değiştirme, hedef ve tuzak konumları. Tuzakçı 6 sn'de doğmazsa oyuncunun yanına doğurulur.",
            run = () => { DevCharacterOps.SetEnemyScenarioPlayer(true); return Trapper.Run(); },
            status = () => Trapper.Status() + PlayerLine()
        });
        DevScenarios.Register(new DevScenarios.Scenario
        {
            id = "K13-sovalye",
            title = "K13 · Şövalye boss'u vuramıyor",
            what = "Room_Boss_Sovalye tohum 1313 ile kurulur; ilk dalga ödülsüz kaldırılır. Boss'un başlattığı / taahhüt ettiği hamleler, tehdit defteri sonuçları (isabet, savunma, kimseye değmedi), taahhütteki mesafe / erişim ve StrikeFairness ertelemeleri sayılır.",
            run = () => { DevCharacterOps.SetEnemyScenarioPlayer(true); return Knight.Run(); },
            status = () => Knight.Status() + PlayerLine()
        });
        DevScenarios.Register(new DevScenarios.Scenario
        {
            id = "K13-heroine",
            title = "K13 · Heroine saldırı başlatmıyor",
            what = "Room_Boss_Heroine tohum 1314 ile kurulur; ilk dalga ödülsüz kaldırılır. Boss serbestken her örnek bir nedene ayrılır (senaryolu ara, Pencere/zincir, karar gecikmesi, hamleler beklemede, menzilde hamle yok, adalet çizelgesi, bilinmeyen) ve hazırlık başlangıçları sayılır.",
            run = () => { DevCharacterOps.SetEnemyScenarioPlayer(true); return Heroine.Run(); },
            status = () => Heroine.Status() + PlayerLine()
        });
        DevScenarios.Register(new DevScenarios.Scenario
        {
            id = "M19-elyra-bicak",
            title = "M19 · Elyra'nın bıçağı",
            what = "Gameplay odası yoksa Room_01 tohum 1319 ile kurulur. Elyra doğrudan sahaya çıkarılır (kapı çağrısı kullanılmaz), yanına bir hedef doğurulur. Bırakılan bıçak, isabet (hasar olayı, kaynak Elyra) ve ölümlerin KillOwnership sahibi sayılır.",
            run = () => { DevCharacterOps.SetEnemyScenarioPlayer(true); return Elyra.Run(); },
            status = () => Elyra.Status() + PlayerLine()
        });
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Trapper.Active = false; Knight.Active = false; Heroine.Active = false; Elyra.Active = false; }

    /// <summary>Durum satirina: olcum dokunulur oyuncuyla mi yapildi (dokunulmaz oyuncuda mermi / vurus isler).</summary>
    private static string PlayerLine() => "\n[oyuncu dokunulmaz: " + (DevCharacterOps.Invulnerable ? "evet" : "hayır") + (DevCharacterOps.KeepHealthy ? "; can her karede doldurulur" : "") + "]";

    /// <summary>Calisan olcumleri durdurur ve abonelikleri birakir (senaryo yalitimi; durum satirlari son degerleriyle kalir).</summary>
    public static void StopAll()
    {
        Trapper.Stop(); Knight.Stop(); Heroine.Stop(); Elyra.Stop();
    }

    // ---- M03 taramasi (DevScenarioApi.TrapperSweep) icin giris noktalari
    internal static bool TrapperStart(RoomSO room, int seed, out string why) => Trapper.Start(room, seed, out why);
    internal static bool TrapperRoomReady => Ready;
    internal static void TrapperSnapshot(ref DevTrapperSweepResult r) => Trapper.Snapshot(ref r);
    internal static void TrapperTick() => Trapper.TickExternal();
    internal static bool TrapperHasLiving() => Trapper.HasLiving();
    internal static int TrapperMaxSamples() => Trapper.MaxSamples();
    internal static int TrapperClearOthers() => Trapper.ClearOthers();
    internal static bool TrapperForceIfNone() => Trapper.ForceIfNone();
    internal static string TrapperDiag() => Trapper.Diag();

    /// <summary>
    /// Senaryonun sabit tohumu. Yalniz ayni oda bilerek baska bir tohumla kurulmussa (kullanicinin igneledigi) o korunur;
    /// baska bir senaryonun / odanin tohumu devralinmaz, yoksa sonuc senaryolarin calistirilma sirasina bagli olurdu.
    /// </summary>
    private static int? SeedOr(int fallback, string roomName)
        => DevScenarioOverrides.Seed.HasValue ? DevScenarioOverrides.Seed
           : DevEncounter.Current != null && DevEncounter.Current.seed.HasValue && DevEncounter.Current.room != null
           && DevEncounter.Current.room.name == roomName ? DevEncounter.Current.seed : fallback;

    private static bool Ready => !DevEncounter.Busy && DevEncounter.InGameplayRoom && RoomManager.Instance.isRoomActive;

    private static void Log(string id, string text) => DevEventLog.Add(DevEventLog.Cat.AI, id + ": " + text);

    // ───────────────────────── M03 ─────────────────────────

    private static class Trapper
    {
        private sealed class Track
        {
            public EnemyTrapper e;
            public int id;
            public readonly List<Vector2> pos = new List<Vector2>();
            public readonly List<bool> intent = new List<bool>();
            public Vector2 lastGoal;
            public bool hasGoal;
            public bool inEpisode;
            public int samples, goalChanges, trapsSeen;
            public int stuckSamples, run, maxRun, idleIntent;
            public string name = "";
            public Vector2 lastPos;
            public float born;
            public bool deathLogged;
            public Vector2 prev;
            public bool hasPrev;
        }

        private static bool active;
        public static bool Active { set => active = value; }
        private static float startedAt, nextSample;
        private static bool spawnedExtra, forcedSpawn;
        private static int respawns;
        private static float lastDeathAt = -1f;
        private static string deathNote = "";
        private static readonly List<Track> tracks = new List<Track>();
        private static int episodes, oscillations, still, nearTrap;
        private static string last = "";
        private const float SampleEvery = 0.2f, Window = 2f;

        public static string Run()
        {
            string roomName = string.IsNullOrEmpty(DevScenarioOverrides.Room) ? "Room_01" : DevScenarioOverrides.Room;
            RoomSO room = DevCatalog.FindRoom(roomName);
            if (room == null) return "Ölçülemedi: " + roomName + " katalogda yok.";
            int seed = SeedOr(303, roomName) ?? 303;
            if (!Start(room, seed, out string why)) return why;
            return roomName + " kuruluyor (tohum " + seed + "); tuzakçılar izleniyor.";
        }

        public static bool Start(RoomSO room, int seed, out string why)
        {
            if (!DevEncounter.StartRoom(room, seed, 0, out why)) return false;
            Begin();
            return true;
        }

        public static void Stop()
        {
            active = false;
            DevEncounter.Runner.Ticked -= Tick;
            EnemyBase.OnAnyDamageResolved -= OnTrapperDamage;
        }

        /// <summary>Tuzakcinin olumunu kimin / neyin yaptigi (olum nedeni iz surme).</summary>
        private static void OnTrapperDamage(EnemyBase e, EnemyDamageResult r)
        {
            if (!active || !(e is EnemyTrapper) || !r.killed) return;
            GameObject inst = r.payload.instigator;
            deathNote = "öldüren: " + (inst != null ? inst.name : "sahipsiz") + ", sahip " + KillOwnership.OwnerOf(r.payload) + ", hasar " + r.appliedHealthDamage.ToString("0");
        }

        /// <summary>Sweep her karede de cagirir (Runner aboneligi dusse bile izleme surer; ornekleme araligi nextSample ile sinirli).</summary>
        public static void TickExternal() { if (active) Tick(); }

        /// <summary>Sahnede tuzakci yoksa oyuncunun yanina bir tane doguran (ZORLANMIS doğum; forcedSpawn isaretlenir). true = dogurdu.</summary>
        public static bool ForceIfNone()
        {
            if (!active || spawnedExtra || !Ready) return false;
            if (Object.FindObjectsByType<EnemyTrapper>(FindObjectsSortMode.None).Length > 0) return false;
            spawnedExtra = true; forcedSpawn = true;
            EnemyBase eb = DevEncounter.SpawnByName("Enemy_Trapper", null);
            Log("M03", eb != null ? "odada doğal tuzakçı yok; oyuncunun yanına doğuruldu (ZORLANMIŞ doğum)" : "tuzakçı doğurulamadı: " + DevEncounter.LastResult);
            return eb != null;
        }

        public static bool HasLiving() => tracks.Exists(t => t.e != null && !t.e.IsDying);

        public static int MaxSamples()
        {
            int m = 0;
            foreach (Track t in tracks) m = Mathf.Max(m, t.samples);
            return m;
        }

        /// <summary>Tuzakci disindaki dusmanlari odulsuz kaldirir (dalga bekcisi ilerler: sonraki dalga, varsa dogal tuzakci gelir).</summary>
        public static int ClearOthers()
        {
            int removed = 0;
            foreach (EnemyBase e in new List<EnemyBase>(EnemyBase.ActiveEnemies))
                if (e != null && !(e is EnemyTrapper) && !(e is EnemyBoss) && !e.IsDying && DevEncounter.Remove(e, out _)) removed++;
            return removed;
        }

        public static string Diag()
            => "aktif=" + active + ", hazır=" + Ready + ", izlenen=" + tracks.Count + ", sahnedeTuzakçı=" + Object.FindObjectsByType<EnemyTrapper>(FindObjectsSortMode.None).Length
               + ", başlangıç=" + (startedAt < 0f ? "yok" : (Time.time - startedAt).ToString("0.0") + " sn önce") + ", son sonuç=" + DevEncounter.LastResult;

        /// <summary>Tuzakci olcumunun ozeti (sweep sonucu): sayaclar ve her tuzakcinin son konum izi.</summary>
        public static void Snapshot(ref DevTrapperSweepResult r)
        {
            r.trappers = tracks.Count;
            r.alive = tracks.FindAll(t => t.e != null && !t.e.IsDying).Count;
            r.episodes = episodes; r.oscillations = oscillations; r.still = still; r.nearOwnTrap = nearTrap;
            r.forcedSpawn = forcedSpawn;
            r.lastEpisode = last;
            int stuck = 0, maxRun = 0, idle = 0, goals = 0, samples = 0;
            var sb = new StringBuilder();
            foreach (Track t in tracks)
            {
                stuck += t.stuckSamples; maxRun = Mathf.Max(maxRun, t.maxRun); idle += t.idleIntent; goals += t.goalChanges; samples += t.samples;
                sb.Append(t.e != null ? DevEnemyProbe.Name(t.e) : t.name + " (yok, son " + t.lastPos.ToString("F1") + ")").Append(": ");
                for (int i = Mathf.Max(0, t.pos.Count - 10); i < t.pos.Count; i++) sb.Append(t.pos[i].ToString("F1")).Append(' ');
                sb.Append("| ");
            }
            r.stuckSeconds = stuck * SampleEvery; r.maxStuckRunSeconds = maxRun * SampleEvery; r.idleIntentSeconds = idle * SampleEvery;
            r.goalChanges = goals; r.samples = samples;
            if (sb.Length > 0) r.lastPositions = sb.ToString();
            r.ready = tracks.Count > 0;
            if (deathNote.Length > 0) r.note = ((r.note ?? "") + " | " + deathNote + (respawns > 0 ? " · yeniden doğum " + respawns : "")).Trim(' ', '|');
        }

        private static void Begin()
        {
            tracks.Clear();
            episodes = oscillations = still = nearTrap = 0;
            last = "";
            spawnedExtra = false;
            forcedSpawn = false;
            respawns = 0; lastDeathAt = -1f; deathNote = "";
            EnemyBase.OnAnyDamageResolved -= OnTrapperDamage; EnemyBase.OnAnyDamageResolved += OnTrapperDamage;
            startedAt = -1f;
            active = true; DevEncounter.Runner.Ticked -= Tick; DevEncounter.Runner.Ticked += Tick; // alan yeniden yuklemesiz Play'de cift abone olmasin
        }

        private static void Tick()
        {
            if (!active || !Ready) return;
            if (startedAt < 0f) startedAt = Time.time;
            foreach (EnemyTrapper t in Object.FindObjectsByType<EnemyTrapper>(FindObjectsSortMode.None))
            {
                if (t == null || t.IsDying || tracks.Exists(x => x.e == t)) continue;
                tracks.Add(new Track { e = t, id = DevEnemyProbe.Id(t), name = DevEnemyProbe.Name(t), lastPos = t.transform.position, born = Time.time });
                Log("M03", "izlemeye alındı: " + DevEnemyProbe.Name(t) + " " + ((Vector2)t.transform.position).ToString("F1"));
            }
            if (tracks.Count == 0 && !spawnedExtra && Time.time - startedAt > 6f)
            {
                spawnedExtra = true;
                forcedSpawn = true;
                EnemyBase eb = DevEncounter.SpawnByName("Enemy_Trapper", null);
                Log("M03", eb != null ? "6 sn'de doğal tuzakçı doğmadı; oyuncunun yanına doğuruldu (ZORLANMIŞ doğum)" : "tuzakçı doğurulamadı: " + DevEncounter.LastResult);
            }
            // Izlenen tuzakci yok olduysa nedenini yaz (olum olgusu mu, sessiz yok edilme mi) ve gerekirse yenisini doguR (en cok 3).
            foreach (Track tr in tracks)
            {
                if (tr.e != null && !tr.e.IsDying) { tr.lastPos = tr.e.transform.position; continue; }
                if (tr.deathLogged) continue;
                tr.deathLogged = true;
                lastDeathAt = Time.time;
                string how = tr.e == null ? "yok edildi (nesne silindi)" : "öldü (IsDying)";
                string line = tr.name + " " + (Time.time - tr.born).ToString("0.0") + " sn sonra " + how + " @" + tr.lastPos.ToString("F1") + (deathNote.Length > 0 ? " · " + deathNote : " · ölüm olgusu/hasar kaydı yok");
                deathNote = line;
                Log("M03", "İZLENEN TUZAKÇI GİTTİ: " + line);
            }
            if (forcedSpawn && tracks.Count > 0 && respawns < 3 && lastDeathAt > 0f && Time.time - lastDeathAt > 0.5f
                && tracks.TrueForAll(x => x.e == null || x.e.IsDying))
            {
                respawns++;
                lastDeathAt = -1f;
                Vector2 at;
                EnemyBase eb = DevEncounter.NearPlayer(3f + respawns * 1.5f, out at) ? DevEncounter.SpawnByName("Enemy_Trapper", at) : null;
                Log("M03", eb != null ? "tuzakçı yeniden doğuruldu (" + respawns + "/3, ZORLANMIŞ)" : "tuzakçı yeniden doğurulamadı: " + DevEncounter.LastResult);
            }
            if (Time.time < nextSample) return;
            nextSample = Time.time + SampleEvery;
            int n = Mathf.RoundToInt(Window / SampleEvery);
            foreach (Track tr in tracks)
            {
                if (tr.e == null || tr.e.IsDying) continue;
                Vector2 p = tr.e.transform.position;
                bool hasGoal = DevEnemyProbe.MoveGoal(tr.e, out Vector2 goal, out _);
                if (hasGoal && (!tr.hasGoal || Vector2.Distance(goal, tr.lastGoal) > 0.3f)) { tr.goalChanges++; tr.lastGoal = goal; }
                tr.hasGoal = hasGoal;
                EnemyBrainState s = tr.e.BrainState;
                bool wantsToMove = (s == EnemyBrainState.Observe || s == EnemyBrainState.Position) && hasGoal && Vector2.Distance(p, goal) > 0.5f;
                if (tr.hasPrev && wantsToMove && Vector2.Distance(p, tr.prev) < 0.02f) tr.idleIntent++;
                tr.prev = p; tr.hasPrev = true;
                tr.pos.Add(p); tr.intent.Add(wantsToMove);
                if (tr.pos.Count > n) { tr.pos.RemoveAt(0); tr.intent.RemoveAt(0); }
                tr.samples++;
                List<TrapArea> traps = DevEnemyProbe.TrapperTraps(tr.e);
                if (traps != null && traps.Count != tr.trapsSeen)
                {
                    if (traps.Count > tr.trapsSeen && traps[traps.Count - 1] != null)
                        Log("M03", DevEnemyProbe.Name(tr.e) + " tuzak kurdu " + ((Vector2)traps[traps.Count - 1].transform.position).ToString("F1") + " (etkin " + traps.Count + ")");
                    tr.trapsSeen = traps.Count;
                }
                if (tr.pos.Count < n) continue;
                bool allIntent = tr.intent.TrueForAll(x => x);
                float path = 0f;
                for (int i = 1; i < tr.pos.Count; i++) path += Vector2.Distance(tr.pos[i - 1], tr.pos[i]);
                float net = Vector2.Distance(tr.pos[0], tr.pos[tr.pos.Count - 1]);
                bool stuck = allIntent && net < 0.3f;
                if (stuck) { tr.stuckSamples++; tr.run++; if (tr.run > tr.maxRun) tr.maxRun = tr.run; } else tr.run = 0;
                if (stuck && !tr.inEpisode)
                {
                    tr.inEpisode = true;
                    episodes++;
                    bool osc = path > 0.8f;
                    if (osc) oscillations++; else still++;
                    float nearest = float.PositiveInfinity;
                    Vector2 nearestAt = default;
                    if (traps != null) foreach (TrapArea ta in traps) if (ta != null)
                    {
                        float d = Vector2.Distance(p, ta.transform.position);
                        if (d < nearest) { nearest = d; nearestAt = ta.transform.position; }
                    }
                    if (nearest < 1.2f) nearTrap++;
                    last = DevEnemyProbe.Name(tr.e) + " " + (osc ? "salınım" : "kıpırtısız") + ": " + Window.ToString("0") + " sn yol " + path.ToString("0.00") + " / net " + net.ToString("0.00")
                           + " · konum " + p.ToString("F1") + " · hedef " + goal.ToString("F1") + " (uzaklık " + Vector2.Distance(p, goal).ToString("0.0") + ")"
                           + " · en yakın kendi tuzağı " + (float.IsInfinity(nearest) ? "yok" : nearest.ToString("0.00") + " @" + nearestAt.ToString("F1")) + " · tuzak " + (traps != null ? traps.Count : -1);
                    Log("M03", "TAKILMA " + last);
                }
                else if (!stuck && tr.inEpisode && net > 0.6f) tr.inEpisode = false;
            }
        }

        public static string Status()
        {
            if (!active) return "Çalıştırılmadı.";
            if (DevEncounter.Busy) return "Oda kuruluyor…";
            if (!DevEncounter.InGameplayRoom) return "Ölçülemedi: Gameplay odası yok.";
            if (tracks.Count == 0) return "Tuzakçı bekleniyor (" + (startedAt < 0 ? 0f : Time.time - startedAt).ToString("0") + " sn)…";
            int alive = tracks.FindAll(t => t.e != null && !t.e.IsDying).Count;
            int goals = 0, samples = 0;
            foreach (Track t in tracks) { goals += t.goalChanges; samples += t.samples; }
            return "tuzakçı " + tracks.Count + " (canlı " + alive + ") · " + (Time.time - startedAt).ToString("0") + " sn · örnek " + samples
                   + " · takılma " + episodes + " (salınım " + oscillations + ", kıpırtısız " + still + "; tuzak yanında " + nearTrap + ") · hedef değişimi " + goals
                   + (last.Length > 0 ? "\nson: " + last : "");
        }
    }

    // ───────────────────────── ortak: boss'a ulas ─────────────────────────

    /// <summary>Boss ikinci dalgada: boss gorunene kadar diger dusmanlar odulsuz kaldirilir (dalga bekcisi ilerler).</summary>
    private static int ClearToBoss()
    {
        if (DevBossControl.LivingBoss() != null) return 0;
        int removed = 0;
        var list = new List<EnemyBase>(EnemyBase.ActiveEnemies);
        foreach (EnemyBase e in list)
            if (e != null && !(e is EnemyBoss) && !e.IsDying && DevEncounter.Remove(e, out _)) removed++;
        return removed;
    }

    // ───────────────────────── K13 Sovalye ─────────────────────────

    private static class Knight
    {
        private static bool active;
        public static bool Active { set => active = value; }
        /// <summary>Olcumu durdurur: abonelikler birakilir (aksi halde sonraki odalarda ClearToBoss butun dusmanlari silerdi).</summary>
        public static void Stop()
        {
            active = false;
            DevEncounter.Runner.Ticked -= Tick;
            CombatCore.Facts.OnFact -= OnFact;
        }
        private static EnemyBoss boss;
        private static bool bossSeen;
        private static EnemyBrainState lastState;
        private static string lastMove;
        private static bool committedThisMove;
        private static int started, committed, cancelled, helpersRemoved;
        private static int hits, defended, expired, expiredOutOfReach, guarded;
        // Oyuncuya gelen gercek hasar olgulari (mermiler dahil): sovalyenin yelpaze mermileri kendi turetilmis tehdidini tasir,
        // CurrentThreatId yalniz yakin dovus hamlesini izler (MK 2026-12-14).
        private static int factHits; private static float factDamage;
        private static float commitDistSum, commitReachSum;
        private static int fairEpisodes;
        private static float fairSeconds, fairSince = -1f;
        private static readonly Dictionary<int, float> threatReach = new Dictionary<int, float>(); // tehdit -> (mesafe - erisim) taahhutte
        private static readonly HashSet<int> resolved = new HashSet<int>();
        private static float startedAt;
        private static readonly Dictionary<string, int> perMove = new Dictionary<string, int>();

        public static string Run()
        {
            RoomSO room = DevCatalog.FindRoom("Room_Boss_Sovalye");
            if (room == null) return "Ölçülemedi: Room_Boss_Sovalye katalogda yok.";
            if (!DevEncounter.StartRoom(room, SeedOr(1313, "Room_Boss_Sovalye"), 0, out string why)) return why;
            boss = null; bossSeen = false; started = committed = cancelled = helpersRemoved = hits = defended = expired = expiredOutOfReach = guarded = fairEpisodes = 0;
            commitDistSum = commitReachSum = fairSeconds = 0f; fairSince = -1f; factHits = 0; factDamage = 0f;
            CombatCore.Facts.OnFact -= OnFact; CombatCore.Facts.OnFact += OnFact;
            threatReach.Clear(); resolved.Clear(); perMove.Clear();
            active = true; DevEncounter.Runner.Ticked -= Tick; DevEncounter.Runner.Ticked += Tick; // alan yeniden yuklemesiz Play'de cift abone olmasin
            return "Room_Boss_Sovalye kuruluyor (tohum " + SeedOr(1313, "Room_Boss_Sovalye") + ").";
        }

        private static void OnFact(CombatFact f)
        {
            if (!active || !bossSeen || boss == null || boss.IsDead) return;
            if (f.kind != CombatFactKind.DamageTaken && f.kind != CombatFactKind.HeavyDamageTaken) return;
            factHits++; factDamage += f.magnitude;
        }

        private static void Tick()
        {
            if (!active || !Ready) return;
            if (bossSeen && (boss == null || boss.IsDead)) return; // boss oldu: olcum dondu
            if (boss == null)
            {
                helpersRemoved += ClearToBoss();
                boss = DevBossControl.LivingBoss();
                if (boss == null) return;
                bossSeen = true;
                startedAt = Time.time;
                lastState = boss.BrainStateNow;
                Log("K13s", "boss bulundu: " + DevEnemyProbe.Name(boss) + " · senaryo " + (boss.Script != null ? boss.Script.GetType().Name : "yok") + " · yardımcı kaldırıldı " + helpersRemoved);
            }
            EnemyBrainState s = boss.BrainStateNow;
            string move = boss.MoveNow != null ? boss.MoveNow.id : null;
            float dist = DevEnemyProbe.PlayerDistance(boss);
            if (s == EnemyBrainState.Prepare && (lastState != EnemyBrainState.Prepare || move != lastMove))
            {
                started++;
                committedThisMove = false;
                if (move != null) perMove[move] = perMove.TryGetValue(move, out int c) ? c + 1 : 1;
            }
            if (s == EnemyBrainState.Commit && (lastState != EnemyBrainState.Commit || move != lastMove))
            {
                committed++;
                committedThisMove = true;
                AttackDefinition a = boss.MoveNow;
                float reach = a != null ? a.reach : float.NaN;
                commitDistSum += dist; commitReachSum += reach;
                int tid = boss.CurrentThreatId;
                if (tid != 0) threatReach[tid] = dist - reach;
                Log("K13s", "taahhüt " + move + " · mesafe " + dist.ToString("0.00") + " / erişim " + reach.ToString("0.00") + " · tehdit #" + tid);
            }
            if (lastState == EnemyBrainState.Prepare && s != EnemyBrainState.Prepare && s != EnemyBrainState.Commit && !committedThisMove) cancelled++;
            int cur = boss.CurrentThreatId;
            if (cur != 0 && !threatReach.ContainsKey(cur) && !resolved.Contains(cur)) threatReach[cur] = float.NaN;
            // Tehdit defteri sonuclari.
            var done = new List<int>();
            foreach (KeyValuePair<int, float> kv in threatReach)
            {
                ThreatRecord r = CombatCore.Threats != null ? CombatCore.Threats.Get(kv.Key) : null;
                if (r == null) { done.Add(kv.Key); continue; }
                if (r.outcome == ThreatOutcome.Pending) continue;
                done.Add(kv.Key);
                switch (r.outcome)
                {
                    case ThreatOutcome.Hit: hits++; break;
                    case ThreatOutcome.Expired:
                        expired++;
                        if (!float.IsNaN(kv.Value) && kv.Value > 0f) expiredOutOfReach++;
                        break;
                    case ThreatOutcome.Guarded: guarded++; break;
                    default: defended++; break;
                }
                Log("K13s", "tehdit #" + kv.Key + " → " + DevEnemyProbe.OutcomeLabel(r.outcome) + (float.IsNaN(kv.Value) ? "" : " (taahhütte mesafe−erişim " + kv.Value.ToString("+0.00;-0.00") + ")"));
            }
            foreach (int id in done) { threatReach.Remove(id); resolved.Add(id); }
            bool fair = DevEnemyProbe.FairnessWaiting(boss, out _);
            if (fair && fairSince < 0f) { fairSince = Time.time; fairEpisodes++; }
            if (!fair && fairSince >= 0f) { fairSeconds += Time.time - fairSince; fairSince = -1f; }
            lastState = s;
            lastMove = move;
        }

        public static string Status()
        {
            if (!active) return "Çalıştırılmadı.";
            if (DevEncounter.Busy) return "Oda kuruluyor…";
            if (boss == null && !bossSeen) return DevEncounter.InGameplayRoom ? "Boss bekleniyor (ilk dalga ödülsüz kaldırılıyor: " + helpersRemoved + ")…" : "Ölçülemedi: Gameplay odası yok.";
            var sb = new StringBuilder();
            sb.Append(boss == null || boss.IsDead ? "boss öldü (ölçüm durdu) · " : "").Append((Time.time - startedAt).ToString("0")).Append(" sn · başlayan ").Append(started)
              .Append(" · taahhüt ").Append(committed).Append(" · iptal ").Append(cancelled)
              .Append(" · İSABET ").Append(hits).Append(" · oyuncuya hasar olgusu ").Append(factHits).Append(" (").Append(factDamage.ToString("0")).Append(", mermiler dahil)").Append(" · savunulan ").Append(defended).Append(" · gard ").Append(guarded)
              .Append(" · kimseye değmedi ").Append(expired).Append(" (taahhütte menzil dışı ").Append(expiredOutOfReach).Append(")")
              .Append(" · açık ").Append(threatReach.Count);
            if (committed > 0) sb.Append(" · ort. taahhüt mesafesi ").Append((commitDistSum / committed).ToString("0.00")).Append(" / erişim ").Append((commitReachSum / committed).ToString("0.00"));
            float fs = fairSeconds + (fairSince >= 0f ? Time.time - fairSince : 0f);
            sb.Append(" · adalet ertelemesi ").Append(fairEpisodes).Append(" (").Append(fs.ToString("0.0")).Append(" sn)");
            if (perMove.Count > 0)
            {
                sb.Append("\nhamle: ");
                foreach (KeyValuePair<string, int> kv in perMove) sb.Append(kv.Key).Append('×').Append(kv.Value).Append(' ');
            }
            sb.Append("\noyuncu girdisi sürülmez (boşta ya da elle). Boss bütçeden muaf.");
            return sb.ToString();
        }
    }

    // ───────────────────────── K13 Heroine ─────────────────────────

    private static class Heroine
    {
        private static bool active;
        public static bool Active { set => active = value; }
        public static void Stop()
        {
            active = false;
            DevEncounter.Runner.Ticked -= Tick;
        }
        private static EnemyBoss boss;
        private static bool bossSeen;
        private static float startedAt;
        private static int prepares, helpersRemoved, samples;
        private static EnemyBrainState lastState;
        private static string lastReason = "";
        private static readonly Dictionary<string, int> reasons = new Dictionary<string, int>();
        private static readonly Dictionary<EnemyBrainState, int> states = new Dictionary<EnemyBrainState, int>();
        private static float nextSample;

        public static string Run()
        {
            RoomSO room = DevCatalog.FindRoom("Room_Boss_Heroine");
            if (room == null) return "Ölçülemedi: Room_Boss_Heroine katalogda yok.";
            if (!DevEncounter.StartRoom(room, SeedOr(1314, "Room_Boss_Heroine"), 0, out string why)) return why;
            boss = null; bossSeen = false; prepares = helpersRemoved = samples = 0; lastReason = "";
            reasons.Clear(); states.Clear();
            active = true; DevEncounter.Runner.Ticked -= Tick; DevEncounter.Runner.Ticked += Tick; // alan yeniden yuklemesiz Play'de cift abone olmasin
            return "Room_Boss_Heroine kuruluyor (tohum " + SeedOr(1314, "Room_Boss_Heroine") + ").";
        }

        private static string Classify(EnemyBoss b, float now)
        {
            if (b.IsInScriptedPause) return "senaryolu ara (giriş / faz geçişi)";
            EnemyBrainState s = b.BrainStateNow;
            if (s != EnemyBrainState.Observe && s != EnemyBrainState.Position) return "hamlede (" + DevEnemyProbe.StateLabel(s) + ")";
            if (b.Script is ParentScript p && b.PhaseIndex >= 2)
            {
                if (p.Window.Open) return "Pencere açık (diz çökmüş, karar yok)";
                if (p.Window.Phase == ParentWindowPhase.Closed) return "Pencere kapandı (karar yok)";
                if (!p.ChainRunning) return "faz 3 zinciri henüz başlamadı (saniye anı)";
            }
            if (b.InMoveSequence) return "dizi adımı bekleniyor";
            if (DevReflect.TryGet(b, "nextDecisionTime", out float next) && now < next) return "karar gecikmesi";
            List<AttackDefinition> moves = DevEnemyProbe.Moves(b);
            EnemyStateMachine m = DevEnemyProbe.Machine(b);
            if (moves == null || m == null) return "Ölçülemedi (hamle listesi / durum makinesi okunamadı)";
            float dist = DevEnemyProbe.PlayerDistance(b);
            int ready = 0, inRange = 0;
            float nearMin = float.PositiveInfinity;
            foreach (AttackDefinition a in moves)
            {
                if (a == null || !a.IsAttack) continue;
                if (!m.OffCooldown(a.id, now) || !b.CanUseMoveNow(a.id)) continue;
                ready++;
                if (dist >= a.minRange && dist <= a.maxRange) inRange++;
                nearMin = Mathf.Min(nearMin, dist < a.minRange ? a.minRange - dist : dist - a.maxRange);
            }
            if (ready == 0) return "bütün saldırılar beklemede / koşulu yok";
            if (inRange == 0) return "menzilde hamle yok (mesafe " + dist.ToString("0.0") + ", en yakın sınır farkı " + nearMin.ToString("0.0") + ")";
            if (DevEnemyProbe.FairnessWaiting(b, out _)) return "StrikeFairness erteliyor";
            return "uygun hamle var, hamle başlamadı (UtilityBrain/senaryo karesi; doğrudan ölçülemedi)";
        }

        private static void Tick()
        {
            if (!active || !Ready) return;
            if (bossSeen && boss == null) return; // boss oldu ve yok edildi: olcum dondu
            if (boss == null)
            {
                helpersRemoved += ClearToBoss();
                boss = DevBossControl.LivingBoss();
                if (boss == null) return;
                bossSeen = true;
                startedAt = Time.time;
                lastState = boss.BrainStateNow;
                Log("K13h", "boss bulundu: " + DevEnemyProbe.Name(boss) + " · faz " + (boss.PhaseIndex + 1) + "/" + boss.PhaseCount + " · senaryo " + (boss.Script != null ? boss.Script.GetType().Name : "yok"));
            }
            if (boss == null || boss.IsDead) return;
            EnemyBrainState s = boss.BrainStateNow;
            if (s == EnemyBrainState.Prepare && lastState != EnemyBrainState.Prepare)
            {
                prepares++;
                Log("K13h", "HAZIRLIK başladı: " + (boss.MoveNow != null ? boss.MoveNow.id : "?") + " · mesafe " + DevEnemyProbe.PlayerDistance(boss).ToString("0.0"));
            }
            lastState = s;
            if (Time.time < nextSample) return;
            nextSample = Time.time + 0.1f;
            samples++;
            states[s] = states.TryGetValue(s, out int sc) ? sc + 1 : 1;
            string r = Classify(boss, Time.time);
            string key = r.StartsWith("menzilde hamle yok") ? "menzilde hamle yok" : r;
            reasons[key] = reasons.TryGetValue(key, out int c) ? c + 1 : 1;
            if (key != lastReason) { Log("K13h", "neden: " + r); lastReason = key; }
        }

        public static string Status()
        {
            if (!active) return "Çalıştırılmadı.";
            if (DevEncounter.Busy) return "Oda kuruluyor…";
            if (boss == null && bossSeen) return "Boss öldü ve sahneden kalktı; ölçüm durdu. Neden değişimleri olay kaydında (AI, K13h).";
            if (boss == null) return DevEncounter.InGameplayRoom ? "Boss bekleniyor (ilk dalga ödülsüz kaldırılıyor: " + helpersRemoved + ")…" : "Ölçülemedi: Gameplay odası yok.";
            var sb = new StringBuilder();
            sb.Append(boss.IsDead ? "boss öldü · " : "").Append((Time.time - startedAt).ToString("0")).Append(" sn · hazırlık başlayan ").Append(prepares)
              .Append(" · faz ").Append(boss.PhaseIndex + 1).Append('/').Append(boss.PhaseCount).Append(" · örnek ").Append(samples);
            if (samples > 0)
            {
                string topKey = null; int top = 0;
                foreach (KeyValuePair<string, int> kv in reasons) if (kv.Value > top) { top = kv.Value; topKey = kv.Key; }
                sb.Append(" · baskın neden: ").Append(topKey).Append(" %").Append((100f * top / samples).ToString("0"));
                sb.Append("\nnedenler: ");
                foreach (KeyValuePair<string, int> kv in reasons) sb.Append(kv.Key).Append(" %").Append((100f * kv.Value / samples).ToString("0")).Append(" · ");
                sb.Append("\ndurum: ");
                foreach (KeyValuePair<EnemyBrainState, int> kv in states) sb.Append(DevEnemyProbe.StateLabel(kv.Key)).Append(" %").Append((100f * kv.Value / samples).ToString("0")).Append(' ');
            }
            sb.Append("\nNeden sınıflaması örneklemedir (karar fonksiyonu çağrılmaz). Oyuncu girdisi sürülmez.");
            return sb.ToString();
        }
    }

    // ───────────────────────── M19 Elyra ─────────────────────────

    private static class Elyra
    {
        private static bool active, setupDone, targetSpawned;
        public static bool Active { set => active = value; }
        private static CompanionAgent agent;
        private static int knives0, hits, kills;
        private static float damage;
        private static readonly Dictionary<DamageOwner, int> killOwners = new Dictionary<DamageOwner, int>();
        private static int indirect0;
        private static readonly HashSet<EnemyBase> hitByElyra = new HashSet<EnemyBase>();
        private static int killedAfterElyraHit;
        private static float startedAt;
        private static string note = "";

        private static int respawns;

        public static void Stop()
        {
            active = false;
            DevEncounter.Runner.Ticked -= Tick;
            EnemyBase.OnAnyDamageResolved -= OnDamage;
        }

        /// <summary>
        /// BAGIMSIZ: her calistirmada temiz bir oda kurulur (onceki oda / boss senaryosu ya da yeniden baslatma devralinmaz;
        /// boss odasinda yeniden baslatmadan hemen sonra Elyra tutulamiyordu). Oda her seferinde ayni sabit tohumla yuklenir,
        /// onceki olcum durumu sifirlanir.
        /// </summary>
        public static string Run()
        {
            string roomName = string.IsNullOrEmpty(DevScenarioOverrides.Room) ? "Room_01" : DevScenarioOverrides.Room;
            RoomSO room = DevCatalog.FindRoom(roomName);
            if (room == null) return "Ölçülemedi: " + roomName + " katalogda yok.";
            int seed = SeedOr(1319, roomName) ?? 1319;
            Stop();
            if (!DevEncounter.StartRoom(room, seed, 0, out string why)) return why;
            agent = null; setupDone = false; targetSpawned = false; hits = kills = killedAfterElyraHit = 0; damage = 0f; respawns = 0;
            knives0 = 0; indirect0 = 0; startedAt = 0f;
            killOwners.Clear(); hitByElyra.Clear(); note = "";
            EnemyBase.OnAnyDamageResolved -= OnDamage; EnemyBase.OnAnyDamageResolved += OnDamage;
            active = true; DevEncounter.Runner.Ticked -= Tick; DevEncounter.Runner.Ticked += Tick; // alan yeniden yuklemesiz Play'de cift abone olmasin
            return roomName + " kuruluyor (tohum " + seed + "); Elyra oda hazır olunca çıkarılacak.";
        }

        private static void Tick()
        {
            if (!active || !Ready) return;
            // Oda yeniden kurulurken (sahne degisimi) Elyra yok olursa: en cok iki kez yeniden cikar, sessizce kaybolmasin.
            if (setupDone && agent == null && respawns < 2) { respawns++; setupDone = false; Log("M19", "Elyra sahadan düştü; yeniden çıkarılıyor (" + respawns + "/2)"); }
            if (!setupDone)
            {
                setupDone = true;
                agent = DevEncounter.SpawnCompanion(NpcIds.Elyra, out string why);
                if (agent == null) { note = "Elyra çıkarılamadı: " + why; Log("M19", note); return; }
                knives0 = agent.KnivesThrown;
                indirect0 = IndirectKillCredit.Published;
                startedAt = Time.time;
                Vector2 near = (Vector2)agent.transform.position + new Vector2(3f, 0f);
                EnemyBase t = EnemyLineOfSightUtility.IsPointNavigable(near, 0.3f) ? DevEncounter.SpawnByName("Enemy_Melee", near) : DevEncounter.SpawnByName("Enemy_Melee", null);
                targetSpawned = t != null;
                Log("M19", "Elyra sv" + agent.Level + " sahada; hedef " + (t != null ? DevEnemyProbe.Name(t) + " (Elyra'ya 3 birim)" : "doğurulamadı: " + DevEncounter.LastResult));
            }
        }

        private static void OnDamage(EnemyBase e, EnemyDamageResult r)
        {
            if (!active || agent == null) return;
            GameObject inst = r.payload.instigator;
            bool byElyra = inst != null && inst == agent.gameObject;
            if (byElyra)
            {
                hits++;
                damage += r.appliedHealthDamage;
                hitByElyra.Add(e);
            }
            if (!r.killed) return;
            if (!byElyra && !hitByElyra.Contains(e)) return; // yalniz Elyra'nin degdigi dusmanlarin olumu
            kills++;
            DamageOwner o = KillOwnership.OwnerOf(r.payload);
            killOwners[o] = killOwners.TryGetValue(o, out int c) ? c + 1 : 1;
            if (!byElyra) killedAfterElyraHit++;
            Log("M19", DevEnemyProbe.Name(e) + " öldü · sahip " + o + (byElyra ? " (Elyra'nın bıçağı)" : " (Elyra önce vurmuştu, son darbe başkası)"));
        }

        public static string Status()
        {
            if (!active) return "Çalıştırılmadı.";
            if (DevEncounter.Busy) return "Oda kuruluyor…";
            if (note.Length > 0) return note;
            if (agent == null) return setupDone ? "Elyra sahadan çekildi (düştü ya da oda değişti)." : "Oda hazır olunca Elyra çıkarılacak…";
            int thrown = agent.KnivesThrown - knives0;
            float nearest = float.PositiveInfinity;
            foreach (EnemyBase e in EnemyBase.ActiveEnemies)
                if (e != null && !e.IsDying) nearest = Mathf.Min(nearest, Vector2.Distance(e.transform.position, agent.transform.position));
            var sb = new StringBuilder();
            sb.Append("Elyra sv").Append(agent.Level).Append(agent.Standing ? "" : " (düştü)").Append(" · ").Append((Time.time - startedAt).ToString("0")).Append(" sn")
              .Append(" · bırakılan bıçak ").Append(thrown).Append(" · isabet ").Append(hits).Append(" (hasar ").Append(damage.ToString("0")).Append(")")
              .Append(" · ıska ").Append(Mathf.Max(0, thrown - hits)).Append(" (uçuşta hedef öldü/yok ya da ikinci bıçak)")
              .Append(" · ölüm ").Append(kills).Append(" (son darbe başkası ").Append(killedAfterElyraHit).Append(")");
            if (killOwners.Count > 0)
            {
                sb.Append(" · sahip: ");
                foreach (KeyValuePair<DamageOwner, int> kv in killOwners) sb.Append(kv.Key).Append(' ').Append(kv.Value).Append(' ');
            }
            sb.Append(" · dolaylı öldürme olgusu +").Append(IndirectKillCredit.Published - indirect0).Append(" (son ").Append(IndirectKillCredit.LastCredit).Append(")")
              .Append(" · en yakın rakip ").Append(float.IsInfinity(nearest) ? "yok" : nearest.ToString("0.0")).Append(" (atış menzili 11)")
              .Append(targetSpawned ? "" : " · hedef doğurulamadı");
            sb.Append("\nAtış = bırakılan bıçak (CompanionAgent.KnivesThrown); bırakılmadan iptal edilen denemeler ölçülemedi.");
            return sb.ToString();
        }
    }
}
#endif
