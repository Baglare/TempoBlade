using UnityEngine;
using TMPro;

/// <summary>
/// Yuzen yazi: hasar sayisi (Setup(int)) ya da duyuru servisinin yazisi/isareti (SetupCallout, yalniz CombatCallout).
/// Sayilar eski davranisla (prefab fontu, buyuyup kuculen sicrama) cikar; duyurular oyunun fontunda, sabit boyda, kisa
/// bir yukselisle cikar ve sonunda soner. Havuzludur (DamagePopupManager).
/// </summary>
public class DamagePopup : MonoBehaviour, IRuntimePoolable
{
    private TextMeshPro textMesh;
    private float disappearTimer;
    private Color textColor;
    private Vector3 moveVector;
    private DamagePopupManager owner;

    // Duyuru kipi (SetupCallout): sabit boy, yumusak yukselis, sonda solma.
    private bool calm;
    private float life;
    private float age;

    // Prefab'in kendi fontu: havuzdan sayi icin geri alinan nesne duyurunun fontunu tasimasin.
    private TMP_FontAsset defaultFont;
    private Material defaultMaterial;
    private FontStyles defaultStyle;
    private float defaultSpacing;

    private const float DISAPPEAR_TIMER_MAX = 1f;

    /// <summary>Duyuru kipindeyse ve henuz solmaya baslamadiysa true (butce yuvasi doludur).</summary>
    public bool IsCallout => calm;

    private void Awake()
    {
        CacheDefaults();
    }

    private void CacheDefaults()
    {
        if (textMesh != null) return;
        textMesh = GetComponent<TextMeshPro>();
        if (textMesh == null) return;
        defaultFont = textMesh.font;
        defaultMaterial = textMesh.fontSharedMaterial;
        defaultStyle = textMesh.fontStyle;
        defaultSpacing = textMesh.characterSpacing;
    }

    public void SetOwner(DamagePopupManager popupOwner)
    {
        owner = popupOwner;
    }

    public void OnSpawnedFromPool()
    {
        CacheDefaults();
    }

    public void OnReturnedToPool()
    {
        owner = null;
        calm = false;
    }

    private void RestoreDefaultLook()
    {
        calm = false;
        if (defaultFont != null && textMesh.font != defaultFont)
        {
            textMesh.font = defaultFont;
            if (defaultMaterial != null) textMesh.fontSharedMaterial = defaultMaterial;
        }
        textMesh.fontStyle = defaultStyle;
        textMesh.characterSpacing = defaultSpacing;
    }

    public void Setup(int damageAmount, bool isCriticalHit)
    {
        RestoreDefaultLook();
        textMesh.SetText(damageAmount.ToString());
        transform.localScale = Vector3.one;

        if (!isCriticalHit)
        {
            textMesh.fontSize = 4;
            textColor = new Color(1f, 1f, 1f, 1f);
        }
        else
        {
            textMesh.fontSize = 6;
            textColor = new Color(1f, 0.2f, 0.2f, 1f);
        }

        textMesh.color = textColor;
        disappearTimer = DISAPPEAR_TIMER_MAX;

        // Yukari dogru firlatma hareketi
        moveVector = new Vector3(0.5f, 1f) * 5f;
    }

    /// <summary>Sayi gibi davranan yazi (oyuncunun aldigi hasar "-12", iyilesme "+5"): eski sicrama.</summary>
    public void Setup(string text, Color color, float size = 5f)
    {
        RestoreDefaultLook();
        textMesh.SetText(text);
        transform.localScale = Vector3.one;
        textMesh.fontSize = size;
        textColor = color;
        textMesh.color = textColor;

        disappearTimer = DISAPPEAR_TIMER_MAX;
        moveVector = new Vector3(0f, 1f) * 4f;
    }

    /// <summary>
    /// Duyuru yazisi ya da isareti (CombatCallout). font null ise prefab fontu kalir. seconds: gorunur kalma suresi
    /// (son ~%35'inde soner), rise: toplam yukselis (birim).
    /// </summary>
    public void SetupCallout(string text, Color color, float size, TMP_FontAsset font, float seconds, float rise, float spacing)
    {
        RestoreDefaultLook();
        if (font != null && textMesh.font != font) textMesh.font = font;
        textMesh.fontStyle = FontStyles.Normal; // metin yazildigi gibi (Turkce buyuk I sorunu olmasin)
        textMesh.characterSpacing = spacing;
        textMesh.SetText(text);
        textMesh.fontSize = size;
        transform.localScale = Vector3.one;
        textColor = color;
        textMesh.color = textColor;

        calm = true;
        life = Mathf.Max(0.1f, seconds);
        age = 0f;
        // Ustel yavaslayan yukselis: hiz * (1/8) toplam yol verir (Update'teki surtunme 8/sn).
        moveVector = new Vector3(0f, Mathf.Max(0f, rise) * 8f, 0f);
    }

    /// <summary>Gorunusu bozmadan metni degistirir (dilimde "x2" birlesmesi).</summary>
    public void Relabel(string text)
    {
        if (textMesh == null) return;
        textMesh.SetText(text);
        if (calm) age = Mathf.Min(age, life * 0.4f); // yeniden okunacak kadar kalir
        else disappearTimer = DISAPPEAR_TIMER_MAX;
    }

    /// <summary>Butceden dusurulen yazi: hemen solarak kapanir.</summary>
    public void Dismiss()
    {
        if (calm) age = Mathf.Max(age, life - 0.12f);
        else disappearTimer = Mathf.Min(disappearTimer, 0f);
    }

    private void Update()
    {
        // Duyurular duraklama/yavas cekimden etkilenmez: anin kendisi orada donarken yazi okunur kalir.
        if (calm)
        {
            float dt = Time.unscaledDeltaTime;
            age += dt;
            transform.position += moveVector * dt;
            moveVector -= moveVector * Mathf.Min(1f, 8f * dt);
            float fadeStart = life * 0.65f;
            float a = age <= fadeStart ? 1f : 1f - Mathf.Clamp01((age - fadeStart) / Mathf.Max(0.01f, life - fadeStart));
            textMesh.color = new Color(textColor.r, textColor.g, textColor.b, textColor.a * a);
            if (age >= life) Finish();
            return;
        }

        transform.position += moveVector * Time.deltaTime;
        moveVector -= moveVector * 8f * Time.deltaTime;

        if (disappearTimer > DISAPPEAR_TIMER_MAX * 0.5f)
            transform.localScale += Vector3.one * Time.deltaTime; // ilk yari: buyume
        else
            transform.localScale -= Vector3.one * Time.deltaTime; // ikinci yari: kuculme

        disappearTimer -= Time.deltaTime;
        if (disappearTimer < 0)
        {
            textColor.a -= 3f * Time.deltaTime;
            textMesh.color = textColor;
            if (textColor.a < 0) Finish();
        }
    }

    private void Finish()
    {
        calm = false;
        if (owner != null)
            owner.Recycle(this);
        else
            Destroy(gameObject);
    }
}
