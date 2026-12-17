#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Asset Lab sahnesi: calisma aninda kurulan ayri sahne (SceneManager.CreateScene; build ayarlarina sahne EKLENMEZ, yayin
/// degismez). Yalniz test oturumunda girilir: panelden ya da editor menusunun SessionState bayragi
/// (DevModeEditorKeys.AssetLab) ile Play acilisinda (bayrak okunur ve silinir). Girerken diger sahneler bosaltilir;
/// DontDestroyOnLoad yoneticileri (AudioManager, RunManager...) kalir, onlarin kameralari ve AudioListener'lari lab
/// suresince kapatilir. "Oyuna dön" Hub'i tek sahne olarak yukler (lab sahnesi kapanir).
/// Lab bir savas alani degildir: oynanis nesnesi kurulmaz, gosterilen modeller yalniz gorunum kopyasidir.
/// Kalici varlik yazilmaz: modeller ornek (instance), malzeme degisiklikleri MaterialPropertyBlock / ornek uzerindedir.
/// </summary>
public static class DevAssetLab
{
    public const string SceneName = "DevAssetLab";

    public static DevAssetLabStage Stage { get; private set; }
    public static bool InLab => Stage != null;
    public static string LastMessage { get; private set; } = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Stage = null;
        LastMessage = "";
    }

    /// <summary>Editor menusu (TempoBlade/Developer Mode/Asset Lab sahnesi): bayrak okunur, silinir, guvenli anda girilir.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void FromEditorFlag()
    {
#if UNITY_EDITOR
        if (!UnityEditor.SessionState.GetBool(DevModeEditorKeys.AssetLab, false)) return;
        UnityEditor.SessionState.EraseBool(DevModeEditorKeys.AssetLab);
        var go = new GameObject("DevAssetLabBoot");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<DevAssetLabBoot>();
#endif
    }

    internal static void Register(DevAssetLabStage s) => Stage = s;
    internal static void Unregister(DevAssetLabStage s) { if (Stage == s) Stage = null; }

    /// <summary>Lab sahnesine gecer (test oturumu gerekir).</summary>
    public static bool Enter(out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (InLab) { reason = "Zaten Asset Lab sahnesindesin."; return false; }
        if (DevInputReplay.IsBusy) { reason = "Girdi kaydı / tekrarı sürüyor."; return false; }
        Scene lab = SceneManager.GetSceneByName(SceneName);
        if (!lab.IsValid()) lab = SceneManager.CreateScene(SceneName);
        SceneManager.SetActiveScene(lab);
        var go = new GameObject("DevAssetLabStage");
        SceneManager.MoveGameObjectToScene(go, lab);
        go.AddComponent<DevAssetLabStage>();
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s != lab && s.isLoaded) SceneManager.UnloadSceneAsync(s);
        }
        if (DevModeRoot.Instance != null) { DevModeRoot.Instance.SetOpen(true); DevModeRoot.Instance.Select<DevAssetLabCategory>(); }
        LastMessage = "Asset Lab sahnesi açıldı.";
        DevEventLog.Add(DevEventLog.Cat.Dev, "Asset Lab sahnesi açıldı (çalışma anında kuruldu; build ayarlarında yok).");
        reason = "";
        return true;
    }

    /// <summary>"Oyuna dön": Hub'i yukler; lab sahnesi ve icindeki her sey kapanir.</summary>
    public static void ReturnToGame()
    {
        DevEventLog.Add(DevEventLog.Cat.Dev, "Asset Lab kapandı: Hub yükleniyor.");
        SceneManager.LoadScene("Hub");
    }

    internal static int FindUniversalRendererIndex()
    {
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return -1;
        var list = urp.rendererDataList;
        for (int i = 0; i < list.Length; i++)
            if (list[i] is UniversalRendererData) return i;
        return -1;
    }
}

/// <summary>Editor bayragiyla Play acilisinda: test oturumu ve kayit yoneticisi hazir olunca lab'a girer.</summary>
public sealed class DevAssetLabBoot : MonoBehaviour
{
    private IEnumerator Start()
    {
        string why = "";
        for (int i = 0; i < 600; i++)
        {
            yield return null;
            if (SaveManager.Instance == null || !SceneManager.GetActiveScene().isLoaded) continue;
            if (DevAssetLab.Enter(out why)) { Destroy(gameObject); yield break; }
        }
        Debug.LogWarning("[DevMode] Asset Lab açılamadı: " + why);
        DevEventLog.Add(DevEventLog.Cat.Sistem, "Asset Lab açılamadı: " + why);
        Destroy(gameObject);
    }
}

/// <summary>
/// Lab sahnesinin icerigi: kamera (Universal renderer, Visual3D + Default katmani), isik, zemin, model pivotu, klip
/// oynatici, malzeme kuresi ve silah takma. Pivot oyundaki gibi 35 derece yatiktir (Iso3DSettings.Tilt): "Oyun açısı"
/// kamerasi (yaw 0, pitch 35, ortografik) sabit bir onizlemedir. Gercek perspektif karsilastirmasi IsoStage kamerasi ile yapilir.
/// </summary>
public sealed class DevAssetLabStage : MonoBehaviour
{
    public readonly DevClipPreview Clip = new DevClipPreview();

    public Camera Cam { get; private set; }
    public Transform Pivot { get; private set; }
    public GameObject Model { get; private set; }
    public Animator ModelAnimator { get; private set; }
    public DevAssetCatalog.ModelItem Current { get; private set; }
    public string RendererNote { get; private set; } = "";
    public string WeaponNote { get; private set; } = "";
    public readonly List<Renderer> Renderers = new List<Renderer>();

    // Kamera (pivot uzayinda yorunge)
    public float Yaw, Pitch = Iso3DSettings.ElevationDeg, Distance = 6f, OrthoSize = 1.6f, TargetHeight = 0.9f;
    public bool Ortho = true;
    public float ModelYaw = 180f;
    public TempoBladeForm Form = TempoBladeForm.Human;
    public int Tier;

    private Transform holder;
    private GameObject weaponMain, weaponOff, ground;
    private readonly List<Behaviour> foreignOff = new List<Behaviour>();
    private float nextForeignScan;
    private MaterialPropertyBlock block;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private void Awake()
    {
        DevAssetLab.Register(this);
        block = new MaterialPropertyBlock();
        int visual = Iso3DLayer.Index;
        int mask = (visual >= 0 ? 1 << visual : 0) | 1; // Visual3D + Default (FeelBurst sprite'lari)

        Pivot = new GameObject("LabPivot").transform;
        Pivot.SetParent(transform, false);
        Pivot.localRotation = Iso3DSettings.Tilt;

        var camGo = new GameObject("LabCamera");
        camGo.transform.SetParent(transform, false);
        camGo.tag = "MainCamera";
        Cam = camGo.AddComponent<Camera>();
        var data = Cam.GetUniversalAdditionalCameraData();
        data.renderType = CameraRenderType.Base;
        data.renderPostProcessing = false;
        int idx = DevAssetLab.FindUniversalRendererIndex();
        if (idx >= 0) { data.SetRenderer(idx); RendererNote = "Universal (3D) renderer #" + idx; }
        else RendererNote = "URP listesinde Universal renderer yok: varsayılan renderer kullanılıyor, 3D modeller çizilmeyebilir (TempoBlade/2.5D/1).";
        Cam.clearFlags = CameraClearFlags.SolidColor;
        Cam.backgroundColor = new Color(0.04f, 0.04f, 0.04f, 1f);
        Cam.cullingMask = mask;
        Cam.nearClipPlane = 0.05f;
        Cam.farClipPlane = 500f;
        camGo.AddComponent<AudioListener>();

        var lightGo = new GameObject("LabLight");
        lightGo.transform.SetParent(transform, false);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(0.82f, 0.80f, 0.95f);
        light.intensity = 1.1f;
        light.shadows = LightShadows.None;
        light.cullingMask = mask;
        lightGo.transform.rotation = Quaternion.Euler(-40f, -30f, 0f) * Iso3DSettings.Tilt; // Iso3DCamera isigiyla ayni

        ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "LabGround";
        Destroy(ground.GetComponent<Collider>());
        ground.transform.SetParent(Pivot, false);
        ground.transform.localScale = new Vector3(0.4f, 1f, 0.4f);
        if (visual >= 0) ground.layer = visual;

        holder = new GameObject("LabModelHolder").transform;
        holder.SetParent(Pivot, false);
        ApplyCamera();
    }

    private void OnDestroy()
    {
        Clip.Dispose();
        foreach (Behaviour b in foreignOff) if (b != null) b.enabled = true;
        foreignOff.Clear();
        DevAssetLab.Unregister(this);
    }

    private void Update()
    {
        Clip.Tick(Time.unscaledDeltaTime);
        if (holder != null) holder.localRotation = Quaternion.Euler(0f, ModelYaw, 0f);
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime >= nextForeignScan)
        {
            nextForeignScan = Time.unscaledTime + 0.5f;
            DisableForeign();
        }
        ApplyCamera();
    }

    /// <summary>Lab disindaki (DontDestroyOnLoad) kameralar ve dinleyiciler lab suresince kapanir; cikista geri acilir.</summary>
    private void DisableForeign()
    {
        Scene mine = gameObject.scene;
        foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            if (c.enabled && c.gameObject.scene != mine) { c.enabled = false; foreignOff.Add(c); }
        foreach (AudioListener l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            if (l.enabled && l.gameObject.scene != mine) { l.enabled = false; foreignOff.Add(l); }
    }

    private void ApplyCamera()
    {
        if (Cam == null) return;
        Pitch = Mathf.Clamp(Pitch, -10f, 89f);
        Distance = Mathf.Clamp(Distance, 0.5f, 60f);
        Quaternion local = Quaternion.Euler(Pitch, Yaw, 0f);
        Vector3 target = Pivot.TransformPoint(new Vector3(0f, TargetHeight, 0f));
        Cam.transform.rotation = Pivot.rotation * local;
        Cam.transform.position = target - Cam.transform.forward * Distance;
        Cam.orthographic = Ortho;
        Cam.orthographicSize = Mathf.Max(0.1f, OrthoSize);
        Cam.fieldOfView = 30f;
        // Panel aciksa goruntu panelin sagina kayar.
        float left = 0f;
        if (DevModeRoot.Open)
        {
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.7f, 2f);
            left = Mathf.Clamp01((150f + 660f) * scale / Mathf.Max(1f, Screen.width));
            if (left > 0.8f) left = 0f;
        }
        Cam.rect = new Rect(left, 0f, 1f - left, 1f);
    }

    /// <summary>"Oyun açısı": oyundaki ortografik goruntu (yaw 0, pitch 35).</summary>
    public void GameView()
    {
        Yaw = 0f;
        Pitch = Iso3DSettings.ElevationDeg;
        Ortho = true;
    }

    // ───────────── model ─────────────

    public void ClearModel()
    {
        Clip.Dispose();
        ClearWeapon();
        if (Model != null) Destroy(Model);
        Model = null;
        ModelAnimator = null;
        Current = null;
        ground.SetActive(true);
        Cam.backgroundColor = new Color(.04f, .04f, .04f);
        Renderers.Clear();
    }

    /// <summary>Prefab'in gorunum kopyasini kurar: davranislar ve fizik cikarilir (Awake calismadan), katman Visual3D.</summary>
    public bool ShowModel(DevAssetCatalog.ModelItem item, out string reason)
    {
        reason = "";
        if (item == null || item.prefab == null) { reason = "Model yok."; return false; }
        ClearModel();
        bool review = item.source != null && item.source.StartsWith("Assets/StudioReview/", StringComparison.Ordinal);
        ground.SetActive(!review);
        Cam.backgroundColor = review ? new Color(.27f, .28f, .32f) : new Color(.04f, .04f, .04f);
        holder.gameObject.SetActive(false); // ornek davranislari uyanmasin
        GameObject inst = Instantiate(item.prefab, holder, false);
        inst.name = item.prefab.name + " (lab)";
        int stripped = DevLabStrip.Strip(inst);
        if (item.entry != null && !item.entry.hero && item.entry.unityScale > 0f && Math.Abs(item.entry.unityScale - 1f) > 1e-4f)
            inst.transform.localScale *= item.entry.unityScale; // manifest unityScale (FBX'e islenmemis)
        Iso3DLayer.ApplyRecursively(inst);
        holder.gameObject.SetActive(true);
        Model = inst;
        Current = item;
        ModelAnimator = inst.GetComponentInChildren<Animator>(true);
        if (ModelAnimator == null && inst.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
            ModelAnimator = inst.AddComponent<Animator>(); // yalniz ornek: generic klip oynatmak icin
        if (ModelAnimator != null) ModelAnimator.applyRootMotion = false;
        // Kahraman agi canli iskelete baglanmak icin Generic gelir: Humanoid klipler onu oynatmaz. Humanoid avatar kurulur.
        string avatarNote = "";
        if (item.kind == DevAssetCatalog.ModelKind.Kahraman || item.kind == DevAssetCatalog.ModelKind.Npc ||
            (item.kind == DevAssetCatalog.ModelKind.Dusman && review))
        {
            Animator anim = ModelAnimator;
            bool okAvatar = DevLabAvatar.Ensure(inst, ref anim, out string avWhy);
            ModelAnimator = anim;
            avatarNote = " · avatar: " + (okAvatar ? "" : "KURULAMADI: ") + avWhy;
        }
        Renderers.AddRange(inst.GetComponentsInChildren<Renderer>(true));
        ApplyModules();
        Frame();
        int added = DevAssetCatalog.AddControllerClips(ModelAnimator, item.name);
        reason = "Gösteriliyor: " + item.name + " · " + Renderers.Count + " çizici · çıkarılan davranış/fizik " + stripped
                 + (added > 0 ? " · Controller'dan " + added + " klip eklendi" : "") + avatarNote;
        return true;
    }

    /// <summary>Malzemeyi kure uzerinde gosterir (asset malzemesi paylasilan olarak atanir; asset degismez).</summary>
    public void ShowMaterial(Material m)
    {
        ClearModel();
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(sphere.GetComponent<Collider>());
        sphere.name = "LabMaterialSphere";
        sphere.transform.SetParent(holder, false);
        sphere.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        sphere.transform.localScale = Vector3.one * 1.2f;
        Iso3DLayer.ApplyRecursively(sphere);
        Renderer r = sphere.GetComponent<Renderer>();
        r.sharedMaterial = m;
        Model = sphere;
        Renderers.Add(r);
        TargetHeight = 0.9f;
        OrthoSize = 1.1f;
        Distance = 5f;
    }

    /// <summary>Kahraman / dusman modullerini (form ve kademe) katalog kuraliyla acar-kapatir (AstralCharacterVisual ile ayni).</summary>
    public void ApplyModules()
    {
        if (Model == null || Current == null || Current.entry == null || Current.entry.modules == null || Current.entry.modules.Count == 0) return;
        foreach (SkinnedMeshRenderer smr in Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            CharacterVisualCatalogSO.Module module = Current.entry.modules.Find(m => m.name == smr.name);
            smr.enabled = module == null || module.Visible(Form, Tier);
        }
    }

    private void Frame()
    {
        if (Model == null) return;
        bool any = false;
        Bounds b = default;
        foreach (Renderer r in Renderers)
        {
            if (r == null) continue;
            Bounds rb = r.bounds;
            // pivot uzayina cevir (yatik pivot): yukseklik modelin kendi ekseninde olculur
            Vector3 c = Pivot.InverseTransformPoint(rb.center);
            var local = new Bounds(c, rb.size);
            if (!any) { b = local; any = true; } else b.Encapsulate(local);
        }
        if (!any) return;
        float h = Mathf.Max(0.2f, b.size.y);
        TargetHeight = b.center.y;
        OrthoSize = Mathf.Max(h, Mathf.Max(b.size.x, b.size.z) / Mathf.Max(0.5f, Cam.aspect)) * 0.65f;
        Distance = Mathf.Max(2f, h * 3.2f);
    }

    // ───────────── malzeme (yalniz ornek) ─────────────

    public bool TintSupported(Renderer r)
    {
        if (r == null) return false;
        foreach (Material m in r.sharedMaterials) if (m != null && (m.HasProperty(BaseColorId) || m.HasProperty(ColorId))) return true;
        return false;
    }

    /// <summary>MaterialPropertyBlock ile renk (ornek uzerinde; asset ve paylasilan malzeme degismez). Beyaz = sifirla.</summary>
    public void SetTint(Renderer r, Color c)
    {
        if (r == null) return;
        if (c == Color.white) { r.SetPropertyBlock(null); return; }
        r.GetPropertyBlock(block);
        block.SetColor(BaseColorId, c);
        block.SetColor(ColorId, c);
        r.SetPropertyBlock(block);
    }

    // ───────────── silah ─────────────

    public void ClearWeapon()
    {
        if (weaponMain != null) Destroy(weaponMain);
        if (weaponOff != null) Destroy(weaponOff);
        weaponMain = weaponOff = null;
        WeaponNote = "";
    }

    /// <summary>Silah gorselini modelin eline takar (HeroWeaponSocket ile ayni soket pozu: katalogdaki olcum ya da yedek olcum).</summary>
    public bool AttachWeapon(DevAssetCatalog.ModelItem w, out string reason)
    {
        reason = "";
        if (w == null || w.weapon == null || w.prefab == null) { reason = "Silah seç."; return false; }
        if (ModelAnimator == null || Model == null) { reason = "Önce bir karakter modeli göster."; return false; }
        Transform handR = ModelAnimator.isHuman ? ModelAnimator.GetBoneTransform(HumanBodyBones.RightHand) : null;
        Transform handL = ModelAnimator.isHuman ? ModelAnimator.GetBoneTransform(HumanBodyBones.LeftHand) : null;
        if (handR == null) handR = FindDeep(Model.transform, "mixamorig:RightHand");
        if (handL == null) handL = FindDeep(Model.transform, "mixamorig:LeftHand");
        if (handR == null) { reason = "Modelde sağ el kemiği yok (Humanoid değil, mixamorig:RightHand bulunamadı)."; return false; }
        Pose right, left;
        string note;
        if (w.weaponCatalog != null && w.weaponCatalog.socketsMeasured)
        {
            right = new Pose(w.weaponCatalog.rightLocalPosition, w.weaponCatalog.rightLocalRotation);
            left = new Pose(w.weaponCatalog.leftLocalPosition, w.weaponCatalog.leftLocalRotation);
            note = "soket: katalog ölçümü";
        }
        else if (HeroWeaponSocket.MeasureSockets(Model.transform, out right, out left, out string n)) note = "soket: çalışma anı ölçümü (" + n + ")";
        else { reason = "Soket ölçülemedi: " + n; return false; }
        ClearWeapon();
        weaponMain = AttachTo(w.weapon.mainPrefab, handR, right);
        if (w.weapon.offPrefab != null && handL != null) weaponOff = AttachTo(w.weapon.offPrefab, handL, left);
        WeaponNote = w.name + " takıldı · " + note + (w.weapon.offPrefab != null && weaponOff == null ? " · sol el yok, ikinci parça takılmadı" : "");
        reason = WeaponNote;
        return true;
    }

    private static GameObject AttachTo(GameObject prefab, Transform hand, Pose local)
    {
        var socket = new GameObject("LabSocket").transform;
        socket.SetParent(hand, false);
        socket.localPosition = local.position;
        socket.localRotation = local.rotation;
        socket.gameObject.SetActive(false);
        GameObject go = Instantiate(prefab, socket, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        DevLabStrip.Strip(go);
        Iso3DLayer.ApplyRecursively(socket.gameObject);
        socket.gameObject.SetActive(true);
        return socket.gameObject;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    /// <summary>Lab'daki VFX konumu: oyun duzleminde pivot (0,0); izlenecek nesne model.</summary>
    public Transform Follow => Model != null ? Model.transform : Pivot;
}

/// <summary>Gorunum kopyasindan davranislari ve fizigi cikarir (yalniz ornek; prefab degismez). RequireComponent sirasina uyar.</summary>
public static class DevLabStrip
{
    public static int Strip(GameObject root)
    {
        var list = new List<Component>();
        list.AddRange(root.GetComponentsInChildren<MonoBehaviour>(true));
        list.AddRange(root.GetComponentsInChildren<Collider>(true));
        list.AddRange(root.GetComponentsInChildren<Collider2D>(true));
        list.AddRange(root.GetComponentsInChildren<Joint>(true));
        list.AddRange(root.GetComponentsInChildren<Joint2D>(true));
        list.AddRange(root.GetComponentsInChildren<Rigidbody>(true));
        list.AddRange(root.GetComponentsInChildren<Rigidbody2D>(true));
        list.AddRange(root.GetComponentsInChildren<AudioSource>(true));
        list.RemoveAll(c => c == null);
        int removed = 0;
        for (int pass = 0; pass < 10 && list.Count > 0; pass++)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Component c = list[i];
                if (c == null) { list.RemoveAt(i); continue; }
                if (RequiredByOther(c, list)) continue;
                Object.DestroyImmediate(c);
                list.RemoveAt(i);
                removed++;
            }
        }
        return removed;
    }

    private static bool RequiredByOther(Component c, List<Component> remaining)
    {
        Type t = c.GetType();
        foreach (Component o in remaining)
        {
            if (o == null || o == c || o.gameObject != c.gameObject) continue;
            foreach (object a in o.GetType().GetCustomAttributes(typeof(RequireComponent), true))
            {
                var rc = (RequireComponent)a;
                if ((rc.m_Type0 != null && rc.m_Type0.IsAssignableFrom(t)) || (rc.m_Type1 != null && rc.m_Type1.IsAssignableFrom(t))
                    || (rc.m_Type2 != null && rc.m_Type2.IsAssignableFrom(t))) return true;
            }
        }
        return false;
    }
}
#endif
