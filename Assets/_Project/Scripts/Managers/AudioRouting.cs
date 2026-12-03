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
        Set(AudioEventId.EnemyHurt, E, 45, 4);
        Set(AudioEventId.EnemyDeath, E, 55, 3);
        Set(AudioEventId.EnemyStun, E, 50, 2);
        Set(AudioEventId.EnemyAttack, E, 50, 3);
        Set(AudioEventId.EnemyBossPhaseTransition, E, 95, 1, 0.4f, 0.8f);
        Set(AudioEventId.EnemyBossBulletBurst, E, 60, 2);

        Set(AudioEventId.ProjectileLaunch, W, 30, 4);
        Set(AudioEventId.ProjectileHit, W, 35, 4);
        Set(AudioEventId.ProjectileDeflect, W, 50, 3);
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
