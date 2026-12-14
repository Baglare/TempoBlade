using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Silahin nadirligine gore acik katmanlar (WeaponKitController hesaplar).</summary>
public struct KitLayers
{
    public bool akort;    // Nadir+
    public bool ses;      // Destansi+
    public bool yemin;    // Efsanevi+
    public bool ability;  // Efsanevi+
    public bool mythic;   // Mitik
    public string oathId;

    public static KitLayers From(WeaponRarity rarity, string oathId)
    {
        return new KitLayers
        {
            akort = rarity >= WeaponRarity.Nadir,
            ses = rarity >= WeaponRarity.Destansi,
            yemin = rarity >= WeaponRarity.Efsanevi,
            ability = rarity >= WeaponRarity.Efsanevi,
            mythic = rarity >= WeaponRarity.Mitik,
            oathId = oathId ?? string.Empty
        };
    }
}

/// <summary>
/// Bir silah kitinin davranisi (saf C# sinifi; MonoBehaviour degil). WeaponKitController olaylari iletir, Tick'i surer ve
/// Dispose'u cagirir.
///
/// Ortak sozlesme (K20, K08, K34):
///  - Kitin verdigi TUM hasar ikincildir ve oyuncuya aittir: yalniz Hurt / HurtArea ile verilir (TakeSecondaryDamage,
///    kaynak oyuncu). Ikincil hasar gard ve denge KIRAMAZ, isabet / kombo / savunma olgusu uretmez, kendi kendini
///    tetikleyemez (kit kancalari yalniz oyuncunun gercek eylemlerinden ve birincil olgulardan calisir).
///  - Odul (Tempo) dogrudan AddTempo ile yazilmaz; mevcut olgu yolu kullanilir. Sayilar kit taniminda (WeaponKitDef) durur.
///  - Ayni saldiri kokunden bir etki en cok bir kez: Once(rootId, etiket).
///  - Oyuncu her oda icin yeniden dogar: kit durumu oda sinirinda kendiliginden sifirlanir.
/// </summary>
public abstract class WeaponKitBehaviour
{
    protected WeaponKitController host;
    protected PlayerCombat combat;
    protected PlayerController movement;
    protected ComboPatternTracker tracker;
    protected WeaponSO weapon;
    protected WeaponKitSO data;
    protected WeaponKitDef def;
    protected KitLayers layers;
    protected Transform fxRoot;

    private readonly List<Pending> pending = new List<Pending>();
    private readonly List<EnemyBase> areaBuffer = new List<EnemyBase>();

    private struct Pending
    {
        public float at;
        public Action fire;
        public bool cancelOnDodge;
        public bool cancelOnHurt;
        public float healthAtStart;
    }

    public abstract string KitId { get; }
    public virtual string AbilityName => def != null ? def.abilityName : string.Empty;
    public virtual float DefaultAbilityCooldown => def != null ? def.abilityCooldown : 12f;

    public string StatusLine { get; private set; } = string.Empty;

    protected GameObject PlayerObject => combat != null ? combat.gameObject : null;
    protected Vector2 PlayerPos => combat != null ? (Vector2)combat.transform.position : Vector2.zero;
    protected int TierIndex => TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : 0;
    protected bool PlayerAlive => combat != null && combat.IsAlive;

    /// <summary>Nisan yonu (birim vektor; yoksa saga).</summary>
    protected Vector2 Aim
    {
        get
        {
            Vector2 a = combat != null ? combat.CurrentAimDirection : Vector2.right;
            return a.sqrMagnitude < 0.0001f ? Vector2.right : a.normalized;
        }
    }

    /// <summary>Silahin o anki etkin vurus hasari (kit hasar carpanlarinin tabani).</summary>
    protected float BaseHit => combat != null ? Mathf.Max(1f, combat.GetEffectiveDamage()) : 10f;

    /// <summary>Sayisal parametre: kit verisi (WeaponKitSO) ezer, yoksa kit tanimi, o da yoksa fallback.</summary>
    protected float P(string key, float fallback)
    {
        float d = def != null ? def.Get(key, fallback) : fallback;
        return data != null ? data.Get(key, d) : d;
    }

    /// <summary>Kit taniminda bulunmasi ZORUNLU parametre (yeni kitler bunu kullanir: sayi kodda durmaz).</summary>
    protected float P(string key)
    {
        float d = def != null ? def.Require(key) : throw new InvalidOperationException("Kit tanimi yok: " + KitId);
        return data != null ? data.Get(key, d) : d;
    }

    protected bool OathIs(string oathId) => layers.yemin && !string.IsNullOrEmpty(oathId) && layers.oathId == oathId;

    public void Initialize(WeaponKitController owner, PlayerCombat playerCombat, PlayerController playerMovement,
        ComboPatternTracker comboTracker, WeaponSO equipped, WeaponKitSO kitData, KitLayers newLayers, Transform effectsRoot)
    {
        host = owner;
        combat = playerCombat;
        movement = playerMovement;
        tracker = comboTracker;
        weapon = equipped;
        data = kitData;
        def = WeaponKitCatalog.Get(KitId);
        layers = newLayers;
        fxRoot = effectsRoot;
        OnInitialized();
    }

    public void SetLayers(KitLayers newLayers)
    {
        KitLayers old = layers;
        layers = newLayers;
        OnLayersChanged(old);
    }

    protected virtual void OnInitialized() { }
    protected virtual void OnLayersChanged(KitLayers old) { }

    public virtual void HandleAttackStarted(PlayerAttackFeedbackData d) { }
    public virtual void HandleAttackHit(PlayerAttackHitFeedbackData d) { }
    public virtual void HandleSwingFinished(PlayerSwingResult r) { }
    public virtual void HandleDodgeStarted(Vector2 direction) { }
    public virtual void HandleDodgeEnded() { }
    public virtual void HandleParrySuccess(bool isRanged) { }

    /// <summary>
    /// Dovus olgusu (yalniz BIRINCIL olgular iletilir: depth 0). Perfect Parry, kazanilan Clash, gercek Dodge, Olcu kalibi,
    /// kirilma, oldurme gibi kosullar buradan okunur. IndirectKill silah oldurmesi degildir; oldurme tetigi sayma.
    /// </summary>
    public virtual void HandleFact(CombatFact fact) { }

    public virtual void Tick(float now) { }
    /// <summary>Saldiri baslarken toparlanma carpani (1 = yok). Yalniz kit kurali kullanir (S11 Dikilitas).</summary>
    public virtual float AttackRecoveryMultiplier(float now, bool heavyStep) { return 1f; }

    /// <summary>Yetenek tusu. True donerse denetleyici bekleme suresini baslatir.</summary>
    public virtual bool TryActivateAbility(float now) { return false; }

    public virtual void Dispose() { }

    // ───────────────────────── ortak yardimcilar ─────────────────────────

    /// <summary>Ikincil, oyuncuya ait hasar (K08/K34). Olu ya da olmekte olan dusmana ve sifir hasara islem yapmaz.</summary>
    protected bool Hurt(EnemyBase enemy, float healthDamage, float stabilityDamage = 0f, bool popup = true)
    {
        if (enemy == null || enemy.IsDying || (healthDamage <= 0f && stabilityDamage <= 0f)) return false;
        enemy.TakeSecondaryDamage(Mathf.Max(0f, healthDamage), Mathf.Max(0f, stabilityDamage), PlayerObject, DamageOwner.Player);
        if (popup && healthDamage > 0f && DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.Create(enemy.transform.position, Mathf.RoundToInt(healthDamage), false);
        return true;
    }

    /// <summary>Daire icindeki canli dusmanlar (buffer yeniden kullanilir; donen liste sonraki cagriya kadar gecerli).</summary>
    protected List<EnemyBase> InCircle(Vector2 center, float radius, EnemyBase except = null)
    {
        KitFx.SnapshotEnemies(areaBuffer);
        float r2 = radius * radius;
        for (int i = areaBuffer.Count - 1; i >= 0; i--)
        {
            EnemyBase e = areaBuffer[i];
            if (e == null || e.IsDying || e == except || ((Vector2)e.transform.position - center).sqrMagnitude > r2)
                areaBuffer.RemoveAt(i);
        }
        return areaBuffer;
    }

    /// <summary>Koni (yay) icindeki canli dusmanlar.</summary>
    protected List<EnemyBase> InCone(Vector2 origin, Vector2 dir, float range, float arcDegrees, EnemyBase except = null)
    {
        KitFx.SnapshotEnemies(areaBuffer);
        var o = new Vec2f(origin.x, origin.y);
        var d = new Vec2f(dir.x, dir.y);
        for (int i = areaBuffer.Count - 1; i >= 0; i--)
        {
            EnemyBase e = areaBuffer[i];
            if (e == null || e.IsDying || e == except) { areaBuffer.RemoveAt(i); continue; }
            Vector3 p = e.transform.position;
            if (!SeamGeometry.InCone(o, d, new Vec2f(p.x, p.y), range, arcDegrees)) areaBuffer.RemoveAt(i);
        }
        return areaBuffer;
    }

    /// <summary>Dogru parcasi boyunca (yari genislik) canli dusmanlar: saplama ve yarici kesik.</summary>
    protected List<EnemyBase> InLine(Vector2 origin, Vector2 dir, float length, float halfWidth, EnemyBase except = null)
    {
        KitFx.SnapshotEnemies(areaBuffer);
        Vector2 n = dir.sqrMagnitude < 0.0001f ? Vector2.right : dir.normalized;
        for (int i = areaBuffer.Count - 1; i >= 0; i--)
        {
            EnemyBase e = areaBuffer[i];
            if (e == null || e.IsDying || e == except) { areaBuffer.RemoveAt(i); continue; }
            Vector2 rel = (Vector2)e.transform.position - origin;
            float along = Vector2.Dot(rel, n);
            float across = Mathf.Abs(rel.x * n.y - rel.y * n.x);
            if (along < 0f || along > length || across > halfWidth) areaBuffer.RemoveAt(i);
        }
        return areaBuffer;
    }

    /// <summary>Ayni saldiri kokunde bir etiketi en cok max kez gecirir (mukerrer odul / etki korumasi). Kok 0 ise gecer.</summary>
    protected bool Once(long rootId, string tag, int max = 1)
    {
        if (rootId == 0 || CombatCore.Facts == null) return true;
        return CombatCore.Facts.TryConsume(rootId, "kit:" + KitId + ":" + tag, max);
    }

    /// <summary>
    /// Gecikmeli etki (aktif yetenegin hazirligi, gecikmeli ikincil kesik). Oyuncu olurse dusurulur; cancelOnDodge /
    /// cancelOnHurt verilirse hazirlik sirasinda Dash atilinca ya da hasar alininca da dusurulur (taahhut riski).
    /// </summary>
    protected void Schedule(float delay, Action fire, bool cancelOnDodge = false, bool cancelOnHurt = false)
    {
        if (fire == null) return;
        pending.Add(new Pending
        {
            at = Time.time + Mathf.Max(0f, delay), fire = fire, cancelOnDodge = cancelOnDodge, cancelOnHurt = cancelOnHurt,
            healthAtStart = combat != null ? combat.currentHealth : 0f
        });
    }

    protected int PendingCount => pending.Count;
    protected void CancelPending() { pending.Clear(); }

    /// <summary>Denetleyici cagirir (Tick'ten once): zamani gelen gecikmeli etkileri calistirir.</summary>
    /// <summary>Olcum: son dusen gecikmeli etkinin nedeni (test okur).</summary>
    public string LastPendingCancel { get; private set; } = "";

    internal void RunPending(float now)
    {
        if (pending.Count == 0) return;
        if (!PlayerAlive) { LastPendingCancel = "oyuncu olu"; pending.Clear(); return; }
        for (int i = 0; i < pending.Count; i++)
        {
            Pending p = pending[i];
            bool hurt = p.cancelOnHurt && combat != null && combat.currentHealth < p.healthAtStart - 0.001f;
            if (hurt) { LastPendingCancel = "hasar " + p.healthAtStart.ToString("F2") + " -> " + combat.currentHealth.ToString("F2"); pending.RemoveAt(i--); OnPendingCancelled(); continue; }
            if (now < p.at) continue;
            pending.RemoveAt(i--);
            try { p.fire(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Denetleyici cagirir: oyuncu hasar aldi; hasarla iptal olan gecikmeli etkiler duser.</summary>
    internal void NotifyHurt()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (!pending[i].cancelOnHurt) continue;
            LastPendingCancel = "hasar olgusu";
            pending.RemoveAt(i);
            OnPendingCancelled();
        }
    }

    /// <summary>Denetleyici cagirir: Dash basladi; Dash'le iptal olan gecikmeli etkiler duser.</summary>
    internal void NotifyDodgeStarted(Vector2 direction)
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            if (!pending[i].cancelOnDodge) continue;
            LastPendingCancel = "dash";
            pending.RemoveAt(i);
            OnPendingCancelled();
        }
        HandleDodgeStarted(direction);
    }

    /// <summary>Bir gecikmeli etki taahhut bozuldugu icin dustu (yazi / durum guncellemek icin).</summary>
    protected virtual void OnPendingCancelled() { }

    internal void DisposeInternal()
    {
        pending.Clear();
        Dispose();
    }

    protected void Say(string text, Color color, float height = 1.5f, float size = 6f)
    {
        if (PlayerObject != null) KitFx.Text(PlayerObject.transform.position + Vector3.up * height, text, color, size);
    }

    protected void SetStatus(string text)
    {
        text = text ?? string.Empty;
        if (text == StatusLine) return;
        StatusLine = text;
        if (host != null) host.NotifyStatusChanged();
    }
}
