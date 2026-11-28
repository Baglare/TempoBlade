using UnityEditor;

/// <summary>
/// Derinlik kamerasini (IsoStage) acip kapatan menu. Ayar PlayerPrefs'te tutulur; Play sirasinda da degistirilebilir (F9).
/// Kapaliyken eski uc katmanli ortografik duzen calisir.
/// </summary>
public static class IsoStageMenu
{
    private const string MenuPath = "TempoBlade/2.5D/Derinlik Kamerasi (perspektif)";

    [MenuItem(MenuPath, priority = 200)]
    private static void Toggle()
    {
        IsoStage.Enabled = !IsoStage.Enabled;
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, IsoStage.Enabled);
        return true;
    }
}
