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
    /// <summary>
    /// Komut anindaki nisan yonu (tasarim 3.2: Parry yonu komut anindaki fare yonudur). Tampondan cikan kararda basildigi
    /// andaki yon tasinir; hasAim false ise yurutucu kendi okur.
    /// </summary>
    public bool hasAim;
    public float aimX, aimY;
    /// <summary>Girdinin geldigi an (tampondan cikan kararda basis ani).</summary>
    public float commandTime;

    public bool Accepted { get { return verdict == ActionVerdict.Accepted; } }
}

/// <summary>Zorunlu kilidin sinifi (tasarim 4.2): normal toparlanmadan ayri; kaynagi rapor ve AI icindir.</summary>
public enum ActionLockClass
{
    None = 0,
    /// <summary>Rakibin zorladigi cezalandirma (dusman bloku/Parry'si, Clash yenilgisi).</summary>
    Punish = 1,
    /// <summary>Oyuncunun kendi gardi kirildi.</summary>
    GuardBreak = 2,
    /// <summary>Senaryolu kilit (infaz vb.).</summary>
    Scripted = 3,
    /// <summary>
    /// Oyuncunun kendi bosa / yanlis yon savunmasi (tasarim 3.1: basarisiz savunma sonrasi Gard'a gecmek ceza kilidini
    /// asamaz): Gard, savunmanin sonuc beklemesi kadar acilmaz.
    /// </summary>
    DefenseMiss = 4,
}

/// <summary>Bir eylem turunun zorunlu kilidi: until anina kadar Evaluate Buffered doner.</summary>
public struct ForcedLock
{
    public ActionKind kind;
    public float until;
    public ActionLockClass lockClass;
    /// <summary>Kilidi koyan olayin koku (tehdit/olgu kimligi); yoksa 0.</summary>
    public long source;

    public bool IsActive(float now) { return lockClass != ActionLockClass.None && now < until; }
}

/// <summary>Girdi tamponunun oncelik sinifi (tasarim 5 "Input Buffer"): her sinifin tek girisi vardir.</summary>
public enum BufferPriority
{
    Attack = 0,
    Dash = 1,
    Defense = 2,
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
/// Iki serit vardir: El (saldiri, Parry, Kanli Kabul, Gard, yetenek, etkilesim) ve Hareket (Dash). Birlesik eylem,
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
    // Baglam bedeli (Odaklanmis / Gecis / Birlesik; birlesen diger serit dahil): SetOutcomeCooldown bunu silmez.
    private float handContextMult = 1f, moveContextMult = 1f;
    // V3 P9: eylem bitince baslayacak bekleme iade alabilir mi (bosa / yanlis yon savunma cezasi alamaz).
    private bool handRefundable = true, moveRefundable = true;
    private ActionKind handCombined, moveCombined;

    // Oncelikli girdi tamponu: sinif basina tek giris (Savunma > Dash > Saldiri). Dusuk oncelik yuksegi ezmez.
    private struct BufferedCommand
    {
        public ActionKind kind;
        public float until;
        public float time;
        public bool hasAim;
        public float aimX, aimY;
    }
    private const int PriorityCount = 3;
    private readonly BufferedCommand[] buffer = new BufferedCommand[PriorityCount];

    // Zorunlu kilitler (ActionKind degeriyle indekslenir) ve hareket kilidi. CooldownLedger'dan ayri depo: Reduce/Refresh,
    // ShortenRecovery ve ShiftWindows bunlara erisemez.
    private const int KindSlots = 16;
    private readonly ForcedLock[] locks = new ForcedLock[KindSlots];
    private float moveLockUntil = float.NegativeInfinity;
    private float moveLockScale = 1f;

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

    /// <summary>Tampondaki en yuksek oncelikli girdi (yoksa None). Suresi dolmus giris Tick'te silinir.</summary>
    public ActionKind BufferedKind
    {
        get
        {
            for (int p = PriorityCount - 1; p >= 0; p--)
                if (buffer[p].kind != ActionKind.None) return buffer[p].kind;
            return ActionKind.None;
        }
    }

    /// <summary>Verilen oncelik sinifinin tampon girisi (yoksa None).</summary>
    public ActionKind BufferedKindOf(BufferPriority priority) { return buffer[(int)priority].kind; }

    /// <summary>Bu tur tamponda bekliyor mu?</summary>
    public bool IsBuffered(ActionKind kind)
    {
        return kind != ActionKind.None && buffer[(int)PriorityOf(kind)].kind == kind;
    }

    /// <summary>Tampon oncelik sinifi: Parry / Kanli Kabul / Gard savunma; Dash; geri kalan saldiri sinifi.</summary>
    public static BufferPriority PriorityOf(ActionKind kind)
    {
        switch (kind)
        {
            case ActionKind.Parry:
            case ActionKind.BloodAccept:
            case ActionKind.Guard: return BufferPriority.Defense;
            case ActionKind.Dash: return BufferPriority.Dash;
            default: return BufferPriority.Attack;
        }
    }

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
        // Zorunlu kilit (cezalandirma, gard kirilmasi): reddedilmez, tampona alinir; kilit acilinca ilk yasal pencerede cikar.
        if (IsLocked(kind, now)) return d;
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
            // Tutmayi (Gard) birakmak ve Perfect sonrasi yeniden Parry baglayici gecis degildir: gecis bedeli odenmez.
            bool freeChain = own.Spec.hold || (own.Spec.repeatOpen && own.Kind == kind);
            if (!freeChain) transition = true;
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
        return Request(kind, now, false, 0f, 0f);
    }

    /// <summary>
    /// Nisanli girdi (tasarim 3.2, 5): komut anindaki nisan yonu kararla birlikte, tampona alinirsa tamponla birlikte saklanir.
    /// Tampon oncelikli: sinif basina tek giris (Savunma > Dash > Saldiri); ayni sinifin yeni girdisi eskisinin yerini alir,
    /// dusuk oncelikli girdi yuksek oncelikli girisi ezmez.
    /// </summary>
    public ActionDecision Request(ActionKind kind, float now, float aimX, float aimY)
    {
        return Request(kind, now, true, aimX, aimY);
    }

    private ActionDecision Request(ActionKind kind, float now, bool hasAim, float aimX, float aimY)
    {
        ActionDecision d = Evaluate(kind, now);
        d.commandTime = now;
        d.hasAim = hasAim;
        d.aimX = aimX;
        d.aimY = aimY;
        if (d.verdict == ActionVerdict.Buffered)
        {
            buffer[(int)PriorityOf(kind)] = new BufferedCommand
            {
                kind = kind, until = now + rules.inputBufferSeconds, time = now, hasAim = hasAim, aimX = aimX, aimY = aimY
            };
        }
        else if (d.verdict == ActionVerdict.Accepted)
        {
            DropSuperseded(PriorityOf(kind), now);
        }
        return d;
    }

    /// <summary>
    /// Sag tik tutmanin kendiliginden baslayan Gard'i (tasarim 3.1: savunma penceresi kapaninca tus hala basili): yeni bir
    /// komut degil, ayni basisin devamidir. Yasal degilse tampona ALINMAZ (Evaluate gibi yan etkisiz); kabul edilirse yalniz
    /// kendi turunun tampon girisini atar. Basistan SONRA tampona alinmis saldiri/Dash niyeti (Parry penceresinde basilan
    /// karsilik tiklamasi) silinmez: yasal olunca tampondan cikar ve Gard'i keser (inceleme: eskiden DropSuperseded siliyordu).
    /// </summary>
    public ActionDecision RequestHoldChain(ActionKind kind, float now, float aimX, float aimY)
    {
        ActionDecision d = Evaluate(kind, now);
        if (!d.Accepted) return d;
        d.commandTime = now;
        d.hasAim = aimX * aimX + aimY * aimY > 0.0001f;
        d.aimX = aimX;
        d.aimY = aimY;
        ClearBuffered(kind);
        return d;
    }

    /// <summary>
    /// Kabul edilen komut (dogrudan ya da tampondan) kendi sinifinin girisini ve kendisinden ONCE basilmis daha dusuk
    /// oncelikli girisleri eskitir (sonraki niyet onlari gecersiz kilar). Yuksek oncelikli bekleyen giris korunur: saldiri
    /// spami savunma niyetini ezmez. Kendisinden sonra basilmis dusuk oncelikli giris (Parry'den sonra saldiri) kalir.
    /// </summary>
    private void DropSuperseded(BufferPriority accepted, float commandTime)
    {
        int a = (int)accepted;
        buffer[a] = default(BufferedCommand);
        for (int p = 0; p < a; p++)
            if (buffer[p].kind != ActionKind.None && buffer[p].time <= commandTime) buffer[p] = default(BufferedCommand);
    }

    /// <summary>Yalniz bu turun tampon girisini atar (Gard tusu birakildi: bekleyen Gard tutulmayan tusla baslamasin).</summary>
    public void ClearBuffered(ActionKind kind)
    {
        if (kind == ActionKind.None) return;
        int slot = (int)PriorityOf(kind);
        if (buffer[slot].kind == kind) buffer[slot] = default(BufferedCommand);
    }

    public void ClearBuffer()
    {
        for (int p = 0; p < PriorityCount; p++) buffer[p] = default(BufferedCommand);
    }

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
        if (moveLane) moveRefundable = true; else handRefundable = true;
        if (moveLane)
        {
            moveBaseCooldown = baseCooldown; moveCooldownMult = decision.cooldownMultiplier; moveCombined = decision.combinedWith;
            moveContextMult = decision.cooldownMultiplier;
        }
        else
        {
            handBaseCooldown = baseCooldown; handCooldownMult = decision.cooldownMultiplier; handCombined = decision.combinedWith;
            handContextMult = decision.cooldownMultiplier;
        }

        // Birlesik eylem iki tarafa da bedel yazar (belge 7.4: "iki cooldown uzar"). Suren seride sonradan katilan eylemde
        // de (Parry penceresi acikken Dash) bedel baglam carpanina yazilir: sonuc beklemesi onu silmez.
        if (decision.combinedWith != ActionKind.None)
        {
            if (moveLane)
            {
                handCooldownMult = Math.Max(handCooldownMult, decision.cooldownMultiplier); handCombined = spec.kind;
                handContextMult = Math.Max(handContextMult, decision.cooldownMultiplier);
            }
            else
            {
                moveCooldownMult = Math.Max(moveCooldownMult, decision.cooldownMultiplier); moveCombined = spec.kind;
                moveContextMult = Math.Max(moveContextMult, decision.cooldownMultiplier);
            }
        }

        int slot = (int)PriorityOf(spec.kind);
        if (buffer[slot].kind == spec.kind) buffer[slot] = default(BufferedCommand);
        return lane.Serial;
    }

    /// <summary>Her karede: evre olaylarini biriktirir. Olaylar Drain ile alinir (Begin/Interrupt'in urettikleri dahil).</summary>
    public void Tick(float now)
    {
        Pump(Hand, now);
        Pump(Move, now);
        for (int p = 0; p < PriorityCount; p++)
            if (buffer[p].kind != ActionKind.None && now > buffer[p].until) buffer[p] = default(BufferedCommand);
    }

    /// <summary>Birikmis olaylari "into" listesine tasir ve kuyrugu bosaltir.</summary>
    public void Drain(List<ActionEvent> into)
    {
        if (into != null) into.AddRange(events);
        events.Clear();
    }

    /// <summary>
    /// Tampondaki girdilerden biri artik yasal mi? Oncelik sirasiyla (Savunma > Dash > Saldiri) ilk yasal giris karari
    /// dondurur (basildigi andaki nisanla) ve tampondan cikar. Savunma onceligi yalniz yasal pencere icinde gecerlidir:
    /// savunma henuz yasal degilse yasal dusuk oncelikli giris cikabilir (savunma girisi beklemeye devam eder).
    /// </summary>
    public bool TryReleaseBuffer(float now, out ActionDecision decision)
    {
        decision = default(ActionDecision);
        for (int p = PriorityCount - 1; p >= 0; p--)
        {
            BufferedCommand c = buffer[p];
            if (c.kind == ActionKind.None) continue;
            if (now > c.until) { buffer[p] = default(BufferedCommand); continue; }
            ActionDecision d = Evaluate(c.kind, now);
            if (!d.Accepted) continue;
            d.hasAim = c.hasAim;
            d.aimX = c.aimX;
            d.aimY = c.aimY;
            d.commandTime = c.time;
            DropSuperseded((BufferPriority)p, c.time);
            decision = d;
            return true;
        }
        return false;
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
        bool refundable = move ? moveRefundable : handRefundable;
        Cooldowns.Start(CooldownLedger.KeyOf(kind), baseCd * mult, endTime, refundable);
        if (move) { moveBaseCooldown = 0f; moveCooldownMult = 1f; moveContextMult = 1f; moveCombined = ActionKind.None; moveRefundable = true; }
        else { handBaseCooldown = 0f; handCooldownMult = 1f; handContextMult = 1f; handCombined = ActionKind.None; handRefundable = true; }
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
    /// Iki serit, bekleme suresi ve zorunlu kilit birlikte; dis kilit (ExternalGate) hesaba katilmaz.
    /// </summary>
    public float EarliestLegal(ActionKind kind, float now)
    {
        ActionTimeline own = LaneOf(kind);
        ActionTimeline other = OtherLane(kind);
        float t = own.EarliestLegal(kind, now, rules);
        if (other.PhaseAt(now) != ActionPhase.None && !CanCombine(kind, other.Kind))
            t = Math.Max(t, other.EarliestLegal(kind, now, rules));
        t = Math.Max(t, now + Cooldowns.Remaining(CooldownLedger.KeyOf(kind), now));
        return Math.Max(t, LockedUntil(kind, now));
    }

    // ───────────────────────── sonuca bagli bekleme ─────────────────────────

    /// <summary>
    /// Sonuca bagli bekleme (tasarim 4.1): yurutucu, serit BITMEDEN bu eylemin bekleme suresini sonuca gore yazar (bosa /
    /// yanlis yon / normal / Perfect). Baslangicta verilen taban bekleme yerine bu deger eylem bitince baslar; carpani
    /// multiplier (perk/dis) x BAGLAM carpanidir (Odaklanmis 0.8 / Gecis 1.2 / Birlesik 1.6; sonradan katilan Dash dahil):
    /// savunmanin baglam bedeli sonuc beklemesinde de odenir (inceleme: eskiden ezilip siliniyordu). movingCostIncluded:
    /// seconds hareketli savunmanin kendi basari bedelini zaten tasiyor (DefenseOutcomeRules.Cooldown moving, x1.5); birlesik
    /// seritte genel Birlesik carpani ayni bedel icin ikinci kez alinmaz (tablo degeri gecerli). Birlesik eylemin diger
    /// seride yazdigi bedel degismez. CooldownLedger'in alt siniri ve iade limiti aynen gecerlidir. Tekrar cagrilabilir
    /// (son cagri gecerli). Eylem calismiyorsa false (bekleme zaten basladi).
    /// </summary>
    public bool SetOutcomeCooldown(ActionKind kind, float seconds, float multiplier = 1f, bool movingCostIncluded = false)
    {
        return SetOutcomeCooldown(kind, seconds, multiplier, movingCostIncluded, true);
    }

    /// <summary>
    /// V3 P9: refundable false ise eylem bitince baslayan bekleme ceza beklemesidir (CooldownLedger: indirim/iade islemez;
    /// bosa / yanlis yon savunma). Diger her sey SetOutcomeCooldown ile ayni.
    /// </summary>
    public bool SetOutcomeCooldown(ActionKind kind, float seconds, float multiplier, bool movingCostIncluded, bool refundable)
    {
        ActionTimeline lane = LaneOf(kind);
        if (!lane.Running || lane.Spec.kind != kind) return false;
        if (IsMoveLane(kind)) moveRefundable = refundable; else handRefundable = refundable;
        float s = Math.Max(0f, seconds);
        float m = Math.Max(0f, multiplier);
        bool move = IsMoveLane(kind);
        float ctx = move ? moveContextMult : handContextMult;
        bool combined = (move ? moveCombined : handCombined) != ActionKind.None;
        if (movingCostIncluded && combined) ctx = 1f;
        if (move) { moveBaseCooldown = s; moveCooldownMult = m * ctx; }
        else { handBaseCooldown = s; handCooldownMult = m * ctx; }
        return true;
    }

    /// <summary>
    /// Suren eylemin birlesik eslesi (Parry penceresi acikken baslayan Dash dahil; serit bitene kadar kalir). Bu tur
    /// calismiyorsa ya da birlesik degilse None. Hareketli savunma bedeli (pencere x0.85, basari beklemesi x1.5) bunu okur.
    /// </summary>
    public ActionKind CombinedWith(ActionKind kind)
    {
        ActionTimeline lane = LaneOf(kind);
        if (!lane.Running || lane.Spec.kind != kind) return ActionKind.None;
        return IsMoveLane(kind) ? moveCombined : handCombined;
    }

    /// <summary>Suren eylemin eylem bitince baslayacak beklemesi (taban x carpan); eylem calismiyorsa 0.</summary>
    public float PendingCooldown(ActionKind kind)
    {
        ActionTimeline lane = LaneOf(kind);
        if (!lane.Running || lane.Spec.kind != kind) return 0f;
        return IsMoveLane(kind) ? moveBaseCooldown * moveCooldownMult : handBaseCooldown * handCooldownMult;
    }

    /// <summary>
    /// Perfect sonrasi ayni turun hemen yeniden baslamasi (tasarim 4.1: yeni yonle aninda yeniden Parry). Suren eylemin
    /// etkin evresinde ve toparlanmasinda ayni tur icin esik/taban beklenmez; bekleme yine SetOutcomeCooldown'dan.
    /// </summary>
    public bool AllowRepeat(ActionKind kind)
    {
        ActionTimeline lane = LaneOf(kind);
        return lane.Running && lane.Spec.kind == kind && lane.AllowRepeat();
    }

    /// <summary>Tutma eylemini (Gard) birakir: etkin evre simdi biter, birakma toparlanmasindan sonra eylem biter.</summary>
    public bool ReleaseHold(ActionKind kind, float now)
    {
        ActionTimeline lane = LaneOf(kind);
        return lane.Running && lane.Spec.kind == kind && lane.Release(now);
    }

    /// <summary>V3 alt evre (Hazirlik/Taahhut/Darbe/Takip/Toparlanma); bu tur calismiyorsa None.</summary>
    public ActionSubPhase SubPhaseOf(ActionKind kind, float now)
    {
        ActionTimeline lane = LaneOf(kind);
        return lane.Kind == kind ? lane.SubPhaseAt(now, rules) : ActionSubPhase.None;
    }

    // ───────────────────────── zorunlu kilitler ─────────────────────────

    private static int SlotOf(ActionKind kind)
    {
        int i = (int)kind;
        return i > 0 && i < KindSlots ? i : -1;
    }

    /// <summary>
    /// Zorunlu kilit (tasarim 4.2): "kind" now + seconds anina kadar baslatilamaz (Evaluate Buffered, EarliestLegal dahil).
    /// Yalniz uzatir: daha erken biten yeni kilit eskisini kisaltmaz. Normal toparlanmadan ayri depodadir; perk iadesi,
    /// ShortenRecovery ve ShiftWindows etkilemez. Donen deger kilidin bitis anidir.
    /// </summary>
    public float Lock(ActionKind kind, float seconds, float now, ActionLockClass lockClass = ActionLockClass.Punish, long source = 0)
    {
        int i = SlotOf(kind);
        if (i < 0) return now;
        if (seconds <= 0f || lockClass == ActionLockClass.None) return locks[i].IsActive(now) ? locks[i].until : now;
        float until = now + seconds;
        if (locks[i].IsActive(now) && locks[i].until >= until) return locks[i].until;
        locks[i] = new ForcedLock { kind = kind, until = until, lockClass = lockClass, source = source };
        return until;
    }

    public bool IsLocked(ActionKind kind, float now)
    {
        int i = SlotOf(kind);
        return i >= 0 && locks[i].IsActive(now);
    }

    /// <summary>Kilidin bitis ani; kilit yoksa now.</summary>
    public float LockedUntil(ActionKind kind, float now)
    {
        int i = SlotOf(kind);
        return i >= 0 && locks[i].IsActive(now) ? locks[i].until : now;
    }

    public float LockRemaining(ActionKind kind, float now) { return LockedUntil(kind, now) - now; }

    /// <summary>Kilit kaydi (sinif, kaynak); kilit yoksa lockClass None.</summary>
    public ForcedLock LockOf(ActionKind kind, float now)
    {
        int i = SlotOf(kind);
        return i >= 0 && locks[i].IsActive(now) ? locks[i] : new ForcedLock { kind = kind, until = now };
    }

    /// <summary>Herhangi bir zorunlu kilit suruyor mu (dusman cezalandirma hamlesi yalniz gorunur kilitte secilir).</summary>
    public bool AnyLocked(float now)
    {
        for (int i = 1; i < KindSlots; i++) if (locks[i].IsActive(now)) return true;
        return now < moveLockUntil;
    }

    /// <summary>Serbest hareket kilidi: now + seconds anina kadar hareket hizi scale ile carpilir (uzatir, kisaltmaz).</summary>
    public void LockMovement(float seconds, float scale, float now)
    {
        if (seconds <= 0f) return;
        float until = now + seconds;
        float s = scale < 0f ? 0f : (scale > 1f ? 1f : scale);
        if (now < moveLockUntil)
        {
            // Ust uste binen hareket kilidi: daha siki olcek ve daha gec bitis.
            moveLockScale = Math.Min(moveLockScale, s);
            moveLockUntil = Math.Max(moveLockUntil, until);
            return;
        }
        moveLockScale = s;
        moveLockUntil = until;
    }

    /// <summary>Zorunlu hareket kilidinin hiz carpani (kilit yoksa 1).</summary>
    public float MoveScaleAt(float now) { return now < moveLockUntil ? moveLockScale : 1f; }

    /// <summary>Zorunlu hareket kilidinin bitisi; kilit yoksa now (V3 P7 adalet modeli gorunur kilidi okur).</summary>
    public float MoveLockedUntil(float now) { return now < moveLockUntil ? moveLockUntil : now; }

    /// <summary>
    /// Cezalandirma profilini yazar (tasarim 4.2): komut basina ayri acilma zamani. Saldiri ve yetenek attack, Parry ve
    /// Kanli Kabul parry, Gard guard, Dash dash suresiyle; hareket move suresince moveScale ile. resist01 yalniz acikca
    /// tanimli kontrol direncidir (Azim, Celik vb.) ve ActionRules.maxPunishResist01 ile sinirlidir: Tempo, perk carpani
    /// ya da iade bu yoldan gecmez. Eylemleri kesmez (gerekiyorsa Interrupt(now, profile, ...)). Donen deger uygulanan profil.
    /// </summary>
    public PunishProfile ApplyPunish(PunishProfile profile, float now, float resist01 = 0f, long source = 0,
        ActionLockClass lockClass = ActionLockClass.Punish)
    {
        float r = resist01 < 0f ? 0f : resist01;
        float cap = Math.Max(0f, Math.Min(1f, rules.maxPunishResist01));
        if (r > cap) r = cap;
        PunishProfile p = profile.Scaled(1f - r);
        Lock(ActionKind.Attack, p.attack, now, lockClass, source);
        Lock(ActionKind.Ability, p.attack, now, lockClass, source);
        Lock(ActionKind.Parry, p.parry, now, lockClass, source);
        Lock(ActionKind.BloodAccept, p.parry, now, lockClass, source);
        Lock(ActionKind.Guard, p.guard, now, lockClass, source);
        Lock(ActionKind.Dash, p.dash, now, lockClass, source);
        if (p.move > 0f) LockMovement(p.move, p.moveScale, now);
        return p;
    }

    /// <summary>Butun zorunlu kilitleri ve hareket kilidini temizler (yeni karsilasma, olum).</summary>
    public void ClearLocks()
    {
        for (int i = 0; i < KindSlots; i++) locks[i] = default(ForcedLock);
        moveLockUntil = float.NegativeInfinity;
        moveLockScale = 1f;
    }

    /// <summary>Suren eylemin etkin evresini uzatir (Parry penceresi blokla uzar).</summary>
    public bool ExtendActive(ActionKind kind, float extra, float now)
    {
        ActionTimeline lane = LaneOf(kind);
        return lane.Running && lane.Spec.kind == kind && lane.ExtendActive(extra, now);
    }

    /// <summary>Suren eylemin etkin evresini kisaltir (simdiden geriye inmez); hareketli savunmaya donen pencere.</summary>
    public bool ShortenActive(ActionKind kind, float seconds, float now)
    {
        ActionTimeline lane = LaneOf(kind);
        return lane.Running && lane.Spec.kind == kind && lane.ShortenActive(seconds, now);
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
        ClearBuffer();
        lastBindingEnd = now;
    }

    /// <summary>
    /// Cezalandiran kesilme (dusman Parry'si, agir Clash yenilgisi, gard kirilmasi): iki serit kesilir ve profilin komut
    /// basina zorunlu kilitleri yazilir. Kilit suresince basilan komutlar tampona alinir (reddedilmez).
    /// </summary>
    public PunishProfile Interrupt(float now, PunishProfile profile, float resist01 = 0f, long source = 0,
        ActionLockClass lockClass = ActionLockClass.Punish)
    {
        Interrupt(now);
        return ApplyPunish(profile, now, resist01, source, lockClass);
    }

    /// <summary>Odagi bozan ama eylem olmayan olaylar (hasar almak, itilmek).</summary>
    public void BreakFocus(float now) { lastBindingEnd = Math.Max(lastBindingEnd, now); }
}
