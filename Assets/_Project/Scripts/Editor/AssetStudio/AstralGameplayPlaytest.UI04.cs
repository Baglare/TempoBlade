using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// UI-04 hedefli kabul (-tbUI04 -tbDonanSaniye): sekiz ekran ailesi tek kosuda, Developer Mode'un yalitilmis test
/// oturumunda. Hub: Nabiz Odasi, Kalip Defteri, TempoPedia, DENE. Kosu: Muhurdar kapilari (secim odul vermez, oda bitince tek
/// odul), armagan karti, NEFES AL, Donan Saniye (K59/K60), gercek olumle Savasin Yankilari. Kareler UI-04 klasorune yazilir.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static string uiShots = "Docs/AssetStudio/onizleme/unity/ui03e"; // UI-03E: ayni senaryo + P26–P32 (UI03E.cs)

    private static IEnumerator UI04Scenario()
    {
        report["schema"] = "tb.ui04/1";
        uiShots = "Docs/AssetStudio/onizleme/unity/ui04";
        yield return Until(() => Player() != null && SaveManager.Instance != null, 60);
        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(1.0);
        bool entered = DevSession.EnterTest(DevProfileKind.Bagimsiz, out string why);
        Check("ui04:testOturumu", entered && DevSession.IsTest, why);
        if (!entered) yield break;
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(1.0);
        Check("ui04:profil", UIAcceptanceKit.Seed(out string seed), seed);
        DonanSaniye.Ayar.perRunCap = 0; // dogal an karelere karismasin; anlar PlayForTest ile acilir
        yield return Seconds(0.3);

        if (!AstralGameplayLook.Wanted) yield return F8(); // oyuncunun gordugu gorunum (batch kapali baslar)
        yield return Seconds(1.0);
        UI04Art();
        yield return UI04Nabiz();
        yield return UI04Kalip();
        yield return UI04Pedia();
        yield return UI04Trial();

        Check("ui04:kosuBasladi", DevProgress.StartRunFromHub(out string run), run);
        yield return Until(() => SceneManager.GetActiveScene().name == "Gameplay" && Player() != null && RoomManager.Instance != null && Living().Count > 0, 30);
        yield return Seconds(1.5);
        keepAlive = true;
        yield return UI04Doors();
        yield return UI04Pause();
        yield return UI04Moment();
        yield return UI04Report();
        Check("ui04:gercekKayitDokunulmadi", DevFingerprint.Of(SaveManager.RealSaveDirectory) == DevSession.FingerprintAtEntry);
        Check("senaryoBitti", true);
    }

    // ---------------------------------------------------------------- yardimcilar

    /// <summary>Kaydin yazilip geri okunmus hali. Test oturumu bilerek bellekte kalir (SaveManager.IsSandboxed), diske yazilmaz.</summary>
    private static SaveData Reloaded() => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(SaveManager.Instance.data));

    private static string FirstDiff(string a, string b)
    {
        int i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        return i == a.Length && i == b.Length ? "ayni" : a.Substring(Mathf.Max(0, i - 60), Mathf.Min(90, a.Length - Mathf.Max(0, i - 60)));
    }

    private static string LabelOf(Button b)
    {
        TMPro.TMP_Text t = b.GetComponentInChildren<TMPro.TMP_Text>(true);
        return t != null ? t.text : "";
    }

    private static Button UiButton(Component root, string label) => root == null ? null
        : root.GetComponentsInChildren<Button>(false).FirstOrDefault(b => LabelOf(b).StartsWith(label, StringComparison.Ordinal));

    /// <summary>Gorunen dugmeye oyuncu gibi basar: kapali dugme basilmis sayilmaz.</summary>
    private static bool Press(Component root, string label)
    {
        Button b = UiButton(root, label);
        if (b == null || !b.interactable) return false;
        b.onClick.Invoke();
        return true;
    }

    private static bool Shows(Component root, string text) => root != null
        && root.GetComponentsInChildren<TMPro.TMP_Text>(false).Any(t => t.text != null && t.text.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);

    /// <summary>Gorunen hicbir yazi kutusundan tasip kirpilmasin (tasma: TMP tercih edilen boyu kutuyu asar ve kirpma acik).</summary>
    private static void NoTruncation(string name, Component root)
    {
        string[] cut = root == null ? new[] { "panel yok" } : root.GetComponentsInChildren<TMPro.TMP_Text>(false)
            .Where(t => t.isActiveAndEnabled && !string.IsNullOrEmpty(t.text) && t.isTextTruncated).Select(t => t.text).Take(5).ToArray();
        Check("ui04:yaziKesilmez:" + name, cut.Length == 0, string.Join(" | ", cut));
    }

    // ---------------------------------------------------------------- sanat eslemesi

    private static void UI04Art()
    {
        var missing = new List<string>();
        void Need(string key) { if (KosuKit.Art(key) == null) missing.Add(key); }
        foreach (BoonDef b in SealBoonCatalog.All) if (KosuKit.BoonArt(b.id) == null) missing.Add("boon:" + b.id);
        for (int k = 0; k < 4; k++) if (KosuKit.Crest(k) == null) missing.Add("muhurdar:" + k);
        foreach (PediaPage p in TempoPediaCatalog.Pages) foreach (string key in PediaListRules.Art(p)) Need(key);
        foreach (string s in new[] { "parrier", "dancer", "berserker", "spacer", "clasher", "opportunist" }) Need(YankiArtRules.Style(s));
        foreach (bool win in new[] { false, true }) foreach (string f in new[] { null, "human", "demon" }) Need(YankiArtRules.Hero(win, f));
        foreach (CombatFactKind k in Enum.GetValues(typeof(CombatFactKind))) if (RunReportBuilder.IsListedMistake(k)) Need(YankiArtRules.Mistake(k));
        foreach (PulseTokenId t in PulseTokens.All) if (UIIconCatalog.Get(UIIconIds.Pulse(t)) == null) missing.Add("jeton:" + t);
        foreach (string key in new[] { "p33_portal", "p33_aperture", "p35_page", "p35_quill", "p36_lens", "p39_ring_human", "p39_ring_demon" }) Need(key);
        Check("ui04:sanatEslemesi", missing.Count == 0 && SealBoonCatalog.All.Count() == 18, missing.Count == 0 ? "18 armagan, tam" : string.Join(", ", missing));
    }

    // ---------------------------------------------------------------- R15 Nabiz Odasi

    private static string Ring(PulseHeart h) => string.Join(",", PulseRingRules.LoadSteps(h));

    private static IEnumerator UI04Nabiz()
    {
        SaveData data = SaveManager.Instance.data;
        data.humanHeartAwakened = false;
        data.humanHeartEvents = 7;
        NabizOdasiPanel.Open();
        yield return Seconds(0.3);
        NabizOdasiPanel panel = Find<NabizOdasiPanel>();
        Check("nabiz:acildi", NabizOdasiPanel.IsPanelOpen && ModalUIManager.HasOpenModal);
        Check("nabiz:temizTaslaktaKaydetKapali", !panel.Dirty && UiButton(panel, "Kaydet") != null && !UiButton(panel, "Kaydet").interactable);

        // Vazgec: uzunluk ve jeton degisikligi kayda gecmez.
        string ring0 = Ring(PulseHeart.Demon);
        int start = panel.DraftLength;
        for (int i = 0; i < 4; i++) Press(panel, "+");
        Check("nabiz:ustSinir", panel.DraftLength == 5 && !UiButton(panel, "+").interactable, start + " -> " + panel.DraftLength);
        for (int i = 0; i < 6; i++) Press(panel, "−");
        Check("nabiz:altSinir", panel.DraftLength == PulseRing.MinSteps && !UiButton(panel, "−").interactable, panel.DraftLength);
        while (panel.DraftLength < 4) Press(panel, "+");
        yield return Esc();
        Check("nabiz:escTaslagiAtar", !NabizOdasiPanel.IsPanelOpen && Ring(PulseHeart.Demon) == ring0 && !ModalUIManager.HasOpenModal, ring0);

        // Plak: ilk basis yalniz sorar, onay bir plak harcar ve jetonu kalici acar; tekrar harcanmaz.
        PulseTokenId locked = PulseTokens.All.First(t => t != PulseTokenId.Es && PulseTokenLibrarySO.Get(t).UsableByDemon && !PulseRingRules.IsUnlocked(PulseHeart.Demon, t));
        string plak = ItemIds.PlakFor(locked.ToString());
        if (InventoryService.GetCount(plak) == 0) DevProgress.AddItemPersistent(plak, 2, out _);
        int plak0 = InventoryService.GetCount(plak);
        NabizOdasiPanel.Open();
        yield return Seconds(0.2);
        ClickToken(panel, locked);
        Check("nabiz:kilitliJetonHalkayaGirmez", !panel.Dirty);
        yield return UiPanel(panel, "11b_nabiz_plak");
        Check("nabiz:plakOnceSorar", Press(panel, PulseTokens.DisplayName(locked) + " Plağı") && panel.PlakAsked && InventoryService.GetCount(plak) == plak0
            && !PulseRingRules.IsUnlocked(PulseHeart.Demon, locked), plak0);
        yield return UiPanel(panel, "11c_nabiz_plak_onay");
        Check("nabiz:plakVazgec", Press(panel.GetComponentsInChildren<RectTransform>(false).First(r => r.name == "Detay"), "Vazgeç") && !panel.PlakAsked && InventoryService.GetCount(plak) == plak0);
        Press(panel, PulseTokens.DisplayName(locked) + " Plağı");
        bool spent = Press(panel, "Plağı Harca");
        SaveData again = Reloaded();
        Check("nabiz:plakTekHarcama", spent && InventoryService.GetCount(plak) == plak0 - 1 && PulseRingRules.IsUnlocked(PulseHeart.Demon, locked)
            && again != null && again.inventory.GetCount(plak) == plak0 - 1 && !PulseRingRules.TryUnlockWithPlak(locked) && InventoryService.GetCount(plak) == plak0 - 1,
            plak0 + " -> " + InventoryService.GetCount(plak));

        // Kaydet: degisiklik acar, tek yazim, diske gecer.
        while (panel.DraftLength < 4 && Press(panel, "+")) { }
        ClickSlot(panel, 3);
        ClickToken(panel, locked);
        Check("nabiz:degisiklikKaydetiAcar", panel.Dirty && UiButton(panel, "Kaydet").interactable);
        yield return UiPanel(panel, "11_nabiz_iblis");
        NoTruncation("nabizIblis", panel);
        Press(panel, "İnsan Kalbi");
        Check("nabiz:uykuda", Shows(panel, "Uykuda") && Shows(panel, "7 / 10") && UiButton(panel, "Kaydet") == null && UiButton(panel, "Geri") != null);
        yield return UiPanel(panel, "14_nabiz_uykuda");
        Press(panel, "İblis Kalbi");
        bool saved = Press(panel, "Kaydet");
        again = Reloaded();
        Check("nabiz:kaydet", saved && !NabizOdasiPanel.IsPanelOpen && PulseRingRules.LoadSteps(PulseHeart.Demon)[2] == locked
            && again != null && again.pulseRing.steps.Contains(locked.ToString()), Ring(PulseHeart.Demon));

        // Insan Kalbi uyanik.
        data.humanHeartAwakened = true;
        NabizOdasiPanel.Open();
        yield return Seconds(0.2);
        Press(panel, "İnsan Kalbi");
        Check("nabiz:kanliKabulYazmaz", !Shows(panel, "Kanlı Kabul"));
        ClickSlot(panel, 2);
        ClickToken(panel, PulseTokenId.Durus);
        yield return UiPanel(panel, "12_nabiz_insan");
        NoTruncation("nabizInsan", panel);
        yield return Esc();

        // Iblis formu: Muhur varken ikincil kalp aciktir ama Cakisma uretmez; yokken muhurlu ve salt okunur.
        Check("nabiz:form", DevCharacterOps.ChooseForm(TempoBladeForm.Demon, out string formWhy), formWhy);
        string human0 = Ring(PulseHeart.Human);
        if (InventoryService.GetCount(ItemIds.EbeveynMuhru) == 0) DevProgress.AddItemPersistent(ItemIds.EbeveynMuhru, 1, out _);
        NabizOdasiPanel.Open();
        yield return Seconds(0.2);
        Press(panel, "İnsan Kalbi");
        ClickToken(panel, PulseTokenId.Nefes);
        Check("nabiz:ikincilCakismaKapali", UiButton(panel, "Kaydet") != null && Shows(panel, "İkincil kalp"));
        yield return Esc();
        InventoryService.TrySpend(ItemIds.EbeveynMuhru, InventoryService.GetCount(ItemIds.EbeveynMuhru));
        NabizOdasiPanel.Open();
        yield return Seconds(0.2);
        Press(panel, "İnsan Kalbi");
        Check("nabiz:muhurluSaltOkunur", Shows(panel, "Mühürlü") && Shows(panel, "Gerekli eşya") && UiButton(panel, "Kaydet") == null && UiButton(panel, "+") == null
            && Ring(PulseHeart.Human) == human0, human0);
        yield return UiPanel(panel, "13_nabiz_muhurlu");
        Press(panel, "Geri");
        Check("nabiz:geriKapatir", !NabizOdasiPanel.IsPanelOpen && !ModalUIManager.HasOpenModal);
    }

    private static void ClickToken(Component panel, PulseTokenId t) => ClickNamed(panel, "Jeton_" + t);
    private static void ClickSlot(Component panel, int number) => ClickNamed(panel, "Slot" + number);

    private static void ClickNamed(Component panel, string name)
    {
        Button b = panel.GetComponentsInChildren<Button>(false).FirstOrDefault(x => x.name == name);
        Check("tiklama:" + name, b != null);
        if (b != null) b.onClick.Invoke();
    }

    // ---------------------------------------------------------------- R10 Kalip Defteri

    private static IEnumerator UI04Kalip()
    {
        KalipDefteriPanel panel = Find<KalipDefteriPanel>();
        Check("kalip:panel", panel != null);
        if (panel == null) yield break;
        string before = JsonUtility.ToJson(SaveManager.Instance.data);
        Call(panel, "TryOpen");
        yield return Seconds(0.3);
        Check("kalip:acildi", panel.IsOpen && !string.IsNullOrEmpty(panel.SelectedPattern), panel.SelectedPattern);
        yield return UiPanel(panel, "04_kalip_defteri");
        NoTruncation("kalip", panel);
        PlayerController mover = Object.FindAnyObjectByType<PlayerController>();
        Check("kalip:hareketKilitli", mover != null && !mover.canMove);
        yield return Esc();
        Check("kalip:escKapatir", !panel.IsOpen && mover != null && mover.canMove && !ModalUIManager.HasOpenModal);
        Check("kalip:bakmakKayitDegistirmez", JsonUtility.ToJson(SaveManager.Instance.data) == before);
    }

    // ---------------------------------------------------------------- R11 TempoPedia

    private static IEnumerator UI04Pedia()
    {
        TempoPediaSaveState s = TempoPediaBook.State;
        s.SetFlag(PediaRules.SeenFlag("Enemy_Melee"));
        s.Add(PediaRules.KillKey("Enemy_Melee"), 16);
        s.SetFlag(PediaRules.SeenFlag("Enemy_Dasher"));
        Check("pedia:acildi", TempoPediaPanel.Open("dusman.Enemy_Melee"));
        yield return Seconds(0.3);
        Component root = TempoPediaPanel.Root != null ? TempoPediaPanel.Root.transform : null;
        yield return UiPanel(root, "05_tempopedia");
        NoTruncation("pedia", root);
        PediaPage open = TempoPediaCatalog.Get("dusman.Enemy_Melee");
        PediaPage locked = TempoPediaCatalog.Pages.First(p => p.category == open.category && !PediaRules.PageOpen(p, s));
        Check("pedia:aramaBulur", TempoPediaPanel.Filter(open.title, false) >= 1, open.title);
        Check("pedia:spoilerKorunur", TempoPediaPanel.Filter(locked.title, false) == 0 && TempoPediaPanel.Filter("", false) > 0 && !Shows(root, locked.title), locked.title);
        int all = TempoPediaPanel.Filter("", false), unread = TempoPediaPanel.Filter("", true);
        Check("pedia:okunmamisSuzgeci", unread <= all && all > 0, unread + " / " + all);
        TempoPediaPanel.Filter("", false);
        TempoPediaPanel.ShowPage(locked.id);
        yield return null;
        bool leaked = locked.lines.Any(l => Shows(root, l.text));
        Check("pedia:kilitliSayfaYaziVermez", !leaked && TempoPediaPanel.CurrentPageId != locked.id, locked.id + " -> " + TempoPediaPanel.CurrentPageId);
        yield return UiPanel(root, "05b_tempopedia_kilitli");
        yield return Esc();
        Check("pedia:escKapatir", !TempoPediaPanel.IsOpen && !ModalUIManager.HasOpenModal);
    }

    // ---------------------------------------------------------------- R13 DENE (K63)

    private static IEnumerator UI04Trial()
    {
        PediaTrial trial = TempoPediaCatalog.Trials.First(t => t.id == TempoPediaCatalog.TrialParry);
        string before = JsonUtility.ToJson(TempoPediaBook.State);
        bool began = TempoPediaTrials.Begin(trial);
        yield return Until(() => TempoPediaTrials.CurrentEcho != null, 3);
        yield return Seconds(0.8);
        EnemyBase echo = TempoPediaTrials.CurrentEcho;
        Check("dene:basladi", began && echo != null && echo.EnemyData.damage == 0f && !GamePause.IsPaused);
        if (echo == null) yield break;
        EnemyBase other = SpawnDummy((Vector2)Player().transform.position + new Vector2(-3f, 0f));
        yield return Until(() => other != null && EnemyBase.ActiveEnemies.Contains(other), 2);
        var counted = (Action<string, CombatFact>)typeof(TempoPediaBook).GetField("Counted", Hidden | System.Reflection.BindingFlags.Static).GetValue(null);
        counted(trial.counter, new CombatFact { kind = CombatFactKind.Parry, enemyId = ThreatBridge.EntityId(other) });
        int foreign = TempoPediaTrials.Progress;
        counted(trial.counter, new CombatFact { kind = CombatFactKind.Parry, enemyId = ThreatBridge.EntityId(echo) });
        Check("dene:K63YalnizKendiYankisi", foreign == 0 && TempoPediaTrials.Progress == 1, foreign + " / " + TempoPediaTrials.Progress);
        if (other != null) Object.Destroy(other.gameObject);
        yield return null;
        Transform hud = GameObject.Find("TempoPediaTrialHud")?.transform;
        Check("dene:hud", Shows(hud, "1 / " + trial.target) && hud.GetComponent<CanvasGroup>() != null && !hud.GetComponent<CanvasGroup>().blocksRaycasts);
        NoTruncation("dene", hud);
        yield return UiComposite("07_dene");
        yield return Esc();
        Check("dene:escBirakir", !TempoPediaTrials.Active && !PauseOpen && GameObject.Find("TempoPediaTrialHud") == null);
        Check("dene:birakmakOgrenmeYazmaz", JsonUtility.ToJson(TempoPediaBook.State) == before);
    }

    // ---------------------------------------------------------------- R07–R08 Muhurdar kapilari ve armagan

    private static IEnumerator UI04Doors()
    {
        SealBoonRun.ResetRun();
        SealBoonRun.SeedForTest(7);
        TempoManager.Instance.SetTempoImmediate(97f, true);
        yield return ClearRoom("ui04");
        yield return Until(() => SealBoonRun.Doors.Keys.Any(d => d != null && d.State == RewardDoor.DoorState.Unlocked), 10);
        TempoManager.Instance.SetTempoImmediate(97f, true);
        SealBoonRun.AssignDoors(RoomManagerDoors(), PossibleRewards(), true);
        var seal = SealBoonRun.Doors.FirstOrDefault(d => d.Value.offer == SealBoonRun.Offer.Seal && d.Key.State == RewardDoor.DoorState.Unlocked);
        Check("kapi:muhurVar", seal.Key != null, string.Join(" | ", SealBoonRun.Doors.Select(d => d.Value.offer.ToString())));
        if (seal.Key == null) yield break;
        Transform pc = Player().transform;
        Vector2 at = seal.Key.transform.position;
        Vector2 inward = ((Vector2)pc.position - at).normalized;
        Move(pc, at + inward * 4.6f);
        yield return Seconds(2.2);
        Check("kapi:kemerKurulu", AstralRoom.Current != null && AstralRoom.Current.Seals.Any(x => x.ShownKeeper >= 0) && RoomManagerDoors().Any(AstralSeal.Has));
        BoonDef offered = SealBoonCatalog.Get(seal.Value.boon);
        Check("kapi:uzakYazi", SealBoonView.LastFar.ContainsKey(seal.Key) && SealBoonView.LastFar[seal.Key].Contains(offered.name), SealBoonView.LastFar.Count);
        yield return UiComposite("01c_kapilar_yan_duvar");
        Move(pc, at + inward * 2.3f);
        yield return Seconds(1.2);
        Check("kapi:yakinKart", SealBoonView.NearVisible && SealBoonView.LastNear.ContainsKey(seal.Key) && SealBoonView.LastNear[seal.Key].Contains(offered.name));
        yield return UiComposite("01d_kapi_yakin_yan_duvar");

        // K26: secim odul vermez; odul sonraki oda temizlenince ve tek kez gelir.
        RoomManager oldRoom = RoomManager.Instance;
        seal.Key.InteractDoor(pc.gameObject);
        seal.Key.InteractDoor(pc.gameObject); // ikinci basis etkisiz
        Check("kapi:secimOdulVermez", SealBoonRun.Owned.Count == 0);
        yield return Until(() => RoomManager.Instance != null && RoomManager.Instance != oldRoom && Player() != null && Living().Count > 0, 20);
        yield return Seconds(1.0);
        Check("kapi:odaBaslarkenOdulYok", SealBoonRun.Owned.Count == 0 && !SealBoonView.GrantVisible);
        yield return ClearRoom("ui04odul");
        yield return Until(() => SealBoonRun.Owned.Count > 0, 5);
        Check("armagan:odaBitinceGelir", SealBoonRun.Owned.Count == 1 && SealBoonRun.Has(offered.id), string.Join(",", SealBoonRun.Owned.Keys));
        yield return Seconds(0.4);
        Check("armagan:kart", SealBoonView.GrantVisible);
        yield return UiComposite("02_armagan");
        int cleared = RunManager.Instance.roomsCleared;
        BoonRarity got = SealBoonRun.Owned[offered.id];
        Check("armagan:tekrarVerilmez", !SealBoonRun.Grant(offered.id, BoonRarity.Efsane) && SealBoonRun.Owned.Count == 1 && SealBoonRun.Owned[offered.id] == got
            && RunManager.Instance.roomsCleared == cleared, got);
        yield return Seconds(4.2);
        Check("armagan:kartKapanir", !SealBoonView.GrantVisible);

        // Ikinci odanin kapilari arka duvarda: kemerler cepheden gorunur. Kare icin T3 gorusuyle yeniden dagitilir.
        TempoManager.Instance.SetTempoImmediate(97f, true);
        SealBoonRun.AssignDoors(RoomManagerDoors(), PossibleRewards(), true);
        var front = SealBoonRun.Doors.Where(d => d.Value.offer == SealBoonRun.Offer.Seal && d.Key.State == RewardDoor.DoorState.Unlocked)
            .Select(d => d.Key).FirstOrDefault();
        if (front == null || Player() == null) { Check("kapi:arkaDuvar", false); yield break; }
        Vector2 centre = Vector2.zero;
        foreach (RewardDoor d in SealBoonRun.Doors.Keys) centre += (Vector2)d.transform.position / SealBoonRun.Doors.Count;
        Move(Player().transform, centre + Vector2.down * 4.2f);
        yield return Seconds(2.5);
        yield return UiComposite("01_kapilar");
        Move(Player().transform, (Vector2)front.transform.position + Vector2.down * 2.3f);
        yield return Seconds(1.5);
        Check("kapi:arkaDuvar", SealBoonView.NearVisible && SealBoonRun.Owned.Count == 1);
        yield return UiComposite("01b_kapi_yakin");
    }

    private static void Move(Transform t, Vector2 to)
    {
        t.position = new Vector3(to.x, to.y, t.position.z);
        Rigidbody2D rb = t.GetComponent<Rigidbody2D>();
        if (rb != null) { rb.position = to; rb.linearVelocity = Vector2.zero; }
    }

    // ---------------------------------------------------------------- R09 NEFES AL

    private static IEnumerator UI04Pause()
    {
        BoonId[] extra = { BoonId.AsiliAn, BoonId.Kivilcim, BoonId.KoroKalkani, BoonId.KuyuAgzi, BoonId.GeriSarma };
        for (int i = 0; i < extra.Length; i++) if (!SealBoonRun.Has(extra[i])) SealBoonRun.Grant(extra[i], (BoonRarity)(i % 4));
        yield return Seconds(0.2);
        int owned = SealBoonRun.Owned.Count;
        yield return Esc();
        // TempoPedia taramasi (0,x sn'de bir) az once verilen armaganlari "kesfedildi" yazar: ornekten once bitsin, yoksa fark
        // duraklatma ekranina yazilir.
        Find<TempoPediaBook>().Scan();
        string save = JsonUtility.ToJson(SaveManager.Instance.data);
        TempoPausePanel pause = TempoPausePanel.Instance;
        Check("nefes:acildi", PauseOpen && pause != null && pause.RunView != null && Time.timeScale == 0f);
        if (pause == null || pause.RunView == null) yield break;
        Check("nefes:armaganGizli", !SealBoonView.GrantVisible && !SealBoonView.NearVisible);
        pause.SelectBoon(BoonId.KoroKalkani);
        yield return null;
        Check("nefes:secim", pause.SelectedBoon == BoonId.KoroKalkani && Shows(pause.RunView, SealBoonCatalog.Get(BoonId.KoroKalkani).name));
        NoTruncation("nefes", pause.RunView);
        yield return UiComposite("03_nefes_al");
        Check("nefes:ayarlar", Press(pause.RunView, "Ayarlar") && pause.IsSettingsOpen);
        yield return Esc();
        Check("nefes:ayarlardanGeri", !pause.IsSettingsOpen && PauseOpen && pause.RunView != null && pause.SelectedBoon == BoonId.KoroKalkani);
        string after = JsonUtility.ToJson(SaveManager.Instance.data); // ekran acikken: oyun akisi karismaz
        yield return Esc();
        Check("nefes:devam", !PauseOpen && !GamePause.IsPaused);
        Check("nefes:bakmakDegistirmez", SealBoonRun.Owned.Count == owned && after == save, FirstDiff(save, after));
        yield return Seconds(0.4);
    }

    // ---------------------------------------------------------------- R12 Donan Saniye (K59, K60)

    private static EnemyBase Nearest() => Living().OrderBy(x => Vector2.Distance(x.transform.position, Player().transform.position)).FirstOrDefault();

    private static IEnumerator UI04Moment()
    {
        SealBoonRun.ResetRun();
        yield return StartRoom("Room_01.asset", null);
        EnemyBase e = Nearest();
        if (e != null) Move(Player().transform, (Vector2)e.transform.position + Vector2.right * 2.4f);
        yield return Seconds(1.5);
        e = Nearest();
        DonanSaniyeAn a = DonanSaniyeRules.Get(DonanSaniyeRules.Er);
        TempoPediaSaveState s = TempoPediaBook.State;
        DonanSaniyeRules.ResetShown(s, SaveManager.Instance.data.totalRunsPlayed);
        int success = DonanSaniyeRules.Successes(a, s);
        bool learned = DonanSaniyeRules.Learned(a, s), was = TempoSettings.DonanSaniyeOtomatik;
        float type = DonanSaniye.Ayar.typeSeconds;
        if (was) TempoSettings.DonanSaniyeOtomatik = false;
        DonanSaniye.Ayar.typeSeconds = 600f;
        Check("donan:basladi", e != null && DonanSaniye.PlayForTest(a.id, e) && GamePause.IsPaused);
        yield return DsWait(0.8, 8);
        Check("donan:yaziSuruyor", DonanSaniye.Active && !DonanSaniye.TextComplete);
        AstralSliceInputRig.Tap(Key.Space);
        yield return Until(() => DonanSaniye.TextComplete || !DonanSaniye.Active, 3);
        yield return DsWait(0.8, 8);
        Check("donan:K59ilkBasisYalnizTamamlar", DonanSaniye.Active && DonanSaniye.TextComplete && GamePause.IsPaused);
        NoTruncation("donan", DonanSaniye.ViewCanvas);
        yield return UiComposite("06_donan_saniye");
        AstralSliceInputRig.Tap(Key.Space);
        yield return Until(() => !DonanSaniye.Active, 3);
        Check("donan:K59ayriBasisKapatir", !DonanSaniye.Active);
        yield return Seconds(1.2);
        Check("donan:zamanDoner", !GamePause.IsPaused && Time.timeScale > 0f, Time.timeScale);
        Check("donan:K60gosterilmekOgrenmekDegil", DonanSaniyeRules.Shown(a, s) && DonanSaniyeRules.Successes(a, s) == success && DonanSaniyeRules.Learned(a, s) == learned
            && DonanSaniyeRules.LearnThreshold(a) == 3, success + " basari");
        DonanSaniye.PlayForTest(DonanSaniyeRules.Kizil, Living().FirstOrDefault());
        yield return DsWait(0.6, 6);
        yield return Esc();
        yield return Until(() => !DonanSaniye.Active, 2);
        Check("donan:K59escHemenKapatir", !DonanSaniye.Active && !PauseOpen);
        DonanSaniye.Ayar.typeSeconds = type;
        if (was) TempoSettings.DonanSaniyeOtomatik = true;
        yield return Seconds(1.0);
    }

    // ---------------------------------------------------------------- R14 Savasin Yankilari

    private static IEnumerator UI04Report()
    {
        // Gercek olgu yolundan ornek telemetri; kosu gercek olumle biter.
        EnemyBase e = Living().FirstOrDefault();
        void Pub(CombatFactKind k, int n) { for (int i = 0; i < n; i++) CombatCore.Publish(k, CombatCore.Facts.NewRoot(), 10f, 0, 0, ThreatQuality.None, e); }
        Pub(CombatFactKind.ParryFailed, 4);
        Pub(CombatFactKind.DodgeFailed, 2);
        Pub(CombatFactKind.PerfectParry, 3);
        Pub(CombatFactKind.Parry, 5);
        Pub(CombatFactKind.LastMomentDodge, 2);
        InventoryService.AddToRun(ItemIds.PlakFor(PulseTokenId.Patlama.ToString()), 1);
        yield return Seconds(0.4);
        SaveData data = SaveManager.Instance.data;
        int runs = data.totalRunsPlayed;
        yield return UI04End(runs);
        GameObject go = GameObject.Find("SavasinYankilariCanvas");
        Component canvas = go != null ? go.transform : null;
        Check("yanki:olumdeAcilir", canvas != null && Shows(canvas, "DÜŞTÜN") && data.totalRunsPlayed == runs + 1, runs + " -> " + data.totalRunsPlayed);
        if (canvas == null) yield break;
        Check("yanki:dugmelerAcik", UiButton(canvas, "Hub'a Dön")?.interactable == true && UiButton(canvas, "Ana Menü")?.interactable == true);
        yield return Seconds(1.5);
        yield return UiPanel(canvas, "08_yankilar_genel");
        NoTruncation("yankiGenel", canvas);
        string save = JsonUtility.ToJson(data);
        Press(canvas, "Gelişim");
        yield return null;
        Check("yanki:cezaAyri", SavasinYankilariPanel.Tab == 1 && Shows(canvas, "Nominal ceza") && Shows(canvas, "Engellenen ceza") && Shows(canvas, "Gerçek kayıp"));
        yield return UiPanel(canvas, "09b_yankilar_gelisim_olum");
        NoTruncation("yankiGelisim", canvas);
        Press(canvas, "Savaş Analizi");
        yield return null;
        Check("yanki:gercekHata", Shows(canvas, RunReportBuilder.LabelFor(CombatFactKind.ParryFailed)) && Shows(canvas, "4 kez"));
        yield return UiPanel(canvas, "10_yankilar_analiz");
        NoTruncation("yankiAnaliz", canvas);
        for (int i = 0; i < 6; i++) SavasinYankilariPanel.ShowTab(i % 3);
        yield return Esc();
        Check("yanki:sekmeIslemTekrarlamaz", JsonUtility.ToJson(data) == save && data.totalRunsPlayed == runs + 1 && !PauseOpen && GamePause.IsPaused);

        bool left = Press(canvas, "Hub'a Dön");
        yield return Until(() => SceneManager.GetActiveScene().name == "Hub" && HubManager.Instance != null, 20);
        yield return Seconds(1.0);
        Check("yanki:hubaDoner", left && SceneManager.GetActiveScene().name == "Hub" && Time.timeScale == 1f && !ModalUIManager.HasOpenModal, Time.timeScale);

        // Zafer: ikinci gercek kosu; oda temizlenir, sonra RoomManager'in son odada yaptigi iki cagri (EndRun + GameOver) yapilir.
        DevProgress.StartRunFromHub(out _);
        yield return Until(() => SceneManager.GetActiveScene().name == "Gameplay" && Player() != null && RoomManager.Instance != null && Living().Count > 0, 30);
        yield return Seconds(1.0);
        keepAlive = true;
        runs = data.totalRunsPlayed;
        e = Living().FirstOrDefault();
        Pub(CombatFactKind.PerfectParry, 6);
        Pub(CombatFactKind.LastMomentDodge, 4);
        InventoryService.AddToRun(ItemIds.PlakFor(PulseTokenId.Yanki.ToString()), 1);
        yield return ClearRoom("ui04zafer");
        EconomyManager.Instance.EndRun(true, false);
        GameManager.Instance.SetState(GameManager.GameState.GameOver);
        yield return Until(() => Shows(GameObject.Find("SavasinYankilariCanvas")?.transform, "Zafer"), 12); // onceki kosunun gizli tuvali sayilmaz
        yield return Seconds(1.5);
        go = GameObject.Find("SavasinYankilariCanvas");
        canvas = go != null ? go.transform : null;
        Check("yanki:zaferTekBitis", data.totalRunsPlayed == runs + 1, runs + " -> " + data.totalRunsPlayed);
        Check("yanki:zafer", Shows(canvas, "ZAFER"));
        yield return UiPanel(canvas, "08b_yankilar_zafer");
        SavasinYankilariPanel.ShowTab(1);
        yield return Seconds(0.2);
        yield return UiPanel(canvas, "09_yankilar_gelisim");
        NoTruncation("yankiZafer", canvas);
    }

    private static IEnumerator UI04End(int runs)
    {
        keepAlive = false;
        PlayerCombat pc = Player();
        pc.currentHealth = 1f;
        pc.TakeDamage(100000f);
        yield return Until(() => GameObject.Find("SavasinYankilariCanvas") != null, 12);
        yield return Seconds(0.6);
    }
}
