using System;
using System.Collections.Generic;

/// <summary>CanUnlock/Unlock sonucu. Ok disindaki her deger satin almanin neden olmadigini soyler.</summary>
public enum UnlockReason
{
    Ok,
    AlreadyUnlocked,
    NotEnoughPoints,
    SpecLocked,
    MissingPrerequisite,
    NotImplemented,
    WrongForm,
    NotEditableHere,
    UnknownPerk,
}

/// <summary>AddXp'nin gercekte ne yaptigi.</summary>
public struct XpApplied
{
    /// <summary>Istenen (isaretli) miktar.</summary>
    public int requested;
    /// <summary>XP'ye gercekten yansiyan isaretli degisim (taban korumasi ve azami seviye sonrasi).</summary>
    public int applied;
    public int levelsGained;
    public int newLevel;
    public int newXp;

    public bool LeveledUp { get { return levelsGained > 0; } }
}

/// <summary>Planlamada alinamayan tek perk ve nedeni.</summary>
public struct PlanIssue
{
    public string perkId;
    public UnlockReason reason;
}

/// <summary>SkillTreeRules.Simulate sonucu; durum degistirilmez.</summary>
public sealed class PlanResult
{
    /// <summary>Listedeki tum yeni perk'ler birlikte satin alinabiliyor mu.</summary>
    public bool ok;
    /// <summary>Gecerli bir satin alma sirasi (on kosullar gozetilmis).</summary>
    public List<string> order = new List<string>();
    public List<PlanIssue> blocked = new List<PlanIssue>();
    /// <summary>Listedeki henuz alinmamis perk'lerin toplam maliyeti.</summary>
    public int totalCost;
    /// <summary>Simulasyonun baslangicindaki kalan puan (agac/havuz bazinda, listedeki agaclar toplami degil; formlarda ortak havuz).</summary>
    public int pointsBefore;
    /// <summary>Bos kalan puan; negatifse eksik puan.</summary>
    public int pointsLeft;
}

/// <summary>
/// Skill tree kurallari (belge 2): seviye, puan, XP, uzmanlasma kilidi, on kosullar, respec. Girdi/cikti yok; durum SkillTreeSaveState'tedir.
/// Puanlar saklanmaz: toplam = seviye, harcanan = acik perk'lerin maliyeti, kalan = fark. Boylece desenkronize olamaz.
/// Duzenleme yalniz canEdit (Hub) iken; inceleme (okuma) her yerde.
/// </summary>
public sealed class SkillTreeRules
{
    public const int MaxLevel = SkillXpCurve.MaxLevel;
    /// <summary>Bir Buyuk perk icin gereken en az Temel perk sayisi (ayni agacta).</summary>
    public const int MinTemelForBuyuk = 3;
    public const int BuyukPerSpec = 4;

    /// <summary>Test icin: true ise PerkDef.implemented bayragi yok sayilir (486 kombinasyon testi).</summary>
    public bool ignoreImplementedFlag;

    /// <summary>
    /// Istege bagli ikinci hazirlik denetimi: perk'in oynanista gercek davranisi var mi (calisma aninda PerkRegistry.Has).
    /// null ise yalniz PerkDef.implemented bakilir. ignoreImplementedFlag ikisini birden atlar.
    /// </summary>
    public Func<string, bool> behaviourCheck;

    /// <summary>Perk bu dalgada satin alinabilir mi (katalog bayragi + davranis denetimi). ignoreImplementedFlag'i dikkate almaz.</summary>
    public bool IsLive(PerkDef def)
    {
        if (def == null || !def.implemented) return false;
        return behaviourCheck == null || behaviourCheck(def.id);
    }

    public static int Cost(PerkKind kind)
    {
        switch (kind)
        {
            case PerkKind.Temel: return 1;
            case PerkKind.Yan: return 1;
            case PerkKind.Buyuk: return 2;
            default: return 3;
        }
    }

    // ───────────────────────── seviye ve puan ─────────────────────────

    private static void Prep(SkillTreeSaveState s)
    {
        if (s == null) throw new ArgumentNullException("state");
        if (s.trees == null || s.trees.Count < SkillTreeIds.BaseTrees.Length || s.formPool == null
            || s.human == null || s.demon == null || s.human.unlockedPerkIds == null || s.demon.unlockedPerkIds == null)
            s.Ensure();
    }

    public int GetLevel(SkillTreeSaveState s, string treeId)
    {
        Prep(s);
        if (SkillTreeIds.IsFormTree(treeId)) return s.formPool.level;
        SkillTreeEntry e = s.BaseEntry(treeId);
        return e == null ? 0 : e.level;
    }

    public int GetXp(SkillTreeSaveState s, string treeId)
    {
        Prep(s);
        if (SkillTreeIds.IsFormTree(treeId)) return s.formPool.xp;
        SkillTreeEntry e = s.BaseEntry(treeId);
        return e == null ? 0 : e.xp;
    }

    /// <summary>Bir agacin perk'lerine harcanan puan (perk'lerden turetilir).</summary>
    public int SpentPoints(SkillTreeSaveState s, string treeId)
    {
        Prep(s);
        SkillPerkBook b = s.Book(treeId);
        if (b == null) return 0;
        int sum = 0;
        for (int i = 0; i < b.unlockedPerkIds.Count; i++)
        {
            PerkDef p = PerkCatalog.Get(b.unlockedPerkIds[i]);
            if (p != null && p.tree == treeId) sum += Cost(p.kind);
        }
        return sum;
    }

    /// <summary>Kazanilmis toplam puan = seviye (form agaclarinda ortak havuzun seviyesi).</summary>
    public int TotalPoints(SkillTreeSaveState s, string treeId) { return GetLevel(s, treeId); }

    /// <summary>
    /// Kalan puan. Form agaclarinda havuz ortaktir: iki formun harcamasi birlikte ortak seviyeden dusulur
    /// (pasif formun perk'leri, form degistirme esyasiyla iade edilene kadar puan tutar).
    /// </summary>
    public int AvailablePoints(SkillTreeSaveState s, string treeId)
    {
        int spent = SkillTreeIds.IsFormTree(treeId)
            ? SpentPoints(s, SkillTreeIds.Human) + SpentPoints(s, SkillTreeIds.Demon)
            : SpentPoints(s, treeId);
        int left = GetLevel(s, treeId) - spent;
        return left < 0 ? 0 : left;
    }

    // ───────────────────────── XP ─────────────────────────

    /// <summary>
    /// Isaretli XP ekler. Negatif miktar, mevcut seviyenin tabanindan asagi inmez (seviye kaybi/borc yok).
    /// Azami seviyede XP durur. Form agaclarinin XP'si ortak havuza yazilir (hangi form aktif olursa olsun).
    /// </summary>
    public XpApplied AddXp(SkillTreeSaveState s, string treeId, int amount)
    {
        Prep(s);
        XpApplied r = new XpApplied { requested = amount };
        bool form = SkillTreeIds.IsFormTree(treeId);
        SkillTreeEntry e = form ? null : s.BaseEntry(treeId);
        if (!form && e == null) return r;

        int xp = form ? s.formPool.xp : e.xp;
        int level = form ? s.formPool.level : e.level;
        int startLevel = level;

        long target = (long)xp + amount;
        int maxXp = SkillXpCurve.MaxXp;
        int floor = SkillXpCurve.XpForLevel(level);
        int newXp;
        if (amount < 0)
            newXp = (int)Math.Min((long)xp, Math.Max(target, (long)floor));   // taban korumasi; ceza XP'yi asla yukari itmez
        else
            newXp = (int)Math.Max((long)xp, Math.Min(target, (long)maxXp));   // azami seviyede XP durur
        int newLevel = SkillXpCurve.LevelForXp(newXp);
        if (newLevel < level) newLevel = level; // seviye asla dusmez

        if (form) { s.formPool.xp = newXp; s.formPool.level = newLevel; }
        else { e.xp = newXp; e.level = newLevel; }

        r.applied = newXp - xp;
        r.levelsGained = newLevel - startLevel;
        r.newLevel = newLevel;
        r.newXp = newXp;
        return r;
    }

    // ───────────────────────── satin alma ─────────────────────────

    public UnlockReason CanUnlock(SkillTreeSaveState s, string perkId, SkillFormKind activeForm, bool canEdit)
    {
        Prep(s);
        PerkDef def = PerkCatalog.Get(perkId);
        if (def == null) return UnlockReason.UnknownPerk;
        SkillPerkBook book = s.Book(def.tree);
        if (book.Has(perkId)) return UnlockReason.AlreadyUnlocked;
        if (!canEdit) return UnlockReason.NotEditableHere;
        if (SkillTreeIds.IsFormTree(def.tree) && SkillTreeIds.FormOfTree(def.tree) != activeForm) return UnlockReason.WrongForm;
        if (!ignoreImplementedFlag && !IsLive(def)) return UnlockReason.NotImplemented;

        bool specGated = def.kind == PerkKind.Buyuk || def.kind == PerkKind.Ustalik;
        if (specGated && !string.IsNullOrEmpty(book.activeSpecId) && book.activeSpecId != def.spec)
            return UnlockReason.SpecLocked;

        if (def.kind == PerkKind.Buyuk)
        {
            if (CountUnlocked(book, def.tree, PerkKind.Temel, null) < MinTemelForBuyuk) return UnlockReason.MissingPrerequisite;
            if (def.order > 0)
            {
                IList<PerkDef> chain = PerkCatalog.Select(def.tree, PerkKind.Buyuk, def.spec);
                if (!book.Has(chain[def.order - 1].id)) return UnlockReason.MissingPrerequisite;
            }
        }
        else if (def.kind == PerkKind.Ustalik)
        {
            if (CountUnlocked(book, def.tree, PerkKind.Buyuk, def.spec) < BuyukPerSpec) return UnlockReason.MissingPrerequisite;
        }

        if (AvailablePoints(s, def.tree) < Cost(def.kind)) return UnlockReason.NotEnoughPoints;
        return UnlockReason.Ok;
    }

    public UnlockReason Unlock(SkillTreeSaveState s, string perkId, SkillFormKind activeForm, bool canEdit)
    {
        UnlockReason r = CanUnlock(s, perkId, activeForm, canEdit);
        if (r != UnlockReason.Ok) return r;
        PerkDef def = PerkCatalog.Get(perkId);
        SkillPerkBook book = s.Book(def.tree);
        book.unlockedPerkIds.Add(perkId);
        if (def.kind == PerkKind.Buyuk && string.IsNullOrEmpty(book.activeSpecId))
            book.activeSpecId = def.spec;
        return UnlockReason.Ok;
    }

    /// <summary>
    /// Uzmanlasmayi acikca secer (ya da bos/null ile temizler). Mevcut uzmanlasmanin Buyuk/Ustalik perk'i aciksa degistirilemez.
    /// </summary>
    public bool SetActiveSpec(SkillTreeSaveState s, string treeId, string specId, SkillFormKind activeForm, bool canEdit)
    {
        Prep(s);
        if (!canEdit) return false;
        SkillPerkBook book = s.Book(treeId);
        if (book == null) return false;
        if (SkillTreeIds.IsFormTree(treeId) && SkillTreeIds.FormOfTree(treeId) != activeForm) return false;
        if (!string.IsNullOrEmpty(specId) && SkillTreeIds.TreeOfSpec(specId) != treeId) return false;
        string target = specId ?? "";
        if (target == book.activeSpecId) return true;
        if (HasSpecGatedPerk(book)) return false;
        book.activeSpecId = target;
        return true;
    }

    /// <summary>Agacin tum perk'lerini siler, uzmanlasmayi temizler; puanlar iade olur (turetildigi icin). Bedel cagiranin isi. Donus: iade edilen puan, reddedildiyse -1.</summary>
    public int Respec(SkillTreeSaveState s, string treeId, SkillFormKind activeForm, bool canEdit)
    {
        Prep(s);
        if (!canEdit) return -1;
        SkillPerkBook book = s.Book(treeId);
        if (book == null) return -1;
        if (SkillTreeIds.IsFormTree(treeId) && SkillTreeIds.FormOfTree(treeId) != activeForm) return -1;
        int refunded = SpentPoints(s, treeId);
        book.unlockedPerkIds.Clear();
        book.activeSpecId = "";
        return refunded;
    }

    /// <summary>
    /// Form degistirme esyasi: verilen formun agacindaki tum perk'ler silinir; harcanan form puani iade olur, ortak seviye ve XP kalir.
    /// Donus: iade edilen puan, reddedildiyse (canEdit yok / form None) -1.
    /// </summary>
    public int ReleaseFormPerks(SkillTreeSaveState s, SkillFormKind form, bool canEdit)
    {
        Prep(s);
        if (!canEdit) return -1;
        string tree = SkillTreeIds.TreeOfForm(form);
        if (tree == null) return -1;
        SkillPerkBook book = s.Book(tree);
        int refunded = SpentPoints(s, tree);
        book.unlockedPerkIds.Clear();
        book.activeSpecId = "";
        return refunded;
    }

    /// <summary>Su an gecerli perk'ler: dort temel agacin acik perk'leri + yalniz aktif formun agaci.</summary>
    public List<string> ActivePerks(SkillTreeSaveState s, SkillFormKind activeForm)
    {
        Prep(s);
        List<string> res = new List<string>();
        for (int i = 0; i < SkillTreeIds.BaseTrees.Length; i++)
            res.AddRange(s.Book(SkillTreeIds.BaseTrees[i]).unlockedPerkIds);
        string ft = SkillTreeIds.TreeOfForm(activeForm);
        if (ft != null) res.AddRange(s.Book(ft).unlockedPerkIds);
        return res;
    }

    // ───────────────────────── planlama ─────────────────────────

    /// <summary>
    /// Durumu degistirmeden, verilen perk listesinin birlikte satin alinip alinamayacagini soyler.
    /// atMaxLevel true ise tum agaclar (ve form havuzu) 25. seviye sayilir ("bu build ne ister" sorusu).
    /// Liste sirasi onemsizdir; on kosullar icin gecerli bir sira bulunur. Zaten acik perk'ler atlanir.
    /// </summary>
    /// <summary>S10 toplu satin alma sonucu.</summary>
    public enum BatchOutcome { Ok, Empty, Changed, Invalid, NotEditable }

    /// <summary>
    /// S10 plan kipi toplu onayi: ya hepsi ya hicbiri. Parmak izi onay penceresindeki durumla ayni olmali (degistiyse
    /// Changed); plan simulasyonu gecmeli (Invalid); sira once kopyada gercek Unlock kurallariyla denenir, sonra asil
    /// duruma uygulanir. Uygulamada beklenmedik bir red olursa durum baslangic kopyasina geri yuklenir: kismi alim olmaz.
    /// </summary>
    public BatchOutcome UnlockBatch(SkillTreeSaveState s, IList<string> perkIds, SkillFormKind activeForm, bool canEdit,
        string expectedFingerprint, out List<string> bought, out PlanResult plan)
    {
        bought = new List<string>();
        plan = null;
        if (!canEdit) return BatchOutcome.NotEditable;
        if (perkIds == null || perkIds.Count == 0) return BatchOutcome.Empty;
        if (expectedFingerprint != null && s.Fingerprint() != expectedFingerprint) return BatchOutcome.Changed;

        plan = Simulate(s, perkIds, activeForm, false);
        if (!plan.ok) return BatchOutcome.Invalid;
        if (plan.order.Count == 0) return BatchOutcome.Empty;

        SkillTreeSaveState trial = s.Clone();
        trial.Ensure();
        foreach (string id in plan.order)
            if (Unlock(trial, id, activeForm, true) != UnlockReason.Ok) return BatchOutcome.Invalid;

        SkillTreeSaveState snapshot = s.Clone();
        foreach (string id in plan.order)
        {
            if (Unlock(s, id, activeForm, true) != UnlockReason.Ok)
            {
                s.RestoreFrom(snapshot);
                bought.Clear();
                return BatchOutcome.Invalid;
            }
            bought.Add(id);
        }
        return BatchOutcome.Ok;
    }

    public PlanResult Simulate(SkillTreeSaveState s, IList<string> perkIds, SkillFormKind activeForm, bool atMaxLevel)
    {
        SkillTreeSaveState c = s.Clone();
        c.Ensure();
        if (atMaxLevel)
        {
            for (int i = 0; i < c.trees.Count; i++) c.trees[i].level = MaxLevel;
            c.formPool.level = MaxLevel;
        }

        PlanResult res = new PlanResult();
        List<string> pending = new List<string>();
        string firstTree = null;
        if (perkIds != null)
            for (int i = 0; i < perkIds.Count; i++)
            {
                string id = perkIds[i];
                if (pending.Contains(id)) continue;
                PerkDef d = PerkCatalog.Get(id);
                if (d != null)
                {
                    if (c.Book(d.tree).Has(id)) continue;
                    res.totalCost += Cost(d.kind);
                    if (firstTree == null) firstTree = d.tree;
                }
                pending.Add(id);
            }
        if (firstTree != null) res.pointsBefore = AvailablePoints(c, firstTree);

        bool progress = true;
        while (progress && pending.Count > 0)
        {
            progress = false;
            for (int i = 0; i < pending.Count; i++)
            {
                if (Unlock(c, pending[i], activeForm, true) == UnlockReason.Ok)
                {
                    res.order.Add(pending[i]);
                    pending.RemoveAt(i);
                    i--;
                    progress = true;
                }
            }
        }

        for (int i = 0; i < pending.Count; i++)
            res.blocked.Add(new PlanIssue { perkId = pending[i], reason = CanUnlock(c, pending[i], activeForm, true) });

        res.ok = pending.Count == 0;
        res.pointsLeft = res.pointsBefore - res.totalCost;
        return res;
    }

    // ───────────────────────── yardimcilar ─────────────────────────

    private static int CountUnlocked(SkillPerkBook book, string treeId, PerkKind kind, string specId)
    {
        int n = 0;
        for (int i = 0; i < book.unlockedPerkIds.Count; i++)
        {
            PerkDef p = PerkCatalog.Get(book.unlockedPerkIds[i]);
            if (p != null && p.tree == treeId && p.kind == kind && (specId == null || p.spec == specId)) n++;
        }
        return n;
    }

    private static bool HasSpecGatedPerk(SkillPerkBook book)
    {
        for (int i = 0; i < book.unlockedPerkIds.Count; i++)
        {
            PerkDef p = PerkCatalog.Get(book.unlockedPerkIds[i]);
            if (p != null && (p.kind == PerkKind.Buyuk || p.kind == PerkKind.Ustalik)) return true;
        }
        return false;
    }
}
