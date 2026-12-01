using System;
using System.Collections.Generic;

// Combat V3 P3 "Hareket ve taahhut": uc hareket durumu (El seridinin alt evresinden), saldiri yurumesi profilleri (sekiz
// silah turu), seridin saatine bagli yer degistirme (FPS / hitstop bagimsiz), nisan miknatisinin sinirli duzeltmesi, Dash
// evreleri (baslangic / sinirli dokunulmazlik / cikis), Perfect Dash yalniz dokunulmazlik icinde gercek temasla ve kabul
// olcutu: geri kosarak spam saldiri artik guvenli Kite degil. Sayilar combat-v3-teknik-plan.md bolum 3 (kod varsayilani).
public static partial class Program
{
    static void CombatV3MotionGroups()
    {
        Group("V3-M0 P3 sayilari", V3MotionNumbers);
        Group("V3-M1 Uc hareket durumu", V3MoveStates);
        Group("V3-M2 Kabul: geri kosup spam guvenli Kite degil", V3KiteAcceptance);
        Group("V3-M3 Seridin saatine bagli yer degistirme", V3DisplacementTrack);
        Group("V3-M4 Silah hareket profilleri", V3WeaponMotionProfiles);
        Group("V3-M5 Nisan miknatisi sinir icinde", V3AimAssistLimits);
        Group("V3-M6 Dash evreleri ve Perfect Dash", V3DashPhases);
        Group("V3-M7 Taahhut ve Hazirlik yon duzeltmesi", V3CommitAndSteer);
        Group("V3-M8 Sureli dis yavaslatma", V3TimedSlows);
    }

    static void V3TimedSlows()
    {
        var s = new TimedSlows();
        Check("yavaslatma yokken 1", s.Factor(0f) == 1f);
        s.Add(0.5f, 2f, 10f);
        Check("suresi boyunca 0.5, dolunca tam 1", s.Factor(10f) == 0.5f && s.Factor(11.99f) == 0.5f && s.Factor(12f) == 1f);
        s.Add(0.5f, 2f, 20f);
        s.Add(0.7f, 1f, 20.5f);
        Check("ust uste binenler carpilir", Math.Abs(s.Factor(21f) - 0.35f) < 0.0001f);
        Check("her biri kendi suresinde kalkar", s.Factor(21.6f) == 0.5f && s.Factor(22f) == 1f);
        s.Add(1f, 5f, 30f); s.Add(1.5f, 5f, 30f); s.Add(0.5f, 0f, 30f); s.Add(0.5f, -1f, 30f); s.Add(float.NaN, 5f, 30f);
        Check("gecersiz degerler yok sayilir", s.Factor(30.1f) == 1f);
        s.Add(-2f, 1f, 40f);
        Check("eksi carpan 0 sayilir (ters yurutmez)", s.Factor(40.5f) == 0f && s.Factor(41f) == 1f);
        for (int i = 0; i < 200; i++) s.Add(0.7f, 1.3f, 50f + i * 0.4f);
        Check("200 temastan sonra kalinti yok (carpip bolme hatasi birikmez)", s.Factor(200f) == 1f);
    }

    // Kilic adimlari (PlayerCombat'in kurdugu gibi): hazirlik = adim hazirligi + darbe gecikmesi 0.07, etkin 0.14,
    // toparlanma eski 0.5 sn ritminden.
    private static ActionSpec V3SwordStep(ActionRules r, int index)
    {
        float windup = (index == 2 ? 0.12f : 0.04f) + 0.07f;
        float rec = ActionSpec.RecoveryForCadence(0.5f, windup, 0.14f, r.recoveryToAttackFrom01, r.minAttackRecovery);
        return ActionSpec.Make(ActionKind.Attack, windup, 0.14f, rec);
    }

    // ───────────────────────── V3-M0 ─────────────────────────
    private static void V3MotionNumbers()
    {
        ActionRules r = new ActionRules();
        Check("Dash baslangic 0.02 / dokunulmazlik 0.16 / cikis payi 0",
            r.dashStartupSeconds == 0.02f && r.dashInvulnerabilitySecondsV3 == 0.16f && r.dashExitMinSeconds == 0f);
        Check("miknatis: en cok +0.35 uzatir, tabanin %40'ina kisaltir, 0.5 otesinde duzeltmez, pay 0.2",
            r.attackStepAssistExtend == 0.35f && r.attackStepAssistMinScale01 == 0.4f
            && r.attackStepAssistSearchSlack == 0.5f && r.attackStepAssistInset == 0.2f);
        Check("saldirida hareket carpanlari degismedi (P1)", r.attackMovePrep == 0.45f && r.attackMoveCommitted == 0f);
    }

    // ───────────────────────── V3-M1 ─────────────────────────
    private static void V3MoveStates()
    {
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        float s;
        Eq("eylem yok: serbest", PlayerMoveState.Free, PlayerMotionRules.MoveState(a, 0f, -1f, 0f, 1f, 0f, out s));
        NearEq("serbest kosu tam hiz (1)", 1f, s);

        a.Begin(V3Attack(), a.Request(ActionKind.Attack, 0f), 0f, 0f); // hazirlik 0.2 (Hazirlik 0..0.07), etkin 0.1, toparlanma 0.4
        Eq("Hazirlik kontrollu", PlayerMoveState.Controlled, PlayerMotionRules.MoveState(a, 0.03f, 0f, 1f, 1f, 0f, out s));
        NearEq("Hazirlik yanal girdi 0.45", 0.45f, s);
        PlayerMotionRules.MoveState(a, 0.03f, -1f, 0f, 1f, 0f, out s);
        NearEq("Hazirlik saldiri yonunun tam tersine 0.45 x 0.4", 0.18f, s);
        PlayerMotionRules.MoveState(a, 0.03f, 1f, 0f, 1f, 0f, out s);
        NearEq("Hazirlik ileri girdi 0.45 (ceza yok)", 0.45f, s);
        Eq("Taahhut taahhutlu", PlayerMoveState.Committed, PlayerMotionRules.MoveState(a, 0.1f, -1f, 0f, 1f, 0f, out s));
        NearEq("Taahhut serbest hareket 0", 0f, s);
        Eq("Darbe taahhutlu", PlayerMoveState.Committed, PlayerMotionRules.MoveState(a, 0.25f, -1f, 0f, 1f, 0f, out s));
        NearEq("Darbe serbest hareket 0", 0f, s);
        Eq("Takip kontrollu", PlayerMoveState.Controlled, PlayerMotionRules.MoveState(a, 0.35f, -1f, 0f, 1f, 0f, out s));
        NearEq("Takip 0.15 (yon cezasi yalniz hazirlikta)", 0.15f, s);
        Eq("Toparlanma kontrollu", PlayerMoveState.Controlled, PlayerMotionRules.MoveState(a, 0.6f, -1f, 0f, 1f, 0f, out s));
        Check("Toparlanma rampasi 0.35..1 arasinda", s > 0.35f && s < 1f);
        Eq("saldiri bitince serbest", PlayerMoveState.Free, PlayerMotionRules.MoveState(a, 0.75f, -1f, 0f, 1f, 0f, out s));
        NearEq("saldiri bitince tam hiz", 1f, s);

        // Dash hareketi taahhutlu (hareketi Dash yapar); Gard kontrollu.
        a = new ActionResolver(r);
        a.Begin(ActionSpec.Make(ActionKind.Dash, 0.02f, 0.2f, 0.06f), a.Request(ActionKind.Dash, 0f), 0f, 0f);
        Eq("Dash baslangici taahhutlu", PlayerMoveState.Committed, PlayerMotionRules.MoveState(a, 0.01f, 1f, 0f, 1f, 0f, out s));
        Eq("Dash hareketi taahhutlu", PlayerMoveState.Committed, PlayerMotionRules.MoveState(a, 0.1f, 1f, 0f, 1f, 0f, out s));
        NearEq("Dash sirasinda serbest hareket 0", 0f, s);
        Eq("Dash cikis toparlanmasi serbest", PlayerMoveState.Free, PlayerMotionRules.MoveState(a, 0.25f, 1f, 0f, 1f, 0f, out s));

        a = new ActionResolver(r);
        a.Begin(ActionSpec.Hold(ActionKind.Guard, 0f, 0f), a.Request(ActionKind.Guard, 0f), 0f, 0f);
        Eq("Gard kontrollu", PlayerMoveState.Controlled, PlayerMotionRules.MoveState(a, 0.5f, 1f, 0f, 1f, 0f, out s));
        NearEq("Gard hareketi x0.40", 0.40f, s);

        NearEq("yon tersligi: tam ters 1", 1f, AttackMotionMath.AgainstAim01(-2f, 0f, 1f, 0f));
        NearEq("yon tersligi: yanal 0", 0f, AttackMotionMath.AgainstAim01(0f, 1f, 1f, 0f));
        NearEq("yon tersligi: capraz geri ~0.707", 0.7071f, AttackMotionMath.AgainstAim01(-1f, 1f, 1f, 0f));
        NearEq("yon tersligi: girdi yok 0", 0f, AttackMotionMath.AgainstAim01(0f, 0f, 1f, 0f));
    }

    // ───────────────────────── V3-M2 ─────────────────────────
    /// <summary>
    /// S tusu (dusmandan uzaga, -x) basili, sol tik spami dusmana (+x). Cozucu ritmine gore her yasal anda saldiri baslar.
    /// v3: alt evre carpani + silahin saldiri yurumesi; v2: saldiri basinda hazirlik + 0.18 sn tam kilit, sonra tam hiz.
    /// Donen deger oyuncunun x yer degistirmesi (negatif = kacti).
    /// </summary>
    private static float SimulateKite(bool v3, WeaponMotionProfile prof, Func<ActionRules, int, ActionSpec> stepSpec,
        int steps, float v2LockAfterWindup, float seconds, float dt, out int attacks)
    {
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        DisplacementTrack track = new DisplacementTrack();
        const float speed = 6f;
        float x = 0f, t = 0f, v2LockUntil = -1f;
        int idx = 0;
        attacks = 0;
        while (t < seconds)
        {
            a.Tick(t);
            a.Drain(null);
            if (a.Evaluate(ActionKind.Attack, t).Accepted)
            {
                ActionDecision d = a.Request(ActionKind.Attack, t, 1f, 0f);
                ActionSpec spec = stepSpec(r, idx);
                a.Begin(spec, d, 0f, t);
                AttackStepProfile p = prof.StepAt(idx);
                float start = Math.Max(a.Hand.CommitTime(r), t + spec.windup * p.startAt01);
                track.Begin(a.Hand.Serial, start, p.duration, p.distance, false);
                v2LockUntil = t + spec.windup + v2LockAfterWindup;
                idx = (idx + 1) % steps;
                attacks++;
            }
            float scale;
            if (v3)
            {
                PlayerMotionRules.MoveState(a, t, -1f, 0f, 1f, 0f, out scale);
                x += -speed * scale * dt + track.Advance(t);
            }
            else
            {
                scale = t < v2LockUntil ? 0f : 1f;
                x += -speed * scale * dt;
            }
            t += dt;
        }
        return x;
    }

    private static void V3KiteAcceptance()
    {
        ActionRules r0 = new ActionRules();
        const float seconds = 3f, freeSpeed = 6f;
        int n;

        // Kilic: V2 kilidi adim hazirligi + 0.18 (darbe gecikmesi 0.07 haric) = etkin evreye girdikten 0.11 sn sonra biter.
        float v2 = SimulateKite(false, WeaponMotionArchetypes.Sword(), V3SwordStep, 3, 0.18f - 0.07f, seconds, 1f / 60f, out n);
        float v3 = SimulateKite(true, WeaponMotionArchetypes.Sword(), V3SwordStep, 3, 0f, seconds, 1f / 60f, out int n3);
        Check("simulasyon gercekten spam (3 sn'de en az 5 kilic saldirisi)", n3 >= 5, "saldiri " + n3);
        float v2Back = -v2 / seconds, v3Back = -v3 / seconds;
        Console.WriteLine("  bilgi: kilic spam + geri kosu, 3 sn: V2 x=" + v2.ToString("F2") + " V3 x=" + v3.ToString("F2")
            + " (saldiri " + n3 + ")");
        Check("V3 geri kacisi V2'nin dortte birinden az", v3Back < v2Back * 0.25f);
        Check("V2 modeli: geri kacis serbest hizin %45inden fazla (guvenli Kite)", v2Back > freeSpeed * 0.45f, "v2 " + v2Back.ToString("F2"));
        Check("V3 kilic: spam sirasinda geri kacis serbest hizin %15'inden az", v3Back < freeSpeed * 0.15f, "v3 " + v3Back.ToString("F2"));
        Check("V3 kilic: saldiri yurumesi oyuncuyu dusmandan uzaklastirmaz (net geri < 0.5 birim)", v3 > -0.5f, "x " + v3.ToString("F2"));
        Check("V3: kovalayan dusman (3.5 birim/sn) aradaki 2.5 birimi 3 sn'de kapatir",
            2.5f - (3.5f * seconds) + Math.Max(0f, -v3) <= 0f);

        // Buyuk Kilic: V2'de kilit darbede biter, uzun toparlanma tamamen serbestti.
        Func<ActionRules, int, ActionSpec> gsStep = (r, i) =>
        {
            float windup = (i == 1 ? 0.16f : 0.08f) * 1.18f + 0.18f;
            float rec = ActionSpec.RecoveryForCadence(1.1f * 1.08f * 1.18f, windup, 0.14f, r.recoveryToAttackFrom01, r.minAttackRecovery);
            return ActionSpec.Make(ActionKind.Attack, windup, 0.14f, rec);
        };
        float gv2 = SimulateKite(false, WeaponMotionArchetypes.Greatsword(), gsStep, 2, 0.18f - 0.18f, seconds, 1f / 60f, out n);
        float gv3 = SimulateKite(true, WeaponMotionArchetypes.Greatsword(), gsStep, 2, 0f, seconds, 1f / 60f, out n);
        Check("V2 Buyuk Kilic: geri kacis serbest hizin %70'inden fazla", -gv2 / seconds > freeSpeed * 0.7f, "v2 " + (-gv2 / seconds).ToString("F2"));
        Check("V3 Buyuk Kilic: geri kacis serbest hizin %30'undan az", -gv3 / seconds < freeSpeed * 0.3f, "v3 " + (-gv3 / seconds).ToString("F2"));

        // Sonuc kare hizindan bagimsiz (seridin saati).
        float v3fast = SimulateKite(true, WeaponMotionArchetypes.Sword(), V3SwordStep, 3, 0f, seconds, 1f / 240f, out n);
        NearEq("V3 kilic 60 ve 240 FPS ayni sonuc (0.15 birim icinde)", v3, v3fast, 0.15f);

        // Saldiri disinda serbest kosu bugunku kadar hizli.
        ActionResolver idle = new ActionResolver(r0);
        PlayerMotionRules.MoveState(idle, 5f, -1f, 0f, 1f, 0f, out float sc);
        NearEq("saldiri yokken geri kosu tam hiz", 1f, sc);
    }

    // ───────────────────────── V3-M3 ─────────────────────────
    private static float RunTrack(DisplacementTrack tr, float from, float to, float dt)
    {
        float sum = 0f;
        for (float t = from; t <= to + 1e-6f; t += dt) sum += tr.Advance(t);
        return sum;
    }

    private static void V3DisplacementTrack()
    {
        DisplacementTrack tr = new DisplacementTrack();
        tr.Begin(3, 0.1f, 0.14f, 0.75f, false);
        NearEq("baslangictan once hareket yok", 0f, tr.Advance(0.05f));
        float sum30 = RunTrack(tr, 0.05f, 0.5f, 1f / 30f);
        Check("bitince iz kapanir", !tr.Active);
        tr.Begin(3, 0.1f, 0.14f, 0.75f, false);
        float sum240 = RunTrack(tr, 0.05f, 0.5f, 1f / 240f);
        NearEq("30 FPS: toplam tam profil mesafesi", 0.75f, sum30, 1e-4f);
        NearEq("240 FPS: toplam ayni", 0.75f, sum240, 1e-4f);

        // Hitstop: olcekli zaman neredeyse durur, sonra hizla devam eder; toplam yine ayni.
        tr.Begin(4, 0f, 0.14f, 0.45f, false);
        float sum = 0f, t = 0f;
        for (int i = 0; i < 3; i++) { t += 1f / 60f; sum += tr.Advance(t); }
        for (int i = 0; i < 40; i++) { t += 0.0007f; sum += tr.Advance(t); } // dunya duraklamasi (x0.04)
        for (int i = 0; i < 10; i++) { t += 1f / 60f; sum += tr.Advance(t); }
        NearEq("hitstop araya girse de toplam 0.45", 0.45f, sum, 1e-4f);

        // Tek buyuk kare (takilma): kalan tamami tek seferde, fazlasi yok.
        tr.Begin(5, 0f, 0.1f, 0.5f, false);
        NearEq("takilan kare: tamami bir kerede", 0.5f, tr.Advance(1f), 1e-4f);
        NearEq("sonra 0", 0f, tr.Advance(1.1f));

        // Yavaslayan hamle: ilk yari daha hizli; tekdugen artar.
        Check("EaseOut ilk yaride yarisindan fazla", AttackMotionMath.EaseOut01(0.05f, 0.1f) > 0.5f);
        Check("EaseOut tekdugen", AttackMotionMath.EaseOut01(0.03f, 0.1f) < AttackMotionMath.EaseOut01(0.06f, 0.1f));
        NearEq("Dash dogrusal (yari surede yari mesafe)", 0.5f, AttackMotionMath.Linear01(0.11f, 0.22f));

        // Engelde durdurulan iz kalanini sonradan vermez (yakalama/isinlanma yok).
        tr.Begin(6, 0f, 0.2f, 1f, true);
        float partial = tr.Advance(0.05f);
        tr.Stop();
        NearEq("durdurulan iz sonra hareket vermez", 0f, tr.Advance(0.3f));
        Check("durmadan once yalniz kismi hareket", partial > 0f && partial < 0.5f);

        // Geri adim (negatif mesafe) isaretli verilir.
        tr.Begin(7, 0f, 0.1f, -0.35f, false);
        NearEq("geri adim toplam -0.35", -0.35f, RunTrack(tr, 0f, 0.2f, 1f / 60f), 1e-4f);
    }

    // ───────────────────────── V3-M4 ─────────────────────────
    private static void V3WeaponMotionProfiles()
    {
        WeaponMotionProfile sword = WeaponMotionArchetypes.Sword();
        NearEq("kilic adim 1: 0.45 ileri", 0.45f, sword.StepAt(0).distance);
        NearEq("kilic adim 2: 0.45 ileri", 0.45f, sword.StepAt(1).distance);
        NearEq("kilic adim 3: 0.75 ileri", 0.75f, sword.StepAt(2).distance);
        NearEq("adim sayisi asilirsa son eleman", 0.75f, sword.StepAt(9).distance);
        Check("kilic adimlari yanal degil", sword.StepAt(0).lateralDegrees == 0f && sword.StepAt(2).lateralDegrees == 0f);
        NearEq("kilic donus 540 derece/sn (kural)", 540f, sword.PrepTurnDegreesPerSecond(new ActionRules()));

        var all = new List<KeyValuePair<string, WeaponMotionProfile>>
        {
            new KeyValuePair<string, WeaponMotionProfile>("Kilic", sword),
            new KeyValuePair<string, WeaponMotionProfile>("Cift Hancer", WeaponMotionArchetypes.DualDaggers()),
            new KeyValuePair<string, WeaponMotionProfile>("Katana", WeaponMotionArchetypes.Katana()),
            new KeyValuePair<string, WeaponMotionProfile>("Buyuk Kilic", WeaponMotionArchetypes.Greatsword()),
            new KeyValuePair<string, WeaponMotionProfile>("Tirpan", WeaponMotionArchetypes.Scythe()),
            new KeyValuePair<string, WeaponMotionProfile>("Mizrak", WeaponMotionArchetypes.Spear()),
            new KeyValuePair<string, WeaponMotionProfile>("Savas Cekici", WeaponMotionArchetypes.WarHammer()),
            new KeyValuePair<string, WeaponMotionProfile>("Cift Kilic", WeaponMotionArchetypes.DualSwords()),
            new KeyValuePair<string, WeaponMotionProfile>("Iblis Eli", WeaponMotionArchetypes.DemonHand()),
        };
        foreach (var kv in all)
        {
            WeaponMotionProfile p = kv.Value;
            bool stepsOk = p.IsUsable;
            for (int i = 0; i < p.steps.Length; i++)
            {
                AttackStepProfile s = p.steps[i];
                stepsOk &= s.HasMotion && s.duration <= 0.25f && Math.Abs(s.distance) <= 1f && s.startAt01 >= 0f && s.startAt01 <= 1f;
            }
            Check(kv.Key + ": her adimin sinirli gercek yurumesi var (en cok 1 birim, 0.25 sn)", stepsOk);
            Check(kv.Key + ": Dash+saldiri hucum adimi ileri ve sinirli (en cok 1.6)",
                p.dashAttack.HasMotion && p.dashAttack.distance > 0f && p.dashAttack.distance <= 1.6f);
            Check(kv.Key + ": hazirlik donus carpani pozitif", p.prepTurnMultiplier > 0f);
            Check(kv.Key + ": her cagri yeni kopya", !ReferenceEquals(p.steps, ReprofileOf(kv.Key).steps));
        }

        WeaponMotionProfile gs = WeaponMotionArchetypes.Greatsword(), wh = WeaponMotionArchetypes.WarHammer();
        WeaponMotionProfile dg = WeaponMotionArchetypes.DualDaggers(), sc = WeaponMotionArchetypes.Scythe();
        WeaponMotionProfile sp = WeaponMotionArchetypes.Spear(), ka = WeaponMotionArchetypes.Katana();
        Check("Buyuk Kilic: agir ileri adim (kilictan uzun bitiris, yavas donus)",
            gs.StepAt(1).distance > sword.StepAt(2).distance && gs.prepTurnMultiplier < 1f);
        Check("Savas Cekici en yavas donus", wh.prepTurnMultiplier <= gs.prepTurnMultiplier);
        Check("Cift Hancer cevik: kilictan hizli donus, yan adimlar iki yone",
            dg.prepTurnMultiplier > 1f && dg.StepAt(0).lateralDegrees > 0f && dg.StepAt(1).lateralDegrees < 0f);
        Check("Cift Hancer: ozel geri adim (kontrollu geri cekilme saldirisi)", dg.StepAt(2).distance < 0f);
        Check("Cift Hancer: geri adim zinciri net ileri (geri kacis araci degil)",
            dg.StepAt(0).distance + dg.StepAt(1).distance + dg.StepAt(2).distance + dg.StepAt(3).distance > 0f);
        Check("Tirpan: yanal kavis iki yone (en az 30 derece)",
            sc.StepAt(0).lateralDegrees >= 30f && sc.StepAt(1).lateralDegrees <= -30f);
        Check("Mizrak: saplama (yanal yok) ve uzun hucum", sp.StepAt(0).lateralDegrees == 0f && sp.dashAttack.distance >= 1.4f);
        Check("Katana: yonlu (capraz) ilerleme ve en uzun hucum (kin cekisi)",
            ka.StepAt(0).lateralDegrees != 0f && ka.dashAttack.distance >= sp.dashAttack.distance);

        // Yanal yon: 90 derece = sola dik.
        AttackStepProfile lat = AttackStepProfile.Of(1f, 0.1f, 0f, 90f);
        lat.Direction(1f, 0f, out float lx, out float ly);
        Check("yanal 90 derece saldiri yonune dik (sol)", Math.Abs(lx) < 1e-4f && Math.Abs(ly - 1f) < 1e-4f);
        AttackStepProfile.Of(1f, 0.1f).Direction(0f, 2f, out lx, out ly);
        Check("yanal 0: saldiri yonu (birim)", Math.Abs(lx) < 1e-4f && Math.Abs(ly - 1f) < 1e-4f);
        Check("bos profil hareketsiz", !new WeaponMotionProfile().StepAt(0).HasMotion && !new WeaponMotionProfile().IsUsable);
        NearEq("donus carpani 0 ise 1 sayilir", 540f, new WeaponMotionProfile { prepTurnMultiplier = 0f }.PrepTurnDegreesPerSecond(new ActionRules()));
    }

    private static WeaponMotionProfile ReprofileOf(string name)
    {
        switch (name)
        {
            case "Cift Hancer": return WeaponMotionArchetypes.DualDaggers();
            case "Katana": return WeaponMotionArchetypes.Katana();
            case "Buyuk Kilic": return WeaponMotionArchetypes.Greatsword();
            case "Tirpan": return WeaponMotionArchetypes.Scythe();
            case "Mizrak": return WeaponMotionArchetypes.Spear();
            case "Savas Cekici": return WeaponMotionArchetypes.WarHammer();
            case "Cift Kilic": return WeaponMotionArchetypes.DualSwords();
            case "Iblis Eli": return WeaponMotionArchetypes.DemonHand();
            default: return WeaponMotionArchetypes.Sword();
        }
    }

    // ───────────────────────── V3-M5 ─────────────────────────
    private static void V3AimAssistLimits()
    {
        ActionRules r = new ActionRules();
        NearEq("hedef yok: taban", 0.45f, AttackMotionMath.AssistedDistance(0.45f, false, 0f, r));
        NearEq("hedef biraz disarida: gereken kadar", 0.6f, AttackMotionMath.AssistedDistance(0.45f, true, 0.6f, r));
        NearEq("hedef disarida: en cok taban + 0.35", 0.8f, AttackMotionMath.AssistedDistance(0.45f, true, 1.0f, r));
        NearEq("hedef cok uzakta (sinir + 0.5 otesi): taban (cekme yok)", 0.45f, AttackMotionMath.AssistedDistance(0.45f, true, 1.5f, r));
        NearEq("hedef icerde: tabanin %40'ina kisalir", 0.18f, AttackMotionMath.AssistedDistance(0.45f, true, -0.3f, r));
        NearEq("geri adim duzeltilmez", -0.35f, AttackMotionMath.AssistedDistance(-0.35f, true, 0.6f, r));
        Check("miknatisli adim asla taban + 0.35'i asmaz",
            AttackMotionMath.AssistedDistance(0.95f, true, 1.7f, r) <= 0.95f + r.attackStepAssistExtend + 1e-5f);
    }

    // ───────────────────────── V3-M6 ─────────────────────────
    private static void V3DashPhases()
    {
        ActionRules r = new ActionRules();
        AttackMotionMath.DashInvulnerability(10f, 0.22f, r.dashStartupSeconds, r.dashInvulnerabilitySecondsV3, r.dashExitMinSeconds,
            out float from, out float until);
        NearEq("dokunulmazlik baslangictan sonra (0.02)", 10.02f, from, 1e-4f);
        NearEq("dokunulmazlik 0.16 surer", 10.18f, until, 1e-4f);
        Check("cikis evresi: hareketin son 0.04 sn'si dokunulmaz degil", until < 10.22f - 0.03f);
        Eq("Dash baslangicinda temas Perfect degil (pencere disi)",
            ThreatOutcome.Dodged, ThreatLedger.DashContactOutcome(from, until, 10.01f));
        Eq("pencere icinde gercek temas: Perfect Dash", ThreatOutcome.LastMomentDodged, ThreatLedger.DashContactOutcome(from, until, 10.1f));
        Eq("cikista temas: Perfect degil", ThreatOutcome.Dodged, ThreatLedger.DashContactOutcome(from, until, 10.2f));

        // Insan formu (kisa Dash 0.176, form penceresi 0.2): uzatma hareket sonunu asmaz, toplanmaz.
        AttackMotionMath.DashInvulnerability(0f, 0.176f, 0.02f, 0.16f, 0f, out from, out until);
        float ext = AttackMotionMath.ExtendDashInvulnerability(from, until, 0.176f, 0f, 0.2f);
        NearEq("form uzatmasi hareket sonunda biter", 0.176f, ext, 1e-4f);
        NearEq("kisa istek pencereyi kisaltmaz", until, AttackMotionMath.ExtendDashInvulnerability(from, until, 0.176f, 0f, 0.05f), 1e-4f);
        float extPerk = AttackMotionMath.ExtendDashInvulnerability(0.02f, 0.18f, 0.22f, 0f, 0.16f + 0.1f);
        NearEq("perk uzatmasi (D12) baslangic evresini korur, hareket sonuna kadar", 0.22f, extPerk, 1e-4f);
        AttackMotionMath.DashInvulnerability(0f, 0.22f, 0.02f, 0.16f, 0.05f, out from, out until);
        NearEq("cikis payi verilirse hareket sonundan once biter", 0.17f, until, 1e-4f);
        AttackMotionMath.DashInvulnerability(0f, 0.01f, 0.02f, 0.16f, 0f, out from, out until);
        Check("hareket baslangictan kisaysa pencere bos", until <= from);

        // Dash Hareket seridinde: hazirlik = baslangic; Dash sirasinda Parry/saldiri birlesir, Dash ustune Dash beklenir.
        ActionResolver a = new ActionResolver(r);
        a.Begin(ActionSpec.Make(ActionKind.Dash, r.dashStartupSeconds, 0.2f, r.dashRecovery), a.Request(ActionKind.Dash, 0f), 0.65f, 0f);
        Eq("Dash baslangici Hareket seridinin hazirligi", ActionPhase.Windup, a.PhaseOf(ActionKind.Dash, 0.01f));
        Eq("Dash baslangicinda Parry birlesik", ActionContext.Combined, a.Evaluate(ActionKind.Parry, 0.01f).context);
        Eq("Dash baslangicinda saldiri birlesik (hucum adimi)", ActionKind.Dash, a.Evaluate(ActionKind.Attack, 0.01f).combinedWith);
        Eq("Dash ustune Dash tampona", ActionVerdict.Buffered, a.Evaluate(ActionKind.Dash, 0.1f).verdict);
    }

    // ───────────────────────── V3-M7 ─────────────────────────
    private static void V3CommitAndSteer()
    {
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        a.Begin(V3SwordStep(r, 0), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        float commit = a.Hand.CommitTime(r);
        NearEq("kilic taahhudu hazirligin %35'i", 0.11f * 0.35f, commit, 1e-4f);
        Check("Hazirlikta yon duzeltilebilir", PlayerMotionRules.CanSteerAttack(a, commit * 0.5f));
        Check("taahhutten sonra yon kilitli", !PlayerMotionRules.CanSteerAttack(a, commit + 0.001f));
        Check("darbede yon kilitli", !PlayerMotionRules.CanSteerAttack(a, 0.15f));

        // Hazirlikta donus 540 derece/sn: 0.0385 sn'de en cok ~20.8 derece.
        float maxDeg = r.attackTurnPrepDegreesPerSecond * commit;
        DefenseSector.Steer(1f, 0f, -1f, 0.0001f, maxDeg, out float x, out float y);
        float turned = DefenseSector.AngleBetween(1f, 0f, x, y);
        NearEq("Hazirlik boyunca donus siniri (180 derece geri donulemez)", maxDeg, turned, 0.05f);
        Check("arkaya aninda donus yok", turned < 30f);

        // Hazirlikta vazgecme: lane kesildi olayi taahhut oncesi (AttackCancelled kosulu), taahhutten sonra vazgecme yok.
        List<ActionEvent> ev = new List<ActionEvent>();
        ActionDecision dash = a.Request(ActionKind.Dash, commit * 0.5f);
        Check("Hazirlikta Dash ile vazgecilir", dash.Accepted && dash.cancels == ActionKind.Attack);
        a.Begin(ActionSpec.Make(ActionKind.Dash, 0.02f, 0.2f, 0.06f), dash, 0f, commit * 0.5f);
        a.Drain(ev);
        Check("vazgecilen saldiri taahhutten once kesildi olayi verir (AttackCancelled)",
            ev.Exists(e => e.kind == ActionKind.Attack && e.finished && e.cancelled && !e.interrupted));

        a = new ActionResolver(r);
        a.Begin(V3SwordStep(r, 0), a.Request(ActionKind.Attack, 0f), 0f, 0f);
        Eq("taahhutten sonra Dash vazgecirmez (tampona)", ActionVerdict.Buffered, a.Evaluate(ActionKind.Dash, commit + 0.01f).verdict);

        // Taahhutlu (agir) adim bastan taahhut: Hazirlik yok, yon donmez.
        a = new ActionResolver(r);
        ActionSpec heavy = V3SwordStep(r, 2); heavy.committedFromStart = true;
        a.Begin(heavy, a.Request(ActionKind.Attack, 0f), 0f, 0f);
        Check("taahhutlu adimda Hazirlik yok (bastan kilit)", !PlayerMotionRules.CanSteerAttack(a, 0.001f));
        Eq("taahhutlu adim bastan taahhutlu hareket", PlayerMoveState.Committed,
            PlayerMotionRules.MoveState(a, 0.001f, -1f, 0f, 1f, 0f, out float s0));
    }
}
