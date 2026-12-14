using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// UI-02 HUD cekirdegi kurulumu (sahne ve prefab degismez; calisma aninda). Sahnede kilic Tempo sayaci (TempoBladeMeterUI)
/// varsa: ayri Can gostergesi sol uste, sayacin hemen ustune kurulur; sayac asagi kayar ve kilicin eski Can seridi gizlenir
/// (sprite silinmez). Boss can bari kendi HUD tuvalinde kurulur ve yalniz gercek boss savasinda gorunur.
/// Can-Tempo olcek alternatifi (A/B) pilot secimidir: editorde TempoBlade/UI menusunden, build'de A (G02).
/// Kilic sayaci P19 forma bagli gorunumle kurulur (UI-02B); eski 17 sprite TempoBlade/UI/Tempo HUD menusuyle geri gelir.
/// </summary>
public static class HudCoreInstaller
{
    /// <summary>Pilot olcek secimi (editor menusu yazar; null = A "Denge").</summary>
    public static string PresetOverride;

    /// <summary>Editor menusunun tercihi (EditorPrefs; oyun kaydina ve PlayerPrefs'e yazilmaz).</summary>
    public const string EditorPrefKey = "TempoBlade.UI.HudPreset";

    /// <summary>Kilic sayaci eski gorunumde mi (17 sprite, guvenli geri donus). Varsayilan: yeni P19 forma bagli gorunum.</summary>
    public static bool? LegacyTempoOverride;
    public const string LegacyTempoPrefKey = "TempoBlade.UI.TempoLegacy";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => SceneManager.sceneLoaded -= HandleSceneLoaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
#if UNITY_EDITOR
        if (string.IsNullOrEmpty(PresetOverride)) PresetOverride = UnityEditor.EditorPrefs.GetString(EditorPrefKey, null);
        if (LegacyTempoOverride == null) LegacyTempoOverride = UnityEditor.EditorPrefs.GetBool(LegacyTempoPrefKey, false);
#endif
        Install();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => Install();

    public static HudScalePreset CurrentPreset => HudScalePreset.ById(PresetOverride);

    private static void Install()
    {
        var meter = Object.FindAnyObjectByType<TempoBladeMeterUI>();
        if (meter == null) return;
        if (meter.GetComponentInParent<Canvas>() == null) return;
        if (meter.GetComponentInParent<UIComponentGallery>() != null) return; // galeri kendi onizlemesini kurar
        if (Object.FindAnyObjectByType<HeartHealthView>() != null) return; // ayni sahnede iki kez kurma

        HudScalePreset preset = CurrentPreset;
        var meterRt = (RectTransform)meter.transform;
        Transform parent = meterRt.parent;

        HeartHealthView heart = HeartHealthView.Create(parent, preset, true, true);
        RectTransform hr = heart.Root;
        hr.anchoredPosition = meterRt.anchoredPosition;
        heart.transform.SetSiblingIndex(meterRt.GetSiblingIndex());

        meter.SetMeterScale(preset.tempoScale);
        if (LegacyTempoOverride != true) TempoMeterV2Layer.Install(meter);
        meterRt.anchoredPosition += new Vector2(0f, -heart.BlockHeight);
        meter.SetHealthStripVisible(false);
        meter.HealthFlashForward = heart.Flash;

        var bossCanvas = TempoCanvasFactory.Create("BossHudCanvas", UILayers.HudBoss);
        var boss = BossHealthBar.Create(bossCanvas.transform, true);
        // 5:4'te boss bari sol ust Can/Tempo blogunun altina girmesin (sayacin sag kenari + pay).
        boss.LeftReserve = Mathf.Max(hr.anchoredPosition.x + hr.sizeDelta.x, meterRt.anchoredPosition.x + 680f * preset.tempoScale);
    }
}
