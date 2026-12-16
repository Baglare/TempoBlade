using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hat 3F: "saniye ani" (yazi-masasi-2.md 4.4) ve Saniye Bekcisi'nin donan alani (4.1) icin ortak gorunum ve zaman.
/// - StopTime (ebeveyn): zaman durur (GamePause; kilit takili kalamaz), dogum odasi levhasi acilir (UI-05 R20, P43): duran
///   kadran, ebeveyn, oyuncunun arkadan figuru ve otomatik altyazi; sure gercek zamanla sayilir, sonra kadran bir kez parlar
///   (tik) ve dovus surer. Demon King'de kizil isik ve donmus insanlar vardir; bunlar anidir, sahnede nesne dogurmaz.
/// - Field (Bekci): zaman durmaz; yalniz gorunum ve ses (mermileri dondurmak cagiranin isidir, oyuncu hareket eder).
/// Oynanis kodu gorunume bagli degildir: sonuc yalniz geri cagirimla bildirilir; gorunum calisma aninda kurulur.
/// </summary>
public class SecondMoment : MonoBehaviour
{
    public enum Mode { StopTime, Field }

    private static SecondMoment instance;

    /// <summary>Su an bir saniye ani suruyor mu.</summary>
    public static bool Active => instance != null && instance.running;
    /// <summary>Bu oturumda oynanan saniye ani sayisi ve son cumle (test okur).</summary>
    public static int PlayCount { get; private set; }
    public static string LastLine { get; private set; }
    public static Mode LastMode { get; private set; }
    /// <summary>Gorunen altyazi (kabul okur; an yoksa null).</summary>
    public static string ShownLine => Active && instance.subtitle != null ? instance.subtitle.line.text : null;

    private Canvas canvas;
    private GameObject root;
    private Image tint, hand;
    private TextMeshProUGUI lineText;
    // StopTime sahnesi: anda kurulur, bitince sanatiyla birlikte birakilir.
    private CanvasGroup chamber;
    private HikayeAltyazi subtitle;
    private Image dial;
    private bool fresh;
    private bool running;
    private float startReal, endReal;
    private Mode mode;
    private Action done;
    private bool ticked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        PlayCount = 0;
        LastLine = null;
    }

    /// <summary>Saniye anini baslatir. Suren an varsa once o biter (geri cagirimi calisir).</summary>
    public static void Play(string line, float seconds, Mode mode, Action onDone = null, HikayeKisi who = HikayeKisi.Yok, string speaker = null)
    {
        SecondMoment m = Ensure();
        if (m.running) m.Finish();
        m.Begin(line, seconds, mode, onDone, who, speaker);
    }

    /// <summary>Suren ani hemen bitirir (boss olduyse, oda degistiyse).</summary>
    public static void Stop()
    {
        if (instance != null && instance.running) instance.Finish();
    }

    private static SecondMoment Ensure()
    {
        if (instance != null) return instance;
        var go = new GameObject("SecondMoment");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SecondMoment>();
        instance.Build();
        return instance;
    }

    private void Begin(string line, float seconds, Mode m, Action onDone, HikayeKisi who, string speaker)
    {
        mode = m;
        done = onDone;
        running = true;
        ticked = false;
        startReal = Time.unscaledTime;
        endReal = startReal + Mathf.Max(0.2f, seconds);
        PlayCount++;
        LastLine = line;
        LastMode = m;
        if (mode == Mode.StopTime)
        {
            GamePause.Hold(this);
            BuildChamber(who, speaker, line);
            fresh = true; // levhalarin yuklendigi kare sureden yenmesin
        }
        else
        {
            lineText.text = line ?? "";
            root.SetActive(true);
        }
        AudioManager.Play(AudioEventId.BossSecondFreeze, gameObject);
        Refresh(0f);
    }

    private void Update()
    {
        if (!running) return;
        float t = Time.unscaledTime;
        if (fresh)
        {
            fresh = false;
            endReal += t - startReal;
            startReal = t;
        }
        Refresh(Mathf.Clamp01((t - startReal) / Mathf.Max(0.01f, endReal - startReal)));
        // Son 0,25 sn: ibre bir kez tik atar (zaman geri akar).
        if (!ticked && t >= endReal - 0.25f)
        {
            ticked = true;
            AudioManager.Play(AudioEventId.BossClockTick, gameObject, null, 0.7f);
        }
        if (t >= endReal) Finish();
    }

    private void Refresh(float k)
    {
        float fadeIn = Mathf.Clamp01(k / 0.12f), fadeOut = Mathf.Clamp01((1f - k) / 0.1f);
        float a = Mathf.Min(fadeIn, fadeOut);
        if (mode == Mode.StopTime)
        {
            if (chamber == null) return;
            chamber.alpha = a;
            subtitle.group.alpha = Mathf.Min(Mathf.Clamp01((k - 0.08f) / 0.12f), fadeOut);
            dial.color = Color.Lerp(TempoUITheme.WithAlpha(TempoUITheme.Hex(0xFFDDAB), 0.9f), Color.white, ticked && !UIFractureDirector.ReducedMotion ? 0.8f : 0f);
            return;
        }
        tint.color = new Color(0.16f, 0.09f, 0.34f, 0.22f * a);
        lineText.alpha = Mathf.Min(Mathf.Clamp01((k - 0.08f) / 0.15f), fadeOut);
        // Ibre: durmus (12'yi 1 saniye gecmis), sonda bir saniye ilerler.
        float angle = ticked ? -12f : -6f;
        hand.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        hand.color = new Color(0.93f, 0.88f, 0.8f, 0.85f * a);
    }

    private void Finish()
    {
        running = false;
        root.SetActive(false);
        ClearChamber();
        GamePause.Release(this);
        Action cb = done;
        done = null;
        cb?.Invoke();
    }

    private void OnDestroy()
    {
        GamePause.Release(this);
        if (instance == this) instance = null;
    }

    /// <summary>Dogum odasi (Entegrasyon.json, R20). Olculer 1920x1080 sanat karesindedir.</summary>
    private void BuildChamber(HikayeKisi who, string speaker, string line)
    {
        ClearChamber();
        RectTransform ground = HikayeKit.Ground(canvas.transform, "DogumOdasi");
        chamber = ground.gameObject.AddComponent<CanvasGroup>();
        chamber.alpha = 0f;
        chamber.blocksRaycasts = false;
        RectTransform art = HikayeKit.Cover(ground);
        HikayeKit.Full(art, "p43_chamber");
        if (who == HikayeKisi.DemonKing)
        {
            HikayeKit.Full(art, "p43_chamber_light", TempoUITheme.WithAlpha(TempoUITheme.Hex(0xC71B35), 0.55f));
            HikayeKit.Art(art, "p43_frozen_people", -60f, 609f, 477f, 477f);
        }
        HikayeKit.Art(art, "p36_lens", 865f, -25f, 538f, 538f, new Color(1f, 1f, 1f, 0.72f));
        dial = HikayeKit.Art(art, "p43_dial", 865f, -25f, 538f, 538f, TempoUITheme.WithAlpha(TempoUITheme.Hex(0xFFDDAB), 0.9f));
        if (who == HikayeKisi.Heroine) HikayeKit.Art(art, "p43_heroine", 1030f, 244f, 368f, 552f);
        else if (who == HikayeKisi.DemonKing) HikayeKit.Art(art, "p43_demon_king", 994f, 244f, 416f, 555f);
        if (HeroFormState.IsDemon) HikayeKit.Art(art, "p43_edge_demon_back", 262f, 405f, 421f, 465f);
        else HikayeKit.Art(art, "p43_edge_human_back", 262f, 405f, 446f, 511f);
        HikayeKit.Full(art, "p40_prism");
        HikayeKit.Shade(ground, 0.35f, 0.70f);
        subtitle = HikayeKit.Altyazi(KosuKit.Stage(ground), 856f);
        subtitle.Yaz(speaker, line);
        subtitle.group.alpha = 0f;
    }

    private void ClearChamber()
    {
        if (chamber == null) return;
        chamber.gameObject.SetActive(false);
        Destroy(chamber.gameObject);
        chamber = null;
        subtitle = null;
        dial = null;
        UIScreenArt.Release("p43_", "p40_");
    }

    /// <summary>Faz 3'ten once levhalari arka planda okur: an acilirken kare dusmesin.</summary>
    public static void Warm()
    {
        foreach (string file in new[] { "P43/p43_chamber", "P43/p43_chamber_light", "P43/p43_dial", "P43/p43_frozen_people", "P43/p43_heroine", "P43/p43_demon_king",
            "P43/p43_edge_human_back", "P43/p43_edge_demon_back", "P43/p43_window_edge", "P40/p40_prism", "P36/p36_lens" })
            Resources.LoadAsync<Texture2D>(UIScreenArt.Folder + file);
    }

    private void Build()
    {
        canvas = TempoCanvasFactory.Create("SecondMomentCanvas", 210, transform); // hikaye panelinin (225) altinda, HUD'un ustunde
        canvas.GetComponent<GraphicRaycaster>().enabled = false;
        GameObject canvasGo = canvas.gameObject;

        root = new GameObject("Root", typeof(RectTransform));
        root.transform.SetParent(canvasGo.transform, false);
        Stretch((RectTransform)root.transform);

        var tintGo = new GameObject("Tint", typeof(RectTransform));
        tintGo.transform.SetParent(root.transform, false);
        Stretch((RectTransform)tintGo.transform);
        tint = tintGo.AddComponent<Image>();
        tint.raycastTarget = false;

        var handGo = new GameObject("Hand", typeof(RectTransform));
        handGo.transform.SetParent(root.transform, false);
        var hr = (RectTransform)handGo.transform;
        hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 0.62f);
        hr.pivot = new Vector2(0.5f, 0f);
        hr.sizeDelta = new Vector2(5f, 190f);
        hand = handGo.AddComponent<Image>();
        hand.raycastTarget = false;

        var textGo = new GameObject("Line", typeof(RectTransform));
        textGo.transform.SetParent(root.transform, false);
        var tr = (RectTransform)textGo.transform;
        tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.42f);
        tr.pivot = new Vector2(0.5f, 0.5f);
        tr.sizeDelta = new Vector2(1500f, 180f);
        lineText = textGo.AddComponent<TextMeshProUGUI>();
        lineText.fontSize = 42f;
        lineText.fontStyle = FontStyles.Italic;
        lineText.color = new Color(0.96f, 0.93f, 1f, 1f);
        lineText.alignment = TextAlignmentOptions.Center;
        lineText.textWrappingMode = TextWrappingModes.Normal;
        lineText.raycastTarget = false;
        root.SetActive(false);
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }
}
