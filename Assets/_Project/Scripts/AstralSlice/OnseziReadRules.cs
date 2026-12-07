using System;
using System.Collections.Generic;

/// <summary>
/// Onsezi okumalarinin saf kimlik kurallari (kaynak kod incelemesi 2026-12-07, K01-K04). OnseziSystem durumu tutar;
/// "bu olgu / bu mermi / bu savurus gorulen saldiriya mi ait" karari buradadir (Unity'siz denenir).
///  - Yakin dovus: saldirinin kimligi uyarida verilen tehdit kimligidir (EnemyBase.CurrentThreatId).
///  - Menzilli: tek mermili hazirlik tehdit ACMAZ (mermi kimligini namludan cikarken alir); mermi cikana kadar atisin
///    kimligi "atici + planlanan atis ani"dir, cikinca merminin tehdit kimligi.
///  - Oyuncu savurusu: mekanik sonuc (Gedik, Merkez dalgasi, onceden saptirma) saldirinin kokuyle taahhutte uygulanir.
/// </summary>
public static class OnseziReadRules
{
    /// <summary>Iki planli atis ani bu kadar yakinsa ayni atistir (sn). Hazirlik suresi bunun cok ustundedir.</summary>
    public const float SameShotSeconds = 0.05f;

    /// <summary>
    /// Planlanan atis anindan sonra merminin cikmasi icin taninan pay (sn): kare takilmasi (Time.maximumDeltaTime) kadar.
    /// Yeni bir atis bu sure icinde cikamaz (once kendi hazirligini bitirmesi gerekir).
    /// </summary>
    public const float LaunchGraceSeconds = 0.35f;

    public static bool SameShot(float shotAtA, float shotAtB)
    {
        return Math.Abs(shotAtA - shotAtB) < SameShotSeconds;
    }

    /// <summary>
    /// Onceden saptirma isareti hala isaretlenen atisi mi bekliyor (K01). preparing: atici su an tek mermili hazirlikta;
    /// preparingShotAt: o hazirligin planlanan atis ani. Hazirlik planlanan andan once bittiyse atis iptal olmustur;
    /// baska bir atis hazirlaniyorsa isaret ona TASINMAZ.
    /// </summary>
    public static bool ShotMarkAlive(float markedShotAt, bool preparing, float preparingShotAt, float now)
    {
        if (preparing) return SameShot(markedShotAt, preparingShotAt);
        if (now < markedShotAt - SameShotSeconds) return false;
        return now <= markedShotAt + LaunchGraceSeconds;
    }

    /// <summary>Su an cikan mermi, planlanan ani shotAt olan atisin mermisi mi.</summary>
    public static bool LaunchIsShot(float shotAt, float now)
    {
        return now >= shotAt - SameShotSeconds && now <= shotAt + LaunchGraceSeconds;
    }

    /// <summary>
    /// Mermi savunmasi gorulen atisa mi ait (K02). boundToThreat: olgunun tehdidi gorulen atisin mermisine baglandi.
    /// shotHasBinding: aticinin son gorulen atisinin mermisi belli (baska bir mermi). Ikisi de degilse kimlik baglanamamistir
    /// (mermi Projectile.Launch disindan cikti): eski sahip + zaman eslesmesi, ama atis henuz cikmadiysa bu mermi o olamaz.
    /// </summary>
    public static bool ProjectileIsForeseenShot(bool boundToThreat, bool shotHasBinding, float shotAt, float now)
    {
        if (boundToThreat) return true;
        if (shotHasBinding) return false;
        return now >= shotAt - SameShotSeconds;
    }

    /// <summary>
    /// Yakin dovus savunma olgusu hayaleti gorulen saldiriya mi ait (K02). Kimliklerden biri yoksa (eski, kimliksiz yol)
    /// ya da gorulen kimlik dolduysa (sersemleme sonrasi tek yedek kimlik: EnemyBase.ThreatForAttack) eski sahip + zaman
    /// eslesmesi surer; ikisi de belliyse ayni tehdit olmalidir (zincirin ya da govde temasinin baska tehdidi sayilmaz).
    /// </summary>
    public static bool MeleeFactIsSeenAttack(int factThreatId, int seenThreatId, bool seenThreatLive)
    {
        if (factThreatId == 0 || seenThreatId == 0) return true;
        if (factThreatId == seenThreatId) return true;
        return !seenThreatLive;
    }

    /// <summary>
    /// Tehdit defterinde kaydi kalmayan kimlikleri kumeden atar (K03). Defter cozulmus kaydi keepResolvedSeconds sonra
    /// siler; o andan sonra o tehdit icin ne olgu ne odul gelebilir. Atilan sayiyi dondurur.
    /// </summary>
    public static int ForgetClosedThreats(HashSet<int> ids, ThreatLedger threats, List<int> scratch)
    {
        if (ids == null || ids.Count == 0 || threats == null || scratch == null) return 0;
        scratch.Clear();
        foreach (int id in ids)
            if (threats.Get(id) == null) scratch.Add(id);
        for (int i = 0; i < scratch.Count; i++) ids.Remove(scratch[i]);
        int n = scratch.Count;
        scratch.Clear();
        return n;
    }
}

/// <summary>
/// Oyuncu savurusunun Onsezi kapisi (K04). PlayerCombat.OnAttackStarted Hazirlik aninda gelir; saldiri taahhutten once
/// Dash/Parry ile iptal edilebilir. Kapi hazirlikta saldirinin koku ile kurulur; ayni kokte AttackStarted olgusu
/// (taahhut) gelince bir kez acilir, AttackCancelled gelince etkisiz kapanir (ComboPatternTracker ile ayni kalip).
/// </summary>
public struct OnseziSwingGate
{
    private long root;
    private bool armed;

    public bool Armed { get { return armed; } }

    /// <summary>Hazirlik: yeni savurus onceki taahhut edilmemis savurusun yerini alir (onceki hic uygulanmaz).</summary>
    public void Arm(long rootId)
    {
        root = rootId;
        armed = true;
    }

    /// <summary>Taahhut: kok eslesiyorsa true (bir kez). Koksuz ya da baska kokte false.</summary>
    public bool TryCommit(long rootId)
    {
        if (!armed || rootId == 0 || rootId != root) return false;
        armed = false;
        return true;
    }

    /// <summary>Iptal: kok eslesiyorsa kapi etkisiz kapanir (true).</summary>
    public bool Cancel(long rootId)
    {
        if (!armed || rootId == 0 || rootId != root) return false;
        armed = false;
        return true;
    }

    public void Clear()
    {
        root = 0;
        armed = false;
    }
}
