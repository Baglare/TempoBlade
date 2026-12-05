using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boss'larin (3A/3F) okudugu yoldas arayuzu. Boss kodu yoldasin davranisini bilmez; yalniz bu yuzu gorur.
/// Ornek: Heroine kahramanin yanindakini once dener (<c>CompanionRoster.Active</c>, <c>Targetable</c>, <c>Position</c>);
/// Demon King Lilith'e emir verir (<c>Hold(2f)</c>); boss yoldasa yonelen saldiriyi kendisi kurarsa <c>ReceiveEnemyHit</c> ile
/// teslim eder (yoldasa yonelen saldiri okunur bir isaret tasimalidir: iliski-sistemi §5.2).
/// </summary>
public interface ICompanionTarget
{
    /// <summary>"elyra" | "lilith" | "ozan".</summary>
    string CompanionId { get; }
    /// <summary>Ayakta ve odada: hedef alinabilir. Dusen yoldas odadan cekilir (kaldirma yok).</summary>
    bool Targetable { get; }
    /// <summary>Oyun duzlemindeki konum (2D, XY).</summary>
    Vector2 Position { get; }
    float Health { get; }
    float MaxHealth { get; }
    float Health01 { get; }
    /// <summary>Yoldas seviyesi (1-5). Savas gucu iliskiden degil buradan gelir.</summary>
    int Level { get; }
    /// <summary>Yoldasa en son vuran dusman (yoksa null).</summary>
    EnemyBase LastStriker { get; }
    /// <summary>Yoldasin bu odada ayakta kaldigi sure (sn).</summary>
    float SecondsInRoom { get; }
    /// <summary>Yoldasin en son vurdugu dusman (yoksa null).</summary>
    EnemyBase LastTarget { get; }
    /// <summary>
    /// Dogrudan yoldasa yonelmis bir darbeyi teslim eder (boss kendi hamlesinde). directedAtCompanion: saldirinin hedefi
    /// yoldasti (koruma anini oyuncu Parry/Clash ile kazanabilir; kazanildiysa bu cagri yapilmamalidir). Dustuyse true.
    /// </summary>
    bool ReceiveEnemyHit(EnemyBase attacker, float damage, bool directedAtCompanion);
    /// <summary>Yoldas verilen sure saldirmaz, yerinde durur (Demon King'in Lilith'e emri).</summary>
    void Hold(float seconds);
}

/// <summary>Odadaki yoldaslar (en cok bir; arayuz birden coga hazir).</summary>
public static class CompanionRoster
{
    private static readonly List<ICompanionTarget> active = new List<ICompanionTarget>();

    /// <summary>Yoldas odaya girdi.</summary>
    public static event Action<ICompanionTarget> OnJoined;
    /// <summary>Yoldas dustu (olmez; odadan cekilir). bool: oyuncuya yonelen darbeyi ustlendi ("senin icin dustu").</summary>
    public static event Action<ICompanionTarget, bool> OnDowned;
    /// <summary>Yoldasin oyuncuyu korudugu (ya da oyuncunun yoldasi korudugu) an: (yoldas, saldiran, oyuncu mu korudu).</summary>
    public static event Action<ICompanionTarget, EnemyBase, bool> OnGuardMoment;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        active.Clear();
        OnJoined = null;
        OnDowned = null;
        OnGuardMoment = null;
    }

    public static IReadOnlyList<ICompanionTarget> All => active;
    /// <summary>Odadaki hedef alinabilir ilk yoldas (yoksa null).</summary>
    public static ICompanionTarget Active
    {
        get
        {
            foreach (ICompanionTarget c in active) if (c != null && c.Targetable) return c;
            return null;
        }
    }

    public static ICompanionTarget Find(string id)
    {
        foreach (ICompanionTarget c in active) if (c != null && c.CompanionId == id) return c;
        return null;
    }

    public static ICompanionTarget Nearest(Vector2 from, float maxDistance = float.MaxValue)
    {
        ICompanionTarget best = null;
        float bestD = maxDistance * maxDistance;
        foreach (ICompanionTarget c in active)
        {
            if (c == null || !c.Targetable) continue;
            float d = (c.Position - from).sqrMagnitude;
            if (d <= bestD) { bestD = d; best = c; }
        }
        return best;
    }

    internal static void Join(ICompanionTarget c)
    {
        if (c == null || active.Contains(c)) return;
        active.Add(c);
        OnJoined?.Invoke(c);
    }

    internal static void Leave(ICompanionTarget c) { active.Remove(c); }
    internal static void RaiseDowned(ICompanionTarget c, bool forPlayer) { OnDowned?.Invoke(c, forPlayer); }
    internal static void RaiseGuard(ICompanionTarget c, EnemyBase attacker, bool byPlayer) { OnGuardMoment?.Invoke(c, attacker, byPlayer); }
}
