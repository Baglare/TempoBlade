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
        Center = transform.position;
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
                Redraw();
            }
        }
        if (stumbling) return;
        Vector2 at = transform.position;
        Vector2 kept = KnightCircleRules.Keep(at, Center, Radius);
        MaxOutside = Mathf.Max(MaxOutside, Vector2.Distance(at, Center) - (Radius - KnightCircleRules.BodyMargin));
        if ((kept - at).sqrMagnitude > 0.0001f) Boss.PlaceAt(kept);
    }

    public override bool TickBrain(float now)
    {
        if (stumbling) return true;
        if (!Boss.IsFree) return false;
        if (want != null) return false;
        Transform p = Boss.Player;
        if (p == null) return true;
        bool inside = KnightCircleRules.Inside(p.position, Center, Radius);
        string id = KnightCircleRules.Pick(inside, counter);
        if (!Boss.CanUseMoveNow(id)) id = KnightCircleRules.Pick(inside, counter + 1);
        counter++;
        if (!Boss.CanUseMoveNow(id)) return true;
        want = id;
        if (inside) MeleeMoves++; else RangedMoves++;
        // Iceride yakin, disarida yerinde: govde merkeze doner (kipirdamayan duvar).
        Vector2 me = transform.position;
        if (!inside && Boss.PhaseIndex >= 1) Boss.PlaceAt(Vector2.MoveTowards(me, Center, 0.5f));
        return false;
    }

    public override string ForcedMoveId(float now, out float windup)
    {
        windup = 0f;
        string id = want;
        want = null;
        return id;
    }

    public override float OnPhaseEntered(int phaseIndex)
    {
        if (phaseIndex == 1) phase2At = Time.time;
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
