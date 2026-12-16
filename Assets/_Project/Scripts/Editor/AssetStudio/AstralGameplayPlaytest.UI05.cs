using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// UI-05 hedefli kabul (-tbUI05 -tbDonanSaniye), yalitilmis test oturumunda. Gercek akis: Insan rotasi (Demon King verildi →
/// ikinci karar → birak → Zaman Durdu → Secilmis Yol) ve Iblis rotasi (Heroine alindi → menusuz atlama → Kimsenin Silahi).
/// Senaryo yardimi olan goruntuler "onizleme" adini tasir (DevStory.Preview*; durum degistirmez). Zincir atlanir:
/// OpenWindow dogrudan cagrilir; Pencere'nin suresi, agir vurus ve sonuc kurallari oyunundur. UI-04'un acik kapi olcumu de
/// (kapi:yerVeTetikAyni:yan) burada kosar.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator UI05Scenario()
    {
        report["schema"] = "tb.ui05/1";
        uiShots = "Docs/AssetStudio/onizleme/unity/ui05";
        yield return Until(() => Player() != null && SaveManager.Instance != null, 60);
        UI05SavePeek();
        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(0.6);
        bool entered = DevSession.EnterTest(DevProfileKind.Bagimsiz, out string why);
        Check("ui05:testOturumu", entered && DevSession.IsTest, why);
        if (!entered) yield break;
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(0.4);
        Check("ui05:profil", UIAcceptanceKit.Seed(out string seed), seed);
        DonanSaniye.Ayar.perRunCap = 0;
        HeroFormState.SetForm(TempoBladeForm.None, false);
        if (!AstralGameplayLook.Wanted) yield return F8();

        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tbUI05Ayaz") >= 0)
        {
            yield return UI05Training();
            yield return UI05TrainingView();
            Check("ui05:gercekKayitDokunulmadi", DevFingerprint.Of(SaveManager.RealSaveDirectory) == DevSession.FingerprintAtEntry);
            Check("senaryoBitti", true);
            yield break;
        }
        yield return UI05Menu();
        SceneManager.LoadScene("Hub");
        yield return Until(() => SceneManager.GetActiveScene().name == "Hub" && HubManager.Instance != null && Player() != null, 30);
        yield return Seconds(0.8);
        yield return UI05Dialogue();
        yield return UI05Training();

        yield return UI05StartRun();
        yield return UI05Olcu();
        yield return UI05Companion();
        // Duzeltme turu: iki rotanin gercek boss akisi ve kapi olcumu ilk kosuda gecti; yalniz degisen ekranlar yeniden olculur.
        bool fix = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-tbUI05Duzeltme") >= 0;
        if (!fix) yield return UI04RDoors();
        yield return UI05Form();
        if (!fix)
        {
            yield return UI05HumanRoute();
            yield return UI05DemonRoute();
        }
        yield return UI05Previews();
        Check("ui05:gercekKayitDokunulmadi", DevFingerprint.Of(SaveManager.RealSaveDirectory) == DevSession.FingerprintAtEntry);
        Check("senaryoBitti", true);
    }

    private static IEnumerator UI05StartRun()
    {
        Check("ui05:kosuBasladi", DevProgress.StartRunFromHub(out string run), run);
        yield return Until(() => SceneManager.GetActiveScene().name == "Gameplay" && Player() != null && RoomManager.Instance != null && Living().Count > 0, 30);
        yield return Seconds(1.0);
        keepAlive = true;
        DevCharacterOps.SetInvulnerable(true, out _);
    }

    // ---------------------------------------------------------------- ana menu

    /// <summary>Kayit on izlemesi: formu okur, dosyaya dokunmaz; bozuk ve olmayan kayitta Karma'ya duser.</summary>
    private static void UI05SavePeek()
    {
        string dir = Path.Combine(Application.temporaryCachePath, "ui05peek");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "save.json");
        SaveData d = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(SaveManager.Instance.data));
        d.heroForm = TempoBladeForm.Demon.ToString();
        File.WriteAllText(path, JsonUtility.ToJson(d));
        string before = DevFingerprint.Of(dir);
        bool ok = SavePeek.FormIn(path) == TempoBladeForm.Demon;
        ok &= DevFingerprint.Of(dir) == before;
        File.WriteAllText(path, "{bozuk");
        before = DevFingerprint.Of(dir);
        ok &= SavePeek.FormIn(path) == TempoBladeForm.None && DevFingerprint.Of(dir) == before;
        ok &= SavePeek.FormIn(Path.Combine(dir, "yok.json")) == TempoBladeForm.None && Directory.GetFiles(dir).Length == 1;
        Directory.Delete(dir, true);
        Check("menu:kayitYalnizOkunur", ok);
    }

    private static IEnumerator UI05Menu()
    {
        string disk = DevFingerprint.Of(SaveManager.RealSaveDirectory), mem = JsonUtility.ToJson(SaveManager.Instance.data);
        SceneManager.LoadScene("MainMenu");
        yield return Until(() => SceneManager.GetActiveScene().name == "MainMenu" && Object.FindAnyObjectByType<TempoMenuList>() != null, 20);
        yield return Seconds(0.8);
        var back = Object.FindAnyObjectByType<TempoMenuBackdrop>();
        var list = Object.FindAnyObjectByType<TempoMenuList>();
        Check("menu:kuruldu", back != null && list != null && back.Shown == TempoBladeForm.None, back != null ? back.Shown.ToString() : "yok");
        if (back == null || list == null) yield break;
        Canvas canvas = back.GetComponentInParent<Canvas>(true);
        Check("menu:dortSatirIlkiSecili", list.GetComponentsInChildren<TempoMenuRow>(true).Length == 4 && list.Index == 0);
        Check("menu:eskiBaslikYok", !canvas.GetComponentsInChildren<Transform>(true).Any(t => t.name == "TempoBladeText" || t.name == "TempoTagline" || t.name == "TempoTitleRule"));
        bool same = DevFingerprint.Of(SaveManager.RealSaveDirectory) == disk && JsonUtility.ToJson(SaveManager.Instance.data) == mem;
        Check("menu:acilisKaydaYazmaz", same, FirstDiff(mem, JsonUtility.ToJson(SaveManager.Instance.data)));
        NoTruncation("menu", list);
        yield return UiPanel(back, "01_menu_None");
        AstralSliceInputRig.Tap(Key.DownArrow);
        for (int i = 0; i < 12; i++) yield return null;
        Check("menu:klavyeIleSecim", list.Index == 1, list.Index);
        HeroFormState.SetForm(TempoBladeForm.Human, false);
        yield return Seconds(0.3);
        Check("menu:insanTemasi", back.Shown == TempoBladeForm.Human);
        yield return UiPanel(back, "02_menu_Human");
        HeroFormState.SetForm(TempoBladeForm.Demon, false);
        yield return Seconds(0.3);
        Check("menu:iblisTemasi", back.Shown == TempoBladeForm.Demon);
        yield return UiPanel(back, "03_menu_Demon");
        HeroFormState.SetForm(TempoBladeForm.None, false);
        Check("menu:diskeYazmaz", DevFingerprint.Of(SaveManager.RealSaveDirectory) == disk);
    }

    // ---------------------------------------------------------------- diyalog

    /// <summary>Baslik Turkce buyuk harfle yazilir; noktali harf farki yok sayilir.</summary>
    private static bool ShowsTitle(Component root, string title)
    {
        string Flat(string x) => TurkishCase.Upper(x).Replace('İ', 'I');
        return root.GetComponentsInChildren<TMPro.TMP_Text>(false).Any(t => Flat(t.text) == Flat(title));
    }

    private static Component DialogueRoot => Object.FindAnyObjectByType<NpcDialoguePanel>();

    private static IEnumerator UI05Scene(string npc, string scene, DiyalogAilesi want, string shot, bool toChoice)
    {
        NpcBondState s = IliskiService.Data.Get(npc);
        s.pending.Clear();
        s.grudge = "";
        s.bond = 0; // siradaki kademe sahnesi kuyruga girip denenen sahnenin onune gecmesin
        s.tier = Mathf.Max(s.tier, (int)BondTier.Tanidik);
        if (!s.seen.Contains("altin:tanidik")) s.seen.Add("altin:tanidik");
        if (scene != null) { s.seen.Remove(scene); s.pending.Add(scene); }
        yield return Seconds(0.1);
        bool opened = NpcDialoguePanel.Open(npc);
        for (int i = 0; toChoice && i < 30 && NpcDialoguePanel.Current?.Current != null && !NpcDialoguePanel.Current.Current.IsChoice; i++) NpcDialoguePanel.Next();
        yield return null;
        DialogueStep step = NpcDialoguePanel.Current?.Current;
        Check("diyalog:aile:" + want, opened && step != null && NpcDialoguePanel.Family == want && (scene == null || NpcDialoguePanel.Current.SceneId == scene),
            NpcDialoguePanel.Current?.SceneId + " / " + NpcDialoguePanel.Family);
        if (step == null) yield break;
        Component root = DialogueRoot;
        // Gizli bilgi: gorunen her yazi ad, aile adi, tus ipucu ya da sahnenin kendi metnidir.
        string own = step.IsChoice ? string.Join("\n", step.choices.Select(c => c.text)) : step.text;
        string key = TempoKeybinds.KeyName(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Interact));
        var allowed = new HashSet<string> { HikayeRules.AileAdi(want), key, "Devam", "Esc", "Kapat", "Onayla", "Vazgeç", "1", "2", "3", "4" };
        DialogueScene data = scene != null ? IliskiService.Book(npc).Scene(scene) : null;
        string[] extra = root.GetComponentsInChildren<TMPro.TMP_Text>(false).Where(t => !string.IsNullOrEmpty(t.text) && !allowed.Contains(t.text)
            && !string.Equals(t.text, NpcIds.DisplayName(npc), System.StringComparison.OrdinalIgnoreCase) && !own.Contains(t.text)
            && (data == null || !data.steps.Any(x => x.text == t.text))).Select(t => t.text).ToArray();
        Check("diyalog:gizliBilgiYok:" + want, extra.Length == 0, string.Join(" | ", extra));
        NoTruncation("diyalog" + want, root);
        yield return UiComposite(shot);
    }

    private static IEnumerator UI05Dialogue()
    {
        IliskiSaveState all = IliskiService.Data;
        HubNpc near = HubNpc.Find(NpcIds.Elyra);
        if (near != null) Move(Player().transform, (Vector2)near.transform.position + new Vector2(-1.2f, -0.6f));
        yield return Seconds(1.0);
        yield return UI05Scene(NpcIds.Ebe, null, DiyalogAilesi.Gundelik, "07_gundelik_ebe", false);
        yield return Esc();
        Check("diyalog:escKapatir", !NpcDialoguePanel.IsOpen && !PauseOpen && !ModalUIManager.HasOpenModal);
        yield return UI05Scene(NpcIds.Elyra, "gumus:arasi-lilith", DiyalogAilesi.Gumus, "08_gumus_elyra", false);
        NpcDialoguePanel.Close();
        yield return null;
        yield return UI05Scene(NpcIds.Lilith, "altin:guven", DiyalogAilesi.Altin, "09_altin_lilith", true);
        NpcDialoguePanel.Close();
        yield return null;
        all.romance = "";
        all.Get(NpcIds.Lilith).tier = (int)BondTier.Guven;
        yield return UI05Scene(NpcIds.Lilith, "altin:romantizm-kal", DiyalogAilesi.Romantik, "10_romantik_lilith", true);
        NpcDialoguePanel.Close();
        yield return null;

        NpcBondState e = all.Get(NpcIds.Elyra);
        e.tier = (int)BondTier.Guven;
        all.romance = "";
        all.flags.Remove("romantizm-bitti:" + NpcIds.Elyra);
        yield return UI05Scene(NpcIds.Elyra, "altin:romantizm-kal", DiyalogAilesi.Romantik, "11a_romantik_elyra_adaysiz", true);
        DialogueStep step = NpcDialoguePanel.Current?.Current;
        int pick = step != null && step.IsChoice ? step.choices.FindIndex(c => c.Romantic) : -1;
        Check("romantik:secenekVar", pick >= 0);
        if (pick < 0) { NpcDialoguePanel.Close(); yield break; }
        string before = JsonUtility.ToJson(all);
        AstralSliceInputRig.Tap(pick == 0 ? Key.Digit1 : Key.Digit2);
        for (int i = 0; i < 12; i++) yield return null;
        Check("romantik:ilkGirdiAday", NpcDialoguePanel.Candidate == pick && NpcDialoguePanel.Current?.Current == step && JsonUtility.ToJson(all) == before, NpcDialoguePanel.Candidate);
        yield return UiComposite("11_romantik_elyra");
        yield return Esc();
        Check("romantik:escAdayiDusurur", NpcDialoguePanel.IsOpen && NpcDialoguePanel.Candidate < 0 && JsonUtility.ToJson(all) == before);
        Press(DialogueRoot, step.choices[pick].text);
        Button confirm = UiButton(DialogueRoot, "Onayla");
        Check("romantik:onayAyri", confirm != null && NpcDialoguePanel.Candidate == pick && JsonUtility.ToJson(all) == before);
        if (confirm != null) { confirm.onClick.Invoke(); confirm.onClick.Invoke(); }
        yield return null;
        Check("romantik:birKezUygulanir", all.romance == NpcIds.Elyra && NpcDialoguePanel.Current?.Current != step, all.romance);
        NpcDialoguePanel.Close();
        yield return null;
    }

    // ---------------------------------------------------------------- Ayaz

    private static IEnumerator UI05Training()
    {
        IliskiSaveState all = IliskiService.Data;
        all.formsLearned = 3;
        HubNpc ayaz = HubNpc.Find(NpcIds.Ayaz);
        if (ayaz != null) Move(Player().transform, (Vector2)ayaz.transform.position + new Vector2(-0.8f, -3.6f));
        yield return Seconds(1.0);
        Check("ayaz:basladi", TrainingArea.Begin());
        yield return Until(() => TrainingArea.Echo != null && TrainingArea.Hud != null, 3);
        if (TrainingArea.Hud == null || TrainingArea.Echo == null) yield break;
        TrainingArea.Echo.Stun(30f);
        yield return Seconds(0.3);
        AyazHud hud = TrainingArea.Hud;
        Check("ayaz:oyunSurer", !GamePause.IsPaused && !ModalUIManager.HasOpenModal && Time.timeScale == 1f);
        var bubble = Object.FindAnyObjectByType<IliskiBubble>();
        Check("ayaz:konusanAdi", bubble != null && Shows(bubble, NpcIds.DisplayName(NpcIds.Ayaz)), IliskiBubble.LastText);
        int id = ThreatBridge.EntityId(TrainingArea.Echo);
        for (int i = 0; i < 4; i++)
        {
            CombatCore.Publish(CombatFactKind.Parry, CombatCore.Facts.NewRoot(), 0f, 0, id, ThreatQuality.Normal, TrainingArea.Echo);
            yield return null;
        }
        HeroineFormInfo f = HeroineForms.AttackForm(HeroineForms.Current, 4);
        Check("ayaz:formVeSeri", hud.FormText == "5. Form · " + TurkishCase.Upper(f.name) && hud.SentenceText.Contains(f.sentence) && hud.StreakText == "4" && hud.LearnedText == "Öğrenilen 4 / 8",
            hud.FormText + " / " + hud.StreakText + " / " + hud.LearnedText);
        yield return UiComposite("25_ayaz");
        CombatCore.Publish(CombatFactKind.DamageTaken, CombatCore.Facts.NewRoot(), 1f, 0, id, ThreatQuality.Normal, TrainingArea.Echo);
        yield return null;
        Check("ayaz:darbeSeriyiSifirlarOgrenmeKalir", hud.StreakText == "0" && hud.LearnedText == "Öğrenilen 4 / 8" && all.formsLearned == 4, hud.StreakText + " / " + hud.LearnedText);
        NoTruncation("ayaz", hud);
        yield return Esc();
        Check("ayaz:escBirakir", !TrainingArea.Running && !PauseOpen);
        yield return null;
    }

    /// <summary>Ust sinirdaki ve normal kamerada serit ve balon oyuncuyu, Yanki'yi, Ayaz'i ve birbirini ortmez (-tbUI05Ayaz).</summary>
    private static IEnumerator UI05TrainingView()
    {
        HubNpc ayaz = HubNpc.Find(NpcIds.Ayaz);
        if (ayaz == null) { Check("ayaz:var", false); yield break; }
        float high = 0f;
        foreach (bool top in new[] { true, false })
        {
            string at = top ? "ustSinir" : "normal";
            IliskiService.Data.formsLearned = 3;
            // Hub kamerasinin sabit siniri yoktur; oyuncuyu olu bolgeyle izler. Ust sinir: oyuncu guneyden gelir ve olu bolgenin
            // ust kenarinda kalir (karakterler ekranin en ustunde). Normal: kamera ayni yerdeki oyuncuyu ortalar.
            Vector2 spot = (Vector2)ayaz.transform.position + new Vector2(-0.8f, -3.6f);
            if (top) { Move(Player().transform, spot + Vector2.down * 2.4f); yield return Seconds(2.0); }
            Move(Player().transform, spot);
            if (!top) Object.FindAnyObjectByType<Unity.Cinemachine.CinemachineCamera>().PreviousStateIsValid = false;
            yield return Seconds(1.5);
            float seen = UI05PlayerView();
            if (top) high = seen;
            Check("ayaz:kamera:" + at, top ? seen > 0.57f : high - seen > 0.02f, seen.ToString("F3"));
            if (!TrainingArea.Begin()) { Check("ayaz:basladi:" + at, false); yield break; }
            yield return Until(() => TrainingArea.Echo != null && TrainingArea.Hud != null, 3);
            TrainingArea.Echo.Stun(30f);
            for (int i = 0; i < 4; i++) { TrainingArea.Defended(); yield return null; }
            IliskiBubble.Show(ayaz.transform, IliskiBubble.LastText, 20f);
            yield return Seconds(0.7);
            AyazHud hud = TrainingArea.Hud;
            Rect strip = hud.StripRect, bubble = IliskiBubble.LastRect, view = ((RectTransform)hud.Canvas.transform).rect;
            view = new Rect(0f, 0f, view.width, view.height);
            Check("ayaz:balonAcikta:" + at, bubble.width > 0f && EgitimYerlesim.Overlap(bubble, strip) <= 0f && EgitimYerlesim.Overlap(bubble, hud.SentenceRect) <= 0f, bubble + " / serit " + strip);
            int n = 0;
            foreach (Transform t in TrainingArea.Actors)
            {
                Rect r = EgitimYerlesim.Actor(t, hud.Canvas);
                string who = new[] { "oyuncu", "yanki", "ayaz" }[n++];
                Check("ayaz:gorunur:" + who + ":" + at, r.width > 0f && EgitimYerlesim.Overlap(r, view) > r.width * r.height * 0.98f
                    && EgitimYerlesim.Overlap(r, strip) <= 0f && EgitimYerlesim.Overlap(r, bubble) <= 0f, r.ToString());
            }
            Check("ayaz:ucKisi:" + at, n == 3, n);
            NoTruncation("ayaz:" + at, hud);
            yield return UiComposite("25_ayaz_" + at + "_sonra");
            yield return Esc();
        }
    }

    /// <summary>Oyuncunun ekrandaki yuksekligi (0 alt, 1 ust).</summary>
    private static float UI05PlayerView() => IsoView.GameplayToScreen(Player().transform.position, 1f).y / Mathf.Max(1, IsoStage.ActiveCamera.pixelHeight);

    // ---------------------------------------------------------------- Olcu ve Vurgu, savas balonu

    private static IEnumerator UI05Olcu()
    {
        var tracker = Player().GetComponent<ComboPatternTracker>();
        foreach (EnemyBase e in Living()) e.Stun(20f);
        yield return Seconds(0.8);
        ComboPattern p = tracker.ActivePatterns.Where(x => x.notes.Length >= 2 && x.notes.Take(x.notes.Length - 1).All(n => n != ComboNote.Es)).OrderBy(x => x.notes.Length).FirstOrDefault();
        Check("olcu:kalipVar", p != null);
        if (p == null) yield break;
        for (int i = 0; i < p.notes.Length - 1; i++) tracker.PushExternalNote(p.notes[i]);
        yield return Seconds(0.3);
        OlcuKarti card = OlcuNabizHUD.Lesson;
        int done = p.notes.Length - 1;
        string next = UIIconIds.ActionLabel(p.notes[done]);
        Check("olcu:simdikiVeSiradaki", card != null && card.Visible && card.Progress == done + " / " + p.notes.Length + " · Sıradaki eylem " + next, card != null ? card.Progress : "yok");
        if (card == null) yield break;
        yield return UiComposite("26_olcu_vurgu");
        Check("olcu:modalDegil", !GamePause.IsPaused && !ModalUIManager.HasOpenModal);
        for (int i = 0; i < p.notes.Length - 1; i++) tracker.PushExternalNote(p.notes[i]);
        int seen = CombatCallout.Seen(OlcuKarti.LessonId);
        ComboAccent a = tracker.ConsumeAccentForAttack(out ComboPattern fired);
        yield return Seconds(0.3);
        Check("olcu:vurguGercekTetiklenir", a != null && fired != null && card.Progress.EndsWith("Tamamlandı") && CombatCallout.Seen(OlcuKarti.LessonId) == seen + 1, fired?.displayName + " / " + card.Progress);
        Check("olcu:degerVeriden", fired != null && card.Values != "" && card.Values == HikayeRules.VurguDegerleri(fired.accent.damageMultiplier, fired.accent.stabilityMultiplier,
            fired.accent.rangeBonus, fired.accent.tempoGain, fired.accent.breaksGuard), card.Values);
        NoTruncation("olcu", card);
        yield return UiComposite("26b_vurgu_tetiklendi");
    }

    private static IEnumerator UI05Companion()
    {
        if (CompanionField.Current == null) { Check("balon:yoldasAlani", false); yield break; }
        int count = IliskiBubble.ShownCount;
        CompanionAgent mate = CompanionAgent.Spawn(NpcIds.Elyra, CompanionField.Current, Player().transform.position + new Vector3(1.8f, 0.4f, 0f));
        yield return Seconds(0.35);
        var bubble = Object.FindAnyObjectByType<IliskiBubble>();
        Check("balon:yoldasAdiVeSatiri", IliskiBubble.ShownCount > count && bubble != null && Shows(bubble, NpcIds.DisplayName(NpcIds.Elyra)) && Shows(bubble, IliskiBubble.LastText), IliskiBubble.LastText);
        NoTruncation("balon", bubble);
        yield return UiComposite("12_savas_ici");
        Object.Destroy(mate.gameObject);
        yield return null;
    }

    // ---------------------------------------------------------------- KIM OLACAKSIN?

    private static IEnumerator UI05Form()
    {
        HeroFormState.SetForm(TempoBladeForm.None, false);
        RunManager run = RunManager.Instance;
        int rooms = run.TotalRoomCount, changes = 0;
        System.Action<TempoBladeForm, TempoBladeForm> count = (from, to) => changes++;
        HeroFormState.OnFormChanged += count;
        Check("form:gercekAkisAcar", DevStory.RunBigBossFlow(out string why) && FormChoiceUI.Instance.IsShowing, why);
        FormChoiceUI ui = FormChoiceUI.Instance;
        if (ui == null || !ui.IsShowing) yield break;
        yield return Seconds(0.3);
        Check("form:adaysizOnayYok", UiButton(ui, "Onayla") == null && Shows(ui, "Önce bir yol seç") && GamePause.IsPaused && ModalUIManager.HasOpenModal);
        NoTruncation("form", ui);
        yield return UiPanel(ui, "04_form_None");
        yield return Esc();
        Check("form:escKapatmaz", ui.IsShowing && !PauseOpen && changes == 0);
        Press(ui, "BOYNUZU KIR");
        Press(ui, "BOYNUZU KIR");
        Check("form:adayKararDegil", ui.Candidate == TempoBladeForm.Human && changes == 0 && !HeroFormState.HasChosen && UiButton(ui, "Onayla · İNSAN") != null);
        yield return UiPanel(ui, "05_form_Human");
        yield return Esc();
        Check("form:escAdayiDusurur", ui.IsShowing && ui.Candidate == TempoBladeForm.None && changes == 0 && !PauseOpen);
        Press(ui, "KANINA TESLİM OL");
        yield return UiPanel(ui, "06_form_Demon");
        Check("form:vazgec", ui.Candidate == TempoBladeForm.Demon && Press(ui, "Vazgeç") && ui.Candidate == TempoBladeForm.None && changes == 0);
        Press(ui, "BOYNUZU KIR");
        Button ok = UiButton(ui, "Onayla");
        ok.onClick.Invoke();
        int after = run.TotalRoomCount;
        ok.onClick.Invoke();
        yield return Seconds(0.3);
        Check("form:birKezUygulanir", changes == 1 && HeroFormState.IsHuman && run.routeStarted && after > rooms && run.TotalRoomCount == after, changes + ", oda " + rooms + " -> " + run.TotalRoomCount);
        Check("form:durumTemiz", !ui.IsShowing && !GamePause.IsPaused && !ModalUIManager.HasOpenModal && Time.timeScale == 1f);
        HeroFormState.OnFormChanged -= count;
    }

    // ---------------------------------------------------------------- ebeveynler

    private static IEnumerator UI05Jump(RoomSO room, string where)
    {
        RoomManager old = RoomManager.Instance;
        Check("oda:" + where, DevStory.JumpToRoom(DevStory.IndexOf(room), out string why), why);
        yield return Until(() => RoomManager.Instance != null && RoomManager.Instance != old && Player() != null && Living().Count > 0, 25);
        yield return Seconds(0.6);
        DevCharacterOps.SetInvulnerable(true, out _);
        yield return ReachBoss();
    }

    /// <summary>Faz 3'e indirir, Saniye Ani'ni olcer ve zincir baslayinca Pencere'yi acar (zincir atlanir).</summary>
    private static IEnumerator UI05Moment(EnemyBoss boss, HikayeKisi who, string shot)
    {
        var script = (ParentScript)boss.Script;
        yield return DropToPhase(boss, 0.6f, 1);
        yield return Seconds(0.5);
        yield return DropToPhase(boss, 0.3f, 2);
        yield return Until(() => SecondMoment.Active, 5);
        yield return Seconds(0.9);
        var moment = Object.FindAnyObjectByType<SecondMoment>();
        Check("an:" + who, SecondMoment.Active && Time.timeScale == 0f && script.Kisi == who && SecondMoment.ShownLine == script.LastMomentLine && Shows(moment, script.SpeakerName),
            script.SpeakerName + ": " + SecondMoment.ShownLine);
        NoTruncation("an" + who, moment);
        yield return UiPanel(moment, shot);
        yield return Until(() => script.ChainRunning, 10);
        Check("an:kendiligindenSurer:" + who, script.ChainRunning && !SecondMoment.Active && Time.timeScale == 1f && !GamePause.IsPaused);
        typeof(ParentScript).GetMethod("OpenWindow", Hidden).Invoke(script, null);
        yield return null;
    }

    private static IEnumerator UI05Window(EnemyBoss boss, string who, string shot)
    {
        var script = (ParentScript)boss.Script;
        PencereOverlay o = PencereOverlay.Current;
        Check("pencere:acik:" + who, script.Window.Open && o != null && o.WindowShown && o.Line == boss.LastSaidLine && Shows(o, script.SpeakerName), o != null ? o.Line : "katman yok");
        if (o == null) yield break;
        Check("pencere:modalDegil:" + who, !GamePause.IsPaused && !ModalUIManager.HasOpenModal && Time.timeScale == 1f
            && o.GetComponentsInChildren<Button>(true).Length == 0 && o.GetComponentsInChildren<GraphicRaycaster>(true).All(r => !r.enabled));
        Vector2 at = Player().transform.position;
        float moved = 0f;
        foreach (Key k in new[] { Key.S, Key.W })
        {
            if (moved > 0.15f) break;
            AstralSliceInputRig.Hold(k, true);
            yield return Seconds(0.35);
            AstralSliceInputRig.Hold(k, false);
            moved = Vector2.Distance(at, Player().transform.position);
        }
        Check("pencere:oyuncuYurur:" + who, moved > 0.15f, moved.ToString("F2"));
        float hp = boss.BossHealth;
        boss.TakeDamage(BossHit(40f, false));
        Check("pencere:hafifVurusEtkisiz:" + who, Mathf.Approximately(hp, boss.BossHealth) && script.Window.Open);
        NoTruncation("pencere" + who, o);
        yield return UiComposite(shot);
    }

    private static IEnumerator UI05HumanRoute()
    {
        RunManager run = RunManager.Instance;
        RouteDefinition route = RouteFlow.CurrentRoute;
        if (route == null) { Check("insan:rota", false); yield break; }
        yield return UI05Jump(route.parentBossRoom, "demonKing");
        EnemyBoss boss = LivingBoss();
        Check("insan:ilkEbeveyn", boss != null && boss.Script is DemonKingScript);
        if (boss == null || !(boss.Script is ParentScript dk)) yield break;
        yield return UI05Moment(boss, HikayeKisi.DemonKing, "15_saniye_demon_king");
        yield return UI05Window(boss, "DemonKing", "16_pencere_demon_king");
        yield return Until(() => run.parentRecord.firstParent != ParentWindowOutcome.None, 6);
        Check("insan:pencereGecti", run.parentRecord.firstParent == ParentWindowOutcome.Given && run.routeSecondChoice == RouteSecondChoice.None, run.parentRecord.firstParent);
        yield return Until(() => StoryPanelUI.Instance != null && StoryPanelUI.Instance.IsShowing, 15);
        StoryPanelUI ui = StoryPanelUI.Instance;
        bool open = ui != null && ui.IsShowing;
        Check("karar:gercekKosulla", open && ui.Presentation.sahne == HikayeSahnesi.Karar && !ui.Presentation.iblis && ShowsTitle(ui, route.parentDefeatedTitle));
        if (!open) yield break;
        yield return Seconds(0.3);
        int rooms = run.TotalRoomCount;
        Check("karar:ayriOnay", UiButton(ui, "Onayla") == null && GamePause.IsPaused);
        NoTruncation("karar", ui);
        yield return UiPanel(ui, "17a_karar_Human_adaysiz");
        Press(ui, route.killOptionLabel);
        Press(ui, route.killOptionLabel);
        Check("karar:adayKararDegil", ui.Candidate == 0 && run.routeSecondChoice == RouteSecondChoice.None && run.TotalRoomCount == rooms);
        yield return Esc();
        Check("karar:escAdayiDusurur", ui.IsShowing && ui.Candidate == -1 && !PauseOpen && run.routeSecondChoice == RouteSecondChoice.None);
        Press(ui, route.killOptionLabel);
        Check("karar:vazgec", Press(ui, "Vazgeç") && ui.Candidate == -1);
        Press(ui, route.spareOptionLabel);
        yield return UiPanel(ui, "17_karar_Human");
        Button ok = UiButton(ui, "Onayla");
        ok.onClick.Invoke();
        int after = run.TotalRoomCount;
        ok.onClick.Invoke();
        yield return null;
        Check("karar:birKezUygulanir", run.routeSecondChoice == RouteSecondChoice.SpareOther && after > rooms && run.TotalRoomCount == after, rooms + " -> " + after);

        // Birakildi: Zaman Durdu hemen ardindan gelir.
        Check("yansima:gercekGecis", ui.IsShowing && ui.Presentation.sahne == HikayeSahnesi.Yansima && ShowsTitle(ui, route.finalBossIntroTitle));
        yield return Seconds(1.2);
        Button next = UiButton(ui, "Devam");
        Check("yansima:tekDevam", ui.GetComponentsInChildren<Button>(false).Length == 1 && next != null);
        GameObject bar = GameObject.Find("BossHealthBar");
        Check("yansima:bossBariYok", LivingBoss() == null && (bar == null || !bar.GetComponentsInChildren<CanvasGroup>().Any(g => g.alpha > 0.01f)), bar != null ? "bar nesnesi etkin" : "bar yok");
        NoTruncation("yansima", ui);
        yield return UiPanel(ui, "18_yansima_Human");
        yield return Esc();
        Check("yansima:escGecmez", ui.IsShowing && !PauseOpen);
        next.onClick.Invoke();
        next.onClick.Invoke();
        yield return Seconds(0.5);
        Check("yansima:birKez", !ui.IsShowing && !GamePause.IsPaused && !ModalUIManager.HasOpenModal && run.TotalRoomCount == after);
        yield return UI05RealEnding(route, false, "22_son_Human_Spare_gercek");
    }

    /// <summary>Son bossu gercekten yener; son yalniz o zaman acilir, bekleyince kapanmaz, bir kez kapanir ve kosu raporu gelir.</summary>
    private static IEnumerator UI05RealEnding(RouteDefinition route, bool kill, string shot)
    {
        string who = HeroFormState.Current + (kill ? ":oldur" : ":birak");
        yield return UI05Jump(route.finalBossRoom, "sonBoss:" + who);
        StoryPanelUI ui = StoryPanelUI.EnsureInstance();
        Check("son:bossYasarkenYok:" + who, LivingBoss() != null && !ui.IsShowing);
        yield return ClearRoom("sonBoss:" + who);
        yield return Until(() => ui.IsShowing, 12);
        string title = kill ? route.endingKillTitle : route.endingSpareTitle;
        Check("son:gercekSonuc:" + who, ui.IsShowing && ui.Presentation.sahne == HikayeSahnesi.Son && ui.Presentation.oldurdu == kill && ShowsTitle(ui, title), title);
        if (!ui.IsShowing) yield break;
        yield return Seconds(2.5);
        yield return Esc();
        Check("son:kendiligindenKapanmaz:" + who, ui.IsShowing && ui.GetComponentsInChildren<Button>(false).Length == 1);
        yield return UiPanel(ui, shot);
        int runs = SaveManager.Instance.data.totalRunsPlayed;
        Button end = UiButton(ui, "Son");
        end.onClick.Invoke();
        end.onClick.Invoke();
        yield return Until(() => Shows(GameObject.Find("SavasinYankilariCanvas")?.transform, "Zafer"), 12);
        Component yanki = GameObject.Find("SavasinYankilariCanvas")?.transform;
        Check("son:kosuBirKezBiter:" + who, !ui.IsShowing && SaveManager.Instance.data.totalRunsPlayed == runs + 1, runs + " -> " + SaveManager.Instance.data.totalRunsPlayed);
        Press(yanki, "Hub'a Dön");
        yield return Until(() => SceneManager.GetActiveScene().name == "Hub" && HubManager.Instance != null && Player() != null, 20);
        yield return Seconds(0.6);
    }

    private static IEnumerator UI05DemonRoute()
    {
        yield return UI05StartRun();
        RunManager run = RunManager.Instance;
        HeroFormState.SetForm(TempoBladeForm.Demon, false);
        bool began = DevStory.RunBigBossFlow(out string why);
        Check("iblis:rotaBasladi", began && run.routeStarted && !(FormChoiceUI.Instance != null && FormChoiceUI.Instance.IsShowing), why);
        RouteDefinition route = RouteFlow.CurrentRoute;
        yield return UI05Jump(route.parentBossRoom, "heroine");
        EnemyBoss boss = LivingBoss();
        Check("iblis:ilkEbeveyn", boss != null && boss.Script is HeroineScript);
        if (boss == null || !(boss.Script is ParentScript h)) yield break;
        yield return UI05Moment(boss, HikayeKisi.Heroine, "13_saniye_heroine");
        yield return UI05Window(boss, "Heroine", "14_pencere_heroine");
        for (int i = 0; i < 8 && boss != null && !boss.IsDead && h.Window.Open; i++)
        {
            boss.TakeDamage(BossHit(Mathf.Max(30f, boss.BossMaxHealth * 0.25f), true));
            yield return Seconds(0.1);
        }
        yield return Seconds(0.3);
        Check("pencere:alindi", run.parentRecord.firstParent == ParentWindowOutcome.Taken && run.routeSecondChoice == RouteSecondChoice.KillOther, run.parentRecord.firstParent + " / " + run.routeSecondChoice);
        Check("pencere:kesilenCumle", PencereOverlay.Current != null && !PencereOverlay.Current.WindowShown && PencereOverlay.Current.Line == HeroineFormChain.WindowLineCut,
            PencereOverlay.Current != null ? PencereOverlay.Current.Line : "katman yok");
        yield return UiComposite("14b_pencere_alindi");
        yield return ClearRoom("heroine");
        yield return Seconds(3.0);
        Check("karar:pencereOldurduyseAtlanir", !(StoryPanelUI.Instance != null && StoryPanelUI.Instance.IsShowing) && RoomClear());
        Check("pencere:katmanKalmaz", PencereOverlay.Current == null);
        yield return UI05RealEnding(route, true, "23_son_Demon_Kill_gercek");
    }

    // ---------------------------------------------------------------- senaryo yardimiyla goruntuler

    private static IEnumerator UI05Previews()
    {
        string state = RunManager.Instance != null ? RunManager.Instance.routeSecondChoice.ToString() : "";
        foreach (bool demon in new[] { false, true })
            foreach (bool kill in new[] { true, false })
            {
                TempoBladeForm f = demon ? TempoBladeForm.Demon : TempoBladeForm.Human;
                yield return UI05Preview(DevStory.PreviewEnding(f, kill, out _), (demon ? kill ? "23o" : "24" : kill ? "21" : "22o") + "_son_" + f + (kill ? "_Kill" : "_Spare") + "_onizleme");
            }
        yield return UI05Preview(DevStory.PreviewSecondChoice(TempoBladeForm.Human, out _), "17o_karar_Human_onizleme");
        yield return UI05Preview(DevStory.PreviewSecondChoice(TempoBladeForm.Demon, out _), "19_karar_Demon_onizleme");
        yield return UI05Preview(DevStory.PreviewFinalIntro(TempoBladeForm.Human, out _), "18o_yansima_Human_onizleme");
        yield return UI05Preview(DevStory.PreviewFinalIntro(TempoBladeForm.Demon, out _), "20_yansima_Demon_onizleme");
        Check("onizleme:durumDegismez", (RunManager.Instance != null ? RunManager.Instance.routeSecondChoice.ToString() : "") == state && !GamePause.IsPaused && !ModalUIManager.HasOpenModal);
    }

    private static IEnumerator UI05Preview(bool shown, string shot)
    {
        StoryPanelUI ui = StoryPanelUI.Instance;
        bool open = shown && ui != null && ui.IsShowing;
        Check("onizleme:" + shot, open);
        if (!open) yield break;
        bool choice = ui.Presentation.sahne == HikayeSahnesi.Karar;
        if (choice) Press(ui, DevStory.Route(ui.Presentation.iblis ? TempoBladeForm.Demon : TempoBladeForm.Human).spareOptionLabel);
        yield return Seconds(1.1);
        RouteDefinition r = DevStory.Route(ui.Presentation.iblis ? TempoBladeForm.Demon : TempoBladeForm.Human);
        string title = choice ? r.parentDefeatedTitle : ui.Presentation.sahne == HikayeSahnesi.Yansima ? r.finalBossIntroTitle
            : ui.Presentation.oldurdu ? r.endingKillTitle : r.endingSpareTitle;
        Check("baslik:" + shot, ShowsTitle(ui, title), title);
        NoTruncation(shot, ui);
        yield return UiPanel(ui, shot);
        Press(ui, choice ? "Onayla" : "Kapat");
        yield return null;
        yield return null;
    }
}
