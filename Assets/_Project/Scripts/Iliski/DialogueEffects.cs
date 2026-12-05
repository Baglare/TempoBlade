using System;
using System.Collections.Generic;

/// <summary>
/// Secenek etkilerini uygular (saf). Iyi ya da kotu cevap yoktur: secim NPC'nin kisiligine uyar ya da uymaz (§4).
/// Doner: hemen ardindan oynayacak sahneler ("sonra:altin:x").
/// </summary>
public static class DialogueEffects
{
    public static List<string> Apply(IliskiSaveState all, NpcBondState s, IList<string> effects, int dayIndex)
    {
        var chained = new List<string>();
        if (all == null || s == null || effects == null) return chained;
        foreach (string e in effects)
        {
            if (string.IsNullOrEmpty(e)) continue;
            if (e.StartsWith("bag", StringComparison.Ordinal) && e.Length > 3 && int.TryParse(e.Substring(3), out int amount))
                IliskiRules.AddBond(s, amount);
            else if (e == "romantizm")
                IliskiRules.ChooseRomance(all, s);
            else if (e == "aday")
                all.SetFlag("romantizm-aday:" + s.id); // ilk adim: ikinci soru ("kal" / "geri cekil") ayni sahnede gelir
            else if (e == "dostluk")
            {
                all.flags.Remove("romantizm-aday:" + s.id);
                IliskiRules.ChooseFriendship(s);
            }
            else if (e == "veda")
                IliskiRules.EndRomance(all, s);
            else if (e.StartsWith("kirgin:", StringComparison.Ordinal))
                IliskiRules.StartGrudge(s, e.Substring(7), dayIndex);
            else if (e.StartsWith("gorev:", StringComparison.Ordinal) && int.TryParse(e.Substring(6), out int step))
            {
                if (step > s.questStep)
                {
                    s.questStep = Math.Min(3, step);
                    IliskiRules.AddBond(s, IliskiRules.BondQuestStep);
                    IliskiRules.Remember(s, "gorev" + s.questStep, dayIndex);
                }
            }
            else if (e == "pervaz:cek") IliskiRules.ChooseDoorframe(all, true);
            else if (e == "pervaz:birak") IliskiRules.ChooseDoorframe(all, false);
            else if (e == "ad-yaz") IliskiRules.WriteName(all, dayIndex);
            else if (e.StartsWith("bayrak:", StringComparison.Ordinal)) all.SetFlag(e.Substring(7));
            else if (e.StartsWith("ani:", StringComparison.Ordinal)) IliskiRules.Remember(s, e.Substring(4), dayIndex);
            else if (e.StartsWith("soz:", StringComparison.Ordinal)) { if (!s.promises.Contains(e.Substring(4))) s.promises.Add(e.Substring(4)); }
            else if (e.StartsWith("sonra:", StringComparison.Ordinal)) chained.Add(e.Substring(6));
        }
        return chained;
    }

    /// <summary>Bilinen etki mi (veri denetimi).</summary>
    public static bool Known(string e)
    {
        if (string.IsNullOrEmpty(e)) return false;
        if (e.StartsWith("bag", StringComparison.Ordinal)) return e.Length > 3 && int.TryParse(e.Substring(3), out _);
        if (e == "romantizm" || e == "aday" || e == "dostluk" || e == "veda" || e == "pervaz:cek" || e == "pervaz:birak" || e == "ad-yaz") return true;
        foreach (string p in new[] { "kirgin:", "bayrak:", "ani:", "soz:", "sonra:" })
            if (e.StartsWith(p, StringComparison.Ordinal) && e.Length > p.Length) return true;
        return e.StartsWith("gorev:", StringComparison.Ordinal) && int.TryParse(e.Substring(6), out int s) && s >= 1 && s <= 3;
    }
}

/// <summary>
/// Hikaye olay kancalari: 3A/3F (boss'lar) ve rota akisi bu adlari tetikler, 3C dinler. Bagimlilik tek yonlu: boss kodu
/// yalniz <c>HikayeOlaylari.Raise(HikayeOlaylari.SovalyeYenildi)</c> cagirir.
/// </summary>
public static class HikayeAdlari
{
    /// <summary>Kahramanin adi (kullanici karari 2026-12-05). Heroine o gece bu adi verdi; ebeveynin saniye aninda ilk kez
    /// soylenir (Ebe'nin "Adsiz kayit" gorevi, adim 2). Oyuncu adi bu olaydan once bilmez.</summary>
    public const string Kahraman = "Edge";
}

public static class HikayeOlaylari
{
    /// <summary>Saniye aninda ad soylendi (Ebe "Adsiz kayit" adim 2). arg = ad.</summary>
    public const string AdSoylendi = "ad-soylendi";
    /// <summary>Iblis rotasinda Heroine'in Sovalyesi yenildi (Silahtar "Pervaz" adim 2: Heroine kacabilmisti).</summary>
    public const string SovalyeYenildi = "sovalye-yenildi";
    /// <summary>Insan rotasinda Kralin Komutani muhurlu emir kagidini dusurdu (Lilith "Emir" adim 1).</summary>
    public const string EmirKagidi = "emir-kagidi";
    /// <summary>Heroine faz 3 goruldu (Ayaz "Dokuzuncu" adim 2).</summary>
    public const string HeroineFaz3Goruldu = "heroine-faz3";
    /// <summary>Heroine Pencere'de (aciklikta) olduruldu: Ayaz kirginligi "Sozunu kestin."</summary>
    public const string HeroinePenceredeOldu = "heroine-pencerede-oldu";
    /// <summary>Demon King olduruldu (ikinci secim): Lilith'in agir kirginligi.</summary>
    public const string DemonKingOldu = "demonking-oldu";
    /// <summary>Heroine olduruldu (ikinci secim): Silahtar'in agir kirginligi.</summary>
    public const string HeroineOldu = "heroine-oldu";
    /// <summary>Boss yenildi (Ozan dizesi). arg = boss anahtari.</summary>
    public const string BossYenildi = "boss-yenildi";
    /// <summary>Son goruldu. arg = IliskiRules.EndingKey(form, secim).</summary>
    public const string SonGoruldu = "son-goruldu";
    /// <summary>Annenin Kilici getirildi (Silahtar barisma istegi).</summary>
    public const string AnneninKilici = "annenin-kilici";

    public static event Action<string, string> OnEvent;

    public static void Raise(string id, string arg = "")
    {
        if (string.IsNullOrEmpty(id)) return;
        OnEvent?.Invoke(id, arg ?? "");
    }
}
