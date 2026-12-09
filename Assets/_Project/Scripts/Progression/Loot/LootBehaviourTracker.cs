using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Dusman omru boyunca oyuncunun davranisini (atilis vurusu, savusturma, kilic carpismasi, vurgu) kaydeder ve dusman olunce
/// ganimet tablosunu yuvarlar. Mevcut olaylara abone olur; oynanis koduna dokunmaz:
/// EnemyBase.OnAnyDamageResolved, EnemyBase.OnEnemyRewardDeath, BladeClash.OnClash, ParrySystem.OnParryResolved (ornek olayi).
/// Esya aninda RUN envanterine (InventoryService.AddToRun) gider; kaliciya yalniz run sonu aktarimi gecirir.
/// </summary>
public static class LootBehaviourTracker
{
    private sealed class EnemyFlags
    {
        public bool touched;
        public bool dashHit;
        public bool parried;
        public bool clashed;
        public bool accentHit;
        public bool finisherKill;
    }

    private sealed class PendingDeath
    {
        public EnemyBase enemy;
        public Vector3 position;
        public EnemySO data;
        public bool isElite;
        public EnemyFlags flags;
    }

    private static readonly Dictionary<EnemyBase, EnemyFlags> flagsByEnemy = new Dictionary<EnemyBase, EnemyFlags>();
    private static readonly Dictionary<EnemyBase, PendingDeath> pending = new Dictionary<EnemyBase, PendingDeath>();
    private static readonly List<EnemyBase> scratch = new List<EnemyBase>();
    private static System.Random random = new System.Random();
    private static bool randomSeeded;
    private static ParrySystem parry;
    private static PlayerCombat player;
    private static GameObject runner;
    private static bool subscribed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Unsubscribe();
        flagsByEnemy.Clear();
        pending.Clear();
        parry = null;
        player = null;
        runner = null;
        random = new System.Random();
    }

    /// <summary>K23: yeni kosu. Yeniden oynatma tohumu verildiyse ganimet zarlari ondan turetilir; yoksa kaynak degismez.</summary>
    public static void OnRunReset()
    {
        if (RunRng.ReplaySeed.HasValue) { random = RunRng.Stream("ganimet"); randomSeeded = true; }
        else if (randomSeeded) { random = new System.Random(); randomSeeded = false; } // tohum kalkinca tohumlu akis sonraki kosuya sizmaz
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Unsubscribe();
        EnemyBase.OnAnyDamageResolved += HandleDamageResolved;
        EnemyBase.OnEnemyRewardDeath += HandleRewardDeath;
        BladeClash.OnClash += HandleClash;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        subscribed = true;
        EnsureRunner();
    }

    private static void Unsubscribe()
    {
        EnemyBase.OnAnyDamageResolved -= HandleDamageResolved;
        EnemyBase.OnEnemyRewardDeath -= HandleRewardDeath;
        BladeClash.OnClash -= HandleClash;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (parry != null)
            parry.OnParryResolved -= HandleParryResolved;
        parry = null;
        subscribed = false;
    }

    private static void EnsureRunner()
    {
        if (runner != null || !Application.isPlaying) return;
        runner = new GameObject("LootTracker");
        runner.hideFlags = HideFlags.HideInHierarchy;
        UnityEngine.Object.DontDestroyOnLoad(runner);
        runner.AddComponent<LootTrackerRunner>();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        flagsByEnemy.Clear();
        pending.Clear();
        parry = null;   // eski oyuncunun ParrySystem'i yok oldu; Poll yenisini bulur
        player = null;
    }

    /// <summary>Runner tarafindan periyodik: yeni ParrySystem'e abone ol, yok olmus dusman kayitlarini at.</summary>
    internal static void Poll()
    {
        if (!subscribed) return;

        if (parry == null)
        {
            parry = UnityEngine.Object.FindAnyObjectByType<ParrySystem>();
            if (parry != null)
            {
                parry.OnParryResolved -= HandleParryResolved;
                parry.OnParryResolved += HandleParryResolved;
            }
        }

        if (flagsByEnemy.Count == 0) return;
        scratch.Clear();
        foreach (KeyValuePair<EnemyBase, EnemyFlags> kv in flagsByEnemy)
        {
            if (kv.Key == null) scratch.Add(kv.Key);
        }
        for (int i = 0; i < scratch.Count; i++)
            flagsByEnemy.Remove(scratch[i]);
        scratch.Clear();
    }

    /// <summary>Oldurme karesinin sonunda: oldurucu darbe olayi gelmediyse (kendini patlatma vb.) bekleyen ganimetleri coz.</summary>
    internal static void FlushPending()
    {
        if (pending.Count == 0) return;
        scratch.Clear();
        foreach (KeyValuePair<EnemyBase, PendingDeath> kv in pending)
            scratch.Add(kv.Key);
        for (int i = 0; i < scratch.Count; i++)
        {
            if (pending.TryGetValue(scratch[i], out PendingDeath p))
                Resolve(p);
        }
        scratch.Clear();
    }

    /// <summary>
    /// Test ve olcum: oyuncu bu dusmana dokunmus sayiliyor mu (ganimet sahipligi; inceleme K34). Dokunma, sahibi olan
    /// hasardan (KillOwnership.OwnerOf: oyuncunun birincil ya da ikincil hasari, oyuncunun tetikledigi arena nesnesi,
    /// cagrilmis yoldas), carpismadan ya da savusturmadan gelir. Sahipsiz hasar (dusmanin kendini patlatmasi, bag
    /// kopmasi) dokunma sayilmaz.
    /// </summary>
    public static bool IsTouched(EnemyBase enemy)
    {
        return enemy != null && flagsByEnemy.TryGetValue(enemy, out EnemyFlags f) && f.touched;
    }

    // ── Olaylar ────────────────────────────────────────────────────────────────

    private static void HandleDamageResolved(EnemyBase enemy, EnemyDamageResult result)
    {
        if (enemy == null) return;

        // K34 A: sahiplik tek yerden (KillOwnership). Oyuncu, oyuncunun tetikledigi cevre tehlikesi ve cagrilmis yoldas
        // dokunma sayilir; darbe bayraklari (atilis, vurgu, karsilik, infaz) yalniz oyuncunun kendi birincil darbesinden.
        DamageOwner owner = result.ignored ? DamageOwner.None : KillOwnership.OwnerOf(result.payload);
        if (KillCreditRules.OwnerTouches(owner))
        {
            EnemyFlags f = GetFlags(enemy);
            f.touched = true;
            if (!result.isSecondary && owner == DamageOwner.Player)
            {
                if (result.isDashAttack || result.payload.damageSource == EnemyDamageSource.DashAttack) f.dashHit = true;
                if (result.isAccent) f.accentHit = true;
                if (result.isParryCounter || result.payload.damageSource == EnemyDamageSource.ParryCounter) f.parried = true;
                f.finisherKill = result.isFinisher || result.payload.damageSource == EnemyDamageSource.PlayerFinisher;
            }
        }

        // Olum olayi (OnEnemyRewardDeath) oldurucu darbenin olayindan ONCE gelir: darbe bayraklari islendikten sonra coz.
        if (result.killed && pending.TryGetValue(enemy, out PendingDeath p))
            Resolve(p);
    }

    private static void HandleRewardDeath(EnemyBase enemy)
    {
        if (enemy == null || pending.ContainsKey(enemy)) return;
        // Ayni bayrak nesnesi kayitli kalir: oldurucu darbenin olayi birazdan gelip onu isaretler
        // (tek vurusta olen dusmanin "dokunuldu" bilgisi yoksa ganimet dusmezdi).
        EnemyFlags f = GetFlags(enemy);
        pending[enemy] = new PendingDeath
        {
            enemy = enemy,
            position = enemy.transform.position,
            data = enemy.EnemyData,
            isElite = enemy.IsElite || enemy.CombatClass == EnemyCombatClass.Elite,
            flags = f
        };
        EnsureRunner();
    }

    private static void HandleClash(GameObject playerObject, EnemyBase enemy, Vector2 point)
    {
        if (enemy == null) return;
        EnemyFlags f = GetFlags(enemy);
        f.touched = true;
        f.clashed = true;
    }

    private static void HandleParryResolved(ParryEventData data)
    {
        // Olay saldirganin kimligini source alaninda tasir: yakin dovuste dusmanin kendisi, mermide merminin sahibi.
        EnemyBase enemy = EnemyFromSource(data.source);
        if (enemy == null) return;
        EnemyFlags f = GetFlags(enemy);
        f.touched = true;
        f.parried = true;
    }

    // ── Cozum ──────────────────────────────────────────────────────────────────

    private static void Resolve(PendingDeath p)
    {
        pending.Remove(p.enemy);
        flagsByEnemy.Remove(p.enemy);

        if (p.data == null || !p.data.countsForProgression) return;
        if (p.flags == null || !p.flags.touched) return; // oyuncunun hic dokunmadigi dusman (kendini patlatan vb.) dusurmez

        LootRollTable table = null;
        if (p.data.lootTable != null)
            table = LootTableAdapter.FromSO(p.data.lootTable);
        if (table == null)
            table = LootDefaults.BuildFor(p.data, p.isElite);

        LootRollContext ctx = new LootRollContext
        {
            weaponType = CurrentWeaponType(),
            dashHit = p.flags.dashHit,
            parried = p.flags.parried,
            clashed = p.flags.clashed,
            accentHit = p.flags.accentHit,
            highTempo = TempoManager.Instance != null && TempoManager.Instance.CurrentTier >= TempoManager.TempoTier.T2,
            finisher = p.flags.finisherKill
        };

        List<LootDrop> drops = LootRoller.Roll(table, ctx, random, InventoryService.HasKey);
        for (int i = 0; i < drops.Count; i++)
        {
            LootDrop d = drops[i];
            InventoryService.AddToRun(d.itemId, d.count);
            LootPopup.Show(p.position, d.itemId, d.count, d.hasBias, d.biasKey, d.biasWeaponType, d.biasMultiplier, i);
        }
    }

    // ── Yardimcilar ────────────────────────────────────────────────────────────

    private static EnemyFlags GetFlags(EnemyBase enemy)
    {
        if (!flagsByEnemy.TryGetValue(enemy, out EnemyFlags f))
        {
            f = new EnemyFlags();
            flagsByEnemy[enemy] = f;
        }
        return f;
    }

    private static WeaponType CurrentWeaponType()
    {
        if (player == null)
            player = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
        return player != null ? WeaponArchetypeDefaults.ResolveWeaponType(player.EquippedWeapon) : WeaponType.Unknown;
    }

    private static EnemyBase EnemyFromSource(GameObject source)
    {
        if (source == null) return null;
        EnemyBase enemy = source.GetComponentInParent<EnemyBase>();
        if (enemy != null) return enemy;

        IDeflectable projectile = source.GetComponent<IDeflectable>();
        if (projectile == null) return null;
        GameObject owner = projectile.SourceOwner != null ? projectile.SourceOwner : projectile.ObjectOwner;
        return owner != null ? owner.GetComponentInParent<EnemyBase>() : null;
    }
}
