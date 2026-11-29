using System;
using System.Collections.Generic;

// Savunulabilirlik kurali (belge 10.3: "ekrani ayni anda kacinilmaz saldiriyla kaplama yok"). Saf C#.
// Soru: yakin dovus darbelerinin zaman cizelgesinde, hicbir hata yapmayan ve hicbir perk'i olmayan bir oyuncunun her darbeye
// yasal bir cevabi (Dash ya da Parry / Kanli Kabul) var mi? Oyuncunun GERCEK bekleme surelerine bakilmaz: bosa giden Parry
// cezasiz kalmaz, perk'le kisalan bekleme dusmani hizlandirmaz. Hicbir sure degismez; yalniz yeni bir saldirinin BASLAMASI
// cizelge uygun olana kadar ertelenir.

/// <summary>
/// Savunma modelinin sureleri. Hepsi oyuncunun gercek taban degerlerinden gelir (ActionRules + PlayerController +
/// ParrySystem / form); burada yeni denge sayisi yoktur.
/// </summary>
public struct DefenseProfile
{
    public float dashCover, dashActive, dashRecovery, dashCooldown;
    public float handStartup, handWindow, handExtension, handMaxWindow, handRecovery, handCooldown;
    /// <summary>El savunmasi parry'lenemez darbeye de cevap mi (Kanli Kabul evet, Parry hayir).</summary>
    public bool handAnswersUnparryable;
    /// <summary>Basarili el savunmasi saldiranin zincirini keser mi (Parry tepkisi evet, Kanli Kabul hayir).</summary>
    public bool handStopsChain;
    public float focusSettle;
    public float focusedStart, focusedCooldown, transitionStart, transitionCooldown, combinedStart, combinedCooldown;

    private static DefenseProfile Common(ActionRules r, float dashActive, float dashCooldown)
    {
        r = r ?? new ActionRules();
        return new DefenseProfile
        {
            dashCover = r.dashInvulnerabilitySeconds, dashActive = dashActive, dashRecovery = r.dashRecovery, dashCooldown = dashCooldown,
            focusSettle = r.focusSettleSeconds,
            focusedStart = r.focusedStartMultiplier, focusedCooldown = r.focusedCooldownMultiplier,
            transitionStart = r.transitionStartMultiplier, transitionCooldown = r.transitionCooldownMultiplier,
            combinedStart = r.combinedStartMultiplier, combinedCooldown = r.combinedCooldownMultiplier,
        };
    }

    public static DefenseProfile Parry(ActionRules r, float dashActive, float dashCooldown, float window, float extension, float maxWindow)
    {
        r = r ?? new ActionRules();
        DefenseProfile p = Common(r, dashActive, dashCooldown);
        p.handStartup = r.parryStartup; p.handWindow = window; p.handExtension = extension; p.handMaxWindow = maxWindow;
        p.handRecovery = r.parryRecovery; p.handCooldown = r.parryCooldown;
        p.handStopsChain = true;
        return p;
    }

    public static DefenseProfile BloodAccept(ActionRules r, float dashActive, float dashCooldown, float window, float cooldownRatio)
    {
        r = r ?? new ActionRules();
        DefenseProfile p = Common(r, dashActive, dashCooldown);
        p.handStartup = r.bloodAcceptStartup; p.handWindow = window; p.handMaxWindow = window;
        p.handRecovery = r.bloodAcceptRecovery; p.handCooldown = r.bloodAcceptCooldown * cooldownRatio;
        p.handAnswersUnparryable = true;
        return p;
    }

    /// <summary>Darbeden en cok bu kadar once savunma tusuna basilmis olabilir (o darbenin cevabi artik degismez).</summary>
    public float AnswerLead
    {
        get { return Math.Max(dashCover * 0.5f, handStartup * Math.Max(1f, transitionStart) + handWindow * 0.5f); }
    }

    /// <summary>Bir darbenin sonraki darbeleri etkileyebilecegi en uzun sure (gecmis bu kadar tutulur).</summary>
    public float Horizon
    {
        get
        {
            float worst = Math.Max(1f, Math.Max(combinedCooldown, Math.Max(transitionCooldown, focusedCooldown)));
            float dash = dashActive + dashRecovery + dashCooldown * worst;
            float hand = handStartup * Math.Max(1f, transitionStart) + Math.Max(handWindow + handExtension, handMaxWindow)
                + handRecovery + handCooldown * worst;
            return Math.Max(dash, hand) + focusSettle;
        }
    }
}

/// <summary>Cizelgedeki tek yakin dovus darbesi.</summary>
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
    /// <summary>Simdi baslamak isteyen saldirinin darbesi: cevabi henuz verilmedi ve sorudan once baslayamaz.</summary>
    public bool fresh;
}

/// <summary>Cozucunun buldugu savunma eylemi (deneme: gercek ActionResolver'da tekrar oynatilir).</summary>
public struct DefenseStep
{
    public bool dash;
    public float begin;
    /// <summary>El savunmasinda pencerenin acildigi an.</summary>
    public float open;
}

/// <summary>
/// Verilen darbelere yasal Dash / el savunmasi arar (sinirli derinlik oncelikli arama).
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
        public int handOwner;
    }

    private IList<Strike> strikes;
    private DefenseProfile p;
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
        strikes = sorted;
        p = profile;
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
        });
    }

    private Result Search(int i, State s)
    {
        if (++nodes > MaxNodes) return Result.Fail;
        if (i >= strikes.Count) return Result.Ok;
        Strike k = strikes[i];
        bool handFits = k.parryable || p.handAnswersUnparryable;
        bool handOnly = k.handOnly && k.parryable && p.handStopsChain;

        if (stopped.Contains(k.chainId)) return Search(i + 1, s);
        // Oyunda once el savunmasi sorulur, sonra Dash. Tek pencere yalniz ayni saldirani sayar: farkli dusmanlar farkli
        // yonden gelebilir (Parry yonludur).
        if (handFits && k.ownerId == s.handOwner && k.time >= s.handOpen && k.time <= s.handWindowEnd)
            return k.dashOnly ? (k.time <= settled && !k.fresh ? Result.Dead : Result.Fail) : AfterHand(i, s, k);
        if (!handOnly && k.time >= s.dashStart && k.time <= s.dashStart + p.dashCover) return Search(i + 1, s);

        bool past = !k.fresh && k.time <= settled;
        Result acc = past ? Result.Dead : Result.Fail;
        if (handFits && !k.dashOnly)
        {
            float half = p.handWindow * 0.5f;
            if (TryHand(i, s, k, k.time - half, past, ref acc)) return acc;
            float early = Math.Min(half, p.dashCover * 0.5f); // uzun pencere: darbeden hemen once ac, kalanini sonrakine tut
            if (early < half - Eps && TryHand(i, s, k, k.time - early, past, ref acc)) return acc;
        }
        if (!handOnly) TryDash(i, s, k, past, ref acc);
        return acc;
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
        if (!p.handStopsChain) return Search(i + 1, s);
        stopped.Add(k.chainId);
        Result r = Search(i + 1, s);
        stopped.RemoveAt(stopped.Count - 1);
        return r;
    }

    private bool TryDash(int i, State s, Strike k, bool past, ref Result acc)
    {
        // Dokunulmazligin ortasi darbeye denk gelir (iki yana esit pay).
        float start = k.time - p.dashCover * 0.5f;
        if (start < s.dashReady + Eps + (past ? 0f : slack) || start < s.handBegin + Eps || (k.fresh && start < asked)) return false;
        bool combined = start < s.handEnd + Eps;
        State n = s;
        n.bindingBeforeDash = s.dashEnd;
        n.dashStart = start;
        n.dashEnd = start + p.dashActive + p.dashRecovery;
        n.dashReady = n.dashEnd + p.dashCooldown * (combined ? p.combinedCooldown : 1f);
        if (combined) n.handReady = Math.Max(s.handReady, s.handEnd + p.handCooldown * p.combinedCooldown);
        plan.Add(new DefenseStep { dash = true, begin = start });
        if (Combine(Search(i + 1, n), past, ref acc)) { if (acc != Result.Ok) plan.RemoveAt(plan.Count - 1); return true; }
        plan.RemoveAt(plan.Count - 1);
        return false;
    }

    private bool TryHand(int i, State s, Strike k, float open, bool past, ref Result acc)
    {
        // Baglam ActionResolver ile ayni: Dash surerken Birlesik, Dash'ten hemen sonra Gecisli, yoksa Odaklanmis.
        for (int c = 0; c < 3; c++)
        {
            float startMult = c == 0 ? p.focusedStart : (c == 1 ? p.transitionStart : p.combinedStart);
            float begin = open - p.handStartup * startMult;
            if (begin < s.handReady + Eps + (past ? 0f : slack) || (k.fresh && begin < asked)) continue;
            bool beforeDash = begin < s.dashStart;
            bool duringDash = !beforeDash && begin < s.dashEnd + Eps;
            float binding = beforeDash ? s.bindingBeforeDash : s.dashEnd;
            // Onceki Dash'in kendisi de suruyor olabilir: o dala girme (tek Dash gecmisi tutulur).
            if (beforeDash && begin < s.bindingBeforeDash + Eps) continue;
            int actual = duringDash ? 2 : (begin - binding < p.focusSettle + Eps ? 1 : 0);
            if (actual != c) continue;

            float length = p.handWindow;
            if (p.handExtension > 0f)
                length = Math.Max(length, Math.Min(length + p.handExtension, Math.Max(length, p.handMaxWindow)));
            float end = open + length + p.handRecovery;
            bool combined = duringDash || (beforeDash && end > s.dashStart - Eps);
            float cdMult = combined ? p.combinedCooldown : (c == 1 ? p.transitionCooldown : p.focusedCooldown);
            State n = s;
            n.handBegin = begin;
            n.handOpen = open;
            n.handWindowEnd = open + p.handWindow; // uzama savunma sayilmaz, yalniz bitisi geciktirir (guvenli taraf)
            n.handEnd = end;
            n.handReady = end + p.handCooldown * cdMult;
            n.handOwner = k.ownerId;
            if (combined) n.dashReady = Math.Max(s.dashReady, s.dashEnd + p.dashCooldown * p.combinedCooldown);
            plan.Add(new DefenseStep { dash = false, begin = begin, open = open });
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
}

/// <summary>
/// Odadaki yakin dovus darbelerinin ortak cizelgesi (CombatDirector tutar). Yeni bir saldiri ancak gecmis ve planli
/// darbelerle birlikte savunulabiliyorsa baslar (inmis darbelerde oyuncunun secmis olabilecegi her cevap icin). Adim dizisi bas hamlede birlikte yazilir: zincirin ritmi bozulmaz, oteki
/// dusmanlar onun cevresine yerlesir. Tek basina savunulamayan dizinin yalniz savunulabilen basi yazilir; kalan adimlar
/// siralari gelince ayni soruya girer. Mermiler girmez (ucus suresi belirsiz; uzak saldirganlar sira beklemez).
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

    public int Count { get { return strikes.Count; } }
    public IList<Strike> Strikes { get { return strikes; } }

    private static int ByTime(Strike a, Strike b)
    {
        int c = a.time.CompareTo(b.time);
        return c != 0 ? c : a.ownerId.CompareTo(b.ownerId);
    }

    /// <summary>Diziyi darbelere cevirir. Sahte hamle darbe uretmez (iptal aninda biter); mermi ve durus yalniz zaman alir.</summary>
    public static void Project(IList<StrikeStep> steps, float now, int ownerId, int chainId, List<Strike> into)
    {
        into.Clear();
        float t = now;
        for (int i = 0; i < steps.Count; i++)
        {
            AttackDefinition m = steps[i].move;
            if (m == null) continue;
            t += Math.Max(0f, steps[i].pause);
            float feint = EnemyStateMachine.FeintTimeFor(m, steps[i].windup, t);
            if (feint >= 0f) { t = feint; continue; }
            t += Math.Max(0f, steps[i].windup);
            if (m.IsAttack && !EnemyMoveLibrary.IsRangedMotion(m.motionIndex))
                into.Add(new Strike { time = t, ownerId = ownerId, chainId = chainId, parryable = m.parryable, fresh = true });
            t += m.active + m.recovery;
        }
    }

    /// <summary>
    /// Kare kaymasi payi: zincir adimi planindan bir iki kare gec baslayabilir. Yalniz cizelgenin sorusunda, henuz
    /// cevaplanmamis darbelerde istenir (yerlesmis darbelerde oyuncunun gercekten yapabildigi her cevap sayilir).
    /// Oyuncunun ya da dusmanin hicbir suresi degismez.
    /// </summary>
    public const float TimingSlack = 0.05f;

    private void BuildIncoming(int ownerId, IList<StrikeStep> steps, float now, DefenseProfile p)
    {
        Project(steps, now, ownerId, nextChain, incoming);
        while (incoming.Count > 1 && solver.Evaluate(incoming, p, now, TimingSlack) != DefenseSolver.Result.Ok) incoming.RemoveAt(incoming.Count - 1);
    }

    /// <summary>
    /// Bu dizi simdi baslayabilir mi? Hayirsa dusman bekleyenlere yazilir; StarvationSeconds'tan uzun bekleyen varken ondan
    /// sonra gelenler baslayamaz (cizelge bosalir, bekleyen kesin baslar). midChain: yarim kalmis dizinin adimi; hemen
    /// oncelikli bekleyen sayilir (yeni saldirilar araya girip diziyi uzatamaz).
    /// </summary>
    public bool CanAdmit(int ownerId, IList<StrikeStep> steps, float now, DefenseProfile p, bool midChain = false)
    {
        Prune(now, p);
        BuildIncoming(ownerId, steps, now, p);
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
            if (strikes[i].ownerId != ownerId || strikes[i].time <= now) scratch.Add(strikes[i]);
        // Gecmis tek basina cozumsuzse (zorunlu darbe, kucuk zaman kaymasi) en eskileri dus: herkesi kilitlemesin.
        while (scratch.Count > 0 && scratch[0].time <= now && solver.Evaluate(scratch, p, now) == DefenseSolver.Result.Dead)
            scratch.RemoveAt(0);
        scratch.AddRange(incoming);
        scratch.Sort(ByTime);
        return solver.Evaluate(scratch, p, now, TimingSlack) == DefenseSolver.Result.Ok;
    }

    /// <summary>Baslayan dizinin darbelerini yazar (ayni dusmanin eski planli darbeleri duser).</summary>
    public void Admit(int ownerId, IList<StrikeStep> steps, float now, DefenseProfile p)
    {
        RemoveFuture(ownerId, now);
        BuildIncoming(ownerId, steps, now, p);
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

    /// <summary>Bu dusmanin daha inmemis planli darbesi var mi (zincir devami yeniden sorulmaz).</summary>
    public bool HasProjection(int ownerId, float now)
    {
        for (int i = 0; i < strikes.Count; i++) if (strikes[i].ownerId == ownerId && strikes[i].time > now) return true;
        return false;
    }

    /// <summary>Zincir adimi gercekten basladi: planli darbeleri gercek darbe anina kaydirir.</summary>
    public void Confirm(int ownerId, float impact, float now)
    {
        float shift = 0f;
        bool found = false;
        for (int i = 0; i < strikes.Count; i++)
        {
            Strike k = strikes[i];
            if (k.ownerId != ownerId || k.time <= now) continue;
            if (!found) { found = true; shift = impact - k.time; }
            k.time += shift;
            strikes[i] = k;
        }
        if (found) strikes.Sort(ByTime);
    }

    /// <summary>
    /// Hamle kesildi: inmemis darbeler duser. Zincirin devami dustuyse inmis son darbesi Parry ile karsilandi sayilir.
    /// </summary>
    public void Cancel(int ownerId, float now)
    {
        int chain = RemoveFuture(ownerId, now);
        waiting.Remove(ownerId);
        if (chain == 0) return;
        for (int i = strikes.Count - 1; i >= 0; i--)
        {
            if (strikes[i].chainId != chain) continue;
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
            if (strikes[i].ownerId != ownerId || strikes[i].time <= now) continue;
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
    }
}
