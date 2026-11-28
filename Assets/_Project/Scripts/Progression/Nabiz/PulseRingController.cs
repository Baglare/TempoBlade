using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Nabiz: iki kalp, iki halka.
/// - Iblis Kalbi (SaveData.pulseRing): isabet eden her saldiri halkayi bir adim ilerletir ve o adimdaki tokeni vurusa uygular.
/// - Insan Kalbi (SaveData.humanRing): savunma basarilari ilerletir (parry, kilic carpismasi, gercek tehlikeden dash, Kanli Kabul).
///   Uyku halinde baslar; 10 savunma basarisi sayilinca (kayitli + run) ani uyanir.
/// Tokenlarin hicbir yan etkisi halkayi yeniden tetiklemez: hasar EnemyBase.TakeSecondaryDamage ile gider.
/// Tokenlarin sayilari PulseTokenLibrarySO'dan gelir.
/// </summary>
public class PulseRingController : MonoBehaviour
{
    /// <summary>(yeni head index, ates eden token) - yalniz Iblis halkasi. Eski dinleyiciler icin korunur.</summary>
    public event Action<int, PulseTokenId> OnStep;
    /// <summary>(kalp, yeni head index, adimdaki token) - her iki halka. Dinleniyorsa token ates etmemis olabilir (GetRest).</summary>
    public event Action<PulseHeart, int, PulseTokenId> OnHeartStep;
    /// <summary>Insan Kalbi bu run'da uyandi.</summary>
    public event Action OnHumanHeartAwakened;

    private PulseRing demonRing = new PulseRing(PulseRing.DefaultDemonSteps);
    private PulseRing humanRing = new PulseRing(PulseRing.DefaultHumanSteps);
    private PlayerCombat combat;
    private ParrySystem parry;

    // Iblis: saldiri basina bir adim
    private bool armed;
    private int armedAttackId;

    // Insan: savunma ritmi ve Cakisma
    private float lastDefensiveTime = -99f;
    private PulseTokenId pendingConflictToken;
    private float pendingConflictUntil = -1f;
    private bool pendingConflictUsed = true;

    // Duruş: sonraki darbeyi azalt
    private Func<float, float> durusModifier;
    private bool durusActive;
    private float durusReduction;
    private float durusUntil;

    // ---- erisimciler (HUD / panel)
    public IReadOnlyList<PulseTokenId> Steps => demonRing.Steps;
    public int Head => demonRing.Head;

    public IReadOnlyList<PulseTokenId> GetSteps(PulseHeart heart) => GetRing(heart).Steps;
    public int GetHead(PulseHeart heart) => GetRing(heart).Head;
    /// <summary>Yuvanin kalan dinlenme turu (0 = hazir).</summary>
    public int GetRest(PulseHeart heart, int slot) => GetRing(heart).GetRest(slot);
    public PulseHeartStatus GetStatus(PulseHeart heart) => PulseRingRules.GetStatus(heart);
    public bool IsDominant(PulseHeart heart) => PulseRingRules.IsDominant(heart);
    /// <summary>Form secilmis ve bu kalp baskin degil.</summary>
    public bool IsSecondary(PulseHeart heart) => PulseRingRules.IsSecondary(heart);
    public bool HumanHeartAwake => PulseRingRules.IsHumanAwake();
    public int HumanHeartProgress => PulseRingRules.HumanHeartProgress();

    private PulseRing GetRing(PulseHeart heart) => heart == PulseHeart.Demon ? demonRing : humanRing;

    public static PulseRingController EnsureFor(GameObject player)
    {
        if (player == null) return null;
        var c = player.GetComponent<PulseRingController>();
        if (c == null) c = player.AddComponent<PulseRingController>();
        return c;
    }

    private void Awake()
    {
        combat = GetComponent<PlayerCombat>();
        parry = GetComponent<ParrySystem>();
        durusModifier = ModifyIncomingDamage;
        ReloadFromSave();
    }

    private void OnEnable()
    {
        if (combat == null) combat = GetComponent<PlayerCombat>();
        if (parry == null) parry = GetComponent<ParrySystem>();
        if (durusModifier == null) durusModifier = ModifyIncomingDamage;

        if (combat != null)
        {
            combat.OnAttackStarted += HandleAttackStarted;
            combat.OnAttackHit += HandleAttackHit;
            combat.AddIncomingDamageModifier(durusModifier);
        }
        if (parry != null) parry.OnParrySuccess += HandleParrySuccess;
        BladeClash.OnClash += HandleClash;
        PlayerStyleAnalyzer.OnThreatDodged += HandleThreatDodged;
        HeroFormController.OnFormAction += HandleFormAction;
    }

    private void OnDisable()
    {
        if (combat != null)
        {
            combat.OnAttackStarted -= HandleAttackStarted;
            combat.OnAttackHit -= HandleAttackHit;
            combat.RemoveIncomingDamageModifier(durusModifier);
        }
        if (parry != null) parry.OnParrySuccess -= HandleParrySuccess;
        BladeClash.OnClash -= HandleClash;
        PlayerStyleAnalyzer.OnThreatDodged -= HandleThreatDodged;
        HeroFormController.OnFormAction -= HandleFormAction;
        durusActive = false;
    }

    private void Update()
    {
        if (durusActive && Time.time > durusUntil) durusActive = false;
    }

    // ================================================================ yukleme / kayit
    /// <summary>Iki halkayi da kayittan yeniden kurar (oda gecisinde konum korunur, duzenlemede sifirlanir).</summary>
    public void ReloadFromSave()
    {
        LoadHeart(PulseHeart.Demon);
        LoadHeart(PulseHeart.Human);
    }

    private void LoadHeart(PulseHeart heart)
    {
        PulseRing ring = GetRing(heart);
        ring.SetSteps(PulseRingRules.LoadSteps(heart));

        PulseHeartCommit.RingMemory mem = PulseHeartCommit.GetMemory(heart);
        if (mem.signature != null && mem.signature == Signature(ring))
            ring.Restore(mem.head, mem.rest);
    }

    private static string Signature(PulseRing ring) => string.Join(",", ring.Steps);

    private void SaveMemory(PulseHeart heart)
    {
        PulseRing ring = GetRing(heart);
        PulseHeartCommit.RingMemory mem = PulseHeartCommit.GetMemory(heart);
        mem.signature = Signature(ring);
        mem.head = ring.Head;
        mem.rest = ring.CopyRest();
    }

    /// <summary>Iblis halkasini gunceller, kayda yazar ve kaydeder (editor araci / eski cagrilar).</summary>
    public void ApplyStepsAndSave(IList<PulseTokenId> steps) => ApplyStepsAndSave(PulseHeart.Demon, steps);

    /// <summary>Halkayi gunceller, kayda yazar ve kaydeder.</summary>
    public void ApplyStepsAndSave(PulseHeart heart, IList<PulseTokenId> steps)
    {
        PulseRing ring = GetRing(heart);
        ring.SetSteps(steps);
        PulseHeartCommit.GetMemory(heart).signature = null;
        if (SaveManager.Instance == null || SaveManager.Instance.data == null) return;
        PulseRingRules.WriteSteps(heart, new List<PulseTokenId>(ring.Steps));
        SaveManager.Instance.Save();
    }

    // ================================================================ Iblis Kalbi
    private void HandleAttackStarted(PlayerAttackFeedbackData data)
    {
        armed = true;
        armedAttackId = data.attackId;
        if (data.isAccent) TryHumanConflict();
    }

    private void HandleAttackHit(PlayerAttackHitFeedbackData data)
    {
        if (!armed || data.enemy == null || data.healthDamage <= 0f) return;
        if (armedAttackId > 0 && data.attackId > 0 && data.attackId != armedAttackId) return;
        armed = false;

        if (PulseRingRules.GetStatus(PulseHeart.Demon) != PulseHeartStatus.Active) return;

        PulseStep step = demonRing.Step();
        SaveMemory(PulseHeart.Demon);

        if (step.fired)
        {
            bool accent = (combat != null && combat.IsAccentAttack) || data.isAccent;
            bool conflict = accent && PulseRingRules.CanConflict(PulseHeart.Demon);
            ApplyDemonToken(step.token, data, conflict);
            if (conflict) Popup("ÇAKIŞMA!", TempoUITheme.Violet, 6f, 2f);
        }

        OnStep?.Invoke(demonRing.Head, step.token);
        OnHeartStep?.Invoke(PulseHeart.Demon, demonRing.Head, step.token);
    }

    private void ApplyDemonToken(PulseTokenId token, PlayerAttackHitFeedbackData data, bool conflict)
    {
        EnemyBase target = data.enemy;
        float damage = data.healthDamage;
        PulseTokenDefinition d = PulseTokenLibrarySO.Get(token);
        switch (token)
        {
            case PulseTokenId.Kivilcim:
                if (TempoManager.Instance != null) TempoManager.Instance.AddTempo(d.Value(conflict));
                break;

            case PulseTokenId.Yarik:
                target.TakeSecondaryDamage(0f, damage * d.Value(conflict), gameObject);
                break;

            case PulseTokenId.Patlama:
                Explode(target, damage * d.Value(conflict), d.Radius(conflict), data.direction);
                break;

            case PulseTokenId.Kanatma:
            {
                int baseTicks = Mathf.Max(1, d.ticks);
                float tickDamage = damage * d.Value(conflict) / baseTicks;
                float interval = d.duration / baseTicks;
                StartCoroutine(BleedRoutine(target, tickDamage, d.Ticks(conflict), interval));
                break;
            }

            case PulseTokenId.Yanki:
                StartCoroutine(EchoRoutine(target, damage * d.Value(conflict), d.EchoCount(conflict), d.delay, data.direction));
                break;

            case PulseTokenId.Aclik:
                if (combat != null) combat.Heal(d.Value(conflict));
                break;
        }
    }

    private void Explode(EnemyBase target, float damage, float radius, Vector2 direction)
    {
        Vector2 center = target.transform.position;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        // Hasar sirasinda liste degisebilir: geriye dogru dolas.
        for (int i = all.Count - 1; i >= 0; i--)
        {
            if (i >= all.Count) continue;
            EnemyBase e = all[i];
            if (e == null || e == target || e.IsDying) continue;
            if (((Vector2)e.transform.position - center).sqrMagnitude > radius * radius) continue;
            e.TakeSecondaryDamage(damage, 0f, gameObject);
            HitSpray.EmitOnEnemy(e, direction, true, false);
        }
    }

    private IEnumerator BleedRoutine(EnemyBase enemy, float tickDamage, int ticks, float interval)
    {
        for (int i = 0; i < ticks; i++)
        {
            yield return new WaitForSeconds(interval);
            if (enemy == null || enemy.IsDying) yield break;
            enemy.TakeSecondaryDamage(tickDamage, 0f, gameObject);
        }
    }

    private IEnumerator EchoRoutine(EnemyBase enemy, float damage, int count, float delay, Vector2 direction)
    {
        for (int i = 0; i < count; i++)
        {
            yield return new WaitForSeconds(delay);
            if (enemy == null || enemy.IsDying) yield break;
            enemy.TakeSecondaryDamage(damage, 0f, gameObject);
            HitSpray.EmitOnEnemy(enemy, direction, false, false);
        }
    }

    // ================================================================ Insan Kalbi
    private void HandleParrySuccess(bool isRanged) => OnDefensiveSuccess();
    private void HandleClash(GameObject player, EnemyBase enemy, Vector2 point) { if (player == gameObject) OnDefensiveSuccess(); }
    private void HandleThreatDodged() => OnDefensiveSuccess();

    private void HandleFormAction(HeroFormAction action)
    {
        // Iblis formunda parry tusu Kanli Kabul'dur; emilen darbe savunma basarisidir.
        if (action == HeroFormAction.BloodAbsorbed) OnDefensiveSuccess();
    }

    /// <summary>Tek bir savunma basarisi: uyanis sayacina yazilir, kalp aktifse halkayi bir adim ilerletir.</summary>
    private void OnDefensiveSuccess()
    {
        float now = Time.time;
        if (now - lastDefensiveTime < PulseRingRules.MinHumanStepInterval) return;
        lastDefensiveTime = now;

        CountHumanEvent();
        if (PulseRingRules.GetStatus(PulseHeart.Human) != PulseHeartStatus.Active) return;
        StepHuman();
    }

    private void CountHumanEvent()
    {
        if (PulseRingRules.IsHumanAwake()) return;

        RunManager rm = RunManager.Instance;
        if (rm != null) rm.runHumanHeartEvents++;
        else if (SaveManager.Instance != null && SaveManager.Instance.data != null) SaveManager.Instance.data.humanHeartEvents++;

        if (PulseRingRules.HumanHeartProgress() >= PulseRingRules.HumanAwakenThreshold)
            AwakenHumanHeart();
    }

    private void AwakenHumanHeart()
    {
        RunManager rm = RunManager.Instance;
        if (rm != null) rm.runHumanHeartAwakened = true;
        else if (SaveManager.Instance != null && SaveManager.Instance.data != null) SaveManager.Instance.data.humanHeartAwakened = true;

        LoadHeart(PulseHeart.Human);
        Popup("İnsan Kalbi uyandı", TempoUITheme.Cyan, 7.5f, 2.4f);
        OnHumanHeartAwakened?.Invoke();
    }

    private void StepHuman()
    {
        PulseStep step = humanRing.Step();
        SaveMemory(PulseHeart.Human);

        if (step.fired)
        {
            ApplyHumanToken(step.token);
            pendingConflictToken = step.token;
            pendingConflictUntil = Time.time + PulseRingRules.HumanConflictWindow;
            pendingConflictUsed = false;
        }
        else
        {
            pendingConflictUntil = 0f; // Es ya da dinlenen yuva: onceki adimin Cakisma hakki tasinmaz
        }

        OnHeartStep?.Invoke(PulseHeart.Human, humanRing.Head, step.token);
    }

    private void ApplyHumanToken(PulseTokenId token)
    {
        PulseTokenDefinition d = PulseTokenLibrarySO.Get(token);
        switch (token)
        {
            case PulseTokenId.Nefes:
                if (combat != null) combat.Heal(d.Value(false));
                break;

            case PulseTokenId.Durus:
                durusReduction = Mathf.Max(durusActive ? durusReduction : 0f, d.Value(false));
                durusActive = true;
                durusUntil = Time.time + (d.duration > 0f ? d.duration : 6f);
                break;

            case PulseTokenId.Okuma:
                if (parry != null) parry.NextWindowMultiplier = Mathf.Max(parry.NextWindowMultiplier, d.Value(false));
                break;

            case PulseTokenId.Sogukkanlilik:
                if (TempoManager.Instance != null) TempoManager.Instance.FreezeDecay(d.Value(false));
                break;
        }
    }

    /// <summary>Insan Cakismasi: Vurgu saldirisi baslarken, son insan adiminin etkisini Cakisma surumune yukseltir (adim basina bir kez).</summary>
    private void TryHumanConflict()
    {
        if (pendingConflictUsed || Time.time > pendingConflictUntil) return;
        if (!PulseRingRules.CanConflict(PulseHeart.Human)) return;
        pendingConflictUsed = true;

        PulseTokenId token = pendingConflictToken;
        PulseTokenDefinition d = PulseTokenLibrarySO.Get(token);
        switch (token)
        {
            case PulseTokenId.Nefes:
                if (combat != null) combat.Heal(Mathf.Max(0f, d.Value(true) - d.Value(false)));
                break;

            case PulseTokenId.Durus:
                if (durusActive) durusReduction = Mathf.Max(durusReduction, d.Value(true));
                break;

            case PulseTokenId.Okuma:
                // Parry sistemi "mukemmel sayilsin" anahtari sunmuyor: pencere iki katina uzar. Pencere tuketildiyse etki yok.
                if (parry != null && parry.NextWindowMultiplier > 1f)
                    parry.NextWindowMultiplier = Mathf.Max(parry.NextWindowMultiplier, d.Value(true));
                break;

            case PulseTokenId.Sogukkanlilik:
                if (TempoManager.Instance != null) TempoManager.Instance.FreezeDecay(d.Value(true));
                break;
        }
        Popup("ÇAKIŞMA!", TempoUITheme.Cyan, 6f, 2f);
    }

    private float ModifyIncomingDamage(float amount)
    {
        if (!durusActive || amount <= 0f) return amount;
        durusActive = false; // tek kullanimlik; modifier listeden cikarilmaz (hasar dongusu sirasinda liste degismesin)
        return amount * (1f - Mathf.Clamp01(durusReduction));
    }

    private void Popup(string text, Color color, float size, float height)
    {
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * height, text, color, size);
    }
}
