using System;
using System.Collections.Generic;

// Ikinci dis inceleme (Codex, bc2a7eb) bulgularinin saf koddaki duzeltmeleri. Numaralar inceleme maddeleridir.
public static partial class Program
{
    private static void ReviewFix2Groups()
    {
        Group("Q3 kademe olgusu nedene bagli", Q3TierCause);
        Group("Q6 tehdit butcesi: sira basi kilitlemez, aclik yok", Q6BudgetHeadOfLine);
        Group("Q8 takip donus siniri (ilk kare dahil)", Q8TrackLimit);
        Group("Q9 uyari suresi yalniz hamle verisinden", Q9WindupFromData);
        Group("Q10 yogunluk: zorunlu elit dalgasi ve tam altin", Q10DensityGold);
        Group("Q11 savunma sonucunun kirilmasi butceyi yenilemez", Q11DefenseOutcome);
        Group("QB egitim kuklasi tehdit kalitesi tasimaz", QbTrainingDummy);
        Group("QP parry tepkisi kurallari", QpParryRules);
    }

    private static void Q3TierCause()
    {
        Eq("dogal dusus kademe kaybi olgu uretmez", CombatFactKind.None, TierFacts.KindFor(2, 1, TempoChangeCause.Decay));
        Eq("dogal dusus cokusu olgu uretmez", CombatFactKind.None, TierFacts.KindFor(3, 0, TempoChangeCause.Decay));
        Eq("bilincli harcama olgu uretmez", CombatFactKind.None, TierFacts.KindFor(3, 0, TempoChangeCause.Spend));
        Eq("dusman etkisi/iska cezasi olgu uretmez", CombatFactKind.None, TierFacts.KindFor(2, 1, TempoChangeCause.Penalty));
        Eq("nedeni belirtilmemis eski yol cezasiz", CombatFactKind.None, TierFacts.KindFor(2, 1, TempoChangeCause.Other));
        Eq("hasar kademe kaybi TierDown", CombatFactKind.TierDown, TierFacts.KindFor(2, 1, TempoChangeCause.Damage));
        Eq("hasar cokusu yalniz TierCrash", CombatFactKind.TierCrash, TierFacts.KindFor(3, 1, TempoChangeCause.Damage));
        Eq("kazanc yukselisi TierUp", CombatFactKind.TierUp, TierFacts.KindFor(1, 2, TempoChangeCause.Gain));
        Eq("takas iadesi yukselis odulu uretmez", CombatFactKind.None, TierFacts.KindFor(1, 2, TempoChangeCause.Restore));
        Eq("gelistirici ayari yukselis odulu uretmez", CombatFactKind.None, TierFacts.KindFor(0, 3, TempoChangeCause.Debug));
        Eq("degisim yok", CombatFactKind.None, TierFacts.KindFor(2, 2, TempoChangeCause.Damage));

        // Defter: dogal dususten olgu gelmez, dolayisiyla ceza da yok; hasar kaybi cezalandirilir.
        bool anyDecayFact = false;
        foreach (TempoChangeCause c in new[] { TempoChangeCause.Decay, TempoChangeCause.Spend, TempoChangeCause.Penalty, TempoChangeCause.Other })
            for (int a = 1; a <= 3; a++)
                for (int b = 0; b < a; b++)
                    if (TierFacts.KindFor(a, b, c) != CombatFactKind.None) anyDecayFact = true;
        Check("hasar disi hicbir dusus ceza olgusu yayimlamaz", !anyDecayFact);
    }

    private static void Q6BudgetHeadOfLine()
    {
        // Inceleme ornegi: kapasite 3, saldirgan 2, muaf 1 maliyetli kira. Ilk bekleyen 3 maliyetli, arkasindaki 1 maliyetli.
        ThreatBudget b = new ThreatBudget { Capacity = 3, MaxAttackers = 2, HeavyGapSeconds = 0f, StarvationSeconds = 2.5f };
        Check("muaf kira (boss) kabul", b.TryReserve(99, 1, 10f, 0f, true));
        Check("pahali hamle sigmaz, siraya girer", !b.TryReserve(1, 3, 1f, 0.1f));
        Check("sigan ucuz hamle siranin basina takilmaz", b.TryReserve(2, 1, 0.5f, 0.2f));
        Check("pahali hamle hala sigmaz", !b.TryReserve(1, 3, 1f, 0.3f));
        Eq("kapasite asilmadi", 2, b.Used(0.3f));

        // Sorgu da ayni kurali gorur.
        b.Release(2);
        Check("sorgu: sigan ucuz istek pahali bekleyenin arkasinda kalmaz", b.CanReserve(3, 1, 0.4f));

        // Aclik: pahali bekleyen yas sinirini asinca payi ayrilir; sonradan gelenler o payi kullanamaz.
        ThreatBudget c = new ThreatBudget { Capacity = 3, MaxAttackers = 2, HeavyGapSeconds = 0f, StarvationSeconds = 2.5f };
        c.TryReserve(50, 1, 3.5f, 0f);              // uzun suren kira (3.5 sn'ye kadar)
        Check("pahali bekleyen siraya girer", !c.TryReserve(1, 3, 1f, 0.1f));
        bool cheapBeforeAge = false;
        for (float t = 0.2f; t < 2.5f; t += 0.2f)
        {
            c.TryReserve(1, 3, 1f, t);              // pahali hamle istegini yeniler
            if (c.TryReserve(7, 1, 0.1f, t)) cheapBeforeAge = true;
        }
        Check("yas siniri dolmadan ucuz hamleler sira alir", cheapBeforeAge);
        // Yas siniri doldu: ucuz hamle pahali bekleyenin payini kullanamaz.
        c.TryReserve(1, 3, 1f, 2.7f);
        Check("yas sinirindan sonra ucuz hamle ayrilmis payi alamaz", !c.TryReserve(8, 1, 0.5f, 2.75f));
        // Uzun kira bitince pahali hamle sigar ve alir.
        bool expensiveGranted = false;
        for (float t = 2.8f; t < 5f && !expensiveGranted; t += 0.1f)
            expensiveGranted = c.TryReserve(1, 3, 1f, t);
        Check("pahali hamle sonunda kapasite bulur (kalici aclik yok)", expensiveGranted);

        // Kalabalik benzetimi: 1 pahali + 6 ucuz surekli ister; hic kimse ac kalmaz, kapasite asilmaz.
        ThreatBudget d = new ThreatBudget { Capacity = 3, MaxAttackers = 2, HeavyGapSeconds = 0f, StarvationSeconds = 2.5f };
        int[] got = new int[7];
        int maxUsed = 0;
        for (int step = 0; step < 800; step++)
        {
            float now = step * 0.05f;
            for (int k = 0; k < 7; k++)
            {
                int e = (k + step) % 7;
                if (d.Holds(e)) continue;
                int cost = e == 0 ? 3 : 1;
                if (d.TryReserve(e, cost, 1.2f, now)) got[e]++;
            }
            maxUsed = Math.Max(maxUsed, d.Used(now));
        }
        Check("kalabalikta kapasite hic asilmaz", maxUsed <= 3, "enCok=" + maxUsed);
        Check("pahali hamle de sira bulur", got[0] >= 2, "pahali=" + got[0]);
        int min = int.MaxValue; for (int i = 1; i < 7; i++) min = Math.Min(min, got[i]);
        Check("ucuz hamleler ac kalmaz", min >= 3, "enAz=" + min);

        // V3 P7: kapasiteyi asan karmasiklik kapasiteyle kirpilir: bos butcede tek basina sigar (sifir saldirgan ve kalici
        // aclik yok), sonra digerleri sira alir.
        ThreatBudget e2 = new ThreatBudget { Capacity = 3, MaxAttackers = 2, HeavyGapSeconds = 0f, StarvationSeconds = 0.5f };
        Check("V3 kapasiteden pahali hamle bos butcede sigar", e2.TryReserve(1, 5, 1f, 0f) && e2.Used(0f) == 3);
        Check("V3 kirpilmis kira surerken baskasi sigmaz", !e2.TryReserve(2, 1, 0.5f, 0.5f));
        Check("V3 kira bitince digerleri sira alir", e2.TryReserve(2, 1, 0.5f, 1.1f));
    }

    private static void Q8TrackLimit()
    {
        NearEq("ilk kare: 999 derece yerine derece/sn x dt", 220f * 0.016f, AttackDefinition.TrackStepDegrees(0f, 170f, 220f, 0.016f, true), 1e-3f);
        NearEq("arkaya gecis anlik donmez (ters yon)", -220f * 0.016f, AttackDefinition.TrackStepDegrees(0f, -170f, 220f, 0.016f, true), 1e-3f);
        NearEq("yakin hedefte tam varis", 2f, AttackDefinition.TrackStepDegrees(0f, 2f, 220f, 0.016f, true), 1e-4f);
        NearEq("180 sinirinda kisa yoldan", 175f + 220f * 0.016f, AttackDefinition.TrackStepDegrees(175f, -175f, 220f, 0.016f, true), 1e-3f);
        NearEq("izleme penceresi disinda nisan degismez", 30f, AttackDefinition.TrackStepDegrees(30f, 150f, 220f, 0.1f, false), 1e-4f);
        // 0.25 sn izleme penceresinde en cok derece/sn x pencere doner (oyuncu arkaya gecse de).
        float a = 0f;
        for (int i = 0; i < 15; i++) a = AttackDefinition.TrackStepDegrees(a, 179f, 220f, 1f / 60f, true);
        Check("pencere boyunca toplam donus siniri", a <= 220f * 0.25f + 0.01f, "donus=" + a);
    }

    private static void Q9WindupFromData()
    {
        AttackDefinition m = new AttackDefinition { id = "slash", windup = 0.62f, weight = ThreatWeight.Light, parryable = true };
        NearEq("uyari hamle verisi", 0.62f, AttackDefinition.FairWindupSeconds(m, 0.35f, 0.5f));
        AttackDefinition fast = new AttackDefinition { id = "jab", windup = 0.2f, weight = ThreatWeight.Light, parryable = true };
        NearEq("adil taban", 0.35f, AttackDefinition.FairWindupSeconds(fast, 0.35f, 0.5f));
        AttackDefinition heavy = new AttackDefinition { id = "smash", windup = 0.3f, weight = ThreatWeight.Heavy };
        NearEq("agir adil taban", 0.5f, AttackDefinition.FairWindupSeconds(heavy, 0.35f, 0.5f));
        AttackDefinition step = new AttackDefinition { id = "step", windup = 0.1f, tags = AttackTag.NonAttack, threatCost = 0 };
        NearEq("saldiri olmayan hamle tabansiz", 0.1f, AttackDefinition.FairWindupSeconds(step, 0.35f, 0.5f));
        // Hiz tamponu (Rally) parametre degildir: ayni veri her zaman ayni uyari.
        Check("uyari tamponla degismez (imza hiz carpani almaz)",
            Math.Abs(AttackDefinition.FairWindupSeconds(m, 0.35f, 0.5f) - m.windup) < 1e-6f);
    }

    private static void Q10DensityGold()
    {
        // Zorunlu elit dalgasi (2. dalga) dalga seciminden once korunur.
        List<int> waves = EncounterDensity.SelectWaves(5, 2, new List<bool> { false, true, false, false, false });
        Check("zorunlu elitin dalgasi elenmez", waves.Contains(1));
        Check("son dalga da kalir", waves.Contains(4));

        // Inceleme ornegi: bes 1 altinlik dalgadan uc tanesi kalir; toplam 5 (eskiden 6).
        List<int> kept = new List<int> { 0, 2, 4 };
        List<int> wg = new List<int> { 1, 1, 1, 1, 1 };
        int[] t = EncounterDensity.WaveGoldTargets(kept, wg, null, 5);
        int sum = 0; foreach (int x in t) sum += x;
        Eq("oda altini tam korunur", 5, sum);

        // Dogurmayan dalga pay almaz.
        List<bool> spawnable = new List<bool> { true, true, false, true, true };
        int[] t2 = EncounterDensity.WaveGoldTargets(kept, new List<int> { 10, 0, 40, 0, 10 }, spawnable, 60);
        Eq("dogurmayan dalganin payi 0", 0, t2[1]);
        Eq("toplam yine tam", 60, t2[0] + t2[1] + t2[2]);

        // Calisma ani: kimseyi dogurmayan dalganin payi devreder, kaybolmaz.
        int carry = 0;
        int g0 = EncounterDensity.ResolveWaveGold(20, ref carry, 0);
        Eq("bos dalga altin dagitmaz", 0, g0);
        Eq("pay devreye gecer", 20, carry);
        int g1 = EncounterDensity.ResolveWaveGold(15, ref carry, 3);
        Eq("sonraki doguran dalga devri de alir", 35, g1);
        Eq("devir sifirlanir", 0, carry);
        int[] per = EncounterDensity.DistributeGold(new List<int> { 1, 1, 1 }, g1);
        Eq("dusmanlara dagitim tam", 35, per[0] + per[1] + per[2]);
    }

    private static void Q11DefenseOutcome()
    {
        CombatFact hit = new CombatFact { kind = CombatFactKind.GuardBroken, depth = 0 };
        Check("normal gard kirma ilerlemedir", CombatFact.CountsAsBudgetProgress(hit));
        CombatFact riposte = new CombatFact { kind = CombatFactKind.GuardBroken, depth = 0, defenseOutcome = true };
        Check("Riposte/savunma Dash'i kirmasi ilerleme degildir", !CombatFact.CountsAsBudgetProgress(riposte));
        Check("savunma sonucu kirilma yine birincildir (XP)", riposte.IsPrimary);
        CombatFact bal = new CombatFact { kind = CombatFactKind.BalanceBroken, depth = 0, defenseOutcome = true };
        Check("savunma sonucu denge kirmasi ilerleme degildir", !CombatFact.CountsAsBudgetProgress(bal));
        CombatFact child = new CombatFact { kind = CombatFactKind.HitLanded, depth = 1 };
        Check("ikincil olgu ilerleme degildir", !CombatFact.CountsAsBudgetProgress(child));
        CombatFact parry = new CombatFact { kind = CombatFactKind.Parry, depth = 0 };
        Check("savunma basarisi ilerleme degildir", !CombatFact.CountsAsBudgetProgress(parry));

        // Dongu: savunma -> kirilma -> yenileme olmaz; butce yalniz gercek isabetle yenilenir.
        TempoEconomyRules rules = new TempoEconomyRules();
        DefenseBudget b = new DefenseBudget(rules);
        for (int i = 0; i < 40 && b.Remaining > 0.01f; i++) b.GrantDefense(100f);
        float drained = b.Remaining;
        if (CombatFact.CountsAsBudgetProgress(riposte)) b.NotifyProgress(b.BreakProgress(1, true));
        NearEq("savunma sonucu kirilma butceyi doldurmaz", drained, b.Remaining);
    }

    private static void QbTrainingDummy()
    {
        Check("hasarsiz veri kukla", ThreatClassification.IsTrainingDummy(true, 0f, "Dummy Enemy", "Enemy_Dummy", false));
        Check("adinda dummy olan veri kukla", ThreatClassification.IsTrainingDummy(true, 5f, "", "Enemy_Dummy", false));
        Check("normal dusman kukla degil", !ThreatClassification.IsTrainingDummy(true, 10f, "Goblin", "Enemy_Melee", false));
        Check("boss hic kukla degil", !ThreatClassification.IsTrainingDummy(true, 0f, "Dummy", "Boss_Dummy", true));
        Check("verisiz dusman kukla sayilmaz", !ThreatClassification.IsTrainingDummy(false, 0f, null, null, false));
    }

    private static void QpParryRules()
    {
        Check("tepki ilk cozumde", ParryReactionRules.ShouldDispatch(true, false, true));
        Check("ayni tehdidin ikinci cozumu tepki vermez", !ParryReactionRules.ShouldDispatch(false, false, true));
        Check("mermi saptirma yakin dovus tepkisi degil", !ParryReactionRules.ShouldDispatch(true, true, true));
        Check("dusman yoksa tepki yok", !ParryReactionRules.ShouldDispatch(true, false, false));
        Check("kusursuz parry gardli hedefte gard kirar", ParryReactionRules.BreaksGuard(true, true));
        Check("normal parry gard kirmaz", !ParryReactionRules.BreaksGuard(false, true));
        Check("gardsiz hedefte gard kirma yok", !ParryReactionRules.BreaksGuard(true, false));
    }
}
