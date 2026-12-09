using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// K20 DogumPencesi kitinin Play Mode denetimleri (-tbKitler). Kit, kendi olay kapilarindan belirlenmis verilerle surulur;
// form mevcut tek kaynaktan (HeroFormState) gecici olarak degistirilir ve sonunda geri konur (diske yazilmaz). Hasar
// gercek ikincil yoldan olculur (KitD* yardimcilari: AstralGameplayPlaytest.KitOndenGiden.cs).
public static partial class AstralGameplayPlaytest
{
    /// <summary>Tek isabetli bir saldiri (dist: temasin oyuncudan uzakligi; yoksa dusman merkezi).</summary>
    private static int KitDpHit(PlayerCombat pc, DogumPencesiKit kit, EnemyBase e, float dmg, float dist = -1f)
    {
        int a = KitDNextAttack();
        kit.HandleAttackStarted(KitDStart(pc, a, 1.4f));
        kit.HandleAttackHit(KitDHit(pc, e, a, dmg, false, dist));
        kit.HandleSwingFinished(KitDSwing(a, true, 1));
        return a;
    }

    private static IEnumerator KitDogumPencesiChecks(PlayerCombat pc)
    {
        const string K = "kit:" + WeaponKitCatalog.DogumPencesi + ":";
        WeaponKitDef def = WeaponKitCatalog.Get(WeaponKitCatalog.DogumPencesi);
        if (pc == null || def == null || KitWeapon(WeaponIds.DogumPencesi) == null) { Check(K + "onKosul", false, "oyuncu/tanim/silah yok"); yield break; }
        float D(string k) => def.Require(k);
        const float Dmg = 10f;
        var es = new List<EnemyBase>();
        var probe = new KitDProbe(pc);
        TempoBladeForm originalForm = HeroFormState.Current;
        try
        {
            yield return KitClear();
            Vector2 p = pc.transform.position;

            // 1) Normal: katman yok.
            Check(K + "esleme", KitEquip(pc, WeaponIds.DogumPencesi, WeaponRarity.Normal) == WeaponKitCatalog.DogumPencesi);
            var kit = KitDInstance<DogumPencesiKit>(pc);
            Check(K + "ornek", kit != null);
            if (kit == null) yield break;
            yield return KitDSpawn(es, p + new Vector2(1.0f, 0f), p + new Vector2(2.0f, 0.3f), p + new Vector2(1.3f, 1.5f));
            probe.Reset();
            KitDpHit(pc, kit, es[0], Dmg); KitDpHit(pc, kit, es[0], Dmg);
            Check(K + "normaldeKatmanKapali", probe.TotalHp == 0f && probe.St(es[0]) == 0f && kit.TestChain == 0, "zincir " + kit.TestChain);

            // 2) Akort / Kanin Cagrisi: yakin isabet zinciri ve basamakli denge hasari; uzak isabet kurmaz; iska sondurur;
            // ucu formda da calisir.
            KitEquip(pc, WeaponIds.DogumPencesi, WeaponRarity.Nadir);
            kit = KitDInstance<DogumPencesiKit>(pc);
            probe.Reset();
            KitDpHit(pc, kit, es[0], Dmg); KitDpHit(pc, kit, es[0], Dmg);
            float st2 = probe.St(es[0]);
            KitDpHit(pc, kit, es[0], Dmg);
            float st3 = probe.St(es[0]) - st2;
            float per = D("akort_stability_per_step");
            Check(K + "akortKaninCagrisi", kit.TestChain == 3 && KitDNear(Dmg * per * 3f, st3) < 0.01f && probe.TotalHp == 0f,
                "zincir " + kit.TestChain + ", 3. isabet denge " + st3);
            KitDpHit(pc, kit, es[1], Dmg, D("akort_close_range") + 0.4f);
            Check(K + "uzakIsabetZincirKurmaz", kit.TestChain == 3, "zincir " + kit.TestChain);
            for (int i = 0; i < 6; i++) KitDpHit(pc, kit, es[0], Dmg);
            Check(K + "akortZincirSinirli", kit.TestChain == Mathf.RoundToInt(D("akort_max_chain")), "zincir " + kit.TestChain);
            kit.HandleDodgeStarted(Vector2.right);
            kit.HandleDodgeEnded();
            Check(K + "bosDashYukVermez", kit.TestChain == Mathf.RoundToInt(D("akort_max_chain")) && !kit.TestDashArmed);
            KitDFact(CombatFactKind.AttackWhiffed);
            Check(K + "iskaSondurur", kit.TestChain == 0);
            Check(K + "ikincilKendiniTetiklemez", probe.attackHitEvents == 0 && probe.primaryHitFacts == 0,
                "OnAttackHit " + probe.attackHitEvents + ", birincil isabet olgusu " + probe.primaryHitFacts);
            foreach (TempoBladeForm f in new[] { TempoBladeForm.None, TempoBladeForm.Human, TempoBladeForm.Demon })
            {
                HeroFormState.SetForm(f, false);
                KitDFact(CombatFactKind.AttackWhiffed);
                probe.Reset();
                KitDpHit(pc, kit, es[0], Dmg); KitDpHit(pc, kit, es[0], Dmg);
                Check(K + "formdaCalisir:" + f, kit.TestChain == 2 && probe.St(es[0]) > 0f, "zincir " + kit.TestChain);
            }

            // 3) Ses / Tasan Doga: T2 ve zincir >= 2; yay forma gore; T0'da kapali.
            KitEquip(pc, WeaponIds.DogumPencesi, WeaponRarity.Destansi);
            kit = KitDInstance<DogumPencesiKit>(pc);
            HeroFormState.SetForm(TempoBladeForm.Human, false);
            KitDFact(CombatFactKind.AttackWhiffed);
            KitDTempo(0);
            int ses0 = kit.TestSesCount;
            KitDpHit(pc, kit, es[0], Dmg); KitDpHit(pc, kit, es[0], Dmg);
            Check(K + "sesT0Kapali", kit.TestSesCount == ses0);
            var arcs = new Dictionary<TempoBladeForm, float>();
            var wideHit = new Dictionary<TempoBladeForm, bool>();
            var nearHit = new Dictionary<TempoBladeForm, bool>();
            foreach (TempoBladeForm f in new[] { TempoBladeForm.Human, TempoBladeForm.None, TempoBladeForm.Demon })
            {
                HeroFormState.SetForm(f, false);
                KitDFact(CombatFactKind.AttackWhiffed);
                KitDTempo(2);
                KitDpHit(pc, kit, es[0], Dmg);
                probe.Reset();
                KitDTempo(2);
                KitDpHit(pc, kit, es[0], Dmg);
                arcs[f] = kit.TestLastSesArc;
                nearHit[f] = probe.Hp(es[1]) > 0f;
                wideHit[f] = probe.Hp(es[2]) > 0f;
            }
            Check(K + "sesInsanDar", KitDNear(D("ses_arc_human"), arcs[TempoBladeForm.Human]) < 0.01f && nearHit[TempoBladeForm.Human] && !wideHit[TempoBladeForm.Human],
                "yay " + arcs[TempoBladeForm.Human]);
            Check(K + "sesFormOncesiOrta", KitDNear(D("ses_arc_partial"), arcs[TempoBladeForm.None]) < 0.01f && nearHit[TempoBladeForm.None] && !wideHit[TempoBladeForm.None],
                "yay " + arcs[TempoBladeForm.None]);
            Check(K + "sesIblisGenis", KitDNear(D("ses_arc_demon"), arcs[TempoBladeForm.Demon]) < 0.01f && nearHit[TempoBladeForm.Demon] && wideHit[TempoBladeForm.Demon],
                "yay " + arcs[TempoBladeForm.Demon]);
            KitDTempo(0);

            // 4) Aktif: Koparis. Hedefsiz harcanmaz; Insan odakli, Iblis ikincil alan, form oncesi kismi; hasarla duser.
            var mults = new Dictionary<TempoBladeForm, float>();
            var splashes = new Dictionary<TempoBladeForm, float>();
            bool firstOk = true;
            foreach (TempoBladeForm f in new[] { TempoBladeForm.Human, TempoBladeForm.Demon, TempoBladeForm.None })
            {
                // Her form icin taze hedef ve komsu (onceki Koparis hedefi oldurmus olabilir).
                yield return KitClear();
                yield return KitDSpawn(es, p + new Vector2(1.2f, 0f), p + new Vector2(1.2f, 1.2f));
                HeroFormState.SetForm(f, false);
                KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
                KitEquip(pc, WeaponIds.DogumPencesi, WeaponRarity.Efsanevi);
                kit = KitDInstance<DogumPencesiKit>(pc);
                WeaponKitController c = KitCtl(pc);
                KitDpHit(pc, kit, es[0], 1f); KitDpHit(pc, kit, es[0], 1f);
                AstralSliceInputRig.PointAtGameplay(p + new Vector2(3f, 0f));
                yield return Seconds(0.2);
                probe.Reset();
                bool ok = c.TryAbilityForTest() && c.AbilityRemaining > 0f;
                firstOk &= ok;
                yield return GameSeconds((float)(D("ability_windup") + 0.25));
                mults[f] = kit.TestKoparisFired > 0 ? kit.TestLastKoparisMult : -1f;
                splashes[f] = probe.Hp(es[1]);
                Check(K + "yetenekZinciriTuketir:" + f, kit.TestChain == 0 && probe.St(es[0]) > 0f, "zincir " + kit.TestChain);
            }
            float baseMult = D("ability_damage") + D("ability_per_chain") * 2f;
            Check(K + "yetenekBeklemeBaslar", firstOk, "nisan " + pc.CurrentAimDirection);
            Check(K + "yetenekInsanOdakli", KitDNear(baseMult + D("ability_human_focus"), mults[TempoBladeForm.Human]) < 1e-3f && splashes[TempoBladeForm.Human] == 0f,
                "carpan " + mults[TempoBladeForm.Human] + ", sicrama " + splashes[TempoBladeForm.Human]);
            Check(K + "yetenekIblisAlanli", KitDNear(baseMult, mults[TempoBladeForm.Demon]) < 1e-3f
                && KitDNear(KitBaseHit(pc) * D("ability_splash_damage"), splashes[TempoBladeForm.Demon]) < 0.05f,
                "carpan " + mults[TempoBladeForm.Demon] + ", sicrama " + splashes[TempoBladeForm.Demon]);
            Check(K + "yetenekFormOncesiKismi", KitDNear(baseMult + D("ability_human_focus") * D("ability_partial_share"), mults[TempoBladeForm.None]) < 1e-3f
                && KitDNear(KitBaseHit(pc) * D("ability_splash_damage") * D("ability_partial_share"), splashes[TempoBladeForm.None]) < 0.05f,
                "carpan " + mults[TempoBladeForm.None] + ", sicrama " + splashes[TempoBladeForm.None]);
            Check(K + "yetenekKendiniTetiklemez", probe.attackHitEvents == 0 && probe.primaryHitFacts == 0);
            // Hedefsiz
            yield return KitClear();
            yield return KitDSpawn(es, p + new Vector2(1.2f, 0f));
            KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
            KitEquip(pc, WeaponIds.DogumPencesi, WeaponRarity.Efsanevi);
            kit = KitDInstance<DogumPencesiKit>(pc);
            WeaponKitController ctl = KitCtl(pc);
            AstralSliceInputRig.PointAtGameplay(p + new Vector2(-3f, -3f));
            yield return Seconds(0.2);
            Check(K + "yetenekHedefsizHarcanmaz", !ctl.TryAbilityForTest() && ctl.AbilityRemaining == 0f, "nisan " + pc.CurrentAimDirection);
            // Hazirlikta hasar alinirsa duser.
            AstralSliceInputRig.PointAtGameplay(p + new Vector2(3f, 0f));
            yield return Seconds(0.2);
            probe.Reset();
            bool fired = ctl.TryAbilityForTest();
            pc.currentHealth -= 1f; KitCtl(pc).NotifyHurtForTest();
            yield return GameSeconds((float)(D("ability_windup") + 0.25));
            pc.currentHealth += 1f;
            Check(K + "yetenekHasarlaDuser", fired && kit.TestKoparisCancelled == 1 && kit.TestKoparisFired == 0 && probe.TotalHp == 0f,
                "iptal " + kit.TestKoparisCancelled + ", ates " + kit.TestKoparisFired);

            // 5) Yeminler.
            yield return KitClear();
            yield return KitDSpawn(es, p + new Vector2(1.0f, 0f), p + new Vector2(2.0f, 0.3f), p + new Vector2(1.3f, 1.5f));
            // Icgudu (Overdrive): T3'te iska yalniz bir basamak dusurur; Yeminsiz sondurur.
            KitEquip(pc, WeaponIds.DogumPencesi, WeaponRarity.Efsanevi);
            kit = KitDInstance<DogumPencesiKit>(pc);
            KitDFact(CombatFactKind.AttackWhiffed);
            KitDTempo(3);
            KitDpHit(pc, kit, es[0], 1f); KitDpHit(pc, kit, es[0], 1f); KitDpHit(pc, kit, es[0], 1f);
            KitDTempo(3);
            KitDFact(CombatFactKind.AttackWhiffed);
            int noOath = kit.TestChain;
            KitEquip(pc, WeaponIds.DogumPencesi, WeaponRarity.Efsanevi, DogumPencesiKitDef.OathOverdrive);
            kit = KitDInstance<DogumPencesiKit>(pc);
            KitDpHit(pc, kit, es[0], 1f); KitDpHit(pc, kit, es[0], 1f); KitDpHit(pc, kit, es[0], 1f);
            int before = kit.TestChain;
            KitDTempo(3);
            KitDFact(CombatFactKind.AttackWhiffed);
            Check(K + "yeminIcguduFarki", noOath == 0 && kit.TestChain == before - Mathf.RoundToInt(D("oath_overdrive_loss")),
                "Yeminsiz " + noOath + ", Icgudu " + before + "->" + kit.TestChain);
            KitDTempo(0);
            // Sicrayis (Dash): gercek kacinmadan sonraki ilk yakin isabet fazladan basamak.
            KitEquip(pc, WeaponIds.DogumPencesi, WeaponRarity.Efsanevi, DogumPencesiKitDef.OathDash);
            kit = KitDInstance<DogumPencesiKit>(pc);
            KitDFact(CombatFactKind.AttackWhiffed);
            kit.HandleDodgeStarted(Vector2.right);
            kit.HandleDodgeEnded();
            bool emptyDash = !kit.TestDashArmed;
            KitDFact(CombatFactKind.Dodge);
            bool armed = kit.TestDashArmed;
            KitDpHit(pc, kit, es[0], 1f);
            int jump = kit.TestChain;
            KitDpHit(pc, kit, es[0], 1f);
            Check(K + "yeminSicrayisFarki", emptyDash && armed && jump == 1 + Mathf.RoundToInt(D("oath_dash_steps")) && kit.TestChain == jump + 1,
                "bos Dash " + emptyDash + ", ilk " + jump + ", sonraki " + kit.TestChain);
            // Kanla Karsilik (Iblis): Insan formunda da Iblis uzantisi; Iblis formunda Kanli Kabul sonrasi geri donus;
            // Insan formunda Kanli Kabul kurmaz (form sarti).
            KitEquip(pc, WeaponIds.DogumPencesi, WeaponRarity.Efsanevi, DogumPencesiKitDef.OathDemon);
            kit = KitDInstance<DogumPencesiKit>(pc);
            HeroFormState.SetForm(TempoBladeForm.Human, false);
            KitDFact(CombatFactKind.AttackWhiffed);
            KitDTempo(2);
            KitDpHit(pc, kit, es[0], 1f);
            probe.Reset();
            KitDTempo(2);
            KitDpHit(pc, kit, es[0], 1f);
            Check(K + "yeminIblisInsanFormundaUzanti", KitDNear(D("ses_arc_demon"), kit.TestLastSesArc) < 0.01f && probe.Hp(es[2]) > 0f,
                "yay " + kit.TestLastSesArc);
            KitDFact(CombatFactKind.BloodAccept, null, 5f);
            Check(K + "yeminIblisFormSarti", !kit.TestDemonArmed);
            HeroFormState.SetForm(TempoBladeForm.Demon, false);
            KitDFact(CombatFactKind.BloodAccept, null, 5f);
            Check(K + "yeminIblisKurulur", kit.TestDemonArmed);
            probe.Reset();
            int ret0 = kit.TestDemonReturns;
            KitDTempo(0);
            KitDpHit(pc, kit, es[0], 1f);
            Check(K + "yeminKanlaKarsilikFarki", kit.TestDemonReturns == ret0 + 1 && probe.Hp(es[0]) >= KitBaseHit(pc) * D("oath_demon_return") - 0.01f && !kit.TestDemonArmed,
                "ek " + probe.Hp(es[0]));
            KitDTempo(0);

            // 6) Mitik / Dogum Hakki: T2 surdurulunce acilir (zincir siniri ve ek hasar); kademe dusunce yalniz bu guc kapanir.
            HeroFormState.SetForm(TempoBladeForm.Human, false);
            yield return KitClear();
            yield return KitDSpawn(es, p + new Vector2(1.0f, 0f), p + new Vector2(2.0f, 0.3f));
            KitEquip(pc, WeaponIds.DogumPencesi, WeaponRarity.Mitik);
            kit = KitDInstance<DogumPencesiKit>(pc);
            KitDTempo(2);
            Check(K + "aclikAnlikAcilmaz", !kit.TestMythicActive);
            double until = EditorApplication.timeSinceStartup + D("mythic_hold") + 0.6;
            while (EditorApplication.timeSinceStartup < until && !kit.TestMythicActive) { KitDTempo(2); yield return null; }
            Check(K + "aclikAcilir", kit.TestMythicActive);
            KitDTempo(2);
            KitDFact(CombatFactKind.AttackWhiffed);
            probe.Reset();
            for (int i = 0; i < 8; i++) { KitDTempo(2); KitDpHit(pc, kit, es[0], Dmg); }
            Check(K + "aclikZincirSiniri", kit.TestChain == Mathf.RoundToInt(D("mythic_max_chain")), "zincir " + kit.TestChain);
            Check(K + "aclikGucu", probe.Hp(es[0]) >= 8f * Dmg * D("mythic_bonus") - 0.05f, "ek " + probe.Hp(es[0]));
            KitDTempo(0);
            yield return null; yield return null;
            Check(K + "aclikKosulBozulunca", !kit.TestMythicActive && kit.TestChain <= Mathf.RoundToInt(D("akort_max_chain")),
                "Mitik " + kit.TestMythicActive + ", zincir " + kit.TestChain);
            probe.Reset();
            KitDpHit(pc, kit, es[0], Dmg);
            Check(K + "aclikKapanincaAkortSurer", probe.St(es[0]) > 0f && probe.Hp(es[0]) == 0f, "denge " + probe.St(es[0]) + ", can " + probe.Hp(es[0]));

            // 7) Silah degisimi.
            DogumPencesiKit old = kit;
            KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
            Check(K + "silahDegisimindeTemizlik", old.TestDisposed && old.TestChain == 0 && !old.TestMythicActive
                && KitCtl(pc).ActiveKitId == WeaponKitCatalog.SwordRhythm);
        }
        finally
        {
            probe.Dispose();
            KitDTempo(0);
            HeroFormState.SetForm(originalForm, false);
            WeaponSO w = KitWeapon(WeaponIds.DogumPencesi);
            if (w != null) WeaponProgressionService.SetOathId(w.weaponName, string.Empty, false);
        }
    }
}
