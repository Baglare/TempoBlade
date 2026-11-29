using UnityEngine;

/// <summary>
/// Genel savas kurallari (Docs/design/savas-kurallari.md): butun dusmanlarin ortak uydugu kurallar tek yerde.
/// 1) Baski: tempo, oda zorlugu, karsilasma turu ve elitlikten tek bir 0..1+ deger; dusman bekleme suresi, hareket hizi
///    ve saldiri sirasi sinirini olcekler. Baski UYARI SURELERINI KISALTMAZ (adalet kurali).
/// 2) Adaptif rahatlama: oyuncu bu run'da cok hasar aliyorsa (Savas Okuyucu) baski hafifce duser.
/// 3) Adil uyari: normal ve agir (kizil) saldirilar icin en kisa uyari suresi.
/// 4) Parry'lenen dusmanin varsayilan sendelemesi (ozel tepkisi olmayan dusmanlar ve perk'ler icin).
/// Asset yoksa kod varsayilanlari kullanilir; "TempoBlade/Savas Kurallari/Ayar Asset'ini Olustur" ile Resources'a kurulur.
/// Varsayilanlar bugunku oynanisi buyuk olcude korur: T0 normal odada baski 0 -> carpanlar 1.
/// </summary>
[CreateAssetMenu(menuName = "TempoBlade/Combat Rules", order = 112)]
public class CombatRulesSO : ScriptableObject
{
    public const string ResourcePath = "CombatRules";

    [Header("Baski kaynaklari (toplanir)")]
    [Tooltip("Tempo kademesine gore baski (T0, T1, T2, T3).")]
    public float[] pressureByTier = { 0f, 0.15f, 0.35f, 0.6f };
    [Tooltip("Oda zorluguna gore (Easy, Normal, Hard).")]
    public float[] pressureByDifficulty = { -0.15f, 0f, 0.2f };
    [Tooltip("Karsilasma turune gore (Normal, Elite, MiniBoss, Boss).")]
    public float[] pressureByEncounter = { 0f, 0.1f, 0.15f, 0.2f };
    [Tooltip("Elit dusmanin kendi baskisina eklenir.")]
    public float elitePressureBonus = 0.15f;
    public float maxPressure = 1.2f;

    [Header("Baskinin etkileri (baski 1'deki deger; 0'da 1)")]
    [Tooltip("Dusman bekleme suresi carpani (kucuk = daha sik saldiri).")]
    public float cooldownAtFullPressure = 0.8f;
    [Tooltip("Dusman hareket hizi carpani.")]
    public float moveSpeedAtFullPressure = 1.1f;
    [Tooltip("Bu baskinin ustunde yakin dovus saldiri sirasina +1 yer.")]
    public float extraMeleeSlotAbovePressure = 0.85f;

    [Header("Adaptif rahatlama (Savas Okuyucu)")]
    public bool adaptiveRelief = true;
    [Tooltip("Run icinde tehdit basina hasar orani bu degerin ustundeyse rahatlama baslar.")]
    [Range(0f, 1f)] public float struggleThreshold = 0.35f;
    [Tooltip("Hasar orani 1 iken baskidan dusulen en cok miktar.")]
    public float maxRelief = 0.35f;
    [Tooltip("Rahatlama icin gereken en az tehdit sayisi (gurultuye karsi).")]
    public int minThreatsForRelief = 8;

    [Header("Adil uyari (baski bunlari asla kisaltmaz)")]
    [Tooltip("Normal saldirinin en kisa uyari suresi (sn).")]
    public float minWindup = 0.22f;
    [Tooltip("Agir (kizil, parry'lenemez) saldirinin en kisa uyari suresi (sn).")]
    public float minHeavyWindup = 0.35f;

    [Header("Parry'lenen dusman")]
    [Tooltip("Normal dusman parry'lenince sendeleme (sn).")]
    public float parriedStunSeconds = 0.45f;
    [Tooltip("Boss parry'lenince kisa kesilme (sn).")]
    public float parriedBossInterruptSeconds = 0.25f;

    [Header("F3 Savas Direktoru (tehdit butcesi)")]
    [Tooltip("Karsilasma turune gore ayni anda tehdit kapasitesi ve saldiran sayisi (belge 10.3).")]
    public DirectorBudgetRules director = new DirectorBudgetRules();

    [Header("F3 Oda yogunlugu (calisma ani; asset'lere dokunmaz)")]
    public EncounterDensityRules density = new EncounterDensityRules();
    [Tooltip("Sinifa gore can/hasar carpani (Normal, Elit, MiniBoss, Boss). Yogunluk acikken uygulanir.")]
    public EnemyClassTuning classTuning = new EnemyClassTuning();
    [Tooltip("Az dusman = az altin olmasin: kalan dusmanlarin altini oda toplamini koruyacak sekilde arttirilir.")]
    public bool preserveRoomGold = true;

    [Header("Duello karsilasmasi (tek guclu dusman)")]
    [Tooltip("Normal odanin ilk dalgasi yerine tek Elit duellocu (Duelist, Warden, Berserker, Assassin). Katilan oda ya da tohumlu olasilik.")]
    public DuelEncounterRules duel = new DuelEncounterRules();
    [Tooltip("Duello adayinin dalga girdisinde elit profili yoksa kullanilacak profil (bos = o aday duello olamaz).")]
    public EliteProfileSO duelFallbackEliteProfile;

    [Header("F3 Gard ve Denge")]
    [Tooltip("Gardi olmayan hedefte gard kirma (ezici carpisma, Vurgu) yerine azami dengenin bu orani denge hasari.")]
    [Range(0f, 1f)] public float guardlessBreakFraction = 0.6f;
    [Tooltip("Kazanilan carpisma: gard ya da dengeye azami degerin bu orani.")]
    [Range(0f, 1f)] public float clashWonFraction = 0.35f;
    [Tooltip("Celik Yankisi sok dalgasi: azami dengenin bu orani.")]
    [Range(0f, 1f)] public float clashEchoFraction = 0.3f;
    [Tooltip("Gard kirilinca acik kalma suresi carpani (Normal, Elit, MiniBoss, Boss); taban 1.3 sn.")]
    public float[] guardBrokenSecondsByClass = { 1.3f, 1.1f, 0.8f, 0.6f };
    [Tooltip("Gard toparlandiktan sonra yeniden kirilamama suresi (gard kilidi yok).")]
    public float[] guardRebreakLockByClass = { 0f, 2.5f, 4f, 6f };
    [Tooltip("Bir denge kirilmasi bittikten sonra ikinci kirilmaya en az sure (devamli sersemletme yok).")]
    public float[] balanceBreakGapByClass = { 0f, 2f, 5f, 8f };

    public float ByClass(float[] table, EnemyCombatClass c, float fallback)
    {
        if (table == null || table.Length == 0) return fallback;
        return table[Mathf.Clamp((int)c, 0, table.Length - 1)];
    }

    public float Sum(float[] table, int index)
    {
        if (table == null || table.Length == 0) return 0f;
        return table[Mathf.Clamp(index, 0, table.Length - 1)];
    }
}

/// <summary>Genel savas kurallarina tek erisim noktasi.</summary>
public static class CombatRules
{
    private static CombatRulesSO cached;
    private static int cachedFrame = -1;
    private static float cachedPressure;
    private static float cachedRelief;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        cachedFrame = -1;
    }

    public static CombatRulesSO Asset
    {
        get
        {
            if (cached == null)
            {
                cached = Resources.Load<CombatRulesSO>(CombatRulesSO.ResourcePath);
                if (cached == null)
                {
                    cached = ScriptableObject.CreateInstance<CombatRulesSO>();
                    cached.hideFlags = HideFlags.DontSave;
                }
            }
            return cached;
        }
    }

    /// <summary>Odanin genel baskisi (rahatlama dusulmus). Karede bir hesaplanir.</summary>
    public static float RoomPressure
    {
        get
        {
            Refresh();
            return cachedPressure;
        }
    }

    /// <summary>Adaptif rahatlama miktari (izleme ve belge icin).</summary>
    public static float Relief
    {
        get
        {
            Refresh();
            return cachedRelief;
        }
    }

    /// <summary>Bu dusmanin baskisi (oda baskisi + elit bonusu).</summary>
    public static float PressureFor(EnemyBase enemy)
    {
        float p = RoomPressure;
        if (enemy != null && enemy.IsElite)
            p += Asset.elitePressureBonus;
        return Mathf.Clamp(p, 0f, Asset.maxPressure);
    }

    public static float CooldownMultiplier(EnemyBase enemy)
    {
        return Mathf.Max(0.1f, Mathf.LerpUnclamped(1f, Asset.cooldownAtFullPressure, PressureFor(enemy)));
    }

    public static float MoveSpeedMultiplier(EnemyBase enemy)
    {
        return Mathf.Max(0.1f, Mathf.LerpUnclamped(1f, Asset.moveSpeedAtFullPressure, PressureFor(enemy)));
    }

    public static int ExtraMeleeSlots => RoomPressure >= Asset.extraMeleeSlotAbovePressure ? 1 : 0;

    /// <summary>Adalet kurali: uyari suresi bu tabanin altina inemez.</summary>
    public static float FairWindup(float seconds, bool heavy = false)
    {
        return Mathf.Max(seconds, heavy ? Asset.minHeavyWindup : Asset.minWindup);
    }

    public static float ParriedStun(EnemyBase enemy)
    {
        return enemy != null && enemy.CombatClass == EnemyCombatClass.Boss
            ? Asset.parriedBossInterruptSeconds
            : Asset.parriedStunSeconds;
    }

    private static void Refresh()
    {
        if (cachedFrame == Time.frameCount)
            return;
        cachedFrame = Time.frameCount;

        CombatRulesSO rules = Asset;
        float p = 0f;
        if (TempoManager.Instance != null)
            p += rules.Sum(rules.pressureByTier, (int)TempoManager.Instance.CurrentTier);

        RoomSO room = RoomManager.Instance != null ? RoomManager.Instance.currentRoomData : null;
        if (room != null)
        {
            p += rules.Sum(rules.pressureByDifficulty, (int)room.difficulty);
            p += rules.Sum(rules.pressureByEncounter, (int)room.encounterType);
        }

        cachedRelief = 0f;
        PlayerStyleAnalyzer analyzer = PlayerStyleAnalyzer.Instance;
        if (rules.adaptiveRelief && analyzer != null)
        {
            PlayerStyleProfile run = analyzer.RunProfile;
            if (run.threatsSeen >= rules.minThreatsForRelief && run.hitRate.samples > 0f)
            {
                float over = Mathf.InverseLerp(rules.struggleThreshold, 1f, run.hitRate.mean);
                cachedRelief = over * rules.maxRelief;
            }
        }

        cachedPressure = Mathf.Clamp(p - cachedRelief, 0f, rules.maxPressure);
    }
}
