using UnityEngine;

/// <summary>
/// Takili Asset Studio silahinin "Kabuk ve Oz" ayrilmasini (_Fracture) ve glitch'ini (_GlitchAmount) surer
/// (SOZLESMELER.md bolum 2 ve 5). Yalniz gorunum: mevcut olaylara abone olur, oynanisa hicbir sey yazmaz.
///
/// - Taban: Tempo kademesi (TempoManager.OnTierChanged). T0 0.00, T1 0.10, T2 0.28, T3 0.55 (Inspector'dan ayarlanir).
/// - Darbeler: saldiri vurusu (PlayerCombat.OnAttackHit), parry basarisi (ParrySystem.OnParrySuccess),
///   kilic carpismasi (BladeClash.OnClashResolved). Hizli yukselme, yavas sonme; darbeler ust uste binmez, en buyugu kalir.
/// - _GlitchAmount yalniz olay aninda sifirdan buyuktur (kisa, ayri sonum).
/// HeroWeaponSocket.EnsureFor ayni nesneye ekler. Soket yoksa ya da eski kilic gorunuyorsa sessizce bekler.
/// </summary>
[DisallowMultipleComponent]
public class WeaponFractureDriver : MonoBehaviour
{
    [Header("Kademe tabani")]
    [Range(0f, 1f)] public float tier0 = 0.00f;
    [Range(0f, 1f)] public float tier1 = 0.10f;
    [Range(0f, 1f)] public float tier2 = 0.28f;
    [Range(0f, 1f)] public float tier3 = 0.55f;
    [Tooltip("Taban degisiminin yumusama suresi (sn, olceksiz).")]
    public float baseBlendTime = 0.35f;

    [Header("Olay darbeleri (tabana eklenir)")]
    [Range(0f, 1f)] public float hitPulse = 0.18f;
    [Range(0f, 1f)] public float heavyHitPulse = 0.30f;
    [Range(0f, 1f)] public float parryPulse = 0.45f;
    [Range(0f, 1f)] public float clashPulse = 0.40f;
    [Tooltip("Darbenin tepeye cikis suresi (sn, olceksiz).")]
    public float pulseRise = 0.035f;
    [Tooltip("Darbenin sonme suresi (sn, olceksiz).")]
    public float pulseFall = 0.45f;

    [Header("Glitch (yalniz olay aninda)")]
    [Range(0f, 1f)] public float hitGlitch = 0.25f;
    [Range(0f, 1f)] public float parryGlitch = 0.8f;
    [Range(0f, 1f)] public float clashGlitch = 0.7f;
    [Tooltip("Glitch suresi (sn, olceksiz).")]
    public float glitchDuration = 0.16f;

    private HeroWeaponSocket socket;
    private PlayerCombat combat;
    private ParrySystem parry;
    private TempoManager tempo;
    private bool parrySearched;

    private float baseTarget;
    private float baseCurrent;
    private float pulsePeak;
    private float pulseStart = -10f;
    private float glitchPeak;
    private float glitchStart = -10f;

    private void Awake()
    {
        socket = GetComponent<HeroWeaponSocket>();
    }

    private void OnEnable()
    {
        BladeClash.OnClashResolved += HandleClash;
        Bind();
    }

    private void OnDisable()
    {
        BladeClash.OnClashResolved -= HandleClash;
        Unbind();
    }

    /// <summary>Kaynaklara (socket.combat, ParrySystem, TempoManager) bir kez abone olur; hazir degillerse Update yeniden dener.</summary>
    private void Bind()
    {
        if (socket == null) socket = GetComponent<HeroWeaponSocket>();
        if (combat == null && socket != null && socket.combat != null)
        {
            combat = socket.combat;
            combat.OnAttackHit += HandleHit;
        }
        if (parry == null && combat != null && !parrySearched)
        {
            parrySearched = true;
            parry = combat.transform.root.GetComponentInChildren<ParrySystem>(true);
            if (parry != null) parry.OnParrySuccess += HandleParry;
        }
        if (tempo == null && TempoManager.Instance != null)
        {
            tempo = TempoManager.Instance;
            tempo.OnTierChanged += HandleTier;
            HandleTier(tempo.CurrentTier);
            baseCurrent = baseTarget;
        }
    }

    private void Unbind()
    {
        if (combat != null) combat.OnAttackHit -= HandleHit;
        if (parry != null) parry.OnParrySuccess -= HandleParry;
        if (tempo != null) tempo.OnTierChanged -= HandleTier;
        combat = null;
        parry = null;
        tempo = null;
        parrySearched = false;
    }

    private void HandleTier(TempoManager.TempoTier t)
    {
        baseTarget = t switch
        {
            TempoManager.TempoTier.T1 => tier1,
            TempoManager.TempoTier.T2 => tier2,
            TempoManager.TempoTier.T3 => tier3,
            _ => tier0
        };
    }

    private void HandleHit(PlayerAttackHitFeedbackData data)
    {
        Pulse(data.isHeavyHit || data.killed ? heavyHitPulse : hitPulse, hitGlitch);
    }

    private void HandleParry(bool isRanged) => Pulse(parryPulse, parryGlitch);

    private void HandleClash(GameObject player, EnemyBase enemy, Vector2 point, ClashBand band)
    {
        if (combat == null || player == null || player != combat.gameObject) return;
        Pulse(clashPulse, clashGlitch);
    }

    /// <summary>Kisa darbe: o anki darbeden buyukse yerine gecer (ust uste binme yok).</summary>
    public void Pulse(float amount, float glitch)
    {
        float now = Time.unscaledTime;
        if (amount >= CurrentPulse(now))
        {
            pulsePeak = amount;
            pulseStart = now;
        }
        if (glitch > 0f && glitch >= CurrentGlitch(now))
        {
            glitchPeak = glitch;
            glitchStart = now;
        }
    }

    private float CurrentPulse(float now)
    {
        float t = now - pulseStart;
        if (t < 0f) return 0f;
        float rise = Mathf.Max(0.001f, pulseRise);
        if (t < rise) return pulsePeak * (t / rise);
        float k = (t - rise) / Mathf.Max(0.001f, pulseFall);
        if (k >= 1f) return 0f;
        float inv = 1f - k;
        return pulsePeak * inv * inv; // yavas son: karesel kuyruk
    }

    private float CurrentGlitch(float now)
    {
        float t = now - glitchStart;
        float d = Mathf.Max(0.01f, glitchDuration);
        if (t < 0f || t >= d) return 0f;
        return glitchPeak * (1f - t / d);
    }

    private void LateUpdate()
    {
        if (combat == null || (parry == null && !parrySearched) || tempo == null) Bind();
        if (socket == null) return;

        float now = Time.unscaledTime;
        float k = baseBlendTime <= 0f ? 1f : Mathf.Clamp01(Time.unscaledDeltaTime / baseBlendTime * 3f);
        baseCurrent = Mathf.Lerp(baseCurrent, baseTarget, k);

        var visuals = socket.ActiveVisuals;
        if (visuals == null || visuals.Count == 0) return;

        float fracture = Mathf.Clamp01(baseCurrent + CurrentPulse(now));
        float glitch = CurrentGlitch(now);
        for (int i = 0; i < visuals.Count; i++)
            if (visuals[i] != null) visuals[i].SetParams(fracture, glitch);
    }
}
