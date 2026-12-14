using System.Collections.Generic;
using UnityEngine;

/// <summary>Tehdit kimligi tasiyan nesne (dusman mermisi). ParrySystem saptirirken kimligi buradan okur.</summary>
public interface IThreatCarrier
{
    int ThreatId { get; }
}

/// <summary>
/// Unity tarafi ile tehdit defteri (CombatCore.Threats) arasindaki tek kopru. Savunma sonucunu veren butun yollar
/// (ParrySystem, dokunulmazlik, Kanli Kabul, kilic carpismasi, mermi) buradan gecer:
///  - Defend(...) ile ilk gecerli savunma kazanir; yalniz "first" olan cozum odul (olgu) uretir,
///  - "defended" her zaman hasari engeller,
///  - hasar yalniz RegisterHit true donerse uygulanir (tek tehdit tek hasar).
/// Kimligi olmayan eski yollar (dogrudan TakeDamage) degismeden calisir.
/// </summary>
public static class ThreatBridge
{
    /// <summary>Son an kacinmasi ve hata olgulari icin: Dash/Parry/Kanli Kabul bu kadar sn icinde hasar gelirse "basarisiz".</summary>
    public const float MistakeWindow = 0.45f;
    /// <summary>
    /// YALNIZ kimligi olmayan eski cagiranlar icin sinirli yedek (EnemyBase.AcquireThreatForDirectHit): cozulmus tehdit bu
    /// kadar sn ayni saldiri sayilir. Kimligi bilinen yollar (uyari kimligi, saldiri kimligi, govde temasi kimligi) bunu kullanmaz.
    /// </summary>
    public const float DirectHitReuseSeconds = 0.35f;
    /// <summary>Uzamsal iska denetiminde oyuncu govdesinin payi (oyun birimi).</summary>
    public const float AreaSlack = 0.45f;

    private static readonly List<ThreatRecord> scratch = new List<ThreatRecord>();

    private struct NearMissCandidate
    {
        public int threatId;
        public float dashStart;
        public EnemyBase owner;
    }

    private static readonly List<NearMissCandidate> nearMiss = new List<NearMissCandidate>();

    private struct DeferredHit
    {
        public int threatId;
        public GameObject player;
        public EnemyBase attacker;
        /// <summary>Darbe uygulaninca (true: gercek hasar alindi) ya da birakilinca (false) bir kez cagrilir.</summary>
        public System.Action<bool> onResolved;
    }

    // Takas icin ertelenmis darbeler (ThreatLedger.ShouldDeferHit); Tick pencere kapaninca uygular ya da birakir.
    private static readonly List<DeferredHit> deferred = new List<DeferredHit>();

    /// <summary>
    /// Oyuncuya en son islenen darbenin tehdit kimligi (ApplyHit basinda yazilir; kimliksiz darbe 0). Ayni temasin
    /// arkasindan gelen sendeleme cagrisini (dusmanin OnSwingResult'u) tehdide baglamak icin: tehdide ozgu sendeleme direnci
    /// (Kanli Durus) baska tehdidin sendelemesini yutmaz.
    /// </summary>
    public static int LastAppliedThreatId { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        nearMiss.Clear();
        scratch.Clear();
        deferred.Clear();
        LastAppliedThreatId = 0;
    }

    /// <summary>Yeni karsilasma (CombatCore.ResetEncounter): eski tehditlere bagli adaylar ve ertelenmis darbeler atilir.</summary>
    public static void ResetEncounter()
    {
        nearMiss.Clear();
        scratch.Clear();
        deferred.Clear();
        LastAppliedThreatId = 0;
    }

    // ───────────────────────── kimlikler ─────────────────────────

    /// <summary>Kod tabaninda kullanilan oturum ici kimlik (GetEntityId().GetHashCode()).</summary>
    public static int EntityId(Object o)
    {
        return o != null ? o.GetEntityId().GetHashCode() : 0;
    }

    public static ThreatQuality QualityOf(EnemyBase enemy)
    {
        if (enemy == null) return ThreatQuality.None;
        EnemySO data = enemy.EnemyData;
        EnemyCombatClass cls = enemy.CombatClass;
        // Egitim kuklasi (Enemy_Dummy) hicbir sahnede tehdit kalitesi tasimaz: XP vermez.
        if (data != null && ThreatClassification.IsTrainingDummy(true, data.damage, data.enemyName, data.name,
                cls == EnemyCombatClass.Boss || cls == EnemyCombatClass.MiniBoss))
            return ThreatQuality.None;
        switch (cls)
        {
            case EnemyCombatClass.Boss: return ThreatQuality.Boss;
            case EnemyCombatClass.MiniBoss: return ThreatQuality.MiniBoss;
            case EnemyCombatClass.Elite: return ThreatQuality.Elite;
            default: return ThreatQuality.Normal;
        }
    }

    /// <summary>Son an kacinmasi penceresi: Insan formunun "son an" sabiti (butun formlarda ayni olcu).</summary>
    public static float LastMomentWindow
    {
        get
        {
            HeroFormTuningSO asset = HeroFormTuning.Asset;
            float w = asset != null && asset.human != null ? asset.human.nearMissThreshold : 0f;
            return w > 0f ? w : 0.25f;
        }
    }

    public static float LastMomentRadius
    {
        get
        {
            HeroFormTuningSO asset = HeroFormTuning.Asset;
            float r = asset != null && asset.human != null ? asset.human.nearMissRadius : 0f;
            return r > 0f ? r : 3f;
        }
    }

    // ───────────────────────── tehdit acma ─────────────────────────

    /// <summary>Dusman yakin dovus saldirisi icin tehdit acar. Agir (kizil) saldiri parry'lenemez.</summary>
    public static int IssueMelee(EnemyBase enemy, float secondsUntilHit, bool heavy, AttackMotion motion, string attackKey)
    {
        if (enemy == null) return 0;
        float now = CombatCore.Now;
        bool boss = enemy.CombatClass == EnemyCombatClass.Boss;
        ThreatInfo info = new ThreatInfo
        {
            ownerId = EntityId(enemy),
            weight = heavy ? ThreatWeight.Heavy : ThreatWeight.Light,
            quality = QualityOf(enemy),
            parryable = !heavy,
            clashable = AttackMotionUtility.IsBladed(motion),
            dodgeable = true,
            clashPower = ClashMath.EnemyPower(heavy, boss),
            attackKey = attackKey ?? string.Empty,
            isProjectile = false,
            // V3 bayraklari: alan disindaki yakin dovus Kanli Kabul'e acik ve gardlanir (P2 varsayilanlari).
            bloodAcceptable = ThreatInfo.DefaultBloodAcceptable(heavy ? ThreatWeight.Heavy : ThreatWeight.Light, false),
            guardable = ThreatInfo.DefaultGuardable(heavy ? ThreatWeight.Heavy : ThreatWeight.Light, false),
            force = ThreatInfo.DefaultForce(heavy ? ThreatWeight.Heavy : ThreatWeight.Light, false)
        };
        int id = CombatCore.Threats.Issue(info, now, now + Mathf.Max(0f, secondsUntilHit));
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r != null) r.rootId = CombatCore.Facts.NewRoot();
        PerkHooks.EnemyThreatIssued(enemy, id); // perk kancasi: uyari basladi (yalniz bilgi/okunurluk)
        return id;
    }

    /// <summary>
    /// Hamle verisinden (AttackDefinition, belge 9.5 saldiri metadata'si) tehdit acar: parry/carpisma/kacinma uyumlulugu,
    /// agirlik ve carpisma gucu veriden gelir. Bicaksiz hareket (buyu/atis) carpisilamaz; boss carpani ClashMath'ten.
    /// </summary>
    public static int IssueMove(EnemyBase enemy, AttackDefinition move, float secondsUntilHit, AttackMotion resolvedMotion)
    {
        if (enemy == null) return 0;
        if (move == null) return IssueMelee(enemy, secondsUntilHit, false, resolvedMotion, null);
        float now = CombatCore.Now;
        ThreatInfo info = move.ToThreat(EntityId(enemy), QualityOf(enemy));
        info.clashable = move.clashable && AttackMotionUtility.IsBladed(resolvedMotion);
        bool boss = enemy.CombatClass == EnemyCombatClass.Boss;
        // Veri gucu "normal vurusa gore" carpandir (agir 1.5 gibi); boss carpani (x1.4) korunur.
        info.clashPower = move.clashPower > 0f ? move.clashPower * (boss ? 1.4f : 1f) : ClashMath.EnemyPower(move.IsHeavy, boss);
        if (string.IsNullOrEmpty(info.attackKey)) info.attackKey = "attack";
        int id = CombatCore.Threats.Issue(info, now, now + Mathf.Max(0f, secondsUntilHit));
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r != null) r.rootId = CombatCore.Facts.NewRoot();
        PerkHooks.EnemyThreatIssued(enemy, id); // perk kancasi: uyari basladi (yalniz bilgi/okunurluk)
        return id;
    }

    /// <summary>Acik bir tehdidin savunma uyumlulugunu hamle verisiyle yazar (eski uyarilarin ustune; boss hamleleri).</summary>
    public static void ApplyDefinition(int threatId, AttackDefinition move)
    {
        if (move == null) return;
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        if (r == null || !r.IsOpen) return;
        r.info.weight = move.weight;
        r.info.parryable = move.parryable;
        r.info.clashable = move.clashable && r.info.clashable;
        r.info.dodgeable = move.dodgeable;
        r.info.guardable = move.Guardable(r.info.isProjectile);
        r.info.bloodAcceptable = move.BloodAcceptable(r.info.isProjectile);
        r.info.force = ThreatInfo.DefaultForce(move.weight, r.info.isProjectile);
        if (move.clashPower > 0f) r.info.clashPower = move.clashPower * (r.info.quality == ThreatQuality.Boss ? 1.4f : 1f);
        if (!string.IsNullOrEmpty(move.id)) r.info.attackKey = move.id;
    }

    /// <summary>Mermi icin tehdit acar (ucmaya baslarken). Parry'lenebilirlik mermi kimliginden (ParryIdentity) gelir.</summary>
    public static int IssueProjectile(GameObject projectile, GameObject source, float etaSeconds)
    {
        float now = CombatCore.Now;
        EnemyBase enemy = source != null ? source.GetComponentInParent<EnemyBase>() : null;
        ThreatInfo info = new ThreatInfo
        {
            ownerId = enemy != null ? EntityId(enemy) : EntityId(source),
            weight = ThreatWeight.Light,
            quality = QualityOf(enemy),
            parryable = ParryIdentityUtility.AllowsParry(projectile, ParryInteractionType.Projectile),
            clashable = false,
            dodgeable = true,
            clashPower = 0f,
            attackKey = "projectile",
            isProjectile = true,
            bloodAcceptable = ThreatInfo.DefaultBloodAcceptable(ThreatWeight.Light, true),
            guardable = ThreatInfo.DefaultGuardable(ThreatWeight.Light, true),
            force = ThreatInfo.DefaultForce(ThreatWeight.Light, true)
        };
        int id = CombatCore.Threats.Issue(info, now, now + Mathf.Max(0f, etaSeconds));
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r != null) r.rootId = CombatCore.Facts.NewRoot();
        return id;
    }

    /// <summary>
    /// Hamleye bagli mermi (boss yelpazesi/halkasi; inceleme 5, madde 4): hazirlikta acilan hamle kaydindan turetilir. Her
    /// mermi ayri kacinilir / saptirilir ve ayri hasar verir; ama hepsi hamlenin kokunu paylasir (sharedRoot): kokteki ilk
    /// savunma basarisi birincil, sonrakiler ikincil olgudur (Publish). Parry hamle verisi VE mermi kimligi izin verirse.
    /// Hamle kaydi yoksa (eski cagiran) IssueProjectile gibi davranir.
    /// </summary>
    public static int IssueVolleyProjectile(GameObject projectile, GameObject source, float etaSeconds, int moveThreatId)
    {
        ThreatRecord parent = CombatCore.Threats.Get(moveThreatId);
        if (parent == null) return IssueProjectile(projectile, source, etaSeconds);
        float now = CombatCore.Now;
        ThreatInfo info = ThreatLedger.VolleyInfo(parent.info, ParryIdentityUtility.AllowsParry(projectile, ParryInteractionType.Projectile));
        int id = CombatCore.Threats.Issue(info, now, now + Mathf.Max(0f, etaSeconds));
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r != null)
        {
            if (parent.rootId == 0) parent.rootId = CombatCore.Facts.NewRoot();
            r.rootId = parent.rootId;
            r.sharedRoot = true;
        }
        return id;
    }

    // ───────────────────────── cevre tehlikeleri (ortak kural) ─────────────────────────

    /// <summary>Tehlike sonucu: oyuncu hasar aldi mi, nasil karsiladi.</summary>
    public enum HazardOutcome { Missed, Dodged, Parried, Hit }

    /// <summary>
    /// Sahipsiz tehlike icin alan tehdidi acar (ThreatInfo.Hazard). center/radius halkasi Dash baslangic isaretini ve
    /// "halkadan cikti" kacinmasini besler (Kamikaze fitiliyle ayni yol). secondsUntilHit: patlamaya kalan sure.
    /// </summary>
    public static int IssueHazard(Object source, EnemyBase quality, Vector2 center, float radius, float secondsUntilHit, string key, bool parryable)
    {
        float now = CombatCore.Now;
        ThreatInfo info = ThreatInfo.Hazard(EntityId(source), quality != null ? QualityOf(quality) : ThreatQuality.Elite, key, parryable);
        int id = CombatCore.Threats.Issue(info, now, now + Mathf.Max(0f, secondsUntilHit));
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r != null) r.rootId = CombatCore.Facts.NewRoot();
        SetAreaCircle(id, center, radius);
        return id;
    }

    /// <summary>
    /// Tehlikenin tek karari (patlama ani ya da bag temasi). playerHit: oyuncu alanin icindeyse onun collider'i, degilse null.
    /// Disarida: Dash'e iceride baslayip ciktiysa kacinma (odul bir kez), yoksa tehdit kimseye degmeden kapanir.
    /// Iceride: (izin varsa) etkin Parry patlamayi sondurur; Dash dokunulmazligi kacinmadir; yoksa hasar tehdit yoluyla gelir
    /// (Kanli Kabul ve Gard alan tehdidinde calismaz, hata olgulari yayimlanir).
    /// </summary>
    public static HazardOutcome ResolveHazard(int threatId, GameObject source, Collider2D playerHit, Vector2 center, float damage)
    {
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        float now = CombatCore.Now;
        if (r == null || !r.IsOpen) return HazardOutcome.Missed;
        MarkActive(threatId);
        if (playerHit == null)
        {
            if (ThreatLedger.AreaLeaveDodge(r, false))
            {
                ThreatResolution res = CombatCore.Threats.Defend(threatId, ThreatOutcome.Dodged, now);
                if (res.first) Publish(CombatFactKind.Dodge, threatId);
                return HazardOutcome.Dodged;
            }
            CombatCore.Threats.Expire(threatId, now);
            return HazardOutcome.Missed;
        }

        ParrySystem parry = playerHit.GetComponent<ParrySystem>();
        if (r.info.parryable && parry != null && parry.IsParryActive && parry.TryBlockMelee(center, source, threatId))
            return HazardOutcome.Parried;
        PlayerController pc = playerHit.GetComponent<PlayerController>();
        if (TryDodge(pc, threatId, false, source))
            return HazardOutcome.Dodged;
        Vector2 approach = center - (Vector2)playerHit.transform.position;
        return ApplyHit(playerHit.gameObject, threatId, damage, null, approach, null, out _) ? HazardOutcome.Hit : HazardOutcome.Missed;
    }

    /// <summary>Tehdidin parry'lenebilirligi (mermi kapisi; kayit yoksa true: eski yol prefab'a bakar).</summary>
    public static bool AllowsParry(int threatId)
    {
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        return r == null || r.info.parryable;
    }

    /// <summary>Mermiden oyuncuya tahmini varis suresi (sn); oyuncu bulunamazsa 1 sn.</summary>
    public static float EstimateEta(Vector2 from, float speed)
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null || speed <= 0.01f) return 1f;
        return Mathf.Clamp(Vector2.Distance(from, player.transform.position) / speed, 0f, 4f);
    }

    /// <summary>
    /// Yakin dovus temasinda kullanilacak kimlik. Saldiri kimligi verildiyse (uyari aninda verilen ve saldirinin butun
    /// temaslarina gecen kimlik) o; kimlik dolduysa (sersemleme/iptal ama saldiri suruyor) saldirgan o kimlik icin TEK bir
    /// yedek kimlik verir (EnemyBase.ThreatForAttack). Kimligi hic olmayan eski cagiranlar sinirli yedege duser.
    /// </summary>
    public static int ResolveMeleeId(EnemyBase attacker, int hint, bool unparryable)
    {
        int id;
        if (hint > 0) id = attacker != null ? attacker.ThreatForAttack(hint, unparryable) : (CombatCore.Threats.IsLive(hint) ? hint : 0);
        else if (attacker != null) id = attacker.AcquireThreatForDirectHit(unparryable);
        else id = 0;
        if (unparryable) MarkUnparryable(id);
        return id;
    }

    /// <summary>Uyarinin alanini tehdide yazar (uzamsal iska son an kacinmasi icin). aim dusmandan oyuncuya yon.</summary>
    public static void SetArea(int threatId, Vector2 aim, float reach, float arcDegrees)
    {
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        if (r == null) return;
        r.areaReach = Mathf.Max(0f, reach);
        r.areaArcDegrees = arcDegrees > 0f ? arcDegrees : 360f;
        r.areaAimX = aim.x;
        r.areaAimY = aim.y;
    }

    /// <summary>Hazirlikta izlenen nisan uyarinin alanina yazilir (acik tehdit; alan dilimi degismez, yalniz yonu).</summary>
    public static void UpdateAreaAim(int threatId, Vector2 aim)
    {
        if (threatId == 0) return;
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        if (r == null || !r.IsOpen || aim.sqrMagnitude < 0.0001f) return;
        r.areaAimX = aim.x;
        r.areaAimY = aim.y;
    }

    /// <summary>Alan tehdidinin gercek dairesi (yer vurusu, sicrama inisi, patlama merkezi). Gorunen isaretle ayni merkez.</summary>
    public static void SetAreaCircle(int threatId, Vector2 center, float radius)
    {
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        if (r == null || !r.IsOpen) return;
        r.areaCircle = radius > 0f;
        r.areaCenterX = center.x;
        r.areaCenterY = center.y;
        r.areaRadius = Mathf.Max(0f, radius);
    }

    /// <summary>
    /// Alan darbesi iniyor (inceleme 5, madde 14): oyuncu bir Dash'e alanin icinde basladiysa ve simdi disaridaysa tehdit
    /// defterden bir kez "kacinildi" olarak cozulur ve Dodge olgusu yayimlanir (AreaDodge ondan dogar). Icerideyse bir sey
    /// yapmaz (darbe yolu cozer). Cozulduyse true.
    /// </summary>
    public static bool ResolveAreaStrike(int threatId, EnemyBase owner, Vector2 playerPosition)
    {
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        if (r == null || owner == null) return false;
        Vector2 o = owner.transform.position;
        bool inside = ThreatLedger.InsideArea(r, o.x, o.y, playerPosition.x, playerPosition.y, AreaSlack);
        if (!ThreatLedger.AreaLeaveDodge(r, inside)) return false;
        ThreatResolution res = CombatCore.Threats.Defend(threatId, ThreatOutcome.Dodged, CombatCore.Now);
        if (!res.first) return false;
        Publish(CombatFactKind.Dodge, threatId, 0f, owner);
        return true;
    }

    /// <summary>Saldiri gercekten etkin evreye girdi (savurus basladi, govde hamlesi aktif, alan vurusu indi).</summary>
    public static void MarkActive(int threatId)
    {
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        if (r != null) r.activeStarted = true;
    }

    /// <summary>Saldiri vurus aninda agir oldugunu soylediyse (unparryable) tehdit bilgisini gunceller.</summary>
    public static void MarkUnparryable(int id)
    {
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r == null || !r.IsOpen) return;
        r.info.parryable = false;
        if (r.info.weight == ThreatWeight.Light)
        {
            r.info.weight = ThreatWeight.Heavy;
            r.info.clashPower = Mathf.Max(r.info.clashPower, 1.5f);
        }
    }

    // ───────────────────────── olgular ─────────────────────────

    public static long RootOf(int threatId)
    {
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        return r != null && r.rootId != 0 ? r.rootId : CombatCore.Facts.NewRoot();
    }

    /// <summary>Bir tehdide bagli birincil olgu yayimlar (kok, kimlik, dusman, kalite tehditten gelir).</summary>
    public static void Publish(CombatFactKind kind, int threatId, float magnitude = 0f, object subject = null, bool relocationDodge = false)
    {
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        long root = r != null && r.rootId != 0 ? r.rootId : CombatCore.Facts.NewRoot();
        int enemyId = r != null ? r.info.ownerId : 0;
        ThreatQuality q = r != null ? r.info.quality : ThreatQuality.None;
        if (subject is EnemyBase e)
        {
            if (enemyId == 0) enemyId = EntityId(e);
            if (q == ThreatQuality.None) q = QualityOf(e);
        }
        // Ayni hamlenin mermileri (ortak kok): kokteki ilk savunma basarisi birincil, sonrakiler ikincil (odulsuz) olgu.
        if (r != null && !ThreatLedger.SharedRootDefenseIsPrimary(CombatCore.Facts, r, kind))
        {
            CombatFact f = CombatCore.Facts.Primary(kind, root, CombatCore.Now);
            f.depth = 1;
            f.defenseOutcome = true;
            f.relocationDodge = relocationDodge;
            f.magnitude = magnitude;
            f.threatId = threatId;
            f.enemyId = enemyId;
            f.quality = q;
            f.subject = subject;
            CombatCore.Facts.Publish(f);
            return;
        }
        CombatCore.Publish(kind, root, magnitude, threatId, enemyId, q, subject, relocationDodge);
    }

    /// <summary>
    /// Verilen koke bagli IKINCIL (depth 1) olgu: ayni kok olayin ek sonuclari (delip gecen yansima, bolunme parcalari).
    /// XP ve birincil oduller uretmez; ilerleme sinirini TempoManager kok basina uygular.
    /// </summary>
    public static void PublishChild(CombatFactKind kind, long rootId, float magnitude, EnemyBase subject, bool defenseOutcome = false)
    {
        if (rootId == 0) rootId = CombatCore.Facts.NewRoot();
        CombatFact f = CombatCore.Facts.Primary(kind, rootId, CombatCore.Now);
        f.depth = 1;
        f.defenseOutcome = defenseOutcome;
        f.magnitude = magnitude;
        f.enemyId = subject != null ? EntityId(subject) : 0;
        f.quality = QualityOf(subject);
        f.subject = subject;
        CombatCore.Facts.Publish(f);
    }

    /// <summary>
    /// Yansiyan mermi isabeti (Projectile, BossProjectile): buyukluk yalniz gercekten dusen can; hedef hasari yok saydiysa
    /// (faz gecisindeki boss) olgu yok. Merminin ilk isabeti yansimanin kokunde birincil olgu; delip gecen sonraki isabetler
    /// ve bolunme parcalari ayni kokun ikincil olgusu. Kok basina butce yenileme siniri TempoManager'dadir.
    /// savunmaUrunu: Ayna kirigi / salvo / iki kirik birlesimi gibi gercek mermisi olmayan savunma urunu (inceleme 4,
    /// madde 1): ikincil olgu savunma sonucu isaretiyle gider; Savunma Butcesini yenilemez, Alacak odemez.
    /// </summary>
    public static void PublishReflectHit(ref long reflectRoot, bool fragment, ref int hits, int threatId, EnemyBase enemy, float healthBefore,
        bool defenseProduct = false)
    {
        if (enemy == null) return;
        float removed = Mathf.Max(0f, healthBefore - Mathf.Max(0f, enemy.CurrentHealth));
        if (removed <= 0f) return;
        if (reflectRoot == 0) reflectRoot = RootOf(threatId);
        if (!fragment && !defenseProduct && hits == 0)
            CombatCore.Publish(CombatFactKind.ProjectileReflectHit, reflectRoot, removed, threatId, EntityId(enemy), QualityOf(enemy), enemy);
        else
            PublishChild(CombatFactKind.ProjectileReflectHit, reflectRoot, removed, enemy, defenseProduct);
        hits++;
    }

    public static CombatFactKind FactOf(ThreatOutcome o)
    {
        switch (o)
        {
            case ThreatOutcome.Parried: return CombatFactKind.Parry;
            case ThreatOutcome.PerfectParried: return CombatFactKind.PerfectParry;
            case ThreatOutcome.Dodged: return CombatFactKind.Dodge;
            case ThreatOutcome.LastMomentDodged: return CombatFactKind.LastMomentDodge;
            case ThreatOutcome.BloodAccepted: return CombatFactKind.BloodAccept;
            // Gard: savunuldu ama odul bandi disinda (CombatFact.IsNeutralDefense).
            case ThreatOutcome.Guarded: return CombatFactKind.Guarded;
            default: return CombatFactKind.None;
        }
    }

    // ───────────────────────── kacinma ─────────────────────────

    /// <summary>
    /// Oyuncu dokunulmazsa tehdit kacinilmis sayilir. Donen deger: hasar engellendi mi. Odul (olgu ve Dash perk bildirimi)
    /// yalniz ilk cozumde. V3 (tasarim 5): bu cagri gercek temas anidir; temas Dash'in sinirli dokunulmazlik penceresi
    /// icindeyse Perfect Dash (LastMomentDodge), baska dokunulmazlikla (perk, form, infaz) duz kacinma.
    /// </summary>
    public static bool TryDodge(PlayerController pc, int threatId, bool ranged, Object source)
    {
        if (pc == null || !pc.IsInvulnerable) return false;
        float now = CombatCore.Now;
        // S27: kitin yer degistirmesi (Ikiz Gecis) Dash ile ayni savunma sonucunu ve butceyi kullanir ama Dash zamanlamasi
        // degildir: son an sayilmaz (onceki Dash'in penceresinden sahte "SON AN" odulu dogmaz), olgu ayri isaretlenir.
        bool relocation = pc.IsRelocating && !pc.IsDashInvulnerable; // gercek Dash penceresi suruyorsa kacinma Dash'indir
        ThreatOutcome outcome = relocation ? ThreatOutcome.Dodged
            : ThreatLedger.DashContactOutcome(pc.DashInvulnerableFrom, pc.DashInvulnerableUntil, now);
        ThreatResolution res = CombatCore.Threats.Defend(threatId, outcome, now);
        if (!res.defended) return false;
        if (res.first)
        {
            EnemyBase enemy = source as EnemyBase;
            if (enemy == null && source is Component c) enemy = c.GetComponentInParent<EnemyBase>();
            // Kacinma odulu olgu yolundan (Dash perk'leri olgu abonesi).
            Publish(FactOf(res.outcome), threatId, 0f, enemy, relocation);
            if (res.outcome == ThreatOutcome.LastMomentDodged) Popup(pc.transform.position, "SON AN!");
        }
        return true;
    }

    /// <summary>
    /// Dash basladi: darbesi yakinda inecek acik tehditlerden, oyuncunun Dash basladigi anda GERCEKTEN alaninda oldugu
    /// (uyarinin erisimi ve yayi; ThreatLedger.InsideAttackArea) yakin dovus tehditleri son an adayi olur. Alani bilinmeyen
    /// ya da oyuncuyu zaten iskalayacak saldiri aday olmaz.
    /// </summary>
    public static void NotifyDashStarted(PlayerController pc)
    {
        if (pc == null) return;
        float now = CombatCore.Now;
        Vector2 p = pc.transform.position;
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        MarkAreaDashStarts(p, enemies);

        scratch.Clear();
        CombatCore.Threats.CollectImminent(now, LastMomentWindow, scratch);
        if (scratch.Count == 0) return;

        for (int i = 0; i < scratch.Count; i++)
        {
            ThreatRecord r = scratch[i];
            // Yalniz yakin dovus (bicakli) saldirilar: buyu/atis uyarisi tehdidi mermiyle ayrica gelir.
            if (r.info.isProjectile || !r.info.clashable) continue;
            EnemyBase owner = FindEnemy(enemies, r.info.ownerId);
            if (owner == null || owner.IsDying) continue;
            Vector2 o = owner.transform.position;
            if (!ThreatLedger.InsideAttackArea(o.x, o.y, r.areaAimX, r.areaAimY, r.areaReach, r.areaArcDegrees, p.x, p.y, AreaSlack))
                continue;
            nearMiss.Add(new NearMissCandidate { threatId = r.id, dashStart = now, owner = owner });
        }
        scratch.Clear();
    }

    /// <summary>
    /// Kacinma adaylarini cozer: saldiri etkin evresine girdi, darbe inip savurus bitti ve tehdit hala aciksa (oyuncuya hic
    /// degmedi), Dash gercek saldiri alanindan cikardi: V3 (tasarim 5) bu NORMAL kacinmadir (Dodged). Perfect Dash yalniz
    /// gercek temasin dokunulmazlik icinde karsilanmasidir (TryDodge). Etkin evreye hic girmeyen saldiri (gecikme, iptal)
    /// odul vermez. Ertelenmis takas darbelerini de pencere kapaninca uygular.
    /// </summary>
    public static void Tick(float now)
    {
        TickDeferred(now);
        for (int i = nearMiss.Count - 1; i >= 0; i--)
        {
            NearMissCandidate c = nearMiss[i];
            ThreatRecord r = CombatCore.Threats.Get(c.threatId);
            if (r == null || !r.IsOpen || c.owner == null || c.owner.IsDying) { nearMiss.RemoveAt(i); continue; }
            if (now < r.hitAt + 0.35f) continue;
            EnemyBladeSwing swing = c.owner.GetComponent<EnemyBladeSwing>();
            if (swing != null && swing.IsSwinging) continue;
            // Saldiri hic etkin evreye girmediyse bekle: ya sonra girer ya da tehdit kapanir (Sweep/iptal) ve aday duser.
            if (!ThreatLedger.SpatialMissResolvable(r)) continue;
            nearMiss.RemoveAt(i);
            ThreatResolution res = CombatCore.Threats.Defend(c.threatId, ThreatOutcome.Dodged, now);
            if (!res.first) continue;
            Publish(CombatFactKind.Dodge, c.threatId, 0f, c.owner);
        }
    }

    /// <summary>
    /// Dash basi: oyuncunun icinde durdugu acik ALAN tehditleri isaretlenir (dashStartedInside). Darbe inerken oyuncu
    /// disaridaysa ResolveAreaStrike kacinmayi cozer. Disarida duran ya da alani bilinmeyen tehdit isaretlenmez.
    /// </summary>
    private static void MarkAreaDashStarts(Vector2 p, IReadOnlyList<EnemyBase> enemies)
    {
        scratch.Clear();
        CombatCore.Threats.CollectOpen(scratch);
        for (int i = 0; i < scratch.Count; i++)
        {
            ThreatRecord r = scratch[i];
            if (r.info.weight != ThreatWeight.Area || r.info.isProjectile || r.dashStartedInside) continue;
            Vector2 o = Vector2.zero;
            if (!r.areaCircle)
            {
                EnemyBase owner = FindEnemy(enemies, r.info.ownerId);
                if (owner == null || owner.IsDying) continue;
                o = owner.transform.position;
            }
            if (ThreatLedger.InsideArea(r, o.x, o.y, p.x, p.y, AreaSlack)) r.dashStartedInside = true;
        }
        scratch.Clear();
    }

    /// <summary>
    /// Kesilen hamlenin ertelenmis takas darbesi birakilir (inceleme 5, madde 2): yalniz bu saldirganin bu kimlikli darbesi.
    /// Pencere kapaninca TickDeferred onu "birakildi" olarak kapatir (geri cagri false: vurus tepkisi yok).
    /// </summary>
    public static void DropDeferred(EnemyBase attacker, int threatId)
    {
        if (attacker == null || threatId <= 0) return;
        for (int i = 0; i < deferred.Count; i++)
            if (deferred[i].attacker == attacker && deferred[i].threatId == threatId)
                CombatCore.Threats.CancelDeferred(threatId);
    }

    private static EnemyBase FindEnemy(IReadOnlyList<EnemyBase> enemies, int ownerId)
    {
        if (enemies == null || ownerId == 0) return null;
        for (int i = 0; i < enemies.Count; i++)
            if (enemies[i] != null && EntityId(enemies[i]) == ownerId) return enemies[i];
        return null;
    }

    // ───────────────────────── hasar ─────────────────────────

    /// <summary>
    /// Savunulmamis tehdidin hasarini uygular. Kanli Kabul aciksa tehdit once karsilanir (odul bir kez), hasar azaltilmis
    /// olarak yine gelir. Tehdit zaten savunulduysa ya da hasar verdiyse false doner ve hasar uygulanmaz.
    /// </summary>
    public static bool ApplyHit(GameObject playerObject, int threatId, float damage, EnemyBase attacker)
    {
        return ApplyHit(playerObject, threatId, damage, attacker, Vector2.zero, null, out _);
    }

    /// <summary>
    /// ApplyHit; takas icin ertelenen darbede deferredHit true olur ve hasar HENUZ uygulanmamistir: "vurusum indi" tepkisi
    /// (sendeleme, isabet bayragi) onDeferredResolved(true) gelince verilmeli. Carpismayla birakilirsa onDeferredResolved(false).
    /// Hemen uygulanan darbede geri cagri cagrilmaz.
    /// </summary>
    public static bool ApplyHit(GameObject playerObject, int threatId, float damage, EnemyBase attacker,
        System.Action<bool> onDeferredResolved, out bool deferredHit)
    {
        return ApplyHit(playerObject, threatId, damage, attacker, Vector2.zero, onDeferredResolved, out deferredHit);
    }

    /// <summary>
    /// V3 (P2) ApplyHit: approach temasin oyuncuya gore geldigi yondur (oyuncudan kaynaga; yakin dovuste temas noktasi,
    /// mermide hizin tersi). Sifirsa saldirganin konumundan. Yonlu savunmalar hasardan ONCE karar verir:
    ///  - Kanli Kabul penceresi aciksa: sektor icindeki kabul edilebilir tehdit normal/Perfect kademede karsilanir
    ///    (HeroFormController.TryAcceptThreat); sektor disi korumaz.
    ///  - Gard / Kanli Durus tutuluyorsa: sektor icindeki gardlanabilir tehdit Guarded olur (odulsuz), gard tuketir;
    ///    Insan Gard'i hasari tamamen, Kanli Durus kismen engeller (PlayerActionDriver.TryGuardThreat).
    /// </summary>
    public static bool ApplyHit(GameObject playerObject, int threatId, float damage, EnemyBase attacker, Vector2 approach,
        System.Action<bool> onDeferredResolved, out bool deferredHit)
    {
        deferredHit = false;
        if (playerObject == null) return false;
        damage = OnseziSystem.AbsorbArea(playerObject, threatId, damage); // Onsezi: gorulen alan darbesini Kanli Kabul yutar
        LastAppliedThreatId = threatId;
        float now = CombatCore.Now;
        PlayerCombat combat = playerObject.GetComponent<PlayerCombat>();
        HeroFormController form = playerObject.GetComponent<HeroFormController>();
        Vector2 dir = ResolveApproach(playerObject, attacker, approach);

        bool bloodFirst = false;
        if (form != null && form.IsBloodAcceptActive)
        {
            bloodFirst = form.TryAcceptThreat(threatId, dir, damage, attacker);
        }
        else
        {
            PlayerActionDriver driver = playerObject.GetComponent<PlayerActionDriver>();
            if (driver != null && driver.IsGuarding)
                driver.TryGuardThreat(threatId, dir, damage, attacker);
        }

        if (!CombatCore.Threats.RegisterHit(threatId, now)) return false;

        // Takas (belge 7.5): bicakli darbe, oyuncunun bu saldirgana yonelmis islenmis vurusu cikmak uzereyken geldiyse
        // hasarin HICBIR yan etkisi (can, Tempo, Karsilik Gucu kaybi, hasar korumasi, hata olgulari) takas penceresi
        // kapanana kadar uygulanmaz. Arada gelen carpisma tehdidi Clashed yapar ve ertelenmis darbe birakilir.
        ThreatRecord rec = CombatCore.Threats.Get(threatId);
        if (combat != null && !bloodFirst && attacker != null && rec != null && rec.outcome == ThreatOutcome.Hit
            && combat.CanTakeHitNow)
        {
            bool committed = combat.TryGetCommittedStrike(attacker.transform.position, out float timeToImpact);
            if (CombatCore.Threats.ShouldDeferHit(rec, committed, timeToImpact))
            {
                rec.deferredDamage = Mathf.Max(0.0001f, damage);
                deferred.Add(new DeferredHit { threatId = threatId, player = playerObject, attacker = attacker, onResolved = onDeferredResolved });
                deferredHit = true;
                return true;
            }
        }

        DealThreatDamage(playerObject, combat, threatId, damage, bloodFirst, attacker, false);
        return true;
    }

    /// <summary>
    /// Temasin oyuncuya gore geldigi birim yon: verilen yaklasma, yoksa saldirganin konumu (eski yollar). Ikisi de yoksa
    /// sifir: yonlu savunma yonu bilinmeyen temasi sektor icinde sayar (veri eksikligi oyuncuyu cezalandirmaz).
    /// </summary>
    public static Vector2 ResolveApproach(GameObject playerObject, EnemyBase attacker, Vector2 approach)
    {
        if (approach.sqrMagnitude > 0.0001f) return approach.normalized;
        if (attacker != null && playerObject != null)
        {
            Vector2 d = (Vector2)attacker.transform.position - (Vector2)playerObject.transform.position;
            if (d.sqrMagnitude > 0.0001f) return d.normalized;
        }
        return Vector2.zero;
    }

    /// <summary>Darbenin kendisi: can/Tempo kaybi tehdide yazilir, gercek hasar alindiysa hata olgulari yayimlanir.</summary>
    private static bool DealThreatDamage(GameObject playerObject, PlayerCombat combat, int threatId, float damage, bool bloodFirst,
        EnemyBase attacker, bool deferredHit)
    {
        IDamageable damageable = playerObject.GetComponent<IDamageable>();
        bool hurt = true;
        if (combat != null)
        {
            float before = combat.CurrentHealth;
            float tempoBefore = TempoManager.Instance != null ? TempoManager.Instance.tempo : 0f;
            combat.TakeThreatDamage(damage, threatId, bloodFirst, attacker, deferredHit);
            float lost = Mathf.Max(0f, before - combat.CurrentHealth);
            hurt = lost > 0f;
            ThreatRecord r = CombatCore.Threats.Get(threatId);
            if (r != null)
            {
                r.damageTaken += lost;
                if (TempoManager.Instance != null) r.tempoLost += Mathf.Max(0f, tempoBefore - TempoManager.Instance.tempo);
            }
        }
        else if (damageable != null)
        {
            damageable.TakeDamage(damage);
        }

        // Hasar gercekten alindiysa (dokunulmazlik/carpisma korumasi yoksa) hemen onceki basarisiz savunmalar hata olgusudur.
        if (hurt)
            PublishMistakes(playerObject, threatId, attacker);
        return hurt;
    }

    /// <summary>Takas penceresi kapanan ertelenmis darbeler: tehdit hala Hit ise uygulanir, carpisildiysa birakilir.</summary>
    private static void TickDeferred(float now)
    {
        for (int i = deferred.Count - 1; i >= 0; i--)
        {
            DeferredHit h = deferred[i];
            PlayerCombat victim = h.player != null ? h.player.GetComponent<PlayerCombat>() : null;
            bool playerAlive = h.player != null && h.player.activeInHierarchy && (victim == null || !victim.IsDead);
            bool attackerAlive = h.attacker != null && !h.attacker.IsDying;
            ThreatLedger.DeferredVerdict v = CombatCore.Threats.CheckDeferred(h.threatId, now, playerAlive, attackerAlive);
            if (v == ThreatLedger.DeferredVerdict.Wait) continue;
            deferred.RemoveAt(i);
            ThreatRecord r = CombatCore.Threats.Get(h.threatId);
            float damage = r != null ? r.deferredDamage : 0f;
            if (r != null) r.deferredDamage = 0f;
            if (v != ThreatLedger.DeferredVerdict.Apply || h.player == null)
            {
                InvokeDeferred(h, false);
                continue;
            }
            bool hurt = DealThreatDamage(h.player, victim, h.threatId, damage, false, h.attacker, true);
            InvokeDeferred(h, hurt);
        }
    }

    private static void InvokeDeferred(DeferredHit h, bool landed)
    {
        if (h.onResolved == null) return;
        try { h.onResolved(landed); }
        catch (System.Exception e) { Debug.LogException(e); }
    }

    /// <summary>Hasar aldiktan sonra: hemen once denenmis ama tutmamis savunmalar hata olgusu olur (pencere basina bir kez).</summary>
    private static void PublishMistakes(GameObject playerObject, int threatId, EnemyBase attacker)
    {
        float now = CombatCore.Now;
        long root = RootOf(threatId);

        ParrySystem parry = playerObject.GetComponent<ParrySystem>();
        if (parry != null && parry.ConsumeEmptyWindowMistake(now, MistakeWindow) && CombatCore.Facts.TryConsume(root, "parryFailed"))
            Publish(CombatFactKind.ParryFailed, threatId, 0f, attacker);

        PlayerController pc = playerObject.GetComponent<PlayerController>();
        if (pc != null && pc.GetTimeSinceDodgeStart() <= MistakeWindow && CombatCore.Facts.TryConsume(root, "dodgeFailed"))
            Publish(CombatFactKind.DodgeFailed, threatId, 0f, attacker);

        HeroFormController form = playerObject.GetComponent<HeroFormController>();
        if (form != null && form.ConsumeEmptyBloodAcceptMistake(now, MistakeWindow) && CombatCore.Facts.TryConsume(root, "bloodFailed"))
            Publish(CombatFactKind.BloodAcceptFailed, threatId, 0f, attacker);
    }

    /// <summary>Takas carpismasi: ayni karede islenmis darbenin can ve Tempo kaybini geri verir.</summary>
    public static void RefundTrade(ThreatRecord r, PlayerCombat victim)
    {
        if (r == null) return;
        if (victim != null && r.damageTaken > 0f) victim.RefundClashedDamage(r.damageTaken);
        if (TempoManager.Instance != null && r.tempoLost > 0f)
            TempoManager.Instance.SetTempoImmediate(TempoManager.Instance.tempo + r.tempoLost, false);
        r.damageTaken = 0f;
        r.tempoLost = 0f;
    }

    private static void Popup(Vector3 at, string text)
    {
        CombatCallout.ShowDynamic(CalloutCatalog.ThreatPrefix, at + Vector3.up * 1.2f, text, new Color32(0xC9, 0xCE, 0xD6, 0xFF));
    }
}
