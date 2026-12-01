using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Users;

/// <summary>
/// Dilim denemesinin sanal klavye ve faresi. Olaylar Input System kuyruguna yazilir; PlayerInput ve
/// Keyboard/Mouse.current okuyan kod onlari gercek aygit gibi isler. Batch'te pencere odakta olmadigi icin odak
/// ayarlari YALNIZ BELLEKTE degistirilir ve End() ile geri yuklenir.
/// </summary>
public static class AstralSliceInputRig
{
    private static Keyboard keyboard;
    private static Mouse mouse;
    private static InputSettings settings;
    private static InputSettings.BackgroundBehavior savedBackground;
    private static InputSettings.EditorInputBehaviorInPlayMode savedEditor;
    private static readonly HashSet<Key> held = new HashSet<Key>();
    private static readonly Dictionary<Key, int> keyTaps = new Dictionary<Key, int>();
    private static readonly List<Key> expired = new List<Key>();
    private static int leftUntil, rightUntil;
    private static Vector2 pointer;
    private static PlayerInput paired;

    public static bool Ready => keyboard != null && mouse != null;

    public static void Begin()
    {
        if (Ready) return;
        settings = InputSystem.settings;
        savedBackground = settings.backgroundBehavior;
        savedEditor = settings.editorInputBehaviorInPlayMode;
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard = InputSystem.AddDevice<Keyboard>("SliceKeyboard");
        mouse = InputSystem.AddDevice<Mouse>("SliceMouse");
    }

    public static void End()
    {
        if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
        if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
        keyboard = null;
        mouse = null;
        paired = null;
        held.Clear();
        keyTaps.Clear();
        leftUntil = rightUntil = 0;
        if (settings == null) return;
        settings.backgroundBehavior = savedBackground;
        settings.editorInputBehaviorInPlayMode = savedEditor;
        settings = null;
    }

    /// <summary>Aygitlari (yeniden dogan) oyuncunun PlayerInput'una esler.</summary>
    public static void Pair(GameObject player)
    {
        PlayerInput input = player != null ? player.GetComponent<PlayerInput>() : null;
        if (!Ready || input == null || input == paired || !input.user.valid) return;
        InputUser.PerformPairingWithDevice(keyboard, input.user);
        InputUser.PerformPairingWithDevice(mouse, input.user);
        paired = input;
    }

    public static void Hold(Key key, bool down)
    {
        if (down) held.Add(key);
        else held.Remove(key);
    }

    public static void ReleaseAll()
    {
        held.Clear();
        keyTaps.Clear();
        leftUntil = rightUntil = 0;
    }

    public static void Tap(Key key, int frames = 3) => keyTaps[key] = Time.frameCount + frames;
    public static void ClickLeft(int frames = 3) => leftUntil = Time.frameCount + frames;
    public static void ClickRight(int frames = 3) => rightUntil = Time.frameCount + frames;
    public static void PointAtScreen(Vector2 pixels) => pointer = pixels;
    public static void PointAtGameplay(Vector2 position) => pointer = IsoView.GameplayToScreen(position);

    /// <summary>Kare basina bir kez: guncel durumu kuyruga yazar.</summary>
    public static void Flush()
    {
        if (!Ready) return;
        keyboard.MakeCurrent();
        mouse.MakeCurrent();

        int frame = Time.frameCount;
        expired.Clear();
        var state = new KeyboardState();
        foreach (Key key in held) state.Press(key);
        foreach (KeyValuePair<Key, int> tap in keyTaps)
        {
            if (frame < tap.Value) state.Press(tap.Key);
            else expired.Add(tap.Key);
        }
        foreach (Key key in expired) keyTaps.Remove(key);
        InputSystem.QueueStateEvent(keyboard, state);

        MouseState pointerState = new MouseState { position = pointer }
            .WithButton(MouseButton.Left, frame < leftUntil)
            .WithButton(MouseButton.Right, frame < rightUntil);
        InputSystem.QueueStateEvent(mouse, pointerState);
    }
}
