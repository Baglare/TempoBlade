using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// K20 Fay Hatti kitinin Play Mode denetimleri (-tbKitler). Isabetler kitin isabet kancasina bire bir gercek isabet
// verisiyle verilir (zamanlama yarisi ve rastgele savurus yok); savunma olgulari gercek olgu yolundan (CombatCore.Publish
// -> WeaponKitController) gelir. Kit durumu FayHattiKit'in salt okunur test ozelliklerinden okunur.
public static partial class AstralGameplayPlaytest
{
    private const string FhId = WeaponKitCatalog.FayHatti;

    /// <summary>Denetleyicinin kurdugu kit nesnesi (ozel alan; editor denetimi icin yansima).</summary>
    private static WeaponKitBehaviour FhKitOf(PlayerCombat pc)
    {
        WeaponKitController ctl = KitCtl(pc);
        FieldInfo f = typeof(WeaponKitController).GetField("kit", BindingFlags.Instance | BindingFlags.NonPublic);
        return ctl != null && f != null ? f.GetValue(ctl) as WeaponKitBehaviour : null;
    }

    private static PlayerAttackHitFeedbackData FhHit(PlayerCombat pc, EnemyBase e, int attackId, float damage, bool heavy = false, bool accent = false)
    {
        return new PlayerAttackHitFeedbackData
        {
            attacker = pc.gameObject, enemy = e, hitPoint = e != null ? e.transform.position : Vector3.zero, direction = Vector2.right,
            healthDamage = damage, attackMultiplier = heavy ? 2f : 1f, totalCounterMultiplier = 1f, isHeavyHit = heavy, attackId = attackId,
            isAccent = accent, damageMultiplier = 1f, targetClass = e != null ? e.CombatClass : EnemyCombatClass.Normal
        };
    }

    /// <summary>Kit tanimindaki baslangic degeri (denetim beklentisi tanimdan okunur; sayi tekrar yazilmaz).</summary>
    private static float FhP(string key) => WeaponKitCatalog.Get(FhId).Require(key);

    private static Vector2 FhAim(PlayerCombat pc)
    {
        Vector2 a = pc.CurrentAimDirection;
        return a.sqrMagnitude < 0.0001f ? Vector2.right : a.normalized;
    }

    /// <summary>Kiti bastan kurar (baska silah -> Fay Hatti): yetenek beklemesi ve kit durumu sifirlanir.</summary>
    private static FayHattiKit FhFresh(PlayerCombat pc, WeaponRarity rarity, string oath = "")
    {
        KitEquip(pc, WeaponIds.KirikAkor, WeaponRarity.Normal);
        KitEquip(pc, WeaponIds.FayHatti, rarity, oath);
        return FhKitOf(pc) as FayHattiKit;
    }

    private static IEnumerator FhSpawn(List<EnemyBase> into, PlayerCombat pc, params Vector2[] offsets)
    {
        into.Clear();
        Vector2 p = pc.transform.position;
        foreach (Vector2 o in offsets) into.Add(KitTarget(p + o));
        yield return Seconds(0.3);
        foreach (EnemyBase e in into) if (e != null) e.Stun(30f);
    }

    private static IEnumerator KitFayHattiChecks(PlayerCombat pc)
    {
        TempoManager tm = TempoManager.Instance;
        var es = new List<EnemyBase>();
        Vector2 aim = FhAim(pc);
        int atk = 910000;
        const float dmg = 10f;

        // 1) Normal: katman kapali.
        yield return KitClear();
        yield return FhSpawn(es, pc, aim * 1.5f);
        EnemyBase a = es[0];
        FayHattiKit k = FhFresh(pc, WeaponRarity.Normal);
        Check("kit:" + FhId + ":kurulum", k != null && KitCtl(pc).ActiveKitId == FhId, k != null ? k.GetType().Name : "kit yok");
        if (k == null || a == null) yield break;
        float hp0 = a.CurrentHealth;
        for (int i = 0; i < 3; i++) k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + FhId + ":normaldeKatmanKapali", k.Pressure == 0 && k.AkortCount == 0 && Mathf.Approximately(a.CurrentHealth, hp0),
            "baski " + k.Pressure + ", can " + hp0 + " -> " + a.CurrentHealth);

        // 2) Akort: ardisik isabet baski biriktirir; ayni saldirinin ikinci vurusu sayilmaz; ek hasar oyuncuya ait ikincil.
        k = FhFresh(pc, WeaponRarity.Nadir);
        int owned0 = 0, primary0 = 0;
        Action<EnemyBase, EnemyDamageResult> probe = (e, r) =>
        {
            if (e != a || r.ignored) return;
            if (r.isSecondary && r.payload.instigator == pc.gameObject) owned0++;
            else if (!r.isSecondary) primary0++;
        };
        EnemyBase.OnAnyDamageResolved += probe;
        try
        {
            k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
            k.HandleAttackHit(FhHit(pc, a, atk, dmg));
            Check("kit:" + FhId + ":ayniSaldiriBirKezSayilir", k.Pressure == 1, k.Pressure);
            k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
            float before = a.CurrentHealth;
            k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
            float drop = before - a.CurrentHealth;
            float want = dmg * 2 * FhP("akort_per_pressure");
            Check("kit:" + FhId + ":akortBaski", k.Pressure == 3 && k.AkortCount == 2 && Mathf.Abs(k.LastAkortBonus - want) < 0.01f && drop > 0f,
                "baski " + k.Pressure + ", bonus " + k.LastAkortBonus.ToString("F2") + " (beklenen " + want.ToString("F2") + "), can dususu " + drop.ToString("F2"));
            Check("kit:" + FhId + ":ekHasarIkincilVeOyuncunun", owned0 >= 2 && primary0 == 0, "ikincil " + owned0 + ", birincil " + primary0);
        }
        finally { EnemyBase.OnAnyDamageResolved -= probe; }
        for (int i = 0; i < 8; i++) k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + FhId + ":baskiUstSiniri", k.Pressure == k.MaxPressureNow && k.MaxPressureNow == FayHattiKitDef.MaxPressure, k.Pressure);

        // Iska ve bos Dash: iska fayi kapatir; Dash kancasi yuk vermez.
        int p0 = k.Pressure;
        k.HandleDodgeStarted(Vector2.right);
        k.HandleDodgeEnded();
        Check("kit:" + FhId + ":bosDashYukVermez", k.Pressure == p0, k.Pressure);
        k.HandleSwingFinished(new PlayerSwingResult { attackId = ++atk, time = Time.time, anyHit = false });
        Check("kit:" + FhId + ":iskaKeser", k.Pressure == 0 && k.FaultTarget == null, k.Pressure);

        // Baska rakibe donmek: baski yeni rakipte bastan.
        yield return KitClear();
        yield return FhSpawn(es, pc, aim * 1.5f, aim * 2.2f + new Vector2(-aim.y, aim.x) * 0.8f);
        a = es[0];
        EnemyBase b = es[1];
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        k.HandleAttackHit(FhHit(pc, b, ++atk, dmg));
        k.HandleSwingFinished(new PlayerSwingResult { attackId = atk, time = Time.time, anyHit = true, hitCount = 1 });
        Check("kit:" + FhId + ":baskaRakipFayiTasir", k.FaultTarget == b && k.Pressure == 1, (k.FaultTarget == b) + ", baski " + k.Pressure);

        // Uzun ara keser.
        k.HandleAttackHit(FhHit(pc, b, ++atk, dmg));
        yield return Seconds(FhP("akort_window") + 0.4f);
        Check("kit:" + FhId + ":uzunAraKeser", k.Pressure == 0, k.Pressure);

        // Ikincil hasar kancayi tetiklemez.
        k.HandleAttackHit(FhHit(pc, b, ++atk, dmg));
        k.HandleAttackHit(FhHit(pc, b, ++atk, dmg));
        p0 = k.Pressure;
        b.TakeSecondaryDamage(3f, 0f, pc.gameObject, DamageOwner.Player);
        yield return null;
        Check("kit:" + FhId + ":ikincilHasarKendiniTetiklemez", k.Pressure == p0, p0 + " -> " + k.Pressure);

        // 3) Ses: Nadir'de yok; Destansi T2'de hazirlik, sonraki agir isabet artci; T3 daha sert; T0'da hazirlik duser.
        k = FhFresh(pc, WeaponRarity.Nadir);
        tm.SetTempoImmediate(tm.tier3Start + 5f, true);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg, heavy: true));
        Check("kit:" + FhId + ":sesNadirdeKapali", !k.HeavyArmed && k.ArtciCount == 0);

        k = FhFresh(pc, WeaponRarity.Destansi);
        tm.SetTempoImmediate(tm.tier2Start + 5f, true);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        bool armed = k.HeavyArmed;
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg, heavy: true));
        float t2 = k.LastArtciBonus;
        Check("kit:" + FhId + ":sesArtciT2", armed && k.ArtciCount == 1 && Mathf.Abs(t2 - dmg * FhP("ses_heavy_bonus")) < 0.01f,
            "hazir " + armed + ", artci " + k.ArtciCount + ", bonus " + t2.ToString("F2"));
        tm.SetTempoImmediate(tm.tier3Start + 5f, true);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg, heavy: true));
        Check("kit:" + FhId + ":sesArtciT3Sert", k.ArtciCount == 2 && k.LastArtciBonus > t2, k.LastArtciBonus.ToString("F2"));
        tm.SetTempoImmediate(0f, true);
        yield return null;
        yield return null;
        int artci0 = k.ArtciCount;
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg, heavy: true));
        Check("kit:" + FhId + ":sesDusukTempodaYok", !k.HeavyArmed && k.ArtciCount == artci0);

        // 4) Fay Kirilmasi: kosulsuzken bekleme harcanmaz; rakip varken baslar, baskiyi bosaltir, cok hedef vurur.
        yield return KitClear();
        aim = FhAim(pc);
        k = FhFresh(pc, WeaponRarity.Efsanevi);
        WeaponKitController ctl = KitCtl(pc);
        bool used = ctl.TryAbilityForTest();
        Check("kit:" + FhId + ":yetenekKosulsuzHarcanmaz", !used && ctl.AbilityRemaining <= 0f && ctl.AbilityUnlocked, ctl.AbilityRemaining);
        yield return FhSpawn(es, pc, aim * 2f, aim * 4f);
        a = es[0];
        b = es[1];
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        float hpA = a.CurrentHealth, hpB = b.CurrentHealth;
        used = ctl.TryAbilityForTest();
        Check("kit:" + FhId + ":yetenekBeklemeBaslar", used && ctl.AbilityRemaining > 0f && k.AbilityPending, ctl.AbilityRemaining);
        yield return GameSeconds((float)(FhP("ability_windup") + 0.3f));
        Check("kit:" + FhId + ":yetenekBaskiyiBosaltir", k.LastRiftReleased == 2 && k.Pressure == 0 && a.CurrentHealth < hpA,
            "bosalan " + k.LastRiftReleased + ", can " + hpA + " -> " + a.CurrentHealth + ", bekleyen " + k.AbilityPending + ", dusme '" + k.LastPendingCancel + "', zaman " + Time.time.ToString("F2") + " ts " + Time.timeScale.ToString("F2"));
        Check("kit:" + FhId + ":yetenekCokluHedef", k.LastRiftHits == 2 && b.CurrentHealth < hpB, k.LastRiftHits);

        // Taahhut: hazirlikta hasar alinirsa kesik duser (bekleme harcanmis kalir).
        yield return KitClear();
        aim = FhAim(pc);
        yield return FhSpawn(es, pc, aim * 2f);
        a = es[0];
        k = FhFresh(pc, WeaponRarity.Efsanevi);
        ctl = KitCtl(pc);
        hpA = a.CurrentHealth;
        used = ctl.TryAbilityForTest();
        yield return null;
        pc.currentHealth -= 1f; KitCtl(pc).NotifyHurtForTest(); // keepAlive sonraki karede doldurur; kit hazirlik basindaki candan dusus gorur
        yield return GameSeconds((float)(FhP("ability_windup") + 0.3f));
        Check("kit:" + FhId + ":yetenekHasarlaDuser", used && !k.AbilityPending && Mathf.Approximately(a.CurrentHealth, hpA) && ctl.AbilityRemaining > 0f,
            "can " + hpA + " -> " + a.CurrentHealth);

        // 5) Yeminler.
        yield return KitClear();
        yield return FhSpawn(es, pc, aim * 1.5f);
        a = es[0];
        k = FhFresh(pc, WeaponRarity.Efsanevi, FayHattiKitDef.OathOverdrive);
        for (int i = 0; i < 10; i++) k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + FhId + ":yeminOverdriveSinir", k.Pressure == FayHattiKitDef.MaxPressure + FayHattiKitDef.OverdriveExtraPressure, k.Pressure);

        k = FhFresh(pc, WeaponRarity.Efsanevi, FayHattiKitDef.OathCadence);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg, accent: true));
        int cadence = k.Pressure;
        k = FhFresh(pc, WeaponRarity.Efsanevi, FayHattiKitDef.OathParry);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg, accent: true));
        int plainAccent = k.Pressure;
        Check("kit:" + FhId + ":yeminCadenceVurgu", cadence == 2 && plainAccent == 1, cadence + " / " + plainAccent);

        int aId = ThreatBridge.EntityId(a);
        CombatCore.Publish(CombatFactKind.Parry, CombatCore.Facts.NewRoot(), 0f, 0, aId, ThreatBridge.QualityOf(a), a);
        int parry = k.Pressure;
        k = FhFresh(pc, WeaponRarity.Efsanevi, FayHattiKitDef.OathOverdrive);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        CombatCore.Publish(CombatFactKind.Parry, CombatCore.Facts.NewRoot(), 0f, 0, aId, ThreatBridge.QualityOf(a), a);
        Check("kit:" + FhId + ":yeminParryBaski", parry == 2 && k.Pressure == 1, parry + " / " + k.Pressure);

        // 6) Aclik: Mitik'te baski esikte acilir, agir isabet ek vurur; iskayla yalniz bu guc kapanir. Destansi'de yok.
        k = FhFresh(pc, WeaponRarity.Destansi);
        for (int i = 0; i < 4; i++) k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + FhId + ":aclikDestansideKapali", !k.MythicActive);
        k = FhFresh(pc, WeaponRarity.Mitik);
        for (int i = 0; i < FayHattiKitDef.MythicMinPressure; i++) k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        bool open = k.MythicActive;
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg, heavy: true));
        Check("kit:" + FhId + ":aclikAcilir", open && k.MythicCount == 1 && k.LastMythicBonus > 0f, "acik " + open + ", vurus " + k.MythicCount);
        k.HandleSwingFinished(new PlayerSwingResult { attackId = ++atk, time = Time.time, anyHit = false });
        Check("kit:" + FhId + ":aclikKosulBozulunca", !k.MythicActive && KitCtl(pc).AbilityUnlocked, k.MythicActive);

        // 7) Silah degisimi: eski kit Dispose edilir, durum temizlenir.
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        FayHattiKit old = k;
        KitEquip(pc, WeaponIds.KirikAkor, WeaponRarity.Mitik);
        Check("kit:" + FhId + ":silahDegisimiTemizler", old.Disposed && old.Pressure == 0 && old.FaultTarget == null && !old.MythicActive
            && KitCtl(pc).ActiveKitId == WeaponKitCatalog.KirikAkor);
        tm.SetTempoImmediate(0f, true);
    }
}
