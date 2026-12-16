#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Telemetri: canli FPS ve gercek kare sureleri (P50/P95/P99/en buyuk, son 10 sn grafigi, 60 ve 120 FPS hedefleri),
/// CPU/GPU/bellek/Animator/cizim sayaclari (DevPerfCounters; olculemeyen "Olculemedi"), kosu saatleri (DevRunClockDriver),
/// savas olaylari / hasar kaynaklari / oldurme sahipligi (DevCombatStats), Savas Okuyucu verisi, kimlik kaydi ve RNG
/// kontrolu (DevIdentity), girdi kaydi ve tekrar (DevInputReplay).
/// </summary>
public sealed class DevTelemetryCategory : DevCategory
{
    public override string Title => "Telemetri";

    public const float MinFpsMs = 1000f / 60f;     // 16,67 ms
    public const float TargetFpsMs = 1000f / 120f; // 8,33 ms

    private int tab;
    private string seedText = "", pinText = "", lastExport = "";
    private float recordSeconds = 5f;
    private bool fixedDelta = true;
    private Vector2 loadScroll;
    private static Texture2D texBar, texBad, texWarn, texLine60, texLine120, texBg;

    public DevTelemetryCategory()
    {
        DevScenarios.Register(new DevScenarios.Scenario
        {
            id = "TEL-replay",
            title = "TEL-replay · 5 sn girdi kaydı, tekrar ve sapma raporu",
            what = "Gameplay odasında: tohumları iğneler, odayı yeniden yükler, 5 sn gerçek girdiyi sabit adımla (1/60) kaydeder, aynı başlangıçtan "
                   + "tekrar oynatır ve birincil olgu dizilerini karşılaştırır. Tam belirlenimcilik iddiası yoktur.",
            run = () => DevInputReplay.StartRecordThenReplay(5f, true, out string why) ? "başladı (kayıt + tekrar)" : why,
            status = () => DevInputReplay.IsBusy ? DevInputReplay.Status
                : DevInputReplay.LastReport.HasValue ? DevInputReplay.LastReportText : DevInputReplay.Status,
        });
    }

    public override void AlwaysTick()
    {
        DevRunClockDriver.Tick();
        DevCombatStats.EnsureHooked();
    }

    public override void Tick() => DevPerfCounters.Sample();

    public override void OnSessionEnd() => DevInputReplay.Stop();

    public override void Draw()
    {
        DevGui.Title("Telemetri");
        tab = DevGui.Tabs(tab, "Kare", "Sayaçlar", "Koşu saati", "Savaş", "Savaş Okuyucu", "Kimlik / RNG", "Girdi kaydı");
        switch (tab)
        {
            case 0: DrawFrames(); break;
            case 1: DrawCounters(); break;
            case 2: DrawClock(); break;
            case 3: DrawCombat(); break;
            case 4: DrawReader(); break;
            case 5: DrawIdentity(); break;
            case 6: DrawReplay(); break;
        }
    }

    // ───────────── kare ─────────────

    private static Texture2D Tex(Color c)
    {
        var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    private static void EnsureTex()
    {
        if (texBar != null) return;
        texBar = Tex(new Color(0.133f, 0.827f, 0.933f, 0.9f));
        texWarn = Tex(new Color(1f, 0.78f, 0.35f, 0.95f));
        texBad = Tex(new Color(0.937f, 0.267f, 0.267f, 0.95f));
        texLine60 = Tex(new Color(1f, 0.78f, 0.35f, 0.7f));
        texLine120 = Tex(new Color(0.45f, 0.9f, 0.55f, 0.7f));
        texBg = Tex(new Color(0.08f, 0.08f, 0.08f, 1f));
    }

    private static string Ms(float v) => DevGui.F(v, "0.00") + (float.IsNaN(v) ? "" : " ms");
    private static string Pct(float v) => float.IsNaN(v) ? "Ölçülemedi" : "%" + (v * 100f).ToString("0.0", CultureInfo.InvariantCulture);

    private void DrawFrames()
    {
        DevFrameStats f = DevModeRoot.Instance != null ? DevModeRoot.Instance.Frames : null;
        if (f == null || f.Count == 0) { DevGui.Note("Ölçülemedi · Henüz kare örneği yok."); return; }
        DevGui.BeginBox();
        float fps = f.AverageFps();
        DevGui.Row("Ortalama FPS (son 10 sn)", DevGui.F(fps, "0.0") + " · " + f.Count + " kare");
        DevGui.Row("P50 / P95 / P99", Ms(f.Percentile(50)) + " / " + Ms(f.Percentile(95)) + " / " + Ms(f.Percentile(99)));
        DevGui.Row("En büyük kare", Ms(f.Max()));
        float a60 = f.ShareAbove(MinFpsMs), a120 = f.ShareAbove(TargetFpsMs);
        GUILayout.Label("En az 60 FPS (16,67 ms): bu sınırı aşan kare " + Pct(a60), a60 > 0.05f ? DevGui.Bad : a60 > 0f ? DevGui.Warn : DevGui.Ok);
        GUILayout.Label("Optimizasyon hedefi 120 FPS (8,33 ms): bu sınırı aşan kare " + Pct(a120), a120 > 0.25f ? DevGui.Warn : DevGui.Ok);
        DevGui.EndBox();
        DevGui.Sec("Son 10 saniye (gerçek kare süresi, Time.unscaledDeltaTime)");
        DrawGraph(f.Window());
        DevGui.Sec("Kare zamanlaması ve Unity sayaçları");
        foreach (var sample in DevPerfCounters.Read())
            if (sample.label == "CPU kare" || sample.label == "GPU kare" || sample.label.Contains("Gfx Used Memory") || sample.label == "Draw call")
                DevGui.Row(sample.label, sample.ok ? sample.value : "Ölçülemedi");
        DevGui.Note("Gfx Used Memory, Unity grafik belleği sayacıdır. Fiziksel VRAM kullanımını göstermez.");
        DevGui.Note("Çizgiler: sarı 16,67 ms (60 FPS sınırı), yeşil 8,33 ms (120 FPS hedefi). Her sütun kare grubundaki en uzun kare. "
                    + "Ölçek en büyük kareye göre (en az 33 ms). Kare süresi editörde Game görünümü ve editör yükünü de içerir.");
    }

    private static void DrawGraph(float[] ms)
    {
        EnsureTex();
        Rect r = GUILayoutUtility.GetRect(600, 140, GUILayout.ExpandWidth(true));
        if (Event.current.type != EventType.Repaint) return;
        GUI.DrawTexture(r, texBg);
        if (ms.Length == 0) return;
        float max = 33.3f;
        foreach (float v in ms) if (v > max) max = v;
        int cols = Mathf.Max(1, Mathf.FloorToInt(r.width / 2f));
        for (int c = 0; c < cols; c++)
        {
            int a = c * ms.Length / cols, b = Mathf.Max(a + 1, (c + 1) * ms.Length / cols);
            if (a >= ms.Length) break;
            float m = 0f;
            for (int i = a; i < b && i < ms.Length; i++) if (ms[i] > m) m = ms[i];
            float h = Mathf.Clamp01(m / max) * r.height;
            Texture2D tex = m > MinFpsMs ? texBad : m > TargetFpsMs ? texWarn : texBar;
            GUI.DrawTexture(new Rect(r.x + c * 2f, r.yMax - h, 2f, h), tex);
        }
        GUI.DrawTexture(new Rect(r.x, r.yMax - MinFpsMs / max * r.height, r.width, 1f), texLine60);
        GUI.DrawTexture(new Rect(r.x, r.yMax - TargetFpsMs / max * r.height, r.width, 1f), texLine120);
        GUI.Label(new Rect(r.x + 4, r.y + 2, 200, 18), max.ToString("0", CultureInfo.InvariantCulture) + " ms", DevGui.Small);
    }

    // ───────────── sayaclar ─────────────

    private void DrawCounters()
    {
        DevGui.Note("ProfilerRecorder, FrameTimingManager ve Profiler API'den canlı okuma (PlayerBuildPerf / SlicePerfProbe ile aynı kaynaklar). "
                    + "Veri vermeyen sayaç 'Ölçülemedi' ve nedeniyle gösterilir; sahte 0 yazılmaz. Sahne sayımı yarım saniyede bir yapılır.");
        DevGui.Note("Gfx Used Memory yalnızca Unity grafik belleğini bildirir.");
        string group = null;
        foreach (DevPerfCounters.Reading r in DevPerfCounters.Read())
        {
            if (r.group != group) { group = r.group; DevGui.Sec(group); }
            GUILayout.BeginHorizontal();
            GUILayout.Label(r.label, DevGui.Small, GUILayout.Width(270));
            GUILayout.Label(r.value, r.ok ? DevGui.Body : DevGui.Warn, GUILayout.Width(110));
            if (!r.ok && !string.IsNullOrEmpty(r.why)) GUILayout.Label(r.why, DevGui.Small);
            GUILayout.EndHorizontal();
        }
        GUILayout.Space(6);
        if (DevGui.Btn("Anlık görüntüyü dosyaya yaz"))
        {
            lastExport = DevPaths.Write("sayaclar-" + DevPaths.Stamp() + ".txt", "Build " + BuildInfo.Label + "\n" + DevPerfCounters.SnapshotText());
            DevEventLog.Add(DevEventLog.Cat.Telemetri, "Sayaç anlık görüntüsü: " + lastExport);
        }
        if (lastExport.Length > 0) DevGui.Note("Son dosya: " + lastExport);
    }

    // ───────────── kosu saati ─────────────

    private static string S(double v) => v.ToString("0.00", CultureInfo.InvariantCulture) + " sn";

    private void DrawClock()
    {
        DevRunClock c = DevRunClockDriver.Clock;
        DevGui.BeginBox();
        DevGui.Row("Durum", (c.Running ? "koşu sürüyor" : "koşu yok / bitti") + " · evre " + DevRunClockDriver.CurrentPhase
                            + (DevRunClockDriver.StartedMidRun ? " · ölçüm koşu ortasında başladı" : ""));
        DevGui.Row("Toplam (gerçek)", S(c.Total));
        DevGui.Row("Aktif oynanış", S(c.Active));
        DevGui.Row("Duraklatma", S(c.Paused));
        DevGui.Row("Yükleme", S(c.Loading));
        DevGui.Row("Menü / modal / ölüm", S(c.Total - c.Active - c.Paused - c.Loading));
        DevGui.Row("Boss odaları (aktif)", S(c.BossActive()));
        DevGui.Row("Son olay", DevRunClockDriver.LastEvent);
        DevGui.EndBox();
        DevGui.Sec("Odalar");
        if (c.Rooms.Count == 0) DevGui.Note("Henüz oda yok.");
        foreach (DevRunClock.RoomSpan r in c.Rooms)
            GUILayout.Label((r.boss ? "[BOSS] " : "") + r.room + " · aktif " + S(r.active) + " · toplam " + S(r.total)
                            + (r.cleared ? " · temizlendi" : r == c.CurrentRoom ? " · sürüyor" : " · bırakıldı"), DevGui.Mono);
        if (DevGui.Btn("Saati sıfırla", 120)) DevRunClockDriver.ResetClock();
        DevGui.Sec("Sayaç sınırları");
        DevGui.Note(DevRunClockDriver.Boundaries);
    }

    // ───────────── savas ─────────────

    private void DrawCombat()
    {
        DevGui.Note("Kaynak: CombatCore olguları, EnemyBase.OnAnyDamageResolved ve sahiplik için KillOwnership.OwnerOf (oyunun tek kapısı). "
                    + "Sayım " + (Time.time - DevCombatStats.Since).ToString("0", CultureInfo.InvariantCulture) + " sn önce başladı. Ayrıntılı akış alttaki olay kaydında (Savaş).");
        if (DevGui.Btn("Sayaçları sıfırla", 130)) DevCombatStats.Clear();
        DevGui.Sec("Öldürme sahipliği");
        DevGui.Row("Kill olgusu (silah / infaz)", DevCombatStats.KillFacts.ToString());
        DevGui.Row("IndirectKill olgusu", DevCombatStats.IndirectKillFacts + " · IndirectKillCredit yayımlanan (oturum) " + IndirectKillCredit.Published
                                          + ", doğrudan Kill ile iptal " + IndirectKillCredit.CancelledByDirect + ", son tür " + IndirectKillCredit.LastCredit);
        foreach (var kv in DevCombatStats.ByOwner)
            DevGui.Row(DevCombatStats.OwnerLabel(kv.Key), kv.Value.hits + " isabet · " + kv.Value.damage.ToString("0.#", CultureInfo.InvariantCulture) + " can · " + kv.Value.kills + " ölüm");
        DevGui.Sec("Hasar kaynağı (EnemyDamageSource)");
        if (DevCombatStats.BySource.Count == 0) DevGui.Note("Henüz hasar yok.");
        foreach (var kv in DevCombatStats.BySource)
            DevGui.Row(kv.Key.ToString(), kv.Value.hits + " isabet · " + kv.Value.damage.ToString("0.#", CultureInfo.InvariantCulture) + " can · " + kv.Value.kills + " ölüm");
        DevGui.Row("Yutulan (ignored)", DevCombatStats.IgnoredHits.ToString());
        DevGui.Sec("Olgular (birincil · ikincil)");
        var kinds = new SortedSet<CombatFactKind>(DevCombatStats.Primary.Keys);
        kinds.UnionWith(DevCombatStats.Secondary.Keys);
        if (kinds.Count == 0) DevGui.Note("Henüz olgu yok.");
        foreach (CombatFactKind k in kinds)
        {
            DevCombatStats.Primary.TryGetValue(k, out int p);
            DevCombatStats.Secondary.TryGetValue(k, out int s);
            GUILayout.Label(k + ": " + p + " · " + s, DevGui.Mono);
        }
    }

    // ───────────── Savas Okuyucu ─────────────

    private void DrawReader()
    {
        PlayerStyleAnalyzer a = PlayerStyleAnalyzer.Instance;
        if (a == null) { DevGui.Note("Savaş Okuyucu (PlayerStyleAnalyzer) henüz oluşmadı."); return; }
        PlayerStyleReport r = a.BuildReport();
        DevGui.Note("Salt okunur: PlayerStyleAnalyzer.BuildReport (editördeki 'Savaş Okuyucu' penceresiyle aynı veri).");
        DevGui.BeginBox();
        DevGui.Row("Karışım", "koşu %" + (r.runWeight * 100f).ToString("0") + " · kalıcı %" + ((1f - r.runWeight) * 100f).ToString("0")
                              + " (tehdit: koşu " + a.RunProfile.threatsSeen.ToString("0") + ", kalıcı " + a.PersistentProfile.threatsSeen.ToString("0") + ")");
        DevGui.Row("Baskın tarz", r.dominantArchetype);
        DevGui.Row("SENİ OKUYOR", r.readMeter.ToString("0.00"));
        DevGui.Row("Tahmin edilebilirlik", r.predictability.ToString("0.00"));
        DevGui.Row("Alışkanlık / zorlanma", r.habitStrength.ToString("0.00") + " / " + r.struggle.ToString("0.00"));
        DevGui.Row("Tepki süresi", r.reactionSeconds.ToString("0.00") + " sn · parry erkenliği " + r.parryEarliness.ToString("+0.00;-0.00") + " sn");
        DevGui.Row("Muhtemel cevap", r.likelyResponse + " (%" + (r.likelyResponseChance * 100f).ToString("0") + ")");
        DevGui.Row("Muhtemel sonraki eylem", r.likelyNextAction + " (%" + (r.likelyNextActionChance * 100f).ToString("0") + ")");
        DevGui.Row("En güçlü karşı taktik", r.TopCounterName());
        DevGui.EndBox();
        DevGui.Sec("Arketipler");
        GUILayout.Label("Savunmacı " + r.parrier.ToString("0.00") + " · Dansçı " + r.dancer.ToString("0.00") + " · Saldırgan " + r.berserker.ToString("0.00")
                        + " · Mesafeci " + r.spacer.ToString("0.00") + " · Çarpışmacı " + r.clasher.ToString("0.00") + " · Fırsatçı " + r.opportunist.ToString("0.00"), DevGui.Mono);
        DevGui.Sec("Son olaylar");
        int n = 0;
        foreach (string line in a.RecentLog) { GUILayout.Label(line, DevGui.Mono); if (++n >= 20) break; }
    }

    // ───────────── kimlik / RNG ─────────────

    private void DrawIdentity()
    {
        DevGui.BeginBox();
        GUILayout.Label(DevIdentity.Build(), DevGui.Mono);
        DevGui.EndBox();
        GUILayout.BeginHorizontal();
        if (DevGui.Btn("Kimlik kaydını dışa aktar")) lastExport = DevIdentity.Export();
        GUILayout.EndHorizontal();
        if (lastExport.Length > 0) DevGui.Note("Son dosya: " + lastExport);
        DevGui.Sec("Eylem kaydı (RunReplayLog.Actions, son 30)");
        IReadOnlyList<string> acts = RunReplayLog.Actions;
        if (acts.Count == 0) DevGui.Note(RunReplayLog.RecordActions ? "Henüz birincil olgu yok." : "Eylem kaydı kapalı (test oturumunda açılır).");
        for (int i = Mathf.Max(0, acts.Count - 30); i < acts.Count; i++) GUILayout.Label(acts[i], DevGui.Mono);

        DevGui.Sec("RNG kontrolü (yalnız test oturumu)");
        DevGui.Note("Tekrar tohumu (RunRng.ReplaySeed): Mühürdar teklifleri, ganimet ve oda kurulumu zarları. Karşılaşma iğnesi (EncounterSeedPin): oda yoğunluk planı. "
                    + "Değişiklik sonraki oda kurulumundan geçerli olur. Test oturumu dışında normal rastgelelik hiç değişmez. Garanti edilmeyen: fizik, kare süresine bağlı AI, girdi.");
        GUILayout.BeginHorizontal();
        GUILayout.Label("Tekrar tohumu", DevGui.Small, GUILayout.Width(110));
        seedText = GUILayout.TextField(seedText, DevGui.Field, GUILayout.Width(110));
        if (DevGui.MutBtn("Uygula", 64))
        {
            if (int.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int s)) DevGui.Result(DevIdentity.SetReplaySeed(s, out string w), w);
            else DevGui.Refuse("Tam sayı gir.");
        }
        if (DevGui.MutBtn("Rastgele", 70)) { int s = DevIdentity.NewSeed(); seedText = s.ToString(CultureInfo.InvariantCulture); DevGui.Result(DevIdentity.SetReplaySeed(s, out string w), w); }
        if (DevGui.MutBtn("Temizle", 64)) DevGui.Result(DevIdentity.ClearReplaySeed(out string w), w);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("Karşılaşma iğnesi", DevGui.Small, GUILayout.Width(110));
        pinText = GUILayout.TextField(pinText, DevGui.Field, GUILayout.Width(110));
        if (DevGui.MutBtn("Uygula", 64))
        {
            if (int.TryParse(pinText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int s)) DevGui.Result(DevIdentity.PinEncounterSeed(s, out string w), w);
            else DevGui.Refuse("Tam sayı gir.");
        }
        if (DevGui.MutBtn("Şimdikini iğnele", 120))
        {
            if (RunManager.Instance == null) DevGui.Refuse("RunManager yok.");
            else DevGui.Result(DevIdentity.PinEncounterSeed(RunManager.Instance.EncounterSeed, out string w), w);
        }
        if (DevGui.MutBtn("Kaldır", 60)) DevGui.Result(DevIdentity.ClearEncounterSeedPin(out string w), w);
        GUILayout.EndHorizontal();
    }

    // ───────────── girdi kaydi ─────────────

    private void DrawReplay()
    {
        DevGui.Note("Gerçek oyuncu girdisi (klavye, fare, gamepad) Input System InputEventTrace ile kaydedilir ve aynı başlangıç noktasından tekrar oynatılır. "
                    + "Başlangıç: tohumlar iğnelenir, Gameplay odası yeniden yüklenir, oyuncu görününce " + DevInputReplay.AnchorFrames + " kare sonra başlar. "
                    + "Aynı pencerede birincil savaş olguları 'Tür@sn' olarak tutulur ve tekrar sonunda karşılaştırılır.");
        GUILayout.Label("Tam belirlenimcilik iddiası yok: fizik, kare süresi ve AI zamanlaması sapabilir. Rapor yalnız iki olgu dizisini karşılaştırır.", DevGui.Warn);
        DevGui.BeginBox();
        DevGui.Row("Durum", DevInputReplay.IsBusy ? DevInputReplay.State + " · " + DevInputReplay.Status : (DevInputReplay.Status.Length > 0 ? DevInputReplay.Status : "boşta"));
        DevInputRecordingMeta m = DevInputReplay.Meta;
        if (m != null)
        {
            DevGui.Row("Kayıt", m.created + " · " + m.room + " (sıra " + (m.roomIndex + 1) + ") · " + m.frames + " kare · " + m.events + " olay · " + m.facts.Count + " olgu");
            DevGui.Row("Tohumlar", "karşılaşma " + m.encounterSeed + " · tekrar " + (m.hasReplaySeed ? m.replaySeed.ToString() : "yok") + " · sabit adım "
                                   + (m.fixedDelta > 0f ? "1/" + Mathf.RoundToInt(1f / m.fixedDelta) : "yok") + " · build " + m.build);
        }
        DevGui.EndBox();

        DevGui.Sec("Kaydet");
        recordSeconds = Mathf.Round(DevGui.MutSlider("Süre (sn)", recordSeconds, 1f, 60f) * 2f) / 2f;
        fixedDelta = DevGui.MutToggle(fixedDelta, "Sabit adım (Time.captureDeltaTime = 1/60) kayıt ve tekrarda; sapmayı azaltır, oyun saati gerçek zamandan ayrılır");
        GUILayout.BeginHorizontal();
        bool old = GUI.enabled;
        GUI.enabled = old && !DevInputReplay.IsBusy;
        if (DevGui.MutBtn("Kaydı başlat")) DevGui.Result(DevInputReplay.StartRecord(recordSeconds, fixedDelta, out string a), a);
        if (DevGui.MutBtn("Kaydet + tekrar + rapor")) DevGui.Result(DevInputReplay.StartRecordThenReplay(recordSeconds, fixedDelta, out string b), b);
        GUI.enabled = old;
        if (DevInputReplay.IsBusy && DevGui.Btn("Durdur", 80)) DevInputReplay.Stop();
        GUILayout.EndHorizontal();
        DevGui.Note("Kayıt sırasında panel kapanır (imleç panelde girdiyi tutmasın); sağ üstteki göstergeden durdurulur.");

        DevGui.Sec("Tekrar oynat");
        DevInputReplay.BlockLiveInput = DevGui.Check(DevInputReplay.BlockLiveInput,
            "Canlı girdiyi kapat: olaylar geçici aygıtlara oynatılır, gerçek klavye / fare / gamepad tekrar boyunca devre dışı (F12 çalışmaz; panel düğmeleri çalışır)");
        DevInputReplay.ByTimestamps = DevGui.Check(DevInputReplay.ByTimestamps,
            "Zaman damgasına göre oynat (kapalı: kare kare, kayıttaki kare işaretleriyle; sabit adımla en tutarlısı)");
        GUILayout.BeginHorizontal();
        old = GUI.enabled;
        GUI.enabled = old && !DevInputReplay.IsBusy && DevInputReplay.HasRecording;
        if (DevGui.MutBtn("Tekrar oynat")) DevGui.Result(DevInputReplay.StartReplay(out string c), c);
        if (DevGui.Btn("Dosyaya kaydet"))
        {
            bool ok = DevInputReplay.Save(out string p);
            if (ok) lastExport = p; else DevGui.Refuse(p);
        }
        GUI.enabled = old;
        GUILayout.EndHorizontal();
        if (lastExport.Length > 0) DevGui.Note("Son dosya: " + lastExport);

        if (DevInputReplay.LastReport.HasValue)
        {
            DevGui.Sec("Sapma raporu (DevReplayDiff)");
            DevReplayDiff.Report r = DevInputReplay.LastReport.Value;
            GUILayout.Label(DevInputReplay.LastReportText, r.Identical ? DevGui.Ok : DevGui.Warn);
            if (m != null)
            {
                int from = r.Identical ? 0 : Mathf.Max(0, r.firstDivergence - 3);
                int to = Mathf.Min(Mathf.Max(m.facts.Count, DevInputReplay.ReplayedFacts.Count), from + 12);
                for (int i = from; i < to; i++)
                {
                    string fa = i < m.facts.Count ? m.facts[i] : "—";
                    string fb = i < DevInputReplay.ReplayedFacts.Count ? DevInputReplay.ReplayedFacts[i] : "—";
                    GUILayout.Label((i == r.firstDivergence ? "► " : "  ") + "#" + (i + 1) + "  " + fa.PadRight(28) + fb, DevGui.Mono);
                }
            }
        }

        DevGui.Sec("Kayıtlı dosyalar (" + "DevMode/girdi" + ")");
        string[] files = DevInputReplay.ListSaved();
        if (files.Length == 0) DevGui.Note("Kayıt dosyası yok.");
        loadScroll = GUILayout.BeginScrollView(loadScroll, GUILayout.Height(Mathf.Min(120, 24 * files.Length + 8)));
        foreach (string f in files)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(System.IO.Path.GetFileName(f), DevGui.Small);
            if (DevGui.Btn("Yükle", 60)) { if (!DevInputReplay.Load(f, out string why)) DevGui.Refuse(why); }
            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();
    }
}
#endif
