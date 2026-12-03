using System.Collections.Generic;
using UnityEngine;

public class DamagePopupManager : MonoBehaviour
{
    public static DamagePopupManager Instance { get; private set; }

    [SerializeField] private Transform damagePopupPrefab;
    [SerializeField] private GameObject hitParticlePrefab;
    [SerializeField] private int maxPooledDamagePopups = 32;
    [SerializeField] private int maxPooledHitParticles = 32;

    private readonly Queue<DamagePopup> popupPool = new Queue<DamagePopup>();
    private readonly Queue<HitParticle> hitParticlePool = new Queue<HitParticle>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this); // Sadece scripti sil, objeyi silme
            return;
        }
        Instance = this;
    }

    public void Create(Vector3 position, int damageAmount, bool isCriticalHit)
    {
        if (!TempoSettings.DamageNumbers) return; // oyuncu ayari: hasar sayilari
        if (damagePopupPrefab == null)
        {
            Debug.LogWarning("DamagePopupPrefab is missing in DamagePopupManager!");
            return;
        }

        // Dilim: yakin yazilar birlesir, yazi karakterin ustundeki bos yuvaya konur (yalniz sunum).
        bool slice = AstralSlice.Active;
        if (slice && SliceCombatText.TryMergeDamage(position, damageAmount, isCriticalHit)) return;
        Vector3 placed = slice ? SliceCombatText.Place(position) : position;
        DamagePopup damagePopup = GetDamagePopup(placed);
        
        if (damagePopup != null)
        {
            damagePopup.SetOwner(this);
            damagePopup.Setup(damageAmount, isCriticalHit);
            if (slice) SliceCombatText.Shrink(damagePopup);
            if (slice) SliceCombatText.TrackDamage(damagePopup, position, placed, damageAmount, isCriticalHit);
        }
    }

    /// <summary>
    /// Yalniz CombatCallout cagirir: savas yazilari once servisin kurallarindan (sayac, ayar, iki yazilik butce) gecer.
    /// Dilimde yakin ayni yazi var olan yaziyla birlesir ("x2"); o durumda yeni nesne olmaz ve null doner.
    /// number: sayi gibi davranan yazi (oyuncunun aldigi hasar, iyilesme) eski sicramayla cikar.
    /// </summary>
    public DamagePopup SpawnCallout(Vector3 position, string text, Color color, CalloutLook look, bool number)
    {
        if (damagePopupPrefab == null || string.IsNullOrEmpty(text)) return null;

        bool slice = AstralSlice.Active;
        if (slice && SliceCombatText.TryMergeText(position, text, color)) return null;
        Vector3 placed = slice ? SliceCombatText.Place(position) : position;
        DamagePopup damagePopup = GetDamagePopup(placed);
        if (damagePopup == null) return null;

        damagePopup.SetOwner(this);
        if (number) damagePopup.Setup(text, color, look.size);
        else damagePopup.SetupCallout(text, color, look.size, look.font, look.seconds, look.rise, look.spacing);
        if (slice) SliceCombatText.Shrink(damagePopup);
        if (slice) SliceCombatText.TrackText(damagePopup, position, placed, text, color, look.size);
        return damagePopup;
    }

    public void CreateHitParticle(Vector3 position)
    {
        if (hitParticlePrefab == null) return;
        if (AstralSlice.Active && AstralTempoDriver.Instance != null) return; // dilimde vurus efektini AstralVfxDirector cizer

        HitParticle particle = GetHitParticle(position);
        if (particle != null)
            particle.Play(this, position);
    }

    public void Recycle(DamagePopup popup)
    {
        SliceCombatText.Release(popup);
        CombatCallout.Release(popup);
        if (popup == null)
            return;

        if (popupPool.Count >= Mathf.Max(0, maxPooledDamagePopups))
        {
            Destroy(popup.gameObject);
            return;
        }

        popup.gameObject.SetActive(false);
        popup.transform.SetParent(transform, false);
        popup.OnReturnedToPool();
        popupPool.Enqueue(popup);
    }

    public void Recycle(HitParticle particle)
    {
        if (particle == null)
            return;

        if (hitParticlePool.Count >= Mathf.Max(0, maxPooledHitParticles))
        {
            Destroy(particle.gameObject);
            return;
        }

        particle.gameObject.SetActive(false);
        particle.transform.SetParent(transform, false);
        particle.OnReturnedToPool();
        hitParticlePool.Enqueue(particle);
    }

    private DamagePopup GetDamagePopup(Vector3 position)
    {
        DamagePopup popup = null;
        while (popupPool.Count > 0 && popup == null)
            popup = popupPool.Dequeue();

        if (popup != null)
        {
            Transform popupTransform = popup.transform;
            popupTransform.SetParent(null, true);
            popupTransform.SetPositionAndRotation(position, Quaternion.identity);
            popup.gameObject.SetActive(true);
            popup.OnSpawnedFromPool();
            return popup;
        }

        Transform damagePopupTransform = Instantiate(damagePopupPrefab, position, Quaternion.identity);
        popup = damagePopupTransform.GetComponent<DamagePopup>();
        if (popup == null)
            Destroy(damagePopupTransform.gameObject);
        else
            popup.OnSpawnedFromPool();

        return popup;
    }

    private HitParticle GetHitParticle(Vector3 position)
    {
        HitParticle particle = null;
        while (hitParticlePool.Count > 0 && particle == null)
            particle = hitParticlePool.Dequeue();

        if (particle != null)
        {
            Transform particleTransform = particle.transform;
            particleTransform.SetParent(null, true);
            particleTransform.SetPositionAndRotation(position, Quaternion.identity);
            particle.gameObject.SetActive(true);
            particle.OnSpawnedFromPool();
            return particle;
        }

        GameObject instance = Instantiate(hitParticlePrefab, position, Quaternion.identity);
        particle = instance.GetComponent<HitParticle>();
        if (particle == null)
            Destroy(instance, 0.25f);
        else
            particle.OnSpawnedFromPool();

        return particle;
    }
}
