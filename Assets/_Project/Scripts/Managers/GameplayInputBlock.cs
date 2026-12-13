/// <summary>
/// Oyun ici arac panellerinin (Developer Mode) oyuncu girdisini gecici olarak tutmasi. Modal pencere degildir: diger
/// arayuzlerin acilmasini engellemez, oyunu durdurmaz. Oyuncu kapilari (PlayerActionDriver, PlayerCombat, PlayerController,
/// PerkAbilityKeys) ModalUIManager.HasOpenModal ile birlikte buna da bakar. Normal oyunda kimse acmaz: her zaman false.
/// </summary>
public static class GameplayInputBlock
{
    /// <summary>Bu karede oyuncu girdisi yok sayilsin mi (or. imlec gelistirici panelinin uzerinde).</summary>
    public static bool Blocked;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Blocked = false; }
}
