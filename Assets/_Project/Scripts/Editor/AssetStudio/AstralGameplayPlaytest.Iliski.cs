using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// 3C iliski / NPC / yoldas (-tbIliski; Docs/design/iliski-sistemi.md, yazi-masasi-2 §1-§2): Hub'da Ebe, Silahtar, Ayaz ve
/// Egitim Alani; etkilesim alanlari istasyonlarla cakismaz; E ile konusma, tanisma kademesi, gunluk bag ve tekrar etmeyen
/// satir; Ebe'nin gun esikleri ve yorgunlugu; Egitim'de form ilerlemesi, "Sozunu kestin" kirginligi ve sekiz temiz
/// formla barisma; Demirci bonusu; kosuda kapi karti ve cagri, carpisma modeliyle koruma ani, darbe, "senin icin dustu",
/// yara suresi, Lilith'in Duraksama'si ve Hold emri, Ozan'in Son nota'si; olum ve Ebe'nin yeniden dogus satiri.
/// Kararlar (2026-12-08): K42 romantik ayrilik sayaci ve eski kayit gocu (5b, kaydin kopyasinda), K43 yoldasin odada
/// bulunma kaydi ve Ozan'in son boss odasi kosulu, K43.2 ilk gorev sonunun kaliciligi (8b, kaydin kopyasinda).
/// Olay anindaki durum dinleyicide yazilir. Tehditler deftere test tarafindan acilir (dusman zamanlamasi olculmez).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static readonly List<string> ilkDowned = new List<string>();
    private static int ilkExecutions;
    private static int ilkExecutionTarget;

    private static IEnumerator IliskiScenario()
    {
        report["schema"] = "tb.iliski-3c/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null, 60);
        if (Player() == null || SaveManager.Instance == null)
        {
            Check("oyunAcildi", false);
            yield break;
        }
        keepAlive = true;
        string saveDir = (string)typeof(SaveManager).GetProperty("SaveDirectory", Hidden).GetValue(SaveManager.Instance);
        Check("kayitKlasoruAyri", IsSafeName(Path.GetFileName(saveDir)), Path.GetFileName(saveDir));
        if (!IsSafeName(Path.GetFileName(saveDir))) yield break;
        foreach (string f in Directory.GetFiles(saveDir, "save*")) File.Delete(f);
        SaveManager.Instance.Load();
        CompanionField.Events.Clear();
        CompanionField.Barks.Clear();

        // 1) Temiz kayitla Hub: Ebe, Silahtar, Ayaz ve Egitim Alani var; yoldaslar ve Ozan henuz yok.
        Debug.Log("[Iliski] 1) Hub"); report["adim"] = "1) Hub";
        SceneManager.LoadScene("Hub");
        yield return Until(() => Find<HubManager>() != null && Object.FindAnyObjectByType<PlayerController>() != null, 15);
        yield return Seconds(1.0);
        if (!AstralGameplayLook.Wanted) yield return F8();
        yield return Seconds(1.5);
        IliskiSaveState all = IliskiService.Data;
        Check("iliskiKaydi", all != null);
        if (all == null) yield break;
        foreach (string id in NpcIds.HubOnly) Check("hubNpc:" + id, HubNpc.Find(id) != null);
        foreach (string id in NpcIds.Companions) Check("yokHenuz:" + id, HubNpc.Find(id) == null);
        HubInteractable ring = Object.FindObjectsByType<HubInteractable>(FindObjectsSortMode.None)
            .FirstOrDefault(h => h.interactionType == HubInteractable.InteractionType.OpenTraining);
        Check("egitimAlani", ring != null);
        CheckOverlaps();
        HubNpc ebe = HubNpc.Find(NpcIds.Ebe);
        HubInteractable kursu = Object.FindObjectsByType<HubInteractable>(FindObjectsSortMode.None)
            .FirstOrDefault(h => h.interactionType == HubInteractable.InteractionType.OpenTempoPedia);
        if (ebe != null && kursu != null)
            Check("ebeKursuYaninda", Vector2.Distance(ebe.transform.position, kursu.transform.position) < 5.5f,
                Vector2.Distance(ebe.transform.position, kursu.transform.position));
        if (ebe == null) yield break;
        Check("ebeIsareti", ebe.PromptLabel.Contains("!"), ebe.PromptLabel);
        Check("ebeSaci:gun1", HairOf(ebe) == NpcBody.EbeHair(0), HairOf(ebe));
        PlacePlayer((Vector2)ebe.transform.position + new Vector2(-1.2f, -0.6f));
        SnapHubCamera();
        yield return Seconds(1.0);
        Shot("iliski_1_hub");
        foreach (string id in NpcIds.HubOnly) NpcPortrait(HubNpc.Find(id), "iliski_portre_" + id);

        // 2) E ile Ebe: tanisma kademesi oynanir, kayda yazilir; sonra gunluk bag ve tekrar etmeyen satir.
        Debug.Log("[Iliski] 2) Konusma"); report["adim"] = "2) Konusma";
        PlacePlayer((Vector2)ebe.transform.position + new Vector2(0.5f, -0.3f));
        for (int i = 0; i < 6; i++) yield return null;
        AstralSliceInputRig.Tap(Key.E);
        yield return Until(() => NpcDialoguePanel.IsOpen, 3);
        Check("eIleKonusmaAcildi", NpcDialoguePanel.IsOpen);
        Check("tanismaSahnesi", NpcDialoguePanel.Current != null && NpcDialoguePanel.Current.SceneId == "altin:tanidik",
            NpcDialoguePanel.Current != null ? NpcDialoguePanel.Current.SceneId : "yok");
        yield return IliskiShotUi("iliski_2_konusma", Object.FindAnyObjectByType<NpcDialoguePanel>());
        yield return PlayConversation();
        NpcBondState ebeState = all.Get(NpcIds.Ebe);
        Check("tanidikKademesi", ebeState.Tier >= BondTier.Tanidik && NpcDialoguePanel.Last != null
            && NpcDialoguePanel.Last.TiersGained.Contains(BondTier.Tanidik), ebeState.Tier);
        SaveData disk = File.Exists(Path.Combine(saveDir, "save.json")) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(Path.Combine(saveDir, "save.json"))) : null;
        Check("kademeDiskte", disk != null && disk.iliski != null && disk.iliski.Get(NpcIds.Ebe).tier >= (int)BondTier.Tanidik);
        for (int i = 0; i < 4; i++) yield return null;
        int bond0 = ebeState.bond;
        Check("gunlukAcildi", NpcDialoguePanel.Open(NpcIds.Ebe));
        bool casual = NpcDialoguePanel.Current != null && NpcDialoguePanel.Current.IsCasual && NpcDialoguePanel.Current.DailyBondGiven;
        string line1 = ebeState.lastCasual;
        yield return PlayConversation();
        Check("gunlukBag", casual && ebeState.bond == bond0 + IliskiRules.BondDaily, bond0 + " -> " + ebeState.bond);
        for (int i = 0; i < 4; i++) yield return null;
        NpcDialoguePanel.Open(NpcIds.Ebe);
        bool second = NpcDialoguePanel.Current != null && NpcDialoguePanel.Current.IsCasual && !NpcDialoguePanel.Current.DailyBondGiven;
        yield return PlayConversation();
        Check("ayniGunBagYok", second && ebeState.bond == bond0 + IliskiRules.BondDaily, ebeState.bond);
        Check("satirTekrarEtmez", line1 != "" && ebeState.lastCasual != "" && line1 != ebeState.lastCasual, line1 + " / " + ebeState.lastCasual);

        // 3) Ebe'nin gun esikleri (1-10, 11-30, 31+) ve yorgunlugu (3 gunde 6'dan cok olum): kirilmaz, yorulur.
        Debug.Log("[Iliski] 3) Ebe"); report["adim"] = "3) Ebe";
        SaveData data = SaveManager.Instance.data;
        data.dayIndex = 11;
        IliskiService.EnterHub(all);
        IliskiService.NotifyChanged();
        yield return null;
        Check("ebeGorunum1", all.ebeLookSeen == 1 && ebeState.pending.Contains("gumus:ilk-beyaz-sac") && HairOf(ebe) == NpcBody.EbeHair(1),
            all.ebeLookSeen + ", " + string.Join(",", ebeState.pending));
        data.dayIndex = 31;
        for (int i = 0; i < 7; i++) all.deathDays.Add(30);
        IliskiService.EnterHub(all);
        IliskiService.NotifyChanged();
        yield return null;
        Check("ebeGorunum2", all.ebeLookSeen == 2 && HairOf(ebe) == NpcBody.EbeHair(2), all.ebeLookSeen);
        Check("ebeYorgun", ebeState.pending.Contains("gumus:yorgun"), string.Join(",", ebeState.pending));
        Shot("iliski_3_ebe_gun31");
        Check("ebeEgik", ebe.Body != null && ebe.Body.stoopDeg > 5f, ebe.Body != null ? ebe.Body.stoopDeg : -1f);
        NpcPortrait(ebe, "iliski_portre_ebe_gun31");

        // 4) Egitim Alani: savunma formu gecirir ve ogretir, darbe seriyi sifirlar; Heroine Pencere'de olunce Ayaz kirgin,
        //    sekiz temiz formla barisir.
        Debug.Log("[Iliski] 4) Egitim"); report["adim"] = "4) Egitim";
        HubNpc ayaz = HubNpc.Find(NpcIds.Ayaz);
        if (ring != null) PlacePlayer((Vector2)ring.transform.position + new Vector2(-0.6f, 0f));
        SnapHubCamera();
        Check("egitimBasladi", TrainingArea.Begin());
        yield return Until(() => TrainingArea.Echo != null, 3);
        Check("egitimYankisi", TrainingArea.Echo != null && TrainingArea.IsTrainingEcho(TrainingArea.Echo) && TrainingArea.Echo.EnemyData.damage == 0f);
        if (TrainingArea.Echo != null) TrainingArea.Echo.Stun(30f);
        int echoId = TrainingArea.Echo != null ? ThreatBridge.EntityId(TrainingArea.Echo) : 0;
        CombatCore.Publish(CombatFactKind.Parry, CombatCore.Facts.NewRoot(), 0f, 0, echoId, ThreatQuality.Normal, TrainingArea.Echo);
        yield return null;
        Check("formOgrenildi", all.formsLearned == 1 && TrainingArea.Session != null && TrainingArea.Session.formIndex == 1
            && all.Get(NpcIds.Ayaz).pending.Contains("gumus:ilk-form"), all.formsLearned);
        CombatCore.Publish(CombatFactKind.DamageTaken, CombatCore.Facts.NewRoot(), 1f, 0, echoId, ThreatQuality.Normal, TrainingArea.Echo);
        yield return null;
        Check("darbeSeriyiSifirlar", TrainingArea.Session != null && TrainingArea.Session.cleanStreak == 0 && TrainingArea.Session.formIndex == 1);
        yield return Seconds(1.0);
        yield return IliskiShotUi("iliski_4_egitim", Object.FindAnyObjectByType<TrainingArea>());
        TrainingArea.Toggle();
        yield return null;
        Check("egitimBirakildi", !TrainingArea.Running);
        HikayeOlaylari.Raise(HikayeOlaylari.HeroinePenceredeOldu);
        Check("ayazKirgin", all.Get(NpcIds.Ayaz).grudge == "sozunu-kestin", all.Get(NpcIds.Ayaz).grudge);
        Check("ayazEtiketi", ayaz != null && ayaz.PromptLabel.Contains("kırgın"), ayaz != null ? ayaz.PromptLabel : "yok");
        Check("egitimYeniden", TrainingArea.Begin());
        yield return Until(() => TrainingArea.Echo != null, 3);
        if (TrainingArea.Echo != null) TrainingArea.Echo.Stun(30f);
        echoId = TrainingArea.Echo != null ? ThreatBridge.EntityId(TrainingArea.Echo) : 0;
        for (int k = 0; k < IliskiRules.FormCount; k++)
            CombatCore.Publish(CombatFactKind.PerfectParry, CombatCore.Facts.NewRoot(), 0f, 0, echoId, ThreatQuality.Normal, TrainingArea.Echo);
        yield return null;
        Check("sekizForm", all.formsLearned == IliskiRules.FormCount && all.bestCleanStreak >= IliskiRules.FormCount
            && all.Get(NpcIds.Ayaz).pending.Contains("gumus:sekiz-form"), all.formsLearned + " / seri " + all.bestCleanStreak);
        Check("ayazBaristi", !all.Get(NpcIds.Ayaz).Grudging && IliskiService.Log.Contains(NpcIds.Ayaz + ":barisma"), all.Get(NpcIds.Ayaz).grudge);
        yield return Seconds(2.0);
        Check("zincirBitinceKapanir", !TrainingArea.Running);

        // 4b) Hub saldiri tusu kurali (kullanici karari 2026-12-05): Hub'da yalniz Egitim halkasinda vurur.
        Debug.Log("[Iliski] 4b) Hub saldiri"); report["adim"] = "4b) Hub saldiri";
        if (ring != null && ebe != null)
        {
            PlacePlayer((Vector2)ebe.transform.position + new Vector2(-1.2f, -0.6f));
            yield return AttackProbe("hubHalkaDisindaVurmaz", false);
            PlacePlayer(ring.transform.position);
            yield return AttackProbe("hubHalkadaVurur", true);
            PlacePlayer((Vector2)ebe.transform.position + new Vector2(-1.2f, -0.6f));
            for (int i = 0; i < 4; i++) yield return null;
            Check("hubDurumuGeriDoner", GameManager.Instance == null || GameManager.Instance.CurrentState == GameManager.GameState.Menu,
                GameManager.Instance != null ? GameManager.Instance.CurrentState.ToString() : "-");
        }
        else Check("hubHalkaDisindaVurmaz", false, "halka ya da Ebe yok");

        // 5) Demirci bonusu: Pervaz'da eli cekmek yalniz silah gelistirmeye +%5 (iliskinin tek savas gucu istisnasi).
        Debug.Log("[Iliski] 5) Demirci"); report["adim"] = "5) Demirci";
        // Ilk seviyelerde oran %100: silah seviyesi oran %100'un altina dusene dek testte yukseltilir (sonra geri konur).
        WeaponSO weapon = null;
        int weaponLevel0 = 0, testLevel = -1;
        foreach (WeaponSO w in AssetDatabase.FindAssets("t:WeaponSO").Select(g => AssetDatabase.LoadAssetAtPath<WeaponSO>(AssetDatabase.GUIDToAssetPath(g))).Where(w => w != null))
        {
            int lv0 = data.GetWeaponLevel(w.weaponName);
            for (int lv = 0; lv <= 12 && testLevel < 0; lv++)
            {
                data.SetWeaponLevel(w.weaponName, lv);
                float rate = WeaponProgressionService.BuildAttempt(w).successRate;
                if (rate > 0f && rate < 0.95f) { weapon = w; weaponLevel0 = lv0; testLevel = lv; }
            }
            if (weapon == null) data.SetWeaponLevel(w.weaponName, lv0);
            if (weapon != null) break;
        }
        if (weapon != null)
        {
            float before = WeaponProgressionService.BuildAttempt(weapon).successRate;
            Check("pervazCek", IliskiRules.ChooseDoorframe(all, true));
            float after = WeaponProgressionService.BuildAttempt(weapon).successRate;
            Check("demirciBonusu", Mathf.Abs(after - (before + IliskiRules.SmithBonus)) < 0.0001f,
                weapon.name + " seviye " + testLevel + ": " + before.ToString("F3") + " -> " + after.ToString("F3"));
            data.SetWeaponLevel(weapon.weaponName, weaponLevel0);
        }
        else Check("demirciBonusu", false, "basari orani 0-0.95 arasinda silah seviyesi yok");

        // 5b) Kararlar K42 / K43.2: kurallar ve eski kayit gocu Unity'nin kendi serilestiricisiyle, kaydin kopyasinda.
        Debug.Log("[Iliski] 5b) Kararlar (kayit)"); report["adim"] = "5b) Kararlar (kayit)";
        IliskiKararKayit(all);

        // 6) Yoldaslar Hub'da: kilit, kirgin Elyra, yarali Ozan (yatar), seviye 5 Lilith (iki cagri hakki).
        Debug.Log("[Iliski] 6) Yoldaslar"); report["adim"] = "6) Yoldaslar";
        NpcBondState elyra = all.Get(NpcIds.Elyra), lilith = all.Get(NpcIds.Lilith), ozan = all.Get(NpcIds.Ozan);
        elyra.unlocked = lilith.unlocked = ozan.unlocked = true;
        elyra.companionXp = 0f;
        lilith.companionXp = CompanionRules.LevelXp[4];
        ozan.companionXp = CompanionRules.LevelXp[4];
        IliskiRules.StartGrudge(elyra, "hep-one-atiyorsun", data.dayIndex);
        elyra.fallDays.AddRange(new[] { data.dayIndex - 1, data.dayIndex - 1 });
        ozan.injuredThroughDay = data.dayIndex + 1;
        lilith.promises.Add("lilith-bitirsin");
        IliskiService.Save();
        SceneManager.LoadScene("Hub");
        yield return Until(() => Find<HubManager>() != null && HubNpc.Find(NpcIds.Lilith) != null, 15);
        yield return Seconds(1.5);
        foreach (string id in NpcIds.Companions) Check("hubYoldas:" + id, HubNpc.Find(id) != null);
        Check("ozanYarali", HubNpc.Find(NpcIds.Ozan) != null && HubNpc.Find(NpcIds.Ozan).PromptLabel.Contains("yaralı"),
            HubNpc.Find(NpcIds.Ozan) != null ? HubNpc.Find(NpcIds.Ozan).PromptLabel : "yok");
        Check("ikiCagriHakki", CompanionRules.CallsPerRun(all) == 2);
        HubNpc elyraNpc = HubNpc.Find(NpcIds.Elyra);
        if (elyraNpc != null) PlacePlayer((Vector2)elyraNpc.transform.position + new Vector2(-1.5f, -1.0f));
        SnapHubCamera();
        yield return Seconds(1.0);
        Shot("iliski_5_hub_yoldaslar");
        foreach (string id in NpcIds.Companions) NpcPortrait(HubNpc.Find(id), "iliski_portre_" + id);
        HubNpc ozanNpc = HubNpc.Find(NpcIds.Ozan), silahtarNpc = HubNpc.Find(NpcIds.Silahtar);
        Check("ozanYaraliCoker", ozanNpc != null && ozanNpc.Body != null && ozanNpc.Body.BaseState == "Down", ozanNpc != null && ozanNpc.Body != null ? ozanNpc.Body.BaseState : "yok");
        Check("silahtarEliSerbest", silahtarNpc != null && silahtarNpc.Body != null && silahtarNpc.Body.BaseState == "IdleFree"
            && silahtarNpc.Body.pervaz != null && !silahtarNpc.Body.pervaz.activeSelf, silahtarNpc != null && silahtarNpc.Body != null ? silahtarNpc.Body.BaseState : "yok");
        NpcPortrait(silahtarNpc, "iliski_portre_silahtar_serbest");
        CheckOverlaps();

        // 7) Kosu: ilk odada yoldas yok; oda bitince kapi karti; Elyra cagrilir.
        Debug.Log("[Iliski] 7) Kosu"); report["adim"] = "7) Kosu";
        CompanionRoster.OnDowned += IliskiOnDowned;
        CombatCore.Facts.OnFact += IliskiOnFact;
        try
        {
            Find<HubManager>().StartRun();
            yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null && CompanionField.Current != null, 20);
            yield return Seconds(1.5);
            Check("yoldasAlani", CompanionField.Current != null);
            Check("kosuCagriHakki", IliskiService.Run.callsAllowed == 2 && IliskiService.Run.callsUsed == 0, IliskiService.Run.callsAllowed);
            if (CompanionField.Current == null) yield break;
            yield return Until(() => Living().Count > 0, 6);
            if (Living().Count == 0 && RunManager.Instance != null && RunManager.Instance.GetNextRoom() != null)
                yield return StartRoom(AssetDatabase.GetAssetPath(RunManager.Instance.GetNextRoom()).Substring(Rooms.Length), null);
            Check("ilkOdadaYoldasYok", CompanionRoster.All.Count == 0 && CompanionField.Current.Agent == null);
            yield return AttackProbe("hubDisindaVurur", true);
            yield return ClearRoom("ilkOda");
            yield return Until(() => CompanionField.DoorCardVisible, 8);
            Check("kapiKarti", CompanionField.DoorCardVisible);
            Check("cagrilabilir", CompanionField.Callable().SequenceEqual(new[] { NpcIds.Elyra, NpcIds.Lilith }), string.Join(",", CompanionField.Callable()));
            Check("elyraSecildi", CompanionField.CycleCall() == NpcIds.Elyra);
            yield return IliskiShotUi("iliski_6_kapi_karti", CompanionField.Current);
            int elyraBond0 = elyra.bond;
            yield return ThroughDoor("elyra");
            CompanionAgent agent = CompanionField.Current != null ? CompanionField.Current.Agent : null;
            Check("elyraGeldi", agent != null && agent.id == NpcIds.Elyra && agent.Level == 1);
            if (agent == null) yield break;
            Check("cagriHarcandi", IliskiService.Run.callsUsed == 1 && IliskiService.Run.pendingCall == "" && CompanionField.Events.Contains("cagri:elyra"));
            Check("k43:odadakiYoldas:elyra", IliskiService.Run.roomCompanion == NpcIds.Elyra, IliskiService.Run.roomCompanion);
            Check("kirginkenCagriBagYok", elyra.bond == elyraBond0, elyraBond0 + " -> " + elyra.bond); // kirginlik artisi durdurur
            Check("bossArayuzu", CompanionRoster.Active == (ICompanionTarget)agent && CompanionRoster.Find(NpcIds.Elyra) == (ICompanionTarget)agent
                && CompanionRoster.Nearest(Player().transform.position) == (ICompanionTarget)agent && agent.Targetable);
            foreach (EnemyBase e in Living()) e.Stun(30f);
            // Kok neden (2026-12-09): Elyra yalniz 11 birim icindeki rakibe atar. Dusmanlar rastgele noktada dogup hemen
            // sersemletildigi icin, hepsi menzil disinda dogan kosuda hic atis olmuyordu (yuk degil, dogus zari). Bir rakip
            // Elyra'nin yanina alinir: denetim artik dogus konumuna bagli degil. En yakin mesafe degere yazilir.
            float knifeNearest0 = -1f; // ilk gorulen en yakin rakip mesafesi (dalga gec dogabilir)
            bool knifeMoved = false;
            yield return GameSeconds(3.5f);
            // Atis animasyonun birakma anina bagli (3G) ve OYUN saatiyle ilerler. Eski bekleme gercek saatle (4 sn) sinirliydi:
            // makine yukluyken oyun saati geride kaldigi icin atis henuz gelmeden sure doluyordu (yuke duyarli sonuc).
            // Bekleme oyun saatine baglandi (en cok 8 oyun saniyesi; gercek saatle 90 sn bekci): sonuc yuke bagli degil.
            float knifeGameEnd = Time.time + 8f;
            double knifeRealEnd = EditorApplication.timeSinceStartup + 90;
            while (agent != null && agent.KnivesThrown == 0 && Time.time < knifeGameEnd && EditorApplication.timeSinceStartup < knifeRealEnd)
            {
                foreach (EnemyBase e in Living()) if (!e.IsStunned) e.Stun(30f);
                // Dalga beklerken dogabilir: ilk gorulen rakiplerin en yakini menzil (11) disindaysa Elyra'nin yanina alinir.
                EnemyBase knifeTarget = Living().OrderBy(e => Vector2.Distance(e.transform.position, agent.transform.position)).FirstOrDefault();
                if (knifeTarget != null && knifeNearest0 < 0f)
                {
                    knifeNearest0 = Vector2.Distance(knifeTarget.transform.position, agent.transform.position);
                    if (knifeNearest0 > 9f)
                    {
                        Vector3 near = agent.transform.position + new Vector3(3f, 0f, 0f);
                        knifeTarget.transform.position = new Vector3(near.x, near.y, knifeTarget.transform.position.z);
                        var krb = knifeTarget.GetComponent<Rigidbody2D>();
                        if (krb != null) { krb.position = near; krb.linearVelocity = Vector2.zero; }
                        knifeMoved = true;
                    }
                }
                Player().currentHealth = Player().maxHealth;
                yield return null;
            }
            Player().currentHealth = Player().maxHealth;
            Check("elyraBicak", agent != null && agent.KnivesThrown > 0, (agent != null ? agent.KnivesThrown : -1) + " atis; ilk gorulen en yakin rakip " + knifeNearest0.ToString("F1") + " birim, yanina alindi " + knifeMoved + ", canli " + Living().Count());
            Shot("iliski_7_elyra_savas");
            NpcPortrait(agent, "iliski_portre_elyra_savas");

            // Koruma ani: Elyra'yı kapsayan saldiri Parry'lenir -> bag, ani, "beni koru" kirginligi biter.
            EnemyBase striker = Living().FirstOrDefault();
            int elyraBond1 = elyra.bond;
            yield return AreaThreat(striker, agent.Position, 1.2f, 12f, ThreatOutcome.Parried);
            Check("korumaAni", CompanionField.Events.Contains("koruma:elyra") && IliskiRules.HasMemory(elyra, MemoryKinds.Koruma)
                && IliskiService.Run.guardsThisRun == 1, elyraBond1 + " -> " + elyra.bond);
            Check("korumaBaristirir", !elyra.Grudging && CompanionField.Events.Contains("barisma:elyra"), elyra.grudge);
            // Savunulmayan darbe yoldasa iner.
            float hp0 = agent.Health;
            yield return AreaThreat(striker, agent.Position, 1.2f, 25f, ThreatOutcome.Hit);
            Check("darbeYoldasa", agent.Health < hp0 - 24f && agent.LastStriker == striker, hp0 + " -> " + agent.Health);
            // Senin icin dustu: oyuncu ve Elyra ayni alanda, oyuncu kacti; darbe Elyra'ya.
            PlacePlayer(agent.Position + new Vector2(0.4f, 0f));
            ilkDowned.Clear();
            int day = IliskiService.DayIndex;
            yield return AreaThreat(striker, agent.Position + new Vector2(0.2f, 0f), 2.0f, 999f, ThreatOutcome.Dodged);
            Check("dustuOlayi", ilkDowned.Contains("elyra:True"), string.Join(",", ilkDowned));
            Check("seninIcinDustu", CompanionField.Events.Contains("senin-icin-dustu:elyra") && elyra.pending.Contains("altin:borc")
                && IliskiRules.HasMemory(elyra, MemoryKinds.Borc));
            Check("ilkDusus", elyra.pending.Contains("gumus:ilk-dusus"));
            Check("yaraIkiGun", elyra.injuredThroughDay == day + CompanionRules.InjuryDays(1), elyra.injuredThroughDay + " (gun " + day + ")");
            Check("ucDususKirginlik", elyra.grudge == "hep-one-atiyorsun" && CompanionField.Events.Contains("kirgin:elyra:hep-one-atiyorsun"), elyra.grudge);
            Shot("iliski_8_elyra_dustu");
            yield return GameSeconds(2.2f);
            Check("dusenCekildi", CompanionRoster.All.Count == 0 && agent == null);
            yield return ClearRoom("elyraOdasi");
            Check("dusenOdaSaymaz", !CompanionField.Events.Contains("oda:elyra"));
            // K43: oda kapaninca yoldas ayrilir ama "bu odadaydi" kaydi durur; o odada dusmus olmasi kaydi silmez.
            yield return Until(() => IliskiService.Run.activeCompanion == "", 3);
            Check("k43:odaBitinceKayitDurur:elyra", IliskiService.Run.activeCompanion == "" && IliskiService.Run.roomCompanion == NpcIds.Elyra,
                "etkin '" + IliskiService.Run.activeCompanion + "', odadaki '" + IliskiService.Run.roomCompanion + "'");

            // 8) Ikinci cagri: Lilith (Elyra yarali, Ozan yarali). Duraksama, Hold, dusus.
            Debug.Log("[Iliski] 8) Lilith"); report["adim"] = "8) Lilith";
            yield return Until(() => CompanionField.DoorCardVisible, 8);
            Check("kapiKarti2", CompanionField.DoorCardVisible && IliskiService.Run.CanCall);
            Check("yaraliCagrilmaz", CompanionField.Callable().SequenceEqual(new[] { NpcIds.Lilith }), string.Join(",", CompanionField.Callable()));
            Check("lilithSecildi", CompanionField.CycleCall() == NpcIds.Lilith);
            int lilithBond0 = lilith.bond;
            yield return ThroughDoor("lilith");
            agent = CompanionField.Current != null ? CompanionField.Current.Agent : null;
            Check("lilithGeldi", agent != null && agent.id == NpcIds.Lilith && agent.Level == CompanionRules.MaxLevel);
            if (agent == null) yield break;
            Check("cagriBitti", !IliskiService.Run.CanCall);
            Check("cagriBagi", lilith.bond == lilithBond0 + IliskiRules.BondCall, lilithBond0 + " -> " + lilith.bond);
            // K43: onceki odada cagrilan Elyra bu odada sayilmaz; bu odaya cagrilan Lilith sayilir (boss odasiysa).
            Check("k43:odadakiYoldas:lilith", IliskiService.Run.roomCompanion == NpcIds.Lilith, IliskiService.Run.roomCompanion);
            Check("k43:baskaOdadaCagrilanSayilmaz", !CompanionRules.InFinalBossRoom(IliskiService.Run, NpcIds.Elyra, true)
                && CompanionRules.InFinalBossRoom(IliskiService.Run, NpcIds.Lilith, true) && !CompanionRules.InFinalBossRoom(IliskiService.Run, NpcIds.Lilith, false));
            yield return Until(() => Living().Count(e => !(e is EnemyBoss)) >= 2, 10);
            EnemyBase target = Living().FirstOrDefault(e => !(e is EnemyBoss));
            if (target != null)
            {
                Player().currentHealth = Player().maxHealth;
                PlacePlayer((Vector2)target.transform.position + new Vector2(0.9f, 0f));
                ilkExecutions = 0;
                ilkExecutionTarget = ThreatBridge.EntityId(target);
                FieldInfo pauseTarget = typeof(CompanionAgent).GetField("pauseTarget", Hidden);
                target.Stun(4f);
                double until = EditorApplication.timeSinceStartup + 8.0;
                int finishes0 = agent.Finishes;
                while ((EnemyBase)pauseTarget.GetValue(agent) != target && agent.Finishes == finishes0 && EditorApplication.timeSinceStartup < until)
                {
                    if (target != null) PlacePlayer((Vector2)target.transform.position + new Vector2(0.9f, 0f)); // dusmanlar itmesin
                    Player().currentHealth = Player().maxHealth;
                    yield return null;
                }
                bool paused = (EnemyBase)pauseTarget.GetValue(agent) == target;
                Check("duraksamaBasladi", paused, "bitirme " + finishes0 + " -> " + agent.Finishes + ", son hedef " + (agent.LastTarget == target)
                    + ", uzaklik " + (target != null ? Vector2.Distance(Player().transform.position, target.transform.position).ToString("F2") : "-"));
                if (paused)
                {
                    Shot("iliski_9_vesa_duraksama");
                    target.TakeDamage(new EnemyDamagePayload
                    {
                        healthDamage = 1f, damageSource = EnemyDamageSource.PlayerAttack, instigator = Player().gameObject, hitDirection = Vector2.left
                    });
                    yield return Until(() => CompanionField.Events.Contains("duraksama:lilith"), 2);
                }
                Check("birlikteBitirme", CompanionField.Events.Contains("duraksama:lilith") && ilkExecutions == 1, "infaz olgusu " + ilkExecutions + " (M/K S09: oyuncunun payi tek olgu)");
                Check("lilithSozu", CompanionField.Events.Contains("soz:lilith") && !lilith.promises.Contains("lilith-bitirsin"));
            }
            else Check("duraksamaBasladi", false, "bitirilecek dusman yok");
            EnemyBase held = Living().FirstOrDefault(e => !(e is EnemyBoss));
            if (held != null)
            {
                // K34 A: yoldasin oldurmesi yoldas destekli oyuncu oduludur (tam bir dolayli oldurme; Kill olgusu ve
                // oyuncunun yapmadigi saldirinin olgulari yok). Baglilik kaydi (ortak oldurme) ayri ve degismedi.
                var allyProbe = new KillProbe(Player().gameObject);
                int allyPub0 = IndirectKillCredit.Published;
                int heldId = ThreatBridge.EntityId(held);
                string heldClass = held.CombatClass.ToString();
                bool heldFresh = !LootBehaviourTracker.IsTouched(held);
                int f0 = agent.Finishes;
                agent.Hold(2f);
                held.Stun(6f);
                yield return GameSeconds(1.5f);
                Check("holdBekletir", agent.Finishes == f0, agent.Finishes);
                yield return Until(() => agent.Finishes > f0, 5);
                Check("holdBitinceBitirir", agent.Finishes > f0, agent.Finishes);
                // Yoldasin vurusu sahiplik verir (ganimet): oldurmese de dusman oyuncunun tarafinin dokundugu dusmandir.
                bool heldHit = allyProbe.Secondary(heldId) + allyProbe.Primary(heldId) > 0;
                Check("k34:yoldasVurusuSahiplikVerir", heldHit && (held == null || !held.IsAlive || LootBehaviourTracker.IsTouched(held)),
                    "vurus " + heldHit + ", onceden dokunulmamis " + heldFresh + ", canli " + (held != null && held.IsAlive));
                // Bitirme vurusu dusmanin hasar sekillendirmesi yuzunden oldurmeyebilir (hedef sag kalir). Olcum icin hedef
                // sahipsiz hasarla 2 canin altina indirilir ve sersem tutulur: yoldasin sonraki vurusu oldurur.
                EnemyBase prey = held != null && held.IsAlive ? held
                    : Living().FirstOrDefault(e => !(e is EnemyBoss) && e.CombatClass == EnemyCombatClass.Normal);
                int preyId = ThreatBridge.EntityId(prey);
                string preyClass = prey != null ? prey.CombatClass.ToString() : "yok";
                if (prey != null)
                {
                    for (int step = 0; step < 16 && prey.IsAlive && prey.CurrentHealth > 2f; step++)
                        prey.TakeSecondaryDamage(Mathf.Max(0f, prey.CurrentHealth - 1f), 0f, null);
                    for (double until = EditorApplication.timeSinceStartup + 14.0; prey != null && prey.IsAlive && EditorApplication.timeSinceStartup < until;)
                    {
                        if (!prey.IsStunned) prey.Stun(3f);
                        Player().currentHealth = Player().maxHealth;
                        yield return null;
                    }
                }
                yield return KoSettle(() => preyId != 0 && allyProbe.Indirect(preyId) > 0);
                Check("k34:yoldasOldurmesiOyuncuOdulu", prey != null && !prey.IsAlive && allyProbe.Indirect(preyId) == 1 && allyProbe.Kills(preyId) == 0
                    && allyProbe.Credit(preyId) == KillCreditKind.Companion && allyProbe.Deaths(preyId) == 1
                    && allyProbe.MaxIndirect == 1 && allyProbe.DoublePaid == 0,
                    "hedef " + preyClass + " [" + allyProbe.Row(preyId) + ", ikincil " + allyProbe.Secondary(preyId) + ", birincil "
                    + allyProbe.Primary(preyId) + "], canli " + (prey != null && prey.IsAlive) + ", yayim " + (IndirectKillCredit.Published - allyPub0)
                    + ", dusman basina en cok " + allyProbe.MaxIndirect + ", cift odenen " + allyProbe.DoublePaid + ", ilk bitirme hedefi " + heldClass
                    + " sag kaldi " + (held != null && held.IsAlive));
                allyProbe.Dispose();
            }
            else report["hold"] = "ikinci dusman kalmadi; denenmedi";
            day = IliskiService.DayIndex;
            Check("dogrudanDarbe", agent.ReceiveEnemyHit(Living().FirstOrDefault(), 9999f, true));
            yield return null;
            Check("lilithYaraBirGun", lilith.injuredThroughDay == day + CompanionRules.InjuryDays(CompanionRules.MaxLevel)
                && CompanionField.Events.Contains("dustu:lilith") && !CompanionField.Events.Contains("senin-icin-dustu:lilith"), lilith.injuredThroughDay);

            // Ozan (seviye 5) testte dogrudan cagrilir (yarali; kapidan gelemez): Son nota kademe dusmeden 3 sn tutar.
            TempoManager tm = TempoManager.Instance;
            if (tm != null)
            {
                tm.SetTempoImmediate(tm.tier1Start + 1f, true);
                CompanionAgent song = CompanionAgent.Spawn(NpcIds.Ozan, CompanionField.Current, Player().transform.position + new Vector3(-1.2f, 1f, 0f));
                string seen = "";
                for (int i = 0; i < 30 && !IliskiService.Run.lastNoteUsed; i++)
                {
                    // Kademe sinirinin hemen ustu (Son nota kosulu); baska bir sistem dusurduyse geri konur.
                    if (tm.CurrentTier == TempoManager.TempoTier.T0) tm.SetTempoImmediate(tm.tier1Start + 1f, true);
                    seen = tm.CurrentTier + " " + tm.tempo.ToString("F1");
                    yield return null;
                }
                Check("sonNota", IliskiService.Run.lastNoteUsed, seen);
                yield return GameSeconds(1.5f);
                Check("ozanSarkisi", song != null && song.SongPulses > 0, song != null ? song.SongPulses : -1);
                Shot("iliski_10_ozan");
                NpcPortrait(song, "iliski_portre_ozan_savas");
                if (song != null) Object.Destroy(song.gameObject);
            }
            else Check("sonNota", false, "TempoManager yok");
            yield return ClearRoom("lilithOdasi");
            report["olaylar"] = string.Join(" | ", CompanionField.Events);
            report["savasSatirlari"] = string.Join(" | ", CompanionField.Barks);

            // 8b) Kararlar K43 / K43.2: kosu sonu koprusu (IliskiService.RunCompleted) kaydin kopyasinda; canli kayit degismez.
            Debug.Log("[Iliski] 8b) Kararlar (kosu sonu)"); report["adim"] = "8b) Kararlar (kosu sonu)";
            yield return Until(() => IliskiService.Run.activeCompanion == "", 3);
            IliskiKararKosu(all);

            // 9) Olum: gun ilerler, Ebe "ilk olum" gumusu; Hub'da Ebe dogus satirini soyler, yarali yoldaslar yatar.
            Debug.Log("[Iliski] 9) Olum"); report["adim"] = "9) Olum";
            int dayBefore = data.dayIndex;
            EconomyManager.Instance.EndRun(false, false);
            Check("gunIlerledi", SaveManager.Instance.data.dayIndex == dayBefore + 1, dayBefore + " -> " + SaveManager.Instance.data.dayIndex);
            Check("ilkOlum", IliskiService.Data.Get(NpcIds.Ebe).pending.Contains("gumus:ilk-olum"));
            int bubbles = IliskiBubble.ShownCount;
            SceneManager.LoadScene("Hub");
            yield return Until(() => Find<HubManager>() != null && HubNpc.Find(NpcIds.Ebe) != null, 15);
            yield return Seconds(2.0);
            Check("dogusSatiri", IliskiBubble.ShownCount > bubbles && IliskiBubble.LastText != "", IliskiBubble.LastText);
            HubNpc ebe2 = HubNpc.Find(NpcIds.Ebe);
            if (ebe2 != null) PlacePlayer((Vector2)ebe2.transform.position + new Vector2(-1.4f, -0.8f));
            SnapHubCamera();
            Check("hubElyraYarali", HubNpc.Find(NpcIds.Elyra) != null && HubNpc.Find(NpcIds.Elyra).PromptLabel.Contains("yaralı"));
            Check("hubVesaYarali", HubNpc.Find(NpcIds.Lilith) != null && HubNpc.Find(NpcIds.Lilith).PromptLabel.Contains("yaralı"));
            yield return IliskiShotUi("iliski_11_dogus", Object.FindAnyObjectByType<IliskiBubble>());
        }
        finally
        {
            CompanionRoster.OnDowned -= IliskiOnDowned;
            if (CombatCore.Facts != null) CombatCore.Facts.OnFact -= IliskiOnFact;
        }
        // Cozum durumu belgesindeki acik Play Mode grubu (AstralGameplayPlaytest.AcikGruplar.cs).
        yield return Acik5Diyalog();
        yield return K35Checks(); // K35 Elyra'nin mahallesi (AstralGameplayPlaytest.K35.cs)
        keepAlive = false;
        Check("senaryoBitti", true);
    }

    private static IliskiSaveState IliskiKopya(IliskiSaveState source)
    {
        IliskiSaveState copy = JsonUtility.FromJson<IliskiSaveState>(JsonUtility.ToJson(source));
        copy.Ensure();
        return copy;
    }

    /// <summary>Kirginlik baslatir ve hemen baristirir; ayrilik olduysa true.</summary>
    private static bool IliskiKirginlikTuru(IliskiSaveState all, NpcBondState s, string reason, int day)
    {
        IliskiRules.StartGrudge(s, reason, day);
        IliskiRules.Forgive(all, s, day, out bool breakup);
        return breakup;
    }

    /// <summary>Adayi romantizmsiz, kirginliksiz baslangica getirir (kopyada).</summary>
    private static NpcBondState IliskiTemizAday(IliskiSaveState all, string id, BondTier tier)
    {
        NpcBondState s = all.Get(id);
        s.unlocked = true;
        s.tier = (int)tier;
        s.path = (int)BondPath.Belirsiz;
        s.grudge = "";
        s.grudgeCount = 0;
        s.romanceGrudgeCount = 0;
        s.pending.Clear();
        s.memories.RemoveAll(m => m.kind == MemoryKinds.Kirginlik || m.kind == MemoryKinds.Barisma || m.kind == MemoryKinds.Kademe);
        return s;
    }

    /// <summary>
    /// K42 (romantik ayrilik sayaci, eski kayit gocu) ve K43.2 (eski kayitta yazilmis son dize) denetimleri. Hepsi kaydin
    /// JsonUtility kopyalarinda calisir: canli kayit degismez (son denetim bunu dogrular).
    /// </summary>
    private static void IliskiKararKayit(IliskiSaveState live)
    {
        string liveJson = JsonUtility.ToJson(live);
        string endedFlag = IliskiRules.RomanceEndedFlag;

        // K42: romantizm oncesi iki kirginlik + romantizm + bir kirginlik -> ayrilik yok.
        IliskiSaveState c = IliskiKopya(live);
        c.romance = "";
        c.flags.RemoveAll(f => f.StartsWith(endedFlag, StringComparison.Ordinal));
        IliskiTemizAday(c, NpcIds.Lilith, BondTier.Guven);
        NpcBondState e = IliskiTemizAday(c, NpcIds.Elyra, BondTier.Guven);
        bool p1 = IliskiKirginlikTuru(c, e, "hep-one-atiyorsun", 1);
        bool p2 = IliskiKirginlikTuru(c, e, "yirmi-yil-alay", 2);
        bool chosen = IliskiRules.ChooseRomance(c, e);
        bool r1 = IliskiKirginlikTuru(c, e, "hep-one-atiyorsun", 3);
        Check("k42:romantizmOncesiKirginlikAyirmaz", !p1 && !p2 && chosen && !r1 && e.path == (int)BondPath.Romantizm && c.romance == NpcIds.Elyra
            && !e.pending.Contains("altin:ayrilik"), "ayrilik " + p1 + "/" + p2 + "/" + r1 + ", romantizm '" + c.romance + "'");
        Check("k42:sayaclarAyri", e.grudgeCount == 3 && e.romanceGrudgeCount == 1 && IliskiRules.CountMemories(e, MemoryKinds.Kirginlik) == 3,
            "omur boyu " + e.grudgeCount + ", romantik " + e.romanceGrudgeCount + ", ani " + IliskiRules.CountMemories(e, MemoryKinds.Kirginlik));

        // Sayac kayitta tasinir (gercek serilestirici); romantizm sirasinda ikinci kirginlik -> kalici ayrilik.
        IliskiSaveState rt = IliskiKopya(c);
        NpcBondState re = rt.Get(NpcIds.Elyra);
        Check("k42:sayacKayittaTasinir", re.romanceGrudgeCount == 1 && re.grudgeCount == 3 && rt.schema == IliskiSaveState.CurrentSchema && rt.romance == NpcIds.Elyra,
            "romantik " + re.romanceGrudgeCount + ", surum " + rt.schema);
        bool r2 = IliskiKirginlikTuru(rt, re, "yirmi-yil-alay", 4);
        Check("k42:romantizmdeIkinciKirginlikAyirir", r2 && re.path == (int)BondPath.Dostluk && rt.romance == "" && rt.HasFlag(endedFlag + NpcIds.Elyra)
            && re.pending.Contains("altin:ayrilik") && !IliskiRules.CanChooseRomance(rt, re), "ayrilik " + r2 + ", yol " + re.path);

        // Eski kayit: surum 1 ve sayac alani dosyada yok. Lilith ile suren romantizm; Yakinlik sahnesi gun 10, kirginliklar
        // gun 4 (romantizm oncesi) ve gun 12 (romantizm sirasinda, barismis).
        IliskiSaveState o = IliskiKopya(live);
        o.flags.RemoveAll(f => f.StartsWith(endedFlag, StringComparison.Ordinal));
        IliskiTemizAday(o, NpcIds.Elyra, BondTier.Guven);
        NpcBondState ol = IliskiTemizAday(o, NpcIds.Lilith, BondTier.Yakinlik);
        ol.path = (int)BondPath.Romantizm;
        o.romance = NpcIds.Lilith;
        IliskiRules.Remember(ol, MemoryKinds.Kirginlik, 4, context: "yalan", permanent: true);
        IliskiRules.Remember(ol, MemoryKinds.Kademe, 10, context: IliskiRules.TierKey(BondTier.Yakinlik), permanent: true);
        IliskiRules.Remember(ol, MemoryKinds.Kirginlik, 12, context: "sus", permanent: true);
        ol.grudgeCount = 2;
        o.schema = 1;
        string oldJson = System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(o), "\"romanceGrudgeCount\":-?\\d+,", "");
        bool oldShape = !oldJson.Contains("romanceGrudgeCount") && oldJson.Contains("\"schema\":1") && oldJson.Contains("\"grudgeCount\":2");
        IliskiSaveState m = JsonUtility.FromJson<IliskiSaveState>(oldJson);
        NpcBondState ml = m != null && m.npcs != null ? m.npcs.FirstOrDefault(n => n != null && n.id == NpcIds.Lilith) : null;
        int rawCount = ml != null ? ml.romanceGrudgeCount : -1, rawSchema = m != null ? m.schema : -1;
        if (m != null) m.Ensure();
        Check("k42:eskiKayitGocu", oldShape && rawSchema == 1 && rawCount == 0 && ml != null && m.schema == IliskiSaveState.CurrentSchema
            && ml.romanceGrudgeCount == 1 && ml.grudgeCount == 2 && ml.path == (int)BondPath.Romantizm && m.romance == NpcIds.Lilith,
            "dosya " + oldShape + ", ham surum " + rawSchema + ", ham sayac " + rawCount + ", goc sonrasi " + (ml != null ? ml.romanceGrudgeCount : -1));
        if (ml != null)
        {
            m.Ensure();
            bool mb = IliskiKirginlikTuru(m, ml, "yalan", 14);
            Check("k42:eskiKayittaKuralKorunur", mb && ml.romanceGrudgeCount == 2 && ml.path == (int)BondPath.Dostluk && m.HasFlag(endedFlag + NpcIds.Lilith),
                "ayrilik " + mb + ", romantik " + ml.romanceGrudgeCount);
        }
        else Check("k42:eskiKayittaKuralKorunur", false, "eski kayit okunamadi");

        // Eski kayitta zaten bitmis romantizm geri acilmaz; sayac turetilmez.
        IliskiSaveState d = JsonUtility.FromJson<IliskiSaveState>(oldJson);
        NpcBondState dl = d != null && d.npcs != null ? d.npcs.FirstOrDefault(n => n != null && n.id == NpcIds.Lilith) : null;
        if (dl != null)
        {
            dl.path = (int)BondPath.Dostluk;
            d.romance = "";
            d.flags.Add(endedFlag + NpcIds.Lilith);
            d = JsonUtility.FromJson<IliskiSaveState>(JsonUtility.ToJson(d));
            d.Ensure();
            dl = d.Get(NpcIds.Lilith);
            Check("k42:bitmisRomantizmAcilmaz", dl.path == (int)BondPath.Dostluk && d.romance == "" && d.HasFlag(endedFlag + NpcIds.Lilith)
                && !IliskiRules.CanChooseRomance(d, dl) && dl.romanceGrudgeCount == 0 && d.schema == IliskiSaveState.CurrentSchema,
                "yol " + dl.path + ", romantizm '" + d.romance + "', sayac " + dl.romanceGrudgeCount);
        }
        else Check("k42:bitmisRomantizmAcilmaz", false, "eski kayit okunamadi");

        // K43.2: eski kayitta yazilmis son dize kayit turunda ve sonraki sonlarda bozulmaz.
        IliskiSaveState z = IliskiKopya(live);
        NpcBondState zo = z.Get(NpcIds.Ozan);
        z.versesRecovered = IliskiRules.VerseCount;
        z.ozanReachedFinal = true;
        z.finalVerse = "Demon|KillOther";
        z.endingsSeen = new List<string> { "Demon|KillOther" };
        zo.questStep = 3;
        zo.finaleReady = true;
        z.schema = 1;
        z = JsonUtility.FromJson<IliskiSaveState>(JsonUtility.ToJson(z));
        z.Ensure();
        zo = z.Get(NpcIds.Ozan);
        bool kept = z.ozanReachedFinal && z.finalVerse == "Demon|KillOther" && zo.questStep == 3 && zo.finaleReady;
        IliskiRules.SeeEnding(z, "Human|SpareOther", true);
        IliskiRules.SeeEnding(z, "Human|KillOther", false);
        Check("k43_2:eskiKayitBozulmaz", kept && z.finalVerse == "Demon|KillOther" && z.endingsSeen.Count == 3 && zo.questStep == 3,
            "korundu " + kept + ", dize '" + z.finalVerse + "', son " + z.endingsSeen.Count);

        Check("kararlar:kayitDenetimiCanliKaydiDegistirmedi", JsonUtility.ToJson(live) == liveJson);
    }

    /// <summary>
    /// K43 / K43.2: kosu sonu koprusu (IliskiService.RunCompleted) gercek kosu durumuyla, kaydin kopyalarinda. Lilith'in
    /// odasi kapandiktan sonra cagrilir: kosu sayacinda "odadaki yoldas" Lilith'tir, Ozan bu odaya cagrilmamistir. Ozan'in
    /// odada bulundugu durum icin sayacin tek alani gecici olarak degistirilir ve geri konur; ikinci son icin kosunun
    /// ikinci secimi gecici olarak cevrilir ve geri konur. Canli kayit degismez.
    /// </summary>
    private static void IliskiKararKosu(IliskiSaveState live)
    {
        CompanionRunState run = IliskiService.Run;
        RunManager rm = RunManager.Instance;
        string keepRoom = run.roomCompanion;
        RouteSecondChoice keepChoice = rm != null ? rm.routeSecondChoice : RouteSecondChoice.None;
        string liveJson = JsonUtility.ToJson(live);
        int logBefore = IliskiService.Log.Count;
        RoomSO boss = ScriptableObject.CreateInstance<RoomSO>();
        RoomSO plain = ScriptableObject.CreateInstance<RoomSO>();
        boss.isBossRoom = true;
        plain.isBossRoom = false;
        try
        {
            // Lilith o odada dustu: sag kalma sarti yok, kayit durur.
            Check("k43:odaBitinceKayitDurur:lilith", run.activeCompanion == "" && keepRoom == NpcIds.Lilith, "etkin '" + run.activeCompanion + "', odadaki '" + keepRoom + "'");

            string form = HeroFormState.IsDemon ? "Demon" : "Human";
            string key1 = IliskiRules.EndingKey(form, keepChoice.ToString());
            IliskiSaveState k = IliskiKopya(live);
            NpcBondState ko = k.Get(NpcIds.Ozan);
            k.versesRecovered = IliskiRules.VerseCount;
            k.ozanReachedFinal = false;
            k.finalVerse = "";
            k.endingsSeen.Clear();
            ko.questStep = 1;
            ko.finaleReady = false;

            // 1) Ozan kosunun bu odasinda yok (baska yoldas cagrildi): gecerli son gorulur, gorev sonu sayilmaz.
            IliskiService.RunCompleted(k, boss);
            Check("k43:sonBossOdasindaYoksaSayilmaz", !k.ozanReachedFinal && k.finalVerse == "" && ko.questStep == 1 && !ko.finaleReady
                && k.endingsSeen.Count == 1 && k.endingsSeen[0] == key1, "dize '" + k.finalVerse + "', adim " + ko.questStep + ", son " + string.Join(",", k.endingsSeen));

            // 2) Ozan odada ama kosuyu bitiren oda boss odasi degil: sayilmaz.
            run.roomCompanion = NpcIds.Ozan;
            IliskiService.RunCompleted(k, plain);
            IliskiService.RunCompleted(k, null);
            Check("k43:bossOdasiDegilseSayilmaz", !k.ozanReachedFinal && k.finalVerse == "" && ko.questStep == 1, "dize '" + k.finalVerse + "'");

            // 3) Ozan son boss odasinda ve kosu gecerli sonla bitti: sayilir.
            IliskiService.RunCompleted(k, boss);
            Check("k43:sonBossOdasindaSayilir", k.ozanReachedFinal && k.finalVerse == key1 && ko.questStep == 3 && ko.finaleReady,
                "dize '" + k.finalVerse + "' (beklenen " + key1 + "), adim " + ko.questStep);

            // 4) K43.2: ikinci (farkli) son ilk kaydi degistirmez; gorulen sonlara eklenir. Ozan olsa da olmasa da.
            if (rm != null)
            {
                rm.routeSecondChoice = keepChoice == RouteSecondChoice.KillOther ? RouteSecondChoice.SpareOther : RouteSecondChoice.KillOther;
                string key2 = IliskiRules.EndingKey(form, rm.routeSecondChoice.ToString());
                IliskiService.RunCompleted(k, boss);
                run.roomCompanion = "";
                IliskiService.RunCompleted(k, boss);
                Check("k43_2:ikinciSonIlkKaydiDegistirmez", key2 != key1 && k.finalVerse == key1 && k.endingsSeen.Count == 2 && k.endingsSeen.Contains(key2)
                    && ko.questStep == 3, "dize '" + k.finalVerse + "', ilk " + key1 + ", ikinci " + key2 + ", son " + string.Join(",", k.endingsSeen));
                rm.routeSecondChoice = keepChoice;
            }
            else Check("k43_2:ikinciSonIlkKaydiDegistirmez", false, "RunManager yok");

            // 5) K43.2: gorev sonu once (dort dize), besinci dize sonra: anahtar gorev sonunda yazilir, dize gelince hazir olur.
            IliskiSaveState b = IliskiKopya(live);
            NpcBondState bo = b.Get(NpcIds.Ozan);
            b.versesRecovered = IliskiRules.VerseCount - 1;
            b.verseBosses = new List<string> { "k43-a", "k43-b", "k43-c", "k43-d" };
            b.ozanReachedFinal = false;
            b.finalVerse = "";
            b.endingsSeen.Clear();
            bo.questStep = 1;
            bo.finaleReady = false;
            run.roomCompanion = NpcIds.Ozan;
            IliskiService.RunCompleted(b, boss);
            bool early = b.ozanReachedFinal && b.finalVerse == key1 && bo.questStep == 2 && !bo.finaleReady;
            IliskiDirector.OnBossDefeated(b, "k43-e");
            Check("k43_2:dizeSonraGelirse", early && b.versesRecovered == IliskiRules.VerseCount && b.finalVerse == key1 && bo.questStep == 3 && bo.finaleReady,
                "once " + early + ", dize '" + b.finalVerse + "', adim " + bo.questStep + ", hazir " + bo.finaleReady);
        }
        finally
        {
            run.roomCompanion = keepRoom;
            if (rm != null) rm.routeSecondChoice = keepChoice;
            Object.DestroyImmediate(boss);
            Object.DestroyImmediate(plain);
        }
        Check("kararlar:kosuDenetimiDurumuGeriKoydu", JsonUtility.ToJson(live) == liveJson && IliskiService.Log.Count == logBefore
            && IliskiService.Run.roomCompanion == keepRoom && (rm == null || rm.routeSecondChoice == keepChoice));
    }

    private static void IliskiOnDowned(ICompanionTarget c, bool forPlayer)
    {
        // Olay anindaki durum: dusen yoldas artik hedef alinamaz.
        ilkDowned.Add(c.CompanionId + ":" + forPlayer + (c.Targetable ? ":ayakta?" : ""));
    }

    private static void IliskiOnFact(CombatFact f)
    {
        if (f.kind == CombatFactKind.Execution && f.enemyId == ilkExecutionTarget) ilkExecutions++;
    }

    /// <summary>Sol tik (saldiri tusu) gercek girdi yolundan basilir; saldiri basladi mi (OnAttackStarted) olay aninda sayilir.</summary>
    private static IEnumerator AttackProbe(string name, bool expect)
    {
        PlayerCombat pc = Player();
        if (pc == null) { Check(name, false, "oyuncu yok"); yield break; }
        PlayerController ctrl = pc.GetComponent<PlayerController>();
        if (ctrl != null) ctrl.canMove = true;
        AstralSliceInputRig.Pair(pc.gameObject);
        for (int i = 0; i < 20 && pc.IsAttackActionActive; i++) yield return null;
        int started = 0;
        Action<PlayerAttackFeedbackData> count = _ => started++;
        pc.OnAttackStarted += count;
        for (int i = 0; i < 4; i++) yield return null;
        AstralSliceInputRig.PointAtGameplay((Vector2)pc.transform.position + Vector2.right * 2f);
        AstralSliceInputRig.ClickLeft();
        yield return GameSeconds(0.6f);
        pc.OnAttackStarted -= count;
        bool allowed = TrainingArea.AttackAllowed(pc.transform.position);
        var input = pc.GetComponent<UnityEngine.InputSystem.PlayerInput>();
        string diag = "modal " + ModalUIManager.HasOpenModal + ", durum " + (GameManager.Instance != null ? GameManager.Instance.CurrentState.ToString() : "-")
            + ", kilit " + (pc.AttackLockedUntil - Time.time).ToString("F2") + ", girdi " + (input != null ? input.inputIsActive + "/" + (input.currentActionMap != null ? input.currentActionMap.name : "-") : "yok")
            + ", canMove " + (ctrl != null && ctrl.canMove);
        Check(name, (started > 0) == expect && allowed == expect, "saldiri " + started + ", kural " + allowed + ", sahne " + SceneManager.GetActiveScene().name + ", " + diag);
    }

    /// <summary>Konusmayi sonuna kadar oynatir (secenekte ilki).</summary>
    private static IEnumerator PlayConversation()
    {
        for (int i = 0; i < 120 && NpcDialoguePanel.IsOpen; i++)
        {
            DialogueStep step = NpcDialoguePanel.Current != null ? NpcDialoguePanel.Current.Current : null;
            if (step != null && step.IsChoice) NpcDialoguePanel.Choose(0);
            else NpcDialoguePanel.Next();
            yield return null;
        }
        Check("konusmaBitti:" + (NpcDialoguePanel.Last != null ? NpcDialoguePanel.Last.npc : "?"), !NpcDialoguePanel.IsOpen);
    }

    /// <summary>Daire alanli tehdit acar; bir sonraki karelerde cozer (Parry/Dodge savunma, Hit isabet).</summary>
    private static IEnumerator AreaThreat(EnemyBase owner, Vector2 center, float radius, float damage, ThreatOutcome outcome)
    {
        ThreatLedger ledger = CombatCore.Threats;
        int ownerId = owner != null ? ThreatBridge.EntityId(owner) : 0;
        int id = ledger.Issue(ThreatInfo.Melee(ownerId, ThreatWeight.Light, ThreatQuality.Normal, "test-3c"), Time.time, Time.time + 0.4f);
        ThreatRecord r = ledger.Get(id);
        r.areaCircle = true;
        r.areaCenterX = center.x;
        r.areaCenterY = center.y;
        r.areaRadius = radius;
        r.damage = damage;
        r.activeStarted = true;
        for (int i = 0; i < 3; i++) yield return null;
        if (outcome == ThreatOutcome.Hit) ledger.RegisterHit(id, Time.time);
        else ledger.Defend(id, outcome, Time.time);
        for (int i = 0; i < 3; i++) yield return null;
    }

    /// <summary>Acik kapidan gecer; yeni oda sahnesinde yoldas dogana dek bekler.</summary>
    private static IEnumerator ThroughDoor(string expect)
    {
        RewardDoor door = Object.FindObjectsByType<RewardDoor>(FindObjectsSortMode.None)
            .FirstOrDefault(d => d.gameObject.activeInHierarchy && d.State == RewardDoor.DoorState.Unlocked);
        Check("acikKapi:" + expect, door != null);
        if (door == null) yield break;
        AstralGameplayLook old = Look();
        door.InteractDoor(Player().gameObject);
        yield return Until(() => old == null && Look() != null && Look().Open && CompanionField.Current != null, 15);
        yield return Until(() => CompanionField.Current != null && CompanionField.Current.Agent != null, 10);
        yield return Seconds(1.0);
        Player().currentHealth = Player().maxHealth;
    }

    /// <summary>NPC konusma alanlari ve Egitim halkasi istasyon alanlariyla ust uste binmez.</summary>
    private static void CheckOverlaps()
    {
        var all = Object.FindObjectsByType<HubInteractable>(FindObjectsSortMode.None);
        var bad = new List<string>();
        foreach (HubInteractable a in all.Where(h => h.interactionType >= HubInteractable.InteractionType.TalkNpc))
            foreach (HubInteractable b in all.Where(h => h.interactionType < HubInteractable.InteractionType.TalkNpc))
            {
                float d = Vector2.Distance(a.transform.position, b.transform.position);
                if (d < a.interactionRadius + b.interactionRadius) bad.Add(a.name + "~" + b.interactionType + " " + d.ToString("F2"));
            }
        Check("etkilesimCakismaz:" + all.Count(h => h.interactionType >= HubInteractable.InteractionType.TalkNpc), bad.Count == 0, string.Join(", ", bad));
    }

    private static Color HairOf(HubNpc npc) => npc.HairTint;

    /// <summary>
    /// NPC modelinin yakin plani (ayri kamera, yalniz 3D katman, modelin onunden) ve modelin gercekten yuklendigi denetimi:
    /// Animator + denetleyici, aglar, kumas. Hub kamerasinda NPC kucuk kaldigi icin goruntu kontrolu bu karelerle yapilir.
    /// </summary>
    private static void NpcPortrait(Component owner, string name)
    {
        NpcModel m = owner != null ? owner.GetComponentInChildren<NpcModel>() : null;
        Renderer[] rs = m != null ? m.renderers.Where(r => r != null && r.enabled && r.gameObject.activeInHierarchy).ToArray() : new Renderer[0];
        Check("npcModeli:" + name, m != null && m.animator != null && m.animator.runtimeAnimatorController != null && rs.Length > 0 && m.HasCloth,
            m == null ? "yok" : m.npcId + " durum=" + m.Playing + " ag=" + rs.Length + " kumas=" + m.HasCloth);
        if (m == null || rs.Length == 0) return;
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        var go = new GameObject("NpcPortre", typeof(Camera));
        Camera cam = go.GetComponent<Camera>();
        try
        {
            int idx = (int)(typeof(Iso3DCamera).GetMethod("FindUniversalRendererIndex", Hidden)?.Invoke(null, null) ?? -1);
            var extra = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            if (idx >= 0) extra.SetRenderer(idx);
            extra.renderPostProcessing = false;
            cam.cullingMask = 1 << Iso3DLayer.Index;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.08f, 0.12f);
            cam.fieldOfView = 28f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            Transform t = m.transform;
            float h = Mathf.Max(b.size.y, 1f);
            Vector3 at = b.center;
            // Hafif yandan (20 derece) ve yukaridan: yuz ve govde bir arada okunur.
            Vector3 dir = Quaternion.AngleAxis(20f, t.up) * t.forward + t.up * 0.18f;
            float dist = h * 0.62f / Mathf.Tan(14f * Mathf.Deg2Rad);
            go.transform.position = at + dir.normalized * dist;
            go.transform.LookAt(at, t.up);
            // Onune giren dusman/oyuncu kesilir: yakin duzlem modelin hemen onunde.
            cam.nearClipPlane = Mathf.Max(0.05f, dist - Mathf.Max(b.extents.x, b.extents.z) - 0.6f);
            report["portre:" + name] = m.npcId + " " + m.Playing + " boy=" + h.ToString("F2");
            AssetStudioCapture.CaptureInfo i = AssetStudioCapture.CaptureCamera(cam, 900, 1200, Shots + "/" + name + ".png", 0);
            Check("goruntu:" + name, i.ok, i.error);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    /// <summary>Sahne goruntusu ve (verilirse) ekran kaplamasindaki arayuzun ayri goruntusu (_ui).</summary>
    private static IEnumerator IliskiShotUi(string name, Component ui)
    {
        Shot(name);
        Canvas canvas = ui != null ? ui.GetComponentInChildren<Canvas>(true) : null;
        if (canvas != null) yield return ShotPanel(canvas, name + "_ui");
        Check("arayuzGoruntusu:" + name, canvas != null);
    }
}
