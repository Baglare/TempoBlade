using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// K20 Babanin Boynuzu (danisman taslagi) Play Mode denetimleri (-tbKitler). Ortak KitC* yardimcilari Dikilitas dosyasinda.
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator KitBabaninBoynuzuChecks(PlayerCombat pc)
    {
        const string P = "kit:" + WeaponKitCatalog.BabaninBoynuzu + ":";
        string W = WeaponIds.BabaninBoynuzuAlinan;
        WeaponKitController ctl = KitCtl(pc);
        Vector2 Me() => pc.transform.position;
        BabaninBoynuzuKit K() => BabaninBoynuzuKit.TestActive;
        WeaponKitDef def = WeaponKitCatalog.Get(WeaponKitCatalog.BabaninBoynuzu);
        KitCTempo(0);

        // 0) Alinan ve Verilen ayni kit.
        string alinan = KitEquip(pc, WeaponIds.BabaninBoynuzuAlinan, WeaponRarity.Normal);
        string verilen = KitEquip(pc, WeaponIds.BabaninBoynuzuVerilen, WeaponRarity.Normal);
        Check(P + "alinanVerilenAyniKit", alinan == WeaponKitCatalog.BabaninBoynuzu && verilen == alinan, alinan + " / " + verilen);

        // 1) Normal: katman kapali.
        yield return KitCTargets(1.6f, 1);
        EnemyBase t = KitCLiving(Me()).FirstOrDefault();
        KitEquip(pc, W, WeaponRarity.Normal);
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        KitCFact(CombatFactKind.ClashWon, t);
        Check(P + "normaldeKatmanKapali", K() != null && K().TestStacks(t) == 0 && !ctl.AbilityUnlocked && string.IsNullOrEmpty(ctl.StatusLine),
            "yuk " + (K() != null ? K().TestStacks(t) : -1) + ", durum '" + ctl.StatusLine + "'");

        // 2) Akort (Nadir): agir isabet yuk ekler; sonraki agir isabet yuk basina ek hasar; hafif isabet ve iska yuk vermez.
        KitEquip(pc, W, WeaponRarity.Nadir);
        K().TestResetCounters();
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: false);
        int afterLight = K().TestStacks(t);
        int h1 = KitCNextAttack();
        KitCHit(K(), pc, t, h1, 10f, heavy: true);
        KitCHit(K(), pc, t, h1, 10f, heavy: true, hitIndex: 1);
        int afterFirst = K().TestStacks(t);
        int dealtFirst = K().TestDealtCount;
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        Check(P + "akortAgirIsabetYukler", afterLight == 0 && afterFirst == 1 && dealtFirst == 0 && K().TestStacks(t) == 2,
            "hafif " + afterLight + ", ilk " + afterFirst + ", ikinci " + K().TestStacks(t));
        Check(P + "akortYukBasinaEkHasar", K().TestDealtCount == 1 && K().TestLastBonus > 0f, "ek " + K().TestLastBonus);
        KitCFact(CombatFactKind.ClashWon, t);
        Check(P + "akortClashYukler", K().TestStacks(t) == 3);
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        Check(P + "akortUstSinir", K().TestStacks(t) == Mathf.RoundToInt(def.Require("akort_cap")), "yuk " + K().TestStacks(t));
        int sw = KitCNextAttack();
        KitCSwing(K(), sw, false);
        KitCFact(CombatFactKind.Dodge, t);
        KitCChildFact(CombatFactKind.ClashWon, t);
        Check(P + "iskaVeBosDashYukVermez", K().TestStacks(t) == Mathf.RoundToInt(def.Require("akort_cap")));
        K().Tick(Time.time + def.Require("akort_life") + 1f);
        Check(P + "akortYukOmurDolar", K().TestStacks(t) == 0);

        // 3) Ses (Destansi): T2'de dolan yuk gecikmeli Boynuz Darbesi'ne doner, yuk sifirlanir; T0'da donmez.
        yield return KitCTargets(1.6f, 1);
        t = KitCLiving(Me()).FirstOrDefault();
        KitEquip(pc, W, WeaponRarity.Destansi);
        KitCTempo(0);
        for (int i = 0; i < 3; i++) KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        yield return GameSeconds((float)(def.Require("ses_delay") + 0.3f));
        bool lowNoBurst = K().TestBursts == 0 && K().TestStacks(t) == 3;
        K().Tick(Time.time + def.Require("akort_life") + 1f);
        KitCTempo(2);
        K().TestResetCounters();
        int factsDuring;
        using (var probe = new KitCFactProbe())
        {
            for (int i = 0; i < 3; i++) KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
            factsDuring = probe.primary;
        }
        yield return GameSeconds((float)(def.Require("ses_delay") + 0.3f));
        Check(P + "sesBoynuzDarbesi", lowNoBurst && K().TestBursts == 1 && K().TestStacks(t) == 0, "T0 " + lowNoBurst + ", darbe " + K().TestBursts);
        Check(P + "ikincilHasarKendiniTetiklemez", factsDuring == 0 && K().TestStacks(t) == 0, "birincil olgu " + factsDuring);
        KitCTempo(0);

        // 4) Coklu hedef: tek agir saldiri her rakibe bir yuk.
        yield return KitCTargets(1.6f, 3, 0.6f);
        List<EnemyBase> many = KitCLiving(Me());
        KitEquip(pc, W, WeaponRarity.Nadir);
        int mm = KitCNextAttack();
        foreach (EnemyBase e in many) KitCHit(K(), pc, e, mm, 10f, heavy: true);
        Check(P + "cokluHedef", many.Count == 3 && many.All(e => K().TestStacks(e) == 1), string.Join(",", many.Select(e => K().TestStacks(e))));

        // 5) Aktif (Efsanevi): hedefsiz harcanmaz; bicme yuk ekler; hasar almak bozmaz (Coken Yildiz'dan fark).
        yield return KitClear();
        KitCReequip(pc, W, WeaponRarity.Efsanevi);
        Check(P + "efsanevideYetenekAcik", ctl.AbilityUnlocked && ctl.AbilityName == "Kök Salış", ctl.AbilityName);
        Check(P + "yetenekHedefsizHarcanmaz", !ctl.TryAbilityForTest() && ctl.AbilityRemaining <= 0f);
        yield return KitCTargets(1.2f, 2, 0.8f);
        List<EnemyBase> near = KitCLiving(Me());
        K().TestResetCounters();
        bool fired = ctl.TryAbilityForTest();
        Check(P + "yetenekBeklemeBaslar", fired && ctl.AbilityRemaining > 0f && K().TestAbilityPending);
        float hp = pc.currentHealth;
        pc.currentHealth = Mathf.Max(1f, hp - 1f);
        yield return GameSeconds((float)(def.Require("ability_windup") + 0.35f));
        pc.currentHealth = hp;
        Check(P + "yetenekHasarlaBozulmaz", !K().TestAbilityPending && K().TestDealtCount == near.Count && near.All(e => K().TestStacks(e) == 1),
            "vurulan " + K().TestDealtCount + "/" + near.Count);

        // 6) Yeminler.
        yield return KitCTargets(1.6f, 1);
        t = KitCLiving(Me()).FirstOrDefault();
        float Kor(string oath)
        {
            KitEquip(pc, W, WeaponRarity.Efsanevi, oath);
            KitCTempo(3);
            K().Tick(Time.time + def.Require("akort_life") + 1f);
            K().TestResetCounters();
            KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
            KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
            return K().TestLastBonus;
        }
        float korPlain = Kor(""), korOath = Kor(BabaninBoynuzuKitDef.OathOverdrive);
        Check(P + "yeminKor", korPlain > 0f && Mathf.Abs(korOath / korPlain - def.Require("oath_kor_mult")) < 0.03f, "yeminsiz " + korPlain + ", Kor " + korOath);
        KitCTempo(0);
        K().Tick(Time.time + def.Require("akort_life") + 1f);
        KitEquip(pc, W, WeaponRarity.Efsanevi);
        KitCFact(CombatFactKind.PerfectParry, t);
        int siperPlain = K().TestStacks(t);
        KitEquip(pc, W, WeaponRarity.Efsanevi, BabaninBoynuzuKitDef.OathParry);
        KitCFact(CombatFactKind.PerfectParry, t);
        Check(P + "yeminSiper", siperPlain == 0 && K().TestStacks(t) == 1, "yeminsiz " + siperPlain + ", Siper " + K().TestStacks(t));
        K().Tick(Time.time + def.Require("akort_life") + 1f);
        KitEquip(pc, W, WeaponRarity.Efsanevi);
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: false, accent: true);
        int ezgiPlain = K().TestStacks(t);
        KitEquip(pc, W, WeaponRarity.Efsanevi, BabaninBoynuzuKitDef.OathCadence);
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: false, accent: true);
        Check(P + "yeminAtaEzgisi", ezgiPlain == 0 && K().TestStacks(t) == 1, "yeminsiz " + ezgiPlain + ", Ezgi " + K().TestStacks(t));
        K().Tick(Time.time + def.Require("akort_life") + 1f);

        // 7) Aclik (Mitik): T2 + iki agir saldiri isabeti acar; Efsanevi'de acmaz; aciksa agir isabet 2 yuk; iska, hasar
        //    ya da Tempo dususu kapatir (yalniz Mitik guc).
        KitEquip(pc, W, WeaponRarity.Efsanevi);
        KitCTempo(2);
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        bool legend = K().TestMythicActive;
        K().Tick(Time.time + def.Require("akort_life") + 1f);
        KitEquip(pc, W, WeaponRarity.Mitik);
        KitCSwing(K(), KitCNextAttack(), false); // seriyi sifirla
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        bool afterOne = K().TestMythicActive;
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        bool afterTwo = K().TestMythicActive;
        K().Tick(Time.time + def.Require("akort_life") + 1f); // yuk temizlenir, Ocak (T2 + seri) surer
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        Check(P + "aclikAcilir", !legend && !afterOne && afterTwo && K().TestMythicActive
            && K().TestStacks(t) == Mathf.RoundToInt(def.Require("mythic_gain")),
            "Efsanevi " + legend + ", bir " + afterOne + ", iki " + afterTwo + ", yuk " + K().TestStacks(t));
        KitCSwing(K(), KitCNextAttack(), false);
        bool whiffOff = !K().TestMythicActive;
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        KitCFact(CombatFactKind.DamageTaken, t);
        bool hurtOff = !K().TestMythicActive;
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        bool on = K().TestMythicActive;
        KitCTempo(0);
        K().Tick(Time.time);
        Check(P + "aclikKosulBozulincaKapanir", whiffOff && hurtOff && on && !K().TestMythicActive,
            "iska " + whiffOff + ", hasar " + hurtOff + ", yeniden " + on + ", Tempo dususu " + !K().TestMythicActive);
        K().Tick(Time.time + def.Require("akort_life") + 1f);
        KitCHit(K(), pc, t, KitCNextAttack(), 10f, heavy: true);
        Check(P + "aclikKapanincaAkortSurer", K().TestStacks(t) == Mathf.RoundToInt(def.Require("akort_gain")), "yuk " + K().TestStacks(t));

        // 8) Silah degisimi.
        BabaninBoynuzuKit old = K();
        KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
        Check(P + "silahDegisimindeTemizlik", BabaninBoynuzuKit.TestActive == null && old != null && old.TestStacks(t) == 0
            && !old.TestMythicActive && ctl.ActiveKitId == WeaponKitCatalog.SwordRhythm, ctl.ActiveKitId);
        KitCTempo(0);
    }
}
