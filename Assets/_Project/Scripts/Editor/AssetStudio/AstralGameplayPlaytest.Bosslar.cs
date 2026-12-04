using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Hat 3F (-tbBosslar; Docs/design/yazi-masasi-2.md bolum 4): boss senaryolari izole Unity'de.
/// Asama 1 altyapi: dovus ortasinda arena degisimi (ayni oda nesnesi, yeni carpisma/kapilar, aktorler yeni noktalarda),
/// saniye ani (zaman durur ve geri gelir; cumle; geri cagirim), Pencere sonucunun ikinci secimle ayni yere yazilmasi.
/// Olay anindaki durum olay dinleyicisinde kaydedilir (Parry 2D dersi); bir kare sonra canli nesneden okunmaz.
/// Goruntuler Docs/AssetStudio/onizleme/unity/bosslar altina yazilir (kos.py ciktisi work/hat3f'e kopyalar).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private const string BossShots = "Docs/AssetStudio/onizleme/unity/bosslar";

    private static void BossShot(string name)
    {
        AssetStudioCapture.CaptureInfo i = AssetStudioCapture.CaptureCamera(IsoStage.ActiveCamera, 1600, 900, BossShots + "/" + name + ".png", 0);
        Check("goruntu:" + name, i.ok, i.error);
    }

    private static EnemyBoss LivingBoss() => Living().OfType<EnemyBoss>().FirstOrDefault();

    /// <summary>Beklenmeyen duraklatma: kontrol olarak yazilir, sahipleri birakilir (sonraki boss'lar yine sinanir); kosu sayaci sifirlanir.</summary>
    private static void NoPause(string where)
    {
        // Test odalari kosu sirasindan acilmaz: sayac kosunun son odasina varirsa oda temizligi kosuyu bitirir (GameOver).
        if (RunManager.Instance != null) RunManager.Instance.roomsCleared = 0;
        string clock = Clock();
        bool paused = GamePause.IsPaused || Time.timeScale == 0f;
        Check("duraklatmaYok:" + where, !paused, clock + ", modal " + ModalUIManager.HasOpenModal);
        if (!paused) return;
        var list = typeof(GamePause).GetField("holders", Hidden)?.GetValue(null) as System.Collections.IList;
        if (list != null) foreach (Object o in list.Cast<Object>().ToList()) GamePause.Release(o);
        if (Time.timeScale == 0f) Time.timeScale = 1f;
    }

    /// <summary>Boss odasinda boss ikinci dalgadadir: once gelen yardimcilar temizlenir, boss beklenir (en cok 30 sn).</summary>
    private static IEnumerator ReachBoss()
    {
        double until = EditorApplication.timeSinceStartup + 30.0;
        while (LivingBoss() == null && EditorApplication.timeSinceStartup < until)
        {
            foreach (EnemyBase e in Living()) if (!(e is EnemyBoss)) e.TakeDamage(100000f);
            yield return Seconds(0.2);
        }
        if (LivingBoss() != null) yield return Seconds(1.0);
    }

    private static IEnumerator BosslarScenario()
    {
        report["schema"] = "tb.bosslar/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        var rows = new List<object>();
        report["olcumler"] = rows;

        // Astral odalar Hub seciminden gelir (odalar senaryosuyla ayni giris).
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null, 15);
        yield return Seconds(1.0);
        yield return F8();
        Object.FindAnyObjectByType<HubManager>().StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null, 20);
        keepAlive = true;
        yield return Seconds(1.5);
        yield return ClearRoom("ilkOda");

        yield return BossAltyapi(rows);
        NoPause("altyapiSonrasi");
        yield return BossBekci(rows);
        NoPause("bekciSonrasi");

        Check("senaryoBitti", true);
    }

    // ───────────────────────── Asama 1: altyapi ─────────────────────────

    private static IEnumerator BossAltyapi(List<object> rows)
    {
        yield return StartRoom("Route/Room_Boss_Heroine.asset", null);
        yield return ReachBoss();
        AstralRoom room = AstralRoom.Current;
        EnemyBoss boss = LivingBoss();
        Check("altyapi:bossOdasi", room != null && boss != null, room != null ? room.ArenaScene : "oda yok");
        if (room == null || boss == null) yield break;
        string first = room.ArenaScene;
        int blockersBefore = room.GetComponentsInChildren<Collider2D>().Length;
        BossShot("altyapi_01_ilk_arena");

        // Arena degisimi: ayni oda nesnesi ve RoomLayout, yeni arena verisi; eski parcalar kalkar.
        int shiftEvents = 0;
        string shiftedTo = null;
        Action<AstralRoom> onShift = r => { shiftEvents++; shiftedTo = r.ArenaScene; };
        AstralRoom.OnArenaShifted += onShift;
        RoomLayout layoutBefore = room.GetComponent<RoomLayout>();
        string target = first == "boss_taht_salonu" ? "boss_saray_avlusu" : "boss_taht_salonu";
        bool shifted = BossArena.Shift(target, boss.transform, Player().transform);
        AstralRoom.OnArenaShifted -= onShift;
        Vector2 bossAt = boss.transform.position, playerAt = Player().transform.position;
        Vector2 wantBoss = room.Arena != null ? room.Arena.bossSpawn : Vector2.zero;
        Vector2 wantStart = room.GetComponent<RoomLayout>().playerStartPoint != null ? (Vector2)room.GetComponent<RoomLayout>().playerStartPoint.position : Vector2.zero;
        yield return null;
        yield return null;
        bool sameRoom = AstralRoom.Current == room && room.GetComponent<RoomLayout>() == layoutBefore;
        Check("altyapi:arenaDegisti", shifted && room.ArenaScene == target && shiftEvents == 1 && shiftedTo == target,
            first + " -> " + room.ArenaScene + ", olay " + shiftEvents);
        Check("altyapi:ayniOdaNesnesi", sameRoom && room.ShiftCount == 1);
        int oldLeft = room.GetComponentsInChildren<Transform>(true).Count(t => t.name == "AstralRoomExtras");
        Check("altyapi:eskiGiydirmeKalkti", oldLeft == 1, oldLeft);
        Check("altyapi:yeniKapilar", room.Doors != null && room.Doors.Length == (room.Arena.doors != null ? room.Arena.doors.Length : 0)
            && room.Doors.All(d => d != null) && layoutBefore.rewardDoors == room.Doors, room.Doors != null ? room.Doors.Length : -1);
        Check("altyapi:bossYeniNoktada", Vector2.Distance(bossAt, wantBoss) < 0.05f, bossAt + " / " + wantBoss);
        Check("altyapi:oyuncuYeniNoktada", Vector2.Distance(playerAt, wantStart) < 0.05f, playerAt + " / " + wantStart);
        Check("altyapi:odaSuruyor", RoomManager.Instance.isRoomActive && boss != null && boss.IsAlive);
        int blockersAfter = room.GetComponentsInChildren<Collider2D>().Length;
        rows.Add(new Dictionary<string, object> { ["olcu"] = "arenaDegisimi", ["once"] = first, ["sonra"] = room.ArenaScene,
            ["carpismaOnce"] = blockersBefore, ["carpismaSonra"] = blockersAfter });
        yield return Seconds(0.6);
        BossShot("altyapi_02_degisen_arena");

        // Saniye ani: zaman durur, geri gelir; cumle; geri cagirim bir kez.
        int doneCalls = 0;
        float scaleDuring = -1f;
        bool activeDuring = false;
        int countBefore = SecondMoment.PlayCount;
        SecondMoment.Play("Seni kimsenin silahi olma diye kacirdim.", 1.0f, SecondMoment.Mode.StopTime, () => doneCalls++);
        yield return null;
        yield return null;
        scaleDuring = Time.timeScale;
        activeDuring = SecondMoment.Active;
        BossShot("altyapi_03_saniye_ani");
        yield return Until(() => !SecondMoment.Active, 4);
        yield return null;
        Check("altyapi:saniyeAniZamaniDurdurur", Mathf.Approximately(scaleDuring, 0f) && activeDuring, scaleDuring);
        Check("altyapi:saniyeAniBiter", !SecondMoment.Active && Mathf.Approximately(Time.timeScale, 1f) && doneCalls == 1,
            "timeScale " + Time.timeScale + ", cagri " + doneCalls);
        Check("altyapi:saniyeAniCumlesi", SecondMoment.PlayCount == countBefore + 1 && SecondMoment.LastLine.StartsWith("Seni kimsenin"));
        // Alan kipi zamani durdurmaz (Bekci: oyuncu hareket eder).
        SecondMoment.Play("tik", 0.5f, SecondMoment.Mode.Field);
        yield return null;
        Check("altyapi:alanKipiZamaniDurdurmaz", Mathf.Approximately(Time.timeScale, 1f) && SecondMoment.Active);
        yield return Until(() => !SecondMoment.Active, 3);

        // Pencere sonucu ikinci secimle ayni yere yazilir (menusuz oldur), obur ebeveyn dali degistirmez.
        RunManager run = RunManager.Instance;
        RouteSecondChoice choiceBefore = run.routeSecondChoice;
        int roomsBefore = run.TotalRoomCount;
        RouteFlow.ApplyParentWindow(false, ParentWindowOutcome.Taken);
        Check("altyapi:oburEbeveynDaliDegistirmez", run.routeSecondChoice == choiceBefore && run.TotalRoomCount == roomsBefore
            && run.parentRecord.otherParent == ParentWindowOutcome.Taken);
        RouteFlow.ApplyParentWindow(true, ParentWindowOutcome.Given);
        Check("altyapi:gecenPencereSecimiPaneleBirakir", run.routeSecondChoice == choiceBefore && run.parentRecord.firstParent == ParentWindowOutcome.Given);
        RouteFlow.ApplyParentWindow(true, ParentWindowOutcome.Taken);
        RouteDefinition route = RouteFlow.CurrentRoute;
        int expectAdded = route == null ? 0 : (route.otherParentBossRoom != null ? 1 : 0) + (route.finalBossRoom != null ? 1 : 0);
        Check("altyapi:pencereMenusuzOldur", choiceBefore == RouteSecondChoice.None && run.routeSecondChoice == RouteSecondChoice.KillOther
            && run.TotalRoomCount == roomsBefore + expectAdded && run.parentRecord.firstParent == ParentWindowOutcome.Taken,
            run.routeSecondChoice + ", oda +" + (run.TotalRoomCount - roomsBefore) + " (beklenen +" + expectAdded + ")");
        run.routeSecondChoice = choiceBefore; // sonraki bolumler temiz baslasin
        run.parentRecord.Clear();

        yield return ClearRoom("altyapi");
    }
    // ───────────────────────── Asama 2: Saniye Bekcisi ─────────────────────────

    private static IEnumerator BossBekci(List<object> rows)
    {
        yield return StartRoom("Room_Boss_Ilk.asset", null);
        yield return ReachBoss();
        EnemyBoss boss = LivingBoss();
        SecondKeeperScript k = boss != null ? boss.Script as SecondKeeperScript : null;
        Check("bekci:senaryoBagli", k != null && boss.Profile != null && boss.Profile.displayName == "Saniye Bekçisi",
            boss == null ? "boss yok" : boss.Profile != null ? boss.Profile.displayName : "profil yok");
        if (k == null) yield break;
        Check("bekci:yoldasiHedefAlmaz", !k.TargetsCompanions);
        BossShot("bekci_01_metronom");

        // Faz 1: bas hamlelerin darbesi tike oturur (olcum olay aninda, senaryonun kendi kaydinda).
        int ticks0 = k.Ticks;
        float t0 = Time.time;
        yield return Until(() => k.LeadStrikes.Count(x => x.phase == 0) >= 5, 30);
        float span = Time.time - t0;
        var p1 = k.LeadStrikes.Where(x => x.phase == 0).ToList();
        int onBeat = p1.Count(x => Mathf.Abs(x.offset) <= 0.1f);
        Check("bekci:metronomTikAtar", k.Ticks - ticks0 >= Mathf.FloorToInt(span / ClockRhythm.MetronomePeriod) - 1, (k.Ticks - ticks0) + " tik / " + span.ToString("F1") + " sn");
        Check("bekci:darbeTikeOturur", p1.Count >= 3 && onBeat >= Mathf.CeilToInt(p1.Count * 0.8f),
            onBeat + "/" + p1.Count + " [" + string.Join(" ", p1.Select(x => x.move + ":" + x.offset.ToString("F2"))) + "]");
        rows.Add(new Dictionary<string, object> { ["olcu"] = "bekciFaz1", ["darbe"] = p1.Count, ["tikte"] = onBeat,
            ["sapma"] = p1.Select(x => Math.Round(x.offset, 3)).ToList() });

        // Faz gecisi: %60'in altina indir; donan alan.
        bool frozenSeen = false, resumedSeen = false;
        float scaleAtFreeze = -1f;
        int boltsAtFreeze = 0, gapAfter = -1;
        var radiiAtFreeze = new List<float>();
        Vector2 center = Vector2.zero;
        k.OnFieldFrozen = s =>
        {
            frozenSeen = true;
            scaleAtFreeze = Time.timeScale;
            center = s.transform.position;
            boltsAtFreeze = boss.LiveBolts.Count;
            foreach (BossProjectile b in boss.LiveBolts) if (b != null) radiiAtFreeze.Add(Vector2.Distance(b.transform.position, center));
        };
        k.OnFieldResumed = s => resumedSeen = true;
        boss.TakeDamage(Mathf.Max(1f, boss.BossHealth - boss.BossMaxHealth * 0.55f));
        yield return Until(() => boss.PhaseIndex >= 1, 10);
        Check("bekci:faz2Gecti", boss.PhaseIndex == 1, boss.PhaseIndex + " / can " + boss.BossHealth01.ToString("F2"));
        yield return Until(() => frozenSeen, 6);
        yield return Seconds(0.35);
        bool stillFrozen = k.FieldFrozen;
        int moved = k.FieldFrozenMoved;
        Vector2 playerAt = Player().transform.position;
        BossShot("bekci_02_donan_alan");
        Check("bekci:donanAlanBosluklu", frozenSeen && k.FieldBolts > 0 && k.FieldGaps != null && k.FieldGaps.Length == FrozenFieldRules.Gaps
            && k.FieldBolts == (FrozenFieldRules.Hours - FrozenFieldRules.Gaps) * 3, "mermi " + k.FieldBolts + ", bosluk " + (k.FieldGaps != null ? string.Join(",", k.FieldGaps) : "-"));
        Check("bekci:zamanAkarMermiDurur", Mathf.Approximately(scaleAtFreeze, 1f) && stillFrozen && moved == 0, "timeScale " + scaleAtFreeze + ", kayan " + moved);
        float rMin = radiiAtFreeze.Count > 0 ? radiiAtFreeze.Min() : 0f, rMax = radiiAtFreeze.Count > 0 ? radiiAtFreeze.Max() : 0f;
        Check("bekci:halkaOyuncununIcinde", radiiAtFreeze.Count > 0 && rMax < Vector2.Distance(playerAt, center) - 0.5f,
            "halka " + rMin.ToString("F2") + "-" + rMax.ToString("F2") + ", oyuncu " + Vector2.Distance(playerAt, center).ToString("F2"));

        // Yarim tur bitince oyuncu dondurulmus boslugun yerine gider (yetisilebilir: en cok bir saat).
        yield return Until(() => resumedSeen, 4);
        Check("bekci:yarimTurDondu", resumedSeen && Mathf.Abs(k.FieldTurnedDegrees - FrozenFieldRules.TurnDegrees) < 1f, k.FieldTurnedDegrees.ToString("F1"));
        Check("bekci:boslukYetisilebilir", FrozenFieldRules.HoursToSafety(k.FieldPlayerHour, k.FieldGaps) <= 1,
            "oyuncu saati " + k.FieldPlayerHour);
        int safeHour = -1, best = 99;
        foreach (int g in k.FieldGaps)
        {
            int t = FrozenFieldRules.Turned(g);
            int d = Mathf.Min((t - k.FieldPlayerHour + 12) % 12, (k.FieldPlayerHour - t + 12) % 12);
            if (d < best) { best = d; safeHour = t; }
        }
        gapAfter = safeHour;
        float pr = Vector2.Distance(playerAt, center);
        float ang = FrozenFieldRules.HourAngle(safeHour) * Mathf.Deg2Rad;
        Vector2 safe = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * pr;
        Rigidbody2D prb = Player().GetComponent<Rigidbody2D>();
        float minDist = 99f;
        double until = EditorApplication.timeSinceStartup + 1.6;
        while (EditorApplication.timeSinceStartup < until)
        {
            if (prb != null) prb.position = safe;
            Player().transform.position = safe;
            foreach (BossProjectile b in boss.LiveBolts)
                if (b != null && !b.IsDeflected) minDist = Mathf.Min(minDist, Vector2.Distance(b.transform.position, safe));
            yield return null;
        }
        Check("bekci:boslukGuvenli", minDist > 0.45f, "en yakin mermi " + minDist.ToString("F2") + " (saat " + safeHour + ")");
        rows.Add(new Dictionary<string, object> { ["olcu"] = "donanAlan", ["mermi"] = k.FieldBolts, ["bosluk"] = k.FieldGaps,
            ["oyuncuSaati"] = k.FieldPlayerHour, ["guvenliSaat"] = gapAfter, ["halka"] = rMax, ["enYakin"] = minDist });

        // Faz 2: catlak ritim, gecikmeli vurus atlanan vurusa.
        NoPause("bekciFaz2Oncesi");
        int p2Before = k.LeadStrikes.Count(x => x.phase == 1);
        yield return Until(() => k.LeadStrikes.Count(x => x.phase == 1) >= p2Before + 4, 30);
        var p2 = k.LeadStrikes.Where(x => x.phase == 1).ToList();
        var delayed = p2.Where(x => x.move.EndsWith("delayed")).ToList();
        int okP2 = p2.Count(x => x.move.EndsWith("delayed") ? x.beatKind == 0 || Mathf.Abs(x.offset) <= 0.1f : Mathf.Abs(x.offset) <= 0.1f);
        Check("bekci:catlakRitim", Mathf.Approximately(k.Rhythm.Period, ClockRhythm.CrackedPeriod) && p2.Count >= 3 && okP2 >= Mathf.CeilToInt(p2.Count * 0.75f),
            Clock() + "; " + okP2 + "/" + p2.Count + " [" + string.Join(" ", p2.Select(x => x.move + ":" + x.offset.ToString("F2") + "/" + x.beatKind)) + "]");
        BossShot("bekci_03_catlak_saat");
        rows.Add(new Dictionary<string, object> { ["olcu"] = "bekciFaz2", ["darbe"] = p2.Count, ["uygun"] = okP2, ["gecikmeli"] = delayed.Count });
        k.OnFieldFrozen = null;
        k.OnFieldResumed = null;
        yield return ClearRoom("bekci");
    }
}
