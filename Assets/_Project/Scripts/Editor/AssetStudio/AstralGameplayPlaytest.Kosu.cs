using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// 2A kosu yapisi (-tbKosu; Docs/design/kosu-yapisi.md): ortak bolum veriden gelir ve RunLayout kalibina uyar; ortak
/// bolumun 11 odasi sirayla oynanir; form secimi yalniz Buyuk Seytan'dan sonra acilir (mini boss ve ilk buyuk boss
/// sonrasi acilmaz); secim rotayi ekler (kalip + ebeveyn); iki rotanin odalari oynanir; yer tutucu bosslar kendi ad ve
/// canlariyla, dogru odunc govdeyle dogar; elit odalarinda zorunlu elitler gelir; boss mermisi arena duvarinda soner,
/// yariktan gecer. Oda temizleme testten verilen hasarla yapilir (dovus dengesi olculmez).
/// Onaylanan kararlar (2026-12-08): K25 karsilasma tohumu (ayni tohum ayni plan, baska tohum baska plan, oda sirasi ve
/// dalga secimi tohumdan bagimsiz; otomasyon sabit tohumla kosar), K18 Ters Nabiz yonu (yeni kosu ileri baslar, oda
/// gecisinde korunur), K10/K31 son odanin son dusmaninin altini ve ganimeti (rapor, kayit; iki kez sayilmaz).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static readonly Dictionary<string, string> PlaceholderBodies = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Enemy_YerTutucu_IlkBuyukBoss"] = "Boss",
        ["Enemy_YerTutucu_RotaKomutan"] = "DemonKing",
        ["Enemy_YerTutucu_RotaSovalye"] = "Heroine",
    };

    /// <summary>Oyun zamani teshisi: hiz, GamePause sahipleri, acik modal.</summary>
    private static string Clock()
    {
        var list = typeof(GamePause).GetField("holders", Hidden)?.GetValue(null) as System.Collections.IList;
        string holders = list == null ? "?" : string.Join(",", list.Cast<Object>().Select(o => o == null ? "null" : o.GetType().Name + ":" + o.name));
        return "ts " + Time.timeScale.ToString("F3") + ", durduran [" + holders + "]";
    }

    private static bool FormChoiceOpen() => FormChoiceUI.Instance != null && FormChoiceUI.Instance.IsShowing;

    private static IEnumerator KosuScenario()
    {
        report["schema"] = "tb.kosu-yapisi/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null && RunManager.Instance != null, 60);
        RouteChapterSO chapter = RouteFlow.Chapter;
        if (Player() == null || RunManager.Instance == null || chapter == null)
        {
            Check("oyunAcildi", false, chapter == null ? "rota verisi yok" : "oyuncu/RunManager yok");
            yield break;
        }

        // 1) Ortak bolum veriden (sahne listesi degil) ve kaliba uyar.
        RunManager run = RunManager.Instance;
        // Makinenin editor test akisi aciksa (kullanici ayari; degistirilmez) o, sahne listesini ortak bolumden sonra ezer.
        // Ortak bolum kurali burada ayni yoldan (ApplyCommonSection) yeniden uygulanir ve ayrica raporlanir.
        bool testFlow = EditorPrefs.GetBool(EditorTestFlow.EnabledKey, false);
        report["editorTestAkisi"] = testFlow;
        if (testFlow) RouteFlow.ApplyCommonSection(run);
        List<RoomSO> common = chapter.commonRooms.Where(r => r != null).ToList();
        Check("kosuOrtakVeriden", run.roomSequence != null && run.roomSequence.SequenceEqual(common),
            string.Join(",", (run.roomSequence ?? new List<RoomSO>()).Select(r => r != null ? r.name : "-")) + (testFlow ? " (EditorTestFlow ACIK)" : ""));
        List<string> diff = RunLayout.Check(common.Select(r => RunLayout.KindOf((int)r.encounterType, r.isBossRoom)).ToList(), RunLayout.Common, "ortak");
        Check("kosuKalibi:ortak", diff.Count == 0, string.Join(" | ", diff));
        Check("formSecimiOdasiSonda", common.Count > 0 && common[common.Count - 1] == chapter.formChoiceBossRoom);
        Check("formSecilmemis", !HeroFormState.HasChosen, HeroFormState.Current);

        // K25: karsilasma tohumu (oda kurmadan, plan uzerinden). K18 (1/2): bu ilk kosuda Iblis halkasi ters cevrilir;
        // asagida Hub'dan baslayan YENI kosu ileri yonle baslamali.
        KosuSeedChecks(run, common.Count);
        PulseRingController firstRing = Player().GetComponent<PulseRingController>();
        bool firstReversed = firstRing != null && firstRing.ReverseDirection(PulseHeart.Demon);
        Check("k18IlkKosudaTersCevrildi", firstReversed && firstRing.GetDirection(PulseHeart.Demon) == -1,
            firstRing != null ? "yon " + firstRing.GetDirection(PulseHeart.Demon) + ", durum " + firstRing.GetStatus(PulseHeart.Demon) : "halka yok");

        // 2) Hub'dan Astral gorunumle kosu.
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null, 15);
        yield return Seconds(1.0);
        if (!AstralGameplayLook.Wanted) yield return F8();
        Object.FindAnyObjectByType<HubManager>().StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null, 20);
        keepAlive = true;
        yield return Seconds(1.5);
        Check("kosuAstral", AstralRoom.Current != null && RunManager.Instance == run, AstralRoom.Current != null ? AstralRoom.Current.name : "yok");
        Check("ilkOdaOrtakBolumden", RoomManager.Instance.currentRoomData == common[0],
            RoomManager.Instance.currentRoomData != null ? RoomManager.Instance.currentRoomData.name : "yok");

        // K18 (2/2): yeni kosu ileri baslar; kosu icindeki oda gecisinde (sahne yeniden yuklenir) ters yon korunur.
        yield return KosuPulseDirection();

        var catalog = AssetDatabase.LoadAssetAtPath<CharacterVisualCatalogSO>(AssetDatabase.GUIDToAssetPath(
            AssetDatabase.FindAssets("t:CharacterVisualCatalogSO").FirstOrDefault() ?? ""));
        var rows = new List<object>();
        report["odalar"] = rows;
        bool projectileTested = false, riftTested = false;
        kosuProjectile = null;

        // 3) Ortak bolumun odalari sirayla; boss odalarinda form secimi denetimi.
        for (int i = 0; i < common.Count; i++)
        {
            RoomSO room = common[i];
            yield return PlayKosuRoom(room, "ortak" + (i + 1), catalog, rows, !projectileTested);
            if (RunLayout.KindOf((int)room.encounterType, room.isBossRoom) >= RunRoomKind.MiniBoss) projectileTested = true;
            // Yarik ayri: mini boss arenasinda yarik yok; ilk yarikli odada (fay), oda temizlendikten sonra.
            if (!riftTested && kosuProjectile != null && AstralRoom.Current != null
                && AstralRoom.Current.GetComponentInChildren<ProjectilePassThrough>(true) != null)
            {
                riftTested = true;
                yield return RiftProjectile(room.name);
            }
            yield return Seconds(0.6);
            bool shouldOffer = room == chapter.formChoiceBossRoom;
            if (RunLayout.KindOf((int)room.encounterType, room.isBossRoom) >= RunRoomKind.MiniBoss || shouldOffer)
                Check("formSecimi:" + room.name, FormChoiceOpen() == shouldOffer, "acik " + FormChoiceOpen() + ", beklenen " + shouldOffer);
        }

        // 4) Form secimi (Insan): rota eklenir, kaliba uyar, sonunda ebeveyn bossu.
        if (FormChoiceOpen())
        {
            MethodInfo choose = typeof(FormChoiceUI).GetMethod("Choose", Hidden);
            choose.Invoke(FormChoiceUI.Instance, new object[] { TempoBladeForm.Human }); // kart yalniz aday secer
            typeof(FormChoiceUI).GetMethod("ConfirmChoice", Hidden).Invoke(FormChoiceUI.Instance, null); // ayri Onayla (UI-03)
            yield return Seconds(0.5);
        }
        Check("formSecildi", HeroFormState.IsHuman && !FormChoiceOpen() && run.routeStarted, HeroFormState.Current + ", rota " + run.routeStarted);
        RouteDefinition human = chapter.human;
        var appended = new List<RoomSO>();
        int cleared = run.roomsCleared;
        for (int k = common.Count; k < run.TotalRoomCount; k++)
        {
            run.roomsCleared = k;
            appended.Add(run.GetNextRoom());
        }
        run.roomsCleared = cleared;
        var expected = human.rooms.Where(r => r != null).Concat(new[] { human.parentBossRoom }).ToList();
        Check("rotaEklendi:human", appended.SequenceEqual(expected), string.Join(",", appended.Select(r => r != null ? r.name : "-")));
        List<string> routeDiff = RunLayout.Check(human.rooms.Select(r => RunLayout.KindOf((int)r.encounterType, r.isBossRoom)).ToList(), RunLayout.Route, "human");
        Check("kosuKalibi:human", routeDiff.Count == 0 && human.parentBossRoom != null && human.parentBossRoom.isBossRoom, string.Join(" | ", routeDiff));
        RouteDefinition demon = chapter.demon;
        List<string> demonDiff = RunLayout.Check(demon.rooms.Select(r => RunLayout.KindOf((int)r.encounterType, r.isBossRoom)).ToList(), RunLayout.Route, "demon");
        Check("kosuKalibi:demon", demonDiff.Count == 0 && demon.parentBossRoom != null && demon.parentBossRoom.isBossRoom, string.Join(" | ", demonDiff));
        Check("ikiRotaFarkliOdalar", !human.rooms.Intersect(demon.rooms).Any());

        // 5) Iki rotanin odalari (ebeveyn bosslari -tbRooms'ta denenir; burada ikinci secim panelini acmamak icin oynanmaz).
        // Oda sayaci rota sonunu asmasin (asarsa kosu biter, zafer ekrani acilir); iblis odalari iblis formuyla oynanir
        // (RouteEnemySubstitution forma gore dusman cevirir). Form kayda yazilmaz.
        foreach (RoomSO room in human.rooms.Concat(demon.rooms).Where(r => r != null))
        {
            run.roomsCleared = common.Count;
            TempoBladeForm form = demon.rooms.Contains(room) ? TempoBladeForm.Demon : TempoBladeForm.Human;
            if (HeroFormState.Current != form) HeroFormState.SetForm(form, false);
            yield return PlayKosuRoom(room, "rota", catalog, rows, false);
            yield return Seconds(0.4);
            Check("rotaOdasindaPanelYok:" + room.name, !FormChoiceOpen() && !(StoryPanelUI.Instance != null && StoryPanelUI.Instance.IsShowing));
        }

        HeroFormState.SetForm(TempoBladeForm.Human, false);

        // 6) Sure tahmini rapora (olcum degil; RunLayout sabitleri).
        RunLayout.Estimate(RunLayout.FullRun(false), false, out float vMin, out float vMax);
        RunLayout.Estimate(RunLayout.FullRun(true), true, out float nMin, out float nMax);
        report["sureTahmini"] = "usta (birak) " + vMin.ToString("F1") + "-" + vMax.ToString("F1") + " dk, ilk oynayis (oldur) " + nMin.ToString("F1") + "-" + nMax.ToString("F1") + " dk";
        // Cozum durumu belgesindeki acik Play Mode gruplari (AstralGameplayPlaytest.AcikGruplar.cs): Nabiz, Yoldas, Ayarlar,
        // kosu sonu. Kosu sonu grubu bitis korumasini geri acar; asil bitis (K31) en sonda kalir.
        yield return Acik3Nabiz();
        yield return Acik6Yoldas();
        yield return Acik7Ayarlar();
        yield return Acik4KosuSonu();
        keepAlive = false;
        Check("bossMermisi:yarikDenendi", riftTested);

        // 7) K10/K31: son odanin son dusmani (kosuyu bitirir; senaryonun son adimi, sonrasinda oda oynanmaz).
        yield return KosuRunEnd(run, common[0]);
        Check("senaryoBitti", true);
    }

    // ───────────────────────── K25: karsilasma tohumu ─────────────────────────

    /// <summary>
    /// Verilen tohumla kosunun ilk <paramref name="count"/> odasinin yogunluk plani, oda kurmadan: RoomManager'in plan
    /// adimlari (EncounterDensityLayer.BuildRoomPlan + dalga basina ApplyToWave) asset'teki dalgalara uygulanir. Elit
    /// donusumu ve rota ikamesi (kendi zarlari) katilmaz. seed null: sabitleme yok (kosunun kendi tohumu).
    /// Cagiran RunManager.roomsCleared ve EncounterSeedPin'i geri koyar.
    /// </summary>
    private static List<string> KosuDensityPlan(RunManager run, int count, int? seed, List<RoomSO> order, List<string> keptWaves)
    {
        var plan = new List<string>();
        RunManager.EncounterSeedPin = seed;
        for (int i = 0; i < count; i++)
        {
            run.roomsCleared = i;
            RoomSO room = run.GetNextRoom();
            order.Add(room);
            if (room == null || room.waves == null)
            {
                plan.Add("-");
                keptWaves.Add("-");
                continue;
            }
            EncounterDensityLayer.RoomPlan p = EncounterDensityLayer.BuildRoomPlan(room);
            keptWaves.Add(room.name + ":" + string.Join(",", p.waves));
            var sb = new System.Text.StringBuilder(room.name);
            for (int k = 0; k < p.waves.Count; k++)
            {
                int w = p.waves[k];
                RoomWave wave = room.waves[w];
                var spawn = new List<EliteSpawnPlanEntry>();
                if (wave != null && wave.enemyGroups != null)
                    for (int g = 0; g < wave.enemyGroups.Count; g++)
                    {
                        EnemySpawn group = wave.enemyGroups[g];
                        if (group == null || group.enemyType == null || group.count <= 0) continue;
                        for (int n = 0; n < group.count; n++) spawn.Add(new EliteSpawnPlanEntry(group, g, n));
                    }
                if (spawn.Count == 0) EncounterDensityLayer.NoteWaveSkipped(p, w);
                else EncounterDensityLayer.ApplyToWave(spawn, room, p, k, w, out bool _);
                sb.Append(" | d").Append(w).Append(' ').Append(p.enabled && spawn.Count > 0 ? p.waveKind.ToString() : "-").Append(' ').Append(spawn.Count)
                    .Append(" [").Append(string.Join(",", spawn.GroupBy(e => e.enemyType.name + (e.isElite ? "*" : ""))
                        .OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "x" + x.Count()))).Append(']');
            }
            plan.Add(sb.ToString());
        }
        return plan;
    }

    private static void KosuSeedChecks(RunManager run, int count)
    {
        int cleared = run.roomsCleared;
        int? pin = RunManager.EncounterSeedPin;
        try
        {
            // Otomasyon (batchmode) sabit tohumla kosar: oda tohumu K25 oncesindeki oda adi + sira tohumunun aynisidir.
            RunManager.EncounterSeedPin = null;
            int own = run.EncounterSeed;
            var orderOwn = new List<RoomSO>();
            KosuDensityPlan(run, count, null, orderOwn, new List<string>());
            run.roomsCleared = 0;
            RoomSO first = orderOwn.Count > 0 ? orderOwn[0] : null;
            Check("k25OtomasyonSabitTohum", own == EncounterDensity.FixedRunSeed && first != null
                && EncounterDensityLayer.BuildRoomPlan(first).seed == EncounterDensity.StableHash(first.name), "kosu tohumu " + own);

            const int seedA = 20261208;
            var orderA = new List<RoomSO>();
            var wavesA = new List<string>();
            List<string> planA = KosuDensityPlan(run, count, seedA, orderA, wavesA);
            List<string> planA2 = KosuDensityPlan(run, count, seedA, new List<RoomSO>(), new List<string>());
            Check("k25AyniTohumAyniPlan", planA.Count == count && planA.SequenceEqual(planA2), string.Join(" || ", planA));

            int seedB = 0;
            List<string> planB = null;
            var orderB = new List<RoomSO>();
            var wavesB = new List<string>();
            for (int s = 1; s <= 400 && planB == null; s++)
            {
                var o = new List<RoomSO>();
                var w = new List<string>();
                List<string> p = KosuDensityPlan(run, count, s, o, w);
                if (p.SequenceEqual(planA)) continue;
                seedB = s;
                planB = p;
                orderB = o;
                wavesB = w;
            }
            Check("k25FarkliTohumFarkliPlan", planB != null, planB == null ? "400 tohumda fark yok" : "tohum " + seedB + ": "
                + string.Join(" || ", Enumerable.Range(0, planA.Count).Where(i => planA[i] != planB[i]).Select(i => planA[i] + "  =>  " + planB[i])));
            // Oda (ve boss) sirasi tohumdan etkilenmez; hangi dalgalarin kalacagi da (boss / zorunlu elit dalgasi kalir).
            Check("k25OdaSirasiDegismedi", orderA.Count == count && orderA.All(r => r != null) && orderA.SequenceEqual(orderOwn)
                && (planB == null || orderB.SequenceEqual(orderOwn)), string.Join(",", orderA.Select(r => r != null ? r.name : "-")));
            Check("k25DalgaSecimiTohumdanBagimsiz", planB == null || wavesA.SequenceEqual(wavesB), string.Join(" ", wavesA));
            report["k25Tohumlar"] = "A " + seedA + ", B " + seedB + ", otomasyon " + own;
        }
        finally
        {
            RunManager.EncounterSeedPin = pin;
            run.roomsCleared = cleared;
        }
    }

    // ───────────────────────── K18: Ters Nabiz yonu ─────────────────────────

    /// <summary>
    /// Yeni kosunun ilk odasinda cagrilir (onceki kosuda Iblis halkasi ters birakildi). Yeni kosu ileri baslamali; sonra
    /// halka ters cevrilir ve kapinin yaptigi gibi sahne yeniden yuklenir (LevelManager.LoadNextLevel): yeni odanin
    /// halkasi ayni yuvada, ters yonde surmeli; Insan Kalbi'nin yonu etkilenmemeli. Sonunda yon ileriye geri cevrilir.
    /// </summary>
    private static IEnumerator KosuPulseDirection()
    {
        PulseRingController ring = Player() != null ? Player().GetComponent<PulseRingController>() : null;
        Check("k18YeniKosuIleri", ring != null && ring.GetDirection(PulseHeart.Demon) == 1 && ring.GetHead(PulseHeart.Demon) == 0
            && ring.GetDirection(PulseHeart.Human) == 1,
            ring != null ? "iblis yon " + ring.GetDirection(PulseHeart.Demon) + " head " + ring.GetHead(PulseHeart.Demon) + ", insan yon " + ring.GetDirection(PulseHeart.Human) : "halka yok");
        if (ring == null || LevelManager.Instance == null) yield break;

        int headForward = ring.GetHead(PulseHeart.Demon);
        bool reversed = ring.ReverseDirection(PulseHeart.Demon);
        int head = ring.GetHead(PulseHeart.Demon);
        PlayerCombat oldPlayer = Player();
        LevelManager.Instance.LoadNextLevel();
        yield return Until(() => oldPlayer == null && Player() != null && RoomManager.Instance != null && Look() != null && Look().Open
            && AstralRoom.Current != null, 20);
        yield return Seconds(1.0);
        PulseRingController next = Player() != null ? Player().GetComponent<PulseRingController>() : null;
        Check("k18OdaGecisindeYonKorundu", reversed && next != null && next != ring && next.GetDirection(PulseHeart.Demon) == -1
            && next.GetHead(PulseHeart.Demon) == head && next.GetDirection(PulseHeart.Human) == 1,
            next != null ? "cevrildi " + reversed + ", iblis yon " + next.GetDirection(PulseHeart.Demon) + " head " + next.GetHead(PulseHeart.Demon)
                + " (beklenen " + head + "), insan yon " + next.GetDirection(PulseHeart.Human) : "halka yok");
        // Eski hale: yon ileri (iki cevirme Head'i eski yerine getirir).
        if (next != null && next.GetDirection(PulseHeart.Demon) == -1) next.ReverseDirection(PulseHeart.Demon);
        Check("k18DurumGeriAlindi", next != null && next.GetDirection(PulseHeart.Demon) == 1 && next.GetHead(PulseHeart.Demon) == headForward,
            next != null ? "yon " + next.GetDirection(PulseHeart.Demon) + " head " + next.GetHead(PulseHeart.Demon) : "halka yok");
    }

    // ───────────────────────── K10 / K31: son dusmanin altini ve ganimeti ─────────────────────────

    /// <summary>
    /// Kosunun son odasi olarak hikaye paneli acmayan bir oda oynanir; son dusman olunce kosu AYNI cagrida biter
    /// (RoomManager.FinishRoomCleared -> EconomyManager.EndRun). Son dusmanin altini o bitisle yatmis ve diske yazilmis
    /// olmali. Esya ganimeti oldurucu darbenin olayinda (Die'dan, yani bitisten SONRA) cozulur: ayni anda run envanterine
    /// bir esya eklenir (LootBehaviourTracker.Resolve'un yaptigi). K34 (2026-12-09): dusmanlar oyuncuya ait dolayli
    /// hasarla oldurulur; son dusmanin oldurme odulu (IndirectKill) kosu bitisinden SONRA, kare sonunda ve tam bir kez
    /// gelir, XP'si run sonu ekraninin kaydiyla diske girer. Gercek ganimet tablosu da ayni karenin sonunda cozulur; gec
    /// esya sayisi bu yuzden bitis karesinden sonra yeniden okunur. Esya run sonu ekraniyla birlikte kalici envantere, rapor goruntusune ve diske TAM BIR KEZ
    /// girmeli; altin ikinci bitis cagrisinda yeniden yatmamali. Eklenen deneme esyasi sonunda kayittan geri alinir.
    /// </summary>
    private static IEnumerator KosuRunEnd(RunManager run, RoomSO room)
    {
        EconomyManager eco = EconomyManager.Instance;
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        bool ready = eco != null && data != null && !eco.RunEndCommitted && room != null && InventoryService.Run != null;
        Check("k31Kurulum", ready, eco == null ? "EconomyManager yok" : "bitis zaten islenmis: " + eco.RunEndCommitted);
        if (!ready) yield break;

        const ProgressionResourceType Gold = ProgressionResourceType.Gold;
        string item = ItemIds.TavlamaTasi;
        string saveFile = System.IO.Path.Combine(SaveManager.RealSaveDirectory, "save.json");
        SaveData Disk() => System.IO.File.Exists(saveFile) ? JsonUtility.FromJson<SaveData>(System.IO.File.ReadAllText(saveFile)) : null;

        keepAlive = true;
        run.roomsCleared = run.TotalRoomCount - 1; // bu oda temizlenince kosu tamamlanir
        yield return StartRoom(AssetDatabase.GetAssetPath(room).Substring(Rooms.Length), null);

        int walletBefore = data.persistentResourceWallet.GetAmount(Gold);
        int runsBefore = data.totalRunsPlayed;
        var endProbe = new KillProbe(Player().gameObject);
        TempoManager endTempo = TempoManager.Instance;
        int lastId = 0, lastInCall = -1, xpAtEnd = 0, publishedAtEnd = 0;
        int lastGold = -1, bankBeforeLast = -1, bankAtEnd = -1, walletAtEnd = -1, runItemAtEnd = -1, itemAtEnd = -1, snapshotAtEnd = -1;
        bool lateLoot = false, diskAtEnd = false;
        EnemyBase last = null;
        Action<EnemyBase, EnemyDamageResult> onResolved = (e, r) =>
        {
            if (lateLoot || !r.killed || e != last || !eco.RunEndCommitted) return;
            lateLoot = true;
            InventoryService.AddToRun(item, 1);
        };
        EnemyBase.OnAnyDamageResolved += onResolved;
        try
        {
            // Dogum surerken olen dusman dalgayi ilerletmez (RoomManager.TryAdvanceWave): oda o zaman dogum bitince, vurusun
            // DISINDA kapanir ve olculecek sira (son vurus kosuyu ayni cagrida bitirir) hic olusmaz. Dogum bitene kadar beklenir.
            FieldInfo spawning = typeof(RoomManager).GetField("isSpawningWave", Hidden);
            double until = EditorApplication.timeSinceStartup + 90.0;
            while (!eco.RunEndCommitted && EditorApplication.timeSinceStartup < until)
            {
                RoomManager rm = RoomManager.Instance;
                if (spawning != null && rm != null && (bool)spawning.GetValue(rm)) { yield return null; continue; }
                foreach (EnemyBase e in Living())
                {
                    int bank = RunResourceBankService.GetAmount(Gold);
                    int gold = e.GoldOnDeath;
                    last = e;
                    int id = ThreatBridge.EntityId(e);
                    // Oldurme XP'sinin kademe sarti (T2) saglansin; hasar oyuncuya ait dolayli (ikincil) hasardir.
                    if (endTempo != null) endTempo.SetTempoImmediate(endTempo.tier2Start + 8f, true);
                    e.TakeSecondaryDamage(100000f, 0f, Player().gameObject);
                    if (!eco.RunEndCommitted) continue;
                    // Kosu bu vurusun icinde bitti: degerler ayni karede, baska hicbir sey calismadan okunur.
                    lastId = id;
                    lastInCall = endProbe.Indirect(id);
                    xpAtEnd = endProbe.overdriveXp;
                    publishedAtEnd = IndirectKillCredit.Published;
                    lastGold = gold;
                    bankBeforeLast = bank;
                    bankAtEnd = RunResourceBankService.GetAmount(Gold);
                    walletAtEnd = data.persistentResourceWallet.GetAmount(Gold);
                    runItemAtEnd = InventoryService.Run.GetCount(item); // bitisten sonra run envanterine giren (gec) esya
                    itemAtEnd = InventoryService.GetCount(item);        // ilk bitisin yatirdigi kalici adet
                    snapshotAtEnd = eco.RunLootSnapshot.GetCount(item);
                    SaveData disk = Disk();
                    diskAtEnd = disk != null && disk.totalGold == data.totalGold && disk.totalRunsPlayed == runsBefore + 1
                        && disk.persistentResourceWallet.GetAmount(Gold) == walletAtEnd;
                    break;
                }
                yield return null;
            }
        }
        finally
        {
            EnemyBase.OnAnyDamageResolved -= onResolved;
        }
        // Bitis karesinin sonu: son dusmanin oldurme odulu ve gercek ganimeti cozulur (run sonu ekrani ~2 sn sonra).
        yield return KoSettle(() => lastId != 0 && endProbe.Indirect(lastId) > 0);
        if (lastGold >= 0) runItemAtEnd = Math.Max(runItemAtEnd, InventoryService.Run.GetCount(item));
        int xpLate = endProbe.overdriveXp - xpAtEnd;
        Check("k34:sonDusmanOdulBitistenSonraTekKez", lastId != 0 && lastInCall == 0 && endProbe.Indirect(lastId) == 1 && endProbe.Kills(lastId) == 0
            && endProbe.Deaths(lastId) == 1 && endProbe.Credit(lastId) == KillCreditKind.Indirect && endProbe.MaxIndirect == 1 && endProbe.DoublePaid == 0,
            "son dusman [" + endProbe.Row(lastId) + "], olum cagrisinin icinde " + lastInCall + ", bitisten sonra yayim "
            + (IndirectKillCredit.Published - publishedAtEnd) + ", dusman basina en cok " + endProbe.MaxIndirect);
        Check("k34:sonDusmanXpBitistenSonraGeldi", xpLate > 0, "Overdrive XP bitisten sonra +" + xpLate);
        int xpMemory = SkillTreeManager.Instance != null ? SkillTreeManager.Instance.GetXp(SkillTreeIds.Overdrive) : -1;
        endProbe.Dispose();

        string endInfo = "son altin " + lastGold + ", banka " + bankBeforeLast + " -> " + bankAtEnd + ", cuzdan " + walletBefore + " -> " + walletAtEnd;
        Check("k31KosuSonDusmanlaBitti", eco.RunEndCommitted && lastGold >= 0 && run.IsRunComplete()
            && GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.GameOver, endInfo);
        if (lastGold < 0) yield break;
        Check("k31SonAltinBitistenOnceBankada", bankAtEnd == bankBeforeLast + lastGold && bankAtEnd > 0, endInfo);
        Check("k31AltinBitisleYatti", walletAtEnd == walletBefore + bankAtEnd, endInfo);
        Check("k10BitisTekKayittaDiskte", diskAtEnd && data.totalRunsPlayed == runsBefore + 1, "kosu " + runsBefore + " -> " + data.totalRunsPlayed);
        Check("k31GanimetBitistenSonraCozuldu", lateLoot && runItemAtEnd >= 1, "eklendi " + lateLoot + ", run envanteri " + runItemAtEnd);

        // Run sonu ekrani (GameOverManager, ~2 sn gercek sure) ikinci bitis cagrisiyla gec esyayi yatirir: tam bir kez.
        int itemWant = itemAtEnd + runItemAtEnd, snapshotWant = snapshotAtEnd + runItemAtEnd;
        yield return Until(() => InventoryService.GetCount(item) >= itemWant && Time.timeScale == 0f, 10);
        for (int i = 0; i < 3; i++) yield return null;
        SaveData after = Disk();
        Check("k31SonGanimetKaydaGirdi", InventoryService.GetCount(item) == itemWant && InventoryService.Run.GetCount(item) == 0
            && after != null && after.inventory != null && after.inventory.GetCount(item) == itemWant,
            "kalici " + itemAtEnd + " -> " + InventoryService.GetCount(item) + " (beklenen " + itemWant + "), run " + InventoryService.Run.GetCount(item)
            + ", disk " + (after != null && after.inventory != null ? after.inventory.GetCount(item).ToString() : "yok"));
        // Son dusmanin XP'si bitis kaydindan sonra geldi; run sonu ekraninin kaydiyla diske girer (kaybolmaz, iki kez yazilmaz).
        int xpDisk = after != null && after.skillTrees != null && SkillTreeManager.Instance != null
            ? SkillTreeManager.Instance.Rules.GetXp(after.skillTrees, SkillTreeIds.Overdrive) : -2;
        Check("k34:sonDusmanXpKayitta", xpMemory >= 0 && xpDisk == xpMemory && SkillTreeManager.Instance.GetXp(SkillTreeIds.Overdrive) == xpMemory,
            "bellek " + xpMemory + ", disk " + xpDisk);
        Check("k31SonGanimetRaporGoruntusunde", eco.RunLootSnapshot.GetCount(item) == snapshotWant,
            snapshotAtEnd + " -> " + eco.RunLootSnapshot.GetCount(item) + " (beklenen " + snapshotWant + ")");
        GameObject canvas = GameObject.Find("SavasinYankilariCanvas");
        string[] texts = canvas != null ? canvas.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(x => x.text).ToArray() : new string[0];
        // K34 D: kosuyu bitiren dusmanlarin oldurme odulu bitisten sonra geldi; rapor ekrani acilirken XP bolumunu yeniler.
        string[] indirectTexts = texts.Where(x => x != null && x.IndexOf("Dolaylı öldürme", StringComparison.Ordinal) >= 0).ToArray();
        Check("k34:sonDusmanOduluRaporEkraninda", indirectTexts.Length > 0,
            "ekranda 'Dolaylı öldürme' gecen yazi " + indirectTexts.Length + (indirectTexts.Length > 0 ? ": " + indirectTexts[0].Replace('\n', ' ') : string.Empty));
        string lootLine = ItemDatabaseSO.GetInfo(item).displayName + " ×" + snapshotWant;
        Check("k31SonGanimetRaporEkraninda", texts.Any(x => x != null && x.StartsWith("Ganimet", StringComparison.Ordinal) && x.Contains(lootLine)),
            canvas == null ? "ekran yok" : lootLine + " | " + string.Join(" | ", texts.Where(x => x != null && x.StartsWith("Ganimet", StringComparison.Ordinal))));
        Check("k31AltinIkiKezYatmadi", data.persistentResourceWallet.GetAmount(Gold) == walletBefore + bankAtEnd
            && after != null && after.persistentResourceWallet.GetAmount(Gold) == walletBefore + bankAtEnd && data.totalRunsPlayed == runsBefore + 1,
            "cuzdan " + data.persistentResourceWallet.GetAmount(Gold) + ", beklenen " + (walletBefore + bankAtEnd));

        // Deneme esyasi kayittan geri alinir (yalitilmis test kaydi; kosu sonu istatistikleri gercek bitisin sonucudur).
        if (lateLoot && InventoryService.GetCount(item) >= itemWant) InventoryService.TrySpend(item, 1, true);
        keepAlive = false;
    }

    /// <summary>Odayi kurar, dusmanlari kaydederek temizler; boss/elit/yer tutucu denetimleri.</summary>
    private static IEnumerator PlayKosuRoom(RoomSO room, string where, CharacterVisualCatalogSO catalog, List<object> rows, bool testProjectile)
    {
        RunRoomKind kind = RunLayout.KindOf((int)room.encounterType, room.isBossRoom);
        string path = AssetDatabase.GetAssetPath(room);
        yield return StartRoom(path.Substring(Rooms.Length), null);
        Check("odaKuruldu:" + room.name, AstralRoom.Current != null && RoomManager.Instance.currentRoomData == room && Living().Count > 0,
            (AstralRoom.Current != null && AstralRoom.Current.Arena != null ? AstralRoom.Current.Arena.scene : "astral oda yok") + ", " + Clock());
        var elites = new HashSet<EnemyBase>();
        var types = new SortedSet<string>(StringComparer.Ordinal);
        EnemyBase boss = null;
        bool bossSeen = false;
        string bossInfo = "";
        double until = EditorApplication.timeSinceStartup + 50.0;
        while (!RoomClear() && EditorApplication.timeSinceStartup < until)
        {
            foreach (EnemyBase e in Living())
            {
                types.Add(e.GetType().Name + (e.CombatClass != EnemyCombatClass.Normal ? "/" + e.CombatClass : ""));
                if (e.CombatClass == EnemyCombatClass.Elite) elites.Add(e);
            }
            EnemyBase b = kind >= RunRoomKind.MiniBoss ? Living().FirstOrDefault(e => e is EnemyBoss) : null;
            if (b != null && boss == null)
            {
                boss = b;
                bossSeen = true;
                if (kosuProjectile == null) kosuProjectile = ((EnemyBoss)b).projectilePrefab;
                yield return Seconds(1.2); // govde ve faz kurulumu
                bossInfo = CheckKosuBoss(room, kind, boss, catalog) + ", " + Clock();
                if (testProjectile) yield return BossProjectileWall((EnemyBoss)boss);
            }
            foreach (EnemyBase e in Living())
                if (kind < RunRoomKind.MiniBoss || boss != null) e.TakeDamage(100000f);
                else if (!(e is EnemyBoss)) e.TakeDamage(100000f);
            yield return Seconds(0.2);
        }
        Check("odaTemizlendi:" + room.name, RoomClear(), "kalan " + Living().Count + " " + string.Join(",", Living().Select(e => e.name + (e.IsInScriptedPause ? "(ara)" : "") + " can " + e.CurrentHealth.ToString("F0"))) + ", " + Clock());
        if (kind >= RunRoomKind.MiniBoss) Check("bossGeldi:" + room.name, bossSeen);
        // Zorunlu elit (ForceElite) odasi: dalga basina bir elit, en az iki.
        bool forced = room.waves.Count(w => w.enemyGroups != null && w.enemyGroups.Any(g => g.eliteSpawnMode == EliteSpawnMode.ForceElite)) >= 2;
        if (kind == RunRoomKind.Elite || forced) Check("elitler:" + room.name, elites.Count >= 2, elites.Count + " elit: " + string.Join(",", elites.Select(e => e.EnemyData != null ? e.EnemyData.name : e.GetType().Name)));
        rows.Add(where + " " + room.name + " [" + kind + "] " + (AstralRoom.Current != null && AstralRoom.Current.Arena != null ? AstralRoom.Current.Arena.scene : "-")
            + " | " + string.Join(",", types) + " | elit " + elites.Count + (bossInfo.Length > 0 ? " | " + bossInfo : ""));
    }

    private static string CheckKosuBoss(RoomSO room, RunRoomKind kind, EnemyBase boss, CharacterVisualCatalogSO catalog)
    {
        EnemySO data = boss.EnemyData;
        string dataName = data != null ? data.name : "-";
        AstralCharacterVisual visual = boss.GetComponentInChildren<AstralCharacterVisual>(true);
        CharacterVisualCatalogSO.Entry entry = catalog != null ? catalog.EnemyFor(boss) : null;
        string body = entry != null ? entry.enemyType : "-";
        string info = dataName + " \"" + (data != null ? data.enemyName : "") + "\" can " + boss.MaxHealth.ToString("F0") + ", sinif " + boss.CombatClass + ", govde " + body;
        Check("bossGovdesi:" + room.name, visual != null && visual.Shown, info);
        // EnemyBoss govdesi calisma aninda her zaman Boss sinifidir (levha %6, sersemleme kurallari); mini boss'un
        // verideki sinifi (MiniBoss) ganimet rolunu secer (LootDefaults).
        Check("bossSinifi:" + room.name, boss.CombatClass == EnemyCombatClass.Boss
            && (kind != RunRoomKind.MiniBoss || (data != null && data.combatClass == EnemyCombatClass.MiniBoss)), info);
        if (data != null && PlaceholderBodies.TryGetValue(data.name, out string want))
        {
            // Hat 3F: senaryosu baglanan boss artik yer tutucu degil: gercek adini ve kendi govdesini (katalogda <tur>) tasir.
            bool scripted = boss is EnemyBoss sb && sb.Script != null;
            string own = data.name.StartsWith("Enemy_", StringComparison.Ordinal) ? data.name.Substring(6) : data.name;
            bool named = scripted ? !data.enemyName.Contains("yer tutucu") : data.enemyName.EndsWith("(yer tutucu)", StringComparison.Ordinal);
            string expected = scripted ? own : want;
            Check("yerTutucu:" + data.name, named && body == expected
                && Mathf.Abs(boss.MaxHealth - data.maxHealth) < 1f, info + ", beklenen govde " + expected);
            Shot("k_" + room.name);
        }
        return info;
    }

    /// <summary>
    /// BossProjectile duvar hatasi (Environment katmani yok): boss'un kendi mermisi arena duvarina atilir ve sonmeli;
    /// karsi ornek: bos alana atilan ayni mermi yasar; yarik varsa yariga atilan gecer.
    /// </summary>
    private static IEnumerator BossProjectileWall(EnemyBoss boss)
    {
        AstralRoom room = AstralRoom.Current;
        Transform wall = room != null ? room.GetComponentsInChildren<BoxCollider2D>(true).Select(c => c.transform).FirstOrDefault(t => t.name == "RightWall") : null;
        if (boss.projectilePrefab == null || wall == null)
        {
            Check("bossMermisi:kurulum", false, "prefab " + (boss.projectilePrefab != null) + ", duvar " + (wall != null));
            yield break;
        }
        Collider2D wallCol = wall.GetComponent<Collider2D>();
        Vector2 hit = wallCol.bounds.center;
        Vector2 from = new Vector2(wallCol.bounds.min.x - 3f, Mathf.Clamp(Player().transform.position.y + 3f, wallCol.bounds.min.y + 1f, wallCol.bounds.max.y - 1f));
        Check("bossMermisi:duvarKatmani", wall.gameObject.layer == LayerMask.NameToLayer("Environment") || LayerMask.NameToLayer("Environment") < 0,
            "katman " + LayerMask.LayerToName(wall.gameObject.layer) + " (Environment yok: " + (LayerMask.NameToLayer("Environment") < 0) + ")");

        BossProjectile Shoot(Vector2 at, Vector2 dir)
        {
            GameObject go = Object.Instantiate(boss.projectilePrefab, at, Quaternion.identity);
            BossProjectile p = go.GetComponent<BossProjectile>();
            p.Fire(dir, boss.gameObject);
            return p;
        }

        // Karsi ornek ayni mermide: duvara varmadan once yasar (ucuyor), vardiktan sonra (omur 5 sn) sonmus olmali.
        BossProjectile toWall = Shoot(from, Vector2.right);
        float reach = 3f / Mathf.Max(0.5f, toWall.speed);
        yield return Seconds(reach * 0.4);
        bool flying = toWall != null && toWall.isActiveAndEnabled;
        Vector2 mid = toWall != null ? (Vector2)toWall.transform.position : Vector2.zero;
        yield return Seconds(reach * 0.6 + 0.8);
        Check("bossMermisi:ucuyordu", flying && (mid - from).sqrMagnitude > 0.04f, mid.ToString("F1") + ", " + Clock());
        Check("bossMermisi:duvardaSondu", toWall == null, toWall != null ? "hala " + ((Vector2)toWall.transform.position).ToString("F1") + ", duvar x " + wallCol.bounds.min.x.ToString("F1") : "yok edildi");
        if (toWall != null) Object.Destroy(toWall.gameObject);

        report["bossMermisi"] = "duvar " + wall.name + " @ " + hit.ToString("F1");
    }

    private static GameObject kosuProjectile;

    /// <summary>Yarik (ProjectilePassThrough) mermiyi gecirir: boss mermisi yarigin bir kenarindan obur kenarina atilir.</summary>
    private static IEnumerator RiftProjectile(string where)
    {
        ProjectilePassThrough rift = AstralRoom.Current.GetComponentInChildren<ProjectilePassThrough>(true);
        Collider2D rc = rift.GetComponent<Collider2D>();
        Vector2 start = new Vector2(rc.bounds.min.x - 1.5f, rc.bounds.center.y);
        BossProjectile over = Object.Instantiate(kosuProjectile, start, Quaternion.identity).GetComponent<BossProjectile>();
        over.Fire(Vector2.right, null);
        float speed = Mathf.Max(0.5f, over.speed);
        yield return Seconds((rc.bounds.size.x * 0.5f + 1.5f) / speed); // yarigin ortasina varinca
        bool inside = over != null && over.transform.position.x > rc.bounds.min.x;
        Vector2 at = over != null ? (Vector2)over.transform.position : Vector2.zero;
        Check("bossMermisi:yariktanGecti:" + where, inside, (over != null ? "konum " + at.ToString("F1") : "sondu") + ", yarik x " + rc.bounds.min.x.ToString("F1") + "-" + rc.bounds.max.x.ToString("F1") + ", " + Clock());
        if (over != null) Object.Destroy(over.gameObject);
    }
}
