using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// UI-02 galeri ve pilot menuleri.
///  - TempoBlade/UI/Bilesen Galerisi: degismis sahneleri kaydetmeyi SORAR, kayitsiz yeni bir sahne acar, galeri nesnesini
///    koyar ve Play'e girer. Uretim sahneleri, prefab'lar ve oyun kaydi degismez; gecici sahne kaydedilmez.
///  - TempoBlade/UI/HUD Olcegi A|B: pilot Can-Tempo olcegini yalniz bu bilgisayarin EditorPrefs'ine yazar (G02: A).
///  - TempoBlade/UI/Tempo HUD/Yeni (P19) | Eski: kilic sayacinin gorunumu; eski 17 sprite guvenli geri donus (EditorPrefs).
///  - CaptureGalleryBatch: izole kopyada batchmode goruntu yakalama (-tbOut &lt;klasor&gt;; -tbCinzel once statik TMP uretir).
/// </summary>
public static class UIGalleryMenu
{
    private const string Root = "TempoBlade/UI/";

    [MenuItem(Root + "Bileşen Galerisi", priority = 10)]
    private static void OpenGallery()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Bileşen Galerisi", "Önce Play'i durdur; galeri kendi geçici sahnesinde açılır.", "Tamam");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; // kullanici vazgecti
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("UIComponentGallery (geçici)").AddComponent<UIComponentGalleryBoot>();
        EditorApplication.isPlaying = true;
    }

    [MenuItem(Root + "HUD Ölçeği/A · Denge", priority = 30)]
    private static void PresetA() => SetPreset(HudScalePreset.Balanced.id);

    [MenuItem(Root + "HUD Ölçeği/B · Can Önde", priority = 31)]
    private static void PresetB() => SetPreset(HudScalePreset.HealthForward.id);

    [MenuItem(Root + "HUD Ölçeği/A · Denge", true)]
    private static bool PresetAValidate() { Menu.SetChecked(Root + "HUD Ölçeği/A · Denge", CurrentId() == HudScalePreset.Balanced.id); return true; }

    [MenuItem(Root + "HUD Ölçeği/B · Can Önde", true)]
    private static bool PresetBValidate() { Menu.SetChecked(Root + "HUD Ölçeği/B · Can Önde", CurrentId() == HudScalePreset.HealthForward.id); return true; }

    private static string CurrentId() => HudScalePreset.ById(EditorPrefs.GetString(HudCoreInstaller.EditorPrefKey, null)).id;

    private static void SetPreset(string id)
    {
        EditorPrefs.SetString(HudCoreInstaller.EditorPrefKey, id);
        HudCoreInstaller.PresetOverride = id;
        Debug.Log("[UI-02] Pilot HUD ölçeği: " + HudScalePreset.ById(id).label + " (sonraki oda/sahne yüklemesinde uygulanır).");
    }

    [MenuItem(Root + "Tempo HUD/Yeni (P19 · forma bağlı)", priority = 40)]
    private static void TempoNew() => SetTempoLook(false);

    [MenuItem(Root + "Tempo HUD/Eski (güvenli geri dönüş)", priority = 41)]
    private static void TempoOld() => SetTempoLook(true);

    [MenuItem(Root + "Tempo HUD/Yeni (P19 · forma bağlı)", true)]
    private static bool TempoNewValidate() { Menu.SetChecked(Root + "Tempo HUD/Yeni (P19 · forma bağlı)", !EditorPrefs.GetBool(HudCoreInstaller.LegacyTempoPrefKey, false)); return true; }

    [MenuItem(Root + "Tempo HUD/Eski (güvenli geri dönüş)", true)]
    private static bool TempoOldValidate() { Menu.SetChecked(Root + "Tempo HUD/Eski (güvenli geri dönüş)", EditorPrefs.GetBool(HudCoreInstaller.LegacyTempoPrefKey, false)); return true; }

    private static void SetTempoLook(bool legacy)
    {
        EditorPrefs.SetBool(HudCoreInstaller.LegacyTempoPrefKey, legacy);
        HudCoreInstaller.LegacyTempoOverride = legacy;
        Debug.Log("[UI-02B] Tempo HUD: " + (legacy ? "eski görünüm (17 sprite)" : "yeni P19 forma bağlı görünüm") + " (sonraki oda/sahne yüklemesinde uygulanır).");
    }

    // ---------------------------------------------------------------- batch yakalama

    private struct Shot
    {
        public string file;
        public UIComponentGallery.Page page;
        public bool nineSlice;
    }

    /// <summary>
    /// Izole kopyada: Unity -batchmode -executeMethod UIGalleryMenu.CaptureGalleryBatch -tbOut &lt;klasor&gt;.
    /// Yeni bos sahnede (kaydedilmez) her sayfayi 1920x1080 RenderTexture'a cizer ve PNG yazar.
    /// </summary>
    public static void CaptureGalleryBatch()
    {
        string outDir = ArgValue("-tbOut") ?? Path.Combine(Directory.GetCurrentDirectory(), "Temp/ui02-galeri");
        Directory.CreateDirectory(outDir);
        var shots = new List<Shot>();
        foreach (UIComponentGallery.Page p in Enum.GetValues(typeof(UIComponentGallery.Page)))
            shots.Add(new Shot { file = $"{(int)p + 1:00}-{p}", page = p });
        shots.Add(new Shot { file = "01-Paneller-9slice", page = UIComponentGallery.Page.Paneller, nineSlice = true });

        var written = new List<string>();
        string error = null, cinzelMissing = "", cinzelGlyphs = "";
        try
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tbCinzel") >= 0)
            {
                cinzelMissing = CinzelFontAssetBuilder.Build(out int g);
                cinzelGlyphs = g.ToString();
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            UIFractureDirector.SettingOverride = 1f;
            UITween.FrozenTime = 2.35f;
            UITween.PushShaderTime(2.35f);
            foreach (var s in shots) written.Add(CaptureOne(s, outDir));
        }
        catch (Exception e) { error = e.ToString(); Debug.LogException(e); }
        finally
        {
            TempoFrame.UseNineSliceFallback = false;
            UIFractureDirector.SettingOverride = float.NaN;
            UITween.FrozenTime = float.NaN;
        }
        Debug.Log("TB_RESULT " + JsonUtility.ToJson(new Result
        {
            ok = error == null, files = written.ToArray(), error = error ?? "", cinzelGlyphs = cinzelGlyphs, cinzelMissing = cinzelMissing,
            cinzelStatic = Resources.Load<TMPro.TMP_FontAsset>("Fonts/SDF/Cinzel SDF") != null
        }));
        EditorApplication.Exit(error == null ? 0 : 1);
    }

    [Serializable]
    private class Result { public bool ok; public string[] files; public string error; public string cinzelGlyphs, cinzelMissing; public bool cinzelStatic; }

    private static string CaptureOne(Shot s, string outDir)
    {
        TempoFrame.UseNineSliceFallback = s.nineSlice;

        var camGo = new GameObject("GalleryCaptureCamera");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.orthographic = true;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        rt.Create();
        cam.targetTexture = rt;

        var gallery = UIComponentGallery.Create(s.page, cam);
        Canvas.ForceUpdateCanvases();
        TempoFrame.RefreshAll();
        Canvas.ForceUpdateCanvases();

        Render(cam, rt);
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        string path = Path.Combine(outDir, s.file + ".png");
        File.WriteAllBytes(path, tex.EncodeToPNG());

        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(gallery.gameObject);
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(camGo);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
        return path.Replace('\\', '/');
    }

    private static void Render(Camera cam, RenderTexture rt)
    {
        if (GraphicsSettings.currentRenderPipeline != null)
        {
            var single = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, single)) { RenderPipeline.SubmitRenderRequest(cam, single); return; }
            var standard = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, standard)) { RenderPipeline.SubmitRenderRequest(cam, standard); return; }
        }
        cam.Render();
    }

    private static string ArgValue(string key)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == key) return args[i + 1];
        return null;
    }
}
