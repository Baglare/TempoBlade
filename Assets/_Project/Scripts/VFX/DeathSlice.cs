using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kesik olumu: oldurme vurusunun acisi cesedin kesik cizgisi olur.
///
/// Dusman oldugu anda 3D modeli o pozda dondurulur (BakeMesh), iki kopyaya ayrilir ve her kopya kesme duzleminin
/// bir yanini cizer (TempoBlade/BodyFX). Akis: kisa beyaz siluet donmasi -> ust yari kesik boyunca kayip duser,
/// alt yari yerinde kalir -> ikisi de veri kiymiklarina cozulur. Dusmanin kendi modeli gizlenir; dusman nesnesi
/// yok edilse de efekt kendi basina tamamlanir.
///
/// Kesik acisi oyuncunun son saldirisinin hareket seklinden gelir (yatay savurus yatik, yukaridan vurus dik,
/// saplama vurus yonunde). Bosslarda calismaz (onlarin kendi olum ani var). Shader yoksa hicbir sey yapmaz
/// ve dusmanin olum animasyonu oldugu gibi oynar.
/// </summary>
public class DeathSlice : MonoBehaviour
{
    public static bool Enabled = true;

    // Zamanlama (sn, olceksiz): duraklama ve yavas cekimden bagimsiz okunur.
    private const float FreezeSeconds = 0.09f;
    private const float TotalSeconds = 0.78f;
    private const float UpperSlide = 0.42f;
    private const float UpperLift = 0.10f;
    private const float UpperDrop = 1.1f;
    private const float LowerPush = 0.05f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
    private static readonly int FlatId = Shader.PropertyToID("_Flat");
    private static readonly int SliceId = Shader.PropertyToID("_Slice");
    private static readonly int SideId = Shader.PropertyToID("_Side");
    private static readonly int PlanePointId = Shader.PropertyToID("_PlanePoint");
    private static readonly int PlaneNormalId = Shader.PropertyToID("_PlaneNormal");
    private static readonly int OffsetId = Shader.PropertyToID("_Offset");
    private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

    private static readonly Color BodyColor = new Color(0.16f, 0.16f, 0.17f, 1f);
    private static readonly Color DemonEdge = new Color(0.94f, 0.27f, 0.42f, 1f);
    private static readonly Color HumanEdge = new Color(0.62f, 0.93f, 1f, 1f);
    private static readonly Color NeutralEdge = new Color(0.55f, 0.36f, 0.96f, 1f);

    private readonly List<Renderer> upper = new List<Renderer>();
    private readonly List<Renderer> lower = new List<Renderer>();
    private readonly List<Mesh> ownedMeshes = new List<Mesh>();
    private MaterialPropertyBlock block;
    private Vector3 planePoint;
    private Vector3 planeNormal;
    private Vector3 cutDirection;
    private Color edgeColor;
    private float startTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register()
    {
        EnemyBase.OnAnyEnemyKilled -= HandleKilled;
        EnemyBase.OnAnyEnemyKilled += HandleKilled;
    }

    private static void HandleKilled(EnemyBase enemy)
    {
        if (!Enabled || enemy == null) return;
        if (enemy.CombatClass == EnemyCombatClass.Boss) return;
        // Dilim: muhur kirilmasi govdesi (BodyFX ile ayni MPB adlari). Kapi BURADA da acikca denetlenir; malzeme kurulamazsa
        // eski malzeme kullanilir. Ortak malzeme yalniz atanir (kopyalanmaz, degistirilmez, yok edilmez).
        Material fx = AstralSlice.Active ? AstralSealBreak.Material : null;
        if (fx == null) fx = ModelHitFlash.SharedBodyFxMaterial;
        if (fx == null) return;

        var visual = enemy.GetComponentInChildren<Iso3DVisual>();
        if (visual == null) return;

        // Vurus parlamasi malzemeleri degistirmis olabilir; once eski haline dondur ki kaynak dogru okunsun.
        var flash = visual.GetComponent<ModelHitFlash>();
        if (flash != null) flash.enabled = false;

        var sources = new List<Renderer>();
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(false))
        {
            if (!r.enabled) continue;
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
            Material m = r.sharedMaterial;
            bool overlay = m != null && m.shader != null && m.shader.name.StartsWith("TempoBlade/");
            if (overlay && !(AstralSlice.Active && IsSliceBody(r))) continue; // neon kabuk vb.
            sources.Add(r);
        }

        if (sources.Count == 0) return;

        var go = new GameObject("DeathSlice (" + enemy.name + ")");
        var slice = go.AddComponent<DeathSlice>();
        slice.Build(enemy, sources, fx);

        // Asil model artik gorunmez: dondurulmus kopya onun yerini aldi.
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
            r.enabled = false;
    }

    // Dilim karakterlerinin govde ve silah shader'lari (adiyla). Kaplama ve efektler (AstralGhost, AstralFX, AstralTrail,
    // AstralFog, AstralVoid, NeonShell...) listede yoktur. Karma malzemede ilk yuva degil, herhangi bir govde yuvasi yeter;
    // her renderer yine bir kez eklenir ve butun alt aglari birlikte kesilir.
    private static bool IsSliceBody(Renderer r)
    {
        foreach (Material m in r.sharedMaterials)
        {
            if (m == null || m.shader == null) continue;
            switch (m.shader.name)
            {
                case "TempoBlade/AstralSurface":
                case "TempoBlade/AstralCrystal":
                case "TempoBlade/AstralWeaponV2":
                    return true;
            }
        }
        return false;
    }

    private void Build(EnemyBase enemy, List<Renderer> sources, Material fx)
    {
        block = new MaterialPropertyBlock();
        startTime = Time.unscaledTime;
        int layer = Iso3DLayer.Index;

        Bounds bounds = sources[0].bounds;
        for (int i = 1; i < sources.Count; i++) bounds.Encapsulate(sources[i].bounds);
        planePoint = bounds.center;

        ResolveCut(enemy, out cutDirection, out planeNormal);
        edgeColor = ResolveEdgeColor(enemy);

        foreach (Renderer source in sources)
        {
            Mesh mesh;
            Vector3 scale = Vector3.one;
            if (source is SkinnedMeshRenderer skinned)
            {
                if (skinned.sharedMesh == null) continue;
                mesh = new Mesh { name = "DeathSliceBake" };
                skinned.BakeMesh(mesh, true);
                // Dilim dusmanlari 1'den farkli olcektedir (unityScale); eski modellerde davranis aynen kalir.
                if (AstralSlice.Active && skinned.GetComponentInParent<AstralCharacterVisual>() != null)
                    scale = skinned.transform.lossyScale;
                ownedMeshes.Add(mesh);
            }
            else
            {
                var filter = source.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                mesh = filter.sharedMesh;
                scale = source.transform.lossyScale;
            }

            int slots = Mathf.Max(1, mesh.subMeshCount);
            var materials = new Material[slots];
            for (int k = 0; k < slots; k++) materials[k] = fx;

            upper.Add(CreateHalf(source.transform, mesh, materials, scale, layer));
            lower.Add(CreateHalf(source.transform, mesh, materials, scale, layer));
        }

        Apply(0f);
    }

    private Renderer CreateHalf(Transform source, Mesh mesh, Material[] materials, Vector3 scale, int layer)
    {
        var go = new GameObject("Half");
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(source.position, source.rotation);
        go.transform.localScale = scale;
        if (layer >= 0) go.layer = layer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    /// <summary>
    /// Kesik cizgisi ekran duzlemindedir (kamera +Z'ye bakar): cizgi yonu c, duzlem normali ona dik.
    /// Normal her zaman yukari bakar ki "ust yari" ekranda ustte kalan parca olsun.
    /// </summary>
    private static void ResolveCut(EnemyBase enemy, out Vector3 direction, out Vector3 normal)
    {
        Vector2 hit = enemy.LastHitDirection.sqrMagnitude > 0.0001f ? enemy.LastHitDirection.normalized : Vector2.right;
        float side = hit.x >= 0f ? 1f : -1f;

        AttackMotion motion = AttackMotion.Auto;
        if (enemy.LastHitInstigator != null)
        {
            var combat = enemy.LastHitInstigator.GetComponent<PlayerCombat>();
            if (combat != null) motion = combat.CurrentAttackMotion;
        }

        float degrees;
        switch (motion)
        {
            case AttackMotion.Overhead:
            case AttackMotion.Slam:
                degrees = 90f + Random.Range(-12f, 12f);
                break;
            case AttackMotion.Rising:
                degrees = 48f * side;
                break;
            case AttackMotion.Thrust:
                degrees = Mathf.Atan2(hit.y, hit.x) * Mathf.Rad2Deg;
                break;
            case AttackMotion.SlashLeftToRight:
                degrees = -15f + Random.Range(-6f, 6f);
                break;
            case AttackMotion.SlashRightToLeft:
                degrees = 15f + Random.Range(-6f, 6f);
                break;
            default:
                degrees = Random.Range(-22f, 22f);
                break;
        }

        float rad = degrees * Mathf.Deg2Rad;
        direction = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
        // Ust yari vurusun gittigi yone kaysin.
        if (Vector2.Dot(direction, hit) < 0f) direction = -direction;
        normal = new Vector3(-direction.y, direction.x, 0f);
        if (normal.y < 0f) normal = -normal;
    }

    private static Color ResolveEdgeColor(EnemyBase enemy)
    {
        if (enemy.enemyData == null) return NeutralEdge;
        switch (enemy.enemyData.faction)
        {
            case EnemyFaction.Demon: return DemonEdge;
            case EnemyFaction.Human: return HumanEdge;
            default: return NeutralEdge;
        }
    }

    private void Update()
    {
        float t = Time.unscaledTime - startTime;
        if (t >= TotalSeconds)
        {
            Destroy(gameObject);
            return;
        }

        Apply(t);
    }

    private void Apply(float t)
    {
        bool frozen = t < FreezeSeconds;
        float move = Mathf.Clamp01((t - FreezeSeconds) / (TotalSeconds - FreezeSeconds));
        float ease = 1f - (1f - move) * (1f - move);
        float fall = Mathf.Max(0f, move - 0.22f);

        Color color = frozen ? Color.white : Color.Lerp(Color.white, BodyColor, Mathf.Clamp01(move * 5f));
        float flat = frozen ? 1f : Mathf.Clamp01(1f - move * 6f);
        float dissolve = frozen ? 0f : Mathf.Clamp01((move - 0.18f) / 0.82f);

        Vector3 upperOffset = frozen
            ? Vector3.zero
            : cutDirection * (UpperSlide * ease) + planeNormal * (UpperLift * ease) + Vector3.down * (UpperDrop * fall * fall);
        Vector3 lowerOffset = frozen ? Vector3.zero : -planeNormal * (LowerPush * ease);

        SetHalf(upper, 1f, upperOffset, color, flat, dissolve, !frozen);
        SetHalf(lower, -1f, lowerOffset, color, flat, dissolve, !frozen);
    }

    private void SetHalf(List<Renderer> half, float side, Vector3 offset, Color color, float flat, float dissolve, bool cut)
    {
        block.Clear();
        block.SetColor(ColorId, color);
        block.SetColor(EdgeColorId, edgeColor);
        block.SetFloat(FlatId, flat);
        // Donma karesinde govde butun gorunur: iki yari ust uste ayni seyi cizmesin diye alt yari gizlenir.
        block.SetFloat(SliceId, cut ? 1f : 0f);
        block.SetFloat(SideId, side);
        block.SetVector(PlanePointId, planePoint);
        block.SetVector(PlaneNormalId, planeNormal);
        block.SetVector(OffsetId, offset);
        block.SetFloat(DissolveId, dissolve);
        for (int i = 0; i < half.Count; i++)
        {
            if (half[i] == null) continue;
            half[i].enabled = cut || side > 0f;
            half[i].SetPropertyBlock(block);
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < ownedMeshes.Count; i++)
            if (ownedMeshes[i] != null) Destroy(ownedMeshes[i]);
        ownedMeshes.Clear();
    }
}
