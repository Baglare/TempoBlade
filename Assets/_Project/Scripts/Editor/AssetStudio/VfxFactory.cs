using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// VFX Factory: Tools/AssetStudio/specs/vfx/*.json (tb.vfx/1) tariflerini AstralVfxProfileSO varliklarina cevirir ve
/// AstralVfxLibrary'yi kurar. "base" alani baska bir tarifi miras alir: yalniz farkli alanlar yazilir.
/// Var olan varlik yerinde guncellenir (GUID korunur). Bilinmeyen alan ya da olay adi hatadir, sessizce gecilmez.
/// </summary>
public static class VfxFactory
{
    public const string SpecFolder = "Tools/AssetStudio/specs/vfx";
    public const string ProfileFolder = VfxSetup.SettingsFolder + "/VfxProfiles";
    public const string LibraryPath = VfxSetup.SettingsFolder + "/AstralVfxLibrary.asset";

    private static readonly Dictionary<string, AstralVfxEvent> EventNames = new Dictionary<string, AstralVfxEvent>
    {
        { "swing", AstralVfxEvent.Swing }, { "hit", AstralVfxEvent.Hit }, { "accent", AstralVfxEvent.Accent },
        { "parry", AstralVfxEvent.Parry }, { "perfectParry", AstralVfxEvent.PerfectParry }, { "clash", AstralVfxEvent.Clash },
        { "dash", AstralVfxEvent.Dash }, { "bloodAccept", AstralVfxEvent.BloodAccept }, { "tierUp", AstralVfxEvent.TierUp },
        { "tierDown", AstralVfxEvent.TierDown }, { "kill", AstralVfxEvent.Kill }
    };

    private static readonly HashSet<string> RootKeys = new HashSet<string>
        { "schema", "id", "base", "weaponId", "weaponType", "intent", "trail", "arc", "events" };
    private static readonly HashSet<string> TrailKeys = new HashSet<string>
    {
        "shape", "colorA", "colorB", "hot", "hotGain", "colorGain", "secondary", "intensity", "life", "innerCut", "tipExtend",
        "speedWidth", "breakup", "brushLength", "opacity", "speedRange"
    };
    private static readonly HashSet<string> ArcKeys = new HashSet<string>
        { "enabled", "colorA", "colorB", "gainA", "gainB", "intensity", "innerRatio", "brush", "life", "height" };
    private static readonly HashSet<string> EventKeys = new HashSet<string>
    {
        "enabled", "colorA", "gainA", "colorB", "gainB", "size", "life", "shards", "shardSpeed", "shardSize", "shardSpread",
        "goldSparks", "flare", "light", "lightRange", "glitch", "glitchStrength", "invertOneFrame", "wave"
    };

    /// <summary>Butun tarifleri uretir; kutuphaneyi dondurur. Hatalar problems listesine yazilir.</summary>
    public static AstralVfxLibrarySO BuildAll(List<string> problems)
    {
        VfxTextures.EnsureFolder(ProfileFolder);
        string root = Path.Combine(Path.GetDirectoryName(Application.dataPath), SpecFolder);
        var specs = new SortedDictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        if (!Directory.Exists(root)) problems.Add("tarif klasoru yok: " + root);
        else
        {
            foreach (string file in Directory.GetFiles(root, "*.json"))
            {
                try
                {
                    if (AssetStudioBridge.Json.Parse(File.ReadAllText(file)) is not Dictionary<string, object> spec)
                        throw new FormatException("kok nesne degil");
                    string id = AssetStudioBridge.Json.Str(spec, "id");
                    if (AssetStudioBridge.Json.Str(spec, "schema") != "tb.vfx/1") throw new FormatException("schema tb.vfx/1 degil");
                    if (string.IsNullOrEmpty(id) || id != Path.GetFileNameWithoutExtension(file))
                        throw new FormatException("id dosya adiyla ayni olmali");
                    specs[id] = spec;
                }
                catch (Exception e)
                {
                    problems.Add(Path.GetFileName(file) + ": " + e.Message);
                }
            }
        }

        var library = AssetDatabase.LoadAssetAtPath<AstralVfxLibrarySO>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<AstralVfxLibrarySO>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }
        library.profiles.Clear();
        library.defaultProfile = null;
        foreach (string id in specs.Keys)
        {
            try
            {
                Dictionary<string, object> merged = Resolve(id, specs, new HashSet<string>());
                AstralVfxProfileSO profile = Apply(id, specs[id], merged);
                library.profiles.Add(profile);
                if (id == "default") library.defaultProfile = profile;
            }
            catch (Exception e)
            {
                problems.Add(id + ": " + e.Message);
            }
        }
        if (library.defaultProfile == null) problems.Add("default profili yok");
        EditorUtility.SetDirty(library);
        return library;
    }

    // Kimlik alanlari (id, weaponId, weaponType, intent) miras alinmaz; trail, arc ve events alan alan birlesir.
    private static Dictionary<string, object> Resolve(string id, IDictionary<string, Dictionary<string, object>> specs, HashSet<string> seen)
    {
        if (!specs.TryGetValue(id, out Dictionary<string, object> spec)) throw new FormatException("base bulunamadi: " + id);
        if (!seen.Add(id)) throw new FormatException("base dongusu: " + id);
        string parent = AssetStudioBridge.Json.Str(spec, "base");
        Dictionary<string, object> result = string.IsNullOrEmpty(parent)
            ? new Dictionary<string, object>() : Resolve(parent, specs, seen);
        Merge(result, spec);
        return result;
    }

    private static void Merge(Dictionary<string, object> into, Dictionary<string, object> from)
    {
        foreach (KeyValuePair<string, object> kv in from)
        {
            if (kv.Value is Dictionary<string, object> child)
            {
                var copy = new Dictionary<string, object>();
                if (into.TryGetValue(kv.Key, out object old) && old is Dictionary<string, object> oldMap) Merge(copy, oldMap);
                Merge(copy, child);
                into[kv.Key] = copy;
            }
            else
            {
                into[kv.Key] = kv.Value;
            }
        }
    }

    private static AstralVfxProfileSO Apply(string id, Dictionary<string, object> own, Dictionary<string, object> m)
    {
        CheckKeys(own, RootKeys, "kok");
        string path = $"{ProfileFolder}/AstralVfx_{id}.asset";
        var so = AssetDatabase.LoadAssetAtPath<AstralVfxProfileSO>(path);
        if (so == null)
        {
            so = ScriptableObject.CreateInstance<AstralVfxProfileSO>();
            AssetDatabase.CreateAsset(so, path);
        }

        so.profileId = id;
        so.weaponId = AssetStudioBridge.Json.Str(own, "weaponId") ?? "";
        so.intent = AssetStudioBridge.Json.Str(own, "intent") ?? "";
        string type = AssetStudioBridge.Json.Str(own, "weaponType");
        so.weaponType = WeaponType.Unknown;
        if (!string.IsNullOrEmpty(type) && !Enum.TryParse(type, out so.weaponType))
            throw new FormatException("bilinmeyen weaponType: " + type);

        so.trail = Trail(Map(m, "trail"));
        so.arc = Arc(Map(m, "arc"));
        so.events = new AstralEventStyle[(int)AstralVfxEvent.Count];
        for (int i = 0; i < so.events.Length; i++) so.events[i] = new AstralEventStyle { enabled = false };
        foreach (KeyValuePair<string, object> kv in Map(m, "events"))
        {
            if (!EventNames.TryGetValue(kv.Key, out AstralVfxEvent e)) throw new FormatException("bilinmeyen olay: " + kv.Key);
            so.events[(int)e] = Event(kv.Value as Dictionary<string, object> ?? new Dictionary<string, object>());
        }
        EditorUtility.SetDirty(so);
        return so;
    }

    private static AstralTrailStyle Trail(Dictionary<string, object> d)
    {
        CheckKeys(d, TrailKeys, "trail");
        var s = new AstralTrailStyle();
        string shape = AssetStudioBridge.Json.Str(d, "shape") ?? "brush";
        s.shape = shape switch
        {
            "brush" => AstralTrailShape.Brush,
            "line" => AstralTrailShape.Line,
            "strings" => AstralTrailShape.Strings,
            "slab" => AstralTrailShape.Slab,
            "splinter" => AstralTrailShape.Splinter,
            _ => throw new FormatException("bilinmeyen trail.shape: " + shape)
        };
        float gain = F(d, "colorGain", 1.5f);
        s.colorA = Hdr(d, "colorA", "#8B5CF6", gain);
        s.colorB = Hdr(d, "colorB", "#22D3EE", gain);
        s.hot = Hdr(d, "hot", "#E9DDFF", F(d, "hotGain", 4f));
        s.secondary = F(d, "secondary", s.secondary);
        s.intensity = F(d, "intensity", s.intensity);
        s.life = F(d, "life", s.life);
        s.innerCut = F(d, "innerCut", s.innerCut);
        s.tipExtend = F(d, "tipExtend", s.tipExtend);
        s.speedWidth = F(d, "speedWidth", s.speedWidth);
        s.breakup = F(d, "breakup", s.breakup);
        s.brushLength = F(d, "brushLength", s.brushLength);
        s.opacity = F(d, "opacity", s.opacity);
        List<object> speed = AssetStudioBridge.Json.List(d, "speedRange");
        if (speed.Count == 2 && speed[0] is double lo && speed[1] is double hi) s.speedRange = new Vector2((float)lo, (float)hi);
        return s;
    }

    private static AstralArcStyle Arc(Dictionary<string, object> d)
    {
        CheckKeys(d, ArcKeys, "arc");
        var s = new AstralArcStyle();
        s.enabled = B(d, "enabled", true);
        s.colorA = Hdr(d, "colorA", "#8B5CF6", F(d, "gainA", 1f));
        s.colorB = Hdr(d, "colorB", "#D9C8FF", F(d, "gainB", 1.5f));
        s.intensity = F(d, "intensity", s.intensity);
        s.innerRatio = Mathf.Clamp(F(d, "innerRatio", s.innerRatio), 0.2f, 0.98f);
        s.brush = F(d, "brush", s.brush);
        s.life = F(d, "life", s.life);
        s.height = F(d, "height", s.height);
        return s;
    }

    private static AstralEventStyle Event(Dictionary<string, object> d)
    {
        CheckKeys(d, EventKeys, "olay");
        var s = new AstralEventStyle();
        s.enabled = B(d, "enabled", true);
        s.colorA = Hdr(d, "colorA", "#8B5CF6", F(d, "gainA", 2f));
        s.colorB = Hdr(d, "colorB", "#22D3EE", F(d, "gainB", 2f));
        s.size = F(d, "size", s.size);
        s.life = F(d, "life", s.life);
        s.shards = Mathf.RoundToInt(F(d, "shards", 0f));
        s.shardSpeed = F(d, "shardSpeed", s.shardSpeed);
        s.shardSize = F(d, "shardSize", s.shardSize);
        s.shardSpread = F(d, "shardSpread", s.shardSpread);
        s.goldSparks = B(d, "goldSparks", false);
        s.flare = F(d, "flare", 0f);
        s.light = F(d, "light", 0f);
        s.lightRange = F(d, "lightRange", s.lightRange);
        string glitch = AssetStudioBridge.Json.Str(d, "glitch") ?? "none";
        s.glitch = glitch switch
        {
            "none" => AstralGlitchScale.None,
            "micro" => AstralGlitchScale.Micro,
            "medium" => AstralGlitchScale.Medium,
            "large" => AstralGlitchScale.Large,
            _ => throw new FormatException("bilinmeyen glitch: " + glitch)
        };
        s.glitchStrength = F(d, "glitchStrength", s.glitchStrength);
        s.invertOneFrame = B(d, "invertOneFrame", false);
        s.wave = F(d, "wave", 0f);
        return s;
    }

    private static Dictionary<string, object> Map(Dictionary<string, object> d, string key)
        => d.TryGetValue(key, out object o) && o is Dictionary<string, object> map ? map : new Dictionary<string, object>();

    private static void CheckKeys(Dictionary<string, object> d, HashSet<string> allowed, string where)
    {
        foreach (string key in d.Keys)
            if (!allowed.Contains(key)) throw new FormatException($"bilinmeyen alan ({where}): {key}");
    }

    private static float F(Dictionary<string, object> d, string key, float fallback)
        => AssetStudioBridge.Json.Float(d, key, fallback);

    private static bool B(Dictionary<string, object> d, string key, bool fallback)
        => d.TryGetValue(key, out object o) && o is bool b ? b : fallback;

    // Tarif rengi sRGB onalti, kazanc dogrusal carpandir. Parlak kirmizi reddedilir: savas alaninda tehdide ayrilmistir.
    private static Color Hdr(Dictionary<string, object> d, string key, string fallback, float gain)
    {
        string hex = AssetStudioBridge.Json.Str(d, key) ?? fallback;
        if (!ColorUtility.TryParseHtmlString(hex, out Color c)) throw new FormatException($"gecersiz renk {key}: {hex}");
        Color.RGBToHSV(c, out float hue, out float saturation, out float value);
        bool red = (hue < 0.06f || hue > 0.94f) && saturation > 0.55f && value > 0.5f;
        if (red) throw new FormatException($"parlak kirmizi kullanilamaz ({key}: {hex}); kritik tehdide ayrilmistir");
        Color linear = c.linear * gain;
        linear.a = 1f;
        bool warm = (hue < 0.06f || hue > 0.90f) && saturation > 0.5f;
        if (warm && linear.maxColorComponent > 0.16f)
            throw new FormatException($"{key} {hex} x {gain:0.##} parlak kirmiziya donusuyor; kazanci dusur (dogrusal en cok 0.16)");
        return linear;
    }
}
