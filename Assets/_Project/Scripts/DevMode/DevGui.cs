#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Developer Mode IMGUI yardimcilari. UI-06: ortak tema, test oturumu ve salt okunur denetimler.
/// Degisiklik yapan her kontrol Mut* yardimcilariyla cizilir: salt okunur oturumda devre disi gorunur ve nedenini soyler
/// (gostermelik dugme yok: basildiginda gercekten calisir ya da neden calismadigini yazar).
/// </summary>
public static class DevGui
{
    public static GUIStyle Small, Body, Header, Section, Mono, Warn, Ok, Bad, Box, Button, Toggle, Field, Nav, Brand, LogText, Current;
    private static bool built;
    private static Texture2D bg, bgDark, accent;

    public static readonly Color Violet = TempoUITheme.VioletSoft;
    public static readonly Color Cyan = TempoUITheme.Cyan;
    public static readonly Color Red = TempoUITheme.Crimson;
    public static readonly Color Dim = TempoUITheme.TextMuted;

    // Bir piksellik kenar, genisleyen govde. Paylasilan GUI.skin degismez.
    private static Texture2D Tile(Color fill, Color edge)
    {
        var t = new Texture2D(3, 3) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
        t.SetPixels(new[] { edge, edge, edge, edge, fill, edge, edge, edge, edge });
        t.Apply();
        return t;
    }

    public static void Panel(Rect r)
    {
        GUI.DrawTexture(r, bgDark);
        GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), bg);
        GUI.DrawTexture(new Rect(r.x, r.y, Mathf.Min(64, r.width), 2), accent);
    }

    public static void Ensure()
    {
        if (built && bg != null) return;
        built = true;
        Color night = TempoUITheme.Obsidian;
        night.a = 0.96f;
        bg = Tile(night, night);
        bgDark = Tile(TempoUITheme.SteelDark, TempoUITheme.SteelDark);
        accent = Tile(Violet, Violet);
        Body = new GUIStyle(GUI.skin.label) { fontSize = (int)UITokens.TypeFootnote, wordWrap = true, richText = true };
        Body.normal.textColor = TempoUITheme.Ivory;
        Small = new GUIStyle(Body) { fontSize = 14 };
        Small.normal.textColor = Dim;
        Header = new GUIStyle(Body) { fontSize = (int)UITokens.TypeHelper, fontStyle = FontStyle.Bold };
        Header.normal.textColor = TempoUITheme.Ivory;
        Brand = new GUIStyle(Header);
        Brand.normal.textColor = TempoUITheme.GoldBright;
        Section = new GUIStyle(Body) { fontStyle = FontStyle.Bold };
        Section.normal.textColor = TempoUITheme.GoldBright;
        Mono = new GUIStyle(Small) { font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 14), wordWrap = false, richText = false };
        LogText = new GUIStyle(Mono) { wordWrap = true };
        Mono.normal.textColor = Cyan;
        Warn = new GUIStyle(Body); Warn.normal.textColor = TempoUITheme.Warning;
        Ok = new GUIStyle(Body); Ok.normal.textColor = new Color(0.45f, 0.9f, 0.55f);
        Bad = new GUIStyle(Body); Bad.normal.textColor = Red;
        var border = new RectOffset(1, 1, 1, 1);
        Box = new GUIStyle { padding = new RectOffset(10, 10, 8, 8), margin = new RectOffset(2, 2, 6, 6), border = border };
        Box.normal.background = Tile(TempoUITheme.ObsidianHigh, TempoUITheme.SteelDark);
        Button = new GUIStyle(Box) { alignment = TextAnchor.MiddleCenter, fontSize = 14, wordWrap = true,
            padding = new RectOffset(4, 4, 5, 5), margin = new RectOffset(2, 2, 3, 3), stretchWidth = true };
        Button.normal.textColor = TempoUITheme.Text;
        Button.hover.background = Tile(TempoUITheme.Graphite, TempoUITheme.Gold);
        Button.hover.textColor = TempoUITheme.GoldBright;
        Button.onNormal.background = Tile(Color.Lerp(TempoUITheme.Obsidian, TempoUITheme.Violet, 0.45f), Violet);
        Button.onNormal.textColor = TempoUITheme.TextBright;
        Button.active = Button.onHover = Button.onActive = Button.onNormal;
        Current = new GUIStyle(Button) { normal = Button.onNormal };
        Nav = new GUIStyle(Button) { alignment = TextAnchor.MiddleLeft, fontSize = 16, padding = new RectOffset(14, 4, 4, 4) };
        Toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 14, wordWrap = true };
        Toggle.normal.textColor = Body.normal.textColor;
        Toggle.onNormal.textColor = Cyan;
        Field = new GUIStyle(GUI.skin.textField) { fontSize = 14, padding = new RectOffset(6, 6, 4, 4) };
    }

    public static Texture2D Background => bg;
    public static Texture2D BackgroundDark => bgDark;
    public static Texture2D Accent => accent;

    public static string F(float v, string fmt = "0.###") => float.IsNaN(v) || float.IsInfinity(v) ? "Ölçülemedi" : v.ToString(fmt, CultureInfo.InvariantCulture);

    public static void Title(string t) => GUILayout.Label(t, Header);
    public static void Sec(string t) { GUILayout.Space(UITokens.Space2); GUILayout.Label(t, Section); }
    public static void Text(string t) => GUILayout.Label(t, Body);
    public static void Note(string t) => GUILayout.Label(t, Small);

    /// <summary>"Ad: deger" satiri.</summary>
    public static void Row(string label, string value)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, Small, GUILayout.Width(190));
        GUILayout.Label(value ?? "—", Body);
        GUILayout.EndHorizontal();
    }

    /// <summary>Degisiklik yapmayan dugme (inceleme, secim, gezinme).</summary>
    public static bool Btn(string label, float width = 0f) =>
        width > 0f ? GUILayout.Button(label, Button, GUILayout.Width(width)) : GUILayout.Button(label, Button);

    private static string lastRefusal;
    private static float lastRefusalAt;

    /// <summary>Son reddedilen islemin nedeni (panelin altinda gosterilir).</summary>
    public static string LastRefusal => Time.realtimeSinceStartup - lastRefusalAt < 6f ? lastRefusal : null;

    public static void Refuse(string reason)
    {
        if (string.IsNullOrEmpty(reason)) return;
        lastRefusal = reason;
        lastRefusalAt = Time.realtimeSinceStartup;
    }

    /// <summary>Degisiklik yapan dugme: salt okunurda devre disi; basilirsa true (cagiran islemi yapar).</summary>
    public static bool MutBtn(string label, float width = 0f, bool current = false)
    {
        bool can = DevSession.Mutable(out string why);
        bool old = GUI.enabled;
        GUI.enabled = old && can;
        GUIStyle style = current ? Current : Button;
        bool pressed = width > 0f ? GUILayout.Button(new GUIContent(label, can ? "" : why), style, GUILayout.Width(width))
                                  : GUILayout.Button(new GUIContent(label, can ? "" : why), style);
        GUI.enabled = old;
        return pressed && can;
    }

    /// <summary>Bir islemin sonucunu bildirir: basarisizsa nedeni panelde gosterir.</summary>
    public static void Result(bool ok, string reason)
    {
        if (!ok) Refuse(reason);
    }

    /// <summary>Kaydirici + sayi kutusu (degisiklik yapan). Donus: yeni deger.</summary>
    public static float MutSlider(string label, float value, float min, float max, float labelWidth = 170f)
    {
        bool can = DevSession.Mutable(out _);
        bool old = GUI.enabled;
        GUI.enabled = old && can;
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, Small, GUILayout.Width(labelWidth));
        float v = GUILayout.HorizontalSlider(value, min, max, GUILayout.MinWidth(120));
        string s = GUILayout.TextField(v.ToString("0.###", CultureInfo.InvariantCulture), Field, GUILayout.Width(70));
        if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)) v = parsed;
        GUILayout.EndHorizontal();
        GUI.enabled = old;
        return can ? v : value;
    }

    public static bool MutToggle(bool value, string label)
    {
        bool can = DevSession.Mutable(out _);
        bool old = GUI.enabled;
        GUI.enabled = old && can;
        bool v = GUILayout.Toggle(value, label, Toggle);
        GUI.enabled = old;
        return can ? v : value;
    }

    /// <summary>Degisiklik yapmayan secenek (gorunum, filtre).</summary>
    public static bool Check(bool value, string label) => GUILayout.Toggle(value, label, Toggle);

    /// <summary>Yatay sekme seridi.</summary>
    public static int Tabs(int selected, params string[] names)
    {
        GUILayout.BeginHorizontal();
        for (int i = 0; i < names.Length; i++)
        {
            if (i > 0 && i % 4 == 0) { GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); }
            bool on = GUILayout.Toggle(i == selected, names[i], Button);
            if (on && i != selected) selected = i;
        }
        GUILayout.EndHorizontal();
        return selected;
    }

    /// <summary>Filtreli secim listesi (katalog): dondurdugu indeks secilen ogedir, yoksa -1.</summary>
    public static int Picker<T>(IList<T> items, Func<T, string> name, ref string filter, ref Vector2 scroll, int selected, float height = 180f)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("Ara:", Small, GUILayout.Width(34));
        filter = GUILayout.TextField(filter ?? "", Field);
        GUILayout.EndHorizontal();
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(height));
        for (int i = 0; i < items.Count; i++)
        {
            string n = name(items[i]) ?? "?";
            if (!string.IsNullOrEmpty(filter) && n.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
            bool on = GUILayout.Toggle(i == selected, n, Button);
            if (on && i != selected) selected = i;
        }
        GUILayout.EndScrollView();
        return selected;
    }

    public static void BeginBox() => GUILayout.BeginVertical(Box);
    public static void EndBox() => GUILayout.EndVertical();
}

/// <summary>Panel kategorisi. Sabit dokuz kategori (UI sartnamesi 3.8) DevModeRoot'ta sirayla kurulur.</summary>
public abstract class DevCategory
{
    public abstract string Title { get; }
    /// <summary>Kategori secili ve panel acikken her karede (Update).</summary>
    public virtual void Tick() { }
    /// <summary>Panel kapali olsa da her karede (olcum/izleme gereken kategoriler).</summary>
    public virtual void AlwaysTick() { }
    /// <summary>Ana alan cizimi (IMGUI, GUILayout).</summary>
    public abstract void Draw();
    /// <summary>Oyun alani ustune cizim (OnGUI Repaint, GUI olceklemesinden once). Panel kapaliyken de cagrilir.</summary>
    public virtual void DrawWorld() { }
    /// <summary>Test oturumu kapanirken/donus oncesi: gecici durumlari geri al.</summary>
    public virtual void OnSessionEnd() { }
}
#endif
