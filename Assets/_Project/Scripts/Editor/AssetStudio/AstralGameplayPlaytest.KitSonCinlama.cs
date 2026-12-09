using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// K20 Son Cinlama kitinin Play Mode denetimleri (-tbKitler). Deterministik: savunma olgulari CombatCore.Publish ile
/// birincil yayimlanir, isabetler kitin gercek isabet kodundan (TestHit) gecer. Yardimcilar: KitB* (KitIkizKiymik dosyasi).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator KitSonCinlamaChecks(PlayerCombat pc)
    {
        const string K = "kit:" + WeaponKitCatalog.SonCinlama + ":";
        string W = WeaponIds.SonCinlama;
        WeaponKitDef def = WeaponKitCatalog.Get(WeaponKitCatalog.SonCinlama);
        float Pm(string key) => def.Require(key);
        Vector2 P() => pc.transform.position;
        const float dmg = 20f;
        yield return KitClear();
        KitBTier(0);

        EnemyBase e = KitTarget(P() + new Vector2(1.5f, 0f));
        EnemyBase o = KitTarget(P() + new Vector2(-1.5f, 0f));
        yield return Seconds(0.3);

        // 1) Normal: katman kapali.
        var kit = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Normal);
        KitBFact(CombatFactKind.PerfectParry, e);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "normaldeKatmanKapali", kit != null && kit.CounterCount == 0 && string.IsNullOrEmpty(KitCtl(pc).StatusLine));

        // 2) Akort: Perfect Parry -> yeni saldiriyla karsilik; canda olculur.
        kit = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Nadir);
        float hp0 = e != null ? e.CurrentHealth : 0f;
        long parryRoot = KitBFact(CombatFactKind.PerfectParry, e);
        kit?.TestHit(KitBHit(pc, e, dmg), parryRoot); // savunmanin kendi kokunden isabet karsilik degil
        int sameRoot = kit != null ? kit.CounterCount : -1;
        kit?.TestHit(KitBHit(pc, o, dmg), CombatCore.Facts.NewRoot()); // baska dusman isareti tuketmez
        int otherEnemy = kit != null ? kit.CounterCount : -1;
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "akortPerfectParryKarsilik", sameRoot == 0 && otherEnemy == 0 && kit.CounterCount == 1
            && KitBNear(kit.LastCounterDamage, dmg * Pm("akort_bonus")) && e != null && e.CurrentHealth < hp0,
            "ayni kok " + sameRoot + ", baska dusman " + otherEnemy + ", karsilik " + (kit != null ? kit.CounterCount : -1) + ", hasar "
            + (kit != null ? kit.LastCounterDamage.ToString("F2") : "-"));
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "cinlamaTekKarsilik", kit != null && kit.CounterCount == 1);
        KitBFact(CombatFactKind.ClashWon, e);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "kazanilanClashCinlatir", kit != null && kit.CounterCount == 2);
        // Siradan Parry ve bosa Parry cinlatmaz (sahte savunma yuk vermez).
        KitBFact(CombatFactKind.Parry, e);
        KitBFact(CombatFactKind.ParryWhiffed, e);
        KitBFact(CombatFactKind.ClashEven, e);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "siradanBosParryCinlatmaz", kit != null && kit.CounterCount == 2 && kit.RulesState.MarkCount == 0);
        // Iska karsilik harcamaz: isaret duruyor.
        KitBFact(CombatFactKind.PerfectParry, e);
        kit?.HandleSwingFinished(new PlayerSwingResult { attackId = ++kitBAttackId, anyHit = false, time = Time.time });
        Check(K + "iskaIsaretiHarcamaz", kit != null && kit.RulesState.IsMarked(ThreatBridge.EntityId(e), Time.time));
        yield return GameSeconds(Pm("akort_window") + 0.2f);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "cinlamaSuresiDolar", kit != null && kit.CounterCount == 2 && kit.RulesState.MarkCount == 0);

        // 3) Ses: T2'de gecikmeli ikinci kesik, T0'da yok; hasar alinca soner; ikincil kesik kendini tetiklemez.
        kit = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Destansi);
        KitBFact(CombatFactKind.PerfectParry, e);
        KitBTier(0);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        yield return GameSeconds(Pm("ses_delay") + 0.25f);
        int echoT0 = kit != null ? kit.EchoCount : -1;
        KitBFact(CombatFactKind.PerfectParry, e);
        KitBTier(2);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        yield return GameSeconds(Pm("ses_delay") + 0.25f);
        Check(K + "sesT0Yok", echoT0 == 0, echoT0);
        Check(K + "sesT2GecikmeliKesik", kit != null && kit.EchoCount == 1 && KitBNear(kit.LastEchoDamage, dmg * Pm("ses_echo")),
            kit != null ? kit.EchoCount + " / " + kit.LastEchoDamage.ToString("F2") : "kit yok");
        Check(K + "ikincilKendiniTetiklemez", kit != null && kit.CounterCount == 2 && kit.RulesState.MarkCount == 0);
        KitBFact(CombatFactKind.PerfectParry, e);
        KitBTier(2);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        int cancel0 = kit != null ? kit.CancelledCount : -1;
        yield return KitBHurtPlayer(pc, Pm("ses_delay") + 0.25f);
        Check(K + "sesHasarlaSoner", kit != null && kit.EchoCount == 1 && kit.CancelledCount == cancel0 + 1,
            kit != null ? "cinlama " + kit.EchoCount + ", sonen " + (kit.CancelledCount - cancel0) : "kit yok");
        KitBTier(0);
        yield return KitClear();

        // 4) Aktif: Tek Cizgi. Kosulsuz harcanmaz; dar; en cok iki hedef; cinlayan hedefe carpan; hazirlikta hasar dusurur.
        kit = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Efsanevi);
        WeaponKitController ctl = KitCtl(pc);
        bool none = ctl != null && !ctl.TryAbilityForTest();
        Check(K + "yetenekKosulsuzHarcanmaz", none && ctl.AbilityRemaining <= 0f, ctl != null ? ctl.AbilityRemaining : -1f);
        Vector2 aim = KitBAim(pc);
        Vector2 side = new Vector2(-aim.y, aim.x);
        EnemyBase l1 = KitTarget(P() + aim * 1.2f);
        EnemyBase l2 = KitTarget(P() + aim * 2.0f);
        EnemyBase l3 = KitTarget(P() + aim * 2.8f);
        EnemyBase off = KitTarget(P() + aim * 1.6f + side * 1.3f);
        yield return Seconds(0.3);
        float offHp = off != null ? off.CurrentHealth : 0f;
        float l3Hp = l3 != null ? l3.CurrentHealth : 0f;
        KitBFact(CombatFactKind.PerfectParry, l1); // l1 cinliyor: carpanli kesik
        bool used = ctl != null && ctl.TryAbilityForTest();
        Check(K + "yetenekBeklemeBaslar", used && ctl.AbilityRemaining > 0f, ctl != null ? ctl.AbilityRemaining : -1f);
        yield return GameSeconds(Pm("ability_windup") + 0.25f);
        Check(K + "yetenekEnCokIkiHedef", kit != null && kit.LineCount == 1 && kit.LastLineVictims == Mathf.RoundToInt(Pm("ability_max_targets"))
            && l3 != null && Mathf.Approximately(l3.CurrentHealth, l3Hp), kit != null ? kit.LastLineVictims : -1);
        Check(K + "yetenekDar", off != null && Mathf.Approximately(off.CurrentHealth, offHp), off != null ? offHp + " -> " + off.CurrentHealth : "-");
        Check(K + "yetenekCinlayanaCarpan", kit != null && kit.LastLinePlainDamage > 0f
            && KitBNear(kit.LastLineMarkedDamage, kit.LastLinePlainDamage * Pm("ability_marked_mult")),
            kit != null ? kit.LastLineMarkedDamage.ToString("F2") + " / " + kit.LastLinePlainDamage.ToString("F2") : "kit yok");
        kit = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Efsanevi);
        ctl = KitCtl(pc);
        KitTarget(P() + KitBAim(pc) * 1.5f);
        yield return Seconds(0.3);
        int cancelA = kit != null ? kit.CancelledCount : -1;
        bool used2 = ctl != null && ctl.TryAbilityForTest();
        yield return KitBHurtPlayer(pc, Pm("ability_windup") + 0.25f);
        Check(K + "yetenekHazirliktaHasarlaDuser", used2 && kit.LineCount == 0 && kit.CancelledCount == cancelA + 1 && ctl.AbilityRemaining > 0f,
            kit != null ? "kesik " + kit.LineCount + ", dusen " + (kit.CancelledCount - cancelA) : "kit yok");
        yield return KitClear();

        // 5) Yeminler.
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);
        // Sessizlik (Parry): uzun cinlama ve denge hasari.
        float late = Pm("akort_window") * (1f + Pm("oath_parry_window_mult")) * 0.5f;
        var parryKit = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Efsanevi, SonCinlamaKitDef.OathParry);
        KitBFact(CombatFactKind.PerfectParry, e);
        yield return GameSeconds(late);
        parryKit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        var plainKit = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Efsanevi, SonCinlamaKitDef.OathCadence);
        KitBFact(CombatFactKind.PerfectParry, e);
        yield return GameSeconds(late);
        plainKit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "yeminParrySessizlik", parryKit != null && plainKit != null && parryKit.CounterCount == 1 && plainKit.CounterCount == 0
            && KitBNear(parryKit.LastCounterStability, dmg * Pm("oath_parry_stability")),
            "yeminle " + (parryKit != null ? parryKit.CounterCount : -1) + " (denge " + (parryKit != null ? parryKit.LastCounterStability.ToString("F1") : "-")
            + "), yeminsiz " + (plainKit != null ? plainKit.CounterCount : -1));
        // Son Nota (Cadence): kalip tamamlama cinlatir (kalibin kendi kokunden isabet karsilik degil).
        int Pattern(string oath)
        {
            var k = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Efsanevi, oath);
            long root = KitBFact(CombatFactKind.PatternCompleted, e);
            k?.TestHit(KitBHit(pc, e, dmg), root);
            k?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
            return k != null ? k.CounterCount : -1;
        }
        yield return KitClear();
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);
        int cadYes = Pattern(SonCinlamaKitDef.OathCadence), cadNo = Pattern(SonCinlamaKitDef.OathParry);
        Check(K + "yeminCadenceSonNota", cadYes == 1 && cadNo == 0, "yeminle " + cadYes + ", yeminsiz " + cadNo);
        yield return KitClear();
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);
        // Taskin Cinlama (Overdrive): T3'te bir cinlama iki karsilik.
        int Overdrive(string oath)
        {
            var k = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Efsanevi, oath);
            KitBTier(3);
            KitBFact(CombatFactKind.PerfectParry, e);
            for (int i = 0; i < 3; i++) k?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
            return k != null ? k.CounterCount : -1;
        }
        int odYes = Overdrive(SonCinlamaKitDef.OathOverdrive), odNo = Overdrive(SonCinlamaKitDef.OathParry);
        Check(K + "yeminOverdriveTaskin", odYes == Mathf.RoundToInt(Pm("oath_overdrive_hits")) && odNo == 1, "yeminle " + odYes + ", yeminsiz " + odNo);
        KitBTier(0);

        // 6) Aclik: art arda karsiliklar acar (pay artar, siradan Parry cinlatir); hasar kapatir; Efsanevi'de acilmaz.
        int need = Mathf.RoundToInt(Pm("mythic_chain"));
        yield return KitClear();
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);
        var legend = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Efsanevi, SonCinlamaKitDef.OathParry);
        for (int i = 0; i < need; i++) { KitBFact(CombatFactKind.PerfectParry, e); legend?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot()); }
        bool legendMythic = legend != null && legend.RulesState.MythicActive;
        // Karsilik payi dusmani olduremesin diye taze hedef (her karsilik 8, toplam ~70 can).
        yield return KitClear();
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);
        kit = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Mitik, SonCinlamaKitDef.OathParry);
        for (int i = 0; i < need; i++) { KitBFact(CombatFactKind.PerfectParry, e); kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot()); }
        bool open = kit != null && kit.RulesState.MythicActive;
        KitBFact(CombatFactKind.Parry, e);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "aclikAcilir", open && !legendMythic && kit.CounterCount == need + 1
            && KitBNear(kit.LastCounterDamage, dmg * (Pm("akort_bonus") + Pm("mythic_bonus"))),
            "acik " + open + ", karsilik " + (kit != null ? kit.CounterCount : -1) + ", pay " + (kit != null ? (kit.LastCounterDamage / dmg).ToString("F3") : "-")
            + ", Efsanevi'de " + legendMythic);
        KitBFact(CombatFactKind.DamageTaken, e);
        Check(K + "aclikHasarlaKapanir", kit != null && !kit.RulesState.MythicActive && kit.RulesState.Chain == 0);
        for (int i = 0; i < need; i++) { KitBFact(CombatFactKind.PerfectParry, e); kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot()); }
        bool reopen = kit != null && kit.RulesState.MythicActive;
        KitBFact(CombatFactKind.ClashLost, e);
        Check(K + "aclikSavunmaHatasiylaKapanir", reopen && !kit.RulesState.MythicActive);
        KitBFact(CombatFactKind.Parry, e);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "aclikKapaliyakenSiradanParryCinlatmaz", kit != null && kit.CounterCount == 2 * need + 1);

        // 7) Silah degisimi: isaret ve zincir temizlenir.
        var old = kit;
        KitBFact(CombatFactKind.PerfectParry, e);
        var back = KitBFresh<SonCinlamaKit>(pc, W, WeaponRarity.Mitik);
        Check(K + "silahDegisimindeTemizlik", old != null && back != null && old != back && old.RulesState.MarkCount == 0 && old.RulesState.Chain == 0
            && back.RulesState.MarkCount == 0 && back.CounterCount == 0);
    }
}
