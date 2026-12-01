using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Manifest malzeme kaydi -> Unity malzemesi (V2_SOZLESMESI.md bolum 3). Cevre, karakter ve silah manifestleri ayni yolu
/// kullanir. Var olan .mat yerinde guncellenir (GUID korunur). Kayitta olmayan alan shader varsayilanina doner, bu
/// yuzden eksik doku ve parametreyle de dogru gorunur. Tablo: Docs/AssetStudio/VFX_FABRIKASI.md.
///
/// Kullanim: Material m = VfxMaterialBinder.Build(kayit, dokuKlasoru, "Assets/.../M_X.mat", uyarilar, karakterMi);
/// kayit = AssetStudioBridge.Json.Parse ciktisindaki malzeme sozlugu; doku yollari dokuKlasoru'ne gore ya da "Assets/..." tam yol.
/// </summary>
public static class VfxMaterialBinder
{
    /// <summary>V2 malzemelerinin yazilabildigi tek kok.</summary>
    public const string MaterialRoot = "Assets/_Project/AstralSlice/";

    private const string V1WeaponTextures = "Assets/_Project/Art/Generated/Weapons/";

    /// <summary>Dilimin butun shader'lari (kurulum derleme hatalarini bunlardan denetler).</summary>
    public static readonly string[] AllShaders =
    {
        "TempoBlade/AstralSurface", "TempoBlade/AstralFloor", "TempoBlade/AstralCrystal", "TempoBlade/AstralFoliage",
        "TempoBlade/AstralWeaponV2", "TempoBlade/AstralFog", "TempoBlade/AstralSky", "TempoBlade/AstralVoid", "TempoBlade/AstralRift",
        "TempoBlade/AstralTrail", "TempoBlade/AstralFX", "TempoBlade/AstralGhost", "TempoBlade/AstralSealBreak", "TempoBlade/AstralForeground", "Hidden/TempoBlade/AstralGlitch"
    };

    private static readonly Dictionary<string, string> ShaderByKey = new Dictionary<string, string>
    {
        { "surface", "TempoBlade/AstralSurface" }, { "cloth", "TempoBlade/AstralSurface" }, { "skin", "TempoBlade/AstralSurface" },
        { "floor", "TempoBlade/AstralFloor" }, { "crystal", "TempoBlade/AstralCrystal" }, { "foliage", "TempoBlade/AstralFoliage" },
        { "weapon", "TempoBlade/AstralWeaponV2" }, { "fog", "TempoBlade/AstralFog" }, { "skycard", "TempoBlade/AstralSky" },
        { "void", "TempoBlade/AstralVoid" }, { "rift", "TempoBlade/AstralRift" },
        { "foreground", "TempoBlade/AstralForeground" }
    };

    /// <summary>Manifest shader adinin URP karsiligi; bilinmiyorsa null.</summary>
    public static string ShaderName(string key)
        => key != null && ShaderByKey.TryGetValue(key, out string name) ? name : null;

    public static Material Build(Dictionary<string, object> record, string textureFolder, string assetPath,
        List<string> warnings, bool character = false)
    {
        // V1 dokunulmazligi (V2_SOZLESMESI.md 4b): V2 malzemesi yalniz dilim klasorune yazilir.
        if (!assetPath.Replace('\\', '/').StartsWith(MaterialRoot, StringComparison.Ordinal))
            throw new InvalidOperationException($"V2 malzemesi yalniz {MaterialRoot} altina yazilir: {assetPath}");
        string key = AssetStudioBridge.Json.Str(record, "shader") ?? "surface";
        string shaderName = ShaderName(key);
        if (shaderName == null)
        {
            warnings?.Add($"bilinmeyen shader '{key}', surface kullanildi");
            key = "surface";
            shaderName = ShaderByKey[key];
        }
        Shader shader = Shader.Find(shaderName);
        if (shader == null) throw new InvalidOperationException("shader yok: " + shaderName);

        VfxTextures.EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
        var material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        var fresh = new Material(shader) { name = Path.GetFileNameWithoutExtension(assetPath) };
        Apply(fresh, key, record, textureFolder, warnings, character);
        if (material == null)
        {
            AssetDatabase.CreateAsset(fresh, assetPath);
            return fresh;
        }
        // Temiz kopyayi uzerine yazmak kalkmis alanlari ve eski anahtarlari da sifirlar.
        EditorUtility.CopySerialized(fresh, material);
        UnityEngine.Object.DestroyImmediate(fresh);
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>Kaydi bellekteki bir malzemeye uygular (varlik uretmeden; onizleme icin).</summary>
    public static void Apply(Material m, string key, Dictionary<string, object> record, string textureFolder,
        List<string> warnings, bool character = false)
    {
        Dictionary<string, object> tex = Map(record, "textures");
        Dictionary<string, object> prm = Map(record, "params");

        Texture2D baseMap = Texture(tex, "baseColor", textureFolder, TextureKind.Color, warnings);
        Texture2D normal = Texture(tex, "normal", textureFolder, TextureKind.Normal, warnings);
        Texture2D mra = Texture(tex, "mra", textureFolder, TextureKind.Linear, warnings);
        Texture2D emission = Texture(tex, "emission", textureFolder, TextureKind.Color, warnings);
        Texture2D macro = Texture(tex, "macro", textureFolder, TextureKind.Macro, warnings);
        SetTexture(m, "_BaseMap", baseMap);
        SetTexture(m, "_BumpMap", normal);
        SetTexture(m, "_MRAMap", mra);
        SetTexture(m, "_EmissionMap", emission);
        SetTexture(m, "_MacroMap", macro);
        if (m.HasProperty("_HasMacro")) m.SetFloat("_HasMacro", macro != null ? 1f : 0f);

        SetColor(m, "_BaseColor", prm, "baseColor", false);
        SetColor(m, "_EmissionColor", prm, "emissionColor", true);
        SetFloat(m, "_EmissionStrength", prm, "emissionStrength");
        SetFloat(m, "_BumpScale", prm, "normalStrength");
        SetFloat(m, "_Tiling", prm, "tiling");
        SetFloat(m, "_Cutoff", prm, "alphaCutoff");
        // metallic ve smoothness her zaman MRA carpanidir (doku yoksa MRA beyazdir, deger dogrudan gecerli olur).
        if (mra != null)
        {
            Float(m, "_Metallic", 1f);
            Float(m, "_Smoothness", 1f);
        }
        SetFloat(m, "_Metallic", prm, "metallic");
        SetFloat(m, "_Smoothness", prm, "smoothness");
        SetRim(m, prm, character);
        SetTier(m, prm, emission != null, mra != null, key);

        switch (key)
        {
            case "surface":
            case "cloth":
            case "skin":
                // Isima dokusu yoksa beyaz varsayilan butun yuzeyi isitir: renk verilmemisse isima zaten siyahtir.
                if (m.HasProperty("_EnvResponse")) m.SetFloat("_EnvResponse", character ? 0f : 1f);
                SetFloat(m, "_TempoChannel", prm, "tempoChannel"); // 1: ag UV2 tasir
                if (key == "cloth")
                {
                    m.SetFloat("_Wrap", 0.25f);
                    m.SetFloat("_Band", 0.35f);
                    if (!Has(prm, "doubleSided") || Bool(prm, "doubleSided", true)) m.SetFloat("_Cull", (float)CullMode.Off);
                }
                else if (key == "skin")
                {
                    m.SetFloat("_Wrap", 0.35f);
                    m.SetFloat("_Band", 0.45f);
                    m.SetColor("_Transmission", new Color(0.10f, 0.025f, 0.03f));
                }
                if (character) m.SetFloat("_Band", Mathf.Max(m.GetFloat("_Band"), 0.4f));
                if (Bool(prm, "doubleSided", false)) m.SetFloat("_Cull", (float)CullMode.Off);
                SetFloat(m, "_WindStrength", prm, "windStrength");
                if (AssetStudioBridge.Json.Float(prm, "alphaCutoff", 0f) > 0.001f) // 0 = kesme yok
                {
                    m.SetFloat("_AlphaClip", 1f);
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.renderQueue = (int)RenderQueue.AlphaTest;
                }
                break;
            case "floor":
                Texture2D channels = Texture(tex, "channels", textureFolder, TextureKind.Macro, warnings);
                SetTexture(m, "_ChannelMap", channels);
                m.SetFloat("_HasChannel", channels != null ? 1f : 0f);
                SetTexture(m, "_CrackMap", AssetDatabase.LoadAssetAtPath<Texture2D>(VfxTextures.CracksPath));
                m.SetFloat("_CrackStrength", AssetStudioBridge.Json.Float(prm, "proceduralCracks", 0f)); // varsayilan kapali; kendi agi olmayan kit 0.5 civari verir
                SetFloat(m, "_Damp", prm, "damp");
                SetFloat(m, "_WetSmoothness", prm, "wetSmoothness");
                SetFloat(m, "_WetDarken", prm, "wetDarken");
                SetFloat(m, "_F0", prm, "wetF0");
                SetFloat(m, "_Reflection", prm, "reflection");
                break;
            case "crystal":
                SetFloat(m, "_UseUV", prm, "useUV");
                SetFloat(m, "_Height", prm, "height");
                // Dokusuz kristal kaydi bir isik agidir (EnvGlow*, EnvCrack): ic derinlik yerine duz isima.
                if (tex.Count == 0)
                {
                    m.SetFloat("_Flat", 1f);
                    m.SetColor("_RimColor", Color.black);
                }
                break;
            case "foliage":
                SetColor(m, "_Transmission", prm, "transmission", false);
                SetFloat(m, "_WindStrength", prm, "windStrength");
                m.SetColor("_Transmission", m.GetColor("_Transmission") * (2f * AssetStudioBridge.Json.Float(prm, "translucency", 0.5f)));
                break;
            case "weapon":
                bool maps = baseMap != null || normal != null || mra != null || emission != null;
                m.SetFloat("_UseMaps", maps ? 1f : 0f);
                if (maps) m.EnableKeyword("_ASTRAL_MAPS");
                SetColor(m, "_CoreColor", prm, "coreColor", true);
                SetFloat(m, "_CoreGlow", prm, "coreGlow");
                SetFloat(m, "_VeinGlow", prm, "veinGlow");
                break;
            case "fog":
                bool additive = string.Equals(AssetStudioBridge.Json.Str(prm, "blend"), "additive", StringComparison.OrdinalIgnoreCase);
                m.SetFloat("_SrcBlend", (float)BlendMode.One);
                m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                if (baseMap == null) SetTexture(m, "_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(VfxTextures.MistPath));
                SetFloat(m, "_Density", prm, "density");
                SetFloat(m, "_Softness", prm, "softDepth");
                SetFloat(m, "_Flicker", prm, "flicker");
                if (baseMap != null) m.SetFloat("_EdgeFade", 0f); // dokunun kendi alfasi kenari sonduruyor
                m.SetColor("_BaseColor", Gain(m.GetColor("_BaseColor"), AssetStudioBridge.Json.Float(prm, "emissionStrength", 1f)));
                float scroll = AssetStudioBridge.Json.Float(prm, "scroll", additive ? 0f : 0.008f);
                m.SetVector("_Scroll", new Vector4(scroll, scroll * 0.25f, -scroll * 0.6f, scroll * 0.4f));
                if (Has(prm, "flicker") || additive) m.SetVector("_TierEmission", Vector4.zero);
                SetFloat(m, "_Beam", prm, "beam");
                break;
            case "foreground":
                SetFloat(m, "_Darken", prm, "darken");
                SetColor(m, "_RimColor", prm, "rimColor", true);
                if (emission == null) m.SetFloat("_EmissionStrength", 0f);
                m.SetFloat("_AlphaClip", AssetStudioBridge.Json.Float(prm, "alphaCutoff", 0f) > 0.001f ? 1f : 0f);
                break;
            case "skycard":
                m.SetFloat("_Procedural", baseMap == null ? 1f : AssetStudioBridge.Json.Float(prm, "procedural", 0f));
                SetFloat(m, "_Brightness", prm, "emissionStrength");
                SetFloat(m, "_RiftAmount", prm, "rift");
                break;
        }
    }

    // ------------------------------------------------------------------ alanlar

    // tierEmission: sayi (T1 0.4, T2 0.75, T3 tam), [t0,t1,t2,t3] ya da {t0,t1,t2,t3}.
    private static void SetTier(Material m, Dictionary<string, object> prm, bool hasEmission, bool hasMra, string key)
    {
        if (!m.HasProperty("_TierEmission")) return;
        if (prm.TryGetValue("tierEmission", out object o))
        {
            Vector4 v = m.GetVector("_TierEmission");
            if (o is double d) v = new Vector4(0f, 0.4f, 0.75f, 1f) * (float)d;
            else if (o is List<object> list)
            {
                for (int i = 0; i < Mathf.Min(4, list.Count); i++)
                    if (list[i] is double x) v[i] = (float)x;
            }
            else if (o is Dictionary<string, object> map)
            {
                for (int i = 0; i < 4; i++) v[i] = AssetStudioBridge.Json.Float(map, "t" + i, 0f);
            }
            m.SetVector("_TierEmission", v);
        }
        // Maske: isima dokusu varsa o, yoksa MRA.B; ikisi de yoksa (duz kakma agi) beyaz varsayilan butun agi isitir.
        if (key is "surface" or "cloth" or "skin" && m.HasProperty("_TierMaskB"))
            m.SetFloat("_TierMaskB", Has(prm, "tierMaskB")
                ? AssetStudioBridge.Json.Float(prm, "tierMaskB", 0f) : 0f);
    }

    private static Color Gain(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

    // rim: sayi (0-1 siddet; 0.25 tas, 1 kristal), renk ya da {color, power, strength}.
    private static void SetRim(Material m, Dictionary<string, object> prm, bool character)
    {
        if (!m.HasProperty("_RimColor") || !prm.TryGetValue("rim", out object o)) return;
        if (o is double k)
        {
            Color tone = prm.TryGetValue("rimColor", out object rc) && TryColor(rc, out Color given)
                ? Color.Lerp(given, Color.white, 0.25f) : new Color(0.36f, 0.28f, 0.68f);
            // Karakterde kenar incedir ve yalniz siyiran acida gorunur; tas ve kristalde genis kalir.
            m.SetColor("_RimColor", tone * ((float)k * (character ? 0.55f : 1f)));
            if (character && m.HasProperty("_RimPower")) m.SetFloat("_RimPower", 6.5f);
        }
        else if (TryColor(o, out Color c)) m.SetColor("_RimColor", c);
        else if (o is Dictionary<string, object> map)
        {
            Color color = map.TryGetValue("color", out object raw) && TryColor(raw, out Color parsed) ? parsed : m.GetColor("_RimColor");
            m.SetColor("_RimColor", color * AssetStudioBridge.Json.Float(map, "strength", 1f));
            if (m.HasProperty("_RimPower")) m.SetFloat("_RimPower", AssetStudioBridge.Json.Float(map, "power", m.GetFloat("_RimPower")));
        }
    }

    private static void Float(Material m, string property, float value)
    {
        if (m.HasProperty(property)) m.SetFloat(property, value);
    }

    private static void SetFloat(Material m, string property, Dictionary<string, object> prm, string key)
    {
        if (m.HasProperty(property) && prm.TryGetValue(key, out object o) && o is double v) m.SetFloat(property, (float)v);
    }

    private static void SetTexture(Material m, string property, Texture t)
    {
        if (t != null && m.HasProperty(property)) m.SetTexture(property, t);
    }

    private static void SetColor(Material m, string property, Dictionary<string, object> prm, string key, bool hdr)
    {
        if (m.HasProperty(property) && prm.TryGetValue(key, out object o) && TryColor(o, out Color c)) m.SetColor(property, c);
    }

    private static bool TryColor(object o, out Color c)
    {
        c = Color.white;
        if (o is string hex) return ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out c);
        if (o is List<object> l && l.Count >= 3 && l[0] is double r && l[1] is double g && l[2] is double b)
        {
            c = new Color((float)r, (float)g, (float)b, l.Count > 3 && l[3] is double a ? (float)a : 1f);
            return true;
        }
        return false;
    }

    private static bool Has(Dictionary<string, object> d, string key) => d.TryGetValue(key, out object o) && o != null;

    private static bool Bool(Dictionary<string, object> d, string key, bool fallback)
        => d.TryGetValue(key, out object o) && o is bool b ? b : fallback;

    private static Dictionary<string, object> Map(Dictionary<string, object> d, string key)
        => d != null && d.TryGetValue(key, out object o) && o is Dictionary<string, object> map ? map : new Dictionary<string, object>();

    // ------------------------------------------------------------------ dokular

    private enum TextureKind { Color, Linear, Normal, Macro }

    private static Texture2D Texture(Dictionary<string, object> tex, string key, string folder, TextureKind kind, List<string> warnings)
    {
        string name = AssetStudioBridge.Json.Str(tex, key);
        if (string.IsNullOrEmpty(name)) return null;
        string path = name.StartsWith("Assets/", StringComparison.Ordinal) ? name : $"{folder.TrimEnd('/')}/{name}";
        if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
        {
            warnings?.Add("doku yok: " + path);
            return null;
        }

        if (path.StartsWith(V1WeaponTextures, StringComparison.Ordinal))
        {
            warnings?.Add("V1 klasorundeki doku kullanilamaz (4b, .meta degismez): " + path);
            return null;
        }

        bool dirty = false;
        TextureImporterType type = kind == TextureKind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (importer.textureType != type) { importer.textureType = type; dirty = true; }
        bool srgb = kind == TextureKind.Color;
        if (kind != TextureKind.Normal && importer.sRGBTexture != srgb) { importer.sRGBTexture = srgb; dirty = true; }
        TextureWrapMode wrap = kind == TextureKind.Macro ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        if (importer.wrapMode != wrap) { importer.wrapMode = wrap; dirty = true; }
        if (importer.anisoLevel < 8) { importer.anisoLevel = 8; dirty = true; } // zemin 30 derecede gorulur
        if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; dirty = true; }
        if (dirty) importer.SaveAndReimport();
        var loaded = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        // Dosya var ama doku yoksa (bozuk ya da yarim yazilmis PNG) shader sessizce varsayilana duser: MRA icin bu
        // 'butun yuzey metal' demektir. Bu yuzden her zaman bildirilir.
        if (loaded == null) warnings?.Add("doku yuklenemedi (bozuk dosya?): " + path);
        return loaded;
    }
}
