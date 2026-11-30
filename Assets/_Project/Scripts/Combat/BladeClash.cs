using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Kilic carpismasi (Clash V3, tasarim 4.3): fiziksel ustunluk. Parry rakibin saldirisini saptirir; Clash rakibin gucune
/// dogrudan karsi koyar. Clash YALNIZ iki gercek saldiri bicaginin etkin (darbe) evrelerinde gercekten temas etmesiyle olur
/// (BladeSweep.TryBladeContact -> Resolve -> Apply). V2'nin erken (govdeye vurus + uyari), takas (koni + bekleyen vurus) ve
/// zincir durusu (temassiz otomatik Clash) yollari kaldirildi; ayni karede iki bicak sirasi ThreatBridge'in takas ertelemesiyle
/// cozulur (darbe birkac kare bekler, bu arada gercek bicak temasi olursa Clash kazanir).
/// Sonuc ClashMath.ResolveV3: oyuncu gucu (silah agirligi, hafif/agir adim, Tempo, Vurgu, tuketilen Karsilik Gucu, form,
/// zamanlama) / rakip gucu (tehdidin clashPower'i), temas acisi ustunlugu, rakip dengesi ve rakibe ozgu momentumla
/// (ClashMomentumLedger) kaydirilir. Bes bant:
///  - Ezici zafer: buyuk denge hasari (gard kirma), rakibin saldirisi/zinciri fiziksel olarak kesilir (zirh reddedemez).
///  - Zafer: rakip geri savrulur ve sarsilir, oyuncunun savurusu surer.
///  - Dengeli: iki silah geri savrulur; oyuncunun saldiri seridi kesilir, kisa kilic kilidi disinda yeni hamle yasal.
///  - Yenilgi: oyuncu geri teper, ActionRules.punishClashLost zorunlu kilidi; rakibin bicagi surer (karsi darbe riski).
///  - Ezici yenilgi: agir geri tepme, punishClashCrushed (Parry/Dash dahil kilitli), rakibin darbesi hemen iner.
/// Momentum etkileri: lehine momentumu olan kazanan tarafin denge hasari, geri savurmasi ve rakibe verdigi sarsilma/ceza
/// suresi uzar (oyuncunun ceza kilidi momentumla kisalmaz). Clash sirasinda genel dokunulmazlik yok: yalniz carpisilan
/// rakibin kendi vurusu kisa sure hasar vermez (diger dusmanlar sirf Clash yasaniyor diye durmaz).
/// Odul (Tempo, Karsilik Gucu, Olcu C notasi, Nabiz) dogrudan verilmez: tehdit defteri tek cozum, olgu yolu tek odul.
/// </summary>
public static class BladeClash
{
    public enum ClashCheck
    {
        /// <summary>Carpisma kosulu yok; normal savunma/hasar akisi devam eder.</summary>
        None = 0,
        /// <summary>Carpisma oldu ve dusman saldirisi durdu (Ezici/Kazanma/Dengeli).</summary>
        Clashed = 1,
        /// <summary>Carpisma oldu ama oyuncu kaybetti (yenilgi ya da ezici yenilgi).</summary>
        Lost = 2,
    }

    public static float EnemyStagger = 0.5f;
    /// <summary>Eski sabit Tempo kazanci; artik kullanilmaz (Tempo Savunma Butcesinden gelir). Gelistirici ayari icin korunur.</summary>
    public static float TempoGain = 15f;
    /// <summary>
    /// Emekli: eski "gard kirma isareti" (1000 denge hasari). Artik hicbir yol okumaz; gard kirma EnemyDamagePayload.breaksGuard
    /// bayragidir. Gelistirici ayari (DevCodeParams) kayitlari bozulmasin diye alan korunur.
    /// </summary>
    public static float StabilityDamage = 1000f;
    /// <summary>Kazanma bandinda denge hasarinin Ezici'ye orani.</summary>
    public static float WonStabilityFraction = 0.35f;
    /// <summary>Eski sabit karsi saldiri bonusu; artik Karsilik Gucu olgudan gelir. Gelistirici ayari icin korunur.</summary>
    public static float RiposteBonus = 0.75f;

    /// <summary>Son cozulen carpismanin sonucu (gorsel/ses dinleyicileri icin).</summary>
    public static ClashBand LastBand { get; private set; } = ClashBand.Won;

    /// <summary>Zamanlama penceresi: dusman darbesinin inis anina (hitAt) uzaklik bununla olculur. Tempo yukseldikce daralir.</summary>
    public static float EarlyWindow(TempoManager.TempoTier tier) => tier switch
    {
        TempoManager.TempoTier.T3 => 0.07f,
        TempoManager.TempoTier.T2 => 0.10f,
        TempoManager.TempoTier.T1 => 0.13f,
        _ => 0.16f
    };

    private static TempoManager.TempoTier CurrentTier =>
        TempoManager.Instance != null ? TempoManager.Instance.CurrentTier : TempoManager.TempoTier.T0;

    public static float EnemyPush = 0.9f;
    public static float PlayerPush = 4f;
    /// <summary>Oyuncunun carpisma geri savrulmasi: perk carpaniyla (ClashPushbackMult; alt sinir PerkStatTable).</summary>
    private static float PlayerPushScaled => PlayerPush * PerkStats.Get(PerkStat.ClashPushbackMult);

    /// <summary>Kazanma/Ezici bandinda denge hasari carpani: perk (P05 Celigin Sesi) eki.</summary>
    private static float PerkBalanceMultiplier => 1f + PerkStats.Get(PerkStat.DefenseBalanceDamageAdd);

    /// <summary>Carpismadan sonra carpisilan RAKIBIN vurusuna karsi korunma suresi (sn). Yalniz o rakip; baskasi degil.</summary>
    public static float ClashGuardSeconds = 0.6f;
    /// <summary>Emekli (V3 P5): Clash sirasinda genel dokunulmazlik yok. Gelistirici ayari kayitlari icin korunur.</summary>
    public static float ClashImmunitySeconds = 0f;
    // Dusman basina koruma: carpisilan rakibin ayni vurusu/zincir adimi hemen hasar vermesin (iki katilimcinin kendi sonucu).
    private static readonly System.Collections.Generic.Dictionary<EnemyBase, float> guardedUntil =
        new System.Collections.Generic.Dictionary<EnemyBase, float>();

    /// <summary>Bu saldirgan az once oyuncuyla carpisti mi (vurusu hasar vermez). Saldirgan bilinmiyorsa false (genel koruma yok).</summary>
    public static bool IsProtectedFrom(EnemyBase attacker)
    {
        if (attacker == null) return false;
        return guardedUntil.TryGetValue(attacker, out float until) && Time.time < until;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetGuards()
    {
        guardedUntil.Clear();
        OnClash = null;
        OnClashResolved = null;
    }

    // Emekli (V3 P5): V2 "carpisma durusu" zinciri temassiz gelen vuruslari otomatik carpisiyordu. Zincir artik oyuncunun
    // gercekten yaptigi ardisik saldirilardan (ClashMomentumLedger) sayilir. Gelistirici ayari kayitlari icin alanlar korunur.
    public static float ChainBaseWindow = 0.35f;
    public static float ChainExtend = 0.2f;
    public static float ChainMaxDuration = 1.4f;

    /// <summary>Carpisma oldu ve dusman saldirisi durdu (Ezici/Kazanma/Dengeli): (oyuncu, dusman, temas noktasi).</summary>
    public static event Action<GameObject, EnemyBase, Vector2> OnClash;
    /// <summary>Her carpisma cozumu, yenilgiler dahil; sonuc bandiyla (oyuncu, dusman, nokta, band).</summary>
    public static event Action<GameObject, EnemyBase, Vector2, ClashBand> OnClashResolved;

    /// <summary>
    /// Oyuncu saldirisi ile karsi bicak temasi (tek Clash tetigi). Iki bicak da gercek savurusta olmali: oyuncu bicagi canli,
    /// taahhut edilmis bir saldiriya ait (PlayerCombat.HasLiveStrike), rakip bicagi etkin savurusta. Carpisma olduysa (yenilgi
    /// dahil) true.
    /// </summary>
    public static bool Resolve(BladeSweep playerSweep, BladeSweep other, Vector2 point)
    {
        if (playerSweep == null || other == null || !playerSweep.IsActive || !other.IsActive) return false;
        GameObject owner = other.Owner;
        EnemyBase enemy = owner != null ? owner.GetComponent<EnemyBase>() : null;
        if (enemy == null || enemy.IsDying) return false;
        PlayerCombat combat = playerSweep.Owner != null ? playerSweep.Owner.GetComponent<PlayerCombat>() : null;
        if (combat != null && !combat.HasLiveStrike(playerSweep)) return false;
        int id = other.threatId > 0 ? other.threatId : enemy.AcquireThreatForDirectHit(other.unparryable);
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r != null && !r.info.clashable) return false;
        // Bicak-bicak temasi dusman savurusu sirasinda olur: darbe anindan (hitAt) uzaklik pencerenin genis hali ile olculur.
        float window = Mathf.Max(EarlyWindow(CurrentTier), 0.25f);
        float timing = r != null ? ClashMath.Timing01(CombatCore.Now - r.hitAt, window) : 0.5f;
        Vector2 pv = playerSweep.TipMotionOrTangent, pb = playerSweep.BladeDirection;
        Vector2 ev = other.TipMotionOrTangent, eb = other.BladeDirection;
        float angle = ClashMath.AngleAdvantage(pv.x, pv.y, pb.x, pb.y, ev.x, ev.y, eb.x, eb.y);
        return Apply(playerSweep.Owner, playerSweep, other, enemy, point, id, timing, angle, out _);
    }

    /// <summary>Oyuncunun carpisma gucu (PlayerCombat yoksa normal bir kilic).</summary>
    private static float PlayerPowerOf(GameObject player, float timing01)
    {
        var combat = player != null ? player.GetComponent<PlayerCombat>() : null;
        if (combat != null) return combat.ComputeClashPower(timing01);
        return ClashMath.PlayerPower(CombatCore.Rules.clash, 1f, false, false, (int)CurrentTier, false, timing01, 1f);
    }

    /// <summary>Rakibin dengesi 0..1 (denge sayaci yoksa bilinmiyor: tam sayilir).</summary>
    private static bool TryBalanceOf(EnemyBase enemy, out float balance01)
    {
        balance01 = 1f;
        EnemyDefenseController def = enemy != null ? enemy.Defense : null;
        if (def == null || def.MaxStability <= 0f) return false;
        balance01 = Mathf.Clamp01(def.CurrentStability / def.MaxStability);
        return true;
    }

    /// <summary>
    /// Butun carpismalarin tek cozumu. Donen deger: carpisma gerceklesti mi (yenilgi dahil). Tehdit zaten baska bir
    /// savunmayla cozulduyse ya da carpisilamazsa false.
    /// </summary>
    private static bool Apply(GameObject player, BladeSweep playerSweep, BladeSweep enemySweep, EnemyBase enemy, Vector2 point,
        int threatId, float timing01, float angleAdvantage, out ClashBand band)
    {
        band = ClashBand.Lost;
        if (player == null || enemy == null) return false;
        // Olu oyuncu carpismaz (gecikmeli yok edilen oyuncunun kalan savurusu odul/olgu uretmesin).
        PlayerCombat combat = player.GetComponent<PlayerCombat>();
        if (combat != null && combat.IsDead) return false;
        float now = CombatCore.Now;
        ThreatLedger threats = CombatCore.Threats;
        ThreatRecord record = threats.Get(threatId);

        // Tehdit Parry/kacinmayla zaten karsilandiysa carpisma yok (ikinci odul yok). Takas penceresi disinda hasar
        // vermis tehdit de carpisilamaz (gecikmis temas).
        if (record != null && !record.IsOpen)
        {
            bool tradeGrace = record.outcome == ThreatOutcome.Hit && now - record.resolvedAt <= threats.tradeGraceSeconds;
            if (!tradeGrace) return false;
        }

        CombatCoreRules rules = CombatCore.Rules;
        ClashMomentumLedger ledger = CombatCore.Momentum;
        int enemyId = ThreatBridge.EntityId(enemy);
        float momentum = ledger != null ? ledger.Value(enemyId, now) : 0f;
        float playerPower = PlayerPowerOf(player, timing01);
        float enemyPower = record != null && record.info.clashPower > 0f ? record.info.clashPower : 1f;
        bool hasBalance = TryBalanceOf(enemy, out float balance01);
        ClashResolution res = ClashMath.ResolveV3(rules.clash, rules.clashMomentum, new ClashInput
        {
            playerPower = playerPower,
            enemyPower = enemyPower,
            angleAdvantage = angleAdvantage,
            enemyBalance01 = balance01,
            hasEnemyBalance = hasBalance,
            momentum = momentum
        });
        band = res.band;
        LastBand = band;
        long playerRoot = combat != null ? combat.LiveAttackRoot : 0;

        Vector2 playerPos = player.transform.position;
        Vector2 away = (Vector2)enemy.transform.position - playerPos;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.right;
        var controller = player.GetComponent<PlayerController>();

        if (ClashMath.IsLoss(band))
        {
            ApplyLoss(player, playerSweep, enemySweep, enemy, point, threatId, record, away, combat, controller, band, res.ratio,
                momentum, playerRoot, enemyId, now);
            PerkHooks.ClashResolved(player, enemy, band);
            OnClashResolved?.Invoke(player, enemy, point, band);
            return true;
        }

        bool wasHit = record != null && record.outcome == ThreatOutcome.Hit;
        ThreatResolution tr = threats.Defend(threatId, ThreatOutcome.Clashed, now);
        if (!tr.defended) return false;
        if (wasHit && tr.first) ThreatBridge.RefundTrade(record, combat);

        // Dusmanin saldirisi biter. Oyuncunun savurusu Ezici/Kazanma'da SURER (ayni vurusla ikinci bir dusmanla da
        // carpisabilsin); yalnizca carpisilan dusmanin govdesine bu savurusta hasar gitmez.
        if (enemySweep != null) enemySweep.End();
        if (playerSweep != null) playerSweep.IgnoreOwner(enemy.gameObject);
        foreach (EnemyBladeSwing swing in enemy.GetComponentsInChildren<EnemyBladeSwing>(true))
            swing.Cancel();
        // Yalniz carpisilan rakip: genel dokunulmazlik yok (V3 P5).
        if (guardedUntil.Count > 64) guardedUntil.Clear(); // yok edilmis dusman kayitlari birikmesin
        guardedUntil[enemy] = Time.time + ClashGuardSeconds;
        if (combat != null) combat.NotifyBladeClash(); // kombo/tempo bos savurma cezasi yok

        // Ayni tehdit ikinci kez carpisildi (iki bicak ayni karede): fiziksel sonuc yeter, odul, momentum ve efekt tekrarlanmaz.
        if (!tr.first)
        {
            OnClashResolved?.Invoke(player, enemy, point, band);
            return true;
        }

        ClashMomentumStep step = ledger != null ? ledger.RecordClash(enemyId, band, res.ratio, playerRoot, now) : default;
        int chain = step.chain;
        bool chained = chain > 1;
        // Lehine momentum (carpismadan onceki) kazananin etkisini buyutur.
        float lead = ledger != null ? ledger.EffectScale(momentum, true) : 1f;
        HeroFormProfile form = HeroFormTuning.Active;
        string label;
        Color labelColor;

        switch (band)
        {
            case ClashBand.Overwhelm:
            {
                // Gard kirma: buyuk denge hasari. Form: Iblis carpismasi ayrica can hasari verir ve daha cok savurur.
                float formHealth = form.clashHealthDamageMultiplier > 0f && combat != null
                    ? combat.GetFormBaseHitDamage() * form.clashHealthDamageMultiplier : 0f;
                // F3: ezici carpisma gard sayacini kirar (gardsiz hedefte azami dengenin orani; eski 1000 sabiti yerine).
                DamageEnemy(enemy, player, away, formHealth, true,
                    Mathf.Max(0f, Mathf.Max(0f, form.clashStabilityMultiplier) * PerkBalanceMultiplier * lead - 1f) * 0.3f);
                // Rakibin uygun saldirisi / zinciri fiziksel olarak kesilir (super zirh bu sersemlemeyi reddedemez).
                float stun = EnemyStagger * lead;
                if (enemy is EnemyBrain brain) brain.ApplyClashChainCut(stun, 0.15f);
                else enemy.Stun(stun);
                ClashSlide.Push(enemy.transform, away * EnemyPush * lead * Mathf.Max(0f, form.clashPushMultiplier), 0.16f);
                // Kazanan oyuncu kilitlenmez: yalniz kucuk geri itme (sendeleme suresi yok).
                controller?.ApplyExternalStagger(0f, -away * PlayerPushScaled * 0.5f, false);
                label = chained ? $"EZİCİ x{chain}!" : "EZİCİ ÇARPIŞMA!";
                labelColor = TempoUITheme.Violet;
                break;
            }
            case ClashBand.Won:
            {
                float formHealth = form.clashHealthDamageMultiplier > 0f && combat != null
                    ? combat.GetFormBaseHitDamage() * form.clashHealthDamageMultiplier * 0.5f : 0f;
                DamageEnemy(enemy, player, away, formHealth, false,
                    CombatRules.Asset.clashWonFraction * Mathf.Max(0f, form.clashStabilityMultiplier) * PerkBalanceMultiplier * lead);
                enemy.Stun(EnemyStagger * 0.6f * lead);
                ClashSlide.Push(enemy.transform, away * EnemyPush * 0.6f * lead * Mathf.Max(0f, form.clashPushMultiplier), 0.14f);
                controller?.ApplyExternalStagger(0f, -away * PlayerPushScaled * 0.6f, false);
                label = chained ? $"ÇARPIŞMA x{chain}!" : "ÇARPIŞMA!";
                labelColor = chained ? TempoUITheme.VioletSoft : TempoUITheme.Cyan;
                break;
            }
            default: // Even
            {
                // Iki silah da geri savrulur: dusman kisa sarsilir; oyuncunun saldiri seridi kesilir, kilic kisa sure saldiramaz,
                // Parry/Gard/Dash hemen yasal (tasarim 4.3 "yasal yeni hamle firsati").
                enemy.Stun(0.15f);
                ClashSlide.Push(enemy.transform, away * EnemyPush * 0.35f, 0.12f);
                if (combat != null) combat.RecoilFromEvenClash(ThreatBridge.RootOf(threatId));
                else if (playerSweep != null) playerSweep.End();
                controller?.ApplyExternalStagger(0f, -away * PlayerPushScaled * 0.6f, false);
                label = chained ? $"DENGE x{chain}" : "DENGE!";
                labelColor = TempoUITheme.TextDim;
                break;
            }
        }

        // Odul: tek olgu (Tempo butcesi, Karsilik Gucu, Olcu C, Nabiz aboneleri dinler). Buyukluk: kaydirilmis guc orani.
        ThreatBridge.Publish(ClashMath.FactOf(band), threatId, res.ratio, enemy);
        // Zincir: ayni rakiple oyuncunun gercek ardisik saldirilari (otomatik sekans yok).
        if (chained) ThreatBridge.Publish(CombatFactKind.ChainSustained, threatId, chain, enemy);

        // Duraklama, sarsinti ve kamera tepkisi ImpactDirector'dadir: Clash olgusu bandini tasir.
        AudioManager.Play(AudioEventId.PlayerParry, player, point); // bant basina ayri Clash sesi yeni ses varligi ister (dalga kapsami disi)
        BladeClashSpark.Spawn(point, away);
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText((Vector3)point + Vector3.up * 0.9f, label, labelColor, chained ? 8f : 7f);

        PerkHooks.ClashResolved(player, enemy, band);

        OnClash?.Invoke(player, enemy, point);
        OnClashResolved?.Invoke(player, enemy, point, band);
        return true;
    }

    /// <summary>Carpisma etkisi (F3): gard kirma ve/veya azami gard/denge oraninda hasar; kirilma olgusunu savunma denetleyicisi yayimlar.</summary>
    private static void DamageEnemy(EnemyBase enemy, GameObject player, Vector2 away, float health, bool breaksGuard, float fractionOfMax)
    {
        enemy.TakeDamage(new EnemyDamagePayload
        {
            healthDamage = health,
            stabilityDamage = 0f,
            breaksGuard = breaksGuard,
            stabilityFractionOfMax = Mathf.Clamp01(fractionOfMax),
            isClash = true,
            hasExplicitStabilityDamage = true,
            damageSource = EnemyDamageSource.PlayerAttack,
            hitDirection = away,
            instigator = player
        });
    }

    /// <summary>
    /// Yenilgi ve ezici yenilgi: oyuncunun vurusu geri teper, zorunlu ceza kilidi (ActionRules.punishClashLost / Crushed;
    /// rakip lehine momentum kilidi uzatir, kisaltmaz), ClashLost / ClashCrushed olgusu tehdit basina bir kez. Yenilgide rakibin
    /// bicagi surer (karsi darbe riski); ezici yenilgide bilinen darbe hemen iner.
    /// </summary>
    private static void ApplyLoss(GameObject player, BladeSweep playerSweep, BladeSweep enemySweep, EnemyBase enemy, Vector2 point,
        int threatId, ThreatRecord record, Vector2 away, PlayerCombat combat, PlayerController controller, ClashBand band,
        float ratio, float momentum, long playerRoot, int enemyId, float now)
    {
        bool crushed = band == ClashBand.Crushed;
        ClashMomentumLedger ledger = CombatCore.Momentum;
        float enemyLead = ledger != null ? ledger.EffectScale(momentum, false) : 1f;
        ActionRules ar = CombatCore.Actions.Rules;
        PunishProfile profile = (crushed ? ar.punishClashCrushed : ar.punishClashLost).Scaled(enemyLead);
        Vector2 rebound = -away * PlayerPushScaled * (crushed ? 1.25f : 0.9f) * enemyLead;
        long source = ThreatBridge.RootOf(threatId);

        if (combat != null) combat.ApplyClashLossPunish(profile, source, rebound, crushed);
        else
        {
            if (playerSweep != null) playerSweep.End();
            controller?.ApplyExternalStagger(0f, rebound, false);
        }
        if (playerSweep != null) playerSweep.IgnoreOwner(enemy.gameObject);

        // Olgu ve momentum tehdit basina bir kez (iki bicak ayni karede ikinci kez temas edebilir).
        if (CombatCore.Facts.TryConsume(source, "clashLost"))
        {
            if (ledger != null) ledger.RecordClash(enemyId, band, ratio, playerRoot, now);
            ThreatBridge.Publish(ClashMath.FactOf(band), threatId, ratio, enemy);
        }

        // Ezici yenilgi: rakibin bicagi oyuncuya ulasti sayilir, bilinen hasar hemen uygulanir. Yenilgide bicak kendi temasiyla
        // (EnemyPlayerHitUtility) iner ya da iskalar: savunma kilitliyken karsi darbe riski.
        if (crushed && enemySweep != null && record != null && record.damage > 0f && record.IsOpen)
        {
            enemySweep.End();
            ThreatBridge.ApplyHit(player, threatId, record.damage, enemy);
        }

        AudioManager.Play(AudioEventId.PlayerParry, player, point); // ayri kayip sesi yeni ses varligi ister (dalga kapsami disi)
        BladeClashSpark.Spawn(point, -away);
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText((Vector3)point + Vector3.up * 0.9f, crushed ? "EZİLDİN!" : "GERİ TEPİLDİ",
                crushed ? new Color(1f, 0.35f, 0.3f) : TempoUITheme.TextDim, crushed ? 7f : 6f);
    }
}

/// <summary>Bir nesneyi kisa surede yumusakca kaydirir (isinlamadan geri itme). Kendini yok eder.</summary>
public class ClashSlide : MonoBehaviour
{
    public static void Push(Transform target, Vector2 offset, float seconds)
    {
        if (target == null) return;
        var s = target.gameObject.AddComponent<ClashSlide>();
        s.StartCoroutine(s.Run(offset, seconds));
    }

    private IEnumerator Run(Vector2 offset, float seconds)
    {
        float t = 0f;
        Vector2 done = Vector2.zero;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / seconds), 3f); // hizli baslar, yavaslar
            Vector2 target = offset * k;
            transform.position += (Vector3)(target - done);
            done = target;
            yield return null;
        }
        Destroy(this);
    }
}

/// <summary>
/// Carpisma efekti: beyaz parlama, genisleyen sok dalgasi halkasi, capraz iki kilic izi (X)
/// ve bicaklara dik yonde sacilan mor/cyan/beyaz kivilcimlar. Vurus duraklamasinda da akar.
/// </summary>
public class BladeClashSpark : MonoBehaviour
{
    private const int Count = 18;
    private const float Life = 0.42f;

    private Transform[] sparks;
    private SpriteRenderer[] sparkRenderers;
    private Vector2[] velocities;
    private SpriteRenderer flash;
    private SpriteRenderer ring;
    private SpriteRenderer[] slashes;
    private float age;

    private static Sprite pixel;
    private static Sprite ringSprite;

    /// <summary>Celik Yankisi: yalnizca genis bir sok dalgasi halkasi.</summary>
    public static void SpawnEcho(Vector2 point, float radius)
    {
        var go = new GameObject("BladeClashEcho");
        go.transform.position = new Vector3(point.x, point.y, 0f);
        var fx = go.AddComponent<BladeClashSpark>();
        fx.echoOnly = true;
        fx.echoRadius = radius;
        fx.Build(Vector2.right);
    }

    private bool echoOnly;
    private float echoRadius = 3.4f;

    public static void Spawn(Vector2 point, Vector2 bias)
    {
        var go = new GameObject("BladeClashSpark");
        go.transform.position = new Vector3(point.x, point.y, 0f);
        go.AddComponent<BladeClashSpark>().Build(bias);
    }

    private SpriteRenderer NewRenderer(string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name, typeof(SpriteRenderer));
        go.transform.SetParent(transform, false);
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        int layer = SortingLayer.NameToID("CharacterVFX");
        if (SortingLayer.IsValid(layer)) sr.sortingLayerID = layer;
        sr.sortingOrder = order;
        return sr;
    }

    private void Build(Vector2 bias)
    {
        EnsureSprites();
        Vector2 side = new Vector2(-bias.y, bias.x).normalized;
        float biasAngle = Mathf.Atan2(bias.y, bias.x) * Mathf.Rad2Deg;

        flash = NewRenderer("Flash", TempoUITheme.SoftGlow, Color.white, 610);
        ring = NewRenderer("Shockwave", ringSprite, TempoUITheme.Cyan, 605);

        if (echoOnly)
        {
            // Yalniz genis mor sok dalgasi (Celik Yankisi menzilini gosterir).
            ring.color = TempoUITheme.Violet;
            flash.color = Color.clear;
            sparks = new Transform[0];
            sparkRenderers = new SpriteRenderer[0];
            velocities = new Vector2[0];
            slashes = new SpriteRenderer[0];
            return;
        }

        // Capraz iki kilic izi: carpisan bicaklari temsil eder.
        slashes = new SpriteRenderer[2];
        for (int i = 0; i < 2; i++)
        {
            slashes[i] = NewRenderer($"Slash{i}", pixel, i == 0 ? Color.white : TempoUITheme.Violet, 608);
            slashes[i].transform.localRotation = Quaternion.Euler(0f, 0f, biasAngle + (i == 0 ? 45f : -45f));
            slashes[i].transform.localScale = new Vector3(2.2f, 0.07f, 1f);
        }

        sparks = new Transform[Count];
        sparkRenderers = new SpriteRenderer[Count];
        velocities = new Vector2[Count];
        for (int i = 0; i < Count; i++)
        {
            Color c = i % 3 == 0 ? TempoUITheme.Violet : (i % 3 == 1 ? TempoUITheme.Cyan : Color.white);
            var sr = NewRenderer("Spark", pixel, c, 600);
            Vector2 dir = (side * (i % 2 == 0 ? 1f : -1f) + UnityEngine.Random.insideUnitCircle * 0.9f).normalized;
            velocities[i] = dir * UnityEngine.Random.Range(6f, 12f);
            sr.transform.localScale = new Vector3(0.07f, UnityEngine.Random.Range(0.35f, 0.7f), 1f);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
            sparks[i] = sr.transform;
            sparkRenderers[i] = sr;
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        age += dt;
        float k = Mathf.Clamp01(age / Life);
        float fade = 1f - k;

        for (int i = 0; i < sparks.Length; i++)
        {
            sparks[i].localPosition += (Vector3)(velocities[i] * dt);
            velocities[i] *= 1f - 5f * dt;
            var c = sparkRenderers[i].color; c.a = fade; sparkRenderers[i].color = c;
        }

        float early = Mathf.Clamp01(age / 0.12f);
        flash.transform.localScale = Vector3.one * Mathf.Lerp(1.6f, 3.2f, early);
        if (!echoOnly) flash.color = new Color(1f, 1f, 1f, (1f - early) * 0.95f);

        // Halka sprite'i birim kare icinde 0.425 yaricapta: istenen yaricap icin olcek = r / 0.425.
        float ringMax = echoOnly ? echoRadius / 0.425f : 3.4f;
        ring.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, ringMax, 1f - Mathf.Pow(1f - k, 2.5f));
        ring.color = TempoUITheme.WithAlpha(echoOnly ? TempoUITheme.Violet : TempoUITheme.Cyan, fade * 0.9f);

        for (int i = 0; i < slashes.Length; i++)
        {
            var c = slashes[i].color; c.a = Mathf.Clamp01(1f - age / 0.22f); slashes[i].color = c;
            var s = slashes[i].transform.localScale; s.x = Mathf.Lerp(2.2f, 3f, k); slashes[i].transform.localScale = s;
        }

        if (age >= Life) Destroy(gameObject);
    }

    private static void EnsureSprites()
    {
        if (pixel == null)
        {
            var tex = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
            tex.SetPixel(0, 0, Color.white);
            tex.Apply();
            pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            pixel.hideFlags = HideFlags.DontSave;
        }

        if (ringSprite == null)
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.85f) / 0.1f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            ringSprite.hideFlags = HideFlags.DontSave;
        }
    }
}
