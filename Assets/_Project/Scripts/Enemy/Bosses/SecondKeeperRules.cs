using System;
using System.Collections.Generic;

/// <summary>
/// Hat 3F, Saniye Bekcisi (yazi-masasi-2.md 4.1, kullanici onayli 2026-12-05): tamamen ritimli boss. Saf.
/// - Faz 1 Metronom: ibre her vurusta (beat) tik atar; Bekci'nin her saldirisinin taahhut ani bir tike oturur.
/// - Faz 2 Catlak saat (%60): ritim aksar. Kalip (pattern) her vurusta: 1 = tik, 0 = atlanan (tik yok, saldiri inmez),
///   2 = cift (tik + yarim vurus sonra ikinci tik). Gecikmeli vurus atlanan yere oturur (beklenen tik gelmez, vurus gelir).
/// - Donan alan (faz gecisi): halka acilip bosluk birakir; zaman 1,2 sn durur (oyuncu hareket eder, donmus mermi vurmaz),
///   Bekci alani yarim tur dondurur, zaman geri akar. Bosluklar: yarim turdan sonra en az biri oyuncunun yakininda olur.
/// Ritim yalniz uyariyi UZATIR (adil taban alt sinirdir; EnemyBrain.FairWindupFor carpani >= 1).
/// </summary>
public sealed class ClockRhythm
{
    /// <summary>Faz 1 vurus araligi (sn): saniye "tik"i oyunda biraz yavas (okunur).</summary>
    public const float MetronomePeriod = 0.8f;
    /// <summary>Faz 2 araligi (biraz hizli) ve kalibi: atlanan ve cift vuruslar.</summary>
    public const float CrackedPeriod = 0.72f;
    public static readonly int[] CrackedPattern = { 1, 1, 0, 1, 2, 1, 1, 0, 2, 1 };
    public static readonly int[] SteadyPattern = { 1 };

    public float Origin { get; private set; }
    public float Period { get; private set; } = MetronomePeriod;
    public int[] Pattern { get; private set; } = SteadyPattern;

    public ClockRhythm(float origin, float period, int[] pattern)
    {
        Set(origin, period, pattern);
    }

    public void Set(float origin, float period, int[] pattern)
    {
        Origin = origin;
        Period = Math.Max(0.2f, period);
        Pattern = pattern != null && pattern.Length > 0 ? pattern : SteadyPattern;
    }

    /// <summary>k. vurusun kalip degeri (0 atlanan, 1 tik, 2 cift).</summary>
    public int Kind(long beat)
    {
        int n = Pattern.Length;
        int i = (int)(((beat % n) + n) % n);
        return Pattern[i];
    }

    public float BeatTime(long beat) => Origin + beat * Period;

    /// <summary>Zamana gore vurus indeksi (asagi yuvarlanmis).</summary>
    public long BeatAt(float time) => (long)Math.Floor((time - Origin) / Period);

    /// <summary>
    /// (after, until] araliginda duyulan tikler: zaman ve tik mi tak mi (iki vurusta bir perde). Cift vurusun ikinci tiki
    /// yarim vurus sonradir. Atlanan vurus tik uretmez.
    /// </summary>
    public void TicksBetween(float after, float until, List<(float time, bool tock)> into)
    {
        if (until <= after) return;
        long b = BeatAt(after) - 1;
        long end = BeatAt(until) + 1;
        for (; b <= end; b++)
        {
            int k = Kind(b);
            float t = BeatTime(b);
            if (k >= 1 && t > after && t <= until) into.Add((t, (b & 1) == 1));
            if (k == 2)
            {
                float t2 = t + Period * 0.5f;
                if (t2 > after && t2 <= until) into.Add((t2, true));
            }
        }
    }

    /// <summary>
    /// Saldirinin inebilecegi ilk an: now + minLead'den sonraki ilk duyulan tik (atlanan vurusa inmez; cift vurusun yarim
    /// tiki da gecerlidir). onSkipped: tersine yalniz ATLANAN vurusun yerine iner (faz 2 gecikmeli vurus).
    /// </summary>
    public float NextStrike(float now, float minLead, bool onSkipped = false)
    {
        float earliest = now + Math.Max(0f, minLead);
        long b = BeatAt(earliest);
        for (int guard = 0; guard < 4 * Pattern.Length + 8; guard++, b++)
        {
            int k = Kind(b);
            float t = BeatTime(b);
            if (onSkipped)
            {
                if (k == 0 && t >= earliest - 1e-4f) return t;
                continue;
            }
            if (k >= 1 && t >= earliest - 1e-4f) return t;
            if (k == 2 && t + Period * 0.5f >= earliest - 1e-4f) return t + Period * 0.5f;
        }
        // Kalipta atlanan yoksa (faz 1) gecikmeli vurus normal tike iner.
        return onSkipped ? NextStrike(now, minLead, false) : earliest;
    }

    /// <summary>
    /// Uyari carpani: darbe (hazirlik + atilma oncusu) tike otursun diye uyari uzar; asla kisalmaz (&gt;= 1).
    /// lead: taahhutten darbeye gecen sure (AttackDefinition.LeadSeconds).
    /// </summary>
    public float WindupScale(float now, float fairWindup, float lead = 0f, bool onSkipped = false)
    {
        if (fairWindup <= 0f) return 1f;
        lead = Math.Max(0f, lead);
        float at = NextStrike(now, fairWindup + lead, onSkipped);
        return Math.Max(1f, (at - lead - now) / fairWindup);
    }

    /// <summary>t'ye en yakin duyulan tikin uzakligi (sn, isaretli: + tik t'den once).</summary>
    public float OffsetToHeardTick(float t)
    {
        var l = new List<(float time, bool tock)>(8);
        TicksBetween(t - Period * 1.5f, t + Period * 1.5f, l);
        float best = float.MaxValue;
        foreach (var k in l) if (Math.Abs(t - k.time) < Math.Abs(best)) best = t - k.time;
        return best;
    }

    /// <summary>t'ye en yakin vurusun (atlanan dahil) turu: 0 atlanan, 1 tik, 2 cift.</summary>
    public int NearestBeatKind(float t) => Kind((long)Math.Round((t - Origin) / Period));
}

/// <summary>Donan alanin geometrisi (saf): saat yuzu halkasi, bosluklar, yarim tur.</summary>
public static class FrozenFieldRules
{
    public const int Hours = 12;
    public const int Gaps = 4;
    public const float FreezeSeconds = 1.2f;
    public const float TurnDegrees = 180f;
    /// <summary>Halka bu yaricapa gelince zaman durur: oyuncunun uzakligindan biraz iceride (oyuncu disarida kalir).</summary>
    public const float FreezeInsidePlayer = 1.6f, FreezeMinRadius = 2.2f, FreezeMaxRadius = 6.5f;

    /// <summary>
    /// Bosluk saatleri (0..11). Oyuncunun su anki saatine (playerHour) bosluk acilmaz (donmadan once guvenli gorunmesin);
    /// yarim turdan sonra oyuncunun saatine ya da bir yanina en az bir bosluk gelir (yetisilebilir). seed sabit secim verir.
    /// </summary>
    public static int[] GapHours(int playerHour, int seed)
    {
        playerHour = Mod(playerHour, Hours);
        var gaps = new List<int>(Gaps);
        // Yarim turdan sonra oyuncuya gelecek bosluk: oyuncunun karsisindaki saat (+-1).
        int side = Mod(seed, 3) - 1;
        gaps.Add(Mod(playerHour + Hours / 2 + side, Hours));
        // Kalan bosluklar: karistirilmis sirayla acgozlu secim; tutmazsa yeni karisim (cozum her zaman var: 12'lik halkada
        // oyuncu ve yanlari + ilk boslugun yanlari cikinca ayri uc saat kalir).
        var rng = new Random(seed * 7919 + 17);
        int first = gaps[0];
        for (int attempt = 0; attempt < 64 && gaps.Count < Gaps; attempt++)
        {
            gaps.Clear();
            gaps.Add(first);
            int[] order = new int[Hours];
            for (int i = 0; i < Hours; i++) order[i] = i;
            for (int i = Hours - 1; i > 0; i--) { int j = rng.Next(i + 1); int t = order[i]; order[i] = order[j]; order[j] = t; }
            foreach (int h in order)
            {
                if (gaps.Count >= Gaps) break;
                if (gaps.Contains(h) || h == playerHour || Mod(h - playerHour, Hours) == 1 || Mod(playerHour - h, Hours) == 1) continue;
                bool adjacent = false;
                foreach (int g in gaps) if (Mod(g - h, Hours) == 1 || Mod(h - g, Hours) == 1) adjacent = true;
                if (adjacent) continue; // bosluklar tek saat genisliginde, ayri ayri okunur
                gaps.Add(h);
            }
        }
        gaps.Sort();
        return gaps.ToArray();
    }

    public static bool IsGap(int hour, int[] gaps) => Array.IndexOf(gaps, Mod(hour, Hours)) >= 0;

    /// <summary>Saat (0..11) -> aci (derece, x ekseninden saat yonunun tersine); 0 = sag.</summary>
    public static float HourAngle(int hour) => Mod(hour, Hours) * (360f / Hours);

    /// <summary>Aci (derece) -> en yakin saat.</summary>
    public static int HourOf(float degrees) => Mod((int)Math.Round(degrees / (360f / Hours)), Hours);

    /// <summary>Yarim turdan sonraki saat.</summary>
    public static int Turned(int hour) => Mod(hour + (int)Math.Round(TurnDegrees / (360f / Hours)), Hours);

    /// <summary>Oyuncunun yarim turdan sonra en yakin bosluga acisal uzakligi (saat).</summary>
    public static int HoursToSafety(int playerHour, int[] gaps)
    {
        int best = Hours;
        foreach (int g in gaps)
        {
            int t = Turned(g);
            int d = Math.Min(Mod(t - playerHour, Hours), Mod(playerHour - t, Hours));
            if (d < best) best = d;
        }
        return best;
    }

    /// <summary>Donma yaricapi: oyuncu halkanin disinda kalir.</summary>
    public static float FreezeRadius(float playerDistance) =>
        Math.Min(FreezeMaxRadius, Math.Max(FreezeMinRadius, playerDistance - FreezeInsidePlayer));

    /// <summary>Donan alandan once Bekci saatin merkezine cekilir; oyuncu oraya cok yakinsa oyuncudan bu kadar uzaga.</summary>
    public const float CenterStandOff = 4.6f;

    /// <summary>
    /// Bekci'nin halkayi atacagi nokta: saat yuzunun merkezi; oyuncu merkeze CenterStandOff'tan yakinsa oyuncunun karsi
    /// yonunde CenterStandOff uzaklikta (alan icinde tutulur). Boylece halka her zaman oyuncunun iceresinde durabilir.
    /// </summary>
    public static UnityEngine.Vector2 StandPoint(UnityEngine.Vector2 center, UnityEngine.Vector2 player, UnityEngine.Rect bounds, float margin = 1.2f)
    {
        UnityEngine.Vector2 at = center;
        UnityEngine.Vector2 away = center - player;
        if (away.magnitude < CenterStandOff)
        {
            if (away.sqrMagnitude < 0.0001f) away = UnityEngine.Vector2.up;
            at = player + away.normalized * CenterStandOff;
        }
        at.x = Math.Max(bounds.xMin + margin, Math.Min(bounds.xMax - margin, at.x));
        at.y = Math.Max(bounds.yMin + margin, Math.Min(bounds.yMax - margin, at.y));
        // Kenara sikisti ve oyuncuya yaklastiysa ters yone (oyuncunun obur yanina) gec.
        if ((at - player).magnitude < CenterStandOff * 0.7f)
        {
            UnityEngine.Vector2 alt = player - away.normalized * CenterStandOff;
            alt.x = Math.Max(bounds.xMin + margin, Math.Min(bounds.xMax - margin, alt.x));
            alt.y = Math.Max(bounds.yMin + margin, Math.Min(bounds.yMax - margin, alt.y));
            if ((alt - player).magnitude > (at - player).magnitude) at = alt;
        }
        return at;
    }

    private static int Mod(int a, int m) => ((a % m) + m) % m;
}
