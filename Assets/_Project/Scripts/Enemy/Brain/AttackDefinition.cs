using System;
using System.Collections.Generic;

public enum AttackHeight
{
    Mid = 0,
    Low = 1,
    High = 2,
}

/// <summary>Zeka seviyesi (belge 10.1): karsilasma ici uyumun derinligi.</summary>
public enum EnemyIntelligence
{
    /// <summary>Icgudusel: yalniz mesafe ve tehdit.</summary>
    Instinct = 0,
    /// <summary>Egitimli: gard, konum, karsilik.</summary>
    Trained = 1,
    /// <summary>Veteran: oyuncunun son tekrarlarini okur.</summary>
    Veteran = 2,
    /// <summary>Usta: aldatmaca ve koordinasyon.</summary>
    Master = 3,
}

/// <summary>Hamlenin hangi oyuncu aliskanligina cevap oldugu; puanlamada kullanilir.</summary>
[Flags]
public enum AttackTag
{
    None = 0,
    /// <summary>Surekli Parry'ye karsi: gecikmeli vurus, sahte hamle.</summary>
    AntiParry = 1 << 0,
    /// <summary>Surekli Dash'e karsi: mesafe kapatma, sinirli takip.</summary>
    AntiDash = 1 << 1,
    /// <summary>Surekli saldiriya karsi: gard, karsilik.</summary>
    AntiAggression = 1 << 2,
    /// <summary>Uzaklasmaya karsi: alan kontrolu, atilma.</summary>
    AntiRetreat = 1 << 3,
    /// <summary>Ayni komboya karsi: konumsal savunma, yan adim.</summary>
    AntiRepeat = 1 << 4,
    /// <summary>Saldiri degil: gard al, konumlan, destekle (tehdit maliyeti 0).</summary>
    NonAttack = 1 << 5,
    /// <summary>Sahte hamle: taahhut oncesi penceresinde iptal edilip baska hamleye doner.</summary>
    Feint = 1 << 6,
    /// <summary>Zincirin parcasi: tek basina secilmez, bir onceki hamlenin devami.</summary>
    FollowUp = 1 << 7,
}

/// <summary>
/// Bir dusman hamlesinin verisi (belge 9.5 "saldiri metadata'si" + 10). Icerik ScriptableObject'te ya da kod
/// varsayilaninda durur; karar motoru, tehdit defteri, direktor, uyari ve animasyon ayni kaydi okur.
/// Hareket sekli (AttackMotion) animasyon ve yay yonu icindir ve motionIndex olarak saklanir ki bu dosya saf kalsin
/// (AttackMotion enum'unun tam sayi degeri).
/// </summary>
[Serializable]
public class AttackDefinition
{
    public string id = "attack";
    /// <summary>AttackMotion enum degeri (0 = Auto).</summary>
    public int motionIndex;
    public AttackHeight height = AttackHeight.Mid;
    public ThreatWeight weight = ThreatWeight.Light;
    public AttackTag tags = AttackTag.None;

    // Savunma uyumlulugu
    public bool parryable = true;
    public bool clashable = true;
    public bool dodgeable = true;
    /// <summary>Carpisma gucu; 1 = normal vurus.</summary>
    public float clashPower = 1f;

    // Evreler (sn). Hazirlik ASLA baskiyla kisalmaz (adalet kurali); yalniz FairWindup alt siniri uygulanir.
    public float windup = 0.5f;
    public float active = 0.14f;
    public float recovery = 0.6f;
    /// <summary>Hazirligin bu oranindan sonra hamle degistirilemez ve iptal edilemez (0..1).</summary>
    public float commitAt01 = 0.35f;
    /// <summary>Hazirlik basindan itibaren hedefi izleme suresi (sn); sonrasi yon kilitli.</summary>
    public float trackSeconds = 0.25f;
    /// <summary>Izleme sirasinda en yuksek donus hizi (derece/sn).</summary>
    public float trackDegreesPerSecond = 220f;

    // Kullanim kosullari
    public float minRange = 0f;
    public float maxRange = 2.2f;
    public float cooldown = 2.5f;
    /// <summary>En dusuk zeka seviyesi.</summary>
    public EnemyIntelligence minIntelligence = EnemyIntelligence.Instinct;

    // Etki
    public float damageMultiplier = 1f;
    public float reach = 2.1f;
    public float arcDegrees = 90f;
    /// <summary>Tehdit butcesi maliyeti (belge 10.3): hafif 1, agir 2, alan 3, saldiri degil 0.</summary>
    public int threatCost = 1;
    /// <summary>Puanlamadaki taban agirlik.</summary>
    public float baseWeight = 1f;
    /// <summary>Bu hamleden sonra zincirlenebilecek hamlenin kimligi (bos = yok).</summary>
    public string followUpId = "";

    // Yurutme ayrintilari (F3)
    /// <summary>Taahhut edilmis hamle kisa sendelemeyle kesilmez (yalniz gard/denge kirilmasi keser).</summary>
    public bool superArmor;
    /// <summary>Yalniz oyuncu GORUNUR bicimde saldirirken secilebilir (karsilik). Girdi okumaz: eylem durumu.</summary>
    public bool requiresPlayerAttack;
    /// <summary>Sahte hamle (Feint) iptal ani: hazirligin bu orani (0..1). commitAt01'den kucuk olmali.</summary>
    public float feintAt01 = 0f;
    /// <summary>Taahhut sirasinda hedefe dogru kayma (birim; saplama/atilma). 0 = yerinde.</summary>
    public float lungeDistance;
    /// <summary>Isabet olursa oyuncunun sendeleme suresi (sn); 0 = yok.</summary>
    public float playerStagger;
    /// <summary>Dusman bu hamlenin hazirliginda gardini kaldirir (gard durusu, karsilik).</summary>
    public bool guardDuringWindup;

    /// <summary>Bagimsiz kopya (asset verisi calisma aninda degismesin).</summary>
    public AttackDefinition Clone() { return (AttackDefinition)MemberwiseClone(); }

    public bool IsAttack { get { return (tags & AttackTag.NonAttack) == 0; } }
    public bool Has(AttackTag t) { return (tags & t) != 0; }
    public float Total { get { return windup + active + recovery; } }

    public static int DefaultCost(ThreatWeight w)
    {
        switch (w)
        {
            case ThreatWeight.Heavy: return 2;
            case ThreatWeight.Area: return 3;
            default: return 1;
        }
    }

    /// <summary>Saldiri agir mi (kizil uyari; adil uyari alt siniri agir tabandir)?</summary>
    public bool IsHeavy { get { return weight != ThreatWeight.Light || !parryable; } }

    /// <summary>
    /// Veri tutarliligi; bos liste = gecerli. Kurallar: taahhut noktasi 0..1; sahte hamle yalniz Feint etiketiyle ve
    /// taahhutten once; hazirlik adil uyari tabanindan kisa olamaz; saldiri olmayan hamle butce tuketmez.
    /// </summary>
    public static List<string> Validate(AttackDefinition m, float minWindup, float minHeavyWindup)
    {
        List<string> issues = new List<string>();
        if (m == null) { issues.Add("bos hamle"); return issues; }
        string k = string.IsNullOrEmpty(m.id) ? "?" : m.id;
        if (m.commitAt01 < 0f || m.commitAt01 > 1f) issues.Add(k + ": commitAt01 0..1 disinda");
        if (m.feintAt01 > 0f && !m.Has(AttackTag.Feint)) issues.Add(k + ": feintAt01 var ama Feint etiketi yok");
        if (m.Has(AttackTag.Feint) && (m.feintAt01 <= 0f || m.feintAt01 >= m.commitAt01)) issues.Add(k + ": sahte hamle taahhutten once iptal edilmeli");
        if (m.IsAttack && m.windup + 1e-4f < (m.IsHeavy ? minHeavyWindup : minWindup)) issues.Add(k + ": hazirlik adil uyari tabanindan kisa");
        if (!m.IsAttack && m.threatCost != 0) issues.Add(k + ": saldiri olmayan hamle tehdit butcesi tuketmemeli");
        if (m.IsAttack && m.threatCost <= 0) issues.Add(k + ": saldiri hamlesinin maliyeti 0 olamaz");
        if (m.maxRange < m.minRange) issues.Add(k + ": menzil ters");
        if (m.trackDegreesPerSecond < 0f || m.trackSeconds < 0f) issues.Add(k + ": takip negatif");
        if (m.IsAttack && m.active <= 0f) issues.Add(k + ": etkin evre yok");
        return issues;
    }

    /// <summary>
    /// Hamlenin uyari suresi (adalet kurali): yalniz hamle verisi ve adil taban. Baski, tempo ve hiz tamponu (Rally)
    /// bilerek parametre degildir; onlar bekleme ve harekete uygulanir, uyariyi kisaltamaz.
    /// </summary>
    public static float FairWindupSeconds(AttackDefinition m, float minWindup, float minHeavyWindup)
    {
        if (m == null) return minWindup;
        if (!m.IsAttack) return Math.Max(0.02f, m.windup);
        return Math.Max(m.windup, m.IsHeavy ? minHeavyWindup : minWindup);
    }

    /// <summary>
    /// Takip dongusu: izleme penceresinde nisan hedefe en cok derece/sn x dt doner (ilk kare dahil); pencere disinda
    /// nisan degismez. Donus 2D duzlemde, derece cinsinden.
    /// </summary>
    public static float TrackStepDegrees(float currentDeg, float targetDeg, float degreesPerSecond, float dt, bool canTrack)
    {
        if (!canTrack) return currentDeg;
        float delta = targetDeg - currentDeg;
        while (delta > 180f) delta -= 360f;
        while (delta < -180f) delta += 360f;
        float max = Math.Max(0f, degreesPerSecond) * Math.Max(0f, dt);
        if (delta > max) delta = max; else if (delta < -max) delta = -max;
        return currentDeg + delta;
    }

    public ThreatInfo ToThreat(int ownerId, ThreatQuality quality)
    {
        return new ThreatInfo
        {
            ownerId = ownerId, weight = weight, quality = quality, parryable = parryable, clashable = clashable,
            dodgeable = dodgeable, clashPower = clashPower, attackKey = id, isProjectile = false
        };
    }
}
