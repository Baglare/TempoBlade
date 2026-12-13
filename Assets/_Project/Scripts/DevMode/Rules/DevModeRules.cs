using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

// Developer Mode saf kurallari. Unity'ye dokunmaz; OmurgaHarness (DevModeTests.cs) sinar.
// Bu dosya her build'de derlenir ama girisi yoktur: kendisi hicbir sey acmaz (PlayerBuildSmokeRules ile ayni kalip).
// Developer Mode'un kendisi (DevMode*.cs, panel, oturum) yalniz editor, development ve test build'inde derlenir.

/// <summary>Test profilinin kaynagi.</summary>
public enum DevProfileKind
{
    /// <summary>Hic kayda dayanmayan, sabit tohumlu temiz profil.</summary>
    Bagimsiz = 0,
    /// <summary>Gercek kaydin bellekteki gecici kopyasi (gercek kayit yalniz okunur).</summary>
    GercekKopya = 1,
}

/// <summary>Developer Mode oturum durumu.</summary>
public enum DevSessionState
{
    /// <summary>Normal oyun: panel yalniz salt okunur inceleme yapar.</summary>
    Inceleme = 0,
    /// <summary>Yalitilmis test oturumu: degisiklikler serbest, normal kayit/PlayerPrefs yazilmaz.</summary>
    Test = 1,
}

/// <summary>Test oturumuna gecisin guvenli nokta karari (S21).</summary>
public static class DevSafePoint
{
    public struct Situation
    {
        public string scene;          // etkin sahne adi
        public bool transitioning;    // sahne gecisi suruyor
        public bool modalOpen;        // tam ekran pencere acik
        public bool roomActive;       // oda savasi suruyor (dalga ya da canli dusman)
        public int livingEnemies;     // canli dusman sayisi
        public bool runInProgress;    // gercek kosu suruyor (RunManager kosu ortasinda)
        public bool playerDead;       // olum ekrani
    }

    /// <summary>Guvenli mi; degilse oyuncuya gosterilecek neden.</summary>
    public static bool Allows(Situation s, out string reason)
    {
        if (s.transitioning) { reason = "Sahne geçişi sürüyor; geçiş bitince dene."; return false; }
        if (s.playerDead) { reason = "Ölüm/sonuç ekranı açık; Hub'a dönünce geç."; return false; }
        if (s.modalOpen) { reason = "Açık bir pencere var; kapatınca geç."; return false; }
        if (s.scene == "MainMenu" || s.scene == "Hub")
        {
            reason = "";
            return true;
        }
        if (s.scene == "Gameplay")
        {
            if (s.roomActive || s.livingEnemies > 0) { reason = "Savaş sürüyor: yalnız salt okunur inceleme. Oda temizlenince ya da Hub'da geç."; return false; }
            if (s.runInProgress) { reason = "Gerçek koşu sürüyor: test profiline geçmek koşuyu bırakır. Hub'da ya da ana menüde geç."; return false; }
            reason = "";
            return true;
        }
        reason = "Bu sahnede güvenli nokta tanımlı değil (" + (s.scene ?? "?") + ").";
        return false;
    }
}

/// <summary>
/// Gecici canli dengeleme defteri: her parametrenin ozgun, degistirilen (bekleyen) ve uygulanan degeri ayri tutulur.
/// Gercek degere yazma/okuma cagiranin isidir (Apply/Revert donusundeki degeri hedefe yazar). Disa aktarma JSON ve
/// Markdown; kalici asset'e hicbir zaman yazmaz.
/// </summary>
public sealed class DevTuningLedger
{
    public sealed class Row
    {
        public string key;       // "kategori/parametre"
        public string label;
        public string source;    // asset/sinif kimligi
        public float original;   // ilk dokunulmadan onceki gercek deger
        public float pending;    // panelde secilen, henuz uygulanmamis olabilir
        public float applied;    // su an gercekte yazili olan
        public bool HasPending => !Same(pending, applied);
        public bool IsModified => !Same(applied, original);
    }

    private readonly List<Row> rows = new List<Row>();
    private readonly Dictionary<string, Row> byKey = new Dictionary<string, Row>();

    public IReadOnlyList<Row> Rows => rows;

    public static bool Same(float a, float b) => Math.Abs(a - b) <= 1e-6f * Math.Max(1f, Math.Max(Math.Abs(a), Math.Abs(b)));

    /// <summary>Parametreyi deftere alir (ilk gorulen deger ozgun sayilir; sonraki cagrilar ozgunu degistirmez).</summary>
    public Row Track(string key, string label, string source, float currentValue)
    {
        if (byKey.TryGetValue(key, out Row r)) return r;
        r = new Row { key = key, label = label ?? key, source = source ?? "", original = currentValue, pending = currentValue, applied = currentValue };
        rows.Add(r);
        byKey[key] = r;
        return r;
    }

    public Row Get(string key) => byKey.TryGetValue(key, out Row r) ? r : null;

    public void SetPending(string key, float value)
    {
        Row r = Get(key);
        if (r != null) r.pending = value;
    }

    /// <summary>Bekleyen degeri uygulanan sayar; gercege yazilacak degeri doner.</summary>
    public float Apply(string key)
    {
        Row r = Get(key);
        if (r == null) return 0f;
        r.applied = r.pending;
        return r.applied;
    }

    /// <summary>Ozgune doner; gercege yazilacak degeri (ozgun) doner.</summary>
    public float Revert(string key)
    {
        Row r = Get(key);
        if (r == null) return 0f;
        r.pending = r.original;
        r.applied = r.original;
        return r.original;
    }

    /// <summary>Uygulanmis (ozgunden farkli) butun satirlar; RevertAll bunlarin ozgununu yazmalidir.</summary>
    public List<Row> Modified()
    {
        var list = new List<Row>();
        foreach (Row r in rows) if (r.IsModified) list.Add(r);
        return list;
    }

    public void RevertAllRows()
    {
        foreach (Row r in rows) { r.pending = r.original; r.applied = r.original; }
    }

    private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

    private static string J(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");

    /// <summary>Yalniz degistirilmis satirlar (ozgun, uygulanan) ve kimlik bilgisi.</summary>
    public string ExportJson(string build, string profile, string timestamp)
    {
        var sb = new StringBuilder();
        sb.Append("{\"tur\":\"tempoblade-gecici-denge\",\"build\":\"").Append(J(build)).Append("\",\"profil\":\"").Append(J(profile))
          .Append("\",\"zaman\":\"").Append(J(timestamp)).Append("\",\"degerler\":[");
        bool first = true;
        foreach (Row r in rows)
        {
            if (!r.IsModified && !r.HasPending) continue;
            if (!first) sb.Append(',');
            first = false;
            sb.Append("{\"anahtar\":\"").Append(J(r.key)).Append("\",\"ad\":\"").Append(J(r.label)).Append("\",\"kaynak\":\"").Append(J(r.source))
              .Append("\",\"ozgun\":").Append(F(r.original)).Append(",\"uygulanan\":").Append(F(r.applied))
              .Append(",\"bekleyen\":").Append(F(r.pending)).Append('}');
        }
        sb.Append("]}");
        return sb.ToString();
    }

    public string ExportMarkdown(string build, string profile, string timestamp)
    {
        var sb = new StringBuilder();
        sb.Append("# Geçici denge değerleri\n\n");
        sb.Append("- Build: ").Append(build).Append("\n- Profil: ").Append(profile).Append("\n- Zaman: ").Append(timestamp).Append("\n");
        sb.Append("- Not: bu değerler oyunda geçicidir; gerçek assetlere yazılmadı.\n\n");
        sb.Append("| Anahtar | Ad | Kaynak | Özgün | Uygulanan | Bekleyen |\n|---|---|---|---|---|---|\n");
        foreach (Row r in rows)
        {
            if (!r.IsModified && !r.HasPending) continue;
            sb.Append("| ").Append(r.key).Append(" | ").Append(r.label).Append(" | ").Append(r.source).Append(" | ")
              .Append(F(r.original)).Append(" | ").Append(F(r.applied)).Append(" | ").Append(F(r.pending)).Append(" |\n");
        }
        return sb.ToString();
    }
}

/// <summary>Kare suresi gecmisi: son N saniyelik pencere, yuzdelikler ve en buyuk deger (gercek olcum; tahmin yok).</summary>
public sealed class DevFrameStats
{
    private readonly float windowSeconds;
    private readonly int capacity;
    private readonly float[] times;   // gercek zaman damgasi (sn)
    private readonly float[] millis;  // kare suresi (ms)
    private int head, count;

    public DevFrameStats(float windowSeconds = 10f, int capacity = 4096)
    {
        this.windowSeconds = windowSeconds;
        this.capacity = Math.Max(16, capacity);
        times = new float[this.capacity];
        millis = new float[this.capacity];
    }

    public int Count => count;

    public void Add(float realtime, float frameMs)
    {
        times[head] = realtime;
        millis[head] = frameMs;
        head = (head + 1) % capacity;
        if (count < capacity) count++;
        Trim(realtime);
    }

    private void Trim(float now)
    {
        while (count > 0)
        {
            int oldest = (head - count + capacity) % capacity;
            if (now - times[oldest] <= windowSeconds) break;
            count--;
        }
    }

    /// <summary>Penceredeki kare sureleri (eskiden yeniye).</summary>
    public float[] Window()
    {
        var a = new float[count];
        for (int i = 0; i < count; i++) a[i] = millis[(head - count + i + capacity) % capacity];
        return a;
    }

    /// <summary>En yakin sira yuzdeligi (p 0..100). Ornek yoksa NaN.</summary>
    public float Percentile(float p)
    {
        if (count == 0) return float.NaN;
        float[] a = Window();
        Array.Sort(a);
        int rank = (int)Math.Ceiling(p / 100f * a.Length) - 1;
        if (rank < 0) rank = 0;
        if (rank >= a.Length) rank = a.Length - 1;
        return a[rank];
    }

    public float Max()
    {
        if (count == 0) return float.NaN;
        float m = 0f;
        foreach (float v in Window()) if (v > m) m = v;
        return m;
    }

    /// <summary>Penceredeki ortalama FPS (kare sayisi / toplam sure). Ornek yoksa NaN.</summary>
    public float AverageFps()
    {
        if (count == 0) return float.NaN;
        double sum = 0;
        foreach (float v in Window()) sum += v;
        return sum <= 0 ? float.NaN : (float)(count * 1000.0 / sum);
    }

    /// <summary>Esik ustundeki kare orani (or. 16,67 ms: 60 FPS altina dusen kareler).</summary>
    public float ShareAbove(float ms)
    {
        if (count == 0) return float.NaN;
        int n = 0;
        foreach (float v in Window()) if (v > ms) n++;
        return n / (float)count;
    }

    public void Clear() { head = 0; count = 0; }
}

/// <summary>
/// Kosu saatleri (S16): toplam gecen sure ile aktif oynanis suresi ayri. Sinirlar (bu sinifin sozlesmesi):
/// - Toplam: kosu basladigi andan (ilk oda yuklenmeye basladi) bitene kadar gecen GERCEK zaman; duraklatma, yukleme,
///   menu, odul ve diyalog pencereleri dahildir.
/// - Aktif: yalniz oyun akarken (duraklatilmamis, modal yok, sahne yuklenmiyor, oyuncu canli) gecen gercek zaman.
///   Hitstop/yavas cekim gercek zamanla sayilir (oyuncu o anda oynuyordur).
/// - Oda: oda baslatildigi andan temizlendigi (ya da terk edildigi) ana kadar aktif zaman; boss odalari ayri listelenir.
/// Gercek zaman kaynagi cagirandan gelir (Unity'de Time.unscaledDeltaTime).
/// </summary>
public sealed class DevRunClock
{
    public enum Phase { Yok, Aktif, Duraklatildi, Yukleniyor, Menu }

    public sealed class RoomSpan
    {
        public string room;
        public bool boss;
        public double active;
        public double total;
        public bool cleared;
    }

    public double Total { get; private set; }
    public double Active { get; private set; }
    public double Paused { get; private set; }
    public double Loading { get; private set; }
    public bool Running { get; private set; }
    public readonly List<RoomSpan> Rooms = new List<RoomSpan>();
    private RoomSpan current;

    public void StartRun() { Reset(); Running = true; }

    public void EndRun()
    {
        EndRoom(false);
        Running = false;
    }

    public void Reset()
    {
        Total = Active = Paused = Loading = 0;
        Rooms.Clear();
        current = null;
        Running = false;
    }

    public void StartRoom(string room, bool boss)
    {
        EndRoom(false);
        current = new RoomSpan { room = room, boss = boss };
        Rooms.Add(current);
    }

    public void EndRoom(bool cleared)
    {
        if (current == null) return;
        current.cleared = cleared;
        current = null;
    }

    public RoomSpan CurrentRoom => current;

    public void Tick(double realDt, Phase phase)
    {
        if (!Running || realDt <= 0) return;
        Total += realDt;
        if (current != null) current.total += realDt;
        switch (phase)
        {
            case Phase.Aktif:
                Active += realDt;
                if (current != null) current.active += realDt;
                break;
            case Phase.Duraklatildi: Paused += realDt; break;
            case Phase.Yukleniyor: Loading += realDt; break;
        }
    }

    public double BossActive()
    {
        double t = 0;
        foreach (RoomSpan r in Rooms) if (r.boss) t += r.active;
        return t;
    }
}

/// <summary>
/// Tekrar oynatma sapma raporu. Iki eylem/olgu dizisi ("Tur@zaman") karsilastirilir: ilk sapan sira, eslesen sayi ve
/// zaman farki. Tam belirlenimcilik iddiasi yoktur: rapor yalniz bu iki diziyi karsilastirir.
/// </summary>
public static class DevReplayDiff
{
    public struct Report
    {
        public int recorded, replayed, matched;
        public int firstDivergence;     // -1: sapma yok (uzunluklar dahil ayni)
        public string recordedAt, replayedAt;
        public float maxTimeDrift;      // eslesen olaylarda en buyuk |dt| (sn)
        public bool Identical => firstDivergence < 0;
    }

    public static bool Parse(string e, out string kind, out float time)
    {
        kind = e;
        time = 0f;
        if (string.IsNullOrEmpty(e)) return false;
        int at = e.LastIndexOf('@');
        if (at < 0) return false;
        kind = e.Substring(0, at);
        return float.TryParse(e.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out time);
    }

    /// <summary>tolerance: ayni tur icin kabul edilen en buyuk zaman farki (sn); asilirsa o sira sapma sayilir.</summary>
    public static Report Compare(IList<string> recorded, IList<string> replayed, float tolerance)
    {
        var r = new Report { recorded = recorded?.Count ?? 0, replayed = replayed?.Count ?? 0, firstDivergence = -1 };
        int n = Math.Min(r.recorded, r.replayed);
        for (int i = 0; i < n; i++)
        {
            Parse(recorded[i], out string ka, out float ta);
            Parse(replayed[i], out string kb, out float tb);
            float drift = Math.Abs(ta - tb);
            if (ka != kb || drift > tolerance)
            {
                r.firstDivergence = i;
                r.recordedAt = recorded[i];
                r.replayedAt = replayed[i];
                return r;
            }
            r.matched++;
            if (drift > r.maxTimeDrift) r.maxTimeDrift = drift;
        }
        if (r.recorded != r.replayed)
        {
            r.firstDivergence = n;
            r.recordedAt = n < r.recorded ? recorded[n] : "(bitti)";
            r.replayedAt = n < r.replayed ? replayed[n] : "(bitti)";
        }
        return r;
    }
}

/// <summary>Kayit klasorunun parmak izi (dosya adi, boyut, SHA-256). Yalniz okur.</summary>
public static class DevFingerprint
{
    /// <summary>Klasor yoksa "yok"; okunamayan dosya "okunamadi" olarak girer (karsilastirma yine yapilir).</summary>
    public static string Of(string dir)
    {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return "yok";
        var files = new List<string>(Directory.GetFiles(dir, "*", SearchOption.AllDirectories));
        files.Sort(StringComparer.Ordinal);
        var sb = new StringBuilder();
        using (SHA256 sha = SHA256.Create())
        {
            foreach (string f in files)
            {
                string rel = f.Substring(dir.Length).TrimStart('/', '\\').Replace('\\', '/');
                string hash;
                long size = -1;
                try
                {
                    var info = new FileInfo(f);
                    size = info.Length;
                    using (FileStream fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        hash = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
                }
                catch (Exception) { hash = "okunamadi"; }
                sb.Append(rel).Append(':').Append(size).Append(':').Append(hash).Append('\n');
            }
        }
        return sb.Length == 0 ? "bos" : sb.ToString();
    }

    /// <summary>Kisa ozet (gosterim icin): parmak izinin SHA-256'sinin ilk 12 hanesi.</summary>
    public static string Short(string fingerprint)
    {
        using (SHA256 sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(fingerprint ?? ""))).Replace("-", "").Substring(0, 12).ToLowerInvariant();
    }
}
