using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncunun eylemlerinden (Vurus/Atilma/Savusturma/Carpisma) nota akisi kurar ve
/// PlayerCombat saldiriyi baslatirken kalip vurgusu (accent) verir.
/// Savusturma (S) ve Carpisma (C) notalari birincil savunma olgularindan gelir (CombatCore.Facts; tehdit basina bir kez),
/// Atilma (A) Dash baslangicindan, Vurus (V) saldiri baslangicindan.
/// Es referansi: PlayerCombat.OnSwingFinished + NextAttackReadyTime (sonraki saldirinin YASAL oldugu an; zorunlu
/// toparlanma Es sayilmaz, bkz. ComboPatternMatcher).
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
    private int timingPerkVersion = -1;
    private float timingMemoryMult = 1f;
    private float timingRestMult = 1f;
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
        if (combat != null) combat.OnSwingFinished += HandleSwingFinished;
        CombatCore.AddFactListener(HandleFact);
    }

    private void OnDisable()
    {
        if (controller != null) controller.OnDodgeStarted -= HandleDodge;
        if (combat != null) combat.OnSwingFinished -= HandleSwingFinished;
        CombatCore.RemoveFactListener(HandleFact);
        FlushPending();
        SetRestWindow(false);
    }

    private void Update()
    {
        UpdateRestWindow();
    }

    private void LateUpdate()
    {
        // Ayni karede cozulen notalar deterministik sirayla (A, S, C) tampona girer.
        FlushPending();
    }

    // ================================================================ cozum / kilit
    private void Refresh(bool force)
    {
        WeaponSO weapon = combat != null ? combat.currentWeapon : null;
        bool weaponChanged = !patternsResolved || weapon != patternsWeapon;
        // Perk istatistikleri degistiyse (C02 Nota Hafizasi) zamanlama yeniden kurulur; notalar silinmez.
        bool perksChanged = timingPerkVersion != PerkStats.Version;
        if (!force && !weaponChanged && !perksChanged && Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + RefreshSeconds;

        // Sureli perk katkilari (C11 Son Nota, C13 Kusurlu Beste) Version'u degistirmez: carpan degeri de izlenir.
        float memoryMult = PerkStats.Get(PerkStat.NoteMemoryMult);
        float restMult = PerkStats.Get(PerkStat.RestWindowMult);
        if (!Mathf.Approximately(memoryMult, timingMemoryMult) || !Mathf.Approximately(restMult, timingRestMult))
            perksChanged = true;

        if (weaponChanged || perksChanged)
        {
            timingPerkVersion = PerkStats.Version;
            timingMemoryMult = memoryMult;
            timingRestMult = restMult;
            // Silaha ozgu hafiza suresi (animasyon surelerini zaten icerir) perk carpaniyla uzar; Es penceresi genisleyebilir.
            OlcuTimingProfile timing = OlcuDefaults.ResolveTiming(weapon);
            matcher.SetTiming(timing.maxGap * memoryMult, timing.restOpen, timing.restWindow * restMult);
        }

        if (weaponChanged)
        {
            bool hadWeapon = patternsResolved && patternsWeapon != null;
            patterns = OlcuDefaults.GetPatterns(weapon);
            patternsWeapon = weapon;
            patternsResolved = true;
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
    // A: Dash baslangici. S ve C: birincil savunma olgulari, tehdit basina bir kez (Facts.TryConsume).
    // Ayni karede birden cok nota cozulurse sira A, S, C, V: A/S/C kare sonuna (ya da saldiri baslangicina) kadar bekler
    // ve oyle siralanir; V saldiri baslarken bekleyenlerden SONRA eklenir. Zaman damgalari olcekli oyun zamanidir
    // (Time.time): vurus duraklamasi ve yavas cekim olcuyu bozmaz, Es penceresi de ayni saatle isler.
    private struct PendingNote
    {
        public ComboNote note;
        public float time;
        public int order;
    }

    private readonly List<PendingNote> pending = new List<PendingNote>(4);
    private int pendingOrder;

    private void HandleDodge(Vector2 dir) => QueueNote(ComboNote.Atilma);

    private void HandleFact(CombatFact fact)
    {
        if (!fact.IsPrimary) return;
        switch (fact.kind)
        {
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
            case CombatFactKind.BloodAccept:
                if (CombatCore.Facts.TryConsume(fact.rootId, "olcuS"))
                    QueueNote(ComboNote.Savusturma);
                break;
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashEven:
                if (CombatCore.Facts.TryConsume(fact.rootId, "olcuC"))
                {
                    QueueNote(ComboNote.Carpisma);
                    CombatTelemetryHub.EnsureFor(gameObject)?.RecordAction(CombatActionType.Clash, gameObject, fact.subject as EnemyBase);
                }
                break;
        }
    }

    private void QueueNote(ComboNote note)
    {
        pending.Add(new PendingNote { note = note, time = Time.time, order = pendingOrder++ });
    }

    private void FlushPending()
    {
        if (pending.Count == 0) return;
        // Sira: once zaman, ayni zamanda (ayni kare) A < S < C.
        pending.Sort((a, b) =>
        {
            int t = a.time.CompareTo(b.time);
            if (t != 0) return t;
            int n = ((int)a.note).CompareTo((int)b.note);
            return n != 0 ? n : a.order.CompareTo(b.order);
        });
        for (int i = 0; i < pending.Count; i++)
            PushNote(pending[i].note, pending[i].time);
        pending.Clear();
    }

    private void HandleSwingFinished(PlayerSwingResult result)
    {
        FlushPending();
        float nextReady = combat != null ? combat.NextAttackReadyTime : result.time;
        matcher.NotifySwingFinished(result.time, nextReady);
        UpdateRestWindow();
    }

    /// <summary>Disaridan (silah kiti, yetenek) nota ekler; zaman damgasi simdidir.</summary>
    public void PushExternalNote(ComboNote note)
    {
        FlushPending();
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

    private void PushNote(ComboNote note) => PushNote(note, Time.time);

    private void PushNote(ComboNote note, float time)
    {
        Refresh(false);
        matcher.Push(note, time);
        OnNotesChanged?.Invoke();
        UpdateRestWindow();
    }

    /// <summary>Son vurgu tek yanlis notayla affedildi mi (C08; zayif vurgu).</summary>
    public bool LastAccentForgiven { get; private set; }
    /// <summary>Son Vurgu perk urunu mu (C07 alternatif dizisi, C08 affi): Tempo payi ikincil (inceleme 4, madde 5).</summary>
    public bool LastAccentPerkSourced { get; private set; }
    /// <summary>Son vurgunun saldiri koku (ConsumeAccentForAttack'a verildiyse; yoksa 0).</summary>
    public long LastAccentRoot { get; private set; }

    // C06 Bagli Nota: vurgudan sonra tamponda birakilan son nota (tasinan nota) ve onu ureten kalip.
    private ComboPattern carryFrom;
    private float carryTime = float.NegativeInfinity;
    private readonly List<ComboPattern> carryScratch = new List<ComboPattern>(8);

    /// <summary>Tasinan nota hala tamponun en eski girdisi mi.</summary>
    private bool CarryPresent(float now)
    {
        if (carryFrom == null || matcher.Count == 0 || matcher.IsExpired(now)) return false;
        return matcher.GetNote(0) == ComboNote.Vurus && Mathf.Approximately(matcher.GetTime(0), carryTime);
    }

    /// <summary>Saldiri basladiginda cagrilir. Kalip tamamlandiysa vurguyu dondurur, degilse Vurus notasini ekler ve null doner.</summary>
    public ComboAccent ConsumeAccentForAttack(out ComboPattern pattern) => ConsumeAccentForAttack(out pattern, 0);

    /// <summary>rootId: saldirinin olgu koku (perk vurgu cozumu ve Vurgu olgulari ayni koku izler).</summary>
    public ComboAccent ConsumeAccentForAttack(out ComboPattern pattern, long rootId)
    {
        Refresh(true);
        FlushPending(); // ayni karede cozulen A/S/C notalari V'den once
        float now = Time.time;
        bool forced = forcedPattern != null;
        if (forced)
        {
            pattern = forcedPattern;
            forcedPattern = null;
        }
        else
        {
            pattern = matcher.MatchAttack(now, active);
            // C06: tasinan notayla ayni kalip hemen tekrar tamamlanamaz (her saldiri vurgu olmasin); baska kalip olabilir.
            if (pattern != null && pattern == carryFrom && CarryPresent(now)
                && ComposerRules.CarryBlocks(true, true, pattern.notes.Length, matcher.BuildAttackStream(now, null)))
            {
                carryScratch.Clear();
                for (int i = 0; i < active.Count; i++) if (active[i] != carryFrom) carryScratch.Add(active[i]);
                pattern = matcher.MatchAttack(now, carryScratch);
            }
        }

        // Perk kancasi: alternatif dizi (C07), tek yanlis notanin affi (C08), Buyuk Beste finali (C10). Paylasilan
        // ComboAccent nesnesine yazilmaz; degisiklik kopya vurguyla gelir.
        ComboAccent accent = pattern != null ? pattern.accent : null;
        bool forgiven = false;
        bool perkSourced = false;
        if (!forced)
        {
            PerkAccentResolution res = new PerkAccentResolution { pattern = pattern, accent = accent, rootId = rootId };
            PerkHooks.ResolveAccent(this, now, ref res);
            pattern = res.pattern;
            accent = res.pattern != null ? (res.accent ?? res.pattern.accent) : null;
            forgiven = res.pattern != null && res.forgiven;
            perkSourced = res.pattern != null && (res.perkSourced || res.forgiven);
        }

        if (pattern != null)
        {
            LastAccentPattern = pattern;
            LastAccentForgiven = forgiven;
            LastAccentPerkSourced = perkSourced;
            LastAccentRoot = rootId;
            if (RetainNotesOnAccent)
                matcher.Push(ComboNote.Vurus, now); // tampon korunur, bu vurus da notalara girer
            else
            {
                matcher.Clear(); // vurgular ust uste binmesin; bu saldiri icin nota eklenmez
                carryFrom = null;
                // C06 Bagli Nota: son nota (V) yeni kalibin ilk notasi olarak kalir.
                if (PerkStats.Get(PerkStat.AccentCarryNotesAdd) >= 0.5f)
                {
                    matcher.Push(ComboNote.Vurus, now);
                    carryFrom = pattern;
                    carryTime = now;
                }
            }
            OnNotesChanged?.Invoke();
            UpdateRestWindow();
            CombatTelemetryHub.EnsureFor(gameObject)?.RecordAction(CombatActionType.Accent, gameObject);
            OnAccent?.Invoke(pattern);
            return accent;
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
