using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Dugmeye fareyle gelince hafif buyume, basinca kuculme.
/// Taban olcek sabit ezberlenmez: baska bir kod olcegi degistirirse (ornegin duzen kodu sahnedeki 1.41'i 1'e ceker)
/// yeni olcek taban kabul edilir. Eskiden Awake'teki olcegi ezberleyip her karede ona donuyordu; duzene alinan
/// dugmeler bu yuzden kartlarin disina tasiyordu.
/// </summary>
public class ButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [Header("Hover Settings")]
    [Tooltip("Fare ustune geldiginde butonun buyume orani")]
    public float hoverScaleMultiplier = 1.1f;
    [Tooltip("Buyume ve kuculme hizi")]
    public float animationSpeed = 15f;

    [Header("Click Settings")]
    [Tooltip("Tiklarken butonun kuculme orani")]
    public float clickScaleMultiplier = 0.95f;

    private Vector3 baseScale;
    private Vector3 lastApplied;
    private float factor = 1f;
    private float targetFactor = 1f;
    private bool hovering;

    private void Awake()
    {
        baseScale = transform.localScale;
        lastApplied = baseScale;
    }

    private void OnDisable()
    {
        // Obje kapatilip acildiginda boyutu bozulmasin diye resetle
        SyncBase();
        factor = targetFactor = 1f;
        hovering = false;
        transform.localScale = baseScale;
        lastApplied = baseScale;
    }

    private void SyncBase()
    {
        // Olcek bizim disimizda degistiyse yeni degeri taban al.
        if (transform.localScale != lastApplied)
            baseScale = factor != 0f ? transform.localScale / factor : transform.localScale;
    }

    private void Update()
    {
        SyncBase();
        if (Mathf.Approximately(factor, targetFactor) && transform.localScale == lastApplied)
            return;

        factor = Mathf.Lerp(factor, targetFactor, Time.unscaledDeltaTime * animationSpeed);
        if (Mathf.Abs(factor - targetFactor) < 0.001f) factor = targetFactor;
        lastApplied = baseScale * factor;
        transform.localScale = lastApplied;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovering = true;
        targetFactor = hoverScaleMultiplier;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovering = false;
        targetFactor = 1f;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        targetFactor = clickScaleMultiplier;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        // Fare hala ustundeyse hover boyutuna, degilse normale don.
        targetFactor = hovering ? hoverScaleMultiplier : 1f;
    }
}
