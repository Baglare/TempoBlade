using System.Collections.Generic;

// Tus atama cakisma kurali. Saf (Unity cagrisi yok; Tools/OmurgaHarness ile denenir). Docs/design/ayarlar.md
// Atanabilir tuslar iki yoldan gelir (Input System eylemleri ve TempoKeybinds.ExtraKey) ve hepsi ayni baglamda
// (oyun/Hub dunyasi) okunur: ikisi ayni girdiye baglanirsa tek basis iki is yapar. Bu yuzden yeni atama, baska bir
// yuvanin ya da sabit bir tusun girdisine denk geliyorsa reddedilir; var olan atama sessizce degistirilmez.
// Pencere ici kisayollar (beceri agaci, defter) baska baglamdir ve buraya girmez.

public static class TempoKeybindRules
{
    /// <summary>Bir girdi yuvasi: atanabilir eylem/ek tus ya da sabit (ayrilmis) tus.</summary>
    public readonly struct Slot
    {
        /// <summary>Yuvanin kimligi ("action:Attack/", "action:Move/up", "extra:Interact", "fixed:tab").</summary>
        public readonly string id;
        /// <summary>Oyuncuya gorunen ad ("Saldırı").</summary>
        public readonly string label;
        /// <summary>Input System yolu ("&lt;Keyboard&gt;/e", "&lt;Mouse&gt;/leftButton"); bos = atanmamis.</summary>
        public readonly string input;
        /// <summary>Sabit tus: oyuncu degistiremez.</summary>
        public readonly bool reserved;

        public Slot(string id, string label, string input, bool reserved = false)
        {
            this.id = id;
            this.label = label;
            this.input = input;
            this.reserved = reserved;
        }
    }

    /// <summary>
    /// Kodda sabit okunan, atanabilir tuslarla ayni baglamdaki tuslar: Esc (EscapeRouter: duraklatma ve pencere kapatma)
    /// ve TAB (SkillTreeManager: beceri agaci). Adlar TempoKeybinds.ControlsSummary ile ayni.
    /// </summary>
    public static readonly Slot[] Reserved =
    {
        new Slot("fixed:escape", "Duraklat", "<Keyboard>/escape", true),
        new Slot("fixed:tab", "Beceri ağacı", "<Keyboard>/tab", true),
    };

    /// <summary>
    /// Yolu karsilastirma bicimine getirir: "&lt;Keyboard&gt;/leftShift" ve "/Keyboard/leftShift" ayni girdidir
    /// ("keyboard/leftshift"). Bos ya da null yol bos doner.
    /// </summary>
    public static string Normalize(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        string p = path.Trim().Replace("<", "").Replace(">", "");
        while (p.StartsWith("/")) p = p.Substring(1);
        return p.ToLowerInvariant();
    }

    /// <summary>Iki yol ayni girdi mi (bos yol hicbir seyle eslesmez).</summary>
    public static bool SameInput(string a, string b)
    {
        string na = Normalize(a);
        return na.Length > 0 && na == Normalize(b);
    }

    /// <summary>
    /// Adayin girdisi baska bir yuvada kullaniliyor mu. Yuvanin kendisi (selfId) sayilmaz: ayni tusa yeniden atamak cakisma
    /// degildir. Birden cok eslesme varsa sabit tus one alinir (oyuncunun degistiremeyecegi neden once soylenir).
    /// </summary>
    public static bool TryFindConflict(IList<Slot> slots, string selfId, string candidate, out Slot hit)
    {
        hit = default;
        if (slots == null || Normalize(candidate).Length == 0) return false;
        bool found = false;
        for (int i = 0; i < slots.Count; i++)
        {
            Slot s = slots[i];
            if (s.id == selfId || !SameInput(s.input, candidate)) continue;
            if (!found || (s.reserved && !hit.reserved)) hit = s;
            found = true;
        }
        return found;
    }

    /// <summary>Reddedilen atamanin uyarisi (Ayarlar > Kontroller ipucu satiri).</summary>
    public static string ConflictText(string keyName, Slot hit)
    {
        string key = string.IsNullOrEmpty(keyName) ? "Bu tuş" : keyName;
        return hit.reserved
            ? key + " sabit tuştur (" + hit.label + "). Atama yapılmadı."
            : key + " zaten " + hit.label + " için atanmış. Atama yapılmadı.";
    }
}
