using UnityEngine;

/// <summary>
/// Yerel donma: dunya akmaya devam ederken tek bir karakterin animasyonunu cok kisa sure dondurur.
/// Hafif vuruslarda genel vurus duraklamasinin (Time.timeScale) yerine kullanilir; darbe hissi kalir,
/// oyun yapismaz. Olceksiz zamanla sayar. Bilesen ilk kullanimda hedefin Animator'unun oldugu nesneye eklenir.
/// </summary>
[DisallowMultipleComponent]
public class LocalFreeze : MonoBehaviour
{
    private Animator animator;
    private float resumeSpeed = 1f;
    private float until;
    private bool frozen;

    public static void Apply(GameObject target, float seconds)
    {
        if (target == null || seconds <= 0f) return;
        Animator anim = target.GetComponentInChildren<Animator>();
        if (anim == null) return;
        var freeze = anim.GetComponent<LocalFreeze>();
        if (freeze == null)
        {
            freeze = anim.gameObject.AddComponent<LocalFreeze>();
            freeze.animator = anim;
        }

        freeze.Begin(seconds);
    }

    private void Begin(float seconds)
    {
        if (animator == null) return;
        if (!frozen)
        {
            resumeSpeed = animator.speed;
            animator.speed = 0f;
            frozen = true;
        }

        until = Mathf.Max(until, Time.unscaledTime + seconds);
    }

    private void Update()
    {
        if (!frozen || Time.unscaledTime < until) return;
        Release();
    }

    private void OnDisable()
    {
        if (frozen) Release();
    }

    private void Release()
    {
        frozen = false;
        if (animator != null) animator.speed = resumeSpeed <= 0f ? 1f : resumeSpeed;
    }
}
