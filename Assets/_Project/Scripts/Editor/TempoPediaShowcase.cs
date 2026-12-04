#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 2B dogrulamasi (yalniz izole kopya, batchmode, Play Mode, test kaydi). Hub sahnesini kaydetmeden acar ve:
/// kursu (istasyon), pencere ac/kapa (Esc dahil, oyun durur), ilk karsilasma, oldurme kademeleri (gercek OnAnyEnemyKilled yolu),
/// savunma olgulari (birincil sayilir, ikincil sayilmaz), Onsezi okuma sayaci, olum ipucu (son darbe + kosu sonu) ve siniri,
/// eski kayit gocu (JsonUtility + SaveManager butunluk adimi), "Dene" (yanki, hasarsizlik, ilerleme, tamamlanma, siradaki,
/// yanki olunce yeniden kurulma, Hub sayaclarinin kirlenmemesi) denetler; uc gorsel dilin ve istasyonun goruntusunu alir.
/// Kullanim: isolated.py run --method TempoPediaShowcase.StartBatch --no-quit --expect-result -- -tbTempoPedia
/// Rapor: Docs/AssetStudio/raporlar/tempopedia-2b.json, goruntuler: Docs/AssetStudio/onizleme/tempopedia/.
/// </summary>
[InitializeOnLoad]
public static class TempoPediaShowcase
{
    private const string Flag = "-tbTempoPedia";
    private const string ScenePath = "Assets/_Project/Scenes/Hub.unity";
    private const string ReportPath = "Docs/AssetStudio/raporlar/tempopedia-2b.json";
    private const string Shots = "Docs/AssetStudio/onizleme/tempopedia";
    private const string MeleeKey = "Enemy_Melee";

    private static IEnumerator routine;
    private static double startedAt;
    private static bool finished;
    private static int errors, lastFrame = -1;
    private static readonly List<object> checks = new List<object>();
    private static readonly List<object> errorSamples = new List<object>();
    private static readonly Dictionary<string, object> report = new Dictionary<string, object>();

    static TempoPediaShowcase()
    {
        if (!Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), Flag) < 0) return;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Begin(); };
        Application.logMessageReceived += OnLog;
        if (EditorApplication.isPlaying) Begin();
    }

    public static void StartBatch()
    {
        if (!Application.isBatchMode)
        {
            Debug.LogError("TempoPediaShowcase yalniz batchmode'da calisir.");
            return;
        }
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); // kaydedilmez
        int ticks = 0;
        EditorApplication.CallbackFunction enter = null;
        enter = () =>
        {
            if (++ticks < 10) return;
            EditorApplication.update -= enter;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            EditorApplication.EnterPlaymode();
        };
        EditorApplication.update += enter;
    }

    private static void Begin()
    {
        if (routine != null) return;
        startedAt = EditorApplication.timeSinceStartup;
        routine = Flatten(Scenario());
        EditorApplication.update += Tick;
    }

    /// <summary>Ic ice adimlari (yield return AltAdim()) sirayla yurutur; duz yield bir kare bekler.</summary>
    private static IEnumerator Flatten(IEnumerator top)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(top);
        while (stack.Count > 0)
        {
            IEnumerator e = stack.Peek();
            if (!e.MoveNext()) { stack.Pop(); continue; }
            if (e.Current is IEnumerator inner) { stack.Push(inner); continue; }
            yield return e.Current;
        }
    }

    private static void Tick()
    {
        if (finished || Time.frameCount == lastFrame) return; // oyun karesi basina bir adim
        lastFrame = Time.frameCount;
        try
        {
            AstralSliceInputRig.Flush();
            PlayerCombat p = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
            if (p != null && !p.IsDead && healthGuard) p.currentHealth = p.maxHealth;
            if (EditorApplication.timeSinceStartup - startedAt > 420.0) { Check("zamanAsimi", false); Finish(false); }
            else if (!routine.MoveNext()) Finish(true);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            Finish(false);
        }
    }

    private static bool healthGuard = true;

    private static void OnLog(string text, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (text != null && text.StartsWith("TB_RESULT")) return;
        errors++;
        if (errorSamples.Count < 10) errorSamples.Add(text + (string.IsNullOrEmpty(stack) ? "" : " | " + stack.Split('\n')[0]));
    }

    private static void Check(string name, bool ok, object value = null) =>
        checks.Add(new Dictionary<string, object> { ["name"] = name, ["ok"] = ok, ["value"] = value });

    private static IEnumerator Frames(int n)
    {
        for (int i = 0; i < n; i++) yield return null;
    }

    private static IEnumerator Seconds(double s)
    {
        for (double until = EditorApplication.timeSinceStartup + s; EditorApplication.timeSinceStartup < until;) yield return null;
    }

    private static TempoPediaSaveState S => TempoPediaBook.State;

    // ================================================================ senaryo

    private static IEnumerator Scenario()
    {
        report["schema"] = "tb.tempopedia-2b/1";
        report["generatedAt"] = DateTime.Now.ToString("s");
        Directory.CreateDirectory(Shots);

        PlayerCombat player = null;
        double until = EditorApplication.timeSinceStartup + 60.0;
        while ((player == null || SaveManager.Instance == null || TempoPediaStation.Current == null) && EditorApplication.timeSinceStartup < until)
        {
            player = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
            yield return null;
        }
        Check("oyuncuKayitIstasyon", player != null && SaveManager.Instance != null && TempoPediaStation.Current != null);
        if (player == null || SaveManager.Instance == null) yield break;
        yield return Frames(60);
        AstralSliceInputRig.Begin();
        AstralSliceInputRig.Pair(player.gameObject);

        report["kayitYolu"] = SavePath();
        Check("testKaydi", SavePath().Replace('\\', '/').Contains("/TempoBlade_AstralTest/"), SavePath());
        Check("ayarVarligi", TempoPediaBook.Asset != null && TempoPediaBook.Asset.Echo(MeleeKey) != null && TempoPediaBook.Asset.weaponDatabase != null);

        yield return StationChecks(player);
        SaveCompatChecks();
        yield return CounterChecks(player);
        yield return PanelChecks();
        yield return TrialChecks(player);
        AstralSliceInputRig.End();
    }

    // ---------------------------------------------------------------- istasyon

    private static IEnumerator StationChecks(PlayerCombat player)
    {
        TempoPediaStation st = TempoPediaStation.Current;
        HubInteractable hi = st != null ? st.GetComponent<HubInteractable>() : null;
        Check("istasyon:etkilesim", hi != null && hi.interactionType == HubInteractable.InteractionType.OpenTempoPedia);
        Check("istasyon:sahnede", st != null && st.gameObject.scene.name == "Hub", st != null ? (object)(Vector2)st.transform.position : null);
        HubPlayArea area = UnityEngine.Object.FindAnyObjectByType<HubPlayArea>();
        Check("istasyon:yurunebilirAlanda", st != null && (area == null || area.Bounds.Contains(new Vector3(st.transform.position.x, st.transform.position.y, area.Bounds.center.z))));
        yield return Frames(20);
        if (st != null) Shot("istasyon_hub", st.transform.position);

        // E (etkilesim) ile ac, ayni tusla kapat: oyuncuyu kursunun yanina koy.
        if (st != null)
        {
            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            Vector3 at = st.transform.position + new Vector3(0.9f, 0.2f, 0f);
            player.transform.position = at;
            if (rb != null) { rb.position = at; rb.linearVelocity = Vector2.zero; }
            yield return Frames(20);
            Key interact = InteractKey();
            AstralSliceInputRig.Tap(interact);
            yield return Frames(12);
            Check("istasyon:EileAcilir", TempoPediaPanel.IsOpen, interact.ToString());
            Check("istasyon:oyunDurur", GamePause.IsPaused && ModalUIManager.CurrentModalId == TempoPediaPanel.ModalId);
            AstralSliceInputRig.Tap(interact);
            yield return Frames(12);
            Check("istasyon:EileKapanir", !TempoPediaPanel.IsOpen && !GamePause.IsPaused);
        }
    }

    private static Key InteractKey()
    {
        Key k = TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Interact);
        return k != Key.None ? k : Key.E;
    }

    // ---------------------------------------------------------------- kayit uyumu

    private static void SaveCompatChecks()
    {
        // Eski kayit: pedia alani yok, ogrenme sayaclarinda 5 Kusursuz Parry, iki acik silah, 3 kosu.
        string old = "{\"version\":5,\"totalRunsPlayed\":3,\"unlockedWeapons\":[\"Starting Weapon\",\"Combo Dagger\"],"
                     + "\"callouts\":{\"seen\":[{\"id\":\"parry.perfect\",\"count\":5},{\"id\":\"clash.lost\",\"count\":4}]}}";
        SaveData d = JsonUtility.FromJson<SaveData>(old);
        bool hadEmpty = d.pedia == null || d.pedia.schema == 0;
        // SaveManager butunluk adimi (yukleme yolunda cagrilan ozel metot) gecici olarak bu veriyle calistirilir.
        SaveManager sm = SaveManager.Instance;
        SaveData real = sm.data;
        MethodInfo ensure = typeof(SaveManager).GetMethod("EnsureDataIntegrity", BindingFlags.Instance | BindingFlags.NonPublic);
        try
        {
            sm.data = d;
            ensure?.Invoke(sm, new object[] { false });
        }
        finally
        {
            sm.data = real;
        }
        TempoPediaSaveState p = d.pedia;
        Check("kayit:butunlukMetodu", ensure != null);
        Check("kayit:eskiKayitBos", hadEmpty);
        Check("kayit:goc", p != null && p.schema == PediaRules.CurrentSchema, p != null ? (object)p.schema : null);
        Check("kayit:gocKusursuz", p != null && p.Count(PediaRules.KeyPerfectParry) >= 5, p != null ? (object)p.Count(PediaRules.KeyPerfectParry) : null);
        Check("kayit:gocSilah", p != null && p.HasFlag(PediaRules.WeaponFlag("Combo Dagger")));
        Check("kayit:gocKosu", p != null && p.Count(PediaRules.KeyRuns) == 3);
        string json = JsonUtility.ToJson(d);
        SaveData back = JsonUtility.FromJson<SaveData>(json);
        Check("kayit:gidisDonus", back.pedia != null && back.pedia.Count(PediaRules.KeyPerfectParry) == p.Count(PediaRules.KeyPerfectParry)
                                  && back.pedia.flags.Count == p.flags.Count && back.pedia.schema == p.schema);
        // Ikinci butunluk adimi tekrar doldurmaz (sayilar ikiye katlanmaz).
        int before = p.Count(PediaRules.KeyPerfectParry);
        try { sm.data = d; ensure?.Invoke(sm, new object[] { false }); }
        finally { sm.data = real; }
        Check("kayit:gocBirKez", d.pedia.Count(PediaRules.KeyPerfectParry) == before);
        Check("kayit:canliKayitta", real != null && real.pedia != null && real.pedia.schema == PediaRules.CurrentSchema);
    }

    // ---------------------------------------------------------------- sayaclar ve olum

    private static IEnumerator CounterChecks(PlayerCombat player)
    {
        PediaTuning tuning = TempoPediaBook.Tuning;
        PediaPage melee = TempoPediaCatalog.ForEnemy(MeleeKey);
        Check("sayfa:erVar", melee != null);
        if (melee == null) yield break;
        Check("esik:veridenGelir", tuning.KillThreshold(1) == 5 && tuning.KillThreshold(3) == 30, tuning.KillThreshold(1) + "/" + tuning.KillThreshold(2) + "/" + tuning.KillThreshold(3));
        Check("ilk:once kapali", !PediaRules.PageOpen(melee, S));

        // 1) Gercek dusman: ilk karsilasma
        EnemyBase e = SpawnReal(player.transform.position + new Vector3(3.5f, 0f, 0f));
        Check("dusman:dogdu", e != null);
        if (e == null) yield break;
        yield return Seconds(0.8);
        Check("ilk:karsilasmadaAcilir", PediaRules.PageOpen(melee, S));
        Check("ilk:yalnizAcikSatirlar", PediaRules.LineOpen(melee, melee.lines[0], S, tuning) && !AnyGateOpen(melee, PediaGate.KillTier, tuning));

        // 2) Olum ipucu: son darbe bu dusmandan, sonra kosu olumle biter.
        healthGuard = true;
        int deathsBefore = S.Count(PediaRules.KeyDeaths);
        CombatCore.Publish(CombatFactKind.DamageTaken, 770001, 12f, 0, ThreatBridge.EntityId(e));
        InvokeRunEnded(new RunEndInfo { roomsCleared = 1, completed = false, abandoned = false });
        Check("olum:sayildi", S.Count(PediaRules.KeyDeaths) == deathsBefore + 1);
        Check("olum:dusmanaYazildi", S.Count(PediaRules.DeathKey(MeleeKey)) == 1, S.Count(PediaRules.DeathKey(MeleeKey)));
        Check("olum:ipucuAcildi", DeathLinesOpen(melee, tuning) == 1);
        // Tamamlanan ya da birakilan kosu olum degildir.
        CombatCore.Publish(CombatFactKind.DamageTaken, 770002, 12f, 0, ThreatBridge.EntityId(e));
        InvokeRunEnded(new RunEndInfo { completed = true });
        InvokeRunEnded(new RunEndInfo { abandoned = true });
        Check("olum:zaferSayilmaz", S.Count(PediaRules.DeathKey(MeleeKey)) == 1 && S.Count(PediaRules.KeyDeaths) == deathsBefore + 1);
        // Sinir: uc olumde de en cok iki ipucu.
        for (int i = 0; i < 3; i++)
        {
            CombatCore.Publish(CombatFactKind.DamageTaken, 770010 + i, 12f, 0, ThreatBridge.EntityId(e));
            InvokeRunEnded(new RunEndInfo());
        }
        Check("olum:sinir", DeathLinesOpen(melee, tuning) == tuning.deathHintCap, DeathLinesOpen(melee, tuning));
        // Kaynagi belirsiz olum (darbe yok): hicbir dusmana yazilmaz.
        int meleeDeaths = S.Count(PediaRules.DeathKey(MeleeKey));
        InvokeRunEnded(new RunEndInfo());
        Check("olum:kaynaksizYazilmaz", S.Count(PediaRules.DeathKey(MeleeKey)) == meleeDeaths);

        // 3) Oldurme: gercek olum yolu (OnAnyEnemyKilled) sayar.
        int k0 = S.Count(PediaRules.KillKey(MeleeKey));
        e.TakeDamage(999999f);
        yield return Seconds(0.6);
        Check("oldurme:sayildi", S.Count(PediaRules.KillKey(MeleeKey)) == k0 + 1, S.Count(PediaRules.KillKey(MeleeKey)));
        S.Raise(PediaRules.KillKey(MeleeKey), tuning.KillThreshold(1) - 1);
        EnemyBase e2 = SpawnReal(player.transform.position + new Vector3(-3.5f, 0f, 0f));
        yield return Seconds(0.5);
        if (e2 != null) e2.TakeDamage(999999f);
        yield return Seconds(0.6);
        Check("kademe1:esikteAcilir", AnyGateOpen(melee, PediaGate.KillTier, tuning), S.Count(PediaRules.KillKey(MeleeKey)));

        // 4) Savunma olgulari: birincil sayilir, ikincil sayilmaz.
        int p0 = S.Count(PediaRules.KeyParry);
        CombatCore.Publish(CombatFactKind.Parry, 770100);
        CombatFact child = CombatFactBus.Child(CombatCore.Facts.Primary(CombatFactKind.Dodge, 770101, CombatCore.Now), CombatFactKind.Parry);
        CombatCore.Facts.Publish(child);
        Check("olgu:birincilSayilir", S.Count(PediaRules.KeyParry) == p0 + 1, S.Count(PediaRules.KeyParry) - p0);

        // 5) Onsezi okuma sayaci (duyuru ayarindan bagimsiz). Sayac yalniz testte arttirilir (ozel set; yansima).
        int o0 = S.Count(PediaRules.KeyOnsezi);
        PropertyInfo reads = typeof(OnseziSystem).GetProperty("Reads", BindingFlags.Public | BindingFlags.Static);
        MethodInfo set = reads != null ? reads.GetSetMethod(true) : null;
        if (set != null)
        {
            set.Invoke(null, new object[] { OnseziSystem.Reads + 2 });
            yield return Seconds(0.6);
        }
        Check("onsezi:okumaSayilir", set != null && S.Count(PediaRules.KeyOnsezi) == o0 + 2, S.Count(PediaRules.KeyOnsezi) - o0);

        // Sayfada gorunsun diye ileri kademeye kismi ilerleme (iz cizimi icin).
        S.Raise(PediaRules.KillKey(MeleeKey), tuning.KillThreshold(2) - 4);
        TempoPediaBook.NotifyChanged();
    }

    private static bool AnyGateOpen(PediaPage p, PediaGate gate, PediaTuning t) =>
        p.lines.Any(l => l.gate == gate && PediaRules.LineOpen(p, l, S, t));

    private static int DeathLinesOpen(PediaPage p, PediaTuning t) =>
        p.lines.Count(l => l.gate == PediaGate.Death && PediaRules.LineOpen(p, l, S, t));

    private static void InvokeRunEnded(RunEndInfo info)
    {
        GameObject book = GameObject.Find("TempoPediaBook");
        TempoPediaBook b = book != null ? book.GetComponent<TempoPediaBook>() : null;
        MethodInfo m = typeof(TempoPediaBook).GetMethod("HandleRunEnded", BindingFlags.Instance | BindingFlags.NonPublic);
        if (b != null && m != null) m.Invoke(b, new object[] { info });
        else Check("kosuSonuKancasi", false);
    }

    private static EnemyBase SpawnReal(Vector3 at)
    {
        EnemySO data = TempoPediaBook.Asset != null ? TempoPediaBook.Asset.Echo(MeleeKey) : null;
        if (data == null || data.prefab == null) return null;
        var holder = new GameObject("TestKabi");
        holder.SetActive(false);
        GameObject go = UnityEngine.Object.Instantiate(data.prefab, at, Quaternion.identity, holder.transform);
        EnemyBase e = go.GetComponent<EnemyBase>();
        if (e != null) e.enemyData = data;
        go.transform.SetParent(null, true);
        UnityEngine.Object.Destroy(holder);
        go.SetActive(true);
        return e;
    }

    // ---------------------------------------------------------------- pencere

    private static IEnumerator PanelChecks()
    {
        Check("pencere:acilir", TempoPediaPanel.Open("dusman." + MeleeKey));
        yield return Frames(8);
        Check("pencere:sayfa", TempoPediaPanel.CurrentPageId == "dusman." + MeleeKey, TempoPediaPanel.CurrentPageId);
        Check("pencere:satirVeIz", TempoPediaPanel.ShownLines >= 2 && TempoPediaPanel.ShownTraces >= 1,
            TempoPediaPanel.ShownLines + " satir, " + TempoPediaPanel.ShownTraces + " iz");
        Check("pencere:okunduIsaretlenir", S.IsRead(PediaRules.LineId(TempoPediaCatalog.ForEnemy(MeleeKey), 0)));

        foreach (PediaStyle style in new[] { PediaStyle.Nabiz, PediaStyle.Kirik, PediaStyle.Murekkep })
        {
            TempoPediaPanel.SetStyle(style);
            yield return Frames(4);
            TempoPediaPanel.ShowPage("dusman." + MeleeKey);
            yield return Frames(6);
            yield return ShotPanel("secenek_" + (int)style + "_" + style.ToString().ToLowerInvariant());
        }
        TempoPediaPanel.SetStyle(PediaStyle.Nabiz);
        yield return Frames(4);
        TempoPediaPanel.ShowPage("mekanik.parry");
        yield return Frames(6);
        Check("pencere:deneDugmesi", TempoPediaPanel.TrialButtonLabel == "Dene", TempoPediaPanel.TrialButtonLabel);
        yield return ShotPanel("sayfa_mekanik_parry_dene");
        TempoPediaPanel.ShowPage("silah:Starting Weapon");
        yield return Frames(6);
        Check("pencere:silahSayfasi", TempoPediaPanel.CurrentPageId == "silah:Starting Weapon", TempoPediaPanel.CurrentPageId);
        yield return ShotPanel("sayfa_silah");
        TempoPediaPanel.ShowCategory(PediaCategory.Dunya);
        yield return Frames(6);
        yield return ShotPanel("sayfa_dunya");

        AstralSliceInputRig.Tap(Key.Escape);
        yield return Frames(12);
        Check("pencere:EscKapatir", !TempoPediaPanel.IsOpen && !GamePause.IsPaused && !EscapeRouter.HasOpenPanel);
    }

    // ---------------------------------------------------------------- Dene

    private static IEnumerator TrialChecks(PlayerCombat player)
    {
        PediaTrial parry = TempoPediaCatalog.Trial("temel.parry");
        Check("dene:kilitliSira", !PediaRules.TrialAvailable(TempoPediaCatalog.Trial("temel.dash"), S));
        int killsBefore = S.Count(PediaRules.KillKey(MeleeKey));
        int parryBefore = S.Count(PediaRules.KeyParry);

        TempoPediaPanel.Open("mekanik.parry");
        yield return Frames(6);
        Check("dene:basladi", TempoPediaPanel.StartTrial(parry) && TempoPediaTrials.Active);
        yield return Frames(10);
        EnemyBase echo = TempoPediaTrials.CurrentEcho;
        Check("dene:pencereKapandi", !TempoPediaPanel.IsOpen && !GamePause.IsPaused);
        Check("dene:yanki", echo != null && TempoPediaTrials.IsEcho(echo) && echo.EnemyData != null && echo.EnemyData.damage == 0f && !echo.EnemyData.countsForProgression);

        // Yanki hasar vermez: can korumasi kapali, yanki yanindayken birkac saniye.
        healthGuard = false;
        player.currentHealth = player.maxHealth;
        float hp = player.currentHealth;
        if (echo != null)
        {
            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            Vector3 at = echo.transform.position + new Vector3(-1.1f, 0f, 0f);
            player.transform.position = at;
            if (rb != null) rb.position = at;
        }
        int telegraphs = 0;
        Action<float> onTele = _ => telegraphs++;
        if (echo != null) echo.OnAttackTelegraphed += onTele;
        yield return Seconds(5.0);
        if (echo != null) echo.OnAttackTelegraphed -= onTele;
        Check("dene:hasarYok", player.currentHealth >= hp - 0.01f, hp + " -> " + player.currentHealth);
        Check("dene:yankiSaldirir", telegraphs >= 1, telegraphs);
        healthGuard = true;
        yield return ShotWorld("dene_yanki", player.transform.position);
        yield return ShotHud("dene_serit");

        // Yanki olurse yeniden kurulur; sayilmaz.
        if (echo != null) echo.TakeDamage(999999f);
        yield return Seconds(2.2);
        EnemyBase again = TempoPediaTrials.CurrentEcho;
        Check("dene:yankiYenidenKurulur", again != null && again != echo && TempoPediaTrials.Active);
        Check("dene:yankiOldurmeSayilmaz", S.Count(PediaRules.KillKey(MeleeKey)) == killsBefore);

        // Ilerleme: Parry olgulari (Kusursuz da sayilir); Hub'da defter sayaci artmaz.
        CombatCore.Publish(CombatFactKind.Parry, 770200);
        CombatCore.Publish(CombatFactKind.PerfectParry, 770201);
        yield return Frames(4);
        Check("dene:ilerleme", TempoPediaTrials.Progress == 2, TempoPediaTrials.Progress);
        CombatCore.Publish(CombatFactKind.Dodge, 770202);
        yield return Frames(4);
        Check("dene:ilgisizSayilmaz", TempoPediaTrials.Progress == 2);
        CombatCore.Publish(CombatFactKind.Parry, 770203);
        yield return Seconds(0.3);
        yield return ShotHud("dene_tamam");
        yield return Seconds(2.0);
        Check("dene:tamamlandi", S.TrialDone(parry.id) && !TempoPediaTrials.Active);
        Check("dene:yankiKaldirildi", again == null || again.gameObject == null || !again.gameObject.activeInHierarchy);
        Check("dene:hubSayaciKirlenmez", S.Count(PediaRules.KeyParry) == parryBefore, S.Count(PediaRules.KeyParry) - parryBefore);
        PediaTrial next = PediaRules.NextTrial(TempoPediaCatalog.Trials, S);
        Check("dene:siradaki", next != null && next.id == "temel.dash", next != null ? next.id : null);
        Check("dene:kayittaKalir", SaveFileHas("temel.parry"));

        // Esc alistirmayi birakir; kayda yazmaz.
        Check("dene2:basladi", TempoPediaPanel.StartTrial(next) && TempoPediaTrials.Active);
        yield return Frames(10);
        AstralSliceInputRig.Tap(Key.Escape);
        yield return Frames(12);
        Check("dene2:EscBirakir", !TempoPediaTrials.Active && !S.TrialDone(next.id));
    }

    /// <summary>SaveManager'in kayit yolu (ozel uye; yansima).</summary>
    private static string SavePath()
    {
        PropertyInfo p = typeof(SaveManager).GetProperty("SaveFilePath", BindingFlags.Instance | BindingFlags.NonPublic);
        return p != null && SaveManager.Instance != null ? (string)p.GetValue(SaveManager.Instance) : string.Empty;
    }

    private static bool SaveFileHas(string text)
    {
        try
        {
            string path = SavePath();
            return File.Exists(path) && File.ReadAllText(path).Contains(text);
        }
        catch (Exception) { return false; }
    }

    // ---------------------------------------------------------------- goruntu

    /// <summary>Ekran ustu tuvali gecici kameraya baglayip cizer (batchmode'da ekran goruntusu yoktur; arka plan duz).</summary>
    private static IEnumerator ShotCanvas(Canvas canvas, string name, int width = 1600, int height = 900)
    {
        if (canvas == null) { Check("goruntu:" + name, false, "tuval yok"); yield break; }
        canvas = canvas.rootCanvas;
        RenderMode mode = canvas.renderMode;
        var camera = new GameObject("PediaShotCamera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0f, 5000f, 0f);
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.10f, 0.09f, 0.13f);
        camera.targetTexture = new RenderTexture(width, height, 24);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 5f;
        for (int i = 0; i < 3; i++) yield return null;
        Canvas.ForceUpdateCanvases();
        AssetStudioCapture.CaptureInfo info = AssetStudioCapture.CaptureCamera(camera, width, height, Shots + "/" + name + ".png", 0);
        Check("goruntu:" + name, info.ok, info.error);
        canvas.renderMode = mode;
        canvas.worldCamera = null;
        RenderTexture target = camera.targetTexture;
        camera.targetTexture = null;
        UnityEngine.Object.Destroy(camera.gameObject);
        UnityEngine.Object.Destroy(target);
        for (int i = 0; i < 3; i++) yield return null;
    }

    private static IEnumerator ShotPanel(string name)
    {
        GameObject root = TempoPediaPanel.Root;
        yield return ShotCanvas(root != null ? root.GetComponent<Canvas>() : null, name);
    }

    private static IEnumerator ShotHud(string name)
    {
        GameObject hud = GameObject.Find("TempoPediaTrialHud");
        yield return ShotCanvas(hud != null ? hud.GetComponent<Canvas>() : null, name);
    }

    private static IEnumerator ShotWorld(string name, Vector3 around)
    {
        yield return Frames(2);
        Shot(name, around);
    }

    /// <summary>Oyun kamerasindan tam kare ve cevreden kirpilmis yakin cekim.</summary>
    private static void Shot(string name, Vector3 around)
    {
        Camera cam = IsoStage.ActiveCamera != null ? IsoStage.ActiveCamera : Camera.main;
        string full = Shots + "/" + name + "_tam.png";
        AssetStudioCapture.CaptureInfo info = AssetStudioCapture.CaptureCamera(cam, 1600, 900, full, 0);
        Check("goruntu:" + name, info.ok, info.error);
        if (!info.ok || cam == null) return;
        Vector3 screen = IsoView.GameplayToScreen(around, 0.8f);
        float vx = screen.x / Mathf.Max(1, cam.pixelWidth), vy = screen.y / Mathf.Max(1, cam.pixelHeight);
        var tex = new Texture2D(2, 2);
        if (!tex.LoadImage(File.ReadAllBytes(full))) return;
        int w = 800, h = 450;
        int x = Mathf.Clamp(Mathf.RoundToInt(vx * tex.width) - w / 2, 0, tex.width - w);
        int y = Mathf.Clamp(Mathf.RoundToInt(vy * tex.height) - h / 2, 0, tex.height - h);
        var crop = new Texture2D(w, h, TextureFormat.RGBA32, false);
        crop.SetPixels(tex.GetPixels(x, y, w, h));
        crop.Apply();
        File.WriteAllBytes(Shots + "/" + name + ".png", crop.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(crop);
    }

    // ---------------------------------------------------------------- bitis

    private static void Finish(bool completed)
    {
        if (finished) return;
        finished = true;
        EditorApplication.update -= Tick;
        try { AstralSliceInputRig.End(); } catch (Exception) { }
        List<object> failed = checks.Cast<Dictionary<string, object>>().Where(c => !(bool)c["ok"]).Select(c => c["name"]).ToList();
        bool ok = completed && errors == 0 && checks.Count > 0 && failed.Count == 0;
        report["ok"] = ok;
        report["completed"] = completed;
        report["checks"] = checks;
        report["errors"] = errors;
        report["errorSamples"] = errorSamples;
        Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
        File.WriteAllText(ReportPath, AssetStudioShowcase.ToJson(report, 0));
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(new Dictionary<string, object>
        {
            ["step"] = "tempopedia-2b", ["ok"] = ok, ["completed"] = completed, ["checks"] = checks.Count,
            ["failed"] = failed, ["errors"] = errors, ["report"] = ReportPath
        }, -1));
        EditorApplication.Exit(ok ? 0 : 3);
    }
}
#endif
