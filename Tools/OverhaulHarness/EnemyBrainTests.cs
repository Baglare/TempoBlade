using System;
using System.Collections.Generic;

// Dusman karar cekirdegi kontrolleri (Enemy/Brain). Program.Main'den EnemyBrainGroups() ile cagrilir.
public static partial class Program
{
    public static void EnemyBrainGroups()
    {
        Group("E1 UtilityBrain", BrainChoice);
        Group("E2 EnemyStateMachine", BrainMachine);
        Group("E3 ThreatBudget", BrainBudget);
        Group("E4 GuardMeter", BrainGuard);
        Group("E5 EncounterObserver", BrainObserver);
        EnemyBrainF3Groups();
    }

    private static AttackDefinition Move(string id, float min, float max, AttackTag tags = AttackTag.None,
        ThreatWeight w = ThreatWeight.Light, float weight = 1f, EnemyIntelligence minInt = EnemyIntelligence.Instinct)
    {
        return new AttackDefinition
        {
            id = id, minRange = min, maxRange = max, tags = tags, weight = w, baseWeight = weight,
            threatCost = (tags & AttackTag.NonAttack) != 0 ? 0 : AttackDefinition.DefaultCost(w), minIntelligence = minInt,
            windup = 0.5f, active = 0.14f, recovery = 0.6f, cooldown = 2f, parryable = w == ThreatWeight.Light
        };
    }

    private static BrainContext Ctx(float distance, EnemyIntelligence i = EnemyIntelligence.Trained, int budget = 3)
    {
        return new BrainContext
        {
            distance = distance, lineOfSight = true, selfHealth01 = 1f, selfGuard01 = 1f, intelligence = i,
            budgetAvailable = budget, observer = new EncounterObserver()
        };
    }

    private static Dictionary<string, int> Histogram(List<AttackDefinition> moves, BrainContext c, int n = 400)
    {
        Dictionary<string, int> h = new Dictionary<string, int>();
        for (int i = 0; i < n; i++)
        {
            AttackDefinition m = UtilityBrain.Choose(moves, c, null, (i + 0.5f) / n);
            string k = m == null ? "-" : m.id;
            int v; h.TryGetValue(k, out v); h[k] = v + 1;
        }
        return h;
    }

    private static int Count(Dictionary<string, int> h, string k) { int v; h.TryGetValue(k, out v); return v; }

    // ───────────────────────── E1 ─────────────────────────
    private static void BrainChoice()
    {
        List<AttackDefinition> moves = new List<AttackDefinition>
        {
            Move("slash", 0f, 2.2f),
            Move("overhead", 0f, 2.4f, AttackTag.None, ThreatWeight.Heavy, 0.7f),
            Move("delayed", 0f, 2.2f, AttackTag.AntiParry, ThreatWeight.Light, 0.6f, EnemyIntelligence.Veteran),
            Move("lunge", 2.5f, 6f, AttackTag.AntiRetreat | AttackTag.AntiDash, ThreatWeight.Light, 0.8f),
            Move("guard", 0f, 3f, AttackTag.NonAttack | AttackTag.AntiAggression, ThreatWeight.Light, 0.5f, EnemyIntelligence.Trained),
        };

        // Gecersiz hamleler elenir.
        BrainContext far = Ctx(4f);
        Check("menzil disi hamle secilmez", Count(Histogram(moves, far), "slash") == 0);
        Check("uzakta atilma secilir", Count(Histogram(moves, far), "lunge") > 0);
        BrainContext near = Ctx(1.5f);
        Check("zeka yetmezse hamle yok", Count(Histogram(moves, near), "delayed") == 0);
        BrainContext noBudget = Ctx(1.5f, EnemyIntelligence.Trained, 0);
        Dictionary<string, int> hb = Histogram(moves, noBudget);
        Check("butce yoksa saldiri yok, gard var", Count(hb, "slash") == 0 && Count(hb, "overhead") == 0 && Count(hb, "guard") > 0);
        BrainContext budgetOne = Ctx(1.5f, EnemyIntelligence.Trained, 1);
        Check("butce 1 iken agir saldiri yok", Count(Histogram(moves, budgetOne), "overhead") == 0);
        BrainContext blind = Ctx(1.5f); blind.lineOfSight = false;
        Check("gorus yokken saldiri yok", Count(Histogram(moves, blind), "slash") == 0);
        Check("bekleme suresindeki hamle secilmez", UtilityBrain.Choose(new List<AttackDefinition> { moves[0] }, near, id => false, 0.5f) == null);
        Check("hic uygun hamle yoksa null", UtilityBrain.Choose(new List<AttackDefinition> { moves[0] }, far, null, 0.5f) == null);

        // Kontrollu cesitlilik: tek hamleye kilitlenmez, ama en zayif hamleler de elenir.
        Dictionary<string, int> h = Histogram(moves, near);
        Check("birden cok hamle secilir", h.Count >= 2, "cesit=" + h.Count);
        Check("ayni girdi ayni sonuc", UtilityBrain.Choose(moves, near, null, 0.37f) == UtilityBrain.Choose(moves, near, null, 0.37f));

        // Tekrar cezasi.
        BrainContext rep = Ctx(1.5f); rep.lastMoveId = "slash"; rep.sameMoveStreak = 1;
        Check("son hamle daha az secilir", Count(Histogram(moves, rep), "slash") < Count(h, "slash"));
        rep.sameMoveStreak = 2;
        Check("ucuncu tekrar neredeyse hic", Count(Histogram(moves, rep), "slash") < Count(h, "slash") / 3 + 1);

        // Uyum: surekli Parry yapan oyuncuya gecikmeli vurus artar; icgudusel dusman uyum gostermez.
        BrainContext vet = Ctx(1.5f, EnemyIntelligence.Veteran);
        int before = Count(Histogram(moves, vet), "delayed");
        for (int i = 0; i < 8; i++) vet.observer.OnThreatResponse(ThreatOutcome.Parried);
        int after = Count(Histogram(moves, vet), "delayed");
        Check("surekli Parry -> gecikmeli vurus artar", after > before, before + " -> " + after);
        Check("tepki kesin karsilik degil: diger hamleler de kalir", Count(Histogram(moves, vet), "slash") > 0);
        NearEq("icgudusel dusman uyum gostermez", 0f, UtilityBrain.AdaptStrength(EnemyIntelligence.Instinct));

        // Surekli saldiran oyuncuya gard artar.
        BrainContext trained = Ctx(1.5f, EnemyIntelligence.Trained);
        int g0 = Count(Histogram(moves, trained), "guard");
        for (int i = 0; i < 8; i++) trained.observer.OnPlayerAttack("slash1", true);
        Check("surekli saldiri -> gard artar", Count(Histogram(moves, trained), "guard") >= g0);

        // Zincir devami: yalniz bekleyen devam hamlesi secilebilir.
        AttackDefinition follow = Move("cleave", 0f, 2.4f, AttackTag.FollowUp, ThreatWeight.Heavy);
        List<AttackDefinition> chain = new List<AttackDefinition> { moves[0], follow };
        Check("devam hamlesi tek basina secilmez", Count(Histogram(chain, near), "cleave") == 0);
        BrainContext pending = Ctx(1.5f); pending.pendingFollowUpId = "cleave";
        Check("bekleyen devam hamlesi one cikar", Count(Histogram(chain, pending), "cleave") > 200);
    }

    // ───────────────────────── E2 ─────────────────────────
    private static void BrainMachine()
    {
        EnemyStateMachine m = new EnemyStateMachine();
        AttackDefinition slash = Move("slash", 0f, 2.2f);
        slash.commitAt01 = 0.4f; slash.trackSeconds = 0.15f; slash.followUpId = "cleave";
        BrainTransition tr;

        Check("gozlemde karar verilebilir", m.CanDecide);
        Check("hamle baslar", m.Begin(slash, 0.5f, 10f));
        Eq("hazirlik", EnemyBrainState.Prepare, m.State);
        NearEq("darbe ani", 10.5f, m.HitTime);
        Check("hazirlikta ikinci hamle baslamaz", !m.Begin(slash, 0.5f, 10.1f));
        Check("basta hedef izlenir", m.CanTrack(10.1f));
        Check("izleme suresi bitince yon kilitli", !m.CanTrack(10.16f));
        Check("taahhutten once iptal edilebilir", !m.IsCommitted(10.15f));
        Check("taahhut noktasi", m.IsCommitted(10.21f));
        Check("taahhutten sonra iptal yok", !m.TryCancelBeforeCommit(10.25f, out tr));

        List<string> seq = new List<string>();
        int guard = 0;
        while (guard++ < 10 && m.Tick(12f, out tr)) seq.Add(tr.to.ToString());
        Eq("evre sirasi", "Commit,Recover,Observe", string.Join(",", seq));
        Check("bekleme suresi yazildi", !m.OffCooldown("slash", 10.5f + 0.14f + 0.6f + 1f) && m.OffCooldown("slash", 10.5f + 0.14f + 0.6f + 2.01f));
        Eq("zincir devami bekliyor", "cleave", m.PendingFollowUpId);
        Eq("tekrar sayaci", 1, m.SameMoveStreak);

        // Sahte hamle: taahhutten once iptal, devam hamlesine doner.
        AttackDefinition feint = Move("feint", 0f, 2.2f, AttackTag.Feint);
        feint.followUpId = "stab";
        m.Begin(feint, 0.5f, 20f);
        Check("sahte hamle iptal edilir", m.TryCancelBeforeCommit(20.1f, out tr) && tr.interrupted);
        Eq("sahte hamle devamini birakir", "stab", m.PendingFollowUpId);
        Eq("iptal sonrasi gozlem", EnemyBrainState.Observe, m.State);

        // Kesinti: hazirlikta sendeleme hamleyi keser.
        m = new EnemyStateMachine();
        m.Begin(slash, 0.5f, 0f);
        Check("sendeleme hazirligi keser", m.Interrupt(false, 0.4f, 0.1f, false, out tr) && tr.interrupted && tr.move == slash);
        Eq("sendeleme durumu", EnemyBrainState.Staggered, m.State);
        Check("kesilen hamle beklemeye girer", !m.OffCooldown("slash", 0.5f));
        Check("daha kisa sendeleme uzatmaz", !m.Interrupt(false, 0.1f, 0.2f, false, out tr));
        Check("kirilma sendelemeyi gecer", m.Interrupt(true, 1.2f, 0.2f, false, out tr));
        Check("kirilmisken kisa sendeleme kisaltamaz", !m.Interrupt(false, 2f, 0.3f, false, out tr));
        guard = 0; seq.Clear();
        while (guard++ < 10 && m.Tick(5f, out tr)) seq.Add(tr.to.ToString());
        Eq("kirilma bitince gozlem", "Observe", string.Join(",", seq));

        // Super zirh: taahhut edilmis hamle kisa sendelemeyle kesilmez, kirilmayla kesilir.
        m = new EnemyStateMachine();
        m.Begin(slash, 0.5f, 0f);
        Check("super zirh taahhutten once korumaz", m.Interrupt(false, 0.2f, 0.05f, true, out tr));
        m = new EnemyStateMachine();
        m.Begin(slash, 0.5f, 0f);
        Check("super zirh taahhutten sonra korur", !m.Interrupt(false, 0.2f, 0.3f, true, out tr));
        Check("super zirh kirilmayi durdurmaz", m.Interrupt(true, 1f, 0.3f, true, out tr));

        m.Kill(1f);
        Check("olu dusman ilerlemez", !m.Tick(99f, out tr) && !m.Interrupt(true, 1f, 2f, false, out tr));
    }

    // ───────────────────────── E3 ─────────────────────────
    private static void BrainBudget()
    {
        ThreatBudget b = new ThreatBudget { Capacity = 3, MaxAttackers = 2, HeavyGapSeconds = 0.6f };
        Check("hafif saldiri butce alir", b.TryReserve(1, 1, 1f, 0f));
        Check("agir saldiri kalan butceye sigar", b.TryReserve(2, 2, 1f, 0f));
        Eq("butce doldu", 0, b.Available(0f));
        Check("ucuncu saldirgan reddedilir", !b.TryReserve(3, 1, 1f, 0.1f));
        Check("maliyetsiz hamle her zaman kabul", b.TryReserve(3, 0, 1f, 0.1f));
        Eq("maliyetsiz hamle kira yazmaz", 2, b.Attackers(0.1f));

        b.Release(1);
        Eq("birakilan butce geri gelir", 1, b.Available(0.2f));
        Check("yer acilinca yeni saldirgan girer", b.TryReserve(3, 1, 1f, 0.2f));

        // Suresi dolan kira kendiliginden duser.
        Eq("sure dolunca butce bosalir", 3, b.Available(5f));

        // Ust uste agir saldiri yagmuru yok.
        b.Clear();
        b.MaxAttackers = 3; b.Capacity = 6;
        Check("ilk agir kabul", b.TryReserve(1, 2, 2f, 10f));
        Check("hemen ardindan ikinci agir reddedilir", !b.TryReserve(2, 2, 2f, 10.2f));
        Check("bosluk gecince kabul", b.TryReserve(2, 2, 2f, 10.7f));

        // Boss butceye takilmaz ama butceyi tuketir (destekciler geri durur).
        b.Clear(); b.Capacity = 3; b.MaxAttackers = 2;
        Check("boss her zaman kabul", b.TryReserve(9, 3, 2f, 0f, true));
        Check("boss saldirirken destekci bekler", !b.TryReserve(1, 1, 1f, 0.1f));

        // Ayni dusman ikinci kez isterse eski kirasi yenilenir, cift sayilmaz.
        b.Clear();
        b.TryReserve(1, 1, 1f, 0f); b.TryReserve(1, 1, 1f, 0.2f);
        Eq("ayni dusman cift sayilmaz", 1, b.Used(0.3f));

        // Kalabalik oda benzetimi: 8 dusman surekli saldirmak ister; hicbir anda kapasite asilmaz, herkes sira bulur.
        b.Clear(); b.Capacity = 3; b.MaxAttackers = 2;
        int[] attacks = new int[8];
        int maxUsed = 0;
        for (int step = 0; step < 600; step++)
        {
            float now = step * 0.05f;
            for (int k = 0; k < 8; k++)
            {
                int e = (k + step) % 8;
                if (b.Holds(e)) continue;
                if (b.TryReserve(e, 1, 1.2f, now)) attacks[e]++;
            }
            maxUsed = Math.Max(maxUsed, b.Used(now));
        }
        Check("kapasite hic asilmaz", maxUsed <= 3, "enCok=" + maxUsed);
        int min = int.MaxValue; for (int i = 0; i < 8; i++) min = Math.Min(min, attacks[i]);
        Check("hicbir dusman ac kalmaz", min >= 3, "enAz=" + min);
    }

    // ───────────────────────── E4 ─────────────────────────
    private static void BrainGuard()
    {
        GuardMeter g = new GuardMeter(100f) { RegenDelay = 1.5f, RegenPerSecond = 20f, BrokenSeconds = 1.3f };
        g.Tick(0f);
        Check("ilk darbe kirmaz", !g.Absorb(40f, 0f));
        NearEq("gard duser", 60f, g.Value);
        g.Tick(1f);
        NearEq("gecikme dolmadan yenilenmez", 60f, g.Value);
        g.Tick(1.5f); g.Tick(2.5f);
        NearEq("gecikmeden sonra yenilenir", 80f, g.Value, 0.5f);
        Check("yeterli darbe kirar", g.Absorb(200f, 3f) && g.Broken);
        Check("kirikken emmez", !g.Absorb(10f, 3.2f));
        g.Tick(4f);
        Check("kirilma suresi bitmeden acik", g.Broken);
        g.Tick(4.4f);
        Check("sure bitince gard geri gelir", !g.Broken && g.Value >= 99f);
        Eq("kirilma sayaci", 1, g.BreakCount);

        // Yenilenme carpani (Tahakkum).
        g.Absorb(50f, 5f);
        g.RegenMultiplier = 0f;
        g.Tick(6.5f); g.Tick(10f);
        NearEq("carpan 0 iken yenilenmez", 50f, g.Value);

        Check("zorla kirma", g.Break(10f) && g.Broken);
        GuardMeter none = new GuardMeter(0f);
        Check("gardi olmayan dusman", !none.HasGuard && !none.Absorb(10f, 0f) && !none.Break(0f));
    }

    // ───────────────────────── E5 ─────────────────────────
    private static void BrainObserver()
    {
        EncounterObserver o = new EncounterObserver();
        for (int i = 0; i < 10; i++) o.OnThreatResponse(ThreatOutcome.PerfectParried);
        Check("Parry orani yukselir", o.ParryRate > 0.9f && o.DashRate < 0.05f);
        for (int i = 0; i < 10; i++) o.OnThreatResponse(ThreatOutcome.Dodged);
        Check("aliskanlik degisince oran kayar", o.DashRate > 0.9f && o.ParryRate < 0.1f);
        for (int i = 0; i < 6; i++) o.OnPlayerAttack("slash1", true);
        Check("ayni saldiri tekrari", o.RepeatRate > 0.7f && o.AttackRate > 0.8f);
        for (int i = 0; i < 12; i++) o.OnSpacingSample(true);
        Check("uzaklasma orani", o.RetreatRate > 0.9f);
        o.Reset();
        Check("yeni karsilasmada sifir", o.Samples == 0 && o.ParryRate == 0f);
    }
}
