using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// K20 Annenin Kilici (danisman taslagi) Play Mode denetimleri (-tbKitler). Savunma olgulari gercek olgu yolundan
// (CombatCore.Publish -> WeaponKitController) gelir; isabetler kitin isabet kancasina gercek isabet verisiyle verilir.
public static partial class AstralGameplayPlaytest
{
    private const string AkId = WeaponKitCatalog.AnneninKilici;

    private static float AkP(string key) => WeaponKitCatalog.Get(AkId).Require(key);

    /// <summary>Kiti bastan kurar (oteki ebeveyn varyanti -> istenen varyant): bekleme ve durum sifirlanir.</summary>
    private static AnneninKiliciKit AkFresh(PlayerCombat pc, WeaponRarity rarity, string oath = "", bool verilen = false)
    {
        KitEquip(pc, verilen ? WeaponIds.AnneninKiliciAlinan : WeaponIds.AnneninKiliciVerilen, WeaponRarity.Normal);
        KitEquip(pc, verilen ? WeaponIds.AnneninKiliciVerilen : WeaponIds.AnneninKiliciAlinan, rarity, oath);
        return FhKitOf(pc) as AnneninKiliciKit;
    }

    private static void AkDefend(CombatFactKind kind, EnemyBase from)
    {
        CombatCore.Publish(kind, CombatCore.Facts.NewRoot(), 0f, 0, ThreatBridge.EntityId(from), ThreatBridge.QualityOf(from), from);
    }

    private static IEnumerator KitAnneninKiliciChecks(PlayerCombat pc)
    {
        TempoManager tm = TempoManager.Instance;
        var es = new List<EnemyBase>();
        Vector2 aim = FhAim(pc);
        int atk = 930000;
        const float dmg = 10f;

        yield return KitClear();
        yield return FhSpawn(es, pc, aim * 1.4f, aim * 3.2f);
        EnemyBase a = es[0], b = es[1];
        AnneninKiliciKit k = AkFresh(pc, WeaponRarity.Normal);
        Check("kit:" + AkId + ":kurulum", k != null && a != null && b != null && WeaponKitCatalog.Get(AkId).advisorDraft);
        if (k == null || a == null || b == null) yield break;

        // 1) Normal: katman kapali.
        float hp0 = a.CurrentHealth;
        AkDefend(CombatFactKind.Parry, a);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + AkId + ":normaldeKatmanKapali", !k.WindowOpen && k.CounterCount == 0 && Mathf.Approximately(a.CurrentHealth, hp0));

        // 2) Akort: savunma pencere acar; o rakibe ilk gercek isabet karsilik; baska rakip harcamaz; Perfect daha sert.
        k = AkFresh(pc, WeaponRarity.Nadir);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + AkId + ":savunmasizIsabetKarsilikDegil", k.CounterCount == 0);
        AkDefend(CombatFactKind.Parry, a);
        bool opened = k.WindowOpen;
        k.HandleAttackHit(FhHit(pc, b, ++atk, dmg));
        bool otherKept = k.WindowOpen && k.CounterCount == 0;
        float before = a.CurrentHealth;
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + AkId + ":akortKarsilik", opened && otherKept && k.CounterCount == 1 && Mathf.Abs(k.LastCounterBonus - dmg * AkP("akort_counter_bonus")) < 0.01f
            && a.CurrentHealth < before && !k.WindowOpen, "sayac " + k.CounterCount + ", bonus " + k.LastCounterBonus.ToString("F2"));
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + AkId + ":pencereBirKez", k.CounterCount == 1);
        float plain = k.LastCounterBonus;
        AkDefend(CombatFactKind.PerfectParry, a);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + AkId + ":akortPerfectSert", k.CounterCount == 2 && k.LastCounterBonus > plain && k.LastCounterStability == 0f, k.LastCounterBonus.ToString("F2"));
        AkDefend(CombatFactKind.ClashWon, a);
        Check("kit:" + AkId + ":clashPencereAcar", k.WindowOpen);

        // Iska, bos Dash, Yeminsiz kacinma ve ikincil hasar pencere uretmez / harcamaz.
        k = AkFresh(pc, WeaponRarity.Nadir);
        k.HandleDodgeStarted(Vector2.right);
        k.HandleDodgeEnded();
        AkDefend(CombatFactKind.Dodge, a);
        Check("kit:" + AkId + ":bosDashVeYeminsizKacinmaYukVermez", !k.WindowOpen);
        AkDefend(CombatFactKind.Parry, a);
        k.HandleSwingFinished(new PlayerSwingResult { attackId = ++atk, time = Time.time, anyHit = false });
        a.TakeSecondaryDamage(2f, 0f, pc.gameObject, DamageOwner.Player);
        yield return null;
        Check("kit:" + AkId + ":iskaVeIkincilHasarPencereyiHarcamaz", k.WindowOpen && k.CounterCount == 0);
        yield return Seconds(AkP("akort_window") + 0.3f);
        Check("kit:" + AkId + ":pencereSuresiDolar", !k.WindowOpen && k.Chain == 0);

        // 3) Ses: Destansi T2'de karsilik rakibin ardina dar astral hamle (cok hedef); T0'da yok.
        k = AkFresh(pc, WeaponRarity.Destansi);
        tm.SetTempoImmediate(tm.tier2Start + 5f, true);
        float hpB = b.CurrentHealth;
        AkDefend(CombatFactKind.Parry, a);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + AkId + ":sesAstralKarsilik", k.AstralCount == 1 && k.LastAstralHits == 1 && b.CurrentHealth < hpB, "isabet " + k.LastAstralHits);
        tm.SetTempoImmediate(0f, true);
        AkDefend(CombatFactKind.Parry, a);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + AkId + ":sesDusukTempodaYok", k.CounterCount == 2 && k.AstralCount == 1);

        // 4) Koruyan Yay: kosulsuzken bekleme harcanmaz; rakip varken baslar, iki parca vurur; hasarla duser.
        yield return KitClear();
        k = AkFresh(pc, WeaponRarity.Efsanevi);
        WeaponKitController ctl = KitCtl(pc);
        bool used = ctl.TryAbilityForTest();
        Check("kit:" + AkId + ":yetenekKosulsuzHarcanmaz", !used && ctl.AbilityRemaining <= 0f, ctl.AbilityRemaining);
        aim = FhAim(pc);
        yield return FhSpawn(es, pc, aim * 1.4f, aim * 2.2f + new Vector2(-aim.y, aim.x) * 1.0f);
        a = es[0];
        b = es[1];
        float hpA = a.CurrentHealth;
        hpB = b.CurrentHealth;
        used = ctl.TryAbilityForTest();
        Check("kit:" + AkId + ":yetenekBeklemeBaslar", used && ctl.AbilityRemaining > 0f && k.AbilityPending, ctl.AbilityRemaining);
        yield return GameSeconds((float)(AkP("ability_windup") + AkP("ability_arc_delay") + 0.3f));
        Check("kit:" + AkId + ":yetenekIkiParca", k.LastThrustHits >= 1 && k.LastArcHits >= 1 && a.CurrentHealth < hpA && !k.AbilityPending,
            "hamle " + k.LastThrustHits + ", yay " + k.LastArcHits);
        Check("kit:" + AkId + ":yetenekCokluHedef", k.LastArcHits == 2 && b.CurrentHealth < hpB, k.LastArcHits);

        yield return KitClear();
        yield return FhSpawn(es, pc, aim * 1.4f, aim * 3.2f);
        a = es[0];
        b = es[1];
        k = AkFresh(pc, WeaponRarity.Efsanevi);
        ctl = KitCtl(pc);
        hpA = a.CurrentHealth;
        used = ctl.TryAbilityForTest();
        yield return null;
        pc.currentHealth -= 1f; KitCtl(pc).NotifyHurtForTest(); // keepAlive sonraki karede doldurur; kit hazirlik basindaki candan dusus gorur
        yield return GameSeconds((float)(AkP("ability_windup") + AkP("ability_arc_delay") + 0.3f));
        Check("kit:" + AkId + ":yetenekHasarlaDuser", used && !k.AbilityPending && Mathf.Approximately(a.CurrentHealth, hpA), "can " + hpA + " -> " + a.CurrentHealth);

        // 5) Yeminler.
        k = AkFresh(pc, WeaponRarity.Efsanevi, AnneninKiliciKitDef.OathParry);
        AkDefend(CombatFactKind.PerfectParry, a);
        float longWin = k.WindowUntil - Time.time;
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        float stab = k.LastCounterStability;
        k = AkFresh(pc, WeaponRarity.Efsanevi, AnneninKiliciKitDef.OathCadence);
        AkDefend(CombatFactKind.PerfectParry, a);
        float plainWin = k.WindowUntil - Time.time;
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + AkId + ":yeminParryKalkan", stab > 0f && k.LastCounterStability == 0f && longWin > plainWin + 0.1f,
            "denge " + stab.ToString("F2") + ", pencere " + longWin.ToString("F2") + " / " + plainWin.ToString("F2"));

        AkDefend(CombatFactKind.Parry, a);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg, accent: true));
        float ninni = k.LastCounterBonus;
        AkDefend(CombatFactKind.Parry, a);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + AkId + ":yeminCadenceNinni", ninni > k.LastCounterBonus * 1.3f, ninni.ToString("F2") + " / " + k.LastCounterBonus.ToString("F2"));

        AkDefend(CombatFactKind.Dodge, a);
        bool cadDodge = k.WindowOpen;
        k = AkFresh(pc, WeaponRarity.Efsanevi, AnneninKiliciKitDef.OathDash);
        AkDefend(CombatFactKind.Dodge, a);
        bool dashWin = k.WindowOpen && k.WindowFromDodge;
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + AkId + ":yeminDashSiper", !cadDodge && dashWin && k.CounterCount == 1 && Mathf.Abs(k.LastCounterBonus - dmg * AkP("oath_dash_bonus")) < 0.01f,
            "yeminsiz " + cadDodge + ", siper " + dashWin + ", bonus " + k.LastCounterBonus.ToString("F2"));

        // 6) Aclik: Mitik'te savunma-karsilik zinciri esikte acar; hasar alinca yalniz bu guc kapanir; Destansi'de yok.
        k = AkFresh(pc, WeaponRarity.Destansi);
        for (int i = 0; i < AnneninKiliciKitDef.MythicMinChain; i++) { AkDefend(CombatFactKind.Parry, a); k.HandleAttackHit(FhHit(pc, a, ++atk, dmg)); }
        Check("kit:" + AkId + ":aclikDestansideKapali", !k.MythicActive && k.Chain == AnneninKiliciKitDef.MythicMinChain);
        k = AkFresh(pc, WeaponRarity.Mitik);
        tm.SetTempoImmediate(0f, true);
        float firstBonus = 0f;
        for (int i = 0; i < AnneninKiliciKitDef.MythicMinChain; i++)
        {
            AkDefend(CombatFactKind.Parry, a);
            k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
            if (i == 0) firstBonus = k.LastCounterBonus;
        }
        Check("kit:" + AkId + ":aclikAcilir", k.MythicActive && k.LastCounterBonus > firstBonus, "zincir " + k.Chain + ", bonus " + k.LastCounterBonus.ToString("F2"));
        CombatCore.Publish(CombatFactKind.DamageTaken, CombatCore.Facts.NewRoot(), 1f);
        Check("kit:" + AkId + ":aclikHasarlaKapanir", !k.MythicActive && k.Chain == 0 && KitCtl(pc).AbilityUnlocked);

        // 7) Ebeveyn esitligi: Verilen varyanti ayni kit ve ayni karsilik gucu.
        k = AkFresh(pc, WeaponRarity.Nadir);
        AkDefend(CombatFactKind.Parry, a);
        k.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        float alinan = k.LastCounterBonus;
        AnneninKiliciKit kv = AkFresh(pc, WeaponRarity.Nadir, "", verilen: true);
        AkDefend(CombatFactKind.Parry, a);
        if (kv != null) kv.HandleAttackHit(FhHit(pc, a, ++atk, dmg));
        Check("kit:" + AkId + ":alinanVerilenAyniGuc", kv != null && kv != k && Mathf.Approximately(kv.LastCounterBonus, alinan) && KitCtl(pc).ActiveKitId == AkId,
            alinan.ToString("F2") + " / " + (kv != null ? kv.LastCounterBonus.ToString("F2") : "yok"));

        // 8) Silah degisimi.
        AkDefend(CombatFactKind.Parry, a);
        AnneninKiliciKit old = kv ?? k;
        KitEquip(pc, WeaponIds.FayHatti, WeaponRarity.Mitik);
        Check("kit:" + AkId + ":silahDegisimiTemizler", old.Disposed && !old.WindowOpen && old.Chain == 0 && !old.MythicActive
            && KitCtl(pc).ActiveKitId == WeaponKitCatalog.FayHatti);
        tm.SetTempoImmediate(0f, true);
    }
}
