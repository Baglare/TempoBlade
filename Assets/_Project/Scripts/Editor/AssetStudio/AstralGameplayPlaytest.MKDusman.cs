using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// M/K teknik iyilestirme (2026-12-14) Play denemesi (-tbMKDusman). Yalniz izole kopya ve batchmode.
/// Dusman/boss hatti (M03, K13, K14, M05) olculeri; oyuncu girdisi surulmez (duran oyuncu). Her satir report[] icinde sayi
/// olarak kalir, lider iki kosuyu karsilastirabilsin:
///  1. K13 Sovalye: Room_Boss_Sovalye, duran oyuncu 30 sn -> oyuncuya gercek isabet (DamageTaken olgusu; mermiler dahil).
///     Oyuncu canı her kare tazelenir (bagisiklik isabetleri gecirdigi icin kullanilmaz).
///  2. Sovalye faz 2 gecisi (can esigi yolu): faza ulasir, cember daralir, boss hamle baslatmaya devam eder.
///  3. K13 Heroine: Room_Boss_Heroine, duran oyuncu 30 sn -> hazirlik baslangici; dolasma (cesme) orani.
///  4. Heroine faz 2 gecisi: ulasir, senaryolu ara biter.
///  5. M03 Tuzakci: Room_01 x 3 tohum x 15 sn (DevScenarioApi.TrapperSweep; takilma bolumleri, en uzun takilma).
///  6. K14 Insan rotasi eliti: Route_Human_Elite; giriste duran oyuncu (pasif olcum) ve elitin 3,5 birim yaninda.
///  7. M05 Ilk Buyuk Boss (Saniye Bekcisi): Room_Boss_Ilk, yarigin obur yaninda duran oyuncuya yaklasir; faz 2 donan alaninin
///     durus noktasi sabit engelin (yarik) disinda.
///  8. M05 Iblis Krali faz 2: heykelin arkasina saklanan oyuncu; yan adim baslar, govde hicbir karede sabit engele girmez.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private sealed class MkDusmanStats
    {
        public int frames, prepares, commits, hits, detourFrames;
        public float damage, minDist = float.MaxValue, maxDist;
        public readonly Dictionary<string, int> perMove = new Dictionary<string, int>();

        public string Moves() => perMove.Count == 0 ? "-" : string.Join(" ", perMove.Select(kv => kv.Key + "x" + kv.Value));
        public override string ToString()
            => "hazirlik " + prepares + " · taahhut " + commits + " · ISABET " + hits + " (" + damage.ToString("0") + " hasar)"
               + " · mesafe " + (frames > 0 ? minDist.ToString("0.0") + ".." + maxDist.ToString("0.0") : "-")
               + " · dolasma " + (frames > 0 ? (100f * detourFrames / frames).ToString("0") + "%" : "-") + " · hamle " + Moves();
    }

    private static int mkDusmanHits;
    private static float mkDusmanDamage;

    private static void MkDusmanOnFact(CombatFact f)
    {
        if (f.kind != CombatFactKind.DamageTaken && f.kind != CombatFactKind.HeavyDamageTaken) return;
        mkDusmanHits++;
        mkDusmanDamage += f.magnitude;
    }

    private static IEnumerator MKDusmanScenario()
    {
        report["schema"] = "tb.mk-dusman/1";
        report["generatedAt"] = System.DateTime.Now.ToString("s");
        yield return Until(() => Player() != null || SceneManager.GetActiveScene().name == "Hub", 60);
        yield return Until(() => DevModeRoot.Instance != null, 20);

        // Hub: bagimsiz test oturumu (gercek kayda dokunulmaz).
        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(1.0);
        bool entered = DevSession.EnterTest(DevProfileKind.Bagimsiz, out string enterWhy);
        Check("mkdusman:testOturumu", entered && DevSession.IsTest, enterWhy);
        if (!DevSession.IsTest) yield break;
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(0.8);
        yield return DevModeEnterGameplay();
        if (DevPlayer.Combat == null) yield break;

        CombatCore.Facts.OnFact += MkDusmanOnFact;
        try
        {
            yield return MkDusmanKnight();
            yield return MkDusmanHeroine();
            yield return MkDusmanTrapper();
            yield return MkDusmanElite();
            yield return MkDusmanKeeper();
            yield return MkDusmanDemonKing();
        }
        finally
        {
            if (CombatCore.Facts != null) CombatCore.Facts.OnFact -= MkDusmanOnFact;
        }
        DevInvestigations.StopAll();
        DevScenarios.Teardown("MKDusman bitti");
        Check("mkdusman:gercekKayitDegismedi", DevSession.VerifyRealUntouched(out string vd), vd);
        Check("mkdusman:gecmisHataYok", errors == 0, errors.ToString());
        Check("senaryoBitti", true);
    }

    // ───────── olcum penceresi: boss (ya da tek dusman) + oyuncu canini tazeleme
    private static IEnumerator MkDusmanWatch(EnemyBrain e, float seconds, MkDusmanStats s)
    {
        int hits0 = mkDusmanHits;
        float dmg0 = mkDusmanDamage;
        EnemyStateMachine m = DevEnemyProbe.Machine(e);
        EnemyBrainState last = m != null ? m.State : EnemyBrainState.Observe;
        string lastMove = null;
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until && e != null && !e.IsDying)
        {
            PlayerCombat pc = DevPlayer.Combat;
            if (pc != null && !pc.IsDead && pc.currentHealth < pc.maxHealth * 0.6f) { pc.currentHealth = pc.maxHealth; pc.UpdateHealthUI(); }
            EnemyBrainState st = m != null ? m.State : EnemyBrainState.Observe;
            string mv = e.CurrentMoveId;
            if (st == EnemyBrainState.Prepare && (last != EnemyBrainState.Prepare || mv != lastMove))
            {
                s.prepares++;
                if (mv != null) s.perMove[mv] = s.perMove.TryGetValue(mv, out int c) ? c + 1 : 1;
            }
            if (st == EnemyBrainState.Commit && (last != EnemyBrainState.Commit || mv != lastMove)) s.commits++;
            last = st; lastMove = mv;
            float d = DevEnemyProbe.PlayerDistance(e);
            s.minDist = Mathf.Min(s.minDist, d); s.maxDist = Mathf.Max(s.maxDist, d);
            if (e is EnemyBoss b && b.DetouringNow) s.detourFrames++;
            s.frames++;
            yield return null;
        }
        s.hits += mkDusmanHits - hits0;
        s.damage += mkDusmanDamage - dmg0;
    }

    private static IEnumerator MkDusmanBoss(string scenarioId, int seed, System.Action<EnemyBoss> found)
    {
        var r = new DevScenarioRunResult();
        yield return DevScenarioApi.Run(scenarioId, seed, 1f, r);
        yield return Until(() => DevBossControl.LivingBoss() != null, 20);
        EnemyBoss b = DevBossControl.LivingBoss();
        if (b != null) yield return Until(() => b == null || !b.IsInScriptedPause, 15);
        DevCharacterOps.SetInvulnerable(false, out _);
        found(b);
    }

    // ───────── 1-2. K13 Sovalye
    private static IEnumerator MkDusmanKnight()
    {
        EnemyBoss boss = null;
        yield return MkDusmanBoss("K13-sovalye", 1313, b => boss = b);
        KnightScript ks = boss != null ? boss.Script as KnightScript : null;
        Check("mkdusman:sovalyeKuruldu", ks != null, boss != null ? boss.name : "boss yok");
        if (ks == null) yield break;

        var s1 = new MkDusmanStats();
        yield return MkDusmanWatch(boss, 30f, s1);
        string k1 = s1 + " · yelpaze yuruyusu " + ks.FiringWalks + " · hatsiz atlanan yelpaze " + ks.VolleysSkippedNoLine
                    + " · disari/iceri " + ks.RangedMoves + "/" + ks.MeleeMoves + " · cember tasmasi " + ks.MaxOutside.ToString("0.00");
        report["mkdusmanSovalyeFaz1"] = k1;
        report["mkdusmanSovalyeFaz1Isabet"] = s1.hits;
        Check("mkdusman:sovalyeDuranaIsabet", s1.hits > 0, k1);
        Check("mkdusman:sovalyeCemberde", ks.MaxOutside <= 0.05f, ks.MaxOutside.ToString("0.00"));

        // Faz 2: gercek gecis (can esigi yolu).
        if (boss == null || boss.IsDead) yield break;
        bool forced = DevBossControl.ForcePhaseReal(boss, 1, out string why);
        yield return Until(() => boss == null || boss.IsDead || boss.PhaseIndex >= 1, 20);
        yield return Until(() => boss == null || boss.IsDead || !boss.IsInScriptedPause, 10);
        int skipped0 = ks.VolleysSkippedNoLine;
        var s2 = new MkDusmanStats();
        if (boss != null && !boss.IsDead) yield return MkDusmanWatch(boss, 15f, s2);
        string k2 = "zorlandi " + forced + " (" + why + ") · faz " + (boss != null ? boss.PhaseIndex + 1 : 0) + " · yaricap " + ks.Radius.ToString("0.00")
                    + " · " + s2 + " · hatsiz atlanan yelpaze +" + (ks.VolleysSkippedNoLine - skipped0);
        report["mkdusmanSovalyeFaz2"] = k2;
        Check("mkdusman:sovalyeFaz2Gecis", boss != null && boss.PhaseIndex >= 1 && ks.Radius < KnightCircleRules.Radius1, k2);
        Check("mkdusman:sovalyeFaz2HamleSurer", s2.prepares > 0, k2);
    }

    // ───────── 3-4. K13 Heroine
    private static IEnumerator MkDusmanHeroine()
    {
        EnemyBoss boss = null;
        yield return MkDusmanBoss("K13-heroine", 1314, b => boss = b);
        HeroineScript hs = boss != null ? boss.Script as HeroineScript : null;
        Check("mkdusman:heroineKuruldu", hs != null, boss != null ? boss.name : "boss yok");
        if (hs == null) yield break;

        var s1 = new MkDusmanStats();
        yield return MkDusmanWatch(boss, 30f, s1);
        report["mkdusmanHeroineFaz1"] = s1.ToString();
        report["mkdusmanHeroineFaz1Hazirlik"] = s1.prepares;
        Check("mkdusman:heroineSaldiriBaslatir", s1.prepares > 0, s1.ToString());
        Check("mkdusman:heroineYaklasir", s1.minDist < 4f, s1.minDist.ToString("0.0"));

        if (boss == null || boss.IsDead) yield break;
        bool forced = DevBossControl.ForcePhaseReal(boss, 1, out string why);
        yield return Until(() => boss == null || boss.IsDead || boss.PhaseIndex >= 1, 20);
        yield return Until(() => boss == null || boss.IsDead || !boss.IsInScriptedPause, 10);
        var s2 = new MkDusmanStats();
        if (boss != null && !boss.IsDead) yield return MkDusmanWatch(boss, 12f, s2);
        string k2 = "zorlandi " + forced + " (" + why + ") · faz " + (boss != null ? boss.PhaseIndex + 1 : 0) + " · " + s2 + " · geri cekilme " + hs.Retreats;
        report["mkdusmanHeroineFaz2"] = k2;
        Check("mkdusman:heroineFaz2Gecis", boss != null && boss.PhaseIndex >= 1 && !boss.IsInScriptedPause, k2);
    }

    // ───────── 5. M03 Tuzakci taramasi (DevMode yardimcisi)
    private static IEnumerator MkDusmanTrapper()
    {
        var results = new List<DevTrapperSweepResult>();
        yield return DevScenarioApi.TrapperSweep(new[] { "Room_01" }, new[] { 303, 304, 305 }, 15f, null, results);
        report["mkdusmanTuzakci"] = string.Join("\n", results.Select(x => x.ToString()));
        int episodes = results.Sum(x => x.episodes);
        float worst = results.Count > 0 ? results.Max(x => x.maxStuckRunSeconds) : -1f;
        float stuckSum = results.Sum(x => x.stuckSeconds);
        report["mkdusmanTuzakciOzet"] = "satir " + results.Count + " · takilma bolumu " + episodes + " · takili toplam " + stuckSum.ToString("0.0") + " sn · en uzun " + worst.ToString("0.0") + " sn";
        Check("mkdusman:tuzakciTaramaKosti", results.Count == 3 && results.All(x => x.samples >= 20 && x.stalled.Length == 0), report["mkdusmanTuzakciOzet"]);
        // Bekci 1,2 sn'de yeni hedef sectirir: kesintisiz takilma 2,5 sn'yi gecmemeli.
        Check("mkdusman:tuzakciUzunTakilmaYok", worst >= 0f && worst <= 2.5f, report["mkdusmanTuzakciOzet"]);
    }

    // ───────── 6. K14 Insan rotasi eliti
    private static IEnumerator MkDusmanElite()
    {
        RoomSO room = DevCatalog.FindRoom("Route_Human_Elite");
        string why = "katalogda yok";
        bool started = room != null && DevEncounter.StartRoom(room, 1414, 0, out why);
        Check("mkdusman:elitOdaKuruldu", started, why);
        if (!started) yield break;
        yield return null;
        yield return Until(() => !DevEncounter.Busy && DevEncounter.InGameplayRoom, 45);
        yield return Until(() => Living().Any(e => e.IsElite), 15);
        DevCharacterOps.SetInvulnerable(true, out _); // olcu hazirlik baslangici: isabet gerekmez, oyuncu olmesin
        EnemyBrain elite = Living().OfType<EnemyBrain>().FirstOrDefault(e => e.IsElite);
        Check("mkdusman:elitVar", elite != null, string.Join(",", Living().Select(e => e.name)));
        if (elite == null) { DevCharacterOps.SetInvulnerable(false, out _); yield break; }

        // Pasif: oyuncu girisinde durur.
        List<EnemyBrain> all = Living().OfType<EnemyBrain>().ToList();
        int inRange = all.Count(e => e.enemyData != null && DevEnemyProbe.PlayerDistance(e) <= e.enemyData.detectionRange);
        var passive = new MkDusmanStats();
        yield return MkDusmanWatch(elite, 10f, passive);
        string p = "dusman " + all.Count + " · algi menzilinde " + inRange + " · elit " + elite.name + " algi " + (elite.enemyData != null ? elite.enemyData.detectionRange : 0f).ToString("0") + " · " + passive;
        report["mkdusmanElitPasif"] = p;

        // Yakin: oyuncu elitin 3,5 birim yanina tasinir.
        bool moved = false;
        PlayerCombat pc = DevPlayer.Combat;
        if (pc != null && elite != null && !elite.IsDying)
        {
            for (int i = 0; i < 8 && !moved; i++)
            {
                Vector2 at = (Vector2)elite.transform.position + (Vector2)(Quaternion.Euler(0f, 0f, i * 45f) * Vector2.left) * 3.5f;
                if (!EnemyLineOfSightUtility.IsPointNavigable(at, 0.3f)) continue;
                Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
                pc.transform.position = new Vector3(at.x, at.y, pc.transform.position.z);
                if (rb != null) { rb.position = at; rb.linearVelocity = Vector2.zero; }
                moved = true;
            }
        }
        var near = new MkDusmanStats();
        if (moved && elite != null && !elite.IsDying) yield return MkDusmanWatch(elite, 10f, near);
        string n = "tasindi " + moved + " · " + near;
        report["mkdusmanElitYakin"] = n;
        report["mkdusmanElitOran"] = "pasif hazirlik " + passive.prepares + " / yakin hazirlik " + near.prepares;
        Check("mkdusman:elitYakindaSaldirir", moved && near.prepares > 0, n);
        DevCharacterOps.SetInvulnerable(false, out _);
    }

    // ───────── ortak: boss odasini kur, yardimci dalgayi odulsuz kaldir, boss girisini bekle
    private static IEnumerator MkDusmanBossRoom(string roomName, int seed, System.Action<EnemyBoss, string> found)
    {
        RoomSO room = DevCatalog.FindRoom(roomName);
        string why = "katalogda yok";
        if (room == null || !DevEncounter.StartRoom(room, seed, 0, out why)) { found(null, why); yield break; }
        yield return null;
        yield return Until(() => !DevEncounter.Busy && DevEncounter.InGameplayRoom, 45);
        float until = Time.realtimeSinceStartup + 25f;
        while (DevBossControl.LivingBoss() == null && Time.realtimeSinceStartup < until)
        {
            foreach (EnemyBase e in new List<EnemyBase>(EnemyBase.ActiveEnemies))
                if (e != null && !(e is EnemyBoss) && !e.IsDying) DevEncounter.Remove(e, out _);
            yield return null;
        }
        EnemyBoss b = DevBossControl.LivingBoss();
        if (b != null) yield return Until(() => b == null || !b.IsInScriptedPause, 15);
        found(b, b != null ? "" : "boss dogmadi");
    }

    // ───────── 7. Ilk Buyuk Boss (Saniye Bekcisi): yarigin obur yani + donan alan durusu
    private static IEnumerator MkDusmanKeeper()
    {
        EnemyBoss boss = null; string why = "";
        yield return MkDusmanBossRoom("Room_Boss_Ilk", 1415, (b, w) => { boss = b; why = w; });
        SecondKeeperScript ks = boss != null ? boss.Script as SecondKeeperScript : null;
        Check("mkdusman:bekciKuruldu", ks != null, why);
        if (ks == null) yield break;
        DevCharacterOps.SetInvulnerable(false, out _);
        var s1 = new MkDusmanStats();
        yield return MkDusmanWatch(boss, 15f, s1);
        report["mkdusmanBekciFaz1"] = s1.ToString();
        // Eski yerel kayma yarigin kuzey kiyisinda (~11 birim) duruyordu.
        Check("mkdusman:bekciYarigiDolasir", s1.minDist < 4f, s1.ToString());
        if (boss == null || boss.IsDead) yield break;

        int fields0 = ks.FieldsPlayed;
        bool forced = DevBossControl.ForcePhaseReal(boss, 1, out string fw);
        yield return Until(() => boss == null || boss.IsDead || ks.FieldsPlayed > fields0, 20);
        yield return Seconds(1.0);
        bool clear = boss != null && EnemyLineOfSightUtility.IsClearOfFixedObstacles(ks.FieldStand, 0.5f, boss.transform);
        bool bodyClear = boss != null && EnemyLineOfSightUtility.IsClearOfFixedObstacles(boss.transform.position, 0.3f, boss.transform);
        string k = "zorlandi " + forced + " (" + fw + ") · alan " + ks.FieldsPlayed + " · durus " + ks.FieldStand.ToString("F1") + " acik " + clear
                   + " · kaydirildi " + ks.StandMoved + " · govde acik " + bodyClear + " · mermi " + ks.FieldBolts;
        report["mkdusmanBekciAlan"] = k;
        Check("mkdusman:bekciAlanDurusuAcik", ks.FieldsPlayed > fields0 && clear && bodyClear, k);
    }

    // ───────── 8. Iblis Krali faz 2: donmus halk arkasinda saklanan oyuncu
    private static IEnumerator MkDusmanDemonKing()
    {
        EnemyBoss boss = null; string why = "";
        yield return MkDusmanBossRoom("Room_Boss_DemonKing", 1416, (b, w) => { boss = b; why = w; });
        DemonKingScript dk = boss != null ? boss.Script as DemonKingScript : null;
        Check("mkdusman:iblisKuruldu", dk != null, why);
        if (dk == null) yield break;
        DevCharacterOps.SetInvulnerable(true, out _); // olcu yan adim ve govde: isabet gerekmez
        bool forced = DevBossControl.ForcePhaseReal(boss, 1, out string fw);
        yield return Until(() => boss == null || boss.IsDead || (boss.PhaseIndex >= 1 && dk.People.Count > 0), 20);
        yield return Until(() => boss == null || boss.IsDead || !boss.IsInScriptedPause, 10);
        if (boss == null || boss.IsDead || dk.People.Count == 0) { Check("mkdusman:iblisFaz2", false, "zorlandi " + forced + " (" + fw + ")"); yield break; }

        // Oyuncu, bossa en yakin (en az 2,5 birim) heykelin tam arkasina.
        PlayerCombat pc = DevPlayer.Combat;
        Vector2 me = boss.transform.position;
        bool placed = false;
        foreach (Vector2 st in dk.People.OrderBy(q => Vector2.Distance(q, me)))
        {
            if (Vector2.Distance(st, me) < 2.5f || pc == null) continue;
            Vector2 at = st + (st - me).normalized * 1.3f;
            if (!EnemyLineOfSightUtility.IsPointNavigable(at, 0.3f)) continue;
            Rigidbody2D rb = pc.GetComponent<Rigidbody2D>();
            pc.transform.position = new Vector3(at.x, at.y, pc.transform.position.z);
            if (rb != null) { rb.position = at; rb.linearVelocity = Vector2.zero; }
            placed = true;
            break;
        }
        int steps0 = dk.SideSteps, held0 = dk.HeldForPeople, overlap = 0, frames = 0;
        float until = Time.realtimeSinceStartup + 6f;
        while (placed && Time.realtimeSinceStartup < until && boss != null && !boss.IsDead)
        {
            if (!EnemyLineOfSightUtility.IsClearOfFixedObstacles(boss.transform.position, 0.3f, boss.transform)) overlap++;
            frames++;
            yield return null;
        }
        string k = "zorlandi " + forced + " · saklandi " + placed + " · yan adim " + (dk.SideSteps - steps0) + " · halk icin bekleme " + (dk.HeldForPeople - held0)
                   + " · saklanis " + dk.Hides.Count + " · engelde govde " + overlap + "/" + frames + " kare";
        report["mkdusmanIblisFaz2"] = k;
        Check("mkdusman:iblisYanAdimBaslar", placed && dk.SideSteps > steps0, k);
        Check("mkdusman:iblisGovdeEngeldeDegil", placed && overlap == 0, k);
        DevCharacterOps.SetInvulnerable(false, out _);
    }
}
