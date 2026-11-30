using System;
using System.Collections.Generic;

// Combat V3 P4-P6 inceleme duzeltmeleri: gardin emdigi darbe odul degil, dusmanin karsiladigi saldiri iska degil, durus
// savunmasi yalniz gorundukten sonra taahhut edilen saldiriya, Berserker ofkesi Perfect Parry'de soner, Dash payinin acikligi
// rakip basina, gosterilen savunmadan guclu savunma yok, sendelemede de irkilme bagisikligi, atilma oncusunun bicagi
// kare takilmasinda kaybolmaz.
public static partial class Program
{
    static void CombatV3ReviewP456Groups()
    {
        Group("V3-R1 Gardin emdigi darbe odul degil", V3RGuardAbsorbedNoReward);
        Group("V3-R2 Dusmanin karsiladigi saldiri iska degil", V3RDefendedNotWhiff);
        Group("V3-R3 Durus savunmasi gorundukten sonra taahhut edilene", V3RStanceShownBeforeCommit);
        Group("V3-R4 Berserker ofkesi Perfect Parry'de soner", V3RRagePerfect);
        Group("V3-R5 Dash payinin acikligi rakip basina", V3RDashOpeningPerEnemy);
        Group("V3-R6 Gosterilen savunmadan guclu savunma yok", V3RShownCap);
        Group("V3-R7 Sendelemede irkilme bagisikligi", V3RStaggerImmunity);
        Group("V3-R8 Atilma oncusu bicagi kare takilmasinda", V3RLeadStrikeOnRecover);
    }

    private static void V3RGuardAbsorbedNoReward()
    {
        Check("gardin emdigi (%5 sizan) darbe odul olgusu tasimaz", !StrikeRewardRules.PaysHitReward(0.5f, true));
        Check("gercek hasarli acik isabet odul tasir", StrikeRewardRules.PaysHitReward(0.5f, false));
        Check("hasarsiz isabet odul tasimaz", !StrikeRewardRules.PaysHitReward(0f, false));
    }

    private static void V3RDefendedNotWhiff()
    {
        Check("bosa savurus iskadir", StrikeRewardRules.IsWhiff(true, false, false, false));
        Check("dusmanin Parry'ledigi saldiri iska degil (savunma geri bildirimi iptal edilmez)", !StrikeRewardRules.IsWhiff(true, false, false, true));
        Check("carpisan saldiri iska degil", !StrikeRewardRules.IsWhiff(true, false, true, false));
        Check("isabet iska degil", !StrikeRewardRules.IsWhiff(true, true, false, false));
        Check("savrulmamis saldiri iska degil", !StrikeRewardRules.IsWhiff(false, false, false, false));
    }

    private static void V3RStanceShownBeforeCommit()
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        float lead = e.stanceTellLeadSeconds;
        Check("durus gosterme payi verisi > tepki payi", lead >= e.minReactionSeconds && lead > 0f);
        AttackDefinition ps = Mv(EliteList(EnemyArchetype.Duelist), "parry_stance");
        // Durus 10.0'da gorundu (hazirlik basi); saldiri 9.9'da (durustan once) taahhut edildi: Parry yok.
        Eq("durustan ONCE taahhut edilen saldiri Parry'lenmez", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(ps, EnemyBrainState.Commit, true, false, false, false, false, true, 0f, e.duelistElite, 10f, 9.9f, lead));
        Eq("durus gorunurken tepki payi icinde taahhut edilen saldiri karsilanmaz", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(ps, EnemyBrainState.Commit, true, false, false, false, false, true, 0f, e.duelistElite, 10f, 10f + lead * 0.5f, lead));
        Eq("durusu gorup yine taahhut eden saldiri Parry'lenir", EnemyDefenseKind.Parry,
            EnemyStanceRules.Resolve(ps, EnemyBrainState.Commit, true, false, false, false, false, true, 0f, e.duelistElite, 10f, 10f + lead + 0.05f, lead));
        AttackDefinition guard = Mv(EnemyMoveLibrary.Melee(), "basic_guard");
        Eq("blok durusu da: once taahhut edilen saldiri bloklanmaz", EnemyDefenseKind.None,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Commit, true, false, false, false, true, true, 0f, e.melee, 5f, 4.95f, lead));
        Eq("blok durusu: sonra taahhut edilen saldiri bloklanir", EnemyDefenseKind.Block,
            EnemyStanceRules.Resolve(guard, EnemyBrainState.Commit, true, false, false, false, true, true, 0f, e.melee, 5f, 5.3f, lead));
        Check("hamle yoksa (gorunme ani yok) durus savunmasi yok", !EnemyStanceRules.ShownBeforeCommit(float.NegativeInfinity, 5f, lead));
        // Durus hazirligi oyuncunun taahhut sonrasi penceresinden kisa olsa da kural gorunme anina bagli: her durus icin.
        foreach (AttackDefinition s in new[] { ps, guard, Mv(EnemyMoveLibrary.Warden(), "shield_wall"), Mv(EliteList(EnemyArchetype.Melee), "disciplined_guard") })
            Check("durus " + (s != null ? s.id : "?") + ": hazirligindan once taahhut edilen saldiri karsilanmaz",
                s != null && EnemyStanceRules.Resolve(s, EnemyBrainState.Commit, true, false, false, false, true, true, 0f, e.melee, 3f, 3f - 0.01f, lead) == EnemyDefenseKind.None);

        // Durum makinesi hamlenin gorunme anini tutar.
        EnemyStateMachine sm = new EnemyStateMachine();
        Check("hamle yokken gorunme ani yok", float.IsNegativeInfinity(sm.MoveStart));
        sm.Begin(guard, guard.windup, 7f);
        NearEq("durusun gorunme ani hazirlik basi", 7f, sm.MoveStart);
        BrainTransition tr;
        sm.Tick(7f + guard.windup + 0.01f, out tr);
        Eq("etkin evrede", EnemyBrainState.Commit, sm.State);
        NearEq("etkin evrede gorunme ani degismez", 7f, sm.MoveStart);
    }

    private static void V3RRagePerfect()
    {
        RageRules r = new RageRules();
        MomentumRage g = new MomentumRage();
        g.Gain(r.threshold, 1f, r);
        Check("ofke etkin", g.Active(1f, 0f, r));
        // rage_cleave_1 chainSurvivesPerfect: Perfect Parry'de zincir surer (kesmez) ama ofke soner.
        Eq("zincir suren Perfect Parry ofkeyi sondurur", -1, g.OnParried(true, false, false, 1.1f, r));
        Check("Perfect sonrasi ofke yok (eskiden +1 kazaniyordu)", !g.Active(1.1f, 0f, r) && g.Value(1.1f, r) == 0f);
        Eq("normal Parry'ye dayanan zincir ofke biriktirir", 1, g.OnParried(false, false, false, 2f, r));
        NearEq("kazanc verisi", r.gainChainSurvived, g.Value(2f, r));
        Eq("kesen normal Parry notr", 0, g.OnParried(false, true, false, 2.1f, r));
        NearEq("notr: ofke degismez", r.gainChainSurvived, g.Value(2.1f, r));
        Eq("kirilma ofkeyi sondurur", -1, g.OnParried(false, false, true, 2.2f, r));
        Check("kirilma sonrasi ofke yok", g.Value(2.2f, r) == 0f);
        AttackDefinition rc = Mv(EliteList(EnemyArchetype.Berserker), "rage_cleave_1");
        Check("rage_cleave_1 Perfect'e dayanir (senaryo verisi)", rc != null && rc.chainSurvivesPerfect);
    }

    private static void V3RDashOpeningPerEnemy()
    {
        TempoEconomyRules tr = new TempoEconomyRules();
        CounterPower cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.LastMomentDodge, 0f, 7); // Assassin (7) Dash'le kacinildi
        CounterSpend sp = cp.ConsumeSpend();
        CounterEffect e = CounterComposition.Of(tr, sp);
        Check("Dash payi aciklik buldu", e.opening);
        Check("aciklik kacinilan rakibe karsi", CounterComposition.OpeningAgainst(e, sp, 7));
        Check("aciklik BASKA rakibe (durustaki Duelist 9) sizmaz", !CounterComposition.OpeningAgainst(e, sp, 9));
        Check("kimliksiz hedefe aciklik yok", !CounterComposition.OpeningAgainst(e, sp, 0));

        cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.Dodge, 0f, 3);
        cp.AddDefense(CombatFactKind.Dodge, 0.1f, 4);
        sp = cp.ConsumeSpend();
        e = CounterComposition.Of(tr, sp);
        Check("iki rakipten Dash: ikisine de aciklik", CounterComposition.OpeningAgainst(e, sp, 3) && CounterComposition.OpeningAgainst(e, sp, 4));

        cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.Dodge, 0f, 5);
        cp.ConsumeSpend();
        cp.AddExternal(0.3f, 1f);
        sp = cp.ConsumeSpend();
        Check("harcamadan sonra Dash kaynagi temizlenir", !sp.DashFrom(5));

        cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.Dodge, 0f, 6);
        cp.Tick(100f); // sondu
        cp.AddExternal(0.3f, 100f);
        Check("sonen havuzun Dash kaynagi tasinmaz", !cp.ConsumeSpend().DashFrom(6));

        cp = new CounterPower(tr);
        cp.AddDefense(CombatFactKind.Parry, 0f, 8);
        sp = cp.ConsumeSpend();
        Check("Dash payi yoksa kaynak listesi yok", sp.dashEnemyIds == null && !CounterComposition.OpeningAgainst(CounterComposition.Of(tr, sp), sp, 8));
    }

    private static void V3RShownCap()
    {
        Eq("Parry gosterildi, okuma Perfect'e cikti: Parry", EnemyDefenseKind.Parry,
            EnemyDefenseChoice.CapToShown(EnemyDefenseKind.PerfectParry, EnemyDefenseKind.Parry));
        Eq("Perfect gosterildi: Perfect", EnemyDefenseKind.PerfectParry,
            EnemyDefenseChoice.CapToShown(EnemyDefenseKind.PerfectParry, EnemyDefenseKind.PerfectParry));
        Eq("zayiflayan secim oldugu gibi", EnemyDefenseKind.Parry,
            EnemyDefenseChoice.CapToShown(EnemyDefenseKind.Parry, EnemyDefenseKind.PerfectParry));
        Eq("blok gosterildi: Parry'ye donusmez", EnemyDefenseKind.Block,
            EnemyDefenseChoice.CapToShown(EnemyDefenseKind.Parry, EnemyDefenseKind.Block));
        Eq("hic gosterilmeyen savunma yok", EnemyDefenseKind.None,
            EnemyDefenseChoice.CapToShown(EnemyDefenseKind.Parry, EnemyDefenseKind.None));
        Eq("hazir savunma olmayan tur dokunulmaz", EnemyDefenseKind.Slip,
            EnemyDefenseChoice.CapToShown(EnemyDefenseKind.Slip, EnemyDefenseKind.None));
        EnemyDefenseRules e = new EnemyDefenseRules();
        Eq("yeniden gosterilen Perfect tepki payi icinde gecmez", EnemyDefenseKind.Parry,
            EnemyDefenseChoice.EffectiveShown(EnemyDefenseKind.PerfectParry, 5f, EnemyDefenseKind.Parry, 5f + e.minReactionSeconds * 0.5f, e.minReactionSeconds));
        Eq("tepki payindan sonra yeniden gosterilen gecerli", EnemyDefenseKind.PerfectParry,
            EnemyDefenseChoice.EffectiveShown(EnemyDefenseKind.PerfectParry, 5f, EnemyDefenseKind.Parry, 5f + e.minReactionSeconds + 0.01f, e.minReactionSeconds));
    }

    private static void V3RStaggerImmunity()
    {
        const float imm = 0.9f;
        // Melee: ilk hafif vurus 5.0'da irkiltti (Staggered, lastFlinchAt 5.0).
        Check("ayni isabetin ikinci sersemletmesi (silah sendelemesi) gecer", EnemyFlinchRules.Allows(EnemyBrainState.Staggered, false, false, false, false, 5f, 5f, imm));
        Check("sendelemede 0.15 sn sonraki hafif vurus sendelemeyi uzatmaz", !EnemyFlinchRules.Allows(EnemyBrainState.Staggered, false, false, false, false, 5.15f, 5f, imm));
        Check("sendelemede bagisiklik dolunca hafif vurus yine irkiltir", EnemyFlinchRules.Allows(EnemyBrainState.Staggered, false, false, false, false, 5.95f, 5f, imm));
        Check("sendelemede agir vurus her zaman", EnemyFlinchRules.Allows(EnemyBrainState.Staggered, false, false, false, true, 5.15f, 5f, imm));
        Check("baska kaynakli sendeleme (Parry tepkisi) ilk hafif vuruste uzar", EnemyFlinchRules.Allows(EnemyBrainState.Staggered, false, false, false, false, 5f, float.NegativeInfinity, imm));
        Check("kirilmada vurus kabul (durum makinesi kisa sendelemeyle uzatmaz)", EnemyFlinchRules.Allows(EnemyBrainState.Broken, false, false, false, false, 5.1f, 5f, imm));

        // Hizli hafif seri (0.15 sn arayla) sonsuz sersemletme uretmez: 0.2 sn sersemleme, bagisiklik 0.9.
        EnemyStateMachine sm = new EnemyStateMachine();
        float last = float.NegativeInfinity;
        BrainTransition tr;
        bool freed = false;
        for (int i = 0; i < 12; i++)
        {
            float t = 10f + i * 0.15f;
            while (sm.Tick(t, out tr)) { }
            if (sm.State == EnemyBrainState.Observe && i > 0) freed = true;
            if (EnemyFlinchRules.Allows(sm.State, sm.IsCommitted(t), false, false, false, t, last, imm))
            {
                last = t;
                sm.Interrupt(false, 0.2f, t, false, out tr);
            }
        }
        Check("hizli hafif seride dusman serbest duruma doner (surekli sersemletme yok)", freed);
    }

    private static void V3RLeadStrikeOnRecover()
    {
        Check("bekleyen bicak toparlanmadan once savrulur", LeadLungeRules.StrikeBeforeRecover(true, false));
        Check("kesilen hamlenin bicagi savrulmaz", !LeadLungeRules.StrikeBeforeRecover(true, true));
        Check("bicagi zaten savrulmus hamle tekrar savurmaz", !LeadLungeRules.StrikeBeforeRecover(false, false));
        // Senaryo: execution_cut (onculuk 0.08 + etkin 0.1) tek Update'te Prepare -> Commit -> Recover gecer.
        AttackDefinition cut = Mv(EnemyMoveLibrary.Assassin(), "execution_cut");
        Check("execution_cut atilma oncusu tasir", cut != null && cut.lungeLeadSeconds > 0f);
        if (cut == null) return;
        EnemyStateMachine sm = new EnemyStateMachine();
        sm.Begin(cut, cut.windup, 0f);
        BrainTransition tr;
        bool sawCommit = false, sawRecover = false;
        float hitch = cut.windup + cut.CommitSeconds + 0.05f;
        int guard = 0;
        while (guard++ < 6 && sm.Tick(hitch, out tr))
        {
            if (tr.to == EnemyBrainState.Commit) sawCommit = true;
            if (tr.to == EnemyBrainState.Recover) sawRecover = !tr.interrupted;
        }
        Check("kare takilmasi: Commit ve Recover ayni karede", sawCommit && sawRecover);
    }
}
