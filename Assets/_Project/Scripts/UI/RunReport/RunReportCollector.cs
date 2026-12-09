using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Savasin Yankilari icin Unity tarafi veri toplayici: oyun durumundan RunReportInput uretir (saf metin RunReportBuilder'da).
/// Eksik olan her kaynak sessizce atlanir; temel veri (skill tree yoneticisi) yoksa null doner ve eski metin kalir.
/// </summary>
public static class RunReportCollector
{
    public static RunReportDoc Collect(RunEndInfo info, List<string> lootLines)
    {
        RunReportInput input = CollectInput(info, lootLines);
        return input != null ? RunReportBuilder.Build(input) : null;
    }

    /// <summary>
    /// K34 D: XP bolumunu ekran acilirken yeniler. Kosuyu bitiren son dusmanin oldurme odulu (silahin Kill olgusu da, kare
    /// sonunda gelen dolayli oldurme de) bitis cagrisindan SONRA deftere girer; rapor bitiste kuruldugu icin o XP kayda
    /// girer ama ekranda gorunmezdi. Altin, sonuc ve savas tarzi bitisteki goruntudur, degismez.
    /// </summary>
    public static void RefreshXp(RunReportInput input)
    {
        SkillTreeManager stm = SkillTreeManager.Instance;
        if (input == null || stm == null) return;
        input.report = stm.BuildRunReport();
        input.progress = Progress(stm);
    }

    private static Dictionary<string, TreeProgressInput> Progress(SkillTreeManager stm)
    {
        var progress = new Dictionary<string, TreeProgressInput>();
        for (int i = 0; i < SkillTreeIds.AllTrees.Length; i++)
        {
            string id = SkillTreeIds.AllTrees[i];
            progress[id] = new TreeProgressInput { level = stm.GetLevel(id), xp = stm.GetXp(id) };
        }
        return progress;
    }

    public static RunReportInput CollectInput(RunEndInfo info, List<string> lootLines)
    {
        SkillTreeManager stm = SkillTreeManager.Instance;
        if (stm == null) return null;

        RunReportInput input = new RunReportInput();
        input.report = stm.BuildRunReport();
        input.outcome = info.abandoned ? RunOutcome.Abandoned : info.completed ? RunOutcome.Victory : RunOutcome.Death;
        input.roomsCleared = info.roomsCleared;
        input.gold = EconomyManager.Instance != null ? EconomyManager.Instance.runGold : 0;
        input.lootLines = lootLines;

        TempoBladeForm form = HeroFormState.Current;
        input.formTreeId = form == TempoBladeForm.Human ? SkillTreeIds.Human : form == TempoBladeForm.Demon ? SkillTreeIds.Demon : null;

        input.progress = Progress(stm);

        try
        {
            PlayerStyleAnalyzer analyzer = PlayerStyleAnalyzer.Instance;
            if (analyzer != null && analyzer.RunProfile != null)
            {
                PlayerStyleProfile run = analyzer.RunProfile;
                // Yalniz bu run'in profili: kalici profille karistirilmaz (ayni profil iki kez verilir).
                PlayerStyleReport r = PlayerStyleReport.Build(run, run, null);
                input.hasStyle = true;
                input.style = new StyleInput
                {
                    samples = run.threatsSeen,
                    parrier = r.parrier, dancer = r.dancer, berserker = r.berserker,
                    spacer = r.spacer, clasher = r.clasher, opportunist = r.opportunist,
                };
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[SavasinYankilari] Savas tarzi okunamadi: " + e.Message);
        }

        return input;
    }
}
