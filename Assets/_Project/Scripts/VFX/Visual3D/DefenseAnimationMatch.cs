using System;
using System.Collections.Generic;

// Baglamsal savunma animasyonu (yol haritasi 2D, Docs/design/parry-animasyonlari.md). UnityEngine'siz saf sinif:
// Parry, Kusursuz Parry, saptirma ve Kanli Kabul TUTTUGU anda kahramanin hangi "karsilama" hareketine girecegini
// (dusman tipi, saldiri kimligi, saldirinin yonu ve agirligi) secer ve klibin karsilama bolumunun kural suresine
// sigmasi icin oynatma hizini hesaplar. Oyun kurali okur, hicbirini degistirmez: zamanlama, pencereler, beklemeler ve
// odaklanmis Parry aynen kalir. Eslesme yoksa null: surucu bugunku genel Parry klibini oynatir.

/// <summary>Savunmanin sonucu (olgudan).</summary>
public enum DefenseAnimKind
{
    /// <summary>Kuralda: butun savunmalar.</summary>
    Any = 0,
    Parry = 1,
    /// <summary>Kusursuz Parry. Kendi kurali yoksa Parry kurallarina duser.</summary>
    PerfectParry = 2,
    /// <summary>Mermi saptirma.</summary>
    Deflect = 3,
    BloodAccept = 4,
}

/// <summary>Saldirinin savunmayi ilgilendiren yonu (AttackMotion'in sadelesmis hali; saldiranin kendi sagi/solu).</summary>
public enum DefenseMotionClass
{
    Any = 0,
    RightToLeft = 1,
    LeftToRight = 2,
    Overhead = 3,
    Thrust = 4,
    Slam = 5,
    Other = 6,
}

public enum DefenseWeightClass
{
    Any = 0,
    Light = 1,
    Heavy = 2,
}

/// <summary>
/// Esleme kurali: (savunma sonucu + dusman + saldiri + yon + agirlik) -> hareket adi ("Parry_RTL"). Hareketin klibi silah
/// turunun setinde ayni adla durur; silahin klibi yoksa genel Parry'ye dusulur. Bos / Any alan "hepsi" demektir; en cok
/// alani dolu kural kazanir, esitlikte listedeki ilk kural.
/// </summary>
[Serializable]
public class DefenseAnimationRule
{
    public string note = "";
    public DefenseAnimKind defense = DefenseAnimKind.Any;
    /// <summary>EnemySO asset adinin "Enemy_" sonrasinin basi ("Melee", "Duelist"...). Bos = hepsi.</summary>
    public string enemyType = "";
    /// <summary>Saldiri kimligi ("slash", "stab"...). Bos = hepsi.</summary>
    public string attackId = "";
    public DefenseMotionClass motion = DefenseMotionClass.Any;
    public DefenseWeightClass weight = DefenseWeightClass.Any;
    /// <summary>Hareket adi; setteki savunma klibinin anahtari.</summary>
    public string move = "";

    public DefenseAnimationRule() { }

    public DefenseAnimationRule(string note, DefenseAnimKind defense, DefenseMotionClass motion, DefenseWeightClass weight,
        string move, string enemyType = "", string attackId = "")
    {
        this.note = note; this.defense = defense; this.motion = motion; this.weight = weight; this.move = move;
        this.enemyType = enemyType ?? ""; this.attackId = attackId ?? "";
    }
}

/// <summary>Savunmanin tuttugu an bilinenler.</summary>
public struct DefenseAnimContext
{
    public DefenseAnimKind kind;
    public string enemyType;
    public string attackId;
    public DefenseMotionClass motion;
    public DefenseWeightClass weight;
}

public static class DefenseAnimationMatch
{
    public const string ParryRTL = "Parry_RTL";
    public const string ParryLTR = "Parry_LTR";
    public const string ParryThrust = "Parry_Thrust";
    public const string ParryOverhead = "Parry_Overhead";
    public const string ParryHeavy = "Parry_Heavy";
    public const string BloodAcceptSlam = "BloodAccept_Slam";

    /// <summary>Hareket adlarinin hepsi (fabrika ve kopru bunlari tanir).</summary>
    public static readonly string[] Moves = { ParryRTL, ParryLTR, ParryThrust, ParryOverhead, ParryHeavy, BloodAcceptSlam };

    /// <summary>
    /// Kullanici karari (2026-12-04) dort aile: Piyade yatay kesigi, saplamalar (Duellocu, Suikastci), Muhafiz yere
    /// vurusu (agir: yalniz Kanli Kabul), agir zincir (Vahsi) ve yukaridan inis. Kurallar dusmana degil saldirinin
    /// yonune ve agirligina baglidir; ayni yondeki her dusman ayni karsilamayi alir. Kutuphanede kural yoksa bu tablo.
    /// </summary>
    public static List<DefenseAnimationRule> DefaultRules()
    {
        return new List<DefenseAnimationRule>
        {
            new DefenseAnimationRule("Agir yatay (Vahsi zinciri 1-2) sagdan sola", DefenseAnimKind.Parry, DefenseMotionClass.RightToLeft, DefenseWeightClass.Heavy, ParryHeavy),
            new DefenseAnimationRule("Agir yatay (Vahsi zinciri 1-2) soldan saga", DefenseAnimKind.Parry, DefenseMotionClass.LeftToRight, DefenseWeightClass.Heavy, ParryHeavy),
            new DefenseAnimationRule("Yatay kesik sagdan sola (Piyade slash)", DefenseAnimKind.Parry, DefenseMotionClass.RightToLeft, DefenseWeightClass.Any, ParryRTL),
            new DefenseAnimationRule("Yatay kesik soldan saga (Piyade slash_back)", DefenseAnimKind.Parry, DefenseMotionClass.LeftToRight, DefenseWeightClass.Any, ParryLTR),
            new DefenseAnimationRule("Saplama (Duellocu thrust, Suikastci stab)", DefenseAnimKind.Parry, DefenseMotionClass.Thrust, DefenseWeightClass.Any, ParryThrust),
            new DefenseAnimationRule("Yukaridan inis (Piyade vertical_slash)", DefenseAnimKind.Parry, DefenseMotionClass.Overhead, DefenseWeightClass.Any, ParryOverhead),
            new DefenseAnimationRule("Yere vurus (Muhafiz punish) Kanli Kabul", DefenseAnimKind.BloodAccept, DefenseMotionClass.Slam, DefenseWeightClass.Any, BloodAcceptSlam),
            new DefenseAnimationRule("Yukaridan agir (Duellocu overhead, zincir 3) Kanli Kabul", DefenseAnimKind.BloodAccept, DefenseMotionClass.Overhead, DefenseWeightClass.Any, BloodAcceptSlam),
        };
    }

    /// <summary>Kuralin baglama uygunlugu ve ozgullugu; uymuyorsa -1.</summary>
    public static int Specificity(DefenseAnimationRule r, DefenseAnimContext c)
    {
        if (r == null || string.IsNullOrEmpty(r.move)) return -1;
        int score = 0;
        if (r.defense != DefenseAnimKind.Any)
        {
            if (r.defense == c.kind) score += 8;
            // Kusursuz Parry kendi kurali yoksa Parry kurallarini kullanir (tam eslesme bir puan onde).
            else if (r.defense == DefenseAnimKind.Parry && c.kind == DefenseAnimKind.PerfectParry) score += 7;
            else return -1;
        }
        if (!string.IsNullOrEmpty(r.enemyType))
        {
            if (string.IsNullOrEmpty(c.enemyType) || !c.enemyType.StartsWith(r.enemyType, StringComparison.OrdinalIgnoreCase)) return -1;
            score += 5;
        }
        if (!string.IsNullOrEmpty(r.attackId))
        {
            if (!string.Equals(r.attackId, c.attackId, StringComparison.OrdinalIgnoreCase)) return -1;
            score += 6;
        }
        if (r.motion != DefenseMotionClass.Any) { if (r.motion != c.motion) return -1; score += 3; }
        if (r.weight != DefenseWeightClass.Any) { if (r.weight != c.weight) return -1; score += 2; }
        return score;
    }

    /// <summary>En ozel uyan kural; yoksa null (genel Parry klibi).</summary>
    public static DefenseAnimationRule Resolve(IReadOnlyList<DefenseAnimationRule> rules, DefenseAnimContext c)
    {
        if (rules == null) return null;
        DefenseAnimationRule best = null;
        int bestScore = -1;
        for (int i = 0; i < rules.Count; i++)
        {
            int s = Specificity(rules[i], c);
            if (s > bestScore) { bestScore = s; best = rules[i]; }
        }
        return best;
    }

    /// <summary>
    /// Karsilama bolumunun (klibin basindan activeEnd01'ine) siginmasi gereken kural suresi (sn): savunma tuttuktan
    /// sonra bir sonraki savunmanin yasal oldugu ana kadar = toparlanma + sonuca bagli bekleme. Bekleme en kisa baglam
    /// carpaniyla (Odaklanmis) alinir: hangi baglamda olursa olsun klip kuraldan uzun surmez.
    /// </summary>
    public static float LimitSeconds(ActionRules r, DefenseAnimKind kind)
    {
        if (r == null) r = new ActionRules();
        bool blood = kind == DefenseAnimKind.BloodAccept;
        DefenseOutcomeClass o = kind == DefenseAnimKind.PerfectParry ? DefenseOutcomeClass.Perfect : DefenseOutcomeClass.Normal;
        float recovery = blood ? r.bloodAcceptRecovery : r.parryRecovery;
        float cooldown = blood ? r.BloodAcceptOutcomeCooldown(o) : r.ParryOutcomeCooldown(o);
        float ctx = Math.Min(1f, Math.Max(0.05f, r.focusedCooldownMultiplier));
        return Math.Max(0.01f, recovery + cooldown * ctx);
    }

    /// <summary>
    /// Kusursuz Parry oynatmasi (yol haritasi 2D karari B, 3. sart): karsilama bolumu kural suresine sigmiyorsa sure
    /// UZATILMAZ ve klip bastan hizlandirilmaz; klip temas (anahtar) pozundan baslar, savusturma hareketi kuyruga kayar.
    /// Kalan karsilama yine sigmiyorsa ayrica hizlandirilir. Dondurulen: baslangic (0-1); hiz out ile.
    /// </summary>
    public static float KeyPoseStart(float clipSeconds, float activeEnd01, float keyPose01, float baseSpeed, float limitSeconds, out float speed)
    {
        speed = Math.Max(0.1f, baseSpeed);
        float end = Math.Min(1f, Math.Max(0.05f, activeEnd01));
        float len = Math.Max(0f, clipSeconds);
        if (limitSeconds <= 0f || len * end / speed <= limitSeconds) return 0f;
        float start = Math.Min(Math.Max(0f, keyPose01), end - 0.05f);
        if (start < 0f) start = 0f;
        float remaining = len * (end - start);
        if (remaining / speed > limitSeconds) speed = remaining / limitSeconds;
        return start;
    }

    /// <summary>
    /// Oynatma hizi: setin hizi, karsilama bolumu (clipSeconds x activeEnd01) kural suresinden uzunsa hizlandirilir.
    /// Klip asla yavaslatilmaz.
    /// </summary>
    public static float PlaybackSpeed(float clipSeconds, float activeEnd01, float baseSpeed, float limitSeconds)
    {
        float speed = Math.Max(0.1f, baseSpeed);
        float active = Math.Max(0f, clipSeconds) * Math.Min(1f, Math.Max(0.05f, activeEnd01));
        if (limitSeconds > 0f && active / speed > limitSeconds) speed = active / limitSeconds;
        return speed;
    }
}
