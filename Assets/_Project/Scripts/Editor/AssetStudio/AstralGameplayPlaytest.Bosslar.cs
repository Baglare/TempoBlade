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
}
