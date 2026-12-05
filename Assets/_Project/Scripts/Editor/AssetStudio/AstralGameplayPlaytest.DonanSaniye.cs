using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Hat 3B (-tbDonanSaniye; Docs/design/donan-saniye.md): donan saniye oyunda. Hub'da an yok; kosunun ilk odasinda gercek bir
/// tehdit ilk uyarisini verince an kendiliginden baslar, oyun zamani durur (Time.time ilerlemez), kart ve halka ekranda;
/// sure dolunca kendiliginden biter, zaman cozulerek doner, an deftere yazilir ve bir daha gelmez. Bir tus ve Esc ani atlar
/// (Esc duraklatma menusunu acmaz). Ayardan kapaliyken tehditler gelir ama an gelmez; acilinca yine gelir. Hub'da defter
/// sayfasinda kenar notu yazili, "Dene" acik; butun yeni alistirmalarin yankisi dogar. Goruntuler: anaoyun/donan_saniye_*.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static readonly List<string> dsStarted = new List<string>();
    private static readonly List<(string id, bool skipped)> dsFinished = new List<(string, bool)>();
    private static readonly HashSet<string> dsOwners = new HashSet<string>();

    private static void DsOnStart(string id) => dsStarted.Add(id);
    private static readonly List<float> dsThaw = new List<float>();
    // An biterken (cozulme istegi verildikten hemen sonra) hiz okunur: yuklu makinede iki kare 0,6 sn'den uzun surebilir,
    // sonradan okunan hiz cozulmeyi kacirir (ds5 kosusu).
    private static void DsOnFinish(string id, bool skipped)
    {
        dsFinished.Add((id, skipped));
        dsThaw.Add(GamePause.IsPaused ? 0f : Time.timeScale);
    }

    private static IEnumerator DonanSaniyeScenario()
    {
        report["schema"] = "tb.donan-saniye/1";
        report["generatedAt"] = System.DateTime.Now.ToString("s");
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || SaveManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        Check("ds:batchBastirmasiYok", !DonanSaniye.SuppressedInBatch);
        report["ds:ayarOnceden"] = PlayerPrefs.HasKey("TempoBlade.DonanSaniye") ? (object)TempoSettings.DonanSaniye : "yok (varsayilan)";
        Check("ds:ayarVarsayilanAcik", PlayerPrefs.HasKey("TempoBlade.DonanSaniye") || TempoSettings.DonanSaniye);
        TempoSettings.DonanSaniye = true;
        DonanSaniye.Started -= DsOnStart;
        DonanSaniye.Started += DsOnStart;
        DonanSaniye.Finished -= DsOnFinish;
        DonanSaniye.Finished += DsOnFinish;
        dsStarted.Clear();
        dsFinished.Clear();
        dsThaw.Clear();
        SaveData d = SaveManager.Instance.data;
        TempoPediaSaveState s = TempoPediaBook.State;
        DonanSaniyeRules.ResetShown(s, d.totalRunsPlayed); // ayni test kaydinda onceki kosudan kalan bayrak olmasin
        report["ds:kosuSayisi"] = d.totalRunsPlayed;

        // Hub: an yok (tehdit yok, kural da Hub'da calismaz).
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null, 15);
        yield return Seconds(1.0);
        yield return F8();
        yield return Seconds(1.0);
        Check("ds:hubdaAnYok", DonanSaniye.PlayCount == 0 && !DonanSaniye.Active);
        Object.FindAnyObjectByType<HubManager>().StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null, 20);
        keepAlive = true;
        report["ds:oda"] = AstralRoom.Current != null ? AstralRoom.Current.name : null;

        // 1) Dogal an: oyuncu durur, ilk odanin dusmanlari saldirir.
        var durumlar = new HashSet<string>();
        yield return DsWaitMoment(40f, durumlar);
        report["ds:durumlar"] = string.Join(" | ", durumlar);
        Check("ds:dogalTetik", DonanSaniye.Active, DonanSaniye.Active ? DonanSaniye.LastId
            : "dusman " + EnemyBase.ActiveEnemies.Count + ", tehdit " + OpenThreatCount() + ", durum " + DonanSaniye.Durum);
        if (!DonanSaniye.Active) yield break;
        string first = DonanSaniye.Current.id;
        report["ds:ilkAn"] = first;
        Check("ds:ilkAnIlkOdadan", new[] { DonanSaniyeRules.Er, DonanSaniyeRules.Atilgan, DonanSaniyeRules.Buyucu, DonanSaniyeRules.Kor,
            DonanSaniyeRules.Kizil }.Contains(first), first);
        float gameAt = Time.time;
        int frameAt = Time.frameCount;
        yield return Seconds(0.6);
        Check("ds:zamanDurdu", Time.timeScale == 0f && Mathf.Approximately(Time.time, gameAt) && GamePause.IsPaused,
            "timeScale " + Time.timeScale + ", oyunZamani " + (Time.time - gameAt).ToString("F3") + ", kare " + (Time.frameCount - frameAt));
        Check("ds:kartVeHalkaGorunur", DonanSaniye.ViewVisible);
        Check("ds:tehditAcik", OpenThreatCount() > 0, OpenThreatCount());
        yield return DsShot("donan_saniye_01_" + first);
        yield return Until(() => !DonanSaniye.Active, 8);
        Check("ds:kendiligindenBiter", !DonanSaniye.Active && dsFinished.Count == 1 && !dsFinished[0].skipped,
            DonanSaniye.LastRealSeconds.ToString("F2"));
        Check("ds:sureYaklasikTutar", DonanSaniye.LastRealSeconds >= DonanSaniye.Ayar.holdSeconds - 0.1f
            && DonanSaniye.LastRealSeconds <= DonanSaniye.Ayar.holdSeconds + 2.0f, DonanSaniye.LastRealSeconds.ToString("F2"));
        float thaw = dsThaw.Count > 0 ? dsThaw[0] : -1f;
        report["ds:cozulmeHizi"] = thaw;
        Check("ds:zamanCozulerekDoner", thaw > 0f && thaw < 1f, thaw);
        yield return Seconds(1.2);
        Check("ds:zamanTamDoner", Time.timeScale > 0.9f || (HitStopManager.Instance != null && HitStopManager.Instance.IsActive), Time.timeScale);
        DonanSaniyeAn a1 = DonanSaniyeRules.Get(first);
        PediaPage page1 = TempoPediaCatalog.Get(a1.pageId);
        PediaLine note1 = page1?.lines.FirstOrDefault(l => l.gate == PediaGate.Moment && l.counter == DonanSaniyeRules.LineKey(first));
        Check("ds:deftereYazildi", s.HasFlag(DonanSaniyeRules.ShownFlag(first)) && note1 != null
            && PediaRules.LineOpen(page1, note1, s, TempoPediaBook.Tuning), a1.pageId);
        Check("ds:tavanSayaci", s.Count(DonanSaniyeRules.ShownCount) == 1 && DonanSaniye.ShownThisRun == 1);

        // Aralik dolmadan ikinci an yok (25 sn); sonra aralik kisaltilir: ayni an tekrar gelmez.
        yield return Seconds(4.0);
        Check("ds:aralikIcindeAnYok", dsStarted.Count == 1, dsStarted.Count);
        DonanSaniye.Ayar.minGapSeconds = 0f;
        DonanSaniye.Ayar.perRunCap = 99;

        // 2) Tusla atlama: siradaki an (dogal; gelmezse elle) yarim saniye sonra Bosluk ile atlanir.
        yield return DsWaitMoment(20f, null);
        if (!DonanSaniye.Active) ForceMoment(DonanSaniyeRules.Kizil);
        Check("ds:ikinciAnFarkli", DonanSaniye.Active && DonanSaniye.Current.id != first, DonanSaniye.Current?.id);
        report["ds:ikinciAn"] = DonanSaniye.Current?.id;
        yield return Seconds(0.6);
        AstralSliceInputRig.Tap(Key.Space);
        yield return Until(() => !DonanSaniye.Active, 2);
        Check("ds:tuslaAtlanir", !DonanSaniye.Active && DonanSaniye.LastSkipped && DonanSaniye.LastRealSeconds < 1.5f,
            DonanSaniye.LastRealSeconds.ToString("F2"));
        Check("ds:atlayincaOyunSurer", !GamePause.IsPaused);

        // 3) Esc atlar, duraklatma menusu acilmaz.
        yield return Seconds(0.5);
        if (!DonanSaniye.Active) ForceMoment(DonanSaniyeRules.Nisanci);
        yield return Seconds(0.6);
        AstralSliceInputRig.Tap(Key.Escape);
        yield return Until(() => !DonanSaniye.Active, 2);
        yield return Seconds(0.3);
        Check("ds:EscIleAtlanir", !DonanSaniye.Active && DonanSaniye.LastSkipped);
        Check("ds:EscMenuyuAcmaz", PauseManager.Instance == null || !PauseManager.Instance.IsMenuOpen);
        if (PauseManager.Instance != null && PauseManager.Instance.IsMenuOpen) PauseManager.Instance.TogglePause();
        yield return Seconds(0.3);

        // 4) Ayardan kapali: tehditler gelir, an gelmez. Gosterilenler sifirlanir ki gelecek an kalsin.
        TempoSettings.DonanSaniye = false;
        DonanSaniyeRules.ResetShown(s, d.totalRunsPlayed);
        int playsOff = DonanSaniye.PlayCount;
        int threatsSeen = 0;
        double offUntil = EditorApplication.timeSinceStartup + 8.0;
        double nudgeAt = EditorApplication.timeSinceStartup + 2.0;
        while (EditorApplication.timeSinceStartup < offUntil)
        {
            threatsSeen = Mathf.Max(threatsSeen, OpenThreatCount());
            if (threatsSeen == 0 && EditorApplication.timeSinceStartup > nudgeAt) { DsNearEnemy(); nudgeAt += 3.0; }
            yield return null;
        }
        Check("ds:kapaliykenAnYok", DonanSaniye.PlayCount == playsOff && !DonanSaniye.Active, DonanSaniye.PlayCount - playsOff);
        Check("ds:kapaliykenTehditVardi", threatsSeen > 0, threatsSeen);
        TempoSettings.DonanSaniye = true;
        yield return DsWaitMoment(20f, null);
        Check("ds:acilincaYineGelir", DonanSaniye.Active, DonanSaniye.Current?.id);
        if (DonanSaniye.Active)
        {
            string id3 = DonanSaniye.Current.id;
            if (id3 != first) yield return DsShot("donan_saniye_02_" + id3);
            DonanSaniye.Skip();
        }
        yield return Seconds(0.3);

        // 5) Bir tehdit turu icin butun anlar elle: her biri gorunur, biter, deftere yazilir (gorunum her konumda kurulur).
        DonanSaniye.Ayar.holdSeconds = 0.8f;
        TempoSettings.DonanSaniye = false; // elle baslatilan anlarin arasina dogal an girmesin (PlayForTest ayara bakmaz)
        foreach (DonanSaniyeAn a in DonanSaniyeRules.Anlar)
        {
            ForceMoment(a.id);
            yield return Seconds(0.2);
            bool visible = DonanSaniye.ViewVisible;
            yield return Until(() => !DonanSaniye.Active, 3);
            Check("ds:elle:" + a.id, visible && !DonanSaniye.Active && s.Count(DonanSaniyeRules.LineKey(a.id)) >= 1);
        }
        DonanSaniye.Ayar = DonanSaniyeAyar.Default;
        TempoSettings.DonanSaniye = true;
        keepAlive = false;

        // 6) Hub: defter sayfasi kenar notunu gosterir, "Dene" acik; yeni alistirmalarin yankisi dogar.
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null && Player() != null, 15);
        yield return Seconds(1.5);
        Check("ds:hubaDonunceDurmaz", !DonanSaniye.Active);
        Check("ds:panelAcildi", TempoPediaPanel.Open(a1.pageId) && TempoPediaPanel.IsOpen, TempoPediaPanel.CurrentPageId);
        yield return Seconds(0.4);
        int openLines = page1.lines.Count(l => PediaRules.LineOpen(page1, l, s, TempoPediaBook.Tuning));
        Check("ds:panelNotuCizer", TempoPediaPanel.ShownLines == openLines && openLines >= 2, TempoPediaPanel.ShownLines + "/" + openLines);
        Check("ds:panelDeneVar", !string.IsNullOrEmpty(TempoPediaPanel.TrialButtonLabel), TempoPediaPanel.TrialButtonLabel);
        GameObject panelRoot = TempoPediaPanel.Root;
        yield return DsShotCanvas(panelRoot != null ? panelRoot.GetComponent<Canvas>() : null, "donan_saniye_03_defter_" + first);
        TempoPediaPanel.Close();
        yield return Seconds(0.4);

        foreach (PediaTrial t in TempoPediaCatalog.Trials.Where(x => x.track == TempoPediaCatalog.TrackMoment))
        {
            bool started = TempoPediaPanel.StartTrial(t);
            yield return Seconds(0.6);
            EnemyBase echo = TempoPediaTrials.CurrentEcho;
            string type = echo != null && echo.EnemyData != null ? echo.EnemyData.name : null;
            Check("ds:dene:" + t.id, started && TempoPediaTrials.Active && type == t.echoEnemy, type);
            if (t.id == TempoPediaCatalog.TrialRed && echo != null)
            {
                yield return Seconds(1.2);
                Shot("donan_saniye_04_dene_kizil");
            }
            TempoPediaTrials.Cancel();
            yield return Seconds(0.4);
        }
        Check("ds:hubdaHalaAnYok", !DonanSaniye.Active);
        report["ds:anlar"] = dsStarted.ToList();
        DonanSaniye.Started -= DsOnStart;
        DonanSaniye.Finished -= DsOnFinish;
        Check("senaryoBitti", true);
    }

    private static int OpenThreatCount()
    {
        var list = new List<ThreatRecord>();
        CombatCore.Threats?.CollectOpen(list);
        return list.Count;
    }

    private static void ForceMoment(string id)
    {
        EnemyBase e = Living().FirstOrDefault();
        DonanSaniye.PlayForTest(id, e);
    }

    /// <summary>
    /// Donmus kare + donan saniye katmani tek goruntude: oyun kamerasi bir hedef dokuya cizer, katman o kameraya baglanir
    /// (batchmode'da ekran ustu tuval yakalanmaz). Konumlar hedefin boyunda hesaplansin diye birkac kare beklenir.
    /// </summary>
    /// <summary>Dogal an bekler. Uc saniye tehdit gelmezse oyuncuyu en yakin dusmanin yanina koyar (dusman onu
    /// fark etmeyebilir); ani yine dusmanin gercek saldirisi tetikler.</summary>
    private static IEnumerator DsWaitMoment(float seconds, HashSet<string> durumlar)
    {
        float start = Time.realtimeSinceStartup, quietSince = start;
        while (!DonanSaniye.Active && Time.realtimeSinceStartup - start < seconds)
        {
            if (durumlar != null && durumlar.Count < 40) durumlar.Add(DonanSaniye.Durum);
            if (OpenThreatCount() > 0) quietSince = Time.realtimeSinceStartup;
            else if (Time.realtimeSinceStartup - quietSince > 3f)
            {
                DsNearEnemy();
                quietSince = Time.realtimeSinceStartup;
            }
            yield return null;
        }
    }

    private static void DsNearEnemy()
    {
        if (Player() == null) return;
        Vector2 p = Player().transform.position;
        EnemyBase best = null;
        float bestD = float.MaxValue;
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
        {
            if (e == null || !e.IsAlive) continue;
            float dd = Vector2.Distance(p, e.transform.position);
            if (dd < bestD) { bestD = dd; best = e; }
        }
        if (best == null || bestD < 3f) return;
        Vector2 at = (Vector2)best.transform.position + (p - (Vector2)best.transform.position).normalized * 2.4f;
        PlacePlayer(at);
        report["ds:yaklastirma"] = (report.TryGetValue("ds:yaklastirma", out object n) ? (int)n : 0) + 1;
    }

    private static IEnumerator DsShot(string name)
    {
        Camera cam = IsoStage.ActiveCamera != null ? IsoStage.ActiveCamera : Camera.main;
        Canvas canvas = DonanSaniye.ViewCanvas;
        if (cam == null || canvas == null) { Check("goruntu:" + name, false, "kamera ya da tuval yok"); yield break; }
        const int W = 1600, H = 900;
        var rt = new RenderTexture(new RenderTextureDescriptor(W, H, GraphicsFormat.R8G8B8A8_SRGB, 24) { msaaSamples = 1, sRGB = true });
        var ui = new RenderTexture(new RenderTextureDescriptor(W, H, GraphicsFormat.R8G8B8A8_SRGB, 24) { msaaSamples = 1, sRGB = true });
        rt.Create();
        ui.Create();
        RenderTexture prevTarget = cam.targetTexture;
        RenderMode mode = canvas.renderMode;

        // Sahne kamerasi yalniz 3B katmanlarini cizer (maske ve cizici filtresi): an katmani ayri bir kamerayla
        // once siyah, sonra beyaz zeminde cizilir; ikisinin farki saydamligi verir, katman oyun karesine birebir bindirilir.
        // Oyun kamerasi ayni boyutta hedefe cizmeyi surdurur ki gorunum ekran konumlarini bu boyuta gore kursun.
        cam.targetTexture = rt;
        var uiCam = new GameObject("DsShotUiCamera").AddComponent<Camera>();
        uiCam.transform.position = new Vector3(0f, 5000f, 0f);
        uiCam.orthographic = true;
        uiCam.clearFlags = CameraClearFlags.SolidColor;
        uiCam.cullingMask = ~0;
        uiCam.targetTexture = ui;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = uiCam;
        canvas.planeDistance = 5f;

        uiCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        for (int i = 0; i < 4; i++) yield return null;
        Canvas.ForceUpdateCanvases();
        Texture2D game = DsRead(rt, W, H);
        Texture2D black = DsRead(ui, W, H);
        uiCam.backgroundColor = new Color(1f, 1f, 1f, 0f);
        for (int i = 0; i < 2; i++) yield return null;
        Texture2D white = DsRead(ui, W, H);

        Color32[] g = game.GetPixels32(), k = black.GetPixels32(), w = white.GetPixels32();
        double cover = 0;
        for (int i = 0; i < g.Length; i++)
        {
            // Normal karistirmada: siyah = c*a, beyaz = c*a + (1-a)*255 -> 1-a = (beyaz-siyah)/255.
            float inv = Mathf.Clamp01(((w[i].r - k[i].r) + (w[i].g - k[i].g) + (w[i].b - k[i].b)) / (3f * 255f));
            g[i] = new Color32((byte)Mathf.Min(255f, k[i].r + inv * g[i].r), (byte)Mathf.Min(255f, k[i].g + inv * g[i].g),
                (byte)Mathf.Min(255f, k[i].b + inv * g[i].b), 255);
            cover += 1f - inv;
        }
        cover /= g.Length;
        game.SetPixels32(g);
        game.Apply(false, false);
        string path = AssetStudioCapture.WritePng(game, Shots + "/" + name + ".png");
        report["ds:katmanOrtuyor:" + name] = cover;
        Check("goruntu:" + name, cover > 0.05, path + " katman ortusu " + cover.ToString("F2"));
        Object.DestroyImmediate(game);
        Object.DestroyImmediate(black);
        Object.DestroyImmediate(white);
        canvas.renderMode = mode;
        canvas.worldCamera = null;
        cam.targetTexture = prevTarget;
        uiCam.targetTexture = null;
        Object.Destroy(uiCam.gameObject);
        rt.Release();
        ui.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(ui);
        yield return null;
    }

    private static Texture2D DsRead(RenderTexture rt, int w, int h)
    {
        RenderTexture prevActive = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
        tex.Apply(false, false);
        RenderTexture.active = prevActive;
        return tex;
    }

    /// <summary>Ekran ustu tuvali gecici kameraya baglayip cizer (defter penceresi).</summary>
    private static IEnumerator DsShotCanvas(Canvas canvas, string name)
    {
        if (canvas == null) { Check("goruntu:" + name, false, "tuval yok"); yield break; }
        canvas = canvas.rootCanvas;
        RenderMode mode = canvas.renderMode;
        var camera = new GameObject("DsShotCamera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0f, 5000f, 0f);
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.10f, 0.09f, 0.13f);
        camera.targetTexture = new RenderTexture(1600, 900, 24);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 5f;
        for (int i = 0; i < 3; i++) yield return null;
        Canvas.ForceUpdateCanvases();
        AssetStudioCapture.CaptureInfo info = AssetStudioCapture.CaptureCamera(camera, 1600, 900, Shots + "/" + name + ".png", 0);
        Check("goruntu:" + name, info.ok, info.error);
        canvas.renderMode = mode;
        canvas.worldCamera = null;
        RenderTexture target = camera.targetTexture;
        camera.targetTexture = null;
        Object.Destroy(camera.gameObject);
        Object.Destroy(target);
        for (int i = 0; i < 3; i++) yield return null;
    }
}
