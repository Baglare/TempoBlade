using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncunun eylemlerinden (Vurus/Atilma/Savusturma/Carpisma) nota akisi kurar ve
/// PlayerCombat saldiriyi baslatirken kalip vurgusu (accent) verir.
/// Savusturma notasi: ParrySystem.OnParrySuccess (basarili blok/deflect).
/// </summary>
public class ComboPatternTracker : MonoBehaviour
{
    public event Action<ComboPattern> OnAccent;
    public event Action OnNotesChanged;

    private readonly ComboPatternMatcher matcher = new ComboPatternMatcher();
    private PlayerCombat combat;
    private PlayerController controller;
    private ParrySystem parry;
    private IReadOnlyList<ComboPattern> patterns;
    private WeaponSO patternsWeapon;
    private bool patternsResolved;

    public ComboPatternMatcher Matcher => matcher;

    /// <summary>Acik: vurgu verildikten sonra nota tamponu SIFIRLANMAZ (vurus notasi eklenir); kalip zincirleri ust uste binebilir.</summary>
    public bool RetainNotesOnAccent;

    /// <summary>En son verilen vurgunun kalibi (hic verilmediyse null).</summary>
    public ComboPattern LastAccentPattern { get; private set; }

    private ComboPattern forcedPattern;

    public IReadOnlyList<ComboPattern> Patterns
    {
        get
        {
            WeaponSO weapon = combat != null ? combat.currentWeapon : null;
            if (!patternsResolved || weapon != patternsWeapon)
            {
                patterns = OlcuDefaults.GetPatterns(weapon);
                patternsWeapon = weapon;
                patternsResolved = true;
            }
            return patterns;
        }
    }

    public int WeaponLevel => combat != null ? combat.CurrentWeaponLevel : 0;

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
        BladeClash.OnClash += HandleClash;
    }

    private void OnDisable()
    {
        if (controller != null) controller.OnDodgeStarted -= HandleDodge;
        if (parry != null) parry.OnParrySuccess -= HandleParrySuccess;
        BladeClash.OnClash -= HandleClash;
    }

    private void HandleDodge(Vector2 dir) => PushNote(ComboNote.Atilma);
    private void HandleParrySuccess(bool isRanged) => PushNote(ComboNote.Savusturma);

    private void HandleClash(GameObject player, EnemyBase enemy, Vector2 point)
    {
        if (player == gameObject) PushNote(ComboNote.Carpisma);
    }

    /// <summary>Disaridan (silah kiti, yetenek) nota ekler; zaman damgasi simdidir.</summary>
    public void PushExternalNote(ComboNote note) => PushNote(note);

    /// <summary>Bir sonraki saldiriyi, notalar eslesmeden bu kalibin vurgusu yapar (tek kullanimlik).</summary>
    public void QueueForcedAccent(ComboPattern pattern)
    {
        forcedPattern = pattern;
    }

    private void PushNote(ComboNote note)
    {
        matcher.Push(note, Time.time);
        OnNotesChanged?.Invoke();
    }

    /// <summary>Saldiri basladiginda cagrilir. Kalip tamamlandiysa vurguyu dondurur, degilse Vurus notasini ekler ve null doner.</summary>
    public ComboAccent ConsumeAccentForAttack(out ComboPattern pattern)
    {
        float now = Time.time;
        if (forcedPattern != null)
        {
            pattern = forcedPattern;
            forcedPattern = null;
        }
        else
        {
            pattern = matcher.MatchAttack(now, Patterns, WeaponLevel);
        }

        if (pattern != null)
        {
            LastAccentPattern = pattern;
            if (RetainNotesOnAccent)
                matcher.Push(ComboNote.Vurus, now); // tampon korunur, bu vurus da notalara girer
            else
                matcher.Clear(); // vurgular ust uste binmesin; bu saldiri icin nota eklenmez
            OnNotesChanged?.Invoke();
            OnAccent?.Invoke(pattern);
            return pattern.accent;
        }

        matcher.Push(ComboNote.Vurus, now);
        OnNotesChanged?.Invoke();
        return null;
    }
}
