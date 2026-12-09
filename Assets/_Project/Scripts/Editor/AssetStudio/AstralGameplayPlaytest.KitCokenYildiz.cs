using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// K20 Coken Yildiz kitinin Play Mode denetimleri (-tbKitler). Ortak KitC* yardimcilari Dikilitas dosyasindadir.
// Kirik savunma gercek dusman yolundan uretilir (oyuncu kaynakli birincil darbe -> EnemyDefenseController), kit yalniz okur.
public static partial class AstralGameplayPlaytest
{
    /// <summary>Oyuncu kaynakli birincil darbeyle hedefin dengesini kirar (gercek savunma yolu; kirilma olgusu yayimlanir).</summary>
    private static bool KitCBreak(PlayerCombat pc, EnemyBase e)
    {
        if (e == null || e.IsDying) return false;
        Vector2 dir = (Vector2)(e.transform.position - pc.transform.position);
        e.TakeDamage(new EnemyDamagePayload
        {
            healthDamage = 0.01f, stabilityDamage = 100000f, hasExplicitStabilityDamage = true,
            damageSource = EnemyDamageSource.PlayerAttack, instigator = pc.gameObject, owner = DamageOwner.Player,
            hitDirection = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right
        });
        return CokenYildizKit.TestIsOpen(e);
    }

    private static IEnumerator KitCokenYildizChecks(PlayerCombat pc)
    {
        const string P = "kit:" + WeaponKitCatalog.CokenYildiz + ":";
        string W = WeaponIds.CokenYildiz;
        WeaponKitController ctl = KitCtl(pc);
        Vector2 Me() => pc.transform.position;
        CokenYildizKit K() => CokenYildizKit.TestActive;
        WeaponKitDef def = WeaponKitCatalog.Get(WeaponKitCatalog.CokenYildiz);
        KitCTempo(0);

        // 1) Normal: katman kapali (kirik hedefe bile Catlak yok).
        yield return KitCTargets(1.6f, 1);
        EnemyBase t = KitCLiving(Me()).FirstOrDefault();
        Check(P + "kurulur", KitEquip(pc, W, WeaponRarity.Normal) == WeaponKitCatalog.CokenYildiz && K() != null);
        bool broke = KitCBreak(pc, t);
        K().TestResetCounters();
        KitCHit(K(), pc, t, KitCNextAttack());
        Check(P + "normaldeKatmanKapali", broke && K().TestCatlakCount == 0 && !ctl.AbilityUnlocked && string.IsNullOrEmpty(ctl.StatusLine),
            "kirik " + broke + ", durum '" + ctl.StatusLine + "'");

        // 2) Akort (Nadir): kirik hedefe Catlak; saglam hedefe yok. Kit kirik durum uretmez.
        yield return KitCTargets(1.6f, 2, 1.2f);
        List<EnemyBase> two = KitCLiving(Me());
        EnemyBase open = two.ElementAtOrDefault(0), whole = two.ElementAtOrDefault(1);
        KitEquip(pc, W, WeaponRarity.Nadir);
        bool brokeOpen = KitCBreak(pc, open);
        K().TestResetCounters();
        int a1 = KitCNextAttack();
        KitCHit(K(), pc, open, a1);
        KitCHit(K(), pc, open, a1, hitIndex: 1);
        KitCHit(K(), pc, whole, a1);
        Check(P + "akortCatlakKirikHedefe", brokeOpen && K().TestCatlakCount == 1
            && Mathf.Abs(K().TestLastCatlak - 10f * def.Require("catlak_damage")) < 0.01f, "Catlak " + K().TestCatlakCount + ", ek " + K().TestLastCatlak);
        Check(P + "akortSaglamHedefeYok", whole != null && !CokenYildizKit.TestIsOpen(whole));
        // Ikincil (derinlik 1) kirilma olgusu Enkaz/Catlak kaydi yapmaz; Dodge olgusu yuk vermez.
        KitCChildFact(CombatFactKind.BalanceBroken, whole);
        KitCFact(CombatFactKind.Dodge, whole);
        K().TestResetCounters();
        KitCHit(K(), pc, whole, KitCNextAttack());
        Check(P + "bosDashVeIkincilOlguYukVermez", K().TestCatlakCount == 0 && K().TestDealtCount == 0);

        // 3) Ses (Destansi): T2'de agir vurus cevreye denge baskisi; hafif vurus ve T0 tetiklemez.
        yield return KitCTargets(1.6f, 3, 0.8f);
        List<EnemyBase> ring = KitCLiving(Me());
        EnemyBase center = ring.OrderBy(e => Mathf.Abs(Vector2.Dot((Vector2)(e.transform.position - pc.transform.position), new Vector2(-KitCAim(pc).y, KitCAim(pc).x)))).First();
        KitEquip(pc, W, WeaponRarity.Destansi);
        KitCTempo(2);
        K().TestResetCounters();
        KitCHit(K(), pc, center, KitCNextAttack(), 10f, heavy: false);
        int lightCount = K().TestSarsintiCount;
        int factsDuring;
        using (var probe = new KitCFactProbe())
        {
            KitCHit(K(), pc, center, KitCNextAttack(), 10f, heavy: true);
            factsDuring = probe.primary;
        }
        Check(P + "sesAgirVurusSarsinti", lightCount == 0 && K().TestSarsintiCount == 1 && K().TestDealtCount == 2,
            "hafif " + lightCount + ", sarsinti " + K().TestSarsintiCount + ", etkilenen " + K().TestDealtCount);
        Check(P + "cokluHedef", K().TestDealtCount == Mathf.Min(2, Mathf.RoundToInt(def.Require("ses_max_targets"))));
        Check(P + "ikincilHasarKendiniTetiklemez", factsDuring == 0, "birincil olgu " + factsDuring);
        Check(P + "sesDengeyiKirmaz", ring.All(e => e == center || !e.Defense.IsBroken));
        KitCTempo(0);
        K().TestResetCounters();
        KitCHit(K(), pc, center, KitCNextAttack(), 10f, heavy: true);
        Check(P + "sesDusukTempodaKapali", K().TestSarsintiCount == 0);

        // 4) Aktif (Efsanevi): hedefsiz harcanmaz; hedefle bekleme baslar ve darbe iner; kirik hedefe daha sert; hasar bozar.
        yield return KitClear();
        KitCReequip(pc, W, WeaponRarity.Efsanevi);
        Check(P + "efsanevideYetenekAcik", ctl.AbilityUnlocked && ctl.AbilityName == "Yıldız Düşüşü", ctl.AbilityName);
        Check(P + "yetenekHedefsizHarcanmaz", !ctl.TryAbilityForTest() && ctl.AbilityRemaining <= 0f);
        yield return KitCTargets(def.Require("ability_offset"), 2, 0.9f);
        List<EnemyBase> fall = KitCLiving(Me());
        bool fallBroken = KitCBreak(pc, fall.ElementAtOrDefault(0));
        K().TestResetCounters();
        bool fired = ctl.TryAbilityForTest();
        Check(P + "yetenekBeklemeBaslar", fired && ctl.AbilityRemaining > 0f && K().TestAbilityPending);
        float hpOpen = fall.ElementAtOrDefault(0) != null ? fall[0].CurrentHealth : 0f;
        yield return GameSeconds((float)(def.Require("ability_windup") + 0.35f));
        Check(P + "yetenekAlanDarbesi", !K().TestAbilityPending && K().TestDealtCount == 2, "vurulan " + K().TestDealtCount + ", kirik " + fallBroken);
        KitCReequip(pc, W, WeaponRarity.Efsanevi);
        K().TestResetCounters();
        bool fired2 = ctl.TryAbilityForTest();
        float hp = pc.currentHealth;
        pc.currentHealth = Mathf.Max(1f, hp - 1f);
        yield return GameSeconds((float)(def.Require("ability_windup") + 0.35f));
        pc.currentHealth = hp;
        Check(P + "yetenekHasarlaBozulur", fired2 && !K().TestAbilityPending && K().TestDealtCount == 0);

        // 5) Yeminler.
        yield return KitCTargets(1.6f, 1);
        t = KitCLiving(Me()).FirstOrDefault();
        KitCBreak(pc, t);
        float Catlak(string oath, int tier)
        {
            KitEquip(pc, W, WeaponRarity.Efsanevi, oath);
            KitCTempo(tier);
            K().TestResetCounters();
            KitCHit(K(), pc, t, KitCNextAttack(), 10f);
            return K().TestLastCatlak;
        }
        float baseC = Catlak("", 3), cokus = Catlak(CokenYildizKitDef.OathOverdrive, 3), cokusLow = Catlak(CokenYildizKitDef.OathOverdrive, 1);
        Check(P + "yeminCokus", baseC > 0f && Mathf.Abs(cokus / baseC - def.Require("oath_cokus_mult")) < 0.02f && Mathf.Abs(cokusLow - baseC) < 0.01f,
            "yeminsiz " + baseC + ", Cokus T3 " + cokus + ", Cokus T1 " + cokusLow);
        // Kalkan Kiran: Parry baskisinin kirdigi (pressureBreak) acik hedefte Catlak carpani.
        KitEquip(pc, W, WeaponRarity.Efsanevi, CokenYildizKitDef.OathParry);
        KitCTempo(0);
        float kalkanPlain = Catlak(CokenYildizKitDef.OathParry, 0);
        KitCFact(CombatFactKind.GuardBroken, t, defenseOutcome: true, pressureBreak: true);
        float kalkanPressure = Catlak(CokenYildizKitDef.OathParry, 0);
        float noOathPressure = Catlak("", 0);
        Check(P + "yeminKalkanKiran", kalkanPlain > 0f && Mathf.Abs(kalkanPressure / kalkanPlain - def.Require("oath_kalkan_mult")) < 0.02f
            && Mathf.Abs(noOathPressure - kalkanPlain) < 0.01f, "duz " + kalkanPlain + ", baski " + kalkanPressure + ", yeminsiz " + noOathPressure);
        // Dovum: Olcu vurgusu (agir olmayan) Sarsinti dogurur.
        yield return KitCTargets(1.6f, 2, 0.8f);
        List<EnemyBase> pair = KitCLiving(Me());
        int Accent(string oath)
        {
            KitEquip(pc, W, WeaponRarity.Efsanevi, oath);
            KitCTempo(2);
            K().TestResetCounters();
            KitCHit(K(), pc, pair[0], KitCNextAttack(), 10f, heavy: false, accent: true);
            return K().TestSarsintiCount;
        }
        int accPlain = pair.Count >= 2 ? Accent("") : -1, accDovum = pair.Count >= 2 ? Accent(CokenYildizKitDef.OathCadence) : -1;
        Check(P + "yeminDovum", accPlain == 0 && accDovum == 1, "yeminsiz " + accPlain + ", Dovum " + accDovum);
        KitCTempo(0);

        // 6) Aclik (Mitik): ilk kirilma acar (dalga yok), ikinci kirilma dalga; Efsanevi'de yok; pencere dolunca kapanir.
        yield return KitCTargets(1.6f, 3, 0.8f);
        List<EnemyBase> wreck = KitCLiving(Me());
        KitEquip(pc, W, WeaponRarity.Efsanevi);
        KitCBreak(pc, wreck.ElementAtOrDefault(0));
        bool legendHunger = K().TestHungerActive;
        KitEquip(pc, W, WeaponRarity.Mitik);
        K().TestResetCounters();
        KitCBreak(pc, wreck.ElementAtOrDefault(1));
        bool opened = K().TestHungerActive;
        yield return GameSeconds((float)(def.Require("enkaz_delay") + 0.3f));
        int wavesAfterFirst = K().TestEnkazWaves;
        KitCBreak(pc, wreck.ElementAtOrDefault(2));
        yield return GameSeconds((float)(def.Require("enkaz_delay") + 0.3f));
        Check(P + "aclikAcilir", !legendHunger && opened && wavesAfterFirst == 0 && K().TestEnkazWaves == 1 && K().TestDealtCount >= 1,
            "Efsanevi " + legendHunger + ", acildi " + opened + ", dalga " + K().TestEnkazWaves + ", vurulan " + K().TestDealtCount);
        K().Tick(Time.time + def.Require("enkaz_window") + 1f);
        Check(P + "aclikKosulBozulincaKapanir", !K().TestHungerActive && K().StatusLine.IndexOf("Enkaz", StringComparison.Ordinal) < 0, K().StatusLine);
        // Yalniz Mitik guc kapanir: Akort (Catlak) surer.
        K().TestResetCounters();
        KitCHit(K(), pc, wreck.ElementAtOrDefault(2), KitCNextAttack(), 10f);
        Check(P + "aclikKapanincaYalnizMitikKapanir", K().TestCatlakCount == 1 || !CokenYildizKit.TestIsOpen(wreck.ElementAtOrDefault(2)),
            "Catlak " + K().TestCatlakCount + ", hedef acik " + CokenYildizKit.TestIsOpen(wreck.ElementAtOrDefault(2)));

        // 7) Silah degisimi.
        CokenYildizKit old = K();
        KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
        Check(P + "silahDegisimindeTemizlik", CokenYildizKit.TestActive == null && old != null && !old.TestHungerActive
            && ctl.ActiveKitId == WeaponKitCatalog.SwordRhythm, ctl.ActiveKitId);
        KitCTempo(0);
    }
}
