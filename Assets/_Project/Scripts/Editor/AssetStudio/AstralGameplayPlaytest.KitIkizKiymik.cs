using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// K20 Ikiz Kiymik kitinin Play Mode denetimleri (-tbKitler). Deterministik: olgular CombatCore.Publish ile birincil
/// yayimlanir (kitin gercek olgu yolu), isabetler kitin gercek isabet kodundan (TestHit = HandleAttackHit govdesi) gecer,
/// sonuclar kitin test okumalarindan ve dusman canindan olculur. Bu dosyadaki KitB* yardimcilari Son Cinlama ve Birbirini
/// Arayan denetimleri de kullanir.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static readonly FieldInfo kitBField = typeof(WeaponKitController).GetField("kit", BindingFlags.NonPublic | BindingFlags.Instance);
    private static int kitBAttackId = 880000;

    /// <summary>Denetleyicinin kurdugu kit nesnesi (test: ozel alan yansimayla okunur).</summary>
    private static T KitBActive<T>(PlayerCombat pc) where T : WeaponKitBehaviour
    {
        WeaponKitController ctl = KitCtl(pc);
        return ctl != null && kitBField != null ? kitBField.GetValue(ctl) as T : null;
    }

    /// <summary>Silahi bastan kurar (once Yetim Celik, sonra hedef): yeni kit nesnesi, bekleme sifir.</summary>
    private static T KitBFresh<T>(PlayerCombat pc, string weaponId, WeaponRarity rarity, string oathId = "") where T : WeaponKitBehaviour
    {
        KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
        KitEquip(pc, weaponId, rarity, oathId);
        return KitBActive<T>(pc);
    }

    /// <summary>Oyuncunun gercek isabet verisi (yeni saldiri kimligi).</summary>
    private static PlayerAttackHitFeedbackData KitBHit(PlayerCombat pc, EnemyBase e, float damage, bool accent = false)
    {
        return new PlayerAttackHitFeedbackData
        {
            attacker = pc.gameObject, enemy = e, hitPoint = e != null ? e.transform.position : Vector3.zero, direction = Vector2.right,
            healthDamage = damage, attackMultiplier = 1f, attackId = ++kitBAttackId, isAccent = accent, damageMultiplier = 1f,
            targetClass = e != null ? e.CombatClass : EnemyCombatClass.Normal
        };
    }

    /// <summary>Birincil olgu (yeni kok, dusmana bagli). Koku dondurur.</summary>
    private static long KitBFact(CombatFactKind kind, EnemyBase e, long root = 0)
    {
        if (root == 0) root = CombatCore.Facts.NewRoot();
        CombatCore.Publish(kind, root, 0f, 0, e != null ? ThreatBridge.EntityId(e) : 0, e != null ? ThreatBridge.QualityOf(e) : ThreatQuality.None, e);
        return root;
    }

    private static void KitBTier(int tier)
    {
        TempoManager tm = TempoManager.Instance;
        if (tm == null) return;
        float v = tier <= 0 ? 0f : tier == 1 ? tm.tier1Start + 5f : tier == 2 ? tm.tier2Start + 5f : tm.tier3Start + 5f;
        tm.SetTempoImmediate(v, true);
    }

    private static Vector2 KitBAim(PlayerCombat pc)
    {
        Vector2 a = pc.CurrentAimDirection;
        return a.sqrMagnitude < 0.0001f ? Vector2.right : a.normalized;
    }

    private static bool KitBNear(float a, float b) => Mathf.Abs(a - b) <= 0.01f + Mathf.Abs(b) * 0.001f;

    /// <summary>Oyuncu canini bir an dusurur (cancelOnHurt olcumu), sonra geri verir.</summary>
    private static IEnumerator KitBHurtPlayer(PlayerCombat pc, float wait)
    {
        float hp = pc.currentHealth;
        pc.currentHealth = Mathf.Max(1f, hp - 1f);
        yield return GameSeconds(wait);
        pc.currentHealth = hp;
    }

    private static IEnumerator KitIkizKiymikChecks(PlayerCombat pc)
    {
        const string K = "kit:" + WeaponKitCatalog.IkizKiymik + ":";
        string W = WeaponIds.IkizKiymik;
        WeaponKitDef def = WeaponKitCatalog.Get(WeaponKitCatalog.IkizKiymik);
        float Pm(string key) => def.Require(key);
        Vector2 P() => pc.transform.position;
        const float dmg = 20f;
        yield return KitClear();

        // 1) Normal: katman kapali (gercek kacinma + yakin isabet ikizlenmez).
        var kit = KitBFresh<IkizKiymikKit>(pc, W, WeaponRarity.Normal);
        EnemyBase e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);
        KitBFact(CombatFactKind.Dodge, e);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "normaldeKatmanKapali", kit != null && kit.TwinCount == 0 && string.IsNullOrEmpty(KitCtl(pc).StatusLine),
            kit != null ? "ikiz " + kit.TwinCount + ", durum '" + KitCtl(pc).StatusLine + "'" : "kit yok");

        // 2) Akort: gercek kacinma -> yakin isabet ikizlenir; canda olculur.
        kit = KitBFresh<IkizKiymikKit>(pc, W, WeaponRarity.Nadir);
        KitBTier(0);
        float hp0 = e != null ? e.CurrentHealth : 0f;
        KitBFact(CombatFactKind.Dodge, e);
        bool charged = kit != null && kit.RulesState.Charges == 1;
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "akortKacinmaSonrasiYakinIsabet", charged && kit.TwinCount == 1 && KitBNear(kit.LastTwinDamage, dmg * Pm("akort_bonus"))
            && e != null && e.CurrentHealth < hp0, kit != null ? "hak " + charged + ", ikiz " + kit.TwinCount + ", hasar " + kit.LastTwinDamage.ToString("F2")
            + ", can " + hp0.ToString("F1") + " -> " + (e != null ? e.CurrentHealth.ToString("F1") : "-") : "kit yok");
        // Ayni saldiri (MultiHit) ikinci kez ikizlenmez; hak bir kez.
        PlayerAttackHitFeedbackData same = KitBHit(pc, e, dmg);
        KitBFact(CombatFactKind.Dodge, e);
        kit?.TestHit(same, CombatCore.Facts.NewRoot());
        kit?.TestHit(same, CombatCore.Facts.NewRoot());
        Check(K + "tekSaldiriTekIkiz", kit != null && kit.TwinCount == 2, kit != null ? kit.TwinCount : -1);

        // 3) Bos Dash ve iska yuk vermez; uzak isabet hakki tuketmez.
        kit = KitBFresh<IkizKiymikKit>(pc, W, WeaponRarity.Nadir);
        kit?.HandleDodgeStarted(Vector2.right);
        kit?.HandleDodgeEnded();
        kit?.HandleSwingFinished(new PlayerSwingResult { attackId = ++kitBAttackId, anyHit = false, time = Time.time });
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "bosDashIskaYukVermez", kit != null && kit.TwinCount == 0 && kit.RulesState.Charges == 0, kit != null ? kit.TwinCount : -1);
        EnemyBase far = KitTarget(P() + new Vector2(-(Pm("akort_near_range") + 1.2f), 0f));
        yield return Seconds(0.3);
        KitBFact(CombatFactKind.Dodge, far);
        kit?.TestHit(KitBHit(pc, far, dmg), CombatCore.Facts.NewRoot());
        Check(K + "uzakIsabetSayilmaz", kit != null && kit.TwinCount == 0 && kit.RulesState.Charges == 1,
            kit != null ? "ikiz " + kit.TwinCount + ", hak " + kit.RulesState.Charges + ", uzaklik " + (far != null ? Vector2.Distance(P(), far.transform.position).ToString("F2") : "-") : "kit yok");
        yield return KitClear();

        // 4) Ses: T2'de takip darbesi, T0'da yok; takip kendi kendini tetiklemez.
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);
        kit = KitBFresh<IkizKiymikKit>(pc, W, WeaponRarity.Destansi);
        KitBFact(CombatFactKind.Dodge, e);
        KitBTier(0);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        yield return GameSeconds(Pm("ses_follow_delay") + 0.25f);
        int follow0 = kit != null ? kit.FollowCount : -1;
        KitBFact(CombatFactKind.Dodge, e);
        KitBTier(2);
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        yield return GameSeconds(Pm("ses_follow_delay") + 0.25f);
        Check(K + "sesT0TakipYok", follow0 == 0, follow0);
        Check(K + "sesT2Takip", kit != null && kit.FollowCount == 1 && KitBNear(kit.LastFollowDamage, dmg * Pm("ses_follow")),
            kit != null ? kit.FollowCount + " / " + kit.LastFollowDamage.ToString("F2") : "kit yok");
        Check(K + "ikincilKendiniTetiklemez", kit != null && kit.TwinCount == 2 && kit.RulesState.Charges == 0, kit != null ? kit.TwinCount : -1);
        KitBTier(0);
        yield return KitClear();

        // 5) Aktif: Ikiz Gecis. Kosulsuz harcanmaz; hedefle bekleme baslar, oyuncu hedefin arkasina gecer, iki kesik.
        kit = KitBFresh<IkizKiymikKit>(pc, W, WeaponRarity.Efsanevi);
        WeaponKitController ctl = KitCtl(pc);
        bool none = ctl != null && !ctl.TryAbilityForTest();
        Check(K + "yetenekKosulsuzHarcanmaz", none && ctl.AbilityRemaining <= 0f, ctl != null ? ctl.AbilityRemaining : -1f);
        Vector2 aim = KitBAim(pc);
        Vector2 start = P();
        EnemyBase t1 = KitTarget(start + aim * 1.4f);
        EnemyBase t2 = KitTarget(start + aim * 2.1f); // gecis yolunda (hedef + arkaya cikis payi icinde)
        yield return Seconds(0.3);
        aim = KitBAim(pc);
        start = P();
        float h1 = t1 != null ? t1.CurrentHealth : 0f, h2 = t2 != null ? t2.CurrentHealth : 0f;
        PlayerController mover = pc.GetComponent<PlayerController>();
        bool used = ctl != null && ctl.TryAbilityForTest();
        // S13/S19: gecis gercek bir yer degistirmedir; dokunulmazlik yalniz bu surede, kesikler varista.
        bool invulnTravel = mover != null && mover.IsRelocating && mover.IsInvulnerable;
        yield return GameSeconds(Pm("ability_travel_time") + 0.06f);
        bool invulnAfter = mover != null && (mover.IsRelocating || mover.IsInvulnerable);
        Check(K + "yetenekDokunulmazlikYalnizGecis", used && invulnTravel && !invulnAfter, "gecis " + invulnTravel + ", varis sonrasi " + invulnAfter);
        Vector2 after = P();
        float passed = t1 != null ? Vector2.Dot(after - (Vector2)t1.transform.position, aim) : -1f;
        Check(K + "yetenekBeklemeBaslar", used && ctl.AbilityRemaining > 0f, ctl != null ? ctl.AbilityRemaining : -1f);
        Check(K + "yetenekKonumDegistirir", used && passed > 0.2f && Vector2.Distance(start, after) > 1f,
            "ileri " + passed.ToString("F2") + " m, yol " + Vector2.Distance(start, after).ToString("F2") + " m");
        Check(K + "yetenekCokluHedef", kit != null && kit.LastAbilityVictims >= 2 && t1 != null && t2 != null && t1.CurrentHealth < h1 && t2.CurrentHealth < h2,
            kit != null ? kit.LastAbilityVictims : -1);
        yield return GameSeconds(Pm("ability_second_delay") + 0.25f);
        Check(K + "yetenekIkinciKesik", kit != null && kit.AbilitySecondCuts == 1, kit != null ? kit.AbilitySecondCuts : -1);
        Check(K + "yetenekKiymikHakkiVermez", kit != null && kit.RulesState.Charges == 0);
        yield return KitClear();

        // 6) Yeminler.
        // Uzun Adim (Dash): yakinlik siniri disinda ama genis sinir icinde isabet yalniz yeminle ikizlenir.
        float mid = Pm("akort_near_range") * (1f + Pm("oath_dash_range_mult")) * 0.5f;
        e = KitTarget(P() + new Vector2(mid, 0f));
        yield return Seconds(0.3);
        int YeminTwins(string oath, EnemyBase target, bool accent, out float share)
        {
            var k = KitBFresh<IkizKiymikKit>(pc, W, WeaponRarity.Efsanevi, oath);
            KitBTier(0);
            KitBFact(CombatFactKind.Dodge, target);
            k?.TestHit(KitBHit(pc, target, dmg, accent), CombatCore.Facts.NewRoot());
            share = k != null ? k.LastTwinDamage / dmg : 0f;
            return k != null ? k.TwinCount : -1;
        }
        int withDash = YeminTwins(IkizKiymikKitDef.OathDash, e, false, out _);
        int withoutDash = YeminTwins(IkizKiymikKitDef.OathCadence, e, false, out _);
        Check(K + "yeminDashUzunAdim", withDash == 1 && withoutDash == 0, "yeminle " + withDash + ", yeminsiz " + withoutDash
            + ", uzaklik " + (e != null ? Vector2.Distance(P(), e.transform.position).ToString("F2") : "-"));
        yield return KitClear();
        // Cift Nota (Cadence): vurgu isabetinde pay artar ve Takip T0'da da iner.
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);
        YeminTwins(IkizKiymikKitDef.OathCadence, e, true, out float cadShare);
        var cadKit = KitBActive<IkizKiymikKit>(pc);
        yield return GameSeconds(Pm("ses_follow_delay") + 0.25f);
        int cadFollow = cadKit != null ? cadKit.FollowCount : -1;
        YeminTwins(IkizKiymikKitDef.OathDash, e, true, out float dashShare);
        Check(K + "yeminCadenceVurguPayi", KitBNear(cadShare, Pm("akort_bonus") + Pm("oath_cadence_accent_bonus")) && KitBNear(dashShare, Pm("akort_bonus"))
            && cadFollow == 1, "Cift Nota pay " + cadShare.ToString("F3") + ", takip " + cadFollow + "; Uzun Adim pay " + dashShare.ToString("F3"));
        yield return KitClear();
        // Taskin Kiymik (Overdrive): T3'te ikinci dusmana sicrar (coklu hedef).
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        EnemyBase e2 = KitTarget(P() + new Vector2(1.5f, 1.4f));
        yield return Seconds(0.3);
        int Splash(string oath)
        {
            var k = KitBFresh<IkizKiymikKit>(pc, W, WeaponRarity.Efsanevi, oath);
            KitBFact(CombatFactKind.Dodge, e);
            KitBTier(3);
            k?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
            return k != null ? k.SplashCount : -1;
        }
        float e2h = e2 != null ? e2.CurrentHealth : 0f;
        int odSplash = Splash(IkizKiymikKitDef.OathOverdrive);
        float e2after = e2 != null ? e2.CurrentHealth : 0f;
        int noSplash = Splash(IkizKiymikKitDef.OathDash);
        Check(K + "yeminOverdriveSicrama", odSplash == 1 && noSplash == 0 && e2after < e2h, "yeminle " + odSplash + ", yeminsiz " + noSplash
            + ", ikinci can " + e2h.ToString("F1") + " -> " + e2after.ToString("F1"));
        KitBTier(0);
        yield return KitClear();

        // 7) Aclik: iki kacinma-isabet cifti acar, kacinma iki hak verir, hasar kapatir. Efsanevi'de acilmaz.
        e = KitTarget(P() + new Vector2(1.5f, 0f));
        yield return Seconds(0.3);
        var legend = KitBFresh<IkizKiymikKit>(pc, W, WeaponRarity.Efsanevi, IkizKiymikKitDef.OathDash);
        for (int i = 0; i < 2; i++) { KitBFact(CombatFactKind.Dodge, e); legend?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot()); }
        bool legendMythic = legend != null && legend.RulesState.MythicActive;
        kit = KitBFresh<IkizKiymikKit>(pc, W, WeaponRarity.Mitik, IkizKiymikKitDef.OathDash);
        KitBTier(0);
        int pairs = Mathf.RoundToInt(Pm("mythic_pairs"));
        for (int i = 0; i < pairs; i++) { KitBFact(CombatFactKind.Dodge, e); kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot()); }
        bool open = kit != null && kit.RulesState.MythicActive;
        KitBFact(CombatFactKind.Dodge, e);
        int charges = kit != null ? kit.RulesState.Charges : -1;
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot());
        Check(K + "aclikAcilir", open && charges == Mathf.RoundToInt(Pm("mythic_charges")) && kit.TwinCount == pairs + 2 && !legendMythic,
            "acik " + open + ", hak " + charges + ", ikiz " + (kit != null ? kit.TwinCount : -1) + ", Efsanevi'de " + legendMythic);
        Check(K + "aclikDurumSatiri", KitCtl(pc).StatusLine.Contains("Kesintisiz"), KitCtl(pc).StatusLine);
        KitBFact(CombatFactKind.DamageTaken, e);
        Check(K + "aclikHasarlaKapanir", kit != null && !kit.RulesState.MythicActive && kit.RulesState.Pairs == 0);
        // Isabetsiz kalan Dash da kapatir.
        for (int i = 0; i < pairs; i++) { KitBFact(CombatFactKind.Dodge, e); kit?.TestHit(KitBHit(pc, e, dmg), CombatCore.Facts.NewRoot()); }
        bool reopened = kit != null && kit.RulesState.MythicActive;
        KitBFact(CombatFactKind.Dodge, e);
        KitBFact(CombatFactKind.Dodge, e);
        Check(K + "aclikIsabetsizDashlaKapanir", reopened && !kit.RulesState.MythicActive);

        // 8) Silah degisimi: eski kitin durumu temizlenir, yeni kit bos baslar.
        var old = kit;
        KitBFact(CombatFactKind.Dodge, e);
        KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Mitik);
        var back = KitBFresh<IkizKiymikKit>(pc, W, WeaponRarity.Mitik);
        Check(K + "silahDegisimindeTemizlik", old != null && back != null && old != back && old.RulesState.Charges == 0 && old.RulesState.Pairs == 0
            && back.RulesState.Charges == 0 && back.TwinCount == 0);
        KitBTier(0);
    }
}
