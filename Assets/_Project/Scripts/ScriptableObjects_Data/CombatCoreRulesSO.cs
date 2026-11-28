using UnityEngine;

/// <summary>
/// Dovus omurgasinin sayilari (eylem baglami, gecis pencereleri, Savunma Butcesi, Karsilik Gucu, carpisma bantlari,
/// darbe siddeti). Asset istege baglidir: yoksa CombatCoreRules icindeki kod varsayilanlari gecerlidir.
/// Kurulum: "TempoBlade/Kurulum/Combat Overhaul/Ayar Asset'ini Olustur veya Sec" -> Resources/CombatCoreRules.asset.
/// Belge: Docs/design/skill-tree-ve-combat-overhaul-v1.1.md, uygulama notlari Docs/design/combat-overhaul-dalgasi.md.
/// </summary>
[CreateAssetMenu(menuName = "TempoBlade/Combat Core Rules", order = 113)]
public class CombatCoreRulesSO : ScriptableObject
{
    public const string ResourcePath = "CombatCoreRules";
    public CombatCoreRules rules = new CombatCoreRules();
}
