using System;
using System.Collections.Generic;

/// <summary>
/// Onsezi okumalarinin saf kimlik kurallari (kaynak kod incelemesi 2026-12-07, K01-K04). OnseziSystem durumu tutar;
/// "bu olgu / bu mermi / bu savurus gorulen saldiriya mi ait" karari buradadir (Unity'siz denenir).
///  - Yakin dovus: saldirinin kimligi uyarida verilen tehdit kimligidir (EnemyBase.CurrentThreatId).
///  - Menzilli: tek mermili hazirlik tehdit ACMAZ (mermi kimligini namludan cikarken alir); mermi cikana kadar atisin
///    kimligi "atici + planlanan atis ani"dir, cikinca merminin tehdit kimligi.
///  - Oyuncu savurusu: mekanik sonuc (Gedik, Merkez dalgasi, onceden saptirma) saldirinin kokuyle taahhutte uygulanir.
/// Dosyanin sonunda ayni savurus kapisinin kayitli hali (SwingCommit: Muhurdar armaganlari, K04) ve Onsezi ile Muhurdar
/// ek hasarlarinin yol politikasi (EffectDamagePolicy, K08) durur: ikisi de saftir, OverhaulHarness sinar.
/// </summary>
public static class OnseziReadRules
{
    /// <summary>Iki planli atis ani bu kadar yakinsa ayni atistir (sn). Hazirlik suresi bunun cok ustundedir.</summary>
    public const float SameShotSeconds = 0.05f;

    /// <summary>
    /// Planlanan atis anindan sonra merminin cikmasi icin taninan pay (sn): kare takilmasi (Time.maximumDeltaTime) kadar.
    /// Yeni bir atis bu sure icinde cikamaz (once kendi hazirligini bitirmesi gerekir).
    /// </summary>
    public const float LaunchGraceSeconds = 0.35f;

    public static bool SameShot(float shotAtA, float shotAtB)
    {
        return Math.Abs(shotAtA - shotAtB) < SameShotSeconds;
    }

    /// <summary>
    /// Onceden saptirma isareti hala isaretlenen atisi mi bekliyor (K01). preparing: atici su an tek mermili hazirlikta;
    /// preparingShotAt: o hazirligin planlanan atis ani. Hazirlik planlanan andan once bittiyse atis iptal olmustur;
    /// baska bir atis hazirlaniyorsa isaret ona TASINMAZ.
    /// </summary>
    public static bool ShotMarkAlive(float markedShotAt, bool preparing, float preparingShotAt, float now)
    {
        if (preparing) return SameShot(markedShotAt, preparingShotAt);
        if (now < markedShotAt - SameShotSeconds) return false;
        return now <= markedShotAt + LaunchGraceSeconds;
    }

    /// <summary>Su an cikan mermi, planlanan ani shotAt olan atisin mermisi mi.</summary>
    public static bool LaunchIsShot(float shotAt, float now)
    {
        return now >= shotAt - SameShotSeconds && now <= shotAt + LaunchGraceSeconds;
    }

    /// <summary>
    /// Mermi savunmasi gorulen atisa mi ait (K02). boundToThreat: olgunun tehdidi gorulen atisin mermisine baglandi.
    /// shotHasBinding: aticinin son gorulen atisinin mermisi belli (baska bir mermi). Ikisi de degilse kimlik baglanamamistir
    /// (mermi Projectile.Launch disindan cikti): eski sahip + zaman eslesmesi, ama atis henuz cikmadiysa bu mermi o olamaz.
    /// </summary>
    public static bool ProjectileIsForeseenShot(bool boundToThreat, bool shotHasBinding, float shotAt, float now)
    {
        if (boundToThreat) return true;
        if (shotHasBinding) return false;
        return now >= shotAt - SameShotSeconds;
    }

    /// <summary>
    /// Yakin dovus savunma olgusu hayaleti gorulen saldiriya mi ait (K02). Kimliklerden biri yoksa (eski, kimliksiz yol)
    /// ya da gorulen kimlik dolduysa (sersemleme sonrasi tek yedek kimlik: EnemyBase.ThreatForAttack) eski sahip + zaman
    /// eslesmesi surer; ikisi de belliyse ayni tehdit olmalidir (zincirin ya da govde temasinin baska tehdidi sayilmaz).
    /// </summary>
    public static bool MeleeFactIsSeenAttack(int factThreatId, int seenThreatId, bool seenThreatLive)
    {
        if (factThreatId == 0 || seenThreatId == 0) return true;
        if (factThreatId == seenThreatId) return true;
        return !seenThreatLive;
    }

    /// <summary>
    /// Tehdit defterinde kaydi kalmayan kimlikleri kumeden atar (K03). Defter cozulmus kaydi keepResolvedSeconds sonra
    /// siler; o andan sonra o tehdit icin ne olgu ne odul gelebilir. Atilan sayiyi dondurur.
    /// </summary>
    public static int ForgetClosedThreats(HashSet<int> ids, ThreatLedger threats, List<int> scratch)
    {
        if (ids == null || ids.Count == 0 || threats == null || scratch == null) return 0;
        scratch.Clear();
        foreach (int id in ids)
            if (threats.Get(id) == null) scratch.Add(id);
        for (int i = 0; i < scratch.Count; i++) ids.Remove(scratch[i]);
        int n = scratch.Count;
        scratch.Clear();
        return n;
    }
}

/// <summary>
/// Oyuncu savurusunun Onsezi kapisi (K04). PlayerCombat.OnAttackStarted Hazirlik aninda gelir; saldiri taahhutten once
/// Dash/Parry ile iptal edilebilir. Kapi hazirlikta saldirinin koku ile kurulur; ayni kokte AttackStarted olgusu
/// (taahhut) gelince bir kez acilir, AttackCancelled gelince etkisiz kapanir (ComboPatternTracker ile ayni kalip).
/// </summary>
public struct OnseziSwingGate
{
    private long root;
    private bool armed;

    public bool Armed { get { return armed; } }

    /// <summary>Hazirlik: yeni savurus onceki taahhut edilmemis savurusun yerini alir (onceki hic uygulanmaz).</summary>
    public void Arm(long rootId)
    {
        root = rootId;
        armed = true;
    }

    /// <summary>Taahhut: kok eslesiyorsa true (bir kez). Koksuz ya da baska kokte false.</summary>
    public bool TryCommit(long rootId)
    {
        if (!armed || rootId == 0 || rootId != root) return false;
        armed = false;
        return true;
    }

    /// <summary>Iptal: kok eslesiyorsa kapi etkisiz kapanir (true).</summary>
    public bool Cancel(long rootId)
    {
        if (!armed || rootId == 0 || rootId != root) return false;
        armed = false;
        return true;
    }

    public void Clear()
    {
        root = 0;
        armed = false;
    }
}

/// <summary>
/// Hazirlikta toplanan savurus kaydini taahhude tasiyan kapi (K04 kalan kisim: Muhurdar armaganlari). OnseziSwingGate ile
/// ayni kural, kayitla birlikte: hazirlikta Arm (kok + kayit); ayni kokte AttackStarted gelince TryCommit kaydi bir kez
/// verir; AttackCancelled gelince Cancel kaydi dusurur. Taahhut edilmeden yerini yenisine birakan savurusun kaydi hic
/// verilmez.
/// </summary>
public struct SwingCommit<T>
{
    private OnseziSwingGate gate;
    private T pending;

    public bool Armed { get { return gate.Armed; } }

    public void Arm(long rootId, T data)
    {
        gate.Arm(rootId);
        pending = data;
    }

    public bool TryCommit(long rootId, out T data)
    {
        if (!gate.TryCommit(rootId)) { data = default(T); return false; }
        data = pending;
        pending = default(T);
        return true;
    }

    public bool Cancel(long rootId)
    {
        if (!gate.Cancel(rootId)) return false;
        pending = default(T);
        return true;
    }

    public void Clear()
    {
        gate.Clear();
        pending = default(T);
    }
}

/// <summary>Ek hasarin dusmana gittigi yol (kaynak kod incelemesi K08; kullanici karari C, 2026-12-08).</summary>
public enum EffectDamageRoute
{
    /// <summary>
    /// EnemyBase.TakeDamage: gard sayacina isler, dengeyi kirabilir (kirilma olgusu birincil yayimlanir), isabet
    /// sendelemesi ve dusman tepkisi uretir. Yalniz oyuncunun kendi ana darbesi ve onun ayni hedefteki buyutmesi.
    /// </summary>
    Primary = 0,
    /// <summary>
    /// EnemyBase.TakeSecondaryDamage: can ve denge duser, oldurebilir; gard sayacina islemez, dengeyi kirmaz, saldiriyi
    /// kesmez, dusman tepkisi ve olgu uretmez, yeni bir oyuncu saldirisi sayilmaz. Kaynak oyuncudur (ganimet sahipligi).
    /// </summary>
    Secondary = 1,
}

/// <summary>Ek hasarin dogus bicimi; yolu bu belirler (EffectDamagePolicy.RouteOf).</summary>
public enum EffectDamageKind
{
    /// <summary>Oyuncunun birincil darbesinin AYNI hedefteki buyutmesi (darbe indigi anda, darbe basina bir kez).</summary>
    MainBlowBonus = 0,
    /// <summary>Tetiklenen tek seferlik etki: alan, cevre ya da baska hedef (dalga, patlama, sarsinti, kivilcim, golge, duvar).</summary>
    Triggered = 1,
    /// <summary>Gecikmeli ya da baska yerden gelen tekrar (yanki).</summary>
    Echo = 2,
    /// <summary>Sure boyunca her kare isleyen alan hasari.</summary>
    OverTime = 3,
}

/// <summary>Onsezi ve Muhurdar armaganlarinin dusmana hasar veren etkileri (her hasar cagrisi bir kimlik).</summary>
public enum EffectDamageId
{
    // Onsezi
    /// <summary>Merkez dalgasi: kraterin ortasinda Dash'ten sonraki savurusun cevre dalgasi.</summary>
    OnseziMerkezDalgasi = 0,
    /// <summary>Okuma vurusu: hayaleti gorulen dusmana inen darbenin ek hasari (saldirisini keser).</summary>
    OnseziOkumaVurusu = 1,

    // Catlak Saat
    /// <summary>Kum Tasmasi: bitiricinin hedefine kum kadar ek hasar.</summary>
    KumTasmasiHedef = 10,
    /// <summary>Kum Tasmasi (1. damar): 2,5 m icindekilere kumun yarisi.</summary>
    KumTasmasiCevre = 11,

    // Kizil Ors
    /// <summary>Ors Donusu (2. damar): itilen dusman duvara carpti (ikincil hasar + kisa sersemletme, OrsWallStun).</summary>
    OrsDonusuDuvar = 20,
    /// <summary>Kivilcim: kazanilan carpismanin 2 m'lik kivilcimi.</summary>
    Kivilcim = 21,
    /// <summary>Sert Adim: Dash sonu sarsintisi.</summary>
    SertAdim = 22,

    // Yanki Korosu
    /// <summary>Gecikmis Ses: 0,5 sn sonraki yanki (1. damarda cevresine de).</summary>
    GecikmisSes = 30,
    /// <summary>Ikinci Golge: saldirinin golgeden de vurmasi.</summary>
    IkinciGolge = 31,
    /// <summary>Koro Kalkani (2. damar): halka kirilinca cevreye hasar.</summary>
    KoroKalkani = 32,
    /// <summary>Son Soz: olen dusmanin patlamasi.</summary>
    SonSoz = 33,

    // Dipsiz Kuyu
    /// <summary>Agirlasma (1. damar): merkeze degenlerin her kare aldigi hasar.</summary>
    AgirlasmaEzilme = 40,
    /// <summary>Agirlasma (3. damar): merkezdeki dusmana vurusun cekilenlere yayilmasi.</summary>
    AgirlasmaYayilim = 41,
    /// <summary>Kuyu Agzi (1. damar): kuyu kapanirken patlama.</summary>
    KuyuAgzi = 42,
    /// <summary>Kutle (3. damar): can tamken alan icindekilerin her kare aldigi hasar.</summary>
    KutleAlan = 43,
    /// <summary>Ufuk (1. damar): cekim noktasi kapanirken patlama.</summary>
    Ufuk = 44,

    // Ikiz muhurler
    /// <summary>Dun: 1 sn onceki konumdan gelen yanki.</summary>
    Dun = 50,
}

/// <summary>
/// Ek hasar etkilerinin yol politikasi (K08 C: "etki bazinda siniflandirma; butun ek hasarlar korlemesine ikincil
/// yapilmaz"). Tek kural: yalniz oyuncunun kendi birincil darbesinin ayni hedefteki buyutmesi birincil yoldan gider;
/// tetiklenen, yankilanan ve zamanla isleyen her etki ikincildir. Yeni bir etki kimligi acikca siniflandirilmazsa
/// tetiklenen etki (ikincil) sayilir: birincil yol acik karar ister. Hasar miktarlari bu politikadan etkilenmez.
/// </summary>
public static class EffectDamagePolicy
{
    /// <summary>
    /// Birincil yolun ortuk denge payi (EnemyDefenseController: acik denge hasari verilmemisse can hasari x 0,65). Ikincil
    /// yola alinan etki ayni payi acikca tasir: denge baskisi ayni kalir, yalniz kirilmayi ikincil hasar yapamaz.
    /// </summary>
    public const float ImplicitBalanceShare = 0.65f;

    /// <summary>
    /// Ors Donusu duvar carpmasinin sersemletmesi (sn; K08.1 C, 2026-12-09). Duvar hasari ikincil kalir; birincil yolda
    /// gelen isabet sendelemesinin yerine acik, kisa bir sersemletme verilir. Olcu mevcut tepki surelerinden: isabet
    /// sendelemesi 0,2 sn (agir darbe 0,28 sn) x denge carpani; ayni armaganin dusmana carpma sersemletmesi 0,8 sn;
    /// Ikinci Golge 0,5 sn. 0,4 sn bunlarin arasindadir: agir isabet sendelemesinden uzun (duvar okunur), en kisa armagan
    /// sersemletmesinden kisa. EnemyBase.Stun yolundan gider: 0,25 sn ustu gercek sersemlemedir (acik tehdidi kapatir),
    /// 0,9 sn alti oldugu icin taahhut edilmis super zirhli hamle ve zirhli hazirlik onu reddeder, destek tamponu
    /// kisaltabilir ya da yok sayabilir; calisan daha uzun sersemlemeyi kisaltmaz. Itilemeyen govde (Boss, MiniBoss:
    /// EnemyKnockback onlari itmez) duvara carpmis sayilmaz ve sersemlemez.
    /// ONERI: kesin denge degeri oynanis degerlendirmesinden sonra kullanici karariyla kesinlesir.
    /// </summary>
    public const float OrsWallStunSeconds = 0.4f;

    /// <summary>
    /// Ors Donusu duvar hasari uygulanir mi (son teslimden kalan mantik acigi, 2026-12-09): "duvara carpti" kosulu itilen
    /// govdenin beklenen mesafeyi gidememesinden okunur. Itilemeyen govde (Boss, MiniBoss) hic itilmedigi icin her
    /// Perfect Parry'de bu kosulu saglar ve ortada duvar yokken duvar hasari alirdi. Duvar hasari yalniz GERCEKTEN itilen
    /// ve yolu kesilen dusmana verilir. Boss direncleri, itme ve armaganin oteki damarlari degismez.
    /// </summary>
    public static bool OrsWallApplies(float movedMeters, bool immovable)
    {
        return !immovable && movedMeters < OrsWallBlockedMeters;
    }

    /// <summary>Itme 2,5 m'dir; 0,28 sn sonra bundan azi (1,6 m alti) yolun kesildigini gosterir (mevcut esik).</summary>
    public const float OrsWallBlockedMeters = 1.6f;

    /// <summary>Duvar carpmasi sersemletir mi: yalniz hasardan sag cikan ve gercekten itilebilen dusman.</summary>
    public static float OrsWallStun(bool survived, bool immovable)
    {
        return survived && !immovable ? OrsWallStunSeconds : 0f;
    }

    public static EffectDamageKind KindOf(EffectDamageId id)
    {
        switch (id)
        {
            case EffectDamageId.OnseziOkumaVurusu:
            case EffectDamageId.KumTasmasiHedef:
                return EffectDamageKind.MainBlowBonus;
            case EffectDamageId.GecikmisSes:
            case EffectDamageId.Dun:
                return EffectDamageKind.Echo;
            case EffectDamageId.AgirlasmaEzilme:
            case EffectDamageId.KutleAlan:
                return EffectDamageKind.OverTime;
            default:
                return EffectDamageKind.Triggered;
        }
    }

    public static EffectDamageRoute RouteOf(EffectDamageKind kind)
    {
        return kind == EffectDamageKind.MainBlowBonus ? EffectDamageRoute.Primary : EffectDamageRoute.Secondary;
    }

    public static EffectDamageRoute RouteOf(EffectDamageId id) { return RouteOf(KindOf(id)); }

    public static bool IsSecondary(EffectDamageId id) { return RouteOf(id) == EffectDamageRoute.Secondary; }

    /// <summary>Ikincil yola verilecek denge hasari: birincil yolun ortuk payi kadar.</summary>
    public static float SecondaryBalance(float healthDamage)
    {
        return healthDamage > 0f ? healthDamage * ImplicitBalanceShare : 0f;
    }
}
