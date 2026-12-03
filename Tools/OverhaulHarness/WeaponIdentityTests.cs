using System;

// Silah Kimligi (yol haritasi 1B): alti eksen hesabi, zaman modeli ve tek cumle. RunExtraGroups() icinden cagrilir.
// Silahlar WeaponComboDefaults'taki tur kombolarinin elle kopyasidir; kural sayilari CombatCoreRules varsayilanlari.
public static partial class Program
{
    public static void WeaponIdentityGroups()
    {
        Group("WI-1 Adim suresi = eylem cizelgesi", WiStepTime);
        Group("WI-2 Olcu kilici ve tur imzalari", WiArchetypes);
        Group("WI-3 Eksenler veriye tepki verir", WiMonotonic);
        Group("WI-4 Cumle: kesin, biraz, olcu", WiSentence);
        Group("WI-5 Demirci buyumesi", WiGrowth);
        Group("WI-6 Bos ve bozuk girdi", WiEdges);
    }

    private static WeaponIdentityMath.Step WiStep(float dmg, float windup, float cooldown, bool committed = false, float rangeBonus = 0f)
        => new WeaponIdentityMath.Step { damageMultiplier = dmg, windup = windup, cooldownAfter = cooldown, hits = 1, committed = committed, rangeBonus = rangeBonus };

    private static WeaponIdentityMath.Step WiMulti(float dmg, int hits, float between, float windup, float cooldown)
        => new WeaponIdentityMath.Step { damageMultiplier = dmg, windup = windup, cooldownAfter = cooldown, hits = hits, timeBetweenHits = between };

    private static WeaponIdentityMath.Input WiBase(float damage, float rate, float reach, float arc, float lead, float weight, WeaponIdentityMath.Step[] steps)
    {
        CombatCoreRules r = new CombatCoreRules();
        return new WeaponIdentityMath.Input
        {
            damage = damage, attackRate = rate, reach = reach, arcDegrees = arc, impactLead = lead,
            windupMultiplier = 1f, cadenceMultiplier = 1f, comboWindowMultiplier = 1.05f, whiffPenaltyMultiplier = 1f,
            heavyHitThreshold = 1.4f, weaponWeight = weight, steps = steps,
            sweepDuration = 0.14f,
            minAttackRecovery = r.action.minAttackRecovery,
            recoveryToAttackFrom01 = r.action.recoveryToAttackFrom01,
            heavyAttackPower = r.clash.heavyAttackPower,
            lightAttackPower = r.clash.lightAttackPower,
            blockGuardLight = r.enemy.blockGuardMultLight,
            blockGuardNormal = r.enemy.blockGuardMultNormal,
            blockGuardHeavy = r.enemy.blockGuardMultHeavy,
        };
    }

    // Olcu: baslangic kilici (20 / 0,5 sn / 0,95 menzil + 1 ofset), kilic kombosu.
    private static WeaponIdentityMath.Input WiSword() => WiBase(20f, 0.5f, 1.95f, 100f, 0.07f, 1f, new[]
    {
        WiStep(1.0f, 0.04f, 0.3f), WiStep(1.05f, 0.04f, 0.32f), WiStep(1.5f, 0.12f, 0.5f),
    });

    private static WeaponIdentityMath.Input WiDagger()
    {
        var w = WiBase(17.5f, 0.4f, 1.48f, 90f, 0.04f, 0.85f, new[]
        {
            WiStep(0.8f, 0.02f, 0.26f), WiStep(0.8f, 0.02f, 0.26f), WiStep(0.85f, 0.03f, 0.28f),
            WiMulti(1.6f, 3, 0.07f, 0.06f, 0.45f),
        });
        w.windupMultiplier = 0.85f; w.cadenceMultiplier = 0.92f * 0.92f; w.comboWindowMultiplier = 1.15f;
        w.whiffPenaltyMultiplier = 0.9f; w.heavyHitThreshold = 1.6f;
        return w;
    }

    private static WeaponIdentityMath.Input WiHammer()
    {
        var w = WiBase(44f, 1.24f, 2.05f, 120f, 0.12f, 1.35f, new[]
        {
            WiStep(1.25f, 0.08f, 0.6f), WiStep(1.8f, 0.16f, 0.8f, true, 0.1f),
        });
        w.windupMultiplier = 1.18f; w.cadenceMultiplier = 1.08f * 1.18f; w.comboWindowMultiplier = 0.85f;
        w.whiffPenaltyMultiplier = 1.2f; w.heavyHitThreshold = 1.2f;
        return w;
    }

    private static void WiStepTime()
    {
        var w = WiSword();
        var s = w.steps[0];
        // PlayerCombat.BeginAttackAction: hazirlik + etkin + toparlanma x gecis orani; toparlanma = RecoveryForCadence.
        float windup = s.windup * w.windupMultiplier + w.impactLead;
        float active = w.sweepDuration;
        float cadence = Math.Max(s.cooldownAfter, w.attackRate) * w.cadenceMultiplier;
        float rec = ActionSpec.RecoveryForCadence(cadence, windup, active, w.recoveryToAttackFrom01, w.minAttackRecovery);
        NearEq("normal adim", windup + active + rec * w.recoveryToAttackFrom01, WeaponIdentityMath.StepSeconds(w, s), 1e-5f);
        NearEq("ritim belirler: adim suresi = aralik", 0.5f, WeaponIdentityMath.StepSeconds(w, s), 1e-4f);

        var m = WiMulti(1.6f, 3, 0.07f, 0.06f, 0.45f);
        float mw = 0.06f + w.impactLead, ma = 2 * 0.07f + 0.14f;
        float mr = ActionSpec.RecoveryForCadence(0.5f, mw, ma, w.recoveryToAttackFrom01, w.minAttackRecovery);
        NearEq("cok vuruslu adim", mw + ma + mr * w.recoveryToAttackFrom01, WeaponIdentityMath.StepSeconds(w, m), 1e-5f);

        var d = new WeaponIdentityMath.Step { damageMultiplier = 1f, hits = 1, dashStrike = true, dashDuration = 0.25f, windup = 0.05f, cooldownAfter = 0.2f };
        float dw = 0.05f + 0.25f; // atilma vurusunda darbe gecikmesi yerine atilma suresi
        float dr = ActionSpec.RecoveryForCadence(0.5f, dw, 0.14f, w.recoveryToAttackFrom01, w.minAttackRecovery);
        NearEq("atilma vurusu", dw + 0.14f + dr * w.recoveryToAttackFrom01, WeaponIdentityMath.StepSeconds(w, d), 1e-5f);

        var e = WiStep(1f, 0.1f, 0.3f); e.activeTime = 0.2f; e.recoveryTime = 0.4f;
        NearEq("elle evreler", 0.1f + 0.07f + 0.2f + 0.4f * w.recoveryToAttackFrom01, WeaponIdentityMath.StepSeconds(w, e), 1e-5f);
    }

    private static void WiArchetypes()
    {
        var sword = WeaponIdentityMath.Compute(WiSword());
        var dagger = WeaponIdentityMath.Compute(WiDagger());
        var hammer = WeaponIdentityMath.Compute(WiHammer());
        Check("profil gecerli", sword.IsValid && dagger.IsValid && hammer.IsValid);
        bool inRange = true;
        foreach (var p in new[] { sword, dagger, hammer })
            foreach (float a in p.axes) inRange &= a >= 0f && a <= 1f;
        Check("eksenler 0..1", inRange);
        for (int i = 0; i < WeaponIdentityMath.AxisCount; i++)
            Check("olcu ortada: " + WeaponIdentityMath.AxisNames[i], sword.axes[i] > 0.3f && sword.axes[i] < 0.75f, sword.axes[i].ToString("F2"));

        Check("hancer olcuden hizli", dagger.axes[WeaponIdentityMath.Speed] > sword.axes[WeaponIdentityMath.Speed] + 0.15f);
        Check("hancer olcuden kisa", dagger.axes[WeaponIdentityMath.Reach] < sword.axes[WeaponIdentityMath.Reach] - 0.15f);
        Check("hancer olcuden akici", dagger.axes[WeaponIdentityMath.Flow] > sword.axes[WeaponIdentityMath.Flow]);
        Check("hancer gardda geride", dagger.axes[WeaponIdentityMath.GuardPressure] < sword.axes[WeaponIdentityMath.GuardPressure] - 0.1f);
        Check("cekic olcuden yavas", hammer.axes[WeaponIdentityMath.Speed] < sword.axes[WeaponIdentityMath.Speed] - 0.3f);
        Check("cekic clash ustun", hammer.axes[WeaponIdentityMath.Clash] > sword.axes[WeaponIdentityMath.Clash] + 0.3f);
        Check("cekic gard kirici", hammer.axes[WeaponIdentityMath.GuardPressure] > sword.axes[WeaponIdentityMath.GuardPressure] + 0.2f);
        Check("cekic akicilikta geride", hammer.axes[WeaponIdentityMath.Flow] < sword.axes[WeaponIdentityMath.Flow] - 0.3f);

        // Saniyelik hasar: olcu kilici (Tools/Balance/denge_hesap.py ile ayni model) ~ 20 x 3,55 / 1,55 sn
        NearEq("olcu saniyelik hasar", 20f * 3.55f / sword.cycleSeconds, sword.DamagePerSecond, 1e-3f);
        Eq("hancer dongu darbesi", 6, dagger.hitsPerCycle);
    }

    private static void WiMonotonic()
    {
        var b = WeaponIdentityMath.Compute(WiSword());
        var w = WiSword(); w.damage = 30f;
        var dmg = WeaponIdentityMath.Compute(w);
        Check("hasar -> gard baskisi artar", dmg.axes[WeaponIdentityMath.GuardPressure] > b.axes[WeaponIdentityMath.GuardPressure]);
        NearEq("hasar -> hiz degismez", b.axes[WeaponIdentityMath.Speed], dmg.axes[WeaponIdentityMath.Speed], 1e-5f);

        w = WiSword(); w.attackRate = 0.4f;
        var fast = WeaponIdentityMath.Compute(w);
        Check("kisa aralik -> hiz artar", fast.axes[WeaponIdentityMath.Speed] > b.axes[WeaponIdentityMath.Speed]);
        NearEq("kisa aralik -> gard baskisi degismez", b.axes[WeaponIdentityMath.GuardPressure], fast.axes[WeaponIdentityMath.GuardPressure], 1e-5f);

        w = WiSword(); w.reach = 2.3f;
        var longer = WeaponIdentityMath.Compute(w);
        Check("erisim -> erisim artar", longer.axes[WeaponIdentityMath.Reach] > b.axes[WeaponIdentityMath.Reach]);
        Check("erisim -> alan artar", longer.axes[WeaponIdentityMath.Area] > b.axes[WeaponIdentityMath.Area]);

        w = WiSword(); w.arcDegrees = 160f;
        Check("genis yay -> alan artar, erisim ayni",
            WeaponIdentityMath.Compute(w).axes[WeaponIdentityMath.Area] > b.axes[WeaponIdentityMath.Area]
            && Math.Abs(WeaponIdentityMath.Compute(w).axes[WeaponIdentityMath.Reach] - b.axes[WeaponIdentityMath.Reach]) < 1e-5f);

        w = WiSword(); w.weaponWeight = 1.35f;
        Check("agirlik -> clash artar", WeaponIdentityMath.Compute(w).axes[WeaponIdentityMath.Clash] > b.axes[WeaponIdentityMath.Clash]);

        w = WiSword(); w.steps[2].committed = true;
        Check("taahhutlu adim -> akicilik duser", WeaponIdentityMath.Compute(w).axes[WeaponIdentityMath.Flow] < b.axes[WeaponIdentityMath.Flow]);
    }

    private static void WiSentence()
    {
        var m = WeaponIdentityMath.Compute(WiSword());
        Eq("olcu kendi cumlesi", "Ölçü silahı: her işi orta yapar; hiçbir şeyde öne çıkmaz.", WeaponIdentityMath.Describe(m, m));

        string dagger = WeaponIdentityMath.Describe(WeaponIdentityMath.Compute(WiDagger()), m);
        Check("hancer: kesin guc + zaaf", (dagger.StartsWith("Hızlı") || dagger.StartsWith("Akıcı")) && dagger.Contains("; ama "), dagger);
        Check("hancer zaafi gard, alan ya da erisim", dagger.Contains("gardı kırmakta") || dagger.Contains("yayı dar") || dagger.Contains("dibine"), dagger);

        string hammer = WeaponIdentityMath.Describe(WeaponIdentityMath.Compute(WiHammer()), m);
        Check("cekic: agir, zaaf hiz ya da akicilik",
            hammer.StartsWith("Ağır:") && (hammer.Contains("taahhüt") || hammer.Contains("zamanlama")), hammer);

        var w = WiSword(); w.reach = 2.0f;
        string mild = WeaponIdentityMath.Describe(WeaponIdentityMath.Compute(w), m);
        Check("kucuk fark 'biraz' der", mild.StartsWith("Ölçüye yakın, erişimi biraz daha uzun"), mild);

        WeaponIdentityMath.StrongestAndWeakest(WeaponIdentityMath.Compute(WiHammer()), m, out int s, out int k, out float sd, out float wd);
        Check("guclu ve zaaf ekseni farkli", s >= 0 && k >= 0 && s != k && sd > 0f && wd < 0f);
        Check("cumle tek cumle", hammer.EndsWith(".") && hammer.IndexOf('.') == hammer.Length - 1, hammer);
    }

    private static void WiGrowth()
    {
        var before = WeaponIdentityMath.Compute(WiSword());
        var w = WiSword(); w.damage += 6f; // +6 seviyesine kadar hasar artisi
        int axis = WeaponIdentityMath.MostGrown(before, WeaponIdentityMath.Compute(w), out float delta);
        Eq("hasar dovusu gard baskisini buyutur", WeaponIdentityMath.GuardPressure, axis);
        Check("buyume pozitif", delta > 0f);

        w = WiSword(); w.attackRate -= 0.06f;
        axis = WeaponIdentityMath.MostGrown(before, WeaponIdentityMath.Compute(w), out _);
        Eq("aralik dovusu hizi buyutur", WeaponIdentityMath.Speed, axis);

        Eq("ayni profil buyumez", -1, WeaponIdentityMath.MostGrown(before, before, out _));
        Eq("eksen belirtme hali", "Gard baskısını", WeaponIdentityMath.AxisAccusative[WeaponIdentityMath.GuardPressure]);
    }

    private static void WiEdges()
    {
        var w = WiSword(); w.steps = null;
        var p = WeaponIdentityMath.Compute(w);
        Check("adimsiz silah: eksenler sifir", p.IsValid && Array.TrueForAll(p.axes, a => a == 0f));
        Eq("adimsiz silah: saniyelik 0", 0f, p.DamagePerSecond);
        var empty = default(WeaponIdentityMath.Profile);
        Check("gecersiz profil cumlesi cokmez", WeaponIdentityMath.Describe(empty, empty).Length > 0);
        Eq("gecersiz profil buyumez", -1, WeaponIdentityMath.MostGrown(empty, p, out _));
        w = WiSword(); w.cadenceMultiplier = 0f; w.recoveryToAttackFrom01 = 0f;
        Check("sifir carpanlar sonlu", !float.IsNaN(WeaponIdentityMath.Compute(w).cycleSeconds) && WeaponIdentityMath.Compute(w).cycleSeconds > 0f);
    }
}
