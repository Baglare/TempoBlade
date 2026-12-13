#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Developer Mode kategorisi: Dunya / Hikaye. Rota ve dort son (gercek mekanik gecis ile gorsel onizleme ayri bolumlerde),
/// NPC iliskileri, yoldaslar, hikaye bayraklari/olaylari ve Elyra'nin gorevi (K35). Degisiklikler DevStory ve oyunun
/// iliski kurallari (IliskiRules, CompanionRules, DialogueEffects) uzerinden ve yalniz test oturumunda.
/// </summary>
public sealed class DevWorldCategory : DevCategory
{
    public override string Title => "Dünya / Hikâye";

    private int tab;
    private int npcSel;
    private string effectText = "bag5";
    private string grudgeText = "test";
    private int memKindSel;
    private string storyArg = "";
    private Vector2 roomScroll;

    private static readonly string[] MemKinds =
    {
        MemoryKinds.Tanisma, MemoryKinds.Koruma, MemoryKinds.Kurtardi, MemoryKinds.Fedakar, MemoryKinds.SeninIcinDustu,
        MemoryKinds.AgirAn, MemoryKinds.Dustu, MemoryKinds.BirlikteDustuk, MemoryKinds.Borc, MemoryKinds.SarkimSeniGordu,
    };

    public override void Draw()
    {
        DevGui.Title("Dünya / Hikâye");
        DevGui.Note(DevSession.IsTest ? "Test oturumu: gerçek geçişler yalıtılmış test profiline ve bu koşuya yazılır."
                                      : "İnceleme: yalnız okunur. Görsel önizleme durum değiştirmez ve burada da açılır.");
        tab = DevGui.Tabs(tab, "Rota ve sonlar", "İlişkiler", "Yoldaşlar", "Hikâye olayları", "Elyra görevi (K35)");
        switch (tab)
        {
            case 0: DrawRoute(); break;
            case 1: DrawRelations(); break;
            case 2: DrawCompanions(); break;
            case 3: DrawStory(); break;
            case 4: DrawElyra(); break;
        }
    }

    private static string FormName(TempoBladeForm f) => f == TempoBladeForm.Human ? "İnsan (Kırık Boynuz)" : f == TempoBladeForm.Demon ? "İblis (Kana Teslim)" : "Seçilmemiş";
    private static string ChoiceName(RouteSecondChoice c) => c == RouteSecondChoice.KillOther ? "Öldür (öbür ebeveyn de)" : c == RouteSecondChoice.SpareOther ? "Bırak" : "Yapılmadı";
    private static string EndingName(string key)
    {
        string[] p = key.Split('|');
        return (p[0] == "Demon" ? "İblis" : "İnsan") + " × " + (p.Length > 1 && p[1] == "KillOther" ? "Öldür" : "Bırak");
    }

    // ───────────────────────── rota ve sonlar ─────────────────────────

    private void DrawRoute()
    {
        RouteChapterSO c = DevStory.Chapter;
        RunManager run = RunManager.Instance;
        DevGui.BeginBox();
        DevGui.Row("Form", FormName(HeroFormState.Current) + " (kalıcı: SaveData.heroForm)");
        DevGui.Row("Rota verisi", c != null ? "Resources/RouteChapter" : "YOK: rota bölümü kapalı");
        if (run != null)
        {
            RoomSO next = run.GetNextRoom();
            DevGui.Row("Koşu", "temizlenen " + run.roomsCleared + " / plan " + run.TotalRoomCount + " · rota " + (run.routeStarted ? "başladı" : "başlamadı")
                               + " · ikinci seçim: " + ChoiceName(run.routeSecondChoice));
            DevGui.Row("Sıradaki oda", next != null ? next.name + "  " + DevStory.RoleOf(next) : "yok (koşu tamam)");
            DevGui.Row("Ebeveyn kaydı", "ilk " + run.parentRecord.firstParent + " · öbür " + run.parentRecord.otherParent
                                        + " · saklanma " + run.parentRecord.hidBehindPeople + " · ad anı " + run.parentRecord.namedMoments);
            if (run.DetourRoom != null) DevGui.Row("Sapma (K35)", (run.DetourIndex + 1) + ". oda yerine " + run.DetourRoom.name);
        }
        else DevGui.Row("Koşu", "RunManager yok (yalnız Gameplay'de doğar; Hub'dan koşu başlatınca oluşur)");
        IliskiSaveState all = IliskiService.Data;
        if (all != null)
            DevGui.Row("Görülen sonlar", (all.endingsSeen.Count == 0 ? "yok" : string.Join(", ", all.endingsSeen.ConvertAll<string>(EndingName)))
                                         + " · Ozan son dizesi: " + (all.finalVerse.Length > 0 ? EndingName(all.finalVerse) : "yazılmadı"));
        DevGui.EndBox();
        if (DevStory.CommonSectionDiffers(out string diff)) GUILayout.Label(diff, DevGui.Warn);

        // ── GERCEK MEKANIK GECIS ──
        DevGui.Sec("GERÇEK MEKANİK GEÇİŞ (test oturumu; durumu gerçekten değiştirir)");
        GUILayout.BeginHorizontal();
        GUILayout.Label("Form:", DevGui.Small, GUILayout.Width(44));
        if (DevGui.MutBtn("İnsan")) DevGui.Result(DevStory.SetForm(TempoBladeForm.Human, out string a), a);
        if (DevGui.MutBtn("İblis")) DevGui.Result(DevStory.SetForm(TempoBladeForm.Demon, out string b), b);
        if (DevGui.MutBtn("Seçilmemiş")) DevGui.Result(DevStory.SetForm(TempoBladeForm.None, out string d), d);
        GUILayout.EndHorizontal();
        DevGui.Note("HeroFormState.SetForm: form dinleyicileri çalışır (Skill tree, ilişki: yalnız Seçilmemiş→form geçişinde Lilith açılır/soğur).");

        GUILayout.BeginHorizontal();
        if (run == null)
        {
            if (DevGui.MutBtn("Koşuyu başlat (Hub'daki gerçek başlatma)")) DevGui.Result(DevProgress.StartRunFromHub(out string r), r);
        }
        else
        {
            if (DevGui.MutBtn("Koşuyu sıfırla")) DevGui.Result(DevStory.ResetRun(out string r), r);
            if (DevGui.MutBtn("Ortak bölümü rota verisinden kur")) DevGui.Result(DevStory.ApplyCommonSection(out string r2), r2);
        }
        GUILayout.EndHorizontal();

        if (run != null)
        {
            GUILayout.BeginHorizontal();
            string big = !HeroFormState.HasChosen ? "Büyük Şeytan sonrası: form seçim ekranını aç (geri alınamaz)" : "Büyük Şeytan sonrası: rotayı başlat";
            if (DevGui.MutBtn(big)) DevGui.Result(DevStory.RunBigBossFlow(out string r), r);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (DevGui.MutBtn("İkinci seçim panelini aç (gerçek)")) DevGui.Result(DevStory.OpenSecondChoicePanel(out string r), r);
            if (DevGui.MutBtn("Öldür (Decide)")) DevGui.Result(DevStory.DecideSecondChoice(true, out string r2), r2);
            if (DevGui.MutBtn("Bırak (Decide)")) DevGui.Result(DevStory.DecideSecondChoice(false, out string r3), r3);
            GUILayout.EndHorizontal();
            DevGui.Note("Panel ve Decide aynı yoldur (RouteFlow.Decide): seçim + kalan odalar (öldür: öbür ebeveyn + son boss; bırak: son boss).");

            DevGui.Sec("Odaya atla (plan; roomsCleared + Gameplay yüklenir)");
            List<RoomSO> plan = DevStory.PlannedRooms();
            roomScroll = GUILayout.BeginScrollView(roomScroll, GUILayout.Height(Mathf.Min(220f, 26f * plan.Count + 8f)));
            for (int i = 0; i < plan.Count; i++)
            {
                GUILayout.BeginHorizontal();
                string mark = i < run.roomsCleared ? "✓ " : i == run.roomsCleared ? "▶ " : "   ";
                GUILayout.Label(mark + (i + 1) + ". " + (plan[i] != null ? plan[i].name : "?") + "  " + DevStory.RoleOf(plan[i]), DevGui.Small);
                if (DevGui.MutBtn("Atla", 50)) DevGui.Result(DevStory.JumpToRoom(i, out string r), r);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
        }

        DevGui.Sec("Dört son: gerçek durumu hazırla ve son boss odasına git");
        DevGui.Note("Form + rota + ikinci seçim gerçek yoldan yazılır, sonra son boss odasına atlanır. Boss yenilince son, oyunun akışıyla gelir: son paneli → koşu sonu (EndRun) → IliskiService sonu kaydeder. Koşu başka formla/seçimle ilerlediyse önce sıfırlanır.");
        foreach (string key in IliskiRules.EndingKeys)
        {
            string[] p = key.Split('|');
            TempoBladeForm f = p[0] == "Demon" ? TempoBladeForm.Demon : TempoBladeForm.Human;
            bool kill = p[1] == "KillOther";
            GUILayout.BeginHorizontal();
            GUILayout.Label(EndingName(key), DevGui.Body, GUILayout.Width(150));
            if (DevGui.MutBtn("Hazırla ve son boss'a git", 190)) DevGui.Result(DevStory.PrepareEnding(f, kill, out string r), r);
            if (DevGui.Btn("Görsel önizleme", 130)) DevGui.Result(DevStory.PreviewEnding(f, kill, out string r2), r2);
            GUILayout.EndHorizontal();
        }

        // ── GORSEL ONIZLEME ──
        DevGui.Sec("GÖRSEL ÖNİZLEME (durum değişmez)");
        DevGui.Note("Panel, rota verisindeki metinle açılır; kapanınca hiçbir şey yazılmaz. Seçim panelindeki seçim uygulanmaz.");
        foreach (TempoBladeForm f in new[] { TempoBladeForm.Human, TempoBladeForm.Demon })
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(f == TempoBladeForm.Human ? "İnsan rotası" : "İblis rotası", DevGui.Body, GUILayout.Width(110));
            if (DevGui.Btn("İkinci seçim paneli")) DevGui.Result(DevStory.PreviewSecondChoice(f, out string r), r);
            if (DevGui.Btn("Son boss girişi")) DevGui.Result(DevStory.PreviewFinalIntro(f, out string r2), r2);
            GUILayout.EndHorizontal();
        }
        DevGui.Note("Form seçim ekranının önizlemesi yok: FormChoiceUI seçimi doğrudan kayda yazar (önizlemeye uygun yolu yok). Gerçek ekran yukarıda.");
    }

    // ───────────────────────── iliskiler ─────────────────────────

    private void DrawRelations()
    {
        IliskiSaveState all = IliskiService.Data;
        if (all == null) { DevGui.Note("İlişki kaydı yok."); return; }
        int day = IliskiService.DayIndex;
        DevGui.BeginBox();
        DevGui.Row("Gün", IliskiRules.DisplayDay(day) + " (dayIndex " + day + ")");
        DevGui.Row("Romantizm", all.romance.Length > 0 ? NpcIds.DisplayName(all.romance) : "yok");
        DevGui.Row("Kahraman adı", all.heroName.Length > 0 ? all.heroName + (all.nameWrittenDay >= 0 ? " (kayda yazıldı, gün " + IliskiRules.DisplayDay(all.nameWrittenDay) + ")" : "") : "henüz bilinmiyor");
        DevGui.Row("Ölüm", all.totalDeaths + " · Ebe yorgun: " + (IliskiRules.EbeTired(all.deathDays, day) ? "evet" : "hayır"));
        DevGui.Row("Pervaz / formlar / dizeler", "pervaz " + all.doorframeChoice + " · form " + all.formsLearned + "/" + IliskiRules.FormCount
                                              + " · dize " + all.versesRecovered + "/" + IliskiRules.VerseCount);
        DevGui.EndBox();

        npcSel = DevGui.Tabs(npcSel, System.Array.ConvertAll<string, string>(NpcIds.All, NpcIds.DisplayName));
        string id = NpcIds.All[Mathf.Clamp(npcSel, 0, NpcIds.All.Length - 1)];
        NpcBondState s = all.Get(id);
        DevGui.BeginBox();
        BondTier nextTier = (BondTier)Mathf.Min((int)BondTier.Baglilik, s.tier + 1);
        IliskiRules.GateMet(s, out string gate);
        DevGui.Row("Kademe / bağ", s.Tier + " · bağ " + s.bond + " / tavan " + IliskiRules.Cap(s) + " · yol " + (BondPath)s.path);
        DevGui.Row("Sonraki kademe", s.tier >= (int)BondTier.Baglilik ? "en üst" : nextTier + " (eşik " + IliskiRules.Threshold(nextTier) + ", kapı anısı "
                                     + (gate ?? "—") + (IliskiRules.GateMet(s, out _) ? " ✓" : " ✗") + ") · hazır: " + (IliskiRules.TierReady(s) ? "evet" : "hayır"));
        DevGui.Row("Kırgınlık", s.Grudging ? s.grudge + " (gün " + IliskiRules.DisplayDay(s.grudgeDay) + ")" : "yok");
        DevGui.Row("Kırgınlık sayısı", "ömür " + s.grudgeCount + " · romantik " + s.romanceGrudgeCount);
        DevGui.Row("Görev", "adım " + s.questStep + "/3 · son adım hazır: " + (s.finaleReady ? "evet" : "hayır"));
        DevGui.Row("Sözler", s.promises.Count == 0 ? "yok" : string.Join(", ", s.promises));
        DevGui.Row("Sırada (sonraki: " + (IliskiRules.NextPending(s) ?? "gündelik") + ")", s.pending.Count == 0 ? "yok" : string.Join(", ", s.pending));
        DevGui.Row("Görülen", s.seen.Count == 0 ? "yok" : string.Join(", ", s.seen));
        var mem = new System.Text.StringBuilder();
        for (int i = Mathf.Max(0, s.memories.Count - 8); i < s.memories.Count; i++)
        {
            NpcMemory m = s.memories[i];
            mem.Append(m.kind).Append(m.permanent ? "*" : "").Append(" g").Append(IliskiRules.DisplayDay(m.day)).Append(m.context.Length > 0 ? " (" + m.context + ")" : "").Append("  ");
        }
        DevGui.Row("Son anılar (" + s.memories.Count + ")", mem.Length > 0 ? mem.ToString() : "yok");
        DevGui.EndBox();

        DevGui.Sec("Gerçek değişiklik (ilişki kuralları; test oturumu)");
        GUILayout.BeginHorizontal();
        foreach (int amt in new[] { 5, 10, -5 })
            if (DevGui.MutBtn("Bağ " + (amt > 0 ? "+" : "") + amt, 70) && DevStory.Rel(out IliskiSaveState a1, out _))
            {
                int applied = IliskiRules.AddBond(a1.Get(id), amt);
                DevStory.Changed(NpcIds.DisplayName(id) + " bağ " + amt + " (uygulanan " + applied + ")");
                if (applied == 0) DevGui.Refuse("Uygulanmadı: kademe tavanı/tabanı ya da kırgınlık (artış gelmez).");
            }
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Kademe sahnesini sıraya koy") && DevStory.Rel(out IliskiSaveState a2, out _))
        {
            string q = IliskiRules.QueueTierSceneIfReady(a2.Get(id));
            if (q != null) DevStory.Changed(NpcIds.DisplayName(id) + " sıraya: " + q); else DevGui.Refuse("Kademe hazır değil (bağ eşiği, kapı anısı ya da kırgınlık).");
        }
        if (DevGui.MutBtn("Kademe sahnesini tamamla") && DevStory.Rel(out IliskiSaveState a3, out _))
        {
            NpcBondState t = a3.Get(id);
            string scene = IliskiRules.TierSceneId((BondTier)Mathf.Min((int)BondTier.Baglilik, t.tier + 1));
            if (IliskiRules.CompleteTierScene(t, IliskiService.DayIndex)) { IliskiRules.MarkSeen(t, scene); DevStory.Changed(NpcIds.DisplayName(id) + " kademe → " + t.Tier); }
            else DevGui.Refuse("Kademe hazır değil.");
        }
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label("Anı türü:", DevGui.Small, GUILayout.Width(64));
        if (DevGui.Btn("◀", 26)) memKindSel = (memKindSel + MemKinds.Length - 1) % MemKinds.Length;
        GUILayout.Label(MemKinds[memKindSel], DevGui.Body, GUILayout.Width(150));
        if (DevGui.Btn("▶", 26)) memKindSel = (memKindSel + 1) % MemKinds.Length;
        GUILayout.EndHorizontal();
        if (DevGui.MutBtn("Anıyı ekle (IliskiRules.Remember)") && DevStory.Rel(out IliskiSaveState a4, out _))
        {
            IliskiRules.Remember(a4.Get(id), MemKinds[memKindSel], IliskiService.DayIndex, context: "devmode");
            DevStory.Changed(NpcIds.DisplayName(id) + " anı: " + MemKinds[memKindSel]);
        }

        GUILayout.BeginHorizontal();
        GUILayout.Label("Kırgınlık nedeni:", DevGui.Small, GUILayout.Width(110));
        grudgeText = GUILayout.TextField(grudgeText, DevGui.Field, GUILayout.Width(150));
        if (DevGui.MutBtn("Kırgınlık başlat") && DevStory.Rel(out IliskiSaveState a5, out _))
        {
            if (IliskiRules.StartGrudge(a5.Get(id), grudgeText.Trim(), IliskiService.DayIndex)) DevStory.Changed(NpcIds.DisplayName(id) + " kırgın: " + grudgeText);
            else DevGui.Refuse("Başlamadı (Ebe kırılmaz, zaten kırgın ya da neden boş).");
        }
        if (DevGui.MutBtn("Barış") && DevStory.Rel(out IliskiSaveState a6, out _))
        {
            if (IliskiRules.Forgive(a6, a6.Get(id), IliskiService.DayIndex, out bool breakup)) DevStory.Changed(NpcIds.DisplayName(id) + " barıştı" + (breakup ? " (romantik ayrılık)" : ""));
            else DevGui.Refuse("Kırgınlık yok.");
        }
        GUILayout.EndHorizontal();

        if (NpcIds.IsRomanceCandidate(id))
        {
            GUILayout.BeginHorizontal();
            if (DevGui.MutBtn("Romantizm seç") && DevStory.Rel(out IliskiSaveState a7, out _))
            {
                if (IliskiRules.ChooseRomance(a7, a7.Get(id))) DevStory.Changed(NpcIds.DisplayName(id) + " romantizm");
                else DevGui.Refuse("Seçilemez (Güven altı, başka romantizm ya da bir kez bitmiş).");
            }
            if (DevGui.MutBtn("Dostluk") && DevStory.Rel(out IliskiSaveState a8, out _)) { IliskiRules.ChooseFriendship(a8.Get(id)); DevStory.Changed(NpcIds.DisplayName(id) + " dostluk"); }
            if (DevGui.MutBtn("Romantizmi bitir (geri alınamaz)") && DevStory.Rel(out IliskiSaveState a9, out _)) { IliskiRules.EndRomance(a9, a9.Get(id)); DevStory.Changed(NpcIds.DisplayName(id) + " romantizm bitti"); }
            GUILayout.EndHorizontal();
        }

        if (s.pending.Count > 0)
        {
            DevGui.Sec("Sıradaki konuşmalar");
            foreach (string pend in new List<string>(s.pending))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label(pend, DevGui.Small);
                if (DevGui.MutBtn("Görüldü say", 100) && DevStory.Rel(out IliskiSaveState a10, out _)) { IliskiRules.MarkSeen(a10.Get(id), pend); DevStory.Changed(NpcIds.DisplayName(id) + " görüldü: " + pend); }
                GUILayout.EndHorizontal();
            }
            DevGui.Note("“Görüldü say” konuşmayı oynatmaz; etkileri (diyalog seçenekleri) uygulanmaz. Etki için aşağıdaki diyalog etkisi alanını kullan.");
        }

        DevGui.Sec("Diyalog etkisi uygula (oyunun etki dili: DialogueEffects)");
        GUILayout.BeginHorizontal();
        effectText = GUILayout.TextField(effectText, DevGui.Field, GUILayout.Width(220));
        if (DevGui.MutBtn("Uygula")) DevGui.Result(DevStory.ApplyEffect(id, effectText, out string r), r);
        GUILayout.EndHorizontal();
        DevGui.Note("Örnek: bag5 · gorev:1 · kirgin:neden · bayrak:ad · ani:koruma · soz:x · romantizm · dostluk · veda · ad-yaz · pervaz:cek · pervaz:birak · sonra:altin:x");
    }

    // ───────────────────────── yoldaslar ─────────────────────────

    private void DrawCompanions()
    {
        IliskiSaveState all = IliskiService.Data;
        if (all == null) { DevGui.Note("İlişki kaydı yok."); return; }
        int day = IliskiService.DayIndex;
        CompanionRunState run = IliskiService.Run;
        DevGui.Sec("Bu koşu (IliskiService.Run)");
        DevGui.Row("Çağrı hakkı", run.callsUsed + " / " + run.callsAllowed + " (kayda göre " + CompanionRules.CallsPerRun(all) + ")");
        DevGui.Row("Sıradaki / odadaki", (run.pendingCall.Length > 0 ? run.pendingCall : "—") + " / " + (run.activeCompanion.Length > 0 ? run.activeCompanion : "—")
                                         + " · sahada doğan: " + (run.roomCompanion.Length > 0 ? run.roomCompanion : "—"));
        DevGui.Row("Sayaçlar", "birlikte oda " + run.roomsTogether + " · koruma " + run.guardsThisRun + " · kurtarma " + run.savesThisRun + " · bağ " + run.bondThisRun);

        foreach (string id in NpcIds.Companions)
        {
            NpcBondState s = all.Get(id);
            int lv = CompanionRules.Level(s);
            DevGui.BeginBox();
            GUILayout.Label(NpcIds.DisplayName(id) + " · " + CompanionRules.RoleOf(id), DevGui.Section);
            DevGui.Row("Durum", (s.unlocked ? "açık" : "kapalı (" + UnlockRule(id) + ")") + " · " + (CompanionRules.Available(s, day) ? "çağrılabilir" : "çağrılamaz")
                               + (CompanionRules.IsInjured(s, day) ? " · yaralı " + CompanionRules.InjuredDaysLeft(s, day) + " gün" : ""));
            DevGui.Row("Seviye", lv + "/" + CompanionRules.MaxLevel + " · XP " + s.companionXp.ToString("0.##") + (lv < CompanionRules.MaxLevel ? " / " + CompanionRules.LevelXp[lv] : "")
                               + " · 2. hamle " + (CompanionRules.SecondMoveUnlocked(s) ? "✓" : "✗") + " · imza " + (CompanionRules.SignatureUnlocked(s) ? "✓" : "✗"));
            DevGui.Row("Düşüş", "son günler " + string.Join(",", s.fallDays) + " · art arda " + s.fallStreak);
            GUILayout.BeginHorizontal();
            if (DevGui.MutBtn("XP +1", 60) && DevStory.Rel(out IliskiSaveState a, out _)) { CompanionRules.AddXp(a.Get(id), 1f); DevStory.Changed(NpcIds.DisplayName(id) + " yoldaş XP +1"); }
            if (DevGui.MutBtn("XP +5", 60) && DevStory.Rel(out IliskiSaveState b, out _)) { CompanionRules.AddXp(b.Get(id), 5f); DevStory.Changed(NpcIds.DisplayName(id) + " yoldaş XP +5"); }
            if (!s.unlocked && DevGui.MutBtn("Aç (kayıt alanı)", 120) && DevStory.Rel(out IliskiSaveState c, out _))
            { c.Get(id).unlocked = true; DevStory.Changed(NpcIds.DisplayName(id) + " açıldı (doğrudan unlocked; açılış olayı tetiklenmedi)"); }
            if (CompanionRules.IsInjured(s, day) && DevGui.MutBtn("Yarayı kaldır", 110) && DevStory.Rel(out IliskiSaveState e, out _))
            { e.Get(id).injuredThroughDay = -1; DevStory.Changed(NpcIds.DisplayName(id) + " yarası kaldırıldı (doğrudan alan)"); }
            if (DevGui.MutBtn("Sonraki odaya çağır", 150))
            {
                if (!DevSession.Mutable(out string why)) DevGui.Refuse(why);
                else if (!CompanionRules.Available(s, day)) DevGui.Refuse("Çağrılamaz (kapalı ya da yaralı).");
                else if (!run.CanCall) DevGui.Refuse("Bu koşunun çağrı hakkı bitti.");
                else { run.pendingCall = id; DevStory.Changed(NpcIds.DisplayName(id) + " sonraki odaya çağrıldı (kapı kartının yazdığı alan: pendingCall)"); }
            }
            GUILayout.EndHorizontal();
            DevGui.EndBox();
        }
        DevGui.Note("“Aç” ve “Yarayı kaldır” kayıttaki alanı doğrudan yazar; oyunda bunları yazan olay (açılış koşulu, gün geçişi) tetiklenmez. Seviye ve XP kuralı CompanionRules'tan.");
    }

    private static string UnlockRule(string id)
    {
        switch (id)
        {
            case NpcIds.Elyra: return "koşuda " + IliskiDirector.ElyraDiscoveryRooms + " oda temizlenince";
            case NpcIds.Lilith: return "form seçilince";
            case NpcIds.Ozan: return "Hub'a " + (IliskiDirector.OzanArrivalDayIndex + 1) + ". gün girişinde";
            default: return "—";
        }
    }

    // ───────────────────────── hikaye olaylari ─────────────────────────

    private void DrawStory()
    {
        IliskiSaveState all = IliskiService.Data;
        if (all == null) { DevGui.Note("İlişki kaydı yok."); return; }
        DevGui.Sec("Hikâye bayrakları (SaveData.iliski.flags)");
        GUILayout.Label(all.flags.Count == 0 ? "yok" : string.Join("  ·  ", all.flags), DevGui.Small);

        DevGui.Sec("Bekleyen konuşmalar (NPC başına sıradaki)");
        foreach (string id in NpcIds.All)
        {
            NpcBondState s = all.Get(id);
            DevGui.Row(NpcIds.DisplayName(id), (IliskiRules.NextPending(s) ?? "gündelik") + (s.pending.Count > 1 ? "  (+" + (s.pending.Count - 1) + ")" : ""));
        }
        if (IliskiService.Log.Count > 0)
        {
            DevGui.Sec("Son sıraya girenler (IliskiService.Log)");
            int from = Mathf.Max(0, IliskiService.Log.Count - 10);
            GUILayout.Label(string.Join("  ·  ", IliskiService.Log.GetRange(from, IliskiService.Log.Count - from)), DevGui.Small);
        }

        DevGui.Sec("Hikâye olayını tetikle (gerçek olay yolu: HikayeOlaylari.Raise; test oturumu)");
        GUILayout.BeginHorizontal();
        GUILayout.Label("Argüman:", DevGui.Small, GUILayout.Width(64));
        storyArg = GUILayout.TextField(storyArg, DevGui.Field, GUILayout.Width(200));
        GUILayout.EndHorizontal();
        DevGui.Note("Argüman: ad-soylendi → ad (boşsa “" + HikayeAdlari.Kahraman + "”), boss-yenildi → boss anahtarı, son-goruldu → Human|KillOther gibi son anahtarı.");
        string[][] events =
        {
            new[] { HikayeOlaylari.AdSoylendi, "Ad söylendi (Ebe)" },
            new[] { HikayeOlaylari.SovalyeYenildi, "Şövalye yenildi (Silahtar)" },
            new[] { HikayeOlaylari.EmirKagidi, "Emir kâğıdı (Lilith)" },
            new[] { HikayeOlaylari.HeroineFaz3Goruldu, "Heroine faz 3 (Ayaz)" },
            new[] { HikayeOlaylari.HeroinePenceredeOldu, "Heroine Pencere'de öldü" },
            new[] { HikayeOlaylari.DemonKingOldu, "Demon King öldü" },
            new[] { HikayeOlaylari.HeroineOldu, "Heroine öldü" },
            new[] { HikayeOlaylari.AnneninKilici, "Annenin Kılıcı" },
            new[] { HikayeOlaylari.BossYenildi, "Boss yenildi (Ozan dizesi)" },
            new[] { HikayeOlaylari.SonGoruldu, "Son görüldü" },
        };
        for (int i = 0; i < events.Length; i += 2)
        {
            GUILayout.BeginHorizontal();
            for (int j = i; j < Mathf.Min(i + 2, events.Length); j++)
            {
                string ev = events[j][0];
                if (DevGui.MutBtn(events[j][1], 300))
                {
                    string arg = storyArg.Trim();
                    if (ev == HikayeOlaylari.AdSoylendi && arg.Length == 0) arg = HikayeAdlari.Kahraman;
                    if ((ev == HikayeOlaylari.BossYenildi || ev == HikayeOlaylari.SonGoruldu) && arg.Length == 0) { DevGui.Refuse("Bu olay argüman ister."); continue; }
                    DevGui.Result(DevStory.RaiseStory(ev, arg, out string r), r);
                }
            }
            GUILayout.EndHorizontal();
        }
        DevGui.Note("“Son görüldü” olay yolundan gelince Ozan'ın son boss odasında bulunduğu bilgisi taşınmaz (oyunda da öyle; bkz. IliskiService.RunCompleted).");
    }

    // ───────────────────────── Elyra gorevi ─────────────────────────

    private void DrawElyra()
    {
        IliskiSaveState all = IliskiService.Data;
        if (all == null) { DevGui.Note("İlişki kaydı yok."); return; }
        NpcBondState elyra = all.Get(NpcIds.Elyra);
        RunManager run = RunManager.Instance;
        int slot = ElyraMahalle.Slot(run);
        DevGui.BeginBox();
        DevGui.Row("Görev açık", (ElyraMahalleRules.QuestOpen(all) ? "evet" : "hayır") + " (adım " + elyra.questStep + ", bayrak '" + ElyraMahalleRules.DoneFlag + "' " + (all.HasFlag(ElyraMahalleRules.DoneFlag) ? "var" : "yok") + ")");
        DevGui.Row("Elyra", (elyra.unlocked ? "açık" : "kapalı") + " · " + (CompanionRules.Available(elyra, IliskiService.DayIndex) ? "çağrılabilir" : "çağrılamaz") + " · kademe " + elyra.Tier);
        DevGui.Row("Harita parçası", all.HasFlag("harita-parcasi") ? "alındı" : "yok");
        DevGui.Row("Görev odası verisi", ElyraMahalle.Room != null ? ElyraMahalle.Room.name : "YOK (Resources/" + ElyraMahalleRules.ResourcePath + ")");
        DevGui.Row("Görev yuvası", slot >= 0 ? (slot + 1) + ". oda" : "yok (bu koşunun ortak bölümünde uygun savaş odası yok ya da koşu yok)");
        DevGui.Row("Son kapı kararı", ElyraMahalle.LastBlock + " · yuva " + ElyraMahalle.LastSlot + (ElyraMahalle.OfferedDoor != null ? " · işaretli kapı: " + ElyraMahalle.OfferedDoor.name : ""));
        if (run != null) DevGui.Row("Sapma", run.DetourRoom != null ? (run.DetourIndex + 1) + ". oda → " + run.DetourRoom.name : "yok");
        if (ElyraMahalle.Events.Count > 0) DevGui.Row("Olay izi", string.Join(", ", ElyraMahalle.Events));
        DevGui.EndBox();

        DevGui.Sec("Gerçek geçiş (test oturumu)");
        GUILayout.BeginHorizontal();
        if (elyra.questStep < 1 && DevGui.MutBtn("Görev adım 1 (etki gorev:1)")) DevGui.Result(DevStory.ApplyEffect(NpcIds.Elyra, "gorev:1", out string r), r);
        if (!elyra.unlocked && DevGui.MutBtn("Elyra'yı aç (kayıt alanı)") && DevStory.Rel(out IliskiSaveState a, out _))
        { a.Get(NpcIds.Elyra).unlocked = true; DevStory.Changed("Elyra açıldı (doğrudan unlocked)"); }
        GUILayout.EndHorizontal();
        if (run != null && slot >= 1)
        {
            if (DevGui.MutBtn("Görev yuvasından önceki odaya atla (" + slot + ". oda)"))
                DevGui.Result(DevStory.JumpToRoom(slot - 1, out string r2), r2);
            DevGui.Note("O oda temizlenince kapılar dağıtılırken görev kapısı kararı oyunun kuralıyla verilir (ElyraMahalle.OfferDoor). Kapıdan geçince Elyra çağrılır ve görev odası oynar.");
        }
        else DevGui.Note(run == null ? "Koşu yok: önce Hub'dan koşu başlat." : "Bu koşuda görev yuvası yok.");
    }
}
#endif
