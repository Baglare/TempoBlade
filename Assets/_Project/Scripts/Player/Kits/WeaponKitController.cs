using System;
using UnityEngine;

/// <summary>
/// Silah kiti denetleyicisi (oyuncuda tek). Kusanilan silahin kitini (WeaponKitSO ya da silah turu varsayilani) secer,
/// nadirlige gore katmanlari acar, oyun olaylarini kite iletir, yetenek tusunu ve beklemesini yonetir.
/// PlayerCombat.Start bunu yaratir. Oynanis gorsellere bagli degildir.
/// </summary>
public class WeaponKitController : MonoBehaviour
{
    private const float PollInterval = 0.25f;

    private PlayerCombat combat;
    private PlayerController movement;
    private ParrySystem parry;
    private ComboPatternTracker tracker;

    private WeaponKitBehaviour kit;
    private Transform fxRoot;
    private AudioSource audioSource;

    private WeaponSO shownWeapon;
    private WeaponKitSO shownKitData;
    private WeaponRarity shownRarity = (WeaponRarity)(-1);
    private string shownOath = "\u0001";
    private string shownKitId = "\u0001";
    private float nextPoll;

    private float abilityReadyTime;
    private float abilityTotal;
    private bool subscribed;

    /// <summary>Yetenek tusu girisi yerine UI bu olayi dinler: durum satiri degisti.</summary>
    public event Action OnStatusChanged;

    /// <summary>Etkin kitin kimligi (kit yoksa bos).</summary>
    public string ActiveKitId => kit != null ? kit.KitId : string.Empty;
    /// <summary>Kitin aktif yetenek adi (kit yoksa bos).</summary>
    public string AbilityName => kit != null ? kit.AbilityName : string.Empty;
    public float AbilityCooldownTotal => abilityTotal;
    public float AbilityCooldownRemaining => Mathf.Max(0f, abilityReadyTime - Time.time);
    /// <summary>Yetenek acik mi (Efsanevi+ ve kitin yetenegi var).</summary>
    public bool AbilityUnlocked { get; private set; }
    /// <summary>Kisa durum yazisi (ornek "Akort x3", "Dikiş 2 düğüm"); yoksa bos.</summary>
    public string StatusLine => kit != null ? kit.StatusLine : string.Empty;

    public static WeaponKitController EnsureFor(GameObject player)
    {
        if (player == null) return null;
        var controller = player.GetComponent<WeaponKitController>();
        if (controller == null) controller = player.AddComponent<WeaponKitController>();
        return controller;
    }

    internal void NotifyStatusChanged()
    {
        OnStatusChanged?.Invoke();
    }

    internal Transform FxRoot => fxRoot;
    internal AudioSource KitAudio => audioSource;

    private void Awake()
    {
        combat = GetComponent<PlayerCombat>();
        movement = GetComponent<PlayerController>();
        parry = GetComponent<ParrySystem>();
    }

    private void OnEnable()
    {
        Subscribe();
        nextPoll = 0f;
    }

    private void OnDisable()
    {
        Unsubscribe();
        DisposeKit();
        DestroyFxRoot();
    }

    private void OnDestroy()
    {
        Unsubscribe();
        DisposeKit();
        DestroyFxRoot();
    }

    private void Subscribe()
    {
        if (subscribed) return;
        if (combat != null)
        {
            combat.OnAttackStarted += HandleAttackStarted;
            combat.OnAttackHit += HandleAttackHit;
            combat.OnSwingFinished += HandleSwingFinished;
        }
        if (movement != null) movement.OnDodgeEnded += HandleDodgeEnded;
        if (parry != null) parry.OnParrySuccess += HandleParrySuccess;
        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        if (combat != null)
        {
            combat.OnAttackStarted -= HandleAttackStarted;
            combat.OnAttackHit -= HandleAttackHit;
            combat.OnSwingFinished -= HandleSwingFinished;
        }
        if (movement != null) movement.OnDodgeEnded -= HandleDodgeEnded;
        if (parry != null) parry.OnParrySuccess -= HandleParrySuccess;
        subscribed = false;
    }

    private void HandleAttackStarted(PlayerAttackFeedbackData d) { if (kit != null) kit.HandleAttackStarted(d); }
    private void HandleAttackHit(PlayerAttackHitFeedbackData d) { if (kit != null) kit.HandleAttackHit(d); }
    private void HandleSwingFinished(PlayerSwingResult r) { if (kit != null) kit.HandleSwingFinished(r); }
    private void HandleDodgeEnded() { if (kit != null) kit.HandleDodgeEnded(); }
    private void HandleParrySuccess(bool isRanged) { if (kit != null) kit.HandleParrySuccess(isRanged); }

    private void Update()
    {
        if (combat == null) return;

        if (Time.unscaledTime >= nextPoll)
        {
            nextPoll = Time.unscaledTime + PollInterval;
            Resolve();
        }

        if (kit == null) return;

        float now = Time.time;
        kit.Tick(now);

        if (AbilityUnlocked && combat.IsAlive && CanUseAbilityNow() && now >= abilityReadyTime
            && TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.Ability))
        {
            if (kit.TryActivateAbility(now))
            {
                abilityTotal = ResolveAbilityCooldown();
                abilityReadyTime = now + abilityTotal;
                NotifyStatusChanged();
            }
        }
    }

    private static bool CanUseAbilityNow()
    {
        if (ModalUIManager.HasOpenModal) return false;
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Gameplay) return false;
        return true;
    }

    private float ResolveAbilityCooldown()
    {
        WeaponSO w = combat.EquippedWeapon;
        WeaponKitSO so = w != null ? w.kit : null;
        if (so != null && so.abilityCooldown > 0f) return so.abilityCooldown;
        return kit != null ? kit.DefaultAbilityCooldown : 12f;
    }

    /// <summary>Silah, kit verisi, nadirlik ya da yemin degistiyse kiti kurar/gunceller.</summary>
    private void Resolve()
    {
        WeaponSO weapon = combat.EquippedWeapon;
        WeaponKitSO kitData = weapon != null ? weapon.kit : null;
        WeaponRarity rarity = weapon != null ? combat.CurrentWeaponRarity : WeaponRarity.Normal;
        string oath = weapon != null ? WeaponProgressionService.GetOathId(weapon.weaponName) : string.Empty;
        if (oath == null) oath = string.Empty;

        string kitId = string.Empty;
        if (weapon != null)
        {
            kitId = kitData != null && !string.IsNullOrEmpty(kitData.kitId) ? kitData.kitId : WeaponKitDefaults.GetKitId(weapon.weaponType);
        }

        bool rebuild = weapon != shownWeapon || kitData != shownKitData || kitId != shownKitId;
        if (!rebuild && rarity == shownRarity && oath == shownOath) return;

        KitLayers layers = KitLayers.From(rarity, oath);

        if (rebuild)
        {
            DisposeKit();
            kit = CreateKit(kitId);
            if (kit != null)
            {
                EnsureFxRoot();
                if (tracker == null) tracker = GetComponent<ComboPatternTracker>();
                kit.Initialize(this, combat, movement, tracker, weapon, kitData, layers, fxRoot);
            }
            abilityReadyTime = 0f;
            abilityTotal = 0f;
        }
        else if (kit != null)
        {
            kit.SetLayers(layers);
        }

        shownWeapon = weapon;
        shownKitData = kitData;
        shownKitId = kitId;
        shownRarity = rarity;
        shownOath = oath;
        AbilityUnlocked = kit != null && layers.ability && !string.IsNullOrEmpty(kit.AbilityName);
        NotifyStatusChanged();
    }

    private static WeaponKitBehaviour CreateKit(string kitId)
    {
        switch (kitId)
        {
            case WeaponKitDefaults.SwordKitId: return new SwordRhythmKit();
            case WeaponKitDefaults.DaggerKitId: return new DaggerSeamKit();
            default: return null;
        }
    }

    private void EnsureFxRoot()
    {
        if (fxRoot == null)
        {
            // Sahne kokunde: oyuncu hareket ederken cizgiler/hayaletler dunyada kalir.
            var go = new GameObject("WeaponKitFx");
            fxRoot = go.transform;
            var audioGo = new GameObject("KitAudio");
            audioGo.transform.SetParent(fxRoot, false);
            audioSource = audioGo.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }
    }

    private void DisposeKit()
    {
        if (kit != null)
        {
            try { kit.Dispose(); }
            catch (Exception e) { Debug.LogException(e); }
            kit = null;
        }
        AbilityUnlocked = false;
        shownWeapon = null;
        shownKitData = null;
        shownKitId = "\u0001";
        shownRarity = (WeaponRarity)(-1);
        shownOath = "\u0001";
    }

    private void DestroyFxRoot()
    {
        if (fxRoot != null) Destroy(fxRoot.gameObject);
        fxRoot = null;
        audioSource = null;
    }
}
