/// <summary>Heroine faz 3 "Dokuz Ay" zincirinin bir ayi (yazi-masasi-2 §4.4). Ay 9 saldiri degil aciklik.</summary>
public struct HeroineFormInfo
{
    public int month;
    /// <summary>Kisa ad (Egitim Alani'nda Ayaz bunu sayar).</summary>
    public string name;
    /// <summary>Hamle bicimi anahtari: atilma, inis, ikili, uclu, gecikmeli, genis-yay, yanki, dortlu-atlayis, aciklik.</summary>
    public string kind;
    /// <summary>Heroine'in o aydaki cumlesi (dovuste; egitimde Ayaz soylemez).</summary>
    public string sentence;
    /// <summary>Formlar arasi bekleme (sn): 1,4'ten 0,6'ya iner.</summary>
    public float gapSeconds;
    public bool IsOpening => kind == "aciklik";
}

/// <summary>
/// Formlarin tek kaynagi: Egitim Alani (3C) ve Heroine faz 3 (3F) ayni veriyi okur. 3F kendi varligini kurunca
/// <see cref="HeroineForms.Source"/>'a atar; atanana kadar gecici liste (belgedeki tablo) kullanilir.
/// </summary>
public interface IHeroineFormChain
{
    int Count { get; }
    HeroineFormInfo Get(int index);
}

public static class HeroineForms
{
    /// <summary>3F'nin zinciri (entegrasyonda atanir). null iken gecici liste.</summary>
    public static IHeroineFormChain Source { get; set; }
    public static IHeroineFormChain Current => Source ?? Placeholder;
    public static bool UsingPlaceholder => Source == null;

    public static readonly IHeroineFormChain Placeholder = new PlaceholderChain();

    /// <summary>Saldiri formlari (aciklik haric) sirasiyla; Egitim Alani bunlari ogretir.</summary>
    public static int AttackFormCount(IHeroineFormChain chain)
    {
        if (chain == null) return 0;
        int c = 0;
        for (int i = 0; i < chain.Count; i++) if (!chain.Get(i).IsOpening) c++;
        return c;
    }

    public static HeroineFormInfo AttackForm(IHeroineFormChain chain, int attackIndex)
    {
        int k = 0;
        for (int i = 0; chain != null && i < chain.Count; i++)
        {
            HeroineFormInfo f = chain.Get(i);
            if (f.IsOpening) continue;
            if (k++ == attackIndex) return f;
        }
        return default;
    }

    private sealed class PlaceholderChain : IHeroineFormChain
    {
        private static readonly HeroineFormInfo[] Forms =
        {
            new HeroineFormInfo { month = 1, name = "Uzaktan atılma", kind = "atilma", gapSeconds = 1.4f, sentence = "İlk ay seni bilmiyordum. Yalnız yoruluyordum." },
            new HeroineFormInfo { month = 2, name = "Havadan iniş", kind = "inis", gapSeconds = 1.3f, sentence = "İkinci ay sabahları kılıcımı tutamadım." },
            new HeroineFormInfo { month = 3, name = "Dönen ikili", kind = "ikili", gapSeconds = 1.2f, sentence = "Üçüncü ay kimseye söylemedim. Ona bile." },
            new HeroineFormInfo { month = 4, name = "Üçlü zincir", kind = "uclu", gapSeconds = 1.1f, sentence = "Dördüncü ay kıpırdadın. Savaş masasında güldüm." },
            new HeroineFormInfo { month = 5, name = "Duraklayan vuruş", kind = "gecikmeli", gapSeconds = 1.0f, sentence = "Beşinci ay sana ad aradım... hepsi silah adıydı." },
            new HeroineFormInfo { month = 6, name = "Geniş yay", kind = "genis-yay", gapSeconds = 0.9f, sentence = "Altıncı ay zırhım kapanmadı. Ben de çıkardım." },
            new HeroineFormInfo { month = 7, name = "Yankı", kind = "yanki", gapSeconds = 0.8f, sentence = "Yedinci ay öğrendim: ikisi de seni istiyordu." },
            new HeroineFormInfo { month = 8, name = "Dört atlayış", kind = "dortlu-atlayis", gapSeconds = 0.6f, sentence = "Sekizinci ay... kaçacak yer aradım. Senin için. Senin için!" },
            new HeroineFormInfo { month = 9, name = "Açıklık", kind = "aciklik", gapSeconds = 0f, sentence = "Dokuzuncu ay geldin. Ve ben seni bir kez bile..." },
        };

        public int Count => Forms.Length;
        public HeroineFormInfo Get(int index) { return index >= 0 && index < Forms.Length ? Forms[index] : default; }
    }
}

/// <summary>
/// Egitim Alani oturumu (saf): Ayaz formlari sirayla gosterir; form vurulmadan savunulursa (Parry, Kusursuz Parry, kacis,
/// kazanilan carpisma) bir sonraki acilir; vurulursan ayni form tekrarlar ve temiz seri sifirlanir.
/// </summary>
public class TrainingSession
{
    public int formIndex;
    public int cleanStreak;
    public int formsCleared;
    public readonly int formCount;
    public bool Finished => formIndex >= formCount;

    public TrainingSession(int startForm, int formCount)
    {
        this.formCount = formCount;
        formIndex = System.Math.Max(0, System.Math.Min(formCount, startForm));
    }

    /// <summary>Form savunuldu: ilerler. Yeni form acildiysa (kayitta) true; zaten ogrenilmis formlar da ilerletir.</summary>
    public bool Defended(IliskiSaveState all, int dayIndex)
    {
        if (Finished) return false;
        bool learned = IliskiRules.LearnForm(all, formIndex);
        formIndex++;
        formsCleared++;
        cleanStreak++;
        IliskiRules.NoteCleanStreak(all, cleanStreak, dayIndex);
        return learned;
    }

    /// <summary>Vuruldun: form tekrarlar, temiz seri biter.</summary>
    public void Hit() { cleanStreak = 0; }
}
