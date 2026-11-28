using System.Collections.Generic;
using UnityEngine;

// Iblis agaci: Kan Ayini / Yutucu / Baskalasim Yan perk'leri ve Kan Ayini uzmanlasmasi (I06-I10).

/// <summary>
/// Kan Ayini ortak davranisi (ilk acik ornek surucu).
///  I06 Kan Adagi: TrySacrifice ile mevcut canin kucuk kismi feda edilir, Kan Muhru olusur. Feda hasar degildir: olgu,
///      Tempo, XP, Karsilik ya da "hasar alma" tetigi yoktur (PlayerCombat.PayHealthCost).
///  I07 Kizil Zirh: muhur varken gelen AGIR saldiri bir muhur harcar, hasar azalir (EffectMath tavani; saldiri basina bir kez).
///  I08 Kan Borcu: muhur varken dogrudan isabet hedefi isaretler; ona sonraki isabetler odenen bedeli geri verir (tavanli).
///  I09 Kurban Cemberi: borc tamamlaninca hedefin konumunda kan alani; alanin icinden isabetler iyilestirir (butceli).
///  I10 Kizil Ahit: TryPact ile en yakin dusmanla ahit; sure boyunca azami canin bir kismi muhurlu. Zafer: muhur acilir ve
///      kismi iyilesme; basarisizlik: iyilesme yok. Boss/mini boss: oldurme yerine savas hedefi, senaryolu arada sure durur.
/// </summary>
public sealed class EdgeBloodRitePerk : PerkBehaviour
{
    private static readonly BloodSeals seals = new BloodSeals();
    private static readonly BloodDebt debt = new BloodDebt();
    private static readonly BloodField field = new BloodField();
    private static readonly CrimsonPact pact = new CrimsonPact();
    private static readonly PactLimiter pactLimit = new PactLimiter();
    private static readonly List<EdgeBloodRitePerk> live = new List<EdgeBloodRitePerk>();
    private static readonly PerkResourceMeter sealMeter = new PerkResourceMeter { perkId = "I06", name = "Kan Mührü", color = TempoUITheme.Crimson };
    private static readonly PerkResourceMeter pactMeter = new PerkResourceMeter { perkId = "I10", name = "Kızıl Ahit", color = new Color(0.75f, 0.1f, 0.2f) };
    private static EnemyBase pactTarget;
    private static EnemyBase debtTarget;

    private readonly RepeatLimiter armorLimiter = new RepeatLimiter();
    private float armorReadyAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        live.Clear();
        seals.Clear();
        debt.Clear();
        field.Reset();
        pact.Reset();
        pactLimit.ResetRoom();
        pactTarget = null;
        debtTarget = null;
    }

    private bool Driver { get { return live.Count > 0 && live[0] == this; } }
    private static bool Has(string id) { return PerkHooks.IsActive(id); }
    private static EdgeBloodRitePerk DriverInstance { get { return live.Count > 0 ? live[0] : null; } }

    public static int SealCount { get { return seals.Count; } }
    public static bool PactActive { get { return pact.Active; } }

    protected override void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
        Configure();
        if (Driver && !PerkHooks.ResourceMeters.Contains(sealMeter)) PerkHooks.ResourceMeters.Add(sealMeter);
    }

    protected override void OnDisable()
    {
        live.Remove(this);
        if (live.Count == 0)
        {
            EndPact(false); // respec/olum/sahne: muhur acilir, iyilesme yok
            PerkHooks.ResourceMeters.Remove(sealMeter);
            PerkHooks.ResourceMeters.Remove(pactMeter);
            debt.Clear();
            field.Reset();
            debtTarget = null; // statik dusman referansi perk kapaninca birakilir
        }
    }

    private static void Configure()
    {
        seals.maxSeals = PerkRegistry.I06MaxSeals;
        seals.costFraction = PerkRegistry.I06CostFraction;
        seals.minCost = PerkRegistry.I06MinCost;
        seals.minRemaining01 = PerkRegistry.I06MinRemaining01;
        seals.cooldown = PerkRegistry.I06Cooldown;
        seals.lifetime = PerkRegistry.I06SealSeconds;
        debt.duration = PerkRegistry.I08Seconds;
        debt.repayFraction = PerkRegistry.I08RepayFraction;
        debt.minRepay = PerkRegistry.I08MinRepay;
        field.radius = PerkRegistry.I09Radius;
        field.duration = PerkRegistry.I09Seconds;
        field.healPerHit = PerkRegistry.I09HealPerHit;
        field.budget = PerkRegistry.I09Budget;
        field.cooldown = PerkRegistry.I09Cooldown;
        pact.sealedFraction = PerkRegistry.I10Sealed;
        pact.duration = PerkRegistry.I10Seconds;
        pact.restoreFraction = PerkRegistry.I10Restore;
        pact.bossDamage01 = PerkRegistry.I10BossDamage01;
        pactLimit.bossCooldown = PerkRegistry.I10BossCooldown;
    }

    // ───────────────────────── elle yetenekler (Yetenek kisayolu baglanacak) ─────────────────────────

    /// <summary>I06 Kan Adagi: bedel ode, muhur olustur. Odul (XP/Tempo/olgu) yok. Basariliysa true.</summary>
    public static bool TrySacrifice()
    {
        EdgeBloodRitePerk d = DriverInstance;
        if (d == null || !Has("I06") || d.Ctx == null || d.Ctx.Combat == null) return false;
        PlayerCombat c = d.Ctx.Combat;
        float now = CombatCore.Now;
        float cost = seals.PlanCost(c.CurrentHealth, c.MaxHealth, now);
        if (cost <= 0f) return false;
        float paid = c.PayHealthCost(cost, Mathf.Max(1f, c.MaxHealth * PerkRegistry.I06MinRemaining01));
        if (paid <= 0f || !seals.AddSeal(paid, now)) return false;
        d.Popup("KAN MÜHRÜ " + seals.Count, TempoUITheme.Crimson);
        return true;
    }

    /// <summary>I10 Kizil Ahit: en yakin dusmanla ahit (bir muhur harcar). Basariliysa true.</summary>
    public static bool TryPact()
    {
        EdgeBloodRitePerk d = DriverInstance;
        if (d == null || !Has("I10") || d.Ctx == null || d.Ctx.Combat == null || d.Ctx.Player == null || pact.Active) return false;
        EnemyBase target = Nearest(d.Ctx.Player.transform.position, PerkRegistry.I10Range);
        if (target == null) return false;
        bool boss = EdgeFx.IsBossLike(target);
        float now = CombatCore.Now;
        if (!pactLimit.CanStart(boss, now)) return false;
        float paid;
        if (!seals.TryTake(now, out paid)) return false;
        pactLimit.NoteStarted(boss, now);
        PlayerCombat c = d.Ctx.Combat;
        pact.Start(ThreatBridge.EntityId(target), c.MaxHealth, boss, target.MaxHealth);
        pactTarget = target;
        c.ClampHealthTo(PerkHooks.HealCeiling(c.MaxHealth)); // muhurlu kapasite dolu kalamaz (hasar degil, olgu yok)
        if (!PerkHooks.ResourceMeters.Contains(pactMeter)) PerkHooks.ResourceMeters.Add(pactMeter);
        EdgeFx.Mark(target, TempoUITheme.Crimson, 0.6f);
        d.Popup("KIZIL AHİT", TempoUITheme.Crimson);
        return true;
    }

    private static EnemyBase Nearest(Vector2 p, float range)
    {
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        EnemyBase best = null;
        float bestD = range * range;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e.IsDying || ThreatBridge.QualityOf(e) == ThreatQuality.None) continue;
            float dd = ((Vector2)e.transform.position - p).sqrMagnitude;
            if (dd <= bestD) { bestD = dd; best = e; }
        }
        return best;
    }

    // ───────────────────────── olaylar ─────────────────────────

    public override float SealedHealth() { return Driver ? pact.CurrentSeal : 0f; }

    public override void ModifyIncomingDamage(ref PerkIncomingDamage info)
    {
        if (!Driver || !Has("I07") || info.amount <= 0f || Ctx == null || Ctx.Combat == null) return;
        float now = Ctx.Now;
        if (now < armorReadyAt || seals.Count == 0) return;
        ThreatRecord r = info.threatId != 0 ? CombatCore.Threats.Get(info.threatId) : null;
        bool heavy = (r != null && r.info.weight != ThreatWeight.Light) || info.amount >= Ctx.Combat.MaxHealth * 0.15f;
        if (!heavy || r == null) return; // yalniz gercek dusman saldirisi (tuzak/bedel degil)
        if (!armorLimiter.TryInterval(info.threatId, 999f, now)) return; // saldiri basina bir muhur
        float paid;
        if (!seals.TryTake(now, out paid)) return;
        // Azaltmalar EffectMath ile birlesir: istatistik azaltmasi + Kizil Zirh, toplam %75 tavanli.
        float statMult = Mathf.Max(0.01f, PerkStats.Get(PerkStat.IncomingDamageMult));
        float total = EffectMath.CombineReductions(new[] { Mathf.Clamp01(1f - statMult), PerkRegistry.I07Reduction });
        info.amount *= Mathf.Clamp01((1f - total) / statMult);
        armorReadyAt = now + PerkRegistry.I07Cooldown;
        EdgeFx.Cue(Ctx.Player, -8, 0.2f, 2);
    }

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (!Driver || !pact.Active || pactTarget == null || info.enemy != pactTarget) return;
        info.healthDamageMult *= PerkRegistry.I10DamageBonus;
    }

    public override void OnFact(CombatFact fact)
    {
        if (!Driver || !fact.IsPrimary || Ctx == null || Ctx.Combat == null) return;
        float now = fact.time;
        switch (fact.kind)
        {
            case CombatFactKind.Kill:
                pact.OnTargetKilled(fact.enemyId);
                break;
            case CombatFactKind.BalanceBroken:
                pact.OnBalanceBroken(fact.enemyId);
                break;
            case CombatFactKind.HitLanded:
                OnDirectHit(fact, now);
                break;
        }
    }

    private void OnDirectHit(CombatFact fact, float now)
    {
        if (!EdgeFx.Real(fact) || fact.magnitude <= 0f || fact.rootId == 0 || fact.rootId != Ctx.Combat.CurrentAttackRoot) return;
        EnemyBase enemy = fact.subject as EnemyBase;
        pact.OnDirectDamage(fact.enemyId, fact.magnitude);

        // I09: alanin icinden dogrudan isabet iyilestirir (butce ve saldiri basina bir kez).
        if (Has("I09") && field.Active && Ctx.Player != null)
        {
            Vector2 p = Ctx.Player.transform.position;
            float h = field.OnHit(fact.rootId, p.x, p.y, now);
            if (h > 0f) Ctx.Combat.Heal(h);
        }

        if (!Has("I08")) return;
        if (debt.Active)
        {
            float back = debt.OnHit(fact.enemyId, fact.rootId, now);
            if (back > 0f) Ctx.Combat.Heal(back);
            if (debt.Completed)
            {
                Vector3 at = debtTarget != null ? debtTarget.transform.position : (enemy != null ? enemy.transform.position : Ctx.Player.transform.position);
                if (Has("I09") && field.TryOpen(at.x, at.y, now)) Popup("KURBAN ÇEMBERİ", TempoUITheme.Crimson);
                debtTarget = null;
            }
            return;
        }
        if (enemy == null || enemy.IsDying || seals.Count == 0) return;
        float paid;
        if (!seals.TryTake(now, out paid)) return;
        debt.Mark(fact.enemyId, paid, fact.rootId, now);
        debtTarget = enemy;
        EdgeFx.Mark(enemy, TempoUITheme.Crimson, 0.4f);
    }

    public override void Tick(float now, float dt)
    {
        if (!Driver) return;
        seals.Expire(now);
        debt.Tick(now);
        field.Tick(now);
        if (!debt.Active) debtTarget = null;

        if (pact.Active)
        {
            bool paused = pactTarget != null && pactTarget.IsInScriptedPause;
            pact.Tick(dt, paused);
            if (Ctx == null || Ctx.Combat == null || Ctx.Combat.IsDead) pact.Fail();
            else if (pactTarget == null) pact.Fail(); // hedef olgusuz kayboldu (sahneden cikti)
            // Dogrudan oldurme Kill olgusu (OnFact) zaferi once yazar; burada hala suruyorsa hedef ikincil hasarla ya da
            // olgusuz oldu: zafer degil (inceleme 3, madde 10).
            else if (pactTarget.IsDying) pact.OnTargetLost();
        }
        if (pact.State == PactState.Won || pact.State == PactState.Failed) EndPact(true);

        sealMeter.fill01 = seals.maxSeals > 0 ? (float)seals.Count / seals.maxSeals : 0f;
        sealMeter.name = "Kan Mührü " + seals.Count + "/" + seals.maxSeals;
        sealMeter.highlighted = debt.Active || field.Active;
        pactMeter.fill01 = pact.TimeLeft01;
        pactMeter.highlighted = pact.Active;
    }

    private void EndPact(bool announce)
    {
        bool won = pact.State == PactState.Won;
        if (pact.Active) pact.Fail();
        float heal = pact.Settle(); // muhur kalkar; zaferde iyilesme
        pactTarget = null;
        PerkHooks.ResourceMeters.Remove(pactMeter);
        if (heal > 0f && Ctx != null && Ctx.Combat != null && !Ctx.Combat.IsDead) Ctx.Combat.Heal(heal);
        if (announce) Popup(won ? "AHİT TAMAM" : "AHİT BOZULDU", won ? TempoUITheme.Crimson : TempoUITheme.TextDim);
    }

    private void Popup(string text, Color color)
    {
        if (Ctx == null || Ctx.Player == null || DamagePopupManager.Instance == null) return;
        DamagePopupManager.Instance.CreateText(Ctx.Player.transform.position + Vector3.up * 1.4f, text, color, 4.5f);
    }

    public override void OnRoomStarted()
    {
        if (!Driver) return;
        if (pact.State != PactState.None) EndPact(false); // oda degisti: zafer sayilmaz
        pactLimit.ResetRoom();
        seals.Clear(); // muhurler odaya bagli
        debt.Clear();
        field.Reset();
        debtTarget = null;
        armorLimiter.Reset();
    }
}

// ═══════════════════════════════ Iblis: Yan ═══════════════════════════════

/// <summary>I11 Acinin Hatirasi: gercek agir darbeden sonra ilk basarili saldirinin can calmasi artar (feda tetiklemez).</summary>
public sealed class EdgePainMemoryPerk : PerkBehaviour
{
    private float readyAt;
    private bool armed;
    private long landedRoot;

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary || Ctx == null) return;
        float now = fact.time;
        switch (fact.kind)
        {
            case CombatFactKind.HeavyDamageTaken:
                if (fact.quality == ThreatQuality.None || now < readyAt) return;
                armed = true;
                landedRoot = 0;
                readyAt = now + PerkRegistry.I11Cooldown;
                PerkHooks.Stats.AddTimed(PerkStat.LifeStealMult, PerkRegistry.I11LifeSteal, now + PerkRegistry.I11Seconds, PerkId);
                break;
            case CombatFactKind.HitLanded:
                if (armed && landedRoot == 0 && Ctx.Combat != null && fact.rootId == Ctx.Combat.CurrentAttackRoot && fact.magnitude > 0f)
                    landedRoot = fact.rootId;
                break;
            case CombatFactKind.AttackStarted:
                if (armed && landedRoot != 0 && fact.rootId != landedRoot) End(now); // ilk saldiri bitti
                break;
        }
    }

    private void End(float now)
    {
        armed = false;
        landedRoot = 0;
        PerkHooks.Stats.AddTimed(PerkStat.LifeStealMult, 1f, now, PerkId); // sureli katki hemen duser
    }

    public override void OnRoomStarted() { armed = false; landedRoot = 0; readyAt = 0f; }
}

/// <summary>I12 Son Damla: fazla iyilesmenin bir kismi kisa sure saklanir, sonraki eksik cana gelen iyilestirmeye eklenir.</summary>
public sealed class EdgeLastDropPerk : PerkBehaviour
{
    private readonly OverhealReservoir res = new OverhealReservoir
    {
        share = PerkRegistry.I12Share, cap = PerkRegistry.I12Cap, lifetime = PerkRegistry.I12Seconds
    };

    public override void ModifyHeal(ref float amount, float missing)
    {
        if (Ctx != null) amount = res.Apply(amount, missing, Ctx.Now);
    }

    public override void OnRoomStarted() { res.Reset(); }
}

/// <summary>I13 Kan Kokusu: kritik canli yakin dusmanlar kisa araliklarla kizil parlar (konumu okunur; oynanis etkisi yok).</summary>
public sealed class EdgeBloodScentPerk : PerkBehaviour
{
    private readonly RepeatLimiter limiter = new RepeatLimiter();
    private float nextScan;

    public override void Tick(float now, float dt)
    {
        if (now < nextScan || Ctx == null || Ctx.Player == null) return;
        nextScan = now + 0.25f;
        Vector2 p = Ctx.Player.transform.position;
        float r2 = PerkRegistry.I13Radius * PerkRegistry.I13Radius;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e.IsDying || e.HealthPercent > PerkRegistry.I13Health01) continue;
            if (((Vector2)e.transform.position - p).sqrMagnitude > r2) continue;
            if (limiter.TryInterval(ThreatBridge.EntityId(e), PerkRegistry.I13Interval, now))
                EdgeFx.Mark(e, new Color(0.85f, 0.05f, 0.1f), PerkRegistry.I13PulseSeconds);
        }
    }

    public override void OnRoomStarted() { limiter.Reset(); }
}

/// <summary>
/// I19 Artik Oz: elit/mini boss olunce kisa omurlu oz kalir; uzerinden gecmek iyilestirir. Boss: denge kirma birakir
/// (savas basina en cok iki).
/// </summary>
public sealed class EdgeResidualEssencePerk : PerkBehaviour
{
    private struct Essence { public Vector2 pos; public float until; public float heal; public float nextMark; }
    private readonly List<Essence> essences = new List<Essence>();
    private int bossDrops;

    public override void OnFact(CombatFact fact)
    {
        if (!EdgeFx.Real(fact)) return;
        EnemyBase e = fact.subject as EnemyBase;
        if (e == null) return;
        if (fact.kind == CombatFactKind.Kill && (fact.quality == ThreatQuality.Elite || fact.quality == ThreatQuality.MiniBoss))
            Drop(e.transform.position, PerkRegistry.I19Heal, fact.time);
        else if (fact.kind == CombatFactKind.BalanceBroken && fact.quality == ThreatQuality.Boss && bossDrops < PerkRegistry.I19BossMax)
        {
            bossDrops++;
            Drop(e.transform.position, PerkRegistry.I19BossHeal, fact.time);
        }
    }

    private void Drop(Vector2 at, float heal, float now)
    {
        if (essences.Count >= 4) essences.RemoveAt(0);
        essences.Add(new Essence { pos = at, until = now + PerkRegistry.I19Seconds, heal = heal, nextMark = now });
    }

    public override void Tick(float now, float dt)
    {
        if (essences.Count == 0 || Ctx == null || Ctx.Player == null || Ctx.Combat == null) return;
        Vector2 p = Ctx.Player.transform.position;
        float r2 = PerkRegistry.I19Pickup * PerkRegistry.I19Pickup;
        for (int i = essences.Count - 1; i >= 0; i--)
        {
            Essence es = essences[i];
            if (now >= es.until) { essences.RemoveAt(i); continue; }
            if ((es.pos - p).sqrMagnitude <= r2)
            {
                Ctx.Combat.Heal(es.heal);
                essences.RemoveAt(i);
                continue;
            }
            if (now >= es.nextMark && DamagePopupManager.Instance != null)
            {
                es.nextMark = now + 0.8f;
                essences[i] = es;
                DamagePopupManager.Instance.CreateText(new Vector3(es.pos.x, es.pos.y + 0.4f, 0f), "◆", new Color(0.85f, 0.1f, 0.2f), 4f);
            }
        }
    }

    public override void OnRoomStarted() { essences.Clear(); bossDrops = 0; }
    protected override void OnDisable() { essences.Clear(); }
}

/// <summary>I20 Avin Hafizasi: odada ayni turden ikinci (ve sonraki) dusmanin ilk saldiri uyarisi belirginlesir.</summary>
public sealed class EdgePreyMemoryPerk : PerkBehaviour
{
    private readonly HashSet<string> seenTypes = new HashSet<string>();
    private readonly HashSet<int> attacked = new HashSet<int>();

    public override void OnEnemyThreatIssued(EnemyBase enemy, int threatId, bool heavy)
    {
        if (enemy == null || Ctx == null) return;
        int id = ThreatBridge.EntityId(enemy);
        if (!attacked.Add(id)) return; // yalniz bu dusmanin ilk saldirisi
        string type = enemy.EnemyData != null ? enemy.EnemyData.name : enemy.GetType().Name;
        if (!seenTypes.Add(type))
        {
            EdgeFx.Mark(enemy, TempoUITheme.VioletSoft, 0.45f);
            EdgeFx.Cue(Ctx.Player, 7, 0.12f, 0);
        }
    }

    public override void OnRoomStarted() { seenTypes.Clear(); attacked.Clear(); }
}

/// <summary>
/// I21 Zehirli Lokma: dis hareket kilidi (temizlenebilir olumsuz etki) dogal olarak bitince kucuk Tempo; Savunma Butcesinden
/// ve ikincil kapsamda. Oda basina en cok iki kez, ayni tehditten bir kez: kasitli tekrar farm olmaz.
/// </summary>
public sealed class EdgePoisonedMorselPerk : PerkBehaviour
{
    private readonly KeyedLimiter limiter = new KeyedLimiter { cooldown = 999f, perRoomMax = PerkRegistry.I21PerRoom };
    private bool tracking;
    private float lockStart;
    private int lockThreat;

    public override void ModifyControl(ref PerkControlInfo info)
    {
        if (info.kind != PerkControlKind.MovementLock || info.prevented || info.duration < PerkRegistry.I21MinLock || Ctx == null) return;
        tracking = true;
        lockStart = Ctx.Now;
        lockThreat = info.threatId;
    }

    public override void Tick(float now, float dt)
    {
        if (!tracking || Ctx == null) return;
        if (Ctx.LastControlEnd < lockStart) { tracking = false; return; } // onlendi
        if (now < Ctx.LastControlEnd + 0.05f) return;
        tracking = false;
        if (Ctx.Combat == null || Ctx.Combat.IsDead || TempoManager.Instance == null) return;
        long key = lockThreat != 0 ? lockThreat : -1 - (long)(lockStart * 10f);
        if (!limiter.TryUse(key, now)) return;
        PerkHooks.SecondaryScope++;
        try { TempoManager.Instance.AddDefenseTempo(PerkRegistry.I21Tempo); }
        finally { PerkHooks.SecondaryScope--; }
    }

    public override void OnRoomStarted() { limiter.ResetRoom(); tracking = false; }
}

/// <summary>I27 Boynuzlarin Sezgisi: ekran disindan baslayan agir saldirinin sesli uyarisi (dusman basina bekleme).</summary>
public sealed class EdgeHornSensePerk : PerkBehaviour
{
    private readonly RepeatLimiter limiter = new RepeatLimiter();

    public override void OnEnemyThreatIssued(EnemyBase enemy, int threatId, bool heavy)
    {
        if (!heavy || enemy == null || Ctx == null) return;
        Vector3 s = IsoView.GameplayToScreen(enemy.transform.position, 0.8f);
        bool offScreen = s.z < 0f || s.x < 0f || s.y < 0f || s.x > Screen.width || s.y > Screen.height;
        if (!offScreen) return;
        if (!limiter.TryInterval(ThreatBridge.EntityId(enemy), PerkRegistry.I27Cooldown, Ctx.Now)) return;
        EdgeFx.Cue(Ctx.Player, -10, 0.3f, 3);
    }

    public override void OnRoomStarted() { limiter.Reset(); }
}

/// <summary>I28 Kemik Yenilenmesi: agir kontrol etkisinden sonra ayni turden etkiye kisa direnc (tam bagisiklik yok; alt sinir PerkHooks'ta).</summary>
public sealed class EdgeBoneRegrowthPerk : PerkBehaviour
{
    private readonly float[] resistUntil = { float.NegativeInfinity, float.NegativeInfinity };
    private readonly float[] readyAt = { float.NegativeInfinity, float.NegativeInfinity };

    public override void ModifyControl(ref PerkControlInfo info)
    {
        if (Ctx == null || info.prevented) return;
        int k = info.kind == PerkControlKind.MovementLock ? 1 : 0;
        float now = Ctx.Now;
        if (now < resistUntil[k])
        {
            info.duration *= PerkRegistry.I28Mult;
            info.knockback *= PerkRegistry.I28Mult;
            return;
        }
        if ((info.heavy || info.duration >= PerkRegistry.I28MinControl) && now >= readyAt[k])
        {
            resistUntil[k] = now + PerkRegistry.I28Seconds;
            readyAt[k] = now + PerkRegistry.I28Cooldown;
        }
    }

    public override void OnRoomStarted()
    {
        resistUntil[0] = resistUntil[1] = float.NegativeInfinity;
        readyAt[0] = readyAt[1] = float.NegativeInfinity;
    }
}

/// <summary>
/// I29 Golgenin Hatirasi: Golge Atilmasi ile isabet edilen dusmanin SONRAKI (henuz taahhut edilmemis) saldirisinin hedef
/// izlemesi biraz erken biter. Uyari suresi ve suren saldiri degismez; dusman basina bekleme.
/// </summary>
public sealed class EdgeShadowMemoryPerk : PerkBehaviour
{
    private readonly Dictionary<EnemyBase, float> marked = new Dictionary<EnemyBase, float>();
    private readonly RepeatLimiter limiter = new RepeatLimiter();

    public override void OnFact(CombatFact fact)
    {
        if (fact.kind != CombatFactKind.ShadowLungeHit || !EdgeFx.Real(fact) || Ctx == null) return;
        EnemyBase e = fact.subject as EnemyBase;
        if (e == null || e.IsDying) return;
        bool boss = EdgeFx.IsBossLike(e);
        if (!limiter.TryInterval(ThreatBridge.EntityId(e), boss ? PerkRegistry.I29BossCooldown : PerkRegistry.I29Cooldown, fact.time)) return;
        if (marked.Count > 32) marked.Clear();
        marked[e] = boss ? PerkRegistry.I29BossCut : PerkRegistry.I29Cut;
    }

    public override float EnemyTrackingCut(EnemyBase enemy)
    {
        float cut;
        if (enemy == null || !marked.TryGetValue(enemy, out cut)) return 0f;
        marked.Remove(enemy); // bir sonraki hamle tuketir
        return cut;
    }

    public override void OnRoomStarted() { marked.Clear(); limiter.Reset(); }
    protected override void OnDisable() { marked.Clear(); }
}
