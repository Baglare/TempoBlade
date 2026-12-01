using UnityEngine;

/// <summary>
/// Kahramanin koyu zemin ve kalabalik icinde her an bulunabilmesini saglar (yalnizca gorunum):
/// - Kenar isigi: modelin arkasinda/ustunde soguk bir nokta isik; omuz, kapuson ve kilic kenarlarini ayirir.
/// - Dolgu isigi: kamera tarafindan zayif, sicak bir isik; yuz ve on yuz zeminle ayni tona dusmesin.
/// - Zemin halkasi: ayaklarin altinda izometrik (yatik) yumusak bir isik lekesi; tempo kademesinin rengini alir.
/// Isiklar yalnizca 3D karakter katmanini (Visual3D) aydinlatir. Iso3DVisual'in oldugu nesneye eklenir;
/// HeroAnimatorDriver yoksa kendiliginden ekler.
/// </summary>
[DisallowMultipleComponent]
public class HeroPresence : MonoBehaviour
{
    [Header("Kenar isigi (arkadan)")]
    public Color rimColor = new Color(0.62f, 0.86f, 1f);
    public float rimIntensity = 3.2f;
    public float rimRange = 4.5f;
    [Tooltip("Modelin koku uzayinda konum (X sag, Y yukari, Z ileri).")]
    public Vector3 rimLocalOffset = new Vector3(0.5f, 2.3f, -1.5f);

    [Header("Dolgu isigi (onden)")]
    public Color fillColor = new Color(1f, 0.9f, 0.82f);
    public float fillIntensity = 1.1f;
    public float fillRange = 3.5f;

    [Header("Zemin halkasi")]
    public bool groundGlow = true;
    public float groundGlowWidth = 2.3f;
    [Range(0f, 1f)] public float groundGlowAlpha = 0.34f;
    public Color tier0 = new Color(0.72f, 0.88f, 1f);
    public Color tier1 = new Color(0.13f, 0.83f, 0.93f);
    public Color tier2 = new Color(0.55f, 0.36f, 0.96f);
    public Color tier3 = new Color(0.94f, 0.27f, 0.27f);

    private Light rim;
    private Light fill;
    private SpriteRenderer glow;
    private Transform target;
    private Color glowColor;
    private Color glowTarget;
    private bool sliceWasActive;

    private void Start()
    {
        var visual = GetComponent<Iso3DVisual>();
        target = visual != null && visual.gameplayTarget != null ? visual.gameplayTarget : transform.parent;

        int layer = Iso3DLayer.Index;
        int mask = layer >= 0 ? 1 << layer : ~0;
        rim = CreateLight("HeroRimLight", mask, rimColor, rimIntensity, rimRange);
        fill = CreateLight("HeroFillLight", mask, fillColor, fillIntensity, fillRange);

        if (groundGlow) CreateGroundGlow();

        glowTarget = glowColor = tier0;
        if (TempoManager.Instance != null)
        {
            TempoManager.Instance.OnTierChanged += OnTier;
            glowTarget = glowColor = ColorFor(TempoManager.Instance.CurrentTier);
        }
    }

    private void OnDestroy()
    {
        if (TempoManager.Instance != null) TempoManager.Instance.OnTierChanged -= OnTier;
        if (glow != null) Destroy(glow.gameObject);
    }

    private Light CreateLight(string lightName, int mask, Color color, float intensity, float range)
    {
        var go = new GameObject(lightName);
        go.transform.SetParent(transform, false);
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.shadows = LightShadows.None;
        l.cullingMask = mask;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        return l;
    }

    private void CreateGroundGlow()
    {
        // 2D dunyada, karakter katmaninin altinda cizilir (3D karakter katmani hepsinin ustundedir).
        var go = new GameObject("HeroGroundGlow");
        glow = go.AddComponent<SpriteRenderer>();
        glow.sprite = TempoUITheme.SoftGlow;
        int sorting = SortingLayer.NameToID("GroundVFX");
        if (SortingLayer.IsValid(sorting)) glow.sortingLayerID = sorting;
        glow.sortingOrder = 50;
        go.hideFlags = HideFlags.DontSave; // sinir/duvar hesaplarina (HubRuntimeWallBuilder) katilmaz
    }

    private void OnTier(TempoManager.TempoTier tier) => glowTarget = ColorFor(tier);

    private Color ColorFor(TempoManager.TempoTier tier) => tier switch
    {
        TempoManager.TempoTier.T1 => tier1,
        TempoManager.TempoTier.T2 => tier2,
        TempoManager.TempoTier.T3 => tier3,
        _ => tier0
    };

    private void LateUpdate()
    {
        // Isiklar modelin kokune gore degil, ekrana gore sabit dursun: arka-ust (kameradan uzak) ve on (kameraya yakin).
        Vector3 p = transform.position;
        if (rim != null)
        {
            rim.transform.position = p + new Vector3(rimLocalOffset.x, rimLocalOffset.y, -rimLocalOffset.z);
            rim.color = rimColor;
            rim.intensity = rimIntensity;
            rim.range = rimRange;
        }
        if (fill != null)
        {
            fill.transform.position = p + new Vector3(-0.6f, 1.2f, -2.2f);
            fill.color = fillColor;
            fill.intensity = fillIntensity;
            fill.range = fillRange;
        }

        if (glow != null && target != null)
        {
            // Dilim paleti kademeden her kare okunur (kapi acilip kapaninca renk bir kademe olayi beklemez).
            TempoManager tempo = TempoManager.Instance;
            if (AstralSlice.Active)
                glowTarget = AstralLegacyLook.Presence(tempo != null ? (int)tempo.CurrentTier : 0, tier0);
            else if (sliceWasActive)
                glowTarget = tempo != null ? ColorFor(tempo.CurrentTier) : tier0;
            sliceWasActive = AstralSlice.Active;
            bool showGlow = !AstralLegacyLook.Eclipsed;
            if (glow.enabled != showGlow) glow.enabled = showGlow;

            glowColor = Color.Lerp(glowColor, glowTarget, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
            float pulse = 0.92f + 0.08f * Mathf.Sin(Time.unscaledTime * 2.4f);
            glow.color = new Color(glowColor.r, glowColor.g, glowColor.b, groundGlowAlpha * pulse);
            glow.transform.position = new Vector3(target.position.x, target.position.y - 0.05f, 0f);
            // Izometrik zemin: daire yatik elips olarak gorunur.
            float w = groundGlowWidth / Mathf.Max(0.01f, glow.sprite != null ? glow.sprite.bounds.size.x : 1f);
            glow.transform.localScale = new Vector3(w, w * Mathf.Sin(Iso3DSettings.ElevationDeg * Mathf.Deg2Rad), 1f);
        }
    }
}
