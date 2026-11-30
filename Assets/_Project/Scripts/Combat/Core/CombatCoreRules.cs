using System;

/// <summary>Savunmanin (Parry, Kanli Kabul) sonuc sinifi (tasarim 4.1): bekleme ve ceza buna gore secilir.</summary>
public enum DefenseOutcomeClass
{
    /// <summary>Pencerede hicbir tehdit karsilanmadi.</summary>
    Whiff = 0,
    /// <summary>Pencere acikken tehdit sektor disindan geldi (yanlis yon korumaz).</summary>
    WrongDirection = 1,
    Normal = 2,
    Perfect = 3,
}

/// <summary>
/// Rakibin zorladigi cezalandirma kilidi (tasarim 4.2; plan karari 3): komut basina ayri acilma suresi (sn). Normal
/// toparlanmadan ayri siniftir (ActionResolver.ApplyPunish): perk, Tempo ve iade kisaltamaz; yalniz acik kontrol direnci,
/// alt sinirla. parry hem Parry hem Kanli Kabul'u, attack saldiri ve yetenegi kilitler. move > 0 ise o kadar sn serbest
/// hareket moveScale ile carpilir.
/// </summary>
[Serializable]
public struct PunishProfile
{
    public float attack;
    public float parry;
    public float guard;
    public float dash;
    public float move;
    public float moveScale;

    public static PunishProfile Of(float attack, float parry, float guard, float dash, float move = 0f, float moveScale = 1f)
    {
        return new PunishProfile { attack = attack, parry = parry, guard = guard, dash = dash, move = move, moveScale = moveScale };
    }

    /// <summary>Butun sureler bu carpanla (alt sinir 0).</summary>
    public PunishProfile Scaled(float factor)
    {
        float f = factor < 0f ? 0f : factor;
        PunishProfile p = this;
        p.attack *= f; p.parry *= f; p.guard *= f; p.dash *= f; p.move *= f;
        return p;
    }

    /// <summary>En uzun kilit (sn); profil bos ise 0.</summary>
    public float Longest { get { return Math.Max(Math.Max(Math.Max(attack, parry), Math.Max(guard, dash)), move); } }
}

/// <summary>
/// V3 P9: zorunlu kilidin kaynagi (perk kontrol direnci hangi cezaya ne kadar direnebilir; PerkHooks.PunishResist01).
/// </summary>
public enum PunishSource
{
    None = 0,
    EnemyBlock = 1,
    EnemyParry = 2,
    EnemyPerfectParry = 3,
    ClashLost = 4,
    ClashCrushed = 5,
    /// <summary>Oyuncunun gardi kirildi (punishGuardBreak).</summary>
    GuardBreak = 6,
    /// <summary>Dengeli Clash geri savrulmasi: kisa, direnc uygulanmaz.</summary>
    ClashEven = 7,
}

/// <summary>
/// V3 P9 kontrol direnci (tasarim 4.2, 13.1; plan karari 3): Azim, Celik ve benzeri ACIKCA tanimli direncler zorunlu kilidi
/// sinirli kisaltir. Birlesim toplanmaz, en buyugu alinir; tavan ActionRules.maxPunishResist01 (ApplyPunish ayrica kisitlar).
/// Dengeli Clash ve kaynagi bilinmeyen ceza direnc almaz. Saf.
/// </summary>
public static class PunishResistMath
{
    /// <summary>Agir ceza: Perfect Parry'lenme, ezici Clash yenilgisi, gard kirilmasi (agir kontrol direnci bunlara isler).</summary>
    public static bool IsHeavy(PunishSource s)
    {
        return s == PunishSource.EnemyPerfectParry || s == PunishSource.ClashCrushed || s == PunishSource.GuardBreak;
    }

    /// <summary>Bu kaynaga perk direnci uygulanabilir mi (dengeli Clash ve bilinmeyen kaynak hayir).</summary>
    public static bool Resistible(PunishSource s)
    {
        return s != PunishSource.None && s != PunishSource.ClashEven;
    }

    /// <summary>Katkilarin birlesimi: en buyugu, 0..cap.</summary>
    public static float Combine(float statResist01, float behaviourResist01, float cap01)
    {
        float r = Math.Max(Math.Max(0f, statResist01), Math.Max(0f, behaviourResist01));
        float c = Math.Max(0f, Math.Min(1f, cap01));
        return r > c ? c : r;
    }
}

/// <summary>
/// Dovus omurgasinin butun sayilari (Docs/design/skill-tree-ve-combat-overhaul-v1.1.md, bolum 7-9 ve 12).
/// Saf veri: UnityEngine'e bagli degil, konsol denemesinde dogrudan kurulur. Oyunda CombatCoreRulesSO sarar;
/// asset yoksa buradaki kod varsayilanlari gecerlidir. Belgedeki ornek sayilar baslangic degeridir, oynanarak ayarlanir.
/// </summary>
[Serializable]
public class ActionRules
{
    // --- Baglam (belge 7.3) ---
    /// <summary>Baglayici bir eylem (saldiri, Dash, sendeleme) bittikten bu kadar sn sonra karakter "Odaklanmis" sayilir.</summary>
    public float focusSettleSeconds = 0.45f;

    public float focusedStartMultiplier = 0.75f;
    public float focusedCooldownMultiplier = 0.8f;
    public float transitionStartMultiplier = 1.4f;
    public float transitionCooldownMultiplier = 1.2f;
    public float combinedStartMultiplier = 1.0f;
    public float combinedCooldownMultiplier = 1.6f;

    // --- Taban sureler (silah/eylem verisi yoksa) ---
    public float parryStartup = 0.10f;
    public float parryCooldown = 1.2f;
    public float dashCooldown = 0.45f;
    public float bloodAcceptStartup = 0.08f;
    public float bloodAcceptCooldown = 0.55f;
    /// <summary>
    /// V2 Dash dokunulmazligi (sn). Artik okunmaz: V3 oyuncu Dash'i ve StrikeFairness savunma modeli (P7)
    /// dashStartupSeconds + dashInvulnerabilitySecondsV3 okur.
    /// </summary>
    public float dashInvulnerabilitySeconds = 0.12f;
    /// <summary>Dash hareketi bittikten sonraki kisa toparlanma (sn).</summary>
    public float dashRecovery = 0.06f;
    /// <summary>Parry penceresi kapandiktan sonraki toparlanma (sn).</summary>
    public float parryRecovery = 0.08f;
    /// <summary>Kanli Kabul penceresi kapandiktan sonraki toparlanma (sn).</summary>
    public float bloodAcceptRecovery = 0.08f;
    /// <summary>Birlesik (Dash sirasinda) saldirinin toparlanma carpani (belge 7.4: daha uzun recovery).</summary>
    public float combinedAttackRecoveryMultiplier = 1.35f;
    /// <summary>Saldiri toparlanmasinin turetilmis alt degeri (sn): ritim formulu bunun altina inmez.</summary>
    public float minAttackRecovery = 0.12f;

    // --- Girdi tamponu ---
    public float inputBufferSeconds = 0.18f;

    // --- Gecis pencereleri (0..1, evrenin orani) ---
    /// <summary>Hazirlik evresinin bu oranina kadar Dash/Parry ile saldiridan vazgecilebilir; sonrasi taahhut.</summary>
    public float windupCancelUntil01 = 0.35f;
    /// <summary>Toparlanmanin bu oranindan sonra Dash'e gecilebilir.</summary>
    public float recoveryToDashFrom01 = 0.45f;
    /// <summary>Toparlanmanin bu oranindan sonra Parry / Kanli Kabul'e gecilebilir.</summary>
    public float recoveryToDefenseFrom01 = 0.55f;
    /// <summary>Toparlanmanin bu oranindan sonra bir sonraki saldiriya (kombo) gecilebilir.</summary>
    public float recoveryToAttackFrom01 = 0.6f;

    // --- Alt sinirlar (belge 12: sinirsiz cooldown/recovery yok) ---
    /// <summary>Hicbir etki toparlanmayi taban suresinin bu oraninin altina indiremez.</summary>
    public float minRecovery01 = 0.35f;
    /// <summary>Hicbir etki hazirligi taban suresinin bu oraninin altina indiremez (okunabilirlik).</summary>
    public float minWindup01 = 0.6f;
    /// <summary>Bir bekleme suresi, indirim ve iadelerle baslangic suresinin bu oraninin altina inemez.</summary>
    public float minCooldown01 = 0.3f;
    /// <summary>Tek bir bekleme suresine en cok bu kadar iade/indirim uygulanir.</summary>
    public int maxRefundsPerCooldown = 2;

    // ═════════════ Combat V3 (combat-v3-teknik-plan.md bolum 3; asistan varsayimi, oynanarak ayarlanir) ═════════════
    // Asset tuzagi: hepsi YENI adli alanlar; serilestirilmis eski degerler V3 kurali tarafindan okunmaz.

    // --- Parry (tasarim 3.2, 4.1) ---
    // P2: degerler teknik plan bolum 3 tablosuna (29 Kasim yumusatmasi) cekildi; tablo kod varsayilanina ustundur.
    /// <summary>V3 Parry hazirligi (sn).</summary>
    public float parryPrepSecondsV3 = 0.03f;
    /// <summary>V3 Parry penceresi (sn); Perfect bu pencerenin ilk parryPerfectWindowSecondsV3'udur.</summary>
    public float parryWindowSecondsV3 = 0.18f;
    public float parryPerfectWindowSecondsV3 = 0.08f;
    /// <summary>Parry sektorunun yari acisi (derece): Insan; silah ve perk carpani ayrica uygulanir.</summary>
    public float parryHalfAngleHuman = 55f;
    /// <summary>Kanli Kabul sektorunun yari acisi (derece): Iblis.</summary>
    public float bloodAcceptHalfAngle = 45f;
    /// <summary>Sonuca bagli Parry beklemeleri (sn): bosa / yanlis yon / normal / Perfect (DefenseOutcomeClass).</summary>
    public float parryCooldownWhiff = 0.75f;
    public float parryCooldownWrongDirection = 0.60f;
    public float parryCooldownNormal = 0.18f;
    public float parryCooldownPerfect = 0.04f;
    /// <summary>Hareketli (Dash icinde) Parry: pencere carpani ve basari beklemesi carpani.</summary>
    public float movingParryWindowMultiplier = 0.85f;
    public float movingParrySuccessCooldownMultiplier = 1.5f;

    // --- Gard / Kanli Durus (tasarim 3.1, 3.4, 7; plan karari 4) ---
    /// <summary>Oyuncu gard kapasitesi (genel stamina degil; yalniz karsilanan isabet tuketir).</summary>
    public float guardCapacity = 100f;
    /// <summary>Karsilanan isabetin gard tuketimi: hafif / normal / agir (ThreatForce).</summary>
    public float guardCostLight = 18f;
    public float guardCostNormal = 28f;
    public float guardCostHeavy = 50f;
    /// <summary>Birakildiktan (ya da son isabetten) bu kadar sn sonra gard dolmaya baslar.</summary>
    public float guardRegenDelaySeconds = 1.2f;
    public float guardRegenPerSecond = 35f;
    /// <summary>Gard tutarken hareket hizi carpani ve en buyuk donus hizi (derece/sn).</summary>
    public float guardMoveScale = 0.40f;
    public float guardTurnDegreesPerSecond = 360f;
    /// <summary>Gard darbe tepkisinde donus yok (sn).</summary>
    public float guardHitNoTurnSeconds = 0.25f;
    /// <summary>Gard birakilinca toparlanma (sn); 0 = hemen biter.</summary>
    public float guardReleaseRecovery = 0f;
    /// <summary>
    /// Gard / Kanli Durus bu kapasitenin altinda baslamaz (inceleme: kirilmadan sonra tutulan tus gardi ~0 kapasiteyle geri
    /// acip bedava tam blok veriyordu). Kirilma kilidi bitse de gercek dolum olmadan Gard yok. Asistan varsayimi.
    /// </summary>
    public float guardMinStartCapacity = 20f;
    /// <summary>Kanli Kabul: normal kabulde alinan hasar orani, engellenen kismin Tempo/Karsilik Gucu'ne donusen orani.</summary>
    public float bloodAcceptDamageTakenNormal = 0.5f;
    public float bloodAcceptConvert01 = 0.6f;
    /// <summary>Perfect Kanli Kabul: alinan hasar orani (kabul edilebilir saldirida) ve bekleme (sn).</summary>
    public float bloodAcceptDamageTakenPerfect = 0f;
    public float bloodAcceptCooldownPerfect = 0.05f;
    /// <summary>Kanli Durus: hasar azaltma, gard tuketim carpani, sendeleme direncinin gecerli oldugu en agir isabet.</summary>
    public float bloodStanceDamageReduction = 0.55f;
    public float bloodStanceGuardCostMultiplier = 1.3f;
    public ThreatForce bloodStanceStaggerResistUpTo = ThreatForce.Normal;

    // --- Saldiri evreleri ve hareket (tasarim 5) ---
    /// <summary>Toparlanmanin bu oranina kadar Takip, sonrasi Toparlanma (ActionSubPhase). Hazirlik siniri windupCancelUntil01.</summary>
    public float followThroughEnd01 = 0.45f;
    /// <summary>Saldirida hareket carpani: hazirlik; saldiri yonunun tersine girdi ayrica bununla carpilir.</summary>
    public float attackMovePrep = 0.45f;
    public float attackMovePrepAgainstAim = 0.4f;
    /// <summary>Taahhut ve Darbe: serbest hareket yok (yer degistirme profili ayrica).</summary>
    public float attackMoveCommitted = 0f;
    public float attackMoveFollowThrough = 0.15f;
    /// <summary>Toparlanma rampasinin baslangici (alt evre sonunda 1).</summary>
    public float attackMoveRecoveryFrom = 0.35f;
    /// <summary>Hazirlikta en buyuk donus (derece/sn); taahhutte donus kilitli.</summary>
    public float attackTurnPrepDegreesPerSecond = 540f;

    // --- Dash (tasarim 5) ---
    // P3: plan bolum 3 tablosu (baslangic 0.02, dokunulmazlik 0.16) kod varsayilanina ustundur. Eski dashInvulnerabilitySeconds
    // (0.12) oyuncu Dash'inde artik okunmaz; StrikeFairness'in savunma modeli (P7) onu korur.
    /// <summary>Dash baslangic evresi (sn): Hareket seridinin hazirligi, dokunulmazlik yok.</summary>
    public float dashStartupSeconds = 0.02f;
    /// <summary>V3 Dash dokunulmazlik penceresi (sn): baslangictan sonra baslar; form/perk pencereleri en buyugu alir.</summary>
    public float dashInvulnerabilitySecondsV3 = 0.16f;
    /// <summary>Dokunulmazlik hareketin sonundan en az bu kadar once biter (cikis evresi, sn). 0 = hareket sonuna kadar.</summary>
    public float dashExitMinSeconds = 0f;

    // --- Saldiri yurumesi ve nisan miknatisi (tasarim 5; P3, asistan varsayimi) ---
    /// <summary>Miknatis ileri adimi en cok bu kadar uzatir (birim); sinirsiz cekme yok.</summary>
    public float attackStepAssistExtend = 0.35f;
    /// <summary>Hedef cok yakinsa adim taban mesafenin bu oranina kadar kisalir (hedefin icine yurume yok).</summary>
    public float attackStepAssistMinScale01 = 0.4f;
    /// <summary>Hedef uzatma sinirinin bu kadar otesindeyse (birim) miknatis adimi duzeltmez, taban kalir.</summary>
    public float attackStepAssistSearchSlack = 0.5f;
    /// <summary>Hedef yayin kenarinda degil icinde kalsin diye gereken adima eklenen pay (birim; eski 0.2).</summary>
    public float attackStepAssistInset = 0.2f;

    // --- Zorunlu cezalandirma kilitleri (tasarim 4.2; plan karari 3) ---
    public PunishProfile punishEnemyBlock = PunishProfile.Of(0.35f, 0f, 0f, 0f);
    public PunishProfile punishEnemyParry = PunishProfile.Of(0.70f, 0.30f, 0.30f, 0.15f);
    public PunishProfile punishEnemyPerfectParry = PunishProfile.Of(1.00f, 0.55f, 0.55f, 0.45f, 0.55f, 0.3f);
    public PunishProfile punishClashLost = PunishProfile.Of(0.60f, 0.25f, 0.25f, 0.20f);
    public PunishProfile punishClashCrushed = PunishProfile.Of(1.00f, 0.60f, 0.60f, 0.60f);
    /// <summary>
    /// V3 P5 dengeli Clash (tasarim 4.3 "iki tarafin silahi geri savrulur, yasal yeni hamle firsati"): saldiri seridi kesilir,
    /// yalniz geri savrulan kilic kisa sure saldiramaz; Parry/Gard/Dash hemen yasaldir. Asistan varsayimi.
    /// </summary>
    public PunishProfile punishClashEvenV3 = PunishProfile.Of(0.12f, 0f, 0f, 0f);
    /// <summary>Oyuncunun gardi kirildi: Parry/Gard 1.2 sn, saldiri 0.45 sn (plan bolum 3).</summary>
    public PunishProfile punishGuardBreak = PunishProfile.Of(0.45f, 1.20f, 1.20f, 0f);
    /// <summary>
    /// Acikca tanimli kontrol direnci (Azim, Celik vb.) zorunlu kilidi en cok bu oranda kisaltir. Perk, Tempo ve iade
    /// kilidi baska hicbir yoldan kisaltamaz.
    /// </summary>
    public float maxPunishResist01 = 0.4f;

    // --- P2 oyuncu savunmasi (asistan varsayimi; plan susuyorsa en kucuk tutarli cozum) ---
    /// <summary>Kanli Kabul penceresi ve Perfect penceresi (sn): Parry ile ayni olcu, ayri ayarlanabilir.</summary>
    public float bloodAcceptWindowSecondsV3 = 0.18f;
    public float bloodAcceptPerfectWindowSecondsV3 = 0.08f;
    /// <summary>Perfect Kanli Kabul'de engellenen hasarin karsiliga donusen orani (tasarim 7: "guc emilir").</summary>
    public float bloodAcceptPerfectConvert01 = 1f;
    /// <summary>Dusmana Parry tepkisinin tasidigi gard hasari: normal / Perfect (uygulamasi P4; Perfect normalden zayif olmaz).</summary>
    public float parryGuardDamageNormal = 20f;
    public float parryGuardDamagePerfect = 45f;
    /// <summary>Varsayilan Parry tepkisinde Perfect sersemlemesi normalin bu kati (en az 1).</summary>
    public float perfectParryStunMultiplier = 1.25f;
    /// <summary>Gard agir isabet geri itmesi: hiz (birim/sn) ve sure (sn); eylem kesilmez.</summary>
    public float guardKnockbackSpeed = 5f;
    public float guardKnockbackSeconds = 0.12f;
    /// <summary>Gercek tehdit karsisinda bosa / yanlis yon Parry'nin Tempo kaybi (eski -6; P04 carpani olgu abonesinde).</summary>
    public float parryMissTempoLoss = 6f;
    /// <summary>
    /// Yakin dovus temasinda yaklasma yonu: temas noktasi yonunun agirligi (kalani saldirganin yonu; DefenseSector.BlendApproach).
    /// 0 = eski saldirgan merkezi, 1 = salt temas noktasi.
    /// </summary>
    public float meleeContactWeight01 = 0.35f;
    /// <summary>Manuel karsilik (Riposte): basarili Parry'den sonra o dusmana oyuncunun kendi isabetinin sayildigi sure (sn).</summary>
    public float riposteWindowSeconds = 1.0f;

    /// <summary>Sonuca bagli Kanli Kabul beklemesi (sn): bosa/yanlis yon/normal Parry ile ayni, Perfect bloodAcceptCooldownPerfect.</summary>
    public float BloodAcceptOutcomeCooldown(DefenseOutcomeClass outcome)
    {
        return outcome == DefenseOutcomeClass.Perfect ? bloodAcceptCooldownPerfect : ParryOutcomeCooldown(outcome);
    }

    /// <summary>Sonuca bagli Parry beklemesi (sn).</summary>
    public float ParryOutcomeCooldown(DefenseOutcomeClass outcome)
    {
        switch (outcome)
        {
            case DefenseOutcomeClass.Whiff: return parryCooldownWhiff;
            case DefenseOutcomeClass.WrongDirection: return parryCooldownWrongDirection;
            case DefenseOutcomeClass.Perfect: return parryCooldownPerfect;
            default: return parryCooldownNormal;
        }
    }

    /// <summary>Karsilanan isabetin gard tuketimi.</summary>
    public float GuardCost(ThreatForce force)
    {
        switch (force)
        {
            case ThreatForce.Light: return guardCostLight;
            case ThreatForce.Heavy: return guardCostHeavy;
            default: return guardCostNormal;
        }
    }

    /// <summary>
    /// Saldiri sirasinda serbest hareket carpani (tasarim 5): Hazirlik azalir (yonun tersine daha da), Taahhut/Darbe 0,
    /// Takip dusuk, Toparlanma alt evre ilerlemesiyle attackMoveRecoveryFrom'dan 1'e rampa. Saldiri yoksa 1.
    /// againstAim01: girdinin saldiri yonunun tersine olma derecesi (0 = yanal/ileri, 1 = tam ters).
    /// </summary>
    public float AttackMoveScale(ActionSubPhase phase, float phase01, float againstAim01)
    {
        switch (phase)
        {
            case ActionSubPhase.Prep:
            {
                float a = againstAim01 < 0f ? 0f : (againstAim01 > 1f ? 1f : againstAim01);
                return attackMovePrep * (1f - a * (1f - attackMovePrepAgainstAim));
            }
            case ActionSubPhase.Commit:
            case ActionSubPhase.Impact: return attackMoveCommitted;
            case ActionSubPhase.FollowThrough: return attackMoveFollowThrough;
            case ActionSubPhase.Recovery:
            {
                float t = phase01 < 0f ? 0f : (phase01 > 1f ? 1f : phase01);
                return attackMoveRecoveryFrom + (1f - attackMoveRecoveryFrom) * t;
            }
            default: return 1f;
        }
    }

    public float StartMultiplier(ActionContext c)
    {
        switch (c)
        {
            case ActionContext.Focused: return focusedStartMultiplier;
            case ActionContext.Transition: return transitionStartMultiplier;
            case ActionContext.Combined: return combinedStartMultiplier;
            default: return 1f;
        }
    }

    public float CooldownMultiplier(ActionContext c)
    {
        switch (c)
        {
            case ActionContext.Focused: return focusedCooldownMultiplier;
            case ActionContext.Transition: return transitionCooldownMultiplier;
            case ActionContext.Combined: return combinedCooldownMultiplier;
            default: return 1f;
        }
    }
}

[Serializable]
public class TempoEconomyRules
{
    // --- Savunma Butcesi (belge 8.2) ---
    /// <summary>V2 tek havuz. V3 okumaz (defensePoolBaseV3 + canli dusman + boss); asset uyumlulugu icin durur.</summary>
    public float defenseBudget = 24f;
    /// <summary>V2 kuresel ardisik basamak (+12/+8/+4/+0). V3 okumaz (defenseRepeatFactorsV3, rakip/hamle/aile basina).</summary>
    public float[] defenseStepFactors = { 1f, 0.6667f, 0.3333f, 0f };

    // --- V3 P9 uc katmanli Savunma Butcesi (tasarim 8.1; plan bolum 3). Hepsi yeni alan (asset'te yok, kod varsayilani) ---
    // Katman 1: tehdit kimligi tek odul. Katman 2: (rakip, hamle, savunma ailesi) tekrar carpani. Katman 3: karsilasma havuzu.
    /// <summary>Ayni (rakip, hamle, savunma ailesi) anahtarinin ardisik odul carpanlari: 1 / 0.6 / 0.3 / 0.1.</summary>
    public float[] defenseRepeatFactorsV3 = { 1f, 0.6f, 0.3f, 0.1f };
    /// <summary>Anahtar bu kadar sn kullanilmazsa bir basamak geri gelir (her 4 sn'de bir).</summary>
    public float defenseRepeatStepBackSecondsV3 = 4f;
    /// <summary>Karsilasma havuzu: taban + canli dusman basina + boss varsa ek.</summary>
    public float defensePoolBaseV3 = 30f;
    public float defensePoolPerEnemyV3 = 4f;
    public float defensePoolBossV3 = 30f;
    /// <summary>
    /// Savunmanin kendi gard baskisindan dogan kirilma (Parry baskisi): normal kirilma ilerlemesinin bu orani, rakip basina
    /// en cok pressureBreakMaxPerEnemyV3 kez (tasarim 8.1 "kontrollu degerlendirilmeli"). Asistan varsayimi.
    /// </summary>
    public float pressureBreakProgressMultV3 = 0.4f;
    public int pressureBreakMaxPerEnemyV3 = 2;

    // --- V3 P9 oyuncunun saldirisi karsilandi / ezildi: Tempo kaybi (tasarim 8.1 "T3/T4 dusman Parry'sinin ve ezici kaybin
    // cezasini silemez"). Hazne/Fermata karsilamaz (TempoChangeCause.Other). Asistan varsayimi. ---
    public float tempoLossEnemyBlockV3 = 0f;
    public float tempoLossEnemyParryV3 = 4f;
    public float tempoLossEnemyPerfectParryV3 = 8f;
    public float tempoLossClashCrushedV3 = 6f;
    public float tempoLossPlayerGuardBrokenV3 = 4f;
    /// <summary>Ilerleme degeri (1 = normal bir dusmanin tum cani kadar is) basina yenilenen butce.</summary>
    public float refillPerProgress = 24f;
    /// <summary>Tek bir ilerleme olayinin yenileyebilecegi en buyuk butce.</summary>
    public float maxRefillPerEvent = 10f;
    /// <summary>V2: bu kadar butce yenilenince kuresel basamak geri gelirdi. V3 okumaz (tekrar basamagi zamanla geri gelir).</summary>
    public float refillPerStepBack = 8f;

    // Ilerleme agirliklari
    public float progressGuardBreak = 0.35f;
    public float progressBalanceBreak = 0.25f;
    public float progressKill = 0.3f;
    /// <summary>Ayni dusmanda tekrarlanan gard kirma: deger / (1 + tekrar * bu).</summary>
    public float repeatBreakFalloff = 1f;

    // --- Alacak (asistan onerisi; kapatilabilir) ---
    public bool alacakEnabled = true;
    /// <summary>Butce yuzunden verilemeyen savunma Tempo'sunun alacaga yazilan orani.</summary>
    public float alacakRate = 0.5f;
    public float alacakCap = 12f;
    /// <summary>Yenilenen her butce puani basina tahsil edilen alacak.</summary>
    public float alacakPayoutPerRefill = 1f;

    // --- Savunma taban kazanclari ---
    public float gainParry = 6f;
    public float gainPerfectParry = 12f;
    public float gainDodge = 5f;
    public float gainLastMomentDodge = 9f;
    public float gainClash = 10f;
    public float gainBloodAccept = 8f;
    /// <summary>
    /// V3 Kanli Kabul (plan bolum 3: engellenen kismin %60'i, Perfect %100'u Tempo/Karsilik Gucu'ne): donusen hasarin
    /// (BloodAccept olgusunun buyuklugu) her puani bu kadar Tempo verir, tavanli. Duz gainBloodAccept V3 olgusunda okunmaz.
    /// Asistan varsayimi; Savunma Butcesi ayrica sinirlar.
    /// </summary>
    public float bloodAcceptTempoPerConvertedV3 = 1f;
    public float bloodAcceptTempoCapV3 = 16f;

    // --- Karsilik Gucu (belge 8.4) ---
    public float counterCap = 1.5f;
    public float counterParry = 0.10f;
    public float counterPerfectParry = 0.20f;
    public float counterDodge = 0.15f;
    public float counterLastMomentDodge = 0.30f;
    public float counterClash = 0.40f;
    public float counterBloodAccept = 0.25f;
    /// <summary>V3 Kanli Kabul Karsilik Gucu: donusen hasarin puani basina (20 donusen = eski duz 0.25), tavanli.</summary>
    public float bloodAcceptCounterPerConvertedV3 = 0.0125f;
    public float bloodAcceptCounterCapV3 = 0.4f;
    /// <summary>Ayni savunma turu ust uste gelirse kazanc her tekrarda bununla carpilir.</summary>
    public float counterRepeatFalloff = 0.5f;
    public float counterDecayDelay = 4f;
    public float counterDecayPerSecond = 0.1f;
    public float counterLossOnLightHit = 0.1f;
    public float counterLossOnHeavyHit = 0.3f;

    // --- V3 P5 Karsilik Gucu kaynak bilesimi (tasarim 8.4; plan P5; asistan varsayimi). Tek havuz, dort ayri bar degil ---
    /// <summary>
    /// Rakip basina tekrar azalmasi: ayni rakipten (aile fark etmez) havuz tuketilmeden gelen her ek kazanc bununla bir kez
    /// daha carpilir (Parry/Clash sirayla ayni dusmana karsi da azalir). Aile tekrari (counterRepeatFalloff) ile en guclusu.
    /// </summary>
    public float counterEnemyRepeatFalloffV3 = 0.7f;
    /// <summary>Harcanan bonusun can hasarina payi: Parry/Clash/Dash payi bu kadar, Kanli Kabul payi ayrica counterBloodHealthV3.</summary>
    public float counterHealthBaseV3 = 0.6f;
    /// <summary>Kanli Kabul payinin can hasarina ek orani (fiziksel hasar/baski; saf Kanli Kabul = bonus x 1.4).</summary>
    public float counterBloodHealthV3 = 0.8f;
    /// <summary>Clash payinin denge hasarina orani (saf Clash = denge x (1 + bonus x 1.5)).</summary>
    public float counterClashStabilityV3 = 1.5f;
    /// <summary>Parry payinin gard baskisina orani (saf Parry = gard baskisi x (1 + bonus x 2)).</summary>
    public float counterParryGuardV3 = 2f;
    /// <summary>Dash payi bu orana ulasirsa karsilik vurusu aciklik bulur (dusmanin aktif savunmasi o darbeyi karsilayamaz).</summary>
    public float counterDashOpeningShareV3 = 0.5f;
    /// <summary>Aciklik icin harcanan bonusun alt siniri (kirintiyla aciklik yok).</summary>
    public float counterOpeningMinBonusV3 = 0.1f;
    /// <summary>Parry payi bu orani gecerse vurus Parry karsiligi sayilir (isParryCounter / ParryCounter kaynagi).</summary>
    public float counterParryCounterShareV3 = 0.5f;

    // --- Baglamsal dusus (belge 8.3): TempoManager'in dusus hizina carpan ---
    public float decayActiveSuccess = 0f;
    public float decayReadingThreat = 0.35f;
    public float decayRecoveryOrRest = 0.1f;
    public float decayPassive = 1f;
    public float decayFleeing = 1.5f;
    public float activeSuccessHold = 1.5f;
    public float passiveAfterSeconds = 3f;
}

[Serializable]
public class ClashRules
{
    // Oran = oyuncu gucu / dusman gucu (belge 7.5)
    public float overwhelmAt = 1.5f;
    public float winAbove = 1.15f;
    public float evenFrom = 0.85f;
    /// <summary>
    /// V3 bes bant: oran bunun altindaysa ezici yenilgi (ClashCrushed), evenFrom ile arasi yenilgi. Plan bolum 3 tablosu
    /// (29 Kasim yumusatmasi: "yenilgi >=0,58; alti ezici yenilgi") kod varsayilanina ustundur.
    /// </summary>
    public float crushedBelowV3 = 0.58f;
    /// <summary>Zamanlama kalitesi 0..1; guce carpan olarak 1 - x .. 1 + x araliginda etki eder.</summary>
    public float timingSwing = 0.2f;
    public float[] tempoTierPower = { 1f, 1.05f, 1.12f, 1.2f, 1.3f };
    public float accentPower = 1.25f;
    public float heavyAttackPower = 1.3f;
    public float lightAttackPower = 0.85f;

    // --- V3 P5 fiziksel temas girdileri (tasarim 4.3; asistan varsayimi) ---
    /// <summary>
    /// Temas acisi ustunlugu (-1..1; karsi bicaga dik vuran taraf +): oranin 1 + x * ustunluk carpani. Kayan (bicak boyunca)
    /// temas zayif, kare (dik) temas guclu.
    /// </summary>
    public float angleSwingV3 = 0.12f;
    /// <summary>Rakip dengesi: dengesi bosalmis rakibin gucu (1 - x * (1 - denge01)) ile carpilir.</summary>
    public float balanceSwingV3 = 0.2f;
    /// <summary>
    /// Aci, denge ve momentumun oran uzerindeki toplam carpaninin sinirlari: hicbir birlesim tek basina garanti ezici sonuc
    /// uretmez (tasarim 4.3 "garanti ezici sonuc yok").
    /// </summary>
    public float minBiasV3 = 0.7f;
    public float maxBiasV3 = 1.35f;
}

/// <summary>
/// V3 P5 rakibe ozgu Clash momentumu (plan karari 2). Isaretli tek sayi (oyuncu lehine pozitif), rakip basina; baska rakibe
/// tasinmaz. Ezici sonuclar +-2, zafer/yenilgi +-1, dengeli zayif tarafa 0.25; 2.5 sn temassizliktan sonra 0.5/sn soner;
/// oyuncunun o rakibe basarili Parry'si rakip lehine momentumu 1 azaltir; lehine momentumu olan tarafin ayni yondeki sonraki
/// kazanci |m|/3 oraninda kuculur (kartopu freni). Hepsi yeni alan (asset'te yok, kod varsayilani gecerli).
/// </summary>
[Serializable]
public class ClashMomentumRules
{
    public float cap = 3f;
    /// <summary>Guc oranini puan basina kaydirir (oran x (1 + x * m)).</summary>
    public float powerPerPoint = 0.08f;
    public float crushingGain = 2f;
    public float winGain = 1f;
    public float evenGain = 0.25f;
    public float decayDelay = 2.5f;
    public float decayPerSecond = 0.5f;
    /// <summary>Oyuncunun o rakibe basarili Parry'si rakip lehine (negatif) momentumu bu kadar sifira ceker.</summary>
    public float parryReduce = 1f;
    /// <summary>
    /// Sonuc etkileri: lehine momentumu olan kazanan tarafin denge hasari, geri savurmasi ve rakibe verdigi sarsilma/ceza
    /// suresi puan basina bu kadar buyur (asistan varsayimi). Kaybeden oyuncunun ceza kilidi yalniz UZAR, momentumla kisalmaz.
    /// </summary>
    public float effectPerPoint = 0.08f;
    /// <summary>Zincirleme Clash: ayni rakiple, oyuncunun YENI bir saldirisiyla bu kadar sn icinde gelen kaybedilmemis Clash.</summary>
    public float chainWindowSeconds = 1.2f;
}

[Serializable]
public class ImpactRules
{
    // Siddet esikleri (0..1)
    public float normalFrom = 0.2f;
    public float heavyFrom = 0.5f;
    public float specialFrom = 0.78f;

    // Vurus duraklamasi araliklari, ms (belge 9.1)
    public float lightMinMs = 15f, lightMaxMs = 30f;
    public float normalMinMs = 30f, normalMaxMs = 50f;
    public float heavyMinMs = 50f, heavyMaxMs = 80f;
    public float specialMinMs = 70f, specialMaxMs = 120f;
    public float executionMinMs = 100f, executionMaxMs = 150f;

    /// <summary>Siradan guclu darbede toplam gercek zaman kesintisi ust siniri (ms).</summary>
    public float maxOrdinaryRealMs = 400f;
    /// <summary>Iki yavas cekim arasinda en az bu kadar gercek sn.</summary>
    public float slowMotionMinInterval = 1.2f;
    /// <summary>Tek saldirinin cok hedefli/cok isabetli duraklama sayisi siniri.</summary>
    public int maxHitstopsPerAttack = 2;
    public float slowMotionScale = 0.35f;
    public float slowMotionRealSeconds = 0.18f;

    // ----- F4: ImpactDirector (zaman, kamera). Eklemeli; kodda varsayilan, kural asset'inden duzenlenir -----
    /// <summary>Dunya duraklamasinda zaman olcegi (neredeyse donuk; 0 olmaz).</summary>
    public float hitstopScale = 0.04f;
    /// <summary>Iki dunya-geneli duraklama arasi en az gercek sn (Infaz haric); arkasindan gelen yerel donmaya duser.</summary>
    public float worldStopMinInterval = 0.09f;
    /// <summary>Infaz yavas cekimi gercek suresi (sn). Nadir olay: siradan tavana tabi degil.</summary>
    public float executionSlowSeconds = 0.35f;
    /// <summary>Sarsinti gucu (Cinemachine gurultu genligi) siddet 1'de.</summary>
    public float shakeMax = 6.5f;
    public float shakeSecondsMin = 0.12f, shakeSecondsMax = 0.3f;
    /// <summary>Darbe yonunde kamera tepmesinin tepe kaymasi (oyun birimi), siddet 1'de.</summary>
    public float impulsePeak = 0.3f;
    public float impulseStiffness = 220f, impulseDamping = 18f, impulseMaxOffset = 0.5f;
    /// <summary>Ortografik boyutun en cok kac oraninda kuculecegi (zoom), siddet 1'de.</summary>
    public float zoomMaxIn = 0.08f;
    /// <summary>Zoom darbe aninda tutulur (sn, gercek); girme ve cikma hizlari (1/sn).</summary>
    public float zoomHoldSeconds = 0.1f, zoomInRate = 30f, zoomOutRate = 7f;
    /// <summary>Zoom'da tehdit sahipleri ve oyuncu kadrajin bu orani icinde kalmali (0..1).</summary>
    public float visibleMargin = 0.72f;
    /// <summary>Derinlik kamerasinda gorunen zemin ana kameradan dar sayilir (guvenli tarafta kalmak icin).</summary>
    public float depthViewScale = 0.8f;
    /// <summary>Zoom hesabinda dikkate alinacak tehdit ufku (sn).</summary>
    public float threatHorizon = 2.5f;
}

/// <summary>
/// Combat V3 P4: arketip basina dusman aktif savunma profili (tasarim 3.3, 6.1; plan bolum 3 "Okunabilirlik esikleri").
/// V3 P10: blok, siyrilma, zirhli karsilik ve pasif gard esikleri BASKIYA (max(okuma, yuk)); Parry okumaya ya da yuke
/// (parryLoadThreshold); Perfect Parry yalniz okumaya bakar. 1'in ustu = o savunma yok. Kararlar zar degildir.
/// </summary>
[Serializable]
public struct EnemyDefenseProfile
{
    /// <summary>Blok (gard sayaci emer, oyuncu geri teper).</summary>
    public float blockThreshold;
    /// <summary>Parry (hasar yok, oyuncuya Parry cezasi).</summary>
    public float parryThreshold;
    /// <summary>Perfect Parry (agir ceza); parryThreshold'dan kucuk olamaz.</summary>
    public float perfectThreshold;
    /// <summary>Gorunur siyrilma (yan atilma hamlesi).</summary>
    public float slipThreshold;
    /// <summary>Zirhli karsilik (darbeyi zirhla alip karsi vurus hamlesi).</summary>
    public float armoredThreshold;
    /// <summary>
    /// Pasif gard (EnemyBase.IsDefenseGuardActive) bu okunabilirlikte kalkar. 0 ya da alti = her zaman (fiziksel kalkan),
    /// 1'in ustu = hic (yalniz acik gard hamlesi / blok karari).
    /// </summary>
    public float guardUpThreshold;
    /// <summary>
    /// V3 P10 inceleme (#7): pasif gardin YUK esigi (okuma guardUpThreshold'a bakar). 0 ve alti = guardUpThreshold (alan
    /// eklenmeden kurulan profiller). Kalkis gorunurdur ve kaldiran saldiri gardlanmaz (EnemyPassiveGuardTell).
    /// </summary>
    public float guardUpLoadThreshold;
    /// <summary>Parry tepkisinden sonra karar gecikmesi (sn): normal / Perfect (Perfect normalden kisa olmaz).</summary>
    public float parryDecisionDelay;
    public float perfectParryDecisionDelay;
    /// <summary>Bosta ve toparlanmada donus hizi (derece/sn); 0 = sinifin kendi degeri.</summary>
    public float turnDegreesPerSecond;
    public float recoverTurnDegreesPerSecond;
    /// <summary>Hedef bu acidan (derece) daha arkadaysa donus behindTurnDelay sn bekler (kalkan 180 derece aninda donmez).</summary>
    public float behindTurnDelay;
    /// <summary>Normal Parry ile kesildikten sonra geri cekilme suresi (sn; Melee "geri cekilir"). 0 = yok.</summary>
    public float parryRetreatSeconds;
    /// <summary>
    /// V3 P10 (kullanici duzeltmesi 2026-11-30): Parry YUK kanaliyla da acilir (AttackPressure.Load bu degere ulasinca;
    /// okuma parryThreshold'u gecmese de). Parry kimlikli profillerde var; 1'in ustu ya da 0 ve alti = yok (alan eklenmeden
    /// kurulan profillerin varsayilani 0'dir: yuk Parry'si acmaz). Perfect Parry yuk ile ACILMAZ (yalniz okuma).
    /// </summary>
    public float parryLoadThreshold;

    /// <summary>Yuk kanaliyla Parry tanimli mi (0 &lt; esik &lt;= 1).</summary>
    public bool HasLoadParry => parryLoadThreshold > 0f && parryLoadThreshold <= 1f;

    public static EnemyDefenseProfile None(float decision = 0.35f, float perfectDecision = 0.6f)
    {
        return new EnemyDefenseProfile
        {
            blockThreshold = 2f, parryThreshold = 2f, perfectThreshold = 2f, slipThreshold = 2f, armoredThreshold = 2f,
            guardUpThreshold = 0f, parryDecisionDelay = decision, perfectParryDecisionDelay = perfectDecision,
            parryLoadThreshold = 2f
        };
    }
}

/// <summary>
/// Combat V3 P6 Assassin gizlilik katmanlari (tasarim 6.1): konumlanmada neredeyse gorunmez, hazirlikta kisa siluet + ses,
/// atilmada belirgin, toparlanmada acik; yalniz Assassin'ler (ya da az dusman) kalinca kismi gorunurluk. Alfa 0.5'in alti
/// 3D modelde golge siluetidir (EnemyAnimatorDriver); golgenin opakligi alfayla artar (kismi gorunurluk gercekten gorunur).
/// </summary>
[Serializable]
public class StealthRules
{
    public float hiddenAlpha = 0f;
    /// <summary>Az dusman / yalniz Assassin'ler kaldi: golge belirgin.</summary>
    public float partialAlpha = 0.3f;
    /// <summary>Hazirligin ilk kismi: kisa siluet (ses ipucuyla).</summary>
    public float silhouetteAlpha = 0.45f;
    public float visibleAlpha = 1f;
    /// <summary>Hazirligin bu oranindan sonra tam gorunur (atilma taahhudu; uyari okunur kalir).</summary>
    public float revealAt01 = 0.5f;
    /// <summary>Toparlanma bittikten sonra bu kadar sn daha acik (gizlenmeye donus gorulur).</summary>
    public float exposedTailSeconds = 0.4f;
    /// <summary>Parry'lenince gizlilik bu kadar sn bozulur: normal / Perfect (Perfect daha uzun).</summary>
    public float parryRevealSeconds = 0.9f;
    public float perfectParryRevealSeconds = 2.2f;
    /// <summary>Kaybedilen Clash / ezilen atilma gizliligi bozar (sn).</summary>
    public float clashRevealSeconds = 1.4f;
    /// <summary>Odada bu kadar ya da daha az dusman kalinca kismi gorunurluk (eski kural).</summary>
    public int fewEnemiesPartial = 3;
}

/// <summary>Combat V3 P6 Berserker elit momentum ofkesi: isabet, Parry'ye dayanan zincir ve kazanilan Clash ofke biriktirir.</summary>
[Serializable]
public class RageRules
{
    public float threshold = 2f;
    public float maxStacks = 4f;
    public float gainHit = 1f;
    public float gainChainSurvived = 1f;
    public float gainArmoredHit = 0.5f;
    /// <summary>Son kazanimdan bu kadar sn sonra soner, saniyede decayPerSecond.</summary>
    public float decayDelay = 3f;
    public float decayPerSecond = 0.6f;
    /// <summary>Dusman bakisindan Clash momentumu bu degerin ustundeyse ofke etkin (fiziksel momentum).</summary>
    public float momentum = 1f;
}

/// <summary>
/// Combat V3 P4 dusman savunmasi ve tepki sayilari (asistan varsayimi; plan bolum 3 tablosu ustundur, tablonun susdugu
/// yerde combat-v3-hamle-taslagi-gemini.md bolum 2 baslangic verisi). Hepsi yeni alan.
/// </summary>
[Serializable]
public class EnemyDefenseRules
{
    // --- Ritim okuma (plan karari 1): AttackPressure ---
    /// <summary>Iki gozlenen saldiri arasi bu kadar sn'den uzunsa ritim bozulur (bekleme): okuma sifirlanir.</summary>
    public float breakGapSeconds = 1.3f;
    /// <summary>Kurulmus ritimde yeni aralik beklenenden bu orandan fazla sapinca ritim bozulur.</summary>
    public float tempoBreakRatio = 0.4f;
    /// <summary>Kurulmus yonde (bileske >= directionEstablishedR) yeni gelis bu kadar derece saparsa ritim bozulur.</summary>
    public float directionBreakDegrees = 50f;
    public float directionEstablishedR = 0.85f;
    /// <summary>Ritim / kalip bu puanin ustundeyse "kurulmus" sayilir (bozan saldiri okumayi sifirlar).</summary>
    public float establishedScore = 0.6f;
    /// <summary>Aralik duzenliligi: ortalamaya gore sapma bu orana ulasinca duzenlilik 0.</summary>
    public float regularityTolerance = 0.35f;
    /// <summary>Bu araliktan hizli saldiri tam baski; breakGapSeconds'a yaklastikca duzenlilik puaninin %40'i kadar azalir.</summary>
    public float fastIntervalSeconds = 0.45f;
    /// <summary>Okunabilirligin tam guvene ulastigi gozlem sayisi (3 gozlemde 1/3, 4'te 2/3, 5'te tam).</summary>
    public int fullConfidenceSamples = 5;
    /// <summary>Bilesen agirliklari: aralik duzenliligi, hamle tekrari, ayni yon, isabet serisi.</summary>
    public float weightRegularity = 0.40f;
    public float weightRepetition = 0.25f;
    public float weightDirection = 0.20f;
    public float weightHits = 0.15f;
    /// <summary>Bu kadar ardisik isabet tam puan.</summary>
    public int hitStreakFull = 3;
    /// <summary>Dusman savununca okuma kismen sifirlanir: son bu kadar gozlem kalir.</summary>
    public int keepAfterDefense = 2;

    // --- V3 P10 Saldiri Baskisi YUK kanali (kullanici duzeltmesi 2026-11-30; plan P10, plan karari 1'in yerine) ---
    // Yuk "ne kadar dovuluyorum": bu dusmana yonelen her taahhut edilmis saldiri arttirir; ritim, hamle ve yonden bagimsizdir
    // (hicbir RhythmBreak yuku sifirlamaz). Yeni alanlar: asset'te yok, kod varsayilani gecerli. Asistan varsayimi.
    /// <summary>Saldiri basina yuk artisi: hafif/normal, agir ya da Vurgu, Dash+saldiri (en buyugu gecerli).</summary>
    public float loadPerAttack = 0.22f;
    public float loadPerHeavy = 0.30f;
    public float loadPerDashAttack = 0.26f;
    /// <summary>
    /// Son gozlenen saldiridan bu kadar sn sonra yuk saniyede loadDecayPerSecond soner (beklemek baskiyi keser). V3 P10
    /// inceleme (#6): 0.18 -> 0.35: 1.5 sn bekleme bir vurustan fazla yuk siler, 3 sn bekleme uclu seriyi tamamen siler
    /// (vur-kac acik kalir); 0.6 sn'den sik spam hic sonmez.
    /// </summary>
    public float loadDecayDelay = 0.6f;
    public float loadDecayPerSecond = 0.35f;
    /// <summary>
    /// V3 P10 inceleme (#4, tasarim 3.3): yenilik indirimi. Hamle sekli yuke yazan son loadNoveltyMemory saldirida yoksa artis
    /// loadNovelMoveScale ile, gelis yonu onceki saldiridan loadNovelAngleDegrees'ten fazla saptiysa loadNovelAngleScale ile
    /// carpilir. Zamanlama yuku azaltmaz; taban 0.75 x 0.75 &gt; 0 oldugundan duzensiz spam savunmayi yine kapatamaz.
    /// </summary>
    public int loadNoveltyMemory = 3;
    public float loadNovelMoveScale = 0.75f;
    public float loadNovelAngleDegrees = 40f;
    public float loadNovelAngleScale = 0.75f;
    /// <summary>Bu dusman savununca yuk bu kadar duser (her vurusu karsilamasin; savunmadan sonra kisa nefes).</summary>
    public float loadDefendedDrop = 0.35f;
    /// <summary>Oyuncu bu dusmanin saldirisini basariyla savununca yuk bu carpanla kalir (yariya iner).</summary>
    public float loadPlayerDefenseKeep = 0.5f;

    // --- Savunma karari ---
    /// <summary>
    /// Okuma esigi gecilince savunma durusu bu kadar sn gorunur kalir; durusu ilk gosteren saldiri karsilanmaz, durus
    /// gorunurken ayni ritimde gelen SONRAKI saldiri karsilanir (savunma onceden belli olur).
    /// </summary>
    public float readyHoldSeconds = 1.2f;
    /// <summary>Durus gorunur olduktan en az bu kadar sn sonra gelen temas karsilanir (otomatik Parry hissi olmasin).</summary>
    public float minReactionSeconds = 0.1f;
    /// <summary>
    /// V3 P6 acikca isaretli savunma durusu (blok/Parry durusu): oyuncu saldirisi durus GORUNDUKTEN (hazirlik basi) en az bu
    /// kadar sn sonra taahhut edildiyse karsilanir. Durus gorunmeden once taahhut edilen, artik iptal edilemeyen saldiri
    /// durusla karsilanmaz (savunma onceden belli olur; asistan varsayimi).
    /// </summary>
    public float stanceTellLeadSeconds = 0.2f;
    /// <summary>Savunma yalniz on yaydan gelen saldiriya (yari aci, derece): yan/arka konum alternatif cozum.</summary>
    public float defenseArcHalfDegrees = 70f;
    /// <summary>Saldiri gozlem konisi: oyuncunun nisan yayi yarisina eklenen pay (derece) ve erisime eklenen pay (birim).</summary>
    public float observeArcSlackDegrees = 25f;
    public float observeReachSlack = 1f;

    // --- Blok gard baskisi (hafif saldiri dusuk baski) ---
    public float blockGuardMultLight = 0.6f;
    public float blockGuardMultNormal = 1f;
    public float blockGuardMultHeavy = 1.5f;
    /// <summary>Oyuncunun geri tepme hizi (birim/sn): blok / Parry / Perfect Parry.</summary>
    public float reboundSpeedBlock = 4f;
    public float reboundSpeedParry = 5.5f;
    public float reboundSpeedPerfect = 7f;

    // --- Parry tepkisi ---
    /// <summary>Gardsiz hedefte Parry gard baskisinin dengeye gecen orani (tepki yine anlamli).</summary>
    public float parryGuardlessBalanceFactor = 0.5f;
    /// <summary>Normal Parry'ye dayanan zincirin sonraki adimlarinin hasar carpani (Berserker "zincir gucu azalir").</summary>
    public float weakenedChainDamage = 0.75f;

    // --- Vurusla kesilme (tasarim 1.2 "sol tik spami"; plan P4) ---
    /// <summary>Hafif vurus irkilmesinden sonra bu kadar sn yeni hafif irkilme yok (surekli sersemletme yok).</summary>
    public float flinchImmunitySeconds = 0.9f;

    // --- Zirhli karsilik ---
    /// <summary>Zirhli karsilik hazirliginda alinan can hasari azaltma orani ve denge hasari carpani.</summary>
    public float armoredDamageReduction = 0.4f;
    public float armoredStabilityMultiplier = 0.5f;

    // --- Erisim (tasarim 5: yaklasma ile darbe ayri) ---
    /// <summary>Yakin dovus hamlesi en cok erisimin bu orani + atilma mesafesi uzakta baslar (darbe menzili = gercek erisim).</summary>
    public float strikeRangeOfReach = 0.92f;
    public float backAngleDegrees = 120f;

    // --- Arketip profilleri (plan bolum 3; elit ve donus/gecikme sayilari Gemini taslagi bolum 2) ---
    public EnemyDefenseProfile melee = new EnemyDefenseProfile
    {
        blockThreshold = 0.80f, parryThreshold = 2f, perfectThreshold = 2f, slipThreshold = 2f, armoredThreshold = 2f,
        guardUpThreshold = 2f, parryDecisionDelay = 0.45f, perfectParryDecisionDelay = 0.70f,
        turnDegreesPerSecond = 220f, recoverTurnDegreesPerSecond = 90f, parryRetreatSeconds = 0.5f, parryLoadThreshold = 2f
    };
    public EnemyDefenseProfile meleeElite = new EnemyDefenseProfile
    {
        blockThreshold = 0.65f, parryThreshold = 2f, perfectThreshold = 2f, slipThreshold = 2f, armoredThreshold = 2f,
        guardUpThreshold = 2f, parryDecisionDelay = 0.38f, perfectParryDecisionDelay = 0.60f,
        turnDegreesPerSecond = 240f, recoverTurnDegreesPerSecond = 100f, parryRetreatSeconds = 0.4f, parryLoadThreshold = 2f
    };
    public EnemyDefenseProfile duelist = new EnemyDefenseProfile
    {
        blockThreshold = 2f, parryThreshold = 0.55f, perfectThreshold = 0.82f, slipThreshold = 2f, armoredThreshold = 2f,
        guardUpThreshold = 0.30f, guardUpLoadThreshold = 0.50f, parryDecisionDelay = 0.30f, perfectParryDecisionDelay = 0.55f,
        turnDegreesPerSecond = 280f, recoverTurnDegreesPerSecond = 130f, parryLoadThreshold = 0.85f
    };
    public EnemyDefenseProfile duelistElite = new EnemyDefenseProfile
    {
        blockThreshold = 2f, parryThreshold = 0.48f, perfectThreshold = 0.75f, slipThreshold = 2f, armoredThreshold = 2f,
        guardUpThreshold = 0.25f, guardUpLoadThreshold = 0.45f, parryDecisionDelay = 0.25f, perfectParryDecisionDelay = 0.50f,
        turnDegreesPerSecond = 300f, recoverTurnDegreesPerSecond = 140f, parryLoadThreshold = 0.75f
    };
    public EnemyDefenseProfile warden = new EnemyDefenseProfile
    {
        blockThreshold = 0.55f, parryThreshold = 2f, perfectThreshold = 2f, slipThreshold = 2f, armoredThreshold = 2f,
        guardUpThreshold = 0f, parryDecisionDelay = 0.40f, perfectParryDecisionDelay = 0.65f,
        turnDegreesPerSecond = 110f, recoverTurnDegreesPerSecond = 60f, behindTurnDelay = 0.35f, parryLoadThreshold = 2f
    };
    public EnemyDefenseProfile wardenElite = new EnemyDefenseProfile
    {
        blockThreshold = 0.50f, parryThreshold = 2f, perfectThreshold = 2f, slipThreshold = 2f, armoredThreshold = 2f,
        guardUpThreshold = 0f, parryDecisionDelay = 0.35f, perfectParryDecisionDelay = 0.60f,
        turnDegreesPerSecond = 120f, recoverTurnDegreesPerSecond = 65f, behindTurnDelay = 0.3f, parryLoadThreshold = 2f
    };
    public EnemyDefenseProfile assassin = new EnemyDefenseProfile
    {
        blockThreshold = 2f, parryThreshold = 2f, perfectThreshold = 2f, slipThreshold = 0.60f, armoredThreshold = 2f,
        guardUpThreshold = 2f, parryDecisionDelay = 0.35f, perfectParryDecisionDelay = 0.65f,
        turnDegreesPerSecond = 340f, recoverTurnDegreesPerSecond = 150f, parryLoadThreshold = 2f
    };
    public EnemyDefenseProfile assassinElite = new EnemyDefenseProfile
    {
        blockThreshold = 2f, parryThreshold = 2f, perfectThreshold = 2f, slipThreshold = 0.52f, armoredThreshold = 2f,
        guardUpThreshold = 2f, parryDecisionDelay = 0.30f, perfectParryDecisionDelay = 0.55f,
        turnDegreesPerSecond = 360f, recoverTurnDegreesPerSecond = 160f, parryLoadThreshold = 2f
    };
    public EnemyDefenseProfile berserker = new EnemyDefenseProfile
    {
        blockThreshold = 2f, parryThreshold = 2f, perfectThreshold = 2f, slipThreshold = 2f, armoredThreshold = 0.70f,
        guardUpThreshold = 2f, parryDecisionDelay = 0.30f, perfectParryDecisionDelay = 0.60f,
        turnDegreesPerSecond = 170f, recoverTurnDegreesPerSecond = 75f, parryLoadThreshold = 2f
    };
    public EnemyDefenseProfile berserkerElite = new EnemyDefenseProfile
    {
        blockThreshold = 2f, parryThreshold = 2f, perfectThreshold = 2f, slipThreshold = 2f, armoredThreshold = 0.62f,
        guardUpThreshold = 2f, parryDecisionDelay = 0.25f, perfectParryDecisionDelay = 0.55f,
        turnDegreesPerSecond = 185f, recoverTurnDegreesPerSecond = 80f, parryLoadThreshold = 2f
    };
    /// <summary>Profili olmayan turler (menzilliler, destekler, Colossus, boss): okumayla savunma yok, sinifin donusu.</summary>
    public EnemyDefenseProfile fallback = EnemyDefenseProfile.None();

    // --- V3 P6: arketip kimlikleri (yeni alanlar; asset'te yok, kod varsayilani gecerli) ---
    /// <summary>Assassin gizlilik katmanlari (tasarim 6.1 Assassin regresyonu).</summary>
    public StealthRules stealth = new StealthRules();
    /// <summary>Berserker elit momentum ofkesi (tasarim 6.3).</summary>
    public RageRules rage = new RageRules();
    /// <summary>Atilma oncusu olan saldiri govdeyi hedefe erisimin bu orani kalana dek tasir (iceri gecmez; yon taahhutte sabit).</summary>
    public float leadLungeStopOfReach = 0.55f;

    // --- V3 P8: cifte kirilma (tasarim 3.4, 6.4; yeni alan, asset'te yok) ---
    public DoubleBreakTuning doubleBreak = new DoubleBreakTuning();

    /// <summary>Saldiri agirligina gore blok gard baskisi carpani (hafif dusuk).</summary>
    public float BlockGuardMultiplier(bool light, bool heavy)
    {
        return heavy ? blockGuardMultHeavy : (light ? blockGuardMultLight : blockGuardMultNormal);
    }
}

/// <summary>
/// Combat V3 P8 cifte kirilma (gard + denge birlikte): buyuk aciklik. Sinif dizileri Normal / Elit / MiniBoss / Boss.
/// Asistan varsayimi; hepsi yeni alan.
/// </summary>
[Serializable]
public class DoubleBreakTuning
{
    /// <summary>Acikligin suresi (sn): denge kirilmasi bu sureye uzar (Broken durumu ve hasar carpani dahil).</summary>
    public float[] openingByClass = { 1.6f, 1.9f, 2.2f, 2.4f };
    /// <summary>Iki cifte kirilma acikligi arasi en az sure (sn; tekrar kontrol siniri). Arada kirilmalar olagan kalir.</summary>
    public float[] gapByClass = { 0f, 4f, 8f, 12f };
    /// <summary>Aciklik boyunca alinan can hasari carpani (ozel bitiris potansiyeli; bagisiklik degil, ek firsat).</summary>
    public float openingDamageTakenMultiplier = 1.25f;
}

/// <summary>
/// Combat V3 P8 Boss V3 (tasarim 6.4; plan P8). Okunabilirlik esikleri boss kimligine gore (plan bolum 3 "boss profil
/// verisi"); BossProfileSO kimligi secebilir, secmezse profil iceriginden turetilir. Hepsi yeni alan; asistan varsayimi.
/// </summary>
[Serializable]
public class BossRules
{
    /// <summary>Kilic ustasi: Parry / Perfect, blok yok (Insan golgesi ayrica siyrilir).</summary>
    public EnemyDefenseProfile technical = new EnemyDefenseProfile
    {
        blockThreshold = 2f, parryThreshold = 0.55f, perfectThreshold = 0.80f, slipThreshold = 2f, armoredThreshold = 2f,
        guardUpThreshold = 2f, parryDecisionDelay = 0.30f, perfectParryDecisionDelay = 0.55f, behindTurnDelay = 0.15f, parryLoadThreshold = 0.85f
    };
    /// <summary>Disiplinli: blok, Parry, Perfect (gard durusu olan profiller).</summary>
    public EnemyDefenseProfile disciplined = new EnemyDefenseProfile
    {
        blockThreshold = 0.45f, parryThreshold = 0.62f, perfectThreshold = 0.88f, slipThreshold = 2f, armoredThreshold = 2f,
        guardUpThreshold = 2f, parryDecisionDelay = 0.35f, perfectParryDecisionDelay = 0.60f, behindTurnDelay = 0.2f, parryLoadThreshold = 0.85f
    };
    /// <summary>Fiziksel hukumdar: yalniz blok; ustunlugu Clash momentumundan (UtilityBrain.MomentumFactor).</summary>
    public EnemyDefenseProfile physical = new EnemyDefenseProfile
    {
        blockThreshold = 0.50f, parryThreshold = 2f, perfectThreshold = 2f, slipThreshold = 2f, armoredThreshold = 2f,
        guardUpThreshold = 2f, parryDecisionDelay = 0.40f, perfectParryDecisionDelay = 0.65f, behindTurnDelay = 0.25f, parryLoadThreshold = 2f
    };
    /// <summary>
    /// Vahsi (Iblis golgesi): gec Parry, Perfect yok. V3 P10 inceleme (#3/#9, plan P10 profil listesine eklendi): bu kimligin
    /// blok/siyrilma/zirhli karsiligi yok; yuk Parry'si (0.90, teknikten gec) olmasa duzensiz spam onu hic savunmasiz birakir
    /// (kullanici kurali). Perfect yine yalniz okumayla (zaten yok).
    /// </summary>
    public EnemyDefenseProfile feral = new EnemyDefenseProfile
    {
        blockThreshold = 2f, parryThreshold = 0.70f, perfectThreshold = 2f, slipThreshold = 2f, armoredThreshold = 2f,
        guardUpThreshold = 2f, parryDecisionDelay = 0.30f, perfectParryDecisionDelay = 0.55f, behindTurnDelay = 0.1f, parryLoadThreshold = 0.90f
    };
    /// <summary>
    /// Insan golgesi gorunur siyrilma baski esigi (V3 P10: max(okuma, yuk); profil v3SlipThreshold negatifse). Eski olasilik alani (mirrorSidestepChance)
    /// V3'te okunmaz (asset tuzagi); 0.59 eski 0.35 verisinin onceki karsiligidir.
    /// </summary>
    public float mirrorSlipThreshold = 0.59f;

    /// <summary>Saldiri / zincir bittikten sonra acik pencere (sn): aktif savunma yok. Iska daha uzun acik birakir.</summary>
    public float openAfterAttackSeconds = 0.45f;
    public float openAfterWhiffSeconds = 0.85f;

    /// <summary>Tekrar kontrol siniri: her kontrol (Parry kesmesi, Clash kesmesi) sonrakini bu oranda kisaltir, taban floor.</summary>
    public float fatiguePerStack = 0.22f;
    public float fatigueFloor = 0.45f;
    public float fatigueDecayDelay = 1.5f;
    public float fatigueDecayPerSecond = 0.5f;

    /// <summary>Dal kosullari: yakin / uzak mesafe (birim) ve momentum ustunlugu esigi (boss bakisi).</summary>
    public float nearDistance = 1.4f;
    public float farDistance = 3.4f;
    public float momentumLead = 0.75f;

    /// <summary>Odada bu kadar canli dusman varken boss yeni destekci cagirmaz (kapasite).</summary>
    public int summonRoomCap = 6;
    /// <summary>Eski iki fazli profil: 2. faz can esiginde ya da 1. fazda bu kadar gard kirilinca (0 = yalniz can).</summary>
    public int legacyPhaseGuardBreaks = 3;
}

/// <summary>
/// Combat V3 P7 savunulabilirlik modeli (StrikeFairness; tasarim 6.2). Oyuncunun savunma sureleri ActionRules'tan gelir;
/// burada yalniz modelin kendi temkin paylari durur. Hepsi yeni alan (asset'te yok, kod varsayilani gecerli). Asistan varsayimi.
/// </summary>
[Serializable]
public class StrikeFairnessRules
{
    /// <summary>
    /// Yon payi (derece): tek pencere / Gard ayni anda yalniz (sektor yari acisi - bu pay) icindeki darbeleri karsilar.
    /// Yakin dovus temasi saldirgan yonunden kayabilir (ActionRules.meleeContactWeight01); temkinli taraf.
    /// </summary>
    public float sectorMarginDegrees = 10f;
    /// <summary>Mermi bu kadar sn ya da daha uzun ucuyorsa hareket kilidi yokken konum degistirerek kacinilir.</summary>
    public float projectileSidestepSeconds = 0.45f;
    /// <summary>Hizi bilinmeyen atislarda varsayilan mermi hizi (birim/sn; Projectile.speed varsayilani 10).</summary>
    public float defaultProjectileSpeed = 9f;
    /// <summary>
    /// Gelecek darbede pencere / dokunulmazlik kenar payi (sn): zincir adimi ve girdi bir iki kare kayabilir; kenara dusen
    /// darbe guvenilir karsilanmis sayilmaz.
    /// </summary>
    public float timingMarginSeconds = 0.02f;
}

/// <summary>Uc kural kumesi bir arada; oyunda CombatCore.Rules ile okunur.</summary>
[Serializable]
public class CombatCoreRules
{
    /// <summary>V3 P7: savunulabilirlik modelinin temkin paylari (yeni alan; asset'te yoksa kod varsayilani).</summary>
    public StrikeFairnessRules fairness = new StrikeFairnessRules();
    public ActionRules action = new ActionRules();
    public TempoEconomyRules tempo = new TempoEconomyRules();
    public ClashRules clash = new ClashRules();
    public ImpactRules impact = new ImpactRules();
    /// <summary>V3 P4: dusman aktif savunmasi, ritim okuma ve tepki sayilari (yeni alan; asset'te yoksa kod varsayilani).</summary>
    public EnemyDefenseRules enemy = new EnemyDefenseRules();
    /// <summary>V3 P5: rakibe ozgu Clash momentumu (yeni alan; asset'te yoksa kod varsayilani).</summary>
    public ClashMomentumRules clashMomentum = new ClashMomentumRules();
    /// <summary>V3 P8: Boss V3 (savunma kimlikleri, acik pencere, kontrol siniri, dal kosullari; yeni alan).</summary>
    public BossRules boss = new BossRules();
}
