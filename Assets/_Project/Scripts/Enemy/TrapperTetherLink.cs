using UnityEngine;

[DisallowMultipleComponent]
public class TrapperTetherLink : MonoBehaviour
{
    private TrapArea trapA;
    private TrapArea trapB;
    private LineRenderer lineRenderer;
    private float miniBurstDamage;
    private float miniBurstRadius;
    private float slowMultiplier;
    private float slowDuration;
    private float touchCooldown;
    private float lastTouchTime;
    private Color tetherColor = Color.white;
    private EnemyBase owner;

    /// <summary>Kilic savurusu bagi kesti (yalniz bilgi; odul yok).</summary>
    public bool Cut { get; private set; }

    public void Configure(TrapArea first, TrapArea second, EliteTrapperTetherSettings settings, EnemyBase source = null)
    {
        owner = source;
        trapA = first;
        trapB = second;
        miniBurstDamage = settings.miniBurstDamage;
        miniBurstRadius = settings.miniBurstRadius;
        slowMultiplier = settings.slowMultiplier;
        slowDuration = settings.slowDuration;
        touchCooldown = settings.touchCooldown;
        tetherColor = settings.tetherColor;

        lineRenderer = GetComponent<LineRenderer>();
        if (lineRenderer == null)
            lineRenderer = gameObject.AddComponent<LineRenderer>();

        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 2;
        lineRenderer.widthMultiplier = 0.06f;
        lineRenderer.numCapVertices = 2;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
            lineRenderer.material = new Material(shader);
        lineRenderer.startColor = tetherColor;
        lineRenderer.endColor = tetherColor;
    }

    private void Update()
    {
        if (trapA == null || trapB == null)
        {
            Destroy(gameObject);
            return;
        }

        Vector3 a = trapA.transform.position;
        Vector3 b = trapB.transform.position;
        lineRenderer.SetPosition(0, a);
        lineRenderer.SetPosition(1, b);

        // Kullanici karari (2026-12-02): oyuncunun kilici bagi keser; odulu yoktur.
        if (CutByPlayerBlade(a, b))
        {
            Cut = true;
            SupportPulseVisualUtility.SpawnPulse(Vector2.Lerp(a, b, 0.5f), 0.12f, 0.5f, 0.16f, tetherColor);
            Destroy(gameObject);
            return;
        }

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null || Time.time < lastTouchTime + touchCooldown)
            return;

        Vector2 playerPos = player.transform.position;
        float distance = DistancePointToSegment(playerPos, a, b);
        if (distance > 0.24f)
            return;

        lastTouchTime = Time.time;
        PlayerController playerController = player.GetComponent<PlayerController>();
        // Ortak kural: temas bir tehlike tehdididir. Dash ile icinden gecis kacinmadir (odul temas basina bir kez);
        // Parry, Kanli Kabul ve Gard yoktur. Yavaslatma yalniz gercek temasta.
        Vector2 contact = ClosestPoint(playerPos, a, b);
        int id = ThreatBridge.IssueHazard(this, owner, contact, 0.24f, 0f, "tether", false);
        if (ThreatBridge.ResolveHazard(id, gameObject, player.GetComponent<Collider2D>(), contact, miniBurstDamage) != ThreatBridge.HazardOutcome.Hit)
            return;
        if (playerController != null) playerController.ApplyExternalSlow(slowMultiplier, slowDuration); // bag kopsa da suresinde kalkar
        SupportPulseVisualUtility.SpawnPulse(playerPos, 0.15f, miniBurstRadius, 0.18f, tetherColor);
    }

    private static bool CutByPlayerBlade(Vector2 a, Vector2 b)
    {
        var sweeps = BladeSweep.ActiveSweeps;
        for (int i = 0; i < sweeps.Count; i++)
        {
            BladeSweep s = sweeps[i];
            if (s == null || !s.IsActive || !s.Owner.CompareTag("Player")) continue;
            s.GetSweptBlade(out Vector2 a0, out Vector2 b0, out Vector2 a1, out Vector2 b1);
            if (SweepGeometry.SweptBladeCrossesSegment(a0.x, a0.y, b0.x, b0.y, a1.x, a1.y, b1.x, b1.y, a.x, a.y, b.x, b.y))
                return true;
        }
        return false;
    }

    private static Vector2 ClosestPoint(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float len = ab.sqrMagnitude;
        return len <= 0.0001f ? a : a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / len);
    }

    public bool Connects(TrapArea first, TrapArea second)
    {
        return (trapA == first && trapB == second) || (trapA == second && trapB == first);
    }

    private static float DistancePointToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float length = ab.sqrMagnitude;
        if (length <= 0.0001f)
            return Vector2.Distance(point, a);

        float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / length);
        return Vector2.Distance(point, a + ab * t);
    }
}
