using System;
using System.Collections.Generic;

// Savunulabilirlik kurali (belge 10.3: "ekrani ayni anda kacinilmaz saldiriyla kaplama yok"). Saf C#.
// Soru: dusman darbelerinin (yakin dovus ve V3'te mermiler) zaman cizelgesinde, hicbir hata yapmayan ve hicbir perk'i
// olmayan bir oyuncunun her darbeye yasal bir cevabi (Dash, Parry / Kanli Kabul, Gard / Kanli Durus, uzun ucan mermide
// konum) var mi? Oyuncunun GERCEK bekleme surelerine bakilmaz: bosa giden Parry cezasiz kalmaz, perk'le kisalan bekleme
// dusmani hizlandirmaz. Hicbir sure degismez; yalniz yeni bir saldirinin BASLAMASI cizelge uygun olana kadar ertelenir.
//
// V3 (P7, tasarim 6.2 "StrikeFairness V3"): savunma modeli CombatCoreRules'taki V3 oyuncusudur -- Parry hazirligi 0.03,
// pencere 0.18, basari beklemesi normal 0.18 (hatasiz oyuncu Perfect'e guvenmez), hareketli Parry pencere x0.85 / basari
// beklemesi x1.5, Dash baslangici 0.02 + dokunulmazlik 0.16; V2'nin baglama carpilan uzun Parry beklemesi kalkti.
// Yonlu savunma: tek pencere yalniz kendi sektorundeki darbeleri karsilar (ayni sahip kurali yalniz yon bilinmiyorsa).
// Basarili Parry'den sonra tus tutulursa Gard (kapasiteli) ayni sektordeki darbeleri emer. Normal Parry'ye dayanan zincir
// (chainSurvivesParry) kesilmez. Oyuncunun GORUNUR zorunlu kilidi (dusman Parry'si, Clash yenilgisi, kirilan gard) baslangic
// durumudur: kilitli oyuncuya cevapsiz ikinci tehdit verilmez; yalniz acik cezalandirma hamlesi (Punish) kilit icinde
// cevapsiz kalabilir (ayni anda tek zincir).

/// <summary>
/// Savunma modelinin sureleri. Hepsi oyuncunun gercek taban degerlerinden gelir (ActionRules V3 + PlayerController +
/// ParrySystem / form); burada yeni denge sayisi yoktur.
/// </summary>
public struct DefenseProfile
{
    public float dashCover, dashActive, dashRecovery, dashCooldown;
    /// <summary>V3 Dash baslangici (sn): dokunulmazlik yok; dokunulmazlik bundan sonra dashCover surer.</summary>
    public float dashStartup;
    public float handStartup, handWindow, handExtension, handMaxWindow, handRecovery, handCooldown;
    /// <summary>El savunmasi parry'lenemez darbeye de cevap mi (Kanli Kabul evet -- kabul edilebilirse, Parry hayir).</summary>
    public bool handAnswersUnparryable;
    /// <summary>Basarili el savunmasi saldiranin zincirini keser mi (Parry tepkisi evet, Kanli Kabul hayir).</summary>
    public bool handStopsChain;
    public float focusSettle;
    public float focusedStart, focusedCooldown, transitionStart, transitionCooldown, combinedStart, combinedCooldown;

    // ── V3 ──
    /// <summary>
    /// Tek pencerenin / gardin ayni anda karsiladigi yon payi (derece, yari aci; sektor yari acisi - temas payi). 0 = yon
    /// modeli yok (eski kural: tek pencere yalniz ayni saldirani sayar).
    /// </summary>
    public float handHalfAngle;
    /// <summary>Dash icinde baslayan (hareketli) savunmanin pencere carpani; 0 = 1.</summary>
    public float movingWindowMultiplier;
    /// <summary>Hareketli savunmanin basari beklemesi carpani (baglam carpaninin yerine); 0 = combinedCooldown (eski).</summary>
    public float movingSuccessCooldownMultiplier;
    /// <summary>Gard / Kanli Durus kapasitesi; 0 = gard cevabi yok.</summary>
    public float guardCapacity;
    public float guardCostNormal, guardCostHeavy;
    /// <summary>Kanli Durus gard tuketim carpani (Insan 1).</summary>
    public float guardCostMultiplier;
    public float guardRegenDelay, guardRegenPerSecond;
    /// <summary>Gard bu kapasitenin altinda baslamaz (PlayerGuardRules.CanStart).</summary>
    public float guardMinStart;
    /// <summary>Gelecek darbede pencere / dokunulmazlik kenar payi (sn; kare kaymasi). 0 = yok.</summary>
    public float timingMargin;

    private static DefenseProfile Common(ActionRules r, float dashActive, float dashCooldown)
    {
        r = r ?? new ActionRules();
        float move = Math.Max(0.02f, dashActive);
        float startup = Math.Max(0f, Math.Min(r.dashStartupSeconds, move * 0.5f));
        float cover = Math.Max(0f, Math.Min(r.dashInvulnerabilitySecondsV3, move - startup - Math.Max(0f, r.dashExitMinSeconds)));
        return new DefenseProfile
        {
            dashCover = cover, dashStartup = startup, dashActive = dashActive, dashRecovery = r.dashRecovery, dashCooldown = dashCooldown,
            focusSettle = r.focusSettleSeconds,
            focusedStart = r.focusedStartMultiplier, focusedCooldown = r.focusedCooldownMultiplier,
            transitionStart = r.transitionStartMultiplier, transitionCooldown = r.transitionCooldownMultiplier,
            combinedStart = r.combinedStartMultiplier, combinedCooldown = r.combinedCooldownMultiplier,
            movingWindowMultiplier = r.movingParryWindowMultiplier,
            movingSuccessCooldownMultiplier = r.movingParrySuccessCooldownMultiplier,
            guardCapacity = Math.Max(0f, r.guardCapacity),
            guardCostNormal = r.guardCostNormal, guardCostHeavy = r.guardCostHeavy, guardCostMultiplier = 1f,
            guardRegenDelay = r.guardRegenDelaySeconds, guardRegenPerSecond = r.guardRegenPerSecond,
            guardMinStart = r.guardMinStartCapacity,
        };
    }

    /// <summary>
    /// Insan / formsuz Parry. window: taban pencere (ActionRules.parryWindowSecondsV3 x form / Tempo hizi); uzama ve tavan
    /// blok basina pencere uzamasidir (savunma sayilmaz, yalniz bitisi geciktirir).
    /// </summary>
    public static DefenseProfile Parry(ActionRules r, float dashActive, float dashCooldown, float window, float extension, float maxWindow,
        StrikeFairnessRules fairness = null)
    {
        r = r ?? new ActionRules();
        fairness = fairness ?? new StrikeFairnessRules();
        DefenseProfile p = Common(r, dashActive, dashCooldown);
        p.handStartup = r.parryPrepSecondsV3; p.handWindow = window; p.handExtension = extension; p.handMaxWindow = maxWindow;
        p.handRecovery = r.parryRecovery;
        p.handCooldown = r.ParryOutcomeCooldown(DefenseOutcomeClass.Normal);
        p.handStopsChain = true;
        p.handHalfAngle = Math.Max(0f, r.parryHalfAngleHuman - Math.Max(0f, fairness.sectorMarginDegrees));
        p.timingMargin = Math.Max(0f, fairness.timingMarginSeconds);
        return p;
    }

    /// <summary>Iblis Kanli Kabul / Kanli Durus. cooldownRatio: form (ve dis) bekleme carpani.</summary>
    public static DefenseProfile BloodAccept(ActionRules r, float dashActive, float dashCooldown, float window, float cooldownRatio,
        StrikeFairnessRules fairness = null)
    {
        r = r ?? new ActionRules();
        fairness = fairness ?? new StrikeFairnessRules();
        DefenseProfile p = Common(r, dashActive, dashCooldown);
        p.handStartup = r.parryPrepSecondsV3; p.handWindow = window; p.handMaxWindow = window;
        p.handRecovery = r.bloodAcceptRecovery;
        p.handCooldown = r.BloodAcceptOutcomeCooldown(DefenseOutcomeClass.Normal) * Math.Max(0.05f, cooldownRatio);
        p.handAnswersUnparryable = true;
        p.handHalfAngle = Math.Max(0f, r.bloodAcceptHalfAngle - Math.Max(0f, fairness.sectorMarginDegrees));
        p.timingMargin = Math.Max(0f, fairness.timingMarginSeconds);
        p.guardCostMultiplier = Math.Max(0f, r.bloodStanceGuardCostMultiplier);
        return p;
    }

    /// <summary>Darbeden en cok bu kadar once savunma tusuna basilmis olabilir (o darbenin cevabi artik degismez).</summary>
    public float AnswerLead
    {
        get { return Math.Max(dashStartup + dashCover * 0.5f, handStartup * Math.Max(1f, transitionStart) + handWindow * 0.5f); }
    }

    /// <summary>Bir darbenin sonraki darbeleri etkileyebilecegi en uzun sure (gecmis bu kadar tutulur).</summary>
    public float Horizon
    {
        get
        {
            float worst = Math.Max(1f, Math.Max(combinedCooldown, Math.Max(transitionCooldown, Math.Max(focusedCooldown, movingSuccessCooldownMultiplier))));
            float dash = dashActive + dashRecovery + dashCooldown * worst;
            float hand = handStartup * Math.Max(1f, transitionStart) + Math.Max(handWindow + handExtension, handMaxWindow)
                + handRecovery + handCooldown * worst;
            return Math.Max(dash, hand) + focusSettle;
        }
    }

    /// <summary>Hareketli savunmanin pencere carpani (0 ya da 1 = yok).</summary>
    public float MovingWindow { get { return movingWindowMultiplier > 0f ? movingWindowMultiplier : 1f; } }

    /// <summary>Karsilanan darbenin gard tuketimi (temkinli: hafif darbe normal sayilir).</summary>
    public float GuardCost(bool heavy)
    {
        return (heavy ? guardCostHeavy : guardCostNormal) * (guardCostMultiplier > 0f ? guardCostMultiplier : 1f);
    }
}

/// <summary>
/// Cozucunun baslangic durumu: oyuncunun GORUNUR zorunlu kilitleri (ActionResolver.LockOf; gizli normal bekleme degil).
/// Kilit suresince o eylem baslatilamaz. Hareket kilidi uzun ucan mermiden konumla kacinmayi kapatir.
/// </summary>
public struct DefenseStart
{
    public float handLockedUntil, dashLockedUntil, guardLockedUntil, moveLockedUntil;

    public static DefenseStart None
    {
        get
        {
            return new DefenseStart
            {
                handLockedUntil = float.NegativeInfinity, dashLockedUntil = float.NegativeInfinity,
                guardLockedUntil = float.NegativeInfinity, moveLockedUntil = float.NegativeInfinity
            };
        }
    }

    /// <summary>Savunmayi (el ya da Dash) kilitleyen en gec an: cezalandirma hamlesi bundan once inerse cevapsiz kalabilir.</summary>
    public float DefenseLockedUntil { get { return Math.Max(handLockedUntil, dashLockedUntil); } }
}

/// <summary>Cizelgedeki tek darbe (yakin dovus ya da mermi varisi).</summary>
public struct Strike
{
    public float time;
    public int ownerId;
    /// <summary>Ayni hamle dizisinin darbeleri ayni kimligi tasir (Parry dizinin kalanini keser).</summary>
    public int chainId;
    public bool parryable;
    /// <summary>
    /// Zinciri bu darbede kesildi: gecmiste Parry ile karsilandi sayilir (Dash secilseydi zincir surerdi). Yalniz el
    /// savunmasi zincir kesen profilde anlamlidir.
    /// </summary>
    public bool handOnly;
    /// <summary>Dash ile karsilandigi biliniyor (deneme oyuncusu yazar; oyunda kullanilmaz).</summary>
    public bool dashOnly;
    /// <summary>Tutulan Gard ile karsilandigi biliniyor (deneme oyuncusu yazar; oyunda kullanilmaz).</summary>
    public bool guardOnly;
    /// <summary>Simdi baslamak isteyen saldirinin darbesi: cevabi henuz verilmedi ve sorudan once baslayamaz.</summary>
    public bool fresh;

    // ── V3 ──
    /// <summary>Darbenin oyuncuya geldigi yon (derece, oyuncudan saldirgana); hasAngle false ise bilinmiyor (sahip kurali).</summary>
    public bool hasAngle;
    public float angle;
    /// <summary>Akiskan / agir zincir: normal Parry yalniz bu darbeyi engeller, zincir surer (chainSurvivesParry).</summary>
    public bool survivesParry;
    public bool notGuardable;
    public bool notBloodAcceptable;
    public bool notDodgeable;
    /// <summary>Agir darbe: gard tuketimi agir.</summary>
    public bool heavy;
    /// <summary>Acik cezalandirma hamlesi (AttackTag.Punish): oyuncunun gorunur kilidi icinde cevapsiz kalabilir.</summary>
    public bool concede;
    /// <summary>Uzun ucan mermi: hareket kilidi yoksa konum degistirerek kacinilir.</summary>
    public bool sidestep;
    /// <summary>Mermi: release aninda ateslendi (kesilen atici ucan mermiyi geri alamaz).</summary>
    public bool projectile;
    public float release;
}

/// <summary>Cozucunun buldugu savunma eylemi (deneme: gercek ActionResolver'da tekrar oynatilir).</summary>
public struct DefenseStep
{
    public bool dash;
    public float begin;
    /// <summary>El savunmasinda pencerenin acildigi an.</summary>
    public float open;
    /// <summary>El savunmasinin yonu (derece; hasAim false ise bilinmiyor).</summary>
    public bool hasAim;
    public float aim;
    /// <summary>Pencere kapaninca tus tutulur: Gard guardFrom anindan sonraki eyleme kadar surer.</summary>
    public bool guard;
    public float guardFrom;
    /// <summary>Pencerenin acildigi darbenin sahibi (yon bilinmiyorsa pencere yalniz ayni saldirani karsilar).</summary>
    public int owner;
}

/// <summary>
/// Verilen darbelere yasal Dash / el savunmasi / Gard arar (sinirli derinlik oncelikli arama).
/// now + AnswerLead'e kadarki (yeni olmayan) darbelerin cevabi artik verilmistir ve hangisinin secildigi bilinmez: secilebilecek BUTUN
/// cevaplardan sonra kalan darbeler savunulabilmelidir. Sonraki darbeler icin tek bir plan yeter.
/// </summary>
public sealed class DefenseSolver
{
    /// <summary>Yerlesmis darbelerin kendisi cevapsiz kalmisti (Dead) / kalan darbeler savunulamiyor (Fail) / Ok.</summary>
    public enum Result { Dead = -1, Fail = 0, Ok = 1 }

    private const int MaxNodes = 4000;
    private const float Eps = 0.0005f;

    private struct State
    {
        public float dashStart, dashEnd, dashReady, bindingBeforeDash;
        public float handBegin, handOpen, handWindowEnd, handEnd, handReady;
        // Gard planlandiysa: gard hic baslamazsa (once Dash gelirse) Parry toparlanmasi tam surer.
        public float handEndNoGuard, handCooldownMult;
        public int handOwner;
        public bool handHasAim;
        public float handAim;
        // V3 Gard: basarili pencereden sonra tutulan tus.
        public bool guarding;
        public float guardFrom, guardAim, guardValue, guardRegenFrom;
        /// <summary>Tutulan gardin emdigi son darbe: gard bundan once birakilamaz (sonraki savunma gecmisi degistirmez).</summary>
        public float guardLastUse;
        public bool guardHasAim;
        public int guardOwner;
        // Kilit icinde cevapsiz birakilan cezalandirma zinciri (0 = yok; ayni anda tek).
        public int concededChain;
    }

    private IList<Strike> strikes;
    private DefenseProfile p;
    private DefenseStart start;
    private float settled, asked, slack;
    private int nodes;
    private readonly List<int> stopped = new List<int>(8);
    private readonly List<DefenseStep> plan = new List<DefenseStep>(16);

    /// <summary>Son basarili aramanin plani (yalniz Solve'dan sonra anlamli; baslangic sirasinda olmayabilir).</summary>
    public IList<DefenseStep> Plan { get { return plan; } }

    /// <summary>sorted: zamana gore sirali darbeler. Arama butcesi asilirsa guvenli taraf: cozum yok sayilir.</summary>
    public bool Solve(IList<Strike> sorted, DefenseProfile profile)
    {
        return Evaluate(sorted, profile, float.NegativeInfinity) == Result.Ok;
    }

    /// <summary>now: sorunun soruldugu an (yerlesmis darbeler ve yeni darbelerin en erken cevabi buna gore).</summary>
    public Result Evaluate(IList<Strike> sorted, DefenseProfile profile, float now, float futureSlack = 0f)
    {
        return Evaluate(sorted, profile, now, futureSlack, DefenseStart.None);
    }

    /// <summary>playerLocks: oyuncunun simdi gorunur zorunlu kilitleri (now'dan sonra baslayan cevaplara uygulanir).</summary>
    public Result Evaluate(IList<Strike> sorted, DefenseProfile profile, float now, float futureSlack, DefenseStart playerLocks)
    {
        strikes = sorted;
        p = profile;
        start = playerLocks;
        asked = now;
        slack = futureSlack;
        settled = now + profile.AnswerLead;
        nodes = 0;
        stopped.Clear();
        plan.Clear();
        const float never = float.NegativeInfinity;
        return Search(0, new State
        {
            dashStart = never, dashEnd = never, dashReady = never, bindingBeforeDash = never,
            handBegin = never, handOpen = never, handWindowEnd = never, handEnd = never, handReady = never,
            guardFrom = float.PositiveInfinity, guardValue = profile.guardCapacity, guardRegenFrom = never,
        });
    }

    private static float AngleDiff(float a, float b)
    {
        float d = (a - b) % 360f;
        if (d < 0f) d += 360f;
        return d > 180f ? 360f - d : d;
    }

    /// <summary>
    /// Darbe bu yone acilmis savunmanin sektorunde mi? Iki yon de biliniyorsa aci (handHalfAngle); bilinmiyorsa eski
    /// kural: yalniz ayni saldiran (farkli dusmanlar farkli yonden gelebilir).
    /// </summary>
    private bool Shares(Strike k, int owner, bool hasAim, float aim)
    {
        if (k.hasAngle && hasAim && p.handHalfAngle > 0f) return AngleDiff(k.angle, aim) <= p.handHalfAngle + Eps;
        return k.ownerId == owner;
    }

    private float GuardAt(State s, float t)
    {
        if (s.guarding) return s.guardValue;
        float regen = t > s.guardRegenFrom ? (t - s.guardRegenFrom) * Math.Max(0f, p.guardRegenPerSecond) : 0f;
        return Math.Min(p.guardCapacity, s.guardValue + regen);
    }

    /// <summary>Gard birakildi (yeni savunma ya da Dash): dolum gecikmeden sonra baslar.</summary>
    private void ReleaseGuard(ref State n, float at)
    {
        if (!n.guarding) return;
        n.guarding = false;
        n.guardRegenFrom = Math.Max(at, n.guardFrom) + Math.Max(0f, p.guardRegenDelay);
        n.guardFrom = float.PositiveInfinity;
    }

    private bool Locked(float begin, float until) { return begin >= asked - Eps && begin < until - Eps; }

    private Result Search(int i, State s)
    {
        if (++nodes > MaxNodes) return Result.Fail;
        if (i >= strikes.Count) return Result.Ok;
        Strike k = strikes[i];
        bool handFits = p.handAnswersUnparryable ? !k.notBloodAcceptable : k.parryable;
        bool handOnly = k.handOnly && handFits && p.handStopsChain;

        if (stopped.Contains(k.chainId)) return Search(i + 1, s);
        bool past = !k.fresh && k.time <= settled;
        // Gelecek darbede kare kaymasi payi: pencere / dokunulmazlik kenarina dusen darbe guvenilir karsilanmis sayilmaz
        // (zincir adimlari ve oyuncu girdisi bir iki kare kayabilir; inmis darbede gercekten olan sayilir).
        float m = past ? 0f : Math.Max(0f, p.timingMargin);
        // Oyunda once el savunmasi sorulur, sonra Dash. Tek pencere yalniz kendi sektorunu karsilar (Parry yonludur).
        if (handFits && Shares(k, s.handOwner, s.handHasAim, s.handAim) && k.time >= s.handOpen + m && k.time <= s.handWindowEnd - m)
            return k.dashOnly || k.guardOnly ? (k.time <= settled && !k.fresh ? Result.Dead : Result.Fail) : AfterHand(i, s, k);
        float invulnFrom = s.dashStart + p.dashStartup;
        bool covered = !handOnly && !k.notDodgeable && k.time >= invulnFrom + m && k.time <= invulnFrom + p.dashCover - m;
        // Dokunulmazlik icindeki darbe karsilanmistir. Inmis darbede oyuncu ayrica Parry de basmis olabilir (birlesik bedel):
        // o da secilebilecek bir cevaptir, ikisi birlikte sinanir.
        if (covered && !(past && handFits && !k.dashOnly && !k.guardOnly)) return Search(i + 1, s);
        // Uzun ucan mermi: hareket kilidi yoksa konumla kacinilir (eylem gerekmez).
        if (!covered && k.sidestep && !handOnly && !k.dashOnly && !k.guardOnly && k.time >= start.moveLockedUntil) return Search(i + 1, s);

        Result acc = past ? Result.Dead : Result.Fail;
        if (covered && Combine(Search(i + 1, s), past, ref acc)) return acc;
        // Tutulan Gard: sektordeki gardlanabilir darbe kapasite yettikce emilir (zinciri kesmez). Gard, gecmisten (Horizon)
        // dusmus bir pencereden beri tutuluyor olabilir: inmis darbe icin bu da oyuncunun secmis olabilecegi bir cevaptir
        // (temkinli dal; kapasite bugune kadarki dolumla). Deneme oyuncusunun inmis Gard karari da ayni yoldan.
        State gs = s;
        bool guardFits = !covered && p.guardCapacity > 0f && !k.notGuardable && !k.dashOnly && !handOnly;
        if (guardFits && !s.guarding && !k.fresh && (past || k.guardOnly))
        {
            gs.guardValue = GuardAt(s, k.time);
            gs.guarding = true;
            gs.guardFrom = float.NegativeInfinity;
            gs.guardLastUse = float.NegativeInfinity;
            gs.guardOwner = k.ownerId;
            gs.guardHasAim = k.hasAngle;
            gs.guardAim = k.angle;
        }
        if (guardFits && gs.guarding && k.time >= gs.guardFrom + Math.Max(Eps, m) && Shares(k, gs.guardOwner, gs.guardHasAim, gs.guardAim))
        {
            float cost = p.GuardCost(k.heavy);
            if (gs.guardValue - cost > Eps) // sifira inen gard kirilir (PlayerGuard.Absorb)
            {
                State n = gs;
                n.guardValue = gs.guardValue - cost;
                n.guardLastUse = k.time;
                if (Combine(Search(i + 1, n), past, ref acc)) return acc;
            }
        }
        if (handFits && !k.dashOnly && !k.guardOnly)
        {
            float half = p.handWindow * 0.5f;
            if (TryHand(i, s, k, k.time - half, past, ref acc)) return acc;
            float early = Math.Min(half, p.dashCover * 0.5f); // uzun pencere: darbeden hemen once ac, kalanini sonrakine tut
            if (early < half - Eps && TryHand(i, s, k, k.time - early, past, ref acc)) return acc;
        }
        if (!covered && !handOnly && !k.guardOnly && !k.notDodgeable) TryDash(i, s, k, past, ref acc);
        if (acc != Result.Ok && CanConcede(k, s, past, acc))
        {
            // Kilitli oyuncuya acik cezalandirma: darbe cevapsiz kalir, oteki tehditler yine savunulabilir olmali.
            State n = s;
            n.concededChain = k.chainId;
            Result r = Search(i + 1, n);
            if (!past) { if (r == Result.Ok) return Result.Ok; }
            else acc = r;
        }
        return acc;
    }

    /// <summary>
    /// Cezalandirma darbesi cevapsiz kalabilir mi: yalniz oyuncunun gorunur savunma kilidi icinde inerse ve baska bir
    /// cezalandirma zinciri zaten cevapsiz birakilmadiysa. Inmis darbe yalniz baska cevap yoksa (Dead) boyle sayilir.
    /// </summary>
    private bool CanConcede(Strike k, State s, bool past, Result acc)
    {
        if (!k.concede || k.time > start.DefenseLockedUntil + Eps) return false;
        if (s.concededChain != 0 && s.concededChain != k.chainId) return false;
        return !past || acc == Result.Dead;
    }

    /// <summary>Dal sonucunu ekler; true = dugumun sonucu kesin. Yerlesmis: tek Fail yeter. Gelecek: tek Ok yeter.</summary>
    private static bool Combine(Result branch, bool past, ref Result acc)
    {
        if (past)
        {
            if (branch == Result.Fail) { acc = Result.Fail; return true; }
            if (branch == Result.Ok) acc = Result.Ok;
            return false; // Dead: hatasiz oyuncunun secemeyecegi dal
        }
        if (branch != Result.Ok) return false;
        acc = Result.Ok;
        return true;
    }

    private Result AfterHand(int i, State s, Strike k)
    {
        // V3: normal Parry'ye dayanan zincir kesilmez (hatasiz oyuncu Perfect'e guvenmez).
        if (!p.handStopsChain || k.survivesParry) return Search(i + 1, s);
        stopped.Add(k.chainId);
        Result r = Search(i + 1, s);
        stopped.RemoveAt(stopped.Count - 1);
        return r;
    }

    private bool MovingModel { get { return p.movingWindowMultiplier > 0f && p.movingWindowMultiplier < 1f; } }

    private bool TryDash(int i, State s, Strike k, bool past, ref Result acc)
    {
        // Dokunulmazligin ortasi darbeye denk gelir (iki yana esit pay); baslangic evresi dokunulmaz degildir.
        float begin = k.time - p.dashStartup - p.dashCover * 0.5f;
        if (begin < s.dashReady + Eps + (past ? 0f : slack) || begin < s.handBegin + Eps || (k.fresh && begin < asked)) return false;
        if (Locked(begin, start.dashLockedUntil)) return false;
        if (s.guarding && begin < s.guardLastUse + Eps) return false;
        // V3: acik pencereye katilan Dash pencereyi geriye donuk hareketli olcuye kisaltirdi: model bu birlesimi secmez.
        if (MovingModel && begin < s.handWindowEnd - Eps) return false;
        // Planlanan gard henuz baslamadan Dash: Parry Gard'a gecmez, toparlanmasi tam surer (bekleme ona gore).
        if (s.guarding && begin < s.guardFrom - Eps)
        {
            s.guarding = false;
            s.guardFrom = float.PositiveInfinity;
            s.handEnd = s.handEndNoGuard;
            s.handReady = s.handEndNoGuard + p.handCooldown * s.handCooldownMult;
        }
        bool combined = begin < s.handEnd + Eps;
        State n = s;
        n.bindingBeforeDash = s.dashEnd;
        n.dashStart = begin;
        n.dashEnd = begin + p.dashActive + p.dashRecovery;
        n.dashReady = n.dashEnd + p.dashCooldown * (combined ? p.combinedCooldown : 1f);
        if (combined) n.handReady = Math.Max(s.handReady, s.handEnd + p.handCooldown * p.combinedCooldown);
        ReleaseGuard(ref n, begin);
        plan.Add(new DefenseStep { dash = true, begin = begin });
        if (Combine(Search(i + 1, n), past, ref acc)) { if (acc != Result.Ok) plan.RemoveAt(plan.Count - 1); return true; }
        plan.RemoveAt(plan.Count - 1);
        return false;
    }

    private bool TryHand(int i, State s, Strike k, float openAt, bool past, ref Result acc)
    {
        // Baglam ActionResolver ile ayni: Dash surerken Birlesik, Dash'ten hemen sonra Gecisli, yoksa Odaklanmis.
        for (int c = 0; c < 3; c++)
        {
            float startMult = c == 0 ? p.focusedStart : (c == 1 ? p.transitionStart : p.combinedStart);
            float open = openAt;
            float begin = open - p.handStartup * startMult;
            // Dash bitisi siniri: bu acilista baglam tutmuyorsa (Dash icinde Gecisli / Dash bittikten sonra Birlesik istendi)
            // baslangic sinirin yasal yanina kaydirilir; pencere darbeyi yine kapsamali (ayrik acilis secimi bosluk birakmasin).
            if (begin >= s.dashStart && s.dashEnd > s.dashStart)
            {
                float snapped = begin;
                if (c == 1 && begin < s.dashEnd + 2f * Eps) snapped = s.dashEnd + 3f * Eps;
                else if (c == 2 && begin >= s.dashEnd - 2f * Eps && s.dashEnd - 3f * Eps >= s.dashStart) snapped = s.dashEnd - 3f * Eps;
                if (snapped != begin)
                {
                    begin = snapped;
                    open = begin + p.handStartup * startMult;
                    float w = c == 2 ? p.handWindow * p.MovingWindow : p.handWindow;
                    float mg = past ? Eps : Math.Max(Eps, p.timingMargin);
                    if (open > k.time - mg || open + w < k.time + mg) continue;
                }
            }
            if (begin < s.handReady + Eps + (past ? 0f : slack) || (k.fresh && begin < asked)) continue;
            if (Locked(begin, start.handLockedUntil)) continue;
            if (s.guarding && begin < s.guardLastUse + Eps) continue; // gard emdigi darbeden once birakilmis olamaz
            bool beforeDash = begin < s.dashStart;
            // Dash bitisine cok yakin baslangic belirsizdir (birlesik mi gecisli mi): o dala girme.
            if (!beforeDash && Math.Abs(begin - s.dashEnd) <= Eps) continue;
            bool duringDash = !beforeDash && begin < s.dashEnd;
            float binding = beforeDash ? s.bindingBeforeDash : s.dashEnd;
            // Onceki Dash'in kendisi de suruyor olabilir: o dala girme (tek Dash gecmisi tutulur).
            if (beforeDash && begin < s.bindingBeforeDash + Eps) continue;
            int actual = duringDash ? 2 : (begin - binding < p.focusSettle + Eps ? 1 : 0);
            if (actual != c) continue;

            // V3 hareketli savunma: Dash icinde acilan pencere kisalir, basari beklemesi x1.5.
            float window = duringDash ? p.handWindow * p.MovingWindow : p.handWindow;
            // Planli Dash bu savunmanin hazirligina / penceresine katilamaz (TryDash ile ayni kural).
            if (MovingModel && beforeDash && s.dashStart < open + window - Eps) continue;
            float length = window;
            if (p.handExtension > 0f)
                length = Math.Max(length, Math.Min(length + p.handExtension, Math.Max(length, p.handMaxWindow * (duringDash ? p.MovingWindow : 1f))));
            float end = open + length + p.handRecovery;
            bool combined = duringDash || (beforeDash && end > s.dashStart - Eps);
            float cdMult;
            if (duringDash && p.movingSuccessCooldownMultiplier > 0f) cdMult = p.movingSuccessCooldownMultiplier;
            else cdMult = combined ? p.combinedCooldown : (c == 1 ? p.transitionCooldown : p.focusedCooldown);

            State n = s;
            ReleaseGuard(ref n, begin);
            n.handBegin = begin;
            n.handOpen = open;
            n.handWindowEnd = open + window; // uzama savunma sayilmaz, yalniz bitisi geciktirir (guvenli taraf)
            n.handOwner = k.ownerId;
            n.handHasAim = k.hasAngle;
            n.handAim = k.angle;
            // V3 Gard: basarili pencere kapaninca tus tutulur (Parry -> Gard zinciri toparlanma beklemez). Birlesik
            // (Dash suren) savunmada ya da gard kilidi / dusuk kapasitede yok.
            float guardFrom = open + length;
            bool guard = p.guardCapacity > 0f && !combined && !Locked(guardFrom, start.guardLockedUntil)
                && GuardAt(n, guardFrom) >= p.guardMinStart - Eps;
            if (guard)
            {
                n.guardValue = GuardAt(n, guardFrom);
                n.guarding = true;
                n.guardFrom = guardFrom;
                n.guardLastUse = float.NegativeInfinity;
                n.guardOwner = k.ownerId;
                n.guardHasAim = k.hasAngle;
                n.guardAim = k.angle;
                n.handEnd = guardFrom; // Parry Gard'a gecerken biter; bekleme pencere kapaninca baslar
            }
            else n.handEnd = end;
            n.handReady = n.handEnd + p.handCooldown * cdMult;
            n.handEndNoGuard = end;
            n.handCooldownMult = cdMult;
            if (combined) n.dashReady = Math.Max(s.dashReady, s.dashEnd + p.dashCooldown * p.combinedCooldown);
            plan.Add(new DefenseStep
            {
                dash = false, begin = begin, open = open, hasAim = k.hasAngle, aim = k.angle, owner = k.ownerId,
                guard = guard, guardFrom = guard ? guardFrom : float.PositiveInfinity
            });
            if (Combine(AfterHand(i, n, k), past, ref acc)) { if (acc != Result.Ok) plan.RemoveAt(plan.Count - 1); return true; }
            plan.RemoveAt(plan.Count - 1);
        }
        return false;
    }
}

/// <summary>Bir hamle dizisinin cizelgeye yazilan adimi.</summary>
public struct StrikeStep
{
    public AttackDefinition move;
    /// <summary>Adil tabani uygulanmis gercek uyari suresi.</summary>
    public float windup;
    /// <summary>Adimdan onceki sabit bekleme (boss gecikmeli vurusu).</summary>
    public float pause;
    /// <summary>V3: mermi adiminin tahmini ucus suresi (sn; atis anindan varisa). 0 = bilinmiyor (mermi cizelgeye girmez).</summary>
    public float travel;
    /// <summary>V3: mermi konum degistirerek kacinilacak kadar uzun ucar (StrikeFairnessRules.projectileSidestepSeconds).</summary>
    public bool sidestep;
}

/// <summary>
/// Odadaki dusman darbelerinin ortak cizelgesi (CombatDirector tutar). Yeni bir saldiri ancak gecmis ve planli
/// darbelerle birlikte savunulabiliyorsa baslar (inmis darbelerde oyuncunun secmis olabilecegi her cevap icin). Adim dizisi bas hamlede birlikte yazilir: zincirin ritmi bozulmaz, oteki
/// dusmanlar onun cevresine yerlesir. Tek basina savunulamayan dizinin yalniz savunulabilen basi yazilir; kalan adimlar
/// siralari gelince ayni soruya girer. V3: tahmini ucus suresi verilen mermiler de girer (varis aninda darbe).
/// </summary>
public sealed class StrikeSchedule
{
    private struct Wait { public float since, lastSeen; }

    private readonly List<Strike> strikes = new List<Strike>(16);
    private readonly List<Strike> incoming = new List<Strike>(8);
    private readonly List<Strike> scratch = new List<Strike>(24);
    private readonly List<int> stale = new List<int>(4);
    private readonly Dictionary<int, Wait> waiting = new Dictionary<int, Wait>();
    private readonly DefenseSolver solver = new DefenseSolver();
    private int nextChain = 1;

    /// <summary>Tehdit butcesiyle ayni aclik ve bayatlama sureleri.</summary>
    public float StarvationSeconds = 2.5f;
    public float WaiterStaleSeconds = 1f;

    /// <summary>
    /// V3: oyuncunun simdiki gorunur zorunlu kilitleri (CombatDirector her soruda yazar). Kilitli oyuncuya cevapsiz ikinci
    /// tehdit verilmez; acik cezalandirma hamlesi kilit icinde cevapsiz kalabilir.
    /// </summary>
    public DefenseStart PlayerLocks = DefenseStart.None;

    public int Count { get { return strikes.Count; } }
    public IList<Strike> Strikes { get { return strikes; } }

    private static int ByTime(Strike a, Strike b)
    {
        int c = a.time.CompareTo(b.time);
        return c != 0 ? c : a.ownerId.CompareTo(b.ownerId);
    }

    /// <summary>Diziyi darbelere cevirir. Sahte hamle darbe uretmez (iptal aninda biter); ucus suresi bilinmeyen mermi ve durus yalniz zaman alir.</summary>
    public static void Project(IList<StrikeStep> steps, float now, int ownerId, int chainId, List<Strike> into)
    {
        Project(steps, now, ownerId, chainId, into, float.NaN);
    }

    /// <summary>angleDeg: saldiranin oyuncuya gore yonu (derece; NaN = bilinmiyor).</summary>
    public static void Project(IList<StrikeStep> steps, float now, int ownerId, int chainId, List<Strike> into, float angleDeg)
    {
        into.Clear();
        bool hasAngle = !float.IsNaN(angleDeg) && !float.IsInfinity(angleDeg);
        float t = now;
        for (int i = 0; i < steps.Count; i++)
        {
            AttackDefinition m = steps[i].move;
            if (m == null) continue;
            t += Math.Max(0f, steps[i].pause);
            float feint = EnemyStateMachine.FeintTimeFor(m, steps[i].windup, t);
            if (feint >= 0f) { t = feint; continue; }
            // V3 P6: atilma oncusu varsa bicak govde vardiktan sonra iner (darbe ani hazirlik + atilma).
            t += Math.Max(0f, steps[i].windup) + m.LeadSeconds;
            if (m.IsAttack)
            {
                bool ranged = EnemyMoveLibrary.IsRangedMotion(m.motionIndex);
                if (!ranged || steps[i].travel > 0f)
                {
                    float travel = ranged ? steps[i].travel : 0f;
                    into.Add(new Strike
                    {
                        time = t + travel, ownerId = ownerId, chainId = chainId, parryable = m.parryable, fresh = true,
                        hasAngle = hasAngle, angle = hasAngle ? angleDeg : 0f,
                        survivesParry = m.chainSurvivesParry,
                        notGuardable = !m.Guardable(ranged), notBloodAcceptable = !m.BloodAcceptable(ranged), notDodgeable = !m.dodgeable,
                        heavy = m.IsHeavy, concede = m.Has(AttackTag.Punish),
                        projectile = ranged, sidestep = ranged && steps[i].sidestep, release = t,
                    });
                }
            }
            t += m.active + m.recovery;
        }
    }

    /// <summary>
    /// Kare kaymasi payi: zincir adimi planindan bir iki kare gec baslayabilir. Yalniz cizelgenin sorusunda, henuz
    /// cevaplanmamis darbelerde istenir (yerlesmis darbelerde oyuncunun gercekten yapabildigi her cevap sayilir).
    /// Oyuncunun ya da dusmanin hicbir suresi degismez.
    /// </summary>
    public const float TimingSlack = 0.05f;

    private void BuildIncoming(int ownerId, IList<StrikeStep> steps, float now, DefenseProfile p, float angleDeg)
    {
        Project(steps, now, ownerId, nextChain, incoming, angleDeg);
        while (incoming.Count > 1 && solver.Evaluate(incoming, p, now, TimingSlack, PlayerLocks) != DefenseSolver.Result.Ok)
            incoming.RemoveAt(incoming.Count - 1);
    }

    /// <summary>
    /// Bu dizi simdi baslayabilir mi? Hayirsa dusman bekleyenlere yazilir; StarvationSeconds'tan uzun bekleyen varken ondan
    /// sonra gelenler baslayamaz (cizelge bosalir, bekleyen kesin baslar). midChain: yarim kalmis dizinin adimi; hemen
    /// oncelikli bekleyen sayilir (yeni saldirilar araya girip diziyi uzatamaz).
    /// </summary>
    public bool CanAdmit(int ownerId, IList<StrikeStep> steps, float now, DefenseProfile p, bool midChain = false)
    {
        return CanAdmit(ownerId, steps, now, p, midChain, float.NaN);
    }

    /// <summary>angleDeg: saldiranin oyuncuya gore yonu (yonlu savunma; NaN = bilinmiyor).</summary>
    public bool CanAdmit(int ownerId, IList<StrikeStep> steps, float now, DefenseProfile p, bool midChain, float angleDeg)
    {
        Prune(now, p);
        BuildIncoming(ownerId, steps, now, p, angleDeg);
        if (incoming.Count == 0) { waiting.Remove(ownerId); return true; }
        if (!OlderIsStarving(ownerId, now, midChain) && Fits(ownerId, now, p)) return true;
        Wait w;
        if (!waiting.TryGetValue(ownerId, out w)) w.since = midChain ? now - StarvationSeconds : now;
        w.lastSeen = now;
        waiting[ownerId] = w;
        return false;
    }

    private bool OlderIsStarving(int ownerId, float now, bool midChain)
    {
        stale.Clear();
        foreach (var kv in waiting) if (now - kv.Value.lastSeen > WaiterStaleSeconds) stale.Add(kv.Key);
        for (int i = 0; i < stale.Count; i++) waiting.Remove(stale[i]);
        Wait me;
        float mine = waiting.TryGetValue(ownerId, out me) ? me.since : (midChain ? now - StarvationSeconds : now);
        foreach (var kv in waiting)
        {
            if (kv.Key == ownerId || now - kv.Value.since < StarvationSeconds) continue;
            if (kv.Value.since < mine || (kv.Value.since == mine && kv.Key < ownerId)) return true;
        }
        return false;
    }

    private bool Fits(int ownerId, float now, DefenseProfile p)
    {
        scratch.Clear();
        for (int i = 0; i < strikes.Count; i++)
            if (strikes[i].ownerId != ownerId || strikes[i].time <= now || Fired(strikes[i], now)) scratch.Add(strikes[i]);
        // Gecmis tek basina cozumsuzse (zorunlu darbe, kucuk zaman kaymasi) en eskileri dus: herkesi kilitlemesin.
        while (scratch.Count > 0 && scratch[0].time <= now && solver.Evaluate(scratch, p, now, 0f, PlayerLocks) == DefenseSolver.Result.Dead)
            scratch.RemoveAt(0);
        scratch.AddRange(incoming);
        scratch.Sort(ByTime);
        return solver.Evaluate(scratch, p, now, TimingSlack, PlayerLocks) == DefenseSolver.Result.Ok;
    }

    /// <summary>Ateslenmis mermi: atici kesilse ya da yeni dizi yazsa da varis darbesi cizelgede kalir.</summary>
    private static bool Fired(Strike k, float now) { return k.projectile && k.release <= now; }

    /// <summary>Baslayan dizinin darbelerini yazar (ayni dusmanin eski planli darbeleri duser).</summary>
    public void Admit(int ownerId, IList<StrikeStep> steps, float now, DefenseProfile p)
    {
        Admit(ownerId, steps, now, p, float.NaN);
    }

    public void Admit(int ownerId, IList<StrikeStep> steps, float now, DefenseProfile p, float angleDeg)
    {
        RemoveFuture(ownerId, now);
        BuildIncoming(ownerId, steps, now, p, angleDeg);
        nextChain++;
        for (int i = 0; i < incoming.Count; i++)
        {
            Strike k = incoming[i];
            k.fresh = false;
            strikes.Add(k);
        }
        strikes.Sort(ByTime);
        waiting.Remove(ownerId);
    }

    /// <summary>Bu dusmanin daha inmemis (ateslenmemis) planli darbesi var mi (zincir devami yeniden sorulmaz).</summary>
    public bool HasProjection(int ownerId, float now)
    {
        for (int i = 0; i < strikes.Count; i++)
            if (strikes[i].ownerId == ownerId && strikes[i].time > now && !Fired(strikes[i], now)) return true;
        return false;
    }

    /// <summary>
    /// Planli zincir adimi su an baslarsa (darbesi impact aninda) kaymis plan hala savunulabilir mi? Adim plandan kare
    /// kaymasi, butce reddi, sersemleme ya da karar gecikmesiyle gec baslayabilir; Confirm kalan darbeleri sorgusuz kaydirir
    /// ve tek karelik kayma bile oteki dusmanlarin arasina sikisan plani bozabilir. false: adim yeniden sorulmalidir
    /// (CanAdmit; reddedilirse bekler). Kayma yoksa ya da planli darbe yoksa soru yok (true / HasProjection ayri).
    /// </summary>
    public bool CanConfirm(int ownerId, float impact, float now, DefenseProfile p)
    {
        float shift = 0f;
        bool found = false;
        for (int i = 0; i < strikes.Count && !found; i++)
        {
            Strike k = strikes[i];
            if (k.ownerId != ownerId || k.time <= now || Fired(k, now)) continue;
            found = true;
            shift = impact - (k.projectile ? k.release : k.time);
        }
        if (!found || Math.Abs(shift) <= 1e-4f) return true;
        Prune(now, p);
        scratch.Clear();
        incoming.Clear();
        for (int i = 0; i < strikes.Count; i++)
        {
            Strike k = strikes[i];
            if (k.ownerId != ownerId || k.time <= now || Fired(k, now)) { scratch.Add(k); continue; }
            k.time += shift;
            if (k.projectile) k.release += shift;
            k.fresh = true; // cevabi henuz verilmedi, sorudan once baslayamaz
            incoming.Add(k);
        }
        // Fits ile ayni: gecmis tek basina cozumsuzse en eskileri dus (zorunlu darbe, kucuk zaman kaymasi).
        while (scratch.Count > 0 && scratch[0].time <= now && solver.Evaluate(scratch, p, now, 0f, PlayerLocks) == DefenseSolver.Result.Dead)
            scratch.RemoveAt(0);
        scratch.AddRange(incoming);
        scratch.Sort(ByTime);
        bool ok = solver.Evaluate(scratch, p, now, TimingSlack, PlayerLocks) == DefenseSolver.Result.Ok;
        incoming.Clear();
        return ok;
    }

    /// <summary>Bu dusmanin inmemis (ateslenmemis) planli darbe sayisi (suren zincirin kalan karmasikligi).</summary>
    public int ProjectedCount(int ownerId, float now)
    {
        int n = 0;
        for (int i = 0; i < strikes.Count; i++)
            if (strikes[i].ownerId == ownerId && strikes[i].time > now && !Fired(strikes[i], now)) n++;
        return n;
    }

    /// <summary>Zincir adimi gercekten basladi: planli darbeleri gercek darbe anina kaydirir (ucan mermiler degismez).</summary>
    public void Confirm(int ownerId, float impact, float now)
    {
        float shift = 0f;
        bool found = false;
        for (int i = 0; i < strikes.Count; i++)
        {
            Strike k = strikes[i];
            if (k.ownerId != ownerId || k.time <= now || Fired(k, now)) continue;
            if (!found) { found = true; shift = impact - (k.projectile ? k.release : k.time); }
            k.time += shift;
            if (k.projectile) k.release += shift;
            strikes[i] = k;
        }
        if (found) strikes.Sort(ByTime);
    }

    /// <summary>
    /// Hamle kesildi: inmemis darbeler duser (ateslenmis mermi kalir). Zincirin devami dustuyse inmis son darbesi Parry ile
    /// karsilandi sayilir.
    /// </summary>
    public void Cancel(int ownerId, float now)
    {
        Cancel(ownerId, now, true);
    }

    /// <summary>
    /// cutByDefense false: zinciri oyuncunun savunmasi kesmedi (boss dali kendi bitirdi ya da dal adimi yeniden sorulacak).
    /// Inmis son darbenin cevabi bilinmez (oyuncu Dash'lemis olabilir): el savunmasi varsayilmaz, butun cevaplar sinanir.
    /// </summary>
    public void Cancel(int ownerId, float now, bool cutByDefense)
    {
        int chain = RemoveFuture(ownerId, now);
        waiting.Remove(ownerId);
        if (chain == 0 || !cutByDefense) return;
        for (int i = strikes.Count - 1; i >= 0; i--)
        {
            if (strikes[i].chainId != chain || strikes[i].projectile) continue;
            Strike k = strikes[i];
            k.handOnly = true;
            strikes[i] = k;
            return;
        }
    }

    private int RemoveFuture(int ownerId, float now)
    {
        int chain = 0;
        for (int i = strikes.Count - 1; i >= 0; i--)
        {
            if (strikes[i].ownerId != ownerId || strikes[i].time <= now || Fired(strikes[i], now)) continue;
            chain = strikes[i].chainId;
            strikes.RemoveAt(i);
        }
        return chain;
    }

    private void Prune(float now, DefenseProfile p)
    {
        float oldest = now - p.Horizon;
        for (int i = strikes.Count - 1; i >= 0; i--) if (strikes[i].time < oldest) strikes.RemoveAt(i);
    }

    public void Clear()
    {
        strikes.Clear();
        waiting.Clear();
        PlayerLocks = DefenseStart.None;
    }
}
