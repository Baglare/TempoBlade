using System;
using System.Collections.Generic;
using System.Linq;

// K20 Annenin Kilici (danisman taslagi) saf kural testleri: AnneninKarsilik pencere/zincir gecisleri, kopma, zaman asimi,
// Yemin farki ve tanim sayilarinin tutarliligi.
public static partial class Program
{
    private static void KitAnneninKiliciTests()
    {
        WeaponKitDef d = WeaponKitCatalog.Get(WeaponKitCatalog.AnneninKilici);
        Check("tanim var", d != null);
        if (d == null) return;
        Check("danisman taslagi isaretli", d.advisorDraft);
        float window = d.Require("akort_window");
        float timeout = d.Require("mythic_chain_timeout");
        bool perfect, dodge;

        var k = new AnneninKarsilik();
        Check("pencere yokken isabet karsilik degil", !k.TryConsume(5, 0f, out perfect, out dodge) && k.Chain == 0);
        k.Open(5, 0f, window, false, false);
        Check("baska rakibe isabet pencereyi harcamaz", !k.TryConsume(6, 0.1f, out perfect, out dodge) && k.WindowOpen);
        Check("savunulan rakibe isabet karsilik", k.TryConsume(5, 0.2f, out perfect, out dodge) && k.Chain == 1 && !k.WindowOpen);
        Check("pencere bir kez harcanir", !k.TryConsume(5, 0.3f, out perfect, out dodge) && k.Chain == 1);

        // Bilinmeyen rakip (0): herhangi bir rakibe gecerli.
        k.Open(0, 1f, window, true, false);
        Check("bilinmeyen rakip penceresi herhangi bir rakibe", k.TryConsume(9, 1.1f, out perfect, out dodge) && perfect && k.Chain == 2);

        // Pencere suresi ve bosa giden pencere zinciri koparir.
        k.Open(5, 2f, window, false, false);
        Check("pencere disinda isabet karsilik degil", !k.TryConsume(5, 2f + window + 0.05f, out perfect, out dodge));
        Check("bosa giden pencere zinciri koparir", k.Tick(2f + window + 0.05f, timeout) && k.Chain == 0 && !k.WindowOpen);

        // Zincir zaman asimi.
        k.Reset();
        k.Open(5, 0f, window, false, false);
        k.TryConsume(5, 0.1f, out perfect, out dodge);
        Check("zaman asimi icinde zincir surer", !k.Tick(0.1f + timeout - 0.1f, timeout) && k.Chain == 1);
        Check("zaman asimi zinciri koparir", k.Tick(0.1f + timeout + 0.1f, timeout) && k.Chain == 0);

        // Hasar / savunma hatasi.
        k.Open(5, 20f, window, false, false);
        k.TryConsume(5, 20.1f, out perfect, out dodge);
        k.Open(5, 20.2f, window, false, false);
        Check("hasar zinciri ve pencereyi kapatir", k.Break() && k.Chain == 0 && !k.WindowOpen);
        Check("bos zincirde kopma degisiklik degil", !k.Break());

        // Ayni rakibe ust uste savunma: Perfect bilgisi korunur; Dash penceresi Parry penceresinin yerine gecmez.
        k.Reset();
        k.Open(5, 0f, window, true, false);
        k.Open(5, 0.1f, window, false, false);
        Check("ust uste savunmada Perfect korunur", k.WindowPerfect);
        k.Reset();
        k.Open(5, 0f, window, false, false);
        k.Open(5, 0.1f, window, false, true);
        Check("Dash penceresi Parry penceresini zayiflatmaz", !k.WindowFromDodge);

        // Zincir sinirsiz buyuyebilir ama yalniz gercek savunma-isabet ciftleriyle; uc cift Aclik esigini gecer.
        k.Reset();
        int min = (int)d.Require("mythic_min_chain");
        for (int i = 0; i < min; i++)
        {
            k.Open(5, i, window, false, false);
            k.TryConsume(5, i + 0.1f, out perfect, out dodge);
        }
        Check("esik kadar savunma-karsilik zinciri", k.Chain == min);

        // Pay hesabi ve Yemin farki.
        float baseS = d.Require("akort_counter_bonus"), perf = d.Require("akort_perfect_bonus"), dash = d.Require("oath_dash_bonus");
        float mm = d.Require("mythic_bonus_mult"), cm = d.Require("oath_cadence_mult");
        float plain = AnneninKarsilik.CounterShare(false, false, baseS, perf, dash, false, mm, false, cm);
        Check("Parry karsiligi taban pay", Math.Abs(plain - baseS) < 1e-5f);
        Check("Perfect karsiligi daha sert", AnneninKarsilik.CounterShare(true, false, baseS, perf, dash, false, mm, false, cm) > plain);
        Check("Dash karsiligi Parry'den hafif", AnneninKarsilik.CounterShare(false, true, baseS, perf, dash, false, mm, false, cm) < plain);
        Check("Aclik karsiligi buyutur", AnneninKarsilik.CounterShare(false, false, baseS, perf, dash, true, mm, false, cm) > plain);
        Check("Ninni: vurgu karsiligi buyutur", AnneninKarsilik.CounterShare(false, false, baseS, perf, dash, false, mm, true, cm) > plain);

        Check("pencere kisa ve pozitif (<= 2 sn)", window > 0f && window <= 2f);
        Check("Ses sinirli (<= 3 ek rakip)", d.Require("ses_max_targets") <= 3f);
        Check("yay orta genislikte (<= 140 derece)", d.Require("ability_arc_deg") <= 140f);
        Check("metin sayilari tanimla ayni", d.mythicDescription.Contains("en az " + min)
            && d.sesDescription.Contains("en çok " + (int)d.Require("ses_max_targets")));
        Check("Yemin eksenleri yon belgesindeki gibi (Parry, Cadence, Dash)",
            d.oaths.Select(o => o.axisId).OrderBy(x => x).SequenceEqual(new[] { SkillTreeIds.Cadence, SkillTreeIds.Dash, SkillTreeIds.Parry }));
    }
}
