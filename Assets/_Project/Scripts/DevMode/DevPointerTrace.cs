#if UNITY_EDITOR
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// Yalnız açıkça etkinleştirilen editör tanısı. Normal girişe olay eklemez.
internal static class DevPointerTrace
{
    private const string MenuPath = "TempoBlade/Developer Mode/Fare tanısı (geçişsiz)";
    internal static bool Active { get; private set; }
    private static string last;
    private static int rawCount, actions, callbacks;
    private static Rect first, second;
    private static int firstFrame;
    private static string firstInfo, secondInfo;
    private static float scale;

    [MenuItem(MenuPath, true)]
    private static bool Available() => EditorApplication.isPlaying && DevModeRoot.Instance != null && !DevSession.IsTest;

    [MenuItem(MenuPath)]
    internal static void Toggle()
    {
        if (Active) { Stop(); return; }
        if (!Available()) return;
        DevModeRoot.Instance.SetOpen(true);
        DevModeRoot.Instance.Select<DevGeneralCategory>();
        Active = true;
        rawCount = actions = callbacks = 0;
        first = second = default;
        firstInfo = secondInfo = "henüz çizilmedi";
        InputSystem.onEvent += Raw;
        EditorApplication.playModeStateChanged += StateChanged;
        Write("Açık · Sağdaki sarı çerçeveli düğmelere tıkla. Profil değişmeyecek.");
    }

    private static void StateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode) Stop();
    }

    internal static void Stop()
    {
        if (!Active) return;
        InputSystem.onEvent -= Raw;
        EditorApplication.playModeStateChanged -= StateChanged;
        Write($"Kapandı · ham={rawCount} eylem={actions} callback={callbacks}");
        Active = false;
    }

    internal static void Write(string message)
    {
        last = message;
        Debug.Log($"[UI06-Fare] kare={Time.frameCount} {message}");
    }

    private static void Raw(InputEventPtr ev, InputDevice device)
    {
        if (!(device is Mouse m) || (!ev.IsA<StateEvent>() && !ev.IsA<DeltaStateEvent>())) return;
        if (!m.leftButton.ReadValueFromEvent(ev, out float value) || (value > 0.5f) == m.leftButton.isPressed) return;
        rawCount++;
        string xy = m.position.ReadUnprocessedValueFromEvent(ev, out Vector2 pos) ? pos.ToString("F1") : "konum yok";
        Write($"Ham {(value > 0.5f ? "basma" : "bırakma")} aygıt={m.deviceId} native={m.native} xy={xy} odak={Application.isFocused}");
    }

    // Game View'un kayıtlı düzeni açık pencereden farklı olabilir. Yalnız okuma.
    private static string View()
    {
        var w = EditorWindow.focusedWindow;
        if (!w) return "odak yok";
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var type = w.GetType();
        object size = type.GetProperty("selectedSizeIndex", flags)?.GetValue(w);
        object zoom = type.GetField("m_ZoomArea", flags)?.GetValue(w);
        object factor = zoom?.GetType().GetProperty("scale", flags)?.GetValue(zoom);
        return $"{type.Name} pencere={w.position.size} indeks={size ?? "?"} zoom={factor ?? "?"} piksel/puan={EditorGUIUtility.pixelsPerPoint}";
    }

    internal static void Action(Mouse m, bool down, Vector2 point, int hit, int held, Mouse owner)
    {
        actions++;
        if (down)
        {
            Write($"{Screen.width}x{Screen.height} IMGUI={scale:F4} {View()} giriş={InputSystem.settings.editorInputBehaviorInPlayMode}");
            Write($"Bağımsız {firstInfo} | Kopya {secondInfo}");
        }
        Write($"InputAction {(down ? "basma" : "bırakma")} aygıt={m.deviceId} xy={m.position.ReadValue()} üst-sol={point} hedef={hit} tutulan={held} sahip={owner?.deviceId}");
    }

    internal static void Bounds(string label, int id, Rect rect)
    {
        bool independent = label == nameof(DevProfileKind.Bagimsiz);
        if (!independent && label != nameof(DevProfileKind.GercekKopya)) return;
        string info = $"#{id} etkin={GUI.enabled} alan={rect} yerel={GUILayoutUtility.GetLastRect()}";
        if (independent) { firstFrame = Time.frameCount; first = rect; firstInfo = info; }
        else { second = rect; secondInfo = info; }
    }

    internal static void GuiEvent(float panelScale)
    {
        scale = panelScale;
        var ev = Event.current;
        if (ev.rawType == EventType.MouseDown || ev.rawType == EventType.MouseUp)
            Write($"IMGUI {ev.rawType} konum={ev.mousePosition} hotControl={GUIUtility.hotControl}");
    }

    internal static void Callback(DevProfileKind kind)
    {
        callbacks++;
        bool safe = DevSession.CanEnter(out string why);
        Write($"Callback {kind} · güvenli={safe} {why} · Tanı gereği geçiş yapılmadı.");
    }

    private static void Outline(Rect r)
    {
        if (r.width <= 0 || r.height <= 0) return;
        GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.yMax - 1, r.width, 1), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.x, r.y, 1, r.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(r.xMax - 1, r.y, 1, r.height), Texture2D.whiteTexture);
    }

    internal static void Draw()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (firstFrame != Time.frameCount) first = second = default;
        var mouse = Mouse.current;
        if (mouse == null) return;
        Vector2 p = mouse.position.ReadValue();
        p.y = Screen.height - p.y;
        Color old = GUI.color;
        GUI.color = Color.yellow;
        Outline(first);
        Outline(second);
        GUI.color = Color.cyan;
        GUI.DrawTexture(new Rect(p.x - 8, p.y, 17, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(p.x, p.y - 8, 2, 17), Texture2D.whiteTexture);
        GUI.color = old;
        float width = Mathf.Min(Screen.width * 0.47f, 660);
        Rect box = new Rect(Screen.width * 0.15f, Screen.height * 0.22f, width, 102);
        GUI.DrawTexture(box, DevGui.Background);
        string target = first.Contains(p) ? "Bağımsız" : second.Contains(p) ? "Kopya" : "—";
        GUI.Label(new Rect(box.x + 8, box.y + 4, width - 16, box.height - 8),
            $"FARE TANISI   /   Geçiş kapalı   /   {target} {p:F0}\nHam {rawCount}    Eylem {actions}    Callback {callbacks}\n{last}", DevGui.Small);
    }
}
#endif
