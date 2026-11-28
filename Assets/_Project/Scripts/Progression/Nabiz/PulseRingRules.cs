using System.Collections.Generic;

/// <summary>
/// Nabiz kalpleri icin ortak kurallar: kayit okuma, kilit/plak, uyanis, muhur durumu.
/// Run-yerel sayaclar RunManager'da, kalici durum SaveData'da kalir; run sonunda PulseHeartCommit kalici kayda aktarir.
/// </summary>
public static class PulseRingRules
{
    /// <summary>Insan Kalbi'nin uyanmasi icin gereken savunma basarisi sayisi.</summary>
    public const int HumanAwakenThreshold = 10;

    /// <summary>Iki insan adimi arasindaki en kisa sure (sn).</summary>
    public const float MinHumanStepInterval = 0.15f;

    /// <summary>Insan Cakismasi: adimdan sonra Vurgu saldirisinin baslamasi gereken en uzun sure (sn).</summary>
    public const float HumanConflictWindow = 1.0f;

    /// <summary>
    /// Acilmis halka kapasitesi (yuva ust siniri). Kapasite anahtarlari sonraki dalgada gelir; simdilik her halka 5 yuvaya kadar uzar.
    /// </summary>
    public static int MaxUnlockedSlots(PulseHeart heart) => 5;

    public static PulseRingState GetState(PulseHeart heart)
    {
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data == null) return null;
        if (heart == PulseHeart.Demon)
            return data.pulseRing ?? (data.pulseRing = new PulseRingState());
        return data.humanRing ?? (data.humanRing = new PulseRingState());
    }

    // ---------------------------------------------------------------- uyanis / durum

    public static bool IsHumanAwake()
    {
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        if (data != null && data.humanHeartAwakened) return true;
        return RunManager.Instance != null && RunManager.Instance.runHumanHeartAwakened;
    }

    /// <summary>Kayitli + bu run'daki savunma basarisi sayisi.</summary>
    public static int HumanHeartProgress()
    {
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.data : null;
        int saved = data != null ? data.humanHeartEvents : 0;
        int run = RunManager.Instance != null ? RunManager.Instance.runHumanHeartEvents : 0;
        return saved + run;
    }

    public static bool HasSealBreaker()
    {
        return InventoryService.HasKey(ItemIds.EbeveynMuhru);
    }

    public static bool IsDominant(PulseHeart heart)
    {
        TempoBladeForm form = HeroFormState.Current;
        return (form == TempoBladeForm.Demon && heart == PulseHeart.Demon)
            || (form == TempoBladeForm.Human && heart == PulseHeart.Human);
    }

    /// <summary>Form secilmis ve bu kalp baskin degil (ikincil).</summary>
    public static bool IsSecondary(PulseHeart heart)
    {
        return HeroFormState.Current != TempoBladeForm.None && !IsDominant(heart);
    }

    public static PulseHeartStatus GetStatus(PulseHeart heart)
    {
        if (heart == PulseHeart.Human && !IsHumanAwake()) return PulseHeartStatus.Dormant;
        if (HeroFormState.Current == TempoBladeForm.None || IsDominant(heart)) return PulseHeartStatus.Active;
        return HasSealBreaker() ? PulseHeartStatus.Active : PulseHeartStatus.Sealed;
    }

    /// <summary>Bu kalp Cakisma uretebilir mi: aktif ve (form secilmediyse ya da baskinsa).</summary>
    public static bool CanConflict(PulseHeart heart)
    {
        if (GetStatus(heart) != PulseHeartStatus.Active) return false;
        return HeroFormState.Current == TempoBladeForm.None || IsDominant(heart);
    }

    public static string SealReason(PulseHeart heart)
    {
        TempoBladeForm form = HeroFormState.Current;
        if (form == TempoBladeForm.Demon && heart == PulseHeart.Human)
            return "İblis formunu seçtin; İnsan Kalbi mühürlü. Ebeveynin Mührü ile yeniden açılır.";
        if (form == TempoBladeForm.Human && heart == PulseHeart.Demon)
            return "İnsan formunu seçtin; İblis Kalbi mühürlü. Ebeveynin Mührü ile yeniden açılır.";
        return "Bu kalp mühürlü.";
    }

    // ---------------------------------------------------------------- kilitler

    public static bool IsUnlocked(PulseHeart heart, PulseTokenId id)
    {
        if (id == PulseTokenId.Es) return true;
        PulseRingState state = GetState(heart);
        if (state == null || state.unlockedTokens == null) return false;

        if (state.unlockedTokens.Count == 0)
        {
            // Insan Kalbi uyandi ama baslangic tokenlari henuz yazilmadiysa (run sonunda yazilir) etkin sayilir.
            return heart == PulseHeart.Human && IsHumanAwake() && IsHumanStarter(id);
        }

        for (int i = 0; i < state.unlockedTokens.Count; i++)
            if (PulseTokens.Parse(state.unlockedTokens[i]) == id) return true;
        return false;
    }

    private static bool IsHumanStarter(PulseTokenId id) => id == PulseTokenId.Nefes || id == PulseTokenId.Durus;

    /// <summary>Kalbin acik tokenlari (Es haric), enum sirasinda.</summary>
    public static List<PulseTokenId> UnlockedTokens(PulseHeart heart)
    {
        var list = new List<PulseTokenId>();
        for (int i = 0; i < PulseTokens.All.Length; i++)
        {
            PulseTokenId id = PulseTokens.All[i];
            if (id == PulseTokenId.Es) continue;
            if (IsUnlocked(heart, id)) list.Add(id);
        }
        return list;
    }

    /// <summary>Insan Kalbi uyandiysa ve listesi bossa Nefes + Duruş'u yazar. Kaydetmez. Degisti ise true.</summary>
    public static bool EnsureHumanStarters(SaveData data)
    {
        if (data == null || !data.humanHeartAwakened) return false;
        if (data.humanRing == null) data.humanRing = new PulseRingState();
        if (data.humanRing.unlockedTokens == null) data.humanRing.unlockedTokens = new List<string>();
        bool changed = false;
        string nefes = PulseTokenId.Nefes.ToString();
        string durus = PulseTokenId.Durus.ToString();
        if (!data.humanRing.unlockedTokens.Contains(nefes)) { data.humanRing.unlockedTokens.Add(nefes); changed = true; }
        if (!data.humanRing.unlockedTokens.Contains(durus)) { data.humanRing.unlockedTokens.Add(durus); changed = true; }
        return changed;
    }

    // ---------------------------------------------------------------- plak

    public static bool HasPlak(PulseTokenId id) => InventoryService.GetCount(ItemIds.PlakFor(id.ToString())) > 0;

    /// <summary>Token ilgili kalp listelerinin hepsinde zaten acik mi.</summary>
    public static bool IsFullyUnlocked(PulseTokenId id)
    {
        PulseTokenDefinition d = PulseTokenLibrarySO.Get(id);
        if (d.UsableByDemon && !IsUnlocked(PulseHeart.Demon, id)) return false;
        if (d.UsableByHuman && !IsUnlocked(PulseHeart.Human, id)) return false;
        return true;
    }

    /// <summary>
    /// Bir plak harcar (kalici envanter) ve tokeni ilgili kalp listelerine ekler (Both: ikisine). Hemen kaydeder.
    /// Plak yoksa ya da token zaten acik ise false; hicbir sey degismez.
    /// </summary>
    public static bool TryUnlockWithPlak(PulseTokenId id)
    {
        if (id == PulseTokenId.Es || SaveManager.Instance == null || SaveManager.Instance.data == null) return false;
        if (IsFullyUnlocked(id) || !HasPlak(id)) return false;
        if (!InventoryService.TrySpend(ItemIds.PlakFor(id.ToString()), 1, false)) return false;

        SaveData data = SaveManager.Instance.data;
        PulseTokenDefinition d = PulseTokenLibrarySO.Get(id);
        if (d.UsableByDemon) AddUnlocked(data.pulseRing, id);
        if (d.UsableByHuman) AddUnlocked(data.humanRing, id);
        SaveManager.Instance.Save();
        return true;
    }

    private static void AddUnlocked(PulseRingState state, PulseTokenId id)
    {
        if (state == null) return;
        if (state.unlockedTokens == null) state.unlockedTokens = new List<string>();
        string name = id.ToString();
        if (!state.unlockedTokens.Contains(name)) state.unlockedTokens.Add(name);
    }

    // ---------------------------------------------------------------- yardimcilar

    /// <summary>Kayittaki adimlari token listesine cevirir; bos kayit varsayilan halkadir. Kilitli tokenlar Es olur.</summary>
    public static List<PulseTokenId> LoadSteps(PulseHeart heart)
    {
        PulseRingState state = GetState(heart);
        var steps = new List<PulseTokenId>();
        if (state != null && state.steps != null && state.steps.Count > 0)
        {
            for (int i = 0; i < state.steps.Count; i++)
            {
                PulseTokenId id = PulseTokens.Parse(state.steps[i]);
                if (!IsUnlocked(heart, id)) id = PulseTokenId.Es;
                steps.Add(id);
            }
        }
        else
        {
            steps.AddRange(heart == PulseHeart.Demon ? PulseRing.DefaultDemonSteps : PulseRing.DefaultHumanSteps);
        }
        return steps;
    }

    /// <summary>Adimlari kayda yazar (kaydetmez).</summary>
    public static void WriteSteps(PulseHeart heart, IList<PulseTokenId> steps)
    {
        PulseRingState state = GetState(heart);
        if (state == null) return;
        if (state.steps == null) state.steps = new List<string>();
        state.steps.Clear();
        for (int i = 0; i < steps.Count; i++)
            state.steps.Add(steps[i].ToString());
    }
}
