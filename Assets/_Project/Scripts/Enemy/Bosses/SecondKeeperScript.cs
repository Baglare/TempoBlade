using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hat 3F: Saniye Bekcisi (yazi-masasi-2.md 4.1). Ilk buyuk boss: tamamen ritimli.
/// - Faz 1 Metronom: arenanin ortasinda ibre her vurusta bir saat ilerler ve tik atar; bas hamlelerin darbesi tike oturur
///   (uyari yalniz uzar: ClockRhythm.WindupScale &gt;= 1, adil taban korunur).
/// - Faz 2 Catlak saat (%60): kalip aksar (atlanan, cift); gecikmeli vurus atlanan vurusa iner.
/// - Faz gecisi Donan alan: boslukli halka, halka oyuncunun biraz iceresine gelince alan 1,2 sn donar (zaman akar, oyuncu
///   hareket eder), Bekci alani yarim tur dondurur, mermiler geri akar. Bosluk yarim turdan sonra oyuncuya yetisilir yerde.
/// - Yoldaslari hedef almaz (TargetsCompanions = false); donmus mermiler herkese carpar.
/// Test okur: Ticks, LeadStrikes (darbe ani - en yakin tik), Field* alanlari.
/// </summary>
public sealed class SecondKeeperScript : BossScript
{
    public struct StrikeSample
    {
        public int phase;
        public string move;
        public float offset;    // darbe - en yakin duyulan tik (sn)
        public int beatKind;    // darbeye en yakin vurusun turu (0 atlanan)
    }

    public ClockRhythm Rhythm { get; private set; }
    public int Ticks { get; private set; }
    public readonly List<StrikeSample> LeadStrikes = new List<StrikeSample>();

    // Donan alan
    public int FieldsPlayed { get; private set; }
    public bool FieldFrozen { get; private set; }
    public int FieldBolts { get; private set; }
    public int[] FieldGaps { get; private set; }
    public int FieldPlayerHour { get; private set; } = -1;
    public float FieldFreezeRadius { get; private set; }
    public Vector2 FieldStand { get; private set; }
    public float FieldTurnedDegrees { get; private set; }
    public int FieldFrozenMoved { get; private set; }  // donma sirasinda kendiliginden ilerleyen mermi (0 olmali)
    public System.Action<SecondKeeperScript> OnFieldFrozen, OnFieldResumed;

    public override bool TargetsCompanions => false;

    private const int BoltsPerHour = 3;
    private const float BoltSpreadDegrees = 9f;

    private float lastTickCheck;
    private ClockFace face;
    private EnemyBrainState lastState;
    private AttackDefinition lastMove;
    private readonly List<(float time, bool tock)> tickBuf = new List<(float, bool)>(8);
    private readonly List<(float at, AttackDefinition move, int phase)> pendingImpacts = new List<(float, AttackDefinition, int)>();

    public override void OnBossStarted()
    {
        Rhythm = new ClockRhythm(Time.time + 0.4f, ClockRhythm.MetronomePeriod, ClockRhythm.SteadyPattern);
        lastTickCheck = Time.time;
        Vector2 center = BossArena.Bounds.center;
        face = ClockFace.Create(center, transform);
        Boss.SayLine(Boss.Profile != null ? Boss.Profile.Line("giris", "Daha dogmadin. Geri don.") : "Daha dogmadin. Geri don.");
    }

    private void Update()
    {
        if (Boss == null || Rhythm == null) return;
        float now = Time.time;
        if (!Boss.IsDead && !FieldFrozen)
        {
            tickBuf.Clear();
            Rhythm.TicksBetween(lastTickCheck, now, tickBuf);
            foreach (var t in tickBuf)
            {
                Ticks++;
                AudioManager.Play(AudioEventId.BossClockTick, gameObject, null, t.tock ? 0.75f : 0.9f);
            }
            if (face != null) face.Show(Rhythm, now);
        }
        lastTickCheck = now;
        if (face != null) face.SetFrozen(FieldFrozen);
    }

    public override bool TickBrain(float now)
    {
        // Bas hamlenin darbe ani: hazirliktan taahhude gecis + atilma oncusu.
        EnemyBrainState st = Boss.BrainStateNow;
        AttackDefinition m = Boss.MoveNow;
        if (st == EnemyBrainState.Commit && lastState != EnemyBrainState.Commit && m != null && m.IsAttack && !m.Has(AttackTag.FollowUp))
            pendingImpacts.Add((now + m.LeadSeconds, m, Boss.PhaseIndex));
        for (int i = pendingImpacts.Count - 1; i >= 0; i--)
        {
            if (pendingImpacts[i].at > now) continue;
            float at = pendingImpacts[i].at;
            LeadStrikes.Add(new StrikeSample
            {
                phase = pendingImpacts[i].phase,
                move = pendingImpacts[i].move.id,
                offset = Rhythm.OffsetToHeardTick(at),
                beatKind = Rhythm.NearestBeatKind(at),
            });
            pendingImpacts.RemoveAt(i);
        }
        lastState = st;
        lastMove = m;
        return false;
    }

    public override float WindupScale(AttackDefinition move, float fairWindup)
    {
        if (Rhythm == null || move == null || !move.IsAttack || move.Has(AttackTag.FollowUp)) return 1f;
        bool skipped = Boss.PhaseIndex >= 1 && move.id != null && move.id.EndsWith("delayed");
        return Rhythm.WindupScale(Time.time, fairWindup, move.LeadSeconds, skipped);
    }

    public override float OnPhaseEntered(int phaseIndex)
    {
        if (phaseIndex != 1) return 0f;
        float now = Time.time;
        Rhythm.Set(now + 0.2f, ClockRhythm.CrackedPeriod, ClockRhythm.CrackedPattern);
        if (face != null) face.Crack();
        float extra = FieldDuration();
        StartCoroutine(FrozenField());
        return extra;
    }

    public override bool ShowsPhaseLine(int phaseIndex) => phaseIndex != 1;

    public override bool OnBossDying()
    {
        StopAllCoroutines();
        if (FieldFrozen) SecondMoment.Stop();
        FieldFrozen = false;
        if (face != null) face.Stop();
        Boss.SayLine(Boss.Profile != null ? Boss.Profile.Line("olum", "Saniye... kapanmiyor.") : "Saniye... kapanmiyor.");
        return true;
    }

    private void OnDestroy()
    {
        if (face != null) Destroy(face.gameObject);
    }

    // ───────────── Donan alan ─────────────

    private float boltSpeedGuess = 5f;

    private float FieldDuration()
    {
        Transform p = Boss.Player;
        float d = p != null ? Vector2.Distance(p.position, transform.position) : 6f;
        float r = FrozenFieldRules.FreezeRadius(d);
        float speed = boltSpeedGuess;
        return 0.5f + r / Mathf.Max(1f, speed) + FrozenFieldRules.FreezeSeconds + 0.8f;
    }

    /// <summary>
    /// M/K (M05): durus noktasi sabit engelin (yarik, dekor) icinde olamaz. Room_Boss_Ilk'te (oda_meydan_kirik) alan merkezi
    /// (0,0) kati yarik cokgeninin icindeydi: Bekci PlaceAt ile yarigin icine kaydiriliyor, fizik govdeyi bir kenara itiyordu
    /// (halka merkezi ile govde ayrisiyor, oyuncu Bekci'ye ulasamiyordu). Engelliyse en yakin acik nokta; once oraya yolu acik
    /// olan (kayis yarigin ustunden gecmesin), yoksa yalniz acik; hic yoksa yerinde kalir.
    /// </summary>
    private Vector2 SolidStand(Vector2 stand, Vector2 from)
    {
        Transform self = transform;
        if (EnemyLineOfSightUtility.IsClearOfFixedObstacles(stand, StandClearance, self)) return stand;
        Rect b = BossArena.Bounds;
        bool InBounds(float x, float y) => x > b.xMin + 1.2f && x < b.xMax - 1.2f && y > b.yMin + 1.2f && y < b.yMax - 1.2f;
        bool Clear(float x, float y) => InBounds(x, y) && EnemyLineOfSightUtility.IsClearOfFixedObstacles(new Vector2(x, y), StandClearance, self);
        // StandPoint'in kurali korunur: halka oyuncunun iceresinde kalsin diye oyuncudan en az CenterStandOff x 0,7 uzakta.
        Transform p = Boss.Player;
        float minToPlayer = FrozenFieldRules.CenterStandOff * 0.7f;
        bool Far(float x, float y) => p == null || Vector2.Distance(new Vector2(x, y), p.position) >= minToPlayer;
        if (CircleSpotRules.Nearest(stand.x, stand.y, StandSearch, stand.x, stand.y, false, 24,
                (x, y) => Far(x, y) && Clear(x, y) && EnemyLineOfSightUtility.HasClearBodyPath(from, new Vector2(x, y), 0.5f, self), out float sx, out float sy)
            || CircleSpotRules.Nearest(stand.x, stand.y, StandSearch, stand.x, stand.y, false, 24, (x, y) => Far(x, y) && Clear(x, y), out sx, out sy)
            || CircleSpotRules.Nearest(stand.x, stand.y, StandSearch, stand.x, stand.y, false, 24, Clear, out sx, out sy))
        {
            StandMoved++;
            return new Vector2(sx, sy);
        }
        return from;
    }

    private const float StandClearance = 0.6f, StandSearch = 6f;
    /// <summary>Olcum (MKDusman): durus noktasi engelden kaydirildi.</summary>
    public int StandMoved { get; private set; }

    private IEnumerator FrozenField()
    {
        FieldsPlayed++;
        Boss.SayLine(Boss.Profile != null ? Boss.Profile.Line("alan", "Bu saniye senin degil.") : "Bu saniye senin degil.");
        // Bekci saatin merkezine cekilir (kisa kayis; oyuncu merkezdeyse karsisina): halka oyuncunun iceresinde durabilsin.
        Transform player = Boss.Player;
        Vector2 from = transform.position;
        Vector2 stand = FrozenFieldRules.StandPoint(BossArena.Bounds.center, player != null ? (Vector2)player.position : from, BossArena.Bounds);
        stand = SolidStand(stand, from);
        for (float e = 0f; e < 0.5f; e += Time.deltaTime)
        {
            if (Boss == null || Boss.IsDead) yield break;
            Boss.PlaceAt(Vector2.Lerp(from, stand, Mathf.SmoothStep(0f, 1f, e / 0.5f)));
            yield return null;
        }
        Boss.PlaceAt(stand);
        FieldStand = stand;

        Vector2 c = transform.position;
        Vector2 toPlayer = player != null ? (Vector2)player.position - c : Vector2.right * 6f;
        int playerHour = FrozenFieldRules.HourOf(Mathf.Atan2(toPlayer.y, toPlayer.x) * Mathf.Rad2Deg);
        int[] gaps = FrozenFieldRules.GapHours(playerHour, Mathf.Min(999, (int)(Boss.ScriptRoll01() * 1000f))) /* M/K: tohumlu */;
        FieldGaps = gaps;
        FieldPlayerHour = playerHour;

        var bolts = new List<BossProjectile>(FrozenFieldRules.Hours * BoltsPerHour);
        for (int h = 0; h < FrozenFieldRules.Hours; h++)
        {
            if (FrozenFieldRules.IsGap(h, gaps)) continue;
            for (int k = 0; k < BoltsPerHour; k++)
            {
                float a = FrozenFieldRules.HourAngle(h) + (k - (BoltsPerHour - 1) * 0.5f) * BoltSpreadDegrees;
                Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                BossProjectile b = Boss.FireBolt(c, dir);
                if (b != null) bolts.Add(b);
            }
        }
        FieldBolts = bolts.Count;
        if (bolts.Count == 0) yield break;
        boltSpeedGuess = Mathf.Max(1f, bolts[0].speed);
        AudioManager.Play(AudioEventId.EnemyBossBulletBurst, gameObject);

        float radius = FrozenFieldRules.FreezeRadius(toPlayer.magnitude);
        FieldFreezeRadius = radius;
        float travel = radius / boltSpeedGuess;
        yield return new WaitForSeconds(travel);

        // Donma: hiz kaydedilir, mermiler durur; alan yarim tur doner.
        var vel = new List<Vector2>(bolts.Count);
        var rel = new List<Vector2>(bolts.Count);
        var bodies = new List<Rigidbody2D>(bolts.Count);
        foreach (BossProjectile b in bolts)
        {
            Rigidbody2D body = b != null ? b.GetComponent<Rigidbody2D>() : null;
            bodies.Add(body);
            vel.Add(body != null ? body.linearVelocity : Vector2.zero);
            rel.Add(b != null ? (Vector2)b.transform.position - c : Vector2.zero);
            if (body != null) body.linearVelocity = Vector2.zero;
        }
        FieldFrozen = true;
        SecondMoment.Play(Boss.Profile != null ? Boss.Profile.Line("donma", "Tik.") : "Tik.", FrozenFieldRules.FreezeSeconds, SecondMoment.Mode.Field);
        OnFieldFrozen?.Invoke(this);

        float t0 = Time.time;
        float turned = 0f;
        while (Time.time - t0 < FrozenFieldRules.FreezeSeconds)
        {
            float k = Mathf.Clamp01((Time.time - t0) / FrozenFieldRules.FreezeSeconds);
            // Ilk 0,3 sn alan tamamen durur (oyuncu gorur), sonra yumusak yarim tur.
            float turnK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - 0.25f) / 0.75f));
            turned = FrozenFieldRules.TurnDegrees * turnK;
            Quaternion q = Quaternion.Euler(0f, 0f, turned);
            for (int i = 0; i < bolts.Count; i++)
            {
                if (bolts[i] == null) continue;
                Vector2 want = c + (Vector2)(q * rel[i]);
                if (bodies[i] != null)
                {
                    if (bodies[i].linearVelocity.sqrMagnitude > 0.0001f) FieldFrozenMoved++;
                    bodies[i].linearVelocity = Vector2.zero;
                    bodies[i].position = want;
                }
                bolts[i].transform.position = want;
            }
            yield return null;
        }
        FieldTurnedDegrees = turned;
        Quaternion qq = Quaternion.Euler(0f, 0f, FrozenFieldRules.TurnDegrees);
        for (int i = 0; i < bolts.Count; i++)
        {
            if (bolts[i] == null || bodies[i] == null) continue;
            Vector2 v = qq * vel[i];
            Vector2 want = c + (Vector2)(qq * rel[i]);
            bodies[i].position = want;
            bolts[i].transform.position = want;
            bodies[i].linearVelocity = v;
            bolts[i].transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg);
        }
        FieldFrozen = false;
        AudioManager.Play(AudioEventId.BossClockTick, gameObject);
        OnFieldResumed?.Invoke(this);
    }
}

/// <summary>Arenanin ortasindaki saat yuzu: on iki cizgi ve ibre (yalniz gorunum; oyun kodu okumaz).</summary>
public sealed class ClockFace : MonoBehaviour
{
    private LineRenderer hand, rim;
    private bool cracked, frozen, stopped;
    private const float Radius = 1.6f;

    public static ClockFace Create(Vector2 center, Transform owner)
    {
        var go = new GameObject("SaniyeBekcisi_Saat");
        go.transform.position = new Vector3(center.x, center.y, 0f);
        var f = go.AddComponent<ClockFace>();
        f.Build();
        return f;
    }

    private void Build()
    {
        Material m = new Material(Shader.Find("Sprites/Default"));
        rim = Line("Kadran", m, 0.06f, new Color(0.86f, 0.74f, 0.45f, 0.55f));
        rim.loop = true;
        rim.positionCount = 48;
        for (int i = 0; i < 48; i++)
        {
            float a = i * Mathf.PI * 2f / 48f;
            rim.SetPosition(i, transform.position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * Radius);
        }
        for (int h = 0; h < 12; h++)
        {
            LineRenderer tick = Line("Saat" + h, m, 0.05f, new Color(0.86f, 0.74f, 0.45f, 0.7f));
            float a = h * Mathf.PI / 6f;
            Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            tick.positionCount = 2;
            tick.SetPosition(0, transform.position + d * (Radius * 0.82f));
            tick.SetPosition(1, transform.position + d * Radius);
        }
        hand = Line("Ibre", m, 0.09f, new Color(0.96f, 0.9f, 0.78f, 0.95f));
        hand.positionCount = 2;
    }

    private LineRenderer Line(string name, Material m, float w, Color c)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var l = go.AddComponent<LineRenderer>();
        l.useWorldSpace = true;
        l.sharedMaterial = m;
        l.startWidth = l.endWidth = w;
        l.startColor = l.endColor = c;
        l.numCapVertices = 2;
        l.sortingOrder = 6;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false;
        return l;
    }

    public void Show(ClockRhythm r, float now)
    {
        if (stopped || hand == null) return;
        long beat = r.BeatAt(now);
        // Her vurus bir saat (30 derece), saat yonunde; 12'den baslar.
        float deg = 90f - (beat % 12) * 30f;
        if (cracked && r.Kind(beat) == 0) deg += 12f; // atlanan vurusta ibre takilir
        float a = deg * Mathf.Deg2Rad;
        hand.SetPosition(0, transform.position);
        hand.SetPosition(1, transform.position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (Radius * 0.92f));
    }

    public void Crack()
    {
        cracked = true;
        if (rim != null) rim.startColor = rim.endColor = new Color(0.9f, 0.5f, 0.4f, 0.6f);
    }

    public void SetFrozen(bool on)
    {
        if (frozen == on || hand == null) return;
        frozen = on;
        hand.startColor = hand.endColor = on ? new Color(0.6f, 0.55f, 1f, 1f) : new Color(0.96f, 0.9f, 0.78f, 0.95f);
    }

    public void Stop()
    {
        stopped = true;
        if (hand != null) hand.startColor = hand.endColor = new Color(0.5f, 0.45f, 0.4f, 0.5f);
    }
}
