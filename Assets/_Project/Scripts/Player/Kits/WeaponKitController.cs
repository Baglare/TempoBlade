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

    private WeaponSO shownWeapon;
    private WeaponKitSO shownKitData;
    private WeaponRarity shownRarity = (WeaponRarity)(-1);
    private string shownOath = "\u0001";
    private string shownKitId = "\u0001";
    private float nextPoll;

    private float abilityReadyTime;
    private float abilityTotal;
    private bool subscribed;
    private readonly System.Collections.Generic.HashSet<string> warnedKeys = new System.Collections.Generic.HashSet<string>();

    /// <summary>Test ve arayuz: kusanilan silahin kit kimligi (kit yoksa bos).</summary>
    public string ActiveKitId => kit != null ? kit.KitId : string.Empty;
    /// <summary>Test: yetenek beklemesinden kalan sure (sn).</summary>
    public float AbilityRemaining => Mathf.Max(0f, abilityReadyTime - Time.time);
    /// <summary>Son kullanimin toplam bekleme suresi (HUD halkasi icin; yalniz okunur).</summary>
    public float AbilityCooldownTotal => abilityTotal;
    /// <summary>Test: yetenek tusuna basilmis gibi dener (ayni kosullar; modal ve oyun durumu haric).</summary>
    public bool TryAbilityForTest()
    {
        if (kit == null || !AbilityUnlocked || combat == null || !combat.IsAlive || Time.time < abilityReadyTime) return false;
        return ActivateAbility(Time.time);
    }
    /// <summary>Test: etkin kit davranisi (yoksa null).</summary>
    public WeaponKitBehaviour ActiveKit => kit;
    /// <summary>Test: Dash baslamis gibi kite bildirir (Dash'le iptal olan hazirliklari olcmek icin).</summary>
    public void NotifyDodgeStartedForTest(Vector2 direction) { HandleDodgeStarted(direction); }
    /// <summary>Test: oyuncu hasar almis gibi kite bildirir (hasarla iptal olan hazirliklari kare yarisi olmadan olcmek icin).</summary>
    public void NotifyHurtForTest() { if (kit != null) kit.NotifyHurt(); }
    /// <summary>Test: silah, nadirlik ya da Yemin degisikligini beklemeden simdi cozer.</summary>
    public void ResolveNow() { Resolve(); }

    /// <summary>
    /// Saldiri baslarken toparlanma carpani (1 = degisiklik yok, &lt;1 = avantaj). PlayerCombat.BeginAttackAction okur;
    /// ActionSpec.Scaled taban siniri (minRecovery01) yine gecerlidir. Kit yoksa 1.
    /// </summary>
    public float AttackRecoveryMultiplier(bool heavyStep)
    {
        if (kit == null) return 1f;
        float m = kit.AttackRecoveryMultiplier(Time.time, heavyStep);
        return m > 0f ? m : 1f;
    }

    /// <summary>Yetenek tusu girisi yerine UI bu olayi dinler: durum satiri degisti.</summary>
    public event Action OnStatusChanged;

    /// <summary>Kitin aktif yetenek adi (kit yoksa bos).</summary>
    public string AbilityName => kit != null ? kit.AbilityName : string.Empty;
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
        if (movement != null)
        {
            movement.OnDodgeStarted += HandleDodgeStarted;
            movement.OnDodgeEnded += HandleDodgeEnded;
        }
        if (parry != null) parry.OnParrySuccess += HandleParrySuccess;
        CombatCore.AddFactListener(HandleFact);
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
        if (movement != null)
        {
            movement.OnDodgeStarted -= HandleDodgeStarted;
            movement.OnDodgeEnded -= HandleDodgeEnded;
        }
        if (parry != null) parry.OnParrySuccess -= HandleParrySuccess;
        CombatCore.RemoveFactListener(HandleFact);
        subscribed = false;
    }

    private void HandleAttackStarted(PlayerAttackFeedbackData d) { if (kit != null) kit.HandleAttackStarted(d); }
    private void HandleAttackHit(PlayerAttackHitFeedbackData d) { if (kit != null) kit.HandleAttackHit(d); }
    private void HandleSwingFinished(PlayerSwingResult r) { if (kit != null) kit.HandleSwingFinished(r); }
    private void HandleDodgeStarted(Vector2 direction) { if (kit != null) kit.NotifyDodgeStarted(direction); }
    private void HandleDodgeEnded() { if (kit != null) kit.HandleDodgeEnded(); }
    // Yalniz birincil olgular: ikincil (Child) olgular kit kosulu sayilmaz (K08: ikincil etki kendini beslemez).
    private void HandleFact(CombatFact fact)
    {
        if (kit == null || fact.depth != 0) return;
        // Hasar alindi: hazirligi hasarla dusen gecikmeli etkiler, can bu arada iyilesse de duser.
        if (fact.kind == CombatFactKind.DamageTaken || fact.kind == CombatFactKind.HeavyDamageTaken) kit.NotifyHurt();
        kit.HandleFact(fact);
    }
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
        kit.RunPending(now);
        kit.Tick(now);

        if (AbilityUnlocked && combat.IsAlive && CanUseAbilityNow() && now >= abilityReadyTime
            && TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.Ability))
        {
            ActivateAbility(now);
        }
    }

    private bool ActivateAbility(float now)
    {
        if (!kit.TryActivateAbility(now)) return false;
        abilityTotal = ResolveAbilityCooldown();
        abilityReadyTime = now + abilityTotal;
        NotifyStatusChanged();
        return true;
    }

    private static bool CanUseAbilityNow()
    {
        if (ModalUIManager.HasOpenModal) return false;
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameManager.GameState.Gameplay) return false;
        return true;
    }

    private float ResolveAbilityCooldown()
    {
        if (shownKitData != null && shownKitData.abilityCooldown > 0f) return shownKitData.abilityCooldown;
        return kit != null ? kit.DefaultAbilityCooldown : 12f;
    }

    /// <summary>Silah, kit verisi, nadirlik ya da yemin degistiyse kiti kurar/gunceller.</summary>
    private void Resolve()
    {
        WeaponSO weapon = combat.EquippedWeapon;
        WeaponKitSO kitData = weapon != null ? weapon.kit : null;
        WeaponRarity rarity = weapon != null ? combat.CurrentWeaponRarity : WeaponRarity.Normal;
        string oath = weapon != null ? WeaponProgressionService.GetActiveOathId(weapon) : string.Empty;
        if (oath == null) oath = string.Empty;

        // K20: kit, silahin kalici kimliginden secilir (WeaponKitCatalog). Silah turu ya da gorunen ad kit secmez;
        // bilinmeyen silah ya da kit sessizce kilica dusmez (kit yok + bir kez uyari). Silaha bagli kit verisi yalniz
        // ayni kite aitse kullanilir (yanlis baglanmis veri baska kitin sayilarini ezemez).
        string kitId = weapon != null ? WeaponKitCatalog.KitIdForWeapon(weapon.weaponId) : string.Empty;
        if (weapon != null && string.IsNullOrEmpty(kitId))
            WarnOnce("kit-yok:" + weapon.weaponId, "[Kit] Silahin kiti yok (kimlik '" + weapon.weaponId + "', ad '" + weapon.weaponName + "'); kit kurulmadi.");
        if (kitData != null && kitData.kitId != kitId)
        {
            WarnOnce("kit-veri:" + (weapon != null ? weapon.weaponId : "") + ":" + kitData.kitId,
                "[Kit] Silaha bagli kit verisi '" + kitData.kitId + "' bu silahin kiti '" + kitId + "' degil; veri yok sayildi.");
            kitData = null;
        }

        bool rebuild = weapon != shownWeapon || kitData != shownKitData || kitId != shownKitId;
        if (!rebuild && rarity == shownRarity && oath == shownOath) return;

        KitLayers layers = KitLayers.From(rarity, oath);

        if (rebuild)
        {
            DisposeKit();
            kit = CreateKit(kitId);
            if (kit == null && !string.IsNullOrEmpty(kitId))
                WarnOnce("kit-kod:" + kitId, "[Kit] Kit kimligi '" + kitId + "' icin davranis sinifi yok; kit kurulmadi.");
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
            case WeaponKitCatalog.SwordRhythm: return new SwordRhythmKit();
            case WeaponKitCatalog.DaggerSeam: return new DaggerSeamKit();
            case WeaponKitCatalog.FayHatti: return new FayHattiKit();
            case WeaponKitCatalog.KirikAkor: return new KirikAkorKit();
            case WeaponKitCatalog.IkizKiymik: return new IkizKiymikKit();
            case WeaponKitCatalog.SonCinlama: return new SonCinlamaKit();
            case WeaponKitCatalog.Dikilitas: return new DikilitasKit();
            case WeaponKitCatalog.OndenGiden: return new OndenGidenKit();
            case WeaponKitCatalog.KalanIplik: return new KalanIplikKit();
            case WeaponKitCatalog.CokenYildiz: return new CokenYildizKit();
            case WeaponKitCatalog.BirbiriniArayan: return new BirbiriniArayanKit();
            case WeaponKitCatalog.DogumPencesi: return new DogumPencesiKit();
            case WeaponKitCatalog.AnneninKilici: return new AnneninKiliciKit();
            case WeaponKitCatalog.BabaninBoynuzu: return new BabaninBoynuzuKit();
            default: return null;
        }
    }

    private void WarnOnce(string key, string message)
    {
        if (!warnedKeys.Add(key)) return;
        Debug.LogWarning(message);
    }

    private void EnsureFxRoot()
    {
        if (fxRoot == null)
        {
            // Sahne kokunde: oyuncu hareket ederken cizgiler/hayaletler dunyada kalir.
            var go = new GameObject("WeaponKitFx");
            fxRoot = go.transform;
        }
    }

    private void DisposeKit()
    {
        if (kit != null)
        {
            try { kit.DisposeInternal(); }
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
    }
}
