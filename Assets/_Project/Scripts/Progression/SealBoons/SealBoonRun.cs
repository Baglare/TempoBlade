using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Muhurdar armaganlarinin kosu durumu (bellekte; kosu kayda yazilmaz, RunManager.ResetRunData sifirlar).
///  - Sahip olunan armaganlar ve nadirlikleri. Her degisimde davranislar PerkHooks'a ek davranis olarak verilir.
///  - Olgunluk (kullanici: "runda ne kadar iyiysen o kadar iyi odul gelsin mantigi olmasin"): bir Muhurdar'in kapisini
///    gorup baska kapiyi secince onun sonraki teklifi bir kademe nadir gelir (en cok 3); ondan armagan alinca sifirlanir.
///  - Kapi teklifleri: Muhur, Derinlestirme, Altin, Nefes, On-Tempo. Oda bittigindeki Tempo kademesi kapinin uzaktan ne
///    kadar gorunecegini belirler (T0 tur, T1 Muhurdar, T2 armagan, T3 nadirlik ve sonraki odada elit).
/// </summary>
public static class SealBoonRun
{
    public enum Offer { Seal, Deepen, Gold, Breath, PreTempo }

    public sealed class DoorInfo
    {
        public Offer offer;
        public BoonId boon;
        public BoonRarity rarity;
        public int vision;
        public bool nextElite;
        public RewardDefinitionSO reward;
    }

    public const int MaxMaturity = 3;
    /// <summary>Taban nadirlik zari: Nadir ve Destansi olasiligi (gerisi Siradan).</summary>
    public const float BaseUncommon = 0.17f, BaseRare = 0.03f;
    public const float TwinChance = 0.25f;
    /// <summary>On-Tempo: sonraki oda bu kademede baslar; Onsezi penceresi ilk saniyelerde genisler.</summary>
    public const float PreTempoWindowBonus = 0.2f, PreTempoSeconds = 15f;

    private static readonly Dictionary<BoonId, BoonRarity> owned = new Dictionary<BoonId, BoonRarity>();
    private static readonly int[] maturity = new int[4];
    private static readonly Dictionary<RewardDoor, DoorInfo> doors = new Dictionary<RewardDoor, DoorInfo>();
    private static System.Random rng = new System.Random();
    private static bool rngSeeded;
    private static bool preTempoPending;
    private static float preTempoUntil = -1f;

    /// <summary>Son armagan (gorunum karti) ve zamani.</summary>
    public static BoonId LastGranted { get; private set; }
    public static BoonRarity LastGrantedRarity { get; private set; }
    /// <summary>Son alinan (ya da derinlestirilen) armaganin Muhurdar'i; kosuda armagan yoksa -1 (Mühürlü elit bunu tasir).</summary>
    public static int LastKeeper { get; private set; } = -1;
    public static float LastGrantedAt { get; private set; } = -10f;
    public static string LastNotice { get; private set; }
    public static int VisionTier { get; private set; }
    public static IReadOnlyDictionary<BoonId, BoonRarity> Owned => owned;
    public static IReadOnlyDictionary<RewardDoor, DoorInfo> Doors => doors;
    public static int Maturity(Sealkeeper k) => maturity[(int)k];
    public static bool Has(BoonId id) => owned.ContainsKey(id);
    public static bool Has(BoonId id, BoonRarity atLeast) => owned.TryGetValue(id, out BoonRarity r) && r >= atLeast;
    public static int Veins(BoonId id) => owned.TryGetValue(id, out BoonRarity r) ? (int)r : -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        owned.Clear();
        // Onceki oturumun ornekleri esitlemede "degismedi" sayilip geri gelmesin (alan yeniden yuklenmeden Play).
        live.Clear();
        kept.Clear();
        extras.Clear();
        for (int i = 0; i < maturity.Length; i++) maturity[i] = 0;
        doors.Clear();
        preTempoPending = false;
        preTempoUntil = -1f;
        LastGrantedAt = -10f;
        LastNotice = null;
        LastKeeper = -1;
        VisionTier = 0;
        rng = new System.Random();
    }

    /// <summary>Yeni kosu (RunManager.ResetRunData): armaganlar, olgunluk, bekleyen On-Tempo sifirlanir.</summary>
    public static void ResetRun()
    {
        SealBoonBehaviour.ResetRunFlags();
        owned.Clear();
        for (int i = 0; i < maturity.Length; i++) maturity[i] = 0;
        doors.Clear();
        preTempoPending = false;
        preTempoUntil = -1f;
        LastKeeper = -1;
        // K23: yeniden oynatma tohumu verildiyse kapi teklifleri ondan turetilir; normal oyunda kaynak degismez.
        if (RunRng.ReplaySeed.HasValue) { rng = RunRng.Stream("muhurdar"); rngSeeded = true; }
        else if (rngSeeded) { rng = new System.Random(); rngSeeded = false; } // tohum kalkinca tohumlu akis sonraki kosuya sizmaz
        SyncBehaviours();
    }

    /// <summary>Yalniz test: tekrarlanabilir zar.</summary>
    public static void SeedForTest(int seed) => rng = new System.Random(seed);

    // ───────────────────────── armagan ─────────────────────────

    /// <summary>
    /// Yeni armagan verir. Sahip olunan armagan icin hicbir sey degismez ve false doner (K07, kullanici karari 2026-12-08):
    /// tekrar cagri ortuk yukseltme degildir, nadirlik yalniz Deepen ile artar. Normal akista bu duruma dusulmez (bekleyen
    /// odul kapilar dagitilmadan once verilir, havuz sahip olunani dislar). Kurulumda baska nadirlik isteyen once ResetRun cagirir.
    /// </summary>
    public static bool Grant(BoonId id, BoonRarity rarity)
    {
        BoonDef d = SealBoonCatalog.Get(id);
        if (!SealOfferRules.GrantsNew(d, owned.ContainsKey(id), rarity, out rarity))
        {
            if (d != null) Debug.LogWarning("[Muhurdar] " + d.name + " zaten var: yeniden verilmedi (nadirlik Derinlestirme ile artar).");
            return false;
        }
        owned[id] = rarity;
        maturity[(int)d.keeper] = 0;
        Announce(id, rarity, null);
        SyncBehaviours();
        return true;
    }

    /// <summary>Derinlestirme: armaganin nadirligi bir kademe artar (yeni damar). Ikiz muhur tek parcadir, derinlesmez.</summary>
    public static void Deepen(BoonId id)
    {
        if (!owned.TryGetValue(id, out BoonRarity r) || !SealOfferRules.CanDeepen(SealBoonCatalog.Get(id), r)) return;
        owned[id] = r + 1;
        Announce(id, r + 1, "Derinleşti");
        SyncBehaviours();
    }

    private static void Announce(BoonId id, BoonRarity r, string notice)
    {
        LastGranted = id;
        BoonDef def = SealBoonCatalog.Get(id);
        if (def != null) LastKeeper = (int)def.keeper; // ikiz muhurde ilk Muhurdar
        LastGrantedRarity = r;
        LastGrantedAt = Time.unscaledTime;
        LastNotice = notice;
        SealBoonView.Ensure();
    }

    private static readonly List<SealBoonBehaviour> live = new List<SealBoonBehaviour>();
    private static readonly List<SealBoonBehaviour> kept = new List<SealBoonBehaviour>();
    private static readonly List<PerkBehaviour> extras = new List<PerkBehaviour>();

    /// <summary>
    /// Sahip olunan armaganlarin davranislari PerkHooks'a ek davranis olarak verilir (perk agacina dokunmaz).
    /// Esitleme (inceleme K06): yalniz degisen armagan yeniden kurulur. Grant/Deepen'de kimligi ve nadirligi ayni kalan
    /// armaganin ornegi ve durumu (sayac, bekleyen yanki/patlama, kuyu, golge, bekleme damgasi) korunur; nadirligi
    /// degisen armagan taze ornek alir. Tam sifirlama yalniz ResetRun'dir: sahiplik bosalir, butun ornekler kapanir.
    /// Oda gecisindeki temizlik buradan gecmez (PerkHooks.BindPlayer sokup baglar; sahneye bagli isaretler orada silinir).
    /// </summary>
    public static void SyncBehaviours()
    {
        SealBoonSync.Reconcile(live, owned, b => b.Boon, b => (BoonRarity)b.Veins, SealBoonBehaviour.Create, kept);
        extras.Clear();
        for (int i = 0; i < live.Count; i++) extras.Add(live[i]);
        // PerkHooks yalniz listeden cikan eki soker, yalniz yeni gireni baglar: korunan ornek (ve perk'ler) dokunulmadan
        // surer. Cikan ornek normal kapanir (isaretleri yok edilir), yeni ornek normal acilir.
        PerkHooks.SetExtraBehaviours(extras);
        SealBoonView.Ensure();
    }

    // ───────────────────────── Onsezi ve On-Tempo ─────────────────────────

    /// <summary>OnseziSystem penceresine eklenen sure (Erken Can, Asili An damari, On-Tempo).</summary>
    public static float OnseziWindowBonus()
    {
        float b = 0f;
        if (Has(BoonId.ErkenCan)) b += 0.15f;
        if (Has(BoonId.AsiliAn, BoonRarity.Efsane) && SealBoonBehaviour.HangingNow) b += 0.3f;
        if (Time.time < preTempoUntil) b += PreTempoWindowBonus;
        return b;
    }

    public static int SealMinTier => Has(BoonId.ErkenCan, BoonRarity.Destansi) ? 1 : 3;
    public static bool SealFree => Has(BoonId.ErkenCan, BoonRarity.Efsane);

    /// <summary>Oda baslarken (RoomManager): bekleyen On-Tempo uygulanir (oyuncu durumu yuklendikten sonra).</summary>
    public static void OnRoomStarting(MonoBehaviour host)
    {
        doors.Clear();
        if (!preTempoPending || host == null) return;
        preTempoPending = false;
        host.StartCoroutine(ApplyPreTempo());
    }

    private static System.Collections.IEnumerator ApplyPreTempo()
    {
        yield return new WaitForSeconds(0.6f);
        TempoManager tm = TempoManager.Instance;
        if (tm != null && tm.tempo < tm.tier2Start + 1f) tm.SetTempoImmediate(tm.tier2Start + 1f, true, TempoChangeCause.Gain);
        preTempoUntil = Time.time + PreTempoSeconds;
        LastNotice = "Ön-Tempo";
        LastGrantedAt = Time.unscaledTime;
        PreTempoApplied++;
    }

    public static int PreTempoApplied { get; private set; }

    // ───────────────────────── kapilar ─────────────────────────

    /// <summary>
    /// Oda bitti: kapilara teklif dagitilir. Kapi basina bir tur; Muhurdar tekrar etmez; en az bir Muhur (verilecek armagan
    /// kalmadiysa Altin, o da yoksa Nefes). legacy: sahnedeki eski odul listesi (Altin ve Nefes varliklari ordan alinir).
    /// Garantili Muhur'un kapisi rastgeledir (K28, kullanici karari 2026-12-08): teklifler eskisi gibi ayni sirayla ve ayni
    /// zarlarla kurulur (ilki garantili, digerleri zar), kapi yeri hepsinden sonra tek zarla secilir. Boylece teklif ve
    /// nadirlik olasiliklari degismez; yalniz garantili teklifin hangi kapida durdugu degisir.
    /// </summary>
    public static void AssignDoors(RewardDoor[] roomDoors, RewardDefinitionSO[] legacy, bool nextElite)
    {
        doors.Clear();
        VisionTier = TempoManager.Instance != null ? Mathf.Clamp((int)TempoManager.Instance.CurrentTier, 0, 3) : 0;
        if (roomDoors == null) return;
        var usedKeepers = new HashSet<Sealkeeper>();
        var usedOffers = new HashSet<Offer>();
        int n = 0;
        foreach (RewardDoor door in roomDoors) if (door != null) n++;
        var offers = new DoorInfo[n];
        for (int i = 0; i < n; i++)
        {
            Offer offer = i == 0 ? Offer.Seal : RollOffer(usedOffers);
            DoorInfo info = BuildOffer(offer, usedKeepers, legacy);
            if (info == null) info = BuildOffer(Offer.Gold, usedKeepers, legacy) ?? BuildOffer(Offer.Breath, usedKeepers, legacy);
            if (info == null) continue;
            info.vision = VisionTier;
            info.nextElite = nextElite;
            usedOffers.Add(info.offer);
            offers[i] = info;
        }
        // Yalniz gercek bir Muhur yer degistirir: armagan bulunamadiysa (Altin/Nefes'e dusus ya da bos kapi) eski dizilis kalir.
        bool sealFirst = n > 0 && offers[0] != null && offers[0].offer == Offer.Seal;
        int slot = sealFirst ? SealOfferRules.GuaranteedSlot(n, rng) : 0;
        int position = 0;
        foreach (RewardDoor door in roomDoors)
        {
            if (door == null) continue;
            DoorInfo info = offers[SealOfferRules.OfferAt(position, slot)];
            if (info != null)
            {
                doors[door] = info;
                door.Initialize(info.reward, position);
                door.Unlock();
            }
            position++;
        }
    }

    private static Offer RollOffer(HashSet<Offer> used)
    {
        for (int tries = 0; tries < 8; tries++)
        {
            double r = rng.NextDouble();
            Offer o = r < 0.5 ? Offer.Seal : r < 0.62 ? Offer.Deepen : r < 0.76 ? Offer.Gold : r < 0.9 ? Offer.Breath : Offer.PreTempo;
            if (o == Offer.Seal || !used.Contains(o)) return o;
        }
        return Offer.Seal;
    }

    private static DoorInfo BuildOffer(Offer offer, HashSet<Sealkeeper> usedKeepers, RewardDefinitionSO[] legacy)
    {
        switch (offer)
        {
            case Offer.Seal: return BuildSeal(usedKeepers);
            case Offer.Deepen:
            {
                var options = new List<BoonId>();
                foreach (KeyValuePair<BoonId, BoonRarity> p in owned)
                    if (SealOfferRules.CanDeepen(SealBoonCatalog.Get(p.Key), p.Value)) options.Add(p.Key);
                if (options.Count == 0) return BuildSeal(usedKeepers);
                BoonId pick = options[rng.Next(options.Count)];
                var so = ScriptableObject.CreateInstance<SealDeepenRewardSO>();
                so.Setup(pick);
                return new DoorInfo { offer = Offer.Deepen, boon = pick, rarity = owned[pick] + 1, reward = so };
            }
            case Offer.Gold:
            {
                RewardDefinitionSO gold = FindLegacy<GoldRewardSO>(legacy);
                return gold != null ? new DoorInfo { offer = Offer.Gold, reward = gold } : null;
            }
            case Offer.Breath:
            {
                PlayerCombat pc = Object.FindAnyObjectByType<PlayerCombat>();
                bool hurt = pc != null && pc.maxHealth > 0f && pc.currentHealth / pc.maxHealth < 0.7f;
                RewardDefinitionSO breath = hurt ? FindLegacy<HealRewardSO>(legacy) : FindLegacy<MaxHealthRewardSO>(legacy);
                if (breath == null) breath = FindLegacy<HealRewardSO>(legacy) ?? (RewardDefinitionSO)FindLegacy<MaxHealthRewardSO>(legacy);
                return breath != null ? new DoorInfo { offer = Offer.Breath, reward = breath } : null;
            }
            case Offer.PreTempo:
            {
                var so = ScriptableObject.CreateInstance<PreTempoRewardSO>();
                so.Setup();
                return new DoorInfo { offer = Offer.PreTempo, reward = so };
            }
        }
        return null;
    }

    private static T FindLegacy<T>(RewardDefinitionSO[] legacy) where T : RewardDefinitionSO
    {
        if (legacy != null) foreach (RewardDefinitionSO r in legacy) if (r is T t) return t;
        return null;
    }

    private static DoorInfo BuildSeal(HashSet<Sealkeeper> usedKeepers)
    {
        // K05: havuz Onsezi oyun kuralina bakar, Ayarlar'daki goruntu tercihine degil.
        bool onsezi = OnseziSystem.RulesActive;
        // Ikiz muhur: iki Muhurdar'dan da armagan varsa ve ikiz alinmamissa.
        foreach (BoonDef d in SealBoonCatalog.All)
        {
            if (!d.IsTwin || owned.ContainsKey(d.id) || usedKeepers.Contains(d.keeper)) continue;
            if (!OwnsFrom(d.keeper) || !OwnsFrom(d.partner) || rng.NextDouble() > TwinChance) continue;
            usedKeepers.Add(d.keeper);
            return SealInfo(d.id, BoonRarity.Destansi);
        }
        var keepers = new List<Sealkeeper>();
        for (int k = 0; k < 4; k++) if (!usedKeepers.Contains((Sealkeeper)k)) keepers.Add((Sealkeeper)k);
        while (keepers.Count > 0)
        {
            Sealkeeper k = keepers[rng.Next(keepers.Count)];
            keepers.Remove(k);
            var boons = new List<BoonId>();
            foreach (BoonDef d in SealBoonCatalog.All)
                if (d.keeper == k && SealOfferRules.InSealPool(d, owned.ContainsKey(d.id), onsezi)) boons.Add(d.id);
            if (boons.Count == 0) continue;
            usedKeepers.Add(k);
            return SealInfo(boons[rng.Next(boons.Count)], RollRarity(k));
        }
        return null;
    }

    private static DoorInfo SealInfo(BoonId id, BoonRarity rarity)
    {
        var so = ScriptableObject.CreateInstance<SealBoonRewardSO>();
        so.Setup(id, rarity, VisionTier);
        return new DoorInfo { offer = Offer.Seal, boon = id, rarity = rarity, reward = so };
    }

    private static bool OwnsFrom(Sealkeeper k)
    {
        foreach (BoonId id in owned.Keys)
        {
            BoonDef d = SealBoonCatalog.Get(id);
            if (d != null && !d.IsTwin && d.keeper == k) return true;
        }
        return false;
    }

    /// <summary>Zar + olgunluk: olgunluk her kademede bir nadirlik basamagi ekler (Efsane tavan).</summary>
    public static BoonRarity RollRarity(Sealkeeper k)
    {
        double r = rng.NextDouble();
        int baseStep = r < BaseRare ? 2 : r < BaseRare + BaseUncommon ? 1 : 0;
        return (BoonRarity)Mathf.Min(3, baseStep + maturity[(int)k]);
    }

    /// <summary>Kapi secildi (RewardDoor.UseDoor): gorulup secilmeyen Muhurdar'larin olgunlugu artar; On-Tempo bekler.</summary>
    public static void OnDoorChosen(RewardDoor chosen)
    {
        doors.TryGetValue(chosen, out DoorInfo picked);
        foreach (KeyValuePair<RewardDoor, DoorInfo> pair in doors)
        {
            if (pair.Key == chosen || pair.Value.offer != Offer.Seal) continue;
            BoonDef d = SealBoonCatalog.Get(pair.Value.boon);
            if (d == null || d.IsTwin) continue;
            if (picked != null && picked.offer == Offer.Seal && SealBoonCatalog.Get(picked.boon)?.keeper == d.keeper) continue;
            maturity[(int)d.keeper] = Mathf.Min(MaxMaturity, maturity[(int)d.keeper] + 1);
        }
        if (picked != null && picked.offer == Offer.PreTempo) preTempoPending = true;
        doors.Clear();
    }
}
