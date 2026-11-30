using System;
using System.Collections.Generic;

/// <summary>
/// Perk istatistik anahtarlari (skill tree calisma katmani sozlesmesi). Tuketici kod yalniz PerkStats.Get(anahtar) cagirir;
/// "X perk'i acik mi" diye sormaz. Adi "Mult" ile biten anahtarlar carpimsal (taban 1), "Add" ile bitenler toplamsal (taban 0)
/// birlesir. Her anahtarin alt/ust siniri PerkStatTable'dadir: hicbir perk birlesimi sifir bekleme/toparlanma uretemez.
/// Yeni anahtar SONA eklenir (sayisal degerler kayitta tutulmaz ama sira korunursa okunurluk bozulmaz).
/// </summary>
public enum PerkStat
{
    // ── Dash ──
    /// <summary>Dash bekleme suresi (baglam carpanindan ONCE; birlesik eylem bedeli yine eklenir).</summary>
    DashCooldownMult = 0,
    /// <summary>Dash mesafesi (hiz ile; sure ve dokunulmazlik degismez).</summary>
    DashDistanceMult = 1,
    /// <summary>Dash sirasinda hareket girdisine donus hizi (derece/sn). 0 = yon kilitli.</summary>
    DashSteerDegreesAdd = 2,
    /// <summary>Dash sirasinda/hemen sonrasinda baslayan saldirinin hazirligi (kosul: AfterDash).</summary>
    PostDashAttackWindupMult = 3,

    // ── Parry / savunma ──
    /// <summary>Normal Parry penceresi (kusursuz pencere degismez: zamanlama ayrimi korunur).</summary>
    ParryWindowMult = 10,
    /// <summary>Parry / Kanli Kabul toparlanmasi (ActionRules.minRecovery01 alt siniri ayrica gecerli). V3: 1'in alti yalniz basarida.</summary>
    DefenseRecoveryMult = 11,
    /// <summary>Bos Parry penceresinin Tempo kaybi.</summary>
    ParryFailTempoLossMult = 12,
    /// <summary>Clash denge hasarina eklenen oran (0.3 = %30 fazla). V3: Parry'nin karsiligi ParryGuardPressureAdd (gard).</summary>
    DefenseBalanceDamageAdd = 13,
    /// <summary>Parry bekleme suresi. V3: yalniz basarili (normal/Perfect) sonucun beklemesini kisaltir; bosa/yanlis yon cezasi kisalmaz.</summary>
    ParryCooldownMult = 14,
    /// <summary>V3 yonlu savunma sektorunun (Parry / Kanli Kabul / Gard) yari acisi carpani (tasarim 3.2: aci perk'e gore degisebilir).</summary>
    DefenseArcMult = 15,

    // ── Cadence ──
    /// <summary>Tempo'nun dogal dususu (baglamsal dusus carpanina ek olarak).</summary>
    TempoDecayMult = 20,
    /// <summary>Olcu tamponunun hafiza suresi (silaha ozgu maxGap ile carpilir).</summary>
    NoteMemoryMult = 21,
    /// <summary>Farkli turden eyleme gecis esiklerinin kaymasi (negatif = erken). Yalniz yasal pencereyi oteler.</summary>
    CrossKindWindowShiftAdd = 22,
    /// <summary>Bilincli Es acikken Tempo dususu.</summary>
    RestTempoLossMult = 23,

    // ── Overdrive / genel hareket ──
    /// <summary>Yurume hizi.</summary>
    MoveSpeedMult = 30,
    /// <summary>Dis kaynakli sendelemenin suresi (oyuncu uzerinde).</summary>
    StaggerDurationMult = 31,
    /// <summary>Dis kaynakli sendelemenin itme hizi.</summary>
    StaggerKnockbackMult = 32,
    /// <summary>Saldiri isabetinin Tempo kazanci.</summary>
    HitTempoGainMult = 33,

    // ── Insan ──
    /// <summary>Oyuncuya uygulanan olumsuz etkilerin suresi (dis hareket kilidi).</summary>
    DebuffDurationMult = 40,
    /// <summary>Alinan iyilestirme (PlayerCombat.Heal).</summary>
    HealReceivedMult = 41,
    /// <summary>Insan Kalbi jetonlarinin dogal tetiklenme gucu.</summary>
    HumanHeartPowerMult = 42,

    // ── Iblis ──
    /// <summary>Can calma (gercek dogrudan hasar uzerinden).</summary>
    LifeStealMult = 50,
    /// <summary>Golge Atilmasi temas yaricapi.</summary>
    ShadowContactRadiusMult = 51,
    /// <summary>Zincir kombo kesilince korunan hiz birikimi orani.</summary>
    ChainCarryAdd = 52,
    /// <summary>Iblis Kalbi jetonlarinin dogal tetiklenme gucu.</summary>
    DemonHeartPowerMult = 53,

    // ── Sonraki fazlar icin hazir genel anahtarlar (Temel perk kullanmiyor) ──
    AttackWindupMult = 60,
    AttackRecoveryMult = 61,
    DirectDamageMult = 62,
    IncomingDamageMult = 63,
    BalanceDamageMult = 64,
    CounterGainMult = 65,

    // ── F6 genel anahtarlar (100-119 araligi; baska dalga baska aralik kullanir, degerler cakismaz) ──
    /// <summary>Carpismada oyuncunun geri savrulma hizi (BladeClash).</summary>
    ClashPushbackMult = 100,
    /// <summary>Konumsal acikligi kullanan isabetin denge hasarina eklenen oran (0.5 = %50 fazla).</summary>
    OpeningBalanceDamageAdd = 101,
    /// <summary>Tek Dash'in konumsal aciklik acabildigi ek hedef sayisi (taban 1 hedef).</summary>
    OpeningTargetsAdd = 102,

    // ── F6 genel anahtarlar (120-139 araligi) ──
    /// <summary>Butun eylemlerin toparlanma gecis esiklerine eklenen fark (negatif = erken). minRecovery01 alt siniri gecerli.</summary>
    RecoveryWindowShiftAdd = 120,
    /// <summary>Olcu Es penceresinin genisligi (bilincli Es toleransi; acilis ani degismez).</summary>
    RestWindowMult = 121,

    // ── F6 ikinci dalga "Edge" anahtarlari (140-159 araligi) ──
    /// <summary>Vurgu sonrasi tamponda tutulan son nota sayisi (0 = tampon sifirlanir; en cok 1). ComboPatternTracker okur.</summary>
    AccentCarryNotesAdd = 140,

    // ── V3 P9 anahtarlari (141-159 araligi devam) ──
    /// <summary>
    /// Zorunlu cezalandirma kilidine acik kontrol direnci (0..1; tasarim 4.2, 13.1). Davranislarin direnciyle en buyugu alinir,
    /// tavan ActionRules.maxPunishResist01 (PerkHooks.PunishResist01). Tempo ya da genel hiz bu yoldan gelmez.
    /// </summary>
    PunishResistAdd = 141,
    /// <summary>Parry'nin rakibe gard baskisina eklenen oran (P05 Celigin Sesi: Parry ilave GARD, Clash ilave DENGE).</summary>
    ParryGuardPressureAdd = 142,
}

/// <summary>Bir istatistik katkisinin ne zaman gecerli oldugu. Degerlendirme calisma aninda (PerkHooks) yapilir.</summary>
public enum PerkCondition
{
    Always = 0,
    /// <summary>Tempo kademesi T2 ve uzeri.</summary>
    HighTempo = 1,
    /// <summary>Tempo kademesi T3.</summary>
    PeakTempo = 2,
    /// <summary>Can orani PerkStatTable.LowHealth01 ve alti.</summary>
    LowHealth = 3,
    /// <summary>Dash suruyor ya da PerkStatTable.AfterDashSeconds icinde bitti.</summary>
    AfterDash = 4,
}

/// <summary>Bir perk'in sabit istatistik katkisi.</summary>
[Serializable]
public struct PerkStatMod
{
    public PerkStat stat;
    public float value;
    public PerkCondition condition;

    public PerkStatMod(PerkStat stat, float value, PerkCondition condition = PerkCondition.Always)
    {
        this.stat = stat; this.value = value; this.condition = condition;
    }
}

/// <summary>Anahtarin birlesim kurali ve sinirlari.</summary>
public struct PerkStatInfo
{
    public bool multiplicative;
    public float baseValue;
    public float min;
    public float max;
}

/// <summary>
/// Anahtar sinirlari tek yerde (belge 12: sinirsiz cooldown/recovery/dokunulmazlik yok). Bekleme ve toparlanma tabanlari
/// ActionRules'taki alt sinirlarla uyumludur; ActionSpec.Scaled ve CooldownLedger ayrica kendi alt sinirlarini uygular.
/// </summary>
public static class PerkStatTable
{
    public const float LowHealth01 = 0.35f;
    public const float AfterDashSeconds = 0.5f;

    public static PerkStatInfo Info(PerkStat s)
    {
        ActionRules a = DefaultActionRules;
        switch (s)
        {
            case PerkStat.DashCooldownMult: return Mult(Math.Max(0.5f, a.minCooldown01), 2f);
            case PerkStat.DashDistanceMult: return Mult(0.5f, 1.5f);
            case PerkStat.DashSteerDegreesAdd: return Add(0f, 540f);
            case PerkStat.PostDashAttackWindupMult: return Mult(Math.Max(0.7f, a.minWindup01), 1.5f);
            case PerkStat.ParryWindowMult: return Mult(0.5f, 1.5f);
            case PerkStat.DefenseRecoveryMult: return Mult(Math.Max(0.5f, a.minRecovery01), 2f);
            case PerkStat.ParryFailTempoLossMult: return Mult(0.25f, 2f);
            case PerkStat.DefenseBalanceDamageAdd: return Add(0f, 1f);
            case PerkStat.ParryCooldownMult: return Mult(Math.Max(0.5f, a.minCooldown01), 2f);
            case PerkStat.DefenseArcMult: return Mult(0.75f, 1.5f);
            case PerkStat.TempoDecayMult: return Mult(0.4f, 2f);
            case PerkStat.NoteMemoryMult: return Mult(0.5f, 1.6f);
            case PerkStat.CrossKindWindowShiftAdd: return Add(-0.2f, 0.3f);
            case PerkStat.RestTempoLossMult: return Mult(0.25f, 2f);
            case PerkStat.MoveSpeedMult: return Mult(0.5f, 1.35f);
            case PerkStat.StaggerDurationMult: return Mult(0.4f, 2f);
            case PerkStat.StaggerKnockbackMult: return Mult(0.3f, 2f);
            case PerkStat.HitTempoGainMult: return Mult(0f, 2f);
            case PerkStat.DebuffDurationMult: return Mult(0.4f, 2f);
            case PerkStat.HealReceivedMult: return Mult(0f, 2f);
            case PerkStat.HumanHeartPowerMult: return Mult(0f, 1.75f);
            case PerkStat.LifeStealMult: return Mult(0f, 2f);
            case PerkStat.ShadowContactRadiusMult: return Mult(0.5f, 1.6f);
            case PerkStat.ChainCarryAdd: return Add(0f, 0.5f);
            case PerkStat.DemonHeartPowerMult: return Mult(0f, 1.75f);
            case PerkStat.AttackWindupMult: return Mult(a.minWindup01, 2f);
            case PerkStat.AttackRecoveryMult: return Mult(a.minRecovery01, 2f);
            case PerkStat.DirectDamageMult: return Mult(0.25f, 3f);
            // Hasar azaltmalari EffectMath tavaniyla: en cok %75 azalma.
            case PerkStat.IncomingDamageMult: return Mult(1f - EffectMath.MaxDamageReduction, 3f);
            case PerkStat.BalanceDamageMult: return Mult(0.25f, 3f);
            case PerkStat.ClashPushbackMult: return Mult(0.25f, 2f);
            case PerkStat.OpeningBalanceDamageAdd: return Add(0f, 1f);
            case PerkStat.OpeningTargetsAdd: return Add(0f, 2f);
            case PerkStat.RecoveryWindowShiftAdd: return Add(-0.2f, 0.2f);
            case PerkStat.RestWindowMult: return Mult(0.5f, 1.6f);
            case PerkStat.CounterGainMult: return Mult(0f, 2f);
            case PerkStat.AccentCarryNotesAdd: return Add(0f, 1f);
            case PerkStat.PunishResistAdd: return Add(0f, Math.Max(0f, a.maxPunishResist01));
            case PerkStat.ParryGuardPressureAdd: return Add(0f, 1f);
            default: return Mult(0f, 10f);
        }
    }

    private static readonly ActionRules DefaultActionRules = new ActionRules();

    private static PerkStatInfo Mult(float min, float max) { return new PerkStatInfo { multiplicative = true, baseValue = 1f, min = min, max = max }; }
    private static PerkStatInfo Add(float min, float max) { return new PerkStatInfo { multiplicative = false, baseValue = 0f, min = min, max = max }; }

    public static float Clamp(PerkStat s, float v)
    {
        PerkStatInfo i = Info(s);
        return v < i.min ? i.min : (v > i.max ? i.max : v);
    }
}

/// <summary>
/// Aktif perk'lerin istatistik katkilarini TEK yerde birlestirir (saf C#). Sabit katkilar perk aktiflesince eklenir;
/// sureli katkilar (tetikleyici etkisi) kaynak basina tek kopyadir, tekrar eklenince yenilenir, birikmez.
/// </summary>
public sealed class PerkStatSet
{
    private struct Entry
    {
        public PerkStatMod mod;
        public string source;
    }

    private struct Timed
    {
        public PerkStat stat;
        public float value;
        public float until;
        public string source;
    }

    private readonly List<Entry> fixedMods = new List<Entry>();
    private readonly List<Timed> timed = new List<Timed>();

    /// <summary>Sabit katki kumesi her degistiginde artar (onbellekleyen tuketiciler icin).</summary>
    public int Version { get; private set; }

    public int FixedCount { get { return fixedMods.Count; } }

    public void Clear()
    {
        fixedMods.Clear();
        timed.Clear();
        Version++;
    }

    public void Add(PerkStatMod mod, string source)
    {
        fixedMods.Add(new Entry { mod = mod, source = source });
        Version++;
    }

    /// <summary>Sureli katki: ayni kaynak + anahtar varsa degeri ve bitisi yenilenir (ust uste binmez).</summary>
    public void AddTimed(PerkStat stat, float value, float until, string source)
    {
        for (int i = 0; i < timed.Count; i++)
        {
            if (timed[i].stat == stat && timed[i].source == source)
            {
                timed[i] = new Timed { stat = stat, value = value, until = until, source = source };
                return;
            }
        }
        timed.Add(new Timed { stat = stat, value = value, until = until, source = source });
    }

    public void ClearTimed() { timed.Clear(); }

    /// <summary>
    /// Anahtarin birlesik degeri. condition null ise kosullu katkilar sayilmaz (yalniz Always). Sureli katkilar now ile
    /// suzulur. Sonuc PerkStatTable sinirlarina kisitlanir.
    /// </summary>
    public float Resolve(PerkStat stat, Func<PerkCondition, bool> condition, float now)
    {
        PerkStatInfo info = PerkStatTable.Info(stat);
        float v = info.baseValue;
        for (int i = 0; i < fixedMods.Count; i++)
        {
            PerkStatMod m = fixedMods[i].mod;
            if (m.stat != stat) continue;
            if (m.condition != PerkCondition.Always && (condition == null || !condition(m.condition))) continue;
            v = info.multiplicative ? v * m.value : v + m.value;
        }
        for (int i = timed.Count - 1; i >= 0; i--)
        {
            Timed t = timed[i];
            if (now >= t.until) { timed.RemoveAt(i); continue; }
            if (t.stat != stat) continue;
            v = info.multiplicative ? v * t.value : v + t.value;
        }
        return v < info.min ? info.min : (v > info.max ? info.max : v);
    }
}
