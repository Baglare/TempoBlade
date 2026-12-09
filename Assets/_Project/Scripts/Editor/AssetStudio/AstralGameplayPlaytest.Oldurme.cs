using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Son kullanici kararlari (Docs/design/kaynak-kod-inceleme-son-kararlar-2026-12-09.md) K08.1, K08.2 ve K34'un Play Mode
/// denetimleri. Olcum gercek yollardan: EnemyBase.OnAnyDamageResolved (hasar yolu ve kaynagi), CombatCore olgulari (Kill,
/// IndirectKill, isabet ve kirilma), EnemyBase.OnEnemyRewardDeath (olum bir kez cozuldu), SkillTreeManager.OnXpGained
/// (oldurme XP'si) ve Savunma Butcesi havuzu (oldurmenin Tempo odulu).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    /// <summary>Olum, odul ve olgu sayaci. Dusmanlar yok olabildigi icin her sey dusman kimligiyle tutulur.</summary>
    private sealed class KillProbe : IDisposable
    {
        private readonly Dictionary<int, int> kills = new Dictionary<int, int>(), indirect = new Dictionary<int, int>(),
            other = new Dictionary<int, int>(), deaths = new Dictionary<int, int>(), secondary = new Dictionary<int, int>(),
            secondaryOwned = new Dictionary<int, int>(), primary = new Dictionary<int, int>();
        private readonly Dictionary<int, KillCreditKind> credit = new Dictionary<int, KillCreditKind>();
        private readonly Dictionary<int, long> roots = new Dictionary<int, long>();
        private readonly GameObject player;
        public int overdriveXp;

        public KillProbe(GameObject player)
        {
            this.player = player;
            CombatCore.AddFactListener(OnFact);
            EnemyBase.OnEnemyRewardDeath += OnDeath;
            EnemyBase.OnAnyDamageResolved += OnDamage;
            if (SkillTreeManager.Instance != null) SkillTreeManager.Instance.OnXpGained += OnXp;
        }

        public void Dispose()
        {
            CombatCore.RemoveFactListener(OnFact);
            EnemyBase.OnEnemyRewardDeath -= OnDeath;
            EnemyBase.OnAnyDamageResolved -= OnDamage;
            if (SkillTreeManager.Instance != null) SkillTreeManager.Instance.OnXpGained -= OnXp;
        }

        private static void Bump(Dictionary<int, int> d, int id) { d.TryGetValue(id, out int n); d[id] = n + 1; }
        private static int Get(Dictionary<int, int> d, int id) => d.TryGetValue(id, out int n) ? n : 0;

        private void OnFact(CombatFact f)
        {
            if (!f.IsPrimary || f.enemyId == 0) return;
            switch (f.kind)
            {
                case CombatFactKind.Kill: Bump(kills, f.enemyId); break;
                case CombatFactKind.IndirectKill:
                    Bump(indirect, f.enemyId);
                    credit[f.enemyId] = IndirectKillCredit.LastCredit;
                    roots[f.enemyId] = f.rootId;
                    break;
                case CombatFactKind.HitLanded:
                case CombatFactKind.AccentLanded:
                case CombatFactKind.GuardBroken:
                case CombatFactKind.BalanceBroken:
                case CombatFactKind.Execution:
                case CombatFactKind.AttackStarted:
                    Bump(other, f.enemyId);
                    break;
                default:
                    if (CombatFact.IsDefenseSuccess(f.kind)) Bump(other, f.enemyId);
                    break;
            }
        }

        private void OnDeath(EnemyBase e) { if (e != null) Bump(deaths, ThreatBridge.EntityId(e)); }

        private void OnDamage(EnemyBase e, EnemyDamageResult r)
        {
            if (e == null || r.ignored) return;
            int id = ThreatBridge.EntityId(e);
            if (r.isSecondary)
            {
                Bump(secondary, id);
                if (r.payload.instigator == player) Bump(secondaryOwned, id);
            }
            else Bump(primary, id);
        }

        private void OnXp(string tree, int amount) { if (tree == SkillTreeIds.Overdrive) overdriveXp += amount; }

        public int Kills(int id) => Get(kills, id);
        public int Indirect(int id) => Get(indirect, id);
        /// <summary>Bu dusmana yazilan isabet, kirilma, infaz, saldiri ve savunma basarisi olgulari.</summary>
        public int Other(int id) => Get(other, id);
        public int Deaths(int id) => Get(deaths, id);
        public int Secondary(int id) => Get(secondary, id);
        public int SecondaryOwned(int id) => Get(secondaryOwned, id);
        public int Primary(int id) => Get(primary, id);
        public KillCreditKind Credit(int id) => credit.TryGetValue(id, out KillCreditKind k) ? k : KillCreditKind.None;
        /// <summary>Bu turden yazilan dolayli oldurme sayisi.</summary>
        public int CountCredit(KillCreditKind kind) => credit.Count(p => p.Value == kind);
        /// <summary>Bir dusmana yazilan en cok dolayli oldurme (1'den buyukse mukerrer odul).</summary>
        public int MaxIndirect => indirect.Count > 0 ? indirect.Values.Max() : 0;
        /// <summary>Hem Kill hem dolayli oldurme alan dusman sayisi (0 olmali).</summary>
        public int DoublePaid => indirect.Keys.Count(id => Kills(id) > 0);
        public long Root(int id) => roots.TryGetValue(id, out long r) ? r : 0;
        public string Row(int id) => "Kill " + Kills(id) + ", dolayli " + Indirect(id) + " (" + Credit(id) + "), olum " + Deaths(id)
            + ", diger olgu " + Other(id);
    }

    /// <summary>Kare sonu odulunun yayimlanmasi icin birkac kare (editor guncellemesi oyun karesiyle bire bir olmayabilir).</summary>
    private static IEnumerator KoSettle(Func<bool> done = null)
    {
        if (done != null) yield return Until(done, 2);
        for (int i = 0; i < 4; i++) yield return null;
    }

    private static IEnumerator KoClear()
    {
        foreach (EnemyBase old in Living()) old.TakeDamage(100000f);
        yield return Until(() => Object.FindObjectsByType<EnemyBase>(FindObjectsSortMode.None).Length == 0, 5);
        for (int i = 0; i < 3; i++) yield return null;
    }

    private static EnemyDamagePayload KoPlayerBlow(PlayerCombat pc, float damage) => new EnemyDamagePayload
    {
        healthDamage = damage, damageSource = EnemyDamageSource.PlayerAttack, instigator = pc.gameObject, hitDirection = Vector2.right
    };

    /// <summary>-tbMuhur senaryosunun sonunda calisir: dolayli oldurme odulu, sahiplik, zincir ve Ors Donusu duvari.</summary>
    private static IEnumerator OldurmeChecks(PlayerCombat pc)
    {
        keepAlive = true;
        SealBoonRun.ResetRun();
        yield return KoClear();
        TempoManager tm = TempoManager.Instance;
        Vector2 P() => pc.transform.position;
        float T2() => tm.tier2Start + 8f;
        var probe = new KillProbe(pc.gameObject);
        try
        {
            // Havuzun olculebilmesi icin sahnede hep bir canli dusman kalir (uzakta, sersem).
            EnemyBase stay = SpawnDummy(P() + new Vector2(-9f, 0f));
            yield return Seconds(0.3);
            if (stay != null) stay.Stun(600f);

            // 1) Oyuncuya ait ikincil hasarla olum: tam bir dolayli oldurme olgusu, kare sonunda; XP ve butce ilerlemesi.
            EnemyBase a = SpawnDummy(P() + new Vector2(3f, 0f), "Enemy_Melee");
            yield return Seconds(0.3);
            int aId = ThreatBridge.EntityId(a);
            if (a != null) a.Stun(20f);
            tm.SetTempoImmediate(T2(), true);
            CombatCore.Budget.GrantDefense(CombatCore.Budget.Remaining); // havuzu bosalt: ilerleme olculebilsin
            float budget0 = CombatCore.Budget.Remaining;
            int xp0 = probe.overdriveXp, pub0 = IndirectKillCredit.Published;
            if (a != null) a.TakeSecondaryDamage(100000f, 0f, pc.gameObject);
            int inCall = probe.Indirect(aId);
            yield return KoSettle(() => probe.Indirect(aId) > 0);
            int xpA = probe.overdriveXp - xp0;
            float budgetGain = CombatCore.Budget.Remaining - budget0;
            Check("kOldurme:dolayliOlumTekOlgu", a != null && inCall == 0 && probe.Indirect(aId) == 1 && probe.Kills(aId) == 0
                && probe.Credit(aId) == KillCreditKind.Indirect && probe.Deaths(aId) == 1 && IndirectKillCredit.Published == pub0 + 1,
                probe.Row(aId) + ", olum cagrisinin icinde " + inCall + ", yayim " + (IndirectKillCredit.Published - pub0));
            Check("kOldurme:dolayliOlumXpVerir", xpA > 0, "Overdrive XP +" + xpA + " (kademe " + tm.CurrentTier + ")");
            Check("kOldurme:dolayliOlumButceIlerletir", budgetGain > 0f, "havuz " + budget0.ToString("F2") + " -> " + CombatCore.Budget.Remaining.ToString("F2"));
            Check("kOldurme:dolayliOlumYeniOlguDegil", probe.Other(aId) == 0 && probe.Primary(aId) == 0 && probe.SecondaryOwned(aId) == 1, probe.Row(aId));

            // 2) Karsilastirma: oyuncunun kendi Kill olgusu ayni XP'yi verir (yeni tutar yok).
            EnemyBase b = SpawnDummy(P() + new Vector2(3f, 0f), "Enemy_Melee");
            yield return Seconds(0.3);
            int bId = ThreatBridge.EntityId(b);
            ThreatQuality bQ = ThreatBridge.QualityOf(b);
            tm.SetTempoImmediate(T2(), true);
            xp0 = probe.overdriveXp;
            if (b != null)
            {
                b.TakeDamage(KoPlayerBlow(pc, 100000f));
                CombatCore.Publish(CombatFactKind.Kill, CombatCore.Facts.NewRoot(), 10f, 0, bId, bQ, b);
            }
            yield return KoSettle();
            int xpB = probe.overdriveXp - xp0;
            Check("kOldurme:dolayliXpKillIleAyni", xpA > 0 && xpA == xpB, "dolayli +" + xpA + ", Kill +" + xpB);
            Check("kOldurme:killGelenOlumDolayliOdulAlmaz", probe.Kills(bId) == 1 && probe.Indirect(bId) == 0 && probe.Deaths(bId) == 1, probe.Row(bId));

            // 3) Mukerrer odul yok: ikincil hasar oldurdu VE ayni cagri yigininda Kill olgusu geldi (birincil darbenin
            // dinleyicisinde olen dusman). Tek odul Kill'dir; bekleyen dolayli odul iptal olur.
            EnemyBase x = SpawnDummy(P() + new Vector2(3f, 0f), "Enemy_Melee");
            yield return Seconds(0.3);
            int xId = ThreatBridge.EntityId(x);
            ThreatQuality xQ = ThreatBridge.QualityOf(x);
            tm.SetTempoImmediate(T2(), true);
            xp0 = probe.overdriveXp;
            int cancel0 = IndirectKillCredit.CancelledByDirect;
            if (x != null)
            {
                x.TakeSecondaryDamage(100000f, 0f, pc.gameObject);
                CombatCore.Publish(CombatFactKind.Kill, CombatCore.Facts.NewRoot(), 10f, 0, xId, xQ, x);
            }
            yield return KoSettle();
            int xpX = probe.overdriveXp - xp0;
            Check("kOldurme:ayniOlumIkiOdulVermez", probe.Kills(xId) == 1 && probe.Indirect(xId) == 0 && probe.Deaths(xId) == 1 && xpX == xpB
                && IndirectKillCredit.CancelledByDirect == cancel0 + 1,
                probe.Row(xId) + ", XP +" + xpX + " (tek odul " + xpB + "), iptal " + (IndirectKillCredit.CancelledByDirect - cancel0));

            // 4) Sahipsiz olumler odul vermez: kaynaksiz birincil hasar, kaynaksiz ikincil hasar, baska dusmanin hasari.
            EnemyBase c1 = SpawnDummy(P() + new Vector2(3f, 0f), "Enemy_Melee");
            EnemyBase c2 = SpawnDummy(P() + new Vector2(3f, 1.2f), "Enemy_Melee");
            EnemyBase c3 = SpawnDummy(P() + new Vector2(3f, -1.2f), "Enemy_Melee");
            yield return Seconds(0.3);
            int c1Id = ThreatBridge.EntityId(c1), c2Id = ThreatBridge.EntityId(c2), c3Id = ThreatBridge.EntityId(c3);
            tm.SetTempoImmediate(T2(), true);
            xp0 = probe.overdriveXp;
            pub0 = IndirectKillCredit.Published;
            bool c3Untouched = c3 != null && !LootBehaviourTracker.IsTouched(c3);
            if (c1 != null) c1.TakeDamage(100000f);
            if (c2 != null) c2.TakeSecondaryDamage(100000f, 0f, null);
            if (c3 != null && stay != null) c3.TakeSecondaryDamage(100000f, 0f, stay.gameObject);
            yield return KoSettle();
            Check("kOldurme:sahipsizOlumOdulVermez", c1 != null && c2 != null && c3 != null && c3Untouched
                && probe.Indirect(c1Id) + probe.Indirect(c2Id) + probe.Indirect(c3Id) == 0
                && probe.Kills(c1Id) + probe.Kills(c2Id) + probe.Kills(c3Id) == 0 && probe.overdriveXp == xp0
                && IndirectKillCredit.Published == pub0 && probe.Deaths(c1Id) == 1 && probe.Deaths(c2Id) == 1 && probe.Deaths(c3Id) == 1,
                "kaynaksiz birincil [" + probe.Row(c1Id) + "], kaynaksiz ikincil [" + probe.Row(c2Id) + "], dusman kaynakli [" + probe.Row(c3Id)
                + "], XP +" + (probe.overdriveXp - xp0));

            // 5) Kill olgusu olmayan birincil oyuncu hasari (yansitilan mermi, form darbesi yolu): yine tam bir odul.
            EnemyBase d = SpawnDummy(P() + new Vector2(3f, 0f), "Enemy_Melee");
            yield return Seconds(0.3);
            int dId = ThreatBridge.EntityId(d);
            tm.SetTempoImmediate(T2(), true);
            xp0 = probe.overdriveXp;
            if (d != null)
            {
                EnemyDamagePayload reflect = KoPlayerBlow(pc, 100000f);
                reflect.damageSource = EnemyDamageSource.ProjectileDeflect;
                d.TakeDamage(reflect);
            }
            yield return KoSettle(() => probe.Indirect(dId) > 0);
            Check("kOldurme:killOlgusuzBirincilOlumTekOdul", probe.Indirect(dId) == 1 && probe.Kills(dId) == 0 && probe.Credit(dId) == KillCreditKind.Direct
                && probe.overdriveXp - xp0 == xpB, probe.Row(dId) + ", XP +" + (probe.overdriveXp - xp0));

            // 6) Zincirleme olum: Son Soz (Efsane, 3 damar). Kill olgusu patlamayi baslatir; patlamada olenler birer dolayli
            // oldurme odulu alir ama Son Soz'u YENIDEN baslatmaz (yalniz kendi 3. damar zinciri, derinlik sinirli).
            yield return KoClear();
            stay = SpawnDummy(P() + new Vector2(-9f, 0f));
            SealBoonRun.ResetRun();
            Grant(BoonId.SonSoz);
            EnemyBase s0 = SpawnDummy(P() + new Vector2(3f, 0f), "Enemy_Melee");
            EnemyBase s1 = SpawnDummy(P() + new Vector2(3.9f, 0.5f), "Enemy_Melee");
            EnemyBase s2 = SpawnDummy(P() + new Vector2(3.9f, -0.5f), "Enemy_Melee");
            yield return Seconds(0.3);
            if (stay != null) stay.Stun(600f);
            int s0Id = ThreatBridge.EntityId(s0), s1Id = ThreatBridge.EntityId(s1), s2Id = ThreatBridge.EntityId(s2);
            ThreatQuality s0Q = ThreatBridge.QualityOf(s0);
            // Kaynaksiz (sahipsiz) hasarla 2 canin altina indirilir; dusmanin hasar sekillendirmesi tek vurusu kisabildigi
            // icin birkac adimda. Patlama (temel vurusun 0,6 kati) boylece komsulari oldurur.
            foreach (EnemyBase s in new[] { s0, s1, s2 })
            {
                if (s == null) continue;
                s.Stun(20f);
                for (int step = 0; step < 16 && s.IsAlive && s.CurrentHealth > 2f; step++)
                    s.TakeSecondaryDamage(Mathf.Max(0f, s.CurrentHealth - 1f), 0f, null);
            }
            yield return null;
            bool chainReady = s0 != null && s1 != null && s2 != null && s0.IsAlive && s1.IsAlive && s2.IsAlive
                && s1.CurrentHealth <= 2f && s2.CurrentHealth <= 2f && SealBoonRun.Veins(BoonId.SonSoz) >= 3;
            int fired0 = SealBoonBehaviour.Fired(BoonId.SonSoz);
            xp0 = probe.overdriveXp;
            long chainRoot = CombatCore.Facts.NewRoot();
            string chainSetup = chainReady
                ? "uzaklik " + Vector2.Distance(s0.transform.position, s1.transform.position).ToString("F2") + " / "
                  + Vector2.Distance(s0.transform.position, s2.transform.position).ToString("F2") + " m, can " + s1.CurrentHealth.ToString("F1")
                  + " / " + s2.CurrentHealth.ToString("F1")
                : "kurulamadi";
            if (chainReady)
            {
                tm.SetTempoImmediate(T2(), true);
                s0.TakeDamage(KoPlayerBlow(pc, 100000f));
                CombatCore.Publish(CombatFactKind.Kill, chainRoot, 10f, 0, s0Id, s0Q, s0);
            }
            for (double until = EditorApplication.timeSinceStartup + 2.5; EditorApplication.timeSinceStartup < until;)
            {
                tm.SetTempoImmediate(T2(), true); // odul aninda kademe sarti saglansin (zincir 0,3 sn aralikli)
                yield return null;
            }
            int firedChain = SealBoonBehaviour.Fired(BoonId.SonSoz) - fired0, xpChain = probe.overdriveXp - xp0;
            string chainInfo = "hazir " + chainReady + " (" + chainSetup + "), s0 [" + probe.Row(s0Id) + "], s1 [" + probe.Row(s1Id) + ", ikincil "
                + probe.Secondary(s1Id) + "/" + probe.SecondaryOwned(s1Id) + ", can " + (s1 != null ? s1.CurrentHealth.ToString("F1") : "-") + "], s2 ["
                + probe.Row(s2Id) + ", ikincil " + probe.Secondary(s2Id) + "/" + probe.SecondaryOwned(s2Id) + ", can "
                + (s2 != null ? s2.CurrentHealth.ToString("F1") : "-") + "], Son Soz calismasi " + firedChain + ", XP +" + xpChain + " (tek odul " + xpB + ")";
            Check("kOldurme:zincirHerOlumBirKez", chainReady && probe.Kills(s0Id) == 1 && probe.Indirect(s0Id) == 0
                && probe.Indirect(s1Id) == 1 && probe.Indirect(s2Id) == 1 && probe.Kills(s1Id) == 0 && probe.Kills(s2Id) == 0
                && probe.Deaths(s0Id) == 1 && probe.Deaths(s1Id) == 1 && probe.Deaths(s2Id) == 1
                && probe.Credit(s1Id) == KillCreditKind.Indirect && probe.Credit(s2Id) == KillCreditKind.Indirect, chainInfo);
            // Patlamalar: s0 (derinlik 0) + 3. damarin iki zincir patlamasi (derinlik 1) = 3. Dolayli oldurme olgusu Son Soz'u
            // tetikleseydi s1 ve s2 icin iki patlama daha (5) olurdu.
            Check("kOldurme:zincirYenidenTetiklemez", chainReady && firedChain == 3, chainInfo);
            // XP: Kill (kendi koku) + ayni patlamanin olumleri (tek olay) = en cok iki odul; uc olum uc kez odenmez.
            Check("kOldurme:zincirXpKatlanmaz", chainReady && xpChain >= xpB && xpChain <= 2 * xpB, chainInfo);
            Check("kOldurme:zincirYeniSaldiriOlgusuYok", chainReady && probe.Other(s1Id) == 0 && probe.Other(s2Id) == 0
                && probe.Primary(s1Id) == 0 && probe.Primary(s2Id) == 0, chainInfo);

            // 7) K08.1 Ors Donusu duvari: hasar ikincil kalir, carpma kisa sersemletir; acik alanda sersemletme yok.
            yield return KoClear();
            SealBoonRun.ResetRun();
            Grant(BoonId.OrsDonusu);
            bool wallOk = false, wallShort = false;
            string wallInfo = "denenmedi";
            for (int attempt = 0; attempt < 3 && !wallOk; attempt++)
            {
                yield return KoClear();
                EnemyBase w = SpawnDummy(P() + new Vector2(1.3f, 0f), "Enemy_Melee");
                yield return Seconds(0.3);
                if (w == null) { wallInfo = "dusman yok"; break; }
                int wId = ThreatBridge.EntityId(w);
                var wall = new GameObject("kOldurmeDuvar");
                wall.transform.position = (Vector2)w.transform.position + new Vector2(0.85f, 0f);
                wall.AddComponent<BoxCollider2D>().size = new Vector2(0.4f, 4f);
                Physics2D.SyncTransforms();
                var stuns = new List<float>();
                Action<EnemyBase, float> onStun = (e, seconds) => stuns.Add(seconds);
                w.OnStunnedDetailed += onStun;
                Vector2 from = w.transform.position;
                float hp0 = w.CurrentHealth;
                int kills0 = probe.Kills(wId);
                CombatCore.Publish(CombatFactKind.PerfectParry, CombatCore.Facts.NewRoot(), 0f, 0, 0, ThreatQuality.None, w);
                yield return Until(() => w == null || probe.Secondary(wId) > 0, 2);
                yield return null;
                bool stunnedNow = w != null && w.IsStunned;
                float moved = w != null ? Vector2.Distance(from, w.transform.position) : -1f;
                bool wallStun = stuns.Any(s => Mathf.Abs(s - EffectDamagePolicy.OrsWallStunSeconds) < 0.005f);
                bool secondaryOnly = w != null && probe.Secondary(wId) == 1 && probe.SecondaryOwned(wId) == 1 && probe.Primary(wId) == 0
                    && w.CurrentHealth < hp0 && w.IsAlive;
                bool noFacts = probe.Other(wId) == 0 && probe.Kills(wId) == kills0 && probe.Indirect(wId) == 0
                    && w != null && w.Defense != null && !w.Defense.IsBroken;
                wallInfo = "deneme " + (attempt + 1) + ", damar " + SealBoonRun.Veins(BoonId.OrsDonusu) + ", ilerleme " + moved.ToString("F2")
                    + " m, sersemletmeler [" + string.Join(", ", stuns.Select(s => s.ToString("F2"))) + "], sersem " + stunnedNow
                    + ", ikincil " + probe.Secondary(wId) + " / birincil " + probe.Primary(wId) + ", olgu " + probe.Other(wId)
                    + ", can " + hp0.ToString("F0") + " -> " + (w != null ? w.CurrentHealth.ToString("F0") : "-");
                wallOk = moved >= 0f && moved < 1.6f && wallStun && stunnedNow && secondaryOnly && noFacts;
                if (wallOk)
                {
                    // Kisa: sure dolunca sersemlik biter (0,4 sn; oyun saatiyle olculur).
                    yield return GameSeconds(EffectDamagePolicy.OrsWallStunSeconds + 0.25f);
                    wallShort = w != null && !w.IsStunned;
                    wallInfo += ", " + (EffectDamagePolicy.OrsWallStunSeconds + 0.25f).ToString("F2") + " sn sonra sersem " + (w != null && w.IsStunned);
                }
                if (w != null) w.OnStunnedDetailed -= onStun;
                Object.Destroy(wall);
            }
            Check("kOrs:duvarHasariIkincilVeSersemletir", wallOk, wallInfo);
            Check("kOrs:sersemletmeKisa", wallOk && wallShort, wallInfo);

            // Acik alan: itilen dusman duvara carpmaz; duvar hasari ve duvar sersemletmesi yok. Dort yon denenir (arenanin
            // kenari yakin olabilir); en az 1,6 m itilen ilk yon olculur.
            bool openMeasured = false, openClean = false;
            string openInfo = "acik yon bulunamadi";
            foreach (Vector2 dir in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
            {
                if (openMeasured) break;
                yield return KoClear();
                EnemyBase o = SpawnDummy(P() + dir * 1.3f, "Enemy_Melee");
                yield return Seconds(0.3);
                if (o == null) continue;
                int oId = ThreatBridge.EntityId(o);
                var stuns = new List<float>();
                Action<EnemyBase, float> onStun = (e, seconds) => stuns.Add(seconds);
                o.OnStunnedDetailed += onStun;
                Vector2 from = o.transform.position;
                CombatCore.Publish(CombatFactKind.PerfectParry, CombatCore.Facts.NewRoot(), 0f, 0, 0, ThreatQuality.None, o);
                yield return GameSeconds(0.6f);
                float moved = o != null ? Vector2.Distance(from, o.transform.position) : -1f;
                if (o != null) o.OnStunnedDetailed -= onStun;
                if (moved < 1.6f) { openInfo = "yon " + dir + ": " + moved.ToString("F2") + " m (engel var)"; continue; }
                openMeasured = true;
                openClean = probe.Secondary(oId) == 0 && !stuns.Any(s => Mathf.Abs(s - EffectDamagePolicy.OrsWallStunSeconds) < 0.005f);
                openInfo = "yon " + dir + ": " + moved.ToString("F2") + " m, ikincil hasar " + probe.Secondary(oId)
                    + ", sersemletmeler [" + string.Join(", ", stuns.Select(s => s.ToString("F2"))) + "]";
            }
            Check("kOrs:acikAlandaSersemletmez", openMeasured && openClean, openInfo);
        }
        finally
        {
            probe.Dispose();
        }
        SealBoonRun.ResetRun();
        foreach (EnemyBase old in Living()) old.TakeDamage(100000f);
        yield return Seconds(0.5);
    }
}
