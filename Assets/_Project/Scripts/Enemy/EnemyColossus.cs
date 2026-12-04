using UnityEngine;

/// <summary>
/// Dev (Colossus) - yeni arketip (F3, belge 10.2). Egitimli. Buyuk govde, yavas ve agir darbeler: yer vurusu (alan;
/// parry/carpisma yok, kacilir) ve genis supurme (agir, parry'lenmez, carpisilir - cok guclu). Super zirh: kisa
/// sendelemeler hic islemez; yalniz denge kirilmasi durdurur. Bolgesel zayif nokta: yandan ve ozellikle arkadan gelen
/// vuruslar cok daha fazla denge hasari verir (onden dusuk). Yavas doner: konumlanmak odullendirilir.
/// Gorunus (Hat 3D, Docs/design/vahsi-dev.md): "Kiyici" -- onu tek parca tas gogus (zirhli on), sirti oyuk ve
/// yarik isigi sizan catlaklarla acik (zayif arka), elinde kisa sapli tas kurek (enemy_shoveler). Prefab hala GreatDemon varyantidir; yeni
/// gorunumde govde CharacterVisualCatalog'dan gelir.
/// Hat 3D yarik zekasi: buyuk govde yariga elit gibi tutunarak duser (IRiftTeeter); oyuncuyu kenara sikistirir (ortak).
/// </summary>
public class EnemyColossus : EnemyBrain, IRiftTeeter
{
    /// <summary>Hat 3D: Dev yariga tutunarak duser (ilk agir darbe kenarda tutunur, ikinci vurus dusurur).</summary>
    public bool RiftTeeters => true;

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
        if (!IsBreakStunPending && !InParryReaction && duration < staggerImmunityBelow)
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
        if (Time.time - lastWeakPopup > 0.6f)
        {
            lastWeakPopup = Time.time;
            CombatCallout.Show(back ? CalloutCatalog.ColossusWeak : CalloutCatalog.ColossusSide, transform.position + Vector3.up * 2.2f);
        }
        return back ? backBalanceMultiplier : flankBalanceMultiplier;
    }

    protected override void OnSwingResult(AttackDefinition move, EnemyPlayerHitResult result)
    {
        if (result.damaged && result.playerController != null && move.playerStagger > 0f)
        {
            result.playerController.ApplyExternalStagger(move.playerStagger, Aim * 6f);
            ImpactDirector.Jolt(3.5f, 0.2f, Aim);
            return;
        }
        base.OnSwingResult(move, result);
    }

    protected override void ExecuteCommit(AttackDefinition move)
    {
        base.ExecuteCommit(move);
        if (move.weight == ThreatWeight.Area)
            ImpactDirector.Jolt(2.5f, 0.18f, Aim);
    }

    protected override void OnDeathAnimationStart()
    {
        base.OnDeathAnimationStart();
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;
    }
}
