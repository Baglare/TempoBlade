#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SLICE_BENCH
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// YALNIZ DENETIM (editor testi ve gelistirme build'i ayni kodu kosar; oyuna davranis eklemez, kimse kendiliginden cagirmaz).
/// Dusmanin KENDI saldirisinda cizilen yay ile mekanik alan karsilastirilir:
///  - hazirlik: dusmanin nisani, - hasar verilebilen kareler: calisan BladeSweep yayinin kendisi (yon, aci, menzil),
///  - solma: savurus bitti, hasar YOK (yay en cok 0,18 sn daha gorunur): fark yalniz sunumdur, AYRI yazilir.
/// Sinir her yerde 1 derece. Sonra kahraman vurus oncesinde yayin ortasina ya da belirgin disina konur: iceride hasar
/// gelmeli, disarida gelmemeli. Sinir bolgesindeki denemeler ayri sayilir, gecmis sayilmaz.
/// </summary>
public static class SliceAttackAudit
{
    private const float Limit = 1f;
    private const float BodyRadius = 0.5f;
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static readonly FieldInfo SweepAim = typeof(BladeSweep).GetField("aimDir", Private);
    private static readonly FieldInfo SweepArc = typeof(BladeSweep).GetField("arcDeg", Private);
    private static readonly FieldInfo SweepOuter = typeof(BladeSweep).GetField("outerRadius", Private);
    private static readonly PropertyInfo BrainAim = typeof(EnemyBrain).GetProperty("Aim", Private);
    private static readonly FieldInfo LegacyMesh = typeof(EnemyAttackTelegraph).GetField("wedgeMesh", Private);

    public sealed class Attack
    {
        public float firstAngle = -1f, aimBefore = -1f;
        public float prepareDiff, damageDiff, damageArcDiff, damageReachGap = float.NaN, fadeDiff, shaderDiff, legacyDiff;
        public int prepareFrames, damageFrames, fadeFrames, undrawn, damageWithoutWedge;
        public string fadeWorstAt = "";
        // Ilk hasar karesindeki geometri ve vurustan sonraki hasar.
        public float hitAngle = -1f, hitDistance = -1f, halfArc, outer;
        public int damage;
        public string placement = "", zone = "";

        public bool DrawnEqualsMechanic => prepareFrames > 0 && damageFrames > 0 && prepareDiff <= Limit && damageDiff <= Limit
            && damageArcDiff <= Limit && shaderDiff <= Limit && legacyDiff <= Limit && undrawn == 0 && damageWithoutWedge == 0;

        public override string ToString()
        {
            var t = new StringBuilder();
            t.Append("ilkAci=").Append(N(firstAngle)).Append(" oncekiNisanAcisi=").Append(N(aimBefore))
                .Append(" hazirlik=").Append(prepareFrames).Append("k/").Append(N(prepareDiff))
                .Append(" hasarKareleri=").Append(damageFrames).Append("k/").Append(N(damageDiff)).Append("/yay").Append(N(damageArcDiff))
                .Append("/menzilFarki").Append(N(damageReachGap))
                .Append(" solma=").Append(fadeFrames).Append("k/").Append(N(fadeDiff)).Append(fadeWorstAt.Length > 0 ? "(" + fadeWorstAt + ")" : "")
                .Append(" shader=").Append(N(shaderDiff)).Append(" eskiAg=").Append(N(legacyDiff))
                .Append(" cizilmeyen=").Append(undrawn).Append(" yaysizHasarKaresi=").Append(damageWithoutWedge)
                .Append(" konum=").Append(placement).Append(" bolge=").Append(zone)
                .Append(" vurusAci=").Append(N(hitAngle)).Append(" mesafe=").Append(N(hitDistance))
                .Append(" yariYay=").Append(N(halfArc)).Append(" dis=").Append(N(outer)).Append(" hasar=").Append(damage);
            return t.ToString();
        }
    }

    public sealed class Result
    {
        public bool quiet, reflection;
        public int living, skippedUnaligned;
        public readonly List<Attack> aligned = new List<Attack>();
        public readonly List<Attack> trials = new List<Attack>();
        public int insideHit, insideMiss, outsideHit, outsideMiss, edge;

        /// <summary>b) nisan 5 derece icindeyken baslayan uc saldiri. Kosul olusmazsa gecmez.</summary>
        public bool AlignedPass
        {
            get
            {
                if (!quiet || aligned.Count < 3) return false;
                foreach (Attack a in aligned) if (a.firstAngle > 15f || !a.DrawnEqualsMechanic) return false;
                return true;
            }
        }

        /// <summary>c) butun saldirilarda (a ve b'den bagimsiz) cizilen yay = mekanik yay.</summary>
        public bool DrawnPass
        {
            get
            {
                if (!reflection || aligned.Count + trials.Count < 6) return false;
                foreach (Attack a in aligned) if (!a.DrawnEqualsMechanic) return false;
                foreach (Attack a in trials) if (!a.DrawnEqualsMechanic) return false;
                return true;
            }
        }

        /// <summary>c) iceride hep hasar, disarida hic hasar; her bolgede en az uc deneme ve tek dusman.</summary>
        public bool AreaPass => living == 1 && insideHit >= 3 && insideMiss == 0 && outsideMiss >= 3 && outsideHit == 0;

        public override string ToString()
        {
            var t = new StringBuilder("sakin=").Append(quiet).Append(" yansima=").Append(reflection).Append(" yakindakiDusman=").Append(living)
                .Append(" hizasizAtlanan=").Append(skippedUnaligned).Append(" iceride(hasar/yok)=").Append(insideHit).Append('/').Append(insideMiss)
                .Append(" disarida(hasar/yok)=").Append(outsideHit).Append('/').Append(outsideMiss).Append(" kenar=").Append(edge);
            for (int i = 0; i < aligned.Count; i++) t.Append("\n b").Append(i + 1).Append(": ").Append(aligned[i]);
            for (int i = 0; i < trials.Count; i++) t.Append("\n c").Append(i + 1).Append(": ").Append(trials[i]);
            return t.ToString();
        }
    }

    private static string N(float v) => v.ToString("F2", CultureInfo.InvariantCulture);

    private static int damageCount;

    private static void OnFact(CombatFact f)
    {
        if (f.IsPrimary && (f.kind == CombatFactKind.DamageTaken || f.kind == CombatFactKind.HeavyDamageTaken)) damageCount++;
    }

    /// <summary>
    /// step: bir kare ilerletir ve LateUpdate'ten SONRA doner. beforeFrame: cagiranin her kare hazirligi (can dolu, hasar acik).
    /// Yalniz denemelerin yerlestirmesi kahramani tasir; dusman yalniz en basta tasinir.
    /// </summary>
    public static IEnumerable Run(SliceRoot root, EnemyBase enemy, Func<IEnumerable> step, Action beforeFrame, Result result, float seconds)
    {
        result.reflection = SweepAim != null && SweepArc != null && SweepOuter != null && BrainAim != null && LegacyMesh != null;
        if (!result.reflection || !(enemy is EnemyBrain) || root.Player == null) yield break;
        damageCount = 0;
        CombatCore.AddFactListener(OnFact);
        try
        {
            Transform hero = root.Player.transform;
            Vector3 home = hero.position;
            enemy.transform.position = new Vector3(home.x + 1.6f, home.y, enemy.transform.position.z);
            float until = Time.realtimeSinceStartup + seconds, quietSince = Time.time;
            while (Time.time - quietSince < 1f && Time.realtimeSinceStartup < until)
            {
                beforeFrame();
                foreach (object o in step()) yield return o;
                if (enemy == null || enemy.IsDying) yield break;
                EnemyAttackTelegraph q = enemy.GetComponent<EnemyAttackTelegraph>();
                if (q != null && q.TryGetWedge(out _)) quietSince = Time.time;
            }
            result.quiet = Time.time - quietSince >= 1f;
            if (!result.quiet) yield break;

            int attempts = 0;
            while (Time.realtimeSinceStartup < until && enemy != null && !enemy.IsDying && root.Player != null && !root.Player.IsDead)
            {
                bool wantAligned = result.aligned.Count < 3;
                bool done = !wantAligned && result.insideHit + result.insideMiss >= 3 && result.outsideHit + result.outsideMiss >= 3;
                if (done || attempts >= 30) break;
                attempts++;
                bool outside = !wantAligned && result.insideHit + result.insideMiss > result.outsideHit + result.outsideMiss;
                var a = new Attack { placement = wantAligned ? "yerinde" : outside ? "disari" : "iceri" };

                // Kahraman baslangic yerine doner, hasar penceresi (dokunulmazlik) kapanir, yay tamamen soner.
                hero.position = home;
                float restUntil = Time.time + 1.2f;
                while (Time.time < restUntil && Time.realtimeSinceStartup < until)
                {
                    beforeFrame();
                    foreach (object o in step()) yield return o;
                    if (enemy == null || enemy.IsDying) yield break;
                    EnemyAttackTelegraph r = enemy.GetComponent<EnemyAttackTelegraph>();
                    if (r != null && r.TryGetWedge(out _)) restUntil = Mathf.Max(restUntil, Time.time + 0.1f);
                }

                bool seen = false, ended = false, swung = false, wasActive = false, placed = false;
                int damageBefore = damageCount;
                float lastAim = 180f;
                Vector3 placedAt = home;
                while (!ended && Time.realtimeSinceStartup < until)
                {
                    beforeFrame();
                    if (placed && !swung) hero.position = placedAt; // yalniz ilk hasar karesine kadar
                    foreach (object o in step()) yield return o;
                    if (enemy == null || enemy.IsDying || root.Player == null || root.Player.IsDead) yield break;
                    Vector2 toPlayer = hero.position - enemy.transform.position;
                    Vector2 aim = (Vector2)BrainAim.GetValue(enemy);
                    EnemyAttackTelegraph t = enemy.GetComponent<EnemyAttackTelegraph>();
                    EnemyAttackTelegraph.WedgeState w = default;
                    bool wedge = t != null && t.TryGetWedge(out w);
                    EnemyBladeSwing swing = enemy.GetComponent<EnemyBladeSwing>();
                    bool active = swing != null && swing.IsSwinging;
                    // Savurus Update'te taranip ayni karede bitebilir: biten kare de hasar verebilmistir.
                    bool damaging = active || wasActive;
                    wasActive = active;
                    if (!seen)
                    {
                        if (!wedge)
                        {
                            lastAim = Vector2.Angle(aim, toPlayer);
                            continue;
                        }
                        seen = true;
                        a.firstAngle = Vector2.Angle(w.direction, toPlayer);
                        a.aimBefore = lastAim;
                        damageBefore = damageCount;
                    }
                    if (!wedge)
                    {
                        if (damaging) a.damageWithoutWedge++;
                        else ended = true;
                        continue;
                    }

                    if (root.telegraphs != null && root.telegraphs.TryGetDrawn(t, out Vector4 shape, out _, out _))
                        a.shaderDiff = Mathf.Max(a.shaderDiff, Vector2.Angle(w.direction, new Vector2(Mathf.Cos(shape.x), Mathf.Sin(shape.x))));
                    else a.undrawn++;
                    Mesh old = LegacyMesh.GetValue(t) as Mesh;
                    Vector3[] points = old != null ? old.vertices : null;
                    a.legacyDiff = points != null && points.Length > 21 ? Mathf.Max(a.legacyDiff, Vector2.Angle(w.direction, points[21])) : 999f;

                    if (damaging)
                    {
                        BladeSweep sweep = swing.Sweep;
                        Vector2 mechanic = (Vector2)SweepAim.GetValue(sweep);
                        float arc = (float)SweepArc.GetValue(sweep), outer = (float)SweepOuter.GetValue(sweep);
                        a.damageFrames++;
                        a.damageDiff = Mathf.Max(a.damageDiff, Vector2.Angle(mechanic, w.direction));
                        a.damageArcDiff = Mathf.Max(a.damageArcDiff, Mathf.Abs(arc - w.arcDegrees));
                        if (!swung)
                        {
                            a.damageReachGap = w.reach - outer;
                            a.halfArc = arc * 0.5f;
                            a.outer = outer;
                            a.hitAngle = Vector2.Angle(mechanic, toPlayer);
                            a.hitDistance = toPlayer.magnitude;
                        }
                        swung = true;
                    }
                    else if (!swung)
                    {
                        a.prepareFrames++;
                        a.prepareDiff = Mathf.Max(a.prepareDiff, Vector2.Angle(aim, w.direction));
                    }
                    else
                    {
                        a.fadeFrames++;
                        float gap = Vector2.Angle(aim, w.direction);
                        if (gap > a.fadeDiff)
                        {
                            a.fadeDiff = gap;
                            a.fadeWorstAt = "beyin " + ((EnemyBrain)enemy).BrainState + ", savurus bitti";
                        }
                    }

                    // Nisan artik donmusken (vurusa 60 ms kala) kahraman bir kez yerlestirilir.
                    if (!wantAligned && !placed && !w.striking && t.TimeUntilHit < 0.06f)
                    {
                        placed = true;
                        float half = w.arcDegrees * 0.5f, distance = Mathf.Min(1.2f, w.reach * 0.6f);
                        float turn = outside ? Mathf.Min(180f, half + Mathf.Asin(Mathf.Clamp01(BodyRadius / distance)) * Mathf.Rad2Deg + 25f) : 0f;
                        Vector2 at = (Vector2)enemy.transform.position + (Vector2)(Quaternion.Euler(0f, 0f, turn) * w.direction) * distance;
                        placedAt = new Vector3(at.x, at.y, home.z);
                        hero.position = placedAt;
                    }
                }
                if (!seen || !ended) break;
                for (int i = 0; i < 8; i++) // hasar olgusu vurus bitisinden sonra yazilabilir
                {
                    beforeFrame();
                    foreach (object o in step()) yield return o;
                }
                a.damage = damageCount - damageBefore;

                if (wantAligned)
                {
                    if (a.aimBefore > 5f) result.skippedUnaligned++;
                    else result.aligned.Add(a);
                    continue;
                }
                if (!swung)
                {
                    a.zone = "savurus yok"; // iptal: alan denemesi degil ama cizim denetimine girer (hasar karesi yok = gecmez)
                    result.trials.Add(a);
                    continue;
                }
                float spare = Mathf.Asin(Mathf.Clamp01(BodyRadius / Mathf.Max(BodyRadius, a.hitDistance))) * Mathf.Rad2Deg;
                bool inArea = a.hitAngle <= Mathf.Max(0f, a.halfArc - 5f) && a.hitDistance <= a.outer - 0.2f && a.hitDistance > 0.4f;
                bool outArea = a.hitAngle >= a.halfArc + spare + 10f || a.hitDistance >= a.outer + BodyRadius + 0.3f;
                a.zone = inArea ? "ICERI" : outArea ? "DISARI" : "KENAR";
                if (inArea) { if (a.damage > 0) result.insideHit++; else result.insideMiss++; }
                else if (outArea) { if (a.damage > 0) result.outsideHit++; else result.outsideMiss++; }
                else result.edge++;
                result.trials.Add(a);
            }
            int living = 0;
            foreach (EnemyBase e in EnemyBase.ActiveEnemies)
                if (e != null && !e.IsDying && (root.Player == null || Vector2.Distance(e.transform.position, hero.position) < 8f)) living++;
            result.living = living;
            if (root.Player != null) hero.position = home;
        }
        finally
        {
            CombatCore.RemoveFactListener(OnFact);
        }
    }
}
#endif
