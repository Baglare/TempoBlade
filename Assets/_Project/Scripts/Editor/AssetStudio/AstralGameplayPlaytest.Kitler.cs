using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// K20 (-tbKitler): on dort silah kitinin Play Mode denetimi. Ortak bolum her silah icin kimlik -> kit eslemesini,
/// Normal -> Mitik katmanlarini, Yeminleri, aktif yetenek beklemesini, silah degisimini ve ebeveyn esitligini olcer;
/// kitlerin kendi davranis denetimleri AstralGameplayPlaytest.Kit<Ad>.cs dosyalarindadir.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static Dictionary<string, WeaponSO> kitWeapons;

    /// <summary>Kalici kimlikten silah varligi (editor: butun WeaponSO varliklari taranir).</summary>
    private static WeaponSO KitWeapon(string weaponId)
    {
        if (kitWeapons == null)
        {
            kitWeapons = new Dictionary<string, WeaponSO>();
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponSO", new[] { "Assets/_Project/ScriptableObjects/Weapons" }))
            {
                WeaponSO w = AssetDatabase.LoadAssetAtPath<WeaponSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (w != null && !string.IsNullOrEmpty(w.weaponId)) kitWeapons[w.weaponId] = w;
            }
        }
        WeaponSO found;
        return kitWeapons.TryGetValue(weaponId, out found) ? found : null;
    }

    private static WeaponKitController KitCtl(PlayerCombat pc) => pc != null ? pc.GetComponent<WeaponKitController>() : null;

    /// <summary>Silahi kusanir, nadirligini ve Yeminini (kayit yalitiminda) yazar, kiti hemen cozer. Kit kimligini dondurur.</summary>
    private static string KitEquip(PlayerCombat pc, string weaponId, WeaponRarity rarity, string oathId = "")
    {
        WeaponSO w = KitWeapon(weaponId);
        if (w == null || pc == null) return null;
        WeaponProgressionService.SetWeaponRarity(w.weaponName, rarity, false);
        WeaponProgressionService.SetOathId(w.weaponName, oathId ?? string.Empty, false);
        pc.EquipWeapon(w);
        WeaponKitController ctl = KitCtl(pc);
        if (ctl == null) return null;
        ctl.ResolveNow();
        return ctl.ActiveKitId;
    }

    /// <summary>Sersem, uzun omurlu hedef: kit denetimleri icin (saldirmaz, yerinde durur).</summary>
    private static EnemyBase KitTarget(Vector2 at, string prefab = "Enemy_Melee", float stun = 30f)
    {
        EnemyBase e = SpawnDummy(at, prefab);
        if (e != null) e.Stun(stun);
        return e;
    }

    /// <summary>Odadaki butun dusmanlari sahipsiz hasarla kaldirir (denetimler arasi temizlik; odul uretmez).</summary>
    private static IEnumerator KitClear()
    {
        foreach (EnemyBase e in Living())
            for (int i = 0; i < 24 && e != null && e.IsAlive; i++) e.TakeSecondaryDamage(100000f, 0f, null);
        yield return null;
        yield return null;
    }

    private static IEnumerator KitlerScenario()
    {
        report["schema"] = "tb.kitler/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null) { Check("oyunAcildi", false); yield break; }
        keepAlive = true;
        AttackRangeDisplay.Override = false;
        yield return StartRoom("Room_01.asset", null);
        yield return F8();
        yield return Seconds(0.5);
        PlayerCombat pc = Player();
        AstralSliceInputRig.Pair(pc.gameObject);
        yield return KitClear();

        // 1) Her silah: kimlik -> kit, katmanlar, Yeminler, yetenek.
        var kitOfWeapon = new Dictionary<string, string>();
        foreach (string id in WeaponIds.All)
        {
            WeaponSO w = KitWeapon(id);
            Check("kit:varlik:" + id, w != null);
            if (w == null) continue;
            string want = WeaponKitCatalog.KitIdForWeapon(id);
            string normal = KitEquip(pc, id, WeaponRarity.Normal);
            WeaponKitController ctl = KitCtl(pc);
            Check("kit:esleme:" + id, normal == want && !string.IsNullOrEmpty(want), "beklenen " + want + ", kurulan " + normal);
            Check("kit:normaldeYetenekKapali:" + id, ctl != null && !ctl.AbilityUnlocked);
            kitOfWeapon[id] = normal;
            string legend = KitEquip(pc, id, WeaponRarity.Efsanevi);
            List<OathOption> oaths = WeaponKitDefaults.GetOaths(w);
            Check("kit:efsanevideYetenekAcik:" + id, ctl != null && ctl.AbilityUnlocked && ctl.AbilityName == WeaponKitDefaults.GetAbilityName(w)
                && !string.IsNullOrEmpty(ctl.AbilityName), ctl != null ? ctl.AbilityName : "denetleyici yok");
            Check("kit:yeminSecenekleri:" + id, oaths.Count >= 2 && oaths.Select(o => o.id).Distinct().Count() == oaths.Count,
                string.Join(", ", oaths.Select(o => o.id + "/" + o.axisId)));
            bool textsOk = true;
            foreach (WeaponRarity r in new[] { WeaponRarity.Nadir, WeaponRarity.Destansi, WeaponRarity.Mitik })
            {
                KitLayerText t = WeaponKitDefaults.GetLayerText(w, r);
                textsOk &= !string.IsNullOrEmpty(t.title) && !string.IsNullOrEmpty(t.description);
            }
            KitLayerText ab = WeaponKitDefaults.GetLayerText(w, WeaponRarity.Efsanevi);
            Check("kit:katmanMetinleri:" + id, textsOk && !string.IsNullOrEmpty(ab.abilityName) && !string.IsNullOrEmpty(ab.abilityDescription));
            // Her Yemin secilebilir ve kit yeniden kurulmadan katmana yansir.
            foreach (OathOption o in oaths)
                Check("kit:yemin:" + o.id, KitEquip(pc, id, WeaponRarity.Mitik, o.id) == want);
            yield return null;
        }
        Check("kit:onDortMekanikKimlik", kitOfWeapon.Values.Where(v => !string.IsNullOrEmpty(v)).Distinct().Count() == 14,
            kitOfWeapon.Values.Distinct().Count());
        Check("kit:ebeveynEsitligi", kitOfWeapon.ContainsKey(WeaponIds.AnneninKiliciAlinan)
            && kitOfWeapon[WeaponIds.AnneninKiliciAlinan] == kitOfWeapon[WeaponIds.AnneninKiliciVerilen]
            && kitOfWeapon[WeaponIds.BabaninBoynuzuAlinan] == kitOfWeapon[WeaponIds.BabaninBoynuzuVerilen]);

        // 2) Kitlerin kendi davranislari.
        yield return KitFayHattiChecks(pc); yield return KitClear();
        yield return KitKirikAkorChecks(pc); yield return KitClear();
        yield return KitIkizKiymikChecks(pc); yield return KitClear();
        yield return KitSonCinlamaChecks(pc); yield return KitClear();
        yield return KitDikilitasChecks(pc); yield return KitClear();
        yield return KitOndenGidenChecks(pc); yield return KitClear();
        yield return KitKalanIplikChecks(pc); yield return KitClear();
        yield return KitCokenYildizChecks(pc); yield return KitClear();
        yield return KitBirbiriniArayanChecks(pc); yield return KitClear();
        yield return KitDogumPencesiChecks(pc); yield return KitClear();
        yield return KitAnneninKiliciChecks(pc); yield return KitClear();
        yield return KitBabaninBoynuzuChecks(pc); yield return KitClear();

        Check("senaryoBitti", true);
    }
}
