using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rota bolumu akisi (RouteChapterSO). RoomManager.RoomCleared ve RunManager.GetNextRoom buradan gecer.
/// Rota odalari RunManager'in run'a ozgu uzantisina eklenir; kalici kayit yalniz formu tutar.
/// </summary>
public static class RouteFlow
{
    private static RouteChapterSO cached;
    private static bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        loaded = false;
    }

    public static RouteChapterSO Chapter
    {
        get
        {
            if (!loaded)
            {
                cached = Resources.Load<RouteChapterSO>(RouteChapterSO.ResourcePath);
                loaded = true;
            }
            return cached;
        }
    }

    /// <summary>
    /// Ana kosunun ortak bolumu RouteChapterSO.commonRooms'tan gelir (Gameplay sahnesindeki liste yerine). Yalniz sahne
    /// listesi buyuk seytan odasini iceriyorsa (ana kosu) ve dilim/kum havuzu disinda uygulanir (Developer Mode test oturumu dahil); dilimin oda sirasi degismez.
    /// </summary>
    public static void ApplyCommonSection(RunManager run)
    {
        RouteChapterSO chapter = Chapter;
        if (run == null || chapter == null || chapter.commonRooms == null || chapter.commonRooms.Count == 0) return;
        if ((SaveSandbox.Active && !SaveSandbox.DevSession) || run.roomSequence == null || !run.roomSequence.Contains(chapter.formChoiceBossRoom)) return;

        var rooms = new List<RoomSO>(chapter.commonRooms.Count);
        foreach (RoomSO room in chapter.commonRooms)
            if (room != null)
                rooms.Add(room);
        if (rooms.Count > 0)
            run.roomSequence = rooms;
    }

    /// <summary>Form secimi yalniz buyuk seytan bossundan sonra (mini boss ve ilk buyuk boss secim acmaz).</summary>
    public static bool IsFormChoiceRoom(RoomSO room)
    {
        RouteChapterSO chapter = Chapter;
        if (room == null) return false;
        if (chapter == null || chapter.formChoiceBossRoom == null) return room.isBossRoom; // rota verisi yoksa eski kural
        return room == chapter.formChoiceBossRoom;
    }

    public static RouteDefinition CurrentRoute => Chapter != null ? Chapter.Get(HeroFormState.Current) : null;

    /// <summary>Form secilmis kayitta buyuk seytan odasi yerine yankisini oynatir.</summary>
    public static RoomSO ResolveRoom(RoomSO planned)
    {
        RouteChapterSO chapter = Chapter;
        if (chapter != null && planned != null && planned == chapter.formChoiceBossRoom
            && HeroFormState.HasChosen && chapter.echoBossRoom != null)
            return chapter.echoBossRoom;
        return planned;
    }

    /// <summary>
    /// Oda temizlendi. Akisi devraldiysa true doner ve is bitince <paramref name="finish"/> cagrilir;
    /// false donerse cagiran normal akisa devam eder.
    /// </summary>
    public static bool HandleRoomCleared(RoomSO room, Action finish)
    {
        RouteChapterSO chapter = Chapter;

        // 1) Form secimi (buyuk seytan bossu, form secilmemis).
        if (FormChoiceUI.ShouldOfferAfter(room))
        {
            FormChoiceUI.EnsureInstance().Show(() =>
            {
                if (chapter != null && chapter.IsBigBossRoom(room))
                    AppendRouteStart();
                finish?.Invoke();
            });
            return true;
        }

        if (chapter == null || room == null)
            return false;

        // 2) Yanki bossu (form zaten secili): rota baslar.
        if (chapter.IsBigBossRoom(room))
        {
            AppendRouteStart();
            return false;
        }

        RouteDefinition route = CurrentRoute;
        if (route == null)
            return false;

        // 3) Ilk ebeveyn yenildi: ikinci secim.
        if (room == route.parentBossRoom && RunManager.Instance != null && RunManager.Instance.routeSecondChoice == RouteSecondChoice.None)
        {
            StoryPanelUI.EnsureInstance().ShowChoice(
                route.parentDefeatedTitle, route.parentLastWords,
                route.killOptionLabel, route.spareOptionLabel, HikayeSunumu.Karar(HeroFormState.Current),
                kill =>
                {
                    RunManager run = RunManager.Instance;
                    if (run != null)
                        Decide(run, route, kill);

                    // Birakildiysa son boss hemen gelir: zaman burada durur.
                    if (!kill && !string.IsNullOrEmpty(route.finalBossIntro))
                        StoryPanelUI.EnsureInstance().ShowMessage(route.finalBossIntroTitle, route.finalBossIntro, "Devam", HikayeSunumu.Yansima(HeroFormState.Current), finish);
                    else
                        finish?.Invoke();
                });
            return true;
        }

        // 4) Diger ebeveyn yenildi: son boss oncesi zaman durur.
        if (room == route.otherParentBossRoom && route.otherParentBossRoom != route.parentBossRoom)
        {
            StoryPanelUI.EnsureInstance().ShowMessage(route.finalBossIntroTitle, route.finalBossIntro, "Devam", HikayeSunumu.Yansima(HeroFormState.Current), finish);
            return true;
        }

        // 5) Son boss yenildi: son.
        if (room == route.finalBossRoom)
        {
            bool killed = RunManager.Instance != null && RunManager.Instance.routeSecondChoice == RouteSecondChoice.KillOther;
            StoryPanelUI.EnsureInstance().ShowMessage(
                killed ? route.endingKillTitle : route.endingSpareTitle,
                killed ? route.endingKillText : route.endingSpareText,
                "Son", HikayeSunumu.Son(HeroFormState.Current, killed), finish);
            return true;
        }

        return false;
    }

    /// <summary>Ikinci secim yazilir ve kalan odalar eklenir (panel ya da Pencere; ayni yol). internal: Developer Mode ayni yolu cagirir.</summary>
    internal static void Decide(RunManager run, RouteDefinition route, bool kill)
    {
        run.routeSecondChoice = kill ? RouteSecondChoice.KillOther : RouteSecondChoice.SpareOther;
        if (route == null) return;
        if (kill && route.otherParentBossRoom != null)
            run.AppendRouteRoom(route.otherParentBossRoom);
        if (route.finalBossRoom != null)
            run.AppendRouteRoom(route.finalBossRoom);
    }

    /// <summary>Bu oda, rotanin obur ebeveyn odasi olarak mi oynaniyor (oldur dali secildi). Degilse ilk ebeveyn sayilir.</summary>
    public static bool IsOtherParentFight(RoomSO room)
    {
        RouteDefinition route = CurrentRoute;
        RunManager run = RunManager.Instance;
        return route != null && run != null && room != null && room == route.otherParentBossRoom && route.otherParentBossRoom != route.parentBossRoom
            && run.routeSecondChoice == RouteSecondChoice.KillOther;
    }

    /// <summary>
    /// Hat 3F, Pencere (yazi-masasi-2.md 4.4, kullanici onayli 2026-12-05, menusuz): ebeveynin faz 3 sonucu run kaydina yazilir.
    /// Ilk ebeveyn aciklikta olduruldiyse ikinci secim burada, menusuz "oldur" olur: panel gelmez, kalan odalar ayni yoldan
    /// eklenir. Aciklik gectiyse secim mevcut panelde yapilir. Obur ebeveynin Pencere'si dali degistirmez.
    /// </summary>
    public static void ApplyParentWindow(bool firstParent, ParentWindowOutcome outcome)
    {
        RunManager run = RunManager.Instance;
        if (run == null) return;
        run.parentRecord.Set(firstParent, outcome);
        if (ParentBranchRules.After(firstParent, outcome) != ParentBranchAction.KillSilently) return;
        if (run.routeSecondChoice != RouteSecondChoice.None) return;
        Decide(run, CurrentRoute, true);
        Debug.Log("[RouteFlow] Pencere: ilk ebeveyn aciklikta olduruldu, ikinci secim menusuz 'oldur'.");
    }

    private static void AppendRouteStart()
    {
        RunManager run = RunManager.Instance;
        RouteDefinition route = CurrentRoute;
        if (run == null || route == null || run.routeStarted)
            return;

        run.routeStarted = true;
        foreach (RoomSO room in route.rooms)
            if (room != null)
                run.AppendRouteRoom(room);
        if (route.parentBossRoom != null)
            run.AppendRouteRoom(route.parentBossRoom);

        Debug.Log($"[RouteFlow] Rota bolumu basladi ({HeroFormState.Current}): {route.rooms.Count} oda + ebeveyn bossu.");
    }
}
