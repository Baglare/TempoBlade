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
    // Cakisma hakki Vurgu saldirisi baslarken AYRILIR, saldiri taahhut edilince (AttackStarted, ayni kok) tuketilir ve
    // etkisi o anda uygulanir; taahhutten once iptal edilen saldiri (AttackCancelled) hakki tuketmez, odul birakmaz
    // (kaynak kod incelemesi K17; Olcu'nun gecici V notasiyla ayni kural).
    private readonly HumanConflictClaim conflictClaim = new HumanConflictClaim();

    // Duruş: sonraki darbeyi azalt
    private Func<float> durusModifier;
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

    /// <summary>Halkanin adim yonu (+1 ileri, -1 geri).</summary>
    public int GetDirection(PulseHeart heart) => GetRing(heart).Direction;

    /// <summary>
    /// Halka yonunu cevirir (perk ikincil etkisi; olgu uretmez, odul vermez). Kalp etkin degilse bir sey yapmaz.
    /// Yon halka hafizasina yazilir: kosu icindeki oda gecislerinde korunur, yeni kosu ileri yonle baslar (K18).
    /// Iki kalbin yonu birbirinden bagimsizdir.
    /// </summary>
    public bool ReverseDirection(PulseHeart heart)
    {
        if (PulseRingRules.GetStatus(heart) != PulseHeartStatus.Active) return false;
        GetRing(heart).Reverse();
        SaveMemory(heart);
        return true;
    }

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
        durusModifier = TakeDurusReduction;
        ReloadFromSave();
    }

    private void OnEnable()
    {
        if (combat == null) combat = GetComponent<PlayerCombat>();
        if (parry == null) parry = GetComponent<ParrySystem>();
        if (durusModifier == null) durusModifier = TakeDurusReduction;

        if (combat != null)
        {
            combat.OnAttackStarted += HandleAttackStarted;
            combat.OnAttackHit += HandleAttackHit;
            combat.AddIncomingDamageReduction(durusModifier);
        }
        // Kalp adimlari birincil olgulardan: Insan savunma olgusundan (tehdit basina bir kez), Iblis saldirinin ilk
        // HitLanded'inden (saldiri basina bir kez). Jeton hasari ikincildir, olgu yayimlamaz: halka kendini besleyemez.
        CombatCore.AddFactListener(HandleFact);
    }

    private void OnDisable()
    {
        if (combat != null)
        {
            combat.OnAttackStarted -= HandleAttackStarted;
            combat.OnAttackHit -= HandleAttackHit;
            combat.RemoveIncomingDamageReduction(durusModifier);
        }
        CombatCore.RemoveFactListener(HandleFact);
        durusActive = false;
    }

    private void HandleFact(CombatFact fact)
    {
        if (!fact.IsPrimary) return;
        // K17: Insan Cakismasi saldirinin taahhudunde kesinlesir. Hazirlikta vazgecilen (ya da kesilen) Vurgu saldirisi
        // ayirmayi birakir: hak durur, XP olgusu / iyilesme / diger etkiler uretilmez.
        if (fact.kind == CombatFactKind.AttackStarted)
        {
            if (conflictClaim.Commit(fact.rootId, out PulseTokenId conflictToken))
                ApplyHumanConflict(conflictToken, fact.rootId);
            return;
        }
        if (fact.kind == CombatFactKind.AttackCancelled)
        {
            conflictClaim.Cancel(fact.rootId);
            return;
        }
        if (CombatFact.IsDefenseSuccess(fact.kind))
        {
            // V3 P9 yuklem tablosu: Kanli Kabul ve dengeli Clash adim uretmez; eylem basina bir adim (HumanHeartGate).
            if (!HumanHeartGate.Advances(fact.kind)) return;
            ActionResolver actions = CombatCore.Actions;
            if (actions != heartGateResolver) { humanGate.Reset(); heartGateResolver = actions; }
            if (CombatCore.Facts.TryConsume(fact.rootId, "heart") && humanGate.TryStep(fact.kind, HumanActionKey(fact.kind, actions)))
                OnDefensiveSuccess(fact);
            return;
        }
        if (fact.kind == CombatFactKind.HitLanded && fact.subject is EnemyBase enemy && fact.magnitude > 0f
            && combat != null && fact.rootId == combat.CurrentAttackRoot
            && CombatCore.Facts.TryConsume(fact.rootId, "demonHeart"))
        {
            StepDemon(enemy, fact.magnitude, fact.rootId);
        }
    }

    private void Update()
    {
        if (durusActive && Time.time > durusUntil) durusActive = false;
    }

    // ================================================================ yukleme / kayit
    /// <summary>Iki halkayi da kayittan yeniden kurar (oda gecisinde konum ve yon korunur, duzenlemede sifirlanir).</summary>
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
            ring.Restore(mem.head, mem.rest, mem.visited, mem.laps, mem.direction);
    }

    private static string Signature(PulseRing ring) => string.Join(",", ring.Steps);

    private void SaveMemory(PulseHeart heart)
    {
        PulseRing ring = GetRing(heart);
        PulseHeartCommit.RingMemory mem = PulseHeartCommit.GetMemory(heart);
        mem.signature = Signature(ring);
        mem.head = ring.Head;
        mem.rest = ring.CopyRest();
        mem.visited = ring.VisitedMask;
        mem.laps = ring.Laps;
        mem.direction = ring.Direction;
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
        // Saldiri baslangici Hazirliktir (vazgecilebilir): Cakisma burada uygulanmaz, hak bu saldirinin kokune ayrilir.
        // Pencere ve kalp kosulu basis aninda degerlendirilir (eski zamanlama); Vurgu degilse onceki ayirma duser.
        bool reserve = data.isAccent && combat != null && conflictClaim.Available(Time.time)
            && PulseRingRules.CanConflict(PulseHeart.Human);
        conflictClaim.Reserve(reserve ? combat.CurrentAttackRoot : 0, Time.time);
    }

    // Son isabetin yonu (jeton gorselleri icin); adim karari olgudan gelir.
    private Vector2 lastHitDirection = Vector2.right;

    private void HandleAttackHit(PlayerAttackHitFeedbackData data)
    {
        if (data.direction.sqrMagnitude > 0.0001f) lastHitDirection = data.direction;
    }

    /// <summary>Iblis Kalbi: saldirinin ilk hasarli isabeti (HitLanded) halkayi bir adim ilerletir.</summary>
    private void StepDemon(EnemyBase enemy, float damage, long rootId)
    {
        armed = false;
        if (PulseRingRules.GetStatus(PulseHeart.Demon) != PulseHeartStatus.Active) return;

        // Perk kancalari: siradaki Es yuvasi atlanabilir (Senkop), adim bildirilir ve ates eden jetona guc carpani doner
        // (Sakli Vurus, Armoni). Jeton etkisi ikincildir; halkayi yeniden adimlatmaz.
        PulseStep step = demonRing.Step(demonRing.NextIsRest && PerkHooks.HeartSkipRest(PulseHeart.Demon, demonRing.Laps));
        SaveMemory(PulseHeart.Demon);
        float perkPower = PerkHooks.HeartStepped(PulseHeart.Demon, step, enemy);
        // Senkop turu atlanan Es ile kapattiysa tur, yeni turun ilk jetonu atesmeden once kapanir (inceleme 4, madde 8).
        if (step.lapClosedBeforeStep)
            PublishOrigin(CombatFactKind.PulseFullTurn, rootId, 0f, enemy);

        if (step.fired)
        {
            bool accent = combat != null && combat.IsAccentAttack;
            bool conflict = accent && PulseRingRules.CanConflict(PulseHeart.Demon);
            Vector2 dir = (Vector2)enemy.transform.position - (Vector2)transform.position;
            var data = new PlayerAttackHitFeedbackData
            {
                attacker = gameObject,
                enemy = enemy,
                healthDamage = damage,
                direction = dir.sqrMagnitude > 0.0001f ? dir.normalized : lastHitDirection,
                isAccent = accent
            };
            // Dogal (gecerli) Iblis Kalbi tetiklemesi: I05 Kadim Nabiz gucu yalniz bu yolda (jeton kendi kendini besleyemez).
            ApplyDemonToken(step.token, data, conflict, PerkStats.Get(PerkStat.DemonHeartPowerMult) * perkPower);
            PublishOrigin(CombatFactKind.HeartTriggered, rootId, (int)step.token, enemy);
            // Capraz Nabiz: dogal tetikleme (saldirinin ilk gercek isabeti), iki kalp de etkinse uyumlu cift aranir.
            CrossPulseRuntime.OnHeartFired(gameObject, PulseHeart.Demon, step.token, rootId, enemy);
            if (conflict)
            {
                PublishOrigin(CombatFactKind.PulseOverlap, rootId, (int)step.token, enemy);
                Popup("ÇAKIŞMA!", TempoUITheme.Violet, 6f, 2f);
            }
        }
        // Tam tur: en az halka uzunlugu kadar adim (yon degisimi ya da atlama turu kisaltmaz; ileri yonde eskisiyle ayni an).
        if (step.turnCompleted && !step.lapClosedBeforeStep)
            PublishOrigin(CombatFactKind.PulseFullTurn, rootId, 0f, enemy);

        OnStep?.Invoke(demonRing.Head, step.token);
        OnHeartStep?.Invoke(PulseHeart.Demon, demonRing.Head, step.token);
    }

    private void ApplyDemonToken(PulseTokenId token, PlayerAttackHitFeedbackData data, bool conflict, float power = 1f)
    {
        EnemyBase target = data.enemy;
        float damage = data.healthDamage;
        PulseTokenDefinition d = PulseTokenLibrarySO.Get(token);
        float v = PerkMath.HeartScaled(d.Value(conflict), power);
        switch (token)
        {
            case PulseTokenId.Kivilcim:
                // Jeton Tempo'su ikincil kapsamda: kademe olgusu ikincil olur, birincil TierUp XP'si uretmez.
                if (TempoManager.Instance != null)
                {
                    PerkHooks.SecondaryScope++;
                    try { TempoManager.Instance.AddTempo(v); }
                    finally { PerkHooks.SecondaryScope--; }
                }
                break;

            case PulseTokenId.Yarik:
                target.TakeSecondaryDamage(0f, damage * v, gameObject);
                break;

            case PulseTokenId.Patlama:
                Explode(target, damage * v, d.Radius(conflict), data.direction);
                break;

            case PulseTokenId.Kanatma:
            {
                int baseTicks = Mathf.Max(1, d.ticks);
                float tickDamage = damage * v / baseTicks;
                float interval = d.duration / baseTicks;
                StartCoroutine(BleedRoutine(target, tickDamage, d.Ticks(conflict), interval));
                break;
            }

            case PulseTokenId.Yanki:
                StartCoroutine(EchoRoutine(target, damage * v, d.EchoCount(conflict), d.delay, data.direction));
                break;

            case PulseTokenId.Aclik:
                if (combat != null) combat.Heal(v);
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
    /// <summary>
    /// Tek bir savunma basarisi (Parry, kacinma, carpisma, Kanli Kabul; tehdit basina bir kez): uyanis sayacina yazilir,
    /// kalp aktifse halkayi bir adim ilerletir.
    /// </summary>
    // V3 P9: eylem basina bir Insan Kalbi adimi (eski 0.15 sn kuresel bekleme farkli tehditleri dusurebiliyordu).
    private readonly HumanHeartGate humanGate = new HumanHeartGate();
    private ActionResolver heartGateResolver;

    /// <summary>
    /// Savunma olgusunu ureten oyuncu eyleminin kimligi: kacinma Hareket seridinin (Dash), Parry ve Clash El seridinin
    /// (Parry penceresi / saldiri) son calismasi. Ayni pencere iki tehdidi karsilasa da tek eylemdir.
    /// </summary>
    private static long HumanActionKey(CombatFactKind kind, ActionResolver actions)
    {
        if (actions == null) return 0;
        bool move = kind == CombatFactKind.Dodge || kind == CombatFactKind.LastMomentDodge;
        ActionTimeline lane = move ? actions.Move : actions.Hand;
        return (move ? 2L : 1L) * 1000000007L + lane.Serial;
    }

    private void OnDefensiveSuccess(CombatFact origin)
    {
        lastDefensiveTime = Time.time;

        CountHumanEvent();
        if (PulseRingRules.GetStatus(PulseHeart.Human) != PulseHeartStatus.Active) return;
        StepHuman(origin);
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

    private void StepHuman(CombatFact origin)
    {
        PulseStep step = humanRing.Step(humanRing.NextIsRest && PerkHooks.HeartSkipRest(PulseHeart.Human, humanRing.Laps));
        SaveMemory(PulseHeart.Human);
        float perkPower = PerkHooks.HeartStepped(PulseHeart.Human, step, null);
        if (step.turnCompleted)
            PublishFrom(CombatFactKind.PulseFullTurn, origin, 0f);

        if (step.fired)
        {
            PublishFrom(CombatFactKind.HeartTriggered, origin, (int)step.token);
            // Capraz Nabiz: dogal tetikleme (gercek savunma basarisi, tehdit basina bir).
            CrossPulseRuntime.OnHeartFired(gameObject, PulseHeart.Human, step.token, origin.rootId, null);
            // Dogal (gecerli) Insan Kalbi tetiklemesi: H05 Kirik Boynuz gucu yalniz bu yolda (Cakisma surumu degismez).
            ApplyHumanToken(step.token, PerkStats.Get(PerkStat.HumanHeartPowerMult) * perkPower);
            conflictClaim.OnStepFired(step.token, Time.time + PulseRingRules.HumanConflictWindow);
        }
        else
        {
            conflictClaim.OnStepQuiet(); // Es ya da dinlenen yuva: onceki adimin Cakisma hakki tasinmaz
        }

        OnHeartStep?.Invoke(PulseHeart.Human, humanRing.Head, step.token);
    }

    private void ApplyHumanToken(PulseTokenId token, float power = 1f)
    {
        PulseTokenDefinition d = PulseTokenLibrarySO.Get(token);
        switch (token)
        {
            case PulseTokenId.Nefes:
                if (combat != null) combat.Heal(PerkMath.HeartScaled(d.Value(false), power));
                break;

            case PulseTokenId.Durus:
                // Azaltma orani EffectMath tavanini asamaz.
                durusReduction = Mathf.Max(durusActive ? durusReduction : 0f,
                    PerkMath.HeartScaled(d.Value(false), power, EffectMath.MaxDamageReduction));
                durusActive = true;
                durusUntil = Time.time + (d.duration > 0f ? d.duration : 6f);
                break;

            case PulseTokenId.Okuma:
                if (parry != null) parry.NextWindowMultiplier = Mathf.Max(parry.NextWindowMultiplier, PerkMath.HeartScaledMultiplier(d.Value(false), power));
                break;

            case PulseTokenId.Sogukkanlilik:
                if (TempoManager.Instance != null) TempoManager.Instance.FreezeDecay(PerkMath.HeartScaled(d.Value(false), power));
                break;
        }
    }

    /// <summary>
    /// Insan Cakismasi: Vurgu saldirisi taahhut edilince, hakki ayiran insan adiminin etkisini Cakisma surumune yukseltir
    /// (adim basina bir kez; hak ve kosullar HumanConflictClaim'de). rootId: taahhut edilen saldirinin koku.
    /// </summary>
    private void ApplyHumanConflict(PulseTokenId token, long rootId)
    {
        // Hedefsiz olgu (saldirinin taahhudunde): XP kokeni savasilan en guclu canli dusman (yoksa kalite None, XP yok).
        PublishOrigin(CombatFactKind.PulseOverlap, rootId, 0f, SkillFactProducers.StrongestLiveEnemy());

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

    /// <summary>
    /// Durus jetonunun azaltmasi (PlayerCombat hasarli darbede sorar). Tek kullanimlik: sorulunca tuketilir. Deger burada
    /// uygulanmaz; Siginak, Kizil Zirh ve istatistikle tek yerde birlesir (EffectMath tavani; inceleme 4, madde 3).
    /// </summary>
    private float TakeDurusReduction()
    {
        if (!durusActive || Time.time > durusUntil) { durusActive = false; return 0f; }
        durusActive = false; // kaynak listeden cikarilmaz (hasar dongusu sirasinda liste degismesin)
        return Mathf.Clamp01(durusReduction);
    }

    /// <summary>
    /// Kalp olgulari tehditten bagimsizdir ama XP icin gercek bir koken tasir: tetikleyen olayin dusmani (Iblis: isabet
    /// alan dusman); yoksa savasilan en guclu canli dusman. Canli gercek dusman yoksa kalite None: XP yok.
    /// </summary>
    private static void PublishOrigin(CombatFactKind kind, long rootId, float magnitude, EnemyBase enemy)
    {
        if (enemy == null || enemy.IsDying) enemy = SkillFactProducers.StrongestLiveEnemy();
        CombatCore.Publish(kind, rootId, magnitude, 0, ThreatBridge.EntityId(enemy), ThreatBridge.QualityOf(enemy), enemy);
    }

    /// <summary>Insan Kalbi: savunma olgusunun kokenini (dusman, kalite) tasir; kalite yoksa en guclu canli dusman.</summary>
    private static void PublishFrom(CombatFactKind kind, CombatFact origin, float magnitude)
    {
        EnemyBase enemy = origin.subject as EnemyBase;
        if (origin.quality != ThreatQuality.None && origin.enemyId != 0)
        {
            CombatCore.Publish(kind, origin.rootId, magnitude, 0, origin.enemyId, origin.quality, enemy);
            return;
        }
        PublishOrigin(kind, origin.rootId, magnitude, enemy);
    }

    private void Popup(string text, Color color, float size, float height)
    {
        // size: eski cagri imzasi; boyut CombatCallout'ta turden gelir.
        CombatCallout.ShowDynamic(CalloutCatalog.PulsePrefix, transform.position + Vector3.up * height, text, color);
    }
}
