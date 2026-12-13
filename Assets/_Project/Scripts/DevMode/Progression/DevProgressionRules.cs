using System;
using System.Collections.Generic;

// Developer Mode Ilerleme saf kurallari. Unity'ye dokunmaz; OmurgaHarness (DevModeIlerlemeTests.cs) sinar.
// DevModeRules.cs ile ayni kalip: her build'de derlenir ama girisi yoktur (kendisi hicbir sey acmaz ve durum degistirmez).
// Unity tarafi (DevSmith, DevEconomyMeter, panel) yalniz editor, development ve test build'inde derlenir.

/// <summary>Demirci isleminin uc ayri kipi. Onizleme hicbir durumu degistirmez; ikisi gercek islemdir.</summary>
public enum DevSmithMode
{
    /// <summary>Gercek islem, oyunun kendi zari (WeaponProgressionService degismeden).</summary>
    Normal = 0,
    /// <summary>Gercek islem, zar onceden verilir (yalniz test oturumu; WeaponProgressionService.DevNextRoll).</summary>
    SabitZar = 1,
    /// <summary>Yalniz sonuc onizlemesi: saf kurallarla hesaplanir, hicbir sey harcanmaz/yazilmaz.</summary>
    Onizleme = 2,
}

/// <summary>Onizlemedeki olasi bir sonuc.</summary>
public struct DevSmithOutcome
{
    public WeaponAttemptOutcome outcome;
    /// <summary>Bu sonucun olasiligi (0..1).</summary>
    public float chance;
    public int level;
    public WeaponRarity rarity;
    public bool heldByFloor;
}

/// <summary>
/// Demirci zari ve onizlemesi (saf). Zar kurali WeaponProgressionService.Execute ile aynidir: zar [0,1) ve
/// 0.9999999'a kirpilir, zar &lt; sans ise basari. Sonuclar WeaponUpgradeRules'tan gelir (ayni kural, kopya yok).
/// </summary>
public static class DevSmithDice
{
    /// <summary>WeaponProgressionService.Execute'un zar kirpmasi.</summary>
    public const float MaxRoll = 0.9999999f;

    public static float Clamp(float roll)
    {
        if (float.IsNaN(roll) || roll < 0f) return 0f;
        return roll > MaxRoll ? MaxRoll : roll;
    }

    /// <summary>
    /// Istenen sonucu verecek zar. Basari: 0 (sans &gt; 0 gerekir). Basarisizlik: MaxRoll (sans &lt; 1 gerekir; %100'de
    /// basarisizlik imkansizdir). Imkansizsa false ve neden.
    /// </summary>
    public static bool RollFor(bool success, float chance, out float roll, out string reason)
    {
        reason = "";
        if (success)
        {
            roll = 0f;
            if (chance <= 0f) { reason = "Başarı şansı %0: sabit zarla da başarı imkânsız."; return false; }
            return true;
        }
        roll = MaxRoll;
        if (chance >= 1f) { reason = "Başarı şansı %100: başarısızlık imkânsız (oyun kuralı)."; return false; }
        return true;
    }

    /// <summary>Verilen zarla seviye denemesinin sonucu (durum degismez).</summary>
    public static DevSmithOutcome ResolveLevel(int level, WeaponRarity rarity, float roll, float chance)
    {
        LevelAttemptResult r = WeaponUpgradeRules.ResolveLevelAttempt(level, rarity, Clamp(roll), chance);
        return new DevSmithOutcome { outcome = r.outcome, chance = 1f, level = r.newLevel, rarity = rarity, heldByFloor = r.heldByFloor };
    }

    /// <summary>Verilen zarla uyandirma denemesinin sonucu (durum degismez).</summary>
    public static DevSmithOutcome ResolveAwaken(int level, WeaponRarity rarity, float roll, float chance)
    {
        AwakenAttemptResult r = WeaponUpgradeRules.ResolveAwakenAttempt(rarity, Clamp(roll), chance);
        return new DevSmithOutcome { outcome = r.outcome, chance = 1f, level = level, rarity = r.newRarity };
    }

    /// <summary>Olasi butun sonuclar ve olasiliklari (basari / basarisizlik). Olasiligi 0 olan sonuc listelenmez.</summary>
    public static List<DevSmithOutcome> Preview(WeaponNextAction action, int level, WeaponRarity rarity, float chance)
    {
        var list = new List<DevSmithOutcome>(2);
        if (action == WeaponNextAction.Maxed) return list;
        float p = chance < 0f ? 0f : chance > 1f ? 1f : chance;
        if (p > 0f)
        {
            DevSmithOutcome s = action == WeaponNextAction.Awaken ? ResolveAwaken(level, rarity, 0f, chance) : ResolveLevel(level, rarity, 0f, chance);
            s.chance = p;
            list.Add(s);
        }
        if (p < 1f)
        {
            DevSmithOutcome f = action == WeaponNextAction.Awaken ? ResolveAwaken(level, rarity, MaxRoll, chance) : ResolveLevel(level, rarity, MaxRoll, chance);
            f.chance = 1f - p;
            list.Add(f);
        }
        return list;
    }
}

/// <summary>
/// Olculen kosu ekonomisi (S05: ekonomi degerleri degismez, yalniz olculur). Oda basina kosu bankasindaki kaynak artisi
/// ve run envanterine giren esya adedi. Bir oda, baslangicindan bir sonraki odanin baslangicina (ya da kosu sonuna) kadar
/// sayilir: kapidan secilen altin odulu sonraki oda temizlenince verilir ve o odaya yazilir (oyunun kendi zamanlamasi).
/// Banka herhangi bir turde azalirsa (yeni kosu: banka sifirlandi) yeni kosu baslar.
/// </summary>
public sealed class DevEconomyLedger
{
    public sealed class Room
    {
        public int index;
        public string room;
        public bool boss;
        public int[] gained;
        public int items;
    }

    public readonly List<Room> Rooms = new List<Room>();
    /// <summary>Bir onceki kosunun odalari (yeni kosu baslayinca devredilir; kosu sonu raporu icin).</summary>
    public readonly List<Room> PreviousRooms = new List<Room>();
    public int RunCount { get; private set; }
    private int[] baseBank;
    private int baseItems;
    private Room current;
    private readonly int types;

    public DevEconomyLedger(int resourceTypes) { types = Math.Max(1, resourceTypes); }

    public Room Current => current;

    public void Reset()
    {
        Rooms.Clear();
        PreviousRooms.Clear();
        current = null;
        baseBank = null;
        baseItems = 0;
    }

    /// <summary>Yeni oda basladi (anlik banka ve run envanteri toplam adedi).</summary>
    public void BeginRoom(int index, string room, bool boss, int[] bank, int items)
    {
        if (baseBank != null && Dropped(bank, items)) NewRun();
        else if (baseBank == null) RunCount = Math.Max(RunCount, 1);
        if (current != null) Sample(bank, items);
        current = new Room { index = index, room = room ?? "?", boss = boss, gained = new int[types] };
        Rooms.Add(current);
        baseBank = Copy(bank);
        baseItems = items;
    }

    /// <summary>Acik odanin kazancini gunceller (her karede cagrilabilir).</summary>
    public void Sample(int[] bank, int items)
    {
        if (current == null || baseBank == null) return;
        if (Dropped(bank, items)) { NewRun(); return; }
        for (int i = 0; i < types; i++) current.gained[i] = At(bank, i) - At(baseBank, i);
        current.items = items - baseItems;
    }

    private void NewRun()
    {
        if (Rooms.Count > 0)
        {
            PreviousRooms.Clear();
            PreviousRooms.AddRange(Rooms);
        }
        Rooms.Clear();
        current = null;
        baseBank = null;
        RunCount++;
    }

    private bool Dropped(int[] bank, int items)
    {
        if (items < baseItems) return true;
        for (int i = 0; i < types; i++) if (At(bank, i) < At(baseBank, i)) return true;
        return false;
    }

    public int Total(int type)
    {
        int t = 0;
        foreach (Room r in Rooms) t += At(r.gained, type);
        return t;
    }

    /// <summary>Oda basina ortalama (boss odalari dahil ya da haric). Oda yoksa NaN.</summary>
    public float Average(int type, bool includeBoss)
    {
        int n = 0, t = 0;
        foreach (Room r in Rooms)
        {
            if (!includeBoss && r.boss) continue;
            n++;
            t += At(r.gained, type);
        }
        return n == 0 ? float.NaN : t / (float)n;
    }

    private static int At(int[] a, int i) => a != null && i >= 0 && i < a.Length ? a[i] : 0;

    private int[] Copy(int[] a)
    {
        var c = new int[types];
        for (int i = 0; i < types; i++) c[i] = At(a, i);
        return c;
    }
}
