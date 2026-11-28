using UnityEngine;

/// <summary>
/// EMEKLI (F5b): eski eksen skill tree paneli. Hicbir arayuz kurmaz, Tab'i dinlemez, satin alma yaptirmaz.
/// Hub/Gameplay sahneleri bu bileseni hala tasidigi icin dosya, sinif adi ve .meta korunur; serilestirilmis eski alanlar
/// Unity tarafindan sessizce yok sayilir. Tab artik SkillTreeManager.RequestOpenPanel(duzenlenebilir) olayini yayinlar;
/// yeni panel sonraki fazda bu olaya abone olur. Bileseni sahnelerden silmek icin:
/// TempoBlade/Temizlik/Emekli Skill Tree Bilesenlerini Kaldir.
/// </summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
public class SkillTreePanelUI : MonoBehaviour
{
    /// <summary>Emekli panel hic acilmaz.</summary>
    public bool IsOpen => false;
}
