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
/// Formlarin tek kaynagi: Egitim Alani (3C) ve Heroine faz 3 (3F) ayni veriyi okur: 3F'nin Dokuz Ay zinciri
/// (HeroineFormChain; varlik Resources/Bosses/HeroineFormChain). Varlik Dalga3Kopru ile <see cref="HeroineForms.Source"/>'a
/// atanir; atanmadiysa (saf testler) 3F'nin kod varsayilani.
/// </summary>
public interface IHeroineFormChain
{
    int Count { get; }
    HeroineFormInfo Get(int index);
}

public static class HeroineForms
{
    /// <summary>3F'nin varliktan okunan zinciri (Dalga3Kopru atar). null iken 3F'nin kod varsayilani.</summary>
    public static IHeroineFormChain Source { get; set; }
    public static IHeroineFormChain Current => Source ?? Default;

    public static readonly IHeroineFormChain Default = new HeroineFormsFromChain(HeroineFormChain.Default());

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
