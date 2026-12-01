using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Dilimin yordamsal dokulari (AstralSlice/Textures): firca, catlak ve cevre kupu. Sabit tohumla uretilir; hazir gorsel
/// ya da disaridan doku kullanilmaz. Var olan varlik yerinde guncellenir (GUID korunur).
/// </summary>
public static class VfxTextures
{
    public const string Folder = "Assets/_Project/AstralSlice/Textures";
    public const string BrushPath = Folder + "/T_AstralBrush.png";
    public const string CracksPath = Folder + "/T_AstralCracks.png";
    public const string MistPath = Folder + "/T_AstralMist.png";
    public const string EnvPath = Folder + "/AstralEnvironment.asset";

    public static void BuildAll()
    {
        EnsureFolder(Folder);
        WritePng(BrushPath, 1024, 256, Brush, false, TextureWrapMode.Repeat);
        BuildCracks();
        WritePng(MistPath, 512, 512, Mist, false, TextureWrapMode.Repeat);
        BuildEnvironment();
    }

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ------------------------------------------------------------------ doku islevleri (0-1 uv -> renk)

    // R: ince firca telleri (boyunca uzun, eninde sik). G: kopma alani. B: genis leke. x yonunde kesintisiz tekrar eder.
    private static Color Brush(float u, float v)
    {
        float strands = 0f;
        strands += PeriodicNoise(u * 4f, v * 46f, 4, 1000, 11) * 0.50f;
        strands += PeriodicNoise(u * 9f, v * 110f, 9, 1000, 23) * 0.32f;
        strands += PeriodicNoise(u * 2f, v * 14f, 2, 1000, 37) * 0.28f;
        strands = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.82f, strands));
        float gap = PeriodicNoise(u * 7f, v * 30f, 7, 1000, 51) * 0.6f + PeriodicNoise(u * 18f, v * 70f, 18, 1000, 67) * 0.4f;
        gap = Mathf.InverseLerp(0.2f, 0.85f, gap);
        float broad = PeriodicNoise(u * 3f, v * 5f, 3, 1000, 79);
        return new Color(strands, gap, broad, 1f);
    }

    private static Color Mist(float u, float v)
    {
        float n = 0f;
        float amp = 0.5f;
        int freq = 3;
        for (int o = 0; o < 5; o++)
        {
            n += PeriodicNoise(u * freq, v * freq, freq, freq, 101 + o * 13) * amp;
            amp *= 0.5f;
            freq *= 2;
        }
        float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.34f, 0.78f, n));
        return new Color(1f, 1f, 1f, a);
    }

    // Cam kirigi: carpitilmis Voronoi. R = en yakin catlaga uzaklik (0-1 = 0-0.12 doku), G = hucre fazi, B = ince catlak.
    private static void BuildCracks()
    {
        const int size = 1024;
        const int cells = 7;
        WritePng(CracksPath, size, size, (u, v) =>
        {
            float wx = (PeriodicNoise(u * 9f, v * 9f, 9, 9, 3) - 0.5f) * 0.045f + (PeriodicNoise(u * 28f, v * 28f, 28, 28, 5) - 0.5f) * 0.012f;
            float wy = (PeriodicNoise(u * 9f, v * 9f, 9, 9, 7) - 0.5f) * 0.045f + (PeriodicNoise(u * 28f, v * 28f, 28, 28, 9) - 0.5f) * 0.012f;
            float d = VoronoiEdge(u + wx, v + wy, cells, 41, out float id);
            float fine = VoronoiEdge(u + wx * 1.6f, v + wy * 1.6f, cells * 3, 87, out _);
            return new Color(Mathf.Clamp01(d * cells * 0.9f), id, Mathf.Clamp01(fine * cells * 3f * 0.9f), 1f);
        }, false, TextureWrapMode.Repeat);
    }

    // ------------------------------------------------------------------ cevre kupu

    /// <summary>
    /// Sahne eksenli kucuk HDR kup: ustte soguk ay penceresi, ufukta lavanta sis, arkada mor kenar, altta koyu zemin.
    /// Parlak obsidyen ve metal bunun sekillerini yansitir; bu yuzden duz renk degil, belirgin alan isiklari vardir.
    /// </summary>
    private static void BuildEnvironment()
    {
        const int size = 128;
        var cube = new Cubemap(size, TextureFormat.RGBAHalf, true) { name = "AstralEnvironment", filterMode = FilterMode.Trilinear };
        for (int f = 0; f < 6; f++)
        {
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = Sky(Direction((CubemapFace)f, (x + 0.5f) / size, (y + 0.5f) / size));
            cube.SetPixels(pixels, (CubemapFace)f, 0);
        }

        // Puruzluluk mipleri: her duzey icin yon cevresinde genisleyen koni ortalamasi (kup yuzleri arasi kesintisiz).
        for (int mip = 1; mip < cube.mipmapCount; mip++)
        {
            int s = Mathf.Max(1, size >> mip);
            float roughness = mip / (float)(cube.mipmapCount - 1);
            for (int f = 0; f < 6; f++)
            {
                var pixels = new Color[s * s];
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                        pixels[y * s + x] = Cone(Direction((CubemapFace)f, (x + 0.5f) / s, (y + 0.5f) / s), roughness);
                cube.SetPixels(pixels, (CubemapFace)f, mip);
            }
        }
        cube.Apply(false, false);

        var existing = AssetDatabase.LoadAssetAtPath<Cubemap>(EnvPath);
        if (existing != null)
        {
            EditorUtility.CopySerialized(cube, existing);
            UnityEngine.Object.DestroyImmediate(cube);
            EditorUtility.SetDirty(existing);
        }
        else
        {
            AssetDatabase.CreateAsset(cube, EnvPath);
        }
    }

    private static Color Sky(Vector3 d)
    {
        Color haze = new Color(0.31f, 0.285f, 0.365f);
        Color top = new Color(0.030f, 0.027f, 0.038f);
        Color ground = new Color(0.012f, 0.010f, 0.018f);
        Color c = d.y > 0f
            ? Color.Lerp(haze, top, Mathf.Pow(Mathf.Clamp01(d.y), 0.55f))
            : Color.Lerp(haze * 0.5f, ground, Mathf.Clamp01(-d.y * 4f));

        // Ay penceresi: sol ust ondeki genis yumusak alan.
        c += new Color(2.1f, 2.1f, 2.35f) * Lobe(d, new Vector3(-0.55f, 0.75f, -0.35f), 40f);
        // Arkadan mor kenar ve sagdan cok zayif camgobegi.
        c += new Color(0.60f, 0.42f, 1.10f) * Lobe(d, new Vector3(0.25f, 0.32f, 0.92f), 14f);
        c += new Color(0.05f, 0.30f, 0.36f) * Lobe(d, new Vector3(0.95f, 0.18f, 0.10f), 26f);

        // Kemerler arasindan giren dikey isik seritleri: islak zeminde uzun cizgiler verir.
        float az = Mathf.Atan2(d.x, d.z);
        float strip = Mathf.Pow(Mathf.Clamp01(Mathf.Cos(az * 5f + 0.6f)), 22f);
        float band = Mathf.Clamp01(1f - Mathf.Abs(d.y - 0.22f) * 4f) * Mathf.Clamp01(d.z + 0.35f);
        c += new Color(1.05f, 0.92f, 1.45f) * (strip * band);
        c.a = 1f;
        return c;
    }

    private static float Lobe(Vector3 d, Vector3 axis, float sharpness)
        => Mathf.Exp((Vector3.Dot(d, axis.normalized) - 1f) * sharpness);

    private static Color Cone(Vector3 d, float roughness)
    {
        Vector3 t = Vector3.Cross(Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right, d).normalized;
        Vector3 b = Vector3.Cross(d, t);
        float spread = Mathf.Tan(Mathf.Clamp(roughness * roughness * 1.15f + roughness * 0.12f, 0.01f, 1.3f));
        const int count = 64;
        Color sum = Color.clear;
        float weight = 0f;
        for (int i = 0; i < count; i++)
        {
            float r = Mathf.Sqrt((i + 0.5f) / count);
            float a = i * 2.3999632f;
            Vector3 s = (d + (t * Mathf.Cos(a) + b * Mathf.Sin(a)) * (r * spread)).normalized;
            float w = Mathf.Max(0.02f, Vector3.Dot(s, d)) * (1f - 0.6f * r);
            sum += Sky(s) * w;
            weight += w;
        }
        sum /= weight;
        sum.a = 1f;
        return sum;
    }

    private static Vector3 Direction(CubemapFace face, float u, float v)
    {
        float x = u * 2f - 1f;
        float y = v * 2f - 1f;
        Vector3 d = face switch
        {
            CubemapFace.PositiveX => new Vector3(1f, -y, -x),
            CubemapFace.NegativeX => new Vector3(-1f, -y, x),
            CubemapFace.PositiveY => new Vector3(x, 1f, y),
            CubemapFace.NegativeY => new Vector3(x, -1f, -y),
            CubemapFace.PositiveZ => new Vector3(x, -y, 1f),
            _ => new Vector3(-x, -y, -1f)
        };
        return d.normalized;
    }

    // ------------------------------------------------------------------ gurultu

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 974634777);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    private static int Mod(int a, int m) => ((a % m) + m) % m;

    private static float PeriodicNoise(float x, float y, int periodX, int periodY, int seed)
    {
        int xi = Mathf.FloorToInt(x);
        int yi = Mathf.FloorToInt(y);
        float fx = x - xi;
        float fy = y - yi;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int x0 = Mod(xi, periodX);
        int x1 = Mod(xi + 1, periodX);
        int y0 = Mod(yi, periodY);
        int y1 = Mod(yi + 1, periodY);
        return Mathf.Lerp(
            Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx),
            Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
    }

    private static float VoronoiEdge(float u, float v, int cells, int seed, out float id)
    {
        float px = u * cells;
        float py = v * cells;
        int cx = Mathf.FloorToInt(px);
        int cy = Mathf.FloorToInt(py);
        float best = 99f;
        Vector2 nearest = Vector2.zero;
        id = 0f;
        for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
            {
                Vector2 p = Point(cx + i, cy + j, cells, seed);
                float d = (p.x - px) * (p.x - px) + (p.y - py) * (p.y - py);
                if (d >= best) continue;
                best = d;
                nearest = p;
                id = Hash(Mod(cx + i, cells), Mod(cy + j, cells), seed + 5);
            }
        float edge = 99f;
        for (int j = -2; j <= 2; j++)
            for (int i = -2; i <= 2; i++)
            {
                Vector2 p = Point(cx + i, cy + j, cells, seed);
                Vector2 diff = p - nearest;
                if (diff.sqrMagnitude < 1e-6f) continue;
                Vector2 mid = (p + nearest) * 0.5f;
                edge = Mathf.Min(edge, Vector2.Dot(mid - new Vector2(px, py), diff.normalized));
            }
        return Mathf.Max(0f, edge) / cells;
    }

    private static Vector2 Point(int x, int y, int cells, int seed)
    {
        int mx = Mod(x, cells);
        int my = Mod(y, cells);
        return new Vector2(x + 0.12f + 0.76f * Hash(mx, my, seed), y + 0.12f + 0.76f * Hash(mx, my, seed + 1));
    }

    // ------------------------------------------------------------------ yazma

    private static void WritePng(string path, int w, int h, Func<float, float, Color> sample, bool srgb, TextureWrapMode wrap)
    {
        var pixels = new Color[w * h];
        System.Threading.Tasks.Parallel.For(0, h, y =>
        {
            for (int x = 0; x < w; x++) pixels[y * w + x] = sample((x + 0.5f) / w, (y + 0.5f) / h);
        });
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, !srgb);
        tex.SetPixels(pixels);
        tex.Apply(false);
        byte[] bytes = tex.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(tex);

        string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), path);
        if (!File.Exists(full) || !Same(File.ReadAllBytes(full), bytes)) File.WriteAllBytes(full, bytes);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        bool dirty = false;
        if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; dirty = true; }
        if (importer.sRGBTexture != srgb) { importer.sRGBTexture = srgb; dirty = true; }
        if (importer.wrapMode != wrap) { importer.wrapMode = wrap; dirty = true; }
        if (importer.anisoLevel != 4) { importer.anisoLevel = 4; dirty = true; }
        if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
        {
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            dirty = true;
        }
        if (dirty) importer.SaveAndReimport();
    }

    private static bool Same(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
            if (a[i] != b[i]) return false;
        return true;
    }
}
