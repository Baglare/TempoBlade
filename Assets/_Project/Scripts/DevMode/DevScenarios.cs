#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections.Generic;

/// <summary>
/// Inceleme senaryolari: bilinen M/K sorunlarini tek tikla yeniden uretme ve olcme. Her senaryoyu ilgili kategori
/// kaydeder (Register); Genel sekmesi listeler. Senaryo sorunu duzeltmez: kurulumu yapar, olcumu baslatir, sonucu
/// olay kaydina ve paneline yazar.
/// </summary>
public static class DevScenarios
{
    public sealed class Scenario
    {
        public string id;          // or. "M03-tuzakci"
        public string title;       // panelde
        public string what;        // ne kurar, neyi olcer
        public Func<string> run;   // calistir; donus: durum/sonuc ya da hata nedeni
        public Func<string> status; // canli olcum ozeti (null olabilir)
    }

    private static readonly List<Scenario> all = new List<Scenario>();
    private static string lastResult = "";

    public static IReadOnlyList<Scenario> All => all;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all.Clear(); lastResult = ""; }

    public static void Register(Scenario s)
    {
        all.RemoveAll(x => x.id == s.id);
        all.Add(s);
    }

    public static Scenario Find(string id) => all.Find(x => x.id == id);

    /// <summary>Senaryoyu calistirir (test oturumu gerekir); sonucu doner.</summary>
    public static string Run(string id)
    {
        Scenario s = Find(id);
        if (s == null) return "Senaryo yok: " + id;
        if (!DevSession.Mutable(out string why)) return why;
        DevScenarioBaseline.Begin(id); // onceki senaryonun gecici durumu geri alinir, taban cizgisi alinir
        DevScenarioGuard.Watch(id, 180f);
        string r;
        try { r = s.run(); }
        catch (Exception e) { r = "Hata: " + e.Message; UnityEngine.Debug.LogException(e); }
        DevEventLog.Add(DevEventLog.Cat.Dev, "Senaryo " + s.id + ": " + r);
        lastResult = s.id + ": " + r;
        return r;
    }

    /// <summary>Son senaryonun biraktigi gecici durumu geri alir (silah, kademe, bagisiklik, hiz, denge, tohum, kukla, abonelikler).</summary>
    public static void Teardown(string why = "elle") => DevScenarioBaseline.Restore(why);

    internal static void Draw()
    {
        DevGui.Sec("İnceleme senaryoları (M/K)");
        if (all.Count == 0) { DevGui.Note("Kayıtlı senaryo yok."); return; }
        DevGui.Note("Senaryo sorunu düzeltmez: gerçek odada kurar, ölçümü başlatır, sonucu olay kaydına yazar.");
        foreach (Scenario s in all)
        {
            DevGui.BeginBox();
            UnityEngine.GUILayout.BeginHorizontal();
            UnityEngine.GUILayout.Label(s.title, DevGui.Body);
            if (DevGui.MutBtn("Kur ve ölç", 96)) Run(s.id);
            UnityEngine.GUILayout.EndHorizontal();
            DevGui.Note(s.what);
            if (s.status != null)
            {
                string st = null;
                try { st = s.status(); } catch (Exception e) { st = "ölçüm hatası: " + e.Message; }
                if (!string.IsNullOrEmpty(st)) UnityEngine.GUILayout.Label(st, DevGui.Mono);
            }
            DevGui.EndBox();
        }
        if (lastResult.Length > 0) DevGui.Note("Son: " + lastResult);
    }
}
#endif
