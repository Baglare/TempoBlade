#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Developer Mode kategorisi: Bosslar. Boss ve mini boss katalogu (kendi odalariyla), canli boss incelemesi (faz, faz
/// tetikleri, can, savunma durumu, senaryolu ara, senaryoya ozgu sayaclar, ayna boss'un Savas Okuyucu raporu), gercek faz
/// gecisi / faz atlama / hamle kesme / senaryo olumu, Dokuz Ay - Bes Yuk - Pencere zincirleri ve Reddedilen Yari rota
/// bolumu. Gercek zincir yalniz boss'un kendi faz gecisinden tetiklenir; onizleme ayrica etiketlidir.
/// </summary>
public sealed class DevBossesCategory : DevCategory
{
    public override string Title => "Bosslar";

    private int tab;
    private string filter = "";
    private Vector2 scroll, inspScroll;
    private int sel = -1;
    private int targetPhase = 1;
    private bool drawArena = true;
    private bool showIntroPreview;
    private readonly List<DevCatalog.EnemyEntry> bosses = new List<DevCatalog.EnemyEntry>();
    private int catalogVersion = -1;

    public override void Draw()
    {
        DevGui.Title("Bosslar");
        tab = DevGui.Tabs(tab, "Canlı boss", "Katalog", "Zincirler", "Reddedilen Yarı");
        switch (tab)
        {
            case 0: DrawLive(); break;
            case 1: DrawCatalog(); break;
            case 2: DrawChains(); break;
            default: DrawRoute(); break;
        }
    }

    private void DrawCatalog()
    {
        DevCatalog.EnsureBuilt();
        if (catalogVersion != DevCatalog.Version)
        {
            catalogVersion = DevCatalog.Version;
            bosses.Clear();
            foreach (DevCatalog.EnemyEntry e in DevCatalog.Enemies)
                if (e.kind == DevCatalog.Kind.Boss || e.kind == DevCatalog.Kind.MiniBoss) bosses.Add(e);
        }
        DevGui.Sec("Boss ve mini boss (" + bosses.Count + ")");
        sel = DevGui.Picker(bosses, e => e.Label, ref filter, ref scroll, sel, 180f);
        if (sel < 0 || sel >= bosses.Count) return;
        DevCatalog.EnemyEntry b = bosses[sel];
        BossProfileSO p = b.so.bossProfile;
        DevGui.Row("Profil", p != null ? p.displayName + " · senaryo " + p.v3Script + (p.isMirror ? " · ayna (" + p.mirrorForm + ")" : "") : "profil yok (eski boss verisi)");
        if (p != null && p.HasV3Phases)
            for (int i = 0; i < p.v3Phases.Count; i++)
                if (p.v3Phases[i] != null)
                    DevGui.Row((i + 1) + ". faz", p.v3Phases[i].name + " · tetik " + p.v3Phases[i].trigger + (p.v3Phases[i].healthBelow > 0f ? " · can < %" + (p.v3Phases[i].healthBelow * 100f).ToString("0") : "") + (string.IsNullOrEmpty(p.v3Phases[i].arena) ? "" : " · arena " + p.v3Phases[i].arena));
        foreach (RoomSO r in b.rooms)
            if (DevGui.MutBtn("Odayı başlat: " + r.name)) DevGui.Result(DevEncounter.StartRoom(r, null, 0, out string why), why);
        if (b.rooms.Count == 0) DevGui.Note("Bu tür hiçbir odanın dalgasında yok.");
        DevGui.Note("Boss odaları gerçek akışla kurulur; ebeveyn boss odalarında ilk dalga yardımcılardır, boss ikinci dalgada gelir.");
    }

    private void DrawLive()
    {
        EnemyBoss b = DevBossControl.LivingBoss();
        if (b == null) { DevGui.Note("Sahnede canlı boss yok. Katalog sekmesinden bir boss odası başlat."); return; }
        DevGui.Sec(DevEnemyProbe.Name(b) + (b.Profile != null ? " · " + b.Profile.displayName : ""));
        List<BossPhaseSpec> phases = DevBossControl.Phases(b);
        inspScroll = GUILayout.BeginScrollView(inspScroll, GUILayout.Height(320));
        DevGui.Row("Faz", (b.PhaseIndex + 1) + " / " + b.PhaseCount + " · " + DevBossControl.PhaseName(b, b.PhaseIndex));
        if (phases != null)
            for (int i = 0; i < phases.Count; i++)
                DevGui.Row("  " + (i + 1) + ". faz" + (i == b.PhaseIndex ? " (şimdi)" : ""), DevBossControl.PhaseName(b, i) + " · " + DevBossControl.TriggerLabel(phases[i]));
        else DevGui.Row("Faz tetikleri", "Ölçülemedi: faz listesi okunamadı");
        DevGui.Row("Can", b.BossHealth.ToString("0") + " / " + b.BossMaxHealth.ToString("0") + " (%" + (b.BossHealth01 * 100f).ToString("0") + ")");
        DevGui.Row("Savunma", b.DefenseState.ToString());
        DevGui.Row("AI", DevEnemyProbe.StateLabel(b.BrainStateNow) + " · hamle " + (b.MoveNow != null ? b.MoveNow.id : "yok") + (b.InMoveSequence ? " · dizide" : "") + (b.IsFree ? " · serbest" : ""));
        DevGui.Row("Senaryolu ara", b.IsInScriptedPause ? "EVET (hasar yok sayılır)" : "hayır");
        DevGui.Row("Tehdit", DevEnemyProbe.ThreatLine(b.CurrentThreatId));
        DevGui.Row("Canlı mermi", b.LiveBolts.ToString());
        if (!string.IsNullOrEmpty(b.LastSaidLine)) DevGui.Row("Son replik", b.LastSaidLine);
        DevGui.Row("Arena sahnesi", BossArena.CurrentScene != null ? BossArena.CurrentScene.ToString() : "yok");
        if (DevForced.IsForced(b, out string forced)) DevGui.Row("ZORLANMIŞ", forced);
        GUILayout.Label(DevBossControl.ScriptState(b), DevGui.Mono);
        if (b.Profile != null && b.Profile.isMirror) DevGui.Row("Savaş Okuyucu", DevBossControl.MirrorReport());
        DevGui.Note("Hamleler:");
        GUILayout.Label(DevEnemyProbe.MoveTable(b, 14), DevGui.Mono);
        GUILayout.EndScrollView();

        DevGui.Sec("Kontroller (ZORLANMIŞ olarak işaretlenir)");
        int count = phases != null ? phases.Count : b.PhaseCount;
        if (count > 1)
        {
            targetPhase = Mathf.Clamp(targetPhase, 1, count - 1);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Hedef faz", DevGui.Small, GUILayout.Width(70));
            var names = new string[count - 1];
            for (int i = 1; i < count; i++) names[i - 1] = (i + 1).ToString();
            targetPhase = DevGui.Tabs(targetPhase - 1, names) + 1;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (DevGui.MutBtn("Gerçek faz geçişi", 170)) DevGui.Result(DevBossControl.ForcePhaseReal(b, targetPhase, out string r1), r1);
            if (DevGui.MutBtn("Fazı atla (geçişsiz)", 170)) DevGui.Result(DevBossControl.SkipToPhase(b, targetPhase, out string r2), r2);
            GUILayout.EndHorizontal();
            DevGui.Note("Gerçek faz geçişi: can, boss'un TakeDamage yolundan eşiğin altına indirilir; boss kendi geçiş arasını, senaryo kancasını (arena değişimi, saniye anı, faz 3 zinciri) çalıştırır. Fazı atla: SkipToPhase; geçiş arası ve senaryo kancası ÇALIŞMAZ.");
        }
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Hamleyi kes", 130)) DevGui.Result(DevBossControl.CutMove(b, out string r3), r3);
        if (DevGui.MutBtn("Senaryo ölümü", 130)) DevGui.Result(DevBossControl.KillByScript(b, out string r4), r4);
        if (DevGui.MutBtn("Doğal davranışa bırak", 180))
        {
            if (DevForced.IsForced(b, out _)) DevForced.Release(b);
            else DevGui.Refuse("Bu boss'ta zorlama kaydı yok.");
        }
        GUILayout.EndHorizontal();
        DevGui.Note("Faz geçişi geri alınamaz; 'Doğal davranışa bırak' yalnız zorlama kaydını kapatır, boss geçtiği fazda doğal davranmaya devam eder. Senaryo ölümü normal ölüm yolundan geçer (ödül, oda akışı, ebeveyn seçimi).");
        drawArena = DevGui.Check(drawArena, "Arena çizimleri (çember, çapalar, koridor, halk, zemin)");
    }

    private void DrawChains()
    {
        DevGui.Sec("Faz 3 zincirleri");
        DevGui.Note("Dokuz Ay (Heroine) ve Beş Yük (DemonKing) ebeveynin 3. fazına gerçek geçişte senaryo kancasından başlar ve Pencere'yi açar. Burada yalnız gerçek yol tetiklenir: boss 3. faza can eşiği yolundan götürülür. Pencere'yi doğrudan açan açık API yok (korumalı); zincirin sonunda kendiliğinden açılır.");
        EnemyBoss b = DevBossControl.LivingBoss();
        string chain = DevBossControl.ChainName(b);
        if (b == null || chain == null) { DevGui.Note("Sahnede zincirli boss yok (Heroine / DemonKing)."); RoomButtons(); return; }
        DevGui.Row("Boss", DevEnemyProbe.Name(b) + " · " + chain);
        if (b.Script is ParentScript p)
        {
            DevGui.Row("Zincir", p.ChainRunning ? "SÜRÜYOR (" + (Time.time - p.ChainStartedAt).ToString("0.0") + " sn)" : p.ChainDone ? "bitti" : "başlamadı");
            DevGui.Row("Pencere", p.Window.Phase + (p.Window.Open ? " · açık, kalan " + Mathf.Max(0f, p.Window.WindowEnd - Time.time).ToString("0.0") + " sn · ağır darbe " + p.Window.HeavyHits : "") + " · sonuç " + p.Window.Outcome);
            if (!string.IsNullOrEmpty(p.OpeningLine)) DevGui.Row("Açılış", p.OpeningLine);
            if (!string.IsNullOrEmpty(p.LastMomentLine)) DevGui.Row("Son an", p.LastMomentLine);
            if (b.PhaseIndex < 2 && DevGui.MutBtn("Zinciri gerçek yoldan başlat (3. faza geçiş)")) DevGui.Result(DevBossControl.ForcePhaseReal(b, 2, out string r), r);
        }
        GUILayout.Label(DevBossControl.ScriptState(b), DevGui.Mono);
    }

    private void RoomButtons()
    {
        RouteChapterSO ch = RouteFlow.Chapter;
        if (ch == null) { DevGui.Note("RouteChapter yüklenemedi."); return; }
        foreach (RouteDefinition d in new[] { ch.human, ch.demon })
        {
            if (d == null) continue;
            if (d.parentBossRoom != null && DevGui.MutBtn("Ebeveyn odasını başlat: " + d.parentBossRoom.name))
                DevGui.Result(DevEncounter.StartRoom(d.parentBossRoom, null, 0, out string w), w);
        }
    }

    private void DrawRoute()
    {
        DevGui.Sec("Reddedilen Yarı (son bölüm)");
        DevGui.Note("Son boss reddedilen formun aynasıdır (Room_Final_*). Rota: ilk ebeveyn → Pencere sonucu → ikinci seçim (öbür ebeveyn / bırak) → son boss. Ayna boss, Savaş Okuyucu raporundaki eğilimlere karşı hamle seçer.");
        RouteChapterSO ch = RouteFlow.Chapter;
        RunManager run = RunManager.Instance;
        RouteDefinition cur = RouteFlow.CurrentRoute;
        DevGui.Row("Form", HeroFormState.Current.ToString());
        DevGui.Row("Şimdiki rota", cur != null ? (cur == ch.human ? "insan" : "şeytan") : "yok (form seçilmedi)");
        if (run != null)
        {
            DevGui.Row("İkinci seçim", run.routeSecondChoice.ToString());
            DevGui.Row("Ebeveyn kaydı", "ilk " + run.parentRecord.firstParent + " · öbür " + run.parentRecord.otherParent + " · halkın arkasında " + run.parentRecord.hidBehindPeople + " · anılan an " + run.parentRecord.namedMoments);
        }
        DevGui.Row("Savaş Okuyucu", DevBossControl.MirrorReport());
        if (ch == null) return;
        foreach (RouteDefinition d in new[] { ch.human, ch.demon })
        {
            if (d == null) continue;
            DevGui.Sec((d == ch.human ? "İnsan" : "Şeytan") + " rotası");
            if (d.parentBossRoom != null && DevGui.MutBtn("Ebeveyn: " + d.parentBossRoom.name)) DevGui.Result(DevEncounter.StartRoom(d.parentBossRoom, null, 0, out string a), a);
            if (d.otherParentBossRoom != null && d.otherParentBossRoom != d.parentBossRoom && DevGui.MutBtn("Öbür ebeveyn: " + d.otherParentBossRoom.name)) DevGui.Result(DevEncounter.StartRoom(d.otherParentBossRoom, null, 0, out string b), b);
            if (d.finalBossRoom != null && DevGui.MutBtn("Son boss: " + d.finalBossRoom.name)) DevGui.Result(DevEncounter.StartRoom(d.finalBossRoom, null, 0, out string c), c);
        }
        DevGui.Note("Öbür ebeveyn odası, koşuda 'öldür' seçilmemişse ilk ebeveyn kurallarıyla oynanır (RouteFlow.IsOtherParentFight).");
        DevGui.Sec("Pencere sonucunu rota kaydına yaz (gerçek RouteFlow.ApplyParentWindow)");
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("İlk ebeveyn: Alındı", 170)) { RouteFlow.ApplyParentWindow(true, ParentWindowOutcome.Taken); DevEventLog.Add(DevEventLog.Cat.Hikaye, "ZORLANMIŞ: Pencere sonucu yazıldı (ilk ebeveyn, Alındı)"); }
        if (DevGui.MutBtn("İlk ebeveyn: Verildi", 170)) { RouteFlow.ApplyParentWindow(true, ParentWindowOutcome.Given); DevEventLog.Add(DevEventLog.Cat.Hikaye, "ZORLANMIŞ: Pencere sonucu yazıldı (ilk ebeveyn, Verildi)"); }
        GUILayout.EndHorizontal();
        DevGui.Note("'Alındı' ilk ebeveynde ikinci seçimi menüsüz 'öldür' yapar ve öbür ebeveyn + son boss odalarını koşu sırasına ekler (gerçek akış). Yalnız test oturumundaki koşuyu etkiler.");
        DevGui.Sec("ÖNİZLEME (yalnız metin, oyunda gösterilmez)");
        showIntroPreview = DevGui.Check(showIntroPreview, "Son boss giriş metnini göster");
        if (showIntroPreview && cur != null) DevGui.Text("ÖNİZLEME · " + cur.finalBossIntroTitle + "\n" + (string.IsNullOrEmpty(cur.finalBossIntro) ? "(metin boş)" : cur.finalBossIntro));
        else if (showIntroPreview) DevGui.Note("Rota yok: form seçilmeden giriş metni belirlenmez.");
    }

    public override void DrawWorld()
    {
        if (!DevModeRoot.Open || !drawArena || tab != 0) return;
        EnemyBoss b = DevBossControl.LivingBoss();
        if (b == null) return;
        BossScript s = b.Script;
        if (s is KnightScript k)
        {
            DevDraw.Circle(k.Center, k.Radius, DevGui.Violet, 64);
            DevDraw.Label(k.Center + new Vector2(0f, k.Radius), "çember", DevGui.Violet);
        }
        if (s is HeroineScript h)
        {
            Rect c = h.Corridor;
            if (c.width > 0f) DevDraw.Box(c.center, c.size, 0f, DevGui.Violet);
            foreach (KeyValuePair<HeroineAnchor, Vector2> kv in h.Anchors)
            {
                DevDraw.Circle(kv.Value, 0.3f, kv.Key == h.CurrentAnchor ? DevGui.Cyan : DevGui.Dim, 16);
                DevDraw.Label(kv.Value + new Vector2(0f, 0.45f), kv.Key.ToString(), DevGui.Dim);
            }
        }
        if (s is DemonKingScript d)
        {
            Rect f = d.Floor;
            if (f.width > 0f) DevDraw.Box(f.center, f.size, 0f, DevGui.Violet);
            foreach (Vector2 pp in d.People) DevDraw.Circle(pp, 0.35f, DevGui.Cyan, 16);
        }
        DevDraw.Label((Vector2)b.transform.position + new Vector2(0f, 1.4f), "faz " + (b.PhaseIndex + 1) + "/" + b.PhaseCount + (b.IsInScriptedPause ? " · ara" : "") + (b.MoveNow != null ? " · " + b.MoveNow.id : ""), Color.white);
    }

    public override void OnSessionEnd() { showIntroPreview = false; }
}
#endif
