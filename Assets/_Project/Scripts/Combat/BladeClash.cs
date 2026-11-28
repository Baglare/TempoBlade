using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Kilic carpismasi (clash): parry savunmadir, carpisma saldiri aracidir.
/// Tetiklenme: (a) oyuncunun saldiri bicagi savrulan dusman bicagina deger, ya da
///             (b) dusman vurmak uzereyken (uyarinin son ani) oyuncu govdesine vurur. (b) penceresi tempoyla daralir.
/// Odul (parry'nin vermedikleri): bol tempo, kombo bozulmaz; buyuk denge (stability) hasari ile gard kirma;
/// "acilik": sonraki vurus karsi saldiri bonusu alir. Kizil uyarili (parry'lenemez) agir saldirilar da carpisilabilir.
/// Parry ekseni T2 "Celik" yolu perk'leri (parry_t2c_*): Celik Yankisi, Kesintisiz Ritim, Kizil Okuma,
/// Kan Kivilcimi, Celik Firtinasi. Celik secilince Balistik/Mukemmeliyetci kapanir (AxisProgressionManager kurallari).
/// - Dusman savurusu kesilir (oyuncuya hasar yok), dusman sendeler ve kayarak geri itilir (acilik).
/// - Oyuncunun bu savurusu da biter (hasar yok), hafifce geri seker; karsiliginda tempo kazanir.
/// - An okunur olsun diye: uzun vurus duraklamasi, kivilcim patlamasi, sok dalgasi, capraz kilic parlamasi,
///   "CARPISMA!" yazisi, kamera sarsintisi; 3D modellerde kahraman bloklama, dusman sarsilma animasyonu (OnClash).
/// Parry'den farki: parry savunmadir (ParrySystem kurallari); carpisma iki saldirinin ayni anda bulusmasidir.
/// </summary>
public static class BladeClash
{
    public static float EnemyStagger = 0.5f;
    public static float TempoGain = 15f;
    /// <summary>Denge hasari; gardli/dengeli dusmanlarda kirilmaya yeter.</summary>
    public static float StabilityDamage = 1000f;
    /// <summary>Carpismadan sonraki ilk vurusun karsi saldiri bonusu (+%75).</summary>
    public static float RiposteBonus = 0.75f;

    /// <summary>Erken carpisma penceresi: dusman uyarisinin bitmesine bu kadar kala (sn). Tempo yukseldikce daralir.</summary>
    public static float EarlyWindow(TempoManager.TempoTier tier) => tier switch
    {
        TempoManager.TempoTier.T3 => 0.07f,
        TempoManager.TempoTier.T2 => 0.10f,
        TempoManager.TempoTier.T1 => 0.13f,
        _ => 0.16f
    };

    /// <summary>
    /// Oyuncu saldirisi dusman govdesine degdi: dusman uyarisinin son anindaysa carpisma say.
    /// Boss haric (govdeyle saldirir, super zirhli).
    /// </summary>
    public static bool TryEarlyClash(BladeSweep playerSweep, EnemyBase enemy, Vector2 point)
    {
        if (playerSweep == null || enemy == null || enemy.IsDying || enemy is EnemyBoss) return false;
        var telegraph = enemy.GetComponent<EnemyAttackTelegraph>();
        if (telegraph == null || !telegraph.IsWarning) return false;
        var tier = TempoManager.Instance != null ? TempoManager.Instance.CurrentTier : TempoManager.TempoTier.T0;
        // Kizil Okuma: agir (kizil) saldirilarda pencere tempoyla daralmaz.
        if (telegraph.IsHeavy && HasPerk(EffectKeyRegistry.ParryClashCrimsonRead)) tier = TempoManager.TempoTier.T0;
        if (telegraph.TimeUntilHit > EarlyWindow(tier)) return false;
        Apply(playerSweep.Owner, playerSweep, null, enemy, point);
        return true;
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
        lastHitAttacker = null;
        lastHitVictim = null;
        lastHitTime = -99f;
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
    /// Carpisma durusu acikken oyuncuya gelen yakin dovus vurusunu carpismaya cevirir (hasar yok).
    /// EnemyPlayerHitUtility cagirir. Boss haric (govde temasi, super zirh).
    /// </summary>
    public static bool TryChainClash(EnemyBase attacker, GameObject playerObject)
    {
        if (!IsChainActive || attacker == null || attacker.IsDying || attacker is EnemyBoss) return false;
        if (playerObject == null || playerObject.transform.root != chainPlayer.transform.root) return false;
        Vector2 p = chainPlayer.transform.position;
        Vector2 point = Vector2.Lerp(p, attacker.transform.position, 0.5f);
        Apply(chainPlayer, null, null, attacker, point);
        return true;
    }

    /// <summary>
    /// Takas carpismasi (erken carpismanin aynasi): dusman bicagi oyuncuya degdigi an oyuncunun bu dusmana yonelmis
    /// bir vurusu savruluyorsa ya da bicagi en gec EarlyWindow icinde cikacaksa, hasar yerine carpisma olur.
    /// Boylece "iki vurus ayni anda" durumunda hangi bicagin bir kare once degdigi sonucu degistirmez.
    /// EnemyPlayerHitUtility cagirir. Boss haric.
    /// </summary>
    public static bool TryTradeClash(EnemyBase attacker, GameObject playerObject)
    {
        if (attacker == null || attacker.IsDying || attacker is EnemyBoss || playerObject == null) return false;
        var combat = playerObject.GetComponentInParent<PlayerCombat>();
        if (combat == null) return false;
        if (!combat.TryGetCommittedStrike(attacker.transform.position, out float timeToImpact)) return false;

        var tier = TempoManager.Instance != null ? TempoManager.Instance.CurrentTier : TempoManager.TempoTier.T0;
        var telegraph = attacker.GetComponent<EnemyAttackTelegraph>();
        if (telegraph != null && telegraph.IsHeavy && HasPerk(EffectKeyRegistry.ParryClashCrimsonRead)) tier = TempoManager.TempoTier.T0;
        if (timeToImpact > EarlyWindow(tier)) return false;

        GameObject player = combat.gameObject;
        BladeSweep sweep = combat.bladeSweep != null && combat.bladeSweep.IsActive ? combat.bladeSweep : null;
        Vector2 point = Vector2.Lerp(player.transform.position, attacker.transform.position, 0.5f);
        combat.IgnoreTargetForCurrentStrike(attacker);
        Apply(player, sweep, null, attacker, point);
        return true;
    }

    // ---- Yedek: hasar carpismadan hemen once islendiyse (or. dusman bicagi oyuncuya degdi, ardindan bicaklar degdi) geri ver.
    public static float RefundWindow = 0.2f;
    private static EnemyBase lastHitAttacker;
    private static PlayerCombat lastHitVictim;
    private static float lastHitTime = -99f;
    private static float lastHitHealthLost;
    private static float lastHitTempoBefore;

    /// <summary>Dusman yakin dovus vurusu oyuncudan can goturdu (EnemyPlayerHitUtility bildirir).</summary>
    public static void RecordMeleeDamage(EnemyBase attacker, PlayerCombat victim, float healthLost, float tempoBefore)
    {
        if (attacker == null || victim == null || healthLost <= 0f) return;
        lastHitAttacker = attacker;
        lastHitVictim = victim;
        lastHitTime = Time.time;
        lastHitHealthLost = healthLost;
        lastHitTempoBefore = tempoBefore;
    }

    private static void RefundRecentHit(GameObject player, EnemyBase enemy)
    {
        if (lastHitAttacker != enemy || lastHitVictim == null || Time.time - lastHitTime > RefundWindow) return;
        if (lastHitVictim.gameObject != player) return;
        lastHitVictim.RefundClashedDamage(lastHitHealthLost);
        if (TempoManager.Instance != null && TempoManager.Instance.tempo < lastHitTempoBefore)
            TempoManager.Instance.SetTempoImmediate(lastHitTempoBefore, false);
        lastHitAttacker = null;
        lastHitVictim = null;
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

    /// <summary>Carpisma oldu: (oyuncu, dusman, temas noktasi). Gorsel/animasyon tepkileri buna baglanir.</summary>
    public static event Action<GameObject, EnemyBase, Vector2> OnClash;

    /// <summary>Oyuncu saldirisi ile karsi bicak temasi. Carpisma olduysa true.</summary>
    public static bool Resolve(BladeSweep playerSweep, BladeSweep other, Vector2 point)
    {
        if (playerSweep == null || other == null) return false;
        GameObject owner = other.Owner;
        EnemyBase enemy = owner != null ? owner.GetComponent<EnemyBase>() : null;
        if (enemy == null || enemy.IsDying) return false;
        Apply(playerSweep.Owner, playerSweep, other, enemy, point);
        return true;
    }

    /// <param name="playerSweep">Oyuncunun saldiri bicagi; zincirdeki otomatik carpismada null.</param>
    private static void Apply(GameObject player, BladeSweep playerSweep, BladeSweep enemySweep, EnemyBase enemy, Vector2 point)
    {
        // Dusmanin saldirisi biter. Oyuncunun savurusu SURER (ayni vurusla ikinci bir dusmanla da carpisabilsin);
        // yalnizca carpisilan dusmanin govdesine bu savurusta hasar gitmez.
        if (enemySweep != null) enemySweep.End();
        if (playerSweep != null) playerSweep.IgnoreOwner(enemy.gameObject);
        clashGuardUntil = Time.time + ClashGuardSeconds;
        clashImmuneUntil = Time.time + ClashImmunitySeconds;
        if (guardedUntil.Count > 64) guardedUntil.Clear(); // yok edilmis dusman kayitlari birikmesin
        guardedUntil[enemy] = clashGuardUntil;
        // Ayni dusmanin vurusu carpismadan bir iki kare once islendiyse: carpisma = kimse hasar almaz.
        RefundRecentHit(player, enemy);
        // Erken carpisma ve zincirde dusmanin kendi savurusu elde degil: o dusmanin suren butun savuruslarini kes.
        foreach (EnemyBladeSwing swing in enemy.GetComponentsInChildren<EnemyBladeSwing>(true))
            swing.Cancel();
        AdvanceChain(player);
        bool chained = chainCount > 1;
        Vector2 playerPos = player.transform.position;
        Vector2 away = (Vector2)enemy.transform.position - playerPos;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.right;

        // Gard kirma: buyuk denge hasari. Form: Iblis carpismasi ayrica can hasari verir ve daha cok savurur.
        HeroFormProfile form = HeroFormTuning.Active;
        var formCombat = player.GetComponent<PlayerCombat>();
        float formHealthDamage = form.clashHealthDamageMultiplier > 0f && formCombat != null
            ? formCombat.GetFormBaseHitDamage() * form.clashHealthDamageMultiplier
            : 0f;
        enemy.TakeDamage(new EnemyDamagePayload
        {
            healthDamage = formHealthDamage,
            stabilityDamage = StabilityDamage * Mathf.Max(0f, form.clashStabilityMultiplier),
            hasExplicitStabilityDamage = true,
            damageSource = EnemyDamageSource.PlayerAttack,
            hitDirection = away,
            instigator = player
        });
        enemy.Stun(EnemyStagger);
        ClashSlide.Push(enemy.transform, away * EnemyPush * Mathf.Max(0f, form.clashPushMultiplier), 0.16f);
        player.GetComponent<PlayerController>()?.ApplyExternalStagger(0.1f, -away * PlayerPush);

        var combat = player.GetComponent<PlayerCombat>();
        if (combat != null)
        {
            combat.NotifyBladeClash();                                   // kombo/tempo bos savurma cezasi yok
            combat.GrantExternalCounterBonus(RiposteBonus, CounterFeedbackSource.Clash); // acilik
        }

        if (TempoManager.Instance != null) TempoManager.Instance.AddTempo(TempoGain * Mathf.Max(0f, form.clashTempoMultiplier));
        // Zincirde duraklama ve sarsinti kisalir (ritim bozulmasin).
        if (HitStopManager.Instance != null) HitStopManager.Instance.PlayHitStop(chained ? HitStopSeconds * 0.5f : HitStopSeconds, 0.03f);
        if (CameraShakeManager.Instance != null) CameraShakeManager.Instance.ShakeCamera(chained ? 1.8f : 2.6f, 0.2f);
        AudioManager.Play(AudioEventId.PlayerParry, player, point);
        BladeClashSpark.Spawn(point, away);
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText((Vector3)point + Vector3.up * 0.9f,
                chained ? $"ÇARPIŞMA x{chainCount}!" : "ÇARPIŞMA!", chained ? TempoUITheme.VioletSoft : TempoUITheme.Cyan, chained ? 8f : 7f);

        ApplySteelPerks(player, enemy, point);

        OnClash?.Invoke(player, enemy, point);
    }

    private static void ApplySteelPerks(GameObject player, EnemyBase enemy, Vector2 point)
    {
        // Celik Yankisi: carpisma cevreye sok dalgasi yayar (yakindaki diger dusmanlara denge hasari + sendeleme).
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

        // Kesintisiz Ritim: carpisma dash'i yeniler.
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
