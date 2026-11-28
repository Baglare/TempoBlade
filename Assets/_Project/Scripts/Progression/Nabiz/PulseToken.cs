using UnityEngine;

/// <summary>Nabiz halkasi tokenlari. Kayitta ADIYLA saklanir; adlari degistirme, yenileri sona ekle.</summary>
public enum PulseTokenId
{
    Es = 0,
    Kivilcim = 1,
    Yarik = 2,
    Patlama = 3,
    Kanatma = 4,
    Yanki = 5,
    Aclik = 6,
    // Insan Kalbi tokenlari
    Nefes = 7,
    Durus = 8,
    Okuma = 9,
    Sogukkanlilik = 10
}

/// <summary>Iki kalp: Iblis halkasi (SaveData.pulseRing) ve Insan halkasi (SaveData.humanRing).</summary>
public enum PulseHeart
{
    Demon = 0,
    Human = 1
}

/// <summary>Bir tokenin hangi kalpte kullanilabildigi. Both = iki kalbin de listesine acilir.</summary>
public enum PulseHeartAffinity
{
    Demon = 0,
    Human = 1,
    Both = 2
}

/// <summary>Kalbin o anki durumu: Dormant = uyumamis (etkisiz), Active = calisir, Sealed = muhurlu (ilerlemez, ates etmez).</summary>
public enum PulseHeartStatus
{
    Dormant = 0,
    Active = 1,
    Sealed = 2
}

/// <summary>
/// Token gorunum/aciklama erisimi. Veri PulseTokenLibrarySO'dan gelir (asset yoksa kod varsayilanlari).
/// </summary>
public static class PulseTokens
{
    public static readonly PulseTokenId[] All =
    {
        PulseTokenId.Es, PulseTokenId.Kivilcim, PulseTokenId.Yarik, PulseTokenId.Patlama,
        PulseTokenId.Kanatma, PulseTokenId.Yanki, PulseTokenId.Aclik,
        PulseTokenId.Nefes, PulseTokenId.Durus, PulseTokenId.Okuma, PulseTokenId.Sogukkanlilik
    };

    private static readonly Color EmptyColor = new Color(0.55f, 0.55f, 0.58f, 1f);

    public static string DisplayName(PulseTokenId id)
    {
        if (id == PulseTokenId.Es) return "Es";
        return PulseTokenLibrarySO.Get(id).displayName;
    }

    public static string Description(PulseTokenId id)
    {
        if (id == PulseTokenId.Es) return "Boş adım: bu vuruşta etki yok.";
        return PulseTokenLibrarySO.Get(id).description;
    }

    /// <summary>Cakisma (Vurgu denk gelince) etkisinin metni; Es icin bos.</summary>
    public static string ConflictDescription(PulseTokenId id)
    {
        if (id == PulseTokenId.Es) return string.Empty;
        return PulseTokenLibrarySO.Get(id).conflictDescription;
    }

    public static string Glyph(PulseTokenId id)
    {
        if (id == PulseTokenId.Es) return "–";
        return PulseTokenLibrarySO.Get(id).glyph;
    }

    public static Color GetColor(PulseTokenId id)
    {
        if (id == PulseTokenId.Es) return EmptyColor;
        return PulseTokenLibrarySO.Get(id).color;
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
