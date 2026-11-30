using System;
using System.Collections.Generic;

// Combat V3 P10 "Saldiri Baskisi: Yuk + Okuma" (kullanici duzeltmesi 2026-11-30; plan P10, plan karari 1'in yerine).
// Dusmanin aktif savunmasi yalniz ritim okumasina bagli degil: YUK (ne kadar dovuluyorum) ritimden bagimsiz birikir; duzensiz
// spam savunmayi kapatamaz. OKUMA savunmanin kalitesini belirler: Perfect Parry yalniz okumayla. Akis modeli (V3PSimulate)
// oyun kodunun saf parcalarini (AttackPressure, EnemyDefenseChoice, EnemyReadyStance) EnemyBrain'in sirasiyla kosar.
public static partial class Program
{
    static void CombatV3PressureLoadGroups()
    {
        Group("V3-P10a yuk sayilari ve kanal ayrimi", V3PNumbers);
        Group("V3-P10b yuk birikir, soner, savunma/kirilma/oyuncu savunmasi dusurur", V3PLoadDynamics);
        Group("V3-P10c iki kanalli secim: baski = max(okuma, yuk), Perfect yalniz okuma", V3PChoice);
        Group("V3-P10d gorunur durus: ritim bozumu yuk surerken durusu kapatmaz", V3PReadyStance);
        Group("V3-P10e on yay disi saldiri ne yuk ne okuma yazar", V3PFrontArc);
        Group("V3-P10f deterministik duzensiz spam her arketipte karsilanir", V3PRandomSpam);
        Group("V3-P10g duzenli spam eskisi gibi Parry / Perfect", V3PRegularSpam);
        Group("V3-P10h inceleme: cesit/aci, kisa bekleme, Parry tepkisi, kalabalik oda", V3PReview);
    }

    // ───────────────────────── V3-P10h (inceleme bulgulari) ─────────────────────────
    private static void V3PReview()
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        // #4: ayni hizda (ayni zamanlama) cesitli hamle ve aci, ayni hamle spamindan daha seyrek karsilanir ama karsilanir.
        uint[] seeds = { 3u, 99u, 2024u, 777u };
        foreach (EnemyDefenseProfile prof in new[] { e.melee, e.duelist, e.warden })
        {
            int same = 0, varied = 0, variedMin = int.MaxValue;
            foreach (uint seed in seeds)
            {
                V3PLcg g = new V3PLcg(seed);
                V3PAtk[] a = new V3PAtk[24], b = new V3PAtk[24];
                float t = 0f;
                for (int i = 0; i < 24; i++)
                {
                    if (i > 0) t += 0.3f + 0.25f * g.Next();
                    a[i] = new V3PAtk { t = t, key = 1, dir = 0f };
                    // Bes farkli hamle dongusu, on yayda iki yan arasinda gidip gelen aci.
                    b[i] = new V3PAtk { t = t, key = 10 + i % 5, dir = i % 2 == 0 ? -30f : 30f };
                }
                same += V3PSimulate(prof, a).defended;
                int v = V3PSimulate(prof, b).defended;
                varied += v;
                variedMin = Math.Min(variedMin, v);
            }
            Console.WriteLine("  bilgi: cesit/aci: ayni hamle " + same + ", cesitli " + varied + " savunma (" + seeds.Length + " x 24)");
            Check("cesitli hamle/aci ayni hizdaki ayni hamle spamindan seyrek karsilanir", varied < same, varied + " / " + same);
            Check("cesitli spam yine de karsilanir (duzensiz spam savunmayi kapatamaz)", variedMin >= 1, variedMin.ToString());
        }

        // #6: kisa bekleme yuku gorunur dusurur; 3 sn beklemeli vur-kac (uclu seri) Melee'de bloklanmaz.
        AttackPressure w = new AttackPressure();
        for (int i = 0; i < 5; i++) w.Observe(V3ES(700 + i, i * 0.3f)); // 1.0
        float last = 1.2f;
        Check("1.5 sn bekleme bir hafif vurustan fazla yuk siler", 1f - w.Load(last + 1.5f) > e.loadPerAttack, w.Load(last + 1.5f).ToString("0.000"));
        Check("1.25 sn beklemeden sonra doymus yuk Melee blok esiginin altinda", w.Load(last + 1.25f) < e.melee.blockThreshold, w.Load(last + 1.25f).ToString("0.000"));
        List<V3PAtk> hr = new List<V3PAtk>();
        for (int burst = 0; burst < 5; burst++)
            for (int j = 0; j < 3; j++) hr.Add(new V3PAtk { t = burst * 3.9f + j * 0.45f, key = 1 });
        Eq("3 sn beklemeli vur-kac Melee'ye karsilanmaz", 0, V3PSimulate(e.melee, hr.ToArray()).defended);
        V3PSimResult hrd = V3PSimulate(e.duelist, hr.ToArray());
        Check("3 sn beklemeli vur-kac Duelist'e Parry ya da gard yemez", hrd.defended == 0 && hrd.guarded == 0, hrd.defended + "/" + hrd.guarded);

        // #5: Parry tepkisi yuku yalniz gercek sendelemede sifirlar.
        ActionRules ar = new ActionRules();
        AttackDefinition slash = EnemyMoveLibrary.Melee().Find(m => m.IsAttack && !m.chainSurvivesParry && !m.chainSurvivesPerfect);
        EnemyParryReactionPlan n = EnemyParryReactionRules.Plan(slash, DefenseOutcomeClass.Normal, ar, 0.45f, e.melee);
        EnemyParryReactionPlan pf = EnemyParryReactionRules.Plan(slash, DefenseOutcomeClass.Perfect, ar, 0.45f, e.melee);
        Check("normal Parry duz kesigi keser (geri tepme)", n.interrupt && n.reaction == ParryReactionClass.Recoil);
        Check("normal Parry geri tepmesi yuku sifirlamaz (olgu yolu yariya indirir)", !EnemyParryReactionRules.ClearsLoad(n, false, false));
        Check("Perfect kesmesi yuku sifirlar", EnemyParryReactionRules.ClearsLoad(pf, true, false));
        Check("gard/denge kirilmasi yuku sifirlar", EnemyParryReactionRules.ClearsLoad(n, false, true));
        AttackDefinition c1 = EnemyMoveLibrary.Berserker().Find(m => m.id == "chain1");
        EnemyParryReactionPlan cont = EnemyParryReactionRules.Plan(c1, DefenseOutcomeClass.Normal, ar, 0.45f, e.berserker);
        Check("zincir suren normal Parry yuku sifirlamaz", !cont.interrupt && !EnemyParryReactionRules.ClearsLoad(cont, false, false));
        AttackPressure pr = new AttackPressure();
        for (int i = 0; i < 5; i++) pr.Observe(V3ES(720 + i, i * 0.3f));
        if (!EnemyParryReactionRules.ClearsLoad(n, false, false)) pr.NotePlayerDefense(1.2f, PlayerDefenseReading.RelievesOwnerLoad(CombatFactKind.Parry, true));
        NearEq("normal Parry sonunda Melee yuku 0.5 (dort bedava vurus degil, ~iki)", 0.5f, pr.Load(1.2f));

        // #11: kalabalik oda: zirhli karsilik kira alamaz; zirhli durus (saldiri degil) yine savunur.
        List<AttackDefinition> bz = EnemyMoveLibrary.Berserker();
        AttackDefinition armored = bz.Find(m => m.id == "armored_counter");
        AttackDefinition brace = bz.Find(m => m.id == "armored_brace");
        Check("zirhli durus: tepkisel, saldiri degil, maliyet 0, zirhli hazirlik, ayni savunma turu", brace != null && brace.Has(AttackTag.Reactive)
            && !brace.IsAttack && brace.threatCost == 0 && brace.armorDuringWindup && brace.superArmor
            && brace.defenseKind == (int)EnemyDefenseKind.ArmoredCounter);
        Check("zirhli karsilik yedekten once denenir (liste sirasi)", bz.IndexOf(armored) >= 0 && bz.IndexOf(armored) < bz.IndexOf(brace));
        Check("zirhli durus gecerli hamle (Validate)", brace != null && AttackDefinition.Validate(brace, 0.22f, 0.35f).Count == 0);
        int crowdMin = int.MaxValue, crowdFallback = 0, noFallback = int.MaxValue;
        foreach (uint seed in new[] { 11u, 1234u, 98765u, 7u })
        {
            V3PSimResult cr = V3PSimulate(e.berserker, V3PIrregularSpam(seed, 24), armored, brace, true);
            crowdMin = Math.Min(crowdMin, cr.defended);
            crowdFallback += cr.fallbackReactive;
            noFallback = Math.Min(noFallback, V3PSimulate(e.berserker, V3PIrregularSpam(seed, 24), armored, null, true).defended);
        }
        Eq("yedeksiz Berserker kalabalik odada savunmasiz kalirdi (model)", 0, noFallback);
        Check("kalabalik odada Berserker duzensiz spama yine savunur (zirhli durus)", crowdMin >= 2 && crowdFallback >= 2, crowdMin + "/" + crowdFallback);
    }

    // ───────────────────────── akis modeli ─────────────────────────

    private struct V3PAtk
    {
        public float t;
        public int key;
        public float dir;
        public bool heavy, accent, dash;
    }

    private sealed class V3PSimResult
    {
        public int defended, perfects, parries, blocks, reactive;
        /// <summary>V3 P10 inceleme: pasif gardla karsilanan (Duelist) vurus sayisi; savunma sayilmaz ama nefesi bozabilir.</summary>
        public int guarded;
        public int firstAt = -1;
        public EnemyDefenseKind firstKind;
        /// <summary>Iki ardisik saldiri karsilandi mi (savunmadan sonra nefes yok).</summary>
        public bool consecutive;
        /// <summary>Savunmadan hemen sonraki saldiri pasif gardla karsilandi mi (nefes bozuldu).</summary>
        public bool guardAfterDefense;
        /// <summary>Gardi kaldiran saldirinin kendisi gardlandi mi.</summary>
        public bool guardOnRaiser;
        /// <summary>Durus yoluyla (ResolvePlayerStrike) agir darbe karsilandi mi (tepkisel hamle haric).</summary>
        public bool defendedHeavyByStance;
        /// <summary>Perfect Parry secildiginde okuma esigin altindaydi (yuk Perfect acti) mi.</summary>
        public bool perfectWithoutRead;
        /// <summary>Saldiri olmayan yedek tepkisel hamleyle (zirhli durus) karsilanan.</summary>
        public int fallbackReactive;
    }

    /// <summary>
    /// EnemyBrain akisi: OnPlayerAttackObserved (gozlem -> Choose(okuma, yuk) -> tepkisel hamle ya da EnemyReadyStance, pasif
    /// gard kalkisi) ve temas aninda ResolvePlayerStrike (CanMeet, agir darbe karsilanmaz, Choose, Cap), sonra pasif gard
    /// (EnemyPassiveGuardTell). Tepkisel hamle kendi suresi boyunca dusmani mesgul eder: o surede gelen saldiri acikliga
    /// gelir (enemyOpen: yuke yazmaz). reserveFails: kalabalik oda (saldiri olan tepkisel hamle kira alamaz; yedek denenir).
    /// </summary>
    private static V3PSimResult V3PSimulate(EnemyDefenseProfile prof, V3PAtk[] atks, AttackDefinition reactiveMove = null,
        AttackDefinition fallbackMove = null, bool reserveFails = false)
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        AttackPressure p = new AttackPressure(e);
        EnemyReadyStance st = new EnemyReadyStance();
        EnemyPassiveGuardTell gt = new EnemyPassiveGuardTell();
        bool tellGuard = EnemyDefenseChoice.GuardNeedsTell(prof);
        V3PSimResult r = new V3PSimResult();
        float busyUntil = float.NegativeInfinity;
        float cdMain = float.NegativeInfinity, cdFallback = float.NegativeInfinity;
        int lastDef = -10;
        float perfectAt = Math.Max(prof.perfectThreshold, prof.parryThreshold);
        for (int i = 0; i < atks.Length; i++)
        {
            V3PAtk a = atks[i];
            long root = 5000 + i;
            float t = a.t;
            bool canAct = t >= busyUntil;
            bool guardBefore = tellGuard && EnemyDefenseChoice.GuardUp(prof, p.Readability(t), p.Load(t));
            RhythmBreak br = p.Observe(new PlayerAttackSample
            {
                rootId = root, time = t, moveKey = a.key, dirDeg = a.dir, heavy = a.heavy, accent = a.accent, dashAttack = a.dash,
                enemyOpen = !canAct
            });
            long raiser = 0;
            if (tellGuard)
            {
                if (!canAct) gt.Clear();
                else if (gt.Observe(guardBefore, EnemyDefenseChoice.GuardUp(prof, p.Readability(t), p.Load(t)), root, t)) raiser = root;
            }
            bool canReact = canAct && !p.FirstAttackAfterDefense;
            EnemyDefenseKind k = EnemyDefenseChoice.Choose(prof, p.Readability(t), p.Load(t), canAct, true, true, canReact);
            if (k == EnemyDefenseKind.Slip || k == EnemyDefenseKind.ArmoredCounter)
            {
                if (br != RhythmBreak.None) st.Clear();
                // EnemyBrain.TryBeginReactiveDefense: sirayla ilk kullanilabilir aday; saldiri olan aday kira alamazsa sonraki.
                AttackDefinition use = null;
                bool ok = false, isFallback = false;
                if (reactiveMove == null) ok = t >= cdMain; // hamlesiz model: 0.5 sn mesgul, 2 sn bekleme
                else if (t >= cdMain && !(reactiveMove.IsAttack && reserveFails)) { use = reactiveMove; ok = true; }
                if (!ok && fallbackMove != null && t >= cdFallback && !(fallbackMove.IsAttack && reserveFails))
                {
                    use = fallbackMove; ok = true; isFallback = true;
                }
                if (ok)
                {
                    float dur = use != null ? use.windup + use.active + use.recovery : 0.5f;
                    float cd = use != null ? use.cooldown : 2f;
                    V3PRecord(r, k, i, ref lastDef, a.heavy, false);
                    if (isFallback) { r.fallbackReactive++; cdFallback = t + cd; }
                    else cdMain = t + cd;
                    p.NoteDefended(t);
                    st.Clear();
                    gt.Clear();
                    busyUntil = t + dur;
                    continue;
                }
                p.NoteHit(root);
                continue;
            }
            st.Observe(k, br != RhythmBreak.None, root, t, e.readyHoldSeconds);
            float contact = t + 0.15f;
            if (!a.heavy && canAct && st.CanMeet(root, contact, e.minReactionSeconds))
            {
                float read = p.Readability(contact);
                EnemyDefenseKind kind = EnemyDefenseChoice.Choose(prof, read, p.Load(contact), true, true, true, false);
                kind = st.Cap(kind, contact, e.minReactionSeconds);
                if (kind != EnemyDefenseKind.None)
                {
                    if (kind == EnemyDefenseKind.PerfectParry && read + 1e-4f < perfectAt) r.perfectWithoutRead = true;
                    V3PRecord(r, kind, i, ref lastDef, a.heavy, true);
                    p.NoteDefended(contact);
                    st.Clear();
                    gt.Clear();
                    continue;
                }
            }
            // Pasif gard (Duelist IsDefenseGuardActive): yalniz serbestken; kaldiran saldiri gardlanmaz.
            if (tellGuard && canAct && gt.Active(EnemyDefenseChoice.GuardUp(prof, p.Readability(contact), p.Load(contact)), root,
                    contact, e.minReactionSeconds))
            {
                r.guarded++;
                if (i == lastDef + 1) r.guardAfterDefense = true;
                if (root == raiser) r.guardOnRaiser = true;
            }
            p.NoteHit(root);
        }
        return r;
    }

    private static void V3PRecord(V3PSimResult r, EnemyDefenseKind k, int i, ref int lastDef, bool heavy, bool byStance)
    {
        r.defended++;
        if (r.firstAt < 0) { r.firstAt = i; r.firstKind = k; }
        if (i == lastDef + 1) r.consecutive = true;
        lastDef = i;
        if (heavy && byStance) r.defendedHeavyByStance = true;
        switch (k)
        {
            case EnemyDefenseKind.PerfectParry: r.perfects++; break;
            case EnemyDefenseKind.Parry: r.parries++; break;
            case EnemyDefenseKind.Block: r.blocks++; break;
            default: r.reactive++; break;
        }
    }

    /// <summary>Sabit tohumlu LCG (zaman tohumu yok; her calistirmada ayni dizi).</summary>
    private sealed class V3PLcg
    {
        private uint s;
        public V3PLcg(uint seed) { s = seed == 0 ? 1u : seed; }
        public float Next() { s = s * 1664525u + 1013904223u; return (s >> 8) / 16777216f; }
    }

    /// <summary>
    /// Duzensiz spam: aralik 0.25..0.90 sn (hepsi bekleme esiginin altinda ama metronom degil), 4 hamle sekli, +-60 derece yon,
    /// %25 agir, %8 Vurgu, %10 Dash+saldiri.
    /// </summary>
    private static V3PAtk[] V3PIrregularSpam(uint seed, int n)
    {
        V3PLcg g = new V3PLcg(seed);
        V3PAtk[] a = new V3PAtk[n];
        float t = 0f;
        for (int i = 0; i < n; i++)
        {
            if (i > 0) t += 0.25f + 0.65f * g.Next();
            a[i] = new V3PAtk
            {
                t = t, key = 1 + (int)(g.Next() * 4f) % 4, dir = -60f + 120f * g.Next(),
                heavy = g.Next() < 0.25f, accent = g.Next() < 0.08f, dash = g.Next() < 0.10f
            };
        }
        return a;
    }

    private static V3PAtk[] V3PRegular(int n, float interval = 0.45f)
    {
        V3PAtk[] a = new V3PAtk[n];
        for (int i = 0; i < n; i++) a[i] = new V3PAtk { t = i * interval, key = 1 };
        return a;
    }

    private struct V3PCase
    {
        public string name;
        public EnemyDefenseProfile prof;
        public AttackDefinition reactive;
        /// <summary>Saldiri olmayan yedek tepkisel hamle (Berserker zirhli durus; inceleme #11).</summary>
        public AttackDefinition fallback;
    }

    private static List<V3PCase> V3PCases()
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        BossRules b = new BossRules();
        AttackDefinition slip = EnemyMoveLibrary.Assassin().Find(m => m.id == "smoke_sidestep");
        AttackDefinition armored = EnemyMoveLibrary.Berserker().Find(m => m.id == "armored_counter");
        AttackDefinition brace = EnemyMoveLibrary.Berserker().Find(m => m.id == "armored_brace");
        return new List<V3PCase>
        {
            new V3PCase { name = "Melee", prof = e.melee },
            new V3PCase { name = "Melee elit", prof = e.meleeElite },
            new V3PCase { name = "Duelist", prof = e.duelist },
            new V3PCase { name = "Duelist elit", prof = e.duelistElite },
            new V3PCase { name = "Warden", prof = e.warden },
            new V3PCase { name = "Warden elit", prof = e.wardenElite },
            new V3PCase { name = "Assassin", prof = e.assassin, reactive = slip },
            new V3PCase { name = "Assassin elit", prof = e.assassinElite, reactive = slip },
            new V3PCase { name = "Berserker", prof = e.berserker, reactive = armored, fallback = brace },
            new V3PCase { name = "Berserker elit", prof = e.berserkerElite, reactive = armored, fallback = brace },
            new V3PCase { name = "boss teknik", prof = BossIdentityRules.Profile(BossIdentity.Technical, b, false, 0f) },
            new V3PCase { name = "boss disiplinli", prof = BossIdentityRules.Profile(BossIdentity.Disciplined, b, false, 0f) },
            new V3PCase { name = "boss fiziksel", prof = BossIdentityRules.Profile(BossIdentity.Physical, b, false, 0f) },
            new V3PCase { name = "boss vahsi", prof = BossIdentityRules.Profile(BossIdentity.Feral, b, false, 0f) },
            new V3PCase { name = "Insan golgesi", prof = BossIdentityRules.Profile(BossIdentity.Technical, b, true, -1f) },
        };
    }

    // ───────────────────────── V3-P10a ─────────────────────────
    private static void V3PNumbers()
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        Check("yuk artisi hafif 0.22 / agir 0.30 / Dash+saldiri 0.26", e.loadPerAttack == 0.22f && e.loadPerHeavy == 0.30f && e.loadPerDashAttack == 0.26f);
        Check("sonme 0.6 sn sonra 0.35/sn (inceleme #6)", e.loadDecayDelay == 0.6f && e.loadDecayPerSecond == 0.35f);
        Check("yenilik indirimi: son 3 hamle, 40 derece, x0.75 / x0.75 (inceleme #4)", e.loadNoveltyMemory == 3
            && e.loadNovelMoveScale == 0.75f && e.loadNovelAngleDegrees == 40f && e.loadNovelAngleScale == 0.75f);
        Check("pasif gard yuk esigi: Duelist 0.50, elit 0.45 (okuma esigi 0.30 / 0.25 aynen)", e.duelist.guardUpLoadThreshold == 0.50f
            && e.duelistElite.guardUpLoadThreshold == 0.45f && e.duelist.guardUpThreshold == 0.30f && e.duelistElite.guardUpThreshold == 0.25f);
        Check("dusman savununca -0.35, oyuncu savununca yariya", e.loadDefendedDrop == 0.35f && e.loadPlayerDefenseKeep == 0.5f);
        NearEq("hafif yuk", 0.22f, AttackPressure.LoadGain(e, false, false, false));
        NearEq("agir yuk", 0.30f, AttackPressure.LoadGain(e, true, false, false));
        NearEq("Vurgu yuk", 0.30f, AttackPressure.LoadGain(e, false, true, false));
        NearEq("Dash+saldiri yuk", 0.26f, AttackPressure.LoadGain(e, false, false, true));
        NearEq("agir Dash+saldiri en buyugu", 0.30f, AttackPressure.LoadGain(e, true, false, true));
        Check("Parry yuk esigi: Duelist 0.85, elit 0.75", e.duelist.parryLoadThreshold == 0.85f && e.duelistElite.parryLoadThreshold == 0.75f);
        BossRules b = new BossRules();
        // Plan P10 profil listesi (inceleme #3/#9 sonrasi): vahsi kimligin blok/siyrilma/zirhli karsiligi yok; yuk Parry'si
        // olmasa duzensiz spam onu hic savunmasiz birakir (kullanici kurali). Bu yuzden 0.90 (teknikten gec).
        Check("Parry yuk esigi: teknik/disiplinli boss 0.85, vahsi 0.90 (tek savunmasi gec Parry)", b.technical.parryLoadThreshold == 0.85f
            && b.disciplined.parryLoadThreshold == 0.85f && b.feral.parryLoadThreshold == 0.90f);
        Check("Parry kimligi olmayanlarda yuk Parry'si yok", !e.melee.HasLoadParry && !e.warden.HasLoadParry && !e.assassin.HasLoadParry
            && !e.berserker.HasLoadParry && !b.physical.HasLoadParry && !e.fallback.HasLoadParry);
        Check("alan eklenmeden kurulan profil (0) yuk Parry'si acmaz", !new EnemyDefenseProfile { parryThreshold = 0.5f }.HasLoadParry);
        Check("esikler P4 ile ayni", e.melee.blockThreshold == 0.80f && e.warden.blockThreshold == 0.55f && e.assassin.slipThreshold == 0.60f
            && e.berserker.armoredThreshold == 0.70f && e.duelist.parryThreshold == 0.55f && e.duelist.perfectThreshold == 0.82f);
    }

    // ───────────────────────── V3-P10b ─────────────────────────
    private static void V3PLoadDynamics()
    {
        AttackPressure p = new AttackPressure();
        p.Observe(V3ES(1, 0f));
        NearEq("ilk saldiri 0.22", 0.22f, p.Load(0f));
        p.Observe(V3ES(1, 0.1f));
        NearEq("ayni kokun ikinci gozlemi yuke yazmaz", 0.22f, p.Load(0.1f));
        p.Observe(V3ES(2, 0.4f, 1, 0f, true));
        NearEq("agir darbe +0.30", 0.52f, p.Load(0.4f));
        p.Observe(V3ES(3, 0.8f, 1, 0f, false, false, true));
        NearEq("Dash+saldiri +0.26", 0.78f, p.Load(0.8f));
        p.Observe(V3ES(4, 1.2f)); p.Observe(V3ES(5, 1.5f));
        NearEq("yuk 1'de doyar", 1f, p.Load(1.5f));

        // Bekleme yuku sondurur: 0.6 sn gecikme, sonra 0.35/sn.
        NearEq("son saldiridan 0.6 sn icinde sonmez", 1f, p.Load(2.1f));
        NearEq("1 sn sonme: -0.35", 0.65f, p.Load(3.1f));
        NearEq("uzun bekleme sifira iner", 0f, p.Load(20f));
        p.Observe(V3ES(6, 3.1f));
        NearEq("bekleme sonrasi saldiri sonmus degere eklenir", 0.87f, p.Load(3.1f)); // 0.65 + 0.22
        Check("okuma tamponu sifirlansa da yuk anlik zamani tutar", p.LastLoadTime == 3.1f);

        // Savunma sonrasi nefes: -0.35.
        AttackPressure d = new AttackPressure();
        for (int i = 0; i < 5; i++) d.Observe(V3ES(10 + i, i * 0.4f));
        float t = 4 * 0.4f;
        d.NoteDefended(t + 0.15f);
        NearEq("dusman savununca -0.35", 0.65f, d.Load(t + 0.15f));
        d.Observe(V3ES(20, t + 0.4f));
        NearEq("savunmadan sonraki saldiri 0.87 (Melee esiginde yeni durus)", 0.87f, d.Load(t + 0.4f));
        Check("nefes: savunmadan sonraki ilk saldiri isaretli", d.FirstAttackAfterDefense);
        d.Observe(V3ES(21, t + 0.8f));
        Check("nefes ikinci saldirida biter", !d.FirstAttackAfterDefense);
        Check("savunmamis dusmanda nefes yok", !new AttackPressure().FirstAttackAfterDefense);
        NearEq("an bilgisiz eski giris de duser (0.88 - 0.35)", 0.53f, V3PDefendedNoTime());

        // Kirilma / sendeleme: yuk 0, okuma degismez.
        AttackPressure k = new AttackPressure();
        V3ESpam(k, 5);
        float tk = 4 * 0.45f;
        float readBefore = k.Readability(tk);
        k.ClearLoad();
        Check("gard/denge kirilmasi, sendeleme yuku sifirlar", k.Load(tk) == 0f);
        NearEq("kirilma okumayi degistirmez", readBefore, k.Readability(tk));
        k.Observe(V3ES(90, tk + 0.45f));
        NearEq("kirilmadan sonra yuk bastan birikir", 0.22f, k.Load(tk + 0.45f));
        Check("kirilmadan sonraki ilk saldiri nefes (tepkisel hamle yok; inceleme #1)", k.FirstAttackAfterDefense);

        // V3 P10 inceleme (#1): acikliga (kirik, sendeleme, kendi hamlesi, boss arasi) gelen saldiri yuke ve nefese yazmaz.
        AttackPressure op = new AttackPressure();
        V3ESpam(op, 5);
        op.ClearLoad(); // agir darbe gardi kirdi
        for (int i = 0; i < 4; i++)
            op.Observe(new PlayerAttackSample { rootId = 300 + i, time = tk + 0.3f * (i + 1), moveKey = 1, enemyOpen = true });
        float tOpen = tk + 1.2f;
        Check("aciklikta dort cezalandirma vurusu yuk yazmaz", op.Load(tOpen) == 0f, op.Load(tOpen).ToString("0.000"));
        Check("aciklik vuruslari okumaya yine yazar (okuma kanali gozler)", op.Count >= 4);
        op.Observe(V3ES(310, tOpen + 0.4f));
        NearEq("aciklik bitince ilk saldiri yalniz 0.22", 0.22f, op.Load(tOpen + 0.4f));
        Check("aciklik bitince ilk saldiri nefes sayilir", op.FirstAttackAfterDefense);
        AttackPressure decayOpen = new AttackPressure();
        V3ESpam(decayOpen, 5);
        decayOpen.Observe(new PlayerAttackSample { rootId = 320, time = tk + 0.5f, moveKey = 1, enemyOpen = true });
        decayOpen.Observe(new PlayerAttackSample { rootId = 321, time = tk + 1.0f, moveKey = 1, enemyOpen = true });
        NearEq("aciklik vuruslari sonmeyi de ertelemez", 1f - 0.35f * (1.4f - 0.6f), decayOpen.Load(tk + 1.4f));

        // V3 P10 inceleme (#4): yenilik indirimi; zamanlama yuku azaltmaz.
        AttackPressure nv = new AttackPressure();
        nv.Observe(V3ES(400, 0f, 1, 0f));
        NearEq("ilk saldiri yeni sayilmaz (tam artis)", 0.22f, nv.Load(0f));
        Check("son 3 hamlede olan sekil yeni degil", !nv.IsNovelMove(1) && nv.IsNovelMove(2));
        nv.Observe(V3ES(401, 0.3f, 2, 0f));
        NearEq("yeni hamle x0.75", 0.22f + 0.22f * 0.75f, nv.Load(0.3f));
        nv.Observe(V3ES(402, 0.6f, 2, 60f));
        NearEq("yeni aci x0.75", 0.385f + 0.22f * 0.75f, nv.Load(0.6f));
        nv.Observe(V3ES(403, 0.9f, 3, 0f));
        NearEq("yeni hamle + yeni aci x0.5625", 0.55f + 0.22f * 0.5625f, nv.Load(0.9f));
        Check("aci esigi 40 derece (30 yeni degil, 50 yeni)", !nv.IsNovelAngle(30f) && nv.IsNovelAngle(-50f));
        NearEq("agir darbe de indirim alir (0.30 x 0.75)", 0.225f, AttackPressure.LoadGain(new EnemyDefenseRules(),
            new PlayerAttackSample { heavy = true }, true, false));
        Check("indirim tabani sifirdan buyuk (araliksiz spam her esige ulasir)", AttackPressure.LoadGain(new EnemyDefenseRules(),
            new PlayerAttackSample(), true, true) >= 0.12f);
        // Uclu kombo dongusu (A B C A B C) son 3 icinde tekrar eder: "ayni hamle spami" tam yuk yer.
        AttackPressure loop = new AttackPressure();
        for (int i = 0; i < 6; i++) loop.Observe(V3ES(500 + i, i * 0.3f, 1 + i % 3, 0f));
        NearEq("uclu kombo dongusu: ilk tur yeni, sonra tam artis", Math.Min(1f, 0.22f + 2f * 0.165f + 3f * 0.22f), loop.Load(1.5f));
        // Zamanlama: ayni hamle/yon, araliklari oynatilan seri metronomla ayni yuku yer (0.6 sn altinda sonme yok).
        AttackPressure jit = new AttackPressure(), met = new AttackPressure();
        float[] jt = { 0f, 0.25f, 0.8f, 0.95f };
        for (int i = 0; i < 4; i++) { jit.Observe(V3ES(600 + i, jt[i])); met.Observe(V3ES(610 + i, i * 0.3f)); }
        NearEq("aralik oynatmak yuku azaltmaz (ritim degil)", met.Load(0.95f), jit.Load(0.95f));

        // Oyuncu savunmasi: sahibinin yuku yariya; Gard dusurmez; okuma eskisi gibi sifir.
        Check("basarili savunma sahibinin yukunu dusurur", PlayerDefenseReading.RelievesOwnerLoad(CombatFactKind.Parry, true)
            && PlayerDefenseReading.RelievesOwnerLoad(CombatFactKind.PerfectParry, true) && PlayerDefenseReading.RelievesOwnerLoad(CombatFactKind.Dodge, true));
        Check("Gard yuku dusurmez (gard farmi yok)", !PlayerDefenseReading.RelievesOwnerLoad(CombatFactKind.Guarded, true));
        Check("ikincil olgu ve isabet yuke dokunmaz", !PlayerDefenseReading.RelievesOwnerLoad(CombatFactKind.Parry, false)
            && !PlayerDefenseReading.RelievesOwnerLoad(CombatFactKind.HitLanded, true));
        AttackPressure o = new AttackPressure();
        V3ESpam(o, 5);
        o.NotePlayerDefense(tk, true);
        Check("oyuncu bu dusmani savununca okuma sifir, yuk yariya", o.Readability(tk) == 0f && Math.Abs(o.Load(tk) - 0.5f) < 1e-3f);
        AttackPressure other = new AttackPressure();
        V3ESpam(other, 5);
        other.NotePlayerDefense(tk, false);
        Check("baska dusmanin saldirisini savunmak: okuma sifir, yuk kalir", other.Readability(tk) == 0f && other.Load(tk) >= 0.99f);

        // Reset (olum, karsilasma): ikisi de sifir.
        AttackPressure z = new AttackPressure();
        V3ESpam(z, 5);
        z.Reset();
        Check("Reset yuku ve okumayi sifirlar", z.Load(tk) == 0f && z.Readability(tk) == 0f && float.IsNegativeInfinity(z.LastLoadTime));
        Check("baski = max(okuma, yuk)", Math.Abs(d.Pressure(t + 0.4f) - Math.Max(d.Readability(t + 0.4f), d.Load(t + 0.4f))) < 1e-5f);
    }

    private static float V3PDefendedNoTime()
    {
        AttackPressure p = new AttackPressure();
        for (int i = 0; i < 4; i++) p.Observe(V3ES(30 + i, i * 0.3f)); // 0.88
        p.NoteDefended();
        return p.Load(0.9f);
    }

    // ───────────────────────── V3-P10c ─────────────────────────
    private static void V3PChoice()
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        BossRules b = new BossRules();
        Eq("Melee yuk 0.85 blok", EnemyDefenseKind.Block, EnemyDefenseChoice.Choose(e.melee, 0f, 0.85f, true, true, true, true));
        Eq("Melee yuk 0.79 bloklamaz", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.melee, 0f, 0.79f, true, true, true, true));
        Eq("Warden yuk 0.6 blok", EnemyDefenseKind.Block, EnemyDefenseChoice.Choose(e.warden, 0f, 0.6f, true, true, true, true));
        Eq("Assassin yuk 0.65 siyrilir", EnemyDefenseKind.Slip, EnemyDefenseChoice.Choose(e.assassin, 0f, 0.65f, true, false, true, true));
        Eq("Berserker yuk 0.75 zirhli karsilik", EnemyDefenseKind.ArmoredCounter, EnemyDefenseChoice.Choose(e.berserker, 0f, 0.75f, true, false, true, true));
        Eq("Duelist yuk 0.9 okuma 0: Parry", EnemyDefenseKind.Parry, EnemyDefenseChoice.Choose(e.duelist, 0f, 0.9f, true, true, true, true));
        Eq("Duelist yuk 0.8 okuma 0: savunma yok (blok kimligi yok)", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.duelist, 0f, 0.8f, true, true, true, true));
        Eq("elit Duelist yuk 0.75 Parry", EnemyDefenseKind.Parry, EnemyDefenseChoice.Choose(e.duelistElite, 0f, 0.75f, true, true, true, true));
        Eq("Duelist okuma 0.6: Parry (okuma kanali aynen)", EnemyDefenseKind.Parry, EnemyDefenseChoice.Choose(e.duelist, 0.6f, 0f, true, true, true, true));
        Eq("Duelist okuma 0.9: Perfect", EnemyDefenseKind.PerfectParry, EnemyDefenseChoice.Choose(e.duelist, 0.9f, 1f, true, true, true, true));

        // Perfect Parry asla yalniz yukle: butun profiller, yuk 1, okuma 0.
        bool never = true;
        string bad = "";
        foreach (V3PCase c in V3PCases())
        {
            EnemyDefenseKind k = EnemyDefenseChoice.Choose(c.prof, 0f, 1f, true, true, true, true);
            if (k == EnemyDefenseKind.PerfectParry) { never = false; bad += c.name + " "; }
            EnemyDefenseKind belowPerfect = EnemyDefenseChoice.Choose(c.prof, Math.Max(c.prof.perfectThreshold, c.prof.parryThreshold) - 0.01f, 1f, true, true, true, true);
            if (belowPerfect == EnemyDefenseKind.PerfectParry) { never = false; bad += c.name + "(esik alti) "; }
        }
        Check("Perfect Parry yuk ile hic acilmaz (okuma esigi sart)", never, bad);

        Eq("teknik boss yuk 0.85 Parry", EnemyDefenseKind.Parry, EnemyDefenseChoice.Choose(BossIdentityRules.Profile(BossIdentity.Technical, b, false, 0f), 0f, 0.85f, true, true, true, false));
        Eq("disiplinli boss yuk 0.5 blok", EnemyDefenseKind.Block, EnemyDefenseChoice.Choose(BossIdentityRules.Profile(BossIdentity.Disciplined, b, false, 0f), 0f, 0.5f, true, true, true, false));
        Eq("fiziksel boss yuk 0.55 blok", EnemyDefenseKind.Block, EnemyDefenseChoice.Choose(BossIdentityRules.Profile(BossIdentity.Physical, b, false, 0f), 0f, 0.55f, true, true, true, false));
        Eq("vahsi boss yuk 0.9 Parry", EnemyDefenseKind.Parry, EnemyDefenseChoice.Choose(BossIdentityRules.Profile(BossIdentity.Feral, b, false, 0f), 0f, 0.9f, true, true, true, false));
        Eq("Insan golgesi yuk 0.6 siyrilir (ayna siyrilma esigi baskiya bakar)", EnemyDefenseKind.Slip,
            EnemyDefenseChoice.Choose(BossIdentityRules.Profile(BossIdentity.Technical, b, true, -1f), 0f, 0.6f, true, true, true, true));
        Eq("profilsiz tur yuk 1'de bile savunmaz", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.fallback, 1f, 1f, true, true, true, true));
        Eq("kendi saldirisindaki dusman yukle de savunmaz", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.melee, 0f, 1f, false, true, true, true));
        Eq("kirik gardla yuk blok vermez", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.melee, 0f, 1f, true, false, false, true));
        Eq("kirik gardla yuk Parry vermez", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.duelist, 0f, 1f, true, false, false, true));
        Eq("eski tek kanalli imza yuk 0 sayar", EnemyDefenseKind.None, EnemyDefenseChoice.Choose(e.duelist, 0.5f, true, true, true, true));
        Check("Parry izni yuk esigini de sayar", EnemyDefenseProfiles.Allows(new EnemyDefenseProfile { parryThreshold = 2f, perfectThreshold = 2f, parryLoadThreshold = 0.8f }, EnemyDefenseKind.Parry)
            && !EnemyDefenseProfiles.Allows(new EnemyDefenseProfile { parryThreshold = 2f, perfectThreshold = 0.9f, parryLoadThreshold = 0.8f }, EnemyDefenseKind.PerfectParry));

        // Pasif gard iki kanalli (inceleme #7): okuma 0.30 ya da yuk 0.50. Iki siradan vurus Duelist'i kapatmaz, ucuncu kapatir.
        AttackPressure p = new AttackPressure();
        p.Observe(V3ES(1, 0f, 1, 0f)); p.Observe(V3ES(2, 0.7f, 1, 0f));
        Check("duzensiz iki saldiri (yuk 0.44): gard kalkmaz", p.Readability(0.7f) == 0f
            && !EnemyDefenseChoice.GuardUp(e.duelist, p.Readability(0.7f), p.Load(0.7f)), p.Load(0.7f).ToString("0.000"));
        p.Observe(V3ES(3, 1.0f, 1, 0f));
        Check("ucuncu saldiri (yuk 0.66): gard kalkar", EnemyDefenseChoice.GuardUp(e.duelist, p.Readability(1.0f), p.Load(1.0f)));
        Check("okuma 0.30 tek basina gardi kaldirir (P4 kanali aynen)", EnemyDefenseChoice.GuardUp(e.duelist, 0.3f, 0f));
        Check("fiziksel kalkan her zaman, gardsiz profil hic", EnemyDefenseChoice.GuardUp(e.warden, 0f, 0f) && !EnemyDefenseChoice.GuardUp(e.melee, 1f, 1f));
        Check("yuk esigi alani olmayan profil okuma esigine duser", EnemyDefenseChoice.GuardUp(new EnemyDefenseProfile { guardUpThreshold = 0.3f }, 0f, 0.3f));
        Check("yalniz baskiyla kalkan gard gorunur uyari ister", EnemyDefenseChoice.GuardNeedsTell(e.duelist)
            && !EnemyDefenseChoice.GuardNeedsTell(e.warden) && !EnemyDefenseChoice.GuardNeedsTell(e.melee));

        // Gorunur kalkis (inceleme #2): kaldiran saldiri gardlanmaz; sonraki tepki payindan sonra; savunma gardi indirir.
        EnemyPassiveGuardTell g = new EnemyPassiveGuardTell();
        float minR = e.minReactionSeconds;
        Check("gard kalkisi bildirilir", g.Observe(false, true, 77, 1f));
        Check("gardi kaldiran saldiri gardlanmaz", !g.Active(true, 77, 1.15f, minR));
        Check("sonraki saldiri tepki payindan sonra gardlanir", g.Active(true, 78, 1.4f, minR) && !g.Active(true, 78, 1.05f, minR));
        Check("kosul kalkik kaldikca yeniden bildirilmez", !g.Observe(true, true, 78, 1.4f));
        Check("kosul dusunce gard iner", !g.Active(false, 79, 1.6f, minR));
        g.Clear();
        Check("savunmadan sonra (Clear) gard yeniden gorunur kalkar, kaldiran yine gardlanmaz", g.Observe(true, true, 80, 2f)
            && !g.Active(true, 80, 2.2f, minR) && g.Active(true, 81, 2.4f, minR));
        g.Observe(true, false, 82, 3f);
        Check("baski esik altina inerse gard kapanir ve yeniden kalkis bildirilir", !g.Raised && g.Observe(false, true, 83, 3.2f));

        // Durus kurali okumayi alir: Parry durusu yukle Perfect'e yukselmez.
        List<AttackDefinition> elite = EnemyMoveLibrary.Duelist();
        EnemyMoveLibrary.ApplyElite(EnemyArchetype.Duelist, elite);
        AttackDefinition stance = elite.Find(m => m.id == "parry_stance");
        if (stance != null)
        {
            Eq("Parry durusu okuma dusukken Parry (yuk Perfect yapmaz)", EnemyDefenseKind.Parry, EnemyStanceRules.Resolve(stance, EnemyBrainState.Commit,
                true, false, false, false, true, true, 0.1f, e.duelist));
            Eq("Parry durusu okuma Perfect esiginde Perfect", EnemyDefenseKind.PerfectParry, EnemyStanceRules.Resolve(stance, EnemyBrainState.Commit,
                true, false, false, false, true, true, 0.9f, e.duelist));
        }
        else Check("elit Duelist Parry durusu kutuphanede", false);
    }

    // ───────────────────────── V3-P10d ─────────────────────────
    private static void V3PReadyStance()
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        EnemyReadyStance s = new EnemyReadyStance();
        Eq("taze durus gosterilir", EnemyDefenseKind.Block, s.Observe(EnemyDefenseKind.Block, false, 10, 1f, e.readyHoldSeconds));
        Check("durusu gosteren saldiri karsilanmaz", !s.CanMeet(10, 1.15f, e.minReactionSeconds));
        Check("tepki payi icinde karsilanmaz", !s.CanMeet(11, 1.05f, e.minReactionSeconds));
        Check("sonraki saldiri karsilanir", s.CanMeet(11, 1.5f, e.minReactionSeconds));
        Eq("ritim bozumu + yuk suruyor: durus korunur, yeniden gosterilmez", EnemyDefenseKind.None,
            s.Observe(EnemyDefenseKind.Block, true, 11, 1.4f, e.readyHoldSeconds));
        Check("ritim bozumunda durusun koku degismez (bozan saldiri karsilanabilir)", s.Root == 10 && s.CanMeet(11, 1.55f, e.minReactionSeconds));
        Eq("guclenen secim yeniden gosterilir", EnemyDefenseKind.PerfectParry, s.Observe(EnemyDefenseKind.PerfectParry, false, 12, 1.8f, e.readyHoldSeconds));
        Eq("yeni gosterilen tepki payindan once siniri eski durus", EnemyDefenseKind.Block, s.Cap(EnemyDefenseKind.PerfectParry, 1.85f, e.minReactionSeconds));
        Eq("tepki payindan sonra yeni durus gecerli", EnemyDefenseKind.PerfectParry, s.Cap(EnemyDefenseKind.PerfectParry, 1.95f, e.minReactionSeconds));
        Eq("zayiflayan secim (okuma dustu, yuk kaldi) oldugu gibi", EnemyDefenseKind.Parry, s.Cap(EnemyDefenseKind.Parry, 1.95f, e.minReactionSeconds));
        s.Observe(EnemyDefenseKind.None, true, 13, 2f, e.readyHoldSeconds);
        Check("ritim bozuldu ve savunma yok: durus kapanir", !s.CanMeet(14, 2.2f, e.minReactionSeconds) && s.Shown == EnemyDefenseKind.None);
        EnemyReadyStance x = new EnemyReadyStance();
        x.Observe(EnemyDefenseKind.Parry, false, 20, 0f, e.readyHoldSeconds);
        x.Observe(EnemyDefenseKind.None, false, 21, 0.5f, e.readyHoldSeconds);
        Check("bozumsuz savunmasiz gozlem durusu suresince birakir", x.CanMeet(22, 0.8f, e.minReactionSeconds));
        Check("durus suresi dolar", !x.CanMeet(22, e.readyHoldSeconds + 0.1f, e.minReactionSeconds));
        Eq("suresi dolan durus taze gosterilir", EnemyDefenseKind.Parry, x.Observe(EnemyDefenseKind.Parry, false, 23, e.readyHoldSeconds + 0.2f, e.readyHoldSeconds));
        Check("siyrilma/zirhli karsilik durus degildir", x.Observe(EnemyDefenseKind.Slip, false, 24, e.readyHoldSeconds + 0.3f, e.readyHoldSeconds) == EnemyDefenseKind.None);
    }

    // ───────────────────────── V3-P10e ─────────────────────────
    private static void V3PFrontArc()
    {
        float arc = new EnemyDefenseRules().defenseArcHalfDegrees;
        // Dusman (0,0) +x'e bakiyor.
        Check("ondeki oyuncunun saldirisi yazar", EnemyDefenseChoice.ObservedFromFront(1f, 0f, 0f, 0f, 1.5f, 0.2f, arc));
        Check("arkadaki oyuncunun saldirisi yazmaz", !EnemyDefenseChoice.ObservedFromFront(1f, 0f, 0f, 0f, -1.5f, 0f, arc));
        Check("yandaki oyuncunun saldirisi yazmaz", !EnemyDefenseChoice.ObservedFromFront(1f, 0f, 0f, 0f, 0f, 1.5f, arc));
        Check("on yayin kenari icinde yazar (60 derece)", EnemyDefenseChoice.ObservedFromFront(1f, 0f, 0f, 0f, 0.75f, 1.3f, arc));
        Check("cakisik konum on sayilir", EnemyDefenseChoice.ObservedFromFront(1f, 0f, 0f, 0f, 0f, 0f, arc));
        // Akis: arkadan vuran oyuncu yuk biriktirmez (EnemyBrain gozlemi hic yazmaz), ondeki biriktirir.
        AttackPressure p = new AttackPressure();
        float[] xs = { -1.5f, -1.4f, -1.5f, -1.3f, -1.5f, -1.4f };
        for (int i = 0; i < xs.Length; i++)
            if (EnemyDefenseChoice.ObservedFromFront(1f, 0f, 0f, 0f, xs[i], 0.1f, arc)) p.Observe(V3ES(40 + i, i * 0.4f));
        Check("arkadan alti saldiri: yuk ve okuma 0 (arkadan vurmak cevaptir)", p.Load(2f) == 0f && p.Readability(2f) == 0f && p.Count == 0);
    }

    // ───────────────────────── V3-P10f ─────────────────────────
    private static void V3PRandomSpam()
    {
        uint[] seeds = { 11u, 1234u, 98765u, 424242u, 7u, 31337u };
        const int n = 24;
        const int bound = 8; // ilk savunma en gec bu indekste (dokuzuncu saldiri)
        foreach (V3PCase c in V3PCases())
        {
            int worstFirst = -1, minDefended = int.MaxValue, perfects = 0;
            bool consecutive = false, heavyByStance = false, perfectNoRead = false, guardBreath = false, guardRaiser = false;
            foreach (uint seed in seeds)
            {
                V3PSimResult r = V3PSimulate(c.prof, V3PIrregularSpam(seed, n), c.reactive, c.fallback);
                int first = r.firstAt < 0 ? int.MaxValue : r.firstAt;
                worstFirst = Math.Max(worstFirst, first);
                minDefended = Math.Min(minDefended, r.defended);
                perfects += r.perfects;
                consecutive |= r.consecutive;
                heavyByStance |= r.defendedHeavyByStance;
                perfectNoRead |= r.perfectWithoutRead;
                guardBreath |= r.guardAfterDefense;
                guardRaiser |= r.guardOnRaiser;
            }
            Console.WriteLine("  bilgi: " + c.name + " duzensiz spam: en gec ilk savunma #" + worstFirst + ", en az savunma " + minDefended + "/" + n);
            Check(c.name + ": duzensiz spam " + (bound + 1) + " saldiri icinde savunma alir", worstFirst <= bound,
                worstFirst == int.MaxValue ? "hic" : worstFirst.ToString());
            Check(c.name + ": savunma surer (24 saldirida en az 2)", minDefended >= 2, minDefended.ToString());
            Eq(c.name + ": duzensiz spam Perfect Parry yemez", 0, perfects);
            Check(c.name + ": Perfect hicbir zaman yukten degil", !perfectNoRead);
            Check(c.name + ": savunmadan sonra nefes (iki ardisik savunma yok)", !consecutive);
            // Inceleme #10: durus yolu (ResolvePlayerStrike) agir darbeyi hic karsilamaz; tepkisel hamle ayri sayilir.
            Check(c.name + ": agir darbe durusla karsilanmaz", !heavyByStance);
            // Inceleme #7: pasif gard (Duelist) savunmadan sonraki nefes vurusunu ve kendisini kaldiran vurusu gardlamaz.
            Check(c.name + ": pasif gard nefesi bozmaz, kaldiran vurusu gardlamaz", !guardBreath && !guardRaiser);
        }
        // Yalniz hafif, yalniz araliklari oynatilan spam (hamle/yon sabit): okuma duser ama savunma kapanmaz.
        V3PAtk[] jitter = new V3PAtk[16];
        V3PLcg g = new V3PLcg(2026u);
        float t = 0f;
        for (int i = 0; i < jitter.Length; i++)
        {
            if (i > 0) t += i % 2 == 0 ? 0.25f + 0.2f * g.Next() : 0.75f + 0.25f * g.Next();
            jitter[i] = new V3PAtk { t = t, key = 1 };
        }
        V3PSimResult jd = V3PSimulate(new EnemyDefenseRules().duelist, jitter);
        Check("aralik oynatan Duelist spami Parry yer", jd.parries >= 1, jd.parries.ToString());
        V3PSimResult jm = V3PSimulate(new EnemyDefenseRules().melee, jitter);
        Check("aralik oynatan Melee spami blok yer", jm.blocks >= 1, jm.blocks.ToString());
    }

    // ───────────────────────── V3-P10g ─────────────────────────
    private static void V3PRegularSpam()
    {
        EnemyDefenseRules e = new EnemyDefenseRules();
        BossRules b = new BossRules();
        V3PSimResult d = V3PSimulate(e.duelist, V3PRegular(12));
        Check("duzenli spam: Duelist Perfect Parry'ye acik (okuma)", d.perfects >= 1, d.perfects.ToString());
        Check("duzenli spam: Duelist ilk savunma durustan sonra", d.firstAt >= 4, d.firstAt.ToString());
        V3PSimResult de = V3PSimulate(e.duelistElite, V3PRegular(12));
        Check("duzenli spam: elit Duelist Perfect", de.perfects >= 1);
        V3PSimResult bt = V3PSimulate(BossIdentityRules.Profile(BossIdentity.Technical, b, false, 0f), V3PRegular(12));
        Check("duzenli spam: teknik boss Perfect (okuma)", bt.perfects >= 1);
        V3PSimResult bi = V3PSimulate(BossIdentityRules.Profile(BossIdentity.Technical, b, false, 0f), V3PIrregularSpam(55u, 24));
        Check("duzensiz spam: teknik boss Parry ama Perfect yok", bi.parries >= 1 && bi.perfects == 0, bi.parries + "/" + bi.perfects);
        V3PSimResult m = V3PSimulate(e.melee, V3PRegular(12));
        Check("duzenli spam: Melee blok", m.blocks >= 1 && m.perfects == 0 && m.parries == 0);
        Check("duzenli spam: savunmadan sonra da nefes", !d.consecutive && !m.consecutive);
    }
}
