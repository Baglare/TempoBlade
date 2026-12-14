using System;
using System.Collections.Generic;
using System.Linq;

// K20 Fay Hatti kitinin saf kural testleri: FayHattiFault durum gecisleri, ust sinirlar, sifirlanma, Yemin farki ve
// tanim sayilarinin tutarliligi.
public static partial class Program
{
    private static void KitFayHattiTests()
    {
        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.FayHatti);
        Check("tanim var", d != null);
        if (d == null) return;
        float window = d.Require("akort_window");
        int max = (int)d.Require("akort_max_pressure");

        // Ardisik isabet baski biriktirir; ayni saldirinin ikinci vurusu sayilmaz.
        var f = new FayHattiFault();
        FayHattiFault.HitResult r = f.RegisterHit(7, 1, 0f, window, max, 1);
        Check("ilk isabet fayi kurar", r.counted && r.newTarget && f.TargetId == 7 && f.Pressure == 1);
        Eq("ilk isabet bonus almaz (onceki baski 0)", 0, r.pressureBefore);
        r = f.RegisterHit(7, 1, 0.1f, window, max, 1);
        Check("ayni saldirinin ikinci vurusu baski vermez", !r.counted && f.Pressure == 1);
        r = f.RegisterHit(7, 2, 0.6f, window, max, 1);
        Check("ikinci saldiri baskiyi artirir", r.counted && r.pressureBefore == 1 && f.Pressure == 2);

        // Baska rakip: ayni saldiri icinde fayi bozmaz, baski vermez.
        r = f.RegisterHit(9, 3, 0.9f, window, max, 1);
        Check("baska rakip baski vermez", !r.counted && f.TargetId == 7 && f.Pressure == 2);
        Check("fay hedefi bu saldirida vurulmadi", !f.HitThisAttack(3));
        f.Retarget(9, 3, 0.9f);
        Check("saldiri sonu: fay yeni rakibe gecer, baski 1", f.TargetId == 9 && f.Pressure == 1 && f.HitThisAttack(3));

        // Ust sinir.
        f.Reset();
        for (int i = 0; i < 10; i++) f.RegisterHit(7, 10 + i, 0.5f * i, window, max, 1);
        Eq("baski ust siniri", max, f.Pressure);

        // Uzun ara keser.
        Check("pencere icinde surer", !f.Expire(4.5f + window * 0.5f, window) && f.Pressure == max);
        Check("uzun ara fayi kapatir", f.Expire(4.5f + window + 0.01f, window) && f.TargetId == 0 && f.Pressure == 0);

        // S12 Ses: T2+ ve baski esikteyken HER uygun agir isabet artci dogurur (tek seferlik hazirlik yok).
        int sesTier = (int)d.Require("ses_min_tier"), sesP = (int)d.Require("ses_min_pressure");
        Check("S12: esikte agir isabet artci", FayHattiFault.ArtciTriggers(true, sesTier, sesTier, true, true, sesP, sesP));
        Check("S12: art arda ikinci agir isabet de artci (harcanan hazirlik yok)",
            FayHattiFault.ArtciTriggers(true, sesTier, sesTier, true, true, sesP + 1, sesP)
            && FayHattiFault.ArtciTriggers(true, 3, sesTier, true, true, sesP + 2, sesP));
        Check("S12: hafif isabet artci dogurmaz", !FayHattiFault.ArtciTriggers(true, sesTier, sesTier, false, true, sesP, sesP));
        Check("S12: dusuk kademe artci dogurmaz", !FayHattiFault.ArtciTriggers(true, sesTier - 1, sesTier, true, true, sesP, sesP));
        Check("S12: tek acilis vurusu (baski esik alti) artci dogurmaz", !FayHattiFault.ArtciTriggers(true, sesTier, sesTier, true, true, sesP - 1, sesP));
        Check("S12: sayilmayan isabet (ayni saldiri / baska rakip) artci dogurmaz", !FayHattiFault.ArtciTriggers(true, sesTier, sesTier, true, false, sesP, sesP));
        Check("S12: Ses katmani kapaliyken artci yok", !FayHattiFault.ArtciTriggers(false, 3, sesTier, true, true, sesP, sesP));
        f.Reset();
        Check("S12: fay yokken hazir degil", !f.ArtciReady(true, sesTier, sesTier, sesP));
        f.RegisterHit(7, 1, 0f, window, max, 1);
        Check("S12: tek isabetten sonra sonraki agir isabet hazir", f.ArtciReady(true, sesTier, sesTier, sesP) == (1 + 1 >= sesP));
        Check("S12: metin 'her agir isabet' der", d.sesDescription.Contains("her ağır isabet") && !d.sesDescription.Contains("bir sonraki"));

        // Parry Yemini: yalniz fay hedefi ve pencere icinde; ust sinir korunur.
        f.Reset();
        Check("fay yokken savunma baski vermez", !f.AddDefensePressure(7, 0f, window, max, 1));
        f.RegisterHit(7, 1, 0f, window, max, 1);
        Check("baska rakibin savusturulmasi baski vermez", !f.AddDefensePressure(8, 0.2f, window, max, 1) && f.Pressure == 1);
        Check("fay hedefinin savusturulmasi baski ekler", f.AddDefensePressure(7, 0.3f, window, max, 1) && f.Pressure == 2);
        Check("pencere disinda savunma baski vermez", !f.AddDefensePressure(7, 0.3f + window + 0.1f, window, max, 1));
        for (int i = 0; i < 10; i++) f.AddDefensePressure(7, 0.3f, window, max, 1);
        Eq("savunma ust siniri asamaz", max, f.Pressure);

        // Yemin farki: Overdrive siniri, Cadence vurgu kazanci.
        int extra = (int)d.Require("oath_overdrive_extra_pressure");
        var od = new FayHattiFault();
        for (int i = 0; i < 10; i++) od.RegisterHit(7, i + 1, 0.3f * i, window, max + extra, 1);
        Check("Derin Fay siniri buyutur", od.Pressure == max + extra && od.Pressure > max, "baski=" + od.Pressure);
        var cad = new FayHattiFault();
        cad.RegisterHit(7, 1, 0f, window, max, (int)d.Require("oath_cadence_accent_gain"));
        Eq("Olculu Kirik: vurgu iki baski", 2, cad.Pressure);

        // Fay Kirilmasi baskiyi bosaltir.
        f.Reset();
        f.RegisterHit(7, 1, 0f, window, max, 1);
        f.RegisterHit(7, 2, 0.4f, window, max, 1);
        Eq("Kirilma bosaltilan baski", 2, f.Release());
        Check("Kirilma sonrasi fay kapali", f.TargetId == 0 && f.Pressure == 0 && !f.ArtciReady(true, 3, 2, 2));

        // Bonus hesabi ve tanim tutarliligi.
        Check("bonus payi baskiyla dogrusal", Math.Abs(FayHattiFault.BonusShare(3, 0.06f) - 0.18f) < 1e-5f);
        Check("negatif baski bonus vermez", FayHattiFault.BonusShare(-2, 0.06f) == 0f);
        Check("Aclik esigi ust sinirdan buyuk degil", d.Require("mythic_min_pressure") <= max);
        Check("Ses esigi Aclik esiginden buyuk degil", d.Require("ses_min_pressure") <= d.Require("mythic_min_pressure"));
        Check("T3 artci T2'den zayif degil", d.Require("ses_heavy_bonus_t3") >= d.Require("ses_heavy_bonus"));
        Check("tam baski Akort payi Igne/Yetim Celik bandinda (<= 0.5)", max * d.Require("akort_per_pressure") <= 0.5f);
        Check("yarik dar (yari genislik < uzunlugun onda biri)", d.Require("ability_half_width") < d.Require("ability_length") * 0.1f);
        Check("hazirlik pozitif (taahhut)", d.Require("ability_windup") > 0f);
        Check("metin sayilari tanimla ayni", d.akortDescription.Contains("en çok " + max) && d.FindOath(FayHattiKitDef.OathOverdrive) != null
            && d.FindOath(FayHattiKitDef.OathOverdrive).description.Contains("en çok " + (max + extra)));
        Check("Yemin eksenleri tablodaki gibi (Overdrive, Cadence, Parry)",
            d.oaths.Select(o => o.axisId).OrderBy(x => x).SequenceEqual(new[] { SkillTreeIds.Cadence, SkillTreeIds.Overdrive, SkillTreeIds.Parry }));
    }
}
