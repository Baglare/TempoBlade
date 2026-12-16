using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kisa konusma balonu (3C, UI-05 R19 Savas Ici): Ebe'nin yeniden dogus satiri, Ayaz'in egitim ve yoldaslarin savas
/// satirlari. Altin koseli, portresiz; konusanin adi ve tek satiri. Ekran uzayi, konusanin uzerinde izler; ayni konusanin
/// yeni satiri eskisinin yerine gecer. Alt HUD'un ve boss barinin ustune binmez, girdi almaz. Savas yazilari
/// (CombatCallout) butcesine girmez.
/// </summary>
public class IliskiBubble : MonoBehaviour
{
    private class Bubble
    {
        public Transform target;
        public RectTransform rect;
        public CanvasGroup group;
        public float until;
        public RectTransform tail;
        public int side; // 0 ustte, 1 konusanin saginda, 2 solunda
    }

    private static IliskiBubble instance;
    private readonly List<Bubble> bubbles = new List<Bubble>();
    private Canvas canvas;

    /// <summary>Son gosterilen satir (test icin).</summary>
    public static string LastText { get; private set; } = "";
    public static int ShownCount { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { LastText = ""; ShownCount = 0; }

    public static void Show(Transform target, string text, float seconds)
    {
        if (target == null || string.IsNullOrEmpty(text)) return;
        LastText = text;
        ShownCount++;
        if (instance == null)
        {
            var go = new GameObject("IliskiBubble");
            instance = go.AddComponent<IliskiBubble>();
        }
        instance.Add(target, text, seconds);
    }

    private void Awake()
    {
        canvas = TempoCanvasFactory.Create("Canvas", UILayers.Bubble, transform);
        canvas.GetComponent<GraphicRaycaster>().enabled = false;
    }

    /// <summary>Konusanin adi: Hub NPC'si ya da yoldas. Bilinmeyen hedefte ad yazilmaz.</summary>
    private static string SpeakerName(Transform target)
    {
        HubNpc npc = target.GetComponentInParent<HubNpc>();
        if (npc != null) return NpcIds.DisplayName(npc.npcId);
        CompanionAgent mate = target.GetComponentInParent<CompanionAgent>();
        return mate != null ? NpcIds.DisplayName(mate.id) : "";
    }

    private void OnDestroy() { if (instance == this) instance = null; }

    private void Add(Transform target, string text, float seconds)
    {
        for (int i = bubbles.Count - 1; i >= 0; i--)
            if (bubbles[i].target == target) { Destroy(bubbles[i].rect.gameObject); bubbles.RemoveAt(i); }

        const float nameH = 34f, padX = 46f, padY = 26f;
        string who = SpeakerName(target);
        RectTransform rt = TempoCanvasFactory.Rect("Balon", canvas.transform);
        var group = rt.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        TextMeshProUGUI t = KosuKit.Text(rt, text, 0f, 0f, 400f, 60f, 29f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        t.gameObject.name = "Yazi";
        t.richText = false;
        t.fontStyle = FontStyles.Italic;
        float textW = Mathf.Clamp(t.GetPreferredValues(text, 420f, 0f).x + 4f, 190f, 424f);
        float textH = t.GetPreferredValues(text, textW, 0f).y;
        float w = textW + padX * 2f, head = who != "" ? nameH + 6f : 0f, h = head + textH + padY * 2f;
        rt.sizeDelta = new Vector2(w, h);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchorMin = rt.anchorMax = Vector2.zero;

        // Kuyruk plakanin arkasinda kalir; ucu konusani gosterir.
        Image tail = TempoCanvasFactory.Image(rt, "Kuyruk", UIGlyphs.Get(UIGlyphs.Kind.Diamond), TempoUITheme.Gold);
        tail.rectTransform.anchorMin = tail.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        tail.rectTransform.sizeDelta = new Vector2(26f, 52f);
        Image core = TempoCanvasFactory.Image(tail.transform, "Ic", UIGlyphs.Get(UIGlyphs.Kind.Diamond), TempoUITheme.Obsidian);
        TempoCanvasFactory.Stretch(core.rectTransform, 2.5f);

        RectTransform panel = HikayeKit.Panel(rt, "Plaka", 0f, 0f, w, h, UIArtSlots.CornerGold, TempoUITheme.Gold, 46f);
        if (who != "") KosuKit.Name(panel, who, 20f, padY - 8f, w - 40f, 25f, HikayeKit.Altin, TextAlignmentOptions.Center);
        t.transform.SetParent(panel, false);
        TempoCanvasFactory.Place(t.rectTransform, padX, padY + head - 2f, textW, textH + 4f);

        bubbles.Add(new Bubble { target = target, rect = rt, group = group, tail = tail.rectTransform, until = Time.unscaledTime + seconds });
        Position(bubbles[bubbles.Count - 1]);
    }

    private void LateUpdate()
    {
        for (int i = bubbles.Count - 1; i >= 0; i--)
        {
            Bubble b = bubbles[i];
            float left = b.until - Time.unscaledTime;
            if (b.target == null || left <= 0f)
            {
                if (b.rect != null) Destroy(b.rect.gameObject);
                bubbles.RemoveAt(i);
                continue;
            }
            b.group.alpha = Mathf.Clamp01(left / 0.4f);
            Position(b);
        }
    }

    /// <summary>Konusanin ustu; balon alt HUD seridine (190) ve boss bari yuksekligine (96) tasmaz, yandan kirpilmaz.</summary>
    private void Position(Bubble b)
    {
        if (b.target == null) return;
        if (TrainingArea.Running && TrainingArea.Hud != null) { PositionInTraining(b, TrainingArea.Hud); return; }
        // Tuval birimi: ekran noktasi olcege bolunur, tuvalin cizim kipinden bagimsizdir.
        Vector2 size = b.rect.sizeDelta, view = ((RectTransform)canvas.transform).rect.size;
        Vector2 p = (Vector2)IsoView.GameplayToScreen(b.target.position, 2.9f) / canvas.scaleFactor;
        p.x = Mathf.Clamp(p.x, size.x * 0.5f + 12f, Mathf.Max(size.x * 0.5f + 12f, view.x - size.x * 0.5f - 12f));
        p.y = Mathf.Clamp(p.y + 24f, 190f, Mathf.Max(190f, view.y - size.y - 96f));
        SetSide(b, 0);
        b.rect.anchoredPosition = p;
    }

    /// <summary>
    /// Egitimde balon konusanin ustune, sagina ya da soluna gecer: seridi, form cumlesini ve karakterleri ortmeyen ilk yer.
    /// Bulundugu yer temiz kaldikca yer degistirmez.
    /// </summary>
    private void PositionInTraining(Bubble b, AyazHud hud)
    {
        Vector2 size = b.rect.sizeDelta, view = ((RectTransform)canvas.transform).rect.size, best = default;
        Rect who = EgitimYerlesim.Actor(b.target, canvas), strip = hud.StripRect;
        float bestCost = float.MaxValue;
        int side = 0;
        for (int i = 0; i < 3; i++)
        {
            int s = (b.side + i) % 3;
            Vector2 p = s == 0 ? new Vector2(who.center.x, who.yMax + 24f)
                : new Vector2(s == 1 ? who.xMax + 30f + size.x * 0.5f : who.xMin - 30f - size.x * 0.5f, who.center.y - size.y * 0.5f);
            float top = view.y - size.y - 12f;
            if (!hud.IsLow) top = Mathf.Min(top, strip.yMin - size.y - 10f);
            p.x = Mathf.Clamp(p.x, size.x * 0.5f + 12f, Mathf.Max(size.x * 0.5f + 12f, view.x - size.x * 0.5f - 12f));
            p.y = Mathf.Clamp(p.y, 190f, Mathf.Max(190f, top));
            var r = new Rect(p.x - size.x * 0.5f, p.y, size.x, size.y);
            float cost = EgitimYerlesim.Overlap(r, strip) + EgitimYerlesim.Overlap(r, hud.SentenceRect);
            foreach (Transform t in TrainingArea.Actors) cost += EgitimYerlesim.Overlap(r, EgitimYerlesim.Actor(t, canvas));
            if (cost >= bestCost) continue;
            bestCost = cost; best = p; side = s;
            if (cost <= 0f) break;
        }
        SetSide(b, side);
        b.rect.anchoredPosition = best;
    }

    /// <summary>Kuyruk konusana bakan kenarda durur.</summary>
    private static void SetSide(Bubble b, int side)
    {
        if (b.side == side) return;
        b.side = side;
        b.tail.anchorMin = b.tail.anchorMax = side == 0 ? new Vector2(0.5f, 0f) : new Vector2(side == 1 ? 0f : 1f, 0.5f);
        b.tail.sizeDelta = side == 0 ? new Vector2(26f, 52f) : new Vector2(52f, 26f);
    }

    /// <summary>Son balonun tuvaldeki yeri (kabul okur; balon yoksa bos).</summary>
    public static Rect LastRect
    {
        get
        {
            if (instance == null || instance.bubbles.Count == 0) return default;
            RectTransform r = instance.bubbles[instance.bubbles.Count - 1].rect;
            return new Rect(r.anchoredPosition.x - r.sizeDelta.x * 0.5f, r.anchoredPosition.y, r.sizeDelta.x, r.sizeDelta.y);
        }
    }
}
