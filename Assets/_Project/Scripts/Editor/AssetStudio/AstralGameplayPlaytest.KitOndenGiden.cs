using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// K20 OndenGiden kitinin Play Mode denetimleri (-tbKitler). Kit davranisi gercek kit ornegi uzerinden, kitin kendi olay
// kapilarindan (HandleAttackStarted/Hit, HandleSwingFinished, HandleFact) belirlenmis verilerle surulur: zamanlama yarisina
// ya da rastgeleye yaslanmaz. Hasar gercek dusmanlara gercek ikincil yoldan (TakeSecondaryDamage) iner ve
// EnemyBase.OnAnyDamageResolved ile olculur. Bu dosyadaki KitD* yardimcilari Kalan Iplik ve Dogum Pencesi denetimleri de
// kullanir (ayni paket).
public static partial class AstralGameplayPlaytest
{
    /// <summary>Oyuncuya ait ikincil hasar ve birincil isabet olayi sayaci (kit denetimleri icin).</summary>
    private sealed class KitDProbe : IDisposable
    {
        private readonly PlayerCombat pc;
        private readonly Dictionary<EnemyBase, float> hp = new Dictionary<EnemyBase, float>();
        private readonly Dictionary<EnemyBase, float> st = new Dictionary<EnemyBase, float>();
        public int attackHitEvents;
        public int primaryHitFacts;

        public KitDProbe(PlayerCombat pc)
        {
            this.pc = pc;
            EnemyBase.OnAnyDamageResolved += OnDamage;
            if (pc != null) pc.OnAttackHit += OnHit;
            CombatCore.AddFactListener(OnFact);
        }

        public void Dispose()
        {
            EnemyBase.OnAnyDamageResolved -= OnDamage;
            if (pc != null) pc.OnAttackHit -= OnHit;
            CombatCore.RemoveFactListener(OnFact);
        }

        private void OnDamage(EnemyBase e, EnemyDamageResult r)
        {
            if (e == null || !r.isSecondary || pc == null || r.payload.instigator != pc.gameObject) return;
            hp.TryGetValue(e, out float h); hp[e] = h + r.payload.healthDamage;
            st.TryGetValue(e, out float s); st[e] = s + r.payload.stabilityDamage;
        }

        private void OnHit(PlayerAttackHitFeedbackData d) { attackHitEvents++; }

        private void OnFact(CombatFact f)
        {
            if (f.IsPrimary && (f.kind == CombatFactKind.HitLanded || f.kind == CombatFactKind.AccentLanded)) primaryHitFacts++;
        }

        public float Hp(EnemyBase e) => e != null && hp.TryGetValue(e, out float v) ? v : 0f;
        public float St(EnemyBase e) => e != null && st.TryGetValue(e, out float v) ? v : 0f;
        public float TotalHp => hp.Values.Sum();

        public void Reset()
        {
            hp.Clear();
            st.Clear();
            attackHitEvents = 0;
            primaryHitFacts = 0;
        }
    }

    private static int kitDAttackSerial = 700000;

    /// <summary>Denetim saldiri kimligi (gercek saldiri sayaciyla carpismaz).</summary>
    private static int KitDNextAttack() => ++kitDAttackSerial;

    /// <summary>Denetleyicinin kurdugu kit ornegi (denetim: ozel alandan okunur, oynanis degismez).</summary>
    private static T KitDInstance<T>(PlayerCombat pc) where T : WeaponKitBehaviour
    {
        WeaponKitController ctl = KitCtl(pc);
        if (ctl == null) return null;
        FieldInfo f = typeof(WeaponKitController).GetField("kit", BindingFlags.NonPublic | BindingFlags.Instance);
        return f != null ? f.GetValue(ctl) as T : null;
    }

    /// <summary>Denetleyicinin Dash bildirimi (Dash'le dusen hazirliklar): kitin ic kapisi.</summary>
    private static void KitDDodge(WeaponKitBehaviour kit, Vector2 dir)
    {
        MethodInfo m = typeof(WeaponKitBehaviour).GetMethod("NotifyDodgeStarted", BindingFlags.NonPublic | BindingFlags.Instance);
        if (kit != null && m != null) m.Invoke(kit, new object[] { dir });
    }

    private static PlayerAttackFeedbackData KitDStart(PlayerCombat pc, int attackId, float range, bool accent = false)
    {
        return new PlayerAttackFeedbackData
        {
            attacker = pc.gameObject, origin = pc.transform.position, direction = Vector2.right, range = range, arcAngle = 30f,
            attackId = attackId, isAccent = accent, comboStep = -1
        };
    }

    /// <summary>Belirli uzakliktan (yoksa dusman merkezinden) temasli birincil isabet verisi.</summary>
    private static PlayerAttackHitFeedbackData KitDHit(PlayerCombat pc, EnemyBase e, int attackId, float damage, bool accent = false, float dist = -1f)
    {
        Vector2 p = pc.transform.position;
        Vector2 ep = e != null ? (Vector2)e.transform.position : p + Vector2.right;
        Vector2 dir = (ep - p).sqrMagnitude > 0.0001f ? (ep - p).normalized : Vector2.right;
        Vector2 point = dist >= 0f ? p + dir * dist : ep;
        return new PlayerAttackHitFeedbackData
        {
            attacker = pc.gameObject, enemy = e, hitPoint = new Vector3(point.x, point.y, 0f), direction = dir, healthDamage = damage,
            attackMultiplier = 1f, totalCounterMultiplier = 0f, attackId = attackId, isAccent = accent,
            targetClass = e != null ? e.CombatClass : EnemyCombatClass.Normal, damageMultiplier = 1f
        };
    }

    private static PlayerSwingResult KitDSwing(int attackId, bool anyHit, int hitCount, bool accent = false)
    {
        return new PlayerSwingResult { attackId = attackId, time = Time.time, anyHit = anyHit, hitCount = hitCount, isAccent = accent };
    }

    /// <summary>Birincil olgu (yalniz kitin okudugu kosullar icin).</summary>
    private static void KitDFact(CombatFactKind kind, EnemyBase subject = null, float magnitude = 1f)
    {
        CombatCore.Publish(kind, CombatCore.Facts.NewRoot(), magnitude, 0, subject != null ? ThreatBridge.EntityId(subject) : 0,
            subject != null ? ThreatBridge.QualityOf(subject) : ThreatQuality.None, subject);
    }

    private static void KitDTempo(int tier)
    {
        TempoManager tm = TempoManager.Instance;
        if (tm == null) return;
        float v = tier >= 3 ? tm.tier3Start + 5f : tier == 2 ? tm.tier2Start + 5f : tier == 1 ? tm.tier1Start + 5f : 0f;
        tm.SetTempoImmediate(v, true);
    }

    private static IEnumerator KitDSpawn(List<EnemyBase> into, params Vector2[] at)
    {
        into.Clear();
        foreach (Vector2 a in at) into.Add(KitTarget(a));
        yield return Seconds(0.3);
        foreach (EnemyBase e in into) if (e != null) e.Stun(30f);
    }

    private static float KitDNear(float expected, float actual) => Mathf.Abs(expected - actual);

    // ════════════════════════════════════════════════════════════════════ Onden Giden
    private static IEnumerator KitOndenGidenChecks(PlayerCombat pc)
    {
        const string K = "kit:" + WeaponKitCatalog.OndenGiden + ":";
        WeaponKitDef def = WeaponKitCatalog.Get(WeaponKitCatalog.OndenGiden);
        if (pc == null || def == null || KitWeapon(WeaponIds.OndenGiden) == null) { Check(K + "onKosul", false, "oyuncu/tanim/silah yok"); yield break; }
        float D(string k) => def.Require(k);
        const float Reach = 3f, Dmg = 10f;
        var es = new List<EnemyBase>();
        var probe = new KitDProbe(pc);
        try
        {
            yield return KitClear();
            Vector2 p = pc.transform.position;

            // 1) Normal: kit kurulur ama katman yok.
            Check(K + "esleme", KitEquip(pc, WeaponIds.OndenGiden, WeaponRarity.Normal) == WeaponKitCatalog.OndenGiden);
            var kit = KitDInstance<OndenGidenKit>(pc);
            Check(K + "ornek", kit != null);
            if (kit == null) yield break;
            yield return KitDSpawn(es, p + new Vector2(2.8f, 0f));
            int a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            Check(K + "normaldeKatmanKapali", probe.TotalHp == 0f && kit.TestTipChain == 0 && string.IsNullOrEmpty(KitCtl(pc).StatusLine),
                "ikincil " + probe.TotalHp + ", zincir " + kit.TestTipChain);

            // 2) Akort / Uc Nokta: uc isabeti bonus alir; yakin isabet ceza almaz ve bonus almaz; ayni saldiri tek bonus.
            KitEquip(pc, WeaponIds.OndenGiden, WeaponRarity.Nadir);
            kit = KitDInstance<OndenGidenKit>(pc);
            yield return KitClear();
            yield return KitDSpawn(es, p + new Vector2(2.8f, 0f), p + new Vector2(0f, 1.0f));
            probe.Reset();
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            float tipHp = probe.Hp(es[0]);
            Check(K + "akortUcBonusu", KitDNear(Dmg * D("tip_bonus"), tipHp) < 0.01f && kit.TestLastAttackTip, "ek " + tipHp);
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            Check(K + "ayniSaldiriTekBonus", KitDNear(tipHp, probe.Hp(es[0])) < 0.01f, "ek " + probe.Hp(es[0]));
            int chainBefore = kit.TestTipChain;
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[1], a, Dmg, false, 1.0f));
            Check(K + "yakinIsabetCezasiz", probe.Hp(es[1]) == 0f && probe.St(es[1]) == 0f && kit.TestTipChain == chainBefore && !kit.TestLastAttackTip,
                "ek " + probe.Hp(es[1]) + ", zincir " + chainBefore + "->" + kit.TestTipChain);
            Check(K + "akortDurumSatiri", !string.IsNullOrEmpty(KitCtl(pc).StatusLine), KitCtl(pc).StatusLine);
            // Gardin emdigi (can hasarsiz) temas gercek isabet degildir.
            probe.Reset();
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, 0f, false, 2.8f));
            Check(K + "hasarsizTemasOdulsuz", probe.TotalHp == 0f, "ek " + probe.TotalHp);

            // 3) Ses / Ufuk: T2'de uc isabeti vurulan dusmanin ardina dar hat; yan siradaki almaz; T0'da kapali.
            KitEquip(pc, WeaponIds.OndenGiden, WeaponRarity.Destansi);
            kit = KitDInstance<OndenGidenKit>(pc);
            yield return KitClear();
            yield return KitDSpawn(es, p + new Vector2(2.8f, 0f), p + new Vector2(4.0f, 0f), p + new Vector2(5.0f, 0f), p + new Vector2(4.0f, 1.6f));
            probe.Reset();
            KitDTempo(0);
            int ufuk0 = kit.TestUfukCount;
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            Check(K + "sesT0Kapali", kit.TestUfukCount == ufuk0 && probe.Hp(es[1]) == 0f, "ufuk " + kit.TestUfukCount);
            probe.Reset();
            KitDTempo(2);
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            float line = Dmg * D("ses_line_damage");
            Check(K + "sesUfukHatti", kit.TestUfukCount == ufuk0 + 1 && KitDNear(line, probe.Hp(es[1])) < 0.01f && KitDNear(line, probe.Hp(es[2])) < 0.01f,
                "B " + probe.Hp(es[1]) + ", C " + probe.Hp(es[2]));
            Check(K + "cokluHedefDarHat", probe.Hp(es[3]) == 0f, "yan sira " + probe.Hp(es[3]));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            Check(K + "sesSaldiriBasinaBir", kit.TestUfukCount == ufuk0 + 1, "ufuk " + kit.TestUfukCount);
            Check(K + "ikincilKendiniTetiklemez", probe.attackHitEvents == 0 && probe.primaryHitFacts == 0,
                "OnAttackHit " + probe.attackHitEvents + ", birincil isabet olgusu " + probe.primaryHitFacts);

            // 4) Aktif: Ufku Delen. Hedefsiz bekleme harcanmaz; hedefliyse bekleme baslar, ucta carpan; Dash dusurur.
            KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
            KitEquip(pc, WeaponIds.OndenGiden, WeaponRarity.Efsanevi);
            kit = KitDInstance<OndenGidenKit>(pc);
            WeaponKitController ctl = KitCtl(pc);
            yield return KitClear();
            AstralSliceInputRig.PointAtGameplay(p + new Vector2(4f, 0f));
            yield return Seconds(0.2);
            Check(K + "yetenekHedefsizHarcanmaz", !ctl.TryAbilityForTest() && ctl.AbilityRemaining == 0f, "kalan " + ctl.AbilityRemaining);
            yield return KitDSpawn(es, p + new Vector2(1.5f, 0f), p + new Vector2(D("ability_length") - 0.5f, 0f));
            AstralSliceInputRig.PointAtGameplay(p + new Vector2(4f, 0f));
            yield return Seconds(0.2);
            probe.Reset();
            bool fired = ctl.TryAbilityForTest();
            Check(K + "yetenekBeklemeBaslar", fired && ctl.AbilityRemaining > 0f, "nisan " + pc.CurrentAimDirection + ", kalan " + ctl.AbilityRemaining);
            Check(K + "yetenekHazirliktaHasarYok", probe.TotalHp == 0f);
            yield return GameSeconds((float)(D("ability_windup") + 0.25));
            Check(K + "yetenekCokHedef", kit.TestLanceHits == 2 && kit.TestLanceTipHits == 1, "isabet " + kit.TestLanceHits + ", uc " + kit.TestLanceTipHits);
            Check(K + "yetenekUcCarpani", probe.Hp(es[1]) > probe.Hp(es[0]) * 1.4f && probe.Hp(es[0]) > 0f,
                "yakin " + probe.Hp(es[0]) + ", uc " + probe.Hp(es[1]));
            Check(K + "yetenekKendiniTetiklemez", probe.attackHitEvents == 0 && probe.primaryHitFacts == 0);
            KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
            KitEquip(pc, WeaponIds.OndenGiden, WeaponRarity.Efsanevi);
            kit = KitDInstance<OndenGidenKit>(pc);
            ctl = KitCtl(pc);
            yield return KitClear();
            yield return KitDSpawn(es, p + new Vector2(2f, 0f));
            AstralSliceInputRig.PointAtGameplay(p + new Vector2(4f, 0f));
            yield return Seconds(0.2);
            probe.Reset();
            int cancel0 = kit.TestLanceCancelled;
            bool fired2 = ctl.TryAbilityForTest();
            KitDDodge(kit, Vector2.up);
            yield return GameSeconds((float)(D("ability_windup") + 0.25));
            Check(K + "yetenekDashIleDuser", fired2 && kit.TestLanceCancelled == cancel0 + 1 && probe.TotalHp == 0f,
                "iptal " + (kit.TestLanceCancelled - cancel0) + ", hasar " + probe.TotalHp);

            // 5) Yeminler: her biri olculebilir fark.
            // Ileri Hat (Dash): bos Dash yuk vermez; gercek kacinma sonraki saldirinin uc bolgesini genisletir.
            KitEquip(pc, WeaponIds.OndenGiden, WeaponRarity.Efsanevi, OndenGidenKitDef.OathDash);
            kit = KitDInstance<OndenGidenKit>(pc);
            yield return KitClear();
            yield return KitDSpawn(es, p + new Vector2(1.5f, 0f));
            kit.HandleDodgeStarted(Vector2.right);
            kit.HandleDodgeEnded();
            Check(K + "bosDashYukVermez", !kit.TestDashArmed);
            KitDFact(CombatFactKind.Dodge);
            Check(K + "yeminIleriHatKurulur", kit.TestDashArmed);
            probe.Reset();
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 1.5f));
            float wideHp = probe.Hp(es[0]);
            Check(K + "yeminIleriHatFarki", kit.TestWideAttackId == a && KitDNear(Dmg * D("tip_bonus"), wideHp) < 0.01f && !kit.TestDashArmed,
                "1,5 birimde ek " + wideHp);
            probe.Reset();
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 1.5f));
            Check(K + "yeminIleriHatTekSaldiri", probe.Hp(es[0]) == 0f, "sonraki saldiri ek " + probe.Hp(es[0]));

            // Sinir (Parry): Parry'den sonraki ilk uc isabeti ek denge hasari.
            KitEquip(pc, WeaponIds.OndenGiden, WeaponRarity.Efsanevi, OndenGidenKitDef.OathParry);
            kit = KitDInstance<OndenGidenKit>(pc);
            yield return KitClear();
            yield return KitDSpawn(es, p + new Vector2(2.8f, 0f));
            probe.Reset();
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            float stNoParry = probe.St(es[0]);
            KitDFact(CombatFactKind.PerfectParry);
            Check(K + "yeminSinirKurulur", kit.TestParryArmed);
            probe.Reset();
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            Check(K + "yeminSinirFarki", stNoParry == 0f && KitDNear(Dmg * D("oath_parry_stability"), probe.St(es[0])) < 0.01f && !kit.TestParryArmed,
                "Parry'siz denge " + stNoParry + ", Parry'li " + probe.St(es[0]));

            // Olculu Adim (Cadence): T0'da vurgulu uc isabeti Ufuk'u acar ve uzatir; vurgusuz acmaz.
            KitEquip(pc, WeaponIds.OndenGiden, WeaponRarity.Efsanevi, OndenGidenKitDef.OathCadence);
            kit = KitDInstance<OndenGidenKit>(pc);
            yield return KitClear();
            float far = 2.8f + D("ses_line_length") * 0.5f * (1f + D("oath_cadence_length_mult"));
            yield return KitDSpawn(es, p + new Vector2(2.8f, 0f), p + new Vector2(far, 0f));
            probe.Reset();
            KitDTempo(0);
            int u0 = kit.TestUfukCount;
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            bool plainNone = kit.TestUfukCount == u0;
            KitDTempo(0);
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach, true));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, true, 2.8f));
            Check(K + "yeminOlculuAdimFarki", plainNone && kit.TestUfukCount == u0 + 1 && probe.Hp(es[1]) > 0f,
                "vurgusuz ufuk yok " + plainNone + ", uzak hedef " + probe.Hp(es[1]) + " (" + far.ToString("F2") + " birim)");
            Check(K + "tekYemin", KitCtl(pc).ActiveKitId == WeaponKitCatalog.OndenGiden && !kit.TestDashArmed && !kit.TestParryArmed);

            // 6) Mitik / Dokunulmaz Mesafe: 3 uc saldirisi acar; yakin isabet bozmaz; hasar almak yalniz bu gucu kapatir.
            KitEquip(pc, WeaponIds.OndenGiden, WeaponRarity.Mitik);
            kit = KitDInstance<OndenGidenKit>(pc);
            yield return KitClear();
            yield return KitDSpawn(es, p + new Vector2(2.8f, 0f), p + new Vector2(0f, -1.0f));
            KitDTempo(0);
            KitDFact(CombatFactKind.AttackWhiffed); // onceki bolumlerden kalan zincir sifirlansin
            Check(K + "aclikBaslangictaKapali", !kit.TestMythicActive && kit.TestTipChain == 0);
            int need = Mathf.RoundToInt(D("mythic_chain"));
            for (int i = 0; i < need; i++)
            {
                a = KitDNextAttack();
                kit.HandleAttackStarted(KitDStart(pc, a, Reach));
                kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            }
            Check(K + "aclikAcilir", kit.TestMythicActive, "zincir " + kit.TestTipChain);
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[1], a, Dmg, false, 1.0f));
            Check(K + "aclikYakinIsabetBozmaz", kit.TestMythicActive);
            probe.Reset();
            int ufukPre = kit.TestUfukCount;
            KitDTempo(0);
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            Check(K + "aclikGucu", KitDNear(Dmg * D("mythic_tip_bonus"), probe.Hp(es[0])) < 0.01f && probe.Hp(es[1]) == 0f, "ek " + probe.Hp(es[0]));
            Check(K + "aclikUfukKademesizdir", kit.TestUfukCount == ufukPre + 1, "T0'da ufuk " + (kit.TestUfukCount - ufukPre));
            KitDFact(CombatFactKind.DamageTaken);
            probe.Reset();
            a = KitDNextAttack();
            kit.HandleAttackStarted(KitDStart(pc, a, Reach));
            kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            Check(K + "aclikKosulBozulunca", !kit.TestMythicActive && KitDNear(Dmg * D("tip_bonus"), probe.Hp(es[0])) < 0.01f,
                "Mitik " + kit.TestMythicActive + ", Akort ek " + probe.Hp(es[0]));
            for (int i = 0; i < need; i++)
            {
                a = KitDNextAttack();
                kit.HandleAttackStarted(KitDStart(pc, a, Reach));
                kit.HandleAttackHit(KitDHit(pc, es[0], a, Dmg, false, 2.8f));
            }
            KitDFact(CombatFactKind.AttackWhiffed);
            Check(K + "iskaZinciriBozar", !kit.TestMythicActive && kit.TestTipChain == 0);

            // 7) Silah degisimi: eski kit atilir.
            OndenGidenKit old = kit;
            KitEquip(pc, WeaponIds.YetimCelik, WeaponRarity.Normal);
            Check(K + "silahDegisimindeTemizlik", old.TestDisposed && old.TestTipChain == 0 && !old.TestMythicActive
                && KitCtl(pc).ActiveKitId == WeaponKitCatalog.SwordRhythm);
        }
        finally
        {
            probe.Dispose();
            KitDTempo(0);
            WeaponSO w = KitWeapon(WeaponIds.OndenGiden);
            if (w != null) WeaponProgressionService.SetOathId(w.weaponName, string.Empty, false);
        }
    }
}
