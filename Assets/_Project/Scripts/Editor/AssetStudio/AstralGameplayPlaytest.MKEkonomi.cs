using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// M/K teknik iyilestirme (2026-12-14) ekonomi ve kosu suresi OLCUMU (-tbMKEkonomi). Yalniz izole kopya ve batchmode.
/// Bu senaryo hicbir ekonomi degerini degistirmez (S05); yalniz olcer ve rapora yazar. Sonuc satirlari "mke:" on ekiyle
/// gelir; sayisal olcumler rapor anahtarlarindadir (mkeKosular, mkeDuello, mkeSilahEgrisi, mkePasif).
///
/// ETIKET: Buradaki sureler OTOMASYON suresidir (oyuncu hareketsiz, dusmanlar tek hamlede oyuncuya ait ikincil hasarla
/// olduruluyor, kapiya yuruyus yok, kapi odulu secilmiyor); insan oynanisi DEGILDIR. Insan suresi icin
/// Docs/design/olcum-verileri/mk-20261214/ekonomi-kosu-olcumu.md icindeki elle protokol kullanilir.
///
/// Gercek akis: Hub -> HubManager.StartRun -> RunManager/RoomManager'in kendi oda kurulumu -> oda temizlenince
/// RoomManager.FinishRoomCleared (RunManager.GrantPendingReward -> roomsCleared++) -> LevelManager.LoadNextLevel (kapi
/// gecisinin yaptigi sahne yeniden yuklemesi). Dusman olumu EnemyBase.TakeSecondaryDamage(oyuncu) ile: gercek Die yolu
/// (altin, ganimet, oda dalgasi) ve oyuncuya ait dolayli oldurme odulu (IndirectKill: oldurme XP'si, Tempo).
/// Sure: Developer Mode kosu saati (DevRunClockDriver.Clock; Toplam / Aktif / Yukleme / Duraklatma ayri).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private const int MkeSeedA = 20261214, MkeSeedB = 20261215;
    private const double MkeBudgetSeconds = 450.0; // yeni kosu bu sureden sonra baslamaz

    private sealed class MkeKill
    {
        public string room, name, cls, path;
        public int tier, gold, bankGoldDelta, overdriveXp;
    }

    private static IEnumerator MKEkonomiScenario()
    {
        report["schema"] = "tb.mk-ekonomi/1";
        report["generatedAt"] = System.DateTime.Now.ToString("s");
        report["etiket"] = "OTOMASYON suresi (insan suresi degil); simulasyon ayri belgede; insan oynanisi olculmedi";
        double scenarioStart = EditorApplication.timeSinceStartup;
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null && RunManager.Instance != null, 60);
        RouteChapterSO chapter = RouteFlow.Chapter;
        if (Player() == null || RunManager.Instance == null || chapter == null)
        {
            Check("mke:oyunAcildi", false, chapter == null ? "rota verisi yok" : "oyuncu/RunManager yok");
            yield break;
        }
        List<RoomSO> common = chapter.commonRooms.Where(r => r != null).ToList();
        Check("mke:ortakBolum11Oda", common.Count == 11, common.Count + " oda");

        // 0) Silah tablosu (salt okunur): tur malzemesi kimligi (Dogum Pencesi: onceki gozlem Ham Demir) ve 1. seviye bedeli.
        MkeWeaponTable();

        // 1) Duello sikligi: kosu planindan (oda kurmadan), cok tohum. K25 ayni plan = ayni tohum; oynanan kosularla capraz denetlenir.
        MkeUseCommonSection(); // tarama da gercek ortak bolum uzerinde (editor test akisi acik olabilir)
        MkeDuelPlanSurvey(RunManager.Instance, common.Count);

        // 1b) Bagimsiz test oturumu (Hub'da): editor test akisinin 3 odalik listesi yerine gercek 11 odalik ortak bolum calisir
        // ve kayit yalitilir (silah egrisi gercek kaydi degistirmez).
        yield return MkeEnterTestSession();
        if (!DevSession.IsTest) yield break;

        // 2) Gercek kosular (otomasyon). Ayni tohum iki kez: T0 ve T2 oldurme (Overdrive oldurme XP'si >= T2 sartli).
        var runs = new List<object>();
        report["mkeKosular"] = runs;
        var plan = new List<KeyValuePair<int, bool>>
        {
            new KeyValuePair<int, bool>(MkeSeedA, false),
            new KeyValuePair<int, bool>(MkeSeedA, true),
            new KeyValuePair<int, bool>(MkeSeedB, false),
        };
        var playedDuel = new Dictionary<int, int>();
        for (int i = 0; i < plan.Count; i++)
        {
            if (EditorApplication.timeSinceStartup - scenarioStart > MkeBudgetSeconds)
            {
                Check("mke:butceAsildi:kosu" + (i + 1), true, "sure butcesi (" + MkeBudgetSeconds + " sn) dolu; kosu atlandi");
                continue;
            }
            yield return MkeRun(i + 1, plan[i].Key, plan[i].Value, common, runs, playedDuel);
        }
        // Ayni tohum iki kez oynandiysa oda ve duello yerlesimi ayni olmali (K25).
        MkeSeedRepeatCheck(runs);

        // 3) Pasif oyuncu ornegi (ayri etiket): hicbir sey yapmayan, olmeyen oyuncu; dusman saldiri hizi.
        if (EditorApplication.timeSinceStartup - scenarioStart < MkeBudgetSeconds + 30)
            yield return MkePassiveSample(common[0], 20.0);
        else
            Check("mke:pasifAtlandi", true, "sure butcesi");

        // 4) Silah ilerleme egrisi (kural olcumu; izole kayitta gercek TryUpgrade/TryAwaken, zar oyunun kendi zari).
        MkeWeaponCurves();

        report["mkeToplamSure"] = (EditorApplication.timeSinceStartup - scenarioStart).ToString("F1");
        keepAlive = false;
        Check("mke:senaryoBitti", true);
    }

    private static IEnumerator MkeEnterTestSession()
    {
        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(1.0);
        bool entered = DevSession.IsTest || DevSession.EnterTest(DevProfileKind.Bagimsiz, out string why);
        Check("mke:testOturumu", entered && DevSession.IsTest, "bagimsiz test profili");
        if (!DevSession.IsTest) yield break;
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(0.8);
    }

    // ───────────────────────── silah tablosu ─────────────────────────

    private static void MkeWeaponTable()
    {
        var rows = new List<object>();
        report["mkeSilahTablosu"] = rows;
        List<WeaponSO> weapons = DevSmith.Weapons();
        string dogumMaterial = "?";
        foreach (WeaponSO w in weapons)
        {
            string key = WeaponKeyResolver.KeyOf(w);
            WeaponType type = WeaponArchetypeDefaults.ResolveWeaponType(w);
            string material = ItemIds.TypeMaterialFor(type);
            WeaponUpgradeAttempt a = WeaponProgressionService.BuildAttempt(w, 0);
            rows.Add(key + " | tur " + type + " | tur malzemesi " + material + " | " + a.action + " L" + a.currentLevel + "->" + a.targetLevel
                + " | altin " + a.goldCost + " | malz " + string.Join("+", a.cost.items.Select(l => l.itemId + "x" + l.count))
                + " | taban sans " + a.baseChance.ToString("0.00"));
            if (key == WeaponIds.DogumPencesi) dogumMaterial = material + " (tur " + type + ")";
        }
        report["mkeDogumPencesiMalzemesi"] = dogumMaterial;
        Check("mke:dogumPencesiMalzemeKimligi", dogumMaterial != "?", dogumMaterial + " (onceki gozlem: Ham Demir; kimlik " + ItemIds.HamDemir + ")");
    }

    // ───────────────────────── duello sikligi (plan) ─────────────────────────

    /// <summary>Plan satirinda duello dalgasi: KosuDensityPlan her dalgayi "dN <tur> ..." yazar.</summary>
    private static int MkeCountDuel(List<string> plan) => plan.Count(p => p != null && p.Contains(" Duel "));

    private static void MkeDuelPlanSurvey(RunManager run, int count)
    {
        int cleared = run.roomsCleared;
        int? pin = RunManager.EncounterSeedPin;
        try
        {
            const int seeds = 100;
            int runsWithDuel = 0, totalDuel = 0;
            var perRoom = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int s = 1; s <= seeds; s++)
            {
                var order = new List<RoomSO>();
                List<string> p = KosuDensityPlan(run, count, 1000 + s, order, new List<string>());
                int d = MkeCountDuel(p);
                totalDuel += d;
                if (d > 0) runsWithDuel++;
                for (int i = 0; i < p.Count; i++)
                    if (p[i] != null && p[i].Contains(" Duel ")) { string n = order[i] != null ? order[i].name : "?"; perRoom.TryGetValue(n, out int c); perRoom[n] = c + 1; }
            }
            report["mkeDuelloPlan"] = "ortak bolum " + count + " oda, " + seeds + " tohum: kosu basi duello dalgasi " + (totalDuel / (double)seeds).ToString("0.000")
                + ", en az bir duello olan kosu " + (runsWithDuel / (double)seeds).ToString("0.000") + " (onceki olcum 0.07/kosu); odalara dagilim "
                + string.Join(", ", perRoom.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "=" + k.Value));
            Check("mke:duelloSikligiOlculdu", true, report["mkeDuelloPlan"]);
        }
        finally
        {
            RunManager.EncounterSeedPin = pin;
            run.roomsCleared = cleared;
        }
    }

    // ───────────────────────── kosu ─────────────────────────

    private static string MkeItems(InventoryState s) =>
        s == null || s.entries == null ? "" : string.Join("+", s.entries.Where(e => e != null && e.count > 0).OrderBy(e => e.itemId, StringComparer.Ordinal).Select(e => e.itemId + "x" + e.count));

    private static Dictionary<string, int> MkeItemMap(InventoryState s)
    {
        var d = new Dictionary<string, int>(StringComparer.Ordinal);
        if (s != null && s.entries != null) foreach (InventoryEntry e in s.entries) if (e != null && e.count > 0) d[e.itemId] = e.count;
        return d;
    }

    private static string MkeDelta(Dictionary<string, int> before, Dictionary<string, int> after) =>
        string.Join("+", after.Where(k => k.Value - (before.TryGetValue(k.Key, out int b) ? b : 0) > 0)
            .OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "x" + (k.Value - (before.TryGetValue(k.Key, out int b2) ? b2 : 0))));

    /// <summary>Demirci erisimi: eldeki (kalici + kosu) altin ve malzemeyle bir sonraki islemi karsilayabilen silah sayisi.</summary>
    private static string MkeAccess(out int affordableAll, out int affordablePersistent)
    {
        affordableAll = affordablePersistent = 0;
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data == null) return "kayit yok";
        int goldAll = ProgressionResourceWalletService.GetPersistentAmount(ProgressionResourceType.Gold) + RunResourceBankService.GetAmount(ProgressionResourceType.Gold);
        Dictionary<string, int> persistent = MkeItemMap(InventoryService.Persistent), run = MkeItemMap(InventoryService.Run);
        int Held(string id) => (persistent.TryGetValue(id, out int a) ? a : 0) + (run.TryGetValue(id, out int b) ? b : 0);
        string starterRow = "";
        foreach (WeaponSO w in DevSmith.Weapons())
        {
            WeaponUpgradeAttempt at = WeaponProgressionService.BuildAttempt(w, 0);
            if (at.action == WeaponNextAction.Maxed || !string.IsNullOrEmpty(at.blockedReason)) continue;
            bool all = goldAll >= at.cost.gold && at.cost.items.All(l => Held(l.itemId) >= l.count);
            if (all) affordableAll++;
            if (at.CanAttempt) affordablePersistent++;
            string key = WeaponKeyResolver.KeyOf(w);
            if (key == data.equippedWeaponName || key == WeaponIds.DogumPencesi)
                starterRow += (starterRow.Length > 0 ? "; " : "") + key + " " + at.action + " L" + at.currentLevel + "->" + at.targetLevel + " gerek altin " + at.cost.gold
                    + " malz " + string.Join("+", at.cost.items.Select(l => l.itemId + "x" + l.count)) + " (kosu dahil " + (all ? "yeter" : "yetmez") + ", yalniz kalici " + (at.CanAttempt ? "yeter" : "yetmez") + ")";
        }
        return starterRow;
    }

    /// <summary>Editor test akisi aciksa RunManager.Awake oda sirasini test odalariyla ezer (EditorPrefs; kullanici ayari,
    /// degistirilmez). Olcum gercek ortak bolumu ister: StartRun'dan once sira ortak bolume geri yazilir ve raporlanir.</summary>
    private static void MkeUseCommonSection()
    {
        RunManager run = RunManager.Instance;
        RouteChapterSO chapter = RouteFlow.Chapter;
        if (run == null || chapter == null || chapter.commonRooms == null) return;
        if (!EditorPrefs.GetBool(EditorTestFlow.EnabledKey, false)) return;
        run.roomSequence = chapter.commonRooms.Where(r => r != null).ToList();
        report["mkeEditorTestAkisiEzildi"] = true;
    }

    private static IEnumerator MkeRun(int index, int seed, bool t2, List<RoomSO> common, List<object> runs, Dictionary<int, int> playedDuel)
    {
        string label = "kosu" + index + "(tohum " + seed + (t2 ? ", T2 oldurme" : ", T0 oldurme") + ")";
        RunManager.EncounterSeedPin = seed;
        double runStart = EditorApplication.timeSinceStartup;
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null, 15);
        yield return Seconds(1.0);
        if (!AstralGameplayLook.Wanted) yield return F8();
        MkeUseCommonSection(); // makinenin editor test akisi (kullanici ayari, degistirilmez) RunManager.Awake'te sirayi ezer
        Object.FindAnyObjectByType<HubManager>().StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null && RoomManager.Instance != null, 25);
        keepAlive = true; // oyuncu pasif: dusman saldirilarindan olmesin (olcum olum degil, oda suresi)
        RunManager run = RunManager.Instance;
        Check("mke:" + label + ":baslangic", run != null && run.roomsCleared == 0 && run.EncounterSeed == seed, run != null ? "tohum " + run.EncounterSeed : "RunManager yok");
        Check("mke:" + label + ":gercekOrtakBolum", run != null && run.roomSequence != null && run.roomSequence.Take(common.Count).SequenceEqual(common)
            && RoomManager.Instance != null && RoomManager.Instance.currentRoomData == common[0],
            (run != null && run.roomSequence != null ? string.Join(",", run.roomSequence.Take(common.Count).Select(r => r != null ? r.name : "-")) : "yok")
            + (EditorPrefs.GetBool(EditorTestFlow.EnabledKey, false) ? " (EditorTestFlow ACIK)" : ""));
        Check("mke:" + label + ":kosuSaatiCalisiyor", DevRunClockDriver.Clock.Running, "saat " + (DevRunClockDriver.Clock.Running ? "acik" : "kapali (DevModeRoot AlwaysTick calismiyor?)") + ", " + DevRunClockDriver.LastEvent);

        var rooms = new List<object>();
        var kills = new List<MkeKill>();
        int duelRooms = 0;
        var itemsAtStart = MkeItemMap(InventoryService.Run);
        int goldAtStart = RunResourceBankService.GetAmount(ProgressionResourceType.Gold);
        double transitionSeconds = 0;
        FieldInfo spawning = typeof(RoomManager).GetField("isSpawningWave", Hidden);
        FieldInfo densityField = typeof(RoomManager).GetField("densityPlan", Hidden);
        bool aborted = false;

        for (int i = 0; i < common.Count && !aborted; i++)
        {
            RoomSO expected = RouteFlow.ResolveRoom(common[i]); // form secilmis kayitta Buyuk Seytan yerine Yankisi (oyunun kendi kurali)
            yield return Until(() => RoomManager.Instance != null && RoomManager.Instance.currentRoomData == expected && Living().Count > 0, 30);
            RoomManager rm = RoomManager.Instance;
            bool roomOk = rm != null && rm.currentRoomData == expected && Living().Count > 0;
            Check("mke:" + label + ":oda" + (i + 1) + ":" + expected.name + ":kuruldu", roomOk, rm != null && rm.currentRoomData != null ? rm.currentRoomData.name : "oda yok");
            if (!roomOk) { aborted = true; break; }

            bool isBossRoom = expected.isBossRoom;
            int enemiesFirstSeen = Living().Count;
            double t0 = EditorApplication.timeSinceStartup;
            float gt0 = Time.time;
            int bank0 = RunResourceBankService.GetAmount(ProgressionResourceType.Gold);
            Dictionary<string, int> items0 = MkeItemMap(InventoryService.Run);
            int xpTree0 = SkillTreeManager.Instance != null ? SkillTreeManager.Instance.GetXp(SkillTreeIds.Overdrive) : -1;
            int xpEvents = 0;
            Action<string, int> onXp = (tree, amount) => { if (tree == SkillTreeIds.Overdrive) xpEvents += amount; };
            SkillTreeManager xpOwner = SkillTreeManager.Instance;
            if (xpOwner != null) xpOwner.OnXpGained += onXp;
            int roomKills0 = kills.Count;
            var attempts = new Dictionary<EnemyBase, int>();
            double limit = t0 + 90.0;
            int peak = enemiesFirstSeen;
            try
            {
                while (!RoomClear() && EditorApplication.timeSinceStartup < limit)
                {
                    List<EnemyBase> living = Living();
                    peak = Math.Max(peak, living.Count);
                    foreach (EnemyBase e in living)
                    {
                        if (e == null || e.IsDying) continue;
                        yield return MkeKillOne(e, t2, expected.name, kills, attempts, xpOwner, () => xpEvents, v => xpEvents = v);
                    }
                    yield return null;
                }
            }
            finally
            {
                if (xpOwner != null) xpOwner.OnXpGained -= onXp;
            }
            bool cleared = RoomClear();
            double realSeconds = EditorApplication.timeSinceStartup - t0;
            float gameSeconds = Time.time - gt0;
            // Oda temizlendi karesinden sonra kapi/oda bitis islemleri ve kosu saati gecisi icin kisa bekleme.
            yield return Seconds(0.3);
            bool duel = false;
            if (densityField != null && RoomManager.Instance != null)
            {
                var dp = densityField.GetValue(RoomManager.Instance) as EncounterDensityLayer.RoomPlan;
                duel = dp != null && dp.duelEntry != null;
            }
            if (duel) duelRooms++;
            DevRunClock.RoomSpan span = DevRunClockDriver.Clock.Rooms.LastOrDefault(r => r.room == expected.name);
            int bankDelta = RunResourceBankService.GetAmount(ProgressionResourceType.Gold) - bank0;
            string itemDelta = MkeDelta(items0, MkeItemMap(InventoryService.Run));
            int xpDelta = SkillTreeManager.Instance != null && xpTree0 >= 0 ? SkillTreeManager.Instance.GetXp(SkillTreeIds.Overdrive) - xpTree0 : xpEvents;
            string access = MkeAccess(out int affAll, out int affPersist);
            var roomKills = kills.Skip(roomKills0).ToList();
            rooms.Add(new Dictionary<string, object>
            {
                ["sira"] = i + 1,
                ["oda"] = expected.name,
                ["tur"] = expected.encounterType.ToString() + (isBossRoom ? "/boss" : ""),
                ["temizlendi"] = cleared,
                ["otomasyonGercekSn"] = Math.Round(realSeconds, 2),
                ["oyunSn"] = Math.Round(gameSeconds, 2),
                ["saatOdaAktifSn"] = span != null ? Math.Round(span.active, 2) : -1.0,
                ["saatOdaToplamSn"] = span != null ? Math.Round(span.total, 2) : -1.0,
                ["saatOdaTemizlendi"] = span != null && span.cleared,
                ["ilkDusman"] = enemiesFirstSeen,
                ["tepeDusman"] = peak,
                ["olenDusman"] = roomKills.Count,
                ["olumAltini"] = roomKills.Sum(k => k.gold),
                ["bankaAltinDegisimi"] = bankDelta,
                ["kosuEnvanterDegisimi"] = itemDelta,
                ["overdriveXpDegisimi"] = xpDelta,
                ["xpOlayToplami"] = xpEvents,
                ["duello"] = duel,
                ["demirciErisimiTumSilah(kosuDahil)"] = affAll,
                ["demirciErisimiTumSilah(yalnizKalici)"] = affPersist,
                ["demirciErisimiAyrinti"] = access,
            });
            Check("mke:" + label + ":oda" + (i + 1) + ":temizlendi", cleared, expected.name + " " + realSeconds.ToString("F1") + " sn, " + roomKills.Count + " olum");

            if (i == common.Count - 1)
            {
                // Son oda: Buyuk Seytan sonrasi form secimi acilir; kosuyu sahipsiz birakmamak icin kapatilir (Insan; kayda yazilmaz).
                yield return Seconds(0.6);
                if (FormChoiceOpen())
                {
                    MethodInfo choose = typeof(FormChoiceUI).GetMethod("Choose", Hidden);
                    choose.Invoke(FormChoiceUI.Instance, new object[] { TempoBladeForm.Human });
                    typeof(FormChoiceUI).GetMethod("ConfirmChoice", Hidden).Invoke(FormChoiceUI.Instance, null);
                    yield return Seconds(0.5);
                }
                break;
            }

            // Kapi gecisi: oyunun kendi sahne yeniden yuklemesi (yukleme suresi kosu saatinde "Yukleniyor").
            double tt = EditorApplication.timeSinceStartup;
            PlayerCombat oldPlayer = Player();
            LevelManager.Instance.LoadNextLevel();
            yield return Until(() => oldPlayer == null && Player() != null && RoomManager.Instance != null && Look() != null && Look().Open
                && AstralRoom.Current != null, 25);
            transitionSeconds += EditorApplication.timeSinceStartup - tt;
            keepAlive = true;
        }

        // Kosu saati ozeti (Total/Active/Paused/Loading ayri; sinirlar DevRunClockDriver.Boundaries).
        DevRunClock clk = DevRunClockDriver.Clock;
        double autoTotal = EditorApplication.timeSinceStartup - runStart;
        int totalGold = RunResourceBankService.GetAmount(ProgressionResourceType.Gold) - goldAtStart;
        string itemsRun = MkeDelta(itemsAtStart, MkeItemMap(InventoryService.Run));
        int totalXp = kills.Sum(k => k.overdriveXp);
        var byTier = kills.GroupBy(k => k.tier).OrderBy(g => g.Key).Select(g => "T" + g.Key + ": " + g.Count() + " olum, Overdrive XP " + g.Sum(k => k.overdriveXp)
            + " (olum basina " + (g.Sum(k => k.overdriveXp) / (double)g.Count()).ToString("0.0") + ")");
        var byClass = kills.GroupBy(k => k.cls).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + ": " + g.Count() + " olum, altin " + g.Sum(k => k.gold)
            + ", XP " + g.Sum(k => k.overdriveXp));
        var summary = new Dictionary<string, object>
        {
            ["etiket"] = "OTOMASYON (insan degil)",
            ["kosu"] = label,
            ["tohum"] = seed,
            ["oldurmeTempo"] = t2 ? "T2+8 (her olumden once)" : "T0 (0)",
            ["oynananOda"] = rooms.Count,
            ["otomasyonToplamGercekSn"] = Math.Round(autoTotal, 1),
            ["saatToplamSn"] = Math.Round(clk.Total, 1),
            ["saatAktifSn"] = Math.Round(clk.Active, 1),
            ["saatDuraklatmaSn"] = Math.Round(clk.Paused, 1),
            ["saatYuklemeSn"] = Math.Round(clk.Loading, 1),
            ["saatBossAktifSn"] = Math.Round(clk.BossActive(), 1),
            ["kapiGecisiToplamSn(yukleme)"] = Math.Round(transitionSeconds, 1),
            ["saatKosuOrtadaBasladi"] = DevRunClockDriver.StartedMidRun,
            ["saatOdalari"] = clk.Rooms.Select(r => r.room + (r.boss ? "[boss]" : "") + " aktif " + r.active.ToString("F1") + " toplam " + r.total.ToString("F1") + (r.cleared ? "" : " (temizlenmedi)")).ToList(),
            ["oldurmeSayisi"] = kills.Count,
            ["olumAltiniToplam"] = kills.Sum(k => k.gold),
            ["bankaAltinToplam(kapiOdulsuz)"] = totalGold,
            ["kosuEnvanterToplam"] = itemsRun,
            ["overdriveXpToplam"] = totalXp,
            ["tempoKademesineGoreXp"] = byTier.ToList(),
            ["sinifaGore"] = byClass.ToList(),
            ["oldurmeYolu"] = string.Join(", ", kills.GroupBy(k => k.path).Select(g => g.Key + "=" + g.Count())),
            ["duelloOdasi"] = duelRooms,
            ["odalar"] = rooms,
        };
        runs.Add(summary);
        playedDuel[index] = duelRooms;
        Check("mke:" + label + ":tumOdalarTemizlendi", !aborted && rooms.Count == common.Count && rooms.All(r => (bool)((Dictionary<string, object>)r)["temizlendi"]), rooms.Count + "/" + common.Count);
        Check("mke:" + label + ":saatAktifToplamdanBuyukDegil", clk.Active <= clk.Total + 0.01, clk.Active.ToString("F1") + " / " + clk.Total.ToString("F1"));
        Check("mke:" + label + ":gercekOldurmeYolu", kills.Any(k => k.path == "ikincil(oyuncu)") && kills.All(k => k.path == "ikincil(oyuncu)" || k.path == "TakeDamage(sahipsiz, boss)"), string.Join(", ", kills.GroupBy(k => k.path).Select(g => g.Key + "=" + g.Count())));
        keepAlive = false;
    }

    /// <summary>Dusmani oyuncuya ait ikincil hasarla oldurur (gercek Die yolu + dolayli oldurme odulu) ve altin / XP farkini yazar.</summary>
    private static IEnumerator MkeKillOne(EnemyBase e, bool t2, string room, List<MkeKill> kills, Dictionary<EnemyBase, int> attempts,
        SkillTreeManager xpOwner, Func<int> getXp, Action<int> setXp)
    {
        TempoManager tm = TempoManager.Instance;
        if (tm != null) tm.SetTempoImmediate(t2 ? tm.tier2Start + 8f : 0f, true);
        int tier = tm != null ? (int)tm.CurrentTier : -1;
        int gold = e.GoldOnDeath;
        string cls = e.CombatClass.ToString();
        string name = e.EnemyData != null ? e.EnemyData.name : e.GetType().Name;
        int xp0 = getXp();
        int bank0 = RunResourceBankService.GetAmount(ProgressionResourceType.Gold);
        attempts.TryGetValue(e, out int tries);
        attempts[e] = tries + 1;
        string path = "ikincil(oyuncu)";
        // Boss senaryo kilidi / faz gecisi ikincil hasari yutabilir; 4 denemeden sonra sahipsiz TakeDamage (etiketli).
        if (tries >= 4 && e is EnemyBoss) { e.TakeDamage(100000f); path = "TakeDamage(sahipsiz, boss)"; }
        else e.TakeSecondaryDamage(100000f, 0f, Player().gameObject);
        for (int f = 0; f < 4; f++) yield return null; // dolayli oldurme odulu kare sonunda cozulur
        if (e == null || e.IsDying)
            kills.Add(new MkeKill { room = room, name = name, cls = cls, path = path, tier = tier, gold = gold,
                bankGoldDelta = RunResourceBankService.GetAmount(ProgressionResourceType.Gold) - bank0, overdriveXp = getXp() - xp0 });
    }

    private static void MkeSeedRepeatCheck(List<object> runs)
    {
        var a = runs.Cast<Dictionary<string, object>>().Where(r => (int)r["tohum"] == MkeSeedA).ToList();
        if (a.Count < 2) { Check("mke:ayniTohumAyniDuello", true, "ayni tohumla iki kosu yok (butce)"); return; }
        string Duels(Dictionary<string, object> r) => string.Join(",", ((List<object>)r["odalar"]).Cast<Dictionary<string, object>>().Select(o => (bool)o["duello"] ? "1" : "0"));
        string Sizes(Dictionary<string, object> r) => string.Join(",", ((List<object>)r["odalar"]).Cast<Dictionary<string, object>>().Select(o => o["ilkDusman"].ToString()));
        bool sameDuel = Duels(a[0]) == Duels(a[1]);
        bool sameCount = Sizes(a[0]) == Sizes(a[1]);
        Check("mke:ayniTohumAyniDuello", sameDuel, Duels(a[0]) + " / " + Duels(a[1]));
        Check("mke:ayniTohumAyniIlkDusmanSayisi", sameCount, Sizes(a[0]) + " / " + Sizes(a[1]));
    }

    // ───────────────────────── pasif oyuncu ─────────────────────────

    /// <summary>
    /// Pasif oyuncu: oyuncu hicbir girdi vermez, olmez (keepAlive); dusmanlar N saniye saldirir. Olculen: saldiri olgusu hizi,
    /// savunma hatasi olgulari, canli dusman sayisi. Oda bu sure icinde bitmez; sure "taban" degil dusman saldiri hizidir.
    /// </summary>
    private static IEnumerator MkePassiveSample(RoomSO room, double seconds)
    {
        RunManager.EncounterSeedPin = MkeSeedA;
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null, 15);
        yield return Seconds(1.0);
        if (!AstralGameplayLook.Wanted) yield return F8();
        MkeUseCommonSection(); // makinenin editor test akisi (kullanici ayari, degistirilmez) RunManager.Awake'te sirayi ezer
        Object.FindAnyObjectByType<HubManager>().StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null && Living().Count > 0, 25);
        keepAlive = true;
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        double firstAttack = -1;
        double t0 = EditorApplication.timeSinceStartup;
        Action<CombatFact> listener = f =>
        {
            string k = f.kind.ToString();
            counts.TryGetValue(k, out int n);
            counts[k] = n + 1;
            if (f.kind == CombatFactKind.AttackStarted && firstAttack < 0) firstAttack = EditorApplication.timeSinceStartup - t0;
        };
        CombatCore.AddFactListener(listener);
        int living0 = Living().Count, livingMax = living0;
        try
        {
            while (EditorApplication.timeSinceStartup - t0 < seconds)
            {
                livingMax = Math.Max(livingMax, Living().Count);
                yield return null;
            }
        }
        finally
        {
            CombatCore.RemoveFactListener(listener);
        }
        int attacks = counts.TryGetValue("AttackStarted", out int a) ? a : 0;
        report["mkePasif"] = new Dictionary<string, object>
        {
            ["etiket"] = "PASIF OYUNCU (girdi yok, olmez); insan degil",
            ["oda"] = room.name,
            ["sureSn"] = seconds,
            ["ilkDusman"] = living0,
            ["tepeDusman"] = livingMax,
            ["ilkSaldiriSn"] = Math.Round(firstAttack, 2),
            ["saldiriOlgusu"] = attacks,
            ["saldiriHizi(sn)"] = Math.Round(attacks / seconds, 3),
            ["olgular"] = string.Join(", ", counts.Select(k => k.Key + "=" + k.Value)),
            ["oyuncuCan"] = Player() != null ? Player().currentHealth.ToString("F0") + "/" + Player().maxHealth.ToString("F0") : "-",
        };
        Check("mke:pasifOrnekOlculdu", living0 > 0, "dusman " + living0 + ", saldiri " + attacks + " / " + seconds + " sn");
        keepAlive = false;
    }

    // ───────────────────────── silah ilerleme egrisi ─────────────────────────

    private static void MkeWeaponCurves()
    {
        var rows = new List<object>();
        report["mkeSilahEgrisi"] = rows;
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data == null) { Check("mke:silahEgrisi", false, "kayit yok"); return; }
        var targets = new List<WeaponSO>();
        WeaponSO starter = DevSmith.Weapons().FirstOrDefault(w => WeaponKeyResolver.KeyOf(w) == data.equippedWeaponName);
        WeaponSO dogum = DevSmith.Weapons().FirstOrDefault(w => WeaponKeyResolver.KeyOf(w) == WeaponIds.DogumPencesi);
        if (starter != null) targets.Add(starter);
        if (dogum != null && dogum != starter) targets.Add(dogum);
        foreach (WeaponSO w in targets)
        {
            string key = WeaponKeyResolver.KeyOf(w);
            int attempts = 0, successes = 0, failures = 0, downgrades = 0, awakenTries = 0, goldSpent = 0, firstPlus8 = -1, lvlMax = 0;
            var spent = new Dictionary<string, int>(StringComparer.Ordinal);
            var levelAt = new List<string>();
            WeaponRarity startRarity = WeaponProgressionService.GetWeaponRarity(w);
            int startLevel = data.GetWeaponLevel(key);
            for (int n = 0; n < 250; n++)
            {
                WeaponUpgradeAttempt a = WeaponProgressionService.BuildAttempt(w, 0);
                if (a.action == WeaponNextAction.Maxed) break;
                if (a.action == WeaponNextAction.Awaken && !a.hasAnvilKey) InventoryService.AddPersistent(ItemIds.OrsParcasi, 1, false);
                a = WeaponProgressionService.BuildAttempt(w, 0);
                // Olcum izole kayitta: eksik altin ve malzeme kadar kaynak verilir; harcanan toplam kaydedilir (bu "kaynak edinme" olcumu degildir).
                if (a.missingGold > 0) ProgressionResourceWalletService.AddPersistentResource(ProgressionResourceType.Gold, a.missingGold, false);
                foreach (ItemCostLine m in a.missingItems) InventoryService.AddPersistent(m.itemId, m.count, false);
                a = WeaponProgressionService.BuildAttempt(w, 0);
                if (!a.CanAttempt) { levelAt.Add("durdu:" + a.blockedReason); break; }
                goldSpent += a.cost.gold;
                foreach (ItemCostLine l in a.cost.items) { spent.TryGetValue(l.itemId, out int c); spent[l.itemId] = c + l.count; }
                WeaponUpgradeResult r = a.action == WeaponNextAction.Awaken ? WeaponProgressionService.TryAwaken(w, 0) : WeaponProgressionService.TryUpgrade(w, 0);
                if (r == null || !r.executed) { levelAt.Add("islem reddedildi: " + (r != null ? r.message : "null")); break; }
                attempts++;
                if (a.action == WeaponNextAction.Awaken) awakenTries++;
                if (r.succeeded) successes++; else failures++;
                if (r.levelDowngraded) downgrades++;
                lvlMax = Math.Max(lvlMax, r.resultingLevel);
                if (firstPlus8 < 0 && r.resultingLevel >= 8) firstPlus8 = attempts;
                levelAt.Add((a.action == WeaponNextAction.Awaken ? "U" : "L") + (r.succeeded ? "+" : "-") + r.resultingLevel + "/" + r.resultingRarity);
            }
            rows.Add(new Dictionary<string, object>
            {
                ["etiket"] = "KURAL OLCUMU (izole kayit, gercek zar); kaynak edinme/insan degil",
                ["silah"] = key,
                ["turMalzemesi"] = ItemIds.TypeMaterialFor(WeaponArchetypeDefaults.ResolveWeaponType(w)),
                ["baslangic"] = "L" + startLevel + " " + startRarity,
                ["deneme"] = attempts,
                ["basari"] = successes,
                ["basarisiz"] = failures,
                ["seviyeDusen"] = downgrades,
                ["uyandirmaDenemesi"] = awakenTries,
                ["ilkPlus8Deneme"] = firstPlus8,
                ["enYuksekSeviye"] = lvlMax,
                ["son"] = "L" + data.GetWeaponLevel(key) + " " + WeaponProgressionService.GetWeaponRarity(w),
                ["harcananAltin"] = goldSpent,
                ["harcananMalzeme"] = string.Join("+", spent.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + "x" + k.Value)),
                ["adimlar"] = string.Join(" ", levelAt),
            });
            Check("mke:silahEgrisi:" + key, attempts > 0, "deneme " + attempts + ", ilk +8 denemesi " + firstPlus8 + ", son L" + data.GetWeaponLevel(key));
        }
        Check("mke:silahEgrisiHedefler", targets.Count >= 1, string.Join(",", targets.Select(WeaponKeyResolver.KeyOf)));
    }
}
