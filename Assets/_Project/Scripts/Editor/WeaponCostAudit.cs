using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// K30: silah yukseltme verisinin Unity'nin gercekten okudugu degerleri (denetim; hicbir varligi degistirmez).
/// izole kopya: isolated.py run --method WeaponCostAudit.DumpBatch --expect-result
/// </summary>
public static class WeaponCostAudit
{
    public static void DumpBatch()
    {
        var info = new Dictionary<string, object>();
        var rows = new List<object>();
        foreach (string guid in AssetDatabase.FindAssets("t:WeaponSO", new[] { "Assets/_Project/ScriptableObjects/Weapons" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            WeaponSO w = AssetDatabase.LoadAssetAtPath<WeaponSO>(path);
            if (w == null) continue;
            var cost = new List<object>();
            var rate = new List<object>();
            for (int i = 0; i < 15; i++) { cost.Add(w.GetUpgradeCost(i)); rate.Add(w.GetSuccessRate(i).ToString("F2")); }
            rows.Add(new Dictionary<string, object>
            {
                ["dosya"] = System.IO.Path.GetFileName(path), ["kimlik"] = w.weaponId, ["ad"] = w.weaponName, ["tur"] = w.weaponType.ToString(),
                ["upgradeCosts"] = w.upgradeCosts != null ? string.Join(",", w.upgradeCosts) : "null",
                ["successRates"] = w.successRates != null ? string.Join(",", w.successRates.Select(r => r.ToString("F2"))) : "null",
                ["ustYazma"] = w.upgradeScalingData != null && w.upgradeScalingData.useOverrideArrays,
                ["ustYazmaMaliyet"] = w.upgradeScalingData != null && w.upgradeScalingData.upgradeCosts != null ? string.Join(",", w.upgradeScalingData.upgradeCosts) : "null",
                ["enUstSeviye"] = WeaponSO.MaxUpgradeLevel, ["gecerliMaliyet"] = cost, ["gecerliSans"] = rate
            });
        }
        info["step"] = "k30-silah-maliyet-dokumu";
        info["ok"] = rows.Count > 0;
        info["silahlar"] = rows;
        info["errors"] = new List<object>();
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(info, -1));
        if (Application.isBatchMode) EditorApplication.Exit(rows.Count > 0 ? 0 : 3);
    }
}
