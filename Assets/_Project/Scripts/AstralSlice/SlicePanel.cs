using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Dilimin deneme paneli. F1 acar/kapatir; kisayollar panel kapaliyken de calisir. F9 IsoStage'in, harfler, rakamlar ve
/// Tab oyunundur; bu yuzden yalniz F1-F8 ve F10 kullanilir. Kapaliyken OnGUI calismaz, cop uretmez.
/// </summary>
[DisallowMultipleComponent]
public class SlicePanel : MonoBehaviour
{
    private static readonly string[] TierNames = { "Serbest", "T0", "T1", "T2", "T3" };
    private static readonly string[] FormNames = { "Karma", "İnsan", "İblis" };
    private static readonly string[] AngleNames = { "30°", "35°", "40°", "45°" };

    private SlicePanelView view;
    private PlayerInput blockedInput;

    public bool IsOpen => view != null && view.enabled;

    /// <summary>Son oyun karesinde imlec panelin ustunde miydi.</summary>
    public bool PointerOver { get; private set; }

    /// <summary>Son oyun karesindeki panel dikdortgeni (IMGUI) ve ekran yuksekligi.</summary>
    public Rect LastRect { get; private set; }
    public float LastScreenHeight { get; private set; }

    /// <summary>Panelin IMGUI dikdortgeni (sol ust koken).</summary>
    public static Rect PanelRect => new Rect(12f, Screen.height * 0.28f, 330f, 536f);

    /// <summary>Panel acik ve imlec ustunde mi. Ekran pikseli sol alt, IMGUI sol ust kokenlidir.</summary>
    public bool IsPointerOver()
    {
        if (!IsOpen || Mouse.current == null) return false;
        Vector2 p = Mouse.current.position.ReadValue();
        return PanelRect.Contains(new Vector2(p.x, Screen.height - p.y));
    }

    // Panele tiklamak saldiri ya da savunma baslatmasin.
    private void UpdateInputBlock(SliceRoot root)
    {
        PlayerInput input = root.Player != null ? root.Player.GetComponent<PlayerInput>() : null;
        bool block = input != null && IsPointerOver();
        if (block && blockedInput == input) return;
        if (blockedInput != null) SetCombatInput(blockedInput, true);
        blockedInput = block ? input : null;
        if (blockedInput != null) SetCombatInput(blockedInput, false);
    }

    private static void SetCombatInput(PlayerInput input, bool on)
    {
        if (input == null || input.actions == null) return;
        foreach (string actionName in CombatActions)
        {
            InputAction action = input.actions.FindAction(actionName);
            if (action == null) continue;
            if (on) action.Enable();
            else action.Disable();
        }
    }

    private static readonly string[] CombatActions = { "Attack", "Parry" };

    private void OnDisable()
    {
        if (blockedInput != null) SetCombatInput(blockedInput, true);
        blockedInput = null;
    }

    private void Awake()
    {
        view = gameObject.AddComponent<SlicePanelView>();
        view.owner = this;
        view.enabled = false;
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        SliceRoot root = SliceRoot.Instance;
        LastRect = PanelRect;
        LastScreenHeight = Screen.height;
        PointerOver = IsPointerOver();
        if (root != null) UpdateInputBlock(root);
        if (kb == null || root == null || !root.enabled) return;
        if (kb.f1Key.wasPressedThisFrame) view.enabled = !view.enabled;
        if (kb.f2Key.wasPressedThisFrame) root.SetWeapon(SliceState.weapon + 1);
        if (kb.f3Key.wasPressedThisFrame)
            SliceState.lockedTier = SliceState.lockedTier >= 3 ? -1 : SliceState.lockedTier + 1;
        if (kb.f4Key.wasPressedThisFrame && !kb.altKey.isPressed)
            root.SetForm((TempoBladeForm)(((int)SliceState.form + 1) % FormNames.Length));
        if (kb.f5Key.wasPressedThisFrame)
        {
            // Otomatik kameradan cikinca once son sabit aci gelir; sonraki basislar siradakine gecer.
            if (SliceState.breathCamera) SliceState.breathCamera = false;
            else SliceState.cameraIndex = (SliceState.cameraIndex + 1) % SliceState.CameraAngles.Length;
        }
        if (kb.f11Key.wasPressedThisFrame) SliceState.diagonal = !SliceState.diagonal;
        if (kb.f6Key.wasPressedThisFrame)
        {
            SliceState.legacyLook = !SliceState.legacyLook;
            root.NotifyLook();
        }
        if (kb.f7Key.wasPressedThisFrame)
        {
            SliceState.post = !SliceState.post;
            root.NotifyLook();
        }
        if (kb.f8Key.wasPressedThisFrame) root.StartPhase(root.Phase);
        if (kb.f10Key.wasPressedThisFrame)
        {
            SliceState.previewT4 = !SliceState.previewT4;
            root.NotifyLook();
        }
    }

    internal void Draw()
    {
        SliceRoot root = SliceRoot.Instance;
        if (root == null || root.phases == null || root.weapons == null) return;
        GUILayout.BeginArea(PanelRect, GUI.skin.box);
        GUILayout.Label("Astral dilim, dalga " + (root.Phase + 1) + "/" + root.phases.Length + " (F1 kapatır)");

        GUILayout.Label("Silah (F2)");
        for (int i = 0; i < root.weapons.Length; i++)
        {
            if (root.weapons[i] == null) continue;
            bool selected = SliceState.weapon == i;
            if (GUILayout.Toggle(selected, root.weapons[i].weaponName) && !selected) root.SetWeapon(i);
        }

        GUILayout.Label("Tempo (F3)");
        SliceState.lockedTier = GUILayout.Toolbar(SliceState.lockedTier + 1, TierNames) - 1;

        GUILayout.Label("Form (F4)");
        int form = GUILayout.Toolbar((int)SliceState.form, FormNames);
        if (form != (int)SliceState.form) root.SetForm((TempoBladeForm)form);

        GUILayout.Label("Kamera (F5: sabit açı)");
        SliceState.breathCamera = GUILayout.Toggle(SliceState.breathCamera, "Otomatik: sakinken 30°, dövüşte 40°");
        int angle = GUILayout.Toolbar(SliceState.breathCamera ? -1 : SliceState.cameraIndex, AngleNames);
        if (angle >= 0)
        {
            SliceState.cameraIndex = angle;
            SliceState.breathCamera = false;
        }

        SliceState.diagonal = GUILayout.Toggle(SliceState.diagonal, "Çapraz 35, deneme (F11)");
        SliceState.eliteLook = GUILayout.Toggle(SliceState.eliteLook, "Elit görünümü, yalnız görsel");
        SliceState.smoothVisuals = GUILayout.Toggle(SliceState.smoothVisuals, "Görsel yumuşatma, deneme");
        SliceState.lightShadow = GUILayout.Toggle(SliceState.lightShadow, "Işık gölge (yalnız T4)");
        SliceState.softChannelReturn = GUILayout.Toggle(SliceState.softChannelReturn, "Kanal ışığı yavaş geri gelsin");
        bool legacy = GUILayout.Toggle(SliceState.legacyLook, "Eski görünüm (F6)");
        bool post = GUILayout.Toggle(SliceState.post, "Post-processing (F7)");
        bool t4 = GUILayout.Toggle(SliceState.previewT4, "T4 görünümü, yalnız görsel (F10)");
        if (legacy != SliceState.legacyLook || post != SliceState.post || t4 != SliceState.previewT4)
        {
            SliceState.legacyLook = legacy;
            SliceState.post = post;
            SliceState.previewT4 = t4;
            root.NotifyLook();
        }

        if (GUILayout.Button("Dalgayı yeniden başlat (F8)")) root.StartPhase(root.Phase);
        if (GUILayout.Button("Dilimi baştan başlat")) root.Restart();
        GUILayout.EndArea();
    }
}
