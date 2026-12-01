using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Dilimde kalabalik dovuste (6+ dusman) olay yazilari oyuncunun ustunde degil, ekranin ustunde sabit bir bantta gosterilir.
/// Ayni anda en cok uc satir; oncelik: Kusursuz Parry / kirilma, Parry, digerleri, gard yuzdesi. Bilgi SILINMEZ: ayni olay
/// "xN" ile birlesir, sigmayan satir sirada bekler ve sirasi gelince en az MinSeconds gorunur. Hasar ve iyilesme sayilari
/// yerinde kalir. Yalniz sunum; kapi kapaliyken hic kurulmaz.
/// Bilinen bedel: kalabalikta yazinin hangi dusmana ait oldugu konumdan okunmaz; siradaki satir gecikebilir.
/// </summary>
public class SliceEventFeed : MonoBehaviour
{
    private const int CrowdSize = 6, Rows = 3;
    private const float MinSeconds = 0.7f, MaxSeconds = 1.5f, Depth = 6f;

    private sealed class Line
    {
        public string key, text;
        public Color color;
        public int count = 1, priority;
        public float shown, order;
    }

    private static SliceEventFeed instance;
    private readonly List<Line> lines = new List<Line>();
    private readonly TextMeshPro[] labels = new TextMeshPro[Rows];
    private float order;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    /// <summary>Yazi banda alindiysa true. Az dusmanda, hasar/iyilesme sayisinda ya da sahne kamerasi yoksa false.</summary>
    public static bool TryPush(string text, Color color, Transform popupPrefab)
    {
        if (string.IsNullOrEmpty(text) || text[0] == '-' || text[0] == '+' || popupPrefab == null) return false;
        if (!AstralSlice.Active || EnemyBase.ActiveEnemies.Count < CrowdSize || IsoStage.ActiveCamera == null) return false;
        TextMeshPro style = popupPrefab.GetComponent<TextMeshPro>();
        if (style == null) return false;
        if (instance == null)
        {
            instance = new GameObject("SliceEventFeed").AddComponent<SliceEventFeed>();
            instance.Build(style);
        }
        instance.Push(text, color);
        return true;
    }

    private void Build(TextMeshPro style)
    {
        for (int i = 0; i < Rows; i++)
        {
            var go = new GameObject("Line" + i) { layer = Mathf.Max(0, Iso3DLayer.Index) };
            go.transform.SetParent(transform, false);
            TextMeshPro label = go.AddComponent<TextMeshPro>();
            label.font = style.font;
            label.fontSize = 0.62f;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enabled = false;
            labels[i] = label;
        }
    }

    // "GARD 61%" ve "GARD 5%" ayni satirdir: son deger gosterilir, kac kez degistigi sayilir.
    private static string Key(string text)
    {
        var key = new System.Text.StringBuilder(text.Length);
        foreach (char c in text) key.Append(char.IsDigit(c) ? '#' : c);
        return key.ToString().Replace("##", "#").Replace("##", "#");
    }

    private static int Priority(string text)
    {
        if (text.Contains("KUSURSUZ") || text.Contains("KIRILDI")) return 3;
        if (text.Contains("PARRY")) return 2;
        return text.Contains("%") ? 0 : 1;
    }

    private void Push(string text, Color color)
    {
        string key = Key(text);
        order += 1f;
        foreach (Line l in lines)
        {
            if (l.key != key) continue;
            l.count++;
            l.text = text;
            l.color = color;
            l.shown = Mathf.Min(l.shown, MinSeconds); // yeniden okunacak kadar kalir
            return;
        }
        lines.Add(new Line { key = key, text = text, color = color, priority = Priority(text), order = order });
    }

    private void LateUpdate()
    {
        Camera cam = IsoStage.ActiveCamera;
        bool on = AstralSlice.Active && cam != null;
        if (on)
        {
            // Yeni gosterilen satir MinSeconds dolmadan yerinden edilmez; sonra oncelik ve sira belirler.
            lines.Sort((a, b) =>
            {
                bool holdA = a.shown > 0f && a.shown < MinSeconds, holdB = b.shown > 0f && b.shown < MinSeconds;
                if (holdA != holdB) return holdA ? -1 : 1;
                return a.priority != b.priority ? b.priority.CompareTo(a.priority) : a.order.CompareTo(b.order);
            });
            transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
        }
        float half = on ? Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Depth : 0f;
        for (int i = 0; i < Rows; i++)
        {
            bool visible = on && i < lines.Count;
            labels[i].enabled = visible;
            if (!visible) continue;
            Line l = lines[i];
            l.shown += Time.unscaledDeltaTime;
            labels[i].text = l.count > 1 ? l.text + " x" + l.count : l.text;
            labels[i].color = l.color;
            labels[i].transform.localPosition = new Vector3(0f, half * (0.86f - i * 0.075f), Depth);
        }
        if (!on) lines.Clear(); // gorunum kapaninca eski satirlar sonra belirmesin
        else lines.RemoveAll(l => l.shown >= MaxSeconds);
    }
}
