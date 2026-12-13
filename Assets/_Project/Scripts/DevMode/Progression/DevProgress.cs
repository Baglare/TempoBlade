#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ilerleme degisiklikleri (Developer Mode). Hepsi oyunun kendi servislerinden gecer ve yalniz test oturumunda calisir
/// (DevSession.Mutable). Kalici yazimlar saveImmediately=false ile yapilir: kayit zaten yalitilmistir, ama okuma/yazma
/// ayrimi buna dayanmaz. Kalici (SaveData) ve kosu-yerel (RunManager) durum ayri tutulur.
/// </summary>
public static class DevProgress
{
    public static readonly ProgressionResourceType[] ResourceTypes = (ProgressionResourceType[])Enum.GetValues(typeof(ProgressionResourceType));

    public static string ResourceName(ProgressionResourceType t)
    {
        switch (t)
        {
            case ProgressionResourceType.Gold: return "Altın";
            case ProgressionResourceType.WeaponMaterial: return "Silah malzemesi";
            case ProgressionResourceType.SuccessBooster: return "Tavlama Taşı (cüzdan)";
            case ProgressionResourceType.CoreMaterial: return "Çekirdek malzeme";
            case ProgressionResourceType.SpecialTrophy: return "Özel ganimet";
            default: return t.ToString();
        }
    }

    private static void Log(string text) => DevEventLog.Add(DevEventLog.Cat.Dev, text);

    // ───────────────────────── kalici cuzdan ─────────────────────────

    /// <summary>Kalici cuzdana ekler (amount &gt; 0) ya da harcar (amount &lt; 0; yetersizse hicbir sey degismez).</summary>
    public static bool AddPersistent(ProgressionResourceType type, int amount, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (SaveManager.Instance == null || SaveManager.Instance.data == null) { reason = "Kayıt yöneticisi yok."; return false; }
        if (amount == 0) return true;
        if (amount > 0) ProgressionResourceWalletService.AddPersistentResource(type, amount, false);
        else if (!ProgressionResourceWalletService.SpendPersistentResource(type, -amount, false))
        {
            reason = ResourceName(type) + " yetersiz: " + ProgressionResourceWalletService.GetPersistentAmount(type);
            return false;
        }
        Log("Kalıcı " + ResourceName(type) + " " + (amount > 0 ? "+" : "") + amount + " → " + ProgressionResourceWalletService.GetPersistentAmount(type));
        return true;
    }

    // ───────────────────────── kosu bankasi ─────────────────────────

    /// <summary>Kosu bankasina ekler (oyunun RunResourceBankService yolu; RunManager gerekir).</summary>
    public static bool AddRunBank(ProgressionResourceType type, int amount, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (RunManager.Instance == null) { reason = "RunManager yok: koşu bankası yalnız koşu başladıktan sonra vardır."; return false; }
        if (amount <= 0) { reason = "Koşu bankasına yalnız ekleme yapılır (oyunda bankadan harcama yolu yok)."; return false; }
        if (RunManager.Instance.GetRunResourceBank().wasDepositedThisRun)
        {
            reason = "Bu koşunun bankası zaten kalıcı cüzdana yatırıldı; eklenen yatırılmaz.";
            return false;
        }
        RunResourceBankService.AddResource(type, amount);
        Log("Koşu bankası " + ResourceName(type) + " +" + amount + " → " + RunResourceBankService.GetAmount(type));
        return true;
    }

    // ───────────────────────── envanter ─────────────────────────

    /// <summary>Kalici envantere ekler / harcar (InventoryService).</summary>
    public static bool AddItemPersistent(string itemId, int n, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (InventoryService.Persistent == null) { reason = "Kalıcı envanter yok."; return false; }
        if (string.IsNullOrEmpty(itemId) || n == 0) { reason = "Eşya ya da adet yok."; return false; }
        if (n > 0) InventoryService.AddPersistent(itemId, n, false);
        else if (!InventoryService.TrySpend(itemId, -n, false)) { reason = "Yetersiz: " + InventoryService.GetCount(itemId); return false; }
        Log("Kalıcı envanter " + itemId + " " + (n > 0 ? "+" : "") + n + " → " + InventoryService.GetCount(itemId));
        return true;
    }

    /// <summary>Kosu envanterine ekler (InventoryService.AddToRun; koşu yoksa oyunun kuralıyla kalıcıya gider).</summary>
    public static bool AddItemRun(string itemId, int n, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (string.IsNullOrEmpty(itemId) || n <= 0) { reason = "Koşu envanterine yalnız ekleme yapılır."; return false; }
        bool run = InventoryService.Run != null;
        InventoryService.AddToRun(itemId, n);
        Log((run ? "Koşu" : "Koşu yok → kalıcı") + " envanter " + itemId + " +" + n);
        return true;
    }

    // ───────────────────────── skill XP ─────────────────────────

    /// <summary>Agaca isaretli XP (SkillTreeRules.AddXp: negatifte seviye tabani korunur, azamide durur).</summary>
    public static bool AddSkillXp(string treeId, int amount, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        SkillTreeManager m = SkillTreeManager.Instance;
        if (m == null) { reason = "SkillTreeManager yok."; return false; }
        if (!SkillTreeIds.IsValidTree(treeId)) { reason = "Bilinmeyen ağaç: " + treeId; return false; }
        XpApplied r = m.Rules.AddXp(m.State, treeId, amount);
        m.MarkDirty();
        m.RefreshActivePerks();
        Log("Skill XP " + SkillTreeIds.TreeDisplayName(treeId) + " istenen " + amount + ", uygulanan " + r.applied + " → sv " + r.newLevel + " (" + r.newXp + " XP)");
        if (r.applied == 0 && amount != 0) reason = "Uygulanmadı (seviye tabanı ya da azami seviye).";
        return true;
    }

    // ───────────────────────── Muhurdar ─────────────────────────

    public static bool GrantBoon(BoonId id, BoonRarity rarity, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (!SealBoonRun.Grant(id, rarity)) { reason = "Verilmedi (zaten sahip; nadirlik yalnız Derinleştirme ile artar)."; return false; }
        Log("Mühürdar armağanı: " + SealBoonCatalog.Get(id)?.name + " " + rarity);
        return true;
    }

    public static bool DeepenBoon(BoonId id, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        int before = SealBoonRun.Veins(id);
        SealBoonRun.Deepen(id);
        if (SealBoonRun.Veins(id) == before) { reason = "Derinleşmedi (sahip değil, ikiz mühür ya da Efsane)."; return false; }
        Log("Mühürdar derinleştirme: " + SealBoonCatalog.Get(id)?.name);
        return true;
    }

    /// <summary>Koşunun Muhurdar durumunu sifirlar (SealBoonRun.ResetRun: armagan, olgunluk, kapilar).</summary>
    public static bool ResetBoons(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        SealBoonRun.ResetRun();
        Log("Mühürdar koşu durumu sıfırlandı.");
        return true;
    }

    /// <summary>Kapi teklif zarini tohumlar (SealBoonRun.SeedForTest; oyunun test kancasi). Sonraki kapi dagitimi bu tohumdan.</summary>
    public static bool SeedBoonDoors(int seed, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        SealBoonRun.SeedForTest(seed);
        Log("Mühürdar kapı zarı tohumlandı: " + seed);
        return true;
    }

    // ───────────────────────── kosu ─────────────────────────

    /// <summary>Hub'daki gercek kosu baslatma (HubManager.StartRun: ResetRunData, ResetRunGold, Gameplay).</summary>
    public static bool StartRunFromHub(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        HubManager hub = UnityEngine.Object.FindAnyObjectByType<HubManager>();
        if (hub == null) { reason = "Hub'da değilsin (HubManager yok). Genel > Hub'a git."; return false; }
        hub.StartRun();
        Log("Koşu başlatıldı (Hub).");
        return true;
    }

    public static bool InGameplay => SceneManager.GetActiveScene().name == "Gameplay";
}
#endif
