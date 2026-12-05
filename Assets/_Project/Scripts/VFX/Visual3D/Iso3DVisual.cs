using UnityEngine;

/// <summary>
/// 2.5D (A yolu): 2D oynanis XY duzleminde kalir; bu bilesen 3D modeli izometrik gorunecek sekilde yerlestirir.
/// - Modeli Iso3DSettings.ElevationDeg kadar yatirir: ortografik kamera +Z'ye bakarken model yukaridan bakiliyor gibi gorunur.
/// - Bakis yonunu IsoFacingController'dan (yoksa hareketten) alip modeli kendi dikey ekseninde dondurur.
/// - Derinligi oyun Y'sinden turetir (z = y * cot(elevation)); ekranda asagidaki karakter ondekini dogru orter.
/// Model bu bilesenin altindaki "modelRoot" cocuguna konur; model +Y yukari, +Z ileri bakacak sekilde hazirlanmalidir.
/// </summary>
[DisallowMultipleComponent]
public class Iso3DVisual : MonoBehaviour
{
    [Tooltip("Takip edilecek 2D oyun nesnesi. Bos ise ust nesne kullanilir.")]
    public Transform gameplayTarget;

    [Tooltip("3D modelin koku. Bos ise ilk cocuk kullanilir.")]
    public Transform modelRoot;

    [Tooltip("Bakis yonu kaynagi. Bos ise hedefte aranir.")]
    public IsoFacingController facing;

    [Tooltip("Modelin ileri yonu ile oyun yonu arasindaki ek donus (derece).")]
    public float yawOffset;

    [Tooltip("Acik: yon hareketten okunmaz, dogrudan yawOffset kullanilir (sahibi yonu kendisi verir; or. NPC).")]
    public bool lockYaw;

    [Tooltip("Donus hizi (derece/saniye). 0 = aninda.")]
    public float turnSpeed = 900f;

    [Tooltip("Gecis korumasi: hedefte kalan eski 2D govde sprite'larini gizle. Temizlik menusunden sonra kapalidir.")]
    public bool hide2DSprites = true;

    [Tooltip("Modelin ayaklarinin oyun noktasina gore kaymasi (oyun birimi).")]
    public Vector2 groundOffset;

    /// <summary>Gecici gorsel kayma (vurus tepkisi gibi efektler yazar). Oynanis konumunu etkilemez.</summary>
    [System.NonSerialized] public Vector2 extraOffset;

    private float currentYaw;
    private Vector3 lastTargetPos;
    private SpriteRenderer[] hiddenSprites;

    private void Awake()
    {
        if (gameplayTarget == null && transform.parent != null)
            gameplayTarget = transform.parent;
        if (modelRoot == null && transform.childCount > 0)
            modelRoot = transform.GetChild(0);
        if (facing == null && gameplayTarget != null)
            facing = gameplayTarget.GetComponentInChildren<IsoFacingController>(true);

        Iso3DLayer.ApplyRecursively(gameObject);
        Iso3DCamera.EnsureExists();
        if (gameplayTarget != null)
            lastTargetPos = gameplayTarget.position;
    }

    private void OnEnable()
    {
        if (hide2DSprites) Set2DSpritesVisible(false);
    }

    private void OnDisable()
    {
        if (hide2DSprites) Set2DSpritesVisible(true);
    }

    private void LateUpdate()
    {
        if (gameplayTarget == null) return;

        Vector3 p = gameplayTarget.position;
        Vector2 ground = new Vector2(p.x, p.y) + groundOffset + extraOffset;
        transform.position = new Vector3(ground.x, ground.y, Iso3DSettings.DepthForY(ground.y));

        Vector2 dir = facing != null ? facing.CurrentVisualFacingDirection : (Vector2)(p - lastTargetPos);
        lastTargetPos = p;
        if (lockYaw) currentYaw = yawOffset;
        else if (dir.sqrMagnitude > 0.0001f)
        {
            float targetYaw = YawFor(dir) + yawOffset;
            currentYaw = turnSpeed <= 0f
                ? targetYaw
                : Mathf.MoveTowardsAngle(currentYaw, targetYaw, turnSpeed * Time.deltaTime);
        }

        transform.rotation = Iso3DSettings.Tilt * Quaternion.Euler(0f, currentYaw, 0f);

        // Ust nesne aynalanirsa/olceklenirse model etkilenmesin: dunya olcegini 1'de tut.
        if (transform.parent != null)
        {
            Vector3 s = transform.parent.lossyScale;
            transform.localScale = new Vector3(SafeInv(s.x), SafeInv(s.y), SafeInv(s.z));
        }
    }

    /// <summary>
    /// Oyun yonu (x sag, y "ileri/yukari") -> modelin dikey ekseni etrafinda aci. +Y oyun yonu = model +Z.
    /// Yalniz dilimde: y zeminde 1/sin(35) uzar; gercek zemin yonu boyle bulunur (ana yonlerde fark 0, caprazda 15,2 derece).
    /// </summary>
    public static float YawFor(Vector2 dir)
    {
        float forward = AstralSlice.Active ? dir.y / Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad) : dir.y;
        return Mathf.Atan2(dir.x, forward) * Mathf.Rad2Deg;
    }

    private static float SafeInv(float v) => Mathf.Abs(v) < 0.0001f ? 1f : 1f / v;

    /// <summary>
    /// Gecis korumasi: prefab'inda hala eski govde sprite'i duran nesnelerde onu gizler (zemin golgesi haric).
    /// Temizlik menusu sprite'lari silip bu secenegi kapatir; yeni nesnelerde kapali birakilir.
    /// </summary>
    private void Set2DSpritesVisible(bool visible)
    {
        if (gameplayTarget == null) return;
        if (hiddenSprites == null)
        {
            var list = new System.Collections.Generic.List<SpriteRenderer>();
            foreach (var sr in gameplayTarget.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.transform.IsChildOf(transform)) continue;
                if (sr.GetComponentInParent<GroundShadow>() != null && sr.transform != gameplayTarget) { if (sr.name == "IsoGroundShadow") continue; }
                list.Add(sr);
            }
            hiddenSprites = list.ToArray();
        }

        foreach (var sr in hiddenSprites)
            if (sr != null) sr.enabled = visible;
    }
}

/// <summary>2.5D gorunum icin ortak sabitler.</summary>
public static class Iso3DSettings
{
    /// <summary>Kameranin yerden yukseklik acisi (izometrik gorunum).</summary>
    public const float ElevationDeg = 35f;

    public static readonly Quaternion Tilt = Quaternion.Euler(-ElevationDeg, 0f, 0f);

    private static readonly float DepthPerY = 1f / Mathf.Tan(ElevationDeg * Mathf.Deg2Rad);

    /// <summary>Oyun Y'sinden 3D derinlik (z). Yukaridaki (uzaktaki) nokta daha derinde.</summary>
    public static float DepthForY(float y) => y * DepthPerY;
}

/// <summary>3D gorunum katmani (Iso3D kamerasinin cizdigi layer).</summary>
public static class Iso3DLayer
{
    public const string Name = "Visual3D";

    public static int Index => LayerMask.NameToLayer(Name);

    public static void ApplyRecursively(GameObject go)
    {
        int layer = Index;
        if (layer < 0)
        {
            Debug.LogWarning("Iso3DLayer: 'Visual3D' layer'i yok. TempoBlade/2.5D/Proje Ayarlarini Hazirla menusunu calistir.");
            return;
        }

        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = layer;
    }
}
