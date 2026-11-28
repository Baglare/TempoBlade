using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Muhur gorunum alaninin fare girdisi: surukleyerek kaydirma, tekerlekle imlec etrafinda yakinlastirma, bos alana tiklayinca
/// secimi birakma. Dugumler surukleme/tekerlek olaylarini islemez; olaylar buraya kabarir.
/// </summary>
public class SealViewportInput : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler, IPointerClickHandler
{
    public Action<Vector2> Dragged;          // ekran pikseli farki
    public Action<Vector2, float> Scrolled;  // ekran konumu, isaret (+ yakinlas)
    public Action BackgroundClicked;
    public bool IsDragging { get; private set; }

    public void OnBeginDrag(PointerEventData e) { IsDragging = true; }
    public void OnEndDrag(PointerEventData e) { IsDragging = false; }

    public void OnDrag(PointerEventData e)
    {
        if (Dragged != null) Dragged(e.delta);
    }

    public void OnScroll(PointerEventData e)
    {
        float y = e.scrollDelta.y;
        if (Mathf.Abs(y) < 0.0001f) return;
        if (Scrolled != null) Scrolled(e.position, Mathf.Sign(y));
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (e.dragging) return;
        if (e.pointerCurrentRaycast.gameObject == gameObject && BackgroundClicked != null) BackgroundClicked();
    }
}
