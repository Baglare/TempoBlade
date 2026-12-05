using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hat 3F: Kralin Komutani (Insan rotasi bossu; yazi-masasi-2.md 4.2). Dovusmez, komuta eder.
/// - Faz 1: arenanin gerisinde durur; yalniz oyuncu dibine gelirse kisa savunma kombosu. Asil saldiri emirdir: bayragini
///   ayaginin dibine vurur (uyari), yere emir isareti koyar ("Kusat!", "Kes!", "Geri!"); uyari biterse askerler (odadaki
///   dusmanlar) emir noktalarina yonelir (Hat 3D Rally). Uyari sirasinda Parry'lenir ya da gardi kirilirsa emir iptal olur ve
///   askerler 1,5 sn sasirir. Asker azalinca cagirir.
/// - Faz 2 (%50): askerler muhafiz olur (Komutan'in dibine); Komutan yakin dovuse iner (yari hizli, disiplinli). Kisa faz.
/// - Olum: muhurlu emir kagidini dusurur (Lilith'in gorevi 3C'de; burada esya ve olay).
/// </summary>
public sealed class CommanderScript : BossScript
{
    // ── test okur ──
    public int OrdersIssued { get; private set; }
    public int OrdersExecuted { get; private set; }
    public int OrdersBroken { get; private set; }
    public int SoldiersConfused { get; private set; }
    public CommanderOrder? LastOrder { get; private set; }
    public readonly List<Vector2> OrderPoints = new List<Vector2>();
    public bool Ordering => ordering;
    public Vector2 Rear { get; private set; }
    public GameObject OrderPaper { get; private set; }
    public Action<CommanderScript> OnOrderIssued, OnOrderExecuted, OnOrderBroken;
    /// <summary>Emir kagidi dustu (3C: Lilith'in gorevi).</summary>
    public static event Action<Vector2> OrderPaperDropped;
    /// <summary>Yoldas konumu saglayicisi (3C baglar; yoksa "Yanindakini al!" verilmez).</summary>
    public static Func<Transform> CompanionProvider;

    public override bool TargetsCompanions => true; // emirle yoldasa yuklenir (iliski-sistemi 5.7)

    private const string OrderMove = "ground_slam";
    private static int ownerSeq = 7300;
    private readonly int owner = ++ownerSeq;
    private int Owner => owner;
    private bool ordering, committed;
    private float nextOrderAt, nextSummonAt, nextDefendAt, orderStartedAt;
    private string want;
    private float wantWindup;
    private readonly List<GameObject> markers = new List<GameObject>();
    private Vector2 lastPlayerPos;
    private Vector2 playerVelocity;
    private EnemyBrainState lastState;
    // Dogdugu yerden arka noktaya once yurur; emir ve cagirma saatleri varinca baslar.
    private bool posted;
    private float bestRearDist = float.MaxValue, rearProgressAt;
    private const float PostSpeed = 4.5f, PostStuckSeconds = 1.5f;

    /// <summary>Arka noktaya vardi mi (takilirsa durdugu yer arka nokta olur).</summary>
    public bool Posted => posted;

    public override void OnBossStarted()
    {
        Transform p = Boss.Player;
        Rear = CommanderOrders.RearPoint(BossArena.Bounds, p != null ? (Vector2)p.position : BossArena.Bounds.center);
        nextOrderAt = Time.time + 2.0f;
        nextSummonAt = Time.time + 0.5f;
        rearProgressAt = Time.time;
        if (p != null) lastPlayerPos = p.position;
    }

    private void OnDestroy()
    {
        EnemyFieldPoints.Remove(Owner);
        ClearMarkers();
    }

    private int SoldierCount()
    {
        int n = 0;
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e != null && e != Boss && !e.IsDying && e.IsAlive) n++;
        return n;
    }

    public override bool TickBrain(float now)
    {
        Transform p = Boss.Player;
        if (p != null)
        {
            Vector2 pp = p.position;
            float dt = Mathf.Max(0.0001f, Time.deltaTime);
            playerVelocity = Vector2.Lerp(playerVelocity, (pp - lastPlayerPos) / dt, 0.25f);
            lastPlayerPos = pp;
        }
        if (Boss.PhaseIndex >= 1) return false; // faz 2: olagan yakin dovus
        TrackOrder(now);
        if (!Boss.IsFree) return false;   // suren hamle (emir, kombo, cagirma) olagan yoldan biter
        if (want != null) return false;   // zorunlu hamle beyne verilmeyi bekliyor
        if (ordering || p == null) return true;

        Vector2 me = transform.position, pl = p.position;
        float dist = Vector2.Distance(me, pl);
        if (dist < CommanderOrders.DefendWithin && now >= nextDefendAt)
        {
            want = "combo";
            nextDefendAt = now + 2.2f;
            return false;
        }
        if (!posted)
        {
            float d = Vector2.Distance(me, Rear);
            if (d < bestRearDist - 0.05f) { bestRearDist = d; rearProgressAt = now; }
            bool stuck = now - rearProgressAt > PostStuckSeconds;
            if (d > 0.3f && !stuck)
            {
                Boss.PlaceAt(Vector2.MoveTowards(me, Rear, PostSpeed * Time.deltaTime));
                Rigidbody2D rb = Boss.Body;
                if (rb != null) rb.linearVelocity = Vector2.zero;
                return true;
            }
            if (stuck) Rear = me; // arka nokta bir engelin icindeydi: vardigi yer arkadir
            posted = true;
            nextSummonAt = Mathf.Min(nextSummonAt, now + 0.3f);
            nextOrderAt = Mathf.Max(nextOrderAt, now + 1.5f);
        }
        if (SoldierCount() < 2 && now >= nextSummonAt)
        {
            string id = Boss.CanUseMoveNow("summon") ? "summon" : Boss.CanUseMoveNow("summon#2") ? "summon#2" : null;
            nextSummonAt = now + 3.0f;
            if (id != null)
            {
                want = id;
                return false;
            }
        }
        if (now >= nextOrderAt)
        {
            BeginOrder(now, pl, dist);
            return false;
        }
        // Arka noktada durur (dovusmez).
        if (Vector2.Distance(me, Rear) > 0.3f) Boss.PlaceAt(Vector2.MoveTowards(me, Rear, 2.6f * Time.deltaTime));
        Rigidbody2D body = Boss.Body;
        if (body != null) body.linearVelocity = Vector2.zero;
        return true;
    }

    public override string ForcedMoveId(float now, out float windup)
    {
        windup = 0f;
        if (Boss.PhaseIndex >= 1 || want == null) return null;
        windup = wantWindup;
        string id = want;
        want = null;
        wantWindup = 0f;
        return id;
    }

    // ── emir ──

    private void BeginOrder(float now, Vector2 player, float dist)
    {
        Transform companion = CompanionProvider != null ? CompanionProvider() : null;
        CommanderOrder o = CommanderOrders.Choose(dist, playerVelocity.magnitude, LastOrder, OrdersIssued, companion != null);
        LastOrder = o;
        OrdersIssued++;
        ordering = true;
        orderStartedAt = now;
        committed = false;
        lastState = Boss.BrainStateNow;
        OrderPoints.Clear();
        OrderPoints.AddRange(CommanderOrders.Points(o, player, playerVelocity, transform.position,
            companion != null ? (Vector2)companion.position : player, BossArena.Bounds));
        string word = CommanderOrders.Word(o);
        Boss.SayLine(word);
        Boss.TellText(word);
        foreach (Vector2 at in OrderPoints) Marker(at, word);
        want = OrderMove;
        wantWindup = CommanderOrders.OrderWindup;
        OnOrderIssued?.Invoke(this);
    }

    private void TrackOrder(float now)
    {
        if (!ordering) return;
        EnemyBrainState st = Boss.BrainStateNow;
        AttackDefinition m = Boss.MoveNow;
        if (st == EnemyBrainState.Commit && m != null && m.id != null && m.id.StartsWith(OrderMove)) committed = true;
        // Bayrak indi ve kesilmedi: emir yururlukte.
        if (committed && st != EnemyBrainState.Commit && st != EnemyBrainState.Prepare)
        {
            Execute(now);
            return;
        }
        // Emir hamlesi hic baslamadiysa (secilemedi) birakir.
        if (!committed && Boss.IsFree && want == null && now > orderStartedAt + 3f) Abort();
        lastState = st;
    }

    private void Execute(float now)
    {
        ordering = false;
        OrdersExecuted++;
        EnemyFieldPoints.Remove(Owner);
        foreach (Vector2 at in OrderPoints)
            EnemyFieldPoints.AddRally(Owner, at, 0.6f, 1f, now + CommanderOrders.OrderLasts);
        foreach (GameObject g in markers) if (g != null) Destroy(g, CommanderOrders.OrderLasts);
        markers.Clear();
        nextOrderAt = now + CommanderOrders.OrderEvery;
        OnOrderExecuted?.Invoke(this);
    }

    private void Abort()
    {
        ordering = false;
        ClearMarkers();
        nextOrderAt = Time.time + 1.0f;
    }

    /// <summary>Emri kir: Parry ya da gard kirma emrin uyarisi/vurusu sirasinda.</summary>
    private void Break(string why)
    {
        if (!ordering) return;
        ordering = false;
        OrdersBroken++;
        ClearMarkers();
        EnemyFieldPoints.Remove(Owner);
        Boss.CutMove();
        Boss.TellText("Emir kırıldı");
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
        {
            if (e == null || e == Boss || e.IsDying || !e.IsAlive) continue;
            e.Stun(CommanderOrders.ConfusedSeconds);
            SoldiersConfused++;
            SupportPulseVisualUtility.SpawnPulse(e.transform.position, 0.1f, 0.9f, 0.3f, new Color(1f, 0.9f, 0.3f, 0.9f));
        }
        nextOrderAt = Time.time + CommanderOrders.OrderEvery + CommanderOrders.ConfusedSeconds;
        OnOrderBroken?.Invoke(this);
    }

    public override void OnParried(bool perfect, bool broke) => Break("parry");
    public override void OnGuardBroken() => Break("gard");

    public override float GateHealthDamage(float damage, EnemyDamageResult result)
    {
        if (Boss.PhaseIndex == 0 && ordering && (result.didBreak || result.balanceBroke)) Break("gard");
        return Boss.PhaseIndex >= 1 ? damage * CommanderOrders.Phase2DamageScale : damage;
    }

    public override float WindupScale(AttackDefinition move, float fairWindup) =>
        Boss.PhaseIndex >= 1 ? CommanderOrders.Phase2WindupScale : 1f;

    public override float OnPhaseEntered(int phaseIndex)
    {
        if (phaseIndex != 1) return 0f;
        ordering = false;
        ClearMarkers();
        EnemyFieldPoints.Remove(Owner);
        // Askerler muhafiz olur: Komutan'in dibine.
        EnemyFieldPoints.AddRally(Owner, transform.position, 1.2f, 1f, Time.time + 6f);
        return 0f;
    }

    public override bool OnBossDying()
    {
        EnemyFieldPoints.Remove(Owner);
        ClearMarkers();
        DropPaper();
        return false;
    }

    // ── gorunum ──

    private void Marker(Vector2 at, string word)
    {
        var g = new GameObject("Emir_" + word);
        g.transform.position = at;
        markers.Add(g);
        Ring(g.transform, at, 0.75f, new Color(0.95f, 0.75f, 0.25f, 0.95f), 0.08f);
        Ring(g.transform, at, 0.3f, new Color(0.9f, 0.2f, 0.2f, 0.9f), 0.06f);
    }

    private void ClearMarkers()
    {
        foreach (GameObject g in markers) if (g != null) Destroy(g);
        markers.Clear();
    }

    private void DropPaper()
    {
        Vector2 at = transform.position;
        OrderPaper = new GameObject("EmirKagidi");
        OrderPaper.transform.position = at;
        Quaternion tilt = Iso3DSettings.Tilt;
        Vector3 ground = new Vector3(at.x, at.y, Iso3DSettings.DepthForY(at.y));
        GameObject sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(sheet.GetComponent<Collider>());
        sheet.transform.SetParent(OrderPaper.transform, true);
        sheet.transform.SetPositionAndRotation(ground + tilt * Vector3.up * 0.03f, tilt * Quaternion.Euler(0f, 23f, 0f));
        sheet.transform.localScale = new Vector3(0.42f, 0.02f, 0.3f);
        sheet.GetComponent<Renderer>().sharedMaterial = Lit(new Color(0.93f, 0.88f, 0.74f));
        GameObject seal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(seal.GetComponent<Collider>());
        seal.transform.SetParent(OrderPaper.transform, true);
        seal.transform.SetPositionAndRotation(ground + tilt * Vector3.up * 0.06f, tilt);
        seal.transform.localScale = new Vector3(0.1f, 0.04f, 0.1f);
        seal.GetComponent<Renderer>().sharedMaterial = Lit(new Color(0.7f, 0.08f, 0.1f));
        Ring(OrderPaper.transform, at, 0.5f, new Color(0.95f, 0.85f, 0.5f, 0.8f), 0.05f);
        OrderPaperDropped?.Invoke(at);
    }

    private static Material Lit(Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(s);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        return m;
    }

    private static Material lineMat;
    private static LineRenderer Ring(Transform parent, Vector2 center, float radius, Color c, float width)
    {
        var g = new GameObject("Halka");
        g.transform.SetParent(parent, true);
        var l = g.AddComponent<LineRenderer>();
        l.useWorldSpace = true;
        l.loop = true;
        l.positionCount = 28;
        for (int i = 0; i < 28; i++)
        {
            float a = i * Mathf.PI * 2f / 28f;
            l.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius, 0f));
        }
        l.startWidth = l.endWidth = width;
        l.sharedMaterial = lineMat != null ? lineMat : (lineMat = new Material(Shader.Find("Sprites/Default")));
        l.startColor = l.endColor = c;
        l.sortingOrder = 5;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return l;
    }
}
