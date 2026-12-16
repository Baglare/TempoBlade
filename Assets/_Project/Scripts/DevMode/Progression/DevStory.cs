#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Dunya / Hikaye (Developer Mode). Iki ayri yol:
/// - GERCEK MEKANIK GECIS (yalniz test oturumu): form (HeroFormState.SetForm), rota baslangici ve ikinci secim
///   (RouteFlow'un kendi akisi: HandleRoomCleared / Decide), oda atlama (RunManager.roomsCleared + Gameplay yuklemesi;
///   RoomManager.Start siradaki odayi RunManager.GetNextRoom'dan alir), hikaye olaylari (HikayeOlaylari.Raise), iliski
///   kurallari (IliskiRules / DialogueEffects). Son, son boss odasi temizlenince oyunun akisiyla (RouteFlow -> son paneli ->
///   EconomyManager.EndRun -> IliskiService.RunCompleted) gelir.
/// - GORSEL ONIZLEME (her oturumda; durum degismez): RouteChapterSO metinleriyle StoryPanelUI. Callback durum yazmaz.
/// </summary>
public static class DevStory
{
    private static void Log(string text) => DevEventLog.Add(DevEventLog.Cat.Hikaye, text);

    // ───────────────────────── okuma ─────────────────────────

    public static RouteChapterSO Chapter => RouteFlow.Chapter;

    /// <summary>Kosunun plani (ortak + rota uzantisi). RunManager yoksa bos.</summary>
    public static List<RoomSO> PlannedRooms()
    {
        var list = new List<RoomSO>();
        RunManager run = RunManager.Instance;
        if (run == null) return list;
        for (int i = 0; i < run.TotalRoomCount; i++) list.Add(run.GetRoomAt(i));
        return list;
    }

    /// <summary>Odanin rotadaki rolu (panelde etiket).</summary>
    public static string RoleOf(RoomSO room)
    {
        RouteChapterSO c = Chapter;
        if (room == null) return "";
        if (c == null) return room.isBossRoom ? "boss" : "";
        if (room == c.formChoiceBossRoom) return "Büyük Şeytan (form seçimi)";
        if (room == c.echoBossRoom) return "Büyük Şeytan yankısı";
        foreach (RouteDefinition r in new[] { c.human, c.demon })
        {
            if (r == null) continue;
            string side = r == c.human ? "İnsan" : "İblis";
            if (room == r.parentBossRoom) return side + " rotası · ilk ebeveyn (ikinci seçim)";
            if (room == r.otherParentBossRoom) return side + " rotası · öbür ebeveyn (öldür dalı)";
            if (room == r.finalBossRoom) return side + " rotası · SON BOSS";
            if (r.rooms != null && r.rooms.Contains(room)) return side + " rotası";
        }
        return room.isBossRoom ? "boss" : "";
    }

    /// <summary>Test oturumunda ana kosu sahne listesiyle mi kosuyor (RouteFlow.ApplyCommonSection yalitimda atlanir).</summary>
    public static bool CommonSectionDiffers(out string detail)
    {
        detail = "";
        RunManager run = RunManager.Instance;
        RouteChapterSO c = Chapter;
        if (run == null || c == null || c.commonRooms == null) return false;
        int common = 0;
        foreach (RoomSO r in c.commonRooms) if (r != null) common++;
        int now = run.roomSequence != null ? run.roomSequence.Count : 0;
        bool same = now == common;
        if (same)
            for (int i = 0, j = 0; i < c.commonRooms.Count; i++)
            {
                if (c.commonRooms[i] == null) continue;
                if (run.roomSequence[j++] != c.commonRooms[i]) { same = false; break; }
            }
        if (!same) detail = "Koşunun ortak bölümü " + now + " oda (Gameplay sahne listesi); rota verisinde " + common + " oda. "
                            + "Kayıt yalıtımında RouteFlow.ApplyCommonSection atlanır (dilim/yoklama kuralı).";
        return !same;
    }

    // ───────────────────────── gercek gecis ─────────────────────────

    public static bool SetForm(TempoBladeForm form, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        TempoBladeForm before = HeroFormState.Current;
        RunManager run = RunManager.Instance;
        if (run != null && run.routeStarted && before != form)
        {
            reason = "Bu koşuda rota " + before + " formuyla eklendi. Formu değiştirmek için önce koşuyu sıfırla (Koşuyu sıfırla), yoksa plan ile form uyuşmaz.";
            return false;
        }
        HeroFormState.SetForm(form, false);
        Log("Form: " + before + " → " + HeroFormState.Current + " (HeroFormState.SetForm; dinleyiciler çalıştı)");
        return true;
    }

    /// <summary>
    /// Ortak bolumu rota verisinden kurar (RouteFlow.ApplyCommonSection'in yaptigi atama; yalitimda o atlanir). Yalniz kosu
    /// basinda (roomsCleared 0) ve sahne listesi Buyuk Seytan odasini iceriyorsa (ana kosu).
    /// </summary>
    public static bool ApplyCommonSection(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        RunManager run = RunManager.Instance;
        RouteChapterSO c = Chapter;
        if (run == null || c == null) { reason = "RunManager ya da rota verisi yok."; return false; }
        if (run.roomsCleared > 0 || run.routeStarted) { reason = "Koşu ilerlemiş; yalnız koşu başında uygulanır (önce Koşuyu sıfırla)."; return false; }
        if (run.roomSequence == null || !run.roomSequence.Contains(c.formChoiceBossRoom)) { reason = "Sahne listesi ana koşu değil (Büyük Şeytan odası yok)."; return false; }
        var rooms = new List<RoomSO>();
        foreach (RoomSO r in c.commonRooms) if (r != null) rooms.Add(r);
        if (rooms.Count == 0) { reason = "Rota verisinde ortak oda yok."; return false; }
        run.roomSequence = rooms;
        Log("Ortak bölüm rota verisinden kuruldu: " + rooms.Count + " oda.");
        return true;
    }

    /// <summary>Koşuyu sifirlar: HubManager.BeginRun'in yaptigi iki cagri (RunManager.ResetRunData, EconomyManager.ResetRunGold).</summary>
    public static bool ResetRun(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (RunManager.Instance == null) { reason = "RunManager yok."; return false; }
        RunManager.Instance.ResetRunData();
        if (EconomyManager.Instance != null) EconomyManager.Instance.ResetRunGold();
        Log("Koşu sıfırlandı (ResetRunData + ResetRunGold).");
        return true;
    }

    /// <summary>
    /// Buyuk Seytan sonrasi akis (RouteFlow.HandleRoomCleared, Buyuk Seytan odasiyla). Form secilmemisse oyunun gercek form
    /// secim ekrani acilir (secim geri alinamaz; secince rota eklenir); secilmisse rota hemen eklenir.
    /// </summary>
    public static bool RunBigBossFlow(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        RunManager run = RunManager.Instance;
        RouteChapterSO c = Chapter;
        if (run == null || c == null || c.formChoiceBossRoom == null) { reason = "RunManager ya da rota verisi yok."; return false; }
        if (run.routeStarted) { reason = "Rota bu koşuda zaten başladı."; return false; }
        bool offer = !HeroFormState.HasChosen;
        if (offer && FormChoiceUI.Instance != null && FormChoiceUI.Instance.IsShowing) { reason = "Form seçim ekranı zaten açık."; return false; }
        RoomSO room = offer || c.echoBossRoom == null ? c.formChoiceBossRoom : c.echoBossRoom;
        bool tookOver = RouteFlow.HandleRoomCleared(room, () => Log("Form seçildi: " + HeroFormState.Current + "; rota eklendi: " + run.routeStarted));
        Log(offer ? "Form seçim ekranı açıldı (gerçek akış)." : "Rota başlatıldı: " + run.routeStarted + " (devraldı " + tookOver + ")");
        return true;
    }

    /// <summary>Ilk ebeveyn sonrasi gercek ikinci secim paneli (RouteFlow.HandleRoomCleared, ebeveyn odasiyla).</summary>
    public static bool OpenSecondChoicePanel(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (!SecondChoiceReady(out RouteDefinition route, out reason)) return false;
        RouteFlow.HandleRoomCleared(route.parentBossRoom, () => Log("İkinci seçim: " + RunManager.Instance.routeSecondChoice));
        Log("İkinci seçim paneli açıldı (gerçek akış).");
        return true;
    }

    /// <summary>Ikinci secimi panelin kullandigi yoldan yazar (RouteFlow.Decide: secim + kalan odalar).</summary>
    public static bool DecideSecondChoice(bool kill, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (!SecondChoiceReady(out RouteDefinition route, out reason)) return false;
        RouteFlow.Decide(RunManager.Instance, route, kill);
        Log("İkinci seçim (Decide): " + RunManager.Instance.routeSecondChoice + "; plan " + RunManager.Instance.TotalRoomCount + " oda.");
        return true;
    }

    private static bool SecondChoiceReady(out RouteDefinition route, out string reason)
    {
        route = RouteFlow.CurrentRoute;
        RunManager run = RunManager.Instance;
        reason = "";
        if (run == null) { reason = "RunManager yok."; return false; }
        if (route == null) { reason = "Rota yok: önce form seç."; return false; }
        if (!run.routeStarted) { reason = "Rota bu koşuda başlamadı: önce Büyük Şeytan sonrası akışı çalıştır."; return false; }
        if (run.routeSecondChoice != RouteSecondChoice.None) { reason = "İkinci seçim zaten yapıldı: " + run.routeSecondChoice; return false; }
        if (route.parentBossRoom == null) { reason = "Rota verisinde ebeveyn odası yok."; return false; }
        return true;
    }

    /// <summary>
    /// Plandaki odaya atla: roomsCleared = index, bekleyen odul temizlenir, Gameplay yuklenir. Yeni sahnede RoomManager.Start
    /// odayi RunManager.GetNextRoom'dan alir (oyunun kendi yolu). Rota/sapma/yanki cozumu ayni kalir.
    /// </summary>
    public static bool JumpToRoom(int index, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        RunManager run = RunManager.Instance;
        if (run == null) { reason = "RunManager yok: önce koşu başlat."; return false; }
        if (index < 0 || index >= run.TotalRoomCount) { reason = "Plan dışı oda: " + index; return false; }
        if (EconomyManager.Instance != null && EconomyManager.Instance.RunEndCommitted)
        {
            reason = "Bu koşu bitti (EndRun yapıldı): yeni sonu/ödülü işlemez. Önce Koşuyu sıfırla.";
            return false;
        }
        run.roomsCleared = index;
        run.pendingReward = null;
        run.pendingRewardContext = new RunRewardContext();
        RoomSO next = run.GetNextRoom();
        Log("Odaya atla: " + (index + 1) + ". oda " + (next != null ? next.name : "?") + " (" + RoleOf(next) + ")");
        SceneManager.LoadScene("Gameplay");
        return true;
    }

    public static int IndexOf(RoomSO room)
    {
        RunManager run = RunManager.Instance;
        if (run == null || room == null) return -1;
        for (int i = 0; i < run.TotalRoomCount; i++) if (run.GetRoomAt(i) == room) return i;
        return -1;
    }

    /// <summary>
    /// Bir sonu hazirlar ve son boss odasina goturur (gercek durum): form, rota baslangici, ikinci secim, son boss odasina
    /// atlama. Son boss yenilince son oyunun akisiyla gelir. Kosu baska formla ya da baska secimle ilerlediyse once sifirlar.
    /// </summary>
    public static bool PrepareEnding(TempoBladeForm form, bool kill, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        RunManager run = RunManager.Instance;
        if (run == null) { reason = "RunManager yok: önce Hub'dan koşu başlat (Gameplay'de RunManager doğar)."; return false; }
        if (form == TempoBladeForm.None) { reason = "Son için form gerekir."; return false; }
        RouteSecondChoice want = kill ? RouteSecondChoice.KillOther : RouteSecondChoice.SpareOther;
        bool ended = EconomyManager.Instance != null && EconomyManager.Instance.RunEndCommitted; // biten kosuda son ikinci kez islenmez
        bool conflict = ended || run.routeStarted && (HeroFormState.Current != form || (run.routeSecondChoice != RouteSecondChoice.None && run.routeSecondChoice != want));
        if (conflict && !ResetRun(out reason)) return false;
        if (HeroFormState.Current != form && !SetForm(form, out reason)) return false;
        if (!run.routeStarted && !RunBigBossFlow(out reason)) return false;
        if (!run.routeStarted) { reason = "Rota eklenemedi (rota verisi?)."; return false; }
        if (run.routeSecondChoice == RouteSecondChoice.None && !DecideSecondChoice(kill, out reason)) return false;
        RouteDefinition route = RouteFlow.CurrentRoute;
        int idx = IndexOf(route != null ? route.finalBossRoom : null);
        if (idx < 0) { reason = "Son boss odası planda yok."; return false; }
        Log("Son hazırlandı: " + IliskiRules.EndingKey(form.ToString(), want.ToString()) + " · son boss odasına gidiliyor.");
        return JumpToRoom(idx, out reason);
    }

    // ───────────────────────── gorsel onizleme ─────────────────────────

    private static bool CanPreview(out string reason)
    {
        reason = "";
        if (ModalUIManager.HasOpenModal) { reason = "Açık bir pencere var; önizleme açılmaz."; return false; }
        if (StoryPanelUI.Instance != null && StoryPanelUI.Instance.IsShowing) { reason = "Hikâye paneli zaten açık."; return false; }
        return true;
    }

    public static RouteDefinition Route(TempoBladeForm form) => Chapter != null ? Chapter.Get(form) : null;

    /// <summary>Son panelini gosterir; hicbir durum degismez (kapanis callback'i yok).</summary>
    public static bool PreviewEnding(TempoBladeForm form, bool kill, out string reason)
    {
        RouteDefinition r = Route(form);
        if (r == null) { reason = "Rota verisi yok."; return false; }
        if (!CanPreview(out reason)) return false;
        StoryPanelUI.EnsureInstance().ShowMessage(kill ? r.endingKillTitle : r.endingSpareTitle, kill ? r.endingKillText : r.endingSpareText, "Kapat (önizleme)", HikayeSunumu.Son(form, kill), null);
        Log("Önizleme: son " + IliskiRules.EndingKey(form.ToString(), kill ? "KillOther" : "SpareOther") + " (durum değişmedi)");
        return true;
    }

    /// <summary>Ikinci secim panelini gosterir; secim UYGULANMAZ (callback yalniz kayda yazar).</summary>
    public static bool PreviewSecondChoice(TempoBladeForm form, out string reason)
    {
        RouteDefinition r = Route(form);
        if (r == null) { reason = "Rota verisi yok."; return false; }
        if (!CanPreview(out reason)) return false;
        StoryPanelUI.EnsureInstance().ShowChoice(r.parentDefeatedTitle, r.parentLastWords, r.killOptionLabel, r.spareOptionLabel,
            HikayeSunumu.Karar(form), k => Log("Önizleme: '" + (k ? "öldür" : "bırak") + "' seçildi, UYGULANMADI."));
        return true;
    }

    public static bool PreviewFinalIntro(TempoBladeForm form, out string reason)
    {
        RouteDefinition r = Route(form);
        if (r == null) { reason = "Rota verisi yok."; return false; }
        if (!CanPreview(out reason)) return false;
        StoryPanelUI.EnsureInstance().ShowMessage(r.finalBossIntroTitle, r.finalBossIntro, "Kapat (önizleme)", HikayeSunumu.Yansima(form), null);
        return true;
    }

    // ───────────────────────── iliski / hikaye ─────────────────────────

    /// <summary>Iliski degisikligi ortak kapisi: test oturumu + veri.</summary>
    public static bool Rel(out IliskiSaveState all, out string reason)
    {
        all = null;
        if (!DevSession.Mutable(out reason)) return false;
        all = IliskiService.Data;
        if (all == null) { reason = "İlişki kaydı yok (SaveManager?)."; return false; }
        return true;
    }

    public static void Changed(string text)
    {
        IliskiService.NotifyChanged();
        Log(text);
    }

    /// <summary>Diyalog etkisi dilinden tek etki uygular (DialogueEffects.Apply; or. "bag5", "gorev:1", "kirgin:x", "bayrak:x").</summary>
    public static bool ApplyEffect(string npc, string effect, out string reason)
    {
        if (!Rel(out IliskiSaveState all, out reason)) return false;
        effect = (effect ?? "").Trim();
        if (!DialogueEffects.Known(effect)) { reason = "Bilinmeyen etki: '" + effect + "' (bag5, gorev:1, kirgin:neden, bayrak:ad, ani:tur, soz:x, romantizm, dostluk, veda, ad-yaz, pervaz:cek/birak)"; return false; }
        NpcBondState s = all.Get(npc);
        if (s == null) { reason = "Bilinmeyen NPC: " + npc; return false; }
        List<string> chained = DialogueEffects.Apply(all, s, new[] { effect }, IliskiService.DayIndex);
        foreach (string c in chained) IliskiService.Queue(npc, c);
        Changed("Diyalog etkisi " + NpcIds.DisplayName(npc) + ": " + effect + (chained.Count > 0 ? " (sıraya: " + string.Join(",", chained) + ")" : ""));
        return true;
    }

    /// <summary>Hikaye olayini oyunun olay yolundan yayar (HikayeOlaylari.Raise; IliskiService dinler).</summary>
    public static bool RaiseStory(string id, string arg, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        HikayeOlaylari.Raise(id, arg ?? "");
        Log("Hikâye olayı: " + id + (string.IsNullOrEmpty(arg) ? "" : " (" + arg + ")"));
        return true;
    }
}
#endif
