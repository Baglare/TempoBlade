using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Ana menunun sol listesi (UI-05 R17): tek secili satir; altin yazi, solunda yildiz, altinda soluk cizgi. Fare, klavye ve
/// oyun kolu ayni secimi tasir (fareyle gelinen satir EventSystem odagini da alir).
/// </summary>
[DisallowMultipleComponent]
public sealed class TempoMenuList : MonoBehaviour
{
    private readonly List<(Button button, TMP_Text label)> items = new List<(Button, TMP_Text)>();
    private RectTransform star, line;

    public int Index { get; private set; } = -1;

    public void Bind(IReadOnlyList<Button> buttons, RectTransform starMark, RectTransform underline)
    {
        star = starMark;
        line = underline;
        items.Clear();
        for (int i = 0; i < buttons.Count; i++)
        {
            items.Add((buttons[i], buttons[i].GetComponentInChildren<TMP_Text>(true)));
            var row = buttons[i].GetComponent<TempoMenuRow>();
            if (row == null) row = buttons[i].gameObject.AddComponent<TempoMenuRow>();
            row.list = this;
            row.index = i;
        }
        Select(0);
    }

    public void Select(int i)
    {
        if (i < 0 || i >= items.Count) return;
        Index = i;
        for (int k = 0; k < items.Count; k++)
            if (items[k].label != null) items[k].label.color = k == i ? TempoUITheme.GoldBright : TempoUITheme.Ivory;
        // Satirlar esit yukseklikte dizilir (TempoMenuStyler.RowHeight).
        float y = TempoMenuStyler.NavTop + (i + 0.5f) * TempoMenuStyler.RowHeight;
        TempoCanvasFactory.Place(star, 104f, y - 33f, 66f, 66f);
        TempoCanvasFactory.Place(line, 137f, y + 37f, 398f, 2f);
    }
}

/// <summary>Menu satirinin girdi koprusu.</summary>
[DisallowMultipleComponent]
public sealed class TempoMenuRow : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    [System.NonSerialized] public TempoMenuList list;
    [System.NonSerialized] public int index;

    public void OnPointerEnter(PointerEventData e)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(gameObject);
        if (list != null) list.Select(index);
    }

    public void OnSelect(BaseEventData e) { if (list != null) list.Select(index); }
}
