using UnityEngine;

/// <summary>
/// Odaklanmis Parry ipucu (1C). Son 0,45 sn'de saldiri, Dash ya da sendeleme yoksa Parry daha hizli baslar
/// (ActionResolver: ActionContext.Focused). Oyuncu bunu yazidan degil kulaktan ogrenir:
/// - Odak geri geldiginde (yakinda dusman varken, en sik 1,2 sn'de bir) kisa, yuksek bir "tin" (PlayerParryFocused) ve
///   bicak ucunda bir anlik isilti.
/// - Odakliyken baslayan Parry'ye hava kesen ince bir katman eklenir (LayerParryFocusedStart).
/// Karar yan etkisiz ActionResolver.Evaluate'ten okunur; oynanisi degistirmez.
/// </summary>
[DisallowMultipleComponent]
public class ParryFocusCue : MonoBehaviour
{
    private const float MinInterval = 1.2f;
    private const float EnemyRange = 8f;

    private ParrySystem parry;
    private ParrySignature signature;
    private bool focused;
    private bool focusedLastFrame;
    private float nextCueTime;

    /// <summary>Son karede Parry odakli baslardi (test ve gorsel abone icin).</summary>
    public bool Focused => focused;

    public static ParryFocusCue EnsureFor(GameObject player)
    {
        if (player == null) return null;
        ParryFocusCue c = player.GetComponent<ParryFocusCue>();
        return c != null ? c : player.AddComponent<ParryFocusCue>();
    }

    private void Awake()
    {
        parry = GetComponent<ParrySystem>();
        signature = GetComponent<ParrySignature>();
    }

    private void OnEnable()
    {
        if (parry == null) parry = GetComponent<ParrySystem>();
        if (parry != null)
        {
            parry.OnParryStarted -= HandleParryStarted;
            parry.OnParryStarted += HandleParryStarted;
        }
    }

    private void OnDisable()
    {
        if (parry != null) parry.OnParryStarted -= HandleParryStarted;
        focused = focusedLastFrame = false;
    }

    private void Update()
    {
        focusedLastFrame = focused;
        ActionResolver actions = CombatCore.Actions;
        if (actions == null || Time.timeScale <= 0f)
        {
            focused = false;
            return;
        }

        ActionDecision d = actions.Evaluate(ActionKind.Parry, CombatCore.Now);
        focused = d.Accepted && d.context == ActionContext.Focused;
        if (!focused || focusedLastFrame) return;

        float now = Time.unscaledTime;
        if (now < nextCueTime || !EnemyNearby()) return;
        nextCueTime = now + MinInterval;
        AudioManager.Play(AudioEventId.PlayerParryFocused, gameObject);
        if (signature == null) signature = GetComponent<ParrySignature>();
        if (signature != null) signature.Glint();
    }

    private void HandleParryStarted(Vector2 direction)
    {
        // OnParryStarted Parry basladiktan sonra gelir; odak bir onceki kareden okunur.
        if (focusedLastFrame || focused)
            AudioManager.Play(AudioEventId.LayerParryFocusedStart, gameObject);
    }

    private bool EnemyNearby()
    {
        Vector2 p = transform.position;
        float r2 = EnemyRange * EnemyRange;
        var enemies = EnemyBase.ActiveEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyBase e = enemies[i];
            if (e == null || !e.IsAlive) continue;
            if (((Vector2)e.transform.position - p).sqrMagnitude <= r2) return true;
        }
        return false;
    }
}
