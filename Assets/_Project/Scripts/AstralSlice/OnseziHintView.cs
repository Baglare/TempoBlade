using UnityEngine;

/// <summary>
/// Onsezi muhur ipucu: muhur hazirken hedef hayaletin yaninda tus adini yazar. Yalniz ipucu varken acik
/// (OnseziSystem yonetir); kapaliyken Unity OnGUI'yi hic cagirmaz, cop uretmez.
/// </summary>
public class OnseziHintView : MonoBehaviour
{
    private GUIStyle style;
    private GUIContent content;
    private string keyName;

    /// <summary>Test: son cizilen yazi.</summary>
    public static string LastText { get; private set; }

    private void OnGUI()
    {
        EnemyBrain target = OnseziSystem.HintTarget;
        if (target == null || Event.current.type != EventType.Repaint) return;
        string key = TempoKeybinds.KeyName(TempoKeybinds.GetExtra(TempoKeybinds.ExtraKey.Interact));
        if (content == null || key != keyName)
        {
            keyName = key;
            content = new GUIContent("[" + key + "] Mühürle");
        }
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height / 40f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = OnseziSystem.SealColor;
        }
        Vector3 screen = IsoView.GameplayToScreen(target.transform.position, 2.2f);
        if (screen.z < 0f) return;
        Vector2 size = style.CalcSize(content);
        var rect = new Rect(screen.x - size.x * 0.5f, Screen.height - screen.y - size.y, size.x, size.y);
        Color shadow = new Color(0f, 0f, 0f, 0.7f);
        Color keep = style.normal.textColor;
        style.normal.textColor = shadow;
        GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), content, style);
        style.normal.textColor = keep;
        GUI.Label(rect, content, style);
        LastText = content.text;
    }
}
