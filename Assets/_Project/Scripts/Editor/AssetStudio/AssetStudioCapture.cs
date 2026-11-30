using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Asset Studio: batchmode'da (grafik aygitli, -nographics OLMADAN) gercek URP render'ini PNG'ye yazar.
///
/// Yol: RenderPipeline.SubmitRenderRequest + UniversalRenderPipeline.SingleCameraRequest (URP 17.6'da
/// desteklenir; yoksa StandardRequest, URP yoksa Camera.Render). Sonuc RenderTexture -> ReadPixels -> EncodeToPNG.
///
/// Projenin varsayilan renderer'i URP 2D Renderer'dir; 3D isikli goruntu icin kamera, renderer listesindeki
/// ilk Universal (3D) renderer'a alinir (Iso3DCamera ile ayni kural).
///
/// Sahne kaydetmez, proje ayari degistirmez. Duman testi gecici bos sahnede calisir; izole kopyada
/// Tools/AssetStudio/unity/isolated.py run --method AssetStudioCapture.SmokeBatch ile cagrilir.
/// </summary>
public static class AssetStudioCapture
{
    /// <summary>Bir yakalamanin sonucu ve basit piksel olcumleri.</summary>
    public class CaptureInfo
    {
        public bool ok;
        public string path;
        public string method;        // SingleCameraRequest / StandardRequest / CameraRender
        public int width;
        public int height;
        public float meanLuma;       // 0-1
        public float lumaStdDev;     // 0-1
        public float coverage;       // arka plandan belirgin farkli piksellerin orani
        public string centerPixel;   // goruntu ortasindaki pikselin rengi (#RRGGBB, PNG/sRGB)
        public string error;
    }

    /// <summary>Projenin kok klasoru (Assets'in ustu). Izole kopyada kopyanin kokudur.</summary>
    public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

    /// <summary>
    /// Kamerayi w x h boyutunda gercek render hattiyla cizer ve pngPath'e yazar.
    /// pngPath goreliyse proje kokune gore cozulur. Kameranin targetTexture'i degistirilmez.
    /// </summary>
    public static CaptureInfo CaptureCamera(Camera cam, int w, int h, string pngPath)
        => CaptureCamera(cam, w, h, pngPath, 1);

    /// <summary>
    /// warmupRenders: asil yakalamadan once atilan render sayisi. DOGRULANDI (izole kopya, D3D12, URP 17.6):
    /// ayni karede yeni olusturulan malzemelerle ILK render bayat malzeme verisi kullanir (iki Lit
    /// malzemeden ikincisi birincinin rengiyle cizildi); ikinci render dogrudur. Varsayilan 1.
    /// </summary>
    public static CaptureInfo CaptureCamera(Camera cam, int w, int h, string pngPath, int warmupRenders)
    {
        var info = new CaptureInfo { width = w, height = h };
        if (cam == null) { info.error = "kamera yok"; return info; }
        if (w <= 0 || h <= 0) { info.error = "gecersiz boyut"; return info; }
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            info.error = "grafik aygiti yok (-nographics ile mi acildi?)";
            return info;
        }

        if (!Path.IsPathRooted(pngPath)) pngPath = Path.Combine(ProjectRoot, pngPath);
        info.path = pngPath.Replace('\\', '/');

        // sRGB hedef: dogrusal renk uzayli projede de PNG'ye gama dogru yazilir.
        var desc = new RenderTextureDescriptor(w, h, GraphicsFormat.R8G8B8A8_SRGB, 24)
        {
            msaaSamples = 1,
            sRGB = true,
        };
        var rt = new RenderTexture(desc) { name = "AssetStudioCapture" };
        rt.Create();

        RenderTexture prevActive = RenderTexture.active;
        Texture2D tex = null;
        try
        {
            for (int i = 0; i < warmupRenders; i++) Render(cam, rt);
            info.method = Render(cam, rt);

            RenderTexture.active = rt;
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            tex.Apply(false, false);

            Measure(tex, cam.backgroundColor, info);

            string dir = Path.GetDirectoryName(pngPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(pngPath, tex.EncodeToPNG());
            info.ok = true;
        }
        catch (Exception e)
        {
            info.error = e.GetType().Name + ": " + e.Message;
        }
        finally
        {
            RenderTexture.active = prevActive;
            if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
        return info;
    }

    /// <summary>
    /// Kamerayi cizer ve pikselleri Texture2D olarak dondurur (dosya yazmaz; serit/kolaj kurmak icin).
    /// Cagiran dokuyu DestroyImmediate ile birakir. Grafik aygiti yoksa null.
    /// </summary>
    public static Texture2D CaptureTexture(Camera cam, int w, int h, int warmupRenders = 1)
    {
        if (cam == null || w <= 0 || h <= 0 || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
        var desc = new RenderTextureDescriptor(w, h, GraphicsFormat.R8G8B8A8_SRGB, 24) { msaaSamples = 1, sRGB = true };
        var rt = new RenderTexture(desc) { name = "AssetStudioCapture" };
        rt.Create();
        RenderTexture prevActive = RenderTexture.active;
        try
        {
            for (int i = 0; i < warmupRenders; i++) Render(cam, rt);
            Render(cam, rt);
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            tex.Apply(false, false);
            return tex;
        }
        finally
        {
            RenderTexture.active = prevActive;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }

    /// <summary>Dokuyu PNG olarak yazar (goreli yol proje kokune gore); yazilan tam yolu dondurur.</summary>
    public static string WritePng(Texture2D tex, string pngPath)
    {
        if (!Path.IsPathRooted(pngPath)) pngPath = Path.Combine(ProjectRoot, pngPath);
        string dir = Path.GetDirectoryName(pngPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllBytes(pngPath, tex.EncodeToPNG());
        return pngPath.Replace('\\', '/');
    }

    /// <summary>Etkin hatta gore render ister; kullanilan yolun adini dondurur.</summary>
    private static string Render(Camera cam, RenderTexture rt)
    {
        if (GraphicsSettings.currentRenderPipeline != null)
        {
            var single = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, single))
            {
                RenderPipeline.SubmitRenderRequest(cam, single);
                return "SingleCameraRequest";
            }

            var standard = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, standard))
            {
                RenderPipeline.SubmitRenderRequest(cam, standard);
                return "StandardRequest";
            }
        }

        // Yerlesik hat ya da istek desteklenmiyor: klasik yol.
        RenderTexture prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prev;
        return "CameraRender";
    }

    private static void Measure(Texture2D tex, Color background, CaptureInfo info)
    {
        Color32[] px = tex.GetPixels32();
        if (px.Length == 0) return;
        Color bg = background; // kamera rengi sRGB degeri olarak girilir; PNG de sRGB
        double sum = 0, sumSq = 0;
        int differ = 0;
        for (int i = 0; i < px.Length; i++)
        {
            float r = px[i].r / 255f, g = px[i].g / 255f, b = px[i].b / 255f;
            float l = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            sum += l;
            sumSq += l * l;
            float d = Mathf.Abs(r - bg.r) + Mathf.Abs(g - bg.g) + Mathf.Abs(b - bg.b);
            if (d > 0.08f) differ++;
        }
        double mean = sum / px.Length;
        info.meanLuma = (float)mean;
        info.lumaStdDev = (float)Math.Sqrt(Math.Max(0.0, sumSq / px.Length - mean * mean));
        info.coverage = differ / (float)px.Length;
        Color32 c = px[(tex.height / 2) * tex.width + tex.width / 2];
        info.centerPixel = "#" + ColorUtility.ToHtmlStringRGB(c);
    }

    /// <summary>URP renderer listesindeki ilk Universal (3D) renderer'in sirasi; yoksa -1.</summary>
    public static int FindUniversalRendererIndex()
    {
        if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp) return -1;
        var list = urp.rendererDataList;
        for (int i = 0; i < list.Length; i++)
            if (list[i] is UniversalRendererData) return i;
        return -1;
    }

    /// <summary>Kamerayi 3D (Universal) renderer'a alir; bulunan sirayi dondurur (-1: degismedi).</summary>
    public static int UseUniversalRenderer(Camera cam)
    {
        int index = FindUniversalRendererIndex();
        var extra = cam.GetUniversalAdditionalCameraData();
        extra.renderType = CameraRenderType.Base;
        extra.renderPostProcessing = false;
        if (index >= 0) extra.SetRenderer(index);
        return index;
    }

    /// <summary>
    /// Duman testi: gecici bos sahnede kup + zemin + isik + kamera kurar, Docs/AssetStudio/onizleme/unity/_duman.png
    /// yazar (proje kokune gore; izole kopyada kopyanin icine), "TB_RESULT {json}" basar.
    /// Basarisizsa EditorApplication.Exit(3) ile cikar. Istege bagli arguman: -tbOut &lt;png yolu&gt;.
    /// </summary>
    public static void SmokeBatch()
    {
        string outPath = ArgValue("-tbOut") ?? "Docs/AssetStudio/onizleme/unity/_duman.png";
        CaptureInfo info;
        int rendererIndex = -1;
        string shaderName = null, cubeColor = null;
        string pipeline = GraphicsSettings.currentRenderPipeline != null
            ? GraphicsSettings.currentRenderPipeline.GetType().Name : "Builtin";

        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "DumanKup";
            cube.transform.SetPositionAndRotation(new Vector3(0f, 0.75f, 0f), Quaternion.Euler(20f, 40f, 10f));
            cube.GetComponent<Renderer>().sharedMaterial = MakeMaterial(lit, new Color(0.545f, 0.361f, 0.965f)); // #8B5CF6

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "DumanZemin";
            ground.transform.localScale = new Vector3(0.6f, 1f, 0.6f);
            ground.GetComponent<Renderer>().sharedMaterial = MakeMaterial(lit, new Color(0.16f, 0.16f, 0.16f)); // #292929

            var lightGo = new GameObject("DumanIsik", typeof(Light));
            var light = lightGo.GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            light.color = new Color(0.95f, 0.93f, 1f);
            light.shadows = LightShadows.Soft;
            // Isik kamera tarafindan, sol ustten gelir: kameranin gordugu yuzler aydinlik olsun.
            lightGo.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.6f, 0f) - new Vector3(-1.5f, 5f, -4f));

            var camGo = new GameObject("DumanKamera", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.039f, 0.039f, 0.039f, 1f); // #0A0A0A
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 50f;
            camGo.transform.position = new Vector3(2.4f, 2.2f, -3.2f);
            camGo.transform.LookAt(new Vector3(0f, 0.6f, 0f));
            rendererIndex = UseUniversalRenderer(cam);

            var cubeMat = cube.GetComponent<Renderer>().sharedMaterial;
            shaderName = cubeMat != null && cubeMat.shader != null ? cubeMat.shader.name : "yok";
            if (cubeMat != null && cubeMat.HasProperty("_BaseColor"))
                cubeColor = "#" + ColorUtility.ToHtmlStringRGB(cubeMat.GetColor("_BaseColor"));

            info = CaptureCamera(cam, 512, 512, outPath);
            if (info.ok && (info.coverage < 0.02f || info.lumaStdDev < 0.01f))
            {
                info.ok = false;
                info.error = "goruntu bos ya da tek renk gorunuyor";
            }
            // Ortadaki piksel mor kuptur: malzeme rengi gercekten ulasti mi (mavi > yesil)?
            if (info.ok && ColorUtility.TryParseHtmlString(info.centerPixel, out Color mid) && !(mid.b > mid.g + 0.05f))
            {
                info.ok = false;
                info.error = "kup rengi goruntuye ulasmadi (orta piksel " + info.centerPixel + ")";
            }
        }
        catch (Exception e)
        {
            info = new CaptureInfo { error = e.GetType().Name + ": " + e.Message };
        }

        var sb = new StringBuilder();
        sb.Append('{');
        Json(sb, "step", "AssetStudioCapture.SmokeBatch"); sb.Append(',');
        Json(sb, "ok", info.ok); sb.Append(',');
        Json(sb, "path", info.path); sb.Append(',');
        Json(sb, "method", info.method); sb.Append(',');
        Json(sb, "pipeline", pipeline); sb.Append(',');
        Json(sb, "rendererIndex", rendererIndex); sb.Append(',');
        Json(sb, "shader", shaderName); sb.Append(',');
        Json(sb, "cubeBaseColor", cubeColor); sb.Append(',');
        Json(sb, "centerPixel", info.centerPixel); sb.Append(',');
        Json(sb, "graphics", SystemInfo.graphicsDeviceType.ToString()); sb.Append(',');
        Json(sb, "colorSpace", PlayerSettings.colorSpace.ToString()); sb.Append(',');
        Json(sb, "width", info.width); sb.Append(',');
        Json(sb, "height", info.height); sb.Append(',');
        Json(sb, "meanLuma", info.meanLuma); sb.Append(',');
        Json(sb, "lumaStdDev", info.lumaStdDev); sb.Append(',');
        Json(sb, "coverage", info.coverage); sb.Append(',');
        Json(sb, "error", info.error);
        sb.Append('}');
        Result(sb.ToString());

        if (!info.ok) EditorApplication.Exit(3);
    }

    /// <summary>Kosucunun ayikladigi sonuc satirini yigin izi olmadan yazar.</summary>
    public static void Result(string json)
    {
        Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "TB_RESULT {0}", json);
    }

    private static Material MakeMaterial(Shader shader, Color color)
    {
        var m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
        return m;
    }

    private static string ArgValue(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
        return null;
    }

    private static void Json(StringBuilder sb, string key, string value)
    {
        sb.Append('"').Append(key).Append("\":");
        if (value == null) { sb.Append("null"); return; }
        sb.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }

    private static void Json(StringBuilder sb, string key, bool value)
    {
        sb.Append('"').Append(key).Append("\":").Append(value ? "true" : "false");
    }

    private static void Json(StringBuilder sb, string key, int value)
    {
        sb.Append('"').Append(key).Append("\":").Append(value.ToString(CultureInfo.InvariantCulture));
    }

    private static void Json(StringBuilder sb, string key, float value)
    {
        sb.Append('"').Append(key).Append("\":").Append(value.ToString("0.####", CultureInfo.InvariantCulture));
    }
}
