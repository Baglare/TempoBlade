#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Demirci islemleri (Developer Mode). Uc kip birbirine karismaz:
/// - Normal: WeaponProgressionService.TryUpgrade/TryAwaken degismeden cagrilir (oyunun zari).
/// - Sabit zar: ayni cagri; yalniz zar WeaponProgressionService.DevNextRoll ile onceden verilir (tek kullanimlik, finally ile
///   bosaltilir). Islemden sonra gercekten atilan zar dogrulanir.
/// - Onizleme: BuildAttempt (yalniz okur) + saf DevSmithDice; hicbir sey harcanmaz, yazilmaz.
/// Gercek islemler yalniz test oturumunda (DevSession.Mutable); onizleme her zaman.
/// </summary>
public static class DevSmith
{
    public sealed class Preview
    {
        public WeaponUpgradeAttempt attempt;
        public List<DevSmithOutcome> outcomes = new List<DevSmithOutcome>();
        /// <summary>Verilen zarla (varsa) hangi sonuc cikardi.</summary>
        public DevSmithOutcome? atRoll;
        public string note = "";
    }

    /// <summary>Son gercek islemin ozeti (panel ve test okur).</summary>
    public static string LastResult { get; private set; } = "";
    public static WeaponUpgradeResult Last { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { LastResult = ""; Last = null; }

    /// <summary>Silah listesi: sahnedeki PlayerCombat'in veritabani, yoksa bellekteki WeaponDatabase.</summary>
    public static WeaponDatabase Database()
    {
        PlayerCombat pc = Object.FindAnyObjectByType<PlayerCombat>();
        if (pc != null && pc.weaponDatabase != null) return pc.weaponDatabase;
        BlacksmithUI bs = Object.FindAnyObjectByType<BlacksmithUI>();
        if (bs != null && bs.weaponDatabase != null) return bs.weaponDatabase;
        WeaponDatabase[] all = Resources.FindObjectsOfTypeAll<WeaponDatabase>();
        return all.Length > 0 ? all[0] : null;
    }

    public static List<WeaponSO> Weapons()
    {
        var list = new List<WeaponSO>();
        WeaponDatabase db = Database();
        if (db != null && db.weapons != null)
            foreach (WeaponSO w in db.weapons) if (w != null) list.Add(w);
        return list;
    }

    public static WeaponSO Find(string key)
    {
        WeaponDatabase db = Database();
        return db != null ? db.GetWeaponByName(key) : null;
    }

    /// <summary>Yalniz onizleme: durumu degistirmez. roll verilirse o zarla cikacak sonuc da hesaplanir.</summary>
    public static Preview BuildPreview(WeaponSO weapon, int stones, float? roll = null)
    {
        var p = new Preview { attempt = WeaponProgressionService.BuildAttempt(weapon, stones) };
        WeaponUpgradeAttempt a = p.attempt;
        if (a.action == WeaponNextAction.Maxed) { p.note = string.IsNullOrEmpty(a.blockedReason) ? "Silah en yüksek gelişimde." : a.blockedReason; return p; }
        p.outcomes = DevSmithDice.Preview(a.action, a.currentLevel, a.rarity, a.successRate);
        if (roll.HasValue)
            p.atRoll = a.action == WeaponNextAction.Awaken
                ? DevSmithDice.ResolveAwaken(a.currentLevel, a.rarity, roll.Value, a.successRate)
                : DevSmithDice.ResolveLevel(a.currentLevel, a.rarity, roll.Value, a.successRate);
        if (!a.CanAttempt)
            p.note = !string.IsNullOrEmpty(a.blockedReason) ? "Gerçek işlem yapılamaz: " + a.blockedReason : "Gerçek işlem yapılamaz: malzeme/altın eksik.";
        if (a.action == WeaponNextAction.Awaken)
            p.note += (p.note.Length > 0 ? " " : "") + "Gerçek uyandırma Silahtar ilişki kaydını da işler (IliskiRules.NoteAwakenAttempt).";
        return p;
    }

    /// <summary>
    /// Gercek Demirci islemi (siradaki eylem: seviye ya da uyandirma). fixedRoll null = normal zar; dolu = sabit zar
    /// (yalniz test oturumu). Basarisizlikta reason doludur ve sonuc null olabilir.
    /// </summary>
    public static WeaponUpgradeResult Execute(WeaponSO weapon, int stones, float? fixedRoll, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return null;
        if (weapon == null) { reason = "Silah seçilmedi."; return null; }
        WeaponUpgradeAttempt a = WeaponProgressionService.BuildAttempt(weapon, stones);
        if (a.action == WeaponNextAction.Maxed) { reason = "Silah en yüksek gelişimde."; return null; }
        if (!a.CanAttempt) { reason = !string.IsNullOrEmpty(a.blockedReason) ? a.blockedReason : "Yeterli malzeme veya altın yok."; return null; }

        float? expected = fixedRoll.HasValue ? DevSmithDice.Clamp(fixedRoll.Value) : (float?)null;
        WeaponUpgradeResult r;
        try
        {
            WeaponProgressionService.DevNextRoll = expected;
            r = a.action == WeaponNextAction.Awaken
                ? WeaponProgressionService.TryAwaken(weapon, stones)
                : WeaponProgressionService.TryUpgrade(weapon, stones);
        }
        finally { WeaponProgressionService.DevNextRoll = null; }

        Last = r;
        string mode = expected.HasValue ? "sabit zar " + expected.Value.ToString("0.0000") : "normal zar";
        if (r == null || !r.executed)
        {
            reason = r != null ? r.message : "İşlem yapılmadı.";
            LastResult = weapon.name + ": " + reason;
            return r;
        }
        string check = "";
        if (expected.HasValue && Mathf.Abs(r.rolledValue - expected.Value) > 1e-6f)
        {
            check = " · UYARI: atılan zar " + r.rolledValue.ToString("0.0000") + " (beklenen " + expected.Value.ToString("0.0000") + ")";
            Debug.LogWarning("[DevMode] Demirci sabit zari tutmadi" + check);
        }
        LastResult = weapon.name + " · " + mode + " · zar " + r.rolledValue.ToString("0.0000") + " / şans %" + (r.finalSuccessRate * 100f).ToString("0.#")
                     + " · " + r.message + check;
        DevEventLog.Add(DevEventLog.Cat.Dev, "Demirci: " + LastResult);
        reason = "";
        return r;
    }

    /// <summary>Sabit zarla istenen sonucu (basari / basarisizlik) zorlar. Imkansizsa (sans %0 / %100) yapilmaz.</summary>
    public static WeaponUpgradeResult ExecuteForcing(WeaponSO weapon, int stones, bool success, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return null;
        WeaponUpgradeAttempt a = WeaponProgressionService.BuildAttempt(weapon, stones);
        if (!DevSmithDice.RollFor(success, a.successRate, out float roll, out reason)) return null;
        return Execute(weapon, stones, roll, out reason);
    }

    public static string OutcomeLabel(DevSmithOutcome o)
    {
        switch (o.outcome)
        {
            case WeaponAttemptOutcome.Success: return "Başarı";
            case WeaponAttemptOutcome.FailedLevelDropped: return "Başarısız (malzeme gider, seviye düşer)";
            case WeaponAttemptOutcome.FailedMaterialsLost: return o.heldByFloor ? "Başarısız (malzeme gider, nadirlik tabanı seviyeyi tuttu)" : "Başarısız (malzeme gider)";
            default: return "Geçersiz";
        }
    }
}
#endif
