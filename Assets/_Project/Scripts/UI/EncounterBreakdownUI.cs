using UnityEngine;

/// <summary>
/// EMEKLI (F5b): eski oda sonu eksen XP ozeti. Akistan cikarildi (EncounterAffinityManager artik ozet uretmez); yeni run
/// sonu raporu SkillTreeManager.BuildRunReport / LastRunReport'tadir, arayuzu sonraki fazdadir. RoomManager (bu fazda
/// degistirilemeyen dosya) hala tipe basvurdugu icin guvenli bos uyeler korunur; hicbir arayuz kurulmaz.
/// </summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
public class EncounterBreakdownUI : MonoBehaviour
{
    public static EncounterBreakdownUI Instance { get; private set; }

    public static EncounterBreakdownUI EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        GameObject go = new GameObject("EncounterBreakdownUI (emekli)");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EncounterBreakdownUI>();
        return Instance;
    }

    public bool IsShowing => false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    /// <summary>Emekli: hicbir sey gostermez; bekleyen cagiran takilmasin diye kapanis hemen bildirilir.</summary>
    public bool Show(EncounterBreakdownSnapshot snapshot, System.Action onClosed)
    {
        onClosed?.Invoke();
        return false;
    }
}
