using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Esc'nin TEK okuyucusu. Acilan panel Push ile kaydolur, kapanirken Pop cagirir. Bir basis yalniz en son acilan panele
/// gider; acik panel yoksa duraklatma menusune. Boylece ayni basis hem paneli kapatip hem duraklatmayi acamaz ve
/// panellerin "bu karede kapandim" bayraklarina gerek kalmaz. Kendi baslar (ana menude PauseManager yoktur).
/// </summary>
[DefaultExecutionOrder(-9000)] // panellerin Update'inden once: basis islendiginde hicbir panel onu yeniden gormez
[DisallowMultipleComponent]
public class EscapeRouter : MonoBehaviour
{
    private static readonly List<(UnityEngine.Object owner, Action onEscape)> entries = new List<(UnityEngine.Object, Action)>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => entries.Clear();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        var go = new GameObject("EscapeRouter");
        DontDestroyOnLoad(go);
        go.AddComponent<EscapeRouter>();
    }

    /// <summary>Esc ile kapanan bir panel acik mi (duraklatma menusu haric).</summary>
    public static bool HasOpenPanel
    {
        get
        {
            entries.RemoveAll(e => e.owner == null);
            return entries.Count > 0;
        }
    }

    /// <summary>Paneli en uste kaydeder; Esc'ye basilinca <paramref name="onEscape"/> calisir.</summary>
    public static void Push(UnityEngine.Object owner, Action onEscape)
    {
        Pop(owner);
        entries.Add((owner, onEscape));
    }

    public static void Pop(UnityEngine.Object owner) => entries.RemoveAll(e => e.owner == owner);

    /// <summary>
    /// "Tuket ama kapatma" kaydi (UI-01 §3.10): geri alinamaz karar ekranlari (Form Secimi, hikaye karari, Savasin Yankilari)
    /// Esc'yi yutar, hicbir sey yapmaz; alttaki duraklatma yanlislikla acilmaz. Kapanista Pop ile birakilir.
    /// </summary>
    public static void PushBlocking(UnityEngine.Object owner) => Push(owner, null);

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (HasOpenPanel) entries[entries.Count - 1].onEscape?.Invoke();
        else if (PauseManager.Instance != null) PauseManager.Instance.TogglePause();
    }
}
