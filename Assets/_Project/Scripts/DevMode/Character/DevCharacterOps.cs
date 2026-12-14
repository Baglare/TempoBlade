#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Karakter kategorisinin degisiklik islemleri. Hepsi DevSession.Mutable kapisindan gecer ve oyunun KENDI yollarini
/// kullanir (PlayerCombat.EquipWeapon, WeaponProgressionService, TempoManager.SetTempoImmediate, HeroFormState,
/// SkillTreeRules, ComboPatternTracker, PulseRingController). Test profili bellekte yalitilmistir; Save() diske yazmaz.
/// Play Mode testleri bu yardimcilari dogrudan cagirabilir; donus false ise reason nedeni soyler.
/// </summary>
public static class DevCharacterOps
{
    /// <summary>Tutulan Tempo kademesi (-1 = kapali). Test oturumunda her karede uygulanir.</summary>
    public static int HoldTier { get; private set; } = -1;
    /// <summary>Test: oyuncu hasar almaz (PlayerController.IsInvulnerable bayragi; dash/form bagisikligindan ayri).</summary>
    public static bool Invulnerable { get; private set; }
    private static PlayerController invulnApplied;
    /// <summary>Dusman senaryolari: oyuncu dokunulur (mermi / vurus isler) ama can her karede doldurulur (olum ekrani olcumu durdurmasin).</summary>
    public static bool KeepHealthy { get; private set; }

    public static void SetEnemyScenarioPlayer(bool on)
    {
        KeepHealthy = on;
        if (!on) return;
        if (invulnApplied != null) invulnApplied.IsInvulnerable = false;
        Invulnerable = false;
        invulnApplied = null;
        PlayerController c = DevPlayer.Controller;
        if (c != null) c.IsInvulnerable = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { HoldTier = -1; Invulnerable = false; invulnApplied = null; KeepHealthy = false; }

    private static bool Gate(out string reason, out PlayerCombat pc)
    {
        pc = null;
        if (!DevSession.Mutable(out reason)) return false;
        pc = DevPlayer.Combat;
        if (pc == null) { reason = "Sahnede oyuncu yok."; return false; }
        return true;
    }

    private static void Log(string text) => DevEventLog.Add(DevEventLog.Cat.Dev, text);

    /// <summary>Kategori her karede cagirir: tutulan kademe ve bagisiklik (oyuncu sahneyle yeniden dogsa da).</summary>
    public static void Tick()
    {
        if (!DevSession.IsTest)
        {
            if (HoldTier >= 0 || Invulnerable) EndSession();
            return;
        }
        if (KeepHealthy)
        {
            PlayerCombat hp = DevPlayer.Combat;
            if (hp != null && !hp.IsDead && hp.currentHealth < hp.maxHealth * 0.7f) { hp.currentHealth = hp.maxHealth; hp.UpdateHealthUI(); }
        }
        TempoManager tm = TempoManager.Instance;
        if (HoldTier >= 0 && tm != null && (int)tm.CurrentTier != HoldTier)
            tm.SetTempoImmediate(TierValue(tm, HoldTier), true);
        PlayerController c = DevPlayer.Controller;
        if (Invulnerable && c != null && invulnApplied != c) { c.IsInvulnerable = true; invulnApplied = c; }
    }

    public static void EndSession()
    {
        HoldTier = -1;
        KeepHealthy = false;
        if (Invulnerable && invulnApplied != null) invulnApplied.IsInvulnerable = false;
        Invulnerable = false;
        invulnApplied = null;
    }

    // ───────────────────────── can, gard, tempo, bagisiklik ─────────────────────────

    public static bool SetHealth(float value, out string reason)
    {
        if (!Gate(out reason, out PlayerCombat pc)) return false;
        if (pc.IsDead) { reason = "Oyuncu ölü; can yazmak onu diriltmez (ölüm akışı ayrıdır)."; return false; }
        pc.currentHealth = Mathf.Clamp(value, 1f, pc.maxHealth);
        pc.UpdateHealthUI();
        Log("Can = " + pc.currentHealth.ToString("0.#") + " / " + pc.maxHealth.ToString("0.#"));
        return true;
    }

    /// <summary>Gard kapasitesini doldurur (PlayerGuard.Reset: karsilasma basindaki hal, kirilma sayaci da sifirlanir).</summary>
    public static bool FillGuard(out string reason)
    {
        if (!Gate(out reason, out PlayerCombat pc)) return false;
        PlayerActionDriver d = DevPlayer.Driver;
        if (d == null) { reason = "PlayerActionDriver yok."; return false; }
        d.Guard.Reset();
        Log("Gard dolduruldu (PlayerGuard.Reset).");
        return true;
    }

    public static bool SetInvulnerable(bool on, out string reason)
    {
        if (!Gate(out reason, out PlayerCombat pc)) return false;
        PlayerController c = DevPlayer.Controller;
        if (c == null) { reason = "PlayerController yok."; return false; }
        Invulnerable = on;
        c.IsInvulnerable = on;
        invulnApplied = on ? c : null;
        Log("Test bağışıklığı " + (on ? "açık" : "kapalı"));
        return true;
    }

    public static float TierValue(TempoManager tm, int tier)
    {
        switch (tier)
        {
            case 0: return 0f;
            case 1: return tm.tier1Start + 5f;
            case 2: return tm.tier2Start + 5f;
            default: return Mathf.Min(tm.maxTempo, tm.tier3Start + 5f);
        }
    }

    public static bool SetTempo(float value, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        TempoManager tm = TempoManager.Instance;
        if (tm == null) { reason = "TempoManager yok (bu sahnede Tempo çalışmıyor)."; return false; }
        tm.SetTempoImmediate(Mathf.Clamp(value, 0f, tm.maxTempo), true);
        Log("Tempo = " + tm.tempo.ToString("0.#") + " (" + tm.CurrentTier + ")");
        return true;
    }

    public static bool SetTier(int tier, out string reason)
    {
        TempoManager tm = TempoManager.Instance;
        if (tm == null) { reason = DevSession.Mutable(out reason) ? "TempoManager yok." : reason; return false; }
        return SetTempo(TierValue(tm, Mathf.Clamp(tier, 0, 3)), out reason);
    }

    /// <summary>Kademeyi tut (tier 0-3) ya da birak (-1). Dusus ve ceza tempoyu kademeden cikarirsa geri yazilir.</summary>
    public static bool SetHoldTier(int tier, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        HoldTier = tier < 0 ? -1 : Mathf.Clamp(tier, 0, 3);
        Log(HoldTier < 0 ? "Kademe tutma kapalı." : "Kademe tutuluyor: T" + HoldTier);
        return true;
    }

    // ───────────────────────── form ─────────────────────────

    /// <summary>Ilk secim yolu (FormChoiceUI ile ayni: HeroFormState.SetForm). Form zaten seciliyse CevirAltinsiz kullan.</summary>
    public static bool ChooseForm(TempoBladeForm form, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (form == TempoBladeForm.None) { reason = "Karma hale geri dönüş oyunun bir yolu değil."; return false; }
        if (HeroFormState.HasChosen) { reason = "Form zaten seçili; çevirmek için Çatlak Ayna yolunu kullan."; return false; }
        HeroFormState.SetForm(form, true);
        SkillTreeManager.EnsureInstance().RefreshActivePerks();
        Log("Form seçildi: " + form);
        return true;
    }

    /// <summary>Catlak Ayna (HeroFormSwap.TrySwap): gercek bedel (test profilinin altini) ve perk iadesiyle.</summary>
    public static bool SwapFormPaid(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        bool ok = HeroFormSwap.TrySwap(out reason);
        if (ok) { Log("Çatlak Ayna: form " + HeroFormState.Current + ". " + reason); reason = ""; }
        return ok;
    }

    /// <summary>Catlak Ayna'nin altin disindaki adimlari: eski formun perk'leri iade, form cevrilir, perk'ler yenilenir.</summary>
    public static bool SwapFormFree(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (!HeroFormState.HasChosen) { reason = "Henüz form seçilmedi."; return false; }
        TempoBladeForm previous = HeroFormState.Current;
        SkillTreeManager stm = SkillTreeManager.EnsureInstance();
        int released = stm.ReleaseFormPerks(previous, false);
        HeroFormState.SetForm(HeroFormSwap.Opposite(previous), false);
        bool written = SaveManager.Instance != null && SaveManager.Instance.TrySave();
        stm.NotifySavedExternally(written);
        stm.RefreshActivePerks();
        Log("Form altınsız çevrildi: " + previous + " -> " + HeroFormState.Current + ", iade edilen form puanı " + released);
        return true;
    }

    // ───────────────────────── silah ─────────────────────────

    public static bool EquipWeapon(string weaponKey, out string reason)
    {
        if (!Gate(out reason, out PlayerCombat pc)) return false;
        WeaponSO w = DevWeaponCatalog.Find(weaponKey);
        if (w == null) { reason = "Katalogda silah yok: " + weaponKey; return false; }
        return EquipWeapon(w, out reason);
    }

    public static bool EquipWeapon(WeaponSO w, out string reason)
    {
        if (!Gate(out reason, out PlayerCombat pc)) return false;
        if (w == null) { reason = "Silah yok."; return false; }
        if (pc.IsAttackActionActive) { reason = "Saldırı sürüyor; bitince kuşan."; return false; }
        pc.EquipWeapon(w);
        WeaponKitController kit = DevPlayer.Kit;
        if (kit != null) kit.ResolveNow();
        DevWeaponCatalog.Entry e = DevWeaponCatalog.EntryOf(w);
        Log("Kuşanıldı: " + w.DisplayName + " [" + WeaponKeyResolver.KeyOf(w) + "]" + (e != null && !e.inDatabase ? " (WeaponDatabase'te yok: sahne yüklenince korunmaz)" : ""));
        return true;
    }

    private static bool SaveGate(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (SaveManager.Instance == null || SaveManager.Instance.data == null) { reason = "Kayıt yöneticisi yok."; return false; }
        return true;
    }

    private static void AfterWeaponChange(WeaponSO w)
    {
        SaveManager.Instance.Save(); // yalitimda bellekte kalir
        PlayerCombat pc = DevPlayer.Combat;
        WeaponKitController kit = DevPlayer.Kit;
        if (pc != null && pc.currentWeapon == w && kit != null) kit.ResolveNow();
    }

    /// <summary>Nadirlik yazar; seviye yeni nadirligin [taban, tavan] bandina cekilir (WeaponRarityRules).</summary>
    public static bool SetRarity(WeaponSO w, WeaponRarity rarity, out string reason)
    {
        if (!SaveGate(out reason)) return false;
        if (w == null) { reason = "Silah yok."; return false; }
        DevScenarioBaseline.NoteWeaponWrite(w);
        string key = WeaponKeyResolver.KeyOf(w);
        WeaponProgressionService.SetWeaponRarity(key, rarity, false);
        SaveData data = SaveManager.Instance.data;
        int level = data.GetWeaponLevel(key);
        int clamped = Mathf.Clamp(level, WeaponRarityRules.GetLevelFloor(rarity), WeaponRarityRules.GetLevelCap(rarity));
        if (clamped != level) data.SetWeaponLevel(key, clamped);
        AfterWeaponChange(w);
        Log("Nadirlik: " + w.DisplayName + " = " + WeaponRarityRules.GetDisplayName(rarity) + (clamped != level ? " (seviye " + level + " -> " + clamped + ")" : ""));
        return true;
    }

    /// <summary>Seviye yazar; nadirligin [taban, tavan] bandi disina cikamaz (yukseltme kurali).</summary>
    public static bool SetLevel(WeaponSO w, int level, out string reason)
    {
        if (!SaveGate(out reason)) return false;
        if (w == null) { reason = "Silah yok."; return false; }
        string key = WeaponKeyResolver.KeyOf(w);
        WeaponRarity r = WeaponProgressionService.GetWeaponRarity(w);
        int lo = WeaponRarityRules.GetLevelFloor(r), hi = WeaponRarityRules.GetLevelCap(r);
        if (level < lo || level > hi) { reason = WeaponRarityRules.GetDisplayName(r) + " bandı " + lo + "-" + hi + "; önce nadirliği değiştir."; return false; }
        DevScenarioBaseline.NoteWeaponWrite(w);
        SaveManager.Instance.data.SetWeaponLevel(key, level);
        AfterWeaponChange(w);
        Log("Seviye: " + w.DisplayName + " = " + level);
        return true;
    }

    /// <summary>Yemin yazar (bos = yeminsiz). Yalniz silahin kitindeki secenekler; Efsanevi altinda kayitta durur ama uygulanmaz.</summary>
    public static bool SetOath(WeaponSO w, string oathId, out string reason)
    {
        if (!SaveGate(out reason)) return false;
        if (w == null) { reason = "Silah yok."; return false; }
        oathId = oathId ?? string.Empty;
        if (oathId.Length > 0)
        {
            bool known = false;
            foreach (OathOption o in WeaponProgressionService.GetOathOptions(w)) if (o != null && o.id == oathId) known = true;
            if (!known) { reason = "Bu silahın kitinde böyle bir Yemin yok: " + oathId; return false; }
        }
        WeaponProgressionService.SetOathId(WeaponKeyResolver.KeyOf(w), oathId, false);
        AfterWeaponChange(w);
        Log("Yemin: " + w.DisplayName + " = " + (oathId.Length > 0 ? oathId : "(yok)"));
        return true;
    }

    /// <summary>Kitin aktif yetenegi: tus yoluyla ayni kosullar (Efsanevi+, bekleme, canli oyuncu).</summary>
    public static bool UseAbility(out string reason)
    {
        if (!Gate(out reason, out PlayerCombat pc)) return false;
        WeaponKitController kit = DevPlayer.Kit;
        if (kit == null) { reason = "Kit denetleyicisi yok."; return false; }
        if (!kit.AbilityUnlocked) { reason = "Yetenek kilitli (Efsanevi ve üstü gerekir)."; return false; }
        if (kit.AbilityRemaining > 0f) { reason = "Bekleme: " + kit.AbilityRemaining.ToString("0.0") + " sn."; return false; }
        if (!kit.TryAbilityForTest()) { reason = "Kit yeteneği şu an koşulları karşılamıyor (" + kit.AbilityName + ")."; return false; }
        Log("Yetenek: " + kit.AbilityName);
        return true;
    }

    // ───────────────────────── perk agaclari ─────────────────────────

    private static void CommitTree(SkillTreeManager stm)
    {
        stm.MarkDirty();
        stm.SaveIfDirty();
        stm.RefreshActivePerks();
    }

    /// <summary>Agaca bir seviye kazandiran XP (SkillTreeRules.AddXp; form agaclari ortak havuza yazar).</summary>
    public static bool GrantTreeLevel(string treeId, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (!SkillTreeIds.IsValidTree(treeId)) { reason = "Bilinmeyen ağaç: " + treeId; return false; }
        SkillTreeManager stm = SkillTreeManager.EnsureInstance();
        int level = stm.GetLevel(treeId);
        if (level >= SkillXpCurve.MaxLevel) { reason = "Ağaç azami seviyede."; return false; }
        int need = SkillXpCurve.XpForLevel(level + 1) - stm.GetXp(treeId);
        XpApplied r = stm.Rules.AddXp(stm.State, treeId, Mathf.Max(1, need));
        CommitTree(stm);
        Log("Ağaç " + SkillTreeIds.TreeDisplayName(treeId) + ": +" + r.applied + " XP, seviye " + r.newLevel);
        return true;
    }

    /// <summary>
    /// Perk satin alir (gercek kural: puan, on kosul, uzmanlik ve form kilitleri). Hub disinda da calisir: test oturumunda
    /// yalniz "yalniz Hub'da duzenleme" kosulu kaldirilir.
    /// </summary>
    public static bool UnlockPerk(string perkId, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        SkillTreeManager stm = SkillTreeManager.EnsureInstance();
        UnlockReason r = stm.CanEdit ? stm.Unlock(perkId) : stm.Rules.Unlock(stm.State, perkId, stm.ActiveForm, true);
        if (r != UnlockReason.Ok) { reason = "Perk açılamadı: " + UnlockText(r); return false; }
        if (!stm.CanEdit) CommitTree(stm);
        PerkDef d = PerkCatalog.Get(perkId);
        Log("Perk açıldı: " + perkId + (d != null ? " " + d.name : ""));
        return true;
    }

    /// <summary>Agaci sifirlar (SkillTreeRules.Respec; test oturumunda altin alinmaz). Tekil perk kaldirma yolu oyunda yok.</summary>
    public static bool RespecTree(string treeId, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        SkillTreeManager stm = SkillTreeManager.EnsureInstance();
        int refunded = stm.Rules.Respec(stm.State, treeId, stm.ActiveForm, true);
        if (refunded < 0) { reason = "Bu ağaç sıfırlanamaz (form ağacı aktif formun değilse ya da kural reddetti)."; return false; }
        CommitTree(stm);
        Log("Ağaç sıfırlandı: " + SkillTreeIds.TreeDisplayName(treeId) + ", iade " + refunded + " puan");
        return true;
    }

    public static bool SetSpec(string treeId, string specId, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        SkillTreeManager stm = SkillTreeManager.EnsureInstance();
        if (!stm.Rules.SetActiveSpec(stm.State, treeId, specId, stm.ActiveForm, true))
        { reason = "Uzmanlık değiştirilemedi (mevcut uzmanlığın Büyük/Ustalık perk'i açık olabilir)."; return false; }
        CommitTree(stm);
        Log("Uzmanlık: " + SkillTreeIds.TreeDisplayName(treeId) + " = " + (string.IsNullOrEmpty(specId) ? "(yok)" : SkillTreeIds.SpecDisplayName(specId)));
        return true;
    }

    public static string UnlockText(UnlockReason r)
    {
        switch (r)
        {
            case UnlockReason.Ok: return "açılabilir";
            case UnlockReason.AlreadyUnlocked: return "zaten açık";
            case UnlockReason.NotEnoughPoints: return "puan yetersiz";
            case UnlockReason.SpecLocked: return "başka uzmanlık seçili";
            case UnlockReason.MissingPrerequisite: return "ön koşul eksik";
            case UnlockReason.NotImplemented: return "oynanışta yok (uygulanmadı)";
            case UnlockReason.WrongForm: return "yanlış form";
            case UnlockReason.NotEditableHere: return "yalnız Hub'da";
            default: return "bilinmeyen perk";
        }
    }

    // ───────────────────────── Olcu / Nabiz ─────────────────────────

    /// <summary>Sonraki saldiri bu kalibin Vurgusu olur (ComboPatternTracker.QueueForcedAccent; tek kullanimlik).</summary>
    public static bool ForceAccent(string patternId, out string reason)
    {
        if (!Gate(out reason, out PlayerCombat pc)) return false;
        ComboPatternTracker t = DevPlayer.Olcu;
        if (t == null) { reason = "Ölçü izleyicisi yok."; return false; }
        foreach (ComboPattern p in t.GetAllPatterns())
            if (p != null && p.id == patternId)
            {
                t.QueueForcedAccent(p);
                Log("Sonraki saldırı Vurgu: " + p.displayName);
                return true;
            }
        reason = "Bu silahta kalıp yok: " + patternId;
        return false;
    }

    public static bool ClearOlcuNotes(out string reason)
    {
        if (!Gate(out reason, out PlayerCombat pc)) return false;
        ComboPatternTracker t = DevPlayer.Olcu;
        if (t == null || t.Matcher == null) { reason = "Ölçü izleyicisi yok."; return false; }
        t.Matcher.Clear();
        Log("Ölçü notaları temizlendi.");
        return true;
    }

    public static bool ReversePulse(PulseHeart heart, out string reason)
    {
        if (!Gate(out reason, out PlayerCombat pc)) return false;
        PulseRingController r = DevPlayer.Pulse;
        if (r == null) { reason = "Nabız halkası yok."; return false; }
        if (!r.ReverseDirection(heart)) { reason = "Kalp etkin değil (" + r.GetStatus(heart) + ")."; return false; }
        Log("Nabız yönü çevrildi: " + heart);
        return true;
    }

    /// <summary>Halkanin bir yuvasina jeton yazar (yalniz kalbin acik jetonlari ya da Es; PulseRingController.ApplyStepsAndSave).</summary>
    public static bool SetPulseStep(PulseHeart heart, int slot, PulseTokenId token, out string reason)
    {
        if (!Gate(out reason, out PlayerCombat pc)) return false;
        PulseRingController r = DevPlayer.Pulse;
        if (r == null) { reason = "Nabız halkası yok."; return false; }
        var steps = new List<PulseTokenId>(r.GetSteps(heart));
        if (slot < 0 || slot >= steps.Count) { reason = "Yuva yok: " + slot; return false; }
        if (!PulseRingRules.IsUnlocked(heart, token)) { reason = PulseTokens.DisplayName(token) + " bu kalpte açık değil."; return false; }
        steps[slot] = token;
        r.ApplyStepsAndSave(heart, steps);
        Log("Nabız " + heart + " yuva " + (slot + 1) + " = " + PulseTokens.DisplayName(token));
        return true;
    }
}
#endif
