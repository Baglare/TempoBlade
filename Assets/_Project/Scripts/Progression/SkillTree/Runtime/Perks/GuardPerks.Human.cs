using System.Collections.Generic;
using UnityEngine;

// F6 Insan agaci davranislari: Muhafiz Yan (H12, H13), Arindirici Yan (H19-H21), Azim (H25, H27-H29).
// Azim Irade rolleri (H22-H24, H26) GuardPerks.cs icindeki GuardWill kaynagi + WillRolePerk ile calisir.

/// <summary>
/// H12 Guvenli Adim. GECICI TEKLI ALTERNATIF: "tuzak odasi" yok; odadaki ilk cevre tehlikesi hasari (TrapArea gibi,
/// PerkHooks.HazardScope) ve onu izleyen kisa pencere (ayni tuzagin zehir vuruslari) azalir. Dogrudan saldiri ve mermi
/// hasari etkilenmez. Toplam azaltma EffectMath tavaniyla (%75).
/// </summary>
public sealed class SafeStepPerk : PerkBehaviour
{
    private bool used;
    private float until = float.NegativeInfinity;
    private readonly List<float> reductions = new List<float>(2);

    public override void ModifyIncomingDamage(ref PerkIncomingDamage info)
    {
        if (Ctx == null || PerkHooks.HazardScope <= 0 || info.threatId != 0 || info.amount <= 0f) return;
        float now = Ctx.Now;
        if (now > until)
        {
            if (used) return;
            used = true;
            until = now + PerkRegistry.H12WindowSeconds;
        }
        float statMult = PerkStats.Get(PerkStat.IncomingDamageMult);
        if (statMult <= 0f) return;
        reductions.Clear();
        reductions.Add(1f - statMult);
        reductions.Add(PerkRegistry.H12Reduction);
        float combined = EffectMath.CombineReductions(reductions);
        info.amount = info.amount / statMult * (1f - combined);
    }

    public override void OnRoomStarted() { used = false; until = float.NegativeInfinity; }
}

/// <summary>
/// H13 Merhamet. GECICI TEKLI ALTERNATIF (bolum 11.5: yoldassiz savasta sinirli koruma odulu): kritik canda gercek bir
/// agir/alan saldirisini basariyla karsilamak (kacinma, Parry, carpisma, Kanli Kabul) kucuk iyilesme verir. Oda basina bir;
/// boss odasinda aralikli iki. Ortak iyilesme butcesi; saldiri basina tek iyilesme (P12 ile ayni saldiriya ikinci yok).
/// </summary>
public sealed class MercyPerk : PerkBehaviour
{
    private int count;
    private float readyAt = float.NegativeInfinity;

    public override void OnFact(CombatFact fact)
    {
        if (Ctx == null) return;
        ThreatRecord r;
        if (!GuardWill.IsHeavyAnswer(fact, out r)) return;
        if (Ctx.Health01 > PerkRegistry.GuardCriticalHealth01) return;
        bool boss = GuardMath.IsBossClass(fact.quality);
        int max = boss ? PerkRegistry.H13BossMax : 1;
        if (count >= max || fact.time < readyAt) return;
        if (!GuardHeal.TryHeal(Ctx, fact.rootId, PerkRegistry.H13Heal01, "MERHAMET")) return;
        count++;
        readyAt = fact.time + PerkRegistry.H13BossInterval;
    }

    public override void OnRoomStarted() { count = 0; readyAt = float.NegativeInfinity; GuardHeal.ResetRoom(); }
}

/// <summary>
/// H19 Temiz Nefes. GECICI ALTERNATIF: oyuncu her odada yeniden dogdugu icin onceki odadan tasinan olumsuz etki zaten
/// yoktur; bunun yerine oda girisinde kisa sure olumsuz etkiler (dis hareket kilidi) yari surer.
/// </summary>
public sealed class CleanBreathPerk : PerkBehaviour
{
    public override void OnRoomStarted() { Apply(); }
    protected override void OnEnable() { Apply(); }

    private void Apply()
    {
        float now = CombatCore.Now;
        PerkHooks.Stats.AddTimed(PerkStat.DebuffDurationMult, PerkRegistry.H19DebuffMult, now + PerkRegistry.H19Seconds, PerkId);
    }
}

/// <summary>
/// H20 Hakikatin Gozu: baska dusmanlari su an guclendiren rakipler (Rezonator'un hizlandirmasi ya da Muhafiz Baglayici'nin
/// koruma bagi baska bir dusmanda etkinken) halkayla belirginlesir; onlara dogrudan isabet biraz daha fazla denge hasari verir.
/// Tekli boss alternatifi yok (bosslarin kendini guclendirme kanali bulunmuyor).
/// </summary>
public sealed class EyeOfTruthPerk : PerkBehaviour
{
    private readonly HashSet<EnemyBase> sources = new HashSet<EnemyBase>();
    private float nextPoll;

    public override void Tick(float now, float dt)
    {
        if (now < nextPoll) return;
        nextPoll = now + 0.25f;
        sources.Clear();
        IReadOnlyList<EnemyBase> list = EnemyBase.ActiveEnemies;
        if (list == null) return;
        bool rally = false, link = false;
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (e == null || e.IsDying) continue;
            EnemySupportBuffReceiver b = e.GetSupportBuffReceiver();
            if (b == null) continue;
            if (b.IsRallyActive && !(e is EnemyResonator)) rally = true;
            if (b.IsGuardianLinked && !(e is EnemyWardenLinker)) link = true;
        }
        if (!rally && !link) return;
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (!GuardUtil.IsReal(e)) continue;
            if ((rally && e is EnemyResonator) || (link && e is EnemyWardenLinker))
            {
                sources.Add(e);
                GuardMarker.Show(e, "truth", TempoUITheme.VioletSoft, 0.4f, 0.4f);
            }
        }
    }

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (info.enemy != null && sources.Contains(info.enemy)) info.stabilityMult *= PerkRegistry.H20Balance;
    }

    public override void OnRoomStarted() { sources.Clear(); }
    protected override void OnDisable() { sources.Clear(); }
}

/// <summary>
/// H21 Saf Kan: ayni turden olumsuz etki (gercek isabetin sendelemesi ya da dis hareket kilidi) kisa surede tekrarlanirsa
/// suresi kisalir (2. kez %35, sonrakiler %50). Kanca alt siniri gecerli.
/// </summary>
public sealed class PureBloodPerk : PerkBehaviour
{
    private readonly RepeatControlDampener dampener = new RepeatControlDampener
    {
        window = PerkRegistry.H21Window, secondFactor = PerkRegistry.H21Second, thirdFactor = PerkRegistry.H21Third,
    };

    public override void ModifyControl(ref PerkControlInfo info)
    {
        if (info.prevented || Ctx == null) return;
        if (info.kind == PerkControlKind.Stagger && info.threatId == 0) return; // kendi carpisma geri tepmesi sayilmaz
        info.duration *= dampener.Register((int)info.kind, Ctx.Now);
    }

    public override void OnRoomStarted() { dampener.Reset(); }
}

/// <summary>
/// H25 Boyun Egmez: gercek agir saldiriyi basariyla karsilayip kisa surede dogrudan isabetle karsilik vermek, o dusmanin
/// son uyguladigi kontrol turune (varsayilan sendeleme) gecici direnc verir (sure ve itme yariya). Can hasari etkilenmez;
/// tur basina bekleme.
/// </summary>
public sealed class UnbowedPerk : PerkBehaviour
{
    private readonly ControlResist resist = new ControlResist
    {
        duration = PerkRegistry.H25ResistSeconds, cooldown = PerkRegistry.H25ResistCooldown, factor = PerkRegistry.H25ResistFactor,
    };
    private readonly Dictionary<int, PerkControlKind> lastKindByEnemy = new Dictionary<int, PerkControlKind>();
    private float armedUntil = float.NegativeInfinity;
    private int armedEnemy;

    public override void OnFact(CombatFact fact)
    {
        if (Ctx == null) return;
        ThreatRecord r;
        if (GuardWill.IsHeavyAnswer(fact, out r))
        {
            armedUntil = fact.time + PerkRegistry.H25CounterWindow;
            armedEnemy = r.info.ownerId;
            return;
        }
        if (!GuardUtil.IsPlayerRealHit(Ctx, fact) || fact.time > armedUntil) return;
        armedUntil = float.NegativeInfinity;
        PerkControlKind kind;
        if (!lastKindByEnemy.TryGetValue(armedEnemy, out kind)) kind = PerkControlKind.Stagger;
        if (resist.TryGrant((int)kind, fact.time) && Ctx.Player != null)
            GuardUtil.Popup(Ctx.Player.transform.position, "BOYUN EĞMEZ", TempoUITheme.Hex(0xE8C26A), 5f);
    }

    public override void ModifyControl(ref PerkControlInfo info)
    {
        if (info.prevented || Ctx == null) return;
        float now = Ctx.Now;
        if (info.threatId != 0)
        {
            ThreatRecord r = CombatCore.Threats.Get(info.threatId);
            if (r != null)
            {
                if (lastKindByEnemy.Count > 32) lastKindByEnemy.Clear();
                lastKindByEnemy[r.info.ownerId] = info.kind;
            }
        }
        float f = resist.Factor((int)info.kind, now);
        info.duration *= f;
        info.knockback *= f;
    }

    public override void OnRoomStarted() { resist.Reset(); lastKindByEnemy.Clear(); armedUntil = float.NegativeInfinity; }
}

/// <summary>
/// H27 Ayaga Kalk: odadaki ilk agir sendeleme daha kisa surer ve bitiste kisa uyanis dokunulmazligi verir (toplanmaz: form
/// dokunulmazligi en buyugu tutar). Hafif sarsilmalar sayilmaz.
/// </summary>
public sealed class RiseUpPerk : PerkBehaviour
{
    private bool used;
    private float wakeAt = float.NegativeInfinity;

    public override void ModifyControl(ref PerkControlInfo info)
    {
        if (used || info.prevented || info.kind != PerkControlKind.Stagger || !info.heavy || Ctx == null) return;
        used = true;
        info.duration *= PerkRegistry.H27Recovery;
        wakeAt = Ctx.Now + info.duration;
    }

    public override void Tick(float now, float dt)
    {
        if (wakeAt == float.NegativeInfinity || now < wakeAt) return;
        wakeAt = float.NegativeInfinity;
        if (Ctx != null && Ctx.Controller != null && Ctx.Combat != null && !Ctx.Combat.IsDead)
            Ctx.Controller.GrantFormInvulnerability(PerkRegistry.H27WakeInvulnerability);
    }

    public override void OnRoomStarted() { used = false; wakeAt = float.NegativeInfinity; }
}

/// <summary>
/// H28 Son Umut: kritik canda elit (ya da mini boss) oldurmek kucuk iyilesme verir. Boss alternatifi: kritik canda bossun
/// dengesini kirmak daha kucuk iyilesme. Oda basina bir kez, ortak iyilesme butcesinden.
/// </summary>
public sealed class LastHopePerk : PerkBehaviour
{
    private bool used;

    public override void OnFact(CombatFact fact)
    {
        if (used || Ctx == null || !fact.IsPrimary) return;
        if (Ctx.Health01 > PerkRegistry.GuardCriticalHealth01) return;
        float heal;
        if (fact.kind == CombatFactKind.Kill && (fact.quality == ThreatQuality.Elite || fact.quality == ThreatQuality.MiniBoss))
            heal = PerkRegistry.H28EliteHeal01;
        else if (fact.kind == CombatFactKind.BalanceBroken && fact.quality == ThreatQuality.Boss)
            heal = PerkRegistry.H28BossHeal01;
        else return;
        if (GuardHeal.TryHeal(Ctx, fact.rootId, heal, "SON UMUT")) used = true;
    }

    public override void OnRoomStarted() { used = false; GuardHeal.ResetRoom(); }
}

/// <summary>
/// H29 Yikilmayan: gercek bir isabetin kontrol etkisinden (en az kisa sendeleme ya da hareket kilidi) kurtulduktan sonraki
/// ilk dogrudan isabet ilave denge hasari verir. Kurtulma basina bir isabet, aralikli; kendi carpisma geri tepmesi sayilmaz.
/// </summary>
public sealed class UnbreakablePerk : PerkBehaviour
{
    private bool pendingHard;
    private float controlEnd = float.NegativeInfinity;
    private bool armed;
    private float readyAt = float.NegativeInfinity;

    public override void ModifyControl(ref PerkControlInfo info)
    {
        if (info.prevented) return;
        pendingHard = info.threatId != 0 || info.kind == PerkControlKind.MovementLock;
    }

    public override void Tick(float now, float dt)
    {
        if (Ctx == null) return;
        float end = Ctx.LastControlEnd;
        if (end != controlEnd && end > now)
        {
            controlEnd = end;
            armed = pendingHard && end - now >= PerkRegistry.H29MinControl;
            pendingHard = false;
        }
    }

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (!armed || Ctx == null) return;
        float now = Ctx.Now;
        if (now < controlEnd) return; // hala kontrol altinda
        if (now > controlEnd + PerkRegistry.H29Window) { armed = false; return; }
        if (now < readyAt) return;
        armed = false;
        readyAt = now + PerkRegistry.H29Interval;
        info.stabilityMult *= PerkRegistry.H29Balance;
    }

    public override void OnRoomStarted() { armed = false; pendingHard = false; readyAt = float.NegativeInfinity; }
}
