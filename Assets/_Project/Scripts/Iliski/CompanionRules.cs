using System;
using System.Collections.Generic;

/// <summary>Yoldasin rolu (hikaye-temeli §5; kullanici rolleri secti).</summary>
public enum CompanionRole { ArkadanHasar, Bitirici, HafifDestek }

/// <summary>
/// Yoldas kurallari (saf C#; iliski-sistemi §5-§7, yazi-masasi-2 §2). Yoldasin gucu iliskiden degil yoldas seviyesinden
/// gelir; kirginlik ve romantizm savas gucunu degistirmez. Yerden kaldirma yok (kullanici karari 2026-12-05).
/// </summary>
public static class CompanionRules
{
    /// <summary>Seviye esikleri (deneyim): 1:0, 2:4, 3:10, 4:18, 5:30.</summary>
    public static readonly float[] LevelXp = { 0f, 4f, 10f, 18f, 30f };
    public const int MaxLevel = 5;

    public const float XpRoomTogether = 1f;
    public const float XpKillTogether = 0.2f;
    public const float XpGuardSurvived = 0.5f;

    public const int RoomTogetherPerRun = 3;
    public const int KillsTogetherPerRoom = 5;
    public const float KillTogetherWindow = 3f;
    /// <summary>Elyra "Bu benimdi.": oyuncu son darbeyi, Elyra'nin vurusundan en cok bu kadar sn sonra vurdu.</summary>
    public const float StolenKillWindow = 1.2f;
    public const int GuardsPerRoom = 3;
    public const int GuardsPerRun = 6;
    public const int SavesPerRoom = 1;
    public const int SavesPerRun = 3;
    /// <summary>Fedakar olum: olumden onceki bu kadar sn icinde koruma ani + kritik yoldas.</summary>
    public const float SacrificeWindow = 4f;
    /// <summary>Kritik can orani (koruma +3, fedakar olum kosulu).</summary>
    public const float CriticalHealth01 = 0.3f;
    /// <summary>Kurtardi: oyuncunun cani bu oranin altindayken saldirani bitirmek.</summary>
    public const float SavedPlayerHealth01 = 0.25f;

    public const int FallWindowDays = 5;
    public const int FallsForGrudge = 3;
    public const int StreakForGrudge = 3;

    // Imza hamleleri (seviye 5)
    public const float ElyraBorrowCooldown = 20f;
    public const float LilithPauseSeconds = 0.6f;
    public const float LilithPauseRadius = 3f;
    public const float OzanLastNoteSeconds = 3f;

    public static CompanionRole RoleOf(string id)
    {
        switch (id)
        {
            case NpcIds.Elyra: return CompanionRole.ArkadanHasar;
            case NpcIds.Lilith: return CompanionRole.Bitirici;
            default: return CompanionRole.HafifDestek;
        }
    }

    public static int Level(float xp)
    {
        int lv = 1;
        for (int i = 1; i < LevelXp.Length; i++) if (xp + 1e-4f >= LevelXp[i]) lv = i + 1;
        return lv;
    }

    public static int Level(NpcBondState s) { return s == null ? 1 : Level(s.companionXp); }

    /// <summary>Seviye ilerledi mi: eklenen deneyimden sonraki seviye (onceki seviyeden buyukse cagiran sahne acabilir).</summary>
    public static int AddXp(NpcBondState s, float xp)
    {
        if (s == null || xp <= 0f) return Level(s);
        s.companionXp = Math.Min(LevelXp[LevelXp.Length - 1] + 100f, s.companionXp + xp);
        return Level(s);
    }

    /// <summary>Kosu basina cagri hakki: herhangi bir yoldas seviye 3'teyse 2, degilse 1.</summary>
    public static int CallsPerRun(IliskiSaveState all)
    {
        if (all == null) return 1;
        foreach (string id in NpcIds.Companions)
            if (Level(all.Get(id)) >= 3) return 2;
        return 1;
    }

    /// <summary>Yara suresi: 2 gun, seviye 4'te 1 gun.</summary>
    public static int InjuryDays(int level) { return level >= 4 ? 1 : 2; }

    public static bool IsInjured(NpcBondState s, int dayIndex) { return s != null && s.injuredThroughDay >= dayIndex; }

    /// <summary>Cagrilabilir: acilmis ve yarali degil (kirginlik cagriyi engellemez, ilke 2).</summary>
    public static bool Available(NpcBondState s, int dayIndex) { return s != null && s.unlocked && !IsInjured(s, dayIndex); }

    /// <summary>Yaraliysa kac gun kaldi (bugun dahil); degilse 0.</summary>
    public static int InjuredDaysLeft(NpcBondState s, int dayIndex)
    {
        return s == null || s.injuredThroughDay < dayIndex ? 0 : s.injuredThroughDay - dayIndex + 1;
    }

    /// <summary>
    /// Yoldas dustu (olmez): dusus gununden sonra InjuryDays gun daha yarali (dusus gunu kosusu zaten biter). Son 5 gunde
    /// ucuncu dususse "Beni hep one atiyorsun" kirginligi baslar; basladiysa true.
    /// </summary>
    public static bool Fall(NpcBondState s, int dayIndex)
    {
        if (s == null) return false;
        int days = InjuryDays(Level(s));
        s.injuredThroughDay = Math.Max(s.injuredThroughDay, dayIndex + days);
        s.fallDays.Add(dayIndex);
        s.fallDays.RemoveAll(d => d <= dayIndex - FallWindowDays);
        IliskiRules.Remember(s, MemoryKinds.Dustu, dayIndex);
        if (s.fallDays.Count >= FallsForGrudge) return IliskiRules.StartGrudge(s, "hep-one-atiyorsun", dayIndex);
        return false;
    }

    /// <summary>Imza hamlesi seviye 5'te.</summary>
    public static bool SignatureUnlocked(NpcBondState s) { return Level(s) >= MaxLevel; }

    /// <summary>Rolun ikinci hamlesi seviye 2'de (Elyra delici atis, Lilith ikinci bitirme, Ozan ikinci sarki).</summary>
    public static bool SecondMoveUnlocked(NpcBondState s) { return Level(s) >= 2; }

    public static bool IsSacrificialDeath(float deathTime, float lastGuardTime, bool companionCriticalAtGuard, bool killedByInterposedHit)
    {
        if (killedByInterposedHit) return true;
        return lastGuardTime > -1000f && deathTime - lastGuardTime <= SacrificeWindow && companionCriticalAtGuard;
    }

    /// <summary>
    /// Yoldas, gecerli sonla biten kosunun SON BOSS odasinda gercekten bulundu mu (K43, kullanici karari 2026-12-08).
    /// Kosu son odanin temizlenmesiyle tamamlandigi icin son baslayan oda (run.roomCompanion) son odadir; o oda boss odasi
    /// degilse (rota verisi olmayan eski duzen) sayilmaz. Kosunun baska bir odasinda cagrilmis olmak yetmez; yoldasin o
    /// odada dusmus olmasi sonucu degistirmez (sag kalma sarti kararlastirilmadi).
    /// </summary>
    public static bool InFinalBossRoom(CompanionRunState run, string id, bool lastRoomIsBoss)
    {
        return run != null && lastRoomIsBoss && !string.IsNullOrEmpty(id) && run.roomCompanion == id;
    }

    /// <summary>
    /// Bir koruma aniyla biten kirginlik nedenleri (iliski-sistemi §7: barisma istegi "onu bir odada korumak"). Yalniz
    /// gumus konusmasi korunmayi isteyen ya da baska barisma yolu olmayan yoldas kirginliklari; "sus" bitirmeyle,
    /// "demonking-oldu" hikayeyle ilgilidir ve burada yoktur.
    /// </summary>
    public static bool GuardForgives(string grudge)
    {
        switch (grudge)
        {
            case "hep-one-atiyorsun":
            case "yalan":
            case "yirmi-yil-alay":
            case "lilith-sirri":
            case "sarkimi-dinlemedin": // Ozan: "Bir kosuda beni koru. Belki sonra calarim."
                return true;
            default:
                return false;
        }
    }
}

/// <summary>
/// Ortak oldurme penceresinin defteri (saf; CompanionField kullanir). Oyuncunun oldurucu darbesinde olum olayi
/// (EnemyBase.OnAnyEnemyKilled) darbenin kendi olayindan (OnAnyDamageResolved) once gelebilir; karar olum aninda
/// verilirse son oyuncu temasi henuz yazilmamis olur. Bu yuzden olum yalniz kaydedilir, karar oldurucu darbenin olayi
/// geldiginde ya da kare sonunda (darbesiz olum) verilir. Iki olay sirasinda da ayni sonucu verir.
/// </summary>
public class KillTogetherLedger<T>
{
    private readonly Dictionary<T, float> playerHitAt = new Dictionary<T, float>();
    private readonly Dictionary<T, float> companionHitAt = new Dictionary<T, float>();
    private readonly Dictionary<T, float> killedAt = new Dictionary<T, float>();

    /// <summary>Karari bekleyen olum sayisi.</summary>
    public int PendingCount => killedAt.Count;

    public void NotePlayerHit(T enemy, float now) { playerHitAt[enemy] = now; }
    public void NoteCompanionHit(T enemy, float now) { companionHitAt[enemy] = now; }

    /// <summary>Dusman oldu: karar ertelenir (ilk olum ani gecerlidir).</summary>
    public void NoteKilled(T enemy, float now) { if (!killedAt.ContainsKey(enemy)) killedAt[enemy] = now; }

    /// <summary>
    /// Bekleyen olumu cozer ve dusmanin kayitlarini siler. together: oyuncu ve yoldas olumden onceki pencerede vurdu.
    /// playerStole: son darbe oyuncunun, yoldas hemen once vurmustu. Bekleyen olum yoksa false (kayitlara dokunmaz).
    /// </summary>
    public bool TryResolve(T enemy, out bool together, out bool playerStole)
    {
        together = playerStole = false;
        if (!killedAt.TryGetValue(enemy, out float at)) return false;
        bool p = playerHitAt.TryGetValue(enemy, out float pt) && at - pt <= CompanionRules.KillTogetherWindow;
        bool c = companionHitAt.TryGetValue(enemy, out float ct) && at - ct <= CompanionRules.KillTogetherWindow;
        together = p && c;
        playerStole = p && c && pt >= ct && at - ct < CompanionRules.StolenKillWindow;
        killedAt.Remove(enemy);
        playerHitAt.Remove(enemy);
        companionHitAt.Remove(enemy);
        return true;
    }

    /// <summary>Bekleyen olumleri listeye ekler (kare sonu cozumu icin).</summary>
    public void CollectPending(List<T> into)
    {
        foreach (KeyValuePair<T, float> kv in killedAt) into.Add(kv.Key);
    }
}

/// <summary>
/// Kosu ici yoldas sayaci (saf; kosu basinda yeni). Cagri hakki, oda ve kosu sinirlari, imza kullanimi.
/// </summary>
public class CompanionRunState
{
    public int callsAllowed = 1;
    public int callsUsed;
    /// <summary>Siradaki odaya cagrilan (kapida secilen) yoldas; bos = yok.</summary>
    public string pendingCall = "";
    /// <summary>Bu odadaki yoldas; bos = yok.</summary>
    public string activeCompanion = "";
    /// <summary>
    /// Son baslayan odada gercekten sahaya cikan (dogan) yoldas; bos = yok. Oda bitince silinmez: kosu sonu, yoldas odadan
    /// ayrildiktan sonra (son paneli kapaninca) islenir ve Ozan'in son boss odasinda bulunup bulunmadigi buradan okunur
    /// (K43). Sonraki oda baslarken ve yeni oda sahnesi yuklenirken temizlenir.
    /// </summary>
    public string roomCompanion = "";
    public int roomsTogether;
    public int guardsThisRun;
    public int savesThisRun;
    public int bondThisRun;
    public bool lastNoteUsed;
    // oda
    public int guardsThisRoom, savesThisRoom, killsTogetherThisRoom, finishesThisRoom;
    public bool companionDownThisRoom;

    public bool CanCall => callsUsed < callsAllowed;

    public void BeginRoom()
    {
        guardsThisRoom = savesThisRoom = killsTogetherThisRoom = finishesThisRoom = 0;
        companionDownThisRoom = false;
        roomCompanion = "";
    }

    /// <summary>Kapida secilen cagriyi odaya baslatir: hak dusulur. Basladiysa yoldas kimligi.</summary>
    public string ConsumeCall()
    {
        if (string.IsNullOrEmpty(pendingCall) || !CanCall) { pendingCall = ""; activeCompanion = ""; return ""; }
        activeCompanion = pendingCall;
        pendingCall = "";
        callsUsed++;
        return activeCompanion;
    }

    public bool TryCountGuard()
    {
        if (guardsThisRoom >= CompanionRules.GuardsPerRoom || guardsThisRun >= CompanionRules.GuardsPerRun) return false;
        guardsThisRoom++;
        guardsThisRun++;
        return true;
    }

    public bool TryCountSave()
    {
        if (savesThisRoom >= CompanionRules.SavesPerRoom || savesThisRun >= CompanionRules.SavesPerRun) return false;
        savesThisRoom++;
        savesThisRun++;
        return true;
    }

    public bool TryCountKillTogether()
    {
        if (killsTogetherThisRoom >= CompanionRules.KillsTogetherPerRoom) return false;
        killsTogetherThisRoom++;
        return true;
    }

    public bool TryCountRoomTogether()
    {
        if (roomsTogether >= CompanionRules.RoomTogetherPerRun) return false;
        roomsTogether++;
        return true;
    }
}
