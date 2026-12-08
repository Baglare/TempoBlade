using System;
using System.Collections.Generic;

/// <summary>Yogunluk katmaninin bildigi karsilasma turleri (EncounterType ile ayni sira; saf kalmasi icin ayri).</summary>
public enum DensityEncounter
{
    Normal = 0,
    Elite = 1,
    MiniBoss = 2,
    Boss = 3,
}

/// <summary>
/// V3 P7 karsilasma yogunlugu turu (tasarim 6.3): duello 1 yetenekli, teknik 3-5 guclu, karma 6-10 farkli (yaygin hedef),
/// kalabalik 10-18 zayif/destek dusman. Dalga basina eszamanli karsilasmanin buyuklugu.
/// </summary>
public enum DensityKind
{
    Duel = 0,
    Technical = 1,
    Mixed = 2,
    Crowd = 3,
}

/// <summary>RoomSO'daki yogunluk tercihi: Auto = karsilasma turunden turetilir (normal oda karma, elit/boss oncesi teknik).</summary>
public enum RoomDensityKind
{
    Auto = 0,
    Technical = 1,
    Mixed = 2,
    Crowd = 3,
}

/// <summary>
/// Oda yogunlugu kurallari (belge 7.1): duello 1, normal 2-4, zorlu 3-5, elit 1 + 0-2 destekci, nadir kalabalik 6-10,
/// boss 1 + duruma bagli destekci. Degerler CombatRulesSO icinde durur (asset yoksa bu kod varsayilanlari).
/// Saf C#: RoomManager ve editor menusu ayni hesabi kullanir.
/// V3 P7: hedef sayilar yogunluk turunden (kindMinV3 / kindMaxV3) gelir; V2'nin butun odalari 3-4 dusmana kucultme kurali
/// (normalFirstWave / normalLaterWave / crowdMin..Max / maxWaves) artik okunmaz.
/// </summary>
[Serializable]
public class EncounterDensityRules
{
    // ═════════════ V3 P7 (yeni alanlar; asistan varsayimi, oynanarak ayarlanir) ═════════════
    /// <summary>Yogunluk turu basina dalga hedefi araligi: Duello, Teknik, Karma, Kalabalik (zorluk araligin icinde secer).</summary>
    public int[] kindMinV3 = { 1, 3, 6, 10 };
    public int[] kindMaxV3 = { 1, 5, 10, 18 };
    /// <summary>Dalga ust siniri (0 = sinir yok): Normal, Elit, MiniBoss, Boss. Dalgalar buyudu: oda toplami olculu kalsin.</summary>
    public int[] maxWavesV3 = { 2, 2, 0, 0 };
    /// <summary>Nadir kalabalik: normal odanin son dalgasi bu olasilikla (tohumlu), dalga planinda en az crowdMinPlannedV3 varsa.</summary>
    public float crowdChanceV3 = 0.15f;
    public int crowdMinPlannedV3 = 10;
    /// <summary>Karma odanin ilk dalgasi araligin alt yarisindan (ogretici giris): alt sinir + zorluk.</summary>
    public bool mixedFirstWaveLowV3 = true;
    /// <summary>Kucultulen dalganin dusman basi olum odulu (XP) carpaninin ust siniri (oda toplami korunur; duello tek dusman).</summary>
    public float maxKillRewardScaleV3 = 3f;

    // ── V2: enabled ve bossSupporters okunur; asagidaki diger V2 sayilari (normalFirstWave, normalLaterWave,
    // eliteSupporters, bossPreludeWave, crowd*, maxWaves) V3 kuralini surmez ──
    /// <summary>Calisma aninda dalga planini hedef yogunluga indir (asset'lere dokunmaz).</summary>
    public bool enabled = true;
    /// <summary>Boss dalgasinda bossun yanindaki destekci ust siniri.</summary>
    public int bossSupporters = 1;
    public int crowdMin = 6;
    /// <summary>Kalabalik dalga icin planda en az bu kadar dusman olmali (kucuk odalar kalabaliklasmaz).</summary>
    public int crowdMinPlanned = 12;

    public int Pick(int[] table, int index, int fallback)
    {
        if (table == null || table.Length == 0) return fallback;
        return table[Math.Max(0, Math.Min(table.Length - 1, index))];
    }
}

/// <summary>
/// "Duello" karsilasmasi (dalga 1 notu: tek guclu dusman icin karsilasma turu yoktu). Normal odanin ILK dalgasi, 2-3 dusman
/// yerine duelloya yatkin turden (Duelist, Warden, Berserker, Assassin) TEK bir Elit olur. Kapali varsayilan: yalniz odasi
/// adiyla katilan (optInRooms) ya da kucuk, oda + run sirasindan tohumlu olasilikla (chance). Altin ayni yoldan korunur
/// (dalganin payi tek dusmana). Elit profili yoksa (dalga girdisinde ve yedekte) duello olmaz.
/// </summary>
[Serializable]
public class DuelEncounterRules
{
    public bool enabled = true;
    /// <summary>Normal odanin ilk dalgasinin duello olma olasiligi (tohumlu). 0 = yalniz katilan odalar.</summary>
    public float chance = 0.08f;
    /// <summary>Run'da en az bu kadar oda temizlenmeden tohumlu duello yok (ilk odalar ogretici kalsin).</summary>
    public int minRoomsCleared = 2;
    /// <summary>Bu adli odalar (RoomSO asset adi ya da roomName) ilk dalgada her zaman duello ister.</summary>
    public string[] optInRooms = new string[0];
    /// <summary>Duellocunun ek can carpani (sinif carpaninin ustune; tek dusman birkac anlamli alisveris sursun).</summary>
    public float healthMultiplier = 1.25f;
    /// <summary>Duellocunun ek hasar carpani.</summary>
    public float damageMultiplier = 1f;

    public bool OptedIn(string assetName, string roomName)
    {
        if (optInRooms == null) return false;
        for (int i = 0; i < optInRooms.Length; i++)
        {
            string n = optInRooms[i];
            if (string.IsNullOrEmpty(n)) continue;
            if (string.Equals(n, assetName, StringComparison.OrdinalIgnoreCase) || string.Equals(n, roomName, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}

/// <summary>
/// Sinifa gore can/hasar carpani. V2 kucultmenin telafisiydi (normal x1.3 can); V3 P7 odalar kuculmedigi icin normal
/// dusman tabana doner (healthMultiplierV3), kalabalik dalganin dusmanlari zayiftir (crowd carpani, tasarim 6.3
/// "kalabalik 10-18 zayif/destek"). Eski diziler okunmaz.
/// </summary>
[Serializable]
public class EnemyClassTuning
{
    /// <summary>V2 (okunmaz): Normal, Elite, MiniBoss, Boss.</summary>
    public float[] healthMultiplier = { 1.3f, 1.15f, 1f, 1f };
    public float[] damageMultiplier = { 1.15f, 1.05f, 1f, 1f };

    /// <summary>V3: Normal, Elite, MiniBoss, Boss.</summary>
    public float[] healthMultiplierV3 = { 1f, 1.15f, 1f, 1f };
    public float[] damageMultiplierV3 = { 1f, 1.05f, 1f, 1f };
    /// <summary>V3 kalabalik dalgada normal sinif dusmanin can / hasar carpani (elit ve boss etkilenmez).</summary>
    public float crowdHealthMultiplierV3 = 0.8f;
    public float crowdDamageMultiplierV3 = 0.9f;

    public float Health(int combatClass) { return Pick(healthMultiplierV3, combatClass); }
    public float Damage(int combatClass) { return Pick(damageMultiplierV3, combatClass); }

    /// <summary>Yogunluk turuyle: kalabalik dalgada normal dusman zayif.</summary>
    public float Health(int combatClass, DensityKind kind)
    {
        float v = Health(combatClass);
        return kind == DensityKind.Crowd && combatClass == 0 ? v * Positive(crowdHealthMultiplierV3) : v;
    }

    public float Damage(int combatClass, DensityKind kind)
    {
        float v = Damage(combatClass);
        return kind == DensityKind.Crowd && combatClass == 0 ? v * Positive(crowdDamageMultiplierV3) : v;
    }

    private static float Positive(float v) { return v > 0.01f ? v : 1f; }

    private static float Pick(float[] t, int i)
    {
        if (t == null || t.Length == 0) return 1f;
        float v = t[Math.Max(0, Math.Min(t.Length - 1, i))];
        return v > 0.01f ? v : 1f;
    }
}

/// <summary>
/// Savas Direktoru tehdit butcesi (belge 10.3). V3 P7 (tasarim 6.2): kapasite eszamanli tehdit KARMASIKLIGINI olcer
/// (ThreatComplexity: basit 1, zincir / agir 2, alan / ozel 3, farkli yonden agir ve ozel ortusme +1); 2-3 basit tehdit ya
/// da tek karmasik tehdit sigar. Saldirgan siniri yalniz yumusak guvenlik tavanidir. Boss ve menzilliler butce icindedir
/// (oncelikli kira). Kod varsayilanlari gecerli (CombatRules.asset bu alanlari serilestirmez); eski diziler okunmaz.
/// </summary>
[Serializable]
public class DirectorBudgetRules
{
    /// <summary>V2 (okunmaz): Normal, Elit, MiniBoss, Boss.</summary>
    public int[] capacity = { 3, 4, 4, 4 };
    public int[] maxAttackers = { 2, 3, 3, 3 };

    // ═════════════ V3 P7 (yeni alanlar; asistan varsayimi) ═════════════
    /// <summary>Karmasiklik kapasitesi: Normal, Elit, MiniBoss, Boss. Zor odada +hardCapacityBonusV3.</summary>
    public int[] capacityV3 = { 4, 5, 5, 6 };
    /// <summary>Yumusak saldirgan tavani (karmasiklik asil sinirdir): Normal, Elit, MiniBoss, Boss.</summary>
    public int[] maxAttackersV3 = { 3, 3, 3, 4 };
    public int hardCapacityBonusV3 = 1;
    /// <summary>Kalabalik (10-18 zayif dusman): daha cok basit tehdit ayni anda, yine karmasiklikla sinirli.</summary>
    public int crowdCapacityV3 = 5;
    public int crowdMaxAttackersV3 = 4;
    /// <summary>Tehdit karmasikligi maliyetleri.</summary>
    public ThreatComplexityRules complexity = new ThreatComplexityRules();
    /// <summary>Kalabalik rolleri (baskici, kusatici, cezalandirici, alan, destekci).</summary>
    public EncounterRoleRules roles = new EncounterRoleRules();
    /// <summary>Art arda iki agir/alan saldirisi arasinda en az (sn).</summary>
    public float heavyGapSeconds = 0.6f;
    /// <summary>Sira bekleyen dusmanin kacis yolunu kapatirken birakmasi gereken en kucuk bosluk (derece).</summary>
    public float minEscapeGapDegrees = 70f;
    /// <summary>Kacis yolu hesabinda sayilan yaricap (oyuncudan).</summary>
    public float escapeRadius = 4.5f;

    /// <summary>V3 karmasiklik kapasitesi (crowd: kalabalik yogunluk turu).</summary>
    public int Capacity(DensityEncounter e, int difficulty, bool crowd)
    {
        int c = crowd ? crowdCapacityV3 : PickInt(capacityV3, (int)e, 4);
        if (difficulty >= 2) c += hardCapacityBonusV3;
        return Math.Max(1, c);
    }

    public int MaxAttackers(DensityEncounter e, bool crowd)
    {
        if (crowd) return Math.Max(1, crowdMaxAttackersV3);
        return Math.Max(1, PickInt(maxAttackersV3, (int)e, 3));
    }

    /// <summary>Yogunluk turuyle (Kalabalik kendi kapasitesini alir; Duello / Teknik / Karma karsilasma turunun degeri).</summary>
    public int Capacity(DensityEncounter e, int difficulty, DensityKind kind) { return Capacity(e, difficulty, kind == DensityKind.Crowd); }
    public int MaxAttackers(DensityEncounter e, DensityKind kind) { return MaxAttackers(e, kind == DensityKind.Crowd); }

    private static int PickInt(int[] t, int i, int fallback)
    {
        if (t == null || t.Length == 0) return fallback;
        return t[Math.Max(0, Math.Min(t.Length - 1, i))];
    }
}

public struct DensityEntry
{
    /// <summary>Dusman turu (EnemySO adi). Cesitlilik buna gore korunur.</summary>
    public string typeKey;
    /// <summary>Elit, mini boss ya da boss: her zaman korunur.</summary>
    public bool mustKeep;
    public bool isBoss;
    public bool isElite;
    public int goldDrop;
}

/// <summary>Saf yogunluk hesaplari: hangi dusmanlar ve hangi dalgalar kalir, altin nasil dagitilir.</summary>
public static class EncounterDensity
{
    /// <summary>
    /// Bu dalganin hedef sayisi. planIndex: kalan dalgalar icindeki sira. crowd: nadir kalabalik dalga.
    /// Donus en az korunmasi zorunlu olanlarin sayisidir (elit/boss asla atilmaz).
    /// </summary>
    public static int TargetCount(EncounterDensityRules r, DensityEncounter e, int difficulty, int planIndex,
        IList<DensityEntry> entries, bool crowd)
    {
        return TargetCount(r, e, difficulty, planIndex, entries, crowd, RoomDensityKind.Auto);
    }

    /// <summary>
    /// V3: boss dalgasi boss + bossSupporters; diger dalgalar yogunluk turunun hedefi (KindOf / KindTarget). RoomSO tercihi
    /// (roomKind) Auto disindaysa karsilasma turunun yerine gecer.
    /// </summary>
    public static int TargetCount(EncounterDensityRules r, DensityEncounter e, int difficulty, int planIndex,
        IList<DensityEntry> entries, bool crowd, RoomDensityKind roomKind)
    {
        if (r == null) r = new EncounterDensityRules();
        int keep = 0, bosses = 0;
        if (entries != null)
            for (int i = 0; i < entries.Count; i++) { if (entries[i].mustKeep) keep++; if (entries[i].isBoss) bosses++; }
        int target = bosses > 0 ? bosses + Math.Max(0, r.bossSupporters) : KindTarget(r, KindOf(e, crowd, roomKind), difficulty, planIndex);
        return Math.Max(keep, Math.Max(1, target));
    }

    /// <summary>
    /// V3 P7 yogunluk turu (tasarim 6.3): kalabalik dalga Kalabalik; elit / mini boss odasi ve boss on dalgasi Teknik;
    /// normal oda Karma (yaygin hedef). RoomSO tercihi (Auto disi) kalabalik zarindan sonra gelir.
    /// </summary>
    public static DensityKind KindOf(DensityEncounter e, bool crowd, RoomDensityKind roomKind)
    {
        if (crowd) return DensityKind.Crowd;
        switch (roomKind)
        {
            case RoomDensityKind.Technical: return DensityKind.Technical;
            case RoomDensityKind.Mixed: return DensityKind.Mixed;
            case RoomDensityKind.Crowd: return DensityKind.Crowd;
        }
        return e == DensityEncounter.Normal ? DensityKind.Mixed : DensityKind.Technical;
    }

    /// <summary>
    /// Turun araliginda zorluga gore hedef (Kolay alt sinir, Normal orta, Zor ust sinir). Karma odanin ilk dalgasi alt
    /// sinir + zorluk (ogretici giris; mixedFirstWaveLowV3).
    /// </summary>
    public static int KindTarget(EncounterDensityRules r, DensityKind kind, int difficulty, int planIndex)
    {
        if (r == null) r = new EncounterDensityRules();
        int lo = Math.Max(1, r.Pick(r.kindMinV3, (int)kind, 1));
        int hi = Math.Max(lo, r.Pick(r.kindMaxV3, (int)kind, lo));
        int d = Math.Max(0, Math.Min(2, difficulty));
        if (kind == DensityKind.Mixed && planIndex <= 0 && r.mixedFirstWaveLowV3) return Math.Min(hi, lo + d);
        return lo + (int)Math.Round((hi - lo) * d / 2.0, MidpointRounding.AwayFromZero);
    }

    /// <summary>Dalga ust siniri (V3): karsilasma turune gore; 0 = sinir yok.</summary>
    public static int WaveCap(EncounterDensityRules r, DensityEncounter e)
    {
        if (r == null) r = new EncounterDensityRules();
        return r.Pick(r.maxWavesV3, (int)e, 0);
    }

    /// <summary>
    /// Kucultulen dalganin dusman basi olum odulu carpani: plannedShare (dalganin oda XP payi, dusman esdegeri) / kalan
    /// dusman; 1'in altina inmez (buyuyen oda odulu sisirmez), maxScale ile sinirli.
    /// </summary>
    public static float KillRewardScale(int plannedShare, int kept, float maxScale)
    {
        if (kept <= 0 || plannedShare <= kept) return 1f;
        float s = plannedShare / (float)kept;
        return Math.Min(Math.Max(1f, maxScale), s);
    }

    /// <summary>
    /// Deterministik secim: once korunmasi zorunlular, sonra ilk gorulme sirasina gore her turden birer tane
    /// (cesitlilik), sonra ayni sirayla tur tur dolasarak hedefe kadar. Donen indeksler planin ozgun sirasindadir.
    /// </summary>
    public static List<int> Select(IList<DensityEntry> entries, int target)
    {
        List<int> chosen = new List<int>();
        if (entries == null || entries.Count == 0) return chosen;
        if (target >= entries.Count)
        {
            for (int i = 0; i < entries.Count; i++) chosen.Add(i);
            return chosen;
        }

        bool[] taken = new bool[entries.Count];
        int count = 0;
        for (int i = 0; i < entries.Count; i++)
            if (entries[i].mustKeep) { taken[i] = true; count++; }

        // Tur sirasi: ilk gorulme.
        List<string> order = new List<string>();
        Dictionary<string, List<int>> byType = new Dictionary<string, List<int>>();
        for (int i = 0; i < entries.Count; i++)
        {
            string k = entries[i].typeKey ?? string.Empty;
            List<int> list;
            if (!byType.TryGetValue(k, out list)) { list = new List<int>(); byType[k] = list; order.Add(k); }
            if (!taken[i]) list.Add(i);
        }

        // Korunanlarin turleri zaten temsil ediliyor sayilir.
        HashSet<string> represented = new HashSet<string>();
        for (int i = 0; i < entries.Count; i++) if (taken[i]) represented.Add(entries[i].typeKey ?? string.Empty);

        int round = 0;
        while (count < target)
        {
            bool any = false;
            for (int t = 0; t < order.Count && count < target; t++)
            {
                string k = order[t];
                if (round == 0 && represented.Contains(k)) continue;
                List<int> list = byType[k];
                if (list.Count == 0) continue;
                int idx = list[0];
                list.RemoveAt(0);
                taken[idx] = true;
                count++;
                any = true;
            }
            round++;
            if (!any && round > 1) break;
        }

        for (int i = 0; i < entries.Count; i++) if (taken[i]) chosen.Add(i);
        return chosen;
    }

    /// <summary>
    /// Dalga ust siniri: ilk ve son dalga hep kalir, aradakiler esit aralikla secilir. cap &lt;= 0 ise hepsi.
    /// mustKeepWave (boss dalgasi gibi) isaretli dalgalar her zaman kalir.
    /// </summary>
    public static List<int> SelectWaves(int waveCount, int cap, IList<bool> mustKeepWave = null)
    {
        List<int> result = new List<int>();
        if (waveCount <= 0) return result;
        if (cap <= 0 || cap >= waveCount)
        {
            for (int i = 0; i < waveCount; i++) result.Add(i);
            return result;
        }

        SortedSet<int> set = new SortedSet<int>();
        if (mustKeepWave != null)
            for (int i = 0; i < waveCount && i < mustKeepWave.Count; i++) if (mustKeepWave[i]) set.Add(i);
        set.Add(waveCount - 1);
        if (cap >= 2) set.Add(0);
        int slots = Math.Max(cap, set.Count);
        if (slots > 2)
        {
            for (int s = 1; s < slots - 1 && set.Count < slots; s++)
            {
                int idx = (int)Math.Round(s * (waveCount - 1) / (double)(slots - 1));
                if (!set.Add(idx))
                {
                    // Cakisma: en yakin bos dalga.
                    for (int d = 1; d < waveCount && set.Count < slots; d++)
                    {
                        if (idx + d < waveCount && set.Add(idx + d)) break;
                        if (idx - d >= 0 && set.Add(idx - d)) break;
                    }
                }
            }
        }
        result.AddRange(set);
        return result;
    }

    /// <summary>
    /// Toplam altini kalan dusmanlara agirliklariyla (kendi goldDrop'lari) dagitir; en buyuk kalan yontemi, toplam tam tutar.
    /// Agirliklarin hepsi 0 ise esit dagitir.
    /// </summary>
    public static int[] DistributeGold(IList<int> weights, int total)
    {
        int n = weights != null ? weights.Count : 0;
        int[] result = new int[n];
        if (n == 0 || total <= 0) return result;
        double sum = 0;
        for (int i = 0; i < n; i++) sum += Math.Max(0, weights[i]);
        double[] exact = new double[n];
        int given = 0;
        for (int i = 0; i < n; i++)
        {
            double w = sum > 0 ? Math.Max(0, weights[i]) / sum : 1.0 / n;
            exact[i] = total * w;
            result[i] = (int)Math.Floor(exact[i]);
            given += result[i];
        }
        while (given < total)
        {
            int best = 0;
            double bestFrac = -1;
            for (int i = 0; i < n; i++)
            {
                double frac = exact[i] - result[i];
                if (frac > bestFrac + 1e-9) { bestFrac = frac; best = i; }
            }
            result[best]++;
            exact[best] = result[best]; // ayni dusman ikinci kez almasin
            given++;
        }
        return result;
    }

    /// <summary>
    /// Oda altininin kalan dalgalara tek seferde, toplami tam tutarak dagitimi (DistributeGold). keptWaves: calisacak
    /// dalga indeksleri; waveGold: her dalganin ozgun altini (agirlik); spawnable: dalga gercekten dusman dogurabilir mi
    /// (bos/gecersiz dalga pay almaz). Donus: kept sirasiyla dalga hedefleri. Hic dogurabilen dalga yoksa hepsi 0.
    /// </summary>
    public static int[] WaveGoldTargets(IList<int> keptWaves, IList<int> waveGold, IList<bool> spawnable, int total)
    {
        int n = keptWaves != null ? keptWaves.Count : 0;
        int[] result = new int[n];
        if (n == 0 || total <= 0) return result;
        List<int> idx = new List<int>();
        List<int> weights = new List<int>();
        for (int i = 0; i < n; i++)
        {
            int w = keptWaves[i];
            bool ok = spawnable == null || (w >= 0 && w < spawnable.Count && spawnable[w]);
            if (!ok) continue;
            idx.Add(i);
            weights.Add(waveGold != null && w >= 0 && w < waveGold.Count ? Math.Max(0, waveGold[w]) : 0);
        }
        if (idx.Count == 0) return result;
        int[] shares = DistributeGold(weights, total);
        for (int k = 0; k < idx.Count; k++) result[idx[k]] = shares[k];
        return result;
    }

    /// <summary>
    /// Dalganin dagitacagi altin: kendi hedefi + onceki bos dalgalardan devreden pay. Dalga kimseyi dogurmuyorsa
    /// (spawnCount 0) pay kaybolmaz, devreye eklenir ve 0 doner; doguruyorsa devir sifirlanir.
    /// </summary>
    public static int ResolveWaveGold(int waveTarget, ref int carry, int spawnCount)
    {
        int gold = Math.Max(0, waveTarget) + Math.Max(0, carry);
        if (spawnCount <= 0) { carry = gold; return 0; }
        carry = 0;
        return gold;
    }

    /// <summary>Nadir kalabalik: oda tohumu (RoomSeed: oda adi + run sirasi + kosu tohumu) ile deterministik.</summary>
    public static bool IsCrowd(EncounterDensityRules r, DensityEncounter e, int seed, bool isLastWave, int plannedCount)
    {
        if (r == null || e != DensityEncounter.Normal || !isLastWave || plannedCount < r.crowdMinPlannedV3) return false;
        if (r.crowdChanceV3 <= 0f) return false;
        return Roll01(seed) < r.crowdChanceV3;
    }

    /// <summary>Duello tohumu kalabaliktan ayri bir akistir (ayni oda ikisini birden secmesin diye ayri zar).</summary>
    public const int DuelSeedSalt = 0x5D1E;

    /// <summary>
    /// Bu dalga duello mu: yalniz Normal oda, ilk dalga (planIndex 0), kalabalik degil, dalgada baska zorunlu (elit/boss)
    /// yok ve duelloya uygun aday var. Katilan oda her zaman; digerleri minRoomsCleared sonrasi tohumlu olasilikla.
    /// </summary>
    public static bool IsDuel(DuelEncounterRules r, DensityEncounter e, int seed, int planIndex, bool optIn, int roomsCleared,
        bool hasCandidate, bool hasMustKeep, bool crowd)
    {
        if (r == null || !r.enabled || e != DensityEncounter.Normal || planIndex != 0 || crowd || hasMustKeep || !hasCandidate) return false;
        if (optIn) return true;
        if (r.chance <= 0f || roomsCleared < r.minRoomsCleared) return false;
        return Roll01(seed ^ DuelSeedSalt) < r.chance;
    }

    /// <summary>
    /// Duellocu secimi: duelloya uygun ve elit yapilabilir girdiler arasindan tohumlu biri; yoksa -1. Zaten elit olan aday
    /// onceliklidir (asset'in kendi elit karari korunur).
    /// </summary>
    public static int PickDuelist(IList<bool> duelCapable, IList<bool> canBeElite, IList<bool> alreadyElite, int seed)
    {
        int n = duelCapable != null ? duelCapable.Count : 0;
        List<int> elite = new List<int>();
        List<int> pool = new List<int>();
        for (int i = 0; i < n; i++)
        {
            if (!duelCapable[i] || canBeElite == null || i >= canBeElite.Count || !canBeElite[i]) continue;
            pool.Add(i);
            if (alreadyElite != null && i < alreadyElite.Count && alreadyElite[i]) elite.Add(i);
        }
        List<int> from = elite.Count > 0 ? elite : pool;
        if (from.Count == 0) return -1;
        int k = (int)(Roll01(seed ^ (DuelSeedSalt * 3)) * from.Count);
        return from[Math.Max(0, Math.Min(from.Count - 1, k))];
    }

    /// <summary>
    /// Duello yalniz secilen girdiyi tutar: secilen disinda korunmasi gereken (mustKeep: elit, boss) bir girdi varsa duello
    /// IPTAL edilir (inceleme 5, madde 12). true = duello baska bir zorunlu girdiyi dusurur.
    /// </summary>
    public static bool DuelDropsMustKeep(IList<bool> mustKeep, int pick)
    {
        if (mustKeep == null) return false;
        for (int i = 0; i < mustKeep.Count; i++)
            if (i != pick && mustKeep[i]) return true;
        return false;
    }

    // ───────────────────────── kosu tohumu (kaynak kod incelemesi K25) ─────────────────────────

    /// <summary>
    /// Sabit kosu tohumu: otomasyon ve kayit yalitimi bu tohumla kosar. Oda plani yalniz oda adi + kosu icindeki siraya
    /// baglidir (K25 oncesindeki planin aynisi), boylece otomatik senaryolarin oda kurulumu kosudan kosuya degismez.
    /// </summary>
    public const int FixedRunSeed = 0;

    /// <summary>
    /// Odanin yogunluk plani tohumu: oda adi + kosu icindeki sira + kosu tohumu. Ayni uclu her zaman ayni tohumu (ayni
    /// kalabalik / duello zarlarini) verir; kosu tohumu degisince ayni oda ayni sirada baska kurulabilir. Oda sirasi,
    /// boss ve rota buradan etkilenmez (yalniz yogunluk katmaninin zarlari).
    /// </summary>
    public static int RoomSeed(string roomName, int roomsCleared, int runSeed)
    {
        unchecked { return StableHash(roomName) ^ (roomsCleared * 7919) ^ MixRunSeed(runSeed); }
    }

    /// <summary>
    /// Kosu tohumunu oda tohumuna katmadan once dagitir: ardisik ya da yakin kosu tohumlari benzer zar vermesin.
    /// Bire birdir ve 0'i 0'a goturur (sabit tohum plani degistirmez).
    /// </summary>
    public static int MixRunSeed(int runSeed)
    {
        unchecked
        {
            uint h = (uint)runSeed;
            h ^= h >> 16; h *= 0x85EBCA6Bu;
            h ^= h >> 13; h *= 0xC2B2AE35u;
            h ^= h >> 16;
            return (int)h;
        }
    }

    /// <summary>
    /// Yeni kosunun tohumu: otomasyon ve yalitim FixedRunSeed ile kosar; gercek kosu cagiranin urettigi yeni tohumu alir
    /// (0 sabit tohuma ayrildigi icin 1 olur).
    /// </summary>
    public static int NewRunSeed(bool fixedForAutomation, int fresh)
    {
        if (fixedForAutomation) return FixedRunSeed;
        return fresh != FixedRunSeed ? fresh : 1;
    }

    /// <summary>Kararli 0..1 (xorshift).</summary>
    public static float Roll01(int seed)
    {
        uint x = (uint)seed * 2654435761u + 0x9E3779B9u;
        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        return (x & 0xFFFFFF) / (float)0x1000000;
    }

    /// <summary>Basit kararli metin tohumu (string.GetHashCode surumden surume degisebilir).</summary>
    public static int StableHash(string s)
    {
        unchecked
        {
            int h = 23;
            if (s != null) for (int i = 0; i < s.Length; i++) h = h * 31 + s[i];
            return h;
        }
    }
}
