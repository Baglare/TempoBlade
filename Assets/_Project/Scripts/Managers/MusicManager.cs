using System;
using UnityEngine;

/// <summary>
/// Uyarlanabilir arka plan muzigi. Ayni temanin uc yogunlugu:
/// - Sakin (BGM_DormantHeart): ana menu, hub, dukkan, skill tree, odul secimi, savas disi her an.
/// - Savas (BGM_BladeInMotion): aktif oda (normal, elit, mini boss, boss) T0-T2.
/// - Kirilma (BGM_FracturedTempo): aktif savasta T3'e ulasildiginda ve T3'te kalindikca.
///
/// Oynanis koduna dokunmaz; durumu her karede okur (RoomManager.isRoomActive, TempoManager.CurrentTier,
/// GameManager.CurrentState). Gameplay sahnesi her oda icin yeniden yuklendigi icin DontDestroyOnLoad
/// ile yasar ve kendini ilk sahne yuklenince kurar. Klipler Resources/Audio/Music altindadir.
/// Ses seviyesi TempoSettings.MusicVolume'dur; "Arka planda sessiz" AudioListener.pause ile muzigi de durdurur.
/// </summary>
public class MusicManager : MonoBehaviour
{
    public enum MusicState { None, Calm, Combat, Fracture }

    public static MusicManager Instance { get; private set; }

    /// <summary>Muzik durumu degistiginde (eski, yeni). Gorsel vurgu icin baglanabilir.</summary>
    public static event Action<MusicState, MusicState> OnMusicStateChanged;

    private const string ResourceFolder = "Audio/Music/";

    [Header("Klipler (bos birakilirsa Resources/Audio/Music'ten yuklenir)")]
    public AudioClip calmClip;
    public AudioClip combatClip;
    public AudioClip fractureClip;

    [Header("Seviye")]
    [Range(0f, 1f)] public float baseVolume = 0.7f;
    [Tooltip("Duraklatma menusu (TempoPausePanel) acikken muzik carpani.")]
    [Range(0f, 1f)] public float pausedVolumeMultiplier = 0.55f;

    [Header("Dongu")]
    [Tooltip("Parcalarin sonundaki fade-out'a girmeden yeni turu bu kadar saniye once baslat.")]
    public float loopTailSeconds = 3.2f;
    [Tooltip("Dongu basa sararken iki tur arasindaki capraz gecis.")]
    public float loopCrossfadeSeconds = 2.6f;

    [Header("T3 kararliligi (anlik dalgalanmalar muzigi oynatmasin)")]
    [Tooltip("T3'un bu kadar surekli tutulmasi gerekir; tek karelik dokunuslari eler.")]
    public float t3EnterConfirmSeconds = 0.12f;
    [Tooltip("T3 kaybedildikten sonra Savas'a donmeden once beklenen sure; bu sure icinde T3'e donulurse muzik degismez.")]
    public float t3ExitGraceSeconds = 2.5f;
    [Tooltip("Kirilma bir kez basladiysa en az bu kadar calar.")]
    public float minFractureSeconds = 6f;
    [Tooltip("Oda temizlendikten sonra sakin muzige gecmeden once bekleme (son vurus yanki yapsin).")]
    public float calmAfterCombatDelay = 1.5f;

    [Header("Gecis sureleri (cikan / giren)")]
    public Vector2 calmToCombat = new Vector2(1.2f, 0.8f);
    public Vector2 combatToCalm = new Vector2(2.5f, 2.5f);
    [Tooltip("T3 girisi: kisa ve sert olmali.")]
    public Vector2 combatToFracture = new Vector2(0.25f, 0.12f);
    public Vector2 fractureToCombat = new Vector2(1.8f, 1.5f);
    public Vector2 fractureToCalm = new Vector2(2.5f, 2.5f);
    public Vector2 calmToFracture = new Vector2(0.6f, 0.2f);

    [Header("Ince katman (2C): savas muziginin ustune vurus haritali vurmalilar, T1-T2")]
    public bool layerEnabled = true;
    [Range(0f, 2f)] public float layerVolume = 1f;

    public MusicState CurrentState => _state;

    /// <summary>Test: bu oturumda zamanlanan katman vuruslari.</summary>
    public int LayerHitsScheduled { get; private set; }

    private sealed class Track
    {
        public AudioClip clip;
        public readonly AudioSource[] sources = new AudioSource[2];
        public readonly float[] subGain = new float[2];
        public int active;                 // su anki turu calan kaynak
        public bool looping;               // dongu capraz gecisi suruyor
        public float gain;                 // parcanin genel kazanci 0..1
        public float target;
        public float fadeSpeed = 1f;       // saniyedeki kazanc degisimi
        public float resumeTime;           // tekrar baslarken kaldigi yer
        public bool resumeOnStart = true;
        public bool Playing => sources[0].isPlaying || sources[1].isPlaying;
    }

    private Track _calm, _combat, _fracture;
    private MusicState _state = MusicState.None;
    private float _stateTime;
    private float _t3HeldTime;
    private float _t3LostTime;
    private float _outOfCombatTime;
    private float _volumePollTimer;
    private float _settingsVolume = 0.8f;
    private float _pauseMul = 1f;
    private float _duckMul = 1f;       // gecici kisma carpani (Duck)
    private float _duckTarget = 1f;
    private float _duckHold;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null)
            return;

        MusicManager existing = FindAnyObjectByType<MusicManager>();
        if (existing != null)
            return;

        GameObject go = new GameObject("MusicManager");
        go.AddComponent<MusicManager>();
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

        if (calmClip == null) calmClip = Resources.Load<AudioClip>(ResourceFolder + "BGM_DormantHeart");
        if (combatClip == null) combatClip = Resources.Load<AudioClip>(ResourceFolder + "BGM_BladeInMotion");
        if (fractureClip == null) fractureClip = Resources.Load<AudioClip>(ResourceFolder + "BGM_FracturedTempo");

        _calm = CreateTrack("Calm", calmClip);
        _combat = CreateTrack("Combat", combatClip);
        _fracture = CreateTrack("Fracture", fractureClip);
        // T3 girisi her seferinde temanin basindan, guclu baslasin.
        _fracture.resumeOnStart = false;

        _settingsVolume = TempoSettings.MusicVolume;
        SetupLayer();
    }

    // ───────────── Ince katman (2C) ─────────────
    // Vurus haritasi parcadan cikarilir (Tools/SesUretim/sentez.py oyun); harita yalniz BGM_BladeInMotion icindir.
    private const string LayerFolder = "Audio/Music/Katman/";
    private const int LayerVoiceCount = 8;
    private const float LayerLookahead = 0.12f;

    private float[] _combatBeats;
    private AudioClip[] _layerClips;
    private AudioSource[] _layerVoices;
    private readonly MusicLayerHit[] _hitBuffer = new MusicLayerHit[MusicLayerRules.MaxHitsPerBeat];
    private int _layerVoiceNext;
    private int _nextBeat = -1;
    private AudioSource _beatSource;
    private float _beatSourceLastTime;

    private void SetupLayer()
    {
        if (combatClip == null || combatClip.name != "BGM_BladeInMotion") return;
        TextAsset map = Resources.Load<TextAsset>(LayerFolder + "BGM_BladeInMotion_vurus");
        AudioClip tick = Resources.Load<AudioClip>(LayerFolder + "Perc_Tick");
        AudioClip pulse = Resources.Load<AudioClip>(LayerFolder + "Perc_Pulse");
        if (map == null || tick == null || pulse == null) return;
        _combatBeats = MusicLayerRules.ParseBeats(map.text);
        _layerClips = new[] { tick, pulse };
        _layerVoices = new AudioSource[LayerVoiceCount];
        for (int i = 0; i < LayerVoiceCount; i++)
        {
            GameObject child = new GameObject($"Music_Layer_{i}");
            child.transform.SetParent(transform, false);
            AudioSource src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.priority = 8;
            _layerVoices[i] = src;
        }
    }

    private void UpdateLayer()
    {
        if (_layerVoices == null || _combatBeats == null || _combatBeats.Length == 0) return;

        AudioSource src = _combat.sources[_combat.active];
        int tier = TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : 0;
        bool on = layerEnabled && _state == MusicState.Combat && _combat.target > 0f && src.isPlaying;
        if (!on)
        {
            if (_nextBeat >= 0) StopLayer();
            return;
        }

        float now = src.time;
        // Yeni kaynak (dongu basa sardi), geri sarma ya da ilk giris: zamanlamayi suanki konumdan yeniden kur.
        if (src != _beatSource || _nextBeat < 0 || now + 0.05f < _beatSourceLastTime)
        {
            _beatSource = src;
            _nextBeat = MusicLayerRules.FirstBeatAtOrAfter(_combatBeats, now + 0.02f);
        }
        _beatSourceLastTime = now;

        double dsp = AudioSettings.dspTime;
        float pitch = Mathf.Max(0.01f, src.pitch);
        float volume = baseVolume * _settingsVolume * _pauseMul * _duckMul * EqualPower(_combat.gain) * layerVolume;
        while (_nextBeat < _combatBeats.Length && _combatBeats[_nextBeat] < now + LayerLookahead)
        {
            float beat = _combatBeats[_nextBeat];
            float period = MusicLayerRules.Period(_combatBeats, _nextBeat);
            int count = MusicLayerRules.Hits(tier, _nextBeat, _hitBuffer);
            for (int h = 0; h < count; h++)
            {
                float at = beat + _hitBuffer[h].beatFraction * period - now;
                if (at < 0.005f || volume <= 0.0001f) continue;
                AudioSource v = _layerVoices[_layerVoiceNext];
                _layerVoiceNext = (_layerVoiceNext + 1) % _layerVoices.Length;
                v.Stop();
                v.clip = _layerClips[_hitBuffer[h].clip];
                v.volume = Mathf.Clamp01(volume * _hitBuffer[h].gain);
                v.PlayScheduled(dsp + at / pitch);
                LayerHitsScheduled++;
            }
            _nextBeat++;
        }
    }

    private void StopLayer()
    {
        _nextBeat = -1;
        _beatSource = null;
        for (int i = 0; i < _layerVoices.Length; i++)
            if (_layerVoices[i] != null) _layerVoices[i].Stop();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private Track CreateTrack(string label, AudioClip clip)
    {
        Track t = new Track { clip = clip };
        for (int i = 0; i < 2; i++)
        {
            GameObject child = new GameObject($"Music_{label}_{i}");
            child.transform.SetParent(transform, false);
            AudioSource src = child.AddComponent<AudioSource>();
            src.clip = clip;
            src.playOnAwake = false;
            src.loop = false; // dongu fade-out'lu kuyrugu atlamak icin elle yapilir
            src.spatialBlend = 0f;
            src.priority = 0;
            src.volume = 0f;
            t.sources[i] = src;
        }
        return t;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f)
            return;

        PollVolume(dt);
        UpdateState(dt);

        UpdateTrack(_calm, dt);
        UpdateTrack(_combat, dt);
        UpdateTrack(_fracture, dt);
        UpdateLayer();
    }

    private void PollVolume(float dt)
    {
        _volumePollTimer -= dt;
        if (_volumePollTimer <= 0f)
        {
            _volumePollTimer = 0.25f;
            _settingsVolume = TempoSettings.MusicVolume;
        }

        // Yalniz duraklatma menusu: odul/form secimi gibi modallar da GameState.Paused kullanir, onlarda muzik tam kalir.
        bool paused = TempoPausePanel.Instance != null && TempoPausePanel.Instance.IsOpen;
        _pauseMul = Mathf.MoveTowards(_pauseMul, paused ? pausedVolumeMultiplier : 1f, dt * 2f);

        // Gecici kisma: hizli iner, sure bitince yumusak toparlanir.
        if (_duckHold > 0f)
        {
            _duckHold -= dt;
            _duckMul = Mathf.MoveTowards(_duckMul, _duckTarget, dt * 12f);
        }
        else
        {
            _duckTarget = 1f;
            _duckMul = Mathf.MoveTowards(_duckMul, 1f, dt * 3f);
        }
    }

    /// <summary>Muzigi kisa sureli kisar (amount: 0..1 carpan, seconds: tutma suresi); sonra yumusakca toparlanir.</summary>
    public void Duck(float amount, float seconds)
    {
        _duckTarget = _duckHold > 0f ? Mathf.Min(_duckTarget, Mathf.Clamp01(amount)) : Mathf.Clamp01(amount);
        _duckHold = Mathf.Max(_duckHold, seconds);
    }

    // ───────────── Durum secimi ─────────────

    private void UpdateState(float dt)
    {
        _stateTime += dt;

        bool gameOver = GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.GameOver;
        bool inCombat = !gameOver && RoomManager.Instance != null && RoomManager.Instance.isRoomActive;
        bool t3 = TempoManager.Instance != null && TempoManager.Instance.CurrentTier == TempoManager.TempoTier.T3;

        if (t3) { _t3HeldTime += dt; _t3LostTime = 0f; }
        else { _t3LostTime += dt; _t3HeldTime = 0f; }

        _outOfCombatTime = inCombat ? 0f : _outOfCombatTime + dt;

        MusicState desired;
        if (!inCombat)
        {
            // Oda yeni temizlendiyse son vurus bir an yanki yapsin; oyun bitti ise hemen sakinles.
            bool wasFighting = _state == MusicState.Combat || _state == MusicState.Fracture;
            desired = wasFighting && !gameOver && _outOfCombatTime < calmAfterCombatDelay ? _state : MusicState.Calm;
        }
        else if (_state == MusicState.Fracture)
        {
            // T3'ten cikis: kisa dususler muzigi degistirmez; en az minFractureSeconds calar.
            bool leave = _t3LostTime >= t3ExitGraceSeconds && _stateTime >= minFractureSeconds;
            desired = leave ? MusicState.Combat : MusicState.Fracture;
        }
        else
        {
            desired = _t3HeldTime >= t3EnterConfirmSeconds ? MusicState.Fracture : MusicState.Combat;
        }

        if (desired != _state)
            SetState(desired);
    }

    private void SetState(MusicState next)
    {
        MusicState prev = _state;
        Vector2 fade = GetFade(prev, next);

        Track incoming = GetTrack(next);
        foreach (Track t in new[] { _calm, _combat, _fracture })
        {
            if (t == incoming)
                FadeTo(t, 1f, fade.y);
            else
                FadeTo(t, 0f, fade.x);
        }

        if (incoming != null && !incoming.Playing)
            StartTrack(incoming);

        _state = next;
        _stateTime = 0f;
        OnMusicStateChanged?.Invoke(prev, next);
    }

    private Vector2 GetFade(MusicState from, MusicState to)
    {
        switch (from)
        {
            case MusicState.None: return new Vector2(0.1f, 1.5f);
            case MusicState.Calm: return to == MusicState.Fracture ? calmToFracture : calmToCombat;
            case MusicState.Combat: return to == MusicState.Fracture ? combatToFracture : combatToCalm;
            case MusicState.Fracture: return to == MusicState.Combat ? fractureToCombat : fractureToCalm;
            default: return new Vector2(1f, 1f);
        }
    }

    private Track GetTrack(MusicState s)
    {
        switch (s)
        {
            case MusicState.Calm: return _calm;
            case MusicState.Combat: return _combat;
            case MusicState.Fracture: return _fracture;
            default: return null;
        }
    }

    // ───────────── Parca oynatma ─────────────

    private static void FadeTo(Track t, float target, float seconds)
    {
        t.target = target;
        t.fadeSpeed = seconds <= 0.001f ? 1000f : 1f / seconds;
    }

    private void StartTrack(Track t)
    {
        if (t.clip == null)
            return;

        float usable = Mathf.Max(0f, t.clip.length - loopTailSeconds);
        float start = t.resumeOnStart && t.resumeTime < usable - 1f ? t.resumeTime : 0f;

        AudioSource src = t.sources[0];
        t.sources[1].Stop();
        t.subGain[1] = 0f;
        t.active = 0;
        t.looping = false;
        t.subGain[0] = 1f;
        src.time = start;
        src.Play();
    }

    private void UpdateTrack(Track t, float dt)
    {
        if (t.clip == null)
            return;

        t.gain = Mathf.MoveTowards(t.gain, t.target, t.fadeSpeed * dt);

        // Tamamen sustuysa durdur ve kaldigi yeri hatirla.
        if (t.gain <= 0f && t.target <= 0f)
        {
            if (t.Playing)
            {
                AudioSource cur = t.sources[t.active];
                t.resumeTime = cur.isPlaying ? cur.time : 0f;
                t.sources[0].Stop();
                t.sources[1].Stop();
                t.looping = false;
            }
            return;
        }

        if (!t.Playing)
        {
            if (t.target <= 0f)
            {
                t.gain = 0f;
                return;
            }
            StartTrack(t);
        }

        // Dongu: fade-out kuyruguna girmeden yeni turu baslat, ikisini capraz gecir.
        AudioSource a = t.sources[t.active];
        if (!t.looping && a.isPlaying && a.time >= t.clip.length - loopTailSeconds)
        {
            int next = 1 - t.active;
            AudioSource b = t.sources[next];
            b.time = 0f;
            b.Play();
            t.subGain[next] = 0f;
            t.active = next;
            t.looping = true;
        }

        if (t.looping)
        {
            float step = dt / Mathf.Max(0.05f, loopCrossfadeSeconds);
            int old = 1 - t.active;
            t.subGain[t.active] = Mathf.Min(1f, t.subGain[t.active] + step);
            t.subGain[old] = Mathf.Max(0f, t.subGain[old] - step);
            if (t.subGain[old] <= 0f || !t.sources[old].isPlaying)
            {
                t.sources[old].Stop();
                t.subGain[old] = 0f;
                t.subGain[t.active] = 1f;
                t.looping = false;
            }
        }

        float master = baseVolume * _settingsVolume * _pauseMul * _duckMul * EqualPower(t.gain);
        for (int i = 0; i < 2; i++)
            t.sources[i].volume = master * EqualPower(t.subGain[i]);
    }

    // Esit guclu capraz gecis: ortada ses cukuru olusmasin.
    private static float EqualPower(float x) => Mathf.Sin(Mathf.Clamp01(x) * Mathf.PI * 0.5f);
}
