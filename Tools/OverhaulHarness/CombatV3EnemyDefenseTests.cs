using System;
using System.Collections.Generic;

// Combat V3 P4 "Dusman aktif savunmasi ve tepkiler": ritim okuma (AttackPressure; plan karari 1, zar yok, girdi okunmaz),
// arketip savunma secimi (blok / Parry / Perfect / siyrilma / zirhli karsilik), savunma yalniz serbest durumda ve on yaydan,
// hamleye ozgu Parry tepkisi (Perfect asla normalden zayif degil, akiskan/agir zincir normal Parry'de surer), vurusla kesilme
// kurali (taahhutten sonra hafif vurus irkiltmez, surekli sersemletme yok), arkaya donme gecikmesi, gercek erisim, cezalandirma
// hamlesi yalniz gorunur kilitte, dusman savunmasinin ceza profilleri ve darbe hissi girdileri.
public static partial class Program
{
    static void CombatV3EnemyDefenseGroups()
    {
        Group("V3-E0 P4 sayilari (plan bolum 3)", V3ENumbers);
        Group("V3-E1 Ritim okuma: tekduze tempo okunur", V3EPressureReads);
        Group("V3-E2 Ritim okuma: ritmi bozan okunmaz, yuk kalir (P10)", V3EPressureBreaks);
        Group("V3-E3 Savunma secimi ve kosullari", V3EDefenseChoice);
        Group("V3-E4 Hamleye ozgu Parry tepkisi", V3EParryReaction);
        Group("V3-E5 Vurusla kesilme", V3EFlinch);
        Group("V3-E6 Donus ve erisim", V3ETurnAndReach);
        Group("V3-E7 Cezalandirma ve tepkisel hamleler", V3EPunishMoves);
        Group("V3-E8 Kabul: spam okunur; cesitli spam okunmaz ama yukle karsilanir (P10)", V3EAcceptance);
        Group("V3-E9 Dusman savunmasinin cezasi ve hissi", V3EPunishAndImpact);
    }

    private static PlayerAttackSample V3ES(long root, float t, int key = 1, float dir = 0f, bool heavy = false, bool accent = false, bool dash = false)
    {
        return new PlayerAttackSample { rootId = root, time = t, moveKey = key, dirDeg = dir, heavy = heavy, accent = accent, dashAttack = dash };
    }

    // Duzenli spam: ayni hamle, ayni yon, 0.45 sn aralik, her saldiri isabet. Her gozlemden sonraki okunabilirlik.
    private static List<float> V3ESpam(AttackPressure p, int n, float interval = 0.45f, float t0 = 0f, long root0 = 1)
    {
        List<float> r = new List<float>();
        for (int i = 0; i < n; i++)
        {
            float t = t0 + i * interval;
            p.Observe(V3ES(root0 + i, t));
            r.Add(p.Readability(t));
            p.NoteHit(root0 + i);
        }
        return r;
    }

    // ───────────────────────── V3-E0 ─────────────────────────
    private static void V3ENumbers()
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        Check("Melee 0.80 yalniz blok", e.melee.blockThreshold == 0.80f && !EnemyDefenseProfiles.Allows(e.melee, EnemyDefenseKind.Parry));
        Check("Warden 0.55 blok, kalkan her zaman kalkik", e.warden.blockThreshold == 0.55f && EnemyDefenseChoice.GuardUp(e.warden, 0f));
        Check("Duelist Parry 0.55 / Perfect 0.82", e.duelist.parryThreshold == 0.55f && e.duelist.perfectThreshold == 0.82f);
        Check("elit Duelist 0.48 / 0.75", e.duelistElite.parryThreshold == 0.48f && e.duelistElite.perfectThreshold == 0.75f);
        Check("Assassin 0.60 siyrilma", e.assassin.slipThreshold == 0.60f && !EnemyDefenseProfiles.Allows(e.assassin, EnemyDefenseKind.Block));
        Check("Berserker 0.70 zirhli karsilik", e.berserker.armoredThreshold == 0.70f);
        EnemyDefenseProfile none = EnemyDefenseProfiles.For(e, EnemyArchetype.Caster, false);
        Check("profilsiz tur okumayla savunmaz", !EnemyDefenseProfiles.Allows(none, EnemyDefenseKind.Block)
            && !EnemyDefenseProfiles.Allows(none, EnemyDefenseKind.Parry) && !EnemyDefenseProfiles.Allows(none, EnemyDefenseKind.Slip));
        Check("elit profil secilir", EnemyDefenseProfiles.For(e, EnemyArchetype.Duelist, true).parryThreshold == 0.48f);
        ActionRules a = new ActionRules();
        Check("ceza: blok saldiri 0.35, digerleri acik", a.punishEnemyBlock.attack == 0.35f && a.punishEnemyBlock.parry == 0f && a.punishEnemyBlock.dash == 0f);
        Check("ceza: Parry 0.70 / 0.30 / 0.30 / 0.15", a.punishEnemyParry.attack == 0.70f && a.punishEnemyParry.parry == 0.30f
            && a.punishEnemyParry.guard == 0.30f && a.punishEnemyParry.dash == 0.15f);
        Check("ceza: Perfect 1.00 / 0.55 / 0.55 / 0.45, hareket x0.3", a.punishEnemyPerfectParry.attack == 1f && a.punishEnemyPerfectParry.parry == 0.55f
            && a.punishEnemyPerfectParry.dash == 0.45f && a.punishEnemyPerfectParry.moveScale == 0.3f);
        Check("Perfect kilitleri Parry'ninkinden kisa degil", a.punishEnemyPerfectParry.attack >= a.punishEnemyParry.attack
            && a.punishEnemyPerfectParry.parry >= a.punishEnemyParry.parry && a.punishEnemyPerfectParry.dash >= a.punishEnemyParry.dash);
        Check("V3 sayilari kural kumesinde (yeni alan)", new CombatCoreRules().enemy != null);
    }

    // ───────────────────────── V3-E1 ─────────────────────────
    private static void V3EPressureReads()
    {
        AttackPressure p = new AttackPressure();
        List<float> r = V3ESpam(p, 6);
        Check("tek ve iki gozlem okunmaz", r[0] == 0f && r[1] == 0f);
        Check("ucuncu gozlemde dusuk guven (< 0.55)", r[2] > 0f && r[2] < 0.55f, r[2].ToString("0.000"));
        Check("dorduncu gozlemde Parry esigi (>= 0.55, < 0.82)", r[3] >= 0.55f && r[3] < 0.82f, r[3].ToString("0.000"));
        Check("besinci gozlemde Perfect esigi (>= 0.82)", r[4] >= 0.82f, r[4].ToString("0.000"));
        Check("okuma tekduze spamde artar", r[2] < r[3] && r[3] < r[4]);
        Check("Melee 0.80 bes gozlemde gecilir, dortte gecilmez", r[3] < 0.80f && r[4] >= 0.80f);
        NearEq("guven: 3 gozlem 1/3", 1f / 3f, V3EConfidence(3));
        NearEq("guven: 5 gozlem tam", 1f, V3EConfidence(5));

        // Kombo dongusu (uc adim, farkli hamle sekilleri, finiser sonrasi uzun aralik) de bir ritimdir: periyot 3.
        AttackPressure c = new AttackPressure();
        float[] gaps = { 0.4f, 0.45f, 0.8f };
        float t = 0f;
        RhythmBreak anyBreak = RhythmBreak.None;
        float last = 0f;
        for (int i = 0; i < 7; i++)
        {
            if (i > 0) t += gaps[(i - 1) % 3];
            RhythmBreak b = c.Observe(V3ES(100 + i, t, 1 + i % 3));
            if (b != RhythmBreak.None) anyBreak = b;
            last = c.Readability(t);
            c.NoteHit(100 + i);
            if (i == 4) Check("kombo dongusu: ikinci turun ikinci adiminda Parry esigi", last >= 0.55f, last.ToString("0.000"));
        }
        Check("kombo dongusunun uzun araligi ritmi bozmaz", anyBreak == RhythmBreak.None, anyBreak.ToString());
        Check("tekrarlanan kombo dongusu Perfect esigine okunur", last >= 0.82f, last.ToString("0.000"));
        int period;
        Check("periyot 3 tanindi", c.Regularity(out period) > 0.9f && period == 3);

        // Isabet serisi: inmeyen saldiri seriyi koparir.
        AttackPressure h = new AttackPressure();
        h.Observe(V3ES(1, 0f)); h.NoteHit(1);
        h.Observe(V3ES(2, 0.45f)); h.NoteHit(2);
        Eq("iki isabet", 2, h.HitStreak);
        h.Observe(V3ES(3, 0.9f)); // isabet yok
        h.Observe(V3ES(4, 1.35f));
        Eq("inmeyen saldiri seriyi koparir", 0, h.HitStreak);
        h.NoteHit(4); h.NoteHit(4);
        Eq("ayni kokun ikinci isabeti sayilmaz", 1, h.HitStreak);
        int before = h.Count;
        h.Observe(V3ES(4, 1.5f));
        Eq("ayni kokun ikinci gozlemi yok sayilir", before, h.Count);
    }

    private static float V3EConfidence(int n)
    {
        AttackPressure p = new AttackPressure();
        for (int i = 0; i < n; i++) p.Observe(V3ES(i + 1, i * 0.45f));
        return p.Confidence();
    }

    // ───────────────────────── V3-E2 ─────────────────────────
    private static void V3EPressureBreaks()
    {
        AttackPressure p = new AttackPressure();
        V3ESpam(p, 5);
        float t = 4 * 0.45f;
        Check("bekleme okumayi dusurur (gozlemsiz de)", p.Readability(t + 1.4f) == 0f && p.Readability(t + 0.2f) > 0.8f);
        // P10: yuk ritimden bagimsiz: 1.4 sn beklemede okuma 0, yuk 0.35/sn soner (0.6 sn gecikmeden sonra; inceleme #6).
        NearEq("P10 bekleme: okuma 0, yuk 0.6 sn sonra 0.35/sn soner", 1f - 0.35f * 0.8f, p.Load(t + 1.4f));
        Eq("bekleyip gelen saldiri: ritim bozumu", RhythmBreak.Wait, p.Observe(V3ES(50, t + 1.5f)));
        Check("bekleme sonrasi okuma sifir", p.Count == 1 && p.Readability(t + 1.5f) == 0f);
        Check("P10 bekleme sonrasi gelen saldiri yuke yazar", p.Load(t + 1.5f) > 0.9f, p.Load(t + 1.5f).ToString("0.000"));

        p = new AttackPressure(); V3ESpam(p, 5);
        Eq("agir darbe ritmi bozar", RhythmBreak.Heavy, p.Observe(V3ES(60, t + 0.45f, 1, 0f, true)));
        Check("agir darbe sonrasi okuma yok", p.Readability(t + 0.45f) == 0f);
        Check("P10 agir darbe sonrasi yuk kalir (okuma duser, yuk kalir)", p.Load(t + 0.45f) >= 0.99f);
        p = new AttackPressure(); V3ESpam(p, 5);
        Eq("Vurgu ritmi bozar", RhythmBreak.Accent, p.Observe(V3ES(61, t + 0.45f, 1, 0f, false, true)));
        Check("P10 Vurgu sonrasi yuk kalir", p.Readability(t + 0.45f) == 0f && p.Load(t + 0.45f) >= 0.99f);
        p = new AttackPressure(); V3ESpam(p, 5);
        Eq("Dash+saldiri ritmi bozar", RhythmBreak.DashAttack, p.Observe(V3ES(62, t + 0.45f, 1, 0f, false, false, true)));
        Check("P10 Dash+saldiri sonrasi yuk kalir", p.Load(t + 0.45f) >= 0.99f);
        p = new AttackPressure(); V3ESpam(p, 5);
        Eq("yon degisimi ritmi bozar", RhythmBreak.DirectionChange, p.Observe(V3ES(63, t + 0.45f, 1, 80f)));
        Check("yon degisimi sonrasi yeni dizi", p.Count == 1);
        Check("P10 yon degisimi sonrasi yuk kalir", p.Load(t + 0.45f) >= 0.99f);
        p = new AttackPressure(); V3ESpam(p, 5);
        Eq("kurulmus tempodan sapma ritmi bozar", RhythmBreak.TempoChange, p.Observe(V3ES(64, t + 0.9f)));
        Check("tempo bozumu zaman capasini tutar", p.Count == 2 && p.Readability(t + 0.9f) == 0f);
        Check("P10 tempo bozumu yuku sifirlamaz", p.Load(t + 0.9f) >= 0.99f);
        p = new AttackPressure(); V3ESpam(p, 5);
        Eq("kurulmus kalibi bozan hamle ritmi bozar", RhythmBreak.PatternBroken, p.Observe(V3ES(65, t + 0.45f, 9)));
        Check("P10 kalip bozumu yuku sifirlamaz", p.Load(t + 0.45f) >= 0.99f);
        p = new AttackPressure(); V3ESpam(p, 2);
        Eq("kurulmamis ritimde farkli aralik bozum degil", RhythmBreak.None, p.Observe(V3ES(66, 0.45f + 0.9f)));

        p = new AttackPressure(); V3ESpam(p, 5);
        p.NotePlayerDefense();
        Check("araya savunma okumayi sifirlar", p.Count == 0 && p.Readability(t) == 0f && p.LastBreak == RhythmBreak.PlayerDefended);
        Check("P10 baska dusmana savunma bu dusmanin yukunu degistirmez", p.Load(t) >= 0.99f);
        p.NotePlayerDefense(t, true);
        NearEq("P10 bu dusmanin saldirisini basariyla savunmak yuku yariya indirir", 0.5f, p.Load(t));
        p = new AttackPressure(); V3ESpam(p, 5);
        p.NoteDefended(t);
        Check("dusman savununca okuma kismen sifirlanir (son 2 gozlem)", p.Count == 2 && p.Readability(t) == 0f && p.HitStreak == 0);
        NearEq("P10 dusman savununca yuk 0.35 duser", 0.65f, p.Load(t));
        p.Observe(V3ES(70, t + 0.45f));
        Check("savunmadan sonra hemen yeniden esik yok", p.Readability(t + 0.45f) < 0.55f);

        // Cesitli oyuncu: duzensiz araliklar, farkli hamle ve yonler: Duelist esigi asla gecilmez.
        AttackPressure v = new AttackPressure();
        float[] times = { 0f, 0.3f, 1.0f, 1.45f, 2.35f, 2.7f, 3.3f, 4.2f, 4.5f, 5.3f };
        int[] keys = { 1, 2, 1, 3, 2, 2, 1, 3, 1, 2 };
        float[] dirs = { 0f, 30f, -25f, 10f, 40f, -10f, 20f, -35f, 5f, 30f };
        float max = 0f;
        for (int i = 0; i < times.Length; i++)
        {
            v.Observe(V3ES(200 + i, times[i], keys[i], dirs[i]));
            max = Math.Max(max, v.Readability(times[i]));
            v.NoteHit(200 + i);
        }
        Check("cesitli tempo/hamle/yon Parry esigine okunmaz", max < 0.55f, max.ToString("0.000"));
        // P10 (kullanici duzeltmesi): ayni cesitli oyuncu okunmaz ama dovdukce yuk birikir: savunma kapanmaz.
        Check("P10 cesitli spam yuk biriktirir (Duelist Parry yuk esigi 0.85)", v.Load(times[times.Length - 1]) >= 0.85f,
            v.Load(times[times.Length - 1]).ToString("0.000"));
    }

    // ───────────────────────── V3-E3 ─────────────────────────
    private static void V3EDefenseChoice()
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        Eq("Duelist 0.6 Parry", EnemyDefenseKind.Parry, EnemyDefenseChoice.Choose(e.duelist, 0.6f, true, true, true, true));
        Eq("Duelist 0.9 Perfect", EnemyDefenseKind.PerfectParry, EnemyDefenseChoice.Choose(e.duelist, 0.9f, true, true, true, true));
        Eq("Duelist 0.5 savunmaz", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.duelist, 0.5f, true, true, true, true));
        Eq("kirik gardla Parry yok", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.duelist, 0.95f, true, true, false, true));
        Eq("kendi saldirisindaki dusman savunmaz", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.duelist, 0.95f, false, true, true, true));
        Eq("Melee 0.85 blok", EnemyDefenseKind.Block, EnemyDefenseChoice.Choose(e.melee, 0.85f, true, true, true, true));
        Eq("Melee gardsiz bloklayamaz", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.melee, 0.85f, true, false, true, true));
        Eq("Melee 0.79 bloklamaz", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.melee, 0.79f, true, true, true, true));
        Eq("Assassin 0.65 siyrilir", EnemyDefenseKind.Slip, EnemyDefenseChoice.Choose(e.assassin, 0.65f, true, false, true, true));
        Eq("Assassin hamle baslatamazsa siyrilmaz", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.assassin, 0.65f, true, false, true, false));
        Eq("Berserker 0.72 zirhli karsilik", EnemyDefenseKind.ArmoredCounter, EnemyDefenseChoice.Choose(e.berserker, 0.72f, true, false, true, true));
        Eq("profilsiz tur 1.0'da bile savunmaz", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.fallback, 1f, true, true, true, true));

        Check("Duelist pasif gardi baski fark edince", !EnemyDefenseChoice.GuardUp(e.duelist, 0.2f) && EnemyDefenseChoice.GuardUp(e.duelist, 0.35f));
        Check("Melee pasif gard yok", !EnemyDefenseChoice.GuardUp(e.melee, 1f));

        Check("gozlemde savunabilir", EnemyDefenseChoice.CanAct(EnemyBrainState.Observe, false, true, false));
        Check("konumlanmada savunabilir", EnemyDefenseChoice.CanAct(EnemyBrainState.Position, false, true, false));
        Check("kendi saldirisinin hazirliginda sebepsiz savunma yok", !EnemyDefenseChoice.CanAct(EnemyBrainState.Prepare, false, true, false));
        Check("gard durusunda savunabilir", EnemyDefenseChoice.CanAct(EnemyBrainState.Prepare, true, false, false)
            && EnemyDefenseChoice.CanAct(EnemyBrainState.Commit, true, false, true));
        Check("gardli hazirlikli saldiri taahhutten once savunur, sonra savunmaz",
            EnemyDefenseChoice.CanAct(EnemyBrainState.Prepare, true, true, false) && !EnemyDefenseChoice.CanAct(EnemyBrainState.Prepare, true, true, true));
        Check("taahhut / toparlanma / sendeleme savunmaz", !EnemyDefenseChoice.CanAct(EnemyBrainState.Commit, true, true, true)
            && !EnemyDefenseChoice.CanAct(EnemyBrainState.Recover, false, true, false) && !EnemyDefenseChoice.CanAct(EnemyBrainState.Staggered, false, true, false)
            && !EnemyDefenseChoice.CanAct(EnemyBrainState.Broken, false, true, false));

        // On yay: dusman +x'e bakiyor; oyuncu onde (vurus yonu -x) karsilanir, arkada (vurus yonu +x) karsilanmaz.
        Check("ondeki saldiri karsilanir", EnemyDefenseChoice.FromFront(1f, 0f, -1f, 0f, 70f));
        Check("arkadan saldiri karsilanmaz", !EnemyDefenseChoice.FromFront(1f, 0f, 1f, 0f, 70f));
        Check("yandan saldiri karsilanmaz", !EnemyDefenseChoice.FromFront(1f, 0f, 0f, -1f, 70f));

        Check("nisan yonundeki dusman gozler", StrikeObservation.Aimed(0f, 0f, 1f, 0f, 1.8f, 100f, 1.5f, 0.3f, 25f, 1f));
        Check("arkadaki dusman gozlemez (girdi okunmaz, yalniz yonelen saldiri)", !StrikeObservation.Aimed(0f, 0f, 1f, 0f, 1.8f, 100f, -1.5f, 0f, 25f, 1f));
        Check("uzaktaki dusman gozlemez", !StrikeObservation.Aimed(0f, 0f, 1f, 0f, 1.8f, 100f, 4f, 0f, 25f, 1f));
    }

    // ───────────────────────── V3-E4 ─────────────────────────
    private static void V3EParryReaction()
    {
        ActionRules r = new ActionRules();
        EnemyDefenseRules e = new EnemyDefenseRules();
        EnemyParryReactionPlan n = EnemyParryReactionRules.Plan(null, DefenseOutcomeClass.Normal, r, 0.45f, e.melee);
        EnemyParryReactionPlan pf = EnemyParryReactionRules.Plan(null, DefenseOutcomeClass.Perfect, r, 0.45f, e.melee);
        Check("varsayilan normal Parry keser + gard baskisi", n.interrupt && NearlyV3E(n.stunSeconds, 0.45f) && n.guardDamage == r.parryGuardDamageNormal);
        Check("varsayilan Perfect daha uzun ve daha agir", pf.interrupt && pf.stunSeconds > n.stunSeconds && pf.guardDamage == r.parryGuardDamagePerfect);
        Check("karar gecikmesi (anlik yeniden saldiri yok)", n.decisionDelay == e.melee.parryDecisionDelay && pf.decisionDelay >= n.decisionDelay && n.decisionDelay > 0f);
        Eq("bosa Parry tepki uretmez", 0f, EnemyParryReactionRules.Plan(null, DefenseOutcomeClass.Whiff, r, 0.45f, e.melee).guardDamage);

        List<AttackDefinition> bz = EnemyMoveLibrary.Berserker();
        AttackDefinition c1 = bz.Find(m => m.id == "chain1");
        EnemyParryReactionPlan bn = EnemyParryReactionRules.Plan(c1, DefenseOutcomeClass.Normal, r, 0.45f, e.berserker);
        EnemyParryReactionPlan bp = EnemyParryReactionRules.Plan(c1, DefenseOutcomeClass.Perfect, r, 0.45f, e.berserker);
        Check("Berserker zinciri normal Parry'de surer (gard baskisi, zayiflar)", !bn.interrupt && bn.weakenChain && bn.guardDamage > 0f
            && bn.reaction == ParryReactionClass.ContinueWithGuardDamage);
        Check("Berserker zinciri Perfect'te kesilir", bp.interrupt && bp.stunSeconds >= 0.9f && bp.guardDamage >= bn.guardDamage);
        AttackDefinition dbl = EnemyMoveLibrary.Duelist().Find(m => m.id == "double");
        Check("Duelist akiskan ikilisi normal Parry'de surer", !EnemyParryReactionRules.Plan(dbl, DefenseOutcomeClass.Normal, r, 0.45f, e.duelist).interrupt
            && EnemyParryReactionRules.Plan(dbl, DefenseOutcomeClass.Perfect, r, 0.45f, e.duelist).interrupt);
        AttackDefinition slash = EnemyMoveLibrary.Melee().Find(m => m.id == "slash");
        EnemyParryReactionPlan sn = EnemyParryReactionRules.Plan(slash, DefenseOutcomeClass.Normal, r, 0.45f, e.melee);
        Check("hamleye ozgu sure ve gard hasari", NearlyV3E(sn.stunSeconds, 0.55f) && sn.guardDamage == 25f);

        // Perfect hicbir zaman normalden zayif degildir: butun kutuphane hamleleri.
        bool never = true;
        string bad = "";
        foreach (EnemyArchetype a in (EnemyArchetype[])Enum.GetValues(typeof(EnemyArchetype)))
            foreach (AttackDefinition m in EnemyMoveLibrary.For(a))
            {
                if (!m.IsAttack) continue;
                EnemyDefenseProfile prof = EnemyDefenseProfiles.For(e, a, false);
                EnemyParryReactionPlan x = EnemyParryReactionRules.Plan(m, DefenseOutcomeClass.Normal, r, 0.45f, prof);
                EnemyParryReactionPlan y = EnemyParryReactionRules.Plan(m, DefenseOutcomeClass.Perfect, r, 0.45f, prof);
                bool ok = y.guardDamage >= x.guardDamage && (!x.interrupt || y.interrupt) && y.decisionDelay >= x.decisionDelay
                          && (!x.interrupt || y.stunSeconds >= x.stunSeconds);
                if (!ok) { never = false; bad += a + "/" + m.id + " "; }
            }
        Check("Perfect hicbir hamlede normalden zayif degil", never, bad);

        AttackDefinition onlyPerfect = new AttackDefinition { id = "x", chainSurvivesPerfect = true };
        Check("Perfect'e dayanan zincir normal Parry'ye de dayanir", !EnemyParryReactionRules.Plan(onlyPerfect, DefenseOutcomeClass.Normal, r, 0.45f, e.melee).interrupt);
        AttackDefinition weird = new AttackDefinition { id = "w", parriedRecovery = 1.2f, perfectParriedRecovery = 0.3f, parryGuardDamage = 40f, perfectParryGuardDamage = 10f };
        EnemyParryReactionPlan wn = EnemyParryReactionRules.Plan(weird, DefenseOutcomeClass.Normal, r, 0.45f, e.melee);
        EnemyParryReactionPlan wp = EnemyParryReactionRules.Plan(weird, DefenseOutcomeClass.Perfect, r, 0.45f, e.melee);
        Check("hatali veride bile Perfect alt siniri normal", wp.stunSeconds >= wn.stunSeconds && wp.guardDamage >= wn.guardDamage);
        Check("hatali veri Validate'te yakalanir", AttackDefinition.Validate(weird, 0.22f, 0.35f).Count >= 2);
        Check("Perfect'e dayanip normalde kesilen veri yakalanir", AttackDefinition.Validate(new AttackDefinition { id = "q", chainSurvivesPerfect = true }, 0.22f, 0.35f).Count > 0);

        EnemyParryReactionPlan broke = EnemyParryReactionRules.OnBreak(bn, 0.45f, e.berserker.parryDecisionDelay);
        Check("gard/denge kirilinca zincir her zaman kesilir", broke.interrupt && !broke.weakenChain && broke.stunSeconds >= 0.45f && broke.decisionDelay > 0f);
        Check("kesen plan kirilmada degismez", EnemyParryReactionRules.OnBreak(bp, 0.1f, 0f).stunSeconds == bp.stunSeconds);
    }

    private static bool NearlyV3E(float a, float b) { return Math.Abs(a - b) < 1e-3f; }

    // ───────────────────────── V3-E5 ─────────────────────────
    private static void V3EFlinch()
    {
        const float imm = 0.9f;
        float never = float.NegativeInfinity;
        Check("serbest dusman ilk hafif vurusta irkilir", EnemyFlinchRules.Allows(EnemyBrainState.Observe, false, false, false, false, 5f, never, imm));
        Check("bagisiklikta hafif vurus irkiltmez (surekli sersemletme yok)", !EnemyFlinchRules.Allows(EnemyBrainState.Observe, false, false, false, false, 5.5f, 5f, imm));
        Check("bagisiklik bitince yine irkilir", EnemyFlinchRules.Allows(EnemyBrainState.Position, false, false, false, false, 6f, 5f, imm));
        Check("taahhutten once hazirlik kesilebilir", EnemyFlinchRules.Allows(EnemyBrainState.Prepare, false, false, false, false, 5f, never, imm));
        Check("taahhutten sonra hafif vurus irkiltmez", !EnemyFlinchRules.Allows(EnemyBrainState.Prepare, true, false, false, false, 5f, never, imm)
            && !EnemyFlinchRules.Allows(EnemyBrainState.Commit, true, false, false, false, 5f, never, imm));
        Check("taahhutte agir vurus keser", EnemyFlinchRules.Allows(EnemyBrainState.Commit, true, false, false, true, 5f, never, imm));
        Check("super zirh taahhutte agir vurusa da dayanir", !EnemyFlinchRules.Allows(EnemyBrainState.Commit, true, true, false, true, 5f, never, imm));
        Check("agir vurus bagisikligi asar", EnemyFlinchRules.Allows(EnemyBrainState.Observe, false, false, false, true, 5.2f, 5f, imm));
        Check("zirhli hazirlik agir vurusta da irkilmez", !EnemyFlinchRules.Allows(EnemyBrainState.Prepare, false, false, true, true, 5f, never, imm));
        Check("toparlanma acik", EnemyFlinchRules.Allows(EnemyBrainState.Recover, true, false, false, false, 5f, never, imm));
        Check("olu dusman irkilmez", !EnemyFlinchRules.Allows(EnemyBrainState.Dead, false, false, false, true, 5f, never, imm));
        Eq("bagisiklik verisi", 0.9f, new EnemyDefenseRules().flinchImmunitySeconds);
    }

    // ───────────────────────── V3-E6 ─────────────────────────
    private static void V3ETurnAndReach()
    {
        float since = -1f;
        Check("onundeki hedefe hemen doner", EnemyTurnRules.CanTurn(30f, 120f, 0.35f, 1f, ref since) && since < 0f);
        Check("arkaya gecen hedefe aninda donmez", !EnemyTurnRules.CanTurn(160f, 120f, 0.35f, 2f, ref since));
        Check("gecikme dolmadan donmez", !EnemyTurnRules.CanTurn(160f, 120f, 0.35f, 2.2f, ref since));
        Check("gecikme dolunca doner", EnemyTurnRules.CanTurn(160f, 120f, 0.35f, 2.36f, ref since));
        float s2 = -1f;
        Check("gecikmesiz profil arkaya da hemen doner", EnemyTurnRules.CanTurn(170f, 120f, 0f, 1f, ref s2));
        EnemyDefenseRules e = new EnemyDefenseRules();
        Check("Warden kalkani yavas doner ve arkaya gecikir", e.warden.turnDegreesPerSecond <= 130f && e.warden.behindTurnDelay > 0f
            && e.warden.recoverTurnDegreesPerSecond < e.warden.turnDegreesPerSecond);
        Check("toparlanmada yavas donus (arketipler)", e.melee.recoverTurnDegreesPerSecond < e.melee.turnDegreesPerSecond
            && e.duelist.recoverTurnDegreesPerSecond < e.duelist.turnDegreesPerSecond && e.assassin.recoverTurnDegreesPerSecond < e.assassin.turnDegreesPerSecond);

        List<AttackDefinition> melee = EnemyMoveLibrary.Melee();
        AttackDefinition slash = melee.Find(m => m.id == "slash");
        Check("kesik erisiminin otesinden baslamaz", EnemyReachRules.ClampToReach(slash, e) && NearlyV3E(slash.maxRange, 2.2f * e.strikeRangeOfReach));
        AttackDefinition lunge = melee.Find(m => m.id == "lunge");
        EnemyReachRules.ClampToReach(lunge, e);
        Check("uzun erisim yalniz uyarili atilmada (erisim + atilma)", NearlyV3E(lunge.maxRange, 1.6f * e.strikeRangeOfReach + 1.6f) && lunge.maxRange > slash.maxRange);
        AttackDefinition back = melee.Find(m => m.id == "slash_back");
        float before = back.maxRange;
        Check("zincir devami degismez", !EnemyReachRules.ClampToReach(back, e) && back.maxRange == before);
        AttackDefinition bolt = EnemyMoveLibrary.Caster().Find(m => m.id == "bolt");
        Check("mermi degismez", !EnemyReachRules.ClampToReach(bolt, e));
        AttackDefinition slam = EnemyMoveLibrary.Colossus().Find(m => m.id == "ground_slam");
        Check("alan saldirisi degismez", !EnemyReachRules.ClampToReach(slam, e));
        AttackDefinition guard = EnemyMoveLibrary.Duelist().Find(m => m.id == "guard");
        Check("saldiri olmayan hamle degismez", !EnemyReachRules.ClampToReach(guard, e));
        AttackDefinition tight = new AttackDefinition { id = "t", reach = 1f, minRange = 1.5f, maxRange = 3f };
        EnemyReachRules.ClampToReach(tight, e);
        Check("menzil ters donmez", tight.maxRange >= tight.minRange);
    }

    // ───────────────────────── V3-E7 ─────────────────────────
    private static void V3EPunishMoves()
    {
        foreach (EnemyArchetype a in new[] { EnemyArchetype.Melee, EnemyArchetype.Duelist, EnemyArchetype.Warden, EnemyArchetype.Assassin, EnemyArchetype.Berserker })
        {
            List<AttackDefinition> l = EnemyMoveLibrary.For(a);
            AttackDefinition p = l.Find(m => m.Has(AttackTag.Punish));
            Check(a + " cezalandirma hamlesi var ve saldiri", p != null && p.IsAttack && p.threatCost > 0);
        }
        List<AttackDefinition> duelist = EnemyMoveLibrary.Duelist();
        BrainContext c = Ctx(1.6f, EnemyIntelligence.Veteran, 4);
        Check("gorunur kilit yokken cezalandirma secilmez", Count(Histogram(duelist, c), "riposte") == 0);
        c.playerPunishLocked = true;
        int hits = Count(Histogram(duelist, c), "riposte");
        Check("oyuncu gorunur kilitteyken cezalandirma one cikar", hits > 100, hits.ToString());
        Check("cezalandirma da butceye tabidir", !UtilityBrain.IsValid(duelist.Find(m => m.id == "riposte"), new BrainContext
        {
            distance = 1.6f, lineOfSight = true, intelligence = EnemyIntelligence.Veteran, budgetAvailable = 0, playerPunishLocked = true
        }, null));

        List<AttackDefinition> assassin = EnemyMoveLibrary.Assassin();
        AttackDefinition slip = assassin.Find(m => m.id == "smoke_sidestep");
        Check("siyrilma tepkisel, saldiri degil, maliyet 0", slip.Has(AttackTag.Reactive) && !slip.IsAttack && slip.threatCost == 0
            && slip.defenseKind == (int)EnemyDefenseKind.Slip && slip.lungeDistance > 1.5f);
        BrainContext ac = Ctx(1.5f, EnemyIntelligence.Master, 4);
        ac.playerAttacking = true; ac.playerPunishLocked = true; ac.attackPressure = 1f;
        Check("tepkisel hamle puanlamayla hic secilmez", Count(Histogram(assassin, ac), "smoke_sidestep") == 0);
        List<AttackDefinition> bz = EnemyMoveLibrary.Berserker();
        AttackDefinition armored = bz.Find(m => m.id == "armored_counter");
        Check("zirhli karsilik tepkisel saldiri, zirhli hazirlik", armored.Has(AttackTag.Reactive) && armored.IsAttack && armored.armorDuringWindup
            && armored.defenseKind == (int)EnemyDefenseKind.ArmoredCounter && armored.windup >= 0.35f);
        Check("zirhli karsilik de puanlamayla secilmez", !UtilityBrain.IsValid(armored, ac, null));

        // Baski: AntiAggression gard hamlesinin puani okumayla artar (zar degil).
        AttackDefinition guard = duelist.Find(m => m.id == "guard");
        BrainContext lo = Ctx(1.5f, EnemyIntelligence.Veteran, 4);
        BrainContext hi = lo; hi.attackPressure = 1f;
        Check("yuksek baski gard/karsilik puanini arttirir", UtilityBrain.Score(guard, hi) > UtilityBrain.Score(guard, lo) * 2f);
        Check("baski siradan saldiriyi etkilemez", NearlyV3E(UtilityBrain.Score(duelist.Find(m => m.id == "h_slash"), hi),
            UtilityBrain.Score(duelist.Find(m => m.id == "h_slash"), lo)));

        Check("cezalandirma saldiri olmali (Validate)", AttackDefinition.Validate(new AttackDefinition
        {
            id = "p", tags = AttackTag.Punish | AttackTag.NonAttack, threatCost = 0, windup = 0.5f
        }, 0.22f, 0.35f).Count > 0);
        Check("tepkisel hamle savunma turu tasir (Validate)", AttackDefinition.Validate(new AttackDefinition
        {
            id = "r", tags = AttackTag.Reactive | AttackTag.NonAttack, threatCost = 0, windup = 0.1f
        }, 0.22f, 0.35f).Count > 0);

        Check("Warden itisi kalkanla (acikca isaretli gardli hazirlik)", EnemyMoveLibrary.Warden().Find(m => m.id == "shove").guardDuringWindup);
        Check("Berserker zincir adimlari normal Parry'ye dayanir, son darbe parry'lenmez",
            bz.Find(m => m.id == "chain1").chainSurvivesParry && bz.Find(m => m.id == "chain2").chainSurvivesParry
            && !bz.Find(m => m.id == "chain3").parryable);
    }

    // ───────────────────────── V3-E8 ─────────────────────────
    // EnemyBrain'in akisinin saf modeli (V3PSimulate, CombatV3PressureLoadTests): gozlem -> okuma + yuk -> (taze ise) gorunur
    // durus; durus gorunurken gelen SONRAKI saldiri karsilanir. Durusu ilk gosteren saldiri karsilanmaz. P10: ritmi bozan
    // oyuncu okunmaz (Perfect yok) ama yuk kalir: savunma kapanmaz.
    private static int V3ESimulate(EnemyDefenseProfile prof, float[] times, int[] keys, bool[] heavy, out int firstDefendedAt, out EnemyDefenseKind firstKind)
    {
        V3PAtk[] atks = new V3PAtk[times.Length];
        for (int i = 0; i < times.Length; i++)
            atks[i] = new V3PAtk { t = times[i], key = keys[i % keys.Length], heavy = heavy != null && heavy[i % heavy.Length] };
        V3PSimResult r = V3PSimulate(prof, atks);
        firstDefendedAt = r.firstAt;
        firstKind = r.firstKind;
        return r.defended;
    }

    private static void V3EAcceptance()
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        float[] spam = new float[10];
        for (int i = 0; i < spam.Length; i++) spam[i] = i * 0.45f;
        int at; EnemyDefenseKind kind;
        int d = V3ESimulate(e.duelist, spam, new[] { 1 }, null, out at, out kind);
        Check("Duelist sol tik spamini okur ve karsilar", d >= 1, d.ToString());
        Check("savunma onceden gorunur: ilk karsilanan, durusun gorundugu saldiridan sonra", at >= 4, at.ToString());
        Check("tekduze spam Perfect Parry'ye acik", kind == EnemyDefenseKind.PerfectParry, kind.ToString());
        int dm = V3ESimulate(e.melee, spam, new[] { 1 }, null, out at, out kind);
        // P10: Melee 0.80 yuk esigini araliksiz dorduncu vurusta gecer (durus), besinci vurus bloklanir.
        Check("Melee spami karsilar (blok, dorduncu vurustan sonra)", dm >= 1 && kind == EnemyDefenseKind.Block && at == 4, dm + "@" + at);

        // P10 (kullanici duzeltmesi): ritmi bozan oyuncu okunmaz (Perfect yok) ama yuk kalir: savunma kapanmaz.
        bool[] everyThirdHeavy = { false, false, true };
        V3PAtk[] mixed = new V3PAtk[spam.Length];
        for (int i = 0; i < spam.Length; i++) mixed[i] = new V3PAtk { t = spam[i], key = 1, heavy = everyThirdHeavy[i % 3] };
        V3PSimResult dh = V3PSimulate(e.duelist, mixed);
        Check("agir darbeyle ritmi bozan oyuncu da karsilanir (yuk Parry'si)", dh.defended >= 1 && dh.parries >= 1, dh.defended.ToString());
        Eq("agir darbeyle ritmi bozan oyuncu Perfect Parry yemez (okuma duser)", 0, dh.perfects);
        Check("agir darbe kendisi karsilanmaz (gard kirmanin yolu)", !dh.defendedHeavyByStance);
        // Bekleyerek ritmi bozan oyuncu (uclu seri + 1.5 sn bekleme): kisa bekleme okumayi siler, yuku yalniz azaltir.
        float[] waits = { 0f, 0.45f, 0.9f, 2.4f, 2.85f, 3.3f, 4.8f, 5.25f, 5.7f };
        int dw = V3ESimulate(e.duelist, waits, new[] { 1 }, null, out at, out kind);
        Check("kisa beklemeli seri: Duelist yine de karsilar ama Perfect yok", dw >= 1 && kind == EnemyDefenseKind.Parry, dw + " " + kind);
        int ww = V3ESimulate(e.warden, waits, new[] { 1 }, null, out at, out kind);
        Check("Warden kisa beklemeli seriye de blok verir (yuk)", ww >= 1 && kind == EnemyDefenseKind.Block, ww.ToString());
        Check("Warden spami okur", V3ESimulate(e.warden, spam, new[] { 1 }, null, out at, out kind) >= 1 && kind == EnemyDefenseKind.Block);
        // Gercek bekleme (uclu seri + 4 sn): yuk soner, durus suresi dolar: vur-kac acik kalir.
        float[] longWaits = { 0f, 0.45f, 0.9f, 4.9f, 5.35f, 5.8f, 9.8f, 10.25f, 10.7f };
        Eq("uzun beklemeli vur-kac Duelist'e karsilanmaz", 0, V3ESimulate(e.duelist, longWaits, new[] { 1 }, null, out at, out kind));
        Eq("uzun beklemeli vur-kac Melee'ye karsilanmaz", 0, V3ESimulate(e.melee, longWaits, new[] { 1 }, null, out at, out kind));
        Eq("uzun beklemeli vur-kac Warden'a karsilanmaz (durus gorunur, sure dolar)", 0, V3ESimulate(e.warden, longWaits, new[] { 1 }, null, out at, out kind));
    }

    // ───────────────────────── V3-E9 ─────────────────────────
    private static void V3EPunishAndImpact()
    {
        ActionRules r = new ActionRules();
        ActionResolver a = new ActionResolver(r);
        a.ApplyPunish(r.punishEnemyBlock, 0f, 0f, 5);
        Check("blok: saldiri kilitli, Dash ve Parry acik", a.IsLocked(ActionKind.Attack, 0.2f) && !a.IsLocked(ActionKind.Dash, 0.01f)
            && !a.IsLocked(ActionKind.Parry, 0.01f) && !a.IsLocked(ActionKind.Attack, 0.36f));
        a = new ActionResolver(r);
        a.Interrupt(0f, r.punishEnemyParry, 0f, 6);
        Check("Parry: Dash once, saldiri sonra acilir", !a.IsLocked(ActionKind.Dash, 0.16f) && a.IsLocked(ActionKind.Attack, 0.5f)
            && !a.IsLocked(ActionKind.Attack, 0.71f));
        Check("kilit cezalandirma sinifi (gorunur kilit)", a.LockOf(ActionKind.Attack, 0.1f).lockClass == ActionLockClass.Punish);
        a = new ActionResolver(r);
        a.Interrupt(0f, r.punishEnemyPerfectParry, 0f, 7);
        Check("Perfect: hareket x0.3 ve agir kilit", NearlyV3E(a.MoveScaleAt(0.2f), 0.3f) && a.IsLocked(ActionKind.Attack, 0.95f)
            && a.IsLocked(ActionKind.Dash, 0.4f) && !a.IsLocked(ActionKind.Dash, 0.46f));
        Check("dusman savunmasi oyuncunun hata bandinda (odul yok)", CombatFact.IsAttackPunished(CombatFactKind.AttackBlocked)
            && !CombatFact.IsDefenseSuccess(CombatFactKind.AttackParriedByEnemy) && !CombatFact.IsDefenseSuccess(CombatFactKind.AttackPerfectParriedByEnemy));

        ImpactInput b = new ImpactInput { weaponWeight = 1f, counterMultiplier = 1f };
        ImpactInput p = b, pf = b;
        Check("blok darbe girdisi", ImpactFacts.Relevant(CombatFactKind.AttackBlocked) && ImpactFacts.Merge(ref b, CombatFactKind.AttackBlocked) && b.enemyBlocked);
        Check("Parry darbe girdisi", ImpactFacts.Merge(ref p, CombatFactKind.AttackParriedByEnemy) && p.enemyParried);
        Check("Perfect darbe girdisi", ImpactFacts.Merge(ref pf, CombatFactKind.AttackPerfectParriedByEnemy) && pf.enemyPerfectParried);
        ImpactRules ir = new ImpactRules();
        ImpactPlan pb = ImpactMath.Plan(ir, b), pp = ImpactMath.Plan(ir, p), ppf = ImpactMath.Plan(ir, pf);
        Check("Perfect > Parry > blok", ppf.cls > pp.cls && pp.cls > pb.cls && ppf.hitstopSeconds > pp.hitstopSeconds && pp.shake01 > pb.shake01);
        Check("ceza anlarinda yavas cekim ve zoom yok", !ppf.slowMotion && ppf.zoom01 == 0f && !pp.slowMotion && pb.zoom01 == 0f);
        ImpactInput mix = new ImpactInput { weaponWeight = 1f, counterMultiplier = 1f, enemyBlocked = true, guardBreak = true };
        Check("ayni karede gard kirilmasi normal plani alir", !ImpactMath.IsDefenseFeedbackOnly(mix));
    }
}
