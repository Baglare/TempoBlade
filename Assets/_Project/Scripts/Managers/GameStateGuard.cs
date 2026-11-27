using UnityEngine;

/// <summary>
/// Oyun durumu bekcisi. Paneller (skill agaci, karakter paneli, modal pencereler) GameManager durumunu kendileri kaydedip
/// geri yukluyor; ust uste acilip kapaninca biri "Paused" durumunu geri yazabiliyordu ve oyuncu, duraklatma menusunu
/// acip kapatana kadar yuruyemiyordu. Bu bekci, oyunu duraklatan hicbir kaynak acik degilken oyun "Paused" (ya da hiz 0)
/// kalirsa durumu Gameplay'e dondurur. Kaynaklar: duraklatma menusu/ayarlar, ModalUIManager, skill agaci,
/// oda ozeti, form secimi, hikaye paneli.
/// </summary>
public class GameStateGuard : MonoBehaviour
{
    private int strayFrames;
    private SkillTreePanelUI skillTree;
    private float nextSkillTreeLookup;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        var go = new GameObject("GameStateGuard");
        DontDestroyOnLoad(go);
        go.AddComponent<GameStateGuard>();
    }

    /// <summary>Oyunu mesru olarak durduran bir sey acik mi?</summary>
    public bool AnyPauseSourceOpen()
    {
        if (ModalUIManager.HasOpenModal) return true;
        if (PauseManager.Instance != null && PauseManager.Instance.IsMenuOpen) return true;
        if (EncounterBreakdownUI.Instance != null && EncounterBreakdownUI.Instance.IsShowing) return true;
        if (FormChoiceUI.Instance != null && FormChoiceUI.Instance.IsShowing) return true;
        if (StoryPanelUI.Instance != null && StoryPanelUI.Instance.IsShowing) return true;

        if (skillTree == null && Time.unscaledTime >= nextSkillTreeLookup)
        {
            nextSkillTreeLookup = Time.unscaledTime + 1f;
            skillTree = FindAnyObjectByType<SkillTreePanelUI>(FindObjectsInactive.Include);
        }
        if (skillTree != null && skillTree.IsOpen) return true;
        return false;
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        bool stuckPaused = gm != null ? gm.CurrentState == GameManager.GameState.Paused : Time.timeScale == 0f;
        bool stuckZero = gm != null && gm.CurrentState == GameManager.GameState.Gameplay && Time.timeScale == 0f;

        if ((!stuckPaused && !stuckZero) || AnyPauseSourceOpen())
        {
            strayFrames = 0;
            return;
        }

        // Panel kapanisi ile bir sonraki panelin acilisi ayni karede olabilir; iki kare bekle.
        if (++strayFrames < 3) return;
        strayFrames = 0;
        Debug.LogWarning("[GameStateGuard] Hicbir panel acik degilken oyun duraklatilmis kalmisti; Gameplay'e donduruldu.");
        if (gm != null) gm.SetState(GameManager.GameState.Gameplay);
        else Time.timeScale = 1f;
    }
}
