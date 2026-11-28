using UnityEngine;

/// <summary>Saldiri baslarken (zaman cizgisi kurulmadan once) perk'lerin degistirebildigi bilgiler.</summary>
public struct PerkAttackInfo
{
    public long rootId;
    /// <summary>Dash ile birlesik saldiri.</summary>
    public bool combined;
    public bool dashStrike;
    public bool heavy;
    /// <summary>Hazirlik ve toparlanma carpani (ActionSpec.Scaled alt sinirlari yine gecerli).</summary>
    public float windupMult;
    public float recoveryMult;
    /// <summary>Saldirinin butun vuruslarina hasar carpani.</summary>
    public float damageMult;
}

/// <summary>Bir dusmana dogrudan isabet: hasar yuku kurulmadan once perk'lerin degistirebildigi bilgiler.</summary>
public struct PerkHitInfo
{
    public EnemyBase enemy;
    public long rootId;
    /// <summary>Bu saldirinin bu dusmana ilk isabeti.</summary>
    public bool firstHitOnTarget;
    public float healthDamageMult;
    public float stabilityMult;
}

/// <summary>Oyuncuya gelen hasar (perk carpanlari ve form emiliminden sonra, saglik dusmeden once).</summary>
public struct PerkIncomingDamage
{
    public float amount;
    /// <summary>Tehdit kimligi (yoksa 0).</summary>
    public int threatId;
}

/// <summary>
/// Perk davranislarinin oyuncuya ve dovus omurgasina eristigi baglam. Oyuncu yokken (menu, gecis) player null olabilir.
/// </summary>
public sealed class PerkContext
{
    public GameObject Player { get; internal set; }
    public PlayerCombat Combat { get; internal set; }
    public PlayerController Controller { get; internal set; }
    public ParrySystem Parry { get; internal set; }
    public HeroFormController Form { get; internal set; }

    public float Now { get { return CombatCore.Now; } }

    public int Tier { get { return TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : 0; } }

    public float Health01
    {
        get { return Combat != null && Combat.MaxHealth > 0f ? Mathf.Clamp01(Combat.CurrentHealth / Combat.MaxHealth) : 1f; }
    }

    /// <summary>Son Dash'in bittigi an (Dash suruyorsa +sonsuz).</summary>
    public float LastDashEnd { get; internal set; } = float.NegativeInfinity;
    public bool Dashing { get; internal set; }

    /// <summary>Saldiri kaynakli Tempo: ikincil kapsamda verilir (kademe olgusu ikincil, XP/perk zinciri kurmaz).</summary>
    public void AddOffenseTempo(float amount)
    {
        if (amount <= 0f || TempoManager.Instance == null) return;
        PerkHooks.SecondaryScope++;
        try { TempoManager.Instance.AddTempo(amount); }
        finally { PerkHooks.SecondaryScope--; }
    }

    internal void Bind(GameObject player)
    {
        Player = player;
        Combat = player != null ? player.GetComponent<PlayerCombat>() : null;
        Controller = player != null ? player.GetComponent<PlayerController>() : null;
        Parry = player != null ? player.GetComponent<ParrySystem>() : null;
        Form = player != null ? player.GetComponent<HeroFormController>() : null;
        if (player == null) { Dashing = false; LastDashEnd = float.NegativeInfinity; }
    }
}

/// <summary>
/// Ozel mantik isteyen perk'lerin taban sinifi. PerkHooks perk aktiflesince ve oyuncu her dogdugunda olusturur
/// (Attach), perk kapaninca ya da oyuncu yok olunca kapatir (Detach). Yeni perk: bu siniftan tureyen bir sinif +
/// PerkRegistry'de behaviour anahtari + PerkBehaviours.Create'te bir satir. Oyuncu koduna dokunulmaz.
/// Kural: birincil oduller yalniz fact.IsPrimary olgulardan; Tempo verirken Ctx.AddOffenseTempo (ikincil kapsam).
/// </summary>
public abstract class PerkBehaviour
{
    public string PerkId { get; internal set; }
    protected PerkContext Ctx { get; private set; }

    internal void Attach(PerkContext ctx) { Ctx = ctx; OnEnable(); }
    internal void Detach() { OnDisable(); Ctx = null; }

    protected virtual void OnEnable() { }
    protected virtual void OnDisable() { }

    // ── olaylar ──
    public virtual void Tick(float now, float dt) { }
    public virtual void OnFact(CombatFact fact) { }
    public virtual void OnDashStarted(Vector2 direction) { }
    public virtual void OnDashEnded() { }
    public virtual void OnParryResolved(ParryEventData data) { }
    public virtual void OnClashResolved(EnemyBase enemy, ClashBand band) { }
    /// <param name="primary">Kademe degisimi birincil bir kaynaktan mi (perk Tempo'su ikincildir).</param>
    public virtual void OnTierChanged(int fromTier, int toTier, bool primary) { }
    public virtual void OnRoomStarted() { }

    // ── degistiriciler ──
    public virtual void ModifyAttack(ref PerkAttackInfo info) { }
    public virtual void ModifyHit(ref PerkHitInfo info) { }
    public virtual void ModifyIncomingDamage(ref PerkIncomingDamage info) { }

    // ── sorgular (olguyu isleyen sistem bir kez sorar) ──
    /// <summary>Saldirinin ilk gercek isabetinden sonra saldiri basina bir kez sorulur: ek saldiri Tempo'su.</summary>
    public virtual float HitTempoBonus(long rootId) { return 0f; }
    /// <summary>Savunma olgusu Tempo'su: Savunma Butcesine eklenecek taban kazanc.</summary>
    public virtual float DefenseTempoBonus(CombatFact fact) { return 0f; }
    /// <summary>Karsilik Gucu kazanc carpani.</summary>
    public virtual float CounterGainMult(CombatFact fact) { return 1f; }
}
