using System;
using System.Collections.Generic;

// Gizli Sinerjiler (belge 5.1): FARKLI agaclardan iki uzmanlasmanin kucuk ozel etkilesimi. Saf C#: kayit tablosu, gorunurluk,
// sinirlayicilar ve kayit blogu. Davranislar Runtime/HiddenSynergyBehaviour.cs'de. Yeni sinerji = buraya bir satir + davranis.

/// <summary>Bir gizli sinerjinin verisi: kararli kimlik (kayitta tutulur), iki uzmanlasma, Turkce ad ve tek satir aciklama.</summary>
public sealed class HiddenSynergyDef
{
    public string id;
    public string specA;
    public string specB;
    public string name;
    public string description;
}

/// <summary>Arayuzde bir sinerjinin gorunumu.</summary>
public enum SynergyVisibility
{
    /// <summary>Kesfedilmedi ve iki uzmanlasma birlikte secili degil: hic gosterilmez.</summary>
    Hidden = 0,
    /// <summary>Kesfedilmedi ama iki uzmanlasma da secili: "???" ve iki dal adi.</summary>
    Hinted = 1,
    /// <summary>Kesfedildi: ad ve aciklama.</summary>
    Discovered = 2,
}

public static class HiddenSynergyCatalog
{
    public const string BrokenReflection = "kirik_yansima";
    public const string SpatialClash = "mekansal_carpisma";
    public const string PureReflection = "saf_yansima";
    public const string ForeignRhythm = "yabanci_ritim";
    public const string HiddenWill = "sakli_irade";

    private static readonly HiddenSynergyDef[] all =
    {
        new HiddenSynergyDef { id = BrokenReflection, specA = SkillTreeIds.DashHayalet, specB = SkillTreeIds.ParryAyna,
            name = "Kırık Yansıma", description = "Hayalet Takası'ndan hemen sonra salınan Ayna mermisi terk ettiğin yerden, en yakın düşmana doğru biraz daha güçlü çıkar." },
        new HiddenSynergyDef { id = SpatialClash, specA = SkillTreeIds.DashYarik, specB = SkillTreeIds.ParryCelik,
            name = "Mekânsal Çarpışma", description = "Yarık çekim noktasının içindeki bir çarpışma noktayı tüketir ve merkezinde küçük bir denge dalgası yayar." },
        new HiddenSynergyDef { id = PureReflection, specA = SkillTreeIds.ParryAyna, specB = SkillTreeIds.HumanArindirici,
            name = "Saf Yansıma", description = "Güçlendirilmiş bir düşmanın mermisini yansıtırsan mermi arınır: çarptığı düşmanın dış güçlendirmelerini keser." },
        new HiddenSynergyDef { id = ForeignRhythm, specA = SkillTreeIds.DemonYutucu, specB = SkillTreeIds.CadenceRezonans,
            name = "Yabancı Ritim", description = "Taşıdığın öz, ailesine uyan bir İblis Kalbi jetonu atınca o jetona küçük bir ek etki verir." },
        new HiddenSynergyDef { id = HiddenWill, specA = SkillTreeIds.OverdriveHazne, specB = SkillTreeIds.HumanAzim,
            name = "Saklı İrade", description = "İrade bir sendelemeyi önlediğinde Hazne'den küçük bir pay harcanır ve o darbenin Tempo kaybı yarıya iner." },
    };

    public static IReadOnlyList<HiddenSynergyDef> All { get { return all; } }

    public static HiddenSynergyDef Get(string id)
    {
        for (int i = 0; i < all.Length; i++) if (all[i].id == id) return all[i];
        return null;
    }

    /// <summary>Gecerli cift: iki gecerli uzmanlasma, farkli agaclar, ikisi birden form agaci degil (formlar birbirini dislar).</summary>
    public static bool IsValidPair(HiddenSynergyDef d)
    {
        if (d == null || !SkillTreeIds.IsValidSpec(d.specA) || !SkillTreeIds.IsValidSpec(d.specB)) return false;
        string ta = SkillTreeIds.TreeOfSpec(d.specA), tb = SkillTreeIds.TreeOfSpec(d.specB);
        if (ta == tb) return false;
        return !(SkillTreeIds.IsFormTree(ta) && SkillTreeIds.IsFormTree(tb));
    }

    /// <summary>Uzmanlasma oynanista etkin mi: o uzmanlasmanin en az bir Buyuk ya da Ustalik perk'i aktif perk listesinde.</summary>
    public static bool SpecActive(string specId, IReadOnlyList<string> activePerkIds)
    {
        if (string.IsNullOrEmpty(specId) || activePerkIds == null) return false;
        for (int i = 0; i < activePerkIds.Count; i++)
        {
            PerkDef d = PerkCatalog.Get(activePerkIds[i]);
            if (d != null && d.spec == specId && (d.kind == PerkKind.Buyuk || d.kind == PerkKind.Ustalik)) return true;
        }
        return false;
    }

    /// <summary>Sinerji calisabilir mi: iki uzmanlasma da etkin (aktif form disindaki form agaci zaten aktif listede yok).</summary>
    public static bool BothActive(HiddenSynergyDef d, IReadOnlyList<string> activePerkIds)
    {
        return d != null && SpecActive(d.specA, activePerkIds) && SpecActive(d.specB, activePerkIds);
    }

    /// <summary>Herhangi bir sinerjinin iki uzmanlasmasi da etkin mi (davranis yalniz o zaman kurulur).</summary>
    public static bool AnyActive(IReadOnlyList<string> activePerkIds)
    {
        for (int i = 0; i < all.Length; i++) if (BothActive(all[i], activePerkIds)) return true;
        return false;
    }

    public static SynergyVisibility Visibility(HiddenSynergyDef d, bool discovered, bool ownsA, bool ownsB)
    {
        if (d == null) return SynergyVisibility.Hidden;
        if (discovered) return SynergyVisibility.Discovered;
        return ownsA && ownsB ? SynergyVisibility.Hinted : SynergyVisibility.Hidden;
    }

    /// <summary>Bu uzmanlasma kesfedilmis bir sinerjinin parcasi mi (mühür gostergesi).</summary>
    public static bool SpecInDiscovered(string specId, Func<string, bool> isDiscovered)
    {
        if (string.IsNullOrEmpty(specId) || isDiscovered == null) return false;
        for (int i = 0; i < all.Length; i++)
            if ((all[i].specA == specId || all[i].specB == specId) && isDiscovered(all[i].id)) return true;
        return false;
    }
}

// Kayit blogu (HiddenSynergySaveState) SaveManager.cs icindedir (SaveData ile ayni yerde; Omurga harness denetler).

// ───────────────────────── sinirlayicilar ─────────────────────────

/// <summary>Bekleme sureli tek tetik (sinerji basina).</summary>
public sealed class SynergyGate
{
    public float cooldown = 4f;
    private float last = float.NegativeInfinity;
    public bool Ready(float now) { return now - last >= cooldown; }
    public bool TryFire(float now)
    {
        if (!Ready(now)) return false;
        last = now;
        return true;
    }
    public void Reset() { last = float.NegativeInfinity; }
}

/// <summary>Kok (ya da tehdit) basina bir kez.</summary>
public sealed class SynergyOnce
{
    private readonly HashSet<long> used = new HashSet<long>();
    public bool TryConsume(long key)
    {
        if (key == 0) return false;
        if (used.Count > 512) used.Clear();
        return used.Add(key);
    }
    public void Reset() { used.Clear(); }
}

/// <summary>
/// Kirik Yansima: Hayalet Takasi terk edilen noktayi "window" sn saklar; bu surede ilk Ayna salimi o noktadan cikar.
/// Takas basina bir salim; bekleme gate'tedir.
/// </summary>
public sealed class BrokenReflectionState
{
    public float window = 1.5f;
    public float damageMult = 1.15f;
    private bool armed;
    private float x, y, until;

    public void NoteSwap(float fromX, float fromY, float now)
    {
        armed = true;
        x = fromX; y = fromY;
        until = now + window;
    }

    /// <summary>Takas noktasi su an kullanilabilir mi (tuketmez; inceleme 5, madde 16: once gecerli yuk alinmali).</summary>
    public bool Peek(float now, out float fromX, out float fromY)
    {
        fromX = x; fromY = y;
        return armed && now <= until;
    }

    public bool TryTake(float now, out float fromX, out float fromY)
    {
        fromX = x; fromY = y;
        if (!armed) return false;
        armed = false;
        return now <= until;
    }

    public void Reset() { armed = false; }
}

/// <summary>Yabanci Ritim etkisi (oz ailesi x jeton ailesi).</summary>
public enum ForeignRhythmEffect
{
    None = 0,
    /// <summary>Kilic ozu + saldiri jetonu: jetonun hedefine kucuk ek denge darbesi.</summary>
    BladeEcho = 1,
    /// <summary>Gizem ozu + saldiri jetonu: yakindaki baska bir dusmana kucuk denge sicramasi.</summary>
    ArcaneJump = 2,
    /// <summary>Siper ozu + iyilesme jetonu: kisa kucuk hasar azaltma.</summary>
    BulwarkWard = 3,
    /// <summary>Cevik oz + Tempo jetonu: Dash beklemesinin kucuk bir kismi iade.</summary>
    SwiftStep = 4,
}

public static class ForeignRhythmTable
{
    /// <summary>Hukumdar (boss) ozu hic etkilesmez: boss ozuyle dongu kurulmasin.</summary>
    public static ForeignRhythmEffect Resolve(EssenceFamily essence, PulseFamily token)
    {
        switch (essence)
        {
            case EssenceFamily.Blade: return token == PulseFamily.Attack ? ForeignRhythmEffect.BladeEcho : ForeignRhythmEffect.None;
            case EssenceFamily.Arcane: return token == PulseFamily.Attack ? ForeignRhythmEffect.ArcaneJump : ForeignRhythmEffect.None;
            case EssenceFamily.Bulwark: return token == PulseFamily.Healing ? ForeignRhythmEffect.BulwarkWard : ForeignRhythmEffect.None;
            case EssenceFamily.Swift: return token == PulseFamily.Tempo ? ForeignRhythmEffect.SwiftStep : ForeignRhythmEffect.None;
            default: return ForeignRhythmEffect.None;
        }
    }
}

public static class HiddenWillRule
{
    /// <summary>Hazne'den harcanan pay (rezerv birimi; bu kadar yoksa sinerji calismaz).</summary>
    public const float ReserveCost = 4f;
    public const float Share = 0.5f;
    public const float Cap = 6f;
    /// <summary>Irade harcamasindan sonra o tehdidin Tempo kaybinin beklendigi sure (sn).</summary>
    public const float PendingSeconds = 0.4f;

    /// <summary>Kayiptan dusulecek miktar: payin tavanli hali (kayibi asamaz, negatif olmaz).</summary>
    public static float Soften(float loss, float share = Share, float cap = Cap)
    {
        if (loss <= 0f) return 0f;
        float s = loss * Math.Max(0f, Math.Min(1f, share));
        if (s > cap) s = cap;
        return s > loss ? loss : s;
    }
}
