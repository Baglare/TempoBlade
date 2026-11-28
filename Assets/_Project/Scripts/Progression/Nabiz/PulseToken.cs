using UnityEngine;

/// <summary>Nabiz halkasi tokenlari. Kayitta ADIYLA saklanir; sirayi degistirmek kaydi bozmaz.</summary>
public enum PulseTokenId
{
    Es = 0,
    Kivilcim = 1,
    Yarik = 2,
    Patlama = 3,
    Kanatma = 4,
    Yanki = 5,
    Aclik = 6
}

/// <summary>Token gorunum/aciklama verisi.</summary>
public static class PulseTokens
{
    public static readonly PulseTokenId[] All =
    {
        PulseTokenId.Es, PulseTokenId.Kivilcim, PulseTokenId.Yarik, PulseTokenId.Patlama,
        PulseTokenId.Kanatma, PulseTokenId.Yanki, PulseTokenId.Aclik
    };

    public static string DisplayName(PulseTokenId id)
    {
        switch (id)
        {
            case PulseTokenId.Kivilcim: return "Kıvılcım";
            case PulseTokenId.Yarik: return "Yarık";
            case PulseTokenId.Patlama: return "Patlama";
            case PulseTokenId.Kanatma: return "Kanatma";
            case PulseTokenId.Yanki: return "Yankı";
            case PulseTokenId.Aclik: return "Açlık";
            default: return "Es";
        }
    }

    public static string Description(PulseTokenId id)
    {
        switch (id)
        {
            case PulseTokenId.Kivilcim: return "Vuruş +4 tempo kazandırır.";
            case PulseTokenId.Yarik: return "Hedefe vuruş hasarının 2,5 katı kadar ek denge hasarı verir.";
            case PulseTokenId.Patlama: return "Hedefin 1,6 birim çevresindeki diğer düşmanlara hasarın %50'sini yayar.";
            case PulseTokenId.Kanatma: return "Hasarın %30'unu 1,5 saniyede 3 darbe olarak işletir.";
            case PulseTokenId.Yanki: return "Vuruş 0,25 saniye sonra %40 hasarla tekrar eder.";
            case PulseTokenId.Aclik: return "Oyuncuyu 2 can iyileştirir.";
            default: return "Boş adım: bu vuruşta etki yok.";
        }
    }

    public static string Glyph(PulseTokenId id)
    {
        switch (id)
        {
            case PulseTokenId.Kivilcim: return "K";
            case PulseTokenId.Yarik: return "Y";
            case PulseTokenId.Patlama: return "P";
            case PulseTokenId.Kanatma: return "Kn";
            case PulseTokenId.Yanki: return "Yk";
            case PulseTokenId.Aclik: return "A";
            default: return "–";
        }
    }

    public static Color GetColor(PulseTokenId id)
    {
        switch (id)
        {
            case PulseTokenId.Kivilcim: return TempoUITheme.Cyan;
            case PulseTokenId.Yarik: return TempoUITheme.Violet;
            case PulseTokenId.Patlama: return TempoUITheme.Crimson;
            case PulseTokenId.Kanatma: return TempoUITheme.Crimson;
            case PulseTokenId.Yanki: return TempoUITheme.VioletSoft;
            case PulseTokenId.Aclik: return TempoUITheme.Crimson;
            default: return new Color(0.55f, 0.55f, 0.58f, 1f);
        }
    }

    /// <summary>Kayit metnini token'a cevirir; bilinmeyen deger Es olur.</summary>
    public static PulseTokenId Parse(string s)
    {
        if (!string.IsNullOrEmpty(s) && System.Enum.TryParse(s, true, out PulseTokenId id)
            && System.Enum.IsDefined(typeof(PulseTokenId), id))
            return id;
        return PulseTokenId.Es;
    }
}
