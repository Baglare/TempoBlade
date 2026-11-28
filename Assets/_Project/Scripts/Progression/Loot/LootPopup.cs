using System.Globalization;
using UnityEngine;

/// <summary>
/// Ganimet yuzen yazisi. Projenin mevcut DamagePopupManager.CreateText tesisini kullanir: "savas yazilari" ayarina
/// (TempoSettings.CombatText) uyar, havuzludur ve oyun koordinatinda dogar (derinlik kamerasi donusumunu popup'in kendi
/// dunya-uzayi TMP'si zaten halleder). Yonetici sahnede yoksa sessizce hicbir sey gostermez.
/// </summary>
public static class LootPopup
{
    private const float BaseHeight = 0.9f;
    private const float LineSpacing = 0.42f;

    /// <summary>"+N Esya" satiri ve (varsa) yanlilik izi satiri. lineIndex: ayni oldurmede ust uste binmemesi icin sira.</summary>
    public static void Show(Vector3 position, string itemId, int count, bool hasBias, LootBiasKey biasKey,
        WeaponType biasWeapon, float biasMultiplier, int lineIndex = 0)
    {
        DamagePopupManager manager = DamagePopupManager.Instance;
        if (manager == null || count <= 0) return;

        ItemInfo info = ItemDatabaseSO.GetInfo(itemId);
        float y = BaseHeight - lineIndex * LineSpacing * 2f;
        float size = 5f + Mathf.Min(3, (int)info.rarity) * 0.6f;
        manager.CreateText(position + Vector3.up * y, "+" + count + " " + info.displayName, ColorFor(info.rarity), size);

        if (hasBias)
        {
            string label = BiasLabel(biasKey, biasWeapon, biasMultiplier);
            if (!string.IsNullOrEmpty(label))
                manager.CreateText(position + Vector3.up * (y - LineSpacing), label, TempoUITheme.TextDim, 3.6f);
        }
    }

    public static Color ColorFor(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Nadir: return TempoUITheme.Cyan;
            case ItemRarity.Destansi: return TempoUITheme.Violet;
            case ItemRarity.Efsanevi: return TempoUITheme.Crimson;
            case ItemRarity.Mitik: return Color.Lerp(TempoUITheme.Crimson, Color.white, 0.4f);
            default: return TempoUITheme.TextBright;
        }
    }

    /// <summary>"Hançer izi ×2", "Savuşturma izi ×2", "Çarpışma izi ×2"... (carpan 1.5 ve ustuyse; ondaliksiz ise tam sayi).</summary>
    public static string BiasLabel(LootBiasKey key, WeaponType weapon, float multiplier)
    {
        string name;
        switch (key)
        {
            case LootBiasKey.WeaponType: name = WeaponLabel(weapon); break;
            case LootBiasKey.DashHit: name = "Atılış"; break;
            case LootBiasKey.Parried: name = "Savuşturma"; break;
            case LootBiasKey.Clashed: name = "Çarpışma"; break;
            case LootBiasKey.AccentHit: name = "Vurgu"; break;
            case LootBiasKey.HighTempo: name = "Yüksek tempo"; break;
            case LootBiasKey.Finisher: name = "İnfaz"; break;
            default: return null;
        }
        string text = name + " izi";
        if (multiplier >= 1.5f)
            text += " ×" + multiplier.ToString("0.#", CultureInfo.InvariantCulture);
        return text;
    }

    public static string WeaponLabel(WeaponType type)
    {
        switch (type)
        {
            case WeaponType.Sword: return "Kılıç";
            case WeaponType.DualBlades: return "Hançer";
            case WeaponType.Katana: return "Katana";
            case WeaponType.Greatsword: return "Büyük Kılıç";
            case WeaponType.Spear: return "Mızrak";
            case WeaponType.Scythe: return "Tırpan";
            case WeaponType.WarHammer: return "Savaş Çekici";
            case WeaponType.DualSwords: return "İkiz Kılıç";
            case WeaponType.DemonHand: return "İblis Eli";
            default: return "Silah";
        }
    }
}
