/// <summary>
/// Oyun ici arac panellerinin (Developer Mode) oyuncu girdisini gecici olarak tutmasi. Modal pencere degildir: diger
/// arayuzlerin acilmasini engellemez, oyunu durdurmaz. Oyuncu kapilari (PlayerActionDriver, PlayerCombat, PlayerController,
/// PerkAbilityKeys) ModalUIManager.HasOpenModal ile birlikte buna da bakar. Normal oyunda kimse acmaz: her zaman false.
/// </summary>
public static class GameplayInputBlock
{
    /// <summary>Bu karede oyuncu girdisi yok sayilsin mi (or. imlec gelistirici panelinin uzerinde).</summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
    // InputAction callback'leri Update'ten once calisir. O anki aygit konumunu kullan.
    public static bool Blocked => DevModeRoot.Open && DevModeRoot.Instance.BlocksInput();
#else
    public static bool Blocked => false;
#endif
}
