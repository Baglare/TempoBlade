using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI-03C P22 ve UI-03E P31: Dovumhane sahnesi. 800 birimlik yorunge tuvali (merkez 0,0): sekiz tas halka dilimi + damar isiklari, altinda
/// sekmeye ozel yuzey (Dov: ors, isleme tablasi, sicak iz, kivilcim; Uyandir: sunak, acilan ic yorunge, yukselen isik, kristal;
/// Yemin: sunak, oyma cember, P10 yuvalari). Merkez 3B silah onizlemesine acik kalir (Center). Butun katmanlar dekordur.
/// Darbe ve uyanis animasyonu yalniz gercek islem sonucuyla (Strike) oynar; boşta yalniz hafif damar nabzi vardir.
/// </summary>
public class AtelierForge : MonoBehaviour
{
    private const float Orbit = 800f;
    private const float Top = 392f, Bottom = -572f; // halka ustu .. kaide alti (kaynak birim; kaidenin golgesi olasilik bandina tasar)

    // Astra rig: arc_i sol ust koseleri (800 karede), ustten saat yonunde.
    private static readonly Vector2[] ArcXY =
    {
        new Vector2(205, 21), new Vector2(546, 93), new Vector2(647, 257), new Vector2(544, 508),
        new Vector2(200, 634), new Vector2(57, 509), new Vector2(16, 257), new Vector2(59, 96),
    };

    public RectTransform Center { get; private set; }

    private RectTransform frame, canvas800;
    private readonly RectTransform[] arcs = new RectTransform[8];
    private readonly Vector2[] arcHome = new Vector2[8];
    private readonly Image[] lights = new Image[8];
    private GameObject forgeSet, awakenSet, oathSet, altar;
    private Image altarLight, anvilLight, plate, ember, hotFace, sparks, awakening, ascend, engraving;
    private Image beam; // UI-03C-R2: silahin arkasindaki isik huzmesi (sekme renginde)
    private int swornIndex = -1;
    private readonly List<string> socketIds = new List<string>();
    private Image backGlow, floorGlow, floorShadow; // UI-03C-R: halka, ors/sunak ve zemini tek isik havuzunda birlestirir
    private readonly List<Image> crystals = new List<Image>();
    private readonly List<Vector2> crystalHome = new List<Vector2>();
    private readonly Image[] oathIcons = new Image[3];
    private readonly Image[] oathSockets = new Image[3];
    private int tab = -1;
    private Color lightColor = Color.white;
    private float open, openTarget;
    private float strikeT = -10f;
    private bool strikeOk;
    private bool strikeAwaken;

    public static bool Available => UIScreenArt.Has("p22_arc_0") && UIScreenArt.Has("p22_anvil") && UIScreenArt.Has("p31_workplate") && UIScreenArt.Has("p31_workplate_ember");

    public static AtelierForge Create(RectTransform parent)
    {
        if (!Available) return null;
        var rt = TempoCanvasFactory.Rect("Forge", parent);
        TempoCanvasFactory.Stretch(rt);
        var f = rt.gameObject.AddComponent<AtelierForge>();
        f.Build(rt);
        return f;
    }

    private void Build(RectTransform rt)
    {
        frame = rt;
        canvas800 = TempoCanvasFactory.Rect("Orbit800", rt);
        canvas800.anchorMin = canvas800.anchorMax = canvas800.pivot = new Vector2(0.5f, 0.5f);
        canvas800.sizeDelta = new Vector2(Orbit, Orbit);

        // UI-03C-R: ortak isik havuzu: halkanin arkasinda sekme rengi hale, ors/sunak altinda zemin golgesi ve sicak yansima.
        // Parcalar ayri cikartmalar gibi durmasin, ayni sahnenin nesneleri olarak okunsun. Sanat uretilmez; yordamsal yumusak isik.
        backGlow = Soft("BackGlow", TempoUITheme.SoftGlow, new Vector2(1180f, 1180f), new Vector2(0f, -40f));
        beam = Soft("Beam", UIGradients.Beam, new Vector2(760f, 1080f), new Vector2(0f, 60f));
        floorShadow = Soft("FloorShadow", AtelierKit.Circle, new Vector2(860f, 150f), new Vector2(0f, -598f));
        floorShadow.color = new Color(0f, 0f, 0f, 0.62f);
        floorGlow = Soft("FloorGlow", TempoUITheme.SoftGlow, new Vector2(980f, 260f), new Vector2(0f, -560f));

        // Sekme yuzeyleri halkanin arkasinda (sunak ve ors halkanin altina oturur).
        forgeSet = Group("ForgeSet");
        UIScreenArt.LayerByWidth(forgeSet.transform, "p22_anvil", 724f, Color.white).rectTransform.anchoredPosition = new Vector2(0f, -436f);
        anvilLight = UIScreenArt.LayerByWidth(forgeSet.transform, "p22_anvil_light", 724f, Hue(0xFF9A3C, 0.5f));
        anvilLight.rectTransform.anchoredPosition = new Vector2(0f, -436f);

        altar = Group("Altar");
        UIScreenArt.LayerByWidth(altar.transform, "p22_altar", 724f, Color.white).rectTransform.anchoredPosition = new Vector2(0f, -430f);
        altarLight = UIScreenArt.LayerByWidth(altar.transform, "p22_altar_light", 724f, Hue(0x8B5CF6, 0.6f));
        altarLight.rectTransform.anchoredPosition = new Vector2(0f, -430f);

        awakenSet = Group("AwakenSet");
        awakening = UIScreenArt.Layer(awakenSet.transform, "p22_awakening", Vector2.one * 560f, Hue(0x7DE3F5, 0.6f));
        oathSet = Group("OathSet");
        engraving = UIScreenArt.Layer(oathSet.transform, "p22_oath_engraving", Vector2.one * 590f, new Color(1f, 1f, 1f, 0.85f));

        // Halka dilimleri + damar isiklari (sol ust → merkez koordinat).
        for (int i = 0; i < 8; i++)
        {
            Vector2 size = UIScreenArt.SourceSize("p22_arc_" + i);
            Vector2 c = new Vector2(ArcXY[i].x + size.x * 0.5f - Orbit * 0.5f, Orbit * 0.5f - (ArcXY[i].y + size.y * 0.5f));
            var holder = TempoCanvasFactory.Rect("Arc" + i, canvas800);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 0.5f);
            holder.sizeDelta = size;
            holder.anchoredPosition = c;
            UIScreenArt.Layer(holder, "p22_arc_" + i, size, Color.white);
            lights[i] = UIScreenArt.Layer(holder, "p22_arc_" + i + "_light", size, Color.clear);
            arcs[i] = holder;
            arcHome[i] = c;
        }

        // Halkanin onunde: tabla, sicak iz, kivilcim (Dov); kristal ve yukselen isik (Uyandir); P10 yuvalari (Yemin).
        var forgeFront = Group("ForgeFront");
        forgeFront.transform.SetParent(forgeSet.transform, true);
        // UI-03E P31: dovulmus tabla kendi rengiyle; kor maskesi ayni karede ayri katman (yalniz Dov sekmesi).
        plate = UIScreenArt.LayerByWidth(forgeFront.transform, "p31_workplate", 372f, Color.white);
        plate.rectTransform.anchoredPosition = new Vector2(0f, -301f);
        ember = UIScreenArt.LayerByWidth(forgeFront.transform, "p31_workplate_ember", 372f, Hue(0xFF7A2A, 0.3f));
        ember.rectTransform.anchoredPosition = new Vector2(0f, -301f);
        hotFace = UIScreenArt.LayerByWidth(forgeFront.transform, "p22_hot_face", 360f, Hue(0xFF7A1A, 0.35f));
        hotFace.rectTransform.anchoredPosition = new Vector2(0f, -296f);
        sparks = UIScreenArt.LayerByWidth(forgeFront.transform, "p22_sparks", 380f, Hue(0xFFB347, 0f));
        sparks.rectTransform.pivot = new Vector2(0.5f, 0.14236f); // sozlesme pivotu: kivilcim kaynagi tablada
        sparks.rectTransform.anchoredPosition = new Vector2(0f, -296f);

        ascend = UIScreenArt.LayerByWidth(awakenSet.transform, "p22_ascend", 170f, Hue(0x7DD3FC, 0.35f));
        ascend.rectTransform.anchoredPosition = new Vector2(0f, -100f);
        Vector2[] crystalAt = { new Vector2(0f, 372f), new Vector2(-352f, -150f), new Vector2(352f, -150f) };
        foreach (Vector2 p in crystalAt)
        {
            Image c = UIScreenArt.Layer(awakenSet.transform, "p22_crystal", Vector2.one * 104f, Color.white);
            c.rectTransform.anchoredPosition = p;
            crystals.Add(c);
            crystalHome.Add(p);
        }
        awakenSet.transform.SetAsLastSibling();

        Vector2[] socketAt = { new Vector2(0f, 378f), new Vector2(-386f, 0f), new Vector2(386f, 0f) };
        for (int i = 0; i < 3; i++)
        {
            oathSockets[i] = UIScreenArt.LayerByWidth(oathSet.transform, "p22_oath_socket", 230f, Color.white);
            oathSockets[i].rectTransform.anchoredPosition = socketAt[i];
            oathIcons[i] = UIScreenArt.Layer(oathSet.transform, "p22_crystal", Vector2.one * 92f, Color.white, "OathIcon" + i);
            oathIcons[i].rectTransform.anchoredPosition = socketAt[i];
            oathIcons[i].preserveAspect = true;
        }
        // Yemin yuvalari ve kristaller halkanin onunde.
        oathSet.transform.SetAsLastSibling();
        engraving.transform.SetParent(canvas800, true);
        engraving.transform.SetSiblingIndex(altar.transform.GetSiblingIndex() + 1);
        awakening.transform.SetParent(canvas800, true);
        awakening.transform.SetSiblingIndex(altar.transform.GetSiblingIndex() + 1);

        // 3B onizleme yeri: halkanin ici, gorsellerin onunde (rig previewOrder 50).
        Center = TempoCanvasFactory.Rect("Center", canvas800);
        Center.anchorMin = Center.anchorMax = Center.pivot = new Vector2(0.5f, 0.5f);
        Center.sizeDelta = new Vector2(700f, 760f); // UI-03C-R2: silah halkayi tasar; sahnenin kahramani odur
        Center.anchoredPosition = new Vector2(0f, 24f);
        forgeFront.transform.SetParent(canvas800, true);
        forgeFront.transform.SetAsLastSibling(); // kivilcim silahin onunde
        awakenSet.transform.SetAsLastSibling();
        oathSet.transform.SetAsLastSibling();
        forgeFrontRoot = forgeFront;
        Fit();
    }

    private GameObject forgeFrontRoot;

    private Image Soft(string name, Sprite sprite, Vector2 size, Vector2 at)
    {
        var img = TempoCanvasFactory.Image(canvas800, name, sprite, Color.clear);
        img.raycastTarget = false;
        var r = img.rectTransform;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = size;
        r.anchoredPosition = at;
        return img;
    }

    private GameObject Group(string name)
    {
        var g = TempoCanvasFactory.Rect(name, canvas800);
        g.anchorMin = g.anchorMax = g.pivot = new Vector2(0.5f, 0.5f);
        g.sizeDelta = Vector2.zero;
        return g.gameObject;
    }

    private static Color Hue(int hex, float a) => TempoUITheme.WithAlpha(TempoUITheme.Hex(hex), a);

    /// <summary>Sekme: 0 Dov, 1 Uyandir, 2 Yemin. Yemin icin secenekler ve etkin oathId (P10 ikonlari gercek kimlikle).</summary>
    public void SetTab(int tabIndex, IList<string> oathIds, string activeOath)
    {
        tab = tabIndex;
        forgeSet.SetActive(tab == 0);
        forgeFrontRoot.SetActive(tab == 0);
        altar.SetActive(tab != 0);
        awakenSet.SetActive(tab == 1);
        awakening.gameObject.SetActive(tab == 1);
        oathSet.SetActive(tab == 2);
        engraving.gameObject.SetActive(tab == 2);
        // Dov sicak amber, Uyandir soguk camgobegi, Yemin mor: uc sekme ayni gorunmesin.
        lightColor = tab == 0 ? TempoUITheme.Hex(0xFF9A3C) : tab == 1 ? TempoUITheme.Hex(0x38BDF8) : TempoUITheme.Hex(0xA78BFA);
        altarLight.color = TempoUITheme.WithAlpha(tab == 1 ? TempoUITheme.Hex(0x38BDF8) : TempoUITheme.Hex(0x8B5CF6), 0.55f);
        backGlow.color = TempoUITheme.WithAlpha(lightColor, 0.20f);
        floorGlow.color = TempoUITheme.WithAlpha(lightColor, 0.26f);
        if (beam != null) beam.color = TempoUITheme.WithAlpha(lightColor, 0.26f);
        socketIds.Clear();
        if (oathIds != null) socketIds.AddRange(oathIds);
        Fit();
        openTarget = tab == 1 ? 1f : 0f;
        if (tab == 2)
        {
            for (int i = 0; i < 3; i++)
            {
                string id = oathIds != null && i < oathIds.Count ? oathIds[i] : null;
                Sprite s = !string.IsNullOrEmpty(id) ? UIIconCatalog.Get(UIIconIds.Oath(id)) : null;
                oathIcons[i].gameObject.SetActive(s != null);
                oathSockets[i].gameObject.SetActive(true);
                if (s == null) continue;
                oathIcons[i].sprite = s;
                bool active = id == activeOath;
                oathIcons[i].color = active || string.IsNullOrEmpty(activeOath) ? Color.white : new Color(0.78f, 0.76f, 0.84f, 0.95f);
                oathSockets[i].color = active ? TempoUITheme.WithAlpha(TempoUITheme.Cyan, 1f) * 0.5f + Color.white * 0.5f : Color.white;
            }
        }
    }

    /// <summary>Kabul: son darbeden beri gecen sure, sonucu ve o anki isik/kivilcim (animasyon gercekten oynadi mi).</summary>
    public float SinceStrike => Time.unscaledTime - strikeT;
    public bool LastStrikeOk => strikeOk;
    public Color ArcLight => lights[0] != null ? lights[0].color : Color.clear;
    /// <summary>Kabul: isleme tablasinin kor isigi (P31).</summary>
    public Color EmberLight => ember != null ? ember.color : Color.clear;
    public float SparkAlpha => sparks != null ? sparks.color.a : 0f;

    /// <summary>Gercek islem sonucu: basari (Dov kivilcim / Uyandir acilma) ya da basarisizlik (kizil titreme).</summary>
    public void Strike(bool ok, bool awaken)
    {
        strikeT = Time.unscaledTime;
        strikeOk = ok;
        strikeAwaken = awaken;
        swornIndex = -1;
    }

    /// <summary>Yemin secimi sonucu (gercek servis cevabi): kazinan yuva ve oyma cember altin yanar, red kizil titrer.</summary>
    public void Swear(bool ok, string oathId)
    {
        Strike(ok, false);
        swornIndex = socketIds.IndexOf(oathId);
    }

    /// <summary>Kabul: Yemin sekmesinde oyma cemberin anlik isigi.</summary>
    public Color EngravingLight => engraving != null ? engraving.color : Color.clear;

    private void Fit()
    {
        Rect r = frame.rect;
        if (r.width <= 1f || r.height <= 1f) return;
        // UI-03C-R: Dov/Uyandir'da halka sutunu doldurur (kristaller 808 birim icinde); Yemin yuvalari 1000 birime tasar.
        float across = tab == 2 ? 1.25f : 1.04f;
        float s = Mathf.Min(r.width / (Orbit * across), r.height / (Top - Bottom));
        canvas800.localScale = new Vector3(s, s, 1f);
        canvas800.anchoredPosition = new Vector2(0f, -(Top + Bottom) * 0.5f * s);
    }

    private void OnRectTransformDimensionsChange() { if (canvas800 != null) Fit(); }

    private void Update()
    {
        float since = Time.unscaledTime - strikeT;
        // Azaltilmis hareket: salinim, donus ve titreme durur; darbenin sonuc isigi (bilgi) kalir.
        bool still = UIFractureDirector.ReducedMotion;
        float t = still ? 0f : Time.unscaledTime;
        float hit = since < 0.9f ? 1f - since / 0.9f : 0f;   // sonuc isigi sonumu
        float burst = since < 0.25f ? since / 0.25f : hit;
        open = Mathf.MoveTowards(open, openTarget + (strikeAwaken && strikeOk ? hit * 0.8f : 0f), Time.unscaledDeltaTime * 3f);

        Color fail = TempoUITheme.Crimson;
        Color gold = TempoUITheme.Hex(0xF2B544);
        float idle = 0.5f + 0.12f * Mathf.Sin(t * 1.6f);
        if (backGlow != null)
        {
            Color pool = hit > 0f ? Color.Lerp(lightColor, strikeOk ? gold : fail, hit) : lightColor;
            backGlow.color = TempoUITheme.WithAlpha(pool, 0.18f + 0.03f * Mathf.Sin(t * 1.2f) + hit * 0.22f);
            floorGlow.color = TempoUITheme.WithAlpha(pool, 0.30f + hit * 0.3f);
            beam.color = TempoUITheme.WithAlpha(pool, 0.24f + 0.04f * Mathf.Sin(t * 0.9f) + hit * 0.35f);
        }
        for (int i = 0; i < 8; i++)
        {
            if (arcs[i] == null) continue;
            Vector2 dir = arcHome[i].normalized;
            arcs[i].anchoredPosition = arcHome[i] + dir * 20f * open; // Astra rig: Uyandir acilmasi 20 kaynak px
            Color c = lightColor;
            if (hit > 0f) c = Color.Lerp(c, strikeOk ? gold : fail, hit);
            float flicker = !still && !strikeOk && hit > 0f ? (Mathf.Sin(t * 40f) > 0f ? 1f : 0.4f) : 1f;
            lights[i].color = TempoUITheme.WithAlpha(c, Mathf.Clamp01((idle + hit * 0.45f) * flicker));
        }
        if (tab == 0)
        {
            float glow = 0.55f + 0.10f * Mathf.Sin(t * 2.3f);
            hotFace.color = TempoUITheme.WithAlpha(hotFace.color, Mathf.Clamp01(glow + (strikeOk ? hit * 0.6f : 0f)));
            // Kor: bosta yavas solur; tutan darbede altina isinir, kacan darbede soguyup kizila doner. Tabla darbeyle hafifce coker.
            float heat = 0.30f + 0.08f * Mathf.Sin(t * 1.7f);
            ember.color = hit > 0f
                ? TempoUITheme.WithAlpha(Color.Lerp(TempoUITheme.Hex(0xFF7A2A), strikeOk ? TempoUITheme.Hex(0xFFD27A) : fail, hit), strikeOk ? Mathf.Lerp(heat, 1f, hit) : heat * (1f - 0.4f * hit))
                : Hue(0xFF7A2A, heat);
            float sink = hit > 0f && !still ? -5f * hit * Mathf.Abs(Mathf.Cos(since * 14f)) : 0f;
            plate.rectTransform.anchoredPosition = ember.rectTransform.anchoredPosition = new Vector2(0f, -301f + sink);
            anvilLight.color = TempoUITheme.WithAlpha(strikeOk || hit <= 0f ? TempoUITheme.Hex(0xFF9A3C) : fail, 0.45f + hit * 0.4f);
            bool spark = !strikeAwaken && since < 0.9f;
            sparks.color = TempoUITheme.WithAlpha(strikeOk ? TempoUITheme.Hex(0xFFB347) : fail, spark ? (strikeOk ? burst : burst * 0.45f) : 0f);
            float sc = spark && !still ? 0.85f + 0.3f * (1f - hit) : 1f;
            sparks.rectTransform.localScale = new Vector3(sc, sc, 1f);
        }
        else if (tab == 1)
        {
            float ok = strikeAwaken && strikeOk ? hit : 0f;
            awakening.rectTransform.localEulerAngles = new Vector3(0f, 0f, -t * (6f + ok * 60f));
            awakening.color = TempoUITheme.WithAlpha(awakening.color, 0.4f + ok * 0.5f);
            ascend.color = TempoUITheme.WithAlpha(ascend.color, 0.3f + 0.08f * Mathf.Sin(t * 2f) + ok * 0.6f);
            for (int i = 0; i < crystals.Count; i++)
                crystals[i].rectTransform.anchoredPosition = crystalHome[i] + new Vector2(0f, Mathf.Sin(t * 1.4f + i * 2.1f) * 6f);
        }
        else if (tab == 2)
        {
            float ok = strikeOk ? hit : 0f;
            engraving.rectTransform.localEulerAngles = new Vector3(0f, 0f, t * (3f + ok * 40f));
            Color rest = new Color(0.88f, 0.82f, 1f, 0.80f + 0.08f * Mathf.Sin(t * 1.5f));
            engraving.color = hit > 0f ? Color.Lerp(rest, strikeOk ? TempoUITheme.Hex(0xFFE08A) : fail, hit) : rest;
            for (int i = 0; i < 3; i++)
            {
                float k = i == swornIndex ? hit : 0f;
                float shake = !strikeOk && k > 0f ? Mathf.Sin(t * 46f) * 8f * k : 0f;
                float size = 1f + (strikeOk && !still ? 0.22f * k : 0f);
                oathSockets[i].rectTransform.localScale = oathIcons[i].rectTransform.localScale = new Vector3(size, size, 1f);
                oathSockets[i].rectTransform.localEulerAngles = oathIcons[i].rectTransform.localEulerAngles = new Vector3(0f, 0f, shake);
            }
        }
    }
}
