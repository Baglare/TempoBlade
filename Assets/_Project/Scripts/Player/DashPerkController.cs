using UnityEngine;

/// <summary>
/// EMEKLI (F5b): eski Dash skill tree perk denetcisi. Oynanisa hicbir etkisi yoktur; Player.prefab hala bu bileseni
/// tasidigi icin dosya, sinif adi ve .meta korunur ("eksik script" olusmasin). Bileseni prefab'dan silmek icin:
/// TempoBlade/Temizlik/Emekli Skill Tree Bilesenlerini Kaldir. Yeni Dash perk'leri: Progression/SkillTree/Runtime.
/// Asagidaki uyeler, degistirilemeyen cagiranlar (dusman kodu, ThreatBridge) icin guvenli bos uyelerdir.
/// </summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
public class DashPerkController : MonoBehaviour
{
    /// <summary>Emekli: odul artik Dodge/LastMomentDodge olgusundan gelir. Her zaman false.</summary>
    public bool NotifyProjectileDodged(Object threatSource) { return false; }

    /// <summary>Emekli: odul artik Dodge/LastMomentDodge olgusundan gelir. Her zaman false.</summary>
    public bool NotifyMeleeDodged(Object threatSource) { return false; }
}
