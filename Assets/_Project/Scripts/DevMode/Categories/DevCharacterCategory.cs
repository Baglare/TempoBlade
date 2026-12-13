#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Developer Mode kategorisi: Karakter. Can, gard, Tempo, form ve eylem durumu; silah katalogu (kusanma, nadirlik, seviye,
/// Yemin, kit yetenegi); perk agaclari ve uzmanliklar; Olcu/Vurgu, Nabiz ve Cakisma. Incelemede salt okunur; degisiklikler
/// yalniz test oturumunda ve oyunun kendi yollariyla (DevCharacterOps).
/// </summary>
public sealed class DevCharacterCategory : DevCategory
{
    public override string Title => "Karakter";

    private int tab;
    private string weaponFilter = "";
    private Vector2 weaponScroll, perkScroll;
    private int weaponSel = -1;
    private int treeSel;
    private float healthEdit = -1f, tempoEdit = -1f;

    public override void AlwaysTick()
    {
        DevCharacterOps.Tick();
    }

    public override void OnSessionEnd()
    {
        DevCharacterOps.EndSession();
    }

    public override void Draw()
    {
        DevGui.Title("Karakter");
        tab = DevGui.Tabs(tab, "Durum", "Silah", "Gelişim", "Ölçü & Nabız");
        switch (tab)
        {
            case 0: DrawState(); break;
            case 1: DrawWeapons(); break;
            case 2: DrawTrees(); break;
            default: DrawOlcuNabiz(); break;
        }
    }

    private static void Res(bool ok, string reason) => DevGui.Result(ok, reason);

    // ───────────────────────── Durum ─────────────────────────

    private void DrawState()
    {
        PlayerCombat pc = DevPlayer.Combat;
        if (pc == null) { DevGui.Note("Sahnede oyuncu yok (ana menüde oyuncu doğmaz)."); DrawFormOnly(); return; }
        PlayerController ctl = DevPlayer.Controller;
        PlayerActionDriver drv = DevPlayer.Driver;
        float now = CombatCore.Now;

        DevGui.Sec("Can");
        DevGui.Row("Can", pc.currentHealth.ToString("0.#") + " / " + pc.maxHealth.ToString("0.#") + (pc.IsDead ? "  (ölü)" : ""));
        if (healthEdit < 0f) healthEdit = pc.currentHealth;
        healthEdit = DevGui.MutSlider("Yeni can", healthEdit, 1f, Mathf.Max(1f, pc.maxHealth));
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Canı yaz")) Res(DevCharacterOps.SetHealth(healthEdit, out string r1), r1);
        if (DevGui.MutBtn("Doldur")) { Res(DevCharacterOps.SetHealth(pc.maxHealth, out string r2), r2); healthEdit = pc.maxHealth; }
        if (DevGui.Btn("Şu anki")) healthEdit = pc.currentHealth;
        GUILayout.EndHorizontal();

        DevGui.Sec("Gard");
        if (drv != null)
        {
            PlayerGuard g = drv.Guard;
            DevGui.Row("Gard", g.Value(now).ToString("0.#") + " / " + g.Max.ToString("0.#") + (g.Holding ? " · tutuluyor" : "") + (drv.IsGuarding ? " · savunmada" : ""));
            DevGui.Row("Kırılma", g.BreakCount.ToString());
            if (DevGui.MutBtn("Gardı doldur (PlayerGuard.Reset)")) Res(DevCharacterOps.FillGuard(out string r), r);
        }
        else DevGui.Note("PlayerActionDriver yok: gard ölçülemedi.");

        DevGui.Sec("Tempo");
        TempoManager tm = TempoManager.Instance;
        if (tm != null)
        {
            DevGui.Row("Tempo", tm.tempo.ToString("0.#") + " / " + tm.maxTempo.ToString("0") + " · " + tm.CurrentTier
                + " (eşik " + tm.tier1Start.ToString("0") + "/" + tm.tier2Start.ToString("0") + "/" + tm.tier3Start.ToString("0") + ")");
            if (tempoEdit < 0f) tempoEdit = tm.tempo;
            tempoEdit = DevGui.MutSlider("Yeni tempo", tempoEdit, 0f, tm.maxTempo);
            GUILayout.BeginHorizontal();
            if (DevGui.MutBtn("Tempoyu yaz")) Res(DevCharacterOps.SetTempo(tempoEdit, out string r), r);
            for (int t = 0; t < 4; t++)
                if (DevGui.MutBtn("T" + t, 40)) { Res(DevCharacterOps.SetTier(t, out string r), r); tempoEdit = tm.tempo; }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Kademeyi tut:", DevGui.Small, GUILayout.Width(110));
            for (int t = -1; t < 4; t++)
            {
                string label = t < 0 ? "Bırak" : "T" + t;
                if (DevCharacterOps.HoldTier == t) label = "[" + label + "]";
                if (DevGui.MutBtn(label, 56)) Res(DevCharacterOps.SetHoldTier(t, out string r), r);
            }
            GUILayout.EndHorizontal();
            DevGui.Note("Tutma, düşüş ya da ceza tempoyu kademeden çıkarınca her karede kademeye geri yazar (SetTempoImmediate).");
        }
        else DevGui.Note("TempoManager yok: bu sahnede Tempo çalışmıyor.");

        DrawFormOnly();

        DevGui.Sec("Durumlar");
        DevGui.Row("Ölü / canlı", pc.IsDead ? "ölü" : "canlı");
        DevGui.Row("Bitirici", pc.IsFinisherActive ? (pc.IsFinisherExecuting ? "yürüyor" : "açık") : "yok");
        if (ctl != null)
        {
            DevGui.Row("Hareket durumu", ctl.currentState.ToString());
            DevGui.Row("Sendeleme", ctl.IsExternallyStaggered ? "evet" : "hayır");
            DevGui.Row("Hareket kilidi", ctl.IsMovementLocked ? "evet" : "hayır");
            DevGui.Row("Dokunulmaz", (ctl.IsInvulnerable ? "evet" : "hayır") + (ctl.IsDashInvulnerable ? " (Dash penceresi)" : "")
                + (DevCharacterOps.Invulnerable ? " · test bağışıklığı açık" : ""));
            bool inv = DevGui.MutToggle(DevCharacterOps.Invulnerable, "Test bağışıklığı (PlayerController.IsInvulnerable bayrağı)");
            if (inv != DevCharacterOps.Invulnerable) Res(DevCharacterOps.SetInvulnerable(inv, out string r), r);
        }
        DevGui.Row("Ölü/sendelemiş yazma", "Yok: ölüm ve sendeleme yalnız hasar akışıyla oluşur; güvenli bir yazma yolu olmadığı için düğme konmadı.");

        DevGui.Sec("Eylem şeritleri (CombatCore.Actions)");
        ActionResolver ar = CombatCore.Actions;
        DrawLane("El", ar.Hand, now);
        DrawLane("Hareket", ar.Move, now);
        DevGui.Row("Tampon", ar.BufferedKind == ActionKind.None ? "boş" : ar.BufferedKind.ToString());
        DevGui.Row("Kilit", ar.AnyLocked(now) ? "var (en geç saldırı " + (ar.EarliestLegal(ActionKind.Attack, now) - now).ToString("0.000") + " sn)" : "yok");
        DevGui.Row("Sonraki saldırı", Mathf.Max(0f, pc.NextAttackReadyTime - Time.time).ToString("0.000") + " sn");
    }

    private static void DrawLane(string name, ActionTimeline lane, float now)
    {
        if (!lane.Running) { DevGui.Row(name, "boş"); return; }
        ActionSpec s = lane.Spec;
        DevGui.Row(name, lane.Kind + " · " + lane.PhaseAt(now) + " · #" + lane.Serial + " · " + ((now - lane.StartTime) * 1000f).ToString("0") + " ms / "
            + (s.Total * 1000f).ToString("0") + " ms (hazırlık " + (s.windup * 1000f).ToString("0") + ", etkin " + (s.active * 1000f).ToString("0")
            + ", toparlanma " + (s.recovery * 1000f).ToString("0") + ")");
    }

    private static void DrawFormOnly()
    {
        DevGui.Sec("Form");
        DevGui.Row("Form", HeroFormState.HasChosen ? HeroFormState.Current.ToString() : "seçilmedi (karma)");
        HeroFormTuningSO ft = Resources.Load<HeroFormTuningSO>(HeroFormTuningSO.ResourcePath);
        GUILayout.BeginHorizontal();
        if (!HeroFormState.HasChosen)
        {
            if (DevGui.MutBtn("İnsan seç")) Res(DevCharacterOps.ChooseForm(TempoBladeForm.Human, out string r), r);
            if (DevGui.MutBtn("İblis seç")) Res(DevCharacterOps.ChooseForm(TempoBladeForm.Demon, out string r), r);
        }
        else
        {
            if (DevGui.MutBtn("Çatlak Ayna (" + (ft != null ? ft.crackedMirrorGoldCost.ToString() : "?") + " altın)")) Res(DevCharacterOps.SwapFormPaid(out string r), r);
            if (DevGui.MutBtn("Altınsız çevir")) Res(DevCharacterOps.SwapFormFree(out string r), r);
        }
        GUILayout.EndHorizontal();
        DevGui.Note("Çevirme, eski formun perk'lerini iade eder (HeroFormSwap ile aynı adımlar). Test profili diske yazmaz.");
    }

    // ───────────────────────── Silah ─────────────────────────

    private void DrawWeapons()
    {
        PlayerCombat pc = DevPlayer.Combat;
        IReadOnlyList<DevWeaponCatalog.Entry> all = DevWeaponCatalog.All;
        DevGui.Sec("Kuşanılan");
        if (pc != null && pc.currentWeapon != null)
        {
            WeaponSO w = pc.currentWeapon;
            DevGui.Row("Silah", w.DisplayName + " [" + WeaponKeyResolver.KeyOf(w) + "] · " + w.weaponType);
            DevGui.Row("Seviye / nadirlik", pc.CurrentWeaponLevel + " · " + WeaponRarityRules.GetDisplayName(pc.CurrentWeaponRarity));
            WeaponResolvedStats st = DevHitboxView.ResolvedStats(pc);
            DevGui.Row("Çözülmüş", "hasar " + st.damage.ToString("0.#") + " · hız " + st.attackRate.ToString("0.##") + " · erişim " + (st.attackOffset + st.range).ToString("0.##")
                + " · yay " + st.arcDegrees.ToString("0") + "° · ağır eşik " + st.heavyHitThreshold.ToString("0.##"));
            WeaponKitController kit = DevPlayer.Kit;
            if (kit != null)
            {
                DevGui.Row("Kit", string.IsNullOrEmpty(kit.ActiveKitId) ? "yok" : kit.ActiveKitId);
                if (!string.IsNullOrEmpty(kit.StatusLine)) DevGui.Row("Kit durumu", kit.StatusLine);
                DevGui.Row("Yetenek", string.IsNullOrEmpty(kit.AbilityName) ? "yok" : kit.AbilityName + (kit.AbilityUnlocked ? "" : " (kilitli: Efsanevi+)")
                    + (kit.AbilityRemaining > 0f ? " · bekleme " + kit.AbilityRemaining.ToString("0.0") + " sn" : ""));
                if (DevGui.MutBtn("Yeteneği kullan")) Res(DevCharacterOps.UseAbility(out string r), r);
            }
        }
        else DevGui.Note(pc == null ? "Sahnede oyuncu yok." : "Silah kuşanılmamış.");

        DevGui.Sec("Katalog (" + all.Count + ")");
        GUILayout.BeginHorizontal();
        if (DevGui.Btn("Yenile", 70)) { DevWeaponCatalog.Refresh(); weaponSel = -1; }
        DevGui.Note("Kaynaklar: WeaponDatabase, ParentWeapons, bellekteki WeaponSO" +
#if UNITY_EDITOR
            ", proje varlıkları (editör)" +
#endif
            ".");
        GUILayout.EndHorizontal();
        weaponSel = DevGui.Picker(all as IList<DevWeaponCatalog.Entry> ?? new List<DevWeaponCatalog.Entry>(all), e => e.Label, ref weaponFilter, ref weaponScroll, weaponSel, 150f);
        if (weaponSel < 0 || weaponSel >= all.Count) return;
        DevWeaponCatalog.Entry sel = all[weaponSel];
        WeaponSO sw = sel.weapon;
        string key = sel.key;
        DevGui.BeginBox();
        DevGui.Row("Seçili", sw.DisplayName + " [" + key + "] · kaynak " + sel.source + (sel.inDatabase ? "" : " · WeaponDatabase'te yok (sahne yüklenince kuşanma korunmaz)"));
        WeaponRarity rar = WeaponProgressionService.GetWeaponRarity(sw);
        int level = SaveManager.Instance != null && SaveManager.Instance.data != null ? SaveManager.Instance.data.GetWeaponLevel(key) : -1;
        DevGui.Row("Kayıtta", "nadirlik " + WeaponRarityRules.GetDisplayName(rar) + " · seviye " + (level >= 0 ? level.ToString() : "Ölçülemedi (kayıt yok)")
            + " (bant " + WeaponRarityRules.GetLevelFloor(rar) + "-" + WeaponRarityRules.GetLevelCap(rar) + ")");
        if (DevGui.MutBtn("Kuşan")) Res(DevCharacterOps.EquipWeapon(sw, out string r), r);

        GUILayout.BeginHorizontal();
        GUILayout.Label("Nadirlik:", DevGui.Small, GUILayout.Width(70));
        foreach (WeaponRarity x in (WeaponRarity[])System.Enum.GetValues(typeof(WeaponRarity)))
        {
            string label = WeaponRarityRules.GetDisplayName(x);
            if (x == rar) label = "[" + label + "]";
            if (DevGui.MutBtn(label)) Res(DevCharacterOps.SetRarity(sw, x, out string r), r);
        }
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("Seviye:", DevGui.Small, GUILayout.Width(70));
        if (DevGui.MutBtn("-", 30)) Res(DevCharacterOps.SetLevel(sw, level - 1, out string r), r);
        GUILayout.Label(level.ToString(), DevGui.Body, GUILayout.Width(30));
        if (DevGui.MutBtn("+", 30)) Res(DevCharacterOps.SetLevel(sw, level + 1, out string r), r);
        if (DevGui.MutBtn("Bant tavanı")) Res(DevCharacterOps.SetLevel(sw, WeaponRarityRules.GetLevelCap(rar), out string r), r);
        GUILayout.EndHorizontal();

        string oath = WeaponProgressionService.GetActiveOathId(sw);
        DevGui.Row("Yemin", string.IsNullOrEmpty(oath) ? "yok" : oath + (rar < WeaponRarity.Efsanevi ? " (Efsanevi altında uygulanmaz)" : ""));
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Yeminsiz")) Res(DevCharacterOps.SetOath(sw, "", out string r), r);
        foreach (OathOption o in WeaponProgressionService.GetOathOptions(sw))
        {
            if (o == null) continue;
            string label = (o.id == oath ? "[" : "") + (string.IsNullOrEmpty(o.displayName) ? o.id : o.displayName) + (o.id == oath ? "]" : "");
            if (DevGui.MutBtn(label)) Res(DevCharacterOps.SetOath(sw, o.id, out string r), r);
        }
        GUILayout.EndHorizontal();
        string kitId = WeaponKitCatalog.KitIdForWeapon(key);
        DevGui.Row("Kit", string.IsNullOrEmpty(kitId) ? "yok" : kitId);
        DevGui.EndBox();
    }

    // ───────────────────────── Gelisim ─────────────────────────

    private void DrawTrees()
    {
        SkillTreeManager stm = SkillTreeManager.EnsureInstance();
        if (stm == null) { DevGui.Note("SkillTreeManager yok."); return; }
        DevGui.Row("Düzenleme", stm.CanEdit ? "Hub (oyunun kendi yolu)" : "Hub dışı: test oturumunda yalnız Hub şartı kaldırılır");
        DevGui.Row("Etkin form", stm.ActiveForm.ToString());
        DevGui.Row("Etkin perk", stm.ActivePerkIds.Count.ToString());
        string[] trees = SkillTreeIds.AllTrees;
        var names = new string[trees.Length];
        for (int i = 0; i < trees.Length; i++) names[i] = SkillTreeIds.TreeDisplayName(trees[i]);
        treeSel = Mathf.Clamp(DevGui.Tabs(treeSel, names), 0, trees.Length - 1);
        string tree = trees[treeSel];

        DevGui.Row("Seviye / XP", stm.GetLevel(tree) + " / " + SkillXpCurve.MaxLevel + " · " + stm.GetXp(tree) + " XP"
            + (SkillTreeIds.IsFormTree(tree) ? " (form ağaçları ortak havuz)" : ""));
        DevGui.Row("Puan", "kullanılabilir " + stm.GetAvailablePoints(tree) + " · harcanan " + stm.GetSpentPoints(tree) + " · toplam " + stm.GetTotalPoints(tree));
        SkillPerkBook book = stm.State.Book(tree);
        string spec = book != null ? book.activeSpecId : "";
        DevGui.Row("Uzmanlık", string.IsNullOrEmpty(spec) ? "yok" : SkillTreeIds.SpecDisplayName(spec));
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("+1 seviye XP")) Res(DevCharacterOps.GrantTreeLevel(tree, out string r), r);
        if (DevGui.MutBtn("Ağacı sıfırla (altınsız)")) Res(DevCharacterOps.RespecTree(tree, out string r), r);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("Uzmanlık:", DevGui.Small, GUILayout.Width(70));
        if (DevGui.MutBtn("yok")) Res(DevCharacterOps.SetSpec(tree, "", out string r), r);
        foreach (string s in SkillTreeIds.SpecsOf(tree))
            if (DevGui.MutBtn((s == spec ? "[" : "") + SkillTreeIds.SpecDisplayName(s) + (s == spec ? "]" : "")))
                Res(DevCharacterOps.SetSpec(tree, s, out string r), r);
        GUILayout.EndHorizontal();
        DevGui.Note("Tekil perk kaldırma: oyunda güvenli yol yok (yalnız ağaç sıfırlama); bu yüzden perk başına kaldırma düğmesi yok.");

        perkScroll = GUILayout.BeginScrollView(perkScroll, GUILayout.Height(260));
        foreach (PerkDef d in PerkCatalog.ForTree(tree))
        {
            bool has = stm.Has(d.id);
            UnlockReason can = stm.Rules.CanUnlock(stm.State, d.id, stm.ActiveForm, true);
            GUILayout.BeginHorizontal();
            string state = has ? (stm.IsPerkActive(d.id) ? "AÇIK·etkin" : "AÇIK") : DevCharacterOps.UnlockText(can);
            GUILayout.Label(SkillTreeIds.KindDisplayName(d.kind) + (string.IsNullOrEmpty(d.spec) ? "" : " · " + SkillTreeIds.SpecDisplayName(d.spec)), DevGui.Small, GUILayout.Width(150));
            GUILayout.Label(d.name + (d.implemented ? "" : " (uygulanmadı)"), DevGui.Body, GUILayout.Width(200));
            GUILayout.Label(state, has ? DevGui.Ok : DevGui.Small, GUILayout.Width(130));
            if (!has && can == UnlockReason.Ok && DevGui.MutBtn("Aç", 44)) Res(DevCharacterOps.UnlockPerk(d.id, out string r), r);
            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();
    }

    // ───────────────────────── Olcu / Nabiz ─────────────────────────

    private static string NoteChar(ComboNote n)
    {
        string s = n.ToString();
        return s.Length > 0 ? s.Substring(0, 1) : "?";
    }

    private static string Notes(ComboNote[] notes)
    {
        if (notes == null) return "";
        var sb = new StringBuilder();
        foreach (ComboNote n in notes) sb.Append(NoteChar(n));
        return sb.ToString();
    }

    private void DrawOlcuNabiz()
    {
        PlayerCombat pc = DevPlayer.Combat;
        if (pc == null) { DevGui.Note("Sahnede oyuncu yok."); return; }
        ComboPatternTracker t = DevPlayer.Olcu;
        DevGui.Sec("Ölçü ve Vurgu");
        if (t != null && t.Matcher != null)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < t.Matcher.Count; i++) sb.Append(NoteChar(t.Matcher.GetNote(i)));
            DevGui.Row("Notalar", t.Matcher.Count == 0 ? "boş" : sb.ToString());
            DevGui.Row("Es penceresi", t.IsRestWindowOpen ? "açık" : "kapalı");
            DevGui.Row("Son Vurgu", t.LastAccentPattern != null ? t.LastAccentPattern.displayName : "yok");
            if (DevGui.MutBtn("Notaları temizle")) Res(DevCharacterOps.ClearOlcuNotes(out string r), r);
            foreach (ComboPattern p in t.GetAllPatterns())
            {
                if (p == null) continue;
                bool open = t.IsPatternUnlocked(p);
                GUILayout.BeginHorizontal();
                GUILayout.Label(p.displayName + " · " + Notes(p.notes), DevGui.Body, GUILayout.Width(260));
                GUILayout.Label(open ? "açık" : "kilitli (seviye " + p.requiredWeaponLevel + ", " + WeaponRarityRules.GetDisplayName(p.requiredRarity) + ")", DevGui.Small, GUILayout.Width(190));
                if (DevGui.MutBtn("Sonraki saldırı Vurgu", 150)) Res(DevCharacterOps.ForceAccent(p.id, out string r), r);
                GUILayout.EndHorizontal();
            }
            DevGui.Note("Zorla Vurgu, oyunun QueueForcedAccent yolu: sonraki saldırı bu kalıbın Vurgusu olur (kilit kontrolü atlanır).");
        }
        else DevGui.Note("Ölçü izleyicisi (ComboPatternTracker) yok.");

        DevGui.Sec("Nabız");
        PulseRingController ring = DevPlayer.Pulse;
        if (ring != null)
        {
            DrawHeart(ring, PulseHeart.Demon, "İblis kalbi");
            DrawHeart(ring, PulseHeart.Human, "İnsan kalbi");
            DevGui.Row("İnsan kalbi", ring.HumanHeartAwake ? "uyanık" : "uyuyor · ilerleme " + ring.HumanHeartProgress);
        }
        else DevGui.Note("Nabız halkası (PulseRingController) yok.");

        DevGui.Sec("Çakışma");
        DevGui.Row("Çakışabilir", "İblis " + (PulseRingRules.CanConflict(PulseHeart.Demon) ? "evet" : "hayır") + " · İnsan " + (PulseRingRules.CanConflict(PulseHeart.Human) ? "evet" : "hayır"));
        DevGui.Row("Çakışma olgusu", DevAttackRecorder.PulseOverlapCount + (float.IsNaN(DevAttackRecorder.LastPulseOverlapAt) ? "" :
            " · son " + (Time.time - DevAttackRecorder.LastPulseOverlapAt).ToString("0.0") + " sn önce, büyüklük " + DevGui.F(DevAttackRecorder.LastPulseOverlapMagnitude)));
        DevGui.Note("Çakışma hakkı halka denetleyicisinin özel alanında; okuma/yazma yolu olmadığı için salt okunur (yalnız PulseOverlap olguları sayılır).");
    }

    private static void DrawHeart(PulseRingController ring, PulseHeart heart, string title)
    {
        PulseHeartStatus st = ring.GetStatus(heart);
        IReadOnlyList<PulseTokenId> steps = ring.GetSteps(heart);
        int head = ring.GetHead(heart);
        var sb = new StringBuilder();
        for (int i = 0; i < steps.Count; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(i == head ? ">" : "").Append(PulseTokens.DisplayName(steps[i]));
        }
        DevGui.Row(title, st + (ring.IsDominant(heart) ? " · baskın" : "") + " · yön " + (ring.GetDirection(heart) >= 0 ? "ileri" : "geri")
            + (st == PulseHeartStatus.Sealed ? " · mühür: " + PulseRingRules.SealReason(heart) : ""));
        DevGui.Row("Adımlar", steps.Count == 0 ? "yok" : sb.ToString());
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Yönü çevir", 100)) Res(DevCharacterOps.ReversePulse(heart, out string r), r);
        List<PulseTokenId> unlocked = PulseRingRules.UnlockedTokens(heart);
        GUILayout.EndHorizontal();
        for (int slot = 0; slot < steps.Count; slot++)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Yuva " + (slot + 1) + ":", DevGui.Small, GUILayout.Width(60));
            foreach (PulseTokenId tok in unlocked)
            {
                string label = (steps[slot] == tok ? "[" : "") + PulseTokens.DisplayName(tok) + (steps[slot] == tok ? "]" : "");
                if (DevGui.MutBtn(label)) Res(DevCharacterOps.SetPulseStep(heart, slot, tok, out string r), r);
            }
            GUILayout.EndHorizontal();
        }
    }
}
#endif
