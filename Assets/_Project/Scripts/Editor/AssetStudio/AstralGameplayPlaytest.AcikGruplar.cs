using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Acik gruplar: gecen turda kodda duzeltilip Play'de hic denetlenmemis sekiz davranis grubu (Acik1..Acik8).
/// Her yontem kendi on kosulunu kurar; kurulamazsa "acikN:onKosul" basarisiz yazilip cikilir. Sonunda ayarlari, kayit
/// alanlarini, sahne nesnelerini ve PlayerPrefs'i geri yukler. Yansimayla okunan her ozel ad kaynakla dogrulanmistir;
/// ad bulunamazsa denetim sessizce gecmez, "acikN:alanYok" ile adini yazarak basarisiz olur.
/// Bu dosya cagri satiri eklemez: yontemler senaryolara ayri bir is olarak baglanir (rapordaki cagri yerleri).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    // ---------------------------------------------------------------- ortak yardimcilar

    /// <summary>Ozel alan; yoksa adini yazan basarisiz denetim ve null.</summary>
    private static FieldInfo AcikField(Type t, string name, string group)
    {
        FieldInfo f = t != null ? t.GetField(name, Hidden | BindingFlags.Public) : null;
        if (f == null) Check(group + ":alanYok", false, (t != null ? t.Name : "?") + "." + name);
        return f;
    }

    /// <summary>Ozel sabit (const string); yoksa adini yazan basarisiz denetim ve null.</summary>
    private static string AcikConst(Type t, string name, string group)
    {
        FieldInfo f = t.GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        string v = f != null && f.IsLiteral ? f.GetRawConstantValue() as string : null;
        if (v == null) Check(group + ":alanYok", false, t.Name + "." + name);
        return v;
    }

    private static void AcikSkip(string group, string why) => Check(group + ":onKosul", false, why);

    // ================================================================ 1) Muhurdar armagan esitlemesi (K06)

    /// <summary>
    /// Canli SealBoonRun/PerkHooks: yeni armagan verilince kalan armaganin ORNEGI ve durumu (Geri Sarma'nin bekleyen hasari,
    /// Kivilcim serisi) korunur, perk ornekleri sokulup baglanmaz. Her armagan bir kez verilir (Grant'in sahip olunana
    /// "bir sey yapma" degisikligiyle uyumlu).
    /// </summary>
    private static IEnumerator Acik1Muhurdar()
    {
        const string G = "acik1";
        PlayerCombat pc = Player();
        if (pc == null || CombatCore.Facts == null) { AcikSkip(G, "oyuncu ya da olgu yolu yok"); yield break; }
        FieldInfo liveF = AcikField(typeof(SealBoonRun), "live", G);
        FieldInfo behF = AcikField(typeof(PerkHooks), "behaviours", G);
        FieldInfo pendF = AcikField(typeof(BoonGeriSarma), "pending", G);
        FieldInfo streakF = AcikField(typeof(BoonKivilcim), "streak", G);
        PropertyInfo ctxP = typeof(PerkBehaviour).GetProperty("Ctx", Hidden);
        if (ctxP == null) Check(G + ":alanYok", false, "PerkBehaviour.Ctx");
        if (liveF == null || behF == null || pendF == null || streakF == null || ctxP == null) yield break;

        var owned0 = SealBoonRun.Owned.ToList();
        bool keep0 = keepAlive;
        float hpStart = pc.currentHealth;
        var live = (List<SealBoonBehaviour>)liveF.GetValue(null);
        var beh = (List<PerkBehaviour>)behF.GetValue(null);
        EnemyBase dummy = null;
        try
        {
            SealBoonRun.ResetRun();
            SealBoonRun.Grant(BoonId.GeriSarma, BoonRarity.Siradan);
            BoonGeriSarma geri = live.OfType<BoonGeriSarma>().FirstOrDefault();
            if (geri == null || ctxP.GetValue(geri) == null) { AcikSkip(G, "Geri Sarma kurulmadi ya da baglanmadi"); yield break; }
            List<PerkBehaviour> perks0 = beh.Where(b => !(b is SealBoonBehaviour)).ToList();

            // Geri Sarma'ya bekleyen darbe yaz (0,6 sn icinde isabet yarisini geri verir).
            keepAlive = false;
            pc.currentHealth = pc.maxHealth * 0.5f;
            PerkHooks.ModifyIncomingDamage(20f, 0);
            float pending0 = (float)pendF.GetValue(geri);

            // Ikinci armagan: Geri Sarma ayni ornek, bagli, bekleyen hasar duruyor; perk'ler ayni ornekler.
            SealBoonRun.Grant(BoonId.Kivilcim, BoonRarity.Siradan);
            BoonGeriSarma geri2 = live.OfType<BoonGeriSarma>().FirstOrDefault();
            float pending1 = geri2 != null ? (float)pendF.GetValue(geri2) : -1f;
            List<PerkBehaviour> perks1 = beh.Where(b => !(b is SealBoonBehaviour)).ToList();
            bool perksSame = perks0.Count == perks1.Count && perks0.Zip(perks1, (a, b) => ReferenceEquals(a, b)).All(x => x);
            Check(G + ":k06_ornekKorundu", ReferenceEquals(geri, geri2) && ctxP.GetValue(geri) != null && pending0 > 0f && Mathf.Approximately(pending0, pending1) && perksSame,
                "ayni ornek " + ReferenceEquals(geri, geri2) + ", bagli " + (ctxP.GetValue(geri) != null) + ", bekleyen " + pending0.ToString("F1") + "->" + pending1.ToString("F1")
                + ", perk " + perks0.Count + "->" + perks1.Count + (perksSame ? " ayni" : " DEGISTI"));

            // Korunan bekleyen darbe gercekten is gorur: canli olgu yolundan isabet -> can geri.
            float hp0 = pc.currentHealth;
            CombatCore.Publish(CombatFactKind.HitLanded, CombatCore.Facts.NewRoot(), 10f);
            Check(G + ":k06_bekleyenDarbeIsGordu", pc.currentHealth > hp0 + 1f && (float)pendF.GetValue(geri) <= 0f,
                "can " + hp0.ToString("F1") + " -> " + pc.currentHealth.ToString("F1"));
            keepAlive = keep0;

            // Kivilcim serisi araya giren armagandan sonra surer.
            dummy = SpawnDummy((Vector2)pc.transform.position + new Vector2(1.4f, 0f));
            yield return Until(() => dummy != null && EnemyBase.ActiveEnemies.Contains(dummy), 1.0);
            if (dummy == null) { AcikSkip(G, "kukla dogmadi"); yield break; }
            BoonKivilcim spark = live.OfType<BoonKivilcim>().FirstOrDefault();
            if (spark == null) { AcikSkip(G, "Kivilcim kurulmadi"); yield break; }
            PerkHooks.ClashResolved(pc.gameObject, dummy, ClashBand.Won);
            int s1 = (int)streakF.GetValue(spark);
            SealBoonRun.Grant(BoonId.KoroKalkani, BoonRarity.Siradan);
            BoonKivilcim spark2 = live.OfType<BoonKivilcim>().FirstOrDefault();
            PerkHooks.ClashResolved(pc.gameObject, dummy, ClashBand.Won);
            int s2 = spark2 != null ? (int)streakF.GetValue(spark2) : -1;
            Check(G + ":k06_seriKorundu", ReferenceEquals(spark, spark2) && s1 == 0 && s2 == 1,
                "ayni ornek " + ReferenceEquals(spark, spark2) + ", seri " + s1 + " -> " + s2);
        }
        finally
        {
            keepAlive = keep0;
            if (dummy != null && !dummy.IsDying) dummy.TakeDamage(100000f);
            SealBoonRun.ResetRun();
            foreach (var kv in owned0) SealBoonRun.Grant(kv.Key, kv.Value);
            if (pc != null) pc.currentHealth = Mathf.Min(pc.maxHealth, hpStart);
        }
        yield return Seconds(0.2);
        Check(G + ":geriYuklendi", SealBoonRun.Owned.Count == owned0.Count && owned0.All(kv => SealBoonRun.Owned.TryGetValue(kv.Key, out BoonRarity r) && r == kv.Value),
            SealBoonRun.Owned.Count + "/" + owned0.Count);
    }

    // ================================================================ 2) Onsezi: iptal edilen savurus (K04), isaretin dusmesi (K01)

    private static IEnumerator Acik2Onsezi()
    {
        const string G = "acik2";
        PlayerCombat pc = Player();
        if (pc == null || CombatCore.Facts == null || TempoManager.Instance == null || Find<OnseziSystem>() == null)
        { AcikSkip(G, "oyuncu, olgu yolu, Tempo ya da OnseziSystem yok"); yield break; }
        FieldInfo gateF = AcikField(typeof(OnseziSystem), "swingGate", G);
        FieldInfo cutsF = AcikField(typeof(OnseziSystem), "pendingCuts", G);
        FieldInfo chargeF = AcikField(typeof(OnseziSystem), "waveCharge", G);
        FieldInfo untilF = AcikField(typeof(OnseziSystem), "waveUntil", G);
        FieldInfo preF = AcikField(typeof(OnseziSystem), "preDeflect", G);
        FieldInfo shotAtF = AcikField(typeof(OnseziSystem), "shotAt", G);
        if (gateF == null || cutsF == null || chargeF == null || untilF == null || preF == null || shotAtF == null) yield break;

        bool? override0 = OnseziSystem.Override;
        float tempo0 = TempoManager.Instance.tempo;
        bool keep0 = keepAlive;
        object gate0 = gateF.GetValue(null);
        var cuts = (List<int>)cutsF.GetValue(null);
        var cuts0 = new List<int>(cuts);
        float charge0 = (float)chargeF.GetValue(null), until0 = (float)untilF.GetValue(null);
        var pre = (Dictionary<EnemyBrain, float>)preF.GetValue(null);
        var shotAt = (Dictionary<EnemyBrain, float>)shotAtF.GetValue(null);
        EnemyBrain shooter = null;
        try
        {
            OnseziSystem.Override = true;
            keepAlive = true;
            TempoManager.Instance.SetTempoImmediate(97f, true);
            if (!OnseziSystem.Enabled || OnseziSystem.Tier == 0) { AcikSkip(G, "Onsezi acilamadi (kademe " + OnseziSystem.Tier + ")"); yield break; }

            // K04a: hazirlikta kurulan savurus (dalga hazir, gedik adayi var) taahhutten once iptal edilirse hic uygulanmaz.
            long r1 = CombatCore.Facts.NewRoot();
            var gate = new OnseziSwingGate();
            gate.Arm(r1);
            gateF.SetValue(null, gate);
            cuts.Add(987654);
            chargeF.SetValue(null, 15f);
            untilF.SetValue(null, Time.time + 5f);
            int w0 = OnseziSystem.Waves, c0 = OnseziSystem.Cuts;
            CombatCore.Publish(CombatFactKind.AttackCancelled, r1);
            bool armed = ((OnseziSwingGate)gateF.GetValue(null)).Armed;
            Check(G + ":k04_iptalUygulanmadi", !armed && cuts.Count == 0 && OnseziSystem.Waves == w0 && OnseziSystem.Cuts == c0 && OnseziSystem.WaveReady,
                "kapi " + (armed ? "kurulu" : "kapali") + ", gedik adayi " + cuts.Count + ", dalga " + (OnseziSystem.Waves - w0) + ", dalga hazir " + OnseziSystem.WaveReady);

            // K04b (kontrol): ayni kurulum taahhut edilince dalga harcanir; dinleyicinin canli yola bagli oldugunu da gosterir.
            long r2 = CombatCore.Facts.NewRoot();
            gate = new OnseziSwingGate();
            gate.Arm(r2);
            gateF.SetValue(null, gate);
            CombatCore.Publish(CombatFactKind.AttackStarted, r2);
            Check(G + ":k04_taahhutDalgayiHarcar", OnseziSystem.Waves == w0 + 1 && !OnseziSystem.WaveReady && !((OnseziSwingGate)gateF.GetValue(null)).Armed,
                "dalga " + (OnseziSystem.Waves - w0) + ", hazir " + OnseziSystem.WaveReady);

            // K01: isaretlenen atis sersemletmeyle iptal olunca isaret duser, sonraki atis geri donmez.
            if (SealBoonRun.Has(BoonId.Kutle)) { AcikSkip(G, "Kutle armagani sahipli (mermi davranisini degistirir)"); yield break; }
            var sp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Deadeye.prefab");
            if (sp == null) { AcikSkip(G, "Enemy_Deadeye prefab yok"); yield break; }
            shooter = Object.Instantiate(sp, pc.transform.position + new Vector3(6f, 0.5f, 0f), Quaternion.identity).GetComponent<EnemyBrain>();
            float left = -1f;
            bool seen = false;
            for (double until = EditorApplication.timeSinceStartup + 20.0; !seen && EditorApplication.timeSinceStartup < until;)
            {
                TempoManager.Instance.SetTempoImmediate(97f, true);
                seen = shooter != null && OnseziSystem.Foresees(shooter) && shotAt.ContainsKey(shooter)
                    && shooter.TryForeseeShot(out _, out _, out _, out left) && left > 0.45f;
                if (!seen) yield return null;
            }
            if (!seen) { AcikSkip(G, "Nisanci atisi gorulmedi (20 sn)"); yield break; }
            float marked = shotAt[shooter];
            pre[shooter] = marked;
            int pd0 = OnseziSystem.PreDeflects;
            shooter.Stun(1.0f);
            // Hazirligin bitmesi beyin guncellemesine kalabilir: kisa, kosullu bekleme (atis anindan once).
            yield return Until(() => shooter == null || !shooter.TryForeseeShot(out _, out _, out _, out _), 0.3);
            bool stillPreparing = shooter != null && shooter.TryForeseeShot(out _, out _, out _, out _);
            if (stillPreparing) { AcikSkip(G, "sersemletme hazirligi bitirmedi (atici sersemlemeyi reddetti)"); yield break; }
            yield return Until(() => shooter == null || !pre.ContainsKey(shooter), 2.0);
            Check(G + ":k01_isaretDustu", shooter != null && !pre.ContainsKey(shooter), "isaret " + (shooter != null && pre.ContainsKey(shooter) ? "duruyor" : "dustu"));

            var known = new HashSet<Projectile>(Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None));
            Projectile next = null;
            for (double until = EditorApplication.timeSinceStartup + 15.0; next == null && EditorApplication.timeSinceStartup < until;)
            {
                if (shooter == null || shooter.IsDying) break;
                foreach (Projectile p in Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                    if (p != null && !known.Contains(p) && p.owner != null && p.owner.GetComponentInParent<EnemyBrain>() == shooter) { next = p; break; }
                if (next == null) yield return null;
            }
            if (next == null) { Check(G + ":k01_sonrakiAtisDonmedi", false, "15 sn icinde aticinin yeni mermisi gorulmedi (sonuc yok)"); yield break; }
            Projectile watched = next;
            yield return Until(() => watched == null || watched.IsDeflected, 0.4);
            Check(G + ":k01_sonrakiAtisDonmedi", OnseziSystem.PreDeflects == pd0 && (watched == null || !watched.IsDeflected),
                "onceden saptirma " + (OnseziSystem.PreDeflects - pd0) + ", mermi " + (watched == null ? "yok oldu" : watched.IsDeflected ? "geri dondu" : "dusman mermisi"));
        }
        finally
        {
            if (shooter != null && !shooter.IsDying) shooter.TakeDamage(100000f);
            gateF.SetValue(null, gate0);
            cuts.Clear();
            cuts.AddRange(cuts0);
            chargeF.SetValue(null, charge0);
            untilF.SetValue(null, until0);
            OnseziSystem.Override = override0;
            if (TempoManager.Instance != null) TempoManager.Instance.SetTempoImmediate(tempo0, true);
            keepAlive = keep0;
        }
        yield return Seconds(0.3);
    }

    // ================================================================ 3) Nabiz: iptal edilen Vurgu (K17), Ters Nabiz parlamasi (K57)

    private static IEnumerator Acik3Nabiz()
    {
        const string G = "acik3";
        PlayerCombat pc = Player();
        PulseRingController ctl = pc != null ? pc.GetComponent<PulseRingController>() : null;
        if (ctl == null || CombatCore.Facts == null) { AcikSkip(G, "oyuncu, PulseRingController ya da olgu yolu yok"); yield break; }
        FieldInfo claimF = AcikField(typeof(PulseRingController), "conflictClaim", G);
        FieldInfo demonF = AcikField(typeof(PulseRingController), "demonRing", G);
        FieldInfo stepF = AcikField(typeof(PulseRingController), "OnHeartStep", G);
        FieldInfo hudF = AcikField(typeof(OlcuNabizHUD), "instance", G);
        FieldInfo hudPulseF = AcikField(typeof(OlcuNabizHUD), "pulse", G);
        FieldInfo ringsF = AcikField(typeof(OlcuNabizHUD), "rings", G);
        Type viewT = typeof(OlcuNabizHUD).GetNestedType("RingView", BindingFlags.NonPublic);
        if (viewT == null) Check(G + ":alanYok", false, "OlcuNabizHUD.RingView");
        FieldInfo flashF = AcikField(viewT, "flashIndex", G);
        string[] claimNames = { "token", "until", "used", "stepSerial", "reservedRoot", "reservedToken", "reservedStep" };
        FieldInfo[] claimFields = claimNames.Select(n => AcikField(typeof(HumanConflictClaim), n, G)).ToArray();
        if (claimF == null || demonF == null || stepF == null || hudF == null || hudPulseF == null || ringsF == null || flashF == null || claimFields.Any(f => f == null)) yield break;

        // K17: Vurgu saldirisi hakki ayirdi, saldiri taahhutten once iptal edildi -> ayirma biter, hak tuketilmez.
        var claim = (HumanConflictClaim)claimF.GetValue(ctl);
        object[] claim0 = claimFields.Select(f => f.GetValue(claim)).ToArray();
        try
        {
            long root = CombatCore.Facts.NewRoot();
            claim.OnStepFired(PulseTokenId.Nefes, Time.time + 5f);
            bool reserved = claim.Reserve(root, Time.time);
            CombatCore.Publish(CombatFactKind.AttackCancelled, root);
            Check(G + ":k17_iptalHakkiTuketmez", reserved && !claim.HasReservation && claim.Available(Time.time),
                "ayrildi " + reserved + ", ayirma " + claim.HasReservation + ", hak " + claim.Available(Time.time));
        }
        finally
        {
            for (int i = 0; i < claimFields.Length; i++) claimFields[i].SetValue(claim, claim0[i]);
        }

        // K57: HUD parlamasi adimlanan yuvaya duser; ileri ve geri (Ters Nabiz) yonde.
        yield return Until(() => hudF.GetValue(null) is OlcuNabizHUD h && ReferenceEquals(hudPulseF.GetValue(h), ctl), 3.0);
        var hud = hudF.GetValue(null) as OlcuNabizHUD;
        if (hud == null || !ReferenceEquals(hudPulseF.GetValue(hud), ctl)) { AcikSkip(G, "Olcu-Nabiz HUD'u canli denetleyiciye baglanmadi"); yield break; }
        var ring = (PulseRing)demonF.GetValue(ctl);
        var view = ((Array)ringsF.GetValue(hud)).GetValue((int)PulseHeart.Demon);
        if (ring == null || view == null || ring.Steps.Count < 3) { AcikSkip(G, "Iblis halkasi ya da HUD halkasi yok"); yield break; }
        int head0 = ring.Head, dir0 = ring.Direction, laps0 = ring.Laps, visited0 = ring.VisitedMask;
        int[] rest0 = ring.CopyRest();
        int flash0 = (int)flashF.GetValue(view);
        try
        {
            var raise = stepF.GetValue(ctl) as Action<PulseHeart, int, PulseTokenId>;
            if (raise == null) { AcikSkip(G, "OnHeartStep'e abone yok"); yield break; }
            if (ring.Direction < 0) ring.Reverse();
            PulseStep fwd = ring.Step();
            raise(PulseHeart.Demon, ring.Head, fwd.token);
            int flashFwd = (int)flashF.GetValue(view);
            ring.Reverse();
            PulseStep back = ring.Step();
            raise(PulseHeart.Demon, ring.Head, back.token);
            int flashBack = (int)flashF.GetValue(view);
            int n = ring.Steps.Count;
            int oldFormula = ((ring.Head - 1) % n + n) % n;
            Check(G + ":k57_ileriParlama", flashFwd == fwd.slot, "yuva " + fwd.slot + ", parlama " + flashFwd);
            Check(G + ":k57_tersParlama", flashBack == back.slot && back.slot != oldFormula,
                "yuva " + back.slot + ", parlama " + flashBack + ", eski formul " + oldFormula + ", yon " + ring.Direction);
        }
        finally
        {
            ring.Restore(dir0 < 0 ? head0 + 2 : head0, rest0, visited0, laps0);
            if (dir0 < 0) ring.Reverse();
            flashF.SetValue(view, flash0);
        }
        Check(G + ":geriYuklendi", ring.Head == head0 && ring.Direction == dir0 && ring.Laps == laps0 && ring.VisitedMask == visited0,
            "bas " + ring.Head + "/" + head0 + ", yon " + ring.Direction + "/" + dir0);
    }

    // ================================================================ 4) Kosu sonu: en iyi oda, ganimet goruntusu, rapor satiri

    /// <summary>
    /// Gercek EconomyManager.EndRun (tamamlanan kosu). K31 (gec dusen ganimet) -tbKosu'da; burada tekrar edilmez.
    /// EndRun bir kez calisir: kayit ve kosu alanlari sonunda geri yuklenir. Kosu bankasi/rezervi geri yuklenmez: bu yuzden
    /// senaryonun sonunda cagrilmalidir.
    /// </summary>
    private static IEnumerator Acik4KosuSonu()
    {
        const string G = "acik4";
        EconomyManager eco = EconomyManager.Instance;
        SaveManager sm = SaveManager.Instance;
        RunManager rm = RunManager.Instance;
        if (eco == null || sm == null || sm.data == null || rm == null || rm.runInventory == null || InventoryService.Persistent == null)
        { AcikSkip(G, "Economy/Save/Run yoneticisi ya da envanter yok"); yield break; }
        if (eco.RunEndCommitted) { AcikSkip(G, "kosu zaten bitmis (bitis korumasi kapali)"); yield break; }
        FieldInfo guardF = AcikField(typeof(EconomyManager), "runDepositCommitted", G);
        if (guardF == null) yield break;

        const string item = "acik4_test_esya";
        string save0 = JsonUtility.ToJson(sm.data);
        string run0 = JsonUtility.ToJson(rm.runInventory);
        string snap0 = JsonUtility.ToJson(eco.RunLootSnapshot);
        int rooms0 = rm.roomsCleared, best0 = sm.data.bestRoomReached, runs0 = sm.data.totalRunsPlayed;
        int persist0 = InventoryService.GetCount(item);
        SavasinYankilariPanel panel = null;
        try
        {
            rm.roomsCleared = 4;
            sm.data.bestRoomReached = 0;
            InventoryService.AddToRun(item, 3);
            eco.EndRun(true, false);
            Check(G + ":enIyiOda", sm.data.bestRoomReached == 4, "temizlenen 4, tamamlandi -> " + sm.data.bestRoomReached);
            Check(G + ":kosuEnvanteriTasindi", rm.runInventory.GetCount(item) == 0 && InventoryService.GetCount(item) == persist0 + 3,
                "kosu " + rm.runInventory.GetCount(item) + ", kalici " + persist0 + " -> " + InventoryService.GetCount(item));
            Check(G + ":ganimetGoruntusu", eco.RunLootSnapshot != null && eco.RunLootSnapshot.GetCount(item) == 3,
                eco.RunLootSnapshot != null ? eco.RunLootSnapshot.GetCount(item).ToString() : "null");

            bool shown = SavasinYankilariPanel.ShowRunEnd(GameOverManager.Instance, true);
            yield return Until(() => GameObject.Find("SavasinYankilariCanvas") != null, 2.0);
            GameObject canvas = GameObject.Find("SavasinYankilariCanvas");
            string[] texts = canvas != null ? canvas.GetComponentsInChildren<TMPro.TMP_Text>(false).Select(x => x.text).ToArray() : new string[0];
            string loot = texts.FirstOrDefault(x => x.StartsWith("Ganimet:")) ?? "(Ganimet satiri yok)";
            Check(G + ":raporGanimetSatiri", shown && loot.Contains(item + " ×3"), loot);
            panel = Find<SavasinYankilariPanel>();
        }
        finally
        {
            if (panel != null) panel.Hide();
            JsonUtility.FromJsonOverwrite(save0, sm.data);
            JsonUtility.FromJsonOverwrite(run0, rm.runInventory);
            eco.ResetRunEndGuard();
            JsonUtility.FromJsonOverwrite(snap0, eco.RunLootSnapshot);
            rm.roomsCleared = rooms0;
            sm.Save();
        }
        Check(G + ":geriYuklendi", !eco.RunEndCommitted && sm.data.bestRoomReached == best0 && sm.data.totalRunsPlayed == runs0
            && InventoryService.GetCount(item) == persist0 && rm.runInventory.GetCount(item) == 0 && rm.roomsCleared == rooms0,
            "en iyi " + sm.data.bestRoomReached + "/" + best0 + ", kosu " + sm.data.totalRunsPlayed + "/" + runs0);
    }

    // ================================================================ 5) Diyalog: Esc ile yarida kapatma (K36), romantik secenek (K37)

    private static IEnumerator Acik5Diyalog()
    {
        const string G = "acik5";
        IliskiSaveState all = IliskiService.Data;
        if (all == null || ModalUIManager.Instance == null || NpcDialoguePanel.IsOpen || ModalUIManager.HasOpenModal || !AstralSliceInputRig.Ready)
        { AcikSkip(G, "iliski verisi, pencere yoneticisi ya da girdi yok; ya da baska pencere acik"); yield break; }
        DialogueBook book = IliskiService.Book(NpcIds.Elyra);
        const string guven = "altin:guven", kal = "altin:romantizm-kal";
        if (book == null || book.Scene(guven) == null || book.Scene(kal) == null) { AcikSkip(G, "Elyra kitabinda " + guven + " / " + kal + " yok"); yield break; }

        string json0 = JsonUtility.ToJson(all);
        try
        {
            NpcBondState s = all.Get(NpcIds.Elyra);
            int day = IliskiService.DayIndex;

            // K36: secim yapildi, panel Esc ile kapandi -> sahne kesinlesir, yeniden acilinca tekrar oynamaz.
            s.tier = (int)BondTier.Tanidik;
            s.grudge = "";
            s.lastDailyDay = day; // gundelik bag artisi olcumu bozmasin
            s.seen.Remove(guven);
            s.pending.Remove(guven);
            s.pending.Add(guven); // NextPending en yeni altin kaydi once verir
            int bond0 = s.bond;
            bool opened = NpcDialoguePanel.Open(NpcIds.Elyra);
            if (!opened || NpcDialoguePanel.Current == null || NpcDialoguePanel.Current.SceneId != guven)
            { AcikSkip(G, "konusma " + guven + " ile acilmadi (" + (NpcDialoguePanel.Current != null ? NpcDialoguePanel.Current.SceneId : "kapali") + ")"); NpcDialoguePanel.Close(); yield break; }
            for (int i = 0; i < 30 && NpcDialoguePanel.Current != null && NpcDialoguePanel.Current.Current != null && !NpcDialoguePanel.Current.Current.IsChoice; i++)
                NpcDialoguePanel.Next();
            DialogueStep step = NpcDialoguePanel.Current != null ? NpcDialoguePanel.Current.Current : null;
            int pick = step != null && step.IsChoice ? step.choices.FindIndex(c => c.effects.Contains("bag+3")) : -1;
            if (pick < 0) { AcikSkip(G, "secenek adimina ulasilamadi"); NpcDialoguePanel.Close(); yield break; }
            NpcDialoguePanel.Choose(pick);
            int bondChosen = s.bond;
            Check(G + ":k36_secimdenSonraAcik", NpcDialoguePanel.IsOpen && bondChosen > bond0, "bag " + bond0 + " -> " + bondChosen + ", acik " + NpcDialoguePanel.IsOpen);

            AstralSliceInputRig.Tap(Key.Escape);
            yield return Until(() => !NpcDialoguePanel.IsOpen, 2.0);
            bool escClosed = !NpcDialoguePanel.IsOpen;
            if (!escClosed) NpcDialoguePanel.Close();
            Check(G + ":k36_escKapatti", escClosed);
            Check(G + ":k36_sahneKesinlesti", s.seen.Contains(guven) && !s.pending.Contains(guven),
                "gorulen " + s.seen.Contains(guven) + ", bekleyen " + s.pending.Contains(guven) + ", kademe " + (BondTier)s.tier);
            int bondClosed = s.bond;
            int closedAt = Time.frameCount;
            yield return Until(() => Time.frameCount > closedAt, 1.0);

            bool reopened = NpcDialoguePanel.Open(NpcIds.Elyra);
            string again = NpcDialoguePanel.Current != null ? NpcDialoguePanel.Current.SceneId : "(acilmadi)";
            Check(G + ":k36_tekrarOynamadi", reopened && again != guven && s.bond == bondClosed, "sahne '" + again + "', bag " + bondClosed + " -> " + s.bond);
            NpcDialoguePanel.Close();
            closedAt = Time.frameCount;
            yield return Until(() => Time.frameCount > closedAt, 1.0);

            // K37: romantizm baska adayla suruyorsa romantik secenek gizlenir; kontrol: romantizm bosken gorunur.
            bool bookHasRomantic = book.Scene(kal).steps.Any(x => x.IsChoice && x.choices.Any(c => c.Romantic));
            s.tier = (int)BondTier.Guven;
            all.romance = NpcIds.Lilith;
            all.flags.Remove("romantizm-bitti:" + NpcIds.Elyra);
            s.seen.Remove(kal);
            s.pending.Remove(kal);
            s.pending.Add(kal);
            for (int pass = 0; pass < 2; pass++)
            {
                bool control = pass == 1;
                if (control) all.romance = "";
                bool ok = NpcDialoguePanel.Open(NpcIds.Elyra);
                if (!ok || NpcDialoguePanel.Current == null || NpcDialoguePanel.Current.SceneId != kal)
                { Check(G + (control ? ":k37_kontrolRomantikGorunur" : ":k37_romantikGizli"), false, "sahne acilmadi: " + (NpcDialoguePanel.Current != null ? NpcDialoguePanel.Current.SceneId : "kapali")); NpcDialoguePanel.Close(); break; }
                for (int i = 0; i < 30 && NpcDialoguePanel.Current != null && NpcDialoguePanel.Current.Current != null && !NpcDialoguePanel.Current.Current.IsChoice; i++)
                    NpcDialoguePanel.Next();
                DialogueStep ch = NpcDialoguePanel.Current != null ? NpcDialoguePanel.Current.Current : null;
                bool atChoice = ch != null && ch.IsChoice;
                bool romanticShown = atChoice && ch.choices.Any(c => c.Romantic);
                NpcDialoguePanel panelGo = Object.FindAnyObjectByType<NpcDialoguePanel>();
                bool labelShown = panelGo != null && panelGo.GetComponentsInChildren<TMPro.TMP_Text>(false).Any(t => t.text.Contains("— romantik"));
                string labels = atChoice ? string.Join(" | ", ch.choices.Select(c => c.text)) : "secenek yok";
                if (!control)
                    Check(G + ":k37_romantikGizli", bookHasRomantic && atChoice && ch.choices.Count > 0 && !romanticShown && !labelShown, labels);
                else
                    Check(G + ":k37_kontrolRomantikGorunur", atChoice && romanticShown && labelShown, labels);
                NpcDialoguePanel.Close(); // secimsiz kapatma: sahne beklemede kalir
                closedAt = Time.frameCount;
                yield return Until(() => Time.frameCount > closedAt, 1.0);
            }
        }
        finally
        {
            if (NpcDialoguePanel.IsOpen) NpcDialoguePanel.Close();
            JsonUtility.FromJsonOverwrite(json0, all);
            IliskiService.Save();
            IliskiService.NotifyChanged();
        }
        Check(G + ":geriYuklendi", JsonUtility.ToJson(all) == json0 && !NpcDialoguePanel.IsOpen && !ModalUIManager.HasOpenModal);
    }

    // ================================================================ 6) Yoldas: birlikte oldurme ve "bu benimdi" sirasi

    private static IEnumerator Acik6Yoldas()
    {
        const string G = "acik6";
        PlayerCombat pc = Player();
        CompanionField field = CompanionField.Current;
        IliskiSaveState all = IliskiService.Data;
        if (pc == null || field == null || all == null) { AcikSkip(G, "oyuncu, CompanionField ya da iliski verisi yok"); yield break; }
        FieldInfo agentF = AcikField(typeof(CompanionField), "agent", G);
        FieldInfo barkF = AcikField(typeof(CompanionAgent), "lastBarkAt", G);
        if (agentF == null || barkF == null) yield break;
        CompanionAgent existing = field.Agent;
        if (existing != null && existing.id != NpcIds.Elyra) { AcikSkip(G, "sahnede baska yoldas var: " + existing.id); yield break; }

        string json0 = JsonUtility.ToJson(all);
        var events0 = new List<string>(CompanionField.Events);
        var barks0 = new List<string>(CompanionField.Barks);
        int together0 = IliskiService.Run.killsTogetherThisRoom;
        CompanionAgent agent = existing;
        bool spawned = false;
        var dummies = new List<EnemyBase>();
        try
        {
            if (agent == null)
            {
                agent = CompanionAgent.Spawn(NpcIds.Elyra, field, pc.transform.position + new Vector3(-1.5f, -0.8f, 0f));
                agentF.SetValue(field, agent);
                spawned = true;
            }
            yield return Until(() => agent != null && agent.Standing, 2.0);
            if (agent == null || !agent.Standing) { AcikSkip(G, "Elyra ayakta degil"); yield break; }
            agent.Hold(30f);
            IliskiService.Run.killsTogetherThisRoom = 0;
            Vector2 p = pc.transform.position;
            foreach (Vector2 off in new[] { new Vector2(3f, 1.5f), new Vector2(3f, -1.5f), new Vector2(4.5f, 1.5f), new Vector2(4.5f, -1.5f) })
                dummies.Add(SpawnDummy(p + off));
            yield return Until(() => dummies.All(d => d != null && EnemyBase.ActiveEnemies.Contains(d)), 1.5);
            if (dummies.Any(d => d == null)) { AcikSkip(G, "kuklalar dogmadi"); yield break; }

            int Together() => CompanionField.Events.Count(x => x == "birlikte:" + NpcIds.Elyra);
            int Stolen() => CompanionField.Barks.Count(x => x.StartsWith(NpcIds.Elyra + ":bu-benimdi:"));
            EnemyDamagePayload FromPlayer(float dmg) => new EnemyDamagePayload { healthDamage = dmg, damageSource = EnemyDamageSource.PlayerAttack, instigator = pc.gameObject };
            EnemyDamagePayload FromCompanion(float dmg) => new EnemyDamagePayload { healthDamage = dmg, damageSource = EnemyDamageSource.Unknown, instigator = agent.gameObject };

            // a) Yoldas vurdu, oyuncunun oldurucu darbesi: birlikte + "bu benimdi" (olum olayi darbe olayindan once gelse de).
            barkF.SetValue(agent, -100f);
            int t0 = Together(), b0 = Stolen();
            field.NoteCompanionHit(dummies[0]);
            dummies[0].TakeDamage(FromPlayer(100000f));
            yield return Until(() => Together() > t0 && Stolen() > b0, 1.0);
            Check(G + ":birlikteVeCalinti", Together() == t0 + 1 && Stolen() == b0 + 1, "birlikte +" + (Together() - t0) + ", bu-benimdi +" + (Stolen() - b0));

            // b) Yalniz oyuncu: birlikte sayilmaz.
            t0 = Together();
            dummies[1].TakeDamage(FromPlayer(100000f));
            yield return Seconds(0.3);
            Check(G + ":yalnizOyuncuSayilmaz", Together() == t0, "birlikte +" + (Together() - t0));

            // c) Yalniz yoldas: birlikte sayilmaz.
            t0 = Together();
            field.NoteCompanionHit(dummies[2]);
            dummies[2].TakeDamage(FromCompanion(100000f));
            yield return Seconds(0.3);
            Check(G + ":yalnizYoldasSayilmaz", Together() == t0, "birlikte +" + (Together() - t0));

            // d) Oyuncu once vurdu, yoldas bitirdi: birlikte, calinti yok.
            dummies[3].TakeDamage(FromPlayer(1f));
            yield return Seconds(0.15);
            barkF.SetValue(agent, -100f);
            t0 = Together();
            b0 = Stolen();
            field.NoteCompanionHit(dummies[3]);
            dummies[3].TakeDamage(FromCompanion(100000f));
            yield return Until(() => Together() > t0, 1.0);
            yield return Seconds(0.1);
            Check(G + ":yoldasBitirdiCalintiYok", Together() == t0 + 1 && Stolen() == b0, "birlikte +" + (Together() - t0) + ", bu-benimdi +" + (Stolen() - b0));
        }
        finally
        {
            foreach (EnemyBase d in dummies) if (d != null && !d.IsDying) d.TakeDamage(100000f);
            if (spawned)
            {
                agentF.SetValue(field, null);
                if (agent != null) Object.Destroy(agent.gameObject);
            }
            CompanionField.Events.Clear();
            CompanionField.Events.AddRange(events0);
            CompanionField.Barks.Clear();
            CompanionField.Barks.AddRange(barks0);
            IliskiService.Run.killsTogetherThisRoom = together0;
            JsonUtility.FromJsonOverwrite(json0, all);
            IliskiService.Save();
        }
        yield return Seconds(0.2);
        Check(G + ":geriYuklendi", field.Agent == existing && JsonUtility.ToJson(all) == json0, "yoldas " + (field.Agent != null ? field.Agent.id : "yok"));
    }

    // ================================================================ 7) Ayarlar: sekme sifirlama (K55) ve tus atama (K56)

    private sealed class AcikPref
    {
        public string key;
        public char kind; // i, f, s
        public bool had;
        public int i;
        public float f;
        public string s;
    }

    private static IEnumerator Acik7Ayarlar()
    {
        const string G = "acik7";
        if (!AstralSliceInputRig.Ready || ModalUIManager.Instance == null || ModalUIManager.HasOpenModal || EscapeRouter.HasOpenPanel)
        { AcikSkip(G, "girdi yok ya da baska pencere acik"); yield break; }

        // PlayerPrefs anahtarlari: adlar kaynaktaki ozel sabitlerden (yanlis ad = basarisiz denetim).
        Type ts = typeof(TempoSettings);
        var keys = new List<(string key, char kind)>();
        bool missing = false;
        void Add(Type t, string constName, char kind, string suffix = "")
        {
            string k = AcikConst(t, constName, G);
            if (k == null) { missing = true; return; }
            keys.Add((k + suffix, kind));
        }
        foreach (string n in new[] { "KeyVolume", "KeySfx", "KeyMusic", "KeyShake", "KeyFlash", "KeyNeon", "KeyHitStop", "KeyCinematic" }) Add(ts, n, 'f');
        foreach (string n in new[] { "KeyFullscreen", "KeyWindowMode", "KeyResW", "KeyResH", "KeyVSync", "KeyFps", "KeyQuality", "KeyMuteBg", "KeyDamageNumbers",
                     "KeyAimAssist", "KeyCombatText", "KeyCalloutMode", "KeyConfine", "KeyPauseFocus", "KeyShowRanges", "KeyOnsezi", "KeyDonanSaniye" }) Add(ts, n, 'i');
        foreach (AudioGroup g in Enum.GetValues(typeof(AudioGroup))) Add(ts, "KeyGroupPrefix", 'f', g.ToString());
        Add(typeof(TempoKeybinds), "KeyOverrides", 's');
        foreach (TempoKeybinds.ExtraKey k in Enum.GetValues(typeof(TempoKeybinds.ExtraKey))) Add(typeof(TempoKeybinds), "KeyExtraPrefix", 'i', k.ToString());
        Add(typeof(IsoStage), "PrefsKey", 'i');
        FieldInfo tabsF = AcikField(typeof(TempoSettingsPanel), "tabButtons", G);
        FieldInfo waitF = AcikField(typeof(TempoSettingsPanel), "waitingExtra", G);
        FieldInfo slotsF = AcikField(typeof(TempoSettingsPanel), "bindSlots", G);
        FieldInfo warnF = AcikField(typeof(TempoSettingsPanel), "bindWarning", G);
        if (missing || tabsF == null || waitF == null || slotsF == null || warnF == null) yield break;

        string resWKey = keys.First(k => k.key == AcikConst(ts, "KeyResW", G)).key;
        string resHKey = keys.First(k => k.key == AcikConst(ts, "KeyResH", G)).key;
        string shakeKey = AcikConst(ts, "KeyShake", G), volKey = AcikConst(ts, "KeyVolume", G);
        string statsKey = AcikConst(typeof(TempoKeybinds), "KeyExtraPrefix", G) + TempoKeybinds.ExtraKey.Stats;

        var prefs0 = keys.Select(k => new AcikPref
        {
            key = k.key, kind = k.kind, had = PlayerPrefs.HasKey(k.key),
            i = k.kind == 'i' ? PlayerPrefs.GetInt(k.key) : 0,
            f = k.kind == 'f' ? PlayerPrefs.GetFloat(k.key) : 0f,
            s = k.kind == 's' ? PlayerPrefs.GetString(k.key) : null
        }).ToList();
        int quality0 = QualitySettings.GetQualityLevel(), vsync0 = QualitySettings.vSyncCount, fps0 = Application.targetFrameRate;
        float listener0 = AudioListener.volume;
        CursorLockMode cursor0 = Cursor.lockState;
        bool iso0 = IsoStage.Enabled;

        GameObject canvasGo = null;
        bool modal = false;
        const string modalId = "acik7_ayarlar";
        TempoSettingsPanel panel = null;
        try
        {
            canvasGo = new GameObject("Acik7Canvas", typeof(RectTransform));
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            // Gercek kullanimdaki gibi pencere tutulur: oyun girdisi (E/Esc) arkadaki oyuna gitmez.
            modal = ModalUIManager.Instance.TryOpenModal(modalId, canvasGo);
            if (!modal) { AcikSkip(G, "pencere tutulamadi"); yield break; }
            panel = TempoSettingsPanel.Open(canvas);
            if (panel == null) { AcikSkip(G, "Ayarlar paneli acilmadi"); yield break; }
            yield return Until(() => panel.GetComponentsInChildren<Button>(true).Any(b => b.name == "Varsayılana döndürButton"), 1.0);
            Button reset = panel.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "Varsayılana döndürButton");
            var tabs = (System.Collections.IDictionary)tabsF.GetValue(panel);
            Button Tab(string name) { foreach (System.Collections.DictionaryEntry e in tabs) if (e.Key.ToString() == name) return e.Value as Button; return null; }
            if (reset == null || Tab("Goruntu") == null || Tab("Ses") == null || Tab("Oynanis") == null || Tab("Kontroller") == null)
            { AcikSkip(G, "sekme ya da 'Varsayılana döndür' dugmesi bulunamadi"); yield break; }

            // Her sekmede varsayilan olmayan deger.
            void Dirty()
            {
                TempoSettings.WindowMode = TempoSettings.WindowModeOption.Pencere;
                PlayerPrefs.SetInt(resWKey, 800);
                PlayerPrefs.SetInt(resHKey, 600);
                TempoSettings.QualityLevel = 0;
                TempoSettings.MasterVolume = 0.31f;
                TempoSettings.ScreenShake = 0.27f;
                IsoStage.Enabled = false;
                TempoKeybinds.SetExtra(TempoKeybinds.ExtraKey.Stats, Key.J);
            }
            bool DisplayDirty() => TempoSettings.WindowMode == TempoSettings.WindowModeOption.Pencere && PlayerPrefs.GetInt(resWKey) == 800;
            bool AudioDirty() => PlayerPrefs.HasKey(volKey);
            bool GameplayDirty() => PlayerPrefs.HasKey(shakeKey) && !IsoStage.Enabled;
            bool ControlsDirty() => TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats) == Key.J;
            string State() => "goruntu " + DisplayDirty() + ", ses " + AudioDirty() + ", oynanis " + GameplayDirty() + ", kontroller " + ControlsDirty();

            Dirty();
            Tab("Ses").onClick.Invoke();
            reset.onClick.Invoke();
            Check(G + ":sesSekmesiYalniz", !AudioDirty() && DisplayDirty() && GameplayDirty() && ControlsDirty() && Mathf.Approximately(AudioListener.volume, TempoSettings.MasterVolume), State());

            Dirty();
            Tab("Goruntu").onClick.Invoke();
            reset.onClick.Invoke();
            Vector2Int def = TempoSettings.DefaultResolution;
            int qDef = Mathf.Clamp(TempoSettings.DefaultQualityLevel, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            bool displayReset = TempoSettings.WindowMode == TempoSettings.DefaultWindowMode && PlayerPrefs.GetInt(resWKey) == def.x && PlayerPrefs.GetInt(resHKey) == def.y
                && QualitySettings.GetQualityLevel() == qDef;
            Check(G + ":k55_goruntuVarsayilan", displayReset,
                "kip " + TempoSettings.WindowMode + ", cozunurluk " + PlayerPrefs.GetInt(resWKey) + "x" + PlayerPrefs.GetInt(resHKey) + " (beklenen " + def.x + "x" + def.y + "), kalite " + QualitySettings.GetQualityLevel() + "/" + qDef);
            Check(G + ":goruntuSekmesiYalniz", AudioDirty() && GameplayDirty() && ControlsDirty(), State());
            report["acik7:ekran"] = "Screen.SetResolution editorde calismaz (ApplyDisplay #if !UNITY_EDITOR): yalniz kayit degerleri olculdu; gercek pencere kipi/cozunurluk build'de elle bakilmali.";

            Dirty();
            Tab("Oynanis").onClick.Invoke();
            reset.onClick.Invoke();
            Check(G + ":oynanisSekmesiYalniz", !PlayerPrefs.HasKey(shakeKey) && IsoStage.Enabled && AudioDirty() && DisplayDirty() && ControlsDirty(), State());

            Dirty();
            Tab("Kontroller").onClick.Invoke();
            reset.onClick.Invoke();
            Check(G + ":kontrollerSekmesiYalniz", !PlayerPrefs.HasKey(statsKey) && TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats) == Key.I
                && AudioDirty() && DisplayDirty() && GameplayDirty(), State());

            // K56: Istatistikler satiri. Baska eylemin tusu reddedilir; Esc atamayi iptal eder (panel acik kalir); sabit TAB
            // reddedilir; bos tus kabul edilir. Satirlar ShowTab'da yeniden kurulur (eskisi kare sonunda yok olur).
            string statsLabel = TempoKeybinds.ExtraLabel(TempoKeybinds.ExtraKey.Stats);
            Button StatsButton()
            {
                var rows = panel.GetComponentsInChildren<RectTransform>(true).Where(t => t.name == statsLabel).ToList();
                return rows.Count == 1 ? rows[0].GetComponentInChildren<Button>(true) : null;
            }
            bool Waiting() => waitF.GetValue(panel) != null;
            yield return Until(() => StatsButton() != null, 1.0);
            Key interact = TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Interact);
            Button sb = StatsButton();
            if (sb == null) { AcikSkip(G, "Istatistikler satiri bulunamadi"); yield break; }
            sb.onClick.Invoke();
            bool waited = Waiting();
            AstralSliceInputRig.Tap(interact);
            yield return Until(() => !Waiting(), 2.0);
            string warn = warnF.GetValue(panel) as string ?? "";
            Check(G + ":k56_cakisanTusReddedildi", waited && !Waiting() && TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats) == Key.I && warn.Contains("zaten"),
                "bekledi " + waited + ", atama " + TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats) + ", uyari '" + warn + "'");

            yield return Until(() => StatsButton() != null, 1.0);
            sb = StatsButton();
            if (sb != null) sb.onClick.Invoke();
            waited = Waiting();
            AstralSliceInputRig.Tap(Key.Escape);
            yield return Until(() => !Waiting(), 2.0);
            yield return Seconds(0.15);
            Check(G + ":k56_escAtamayiIptalEder", waited && !Waiting() && panel.gameObject.activeSelf && TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats) == Key.I,
                "bekledi " + waited + ", panel " + (panel.gameObject.activeSelf ? "acik" : "KAPANDI") + ", atama " + TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats));

            // TAB gercek basilmaz (Beceri agaci acilir); panelin canli cakisma listesi uzerinden.
            var slots = (List<TempoKeybindRules.Slot>)slotsF.GetValue(panel);
            bool tabHit = TempoKeybindRules.TryFindConflict(slots, "extra:" + TempoKeybinds.ExtraKey.Stats, TempoKeybinds.KeyPath(Key.Tab), out TempoKeybindRules.Slot hit);
            Check(G + ":k56_tabSabit", tabHit && hit.reserved && TempoKeybindRules.ConflictText("TAB", hit).Contains("sabit"), tabHit ? hit.label : "cakisma yok");

            Key free = new[] { Key.J, Key.L, Key.O, Key.U, Key.Y, Key.H, Key.N, Key.M }
                .FirstOrDefault(k => !TempoKeybindRules.TryFindConflict(slots, "extra:" + TempoKeybinds.ExtraKey.Stats, TempoKeybinds.KeyPath(k), out _));
            yield return Until(() => StatsButton() != null, 1.0);
            sb = StatsButton();
            if (sb != null) sb.onClick.Invoke();
            waited = Waiting();
            AstralSliceInputRig.Tap(free);
            yield return Until(() => !Waiting(), 2.0);
            Check(G + ":k56_bosTusKabul", free != Key.None && waited && TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats) == free && string.IsNullOrEmpty(warnF.GetValue(panel) as string),
                "tus " + free + ", atama " + TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Stats));
        }
        finally
        {
            if (panel != null && panel.gameObject.activeSelf) panel.Close();
            if (modal) ModalUIManager.Release(modalId);
            if (canvasGo != null) Object.Destroy(canvasGo);
            IsoStage.Enabled = iso0;
            foreach (AcikPref p in prefs0)
            {
                if (!p.had) { PlayerPrefs.DeleteKey(p.key); continue; }
                if (p.kind == 'i') PlayerPrefs.SetInt(p.key, p.i);
                else if (p.kind == 'f') PlayerPrefs.SetFloat(p.key, p.f);
                else PlayerPrefs.SetString(p.key, p.s);
            }
            PlayerPrefs.Save();
            QualitySettings.SetQualityLevel(quality0, true);
            QualitySettings.vSyncCount = vsync0;
            Application.targetFrameRate = fps0;
            AudioListener.volume = listener0;
            Cursor.lockState = cursor0;
            TempoKeybinds.LoadOverrides(TempoKeybinds.Actions);
        }
        yield return Seconds(0.1);
        bool same = prefs0.All(p => PlayerPrefs.HasKey(p.key) == p.had && (!p.had
            || (p.kind == 'i' ? PlayerPrefs.GetInt(p.key) == p.i : p.kind == 'f' ? PlayerPrefs.GetFloat(p.key) == p.f : PlayerPrefs.GetString(p.key) == p.s)));
        Check(G + ":geriYuklendi", same && QualitySettings.GetQualityLevel() == quality0 && QualitySettings.vSyncCount == vsync0 && Application.targetFrameRate == fps0
            && IsoStage.Enabled == iso0 && !ModalUIManager.HasOpenModal, prefs0.Count + " anahtar");
    }

    // ================================================================ 8) TempoPedia alistirmasi: baska dusmanin olgusu sayilmaz

    private static IEnumerator Acik8Pedia()
    {
        const string G = "acik8";
        PlayerCombat pc = Player();
        if (pc == null || !TempoPediaBook.InHub || TempoPediaTrials.Active) { AcikSkip(G, "Hub'da oyuncu yok ya da alistirma suruyor"); yield break; }
        FieldInfo countedF = AcikField(typeof(TempoPediaBook), "Counted", G);
        if (countedF == null) yield break;
        PediaTrial trial = TempoPediaCatalog.Trials.FirstOrDefault(t => t.id == TempoPediaCatalog.TrialParry);
        if (trial == null || trial.target < 2 || !PediaRules.TrialAvailable(trial, TempoPediaBook.State)) { AcikSkip(G, "Parry alistirmasi yok ya da acik degil"); yield break; }

        string pedia0 = JsonUtility.ToJson(TempoPediaBook.State);
        EnemyBase other = null;
        try
        {
            if (!TempoPediaTrials.Begin(trial)) { AcikSkip(G, "alistirma baslamadi"); yield break; }
            yield return Until(() => TempoPediaTrials.CurrentEcho != null, 3.0);
            EnemyBase echo = TempoPediaTrials.CurrentEcho;
            other = SpawnDummy((Vector2)pc.transform.position + new Vector2(-3f, 0f));
            yield return Until(() => other != null && EnemyBase.ActiveEnemies.Contains(other), 1.5);
            if (echo == null || other == null) { AcikSkip(G, "yanki ya da ikinci dusman yok"); yield break; }
            var counted = countedF.GetValue(null) as Action<string, CombatFact>;
            if (counted == null) { AcikSkip(G, "Counted olayina abone yok"); yield break; }

            int p0 = TempoPediaTrials.Progress;
            counted(trial.counter, new CombatFact { kind = CombatFactKind.Parry, enemyId = ThreatBridge.EntityId(other) });
            Check(G + ":baskaDusmanSayilmaz", TempoPediaTrials.Progress == p0, "ilerleme " + p0 + " -> " + TempoPediaTrials.Progress);
            counted(trial.counter, new CombatFact { kind = CombatFactKind.Parry, enemyId = ThreatBridge.EntityId(echo) });
            Check(G + ":kendiYankisiSayilir", TempoPediaTrials.Progress == p0 + 1, "ilerleme " + p0 + " -> " + TempoPediaTrials.Progress);
        }
        finally
        {
            TempoPediaTrials.Cancel();
            if (other != null) Object.Destroy(other.gameObject); // oldurulmez: Hub'da defter olum sayaci yazardi
            if (JsonUtility.ToJson(TempoPediaBook.State) != pedia0)
            {
                JsonUtility.FromJsonOverwrite(pedia0, TempoPediaBook.State);
                if (SaveManager.Instance != null) SaveManager.Instance.Save();
            }
        }
        yield return Seconds(0.3);
        Check(G + ":geriYuklendi", !TempoPediaTrials.Active && JsonUtility.ToJson(TempoPediaBook.State) == pedia0);
    }
}
