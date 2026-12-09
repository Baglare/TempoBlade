using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// K20 Kirik Akor kitinin Play Mode denetimleri (-tbKitler). Kalip tamamlama gercek yoldan uretilir: tracker'a kalip
// zorlanir, saldiri vurgusu ayni kokle tuketilir ve birincil PatternCompleted olgusu CombatCore'dan yayimlanir
// (WeaponKitController -> kit). Kit durumu KirikAkorKit'in salt okunur test ozelliklerinden okunur.
public static partial class AstralGameplayPlaytest
{
    private const string KaId = WeaponKitCatalog.KirikAkor;

    private static float KaP(string key) => WeaponKitCatalog.Get(KaId).Require(key);

    private static KirikAkorKit KaFresh(PlayerCombat pc, WeaponRarity rarity, string oath = "")
    {
        KitEquip(pc, WeaponIds.FayHatti, WeaponRarity.Normal);
        KitEquip(pc, WeaponIds.KirikAkor, rarity, oath);
        return FhKitOf(pc) as KirikAkorKit;
    }

    /// <summary>Gercek kalip tamamlama olgusu: vurgu ayni kokle tuketilir, birincil PatternCompleted yayimlanir.</summary>
    private static void KaPattern(PlayerCombat pc, ComboPattern pattern, EnemyBase enemy, float damage)
    {
        ComboPatternTracker tr = pc.GetComponent<ComboPatternTracker>();
        if (tr == null || pattern == null) return;
        long root = CombatCore.Facts.NewRoot();
        tr.QueueForcedAccent(pattern);
        ComboPattern got;
        tr.ConsumeAccentForAttack(out got, root);
        CombatCore.Publish(CombatFactKind.PatternCompleted, root, damage, 0, ThreatBridge.EntityId(enemy), ThreatBridge.QualityOf(enemy), enemy);
    }

    private static IEnumerator KitKirikAkorChecks(PlayerCombat pc)
    {
        TempoManager tm = TempoManager.Instance;
        var es = new List<EnemyBase>();
        Vector2 aim = FhAim(pc);
        const float dmg = 12f;

        yield return KitClear();
        yield return FhSpawn(es, pc, aim * 1.4f, aim * 2f + new Vector2(-aim.y, aim.x) * 0.4f);
        EnemyBase a = es[0], b = es[1];
        KirikAkorKit k = KaFresh(pc, WeaponRarity.Normal);
        ComboPatternTracker tr = pc.GetComponent<ComboPatternTracker>();
        List<ComboPattern> pats = tr != null ? tr.Patterns.Where(p => p != null && !string.IsNullOrEmpty(p.id)).GroupBy(p => p.id).Select(g => g.First()).ToList()
            : new List<ComboPattern>();
        Check("kit:" + KaId + ":kurulum", k != null && pats.Count >= 3 && a != null && b != null, "kalip " + pats.Count);
        if (k == null || pats.Count < 3 || a == null || b == null) yield break;
        ComboPattern pA = pats[0], pB = pats[1], pC = pats[2];
        ComboPattern pD = pats.Count > 3 ? pats[3] : null, pE = pats.Count > 4 ? pats[4] : null;

        // 1) Normal: katman kapali.
        tm.SetTempoImmediate(0f, true);
        float hp0 = a.CurrentHealth;
        KaPattern(pc, pA, a, dmg);
        KaPattern(pc, pB, a, dmg);
        Check("kit:" + KaId + ":normaldeKatmanKapali", k.Distinct == 0 && k.AkortCount == 0 && Mathf.Approximately(a.CurrentHealth, hp0));

        // 2) Akort: farkli kaliplar besteyi buyutur ve vurgu isabetine ek ikincil hasar verir; tekrar besteyi kirar.
        k = KaFresh(pc, WeaponRarity.Nadir);
        KaPattern(pc, pA, a, dmg);
        KaPattern(pc, pB, a, dmg);
        float before = a.CurrentHealth;
        KaPattern(pc, pC, a, dmg);
        float want = dmg * 3 * KaP("akort_per_distinct");
        Check("kit:" + KaId + ":akortFarkliKalip", k.Distinct == 3 && k.AkortCount == 3 && Mathf.Abs(k.LastAkortBonus - want) < 0.01f && a.CurrentHealth < before,
            "farkli " + k.Distinct + ", bonus " + k.LastAkortBonus.ToString("F2") + " (beklenen " + want.ToString("F2") + ")");
        KaPattern(pc, pC, a, dmg);
        Check("kit:" + KaId + ":akortTekrarKirar", k.Distinct == 1 && k.LastPatternId == pC.id, k.Distinct);
        int cut0 = k.CutCount;
        tm.SetTempoImmediate(tm.tier3Start + 5f, true);
        KaPattern(pc, pA, a, dmg);
        Check("kit:" + KaId + ":sesNadirdeKapali", k.CutCount == cut0);

        // Ikincil (Child) olgu kite ulasmaz; kitin ikincil hasari kendini tetiklemez.
        int d0 = k.Distinct;
        long root = CombatCore.Facts.NewRoot();
        tr.QueueForcedAccent(pB);
        ComboPattern got;
        tr.ConsumeAccentForAttack(out got, root);
        CombatFact child = CombatFactBus.Child(CombatCore.Facts.Primary(CombatFactKind.HitLanded, root, CombatCore.Now), CombatFactKind.PatternCompleted);
        child.subject = a;
        CombatCore.Facts.Publish(child);
        a.TakeSecondaryDamage(2f, 0f, pc.gameObject, DamageOwner.Player);
        yield return null;
        Check("kit:" + KaId + ":ikincilHasarKendiniTetiklemez", k.Distinct == d0, d0 + " -> " + k.Distinct);

        // Uzun ara besteyi kapatir.
        k = KaFresh(pc, WeaponRarity.Nadir);
        KaPattern(pc, pA, a, dmg);
        yield return Seconds(KaP("akort_window") + 0.4f);
        Check("kit:" + KaId + ":uzunAraKapatir", k.Distinct == 0, k.Distinct);

        // 3) Ses: Destansi T2'de kalip degisimi sinirli ek kesik (cok hedef); ayni kalip ve dusuk Tempo kesik vermez.
        k = KaFresh(pc, WeaponRarity.Destansi);
        tm.SetTempoImmediate(tm.tier2Start + 5f, true);
        KaPattern(pc, pA, a, dmg);
        Check("kit:" + KaId + ":sesIlkKalipDegisimDegil", k.CutCount == 0);
        float hpB = b.CurrentHealth;
        KaPattern(pc, pB, a, dmg);
        Check("kit:" + KaId + ":sesKirikGecis", k.CutCount == 1 && k.LastCutHits == 2 && b.CurrentHealth < hpB, "kesik " + k.CutCount + ", isabet " + k.LastCutHits);
        float plainCut = k.LastCutDamage;
        KaPattern(pc, pC, a, dmg);
        Check("kit:" + KaId + ":sesSinirli", k.CutCount == 1, k.CutCount);
        yield return Seconds(KaP("ses_cut_cooldown") + 0.2f);
        tm.SetTempoImmediate(0f, true);
        KaPattern(pc, pA, a, dmg);
        Check("kit:" + KaId + ":sesDusukTempodaYok", k.CutCount == 1, k.CutCount);

        // 4) Kirik Beste: kosulsuzken bekleme harcanmaz; rakip varken baslar, besteye gore kesik sayisi, hasarla kesilir.
        yield return KitClear();
        k = KaFresh(pc, WeaponRarity.Efsanevi);
        WeaponKitController ctl = KitCtl(pc);
        bool used = ctl.TryAbilityForTest();
        Check("kit:" + KaId + ":yetenekKosulsuzHarcanmaz", !used && ctl.AbilityRemaining <= 0f, ctl.AbilityRemaining);
        aim = FhAim(pc);
        yield return FhSpawn(es, pc, aim * 1.4f, aim * 2f + new Vector2(-aim.y, aim.x) * 0.4f);
        a = es[0];
        b = es[1];
        used = ctl.TryAbilityForTest();
        Check("kit:" + KaId + ":yetenekBeklemeBaslar", used && ctl.AbilityRemaining > 0f && k.AbilityPending && k.LastBestePlanned == KirikAkorKitDef.AbilityBaseCuts,
            "plan " + k.LastBestePlanned + ", bekleme " + ctl.AbilityRemaining.ToString("F1"));
        yield return Seconds(2.2);
        Check("kit:" + KaId + ":yetenekKesikDizisi", k.BesteCutsFired == KirikAkorKitDef.AbilityBaseCuts && k.BesteHits >= KirikAkorKitDef.AbilityBaseCuts && !k.AbilityPending,
            "kesik " + k.BesteCutsFired + ", isabet " + k.BesteHits);
        Check("kit:" + KaId + ":yetenekCokluHedef", k.BesteHits > k.BesteCutsFired, k.BesteHits);

        yield return KitClear();
        yield return FhSpawn(es, pc, aim * 1.4f, aim * 2f + new Vector2(-aim.y, aim.x) * 0.4f);
        a = es[0];
        b = es[1];
        k = KaFresh(pc, WeaponRarity.Efsanevi);
        ctl = KitCtl(pc);
        KaPattern(pc, pA, a, dmg);
        KaPattern(pc, pB, a, dmg);
        KaPattern(pc, pC, a, dmg);
        used = ctl.TryAbilityForTest();
        Check("kit:" + KaId + ":yetenekBesteyleBuyur", used && k.LastBestePlanned == KirikAkorKitDef.AbilityMaxCuts, k.LastBestePlanned);
        yield return null;
        pc.currentHealth -= 1f; KitCtl(pc).NotifyHurtForTest(); // keepAlive sonraki karede doldurur; kit hazirlik basindaki candan dusus gorur
        yield return Seconds(2.2);
        Check("kit:" + KaId + ":yetenekHasarlaKesilir", k.BesteCutsFired < k.LastBestePlanned && !k.AbilityPending, "kesik " + k.BesteCutsFired + "/" + k.LastBestePlanned);

        // 5) Yeminler.
        yield return KitClear();
        yield return FhSpawn(es, pc, aim * 1.4f, aim * 2f + new Vector2(-aim.y, aim.x) * 0.4f);
        a = es[0];
        b = es[1];
        if (pD != null && pE != null)
        {
            k = KaFresh(pc, WeaponRarity.Efsanevi, KirikAkorKitDef.OathCadence);
            foreach (ComboPattern p in new[] { pA, pB, pC, pD, pE }) KaPattern(pc, p, a, dmg);
            int cad = k.Distinct;
            k = KaFresh(pc, WeaponRarity.Efsanevi, KirikAkorKitDef.OathDash);
            foreach (ComboPattern p in new[] { pA, pB, pC, pD, pE }) KaPattern(pc, p, a, dmg);
            Check("kit:" + KaId + ":yeminCadenceUzunBeste", cad == KirikAkorKitDef.MaxDistinct + KirikAkorKitDef.CadenceExtraDistinct && k.Distinct == KirikAkorKitDef.MaxDistinct,
                cad + " / " + k.Distinct);
        }
        else Check("kit:" + KaId + ":yeminCadenceUzunBeste", false, "bes farkli kalip yok: " + pats.Count);

        k = KaFresh(pc, WeaponRarity.Efsanevi, KirikAkorKitDef.OathDash);
        KaPattern(pc, pA, a, dmg);
        KaPattern(pc, pB, a, dmg);
        k.HandleDodgeStarted(Vector2.right);
        k.HandleDodgeEnded();
        Check("kit:" + KaId + ":bosDashYukVermez", !k.ForgivePending);
        CombatCore.Publish(CombatFactKind.Dodge, CombatCore.Facts.NewRoot(), 0f, 0, ThreatBridge.EntityId(a), ThreatBridge.QualityOf(a), a);
        bool pending = k.ForgivePending;
        KaPattern(pc, pB, a, dmg);
        int dashKept = k.Distinct;
        k = KaFresh(pc, WeaponRarity.Efsanevi, KirikAkorKitDef.OathCadence);
        KaPattern(pc, pA, a, dmg);
        KaPattern(pc, pB, a, dmg);
        CombatCore.Publish(CombatFactKind.Dodge, CombatCore.Facts.NewRoot(), 0f, 0, ThreatBridge.EntityId(a), ThreatBridge.QualityOf(a), a);
        KaPattern(pc, pB, a, dmg);
        Check("kit:" + KaId + ":yeminDashKayanAkor", pending && dashKept == 2 && k.Distinct == 1, "af " + pending + ", " + dashKept + " / " + k.Distinct);

        k = KaFresh(pc, WeaponRarity.Efsanevi, KirikAkorKitDef.OathOverdrive);
        tm.SetTempoImmediate(tm.tier2Start + 5f, true);
        KaPattern(pc, pA, a, dmg);
        KaPattern(pc, pB, a, dmg);
        Check("kit:" + KaId + ":yeminOverdriveSertKesik", k.CutCount == 1 && plainCut > 0f && k.LastCutDamage > plainCut * 1.2f,
            k.LastCutDamage.ToString("F2") + " / " + plainCut.ToString("F2"));

        // 6) Aclik: Mitik'te tekrarsiz uc kalip acar; dusuk Tempoda bile Kirik Gecis; tekrar yalniz bu gucu kapatir.
        k = KaFresh(pc, WeaponRarity.Destansi);
        tm.SetTempoImmediate(0f, true);
        foreach (ComboPattern p in new[] { pA, pB, pC }) KaPattern(pc, p, a, dmg);
        Check("kit:" + KaId + ":aclikDestansideKapali", !k.MythicActive && k.CutCount == 0);
        k = KaFresh(pc, WeaponRarity.Mitik);
        tm.SetTempoImmediate(0f, true);
        KaPattern(pc, pA, a, dmg);
        KaPattern(pc, pB, a, dmg);
        int cutsBefore = k.CutCount;
        KaPattern(pc, pC, a, dmg);
        Check("kit:" + KaId + ":aclikAcilir", k.MythicActive && k.CutCount == cutsBefore + 1, "acik " + k.MythicActive + ", kesik " + k.CutCount);
        KaPattern(pc, pC, a, dmg);
        Check("kit:" + KaId + ":aclikKosulBozulunca", !k.MythicActive && k.Distinct == 1 && KitCtl(pc).AbilityUnlocked);

        // 7) Silah degisimi.
        KaPattern(pc, pA, a, dmg);
        KirikAkorKit old = k;
        KitEquip(pc, WeaponIds.AnneninKiliciAlinan, WeaponRarity.Mitik);
        Check("kit:" + KaId + ":silahDegisimiTemizler", old.Disposed && old.Distinct == 0 && !old.MythicActive && !old.AbilityPending
            && KitCtl(pc).ActiveKitId == WeaponKitCatalog.AnneninKilici);
        tm.SetTempoImmediate(0f, true);
    }
}
