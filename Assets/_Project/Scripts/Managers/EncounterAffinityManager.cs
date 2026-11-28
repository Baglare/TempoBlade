using UnityEngine;

/// <summary>
/// EMEKLI (F5b): eski oda sonu eksen yakinligi / XP hesaplayicisi. XP artik SkillTreeManager'in olgu defterinden
/// (SkillXpLedger) gelir; bu sinif hicbir sey hesaplamaz ve oda sonu ozeti uretmez. RoomManager (bu fazda
/// degistirilemeyen dosya) hala cagirdigi icin guvenli bos uyeler korunur. Ileride RoomManager cagrilari kaldirilinca
/// dosya silinebilir.
/// </summary>
[AddComponentMenu("")]
public class EncounterAffinityManager : MonoBehaviour
{
    public static EncounterAffinityManager Instance { get; private set; }

    /// <summary>Etkisiz tek ornek (gizli, sahneler arasi).</summary>
    public static EncounterAffinityManager EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        var go = new GameObject("EncounterAffinityManager (emekli)");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<EncounterAffinityManager>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void StartEncounter(RoomSO room, GameObject player) { }

    public void EndEncounter(RoomSO room) { }

    public float GetLastAffinity(string axisId) { return 0f; }

    /// <summary>Emekli: oda sonu ozeti yok.</summary>
    public bool HasPendingBreakdown() { return false; }

    public EncounterBreakdownSnapshot ConsumePendingBreakdown() { return null; }
}
