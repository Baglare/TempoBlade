using System;
using System.Collections.Generic;
using System.Linq;

// K20 Dikilitas kitinin saf kural testleri: Hukum durum makinesi, Clash zinciri (Boyun Egmez), tanim tutarliligi.
public static partial class Program
{
    private static void KitDikilitasTests()
    {
        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.Dikilitas);
        Check("Dikilitas: tanim var", d != null);
        if (d == null) return;

        // ── Tanim ──
        Eq("Dikilitas: Akort adi", "Hüküm", d.akortName);
        Eq("Dikilitas: Ses adi", "Sarsılmaz", d.sesName);
        Eq("Dikilitas: aktif adi", "Gök Yarığı", d.abilityName);
        Eq("Dikilitas: Aclik adi", "Boyun Eğmez", d.mythicName);
        Check("Dikilitas: danisman taslagi degil", !d.advisorDraft);
        var axes = d.oaths.Select(o => o.axisId).OrderBy(a => a).ToArray();
        Check("Dikilitas: Yemin eksenleri Parry/Overdrive/Cadence",
            axes.SequenceEqual(new[] { SkillTreeIds.Cadence, SkillTreeIds.Overdrive, SkillTreeIds.Parry }), string.Join(",", axes));
        Check("Dikilitas: Yemin kimlikleri sabitlerle ayni", d.FindOath(DikilitasKitDef.OathParry) != null
            && d.FindOath(DikilitasKitDef.OathOverdrive) != null && d.FindOath(DikilitasKitDef.OathCadence) != null);
        string[] keys =
        {
            "hukum_window", "hukum_damage", "hukum_overwhelm_power", "hukum_bound_max", "hukum_max_targets", "ses_min_tier",
            "ses_stability", "ses_heavy_mult", "gok_windup", "gok_range", "gok_arc", "gok_damage", "gok_max_targets",
            "gok_verdict_mult", "mythic_chain", "mythic_chain_window", "mythic_power", "mythic_recovery_mult", "oath_parry_power", "oath_hukumdar_tier",
            "oath_hukumdar_share", "oath_hukumdar_length", "oath_hukumdar_width", "oath_hukumdar_max", "oath_ferman_power"
        };
        foreach (string k in keys) Check("Dikilitas: parametre tanimli " + k, d.Has(k));
        Check("Dikilitas: hukum ezici zafer normalden guclu", d.Require("hukum_overwhelm_power") > 1f);
        Check("Dikilitas: Ferman Clash'ten zayif", d.Require("oath_ferman_power") < 1f);
        Check("Dikilitas: hukum bagli kalma siniri pencereden uzun degil cok", d.Require("hukum_bound_max") >= 1f && d.Require("hukum_bound_max") <= 6f);
        Check("Dikilitas: Ses kademesi metinle tutarli (2)", Math.Abs(d.Require("ses_min_tier") - 2f) < 0.01f && d.sesDescription.Contains("2. kademe"));
        Check("Dikilitas: Aclik metni zincir ve pencere sayisiyla tutarli",
            d.mythicDescription.Contains("6 sn") && Math.Abs(d.Require("mythic_chain_window") - 6f) < 0.01f
            && d.mythicDescription.Contains("Zincir 2") && Math.Abs(d.Require("mythic_chain") - 2f) < 0.01f);
        Check("Dikilitas: Akort metni hedef sinirla tutarli (3)", d.akortDescription.Contains("en çok 3") && Math.Abs(d.Require("hukum_max_targets") - 3f) < 0.01f);
        Check("Dikilitas: Hukumdar metni sinirla tutarli (3)", d.FindOath(DikilitasKitDef.OathOverdrive).description.Contains("en çok 3")
            && Math.Abs(d.Require("oath_hukumdar_max") - 3f) < 0.01f);
        Eq("Dikilitas: yetenek beklemesi", 14f, d.abilityCooldown);

        // ── Hukum: kurulum ve baglanma ──
        var v = new DikilitasVerdict();
        Check("Hukum: baslangicta yok", !v.Armed && !v.Bound);
        v.Arm(5, 1f, 10f, 2.5f);
        Check("Hukum: kurulur, henuz bagli degil", v.Armed && !v.Bound);
        Check("Hukum: Clash'in kendi saldirisi (5) tasimaz", !v.OnAttackStarted(5, 10.1f) && !v.Bound);
        Check("Hukum: sonraki saldiri (6) tasir", v.OnAttackStarted(6, 10.5f) && v.BoundAttackId == 6 && v.AppliesTo(6));
        Check("Hukum: bagliyken baska saldiri tasimaz", !v.OnAttackStarted(7, 10.6f) && v.BoundAttackId == 6);
        Check("Hukum: baska saldiriya uygulanmaz", !v.AppliesTo(7));
        Eq("Hukum: isabetle harcanir", DikilitasVerdictSwing.Consumed, v.OnSwingFinished(6, true));
        Check("Hukum: harcandiktan sonra yok", !v.Armed && !v.AppliesTo(6));

        // ── Hukum: iska yanar (agir taahhut bedeli) ──
        v.Arm(1, 1f, 0f, 2.5f);
        v.OnAttackStarted(2, 0.5f);
        Eq("Hukum: iska hukmu yakar", DikilitasVerdictSwing.Lost, v.OnSwingFinished(2, false));
        Check("Hukum: yanan hukum sonraki saldiriya gecmez", !v.Armed && !v.OnAttackStarted(3, 1.1f));
        Eq("Hukum: ilgisiz savurus etkisiz", DikilitasVerdictSwing.None, v.OnSwingFinished(9, false));

        // ── Hukum: pencere ──
        v.Arm(1, 1f, 0f, 2.5f);
        Check("Hukum: pencere icinde dusmez", !v.Expire(2.4f, 3f) && v.Armed);
        Check("Hukum: pencere dolunca duser", v.Expire(2.6f, 3f) && !v.Armed);
        v.Arm(1, 1f, 0f, 2.5f);
        Check("Hukum: pencere sonrasi baslayan saldiri tasimaz", !v.OnAttackStarted(2, 3f) && !v.Armed);
        v.Arm(1, 1f, 0f, 2.5f);
        v.OnAttackStarted(2, 1f);
        Check("Hukum: bagliyken pencere dusurmez", !v.Expire(3f, 3f) && v.Bound);
        Check("Hukum: savurus sonu gelmeyen (iptal) bagli hukum sinirda duser", v.Expire(4.1f, 3f) && !v.Armed);

        // ── Hukum: teklif (Offer) ──
        v.Clear();
        Check("Offer: bos durumda kurar", v.Offer(3, 0.6f, 0f, 2.5f) && Math.Abs(v.Power - 0.6f) < 1e-4f);
        Check("Offer: daha guclu teklif zayifin yerine gecer", v.Offer(3, 1.5f, 0.2f, 2.5f) && Math.Abs(v.Power - 1.5f) < 1e-4f);
        Check("Offer: zayif teklif gucluyu ezmez", !v.Offer(3, 1f, 0.3f, 2.5f) && Math.Abs(v.Power - 1.5f) < 1e-4f);
        v.OnAttackStarted(4, 0.5f);
        Check("Offer: bagli hukum ayni saldirinin olgusuyla silinmez", !v.Offer(4, 2f, 0.6f, 2.5f) && v.BoundAttackId == 4);
        Check("Offer: sifir guc teklif edilmez", !new DikilitasVerdict().Offer(1, 0f, 0f, 1f));

        // ── S11 Boyun Egmez: iska artik affedilmez; avantaj toparlanmada ──
        v.Clear();
        v.Arm(1, 1f, 0f, 2.5f);
        v.OnAttackStarted(2, 0.5f);
        Eq("S11: Boyun Egmez iskayi affetmez (hukum yanar)", DikilitasVerdictSwing.Lost, v.OnSwingFinished(2, false));
        Check("S11: yanan hukum sonraki saldiriya kalmaz", !v.Armed && !v.OnAttackStarted(3, 1.2f));
        v.Arm(1, 1f, 0f, 2.5f);
        Check("Hukum: aktif yetenege harcanir (Take)", Math.Abs(v.Take() - 1f) < 1e-4f && !v.Armed);
        Check("Hukum: bos hukum Take 0", Math.Abs(v.Take()) < 1e-6f);
        float rm = d.Require("mythic_recovery_mult");
        Check("S11: toparlanma avantaji gercek ama olculu (0,5 < carpan < 1)", rm > 0.5f && rm < 1f, "carpan=" + rm);
        NearEq("S11: zincir kapaliyken toparlanma degismez", 1f, DikilitasRules.RecoveryMultiplier(false, rm));
        NearEq("S11: zincir acikken toparlanma carpani", rm, DikilitasRules.RecoveryMultiplier(true, rm));
        NearEq("S11: carpan yariyi asamaz", 0.5f, DikilitasRules.RecoveryMultiplier(true, 0.1f));
        NearEq("S11: carpan yavaslatamaz", 1f, DikilitasRules.RecoveryMultiplier(true, 1.4f));
        Check("S11: metin toparlanmayi soyler, iska affetmeyi soylemez",
            d.mythicDescription.Contains("toparlanma") && !d.mythicDescription.Contains("affeder"));

        // ── Clash zinciri ──
        var c = new DikilitasClashChain();
        Eq("Zincir: ilk zafer 1", 1, c.RegisterWin(0f, 6f));
        Eq("Zincir: pencere icinde 2", 2, c.RegisterWin(5f, 6f));
        Eq("Zincir: pencere disinda yeniden 1", 1, c.RegisterWin(12f, 6f));
        c.RegisterWin(13f, 6f);
        Check("Zincir: suresi dolunca kopar", !c.Expire(18.9f, 6f) && c.Expire(19.1f, 6f) && c.Count == 0);
        c.RegisterWin(20f, 6f); c.RegisterWin(21f, 6f);
        Check("Zincir: kaybedilen Clash / hasar koparir", c.Break() && c.Count == 0 && !c.Break());
        Check("Boyun Egmez: Mitik katman ve esik", DikilitasRules.MythicOn(true, 2, 2) && !DikilitasRules.MythicOn(true, 1, 2)
            && !DikilitasRules.MythicOn(false, 5, 2));

        // ── Sayisal ──
        NearEq("Hukum hasari: taban x oran x guc x carpan", 10f * 0.6f * 1.5f * 1.3f, DikilitasRules.VerdictBonus(10f, 0.6f, 1.5f, 1.3f));
        NearEq("Hukum hasari: negatif girdi sifira kirpilir", 0f, DikilitasRules.VerdictBonus(-5f, 0.6f, 1f, 1f));
        float y = d.Require("hukum_damage") * d.Require("hukum_overwhelm_power") * d.Require("mythic_power") * d.Require("ses_heavy_mult");
        Check("Dikilitas: en guclu hukum isabeti 2x vurus hasarini asmaz", y <= 2f, "oran=" + y);
    }
}
