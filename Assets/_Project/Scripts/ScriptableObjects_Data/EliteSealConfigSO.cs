using UnityEngine;

/// <summary>
/// Mühürlü elit verisi (Resources/EliteSealConfig): etkiler ve hangi odada hangi oranla muhurlenecegi. Kurallar saf
/// EliteSealRules'ta; bu varlik yalniz sayilari tasir (asset yoksa kod varsayilanlari).
/// </summary>
[CreateAssetMenu(fileName = "EliteSealConfig", menuName = "TempoBlade/Elite Seal Config")]
public sealed class EliteSealConfigSO : ScriptableObject
{
    public const string ResourcePath = "EliteSealConfig";

    public EliteSealRules rules = new EliteSealRules();

    private static EliteSealConfigSO cached;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => cached = null;

    public static EliteSealRules Rules
    {
        get
        {
            if (cached == null)
            {
                cached = Resources.Load<EliteSealConfigSO>(ResourcePath);
                if (cached == null)
                {
                    cached = CreateInstance<EliteSealConfigSO>();
                    cached.hideFlags = HideFlags.DontSave;
                }
            }
            if (cached.rules == null) cached.rules = new EliteSealRules();
            return cached.rules;
        }
    }
}
