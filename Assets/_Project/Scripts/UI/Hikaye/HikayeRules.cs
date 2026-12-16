using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

// UI-05 hikaye ekranlarinin saf kurallari (Unity cagrisi yok; Tools/UIHarness ile denenir). Cizim: HikayeKit ve ekranlar.

/// <summary>Konusma seridinin gorunum ailesi. Yalniz bicim secer; puan, kademe ve kirginlik gostermez.</summary>
public enum DiyalogAilesi { Gundelik, Gumus, Altin, Romantik }

/// <summary>Hikaye panelinin sahnesi: ikinci karar, Reddedilen Yari girisi ya da son.</summary>
public enum HikayeSahnesi { Karar, Yansima, Son }

/// <summary>Saniye Ani ve Pencere'de konusan ebeveyn.</summary>
public enum HikayeKisi { Yok, Heroine, DemonKing }

/// <summary>Egitim elmasinin hali: kalici ogrenme ile simdiki form ayri okunur.</summary>
public enum FormElmasi { Bos, Ogrenildi, Simdiki, SimdikiOgrenilmis }

public static class HikayeRules
{
    /// <summary>Romantik secim gorunen adimda once gelir; sonra Altin, Gumus, gundelik.</summary>
    public static DiyalogAilesi Aile(bool gundelik, bool altin, bool romantikSecim)
    {
        if (romantikSecim) return DiyalogAilesi.Romantik;
        if (gundelik) return DiyalogAilesi.Gundelik;
        return altin ? DiyalogAilesi.Altin : DiyalogAilesi.Gumus;
    }

    public static string AileAdi(DiyalogAilesi a)
    {
        switch (a)
        {
            case DiyalogAilesi.Romantik: return "Romantik seçim";
            case DiyalogAilesi.Altin: return "Dönüm noktası";
            case DiyalogAilesi.Gumus: return "Anı";
            default: return "Gündelik";
        }
    }

    public static string Portre(string npc) => "p42_" + npc;

    /// <summary>Dort sonun levhasi. Olay kaynagi RouteFlow'dur; burada yalniz (form, oldurdu mu) -> gorsel.</summary>
    public static string SonLevhasi(bool iblis, bool oldurdu) =>
        iblis ? (oldurdu ? "p46_kimsenin_silahi" : "p46_varis") : (oldurdu ? "p46_kimsenin_cocugu" : "p46_secilmis_yol");

    /// <summary>Ikinci kararda solda gorunen, henuz karsilasilmamis ebeveyn (Insan rotasi once Demon King'i yener).</summary>
    public static HikayeKisi DigerEbeveyn(bool iblis) => iblis ? HikayeKisi.DemonKing : HikayeKisi.Heroine;

    // ---------------------------------------------------------------- Ayaz egitimi

    private static readonly string[] Roma = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX" };
    public static string Roman(int i) => i >= 0 && i < Roma.Length ? Roma[i] : (i + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>Formun savunma ciftinin oyundaki adi (TempoBladeForm sirasi: 0 Karma, 1 Insan, 2 Iblis).</summary>
    public static string Savunma(int form) =>
        form == 1 ? "Parry / Adım" : form == 2 ? "Kanlı Kabul / Gölge Atılması" : "Parry / Dash";

    /// <summary>index: formun sirasi; simdiki: oturumdaki form; ogrenilen: kayittaki kalici sayi (temiz seriden bagimsiz).</summary>
    public static FormElmasi Elmas(int index, int simdiki, int ogrenilen)
    {
        bool known = index < ogrenilen;
        if (index == simdiki) return known ? FormElmasi.SimdikiOgrenilmis : FormElmasi.Simdiki;
        return known ? FormElmasi.Ogrenildi : FormElmasi.Bos;
    }

    // ---------------------------------------------------------------- Olcu ve Vurgu

    /// <summary>"×1,6" (Turkce ondalik; gereksiz sifir yok).</summary>
    public static string Carpan(float v) => "×" + v.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>Vurgunun gercek katkilari; 1 olan carpan ve 0 olan ek yazilmaz.</summary>
    public static string VurguDegerleri(float hasar, float denge, float menzil, float tempo, bool gardKirar)
    {
        var parts = new List<string>();
        if (Math.Abs(hasar - 1f) > 0.001f) parts.Add("Hasar " + Carpan(hasar));
        if (Math.Abs(denge - 1f) > 0.001f) parts.Add("Denge " + Carpan(denge));
        if (gardKirar) parts.Add("Gard kırar");
        if (menzil > 0.001f) parts.Add("Menzil +" + menzil.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ','));
        if (tempo > 0.001f) parts.Add("Tempo +" + tempo.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ','));
        return string.Join(" · ", parts);
    }

    /// <summary>"1 / 2 · Sıradaki eylem Saldırı"; kalip tamamsa siradaki yazilmaz.</summary>
    public static string KalipIlerlemesi(int yapilan, IReadOnlyList<string> eylemler)
    {
        int n = eylemler.Count;
        int k = Math.Max(0, Math.Min(n, yapilan));
        string head = k + " / " + n;
        return k < n ? head + " · Sıradaki eylem " + eylemler[k] : head + " · Tamamlandı";
    }

    /// <summary>Kalibin notalarindan kurulan cumle ("Önce Savuştur, sonra Saldırı.").</summary>
    public static string KalipCumlesi(IReadOnlyList<string> eylemler)
    {
        if (eylemler.Count == 0) return string.Empty;
        var sb = new StringBuilder("Önce ").Append(eylemler[0]);
        for (int i = 1; i < eylemler.Count; i++) sb.Append(", sonra ").Append(eylemler[i]);
        return sb.Append('.').ToString();
    }
}

/// <summary>
/// Kalici hikaye kararinin saf hali: aday secilir, Onayla ayri girdidir, Vazgec ve Esc yalniz adayi dusurur, sonuc tek
/// seferdir. Esc karari hicbir zaman vermez ve ekrani kapatmaz (donus: girdi adayi dusurdu mu).
/// </summary>
public sealed class HikayeKarari
{
    private readonly CommitGuard guard = new CommitGuard(0f);
    private int aday = -1;

    public int Aday => guard.Stage == CommitStage.Candidate ? aday : -1;
    public bool Verildi => guard.Stage == CommitStage.Committed;

    public bool Sec(int index, float now)
    {
        if (index < 0 || !guard.Choose(index.ToString(CultureInfo.InvariantCulture), now)) return false;
        aday = index;
        return true;
    }

    /// <summary>Karar verildiyse secilen dizin, verilmediyse -1. Ikinci cagri hep -1.</summary>
    public int Onayla(float now) =>
        Aday >= 0 && guard.Confirm(aday.ToString(CultureInfo.InvariantCulture), now) ? aday : -1;

    public bool Vazgec()
    {
        if (Aday < 0) return false;
        guard.Cancel();
        aday = -1;
        return true;
    }
}
