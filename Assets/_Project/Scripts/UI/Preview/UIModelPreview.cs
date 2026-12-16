using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// UI-03B ortak 3B onizleme: bir RawImage, ona ozel RenderTexture, ayri kamera ve menzilli isiklar. Model dunyadan cok uzakta,
/// ozel bir "sahne" kokunde kurulur; ana kameralar onu gormez, onizleme isiklari da dunyayi aydinlatmaz.
///
/// - Kaynak (IUIPreviewSource) ne cizilecegini soyler; ayni anahtar yeniden istenirse model yeniden kurulmaz.
/// - Surukleyince doner; azaltilmis hareket kapaliyken birakilinca yavasca kendiliginden doner.
/// - Kaynak omru: RawImage pasif olunca (panel kapandi, sekme degisti) kamera, model, isiklar ve RenderTexture YOK EDILIR;
///   yeniden gorunur olunca son kaynaktan yeniden kurulur. Panel acik degilken hicbir sey cizilmez ve bellekte tutulmaz.
/// </summary>
[RequireComponent(typeof(RawImage))]
public sealed class UIModelPreview : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler
{
    private static int stageCounter;

    public RawImage Image { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public bool HasModel => model != null;
    /// <summary>UI-03C: acikken model boyuna gore cerceveler ve ayaklari alanin alt kenarina basar (kaide ustu karakter).</summary>
    public bool FeetToBottom { get; set; }
    /// <summary>Testler icin: canli onizleme kaynaklarinin toplam sayisi (kamera + RenderTexture).</summary>
    public static int LiveResources { get; private set; }

    private IUIPreviewSource source;
    private string builtKey;
    private GameObject stageRoot, model;
    private Transform pivot;
    private Camera cam;
    private RenderTexture rt;
    private Light rim;
    private Color rimColor = new Color(0.55f, 0.36f, 0.96f);
    private const float RimIntensity = 4.5f;
    private float rimStrength = 1f;
    private float yaw = 200f, idleAt, sway, swayAmp;
    private RawImage aura; // UI-03C-R2: siluet isigi (modelin arkasinda ayni doku)
    // Kahraman modelinin yerel ileri ekseni +x: 300 derecede yuz kameraya donuk, hafif sola (ucte-bir).
    private const float WeaponYaw = 252f, HeroYaw = 300f;
    private bool dragging;
    private int fitFrames;
    private Vector3 stageOrigin;
    private readonly List<KeyValuePair<Light, Vector3>> lights = new List<KeyValuePair<Light, Vector3>>();

    public static UIModelPreview Create(RectTransform parent, string name = "ModelPreview")
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        go.transform.SetParent(parent, false);
        var raw = go.GetComponent<RawImage>();
        raw.color = new Color(1f, 1f, 1f, 0f); // ilk kare cizilene kadar bos
        raw.raycastTarget = true;
        var p = go.AddComponent<UIModelPreview>();
        p.Image = raw;
        return p;
    }

    /// <summary>Cizilecek modeli secer. Gorunur degilse yalniz hatirlanir; gorunur olunca kurulur.</summary>
    public void Show(IUIPreviewSource s)
    {
        source = s;
        if (!isActiveAndEnabled) return;
        if (s != null && s.Key == builtKey && stageRoot != null) return;
        Rebuild();
    }

    /// <summary>Kenar isigi ve arkadaki hale. strength 1 = ince silah silueti; kahraman gibi dolgun modelde dusuk tutulur.</summary>
    public void SetRim(Color c, float strength = 1f)
    {
        rimColor = c;
        rimStrength = strength;
        if (rim != null) { rim.color = c; rim.intensity = RimIntensity * strength; }
        if (aura == null && UIAura.Stage != null && transform.parent != null)
        {
            var go = new GameObject(name + "Aura", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.transform.SetParent(transform.parent, false);
            go.transform.SetSiblingIndex(transform.GetSiblingIndex());
            aura = go.GetComponent<RawImage>();
            aura.raycastTarget = false;
            aura.material = UIAura.Stage;
        }
        if (aura != null) aura.color = new Color(c.r, c.g, c.b, 0.62f * strength);
        SyncAura();
    }

    private void SyncAura()
    {
        if (aura == null) return;
        UIAura.Match(aura.rectTransform, (RectTransform)transform);
        aura.texture = rt;
        aura.enabled = rt != null && model != null;
    }

    private void Awake()
    {
        if (Image == null) Image = GetComponent<RawImage>();
    }

    private void OnEnable()
    {
        if (source != null) Rebuild();
    }

    private void OnDisable() => Release();
    private void OnDestroy() => Release();

    /// <summary>Butun kaynaklari birakir: kamera, isiklar, model ve RenderTexture.</summary>
    public void Release()
    {
        if (stageRoot != null)
        {
            RenderPipelineManager.beginCameraRendering -= ClearFog;
            RenderPipelineManager.endCameraRendering -= RestoreFog;
            if (Application.isPlaying) Destroy(stageRoot); else DestroyImmediate(stageRoot);
            stageRoot = null;
            LiveResources--;
        }
        if (rt != null)
        {
            if (cam != null) cam.targetTexture = null;
            rt.Release();
            if (Application.isPlaying) Destroy(rt); else DestroyImmediate(rt);
            rt = null;
            LiveResources--;
        }
        cam = null;
        rim = null;
        lights.Clear();
        model = null;
        pivot = null;
        builtKey = null;
        if (Image != null) { Image.texture = null; Image.color = new Color(1f, 1f, 1f, 0f); }
        if (aura != null) { aura.texture = null; aura.enabled = false; }
    }

    private void Rebuild()
    {
        Release();
        if (source == null) return;
        EnsureStage();
        model = source.Build(pivot, out string reason);
        Status = reason ?? string.Empty;
        builtKey = source.Key;
        if (model == null) return;
        if (source.IsWeapon) model.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // bicak (+z) yukari
        // UI-03C-R kadraj: 200 derecede silah bicak sirtiyla (ince) ve Edge profilden gorunuyordu. Silah yassi yuzunu
        // hafif ucte bir aciyla, Edge yuzu kameraya donuk ucte-bir aciyla acilir; donus buradan baslar.
        yaw = source.IsWeapon ? WeaponYaw : HeroYaw;
        sway = swayAmp = 0f;
        fitFrames = 3;
        Fit();
        SyncAura();
    }

    private void EnsureStage()
    {
        stageCounter++;
        stageOrigin = new Vector3(20000f + 80f * (stageCounter % 64), -20000f, 0f);
        stageRoot = new GameObject("UIPreviewStage");
        stageRoot.hideFlags = HideFlags.DontSave;
        stageRoot.transform.position = stageOrigin;
        LiveResources++;
        RenderPipelineManager.beginCameraRendering += ClearFog;
        RenderPipelineManager.endCameraRendering += RestoreFog;

        var pv = new GameObject("Pivot");
        pv.transform.SetParent(stageRoot.transform, false);
        pivot = pv.transform;
        pivot.localRotation = Quaternion.Euler(0f, yaw, 0f);

        var rect = (RectTransform)transform;
        Canvas canvas = GetComponentInParent<Canvas>();
        float scale = canvas != null ? Mathf.Max(0.5f, canvas.scaleFactor) : 1f;
        int w = Mathf.Clamp(Mathf.RoundToInt(rect.rect.width * scale), 128, 1400);
        int h = Mathf.Clamp(Mathf.RoundToInt(rect.rect.height * scale), 128, 1400);
        rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "UIPreviewRT", antiAliasing = 4, hideFlags = HideFlags.DontSave };
        rt.Create();
        LiveResources++;

        var camGo = new GameObject("PreviewCamera");
        camGo.transform.SetParent(stageRoot.transform, false);
        cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.fieldOfView = 24f;
        cam.allowHDR = false;
        cam.allowMSAA = true;
        cam.targetTexture = rt;
        int layer = Iso3DLayer.Index;
        cam.cullingMask = layer >= 0 ? 1 << layer : ~0;
        cam.depth = -50f;
        var data = cam.GetUniversalAdditionalCameraData();
        int universal = UniversalRendererIndex();
        if (universal >= 0) data.SetRenderer(universal);
        data.renderPostProcessing = false;
        data.renderShadows = false;

        // Menzilli isiklar: anahtar (fildisi), dolgu (soguk) ve form rengi kenar isigi. Dunyaya ulasmazlar.
        AddLight("Key", new Vector3(-1.6f, 2.2f, 2.4f), new Color(1f, 0.95f, 0.88f), 3.2f);
        AddLight("Fill", new Vector3(1.8f, 0.8f, 1.6f), new Color(0.55f, 0.62f, 0.9f), 1.4f);
        rim = AddLight("Rim", new Vector3(0.4f, 2.0f, -2.4f), rimColor, RimIntensity * rimStrength);

        Image.texture = rt;
        Image.color = Color.white;
    }

    // UI-07: onizleme sahnesi dunyadan 20 km asagida durur; Astral malzemelerin dunya sisi orada tam doyar ve Edge tek renk
    // siluete donerdi. Sis yalniz bu kamera cizerken kapatilir, hemen ardindan geri verilir.
    private static readonly int FogColorId = Shader.PropertyToID("_AstralFogColor"), UnderColorId = Shader.PropertyToID("_AstralUnderColor");
    private Vector4 savedFog, savedUnder;

    private void ClearFog(ScriptableRenderContext context, Camera c)
    {
        if (cam == null || c != cam) return;
        savedFog = Shader.GetGlobalVector(FogColorId);
        savedUnder = Shader.GetGlobalVector(UnderColorId);
        Shader.SetGlobalVector(FogColorId, Vector4.zero);
        Shader.SetGlobalVector(UnderColorId, Vector4.zero);
    }

    private void RestoreFog(ScriptableRenderContext context, Camera c)
    {
        if (cam == null || c != cam) return;
        Shader.SetGlobalVector(FogColorId, savedFog);
        Shader.SetGlobalVector(UnderColorId, savedUnder);
    }

    private Light AddLight(string name, Vector3 local, Color color, float intensity)
    {
        var go = new GameObject(name + "Light");
        go.transform.SetParent(stageRoot.transform, false);
        go.transform.localPosition = local;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 12f;
        l.color = color;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        int layer = Iso3DLayer.Index;
        if (layer >= 0) l.cullingMask = 1 << layer;
        lights.Add(new KeyValuePair<Light, Vector3>(l, local.normalized));
        return l;
    }

    /// <summary>Modelin sinirlarina gore kamerayi ve isiklari yerlestirir (animasyon ilk karelerde sinirlari degistirir).</summary>
    private void Fit()
    {
        if (model == null || cam == null) return;
        var renderers = model.GetComponentsInChildren<Renderer>(false);
        if (renderers.Length == 0) return;
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        // Pivot modelin merkezine: donus yerinde olsun.
        Vector3 center = b.center;
        model.transform.position += pivot.position - new Vector3(center.x, center.y, center.z);
        float radius = Mathf.Max(0.05f, b.extents.magnitude);
        float aspect = rt != null ? (float)rt.width / rt.height : 1f;
        float half = Mathf.Deg2Rad * cam.fieldOfView * 0.5f;
        float fitV = radius / Mathf.Sin(half);
        // Silah dikey ve incedir: dar alanda genislik payi kendi donus yaricapindan hesaplanir (kure, kilici gereksiz kucultur).
        float across = source != null && source.IsWeapon ? Mathf.Max(0.05f, new Vector2(b.extents.x, b.extents.z).magnitude) : radius;
        float fitH = across / Mathf.Sin(Mathf.Atan(Mathf.Tan(half) * aspect));
        float dist = Mathf.Max(fitV, fitH) * 0.92f;
        if (FeetToBottom)
        {
            // Duz bakis: boy alanin %90'ini doldurur, taban alanin alt kenarina basar. UI-03C-R: deri sinirlari (skinned
            // bounds) ayaklarin altina pay biraktigi icin Edge kaidenin ustunde havada duruyordu; taban insansi iskeletin
            // ayak/parmak kemiklerinden olculur (iskelet yoksa sinir kutusu).
            float tan = Mathf.Tan(half);
            float sole = SoleY(b) - pivot.position.y;
            float top = b.max.y - pivot.position.y;
            float halfH = Mathf.Max(0.05f, (top - sole) * 0.5f);
            dist = Mathf.Max(halfH / (0.90f * tan), b.extents.z + 0.1f);
            float lift = sole + 0.995f * dist * tan;
            cam.transform.position = pivot.position + new Vector3(0f, lift, dist);
            cam.transform.LookAt(pivot.position + new Vector3(0f, lift, 0f));
        }
        else
        {
            cam.transform.position = pivot.position + new Vector3(0f, radius * 0.08f, dist);
            cam.transform.LookAt(pivot.position);
        }
        cam.nearClipPlane = Mathf.Max(0.01f, dist - radius * 2f);
        cam.farClipPlane = dist + radius * 3f;
        foreach (var l in lights)
        {
            if (l.Key == null) continue;
            l.Key.transform.position = pivot.position + l.Value * (radius * 2.2f);
            l.Key.range = radius * 6f;
        }
    }

    /// <summary>Ayak tabani (dunya y): insansi iskelette parmak/ayak kemiklerinin en altindan biraz asagisi.</summary>
    private float SoleY(Bounds b)
    {
        Animator anim = model != null ? model.GetComponentInChildren<Animator>() : null;
        if (anim == null || !anim.isHuman) return b.min.y;
        float low = float.MaxValue;
        foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
        {
            Transform t = anim.GetBoneTransform(bone);
            if (t != null) low = Mathf.Min(low, t.position.y);
        }
        if (low == float.MaxValue) return b.min.y;
        // Parmak kemigi tabandan ~boyun %1,5'i yukarida; sinir kutusundan asagi inmez.
        return Mathf.Max(b.min.y, low - b.size.y * 0.015f);
    }

    private void LateUpdate()
    {
        if (pivot == null) return;
        if (fitFrames > 0) { fitFrames--; Fit(); }
        // UI-03C-R2: silah tam tur atmaz; yassi yuzunun cevresinde agir agir salinir (sirt cizgisine inip kaybolmaz). Edge de
        // yuzu oyuncuya donuk kalir. Surukleme bakis acisini serbestce degistirir, salinim oradan surer.
        bool idle = !dragging && !UIFractureDirector.ReducedMotion && Time.unscaledTime > idleAt;
        swayAmp = Mathf.MoveTowards(swayAmp, idle ? 1f : 0f, Time.unscaledDeltaTime * (idle ? 0.6f : 6f));
        if (idle) sway += Time.unscaledDeltaTime * 0.55f;
        float reach = source != null && source.IsWeapon ? 30f : 16f;
        pivot.localRotation = Quaternion.Euler(0f, yaw + Mathf.Sin(sway) * reach * swayAmp, 0f);
        if (aura != null && aura.texture != rt) SyncAura();
    }

    public void OnBeginDrag(PointerEventData e) { dragging = true; }
    public void OnDrag(PointerEventData e) { yaw -= e.delta.x * 0.45f; }
    public void OnEndDrag(PointerEventData e) { dragging = false; idleAt = Time.unscaledTime + 2.5f; }

    // ---------------------------------------------------------------- UI-03C-R silah kucuk resmi

    private static readonly Dictionary<string, Sprite> thumbs = new Dictionary<string, Sprite>();

    /// <summary>
    /// Liste satiri ikonu: WeaponSO.icon bos oldugunda (butun silahlarda bos) mevcut 3B silah modeli bir kez, tek karede
    /// ve kosegen durusta kucuk dokuya cizilir ve onbellege alinir. Yeni sanat degildir; ayni katalog modelinin goruntusudur.
    /// Kamera, isik, model ve RenderTexture ayni cagrida birakilir (LiveResources degismez). Model yoksa null (bas harf kalir).
    /// </summary>
    public static Sprite WeaponThumbnail(WeaponSO weapon, int size = 256)
    {
        if (weapon == null) return null;
        Sprite art = WeaponIconArt.Of(weapon); // UI-03E P26; asagisi yalniz ikonu olmayan silahin yedegi
        if (art != null) return art;
        string key = WeaponKeyResolver.KeyOf(weapon) ?? weapon.weaponName;
        if (thumbs.TryGetValue(key, out Sprite cached)) return cached;
        Sprite result = null;
        var root = new GameObject("UIThumbStage") { hideFlags = HideFlags.DontSave };
        root.transform.position = new Vector3(-24000f, -20000f, 0f);
        RenderTexture tmp = null;
        RenderTexture prev = RenderTexture.active;
        try
        {
            var pivotGo = new GameObject("Pivot");
            pivotGo.transform.SetParent(root.transform, false);
            GameObject m = UIPreviewSources.Weapon(weapon).Build(pivotGo.transform, out _);
            if (m != null)
            {
                // Bicak yukari (+z → +y), yassi yuz kameraya, 42° kosegen (konsept liste ikonlari).
                m.transform.localRotation = Quaternion.Euler(0f, 0f, 42f) * Quaternion.Euler(0f, 270f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                var rs = m.GetComponentsInChildren<Renderer>(false);
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                    m.transform.position += pivotGo.transform.position - b.center;
                    float half = Mathf.Max(b.extents.x, b.extents.y) * 1.06f;
                    var camGo = new GameObject("ThumbCam");
                    camGo.transform.SetParent(root.transform, false);
                    var cam = camGo.AddComponent<Camera>();
                    cam.enabled = false;
                    cam.orthographic = true;
                    cam.orthographicSize = Mathf.Max(0.02f, half);
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                    cam.transform.position = pivotGo.transform.position + new Vector3(0f, 0f, b.extents.z + 2f);
                    cam.transform.LookAt(pivotGo.transform.position);
                    cam.nearClipPlane = 0.01f; cam.farClipPlane = b.size.z + 4f;
                    int layer = Iso3DLayer.Index;
                    cam.cullingMask = layer >= 0 ? 1 << layer : ~0;
                    var data = cam.GetUniversalAdditionalCameraData();
                    int universal = UniversalRendererIndex();
                    if (universal >= 0) data.SetRenderer(universal);
                    data.renderPostProcessing = false; data.renderShadows = false;
                    float reach = half * 6f + 4f;
                    ThumbLight(root.transform, pivotGo.transform.position + new Vector3(-1.2f, 1.6f, 2.2f) * half * 2f, new Color(1f, 0.95f, 0.88f), 6.2f, reach, layer);
                    ThumbLight(root.transform, pivotGo.transform.position + new Vector3(1.6f, -0.4f, 1.4f) * half * 2f, new Color(0.62f, 0.55f, 0.95f), 3.2f, reach, layer);
                    ThumbLight(root.transform, pivotGo.transform.position + new Vector3(0.6f, 1.8f, -1.6f) * half * 2f, new Color(0.75f, 0.82f, 1f), 5f, reach, layer);
                    tmp = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
                    tmp.antiAliasing = 1; // 256 px cizilir, mip ile 64-90 px'e iner (kenar yumusakligi buradan)
                    cam.targetTexture = tmp;
                    cam.Render();
                    RenderTexture.active = tmp;
                    var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "UIThumb_" + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave };
                    tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                    tex.Apply(true, false);
                    cam.targetTexture = null;
                    result = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                    result.hideFlags = HideFlags.DontSave;
                }
            }
        }
        catch (System.Exception e) { Debug.LogWarning("[UIModelPreview] silah kucuk resmi cizilemedi: " + e.Message); result = null; }
        finally
        {
            RenderTexture.active = prev;
            if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
            if (Application.isPlaying) Destroy(root); else DestroyImmediate(root);
        }
        thumbs[key] = result;
        return result;
    }

    private static void ThumbLight(Transform parent, Vector3 at, Color color, float intensity, float range, int layer)
    {
        var go = new GameObject("ThumbLight");
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = color; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
        if (layer >= 0) l.cullingMask = 1 << layer;
    }

    private static int UniversalRendererIndex()
    {
        if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp) return -1;
        var list = urp.rendererDataList;
        for (int i = 0; i < list.Length; i++)
            if (list[i] is UniversalRendererData) return i;
        return -1;
    }
}
