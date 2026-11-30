using System;

// Combat V3 P2 — oyuncu savunmasinin saf kurallari (tasarim 3.1, 3.2, 3.4, 4.1, 4.4, 7). UnityEngine'siz: ParrySystem,
// HeroFormController (Kanli Kabul), PlayerActionDriver (Gard / Kanli Durus) ve ThreatBridge bunlari cagirir; konsol
// denemesi (Tools/OverhaulHarness) ayni kodu derler.

/// <summary>
/// Dusmana Parry tepkisinin sinifi (tasarim 4.1). P2 yalniz tasir; hamleye ozgu uygulama P4'tedir. Varsayilan tepki
/// (ParryReaction.ApplyDefault) her sinifta sersemletir; Perfect hicbir zaman normalden zayif degildir.
/// </summary>
public enum ParryReactionClass
{
    /// <summary>Normal Parry: gard baskisi ve saldiriya uygun geri sekme (akiskan zincir surebilir).</summary>
    Recoil = 0,
    /// <summary>Perfect Parry: yuksek gard hasari, cogu saldirida zincir kesilir ve aciklik.</summary>
    Interrupt = 1,
    /// <summary>Agir taahhut / boss zinciri: gard hasarini alip devam eder (hamle verisi P4'te secer).</summary>
    ContinueWithGuardDamage = 2,
}

/// <summary>
/// Yonlu savunma sektoru (tasarim 3.2): Parry yonu komut anindaki nisan yonudur; karar saldirganin merkezine degil
/// temasin geldigi yone (temas noktasi ya da yaklasma vektoru) gore verilir. Acilar derece.
/// </summary>
public static class DefenseSector
{
    public const float MinHalfAngle = 5f;
    public const float MaxHalfAngle = 175f;

    /// <summary>
    /// Sektor yari acisi: form tabani (Insan parryHalfAngleHuman, Iblis bloodAcceptHalfAngle) x silah x perk carpani,
    /// [MinHalfAngle, MaxHalfAngle] icinde.
    /// </summary>
    public static float HalfAngle(ActionRules rules, bool demon, float weaponMult, float perkMult)
    {
        ActionRules r = rules ?? new ActionRules();
        float b = demon ? r.bloodAcceptHalfAngle : r.parryHalfAngleHuman;
        float v = b * Math.Max(0f, weaponMult) * Math.Max(0f, perkMult);
        return v < MinHalfAngle ? MinHalfAngle : (v > MaxHalfAngle ? MaxHalfAngle : v);
    }

    /// <summary>
    /// Temasin oyuncuya gore geldigi yon (birim vektor): once temas noktasi (oyuncu merkezinden), o yoksa yedek yon
    /// (saldirgan konumu). Ikisi de yoksa false.
    /// </summary>
    public static bool Approach(float playerX, float playerY, bool hasContact, float contactX, float contactY,
        float fallbackX, float fallbackY, out float ax, out float ay)
    {
        ax = 0f; ay = 0f;
        if (hasContact && Normalize(contactX - playerX, contactY - playerY, out ax, out ay)) return true;
        return Normalize(fallbackX, fallbackY, out ax, out ay);
    }

    /// <summary>
    /// Yakin dovus yaklasma yonu (P2 varsayimi): temas noktasinin yonu ile saldirganin (bicagin kokunun) yonunun agirlikli
    /// birlesimi. Savrulan bicak oyuncunun govdesine cogu zaman yandan degdigi icin salt temas noktasi, karsidaki dusmana
    /// dogru yapilan Parry'yi yanlis yon sayardi; salt saldirgan merkezi ise arkadan/yandan gelen bicagi on sayardi.
    /// contactWeight01 temasin agirligidir (ActionRules.meleeContactWeight01). Biri yoksa digeri; ikisi de yoksa false.
    /// </summary>
    public static bool BlendApproach(bool hasContact, float contactX, float contactY, bool hasSource, float sourceX, float sourceY,
        float contactWeight01, out float ax, out float ay)
    {
        float cx = 0f, cy = 0f, sx = 0f, sy = 0f;
        bool c = hasContact && Normalize(contactX, contactY, out cx, out cy);
        bool s = hasSource && Normalize(sourceX, sourceY, out sx, out sy);
        if (c && s)
        {
            float w = contactWeight01 < 0f ? 0f : (contactWeight01 > 1f ? 1f : contactWeight01);
            if (Normalize(cx * w + sx * (1f - w), cy * w + sy * (1f - w), out ax, out ay)) return true;
            ax = sx; ay = sy;
            return true;
        }
        if (c) { ax = cx; ay = cy; return true; }
        if (s) { ax = sx; ay = sy; return true; }
        ax = 0f; ay = 0f;
        return false;
    }

    /// <summary>
    /// Merminin geldigi yon: hizin tersi (gercek yaklasma). Hiz yoksa oyuncudan mermiye yon. Saldiranin anlik konumu
    /// hicbir zaman kullanilmaz (tasarim 3.2 teknik netlestirme).
    /// </summary>
    public static bool ProjectileApproach(float vx, float vy, float playerX, float playerY, float projX, float projY,
        out float ax, out float ay)
    {
        if (Normalize(-vx, -vy, out ax, out ay)) return true;
        return Normalize(projX - playerX, projY - playerY, out ax, out ay);
    }

    /// <summary>Gelen yon (approach) nisan (aim) etrafindaki yari acili sektorde mi? Sinir dahil.</summary>
    public static bool Contains(float aimX, float aimY, float approachX, float approachY, float halfAngle)
    {
        float ax, ay, bx, by;
        if (!Normalize(aimX, aimY, out ax, out ay) || !Normalize(approachX, approachY, out bx, out by)) return false;
        return AngleBetween(ax, ay, bx, by) <= halfAngle + 0.0001f;
    }

    /// <summary>Iki birim vektor arasindaki aci (derece, 0..180).</summary>
    public static float AngleBetween(float ax, float ay, float bx, float by)
    {
        float dot = ax * bx + ay * by;
        if (dot > 1f) dot = 1f; else if (dot < -1f) dot = -1f;
        return (float)(Math.Acos(dot) * 180.0 / Math.PI);
    }

    public static bool Normalize(float x, float y, out float nx, out float ny)
    {
        float len = (float)Math.Sqrt(x * x + y * y);
        if (len < 1e-4f) { nx = 0f; ny = 0f; return false; }
        nx = x / len; ny = y / len;
        return true;
    }

    /// <summary>
    /// Yonu hedefe en cok maxDegrees kadar dondurur (Gard: fareye sinirli donus, tasarim 3.4). Donus yonu kisa yol.
    /// </summary>
    public static void Steer(float curX, float curY, float targetX, float targetY, float maxDegrees, out float x, out float y)
    {
        float cx, cy, tx, ty;
        if (!Normalize(curX, curY, out cx, out cy)) { Normalize(targetX, targetY, out x, out y); return; }
        if (!Normalize(targetX, targetY, out tx, out ty) || maxDegrees <= 0f) { x = cx; y = cy; return; }
        float cur = (float)Math.Atan2(cy, cx);
        float tgt = (float)Math.Atan2(ty, tx);
        float delta = tgt - cur;
        while (delta > Math.PI) delta -= (float)(2 * Math.PI);
        while (delta < -Math.PI) delta += (float)(2 * Math.PI);
        float max = (float)(maxDegrees * Math.PI / 180.0);
        if (delta > max) delta = max; else if (delta < -max) delta = -max;
        float a = cur + delta;
        x = (float)Math.Cos(a);
        y = (float)Math.Sin(a);
    }
}

/// <summary>
/// Tek bir savunma penceresinin (Parry ya da Kanli Kabul) durumu ve sonuc sinifi (tasarim 4.1). Pencere icinde
/// karsilanan her tehdit Contact ile siniflanir: sektor disi = yanlis yon (korumaz), Perfect penceresinde = Perfect,
/// aksi = Normal. Pencere kapaninca Outcome: herhangi bir Perfect > herhangi bir blok > yanlis yon > bosa. Ayni
/// pencerede farkli tehditler karsilanabilir (tasarim 3.2).
/// </summary>
public sealed class DefenseWindow
{
    private float openedAt = float.NegativeInfinity;
    private float perfectSeconds;
    private bool open;
    private int blocks;
    private int perfects;
    private bool wrongDirection;
    private bool wrongDirectionReported;
    private int serial;

    public bool IsOpen { get { return open; } }
    public int Blocks { get { return blocks; } }
    public int Perfects { get { return perfects; } }
    public bool HadWrongDirection { get { return wrongDirection; } }
    /// <summary>Acilis sayaci (her Open bir artar).</summary>
    public int Serial { get { return serial; } }
    public float OpenedAt { get { return openedAt; } }
    public float PerfectSeconds { get { return perfectSeconds; } }

    public void Open(float now, float perfectWindowSeconds)
    {
        open = true;
        openedAt = now;
        perfectSeconds = Math.Max(0f, perfectWindowSeconds);
        blocks = 0;
        perfects = 0;
        wrongDirection = false;
        wrongDirectionReported = false;
        serial++;
    }

    public float Elapsed(float now) { return open ? Math.Max(0f, now - openedAt) : 0f; }

    /// <summary>Su an Perfect penceresinde mi (perkBonus: tehdit basina sinirli genisleme).</summary>
    public bool InPerfect(float now, float perkBonus = 0f)
    {
        return open && Elapsed(now) <= perfectSeconds + Math.Max(0f, perkBonus);
    }

    /// <summary>
    /// Pencere acikken gelen tehdidin sinifi: sektor disi WrongDirection (kaydedilir; korumaz), sektor icinde Perfect
    /// ya da Normal. Pencere kapaliysa Whiff (savunma yok). Sayac yalniz Commit ile artar (tehdit defteri reddedebilir).
    /// </summary>
    public DefenseOutcomeClass Classify(bool inSector, float now, float perkBonus = 0f)
    {
        if (!open) return DefenseOutcomeClass.Whiff;
        if (!inSector)
        {
            wrongDirection = true;
            return DefenseOutcomeClass.WrongDirection;
        }
        return InPerfect(now, perkBonus) ? DefenseOutcomeClass.Perfect : DefenseOutcomeClass.Normal;
    }

    /// <summary>Tehdit defteri savunmayi kabul etti (ilk cozum): blok sayilir.</summary>
    public void Commit(DefenseOutcomeClass c)
    {
        if (c == DefenseOutcomeClass.Perfect) { perfects++; blocks++; }
        else if (c == DefenseOutcomeClass.Normal) blocks++;
    }

    /// <summary>Yanlis yon olgusu pencere basina bir kez.</summary>
    public bool ConsumeWrongDirectionReport()
    {
        if (!wrongDirection || wrongDirectionReported) return false;
        wrongDirectionReported = true;
        return true;
    }

    /// <summary>Pencerenin (su ana kadarki) sonuc sinifi.</summary>
    public DefenseOutcomeClass Outcome
    {
        get
        {
            if (perfects > 0) return DefenseOutcomeClass.Perfect;
            if (blocks > 0) return DefenseOutcomeClass.Normal;
            if (wrongDirection) return DefenseOutcomeClass.WrongDirection;
            return DefenseOutcomeClass.Whiff;
        }
    }

    /// <summary>Pencereyi kapatir ve sonuc sinifini dondurur.</summary>
    public DefenseOutcomeClass Close()
    {
        DefenseOutcomeClass o = Outcome;
        open = false;
        return o;
    }
}

/// <summary>Sonuca bagli bekleme, pencere ve kilit kurallari (tasarim 4.1; plan bolum 3).</summary>
public static class DefenseOutcomeRules
{
    public static bool IsSuccess(DefenseOutcomeClass o) { return o == DefenseOutcomeClass.Normal || o == DefenseOutcomeClass.Perfect; }

    /// <summary>Pencere suresi (sn): hareketli (Dash icinde) savunmada movingParryWindowMultiplier ile kisalir.</summary>
    public static float WindowSeconds(ActionRules r, bool bloodAccept, bool moving)
    {
        float w = bloodAccept ? r.bloodAcceptWindowSecondsV3 : r.parryWindowSecondsV3;
        return Math.Max(0.01f, w * (moving ? Math.Max(0.05f, r.movingParryWindowMultiplier) : 1f));
    }

    /// <summary>
    /// Savunma penceresi acikken katilan Dash (tasarim 5 "hareketli Parry"; girdi sirasi bedeli degistirmez): acilis
    /// suresinin hareketli olcuye farki (sn; negatif = pencere bu kadar kisalir). Pencere zaten hareketliyse cagrilmaz.
    /// </summary>
    public static float LateMovingWindowDelta(ActionRules r, float openedSeconds)
    {
        return Math.Max(0f, openedSeconds) * (Math.Max(0.05f, r.movingParryWindowMultiplier) - 1f);
    }

    public static float PerfectSeconds(ActionRules r, bool bloodAccept)
    {
        return Math.Max(0f, bloodAccept ? r.bloodAcceptPerfectWindowSecondsV3 : r.parryPerfectWindowSecondsV3);
    }

    /// <summary>
    /// Sonuca bagli bekleme (sn, carpanlardan once): bosa / yanlis yon / normal / Perfect. Hareketli savunmanin BASARI
    /// beklemesi movingParrySuccessCooldownMultiplier ile uzar (basarisizlik zaten uzun).
    /// </summary>
    public static float Cooldown(ActionRules r, DefenseOutcomeClass o, bool bloodAccept, bool moving)
    {
        float s = bloodAccept ? r.BloodAcceptOutcomeCooldown(o) : r.ParryOutcomeCooldown(o);
        if (moving && IsSuccess(o)) s *= Math.Max(1f, r.movingParrySuccessCooldownMultiplier);
        return Math.Max(0f, s);
    }

    /// <summary>
    /// Basarisiz savunmanin (bosa / yanlis yon) Gard kilidi (tasarim 3.1: Gard'a gecmek ceza kilidini asamaz): toparlanma
    /// ve sonuc beklemesi kadar. Basarida 0.
    /// </summary>
    public static float GuardLockAfter(ActionRules r, DefenseOutcomeClass o, bool bloodAccept, float recoverySeconds)
    {
        if (IsSuccess(o)) return 0f;
        return Math.Max(0f, recoverySeconds) + Cooldown(r, o, bloodAccept, false);
    }

    /// <summary>Perfect sonrasi toparlanma kesilir ve yeni yonle hemen yeniden savunma yasaldir (tasarim 4.1).</summary>
    public static bool AllowsRepeat(DefenseOutcomeClass o) { return o == DefenseOutcomeClass.Perfect; }

    // ───────────── V3 P9 perk uyarlamasi (Ek A P03/P13 "basariya bagli recovery", "yanlis yon basari olmaz") ─────────────

    /// <summary>
    /// Sonuc beklemesinin carpani: basarida perk/dis carpan aynen; basarisizlikta (bosa / yanlis yon) 1'in altina inmez:
    /// perk ve dis indirim ceza beklemesini kisaltamaz (uzatan carpan yine isler).
    /// </summary>
    public static float OutcomeCooldownMultiplier(DefenseOutcomeClass o, float multiplier)
    {
        float m = Math.Max(0f, multiplier);
        return IsSuccess(o) ? m : Math.Max(1f, m);
    }

    /// <summary>Basarisiz savunmanin beklemesi ceza beklemesidir: CooldownLedger iadesi/indirimi islemez.</summary>
    public static bool RefundableCooldown(DefenseOutcomeClass o) { return IsSuccess(o); }

    /// <summary>Baslangicta uygulanan toparlanma carpani: kisaltan perk carpani sonuca kadar bekler, uzatan hemen isler.</summary>
    public static float BeginRecoveryMultiplier(float perkMultiplier) { return Math.Max(1f, perkMultiplier); }

    /// <summary>
    /// Pencere kapanirken kesilecek kalan toparlanma orani (ActionResolver.ShortenRecovery): yalniz basarida ve perk carpani
    /// 1'in altindaysa (1 - carpan). Alt sinir minRecovery01 cozucude.
    /// </summary>
    public static float SuccessRecoveryCut(DefenseOutcomeClass o, float perkMultiplier)
    {
        if (!IsSuccess(o) || perkMultiplier >= 1f) return 0f;
        return Math.Min(1f, 1f - Math.Max(0f, perkMultiplier));
    }
}

/// <summary>Kanli Kabul ile karsilanan tek isabetin sonucu.</summary>
public struct BloodAcceptResult
{
    /// <summary>Oyuncunun yine aldigi can hasari.</summary>
    public float taken;
    /// <summary>Engellenen hasar.</summary>
    public float absorbed;
    /// <summary>Engellenenin Tempo / Karsilik Gucu'ne donusen kismi (BloodAccept olgusunun buyuklugu).</summary>
    public float converted;
    /// <summary>Hic can hasari yok (Perfect, kabul edilebilir saldiri).</summary>
    public bool noDamage;
}

/// <summary>
/// Kanli Kabul uc kademesi (tasarim 7): basarisiz (bosa / yanlis yon) tam hasar ve ceza; normal hasarin
/// bloodAcceptDamageTakenNormal'i alinir, engellenenin bloodAcceptConvert01'i donusur; Perfect kabul edilebilir saldirida
/// bloodAcceptDamageTakenPerfect (0) alinir, engellenenin bloodAcceptPerfectConvert01'i donusur.
/// </summary>
public static class BloodAcceptMath
{
    public static BloodAcceptResult Resolve(ActionRules r, DefenseOutcomeClass tier, float damage)
    {
        BloodAcceptResult res = new BloodAcceptResult();
        float d = Math.Max(0f, damage);
        if (!DefenseOutcomeRules.IsSuccess(tier))
        {
            res.taken = d;
            return res;
        }
        bool perfect = tier == DefenseOutcomeClass.Perfect;
        float takenFrac = Clamp01(perfect ? r.bloodAcceptDamageTakenPerfect : r.bloodAcceptDamageTakenNormal);
        res.taken = d * takenFrac;
        res.absorbed = d - res.taken;
        res.converted = res.absorbed * Clamp01(perfect ? r.bloodAcceptPerfectConvert01 : r.bloodAcceptConvert01);
        res.noDamage = res.taken <= 0f;
        return res;
    }

    private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
}

/// <summary>Gard / Kanli Durus ile karsilanan isabetin plani (tasarim 3.4, 7).</summary>
public struct GuardHitPlan
{
    /// <summary>Isabetten sonra oyuncunun aldigi can hasari (Insan Gard'i 0; Kanli Durus azaltilmis).</summary>
    public float damageTaken;
    /// <summary>Kismi hasar var mi (ThreatRecord.partialDamage).</summary>
    public bool partial;
    /// <summary>Gard tuketim carpani (Kanli Durus bloodStanceGuardCostMultiplier).</summary>
    public float costMultiplier;
    /// <summary>Sendeleme / savrulma bu isabette yok sayilir (Kanli Durus: yalniz hafif/normal; Insan Gard'i hasarsiz).</summary>
    public bool staggerResisted;
    /// <summary>Agir isabet geri itme verir.</summary>
    public bool knockback;
    /// <summary>Bu isabet gardi kirdi (ApplyBreak): kapasitenin karsilamadigi kisim hasar olarak gecer.</summary>
    public bool breaks;
    /// <summary>Kiran isabette isabetin gard ile karsilanmayan orani (0..1; tasma / tuketim).</summary>
    public float overflow01;
    /// <summary>Isabetin can hasari olarak gecen orani (damageTaken / ham hasar).</summary>
    public float damageTaken01;
}

/// <summary>
/// Gard kurallari: Insan yonlu Gard'i hasari tamamen engeller (dusuk odullu guvenlik; Tempo, Karsilik Gucu, nota, XP
/// yok), kapasite tuketir. Kanli Durus (Iblis) yonlu kismi azaltmadir: bloodStanceDamageReduction kadar azaltir, gard
/// tuketimi x bloodStanceGuardCostMultiplier, sendeleme direnci yalniz bloodStanceStaggerResistUpTo ve altindaki isabette.
/// Agir isabet ikisinde de geri iter.
/// </summary>
public static class PlayerGuardRules
{
    public static GuardHitPlan Plan(ActionRules r, bool bloodStance, ThreatForce force, float damage)
    {
        GuardHitPlan p = new GuardHitPlan();
        float d = Math.Max(0f, damage);
        p.knockback = force == ThreatForce.Heavy;
        if (bloodStance)
        {
            float red = r.bloodStanceDamageReduction < 0f ? 0f : (r.bloodStanceDamageReduction > 1f ? 1f : r.bloodStanceDamageReduction);
            p.damageTaken = d * (1f - red);
            p.partial = p.damageTaken > 0f;
            p.costMultiplier = Math.Max(0f, r.bloodStanceGuardCostMultiplier);
            p.staggerResisted = (int)force <= (int)r.bloodStanceStaggerResistUpTo;
        }
        else
        {
            p.damageTaken = 0f;
            p.partial = false;
            p.costMultiplier = 1f;
            p.staggerResisted = true;
        }
        p.damageTaken01 = d > 0f ? p.damageTaken / d : (bloodStance ? 1f - Clamp01(r.bloodStanceDamageReduction) : 0f);
        return p;
    }

    /// <summary>
    /// Kiran isabet (tasarim 3.4 "gard bedava degil; agir gard kirilmasi gercek aciklik"): isabetin tuketimi (cost) kalan
    /// kapasiteyi (before) asiyorsa gard kirilir ve karsilanmayan oran (tasma / tuketim) korunmadan gecer. Karsilanan kisim
    /// Insan'da tamamen, Kanli Durus'ta bloodStanceDamageReduction kadar engellenir. Kiran isabet sendeleme direnci vermez.
    /// Kapasite isabeti tam karsiliyorsa (before > cost) plan degismez.
    /// </summary>
    public static GuardHitPlan ApplyBreak(ActionRules r, GuardHitPlan p, bool bloodStance, float before, float cost, float damage)
    {
        float c = Math.Max(0f, cost);
        float b = Math.Max(0f, before);
        if (c <= 0f || b > c) return p;
        float covered01 = Clamp01(b / c);
        float blocked01 = bloodStance ? Clamp01(r.bloodStanceDamageReduction) : 1f;
        float d = Math.Max(0f, damage);
        p.breaks = true;
        p.overflow01 = 1f - covered01;
        p.damageTaken01 = 1f - blocked01 * covered01;
        p.damageTaken = d * p.damageTaken01;
        p.partial = p.damageTaken01 > 0f;
        p.staggerResisted = false;
        return p;
    }

    /// <summary>
    /// Gard / Kanli Durus baslatilabilir mi: kapasite guardMinStartCapacity'nin altindaysa hayir (kirilmadan sonra basili
    /// tutulan tus gardi ~0 kapasiteyle geri acamaz; dolum gercekten olmali).
    /// </summary>
    public static bool CanStart(ActionRules r, float capacity)
    {
        float min = Math.Max(0f, Math.Min(r.guardMinStartCapacity, Math.Max(1f, r.guardCapacity)));
        return capacity >= min;
    }

    private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
}

/// <summary>Dusmana Parry tepkisinin tasidigi veri (tasarim 4.1). Uygulamasi P4; burada yalniz deger ve sinif.</summary>
public static class ParryReactionMath
{
    /// <summary>Gard hasari: normal baski, Perfect yuksek; Perfect hicbir zaman normalden az degildir.</summary>
    public static float GuardDamage(ActionRules r, DefenseOutcomeClass o)
    {
        float n = Math.Max(0f, r.parryGuardDamageNormal);
        if (o == DefenseOutcomeClass.Perfect) return Math.Max(n, r.parryGuardDamagePerfect);
        return o == DefenseOutcomeClass.Normal ? n : 0f;
    }

    /// <summary>Varsayilan tepki sinifi: Perfect zinciri keser, normal geri sektirir (hamle verisi P4'te degistirir).</summary>
    public static ParryReactionClass Reaction(DefenseOutcomeClass o)
    {
        return o == DefenseOutcomeClass.Perfect ? ParryReactionClass.Interrupt : ParryReactionClass.Recoil;
    }

    /// <summary>Varsayilan sersemleme: Perfect normalin perfectParryStunMultiplier kati (en az normal).</summary>
    public static float StunSeconds(ActionRules r, float normalStun, DefenseOutcomeClass o)
    {
        float s = Math.Max(0f, normalStun);
        return o == DefenseOutcomeClass.Perfect ? s * Math.Max(1f, r.perfectParryStunMultiplier) : s;
    }
}
