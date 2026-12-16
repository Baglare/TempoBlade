#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Developer Mode koku: F12 ile acilan oyun ici panel (yalniz editor / development / test build). Ust serit (oturum,
/// build, FPS), sol gezinme (dokuz sabit kategori), orta inceleme alani, ust ortak zaman kontrolu ve filtreli olay
/// kaydi. Oyun alaninin ortasi acik kalir (gercek oda/Hub). Imlec panelin uzerindeyken oyuncu girdisi tutulur
/// (GameplayInputBlock); panel oyunu kendiliginden durdurmaz.
/// </summary>
[DefaultExecutionOrder(10000)]
public sealed class DevModeRoot : MonoBehaviour
{
    public static DevModeRoot Instance { get; private set; }
    public static bool Open => Instance != null && Instance.open;

    public readonly DevFrameStats Frames = new DevFrameStats(10f, 8192);
    public readonly List<DevCategory> Categories = new List<DevCategory>();

    private readonly DevUIAcceptanceCategory acceptance = new DevUIAcceptanceCategory();
    private DevCategory Active => selected < 0 ? acceptance : Categories[selected];
    private bool open;
    private int selected;
    private Vector2 mainScroll, logScroll;
    private bool logOpen = true;
    private string logFilter = "";
    private readonly bool[] logCats = { true, true, true, true, true, true };
    private float scale = 1f;
    private Rect navRect, mainRect, topRect, bottomRect;
    private const float NavW = 242f, MainW = 662f, TopH = 64f, BottomH = 186f;
    private static readonly string[] Filters = { "Savaş", "Dev", "AI", "Sistem", "Hikâye", "Telemetri" };
    private static readonly float[] Rates = { 0.1f, 0.25f, 0.5f, 1f, 2f };
    private Vector2 navScroll;
    private float fps = float.NaN, p95 = float.NaN, nextSample;

    private void SelectIndex(int index)
    {
        if (index == selected) return;
        selected = index;
        mainScroll = Vector2.zero;
        GUIUtility.keyboardControl = 0;
    }

    private bool Matches(DevEventLog.Entry entry) =>
        logCats[(int)entry.cat] && (logFilter.Length == 0 ||
            entry.text.IndexOf(logFilter, System.StringComparison.OrdinalIgnoreCase) >= 0);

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
        return acceptance as T;
    }

    public void SetOpen(bool value)
    {
        open = value;
        if (!value)
        {
#if UNITY_EDITOR
            DevPointerTrace.Stop();
#endif
            editing = false;
            DevGui.ResetPointer();
        }
    }

    public void Select<T>() where T : DevCategory
    {
        if (acceptance is T) { SelectIndex(-1); return; }
        for (int i = 0; i < Categories.Count; i++) if (Categories[i] is T) SelectIndex(i);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DevGui.ResetPointer();
        click = new InputAction(type: InputActionType.PassThrough, binding: "<Mouse>/leftButton");
        click.performed += OnPointer;
        click.Enable();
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
        SceneManager.sceneLoaded += OnSceneLoaded;
        DevEventLog.Add(DevEventLog.Cat.Sistem, "Developer Mode hazır (F12). Build " + BuildInfo.Label + ".");
        Debug.Log("[DevMode] Hazir (F12). Oturum: " + DevSession.State + ", yalitim: " + SaveSandbox.Active);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
#if UNITY_EDITOR
        DevPointerTrace.Stop();
#endif
        click.Dispose();
        DevGui.ResetPointer();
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
        if (open && Time.realtimeSinceStartup >= nextSample)
        {
            fps = Frames.AverageFps();
            p95 = Frames.Percentile(95);
            nextSample = Time.realtimeSinceStartup + 0.25f;
        }
        DevSession.Tick();
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.f12Key.wasPressedThisFrame)
        {
#if UNITY_EDITOR
            if (kb.shiftKey.isPressed && !DevSession.IsTest) DevPointerTrace.Toggle();
            else
#endif
            SetOpen(!open);
        }

        foreach (DevCategory c in Categories) { try { c.AlwaysTick(); } catch (System.Exception e) { Debug.LogException(e); } }
        if (open && selected < Categories.Count)
        {
            try { Active.Tick(); } catch (System.Exception e) { Debug.LogException(e); }
        }
    }

    private InputAction click;
    private bool editing;

    private void OnPointer(InputAction.CallbackContext ctx)
    {
        if (!open || !(ctx.control.device is Mouse mouse)) return;
        DevGui.Pointer(mouse, Pointer(mouse), ctx.ReadValueAsButton());
    }

    private bool OverPanel(Vector2 point)
    {
        Vector2 g = point / Mathf.Max(0.01f, scale);
        return topRect.Contains(g) || navRect.Contains(g) || mainRect.Contains(g) || bottomRect.Contains(g);
    }

    private static Vector2 Pointer(Mouse mouse)
    {
        Vector2 p = mouse.position.ReadValue();
        return new Vector2(p.x, Screen.height - p.y);
    }

    public bool BlocksInput() => editing || DevGui.PointerCaptured ||
        (Mouse.current != null && OverPanel(Pointer(Mouse.current)));

    private void LateUpdate() => DevTime.LateTick();

    private void OnGUI()
    {
        DevGui.Ensure();
        // Oyun alani ustune cizimler (panel kapali da olsa; secenekleri kategoriler tutar).
        foreach (DevCategory c in Categories) { try { c.DrawWorld(); } catch (System.Exception e) { Debug.LogException(e); } }
        if (!open) return;

        scale = Mathf.Min(Screen.width / 1840f, Screen.height / 960f);
        if (scale <= 0) return;
#if UNITY_EDITOR
        if (DevPointerTrace.Active) DevPointerTrace.GuiEvent(scale);
#endif
        Matrix4x4 oldM = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        float w = Screen.width / scale, h = Screen.height / scale;
        topRect = new Rect(0, 0, w, TopH);
        float pad = UITokens.Space2;
        float panelHeight = h - TopH - 2 * pad - (SceneManager.GetActiveScene().name == "Gameplay" ? 168 : 0);
        navRect = new Rect(pad, TopH + pad, NavW, panelHeight);
        mainRect = new Rect(w - MainW - pad, navRect.y, MainW, panelHeight);
        float logHeight = (logOpen ? BottomH : 44) + (DevGui.LastRefusal != null ? 44 : 0);
        bottomRect = new Rect(navRect.xMax + pad, navRect.yMax - logHeight, mainRect.x - navRect.xMax - 2 * pad, logHeight);

        DevGui.BeginControls(scale);
        DrawTop(topRect);
        DrawNav(navRect);
        DrawMain(mainRect);
        DrawBottom(bottomRect);
        DevGui.EndControls();
        if (!string.IsNullOrEmpty(GUI.tooltip))
        {
            Vector2 mp = Event.current.mousePosition;
            GUI.Label(new Rect(Mathf.Min(w - 425, mp.x + 14), Mathf.Min(h - 48, mp.y + 8), 420, 44), GUI.tooltip, DevGui.Warn);
        }
        editing = GUIUtility.keyboardControl != 0;
        GUI.matrix = oldM;
#if UNITY_EDITOR
        if (DevPointerTrace.Active) DevPointerTrace.Draw();
#endif
    }

    private void DrawTop(Rect r)
    {
        DevGui.Panel(r);
        GUILayout.BeginArea(new Rect(16, 8, r.width - 32, r.height - 12));
        GUILayout.BeginHorizontal();
        GUILayout.BeginVertical(GUILayout.Width(210));
        GUILayout.Label("TEMPOBLADE", DevGui.Brand);
        DevGui.Note("DEVELOPER MODE    /    F12");
        GUILayout.EndVertical();
        GUILayout.BeginVertical(GUILayout.Width(225));
        GUILayout.Label(SaveSandbox.Active ? "YALITIM AÇIK" : "NORMAL KAYIT", SaveSandbox.Active ? DevGui.Ok : DevGui.Warn);
        DevGui.Note(DevSession.IsTest ? DevSession.KindLabel(DevSession.Kind) : "Salt okunur inceleme");
        GUILayout.EndVertical();
        GUILayout.BeginVertical(GUILayout.Width(376));
        GUILayout.Label(DevGui.F(fps, "0.0") + " FPS   P95 " + DevGui.F(p95, "0.0") + " ms", DevGui.Mono);
        string build = SceneManager.GetActiveScene().name + "   /   " + BuildInfo.Label;
        GUILayout.Label(new GUIContent(build.Length <= 46 ? build : build.Substring(0, 43) + "…", BuildInfo.Label), DevGui.Small);
        GUILayout.EndVertical();
        GUILayout.FlexibleSpace();
        GUILayout.BeginVertical(GUILayout.Width(258));
        GUILayout.Label(DevTime.Paused ? "DURAKLATILDI" : "ZAMAN    ×" + DevTime.Speed.ToString("0.##"), DevTime.Paused ? DevGui.Warn : DevGui.Section);
        DevGui.Note("Adım " + (DevTime.StepSeconds * 1000f).ToString("0.#") + " ms   /   Son +" + (DevTime.LastStepGameAdvance * 1000f).ToString("0.#") + " ms oyun");
        GUILayout.EndVertical();
        if (DevGui.MutBtn(DevTime.Paused ? "Sürdür" : "Duraklat", 80)) DevGui.Result(DevTime.SetPaused(!DevTime.Paused, out string a), a);
        if (DevGui.MutBtn("+1 kare", 64)) DevGui.Result(DevTime.Step(1, out string b), b);
        if (DevGui.MutBtn("+10 kare", 70)) DevGui.Result(DevTime.Step(10, out string c), c);
        foreach (float speed in Rates)
        {
            bool current = !DevTime.Paused && Mathf.Approximately(DevTime.Speed, speed);
            if (DevGui.MutBtn("×" + speed, 60, current)) DevGui.Result(DevTime.SetSpeed(speed, out string why), why);
        }
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    private void DrawNav(Rect r)
    {
        DevGui.Panel(r);
        GUILayout.BeginArea(new Rect(r.x + 12, r.y + 14, r.width - 24, r.height - 28));
        GUILayout.Label("TEST ARAÇLARI", DevGui.Brand);
        GUILayout.Space(UITokens.Space3);
        navScroll = GUILayout.BeginScrollView(navScroll);
        for (int i = 0; i < Categories.Count; i++)
        {
            string prefix = (i + 1).ToString("00") + "    ";
            if (DevGui.Switch(i == selected, prefix + Categories[i].Title, DevGui.Nav, GUILayout.Height(46)))
                SelectIndex(i);
#if UNITY_EDITOR
            DevGui.Observe(Categories[i].Title);
#endif
        }
        DevGui.Sec("Ekran denetimleri");
        if (DevGui.Switch(selected < 0, acceptance.Title, DevGui.Button, GUILayout.Height(34))) SelectIndex(-1);
        GUILayout.EndScrollView();
        if (DevGui.Push("Paneli gizle     F12", DevGui.Button, GUILayout.Height(36))) SetOpen(false);
        GUILayout.EndArea();
    }

    private void DrawMain(Rect r)
    {
        DevGui.Panel(r);
        GUILayout.BeginArea(new Rect(r.x + 8, r.y + 6, r.width - 16, r.height - 10));
        mainScroll = GUILayout.BeginScrollView(mainScroll);
        if (selected < Categories.Count)
        {
            try { Active.Draw(); }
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
        DevGui.Panel(r);
        GUILayout.BeginArea(new Rect(r.x + 8, r.y + 4, r.width - 16, r.height - 8));
        GUILayout.BeginHorizontal();
        if (DevGui.Btn(logOpen ? "−  OLAY KAYDI" : "+  OLAY KAYDI", 144)) logOpen = !logOpen;
        GUILayout.Label("Ara", DevGui.Small, GUILayout.Width(32));
        logFilter = GUILayout.TextField(logFilter, DevGui.Field);
        if (DevGui.Btn("Sıfırla", 62))
        {
            logFilter = "";
            for (int i = 0; i < logCats.Length; i++) logCats[i] = true;
            logScroll = Vector2.zero;
            GUI.FocusControl(null);
        }
        if (DevGui.Btn("Kaydı temizle", 110)) DevEventLog.Clear();
        if (DevGui.Btn("Tümünü yaz", 104))
            DevEventLog.Add(DevEventLog.Cat.Sistem, "Olay kaydı yazıldı: " + DevPaths.Write("olaylar-" + DevPaths.Stamp() + ".tsv", DevEventLog.Dump()));
        GUILayout.EndHorizontal();
        if (DevGui.LastRefusal != null) GUILayout.Label(DevGui.LastRefusal, DevGui.Warn);
        if (logOpen) DrawLog();
        GUILayout.EndArea();
    }

    private void DrawLog()
    {
        GUILayout.BeginHorizontal();
        for (int i = 0; i < Filters.Length; i++) logCats[i] = DevGui.Check(logCats[i], Filters[i]);
        GUILayout.Label("Son 60 eşleşme · tekrar garantisi yok", DevGui.Small);
        GUILayout.EndHorizontal();
        logScroll = GUILayout.BeginScrollView(logScroll);
        IReadOnlyList<DevEventLog.Entry> all = DevEventLog.Entries;
        int shown = 0;
        for (int i = all.Count - 1; i >= 0 && shown < 60; i--)
        {
            DevEventLog.Entry e = all[i];
            if (!Matches(e)) continue;
            GUILayout.BeginHorizontal();
            GUILayout.Label(e.game.ToString("F2") + "s", DevGui.Mono, GUILayout.Width(90));
            GUILayout.Label(Filters[(int)e.cat], DevGui.Section, GUILayout.Width(96));
            GUILayout.Label(e.text, DevGui.LogText);
            GUILayout.EndHorizontal();
            shown++;
        }
        if (shown == 0) DevGui.Note("Filtrelerle eşleşen olay yok.");
        GUILayout.EndScrollView();
    }
}
#endif
