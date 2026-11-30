using System;

/// <summary>Oyuncunun baglayici eylem turleri. Yurumek bir eylem degildir.</summary>
public enum ActionKind
{
    None = 0,
    Attack = 1,
    Dash = 2,
    Parry = 3,
    BloodAccept = 4,
    Interact = 5,
    Ability = 6,
    /// <summary>
    /// V3 yonlu Gard / Kanli Durus (El seridi): sag tik basili tutuldukca suren tutma eylemi. Sure siniri yoktur
    /// (ActionSpec.hold); birakinca (ActionResolver.ReleaseHold) toparlanmaya gecer ve biter. Bekleme suresi yoktur.
    /// </summary>
    Guard = 7,
}

/// <summary>
/// V3 (tasarim 5) bes evre. Uc degerli ActionPhase ve olaylari degismez; alt evre ondan ve ActionSpec oranlarindan
/// turetilir (ActionTimeline.SubPhaseAt): Hazirlik = hazirligin iptal siniri oncesi, Taahhut = hazirligin kalani,
/// Darbe = etkin evre, Takip = toparlanmanin takip sonu oncesi, Toparlanma = kalani.
/// </summary>
public enum ActionSubPhase
{
    None = 0,
    /// <summary>Hazirlik: yon duzeltilebilir, Dash/Parry ile vazgecilir.</summary>
    Prep = 1,
    /// <summary>Taahhut: yon ve yer degistirme kilitli, genel iptal yok.</summary>
    Commit = 2,
    /// <summary>Darbe: etkin geometri ve temas.</summary>
    Impact = 3,
    /// <summary>Takip: silahin fiziksel hareketi tamamlanir.</summary>
    FollowThrough = 4,
    /// <summary>Toparlanma: hareket kademeli geri gelir, gec evrede yeni saldiri.</summary>
    Recovery = 5,
}

public enum ActionPhase
{
    None = 0,
    /// <summary>Hazirlik: niyet okunur, hasar yok.</summary>
    Windup = 1,
    /// <summary>Etkin: gecerli hasar / savunma penceresi.</summary>
    Active = 2,
    /// <summary>Toparlanma: yasal gecis pencereleri burada acilir.</summary>
    Recovery = 3,
}

/// <summary>Belge 7.3: eylemin hangi durumdan baslatildigi.</summary>
public enum ActionContext
{
    /// <summary>Tampondan ya da kombo akisindan normal baslangic.</summary>
    Neutral = 0,
    /// <summary>Baska baglayici eylem yok, karakter hazir.</summary>
    Focused = 1,
    /// <summary>Baska bir eylemin yasal penceresinden gecis.</summary>
    Transition = 2,
    /// <summary>Uyumlu iki eylem birlikte.</summary>
    Combined = 3,
}

/// <summary>
/// Bir eylemin evre sureleri ve gecis kurallari. Silah adimi, Parry, Dash vb. bunu uretir.
/// Sureler saniye; "taban" degerler alt sinir hesabinda kullanilir (perk/Tempo carpanlari tabani degistirmez).
/// </summary>
[Serializable]
public struct ActionSpec
{
    public ActionKind kind;
    public float windup;
    public float active;
    public float recovery;
    /// <summary>Carpanlar uygulanmadan onceki sureler; 0 ise yukaridaki degerler taban sayilir.</summary>
    public float baseWindup;
    public float baseRecovery;
    /// <summary>Hazirlikta vazgecilemez (agir, kesintisiz adimlar).</summary>
    public bool committedFromStart;
    /// <summary>Toparlanma gecis esiklerine eklenen fark (negatif = daha erken gecis; Virtuoz, Tempo).</summary>
    public float recoveryWindowShift01;
    /// <summary>
    /// Yalniz FARKLI turden eyleme gecis esiklerine eklenen fark (Cadence C03 Temiz Gecis). Ayni tur (kombo, Dash sonrasi
    /// Dash) etkilenmez; minRecovery01 alt siniri yine gecerlidir, etkin evrede ve hazirlikta gecis acmaz.
    /// </summary>
    public float crossKindWindowShift01;

    /// <summary>
    /// V3 alt evre: hazirligin bu oranina kadar Hazirlik (vazgecilebilir), sonrasi Taahhut. 0 = ActionRules.windupCancelUntil01.
    /// committedFromStart true ise hazirligin tamami Taahhut'tur.
    /// </summary>
    public float prepCancel01;
    /// <summary>V3 alt evre: toparlanmanin bu oranina kadar Takip, sonrasi Toparlanma. 0 = ActionRules.followThroughEnd01.</summary>
    public float followThroughEnd01;
    /// <summary>
    /// Tutma eylemi (Gard): etkin evre HoldSeconds kadar uzun baslar ve ActionResolver.ReleaseHold ile biter. Tutma
    /// suresince baska ture gecis yasaldir (tutmanin taahhudu yoktur); ayni tur yeniden baslamaz.
    /// </summary>
    public bool hold;
    /// <summary>
    /// Ayni turun hemen yeniden baslamasi yasal (Perfect Parry sonrasi yeni yonle Parry; ActionResolver.AllowRepeat yazar).
    /// Etkin evrede ve toparlanmada ayni tur icin esik ve taban beklenmez; baska turlerin gecisleri degismez.
    /// </summary>
    public bool repeatOpen;

    /// <summary>Tutma eyleminin etkin evre ust siniri (sn): pratikte sinirsiz, aritmetik guvenli.</summary>
    public const float HoldSeconds = 3600f;

    public float Total { get { return windup + active + recovery; } }

    /// <summary>Carpanlardan onceki hazirlik (taban yoksa simdiki deger).</summary>
    public float BaseWindupOrCurrent { get { return baseWindup > 0f ? baseWindup : windup; } }
    /// <summary>Carpanlardan onceki toparlanma (taban yoksa simdiki deger).</summary>
    public float BaseRecoveryOrCurrent { get { return baseRecovery > 0f ? baseRecovery : recovery; } }

    /// <summary>
    /// Ortak alt sinir (belge 12): hazirlik taban surenin minWindup01'inin, toparlanma taban surenin minRecovery01'inin
    /// altina inemez. Yavaslatma serbesttir. Her eylem baslangicinda ve her kisaltmada ayni hesap kullanilir.
    /// </summary>
    public ActionSpec WithFloors(ActionRules rules)
    {
        ActionSpec s = this;
        if (rules == null) return s;
        float bw = BaseWindupOrCurrent;
        float br = BaseRecoveryOrCurrent;
        s.baseWindup = bw;
        s.baseRecovery = br;
        s.windup = Math.Max(Math.Max(0f, windup), bw * Math.Max(0f, rules.minWindup01));
        s.recovery = Math.Max(Math.Max(0f, recovery), br * Math.Max(0f, rules.minRecovery01));
        return s;
    }

    public static ActionSpec Make(ActionKind kind, float windup, float active, float recovery)
    {
        return new ActionSpec
        {
            kind = kind, windup = Math.Max(0f, windup), active = Math.Max(0f, active), recovery = Math.Max(0f, recovery),
            baseWindup = Math.Max(0f, windup), baseRecovery = Math.Max(0f, recovery)
        };
    }

    /// <summary>Tutma eylemi (Gard): hazirlik, sinirsiz etkin evre (birakilana kadar) ve birakma toparlanmasi.</summary>
    public static ActionSpec Hold(ActionKind kind, float windup, float recovery)
    {
        ActionSpec s = Make(kind, windup, HoldSeconds, recovery);
        s.hold = true;
        return s;
    }

    /// <summary>
    /// Hiz carpanlarini alt sinirlara uyarak uygular (belge 12: minimum recovery ve okunabilir windup korunur).
    /// carpan &lt; 1 hizlandirir. Etkin pencere degismez.
    /// </summary>
    public ActionSpec Scaled(float windupMultiplier, float recoveryMultiplier, ActionRules rules)
    {
        ActionSpec s = this;
        float bw = baseWindup > 0f ? baseWindup : windup;
        float br = baseRecovery > 0f ? baseRecovery : recovery;
        s.baseWindup = bw;
        s.baseRecovery = br;
        s.windup = windup * Math.Max(0f, windupMultiplier);
        s.recovery = recovery * Math.Max(0f, recoveryMultiplier);
        return s.WithFloors(rules);
    }

    /// <summary>
    /// Eski "basistan sonraki saldiriya kadar bekleme" ritmini korur: sonraki saldirinin yasal oldugu an
    /// (hazirlik + etkin + toparlanma * kombo esigi) eski bekleme suresine denk gelecek toparlanmayi verir.
    /// </summary>
    public static float RecoveryForCadence(float cadence, float windup, float active, float attackThreshold01, float minRecovery)
    {
        float t = Math.Max(0.05f, attackThreshold01);
        float r = (cadence - windup - active) / t;
        return Math.Max(Math.Max(0f, minRecovery), r);
    }
}

/// <summary>
/// Tek bir eylemin zaman cizgisi. Zaman disaridan verilir (olcekli oyun zamani); sinif saf C#.
/// Hasar ani ve animasyon bunu izler: Etkin evreye giris = darbe ani.
/// </summary>
public sealed class ActionTimeline
{
    public ActionSpec Spec { get; private set; }
    public ActionContext Context { get; private set; }
    public float StartTime { get; private set; }
    public bool Running { get; private set; }
    /// <summary>Bu calismanin sirasi; ayni eylemin iki kez islenmesini onlemek icin.</summary>
    public int Serial { get; private set; }

    private ActionPhase lastReported = ActionPhase.None;

    public ActionKind Kind { get { return Running ? Spec.kind : ActionKind.None; } }
    public float ActiveStart { get { return StartTime + Spec.windup; } }
    public float RecoveryStart { get { return StartTime + Spec.windup + Spec.active; } }
    public float EndTime { get { return StartTime + Spec.Total; } }

    public void Begin(ActionSpec spec, ActionContext context, float now)
    {
        Begin(spec, context, now, null);
    }

    /// <summary>rules verilirse spec ortak alt sinirlarla (ActionSpec.WithFloors) baslar; eylemin sonu da bu sinira uyar.</summary>
    public void Begin(ActionSpec spec, ActionContext context, float now, ActionRules rules)
    {
        Spec = rules != null ? spec.WithFloors(rules) : spec;
        Context = context;
        StartTime = now;
        Running = true;
        Serial++;
        lastReported = ActionPhase.None;
    }

    /// <summary>Sendeleme, olum, yasal gecis: eylem evresine bakilmadan biter.</summary>
    public void Stop()
    {
        Running = false;
        lastReported = ActionPhase.None;
    }

    /// <summary>Etkin evreyi uzatir (ornegin Parry penceresi bloklarla uzar). Yalniz hazirlik ya da etkin evrede.</summary>
    public bool ExtendActive(float extra, float now)
    {
        if (!Running || extra <= 0f) return false;
        ActionPhase p = PhaseAt(now);
        if (p != ActionPhase.Windup && p != ActionPhase.Active) return false;
        ActionSpec s = Spec;
        s.active += extra;
        Spec = s;
        return true;
    }

    /// <summary>
    /// Etkin evreyi "seconds" kisaltir (hareketli savunmaya donen pencere): yalniz hazirlik ya da etkin evrede; etkin evre
    /// gecmis zamana (now) kadar kisalabilir, daha geriye inmez. Kisaltma yapildiysa true.
    /// </summary>
    public bool ShortenActive(float seconds, float now)
    {
        if (!Running || seconds <= 0f) return false;
        ActionPhase p = PhaseAt(now);
        if (p != ActionPhase.Windup && p != ActionPhase.Active) return false;
        ActionSpec s = Spec;
        float floor = p == ActionPhase.Active ? Math.Max(0f, now - ActiveStart) : 0f;
        float target = Math.Max(floor, s.active - seconds);
        if (target >= s.active) return false;
        s.active = target;
        Spec = s;
        return true;
    }

    /// <summary>Etkin evreyi simdi bitirir: toparlanma hemen baslar (pencere erken kapandi).</summary>
    public bool CutActive(float now)
    {
        if (!Running || PhaseAt(now) != ActionPhase.Active) return false;
        ActionSpec s = Spec;
        s.active = Math.Max(0f, now - ActiveStart);
        Spec = s;
        return true;
    }

    /// <summary>
    /// Tutma eylemini birakir (Gard): etkin evredeyse simdi biter ve birakma toparlanmasi baslar; hazirliktaysa etkin evre
    /// sifira iner (hazirlik bitince dogrudan toparlanma). Tutma eylemi degilse ya da etkin/hazirlik disindaysa false.
    /// </summary>
    public bool Release(float now)
    {
        if (!Running || !Spec.hold) return false;
        ActionPhase p = PhaseAt(now);
        if (p == ActionPhase.Active) return CutActive(now);
        if (p != ActionPhase.Windup) return false;
        ActionSpec s = Spec;
        s.active = 0f;
        Spec = s;
        return true;
    }

    /// <summary>Ayni turun hemen yeniden baslamasini yasal kilar (ActionSpec.repeatOpen). Calisan eylem yoksa false.</summary>
    public bool AllowRepeat()
    {
        if (!Running) return false;
        ActionSpec s = Spec;
        s.repeatOpen = true;
        Spec = s;
        return true;
    }

    /// <summary>
    /// Toparlanmanin KALAN kisminin bir oranini keser (perk: oldurme kapanisi, zirve refleksi). Hazirlikta calismaz, etkin
    /// evre kisalmaz; toparlanma taban suresinin minRecovery01 oraninin altina inmez. Donen deger kesilen suredir.
    /// </summary>
    public float ShortenRecovery(float fraction01, float now, float minRecovery01)
    {
        if (!Running || fraction01 <= 0f) return 0f;
        ActionPhase p = PhaseAt(now);
        if (p != ActionPhase.Active && p != ActionPhase.Recovery) return 0f;
        ActionSpec s = Spec;
        float br = s.baseRecovery > 0f ? s.baseRecovery : s.recovery;
        float floor = br * Math.Max(0f, minRecovery01);
        float elapsed = p == ActionPhase.Recovery ? now - RecoveryStart : 0f;
        float remaining = Math.Max(0f, s.recovery - elapsed);
        float target = s.recovery - remaining * Math.Min(1f, fraction01);
        float newRecovery = Math.Max(target, Math.Max(floor, elapsed));
        float applied = s.recovery - newRecovery;
        if (applied <= 0f) return 0f;
        s.recovery = newRecovery;
        Spec = s;
        return applied;
    }

    /// <summary>
    /// Suren eylemin toparlanma gecis esiklerini kaydirir (negatif = erken). Etkin evrede ve hazirlikta gecis acmaz;
    /// minRecovery01 alt siniri RecoveryThreshold'da her zaman gecerlidir.
    /// </summary>
    public bool ShiftWindows(float allDelta01, float crossKindDelta01)
    {
        if (!Running) return false;
        ActionSpec s = Spec;
        s.recoveryWindowShift01 += allDelta01;
        s.crossKindWindowShift01 += crossKindDelta01;
        Spec = s;
        return true;
    }

    public ActionPhase PhaseAt(float now)
    {
        if (!Running) return ActionPhase.None;
        if (now < ActiveStart) return ActionPhase.Windup;
        if (now < RecoveryStart) return ActionPhase.Active;
        if (now < EndTime) return ActionPhase.Recovery;
        return ActionPhase.None;
    }

    /// <summary>Icinde bulunulan evrenin 0..1 ilerlemesi.</summary>
    public float Phase01(float now)
    {
        switch (PhaseAt(now))
        {
            case ActionPhase.Windup: return Ratio(now - StartTime, Spec.windup);
            case ActionPhase.Active: return Ratio(now - ActiveStart, Spec.active);
            case ActionPhase.Recovery: return Ratio(now - RecoveryStart, Spec.recovery);
            default: return 1f;
        }
    }

    private static float Ratio(float elapsed, float length)
    {
        if (length <= 0f) return 1f;
        float r = elapsed / length;
        return r < 0f ? 0f : (r > 1f ? 1f : r);
    }

    /// <summary>Hazirligin iptal siniri (0..1): spec degeri ya da kural varsayilani; taahhutlu hazirlikta 0.</summary>
    public float PrepCancel01(ActionRules rules)
    {
        if (Spec.committedFromStart) return 0f;
        float v = Spec.prepCancel01 > 0f ? Spec.prepCancel01 : (rules != null ? rules.windupCancelUntil01 : 0.35f);
        return v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>Toparlanmanin takip sonu (0..1): spec degeri ya da kural varsayilani.</summary>
    public float FollowThroughEnd01(ActionRules rules)
    {
        float v = Spec.followThroughEnd01 > 0f ? Spec.followThroughEnd01 : (rules != null ? rules.followThroughEnd01 : 0.45f);
        return v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>Taahhudun mutlak ani (Hazirlik -> Taahhut). Taahhutlu hazirlikta StartTime.</summary>
    public float CommitTime(ActionRules rules) { return StartTime + Spec.windup * PrepCancel01(rules); }

    /// <summary>Takibin bittigi mutlak an (Takip -> Toparlanma).</summary>
    public float FollowThroughEndTime(ActionRules rules) { return RecoveryStart + Spec.recovery * FollowThroughEnd01(rules); }

    /// <summary>V3 bes evreden hangisi (tasarim 5). Eylem yoksa None. Sinir anlari sonraki evreye aittir.</summary>
    public ActionSubPhase SubPhaseAt(float now, ActionRules rules)
    {
        switch (PhaseAt(now))
        {
            case ActionPhase.Windup:
                if (Spec.committedFromStart) return ActionSubPhase.Commit;
                return now < CommitTime(rules) ? ActionSubPhase.Prep : ActionSubPhase.Commit;
            case ActionPhase.Active: return ActionSubPhase.Impact;
            case ActionPhase.Recovery:
                return now < FollowThroughEndTime(rules) ? ActionSubPhase.FollowThrough : ActionSubPhase.Recovery;
            default: return ActionSubPhase.None;
        }
    }

    /// <summary>Icinde bulunulan alt evrenin 0..1 ilerlemesi (hareket rampasi icin). Eylem yoksa 1.</summary>
    public float SubPhase01(float now, ActionRules rules)
    {
        switch (SubPhaseAt(now, rules))
        {
            case ActionSubPhase.Prep: return Ratio(now - StartTime, CommitTime(rules) - StartTime);
            case ActionSubPhase.Commit:
            {
                float from = CommitTime(rules);
                return Ratio(now - from, ActiveStart - from);
            }
            case ActionSubPhase.Impact: return Ratio(now - ActiveStart, Spec.active);
            case ActionSubPhase.FollowThrough: return Ratio(now - RecoveryStart, FollowThroughEndTime(rules) - RecoveryStart);
            case ActionSubPhase.Recovery: return Ratio(now - FollowThroughEndTime(rules), EndTime - FollowThroughEndTime(rules));
            default: return 1f;
        }
    }

    /// <summary>
    /// Evre degisimini bir kez bildirir. Donen deger yeni girilen evredir; degisim yoksa None.
    /// Bir karede birden cok evre atlandiysa sirayla cagrildikca hepsi bildirilir (Etkin evre asla atlanmaz).
    /// Eylem bitince Running false olur ve "bitti" icin true doner.
    /// </summary>
    public bool Advance(float now, out ActionPhase entered, out bool finished)
    {
        entered = ActionPhase.None;
        finished = false;
        if (!Running) return false;

        ActionPhase target = PhaseAt(now);
        ActionPhase next = NextAfter(lastReported);
        // Bitis: butun evreler bildirildikten sonra.
        if (target == ActionPhase.None && lastReported == ActionPhase.Recovery)
        {
            Running = false;
            finished = true;
            lastReported = ActionPhase.None;
            return true;
        }
        if (next == ActionPhase.None) return false;
        if (target != ActionPhase.None && (int)target < (int)next) return false;

        lastReported = next;
        entered = next;
        return true;
    }

    private static ActionPhase NextAfter(ActionPhase p)
    {
        switch (p)
        {
            case ActionPhase.None: return ActionPhase.Windup;
            case ActionPhase.Windup: return ActionPhase.Active;
            case ActionPhase.Active: return ActionPhase.Recovery;
            default: return ActionPhase.None;
        }
    }

    /// <summary>
    /// Bu eylemden "into" eylemine su an yasal gecis var mi? Etkin evrede hicbir gecis yoktur (belge 7.4).
    /// </summary>
    public bool CanTransitionTo(ActionKind into, float now, ActionRules rules)
    {
        if (!Running) return true;
        ActionPhase phase = PhaseAt(now);
        if (phase == ActionPhase.None) return true;
        // Perfect sonrasi ayni tur (yeni yonle Parry): etkin evrede ve toparlanmada hemen yasal.
        if (Spec.repeatOpen && into == Spec.kind && phase != ActionPhase.Windup) return true;
        if (phase == ActionPhase.Active)
        {
            // Tutma (Gard) taahhut degildir: birakip baska eyleme gecmek yasal; ayni tur yeniden baslamaz.
            return Spec.hold && into != Spec.kind && into != ActionKind.None;
        }

        if (phase == ActionPhase.Windup)
        {
            if (Spec.committedFromStart) return false;
            // Yalniz saldiridan, yalniz savunma/hareketle vazgecilir; yalniz Hazirlik alt evresinde (Taahhut'te degil).
            if (Spec.kind != ActionKind.Attack) return false;
            if (into != ActionKind.Dash && into != ActionKind.Parry && into != ActionKind.BloodAccept) return false;
            return Phase01(now) <= PrepCancel01(rules);
        }

        return now >= RecoveryLegalAt(into, rules);
    }

    /// <summary>"into" eylemine gecisin yasal olacagi en erken an (toparlanma penceresi); eylem bitmisse now.</summary>
    public float EarliestLegal(ActionKind into, float now, ActionRules rules)
    {
        if (!Running || now >= EndTime) return now;
        if (CanTransitionTo(into, now, rules)) return now;
        float t = RecoveryLegalAt(into, rules);
        return t < now ? now : t;
    }

    /// <summary>
    /// Toparlanmadan "into" eylemine gecisin yasal oldugu MUTLAK an. Tek ortak hesap: CanTransitionTo, EarliestLegal ve
    /// eylemin sonu bunu kullanir. Alt sinir kisaltilmis sureye degil TABAN toparlanmaya gore olculur: hicbir
    /// ShortenRecovery / ShiftWindows / pencere kaymasi / Scaled birlesimi RecoveryStart + taban * minRecovery01'den once
    /// gecis acamaz (inceleme 3, madde 1). Esik 1 ise gecis yalniz eylem bitince.
    /// </summary>
    /// <summary>Mutlak toparlanma tabani: RecoveryStart + taban toparlanma * minRecovery01 (hicbir gecis bundan once acilmaz).</summary>
    public float RecoveryFloorAt(ActionRules rules)
    {
        if (rules == null) rules = new ActionRules();
        return RecoveryStart + Spec.BaseRecoveryOrCurrent * Math.Max(0f, rules.minRecovery01);
    }

    public float RecoveryLegalAt(ActionKind into, ActionRules rules)
    {
        if (rules == null) rules = new ActionRules();
        // Perfect sonrasi yeniden Parry ve savunma -> Gard zinciri (ayni tus basili): toparlanmanin basindan yasal. Taban,
        // perk kisaltmasina karsi korumadir; bunlar kisaltma degil tasarimin acik gecisleridir (tasarim 3.1, 4.1).
        if (Spec.repeatOpen && into == Spec.kind) return RecoveryStart;
        if (IsDefenseHoldChain(Spec.kind, into)) return RecoveryStart;
        float floorAt = RecoveryFloorAt(rules);
        float thr = RecoveryThreshold(into, rules);
        float at = thr >= 1f ? EndTime : RecoveryStart + Spec.recovery * thr;
        return Math.Max(at, floorAt);
    }

    /// <summary>Parry / Kanli Kabul penceresi kapaninca tus hala basili: Gard'a gecis toparlanma beklemez.</summary>
    public static bool IsDefenseHoldChain(ActionKind from, ActionKind into)
    {
        return into == ActionKind.Guard && (from == ActionKind.Parry || from == ActionKind.BloodAccept);
    }

    private float RecoveryThreshold(ActionKind into, ActionRules rules)
    {
        float t;
        switch (into)
        {
            case ActionKind.Dash: t = rules.recoveryToDashFrom01; break;
            case ActionKind.Parry:
            case ActionKind.BloodAccept:
            case ActionKind.Guard: t = rules.recoveryToDefenseFrom01; break;
            case ActionKind.Attack: t = rules.recoveryToAttackFrom01; break;
            default: t = 1f; break;
        }
        // Ayni turden art arda (Dash sonrasi Dash, Parry sonrasi Parry) yalniz eylem bitince.
        if (into == Spec.kind && into != ActionKind.Attack) t = 1f;
        t += Spec.recoveryWindowShift01;
        if (into != Spec.kind) t += Spec.crossKindWindowShift01;
        // Oransal alt sinir (kisaltilmis sure uzerinde); mutlak taban siniri RecoveryLegalAt'te.
        if (t < rules.minRecovery01) t = rules.minRecovery01;
        return t > 1f ? 1f : t;
    }
}
