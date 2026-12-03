using System;

/// <summary>
/// Silah Kimligi (yol haritasi 1B): alti eksen silah verisinden hesaplanir, elle girilmez. Saf C# (Unity yok); veri
/// WeaponIdentity.FromWeapon ile toplanir. Zaman modeli PlayerCombat.BeginAttackAction ve Tools/Balance/denge_hesap.py
/// ile aynidir: adim suresi = max(ritim, hazirlik + etkin + en kisa toparlanma x gecis orani).
/// Eksenler 0..1; sabit olcekler butun silahlari ayni cizelgede karsilastirir (silah degisince cizelge kendiliginden degisir).
/// </summary>
public static class WeaponIdentityMath
{
    public const int AxisCount = 6;
    public const int Speed = 0, Reach = 1, Clash = 2, GuardPressure = 3, Area = 4, Flow = 5;

    public static readonly string[] AxisNames = { "Hız", "Erişim", "Clash", "Gard baskısı", "Alan kontrolü", "Akıcılık" };
    /// <summary>Belirtme hali ("... büyütür").</summary>
    public static readonly string[] AxisAccusative = { "Hızı", "Erişimi", "Clash gücünü", "Gard baskısını", "Alan kontrolünü", "Akıcılığı" };

    private static readonly string[] Strengths =
    {
        "Hızlı: rakip toparlanmadan yeniden vurursun",
        "Uzun erişim: tehlikenin dışından vurur",
        "Ağır: silah silaha gelince üstün çıkar",
        "Gard kırıcı: kalkanı birkaç vuruşta çözer",
        "Geniş yay: kalabalığı tek savuruşta biçer",
        "Akıcı: kombodan komboya kesintisiz geçer",
    };

    private static readonly string[] Weaknesses =
    {
        "her savuruş uzun bir taahhüt",
        "rakibin dibine girmen gerekir",
        "çarpışmada geri teper",
        "gardı kırmakta zorlanır",
        "yayı dar, kalabalıkta tek hedefe kilitlenir",
        "hatalı zamanlama ciddi açıklık bırakır",
    };

    public struct Step
    {
        public float damageMultiplier;
        public float windup;          // adim hazirligi (tur carpani oncesi)
        public float cooldownAfter;
        public int hits;              // cok vuruslu adimda darbe sayisi, digerlerinde 1
        public float timeBetweenHits;
        public bool dashStrike;
        public float dashDuration;
        public float activeTime;      // > 0 ise etkin evre bu
        public float recoveryTime;    // > 0 ise toparlanma bu
        public bool committed;        // taahhutlu ya da kesilmez
        public float rangeBonus;
    }

    public struct Input
    {
        public float damage;
        public float attackRate;
        public float reach;           // attackOffset + tur ofseti + menzil x tur carpani
        public float arcDegrees;
        public float impactLead;
        public float windupMultiplier;
        public float cadenceMultiplier;   // tur bekleme x toparlanma (WeaponResolvedStats.recoveryMultiplier)
        public float comboWindowMultiplier;
        public float whiffPenaltyMultiplier;
        public float heavyHitThreshold;
        public float weaponWeight;        // ClashChoreography.WeaponWeight
        public Step[] steps;
        // kurallar
        public float sweepDuration;
        public float minAttackRecovery;
        public float recoveryToAttackFrom01;
        public float heavyAttackPower;
        public float lightAttackPower;
        public float blockGuardLight;
        public float blockGuardNormal;
        public float blockGuardHeavy;
    }

    public struct Profile
    {
        public float[] axes;
        public float cycleSeconds;
        public float cycleDamage;
        public int hitsPerCycle;
        public float DamagePerSecond => cycleSeconds > 0f ? cycleDamage / cycleSeconds : 0f;
        public bool IsValid => axes != null && axes.Length == AxisCount;
    }

    // ---------------------------------------------------------------- zaman

    /// <summary>Adimin baslangicindan sonraki saldirinin yasal anina kadar sure (sn).</summary>
    public static float StepSeconds(in Input w, in Step s)
    {
        float windup = Math.Max(0f, s.windup * w.windupMultiplier) + (s.dashStrike ? Math.Max(0f, s.dashDuration) : w.impactLead);
        int hits = Math.Max(1, s.hits);
        float sweep = Math.Max(0.02f, w.sweepDuration);
        float active = s.activeTime > 0f ? s.activeTime : (hits - 1) * Math.Max(0.01f, s.timeBetweenHits) + sweep;
        float t = Math.Max(0.05f, w.recoveryToAttackFrom01);
        if (s.recoveryTime > 0f)
            return windup + active + s.recoveryTime * t;
        float cadence = Math.Max(s.cooldownAfter, w.attackRate) * Math.Max(0.15f, w.cadenceMultiplier);
        float recovery = Math.Max(Math.Max(0f, w.minAttackRecovery), (cadence - windup - active) / t);
        return windup + active + recovery * t;
    }

    private static bool IsHeavy(in Input w, in Step s) => s.damageMultiplier >= w.heavyHitThreshold || s.committed;
    private static bool IsLight(in Step s) => s.hits > 1 || s.damageMultiplier < 0.95f;

    // ---------------------------------------------------------------- eksenler

    public static Profile Compute(in Input w)
    {
        Profile p = new Profile { axes = new float[AxisCount] };
        if (w.steps == null || w.steps.Length == 0)
            return p;

        float cycle = 0f, cycleDamage = 0f, clash = 0f, guardTotal = 0f, rangeBonus = 0f;
        int hits = 0, committed = 0;
        for (int i = 0; i < w.steps.Length; i++)
        {
            Step s = w.steps[i];
            int n = Math.Max(1, s.hits);
            cycle += StepSeconds(w, s);
            cycleDamage += w.damage * s.damageMultiplier;
            hits += n;
            bool heavy = IsHeavy(w, s), light = IsLight(s);
            clash += w.weaponWeight * (heavy ? w.heavyAttackPower : light ? w.lightAttackPower : 1f);
            guardTotal += w.damage * s.damageMultiplier * (heavy ? w.blockGuardHeavy : light ? w.blockGuardLight : w.blockGuardNormal);
            rangeBonus += s.rangeBonus;
            if (s.committed) committed++;
        }
        int count = w.steps.Length;
        p.cycleSeconds = cycle;
        p.cycleDamage = cycleDamage;
        p.hitsPerCycle = hits;

        // Hiz: saniyede hasar ani (log olcek, 0,5..4,5) ve ilk darbenin gelme suresi.
        float hitsPerSecond = cycle > 0f ? hits / cycle : 0f;
        float firstWindup = Math.Max(0f, w.steps[0].windup * w.windupMultiplier) + (w.steps[0].dashStrike ? w.steps[0].dashDuration : w.impactLead);
        float speed = 0.75f * LogNorm(hitsPerSecond, 0.5f, 4.5f) + 0.25f * Norm(0.45f - firstWindup, 0f, 0.4f);

        // Erisim: savurus ucunun ortalama uzakligi.
        float reach = w.reach + rangeBonus / count;
        float reachAxis = Norm(reach, 1.3f, 2.7f);

        // Clash: silah agirligi x adim agirligi (BladeClash oyuncu gucu, Tempo ve zamanlama haric).
        float clashAxis = Norm(clash / count, 0.6f, 1.8f);

        // Gard baskisi: hasar ani basina gard hasari. Gard yenilenir; onu tek darbenin agirligi yener, sik hafif vurus
        // degil (siklik Hiz ekseninde). Bu yuzden hancer gardda geride, cekic onde; aralik dovusu bu ekseni buyutmez.
        float guardAxis = LogNorm(guardTotal / Math.Max(1, hits), 8f, 120f);

        // Alan kontrolu: savurusun taradigi daire dilimi (yay x erisim^2).
        float area = (float)(Math.PI * reach * reach * Clamp(w.arcDegrees, 0f, 360f) / 360f);
        float areaAxis = Norm((float)Math.Sqrt(Math.Max(0f, area)), 0.9f, 2.65f);

        // Akicilik: kombo penceresi, toparlanma ritmi, taahhutlu adim payi ve iska cezasi.
        float flow = 0.35f * Norm(w.comboWindowMultiplier, 0.8f, 1.2f)
                     + 0.35f * Norm(1.35f - w.cadenceMultiplier, 0f, 0.55f)
                     + 0.15f * (1f - committed / (float)count)
                     + 0.15f * Norm(1.25f - w.whiffPenaltyMultiplier, 0f, 0.4f);

        p.axes[Speed] = speed;
        p.axes[Reach] = reachAxis;
        p.axes[Clash] = clashAxis;
        p.axes[GuardPressure] = guardAxis;
        p.axes[Area] = areaAxis;
        p.axes[Flow] = Clamp(flow, 0f, 1f);
        return p;
    }

    // ---------------------------------------------------------------- yazi

    /// <summary>Bu farkin altinda eksen olcuyle ayni sayilir; bunun ustu "biraz", BoldDelta ustu belirgin.</summary>
    public const float MildDelta = 0.025f;
    public const float BoldDelta = 0.1f;

    private static readonly string[] MildStrengths =
    {
        "biraz daha hızlı", "erişimi biraz daha uzun", "çarpışmada biraz daha ağır",
        "gardı biraz daha çabuk çözer", "yayı biraz daha geniş", "biraz daha akıcı",
    };

    private static readonly string[] MildWeaknesses =
    {
        "biraz daha yavaş", "erişimi biraz kısa", "çarpışmada biraz hafif",
        "gardı biraz yavaş çözer", "yayı biraz dar", "zamanlamaya biraz daha duyarlı",
    };

    /// <summary>Olcuye (baslangic kilici) gore en cok one cikan ve en cok geri kalan eksen; MildDelta altindaysa -1.</summary>
    public static void StrongestAndWeakest(in Profile p, in Profile measure, out int strongest, out int weakest,
        out float strongDelta, out float weakDelta)
    {
        strongest = weakest = -1;
        strongDelta = weakDelta = 0f;
        if (!p.IsValid || !measure.IsValid) return;
        for (int i = 0; i < AxisCount; i++)
        {
            float d = p.axes[i] - measure.axes[i];
            if (d >= MildDelta && d > strongDelta) { strongDelta = d; strongest = i; }
            if (d <= -MildDelta && d < weakDelta) { weakDelta = d; weakest = i; }
        }
    }

    /// <summary>
    /// Tek cumlelik kimlik ve zaaf: olcu silahina gore en cok one cikan ve en cok geri kalan eksen. Fark buyukse
    /// kesin ifade ("Hizli: ..."), kucukse "biraz" ifadesi; ikisi de yoksa olcu cumlesi.
    /// </summary>
    public static string Describe(in Profile p, in Profile measure)
    {
        StrongestAndWeakest(p, measure, out int strong, out int weak, out float sd, out float wd);
        if (strong < 0 && weak < 0)
            return "Ölçü silahı: her işi orta yapar; hiçbir şeyde öne çıkmaz.";

        bool boldStrong = strong >= 0 && sd >= BoldDelta;
        bool boldWeak = weak >= 0 && -wd >= BoldDelta;
        string head = strong < 0 ? "Ölçüye yakın"
            : boldStrong ? Strengths[strong]
            : "Ölçüye yakın, " + MildStrengths[strong];
        if (weak < 0)
            return head + "; belirgin bir zaafı yok.";
        return head + "; ama " + (boldWeak ? Weaknesses[weak] : MildWeaknesses[weak]) + ".";
    }

    /// <summary>Iki profil arasinda en cok buyuyen eksen; buyume yoksa -1.</summary>
    public static int MostGrown(in Profile before, in Profile after, out float delta)
    {
        delta = 0f;
        int best = -1;
        if (!before.IsValid || !after.IsValid) return best;
        for (int i = 0; i < AxisCount; i++)
        {
            float d = after.axes[i] - before.axes[i];
            if (d > delta + 1e-4f) { delta = d; best = i; }
        }
        return best;
    }

    // ---------------------------------------------------------------- yardimci

    private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

    private static float Norm(float v, float lo, float hi) => hi > lo ? Clamp((v - lo) / (hi - lo), 0f, 1f) : 0f;

    private static float LogNorm(float v, float lo, float hi)
    {
        if (v <= lo) return 0f;
        return Norm((float)Math.Log(v / lo), 0f, (float)Math.Log(hi / lo));
    }
}
