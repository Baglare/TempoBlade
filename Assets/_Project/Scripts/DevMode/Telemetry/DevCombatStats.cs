#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// Savas olaylari, hasar kaynaklari ve oldurme sahipligi sayaclari (yalniz dinler; oynanisa yazmaz).
/// Kaynaklar: CombatCore olgulari (birincil / ikincil, IndirectKill), EnemyBase.OnAnyDamageResolved (EnemyDamageSource,
/// dusen can, olum) ve sahiplik icin oyunun tek kapisi KillOwnership.OwnerOf(payload).
/// </summary>
public static class DevCombatStats
{
    public sealed class Bucket
    {
        public int hits, kills;
        public double damage;
    }

    public static readonly Dictionary<CombatFactKind, int> Primary = new Dictionary<CombatFactKind, int>();
    public static readonly Dictionary<CombatFactKind, int> Secondary = new Dictionary<CombatFactKind, int>();
    public static readonly Dictionary<EnemyDamageSource, Bucket> BySource = new Dictionary<EnemyDamageSource, Bucket>();
    public static readonly Dictionary<DamageOwner, Bucket> ByOwner = new Dictionary<DamageOwner, Bucket>();
    public static int IndirectKillFacts { get; private set; }
    public static int KillFacts { get; private set; }
    public static int IgnoredHits { get; private set; }
    public static float Since { get; private set; }

    private static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        EnemyBase.OnAnyDamageResolved -= OnDamage;
        hooked = false;
        Clear();
    }

    public static void EnsureHooked()
    {
        if (hooked) return;
        hooked = true;
        CombatCore.AddFactListener(OnFact);
        EnemyBase.OnAnyDamageResolved -= OnDamage;
        EnemyBase.OnAnyDamageResolved += OnDamage;
        Since = Time.time;
    }

    public static void Clear()
    {
        Primary.Clear();
        Secondary.Clear();
        BySource.Clear();
        ByOwner.Clear();
        IndirectKillFacts = KillFacts = IgnoredHits = 0;
        Since = Time.time;
    }

    private static void OnFact(CombatFact f)
    {
        Dictionary<CombatFactKind, int> d = f.IsPrimary ? Primary : Secondary;
        d.TryGetValue(f.kind, out int n);
        d[f.kind] = n + 1;
        if (f.kind == CombatFactKind.IndirectKill) IndirectKillFacts++;
        if (f.kind == CombatFactKind.Kill) KillFacts++;
    }

    private static Bucket Get<T>(Dictionary<T, Bucket> d, T key)
    {
        if (!d.TryGetValue(key, out Bucket b)) d[key] = b = new Bucket();
        return b;
    }

    private static void OnDamage(EnemyBase enemy, EnemyDamageResult r)
    {
        if (r.ignored) { IgnoredHits++; return; }
        Bucket s = Get(BySource, r.payload.damageSource);
        s.hits++;
        s.damage += r.healthDamageDealt;
        if (r.killed) s.kills++;
        DamageOwner owner = KillOwnership.OwnerOf(r.payload);
        Bucket o = Get(ByOwner, owner);
        o.hits++;
        o.damage += r.healthDamageDealt;
        if (r.killed) o.kills++;
    }

    public static string OwnerLabel(DamageOwner o)
    {
        switch (o)
        {
            case DamageOwner.Player: return "Oyuncu";
            case DamageOwner.Companion: return "Yoldaş";
            case DamageOwner.PlayerEnvironment: return "Oyuncunun tetiklediği arena nesnesi";
            case DamageOwner.None: return "Sahipsiz";
            default: return o.ToString();
        }
    }

    public static string Dump()
    {
        var sb = new StringBuilder();
        sb.Append("## Birincil olgular\n");
        foreach (var kv in Primary) sb.Append(kv.Key).Append(": ").Append(kv.Value).Append('\n');
        sb.Append("## Ikincil olgular\n");
        foreach (var kv in Secondary) sb.Append(kv.Key).Append(": ").Append(kv.Value).Append('\n');
        sb.Append("## Hasar kaynagi (isabet / can / olum)\n");
        foreach (var kv in BySource)
            sb.Append(kv.Key).Append(": ").Append(kv.Value.hits).Append(" / ").Append(kv.Value.damage.ToString("0.#", CultureInfo.InvariantCulture)).Append(" / ").Append(kv.Value.kills).Append('\n');
        sb.Append("## Sahiplik (KillOwnership.OwnerOf)\n");
        foreach (var kv in ByOwner)
            sb.Append(kv.Key).Append(": ").Append(kv.Value.hits).Append(" / ").Append(kv.Value.damage.ToString("0.#", CultureInfo.InvariantCulture)).Append(" / ").Append(kv.Value.kills).Append('\n');
        sb.Append("Kill olgusu ").Append(KillFacts).Append(", IndirectKill olgusu ").Append(IndirectKillFacts)
          .Append(", IndirectKillCredit yayimlanan ").Append(IndirectKillCredit.Published).Append(", dogrudan Kill ile iptal ").Append(IndirectKillCredit.CancelledByDirect).Append('\n');
        return sb.ToString();
    }
}
#endif
