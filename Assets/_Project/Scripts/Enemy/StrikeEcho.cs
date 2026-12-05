using System;
using UnityEngine;

/// <summary>
/// Yanki yardimcisi (Hat 3A; yeniden kullanilir): bir saldiri, ayni yerde ve ayni bicimde, kisa bir gecikmeyle bir kez
/// daha vurur. Mühürlü elitin Yankı Korosu mührü (her 3. saldiri 0,5 sn sonra) ve 3F'de Heroine'in yedinci formu
/// (vurus + 0,3 sn sonra yankisi, iki ayri capadan) bunu kullanir: <c>StrikeEcho.Schedule(sahip, EchoStrike, gecikme)</c>.
///  - Yankinin kendi tehdit kimligi vardir (ThreatBridge.IssueMelee; ETA = gecikme): Parry, Dash, Gard ve tek-tehdit-tek-
///    odul kurallari aynen calisir. Parry'lenebilir yanki kilic dilimidir; parryable=false yanki yalniz kacilir.
///  - Uyari: yankinin dilimi (ya da dairesi) gecikme boyunca mor bir hayalet olarak yerde dolar (StrikeEchoMarker);
///    gecikme adil uyari tabanindan (CombatRules.minWindup) kisa olamaz (StrikeEchoCadence.FairDelay).
///  - Sahip gecikme icinde olur ya da yok olursa yanki soner (tehdit kapanir, vurmaz).
/// Oynanis koduna dogrudan Tempo/hitstop yazmaz: hasar mevcut EnemyPlayerHitUtility yolundan, olgular ThreatBridge'den.
/// </summary>
public static class StrikeEcho
{
    public enum Shape { Sector, Circle }

    public struct EchoStrike
    {
        public Shape shape;
        /// <summary>Dilimin ya da dairenin merkezi (oyun duzlemi).</summary>
        public Vector2 origin;
        /// <summary>Dilim yonu (Sector).</summary>
        public Vector2 aim;
        /// <summary>Dilim erisimi ya da daire yaricapi.</summary>
        public float reach;
        public float arcDegrees;
        public float damage;
        public bool parryable;
        public AttackMotion motion;
        /// <summary>Hayaletin rengi (bos = Yanki Korosu moru).</summary>
        public Color color;
    }

    /// <summary>Olcum ve test: yanki sonucu (sahip, tehdit, oyuncuya indi mi). Olay aninda yayimlanir.</summary>
    public static event Action<EnemyBase, int, bool> OnEchoResolved;
    public static event Action<EnemyBase, int, float> OnEchoScheduled;

    public static int Scheduled { get; private set; }
    public static int Landed { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Scheduled = 0;
        Landed = 0;
        OnEchoResolved = null;
        OnEchoScheduled = null;
    }

    private static PlayerController player;

    private static PlayerController Player()
    {
        if (player == null) player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        return player;
    }

    public static readonly Color KoroViolet = new Color(0.86f, 0.56f, 1f, 1f);

    /// <summary>Yankiyi kurar; tehdit kimligini doner (0 = kurulamadi).</summary>
    public static int Schedule(EnemyBase owner, EchoStrike strike, float delay)
    {
        if (owner == null || owner.IsDying) return 0;
        float minWindup = CombatRules.Asset.minWindup;
        delay = StrikeEchoCadence.FairDelay(delay, minWindup);
        int id = ThreatBridge.IssueMelee(owner, delay, !strike.parryable, strike.motion, "echo");
        if (id == 0) return 0;
        if (strike.shape == Shape.Circle) ThreatBridge.SetAreaCircle(id, strike.origin, strike.reach);
        else ThreatBridge.SetArea(id, strike.aim.sqrMagnitude > 1e-4f ? strike.aim.normalized : Vector2.right, strike.reach, strike.arcDegrees);
        Scheduled++;
        StrikeEchoMarker.Create(owner, strike, id, delay);
        OnEchoScheduled?.Invoke(owner, id, delay);
        return id;
    }

    /// <summary>Gecikme doldu: oyuncu dilimdeyse hasar yolundan (Parry/Dash/Gard), degilse tehdit kimseye degmeden kapanir.</summary>
    internal static void Resolve(EnemyBase owner, EchoStrike strike, int threatId)
    {
        bool landed = false;
        if (owner == null || owner.IsDying)
        {
            CombatCore.Threats.Expire(threatId, CombatCore.Now);
            OnEchoResolved?.Invoke(owner, threatId, false);
            return;
        }
        ThreatBridge.MarkActive(threatId);
        PlayerController pc = Player();
        Collider2D col = pc != null ? pc.GetComponent<Collider2D>() : null;
        if (col != null)
        {
            Vector2 p = col.bounds.center;
            bool inside = strike.shape == Shape.Circle
                ? Vector2.Distance(p, strike.origin) <= strike.reach + 0.3f
                : StrikeEchoCadence.InsideSector(strike.origin.x, strike.origin.y, strike.aim.x, strike.aim.y, strike.reach, strike.arcDegrees,
                    p.x, p.y, 0.35f);
            if (inside)
            {
                EnemyPlayerHitResult r = strike.shape == Shape.Circle
                    ? EnemyPlayerHitUtility.ApplyAreaHit(owner, col, strike.damage, threatId)
                    : EnemyPlayerHitUtility.ApplyMeleeHit(owner, col, strike.origin, strike.damage, !strike.parryable, threatId);
                landed = r.damaged || r.pending;
            }
        }
        ThreatRecord rec = CombatCore.Threats.Get(threatId);
        if (rec != null && rec.IsOpen) CombatCore.Threats.Expire(threatId, CombatCore.Now);
        if (landed) Landed++;
        OnEchoResolved?.Invoke(owner, threatId, landed);
    }
}

/// <summary>Yankinin yer hayaleti: gecikme boyunca dolan mor dilim/daire; bitince yankiyi cozer ve kaybolur (yalniz gorsel + zaman).</summary>
public sealed class StrikeEchoMarker : MonoBehaviour
{
    private const int Segments = 28;
    private StrikeEcho.EchoStrike strike;
    private EnemyBase owner;
    private int threatId;
    private float start, end;
    private bool resolved;
    private LineRenderer outline, fill;

    internal static void Create(EnemyBase owner, StrikeEcho.EchoStrike strike, int threatId, float delay)
    {
        var go = new GameObject("StrikeEcho");
        go.transform.position = new Vector3(strike.origin.x, strike.origin.y, 0f);
        var m = go.AddComponent<StrikeEchoMarker>();
        m.owner = owner;
        m.strike = strike;
        m.threatId = threatId;
        m.start = Time.time;
        m.end = Time.time + delay;
        m.Build();
    }

    private Color Tint => strike.color.a > 0.01f ? strike.color : StrikeEcho.KoroViolet;

    private LineRenderer Line(string name, float width, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.startWidth = lr.endWidth = width;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) lr.material = new Material(shader);
        lr.sortingOrder = order;
        return lr;
    }

    private void Build()
    {
        outline = Line("Outline", 0.06f, 139);
        fill = Line("Fill", 0.04f, 140);
        Draw(outline, 1f);
    }

    private void Draw(LineRenderer lr, float scale)
    {
        Vector2 o = strike.origin;
        float r = Mathf.Max(0.1f, strike.reach * scale);
        if (strike.shape == StrikeEcho.Shape.Circle || strike.arcDegrees >= 359f)
        {
            lr.positionCount = Segments;
            for (int i = 0; i < Segments; i++)
            {
                float a = i / (float)Segments * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(o.x + Mathf.Cos(a) * r, o.y + Mathf.Sin(a) * r, 0f));
            }
            return;
        }
        float baseDeg = Mathf.Atan2(strike.aim.y, strike.aim.x) * Mathf.Rad2Deg;
        float half = strike.arcDegrees * 0.5f;
        int n = Segments / 2;
        lr.positionCount = n + 2;
        lr.SetPosition(0, new Vector3(o.x, o.y, 0f));
        for (int i = 0; i <= n; i++)
        {
            float a = (baseDeg - half + strike.arcDegrees * i / n) * Mathf.Deg2Rad;
            lr.SetPosition(i + 1, new Vector3(o.x + Mathf.Cos(a) * r, o.y + Mathf.Sin(a) * r, 0f));
        }
    }

    private void Update()
    {
        if (resolved)
        {
            if (Time.time >= end + 0.12f) Destroy(gameObject);
            return;
        }
        float t = Mathf.InverseLerp(start, end, Time.time);
        Color c = Tint;
        c.a = Mathf.Lerp(0.35f, 0.9f, t);
        outline.startColor = outline.endColor = c;
        Color f = Tint;
        f.a = 0.75f;
        fill.startColor = fill.endColor = f;
        Draw(fill, Mathf.Max(0.05f, t));
        if (Time.time < end) return;
        resolved = true;
        outline.startColor = outline.endColor = Color.white;
        StrikeEcho.Resolve(owner, strike, threatId);
    }

    private void OnDestroy()
    {
        // Oda kapanirken (sahne degisimi) cozulmemis yanki tehdidi acik kalmasin.
        if (!resolved && threatId != 0 && CombatCore.Threats != null) CombatCore.Threats.Expire(threatId, CombatCore.Now);
    }
}
