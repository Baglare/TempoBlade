using System;
using System.Collections.Generic;

// F6 "Edge" dalgasi (Cadence / Overdrive / Iblis yan perk'leri ve Virtuoz, Hazne, Kan Ayini uzmanlasmalari) saf kurallari.
// Unity tarafi (EdgePerks*.cs) bunlari olaylarla besler; zaman disaridan verilir, test konsolunda dogrudan calisir.
// Sayilar PerkRegistry.Edge.cs sabitlerinden gelir.

// ═══════════════════════════════ Virtuoz: Akis ═══════════════════════════════

/// <summary>Akis'i besleyen basarili eylem turu (yalniz birincil, gercek tehdide bagli olgulardan).</summary>
public enum FlowAction
{
    None = 0,
    Attack = 1,
    Accent = 2,
    Parry = 3,
    Dodge = 4,
    Clash = 5,
    BloodAccept = 6,
    ShadowLunge = 7,
}

/// <summary>Bir Akis itmesinin sonucu.</summary>
public struct FlowPush
{
    public bool gained;
    public bool extended;
    public bool masteryStarted;
    public bool masteryExtended;
}

/// <summary>
/// C22-C26 Akis olcusu. Kurallar:
///  - Bir onceki eylemden FARKLI basarili eylem +1 yigin (en cok maxStacks) ve sureyi taban sureye yeniler; ayni eylemin
///    tekrari hicbir sey vermez (sureyi de yenilemez: tek tusa basarak surdurulemez).
///  - extendOnNovel (C24): son iki eylemde olmayan eylem sureyi novelExtension kadar uzatir (kalan sure tavanli).
///  - Hasar: agir darbe Akis'i sifirlar, hafif darbe lightHitLoss yigin dusurur; iska bir yigin.
///  - Pause (C25): Akis sayaci verilen sure kadar durur (tavanli kalan sure asilmaz).
///  - masteryEnabled (C26): tam Akis'ta Kesintisiz Icra baslar; yalniz yeni (son iki eylemde olmayan) eylemler uzatir,
///    toplam sure tavanli; bitince Akis sifirlanir ve masteryLockout sn yeniden baslamaz.
/// </summary>
public sealed class FlowMeter
{
    public int maxStacks = 5;
    public float baseDuration = 3.5f;
    public float maxRemaining = 7f;
    public bool extendOnNovel;
    public float novelExtension = 1.2f;
    public int lightHitLoss = 2;
    public float perStackShift01 = 0.024f;

    public bool masteryEnabled;
    public float masteryDuration = 4f;
    public float masteryExtension = 0.6f;
    public float masteryMaxTotal = 7f;
    public float masteryLockout = 10f;

    private int stacks;
    private float expiresAt = float.NegativeInfinity;
    private FlowAction last, prev;
    private float masteryUntil = float.NegativeInfinity;
    private float masteryCap = float.NegativeInfinity;
    private float masteryLockedUntil = float.NegativeInfinity;
    private bool masteryActive;

    public int Stacks { get { return stacks; } }
    public float Fill01 { get { return maxStacks > 0 ? (float)stacks / maxStacks : 0f; } }
    public bool MasteryActive { get { return masteryActive; } }
    public float ExpiresAt { get { return expiresAt; } }
    public float MasteryUntil { get { return masteryUntil; } }

    /// <summary>Gecis esigi kaymasi (negatif = erken). Tam Akis'ta en cok maxStacks * perStackShift01.</summary>
    public float WindowShift01 { get { return -perStackShift01 * stacks; } }

    public static bool IsNovel(FlowAction a, FlowAction last, FlowAction prev) { return a != FlowAction.None && a != last && a != prev; }

    public FlowPush Push(FlowAction a, float now)
    {
        FlowPush r = new FlowPush();
        if (a == FlowAction.None) return r;
        Tick(now);
        bool different = a != last;
        bool novel = IsNovel(a, last, prev);
        if (different)
        {
            if (stacks < maxStacks) { stacks++; r.gained = true; }
            float refreshed = now + baseDuration;
            if (refreshed > expiresAt) expiresAt = refreshed;
        }
        if (extendOnNovel && novel && stacks > 0)
        {
            float cap = now + maxRemaining;
            float next = Math.Min(cap, expiresAt + novelExtension);
            if (next > expiresAt) { expiresAt = next; r.extended = true; }
        }
        if (masteryEnabled)
        {
            if (masteryActive)
            {
                if (novel)
                {
                    float next = Math.Min(masteryCap, masteryUntil + masteryExtension);
                    if (next > masteryUntil) { masteryUntil = next; r.masteryExtended = true; }
                }
            }
            else if (stacks >= maxStacks && now >= masteryLockedUntil)
            {
                masteryActive = true;
                masteryUntil = now + masteryDuration;
                masteryCap = now + masteryMaxTotal;
                r.masteryStarted = true;
            }
        }
        if (different) { prev = last; last = a; }
        return r;
    }

    /// <summary>Hasar ya da hata: agir darbe sifirlar, hafif darbe yigin dusurur, iska bir yigin.</summary>
    public void Hurt(bool heavy, float now)
    {
        if (heavy) { Clear(now); return; }
        stacks = Math.Max(0, stacks - Math.Max(0, lightHitLoss));
        if (stacks == 0) Clear(now);
        else if (masteryActive && stacks < maxStacks) EndMastery(now);
    }

    public void Whiff(float now)
    {
        if (stacks <= 0) return;
        stacks--;
        if (stacks == 0) Clear(now);
        else if (masteryActive) EndMastery(now);
    }

    /// <summary>C25: Akis sayaci dt kadar durur (kalan sure tavani asilmaz). Ustalik suresi durmaz.</summary>
    public void Pause(float dt, float now)
    {
        if (stacks <= 0 || dt <= 0f) return;
        expiresAt = Math.Min(now + maxRemaining, expiresAt + dt);
    }

    public void Tick(float now)
    {
        if (masteryActive && now >= masteryUntil) { Clear(now); return; }
        if (stacks > 0 && now >= expiresAt) Clear(now);
    }

    private void EndMastery(float now)
    {
        masteryActive = false;
        masteryUntil = float.NegativeInfinity;
        masteryLockedUntil = now + masteryLockout;
    }

    private void Clear(float now)
    {
        if (masteryActive) EndMastery(now);
        stacks = 0;
        expiresAt = float.NegativeInfinity;
        last = FlowAction.None;
        prev = FlowAction.None;
    }

    /// <summary>Oda degisimi: Akis ve ustalik bekleme suresi sifirlanir.</summary>
    public void Reset()
    {
        stacks = 0;
        expiresAt = float.NegativeInfinity;
        last = prev = FlowAction.None;
        masteryActive = false;
        masteryUntil = masteryCap = masteryLockedUntil = float.NegativeInfinity;
    }

    public static FlowAction ActionOf(CombatFactKind k)
    {
        switch (k)
        {
            case CombatFactKind.HitLanded: return FlowAction.Attack;
            case CombatFactKind.AccentLanded: return FlowAction.Accent;
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry: return FlowAction.Parry;
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge: return FlowAction.Dodge;
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
            case CombatFactKind.ClashEven: return FlowAction.Clash;
            case CombatFactKind.BloodAccept: return FlowAction.BloodAccept;
            case CombatFactKind.ShadowLungeHit: return FlowAction.ShadowLunge;
            default: return FlowAction.None;
        }
    }
}

/// <summary>
/// C23 Staccato / C26: saldirinin gercek isabetinden sonra Dash/Parry/Kanli Kabul gecis esigini erkene ceker (farkli tur
/// gecis kaymasi). Saldiri basina bir kez. Etkin evrede gecis zaten yoktur (ActionTimeline); minRecovery01 alt siniri gecerli.
/// </summary>
public sealed class StaccatoRule
{
    public float shift01 = -0.2f;
    public float masteryShift01 = -0.35f;
    private long lastRoot;

    /// <summary>Bu saldiri koku icin uygulanacak kayma; daha once uygulandiysa 0.</summary>
    public float ShiftFor(long rootId, bool mastery)
    {
        if (rootId == 0 || rootId == lastRoot) return 0f;
        lastRoot = rootId;
        return mastery ? masteryShift01 : shift01;
    }

    public void Reset() { lastRoot = 0; }
}

/// <summary>
/// C25 Fermata: bilincli Es penceresi acikken Akis ve Tempo kaybi en cok maxSeconds durur (pencere basina); pencere
/// kapaninca bekleme baslar. Zorunlu toparlanma Es degildir (pencereyi Olcu izleyicisi acar).
/// </summary>
public sealed class FermataRule
{
    public float maxSeconds = 1.8f;
    public float cooldown = 6f;

    private float used;
    private float readyAt = float.NegativeInfinity;
    private bool wasOpen;

    public float Used { get { return used; } }

    /// <summary>Bu karede durdurma uygulanir mi? dt kadar sure harcar.</summary>
    public bool Tick(bool restOpen, float now, float dt)
    {
        if (!restOpen)
        {
            if (wasOpen && used > 0f) readyAt = now + cooldown;
            wasOpen = false;
            used = 0f;
            return false;
        }
        wasOpen = true;
        if (now < readyAt || used >= maxSeconds) return false;
        used += Math.Max(0f, dt);
        return true;
    }

    public void Reset() { used = 0f; readyAt = float.NegativeInfinity; wasOpen = false; }
}

// ═══════════════════════════════ Hazne: Tempo rezervi ═══════════════════════════════

/// <summary>
/// O14-O18 Tempo rezervi. Kurallar:
///  - Store: yalniz mesru fazla Tempo (birincil kazancin tavani asan kismi; cagiran ikincil kapsami eler). Donusum orani,
///    eylem basina tavan ve kapasite gecerli; StoringBlocked (O18 suruyor) iken hic depolanmaz.
///  - Release (O16): elle ve otomatik AYNI kurallar: en az minRelease rezerv, en cok maxRelease, Tempo tavanina kadar,
///    ortak bekleme; otomatik ek olarak kritik Tempo (autoBelow) ve aktif savas ister. O18 surerken kapali.
///  - AbsorbLoss (O17): agir darbenin Tempo kaybinin share orani rezervden, darbe basina tavanli.
///  - Leak: O15 yoksa rezerv yavasca sizar (kendiliginden azalmayan rezerv O15'in etkisidir).
/// </summary>
/// <summary>
/// Hazne'nin run durumu (inceleme 3, madde 8): rezerv ve butun bekleme/kilit anlari TEK yerde. Sahibi RunManager'dir
/// (odalar arasinda tasinir); run bitisinde ve ResetRunData'da Clear edilir. Perk davranisi bu nesneyi baglar ve
/// dogrudan yazar: sokumde geri yazilacak eski bir kopya yoktur.
/// </summary>
public sealed class HazneRunState
{
    public float value;
    public float releaseReadyAt = float.NegativeInfinity;
    public float peakReadyAt = float.NegativeInfinity;
    public float heavyReadyAt = float.NegativeInfinity;
    /// <summary>Her Clear'da artar: baglayan davranis eski run'a ait suren durumu (Ikinci Zirve) iz birakmadan kapatir.</summary>
    public int Epoch { get; private set; }

    public void Clear()
    {
        Epoch++;
        value = 0f;
        releaseReadyAt = float.NegativeInfinity;
        peakReadyAt = float.NegativeInfinity;
        heavyReadyAt = float.NegativeInfinity;
    }
}

public sealed class TempoReserve
{
    public float capacity = 30f;
    public float conversion = 0.6f;
    public float perActionCap = 12f;
    public float leakPerSecond = 0.5f;

    public float minRelease = 10f;
    public float maxRelease = 30f;
    public float releaseCooldown = 8f;
    public float autoBelow = 25f;
    public float manualHeadroom = 5f;

    public float heavyShare = 0.6f;
    public float heavyCap = 20f;

    private HazneRunState state = new HazneRunState();
    /// <summary>Bagli run durumu (rezerv + bekleme anlari).</summary>
    public HazneRunState State { get { return state; } }
    /// <summary>Run durumunu baglar (null: kendi bos durumu). Deger kapasiteye kisilir.</summary>
    public void Bind(HazneRunState s)
    {
        state = s ?? new HazneRunState();
        if (state.value > capacity) state.value = Math.Max(0f, capacity);
        if (state.value < 0f) state.value = 0f;
    }

    public float Value { get { return state.value; } private set { state.value = value; } }
    public bool StoringBlocked;
    private float releaseReadyAt { get { return state.releaseReadyAt; } set { state.releaseReadyAt = value; } }

    public bool IsFull { get { return capacity > 0f && Value >= capacity - 1e-4f; } }
    public float Fill01 { get { return capacity > 0f ? Math.Min(1f, Value / capacity) : 0f; } }
    public float ReleaseReadyAt { get { return releaseReadyAt; } }

    public void SetValue(float v) { Value = Math.Max(0f, Math.Min(capacity, v)); }

    /// <summary>Kapasite degisti (O15 acildi/kapandi): deger tavana kisilir.</summary>
    public void SetCapacity(float cap) { capacity = Math.Max(0f, cap); if (Value > capacity) Value = capacity; }

    public float Store(float overflow)
    {
        if (StoringBlocked || overflow <= 0f) return 0f;
        float add = Math.Min(overflow * Math.Max(0f, conversion), perActionCap);
        add = Math.Min(add, capacity - Value);
        if (add <= 0f) return 0f;
        Value += add;
        return add;
    }

    public void Leak(float dt)
    {
        if (leakPerSecond <= 0f || dt <= 0f || Value <= 0f) return;
        Value = Math.Max(0f, Value - leakPerSecond * dt);
    }

    /// <summary>Aktarim plani (yan etkisiz). 0 = aktarim yok.</summary>
    public float PlanRelease(float tempo, float maxTempo, float now, bool manual, bool inCombat, bool secondPeakActive)
    {
        if (secondPeakActive || now < releaseReadyAt || Value < minRelease) return 0f;
        if (manual) { if (tempo > maxTempo - manualHeadroom) return 0f; }
        else if (!inCombat || tempo >= autoBelow) return 0f;
        float room = Math.Max(0f, maxTempo - tempo);
        float amount = Math.Min(Math.Min(Value, maxRelease), room);
        return amount >= 1f ? amount : 0f;
    }

    /// <summary>Plani uygular: rezervden duser ve ortak beklemeyi baslatir. Donen deger aktarilan Tempo'dur.</summary>
    public float Release(float tempo, float maxTempo, float now, bool manual, bool inCombat, bool secondPeakActive)
    {
        float amount = PlanRelease(tempo, maxTempo, now, manual, inCombat, secondPeakActive);
        if (amount <= 0f) return 0f;
        Value -= amount;
        releaseReadyAt = now + releaseCooldown;
        return amount;
    }

    /// <summary>O17: agir darbe kaybinin karsilanan kismi (rezervden duser). Donen deger karsilanan Tempo'dur.</summary>
    public float AbsorbHeavyLoss(float loss)
    {
        if (loss <= 0f || Value <= 0f) return 0f;
        float want = Math.Min(loss * Math.Max(0f, heavyShare), heavyCap);
        float t = Math.Min(want, Value);
        Value -= t;
        return t;
    }

    /// <summary>Dogrudan harcama (O18): karsilanan miktar.</summary>
    public float Pay(float amount)
    {
        if (amount <= 0f || Value <= 0f) return 0f;
        float t = Math.Min(amount, Value);
        Value -= t;
        return t;
    }
}

/// <summary>
/// O18 Ikinci Zirve: rezerv tam doluyken baslar; surdukce normal Tempo kaybi (dusus, harcama, hasar) rezervden odenir ve
/// rezerv en az minDrain/sn erir. Depolama kapalidir (kendini bedelsiz besleyemez). Rezerv bitince ya da sure dolunca biter;
/// sonra bekleme.
/// </summary>
public sealed class SecondPeak
{
    public float duration = 8f;
    public float minDrainPerSecond = 5f;
    public float cooldown = 12f;

    private readonly TempoReserve reserve;
    private float until = float.NegativeInfinity;
    // Bekleme ani run durumunda (reserve.State): yeni run onceki run'in beklemesini devralmaz.
    private float readyAt { get { return reserve.State.peakReadyAt; } set { reserve.State.peakReadyAt = value; } }
    private bool active;

    public SecondPeak(TempoReserve reserve)
    {
        if (reserve == null) throw new ArgumentNullException("reserve");
        this.reserve = reserve;
    }

    public bool Active { get { return active; } }
    public float Until { get { return until; } }
    public float ReadyAt { get { return readyAt; } }

    public bool CanStart(float now) { return !active && now >= readyAt && reserve.IsFull; }

    public bool TryStart(float now)
    {
        if (!CanStart(now)) return false;
        active = true;
        until = now + duration;
        reserve.StoringBlocked = true;
        return true;
    }

    /// <summary>Tempo kaybinin rezervden odenen kismi; kalan kayip ana Tempo'dan duser.</summary>
    public float PayLoss(float loss)
    {
        if (!active || loss <= 0f) return 0f;
        float paid = reserve.Pay(loss);
        return paid;
    }

    public void Tick(float now, float dt)
    {
        if (!active) return;
        reserve.Pay(minDrainPerSecond * Math.Max(0f, dt));
        if (reserve.Value <= 0f || now >= until) Stop(now);
    }

    public void Stop(float now)
    {
        if (!active) return;
        active = false;
        until = float.NegativeInfinity;
        reserve.StoringBlocked = false;
        readyAt = now + cooldown;
    }

    /// <summary>Suren zirveyi iz birakmadan kapatir (bekleme baslatmaz; bekleme run durumuyla birlikte temizlenir).</summary>
    public void Reset() { active = false; reserve.StoringBlocked = false; until = float.NegativeInfinity; }
}

// ═══════════════════════════════ Kan Ayini ═══════════════════════════════

/// <summary>
/// I06 Kan Muhru: mevcut canin kucuk bir kismi feda edilir. Feda hasar DEGILDIR: olgu, Tempo, XP, Karsilik ya da "hasar
/// alma" odulu yoktur (bu sinif yalniz bedel ve muhur sayar). Her muhur odenen cani hatirlar (Kan Borcu tavani).
/// </summary>
public sealed class BloodSeals
{
    public int maxSeals = 3;
    public float costFraction = 0.1f;
    public float minCost = 5f;
    /// <summary>Feda sonrasi kalmasi gereken en az can (azami canin orani).</summary>
    public float minRemaining01 = 0.2f;
    public float cooldown = 1.5f;
    public float lifetime = 20f;

    private struct Seal { public float paid; public float until; }
    private readonly List<Seal> seals = new List<Seal>();
    private float readyAt = float.NegativeInfinity;

    public int Count { get { return seals.Count; } }

    /// <summary>Feda bedeli; feda yapilamiyorsa 0.</summary>
    public float PlanCost(float currentHp, float maxHp, float now)
    {
        if (now < readyAt || seals.Count >= maxSeals || maxHp <= 0f) return 0f;
        float cost = Math.Max(minCost, currentHp * costFraction);
        float floor = Math.Max(1f, maxHp * minRemaining01);
        if (currentHp - cost < floor) return 0f;
        return cost;
    }

    /// <summary>Odenen bedelle muhur olusturur (bedel cagiran tarafindan PlayerCombat.PayHealthCost ile odenmistir).</summary>
    public bool AddSeal(float paid, float now)
    {
        if (paid <= 0f || seals.Count >= maxSeals) return false;
        seals.Add(new Seal { paid = paid, until = now + lifetime });
        readyAt = now + cooldown;
        return true;
    }

    /// <summary>En eski muhuru harcar; odenen bedeli dondurur.</summary>
    public bool TryTake(float now, out float paid)
    {
        Expire(now);
        paid = 0f;
        if (seals.Count == 0) return false;
        paid = seals[0].paid;
        seals.RemoveAt(0);
        return true;
    }

    public void Expire(float now)
    {
        for (int i = seals.Count - 1; i >= 0; i--) if (now >= seals[i].until) seals.RemoveAt(i);
    }

    public void Clear() { seals.Clear(); readyAt = float.NegativeInfinity; }
}

/// <summary>
/// I08 Kan Borcu: muhurle isaretlenen dusmana sonraki dogrudan isabetler (her biri baska kok) odenen bedelin bir kismini
/// geri kazandirir. Toplam geri kazanim odenen bedelle sinirli; isaret suresi dolarsa kalan borc yanar.
/// </summary>
public sealed class BloodDebt
{
    public float duration = 8f;
    public float repayFraction = 0.3f;
    public float minRepay = 2f;

    public int EnemyId { get; private set; }
    public float Ledger { get; private set; }
    public float Repaid { get; private set; }
    public bool Active { get; private set; }
    public bool Completed { get; private set; }
    private float until;
    private long markRoot;
    private long lastRoot;

    public float Remaining { get { return Math.Max(0f, Ledger - Repaid); } }

    public void Mark(int enemyId, float paid, long rootId, float now)
    {
        EnemyId = enemyId;
        Ledger = Math.Max(0f, paid);
        Repaid = 0f;
        Active = Ledger > 0f && enemyId != 0;
        Completed = false;
        until = now + duration;
        markRoot = rootId;
        lastRoot = rootId;
    }

    /// <summary>Isaretli dusmana dogrudan isabet: geri kazanilacak can (0 = yok). Tamamlaninca Completed true olur.</summary>
    public float OnHit(int enemyId, long rootId, float now)
    {
        if (!Active) return 0f;
        if (now > until) { Active = false; return 0f; }
        if (enemyId != EnemyId || rootId == 0 || rootId == markRoot || rootId == lastRoot) return 0f;
        lastRoot = rootId;
        float step = Math.Max(minRepay, Ledger * repayFraction);
        float give = Math.Min(step, Remaining);
        Repaid += give;
        if (Remaining <= 1e-4f) { Completed = true; Active = false; }
        return give;
    }

    public void Tick(float now) { if (Active && now > until) Active = false; }

    public void Clear() { Active = false; Completed = false; Ledger = Repaid = 0f; EnemyId = 0; }
}

/// <summary>I09 Kurban Cemberi: sureli kan alani; alanin icinden dogrudan isabet iyilestirir, toplam butce sinirli.</summary>
public sealed class BloodField
{
    public float radius = 3.5f;
    public float duration = 5f;
    public float healPerHit = 4f;
    public float budget = 16f;
    public float cooldown = 6f;

    public bool Active { get; private set; }
    public float CenterX { get; private set; }
    public float CenterY { get; private set; }
    public float Left { get; private set; }
    private float until;
    private float readyAt = float.NegativeInfinity;
    private long lastRoot;

    public float Fill01 { get { return budget > 0f ? Left / budget : 0f; } }

    public bool TryOpen(float x, float y, float now)
    {
        if (Active || now < readyAt) return false;
        Active = true;
        CenterX = x; CenterY = y;
        Left = budget;
        until = now + duration;
        lastRoot = 0;
        readyAt = now + cooldown;
        return true;
    }

    public bool Contains(float x, float y)
    {
        float dx = x - CenterX, dy = y - CenterY;
        return dx * dx + dy * dy <= radius * radius;
    }

    /// <summary>Dogrudan isabet (oyuncu konumu): iyilestirme miktari; saldiri koku basina bir kez.</summary>
    public float OnHit(long rootId, float playerX, float playerY, float now)
    {
        Tick(now);
        if (!Active || rootId == 0 || rootId == lastRoot || !Contains(playerX, playerY)) return 0f;
        lastRoot = rootId;
        float h = Math.Min(healPerHit, Left);
        Left -= h;
        if (Left <= 1e-4f) Active = false;
        return h;
    }

    public void Tick(float now) { if (Active && now >= until) Active = false; }

    public void Reset() { Active = false; Left = 0f; readyAt = float.NegativeInfinity; }
}

public enum PactState { None = 0, Active = 1, Won = 2, Failed = 3 }

/// <summary>
/// I10 Kizil Ahit. Ahit suresince azami canin sealedFraction kadari muhurludur (iyilestirilemez). Normal/elit hedefte zafer
/// sure icinde oldurmektir; boss/mini bossta savas hedefi: bir kez denge kirmak ya da hedefin azami caninin bossDamage01
/// kadarini dogrudan hasarla vermek. Zamanlayici hedef senaryolu aradayken (giris, faz gecisi) islemez. Zafer: muhur
/// acilir ve muhurlu kapasitenin restoreFraction kadari iyilesir. Basarisizlik: muhur acilir, iyilesme yok.
/// </summary>
public sealed class CrimsonPact
{
    public float sealedFraction = 0.25f;
    public float duration = 12f;
    public float restoreFraction = 0.6f;
    public float bossDamage01 = 0.12f;

    public PactState State { get; private set; }
    public int TargetId { get; private set; }
    public bool BossObjective { get; private set; }
    public float SealedHealth { get; private set; }
    public float Elapsed { get; private set; }
    public float DamageDealt { get; private set; }
    private float damageGoal;

    public bool Active { get { return State == PactState.Active; } }
    public float TimeLeft01 { get { return duration > 0f ? Math.Max(0f, 1f - Elapsed / duration) : 0f; } }

    public void Start(int targetId, float playerMaxHp, bool bossObjective, float targetMaxHp)
    {
        State = PactState.Active;
        TargetId = targetId;
        BossObjective = bossObjective;
        SealedHealth = Math.Max(0f, playerMaxHp * sealedFraction);
        Elapsed = 0f;
        DamageDealt = 0f;
        damageGoal = Math.Max(1f, targetMaxHp * bossDamage01);
    }

    /// <summary>Zaman ilerlet. paused: hedef senaryolu arada (zamanlayici durur).</summary>
    public void Tick(float dt, bool paused)
    {
        if (State != PactState.Active) return;
        if (!paused) Elapsed += Math.Max(0f, dt);
        if (Elapsed >= duration) Fail();
    }

    public void OnTargetKilled(int enemyId)
    {
        if (State == PactState.Active && enemyId == TargetId) State = PactState.Won;
    }

    public void OnBalanceBroken(int enemyId)
    {
        if (State == PactState.Active && BossObjective && enemyId == TargetId) State = PactState.Won;
    }

    public void OnDirectDamage(int enemyId, float amount)
    {
        if (State != PactState.Active || !BossObjective || enemyId != TargetId || amount <= 0f) return;
        DamageDealt += amount;
        if (DamageDealt >= damageGoal) State = PactState.Won;
    }

    /// <summary>Oyuncu oldu, oda degisti ya da hedef savas disi kaldi.</summary>
    public void Fail() { if (State == PactState.Active) State = PactState.Failed; }

    /// <summary>
    /// Hedef dogrulanmis birincil olgu (dogrudan oldurme Kill / boss hedefi) olmadan oldu ya da kayboldu: ikincil hasar
    /// (P26, Nabiz, alan) ya da cevre oldurmesi zafer DEGILDIR (inceleme 3, madde 10). Zafer olgu sirasinda once yazilir.
    /// </summary>
    public void OnTargetLost() { Fail(); }

    /// <summary>Sonucu okur ve ahdi kapatir: zaferde iyilesme miktari, basarisizlikta 0. Muhur her durumda kalkar.</summary>
    public float Settle()
    {
        float heal = State == PactState.Won ? SealedHealth * restoreFraction : 0f;
        if (State == PactState.Won || State == PactState.Failed)
        {
            State = PactState.None;
            SealedHealth = 0f;
            TargetId = 0;
        }
        return heal;
    }

    /// <summary>Muhurlu kapasite (yalniz ahit suruyorken).</summary>
    public float CurrentSeal { get { return State == PactState.Active ? SealedHealth : 0f; } }

    public void Reset() { State = PactState.None; SealedHealth = 0f; TargetId = 0; Elapsed = 0f; DamageDealt = 0f; }
}

/// <summary>
/// Oyuncu caninin hasar disi degisimleri (inceleme 3, madde 10). Kurallar: bedel (PayHealthCost) hicbir zaman oldurmez ve
/// cani artirmaz; tavana kirpma (ClampHealthTo) yalniz indirir ve 1'in altina inmez; takas iadesi muhurlu tavani
/// (HealCeiling) asmaz ama zaten tavanin ustundeki cani da dusurmez.
/// </summary>
public static class PlayerHealthRules
{
    /// <summary>Odenebilecek bedel: odeme sonrasi can en az max(1, minRemaining); yetmiyorsa 0.</summary>
    public static float CostPayable(float current, float amount, float minRemaining)
    {
        if (!(amount > 0f) || !(current > 0f)) return 0f;
        return current - amount < Math.Max(1f, minRemaining) ? 0f : amount;
    }

    /// <summary>Tavana kirpma sonrasi can (yalniz indirir; tavan 1'in altindaysa dokunmaz).</summary>
    public static float ClampTo(float current, float ceiling)
    {
        if (!(ceiling >= 1f) || current <= ceiling) return current;
        return ceiling;
    }

    /// <summary>Takas iadesi sonrasi can: tavana kadar (tavan muhurlu kapasite dahil); ustundeyse oldugu gibi.</summary>
    public static float Refund(float current, float amount, float ceiling)
    {
        if (!(amount > 0f)) return current;
        return Math.Max(current, Math.Min(current + amount, ceiling));
    }
}

/// <summary>Ahit siniri: normal odada oda basina bir kez, boss/mini bossta bekleme suresiyle.</summary>
public sealed class PactLimiter
{
    public float bossCooldown = 25f;
    private bool usedThisRoom;
    private float bossReadyAt = float.NegativeInfinity;

    public bool CanStart(bool bossObjective, float now) { return bossObjective ? now >= bossReadyAt : !usedThisRoom; }

    public void NoteStarted(bool bossObjective, float now)
    {
        if (bossObjective) bossReadyAt = now + bossCooldown;
        else usedThisRoom = true;
    }

    public void ResetRoom() { usedThisRoom = false; }

    /// <summary>Run sonu: oda hakki ve boss beklemesi silinir.</summary>
    public void Reset() { usedThisRoom = false; bossReadyAt = float.NegativeInfinity; }
}

/// <summary>
/// I12 Son Damla: fazla iyilesmenin share orani kisa sure saklanir ve sonraki EKSIK cana gelen iyilestirmeye eklenir.
/// Bonus yalniz eksik cani doldurur (kendisi yeni fazla iyilesme uretemez: dongu yok); hazne tavanli ve sureli.
/// </summary>
public sealed class OverhealReservoir
{
    public float share = 0.5f;
    public float cap = 12f;
    public float lifetime = 8f;

    public float Stored { get; private set; }
    private float until = float.NegativeInfinity;

    /// <summary>Iyilestirme: amount ve tavana kadar eksik can. Donen deger uygulanacak (bonuslu) iyilestirmedir.</summary>
    public float Apply(float amount, float missing, float now)
    {
        if (now >= until) Stored = 0f;
        if (amount <= 0f) return amount;
        if (amount > missing)
        {
            float over = amount - Math.Max(0f, missing);
            float add = Math.Min(over * share, cap - Stored);
            if (add > 0f) { Stored += add; until = now + lifetime; }
            return amount;
        }
        float bonus = Math.Min(Stored, Math.Max(0f, missing - amount));
        Stored -= bonus;
        return amount + bonus;
    }

    public void Reset() { Stored = 0f; until = float.NegativeInfinity; }
}

// ═══════════════════════════════ kucuk siniyicilar ═══════════════════════════════

/// <summary>Esik refleksi (O13): deger esige ulasinca bir kez; esigin altina (rearmBelow) inene kadar ve bekleme dolana kadar yeniden yok.</summary>
public sealed class ThresholdReflex
{
    public float threshold = 100f;
    public float rearmBelow = 85f;
    public float cooldown = 8f;
    private bool armed = true;
    private float readyAt = float.NegativeInfinity;

    public bool Observe(float value, float now)
    {
        if (value < rearmBelow) armed = true;
        if (!armed || value < threshold - 1e-3f || now < readyAt) return false;
        armed = false;
        readyAt = now + cooldown;
        return true;
    }

    public void Reset() { armed = true; readyAt = float.NegativeInfinity; }
}

/// <summary>C29 Sessiz Baslangic: en az quietSeconds savas etkinligi yoksa sonraki saldiri hazirligi kisalir (bir kez).</summary>
public sealed class QuietStart
{
    public float quietSeconds = 2.5f;
    private float lastActivity = float.NegativeInfinity;
    private bool armedByRoom = true;

    public void Activity(float now) { lastActivity = now; armedByRoom = false; }

    /// <summary>Saldiri basliyor: hazirlik indirimi uygulanir mi? Uygulanirsa saldiri da etkinlik sayilir.</summary>
    public bool TryConsume(float now)
    {
        bool ok = armedByRoom || now - lastActivity >= quietSeconds;
        Activity(now);
        return ok;
    }

    public void ResetRoom() { armedByRoom = true; lastActivity = float.NegativeInfinity; }
}

/// <summary>
/// O12 Son Koz: yuksek kademeden (T2+) dusunce window sn icinde ilk HAFIF darbenin Tempo kaybi azalir; dusus basina bir
/// kez, iki kalkan arasinda bekleme. Agir darbe kapsam disi (ve hakki yakmaz).
/// </summary>
public sealed class TierDropShield
{
    public float window = 5f;
    public float lossMult = 0.5f;
    public float cooldown = 8f;
    private float until = float.NegativeInfinity;
    private float readyAt = float.NegativeInfinity;

    public void OnTierChanged(int from, int to, float now)
    {
        if (from >= 2 && to < 2 && now >= readyAt) until = now + window;
    }

    public float Apply(float loss, bool heavy, float now)
    {
        if (heavy || now > until || loss <= 0f) return loss;
        until = float.NegativeInfinity;
        readyAt = now + cooldown;
        return loss * lossMult;
    }

    public void Reset() { until = float.NegativeInfinity; readyAt = float.NegativeInfinity; }
}

/// <summary>O21 Derin Nefes: savasta bilincli bekleme (saldiri yok, darbe yok, yakin zamanda basari var) dususu kisa sure durdurur.</summary>
public sealed class DeepBreath
{
    public float holdSeconds = 1.6f;
    public float freezeSeconds = 2.5f;
    public float cooldown = 8f;
    public float recentSuccess = 6f;
    private float calmSince = float.NegativeInfinity;
    private float lastSuccess = float.NegativeInfinity;
    private float readyAt = float.NegativeInfinity;

    public void Disturbed(float now) { calmSince = now; }
    public void Success(float now) { lastSuccess = now; }

    /// <summary>Donen deger dondurulacak sure (0 = yok).</summary>
    public float Tick(bool inCombat, float now)
    {
        if (!inCombat) { calmSince = now; return 0f; }
        if (now < readyAt || now - lastSuccess > recentSuccess) return 0f;
        if (now - calmSince < holdSeconds) return 0f;
        readyAt = now + freezeSeconds + cooldown;
        calmSince = now;
        return freezeSeconds;
    }

    public void Reset() { calmSince = float.NegativeInfinity; lastSuccess = float.NegativeInfinity; readyAt = float.NegativeInfinity; }
}

/// <summary>
/// C21 Son Atim: iyilestirme jetonu ile odanin son oldurmesi window sn icinde denk gelirse (sira farketmez) bonus; oda
/// basina bir kez.
/// </summary>
public sealed class ClosingBeat
{
    public float window = 0.6f;
    private float lastKill = float.NegativeInfinity;
    private float lastHeal = float.NegativeInfinity;
    private float lastHealValue;
    private bool used;

    /// <summary>Son dusman oldu; bekleyen jeton varsa bonus tabanini dondurur.</summary>
    public float OnFinalKill(float now)
    {
        lastKill = now;
        if (used || now - lastHeal > window) return 0f;
        used = true;
        return lastHealValue;
    }

    public float OnHealToken(float value, float now)
    {
        lastHeal = now;
        lastHealValue = value;
        if (used || now - lastKill > window) return 0f;
        used = true;
        return value;
    }

    public void ResetRoom() { used = false; lastKill = lastHeal = float.NegativeInfinity; lastHealValue = 0f; }
}

/// <summary>C12 On Sezi: "bir nota kala" durumunun yukselen kenari (kalip zinciri basina bir ipucu).</summary>
public sealed class RisingEdge
{
    private bool prev;
    public bool Observe(bool value) { bool r = value && !prev; prev = value; return r; }
    public void Reset() { prev = false; }
}

/// <summary>
/// C13 Kusurlu Beste: en az minNotes notalik kalip ilerlemesi vurgu olmadan sifira duserse "bozuldu" (bir sarj, bekleme).
/// </summary>
public sealed class PatternBreakWatch
{
    public int minNotes = 2;
    public float cooldown = 5f;
    private int best;
    private float readyAt = float.NegativeInfinity;

    public void OnAccent() { best = 0; }

    /// <summary>Guncel en iyi ilerleme. Bozulma algilandiysa true.</summary>
    public bool Observe(int progress, float now)
    {
        bool broke = progress == 0 && best >= minNotes && now >= readyAt;
        if (progress == 0) best = 0;
        else if (progress > best) best = progress;
        if (!broke) return false;
        readyAt = now + cooldown;
        return true;
    }

    public void Reset() { best = 0; readyAt = float.NegativeInfinity; }
}

/// <summary>Anahtar basina bekleme + oda basina toplam sinir (I19, I20, I21, I27, I28...).</summary>
public sealed class KeyedLimiter
{
    public float cooldown;
    public int perRoomMax = int.MaxValue;
    private readonly RepeatLimiter limiter = new RepeatLimiter();
    private int roomCount;

    public bool TryUse(long key, float now)
    {
        if (roomCount >= perRoomMax) return false;
        if (cooldown > 0f && !limiter.TryInterval(key, cooldown, now)) return false;
        roomCount++;
        return true;
    }

    public void ResetRoom() { limiter.Reset(); roomCount = 0; }
}
