using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// K20 Birbirini Arayan kitinin Play Mode denetimleri (-tbKitler). Deterministik: basari ve hata olgulari CombatCore.Publish
/// ile birincil yayimlanir, isabetler kitin gercek isabet kodundan (TestHit; bitiris bilgisi acik) gecer.
/// Yardimcilar: KitB* (KitIkizKiymik dosyasi).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator KitBirbiriniArayanChecks(PlayerCombat pc)
    {
        const string K = "kit:" + WeaponKitCatalog.BirbiriniArayan + ":";
        string W = WeaponIds.BirbiriniArayan;
        WeaponKitDef def = WeaponKitCatalog.Get(WeaponKitCatalog.BirbiriniArayan);
        float Pm(string key) => def.Require(key);
        Vector2 P() => pc.transform.position;
        const float dmg = 20f;
        long R() => CombatCore.Facts.NewRoot();
        yield return KitClear();
        KitBTier(0);

        EnemyBase e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);

        // 1) Normal: katman kapali.
        var kit = KitBFresh<BirbiriniArayanKit>(pc, W, WeaponRarity.Normal);
        kit?.TestHit(KitBHit(pc, e, dmg), R(), false);
        KitBFact(CombatFactKind.Dodge, e);
        kit?.TestHit(KitBHit(pc, e, dmg), R(), false);
        Check(K + "normaldeKatmanKapali", kit != null && kit.TransitionCount == 0 && kit.RulesState.Steps == 0 && string.IsNullOrEmpty(KitCtl(pc).StatusLine));

        // 2) Akort: isabet -> Dash -> isabet: iki basamak, gecis isabeti ek hasar; ayni tur tekrari gecis degil.
        kit = KitBFresh<BirbiriniArayanKit>(pc, W, WeaponRarity.Nadir);
        float hp0 = e != null ? e.CurrentHealth : 0f;
        kit?.TestHit(KitBHit(pc, e, dmg), R(), false);
        KitBFact(CombatFactKind.Dodge, e);
        kit?.TestHit(KitBHit(pc, e, dmg), R(), false);
        Check(K + "akortGecisIsabeti", kit != null && kit.TransitionCount == 1 && kit.RulesState.Steps == 2
            && KitBNear(kit.LastTransitionDamage, dmg * 2f * Pm("akort_per_step")) && e != null && e.CurrentHealth < hp0,
            kit != null ? "gecis " + kit.TransitionCount + ", Uyum " + kit.RulesState.Steps + ", hasar " + kit.LastTransitionDamage.ToString("F2") : "kit yok");
        kit?.TestHit(KitBHit(pc, e, dmg), R(), false);
        Check(K + "ayniTurGecisDegil", kit != null && kit.TransitionCount == 1 && kit.RulesState.Steps == 2);
        PlayerAttackHitFeedbackData same = KitBHit(pc, e, dmg);
        KitBFact(CombatFactKind.PerfectParry, e);
        kit?.TestHit(same, R(), false);
        kit?.TestHit(same, R(), false);
        Check(K + "tekSaldiriTekGecis", kit != null && kit.TransitionCount == 2 && kit.RulesState.Steps == 4, kit != null ? kit.RulesState.Steps : -1);
        Check(K + "uyumUstSinir", kit != null && kit.RulesState.Steps == Mathf.RoundToInt(Pm("akort_max_steps")));

        // 3) Bos Dash yuk vermez; iska ve hasar Uyumu sifirlar.
        int steps0 = kit != null ? kit.RulesState.Steps : -1;
        kit?.HandleDodgeStarted(Vector2.right);
        kit?.HandleDodgeEnded();
        Check(K + "bosDashYukVermez", kit != null && kit.RulesState.Steps == steps0 && kit.RulesState.LastFamily == DuetFamily.Hit);
        KitBFact(CombatFactKind.AttackWhiffed, e);
        Check(K + "iskaSifirlar", kit != null && kit.RulesState.Steps == 0);
        kit?.TestHit(KitBHit(pc, e, dmg), R(), false);
        KitBFact(CombatFactKind.Dodge, e);
        KitBFact(CombatFactKind.DamageTaken, e);
        Check(K + "hasarSifirlar", kit != null && kit.RulesState.Steps == 0);
        yield return KitClear();

        // 4) Ses: Duet. T2 kombo bitirisi; ikinci kilic yakindaki baska dusmani arar; T0'da ve bitiris disinda yok.
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        EnemyBase near = KitTarget(P() + new Vector2(1.5f, 1.4f));
        yield return Seconds(0.3);
        kit = KitBFresh<BirbiriniArayanKit>(pc, W, WeaponRarity.Destansi);
        KitBTier(0);
        kit?.TestHit(KitBHit(pc, e, dmg), R(), true);
        int duetT0 = kit != null ? kit.DuetCount : -1;
        KitBTier(2);
        kit?.TestHit(KitBHit(pc, e, dmg), R(), false);
        int duetNoFinisher = kit != null ? kit.DuetCount : -1;
        float nearHp = near != null ? near.CurrentHealth : 0f;
        kit?.TestHit(KitBHit(pc, e, dmg), R(), true);
        Check(K + "sesT0Yok", duetT0 == 0, duetT0);
        Check(K + "sesBitirisDisindaYok", duetNoFinisher == 0, duetNoFinisher);
        Check(K + "sesDuetBaskaHedefiArar", kit != null && kit.DuetCount == 1 && kit.LastDuetTarget == near && near != null && near.CurrentHealth < nearHp
            && KitBNear(kit.LastDuetDamage, dmg * Pm("ses_duet")), kit != null ? kit.DuetCount + " / " + (kit.LastDuetTarget != null ? kit.LastDuetTarget.name : "-") : "kit yok");
        int stepsBefore = kit != null ? kit.RulesState.Steps : -1;
        yield return GameSeconds(0.2f);
        Check(K + "ikincilKendiniTetiklemez", kit != null && kit.RulesState.Steps == stepsBefore && kit.DuetCount == 1 && kit.TransitionCount == 0);
        KitBTier(0);
        yield return KitClear();

        // 5) Aktif: Karsilikli Dans. Kosulsuz harcanmaz; dort kesik saga/sola; coklu hedef; hasar alinca kalan kesikler duser.
        kit = KitBFresh<BirbiriniArayanKit>(pc, W, WeaponRarity.Efsanevi);
        WeaponKitController ctl = KitCtl(pc);
        bool none = ctl != null && !ctl.TryAbilityForTest();
        Check(K + "yetenekKosulsuzHarcanmaz", none && ctl.AbilityRemaining <= 0f, ctl != null ? ctl.AbilityRemaining : -1f);
        Vector2 aim = KitBAim(pc);
        EnemyBase left = KitTarget(P() + (Vector2)(Quaternion.Euler(0f, 0f, 25f) * (Vector3)aim) * 1.5f);
        EnemyBase right = KitTarget(P() + (Vector2)(Quaternion.Euler(0f, 0f, -25f) * (Vector3)aim) * 1.5f);
        yield return Seconds(0.3);
        float lh = left != null ? left.CurrentHealth : 0f, rh = right != null ? right.CurrentHealth : 0f;
        bool used = ctl != null && ctl.TryAbilityForTest();
        Check(K + "yetenekBeklemeBaslar", used && ctl.AbilityRemaining > 0f, ctl != null ? ctl.AbilityRemaining : -1f);
        int cuts = Mathf.RoundToInt(Pm("ability_cuts"));
        yield return GameSeconds(Pm("ability_interval") * cuts + 0.3f);
        Check(K + "yetenekDortKesikCokluHedef", kit != null && kit.DanceCuts == cuts && kit.DanceHits == cuts && left != null && right != null
            && left.CurrentHealth < lh && right.CurrentHealth < rh, kit != null ? "kesik " + kit.DanceCuts + ", isabet " + kit.DanceHits : "kit yok");
        Check(K + "yetenekUyumBeslemez", kit != null && kit.RulesState.Steps == 0 && kit.RulesState.LastFamily == DuetFamily.None);
        kit = KitBFresh<BirbiriniArayanKit>(pc, W, WeaponRarity.Efsanevi);
        ctl = KitCtl(pc);
        bool used2 = ctl != null && ctl.TryAbilityForTest();
        // Hasar kesiklerden once: kalan butun kesikler duser (taahhut riski).
        yield return KitBHurtPlayer(pc, Pm("ability_interval") * cuts + 0.3f);
        Check(K + "yetenekHasarlaKesilir", used2 && kit != null && kit.DanceCuts < cuts, kit != null ? kit.DanceCuts : -1);
        yield return KitClear();

        // 6) Yeminler.
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);
        int StepsAfterDash(string oath)
        {
            var k = KitBFresh<BirbiriniArayanKit>(pc, W, WeaponRarity.Efsanevi, oath);
            k?.TestHit(KitBHit(pc, e, dmg), R(), false);
            KitBFact(CombatFactKind.Dodge, e);
            return k != null ? k.RulesState.Steps : -1;
        }
        int dashYes = StepsAfterDash(BirbiriniArayanKitDef.OathDash), dashNo = StepsAfterDash(BirbiriniArayanKitDef.OathParry);
        Check(K + "yeminDashAdimAdim", dashYes == Mathf.RoundToInt(Pm("oath_dash_step")) && dashNo == 1, "yeminle " + dashYes + ", yeminsiz " + dashNo);
        int PatternSwitch(string oath)
        {
            var k = KitBFresh<BirbiriniArayanKit>(pc, W, WeaponRarity.Efsanevi, oath);
            k?.TestHit(KitBHit(pc, e, dmg), R(), false);
            KitBFact(CombatFactKind.PatternCompleted, e);
            k?.TestHit(KitBHit(pc, e, dmg), R(), false);
            return k != null ? k.TransitionCount : -1;
        }
        int cadYes = PatternSwitch(BirbiriniArayanKitDef.OathCadence), cadNo = PatternSwitch(BirbiriniArayanKitDef.OathDash);
        Check(K + "yeminCadenceKesintisiz", cadYes == 1 && cadNo == 0, "yeminle " + cadYes + ", yeminsiz " + cadNo);
        int ParryDuet(string oath, out float hpDrop)
        {
            var k = KitBFresh<BirbiriniArayanKit>(pc, W, WeaponRarity.Efsanevi, oath);
            float h = e != null ? e.CurrentHealth : 0f;
            KitBFact(CombatFactKind.Parry, e);
            hpDrop = e != null ? h - e.CurrentHealth : 0f;
            return k != null ? k.ParryDuetCount : -1;
        }
        int parryYes = ParryDuet(BirbiriniArayanKitDef.OathParry, out float dropYes), parryNo = ParryDuet(BirbiriniArayanKitDef.OathDash, out float dropNo);
        Check(K + "yeminParryKarsiEzgi", parryYes == 1 && parryNo == 0 && dropYes > 0f && dropNo <= 0f,
            "yeminle " + parryYes + " (can -" + dropYes.ToString("F1") + "), yeminsiz " + parryNo + " (can -" + dropNo.ToString("F1") + ")");
        yield return KitClear();

        // 7) Aclik: Uyum tavanda acilir; her gecis isabeti T0'da da Duet cagirir; hasar kapatir; Efsanevi'de acilmaz.
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);
        void Build(BirbiriniArayanKit k)
        {
            k?.TestHit(KitBHit(pc, e, dmg), R(), false);
            KitBFact(CombatFactKind.Dodge, e);
            k?.TestHit(KitBHit(pc, e, dmg), R(), false);
            KitBFact(CombatFactKind.ClashWon, e);
            k?.TestHit(KitBHit(pc, e, dmg), R(), false);
        }
        var legend = KitBFresh<BirbiriniArayanKit>(pc, W, WeaponRarity.Efsanevi, BirbiriniArayanKitDef.OathParry);
        Build(legend);
        bool legendMythic = legend != null && legend.RulesState.MythicActive;
        kit = KitBFresh<BirbiriniArayanKit>(pc, W, WeaponRarity.Mitik, BirbiriniArayanKitDef.OathDash);
        KitBTier(0);
        Build(kit);
        bool open = kit != null && kit.RulesState.MythicActive;
        int duet0 = kit != null ? kit.DuetCount : -1;
        KitBFact(CombatFactKind.Dodge, e);
        KitBTier(0);
        kit?.TestHit(KitBHit(pc, e, dmg), R(), false);
        Check(K + "aclikAcilirGecisteDuet", open && !legendMythic && kit.DuetCount == duet0 + 1,
            "acik " + open + ", Uyum " + (kit != null ? kit.RulesState.Steps : -1) + ", Duet " + duet0 + " -> " + (kit != null ? kit.DuetCount : -1)
            + ", Efsanevi'de " + legendMythic);
        Check(K + "aclikDurumSatiri", KitCtl(pc).StatusLine.Contains("Sonsuz Düet"), KitCtl(pc).StatusLine);
        KitBFact(CombatFactKind.DamageTaken, e);
        Check(K + "aclikHasarlaKapanir", kit != null && !kit.RulesState.MythicActive && kit.RulesState.Steps == 0);

        // 8) Silah degisimi: Uyum temizlenir.
        var old = kit;
        Build(kit);
        var back = KitBFresh<BirbiriniArayanKit>(pc, W, WeaponRarity.Mitik);
        Check(K + "silahDegisimindeTemizlik", old != null && back != null && old != back && old.RulesState.Steps == 0 && back.RulesState.Steps == 0
            && back.DuetCount == 0);
    }
}
