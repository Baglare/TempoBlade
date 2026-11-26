using TMPro;
using UnityEngine;

/// <summary>
/// Stil panosundaki "TEMPOBLADE" basligi: renk kaymali (mor sola, cyan saga) cift golge ve ara ara kisa glitch.
/// Golgeler basligin kopyasi olan iki TMP metnidir (basligin arkasinda). Glitch aninda golgeler sicrar,
/// ana yazi yatay kayar ve bir an cyan'a doner. Zaman olceginden bagimsizdir.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public class TempoGlitchTitle : MonoBehaviour
{
    [Tooltip("Renk kaymasinin bekleme halindeki mesafesi (px).")]
    public float splitOffset = 3f;
    [Tooltip("Iki glitch arasindaki rastgele bekleme (sn).")]
    public Vector2 glitchInterval = new Vector2(3.5f, 8f);
    public float glitchDuration = 0.12f;
    [Tooltip("Glitch anindaki en buyuk yatay sicrama (px).")]
    public float glitchJitter = 3f;

    private TMP_Text main;
    private TMP_Text violetGhost;
    private TMP_Text cyanGhost;
    private Vector2 basePos;
    private float nextGlitch;
    private float glitchUntil;
    private Color baseColor;

    public static TempoGlitchTitle Apply(TMP_Text text)
    {
        if (text == null) return null;
        var title = text.GetComponent<TempoGlitchTitle>();
        if (title == null) title = text.gameObject.AddComponent<TempoGlitchTitle>();
        return title;
    }

    private void Start()
    {
        main = GetComponent<TMP_Text>();
        TempoUITheme.StyleText(main, TempoUITheme.FontRole.Display, TempoUITheme.TextBright);
        baseColor = main.color;
        basePos = main.rectTransform.anchoredPosition;
        violetGhost = CreateGhost("GlitchViolet", TempoUITheme.WithAlpha(TempoUITheme.Violet, 0.9f));
        cyanGhost = CreateGhost("GlitchCyan", TempoUITheme.WithAlpha(TempoUITheme.Cyan, 0.9f));
        ScheduleNext();
    }

    private TMP_Text CreateGhost(string name, Color color)
    {
        // Golge basligin birebir kopyasidir (font, punto, aralik, kenar boslugu, olcek ayni); ayri kurulan metin
        // harf araliklarini tutturamiyor ve harfler giderek kayiyordu. Kopyadaki bu bilesen calismadan kaldirilir.
        enabled = false;
        var clone = Instantiate(main.gameObject, main.transform.parent);
        enabled = true;
        clone.name = $"{main.name} {name}";
        var cloneTitle = clone.GetComponent<TempoGlitchTitle>();
        if (cloneTitle != null) DestroyImmediate(cloneTitle);
        clone.transform.SetSiblingIndex(main.transform.GetSiblingIndex());
        var cle = clone.GetComponent<UnityEngine.UI.LayoutElement>() ?? clone.AddComponent<UnityEngine.UI.LayoutElement>();
        cle.ignoreLayout = true;
        // TempoMenuStyler yeni metinleri tarayip temalar; golgeye dokunursa beyaza ve baska harf araligina cevirir
        // (iki beyaz yazi kayarak ust uste biner). Golgeyi taramadan haric tut.
        if (clone.GetComponent<TempoThemeIgnore>() == null) clone.AddComponent<TempoThemeIgnore>();
        var copy = clone.GetComponent<TMP_Text>();
        copy.raycastTarget = false;
        copy.color = color;
        return copy;
    }

    private void ScheduleNext()
    {
        nextGlitch = Time.unscaledTime + Random.Range(glitchInterval.x, glitchInterval.y);
    }

    private void LateUpdate()
    {
        if (main == null || violetGhost == null) return;

        float now = Time.unscaledTime;
        if (now >= nextGlitch)
        {
            glitchUntil = now + glitchDuration;
            ScheduleNext();
        }

        bool glitching = now < glitchUntil;
        float breathe = Mathf.Sin(now * 1.7f) * 0.4f;
        float offset = splitOffset + breathe;
        Vector2 jitter = Vector2.zero;

        if (glitching)
        {
            offset = splitOffset * Random.Range(1.3f, 2f);
            jitter = new Vector2(Random.Range(-glitchJitter, glitchJitter), Random.Range(-1f, 1f));
        }

        // Yazi degisirse golgeler de izlesin (ornegin yerellestirme).
        if (violetGhost.text != main.text) { violetGhost.text = main.text; cyanGhost.text = main.text; }

        violetGhost.rectTransform.anchoredPosition = basePos + new Vector2(-offset, 0f) + jitter * 0.5f;
        cyanGhost.rectTransform.anchoredPosition = basePos + new Vector2(offset, 0f) - jitter * 0.5f;
        main.rectTransform.anchoredPosition = basePos + (glitching ? jitter : Vector2.zero);
        main.color = glitching && Random.value < 0.25f ? Color.Lerp(baseColor, TempoUITheme.Cyan, 0.5f) : baseColor;
    }

    private void OnDestroy()
    {
        if (violetGhost != null) Destroy(violetGhost.gameObject);
        if (cyanGhost != null) Destroy(cyanGhost.gameObject);
    }
}
