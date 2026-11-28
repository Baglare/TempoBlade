using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Kilic carpismasi (clash): parry savunmadir, carpisma iki gecerli saldirinin guc ve zamanlama karsilasmasidir (belge 7.5).
/// Tetiklenme yollari (hepsi ayni cozumden gecer, Resolve -> Apply):
///  (a) oyuncunun saldiri bicagi savrulan dusman bicagina deger (bicak-bicak),
///  (b) dusman vurmak uzereyken (uyarinin son ani) oyuncu govdesine vurur (erken carpisma; pencere tempoyla daralir),
///  (c) dusman bicagi oyuncuya degdigi an oyuncunun vurusu da cikmak uzere (takas),
///  (d) carpisma durusu (zincir) acikken gelen vurus.
/// Sonuc ClashMath ile guc oranindan gelir: oyuncu gucu = silah agirligi x hafif/agir adim x Tempo kademesi x Vurgu x
/// saldirinin tukettigi Karsilik Gucu x form carpani x zamanlama; dusman gucu tehdidin clashPower'i (boss x1.4).
///  - Ezici: tam etki (gard kirma, uzun sendeleme, itme).
///  - Kazanma: orta denge hasari, sendeleme, acilik.
///  - Dengeli: iki saldiri da kesilir, kucuk karsilikli itme, hasar yok, kisa toparlanma.
///  - Kayip: oyuncu sendeler ve darbe iner (RegisterHit).
/// Odul (Tempo, Karsilik Gucu, Olcu C notasi, Nabiz) dogrudan verilmez: tehdit defteri tek cozum, olgu yolu tek odul.
/// Carpisilabilirlik saldiri basina "clashable" bayragidir (boss dahil; buyu/atis haric).
/// Parry ekseni T2 "Celik" yolu perk'leri (parry_t2c_*): Celik Yankisi, Kesintisiz Ritim, Kizil Okuma,
/// Kan Kivilcimi, Celik Firtinasi.
/// </summary>
public static class BladeClash
{
    public enum ClashCheck
    {
        /// <summary>Carpisma kosulu yok; normal savunma/hasar akisi devam eder.</summary>
        None = 0,
        /// <summary>Carpisma oldu ve dusman saldirisi durdu (Ezici/Kazanma/Dengeli).</summary>
        Clashed = 1,
        /// <summary>Carpisma oldu ama oyuncu kaybetti: darbe iner (cagiran hasar akisina devam eder).</summary>
        Lost = 2,
    }

    public static float EnemyStagger = 0.5f;
    /// <summary>Eski sabit Tempo kazanci; artik kullanilmaz (Tempo Savunma Butcesinden gelir). Gelistirici ayari icin korunur.</summary>
    public static float TempoGain = 15f;
    /// <summary>Denge hasari (Ezici); gardli/dengeli dusmanlarda kirilmaya yeter.</summary>
    public static float StabilityDamage = 1000f;
    /// <summary>Kazanma bandinda denge hasarinin Ezici'ye orani.</summary>
    public static float WonStabilityFraction = 0.35f;
    /// <summary>Eski sabit karsi saldiri bonusu; artik Karsilik Gucu olgudan gelir. Gelistirici ayari icin korunur.</summary>
    public static float RiposteBonus = 0.75f;

    /// <summary>Son cozulen carpismanin sonucu (gorsel/ses dinleyicileri icin).</summary>
    public static ClashBand LastBand { get; private set; } = ClashBand.Won;

    /// <summary>Erken carpisma penceresi: dusman uyarisinin bitmesine bu kadar kala (sn). Tempo yukseldikce daralir.</summary>
    public static float EarlyWindow(TempoManager.TempoTier tier) => tier switch
    {
        TempoManager.TempoTier.T3 => 0.07f,
        TempoManager.TempoTier.T2 => 0.10f,
        TempoManager.TempoTier.T1 => 0.13f,
        _ => 0.16f
    };

    private static TempoManager.TempoTier CurrentTier =>
        TempoManager.Instance != null ? TempoManager.Instance.CurrentTier : TempoManager.TempoTier.T0;

    /// <summary>Bu saldiri icin gecerli zamanlama penceresi. Kizil Okuma: agir saldirilarda pencere tempoyla daralmaz.</summary>
    private static float WindowFor(bool heavy)
    {
        TempoManager.TempoTier tier = CurrentTier;
        if (heavy && HasPerk(EffectKeyRegistry.ParryClashCrimsonRead)) tier = TempoManager.TempoTier.T0;
        return EarlyWindow(tier);
    }

    /// <summary>
    /// Oyuncu saldirisi dusman govdesine degdi: dusman uyarisinin son anindaysa carpisma say. Carpisma olduysa (kayip dahil)
    /// true: bu vurus govdeye hasar vermez.
    /// </summary>
    public static bool TryEarlyClash(BladeSweep playerSweep, EnemyBase enemy, Vector2 point)
    {
        if (playerSweep == null || enemy == null || enemy.IsDying) return false;
        var telegraph = enemy.GetComponent<EnemyAttackTelegraph>();
        if (telegraph == null || !telegraph.IsWarning) return false;
        int id = enemy.CurrentThreatId;
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r == null || !r.IsOpen || !r.info.clashable) return false;
        float window = WindowFor(telegraph.IsHeavy);
        if (telegraph.TimeUntilHit > window) return false;
        return Apply(playerSweep.Owner, playerSweep, null, enemy, point, id, ClashMath.Timing01(telegraph.TimeUntilHit, window), out _);
    }

    public static float EnemyPush = 0.9f;
    public static float PlayerPush = 4f;
    public static float HitStopSeconds = 0.13f;

    // ---- Celik yolu perk ayarlari
    public static float EchoRadius = 2.6f;
    public static float EchoStability = 400f;
    public static float EchoStagger = 0.35f;
    public static float BloodSparkHeal = 4f;
    public static int StormClashCount = 3;
    public static float StormChainWindow = 4f;
    public static float StormDuration = 5f;

    private static int stormChain;
    private static float lastClashTime = -99f;
    private static float stormUntil = -99f;

    /// <summary>Celik Firtinasi aktif: oyuncunun her vurusu gard kirar (PlayerCombat okur).</summary>
    public static bool IsStormActive => Time.time < stormUntil;

    private static bool HasPerk(string key)
    {
        var mgr = AxisProgressionManager.Instance;
        return mgr != null && mgr.CurrentBuild != null && mgr.CurrentBuild.HasFlag(key);
    }

    /// <summary>Carpismadan sonra oyuncunun yakin dovus hasarina karsi korunma suresi (sn).</summary>
    public static float ClashGuardSeconds = 0.6f;
    /// <summary>Carpisma aninda oyuncunun HER hasara karsi kisa dokunulmazligi (sn): ayni karede inen baska vurus, mermi, govde temasi.</summary>
    public static float ClashImmunitySeconds = 0.2f;
    private static float clashGuardUntil = -99f;
    private static float clashImmuneUntil = -99f;
    // Dusman basina koruma: zincirde birden cok dusmanla carpisilinca oncekiler korumasiz kalmasin.
    private static readonly System.Collections.Generic.Dictionary<EnemyBase, float> guardedUntil =
        new System.Collections.Generic.Dictionary<EnemyBase, float>();

    /// <summary>Bu saldirgan az once carpisildi mi (vurusu hasar vermez).</summary>
    public static bool IsProtectedFrom(EnemyBase attacker)
    {
        if (attacker == null) return Time.time < clashGuardUntil;
        return guardedUntil.TryGetValue(attacker, out float until) && Time.time < until;
    }

    /// <summary>Carpismanin hemen ardindaki kisa an: oyuncu hicbir kaynaktan hasar almaz (PlayerCombat.TakeDamage okur).</summary>
    public static bool IsPlayerImmune => Time.time < clashImmuneUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetGuards()
    {
        guardedUntil.Clear();
        clashGuardUntil = -99f;
        clashImmuneUntil = -99f;
        OnClash = null;
        OnClashResolved = null;
    }

    // ---- Carpisma zinciri: ilk carpismadan sonra kisa bir "carpisma durusu" acilir; o sirada gelen
    // yakin dovus vuruslari da otomatik carpisilir ve her carpisma pencereyi biraz uzatir (parry penceresi gibi).
    public static float ChainBaseWindow = 0.35f;
    public static float ChainExtend = 0.2f;
    public static float ChainMaxDuration = 1.4f;

    private static float chainStart = -99f;
    private static float chainUntil = -99f;
    private static int chainCount;
    private static GameObject chainPlayer;

    /// <summary>Carpisma durusu acik mi (zincir suruyor).</summary>
    public static bool IsChainActive => Time.time < chainUntil && chainPlayer != null;
    /// <summary>Bu zincirdeki carpisma sayisi.</summary>
    public static int ChainCount => IsChainActive ? chainCount : 0;

    /// <summary>
    /// Carpisma durusu acikken oyuncuya gelen yakin dovus vurusunu carpismaya cevirir. Zincirde zamanlama ortalama sayilir
    /// (0.5); guc orani yine sonucu belirler, kayipta darbe iner.
    /// </summary>
    public static ClashCheck TryChainClash(EnemyBase attacker, GameObject playerObject, int threatId = 0)
    {
        if (!IsChainActive || attacker == null || attacker.IsDying) return ClashCheck.None;
        if (playerObject == null || playerObject.transform.root != chainPlayer.transform.root) return ClashCheck.None;
        int id = threatId > 0 ? threatId : attacker.AcquireThreatForDirectHit(false);
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r != null && !r.info.clashable) return ClashCheck.None;
        Vector2 p = chainPlayer.transform.position;
        Vector2 point = Vector2.Lerp(p, attacker.transform.position, 0.5f);
        if (!Apply(chainPlayer, null, null, attacker, point, id, 0.5f, out ClashBand band)) return ClashCheck.None;
        return band == ClashBand.Lost ? ClashCheck.Lost : ClashCheck.Clashed;
    }

    /// <summary>
    /// Takas carpismasi (erken carpismanin aynasi): dusman bicagi oyuncuya degdigi an oyuncunun bu dusmana yonelmis
    /// bir vurusu savruluyorsa ya da bicagi en gec EarlyWindow icinde cikacaksa, hasar yerine carpisma olur.
    /// Boylece "iki vurus ayni anda" durumunda hangi bicagin bir kare once degdigi sonucu degistirmez.
    /// </summary>
    public static ClashCheck TryTradeClash(EnemyBase attacker, GameObject playerObject, int threatId)
    {
        if (attacker == null || attacker.IsDying || playerObject == null) return ClashCheck.None;
        var combat = playerObject.GetComponentInParent<PlayerCombat>();
        if (combat == null) return ClashCheck.None;
        int id = threatId > 0 ? threatId : attacker.AcquireThreatForDirectHit(false);
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r != null && !r.info.clashable) return ClashCheck.None;
        if (!combat.TryGetCommittedStrike(attacker.transform.position, out float timeToImpact)) return ClashCheck.None;

        bool heavy = r != null && r.info.weight != ThreatWeight.Light;
        float window = WindowFor(heavy);
        if (timeToImpact > window) return ClashCheck.None;

        GameObject player = combat.gameObject;
        BladeSweep sweep = combat.bladeSweep != null && combat.bladeSweep.IsActive ? combat.bladeSweep : null;
        Vector2 point = Vector2.Lerp(player.transform.position, attacker.transform.position, 0.5f);
        combat.IgnoreTargetForCurrentStrike(attacker);
        if (!Apply(player, sweep, null, attacker, point, id, ClashMath.Timing01(timeToImpact, window), out ClashBand band))
            return ClashCheck.None;
        return band == ClashBand.Lost ? ClashCheck.Lost : ClashCheck.Clashed;
    }

    /// <summary>Eski cagiranlar (Dasher, Duelist): carpisma olduysa ve dusman saldirisi durduysa true.</summary>
    public static bool TryTradeClash(EnemyBase attacker, GameObject playerObject)
    {
        return TryTradeClash(attacker, playerObject, 0) == ClashCheck.Clashed;
    }

    private static void AdvanceChain(GameObject player)
    {
        float now = Time.time;
        if (now < chainUntil && chainPlayer == player)
        {
            chainCount++;
            chainUntil = Mathf.Min(chainStart + ChainMaxDuration, Mathf.Max(chainUntil, now) + ChainExtend);
        }
        else
        {
            chainCount = 1;
            chainStart = now;
            chainUntil = now + ChainBaseWindow;
            chainPlayer = player;
        }
    }

    /// <summary>Carpisma oldu ve dusman saldirisi durdu (Ezici/Kazanma/Dengeli): (oyuncu, dusman, temas noktasi).</summary>
    public static event Action<GameObject, EnemyBase, Vector2> OnClash;
    /// <summary>Her carpisma cozumu, kayip dahil; sonuc bandiyla (oyuncu, dusman, nokta, band).</summary>
    public static event Action<GameObject, EnemyBase, Vector2, ClashBand> OnClashResolved;

    /// <summary>Oyuncu saldirisi ile karsi bicak temasi. Carpisma olduysa (kayip dahil) true.</summary>
    public static bool Resolve(BladeSweep playerSweep, BladeSweep other, Vector2 point)
    {
        if (playerSweep == null || other == null) return false;
        GameObject owner = other.Owner;
        EnemyBase enemy = owner != null ? owner.GetComponent<EnemyBase>() : null;
        if (enemy == null || enemy.IsDying) return false;
        int id = other.threatId > 0 ? other.threatId : enemy.AcquireThreatForDirectHit(other.unparryable);
        ThreatRecord r = CombatCore.Threats.Get(id);
        if (r != null && !r.info.clashable) return false;
        // Bicak-bicak temasi dusman savurusu sirasinda olur: darbe anindan (hitAt) uzaklik pencerenin genis hali ile olculur.
        bool heavy = r != null && r.info.weight != ThreatWeight.Light;
        float window = Mathf.Max(WindowFor(heavy), 0.25f);
        float timing = r != null ? ClashMath.Timing01(CombatCore.Now - r.hitAt, window) : 0.5f;
        return Apply(playerSweep.Owner, playerSweep, other, enemy, point, id, timing, out _);
    }

    /// <summary>Oyuncunun carpisma gucu (PlayerCombat yoksa normal bir kilic).</summary>
    private static float PlayerPowerOf(GameObject player, float timing01)
    {
        var combat = player != null ? player.GetComponent<PlayerCombat>() : null;
        if (combat != null) return combat.ComputeClashPower(timing01);
        return ClashMath.PlayerPower(CombatCore.Rules.clash, 1f, false, false, (int)CurrentTier, false, timing01, 1f);
    }

    /// <summary>
    /// Butun carpisma yollarinin tek cozumu. Donen deger: carpisma gerceklesti mi (kayip dahil). Tehdit zaten baska bir
    /// savunmayla cozulduyse ya da carpisilamazsa false.
    /// </summary>
    /// <param name="playerSweep">Oyuncunun saldiri bicagi; zincirdeki otomatik carpismada null.</param>
    private static bool Apply(GameObject player, BladeSweep playerSweep, BladeSweep enemySweep, EnemyBase enemy, Vector2 point,
        int threatId, float timing01, out ClashBand band)
    {
        band = ClashBand.Lost;
        if (player == null || enemy == null) return false;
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

        float playerPower = PlayerPowerOf(player, timing01);
        float enemyPower = record != null && record.info.clashPower > 0f ? record.info.clashPower : 1f;
        band = ClashMath.Resolve(CombatCore.Rules.clash, playerPower, enemyPower);
        LastBand = band;

        Vector2 playerPos = player.transform.position;
        Vector2 away = (Vector2)enemy.transform.position - playerPos;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.right;
        var combat = player.GetComponent<PlayerCombat>();
        var controller = player.GetComponent<PlayerController>();

        if (band == ClashBand.Lost)
        {
            ApplyLost(player, playerSweep, enemySweep, enemy, point, threatId, record, away, combat, controller);
            OnClashResolved?.Invoke(player, enemy, point, band);
            return true;
        }

        bool wasHit = record != null && record.outcome == ThreatOutcome.Hit;
        ThreatResolution res = threats.Defend(threatId, ThreatOutcome.Clashed, now);
        if (!res.defended) return false;
        if (wasHit && res.first) ThreatBridge.RefundTrade(record, combat);

        // Dusmanin saldirisi biter. Oyuncunun savurusu Ezici/Kazanma'da SURER (ayni vurusla ikinci bir dusmanla da
        // carpisabilsin); yalnizca carpisilan dusmanin govdesine bu savurusta hasar gitmez.
        if (enemySweep != null) enemySweep.End();
        if (playerSweep != null) playerSweep.IgnoreOwner(enemy.gameObject);
        foreach (EnemyBladeSwing swing in enemy.GetComponentsInChildren<EnemyBladeSwing>(true))
            swing.Cancel();
        clashGuardUntil = Time.time + ClashGuardSeconds;
        clashImmuneUntil = Time.time + ClashImmunitySeconds;
        if (guardedUntil.Count > 64) guardedUntil.Clear(); // yok edilmis dusman kayitlari birikmesin
        guardedUntil[enemy] = clashGuardUntil;
        if (combat != null) combat.NotifyBladeClash(); // kombo/tempo bos savurma cezasi yok

        // Ayni tehdit ikinci kez carpisildi (zincir + bicak ayni karede): fiziksel sonuc yeter, odul ve efekt tekrarlanmaz.
        if (!res.first)
        {
            OnClashResolved?.Invoke(player, enemy, point, band);
            return true;
        }

        AdvanceChain(player);
        bool chained = chainCount > 1;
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
                DamageEnemy(enemy, player, away, formHealth, StabilityDamage * Mathf.Max(0f, form.clashStabilityMultiplier));
                enemy.Stun(EnemyStagger);
                ClashSlide.Push(enemy.transform, away * EnemyPush * Mathf.Max(0f, form.clashPushMultiplier), 0.16f);
                controller?.ApplyExternalStagger(0.1f, -away * PlayerPush, false);
                label = chained ? $"EZİCİ x{chainCount}!" : "EZİCİ ÇARPIŞMA!";
                labelColor = TempoUITheme.Violet;
                break;
            }
            case ClashBand.Won:
            {
                float formHealth = form.clashHealthDamageMultiplier > 0f && combat != null
                    ? combat.GetFormBaseHitDamage() * form.clashHealthDamageMultiplier * 0.5f : 0f;
                DamageEnemy(enemy, player, away, formHealth,
                    StabilityDamage * WonStabilityFraction * Mathf.Max(0f, form.clashStabilityMultiplier));
                enemy.Stun(EnemyStagger * 0.6f);
                ClashSlide.Push(enemy.transform, away * EnemyPush * 0.6f * Mathf.Max(0f, form.clashPushMultiplier), 0.14f);
                controller?.ApplyExternalStagger(0.1f, -away * PlayerPush * 0.8f, false);
                label = chained ? $"ÇARPIŞMA x{chainCount}!" : "ÇARPIŞMA!";
                labelColor = chained ? TempoUITheme.VioletSoft : TempoUITheme.Cyan;
                break;
            }
            default: // Even
            {
                // Iki saldiri da kesilir: oyuncunun savurusu biter, kisa sendeleme (toparlanma); dusman kisa sarsilir.
                enemy.Stun(0.15f);
                ClashSlide.Push(enemy.transform, away * EnemyPush * 0.35f, 0.12f);
                if (combat != null) combat.AbortStrikeFromClash();
                else if (playerSweep != null) playerSweep.End();
                controller?.ApplyExternalStagger(0.14f, -away * PlayerPush * 0.6f, true);
                label = "DENGE!";
                labelColor = TempoUITheme.TextDim;
                break;
            }
        }

        // Odul: tek olgu (Tempo butcesi, Karsilik Gucu, Olcu C, Nabiz aboneleri dinler).
        ThreatBridge.Publish(ClashMath.FactOf(band), threatId, enemyPower > 0f ? playerPower / enemyPower : 1f, enemy);
        if (chained) ThreatBridge.Publish(CombatFactKind.ChainSustained, threatId, chainCount, enemy);

        // Zincirde duraklama ve sarsinti kisalir (ritim bozulmasin); dengeli carpisma hafif.
        float bandScale = band == ClashBand.Overwhelm ? 1f : (band == ClashBand.Won ? 0.8f : 0.5f);
        if (HitStopManager.Instance != null) HitStopManager.Instance.PlayHitStop((chained ? HitStopSeconds * 0.5f : HitStopSeconds) * bandScale, 0.03f);
        if (CameraShakeManager.Instance != null) CameraShakeManager.Instance.ShakeCamera((chained ? 1.8f : 2.6f) * bandScale, 0.2f);
        AudioManager.Play(AudioEventId.PlayerParry, player, point);
        BladeClashSpark.Spawn(point, away);
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText((Vector3)point + Vector3.up * 0.9f, label, labelColor, chained ? 8f : 7f);

        if (band != ClashBand.Even) ApplySteelPerks(player, enemy, point);

        OnClash?.Invoke(player, enemy, point);
        OnClashResolved?.Invoke(player, enemy, point, band);
        return true;
    }

    private static void DamageEnemy(EnemyBase enemy, GameObject player, Vector2 away, float health, float stability)
    {
        enemy.TakeDamage(new EnemyDamagePayload
        {
            healthDamage = health,
            stabilityDamage = stability,
            hasExplicitStabilityDamage = true,
            damageSource = EnemyDamageSource.PlayerAttack,
            hitDirection = away,
            instigator = player
        });
    }

    /// <summary>Kayip: oyuncu sendeler, vurusu seker; bicak temasinda dusman darbesi hemen iner.</summary>
    private static void ApplyLost(GameObject player, BladeSweep playerSweep, BladeSweep enemySweep, EnemyBase enemy, Vector2 point,
        int threatId, ThreatRecord record, Vector2 away, PlayerCombat combat, PlayerController controller)
    {
        if (combat != null)
        {
            combat.NotifyBladeClash(); // vurus sekti: bos savurma cezasi ayrica verilmez
            combat.AbortStrikeFromClash();
        }
        else if (playerSweep != null) playerSweep.End();
        if (playerSweep != null) playerSweep.IgnoreOwner(enemy.gameObject);
        controller?.ApplyExternalStagger(0.3f, -away * PlayerPush * 0.9f, true);

        if (CombatCore.Facts.TryConsume(ThreatBridge.RootOf(threatId), "clashLost"))
            ThreatBridge.Publish(CombatFactKind.ClashLost, threatId, 0f, enemy);

        // Bicak-bicak temasinda dusman bicagi oyuncuya ulasti sayilir: bilinen hasar hemen uygulanir.
        // Erken/takas/zincir yollarinda darbe kendi temasiyla (EnemyPlayerHitUtility) iner.
        if (enemySweep != null && record != null && record.damage > 0f && record.IsOpen)
        {
            enemySweep.End();
            ThreatBridge.ApplyHit(player, threatId, record.damage, enemy);
        }

        if (CameraShakeManager.Instance != null) CameraShakeManager.Instance.ShakeCamera(1.6f, 0.15f);
        AudioManager.Play(AudioEventId.PlayerParry, player, point);
        BladeClashSpark.Spawn(point, -away);
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText((Vector3)point + Vector3.up * 0.9f, "GERİ TEPİLDİ", TempoUITheme.TextDim, 6f);
    }

    private static void ApplySteelPerks(GameObject player, EnemyBase enemy, Vector2 point)
    {
        // Celik Yankisi: carpisma cevreye sok dalgasi yayar (yakindaki diger dusmanlara denge hasari + sendeleme).
        // Ikincil etki: olgu yayimlamaz (odul zinciri kurmaz).
        if (HasPerk(EffectKeyRegistry.ParryClashEcho))
        {
            foreach (var other in UnityEngine.Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None))
            {
                if (other == null || other == enemy || other.IsDying) continue;
                Vector2 d = (Vector2)other.transform.position - point;
                if (d.sqrMagnitude > EchoRadius * EchoRadius) continue;
                other.TakeDamage(new EnemyDamagePayload
                {
                    healthDamage = 0f,
                    stabilityDamage = EchoStability,
                    hasExplicitStabilityDamage = true,
                    damageSource = EnemyDamageSource.Skill,
                    hitDirection = d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.right,
                    instigator = player
                });
                other.Stun(EchoStagger);
            }
            BladeClashSpark.SpawnEcho(point, EchoRadius);
        }

        // Kesintisiz Ritim: carpisma dash beklemesini alt sinira kadar yeniler (tam sifirlama yok).
        if (HasPerk(EffectKeyRegistry.ParryClashRhythm))
            player.GetComponent<PlayerController>()?.ResetDodgeCooldown();

        // Kan Kivilcimi: her carpisma biraz can yeniler.
        if (HasPerk(EffectKeyRegistry.ParryClashBloodSpark))
            player.GetComponent<PlayerCombat>()?.Heal(BloodSparkHeal);

        // Celik Firtinasi: art arda 3 carpisma -> kisa sure her vurus gard kirar.
        if (HasPerk(EffectKeyRegistry.ParryClashStorm))
        {
            stormChain = Time.time - lastClashTime <= StormChainWindow ? stormChain + 1 : 1;
            lastClashTime = Time.time;
            if (stormChain >= StormClashCount)
            {
                stormChain = 0;
                stormUntil = Time.time + StormDuration;
                if (DamagePopupManager.Instance != null)
                    DamagePopupManager.Instance.CreateText((Vector3)point + Vector3.up * 1.6f, "ÇELİK FIRTINASI!", TempoUITheme.Violet, 8f);
            }
        }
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
