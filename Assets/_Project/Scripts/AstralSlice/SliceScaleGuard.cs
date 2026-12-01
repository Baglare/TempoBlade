using UnityEngine;

/// <summary>
/// Yalniz GORSEL: dusman koku ile egik/donuk Iso3DVisual arasina, donusu kimlik olan bir ara kok koyar ve kok olceginin
/// tersini ORADA uygular. Kok olcegi esit degilken (kademe gecisinde aynali x sifira yaklasir) ters olcek donuk cocukta
/// uygulanirsa model egilir; burada eksenler hizali oldugu icin tam sadelesir ve aynalama isareti de yok olur.
/// Kok, collider, Rigidbody2D, nisan ve menzil okunmaz/yazilmaz (yalniz kok olcegi OKUNUR). Kapi kapaninca agac eski haline doner.
/// </summary>
[DefaultExecutionOrder(-200)] // Iso3DVisual.LateUpdate'ten ONCE: o, ust olcegi burada duzeltilmis gorur
[DisallowMultipleComponent]
public class SliceScaleGuard : MonoBehaviour
{
    /// <summary>Yalniz test: eski hatayi kasten uretmek icin kapatilir. Oyunda hep aciktir.</summary>
    public static bool Allowed = true;
    /// <summary>Bunun altinda ters olcek hesaplanmaz, son gecerli deger korunur (sayisal tasma olmasin).</summary>
    private const float MinScale = 1e-3f;

    private Transform visual, guard;
    private int siblingIndex;
    private Vector3 inverse = Vector3.one;

    private bool detached;

    /// <summary>
    /// Olcum: kok olceginin bir ekseni sifir oldugu icin gorselin kokten AYRILDIGI kare sayisi. Sifir olcegin tersi yoktur ve
    /// son degeri korumak modeli bozar; sola donuk dusman -1'den +1'e gecerken 60 fps'te tam 0'dan gecer. Ayrilma yalniz
    /// LateUpdate'ten sonraki Update'in basina kadar surer: oyun kodu (Update, olum, hasar) gorseli yine dusmanin altinda bulur.
    /// </summary>
    public int HeldFrames { get; private set; }
    public bool Wrapped => guard != null;
    /// <summary>Kurulamadiysa nedeni (bos = sorun yok).</summary>
    public string Refused { get; private set; } = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Allowed = true;

    public static void Attach(EnemyBase enemy)
    {
        if (enemy != null && enemy.GetComponent<SliceScaleGuard>() == null) enemy.gameObject.AddComponent<SliceScaleGuard>();
    }

    private void Update()
    {
        if (detached) Reattach();
    }

    // Dusman tam ayrik karede KAPATILIR ya da yok edilirse gorsel sahnede sahipsiz gorunmesin. Acma/kapatma sirasinda ust
    // degistirmek Unity'de yasaktir: burada yalniz gizlenir, yeniden acilinca Update/LateUpdate geri baglar ve Reattach gosterir.
    private void OnDisable()
    {
        if (detached && guard != null) guard.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (detached && guard != null) Destroy(guard.gameObject);
    }

    private void Reattach()
    {
        detached = false;
        if (guard == null) return;
        guard.SetParent(transform, false);
        guard.localPosition = Vector3.zero;
        guard.localRotation = Quaternion.identity;
        guard.SetSiblingIndex(siblingIndex);
        guard.localScale = inverse;
        if (!guard.gameObject.activeSelf) guard.gameObject.SetActive(true); // ayrikken kapatilmisti
    }

    private void LateUpdate()
    {
        if (detached) Reattach(); // Update'i atlanan karede de once geri bagla
        bool wanted = AstralSlice.Active && Allowed;
        if (wanted && guard == null && Refused.Length == 0) Wrap();
        else if (!wanted && guard != null) Unwrap();
        if (guard != null) Apply();
    }

    private void Wrap()
    {
        Iso3DVisual iso = GetComponentInChildren<Iso3DVisual>(true);
        if (iso == null) Refused = "Iso3DVisual yok";
        else if (iso.transform.parent != transform) Refused = "Iso3DVisual dogrudan cocuk degil";
        else if (iso.gameplayTarget != transform) Refused = "gameplayTarget dusman koku degil";
        else if (GetComponent<Animator>() != null) Refused = "kokte Animator var (klip yollari kopabilir)";
        else if (Quaternion.Angle(transform.rotation, Quaternion.identity) > 0.1f) Refused = "kok donuk";
        if (Refused.Length > 0)
        {
            Debug.LogWarning("[AstralSlice] Olcek korumasi kurulmadi (" + name + "): " + Refused, this);
            return;
        }
        visual = iso.transform;
        siblingIndex = visual.GetSiblingIndex();
        guard = new GameObject("SliceScaleGuard") { layer = visual.gameObject.layer }.transform;
        guard.SetParent(transform, false);
        guard.SetSiblingIndex(siblingIndex);
        visual.SetParent(guard, false); // yerel degerler korunur; dunya konumunu ve donusunu Iso3DVisual bu karede yazar
    }

    private void Unwrap()
    {
        if (visual != null)
        {
            visual.SetParent(transform, false);
            visual.SetSiblingIndex(siblingIndex);
        }
        if (guard != null) Destroy(guard.gameObject);
        guard = visual = null;
    }

    private void Apply()
    {
        Vector3 s = transform.lossyScale; // kok donuk degil: eksen basina kesin
        bool held = false;
        inverse = new Vector3(Invert(s.x, inverse.x, ref held), Invert(s.y, inverse.y, ref held), Invert(s.z, inverse.z, ref held));
        if (held)
        {
            HeldFrames++;
            detached = true;
            guard.SetParent(null, false);
            guard.SetPositionAndRotation(transform.position, Quaternion.identity);
            guard.localScale = Vector3.one;
            return;
        }
        guard.localScale = inverse;
    }

    private static float Invert(float value, float last, ref bool held)
    {
        if (Mathf.Abs(value) >= MinScale && !float.IsNaN(value) && !float.IsInfinity(value)) return 1f / value;
        held = true;
        return last;
    }
}
