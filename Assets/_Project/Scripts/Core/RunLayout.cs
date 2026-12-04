using System;
using System.Collections.Generic;

/// <summary>Kosu duzenindeki oda turu (RoomSO.encounterType ve isBossRoom'dan; EncounterType ile ayni sira).</summary>
public enum RunRoomKind
{
    Combat = 0,
    Elite = 1,
    MiniBoss = 2,
    Boss = 3,
}

/// <summary>
/// Kosu duzeni (Docs/design/kosu-yapisi.md; kullanici onayli kalip hikaye-temeli.md bolum 8): ortak bolum ve rota
/// kalibi, kalibin denetimi ve sure tahmini. Saf C#: RouteChapterSO verisi, derleme on kontrolu (TempoBuild), izole
/// Unity kosu testi ve harness ayni kurali kullanir. Sayilar asistan tahminidir; 3E'de oynanis olcumuyle duzeltilir.
/// </summary>
public static class RunLayout
{
    private const RunRoomKind C = RunRoomKind.Combat, E = RunRoomKind.Elite, M = RunRoomKind.MiniBoss, B = RunRoomKind.Boss;

    /// <summary>Ortak A: 3 savas + mini boss; B: 2 savas + elit + ilk buyuk boss; C: 2 savas + Buyuk Seytan (form secimi).</summary>
    public static readonly RunRoomKind[] Common = { C, C, C, M, C, C, E, B, C, C, B };

    /// <summary>Rota I: 2 savas + rota bossu; Rota II: 2 savas + elit. Ardindan ebeveyn bossu (rota verisinde ayri alan).</summary>
    public static readonly RunRoomKind[] Route = { C, C, B, C, C, E };

    /// <summary>Ebeveynden sonra: ikinci secim "oldur" ise obur ebeveyn, sonra her durumda Reddedilen Yari.</summary>
    public const int EndBossesSpare = 1, EndBossesKill = 2;

    public static RunRoomKind KindOf(int encounterType, bool isBossRoom)
    {
        if (encounterType == (int)RunRoomKind.Elite) return RunRoomKind.Elite;
        if (encounterType == (int)RunRoomKind.MiniBoss) return RunRoomKind.MiniBoss;
        if (isBossRoom || encounterType == (int)RunRoomKind.Boss) return RunRoomKind.Boss;
        return RunRoomKind.Combat;
    }

    /// <summary>Kalip farklari (bos liste = uyuyor). label hata metnine yazilir.</summary>
    public static List<string> Check(IList<RunRoomKind> actual, IList<RunRoomKind> pattern, string label)
    {
        var errors = new List<string>();
        int n = actual != null ? actual.Count : 0;
        if (n != pattern.Count)
            errors.Add(label + ": " + n + " oda, kalip " + pattern.Count);
        for (int i = 0; i < Math.Min(n, pattern.Count); i++)
            if (actual[i] != pattern[i])
                errors.Add(label + " " + (i + 1) + ". oda " + actual[i] + ", kalip " + pattern[i]);
        return errors;
    }

    /// <summary>Tam kosu: ortak + rota + ebeveyn + (oldur ise obur ebeveyn) + son boss.</summary>
    public static List<RunRoomKind> FullRun(bool killOther)
    {
        var run = new List<RunRoomKind>(Common);
        run.AddRange(Route);
        run.Add(RunRoomKind.Boss); // ebeveyn
        for (int i = 0; i < (killOther ? EndBossesKill : EndBossesSpare); i++) run.Add(RunRoomKind.Boss);
        return run;
    }

    /// <summary>Son boss'a kadarki boss sayisi (mini boss haric; son boss haric). Kullanici karari: 4-5.</summary>
    public static int BossesBeforeFinal(bool killOther)
    {
        int n = 0;
        foreach (RunRoomKind k in FullRun(killOther)) if (k == RunRoomKind.Boss) n++;
        return n - 1;
    }

    public static int Count(IEnumerable<RunRoomKind> rooms, RunRoomKind kind)
    {
        int n = 0;
        foreach (RunRoomKind k in rooms) if (k == kind) n++;
        return n;
    }

    // ───────────────────────── sure tahmini (dakika) ─────────────────────────
    // Usta oyuncu, oda turu basina [en az, en cok] (RunRoomKind sirasi). Gerekce kosu-yapisi.md "Sure hesabi":
    // savas odasi 2 dalga ~15 dusman (yogunluk katmani), boss 40-60 kilic vurusu + fazlar.
    public static readonly float[] VeteranMin = { 0.9f, 1.2f, 1.0f, 1.5f };
    public static readonly float[] VeteranMax = { 1.2f, 1.6f, 1.5f, 2.5f };
    /// <summary>Oda arasi (kapi secimi, odul, yukleme) her gecis.</summary>
    public const float TransitionMin = 0.15f, TransitionMax = 0.25f;
    /// <summary>Kosu basi Hub, dukkan ve demirci.</summary>
    public const float HubMin = 1f, HubMax = 2f;
    /// <summary>Ilk oynayista savas suresi carpani (gecis ve Hub carpilmaz).</summary>
    public const float NewPlayerFactor = 2f;

    /// <summary>Kullanici hedefleri (2026-12-04): ilk oynayislarda 40-70 dk, alisinca 20-30 dk.</summary>
    public const float TargetNewMin = 40f, TargetNewMax = 70f, TargetVeteranMin = 20f, TargetVeteranMax = 30f;

    public static void Estimate(IList<RunRoomKind> rooms, bool newPlayer, out float min, out float max)
    {
        float f = newPlayer ? NewPlayerFactor : 1f;
        min = HubMin;
        max = HubMax;
        for (int i = 0; i < rooms.Count; i++)
        {
            int k = (int)rooms[i];
            min += VeteranMin[k] * f;
            max += VeteranMax[k] * f;
            if (i > 0)
            {
                min += TransitionMin;
                max += TransitionMax;
            }
        }
    }
}
