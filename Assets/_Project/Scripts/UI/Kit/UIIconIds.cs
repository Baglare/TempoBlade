/// <summary>
/// UI-03 kalici ikon kimlikleri (Astra P5/P7/P8/P10/P12 teslim sozlesmesi; Docs/design/ui-03-varlik-eslemeleri.md).
/// Dosya adi = kimlik: Resources/UI/Icons/&lt;kimlik&gt;.png. Kimlikler oyun kimliklerinden turetilir ve degismez;
/// yeni dosya kod degismeden baglanir. Saf C# (harness bunu test eder).
/// </summary>
public static class UIIconIds
{
    public const string Folder = "UI/Icons/";

    /// <summary>P7 savas eylemleri: Olcu notalari (+ Vurgu).</summary>
    public static string Action(ComboNote note)
    {
        switch (note)
        {
            case ComboNote.Vurus: return "p7_action_vurus";
            case ComboNote.Atilma: return "p7_action_atilma";
            case ComboNote.Savusturma: return "p7_action_savusturma";
            case ComboNote.Carpisma: return "p7_action_carpisma";
            default: return "p7_action_es";
        }
    }

    public const string Accent = "p7_action_vurgu";

    /// <summary>Olcu notasinin oyuncuya gorunen adi (konsept 3: Saldiri, Savustur, Atil, Carpisma, Dinlen).</summary>
    public static string ActionLabel(ComboNote note)
    {
        switch (note)
        {
            case ComboNote.Vurus: return "Saldırı";
            case ComboNote.Atilma: return "Atıl";
            case ComboNote.Savusturma: return "Savuştur";
            case ComboNote.Carpisma: return "Çarpışma";
            default: return "Es";
        }
    }

    /// <summary>P8 Nabiz jetonlari: PulseTokenId adinin kucuk harfi ("p8_pulse_kivilcim"). Es ortak.</summary>
    public static string Pulse(PulseTokenId id) => "p8_pulse_" + id.ToString().ToLowerInvariant();

    /// <summary>P5 malzeme: ItemSO.icon onceliklidir; bos ise bu kimlikteki dosya ("p5_item_" + itemId).</summary>
    public static string Item(string itemId) => string.IsNullOrEmpty(itemId) ? null : "p5_item_" + Sanitize(itemId);

    /// <summary>P10 yemin amblemi: kit yemin kimligi ("p10_oath_" + oathId).</summary>
    public static string Oath(string oathId) => string.IsNullOrEmpty(oathId) ? null : "p10_oath_" + Sanitize(oathId);

    /// <summary>P12 Muhur (skill tree agaci) simgesi: SkillTreeIds agac kimligi ("p12_seal_dash").</summary>
    public static string Seal(string treeId) => string.IsNullOrEmpty(treeId) ? null : "p12_seal_" + Sanitize(treeId);

    /// <summary>Kimlik dosya adina uygun: kucuk harf, harf/rakam/alt cizgi disi alt cizgi.</summary>
    public static string Sanitize(string raw)
    {
        var sb = new System.Text.StringBuilder(raw.Length);
        foreach (char c in raw.ToLowerInvariant())
            sb.Append(c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '_' ? c : '_');
        return sb.ToString();
    }
}
