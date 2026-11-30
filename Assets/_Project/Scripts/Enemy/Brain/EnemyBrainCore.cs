using System;
using System.Collections.Generic;

/// <summary>
/// Oyuncunun GOZLENEBILIR davranisinin karsilasma ici ozeti (belge 10.1). Girdi okumaz: yalniz gerceklesmis
/// eylemleri sayar. Yeni karsilasmada sifirlanir; kalici ogrenme yalniz Ayna Boss'a aittir (PlayerStyleAnalyzer).
/// Oranlar ustel ortalamadir (0..1): "son zamanlarda tehditlere nasil cevap veriyor".
/// </summary>
public sealed class EncounterObserver
{
    private const float Alpha = 0.3f;

    public float ParryRate { get; private set; }
    public float DashRate { get; private set; }
    public float AttackRate { get; private set; }
    public float RetreatRate { get; private set; }
    /// <summary>V3: tehditlere yonlu Gard ile cevap orani (Parry orani ayri; Gard parry sayilmaz).</summary>
    public float GuardRate { get; private set; }
    /// <summary>Ayni saldiri/kombo tekrar orani.</summary>
    public float RepeatRate { get; private set; }
    public int Samples { get; private set; }

    private string lastPlayerMove;

    /// <summary>Bir dusman tehdidine oyuncunun verdigi ilk cevap.</summary>
    public void OnThreatResponse(ThreatOutcome outcome)
    {
        bool parry = outcome == ThreatOutcome.Parried || outcome == ThreatOutcome.PerfectParried || outcome == ThreatOutcome.BloodAccepted;
        bool dash = outcome == ThreatOutcome.Dodged || outcome == ThreatOutcome.LastMomentDodged;
        bool guard = outcome == ThreatOutcome.Guarded;
        ParryRate = Blend(ParryRate, parry ? 1f : 0f);
        DashRate = Blend(DashRate, dash ? 1f : 0f);
        GuardRate = Blend(GuardRate, guard ? 1f : 0f);
        Samples++;
    }

    /// <summary>Oyuncu saldirdi; moveKey ayni ise tekrar sayilir.</summary>
    public void OnPlayerAttack(string moveKey, bool whileEnemyIdle)
    {
        AttackRate = Blend(AttackRate, whileEnemyIdle ? 1f : 0.5f);
        RepeatRate = Blend(RepeatRate, moveKey != null && moveKey == lastPlayerMove ? 1f : 0f);
        lastPlayerMove = moveKey;
        Samples++;
    }

    /// <summary>Belirli araliklarla: oyuncu dusmanlardan uzaklasiyor mu?</summary>
    public void OnSpacingSample(bool retreating)
    {
        RetreatRate = Blend(RetreatRate, retreating ? 1f : 0f);
        AttackRate = Blend(AttackRate, 0f, 0.05f);
    }

    private static float Blend(float current, float sample, float alpha = Alpha)
    {
        return current + (sample - current) * alpha;
    }

    public void Reset()
    {
        ParryRate = DashRate = AttackRate = RetreatRate = RepeatRate = GuardRate = 0f;
        Samples = 0;
        lastPlayerMove = null;
    }
}

/// <summary>
/// Cagrilan dusmanin dogma noktasi (cagirana gore konum). Once eskisi gibi halkadaki rastgele nokta, uygun degilse ayni
/// halkadaki sabit noktalar denenir. Sabit noktalar atistan bagimsizdir (atis yalniz sirayi secer): AnyOpen true ise ayni
/// yerde ilk cagri kesin yer bulur. Gecerli yer yoksa nokta uretilmez (cagiran dusman dogurmaz, kapasite kullanmaz).
/// </summary>
public static class SummonPlacement
{
    public const float MinRadius = 2f;
    public const float MaxRadius = 3.2f;
    public const int AngleSteps = 16;
    public const int RadiusSteps = 3;

    public struct Spot { public float x, y; }

    private static Spot At(float angle, float radius)
    {
        return new Spot { x = (float)Math.Cos(angle) * radius, y = (float)Math.Sin(angle) * radius };
    }

    private static Spot Fixed(int angleIndex, int radiusIndex)
    {
        return At(angleIndex * 2f * (float)Math.PI / AngleSteps, MinRadius + (MaxRadius - MinRadius) * radiusIndex / (RadiusSteps - 1));
    }

    /// <summary>Halkada en az bir gecerli sabit nokta var mi (hamle secilmeden once sorulur).</summary>
    public static bool AnyOpen(Func<Spot, bool> isOpen)
    {
        for (int a = 0; a < AngleSteps; a++)
            for (int r = 0; r < RadiusSteps; r++)
                if (isOpen(Fixed(a, r))) return true;
        return false;
    }

    /// <summary>En cok count gecerli nokta; aralarinda en az separation. Yer yetmezse daha az (sifir da olabilir).</summary>
    public static List<Spot> Plan(int count, float separation, Func<float> roll, Func<Spot, bool> isOpen)
    {
        List<Spot> spots = new List<Spot>();
        for (int i = 0; i < count; i++)
        {
            float angleRoll = roll();
            Spot s = At(angleRoll * 2f * (float)Math.PI, MinRadius + (MaxRadius - MinRadius) * roll());
            if (Usable(s, spots, separation, isOpen)) { spots.Add(s); continue; }

            int first = Math.Min(AngleSteps - 1, (int)(angleRoll * AngleSteps));
            bool found = false;
            for (int k = 0; k < AngleSteps && !found; k++)
                for (int r = 0; r < RadiusSteps && !found; r++)
                {
                    s = Fixed((first + k) % AngleSteps, r);
                    if (!Usable(s, spots, separation, isOpen)) continue;
                    spots.Add(s);
                    found = true;
                }
            if (!found) break; // sabit noktalar doldu: kalan cagrilar da yapilmaz
        }
        return spots;
    }

    private static bool Usable(Spot s, List<Spot> taken, float separation, Func<Spot, bool> isOpen)
    {
        for (int i = 0; i < taken.Count; i++)
        {
            float dx = s.x - taken[i].x, dy = s.y - taken[i].y;
            if (dx * dx + dy * dy < separation * separation) return false;
        }
        return isOpen(s);
    }
}

/// <summary>Bir karar anindaki durum. Hepsi gozlenebilir bilgidir.</summary>
public struct BrainContext
{
    public float distance;
    public bool lineOfSight;
    /// <summary>
    /// Gorus kapali, ama sabit engel yok: araya yalniz dusman (ya da itilebilen) govdeler girdi. Yakin dovusu kesmez,
    /// mermiyi keser. lineOfSight aciksa anlamsizdir.
    /// </summary>
    public bool sightBlockedOnlyByBodies;
    public float selfHealth01;
    public float selfGuard01;
    public int alliesAttacking;
    /// <summary>Oyuncu su an bir saldirinin toparlanmasinda mi (gozle gorulur aciklik)?</summary>
    public bool playerRecovering;
    public bool playerAttacking;
    public EnemyIntelligence intelligence;
    /// <summary>Direktorden alinabilecek tehdit butcesi.</summary>
    public int budgetAvailable;
    /// <summary>
    /// V3 butce sorusu (null = eski budgetAvailable / threatCost karsilastirmasi): hamle basina V3 karmasiklik maliyeti ve kira
    /// moduyla (hamleye ozgu oncelik, agir aralik yalniz agir sinifta) butce bu saldiriyi simdi verir mi. Yan etkisiz olmali.
    /// </summary>
    public Func<AttackDefinition, bool> budgetAllows;
    public string lastMoveId;
    public int sameMoveStreak;
    /// <summary>Bir onceki hamlenin zincir devami (bos = yok).</summary>
    public string pendingFollowUpId;
    public EncounterObserver observer;
    /// <summary>
    /// V3 P4/P10: bu dusmanin Saldiri Baskisi (AttackPressure.Pressure = max(okuma, yuk), 0..1). Yalniz bu dusmana yonelen,
    /// on yayindan gelen gorunur saldirilardan; girdi/tampon/bekleme okunmaz. Yuksek baski savunma ve karsilik ihtiyacini
    /// arttirir (duzensiz spam da: yuk ritimden bagimsizdir).
    /// </summary>
    public float attackPressure;
    /// <summary>
    /// V3 P4: oyuncu gorunur bir zorunlu kilitte (dusman blogu/Parry'si, kirilan gard: geri tepme/sarsilma pozu). Cezalandirma
    /// (Punish) hamleleri yalniz bu durumda gecerlidir.
    /// </summary>
    public bool playerPunishLocked;
    /// <summary>
    /// V3 P5: bu dusmanin oyuncuya karsi Clash momentumu, DUSMAN bakisindan (+ = dusman ustun; ClashMomentumLedger degerinin
    /// tersi, -3..3). Yalniz cozulmus, gozlenebilir Clash sonuclarindan; girdi okumaz.
    /// </summary>
    public float clashMomentum;
    /// <summary>
    /// V3 P6: Berserker elit momentum ofkesi etkin (MomentumRage; gozlenebilir sonuclardan: inen darbeler, Parry'ye dayanan
    /// zincir, kazanilan Clash). requiresRage hamleleri yalniz bu durumda gecerlidir.
    /// </summary>
    public bool rageActive;
    /// <summary>
    /// V3 P7: direktorun verdigi kalabalik rolu (baskici, kusatici, cezalandirici, alan, destekci). Yalniz puan tercihi;
    /// gecerlilik, butce ve adil uyari degismez. None = etkisiz.
    /// </summary>
    public EncounterRole role;
    /// <summary>Rol sayilari (null = RoleAssigner.Defaults).</summary>
    public EncounterRoleRules roleRules;
}

/// <summary>
/// Puanlamali karar (belge 10.1 "Utility AI"): gecersiz hamleleri ele, uygunlari puanla, kontrollu cesitlilikle sec.
/// Tekrar tepkileri kesin karsilik degildir; yalniz puani etkiler ve zeka seviyesiyle olceklenir.
/// </summary>
public static class UtilityBrain
{
    /// <summary>En iyi puanin bu oraninin altindaki hamleler secime girmez.</summary>
    public const float VarietyBand = 0.55f;
    public const float RepeatPenalty = 0.4f;
    public const float StreakPenalty = 0.15f;
    /// <summary>V3 P4: saldiri baskisinin (0..1) AntiAggression hamle puanina katkisi.</summary>
    public const float PressureWeight = 1.5f;
    /// <summary>V3 P4: gecerli cezalandirma hamlesinin puan carpani.</summary>
    public const float PunishWeight = 2.5f;

    public static bool IsValid(AttackDefinition m, BrainContext c, Func<string, bool> offCooldown)
    {
        if (m == null) return false;
        if ((int)c.intelligence < (int)m.minIntelligence) return false;
        if (m.Has(AttackTag.FollowUp) && m.id != c.pendingFollowUpId) return false;
        // Karsilik yalniz gorunur bir oyuncu saldirisina cevaptir (girdi okumaz: eylem zaten basladi).
        if (m.requiresPlayerAttack && !c.playerAttacking) return false;
        // V3 P4: tepkisel savunma puanlamayla secilmez (ritim okumasi baslatir); cezalandirma yalniz gorunur kilitte.
        if (m.Has(AttackTag.Reactive)) return false;
        if (m.Has(AttackTag.Punish) && !c.playerPunishLocked) return false;
        // V3 P6: ofke zinciri yalniz ofke etkinken.
        if (m.requiresRage && !c.rageActive) return false;
        if (c.distance < m.minRange || c.distance > m.maxRange) return false;
        if (m.IsAttack && !SightAllows(m, c)) return false;
        if (m.IsAttack && (c.budgetAllows != null ? !c.budgetAllows(m) : m.threatCost > c.budgetAvailable)) return false;
        if (offCooldown != null && !offCooldown(m.id)) return false;
        return true;
    }

    /// <summary>
    /// Gorus saldiriya izin veriyor mu. Mermi acik gorus ister; yakin dovusu yalniz sabit engel keser (ondeki yoldasin
    /// govdesi arkadaki dusmani, bossu da, saldirisiz birakmasin).
    /// </summary>
    public static bool SightAllows(AttackDefinition m, BrainContext c)
    {
        return c.lineOfSight || (c.sightBlockedOnlyByBodies && !EnemyMoveLibrary.IsRangedMotion(m.motionIndex));
    }

    public static float Score(AttackDefinition m, BrainContext c)
    {
        float s = Math.Max(0.01f, m.baseWeight);

        // Menzil uyumu: araligin ortasi en iyi.
        float span = Math.Max(0.01f, m.maxRange - m.minRange);
        float mid = (m.minRange + m.maxRange) * 0.5f;
        float fit = 1f - Math.Min(1f, Math.Abs(c.distance - mid) / (span * 0.5f));
        s *= 0.6f + 0.4f * fit;

        // Tekrar: ayni hamle ust uste secilmesin.
        if (m.id == c.lastMoveId) s *= c.sameMoveStreak >= 2 ? StreakPenalty : RepeatPenalty;

        // Zincir devami gucludur ama zorunlu degildir.
        if (m.id == c.pendingFollowUpId) s *= 2.5f;

        // Gozlenebilir aciklik: oyuncu toparlanirken hizli hamleler degerlenir.
        if (c.playerRecovering && m.IsAttack) s *= 1f + 0.5f * (1f - Math.Min(1f, m.windup / 0.6f));

        // Uyum: zeka seviyesine gore oyuncunun son aliskanliklarina cevap.
        float adapt = AdaptStrength(c.intelligence);
        if (adapt > 0f && c.observer != null && c.observer.Samples >= 3)
        {
            EncounterObserver o = c.observer;
            if (m.Has(AttackTag.AntiParry)) s *= 1f + adapt * o.ParryRate;
            if (m.Has(AttackTag.AntiDash)) s *= 1f + adapt * o.DashRate;
            if (m.Has(AttackTag.AntiAggression)) s *= 1f + adapt * o.AttackRate;
            if (m.Has(AttackTag.AntiRetreat)) s *= 1f + adapt * o.RetreatRate;
            if (m.Has(AttackTag.AntiRepeat)) s *= 1f + adapt * o.RepeatRate;
        }

        // Yoldaslar zaten saldiriyorsa saldiri degil hamleler (gard, konum, destek) one cikar.
        if (!m.IsAttack) s *= 1f + 0.35f * Math.Min(3, c.alliesAttacking);
        // Gardi dusuk dusman gard hamlesine egilir.
        if (!m.IsAttack && m.Has(AttackTag.AntiAggression)) s *= 1f + (1f - c.selfGuard01) * 0.5f;

        // V3 P4/P10: yuksek saldiri baskisi (max(okuma, yuk)) gard/karsilik hamlelerini one cikarir (zar degil, puan).
        float pressure = c.attackPressure < 0f ? 0f : (c.attackPressure > 1f ? 1f : c.attackPressure);
        if (m.Has(AttackTag.AntiAggression)) s *= 1f + PressureWeight * pressure;
        // Gorunur aciklik: cezalandirma hamlesi (gecerliyse) gucludur.
        if (m.Has(AttackTag.Punish)) s *= PunishWeight;

        // V3 P5 Clash momentumu (tasarim 4.3: rakipler ustunlugu gozlenebilir sonuclardan degerlendirir): ustun dusman
        // carpisilabilir guclu saldirilarla baskiyi artirir, geride kalan teknik/savunma hamlelerine (gard, karsilik, konum)
        // egilir. Puan etkisidir, zorunlu tepki degil; arketipe ozgu ayar P6.
        s *= MomentumFactor(m, c.clashMomentum);

        // V3 P7 kalabalik rolu: baskici saldirir, cezalandirici aciklik bekler, destekci destekler (puan, zorunlu degil).
        s *= RoleAssigner.ScoreFactor(c.role, m, c.playerRecovering, c.playerPunishLocked, c.roleRules);

        return s;
    }

    /// <summary>V3 P5: momentumun hamle puanina en buyuk etkisi (|m| = tavan iken).</summary>
    public const float MomentumWeight = 0.6f;
    public const float MomentumCap = 3f;

    /// <summary>Momentum puan carpani (1 = etkisiz). clashMomentum dusman bakisindan.</summary>
    public static float MomentumFactor(AttackDefinition m, float clashMomentum)
    {
        if (m == null || clashMomentum == 0f) return 1f;
        float lead = Math.Max(-1f, Math.Min(1f, clashMomentum / MomentumCap));
        if (lead > 0f)
            return m.IsAttack && m.clashable && m.clashPower >= 1f ? 1f + MomentumWeight * lead : 1f;
        bool technical = !m.IsAttack || m.Has(AttackTag.AntiAggression);
        return technical ? 1f + MomentumWeight * -lead : 1f;
    }

    public static float AdaptStrength(EnemyIntelligence i)
    {
        switch (i)
        {
            case EnemyIntelligence.Trained: return 0.5f;
            case EnemyIntelligence.Veteran: return 1.2f;
            case EnemyIntelligence.Master: return 1.8f;
            default: return 0f;
        }
    }

    /// <summary>
    /// Secim. Donen deger null ise uygun hamle yok (dusman konumlanir / bekler). roll 0..1 dis kaynakli rastgelelik:
    /// ayni girdi ayni sonucu verir (denenebilirlik).
    /// </summary>
    /// <summary>
    /// excludeId disinda, simdiki baglamda GERCEK gecerlilik kosullarindan (zeka, zincir devami, karsilik kosulu, menzil,
    /// gorus, butce, bekleme / alt sinif kosulu) gecen baska bir saldiri var mi. Kilic Bagi (P08) muhru yalniz bu durumda
    /// uygulanir: muhur dusmani yapacak saldirisiz birakmaz (inceleme 4, madde 6).
    /// </summary>
    public static bool HasAlternativeAttack(IList<AttackDefinition> moves, string excludeId, BrainContext c, Func<string, bool> ready)
    {
        if (moves == null) return false;
        for (int i = 0; i < moves.Count; i++)
        {
            AttackDefinition m = moves[i];
            if (m == null || !m.IsAttack || m.id == excludeId) continue;
            if (IsValid(m, c, ready)) return true;
        }
        return false;
    }

    public static AttackDefinition Choose(IList<AttackDefinition> moves, BrainContext c, Func<string, bool> offCooldown, float roll)
    {
        return Choose(moves, c, offCooldown, roll, VarietyBand);
    }

    /// <summary>Cesitlilik bandi verilen secim (0 = butun gecerli hamleler puaniyla orantili; boss profil agirligi).</summary>
    public static AttackDefinition Choose(IList<AttackDefinition> moves, BrainContext c, Func<string, bool> offCooldown, float roll, float varietyBand)
    {
        if (moves == null || moves.Count == 0) return null;
        float best = 0f;
        float[] scores = new float[moves.Count];
        for (int i = 0; i < moves.Count; i++)
        {
            if (!IsValid(moves[i], c, offCooldown)) { scores[i] = 0f; continue; }
            scores[i] = Score(moves[i], c);
            if (scores[i] > best) best = scores[i];
        }
        if (best <= 0f) return null;

        float total = 0f;
        float floor = best * Math.Max(0f, Math.Min(1f, varietyBand));
        for (int i = 0; i < scores.Length; i++)
        {
            if (scores[i] < floor) scores[i] = 0f;
            total += scores[i];
        }
        float pick = Math.Max(0f, Math.Min(0.9999f, roll)) * total;
        for (int i = 0; i < scores.Length; i++)
        {
            if (scores[i] <= 0f) continue;
            pick -= scores[i];
            if (pick < 0f) return moves[i];
        }
        for (int i = scores.Length - 1; i >= 0; i--) if (scores[i] > 0f) return moves[i];
        return null;
    }
}

public enum EnemyBrainState
{
    /// <summary>Gozlem: oyuncuyu izler, karar bekler.</summary>
    Observe = 0,
    /// <summary>Konumlanma: hamle icin mesafe/aci alir.</summary>
    Position = 1,
    /// <summary>Hazirlik: uyari gorunur, niyet okunur.</summary>
    Prepare = 2,
    /// <summary>Taahhut: etkin vurus penceresi.</summary>
    Commit = 3,
    /// <summary>Toparlanma: acik.</summary>
    Recover = 4,
    /// <summary>Kisa sendeleme / kesinti.</summary>
    Staggered = 5,
    /// <summary>Gard ya da denge kirildi: uzun aciklik.</summary>
    Broken = 6,
    Dead = 7,
}

public struct BrainTransition
{
    public EnemyBrainState from;
    public EnemyBrainState to;
    public AttackDefinition move;
    /// <summary>Hamle dogal bitmeden mi kesildi?</summary>
    public bool interrupted;
    /// <summary>
    /// Sahte hamlenin zamanli iptali (durum makinesi; inceleme 5, madde 1): hazirlik taahhut noktasindan once, hasarsiz
    /// biter. Kare hizindan bagimsizdir: Tick sahte an gecildiyse, ayni karede taahhut ani da gecilmis olsa bile once bunu verir.
    /// </summary>
    public bool feint;
}

/// <summary>
/// Ortak dusman durum makinesi (belge 10.1): gozlem -> konumlanma -> hazirlik -> taahhut -> cozulme -> toparlanma.
/// Adalet kurallari burada tek kez yazilir:
///  - Taahhut noktasindan (commitAt01) sonra hamle degistirilemez, sahte hamle iptal edilemez.
///  - Hedef izleme yalniz hazirligin basindaki trackSeconds boyunca ve sinirli donus hiziyla.
///  - Hazirlik suresi disaridan kisaltilamaz (yalniz Begin'de verilir).
/// Saf C#; hareket, uyari ve vurus yurutmesi EnemyBrain bileseninde.
/// </summary>
public sealed class EnemyStateMachine
{
    public EnemyBrainState State { get; private set; }
    public AttackDefinition Move { get; private set; }
    public float StateStart { get; private set; }
    public float StateEnd { get; private set; }
    /// <summary>Suren hamlenin basladigi an (hazirligin basi = uyari/durus gorunur oldu). Hamle yoksa negatif sonsuz.</summary>
    public float MoveStart { get; private set; } = float.NegativeInfinity;
    public string LastMoveId { get; private set; }
    public int SameMoveStreak { get; private set; }
    public string PendingFollowUpId { get; private set; }
    public float LastAttackEnd { get; private set; }

    private float windup;
    // Sahte hamlenin iptal ani (mutlak sure; yoksa negatif). Begin'de hamle verisinden bir kez hesaplanir.
    private float feintAt = -1f;
    private readonly Dictionary<string, float> readyAt = new Dictionary<string, float>();

    /// <summary>Sahte hamlenin zamanli iptal ani (hazirlikta degilse ya da sahte degilse negatif).</summary>
    public float FeintTime { get { return State == EnemyBrainState.Prepare ? feintAt : -1f; } }

    /// <summary>
    /// Sahte hamlenin iptal ani: hazirligin feintAt01 orani, en gec taahhut noktasinin %95'i (taahhutten once biter).
    /// Feint etiketi ya da feintAt01 yoksa negatif.
    /// </summary>
    public static float FeintTimeFor(AttackDefinition move, float windupSeconds, float start)
    {
        if (move == null || !move.Has(AttackTag.Feint) || move.feintAt01 <= 0f) return -1f;
        return start + Math.Max(0f, windupSeconds) * Math.Min(move.feintAt01, move.commitAt01 * 0.95f);
    }

    /// <summary>
    /// Bekleme suresi carpani (baski, elit, destek hizi). Yalniz bekleme surelerini olcekler; hazirlik (uyari) suresine
    /// dokunmaz (adalet kurali).
    /// </summary>
    public float CooldownScale = 1f;

    public EnemyStateMachine()
    {
        State = EnemyBrainState.Observe;
        LastAttackEnd = float.NegativeInfinity;
    }

    public bool IsActing
    {
        get { return State == EnemyBrainState.Prepare || State == EnemyBrainState.Commit || State == EnemyBrainState.Recover; }
    }

    public bool CanDecide { get { return State == EnemyBrainState.Observe || State == EnemyBrainState.Position; } }

    public bool OffCooldown(string moveId, float now)
    {
        float t;
        return !readyAt.TryGetValue(moveId, out t) || now >= t;
    }

    /// <summary>Hamleyi baslatir. windupSeconds adil uyari alt siniri uygulanmis suredir.</summary>
    public bool Begin(AttackDefinition move, float windupSeconds, float now)
    {
        if (move == null || !CanDecide) return false;
        Move = move;
        windup = Math.Max(0f, windupSeconds);
        SameMoveStreak = move.id == LastMoveId ? SameMoveStreak + 1 : 1;
        LastMoveId = move.id;
        PendingFollowUpId = null;
        Enter(EnemyBrainState.Prepare, now, windup);
        MoveStart = now;
        feintAt = FeintTimeFor(move, windup, now);
        return true;
    }

    public void SetPositioning(bool positioning, float now)
    {
        if (!CanDecide) return;
        EnemyBrainState target = positioning ? EnemyBrainState.Position : EnemyBrainState.Observe;
        if (State != target) Enter(target, now, 0f);
    }

    /// <summary>Hazirlikta taahhut noktasi gecildi mi?</summary>
    public bool IsCommitted(float now)
    {
        if (State == EnemyBrainState.Commit) return true;
        if (State != EnemyBrainState.Prepare || Move == null) return false;
        return Progress01(now) >= Move.commitAt01;
    }

    /// <summary>Su an hedefi izleyebilir mi (yonunu guncelleyebilir mi)?</summary>
    public bool CanTrack(float now)
    {
        if (State != EnemyBrainState.Prepare || Move == null) return false;
        return now - StateStart <= Move.trackSeconds && !IsCommitted(now);
    }

    public float Progress01(float now)
    {
        float len = StateEnd - StateStart;
        if (len <= 0f) return 1f;
        float p = (now - StateStart) / len;
        return p < 0f ? 0f : (p > 1f ? 1f : p);
    }

    /// <summary>Darbenin inecegi an (hazirlik bitisi); hamle yoksa negatif sonsuz.</summary>
    public float HitTime { get { return State == EnemyBrainState.Prepare ? StateEnd : float.NegativeInfinity; } }

    /// <summary>
    /// Sahte hamle ya da vazgecme: yalniz taahhutten once. Basariliysa hamle kisa bir toparlanmayla biter ve
    /// bekleme suresinin yarisi yazilir.
    /// </summary>
    public bool TryCancelBeforeCommit(float now, out BrainTransition tr)
    {
        tr = default(BrainTransition);
        if (State != EnemyBrainState.Prepare || Move == null || IsCommitted(now)) return false;
        readyAt[Move.id] = now + Move.cooldown * 0.5f * CooldownScale;
        tr = new BrainTransition { from = State, to = EnemyBrainState.Observe, move = Move, interrupted = true };
        PendingFollowUpId = Move.Has(AttackTag.Feint) ? Move.followUpId : null;
        Enter(EnemyBrainState.Observe, now, 0f);
        return true;
    }

    /// <summary>Zaman ilerlet; bir gecis olduysa true. Bir karede birden cok gecis icin dongude cagirilir.</summary>
    public bool Tick(float now, out BrainTransition tr)
    {
        tr = default(BrainTransition);
        if (State == EnemyBrainState.Dead) return false;
        if (State == EnemyBrainState.Observe || State == EnemyBrainState.Position) return false;

        // Sahte hamle: iptal ani gecildiyse (ayni karede taahhut ani da gecilmis olsa bile) hamle o anda hasarsiz biter.
        // Taahhut gecisinden ONCE sorulur; boylece hicbir kare hizinda sahte adim taahhude giremez (inceleme 5, madde 1).
        if (State == EnemyBrainState.Prepare && Move != null && feintAt >= 0f && now >= feintAt)
        {
            AttackDefinition fm = Move;
            float at = feintAt;
            readyAt[fm.id] = at + fm.cooldown * 0.5f * CooldownScale;
            PendingFollowUpId = fm.followUpId;
            Enter(EnemyBrainState.Observe, at, 0f);
            tr = new BrainTransition { from = EnemyBrainState.Prepare, to = EnemyBrainState.Observe, move = fm, interrupted = true, feint = true };
            return true;
        }
        if (now < StateEnd) return false;

        EnemyBrainState from = State;
        AttackDefinition m = Move;
        switch (State)
        {
            case EnemyBrainState.Prepare:
                // V3 P6: atilma oncusu (lungeLeadSeconds) taahhut evresine eklenir: once govde atilir, sonra bicak savrulur.
                Enter(EnemyBrainState.Commit, StateEnd, m != null ? m.CommitSeconds : 0f);
                break;
            case EnemyBrainState.Commit:
                Enter(EnemyBrainState.Recover, StateEnd, m != null ? m.recovery : 0f);
                break;
            case EnemyBrainState.Recover:
                if (m != null)
                {
                    readyAt[m.id] = StateEnd + m.cooldown * CooldownScale;
                    PendingFollowUpId = string.IsNullOrEmpty(m.followUpId) ? null : m.followUpId;
                    if (m.IsAttack) LastAttackEnd = StateEnd;
                }
                Enter(EnemyBrainState.Observe, StateEnd, 0f);
                break;
            default: // Staggered, Broken
                Enter(EnemyBrainState.Observe, StateEnd, 0f);
                break;
        }
        tr = new BrainTransition { from = from, to = State, move = m, interrupted = false };
        return true;
    }

    /// <summary>
    /// Kesinti. superArmor true ise taahhut edilmis hamle kisa sendelemeyle kesilmez (yalniz Broken keser).
    /// Donen deger kesinti uygulandiysa true.
    /// </summary>
    public bool Interrupt(bool broken, float seconds, float now, bool superArmor, out BrainTransition tr)
    {
        tr = default(BrainTransition);
        if (State == EnemyBrainState.Dead) return false;
        if (!broken && superArmor && IsActing && IsCommitted(now)) return false;
        // Daha uzun bir kirilma surerken kisa sendeleme onu kisaltamaz.
        if (State == EnemyBrainState.Broken && !broken) return false;
        if ((State == EnemyBrainState.Broken || State == EnemyBrainState.Staggered) && now + seconds <= StateEnd) return false;

        EnemyBrainState from = State;
        AttackDefinition m = Move;
        bool wasActing = IsActing;
        if (wasActing && m != null)
        {
            readyAt[m.id] = now + m.cooldown * CooldownScale;
            if (m.IsAttack) LastAttackEnd = now;
        }
        PendingFollowUpId = null;
        Enter(broken ? EnemyBrainState.Broken : EnemyBrainState.Staggered, now, Math.Max(0f, seconds));
        tr = new BrainTransition { from = from, to = State, move = wasActing ? m : null, interrupted = wasActing };
        return true;
    }

    /// <summary>
    /// Durus hamlesi (gard, Kanli Kabul) etkin evresini erken bitirir: toparlanmaya gecer. Yalniz saldiri OLMAYAN hamlede
    /// (saldirinin etkin evresi kisaltilamaz; vurus penceresi veridir).
    /// </summary>
    public bool FinishActiveEarly(float now, out BrainTransition tr)
    {
        tr = default(BrainTransition);
        if (State != EnemyBrainState.Commit || Move == null || Move.IsAttack) return false;
        EnemyBrainState from = State;
        Enter(EnemyBrainState.Recover, now, Move.recovery);
        tr = new BrainTransition { from = from, to = State, move = Move, interrupted = false };
        return true;
    }

    public void Kill(float now)
    {
        Move = null;
        Enter(EnemyBrainState.Dead, now, 0f);
    }

    private void Enter(EnemyBrainState s, float now, float duration)
    {
        feintAt = -1f; // her gecis sahte ani temizler (Begin yeni hamleninkini ardindan yazar)
        State = s;
        StateStart = now;
        StateEnd = now + duration;
        if (s == EnemyBrainState.Observe || s == EnemyBrainState.Position || s == EnemyBrainState.Staggered || s == EnemyBrainState.Broken)
            Move = null;
    }
}

/// <summary>
/// Savas Direktoru'nun tehdit butcesi (belge 10.3). Ayni anda hazirlanan/etkin saldirilarin toplam maliyeti
/// kapasiteyi asamaz; saldiri degil hamleler (maliyet 0) serbesttir. Rezervasyon hazirlik basinda alinir,
/// hamle bitince (ya da kesilince) birakilir; unutulan kiralar suresi dolunca duser.
/// Boylece dusmanlar tek tek sira bekleyip dayak yemez, ama ekrani ayni anda kacinilmaz saldiriyla da kaplamaz.
/// </summary>
public sealed class ThreatBudget
{
    private sealed class Lease
    {
        public int ownerId;
        public int cost;
        public float expiresAt;
        /// <summary>Oncelikli ya da zorunlu kira (saldirgan yeri kuralina tabi degil).</summary>
        public bool exempt;
        // V3 P7 karmasiklik ozeti: sinif ve oyuncuya gore yon.
        public ThreatShape shape;
        public bool hasAngle;
        public float angle;
    }

    private readonly List<Lease> leases = new List<Lease>();

    /// <summary>Normal oda icin ornek 3.</summary>
    public int Capacity = 3;
    /// <summary>Ayni anda saldiran dusman sayisi siniri (karsilik firsati korunur).</summary>
    public int MaxAttackers = 2;
    /// <summary>
    /// Perk azaltmasindan (O26) onceki sinir; MaxAttackers'tan buyukse azaltma surer. Azaltma butcedeki dusmanlari kalici
    /// olarak saldirisiz birakamaz: butun yerler muaf saldirganlarla (boss, uzak) doluyken StarvationSeconds bekleyen
    /// dusman icin bu sinir gecerlidir.
    /// </summary>
    public int BaseMaxAttackers;
    /// <summary>Art arda iki agir/alan saldirisi arasinda en az bu kadar sn (ust uste agir yagmuru olmasin).</summary>
    public float HeavyGapSeconds = 0.6f;

    private float lastHeavyGrantedAt = float.NegativeInfinity;

    // Adil sira: saldirmak isteyip reddedilenler bekleme sirasina girer; bos yer en uzun bekleyene verilir.
    // Siranin basi bos kapasiteyi kilitlemez: hamlesi bos kapasiteye sigmayan bekleyen, arkasindaki sigan bekleyenlerin
    // sirasini almaz. Ama StarvationSeconds'tan uzun bekleyen pahali hamle icin kapasite AYRILIR (sonradan gelenler o payi
    // kullanamaz); boylece kiralar bittikce pahali hamle de sonunda sigar. Iki yonde de kalici aclik yok.
    private sealed class Waiter
    {
        public float since;
        public float lastSeen;
        public int cost;
        /// <summary>Sirali (Queued) istek: saldirgan yeri kuralina tabi (oncelikli bekleyen yer istemez).</summary>
        public bool queued;
    }
    private readonly Dictionary<int, Waiter> waiting = new Dictionary<int, Waiter>();
    private readonly List<int> staleScratch = new List<int>();
    /// <summary>Bu kadar sn istek yinelemeyen dusman siradan duser (oldu, sersemledi, vazgecti).</summary>
    public float WaiterStaleSeconds = 1f;
    /// <summary>Bu kadar sn bekleyen (sigmayan) hamle icin kapasite ayrilir; sonradan gelenler o payi kullanamaz.</summary>
    public float StarvationSeconds = 2.5f;

    private int SlotLimit(int ownerId, float now)
    {
        if (BaseMaxAttackers <= MaxAttackers) return MaxAttackers;
        Waiter me;
        if (!waiting.TryGetValue(ownerId, out me) || now - me.lastSeen > WaiterStaleSeconds || now - me.since < StarvationSeconds)
            return MaxAttackers;
        for (int i = 0; i < leases.Count; i++)
            if (leases[i].ownerId != ownerId && !leases[i].exempt) return MaxAttackers;
        return BaseMaxAttackers;
    }

    private bool IsTurnOf(int ownerId, int cost, float now, int freeSlots, int freeCapacity)
    {
        staleScratch.Clear();
        foreach (var kv in waiting) if (now - kv.Value.lastSeen > WaiterStaleSeconds) staleScratch.Add(kv.Key);
        for (int i = 0; i < staleScratch.Count; i++) waiting.Remove(staleScratch[i]);

        Waiter me;
        if (!waiting.TryGetValue(ownerId, out me)) { me = new Waiter { since = now }; waiting[ownerId] = me; }
        me.lastSeen = now;
        me.cost = cost;
        me.queued = true;
        return TurnAllows(ownerId, me.since, cost, now, freeSlots, freeCapacity);
    }

    /// <summary>
    /// Sira kurali (yan etkisiz). Onde olup bos kapasiteye sigan bekleyenler sira sayilir; sigmayanlar sayilmaz.
    /// Onde bekleyen en eski ac (StarvationSeconds asmis, kapasiteye prensipte sigan) hamle varsa onun maliyeti ve bir
    /// saldirgan yeri ayrilir.
    /// </summary>
    private bool TurnAllows(int ownerId, float mySince, int myCost, float now, int freeSlots, int freeCapacity)
    {
        if (freeSlots <= 0 || myCost > freeCapacity) return false;
        int ahead = 0;
        Waiter starving = null;
        foreach (var kv in waiting)
        {
            if (kv.Key == ownerId || now - kv.Value.lastSeen > WaiterStaleSeconds) continue;
            Waiter w = kv.Value;
            bool isAhead = w.since < mySince || (w.since == mySince && kv.Key < ownerId);
            if (!isAhead) continue;
            if (w.cost <= freeCapacity) ahead++;
            else if (now - w.since >= StarvationSeconds && w.cost <= Capacity && (starving == null || w.since < starving.since))
                starving = w;
        }
        if (starving != null)
        {
            // Ac bekleyenin payi ayrilir: bu istek ancak onun payindan sonra kalan yere sigarsa ve bir yer bos kalirsa.
            if (myCost + starving.cost > freeCapacity) return false;
            freeSlots -= 1;
            if (freeSlots <= 0) return false;
        }
        return ahead < freeSlots;
    }

    public int Used(float now)
    {
        Prune(now);
        int u = 0;
        for (int i = 0; i < leases.Count; i++) u += leases[i].cost;
        return u;
    }

    public int Available(float now) { return Math.Max(0, Capacity - Used(now)); }

    public int Attackers(float now)
    {
        Prune(now);
        return leases.Count;
    }

    public bool Holds(int ownerId)
    {
        for (int i = 0; i < leases.Count; i++) if (leases[i].ownerId == ownerId) return true;
        return false;
    }

    /// <summary>
    /// cost 0 her zaman kabul edilir ve kira yazmaz. exempt: zorunlu kira (butceyi tuketir ama reddedilmez; V3'te yalniz
    /// baslamis durdurulamaz olaylar). Eski maliyet 2 ve ustu agir aralik kuralina girer.
    /// </summary>
    public bool TryReserve(int ownerId, int cost, float duration, float now, bool exempt = false)
    {
        return TryReserve(ownerId, ThreatRequest.Legacy(cost, duration, exempt), now);
    }

    /// <summary>
    /// V3 P7 kira: maliyet karmasikliktan (ThreatComplexity), kapasiteyle kirpilir (bos butceye her tek tehdit sigar: sifir
    /// saldirgan yok). Queued sira + saldirgan yeri + agir aralik + kapasite; Priority yalniz kapasite (ac bekleyenin payi
    /// ayrilir, reddedilen oncelikli istek de sirada sayilir); Mandatory her zaman.
    /// </summary>
    public bool TryReserve(int ownerId, ThreatRequest q, float now)
    {
        if (q.cost <= 0) return true;
        Prune(now);
        Release(ownerId);
        int cost = FitCost(q.cost);
        if (q.mode == ThreatLeaseMode.Queued)
        {
            if (!IsTurnOf(ownerId, cost, now, SlotLimit(ownerId, now) - leases.Count, Capacity - Used(now))) return false;
            if (q.heavy && now - lastHeavyGrantedAt < HeavyGapSeconds) return false;
        }
        else if (q.mode == ThreatLeaseMode.Priority && !PriorityFits(ownerId, cost, now))
        {
            Touch(ownerId, cost, now); // bekleyen oncelikli istek de aclik kuralina girer
            return false;
        }
        waiting.Remove(ownerId);
        leases.Add(new Lease
        {
            ownerId = ownerId, cost = cost, expiresAt = now + Math.Max(0.1f, q.duration), exempt = q.mode != ThreatLeaseMode.Queued,
            shape = q.shape, hasAngle = q.hasAngle, angle = q.angle
        });
        if (q.heavy) lastHeavyGrantedAt = now;
        return true;
    }

    /// <summary>Maliyet kapasiteyle kirpilir: kapasiteden pahali tehdit bos butceyi bekleyip yine de sigar.</summary>
    private int FitCost(int cost) { return Math.Min(cost, Math.Max(1, Capacity)); }

    private void Touch(int ownerId, int cost, float now)
    {
        Waiter me;
        if (!waiting.TryGetValue(ownerId, out me) || now - me.lastSeen > WaiterStaleSeconds) { me = new Waiter { since = now }; waiting[ownerId] = me; }
        me.lastSeen = now;
        me.cost = cost;
        me.queued = false;
    }

    /// <summary>
    /// Oncelikli istek simdi sigar mi: baskalarinin kullanimi + en eski ac bekleyenin (sigabilen) payi. Ac bekleyen sirali
    /// (Queued) ise bir saldirgan yeri de ayrilir: oncelikli kiralar da yer kaplar (leases.Count) ve ust uste binen menzilli
    /// kiralar yakin dovuscuyu sonsuza dek bekletemez (tasarim 6.2 "surekli sirada kalan dusman yok").
    /// </summary>
    private bool PriorityFits(int ownerId, int cost, float now)
    {
        int usedByOthers = 0;
        for (int i = 0; i < leases.Count; i++) if (leases[i].ownerId != ownerId) usedByOthers += leases[i].cost;
        int free = Capacity - usedByOthers;
        if (cost > free) return false;
        Waiter starving = null;
        int starvingId = 0;
        foreach (var kv in waiting)
        {
            if (kv.Key == ownerId || now - kv.Value.lastSeen > WaiterStaleSeconds) continue;
            Waiter w = kv.Value;
            if (now - w.since >= StarvationSeconds && w.cost <= Capacity && (starving == null || w.since < starving.since))
            {
                starving = w;
                starvingId = kv.Key;
            }
        }
        if (starving == null) return true;
        if (cost + starving.cost > free) return false;
        if (!starving.queued) return true;
        // Bu kira verilirse ac sirali bekleyene bir saldirgan yeri kalmali (kendi yer siniriyla; kendi eski kirasi sayilmaz).
        int held = 0;
        for (int i = 0; i < leases.Count; i++) if (leases[i].ownerId != ownerId && leases[i].ownerId != starvingId) held++;
        return held + 1 < SlotLimit(starvingId, now);
    }

    /// <summary>
    /// Yan etkisiz soru: bu dusman simdi rezervasyon alabilir mi? Bekleme sirasina YAZMAZ (pozisyon karari icin);
    /// sira kurali TryReserve ile aynidir (daha once bekleyen onceliklidir).
    /// </summary>
    public bool CanReserve(int ownerId, int cost, float now, bool exempt = false)
    {
        return CanReserve(ownerId, ThreatRequest.Legacy(cost, 1f, exempt), now);
    }

    public bool CanReserve(int ownerId, ThreatRequest q, float now)
    {
        if (q.cost <= 0 || q.mode == ThreatLeaseMode.Mandatory) return true;
        Prune(now);
        int cost = FitCost(q.cost);
        if (q.mode == ThreatLeaseMode.Priority) return PriorityFits(ownerId, cost, now);
        int others = 0;
        int usedByOthers = 0;
        for (int i = 0; i < leases.Count; i++)
        {
            if (leases[i].ownerId == ownerId) continue;
            others++;
            usedByOthers += leases[i].cost;
        }
        if (q.heavy && now - lastHeavyGrantedAt < HeavyGapSeconds) return false;

        Waiter me;
        float mySince = waiting.TryGetValue(ownerId, out me) ? me.since : now;
        return TurnAllows(ownerId, mySince, cost, now, SlotLimit(ownerId, now) - others, Capacity - usedByOthers);
    }

    /// <summary>
    /// Zincir devami: bu dusman zaten kira tutuyorsa (ayni sira) kirayi yeni maliyet ve sureyle gunceller; sira beklemez
    /// ama kapasite ve agir aralik kurali yine gecerlidir. Kira yoksa false (cagiran TryReserve dener).
    /// </summary>
    public bool TryExtend(int ownerId, int cost, float duration, float now)
    {
        return TryExtend(ownerId, ThreatRequest.Legacy(cost, duration, false), now);
    }

    public bool TryExtend(int ownerId, ThreatRequest q, float now)
    {
        Prune(now);
        Lease mine = null;
        int usedByOthers = 0;
        for (int i = 0; i < leases.Count; i++)
        {
            if (leases[i].ownerId == ownerId) mine = leases[i];
            else usedByOthers += leases[i].cost;
        }
        if (mine == null) return false;
        if (q.cost <= 0) { Release(ownerId); return true; }
        int cost = FitCost(q.cost);
        if (usedByOthers + cost > Capacity && q.mode != ThreatLeaseMode.Mandatory) return false;
        bool wasHeavy = ThreatComplexity.IsHeavyClass(mine.shape);
        if (q.heavy && !wasHeavy && now - lastHeavyGrantedAt < HeavyGapSeconds && q.mode == ThreatLeaseMode.Queued) return false;
        if (q.heavy && !wasHeavy) lastHeavyGrantedAt = now;
        mine.cost = cost;
        mine.expiresAt = now + Math.Max(0.1f, q.duration);
        mine.shape = q.shape;
        mine.hasAngle = q.hasAngle;
        mine.angle = q.angle;
        return true;
    }

    /// <summary>Suren kiralarin karmasiklik ozeti (CombatDirector maliyet hesabi).</summary>
    public void ActiveLeases(float now, List<ThreatLeaseView> into)
    {
        into.Clear();
        Prune(now);
        for (int i = 0; i < leases.Count; i++)
            into.Add(new ThreatLeaseView { ownerId = leases[i].ownerId, shape = leases[i].shape, hasAngle = leases[i].hasAngle, angle = leases[i].angle });
    }

    /// <summary>Bekleyen (reddedilmis, hala isteyen) dusman sayisi.</summary>
    public int WaitingCount(float now)
    {
        int n = 0;
        foreach (var kv in waiting) if (now - kv.Value.lastSeen <= WaiterStaleSeconds) n++;
        return n;
    }

    public void Release(int ownerId)
    {
        for (int i = leases.Count - 1; i >= 0; i--) if (leases[i].ownerId == ownerId) leases.RemoveAt(i);
    }

    private void Prune(float now)
    {
        for (int i = leases.Count - 1; i >= 0; i--) if (now >= leases[i].expiresAt) leases.RemoveAt(i);
    }

    public void Clear()
    {
        leases.Clear();
        waiting.Clear();
        lastHeavyGrantedAt = float.NegativeInfinity;
    }
}

/// <summary>
/// Gard sayaci (belge 10.4): aktif savunmanin dayanikliligi. Denge (stability) ayri bir kaynaktir ve
/// EnemyDefenseController'da kalir. Gard kirilinca aktif savunma acilir; fiziksel kontrol kaybi sart degildir.
/// </summary>
public sealed class GuardMeter
{
    public float Max { get; private set; }
    public float Value { get; private set; }
    public bool Broken { get; private set; }
    public int BreakCount { get; private set; }

    public float RegenDelay = 1.5f;
    public float RegenPerSecond = 20f;
    public float BrokenSeconds = 1.3f;
    /// <summary>Kirilma sonrasi gard bu oranla geri gelir.</summary>
    public float RecoverTo01 = 1f;

    private float lastHitAt = float.NegativeInfinity;
    private float brokenUntil;
    private float lastTick;

    public GuardMeter(float max)
    {
        Max = Math.Max(0f, max);
        Value = Max;
    }

    /// <summary>Kapasite degisti (elit profili, karsilasma carpani): doluluk orani korunur.</summary>
    public void Resize(float max)
    {
        float fill = Fill01;
        bool had = HasGuard;
        Max = Math.Max(0f, max);
        Value = had ? Max * fill : Max;
    }

    public bool HasGuard { get { return Max > 0f; } }
    public float Fill01 { get { return Max <= 0f ? 0f : Value / Max; } }

    /// <summary>
    /// Gard toparlandiktan sonra bu kadar sn yeniden KIRILAMAZ (belge 12.2: gard kilidi yok). Darbeyi yine emer ama
    /// cok az bir payda kalir. Boss/elit icin anlamli; normal dusmanlarda 0.
    /// </summary>
    public float RebreakLockSeconds = 0f;
    private float rebreakLockUntil = float.NegativeInfinity;

    public bool IsRebreakLocked(float now) { return now < rebreakLockUntil; }

    /// <summary>Gardin emdigi darbe. Kirildiysa true.</summary>
    public bool Absorb(float guardDamage, float now)
    {
        if (!HasGuard || guardDamage <= 0f) return false;
        Tick(now);
        if (Broken) return false;
        lastHitAt = now;
        float floor = IsRebreakLocked(now) ? Max * 0.05f : 0f;
        Value = Math.Max(floor, Value - guardDamage);
        if (Value > 0f) return false;
        Broken = true;
        BreakCount++;
        brokenUntil = now + BrokenSeconds;
        return true;
    }

    /// <summary>Zorla kirma (ezici carpisma, Vurgu). Yeniden kirma kilidi suruyorsa false.</summary>
    public bool Break(float now)
    {
        if (!HasGuard) return false;
        Tick(now);
        if (Broken || IsRebreakLocked(now)) return false;
        Value = 0f;
        Broken = true;
        BreakCount++;
        brokenUntil = now + BrokenSeconds;
        lastHitAt = now;
        return true;
    }

    /// <summary>Yenilenme hizini dis etkiler yavaslatabilir (Tahakkum: 0..1 carpan).</summary>
    public float RegenMultiplier = 1f;

    public void Tick(float now)
    {
        float dt = now - lastTick;
        lastTick = now;
        if (!HasGuard || dt <= 0f) return;
        if (Broken)
        {
            if (now >= brokenUntil)
            {
                Broken = false;
                Value = Max * Math.Max(0f, Math.Min(1f, RecoverTo01));
                lastHitAt = now;
                rebreakLockUntil = now + Math.Max(0f, RebreakLockSeconds);
            }
            return;
        }
        // Yalniz gecikme dolduktan SONRAKI sure yenilenme sayilir.
        float regenTime = Math.Min(dt, now - (lastHitAt + RegenDelay));
        if (Value < Max && regenTime > 0f)
            Value = Math.Min(Max, Value + RegenPerSecond * Math.Max(0f, RegenMultiplier) * regenTime);
    }
}

/// <summary>
/// Ardisik kirilma siniri (belge 12.2: devamli boss sersemletmesi / gard kilidi yok). Bir denge kirilmasi bittikten sonra
/// MinGapSeconds dolmadan ikinci kirilma olmaz: denge cok az bir payda kalir. Normal dusmanlarda 0 (sinir yok).
/// </summary>
public sealed class BreakLimiter
{
    public float MinGapSeconds;
    private float lastBreakEnd = float.NegativeInfinity;
    private bool breaking;

    public BreakLimiter(float minGapSeconds) { MinGapSeconds = Math.Max(0f, minGapSeconds); }

    public bool CanBreak(float now) { return !breaking && now >= lastBreakEnd + MinGapSeconds; }

    public void NoteBreakStarted() { breaking = true; }

    public void NoteBreakEnded(float now)
    {
        breaking = false;
        lastBreakEnd = now;
    }

    public void Reset()
    {
        breaking = false;
        lastBreakEnd = float.NegativeInfinity;
    }
}

/// <summary>
/// Kacis yollari (belge 10.3): oyuncunun etrafinda dusmanlarin acilari (derece). Sira bekleyen ya da kacis yolunu kapatan
/// dusman, oyuncunun cevresindeki en buyuk boslugu "minGap" altina indiremez; butun kacis yollari asla kapanmaz.
/// </summary>
public static class EscapeLanes
{
    public static float Normalize(float deg)
    {
        deg %= 360f;
        return deg < 0f ? deg + 360f : deg;
    }

    /// <summary>En buyuk acisal bosluk (derece) ve baslangici. Aci yoksa 360.</summary>
    public static float LargestGap(IList<float> angles, out float gapStart)
    {
        gapStart = 0f;
        if (angles == null || angles.Count == 0) return 360f;
        List<float> a = new List<float>(angles.Count);
        for (int i = 0; i < angles.Count; i++) a.Add(Normalize(angles[i]));
        a.Sort();
        float best = -1f;
        for (int i = 0; i < a.Count; i++)
        {
            float from = a[i];
            float to = i + 1 < a.Count ? a[i + 1] : a[0] + 360f;
            float gap = to - from;
            if (gap > best) { best = gap; gapStart = from; }
        }
        return best;
    }

    /// <summary>candidate acisina bir dusman daha gelirse en buyuk bosluk minGap'in altina iner mi?</summary>
    public static bool WouldSeal(IList<float> others, float candidate, float minGap)
    {
        List<float> all = new List<float>(others != null ? others.Count + 1 : 1);
        if (others != null) all.AddRange(others);
        all.Add(candidate);
        float start;
        return all.Count >= 2 && LargestGap(all, out start) < minGap;
    }

    /// <summary>
    /// Bekleme konumu acisi. Bosluk yeterince genisse (>= 2*minGap) ortasina dogru en cok maxStep kadar yurur: o yolu
    /// daraltir ama iki yarisi da minGap'ten buyuk kalir. Degilse yerinde kalir; yerinde kalmak bile yolu kapatiyorsa
    /// sealing = true doner (cagiran geri cekilir).
    /// </summary>
    public static float ChooseHoldAngle(float selfAngle, IList<float> others, float minGap, float maxStep, out bool sealing)
    {
        sealing = false;
        selfAngle = Normalize(selfAngle);
        if (others == null || others.Count == 0) return selfAngle;

        float start;
        float gap = LargestGap(others, out start);
        float target = selfAngle;
        if (gap >= 2f * minGap)
            target = Normalize(start + gap * 0.5f);

        float delta = Normalize(target - selfAngle + 180f) - 180f;
        if (Math.Abs(delta) > maxStep) delta = Math.Sign(delta) * maxStep;
        float result = Normalize(selfAngle + delta);
        sealing = WouldSeal(others, result, minGap);
        return result;
    }
}

/// <summary>
/// Dusman hareket hizi kurali (inceleme 3, madde 9): perk yavaslatmasi (D29 vb.) yalniz KONUMLANMA hareketini etkiler.
/// Saldiri hareketi (hucum, atilma, hamle) hizini taahhut aninda sabitler ve yavaslatmayi hic gormez; boylece oyuncunun
/// sonradan yaptigi bir eylem baslamis saldirinin hizini ve eristigi mesafeyi degistiremez.
/// </summary>
public static class EnemyMoveSpeedRules
{
    public static float Positioning(float baseSpeed, float otherMultiplier, bool slowActive, float slowMultiplier)
    {
        float s = Math.Max(0f, baseSpeed) * Math.Max(0f, otherMultiplier);
        return slowActive ? s * Math.Max(0f, Math.Min(1f, slowMultiplier)) : s;
    }

    /// <summary>Taahhut aninda bir kez cagrilir; donen deger saldiri boyunca kullanilir.</summary>
    public static float AttackCommit(float baseSpeed, float otherMultiplier)
    {
        return Math.Max(0f, baseSpeed) * Math.Max(0f, otherMultiplier);
    }
}

/// <summary>
/// Donusturulen dusmanlarin tepki kurallari (saf; konsol denemesi kontrol eder).
///  - Kacinma (Dasher): eski "%45 olasilikla hasari yut" zari yerine gozlenebilir hamle. Yalniz dusman karar verebilir
///    durumdayken (kendi hazirlik/taahhut/toparlanmasinda degil), oyuncunun saldirisi HAZIRLIKTA iken (henuz inmemis),
///    menzil icinde ve ceza penceresi disinda secilebilir. Bekleme suresi hamle verisinde.
///  - Boss sersemlemesi: senaryolu arada hic, denge kirilmasi ve parry tepkisi her zaman; isabet sendelemesi (kisa) hic;
///    uzun dis sersemleme yalniz araliklarla (devamli kilit yok).
/// </summary>
public static class EnemyReactionRules
{
    public static bool EvadeAllowed(bool selfCanDecide, bool playerAttackWindup, float distance, float maxDistance, bool punishWindow)
    {
        return selfCanDecide && playerAttackWindup && distance <= maxDistance && !punishWindow;
    }

    /// <summary>Bu sureden kisa sersemleme bossta isabet sendelemesidir: uygulanmaz.</summary>
    public const float BossHitStunThreshold = 0.9f;
    /// <summary>Kabul edilen iki uzun dis sersemleme arasi en az (sn).</summary>
    public const float BossLongStunGap = 3f;

    public static bool BossAcceptsStun(bool scriptedPause, bool breakPending, bool parryReaction, float duration, bool longStunGapOpen)
    {
        if (scriptedPause) return false;
        if (breakPending || parryReaction) return true;
        return duration >= BossHitStunThreshold && longStunGapOpen;
    }

    /// <summary>
    /// Govde temasi hasari (Warden gozu donmus kipi; inceleme 5, madde 3): yalniz serbest hareket durumlarinda (gozlem,
    /// konumlanma). Hucum hazirlik/etkin evresinde (hucumun kendi darbesi var), toparlanmada, sendelemede, kirilmada, parry
    /// tepkisinde ve olurken hic. Temas zamanlayicisi yalniz bu kural gecince ilerler.
    /// </summary>
    public static bool BodyContactAllowed(bool berserk, bool dying, EnemyBrainState state, bool chargeActive, bool parryReaction)
    {
        if (!berserk || dying || chargeActive || parryReaction) return false;
        return state == EnemyBrainState.Observe || state == EnemyBrainState.Position;
    }
}

/// <summary>
/// Kare basina tek donus butcesi (inceleme 5, madde 5): ayni karede bosta donus ve yeni hamlenin ilk izlemesi birlikte
/// calisirsa toplam donus, cagrilardan en hizlisinin bir karelik siniri asmaz; her cagri kendi hiz sinirini da asmaz.
/// </summary>
public static class AimTurnBudget
{
    /// <summary>Bu cagrinin donebilecegi derece: kendi siniri (hiz x dt) eksi bu karede zaten donulen.</summary>
    public static float Allowed(float degreesPerSecond, float dt, float usedThisFrame)
    {
        float own = Math.Max(0f, degreesPerSecond) * Math.Max(0f, dt);
        return Math.Max(0f, own - Math.Max(0f, usedThisFrame));
    }
}

/// <summary>
/// Kare hizindan bagimsiz temas: bu karede katedilen parca (onceki -> simdiki konum) ile noktanin uzakligi. Hizli bir govde
/// atilmasi buyuk kare adiminda hedefin ustunden atlamaz.
/// </summary>
public static class SweepContact
{
    public static float PointSegmentDistance(float px, float py, float ax, float ay, float bx, float by)
    {
        float abx = bx - ax, aby = by - ay;
        float len = abx * abx + aby * aby;
        float t = len <= 1e-8f ? 0f : ((px - ax) * abx + (py - ay) * aby) / len;
        t = t < 0f ? 0f : (t > 1f ? 1f : t);
        float cx = ax + abx * t - px, cy = ay + aby * t - py;
        return (float)Math.Sqrt(cx * cx + cy * cy);
    }
}

/// <summary>
/// Zorunlu hamle dizisinin son kullanma saati (inceleme 5, madde 6): toplam dizi suresini degil, yalniz SIRADAKI adimin
/// baslayamadigi sureyi olcer. Her adim basladiginda ve bittiginde yenilenir; uzun kombo bitiricisini kaybetmez.
/// </summary>
public sealed class ForcedSequenceClock
{
    public float maxWait = 3f;
    private float deadline = float.NegativeInfinity;

    public void Touch(float now) { deadline = now + Math.Max(0f, maxWait); }
    public bool Expired(float now) { return now > deadline; }
    public void Clear() { deadline = float.NegativeInfinity; }
}

/// <summary>
/// Deadeye Yanki Cizgisi (inceleme 5, madde 11): cizgi yalniz yeniden atis istegi KABUL edildiyse tuketilir. Kendi hamlesinin
/// hazirlik/taahhudunde, sendeleme/kirilmada ya da baska bir zorunlu hamle beklerken istek reddedilir; cizgi yerinde kalir
/// ve oyuncu hala ustundeyse sonraki karede yeniden sorar.
/// </summary>
public static class EchoLineRules
{
    public static bool AcceptRefire(bool dying, bool hasMechanic, EnemyBrainState state, bool otherQueued)
    {
        if (dying || !hasMechanic || otherQueued) return false;
        return state == EnemyBrainState.Observe || state == EnemyBrainState.Position || state == EnemyBrainState.Recover;
    }
}

/// <summary>
/// Cagri siniri (WardenLinker muhafiz cagrisi): canli cagrilmis muhafiz sayisi cagiran basina ve oda basina sinirli.
/// Sinir 0 ya da alti = sinirsiz degil, hic cagri yok.
/// </summary>
public static class SummonCapRules
{
    public static bool Allows(int liveFromThisSummoner, int liveInRoom, int maxPerSummoner, int maxPerRoom)
    {
        return liveFromThisSummoner < maxPerSummoner && liveInRoom < maxPerRoom;
    }
}
