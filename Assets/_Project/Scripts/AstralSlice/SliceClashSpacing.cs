using UnityEngine;

/// <summary>
/// Esli Clash klipleri iki karakter 1,90 m aradayken cozuldu. Oyun bu mesafeyi garanti etmez; bu bilesen yalniz GORSEL
/// kokleri (Iso3DVisual) kisa sure 1,90 m'ye kaydirir. Oynanis konumu, sonuc ve sure degismez. Iso3DVisual konumunu her
/// kare yeniden yazdigi icin kayma birikmez ve bilesen kapaninca iz birakmaz.
/// </summary>
[DefaultExecutionOrder(450)] // Iso3DVisual'dan sonra, kumas ve dusman iskeletinden once
[DisallowMultipleComponent]
public class SliceClashSpacing : MonoBehaviour
{
    private const float PairDistance = 1.9f;
    private const float MaxShiftEach = 0.7f; // bundan uzaktaki carpismada bicaklar bulusmaz (olculur, gizlenmez)
    private const float In = 0.07f, Hold = 0.5f, Out = 0.16f;

    private Iso3DVisual hero, rival;
    private float elapsed = -1f;
    // Menzil disi: suruculerin ayni olayda baslattigi esli klip, olay bittikten sonra (LateUpdate) siradan tepkiyle degisir.
    private CombatAnimationPlayer ordinaryHero, ordinaryRival;
    private ClashOutcome ordinary;

    /// <summary>Iki kok en cok 2 x 0,7 m kayabilir: bunun disinda bicaklar bulusamaz, esli klip oynatilmaz.</summary>
    public static bool OutOfReach(float distance) => Mathf.Abs(distance - PairDistance) > 2f * MaxShiftEach;

    /// <summary>Olcum: menzil disi siradan tepkiye donus sayisi.</summary>
    public int OrdinaryCount { get; private set; }

    private void OnEnable() => BladeClash.OnClashResolved += HandleClash;

    private void OnDisable()
    {
        BladeClash.OnClashResolved -= HandleClash;
        elapsed = -1f;
    }

    public void HandleClash(GameObject player, EnemyBase enemy, Vector2 point, ClashBand band)
    {
        if (!isActiveAndEnabled || !AstralSlice.Active || player == null || enemy == null) return;
        PlayerCombat combat = player.GetComponent<PlayerCombat>();
        if (combat == null || combat.currentWeapon == null || combat.currentWeapon.weaponType != WeaponType.Sword) return;
        if (!ClashChoreography.EnemyKey(enemy).StartsWith("Enemy_Duelist", System.StringComparison.OrdinalIgnoreCase)) return;
        ClashOutcome o = ClashChoreography.Resolve(player, enemy, band);
        bool paired = (o.playerReaction == ClashReaction.Bind && o.enemyReaction == ClashReaction.Bind)
                      || (o.playerReaction == ClashReaction.FollowThrough && o.enemyReaction == ClashReaction.Stagger)
                      || (o.playerReaction == ClashReaction.Stagger && o.enemyReaction == ClashReaction.FollowThrough);
        if (!paired) return;
        hero = player.GetComponentInChildren<Iso3DVisual>();
        rival = enemy.GetComponentInChildren<Iso3DVisual>();
        if (hero != null && rival != null && OutOfReach(Vector3.Distance(hero.transform.position, rival.transform.position)))
        {
            ordinaryHero = player.GetComponentInChildren<CombatAnimationPlayer>(true);
            ordinaryRival = enemy.GetComponentInChildren<CombatAnimationPlayer>(true);
            ordinary = o;
            elapsed = -1f;
            return;
        }
        elapsed = hero != null && rival != null ? 0f : -1f;
    }

    // Iso3DVisual donusu her kare yeniden yazar; kilit yalniz bu bilesen calisirken ve yalniz gorselde vardir.
    private static void Turn(Transform visual, Vector3 worldLine, float weight)
    {
        Vector3 flat = Quaternion.Inverse(Iso3DSettings.Tilt) * worldLine;
        flat.y = 0f;
        if (flat.sqrMagnitude < 1e-6f) return;
        visual.rotation = Quaternion.Slerp(visual.rotation, Iso3DSettings.Tilt * Quaternion.LookRotation(flat), weight);
    }

    private void PlayOrdinary()
    {
        CombatAnimationPlayer a = ordinaryHero, b = ordinaryRival;
        ordinaryHero = ordinaryRival = null;
        if (a == null || b == null || !AstralSlice.Active) return;
        // Bind yalniz esli anlamlidir: iki taraf geri seker. Diger bantlarda tepki ayni, klipsiz (prosedurel) oynar.
        a.StopClip();
        b.StopClip();
        a.PlayReaction(ordinary.playerReaction == ClashReaction.Bind ? ClashReaction.RecoilBack : ordinary.playerReaction, ordinary.intensity);
        b.PlayReaction(ordinary.enemyReaction == ClashReaction.Bind ? ClashReaction.RecoilBack : ordinary.enemyReaction, ordinary.intensity);
        OrdinaryCount++;
    }

    private void LateUpdate()
    {
        if (ordinaryHero != null || ordinaryRival != null) PlayOrdinary();
        if (elapsed < 0f) return;
        elapsed += Time.deltaTime; // klipler gibi oyun zamani (vurus duraklamasinda bekler)
        if (elapsed > In + Hold + Out || hero == null || rival == null || !AstralSlice.Active)
        {
            elapsed = -1f;
            return;
        }
        float weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(elapsed / In, (In + Hold + Out - elapsed) / Out));
        Vector3 line = rival.transform.position - hero.transform.position;
        float distance = line.magnitude;
        if (distance < 0.2f) return;
        Vector3 shift = line / distance * (Mathf.Clamp((distance - PairDistance) * 0.5f, -MaxShiftEach, MaxShiftEach) * weight);
        hero.transform.position += shift;
        rival.transform.position -= shift;
        Turn(hero.transform, line, weight);
        Turn(rival.transform, -line, weight);
    }
}
