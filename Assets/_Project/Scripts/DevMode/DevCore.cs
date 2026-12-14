#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>Developer Mode ciktilarinin (disa aktarma, kayit, rapor) klasoru. Asla oyuncunun kayit klasoru degildir.</summary>
public static class DevPaths
{
    public static string OutputDir
    {
        get
        {
            string dir = Path.Combine(Application.persistentDataPath, "DevMode");
            // Guvenlik: kayit klasorunun icine dusuyorsa (beklenmez) gecici klasore yazilir.
            string save = Path.GetFullPath(SaveManager.RealSaveDirectory).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            if (Path.GetFullPath(dir).StartsWith(save, StringComparison.OrdinalIgnoreCase))
                dir = Path.Combine(Path.GetTempPath(), "TempoBladeDevMode");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string Stamp() => DateTime.Now.ToString("yyyyMMdd-HHmmss");

    public static string Write(string fileName, string content)
    {
        string path = Path.Combine(OutputDir, fileName);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }
}

/// <summary>
/// Gecici canli dengeleme: DevTuningLedger'in Unity tarafi. Her parametre bir okuyucu ve yazici ile kaydedilir; uygula /
/// geri al gercek degere yazar. Gercek asset'e (ScriptableObject) yazilan gecici deger, editorde Play bitmeden ve
/// build'de cikista ozgun degerine geri yazilir (DevModeRoot). Disa aktarma yalniz DevPaths'e dosya yazar.
/// </summary>
public static class DevTuning
{
    public static readonly DevTuningLedger Ledger = new DevTuningLedger();
    private static readonly Dictionary<string, Action<float>> writers = new Dictionary<string, Action<float>>();
    private static readonly Dictionary<string, Func<float>> readers = new Dictionary<string, Func<float>>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Ledger.RevertAllRows();
        writers.Clear();
        readers.Clear();
    }

    /// <summary>Parametreyi deftere alir (ozgun deger su anki gercek degerdir). Yazici null olamaz.</summary>
    public static DevTuningLedger.Row Track(string key, string label, string source, Func<float> get, Action<float> set)
    {
        DevTuningLedger.Row r = Ledger.Track(key, label, source, get());
        writers[key] = set;
        readers[key] = get;
        return r;
    }

    public static float Read(string key) => readers.TryGetValue(key, out Func<float> g) ? g() : float.NaN;

    public static bool Apply(string key, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (!writers.TryGetValue(key, out Action<float> w)) { reason = "Parametre kayıtlı değil: " + key; return false; }
        float v = Ledger.Apply(key);
        w(v);
        DevEventLog.Add(DevEventLog.Cat.Dev, "Denge uygulandı: " + key + " = " + v.ToString("0.####"));
        return true;
    }

    /// <summary>Ozgun degere doner (salt okunurda da izinlidir: yalniz geri alir).</summary>
    public static void Revert(string key)
    {
        if (!writers.TryGetValue(key, out Action<float> w)) return;
        w(Ledger.Revert(key));
    }

    public static int RevertAll()
    {
        List<DevTuningLedger.Row> mod = Ledger.Modified();
        foreach (DevTuningLedger.Row r in mod)
            if (writers.TryGetValue(r.key, out Action<float> w))
            {
                try { w(r.original); } catch (Exception e) { Debug.LogError("[DevMode] Geri yazilamadi " + r.key + ": " + e.Message); }
            }
        Ledger.RevertAllRows();
        if (mod.Count > 0) DevEventLog.Add(DevEventLog.Cat.Dev, "Geçici denge değerleri geri alındı: " + mod.Count);
        return mod.Count;
    }

    public static string Export()
    {
        string stamp = DevPaths.Stamp();
        string profile = DevSession.IsTest ? DevSession.KindLabel(DevSession.Kind) : "inceleme";
        string time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        string json = DevPaths.Write("denge-" + stamp + ".json", Ledger.ExportJson(BuildInfo.Label, profile, time));
        DevPaths.Write("denge-" + stamp + ".md", Ledger.ExportMarkdown(BuildInfo.Label, profile, time));
        DevEventLog.Add(DevEventLog.Cat.Dev, "Denge dışa aktarıldı: " + json);
        return json;
    }
}

/// <summary>Filtrelenebilir olay kaydi: savas olgulari (CombatCore), Developer Mode islemleri ve sistem notlari.</summary>
public static class DevEventLog
{
    public enum Cat { Savas, Dev, AI, Sistem, Hikaye, Telemetri }

    public struct Entry
    {
        public float real;     // Time.realtimeSinceStartup
        public float game;     // Time.time
        public int frame;
        public Cat cat;
        public string text;
    }

    private const int Capacity = 2000;
    private static readonly List<Entry> entries = new List<Entry>(Capacity);
    private static bool listening;
    public static int Version { get; private set; }

    public static IReadOnlyList<Entry> Entries => entries;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { entries.Clear(); listening = false; Version = 0; }

    internal static void EnsureListening()
    {
        if (listening) return;
        listening = true;
        CombatCore.AddFactListener(OnFact);
    }

    private static void OnFact(CombatFact f)
    {
        string who = f.enemyId != 0 ? " düşman#" + f.enemyId : "";
        string threat = f.threatId != 0 ? " tehdit#" + f.threatId : "";
        string mag = f.magnitude != 0f ? " " + f.magnitude.ToString("0.##") : "";
        Add(Cat.Savas, (f.IsPrimary ? "" : "  └ ") + f.kind + (f.relocationDodge ? " (İkiz Geçiş)" : "") + mag + who + threat + (f.subject != null ? " · " + SubjectName(f.subject) : ""));
    }

    private static string SubjectName(object o)
    {
        if (o is UnityEngine.Object u) return u != null ? u.name : "(yok)";
        return o.GetType().Name;
    }

    public static void Add(Cat cat, string text)
    {
        if (entries.Count >= Capacity) entries.RemoveRange(0, Capacity / 4);
        entries.Add(new Entry { real = Time.realtimeSinceStartup, game = Time.time, frame = Time.frameCount, cat = cat, text = text });
        Version++;
    }

    public static void Clear() { entries.Clear(); Version++; }

    public static string Dump()
    {
        var sb = new StringBuilder();
        foreach (Entry e in entries)
            sb.Append(e.real.ToString("F3")).Append('\t').Append(e.game.ToString("F3")).Append('\t').Append(e.frame).Append('\t')
              .Append(e.cat).Append('\t').Append(e.text).Append('\n');
        return sb.ToString();
    }
}

/// <summary>
/// Ortak zaman kontrolu (yalniz test oturumunda): duraklat, yavaslat/hizlandir (HitStopManager.DevBaseScale) ve kare
/// ilerletme. Kare ilerletme: oyun durur; her adimda tam bir kare, sabit oyun suresiyle (Time.captureDeltaTime) ilerler.
/// Bir sonraki karenin Time.deltaTime'i ve fizik adimlari kare basinda belirlendigi icin acma/kapama karenin SONUNDA
/// (en gec LateUpdate) yapilir: ilerleyen kare butun Update'leri durmamis gorur.
/// </summary>
public static class DevTime
{
    public static bool Paused { get; private set; }
    public static float Speed { get; private set; } = 1f;
    public static float StepSeconds = 1f / 60f;
    public static int StepsDone { get; private set; }
    public static float LastStepGameAdvance { get; private set; }
    private static int pendingSteps;
    private static bool stepping;
    private static float stepStartGameTime;
    private static UnityEngine.Object owner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Paused = false; Speed = 1f; StepsDone = 0; pendingSteps = 0; stepping = false; owner = null; LastStepGameAdvance = 0f;
    }

    internal static void Bind(UnityEngine.Object o) { owner = o; }

    public static bool SetPaused(bool pause, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        Paused = pause;
        if (pause) GamePause.Hold(owner);
        else { GamePause.Release(owner); Time.captureDeltaTime = 0f; }
        return true;
    }

    public static bool SetSpeed(float s, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        Speed = Mathf.Clamp(s, 0.05f, 4f);
        HitStopManager.EnsureInstance();
        HitStopManager.DevBaseScale = Speed;
        DevEventLog.Add(DevEventLog.Cat.Dev, "Oyun hızı ×" + Speed.ToString("0.##"));
        return true;
    }

    public static bool Step(int frames, out string reason)
    {
        if (!DevSession.Mutable(out reason)) return false;
        if (!Paused) { reason = "Önce duraklat."; return false; }
        pendingSteps += Mathf.Max(1, frames);
        return true;
    }

    /// <summary>DevModeRoot.LateUpdate (en son) cagirir.</summary>
    internal static void LateTick()
    {
        // Sahne yuklenince GamePause kayitlari temizlenir: duraklatma istegi surer.
        if (Paused && !stepping && !GamePause.IsPaused) GamePause.Hold(owner);
        if (stepping)
        {
            // Ilerleyen kare bitti: yeniden durdur.
            LastStepGameAdvance = Time.time - stepStartGameTime;
            StepsDone++;
            stepping = false;
            if (pendingSteps <= 0)
            {
                Time.captureDeltaTime = 0f;
                GamePause.Hold(owner);
                return;
            }
        }
        if (pendingSteps > 0 && Paused)
        {
            pendingSteps--;
            stepping = true;
            stepStartGameTime = Time.time;
            Time.captureDeltaTime = StepSeconds;
            GamePause.Release(owner);
            if (Time.timeScale == 0f) Time.timeScale = Speed; // baska bir sahip tutmuyorsa
        }
    }

    /// <summary>Test oturumu disinda (or. donus) normale cevirir.</summary>
    public static void ResetAll()
    {
        if (Paused) GamePause.Release(owner);
        Paused = false;
        pendingSteps = 0;
        stepping = false;
        Time.captureDeltaTime = 0f;
        Speed = 1f;
        HitStopManager.DevBaseScale = 1f;
    }
}

/// <summary>
/// Oyun alani ustune cizim (yalniz OnGUI Repaint icinde): oynanis duzlemi noktalarini IsoView ile ekrana cevirir.
/// Hitbox/hurtbox/menzil gosterimleri gercek collider ve saldiri verisinden cizer; cizim oynanisa etki etmez.
/// </summary>
public static class DevDraw
{
    private static Material mat;

    private static bool Begin()
    {
        if (Event.current == null || Event.current.type != EventType.Repaint) return false;
        if (mat == null)
        {
            // Sprites/Default build'de TempoBuild.ShaderKeeps ile korunur (Hidden/Internal-Colored korunmaz).
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Hidden/Internal-Colored");
            if (sh == null) return false;
            mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_Cull", 0);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        }
        mat.SetPass(0);
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0); // GUI ekseni: y asagi
        return true;
    }

    private static Vector2 ToGui(Vector2 gameplay, out bool visible)
    {
        Vector3 s = IsoView.GameplayToScreen(gameplay);
        visible = s.z > 0f;
        return new Vector2(s.x, Screen.height - s.y);
    }

    public static void Polyline(IList<Vector2> gameplayPoints, Color c, bool closed)
    {
        if (gameplayPoints == null || gameplayPoints.Count < 2 || !Begin()) return;
        GL.Begin(GL.LINES);
        GL.Color(c);
        int n = gameplayPoints.Count;
        for (int i = 0; i < (closed ? n : n - 1); i++)
        {
            Vector2 a = ToGui(gameplayPoints[i], out bool va);
            Vector2 b = ToGui(gameplayPoints[(i + 1) % n], out bool vb);
            if (!va || !vb) continue;
            GL.Vertex3(a.x, a.y, 0f);
            GL.Vertex3(b.x, b.y, 0f);
        }
        GL.End();
        GL.PopMatrix();
    }

    private static readonly List<Vector2> buf = new List<Vector2>(64);

    public static void Line(Vector2 a, Vector2 b, Color c)
    {
        buf.Clear(); buf.Add(a); buf.Add(b);
        Polyline(buf, c, false);
    }

    public static void Circle(Vector2 center, float radius, Color c, int segments = 40)
    {
        buf.Clear();
        for (int i = 0; i < segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            buf.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
        Polyline(buf, c, true);
    }

    /// <summary>Yay (merkez, yon, toplam aci derece, yaricap); iki kenar da cizilir.</summary>
    public static void Arc(Vector2 center, Vector2 dir, float degrees, float radius, Color c, int segments = 24)
    {
        buf.Clear();
        buf.Add(center);
        float baseAng = Mathf.Atan2(dir.y, dir.x);
        float half = degrees * 0.5f * Mathf.Deg2Rad;
        for (int i = 0; i <= segments; i++)
        {
            float a = baseAng - half + (2f * half) * i / segments;
            buf.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
        Polyline(buf, c, true);
    }

    public static void Box(Vector2 center, Vector2 size, float angleDeg, Color c)
    {
        buf.Clear();
        Quaternion q = Quaternion.Euler(0, 0, angleDeg);
        Vector2 h = size * 0.5f;
        buf.Add(center + (Vector2)(q * new Vector2(-h.x, -h.y)));
        buf.Add(center + (Vector2)(q * new Vector2(h.x, -h.y)));
        buf.Add(center + (Vector2)(q * new Vector2(h.x, h.y)));
        buf.Add(center + (Vector2)(q * new Vector2(-h.x, h.y)));
        Polyline(buf, c, true);
    }

    /// <summary>2D collider'in gercek seklini cizer (daire, kutu, kapsul yaklasik, poligon).</summary>
    public static void Collider(Collider2D col, Color c)
    {
        if (col == null || !col.enabled) return;
        Transform t = col.transform;
        switch (col)
        {
            case CircleCollider2D cc:
                Circle(t.TransformPoint(cc.offset), cc.radius * Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y)), c);
                break;
            case BoxCollider2D bc:
                Box(t.TransformPoint(bc.offset), Vector2.Scale(bc.size, (Vector2)t.lossyScale), t.eulerAngles.z, c);
                break;
            case CapsuleCollider2D kc:
                Box(t.TransformPoint(kc.offset), Vector2.Scale(kc.size, (Vector2)t.lossyScale), t.eulerAngles.z, c);
                break;
            case PolygonCollider2D pc:
                for (int p = 0; p < pc.pathCount; p++)
                {
                    Vector2[] path = pc.GetPath(p);
                    var pts = new List<Vector2>(path.Length);
                    foreach (Vector2 v in path) pts.Add(t.TransformPoint(v + pc.offset));
                    Polyline(pts, c, true);
                }
                break;
            default:
                Bounds b = col.bounds;
                Box(b.center, b.size, 0f, c);
                break;
        }
    }

    /// <summary>Oynanis noktasina etiket (GUI ekseninde).</summary>
    public static void Label(Vector2 gameplay, string text, Color c)
    {
        Vector2 p = ToGui(gameplay, out bool v);
        if (!v) return;
        Color old = GUI.color;
        GUI.color = c;
        GUI.Label(new Rect(p.x + 4, p.y - 18, 320, 22), text, DevGui.Small);
        GUI.color = old;
    }
}
#endif
