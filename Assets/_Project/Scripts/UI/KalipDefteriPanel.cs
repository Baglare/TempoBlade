using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Kalip Defteri (UI-04, R10): kusanili silahin gercek Olcu kaliplari. Solda silah ve kalip listesi, sagda secili kalibin
/// eylem dizisi, kendiliginden gelen Vurgu'su ve Es penceresi; altta eylem isaretleri ve oyuncunun guncel tuslari.
/// Calisma aninda kurulur; TempoKeybinds.ExtraKey.PatternBook ile acilir/kapanir, Esc kapatir. Ana menude gizli.
/// Hub'da oyunu durdurmaz; oyun sahnesinde StatsPanel gibi ModalUIManager uzerinden oyunu duraklatir.
/// </summary>
public class KalipDefteriPanel : MonoBehaviour
{
    private const string ModalId = "kalip_defteri";
    private const float PollSeconds = 0.5f;

    private static KalipDefteriPanel instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("KalipDefteriPanel");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<KalipDefteriPanel>();
    }

    private GameObject root;
    private RectTransform stage, body;
    private string selectedId;
    private bool movementLocked;

    /// <summary>Kabul denetimi: secili kalip.</summary>
    public string SelectedPattern => selectedId;

    private bool isOpen;
    private bool openedAsModal;
    private float nextPoll;
    private string shownSignature = string.Empty;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Build();
        root.SetActive(false);
        SceneManager.activeSceneChanged += HandleSceneChanged;
    }

    private void OnDestroy()
    {
        SceneManager.activeSceneChanged -= HandleSceneChanged;
        if (isOpen) Close();
        ReleaseModal();
        if (instance == this) instance = null;
    }

    private void HandleSceneChanged(Scene from, Scene to)
    {
        if (isOpen) Close();
    }

    private static bool IsMainMenu() => SceneManager.GetActiveScene().name == "MainMenu";

    private static bool IsInHub()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        return sceneName.Contains("Hub") || sceneName.Contains("hub");
    }

    // ================================================================ girdi / yasam dongusu
    private void Update()
    {
        if (IsMainMenu())
        {
            if (isOpen) Close();
            return;
        }
        if (Keyboard.current == null) return;

        if (TempoKeybinds.WasPressed(TempoKeybinds.ExtraKey.PatternBook))
        {
            if (isOpen) Close();
            else TryOpen();
        }

        if (isOpen && Time.unscaledTime >= nextPoll)
        {
            nextPoll = Time.unscaledTime + PollSeconds;
            string signature = BuildSignature();
            if (signature != shownSignature) Refresh();
        }
    }

    private void TryOpen()
    {
        if (isOpen) return;
        bool hub = IsInHub();
        if (GamePause.IsPaused) return;
        if (!hub)
        {
            if (!ModalUIManager.Instance.TryOpenModal(ModalId, root)) return;
            openedAsModal = true;
        }
        // Tam ekran defterin arkasinda oyuncu yurumesin (Hub'da oyun durmaz, yalniz hareket kilitlenir).
        movementLocked = true;
        AtelierKit.SetPlayerMovement(false);

        isOpen = true;
        EscapeRouter.Push(this, Close);
        root.SetActive(true);
        Refresh();
    }

    private void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        if (root != null) root.SetActive(false);
        EscapeRouter.Pop(this);
        ReleaseModal();
    }

    private void ReleaseModal()
    {
        if (movementLocked)
        {
            movementLocked = false;
            AtelierKit.SetPlayerMovement(true);
        }
        if (!openedAsModal) return;
        openedAsModal = false;
        ModalUIManager.Release(ModalId);
    }

    // ================================================================ icerik
    private string BuildSignature()
    {
        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        if (combat == null) return "none";
        WeaponSO weapon = combat.currentWeapon;
        return (weapon != null ? weapon.GetEntityId().ToString() : "-") + "|" + (int)combat.CurrentWeaponRarity + "|" +
               combat.CurrentWeaponLevel + "|" + OlcuDefaults.UnlockAllForPrototype + "|" +
               PerkHooks.IsActive("C07") + PerkHooks.IsActive("C10");
    }

    // ================================================================ Bestekar (C07 Cift Yorum, C10 Buyuk Beste)
    // Secimler yalniz Hub'da degistirilir ve kayda yazilir (SaveData.composer); oyun sahnesinde salt okunur gosterilir.
    private static ComposerSaveState ComposerSave =>
        SaveManager.Instance != null && SaveManager.Instance.data != null ? SaveManager.Instance.data.composer : null;

    private static bool ComposerAlternatesOn => PerkHooks.IsActive("C07");
    private static bool ComposerSuiteOn => PerkHooks.IsActive("C10");

    private void CycleAlternate(ComboPattern pattern, List<ComboNote[]> options)
    {
        ComposerSaveState s = ComposerSave;
        if (s == null || pattern == null || options == null || options.Count == 0 || !IsInHub()) return;
        string current = s.GetAlternate(pattern.id);
        int index = -1;
        for (int i = 0; i < options.Count; i++)
            if (ComposerRules.Encode(options[i]) == current) index = i;
        int next = index + 1; // -1 (asil) -> 0 -> 1 -> ... -> asil
        s.SetAlternate(pattern.id, next < options.Count ? ComposerRules.Encode(options[next]) : null);
        SaveManager.Instance.Save();
        Refresh();
    }

    private void ToggleSuite(ComboPattern pattern, string weaponKey)
    {
        ComposerSaveState s = ComposerSave;
        if (s == null || pattern == null || !IsInHub()) return;
        List<string> suite = s.GetSuite(weaponKey);
        if (suite.Contains(pattern.id)) suite.Remove(pattern.id);
        else if (suite.Count < 3) suite.Add(pattern.id);
        else return;
        s.SetSuite(weaponKey, suite);
        SaveManager.Instance.Save();
        Refresh();
    }

    private static string SuiteLine(string weaponKey, IReadOnlyList<ComboPattern> all)
    {
        ComposerSaveState s = ComposerSave;
        List<string> suite = s != null ? s.GetSuite(weaponKey) : new List<string>();
        var names = new List<string>();
        for (int i = 0; i < suite.Count; i++)
        {
            string n = suite[i];
            for (int k = 0; all != null && k < all.Count; k++)
                if (all[k] != null && all[k].id == suite[i]) n = NameOf(all[k]);
            names.Add((i + 1) + ". " + n);
        }
        string line = suite.Count == 0
            ? "Büyük Beste: henüz sıra yok. Üç kalıbı sırayla seç; sırayla gerçek hedefe inen üçüncü Vurgu güçlenir."
            : "Büyük Beste: " + string.Join(", ", names) + (suite.Count < 3 ? " (" + (3 - suite.Count) + " kalıp daha)" : "");
        return IsInHub() ? line : line + " Sıra yalnız Hub'da değişir.";
    }

    private static string NamesOf(ComboNote[] notes)
    {
        if (notes == null) return string.Empty;
        var parts = new string[notes.Length];
        for (int i = 0; i < notes.Length; i++) parts[i] = UIIconIds.ActionLabel(notes[i]);
        return string.Join(", ", parts);
    }

    private static string NameOf(ComboPattern p) => string.IsNullOrEmpty(p.displayName) ? p.id : p.displayName;

    // ================================================================ cizim

    private void Refresh()
    {
        shownSignature = BuildSignature();
        KosuKit.Clear(body);
        PlayerCombat combat = FindAnyObjectByType<PlayerCombat>();
        ComboPatternTracker tracker = combat != null ? ComboPatternTracker.EnsureFor(combat.gameObject) : null;
        RectTransform left = KosuKit.Plate(body, "Weapon", 144f, 176f, 576f, 730f);
        RectTransform right = KosuKit.Plate(body, "Pattern", 738f, 176f, 1038f, 730f);
        BuildLegend();
        if (combat == null || tracker == null || combat.currentWeapon == null)
        {
            selectedId = null;
            Note(left, "Silah yok");
            Note(right, "Kuşanılmış bir silah bulunamadı.");
            return;
        }

        WeaponSO weapon = combat.currentWeapon;
        WeaponRarity rarity = combat.CurrentWeaponRarity;
        KosuKit.Pic(left, WeaponIconArt.Of(weapon), 40f, 36f, 150f, 150f);
        KosuKit.Name(left, weapon.DisplayName, 212f, 62f, 330f, 32f, TempoUITheme.Ivory);
        KosuKit.Text(left, WeaponRarityRules.GetDisplayName(rarity) + (combat.CurrentWeaponLevel > 0 ? " · +" + combat.CurrentWeaponLevel : "")
            + "\n<size=85%><color=#8F88A0>" + WeaponRarityRules.GetLayerName(rarity) + " katmanı</color></size>", 212f, 112f, 330f, 60f, 20f, AtelierKit.WeaponColor(rarity));
        KosuKit.Hair(left, 50f, 208f, 476f);
        KosuKit.Section(left, "Savaş kalıpları", 0f, 232f, 576f);

        IReadOnlyList<ComboPattern> all = tracker.GetAllPatterns();
        var open = new List<ComboPattern>();
        var locked = new List<ComboPattern>();
        for (int i = 0; i < all.Count; i++)
        {
            ComboPattern p = all[i];
            if (p == null || p.notes == null || p.notes.Length == 0) continue;
            if (tracker.IsPatternUnlocked(p)) open.Add(p); else locked.Add(p);
        }
        int openCount = open.Count;
        open.AddRange(locked);
        if (open.Count == 0)
        {
            selectedId = null;
            Note(right, "Bu silahın kalıbı yok.");
            return;
        }
        ComboPattern pick = open.Find(p => p.id == selectedId) ?? open[0];
        selectedId = pick.id;
        RectTransform list = KosuKit.Scroll(left, "PatternList", 34f, 284f, 508f, 420f, 12f, out _);
        for (int i = 0; i < open.Count; i++)
        {
            ComboPattern p = open[i];
            bool unlocked = i < openCount, on = p.id == selectedId;
            RectTransform row = KosuKit.Row(list, "Row_" + p.id, 82f);
            KosuKit.RowButton(row, on, TempoUITheme.VioletSoft, () => { selectedId = p.id; Refresh(); });
            float iconsW = Mathf.Min(260f, p.notes.Length * 56f), step = iconsW / p.notes.Length, size = Mathf.Min(40f, step - 6f);
            KosuKit.Name(row, NameOf(p), unlocked ? 26f : 62f, 23f, 508f - iconsW - (unlocked ? 56f : 92f), 24f, unlocked ? TempoUITheme.Ivory : TempoUITheme.TextDim);
            if (!unlocked) KosuKit.Pic(row, UIScreenArt.Get("p21_locked"), 18f, 25f, 32f, 32f);
            for (int n = 0; n < p.notes.Length; n++)
                KosuKit.Pic(row, UIIconCatalog.Get(UIIconIds.Action(p.notes[n])), 488f - iconsW + n * step, 41f - size * 0.5f, size, size,
                    TempoUITheme.WithAlpha(Color.white, unlocked ? 1f : 0.4f));
        }
        DrawPattern(right, pick, all, weapon, rarity, selectedId != null && open.IndexOf(pick) < openCount);
    }

    private void DrawPattern(RectTransform p, ComboPattern pattern, IReadOnlyList<ComboPattern> all, WeaponSO weapon, WeaponRarity rarity, bool unlocked)
    {
        KosuKit.Name(p, NameOf(pattern), 76f, 42f, 640f, 44f, TempoUITheme.Ivory);
        if (!unlocked)
        {
            KosuKit.Pic(p, UIScreenArt.Get("p21_locked"), 716f, 46f, 40f, 40f);
            KosuKit.Text(p, BuildLockText(pattern, rarity), 766f, 50f, 240f, 34f, 20f, TempoUITheme.Crimson, TextAlignmentOptions.MidlineLeft);
        }
        KosuKit.Section(p, "Eylem dizisi", 0f, 122f, 1038f);

        // Gercek nota sirasi; okuma yonu soldan saga, aralarda altin ok.
        int count = pattern.notes.Length;
        float step = Mathf.Min(300f, 920f / count), size = Mathf.Min(142f, step * 0.72f), x0 = 519f - step * (count - 1) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            float cx = x0 + i * step;
            KosuKit.Socket(p, UIIconCatalog.Get(UIIconIds.Action(pattern.notes[i])), cx - size * 0.5f, 250f - size * 0.5f, size);
            KosuKit.Text(p, UIIconIds.ActionLabel(pattern.notes[i]), cx - step * 0.5f, 336f, step, 30f, 21f, TempoUITheme.Ivory, TextAlignmentOptions.Top);
            if (i == count - 1) continue;
            float from = cx + size * 0.5f + 8f, len = step - size - 16f;
            Image shaft = TempoCanvasFactory.Image(p, "Arrow", null, TempoUITheme.Gold);
            TempoCanvasFactory.Place(shaft.rectTransform, from, 249f, Mathf.Max(4f, len - 8f), 2f);
            KosuKit.Pic(p, UIGlyphs.Get(UIGlyphs.Kind.ArrowRight), from + len - 20f, 240f, 20f, 20f, TempoUITheme.Gold);
        }

        KosuKit.Hair(p, 70f, 392f, 898f);
        KosuKit.Pic(p, UIIconCatalog.Get(UIIconIds.Accent), 84f, 420f, 62f, 62f);
        KosuKit.Name(p, "Vurgu", 166f, 430f, 170f, 30f, TempoUITheme.Gold);
        KosuKit.Text(p, OlcuDefaults.DescribeAccent(pattern.accent), 350f, 420f, 620f, 64f, 22f, TempoUITheme.Ivory, TextAlignmentOptions.MidlineLeft);
        OlcuTimingProfile t = OlcuDefaults.ResolveTiming(weapon);
        string rest = t == null ? "" : $"\nEs: son darbeden {t.restOpen:0.##}–{t.restOpen + t.restWindow:0.##} sn sonra gelen eylem. Dizi {Mathf.Max(t.maxGap, t.restOpen + t.restWindow):0.##} sn boşlukta sıfırlanır.";
        KosuKit.Text(p, "Kalıp tamamlandığında son vuruş kendiliğinden Vurgu kazanır." + rest, 84f, 502f, 880f, 66f, 19f, KosuKit.Soft);
        if (unlocked && (ComposerAlternatesOn || ComposerSuiteOn)) DrawComposer(p, pattern, all, EdgeComposerPerk.WeaponKey(weapon));
    }

    /// <summary>Bestekar denetimleri: Hub'da dugme, baska yerde salt okunur bilgi.</summary>
    private void DrawComposer(RectTransform p, ComboPattern pattern, IReadOnlyList<ComboPattern> all, string weaponKey)
    {
        bool hub = IsInHub();
        ComposerSaveState s = ComposerSave;
        KosuKit.Hair(p, 70f, 580f, 898f, 0.3f);
        if (ComposerAlternatesOn)
        {
            List<ComboNote[]> options = ComposerRules.GenerateAlternates(pattern.notes, EdgeComposerPerk.NotesOf(all));
            ComboNote[] chosen = EdgeComposerPerk.StoredAlternate(pattern, all);
            string label = options.Count == 0 ? "Çift Yorum: geçerli alternatif yok" : "Çift Yorum: " + (chosen != null ? NamesOf(chosen) : "yalnız asıl dizi");
            if (hub && options.Count > 0) KosuKit.Act(p, label, ButtonKind.Secondary, 84f, 596f, 540f, 48f, () => CycleAlternate(pattern, options), 18f);
            else KosuKit.Text(p, label, 84f, 604f, 540f, 30f, 18f, KosuKit.Soft);
        }
        if (!ComposerSuiteOn) return;
        List<string> suite = s != null ? s.GetSuite(weaponKey) : new List<string>();
        int at = suite.IndexOf(pattern.id);
        if (hub && (at >= 0 || suite.Count < 3))
            KosuKit.Act(p, at >= 0 ? "Besteden çıkar (" + (at + 1) + ".)" : "Besteye ekle", ButtonKind.Secondary, 650f, 596f, 310f, 48f, () => ToggleSuite(pattern, weaponKey), 18f);
        else KosuKit.Text(p, at >= 0 ? "Bestede " + (at + 1) + "." : hub ? "Beste dolu" : "", 650f, 604f, 310f, 30f, 18f, KosuKit.Soft);
        KosuKit.Text(p, SuiteLine(weaponKey, all), 84f, 656f, 880f, 50f, 17f, KosuKit.Soft);
    }

    /// <summary>Alt cubuk: eylem isaretleri ve guncel tus atamalari (Es ve Carpisma tusa bagli degildir).</summary>
    private void BuildLegend()
    {
        var items = new[]
        {
            (ComboNote.Atilma, "Dodge"), (ComboNote.Vurus, "Attack"), (ComboNote.Savusturma, "Parry"), (ComboNote.Carpisma, null), (ComboNote.Es, null),
        };
        float x = 200f;
        foreach ((ComboNote note, string action) in items)
        {
            KosuKit.Pic(body, UIIconCatalog.Get(UIIconIds.Action(note)), x, 930f, 48f, 48f);
            InputAction a = action != null && TempoKeybinds.Actions != null ? TempoKeybinds.Actions.FindAction(action) : null;
            string key = a != null ? "  <size=85%><color=#D9B36A>" + a.GetBindingDisplayString() + "</color></size>" : "";
            TextMeshProUGUI t = KosuKit.Text(body, UIIconIds.ActionLabel(note) + key, x + 60f, 936f, 260f, 36f, 21f, TempoUITheme.Ivory, TextAlignmentOptions.MidlineLeft);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            x += 320f;
        }
        string book = TempoKeybinds.KeyName(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.PatternBook));
        KosuKit.KeyHint(body, "Esc", "Kapat (" + book + ")", 144f, 1012f);
    }

    private static void Note(RectTransform p, string text) =>
        KosuKit.Text(p, text, 40f, 300f, p.sizeDelta.x - 80f, 80f, 23f, KosuKit.Soft, TextAlignmentOptions.Top);

    private static string BuildLockText(ComboPattern pattern, WeaponRarity current)
    {
        string text = string.Empty;
        if (current < pattern.requiredRarity)
            text = "Kilit: " + WeaponRarityRules.GetDisplayName(pattern.requiredRarity);
        if (pattern.requiredWeaponLevel > 0)
            text += (text.Length > 0 ? "  ·  " : "Kilit: ") + "Sv. " + pattern.requiredWeaponLevel;
        return text.Length > 0 ? text : "Kilit";
    }

    private void Build()
    {
        Canvas canvas = TempoCanvasFactory.Create("Canvas", 190, transform);
        root = TempoCanvasFactory.Rect("Root", canvas.transform).gameObject;
        TempoCanvasFactory.Stretch((RectTransform)root.transform);
        KosuKit.Ground(root.transform, "seals", TempoUITheme.WithAlpha(TempoUITheme.Hex(0x6A4AA8), 0.45f));
        stage = KosuKit.Stage(root.transform);
        KosuKit.Header(stage, "Ölçü", "Kalıp Defteri");
        body = TempoCanvasFactory.Rect("Body", stage);
        TempoCanvasFactory.Stretch(body);
    }
}
