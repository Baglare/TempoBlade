using UnityEngine;

/// <summary>
/// EMEKLI (F5b): eski eksen tabanli skill tree yoneticisi. Calisma davranisi yoktur: kayit okumaz/yazmaz, perk bayragi
/// uretmez, sahneler arasi tasinmaz. Hub/Gameplay sahneleri bu bileseni hala tasidigi icin dosya, sinif adi ve .meta
/// korunur; serilestirilmis eski alanlar (database, progressionConfig) Unity tarafindan sessizce yok sayilir.
/// Eski kayit alanlari (SaveData.treeProgressions, unlockedSkillNodeIds) geri donus icin kayitta dokunulmadan kalir.
/// Yeni sistem: SkillTreeManager (Progression/SkillTree/Runtime). Bileseni sahnelerden silmek icin:
/// TempoBlade/Temizlik/Emekli Skill Tree Bilesenlerini Kaldir.
/// </summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
public class AxisProgressionManager : MonoBehaviour
{
    /// <summary>Emekli: her zaman null (eski cagiranlarin "yonetici yok" yolu calisir).</summary>
    public static AxisProgressionManager Instance => null;
}
