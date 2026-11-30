using System.Collections.Generic;
using UnityEngine;

// F6 Dash agaci davranislari: Hayalet Yan (D11-D13), Akinci (D14-D21; D15/D17 istatistik), Yarik Yan (D27, D29).

/// <summary>
/// D11 Sessiz Adim. GECICI TEKLI ALTERNATIF: oyunda algilama/gizlilik sistemi yok. Dusmanin 120 derecelik on konisi
/// DISINDAN (yan/arka) baslayan Dash o dusmanin sonraki karar anini kisa erteler. Taahhut edilmis hamleye dokunmaz;
/// dusman basina bekleme; boss'ta yari sure ve uzun bekleme.
/// </summary>
public sealed class SilentStepPerk : PerkBehaviour
{
    private readonly RepeatLimiter perEnemy = new RepeatLimiter();

    public override void OnDashStarted(Vector2 direction)
    {
        if (Ctx == null || Ctx.Player == null) return;
        float now = Ctx.Now;
        Vector2 p = Ctx.Player.transform.position;
        List<EnemyBase> list = GuardUtil.Gather(p, PerkRegistry.D11Radius);
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            Vector2 f = e.FacingDirection;
            Vector2 to = p - (Vector2)e.transform.position;
            if (OpeningGeometry.Dot(f.x, f.y, to.x, to.y) >= PerkRegistry.D11FrontDot) continue; // gorus konisinde
            bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
            if (!perEnemy.TryInterval(ThreatBridge.EntityId(e), boss ? PerkRegistry.D11BossCooldown : PerkRegistry.D11Cooldown, now)) continue;
            GuardUtil.Hesitate(e, boss ? PerkRegistry.D11BossHesitate : PerkRegistry.D11Hesitate);
        }
    }

    public override void OnRoomStarted() { perEnemy.Reset(); }
    protected override void OnDisable() { perEnemy.Reset(); }
}

/// <summary>
/// D12 Son Anda: kritik canda odanin ilk Dash'i daha uzun dokunulmazlik verir. Sureler toplanmaz: form dokunulmazligi
/// en buyugu tutar (GrantFormInvulnerability), yalniz taban + ek kadar.
/// </summary>
public sealed class LastMomentDashPerk : PerkBehaviour
{
    private bool used;

    public override void OnDashStarted(Vector2 direction)
    {
        if (used || Ctx == null || Ctx.Controller == null || Ctx.Combat == null) return;
        if (Ctx.Health01 > PerkRegistry.GuardCriticalHealth01) return;
        used = true;
        // V3 (P3): Dash'in kendi penceresini uzatir (baslangic evresi korunur, hareket sonunu asmaz).
        Ctx.Controller.GrantDashInvulnerability(CombatCore.Actions.Rules.dashInvulnerabilitySecondsV3 + PerkRegistry.D12ExtraInvulnerability);
        GuardUtil.Popup(Ctx.Player.transform.position, "SON ANDA", TempoUITheme.TextBright, 5f);
    }

    public override void OnRoomStarted() { used = false; }
}

/// <summary>
/// D13 Hafif Suret: Dash baslangicinda kisa sonen art iz (halka) birakir; yakindaki, henuz saldiriya baslamamis dusmanlarin
/// sonraki kararini kisa erteler. Taahhut edilmis saldiri degismez. Genel ve dusman basina bekleme; boss'ta yari sure.
/// </summary>
public sealed class LightAfterimagePerk : PerkBehaviour
{
    private readonly RepeatLimiter limiter = new RepeatLimiter();

    public override void OnDashStarted(Vector2 direction)
    {
        if (Ctx == null || Ctx.Player == null) return;
        float now = Ctx.Now;
        if (!limiter.TryInterval(0, PerkRegistry.D13Interval, now)) return;
        Vector2 origin = Ctx.Player.transform.position;
        GuardMarker.Flash(origin, TempoUITheme.WithAlpha(TempoUITheme.VioletSoft, 0.8f), PerkRegistry.D13GhostSeconds, 0.45f);
        List<EnemyBase> list = GuardUtil.Gather(origin, PerkRegistry.D13Radius);
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
            if (!limiter.TryInterval(ThreatBridge.EntityId(e), boss ? PerkRegistry.D13BossPerEnemy : PerkRegistry.D13PerEnemy, now)) continue;
            GuardUtil.Hesitate(e, boss ? PerkRegistry.D13BossHesitate : PerkRegistry.D13Hesitate);
        }
    }

    public override void OnRoomStarted() { limiter.Reset(); }
    protected override void OnDisable() { limiter.Reset(); }
}

/// <summary>
/// D14 Kor Nokta (+ D15 Cerrahi Darbe ve D17 Yirtici Gecis istatistikleri): Dash basinda oyuncu dusmanin onundeyse ve Dash
/// boyunca (o anki bakisa gore) arkasina gecerse dusmanda gorunur konumsal aciklik acilir. Acikligi kullanan ilk dogrudan
/// isabet tuketir: denge hasari OpeningBalanceDamageAdd kadar artar (D15) ve OpeningUsed olgusu (birincil, kok basina bir
/// kez; olgu ureticisiyle ayni etiket) yayimlanir. Tek Dash 1 + OpeningTargetsAdd dusman acabilir (D17); boss'ta coklu
/// gecis acikligi biraz uzatir. Dusman basina bekleme: ayni dusman surekli acik tutulamaz.
/// </summary>
public sealed class BlindSpotPerk : PerkBehaviour
{
    private readonly RearPassTracker tracker = new RearPassTracker { range = PerkRegistry.D14Range };
    private readonly Dictionary<long, int> pending = new Dictionary<long, int>();

    public override void OnDashStarted(Vector2 direction)
    {
        if (Ctx == null || Ctx.Player == null) return;
        int max = 1 + Mathf.RoundToInt(PerkStats.Get(PerkStat.OpeningTargetsAdd));
        tracker.Begin(max);
        Vector2 p = Ctx.Player.transform.position;
        List<EnemyBase> list = GuardUtil.Gather(p, tracker.startRange);
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            Vector2 f = e.FacingDirection;
            Vector2 to = p - (Vector2)e.transform.position;
            tracker.AddCandidate(ThreatBridge.EntityId(e), f.x, f.y, to.x, to.y, to.magnitude);
        }
    }

    public override void Tick(float now, float dt)
    {
        if (tracker.Active) Observe(now);
    }

    public override void OnDashEnded()
    {
        if (!tracker.Active || Ctx == null) return;
        Observe(Ctx.Now);
        tracker.End();
    }

    private void Observe(float now)
    {
        if (Ctx == null || Ctx.Player == null) return;
        Vector2 p = Ctx.Player.transform.position;
        IReadOnlyList<EnemyBase> list = EnemyBase.ActiveEnemies;
        if (list == null) return;
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (!GuardUtil.IsReal(e)) continue;
            int id = ThreatBridge.EntityId(e);
            if (!tracker.IsCandidate(id)) continue;
            Vector2 to = p - (Vector2)e.transform.position;
            if (!tracker.Observe(id, to.x, to.y, to.magnitude)) continue;
            bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
            float extra = boss && PerkStats.Get(PerkStat.OpeningTargetsAdd) > 0f ? PerkRegistry.D17BossExtraSeconds : 0f;
            if (!GuardOpenings.Book.TryOpen(id, OpeningSource.RearPass, now, extra)) continue;
            GuardMarker.Show(e, GuardOpenings.MarkerSlot, GuardOpenings.MarkerColor, GuardOpenings.Book.Remaining(id, now), 0.32f);
            GuardUtil.Popup(e.transform.position, "AÇIKLIK", TempoUITheme.Violet, 4.5f);
        }
    }

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (Ctx == null || info.enemy == null || !info.firstHitOnTarget) return;
        int id = ThreatBridge.EntityId(info.enemy);
        OpeningSource src;
        if (!GuardOpenings.Book.TryConsume(id, Ctx.Now, out src)) return;
        info.stabilityMult *= 1f + PerkStats.Get(PerkStat.OpeningBalanceDamageAdd);
        if (pending.Count > 32) pending.Clear();
        pending[info.rootId] = id;
        GuardMarker.Hide(info.enemy, GuardOpenings.MarkerSlot);
    }

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary || fact.kind != CombatFactKind.HitLanded || fact.quality == ThreatQuality.None || fact.magnitude <= 0f) return;
        int id;
        if (!pending.TryGetValue(fact.rootId, out id) || id != fact.enemyId) return;
        pending.Remove(fact.rootId);
        GuardOpenings.NoteSource(fact.rootId, OpeningSource.RearPass);
        // Olgu ureticisi (SkillFactProducers) ayni isabeti konumsal aciklik sayabilir: ayni etiketle tek olgu.
        if (CombatCore.Facts.TryConsume(fact.rootId, "opening"))
            CombatCore.Publish(CombatFactKind.OpeningUsed, fact.rootId, fact.magnitude, 0, fact.enemyId, fact.quality, fact.subject);
    }

    public override void OnRoomStarted() { Clear(); }
    protected override void OnDisable() { Clear(); }

    private void Clear()
    {
        tracker.End();
        pending.Clear();
        GuardOpenings.Reset();
    }
}

/// <summary>
/// D16 Kesintisiz Takip: aciklik kullanan isabetle (ya da hemen ardindan) dusman oldurmek Dash beklemesinin bir kismini
/// iade eder (CooldownLedger: %30 alt sinir, bekleme basina 2 iade). Pencere basina tavan. Boss: aciklikla dengesini kirmak
/// bir iade (boss basina uzun bekleme). Ikincil (alan) oldurmeler sayilmaz.
/// </summary>
public sealed class RelentlessPursuitPerk : PerkBehaviour
{
    private readonly Dictionary<int, float> openedAt = new Dictionary<int, float>();
    private readonly HashSet<long> openingRoots = new HashSet<long>();
    private readonly List<float> grants = new List<float>();
    private readonly RepeatLimiter bossLimiter = new RepeatLimiter();

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary || fact.quality == ThreatQuality.None || Ctx == null) return;
        float now = fact.time;
        switch (fact.kind)
        {
            case CombatFactKind.OpeningUsed:
                if (openedAt.Count > 32) openedAt.Clear();
                if (openingRoots.Count > 64) openingRoots.Clear();
                openedAt[fact.enemyId] = now;
                openingRoots.Add(fact.rootId);
                break;
            case CombatFactKind.Kill:
            {
                float t;
                bool viaOpening = openingRoots.Contains(fact.rootId)
                    || (openedAt.TryGetValue(fact.enemyId, out t) && now - t <= PerkRegistry.D16KillWindow);
                if (!viaOpening) return;
                openedAt.Remove(fact.enemyId);
                if (!TryWindow(now)) return;
                PerkHooks.RequestCooldownRefund(ActionKind.Dash, PerkRegistry.D16Refund);
                break;
            }
            case CombatFactKind.BalanceBroken:
                if (!GuardMath.IsBossClass(fact.quality) || !openingRoots.Contains(fact.rootId)) return;
                if (!bossLimiter.TryInterval(fact.enemyId, PerkRegistry.D16BossInterval, now)) return;
                PerkHooks.RequestCooldownRefund(ActionKind.Dash, PerkRegistry.D16Refund);
                break;
        }
    }

    private bool TryWindow(float now)
    {
        for (int i = grants.Count - 1; i >= 0; i--) if (now - grants[i] > PerkRegistry.D16Window) grants.RemoveAt(i);
        if (grants.Count >= PerkRegistry.D16MaxPerWindow) return false;
        grants.Add(now);
        return true;
    }

    public override void OnRoomStarted() { Clear(); }
    protected override void OnDisable() { Clear(); }

    private void Clear()
    {
        openedAt.Clear();
        openingRoots.Clear();
        grants.Clear();
        bossLimiter.Reset();
    }
}

/// <summary>
/// D18 Olum Koreografisi (Ustalik): FARKLI dusmanlardaki aciklik kullanimlari sinirli ucretsiz Dash zinciri kurar: her hak
/// Dash beklemesini alt sinira kadar yeniler (CooldownLedger; tam sifirlama ve sinirsiz iade yok). Zincir en cok 3 hak,
/// sonra kilit. Tekli boss: ayni bossta farkli gercek aciklik turleri (arka gecis, gard kirma, Parry/carpisma acikligi)
/// sayilir; boss icin pencere basina sert tavan.
/// </summary>
public sealed class DeathChoreographyPerk : PerkBehaviour
{
    private readonly OpeningChain chain = new OpeningChain
    {
        maxPerChain = PerkRegistry.D18MaxPerChain, window = PerkRegistry.D18ChainWindow, bossWindow = PerkRegistry.D18BossChainWindow,
        lockout = PerkRegistry.D18Lockout, bossMaxPerWindow = PerkRegistry.D18BossMax, bossGrantWindow = PerkRegistry.D18BossWindow,
    };

    public override void OnFact(CombatFact fact)
    {
        if (!fact.IsPrimary || fact.quality == ThreatQuality.None || Ctx == null) return;
        bool boss = GuardMath.IsBossClass(fact.quality);
        OpeningSource src;
        if (fact.kind == CombatFactKind.OpeningUsed) src = GuardOpenings.SourceOf(fact.rootId);
        else if (fact.kind == CombatFactKind.GuardBroken && boss) src = OpeningSource.GuardBreak; // tekli boss alternatifi
        else return;
        if (!chain.TryGrant(fact.enemyId, src, boss, fact.time)) return;
        PerkHooks.RequestCooldownRefund(ActionKind.Dash, 1f);
        if (Ctx.Player != null)
            GuardUtil.Popup(Ctx.Player.transform.position, "KOREOGRAFİ x" + Mathf.Max(1, chain.Count), TempoUITheme.Violet, 5f);
    }

    public override void OnRoomStarted() { chain.Reset(); }
    protected override void OnDisable() { chain.Reset(); }
}

/// <summary>
/// D19 Acilis Hamlesi: odadaki ilk anlamli saldirgan Dash (Dash gercek bir dusmanin yakininda biter ve kisa surede gercek
/// dogrudan isabet gelir) saldiri Tempo'su verir (ikincil kapsam; Savunma Butcesi disi). Oda basina bir kez; bos Dash hak
/// harcamaz.
/// </summary>
public sealed class OpeningMovePerk : PerkBehaviour
{
    private readonly RoomOnceWindow window = new RoomOnceWindow { window = PerkRegistry.D19HitWindow };

    public override void OnDashEnded()
    {
        if (Ctx == null || Ctx.Player == null || window.Spent) return;
        if (GuardUtil.Gather(Ctx.Player.transform.position, PerkRegistry.D19Range).Count > 0) window.Arm(Ctx.Now);
    }

    public override void OnFact(CombatFact fact)
    {
        if (!GuardUtil.IsPlayerRealHit(Ctx, fact)) return;
        if (!window.TryFire(fact.time)) return;
        Ctx.AddOffenseTempo(PerkRegistry.D19Tempo);
        if (Ctx.Player != null) GuardUtil.Popup(Ctx.Player.transform.position, "AÇILIŞ HAMLESİ", TempoUITheme.Violet, 5f);
    }

    public override void OnRoomStarted() { window.Reset(); }
}

/// <summary>
/// D20 Zayif Halka: Dash sirasinda/hemen sonrasinda baslayan ilk saldiri, nisan yonunde dusuk canli gercek bir dusman
/// varsa daha uzun erisir. Dash basina bir saldiri, aralikli; hazirlik/toparlanma degismez.
/// </summary>
public sealed class WeakLinkPerk : PerkBehaviour
{
    private bool token;
    private float readyAt = float.NegativeInfinity;

    public override void OnDashStarted(Vector2 direction) { token = true; }

    public override void ModifyAttack(ref PerkAttackInfo info)
    {
        if (!token || Ctx == null || Ctx.Player == null || Ctx.Combat == null) return;
        float now = Ctx.Now;
        if (!Ctx.Dashing && now - Ctx.LastDashEnd > PerkRegistry.D20Window) { token = false; return; }
        if (now < readyAt) return;
        token = false;
        Vector2 p = Ctx.Player.transform.position;
        Vector2 aim = GuardUtil.AimOf(Ctx);
        float reach = Ctx.Combat.GetEffectiveRange() + 1f + PerkRegistry.D20ReachAdd;
        List<EnemyBase> list = GuardUtil.Gather(p, reach);
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (e.HealthPercent > PerkRegistry.D20LowHealth01) continue;
            Vector2 to = (Vector2)e.transform.position - p;
            if (OpeningGeometry.Dot(aim.x, aim.y, to.x, to.y) < 0.5f) continue;
            info.reachAdd += PerkRegistry.D20ReachAdd;
            readyAt = now + PerkRegistry.D20Interval;
            return;
        }
    }

    public override void OnRoomStarted() { token = false; readyAt = float.NegativeInfinity; }
}

/// <summary>
/// D21 Yon Degisimi: Dash yonunun tersine (en az 135 derece) hemen yapilan saldirinin hazirligi kisalir. Silahin minimum
/// hazirligi ActionSpec.Scaled alt siniriyla korunur; atilma vurusunda etkisiz (PerkHooks). Dash basina bir, aralikli.
/// </summary>
public sealed class DirectionShiftPerk : PerkBehaviour
{
    private Vector2 dashDir;
    private bool token;
    private float readyAt = float.NegativeInfinity;

    public override void OnDashStarted(Vector2 direction)
    {
        dashDir = direction;
        token = direction.sqrMagnitude > 0.0001f;
    }

    public override void ModifyAttack(ref PerkAttackInfo info)
    {
        if (!token || Ctx == null) return;
        float now = Ctx.Now;
        if (!Ctx.Dashing && now - Ctx.LastDashEnd > PerkRegistry.D21Window) { token = false; return; }
        if (now < readyAt) return;
        Vector2 aim = GuardUtil.AimOf(Ctx);
        if (!GuardMath.IsReversal(dashDir.x, dashDir.y, aim.x, aim.y, PerkRegistry.D21MinDegrees)) return;
        token = false;
        readyAt = now + PerkRegistry.D21Interval;
        info.windupMult *= PerkRegistry.D21Windup;
    }

    public override void OnRoomStarted() { token = false; readyAt = float.NegativeInfinity; }
}

/// <summary>
/// D27 Dar Gecit: aktif savasta (yakinda gercek dusman) duvarla erken kesilen Dash beklemesinin bir kismini iade eder.
/// Duvar spam'i: uzun aralik + CooldownLedger siniri; savas disinda hic.
/// </summary>
public sealed class NarrowPassPerk : PerkBehaviour
{
    private float readyAt = float.NegativeInfinity;

    public override void OnDashBlocked(bool byEnemy, float progress01)
    {
        if (byEnemy || Ctx == null || Ctx.Player == null) return;
        float now = Ctx.Now;
        if (now < readyAt || !GuardMath.IsEarlyCut(progress01, PerkRegistry.D27MaxProgress01)) return;
        if (GuardUtil.Gather(Ctx.Player.transform.position, PerkRegistry.D27EnemyRadius).Count == 0) return;
        readyAt = now + PerkRegistry.D27Interval;
        PerkHooks.RequestCooldownRefund(ActionKind.Dash, PerkRegistry.D27Refund);
    }

    public override void OnRoomStarted() { readyAt = float.NegativeInfinity; }
}

/// <summary>
/// D29 Surtunme: Dash sirasinda dusmana cok yakin gecmek kisa hareket yavaslatmasi uygular (yalniz yurume hizi; saldiri
/// zamanlamasi degismez; ust uste binmez). Dusman basina bekleme; boss'ta zayif ve kisa.
/// </summary>
public sealed class FrictionPerk : PerkBehaviour
{
    private readonly RepeatLimiter perEnemy = new RepeatLimiter();

    public override void Tick(float now, float dt)
    {
        if (Ctx == null || !Ctx.Dashing || Ctx.Player == null) return;
        List<EnemyBase> list = GuardUtil.Gather(Ctx.Player.transform.position, PerkRegistry.D29Radius);
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            bool boss = GuardMath.IsBossClass(ThreatBridge.QualityOf(e));
            if (!perEnemy.TryInterval(ThreatBridge.EntityId(e), boss ? PerkRegistry.D29BossPerEnemy : PerkRegistry.D29PerEnemy, now)) continue;
            float seconds = boss ? PerkRegistry.D29BossSeconds : PerkRegistry.D29Seconds;
            if (e.TryApplyMoveSlow(boss ? PerkRegistry.D29BossSlow : PerkRegistry.D29Slow, seconds))
                GuardMarker.Show(e, "friction", TempoUITheme.WithAlpha(TempoUITheme.TextDim, 0.8f), seconds, 0.22f, 0.2f);
        }
    }

    public override void OnRoomStarted() { perEnemy.Reset(); }
    protected override void OnDisable() { perEnemy.Reset(); }
}
