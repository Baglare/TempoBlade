using System;
using System.Collections.Generic;
using System.Text;

/// <summary>Muhur dugumunun gorunen durumu (belge 6). Her durumun renkten bagimsiz bir sekil/simge/metin isareti vardir.</summary>
public enum SealNodeState
{
    Owned,
    Purchasable,
    NotEnoughPoints,
    MissingPrerequisite,
    LockedBranch,
    InactiveForm,
    NotLive,
}

/// <summary>
/// Skill tree arayuzunun saf mantigi (Unity bagimsiz; harness'te denetlenir): dugum durumu, Turkce arama katlamasi,
/// tetikleme ozeti ve PlayerPrefs icin kimlik listesi kodlamasi.
/// </summary>
public static class SkillTreeUiText
{
    // ───────────────────────── durum ─────────────────────────

    /// <summary>
    /// Dugum durumu. Duzenleme izni (Hub) burada yok sayilir: salt okunur kipte de "Hub'da alinabilir" gosterilsin diye
    /// kural canEdit=true ile sorulur; satin alma dugmesi ayrica izne bakar.
    /// </summary>
    public static SealNodeState Resolve(SkillTreeRules rules, SkillTreeSaveState s, PerkDef d, SkillFormKind activeForm)
    {
        if (d == null) return SealNodeState.NotLive;
        SkillPerkBook book = s.Book(d.tree);
        if (book != null && book.Has(d.id)) return SealNodeState.Owned;
        if (SkillTreeIds.IsFormTree(d.tree) && SkillTreeIds.FormOfTree(d.tree) != activeForm) return SealNodeState.InactiveForm;
        if (IsBranchLocked(book, d)) return SealNodeState.LockedBranch;
        if (!rules.ignoreImplementedFlag && !rules.IsLive(d)) return SealNodeState.NotLive;
        switch (rules.CanUnlock(s, d.id, activeForm, true))
        {
            case UnlockReason.Ok: return SealNodeState.Purchasable;
            case UnlockReason.NotEnoughPoints: return SealNodeState.NotEnoughPoints;
            case UnlockReason.SpecLocked: return SealNodeState.LockedBranch;
            case UnlockReason.WrongForm: return SealNodeState.InactiveForm;
            case UnlockReason.NotImplemented: return SealNodeState.NotLive;
            default: return SealNodeState.MissingPrerequisite;
        }
    }

    /// <summary>Buyuk/Ustalik perk'i secilmis baska bir dalda mi (diger iki dalin Buyuk/Ustalik'i kilitli).</summary>
    public static bool IsBranchLocked(SkillPerkBook book, PerkDef d)
    {
        if (book == null || d == null) return false;
        bool gated = d.kind == PerkKind.Buyuk || d.kind == PerkKind.Ustalik;
        return gated && !string.IsNullOrEmpty(book.activeSpecId) && book.activeSpecId != d.spec;
    }

    public static string StateLabel(SealNodeState st)
    {
        switch (st)
        {
            case SealNodeState.Owned: return "Alınmış";
            case SealNodeState.Purchasable: return "Alınabilir";
            case SealNodeState.NotEnoughPoints: return "Puan yetersiz";
            case SealNodeState.MissingPrerequisite: return "Ön koşul eksik";
            case SealNodeState.LockedBranch: return "Kilitli dal";
            case SealNodeState.InactiveForm: return "Pasif (diğer form)";
            default: return "Bu dalgada etkin değil";
        }
    }

    public static string ReasonText(UnlockReason r)
    {
        switch (r)
        {
            case UnlockReason.Ok: return "Alınabilir.";
            case UnlockReason.AlreadyUnlocked: return "Zaten alınmış.";
            case UnlockReason.NotEnoughPoints: return "Yeterli puan yok.";
            case UnlockReason.SpecLocked: return "Bu dal kilitli: ağaçta başka bir uzmanlaşma seçili.";
            case UnlockReason.MissingPrerequisite: return "Ön koşullar karşılanmadı.";
            case UnlockReason.NotImplemented: return "Bu perk bu dalgada etkin değil; henüz satın alınamaz.";
            case UnlockReason.WrongForm: return "Bu ağaç aktif formun ağacı değil.";
            case UnlockReason.NotEditableHere: return "Düzenleme yalnız Hub'da yapılır.";
            default: return "Bilinmeyen perk.";
        }
    }

    // ───────────────────────── arama ─────────────────────────

    /// <summary>Turkce harfleri katlar: kucuk harf, aksan ve noktali/noktasiz i farki yok (Duello ~ duello, Iblis ~ iblis).</summary>
    public static string Fold(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        StringBuilder sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            switch (c)
            {
                case 'İ': case 'I': case 'ı': case 'î': case 'Î': c = 'i'; break;
                case 'Ç': case 'ç': c = 'c'; break;
                case 'Ğ': case 'ğ': c = 'g'; break;
                case 'Ö': case 'ö': c = 'o'; break;
                case 'Ş': case 'ş': c = 's'; break;
                case 'Ü': case 'ü': case 'û': case 'Û': c = 'u'; break;
                case 'Â': case 'â': c = 'a'; break;
                default: c = char.ToLowerInvariant(c); break;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>Turkce buyuk harf (noktali i -> noktali buyuk I, noktasiz i -> I). Baslik fontu metni kendisi buyuttugu icin Turkce metin once bununla verilir.</summary>
    public static string TrUpper(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        StringBuilder sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == 'i') sb.Append('İ');
            else if (c == 'ı') sb.Append('I');
            else sb.Append(char.ToUpperInvariant(c));
        }
        return sb.ToString();
    }

    /// <summary>Katlanmis sorgu perk adinda, etki metninde, uzmanlasma adinda ya da tur adinda geciyor mu. Bos sorgu her zaman eslesir.</summary>
    public static bool Matches(PerkDef d, string foldedQuery)
    {
        if (string.IsNullOrEmpty(foldedQuery)) return true;
        if (d == null) return false;
        if (Fold(d.name).Contains(foldedQuery)) return true;
        if (Fold(d.description).Contains(foldedQuery)) return true;
        if (d.spec != null && Fold(SkillTreeIds.SpecDisplayName(d.spec)).Contains(foldedQuery)) return true;
        if (Fold(SkillTreeIds.KindDisplayName(d.kind)).Contains(foldedQuery)) return true;
        return Fold(d.id) == foldedQuery;
    }

    // ───────────────────────── tetikleme ─────────────────────────

    /// <summary>PerkRegistry kaydindan tetikleme turu ozeti; kayit yoksa bos metin.</summary>
    public static string TriggerLine(string perkId)
    {
        PerkEntry e = PerkRegistry.Find(perkId);
        if (e == null) return string.Empty;
        List<string> parts = new List<string>();
        if (e.stats != null && e.stats.Length > 0)
        {
            bool conditional = false;
            for (int i = 0; i < e.stats.Length; i++) if (e.stats[i].condition != PerkCondition.Always) conditional = true;
            parts.Add(conditional ? "Koşullu pasif (" + ConditionName(FirstCondition(e.stats)) + ")" : "Sürekli pasif");
        }
        if (e.triggers != null && e.triggers.Length > 0)
        {
            List<string> kinds = new List<string>();
            for (int i = 0; i < e.triggers.Length; i++)
            {
                CombatFactKind[] k = e.triggers[i].kinds;
                if (k == null) continue;
                for (int j = 0; j < k.Length; j++)
                {
                    string n = FactName(k[j]);
                    if (!kinds.Contains(n)) kinds.Add(n);
                }
            }
            parts.Add("Olayla tetiklenir: " + string.Join(", ", kinds.ToArray()));
        }
        if (!string.IsNullOrEmpty(e.behaviour)) parts.Add("Özel davranış");
        return string.Join(" · ", parts.ToArray());
    }

    private static PerkCondition FirstCondition(PerkStatMod[] mods)
    {
        for (int i = 0; i < mods.Length; i++) if (mods[i].condition != PerkCondition.Always) return mods[i].condition;
        return PerkCondition.Always;
    }

    private static string ConditionName(PerkCondition c)
    {
        switch (c)
        {
            case PerkCondition.HighTempo: return "yüksek Tempo";
            case PerkCondition.PeakTempo: return "T3 Tempo";
            case PerkCondition.LowHealth: return "düşük can";
            case PerkCondition.AfterDash: return "Dash sonrası";
            default: return "her zaman";
        }
    }

    public static string FactName(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.Parry: return "Parry";
            case CombatFactKind.PerfectParry: return "kusursuz Parry";
            case CombatFactKind.Dodge: return "kaçınma";
            case CombatFactKind.LastMomentDodge: return "son anda kaçınma";
            case CombatFactKind.ClashWon: return "Clash kazanma";
            case CombatFactKind.ClashOverwhelm: return "Clash ezme";
            case CombatFactKind.ClashEven: return "berabere Clash";
            case CombatFactKind.BloodAccept: return "kan kabulü";
            case CombatFactKind.Kill: return "öldürme";
            case CombatFactKind.IndirectKill: return "dolaylı öldürme";
            case CombatFactKind.HitLanded: return "isabet";
            case CombatFactKind.TierUp: return "kademe yükselişi";
            default: return "savaş olayı";
        }
    }

    // ───────────────────────── kalici kolayliklar ─────────────────────────

    /// <summary>Kimlik listesini virgullu metne cevirir (bilinmeyen ve yinelenen kimlikler atilir).</summary>
    public static string EncodeIds(IEnumerable<string> ids)
    {
        if (ids == null) return string.Empty;
        List<string> clean = new List<string>();
        foreach (string id in ids)
            if (PerkCatalog.Exists(id) && !clean.Contains(id)) clean.Add(id);
        return string.Join(",", clean.ToArray());
    }

    public static List<string> DecodeIds(string encoded)
    {
        List<string> res = new List<string>();
        if (string.IsNullOrEmpty(encoded)) return res;
        string[] parts = encoded.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string id = parts[i].Trim();
            if (PerkCatalog.Exists(id) && !res.Contains(id)) res.Add(id);
        }
        return res;
    }
}

/// <summary>
/// Perk dugumunde cift tiklama karari (K24 / M22). Saf mantik: Unity'ye dokunmaz, harness sinar.
/// Yalniz "ayni dugume, sure icinde gelen ikinci sol tik mi" sorusunu yanitlar. Satin alma kurali burada YOKTUR: panel
/// true gorunce bugunku "Satin al" eylemini (SkillTreePanel.Buy -> SkillTreeManager.Unlock) cagirir; ret nedenleri,
/// yalniz Hub'da duzenleme ve durum yazisi o yoldan aynen gelir.
/// Ikinci tik baska dugume denk gelirse o tik yeni bir ilk tiktir. Karar verilince sayac sifirlanir (ucuncu tik ikinci bir
/// satin alma degildir). Araya giren her baska hareket (surukleme, tekerlek, sag tik, bos alan, agac degisimi) Reset cagirir.
/// </summary>
public sealed class PerkDoubleClick
{
    /// <summary>Iki tik arasindaki en uzun sure (saniye, olceksiz zaman). Projede baska cift tik sabiti yok; tek yer burasi.</summary>
    public const float WindowSeconds = 0.35f;

    private string lastId;
    private float lastTime;

    /// <summary>Sol tiki kaydeder. Bu tik, ayni dugume sure icinde gelen ikinci tiksa true doner.</summary>
    public bool Register(string perkId, float now)
    {
        if (string.IsNullOrEmpty(perkId)) { lastId = null; return false; }
        float gap = now - lastTime;
        if (perkId == lastId && gap >= 0f && gap <= WindowSeconds)
        {
            lastId = null;
            return true;
        }
        lastId = perkId;
        lastTime = now;
        return false;
    }

    /// <summary>Bekleyen ilk tiki unutur.</summary>
    public void Reset() { lastId = null; }
}
