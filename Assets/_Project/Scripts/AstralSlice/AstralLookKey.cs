#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Yalniz editor: F8 ile yeni gorunum secimi. Dilim disinda her sahnede (menu, Hub, Gameplay) calisir; secimi Hub'da yapan
/// oyuncu ilk odaya Astral odayla girer. Secim sonrasi birkac saniye kisa bir bilgi yazar.
/// </summary>
[DefaultExecutionOrder(-3200)] // AstralGameplayLook'tan (-3100) once: secim ayni karede uygulanir
[DisallowMultipleComponent]
public class AstralLookKey : MonoBehaviour
{
    private static AstralLookKey instance;
    private AstralLookHint hint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("AstralLookKey (editor)");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AstralLookKey>();
        instance.hint = go.AddComponent<AstralLookHint>();
        instance.hint.enabled = false;
    }

    private void Update()
    {
        if (SliceRoot.Instance != null) return; // dilimde F8 dalgayi yeniden baslatir
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f8Key.wasPressedThisFrame) AstralGameplayLook.SetWanted(!AstralGameplayLook.Wanted);
    }

    /// <summary>Secimin ne zaman gorunecegini yazar.</summary>
    public static void Show(bool on)
    {
        if (instance == null || instance.hint == null) return;
        bool inRoom = RoomManager.Instance != null;
        bool roomMatches = on == (AstralRoom.Current != null);
        instance.hint.Show("Yeni görünüm " + (on ? "AÇIK" : "KAPALI")
            + (!inRoom ? " · oyuna girince görünür" : roomMatches ? "" : " · oda sonraki kapıda değişir"));
    }
}
#endif
