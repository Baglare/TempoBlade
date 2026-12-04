using System;
using System.Collections.Generic;

// Ses yonlendirmesinin saf kurallari (Unity cagrisi yok; Tools/OmurgaHarness ile denenir). Calisma katmani: AudioManager.
// Katalog (AudioCueDefinition) NE calacagini (klip, ses duzeyi, pitch, varyasyon) tutar; burasi NASIL calacagini tutar:
// grup, oncelik, ayni olaydan en cok kac ses, muzigi bastirma ve katmanlar. 2C ses icerigi klipleri katalogdan ekler,
// bu tabloyu yalniz yeni olay ya da yeni katman gerekirse degistirir.

/// <summary>Bir olayin ustune eklenen ikinci ses (ornek: Kusursuz Parry = govde + tiz cat + cinlama).</summary>
public struct AudioLayer
{
    public AudioEventId id;
    /// <summary>Ana sesten sonra gecikme (sn, ses saati; zaman olcegi ve duraklamadan etkilenmez).</summary>
    public float delay;
    /// <summary>Katmanin kendi ses duzeyi carpani.</summary>
    public float volume;

    public static AudioLayer Of(AudioEventId id, float volume = 1f, float delay = 0f)
    {
        return new AudioLayer { id = id, volume = volume, delay = delay };
    }
}

public struct AudioRoute
{
    public AudioGroup group;
    /// <summary>0-100: ses siniri dolunca dusuk oncelikli ses yerini yeniye verir; daha yuksege vermez.</summary>
    public int priority;
    /// <summary>Ayni olaydan ayni anda en cok bu kadar ses (doluysa en eskisi kesilir).</summary>
    public int maxVoices;
    /// <summary>Muzigi bu carpana indirir (1 = bastirmaz).</summary>
    public float duck;
    /// <summary>Bastirmanin tutma suresi (sn).</summary>
    public float duckSeconds;
    public AudioLayer[] layers;

    public bool Ducks => duck < 0.999f && duckSeconds > 0f;
}

public static class AudioRouting
{
    /// <summary>Butun gruplarda ayni anda en cok bu kadar efekt sesi (muzik haric).</summary>
    public const int MaxVoices = 24;

    private static readonly AudioLayer[] None = new AudioLayer[0];
    private static readonly Dictionary<AudioEventId, AudioRoute> routes = new Dictionary<AudioEventId, AudioRoute>();

    static AudioRouting()
    {
        const AudioGroup P = AudioGroup.Player, E = AudioGroup.Enemy, W = AudioGroup.World;

        // Parry ailesi: uc ayri kimlik. Kusursuz tiz ve parlak, normal bogucuk ve kisa, saptirma metalik ve yukari kayan.
        Set(AudioEventId.PlayerPerfectParry, P, 95, 2, 0.45f, 0.22f,
            AudioLayer.Of(AudioEventId.LayerParryCrack, 1f), AudioLayer.Of(AudioEventId.LayerParryRing, 0.7f, 0.015f));
        Set(AudioEventId.PlayerParry, P, 85, 2, 1f, 0f, AudioLayer.Of(AudioEventId.LayerParryThud, 0.9f));
        Set(AudioEventId.PlayerDeflect, P, 85, 3, 1f, 0f, AudioLayer.Of(AudioEventId.LayerDeflectPing, 1f));
        Set(AudioEventId.PlayerParryStart, P, 60, 2);
        Set(AudioEventId.PlayerParryFocused, P, 45, 1);
        Set(AudioEventId.PlayerParryFail, P, 70, 2);
        Set(AudioEventId.PlayerCounter, P, 80, 2);
        Set(AudioEventId.Clash, P, 88, 2, 0.6f, 0.18f);

        Set(AudioEventId.PlayerAttack, P, 55, 3);
        Set(AudioEventId.PlayerWhiff, P, 40, 2);
        Set(AudioEventId.PlayerDash, P, 65, 2);
        Set(AudioEventId.PlayerDamageTaken, P, 90, 2, 0.55f, 0.35f);
        Set(AudioEventId.PlayerDeath, P, 100, 1, 0.2f, 1.5f);
        Set(AudioEventId.PlayerFinisher, P, 90, 1, 0.5f, 0.4f);
        Set(AudioEventId.PlayerHeal, P, 60, 1);

        Set(AudioEventId.EnemyPerfectParry, E, 88, 2, 0.6f, 0.25f, AudioLayer.Of(AudioEventId.LayerParryThud, 0.8f));
        Set(AudioEventId.EnemyParry, E, 80, 2, 1f, 0f, AudioLayer.Of(AudioEventId.LayerParryThud, 0.6f));
        // Vurus uc katman: govde et (EnemyHurt klibi) + bicak kesigi + kisik metal tiki (2C).
        Set(AudioEventId.EnemyHurt, E, 45, 4, 1f, 0f,
            AudioLayer.Of(AudioEventId.LayerHitCut, 1f), AudioLayer.Of(AudioEventId.LayerHitMetal, 1f, 0.003f));
        Set(AudioEventId.EnemyDeath, E, 55, 3);
        Set(AudioEventId.EnemyStun, E, 50, 2);
        Set(AudioEventId.EnemyAttack, E, 50, 3);
        Set(AudioEventId.EnemyBossPhaseTransition, E, 95, 1, 0.4f, 0.8f);
        Set(AudioEventId.EnemyBossBulletBurst, E, 60, 2);

        Set(AudioEventId.ProjectileLaunch, W, 30, 4);
        Set(AudioEventId.ProjectileHit, W, 35, 4);
        Set(AudioEventId.ProjectileDeflect, W, 50, 3);

        // Tempo kademeleri: oyuncunun kendi ilerleyisi; T3 girisi muzigi bir an acar (Kirilma muzigi zaten sert girer).
        Set(AudioEventId.TempoTierUp1, P, 62, 1);
        Set(AudioEventId.TempoTierUp2, P, 66, 1);
        Set(AudioEventId.TempoTierUp3, P, 75, 1, 0.75f, 0.25f);
        Set(AudioEventId.TempoTierDown, P, 58, 1);

        // Arena nesneleri (dunya). Levha carpmasi ve kristal kirilmasi seyrek ve buyuk: muzigi kisa kisar.
        Set(AudioEventId.ArenaSlabCrack, W, 55, 2);
        Set(AudioEventId.ArenaSlabImpact, W, 80, 2, 0.6f, 0.3f);
        Set(AudioEventId.ArenaCrystalHit, W, 55, 3);
        Set(AudioEventId.ArenaCrystalShatter, W, 78, 2, 0.7f, 0.25f);
        Set(AudioEventId.ArenaRiftFall, W, 70, 3);

        // Hat 3F: Bekci'nin tiki ritmin kendisidir (muzik altinda kaybolmasin: yuksek oncelik, kisa).
        Set(AudioEventId.BossClockTick, E, 85, 2);
        Set(AudioEventId.BossSecondFreeze, E, 92, 1, 0.35f, 0.9f);
        Set(AudioEventId.BossRiftOpen, W, 86, 2, 0.6f, 0.35f);
    }

    private static void Set(AudioEventId id, AudioGroup group, int priority, int maxVoices, float duck = 1f, float duckSeconds = 0f,
        params AudioLayer[] layers)
    {
        routes[id] = new AudioRoute
        {
            group = group, priority = priority, maxVoices = Math.Max(1, maxVoices), duck = duck, duckSeconds = duckSeconds,
            layers = layers != null && layers.Length > 0 ? layers : None
        };
    }

    /// <summary>Olayin yonlendirmesi. Tabloda olmayan olay (yeni eklenen): Player grubu, orta oncelik, katmansiz.</summary>
    public static AudioRoute For(AudioEventId id)
    {
        if (routes.TryGetValue(id, out AudioRoute r)) return r;
        return new AudioRoute { group = AudioGroup.Player, priority = 50, maxVoices = 2, duck = 1f, layers = None };
    }

    /// <summary>Katman olayi mi (tek basina cagrilmaz, AudioRouting ekler).</summary>
    public static bool IsLayer(AudioEventId id) => (int)id >= 100;

    /// <summary>Bir olayin katmanlarinin kendi yonlendirmesi: grup ve oncelik ana olaydan gelir.</summary>
    public static AudioRoute ForLayer(AudioEventId parent, AudioLayer layer)
    {
        AudioRoute p = For(parent);
        return new AudioRoute { group = p.group, priority = p.priority, maxVoices = p.maxVoices, duck = 1f, layers = None };
    }
}

/// <summary>
/// Tempo kademe sesi (saf, 2C). Kaynak kademe olgusudur (TempoManager.PublishTierFact): yukselis olgusu yalniz gercek
/// kazancla, dusus olgusu yalniz hasarla yayimlanir; dogal sonum ve harcama sessizdir, kademe sesi spam olmaz.
/// </summary>
public static class AudioTempoCue
{
    /// <summary>rising: TierUp olgusu; newTier: olgunun kademesi (magnitude). Ses yoksa None.</summary>
    public static AudioEventId For(bool rising, int newTier)
    {
        if (!rising) return newTier < 3 ? AudioEventId.TempoTierDown : AudioEventId.None;
        switch (newTier)
        {
            case 1: return AudioEventId.TempoTierUp1;
            case 2: return AudioEventId.TempoTierUp2;
            case 3: return AudioEventId.TempoTierUp3;
            default: return AudioEventId.None;
        }
    }
}

/// <summary>Muzik katmaninin bir vurustaki sesi: klip (Tick/Pulse), vurus araligina oranla gecikme, muzige gore ses duzeyi.</summary>
public struct MusicLayerHit
{
    public int clip;
    public float beatFraction;
    public float gain;
}

/// <summary>
/// Muzik katmani (saf, 2C; kullanici karari 2026-12-04 "kodla ince katman"). Savas muziginin (BGM_BladeInMotion) ustune
/// vurus haritasina oturan iki vurmali: T1 ara vuruslarda tik, T2 ayrica guclu-zayif alcak nabiz ve cekyrek tik. T0, sakin
/// muzik ve Kirilma (T3) katmansizdir. Vurus haritasi Tools/SesUretim/sentez.py ile parcadan cikarilir (tempo parca boyunca
/// ~166'dan ~167 BPM'ye kayar; sabit izgara kayardi). Sayilar Tools/SesUretim/sentez.py layer_hits ile aynidir.
/// </summary>
public static class MusicLayerRules
{
    public const int Tick = 0;
    public const int Pulse = 1;
    public const int MaxHitsPerBeat = 3;

    /// <summary>Bu vurusta calacak sesleri buffer'a yazar, sayisini dondurur (buffer en az MaxHitsPerBeat).</summary>
    public static int Hits(int tier, int beatIndex, MusicLayerHit[] buffer)
    {
        int n = 0;
        if (tier >= 1)
            buffer[n++] = new MusicLayerHit { clip = Tick, beatFraction = 0.5f, gain = 0.29f };
        if (tier >= 2)
        {
            buffer[n++] = new MusicLayerHit { clip = Pulse, beatFraction = 0f, gain = (beatIndex & 1) == 0 ? 0.55f : 0.33f };
            buffer[n++] = new MusicLayerHit { clip = Tick, beatFraction = 0.75f, gain = 0.15f };
        }
        return n;
    }

    /// <summary>time anina esit ya da ondan sonraki ilk vurusun sirasi (yoksa beats.Length).</summary>
    public static int FirstBeatAtOrAfter(float[] beats, float time)
    {
        if (beats == null) return 0;
        int lo = 0, hi = beats.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (beats[mid] < time) lo = mid + 1; else hi = mid;
        }
        return lo;
    }

    /// <summary>i. vurusun araligi (sonraki vurusa kadar); son vurusta bir oncekinin araligi.</summary>
    public static float Period(float[] beats, int i)
    {
        if (beats == null || beats.Length < 2) return 0.36f;
        if (i + 1 < beats.Length) return beats[i + 1] - beats[i];
        return beats[beats.Length - 1] - beats[beats.Length - 2];
    }

    /// <summary>Vurus haritasi metni: satir basina saniye; '#' ile baslayan ve bos satirlar atlanir. Sirali olmayan atilir.</summary>
    public static float[] ParseBeats(string text)
    {
        var list = new List<float>();
        if (string.IsNullOrEmpty(text)) return list.ToArray();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            if (!float.TryParse(line, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
                    out float t)) continue;
            if (list.Count > 0 && t <= list[list.Count - 1]) continue;
            list.Add(t);
        }
        return list.ToArray();
    }
}

/// <summary>
/// Ayni anda calan ses siniri (saf). Once olay basina sinir (doluysa ayni olayin en eskisi kesilir: hizli tekrarda en taze ses
/// kalir), sonra genel sinir (doluysa en dusuk oncelikli, esitse en eski ses kesilir; yeni sesten daha onemliyse yeni ses
/// calmaz).
/// </summary>
public sealed class AudioVoiceBudget
{
    public enum Verdict { Play = 0, Steal = 1, Drop = 2 }

    private struct Voice
    {
        public int handle;
        public AudioEventId id;
        public int priority;
        public float start;
    }

    private readonly List<Voice> voices = new List<Voice>();
    private readonly int maxTotal;

    public AudioVoiceBudget(int maxTotal = AudioRouting.MaxVoices)
    {
        this.maxTotal = Math.Max(1, maxTotal);
    }

    public int Count => voices.Count;

    public int CountOf(AudioEventId id)
    {
        int n = 0;
        for (int i = 0; i < voices.Count; i++) if (voices[i].id == id) n++;
        return n;
    }

    public Verdict Request(AudioEventId id, int priority, int maxPerEvent, out int steal)
    {
        steal = 0;
        int oldestSame = -1, same = 0;
        for (int i = 0; i < voices.Count; i++)
        {
            if (voices[i].id != id) continue;
            same++;
            if (oldestSame < 0 || voices[i].start < voices[oldestSame].start) oldestSame = i;
        }
        if (same >= Math.Max(1, maxPerEvent))
        {
            steal = voices[oldestSame].handle;
            return Verdict.Steal;
        }
        if (voices.Count < maxTotal) return Verdict.Play;

        int victim = -1;
        for (int i = 0; i < voices.Count; i++)
        {
            Voice v = voices[i];
            if (v.priority > priority) continue;
            if (victim < 0 || v.priority < voices[victim].priority
                || (v.priority == voices[victim].priority && v.start < voices[victim].start))
                victim = i;
        }
        if (victim < 0) return Verdict.Drop;
        steal = voices[victim].handle;
        return Verdict.Steal;
    }

    public void Started(int handle, AudioEventId id, int priority, float now)
    {
        Ended(handle);
        voices.Add(new Voice { handle = handle, id = id, priority = priority, start = now });
    }

    public bool Ended(int handle)
    {
        for (int i = voices.Count - 1; i >= 0; i--)
        {
            if (voices[i].handle != handle) continue;
            voices.RemoveAt(i);
            return true;
        }
        return false;
    }

    public void Clear() { voices.Clear(); }
}

/// <summary>Varyasyon: birden cok klipte ayni klip arka arkaya calmaz; pitch ve ses duzeyi taban degerin cevresinde oynar.</summary>
public static class AudioVariation
{
    /// <summary>count klipten birini secer; last (onceki secim) varsa ve count &gt; 1 ise onu atlar. r01: [0,1) rastgele.</summary>
    public static int PickIndex(int count, int last, double r01)
    {
        if (count <= 1) return 0;
        r01 = Math.Max(0.0, Math.Min(0.999999, r01));
        if (last < 0 || last >= count) return (int)(r01 * count);
        int pick = (int)(r01 * (count - 1));
        return pick >= last ? pick + 1 : pick;
    }

    /// <summary>Taban +- aralik; r11: [-1,1].</summary>
    public static float Spread(float baseValue, float range, double r11)
    {
        return baseValue + (float)(Math.Max(-1.0, Math.Min(1.0, r11)) * range);
    }
}
