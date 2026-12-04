using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Efekt seslerinin tek yolu. Olay (AudioEventId) -> katalog (klip ve calma degerleri; klip yoksa ProceduralSfx yedegi) ->
/// AudioRouting (grup, oncelik, ses siniri, muzigi bastirma, katmanlar) -> havuzdaki ses kanali.
/// - Katmanli olaylar: Kusursuz Parry, Parry ve saptirma ayri katmanlarla calar (AudioRouting).
/// - Varyasyon: birden cok klipte ayni klip arka arkaya calmaz; pitch ve ses duzeyi her seferinde biraz oynar.
/// - Ses siniri: ayni anda en cok AudioRouting.MaxVoices efekt; olay basina da sinir. Dolunca dusuk oncelikli ses kesilir.
/// - Muzigi bastirma: yonlendirmesinde bastirma olan olay MusicManager.Duck cagirir.
/// - Gruplar: ses duzeyi = katalog x Efekt sesleri x grup ayari (TempoSettings.GroupVolume).
/// Muzikal notalar (vurus melodisi, kit ve perk ipuclari, Onsezi sesleri) PlayClip/PlayNote ile ayni sinir ve gruplardan gecer.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Catalog")]
    [Tooltip("Bos birakilirsa Resources/Audio/DefaultAudioCueCatalog yuklenir.")]
    public AudioCueCatalogSO catalog;

    private const string DefaultCatalogPath = "Audio/DefaultAudioCueCatalog";
    private const int NoteVoices = 6;

    private sealed class Voice
    {
        public AudioSource source;
        public int handle;
        public bool busy;
        public float freeAt;
    }

    private readonly Dictionary<AudioEventId, AudioCueDefinition> _cueMap = new Dictionary<AudioEventId, AudioCueDefinition>();
    private readonly Dictionary<AudioEventId, AudioCueDefinition> _fallbackCues = new Dictionary<AudioEventId, AudioCueDefinition>();
    private readonly Dictionary<long, float> _cooldownMap = new Dictionary<long, float>();
    private readonly List<Voice> _voices = new List<Voice>();
    private readonly AudioVoiceBudget _budget = new AudioVoiceBudget(AudioRouting.MaxVoices);
    private int _nextHandle = 1;
    private float _settingsPoll;
    private float _sfx = 1f;
    private readonly float[] _groupVolume = { 1f, 1f, 1f, 1f, 1f };

    /// <summary>Test ve tani: su an calan efekt sesi sayisi.</summary>
    public int ActiveVoices => _budget.Count;

    /// <summary>Test: bu oturumda calinan olaylar (katmanlar dahil).</summary>
    public static readonly Dictionary<AudioEventId, int> PlayCounts = new Dictionary<AudioEventId, int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        PlayCounts.Clear();
    }

    public static AudioManager EnsureInstance()
    {
        if (Instance != null)
            return Instance;

        AudioManager existing = FindAnyObjectByType<AudioManager>();
        if (existing != null)
        {
            Instance = existing;
            existing.InitializeCatalog();
            return existing;
        }

        GameObject go = new GameObject("AudioManager");
        Instance = go.AddComponent<AudioManager>();
        DontDestroyOnLoad(go);
        Instance.InitializeCatalog();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitializeCatalog();
        RefreshSettings();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // Tempo kademe sesi (2C): kademe olgusunu dinler (oynanis koduna ses satiri eklenmez). CombatCore dinleyicileri
    // SubsystemRegistration'da temizler; abonelik ondan sonra, ilk sahneden once kurulur.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void HookTempoFacts()
    {
        CombatCore.AddFactListener(OnCombatFact);
    }

    private static void OnCombatFact(CombatFact fact)
    {
        bool rising = fact.kind == CombatFactKind.TierUp;
        if (!rising && fact.kind != CombatFactKind.TierDown && fact.kind != CombatFactKind.TierCrash) return;
        AudioEventId id = AudioTempoCue.For(rising, Mathf.RoundToInt(fact.magnitude));
        if (id != AudioEventId.None) Play(id);
    }

    private void InitializeCatalog()
    {
        if (catalog == null)
            catalog = Resources.Load<AudioCueCatalogSO>(DefaultCatalogPath);

        _cueMap.Clear();
        if (catalog == null || catalog.cues == null)
            return;

        foreach (AudioCueDefinition cue in catalog.cues)
        {
            if (cue == null || cue.eventId == AudioEventId.None)
                continue;

            _cueMap[cue.eventId] = cue;
        }
    }

    // ---------------------------------------------------------------- genel API

    /// <summary>Olayi calar (katmanlari ve bastirmasiyla). source: konum ve bekleme anahtari; worldPosition: konum.</summary>
    public static bool Play(AudioEventId eventId, GameObject source = null, Vector3? worldPosition = null)
    {
        AudioManager mgr = EnsureInstance();
        return mgr.PlayInternal(eventId, source, worldPosition, 1f);
    }

    /// <summary>Olayi perde carpaniyla calar (katmanlar dahil; ornek: kristale her vurusta perde yukselir).</summary>
    public static bool Play(AudioEventId eventId, GameObject source, Vector3? worldPosition, float pitchScale)
    {
        AudioManager mgr = EnsureInstance();
        return mgr.PlayInternal(eventId, source, worldPosition, Mathf.Clamp(pitchScale, 0.25f, 3f));
    }

    /// <summary>Hazir klibi calar (2B; notalar, kodla uretilen ozel sesler). Ses siniri ve grup ayari uygulanir.</summary>
    public static bool PlayClip(AudioClip clip, AudioGroup group, float volume, float pitch = 1f, int priority = 40)
    {
        if (clip == null) return false;
        AudioManager mgr = EnsureInstance();
        return mgr.StartVoice(AudioEventId.None, priority, NoteVoices, group, clip, volume, pitch, 0f, 1f, 14f, null, 0f);
    }

    /// <summary>Vurus melodisiyle ayni nota kaynagi (ProceduralSfx.GetNote): D3 tabanindan yariton, Tempo tinisi.</summary>
    public static bool PlayNote(int semitone, int tier, float volume, int priority = 40)
    {
        return PlayClip(ProceduralSfx.GetNote(semitone, Mathf.Clamp(tier, 0, 3)), AudioGroup.Player, volume, 1f, priority);
    }

    // ---------------------------------------------------------------- ic

    private void Update()
    {
        float now = Time.unscaledTime;
        if (now >= _settingsPoll) RefreshSettings();

        // Biten sesler havuza doner (PlayDelayed ile bekleyen ses isPlaying=true sayilir).
        for (int i = 0; i < _voices.Count; i++)
        {
            Voice v = _voices[i];
            if (!v.busy || now < v.freeAt) continue;
            if (v.source != null && v.source.isPlaying) continue;
            Free(v);
        }
    }

    private void RefreshSettings()
    {
        _settingsPoll = Time.unscaledTime + 0.5f;
        _sfx = TempoSettings.SfxVolume;
        for (int g = 0; g < _groupVolume.Length; g++)
            _groupVolume[g] = TempoSettings.GroupVolume((AudioGroup)g);
    }

    private bool PlayInternal(AudioEventId eventId, GameObject source, Vector3? worldPosition, float pitchScale)
    {
        if (!Resolve(eventId, out AudioCueDefinition cue, out AudioClip clip))
            return false;

        long cooldownKey = ((long)eventId << 32) ^ (uint)(source != null ? source.GetEntityId().GetHashCode() : 0);
        float now = Time.unscaledTime;
        if (cue.cooldown > 0f && _cooldownMap.TryGetValue(cooldownKey, out float lastPlayTime) && now - lastPlayTime < cue.cooldown)
            return false;
        _cooldownMap[cooldownKey] = now;

        AudioRoute route = AudioRouting.For(eventId);
        Vector3 at = worldPosition ?? (source != null ? source.transform.position : Vector3.zero);
        bool played = StartCue(eventId, route.priority, route.maxVoices, route.group, cue, clip, at, 0f, 1f, pitchScale);

        for (int i = 0; i < route.layers.Length; i++)
        {
            AudioLayer layer = route.layers[i];
            if (!Resolve(layer.id, out AudioCueDefinition lc, out AudioClip lclip)) continue;
            played |= StartCue(layer.id, route.priority, route.maxVoices, route.group, lc, lclip, at, layer.delay, layer.volume,
                pitchScale);
        }

        if (played && route.Ducks && MusicManager.Instance != null)
            MusicManager.Instance.Duck(route.duck, route.duckSeconds);
        return played;
    }

    /// <summary>Katalogdaki gercek klip her zaman onceliklidir; klip yoksa prosedurel yedek.</summary>
    private bool Resolve(AudioEventId eventId, out AudioCueDefinition cue, out AudioClip clip)
    {
        _cueMap.TryGetValue(eventId, out cue);
        if (cue != null && cue.HasClip)
        {
            clip = cue.GetRandomClip();
            return clip != null;
        }
        cue = GetFallbackCue(eventId, cue, out clip);
        return cue != null && clip != null;
    }

    private bool StartCue(AudioEventId id, int priority, int maxVoices, AudioGroup group, AudioCueDefinition cue, AudioClip clip,
        Vector3 at, float delay, float volumeMul, float pitchScale)
    {
        float volume = AudioVariation.Spread(cue.volume, cue.volumeRandomRange, Random.Range(-1f, 1f)) * volumeMul;
        float pitch = AudioVariation.Spread(cue.pitch, cue.pitchRandomRange, Random.Range(-1f, 1f)) * pitchScale;
        return StartVoice(id, priority, maxVoices, group, clip, volume, pitch, cue.spatialBlend, cue.minDistance, cue.maxDistance,
            at, delay);
    }

    private bool StartVoice(AudioEventId id, int priority, int maxVoices, AudioGroup group, AudioClip clip, float volume, float pitch,
        float spatialBlend, float minDistance, float maxDistance, Vector3? at, float delay)
    {
        float gain = Mathf.Clamp01(volume) * _sfx * _groupVolume[Mathf.Clamp((int)group, 0, _groupVolume.Length - 1)];
        if (gain <= 0.0001f) return false;

        AudioVoiceBudget.Verdict verdict = _budget.Request(id, priority, maxVoices, out int steal);
        if (verdict == AudioVoiceBudget.Verdict.Drop) return false;
        if (verdict == AudioVoiceBudget.Verdict.Steal) Stop(steal);

        Voice v = Rent();
        v.handle = _nextHandle++;
        v.busy = true;
        AudioSource s = v.source;
        s.transform.position = at ?? transform.position;
        s.clip = clip;
        s.loop = false;
        s.spatialBlend = spatialBlend;
        s.minDistance = minDistance;
        s.maxDistance = maxDistance;
        s.volume = gain;
        s.pitch = Mathf.Clamp(pitch, -3f, 3f);
        // Unity onceligi (0 en onemli): bizim 0-100 olcegimizin tersi; ayni anda calan gercek ses siniri asilirsa da tutarli.
        s.priority = Mathf.Clamp(128 - priority, 0, 256);
        if (delay > 0f) s.PlayDelayed(delay); else s.Play();
        float length = clip.length / Mathf.Max(0.01f, Mathf.Abs(s.pitch));
        v.freeAt = Time.unscaledTime + delay + Mathf.Min(length, 0.05f); // isPlaying ilk karede guvenilmez
        _budget.Started(v.handle, id, priority, Time.unscaledTime);
        PlayCounts[id] = (PlayCounts.TryGetValue(id, out int n) ? n : 0) + 1;
        return true;
    }

    private Voice Rent()
    {
        for (int i = 0; i < _voices.Count; i++)
            if (!_voices[i].busy && _voices[i].source != null) return _voices[i];

        var go = new GameObject("Voice" + _voices.Count);
        go.transform.SetParent(transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        var v = new Voice { source = src };
        _voices.Add(v);
        return v;
    }

    private void Stop(int handle)
    {
        for (int i = 0; i < _voices.Count; i++)
        {
            if (!_voices[i].busy || _voices[i].handle != handle) continue;
            if (_voices[i].source != null) _voices[i].source.Stop();
            Free(_voices[i]);
            return;
        }
        _budget.Ended(handle);
    }

    private void Free(Voice v)
    {
        _budget.Ended(v.handle);
        v.busy = false;
        v.handle = 0;
        if (v.source != null) v.source.clip = null;
    }

    // Klipsiz olay icin ProceduralSfx'ten gecici cue kurar; katalogdaki cue varsa uzamsallik, bekleme ve ses duzeyi carpani oradan.
    private AudioCueDefinition GetFallbackCue(AudioEventId eventId, AudioCueDefinition catalogCue, out AudioClip clip)
    {
        if (!ProceduralSfx.TryGet(eventId, out clip, out float volume, out float pitchMin, out float pitchMax))
            return null;

        if (!_fallbackCues.TryGetValue(eventId, out AudioCueDefinition fb) || fb == null)
        {
            fb = new AudioCueDefinition { eventId = eventId };
            _fallbackCues[eventId] = fb;
        }

        fb.volume = Mathf.Clamp01(volume * (catalogCue != null ? catalogCue.volume : 1f));
        fb.pitch = (pitchMin + pitchMax) * 0.5f * (catalogCue != null ? catalogCue.pitch : 1f);
        fb.pitchRandomRange = (pitchMax - pitchMin) * 0.5f;
        fb.volumeRandomRange = 0.06f;
        if (catalogCue != null)
        {
            fb.spatialBlend = catalogCue.spatialBlend;
            fb.minDistance = catalogCue.minDistance;
            fb.maxDistance = catalogCue.maxDistance;
            fb.cooldown = catalogCue.cooldown;
        }
        return fb;
    }
}
