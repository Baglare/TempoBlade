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
    /// <summary>Cozulmus bir dogrudan-vurus tehdidinin ayni saldiri sayildigi sure (govde temasi her karede yeni odul vermesin).</summary>
    public const float DirectHitReuseSeconds = 0.35f;

    private static readonly List<ThreatRecord> scratch = new List<ThreatRecord>();

    private struct NearMissCandidate
    {
        public int threatId;
        public float dashStart;
        public EnemyBase owner;
    }

    private static readonly List<NearMissCandidate> nearMiss = new List<NearMissCandidate>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        nearMiss.Clear();
        scratch.Clear();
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
        switch (enemy.CombatClass)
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
            isProjectile = false
        };
        int id = CombatCore.Threats.Issue(info, now, now + Mathf.Max(0f, secondsUntilHit));
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r != null) r.rootId = CombatCore.Facts.NewRoot();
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
            isProjectile = true
        };
        int id = CombatCore.Threats.Issue(info, now, now + Mathf.Max(0f, etaSeconds));
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r != null) r.rootId = CombatCore.Facts.NewRoot();
        return id;
    }

    /// <summary>Mermiden oyuncuya tahmini varis suresi (sn); oyuncu bulunamazsa 1 sn.</summary>
    public static float EstimateEta(Vector2 from, float speed)
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null || speed <= 0.01f) return 1f;
        return Mathf.Clamp(Vector2.Distance(from, player.transform.position) / speed, 0f, 4f);
    }

    /// <summary>Yakin dovus temasinda kullanilacak kimlik: verilen kimlik canliysa o, yoksa saldiranin guncel/yeni tehdidi.</summary>
    public static int ResolveMeleeId(EnemyBase attacker, int hint, bool unparryable)
    {
        int id;
        if (hint > 0 && CombatCore.Threats.IsLive(hint)) id = hint;
        else if (attacker != null) id = attacker.AcquireThreatForDirectHit(unparryable);
        else id = 0;
        if (unparryable) MarkUnparryable(id);
        return id;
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
    public static void Publish(CombatFactKind kind, int threatId, float magnitude = 0f, object subject = null)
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
        CombatCore.Publish(kind, root, magnitude, threatId, enemyId, q, subject);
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
            default: return CombatFactKind.None;
        }
    }

    // ───────────────────────── kacinma ─────────────────────────

    /// <summary>
    /// Oyuncu dokunulmazsa tehdit kacinilmis sayilir. Donen deger: hasar engellendi mi. Odul (olgu ve Dash perk bildirimi)
    /// yalniz ilk cozumde.
    /// </summary>
    public static bool TryDodge(PlayerController pc, int threatId, bool ranged, Object source)
    {
        if (pc == null || !pc.IsInvulnerable) return false;
        float now = CombatCore.Now;
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        float hitAt = r != null ? r.hitAt : now;
        ThreatOutcome outcome = pc.IsDashDodgeRecent
            ? ThreatLedger.DodgeOutcome(pc.LastDodgeStartTime, hitAt, LastMomentWindow)
            : ThreatOutcome.Dodged;
        ThreatResolution res = CombatCore.Threats.Defend(threatId, outcome, now);
        if (!res.defended) return false;
        if (res.first)
        {
            EnemyBase enemy = source as EnemyBase;
            if (enemy == null && source is Component c) enemy = c.GetComponentInParent<EnemyBase>();
            Publish(FactOf(res.outcome), threatId, 0f, enemy);
            DashPerkController perks = pc.GetComponent<DashPerkController>();
            if (perks != null)
            {
                if (ranged) perks.NotifyProjectileDodged(source);
                else perks.NotifyMeleeDodged(source);
            }
            if (res.outcome == ThreatOutcome.LastMomentDodged) Popup(pc.transform.position, "SON AN!");
        }
        return true;
    }

    /// <summary>Dash basladi: darbesi yakinda inecek, yakindaki dusmanlarin acik tehditleri son an adayi olur.</summary>
    public static void NotifyDashStarted(PlayerController pc)
    {
        if (pc == null) return;
        float now = CombatCore.Now;
        scratch.Clear();
        CombatCore.Threats.CollectImminent(now, LastMomentWindow, scratch);
        if (scratch.Count == 0) return;

        float radiusSq = LastMomentRadius * LastMomentRadius;
        Vector2 p = pc.transform.position;
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < scratch.Count; i++)
        {
            ThreatRecord r = scratch[i];
            // Yalniz yakin dovus (bicakli) saldirilar: buyu/atis uyarisi tehdidi mermiyle ayrica gelir.
            if (r.info.isProjectile || !r.info.clashable) continue;
            EnemyBase owner = FindEnemy(enemies, r.info.ownerId);
            if (owner == null || owner.IsDying) continue;
            if (((Vector2)owner.transform.position - p).sqrMagnitude > radiusSq) continue;
            nearMiss.Add(new NearMissCandidate { threatId = r.id, dashStart = now, owner = owner });
        }
        scratch.Clear();
    }

    /// <summary>
    /// Son an adaylarini cozer: darbe inip savurus bittiyse ve tehdit hala aciksa (oyuncuya hic degmedi),
    /// gercek bir son an kacinmasidir. Darbe degdiyse tehdit zaten cozulmustur (dokunulmazlik ya da hasar).
    /// </summary>
    public static void Tick(float now)
    {
        for (int i = nearMiss.Count - 1; i >= 0; i--)
        {
            NearMissCandidate c = nearMiss[i];
            ThreatRecord r = CombatCore.Threats.Get(c.threatId);
            if (r == null || !r.IsOpen || c.owner == null || c.owner.IsDying) { nearMiss.RemoveAt(i); continue; }
            if (now < r.hitAt + 0.35f) continue;
            EnemyBladeSwing swing = c.owner.GetComponent<EnemyBladeSwing>();
            if (swing != null && swing.IsSwinging) continue;
            nearMiss.RemoveAt(i);
            ThreatResolution res = CombatCore.Threats.Defend(c.threatId, ThreatOutcome.LastMomentDodged, now);
            if (!res.first) continue;
            Publish(CombatFactKind.LastMomentDodge, c.threatId, 0f, c.owner);
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) Popup(player.transform.position, "SON AN!");
        }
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
        if (playerObject == null) return false;
        float now = CombatCore.Now;
        PlayerCombat combat = playerObject.GetComponent<PlayerCombat>();
        HeroFormController form = playerObject.GetComponent<HeroFormController>();

        bool bloodFirst = false;
        if (form != null && form.IsBloodAcceptActive)
        {
            ThreatResolution res = CombatCore.Threats.Defend(threatId, ThreatOutcome.BloodAccepted, now);
            bloodFirst = res.first;
        }

        if (!CombatCore.Threats.RegisterHit(threatId, now)) return false;

        IDamageable damageable = playerObject.GetComponent<IDamageable>();
        bool hurt = true;
        if (combat != null)
        {
            float before = combat.CurrentHealth;
            float tempoBefore = TempoManager.Instance != null ? TempoManager.Instance.tempo : 0f;
            combat.TakeThreatDamage(damage, threatId, bloodFirst, attacker);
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
        return true;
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
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(at + Vector3.up * 1.2f, text, new Color32(0xC9, 0xCE, 0xD6, 0xFF), 6.5f);
    }
}
