using System.Collections.Generic;

/// <summary>Bir halka adiminin sonucu: hangi yuva, hangi token, dinleniyor muydu (dinleniyorsa etki yok).</summary>
public struct PulseStep
{
    public int slot;
    public PulseTokenId token;
    public bool resting;
    /// <summary>Token gercekten atesledi (Es degil, dinlenmiyor).</summary>
    public bool fired;
    /// <summary>Bu adimla halka bir tam tur tamamladi (en az halka uzunlugu kadar adim; yon degisimi turu kisaltmaz).</summary>
    public bool turnCompleted;
    /// <summary>Bu adimdan once bir Es yuvasi atlandi (Senkop): atlanan yuva sonuc uretmez.</summary>
    public bool skippedRest;
    /// <summary>
    /// Tur, atlanan Es yuvasiyla bu adimin jetonundan ONCE kapandi: adimlanan yuva yeni turun ilk adimidir (tur sayan
    /// perk once turu kapatir, sonra bu adimi yeni tura yazar; inceleme 4, madde 8). turnCompleted da true olur.
    /// </summary>
    public bool lapClosedBeforeStep;
}

/// <summary>Saf C# nabiz halkasi: 3-8 adim, her adimda bir token; ates eden guclu tokenlar bir sure dinlenir.</summary>
public class PulseRing
{
    public const int MinSteps = 3;
    public const int MaxSteps = 8;

    public static readonly PulseTokenId[] DefaultDemonSteps =
        { PulseTokenId.Kivilcim, PulseTokenId.Es, PulseTokenId.Yarik, PulseTokenId.Patlama };
    public static readonly PulseTokenId[] DefaultHumanSteps =
        { PulseTokenId.Nefes, PulseTokenId.Es, PulseTokenId.Durus };

    private readonly List<PulseTokenId> steps = new List<PulseTokenId>();
    private readonly int[] rest = new int[MaxSteps];

    public PulseRing() : this(DefaultDemonSteps) { }

    public PulseRing(IEnumerable<PulseTokenId> initial)
    {
        SetSteps(initial);
    }

    public IReadOnlyList<PulseTokenId> Steps => steps;
    public int Head { get; private set; }

    /// <summary>Yuvanin kalan dinlenme turu (0 = hazir).</summary>
    public int GetRest(int slot) => slot >= 0 && slot < steps.Count ? rest[slot] : 0;

    /// <summary>Head'deki tokeni dondurur, sonra Head'i (sararak) ilerletir. Dinlenmeyi hesaba katmaz.</summary>
    public PulseTokenId Advance()
    {
        PulseTokenId token = steps[Head];
        Head = (Head + 1) % steps.Count;
        return token;
    }

    /// <summary>Adim yonu: +1 ileri (varsayilan), -1 geri (C15 Ters Nabiz).</summary>
    public int Direction { get; private set; } = 1;
    /// <summary>Tamamlanan tur sayaci (Reset/SetSteps sifirlar).</summary>
    public int Laps { get; private set; }
    // Son tam turdan beri adimlanan (ya da atlanan) yuvalar. Tam tur = butun yuvalar ziyaret edildi: ileri yonde eskisiyle
    // ayni an (Head 0'a donus); yon degisimiyle ayni yuvalarda sallanmak turu tamamlamaz.
    private int visitedMask;

    /// <summary>Son tam turdan beri ziyaret edilen farkli yuva sayisi.</summary>
    public int VisitedSinceTurn
    {
        get { int n = 0; for (int i = 0; i < steps.Count; i++) if ((visitedMask & (1 << i)) != 0) n++; return n; }
    }

    private bool Visit(int slot)
    {
        visitedMask |= 1 << slot;
        int full = (1 << steps.Count) - 1;
        if ((visitedMask & full) != full) return false;
        visitedMask = 0;
        Laps++;
        return true;
    }

    /// <summary>Yonu cevirir (Head yerinde kalir; sonraki adim ters yondeki yuvadir).</summary>
    public void Reverse()
    {
        // Ileride Head "atilacak" yuvadir; geri yonde atilacak yuva Head'in bir oncesidir (ayni yuva tekrar atilmaz).
        Head = Wrap(Head - 2 * Direction);
        Direction = -Direction;
    }

    /// <summary>Siradaki adimin yuvasi Es mi (Senkop karari icin).</summary>
    public bool NextIsRest => steps.Count > 0 && steps[Head] == PulseTokenId.Es;

    private int Wrap(int i) => steps.Count > 0 ? ((i % steps.Count) + steps.Count) % steps.Count : 0;

    /// <summary>
    /// Son adimlanan yuva. Adimdan sonra Head, adimlanan yuvanin yon kadar ilerisindedir (Step); bu yuzden adimlanan yuva
    /// "Head - yon"dur: ileri yonde Head'in bir oncesi, geri yonde (C15 Ters Nabiz) bir sonrasi. Adimdan sonra yon cevrilse
    /// de gecerlidir (Reverse, Head'i yeni yonde ayni yuvanin bir ilerisine tasir). Atlanan Es (Senkop) sonuc degistirmez:
    /// Head adimlanan yuvaya gore ilerler. HUD parlamasi bunu kullanir (kaynak kod incelemesi K57).
    /// </summary>
    public static int SteppedSlot(int headAfterStep, int direction, int count)
    {
        if (count <= 0) return 0;
        int back = direction < 0 ? -1 : 1;
        return (((headAfterStep - back) % count) + count) % count;
    }

    /// <summary>
    /// Bir adim ilerler. Dinlenen yuva ates etmez ve dinlenmesi bir tur azalir; ates eden yuva tokenin restSteps kadar dinlenir.
    /// </summary>
    public PulseStep Step() => Step(false);

    /// <summary>skipRest: siradaki yuva Es ise o yuva atlanir ve bir sonraki yuva adimlanir (jeton yuvasi atlanmaz).</summary>
    public PulseStep Step(bool skipRest)
    {
        bool skipped = false;
        bool turn = false;
        bool closedBefore = false;
        if (skipRest && steps[Head] == PulseTokenId.Es && steps.Count > 1)
        {
            closedBefore = Visit(Head); // atlanan Es turu kisaltmaz ama kaybettirmez; kapattiysa jetondan once kapanir
            turn |= closedBefore;
            Head = Wrap(Head + Direction);
            skipped = true;
        }
        int slot = Head;
        PulseTokenId token = steps[slot];
        Head = Wrap(Head + Direction);
        turn |= Visit(slot);

        var result = new PulseStep { slot = slot, token = token, skippedRest = skipped, turnCompleted = turn, lapClosedBeforeStep = closedBefore };
        if (token == PulseTokenId.Es) return result;

        if (rest[slot] > 0)
        {
            rest[slot]--;
            result.resting = true;
            return result;
        }

        result.fired = true;
        rest[slot] = PulseTokenLibrarySO.Get(token).restSteps;
        return result;
    }

    /// <summary>Uzunluk 3..8'e kirpilir; eksik adimlar Es ile doldurulur. Head ve dinlenmeler sifirlanir.</summary>
    public void SetSteps(IEnumerable<PulseTokenId> source)
    {
        steps.Clear();
        if (source != null)
        {
            foreach (PulseTokenId t in source)
            {
                if (steps.Count >= MaxSteps) break;
                steps.Add(t);
            }
        }
        while (steps.Count < MinSteps) steps.Add(PulseTokenId.Es);
        Reset();
    }

    /// <summary>
    /// Yalniz Head ve dinlenmeleri geri yukler; yon bilgisi tasimaz (ileri yon, ziyaret maskesi Head'den turetilir).
    /// Oda gecisi tam durumu asagidaki asiri yuklemeyle tasir.
    /// </summary>
    public void Restore(int head, int[] restState)
    {
        Head = steps.Count > 0 ? ((head % steps.Count) + steps.Count) % steps.Count : 0;
        Direction = 1;
        // Ileri yonde 0..Head-1 yuvalari bu turda ziyaret edilmis sayilir: tur eskisiyle ayni yerde (Head 0'a donus) biter.
        visitedMask = Head > 0 ? (1 << Head) - 1 : 0;
        for (int i = 0; i < MaxSteps; i++)
            rest[i] = restState != null && i < restState.Length && i < steps.Count ? System.Math.Max(0, restState[i]) : 0;
    }

    /// <summary>
    /// Oda gecisi: Head, dinlenmeler, GERCEK ziyaret maskesi, tur sayaci ve YON geri yuklenir (inceleme 4, madde 8;
    /// kaynak kod incelemesi K18). Ters Nabiz (C15) yonu kosu icindeki oda gecislerinde korunur: Head o yondeki "siradaki
    /// yuva" oldugu icin halka gecisten sonra ayni yuvadan, ayni yonde surer. Ters yonde ziyaret edilmemis yuvalar ziyaret
    /// edilmis sayilmaz (Head'den tureyen maske kullanilmaz). direction: negatifse geri, degilse ileri (bilinmeyen deger
    /// ileri sayilir). Yeni kosu bu yuklemeyi yapmaz: halka SetSteps/Reset ile ileri yonde bastan baslar.
    /// </summary>
    public void Restore(int head, int[] restState, int visited, int laps, int direction)
    {
        Restore(head, restState);
        Direction = direction < 0 ? -1 : 1;
        int full = steps.Count > 0 ? (1 << steps.Count) - 1 : 0;
        visitedMask = visited & full;
        if (visitedMask == full) visitedMask = 0; // dolu maske kaydedilmez (tur zaten kapandi)
        Laps = System.Math.Max(0, laps);
    }

    /// <summary>Son tam turdan beri ziyaret edilen yuvalarin maskesi (oda gecisi hafizasi icin).</summary>
    public int VisitedMask => visitedMask;

    public int[] CopyRest()
    {
        var copy = new int[MaxSteps];
        System.Array.Copy(rest, copy, MaxSteps);
        return copy;
    }

    public void Reset()
    {
        Head = 0;
        Direction = 1;
        visitedMask = 0;
        Laps = 0;
        for (int i = 0; i < MaxSteps; i++) rest[i] = 0;
    }
}

/// <summary>
/// V3 P9 Insan Kalbi yuklem tablosu (tasarim 8.3; plan P9). Adim: gercek kacinma (Dash, Perfect Dash), kazanilan Clash
/// (zafer, ezici zafer), Perfect Parry ve normal basarili Parry (onceki kural korunur; tasarim 8.3'teki acik soru icin plan
/// varsayimi). Kanli Kabul, dengeli Clash, Gard (Guarded) ve basarisiz savunma adim uretmez. Eylem basina en cok bir dogal
/// adim: ayni oyuncu eylemi (ayni Parry penceresi, ayni Dash, ayni saldiri) birden cok tehdidi karsilasa da tek adim; farkli
/// eylemler arka arkaya gelse de (eski 0.15 sn kuresel bekleme kalkti) ayri adim. Saf.
/// </summary>
public sealed class HumanHeartGate
{
    private readonly Queue<long> order = new Queue<long>();
    private readonly HashSet<long> used = new HashSet<long>();
    private const int Memory = 64;

    public static bool Advances(CombatFactKind kind)
    {
        switch (kind)
        {
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge:
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.PerfectParry:
            case CombatFactKind.Parry:
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Bu olgu kalbi adimlatir mi: yuklem dogru ve eylem anahtari (oyuncu eyleminin kimligi; bilinmiyorsa 0 = olgunun kendi
    /// koku) daha once adim uretmedi. Adim uretirse anahtar tuketilir.
    /// </summary>
    public bool TryStep(CombatFactKind kind, long actionKey)
    {
        if (!Advances(kind)) return false;
        if (actionKey == 0) return true;
        if (used.Contains(actionKey)) return false;
        used.Add(actionKey);
        order.Enqueue(actionKey);
        while (order.Count > Memory) used.Remove(order.Dequeue());
        return true;
    }

    public void Reset()
    {
        order.Clear();
        used.Clear();
    }
}

/// <summary>
/// Insan Cakismasi hakki (kaynak kod incelemesi K17). Ates eden her insan adimi bir hak acar: pencere icinde baslayan ilk
/// Vurgu saldirisi adimin etkisini Cakisma surumune yukseltir (adim basina bir kez). Saldirinin baslangici Hazirliktir ve
/// oyuncu Dash/Parry ile vazgecebilir; bu yuzden hak saldiri baslarken yalniz AYRILIR (pencere karari basis aninda
/// verilir), saldiri taahhut edilince (AttackStarted olgusu, ayni kok) tuketilir ve etki o anda uygulanir. Taahhutten once
/// biten saldiri (AttackCancelled, ayni kok) ayirmayi birakir: hak tuketilmez, odul ya da etki uretilmez; pencere
/// suruyorsa sonraki Vurgu hakki yine kullanabilir. Taahhut edilen saldiri iskalasa da hak tuketilir (eski kural). Saf.
/// </summary>
public sealed class HumanConflictClaim
{
    // Son ates eden insan adiminin hakki.
    private PulseTokenId token;
    private float until = -1f;
    private bool used = true;
    private int stepSerial;

    // Hakki ayiran Vurgu saldirisi (taahhut bekliyor). Ayni anda en cok bir saldiri.
    private long reservedRoot;
    private PulseTokenId reservedToken;
    private int reservedStep;

    /// <summary>Insan adimi ates etti: yeni hak acilir (onceki adimin kullanilmamis hakki dusmustur).</summary>
    public void OnStepFired(PulseTokenId firedToken, float windowEnd)
    {
        stepSerial++;
        token = firedToken;
        until = windowEnd;
        used = false;
    }

    /// <summary>Es ya da dinlenen yuva: onceki adimin Cakisma hakki tasinmaz.</summary>
    public void OnStepQuiet()
    {
        stepSerial++;
        until = -1f; // baslangic degeriyle ayni: now == 0 aninda da hak acik gorunmez
    }

    /// <summary>Kullanilmamis ve penceresi suren bir hak var mi.</summary>
    public bool Available(float now) { return !used && now <= until; }

    /// <summary>Bir saldiri taahhut bekleyen bir ayirma tutuyor mu.</summary>
    public bool HasReservation { get { return reservedRoot != 0; } }

    /// <summary>
    /// Saldiri basladi. Onceki ayirma duser (o saldiri artik taahhut edemez). rootId 0 degilse (Vurgu saldirisi, Cakisma
    /// uretebilen kalp) ve hak kullanilabilir durumdaysa bu saldiriya ayrilir; hak TUKETILMEZ. Donus: ayrildi.
    /// </summary>
    public bool Reserve(long rootId, float now)
    {
        reservedRoot = 0;
        if (rootId == 0 || !Available(now)) return false;
        reservedRoot = rootId;
        reservedToken = token;
        reservedStep = stepSerial;
        return true;
    }

    /// <summary>
    /// Saldiri taahhut edildi. Ayirma bu koke aitse hak tuketilir ve Cakisma'nin uygulanacagi jeton doner. Hazirlik
    /// sirasinda yeni bir insan adimi geldiyse (Dash+saldiri) ayrilan adimin Cakisma'si yine uygulanir, yeni adimin hakki
    /// oldugu gibi kalir (Cakisma saldiri basinda kesinlesirkenki sonucla ayni).
    /// </summary>
    public bool Commit(long rootId, out PulseTokenId conflictToken)
    {
        conflictToken = reservedToken;
        if (rootId == 0 || rootId != reservedRoot) return false;
        reservedRoot = 0;
        if (reservedStep == stepSerial)
        {
            if (used) return false;
            used = true;
        }
        return true;
    }

    /// <summary>Saldiri taahhutten once bitti: ayirma birakilir, hak tuketilmez. Donus: bu kokun ayirmasi vardi.</summary>
    public bool Cancel(long rootId)
    {
        if (rootId == 0 || rootId != reservedRoot) return false;
        reservedRoot = 0;
        return true;
    }
}
