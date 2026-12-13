#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;

/// <summary>
/// Telemetri sayaclari (gercek olcum, tahmin yok). Kaynaklar PlayerBuildPerf / SlicePerfProbe ile ayni: ProfilerRecorder
/// (Main Thread, Render Thread, GC, bellek, cizim sayaclari, Animators.Update), FrameTimingManager (CPU/GPU kare suresi),
/// Profiler.GetTotal* (bellek) ve sahnedeki Animator / derili cizici sayimi.
/// Veri vermeyen sayac (gecersiz kaydedici, gelistirme disi oynaticida bos cizim sayaclari, desteklenmeyen GPU zamani)
/// "Olculemedi" ve nedeniyle gosterilir; asla sahte 0 yazilmaz.
/// </summary>
public static class DevPerfCounters
{
    public struct Reading
    {
        public string group;
        public string label;
        public string value;   // "Olculemedi" ya da bicimlenmis deger
        public bool ok;
        public string why;     // olculemediyse neden
    }

    private sealed class Rec
    {
        public string group, label, unit, category, marker;
        public ProfilerRecorder r;
        public bool zeroIsValid;   // GC ayirma gibi: 0 gecerli bir olcumdur
        public double scale;       // ham -> gosterim birimi
        public string fmt;
        public bool seenNonZero;
        public int samples;
    }

    private static readonly List<Rec> recs = new List<Rec>();
    private static bool started;
    private static readonly FrameTiming[] timing = new FrameTiming[1];
    private static bool timingOk;
    private static double cpuMs, cpuMainMs, cpuRenderMs, gpuMs;
    private static int timingFrames, timingValidFrames, gpuValidFrames;
    private static float nextSceneCount;
    private static int animators = -1, animatorsEnabled, skinned, skinnedVisible, renderers;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Stop();
        timingOk = false;
        cpuMs = cpuMainMs = cpuRenderMs = gpuMs = 0;
        timingFrames = timingValidFrames = gpuValidFrames = 0;
        nextSceneCount = 0f;
        animators = -1;
    }

    public static bool Started => started;

    private static void Add(string group, string label, ProfilerCategory cat, string marker, string unit, double scale, string fmt, bool zeroIsValid)
    {
        var rec = new Rec
        {
            group = group, label = label, unit = unit, marker = marker, category = cat.Name, scale = scale, fmt = fmt, zeroIsValid = zeroIsValid
        };
        rec.r = ProfilerRecorder.StartNew(cat, marker, 1);
        recs.Add(rec);
    }

    /// <summary>Kaydedicileri baslatir (ilk gosterimde ya da anlik goruntude; sonra acik kalir, maliyeti kucuktur).</summary>
    public static void EnsureStarted()
    {
        if (started) return;
        started = true;
        const double ns = 1e-6, mb = 1.0 / 1048576.0, kb = 1.0 / 1024.0;
        Add("CPU", "Ana iş parçacığı (Main Thread)", ProfilerCategory.Internal, "Main Thread", "ms", ns, "0.00", false);
        Add("CPU", "Render iş parçacığı (Render Thread)", ProfilerCategory.Internal, "Render Thread", "ms", ns, "0.00", false);
        Add("CPU", "Animator güncellemesi (Animators.Update)", ProfilerCategory.Animation, "Animators.Update", "ms", ns, "0.000", true);
        Add("GC", "GC ayırma (bu kare)", ProfilerCategory.Memory, "GC Allocated In Frame", "KB", kb, "0.0", true);
        Add("GC", "GC ayırma sayısı (bu kare)", ProfilerCategory.Memory, "GC Allocation In Frame Count", "", 1, "0", true);
        Add("Çizim", "Draw call", ProfilerCategory.Render, "Draw Calls Count", "", 1, "0", false);
        Add("Çizim", "Batch", ProfilerCategory.Render, "Batches Count", "", 1, "0", false);
        Add("Çizim", "SetPass", ProfilerCategory.Render, "SetPass Calls Count", "", 1, "0", false);
        Add("Çizim", "Üçgen", ProfilerCategory.Render, "Triangles Count", "", 1, "0", false);
        Add("Çizim", "Köşe", ProfilerCategory.Render, "Vertices Count", "", 1, "0", false);
        Add("Bellek", "Toplam kullanılan (Total Used Memory)", ProfilerCategory.Memory, "Total Used Memory", "MB", mb, "0.0", false);
        Add("Bellek", "Toplam ayrılan (Total Reserved Memory)", ProfilerCategory.Memory, "Total Reserved Memory", "MB", mb, "0.0", false);
        Add("Bellek", "GC kullanılan (GC Used Memory)", ProfilerCategory.Memory, "GC Used Memory", "MB", mb, "0.0", false);
        Add("Bellek", "Grafik (Gfx Used Memory)", ProfilerCategory.Memory, "Gfx Used Memory", "MB", mb, "0.0", false);
        Add("Bellek", "Sistem (System Used Memory)", ProfilerCategory.Memory, "System Used Memory", "MB", mb, "0.0", false);
    }

    public static void Stop()
    {
        foreach (Rec r in recs) r.r.Dispose();
        recs.Clear();
        started = false;
    }

    /// <summary>Her karede (Telemetri gosterilirken ya da olcum surerken): kare zamanlarini yakalar, sayaclari izler.</summary>
    public static void Sample()
    {
        EnsureStarted();
        foreach (Rec r in recs)
        {
            if (!r.r.Valid) continue;
            r.samples++;
            if (r.r.LastValue != 0) r.seenNonZero = true;
        }

        // FrameTimingManager: 0 "olculemedi" demektir (SlicePerfProbe ile ayni kural).
        FrameTimingManager.CaptureFrameTimings();
        timingFrames++;
        timingOk = FrameTimingManager.GetLatestTimings(1, timing) == 1;
        if (timingOk)
        {
            cpuMs = timing[0].cpuFrameTime;
            cpuMainMs = timing[0].cpuMainThreadFrameTime;
            cpuRenderMs = timing[0].cpuRenderThreadFrameTime;
            gpuMs = timing[0].gpuFrameTime;
            if (cpuMs > 0) timingValidFrames++;
            if (gpuMs > 0) gpuValidFrames++;
        }

        if (Time.realtimeSinceStartup >= nextSceneCount)
        {
            nextSceneCount = Time.realtimeSinceStartup + 0.5f; // sahne taramasi pahali: yarim saniyede bir
            CountScene();
        }
    }

    private static void CountScene()
    {
        animators = animatorsEnabled = skinned = skinnedVisible = renderers = 0;
        foreach (Animator a in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))
        {
            animators++;
            if (a.isActiveAndEnabled) animatorsEnabled++;
        }
        foreach (SkinnedMeshRenderer s in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
        {
            skinned++;
            if (s.isVisible) skinnedVisible++;
        }
        renderers = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Length;
    }

    private static string N(double v, string fmt) => v.ToString(fmt, CultureInfo.InvariantCulture);

    private static Reading Of(Rec r)
    {
        var x = new Reading { group = r.group, label = r.label };
        if (!r.r.Valid)
        {
            x.value = "Ölçülemedi";
            x.why = "kaydedici geçersiz: '" + r.marker + "' (" + r.category + ") bu oynatıcıda yok";
            return x;
        }
        if (!r.zeroIsValid && !r.seenNonZero)
        {
            x.value = "Ölçülemedi";
            x.why = r.samples == 0 ? "henüz örnek yok" : "sayaç " + r.samples + " karedir veri vermedi (geliştirme dışı oynatıcıda çizim sayaçları boştur)";
            return x;
        }
        if (r.samples == 0) { x.value = "Ölçülemedi"; x.why = "henüz örnek yok"; return x; }
        x.ok = true;
        x.value = N(r.r.LastValue * r.scale, r.fmt) + (r.unit.Length > 0 ? " " + r.unit : "");
        return x;
    }

    private static Reading Timing(string label, double ms, bool anyValid, string missing)
    {
        var x = new Reading { group = "Kare zamanı (FrameTimingManager)", label = label };
        if (!FrameTimingManager.IsFeatureEnabled()) { x.value = "Ölçülemedi"; x.why = "Frame Timing Stats kapalı (Player Settings)"; return x; }
        if (!timingOk || !anyValid || ms <= 0) { x.value = "Ölçülemedi"; x.why = missing; return x; }
        x.ok = true;
        x.value = N(ms, "0.00") + " ms";
        return x;
    }

    private static Reading Mem(string label, long bytes, string why)
    {
        var x = new Reading { group = "Bellek (Profiler API)", label = label };
        if (bytes <= 0) { x.value = "Ölçülemedi"; x.why = why; return x; }
        x.ok = true;
        x.value = N(bytes / 1048576.0, "0.0") + " MB";
        return x;
    }

    private static Reading Count(string label, int v)
    {
        var x = new Reading { group = "Sahne", label = label };
        if (v < 0) { x.value = "Ölçülemedi"; x.why = "henüz sayılmadı"; return x; }
        x.ok = true;
        x.value = v.ToString(CultureInfo.InvariantCulture);
        return x;
    }

    /// <summary>Butun sayaclarin su anki okumasi (gosterim ve anlik goruntu icin).</summary>
    public static List<Reading> Read()
    {
        EnsureStarted();
        var list = new List<Reading>(32);
        foreach (Rec r in recs) list.Add(Of(r));
        list.Add(Timing("CPU kare", cpuMs, timingValidFrames > 0, "zamanlama verisi yok (platform desteklemiyor ya da henüz yakalanmadı)"));
        list.Add(Timing("CPU ana iş parçacığı", cpuMainMs, timingValidFrames > 0, "zamanlama verisi yok"));
        list.Add(Timing("CPU render iş parçacığı", cpuRenderMs, timingValidFrames > 0, "render iş parçacığı zamanı yok (tek iş parçacıklı render ya da desteklenmiyor)"));
        list.Add(Timing("GPU kare", gpuMs, gpuValidFrames > 0, "GPU zamanı desteklenmiyor (grafik API / sürücü)"));
        string memWhy = Profiler.supported ? "Profiler API 0 döndürdü" : "Profiler bu oynatıcıda desteklenmiyor";
        list.Add(Mem("Toplam ayrılmış (GetTotalAllocatedMemoryLong)", Profiler.GetTotalAllocatedMemoryLong(), memWhy));
        list.Add(Mem("Toplam rezerve (GetTotalReservedMemoryLong)", Profiler.GetTotalReservedMemoryLong(), memWhy));
        list.Add(Mem("Mono kullanılan (GetMonoUsedSizeLong)", Profiler.GetMonoUsedSizeLong(), memWhy));
        list.Add(Mem("Mono yığın (GetMonoHeapSizeLong)", Profiler.GetMonoHeapSizeLong(), memWhy));
        list.Add(Count("Animator (toplam)", animators));
        list.Add(Count("Animator (etkin)", animators < 0 ? -1 : animatorsEnabled));
        list.Add(Count("Derili çizici (toplam)", animators < 0 ? -1 : skinned));
        list.Add(Count("Derili çizici (görünen)", animators < 0 ? -1 : skinnedVisible));
        list.Add(Count("Çizici (Renderer, toplam)", animators < 0 ? -1 : renderers));
        return list;
    }

    /// <summary>Metin anlik goruntusu (disa aktarma ve test). Olculemeyenler nedeniyle yazilir.</summary>
    public static string SnapshotText()
    {
        if (animators < 0) CountScene();
        var sb = new StringBuilder();
        string group = null;
        foreach (Reading r in Read())
        {
            if (r.group != group) { group = r.group; sb.Append("## ").Append(group).Append('\n'); }
            sb.Append(r.label).Append(": ").Append(r.value);
            if (!r.ok && !string.IsNullOrEmpty(r.why)) sb.Append(" (").Append(r.why).Append(')');
            sb.Append('\n');
        }
        return sb.ToString();
    }
}
#endif
