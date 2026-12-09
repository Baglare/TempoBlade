using System;

/// <summary>
/// Annenin Kilici kitinin saf durum makinesi (K20, danisman taslagi; Unity'siz, harness'te sinanir).
/// Basarili savunma bir "karsilik penceresi" acar (tek pencere; yenisi eskisinin yerini alir). Pencere icinde savunulan
/// rakibe inen ilk gercek isabet pencereyi harcar ve savunma-karsilik zincirini bir artirir. Pencere kullanilmadan
/// kapanirsa, oyuncu hasar alirsa ya da savunma hatasi yaparsa zincir kopar. Zincirin zaman asimi vardir.
/// </summary>
public sealed class AnneninKarsilik
{
    public bool WindowOpen { get; private set; }
    /// <summary>Pencereyi acan savunmanin rakibi (0 = bilinmiyor: herhangi bir rakibe gecerli).</summary>
    public int WindowEnemyId { get; private set; }
    public float WindowUntil { get; private set; }
    /// <summary>Pencereyi Perfect Parry acti.</summary>
    public bool WindowPerfect { get; private set; }
    /// <summary>Pencereyi Dash (Yemin) acti.</summary>
    public bool WindowFromDodge { get; private set; }

    public int Chain { get; private set; }
    public float ChainLastTime { get; private set; }

    public void Reset()
    {
        CloseWindow();
        Chain = 0;
        ChainLastTime = 0f;
    }

    private void CloseWindow()
    {
        WindowOpen = false;
        WindowEnemyId = 0;
        WindowUntil = 0f;
        WindowPerfect = false;
        WindowFromDodge = false;
    }

    public void Open(int enemyId, float now, float duration, bool perfect, bool fromDodge)
    {
        // Ayni rakibe ust uste savunmada daha guclu olan kalir (Perfect, Dash'ten gelen pencerenin yerine gecer, tersi olmaz).
        bool sameLive = WindowOpen && now <= WindowUntil && WindowEnemyId == enemyId;
        bool keepPerfect = sameLive && WindowPerfect;
        bool keepStrong = sameLive && !WindowFromDodge;
        WindowOpen = true;
        WindowEnemyId = enemyId;
        WindowUntil = Math.Max(sameLive ? WindowUntil : 0f, now + Math.Max(0f, duration));
        WindowPerfect = perfect || keepPerfect;
        WindowFromDodge = fromDodge && !keepStrong && !perfect;
    }

    /// <summary>Gercek isabet: pencere aciksa ve rakip uygunsa pencereyi harcar, zinciri artirir.</summary>
    public bool TryConsume(int enemyId, float now, out bool perfect, out bool fromDodge)
    {
        perfect = false;
        fromDodge = false;
        if (!WindowOpen || now > WindowUntil) return false;
        if (WindowEnemyId != 0 && enemyId != WindowEnemyId) return false;
        perfect = WindowPerfect;
        fromDodge = WindowFromDodge;
        CloseWindow();
        Chain++;
        ChainLastTime = now;
        return true;
    }

    /// <summary>Zaman: kullanilmayan pencere zinciri koparir; zincir zaman asimi. Degisiklik olduysa true.</summary>
    public bool Tick(float now, float chainTimeout)
    {
        bool changed = false;
        if (WindowOpen && now > WindowUntil)
        {
            CloseWindow();
            Chain = 0;
            changed = true;
        }
        if (Chain > 0 && now - ChainLastTime > chainTimeout)
        {
            Chain = 0;
            changed = true;
        }
        return changed;
    }

    /// <summary>Oyuncu hasar aldi ya da savunma hatasi yapti: zincir ve acik pencere kapanir.</summary>
    public bool Break()
    {
        bool had = Chain > 0 || WindowOpen;
        Reset();
        return had;
    }

    /// <summary>Saf hesap: karsilik ek hasar orani.</summary>
    public static float CounterShare(bool perfect, bool fromDodge, float baseShare, float perfectShare, float dodgeShare,
        bool mythic, float mythicMult, bool accentOath, float accentMult)
    {
        float s = fromDodge ? dodgeShare : (perfect ? perfectShare : baseShare);
        if (mythic) s *= Math.Max(1f, mythicMult);
        if (accentOath) s *= Math.Max(1f, accentMult);
        return Math.Max(0f, s);
    }
}
