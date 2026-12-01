using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dilim pipeline'inin Edit Mode'da kalmasini onler. QualitySettings.renderPipeline Play'de degistirilince editorde
/// bellekte kalabilir; AstralRenderScope her cikista geri yukler, bu bekci ise Play hatayla bittiginde devreye girer.
/// Play'e girmeden once her kalite seviyesinin pipeline GUID'i SessionState'e yazilir ve Edit Mode'a donuste dilim
/// pipeline'ini tasiyan seviyeler oradan geri yuklenir. Diske yazmaz.
/// </summary>
[InitializeOnLoad]
public static class VfxPipelineGuard
{
    private const string Key = "TempoBlade.AstralPipelineGuard.";

    static VfxPipelineGuard()
    {
        EditorApplication.playModeStateChanged += OnState;
    }

    private static void OnState(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) Remember();
        else if (state == PlayModeStateChange.EnteredEditMode) Recover();
    }

    private static void Remember()
    {
        for (int i = 0; i < QualitySettings.count; i++)
        {
            RenderPipelineAsset asset = QualitySettings.GetRenderPipelineAssetAt(i);
            string path = asset != null ? AssetDatabase.GetAssetPath(asset) : "";
            if (path == VfxSetup.PipelinePath) continue; // sizmis deger asla kaynak sayilmaz
            SessionState.SetString(Key + i, string.IsNullOrEmpty(path) ? "none" : AssetDatabase.AssetPathToGUID(path));
        }
    }

    private static void Recover()
    {
        int active = QualitySettings.GetQualityLevel();
        bool changed = false;
        for (int i = 0; i < QualitySettings.count; i++)
        {
            RenderPipelineAsset asset = QualitySettings.GetRenderPipelineAssetAt(i);
            if (asset == null || AssetDatabase.GetAssetPath(asset) != VfxSetup.PipelinePath) continue;
            string saved = SessionState.GetString(Key + i, "");
            if (string.IsNullOrEmpty(saved))
            {
                Debug.LogError($"VfxPipelineGuard: {i}. kalite seviyesinde dilim pipeline'i kaldi ve eski deger bilinmiyor.");
                continue;
            }
            RenderPipelineAsset original = saved == "none"
                ? null : AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(saved));
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = original;
            changed = true;
            Debug.LogWarning($"VfxPipelineGuard: {i}. kalite seviyesinin pipeline'i geri yuklendi.");
        }
        if (changed) QualitySettings.SetQualityLevel(active, false);
    }
}
