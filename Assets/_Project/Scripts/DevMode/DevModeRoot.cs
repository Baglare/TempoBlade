#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Developer Mode koku: F12 ile acilan oyun ici panel (yalniz editor / development / test build). Ust serit (oturum,
/// build, FPS), sol gezinme (dokuz sabit kategori), orta inceleme alani, alt ortak zaman kontrolu ve filtreli olay
/// kaydi. Oyun alaninin sag tarafi acik kalir (gercek oda/Hub). Imlec panelin uzerindeyken oyuncu girdisi tutulur
/// (GameplayInputBlock); panel oyunu kendiliginden durdurmaz.
/// </summary>
[DefaultExecutionOrder(10000)]
public sealed class DevModeRoot : MonoBehaviour
{
    public static DevModeRoot Instance { get; private set; }
    public static bool Open => Instance != null && Instance.open;

    public readonly DevFrameStats Frames = new DevFrameStats(10f, 8192);
    public readonly List<DevCategory> Categories = new List<DevCategory>();

    private bool open;
    private int selected;
    private Vector2 mainScroll, logScroll;
    private bool logOpen = true;
    private string logFilter = "";
    private readonly bool[] logCats = { true, true, true, true, true, true };
    private float scale = 1f;
    private Rect navRect, mainRect, topRect, bottomRect;
    private const float NavW = 150f, MainW = 660f, TopH = 30f, BottomH = 170f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("DevMode");
        DontDestroyOnLoad(go);
        go.AddComponent<DevModeRoot>();
    }

    /// <summary>Test surucusu ve kisa yollar icin: kategoriyi turune gore bulur.</summary>
    public T Get<T>() where T : DevCategory
    {
        foreach (DevCategory c in Categories) if (c is T t) return t;
        return null;
    }

    public void SetOpen(bool value) { open = value; if (!open) GameplayInputBlock.Blocked = false; }

    public void Select<T>() where T : DevCategory
    {
        for (int i = 0; i < Categories.Count; i++) if (Categories[i] is T) selected = i;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DevTime.Bind(this);
        DevEventLog.EnsureListening();
        Categories.Add(new DevGeneralCategory());
        Categories.Add(new DevCharacterCategory());
        Categories.Add(new DevCombatCategory());
        Categories.Add(new DevEnemiesCategory());
        Categories.Add(new DevBossesCategory());
        Categories.Add(new DevProgressionCategory());
        Categories.Add(new DevWorldCategory());
        Categories.Add(new DevAssetLabCategory());
        Categories.Add(new DevTelemetryCategory());
        Categories.Add(new DevUIAcceptanceCategory());
        SceneManager.sceneLoaded += OnSceneLoaded;
        DevEventLog.Add(DevEventLog.Cat.Sistem, "Developer Mode hazır (F12). Build " + BuildInfo.Label + ".");
        Debug.Log("[DevMode] Hazir (F12). Oturum: " + DevSession.State + ", yalitim: " + SaveSandbox.Active);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        GameplayInputBlock.Blocked = false;
        Instance = null;
    }

    private void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (m == LoadSceneMode.Single) DevEventLog.Add(DevEventLog.Cat.Sistem, "Sahne: " + s.name);
    }

    private void OnApplicationQuit()
    {
        // Gercek ScriptableObject'lere yazilan gecici degerler editorde Play bitince asset'te kalmasin.
        foreach (DevCategory c in Categories) { try { c.OnSessionEnd(); } catch (System.Exception e) { Debug.LogException(e); } }
        DevTuning.RevertAll();
        DevTime.ResetAll();
    }

    private void Update()
    {
        Frames.Add(Time.realtimeSinceStartup, Time.unscaledDeltaTime * 1000f);
        DevSession.Tick();
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.f12Key.wasPressedThisFrame) SetOpen(!open);

        foreach (DevCategory c in Categories) { try { c.AlwaysTick(); } catch (System.Exception e) { Debug.LogException(e); } }
        if (open && selected < Categories.Count)
        {
            try { Categories[selected].Tick(); } catch (System.Exception e) { Debug.LogException(e); }
        }

        // Imlec panelin uzerindeyse ya da yazi alani odaktaysa oyuncu girdisi tutulur.
        bool block = false;
        if (open && Mouse.current != null)
        {
            Vector2 m = Mouse.current.position.ReadValue();
            Vector2 g = new Vector2(m.x, Screen.height - m.y) / Mathf.Max(0.01f, scale);
            block = topRect.Contains(g) || navRect.Contains(g) || mainRect.Contains(g) || bottomRect.Contains(g);
        }
        if (open && GUIUtility.keyboardControl != 0) block = true;
        GameplayInputBlock.Blocked = block;
    }

    private void LateUpdate() => DevTime.LateTick();

    private void OnGUI()
    {
        DevGui.Ensure();
        // Oyun alani ustune cizimler (panel kapali da olsa; secenekleri kategoriler tutar).
        foreach (DevCategory c in Categories) { try { c.DrawWorld(); } catch (System.Exception e) { Debug.LogException(e); } }
        if (!open) return;

        scale = Mathf.Clamp(Screen.height / 1080f, 0.7f, 2f);
        Matrix4x4 oldM = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float w = Screen.width / scale, h = Screen.height / scale;
        topRect = new Rect(0, 0, w, TopH);
        navRect = new Rect(0, TopH, NavW, h - TopH - BottomH);
        mainRect = new Rect(NavW, TopH, Mathf.Min(MainW, w - NavW), h - TopH - BottomH);
        bottomRect = new Rect(0, h - BottomH, Mathf.Min(NavW + MainW, w), BottomH);

        DrawTop(topRect);
        DrawNav(navRect);
        DrawMain(mainRect);
        DrawBottom(bottomRect);
        if (!string.IsNullOrEmpty(GUI.tooltip))
        {
            Vector2 mp = Event.current.mousePosition;
            GUI.Label(new Rect(mp.x + 14, mp.y + 8, 420, 44), GUI.tooltip, DevGui.Warn);
        }
        GUI.matrix = oldM;
    }

    private void DrawTop(Rect r)
    {
        GUI.DrawTexture(r, DevGui.Background);
        string state = DevSession.IsTest
            ? "<color=#22D3EE>TEST</color> · " + DevSession.KindLabel(DevSession.Kind)
            : "<color=#F5C35A>İNCELEME (salt okunur)</color>";
        float fps = Frames.AverageFps();
        string line = "DEVELOPER MODE · " + state + " · kayıt yalıtımı: " + (SaveSandbox.Active ? "AÇIK" : "kapalı")
                      + " · build " + BuildInfo.Label + " · sahne " + SceneManager.GetActiveScene().name
                      + " · FPS " + DevGui.F(fps, "0") + " (p95 " + DevGui.F(Frames.Percentile(95), "0.0") + " ms)"
                      + (DevTime.Paused ? " · <color=#EF4444>DURAKLATILDI</color>" : DevTime.Speed != 1f ? " · hız ×" + DevTime.Speed.ToString("0.##") : "");
        GUI.Label(new Rect(r.x + 8, r.y + 6, r.width - 16, r.height), line, DevGui.Body);
    }

    private void DrawNav(Rect r)
    {
        GUI.DrawTexture(r, DevGui.Background);
        GUILayout.BeginArea(new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 12));
        for (int i = 0; i < Categories.Count; i++)
        {
            bool on = GUILayout.Toggle(i == selected, Categories[i].Title, DevGui.Button, GUILayout.Height(30));
            if (on && i != selected) { selected = i; mainScroll = Vector2.zero; }
        }
        GUILayout.FlexibleSpace();
        DevGui.Note("F12: aç/kapat");
        GUILayout.EndArea();
    }

    private void DrawMain(Rect r)
    {
        GUI.DrawTexture(r, DevGui.Background);
        GUILayout.BeginArea(new Rect(r.x + 8, r.y + 6, r.width - 16, r.height - 10));
        mainScroll = GUILayout.BeginScrollView(mainScroll);
        if (selected < Categories.Count)
        {
            try { Categories[selected].Draw(); }
            catch (System.Exception e)
            {
                // IMGUI duzeni bozulmasin: hata yazilir, cizim surer.
                if (e is ExitGUIException) throw;
                GUILayout.Label("Çizim hatası: " + e.Message, DevGui.Bad);
                Debug.LogException(e);
            }
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawBottom(Rect r)
    {
        GUI.DrawTexture(r, DevGui.Background);
        GUILayout.BeginArea(new Rect(r.x + 8, r.y + 4, r.width - 16, r.height - 8));
        // Ortak zaman kontrolu.
        GUILayout.BeginHorizontal();
        GUILayout.Label("Zaman:", DevGui.Section, GUILayout.Width(56));
        if (DevGui.MutBtn(DevTime.Paused ? "Sürdür" : "Duraklat", 80)) DevGui.Result(DevTime.SetPaused(!DevTime.Paused, out string a), a);
        if (DevGui.MutBtn("+1 kare", 64)) DevGui.Result(DevTime.Step(1, out string b), b);
        if (DevGui.MutBtn("+10 kare", 70)) DevGui.Result(DevTime.Step(10, out string c), c);
        foreach (float s in new[] { 0.1f, 0.25f, 0.5f, 1f, 2f })
            if (DevGui.MutBtn("×" + s, 46)) DevGui.Result(DevTime.SetSpeed(s, out string d), d);
        GUILayout.Label("adım " + (DevTime.StepSeconds * 1000f).ToString("0.#") + " ms · son adım +" + (DevTime.LastStepGameAdvance * 1000f).ToString("0.#") + " ms oyun",
            DevGui.Small);
        GUILayout.FlexibleSpace();
        logOpen = DevGui.Check(logOpen, "Olay kaydı");
        GUILayout.EndHorizontal();
        if (DevGui.LastRefusal != null) GUILayout.Label(DevGui.LastRefusal, DevGui.Warn);
        if (logOpen) DrawLog();
        GUILayout.EndArea();
    }

    private void DrawLog()
    {
        GUILayout.BeginHorizontal();
        string[] names = { "Savaş", "Dev", "AI", "Sistem", "Hikâye", "Telemetri" };
        for (int i = 0; i < names.Length; i++) logCats[i] = GUILayout.Toggle(logCats[i], names[i], DevGui.Toggle, GUILayout.Width(74));
        GUILayout.Label("Süz:", DevGui.Small, GUILayout.Width(30));
        logFilter = GUILayout.TextField(logFilter, DevGui.Field, GUILayout.Width(140));
        if (GUILayout.Button("Temizle", DevGui.Button, GUILayout.Width(60))) DevEventLog.Clear();
        if (GUILayout.Button("Dosyaya yaz", DevGui.Button, GUILayout.Width(84)))
            DevEventLog.Add(DevEventLog.Cat.Sistem, "Olay kaydı yazıldı: " + DevPaths.Write("olaylar-" + DevPaths.Stamp() + ".tsv", DevEventLog.Dump()));
        GUILayout.EndHorizontal();
        logScroll = GUILayout.BeginScrollView(logScroll);
        IReadOnlyList<DevEventLog.Entry> all = DevEventLog.Entries;
        int shown = 0;
        for (int i = all.Count - 1; i >= 0 && shown < 60; i--)
        {
            DevEventLog.Entry e = all[i];
            if (!logCats[(int)e.cat]) continue;
            if (logFilter.Length > 0 && e.text.IndexOf(logFilter, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            GUILayout.Label(e.game.ToString("F2") + "s  [" + e.cat + "] " + e.text, DevGui.Mono);
            shown++;
        }
        GUILayout.EndScrollView();
    }
}
#endif
