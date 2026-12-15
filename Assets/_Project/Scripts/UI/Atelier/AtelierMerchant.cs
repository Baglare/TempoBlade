using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-03E P30: Dukkan'in tuccari. Alti katman ayni 1200x1400 kadraji paylasir: govde → bas → gozler ve mum isigi birbirinin
/// cocugudur; on kol ayri durur, cunku tezgahin USTUNE yaslanir (raf govdenin onunde, kolun arkasinda kalir). Hareket yalniz
/// olceksiz zamanli nefes, cok kucuk bas salinimi ve duzensiz goz kirpmadir. Diyalog, hikaye ya da islem tasimaz.
/// </summary>
[DisallowMultipleComponent]
public class AtelierMerchant : MonoBehaviour
{
    private const float Aspect = 1400f / 1200f;
    private const float BreathSeconds = 4.6f, BreathAmount = 0.006f;
    private const float BlinkSeconds = 0.11f;

    private RectTransform body, head;
    private Image eyesOpen, eyesClosed, light, forearm, forearmShadow;
    private float blinkAt, blinkUntil;

    public static bool Available => UIScreenArt.Has("p30_body") && UIScreenArt.Has("p30_head") && UIScreenArt.Has("p30_forearm")
        && UIScreenArt.Has("p30_eyes_open") && UIScreenArt.Has("p30_eyes_closed");

    // ---- kabul okumalari
    public int LayerCount { get; private set; }
    public int Blinks { get; private set; }
    public bool EyesClosed => eyesClosed != null && eyesClosed.enabled;
    public float Breath => body != null ? body.localScale.y : 1f;
    public float HeadAngle => head != null ? Mathf.DeltaAngle(0f, head.localEulerAngles.z) : 0f;
    public RectTransform Forearm => forearm != null ? forearm.rectTransform : null;

    /// <summary>Katman kadrajlari dinlenme pozunda ust uste mi (en buyuk kose farki, ekran pikseli).</summary>
    public float SeamError()
    {
        if (body == null || forearm == null) return float.MaxValue;
        Vector3[] a = new Vector3[4], b = new Vector3[4];
        ((RectTransform)transform).GetWorldCorners(a);
        float worst = 0f;
        foreach (RectTransform r in new[] { body, head, eyesOpen.rectTransform, eyesClosed.rectTransform, forearm.rectTransform })
        {
            r.GetWorldCorners(b);
            for (int i = 0; i < 4; i++) worst = Mathf.Max(worst, Vector2.Distance(a[i], b[i]));
        }
        return worst;
    }

    /// <summary>topLeft: ebeveynin ust ortasindan sol ust kose (birim). Kol, armFront'a verilen katmanin hemen onune girer.</summary>
    public static AtelierMerchant Create(RectTransform parent, Vector2 topLeft, float width)
    {
        if (!Available) return null;
        RectTransform rt = TempoCanvasFactory.Rect("Merchant", parent);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(width, width * Aspect);
        rt.anchoredPosition = topLeft;
        var m = rt.gameObject.AddComponent<AtelierMerchant>();
        m.Build(rt);
        return m;
    }

    private void Build(RectTransform rt)
    {
        // Figuru parlak ufuktan ayiran yumusak golge; arkasina kesilmis cikartma gibi durmasin.
        Image shade = TempoCanvasFactory.Image(rt, "Shade", TempoUITheme.SoftGlow, TempoUITheme.WithAlpha(TempoUITheme.Hex(0x0A0610), 0.72f));
        shade.rectTransform.anchorMin = new Vector2(-0.35f, -0.22f); shade.rectTransform.anchorMax = new Vector2(1.3f, 1.2f);
        shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;

        Color tone = new Color(0.95f, 0.92f, 0.97f, 1f);
        body = Part(rt, "p30_body", new Vector2(0.50f, 0.08f), tone).rectTransform;
        head = Part(body, "p30_head", new Vector2(0.52f, 0.49f), tone).rectTransform;
        eyesOpen = Part(head, "p30_eyes_open", new Vector2(0.52f, 0.49f), tone);
        eyesClosed = Part(head, "p30_eyes_closed", new Vector2(0.52f, 0.49f), tone);
        eyesClosed.enabled = false;
        light = UIScreenArt.Has("p30_light") ? Part(body, "p30_light", new Vector2(0.50f, 0.08f), Color.clear) : null;
        blinkAt = Time.unscaledTime + 1.6f;
    }

    /// <summary>On kolu tezgahin onune koyar: verilen ogenin hemen ustundeki sira.</summary>
    public void RestArmOn(RectTransform counter)
    {
        var rt = (RectTransform)transform;
        int at = counter != null ? counter.GetSiblingIndex() + 1 : rt.GetSiblingIndex() + 1;
        var holder = TempoCanvasFactory.Rect("MerchantArm", rt.parent);
        holder.anchorMin = rt.anchorMin; holder.anchorMax = rt.anchorMax; holder.pivot = rt.pivot;
        holder.sizeDelta = rt.sizeDelta; holder.anchoredPosition = rt.anchoredPosition;
        holder.SetSiblingIndex(at);
        // Temas golgesi: kol tahtaya degsin.
        forearmShadow = TempoCanvasFactory.Image(holder, "Contact", TempoUITheme.SoftGlow, new Color(0f, 0f, 0f, 0.75f));
        forearmShadow.rectTransform.anchorMin = new Vector2(-0.02f, -0.06f); forearmShadow.rectTransform.anchorMax = new Vector2(1.04f, 0.13f);
        forearmShadow.rectTransform.offsetMin = forearmShadow.rectTransform.offsetMax = Vector2.zero;
        forearm = Part(holder, "p30_forearm", new Vector2(0.18f, 0.17f), new Color(0.95f, 0.92f, 0.97f, 1f));
    }

    /// <summary>Tezgah varken kol aydinliktir; silah sergisinde kaidenin golgesinde kalir.</summary>
    public void SetCounter(bool counter)
    {
        if (forearm == null) return;
        forearm.color = counter ? new Color(0.95f, 0.92f, 0.97f, 1f) : new Color(0.60f, 0.56f, 0.68f, 1f);
        forearmShadow.enabled = counter;
    }

    private Image Part(RectTransform parent, string key, Vector2 pivot, Color color)
    {
        Image img = UIScreenArt.Layer(parent, key, Vector2.zero, color);
        RectTransform r = img.rectTransform;
        // Ortak kadraj: her katman ebeveyniyle ayni dikdortgeni kaplar, yalniz donme/olcek merkezi farklidir.
        r.anchorMin = r.anchorMax = r.pivot = pivot;
        r.sizeDelta = ((RectTransform)transform).sizeDelta;
        r.anchoredPosition = Vector2.zero;
        LayerCount++;
        return img;
    }

    private void Update()
    {
        if (body == null) return;
        float t = Time.unscaledTime;
        bool still = UIFractureDirector.ReducedMotion;
        float breath = still ? 0f : 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f / BreathSeconds);
        body.localScale = new Vector3(1f, 1f + BreathAmount * breath, 1f);
        // Bas, nefesin yarim tempo gerisinde belli belirsiz salinir; iki periyot ortusmez, dongu fark edilmez.
        head.localEulerAngles = new Vector3(0f, 0f, still ? 0f : 0.45f * Mathf.Sin(t * 0.61f) * Mathf.Sin(t * 0.23f + 1f));
        if (light != null)
        {
            float flicker = still ? 0.5f : Mathf.PerlinNoise(t * 1.7f, 3.1f);
            light.color = TempoUITheme.WithAlpha(TempoUITheme.Hex(0xFFB05A), 0.12f + 0.10f * flicker);
        }
        if (t >= blinkAt)
        {
            Blinks++;
            blinkUntil = t + BlinkSeconds;
            blinkAt = t + (Random.value < 0.16f ? 0.32f : Random.Range(2.8f, 6.4f)); // arada bir cift kirpma
        }
        bool closed = t < blinkUntil;
        if (eyesClosed.enabled != closed) { eyesClosed.enabled = closed; eyesOpen.enabled = !closed; }
    }
}
