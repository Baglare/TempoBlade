using UnityEngine;

/// <summary>
/// EMEKLI (F5b): eski Parry skill tree perk denetcisi. Oynanisa hicbir etkisi yoktur; Player.prefab hala bu bileseni
/// tasidigi icin dosya, sinif adi ve .meta korunur. Eskiden perk'le acilan mermi saptirma, Perfect Parry ve karsi saldiri
/// penceresi artik ParrySystem'in temel mekanikleridir. Bileseni prefab'dan silmek icin:
/// TempoBlade/Temizlik/Emekli Skill Tree Bilesenlerini Kaldir.
/// Asagidaki uyeler, degistirilemeyen cagiranlar (dusman kodu) icin guvenli uyelerdir.
/// </summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
public class ParryPerkController : MonoBehaviour
{
    /// <summary>Saptirma baglami: ParrySystem'in temel baglamina yonlendirir.</summary>
    public DeflectContext BuildDeflectContext()
    {
        ParrySystem parry = GetComponent<ParrySystem>();
        return parry != null ? parry.BuildDeflectContext() : DeflectContext.Default(gameObject);
    }

    /// <summary>Emekli: saptirilan mermi isabeti perk tepkisi yok.</summary>
    public void HandleProjectileHitReaction(GameObject hitTarget) { }

    /// <summary>Emekli: kapatilacak perk kalmadi (temel mekanikler acik kalir).</summary>
    public void ForceBaseParryOnly(float duration) { }
}
