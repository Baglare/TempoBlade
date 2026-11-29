using System;
using System.Collections.Generic;

// F6 "Edge" ikinci dalga: Iblis agacinin Yutucu (I14-I18) ve Baskalasim (I22-I26) uzmanlasmalari saf kurallari.
// Unity tarafi: Perks/EdgePerks.Devourer.cs ve Perks/EdgePerks.Metamorph.cs.

// ═══════════════════════════════ Yutucu: oz tablosu ═══════════════════════════════

/// <summary>Ozun geldigi dusman turu. Boss: asama 1 (can %50 ustu) ve asama 2 ayri ozdur (tekli bossta melez icin).</summary>
public enum EssenceType
{
    None = 0,
    Melee = 1, Duelist = 2, Warden = 3, Assassin = 4, Dasher = 5, Deadeye = 6, Caster = 7, Kamikaze = 8,
    Trapper = 9, Resonator = 10, WardenLinker = 11, Berserker = 12, Colossus = 13,
    BossPhase1 = 14, BossPhase2 = 15,
}

/// <summary>Melez tablosunun anahtari: oz ailesi.</summary>
public enum EssenceFamily
{
    None = 0,
    /// <summary>Siper: Warden, WardenLinker, Colossus.</summary>
    Bulwark = 1,
    /// <summary>Kilic: Melee, Duelist, Berserker.</summary>
    Blade = 2,
    /// <summary>Cevik: Assassin, Dasher, Kamikaze.</summary>
    Swift = 3,
    /// <summary>Gizem: Caster, Deadeye, Trapper, Resonator.</summary>
    Arcane = 4,
    /// <summary>Hukumdar: boss asamalari.</summary>
    Sovereign = 5,
}

/// <summary>Tasinan ozun ya da melezin ozel tetik davranisi (sayilar EssenceDef.specialValue).</summary>
public enum EssenceSpecial
{
    None = 0,
    /// <summary>Kendi basarili Parry/Clash'inden sonra ilk dogrudan isabet gardi kirar (bekleme; boss yeniden kirma kilidi gecerli).</summary>
    GuardBreakOnCounter = 1,
    /// <summary>Son anda kacinma: saldiranin SONRAKI hamlesinin hedef izlemesi erken biter (taahhut edilmis saldiri degismez).</summary>
    TrackingCutOnLastMoment = 2,
    /// <summary>Sonraki carpismada onde menzilli enerji dalgasi (ikincil hasar/denge).</summary>
    WaveOnClash = 3,
    /// <summary>Gercek hedefe inen Vurgu hedefin cevresinde yavaslatma alani.</summary>
    SlowOnAccent = 4,
    /// <summary>Agir kontrol etkilerinin suresi/itmesi kisalir (value = carpan).</summary>
    HeavyControlResist = 5,
    /// <summary>Gercek hedefe inen Vurgu onde hilal dalgasi (ikincil).</summary>
    WaveOnAccent = 6,
    /// <summary>Son anda kacinma kisa hasar azaltma verir.</summary>
    DodgeWard = 7,
}

/// <summary>Ozun elle tuketiminin (I16) anlik faydasi.</summary>
public enum EssenceBurst
{
    None = 0,
    /// <summary>a = hasar azaltma orani, b = sn.</summary>
    Ward = 1,
    /// <summary>a = can (oda butcesinden), b = sonraki isabet denge carpani (1 = yok).</summary>
    Heal = 2,
    /// <summary>a = Dash bekleme iadesi orani (CooldownLedger alt siniri).</summary>
    RefundDash = 3,
    /// <summary>a = Parry bekleme iadesi orani.</summary>
    RefundParry = 4,
    /// <summary>a = ikincil can hasari, b = ikincil denge hasari, c = yaricap.</summary>
    Pulse = 5,
    /// <summary>a = Tempo dususu durma suresi.</summary>
    TempoHold = 6,
    /// <summary>a = sonraki dogrudan isabetin denge carpani.</summary>
    NextHitBalance = 7,
    /// <summary>a = hareket hizi carpani, b = sn.</summary>
    Haste = 8,
    /// <summary>a = sonraki saldirinin erisim eki (oyun birimi).</summary>
    Reach = 9,
}

public sealed class EssenceDef
{
    public EssenceType type;
    public EssenceFamily family;
    public string name;
    public string carriedText;
    public string burstText;
    public float damageMult = 1f, balanceMult = 1f, incomingMult = 1f, moveMult = 1f;
    public float lifeStealMult = 1f, parryWindowMult = 1f, heartPowerMult = 1f, knockbackMult = 1f;
    public EssenceSpecial special;
    public float specialValue;
    public EssenceBurst burst;
    public float burstA, burstB, burstC;
}

/// <summary>
/// I15/I16 oz tablosu. GECICI ICERIK: kullanici gozden gecirmeli. Belge 3.6 ornekleri (Warden denge korumasi, Duelist
/// karsi saldirida gard kirma, Trapper Vurgu ile yavaslatma, Caster sonraki Clash'te enerji dalgasi, Assassin son anda
/// kacinmada takip kesintisi) ayni ruhla genisletildi: kucuk, okunur, dusman yeteneginin tam kopyasi degil.
/// </summary>
public static class EssenceTable
{
    private static readonly Dictionary<EssenceType, EssenceDef> defs = Build();

    public static EssenceDef Get(EssenceType t)
    {
        EssenceDef d;
        return defs.TryGetValue(t, out d) ? d : null;
    }

    public static IEnumerable<EssenceDef> All { get { return defs.Values; } }

    public static EssenceFamily FamilyOf(EssenceType t) { EssenceDef d = Get(t); return d != null ? d.family : EssenceFamily.None; }

    public static string NameOf(EssenceType t) { EssenceDef d = Get(t); return d != null ? d.name : string.Empty; }

    private static Dictionary<EssenceType, EssenceDef> Build()
    {
        Dictionary<EssenceType, EssenceDef> m = new Dictionary<EssenceType, EssenceDef>();
        void A(EssenceDef d) { m[d.type] = d; }
        A(new EssenceDef { type = EssenceType.Melee, family = EssenceFamily.Blade, name = "Er Özü",
            carriedText = "Doğrudan vuruşlar %12 fazla denge hasarı", burstText = "Sonraki vuruş x1,5 denge",
            balanceMult = 1.12f, burst = EssenceBurst.NextHitBalance, burstA = 1.5f });
        A(new EssenceDef { type = EssenceType.Duelist, family = EssenceFamily.Blade, name = "Düellocu Özü",
            carriedText = "Savuşturma/çarpışma sonrası ilk vuruş gardı kırar", burstText = "Parry beklemesi yarı yarıya yenilenir",
            special = EssenceSpecial.GuardBreakOnCounter, specialValue = 8f, burst = EssenceBurst.RefundParry, burstA = 0.5f });
        A(new EssenceDef { type = EssenceType.Warden, family = EssenceFamily.Bulwark, name = "Muhafız Özü",
            carriedText = "Ağır darbelerin sendeletmesi kısalır", burstText = "3 sn %30 hasar azaltma",
            special = EssenceSpecial.HeavyControlResist, specialValue = 0.6f, burst = EssenceBurst.Ward, burstA = 0.3f, burstB = 3f });
        A(new EssenceDef { type = EssenceType.Assassin, family = EssenceFamily.Swift, name = "Suikastçı Özü",
            carriedText = "Son anda kaçınma saldıranın sonraki takibini keser", burstText = "Dash beklemesi %60 yenilenir",
            special = EssenceSpecial.TrackingCutOnLastMoment, specialValue = 0.25f, burst = EssenceBurst.RefundDash, burstA = 0.6f });
        A(new EssenceDef { type = EssenceType.Dasher, family = EssenceFamily.Swift, name = "Atılgan Özü",
            carriedText = "Hareket hızı %8", burstText = "Dash beklemesi tamamen yenilenir (alt sınıra kadar)",
            moveMult = 1.08f, burst = EssenceBurst.RefundDash, burstA = 1f });
        A(new EssenceDef { type = EssenceType.Deadeye, family = EssenceFamily.Arcane, name = "Nişancı Özü",
            carriedText = "Parry penceresi %12 geniş", burstText = "Sonraki saldırının erişimi +0,5",
            parryWindowMult = 1.12f, burst = EssenceBurst.Reach, burstA = 0.5f });
        A(new EssenceDef { type = EssenceType.Caster, family = EssenceFamily.Arcane, name = "Büyücü Özü",
            carriedText = "Sonraki çarpışma önde enerji dalgası salar", burstText = "Çevreye enerji darbesi",
            special = EssenceSpecial.WaveOnClash, specialValue = 12f, burst = EssenceBurst.Pulse, burstA = 14f, burstB = 20f, burstC = 4.5f });
        A(new EssenceDef { type = EssenceType.Kamikaze, family = EssenceFamily.Swift, name = "Kor Özü",
            carriedText = "%12 fazla hasar, %8 fazla alınan hasar", burstText = "Çevrede patlama",
            damageMult = 1.12f, incomingMult = 1.08f, burst = EssenceBurst.Pulse, burstA = 20f, burstB = 0f, burstC = 3.5f });
        A(new EssenceDef { type = EssenceType.Trapper, family = EssenceFamily.Arcane, name = "Tuzakçı Özü",
            carriedText = "Vurgu hedefin çevresini yavaşlatır", burstText = "3 sn %15 hareket hızı",
            special = EssenceSpecial.SlowOnAccent, specialValue = 0.7f, burst = EssenceBurst.Haste, burstA = 1.15f, burstB = 3f });
        A(new EssenceDef { type = EssenceType.Resonator, family = EssenceFamily.Arcane, name = "Rezonatör Özü",
            carriedText = "Kalp jetonları %15 güçlü", burstText = "3 sn Tempo düşüşü durur",
            heartPowerMult = 1.15f, burst = EssenceBurst.TempoHold, burstA = 3f });
        A(new EssenceDef { type = EssenceType.WardenLinker, family = EssenceFamily.Bulwark, name = "Bağlayıcı Özü",
            carriedText = "%10 hasar azaltma", burstText = "8 can",
            incomingMult = 0.9f, burst = EssenceBurst.Heal, burstA = 8f, burstB = 1f });
        A(new EssenceDef { type = EssenceType.Berserker, family = EssenceFamily.Blade, name = "Öfke Özü",
            carriedText = "Can çalma x1,3 ve %6 hasar", burstText = "12 can",
            lifeStealMult = 1.3f, damageMult = 1.06f, burst = EssenceBurst.Heal, burstA = 12f, burstB = 1f });
        A(new EssenceDef { type = EssenceType.Colossus, family = EssenceFamily.Bulwark, name = "Dev Özü",
            carriedText = "Savrulma itmesi %40 az, %8 denge", burstText = "Sonraki vuruş x1,8 denge",
            knockbackMult = 0.6f, balanceMult = 1.08f, burst = EssenceBurst.NextHitBalance, burstA = 1.8f });
        A(new EssenceDef { type = EssenceType.BossPhase1, family = EssenceFamily.Sovereign, name = "Hükümdar Özü I",
            carriedText = "%12 hasar ve %12 denge", burstText = "10 can, sonraki vuruş x1,25 denge",
            damageMult = 1.12f, balanceMult = 1.12f, burst = EssenceBurst.Heal, burstA = 10f, burstB = 1.25f });
        A(new EssenceDef { type = EssenceType.BossPhase2, family = EssenceFamily.Sovereign, name = "Hükümdar Özü II",
            carriedText = "%10 hasar ve %10 hasar azaltma", burstText = "3 sn %25 hasar azaltma",
            damageMult = 1.1f, incomingMult = 0.9f, burst = EssenceBurst.Ward, burstA = 0.25f, burstB = 3f });
        return m;
    }
}

/// <summary>I18 melez gucu.</summary>
public sealed class HybridDef
{
    public string name;
    public string text;
    public float damageMult = 1f, balanceMult = 1f, incomingMult = 1f, moveMult = 1f, lifeStealMult = 1f;
    public EssenceSpecial special;
    public float specialValue;
}

/// <summary>
/// I18 melez tablosu: aile cifti (sirasiz) -> melez. GECICI ICERIK: kullanici gozden gecirmeli. Ayni aileden iki farkli
/// tur "Yogun Oz" verir; Hukumdar ozu her aileyle "Tac" verir ve diger ailenin imza ozelligini tasir (tekli boss: iki
/// asama ozu ya da onceki odadan tasinan oz + boss ozu).
/// </summary>
public static class HybridTable
{
    public static HybridDef For(EssenceFamily a, EssenceFamily b)
    {
        if (a == EssenceFamily.None || b == EssenceFamily.None) return null;
        if (a == EssenceFamily.Sovereign || b == EssenceFamily.Sovereign)
        {
            EssenceFamily other = a == EssenceFamily.Sovereign ? b : a;
            return new HybridDef
            {
                name = "Taç", text = "%20 hasar, %20 denge, %15 hasar azaltma + ailenin imzası",
                damageMult = 1.2f, balanceMult = 1.2f, incomingMult = 0.85f,
                special = SignatureOf(other), specialValue = SignatureValue(SignatureOf(other)),
            };
        }
        if (a == b)
            return new HybridDef { name = "Yoğun Öz", text = "%10 hasar, %10 denge, %10 hasar azaltma", damageMult = 1.1f, balanceMult = 1.1f, incomingMult = 0.9f };
        if (Pair(a, b, EssenceFamily.Bulwark, EssenceFamily.Blade))
            return new HybridDef { name = "Demir Pençe", text = "%20 hasar, %15 hasar azaltma, karşılık gard kırar", damageMult = 1.2f, incomingMult = 0.85f, special = EssenceSpecial.GuardBreakOnCounter, specialValue = 6f };
        if (Pair(a, b, EssenceFamily.Bulwark, EssenceFamily.Swift))
            return new HybridDef { name = "Gölge Kalkan", text = "%10 hız, son anda kaçınma 2 sn %25 korur", moveMult = 1.1f, special = EssenceSpecial.DodgeWard, specialValue = 0.25f };
        if (Pair(a, b, EssenceFamily.Bulwark, EssenceFamily.Arcane))
            return new HybridDef { name = "Mühür Duvarı", text = "%20 hasar azaltma, çarpışma dalga salar", incomingMult = 0.8f, special = EssenceSpecial.WaveOnClash, specialValue = 14f };
        if (Pair(a, b, EssenceFamily.Blade, EssenceFamily.Swift))
            return new HybridDef { name = "Kan Rüzgârı", text = "%15 hasar, can çalma x1,2, kaçınma takibi keser", damageMult = 1.15f, lifeStealMult = 1.2f, special = EssenceSpecial.TrackingCutOnLastMoment, specialValue = 0.25f };
        if (Pair(a, b, EssenceFamily.Blade, EssenceFamily.Arcane))
            return new HybridDef { name = "Yarık Ses", text = "%20 denge, Vurgu hilal dalgası salar", balanceMult = 1.2f, special = EssenceSpecial.WaveOnAccent, specialValue = 16f };
        if (Pair(a, b, EssenceFamily.Swift, EssenceFamily.Arcane))
            return new HybridDef { name = "Fısıltı Ağı", text = "%10 hız, Vurgu çevreyi yavaşlatır", moveMult = 1.1f, special = EssenceSpecial.SlowOnAccent, specialValue = 0.65f };
        return null;
    }

    private static bool Pair(EssenceFamily a, EssenceFamily b, EssenceFamily x, EssenceFamily y) { return (a == x && b == y) || (a == y && b == x); }

    public static EssenceSpecial SignatureOf(EssenceFamily f)
    {
        switch (f)
        {
            case EssenceFamily.Bulwark: return EssenceSpecial.HeavyControlResist;
            case EssenceFamily.Blade: return EssenceSpecial.GuardBreakOnCounter;
            case EssenceFamily.Swift: return EssenceSpecial.TrackingCutOnLastMoment;
            default: return EssenceSpecial.WaveOnAccent;
        }
    }

    public static float SignatureValue(EssenceSpecial s)
    {
        switch (s)
        {
            case EssenceSpecial.HeavyControlResist: return 0.6f;
            case EssenceSpecial.GuardBreakOnCounter: return 8f;
            case EssenceSpecial.TrackingCutOnLastMoment: return 0.25f;
            default: return 16f;
        }
    }
}

/// <summary>
/// Tasinan ozler (I14/I17). Kapasite 1 (I17 ile 2); ayni tur birikmez (suresi yenilenir); dolu kesede yeni tur en eskinin
/// yerini alir. Sure yalniz savasta (canli dusman varken) isler: oz odalar arasinda tasinabilir (tekli bossta onceki ozler).
/// Durum run boyunca yasar (EdgeRunState), run bitince temizlenir.
/// </summary>
public sealed class EssencePouch
{
    public struct Slot
    {
        public EssenceType type;
        public float left;
    }

    public int capacity = 1;
    public float lifetime = 20f;
    private readonly List<Slot> slots = new List<Slot>();

    public int Count { get { return slots.Count; } }
    public Slot this[int i] { get { return slots[i]; } }

    public bool Has(EssenceType t)
    {
        for (int i = 0; i < slots.Count; i++) if (slots[i].type == t) return true;
        return false;
    }

    public void SetCapacity(int cap)
    {
        capacity = Math.Max(1, Math.Min(2, cap));
        while (slots.Count > capacity) slots.RemoveAt(0);
    }

    /// <summary>Oz eklenir. Ayni tur: sure yenilenir (birikmez). Dolu: en eski cikar.</summary>
    public void Add(EssenceType t)
    {
        if (t == EssenceType.None) return;
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].type != t) continue;
            slots[i] = new Slot { type = t, left = lifetime };
            return;
        }
        while (slots.Count >= capacity) slots.RemoveAt(0);
        slots.Add(new Slot { type = t, left = lifetime });
    }

    public void Tick(float dt, bool inCombat)
    {
        if (!inCombat || dt <= 0f) return;
        for (int i = slots.Count - 1; i >= 0; i--)
        {
            Slot s = slots[i];
            s.left -= dt;
            if (s.left <= 0f) slots.RemoveAt(i); else slots[i] = s;
        }
    }

    public EssenceType TakeOldest()
    {
        if (slots.Count == 0) return EssenceType.None;
        EssenceType t = slots[0].type;
        slots.RemoveAt(0);
        return t;
    }

    public bool CanMerge { get { return slots.Count >= 2 && slots[0].type != slots[1].type; } }

    public bool TakePair(out EssenceType a, out EssenceType b)
    {
        a = b = EssenceType.None;
        if (!CanMerge) return false;
        a = slots[0].type;
        b = slots[1].type;
        slots.RemoveRange(0, 2);
        return true;
    }

    public void Clear() { slots.Clear(); }
}

/// <summary>
/// I14 oz alma kapisi. Kirilma (gard; gardsiz dusmanda denge) hedef basina pencere acar; pencerede AYRI bir dogrudan
/// isabet (karsi vurus) ozu alir. Kirilmayi yapan vurus oldururse (ayni kok) oz dogrudan alinir. Normal/elit dusman basina
/// oda icinde bir kez; boss: asama basina bir, savas basina en cok "bossMax", araligi "bossInterval". Genel bekleme "icd".
/// </summary>
public sealed class ExtractionGate
{
    public float window = 2.5f;
    public float icd = 3f;
    public float bossInterval = 12f;
    public int bossMax = 3;

    private struct Opening { public long root; public float at; }
    private readonly Dictionary<int, Opening> open = new Dictionary<int, Opening>();
    private readonly HashSet<int> taken = new HashSet<int>();
    private readonly HashSet<long> bossPhases = new HashSet<long>();
    private readonly Dictionary<int, int> bossCount = new Dictionary<int, int>();
    private float readyAt = float.NegativeInfinity;
    private float bossReadyAt = float.NegativeInfinity;

    public void OnBreak(int enemyId, long root, float now)
    {
        if (enemyId == 0) return;
        if (open.Count > 32) open.Clear();
        open[enemyId] = new Opening { root = root, at = now };
    }

    private bool Eligible(int enemyId, bool boss, int phase, float now)
    {
        if (enemyId == 0 || now < readyAt) return false;
        Opening o;
        if (!open.TryGetValue(enemyId, out o) || now - o.at > window) return false;
        if (!boss) return !taken.Contains(enemyId);
        int n;
        bossCount.TryGetValue(enemyId, out n);
        return n < bossMax && now >= bossReadyAt && !bossPhases.Contains(PhaseKey(enemyId, phase));
    }

    private static long PhaseKey(int enemyId, int phase) { return ((long)enemyId << 8) | (uint)(phase & 0xff); }

    private void Commit(int enemyId, bool boss, int phase, float now)
    {
        open.Remove(enemyId);
        readyAt = now + icd;
        if (!boss) { taken.Add(enemyId); return; }
        int n;
        bossCount.TryGetValue(enemyId, out n);
        bossCount[enemyId] = n + 1;
        bossPhases.Add(PhaseKey(enemyId, phase));
        bossReadyAt = now + bossInterval;
    }

    /// <summary>Kirilmadan sonra ayri bir dogrudan isabet (karsi vurus). Alindiysa true.</summary>
    public bool OnCounterHit(int enemyId, long hitRoot, bool boss, int phase, float now)
    {
        Opening o;
        if (!open.TryGetValue(enemyId, out o) || hitRoot == 0 || hitRoot == o.root) return false;
        if (!Eligible(enemyId, boss, phase, now)) return false;
        Commit(enemyId, boss, phase, now);
        return true;
    }

    /// <summary>Kirilmayi yapan vurus oldurdu (ayni kok). Alindiysa true.</summary>
    public bool OnLethalBreak(int enemyId, long killRoot, bool boss, int phase, float now)
    {
        Opening o;
        if (!open.TryGetValue(enemyId, out o) || killRoot == 0 || killRoot != o.root) return false;
        if (!Eligible(enemyId, boss, phase, now)) return false;
        Commit(enemyId, boss, phase, now);
        return true;
    }

    /// <summary>Yeni oda: normal dusman kimlikleri yeni nesnelerdir; boss sayaci da savas basina.</summary>
    public void ResetRoom()
    {
        open.Clear();
        taken.Clear();
        bossPhases.Clear();
        bossCount.Clear();
        readyAt = float.NegativeInfinity;
        bossReadyAt = float.NegativeInfinity;
    }
}

/// <summary>I18 melez suresi ve sonrasi kilit.</summary>
public sealed class HybridFeast
{
    public float duration = 10f;
    public float cooldown = 14f;
    public HybridDef Current { get; private set; }
    private float until;
    private float readyAt = float.NegativeInfinity;

    public bool Active(float now) { return Current != null && now < until; }
    public bool CanStart(float now) { return Current == null && now >= readyAt; }
    public float Left01(float now) { return Current != null && duration > 0f ? Math.Max(0f, (until - now) / duration) : 0f; }

    public bool TryStart(EssenceType a, EssenceType b, float now)
    {
        if (!CanStart(now) || a == b || a == EssenceType.None || b == EssenceType.None) return false;
        HybridDef h = HybridTable.For(EssenceTable.FamilyOf(a), EssenceTable.FamilyOf(b));
        if (h == null) return false;
        Current = h;
        until = now + duration;
        return true;
    }

    /// <summary>Sure bittiyse kapatir; yeni bittiyse true.</summary>
    public bool Tick(float now)
    {
        if (Current == null || now < until) return false;
        Current = null;
        readyAt = now + cooldown;
        return true;
    }

    public void Reset() { Current = null; readyAt = float.NegativeInfinity; }
}

/// <summary>Yutucu'nun run durumu (oz kesesi + melez): RunManager.runEdge tasir, run bitince temizlenir.</summary>
/// <summary>
/// Yutucu "son anda kacinma takip keser" kaydi (inceleme 4, madde 11): dusman basina tek kayit; kaynagi (ozun turu ya da
/// melez) ve son kullanma ani tasir. Dusmanin SONRAKI hamlesi sorar; kaynak artik etkin degilse (oz sindirildi, suresi
/// doldu, melez bitti) ya da kayit eskidiyse etki yok ve kayit silinir.
/// </summary>
public sealed class TrackingCutBook
{
    /// <summary>Melez kaynagi (oz turu degil).</summary>
    public const int FeastSource = -1;
    public float lifetime = 6f;

    private struct Rec { public float value; public float until; public int source; }
    private readonly Dictionary<int, Rec> recs = new Dictionary<int, Rec>();
    private readonly List<int> scratch = new List<int>(8);

    public int Count { get { return recs.Count; } }

    public void Mark(int enemyId, float value, int source, float now)
    {
        if (enemyId == 0 || value <= 0f) return;
        if (recs.Count > 32) recs.Clear();
        recs[enemyId] = new Rec { value = value, until = now + lifetime, source = source };
    }

    /// <summary>Kaydi tuketir: gecerliyse kesilecek sn, degilse 0. Kayit her durumda silinir.</summary>
    public float Take(int enemyId, float now, Func<int, bool> sourceAlive)
    {
        Rec r;
        if (!recs.TryGetValue(enemyId, out r)) return 0f;
        recs.Remove(enemyId);
        if (now > r.until) return 0f;
        if (sourceAlive != null && !sourceAlive(r.source)) return 0f;
        return r.value;
    }

    /// <summary>Kaynagi gitmis ya da eskimis kayitlari siler.</summary>
    public void Purge(float now, Func<int, bool> sourceAlive)
    {
        scratch.Clear();
        foreach (var kv in recs)
            if (now > kv.Value.until || (sourceAlive != null && !sourceAlive(kv.Value.source))) scratch.Add(kv.Key);
        for (int i = 0; i < scratch.Count; i++) recs.Remove(scratch[i]);
    }

    public void Clear() { recs.Clear(); }
}

public sealed class EdgeRunState
{
    public readonly EssencePouch pouch = new EssencePouch();
    public readonly HybridFeast feast = new HybridFeast();
    // Run'a ait zaman damgalari (inceleme 4, madde 9): odalar arasinda tasinir, run sonunda ve ResetRunData'da silinir.
    // Statik perk alanlarinda tutulduklarinda (Time.time run'lar arasinda surer) yeni run eski kilidi devraliyordu.
    /// <summary>O10 Dorduncu Esik: suren durum ve bitis kilidi.</summary>
    public readonly FourthThreshold t4 = new FourthThreshold();
    /// <summary>O09 Kontrollu Tahliye beklemesi.</summary>
    public readonly OverflowVent vent = new OverflowVent();
    /// <summary>I10 Kizil Ahit: oda basina hak + boss beklemesi.</summary>
    public readonly PactLimiter pactLimit = new PactLimiter();
    /// <summary>O19 Savas Oncesi: onceki alan sakin miydi (run Hub'dan baslar).</summary>
    public bool previousWasCalm = true;
    public int Epoch { get; private set; }

    public void Clear()
    {
        Epoch++;
        pouch.Clear();
        feast.Reset();
        t4.Reset();
        vent.Reset();
        pactLimit.Reset();
        previousWasCalm = true;
    }
}

// ═══════════════════════════════ Baskalasim ═══════════════════════════════

public enum MutationFamily
{
    None = 0,
    /// <summary>Kemik Kabuk: Kanli Kabul ve Clash.</summary>
    Carapace = 1,
    /// <summary>Yirtici Uzuvlar: dogrudan saldiri ve Vurgu.</summary>
    Predator = 2,
    /// <summary>Golge Damarlari: Golge Atilmasi ve kacinma.</summary>
    Shadow = 3,
}

/// <summary>
/// I22 Uyanan Beden + I23-I25 baskinlik: anlamli Iblis eylemleri donusum enerjisi ve aile agirligi biriktirir. Baskin aile
/// histerezisle secilir: ilk secim enerji esiginde en agir aile; degisim icin yeni aile "lead" kadar onde olmali ve son
/// degisimden "minSwitchSeconds" gecmis olmali (titreme yok). Agirliklar zamanla soner; enerji bosta sizar.
/// Asama: enerji tier1 (40) ve tier2 (75) esikleri; I26 suruyorken asama 3 (doruk).
/// </summary>
public sealed class MutationBody
{
    public float capacity = 100f;
    public float idleDelay = 4.5f;
    public float decayPerSecond = 4f;
    public float tier1 = 40f, tier2 = 75f;
    public float lead = 15f;
    public float minSwitchSeconds = 4f;
    public float weightHalfLife = 8f;
    /// <summary>I26 sonrasi kilitte enerji bu tavani asamaz.</summary>
    public float lockedCap = 50f;

    public float Energy { get; private set; }
    public MutationFamily Dominant { get; private set; }
    private readonly float[] weight = new float[4];
    private float lastGainAt = float.NegativeInfinity;
    private float lastSwitchAt = float.NegativeInfinity;

    public float Weight(MutationFamily f) { return weight[(int)f]; }
    public float Fill01 { get { return capacity > 0f ? Math.Min(1f, Energy / capacity) : 0f; } }
    public bool IsFull { get { return Energy >= capacity - 0.001f; } }

    public void Gain(MutationFamily f, float amount, float now, bool capped)
    {
        if (f == MutationFamily.None || amount <= 0f) return;
        float cap = capped ? Math.Min(capacity, lockedCap) : capacity;
        Energy = Math.Min(cap, Energy + amount);
        weight[(int)f] += amount;
        lastGainAt = now;
        Resolve(now);
    }

    public void Tick(float dt, float now, bool draining)
    {
        if (dt <= 0f) return;
        float k = weightHalfLife > 0f ? (float)Math.Pow(0.5, dt / weightHalfLife) : 0f;
        for (int i = 1; i < weight.Length; i++) weight[i] *= k;
        if (!draining && now - lastGainAt >= idleDelay) Energy = Math.Max(0f, Energy - decayPerSecond * dt);
        if (Energy < tier1 * 0.5f) Dominant = MutationFamily.None; // bedenin dinlenmesi; histerezis payi
        else Resolve(now);
    }

    /// <summary>I26 bitip kilit basladiginda enerji kilit tavanina kirpilir (asama 2 bonusu kilide tasinmaz).</summary>
    public void ClampToLockedCap()
    {
        float cap = Math.Min(capacity, lockedCap);
        if (Energy > cap) Energy = cap;
    }

    /// <summary>I26 doruk suresince enerjinin yakilmasi.</summary>
    public void Drain(float amount) { Energy = Math.Max(0f, Energy - Math.Max(0f, amount)); }

    private MutationFamily Heaviest(MutationFamily except, out float w)
    {
        MutationFamily best = MutationFamily.None;
        w = 0f;
        for (int i = 1; i < weight.Length; i++)
        {
            if ((MutationFamily)i == except) continue;
            if (weight[i] > w) { w = weight[i]; best = (MutationFamily)i; }
        }
        return best;
    }

    private void Resolve(float now)
    {
        float w;
        MutationFamily top = Heaviest(MutationFamily.None, out w);
        if (top == MutationFamily.None) return;
        if (Dominant == MutationFamily.None)
        {
            if (Energy >= tier1) { Dominant = top; lastSwitchAt = now; }
            return;
        }
        if (top == Dominant) return;
        if (w - weight[(int)Dominant] >= lead && now - lastSwitchAt >= minSwitchSeconds)
        {
            Dominant = top;
            lastSwitchAt = now;
        }
    }

    /// <summary>Ikinci en agir aile (I26 sinirli ozelligi icin).</summary>
    public MutationFamily Secondary
    {
        get { float w; MutationFamily s = Heaviest(Dominant, out w); return w > 0f ? s : MutationFamily.None; }
    }

    /// <summary>0: degisim yok, 1: ilk asama (40), 2: ileri asama (75). Doruk (I26) ayrica.</summary>
    public int Stage
    {
        get
        {
            if (Dominant == MutationFamily.None || Energy < tier1) return 0;
            return Energy >= tier2 ? 2 : 1;
        }
    }

    public void Reset()
    {
        Energy = 0f;
        Dominant = MutationFamily.None;
        for (int i = 0; i < weight.Length; i++) weight[i] = 0f;
        lastGainAt = float.NegativeInfinity;
        lastSwitchAt = float.NegativeInfinity;
    }
}

/// <summary>
/// I23-I26 asama etkileri. stage: 0 yok, 1, 2, 3 = doruk (I26). Ikinci aile (yalniz dorukta) ilk asama etkisinin yarisi.
/// Alt sinirlar: kontrol PerkHooks.ControlFloor01, hazirlik PerkStatTable/ActionSpec, gecis kaymasi -0.2 tavani.
/// </summary>
public static class MutationEffects
{
    // Kemik Kabuk: agir kontrol suresi/itme carpani.
    public static float ControlMult(int stage) { return stage >= 3 ? 0.3f : (stage == 2 ? 0.4f : (stage == 1 ? 0.55f : 1f)); }
    // Yirtici Uzuvlar: gercek erisim eki (oyun birimi; PlayerCombat 0..1 ile kisitlar).
    public static float ReachAdd(int stage) { return stage >= 3 ? 0.6f : (stage == 2 ? 0.45f : (stage == 1 ? 0.3f : 0f)); }
    public static float PredatorDamage(int stage) { return stage >= 3 ? 1.18f : 1f; }
    // Golge Damarlari: hareket hizi, farkli tur gecis kaymasi, Dash sonrasi saldiri hazirligi.
    public static float MoveMult(int stage) { return stage >= 3 ? 1.2f : (stage == 2 ? 1.15f : (stage == 1 ? 1.1f : 1f)); }
    public static float CrossShift(int stage) { return stage >= 3 ? -0.15f : (stage == 2 ? -0.12f : (stage == 1 ? -0.08f : 0f)); }
    public static float PostDashWindup(int stage) { return stage >= 3 ? 0.75f : (stage == 2 ? 0.8f : (stage == 1 ? 0.85f : 1f)); }

    /// <summary>Ikinci ailenin dorukta eklenen sinirli payi: ilk asamanin bonusunun yarisi.</summary>
    public static float Half(float stage1Value) { return 1f + (stage1Value - 1f) * 0.5f; }
}

/// <summary>I26 Ilkel Iblis: tam enerjide elle baslar, "duration" boyunca enerjiyi yakar; bitince "lockout" (enerji tavani).</summary>
public sealed class PrimeDemon
{
    public float duration = 9f;
    public float lockout = 18f;
    public bool Active { get; private set; }
    private float until;
    private float lockedUntil = float.NegativeInfinity;

    public bool Locked(float now) { return now < lockedUntil; }
    public bool CanStart(bool full, bool hasDominant, float now) { return !Active && full && hasDominant && now >= lockedUntil; }

    public bool TryStart(bool full, bool hasDominant, float now)
    {
        if (!CanStart(full, hasDominant, now)) return false;
        Active = true;
        until = now + duration;
        return true;
    }

    public float BurnPerSecond(float capacity) { return duration > 0f ? capacity / duration : capacity; }

    public bool Tick(float now, float energyLeft)
    {
        if (!Active) return false;
        if (now >= until || energyLeft <= 0.001f) { Stop(now); return true; }
        return false;
    }

    public void Stop(float now)
    {
        if (!Active) return;
        Active = false;
        lockedUntil = now + lockout;
    }

    public void Reset() { Active = false; lockedUntil = float.NegativeInfinity; }
}
