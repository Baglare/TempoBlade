using System;
using System.Collections.Generic;

// Combat V3 P8 — Boss V3 saf kurallari (tasarim 6.4, 4.1, 3.3, 3.4; plan P8). UnityEngine'siz: EnemyBoss ve
// EnemyDefenseController bunlari cagirir, konsol denemesi ayni kodu derler. Sayilar CombatCoreRules.boss ve
// CombatCoreRules.enemy.doubleBreak (yeni alanlar; asset'te yok, kod varsayilani gecerli).
// Ilke: boss'a ozel hile yok. Boss girdi okumaz; savunmasi ayni Saldiri Baskisi (AttackPressure: V3 P10 yuk + okuma), ayni
// "gosterilmeden kullanilmaz" kurali, ayni GuardReady sarti ve ayni hamleye ozgu Parry tepkisiyle calisir; cezalandirma
// yalniz oyuncu gorunur kilitteyken. Perfect Parry yalniz okumayla; duzensiz spam yukle blok/Parry/siyrilma alir.

/// <summary>Bossun gozlenebilir savunma durumu (tasarim 6.4).</summary>
public enum BossDefenseState
{
    /// <summary>Acik: hasar ve baski alir, aktif savunma yok (toparlanma, saldiri sonrasi aciklik, kirik gard, sersemleme).</summary>
    Open = 0,
    /// <summary>Savunmaya hazir: ritim okumasiyla blok / Parry / karsilik; gard durusu da burada.</summary>
    GuardReady = 1,
    /// <summary>Taahhutlu: kendi saldirisini yurutur, keyfi savunmaya gecmez; fiziksel direnc (super zirh, zincir verisi).</summary>
    Committed = 2,
    /// <summary>Denge kirildi (ya da cifte kirilma acikligi).</summary>
    Broken = 3,
}

public static class BossStateRules
{
    /// <summary>
    /// Durum makinesinden turetilir (zar yok). Hazirlik/taahhut kendi saldirisinda Committed; gardli saldiri olmayan durus
    /// (gard durusu) GuardReady; toparlanma, sendeleme, saldiri sonrasi aciklik ve kirik gard Open.
    /// </summary>
    /// <summary>
    /// midSequence: siradaki zincir adimi belli (adimlar arasi Gozlem): taahhutlu sayilir, keyfi savunmaya gecmez.
    /// </summary>
    public static BossDefenseState Derive(EnemyBrainState s, bool moveIsAttack, bool moveGuards, bool guardBroken,
        bool balanceBroken, float now, float openUntil, bool midSequence)
    {
        BossDefenseState d = Derive(s, moveIsAttack, moveGuards, guardBroken, balanceBroken, now, openUntil);
        if (d == BossDefenseState.GuardReady && midSequence && (s == EnemyBrainState.Observe || s == EnemyBrainState.Position))
            return BossDefenseState.Committed;
        return d;
    }

    public static BossDefenseState Derive(EnemyBrainState s, bool moveIsAttack, bool moveGuards, bool guardBroken,
        bool balanceBroken, float now, float openUntil)
    {
        if (balanceBroken || s == EnemyBrainState.Broken) return BossDefenseState.Broken;
        switch (s)
        {
            case EnemyBrainState.Dead:
            case EnemyBrainState.Recover:
            case EnemyBrainState.Staggered:
                return BossDefenseState.Open;
            case EnemyBrainState.Prepare:
            case EnemyBrainState.Commit:
                if (!moveIsAttack && moveGuards) return guardBroken ? BossDefenseState.Open : BossDefenseState.GuardReady;
                return BossDefenseState.Committed;
        }
        if (guardBroken || now < openUntil) return BossDefenseState.Open;
        return BossDefenseState.GuardReady;
    }

    /// <summary>
    /// Aktif savunma (okumayla blok/Parry/siyrilma, durus savunmasi) yalniz savunmaya hazir durumda; acik, kirik ve
    /// taahhutlu boss savunmaz.
    /// </summary>
    public static bool CanDefend(BossDefenseState s)
    {
        return s == BossDefenseState.GuardReady;
    }

    /// <summary>Saldiri sonrasi acik pencere: iska daha uzun acik birakir; faz carpani (Son Direnis daha buyuk firsat).</summary>
    public static float OpenWindow(bool whiffed, float phaseScale, BossRules r)
    {
        BossRules x = r ?? new BossRules();
        float b = whiffed ? x.openAfterWhiffSeconds : x.openAfterAttackSeconds;
        return Math.Max(0f, b) * Math.Max(0.1f, phaseScale <= 0f ? 1f : phaseScale);
    }
}

/// <summary>Boss savunma kimligi (tasarim 6.4 kimlikleri; Auto profil iceriginden turetilir).</summary>
public enum BossIdentity
{
    Auto = 0,
    /// <summary>Kilic ustasi (teknik): Parry / Perfect Parry, blok yok.</summary>
    Technical = 1,
    /// <summary>Disiplinli komutan: blok, Parry, Perfect; gard durusu.</summary>
    Disciplined = 2,
    /// <summary>Fiziksel hukumdar (Clash): yalniz blok; momentumla baski.</summary>
    Physical = 3,
    /// <summary>Vahsi (Iblis golgesi): gec Parry, Perfect yok; Kanli Kabul durusu.</summary>
    Feral = 4,
}

public static class BossIdentityRules
{
    /// <summary>
    /// Profil iceriginden kimlik: Insan golgesi teknik, Iblis golgesi vahsi, gard durusu olan disiplinli, digerleri fiziksel.
    /// mirrorForm: TempoBladeForm tam sayi degeri (1 Insan, 2 Iblis).
    /// </summary>
    public static BossIdentity Derive(BossIdentity authored, bool hasGuardStance, bool hasBloodStance, bool isMirror, int mirrorForm)
    {
        if (authored != BossIdentity.Auto) return authored;
        if (isMirror && mirrorForm == 1) return BossIdentity.Technical;
        if ((isMirror && mirrorForm == 2) || hasBloodStance) return BossIdentity.Feral;
        if (hasGuardStance) return BossIdentity.Disciplined;
        return BossIdentity.Physical;
    }

    /// <summary>
    /// Kimligin savunma profili. Insan golgesi siyrilir (eski rastgele, dokunulmaz Adim yerine gorunur siyrilma): esik
    /// profilin V3 alanindan (slipThreshold01 negatifse BossRules.mirrorSlipThreshold; alt sinir 0.2). V3 P10: siyrilma esigi
    /// baskiya (max(okuma, yuk)) bakar; teknik/disiplinli/vahsi kimliklerde Parry yukle de acilir (parryLoadThreshold).
    /// </summary>
    public static EnemyDefenseProfile Profile(BossIdentity id, BossRules r, bool humanMirror, float slipThreshold01)
    {
        BossRules x = r ?? new BossRules();
        EnemyDefenseProfile p;
        switch (id)
        {
            case BossIdentity.Technical: p = x.technical; break;
            case BossIdentity.Physical: p = x.physical; break;
            case BossIdentity.Feral: p = x.feral; break;
            default: p = x.disciplined; break;
        }
        if (humanMirror)
        {
            float t = slipThreshold01 < 0f ? x.mirrorSlipThreshold : slipThreshold01;
            p.slipThreshold = Math.Max(0.2f, t);
        }
        return p;
    }
}

/// <summary>Bir zincir adiminin gozlenen sonucu (tehdit defterinden; oyuncunun gorunur cevabi).</summary>
public enum BossStepOutcome
{
    None = 0,
    Hit = 1,
    /// <summary>Oyuncu Gard / Kanli Durus ile karsiladi.</summary>
    Guarded = 2,
    /// <summary>Normal Parry (ya da Kanli Kabul) ve zincir dayandi.</summary>
    Parried = 3,
    PerfectParried = 4,
    Dodged = 5,
    /// <summary>Kimseye degmedi (menzil disi, iska).</summary>
    Whiffed = 6,
    /// <summary>Clash'i boss kazandi (momentum boss lehine artti).</summary>
    ClashWon = 7,
    /// <summary>Clash'i boss kaybetti ya da dengeli bitti.</summary>
    ClashLost = 8,
}

public static class BossStepOutcomes
{
    /// <summary>Defter sonucu -> adim sonucu. momentumDelta: adim boyunca boss bakisindan momentum degisimi.</summary>
    public static BossStepOutcome From(bool hasRecord, ThreatOutcome o, float momentumDelta)
    {
        if (!hasRecord) return BossStepOutcome.Whiffed;
        switch (o)
        {
            case ThreatOutcome.Hit: return BossStepOutcome.Hit;
            case ThreatOutcome.Guarded: return BossStepOutcome.Guarded;
            case ThreatOutcome.Parried:
            case ThreatOutcome.BloodAccepted: return BossStepOutcome.Parried;
            case ThreatOutcome.PerfectParried: return BossStepOutcome.PerfectParried;
            case ThreatOutcome.Dodged:
            case ThreatOutcome.LastMomentDodged: return BossStepOutcome.Dodged;
            case ThreatOutcome.Clashed: return momentumDelta > 0.01f ? BossStepOutcome.ClashWon : BossStepOutcome.ClashLost;
            default: return BossStepOutcome.Whiffed; // Pending / Expired: vurmadi
        }
    }

    /// <summary>Oyuncu bu adimi aktif savunmayla karsiladi mi (Gard, Parry, Perfect, Dash, Clash).</summary>
    public static bool Defended(BossStepOutcome o)
    {
        return o == BossStepOutcome.Guarded || o == BossStepOutcome.Parried || o == BossStepOutcome.PerfectParried
            || o == BossStepOutcome.Dodged || o == BossStepOutcome.ClashWon || o == BossStepOutcome.ClashLost;
    }
}

/// <summary>Dal kosulu (gozlenebilir: mesafe, onceki adimin sonucu, momentum, oyuncunun gorunur kilidi).</summary>
public enum BossBranchWhen
{
    Always = 0,
    Hit = 1,
    Guarded = 2,
    Parried = 3,
    PerfectParried = 4,
    Dodged = 5,
    Whiffed = 6,
    ClashWon = 7,
    ClashLost = 8,
    /// <summary>Oyuncu herhangi bir aktif savunmayla karsiladi.</summary>
    Defended = 9,
    Far = 10,
    Near = 11,
    /// <summary>Boss Clash momentumunda onde (boss bakisi >= momentumLead).</summary>
    MomentumAhead = 12,
    MomentumBehind = 13,
    /// <summary>Oyuncu gorunur zorunlu kilitte (dusman Parry'si, kirik gard).</summary>
    PlayerLocked = 14,
}

/// <summary>
/// Dallanan zincir tablosunun bir satiri: iki kosul da tutarsa adim. Adim jetonu: "next" (zincirin olagan devami), "last"
/// (kisa bitiris), "heavy" (agir bitiris), "lunge" (mesafe kapatan adim), "delay" (ritmi kiran gecikmeli adim), "end".
/// </summary>
[Serializable]
public struct BossChainBranch
{
    public BossBranchWhen when;
    public BossBranchWhen and;
    public string step;

    public static BossChainBranch Of(BossBranchWhen when, string step, BossBranchWhen and = BossBranchWhen.Always)
    {
        return new BossChainBranch { when = when, and = and, step = step };
    }
}

/// <summary>Dal kararinin gozlenebilir girdisi (adimin taahhudu bittikten sonra, sonraki adimin karar aninda).</summary>
public struct BossStepContext
{
    public BossStepOutcome outcome;
    public float distance;
    /// <summary>Boss bakisindan Clash momentumu (+ = boss ustun).</summary>
    public float momentum;
    public bool playerLocked;
    /// <summary>Su ana dek oynanan adim sayisi (bas hamle dahil).</summary>
    public int stepsDone;
    /// <summary>Zincirin en cok adim sayisi (bas hamle dahil; cizelgeye bu uzunluk yazilir).</summary>
    public int maxSteps;
    /// <summary>Onceki adim bitiris miydi (son / agir son): zincir biter.</summary>
    public bool finisherPlayed;
}

/// <summary>
/// Dallanan boss zinciri (plan P8, tasarim 6.4 "dallanan zincirler gozlemlenen mesafe, onceki sonuc, momentum ve konuma gore
/// secilir, her adim taahhut sonrasi sabit"). Asistanin ozgun karari: boss GIRDIYI degil oyuncunun bir onceki adima verdigi
/// GORUNUR CEVABI okur ve zinciri bir konusma gibi surdurur: Gard'a sinen oyuncuya agir bitiris, ritmiyle Parry'leyene
/// ritmi kiran gecikmeli adim, Dash ile uzaklasana mesafe kapatan atilma, Clash'i kazaninca agir baski, kaybedince cekilme.
/// Her adim kendi hazirligini (adil uyari), tehdit kimligini ve taahhudunu alir; karar yalniz onceki adim bittiginde verilir.
/// Zincir en cok maxSteps adimdir (cizelgeye yazilan uzunluk); son yasal konumda devam jetonu bitirise doner.
/// </summary>
public static class BossChainRules
{
    public const string Next = "next", Last = "last", Heavy = "heavy", Lunge = "lunge", Delay = "delay", End = "end";

    private static readonly BossChainBranch[] defaultTable =
    {
        BossChainBranch.Of(BossBranchWhen.PerfectParried, Last),
        BossChainBranch.Of(BossBranchWhen.Guarded, Heavy),
        BossChainBranch.Of(BossBranchWhen.Parried, Delay),
        BossChainBranch.Of(BossBranchWhen.Dodged, Lunge, BossBranchWhen.Far),
        BossChainBranch.Of(BossBranchWhen.Whiffed, Lunge, BossBranchWhen.Far),
        BossChainBranch.Of(BossBranchWhen.ClashWon, Heavy),
        BossChainBranch.Of(BossBranchWhen.ClashLost, End),
        BossChainBranch.Of(BossBranchWhen.MomentumBehind, Last),
        BossChainBranch.Of(BossBranchWhen.Always, Next),
    };

    /// <summary>Kod varsayilani tablo (kombo ve zincir ailesi ayni dili konusur). Kopya doner.</summary>
    public static BossChainBranch[] DefaultTable()
    {
        return (BossChainBranch[])defaultTable.Clone();
    }

    public static bool Matches(BossBranchWhen w, BossStepContext c, BossRules r)
    {
        BossRules x = r ?? new BossRules();
        switch (w)
        {
            case BossBranchWhen.Always: return true;
            case BossBranchWhen.Hit: return c.outcome == BossStepOutcome.Hit;
            case BossBranchWhen.Guarded: return c.outcome == BossStepOutcome.Guarded;
            case BossBranchWhen.Parried: return c.outcome == BossStepOutcome.Parried;
            case BossBranchWhen.PerfectParried: return c.outcome == BossStepOutcome.PerfectParried;
            case BossBranchWhen.Dodged: return c.outcome == BossStepOutcome.Dodged;
            case BossBranchWhen.Whiffed: return c.outcome == BossStepOutcome.Whiffed;
            case BossBranchWhen.ClashWon: return c.outcome == BossStepOutcome.ClashWon;
            case BossBranchWhen.ClashLost: return c.outcome == BossStepOutcome.ClashLost;
            case BossBranchWhen.Defended: return BossStepOutcomes.Defended(c.outcome);
            case BossBranchWhen.Far: return c.distance >= x.farDistance;
            case BossBranchWhen.Near: return c.distance <= x.nearDistance;
            case BossBranchWhen.MomentumAhead: return c.momentum >= x.momentumLead;
            case BossBranchWhen.MomentumBehind: return c.momentum <= -x.momentumLead;
            case BossBranchWhen.PlayerLocked: return c.playerLocked;
            default: return false;
        }
    }

    /// <summary>
    /// Sonraki adimin jetonu (End = zincir biter). Tablo bos ya da null ise kod varsayilani. Bitiristen sonra ya da en cok
    /// adima ulasildiysa End; son yasal konumda "next"/"lunge"/"delay" bitirise ("finisher") doner.
    /// </summary>
    public static string NextToken(IList<BossChainBranch> table, BossStepContext c, BossRules r)
    {
        if (c.finisherPlayed || c.stepsDone >= Math.Max(1, c.maxSteps)) return End;
        IList<BossChainBranch> t = table != null && table.Count > 0 ? table : defaultTable;
        string token = Next;
        for (int i = 0; i < t.Count; i++)
        {
            BossChainBranch b = t[i];
            if (!Matches(b.when, c, r) || !Matches(b.and, c, r)) continue;
            token = string.IsNullOrEmpty(b.step) ? Next : b.step;
            break;
        }
        bool lastSlot = c.stepsDone >= c.maxSteps - 1;
        if (lastSlot && (token == Next || token == Lunge || token == Delay)) return "finisher";
        return token;
    }

    /// <summary>Jeton bitiris mi (sonraki karar End).</summary>
    public static bool IsFinisher(string token)
    {
        return token == Last || token == Heavy || token == "finisher";
    }

    /// <summary>
    /// Jeton -> hamle kimligi (kok + ek). Aile "combo": next combo_2, son ve agir son combo_last (kombo sonu hep agir);
    /// aile "chain": next chain_next, son chain_last, agir chain_last_heavy, bitiris heavyLast'a gore. lunge/delay ailenin
    /// kendi adimi. End ya da bilinmeyen jeton null.
    /// </summary>
    public static string StepId(string family, string token, bool heavyLast, string sfx)
    {
        if (string.IsNullOrEmpty(family) || string.IsNullOrEmpty(token) || token == End) return null;
        sfx = sfx ?? "";
        bool combo = family == "combo";
        switch (token)
        {
            case Next: return (combo ? "combo_2" : family + "_next") + sfx;
            case Last: return (combo ? "combo_last" : family + "_last") + sfx;
            case Heavy: return (combo ? "combo_last" : family + "_last_heavy") + sfx;
            case "finisher": return (combo ? "combo_last" : family + (heavyLast ? "_last_heavy" : "_last")) + sfx;
            case Lunge: return family + "_lunge" + sfx;
            case Delay: return family + "_delay" + sfx;
            default: return null;
        }
    }

    /// <summary>
    /// Dal adimi cizelgeye yazilmis olagan adimdan (nominal) daha zor mu? Daha kisa uyari, savusturulamazlik, kacinilamazlik,
    /// alan ya da normal Parry'ye dayanma (cizelgede kesilir sayilmisti) daha zordur: o adim cizelgeye yeniden sorulur
    /// (adalet). Bitiris erken gelirse ya da adim daha yavassa ek soru gerekmez.
    /// </summary>
    public static bool WorseThan(AttackDefinition actual, float actualWindup, AttackDefinition nominal, float nominalWindup)
    {
        if (actual == null) return false;
        if (nominal == null) return actual.IsAttack;
        if (actualWindup + 1e-4f < nominalWindup) return true;
        if (nominal.parryable && !actual.parryable) return true;
        if (nominal.dodgeable && !actual.dodgeable) return true;
        if (nominal.weight != ThreatWeight.Area && actual.weight == ThreatWeight.Area) return true;
        if (actual.chainSurvivesParry && !nominal.chainSurvivesParry) return true;
        return false;
    }
}

/// <summary>
/// Tekrarli kontrol siniri (tasarim 6.4 "tekrar kontrol sinirlanir; kirilma direnci normal can hasarina bagisiklik
/// degildir"): ard arda gelen sersemleme/kesinti sureleri kisalir (taban oran), yigin zamanla soner. Can hasarina dokunmaz.
/// </summary>
public sealed class ControlFatigue
{
    private float stacks;
    private float lastAt = float.NegativeInfinity;

    public float Stacks(float now, BossRules r)
    {
        BossRules x = r ?? new BossRules();
        if (float.IsNegativeInfinity(lastAt)) return 0f;
        float idle = now - lastAt - Math.Max(0f, x.fatigueDecayDelay);
        float v = idle > 0f ? stacks - idle * Math.Max(0f, x.fatigueDecayPerSecond) : stacks;
        return v < 0f ? 0f : v;
    }

    /// <summary>Su anki carpan (1 = tam sure).</summary>
    public float Factor(float now, BossRules r)
    {
        BossRules x = r ?? new BossRules();
        return Math.Max(Math.Max(0.05f, x.fatigueFloor), 1f - Math.Max(0f, x.fatiguePerStack) * Stacks(now, x));
    }

    /// <summary>Kontrol suresini olcekler ve yigini bir artirir.</summary>
    public float Apply(float seconds, float now, BossRules r)
    {
        if (seconds <= 0f) return 0f;
        float k = Factor(now, r);
        stacks = Stacks(now, r) + 1f;
        lastAt = now;
        return seconds * k;
    }

    public void Clear() { stacks = 0f; lastAt = float.NegativeInfinity; }
}

/// <summary>
/// Cifte kirilma (tasarim 3.4 "ikisinin birlikte kirilmasi buyuk aciklik", 6.4 "cifte kirilma buyuk aciklik ve ozel
/// bitiris potansiyeli"): gard ve denge ayni darbede ya da biri kirikken digeri kirilirsa.
/// </summary>
public static class DoubleBreak
{
    public static bool Detect(bool guardBrokeNow, bool balanceBrokeNow, bool guardBrokenBefore, bool balanceBrokenBefore)
    {
        if (guardBrokeNow && (balanceBrokeNow || balanceBrokenBefore)) return true;
        return balanceBrokeNow && guardBrokenBefore;
    }

    /// <summary>Sinif dizisinden deger (0 Normal, 1 Elit, 2 MiniBoss, 3 Boss).</summary>
    public static float ByClass(float[] values, int classIndex, float fallback)
    {
        if (values == null || values.Length == 0) return fallback;
        int i = classIndex < 0 ? 0 : (classIndex >= values.Length ? values.Length - 1 : classIndex);
        return values[i];
    }
}

/// <summary>Faz tetigi (tasarim 6.4 "can esigi zorunlu tek tetikleyici degil").</summary>
public enum BossPhaseTrigger
{
    /// <summary>Yalniz healthBelow (eski kural).</summary>
    HealthOnly = 0,
    /// <summary>Bu fazda en az value kez gard kirildi.</summary>
    GuardBreaks = 1,
    /// <summary>Bu fazda en az value kez cifte kirilma.</summary>
    DoubleBreaks = 2,
    /// <summary>Cagrilan destekcilerden en az value tanesi yenildi.</summary>
    SummonsDefeated = 3,
    /// <summary>Fazda value sn gecti.</summary>
    Elapsed = 4,
    /// <summary>
    /// Oyuncu bossa karsi okunur (tekduze) oynuyor: okunabilirlik value ustunde (gozlenen davranis, girdi degil). V3 P10:
    /// yalniz OKUMA kanali (yuk "dovuluyorum"dur, tekduzelik degil).
    /// </summary>
    PlayerReadable = 5,
}

/// <summary>Bir fazin saf verisi (BossPhaseEntry kopyasi).</summary>
public struct BossPhaseSpec
{
    public BossPhaseTrigger trigger;
    public float value;
    /// <summary>Ek can esigi (0..1; 0 = yok). Tetik ya da can esigi: hangisi once.</summary>
    public float healthBelow;
    public float cooldownMultiplier;
    public bool keepsDistance;
    /// <summary>Saldiri sonrasi acik pencerenin carpani (Son Direnis: daha riskli, daha buyuk karsilik firsati).</summary>
    public float openWindowScale;
}

/// <summary>Faz tetiklerinin gozlenebilir girdisi (faz basindan sayilir).</summary>
public struct BossPhaseSignals
{
    public float health01;
    public int guardBreaks;
    public int doubleBreaks;
    public int summonsDefeated;
    public float phaseElapsed;
    public float readability;
}

public static class BossPhaseRules
{
    /// <summary>Sonraki faz simdi baslamali mi (can esigi ya da faz tetigi).</summary>
    public static bool ShouldEnter(BossPhaseSpec next, BossPhaseSignals s)
    {
        if (HealthTriggered(next, s)) return true;
        switch (next.trigger)
        {
            case BossPhaseTrigger.GuardBreaks: return next.value > 0f && s.guardBreaks + 1e-4f >= next.value;
            case BossPhaseTrigger.DoubleBreaks: return next.value > 0f && s.doubleBreaks + 1e-4f >= next.value;
            case BossPhaseTrigger.SummonsDefeated: return next.value > 0f && s.summonsDefeated + 1e-4f >= next.value;
            case BossPhaseTrigger.Elapsed: return next.value > 0f && s.phaseElapsed + 1e-4f >= next.value;
            case BossPhaseTrigger.PlayerReadable: return next.value > 0f && s.readability + 1e-4f >= next.value;
            default: return false;
        }
    }

    /// <summary>Faz can esigiyle mi giriyor (can esige sabitlenir: guclu kombo fazi atlatmasin).</summary>
    public static bool HealthTriggered(BossPhaseSpec next, BossPhaseSignals s)
    {
        return next.healthBelow > 0f && s.health01 <= next.healthBelow + 1e-5f;
    }

    /// <summary>
    /// Eski iki fazli profilden faz listesi (altı asset degismeden): 1. faz tetiksiz; 2. faz can esiginde YA DA bu fazda
    /// guardBreaks kez gard kirilinca (Disiplin -> Hukumranlik; asistan varsayimi). 2. fazin bekleme carpani profilden.
    /// </summary>
    public static List<BossPhaseSpec> Legacy(float phase2HealthThreshold, float phase2CooldownMultiplier, bool phase2KeepsDistance,
        int guardBreaks)
    {
        List<BossPhaseSpec> l = new List<BossPhaseSpec>(2);
        l.Add(new BossPhaseSpec { trigger = BossPhaseTrigger.HealthOnly, cooldownMultiplier = 1f, openWindowScale = 1f });
        l.Add(new BossPhaseSpec
        {
            trigger = guardBreaks > 0 ? BossPhaseTrigger.GuardBreaks : BossPhaseTrigger.HealthOnly,
            value = Math.Max(0, guardBreaks),
            healthBelow = phase2HealthThreshold,
            cooldownMultiplier = phase2CooldownMultiplier > 0f ? phase2CooldownMultiplier : 1f,
            keepsDistance = phase2KeepsDistance,
            openWindowScale = 1f
        });
        return l;
    }
}

/// <summary>Boss cagirmasinin kapasite kurali (tasarim 6.2 "cagirma konumlari oda icinde gecerli ve kapasiteyle uyumlu").</summary>
public static class BossSummonRules
{
    /// <summary>Simdi en cok kac destekci cagrilabilir: boss basina ve oda basina canli sinir.</summary>
    public static int Allowed(int requested, int liveFromBoss, int perBossCap, int liveInRoom, int roomCap)
    {
        int a = Math.Min(Math.Max(0, requested), Math.Max(0, perBossCap - liveFromBoss));
        a = Math.Min(a, Math.Max(0, roomCap - liveInRoom));
        return Math.Max(0, a);
    }
}
