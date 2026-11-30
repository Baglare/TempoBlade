using System.Collections.Generic;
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
    /// <summary>Bu isabet gardi kirar (acik bayrak; boss/elit yeniden kirma kilidi EnemyDefenseController'da gecerli).</summary>
    public bool breaksGuard;
}

/// <summary>
/// Saldiri baslarken Olcu vurgu cozumu (ComboPatternTracker): eslesen kalip (yoksa null) ve uygulanacak vurgu. Perk'ler
/// yalniz bu saldirinin vurgusunu degistirir: kalibin paylasilan ComboAccent nesnesine yazilmaz (kopya verilir).
/// </summary>
public struct PerkAccentResolution
{
    public ComboPattern pattern;
    public ComboAccent accent;
    /// <summary>Kalip tek yanlis notayla affedildi (C08); zayif vurgu.</summary>
    public bool forgiven;
    /// <summary>
    /// Vurgu perk'in urunu (C07 alternatif dizisi ya da C08 affi): bu vurgunun Tempo'su ikincildir (kademe XP'si ve
    /// Hazne/Taskin dolumu yok; inceleme 4, madde 5).
    /// </summary>
    public bool perkSourced;
    /// <summary>Saldirinin olgu koku.</summary>
    public long rootId;
}

/// <summary>
/// Oyuncuya gelen hasar (form emiliminden sonra, saglik dusmeden once). Azaltma asamasinda amount ham hasardir ve
/// degistirilmez; azaltmalar reductions listesine eklenir (inceleme 4, madde 3). Olumculluk asamasinda amount son hasardir.
/// </summary>
public struct PerkIncomingDamage
{
    public float amount;
    /// <summary>Tehdit kimligi (yoksa 0).</summary>
    public int threatId;
    /// <summary>Bu darbe icin toplanan azaltmalar (0..1); PerkHooks.ModifyIncomingDamage birlestirir.</summary>
    public List<float> reductions;

    public void AddReduction(float r) { if (reductions != null && r > 0f) reductions.Add(r); }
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
    /// <summary>Baslayan Dash sayaci (0 = bu oyuncuyla hic Dash yok); Dash basina bir kez olan kurallar icin.</summary>
    public int DashSerial { get; internal set; }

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
    /// <summary>
    /// Yeni run (RunManager.ResetRunData -> EdgeRunState.Epoch). PerkHooks bu anda davranis orneklerini YENIDEN KURAR: ornek
    /// alanlarindaki butun zaman damgalari (readyAt, kilit, bekleme) taze baslar; onceki run'dan bekleme tasinmaz. Bu kanca taze
    /// ornege, OnEnable ve OnRoomStarted'dan once bir kez cagrilir: statik/paylasilan run'a ait durum burada sifirlanir.
    /// </summary>
    public virtual void OnRunStarted() { }
    /// <summary>Dash bir engele carpip erken kesildi. progress01: Dash suresinin gecen orani (0..1).</summary>
    public virtual void OnDashBlocked(bool byEnemy, float progress01) { }
    /// <summary>Oyuncunun yansittigi mermi duvara/engele carpti (ikincil etki icin; birincil odul uretmez).</summary>
    public virtual void OnReflectedProjectileBlocked(Vector2 point, long reflectRoot) { }

    // ── degistiriciler ──
    public virtual void ModifyAttack(ref PerkAttackInfo info) { }
    public virtual void ModifyHit(ref PerkHitInfo info) { }
    /// <summary>
    /// Gelen hasar azaltmasi: davranis info.amount'u DEGISTIRMEZ, azaltmasini info.AddReduction ile ekler. Butun azaltmalar
    /// (istatistik, davranislar, Durus jetonu) tek yerde EffectMath.CombineReductions kuraliyla birlesir (%75 tavan).
    /// </summary>
    public virtual void ModifyIncomingDamage(ref PerkIncomingDamage info) { }
    /// <summary>Birlesik azaltmadan SONRA, saglik dusmeden once: olumcul darbe kurtarmasi (H10). amount son hasardir.</summary>
    public virtual void ModifyLethalDamage(ref PerkIncomingDamage info) { }
    /// <summary>Oyuncuya uygulanacak kontrol etkisi (sendeleme, hareket kilidi); onlenebilir ya da kisaltilabilir.</summary>
    public virtual void ModifyControl(ref PerkControlInfo info) { }
    /// <summary>
    /// V3 P9: rakibin zorladigi cezalandirma kilidine acik kontrol direnci (0..1). Yalniz Azim, Celik gibi acikca tanimli
    /// direncler doner; en buyugu alinir ve ActionRules.maxPunishResist01 ile sinirlidir (kilit hicbir zaman silinmez).
    /// rootId: cezanin kok olayi (ayni ceza icin kaynak bir kez harcanir).
    /// </summary>
    public virtual float PunishResist01(PunishSource source, long rootId) { return 0f; }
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
    /// <summary>
    /// Dusman YENI bir saldiriya hazirlanirken (taahhut ONCESI) sorulur: oyuncu yerine nisan alinacak alternatif nokta
    /// (suret gibi). reach: saldirinin erisimi; begin: hamle basi (true) ya da hazirlikta yeniden dogrulama (false).
    /// true donerse dusman bu noktayi izler; taahhutten sonra nisan yine donar.
    /// </summary>
    public virtual bool EnemyAlternativeTarget(EnemyBase enemy, float reach, bool ranged, bool begin, out Vector2 point) { point = Vector2.zero; return false; }
    /// <summary>
    /// Alternatif noktaya nisanli saldiri taahhut edildi: hedef bu noktaya SABITLENDI (henuz vurulmadi). Temas ayrica
    /// bildirilir (OnEnemyStrikeReachedAlternativeTarget); temas olmadan biterse OnEnemyAlternativeStrikeEnded.
    /// </summary>
    public virtual void OnEnemyCommittedAtAlternativeTarget(EnemyBase enemy, Vector2 point, bool ranged) { }
    /// <summary>Alternatif noktaya nisanli yakin dovus saldirisi etkin evrede o noktaya gercekten ulasti.</summary>
    public virtual void OnEnemyStrikeReachedAlternativeTarget(EnemyBase enemy) { }
    /// <summary>Alternatif noktaya nisanli yakin dovus saldirisi temas etmeden bitti ya da kesildi.</summary>
    public virtual void OnEnemyAlternativeStrikeEnded(EnemyBase enemy) { }
    /// <summary>Savunulmamis dusman mermisi bu kare from->to parcasini katetti (source: merminin sahibi).</summary>
    public virtual void OnEnemyProjectileMoved(EnemyBase source, Vector2 from, Vector2 to) { }
    /// <summary>Dusman bu hamleyi su an SECEMEZ mi (karar aninda; taahhutlu hamleye dokunmaz, tek hamleli dusmanda sorulmaz).</summary>
    public virtual bool EnemyMoveSuppressed(EnemyBase enemy, string moveId) { return false; }

    // ── oyuncu eylem kancalari ──
    /// <summary>
    /// Kabul edilmis Dash baslamadan once: Dash yerine baska bir konuma yer degistirme (takas). true donerse oyuncu "to"
    /// noktasina tasinir, Dash hareketi ve dokunulmazligi baslamaz; bekleme suresi normal Dash gibi isler.
    /// </summary>
    public virtual bool TryRelocateDash(Vector2 from, Vector2 moveInput, out Vector2 to) { to = from; return false; }
    /// <summary>Kusursuz Parry penceresine bu tehdit icin eklenecek sn (tavanli; Parry penceresi acik olmali).</summary>
    public virtual float PerfectParryWindowBonus(int threatId) { return 0f; }
    /// <summary>
    /// Oyuncunun yansittigi mermi yansitma aninda yakalanabilir (saklanir). true: mermi yok edilir; hasari ve yansima koku
    /// davranisa gecer. source: merminin asil sahibi.
    /// </summary>
    public virtual bool TryCaptureDeflectedProjectile(GameObject projectile, float damage, long reflectRoot, GameObject source) { return false; }
    /// <summary>Savunulmamis dusman mermisi oyuncuya isabet etmek uzere: davranis engelleyebilir (odulsuz, olgusuz).</summary>
    public virtual bool TryInterceptProjectile(GameObject projectile, int threatId, float damage) { return false; }

    /// <summary>Mesru fazla Tempo: birincil kazanc Tempo tavanini astiginda tasan miktar (ikincil kapsamda cagrilmaz).</summary>
    public virtual void OnTempoOverflow(float overflow) { }

    // ── F6 ikinci dalga "Edge" kancalari (Olcu, Nabiz, dusman yenilenmesi, direktor) ──
    /// <summary>Saldiri baslarken Olcu vurgu cozumu: kalip/vurgu degistirilebilir (alternatif dizi, affetme, final).</summary>
    public virtual void ResolveAccent(ComboPatternTracker tracker, float now, ref PerkAccentResolution res) { }
    /// <summary>
    /// Nabiz halkasi bir adim atti (jeton uygulanmadan once). Donus: ates eden jetonun guc carpani (1 = degismez).
    /// Es/dinlenen adim da bildirilir (fired false). target: Iblis halkasinda isabet alan dusman; Insan halkasinda null.
    /// </summary>
    public virtual float HeartStepped(PulseHeart heart, PulseStep step, EnemyBase target) { return 1f; }
    /// <summary>Halka adim atmadan once: siradaki Es yuvasi atlansin mi (bir sonraki yuvaya gecilir).</summary>
    public virtual bool HeartSkipRest(PulseHeart heart, int lapIndex) { return false; }
    /// <summary>Dusmanin gard yenilenme carpani.</summary>
    public virtual float EnemyGuardRegenMult(EnemyBase enemy) { return 1f; }
    /// <summary>Savas direktorunun ayni anda izin verdigi saldirgan sayisindan dusulecek miktar (direktor en az 1 tutar).</summary>
    public virtual int DirectorAttackerReduction() { return 0; }

    // ── sorgular (olguyu isleyen sistem bir kez sorar) ──
    /// <summary>Saldirinin ilk gercek isabetinden sonra saldiri basina bir kez sorulur: ek saldiri Tempo'su.</summary>
    public virtual float HitTempoBonus(long rootId) { return 0f; }
    /// <summary>Savunma olgusu Tempo'su: Savunma Butcesine eklenecek taban kazanc.</summary>
    public virtual float DefenseTempoBonus(CombatFact fact) { return 0f; }
    /// <summary>Karsilik Gucu kazanc carpani.</summary>
    public virtual float CounterGainMult(CombatFact fact) { return 1f; }
}
