using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// M/K teknik iyilestirme (2026-12-14) Play denemesi (-tbMKYoldas). Yalniz izole kopya ve batchmode.
/// Yoldas ve odul alani: M19 rol bazli konum (Elyra/Lilith/Ozan), Elyra bicaginin gercek oldurmesi ve sahibi, S08 oyuncunun
/// dolayli oldurmesinde oldurme Tempo'su (O04), S09 yoldas oldurmesinin tam oldurme odulu (altin, ganimet sahipligi, XP,
/// O04) ve sahte eylem odulu olmamasi, S07 Ors Donusu duvar sersemletmesi (0,4 sn), K35 gorev zinciri iki formda ve tekrarda.
/// Olcumler gercek yollardan: CombatCore olgulari (KillProbe), EconomyManager.runGold, LootBehaviourTracker.IsTouched,
/// SkillTreeManager.OnXpGained, TempoManager.OnTempoChanged (ikincil kapsamda gelen Tempo = perk Tempo'su).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    /// <summary>Perk Tempo'su sayaci: ikincil kapsamda (PerkHooks.SecondaryScope) gelen pozitif Tempo artislari.</summary>
    private sealed class MkyTempoProbe : IDisposable
    {
        private readonly TempoManager tm;
        private float last;
        public int grants;
        public float total;

        public MkyTempoProbe(TempoManager tm)
        {
            this.tm = tm;
            last = tm.tempo;
            tm.OnTempoChanged += On;
        }

        private void On(float t)
        {
            if (PerkHooks.SecondaryScope > 0 && t > last + 0.01f) { grants++; total += t - last; }
            last = t;
        }

        public void Dispose() { tm.OnTempoChanged -= On; }
    }

    private static IEnumerator MKYoldasScenario()
    {
        report["schema"] = "tb.mk-yoldas/1";
        report["generatedAt"] = DateTime.Now.ToString("s");
        yield return Until(() => Player() != null && SaveManager.Instance != null, 60);
        if (Player() == null || SaveManager.Instance == null) { Check("oyunAcildi", false); yield break; }
        keepAlive = true;
        string saveDir = (string)typeof(SaveManager).GetProperty("SaveDirectory", Hidden).GetValue(SaveManager.Instance);
        Check("mky:kayitKlasoruAyri", IsSafeName(Path.GetFileName(saveDir)), Path.GetFileName(saveDir));
        if (!IsSafeName(Path.GetFileName(saveDir))) yield break;
        foreach (string f in Directory.GetFiles(saveDir, "save*")) File.Delete(f);
        SaveManager.Instance.Load();
        IliskiSaveState all = IliskiService.Data;
        Check("mky:iliskiKaydi", all != null);
        if (all == null) yield break;
        foreach (string id in NpcIds.Companions)
        {
            NpcBondState s = all.Get(id);
            s.unlocked = true;
            s.companionXp = 0f; // seviye 1: imzasiz temel davranis (birlikte bitirme -tbIliski'de)
            s.injuredThroughDay = -1;
        }
        IliskiService.Save();

        // Gercek kosu odasi (CompanionField ve RoomManager dalgasi gercek).
        Debug.Log("[MKYoldas] kosu"); report["adim"] = "kosu";
        SceneManager.LoadScene("Hub");
        yield return Until(() => Find<HubManager>() != null && Player() != null, 15);
        yield return Seconds(1.0);
        if (!AstralGameplayLook.Wanted) yield return F8();
        yield return Seconds(0.5);
        HubManager hub = Find<HubManager>();
        if (hub == null) { Check("mky:hub", false); yield break; }
        hub.StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && CompanionField.Current != null
            && RoomManager.Instance != null && RoomManager.Instance.isRoomActive, 20);
        yield return Until(() => Living().Count > 0, 6);
        yield return Seconds(1.0);
        Check("mky:kosuOdasi", CompanionField.Current != null && Living().Count > 0, Living().Count);
        if (CompanionField.Current == null || Living().Count == 0) yield break;

        yield return MKYoldasOdul();
        if (EconomyManager.Instance != null) EconomyManager.Instance.EndRun(false, true);
        yield return MKYoldasK35(all);
        Check("mky:senaryoBitti", true);
    }

    /// <summary>Engelsiz nokta: once istenen yon, sonra ters ve iki dik yon.</summary>
    private static Vector2 MkyNear(Vector2 from, float dist, Vector2 prefer)
    {
        Vector2 n = prefer.normalized;
        foreach (Vector2 d in new[] { n, -n, new Vector2(-n.y, n.x), new Vector2(n.y, -n.x) })
        {
            Vector2 p = from + d * dist;
            if (EnemyLineOfSightUtility.IsClearOfFixedObstacles(p, 0.5f) && EnemyLineOfSightUtility.IsClearOfFixedObstacles(from + d * dist * 0.5f, 0.3f))
                return p;
        }
        return from + n * dist;
    }

    /// <summary>Nokta ve cevresindeki 8 yonde verilen mesafe sabit engelsiz.</summary>
    private static bool MkyOpen(Vector2 c, float dist)
    {
        if (!EnemyLineOfSightUtility.IsClearOfFixedObstacles(c, 0.5f)) return false;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            if (!EnemyLineOfSightUtility.IsClearOfFixedObstacles(c + d * dist, 0.4f)) return false;
        }
        return true;
    }

    private static IEnumerator MKYoldasOdul()
    {
        PlayerCombat pc = Player();
        TempoManager tm = TempoManager.Instance;
        EconomyManager eco = EconomyManager.Instance;
        RoomManager rm = RoomManager.Instance;
        Check("mky:yoneticiler", pc != null && tm != null && eco != null && rm != null && SkillTreeManager.Instance != null);
        if (pc == null || tm == null || eco == null || rm == null || SkillTreeManager.Instance == null) yield break;
        Vector2 P() => pc.transform.position;
        float T2() => tm.tier2Start + 8f;

        // Oyuncu odanin dusmanlarinin ortasina (dogus noktalari acik alandadir); oda acik kalsin diye uzakta bir capa kukla
        // odanin dusman listesine yazilir, odanin kendi dusmanlari temizlenir.
        // Senaryo duzeltmesi (ilk kosu): oyuncunun arkasi duvarsa Elyra'nin iki arka yeri de kapali kalir ve dinlenme yerine
        // (onde) duser; konum denetimi duvar onunde degil, acik alanda olculur. Aday: odanin dusmanlarinin ortasi ve dogus yerleri.
        Vector2 mid = Living().Aggregate(Vector2.zero, (s, e) => s + (Vector2)e.transform.position) / Mathf.Max(1, Living().Count);
        var spots = new List<Vector2> { mid };
        spots.AddRange(Living().Select(e => (Vector2)e.transform.position));
        spots.Add(P());
        Vector2 open = spots.FirstOrDefault(c => MkyOpen(c, 3.2f));
        bool openFound = spots.Any(c => MkyOpen(c, 3.2f));
        if (openFound) PlacePlayer(open);
        report["mky.acikAlan"] = openFound ? "acik merkez " + open : "acik merkez yok";
        yield return Seconds(0.3);
        EnemyBase anchor = SpawnDummy(MkyNear(P(), 10f, Vector2.down));
        yield return Seconds(0.3);
        Check("mky:capa", anchor != null);
        if (anchor == null) yield break;
        rm.activeEnemies.Add(anchor.gameObject);
        for (int i = 0; i < 4 && Living().Count > 1; i++)
        {
            foreach (EnemyBase e in Living()) if (e != anchor) e.TakeDamage(100000f);
            yield return Seconds(0.5);
        }
        Check("mky:odaAcik", rm.isRoomActive && Living().Count == 1, Living().Count);
        tm.FreezeDecay(900f);

        var probe = new KillProbe(pc.gameObject);
        var xp = new Dictionary<string, int>();
        Action<string, int> onXp = (tree, n) => { xp.TryGetValue(tree, out int v); xp[tree] = v + n; };
        var touched = new Dictionary<int, bool>();
        // Ganimet sahipligi: olum olayi (OnEnemyRewardDeath) oldurucu darbenin sonucundan ONCE gelir; tek darbede olen hedefte o
        // anda "dokunuldu" henuz yazilmamistir (LootBehaviourTracker yorumu). Oldurucu darbenin sonucunda, takipcinin kendi
        // kapisiyla (KillOwnership.OwnerOf + OwnerTouches) okunur; bu darbe ganimeti cozdugu icin IsTouched artik bos doner.
        Action<EnemyBase, EnemyDamageResult> onKillBlow = (e, r) =>
        {
            if (e == null || !r.killed) return;
            touched[ThreatBridge.EntityId(e)] = !r.ignored && KillCreditRules.OwnerTouches(KillOwnership.OwnerOf(r.payload));
        };
        Action<EnemyBase> onDeath = e => { };
        // Oyuncuya hasar (ilk kosu: XP -4 = hasarla kademe dususu, O04 T2 altinda): olcum boyunca oyuncu dokunulmaz.
        int tierDrops = 0;
        Action<CombatFact> onTier = f => { if (f.kind == CombatFactKind.TierDown || f.kind == CombatFactKind.TierCrash) tierDrops++; };
        PlayerController mover = pc.GetComponent<PlayerController>();
        if (mover != null) mover.IsInvulnerable = true;
        CombatCore.AddFactListener(onTier);
        EnemyBase.OnAnyDamageResolved += onKillBlow;
        SkillTreeManager.Instance.OnXpGained += onXp;
        EnemyBase.OnEnemyRewardDeath += onDeath;
        var tempo = new MkyTempoProbe(tm);
        var agents = new List<CompanionAgent>();
        int XpO() => xp.TryGetValue(SkillTreeIds.Overdrive, out int v) ? v : 0;
        int XpOther() => xp.Where(p => p.Key != SkillTreeIds.Overdrive).Sum(p => p.Value);
        try
        {
            // ---------------------------------------------------------------- S08 oyuncunun dolayli oldurmesi
            Debug.Log("[MKYoldas] S08"); report["adim"] = "S08";
            // A: O04 yokken dolayli oldurme perk Tempo'su vermez (karsilastirma tabani).
            PerkHooks.SetActivePerks(new List<string>());
            EnemyBase a = SpawnDummy(MkyNear(P(), 3f, Vector2.right), "Enemy_Melee");
            yield return Seconds(0.3);
            int aId = a != null ? ThreatBridge.EntityId(a) : 0;
            if (a != null) a.Stun(20f);
            tm.SetTempoImmediate(T2(), true);
            int g0 = tempo.grants, xo0 = XpO();
            if (a != null) a.TakeSecondaryDamage(100000f, 0f, pc.gameObject);
            yield return KoSettle(() => probe.Indirect(aId) > 0);
            int xpIndirect = XpO() - xo0;
            Check("mky:s08:o04YokkenPerkTempoYok", a != null && probe.Indirect(aId) == 1 && tempo.grants == g0,
                probe.Row(aId) + ", perk Tempo " + (tempo.grants - g0) + ", XP +" + xpIndirect);

            // B: O04 varken (T2) oyuncunun ikincil hasariyla olum: oldurme Tempo'su bir kez.
            PerkHooks.SetActivePerks(new List<string> { "O04" });
            EnemyBase b = SpawnDummy(MkyNear(P(), 3f, Vector2.right), "Enemy_Melee");
            yield return Seconds(0.3);
            int bId = b != null ? ThreatBridge.EntityId(b) : 0;
            if (b != null) b.Stun(20f);
            tm.SetTempoImmediate(T2(), true);
            g0 = tempo.grants;
            float t0 = tempo.total;
            if (b != null) b.TakeSecondaryDamage(100000f, 0f, pc.gameObject);
            yield return KoSettle(() => probe.Indirect(bId) > 0);
            float o04Amount = tempo.total - t0;
            Check("mky:s08:dolayliOldurmeKillTempo", b != null && probe.Indirect(bId) == 1 && probe.Kills(bId) == 0
                && probe.Credit(bId) == KillCreditKind.Indirect && tempo.grants == g0 + 1,
                probe.Row(bId) + ", O04 " + (tempo.grants - g0) + " kez +" + o04Amount.ToString("F2") + " (kademe " + tm.CurrentTier + ")");
            report["mky.o04Tempo"] = o04Amount;

            // C: ayni anda iki olum (tek alan etkisi): iki dolayli oldurme olgusu, tek kok -> O04 ve XP bir kez.
            EnemyBase c1 = SpawnDummy(MkyNear(P(), 3f, Vector2.right), "Enemy_Melee");
            EnemyBase c2 = SpawnDummy(MkyNear(P(), 3f, Vector2.left), "Enemy_Melee");
            yield return Seconds(0.3);
            int c1Id = c1 != null ? ThreatBridge.EntityId(c1) : 0, c2Id = c2 != null ? ThreatBridge.EntityId(c2) : 0;
            if (c1 != null) c1.Stun(20f);
            if (c2 != null) c2.Stun(20f);
            tm.SetTempoImmediate(T2(), true);
            g0 = tempo.grants;
            xo0 = XpO();
            if (c1 != null) c1.TakeSecondaryDamage(100000f, 0f, pc.gameObject);
            if (c2 != null) c2.TakeSecondaryDamage(100000f, 0f, pc.gameObject);
            yield return KoSettle(() => probe.Indirect(c1Id) > 0 && probe.Indirect(c2Id) > 0);
            string aoe = probe.Row(c1Id) + " / " + probe.Row(c2Id) + ", kok " + probe.Root(c1Id) + "/" + probe.Root(c2Id)
                + ", O04 " + (tempo.grants - g0) + ", XP +" + (XpO() - xo0);
            Check("mky:s08:ayniAnTekOdul", c1 != null && c2 != null && probe.Indirect(c1Id) == 1 && probe.Indirect(c2Id) == 1
                && probe.Root(c1Id) == probe.Root(c2Id) && tempo.grants == g0 + 1 && XpO() - xo0 == xpIndirect, aoe);

            // ---------------------------------------------------------------- Elyra: bicak, gercek oldurme, S09 odulleri
            Debug.Log("[MKYoldas] Elyra"); report["adim"] = "Elyra";
            Vector2 enemySide = MkyNear(P(), 2.5f, Vector2.right);
            CompanionAgent elyra = CompanionAgent.Spawn(NpcIds.Elyra, CompanionField.Current, MkyNear(P(), 1.5f, P() - enemySide));
            agents.Add(elyra);
            EnemyBase t = SpawnDummy(enemySide, "Enemy_Melee");
            yield return Seconds(0.3);
            Check("mky:elyra:kurulum", elyra != null && t != null);
            if (elyra == null || t == null) yield break;
            rm.activeEnemies.Add(t.gameObject);
            int tId = ThreatBridge.EntityId(t);
            t.Stun(30f);
            // Yumusatma sahipsiz ikincil hasarla (dokunma ve odul sayilmaz): bicak (6,5) tek atista oldurebilsin.
            for (int i = 0; i < 4 && t.CurrentHealth > 4f; i++) { t.TakeSecondaryDamage(t.CurrentHealth - 3f); yield return null; }
            float softHp = t.CurrentHealth;
            int gold = t.GoldOnDeath;
            bool touchedBefore = LootBehaviourTracker.IsTouched(t);
            tm.SetTempoImmediate(T2(), true);
            g0 = tempo.grants;
            xo0 = XpO();
            int xOther0 = XpOther(), gold0 = eco.runGold, knives0 = elyra.KnivesThrown, pub0 = IndirectKillCredit.PublishedByCredit[(int)KillCreditKind.Companion];
            float endGame = Time.time + 8f;
            double endReal = EditorApplication.timeSinceStartup + 60;
            while (t != null && !t.IsDying && Time.time < endGame && EditorApplication.timeSinceStartup < endReal)
            {
                if (!t.IsStunned) t.Stun(30f);
                yield return null;
            }
            yield return KoSettle(() => probe.Indirect(tId) > 0);
            string elyraRow = probe.Row(tId) + ", can " + softHp.ToString("F1") + ", bicak " + (elyra.KnivesThrown - knives0) + ", vurus " + elyra.Strikes
                + ", hasar " + elyra.DamageDealt.ToString("F1") + ", oldurme " + elyra.Kills;
            Check("mky:elyra:bicakGercekOldurur", probe.Deaths(tId) == 1 && elyra.Kills == 1 && elyra.KnivesThrown > knives0
                && probe.Indirect(tId) == 1 && probe.Kills(tId) == 0 && probe.Credit(tId) == KillCreditKind.Companion
                && IndirectKillCredit.PublishedByCredit[(int)KillCreditKind.Companion] == pub0 + 1, elyraRow);
            Check("mky:s09:yoldasAltinBirKez", gold > 0 && eco.runGold - gold0 == gold, "+" + (eco.runGold - gold0) + " / dusman " + gold);
            Check("mky:s09:yoldasGanimetSahipligi", !touchedBefore && touched.TryGetValue(tId, out bool tt) && tt, "once " + touchedBefore);
            Check("mky:s09:yoldasOldurmeXp", xpIndirect > 0 && XpO() - xo0 == xpIndirect && XpOther() == xOther0,
                "Overdrive +" + (XpO() - xo0) + " (oyuncu dolayli +" + xpIndirect + "), diger agac +" + (XpOther() - xOther0));
            Check("mky:s09:yoldasKillTempo", tempo.grants == g0 + 1, "O04 " + (tempo.grants - g0) + " kez");
            Check("mky:s09:sahteEylemOlgusuYok", probe.Other(tId) == 0 && probe.Primary(tId) == 0, elyraRow);
            report["mky.elyra"] = elyraRow;

            // M19 Elyra konumu: tam canli sersem hedef; oyuncu dururken kipirti yok, oyuncu yer degistirince yetisir.
            EnemyBase t2 = SpawnDummy(MkyNear(P(), 3f, Vector2.right), "Enemy_Melee");
            yield return Seconds(0.3);
            if (t2 != null) { rm.activeEnemies.Add(t2.gameObject); t2.Stun(30f); }
            yield return GameSeconds(2.0f);
            int rp0 = elyra.Reposts, strikes0 = elyra.Strikes;
            float dmg0 = elyra.DamageDealt;
            float maxJitter = 0f;
            Vector2 last = elyra.Position;
            float endStill = Time.time + 3f;
            while (Time.time < endStill)
            {
                if (t2 != null && !t2.IsStunned) t2.Stun(30f);
                maxJitter = Mathf.Max(maxJitter, Vector2.Distance(last, elyra.Position));
                last = elyra.Position;
                yield return null;
            }
            float dPlayer = Vector2.Distance(elyra.Position, P());
            bool behind = t2 != null && Vector2.Dot(elyra.Position - P(), (Vector2)t2.transform.position - P()) < 0f;
            string backOpen = t2 == null ? "-" : string.Join("/", new[] { 1, -1 }.Select(sd =>
            {
                CompanionPoint bp = CompanionPositioning.Post(CompanionRole.ArkadanHasar, new CompanionPoint(P().x, P().y), true,
                    new CompanionPoint(t2.transform.position.x, t2.transform.position.y), sd);
                return EnemyLineOfSightUtility.IsClearOfFixedObstacles(new Vector2(bp.x, bp.y), 0.3f) ? "acik" : "duvar";
            }));
            string still = "arka yerler " + backOpen + ", oyuncuya " + dPlayer.ToString("F2") + ", arkada " + behind + ", 3 sn'de yer degisimi " + (elyra.Reposts - rp0)
                + ", atis " + (elyra.Strikes - strikes0) + ", hasar " + (elyra.DamageDealt - dmg0).ToString("F1");
            Check("mky:m19:elyraArkadaSabit", dPlayer > 1.2f && dPlayer < 4.0f && behind && elyra.Reposts - rp0 <= 1, still);
            Check("mky:m19:elyraAtar", elyra.Strikes - strikes0 >= 1, still);
            Vector2 moveTo = MkyNear(P(), 4f, Vector2.up);
            rp0 = elyra.Reposts;
            PlacePlayer(moveTo);
            yield return GameSeconds(2.5f);
            float toPost = Vector2.Distance(elyra.Position, elyra.Post);
            Check("mky:m19:elyraYetisir", elyra.Reposts > rp0 && toPost < 0.8f && Vector2.Distance(elyra.Position, P()) < 4.5f,
                "yer degisimi " + (elyra.Reposts - rp0) + ", yerine " + toPost.ToString("F2") + ", oyuncuya " + Vector2.Distance(elyra.Position, P()).ToString("F2"));
            report["mky.elyraKonum"] = still;
            if (t2 != null) t2.TakeDamage(100000f);
            Object.Destroy(elyra.gameObject);
            yield return Seconds(0.3);

            // ---------------------------------------------------------------- Lilith: kanattan bitirme, S09
            Debug.Log("[MKYoldas] Lilith"); report["adim"] = "Lilith";
            Vector2 lAt = MkyNear(P(), 3f, Vector2.right);
            EnemyBase l = SpawnDummy(lAt, "Enemy_Melee");
            yield return Seconds(0.3);
            CompanionAgent lilith = CompanionAgent.Spawn(NpcIds.Lilith, CompanionField.Current, MkyNear(P(), 1.2f, P() - lAt));
            agents.Add(lilith);
            Check("mky:lilith:kurulum", l != null && lilith != null);
            if (l == null || lilith == null) yield break;
            rm.activeEnemies.Add(l.gameObject);
            int lId = ThreatBridge.EntityId(l);
            l.Stun(30f);
            tm.SetTempoImmediate(T2(), true);
            g0 = tempo.grants;
            xo0 = XpO();
            xOther0 = XpOther();
            gold0 = eco.runGold;
            int lGold = l.GoldOnDeath;
            Vector2 lPos = l.transform.position;
            float strikeDist = -1f, strikeAcross = 0f;
            endGame = Time.time + 6f;
            endReal = EditorApplication.timeSinceStartup + 45;
            while (Time.time < endGame && EditorApplication.timeSinceStartup < endReal && strikeDist < 0f)
            {
                if (l != null && !l.IsDying) { lPos = l.transform.position; if (!l.IsStunned) l.Stun(30f); }
                if (lilith.Finishes > 0)
                {
                    strikeDist = Vector2.Distance(lilith.Position, lPos);
                    // Kanat: Lilith oyuncu-dusman ekseninin yaninda (oyuncuyla dusmanin arasinda degil).
                    Vector2 axis = (lPos - P()).normalized;
                    strikeAcross = Mathf.Abs(axis.x * (lilith.Position - lPos).y - axis.y * (lilith.Position - lPos).x);
                }
                yield return null;
            }
            yield return KoSettle(() => probe.Indirect(lId) > 0);
            string lRow = probe.Row(lId) + ", bitirme " + lilith.Finishes + ", ortak infaz " + lilith.JointExecutions + ", hedefe " + strikeDist.ToString("F2")
                + ", eksenden " + strikeAcross.ToString("F2");
            Check("mky:lilith:bitirir", lilith.Finishes == 1 && probe.Deaths(lId) == 1 && probe.Indirect(lId) == 1
                && probe.Credit(lId) == KillCreditKind.Companion && probe.Kills(lId) == 0, lRow);
            Check("mky:m19:lilithKanattan", strikeDist > 0.5f && strikeDist < 1.4f && strikeAcross > 0.5f, lRow);
            Check("mky:s09:lilithOdulBirKez", eco.runGold - gold0 == lGold && XpO() - xo0 == xpIndirect && XpOther() == xOther0 && tempo.grants == g0 + 1,
                "altin +" + (eco.runGold - gold0) + "/" + lGold + ", XP +" + (XpO() - xo0) + ", diger +" + (XpOther() - xOther0) + ", O04 " + (tempo.grants - g0));
            Check("mky:s09:lilithSahteInfazYok", probe.Other(lId) == 0 && lilith.JointExecutions == 0, lRow);
            report["mky.lilith"] = lRow;
            Object.Destroy(lilith.gameObject);
            yield return Seconds(0.3);

            // ---------------------------------------------------------------- Ozan: sarki, geride durus, saldiri yok
            Debug.Log("[MKYoldas] Ozan"); report["adim"] = "Ozan";
            Vector2 oAt = MkyNear(P(), 3f, Vector2.right);
            EnemyBase o = SpawnDummy(oAt, "Enemy_Melee");
            yield return Seconds(0.3);
            CompanionAgent ozan = CompanionAgent.Spawn(NpcIds.Ozan, CompanionField.Current, MkyNear(P(), 1.2f, Vector2.left));
            agents.Add(ozan);
            if (o != null) { rm.activeEnemies.Add(o.gameObject); o.Stun(30f); }
            int oId = o != null ? ThreatBridge.EntityId(o) : 0;
            endGame = Time.time + 4.6f;
            while (Time.time < endGame)
            {
                if (o != null && !o.IsStunned) o.Stun(30f);
                yield return null;
            }
            float ozP = Vector2.Distance(ozan.Position, P());
            float ozE = o != null ? Vector2.Distance(ozan.Position, o.transform.position) : -1f, plE = o != null ? Vector2.Distance(P(), o.transform.position) : -1f;
            string oRow = "sarki " + ozan.SongPulses + ", oyuncuya " + ozP.ToString("F2") + ", tehdide " + ozE.ToString("F2") + " (oyuncu " + plE.ToString("F2")
                + "), vurus " + ozan.Strikes + ", olgu " + probe.Other(oId);
            Check("mky:ozan:sarki", ozan.SongPulses >= 1 && ozan.Strikes == 0 && probe.Other(oId) == 0, oRow);
            Check("mky:m19:ozanGeride", ozP > 1.2f && ozP < 3.2f && ozE > plE, oRow);
            report["mky.ozan"] = oRow;
            if (o != null) o.TakeDamage(100000f);
            Object.Destroy(ozan.gameObject);
            yield return Seconds(0.3);

            // ---------------------------------------------------------------- S07 Ors Donusu: duvar sersemletmesi 0,4 sn
            Debug.Log("[MKYoldas] Ors"); report["adim"] = "Ors";
            PerkHooks.SetActivePerks(new List<string>());
            SealBoonRun.ResetRun();
            Grant(BoonId.OrsDonusu);
            // Kademe: EnemyMelee.Stun her sersemletmeyi oyuncunun kademesiyle carpar (tempoConfig.stunDurationMultiplier,
            // T3'te 1,35). Ikinci kosu T3'teydi: 0,4 x 1,35 = 0,54 (Ors'a ozgu degil, sinifin butun sersemletmelerine ortak
            // kural). Ors'un kendi suresi T2'de (carpan 1) olculur; kademe yazilir.
            tm.SetTempoImmediate(T2(), true);
            report["mky.orsKademe"] = tm.CurrentTier.ToString();
            bool wallOk = false, wallShort = false;
            string wallInfo = "denenmedi";
            foreach (Vector2 dir in new[] { Vector2.right, Vector2.left })
            {
                if (wallOk) break;
                EnemyBase w = SpawnDummy(P() + dir * 1.3f, "Enemy_Melee");
                yield return Seconds(0.3);
                if (w == null) { wallInfo = "dusman yok"; break; }
                var wall = new GameObject("mkyDuvar");
                wall.transform.position = (Vector2)w.transform.position + dir * 0.85f;
                wall.AddComponent<BoxCollider2D>().size = new Vector2(0.4f, 4f);
                Physics2D.SyncTransforms();
                var stuns = new List<float>();
                Action<EnemyBase, float> onStun = (e, s) => stuns.Add(s);
                w.OnStunnedDetailed += onStun;
                float hp0 = w.CurrentHealth;
                CombatCore.Publish(CombatFactKind.PerfectParry, CombatCore.Facts.NewRoot(), 0f, 0, 0, ThreatQuality.None, w);
                // Ors duvar denetimi itmeden 0,28 sn sonra (BoonOrsDonusu.Tick); ilk kosu 0,1 sn'de bakiyordu (senaryo hatasi).
                float waitUntil = Time.time + 1.2f;
                double waitReal = EditorApplication.timeSinceStartup + 10;
                while (w != null && stuns.Count == 0 && Time.time < waitUntil && EditorApplication.timeSinceStartup < waitReal) yield return null;
                bool wallStun = stuns.Any(s => Mathf.Abs(s - EffectDamagePolicy.OrsWallStunSeconds) < 0.005f);
                wallInfo = "kademe " + tm.CurrentTier + ", yon " + dir + ", sersemletmeler [" + string.Join(", ", stuns.Select(s => s.ToString("F2"))) + "], can "
                    + hp0.ToString("F0") + " -> " + w.CurrentHealth.ToString("F0");
                wallOk = wallStun && w.IsStunned;
                if (wallOk)
                {
                    yield return GameSeconds(EffectDamagePolicy.OrsWallStunSeconds + 0.25f);
                    wallShort = w != null && !w.IsStunned;
                    wallInfo += ", " + (EffectDamagePolicy.OrsWallStunSeconds + 0.25f).ToString("F2") + " sn sonunda sersem " + (w != null && w.IsStunned);
                }
                if (w != null) { w.OnStunnedDetailed -= onStun; w.TakeDamage(100000f); }
                Object.Destroy(wall);
                yield return Seconds(0.3);
            }
            Check("mky:s07:orsDuvarSersemletmesi", wallOk && Mathf.Approximately(EffectDamagePolicy.OrsWallStunSeconds, 0.4f), wallInfo);
            Check("mky:s07:orsSersemletmeKisa", wallOk && wallShort, wallInfo);
            SealBoonRun.ResetRun();
        }
        finally
        {
            probe.Dispose();
            tempo.Dispose();
            if (SkillTreeManager.Instance != null) SkillTreeManager.Instance.OnXpGained -= onXp;
            EnemyBase.OnEnemyRewardDeath -= onDeath;
            EnemyBase.OnAnyDamageResolved -= onKillBlow;
            CombatCore.RemoveFactListener(onTier);
            if (mover != null) mover.IsInvulnerable = false;
            report["mky.kademeDususu"] = tierDrops;
            foreach (CompanionAgent c in agents) if (c != null) Object.Destroy(c.gameObject);
            if (SkillTreeManager.Instance != null) SkillTreeManager.Instance.RefreshActivePerks();
        }
    }

    /// <summary>K35 iki formda ve tekrarda: Insan formunda gorev kapisi, ev odasi, terk (bayrak yok); Iblis formunda tekrar, basari bir kez.</summary>
    private static IEnumerator MKYoldasK35(IliskiSaveState all)
    {
        Debug.Log("[MKYoldas] K35"); report["adim"] = "K35";
        bool data = ElyraMahalle.Room != null && Resources.Load<GameObject>(ElyraMahalleRules.DecorResourcePath) != null;
        Check("mky:k35:veri", data);
        if (!data) yield break;
        NpcBondState elyra = all.Get(NpcIds.Elyra);
        all.flags.RemoveAll(f => f == ElyraMahalleRules.DoneFlag);
        elyra.questStep = 1;
        elyra.finaleReady = false;
        if (!elyra.promises.Contains("mahalle")) elyra.promises.Add("mahalle");
        elyra.unlocked = true;
        if (elyra.tier < (int)BondTier.Tanidik) elyra.tier = (int)BondTier.Tanidik;
        elyra.injuredThroughDay = -1;
        IliskiService.Save();
        ElyraMahalle.Events.Clear();
        TempoBladeForm form0 = HeroFormState.Current;
        try
        {
            // Kosu 1, Insan (Kirik Boynuz): kapi cikar, ev odasi Elyra'yla; oyuncu kosuyu terk eder -> bayrak yok, gorev acik.
            HeroFormState.SetForm(TempoBladeForm.Human, false);
            yield return K35RunToSlot("mkInsan");
            RewardDoor q1 = ElyraMahalle.OfferedDoor;
            Check("mky:k35:insan:kapi", q1 != null && HeroFormState.IsHuman, ElyraMahalle.LastBlock + ", form " + HeroFormState.Current);
            if (q1 == null) yield break;
            yield return K35Through(q1, true);
            Check("mky:k35:insan:evOdasi", CompanionField.Current != null && CompanionField.Current.HomeRoom && CompanionField.Current.Agent != null
                && CompanionField.Current.Agent.id == NpcIds.Elyra);
            EconomyManager.Instance.EndRun(false, true);
            Check("mky:k35:insan:terkteBayrakYok", !all.HasFlag(ElyraMahalleRules.DoneFlag) && !elyra.finaleReady && ElyraMahalleRules.QuestOpen(all));

            // Kosu 2, Iblis (Kana Teslim): ayni gorev yeniden cikar; temizlenince bayrak bir kez.
            HeroFormState.SetForm(TempoBladeForm.Demon, false);
            yield return K35RunToSlot("mkIblis");
            RewardDoor q2 = ElyraMahalle.OfferedDoor;
            Check("mky:k35:iblis:tekrarKapi", q2 != null && HeroFormState.IsDemon, ElyraMahalle.LastBlock + ", form " + HeroFormState.Current);
            if (q2 == null) yield break;
            yield return K35Through(q2, true);
            Check("mky:k35:iblis:evOdasi", CompanionField.Current != null && CompanionField.Current.HomeRoom && CompanionField.Current.Agent != null);
            yield return ClearRoom("mky:k35:iblis");
            yield return Until(() => IliskiService.Run.activeCompanion == "", 3);
            Check("mky:k35:iblis:bayrakBirKez", all.flags.Count(f => f == ElyraMahalleRules.DoneFlag) == 1 && elyra.finaleReady, string.Join(",", all.flags));
            report["mky.k35Olaylar"] = string.Join(" | ", ElyraMahalle.Events);
            EconomyManager.Instance.EndRun(false, true);
        }
        finally
        {
            HeroFormState.SetForm(form0, false);
            IliskiService.Save();
        }
    }
}
