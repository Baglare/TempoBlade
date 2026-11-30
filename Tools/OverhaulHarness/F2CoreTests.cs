using System;
using System.Collections.Generic;

// F2 (oyuncu kodunun omurgaya baglanmasi) icin eklenen saf mantigin kontrolleri.
public static partial class Program
{
    private static void F2Core()
    {
        ActionRules r = new ActionRules();
        List<ActionEvent> ev = new List<ActionEvent>();

        // --- Etkin evre uzatma / kesme (Parry penceresi bloklarla uzar, pencere kapaninca toparlanmaya gecer)
        ActionResolver a = new ActionResolver(r);
        a.Begin(ActionSpec.Make(ActionKind.Parry, 0.1f, 0.2f, 0.08f), a.Request(ActionKind.Parry, 0f), r.parryCooldown, 0f);
        Check("hazirlikta uzatma kabul", a.ExtendActive(ActionKind.Parry, 0.1f, 0.05f));
        NearEq("etkin evre uzadi", 0.3f, a.Hand.Spec.active);
        Eq("uzayan pencerede hala etkin", ActionPhase.Active, a.Hand.PhaseAt(0.35f));
        Check("baska eylem icin uzatma yok", !a.ExtendActive(ActionKind.Attack, 0.1f, 0.2f));
        Check("pencere erken kapanir", a.CutActive(ActionKind.Parry, 0.2f));
        Eq("kesince toparlanma", ActionPhase.Recovery, a.Hand.PhaseAt(0.21f));
        Check("toparlanmada uzatma yok", !a.ExtendActive(ActionKind.Parry, 0.5f, 0.21f));
        a.Tick(0.3f); a.Drain(ev);
        Check("kesilen pencerede bitis dogal", ev.Exists(x => x.kind == ActionKind.Parry && x.finished && !x.cancelled));
        NearEq("bekleme toparlanma sonunda baslar", r.parryCooldown * r.focusedCooldownMultiplier, a.Cooldowns.Remaining("Parry", 0.28f), 1e-3f);

        // --- En erken yasal an (Olcu Es olcumu)
        a = new ActionResolver(r);
        ActionSpec atk = ActionSpec.Make(ActionKind.Attack, 0.2f, 0.1f, 0.4f);
        a.Begin(atk, a.Request(ActionKind.Attack, 0f), 0f, 0f);
        NearEq("sonraki saldiri kombo esiginde yasal", 0.3f + 0.4f * r.recoveryToAttackFrom01, a.EarliestLegal(ActionKind.Attack, 0.05f));
        a.Interrupt(0.1f);
        NearEq("bos durumda simdi", 0.12f, a.EarliestLegal(ActionKind.Attack, 0.12f));
        a.Begin(ActionSpec.Make(ActionKind.Dash, 0f, 0.2f, 0f), a.Request(ActionKind.Dash, 1f), 0.5f, 1f);
        NearEq("Dash sirasinda saldiri birlesik: hemen yasal", 1.05f, a.EarliestLegal(ActionKind.Attack, 1.05f));
        a.Tick(1.3f); a.Drain(null);
        NearEq("Dash beklemesi en erken ani belirler", 1.2f + 0.5f, a.EarliestLegal(ActionKind.Dash, 1.3f), 1e-3f);

        // --- Ritim korumali toparlanma
        float rec = ActionSpec.RecoveryForCadence(0.5f, 0.07f, 0.14f, r.recoveryToAttackFrom01, r.minAttackRecovery);
        NearEq("eski bekleme ile ayni kombo ani", 0.5f, 0.07f + 0.14f + rec * r.recoveryToAttackFrom01);
        NearEq("kisa bekleme alt degere takilir", r.minAttackRecovery,
            ActionSpec.RecoveryForCadence(0.1f, 0.2f, 0.14f, r.recoveryToAttackFrom01, r.minAttackRecovery));
        ActionSpec scaled = ActionSpec.Make(ActionKind.Attack, 0.1f, 0.14f, rec).Scaled(1f, 0.1f, r);
        NearEq("perk hizlandirmasi toparlanma alt sinirina takilir", rec * r.minRecovery01, scaled.recovery);

        // --- Karsilik Gucu: dis bonus toplamaz, tavana takilir, tuketilir
        TempoEconomyRules tr = new TempoEconomyRules();
        CounterPower cp = new CounterPower(tr);
        NearEq("dis bonus eklenir", 0.3f, cp.AddExternal(0.3f, 0f));
        NearEq("ayni bonus tekrar birikmez", 0f, cp.AddExternal(0.3f, 0.1f));
        NearEq("kucuk bonus dusurmez", 1.3f, cp.Multiplier);
        cp.AddExternal(5f, 0.2f);
        NearEq("dis bonus tavana takilir", tr.counterCap, cp.Multiplier);
        NearEq("tuketim tum birikimi verir", tr.counterCap, cp.Consume());
        NearEq("tuketimden sonra 1", 1f, cp.Multiplier);
        // Saldiri basinda tuketilen guc, ayni saldirinin carpismasindan gelen gucle buyumez (sonrakine kalir).
        cp.AddDefense(CombatFactKind.Parry, 1f);
        float thisAttack = cp.Consume();
        cp.AddDefense(CombatFactKind.ClashWon, 1.1f);
        NearEq("ayni saldiri kendi carpismasiyla beslenmez", 1f + tr.counterParry, thisAttack);
        NearEq("carpisma gucu sonraki saldiriya kalir", 1f + tr.counterClash, cp.Multiplier);

        // --- Tehdit kimligi yeniden kullanimi ve kacinma sonucu
        ThreatLedger led = new ThreatLedger();
        int t1 = led.Issue(ThreatInfo.Melee(7, ThreatWeight.Light, ThreatQuality.Normal, "slash"), 0f, 0.5f);
        Check("acik tehdit canli", led.IsLive(t1));
        led.Expire(t1, 0.2f);
        Check("iptal edilen tehdit canli degil (yeniden acilir)", !led.IsLive(t1));
        int t2 = led.Issue(ThreatInfo.Melee(7, ThreatWeight.Light, ThreatQuality.Normal, "slash"), 0f, 0.5f);
        led.RegisterHit(t2, 0.5f);
        Check("hasar vermis tehdit canli (tek hasar korunur)", led.IsLive(t2) && !led.RegisterHit(t2, 0.55f));
        Check("bilinmeyen kimlik canli degil", !led.IsLive(999));
        // V3 (P3): Perfect Dash yalniz gercek temas Dash dokunulmazlik penceresi icindeyken (eski 0.25 sn on sure kurali yok).
        Eq("temas dokunulmazlik icinde: son an", ThreatOutcome.LastMomentDodged, ThreatLedger.DashContactOutcome(0.32f, 0.48f, 0.4f));
        Eq("temas pencere oncesi (Dash baslangici): duz kacinma", ThreatOutcome.Dodged, ThreatLedger.DashContactOutcome(0.32f, 0.48f, 0.31f));
        Eq("temas pencere sonrasi (cikis): duz kacinma", ThreatOutcome.Dodged, ThreatLedger.DashContactOutcome(0.32f, 0.48f, 0.48f));
        Eq("Dash penceresi yok (baska dokunulmazlik): duz kacinma", ThreatOutcome.Dodged,
            ThreatLedger.DashContactOutcome(float.NegativeInfinity, float.NegativeInfinity, 0.4f));

        // Birlesik Dash+Parry ayni saldiri: once Parry, sonra dokunulmazlik -> tek odul.
        int t3 = led.Issue(ThreatInfo.Melee(8, ThreatWeight.Light, ThreatQuality.Normal, "slash"), 1f, 1.4f);
        ThreatResolution p = led.Defend(t3, ThreatOutcome.Parried, 1.4f);
        ThreatResolution d = led.Defend(t3, ThreatOutcome.Dodged, 1.41f);
        Check("Dash+Parry ayni tehdit tek odul", p.first && !d.first && d.defended);

        // Takas carpismasi: hasar kaydi ve geri verme icin alanlar tutulur.
        int t4 = led.Issue(ThreatInfo.Melee(9, ThreatWeight.Light, ThreatQuality.Normal, "slash"), 2f, 2.3f);
        ThreatRecord rec4 = led.Get(t4);
        led.RegisterHit(t4, 2.3f);
        rec4.damageTaken = 10f;
        ThreatResolution clash = led.Defend(t4, ThreatOutcome.Clashed, 2.35f);
        Check("takas penceresinde carpisma hasari geri alir", clash.first && clash.defended && rec4.damageTaken == 10f);

        // Son an adaylari: darbesi pencere icinde inecek acik tehditler toplanir.
        ThreatLedger led2 = new ThreatLedger();
        int near = led2.Issue(ThreatInfo.Melee(1, ThreatWeight.Light, ThreatQuality.Normal, "a"), 0f, 0.2f);
        led2.Issue(ThreatInfo.Melee(2, ThreatWeight.Light, ThreatQuality.Normal, "b"), 0f, 2f);
        int done = led2.Issue(ThreatInfo.Melee(3, ThreatWeight.Light, ThreatQuality.Normal, "c"), 0f, 0.1f);
        led2.Defend(done, ThreatOutcome.Parried, 0.05f);
        List<ThreatRecord> imminent = new List<ThreatRecord>();
        led2.CollectImminent(0f, 0.25f, imminent);
        Check("yakindaki acik tehdit aday", imminent.Count == 1 && imminent[0].id == near, "adet=" + imminent.Count);

        // --- Carpisma zamanlamasi ve dusman gucu
        NearEq("darbe aninda kusursuz", 1f, ClashMath.Timing01(0f, 0.16f));
        NearEq("pencere ortasi", 0.5f, ClashMath.Timing01(-0.08f, 0.16f));
        NearEq("pencere disi 0", 0f, ClashMath.Timing01(0.3f, 0.16f));
        NearEq("boss agir saldiri gucu", 2.1f, ClashMath.EnemyPower(true, true));
        ClashRules cr = new ClashRules();
        float sword = ClashMath.PlayerPower(cr, 1f, false, false, 0, false, 0.5f, 1f);
        Eq("kilic, hafif dusmana dengeli", ClashBand.Even, ClashMath.Resolve(cr, sword, ClashMath.EnemyPower(false, false)));
        // V3 P5: oran ~0.48 (< 0.58): ezici yenilgi bandi (V2'de yenilgi).
        Eq("kilic, boss agir saldirisina ezilir", ClashBand.Crushed, ClashMath.Resolve(cr, sword, ClashMath.EnemyPower(true, true)));
        Eq("kilic iyi zamanlamayla boss agir saldirisina yalniz yenilir", ClashBand.Lost,
            ClashMath.Resolve(cr, ClashMath.PlayerPower(cr, 1f, false, false, 0, false, 1f, 1.05f), ClashMath.EnemyPower(true, true)));
        float strong = ClashMath.PlayerPower(cr, 1.35f, true, false, 3, true, 1f, 1.4f);
        Eq("agir silah + vurgu + guc boss'u ezer", ClashBand.Overwhelm, ClashMath.Resolve(cr, strong, ClashMath.EnemyPower(true, true)));
    }
}
