using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// K20 KalanIplik kitinin Play Mode denetimleri (-tbKitler). Kit, kendi olay kapilarindan belirlenmis verilerle surulur;
// hasar gercek ikincil yoldan olculur (KitD* yardimcilari: AstralGameplayPlaytest.KitOndenGiden.cs).
public static partial class AstralGameplayPlaytest
{
    /// <summary>Bir savurus: baslar, verilen dusmanlara birer gercek isabet, biter. Saldiri kimligini dondurur.</summary>
    private static int KitKiSwing(PlayerCombat pc, KalanIplikKit kit, IList<EnemyBase> targets, float dmg, bool accent = false)
    {
        int a = KitDNextAttack();
        kit.HandleAttackStarted(KitDStart(pc, a, 3f, accent));
        foreach (EnemyBase e in targets) kit.HandleAttackHit(KitDHit(pc, e, a, dmg, accent));
        kit.HandleSwingFinished(KitDSwing(a, targets.Count > 0, targets.Count, accent));
        return a;
    }

    private static IEnumerator KitKalanIplikChecks(PlayerCombat pc)
    {
        const string K = "kit:" + WeaponKitCatalog.KalanIplik + ":";
        WeaponKitDef def = WeaponKitCatalog.Get(WeaponKitCatalog.KalanIplik);
        if (pc == null || def == null || KitWeapon(WeaponIds.KalanIplik) == null) { Check(K + "onKosul", false, "oyuncu/tanim/silah yok"); yield break; }
        float D(string k) => def.Require(k);
        const float Dmg = 10f;
        var es = new List<EnemyBase>();
        var probe = new KitDProbe(pc);
        try
        {
            yield return KitClear();
            Vector2 p = pc.transform.position;
            Vector2[] trio = { p + new Vector2(1.6f, 0f), p + new Vector2(1.2f, 1.2f), p + new Vector2(1.2f, -1.2f) };

            // 1) Normal: katman yok.
            Check(K + "esleme", KitEquip(pc, WeaponIds.KalanIplik, WeaponRarity.Normal) == WeaponKitCatalog.KalanIplik);
            var kit = KitDInstance<KalanIplikKit>(pc);
            Check(K + "ornek", kit != null);
            if (kit == null) yield break;
            yield return KitDSpawn(es, trio);
            probe.Reset();
            KitKiSwing(pc, kit, es, Dmg);
            Check(K + "normaldeKatmanKapali", probe.TotalHp == 0f && kit.TestHarvestCount == 0, "ikincil " + probe.TotalHp);

            // 2) Akort / Hasat: tek hedefte bonus yok; uc hedefte her biri %24; ayni savurus iki kez odul vermez.
            KitEquip(pc, WeaponIds.KalanIplik, WeaponRarity.Nadir);
            kit = KitDInstance<KalanIplikKit>(pc);
            probe.Reset();
            KitKiSwing(pc, kit, new[] { es[0] }, Dmg);
            Check(K + "akortTekHedefBonusYok", probe.TotalHp == 0f, "ek " + probe.TotalHp);
            probe.Reset();
            int a = KitKiSwing(pc, kit, es, Dmg);
            float frac = KalanIplikKitRules.HarvestFraction(3, D("harvest_per_extra"), Mathf.RoundToInt(D("harvest_cap_extra")));
            Check(K + "akortHasatCokluHedef", es.All(e => KitDNear(Dmg * frac, probe.Hp(e)) < 0.01f) && KitDNear(frac, kit.TestLastHarvestFraction) < 1e-4f,
                string.Join(", ", es.Select(e => probe.Hp(e).ToString("F2"))));
            float total = probe.TotalHp;
            kit.HandleSwingFinished(KitDSwing(a, true, 3));
            Check(K + "ayniSavurusTekHasat", KitDNear(total, probe.TotalHp) < 0.01f);
            Check(K + "ikincilKendiniTetiklemez", probe.attackHitEvents == 0 && probe.primaryHitFacts == 0,
                "OnAttackHit " + probe.attackHitEvents + ", birincil isabet olgusu " + probe.primaryHitFacts);
            // Iska ya da iptal (isabetsiz savurus) Hasat uretmez.
            probe.Reset();
            KitKiSwing(pc, kit, new EnemyBase[0], Dmg);
            Check(K + "iskaYukVermez", probe.TotalHp == 0f);

            // 3) Ses / Olum Cemberi: T2'de uc hedefli savurus gecikmeli cember; T0'da ve iki hedefte yok.
            KitEquip(pc, WeaponIds.KalanIplik, WeaponRarity.Destansi);
            kit = KitDInstance<KalanIplikKit>(pc);
            probe.Reset();
            KitDTempo(0);
            int ring0 = kit.TestRingScheduled;
            KitKiSwing(pc, kit, es, Dmg);
            Check(K + "sesT0Kapali", kit.TestRingScheduled == ring0);
            KitDTempo(2);
            KitKiSwing(pc, kit, new[] { es[0], es[1] }, Dmg);
            Check(K + "sesIkiHedefYetmez", kit.TestRingScheduled == ring0);
            probe.Reset();
            KitDTempo(2);
            int fired0 = kit.TestRingFired;
            KitKiSwing(pc, kit, es, Dmg);
            float afterHarvest = probe.Hp(es[0]);
            yield return GameSeconds((float)(D("ses_delay") + 0.2));
            Check(K + "sesOlumCemberi", kit.TestRingScheduled == ring0 + 1 && kit.TestRingFired == fired0 + 1
                && probe.Hp(es[0]) > afterHarvest + 0.01f && KitDNear(D("ses_radius"), kit.TestLastRingRadius) < 1e-4f,
                "hasat " + afterHarvest + " -> " + probe.Hp(es[0]));

            // 4) Aktif: Kaderin Makasi. Hedefsiz harcanmaz; on ve arka agiz; Dash dusurur.
            KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
            KitEquip(pc, WeaponIds.KalanIplik, WeaponRarity.Efsanevi);
            kit = KitDInstance<KalanIplikKit>(pc);
            WeaponKitController ctl = KitCtl(pc);
            yield return KitClear();
            AstralSliceInputRig.PointAtGameplay(p + new Vector2(4f, 0f));
            yield return Seconds(0.2);
            Check(K + "yetenekHedefsizHarcanmaz", !ctl.TryAbilityForTest() && ctl.AbilityRemaining == 0f, "kalan " + ctl.AbilityRemaining);
            yield return KitDSpawn(es, p + new Vector2(1.5f, 0f), p + new Vector2(-1.5f, 0f));
            AstralSliceInputRig.PointAtGameplay(p + new Vector2(4f, 0f));
            yield return Seconds(0.2);
            probe.Reset();
            bool fired = ctl.TryAbilityForTest();
            Check(K + "yetenekBeklemeBaslar", fired && ctl.AbilityRemaining > 0f, "kalan " + ctl.AbilityRemaining);
            yield return GameSeconds((float)(D("ability_windup") + D("ability_gap") + 0.3));
            float mult = KalanIplikKitRules.ScissorMultiplier(2, D("ability_damage"), D("ability_per_extra"), Mathf.RoundToInt(D("ability_extra_cap")));
            Check(K + "yetenekIkiAgiz", kit.TestScissorHits == 2 && probe.Hp(es[0]) > 0f && probe.Hp(es[1]) > 0f && KitDNear(mult, kit.TestLastScissorMult) < 1e-4f,
                "isabet " + kit.TestScissorHits + ", on " + probe.Hp(es[0]) + ", arka " + probe.Hp(es[1]));
            Check(K + "yetenekKendiniTetiklemez", probe.attackHitEvents == 0 && probe.primaryHitFacts == 0);
            KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
            KitEquip(pc, WeaponIds.KalanIplik, WeaponRarity.Efsanevi);
            kit = KitDInstance<KalanIplikKit>(pc);
            ctl = KitCtl(pc);
            probe.Reset();
            bool fired2 = ctl.TryAbilityForTest();
            KitDDodge(kit, Vector2.up);
            yield return GameSeconds((float)(D("ability_windup") + D("ability_gap") + 0.3));
            Check(K + "yetenekDashIleDuser", fired2 && kit.TestScissorCancelled >= 2 && probe.TotalHp == 0f,
                "iptal " + kit.TestScissorCancelled + ", hasar " + probe.TotalHp);

            // 5) Yeminler.
            yield return KitClear();
            yield return KitDSpawn(es, trio[0], trio[1], trio[2], p + new Vector2(-1.4f, 0.6f), p + new Vector2(-1.4f, -0.6f), p + new Vector2(0f, 1.6f));
            // Gezgin Bicici (Dash): bos Dash yuk vermez; gercek kacinma sonraki savurusun Hasat'ini buyutur.
            KitEquip(pc, WeaponIds.KalanIplik, WeaponRarity.Efsanevi, KalanIplikKitDef.OathDash);
            kit = KitDInstance<KalanIplikKit>(pc);
            kit.HandleDodgeStarted(Vector2.right);
            kit.HandleDodgeEnded();
            Check(K + "bosDashYukVermez", !kit.TestDashArmed);
            KitDFact(CombatFactKind.LastMomentDodge);
            Check(K + "yeminGezginKurulur", kit.TestDashArmed);
            KitDTempo(0);
            KitKiSwing(pc, kit, es.Take(3).ToList(), Dmg);
            float dashFrac = kit.TestLastHarvestFraction;
            KitKiSwing(pc, kit, es.Take(3).ToList(), Dmg);
            Check(K + "yeminGezginBiciciFarki", KitDNear(frac * D("oath_dash_mult"), dashFrac) < 1e-4f && KitDNear(frac, kit.TestLastHarvestFraction) < 1e-4f,
                "Dash'li " + dashFrac + ", sonraki " + kit.TestLastHarvestFraction);
            // Son Hasat (Cadence): vurgulu savurusta daha cok ek hedef sayilir.
            KitEquip(pc, WeaponIds.KalanIplik, WeaponRarity.Efsanevi, KalanIplikKitDef.OathCadence);
            kit = KitDInstance<KalanIplikKit>(pc);
            KitKiSwing(pc, kit, es, Dmg);
            float plain6 = kit.TestLastHarvestFraction;
            KitKiSwing(pc, kit, es, Dmg, true);
            float accent6 = kit.TestLastHarvestFraction;
            Check(K + "yeminSonHasatFarki", accent6 > plain6 + 0.01f
                && KitDNear(KalanIplikKitRules.HarvestFraction(6, D("harvest_per_extra"), Mathf.RoundToInt(D("oath_cadence_cap"))), accent6) < 1e-4f,
                "vurgusuz " + plain6 + ", vurgulu " + accent6);
            // Kara Tirpan (Overdrive): T3'te iki hedef cember acar ve yaricap buyur; T2'de acmaz.
            KitEquip(pc, WeaponIds.KalanIplik, WeaponRarity.Efsanevi, KalanIplikKitDef.OathOverdrive);
            kit = KitDInstance<KalanIplikKit>(pc);
            int r0 = kit.TestRingScheduled;
            KitDTempo(2);
            KitKiSwing(pc, kit, new[] { es[0], es[1] }, Dmg);
            bool t2None = kit.TestRingScheduled == r0;
            KitDTempo(3);
            KitKiSwing(pc, kit, new[] { es[0], es[1] }, Dmg);
            Check(K + "yeminKaraTirpanFarki", t2None && kit.TestRingScheduled == r0 + 1
                && KitDNear(D("ses_radius") * D("oath_overdrive_radius_mult"), kit.TestLastRingRadius) < 1e-4f,
                "T2 cember yok " + t2None + ", yaricap " + kit.TestLastRingRadius);
            yield return GameSeconds((float)(D("ses_delay") + 0.2));
            KitDTempo(0);

            // 6) Mitik / Kacinilmaz Son: coklu savurus zinciri acar, iplikler kurulur; silah oldurmesi ipligi koparir;
            // IndirectKill koparmaz; tek hedefli savurus yalniz bu gucu kapatir.
            KitEquip(pc, WeaponIds.KalanIplik, WeaponRarity.Mitik);
            kit = KitDInstance<KalanIplikKit>(pc);
            yield return KitClear();
            yield return KitDSpawn(es, trio[0], trio[1], trio[2], p + new Vector2(-1.4f, 0.6f));
            KitDFact(CombatFactKind.AttackWhiffed);
            Check(K + "aclikBaslangictaKapali", !kit.TestMythicActive && kit.TestChain == 0);
            int need = Mathf.RoundToInt(D("mythic_chain"));
            for (int i = 0; i < need; i++) KitKiSwing(pc, kit, es, 1f);
            Check(K + "aclikAcilir", kit.TestMythicActive && kit.TestThreadCount == es.Count, "zincir " + kit.TestChain + ", iplik " + kit.TestThreadCount);
            yield return null;
            Check(K + "aclikIplikGorseli", kit.TestThreadSegments == es.Count - 1, "parca " + kit.TestThreadSegments);
            probe.Reset();
            EnemyBase victim = es[0];
            int snaps0 = kit.TestThreadSnaps;
            victim.TakeDamage(KoPlayerBlow(pc, 100000f));
            KitDFact(CombatFactKind.Kill, victim, 10f);
            float threadDmg = KitBaseHit(pc) * D("mythic_thread_damage");
            Check(K + "aclikIplikKoparir", kit.TestThreadSnaps == snaps0 + 1 && es.Skip(1).All(e => KitDNear(threadDmg, probe.Hp(e)) < 0.05f),
                "kopma " + (kit.TestThreadSnaps - snaps0) + ", " + string.Join(", ", es.Skip(1).Select(e => probe.Hp(e).ToString("F2"))) + " (beklenen " + threadDmg.ToString("F2") + ")");
            probe.Reset();
            KitDFact(CombatFactKind.IndirectKill, es[1], 10f);
            Check(K + "indirectKillTetiklemez", kit.TestThreadSnaps == snaps0 + 1 && probe.TotalHp == 0f);
            KitDFact(CombatFactKind.Kill, es[1], 10f); // ayni kok yok: yeni kok, ama dusman canli; yine tek kopma
            Check(K + "oldurmeBasinaTekKopma", kit.TestThreadSnaps == snaps0 + 2);
            KitKiSwing(pc, kit, new[] { es[2] }, 1f);
            Check(K + "aclikKosulBozulunca", !kit.TestMythicActive && kit.TestThreadCount == 0, "Mitik " + kit.TestMythicActive + ", iplik " + kit.TestThreadCount);
            yield return null;
            probe.Reset();
            KitKiSwing(pc, kit, new[] { es[2], es[3] }, Dmg);
            Check(K + "aclikKapanincaAkortSurer", probe.TotalHp > 0f && kit.TestThreadSegments == 0, "Hasat " + probe.TotalHp);

            // 7) Silah degisimi: iplik gorselleri ve durum temizlenir.
            for (int i = 0; i < need; i++) KitKiSwing(pc, kit, new[] { es[2], es[3] }, 1f);
            yield return null;
            KalanIplikKit old = kit;
            bool hadThreads = old.TestThreadCount > 0 && old.TestThreadSegments > 0;
            KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
            Check(K + "silahDegisimindeTemizlik", hadThreads && old.TestDisposed && old.TestThreadCount == 0 && old.TestThreadSegments == 0
                && !old.TestMythicActive, "once iplik " + hadThreads);
        }
        finally
        {
            probe.Dispose();
            KitDTempo(0);
            WeaponSO w = KitWeapon(WeaponIds.KalanIplik);
            if (w != null) WeaponProgressionService.SetOathId(w.weaponName, string.Empty, false);
        }
    }

    /// <summary>Kitin BaseHit'i ile ayni deger (silahin etkin vurus hasari).</summary>
    private static float KitBaseHit(PlayerCombat pc) => pc != null ? Mathf.Max(1f, pc.GetEffectiveDamage()) : 10f;
}
