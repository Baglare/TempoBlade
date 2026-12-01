using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// YALNIZ TEST: "ilk saldiri acisi" nereden geliyor? Iki yerlestirme (V1 ve eski dilim testi) iki surucuden (dilim ve normal
/// sahne) AYNI kodla kosulur; acilara gecti/kaldi hukmu verilmez. Her saldirida isinlanma ani, son nisan guncellemesi, beyin
/// gecisleri, hareket kilidi, zaman olcegi, ilk yay ani ve iki tarafin aradaki yer degisimi yazilir.
/// </summary>
public static class AstralAngleExperiment
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly PropertyInfo AimProperty = typeof(EnemyBrain).GetProperty("Aim", Private);
    private static readonly PropertyInfo MotorProperty = typeof(EnemyBrain).GetProperty("Motor", Private);
    private static readonly FieldInfo Behind = typeof(EnemyBrain).GetField("behindSince", Private);
    private static readonly FieldInfo Stunned = typeof(EnemyBase).GetField("isStunned", Private);

    /// <summary>Surucunun mevcut oldugu ve kare ilerleyince sayan salt okur kayitci.</summary>
    private sealed class Recorder
    {
        private readonly PlayerCombat player;
        private readonly EnemyBase enemy;
        private float teleportTime, aimTime, minScale, maxScale, heroPath, heroStep, enemyPath, enemyStep, maxSpeed;
        private int teleportFrame, aimFrame, stunFrames, lockFrames, frames;
        private Vector2 aimWas, heroWas, enemyWas, heroAt, enemyAt;
        private EnemyBrainState stateWas;
        private readonly List<string> states = new List<string>();
        private readonly List<string> angles = new List<string>();

        public Recorder(PlayerCombat p, EnemyBase e)
        {
            player = p;
            enemy = e;
        }

        public Vector2 Aim => enemy is EnemyBrain && AimProperty != null ? (Vector2)AimProperty.GetValue(enemy) : Vector2.zero;
        private EnemyBrainState State => enemy is EnemyBrain b ? b.BrainState : EnemyBrainState.Observe;

        /// <summary>Isinlanma ani ya da bir saldirinin bitisi: sonraki saldiri icin sayaclar buradan baslar.</summary>
        public void Reset(bool teleport)
        {
            if (teleport)
            {
                teleportTime = Time.time;
                teleportFrame = Time.frameCount;
            }
            aimWas = Aim;
            aimTime = Time.time;
            aimFrame = Time.frameCount;
            heroWas = heroAt = player.transform.position;
            enemyWas = enemyAt = enemy.transform.position;
            heroPath = heroStep = enemyPath = enemyStep = maxSpeed = 0f;
            minScale = maxScale = Time.timeScale;
            stunFrames = lockFrames = frames = 0;
            stateWas = State;
            states.Clear();
            states.Add(stateWas.ToString());
            angles.Clear();
        }

        public void Frame()
        {
            frames++;
            Vector2 aim = Aim, hero = player.transform.position, me = enemy.transform.position;
            if (Vector2.Angle(aim, aimWas) > 0.01f)
            {
                aimTime = Time.time;
                aimFrame = Time.frameCount;
            }
            aimWas = aim;
            float step = Vector2.Distance(hero, heroWas);
            heroPath += step;
            heroStep = Mathf.Max(heroStep, step);
            step = Vector2.Distance(me, enemyWas);
            enemyPath += step;
            enemyStep = Mathf.Max(enemyStep, step);
            heroWas = hero;
            enemyWas = me;
            minScale = Mathf.Min(minScale, Time.timeScale);
            maxScale = Mathf.Max(maxScale, Time.timeScale);
            if (Stunned != null && (bool)Stunned.GetValue(enemy)) stunFrames++;
            Rigidbody2D body = enemy.GetComponent<Rigidbody2D>();
            if (body == null || !body.simulated || (body.constraints & RigidbodyConstraints2D.FreezePosition) != 0 || !enemy.enabled) lockFrames++;
            if (MotorProperty != null && MotorProperty.GetValue(enemy) is EnemyLocomotion motor) maxSpeed = Mathf.Max(maxSpeed, motor.Velocity.magnitude);
            EnemyBrainState s = State;
            if (s != stateWas && states.Count < 14) states.Add("+" + (Time.time - teleportTime).ToString("F2") + " " + s);
            stateWas = s;
            angles.Add(Vector2.Angle(aim, hero - me).ToString("F0"));
            if (angles.Count > 12) angles.RemoveAt(0);
        }

        public Dictionary<string, object> Describe(string cell, int set, int attack, EnemyAttackTelegraph.WedgeState w, float aimBefore)
        {
            Vector2 toPlayer = player.transform.position - enemy.transform.position;
            return new Dictionary<string, object>
            {
                ["cell"] = cell, ["set"] = set, ["attack"] = attack, ["type"] = enemy.GetType().Name,
                ["firstAngle"] = Vector2.Angle(w.direction, toPlayer), ["aimAngleBefore"] = aimBefore,
                ["arc"] = w.arcDegrees, ["distance"] = toPlayer.magnitude, ["sliceActive"] = AstralSlice.Active,
                ["teleportFrame"] = teleportFrame, ["firstWedgeFrame"] = Time.frameCount,
                ["secondsSinceTeleport"] = Time.time - teleportTime, ["framesSinceLastAimChange"] = Time.frameCount - aimFrame,
                ["secondsSinceLastAimChange"] = Time.time - aimTime, ["brainNow"] = State.ToString(), ["brainPath"] = string.Join(" > ", states),
                ["aimToHeroLastFrames"] = string.Join(" ", angles), ["recordedFrames"] = frames,
                ["behindForSeconds"] = Behind != null && (float)Behind.GetValue(enemy) >= 0f ? (object)(Time.time - (float)Behind.GetValue(enemy)) : "yok",
                ["stunnedFrames"] = stunFrames, ["movementLockedFrames"] = lockFrames, ["maxMotorSpeed"] = maxSpeed,
                ["timeScale"] = minScale.ToString("F2") + "-" + maxScale.ToString("F2"),
                ["heroMoved"] = Vector2.Distance(heroAt, player.transform.position), ["heroPath"] = heroPath, ["heroMaxStep"] = heroStep,
                ["enemyMoved"] = Vector2.Distance(enemyAt, enemy.transform.position), ["enemyPath"] = enemyPath, ["enemyMaxStep"] = enemyStep
            };
        }
    }

    /// <summary>
    /// V1 yerlestirmesi: dort kume; her kumede kahraman baslangic yerine, dusman 1,6 m sagina/soluna; 1 sn yay gorulmez,
    /// sonra en cok uc kendi saldirisi. Oteki dusmanlara dokunulmaz.
    /// </summary>
    public static IEnumerable PlacementV1(PlayerCombat player, EnemyBase enemy, string cell, List<object> rows, double seconds)
    {
        int sets = 0;
        double until = EditorApplication.timeSinceStartup + seconds;
        Vector3 home = player.transform.position;
        var recorder = enemy != null ? new Recorder(player, enemy) : null;
        while (enemy != null && !enemy.IsDying && sets < 4 && EditorApplication.timeSinceStartup < until)
        {
            sets++;
            player.transform.position = home;
            float side = sets % 2 == 1 ? 1.6f : -1.6f;
            enemy.transform.position = new Vector3(home.x + side, home.y, enemy.transform.position.z);
            recorder.Reset(true);
            foreach (object o in QuietThenAttacks(player, enemy, recorder, cell, sets, rows, until, () => { })) yield return o;
        }
    }

    /// <summary>
    /// Eski dilim yerlestirmesi: YENI dogan dalga, kahraman merkeze, dusman 1,6 m sagina; oteki dusmanlar her kare uzaga
    /// tasinir; 1 sn yay gorulmez, sonra uc saldiri. fresh: yeni dalgayi baslatir ve yeni dusmanlari bekler.
    /// </summary>
    public static IEnumerable PlacementOld(Func<PlayerCombat> currentPlayer, Func<IEnumerable> fresh, Vector2 center, Vector2 away,
        string cell, List<object> rows, int waves, double seconds)
    {
        double until = EditorApplication.timeSinceStartup + seconds;
        for (int wave = 1; wave <= waves && EditorApplication.timeSinceStartup < until; wave++)
        {
            foreach (object o in fresh()) yield return o;
            PlayerCombat player = currentPlayer();
            EnemyBase enemy = Alive().FirstOrDefault(e => e.GetType().Name == "EnemyMelee");
            if (player == null || enemy == null)
            {
                rows.Add(new Dictionary<string, object> { ["cell"] = cell, ["set"] = wave, ["error"] = "kahraman ya da EnemyMelee yok" });
                continue;
            }
            var recorder = new Recorder(player, enemy);
            player.transform.position = new Vector3(center.x, center.y, player.transform.position.z);
            enemy.transform.position = new Vector3(center.x + 1.6f, center.y, enemy.transform.position.z);
            recorder.Reset(true);
            void KeepAway()
            {
                foreach (EnemyBase e in EnemyBase.ActiveEnemies)
                    if (e != null && !e.IsDying && e != enemy) e.transform.position = new Vector3(away.x, away.y, e.transform.position.z);
            }
            foreach (object o in QuietThenAttacks(player, enemy, recorder, cell, wave, rows, until, KeepAway)) yield return o;
        }
    }

    private static IEnumerable QuietThenAttacks(PlayerCombat player, EnemyBase enemy, Recorder recorder, string cell, int set,
        List<object> rows, double until, Action everyFrame)
    {
        float quietSince = Time.time;
        int frame = Time.frameCount;
        while (Time.time - quietSince < 1f && EditorApplication.timeSinceStartup < until)
        {
            player.currentHealth = player.maxHealth;
            everyFrame();
            yield return null;
            if (player == null || enemy == null || enemy.IsDying) yield break;
            if (Time.frameCount == frame) continue;
            frame = Time.frameCount;
            recorder.Frame();
            EnemyAttackTelegraph q = enemy.GetComponent<EnemyAttackTelegraph>();
            if (q != null && q.TryGetWedge(out _)) quietSince = Time.time;
        }
        float lastAim = -1f;
        bool seen = false;
        int attacks = 0;
        double setUntil = Math.Min(until, EditorApplication.timeSinceStartup + 45.0);
        while (attacks < 3 && EditorApplication.timeSinceStartup < setUntil)
        {
            player.currentHealth = player.maxHealth;
            everyFrame();
            yield return null;
            if (player == null || enemy == null || enemy.IsDying) yield break;
            if (Time.frameCount == frame) continue;
            frame = Time.frameCount;
            recorder.Frame();
            EnemyAttackTelegraph t = enemy.GetComponent<EnemyAttackTelegraph>();
            if (t != null && t.TryGetWedge(out EnemyAttackTelegraph.WedgeState w))
            {
                if (!seen) rows.Add(recorder.Describe(cell, set, ++attacks, w, lastAim));
                seen = true;
            }
            else
            {
                if (seen) recorder.Reset(false); // sonraki saldirinin kaydi bu saldirinin bitisinden baslar
                seen = false;
                lastAim = Vector2.Angle(recorder.Aim, player.transform.position - enemy.transform.position);
            }
        }
    }

    public static List<EnemyBase> Alive() =>
        UnityEngine.Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Exclude).Where(e => e != null && !e.IsDying).ToList();

    /// <summary>Hucre basina saldiri sayisi ve 15 derece ustu ilk acilar (hukum degil, ozet).</summary>
    public static List<object> Summary(List<object> rows) => rows.Cast<Dictionary<string, object>>().Where(r => r.ContainsKey("firstAngle"))
        .GroupBy(r => (string)r["cell"]).Select(g => (object)(g.Key + ": " + g.Count() + " saldiri, ilk aci > 15: "
            + g.Count(r => (float)r["firstAngle"] > 15f) + ", en buyuk " + g.Max(r => (float)r["firstAngle"]).ToString("F1"))).ToList();
}
