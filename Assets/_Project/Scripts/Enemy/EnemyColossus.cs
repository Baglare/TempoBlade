using UnityEngine;

/// <summary>
/// Dev (Colossus) - yeni arketip (F3, belge 10.2). Egitimli. Buyuk govde, yavas ve agir darbeler: yer vurusu (alan;
/// parry/carpisma yok, kacilir) ve genis supurme (agir, parry'lenmez, carpisilir - cok guclu). Super zirh: kisa
/// sendelemeler hic islemez; yalniz denge kirilmasi durdurur. Bolgesel zayif nokta: yandan ve ozellikle arkadan gelen
/// vuruslar cok daha fazla denge hasari verir (onden dusuk). Yavas doner: konumlanmak odullendirilir.
/// Model: GreatDemon (Enemy_Boss prefab varyanti, bosstan kucuk olcek; "Yeni Arketipleri Kur" menusu).
/// </summary>
public class EnemyColossus : EnemyBrain
{
    [Header("Dev")]
    [Tooltip("Bu sureden kisa sersemlemeler hic islemez (buyuk govde).")]
    public float staggerImmunityBelow = 0.5f;
    [Tooltip("Onden / yandan / arkadan denge hasari carpani (bolgesel zayif nokta).")]
    public float frontBalanceMultiplier = 0.6f;
    public float flankBalanceMultiplier = 1.5f;
    public float backBalanceMultiplier = 2.2f;
    [Tooltip("Hamle disinda donus hizi (derece/sn): yavas doner, arkasina gecmek mumkun.")]
    public float turnDegreesPerSecond = 110f;

    private float lastWeakPopup = -9f;

    protected override EnemyArchetype Archetype => EnemyArchetype.Colossus;
    protected override float IdleTurnDegreesPerSecond => turnDegreesPerSecond;
    protected override float BaseMoveSpeed => (enemyData != null ? enemyData.moveSpeed : 2.4f);

    protected override void Start()
    {
        base.Start();
        deathDelay = ResolveDeathAnimationDelay(1.2f);
    }

    protected override float MoveDamage(AttackDefinition move)
    {
        float baseDamage = enemyData != null ? enemyData.damage : 22f;
        return GetEffectiveDamage(baseDamage) * Mathf.Max(0f, move.damageMultiplier);
    }

    protected override bool AcceptStun(float duration)
    {
        if (!IsBreakStunPending && duration < staggerImmunityBelow)
            return false;
        return base.AcceptStun(duration);
    }

    public override float BalanceDamageMultiplierFor(Vector2 hitDirection)
    {
        Vector2 toAttacker = -hitDirection;
        if (toAttacker.sqrMagnitude < 0.0001f) return 1f;
        float angle = Vector2.Angle(GetDefenseForward(), toAttacker.normalized);
        if (angle <= 60f) return frontBalanceMultiplier;
        bool back = angle >= 120f;
        if (Time.time - lastWeakPopup > 0.6f && DamagePopupManager.Instance != null)
        {
            lastWeakPopup = Time.time;
            DamagePopupManager.Instance.CreateText(transform.position + Vector3.up * 2.2f, back ? "ZAYIF NOKTA!" : "YAN", new Color(1f, 0.7f, 0.2f), back ? 6f : 4.5f);
        }
        return back ? backBalanceMultiplier : flankBalanceMultiplier;
    }

    protected override void OnSwingResult(AttackDefinition move, EnemyPlayerHitResult result)
    {
        if (result.damaged && result.playerController != null && move.playerStagger > 0f)
        {
            result.playerController.ApplyExternalStagger(move.playerStagger, Aim * 6f);
            if (CameraShakeManager.Instance != null) CameraShakeManager.Instance.ShakeCamera(3.5f, 0.2f);
            return;
        }
        base.OnSwingResult(move, result);
    }

    protected override void ExecuteCommit(AttackDefinition move)
    {
        base.ExecuteCommit(move);
        if (move.weight == ThreatWeight.Area && CameraShakeManager.Instance != null)
            CameraShakeManager.Instance.ShakeCamera(2.5f, 0.18f);
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }
}
