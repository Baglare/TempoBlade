#if UNITY_EDITOR
using UnityEngine;

/// <summary>Yalniz editor: F8 secimini birkac saniye yazar. Sure bitince kapanir (OnGUI calismaz, cop uretmez).</summary>
[DisallowMultipleComponent]
public class AstralLookHint : MonoBehaviour
{
    private const float Seconds = 3.5f;
    private string text;
    private float until;
    private GUIStyle style;

    public void Show(string message)
    {
        text = message;
        until = Time.unscaledTime + Seconds;
        enabled = true;
    }

    private void Update()
    {
        if (Time.unscaledTime >= until) enabled = false;
    }

    private void OnGUI()
    {
        if (style == null)
            style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
        style.fontSize = Mathf.Max(14, Screen.height / 45);
        float w = Screen.width * 0.44f, h = style.fontSize * 2.2f;
        GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height * 0.12f, w, h), text, style);
    }
}
#endif
