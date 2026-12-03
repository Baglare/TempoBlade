using UnityEngine;

/// <summary>
/// "Gam": oyuncunun her isabetli vurusunda etki sesinin ustune kisa bir nota calar.
/// Ust uste vuruslar D minor pentatonik gamda yukselir; 1.2 sn vurus yoksa basa doner.
/// Tempo kademesi tinisini degistirir, oldurucu vurus notayi ve besli ustunu birlikte calar.
/// Notalar AudioManager.PlayNote ile ses siniri ve grup ayarindan gecer. (Hasar aninda muzigi bastirma artik
/// PlayerDamageTaken olayinin yonlendirmesindedir: AudioRouting.)
/// </summary>
public class HitMelody : MonoBehaviour
{
    /// <summary>Kapatilirsa nota calinmaz.</summary>
    public static bool Enabled = true;

    private const float ResetSeconds = 1.2f;
    private const float FindInterval = 0.5f;
    private const float NoteVolume = 0.35f;

    // D minor pentatonik: her oktavda 0,3,5,7,10 yariton
    private static readonly int[] Degrees = { 0, 3, 5, 7, 10 };
    private const int MaxStep = 10; // +24 yariton (iki oktav)

    private static HitMelody _instance;

    private PlayerCombat _player;
    private float _nextFindTime;
    private int _step;
    private float _lastHitTime = -100f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null)
            return;

        GameObject go = new GameObject("HitMelody");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<HitMelody>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
    }

    private void OnDestroy()
    {
        Unbind();
        if (_instance == this)
            _instance = null;
    }

    private void Update()
    {
        if (_player != null)
            return;

        // Oyuncu prefab'dan dogar ve sahne her odada yeniden yuklenir: referans kaybolunca yeniden bul.
        _player = null;
        if (Time.unscaledTime < _nextFindTime)
            return;

        _nextFindTime = Time.unscaledTime + FindInterval;
        PlayerCombat found = FindAnyObjectByType<PlayerCombat>();
        if (found != null)
            Bind(found);
    }

    private void Bind(PlayerCombat player)
    {
        _player = player;
        _step = 0;
        _lastHitTime = -100f;
        _player.OnAttackHit += HandleAttackHit;
    }

    private void Unbind()
    {
        if (_player == null)
            return;

        _player.OnAttackHit -= HandleAttackHit;
        _player = null;
    }

    private void HandleAttackHit(PlayerAttackHitFeedbackData data)
    {
        if (!Enabled)
            return;

        float now = Time.unscaledTime;
        if (now - _lastHitTime > ResetSeconds)
            _step = 0;
        _lastHitTime = now;

        int semitone = StepToSemitone(_step);
        if (_step < MaxStep)
            _step++;

        int tier = TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : 0;
        AudioManager.PlayNote(semitone, tier, NoteVolume);

        // Oldurucu vurus: ayni nota + besli ustu ("cozulme")
        if (data.killed)
            AudioManager.PlayNote(semitone + 7, tier, NoteVolume * 0.85f);
    }

    private static int StepToSemitone(int step)
    {
        return Degrees[step % Degrees.Length] + 12 * (step / Degrees.Length);
    }
}
