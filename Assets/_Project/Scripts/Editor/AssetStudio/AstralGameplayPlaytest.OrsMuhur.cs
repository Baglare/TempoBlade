using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Hat 3A (-tbOrsMuhur; Docs/design/yazi-masasi-2.md 3.1-3.2): Ors Parcasi ve Mühürlü elit oyunda.
/// Ors: mini boss odasinda Ors dogar; oyuncunun gercek vuruslari sayilir (olay aninda kaydedilir), kapanan sayacin plani
/// kaydedilen isabetlerden saf kurala (AnvilTally.BuildPlan) birebir uyar, darbeler oyuncunun araligiyla gelir; butun
/// darbeler Kusursuz Parry'lenince Ors sendeler ve sonraki iki isabeti saymaz; agir tek isabet tek yavas darbe; yoldas
/// isabeti planin hedefini degistirir (veri); faz 2'de son darbe kizildir (Parry'lenemez). Okunurluk: kalp isiklari
/// sayaci gosterir (kare kare olcum).
/// Mühürlü elit: armagan yokken muhursuz; son armaganin Muhurdar'i muhurlenir; Saat hazirligi kisaltir (taban ustunde),
/// Ors sarsintiyi ve gard baskisini artirir, Koro her ucuncu saldiriyi yankilar, Kuyu hazirlikta ceker; TempoPedia.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    // Olay aninda kaydedilen olcumler (canli nesneyi bir kare sonra okumak yerine).
    private static readonly List<(float t, int count, bool counted)> h3aHits = new List<(float, int, bool)>();
    private static readonly List<List<AnvilTally.Blow>> h3aPlans = new List<List<AnvilTally.Blow>>();
    private static readonly List<int> h3aPlanTargets = new List<int>();
    private static readonly List<List<AnvilTally.Hit>> h3aPlanHits = new List<List<AnvilTally.Hit>>();
    private static readonly List<(int index, ThreatOutcome o, bool crimson, float windup, float t)> h3aBlows = new List<(int, ThreatOutcome, bool, float, float)>();
    private static readonly List<(bool staggered, int parryable, int perfect, bool crimsonLanded)> h3aEnds = new List<(bool, int, int, bool)>();
    private static readonly List<(float hitAt, bool heavy, string id)> h3aTele = new List<(float, bool, string)>();
    private static readonly List<float> h3aParryAt = new List<float>();
    // Tani: Parry basisi (an, darbeye kalan, kare suresi) ve boss tehditlerinin savunma olgulari (olay aninda).
    private static readonly List<string> h3aParryLog = new List<string>();
    private static bool h3aParry;
    private static EnemyBoss h3aBoss;
    private static readonly List<AnvilTally.Hit> h3aPending = new List<AnvilTally.Hit>();
    // Ors klipleri: uyari aninda oynayan klip ve klibin ani (surucu uyariyi testten once isler).
    private static readonly List<(string id, string clip, float at01)> h3aClips = new List<(string, string, float)>();
    private const string OrsHammerClip = "Enemy_OrsParcasi_Overhead";
    private const string OrsStaggerClip = "Enemy_OrsParcasi_Stagger";
    private const string OrsPhaseClip = "Enemy_OrsParcasi_PhaseShift";

    private static CombatAnimationPlayer H3aClipPlayer()
    {
        EnemyAnimatorDriver d = h3aBoss != null ? h3aBoss.GetComponentInChildren<EnemyAnimatorDriver>(true) : null;
        return d != null ? d.clipPlayer : null;
    }

    private static string H3aClipName()
    {
        CombatAnimationPlayer cp = H3aClipPlayer();
        return cp != null && cp.CurrentClip != null ? cp.CurrentClip.name : "";
    }

    private static void H3aOnHit(EnemyBoss b, int count, bool counted, float t)
    {
        if (b != h3aBoss) return;
        h3aHits.Add((t, count, counted));
        // Planin girdisi: olay anindaki sayacin kopyasi (kapanista temizlenir).
        h3aPending.Clear();
        h3aPending.AddRange(b.Anvil.Hits);
    }

    private static void H3aOnPlanned(EnemyBoss b, IReadOnlyList<AnvilTally.Blow> plan, int target)
    {
        if (b != h3aBoss) return;
        h3aPlans.Add(plan.ToList());
        h3aPlanTargets.Add(target);
        h3aPlanHits.Add(h3aPending.ToList());
    }

    private static void H3aOnBlow(EnemyBoss b, int index, ThreatOutcome o, bool crimson, float windup)
    {
        if (b == h3aBoss) h3aBlows.Add((index, o, crimson, windup, Time.time));
    }

    private static void H3aOnEnd(EnemyBoss b, bool staggered, int parryable, int perfect, bool crimsonLanded)
    {
        if (b == h3aBoss) h3aEnds.Add((staggered, parryable, perfect, crimsonLanded));
    }

    private static void H3aOnTele(EnemyAttackInfo i)
    {
        if (i.source != h3aBoss) return;
        float at = Time.time + i.secondsUntilHit;
        h3aTele.Add((at, i.heavy, i.attackId));
        CombatAnimationPlayer cp = H3aClipPlayer();
        h3aClips.Add((i.attackId, H3aClipName(), cp != null ? cp.CurrentClipNormalized : -1f));
        // Kusursuz Parry penceresi basistan sonraki 0,08 sn. Yalniz zincir darbeleri (anvil_*): bas hamlesi "anvil" (cekic
        // kalkar) bir darbe degildir; ona basilan bos Parry'nin cezasi sonraki darbelerin basisini yutar.
        if (h3aParry && !i.heavy && i.attackId != null && i.attackId.StartsWith("anvil_")) h3aParryAt.Add(at);
    }

    private static float h3aPressAt = -9f;
    private static bool h3aPressSeen = true;

    private static void H3aOnFact(CombatFact f)
    {
        if (!h3aParry) return;
        switch (f.kind)
        {
            case CombatFactKind.Parry: case CombatFactKind.PerfectParry: case CombatFactKind.ParryFailed:
            case CombatFactKind.ParryWhiffed: case CombatFactKind.ParryWrongDirection: case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken: case CombatFactKind.AttackBlocked:
                h3aParryLog.Add("olgu " + f.kind + " " + Time.time.ToString("F3") + " tehdit " + f.threatId);
                break;
        }
    }

    private static void H3aClear()
    {
        h3aHits.Clear(); h3aPlans.Clear(); h3aPlanTargets.Clear(); h3aPlanHits.Clear(); h3aBlows.Clear(); h3aEnds.Clear();
        h3aTele.Clear(); h3aParryAt.Clear(); h3aPending.Clear(); h3aParryLog.Clear(); h3aClips.Clear();
    }

    private static IEnumerator OrsMuhurScenario()
    {
        report["schema"] = "tb.ors-muhur/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null, 15);
        yield return Seconds(1.0);
        yield return F8();
        Object.FindAnyObjectByType<HubManager>().StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null, 20);
        keepAlive = true;
        yield return Seconds(1.5);
        yield return ClearRoom("ilkOda");
        SealBoonRun.ResetRun();

        yield return OrsPart();
        yield return SealPart();
        Check("senaryoBitti", true);
    }

    // ═══════════════════════════ Ors Parcasi ═══════════════════════════

    private static void PlacePlayerNear(Vector2 at, Vector2 offset)
    {
        PlayerCombat p = Player();
        Rigidbody2D prb = p.GetComponent<Rigidbody2D>();
        Vector2 to = at + offset;
        if (prb != null) { prb.position = to; prb.linearVelocity = Vector2.zero; }
        p.transform.position = to;
    }

    /// <summary>Verilen araliklarla sol tik (hafif saldiri); oyuncu Ors'e bakar ve yakininda tutulur.</summary>
    private static IEnumerator H3aStrikes(float[] gaps)
    {
        for (int i = 0; i < gaps.Length; i++)
        {
            if (h3aBoss == null || h3aBoss.IsDying) yield break;
            AstralSliceInputRig.PointAtGameplay(h3aBoss.transform.position);
            AstralSliceInputRig.ClickLeft(2);
            yield return Seconds(gaps[i]);
        }
    }

    /// <summary>Plan kapanip zincir bitene kadar bekler; h3aParry acikken her hafif darbeyi Kusursuz Parry'ye calisir.</summary>
    private static IEnumerator H3aVolley(int plansBefore, int endsBefore, double timeout)
    {
        double until = EditorApplication.timeSinceStartup + timeout;
        while (EditorApplication.timeSinceStartup < until && h3aEnds.Count <= endsBefore && h3aBoss != null && !h3aBoss.IsDying)
        {
            if (h3aBoss != null) AstralSliceInputRig.PointAtGameplay(h3aBoss.transform.position);
            // Olculen girdi gecikmesi: pencere basistan ~0,035 sn sonra acilir (h3a-orsmuhur-3 tanisi). Darbeye 0,07 sn kala
            // basilir; pencere darbeden ~0,035 sn once acilir, 0,08 sn'lik Kusursuz pencerenin icinde kalir.
            for (int i = h3aParryAt.Count - 1; i >= 0; i--)
            {
                float left = h3aParryAt[i] - Time.time;
                if (left > 0.07f) continue;
                AstralSliceInputRig.ClickRight(2);
                PlayerCombat pc = Player();
                h3aParryLog.Add("bas " + Time.time.ToString("F3") + " kalan " + left.ToString("F3") + " dt " + Time.deltaTime.ToString("F3")
                                + " saldiri " + (pc != null && pc.IsAttackActionActive));
                h3aParryAt.RemoveAt(i);
                h3aPressAt = Time.time;
                h3aPressSeen = false;
            }
            if (!h3aPressSeen)
            {
                ParrySystem ps = Player() != null ? Player().GetComponent<ParrySystem>() : null;
                if (ps != null && ps.IsParryActive) { h3aPressSeen = true; h3aParryLog.Add("pencere acik +" + (Time.time - h3aPressAt).ToString("F3")); }
                else if (Time.time - h3aPressAt > 0.25f) { h3aPressSeen = true; h3aParryLog.Add("pencere ACILMADI"); }
            }
            // Oyuncu Ors'un dibinde kalsin (darbeler kisa erisimli; uzaklasirsa iska olur).
            if (h3aBoss != null && Vector2.Distance(Player().transform.position, h3aBoss.transform.position) > 1.8f)
                PlacePlayerNear(h3aBoss.transform.position, new Vector2(-1.2f, 0f));
            yield return null;
        }
    }

    private static IEnumerator OrsPart()
    {
        H3aClear();
        var ors = new Dictionary<string, object>();
        report["ors"] = ors;
        yield return StartRoom("Room_MiniBoss.asset", null);
        h3aBoss = Living().OfType<EnemyBoss>().FirstOrDefault();
        EnemySO data = h3aBoss != null ? h3aBoss.EnemyData : null;
        Check("orsDogdu", h3aBoss != null && data != null && data.name == "Enemy_OrsParcasi" && data.combatClass == EnemyCombatClass.MiniBoss,
            data != null ? data.name : "boss yok");
        if (h3aBoss == null) yield break;
        AnvilHeart heart = h3aBoss.GetComponent<AnvilHeart>();
        Check("orsSayaciVeKalbi", h3aBoss.Anvil != null && heart != null);
        if (h3aBoss.Anvil == null) yield break;
        ors["govde"] = h3aBoss.GetComponentInChildren<Iso3DVisual>() != null ? h3aBoss.GetComponentInChildren<Iso3DVisual>().name : "yok";
        // Ors'un kendi seti: uc klip kendinde, gerisi (bekleme, yuruyus, darbe) Boss setinden (yedek).
        var lib = CombatAnimationLibrarySO.Instance;
        CombatAnimationSetSO orsSet = lib != null ? lib.EnemySet(ClashChoreography.EnemyKey(h3aBoss)) : null;
        CombatAnimationSetSO bossSet = lib != null ? lib.EnemySet("Enemy_Boss") : null;
        var idle = orsSet != null ? orsSet.FindStance(StanceKind.Idle) : null;
        var stg = orsSet != null ? orsSet.FindStance(StanceKind.Stagger) : null;
        var phs = orsSet != null ? orsSet.FindStance(StanceKind.PhaseShift) : null;
        var hammer = orsSet != null ? orsSet.FindAttack(AttackMotion.Overhead, "anvil_heavy", -1) : null;
        var light = orsSet != null ? orsSet.FindAttack(AttackMotion.Overhead, "anvil_next", -1) : null;
        ors["set"] = orsSet != null ? orsSet.name + " -> " + (orsSet.fallback != null ? orsSet.fallback.name : "yedek yok") : "yok";
        Check("orsKlip:kendiSetiBossYedekli", orsSet != null && orsSet != bossSet && bossSet != null && orsSet.fallback == bossSet
            && idle != null && idle.clip != null && AssetDatabase.GetAssetPath(idle.clip).Contains("/AstralV2/"), ors["set"]);
        Check("orsKlip:setteUcKlip", stg != null && stg.clip != null && stg.clip.name == OrsStaggerClip && phs != null && phs.clip != null
            && phs.clip.name == OrsPhaseClip && hammer != null && hammer.clip != null && hammer.clip.name == OrsHammerClip
            && hammer.startNormalized == 0f && light != null && light.clip == hammer.clip && light.startNormalized > 0.1f,
            (light != null ? light.startNormalized.ToString("F3") : "-"));

        EnemyBoss.OnAnvilHit += H3aOnHit;
        EnemyBoss.OnAnvilPlanned += H3aOnPlanned;
        EnemyBoss.OnAnvilBlow += H3aOnBlow;
        EnemyBoss.OnAnvilVolleyEnd += H3aOnEnd;
        h3aBoss.OnAttackTelegraphedDetailed += H3aOnTele;
        CombatCore.AddFactListener(H3aOnFact);
        try
        {
            yield return Until(() => !h3aBoss.IsInScriptedPause, 5);
            int playerId = ThreatBridge.EntityId(Player().gameObject);
            float minW = CombatRules.Asset.minWindup, minH = CombatRules.Asset.minHeavyWindup;

            // ── 1) Ritim: uc hafif vurus, kayittan plan, darbeler oyuncunun araligiyla ──
            // Bir vurus iskalarsa (Ors o an kayarsa) iki isabet arasi 1 sn'yi asar ve sayac dogru olarak erken kapanir; bu
            // olcumu bozar, kurali degil. Ors bostayken en cok uc deneme: ilk plan en az iki darbeyse olcum o denemeden.
            int readFrames = 0, readOk = 0, rhythmTry = 0, beatSounds0 = AnvilHeartSound.Plays(AnvilHeartSound.Kind.Beat);
            bool shotCount = false;
            for (; rhythmTry < 3; rhythmTry++)
            {
                yield return Until(() => !h3aBoss.AnvilVolleyActive && !h3aBoss.Anvil.HasPlan && h3aBoss.Anvil.Count == 0
                    && (h3aBoss.BrainState == EnemyBrainState.Observe || h3aBoss.BrainState == EnemyBrainState.Position), 6);
                H3aClear();
                readFrames = 0; readOk = 0;
                PlacePlayerNear(h3aBoss.transform.position, new Vector2(-1.0f, 0f));
                float[] clickAt = { 0f, 0.55f, 1.1f };
                int nextClick = 0;
                // Kare kare: tiklar planlanan anlarda; okunurluk (kalp isiklari = sayac, bir onceki karenin gorseli) her karede.
                for (double t0 = EditorApplication.timeSinceStartup; EditorApplication.timeSinceStartup - t0 < 4.0 && h3aPlans.Count == 0;)
                {
                    double el = EditorApplication.timeSinceStartup - t0;
                    AstralSliceInputRig.PointAtGameplay(h3aBoss.transform.position);
                    if (nextClick < clickAt.Length && el >= clickAt[nextClick]) { AstralSliceInputRig.ClickLeft(2); nextClick++; }
                    int shown = heart != null ? heart.LitPips : -1;
                    int now = h3aBoss.Anvil.Count;
                    yield return null;
                    if (now > 0 && !h3aBoss.Anvil.HasPlan && h3aBoss.Anvil.Count == now)
                    {
                        readFrames++;
                        if (heart != null && heart.LitPips == now) readOk++;
                        if (!shotCount && now >= 2) { shotCount = true; Shot("h3a_ors_sayac"); }
                    }
                    if (Vector2.Distance(Player().transform.position, h3aBoss.transform.position) > 1.8f)
                        PlacePlayerNear(h3aBoss.transform.position, new Vector2(-1.2f, 0f));
                }
                yield return H3aVolley(0, 0, 12);
                if (h3aPlans.Count > 0 && h3aPlans[0].Count >= 2) break;
                yield return Seconds(0.8);
            }
            ors["ritimDenemesi"] = Mathf.Min(rhythmTry + 1, 3);
            List<AnvilTally.Blow> plan = h3aPlans.Count > 0 ? h3aPlans[0] : null;
            List<AnvilTally.Hit> hits = h3aPlanHits.Count > 0 ? h3aPlanHits[0] : null;
            int countedHits = h3aHits.Count(h => h.counted);
            Check("orsSayac:vuruslarSayildi", countedHits >= 2 && hits != null && hits.Count == countedHits, countedHits);
            var expect = new List<AnvilTally.Blow>();
            if (hits != null) AnvilTally.BuildPlan(hits, false, h3aBoss.Anvil.Rules, minW, minH, expect);
            bool planMatches = plan != null && plan.Count == expect.Count && plan.Zip(expect, (x, y) => Mathf.Abs(x.windup - y.windup) < 1e-4f && x.heavy == y.heavy).All(v => v);
            Check("orsRitim:planKayittanBirebir", planMatches, plan != null ? string.Join(",", plan.Select(x => x.windup.ToString("F2"))) : "plan yok");
            Check("orsRitim:hedefOyuncu", h3aPlanTargets.Count > 0 && h3aPlanTargets[0] == playerId);
            var blows1 = h3aBlows.ToList();
            Check("orsRitim:ayniSayidaDarbe", plan != null && blows1.Count == plan.Count, blows1.Count + "/" + (plan != null ? plan.Count : 0));
            // Darbe uyarisi = plan (adil taban ustunde) ve darbeler arasi = isabet araligi (karar araligi payiyla).
            bool windupsOk = plan != null && blows1.Count == plan.Count && blows1.Select((b, i) => Mathf.Abs(b.windup - Mathf.Max(plan[i].windup, minW)) < 0.02f).All(v => v);
            Check("orsRitim:darbeUyarisiPlandan", windupsOk, string.Join(",", blows1.Select(b => b.windup.ToString("F2"))));
            var gapsHit = new List<float>();
            var gapsPlan = new List<float>();
            var gapsBlow = new List<float>();
            float tail = h3aBoss.Anvil.Rules.stepTail;
            var teles = h3aTele.Where(t => t.id != null && t.id.StartsWith("anvil_")).ToList();
            if (hits != null)
                for (int i = 1; i < hits.Count && i < teles.Count; i++)
                {
                    gapsHit.Add(hits[i].time - hits[i - 1].time);
                    gapsPlan.Add(plan != null && i < plan.Count ? Mathf.Max(plan[i].windup, minW) + tail : 99f);
                    gapsBlow.Add(teles[i].hitAt - teles[i - 1].hitAt);
                }
            // Beklenen aralik: hafif adimda isabet araligi (plan = aralik - kuyruk); agir adimda agir uyari tabani uzatir.
            float worst = gapsPlan.Count > 0 ? gapsPlan.Zip(gapsBlow, (a, b) => Mathf.Abs(a - b)).Max() : 99f;
            int lightSteps = 0, lightOk = 0;
            for (int i = 0; i < gapsHit.Count; i++)
            {
                if (plan == null || i + 1 >= plan.Count || plan[i + 1].heavy) continue;
                lightSteps++;
                if (Mathf.Abs(gapsHit[i] - gapsBlow[i]) <= 0.16f) lightOk++;
            }
            ors["planAraliklari"] = gapsPlan.Select(g => g.ToString("F3")).ToList();
            ors["isabetAraliklari"] = gapsHit.Select(g => g.ToString("F3")).ToList();
            ors["darbeAraliklari"] = gapsBlow.Select(g => g.ToString("F3")).ToList();
            ors["ritimEnKotuFark"] = worst;
            Check("orsRitim:darbeAraligiPlanAraligi", gapsPlan.Count > 0 && worst <= 0.16f, worst.ToString("F3"));
            Check("orsRitim:hafifAdimIsabetAraligi", lightSteps > 0 && lightOk == lightSteps, lightOk + "/" + lightSteps);
            ors["okunurlukKareleri"] = readFrames;
            ors["okunurlukUyan"] = readOk;
            Check("orsOkunurluk:kalpIsiklariSayac", readFrames > 0 && readOk >= readFrames * 0.9f, readOk + "/" + readFrames);
            int beatSounds = AnvilHeartSound.Plays(AnvilHeartSound.Kind.Beat) - beatSounds0;
            ors["kalpSesi"] = beatSounds;
            Check("orsOkunurluk:kalpRitmiSesli", beatSounds >= 2 && AnvilHeartSound.Peak(AnvilHeartSound.Kind.Beat) > 0.5f
                && AnvilHeartSound.Peak(AnvilHeartSound.Kind.Crimson) > 0.5f, beatSounds);
            Check("orsRitim:sendelemedi(Perfect yok)", h3aEnds.Count > 0 && !h3aEnds[0].staggered, h3aEnds.Count > 0 ? h3aEnds[0].perfect + "/" + h3aEnds[0].parryable : "son yok");
            yield return Seconds(1.0);

            // ── 2) Kusursuz Parry: butun darbeler Perfect -> sendeler, sonraki iki isabet sayilmaz ──
            int ends = h3aEnds.Count, plans = h3aPlans.Count, hitsBefore = h3aHits.Count;
            bool staggered = false;
            (bool staggered, int parryable, int perfect, bool crimsonLanded) end = default;
            for (int attempt = 0; attempt < 3 && !staggered; attempt++)
            {
                PlacePlayerNear(h3aBoss.transform.position, new Vector2(-1.2f, 0f));
                yield return Until(() => !h3aBoss.AnvilVolleyActive && h3aBoss.BrainState != EnemyBrainState.Prepare && h3aBoss.BrainState != EnemyBrainState.Commit, 4);
                h3aParryAt.Clear();
                h3aParry = true;
                IEnumerator s2 = H3aStrikes(new[] { 0.7f, 0.1f });
                while (s2.MoveNext()) yield return s2.Current;
                int e0 = h3aEnds.Count;
                yield return H3aVolley(h3aPlans.Count, e0, 12);
                h3aParry = false;
                if (h3aEnds.Count > e0)
                {
                    end = h3aEnds[e0];
                    staggered = end.staggered;
                }
                ors["perfDenemesi" + attempt] = end.perfect + "/" + end.parryable + (end.staggered ? " sendeledi" : "");
                if (!staggered) yield return Seconds(1.0);
            }
            Check("orsPerfect:hepsiKusursuzSendeler", staggered, end.perfect + "/" + end.parryable);
            if (staggered)
            {
                yield return Until(() => h3aBoss.BrainState == EnemyBrainState.Staggered, 1.5);
                Check("orsPerfect:sendelemeDurumu", h3aBoss.BrainState == EnemyBrainState.Staggered, h3aBoss.BrainState);
                // Sendeleme klibi: kusursuz zincirin sonunda Ors'un kendi klibi oynar (dize coker, ust yuzu kameraya doner).
                string stg0 = H3aClipName();
                yield return Seconds(0.55);
                string stg1 = H3aClipName();
                ors["sendelemeKlibi"] = stg0 + " / " + stg1;
                Check("orsKlip:sendelemeOynar", stg0 == OrsStaggerClip && stg1 == OrsStaggerClip, ors["sendelemeKlibi"]);
                Shot("h3a_ors_sendeledi");
                int before = h3aHits.Count;
                IEnumerator s3 = H3aStrikes(new[] { 0.5f, 0.5f, 0.5f });
                while (s3.MoveNext()) yield return s3.Current;
                var after = h3aHits.Skip(before).ToList();
                Check("orsPerfect:ilkIkiIsabetSayilmaz", after.Count >= 3 && !after[0].counted && !after[1].counted && after[2].counted,
                    string.Join(",", after.Select(h => h.counted ? "1" : "0")));
                yield return H3aVolley(h3aPlans.Count, h3aEnds.Count, 12);
            }
            yield return Seconds(0.8);

            // ── 3) Agir tek isabet ve yoldas isabeti (3C verisi): AnvilNoteHit ──
            yield return Until(() => !h3aBoss.AnvilVolleyActive && !h3aBoss.Anvil.HasPlan && h3aBoss.Anvil.Count == 0, 6);
            int p0 = h3aPlans.Count;
            h3aBoss.AnvilNoteHit(playerId, true);
            yield return Until(() => h3aPlans.Count > p0, 3);
            var heavyPlan = h3aPlans.Count > p0 ? h3aPlans[p0] : null;
            // Agir darbenin tam kalkisi: uyarinin ortasinda balyoz tepede asili (goruntu).
            int heavyTele = h3aTele.Count;
            yield return Until(() => h3aTele.Skip(heavyTele).Any(t => t.id != null && t.id.StartsWith("anvil_heavy")), 4);
            yield return Seconds(0.5);
            Shot("h3a_ors_klip_agirKalkis");
            Check("orsAgir:tekYavasAgirDarbe", heavyPlan != null && heavyPlan.Count == 1 && heavyPlan[0].heavy
                && heavyPlan[0].windup >= h3aBoss.Anvil.Rules.firstHeavy - 1e-3f && !heavyPlan[0].crimson,
                heavyPlan != null ? heavyPlan.Count + " " + (heavyPlan.Count > 0 ? heavyPlan[0].windup.ToString("F2") : "") : "plan yok");
            yield return H3aVolley(p0, h3aEnds.Count, 10);
            yield return Until(() => !h3aBoss.AnvilVolleyActive && !h3aBoss.Anvil.HasPlan && h3aBoss.Anvil.Count == 0, 6);
            int p1 = h3aPlans.Count;
            const int companion = 424242;
            h3aBoss.AnvilNoteHit(playerId, false);
            yield return Seconds(0.3);
            h3aBoss.AnvilNoteHit(companion, false);
            yield return Until(() => h3aPlans.Count > p1, 3);
            Check("orsYoldas:hedefSonVuran", h3aPlanTargets.Count > p1 && h3aPlanTargets[p1] == companion && h3aPlans[p1].Count == 2);
            yield return H3aVolley(p1, h3aEnds.Count, 10);

            // ── 4) Faz 2: +1 kizil darbe, sonda, Parry'lenemez ──
            yield return Until(() => !h3aBoss.AnvilVolleyActive, 6);
            h3aBoss.TakeDamage(h3aBoss.MaxHealth * 0.6f);
            yield return Until(() => h3aBoss.AnvilPhase2, 3);
            Check("orsFaz2:gecti", h3aBoss.AnvilPhase2);
            // Faz gecisi klibi senaryolu aranin cogunu kaplar (2 sn; klip %92'de birakilir).
            int pauseFrames = 0, phaseFrames = 0;
            bool shotPhase = false;
            float pause0 = Time.time;
            for (double tp = EditorApplication.timeSinceStartup; EditorApplication.timeSinceStartup - tp < 5.0 && h3aBoss.IsInScriptedPause;)
            {
                pauseFrames++;
                if (H3aClipName() == OrsPhaseClip) phaseFrames++;
                if (!shotPhase && Time.time - pause0 > 1.25f) { shotPhase = true; Shot("h3a_ors_klip_fazGecisi"); }
                yield return null;
            }
            ors["fazGecisKlibi"] = phaseFrames + "/" + pauseFrames;
            Check("orsKlip:fazGecisiOynar", pauseFrames > 0 && phaseFrames >= pauseFrames * 0.75f, ors["fazGecisKlibi"]);
            yield return Seconds(0.3);
            int p2 = h3aPlans.Count, t2 = h3aTele.Count, b2 = h3aBlows.Count;
            PlacePlayerNear(h3aBoss.transform.position, new Vector2(-1.2f, 0f));
            IEnumerator s4 = H3aStrikes(new[] { 0.6f, 0.1f });
            while (s4.MoveNext()) yield return s4.Current;
            yield return Until(() => h3aPlans.Count > p2, 3);
            var plan2 = h3aPlans.Count > p2 ? h3aPlans[p2] : null;
            int counted2 = h3aPlanHits.Count > p2 ? h3aPlanHits[p2].Count : 0;
            Check("orsFaz2:planArtiKizil", plan2 != null && plan2.Count == counted2 + 1 && plan2[plan2.Count - 1].crimson
                && plan2.Take(plan2.Count - 1).All(b => !b.crimson), plan2 != null ? plan2.Count + "/" + counted2 : "plan yok");
            bool shotChain = false;
            double until2 = EditorApplication.timeSinceStartup + 12;
            int endsBefore = h3aEnds.Count;
            while (EditorApplication.timeSinceStartup < until2 && h3aEnds.Count <= endsBefore && !h3aBoss.IsDying)
            {
                if (!shotChain && h3aBoss.AnvilVolleyActive && h3aBoss.BrainState == EnemyBrainState.Prepare) { shotChain = true; Shot("h3a_ors_zincir_faz2"); }
                if (Vector2.Distance(Player().transform.position, h3aBoss.transform.position) > 1.8f)
                    PlacePlayerNear(h3aBoss.transform.position, new Vector2(-1.2f, 0f));
                yield return null;
            }
            var crimsonTele = h3aTele.Skip(t2).Where(t => t.id != null && t.id.StartsWith("anvil_crimson")).ToList();
            var blows2 = h3aBlows.Skip(b2).ToList();
            Check("orsFaz2:kizilSondaParrylenemez", crimsonTele.Count == 1 && crimsonTele[0].heavy && blows2.Count > 0 && blows2.Last().crimson,
                crimsonTele.Count + " kizil uyari");
            // Cekic kalkisi: her darbe uyarisi Ors'un cekic klibini oynatir; hafif darbe omuz kalkisindan, agir ve kizil bastan.
            var anvilClips = h3aClips.Where(c => c.id != null && c.id.StartsWith("anvil_")).ToList();
            var lightClips = anvilClips.Where(c => c.id.StartsWith("anvil_next")).ToList();
            var fullClips = anvilClips.Where(c => c.id.StartsWith("anvil_heavy") || c.id.StartsWith("anvil_crimson")).ToList();
            ors["darbeKlipleri"] = anvilClips.Select(c => c.id + "=" + c.clip + "@" + c.at01.ToString("F2")).ToList();
            Check("orsKlip:cekicHafifOmuzdan", lightClips.Count > 0 && lightClips.All(c => c.clip == OrsHammerClip && c.at01 > 0.1f),
                lightClips.Count(c => c.clip == OrsHammerClip && c.at01 > 0.1f) + "/" + lightClips.Count);
            Check("orsKlip:cekicAgirVeKizilTamKalkis", fullClips.Count >= 2 && fullClips.Any(c => c.id.StartsWith("anvil_crimson"))
                && fullClips.All(c => c.clip == OrsHammerClip && c.at01 >= 0f && c.at01 < 0.05f),
                fullClips.Count(c => c.clip == OrsHammerClip && c.at01 < 0.05f) + "/" + fullClips.Count);
            ors["faz2Plan"] = plan2 != null ? string.Join(",", plan2.Select(b => (b.crimson ? "K" : b.heavy ? "A" : "H") + b.windup.ToString("F2"))) : "";
            ors["sayilmayan"] = h3aBoss.Anvil.Uncounted;
            ors["kizilKalpSesi"] = AnvilHeartSound.Plays(AnvilHeartSound.Kind.Crimson);
            ors["zincirler"] = h3aEnds.Select(e => e.perfect + "/" + e.parryable + (e.staggered ? "S" : "") + (e.crimsonLanded ? "K" : "")).ToList();
        }
        finally
        {
            EnemyBoss.OnAnvilHit -= H3aOnHit;
            EnemyBoss.OnAnvilPlanned -= H3aOnPlanned;
            EnemyBoss.OnAnvilBlow -= H3aOnBlow;
            EnemyBoss.OnAnvilVolleyEnd -= H3aOnEnd;
            if (h3aBoss != null) h3aBoss.OnAttackTelegraphedDetailed -= H3aOnTele;
            CombatCore.RemoveFactListener(H3aOnFact);
            h3aParry = false;
            ors["parryTanisi"] = h3aParryLog.ToList();
            ors["darbeSonuclari"] = h3aBlows.Select(b => b.index + ":" + b.o + (b.crimson ? "K" : "")).ToList();
        }
        yield return ClearRoom("Room_MiniBoss");
    }

    // ═══════════════════════════ Mühürlü elit ═══════════════════════════

    private static readonly List<(EnemyBase e, int id, float delay)> h3aEchoes = new List<(EnemyBase, int, float)>();
    private static readonly List<(EnemyBase e, bool landed)> h3aEchoHits = new List<(EnemyBase, bool)>();
    private static readonly List<(EnemyBase e, float strength)> h3aJolts = new List<(EnemyBase, float)>();
    private static readonly List<(EnemyBase e, float m, bool preparing)> h3aPulls = new List<(EnemyBase, float, bool)>();
    private static readonly List<(EnemyBase e, float secs, bool heavy)> h3aEliteTele = new List<(EnemyBase, float, bool)>();

    private static void H3aEcho(EnemyBase e, int id, float delay) => h3aEchoes.Add((e, id, delay));
    private static void H3aEchoHit(EnemyBase e, int id, bool landed) => h3aEchoHits.Add((e, landed));
    private static void H3aJolt(EnemyBase e, float s) => h3aJolts.Add((e, s));
    private static void H3aPull(EnemyBase e, float m)
    {
        var brain = e as EnemyBrain;
        h3aPulls.Add((e, m, brain != null && brain.BrainState == EnemyBrainState.Prepare));
    }
    private static void H3aEliteTele(EnemyAttackInfo i) => h3aEliteTele.Add((i.source, i.secondsUntilHit, i.heavy));

    private static EnemyBase H3aElite(Vector2 at, string type = "Melee")
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_" + type + ".prefab");
        var profile = AssetDatabase.LoadAssetAtPath<EliteProfileSO>("Assets/_Project/ScriptableObjects/Enemies/Elite/Elite_" + type + "_Default.asset");
        if (prefab == null || profile == null) return null;
        EnemyBase e = Object.Instantiate(prefab, at, Quaternion.identity).GetComponent<EnemyBase>();
        if (e != null) e.ApplyEliteProfile(profile);
        return e;
    }

    private static IEnumerator SealPart()
    {
        var seal = new Dictionary<string, object>();
        report["muhur"] = seal;
        h3aEchoes.Clear(); h3aEchoHits.Clear(); h3aJolts.Clear(); h3aPulls.Clear(); h3aEliteTele.Clear();
        StrikeEcho.OnEchoScheduled += H3aEcho;
        StrikeEcho.OnEchoResolved += H3aEchoHit;
        EliteSeal.OnHeavierJolt += H3aJolt;
        EliteSeal.OnPulled += H3aPull;
        try
        {
            RoomSO eliteRoom = AssetDatabase.LoadAssetAtPath<RoomSO>("Assets/_Project/ScriptableObjects/Rooms/Room_Elite_Ortak.asset");
            Check("elitOdasiVerisi", eliteRoom != null && RunLayout.KindOf((int)eliteRoom.encounterType, eliteRoom.isBossRoom) == RunRoomKind.Elite);
            Vector2 me = Player().transform.position;

            // ── muhursuz: armagan yok ──
            SealBoonRun.ResetRun();
            EnemyBase plain = H3aElite(me + new Vector2(2.2f, 0f));
            yield return null;
            EliteSeal none = EliteSeal.TryAttachForRoom(plain, eliteRoom);
            Check("muhursuz:armaganYok", SealBoonRun.LastKeeper == -1 && none == null && plain.GetComponent<EliteSeal>() == null
                && plain.transform.Find("MuhurIsareti") == null && plain.IsElite);

            // ── son armaganin Muhurdar'i muhurlenir, isaret Muhurdar'in seklinde ──
            SealBoonRun.Grant(BoonId.GecikmisSes, BoonRarity.Siradan);
            EnemyBase koro = H3aElite(me + new Vector2(-2.2f, 0.4f));
            yield return null;
            EliteSeal ks = EliteSeal.TryAttachForRoom(koro, eliteRoom);
            Check("muhur:sonArmaganKoro", SealBoonRun.LastKeeper == (int)Sealkeeper.Koro && ks != null && ks.Keeper == Sealkeeper.Koro
                && ks.SigilSprite == SealSigils.Keeper(Sealkeeper.Koro), SealBoonRun.LastKeeper);
            SealBoonRun.Grant(BoonId.Agirlasma, BoonRarity.Siradan);
            Check("muhur:sonArmaganDegisti", SealBoonRun.LastKeeper == (int)Sealkeeper.Kuyu);
            yield return Seconds(0.6); // TempoPedia taramasi (0,25 sn)
            TempoPediaSaveState ps = TempoPediaBook.State;
            Check("muhur:tempoPediaSayfasi", ps.HasFlag(PediaRules.SealedEliteFlag) && ps.Count(PediaRules.SealedSeenKey((int)Sealkeeper.Koro)) >= 1);
            Object.Destroy(plain.gameObject);
            Object.Destroy(koro.gameObject);
            yield return null;

            // ── Çatlak Saat: hazirlik -0,2 sn, taban altina inmez ──
            EnemyBase saat = H3aElite(me + new Vector2(2.4f, 0f));
            yield return Seconds(0.3);
            var brain = saat as EnemyBrain;
            MethodInfo fair = typeof(EnemyBrain).GetMethod("FairWindupFor", Hidden);
            var moves = typeof(EnemyBrain).GetField("Moves", Hidden)?.GetValue(brain) as List<AttackDefinition>;
            int cut = 0, wrong = 0;
            if (brain != null && fair != null && moves != null)
            {
                var plainW = moves.Where(m => m.IsAttack).Select(m => (m, w: (float)fair.Invoke(brain, new object[] { m }))).ToList();
                EliteSeal.Attach(saat, Sealkeeper.Saat);
                foreach (var x in plainW)
                {
                    float floor = x.m.IsHeavy ? Mathf.Max(CombatRules.Asset.minWindup, CombatRules.Asset.minHeavyWindup) : CombatRules.Asset.minWindup;
                    float sealedW = (float)fair.Invoke(brain, new object[] { x.m });
                    float want = EliteSealRules.CutWindup(x.w, floor, 0.2f);
                    if (Mathf.Abs(sealedW - want) > 1e-4f || sealedW < floor - 1e-4f) wrong++;
                    if (sealedW < x.w - 0.05f) cut++;
                }
                seal["saatHamle"] = plainW.Count;
            }
            Check("saat:hazirlikKisaTabanUstu", moves != null && wrong == 0 && cut > 0, cut + " kisaldi, " + wrong + " yanlis");
            saat.OnAttackTelegraphedDetailed += H3aEliteTele;
            PlacePlayerNear(saat.transform.position, new Vector2(-1.3f, 0f));
            yield return Seconds(5.0);
            saat.OnAttackTelegraphedDetailed -= H3aEliteTele;
            var st = h3aEliteTele.Where(t => t.e == saat).ToList();
            Check("saat:oyundaUyariTabanUstu", st.Count > 0 && st.All(t => t.secs >= CombatRules.Asset.minWindup - 1e-3f), st.Count + " uyari, en kisa "
                + (st.Count > 0 ? st.Min(t => t.secs).ToString("F2") : "-"));
            Shot("h3a_muhur_saat");
            Object.Destroy(saat.gameObject);
            yield return null;

            // ── Kızıl Örs: gard baskisi x1,4 ve sarsinti ──
            EnemyBase orsE = H3aElite(me + new Vector2(2.4f, 0f));
            EnemyBase orsPlain = H3aElite(me + new Vector2(-2.4f, 0f));
            yield return null;
            EliteSeal.Attach(orsE, Sealkeeper.Ors);
            Check("ors:gardBaskisi", Mathf.Abs(EliteSeal.GuardCostScale(orsE) - 1.4f) < 1e-4f && Mathf.Abs(EliteSeal.GuardCostScale(orsPlain) - 1f) < 1e-4f);
            PlacePlayerNear(orsE.transform.position, new Vector2(-1.2f, 0f));
            yield return Seconds(7.0);
            int joltSealed = h3aJolts.Count(j => j.e == orsE), joltPlain = h3aJolts.Count(j => j.e == orsPlain);
            seal["orsSarsinti"] = joltSealed;
            Check("ors:sarsintiYalnizMuhurlude", joltSealed > 0 && joltPlain == 0, joltSealed + "/" + joltPlain);
            Shot("h3a_muhur_ors");
            Object.Destroy(orsE.gameObject);
            Object.Destroy(orsPlain.gameObject);
            yield return null;

            // ── Yankı Korosu: her ucuncu saldiri 0,5 sn sonra yanki ──
            EnemyBase koroE = H3aElite(me + new Vector2(2.4f, 0f));
            yield return null;
            EliteSeal kseal = EliteSeal.Attach(koroE, Sealkeeper.Koro);
            PlacePlayerNear(koroE.transform.position, new Vector2(-1.2f, 0f));
            bool shotEcho = false;
            for (double until = EditorApplication.timeSinceStartup + 16; EditorApplication.timeSinceStartup < until && kseal.Attacks < 7;)
            {
                if (!shotEcho && h3aEchoes.Any(x => x.e == koroE)) { shotEcho = true; yield return Seconds(0.2); Shot("h3a_muhur_koro_yanki"); }
                if (Vector2.Distance(Player().transform.position, koroE.transform.position) > 2.2f)
                    PlacePlayerNear(koroE.transform.position, new Vector2(-1.2f, 0f));
                yield return null;
            }
            yield return Seconds(0.8);
            var echoes = h3aEchoes.Where(x => x.e == koroE).ToList();
            seal["koroSaldiri"] = kseal.Attacks;
            seal["koroYanki"] = echoes.Count;
            Check("koro:herUcuncuSaldiri", kseal.Attacks >= 3 && echoes.Count == kseal.Attacks / 3, kseal.Attacks + " saldiri, " + echoes.Count + " yanki");
            Check("koro:yarimSaniyeSonra", echoes.Count > 0 && echoes.All(x => x.delay >= 0.5f - 1e-3f), echoes.Count > 0 ? echoes.Min(x => x.delay).ToString("F2") : "-");
            Check("koro:yankiCozuldu", h3aEchoHits.Count(x => x.e == koroE) >= echoes.Count && echoes.Count > 0, h3aEchoHits.Count(x => x.e == koroE));
            Object.Destroy(koroE.gameObject);
            yield return null;

            // ── Dipsiz Kuyu: hazirlikta hafif cekim ──
            EnemyBase kuyu = H3aElite(me + new Vector2(3.6f, 0f));
            yield return null;
            EliteSeal.Attach(kuyu, Sealkeeper.Kuyu);
            PlacePlayerNear(kuyu.transform.position, new Vector2(-3.2f, 0f));
            bool shotPull = false;
            for (double until = EditorApplication.timeSinceStartup + 10; EditorApplication.timeSinceStartup < until;)
            {
                if (!shotPull && h3aPulls.Any(x => x.e == kuyu)) { shotPull = true; Shot("h3a_muhur_kuyu"); }
                if (Vector2.Distance(Player().transform.position, kuyu.transform.position) < 1.6f)
                    PlacePlayerNear(kuyu.transform.position, new Vector2(-3.2f, 0f));
                yield return null;
            }
            var pulls = h3aPulls.Where(x => x.e == kuyu).ToList();
            float meters = pulls.Sum(x => x.m);
            seal["kuyuCekimMetre"] = meters;
            Check("kuyu:hazirliktaCeker", meters > 0.05f && pulls.All(x => x.preparing), meters.ToString("F2") + " m, " + pulls.Count + " kare");
            Object.Destroy(kuyu.gameObject);
            yield return null;
            SealBoonRun.ResetRun();
        }
        finally
        {
            StrikeEcho.OnEchoScheduled -= H3aEcho;
            StrikeEcho.OnEchoResolved -= H3aEchoHit;
            EliteSeal.OnHeavierJolt -= H3aJolt;
            EliteSeal.OnPulled -= H3aPull;
        }
    }
}
