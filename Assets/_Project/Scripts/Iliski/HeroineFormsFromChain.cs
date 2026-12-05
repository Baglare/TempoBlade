using System.Collections.Generic;

/// <summary>
/// Entegrasyon (Dalga 3): Heroine'in Dokuz Ay zinciri (3F, HeroineFormChain / HeroineFormChainSO) Egitim Alani'nin
/// (3C) okudugu IHeroineFormChain arayuzune baglanir. Tek kaynak 3F'nin verisidir: ay, cumle ve bekleme oradan gelir; ad ve
/// tur Ayaz'in saydigi kisa adlardir (hamleden turetilir). Dokuzuncu ay acikliktir (Pencere). Saf C#.
/// </summary>
public sealed class HeroineFormsFromChain : IHeroineFormChain
{
    private readonly List<HeroineFormInfo> forms = new List<HeroineFormInfo>();

    public HeroineFormsFromChain(IList<HeroineForm> chain)
    {
        if (chain != null)
            for (int i = 0; i < chain.Count; i++)
            {
                HeroineForm f = chain[i];
                if (f == null) continue;
                Describe(f, out string kind, out string name);
                forms.Add(new HeroineFormInfo
                {
                    month = f.month, name = name, kind = kind, sentence = f.line ?? "",
                    gapSeconds = HeroineFormChain.IntervalFor(f.month),
                });
            }
        forms.Add(new HeroineFormInfo
        {
            month = HeroineFormChain.Months, name = "Açıklık", kind = "aciklik", sentence = HeroineFormChain.WindowLine, gapSeconds = 0f,
        });
    }

    public int Count => forms.Count;
    public HeroineFormInfo Get(int index) => index >= 0 && index < forms.Count ? forms[index] : default;

    /// <summary>Hamleden Ayaz'in kisa adi: yanki ve dort atlayis hamleden once gelir.</summary>
    public static void Describe(HeroineForm f, out string kind, out string name)
    {
        if (f.hasEcho) { kind = "yanki"; name = "Yankı"; return; }
        switch (f.move)
        {
            case "dash": kind = "atilma"; name = "Uzaktan atılma"; return;
            case "leap":
                if (f.strikes > 1) { kind = "dortlu-atlayis"; name = f.strikes == 4 ? "Dört atlayış" : f.strikes + " atlayış"; return; }
                kind = "inis"; name = "Havadan iniş"; return;
            case "shadow_dash": kind = "golge-atilma"; name = "Gölge atılma"; return;
            case "chain": kind = "uclu"; name = "Üçlü zincir"; return;
            case "delayed": kind = "gecikmeli"; name = "Duraklayan vuruş"; return;
            case "ground_slam": kind = "yer-darbesi"; name = "Yer darbesi"; return;
            default: kind = f.move ?? ""; name = f.move ?? ""; return;
        }
    }
}
