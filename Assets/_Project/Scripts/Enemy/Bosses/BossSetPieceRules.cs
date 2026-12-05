using System;
using System.Collections.Generic;

/// <summary>Ebeveyn faz 3'unun Pencere sonucu (yazi-masasi-2.md 4.4). Taken: aciklikta olduruldu, esya "alinan" surumu;
/// Given: aciklik gecti, cumle tamamlandi, esya "verilen" surumu.</summary>
public enum ParentWindowOutcome { None = 0, Taken = 1, Given = 2 }

/// <summary>Pencere durumu: Off (kural kapali), Chain (zincir: can dusmez), Window (aciklik: yalniz agir darbe), Closed.</summary>
public enum ParentWindowPhase { Off = 0, Chain = 1, Window = 2, Closed = 3 }

/// <summary>Pencere sonrasi dal islemi: obur ebeveynde hicbiri; ilk ebeveynde oldurme menusuz secim, gecis mevcut secim.</summary>
public enum ParentBranchAction { None = 0, KillSilently = 1, OfferChoice = 2 }

/// <summary>
/// Hat 3F: iki ebeveynin ortak faz 3 kurali "Pencere" (yazi-masasi-2.md 4.4, kullanici onayli 2026-12-05, menusuz). Saf.
/// - Zincir boyunca can dusmez (dokuz cetik / bes yuk ilerler).
/// - Zincir bitince 3,5 sn aciklik: can yalniz AGIR darbeyle duser. Kalan can 2-3 agir darbeliktir: her agir darbenin can
///   hasari aciklik canininin 1/3'u ile 1/2'si arasina sikistirilir (silah ne olursa olsun 2 ya da 3 darbe).
/// - Aciklikta olum: Taken (cumle kesilir). Aciklik gecerse: Given (cumle tamamlanir, mevcut birak/oldur secimi gelir).
/// Agir darbe esigi yarikla aynidir (AstralArenaCatalog.rift.heavyPressure01; IsHeavy).
/// </summary>
public sealed class ParentWindowState
{
    public const float WindowSeconds = 3.5f;
    public const int MinHeavyHits = 2, MaxHeavyHits = 3;
    /// <summary>Yarik verisi okunamazsa kullanilan agir darbe esigi (AstralArenaCatalog.RiftRules varsayilani).</summary>
    public const float DefaultHeavyPressure01 = 0.3f;

    public ParentWindowPhase Phase { get; private set; } = ParentWindowPhase.Off;
    public ParentWindowOutcome Outcome { get; private set; } = ParentWindowOutcome.None;
    public float WindowStart { get; private set; }
    public float WindowEnd { get; private set; }
    public float WindowHealth { get; private set; }
    public int HeavyHits { get; private set; }
    public int IgnoredHits { get; private set; }

    public bool Locked => Phase == ParentWindowPhase.Chain || Phase == ParentWindowPhase.Closed;
    public bool Open => Phase == ParentWindowPhase.Window;

    public void BeginChain()
    {
        Phase = ParentWindowPhase.Chain;
        Outcome = ParentWindowOutcome.None;
        HeavyHits = 0;
        IgnoredHits = 0;
    }

    /// <summary>Aciklik acilir; kalan can (aciklik cani) burada sabitlenir.</summary>
    public void OpenWindow(float now, float health, float seconds = WindowSeconds)
    {
        Phase = ParentWindowPhase.Window;
        WindowStart = now;
        WindowEnd = now + Math.Max(0.1f, seconds);
        WindowHealth = Math.Max(1f, health);
    }

    /// <summary>Gelen can hasari -> uygulanacak can hasari.</summary>
    public float Gate(float healthDamage, bool heavy)
    {
        switch (Phase)
        {
            case ParentWindowPhase.Off:
                return healthDamage;
            case ParentWindowPhase.Window:
                if (healthDamage <= 0f) return 0f;
                if (!heavy) { IgnoredHits++; return 0f; }
                HeavyHits++;
                return Clamp(healthDamage, WindowHealth / MaxHeavyHits, WindowHealth / MinHeavyHits);
            default:
                if (healthDamage > 0f) IgnoredHits++;
                return 0f;
        }
    }

    /// <summary>Sure doldu mu: dolduysa Given ile kapanir ve true doner (bir kez).</summary>
    public bool Tick(float now)
    {
        if (Phase != ParentWindowPhase.Window || now < WindowEnd) return false;
        Phase = ParentWindowPhase.Closed;
        Outcome = ParentWindowOutcome.Given;
        return true;
    }

    /// <summary>Aciklikta olum: Taken.</summary>
    public bool NoteKilled()
    {
        if (Phase != ParentWindowPhase.Window) return false;
        Phase = ParentWindowPhase.Closed;
        Outcome = ParentWindowOutcome.Taken;
        return true;
    }

    public void Reset()
    {
        Phase = ParentWindowPhase.Off;
        Outcome = ParentWindowOutcome.None;
        HeavyHits = 0;
        IgnoredHits = 0;
    }

    /// <summary>Agir darbe (AstralArenaProps.IsHeavy ile ayni kural): denge kirildi ya da baski esik payini gecti.</summary>
    public static bool IsHeavy(bool didBreak, bool balanceBroke, float pressure, float maxStability, float threshold01)
    {
        if (didBreak || balanceBroke) return true;
        return maxStability > 0f && pressure >= maxStability * threshold01;
    }

    private static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;
}

/// <summary>Pencere sonucunun dal karari (koşu yapisindaki ikinci secimle ayni yere yazilir: RunManager.routeSecondChoice).</summary>
public static class ParentBranchRules
{
    public static ParentBranchAction After(bool firstParent, ParentWindowOutcome outcome)
    {
        if (!firstParent || outcome == ParentWindowOutcome.None) return ParentBranchAction.None;
        return outcome == ParentWindowOutcome.Taken ? ParentBranchAction.KillSilently : ParentBranchAction.OfferChoice;
    }
}

/// <summary>
/// Run'a ozgu ebeveyn kaydi (RunManager.parentRecord; ResetRunData temizler): iki Pencere'nin sonucu ve Demon King faz 2'de
/// donmus halkin arkasina kac kez saklanildigi (-1 = olculmedi). 3C (Ozan'in son dizesi, Ayaz'in kirginligi, gumus) okur.
/// </summary>
[Serializable]
public class ParentRunRecord
{
    public ParentWindowOutcome firstParent = ParentWindowOutcome.None;
    public ParentWindowOutcome otherParent = ParentWindowOutcome.None;
    public int hidBehindPeople = -1;
    /// <summary>Ebeveynde kahramanin adinin soylendigi saniye anlari (Ebe'nin gorevi icin: ilk kez mi).</summary>
    public int namedMoments;

    public void Clear()
    {
        firstParent = ParentWindowOutcome.None;
        otherParent = ParentWindowOutcome.None;
        hidBehindPeople = -1;
        namedMoments = 0;
    }

    public ParentWindowOutcome Get(bool first) => first ? firstParent : otherParent;

    public void Set(bool first, ParentWindowOutcome o)
    {
        if (first) firstParent = o;
        else otherParent = o;
    }
}

/// <summary>
/// Saniye ani (yazi-masasi-2.md 4.4; hikaye-temeli.md 8): zaman durur, boss tek cumle soyler, dovus surer. Ilk kez gorulunce
/// cumleye kahramanin adi eklenir (Ebe'nin gorevi, 3C). Ad henuz yoksa (3C) cumle adsiz kalir. "{ad}" isareti adin yeridir.
/// </summary>
public static class SecondMomentRules
{
    public const string NameToken = "{ad}";
    /// <summary>Ebeveyn saniye aninin suresi (sn, gercek zaman).</summary>
    public const float ParentHoldSeconds = 3.2f;

    public static string Compose(string line, string heroName, bool sayName)
    {
        if (string.IsNullOrEmpty(line)) return line ?? "";
        bool hasName = sayName && !string.IsNullOrEmpty(heroName);
        if (line.Contains(NameToken))
        {
            if (hasName) return line.Replace(NameToken, heroName);
            // Ad yok: isaret ve onundeki baglac/virgul/bosluk duser.
            string s = line.Replace(", " + NameToken, "").Replace(" " + NameToken, "").Replace(NameToken + ", ", "").Replace(NameToken, "");
            return s.Trim();
        }
        return hasName ? line.TrimEnd() + " " + heroName + "." : line;
    }
}

/// <summary>Faz gecisinde arena degisimi: faz -> arena sahne adi (AstralArenaBuilder prefab adi). Bos = arena degismez.</summary>
public static class ArenaShiftRules
{
    /// <summary>Faz gecisi suresi arena degisiyorsa bu kadar uzar (yeniden kurulum + oyuncunun yeni odayi gormesi).</summary>
    public const float ShiftExtraSeconds = 1.2f;

    public static bool Wants(string currentArena, string nextArena) =>
        !string.IsNullOrEmpty(nextArena) && !string.Equals(currentArena, nextArena, StringComparison.Ordinal);
}
