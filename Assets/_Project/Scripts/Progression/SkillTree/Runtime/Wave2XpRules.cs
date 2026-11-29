using System.Collections.Generic;

// Ikinci dalga XP kaynaklarinin saf kurallari (belge 4.2 / 4.3). Unity bagimsiz; SkillFactProducers ve PlayerCombat kullanir.

/// <summary>
/// Savunma sonrasi karsi saldiri penceresi (DodgeCounterHit, BloodCounterHit). Gercek bir savunma (kacinma ya da Kanli
/// Kabul) o saldirinin sahibi icin "window" sn'lik pencere acar; oyuncunun BASKA bir kokten (yeni saldiri) o dusmana ilk
/// gercek isabeti karsi saldiridir. Tehdit basina en cok bir kez (ayni tehdit yeniden pencere acamaz).
/// </summary>
public sealed class CounterWindowTracker
{
    public float window = 1.2f;

    private struct Window { public int threatId; public long root; public float until; }
    private readonly Dictionary<int, Window> open = new Dictionary<int, Window>();
    private readonly HashSet<int> usedThreats = new HashSet<int>();

    /// <summary>Savunma basarisi: dusman icin pencere acar. Tehdit daha once karsilik verdiyse acmaz.</summary>
    public void Open(int enemyId, int threatId, long defenseRoot, float now)
    {
        if (enemyId == 0 || threatId == 0 || usedThreats.Contains(threatId)) return;
        if (open.Count > 64) open.Clear();
        open[enemyId] = new Window { threatId = threatId, root = defenseRoot, until = now + window };
    }

    /// <summary>Oyuncunun gercek isabeti. Karsi saldiri sayildiysa tehdit kimligini, yoksa 0 dondurur.</summary>
    public int TryUse(int enemyId, long hitRoot, float now)
    {
        Window w;
        if (enemyId == 0 || !open.TryGetValue(enemyId, out w)) return 0;
        if (now > w.until) { open.Remove(enemyId); return 0; }
        if (hitRoot == 0 || hitRoot == w.root) return 0;
        open.Remove(enemyId);
        if (usedThreats.Count > 512) usedThreats.Clear();
        if (!usedThreats.Add(w.threatId)) return 0;
        return w.threatId;
    }

    public void Reset() { open.Clear(); usedThreats.Clear(); }
}

/// <summary>
/// "Hatali Dash ile tuzaga yakalanmak": Dash bittikten (ya da surerken) "window" sn icinde gelen ilk cevre tehlikesi
/// hasari. Dash basina bir kez; Dash olmadan gelen tuzak hasari ceza degildir (niyet bilinmez).
/// TrapArea patlamasi ~0.3 sn gecikme + 0.15 sn sonme sonrasi ilk zehir vurusunu verir; 1 sn pencere bunu kapsar.
/// </summary>
public sealed class HazardDashTracker
{
    public float window = 1.0f;
    private int consumedSerial;

    /// <summary>
    /// Tehlike hasari geldi. dashSerial: baslayan Dash sayaci (PerkContext.DashSerial, 0 = hic Dash yok), dashing: Dash
    /// suruyor, lastDashEnd: son Dash'in bittigi an. Ceza olgusu yayimlanmali mi (Dash basina bir kez).
    /// </summary>
    public bool OnHazardDamage(float now, float amount, int dashSerial, bool dashing, float lastDashEnd)
    {
        if (amount <= 0f || dashSerial == 0 || consumedSerial == dashSerial) return false;
        if (!dashing && now - lastDashEnd > window) return false;
        consumedSerial = dashSerial;
        return true;
    }

    private readonly HashSet<int> caughtTraps = new HashSet<int>();

    /// <summary>
    /// Tuzak temasi karari (inceleme 5, madde 13): Dash ile iliski oyuncunun O TUZAGA yakalandigi anda (patlama onu tuttu)
    /// bir kez belirlenir. Ayni tuzagin sonraki zehir vuruslari ve sonradan yapilan Dash'ler yeni ceza uretmez. trapId: tuzak
    /// orneginin kimligi (0 = bilinmiyor: ceza yok). Ceza olgusu yayimlanmali mi.
    /// </summary>
    public bool OnTrapCaught(int trapId, float now, float amount, int dashSerial, bool dashing, float lastDashEnd)
    {
        if (trapId == 0 || !caughtTraps.Add(trapId)) return false;
        if (caughtTraps.Count > 256) { caughtTraps.Clear(); caughtTraps.Add(trapId); }
        return OnHazardDamage(now, amount, dashSerial, dashing, lastDashEnd);
    }

    /// <summary>Oda gecisi: onceki odanin Dash'leri sayilmaz.</summary>
    public void Reset(int currentSerial) { consumedSerial = currentSerial; caughtTraps.Clear(); }
}

/// <summary>Iblis zinciri ve Insan ritmi icin kucuk saf kararlar.</summary>
public static class Wave2XpRules
{
    /// <summary>
    /// Gercek dusman darbesi Iblis sonsuz zincirini koparir mi: sonsuz kombo profili, zincir canli (tur birikmis ya da
    /// adim ilerlemis ve pencere/saldiri suruyor), darbe gercek bir tehditten ve Kanli Kabul tarafindan karsilanmadi.
    /// </summary>
    public static bool ChainBreaksOnHit(bool endlessCombo, int loops, int comboIndex, bool windowOrAttackLive,
        bool realThreat, bool bloodAccepted, float damage)
    {
        if (!endlessCombo || !realThreat || bloodAccepted || damage <= 0f) return false;
        if (!windowOrAttackLive) return false;
        return loops > 0 || comboIndex > 0;
    }

    /// <summary>Ritim kacirma cezasi: erken basilan saldiri gercek bir dusmana (kalite > None) ilk isabetini indirdi.</summary>
    public static bool RhythmMissCounts(bool earlyPress, bool realTarget, bool firstHitOfAttack)
    {
        return earlyPress && realTarget && firstHitOfAttack;
    }

    /// <summary>Alan saldirisindan kacinma: kacinilan tehdit alan agirlikli ve mermi degil.</summary>
    public static bool IsAreaDodge(ThreatWeight weight, bool isProjectile)
    {
        return weight == ThreatWeight.Area && !isProjectile;
    }
}
