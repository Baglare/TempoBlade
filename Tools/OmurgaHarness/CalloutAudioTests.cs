using System;
using System.Collections.Generic;
using System.Text;

// 1C Geri bildirim dili ve ses altyapisi: CalloutRules, CalloutCatalog, kayit uyumu, AudioRouting, AudioVoiceBudget.
public static partial class Program
{
    // ───────────────────────── 20 ─────────────────────────
    private static void CalloutStages()
    {
        CalloutKind L = CalloutKind.Lesson;
        // Ogrenince sustur: 5 tam, 15 isaret, sonra sessiz (kullanici karari 2026-12-04).
        Eq("Learn seen=0 Full", CalloutStage.Full, CalloutRules.StageFor(CalloutMode.Learn, L, 0));
        Eq("Learn seen=4 Full", CalloutStage.Full, CalloutRules.StageFor(CalloutMode.Learn, L, 4));
        Eq("Learn seen=5 Mark", CalloutStage.Mark, CalloutRules.StageFor(CalloutMode.Learn, L, 5));
        Eq("Learn seen=19 Mark", CalloutStage.Mark, CalloutRules.StageFor(CalloutMode.Learn, L, 19));
        Eq("Learn seen=20 Silent", CalloutStage.Silent, CalloutRules.StageFor(CalloutMode.Learn, L, 20));
        Eq("Learn Readout de ogrenir", CalloutStage.Silent, CalloutRules.StageFor(CalloutMode.Learn, CalloutKind.Readout, 99));
        // Tam: hep yazi. Kapali: yazi yok.
        Eq("Full seen=99 Full", CalloutStage.Full, CalloutRules.StageFor(CalloutMode.Full, L, 99));
        Eq("Off seen=0 Silent", CalloutStage.Silent, CalloutRules.StageFor(CalloutMode.Off, L, 0));
        Eq("Off Loot Silent", CalloutStage.Silent, CalloutRules.StageFor(CalloutMode.Off, CalloutKind.Loot, 0));
        // Duyuru ve diyalog ogrenilmez; sayi ve isaret her zaman.
        Eq("Learn Announcement hep tam", CalloutStage.Full, CalloutRules.StageFor(CalloutMode.Learn, CalloutKind.Announcement, 99));
        Eq("Learn Dialogue hep tam", CalloutStage.Full, CalloutRules.StageFor(CalloutMode.Learn, CalloutKind.Dialogue, 99));
        Eq("Off Number tam (kendi ayari var)", CalloutStage.Full, CalloutRules.StageFor(CalloutMode.Off, CalloutKind.Number, 0));
        Eq("Off Marker tam (yazi degil)", CalloutStage.Full, CalloutRules.StageFor(CalloutMode.Off, CalloutKind.Marker, 0));
        // Esik parametreleri (kullanici karari ile degisebilir).
        Eq("ozel esik 3/0: seen=3 Silent", CalloutStage.Silent, CalloutRules.StageFor(CalloutMode.Learn, L, 3, 3, 0));
        Eq("CountCap = 20", 20, CalloutRules.CountCap);
        Check("Loot butceye girmez", !CalloutRules.Budgeted(CalloutKind.Loot));
        Check("Lesson butceye girer", CalloutRules.Budgeted(CalloutKind.Lesson));
        Eq("MaxTexts = 2", 2, CalloutRules.MaxTexts);

        // Dinamik anahtar: rakam -> '#', buyuk harf, onek korunur.
        Eq("KeyOf GARD 61%", "enemy.GARD #%", CalloutRules.KeyOf("enemy.", "GARD 61%"));
        Eq("KeyOf GARD 5% ayni", CalloutRules.KeyOf("enemy.", "GARD 61%"), CalloutRules.KeyOf("enemy.", "Gard 5%"));
        Eq("KeyOf x1.50", "counter.X#.#", CalloutRules.KeyOf("counter.", "x1.50"));
        Eq("KeyOf bos metin", "perk.", CalloutRules.KeyOf("perk.", ""));
    }

    // ───────────────────────── 21 ─────────────────────────
    private static void CalloutBudgetRules()
    {
        var b = new CalloutBudget(2, 0.35f);
        int evict;
        Eq("bos: Accept", CalloutBudget.Verdict.Accept, b.Request(50, 0f, out evict));
        b.Add(1, 50, 0f);
        b.Add(2, 80, 0f);
        Eq("dolu, taze, dusuk oncelik: Reject", CalloutBudget.Verdict.Reject, b.Request(40, 0.1f, out evict));
        Eq("dolu, taze, esit oncelik: Reject", CalloutBudget.Verdict.Reject, b.Request(50, 0.1f, out evict));
        Eq("dolu, taze, yuksek oncelik: Replace", CalloutBudget.Verdict.Replace, b.Request(60, 0.1f, out evict));
        Eq("en dusuk oncelikli gider", 1, evict);
        Eq("eskimis esit oncelik: Replace", CalloutBudget.Verdict.Replace, b.Request(50, 1f, out evict));
        Eq("eskimis: yine en dusuk", 1, evict);
        Eq("ikisinden de dusuk: Reject", CalloutBudget.Verdict.Reject, b.Request(10, 5f, out evict));
        b.Remove(1);
        Eq("yer acildi: Accept", CalloutBudget.Verdict.Accept, b.Request(10, 5f, out evict));
        // Esit oncelikte en eski gider.
        var c = new CalloutBudget(2, 0f);
        c.Add(7, 50, 0f);
        c.Add(8, 50, 1f);
        Eq("esit oncelik: Replace", CalloutBudget.Verdict.Replace, c.Request(50, 2f, out evict));
        Eq("esit oncelikte en eski (7)", 7, evict);
        Check("Contains", c.Contains(8) && !c.Contains(1));
        c.Clear();
        Eq("Clear", 0, c.Count);
    }

    // ───────────────────────── 22 ─────────────────────────
    private static void CalloutMemoryRules()
    {
        var state = new CalloutSaveState();
        var m = new CalloutMemory();
        m.Bind(state);
        Check("ilk sayim", m.Count("parry.perfect", 0f));
        Check("1,5 sn icinde tekrar sayilmaz", !m.Count("parry.perfect", 1f));
        Check("1,5 sn sonra sayilir", m.Count("parry.perfect", 1.6f));
        Eq("Seen = 2", 2, m.Seen("parry.perfect"));
        Eq("kayda yazildi (ayni nesne)", 2, state.seen.Count == 1 ? state.seen[0].count : -1);
        Check("baska an ayri sayilir", m.Count("parry.normal", 1.61f));
        float t = 10f;
        for (int i = 0; i < 40; i++) { m.Count("parry.perfect", t); t += 2f; }
        Eq("CountCap'te durur", CalloutRules.CountCap, m.Seen("parry.perfect"));
        Eq("CountCap'te asama Silent", CalloutStage.Silent, CalloutRules.StageFor(CalloutMode.Learn, CalloutKind.Lesson, m.Seen("parry.perfect")));
        m.ResetAll();
        Eq("ResetAll: sifir", 0, m.Seen("parry.perfect"));
        Eq("ResetAll: kayit bos", 0, state.seen.Count);
        Check("ResetAll sonrasi hemen sayilir", m.Count("parry.perfect", t));

        // Kayit yeniden yuklendi: yeni duruma baglanir, eski degerleri okur.
        var loaded = new CalloutSaveState();
        loaded.seen.Add(new CalloutCount { id = "enemy.read", count = 4 });
        m.Bind(loaded);
        Eq("Bind sonrasi Seen", 4, m.Seen("enemy.read"));
        Eq("Bind sonrasi eski durum okunmaz", 0, m.Seen("parry.perfect"));
        Check("Bind(null) cokmez", Try(() => m.Bind(null)));
        Eq("null id Seen", 0, m.Seen(null));
        Check("null id sayilmaz", !m.Count(null, 0f));
    }

    // ───────────────────────── 23 ─────────────────────────
    private static void CalloutSaveCompat()
    {
        // Eski kayit: callouts alani yok (JsonUtility null ya da bos birakir) -> EnsureProgressionState kurar.
        SaveData old = new SaveData();
        old.callouts = null;
        old.EnsureProgressionState();
        Check("eski kayit: callouts kurulur", old.callouts != null && old.callouts.seen != null && old.callouts.seen.Count == 0);
        old.EnsureProgressionState();
        Check("EnsureProgressionState iki kez: degismez", old.callouts.seen.Count == 0);

        // Bozuk/elle duzenlenmis kayit: null satir, bos id, tekrar, sinir disi sayi.
        var s = new CalloutSaveState();
        s.seen = null;
        s.Ensure();
        Check("seen null -> liste", s.seen != null);
        s.seen.Add(null);
        s.seen.Add(new CalloutCount { id = "", count = 3 });
        s.seen.Add(new CalloutCount { id = "a", count = 2 });
        s.seen.Add(new CalloutCount { id = "a", count = 9 });
        s.seen.Add(new CalloutCount { id = "b", count = -4 });
        s.seen.Add(new CalloutCount { id = "c", count = 999 });
        s.Ensure();
        Eq("temiz satir sayisi", 3, s.seen.Count);
        var map = new Dictionary<string, int>();
        foreach (CalloutCount c in s.seen) map[c.id] = c.count;
        Eq("tekrar: en buyugu kalir", 9, map.TryGetValue("a", out int a) ? a : -1);
        Eq("eksi sayi 0'a", 0, map.TryGetValue("b", out int bb) ? bb : -1);
        Eq("buyuk sayi CountCap'e", CalloutRules.CountCap, map.TryGetValue("c", out int cc) ? cc : -1);
        s.Ensure();
        Eq("Ensure idempotent", 3, s.seen.Count);

        // JsonUtility ile yazilabilir sekil (Serializable, sozluk yok).
        var why = new StringBuilder();
        Check("CalloutSaveState JSON sekli", JsonShapeOk(typeof(CalloutSaveState), new HashSet<Type>(), why), why.ToString());
        Check("SaveData yeni kayitta callouts dolu", new SaveData().callouts != null);
    }

    // ───────────────────────── 24 ─────────────────────────
    private static void CalloutCatalogRules()
    {
        CalloutSpec perfect = CalloutCatalog.Get(CalloutCatalog.PerfectParry);
        CalloutSpec normal = CalloutCatalog.Get(CalloutCatalog.Parry);
        Check("Kusursuz Parry kayitli", CalloutCatalog.Has(CalloutCatalog.PerfectParry));
        Check("Kusursuz > Parry onceligi", perfect.priority > normal.priority);
        Check("Kusursuz ve Parry isaretleri farkli", perfect.mark != normal.mark && !string.IsNullOrEmpty(perfect.mark));
        Check("Kusursuz metni unlem yok, kisa", perfect.text == "KUSURSUZ");

        // Onek: dinamik kimlik onegin tanimini alir.
        string id = CalloutCatalog.Dynamic(CalloutCatalog.PerkPrefix, "KAN MÜHRÜ 3");
        Eq("dinamik kimlik", "perk.KAN MÜHRÜ #", id);
        Eq("onek turu", CalloutKind.Lesson, CalloutCatalog.Get(id).kind);
        Eq("onek kimligi korunur", id, CalloutCatalog.Get(id).id);
        Eq("perkmark onegi Marker (perk. onekine dusmez)", CalloutKind.Marker,
            CalloutCatalog.Get(CalloutCatalog.Dynamic(CalloutCatalog.PerkMarkPrefix, "◆")).kind);
        Eq("boss.tell onegi kayitli", CalloutAudience.Enemy, CalloutCatalog.Get(CalloutCatalog.BossTellPrefix + "X").audience);
        Eq("loot onegi Loot", CalloutKind.Loot, CalloutCatalog.Get(CalloutCatalog.LootPrefix + "+1").kind);
        Eq("bilinmeyen kimlik: yedek", 30, CalloutCatalog.Get("yok.boyle.bir.an").priority);
        Eq("null kimlik: yedek", CalloutKind.Lesson, CalloutCatalog.Get(null).kind);

        // Butun sabit anlar gecerli ve tutarli.
        int count = 0, bad = 0;
        var why = new StringBuilder();
        foreach (CalloutSpec s in CalloutCatalog.All)
        {
            count++;
            bool ok = s.IsValid && s.priority >= 0 && s.priority <= 100;
            if (CalloutRules.Learns(s.kind) && string.IsNullOrEmpty(s.mark)) ok = false; // ogrenilen anin isareti olmali
            if (s.kind != CalloutKind.Number && s.kind != CalloutKind.Dialogue && string.IsNullOrEmpty(s.text)) ok = false;
            if (!ok) { bad++; why.Append(s.id).Append(' '); }
        }
        Check("sabit an sayisi >= 45", count >= 45, "gelen=" + count);
        Check("butun anlar gecerli (isaret, metin, oncelik)", bad == 0, why.ToString());
        // Kritik tehdit kirmizisi oyuncunun kendi yazilarinda kullanilmaz (Art Bible: kirmizi yalniz tehdit).
        Check("Kusursuz Parry kirmizi degil", perfect.color != CalloutCatalog.Crimson);
    }

    // ───────────────────────── 25 ─────────────────────────
    private static void AudioRoutingRules()
    {
        AudioRoute perfect = AudioRouting.For(AudioEventId.PlayerPerfectParry);
        AudioRoute normal = AudioRouting.For(AudioEventId.PlayerParry);
        AudioRoute deflect = AudioRouting.For(AudioEventId.PlayerDeflect);
        Check("Kusursuz Parry katmanli (cat + cinlama)", perfect.layers != null && perfect.layers.Length >= 2);
        Check("Kusursuz katmanlari: Crack ve Ring", HasLayer(perfect, AudioEventId.LayerParryCrack) && HasLayer(perfect, AudioEventId.LayerParryRing));
        Check("Normal Parry: tok vurus, cat yok", HasLayer(normal, AudioEventId.LayerParryThud) && !HasLayer(normal, AudioEventId.LayerParryCrack));
        Check("Saptirma ayri katman", HasLayer(deflect, AudioEventId.LayerDeflectPing) && !HasLayer(deflect, AudioEventId.LayerParryThud));
        Check("Kusursuz muzigi bastirir, normal bastirmaz", perfect.Ducks && !normal.Ducks);
        Check("Kusursuz onceligi normalden yuksek", perfect.priority > normal.priority);
        Check("Olum en yuksek oncelik", AudioRouting.For(AudioEventId.PlayerDeath).priority >= 100);
        Eq("Dusman sesi grubu", AudioGroup.Enemy, AudioRouting.For(AudioEventId.EnemyHurt).group);
        Eq("Mermi sesi grubu", AudioGroup.World, AudioRouting.For(AudioEventId.ProjectileLaunch).group);
        Check("Katman kimligi", AudioRouting.IsLayer(AudioEventId.LayerParryCrack) && !AudioRouting.IsLayer(AudioEventId.PlayerParry));
        AudioRoute unknown = AudioRouting.For((AudioEventId)9999);
        Check("Bilinmeyen olay: yedek, bastirmaz", unknown.maxVoices >= 1 && !unknown.Ducks && unknown.layers != null);
        AudioRoute layer = AudioRouting.ForLayer(AudioEventId.PlayerPerfectParry, perfect.layers[0]);
        Check("Katman ana olayin grubunu/onceligini alir, bastirmaz", layer.group == perfect.group && layer.priority == perfect.priority && !layer.Ducks);
        // Kayitli enum degerleri sabit (katalog asset'i int saklar).
        Eq("PlayerParry = 6", 6, (int)AudioEventId.PlayerParry);
        Eq("PlayerDeflect = 8", 8, (int)AudioEventId.PlayerDeflect);
        Eq("ProjectileDeflect = 22", 22, (int)AudioEventId.ProjectileDeflect);
    }

    private static bool HasLayer(AudioRoute r, AudioEventId id)
    {
        if (r.layers == null) return false;
        foreach (AudioLayer l in r.layers) if (l.id == id) return true;
        return false;
    }

    // ───────────────────────── 26 ─────────────────────────
    private static void AudioBudgetRules()
    {
        var b = new AudioVoiceBudget(3);
        int steal;
        Eq("bos: Play", AudioVoiceBudget.Verdict.Play, b.Request(AudioEventId.PlayerAttack, 55, 2, out steal));
        b.Started(1, AudioEventId.PlayerAttack, 55, 0f);
        b.Started(2, AudioEventId.PlayerAttack, 55, 0.1f);
        Eq("olay basina sinir: Steal", AudioVoiceBudget.Verdict.Steal, b.Request(AudioEventId.PlayerAttack, 55, 2, out steal));
        Eq("ayni olayin en eskisi", 1, steal);
        b.Started(3, AudioEventId.EnemyHurt, 45, 0.2f);
        Eq("genel sinir dolu, dusuk oncelik: Drop", AudioVoiceBudget.Verdict.Drop, b.Request(AudioEventId.ProjectileLaunch, 30, 4, out steal));
        Eq("genel sinir dolu, yuksek oncelik: Steal", AudioVoiceBudget.Verdict.Steal, b.Request(AudioEventId.PlayerPerfectParry, 95, 2, out steal));
        Eq("en dusuk oncelikli kesilir", 3, steal);
        Check("Ended", b.Ended(3) && !b.Ended(3));
        Eq("CountOf", 2, b.CountOf(AudioEventId.PlayerAttack));
        Eq("yer acildi: Play", AudioVoiceBudget.Verdict.Play, b.Request(AudioEventId.ProjectileLaunch, 30, 4, out steal));
        b.Clear();
        Eq("Clear", 0, b.Count);

        // Varyasyon: ayni klip arka arkaya gelmez.
        bool repeat = false;
        int last = -1;
        var rng = new Random(7);
        for (int i = 0; i < 500; i++)
        {
            int pick = AudioVariation.PickIndex(3, last, rng.NextDouble());
            if (pick == last || pick < 0 || pick > 2) repeat = true;
            last = pick;
        }
        Check("PickIndex tekrar etmez ve aralikta", !repeat);
        Eq("tek klip: 0", 0, AudioVariation.PickIndex(1, 0, 0.9));
        Eq("r01=1 tasmaz", 2, AudioVariation.PickIndex(3, -1, 1.0));
        Check("Spread sinirli", Near(AudioVariation.Spread(1f, 0.1f, 5.0), 1.1f) && Near(AudioVariation.Spread(1f, 0.1f, -5.0), 0.9f));
    }

    private static bool Try(Action a)
    {
        try { a(); return true; } catch { return false; }
    }
}
