using UnityEngine;

/// <summary>Silahin nadirligine gore acik katmanlar (WeaponKitController hesaplar).</summary>
public struct KitLayers
{
    public bool akort;    // Nadir+
    public bool ses;      // Destansi+
    public bool yemin;    // Efsanevi+
    public bool ability;  // Efsanevi+
    public bool mythic;   // Mitik
    public string oathId;

    public static KitLayers From(WeaponRarity rarity, string oathId)
    {
        return new KitLayers
        {
            akort = rarity >= WeaponRarity.Nadir,
            ses = rarity >= WeaponRarity.Destansi,
            yemin = rarity >= WeaponRarity.Efsanevi,
            ability = rarity >= WeaponRarity.Efsanevi,
            mythic = rarity >= WeaponRarity.Mitik,
            oathId = oathId ?? string.Empty
        };
    }
}

/// <summary>
/// Bir silah kitinin davranisi (saf C# sinifi; MonoBehaviour degil). WeaponKitController olaylari iletir, Tick'i surer ve
/// Dispose'u cagirir. Kitin verdigi TUM hasar EnemyBase.TakeSecondaryDamage uzerinden gider.
/// </summary>
public abstract class WeaponKitBehaviour
{
    protected WeaponKitController host;
    protected PlayerCombat combat;
    protected PlayerController movement;
    protected ComboPatternTracker tracker;
    protected WeaponSO weapon;
    protected WeaponKitSO data;
    protected KitLayers layers;
    protected Transform fxRoot;

    public abstract string KitId { get; }
    public abstract string AbilityName { get; }
    public abstract float DefaultAbilityCooldown { get; }

    public string StatusLine { get; private set; } = string.Empty;

    protected GameObject PlayerObject => combat != null ? combat.gameObject : null;
    protected Vector2 PlayerPos => combat != null ? (Vector2)combat.transform.position : Vector2.zero;
    protected int TierIndex => TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : 0;

    /// <summary>Kit verisi (yoksa kod varsayilani) sayisal parametresi.</summary>
    protected float P(string key, float fallback) => data != null ? data.Get(key, fallback) : fallback;

    public void Initialize(WeaponKitController owner, PlayerCombat playerCombat, PlayerController playerMovement,
        ComboPatternTracker comboTracker, WeaponSO equipped, WeaponKitSO kitData, KitLayers newLayers, Transform effectsRoot)
    {
        host = owner;
        combat = playerCombat;
        movement = playerMovement;
        tracker = comboTracker;
        weapon = equipped;
        data = kitData;
        layers = newLayers;
        fxRoot = effectsRoot;
        OnInitialized();
    }

    public void SetLayers(KitLayers newLayers)
    {
        KitLayers old = layers;
        layers = newLayers;
        OnLayersChanged(old);
    }

    protected virtual void OnInitialized() { }
    protected virtual void OnLayersChanged(KitLayers old) { }

    public virtual void HandleAttackStarted(PlayerAttackFeedbackData d) { }
    public virtual void HandleAttackHit(PlayerAttackHitFeedbackData d) { }
    public virtual void HandleSwingFinished(PlayerSwingResult r) { }
    public virtual void HandleDodgeEnded() { }
    public virtual void HandleParrySuccess(bool isRanged) { }
    public virtual void Tick(float now) { }

    /// <summary>Yetenek tusu. True donerse denetleyici bekleme suresini baslatir.</summary>
    public virtual bool TryActivateAbility(float now) { return false; }

    public virtual void Dispose() { }

    protected void SetStatus(string text)
    {
        text = text ?? string.Empty;
        if (text == StatusLine) return;
        StatusLine = text;
        if (host != null) host.NotifyStatusChanged();
    }
}
