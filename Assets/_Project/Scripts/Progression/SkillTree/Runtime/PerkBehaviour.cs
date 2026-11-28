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
    /// <summary>Saldirinin erisimine eklenen mesafe (oyun birimi; 0 = degismez). Hazirlik/toparlanmaya dokunmaz.</summary>
    public float reachAdd;
}

/// <summary>Oyuncuya uygulanan dis kontrol etkisinin turu.</summary>
public enum PerkControlKind
{
    /// <summary>Sendeleme / savrulma (PlayerController.ApplyExternalStagger).</summary>
    Stagger = 0,
    /// <summary>Dis hareket kilidi (PlayerController.ApplyMovementLock).</summary>
    MovementLock = 1,
}

/// <summary>
/// Oyuncuya uygulanacak kontrol etkisi: perk carpanlarindan (StaggerDurationMult vb.) sonra, uygulanmadan once.
/// prevented: etki hic uygulanmaz (can hasari bundan etkilenmez; hasar ayri yoldan gelir).
/// </summary>
public struct PerkControlInfo
{
    public PerkControlKind kind;
    public float duration;
    public Vector2 knockback;
    public bool interruptActions;
    /// <summary>Etkiyi hemen onceki gercek isabetin tehdit kimligi (PerkContext.LastHitThreatId; yoksa 0).</summary>
    public int threatId;
    /// <summary>O tehdit agir ya da alan saldirisi.</summary>
    public bool heavy;
    public bool prevented;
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

    /// <summary>Oyuncuya can hasari veren son tehdit (PerkHooks.ModifyIncomingDamage yazar; tehditsiz hasar 0 yazar).</summary>
    public int LastHitThreatId { get; internal set; }
    public float LastHitTime { get; internal set; } = float.NegativeInfinity;
    /// <summary>Son uygulanan kontrol etkisinin bitecegi an (PerkHooks.ModifyControl yazar).</summary>
    public float LastControlEnd { get; internal set; } = float.NegativeInfinity;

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
        LastHitThreatId = 0;
        LastHitTime = float.NegativeInfinity;
        LastControlEnd = float.NegativeInfinity;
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
    /// <summary>Dash bir engele carpip erken kesildi. progress01: Dash suresinin gecen orani (0..1).</summary>
    public virtual void OnDashBlocked(bool byEnemy, float progress01) { }
    /// <summary>Oyuncunun yansittigi mermi duvara/engele carpti (ikincil etki icin; birincil odul uretmez).</summary>
    public virtual void OnReflectedProjectileBlocked(Vector2 point, long reflectRoot) { }

    // ── degistiriciler ──
    public virtual void ModifyAttack(ref PerkAttackInfo info) { }
    public virtual void ModifyHit(ref PerkHitInfo info) { }
    public virtual void ModifyIncomingDamage(ref PerkIncomingDamage info) { }
    /// <summary>Oyuncuya uygulanacak kontrol etkisi (sendeleme, hareket kilidi); onlenebilir ya da kisaltilabilir.</summary>
    public virtual void ModifyControl(ref PerkControlInfo info) { }
    /// <summary>Tempo kaybi uygulanmadan once (dogal dusus, hasar cezasi, harcama). amount pozitif kayiptir; azaltilabilir.</summary>
    public virtual void ModifyTempoLoss(ref float amount, TempoChangeCause cause) { }
    /// <summary>Oyuncuya iyilestirme uygulanmadan once. missing: tavana kadar eksik can (fazlasi tasar).</summary>
    public virtual void ModifyHeal(ref float amount, float missing) { }
    /// <summary>Iyilestirilemeyen (muhurlu) can kapasitesi: azami canin bu kadari doldurulamaz. En buyuk deger gecerli.</summary>
    public virtual float SealedHealth() { return 0f; }

    // ── dusman kancalari (dusman kodu cagirir; taahhut edilmis saldiriyi degistirmez) ──
    /// <summary>Bir dusman saldiri tehdidi acti (uyari basladi). heavy: agir ya da alan saldirisi.</summary>
    public virtual void OnEnemyThreatIssued(EnemyBase enemy, int threatId, bool heavy) { }
    /// <summary>Dusmanin denge (stabilite) yenilenme carpani.</summary>
    public virtual float EnemyBalanceRegenMult(EnemyBase enemy) { return 1f; }
    /// <summary>Dusman YENI bir hamleye baslarken bir kez sorulur: hedef izleme suresinden kesilecek sn (0 = degismez).</summary>
    public virtual float EnemyTrackingCut(EnemyBase enemy) { return 0f; }

    /// <summary>Mesru fazla Tempo: birincil kazanc Tempo tavanini astiginda tasan miktar (ikincil kapsamda cagrilmaz).</summary>
    public virtual void OnTempoOverflow(float overflow) { }

    // ── sorgular (olguyu isleyen sistem bir kez sorar) ──
    /// <summary>Saldirinin ilk gercek isabetinden sonra saldiri basina bir kez sorulur: ek saldiri Tempo'su.</summary>
    public virtual float HitTempoBonus(long rootId) { return 0f; }
    /// <summary>Savunma olgusu Tempo'su: Savunma Butcesine eklenecek taban kazanc.</summary>
    public virtual float DefenseTempoBonus(CombatFact fact) { return 0f; }
    /// <summary>Karsilik Gucu kazanc carpani.</summary>
    public virtual float CounterGainMult(CombatFact fact) { return 1f; }
}
