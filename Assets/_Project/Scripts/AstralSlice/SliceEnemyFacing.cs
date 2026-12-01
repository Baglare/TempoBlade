using UnityEngine;

/// <summary>
/// Yalniz GORSEL (dilim): dusman uyari yayini gosterirken ve o yayin vurusu surerken model yayin yonune bakar. Yon, cizilen
/// yaydan (oyun duzlemi) her kare okunur; nisan, isabet, menzil, zamanlama ve hareket okunmaz/yazilmaz. Donusu yine
/// Iso3DVisual kendi turnSpeed'iyle yapar. Esli Clash'te SliceClashSpacing donusu daha sonra (450) yazar ve korunur.
/// </summary>
[DefaultExecutionOrder(20)] // EnemyAttackTelegraph.LateUpdate'ten sonra: yay yalniz kendi karesinde okunabilir (bakis en cok 1 kare geride)
[DisallowMultipleComponent]
public class SliceEnemyFacing : MonoBehaviour
{
    /// <summary>Yenilenen kisa sure: bilesen durursa bakis kendiliginden serbest kalir.</summary>
    private const float Renew = 0.1f;

    private EnemyBase enemy;
    private EnemyBrain brain;
    private EnemyAttackTelegraph telegraph;
    private IsoFacingController facing;
    private Vector2 direction; // bizim yazdigimiz son yon (normalize)
    private bool holding, struck;

    public static void Attach(EnemyBase e)
    {
        if (e != null && e.GetComponent<SliceEnemyFacing>() == null) e.gameObject.AddComponent<SliceEnemyFacing>();
    }

    private void Awake()
    {
        enemy = GetComponent<EnemyBase>();
        brain = enemy as EnemyBrain;
        facing = GetComponentInChildren<IsoFacingController>(true);
    }

    private void OnDisable() => Release();

    private void LateUpdate()
    {
        if (enemy == null || facing == null || !AstralSlice.Active || enemy.IsDying || Interrupted())
        {
            Release();
            return;
        }
        if (telegraph == null) telegraph = GetComponent<EnemyAttackTelegraph>(); // ilk uyarida eklenir
        if (telegraph != null && telegraph.TryGetWedge(out EnemyAttackTelegraph.WedgeState w) && w.direction.sqrMagnitude > 0.001f)
        {
            struck = w.striking;
            Hold(w.direction.normalized);
            return;
        }
        // Yay kapandi: yalniz vurus ani gercekten geldiyse ve bicak hala savruluyorsa yon korunur.
        if (holding && struck && Swinging()) Hold(direction);
        else Release();
    }

    // Parry, sersemleme, gard kirilmasi: hazirlik/taahhut/toparlanma disindaki kesinti durumlari.
    private bool Interrupted() => brain != null && brain.BrainState >= EnemyBrainState.Staggered;

    private bool Swinging()
    {
        System.Collections.Generic.IReadOnlyList<BladeSweep> sweeps = BladeSweep.ActiveSweeps;
        for (int i = 0; i < sweeps.Count; i++)
            if (sweeps[i] != null && sweeps[i].IsActive && sweeps[i].Owner == gameObject) return true;
        return false;
    }

    private bool Ours => facing != null && facing.ActionFacingOverrideActive && (facing.ActionFacingDirection - direction).sqrMagnitude < 1e-6f;

    private void Hold(Vector2 wanted)
    {
        if (facing.ActionFacingOverrideActive && !(holding && Ours)) // baskasinin override'i surerken karisma
        {
            holding = false;
            return;
        }
        direction = wanted;
        holding = true;
        facing.SetActionFacingOverride(wanted, Renew);
    }

    private void Release()
    {
        if (holding && Ours) facing.ClearActionFacingOverride();
        holding = struck = false;
    }
}
