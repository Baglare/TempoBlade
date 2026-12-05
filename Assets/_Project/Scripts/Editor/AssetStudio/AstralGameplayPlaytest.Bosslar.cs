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

    private static string BossDiag()
    {
        RoomManager r = RoomManager.Instance;
        return "boss yok; oda " + (r != null && r.currentRoomData != null ? r.currentRoomData.name : "-") + ", aktif " + (r != null && r.isRoomActive)
            + ", canli " + Living().Count + " [" + string.Join(",", Living().Select(e => e.name).Take(6)) + "], " + Clock();
    }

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
        yield return BossRota(rows);
        NoPause("rotaSonrasi");
        yield return BossEbeveyn(rows);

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

        KillScriptedBosses();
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
        // Oyuncu donan alanin kiyisinda (uzakta) kaldi: Bekci'nin menziline geri alinir, yoksa yalniz uzak hamle secilir.
        double p2Until = EditorApplication.timeSinceStartup + 30.0;
        while (k.LeadStrikes.Count(x => x.phase == 1) < p2Before + 4 && EditorApplication.timeSinceStartup < p2Until)
        {
            if (Vector2.Distance(Player().transform.position, boss.transform.position) > 5f)
                PlacePlayer((Vector2)boss.transform.position + Vector2.down * 3f);
            yield return Seconds(0.5);
        }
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

    // ───────────────────────── Asama 3: ebeveynler ─────────────────────────

    /// <summary>Senaryolu boss olagan hasarla olmeyebilir (can kilidi, faz esikleri): oda temizligi oncesi senaryodan oldurulur.</summary>
    private static void KillScriptedBosses()
    {
        foreach (EnemyBoss b in Living().OfType<EnemyBoss>().ToList())
            if (b.Script != null && !b.IsDead) b.KillByScript();
    }

    private static EnemyDamagePayload BossHit(float damage, bool heavy) => new EnemyDamagePayload
    {
        healthDamage = damage,
        stabilityDamage = heavy ? 100000f : 0f,
        hasExplicitStabilityDamage = true,
        hitDirection = Vector2.right,
        instigator = Player() != null ? Player().gameObject : null,
    };

    /// <summary>Can esigin altina iner (gard/gecis arasi hasari yutabilir: birkac deneme), faz beklenir.</summary>
    private static IEnumerator DropToPhase(EnemyBoss boss, float health01, int phase)
    {
        double until = EditorApplication.timeSinceStartup + 12.0;
        while (boss != null && !boss.IsDead && boss.PhaseIndex < phase && EditorApplication.timeSinceStartup < until)
        {
            float want = boss.BossMaxHealth * health01;
            if (boss.BossHealth > want) boss.TakeDamage(boss.BossHealth - want);
            yield return Seconds(0.3);
        }
    }

    private static void SetPlayerInvulnerable(bool on)
    {
        PlayerController pc = Player() != null ? Player().GetComponent<PlayerController>() : null;
        if (pc != null) pc.IsInvulnerable = on;
    }

    private static bool OnScreen(Vector2 p)
    {
        Camera cam = IsoStage.ActiveCamera;
        if (cam == null) return false;
        Vector3 v = cam.WorldToViewportPoint(new Vector3(p.x, p.y, Iso3DSettings.DepthForY(p.y))); // 2D katman zemine izdusurulur
        return v.z > 0f && v.x >= 0.02f && v.x <= 0.98f && v.y >= 0.02f && v.y <= 0.98f;
    }

    private static IEnumerator BossEbeveyn(List<object> rows)
    {
        RunManager run = RunManager.Instance;
        TempoBladeForm formBefore = HeroFormState.Current;
        RouteSecondChoice choiceBefore = run.routeSecondChoice;
        run.parentRecord.Clear();
        run.routeSecondChoice = RouteSecondChoice.None;
        SaveData save = SaveManager.Instance.data;

        // ── Heroine (ilk ebeveyn; rota formu yok: ikinci secim paneli gelmez) ──
        HeroFormState.SetForm(TempoBladeForm.None, false);
        yield return StartRoom("Route/Room_Boss_Heroine.asset", null);
        yield return ReachBoss();
        EnemyBoss boss = LivingBoss();
        HeroineScript h = boss != null ? boss.Script as HeroineScript : null;
        Check("heroine:senaryoBagli", h != null && h.FirstParent && boss.Profile.HasV3Phases && boss.Profile.v3Phases.Count == 3,
            boss == null ? "boss yok" : boss.Profile.displayName);
        if (h == null) yield break;
        string arena0 = BossArena.CurrentScene;
        float fightStart = Time.time;
        BossShot("heroine_01_saray_avlusu");

        yield return DropToPhase(boss, 0.6f, 1);
        yield return Seconds(0.8);
        Rect corridor = h.Corridor;
        Check("heroine:faz2KacisKoridoru", boss.PhaseIndex == 1 && BossArena.CurrentScene == "boss_taht_salonu" && corridor.width > 5f && corridor.width < 6f
            && corridor.Contains((Vector2)Player().transform.position) && corridor.Contains((Vector2)boss.transform.position),
            arena0 + " -> " + BossArena.CurrentScene + ", koridor " + corridor);
        BossShot("heroine_02_kacis_koridoru");

        // Geri cekilme: oyuncu yaklasinca koridorun ekseninde uzaklasir.
        int retreats0 = h.Retreats;
        float gapBefore = -1f, gapAfter = -1f;
        double until = EditorApplication.timeSinceStartup + 10.0;
        while (h.Retreats == retreats0 && EditorApplication.timeSinceStartup < until)
        {
            Vector2 b = boss.transform.position;
            Vector2 at = new Vector2(corridor.center.x, Mathf.Clamp(b.y - 2f, corridor.yMin + 0.8f, corridor.yMax - 0.8f));
            PlacePlayer(at);
            gapBefore = Vector2.Distance(at, b);
            yield return null;
        }
        if (h.Retreats > retreats0)
        {
            yield return Seconds(0.6);
            gapAfter = Vector2.Distance(Player().transform.position, boss.transform.position);
        }
        Check("heroine:geriCekilir", h.Retreats > retreats0 && gapAfter > gapBefore + 0.8f, gapBefore.ToString("F2") + " -> " + gapAfter.ToString("F2"));

        // Bohca: kacarken (gozlem/konumlanma) gelen vurus seker; donup vururken acik.
        float deflectLoss = -1f, openLoss = -1f;
        until = EditorApplication.timeSinceStartup + 12.0;
        while ((deflectLoss < 0f || openLoss < 0f) && EditorApplication.timeSinceStartup < until)
        {
            EnemyBrainState st = boss.BrainStateNow;
            bool carrying = st == EnemyBrainState.Observe || st == EnemyBrainState.Position;
            if (!boss.IsInScriptedPause && carrying && deflectLoss < 0f)
            {
                float before = boss.BossHealth;
                int d0 = h.BundleDeflects;
                boss.TakeDamage(BossHit(4f, false));
                if (h.BundleDeflects > d0) deflectLoss = before - boss.BossHealth;
            }
            else if (!boss.IsInScriptedPause && (st == EnemyBrainState.Prepare || st == EnemyBrainState.Commit || st == EnemyBrainState.Recover) && openLoss < 0f)
            {
                float before = boss.BossHealth;
                boss.TakeDamage(BossHit(4f, false));
                openLoss = before - boss.BossHealth;
            }
            // Oyuncu Heroine'e yakin kalir (hamle baslatsin).
            Vector2 b = boss.transform.position;
            PlacePlayer(new Vector2(b.x, Mathf.Clamp(b.y - 1.6f, corridor.yMin + 0.8f, corridor.yMax - 0.8f)));
            yield return Seconds(0.1);
        }
        Check("heroine:bohcaSeker", Mathf.Approximately(deflectLoss, 0f) && h.BundleDeflects > 0, "kayip " + deflectLoss + ", sekme " + h.BundleDeflects);
        Check("heroine:donupVururkenAcik", openLoss > 0f, "kayip " + openLoss);

        // Faz 3: saniye ani, Dokuz Ay.
        float momentScale = -1f;
        string momentLine = null;
        bool chainStarted = false, windowOpened = false;
        float healthAtChain = -1f, healthAtWindow = -1f;
        h.OnChainStarted = s => { chainStarted = true; healthAtChain = boss.BossHealth; };
        h.OnWindowOpened = s => { windowOpened = true; healthAtWindow = boss.BossHealth; };
        SetPlayerInvulnerable(true);
        yield return DropToPhase(boss, 0.3f, 2);
        yield return Until(() => SecondMoment.Active, 4);
        yield return null;
        momentScale = Time.timeScale;
        momentLine = h.LastMomentLine;
        BossShot("heroine_03_saniye_ani");
        yield return Until(() => chainStarted, 12);
        Check("heroine:saniyeAni", Mathf.Approximately(momentScale, 0f) && momentLine != null && momentLine.StartsWith("Seni kimsenin silahı olma diye kaçırdım."),
            momentScale + " / " + momentLine);
        Check("heroine:dogumOdasi", boss.PhaseIndex == 2 && BossArena.CurrentScene == "boss_durmus_zaman" && h.Anchors.Count == 5, BossArena.CurrentScene + ", capa " + h.Anchors.Count);

        // Zincir: 2. ayda vurulmus sayilir (ay tekrarlanir); gerisi temiz. Capalar ekranda mi (kamera kurali)?
        var anchorsSeen = new HashSet<HeroineAnchor>();
        int offScreen = 0, screenSamples = 0;
        bool injected = false, lightHitDuringChain = false;
        float lightLoss = -1f;
        until = EditorApplication.timeSinceStartup + 90.0;
        while (!windowOpened && EditorApplication.timeSinceStartup < until)
        {
            anchorsSeen.Add(h.CurrentAnchor);
            foreach (Vector2 a in h.Anchors.Values) { screenSamples++; if (!OnScreen(a)) offScreen++; }
            if (!injected && h.Months.Month == 2 && boss.BrainStateNow == EnemyBrainState.Commit)
            {
                Player().currentHealth = Mathf.Max(1f, Player().currentHealth - 1f);
                injected = true;
            }
            if (!lightHitDuringChain && h.Months.Month == 3)
            {
                float before = boss.BossHealth;
                boss.TakeDamage(BossHit(40f, false));
                boss.TakeDamage(BossHit(40f, true));
                lightLoss = before - boss.BossHealth;
                lightHitDuringChain = true;
            }
            if (h.Months.Month == 5 && h.FormsStruck > 0 && Time.frameCount % 240 == 0) BossShot("heroine_04_dokuz_ay");
            yield return null;
        }
        float chainSeconds = windowOpened ? h.WindowOpenedAt - h.ChainStartedAt : -1f;
        Check("heroine:dokuzAyAciklik", windowOpened && h.Months.AtWindow && h.Months.Month == 9, "ay " + h.Months.Month + ", " + chainSeconds.ToString("F1") + " sn");
        Check("heroine:sekizFormVurdu", h.FormsStruck >= 11 + 1 && h.EchoStrikes >= 1, "vurus " + h.FormsStruck + ", yanki " + h.EchoStrikes);
        Check("heroine:ayTekrarlandi", injected && h.Months.TotalRepeats >= 1 && h.SaidLines.Any(l => l.StartsWith("İkinci ay... ikinci ay")),
            "tekrar " + h.Months.TotalRepeats + " [" + string.Join(" | ", h.SaidLines.Take(4)) + "]");
        Check("heroine:capalarArasi", anchorsSeen.Count >= 4, string.Join(",", anchorsSeen));
        Check("heroine:formlardaCanKilitli", lightHitDuringChain && Mathf.Approximately(lightLoss, 0f) && Mathf.Abs(healthAtWindow - healthAtChain) < 0.01f,
            "kayip " + lightLoss + ", can " + healthAtChain + " -> " + healthAtWindow);
        Check("heroine:capalarEkranda", screenSamples > 0 && offScreen == 0, offScreen + "/" + screenSamples + " ekran disi");
        BossShot("heroine_05_pencere");

        // Pencere: hafif vurus can dusurmez; gecerse Given (cumle tamamlanir, verilen kilic, secim panele kalir).
        float wBefore = boss.BossHealth;
        boss.TakeDamage(BossHit(40f, false));
        float wLight = wBefore - boss.BossHealth;
        yield return Until(() => h.Window.Outcome != ParentWindowOutcome.None, 6);
        float windowSeconds = Time.time - h.WindowOpenedAt;
        Check("heroine:pencereHafifVurusaKapali", Mathf.Approximately(wLight, 0f), wLight);
        Check("heroine:pencereGecti", h.Window.Outcome == ParentWindowOutcome.Given && run.parentRecord.firstParent == ParentWindowOutcome.Given
            && run.routeSecondChoice == RouteSecondChoice.None && boss.LastSaidLine == HeroineFormChain.WindowLineGiven,
            h.Window.Outcome + " / " + windowSeconds.ToString("F2") + " sn / " + boss.LastSaidLine);
        Check("heroine:verilenKilic", h.LastWeaponGranted == "Annenin Kilici (Verilen)" && save.unlockedWeapons.Contains("Annenin Kilici (Verilen)"), h.LastWeaponGranted);
        yield return Until(() => boss == null || boss.IsDead, 5);
        Check("heroine:cekilir", boss == null || boss.IsDead);
        rows.Add(new Dictionary<string, object> { ["olcu"] = "heroine", ["zincirSn"] = Math.Round(chainSeconds, 2), ["tekrar"] = h.Months.TotalRepeats,
            ["vurus"] = h.FormsStruck, ["yanki"] = h.EchoStrikes, ["capa"] = anchorsSeen.Count, ["ekranDisi"] = offScreen, ["pencereSn"] = Math.Round(windowSeconds, 2),
            ["dovusSn"] = Math.Round(Time.time - fightStart, 1), ["cumleler"] = h.SaidLines });
        SetPlayerInvulnerable(false);
        h.OnChainStarted = h.OnWindowOpened = null;
        yield return ClearRoom("heroine");
        run.parentRecord.Clear();
        run.routeSecondChoice = RouteSecondChoice.None;

        // ── Demon King (ilk ebeveyn; rota formu yok) ──
        yield return StartRoom("Route/Room_Boss_DemonKing.asset", null);
        yield return ReachBoss();
        boss = LivingBoss();
        DemonKingScript d = boss != null ? boss.Script as DemonKingScript : null;
        Check("dk:senaryoBagli", d != null && d.FirstParent, boss == null ? BossDiag() : boss.Profile.displayName);
        if (d == null) yield break;
        fightStart = Time.time;
        yield return DropToPhase(boss, 0.6f, 1);
        yield return Seconds(0.8);
        Check("dk:faz2DonmusHalk", boss.PhaseIndex == 1 && BossArena.CurrentScene == "boss_saray_avlusu" && d.People.Count == 6, BossArena.CurrentScene + ", halk " + d.People.Count);
        BossShot("dk_01_donmus_halk");

        // Saklanis: oyuncu bir heykelin arkasinda; DK vurmaz, dolanir. Her saklanis sayilir.
        int held0 = d.HeldForPeople;
        int hiddenFrames = 0, frames = 0;
        until = EditorApplication.timeSinceStartup + 4.0;
        while (EditorApplication.timeSinceStartup < until)
        {
            Vector2 b = boss.transform.position;
            Vector2 s = d.People.OrderBy(p => Vector2.Distance(p, b)).First();
            Vector2 behind = s + (s - b).normalized * 1.0f;
            PlacePlayer(behind);
            frames++;
            if (FrozenPeopleRules.Hidden(b, behind, d.People)) hiddenFrames++;
            yield return null;
        }
        PlacePlayer(boss.transform.position + new Vector3(0f, -2.5f, 0f));
        Check("dk:halkinArkasindaVurmaz", d.HeldForPeople > held0 && hiddenFrames > frames / 2, "tutulan " + (d.HeldForPeople - held0) + ", saklı kare " + hiddenFrames + "/" + frames);
        Check("dk:saklanisSayilir", d.Hides.Count >= 1, d.Hides.Count);
        BossShot("dk_02_saklanis");

        // Faz 3: saniye ani (saklanildi: "Onlari kalkan yaptin."), Bes Yuk.
        chainStarted = windowOpened = false;
        d.OnChainStarted = s2 => chainStarted = true;
        d.OnWindowOpened = s2 => { windowOpened = true; healthAtWindow = boss.BossHealth; };
        SetPlayerInvulnerable(true);
        yield return DropToPhase(boss, 0.3f, 2);
        yield return Until(() => SecondMoment.Active, 4);
        yield return null;
        momentLine = d.LastMomentLine;
        BossShot("dk_03_saniye_ani");
        yield return Until(() => chainStarted, 12);
        Check("dk:saniyeAniSayacaGore", momentLine != null && momentLine.StartsWith(FrozenPeopleRules.LineShielded) && momentLine.Contains("Halkım için.")
            && run.parentRecord.hidBehindPeople == d.Hides.Count, momentLine + " / " + run.parentRecord.hidBehindPeople);
        Rect floor0 = d.Floor;
        bool pushedTried = false;
        int pushed0 = d.PlayerPushedOut;
        until = EditorApplication.timeSinceStartup + 60.0;
        while (!windowOpened && EditorApplication.timeSinceStartup < until)
        {
            if (!pushedTried && d.SaidLines.Count == 1 && d.OpenBands.Count == 0)
            {
                // Ilk yukun uyarilan seridinin ortasina girer: serit acilinca zemine itilir.
                Transform tg = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "Yuk_1_Uyari");
                LineRenderer lr = tg != null ? tg.GetComponentInChildren<LineRenderer>() : null;
                if (lr != null)
                {
                    PlacePlayer((lr.GetPosition(0) + lr.GetPosition(2)) * 0.5f);
                    pushedTried = true;
                }
            }
            if (d.OpenBands.Count == 3 && Time.frameCount % 120 == 0) BossShot("dk_04_bes_yuk");
            yield return null;
        }
        bool onFloor = d.Floor.Contains((Vector2)Player().transform.position);
        Check("dk:besYuk", windowOpened && d.BurdensDropped == BurdenRules.Burdens && d.OpenBands.Count == BurdenRules.Burdens
            && d.SaidLines.SequenceEqual(BurdenRules.Lines), d.BurdensDropped + " yuk [" + string.Join(" ", d.SaidLines) + "]");
        Check("dk:odaKuculur", d.Floor.width * d.Floor.height < floor0.width * floor0.height * 0.5f && onFloor,
            floor0 + " -> " + d.Floor + ", oyuncu zeminde " + onFloor + " " + (Vector2)Player().transform.position);
        Check("dk:seritteOyuncuItilir", pushedTried && d.PlayerPushedOut > pushed0, (d.PlayerPushedOut - pushed0).ToString());
        BossShot("dk_05_pencere");

        // Pencere: agir darbeyle oldurulur -> Taken (cumle kesilir, yariga duser, alinan silah, menusuz oldur).
        int heavyHits = 0;
        until = EditorApplication.timeSinceStartup + 3.0;
        while (boss != null && !boss.IsDead && d.Window.Open && EditorApplication.timeSinceStartup < until)
        {
            boss.TakeDamage(BossHit(Mathf.Max(30f, boss.BossMaxHealth * 0.2f), true));
            heavyHits++;
            yield return Seconds(0.25);
        }
        Check("dk:pencereAgirDarbe", heavyHits >= 2 && heavyHits <= 6 && d.Window.Outcome == ParentWindowOutcome.Taken, heavyHits + " darbe, " + d.Window.Outcome);
        Check("dk:yarigaDuser", d.FellIntoRift);
        Check("dk:alinanSilah", d.LastWeaponGranted == "Babanin Boynuzu (Alinan)" && save.unlockedWeapons.Contains("Babanin Boynuzu (Alinan)"), d.LastWeaponGranted);
        Check("dk:menusuzOldur", run.routeSecondChoice == RouteSecondChoice.KillOther && run.parentRecord.firstParent == ParentWindowOutcome.Taken, run.routeSecondChoice.ToString());
        rows.Add(new Dictionary<string, object> { ["olcu"] = "demonKing", ["saklanis"] = d.Hides.Count, ["tutulan"] = d.HeldForPeople,
            ["yuk"] = d.BurdensDropped, ["itilen"] = d.PlayerPushedOut, ["agirDarbe"] = heavyHits, ["dovusSn"] = Math.Round(Time.time - fightStart, 1) });
        SetPlayerInvulnerable(false);
        d.OnChainStarted = d.OnWindowOpened = null;
        yield return Seconds(0.8);
        KillScriptedBosses();
        yield return ClearRoom("dk");

        // ── Obur ebeveyn (Insan rotasi, oldur dali): faz 1'i atlar, ilk cumlesi Pencere'yi bilir ──
        HeroFormState.SetForm(TempoBladeForm.Human, false);
        RouteDefinition route = RouteFlow.CurrentRoute;
        Check("obur:insanRotasi", route != null && route.parentBossRoom != null && route.parentBossRoom.name == "Room_Boss_DemonKing",
            route != null && route.parentBossRoom != null ? route.parentBossRoom.name : "rota yok");
        RoomSO other = route != null ? route.otherParentBossRoom : null;
        Check("obur:rotadaVar", other != null && RouteFlow.IsOtherParentFight(other), other != null ? other.name : "yok");
        if (other != null)
        {
            yield return StartRoom("Route/" + other.name + ".asset", null);
            yield return ReachBoss();
            boss = LivingBoss();
            ParentScript o = boss != null ? boss.Script as ParentScript : null;
            yield return Seconds(0.6);
            Check("obur:faz1Atlanir", o != null && !o.FirstParent && boss.PhaseIndex == 1 && BossArena.CurrentScene == "boss_taht_salonu",
                o == null ? (boss == null ? BossDiag() : "senaryo yok") : boss.PhaseIndex + " / " + BossArena.CurrentScene);
            Check("obur:ilkCumle", o != null && o.OpeningLine == "Sözünü bile bitirtmedin.", o != null ? o.OpeningLine : "-");
            BossShot("obur_01_faz2");
            KillScriptedBosses();
            yield return ClearRoom("obur");
        }

        run.parentRecord.Clear();
        run.routeSecondChoice = choiceBefore;
        HeroFormState.SetForm(formBefore, false);
    }

    // ───────────────────────── Asama 4: rota boss'lari ─────────────────────────

    private static int RallyCount() => EnemyFieldPoints.All.Count(p => p.kind == FieldPointKind.Rally && (p.until <= 0f || p.until >= Time.time));

    private static List<EnemyBase> Soldiers(EnemyBoss boss) => Living().Where(e => e != boss && e.IsAlive).ToList();

    private static IEnumerator BossRota(List<object> rows)
    {
        // ── Kralin Komutani ──
        yield return StartRoom("Route/Room_Boss_Komutan.asset", null);
        yield return ReachBoss();
        EnemyBoss boss = LivingBoss();
        CommanderScript c = boss != null ? boss.Script as CommanderScript : null;
        Check("komutan:senaryoBagli", c != null && boss.Profile.displayName == "Kralın Komutanı", boss == null ? "boss yok" : boss.Profile.displayName);
        if (c != null)
        {
            Rect b = BossArena.Bounds;
            // Oyuncu uzakta: Komutan arkada durur, askerlerini cagirir, emir verir.
            Vector2 far = new Vector2(c.Rear.x < b.center.x ? b.xMax - 2f : b.xMin + 2f, b.center.y);
            PlacePlayer(far);
            bool issued = false, executed = false;
            int soldiersAtExec = 0;
            float distBefore = -1f;
            List<Vector2> execPoints = null;
            List<EnemyBase> execSoldiers = null;
            c.OnOrderIssued = s => issued = true;
            c.OnOrderExecuted = s =>
            {
                executed = true;
                execPoints = new List<Vector2>(s.OrderPoints);
                execSoldiers = Soldiers(boss);
                soldiersAtExec = execSoldiers.Count;
                distBefore = execSoldiers.Count == 0 ? -1f : execSoldiers.Average(e => execPoints.Min(p => Vector2.Distance(e.transform.position, p)));
            };
            float maxFromRear = 0f;
            bool atRear = false; // dogdugu yerden arka noktaya yurur; olcum vardiktan sonra
            double until = EditorApplication.timeSinceStartup + 20.0;
            while (!executed && EditorApplication.timeSinceStartup < until)
            {
                float fromRear = Vector2.Distance(boss.transform.position, c.Rear);
                atRear |= fromRear < 0.5f;
                if (atRear && boss.IsFree) maxFromRear = Mathf.Max(maxFromRear, fromRear);
                PlacePlayer(far);
                if (issued && c.Ordering && Time.frameCount % 30 == 0) BossShot("komutan_01_emir");
                yield return null;
            }
            Check("komutan:arkadaDurur", atRear && maxFromRear < 1.5f, (atRear ? "" : "arkaya varmadi; ") + maxFromRear.ToString("F2") + " m (arka nokta " + c.Rear + ")");
            Check("komutan:askerCagirir", soldiersAtExec >= 1, soldiersAtExec);
            Check("komutan:emirYururlukte", executed && RallyCount() == (execPoints != null ? execPoints.Count : -1) && c.LastOrder.HasValue,
                (c.LastOrder.HasValue ? CommanderOrders.Word(c.LastOrder.Value) : "-") + ", nokta " + RallyCount());
            // Askerler emir noktalarina yonelir (oyuncu uzakta, kararlari saldiri degil).
            yield return Seconds(1.6);
            float distAfter = execSoldiers == null || execSoldiers.Count == 0 ? -1f
                : execSoldiers.Where(e => e != null && e.IsAlive).DefaultIfEmpty().Average(e => e == null ? 0f : execPoints.Min(p => Vector2.Distance(e.transform.position, p)));
            Check("komutan:askerlerEmreYonelir", distBefore > 0f && distAfter >= 0f && (distAfter < distBefore - 0.5f || distAfter < 1.2f),
                distBefore.ToString("F2") + " -> " + distAfter.ToString("F2"));
            BossShot("komutan_02_askerler");

            // Emri kir: uyari sirasinda gard kirilir (agir darbe) -> iptal, askerler 1,5 sn sasirir.
            int broken0 = c.OrdersBroken;
            bool brokeSeen = false;
            int stunned = 0;
            c.OnOrderBroken = s =>
            {
                brokeSeen = true;
                stunned = Soldiers(boss).Count(e => e.IsStunned);
            };
            issued = false;
            until = EditorApplication.timeSinceStartup + 20.0;
            while (!brokeSeen && EditorApplication.timeSinceStartup < until)
            {
                if (c.Ordering && boss.BrainStateNow == EnemyBrainState.Prepare)
                    boss.TakeDamage(BossHit(1f, true));
                PlacePlayer(far);
                yield return null;
            }
            yield return null;
            Check("komutan:gardKirilincaEmirIptal", brokeSeen && c.OrdersBroken == broken0 + 1 && RallyCount() == 0, "kirilan " + c.OrdersBroken + ", nokta " + RallyCount());
            Check("komutan:askerlerSasirir", stunned >= 1 && c.SoldiersConfused >= 1, stunned + " sersem");
            BossShot("komutan_03_emir_kirildi");

            // Parry ile kir: emir vurusu Parry'lenir.
            int brokenBefore = c.OrdersBroken;
            until = EditorApplication.timeSinceStartup + 20.0;
            bool parried = false;
            while (c.OrdersBroken == brokenBefore && EditorApplication.timeSinceStartup < until)
            {
                if (!parried && c.Ordering && boss.BrainStateNow == EnemyBrainState.Commit)
                {
                    boss.ApplyParryReaction(new ParryReactionContext { isPerfect = false, outcome = DefenseOutcomeClass.Normal, duration = 0.4f,
                        instigator = Player().gameObject });
                    parried = true;
                }
                if (parried && !c.Ordering) break;
                PlacePlayer(far);
                yield return null;
            }
            Check("komutan:parryEmriKirar", parried && c.OrdersBroken == brokenBefore + 1, "parry " + parried + ", kirilan " + (c.OrdersBroken - brokenBefore));

            // Faz 2: askerler muhafiz, yakin dovus (yari hizli), kisa.
            yield return DropToPhase(boss, 0.45f, 1);
            yield return Seconds(0.5);
            bool guardRally = EnemyFieldPoints.TryNearestRally(boss.transform.position, Time.time, out Vector2 rp, out float rr) && Vector2.Distance(rp, boss.transform.position) < 1.5f;
            Check("komutan:faz2Muhafiz", boss.PhaseIndex == 1 && !c.Ordering && guardRally, boss.PhaseIndex + ", muhafiz noktasi " + guardRally);
            float h0 = boss.BossHealth;
            float lostLight = -1f;
            until = EditorApplication.timeSinceStartup + 4.0;
            while (lostLight < 0f && EditorApplication.timeSinceStartup < until)
            {
                if (!boss.IsInScriptedPause && boss.BrainStateNow != EnemyBrainState.Commit)
                {
                    h0 = boss.BossHealth;
                    boss.TakeDamage(BossHit(10f, false));
                    if (boss.BossHealth < h0) lostLight = h0 - boss.BossHealth;
                }
                yield return Seconds(0.2);
            }
            Check("komutan:faz2Kisa", lostLight > 10.5f, lostLight.ToString("F1"));
            PlacePlayer((Vector2)boss.transform.position + new Vector2(0f, -1.8f));
            float windup = -1f;
            until = EditorApplication.timeSinceStartup + 8.0;
            while (windup < 0f && EditorApplication.timeSinceStartup < until)
            {
                if (boss.BrainStateNow == EnemyBrainState.Prepare && boss.MoveNow != null) windup = boss.MoveNow.windup;
                yield return null;
            }
            Check("komutan:faz2YakinDovus", windup > 0f, windup.ToString("F2"));
            BossShot("komutan_04_muhafiz");

            // Olum: emir kagidi.
            Vector2 paperAt = Vector2.one * 999f;
            Action<Vector2> onPaper = p => paperAt = p;
            CommanderScript.OrderPaperDropped += onPaper;
            until = EditorApplication.timeSinceStartup + 6.0;
            Vector2 diedAt = boss.transform.position;
            while (boss != null && !boss.IsDead && EditorApplication.timeSinceStartup < until)
            {
                diedAt = boss.transform.position;
                if (!boss.IsInScriptedPause) boss.TakeDamage(boss.BossMaxHealth);
                yield return Seconds(0.2);
            }
            CommanderScript.OrderPaperDropped -= onPaper;
            Check("komutan:emirKagidiDuser", (boss == null || boss.IsDead) && c.OrderPaper != null && Vector2.Distance(paperAt, diedAt) < 0.8f, paperAt + " / " + diedAt);
            yield return Seconds(0.4);
            BossShot("komutan_05_emir_kagidi");
            rows.Add(new Dictionary<string, object> { ["olcu"] = "komutan", ["emir"] = c.OrdersIssued, ["yururluk"] = c.OrdersExecuted,
                ["kirilan"] = c.OrdersBroken, ["sasiran"] = c.SoldiersConfused, ["arkadanUzak"] = Math.Round(maxFromRear, 2) });
            c.OnOrderIssued = c.OnOrderExecuted = c.OnOrderBroken = null;
        }
        yield return ClearRoom("komutan");
        NoPause("komutanSonrasi");

        // ── Heroine'in Sovalyesi ──
        yield return StartRoom("Route/Room_Boss_Sovalye.asset", null);
        yield return ReachBoss();
        boss = LivingBoss();
        KnightScript k = boss != null ? boss.Script as KnightScript : null;
        Check("sovalye:senaryoBagli", k != null && boss.Profile.displayName == "Heroine'in Şövalyesi", boss == null ? "boss yok" : boss.Profile.displayName);
        if (k != null)
        {
            Vector2 cen = k.Center;
            float maxOut = 0f;
            // Disarida: mesafeli.
            int ranged0 = k.RangedMoves, melee0 = k.MeleeMoves;
            double until = EditorApplication.timeSinceStartup + 7.0;
            Vector2 outside = cen + new Vector2(0f, -(KnightCircleRules.Radius1 + 3.5f));
            outside = CommanderOrders.ClampInto(outside, BossArena.Bounds, 1f);
            while (EditorApplication.timeSinceStartup < until)
            {
                PlacePlayer(outside);
                maxOut = Mathf.Max(maxOut, Vector2.Distance(boss.transform.position, cen) - k.Radius);
                yield return null;
            }
            Check("sovalye:disaridaMesafeli", k.RangedMoves - ranged0 >= 2 && k.MeleeMoves == melee0, (k.RangedMoves - ranged0) + " mesafeli, " + (k.MeleeMoves - melee0) + " yakin");
            BossShot("sovalye_01_cember");
            // Iceride: hizli ve olumcul.
            ranged0 = k.RangedMoves;
            melee0 = k.MeleeMoves;
            until = EditorApplication.timeSinceStartup + 6.0;
            while (EditorApplication.timeSinceStartup < until)
            {
                Vector2 to = (Vector2)boss.transform.position - cen;
                PlacePlayer(cen + (to.sqrMagnitude > 0.01f ? -to.normalized : Vector2.down) * 1.2f);
                maxOut = Mathf.Max(maxOut, Vector2.Distance(boss.transform.position, cen) - k.Radius);
                yield return null;
            }
            Check("sovalye:icerideYakin", k.MeleeMoves - melee0 >= 2 && k.RangedMoves == ranged0, (k.MeleeMoves - melee0) + " yakin, " + (k.RangedMoves - ranged0) + " mesafeli");
            BossShot("sovalye_02_iceride");
            Check("sovalye:cemberdenCikmaz", maxOut <= 0.01f, maxOut.ToString("F2"));

            // Faz 2: cember daralir; gard kirilinca bir adim disari tokezler.
            yield return DropToPhase(boss, 0.45f, 1);
            yield return Seconds(1.6);
            Check("sovalye:faz2CemberDaralir", boss.PhaseIndex == 1 && Mathf.Abs(k.Radius - KnightCircleRules.Radius2) < 0.05f, k.Radius.ToString("F2"));
            BossShot("sovalye_03_daralan_cember");
            bool stumbled = false;
            float outAtStumble = -1f;
            k.OnStumbled = s => { stumbled = true; outAtStumble = Vector2.Distance(s.transform.position, s.Center) - s.Radius; };
            until = EditorApplication.timeSinceStartup + 6.0;
            while (!stumbled && EditorApplication.timeSinceStartup < until)
            {
                PlacePlayer(cen + new Vector2(0f, -(k.Radius + 1.5f)));
                if (!boss.IsInScriptedPause) boss.TakeDamage(BossHit(1f, true));
                yield return Seconds(0.15);
            }
            float hOpen = boss.BossHealth;
            boss.TakeDamage(BossHit(5f, false));
            float lostOpen = hOpen - boss.BossHealth;
            BossShot("sovalye_04_tokezleme");
            Check("sovalye:gardKirilincaTokezler", stumbled && outAtStumble > 0.5f && k.Stumbles == 1, "disari " + outAtStumble.ToString("F2"));
            Check("sovalye:tekAcikAn", lostOpen > 0f, lostOpen.ToString("F1"));
            yield return Until(() => !k.Stumbling, KnightCircleRules.OpenSeconds + 2f);
            yield return Seconds(0.3);
            Check("sovalye:kapiyaDoner", !k.Stumbling && Vector2.Distance(boss.transform.position, cen) <= k.Radius, Vector2.Distance(boss.transform.position, cen).ToString("F2"));

            bool fell = false;
            Action onFell = () => fell = true;
            KnightScript.KnightFell += onFell;
            until = EditorApplication.timeSinceStartup + 6.0;
            while (boss != null && !boss.IsDead && EditorApplication.timeSinceStartup < until)
            {
                if (!boss.IsInScriptedPause) boss.TakeDamage(boss.BossMaxHealth);
                yield return Seconds(0.2);
            }
            KnightScript.KnightFell -= onFell;
            Check("sovalye:olumOlayi", (boss == null || boss.IsDead) && fell);
            rows.Add(new Dictionary<string, object> { ["olcu"] = "sovalye", ["mesafeli"] = k.RangedMoves, ["yakin"] = k.MeleeMoves,
                ["tokezleme"] = k.Stumbles, ["cemberDisi"] = Math.Round(maxOut, 3), ["acikHasar"] = lostOpen });
            k.OnStumbled = null;
        }
        yield return ClearRoom("sovalye");
    }
}
