using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kalan Iplik kiti ("kalan_iplik", tirpan): kalabalik biçme ve alan kontrolu.
/// Hasat (Nadir) / Olum Cemberi (Destansi) / Yemin + Kaderin Makasi (Efsanevi) / Kacinilmaz Son (Mitik).
/// Hasat savurus bitince (OnSwingFinished) o saldirinin gercek isabet aldigi farkli dusman sayisindan hesaplanir; saldiri
/// koku basina bir kez. Iska yalniz AttackWhiffed olgusudur (iptal, Clash ya da dusman savunmasi iska degildir).
/// Butun ek hasar ikincildir (Hurt); iplik hasarinin oldurmesi IndirectKill'dir ve ipligi yeniden tetiklemez.
/// </summary>
public sealed class KalanIplikKit : WeaponKitBehaviour
{
    private sealed class SwingRec
    {
        public int attackId;
        public long root;
        public bool accent;
        public bool dashBoost;
        public readonly List<EnemyBase> enemies = new List<EnemyBase>(6);
        public readonly List<float> damage = new List<float>(6);
    }

    private const int MaxRecords = 4;
    private const int MaxTargetsPerSwing = 16;

    private readonly List<SwingRec> records = new List<SwingRec>(MaxRecords);
    private readonly KalanIplikHarvestChain chain = new KalanIplikHarvestChain();
    private readonly KalanIplikThreadSet threads = new KalanIplikThreadSet();
    private readonly Dictionary<int, EnemyBase> threadEnemies = new Dictionary<int, EnemyBase>();
    private readonly List<SpriteRenderer> threadSegments = new List<SpriteRenderer>();
    private readonly List<EnemyBase> scratch = new List<EnemyBase>();
    private readonly HashSet<EnemyBase> scissorHit = new HashSet<EnemyBase>();

    private float dashArmedUntil = float.NegativeInfinity;
    private bool mythicActive;
    private bool scissorCancelShown;

    public override string KitId => WeaponKitCatalog.KalanIplik;

    // ───────── test okumalari (Play Mode denetimi; oynanis bunlara bagli degil) ─────────
    public int TestChain => chain.Chain;
    public bool TestMythicActive => mythicActive;
    public int TestThreadCount => threads.Count;
    public int TestThreadSegments => threadSegments.Count;
    public bool TestDashArmed => Time.time < dashArmedUntil;
    public float TestLastHarvestFraction { get; private set; }
    public int TestLastHarvestTargets { get; private set; }
    public int TestHarvestCount { get; private set; }
    public int TestRingScheduled { get; private set; }
    public int TestRingFired { get; private set; }
    public float TestLastRingRadius { get; private set; }
    public int TestThreadSnaps { get; private set; }
    public int TestScissorHits { get; private set; }
    public float TestLastScissorMult { get; private set; }
    public int TestScissorCancelled { get; private set; }
    public bool TestDisposed { get; private set; }

    protected override void OnInitialized()
    {
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) { records.Clear(); chain.Reset(); }
        if (!OathIs(KalanIplikKitDef.OathDash)) dashArmedUntil = float.NegativeInfinity;
        UpdateMythic();
        RefreshStatus();
    }

    // ================================================================ savurus kaydi
    private SwingRec Find(int attackId)
    {
        for (int i = 0; i < records.Count; i++) if (records[i].attackId == attackId) return records[i];
        return null;
    }

    private SwingRec Open(int attackId)
    {
        SwingRec rec = Find(attackId);
        if (rec != null) return rec;
        if (records.Count >= MaxRecords) records.RemoveAt(0);
        rec = new SwingRec { attackId = attackId };
        records.Add(rec);
        return rec;
    }

    public override void HandleAttackStarted(PlayerAttackFeedbackData d)
    {
        if (!layers.akort) return;
        SwingRec rec = Open(d.attackId);
        rec.accent = d.isAccent;
        // Gezgin Bicici: kacinmadan sonraki ILK savurus (saldiri baslayinca hak tukenir).
        if (OathIs(KalanIplikKitDef.OathDash) && Time.time < dashArmedUntil)
        {
            rec.dashBoost = true;
            dashArmedUntil = float.NegativeInfinity;
            Say("GEZGİN BİÇİCİ", KitFx.Cyan, 1.4f, 5f);
            RefreshStatus();
        }
    }

    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        if (!layers.akort || d.enemy == null || d.healthDamage <= 0f) return;
        SwingRec rec = Open(d.attackId);
        if (rec.root == 0 && combat != null) rec.root = combat.CurrentAttackRoot;
        if (d.isAccent) rec.accent = true;
        if (rec.enemies.Contains(d.enemy) || rec.enemies.Count >= MaxTargetsPerSwing) return;
        rec.enemies.Add(d.enemy);
        rec.damage.Add(d.healthDamage);
    }

    public override void HandleSwingFinished(PlayerSwingResult r)
    {
        SwingRec rec = Find(r.attackId);
        if (rec == null) return;
        records.Remove(rec);
        if (!layers.akort) return;
        int distinct = rec.enemies.Count;
        if (distinct == 0) return; // iska AttackWhiffed olgusundan; iptal/Clash notr
        float now = Time.time;

        if (distinct >= 2 && Once(rec.root, "hasat")) Harvest(rec, r.isAccent);

        if (layers.ses) TryRing(rec, distinct);

        if (layers.mythic)
        {
            chain.Cap = Mathf.Max(1, Mathf.RoundToInt(P("mythic_chain_cap")));
            int need = Mathf.RoundToInt(P("mythic_need"));
            chain.RegisterSwing(distinct, need, now);
            UpdateMythic();
            if (mythicActive && distinct >= need) Thread(rec, now);
        }
        RefreshStatus();
    }

    private void Harvest(SwingRec rec, bool accent)
    {
        bool sonHasat = OathIs(KalanIplikKitDef.OathCadence) && (accent || rec.accent);
        int cap = Mathf.RoundToInt(sonHasat ? P("oath_cadence_cap") : P("harvest_cap_extra"));
        float frac = KalanIplikKitRules.HarvestFraction(rec.enemies.Count, P("harvest_per_extra"), cap);
        if (rec.dashBoost) frac *= P("oath_dash_mult");
        TestLastHarvestFraction = frac;
        TestLastHarvestTargets = rec.enemies.Count;
        TestHarvestCount++;
        if (frac <= 0f) return;
        for (int i = 0; i < rec.enemies.Count; i++) Hurt(rec.enemies[i], rec.damage[i] * frac);
        Say("HASAT ×" + rec.enemies.Count, KitFx.Cyan, 1.5f, 5.5f);
        KitFx.PlayNote(10 + Mathf.Min(rec.enemies.Count, 6) * 2, 0.25f);
    }

    private void TryRing(SwingRec rec, int distinct)
    {
        int tier = TierIndex;
        if (tier < Mathf.RoundToInt(P("ses_min_tier"))) return;
        bool peak = OathIs(KalanIplikKitDef.OathOverdrive) && tier >= Mathf.RoundToInt(P("oath_overdrive_tier"));
        int threshold = KalanIplikKitRules.RingThreshold(Mathf.RoundToInt(P("ses_min_targets")), peak,
            Mathf.RoundToInt(P("oath_overdrive_threshold")));
        if (distinct < threshold || !Once(rec.root, "cember")) return;
        float radius = P("ses_radius") * (peak ? P("oath_overdrive_radius_mult") : 1f);
        TestLastRingRadius = radius;
        TestRingScheduled++;
        Schedule(P("ses_delay"), () => FireRing(radius));
    }

    private void FireRing(float radius)
    {
        if (!PlayerAlive) return;
        Vector2 c = PlayerPos;
        scratch.Clear();
        scratch.AddRange(InCircle(c, radius));
        scratch.Sort((a, b) => ((Vector2)a.transform.position - c).sqrMagnitude.CompareTo(((Vector2)b.transform.position - c).sqrMagnitude));
        int max = Mathf.Max(1, Mathf.RoundToInt(P("ses_max_targets")));
        float damage = BaseHit * P("ses_damage");
        for (int i = 0; i < scratch.Count && i < max; i++) Hurt(scratch[i], damage);
        TestRingFired++;
        KitArcFlash.Spawn(fxRoot, c, Aim, radius, 359f, KitFx.Violet, 0.3f, 0.8f);
        KitFx.PlayNote(17, 0.28f);
    }

    // ================================================================ Kacinilmaz Son
    private void UpdateMythic()
    {
        bool want = layers.mythic && chain.Active(Mathf.RoundToInt(P("mythic_chain")));
        if (want == mythicActive) return;
        mythicActive = want;
        if (!want) ClearThreads();
        if (PlayerObject != null)
            Say(want ? "KAÇINILMAZ SON" : "İPLİK KOPTU", want ? KitFx.Violet : KitFx.Cyan, 1.9f, 6f);
    }

    private void Thread(SwingRec rec, float now)
    {
        float life = P("mythic_thread_life");
        int max = Mathf.Max(1, Mathf.RoundToInt(P("mythic_thread_max")));
        for (int i = 0; i < rec.enemies.Count; i++)
        {
            EnemyBase e = rec.enemies[i];
            if (e == null || e.IsDying) continue;
            int id = ThreatBridge.EntityId(e);
            threads.Add(id, now, life, max);
            threadEnemies[id] = e;
        }
        PruneThreadMap();
    }

    private void PruneThreadMap()
    {
        if (threadEnemies.Count == threads.Count) return;
        var keep = new Dictionary<int, EnemyBase>();
        for (int i = 0; i < threads.Count; i++)
        {
            int id = threads.IdAt(i);
            EnemyBase e;
            if (threadEnemies.TryGetValue(id, out e)) keep[id] = e;
        }
        threadEnemies.Clear();
        foreach (var kv in keep) threadEnemies[kv.Key] = kv.Value;
    }

    private void ClearThreads()
    {
        threads.Clear();
        threadEnemies.Clear();
        for (int i = 0; i < threadSegments.Count; i++)
            if (threadSegments[i] != null) Object.Destroy(threadSegments[i].gameObject);
        threadSegments.Clear();
    }

    public override void HandleFact(CombatFact fact)
    {
        switch (fact.kind)
        {
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge:
                // Yalniz gercek tehditten kacinma (bos Dash olgu uretmez).
                if (OathIs(KalanIplikKitDef.OathDash)) { dashArmedUntil = Time.time + P("oath_dash_window"); RefreshStatus(); }
                break;
            case CombatFactKind.AttackWhiffed:
                if (layers.akort && chain.Chain > 0) { chain.Reset(); UpdateMythic(); RefreshStatus(); }
                break;
            case CombatFactKind.Kill:
                // Yalniz silahin kendi oldurmesi (Kill). IndirectKill (ikincil hasar, iplik dahil) tetik degildir.
                SnapThread(fact);
                break;
        }
    }

    private void SnapThread(CombatFact fact)
    {
        if (!mythicActive || threads.Count == 0) return;
        var dead = fact.subject as EnemyBase;
        int id = fact.enemyId != 0 ? fact.enemyId : (dead != null ? ThreatBridge.EntityId(dead) : 0);
        if (id == 0 || !threads.Contains(id) || !Once(fact.rootId, "iplik")) return;
        threads.Remove(id);
        threadEnemies.Remove(id);
        float damage = BaseHit * P("mythic_thread_damage");
        scratch.Clear();
        for (int i = 0; i < threads.Count; i++)
        {
            EnemyBase e;
            if (threadEnemies.TryGetValue(threads.IdAt(i), out e) && e != null && !e.IsDying) scratch.Add(e);
        }
        for (int i = 0; i < scratch.Count; i++) Hurt(scratch[i], damage);
        TestThreadSnaps++;
        if (dead != null) KitFx.Text(dead.transform.position + Vector3.up * 1.2f, "KALAN İPLİK", KitFx.Violet, 6f);
        KitFx.PlayNote(22, 0.3f);
    }

    // ================================================================ Kaderin Makasi
    public override bool TryActivateAbility(float now)
    {
        if (!PlayerAlive) return false;
        float radius = P("ability_radius");
        if (InCircle(PlayerPos, radius).Count == 0)
        {
            Say("Erişimde düşman yok", KitFx.Cyan, 1.4f, 5f);
            return false; // bekleme baslamaz
        }
        Vector2 dir = Aim;
        scissorHit.Clear();
        scissorCancelShown = false;
        TestScissorHits = 0;
        float windup = P("ability_windup");
        Schedule(windup, () => FireBlade(dir), true, true);
        Schedule(windup + P("ability_gap"), () => FireBlade(-dir), true, true);
        Say("KADERİN MAKASI", KitFx.Violet, 1.6f, 7f);
        return true;
    }

    private void FireBlade(Vector2 dir)
    {
        if (!PlayerAlive) return;
        Vector2 c = PlayerPos;
        float radius = P("ability_radius");
        int inReach = InCircle(c, radius).Count;
        float mult = KalanIplikKitRules.ScissorMultiplier(inReach, P("ability_damage"), P("ability_per_extra"),
            Mathf.RoundToInt(P("ability_extra_cap")));
        TestLastScissorMult = mult;
        scratch.Clear();
        scratch.AddRange(InCone(c, dir, radius, 180f));
        float damage = BaseHit * mult;
        for (int i = 0; i < scratch.Count; i++)
        {
            if (!scissorHit.Add(scratch[i])) continue; // iki agzin sinirindaki dusman bir kez
            if (Hurt(scratch[i], damage)) TestScissorHits++;
        }
        KitArcFlash.Spawn(fxRoot, c, dir, radius, 180f, KitFx.Violet, 0.25f, 0.9f);
        KitFx.PlayNote(20, 0.3f);
    }

    protected override void OnPendingCancelled()
    {
        TestScissorCancelled++;
        if (scissorCancelShown) return;
        scissorCancelShown = true;
        Say("MAKAS AÇIK KALDI", KitFx.Cyan, 1.4f, 5f);
    }

    // ================================================================ yasam dongusu
    public override void Tick(float now)
    {
        bool changed = false;
        if (layers.akort && chain.Expire(now, P("mythic_window"))) { UpdateMythic(); changed = true; }
        if (threads.Count > 0)
        {
            if (threads.Expire(now) > 0) changed = true;
            for (int i = threads.Count - 1; i >= 0; i--)
            {
                int id = threads.IdAt(i);
                EnemyBase e;
                if (!threadEnemies.TryGetValue(id, out e) || e == null || e.IsDying) { threads.Remove(id); changed = true; }
            }
            PruneThreadMap();
        }
        if (dashArmedUntil > float.NegativeInfinity && now >= dashArmedUntil) { dashArmedUntil = float.NegativeInfinity; changed = true; }
        DrawThreads();
        if (changed) RefreshStatus();
    }

    /// <summary>Iplikli dusmanlari sirayla ince mor cizgiyle birlestirir (yalniz gorsel).</summary>
    private void DrawThreads()
    {
        int need = Mathf.Max(0, threads.Count - 1);
        while (threadSegments.Count > need)
        {
            int last = threadSegments.Count - 1;
            if (threadSegments[last] != null) Object.Destroy(threadSegments[last].gameObject);
            threadSegments.RemoveAt(last);
        }
        if (need == 0 || fxRoot == null) return;
        while (threadSegments.Count < need)
            threadSegments.Add(KitFx.NewSprite(fxRoot, "KalanIplik", KitFx.Pixel, KitFx.WithA(KitFx.Violet, 0.7f), 610));
        for (int i = 0; i < need; i++)
        {
            EnemyBase a, b;
            threadEnemies.TryGetValue(threads.IdAt(i), out a);
            threadEnemies.TryGetValue(threads.IdAt(i + 1), out b);
            SpriteRenderer sr = threadSegments[i];
            if (sr == null) continue;
            bool ok = a != null && b != null;
            sr.enabled = ok;
            if (ok) KitFx.PlaceSegment(sr, a.transform.position, b.transform.position, 0.05f);
        }
    }

    private void RefreshStatus()
    {
        if (!layers.akort) { SetStatus(string.Empty); return; }
        string s = "Hasat";
        if (layers.mythic && chain.Chain > 0) s += " ×" + chain.Chain;
        if (mythicActive) s += " · Kaçınılmaz Son (" + threads.Count + " iplik)";
        if (OathIs(KalanIplikKitDef.OathDash) && Time.time < dashArmedUntil) s += " · Gezgin";
        SetStatus(s);
    }

    public override void Dispose()
    {
        ClearThreads();
        records.Clear();
        chain.Reset();
        scratch.Clear();
        scissorHit.Clear();
        mythicActive = false;
        dashArmedUntil = float.NegativeInfinity;
        TestDisposed = true;
    }
}
