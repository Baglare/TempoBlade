using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hat 3F: Demon King (Insan rotasi ebeveyni; yazi-masasi-2.md 4.4).
/// - Faz 1 Taht salonu: mevcut kimlik.
/// - Faz 2 Saniyede donmus halk: arena Saray Avlusu'na (dogum odasina giden yol) doner; yolda o gece donmus seytan halki heykel
///   gibi durur. DK halkina asla vurmaz: oyuncu birinin arkasindaysa vurmaz, etrafindan dolanir. Her saklanis sayilir
///   (RunManager.parentRecord.hidBehindPeople); saniye anindaki cumle buna gore degisir. Guc farki yok, yalniz soz.
/// - Saniye ani: "Halkim icin. Senin icin bile." + "Onlara dokunmadin." / "Onlari kalkan yaptin." + ad.
/// - Faz 3 Bes Yuk (donmus dogum odasi): bes devasa vurus; her biri adini soyler, kizil cizgiyle gosterilen seridi yariga
///   acar, oda kuculur. Son zeminde, yarigin kiyisinda diz coker: Pencere. Aciklikta olurse son zeminle yariga duser (boss'larin
///   yariga dusmedigi kuralin tek, sahnelenmis istisnasi; IRiftFallImmune ve sinif kurali degismez).
/// </summary>
public sealed class DemonKingScript : ParentScript
{
    // ── test okur ──
    public readonly List<Vector2> People = new List<Vector2>();
    public readonly HideCounter Hides = new HideCounter();
    public int HeldForPeople { get; private set; }
    public int BurdensDropped { get; private set; }
    public readonly List<Rect> OpenBands = new List<Rect>();
    public Rect Floor { get; private set; }
    public int PlayerPushedOut { get; private set; }
    public bool FellIntoRift { get; private set; }
    public readonly List<string> SaidLines = new List<string>();

    public override HikayeKisi Kisi => HikayeKisi.DemonKing;
    protected override string WeaponId => "BabaninBoynuzu";
    protected override string MomentLine()
    {
        RunManager run = RunManager.Instance;
        int hides = run != null && run.parentRecord.hidBehindPeople >= 0 ? run.parentRecord.hidBehindPeople : Hides.Count;
        string first = Boss.Profile != null ? Boss.Profile.Line("saniye", "Halkım için. Senin için bile.") : "Halkım için. Senin için bile.";
        return FrozenPeopleRules.MomentLine(hides) + " " + first;
    }
    protected override string OtherParentOpening(ParentWindowOutcome firstOutcome) =>
        firstOutcome == ParentWindowOutcome.Taken ? "Sözünü bile bitirtmedin."
        : firstOutcome == ParentWindowOutcome.Given ? "Kılıcını sana verdi. Sen yine de geldin."
        : "Onu da mı aldın?";
    protected override string WindowLine => BurdenRules.WindowLine;
    protected override string WindowLineGiven => BurdenRules.WindowLineGiven;
    protected override string WindowLineCut => BurdenRules.WindowLineCut;

    // ───────────── Faz 2: donmus halk ─────────────

    private static readonly Vector2[] PeopleLayout =
    {
        new Vector2(-6f, 1.4f), new Vector2(-3.2f, -1.6f), new Vector2(0f, 2.0f),
        new Vector2(3.0f, -1.0f), new Vector2(6.0f, 1.8f), new Vector2(1.4f, -3.4f),
    };
    private float sideStepUntil = -1f;
    private Vector2 sideStepDir;
    private int sideStepSide; // 0: saklanis yok; -1/+1: bu saklanisin yonu
    private const float SideStepBody = 0.5f; // boss govdesi 1x1 kutu (EnemyBoss detour ile ayni)
    /// <summary>Olcum (MKDusman): baslatilan yan adim sayisi.</summary>
    public int SideSteps { get; private set; }

    /// <summary>Yan adim yonu acik mi: 1,5 birim ileride arena icinde ve yol sabit engelsiz.</summary>
    private bool SideOpen(Rect bounds, Vector2 me, Vector2 dir)
    {
        Vector2 probe = me + dir * 1.5f;
        return bounds.Contains(probe) && EnemyLineOfSightUtility.HasClearBodyPath(me, probe, SideStepBody, transform, 0.1f);
    }

    protected override void BuildPhase2()
    {
        Rect b = BossArena.Bounds;
        Vector2 c = b.center;
        People.Clear();
        foreach (Vector2 o in PeopleLayout)
        {
            Vector2 p = c + o;
            p.x = Mathf.Clamp(p.x, b.xMin + 1.5f, b.xMax - 1.5f);
            p.y = Mathf.Clamp(p.y, b.yMin + 1.2f, b.yMax - 1.2f);
            People.Add(p);
            GameObject g = Piece("DonmusHalk");
            g.layer = WallLayer;
            g.transform.position = p;
            var col = g.AddComponent<CircleCollider2D>();
            col.radius = FrozenPeopleRules.BodyRadius * 0.8f;
            var rb = g.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;
            Ring(g.transform, p, FrozenPeopleRules.BodyRadius, Frozen, 0.05f);
            Statue(g.transform, p);
        }
    }

    protected override void ClearPhase2()
    {
        RunManager run = RunManager.Instance;
        if (run != null) run.parentRecord.hidBehindPeople = Hides.Count;
        ClearSetPieces();
        People.Clear();
    }

    /// <summary>Donmus figur: 3B kapsul govde + bas (yalniz gorunum), Iso3DVisual ile ayni yerlesim kurali.</summary>
    private void Statue(Transform parent, Vector2 at)
    {
        Material m = StatueMat;
        Quaternion tilt = Iso3DSettings.Tilt;
        Vector3 ground = new Vector3(at.x, at.y, Iso3DSettings.DepthForY(at.y));
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Destroy(body.GetComponent<Collider>());
        body.name = "Govde";
        body.transform.SetParent(parent, true);
        body.transform.SetPositionAndRotation(ground + tilt * Vector3.up * 0.85f, tilt * Quaternion.Euler(0f, Random.Range(0f, 360f), Random.Range(-8f, 8f)));
        body.transform.localScale = new Vector3(0.55f, 0.85f, 0.45f);
        body.GetComponent<Renderer>().sharedMaterial = m;
        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(head.GetComponent<Collider>());
        head.name = "Bas";
        head.transform.SetParent(parent, true);
        head.transform.SetPositionAndRotation(ground + tilt * Vector3.up * 1.95f, tilt);
        head.transform.localScale = Vector3.one * 0.38f;
        head.GetComponent<Renderer>().sharedMaterial = m;
    }

    private static Material statueMat;
    private static Material StatueMat
    {
        get
        {
            if (statueMat != null) return statueMat;
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            statueMat = new Material(s) { name = "DonmusHalk" };
            Color c = new Color(0.46f, 0.4f, 0.78f, 1f);
            if (statueMat.HasProperty("_BaseColor")) statueMat.SetColor("_BaseColor", c);
            if (statueMat.HasProperty("_Color")) statueMat.SetColor("_Color", c);
            if (statueMat.HasProperty("_EmissionColor"))
            {
                statueMat.EnableKeyword("_EMISSION");
                statueMat.SetColor("_EmissionColor", new Color(0.18f, 0.12f, 0.45f));
            }
            return statueMat;
        }
    }

    protected override bool TickEarly(float now)
    {
        if (Boss.PhaseIndex != 1 || Boss.Player == null || People.Count == 0) return false;
        Vector2 me = transform.position, pl = Boss.Player.position;
        bool hidden = FrozenPeopleRules.Hidden(me, pl, People);
        Hides.Tick(hidden, now);
        if (now < sideStepUntil)
        {
            // M/K (M05): adim sabit engele (heykel, kristal, taht) girmez; giriyorsa yan adim biter. Eski PlaceAt govdeyi her kare
            // engelin icine itiyor, fizik geri itiyordu (titreme).
            Vector2 next = me + sideStepDir * 3.2f * Time.deltaTime;
            if (EnemyLineOfSightUtility.IsClearOfFixedObstacles(next, SideStepBody, transform)) { Boss.PlaceAt(next); return true; }
            sideStepUntil = -1f;
            sideStepSide = -sideStepSide;
        }
        if (!hidden) { sideStepSide = 0; return false; }
        // Halkina vurmaz: hamle baslatmaz (suren hamle kesilmez), etrafindan dolanir.
        if (!Boss.IsFree) return false;
        HeldForPeople++;
        Vector2 to = pl - me;
        Vector2 side = new Vector2(-to.y, to.x).normalized;
        // M/K (M05): yon saklanis boyunca ayni kalir. Eski kod her 0,45 sn'de yazi-tura atiyordu: yari olasilikla bir onceki adimi
        // geri aliyor, heykel oyuncuya yakinken (gorus cizgisi yavas kayar) kral heykelin arkasinda saga sola salinip kaliyordu.
        // Zar tohumlu (Boss.ScriptRoll01). Iki yan da kapaliysa saldirmadan oyuncuya dogru yurur (asagida).
        if (sideStepSide == 0) sideStepSide = Boss.ScriptRoll01() < 0.5f ? -1 : 1;
        Rect b = BossArena.Bounds;
        if (!SideOpen(b, me, side * sideStepSide)) sideStepSide = -sideStepSide;
        if (!SideOpen(b, me, side * sideStepSide))
        {
            // Iki yan da kapali (heykele dayanmis): saldirmadan ortak motorla oyuncuya dogru yurur (kucuk yuvarlak engelden kayar).
            Boss.ScriptWalk(pl, 1.5f);
            return true;
        }
        sideStepDir = side * sideStepSide;
        sideStepUntil = now + 0.45f;
        SideSteps++;
        return true;
    }

    // ───────────── Faz 3: Bes Yuk ─────────────

    private enum Step { Announce, Strike, Settle, Kneel }
    private Step step;
    private float stepUntil;
    private int burden;
    private EnemyBrainState lastState;
    private float impactAt = -1f;
    private GameObject telegraph;
    private Rect arenaRect;
    private float bandPlayerX; // uyari anindaki oyuncu yarisi: acilan serit uyarilanla ayni kalir

    protected override void BuildPhase3()
    {
        Rect b = BossArena.Bounds;
        // Oda kamera boyunda (ve kucuk) kurulur: 20 x 11'i gecmez.
        float w = Mathf.Min(20f, b.width - 2f), h = Mathf.Min(11f, b.height - 2f);
        arenaRect = new Rect(b.center.x - w * 0.5f, b.center.y - h * 0.5f, w, h);
        Floor = arenaRect;
        // Odanin disi zaten bosluk: kenar seridi cizgisi.
        Strip(Piece("BesYuk_Oda").transform, arenaRect, new Color(0.9f, 0.6f, 0.4f, 0.5f), 0.08f);
        FrameArena(Rect.MinMaxRect(arenaRect.xMin - 0.8f, arenaRect.yMin - 0.8f, arenaRect.xMax + 0.8f, arenaRect.yMax + 0.8f));
    }

    protected override void StartChain()
    {
        burden = 0;
        BeginBurden();
    }

    private void BeginBurden()
    {
        if (burden >= BurdenRules.Burdens)
        {
            step = Step.Kneel;
            stepUntil = Time.time + 0.6f;
            // Son zeminde, yarigin kiyisinda.
            Rect last = BurdenRules.Band(arenaRect, BurdenRules.Burdens - 1, bandPlayerX);
            Vector2 edge = new Vector2(Floor.center.x < last.center.x ? Floor.xMax - 0.7f : Floor.xMin + 0.7f, Floor.center.y);
            Boss.PlaceAt(edge);
            return;
        }
        string line = BurdenRules.Lines[burden];
        Boss.SayLine(line);
        SaidLines.Add(line);
        bandPlayerX = PlayerX;
        Rect band = BurdenRules.Band(arenaRect, burden, bandPlayerX);
        telegraph = Piece("Yuk_" + (burden + 1) + "_Uyari");
        Strip(telegraph.transform, band, Crimson, 0.12f);
        step = Step.Announce;
        stepUntil = Time.time + 0.7f;
    }

    private float PlayerX => Boss.Player != null ? Boss.Player.position.x : arenaRect.center.x;

    /// <summary>Faz 3 boyunca oyuncu kalan zeminde tutulur (zeminin disi bosluk; yalniz seritteki itme yetmez).</summary>
    private void LateUpdate()
    {
        if (arenaRect.width <= 0f || Boss == null || Boss.IsDead) return;
        Transform p = Boss.Player;
        if (p == null) return;
        Vector2 at = p.position, to = BurdenRules.KeepOn(at, Floor);
        if (to == at) return;
        Rigidbody2D prb = p.GetComponent<Rigidbody2D>();
        if (prb != null) prb.position = to;
        p.position = to;
    }

    protected override bool TickChain(float now)
    {
        switch (step)
        {
            case Step.Announce:
                if (now < stepUntil) return true;
                step = Step.Strike;
                impactAt = -1f;
                lastState = Boss.BrainStateNow;
                return false;
            case Step.Strike:
            {
                EnemyBrainState st = Boss.BrainStateNow;
                AttackDefinition m = Boss.MoveNow;
                if (impactAt < 0f && st == EnemyBrainState.Commit && lastState != EnemyBrainState.Commit && m != null
                    && m.id != null && m.id.StartsWith(BurdenRules.Moves[burden]))
                    impactAt = now + m.LeadSeconds + 0.05f;
                lastState = st;
                if (impactAt >= 0f && now >= impactAt)
                {
                    OpenBand();
                    step = Step.Settle;
                    return false;
                }
                return false;
            }
            case Step.Settle:
                if (!Boss.IsFree) return false;
                burden++;
                BeginBurden();
                return true;
            case Step.Kneel:
                if (now < stepUntil) return true;
                OpenWindow();
                return true;
        }
        return true;
    }

    protected override string ChainMove(float now, out float windup)
    {
        windup = 0f;
        if (step != Step.Strike || impactAt >= 0f || !Boss.IsFree || burden >= BurdenRules.Burdens) return null;
        return BurdenRules.Moves[burden];
    }

    private void OpenBand()
    {
        Rect band = BurdenRules.Band(arenaRect, burden, bandPlayerX);
        Floor = BurdenRules.FloorAfter(arenaRect, burden + 1, bandPlayerX);
        OpenBands.Add(band);
        BurdensDropped++;
        if (telegraph != null) Destroy(telegraph);
        AudioManager.Play(AudioEventId.BossRiftOpen, gameObject, (Vector3)band.center);
        GameObject g = Wall("Yarik_" + (burden + 1), band, new Color(0.55f, 0.25f, 1f, 0.9f));
        // Yarigin ici: koyu dolgu (uzun eksen boyunca serit genisliginde cizgi).
        var fill = new GameObject("Dolgu");
        fill.transform.SetParent(g.transform, true);
        LineRenderer l = fill.AddComponent<LineRenderer>();
        l.useWorldSpace = true;
        bool wide = band.width >= band.height;
        l.positionCount = 2;
        l.SetPosition(0, wide ? new Vector3(band.xMin, band.center.y, 0f) : new Vector3(band.center.x, band.yMin, 0f));
        l.SetPosition(1, wide ? new Vector3(band.xMax, band.center.y, 0f) : new Vector3(band.center.x, band.yMax, 0f));
        l.startWidth = l.endWidth = wide ? band.height : band.width;
        l.sharedMaterial = LineMat;
        l.startColor = l.endColor = new Color(0.03f, 0.01f, 0.06f, 0.92f);
        l.sortingOrder = 4;
        // Seritteki oyuncu (ve boss) zemine itilir: vurus zaten indi; zemin kayar.
        Transform p = Boss.Player;
        if (p != null && band.Contains((Vector2)p.position))
        {
            Vector2 to = BurdenRules.PushOut(p.position, band, Floor);
            Rigidbody2D prb = p.GetComponent<Rigidbody2D>();
            if (prb != null) prb.position = to;
            p.position = to;
            PlayerPushedOut++;
        }
        if (band.Contains((Vector2)transform.position)) Boss.PlaceAt(BurdenRules.PushOut(transform.position, band, Floor));
    }

    protected override void OnTakenDeath()
    {
        if (OpenBands.Count == 0) return;
        Rect nearest = OpenBands[0];
        float best = float.MaxValue;
        foreach (Rect r in OpenBands)
        {
            float d = Vector2.Distance(r.center, transform.position);
            if (d < best) { best = d; nearest = r; }
        }
        FellIntoRift = true;
        StartCoroutine(Fall(nearest));
    }

    private IEnumerator Fall(Rect band)
    {
        Vector2 from = transform.position;
        Vector2 into = new Vector2(Mathf.Clamp(from.x, band.xMin + 0.4f, band.xMax - 0.4f), Mathf.Clamp(from.y, band.yMin + 0.4f, band.yMax - 0.4f));
        AudioManager.Play(AudioEventId.ArenaRiftFall, gameObject, transform.position);
        for (float e = 0f; e < 0.5f; e += Time.deltaTime)
        {
            Vector2 at = Vector2.Lerp(from, into, Mathf.SmoothStep(0f, 1f, e / 0.5f));
            Boss.PlaceAt(at);
            yield return null;
        }
        Boss.PlaceAt(into);
        SupportPulseVisualUtility.SpawnPulse(into, 0.2f, 1.8f, 0.35f, new Color(0.55f, 0.25f, 1f, 0.9f));
    }
}
