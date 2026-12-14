using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Hat 3F: Heroine'in Sovalyesi (Iblis rotasi bossu; yazi-masasi-2.md 4.3). Cember (kapinin izi): Sovalye asla disina cikmaz.
/// - Oyuncu disaridaysa mesafeli saldirir (mermi yelpazesi, yer dalgasi, kalkan firlatma); icerideyse hizli ve olumcul
///   (kisa zincir, kombo, gard). Onu yenmek icin iceri girmek gerekir.
/// - Faz 2 (%50): cember daralir; Sovalye daha da az kipirdar; gardi kirilinca cemberden bir adim disari tokezler (tek acik
///   an), sonra kapiya doner.
/// - Olum: son sozu Silahtar'a dairdir; Silahtar'in gorevi icin olay.
/// </summary>
public sealed class KnightScript : BossScript
{
    // ── test okur ──
    public Vector2 Center { get; private set; }
    /// <summary>Ilk cemberin (kapinin izi) merkezi: boss dogusu.</summary>
    public Vector2 Origin { get; private set; }
    /// <summary>S24: faz 2 daralma yonu (sifir: ayni merkez). KnightCircleRules.PickShrinkDir.</summary>
    public Vector2 ShrinkDir { get; private set; }
    public float Radius { get; private set; } = KnightCircleRules.Radius1;
    public float MaxOutside { get; private set; }
    public int RangedMoves { get; private set; }
    public int MeleeMoves { get; private set; }
    public int Stumbles { get; private set; }
    public bool Stumbling => stumbling;
    public Action<KnightScript> OnStumbled;
    /// <summary>Sovalye dustu (3C: Silahtar'in gorevi, adim 2).</summary>
    public static event Action KnightFell;

    // Yoldasa ancak cembere girerse saldirir: hedef secimi 3C'de; burada kanca dogru, uygulamasi 3C (yoldas sistemi yok).
    public override bool TargetsCompanions => true;

    private float phase2At = -1f;
    private int counter;
    private bool stumbling;
    private string want;
    private LineRenderer ring, inner;

    public override void OnBossStarted()
    {
        Center = Origin = transform.position;
        GameObject g = new GameObject("SovalyeCemberi");
        g.transform.SetParent(transform.parent, true);
        ring = Ring(g.transform, Center, Radius, new Color(0.95f, 0.8f, 0.4f, 0.95f), 0.1f);
        inner = Ring(g.transform, Center, Radius - 0.18f, new Color(0.5f, 0.35f, 0.2f, 0.6f), 0.05f);
        root = g;
    }

    private GameObject root;

    private void OnDestroy()
    {
        if (root != null) Destroy(root);
    }

    private void LateUpdate()
    {
        if (Boss == null || Boss.IsDead) return;
        if (Boss.PhaseIndex >= 1 && phase2At >= 0f)
        {
            float r = KnightCircleRules.RadiusAt(1, Time.time - phase2At);
            if (Mathf.Abs(r - Radius) > 0.001f)
            {
                Radius = r;
                Center = KnightCircleRules.CenterAt(Origin, ShrinkDir, r);
                Redraw();
            }
        }
        if (stumbling) return;
        Vector2 at = transform.position;
        Vector2 kept = KnightCircleRules.Keep(at, Center, Radius);
        MaxOutside = Mathf.Max(MaxOutside, Vector2.Distance(at, Center) - (Radius - KnightCircleRules.BodyMargin));
        if ((kept - at).sqrMagnitude > 0.0001f) Boss.PlaceAt(kept);
    }

    // ── M/K (K13): atis hatti ──
    // Saray avlusunda cember merkezi (boss dogusu 0.5, 2) donmus cesmenin hemen kuzeyindedir; disaridaki (giristeki) oyuncuya
    // yelpaze cesmeye carpip sonuyordu (mermi yaricapi 0,5; BossProjectile cevre carpisinda kapanir), yer vurusu (5,5) yetismiyordu:
    // duran oyuncuya 0 isabet. Zorunlu hamle UtilityBrain'in "mermi acik gorus ister" kuralindan gecmedigi icin kural burada:
    // yelpaze yalniz acik atis hattindan atilir; hat yoksa Sovalye CEMBERIN ICINDE hatti olan en yakin noktaya yurur
    // (faz 2'de merkeze en yakin: "daha az kipirdar"). Cemberin hicbir yerinden hat yoksa yelpaze atlanir.
    // S24: faz 2'de ayni merkezli kucuk cemberin hicbir noktasindan hat yoktu (cesme cemberi 2,1 + mermi 0,5; disk 1,95);
    // cember artik hat veren tarafa kayarak daralir (OnPhaseEntered, KnightCircleRules.PickShrinkDir).
    public int VolleysSkippedNoLine { get; private set; }
    public int FiringWalks { get; private set; }
    private bool walking;
    private Vector2 walkSpot, walkPlayerAt;
    private float walkUntil, noSpotUntil;
    private const float WalkTimeout = 2.5f, NoSpotRetry = 1.2f;

    private bool LineFrom(Vector2 bodyAt, Vector2 player)
    {
        Vector2 offset = Boss.VolleyOrigin - (Vector2)transform.position;
        return Boss.VolleyClear(bodyAt + offset, player);
    }

    private bool TryFiringSpot(Vector2 player, out Vector2 spot)
    {
        Vector2 me = transform.position;
        float keep = Mathf.Max(0.05f, Radius - KnightCircleRules.BodyMargin);
        Transform self = transform;
        bool found = CircleSpotRules.Nearest(Center.x, Center.y, keep, me.x, me.y, Boss.PhaseIndex >= 1, 24,
            (x, y) =>
            {
                Vector2 at = new Vector2(x, y);
                return EnemyLineOfSightUtility.IsClearOfFixedObstacles(at, 0.5f, self) && LineFrom(at, player);
            }, out float sx, out float sy);
        spot = new Vector2(sx, sy);
        return found;
    }

    private bool FinalCircleHasLine(Vector2 center, Vector2 player)
    {
        Transform self = transform;
        return CircleSpotRules.Nearest(center.x, center.y, KnightCircleRules.Radius2 - KnightCircleRules.BodyMargin, center.x, center.y,
            true, 24, (x, y) =>
            {
                Vector2 at = new Vector2(x, y);
                return EnemyLineOfSightUtility.IsClearOfFixedObstacles(at, 0.5f, self) && LineFrom(at, player);
            }, out _, out _);
    }

    public override bool TickBrain(float now)
    {
        if (stumbling) return true;
        if (!Boss.IsFree) { walking = false; return false; }
        if (want != null) return false;
        Transform p = Boss.Player;
        if (p == null) return true;
        Vector2 pp = p.position;
        bool inside = KnightCircleRules.Inside(pp, Center, Radius);
        if (inside) walking = false;
        if (walking)
        {
            bool arrived = Vector2.Distance(transform.position, walkSpot) <= 0.25f;
            if (!arrived && now < walkUntil && Vector2.Distance(pp, walkPlayerAt) < 1f)
            {
                Boss.ScriptWalk(walkSpot, 0.15f);
                return true;
            }
            walking = false;
            if (!arrived) noSpotUntil = now + NoSpotRetry;
        }

        string id = KnightCircleRules.Pick(inside, counter);
        if (!Boss.CanUseMoveNow(id)) id = KnightCircleRules.Pick(inside, counter + 1);
        Vector2 me = transform.position;
        if (!inside && Boss.CanUseMoveNow(id) && Boss.IsVolleyMove(id) && !LineFrom(me, pp))
        {
            if (now >= noSpotUntil && TryFiringSpot(pp, out Vector2 spot))
            {
                walking = true;
                walkSpot = spot;
                walkPlayerAt = pp;
                walkUntil = now + WalkTimeout;
                FiringWalks++;
                Boss.ScriptWalk(walkSpot, 0.15f);
                return true;
            }
            // Cemberden hat yok: yelpaze bu tur atlanir, sirada mermisiz hamle varsa o.
            VolleysSkippedNoLine++;
            noSpotUntil = Mathf.Max(noSpotUntil, now + NoSpotRetry);
            id = null;
            string[] pool = KnightCircleRules.OutsideMoves;
            for (int k = 1; k <= pool.Length && id == null; k++)
            {
                string alt = KnightCircleRules.Pick(false, counter + k);
                if (Boss.CanUseMoveNow(alt) && !Boss.IsVolleyMove(alt)) id = alt;
            }
            if (id == null) { counter++; return true; }
        }
        counter++;
        if (!Boss.CanUseMoveNow(id)) return true;
        want = id;
        wantInside = inside;
        if (inside) MeleeMoves++; else RangedMoves++;
        // Iceride yakin, disarida yerinde: govde merkeze doner (kipirdamayan duvar). Yelpazenin atis hattini kapatacaksa donmez.
        if (!inside && Boss.PhaseIndex >= 1)
        {
            Vector2 pulled = Vector2.MoveTowards(me, Center, 0.5f);
            if (!Boss.IsVolleyMove(id) || LineFrom(pulled, pp)) Boss.PlaceAt(pulled);
        }
        return false;
    }

    /// <summary>Disaridaki oyuncuya secilmis hamle bekliyor: Sovalye yerinde (atis noktasinda) durur.</summary>
    public override bool HoldsPosition => want != null && !wantInside;
    private bool wantInside;

    public override string ForcedMoveId(float now, out float windup)
    {
        windup = 0f;
        string id = want;
        want = null;
        return id;
    }

    public override float OnPhaseEntered(int phaseIndex)
    {
        if (phaseIndex == 1)
        {
            phase2At = Time.time;
            // S24: ayni merkezli kucuk cemberden giristeki oyuncuya hat yoksa (saray avlusu: cesme), cember ilk cemberin icinde
            // hat veren tarafa kayarak daralir. Oyuncu cekilmez; Sovalye yine yalniz yurur ve ilk cemberin disina cikmaz.
            Transform p = Boss.Player;
            ShrinkDir = p == null ? Vector2.zero
                : KnightCircleRules.PickShrinkDir(Origin, p.position, 24, c => FinalCircleHasLine(c, p.position));
        }
        return 0f;
    }

    public override void OnGuardBroken()
    {
        if (Boss.PhaseIndex < 1 || stumbling) return;
        StartCoroutine(Stumble());
    }

    public override float GateHealthDamage(float damage, EnemyDamageResult result)
    {
        if (Boss.PhaseIndex >= 1 && !stumbling && (result.didBreak || result.balanceBroke)) StartCoroutine(Stumble());
        return damage;
    }

    private IEnumerator Stumble()
    {
        stumbling = true;
        Stumbles++;
        Boss.CutMove();
        Boss.TellText("Tökezledi");
        Transform p = Boss.Player;
        Vector2 from = transform.position;
        Vector2 to = KnightCircleRules.StumblePoint(from, Center, Radius, p != null ? (Vector2)p.position : Center);
        for (float e = 0f; e < KnightCircleRules.StumbleSeconds; e += Time.deltaTime)
        {
            Boss.PlaceAt(Vector2.Lerp(from, to, e / KnightCircleRules.StumbleSeconds));
            yield return null;
        }
        Boss.PlaceAt(to);
        OnStumbled?.Invoke(this);
        yield return new WaitForSeconds(KnightCircleRules.OpenSeconds);
        // Kapiya doner.
        Vector2 back = KnightCircleRules.Keep(to, Center, Radius);
        for (float e = 0f; e < 0.35f; e += Time.deltaTime)
        {
            if (Boss == null || Boss.IsDead) yield break;
            Boss.PlaceAt(Vector2.Lerp(to, back, e / 0.35f));
            yield return null;
        }
        stumbling = false;
    }

    public override bool OnBossDying()
    {
        if (root != null) Destroy(root);
        KnightFell?.Invoke();
        return false;
    }

    // ── gorunum ──

    private void Redraw()
    {
        SetCircle(ring, Center, Radius);
        SetCircle(inner, Center, Radius - 0.18f);
    }

    private static void SetCircle(LineRenderer l, Vector2 c, float r)
    {
        if (l == null) return;
        for (int i = 0; i < l.positionCount; i++)
        {
            float a = i * Mathf.PI * 2f / l.positionCount;
            l.SetPosition(i, new Vector3(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r, 0f));
        }
    }

    private static Material lineMat;
    private static LineRenderer Ring(Transform parent, Vector2 center, float radius, Color c, float width)
    {
        var g = new GameObject("Halka");
        g.transform.SetParent(parent, true);
        var l = g.AddComponent<LineRenderer>();
        l.useWorldSpace = true;
        l.loop = true;
        l.positionCount = 40;
        SetCircle(l, center, radius);
        l.startWidth = l.endWidth = width;
        l.sharedMaterial = lineMat != null ? lineMat : (lineMat = new Material(Shader.Find("Sprites/Default")));
        l.startColor = l.endColor = c;
        l.sortingOrder = 5;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return l;
    }
}
