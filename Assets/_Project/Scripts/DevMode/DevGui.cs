#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Developer Mode IMGUI yardimcilari. Islevsel ve okunur; nihai gorsel tasarim sonraki UI isidir.
/// Degisiklik yapan her kontrol Mut* yardimcilariyla cizilir: salt okunur oturumda devre disi gorunur ve nedenini soyler
/// (gostermelik dugme yok: basildiginda gercekten calisir ya da neden calismadigini yazar).
/// </summary>
public static class DevGui
{
    public static GUIStyle Small, Body, Header, Section, Mono, Warn, Ok, Bad, Box, Button, Toggle, Field;
    private static bool built;
    private static Texture2D bg, bgDark, accent;

    public static readonly Color Violet = new Color(0.545f, 0.361f, 0.965f);  // #8B5CF6
    public static readonly Color Cyan = new Color(0.133f, 0.827f, 0.933f);    // #22D3EE
    public static readonly Color Red = new Color(0.937f, 0.267f, 0.267f);     // #EF4444
    public static readonly Color Dim = new Color(0.62f, 0.62f, 0.66f);

    private static Texture2D Tex(Color c)
    {
        var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    public static void Ensure()
    {
        if (built && Small != null) return;
        built = true;
        bg = Tex(new Color(0.04f, 0.04f, 0.04f, 0.94f));
        bgDark = Tex(new Color(0.16f, 0.16f, 0.16f, 0.96f));
        accent = Tex(new Color(0.545f, 0.361f, 0.965f, 0.55f));
        Body = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true, richText = true };
        Body.normal.textColor = new Color(0.92f, 0.92f, 0.94f);
        Small = new GUIStyle(Body) { fontSize = 11 };
        Header = new GUIStyle(Body) { fontSize = 16, fontStyle = FontStyle.Bold };
        Header.normal.textColor = Cyan;
        Section = new GUIStyle(Body) { fontSize = 13, fontStyle = FontStyle.Bold };
        Section.normal.textColor = Violet;
        Mono = new GUIStyle(Small) { font = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 11), wordWrap = false };
        Warn = new GUIStyle(Body); Warn.normal.textColor = new Color(1f, 0.78f, 0.35f);
        Ok = new GUIStyle(Body); Ok.normal.textColor = new Color(0.45f, 0.9f, 0.55f);
        Bad = new GUIStyle(Body); Bad.normal.textColor = Red;
        Box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 6, 6) };
        Box.normal.background = bgDark;
        Button = new GUIStyle(GUI.skin.button) { fontSize = 12, wordWrap = false };
        Toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 12 };
        Toggle.normal.textColor = Body.normal.textColor;
        Toggle.onNormal.textColor = Cyan;
        Field = new GUIStyle(GUI.skin.textField) { fontSize = 12 };
    }

    public static Texture2D Background => bg;
    public static Texture2D BackgroundDark => bgDark;
    public static Texture2D Accent => accent;

    public static string F(float v, string fmt = "0.###") => float.IsNaN(v) ? "Ölçülemedi" : v.ToString(fmt, CultureInfo.InvariantCulture);

    public static void Title(string t) => GUILayout.Label(t, Header);
    public static void Sec(string t) { GUILayout.Space(6); GUILayout.Label(t, Section); }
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
    public static bool MutBtn(string label, float width = 0f)
    {
        bool can = DevSession.Mutable(out string why);
        bool old = GUI.enabled;
        GUI.enabled = old && can;
        bool pressed = width > 0f ? GUILayout.Button(new GUIContent(label, can ? "" : why), Button, GUILayout.Width(width))
                                  : GUILayout.Button(new GUIContent(label, can ? "" : why), Button);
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
