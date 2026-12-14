using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// K20 Dikilitas kitinin Play Mode denetimleri (-tbKitler). Kit olaylari kitin kendi (public) kancalarina sentetik ama
// gercek bicimli verilerle verilir; olgular CombatCore uzerinden birincil olarak yayimlanir (denetleyici iletir).
// Zaman: hazirlikli yetenek gercek sureyle beklenir; pencere/zincir sureleri kitin Tick'ine ileri zamanla sorulur
// (rastgele ya da yaris yok).
public static partial class AstralGameplayPlaytest
{
    // ── K20 kit paketi C ortak yardimcilari (Dikilitas, Coken Yildiz, Babanin Boynuzu) ──
    private static int kitCAttack = 900000;

    private static int KitCNextAttack() => ++kitCAttack;

    /// <summary>Denetim hedefi: EnemyMelee davranisli, yuksek canli egitim kuklasi (ek hasarlar denetim ortasinda oldurmesin).</summary>
    private const string KitCDummy = "Enemy_Dummy";

    private static void KitCStart(WeaponKitBehaviour kit, int attackId)
    {
        kit?.HandleAttackStarted(new PlayerAttackFeedbackData { attackId = attackId, comboStep = 0, comboLength = 3 });
    }

    private static void KitCHit(WeaponKitBehaviour kit, PlayerCombat pc, EnemyBase e, int attackId, float damage = 10f,
        bool heavy = false, bool accent = false, int hitIndex = 0)
    {
        if (kit == null || e == null) return;
        Vector2 dir = (Vector2)(e.transform.position - pc.transform.position);
        kit.HandleAttackHit(new PlayerAttackHitFeedbackData
        {
            attacker = pc.gameObject, enemy = e, hitPoint = e.transform.position,
            direction = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right,
            healthDamage = damage, attackMultiplier = heavy ? 1.6f : 1f, isHeavyHit = heavy, isAccent = accent,
            attackId = attackId, hitIndex = hitIndex, damageMultiplier = 1f
        });
    }

    private static void KitCSwing(WeaponKitBehaviour kit, int attackId, bool anyHit)
    {
        kit?.HandleSwingFinished(new PlayerSwingResult { attackId = attackId, time = Time.time, anyHit = anyHit, hitCount = anyHit ? 1 : 0 });
    }

    /// <summary>Birincil olgu (denetleyici yalniz derinligi 0 olani kite iletir).</summary>
    private static void KitCFact(CombatFactKind kind, EnemyBase e, bool defenseOutcome = false, bool pressureBreak = false)
    {
        CombatFact f = CombatCore.Facts.Primary(kind, CombatCore.Facts.NewRoot(), CombatCore.Now);
        f.magnitude = 1f;
        f.enemyId = e != null ? ThreatBridge.EntityId(e) : 0;
        f.quality = e != null ? ThreatBridge.QualityOf(e) : ThreatQuality.None;
        f.subject = e;
        f.defenseOutcome = defenseOutcome;
        f.pressureBreak = pressureBreak;
        CombatCore.Facts.Publish(f);
    }

    /// <summary>Ikincil (derinlik 1) olgu: kit kosulu sayilmamali.</summary>
    private static void KitCChildFact(CombatFactKind kind, EnemyBase e)
    {
        CombatFact parent = CombatCore.Facts.Primary(CombatFactKind.HitLanded, CombatCore.Facts.NewRoot(), CombatCore.Now);
        parent.subject = e;
        parent.enemyId = e != null ? ThreatBridge.EntityId(e) : 0;
        CombatCore.Facts.Publish(CombatFactBus.Child(parent, kind));
    }

    /// <summary>Silahi baska kite gecirip geri kusanir: kit yeniden kurulur, yetenek beklemesi sifirlanir.</summary>
    private static string KitCReequip(PlayerCombat pc, string weaponId, WeaponRarity rarity, string oathId = "")
    {
        KitEquip(pc, weaponId == WeaponIds.YetimCelik ? WeaponIds.Igne : WeaponIds.YetimCelik, WeaponRarity.Normal);
        return KitEquip(pc, weaponId, rarity, oathId);
    }

    private static void KitCTempo(int tier)
    {
        TempoManager tm = TempoManager.Instance;
        if (tm == null) return;
        float v = tier >= 3 ? tm.tier3Start + 5f : tier == 2 ? tm.tier2Start + 5f : tier == 1 ? tm.tier1Start + 5f : 0f;
        tm.SetTempoImmediate(v, true);
    }

    /// <summary>Oyuncunun nisan yonu (birim; yoksa saga). Kit yetenekleri nisana gore hedef arar.</summary>
    private static Vector2 KitCAim(PlayerCombat pc)
    {
        Vector2 a = pc != null ? pc.CurrentAimDirection : Vector2.right;
        return a.sqrMagnitude < 0.0001f ? Vector2.right : a.normalized;
    }

    /// <summary>Temizler ve nisan yonunde "distance" uzakta, nisana dik siralanmis "count" sersem hedef kurar.</summary>
    private static IEnumerator KitCTargets(float distance, int count, float spacing = 0.7f)
    {
        yield return KitClear();
        PlayerCombat pc = Player();
        Vector2 p = pc != null ? (Vector2)pc.transform.position : Vector2.zero;
        Vector2 aim = KitCAim(pc);
        Vector2 side = new Vector2(-aim.y, aim.x);
        for (int i = 0; i < count; i++) KitTarget(p + aim * distance + side * ((i - (count - 1) * 0.5f) * spacing), KitCDummy);
        yield return Seconds(0.3);
    }

    /// <summary>Kit denetimi sirasinda yayimlanan birincil olgulari sayar (ikincil hasar yeni birincil olgu uretmemeli).</summary>
    private sealed class KitCFactProbe : IDisposable
    {
        public int primary;
        private readonly Action<CombatFact> h;
        public KitCFactProbe()
        {
            h = f => { if (f.depth == 0 && f.kind != CombatFactKind.IndirectKill) primary++; };
            CombatCore.AddFactListener(h);
        }
        public void Dispose() { CombatCore.RemoveFactListener(h); }
    }

    private static List<EnemyBase> KitCLiving(Vector2 from) =>
        Living().OrderBy(e => ((Vector2)e.transform.position - from).sqrMagnitude).ToList();

    // ─────────────────────────────────────────── Dikilitas ───────────────────────────────────────────
    private static IEnumerator KitDikilitasChecks(PlayerCombat pc)
    {
        const string P = "kit:" + WeaponKitCatalog.Dikilitas + ":";
        string W = WeaponIds.Dikilitas;
        WeaponKitController ctl = KitCtl(pc);
        Vector2 Me() => pc.transform.position;
        DikilitasKit K() => DikilitasKit.TestActive;
        KitCTempo(0);

        // 1) Normal: katmanlar kapali (Clash hukum kurmaz, yetenek kapali).
        yield return KitCTargets(1.6f, 1);
        EnemyBase t = KitCLiving(Me()).FirstOrDefault();
        Check(P + "kurulur", KitEquip(pc, W, WeaponRarity.Normal) == WeaponKitCatalog.Dikilitas && K() != null);
        KitCFact(CombatFactKind.ClashWon, t);
        Check(P + "normaldeKatmanKapali", K() != null && !K().TestVerdictArmed && ctl != null && !ctl.AbilityUnlocked
            && string.IsNullOrEmpty(ctl.StatusLine), ctl != null ? "durum '" + ctl.StatusLine + "'" : "denetleyici yok");

        // 2) Akort (Nadir): Clash -> hukum; Clash'in kendi saldirisi tasimaz; sonraki saldiri tasir ve isabette ek hasar.
        KitEquip(pc, W, WeaponRarity.Nadir);
        int clashAttack = KitCNextAttack();
        KitCStart(K(), clashAttack);
        KitCFact(CombatFactKind.ClashWon, t);
        Check(P + "akortClashHukumKurar", K().TestVerdictArmed && K().TestVerdictBoundAttack < 0);
        K().TestResetCounters();
        KitCHit(K(), pc, t, clashAttack);
        Check(P + "akortClashSaldirisiTasimaz", K().TestDealtCount == 0);
        int a1 = KitCNextAttack();
        KitCStart(K(), a1);
        float hp0 = t != null ? t.CurrentHealth : 0f;
        KitCHit(K(), pc, t, a1);
        KitCHit(K(), pc, t, a1, hitIndex: 1);
        Check(P + "akortHukumIsabeti", K().TestDealtCount == 1 && K().TestLastDealt > 0f && t != null && t.CurrentHealth < hp0,
            "ek " + K().TestLastDealt.ToString("F1") + ", vurus " + K().TestDealtCount);
        KitCSwing(K(), a1, true);
        Check(P + "akortHukumHarcanir", !K().TestVerdictArmed);
        Check(P + "akortSesKapali", K().TestLastStability <= 0f);

        // Iska: hukumlu saldiri iskalarsa hukum yanar, hasar yok.
        KitCFact(CombatFactKind.ClashWon, t);
        int miss = KitCNextAttack();
        KitCStart(K(), miss);
        K().TestResetCounters();
        KitCSwing(K(), miss, false);
        int after = KitCNextAttack();
        KitCStart(K(), after);
        KitCHit(K(), pc, t, after);
        Check(P + "iskaYukVermez", !K().TestVerdictArmed && K().TestDealtCount == 0);
        // Bos Dash ve sahte savunma: Dodge olgusu / ikincil (derinlik 1) Clash olgusu hukum kurmaz.
        KitCFact(CombatFactKind.Dodge, t);
        KitCChildFact(CombatFactKind.ClashWon, t);
        Check(P + "bosDashVeIkincilOlguYukVermez", !K().TestVerdictArmed);
        // Pencere: baglanmayan hukum suresi dolunca duser.
        KitCFact(CombatFactKind.ClashWon, t);
        K().Tick(Time.time + 10f);
        Check(P + "hukumPenceresiDolar", !K().TestVerdictArmed);

        // 3) Ses (Destansi): T2'de dengeye baski ve agir vurus carpani; T0'da yok.
        KitEquip(pc, W, WeaponRarity.Destansi);
        KitCTempo(2);
        KitCFact(CombatFactKind.ClashWon, t);
        int s1 = KitCNextAttack(); KitCStart(K(), s1);
        K().TestResetCounters();
        KitCHit(K(), pc, t, s1, 10f, heavy: false);
        float light = K().TestLastDealt, stab = K().TestLastStability;
        KitCSwing(K(), s1, true);
        KitCFact(CombatFactKind.ClashWon, t);
        int s2 = KitCNextAttack(); KitCStart(K(), s2);
        KitCHit(K(), pc, t, s2, 10f, heavy: true);
        float heavyDealt = K().TestLastDealt;
        KitCSwing(K(), s2, true);
        WeaponKitDef def = WeaponKitCatalog.Get(WeaponKitCatalog.Dikilitas);
        Check(P + "sesDengeBaskisi", stab > 0f && Mathf.Abs(stab - 10f * def.Require("ses_stability")) < 0.01f, "denge " + stab);
        Check(P + "sesAgirVurus", light > 0f && Mathf.Abs(heavyDealt / light - def.Require("ses_heavy_mult")) < 0.02f,
            "hafif " + light.ToString("F2") + ", agir " + heavyDealt.ToString("F2"));
        KitCTempo(0);
        KitCFact(CombatFactKind.ClashWon, t);
        int s3 = KitCNextAttack(); KitCStart(K(), s3);
        K().TestResetCounters();
        KitCHit(K(), pc, t, s3, 10f, heavy: true);
        Check(P + "sesDusukTempodaKapali", K().TestLastStability <= 0f && K().TestDealtCount == 1);
        KitCSwing(K(), s3, true);

        // 4) Coklu hedef: hukumlu saldiri en cok hukum_max_targets rakibe ek hasar verir; ikincil hasar kendini tetiklemez.
        yield return KitCTargets(1.6f, 5, 0.5f);
        KitEquip(pc, W, WeaponRarity.Nadir);
        List<EnemyBase> many = KitCLiving(Me());
        KitCFact(CombatFactKind.ClashWon, many.FirstOrDefault());
        int m = KitCNextAttack(); KitCStart(K(), m);
        K().TestResetCounters();
        int factsDuring;
        using (var probe = new KitCFactProbe())
        {
            foreach (EnemyBase e in many) KitCHit(K(), pc, e, m);
            factsDuring = probe.primary;
        }
        Check(P + "cokluHedefSinirli", K().TestDealtCount == Mathf.RoundToInt(def.Require("hukum_max_targets")),
            "vurulan " + many.Count + ", ek hasar " + K().TestDealtCount);
        Check(P + "ikincilHasarKendiniTetiklemez", factsDuring == 0, "ikincil hasar sirasinda birincil olgu " + factsDuring);
        KitCSwing(K(), m, true);

        // 5) Aktif (Efsanevi): kosulsuzken harcanmaz; hedefle bekleme baslar, hazirlik sonrasi genis yay; hasar hazirligi bozar.
        yield return KitClear();
        KitCReequip(pc, W, WeaponRarity.Efsanevi);
        Check(P + "efsanevideYetenekAcik", ctl.AbilityUnlocked && ctl.AbilityName == "Gök Yarığı", ctl.AbilityName);
        Check(P + "yetenekHedefsizHarcanmaz", !ctl.TryAbilityForTest() && ctl.AbilityRemaining <= 0f);
        yield return KitCTargets(1.8f, 3, 0.6f);
        K().TestResetCounters();
        bool fired = ctl.TryAbilityForTest();
        Check(P + "yetenekBeklemeBaslar", fired && ctl.AbilityRemaining > 0f && K().TestAbilityPending, "kalan " + ctl.AbilityRemaining.ToString("F1"));
        yield return GameSeconds((float)(def.Require("gok_windup") + 0.35f));
        Check(P + "yetenekGenisYay", !K().TestAbilityPending && K().TestDealtCount >= 1, "vurulan " + K().TestDealtCount);
        KitCReequip(pc, W, WeaponRarity.Efsanevi);
        K().TestResetCounters();
        bool fired2 = ctl.TryAbilityForTest();
        float hp = pc.currentHealth;
        pc.currentHealth = Mathf.Max(1f, hp - 1f);
        yield return GameSeconds((float)(def.Require("gok_windup") + 0.35f));
        pc.currentHealth = hp;
        Check(P + "yetenekHasarlaBozulur", fired2 && !K().TestAbilityPending && K().TestDealtCount == 0);
        // Bekleyen hukmu yutar.
        KitCReequip(pc, W, WeaponRarity.Efsanevi);
        KitCFact(CombatFactKind.ClashWon, KitCLiving(Me()).FirstOrDefault());
        K().TestResetCounters();
        ctl.TryAbilityForTest();
        yield return GameSeconds((float)(def.Require("gok_windup") + 0.35f));
        Check(P + "yetenekHukmuYutar", !K().TestVerdictArmed && K().TestDealtCount >= 1);

        // 6) Yeminler: her biri olculebilir fark.
        yield return KitCTargets(1.6f, 1);
        t = KitCLiving(Me()).FirstOrDefault();
        KitEquip(pc, W, WeaponRarity.Efsanevi);
        KitCFact(CombatFactKind.PerfectParry, t);
        bool parryNoOath = K().TestVerdictArmed;
        KitEquip(pc, W, WeaponRarity.Efsanevi, DikilitasKitDef.OathParry);
        int chainBefore = K().TestChain;
        KitCFact(CombatFactKind.PerfectParry, t);
        Check(P + "yeminGogusGeren", !parryNoOath && K().TestVerdictArmed && K().TestChain == chainBefore,
            "yeminsiz " + parryNoOath + ", zincir " + chainBefore + "->" + K().TestChain);
        K().Tick(Time.time + 10f);

        KitEquip(pc, W, WeaponRarity.Efsanevi);
        KitCFact(CombatFactKind.PatternCompleted, t);
        bool patternNoOath = K().TestVerdictArmed;
        KitEquip(pc, W, WeaponRarity.Efsanevi, DikilitasKitDef.OathCadence);
        KitCFact(CombatFactKind.PatternCompleted, t);
        Check(P + "yeminFerman", !patternNoOath && K().TestVerdictArmed
            && Mathf.Abs(K().TestVerdictPower - def.Require("oath_ferman_power")) < 0.01f, "guc " + K().TestVerdictPower);
        K().Tick(Time.time + 10f);

        // Hukumdar: T3'te hedefin ardindaki cizgideki rakiplere tasir.
        yield return KitClear();
        Vector2 me = Me(), aim = KitCAim(pc);
        KitTarget(me + aim * 1.5f, KitCDummy);
        KitTarget(me + aim * 2.6f, KitCDummy);
        KitTarget(me + aim * 3.5f, KitCDummy);
        yield return Seconds(0.3);
        List<EnemyBase> line = KitCLiving(me);
        int Hukumdar(string oath)
        {
            KitEquip(pc, W, WeaponRarity.Efsanevi, oath);
            KitCTempo(3);
            KitCFact(CombatFactKind.ClashWon, line[0]);
            int a = KitCNextAttack(); KitCStart(K(), a);
            K().TestResetCounters();
            KitCHit(K(), pc, line[0], a);
            KitCSwing(K(), a, true);
            return K().TestDealtCount;
        }
        int plain = line.Count >= 3 ? Hukumdar("") : -1;
        int ruler = line.Count >= 3 ? Hukumdar(DikilitasKitDef.OathOverdrive) : -1;
        Check(P + "yeminHukumdar", plain == 1 && ruler == 3, "yeminsiz " + plain + ", Hukumdar " + ruler);
        KitCTempo(0);

        // 7) Aclik (Mitik): iki Clash zinciri acar; Efsanevi'de acmaz; kaybedilen Clash ve sure asimi kapatir; S11: acikken
        // toparlanma kisalir, iska artik affedilmez.
        yield return KitCTargets(1.6f, 1);
        t = KitCLiving(Me()).FirstOrDefault();
        KitEquip(pc, W, WeaponRarity.Efsanevi);
        KitCFact(CombatFactKind.ClashWon, t); KitCFact(CombatFactKind.ClashWon, t);
        bool legendMythic = K().TestMythicActive;
        KitEquip(pc, W, WeaponRarity.Mitik);
        KitCFact(CombatFactKind.ClashLost, t); // Efsanevi'deki zincir sayilmasin: sifirdan
        KitCFact(CombatFactKind.ClashWon, t);
        bool one = K().TestMythicActive;
        KitCFact(CombatFactKind.ClashWon, t);
        Check(P + "aclikAcilir", !legendMythic && !one && K().TestMythicActive && K().TestChain >= 2, "zincir " + K().TestChain);
        float recOpen = K().AttackRecoveryMultiplier(Time.time, false);
        int sp = KitCNextAttack(); KitCStart(K(), sp);
        KitCSwing(K(), sp, false);
        Check(P + "aclikIskayiAffetmez", !K().TestVerdictArmed, "hukum " + K().TestVerdictArmed);
        Check(P + "aclikToparlanmaAvantaji", Mathf.Abs(recOpen - def.Require("mythic_recovery_mult")) < 0.001f && recOpen < 1f, recOpen.ToString("F3"));
        KitCFact(CombatFactKind.ClashLost, t);
        Check(P + "aclikClashKaybindaKapanir", !K().TestMythicActive && K().TestChain == 0
            && Mathf.Abs(K().AttackRecoveryMultiplier(Time.time, false) - 1f) < 0.001f);
        KitCFact(CombatFactKind.ClashWon, t); KitCFact(CombatFactKind.ClashWon, t);
        bool reopened = K().TestMythicActive;
        K().Tick(Time.time + def.Require("mythic_chain_window") + 1f);
        Check(P + "aclikSureAsimindaKapanir", reopened && !K().TestMythicActive);
        KitCFact(CombatFactKind.ClashWon, t); KitCFact(CombatFactKind.ClashWon, t);
        KitCFact(CombatFactKind.DamageTaken, t);
        Check(P + "aclikHasarlaKapanir", !K().TestMythicActive);

        // 8) Silah degisimi: kit atilir, durum temizlenir.
        KitCFact(CombatFactKind.ClashWon, t);
        DikilitasKit old = K();
        KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
        Check(P + "silahDegisimindeTemizlik", DikilitasKit.TestActive == null && old != null && !old.TestVerdictArmed
            && old.TestChain == 0 && ctl.ActiveKitId == WeaponKitCatalog.SwordRhythm, ctl.ActiveKitId);
        KitCTempo(0);
    }
}
