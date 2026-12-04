using System;

/// <summary>
/// Mühürlü elit (Docs/design/yazi-masasi-2.md 3.2 A; kullanici karari 2026-12-05): elit, oyuncunun EN SON aldigi Muhurdar
/// armaganinin muhrunu tasir ve o Muhurdar'in etkisini oyuncuya karsi kullanir. Muhur elit profilinden ayri bir katmandir;
/// 11 elit profilinin her biriyle birlesir. Kosuda henuz armagan yoksa muhursuz elit gelir. Saf C# (harness):
///  - Çatlak Saat: elitin hazirliklari windupCut (0,2 sn) kisalir; adil uyari tabaninin altina inmez.
///  - Kızıl Örs: elitin oyuncu gardina baskisi (gard kirma) ve sarsintisi x1,4.
///  - Yankı Korosu: elitin her ucuncu saldirisi 0,5 sn sonra bir yankiyla tekrar eder (StrikeEcho).
///  - Dipsiz Kuyu: elit saldiriya hazirlanirken oyuncuyu hafifce kendine ceker.
/// Hangi odada ve hangi oranla (oneri, veride: Resources/EliteSealConfig): elit odasinda her elit %50 ve odanin ilk eliti
/// her zaman muhurlu; savas odasinin olasilikli elitleri %25; mini boss ve boss odalari muhursuz (oradaki dovusun
/// kendi kurali var). Ortak A'da elit yok; ilk muhurlu elit en erken Ortak B'nin elit odasinda gorulur.
/// </summary>
[Serializable]
public sealed class EliteSealRules
{
    public const int None = -1;

    // ── etkiler ──
    public float windupCut = 0.2f;
    public float guardCostScale = 1.4f;
    public float shakeScale = 1.4f;
    public int echoEvery = 3;
    public float echoDelay = 0.5f;
    /// <summary>Yankinin hasari (asil vurusun payi).</summary>
    public float echoDamage = 0.75f;
    /// <summary>Kuyu cekimi (m/sn): oyuncunun yuruyus hizinin kucuk bir payi; Dash'i ve Parry'yi bozmaz.</summary>
    public float pullSpeed = 0.9f;
    public float pullMinRange = 1.1f;
    public float pullMaxRange = 7f;

    // ── siklik (oneri) ──
    public float eliteRoomChance = 0.5f;
    public bool eliteRoomFirstSealed = true;
    public float combatRoomChance = 0.25f;
    public float miniBossRoomChance = 0f;
    public float bossRoomChance = 0f;

    public float ChanceFor(RunRoomKind room)
    {
        switch (room)
        {
            case RunRoomKind.Elite: return eliteRoomChance;
            case RunRoomKind.MiniBoss: return miniBossRoomChance;
            case RunRoomKind.Boss: return bossRoomChance;
            default: return combatRoomChance;
        }
    }

    /// <summary>
    /// Elite muhur secimi. lastKeeper: son alinan armaganin Muhurdar'i (0..3; None = armagan yok). sealedInRoom: bu odada
    /// simdiye kadar muhurlenen elit. roll01: [0,1) zar. Donus: Muhurdar (0..3) ya da None.
    /// </summary>
    public int Pick(int lastKeeper, RunRoomKind room, int sealedInRoom, double roll01)
    {
        if (lastKeeper < 0 || lastKeeper > 3) return None;
        float chance = ChanceFor(room);
        if (chance <= 0f) return None;
        if (room == RunRoomKind.Elite && eliteRoomFirstSealed && sealedInRoom == 0) return lastKeeper;
        return roll01 < chance ? lastKeeper : None;
    }

    /// <summary>Çatlak Saat: hazirlik windupCut kisalir, taban (adil uyari) altina inmez; zaten tabandaysa degismez.</summary>
    public static float CutWindup(float windup, float floor, float cut)
    {
        if (windup <= floor) return windup;
        return Math.Max(floor, windup - Math.Max(0f, cut));
    }

    /// <summary>Kuyu cekimi bu karede ne kadar (m): menzil bandinda ve oyuncu serbestken (Dash/sendeleme yok).</summary>
    public float PullStep(float distance, bool playerFree, float dt)
    {
        if (!playerFree || distance <= pullMinRange || distance > pullMaxRange || dt <= 0f) return 0f;
        return Math.Min(pullSpeed * dt, distance - pullMinRange);
    }
}
