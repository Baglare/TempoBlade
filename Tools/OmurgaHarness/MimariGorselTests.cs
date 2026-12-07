using System;
using System.Collections.Generic;
using System.IO;

// Mimari bulgu duzeltmeleri, gorsel hat (K44/K45): derleme yoklamasinin basari sozlesmesi ve cikti yeri korumasi.
public static partial class Program
{
    private static Dictionary<string, PlayerBuildSmokeRules.StepResult> SmokeSteps(PlayerBuildSmokeRules.StepResult all)
    {
        var steps = new Dictionary<string, PlayerBuildSmokeRules.StepResult>();
        foreach (string name in PlayerBuildSmokeRules.CriticalSteps) steps[name] = all;
        return steps;
    }

    // ───────────────────────── K45 ─────────────────────────
    private static void MimariGorselSmokeKarar()
    {
        const PlayerBuildSmokeRules.StepResult G = PlayerBuildSmokeRules.StepResult.Gecti;
        const PlayerBuildSmokeRules.StepResult K = PlayerBuildSmokeRules.StepResult.Kaldi;
        const PlayerBuildSmokeRules.StepResult O = PlayerBuildSmokeRules.StepResult.Olculemedi;

        Eq("adim: kosul gorulmedi -> olculemedi (deger ne olursa olsun)", O, PlayerBuildSmokeRules.Grade(false, true));
        Eq("adim: goruldu ve dogru -> gecti", G, PlayerBuildSmokeRules.Grade(true, true));
        Eq("adim: goruldu ve yanlis -> kaldi", K, PlayerBuildSmokeRules.Grade(true, false));

        var steps = SmokeSteps(G);
        Eq("hepsi gecti, hata yok: basarili", PlayerBuildSmokeRules.Verdict.Basarili, PlayerBuildSmokeRules.Decide(steps, 0, true));
        Eq("basarili cikis kodu 0", 0, PlayerBuildSmokeRules.ExitCode(PlayerBuildSmokeRules.Verdict.Basarili));

        // Eski sozlesme: uc gorsel bayrak dogruysa hata sayisi ne olursa olsun ok=True ve cikis 0 idi.
        Eq("uc gorsel bayrak dogru ama gunlukte hata var: basarisiz", PlayerBuildSmokeRules.Verdict.Basarisiz,
            PlayerBuildSmokeRules.Decide(steps, 1, true));

        steps = SmokeSteps(G);
        steps["hubNpc"] = K;
        Eq("Hub'da NPC yok: basarisiz", PlayerBuildSmokeRules.Verdict.Basarisiz, PlayerBuildSmokeRules.Decide(steps, 0, true));
        Eq("kalan adim adiyla raporlanir", "hubNpc", string.Join(",", PlayerBuildSmokeRules.Failed(steps)));

        steps = SmokeSteps(G);
        steps["dusman"] = O;
        Eq("dusman beklemesi doldu: olculemedi (basarili degil, basarisiz da degil)", PlayerBuildSmokeRules.Verdict.Olculemedi,
            PlayerBuildSmokeRules.Decide(steps, 0, true));
        Eq("olculemeyen adim adiyla raporlanir", "dusman", string.Join(",", PlayerBuildSmokeRules.Unmeasured(steps)));
        Eq("kalan liste bos", 0, PlayerBuildSmokeRules.Failed(steps).Count);

        steps["astralOda"] = K;
        Eq("hem kalan hem olculemeyen: basarisiz one gecer", PlayerBuildSmokeRules.Verdict.Basarisiz,
            PlayerBuildSmokeRules.Decide(steps, 0, true));

        steps = SmokeSteps(G);
        steps.Remove("oyunGorunumu");
        Eq("yazilmamis kritik adim (yoklama yarida kaldi): olculemedi", PlayerBuildSmokeRules.Verdict.Olculemedi,
            PlayerBuildSmokeRules.Decide(steps, 0, true));
        Eq("hic adim yok: olculemedi", PlayerBuildSmokeRules.Verdict.Olculemedi,
            PlayerBuildSmokeRules.Decide(new Dictionary<string, PlayerBuildSmokeRules.StepResult>(), 0, true));
        Eq("adim sozlugu yok: olculemedi", PlayerBuildSmokeRules.Verdict.Olculemedi, PlayerBuildSmokeRules.Decide(null, 0, true));

        steps = SmokeSteps(G);
        steps["gercekKayit"] = K;
        Eq("kritik listede olmayan adim da kalirsa basarisiz (gercek kayit degisti)", PlayerBuildSmokeRules.Verdict.Basarisiz,
            PlayerBuildSmokeRules.Decide(steps, 0, true));
        Eq("kritik olmayan kalan adim listenin sonunda", "gercekKayit", string.Join(",", PlayerBuildSmokeRules.Failed(steps)));

        Eq("yalitim yoksa her sey gecse de yalitimYok", PlayerBuildSmokeRules.Verdict.YalitimYok,
            PlayerBuildSmokeRules.Decide(SmokeSteps(G), 0, false));

        var codes = new HashSet<int>();
        foreach (PlayerBuildSmokeRules.Verdict v in Enum.GetValues(typeof(PlayerBuildSmokeRules.Verdict)))
        {
            int code = PlayerBuildSmokeRules.ExitCode(v);
            codes.Add(code);
            Check("cikis kodu yalniz basarilida sifir: " + v, (code == 0) == (v == PlayerBuildSmokeRules.Verdict.Basarili));
        }
        Eq("her kararin cikis kodu ayri", 4, codes.Count);

        steps = SmokeSteps(G);
        List<string> head = PlayerBuildSmokeRules.Header(PlayerBuildSmokeRules.Verdict.Basarili, steps);
        Eq("rapor: ilk satir eski bicim ok=True", "ok=True", head[0]);
        Eq("rapor: sonuc satiri", "sonuc=basarili", head[1]);
        steps["hub"] = O;
        steps["hubNpc"] = K;
        head = PlayerBuildSmokeRules.Header(PlayerBuildSmokeRules.Decide(steps, 0, true), steps);
        Eq("rapor: basarisizda ok=False", "ok=False", head[0]);
        Eq("rapor: basarisiz sonuc", "sonuc=basarisiz", head[1]);
        Eq("rapor: cikis kodu satiri", "cikisKodu=2", head[2]);
        Eq("rapor: kalan satiri", "kalan=hubNpc", head[3]);
        Eq("rapor: olculemeyen satiri", "olculemeyen=hub", head[4]);
    }

    // ───────────────────────── K44 ─────────────────────────
    private static void MimariGorselSmokeCikti()
    {
        string save = Path.Combine(Path.GetTempPath(), "tb-smoke-harness", "TempoBlade");
        Check("cikti kayit klasorunun icinde: reddedilir", PlayerBuildSmokeRules.IsInside(Path.Combine(save, "smoke.txt"), save));
        Check("alt klasor de icinde sayilir", PlayerBuildSmokeRules.IsInside(Path.Combine(save, "alt", "smoke.txt"), save));
        Check("buyuk/kucuk harf ve ters bolu farki kandirmaz",
            PlayerBuildSmokeRules.IsInside(save.ToUpperInvariant().Replace('\\', '/') + "/smoke.txt", save));
        Check("kardes klasor (TempoBlade_Studio) icinde degil", !PlayerBuildSmokeRules.IsInside(Path.Combine(save + "_Studio", "smoke.txt"), save));
        Check("ust klasordeki dosya icinde degil", !PlayerBuildSmokeRules.IsInside(Path.Combine(Path.GetDirectoryName(save), "smoke.txt"), save));
        Check("bos yol icinde sayilmaz", !PlayerBuildSmokeRules.IsInside("", save) && !PlayerBuildSmokeRules.IsInside("smoke.txt", null));
    }
}
