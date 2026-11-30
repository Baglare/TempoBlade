using System;

// Combat V3 P6 — arketip kimliklerinin saf kurallari (tasarim 6.1, 6.3): Assassin gizlilik katmanlari, Berserker elit
// momentum ofkesi, profilsiz elit dogusun arketip varsayilani, atilma oncusunun mesafesi. UnityEngine'siz; konsol
// denemesi ayni kodu derler. Sayilar CombatCoreRules.enemy (StealthRules, RageRules).

/// <summary>Assassin gizlilik katmani (tasarim 6.1). Alfa StealthRules'tan.</summary>
public enum StealthTier
{
    /// <summary>Konumlanma: neredeyse gorunmez (golge + gozler).</summary>
    Hidden = 0,
    /// <summary>Az dusman / yalniz Assassin'ler kaldi: golge belirgin.</summary>
    Partial = 1,
    /// <summary>Hazirligin ilk kismi: kisa siluet (ses ipucuyla).</summary>
    Silhouette = 2,
    /// <summary>Atilma taahhudu ve atilma: tam gorunur.</summary>
    Visible = 3,
    /// <summary>Toparlanma, sersemleme, Parry/Clash sonrasi: acik (gizlilik bozuk).</summary>
    Exposed = 4,
}

/// <summary>Gizlilik katmaninin girdileri (hepsi gozlenebilir durum).</summary>
public struct StealthInput
{
    public EnemyBrainState state;
    /// <summary>Hazirligin ilerlemesi (0..1; hazirlikta degilse anlamsiz).</summary>
    public float prepareProgress01;
    /// <summary>Suren hamle saldiri mi (saldiri olmayan siyrilma/durus gizliligi bozmaz).</summary>
    public bool attackMove;
    public float now;
    /// <summary>Gizliligin bozuk kaldigi son an (toparlanma kuyrugu, Parry/Clash ifsasi, T3 cezalandirma penceresi).</summary>
    public float exposedUntil;
    public int activeEnemies;
    /// <summary>Odada yalniz gizlenen dusmanlar kaldi.</summary>
    public bool onlyStealthersRemain;
    public bool dying;
}

/// <summary>
/// Assassin gizliliginin durum kurali (tasarim 6.1 regresyonu; eski davranis git 4b994bc EnemyAssassin ile karsilastirildi):
/// konumlanmada neredeyse gorunmez; hazirlikta kisa siluet, taahhut noktasindan sonra ve atilmada belirgin; toparlanmada
/// ve kesintide acik; az dusman ya da yalniz Assassin'ler kalinca kismi. Gorunmezlik kacinilmaz hasar degildir: her
/// saldiri hazirligi siluet + ses + uyariyla baslar.
/// Regresyonun nedeni (karar motoruna geciste): hazirligin tamami tam gorunur, toparlanmada yeniden gorunmez, kismi alfa
/// (0.3) 3D modelde 0 ile ayni ciziliyordu ve bicak atilmayla AYNI anda savrulup govde varmadan bitiyordu.
/// </summary>
public static class AssassinStealth
{
    public static StealthTier Tier(StealthInput i, StealthRules r)
    {
        StealthRules x = r ?? new StealthRules();
        if (i.dying) return StealthTier.Visible;
        switch (i.state)
        {
            case EnemyBrainState.Staggered:
            case EnemyBrainState.Broken:
                return StealthTier.Exposed;
            case EnemyBrainState.Prepare:
                if (i.attackMove) return i.prepareProgress01 + 1e-4f >= x.revealAt01 ? StealthTier.Visible : StealthTier.Silhouette;
                break;
            case EnemyBrainState.Commit:
                if (i.attackMove) return StealthTier.Visible;
                // Gorunur siyrilma / atilma (saldiri degil): siluet olarak gorulur, zar ile hasar yok sayma yok.
                return i.now < i.exposedUntil ? StealthTier.Exposed : StealthTier.Silhouette;
            case EnemyBrainState.Recover:
                if (i.attackMove) return StealthTier.Exposed;
                break;
        }
        if (i.now < i.exposedUntil) return StealthTier.Exposed;
        if (i.onlyStealthersRemain || (i.activeEnemies > 0 && i.activeEnemies <= x.fewEnemiesPartial)) return StealthTier.Partial;
        return StealthTier.Hidden;
    }

    public static float Alpha(StealthTier t, StealthRules r)
    {
        StealthRules x = r ?? new StealthRules();
        switch (t)
        {
            case StealthTier.Partial: return x.partialAlpha;
            case StealthTier.Silhouette: return x.silhouetteAlpha;
            case StealthTier.Visible:
            case StealthTier.Exposed: return x.visibleAlpha;
            default: return x.hiddenAlpha;
        }
    }

    /// <summary>Parry / Clash ifsasinin suresi: Perfect normalden kisa olmaz.</summary>
    public static float RevealSeconds(bool perfect, bool clash, StealthRules r)
    {
        StealthRules x = r ?? new StealthRules();
        if (clash) return Math.Max(0f, x.clashRevealSeconds);
        float n = Math.Max(0f, x.parryRevealSeconds);
        return perfect ? Math.Max(n, x.perfectParryRevealSeconds) : n;
    }

    /// <summary>Siluet katmanina giriste ses ipucu calinir mi (yalniz gizliden siluete/gorunure gecerken bir kez).</summary>
    public static bool CueOnEnter(StealthTier from, StealthTier to)
    {
        bool wasHidden = from == StealthTier.Hidden || from == StealthTier.Partial;
        return wasHidden && (to == StealthTier.Silhouette || to == StealthTier.Visible);
    }
}

/// <summary>
/// Berserker elit momentum ofkesi (tasarim 6.3, 6.1 "fiziksel momentum uzmani"): oyuncuya inen darbeler, normal Parry'ye
/// dayanan zincir ve zirhla alinan darbeler ofke biriktirir; kazanilan Clash momentumu da ofkeyi acar. Ofke etkinken ofke
/// zinciri (requiresRage) secilebilir; zincir baslayinca ofke harcanir. Perfect Parry, gard/denge kirilmasi ofkeyi sondurur.
/// Zar yok, girdi okumaz.
/// </summary>
public sealed class MomentumRage
{
    private float stacks;
    private float lastGain = float.NegativeInfinity;

    public float Value(float now, RageRules r)
    {
        RageRules x = r ?? new RageRules();
        if (float.IsNegativeInfinity(lastGain)) return 0f;
        float idle = now - lastGain - Math.Max(0f, x.decayDelay);
        float v = idle > 0f ? stacks - idle * Math.Max(0f, x.decayPerSecond) : stacks;
        return v < 0f ? 0f : v;
    }

    public void Gain(float amount, float now, RageRules r)
    {
        if (amount <= 0f) return;
        RageRules x = r ?? new RageRules();
        stacks = Math.Min(Math.Max(0f, x.maxStacks), Value(now, x) + amount);
        lastGain = now;
    }

    /// <summary>Ofke etkin mi: birikim esigi ya da dusman bakisindan Clash momentumu.</summary>
    public bool Active(float now, float enemyMomentum, RageRules r)
    {
        RageRules x = r ?? new RageRules();
        return Value(now, x) + 1e-4f >= x.threshold || enemyMomentum + 1e-4f >= x.momentum;
    }

    /// <summary>Ofke zinciri basladi: birikim harcanir.</summary>
    public void Spend() { stacks = 0f; }

    public void Clear() { stacks = 0f; lastGain = float.NegativeInfinity; }

    /// <summary>
    /// Oyuncunun Parry'sine ofke tepkisi: Perfect Parry (zincir surse de) ve gard/denge kirilmasi ofkeyi sondurur; yalniz
    /// NORMAL Parry'ye dayanan zincir ofke biriktirir; kesilen normal Parry notr. Donen deger: -1 sondu, 1 kazandi, 0 notr.
    /// </summary>
    public int OnParried(bool perfect, bool chainInterrupted, bool broke, float now, RageRules r)
    {
        if (broke || perfect) { Clear(); return -1; }
        if (chainInterrupted) return 0;
        RageRules x = r ?? new RageRules();
        Gain(x.gainChainSurvived, now, x);
        return 1;
    }
}

/// <summary>Profili olmayan elit dogusun arketip varsayilani (plan P6).</summary>
public static class EliteArchetypeDefaults
{
    /// <summary>
    /// Arketipin varsayilan elit mekanigi: EliteMechanicType tam sayi degeri (bu dosya saf kalsin; Elite_*_Default
    /// asset'leriyle ayni). 0 = mekanik yok: Berserker, Colossus ve boss kimliklerini koddaki elit repertuvarindan alir
    /// (EnemyMoveLibrary.ApplyElite).
    /// </summary>
    public static int MechanicId(EnemyArchetype a)
    {
        switch (a)
        {
            case EnemyArchetype.Caster: return 1;        // CasterBurstOrb
            case EnemyArchetype.Melee: return 2;         // MeleeRendCombo
            case EnemyArchetype.Dasher: return 3;        // DasherFalseExit
            case EnemyArchetype.Assassin: return 4;      // AssassinShadowEcho
            case EnemyArchetype.Trapper: return 5;       // TrapperTetherTrap
            case EnemyArchetype.Duelist: return 6;       // DuelistGuardDebt
            case EnemyArchetype.Deadeye: return 7;       // DeadeyeEchoLine
            case EnemyArchetype.Kamikaze: return 8;      // KamikazeUnstableCore
            case EnemyArchetype.Warden: return 9;        // WardenLivingDefenceWall
            case EnemyArchetype.Resonator: return 10;    // ResonatorCrescendo
            case EnemyArchetype.WardenLinker: return 11; // WardenLinkerMultipleLink
            default: return 0;
        }
    }

    /// <summary>
    /// Arketip varsayilani gerekir mi: girdinin profili yok ve elit olmasi istenmis (ForceElite / ChanceBased / duello).
    /// NormalOnly girdisi profilsiz kalir (her zaman normal; RoomSO tooltip sozlesmesi).
    /// </summary>
    public static bool WantsDefault(bool hasProfile, bool wantsElite) { return !hasProfile && wantsElite; }
}

/// <summary>Atilma oncusu olan saldirinin taahhut anindaki atilma mesafesi (yon sabit; hedefin icine gecmez).</summary>
public static class LeadLungeRules
{
    /// <summary>
    /// Taahhut aninda bir kez: en cok lungeDistance, govde hedefe reach x stopOfReach kalana dek. Hedef zaten yakinsa 0
    /// (yerinde vurur). Takip degildir: yon donmus nisandir, mesafe yalniz bu anda olculur.
    /// </summary>
    public static float Distance(float lungeDistance, float distanceToTarget, float reach, float stopOfReach)
    {
        float stop = Math.Max(0f, reach) * Math.Max(0f, stopOfReach);
        return Math.Min(Math.Max(0f, lungeDistance), Math.Max(0f, distanceToTarget - stop));
    }

    /// <summary>
    /// Taahhut -> toparlanma gecisinde bu hamlenin bicagi hala bekliyorsa (kare takilmasi Commit'i tek karede atladi) once
    /// savrulur: taahhut edilmis, uyarili darbe kaybolmaz. Kesilen (sendeleme/kirilma) hamlenin bicagi savrulmaz.
    /// </summary>
    public static bool StrikeBeforeRecover(bool leadStrikePendingForMove, bool interrupted)
    {
        return leadStrikePendingForMove && !interrupted;
    }
}

/// <summary>
/// Acikca isaretli savunma durusu (tasarim 3.3 "savunma yalniz Gozlem/Konumlanma'da ya da acikca isaretli hamlede, gorunur
/// durusla"): gardli saldiri olmayan durusun ETKIN evresinde on yaydan gelen hafif/normal vurus durusun savunmasiyla
/// karsilanir. Agir darbe, infaz ve ikincil hasar durusu deler (agir darbe cevaptir). Parry durusu OKUMA Perfect esigini
/// gecmisse Perfect Parry yapar (V3 P10: readability yalniz okuma kanalidir; yuk Perfect'e yukseltmez). Zar yok. Durus "onceden belli olur" (plan karari 1): yalniz durus GORUNDUKTEN en az
/// tellLeadSeconds sonra taahhut edilen saldiriyi karsilar; durus gorunmeden once (ya da tepki payi icinde) taahhut edilen,
/// oyuncunun artik iptal edemedigi saldiri durusla karsilanmaz.
/// </summary>
public static class EnemyStanceRules
{
    /// <summary>Saldiri durus gorundukten en az tellLeadSeconds sonra mi taahhut edildi (oyuncu durusu gorup vazgecebilirdi)?</summary>
    public static bool ShownBeforeCommit(float stanceShownAt, float strikeCommittedAt, float tellLeadSeconds)
    {
        if (float.IsNegativeInfinity(stanceShownAt)) return false;
        return strikeCommittedAt - stanceShownAt + 1e-4f >= Math.Max(0f, tellLeadSeconds);
    }

    /// <summary>Gorunurluk kuraliyla: durus gorunmeden once taahhut edilen saldiri karsilanmaz.</summary>
    public static EnemyDefenseKind Resolve(AttackDefinition m, EnemyBrainState state, bool fromFront, bool heavy, bool finisher,
        bool secondary, bool canBlock, bool canParry, float readability, EnemyDefenseProfile p,
        float stanceShownAt, float strikeCommittedAt, float tellLeadSeconds)
    {
        if (!ShownBeforeCommit(stanceShownAt, strikeCommittedAt, tellLeadSeconds)) return EnemyDefenseKind.None;
        return Resolve(m, state, fromFront, heavy, finisher, secondary, canBlock, canParry, readability, p);
    }

    /// <summary>Durusun kendi kurali (gorunurluk zamani disinda; cagiran zamanlamayi yukaridaki asiriyukle denetler).</summary>
    public static EnemyDefenseKind Resolve(AttackDefinition m, EnemyBrainState state, bool fromFront, bool heavy, bool finisher,
        bool secondary, bool canBlock, bool canParry, float readability, EnemyDefenseProfile p)
    {
        if (m == null || m.IsAttack || m.stanceDefense == 0 || !m.guardDuringWindup) return EnemyDefenseKind.None;
        if (state != EnemyBrainState.Commit) return EnemyDefenseKind.None;
        if (heavy || finisher || secondary || !fromFront) return EnemyDefenseKind.None;
        EnemyDefenseKind k = (EnemyDefenseKind)m.stanceDefense;
        switch (k)
        {
            case EnemyDefenseKind.Block:
                return canBlock ? EnemyDefenseKind.Block : EnemyDefenseKind.None;
            case EnemyDefenseKind.Parry:
            case EnemyDefenseKind.PerfectParry:
            {
                if (!canParry) return EnemyDefenseKind.None;
                float perfect = Math.Max(p.perfectThreshold, p.parryThreshold);
                bool perfectRead = perfect <= 1f && readability + 1e-4f >= perfect;
                return k == EnemyDefenseKind.PerfectParry || perfectRead ? EnemyDefenseKind.PerfectParry : EnemyDefenseKind.Parry;
            }
            default:
                return EnemyDefenseKind.None;
        }
    }
}
