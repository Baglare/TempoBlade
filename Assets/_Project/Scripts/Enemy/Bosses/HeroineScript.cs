using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hat 3F: Heroine (Iblis rotasi ebeveyni; yazi-masasi-2.md 4.4).
/// - Faz 1 Saray avlusu: mevcut kimlik.
/// - Faz 2 Kacis koridoru: arena Taht Salonu'nun derin revakina doner; donmus saniyeden iki duvar dar bir koridor kurar. Heroine
///   o gece kacar gibi geri cekilerek dovusur, gard yok. Bohca: o kacarken (gozlem/konumlanma) gelen vurus bohcaya gelir ve
///   seker (can dusmez); yalniz o donup vurdugunda (hazirlik, taahhut, toparlanma) acilir.
/// - Saniye ani: "Seni kimsenin silahi olma diye kacirdim." + ad.
/// - Faz 3 Dokuz Ay (donmus dogum odasi): bes capa, sekiz form, dokuzuncu ay Pencere. Vurulursan ay tekrarlanir.
/// Form verisi: Resources/Bosses/HeroineFormChain (HeroineFormChainSO); yoksa HeroineFormChain.Default().
/// </summary>
public sealed class HeroineScript : ParentScript
{
    // ── test okur ──
    public int BundleDeflects { get; private set; }
    public int Retreats { get; private set; }
    public Rect Corridor { get; private set; }
    public readonly NineMonthsState Months = new NineMonthsState();
    public readonly List<string> SaidLines = new List<string>();
    public readonly Dictionary<HeroineAnchor, Vector2> Anchors = new Dictionary<HeroineAnchor, Vector2>();
    public HeroineAnchor CurrentAnchor { get; private set; }
    public int FormsStruck { get; private set; }
    public int EchoStrikes { get; private set; }
    public List<HeroineForm> Forms { get; private set; }

    public override HikayeKisi Kisi => HikayeKisi.Heroine;
    protected override string WeaponId => "AnneninKilici";
    protected override string MomentLine() => Boss.Profile != null
        ? Boss.Profile.Line("saniye", "Seni kimsenin silahı olma diye kaçırdım.")
        : "Seni kimsenin silahı olma diye kaçırdım.";
    protected override string OtherParentOpening(ParentWindowOutcome firstOutcome) =>
        firstOutcome == ParentWindowOutcome.Taken ? "Sözünü bile bitirtmedin."
        : firstOutcome == ParentWindowOutcome.Given ? "Sana yükünü verdi. Sen yine de geldin."
        : "Onu da mı aldın?";
    protected override string WindowLine => HeroineFormChain.WindowLine;
    protected override string WindowLineGiven => HeroineFormChain.WindowLineGiven;
    protected override string WindowLineCut => HeroineFormChain.WindowLineCut;

    public override bool TargetsCompanions => Boss == null || Boss.PhaseIndex == 0; // faz 2: o gece kimseye saldirmadi; faz 3: bebegiyle

    private PlayerCombat playerCombat;
    private float lastPlayerHealth = -1f;
    private bool hitThisForm;

    protected override void OnBound()
    {
        HeroineFormChainSO so = Resources.Load<HeroineFormChainSO>(HeroineFormChainSO.ResourcePath);
        Forms = so != null && so.forms != null && HeroineFormChain.Validate(so.forms).Count == 0 ? so.forms : HeroineFormChain.Default();
    }

    private void Update()
    {
        // Oyuncu vuruldu mu (form basarisi): can dusmesi olay aninda okunur.
        if (playerCombat == null && Boss != null && Boss.Player != null) playerCombat = Boss.Player.GetComponent<PlayerCombat>();
        if (playerCombat == null) return;
        float h = playerCombat.currentHealth;
        if (lastPlayerHealth >= 0f && h < lastPlayerHealth - 0.01f) hitThisForm = true;
        lastPlayerHealth = h;
    }

    // ───────────── Faz 2: kacis koridoru ─────────────

    private const float CorridorHalfWidth = 2.7f;
    private const float RetreatSpeed = 4.2f, RetreatSeconds = 0.55f, RetreatEvery = 2.4f, RetreatWithin = 3.2f;
    private float retreatUntil = -1f, retreatReadyAt;
    private Vector2 retreatDir;

    protected override void BuildPhase2()
    {
        Rect b = BossArena.Bounds;
        Vector2 spawn = BossArena.BossSpawn;
        float cx = Mathf.Clamp(spawn.x, b.xMin + CorridorHalfWidth + 0.5f, b.xMax - CorridorHalfWidth - 0.5f);
        Corridor = Rect.MinMaxRect(cx - CorridorHalfWidth, b.yMin, cx + CorridorHalfWidth, b.yMax);
        Wall("Koridor_Sol", Rect.MinMaxRect(b.xMin - 1f, b.yMin - 1f, Corridor.xMin, b.yMax + 1f), Frozen);
        Wall("Koridor_Sag", Rect.MinMaxRect(Corridor.xMax, b.yMin - 1f, b.xMax + 1f, b.yMax + 1f), Frozen);
        // Oyuncu ve Heroine koridorun ekseninde: Heroine uzak uca yakin, oyuncu yakin uca.
        Transform p = Boss.Player;
        Vector2 heroine = new Vector2(cx, Mathf.Lerp(b.yMin, b.yMax, 0.72f));
        Vector2 hero = new Vector2(cx, Mathf.Lerp(b.yMin, b.yMax, 0.28f));
        Boss.PlaceAt(heroine);
        if (p != null)
        {
            Rigidbody2D prb = p.GetComponent<Rigidbody2D>();
            if (prb != null) prb.position = hero;
            p.position = hero;
        }
        retreatReadyAt = Time.time + 1.5f;
    }

    protected override void ClearPhase2()
    {
        ClearSetPieces();
        Corridor = default;
    }

    protected override bool TickEarly(float now)
    {
        if (Boss.PhaseIndex != 1 || Boss.Player == null) return false;
        Vector2 at = transform.position, pl = Boss.Player.position;
        if (now < retreatUntil)
        {
            Vector2 next = at + retreatDir * RetreatSpeed * Time.deltaTime;
            if (Corridor.width > 0f)
            {
                next.x = Mathf.Clamp(next.x, Corridor.xMin + 0.6f, Corridor.xMax - 0.6f);
                next.y = Mathf.Clamp(next.y, Corridor.yMin + 0.8f, Corridor.yMax - 0.8f);
            }
            Boss.PlaceAt(next);
            return true;
        }
        if (Boss.IsFree && now >= retreatReadyAt && Vector2.Distance(at, pl) < RetreatWithin)
        {
            // Koridorun ekseninde, oyuncudan uzaga (uca dayandiysa yana kayarak) kacar.
            float away = Mathf.Sign(at.y - pl.y);
            if (Mathf.Abs(at.y - pl.y) < 0.3f) away = at.y < Corridor.center.y ? 1f : -1f;
            bool cornered = Corridor.width > 0f && (away > 0f ? at.y > Corridor.yMax - 2f : at.y < Corridor.yMin + 2f);
            retreatDir = cornered ? new Vector2(at.x < Corridor.center.x ? 1f : -1f, -away * 0.5f).normalized : new Vector2(0f, away);
            retreatUntil = now + RetreatSeconds;
            retreatReadyAt = now + RetreatEvery;
            Retreats++;
            return true;
        }
        return false;
    }

    protected override float GatePhase2(float damage, EnemyDamageResult result)
    {
        EnemyBrainState st = Boss.BrainStateNow;
        bool carrying = st == EnemyBrainState.Observe || st == EnemyBrainState.Position;
        if (!carrying || damage <= 0f) return damage;
        BundleDeflects++;
        Boss.TellText("Bohça");
        SupportPulseVisualUtility.SpawnPulse(transform.position, 0.1f, 1.2f, 0.25f, new Color(1f, 0.93f, 0.7f, 0.9f));
        AudioManager.Play(AudioEventId.BossClockTick, gameObject, null, 0.5f);
        return 0f;
    }

    // ───────────── Faz 3: Dokuz Ay ─────────────

    private enum Step { Jump, Pause, Strike, Settle }
    private Step step;
    private float stepUntil;
    private Vector2 jumpFrom, jumpTo;
    private int strikesDone;
    private EnemyBrainState lastState;
    private bool sawCommit;
    private float echoAt = -1f; // bekleyen yankinin guvenlik suresi (yanki cozulunce -1)
    private int echoThreat;
    private Vector2 echoPoint;
    private GameObject echoLine;
    private static readonly Color EchoGold = new Color(1f, 0.85f, 0.6f, 0.9f);

    private void OnEnable() { StrikeEcho.OnEchoResolved += EchoResolved; }
    private void OnDisable() { StrikeEcho.OnEchoResolved -= EchoResolved; }

    private void EchoResolved(EnemyBase owner, int threat, bool landed)
    {
        if (threat == 0 || threat != echoThreat) return;
        echoThreat = 0;
        echoAt = -1f;
        EchoStrikes++;
        if (echoLine != null) Destroy(echoLine);
    }

    protected override void BuildPhase3()
    {
        Rect b = BossArena.Bounds;
        Vector2 c = b.center;
        // Oda kamera boyunda kurulur (capalar ekranda): merkezden en cok 6,5 x 3,6.
        float sx = Mathf.Min(6.5f, b.width * 0.5f - 1.5f), sy = Mathf.Min(3.6f, b.height * 0.5f - 1.2f);
        Anchors[HeroineAnchor.Door] = c + new Vector2(-sx, -sy * 0.1f);
        Anchors[HeroineAnchor.Window] = c + new Vector2(-sx * 0.55f, sy);
        Anchors[HeroineAnchor.Cradle] = c + new Vector2(0f, sy * 1.05f);
        Anchors[HeroineAnchor.Bed] = c + new Vector2(sx * 0.65f, sy * 0.85f);
        Anchors[HeroineAnchor.MidwifeHands] = c + new Vector2(sx * 0.9f, -sy * 0.7f);
        foreach (KeyValuePair<HeroineAnchor, Vector2> a in Anchors)
        {
            GameObject g = Piece("Capa_" + a.Key);
            Ring(g.transform, a.Value, 0.75f, Frozen, 0.07f);
            Ring(g.transform, a.Value, 0.35f, new Color(1f, 0.93f, 0.75f, 0.8f), 0.05f);
        }
        // Kamera butun capalari (ve aralarindaki oyuncuyu) ekranda tutar.
        Rect frame = new Rect(c, Vector2.zero);
        foreach (Vector2 a in Anchors.Values)
            frame = Rect.MinMaxRect(Mathf.Min(frame.xMin, a.x), Mathf.Min(frame.yMin, a.y), Mathf.Max(frame.xMax, a.x), Mathf.Max(frame.yMax, a.y));
        FrameArena(Rect.MinMaxRect(frame.xMin - 1.6f, frame.yMin - 1.6f, frame.xMax + 1.6f, frame.yMax + 1.6f));
    }

    protected override void StartChain()
    {
        BeginMonth();
    }

    private HeroineForm Form => Forms[Mathf.Clamp(Months.Month - 1, 0, Forms.Count - 1)];

    private void BeginMonth()
    {
        if (Months.AtWindow)
        {
            jumpFrom = transform.position;
            jumpTo = Anchors.TryGetValue(HeroineFormChain.WindowAnchor, out Vector2 w) ? w : (Vector2)transform.position;
            CurrentAnchor = HeroineFormChain.WindowAnchor;
            step = Step.Jump;
            stepUntil = Time.time + 0.3f;
            return;
        }
        jumpFrom = transform.position;
        CurrentAnchor = Form.anchor;
        jumpTo = Anchors.TryGetValue(Form.anchor, out Vector2 at) ? at : (Vector2)transform.position;
        step = Step.Jump;
        stepUntil = Time.time + 0.25f;
    }

    protected override bool TickChain(float now)
    {
        TickEcho(now);
        switch (step)
        {
            case Step.Jump:
            {
                float k = 1f - Mathf.Clamp01((stepUntil - now) / 0.25f);
                Vector2 p = Vector2.Lerp(jumpFrom, jumpTo, Mathf.SmoothStep(0f, 1f, k));
                Boss.PlaceAt(p);
                if (now < stepUntil) return true;
                Boss.PlaceAt(jumpTo);
                if (Months.AtWindow)
                {
                    OpenWindow();
                    return true;
                }
                // Capada durur, kiliclari parlar, cumlesinin ilk kelimeleri: uyari.
                string line = HeroineFormChain.Broken(Form.line, Months.Repeats);
                Boss.SayLine(line);
                SaidLines.Add(line);
                SupportPulseVisualUtility.SpawnPulse(transform.position, 0.1f, 1.0f, 0.3f, new Color(1f, 0.95f, 0.8f, 0.9f));
                step = Step.Pause;
                stepUntil = now + HeroineFormChain.IntervalFor(Months.Month);
                return true;
            }
            case Step.Pause:
                if (now < stepUntil) return true;
                step = Step.Strike;
                strikesDone = 0;
                sawCommit = false;
                hitThisForm = false;
                lastPlayerHealth = playerCombat != null ? playerCombat.currentHealth : -1f;
                return false;
            case Step.Strike:
            {
                EnemyBrainState st = Boss.BrainStateNow;
                AttackDefinition m = Boss.MoveNow;
                if (st == EnemyBrainState.Commit && lastState != EnemyBrainState.Commit && m != null && m.id != null && m.id.StartsWith(Form.move))
                {
                    strikesDone++;
                    FormsStruck++;
                    sawCommit = true;
                    if (Form.hasEcho && strikesDone == 1)
                    {
                        float delay = Mathf.Max(0.05f, Form.echoDelay) + m.LeadSeconds;
                        echoPoint = Boss.Player != null ? (Vector2)Boss.Player.position : (Vector2)transform.position;
                        echoThreat = Boss.ScheduleScriptEcho(echoPoint, 1.25f, Form.move, delay, EchoGold);
                        if (echoThreat != 0)
                        {
                            echoAt = now + delay + 1.5f; // StrikeEcho kendi adil tabaniyla uzatabilir; guvenlik payi
                            ShowEcho();
                        }
                    }
                }
                lastState = st;
                if (strikesDone >= Form.strikes && Boss.IsFree && echoAt < 0f)
                {
                    step = Step.Settle;
                    stepUntil = now + 0.25f;
                    return true;
                }
                return false;
            }
            case Step.Settle:
                if (now < stepUntil) return true;
                Months.Finish(hitThisForm);
                BeginMonth();
                return true;
        }
        return true;
    }

    protected override string ChainMove(float now, out float windup)
    {
        windup = 0f;
        if (step != Step.Strike || strikesDone >= Form.strikes || !Boss.IsFree) return null;
        // Uyaridan kisa sure sonra: adil taban (0 = hamlenin adil uyarisi). Dort atlayisin arasi strikeGap'ten kisa olmaz.
        return Form.move;
    }

    // 7. ay yankisi: ilk vurusun indigi yere ikinci capadan ikinci vurus. Vurus ve yerde dolan hayalet StrikeEcho'nun (3A);
    // burada yalniz ikinci capadan inen cizgi.
    private void ShowEcho()
    {
        GameObject g = Piece("Yanki");
        echoLine = g;
        if (Anchors.TryGetValue(Form.echoAnchor, out Vector2 from))
        {
            LineRenderer l = g.AddComponent<LineRenderer>();
            l.useWorldSpace = true;
            l.positionCount = 2;
            l.SetPosition(0, from);
            l.SetPosition(1, echoPoint);
            l.startWidth = l.endWidth = 0.06f;
            l.sharedMaterial = LineMat;
            l.startColor = l.endColor = new Color(1f, 0.85f, 0.6f, 0.6f);
        }
    }

    private void TickEcho(float now)
    {
        if (echoAt < 0f || now < echoAt) return;
        // Guvenlik: yanki cozulmeden sure doldu (sahip olduyse StrikeEcho zaten kapatir); zincir takilmasin.
        echoAt = -1f;
        echoThreat = 0;
        if (echoLine != null) Destroy(echoLine);
    }
}
