using UnityEngine;

/// <summary>
/// EnemyBase sersemleme sayacini calistiran yardimci bilesen.
/// Dusman siniflari kendi coroutine'lerini StopAllCoroutines ile sik sik keser; sayac dusmanin kendi
/// MonoBehaviour'unda calisirsa o cagri sayaci da oldurur ve isStunned hic sifirlanmaz (dusman olene kadar donar).
/// StopAllCoroutines yalnizca cagrildigi bilesenin coroutine'lerini durdurdugu icin sayac burada guvendedir.
/// EnemyBase tarafindan calisma aninda eklenir; Inspector'da gizlidir.
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("")]
public class EnemyStunTimer : MonoBehaviour
{
    private void Awake()
    {
        hideFlags = HideFlags.HideInInspector;
    }
}
