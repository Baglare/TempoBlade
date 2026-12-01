using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 3D modelin vurus parlamasi. Iki asama:
///   1) Beyaz siluet: butun govde kisa sure duz beyaza doner (vurus duraklamasiyla ayni anda, olceksiz zamanla).
///   2) Kayma karesi: govde bir kare boyunca vurus yonunde kayip cyan gorunur (oyunun glitch dili).
/// Govde malzemeleri gecici olarak TempoBlade/BodyFX shader'li ortak malzemeyle degistirilir; bu yuzden parlama
/// isiga, dokuya ve malzemenin emisyon ayarina bagli degildir (build'de de ayni gorunur). Malzeme varliklarina dokunmaz.
/// Shader bulunamazsa eski yola (MaterialPropertyBlock ile renk) duser.
/// Kullanim: ModelHitFlash.Flash(dusmanVeyaOyuncuNesnesi). 3D modeli olmayan nesnede hicbir sey yapmaz.
/// </summary>
[DisallowMultipleComponent]
public class ModelHitFlash : MonoBehaviour
{
    public Color flashColor = Color.white;
    [Tooltip("Beyaz siluet suresi (sn, olceksiz).")]
    public float duration = 0.07f;
    [Tooltip("Kayma karesinin suresi (sn, olceksiz). 0 = kapali.")]
    public float splitDuration = 0.035f;
    public Color splitColor = new Color(0.133f, 0.827f, 0.933f, 1f);
    [Tooltip("Kayma karesinde govdenin vurus yonunde kaydigi mesafe (oyun birimi).")]
    public float splitDistance = 0.14f;

    public const string ShaderFile = "TempoBodyFX";

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int FlatId = Shader.PropertyToID("_Flat");
    private static readonly int SliceId = Shader.PropertyToID("_Slice");
    private static readonly int OffsetId = Shader.PropertyToID("_Offset");
    private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

    private static Material sharedFlashMaterial;
    private static bool shaderMissing;

    private Renderer[] renderers;
    private Material[][] originalMaterials;
    private Material[][] flashMaterials;
    private MaterialPropertyBlock[] saved;
    private MaterialPropertyBlock work;
    private float whiteUntil;
    private float splitUntil;
    private Vector3 splitOffset;
    private bool flashing;
    private bool swapped;
    private bool splitApplied;

    // Dilim: govde boyanmaz, malzeme takasi ve kayma karesi yoktur; yalniz kenar isigi en cok iki kare parlar.
    private const int SliceFlashFrames = 2;
    private const float SliceFlashGap = 0.12f;
    private const float SliceSignalSeconds = 0.2f; // bundan uzun istek vurus degil perk isaretidir: suresi korunur
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");

    private sealed class RimSlot
    {
        public Renderer renderer;
        public int slot;
        public bool hadBlock;
        public MaterialPropertyBlock before;
    }

    private readonly List<RimSlot> rimSlots = new List<RimSlot>();
    private bool rimActive;
    private int rimEndFrame;
    private float rimUntil;
    private float nextRimAt;

    /// <summary>Parlama su an goruntude mi (denetim yakalamalari bu karelerden kacinir).</summary>
    public bool IsFlashing => flashing || rimActive;

    /// <summary>Govde efektlerinin ortak malzemesi (yoksa null). DeathSlice de kullanir.</summary>
    public static Material SharedBodyFxMaterial
    {
        get
        {
            if (sharedFlashMaterial != null || shaderMissing) return sharedFlashMaterial;
            Shader shader = TempoNeon.LoadShader(ShaderFile);
            if (shader == null)
            {
                shaderMissing = true;
                return null;
            }

            sharedFlashMaterial = new Material(shader) { name = "TempoBodyFX (runtime)", hideFlags = HideFlags.DontSave };
            return sharedFlashMaterial;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        sharedFlashMaterial = null;
        shaderMissing = false;
    }

    /// <summary>Hedefin 3D modelini parlatir. Hedefte Iso3DVisual yoksa sessizce doner.</summary>
    public static void Flash(GameObject target, Color? color = null, float seconds = -1f, Vector2? hitDirection = null)
    {
        if (target == null) return;
        var visual = target.GetComponentInChildren<Iso3DVisual>();
        if (visual == null) return;
        var flash = visual.GetComponent<ModelHitFlash>();
        if (flash == null) flash = visual.gameObject.AddComponent<ModelHitFlash>();
        flash.Play(color ?? flash.flashColor, seconds > 0f ? seconds : flash.duration, hitDirection ?? Vector2.zero);
    }

    public void Play(Color color, float seconds) => Play(color, seconds, Vector2.zero);

    public void Play(Color color, float seconds, Vector2 hitDirection)
    {
        EnsureRenderers();
        if (renderers.Length == 0) return;
        if (AstralSlice.Active)
        {
            PlayRim(color, seconds);
            return;
        }
        if (rimActive) RestoreRim();

        if (!flashing)
        {
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].GetPropertyBlock(saved[i]);
        }

        Material fx = SharedBodyFxMaterial;
        if (fx != null)
        {
            if (!swapped)
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null) continue;
                    originalMaterials[i] = r.sharedMaterials;
                    int slots = Mathf.Max(1, originalMaterials[i].Length);
                    if (flashMaterials[i] == null || flashMaterials[i].Length != slots)
                    {
                        flashMaterials[i] = new Material[slots];
                        for (int k = 0; k < slots; k++) flashMaterials[i][k] = fx;
                    }
                    r.sharedMaterials = flashMaterials[i];
                }
                swapped = true;
            }

            ApplyBlock(color, Vector3.zero);
        }
        else
        {
            // Yedek yol: shader yok, eski renk boyamasi.
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(work);
                work.SetColor(BaseColorId, color);
                work.SetColor(EmissionId, color * 0.6f);
                r.SetPropertyBlock(work);
            }
        }

        flashing = true;
        splitApplied = false;
        whiteUntil = Time.unscaledTime + Mathf.Max(0.01f, seconds);
        bool wantSplit = fx != null && splitDuration > 0f && hitDirection.sqrMagnitude > 0.0001f;
        splitUntil = wantSplit ? whiteUntil + splitDuration : whiteUntil;
        splitOffset = wantSplit ? (Vector3)(hitDirection.normalized * splitDistance) : Vector3.zero;
    }

    /// <summary>
    /// Renderer listesini birakir; bir sonraki parlamada yeniden toplanir (or. sokete yeni silah takildi).
    /// Parlama suruyorsa once eski malzemeler geri yuklenir.
    /// </summary>
    public void InvalidateRenderers()
    {
        if (flashing) Restore();
        if (rimActive) RestoreRim();
        renderers = null;
    }

    private void EnsureRenderers()
    {
        if (renderers != null) return;
        var list = new List<Renderer>();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
            // Neon kabuk gibi efekt kopyalari govde degildir (Asset Studio silahi ve karakteri govdedir: AstralWeapon, AstralSurface, AstralCrystal).
            Material m = r.sharedMaterial;
            if (m != null && m.shader != null && m.shader.name.StartsWith("TempoBlade/")
                && m.shader.name != "TempoBlade/AstralWeapon" && m.shader.name != "TempoBlade/AstralWeaponV2" && m.shader.name != "TempoBlade/AstralSurface"
                && m.shader.name != "TempoBlade/AstralCrystal") continue;
            list.Add(r);
        }

        renderers = list.ToArray();
        originalMaterials = new Material[renderers.Length][];
        flashMaterials = new Material[renderers.Length][];
        saved = new MaterialPropertyBlock[renderers.Length];
        for (int i = 0; i < saved.Length; i++) saved[i] = new MaterialPropertyBlock();
        work = new MaterialPropertyBlock();
    }

    private void ApplyBlock(Color color, Vector3 offset)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            work.Clear();
            work.SetColor(ColorId, color);
            work.SetFloat(FlatId, 1f);
            work.SetFloat(SliceId, 0f);
            work.SetFloat(DissolveId, 0f);
            work.SetVector(OffsetId, offset);
            r.SetPropertyBlock(work);
        }
    }

    private void PlayRim(Color color, float seconds)
    {
        if (flashing) Restore();
        float now = Time.unscaledTime;
        bool signal = seconds > SliceSignalSeconds;
        if (!signal && now < nextRimAt) return; // art arda vuruslar surekli parlamaya donmesin
        if (rimActive) RestoreRim();

        float gain = signal ? 1.2f : 2.6f;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || !r.enabled) continue;
            Material[] materials = r.sharedMaterials;
            for (int slot = 0; slot < materials.Length; slot++)
            {
                Material m = materials[slot];
                if (m == null || !m.HasProperty(RimColorId)) continue;
                // Yuva blogu renderer blogunun yerine gecer: once ustune eklenecek deger okunur, sonra aynen geri konur.
                var entry = new RimSlot { renderer = r, slot = slot, before = new MaterialPropertyBlock() };
                r.GetPropertyBlock(entry.before, slot);
                entry.hadBlock = !entry.before.isEmpty;
                if (entry.hadBlock) r.GetPropertyBlock(work, slot);
                else r.GetPropertyBlock(work);
                work.SetColor(RimColorId, new Color(color.r * gain, color.g * gain, color.b * gain, 1f));
                if (m.HasProperty(RimPowerId)) work.SetFloat(RimPowerId, Mathf.Max(2.2f, m.GetFloat(RimPowerId) * 0.8f));
                r.SetPropertyBlock(work, slot);
                rimSlots.Add(entry);
            }
        }
        rimActive = rimSlots.Count > 0;
        rimEndFrame = Time.frameCount + SliceFlashFrames;
        rimUntil = signal ? now + seconds : 0f;
        nextRimAt = now + SliceFlashGap;
    }

    private void RestoreRim()
    {
        foreach (RimSlot s in rimSlots)
            if (s.renderer != null) s.renderer.SetPropertyBlock(s.hadBlock ? s.before : null, s.slot);
        rimSlots.Clear();
        rimActive = false;
    }

    private void Update()
    {
        if (rimActive && Time.frameCount >= rimEndFrame && Time.unscaledTime >= rimUntil) RestoreRim();
        if (!flashing) return;
        float now = Time.unscaledTime;
        if (now < whiteUntil) return;

        if (now < splitUntil)
        {
            if (!splitApplied)
            {
                ApplyBlock(splitColor, splitOffset);
                splitApplied = true;
            }
            return;
        }

        Restore();
    }

    private void OnDisable()
    {
        if (rimActive) RestoreRim();
        if (flashing) Restore();
    }

    private void Restore()
    {
        flashing = false;
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;
            // Baska bir sistem bu arada malzemeyi degistirdiyse (or. golge kipi) ona dokunma.
            if (swapped && originalMaterials[i] != null && r.sharedMaterial == SharedBodyFxMaterial)
                r.sharedMaterials = originalMaterials[i];
            r.SetPropertyBlock(saved[i]);
        }

        swapped = false;
    }
}
