using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kahramanin el soketleri ve takili silah gorseli (Asset Studio, SOZLESMELER.md bolum 3 ve 5).
///
/// - Sag/sol el kemiginin (Animator.GetBoneTransform) altina "WeaponSocket_R" / "WeaponSocket_L" kurar. Yerel poz
///   WeaponVisualCatalogSO'dadir (koprü Hero.fbx'ten olcer). Katalog olculmemisse soket ilk kurulusta canli
///   hiyerarsiden (Animator ilk kez pozlamadan once) ayni kuralla olculur. Kural anatomik cekic tutusudur: kabza
///   avucu capraz gecer, bicak isaret parmagi tarafindan cikar (MeasureSockets; sabitler GripAlongPalm,
///   GripPalmOffset, GripDiagonalDegrees). Eski Hero_Sword soket tanimina girmez.
/// - Oyuncunun mevcut silahini izler (PlayerCombat.currentWeapon; olay olmadigi icin referans karsilastirmali hafif
///   yoklama, oynanis koduna dokunmaz). Katalogda karsilik varsa prefab(lar)i takar ve eski Hero_Sword'un YALNIZ
///   MeshRenderer.enabled'ini kapatir (nesne acik kalir: BladeBase/BladeTip onun cocuklaridir ve BladeSweep onlari
///   kullanir). Karsilik yoksa eski kilic geri acilir.
/// - Takilan renderer'lari ModelHitFlash (vurus parlamasi) ve TempoEmissionDriver (kademe rengi) onbelleklerine bildirir.
/// - CurrentAnimationKey: takili bireysel silahin klip anahtari (HeroAnimatorDriver attackId olarak gecer).
/// Yalniz gorunum; hasar yetkisi prosedurel yaydadir. Kahraman modeli/Animator yoksa sessizce bir sey yapmaz.
/// </summary>
[DisallowMultipleComponent]
public class HeroWeaponSocket : MonoBehaviour
{
    public const string RightSocketName = "WeaponSocket_R";
    public const string LeftSocketName = "WeaponSocket_L";
    public const string LegacySwordName = "Hero_Sword";

    // Sozlesme bolum 3, anatomik cekic tutusu. Bu uc sayi SOZLESMELER.md'de ve Blender tarafinda
    // (Tools/AssetStudio/blender/tb_rig.py: GRIP_ALONG_PALM, GRIP_PALM_OFFSET, GRIP_DIAGONAL_DEG) BIREBIR aynidir.
    // Birini degistiren ucunu de degistirir; yoksa klipteki el ile oyundaki silah ayrisir.

    /// <summary>Soket kokeni: Hand + GripAlongPalm * |Middle1 - Hand| * e1 (bilekten parmak koklerine oran).</summary>
    public const float GripAlongPalm = 0.72f;

    /// <summary>Soket kokeni: ... + GripPalmOffset (model metresi) * n (avuc icine dogru).</summary>
    public const float GripPalmOffset = 0.024f;

    /// <summary>Kabzanin avuctaki capraz acisi (derece): z = cos(a) e2 + sin(a) e1.</summary>
    public const float GripDiagonalDegrees = 25f;

    public Animator animator;
    public PlayerCombat combat;

    [Tooltip("Acik: katalogda karsiligi olan silahta eski Hero_Sword gizlenir.")]
    public bool hideLegacySword = true;

    /// <summary>Takili gorsel degisti (yeni prefab, ya da eski kilica donus).</summary>
    public event Action<HeroWeaponSocket> OnVisualChanged;

    private Transform socketR, socketL;
    private GameObject mainInstance, offInstance;
    private WeaponVisual mainVisual, offVisual;
    private WeaponVisualCatalogSO.Entry activeEntry;
    private WeaponSO shownWeapon;
    private bool shownOnce;
    private WeaponVisualCatalogSO shownCatalog; // dilim acilip kapaninca katalog degisir
    private Renderer[] legacyRenderers;
    private bool[] legacyEnabled;
    private bool runtimeMeasured;
    private Pose runtimeRight, runtimeLeft;
    private readonly List<WeaponVisual> visuals = new List<WeaponVisual>(2);
    private readonly List<Renderer> rendererBuffer = new List<Renderer>(16);

    /// <summary>Takili bireysel silahin klip anahtari; eski kilicta ya da anahtarsiz giriste null.</summary>
    public string CurrentAnimationKey
    {
        get
        {
            if (activeEntry == null || mainInstance == null) return null;
            return string.IsNullOrEmpty(activeEntry.animationKey) ? null : activeEntry.animationKey;
        }
    }

    /// <summary>Takili silah gorselleri (0-2 adet: main, off). Eski kilicta bos.</summary>
    public IReadOnlyList<WeaponVisual> ActiveVisuals => visuals;

    public WeaponVisualCatalogSO.Entry ActiveEntry => mainInstance != null ? activeEntry : null;

    /// <summary>
    /// Asset Studio klipleri soket tutusuna (cekic tutusu) gore cozulur; eski Hero_Sword el kemigine baska hizada baglidir
    /// ve bu kliplerde bicagi yanlis yone bakar. Eski kilic gorunurken (takili Asset Studio gorseli yokken) boyle bir
    /// klip oynatilmamali: true donerse surucu varsayilan sete duser. Katalog yoksa hicbir klip engellenmez.
    /// </summary>
    public bool BlocksClip(AnimationClip clip)
    {
        if (clip == null || mainInstance != null) return false;
        WeaponVisualCatalogSO catalog = WeaponVisualCatalogSO.Instance;
        return catalog != null && catalog.IsStudioClip(clip);
    }

    public Transform RightSocket => socketR;
    public Transform LeftSocket => socketL;

    // ------------------------------------------------------------------ kurulum

    /// <summary>HeroAnimatorDriver'in nesnesine (Visual3D) soket bileseni ve kirilma surucusu ekler; varsa olani dondurur.</summary>
    public static HeroWeaponSocket EnsureFor(HeroAnimatorDriver driver)
    {
        if (driver == null) return null;
        HeroWeaponSocket socket = EnsureOn(driver.gameObject);
        if (socket.animator == null) socket.animator = driver.animator;
        if (socket.combat == null) socket.combat = driver.combat;
        return socket;
    }

    /// <summary>Animator'u olan herhangi bir kahraman modeli icin (combat bos olabilir: yalniz soket kurulur).</summary>
    public static HeroWeaponSocket EnsureFor(Animator heroAnimator, PlayerCombat playerCombat = null)
    {
        if (heroAnimator == null) return null;
        HeroWeaponSocket socket = EnsureOn(heroAnimator.gameObject);
        if (socket.animator == null) socket.animator = heroAnimator;
        if (socket.combat == null) socket.combat = playerCombat;
        return socket;
    }

    private static HeroWeaponSocket EnsureOn(GameObject host)
    {
        HeroWeaponSocket socket = host.GetComponent<HeroWeaponSocket>();
        if (socket == null) socket = host.AddComponent<HeroWeaponSocket>();
        if (host.GetComponent<WeaponFractureDriver>() == null) host.AddComponent<WeaponFractureDriver>();
        return socket;
    }

    private void Start()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (combat == null) combat = transform.root.GetComponentInChildren<PlayerCombat>(true);
        // Animator ilk pozu yazmadan once: olculmemis katalog icin canli dinlenme pozundan olc.
        MeasureRuntimeFallback();
    }

    private void LateUpdate()
    {
        if (combat == null) return;
        WeaponSO weapon = combat.currentWeapon;
        if (shownOnce && weapon == shownWeapon && shownCatalog == WeaponVisualCatalogSO.Instance) return;
        Refresh(weapon);
    }

    /// <summary>Gorseli simdiki silaha gore yeniden kurar (katalog degistiyse elle de cagrilabilir).</summary>
    public void Refresh(WeaponSO weapon)
    {
        shownOnce = true;
        shownWeapon = weapon;
        WeaponVisualCatalogSO catalog = WeaponVisualCatalogSO.Instance;
        shownCatalog = catalog;
        WeaponVisualCatalogSO.Entry entry = catalog != null ? catalog.Find(weapon) : null;

        // Ayni gorsel (or. ayni turun iki silahi ayni tur varsayilanini kullaniyor): yeniden takma.
        if (entry != null && entry == activeEntry && mainInstance != null) return;

        DetachInstances();
        activeEntry = null;

        if (entry != null && entry.mainPrefab != null && EnsureSockets(catalog))
        {
            activeEntry = entry;
            mainInstance = Attach(entry.mainPrefab, socketR, out mainVisual);
            if (entry.offPrefab != null && socketL != null)
                offInstance = Attach(entry.offPrefab, socketL, out offVisual);
            if (mainVisual != null) visuals.Add(mainVisual);
            if (offVisual != null) visuals.Add(offVisual);
            SetLegacyVisible(!hideLegacySword);
        }
        else
        {
            SetLegacyVisible(true);
        }

        NotifyCaches();
        OnVisualChanged?.Invoke(this);
    }

    private GameObject Attach(GameObject prefab, Transform socket, out WeaponVisual visual)
    {
        GameObject go = Instantiate(prefab, socket, false);
        go.name = prefab.name;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        Iso3DLayer.ApplyRecursively(go);
        visual = go.GetComponent<WeaponVisual>();
        if (visual == null)
        {
            visual = go.AddComponent<WeaponVisual>();
            visual.AutoFill();
        }
        return go;
    }

    private void DetachInstances()
    {
        visuals.Clear();
        if (mainInstance != null) Destroy(mainInstance);
        if (offInstance != null) Destroy(offInstance);
        mainInstance = offInstance = null;
        mainVisual = offVisual = null;
    }

    /// <summary>Takilan renderer'lari vurus parlamasi ve tempo rengi onbelleklerine bildirir.</summary>
    private void NotifyCaches()
    {
        rendererBuffer.Clear();
        for (int i = 0; i < visuals.Count; i++)
        {
            WeaponVisual v = visuals[i];
            if (v == null || v.renderers == null) continue;
            for (int k = 0; k < v.renderers.Length; k++)
                if (v.renderers[k] != null) rendererBuffer.Add(v.renderers[k]);
        }

        ModelHitFlash flash = GetComponentInParent<ModelHitFlash>();
        if (flash != null) flash.InvalidateRenderers();
        TempoEmissionDriver emission = GetComponentInParent<TempoEmissionDriver>();
        if (emission != null) emission.SetExtraRenderers(rendererBuffer.ToArray());
    }

    private void SetLegacyVisible(bool visible)
    {
        if (legacyRenderers == null)
        {
            Transform sword = FindDeep(animator != null ? animator.transform : transform, LegacySwordName);
            legacyRenderers = sword != null ? sword.GetComponents<MeshRenderer>() : new MeshRenderer[0];
            legacyEnabled = new bool[legacyRenderers.Length];
            for (int i = 0; i < legacyRenderers.Length; i++) legacyEnabled[i] = legacyRenderers[i] != null && legacyRenderers[i].enabled;
        }

        for (int i = 0; i < legacyRenderers.Length; i++)
        {
            Renderer r = legacyRenderers[i];
            if (r == null) continue;
            r.enabled = visible && legacyEnabled[i];
        }
    }

    // ------------------------------------------------------------------ soketler

    private bool EnsureSockets(WeaponVisualCatalogSO catalog)
    {
        if (socketR != null) return true;
        Transform handR = Bone(HumanBodyBones.RightHand, "mixamorig:RightHand");
        if (handR == null) return false;
        Transform handL = Bone(HumanBodyBones.LeftHand, "mixamorig:LeftHand");

        Pose right, left;
        if (catalog != null && catalog.socketsMeasured)
        {
            right = new Pose(catalog.rightLocalPosition, catalog.rightLocalRotation);
            left = new Pose(catalog.leftLocalPosition, catalog.leftLocalRotation);
        }
        else
        {
            if (!runtimeMeasured) MeasureRuntimeFallback();
            right = runtimeRight;
            left = runtimeLeft;
        }

        socketR = GetOrCreateSocket(handR, RightSocketName, right);
        if (handL != null) socketL = GetOrCreateSocket(handL, LeftSocketName, left);
        return socketR != null;
    }

    private static Transform GetOrCreateSocket(Transform hand, string socketName, Pose local)
    {
        Transform t = hand.Find(socketName);
        if (t == null)
        {
            var go = new GameObject(socketName);
            go.layer = hand.gameObject.layer;
            t = go.transform;
            t.SetParent(hand, false);
        }
        t.localPosition = local.position;
        t.localRotation = local.rotation;
        t.localScale = Vector3.one;
        return t;
    }

    private void MeasureRuntimeFallback()
    {
        if (runtimeMeasured) return;
        WeaponVisualCatalogSO catalog = WeaponVisualCatalogSO.Instance;
        if (catalog != null && catalog.socketsMeasured) return;
        Transform root = animator != null ? animator.transform : transform;
        if (MeasureSockets(root, out runtimeRight, out runtimeLeft, out _))
        {
            runtimeMeasured = true;
        }
        else
        {
            runtimeRight = new Pose(Vector3.zero, Quaternion.identity);
            runtimeLeft = runtimeRight;
            runtimeMeasured = true;
        }
    }

    private Transform Bone(HumanBodyBones bone, string fallbackName)
    {
        if (animator != null && animator.isHuman)
        {
            Transform t = animator.GetBoneTransform(bone);
            if (t != null) return t;
        }
        return FindDeep(animator != null ? animator.transform : transform, fallbackName);
    }

    // ------------------------------------------------------------------ olcum (koprü de kullanir)

    /// <summary>
    /// Sozlesme bolum 3: kahraman modelinin (Hero.fbx hiyerarsisi, DINLENME pozunda) iki soketini el kemigine gore yerel
    /// poz olarak olcer. Anatomik cekic tutusu; yalniz iskeletin fiziksel noktalarindan kurulur (Hero_Sword tanima girmez):
    ///   v1 = Middle1 - Hand (parmak yonu), v2 = Index1 - Pinky1 (eklem hatti)
    ///   n  = v1 ve v2'ye dik birim vektor, dot(n, Hips - Hand) &gt; 0 (avuc govdeye bakar)
    ///   e1 = v1'in avuc duzlemindeki birim yonu; e2 = +-cross(n, e1), dot(e2, v2) &gt; 0 (isaret parmagi tarafi)
    ///   z  = cos(GripDiagonalDegrees) e2 + sin(GripDiagonalDegrees) e1   (bicak isaret parmagi tarafindan cikar)
    ///   x  = e1'in z'ye diklestirilmisi (keskin kenar yumrugun vurus yonunde); y = cross(z, x)
    ///   koken = Hand + GripAlongPalm |v1| e1 + GripPalmOffset n
    /// Butun isaretler ic carpim kosuluyla sabitlendigi icin tanim sol/sag el koordinat sisteminden bagimsizdir
    /// (Blender tarafi: tb_rig.calibrate_sockets, ayni sabitler).
    /// Sol soket: sag soketin karakterin orta duzlemine (model kokunun yerel x = 0 duzlemi) gore aynasi.
    /// Nokta ve iki yon aynalanir, y yeniden hesaplanir. Olculemezse false.
    /// Kemikler once Animator.GetBoneTransform ile (Humanoid), bulunamazsa mixamorig adlariyla aranir.
    /// </summary>
    public static bool MeasureSockets(Transform modelRoot, out Pose rightLocal, out Pose leftLocal, out string note)
    {
        rightLocal = leftLocal = new Pose(Vector3.zero, Quaternion.identity);
        note = "";
        if (modelRoot == null) { note = "model yok"; return false; }

        Animator anim = modelRoot.GetComponentInChildren<Animator>(true);
        Transform handR = MeasureBone(anim, modelRoot, HumanBodyBones.RightHand, "mixamorig:RightHand");
        Transform handL = MeasureBone(anim, modelRoot, HumanBodyBones.LeftHand, "mixamorig:LeftHand");
        Transform middle = MeasureBone(anim, modelRoot, HumanBodyBones.RightMiddleProximal, "mixamorig:RightHandMiddle1");
        Transform index = MeasureBone(anim, modelRoot, HumanBodyBones.RightIndexProximal, "mixamorig:RightHandIndex1");
        Transform little = MeasureBone(anim, modelRoot, HumanBodyBones.RightLittleProximal, "mixamorig:RightHandPinky1");
        Transform hips = MeasureBone(anim, modelRoot, HumanBodyBones.Hips, "mixamorig:Hips");
        if (handR == null || middle == null || index == null || little == null || hips == null)
        {
            note = "el kemikleri eksik (RightHand, Middle1, Index1, Pinky1, Hips gerekli)";
            return false;
        }

        Vector3 hand = handR.position;
        Vector3 v1 = middle.position - hand;
        Vector3 v2 = index.position - little.position;
        Vector3 n = Vector3.Cross(v1, v2);
        if (v1.sqrMagnitude < 1e-10f || n.sqrMagnitude < 1e-14f) { note = "parmak kokleri ayni dogru uzerinde; el cercevesi kurulamadi"; return false; }
        n.Normalize();
        if (Vector3.Dot(n, hips.position - hand) < 0f) n = -n;

        Vector3 e1 = Vector3.ProjectOnPlane(v1, n).normalized;
        Vector3 e2 = Vector3.Cross(n, e1).normalized;
        if (Vector3.Dot(e2, v2) < 0f) e2 = -e2;

        float a = GripDiagonalDegrees * Mathf.Deg2Rad;
        Vector3 z = (Mathf.Cos(a) * e2 + Mathf.Sin(a) * e1).normalized;
        Vector3 x = Vector3.ProjectOnPlane(e1, z).normalized;
        if (x.sqrMagnitude < 1e-6f) { note = "kenar ekseni bulunamadi"; return false; }

        // GripPalmOffset model metresidir; model olceklenmisse (Visual3D) dunya uzakligi da olceklenir.
        Vector3 ls = modelRoot.lossyScale;
        float unit = (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f;
        if (unit < 1e-6f) unit = 1f;

        Vector3 origin = hand + e1 * (GripAlongPalm * v1.magnitude) + n * (GripPalmOffset * unit);
        Quaternion worldRot = Quaternion.LookRotation(z, Vector3.Cross(z, x));
        rightLocal = new Pose(handR.InverseTransformPoint(origin), Quaternion.Inverse(handR.rotation) * worldRot);
        note = $"anatomik cekic tutusu: oran {GripAlongPalm:F2}, avuc {GripPalmOffset * 1000f:F0} mm, capraz {GripDiagonalDegrees:F0} derece; " +
               $"|Hand-Middle1| {v1.magnitude / unit:F4} m; kemikler {(anim != null && anim.isHuman ? "Humanoid" : "ad")} ile bulundu";

        if (handL == null) { note += "; sol el yok"; return true; }

        // Orta duzlem: model kokunun yerel x = 0 duzlemi (Blender'da dunya x = 0).
        Vector3 planePoint = modelRoot.position;
        Vector3 pn = modelRoot.right;

        Vector3 mOrigin = origin - 2f * Vector3.Dot(origin - planePoint, pn) * pn;
        Vector3 mz = z - 2f * Vector3.Dot(z, pn) * pn;
        Vector3 mx = x - 2f * Vector3.Dot(x, pn) * pn;
        mx = Vector3.ProjectOnPlane(mx, mz).normalized;
        Quaternion mRot = Quaternion.LookRotation(mz, Vector3.Cross(mz, mx));
        leftLocal = new Pose(handL.InverseTransformPoint(mOrigin), Quaternion.Inverse(handL.rotation) * mRot);
        return true;
    }

    private static Transform MeasureBone(Animator anim, Transform modelRoot, HumanBodyBones bone, string fallbackName)
    {
        if (anim != null && anim.isHuman)
        {
            Transform t = anim.GetBoneTransform(bone);
            if (t != null) return t;
        }
        return FindDeep(modelRoot, fallbackName);
    }

    public static Transform FindDeep(Transform root, string childName)
    {
        if (root == null) return null;
        if (root.name == childName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDeep(root.GetChild(i), childName);
            if (found != null) return found;
        }
        return null;
    }
}
