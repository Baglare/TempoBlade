using System.Collections.Generic;

// Capraz Nabiz (belge 5.3) saf kurallari. Unity bagimsiz: jeton kimligi int olarak gelir (PulseTokenId degerleri).

/// <summary>Nabiz jetonunun etki ailesi (Capraz Nabiz uyumluluk tablosunun anahtari).</summary>
public enum PulseFamily
{
    None = 0,
    /// <summary>Saldiri: Yarik, Patlama, Kanatma, Yanki (Iblis).</summary>
    Attack = 1,
    /// <summary>Savunma: Durus, Okuma (Insan).</summary>
    Defence = 2,
    /// <summary>Iyilesme: Aclik (Iblis), Nefes (Insan).</summary>
    Healing = 3,
    /// <summary>Tempo: Kivilcim (Iblis), Sogukkanlilik (Insan).</summary>
    Tempo = 4,
}

/// <summary>Capraz Nabzin kucuk ortak etkisi.</summary>
public enum CrossPulseEffect
{
    None = 0,
    /// <summary>Sarsinti: Iblis jetonunun hedefine kucuk ikincil denge darbesi.</summary>
    Sarsinti = 1,
    /// <summary>Kabuk: kisa sureli kucuk hasar azaltma.</summary>
    Kabuk = 2,
    /// <summary>Sukunet: Tempo dususu kisa sure durur (Tempo vermez).</summary>
    Sukunet = 3,
    /// <summary>Kan Bagi: oda iyilestirme butcesinden kucuk iyilesme.</summary>
    KanBagi = 4,
}

public static class CrossPulseRules
{
    // PulseTokenId sayilari (PulseToken.cs): Es 0, Kivilcim 1, Yarik 2, Patlama 3, Kanatma 4, Yanki 5, Aclik 6,
    // Nefes 7, Durus 8, Okuma 9, Sogukkanlilik 10. Omurga harness'i bu eslemeyi gercek enum ile denetler.
    public static PulseFamily FamilyOfToken(int tokenId)
    {
        switch (tokenId)
        {
            case 1: return PulseFamily.Tempo;
            case 2: case 3: case 4: case 5: return PulseFamily.Attack;
            case 6: return PulseFamily.Healing;
            case 7: return PulseFamily.Healing;
            case 8: case 9: return PulseFamily.Defence;
            case 10: return PulseFamily.Tempo;
            default: return PulseFamily.None;
        }
    }

    /// <summary>
    /// Uyumluluk tablosu (satir: Insan Kalbi jetonu, sutun: Iblis Kalbi jetonu). Bilincli bos hucreler: iki iyilesme,
    /// iyilesme + Tempo ve iki Tempo (can/Tempo dongusu kurulmasin). Insan Kalbinde saldiri jetonu, Iblis Kalbinde
    /// savunma jetonu yok: o hucreler de bos.
    ///                 Iblis: Saldiri    Iyilesme   Tempo
    ///   Insan Savunma        Sarsinti   Kabuk      Kabuk
    ///   Insan Iyilesme       Kan Bagi   -          -
    ///   Insan Tempo          Sukunet    -          -
    /// </summary>
    public static CrossPulseEffect Resolve(PulseFamily human, PulseFamily demon)
    {
        switch (human)
        {
            case PulseFamily.Defence:
                if (demon == PulseFamily.Attack) return CrossPulseEffect.Sarsinti;
                if (demon == PulseFamily.Healing || demon == PulseFamily.Tempo) return CrossPulseEffect.Kabuk;
                return CrossPulseEffect.None;
            case PulseFamily.Healing:
                return demon == PulseFamily.Attack ? CrossPulseEffect.KanBagi : CrossPulseEffect.None;
            case PulseFamily.Tempo:
                return demon == PulseFamily.Attack ? CrossPulseEffect.Sukunet : CrossPulseEffect.None;
            default:
                return CrossPulseEffect.None;
        }
    }

    public static string NameOf(CrossPulseEffect e)
    {
        switch (e)
        {
            case CrossPulseEffect.Sarsinti: return "Sarsıntı";
            case CrossPulseEffect.Kabuk: return "Kabuk";
            case CrossPulseEffect.Sukunet: return "Sükûnet";
            case CrossPulseEffect.KanBagi: return "Kan Bağı";
            default: return string.Empty;
        }
    }

    public static string DescriptionOf(CrossPulseEffect e)
    {
        switch (e)
        {
            case CrossPulseEffect.Sarsinti: return "İblis jetonunun hedefi küçük bir denge darbesi alır.";
            case CrossPulseEffect.Kabuk: return "Kısa süre aldığın hasar biraz azalır.";
            case CrossPulseEffect.Sukunet: return "Tempo düşüşü kısa süre durur.";
            case CrossPulseEffect.KanBagi: return "Biraz iyileşirsin (odanın ortak iyileşme payından).";
            default: return string.Empty;
        }
    }
}

/// <summary>
/// Capraz Nabiz durumu. Iki kalp de erisilebilirken (baskin + muhru acilmis ikincil) bir kalbin DOGAL tetiklemesi
/// kaydedilir; diger kalbin farkli bir koku olan tetiklemesi "window" sn icindeyse ve aileleri uyumluysa bir etki dogar.
/// Sinirlar: ayni kok iki kez kullanilamaz (tehdit ya da saldiri basina bir), etki sonrasi iki taraf da silinir (zincir
/// yok), etkiler arasi "cooldown" sn. Rezonans (C16/C18) pencereyi ve gucu biraz arttirir. Etkiler ikincildir (olgu yok).
/// </summary>
public sealed class CrossPulseTracker
{
    public float window = 1.2f;
    public float cooldown = 6f;
    public float resonanceWindowBonus = 0.4f;
    public float resonancePower = 1.25f;

    private struct Fire { public bool set; public int token; public long root; public float time; }
    private Fire human, demon;
    private float lastEffect = float.NegativeInfinity;
    private readonly HashSet<long> usedRoots = new HashSet<long>();

    public float LastEffectTime { get { return lastEffect; } }

    /// <summary>
    /// Bir kalbin dogal tetiklemesi. bothHearts: iki kalp de etkin (muhurlu degil). Etki dogduysa etkiyi ve gucunu verir.
    /// </summary>
    public CrossPulseEffect OnFire(bool humanHeart, int token, long root, float now, bool bothHearts, bool resonance, out float power)
    {
        CrossPulseEffect e = Match(humanHeart, token, root, now, bothHearts, resonance, out power);
        if (e != CrossPulseEffect.None) Consume(now);
        return e;
    }

    /// <summary>
    /// Iki adimli kullanim (inceleme 5, madde 15): tetiklemeyi kaydeder ve eslesen etkiyi DONDURUR ama eslesmeyi tuketmez.
    /// Etki gercekten uygulandiysa cagiran Consume cagirir (kokler kullanilir, bekleme baslar). Uygulanamadiysa (Sarsinti'nin
    /// gecerli hedefi yok) eslesme tuketilmez ve bekleme baslamaz.
    /// </summary>
    public CrossPulseEffect Match(bool humanHeart, int token, long root, float now, bool bothHearts, bool resonance, out float power)
    {
        power = 1f;
        if (!bothHearts)
        {
            human.set = false;
            demon.set = false;
            return CrossPulseEffect.None;
        }
        Fire f = new Fire { set = true, token = token, root = root, time = now };
        if (humanHeart) human = f; else demon = f;

        Fire other = humanHeart ? demon : human;
        if (!other.set) return CrossPulseEffect.None;
        float w = window + (resonance ? resonanceWindowBonus : 0f);
        if (now - other.time > w) return CrossPulseEffect.None;
        if (root == 0 || other.root == 0 || root == other.root) return CrossPulseEffect.None;
        if (usedRoots.Contains(root) || usedRoots.Contains(other.root)) return CrossPulseEffect.None;
        if (now - lastEffect < cooldown) return CrossPulseEffect.None;

        CrossPulseEffect e = CrossPulseRules.Resolve(
            CrossPulseRules.FamilyOfToken(human.token), CrossPulseRules.FamilyOfToken(demon.token));
        if (e == CrossPulseEffect.None) return CrossPulseEffect.None;
        power = resonance ? resonancePower : 1f;
        return e;
    }

    /// <summary>Son Match'in eslesmesini tuketir: iki kok kullanilmis sayilir, iki taraf silinir, bekleme baslar.</summary>
    public void Consume(float now)
    {
        if (!human.set || !demon.set) return;
        if (usedRoots.Count > 256) usedRoots.Clear();
        usedRoots.Add(human.root);
        usedRoots.Add(demon.root);
        lastEffect = now;
        human.set = false;
        demon.set = false;
    }

    /// <summary>
    /// Sarsinti yalniz Iblis jetonunun KENDI canli hedefine (inceleme 5, madde 15): hedef yoksa ya da olduyse baska bir
    /// dusmana gecmez; etki uygulanmaz.
    /// </summary>
    public static bool SarsintiTargetValid(bool hasTarget, bool targetDying)
    {
        return hasTarget && !targetDying;
    }

    public void Reset()
    {
        human.set = false;
        demon.set = false;
        lastEffect = float.NegativeInfinity;
        usedRoots.Clear();
    }
}
