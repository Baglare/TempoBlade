using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncunun eylemlerinden (Vurus/Atilma/Savusturma/Carpisma) nota akisi kurar ve
/// PlayerCombat saldiriyi baslatirken kalip vurgusu (accent) verir.
/// Savusturma notasi: ParrySystem.OnParrySuccess (basarili blok/deflect).
/// Es referansi: PlayerCombat.OnSwingFinished + NextAttackReadyTime (bkz. ComboPatternMatcher).
/// </summary>
public class ComboPatternTracker : MonoBehaviour
{
    private const float RefreshSeconds = 0.25f;
    private const int CueSemitone = 9;
    private const float CueVolume = 0.2f;

    public event Action<ComboPattern> OnAccent;
    public event Action OnNotesChanged;
    /// <summary>Es penceresi acildi ve en az bir kalip Es ile devam edebilir (pencere basina bir kez).</summary>
    public event Action OnRestWindowOpened;
    /// <summary>Es penceresi kapandi (nota geldi, pencere bitti ya da tampon sifirlandi).</summary>
    public event Action OnRestWindowClosed;

    private readonly ComboPatternMatcher matcher = new ComboPatternMatcher();
    private PlayerCombat combat;
    private PlayerController controller;
    private ParrySystem parry;
    private IReadOnlyList<ComboPattern> patterns;       // butun kaliplar
    private readonly List<ComboPattern> active = new List<ComboPattern>(); // kilidi acik kaliplar
    private WeaponSO patternsWeapon;
    private bool patternsResolved;
    private WeaponRarity shownRarity;
    private int shownLevel = -1;
    private bool shownUnlockAll;
    private float nextRefresh;
    private bool restOpen;
    private AudioSource cueSource;

    public ComboPatternMatcher Matcher => matcher;

    /// <summary>Acik: vurgu verildikten sonra nota tamponu SIFIRLANMAZ (vurus notasi eklenir); kalip zincirleri ust uste binebilir.</summary>
    public bool RetainNotesOnAccent;

    /// <summary>En son verilen vurgunun kalibi (hic verilmediyse null).</summary>
    public ComboPattern LastAccentPattern { get; private set; }

    /// <summary>Es penceresi su an acik (ve bir kalip devam edebilir) mi.</summary>
    public bool IsRestWindowOpen => restOpen;

    private ComboPattern forcedPattern;

    /// <summary>Silahin butun kaliplari (kilitli olanlar dahil).</summary>
    public IReadOnlyList<ComboPattern> Patterns
    {
        get
        {
            Refresh(false);
            return patterns;
        }
    }

    /// <summary>Silahin su an kullanilabilir (kilidi acik) kaliplari; eslesme ve HUD ilerlemesi bunu kullanir.</summary>
    public IReadOnlyList<ComboPattern> ActivePatterns
    {
        get
        {
            Refresh(false);
            return active;
        }
    }

    public int WeaponLevel => combat != null ? combat.CurrentWeaponLevel : 0;
    public WeaponRarity WeaponRarityNow => combat != null ? combat.CurrentWeaponRarity : WeaponRarity.Normal;
    public WeaponSO Weapon => combat != null ? combat.currentWeapon : null;

    /// <summary>UI icin: silahin butun kaliplari.</summary>
    public IReadOnlyList<ComboPattern> GetAllPatterns() => Patterns;

    /// <summary>UI icin: kalip bu silahin nadirligi ve seviyesiyle acik mi.</summary>
    public bool IsPatternUnlocked(ComboPattern pattern)
    {
        return OlcuDefaults.IsUnlocked(pattern, WeaponRarityNow, WeaponLevel);
    }

    public static ComboPatternTracker EnsureFor(GameObject player)
    {
        if (player == null) return null;
        var tracker = player.GetComponent<ComboPatternTracker>();
        if (tracker == null) tracker = player.AddComponent<ComboPatternTracker>();
        return tracker;
    }

    private void Awake()
    {
        combat = GetComponent<PlayerCombat>();
        controller = GetComponent<PlayerController>();
        parry = GetComponent<ParrySystem>();
    }

    private void OnEnable()
    {
        if (controller != null) controller.OnDodgeStarted += HandleDodge;
        if (parry != null) parry.OnParrySuccess += HandleParrySuccess;
        if (combat != null) combat.OnSwingFinished += HandleSwingFinished;
        BladeClash.OnClash += HandleClash;
    }

    private void OnDisable()
    {
        if (controller != null) controller.OnDodgeStarted -= HandleDodge;
        if (parry != null) parry.OnParrySuccess -= HandleParrySuccess;
        if (combat != null) combat.OnSwingFinished -= HandleSwingFinished;
        BladeClash.OnClash -= HandleClash;
        SetRestWindow(false);
    }

    private void Update()
    {
        UpdateRestWindow();
    }

    // ================================================================ cozum / kilit
    private void Refresh(bool force)
    {
        WeaponSO weapon = combat != null ? combat.currentWeapon : null;
        bool weaponChanged = !patternsResolved || weapon != patternsWeapon;
        if (!force && !weaponChanged && Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + RefreshSeconds;

        if (weaponChanged)
        {
            bool hadWeapon = patternsResolved && patternsWeapon != null;
            patterns = OlcuDefaults.GetPatterns(weapon);
            patternsWeapon = weapon;
            patternsResolved = true;
            OlcuTimingProfile timing = OlcuDefaults.ResolveTiming(weapon);
            matcher.SetTiming(timing.maxGap, timing.restOpen, timing.restWindow);
            if (hadWeapon && matcher.Count > 0)
            {
                matcher.Clear();
                OnNotesChanged?.Invoke();
            }
            shownLevel = -1; // kilitleri yeniden hesapla
        }

        WeaponRarity rarity = WeaponRarityNow;
        int level = WeaponLevel;
        bool unlockAll = OlcuDefaults.UnlockAllForPrototype;
        if (shownLevel == level && shownRarity == rarity && shownUnlockAll == unlockAll) return;
        shownLevel = level;
        shownRarity = rarity;
        shownUnlockAll = unlockAll;

        active.Clear();
        if (patterns != null)
        {
            for (int i = 0; i < patterns.Count; i++)
                if (OlcuDefaults.IsUnlocked(patterns[i], rarity, level)) active.Add(patterns[i]);
        }
    }

    // ================================================================ notalar
    private void HandleDodge(Vector2 dir) => PushNote(ComboNote.Atilma);
    private void HandleParrySuccess(bool isRanged) => PushNote(ComboNote.Savusturma);

    private void HandleClash(GameObject player, EnemyBase enemy, Vector2 point)
    {
        if (player != gameObject) return;
        PushNote(ComboNote.Carpisma);
        CombatTelemetryHub.EnsureFor(gameObject)?.RecordAction(CombatActionType.Clash, gameObject, enemy);
    }

    private void HandleSwingFinished(PlayerSwingResult result)
    {
        float nextReady = combat != null ? combat.NextAttackReadyTime : result.time;
        matcher.NotifySwingFinished(result.time, nextReady);
        UpdateRestWindow();
    }

    /// <summary>Disaridan (silah kiti, yetenek) nota ekler; zaman damgasi simdidir.</summary>
    public void PushExternalNote(ComboNote note)
    {
        PushNote(note);
        if (note == ComboNote.Vurus)
        {
            // Savurusu olmayan vurus (ornegin Mekik): bitis hemen bildirilir, yoksa Es penceresi acilmaz.
            matcher.NotifySwingFinished(Time.time, Time.time);
            UpdateRestWindow();
        }
    }

    /// <summary>Bir sonraki saldiriyi, notalar eslesmeden bu kalibin vurgusu yapar (tek kullanimlik).</summary>
    public void QueueForcedAccent(ComboPattern pattern)
    {
        forcedPattern = pattern;
    }

    private void PushNote(ComboNote note)
    {
        Refresh(false);
        matcher.Push(note, Time.time);
        OnNotesChanged?.Invoke();
        UpdateRestWindow();
    }

    /// <summary>Saldiri basladiginda cagrilir. Kalip tamamlandiysa vurguyu dondurur, degilse Vurus notasini ekler ve null doner.</summary>
    public ComboAccent ConsumeAccentForAttack(out ComboPattern pattern)
    {
        Refresh(true);
        float now = Time.time;
        if (forcedPattern != null)
        {
            pattern = forcedPattern;
            forcedPattern = null;
        }
        else
        {
            pattern = matcher.MatchAttack(now, active);
        }

        if (pattern != null)
        {
            LastAccentPattern = pattern;
            if (RetainNotesOnAccent)
                matcher.Push(ComboNote.Vurus, now); // tampon korunur, bu vurus da notalara girer
            else
                matcher.Clear(); // vurgular ust uste binmesin; bu saldiri icin nota eklenmez
            OnNotesChanged?.Invoke();
            UpdateRestWindow();
            CombatTelemetryHub.EnsureFor(gameObject)?.RecordAction(CombatActionType.Accent, gameObject);
            OnAccent?.Invoke(pattern);
            return pattern.accent;
        }

        matcher.Push(ComboNote.Vurus, now);
        OnNotesChanged?.Invoke();
        UpdateRestWindow();
        return null;
    }

    // ================================================================ Es penceresi
    private void UpdateRestWindow()
    {
        Refresh(false);
        SetRestWindow(matcher.CanContinueWithRest(Time.time, active));
    }

    private void SetRestWindow(bool open)
    {
        if (open == restOpen) return;
        restOpen = open;
        if (open)
        {
            PlayRestCue();
            OnRestWindowOpened?.Invoke();
        }
        else
        {
            OnRestWindowClosed?.Invoke();
        }
    }

    private void PlayRestCue()
    {
        float volume = CueVolume * TempoSettings.SfxVolume;
        if (volume <= 0.0001f) return;
        if (cueSource == null)
        {
            var go = new GameObject("OlcuCue");
            go.transform.SetParent(transform, false);
            cueSource = go.AddComponent<AudioSource>();
            cueSource.playOnAwake = false;
            cueSource.spatialBlend = 0f;
        }
        int tier = TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : 0;
        AudioClip clip = ProceduralSfx.GetNote(CueSemitone, Mathf.Clamp(tier, 0, 1));
        if (clip != null) cueSource.PlayOneShot(clip, volume);
    }
}
