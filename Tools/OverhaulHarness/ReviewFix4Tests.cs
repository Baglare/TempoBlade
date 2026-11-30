using System;
using System.Collections.Generic;

// Dorduncu dis inceleme (Codex, be77ef5..056c49a) bulgularinin saf koddaki duzeltmeleri. Numaralar inceleme maddeleridir.
// Saf olmayan duzeltmeler (infaz iptali, Vurgu Tempo kaynagi, boss mermisi kapisi, oda gecisi hafizasi) Unity'de oynanarak
// dogrulanir; Nabiz halkasinin tur kurali OmurgaHarness'ta (PulseRing orada derlenir).
public static partial class Program
{
    private static void ReviewFix4Groups()
    {
        Group("R4-1 Ayna: yalniz yakalanmis gercek merminin ilk isabeti birincil", R4MirrorPrimary);
        Group("R4-3 gelen hasar tek birlesim (%75 tavan) ve H10 sonra", R4IncomingCombination);
        Group("R4-4 infaz devralmasi toparlanma tabanina ve taahhutlu hazirliga uyar", R4TakeoverFloor);
        Group("R4-6 Kilic Bagi yalniz baska gecerli saldiri varken", R4SealAlternative);
        Group("R4-7 Kirik Suret yalniz gercek temasla", R4DecoyContact);
        Group("R4-9 run'a ait kilitler run durumunda", R4RunState);
        Group("R4-10 Ilkel Iblis kilidi baslarken enerji tavana kirpilir", R4PrimeClamp);
        Group("R4-11 Yutucu takip kesintisi kaynakli ve sureli", R4TrackingCut);
        Group("R4-13 duraklatilmis karede cokus cekimi dusmez", R4PausedPull);
    }

    private static void R4MirrorPrimary()
    {
        Check("gercek mermi ilk isabet birincil", MirrorBoltRules.IsPrimaryHit(false, 0));
        Check("gercek mermi ikinci isabet ikincil", !MirrorBoltRules.IsPrimaryHit(false, 1));
        Check("kirik / salvo / iki kirik birlesimi hic birincil degil", !MirrorBoltRules.IsPrimaryHit(true, 0));
        // Ikincil (savunma urunu) yansima olgusu butce ilerlemesi sayilmaz.
        CombatFact child = new CombatFact { kind = CombatFactKind.ProjectileReflectHit, depth = 1, defenseOutcome = true, magnitude = 10f };
        Check("savunma urunu yansima olgusu butce ilerlemesi degil", !CombatFact.CountsAsBudgetProgress(child));
        CombatFact primary = new CombatFact { kind = CombatFactKind.ProjectileReflectHit, depth = 0, magnitude = 10f };
        Check("gercek merminin birincil yansima isabeti ilerleme", CombatFact.CountsAsBudgetProgress(primary));
    }

    private static void R4IncomingCombination()
    {
        // Siginak ici (0.25) + H07 (0.20) + Durus (0.60): eski sira %76 azaltiyordu; tek birlesim %75'te durur.
        var reds = new List<float> { 0.25f, PerkRegistry.H07Reduction, 0.6f };
        float got = EffectMath.ResolveIncoming(100f, 1f, reds);
        NearEq("Siginak + H07 + Durus tavanda (%75)", 25f, got, 1e-3f);
        Check("tek birlesim CombineReductions ile ayni", Math.Abs(EffectMath.CombineReductions(reds) - 0.75f) < 1e-4f);
        NearEq("istatistik azaltmasi da ayni birlesimde", 100f * 0.8f * 0.5f, EffectMath.ResolveIncoming(100f, 0.8f, new List<float> { 0.5f }));
        NearEq("kirilganlik tavan disinda carpan", 100f * 1.25f * 0.5f, EffectMath.ResolveIncoming(100f, 1.25f, new List<float> { 0.5f }));
        NearEq("azaltma yoksa ham hasar", 40f, EffectMath.ResolveIncoming(40f, 1f, null));
        NearEq("istatistik + azaltma birlikte de tavanda", 25f, EffectMath.ResolveIncoming(100f, 0.25f, new List<float> { 0.9f }));

        // H10 birlesik sonuca bakar: Siginak tek basina olumcul gosterirdi, Durus eklenince olumcul degil -> hak harcanmaz.
        const float hp = 100f, raw = 200f;
        bool savedOld;
        float sanctuaryOnly = EffectMath.ResolveIncoming(raw, 1f, new List<float> { 0.25f, PerkRegistry.H07Reduction });
        BastionRules.ClampLethal(sanctuaryOnly, hp, 10f, false, out savedOld);
        Check("(karsilastirma) yalniz Siginak sonrasi darbe olumcul gorunurdu", savedOld);
        bool savedNew;
        float combined = EffectMath.ResolveIncoming(raw, 1f, reds);
        float final = BastionRules.ClampLethal(combined, hp, 10f, false, out savedNew);
        Check("tam birlesimden sonra olumcul degil: H10 hakki harcanmaz", !savedNew && Math.Abs(final - combined) < 1e-4f,
            "combined=" + combined);
        bool savedLethal;
        float lethal = BastionRules.ClampLethal(EffectMath.ResolveIncoming(1000f, 1f, reds), hp, 10f, false, out savedLethal);
        Check("gercekten olumcul darbe yine kurtarilir", savedLethal && lethal < hp);
    }

    private static void R4TakeoverFloor()
    {
        ActionRules rules = new ActionRules();
        ActionResolver a = new ActionResolver(rules);
        ActionDecision d = a.Request(ActionKind.Attack, 0f);
        a.Begin(ActionSpec.Make(ActionKind.Attack, 0.2f, 0.3f, 0.4f), d, 0f, 0f);
        float floorAt = a.Hand.RecoveryFloorAt(rules);
        NearEq("taban = toparlanma basi + taban toparlanma x minRecovery01", a.Hand.RecoveryStart + 0.4f * rules.minRecovery01, floorAt, 1e-5f);
        Check("taahhutsuz hazirlikta devralma yasal", a.CanScriptedTakeover(0.1f));
        Check("toparlanmanin basinda (tabandan once) devralma yok", !a.CanScriptedTakeover(a.Hand.RecoveryStart + 0.01f));
        NearEq("etkin evrede ilk yasal an taban", floorAt, a.ScriptedTakeoverLegalAt(0.3f), 1e-5f);
        Check("tabandan sonra devralma yasal", a.CanScriptedTakeover(floorAt + 0.001f));
        // Kisaltilmis toparlanma tabani one cekmez.
        a.ShortenRecovery(ActionKind.Attack, 0.95f, a.Hand.RecoveryStart + 0.001f);
        Check("kisaltilmis toparlanmada da tabandan once devralma yok", a.ScriptedTakeoverLegalAt(a.Hand.RecoveryStart + 0.002f) >= floorAt - 1e-5f);

        // Taahhutlu hazirlik devralmayla kesilmez.
        ActionResolver c = new ActionResolver(rules);
        ActionDecision dc = c.Request(ActionKind.Attack, 0f);
        ActionSpec committed = ActionSpec.Make(ActionKind.Attack, 0.3f, 0.2f, 0.5f);
        committed.committedFromStart = true;
        c.Begin(committed, dc, 0f, 0f);
        Check("taahhutlu hazirlikta devralma yok", !c.CanScriptedTakeover(0.05f));
        Check("taahhutlu hazirlikta ilk yasal an toparlanma tabani", c.ScriptedTakeoverLegalAt(0.05f) >= c.Hand.RecoveryFloorAt(rules) - 1e-5f);

        // Etkin Dash (hareket seridi) saldiri degildir: infaz keser.
        ActionResolver b = new ActionResolver(rules);
        ActionDecision dd = b.Request(ActionKind.Dash, 0f);
        b.Begin(ActionSpec.Make(ActionKind.Dash, 0f, 0.2f, 0.06f), dd, 0f, 0f);
        Check("etkin Dash devralmayi engellemez", b.CanScriptedTakeover(0.05f));
    }

    private static BrainContext R4Ctx(float distance, string pendingFollowUp = null)
    {
        return new BrainContext
        {
            distance = distance, lineOfSight = true, intelligence = EnemyIntelligence.Instinct, budgetAvailable = 99,
            pendingFollowUpId = pendingFollowUp,
        };
    }

    private static void R4SealAlternative()
    {
        List<AttackDefinition> melee = EnemyMoveLibrary.Melee();
        Func<string, bool> all = id => true;
        // Yakin mesafe: lunge menzil disinda, slash_back zincire bagli -> slash muhurlenemez.
        // V3 P6: Melee repertuvarinda yakin dikey kesik var; muhur ona yer birakir. Zincir/zeka kurali onsuz sinanir.
        Check("yakinda dikey kesik alternatif (V3 repertuvari)", UtilityBrain.HasAlternativeAttack(melee, "slash", R4Ctx(1f), all));
        Func<string, bool> noVertical = id => id != "vertical_slash";
        Check("yakinda slash ve dikey kesik disinda gecerli saldiri yok", !UtilityBrain.HasAlternativeAttack(melee, "slash", R4Ctx(1f), noVertical));
        BrainContext trained = R4Ctx(1f, "slash_back");
        trained.intelligence = EnemyIntelligence.Trained;
        Check("egitimli dusmanda zincir devami bekliyorsa slash_back alternatif", UtilityBrain.HasAlternativeAttack(melee, "slash", trained, noVertical));
        Check("icgudusel dusmanda slash_back zeka esigini gecmez", !UtilityBrain.HasAlternativeAttack(melee, "slash", R4Ctx(1f, "slash_back"), noVertical));
        Check("uzakta lunge alternatif", UtilityBrain.HasAlternativeAttack(melee, "slash", R4Ctx(3f), all));
        Func<string, bool> lungeCooling = id => id != "lunge";
        Check("lunge beklemedeyse alternatif yok", !UtilityBrain.HasAlternativeAttack(melee, "slash", R4Ctx(3f), lungeCooling));
        // Zeka kosulu: alternatifin zeka esigi gecilmeli.
        List<AttackDefinition> smart = EnemyMoveLibrary.Melee();
        for (int i = 0; i < smart.Count; i++) if (smart[i].id == "lunge") smart[i].minIntelligence = EnemyIntelligence.Master;
        Check("zeka esigi gecilmeyen saldiri alternatif sayilmaz", !UtilityBrain.HasAlternativeAttack(smart, "slash", R4Ctx(3f), all));
        BrainContext noSight = R4Ctx(3f);
        noSight.lineOfSight = false;
        Check("gorus yoksa alternatif yok", !UtilityBrain.HasAlternativeAttack(melee, "slash", noSight, all));
    }

    private static void R4DecoyContact()
    {
        // Dusman (0,0), suret (1.5, 0).
        Check("nisan surete, erisimde: temas", DecoyStrikeRules.MeleeReaches(0f, 0f, 1f, 0f, 1.4f, 80f, 1.5f, 0f));
        Check("nisan ters yonde (donemedi): temas yok", !DecoyStrikeRules.MeleeReaches(0f, 0f, -1f, 0f, 1.4f, 80f, 1.5f, 0f));
        Check("nisan 90 derece yanda, dar yay: temas yok", !DecoyStrikeRules.MeleeReaches(0f, 0f, 0f, 1f, 1.4f, 80f, 1.5f, 0f));
        Check("erisim disinda: temas yok", !DecoyStrikeRules.MeleeReaches(0f, 0f, 1f, 0f, 0.6f, 80f, 2.5f, 0f));
        Check("alan saldirisi (360) yaricapta: temas", DecoyStrikeRules.MeleeReaches(0f, 0f, 0f, 1f, 1.4f, 360f, -1.2f, 0.3f));
        Check("mermi yolu suretten gecer: temas", DecoyStrikeRules.ProjectileReaches(0f, 0f, 2f, 0f, 1.5f, 0.2f));
        Check("mermi suretten once durdu (duvar): temas yok", !DecoyStrikeRules.ProjectileReaches(0f, 0f, 0.8f, 0f, 1.5f, 0f));
        Check("mermi yanindan gecti: temas yok", !DecoyStrikeRules.ProjectileReaches(0f, 1f, 3f, 1f, 1.5f, 0f));
    }

    private static void R4RunState()
    {
        EdgeRunState s = new EdgeRunState();
        s.t4.lockout = 25f;
        OverflowMeter full = new OverflowMeter { capacity = 50f };
        Check("T4 girer", s.t4.TryEnter(true, true, 100f));
        s.t4.End(101f, false);
        Check("T4 bitince kilit", s.t4.Locked(102f));
        s.vent.cooldown = 6f;
        s.vent.minOverflow = 0f;
        s.vent.TryVent(full, 101f);
        s.pactLimit.bossCooldown = 25f;
        s.pactLimit.NoteStarted(true, 101f);
        Check("boss Ahit beklemesi suruyor", !s.pactLimit.CanStart(true, 105f));
        s.previousWasCalm = false;
        s.Clear(); // run sonu / ResetRunData
        Check("yeni run T4 kilidini devralmaz", !s.t4.Locked(102f) && !s.t4.Active);
        Check("yeni run tahliye beklemesini devralmaz", s.vent.CanVent(100f, 102f));
        Check("yeni run boss Ahit beklemesini devralmaz", s.pactLimit.CanStart(true, 105f));
        Check("yeni run Hub'dan baslar (sakin)", s.previousWasCalm);
    }

    private static void R4PrimeClamp()
    {
        MutationBody body = new MutationBody { lockedCap = 50f };
        body.Gain(MutationFamily.Predator, 95f, 0f, false);
        NearEq("doruk oncesi enerji", 95f, body.Energy);
        body.ClampToLockedCap();
        NearEq("kilit baslarken enerji tavana kirpilir", 50f, body.Energy);
        Check("asama 2 bonusu kilide tasinmaz", body.Stage <= 1);
        body.Gain(MutationFamily.Predator, 5f, 1f, true);
        NearEq("kilitteki kazanc tavani asmaz ve enerjiyi dusurmez", 50f, body.Energy);
    }

    private static void R4TrackingCut()
    {
        TrackingCutBook book = new TrackingCutBook { lifetime = 6f };
        bool alive = true;
        Func<int, bool> src = s => alive;
        book.Mark(7, 0.25f, 3, 10f);
        NearEq("kaynak etkin, sure icinde: kesinti", 0.25f, book.Take(7, 11f, src));
        NearEq("tuketilen kayit ikinci hamleye gecmez", 0f, book.Take(7, 11.5f, src));
        book.Mark(7, 0.25f, 3, 10f);
        NearEq("son kullanma gecti: kesinti yok", 0f, book.Take(7, 16.5f, src));
        book.Mark(7, 0.25f, 3, 10f);
        alive = false;
        NearEq("oz sindirildi/bitti: kesinti yok", 0f, book.Take(7, 11f, src));
        book.Mark(8, 0.25f, TrackingCutBook.FeastSource, 10f);
        book.Purge(11f, src);
        Eq("kaynagi giden kayit temizlenir", 0, book.Count);
    }

    private static void R4PausedPull()
    {
        Check("dt = 0 karesinde cekim islenmez (liste degismez)", !TrailGeometry.PullFrameAdvances(0f));
        Check("normal karede cekim islenir", TrailGeometry.PullFrameAdvances(0.016f));
    }
}
