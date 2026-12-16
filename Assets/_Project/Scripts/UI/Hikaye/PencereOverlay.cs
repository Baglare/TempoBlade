using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pencere'nin canli gorunumu (UI-05 R21). Dovus surer: duraklatma, modal, girdi yakalama ve secim dugmesi YOKTUR. Pencere
/// acikken ekran kenari ebeveynin renginde isiklanir, sag ustte "Pencere" rozeti durur, altta ebeveynin cumlesi okunur.
/// Sure, agir vurus ve bekleme ParentScript/ParentWindowState'tedir; burasi yalniz okur. Pencere kapaninca (verildi ya da
/// alindi) kenar ve rozet soner, son cumle kisa sure kalir.
/// </summary>
[DisallowMultipleComponent]
public sealed class PencereOverlay : MonoBehaviour
{
    /// <summary>Son cumlenin Pencere kapandiktan sonra kaldigi sure (ParentScript.YieldAfter ile ayni).</summary>
    public const float AfterSeconds = 2.6f;

    public static PencereOverlay Current { get; private set; }

    private ParentScript script;
    private CanvasGroup edge, badge;
    private HikayeAltyazi subtitle;
    private float closedAt = -1f, shown;

    public bool WindowShown => closedAt < 0f;
    public string Line => subtitle != null ? subtitle.line.text : "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Current = null;

    /// <summary>Cumleyi yazar; katman yoksa kurar (Pencere acilirken).</summary>
    public static void Say(ParentScript script, string line)
    {
        if (Current == null || Current.script != script)
        {
            if (Current != null) Destroy(Current.gameObject);
            var go = new GameObject("PencereOverlay");
            Current = go.AddComponent<PencereOverlay>();
            Current.script = script;
            Current.Build(script.Kisi);
        }
        Current.subtitle.Yaz(script.SpeakerName, line);
    }

    private void Build(HikayeKisi who)
    {
        Color tone = TempoUITheme.Hex(who == HikayeKisi.Heroine ? 0x9584DA : 0xBF4866);

        // Kenar HUD'un altinda: can, Tempo ve boss bari okunur kalir.
        Canvas low = Layer("KenarCanvas", UILayers.Hud - 1);
        RectTransform art = HikayeKit.Cover(low.transform);
        edge = art.gameObject.AddComponent<CanvasGroup>();
        HikayeKit.Full(art, "p43_window_edge", TempoUITheme.WithAlpha(tone, 0.47f));
        HikayeKit.Full(art, "p40_prism", new Color(1f, 1f, 1f, 0.54f));

        Canvas high = Layer("YaziCanvas", UILayers.HudBoss + 1);
        RectTransform stage = KosuKit.Stage(high.transform);
        RectTransform plate = KosuKit.Plate(stage, "Rozet", 1575f, 73f, 282f, 72f, TempoUITheme.WithAlpha(Color.Lerp(tone, Color.white, 0.3f), 0.9f));
        badge = plate.gameObject.AddComponent<CanvasGroup>();
        KosuKit.Pic(plate, UIArtSlots.Get(UIArtSlots.StarGold), 22f, 11f, 50f, 50f);
        KosuKit.Name(plate, "Pencere", 84f, 18f, 180f, 30f, TempoUITheme.Ivory);

        // Kompozisyonda y 881'dir; canli HUD (Nabiz, Olcu, Can) o seridi kullandigi icin altyazi hemen ustunde durur.
        subtitle = HikayeKit.Altyazi(stage, 706f, 34f);
        edge.alpha = badge.alpha = subtitle.group.alpha = 0f;
    }

    private Canvas Layer(string name, int order)
    {
        Canvas c = TempoCanvasFactory.Create(name, order, transform);
        var ray = c.GetComponent<GraphicRaycaster>();
        if (ray != null) ray.enabled = false;
        return c;
    }

    private void Update()
    {
        // Hikaye paneli ya da Saniye Ani devraldiysa bu katman biter.
        if (SecondMoment.Active || (StoryPanelUI.Instance != null && StoryPanelUI.Instance.IsShowing)) { Destroy(gameObject); return; }
        bool open = script != null && script.Window.Open;
        if (!open && closedAt < 0f) closedAt = Time.time;
        float dt = Time.deltaTime; // duraklatmada donar
        shown = Mathf.MoveTowards(shown, open ? 1f : 0f, dt / (open ? 0.25f : 0.35f));
        float breath = UIFractureDirector.ReducedMotion ? 1f : 0.86f + 0.14f * Mathf.Sin(Time.time * 4.2f);
        edge.alpha = shown * breath;
        badge.alpha = shown;
        float left = open ? 1f : Mathf.Clamp01((closedAt + AfterSeconds - Time.time) / 0.4f);
        subtitle.group.alpha = Mathf.MoveTowards(subtitle.group.alpha, left, dt / 0.2f);
        if (!open && Time.time >= closedAt + AfterSeconds) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        UIScreenArt.Release("p43_window_edge");
    }
}
