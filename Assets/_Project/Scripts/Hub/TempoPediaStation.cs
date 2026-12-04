using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Hub'da Ebe'nin kursusu (TempoPedia istasyonu). Sahne dosyasi degismez: Hub yuklenince calisma aninda kurulur.
/// Ebe NPC'si 3C'de gelene kadar yer tutucu: zeminde nabizla soluyan mor bir halka ve acik bir defter isareti (2D oyun
/// katmani, IsoStage zemine serer). Etkilesim olagan HubInteractable yoludur (OpenTempoPedia, ayni tus kapatir).
/// Konum: eski Hub'da yurunebilir alanin (HubPlayArea) sol alt kosesi; yeni gorunumde (editor, F8) dogus noktasinin sol alti.
/// </summary>
public class TempoPediaStation : MonoBehaviour
{
    public const string ObjectName = "TempoPediaStation";
    private static readonly Color Ring = new Color(0.545f, 0.361f, 0.965f, 1f); // #8B5CF6
    private static Sprite ringSprite, bookSprite;

    private SpriteRenderer ring, book;
    private bool placedModern;

    public static TempoPediaStation Current { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "Hub" || Current != null) return;
        var go = new GameObject(ObjectName);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = LegacyPoint();
        go.AddComponent<TempoPediaStation>();
        var interact = go.AddComponent<HubInteractable>();
        interact.interactionType = HubInteractable.InteractionType.OpenTempoPedia;
        interact.interactionRadius = 2.2f;
    }

    private static Vector3 LegacyPoint()
    {
        HubPlayArea area = FindAnyObjectByType<HubPlayArea>();
        if (area == null) return new Vector3(-10.4f, -3.6f, 0f);
        Bounds b = area.Bounds;
        return new Vector3(b.min.x + 2.4f, b.min.y + 2.1f, 0f);
    }

    private void Awake()
    {
        Current = this;
        ring = MakeSprite("Halka", RingSprite(), -0.02f, 2.6f);
        book = MakeSprite("Defter", BookSprite(), 0f, 1.1f);
        book.transform.localPosition = new Vector3(0f, 0.15f, 0f);
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    private void Update()
    {
#if UNITY_EDITOR
        // Yeni gorunum (Duran Saniye ortami, yalniz editor) istasyonlari tasir; defter dogus noktasinin yanina konur.
        AstralHub hub = AstralHub.Current;
        bool modern = hub != null && hub.Modern && hub.Data != null;
        if (modern != placedModern)
        {
            placedModern = modern;
            transform.position = modern ? new Vector3(hub.Data.spawn.x - 2.6f, hub.Data.spawn.y - 1.4f, 0f) : LegacyPoint();
        }
#endif
        // Nabiz gibi: iki kisa vurus, bir es (iki kalp).
        float t = Time.unscaledTime % 1.6f;
        float beat = Mathf.Exp(-t * 9f) + 0.7f * Mathf.Exp(-Mathf.Max(0f, t - 0.28f) * 9f) * (t > 0.28f ? 1f : 0f);
        if (ring != null)
        {
            ring.transform.localScale = Vector3.one * (2.6f + beat * 0.18f);
            ring.color = new Color(Ring.r, Ring.g, Ring.b, 0.35f + beat * 0.45f);
        }
        if (book != null) book.transform.localPosition = new Vector3(0f, 0.15f + Mathf.Sin(Time.unscaledTime * 1.3f) * 0.05f, 0f);
    }

    private SpriteRenderer MakeSprite(string name, Sprite sprite, float z, float scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, z);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = -5;
        return sr;
    }

    // ---------------------------------------------------------------- yordamsal cizimler (varlik yok)

    private static Sprite RingSprite()
    {
        if (ringSprite != null) return ringSprite;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PediaRing" };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / 0.06f) + 0.22f * Mathf.Clamp01(1f - r / 0.86f) * (r < 0.86f ? 1f : 0f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return ringSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    private static Sprite BookSprite()
    {
        if (bookSprite != null) return bookSprite;
        const int w = 128, h = 96;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PediaBook" };
        var px = new Color32[w * h];
        Color32 page = new Color32(238, 232, 255, 255), ink = new Color32(139, 92, 246, 255), spine = new Color32(34, 211, 238, 255);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                float sag = 0.10f * Mathf.Abs(u - 0.5f) * 2f; // sayfalar ortadan disa hafif kalkar
                bool inPage = v > 0.12f + sag && v < 0.86f + sag * 0.4f && u > 0.05f && u < 0.95f;
                bool spineLine = Mathf.Abs(u - 0.5f) < 0.012f && v > 0.1f && v < 0.9f;
                bool line = inPage && Mathf.Abs(u - 0.5f) > 0.06f && u > 0.12f && u < 0.88f && Mathf.Repeat((v - sag) * 9f, 1f) < 0.12f && v > 0.25f;
                Color32 c = new Color32(0, 0, 0, 0);
                if (inPage) c = page;
                if (line) c = ink;
                if (spineLine) c = spine;
                px[y * w + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply();
        return bookSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.3f), w);
    }
}
