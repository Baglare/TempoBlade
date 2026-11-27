using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Oyuncu eylem dosyasina (PlayerInputActions) oyuncu sahnede yokken de ulasmak icin tutucu (ana menude tus atama).
/// "TempoBlade/Kurulum/Ayar Asset'lerini Kur" menusu Resources/InputActionsHolder olarak olusturur.
/// </summary>
[CreateAssetMenu(menuName = "TempoBlade/Input Actions Holder", order = 120)]
public class InputActionsHolder : ScriptableObject
{
    public const string ResourcePath = "InputActionsHolder";
    public InputActionAsset actions;
}
