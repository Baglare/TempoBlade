using System;
using System.Collections.Generic;

public enum ActionVerdict
{
    Rejected = 0,
    /// <summary>Su an yasal degil; tampon suresi icinde ilk yasal pencerede uygulanacak.</summary>
    Buffered = 1,
    Accepted = 2,
}

public struct ActionDecision
{
    public ActionVerdict verdict;
    public ActionKind kind;
    public ActionContext context;
    /// <summary>Birlesik eylemde suren diger eylem; yoksa None.</summary>
    public ActionKind combinedWith;
    /// <summary>Gecisle kesilen eylem; yoksa None.</summary>
    public ActionKind cancels;
    public float startMultiplier;
    public float cooldownMultiplier;

    public bool Accepted { get { return verdict == ActionVerdict.Accepted; } }
}

public struct ActionEvent
{
    public ActionKind kind;
    /// <summary>Girilen evre; eylem bittiyse None ve finished true.</summary>
    public ActionPhase entered;
    public bool finished;
    /// <summary>Bitis dogal mi, yoksa gecis/sendelemeyle mi kesildi.</summary>
    public bool cancelled;
    /// <summary>Kesilme sendeleme/olum kaynakli (Interrupt): yasal gecis degil. Yurutucu acik savurusu da kapatmali.</summary>
    public bool interrupted;
    public int serial;
    public ActionContext context;
    public ActionKind combinedWith;
}

/// <summary>
/// Oyuncunun tek eylem kapisi (belge 12.1 "Action Resolver" + "Animation Rules").
/// Iki serit vardir: El (saldiri, Parry, Kanli Kabul, yetenek, etkilesim) ve Hareket (Dash). Birlesik eylem,
/// iki seridin uyumlu bir ciftle ayni anda dolu olmasidir; uclu birlesim bu yapida kendiliginden imkansizdir.
/// Yurutuculer (PlayerCombat, PlayerController, ParrySystem...) girdi okumaz; Request sorar, kabul edilirse Begin der,
/// Tick'ten gelen evre olaylarini uygular. Sinif saf C#: zaman disaridan verilir.
/// </summary>
public sealed class ActionResolver
{
    private readonly ActionRules rules;
    public readonly ActionTimeline Hand = new ActionTimeline();
    public readonly ActionTimeline Move = new ActionTimeline();
    public readonly CooldownLedger Cooldowns;

    private float handBaseCooldown, moveBaseCooldown;
    private float handCooldownMult = 1f, moveCooldownMult = 1f;
    private ActionKind handCombined, moveCombined;

    private ActionKind bufferedKind;
    private float bufferedUntil;

    private float lastBindingEnd = float.NegativeInfinity;
    private readonly List<ActionEvent> events = new List<ActionEvent>(8);

    /// <summary>Olum, infaz, panel acik gibi dis kilitler: false donerse eylem reddedilir.</summary>
    public Func<ActionKind, bool> ExternalGate;

    public ActionResolver(ActionRules rules)
    {
        this.rules = rules ?? new ActionRules();
        Cooldowns = new CooldownLedger(this.rules);
    }

    public ActionRules Rules { get { return rules; } }
    public ActionKind BufferedKind { get { return bufferedKind; } }

    private static bool IsMoveLane(ActionKind k) { return k == ActionKind.Dash; }
    private ActionTimeline LaneOf(ActionKind k) { return IsMoveLane(k) ? Move : Hand; }
    private ActionTimeline OtherLane(ActionKind k) { return IsMoveLane(k) ? Hand : Move; }

    /// <summary>Belge 7.4 birlesim tablosu: (istenen, suren) cifti birlikte calisabilir mi?</summary>
    public static bool CanCombine(ActionKind requested, ActionKind running)
    {
        if (running == ActionKind.Dash)
            return requested == ActionKind.Parry || requested == ActionKind.BloodAccept
                || requested == ActionKind.Attack || requested == ActionKind.Interact;
        if (requested == ActionKind.Dash)
            return running == ActionKind.Parry || running == ActionKind.BloodAccept;
        return false;
    }

    public bool IsBusy(float now)
    {
        return Hand.PhaseAt(now) != ActionPhase.None || Move.PhaseAt(now) != ActionPhase.None;
    }

    /// <summary>Savunma odagi: baglayici eylem yok ve son baglayici eylemin uzerinden yeterli sure gecti.</summary>
    public bool IsFocused(float now)
    {
        return !IsBusy(now) && now - lastBindingEnd >= rules.focusSettleSeconds;
    }

    public ActionPhase PhaseOf(ActionKind kind, float now)
    {
        ActionTimeline lane = LaneOf(kind);
        return lane.Kind == kind ? lane.PhaseAt(now) : ActionPhase.None;
    }

    /// <summary>Yan etkisiz karar: su an bu eylem baslatilabilir mi, hangi baglamda?</summary>
    public ActionDecision Evaluate(ActionKind kind, float now)
    {
        ActionDecision d = new ActionDecision
        {
            kind = kind, verdict = ActionVerdict.Rejected, context = ActionContext.Neutral,
            startMultiplier = 1f, cooldownMultiplier = 1f
        };
        if (kind == ActionKind.None) return d;
        if (ExternalGate != null && !ExternalGate(kind)) return d;

        d.verdict = ActionVerdict.Buffered;
        if (!Cooldowns.IsReady(CooldownLedger.KeyOf(kind), now)) return d;

        ActionTimeline own = LaneOf(kind);
        ActionTimeline other = OtherLane(kind);
        bool ownBusy = own.PhaseAt(now) != ActionPhase.None;
        bool otherBusy = other.PhaseAt(now) != ActionPhase.None;
        bool transition = false;

        if (ownBusy)
        {
            if (!own.CanTransitionTo(kind, now, rules)) return d;
            d.cancels = own.Kind;
            transition = true;
        }

        if (otherBusy)
        {
            if (CanCombine(kind, other.Kind))
            {
                d.combinedWith = other.Kind;
            }
            else
            {
                if (!other.CanTransitionTo(kind, now, rules)) return d;
                // Diger seritteki eylem de kesilir (ornegin saldiri toparlanmasindan Dash).
                if (d.cancels == ActionKind.None) d.cancels = other.Kind;
                transition = true;
            }
        }

        d.verdict = ActionVerdict.Accepted;
        if (d.combinedWith != ActionKind.None) d.context = ActionContext.Combined;
        else if (kind == ActionKind.Parry || kind == ActionKind.BloodAccept)
        {
            // Baglam bedeli savunmaya ozgudur: saldiri sonrasi Parry agir, hazir bekleyisten Parry seri.
            if (transition || now - lastBindingEnd < rules.focusSettleSeconds) d.context = ActionContext.Transition;
            else d.context = ActionContext.Focused;
        }
        else if (transition) d.context = ActionContext.Transition;

        bool pays = d.context == ActionContext.Combined || kind == ActionKind.Parry || kind == ActionKind.BloodAccept;
        d.startMultiplier = pays ? rules.StartMultiplier(d.context) : 1f;
        d.cooldownMultiplier = pays ? rules.CooldownMultiplier(d.context) : 1f;
        return d;
    }

    /// <summary>Girdi geldiginde cagrilir. Yasal degilse tampona alinir; Tick ilk yasal pencerede geri verir.</summary>
    public ActionDecision Request(ActionKind kind, float now)
    {
        ActionDecision d = Evaluate(kind, now);
        if (d.verdict == ActionVerdict.Buffered)
        {
            bufferedKind = kind;
            bufferedUntil = now + rules.inputBufferSeconds;
        }
        else if (d.verdict == ActionVerdict.Accepted && bufferedKind == kind)
        {
            bufferedKind = ActionKind.None;
        }
        return d;
    }

    public void ClearBuffer() { bufferedKind = ActionKind.None; }

    /// <summary>
    /// Kabul edilen eylemi baslatir. spec'in hazirligi baglam carpaniyla (alt sinira uyarak) olceklenir.
    /// baseCooldown eylem bitince baglam carpaniyla baslar. Donen deger bu calismanin sira numarasidir.
    /// </summary>
    public int Begin(ActionSpec spec, ActionDecision decision, float baseCooldown, float now)
    {
        // Dogal olarak bitmis ama henuz bildirilmemis eylemler "kesildi" sayilmasin.
        Pump(Hand, now);
        Pump(Move, now);
        if (decision.cancels != ActionKind.None) StopKind(decision.cancels, now, true);

        ActionTimeline lane = LaneOf(spec.kind);
        if (lane.Running) StopLane(lane, now, true);

        if (decision.startMultiplier != 1f && spec.windup > 0f)
        {
            spec.baseWindup = spec.BaseWindupOrCurrent;
            spec.windup *= Math.Max(0f, decision.startMultiplier);
        }

        // Hizlandirma ortak alt sinira takilir (taban hazirligin minWindup01'i, taban toparlanmanin minRecovery01'i);
        // yavaslatma serbest. Eski yol carpan alt sinirdan kucukse sinirin altina inebiliyordu.
        lane.Begin(spec, decision.context, now, rules);
        bool moveLane = IsMoveLane(spec.kind);
        if (moveLane) { moveBaseCooldown = baseCooldown; moveCooldownMult = decision.cooldownMultiplier; moveCombined = decision.combinedWith; }
        else { handBaseCooldown = baseCooldown; handCooldownMult = decision.cooldownMultiplier; handCombined = decision.combinedWith; }

        // Birlesik eylem iki tarafa da bedel yazar (belge 7.4: "iki cooldown uzar").
        if (decision.combinedWith != ActionKind.None)
        {
            if (moveLane) { handCooldownMult = Math.Max(handCooldownMult, decision.cooldownMultiplier); handCombined = spec.kind; }
            else { moveCooldownMult = Math.Max(moveCooldownMult, decision.cooldownMultiplier); moveCombined = spec.kind; }
        }

        if (bufferedKind == spec.kind) bufferedKind = ActionKind.None;
        return lane.Serial;
    }

    /// <summary>Her karede: evre olaylarini biriktirir. Olaylar Drain ile alinir (Begin/Interrupt'in urettikleri dahil).</summary>
    public void Tick(float now)
    {
        Pump(Hand, now);
        Pump(Move, now);
        if (bufferedKind != ActionKind.None && now > bufferedUntil) bufferedKind = ActionKind.None;
    }

    /// <summary>Birikmis olaylari "into" listesine tasir ve kuyrugu bosaltir.</summary>
    public void Drain(List<ActionEvent> into)
    {
        if (into != null) into.AddRange(events);
        events.Clear();
    }

    /// <summary>Tampondaki girdi artik yasal mi? Yasal ise karari dondurur ve tamponu bosaltir.</summary>
    public bool TryReleaseBuffer(float now, out ActionDecision decision)
    {
        decision = default(ActionDecision);
        if (bufferedKind == ActionKind.None || now > bufferedUntil) return false;
        ActionDecision d = Evaluate(bufferedKind, now);
        if (!d.Accepted) return false;
        bufferedKind = ActionKind.None;
        decision = d;
        return true;
    }

    private void Pump(ActionTimeline lane, float now)
    {
        ActionPhase entered;
        bool finished;
        int guard = 0;
        while (lane.Running && guard++ < 4 && lane.Advance(now, out entered, out finished))
        {
            bool move = lane == Move;
            ActionKind kind = lane.Spec.kind;
            events.Add(new ActionEvent
            {
                kind = kind, entered = entered, finished = finished, cancelled = false, serial = lane.Serial,
                context = lane.Context, combinedWith = move ? moveCombined : handCombined
            });
            if (finished) OnLaneEnded(move, kind, lane.EndTime);
        }
    }

    private void OnLaneEnded(bool move, ActionKind kind, float endTime)
    {
        float baseCd = move ? moveBaseCooldown : handBaseCooldown;
        float mult = move ? moveCooldownMult : handCooldownMult;
        Cooldowns.Start(CooldownLedger.KeyOf(kind), baseCd * mult, endTime);
        if (move) { moveBaseCooldown = 0f; moveCooldownMult = 1f; moveCombined = ActionKind.None; }
        else { handBaseCooldown = 0f; handCooldownMult = 1f; handCombined = ActionKind.None; }
        if (kind == ActionKind.Attack || kind == ActionKind.Dash || kind == ActionKind.Ability)
            lastBindingEnd = Math.Max(lastBindingEnd, endTime);
    }

    private void StopLane(ActionTimeline lane, float now, bool cancelled, bool interrupted = false)
    {
        if (!lane.Running) return;
        bool move = lane == Move;
        ActionKind kind = lane.Spec.kind;
        int serial = lane.Serial;
        ActionContext ctx = lane.Context;
        lane.Stop();
        events.Add(new ActionEvent
        {
            kind = kind, entered = ActionPhase.None, finished = true, cancelled = cancelled, interrupted = interrupted,
            serial = serial, context = ctx, combinedWith = move ? moveCombined : handCombined
        });
        OnLaneEnded(move, kind, now);
    }

    /// <summary>Belirli bir eylemi keser (bekleme suresi yine yazilir: kesmek bedelsiz degildir).</summary>
    public void StopKind(ActionKind kind, float now, bool cancelled)
    {
        ActionTimeline lane = LaneOf(kind);
        if (lane.Running && lane.Spec.kind == kind) StopLane(lane, now, cancelled);
    }

    /// <summary>
    /// Bu eylemin en erken yasal olacagi an (Olcu "Es" olcumu icin: zorunlu toparlanma Es sayilmaz).
    /// Iki serit ve bekleme suresi birlikte; dis kilit hesaba katilmaz.
    /// </summary>
    public float EarliestLegal(ActionKind kind, float now)
    {
        ActionTimeline own = LaneOf(kind);
        ActionTimeline other = OtherLane(kind);
        float t = own.EarliestLegal(kind, now, rules);
        if (other.PhaseAt(now) != ActionPhase.None && !CanCombine(kind, other.Kind))
            t = Math.Max(t, other.EarliestLegal(kind, now, rules));
        return Math.Max(t, now + Cooldowns.Remaining(CooldownLedger.KeyOf(kind), now));
    }

    /// <summary>Suren eylemin etkin evresini uzatir (Parry penceresi blokla uzar).</summary>
    public bool ExtendActive(ActionKind kind, float extra, float now)
    {
        ActionTimeline lane = LaneOf(kind);
        return lane.Running && lane.Spec.kind == kind && lane.ExtendActive(extra, now);
    }

    /// <summary>Suren eylemin etkin evresini simdi bitirir; toparlanma kurallari aynen isler.</summary>
    public bool CutActive(ActionKind kind, float now)
    {
        ActionTimeline lane = LaneOf(kind);
        return lane.Running && lane.Spec.kind == kind && lane.CutActive(now);
    }

    /// <summary>Suren eylemin kalan toparlanmasinin bir oranini keser (alt sinir minRecovery01; etkin evre kisalmaz).</summary>
    public float ShortenRecovery(ActionKind kind, float fraction01, float now)
    {
        ActionTimeline lane = LaneOf(kind);
        return lane.Running && lane.Spec.kind == kind ? lane.ShortenRecovery(fraction01, now, rules.minRecovery01) : 0f;
    }

    /// <summary>Suren eylemin gecis esiklerini kaydirir (alt sinir RecoveryThreshold'da).</summary>
    public bool ShiftWindows(ActionKind kind, float allDelta01, float crossKindDelta01)
    {
        ActionTimeline lane = LaneOf(kind);
        return lane.Running && lane.Spec.kind == kind && lane.ShiftWindows(allDelta01, crossKindDelta01);
    }

    /// <summary>
    /// Senaryolu devralmanin (infaz vb.) suren eylemleri kesmesinin yasal oldugu en erken an. Diger her gecisle ayni
    /// mutlak toparlanma tabani gecerlidir (inceleme 4, madde 4): bir saldirinin etkin evresi ve toparlanmasi
    /// RecoveryStart + taban toparlanma * minRecovery01'den once kesilemez; taahhutlu (committedFromStart) hazirlik da
    /// kesilemez (o tabana kadar bekler). Taahhutsuz hazirlik hemen yasaldir (vazgecme gibi). Dis kilit ve bekleme suresi
    /// hesaba katilmaz.
    /// </summary>
    public float ScriptedTakeoverLegalAt(float now)
    {
        float t = now;
        ActionPhase phase = Hand.PhaseAt(now);
        if (phase == ActionPhase.None) return t;
        bool committedWindup = phase == ActionPhase.Windup && Hand.Spec.committedFromStart;
        bool attackPastWindup = Hand.Kind == ActionKind.Attack && (phase == ActionPhase.Active || phase == ActionPhase.Recovery);
        if (committedWindup || attackPastWindup)
            t = Math.Max(t, Math.Min(Hand.RecoveryFloorAt(rules), Hand.EndTime));
        return t;
    }

    public bool CanScriptedTakeover(float now) { return ScriptedTakeoverLegalAt(now) <= now; }

    /// <summary>Etkin pencereyi erken kapatip toparlanmaya gecirmek isteyen yurutuculer icin (ornegin Dash duvara carpti).</summary>
    public void EndNow(ActionKind kind, float now) { StopKind(kind, now, false); }

    /// <summary>Sendeleme / olum: iki serit de kesilir, tampon silinir, odak sifirlanir.</summary>
    public void Interrupt(float now)
    {
        StopLane(Hand, now, true, true);
        StopLane(Move, now, true, true);
        bufferedKind = ActionKind.None;
        lastBindingEnd = now;
    }

    /// <summary>Odagi bozan ama eylem olmayan olaylar (hasar almak, itilmek).</summary>
    public void BreakFocus(float now) { lastBindingEnd = Math.Max(lastBindingEnd, now); }
}
