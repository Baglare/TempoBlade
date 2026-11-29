using System;
using System.Collections.Generic;

// Dalga 2 "Guard" uzmanlasmalari (Hayalet, Yarik, Duellocu, Ayna, Muhafiz, Arindirici) saf kurallari. Unity'ye bagli
// degildir; OverhaulHarness gercek kaynagi derleyip dener. Sayilar PerkRegistry.Guard.cs'te; davranislar GuardPerks.*.cs.

// ───────────────────────── Hayalet (D06-D10): suret ─────────────────────────

/// <summary>
/// Suret defteri (D06/D10). Gercek bir kacinma (tehdit basina en cok bir) Dash baslangicinda suret birakir; kapasite
/// dolunca en eski suret yerini yenisine birakir (FIFO). Suret omru dolunca, vurulunca ya da takasla tuketilince silinir.
/// Uretim arasi bekleme var; ayni tehdit ikinci suret vermez.
/// </summary>
public sealed class DecoyBook
{
    public struct Decoy
    {
        public int id;
        public float x, y;
        public float born, until;
    }

    public int capacity = 1;
    public float lifetime = 3.5f;
    public float spawnCooldown = 1.5f;

    private readonly List<Decoy> decoys = new List<Decoy>();
    private readonly HashSet<int> usedThreats = new HashSet<int>();
    private int nextId = 1;
    private float nextSpawnAt = float.NegativeInfinity;

    public int Count { get { return decoys.Count; } }
    public IReadOnlyList<Decoy> All { get { return decoys; } }

    /// <summary>Suret birakir. evicted: kapasite yuzunden silinen en eski suretin kimligi (yoksa 0).</summary>
    public bool TrySpawn(int threatId, float x, float y, float now, out int id, out int evicted)
    {
        id = 0; evicted = 0;
        if (threatId == 0 || now < nextSpawnAt || usedThreats.Contains(threatId)) return false;
        if (usedThreats.Count > 128) usedThreats.Clear();
        usedThreats.Add(threatId);
        int cap = Math.Max(1, capacity);
        while (decoys.Count >= cap)
        {
            evicted = decoys[0].id;
            decoys.RemoveAt(0);
        }
        id = nextId++;
        decoys.Add(new Decoy { id = id, x = x, y = y, born = now, until = now + Math.Max(0.1f, lifetime) });
        nextSpawnAt = now + spawnCooldown;
        return true;
    }

    /// <summary>Suresi dolan suretleri siler; silinenleri (konumlariyla) expired listesine ekler.</summary>
    public void Expire(float now, List<Decoy> expired)
    {
        for (int i = decoys.Count - 1; i >= 0; i--)
        {
            if (now < decoys[i].until) continue;
            if (expired != null) expired.Add(decoys[i]);
            decoys.RemoveAt(i);
        }
    }

    public bool TryGet(int id, out Decoy d)
    {
        for (int i = 0; i < decoys.Count; i++)
            if (decoys[i].id == id) { d = decoys[i]; return true; }
        d = default(Decoy);
        return false;
    }

    public bool Remove(int id)
    {
        for (int i = 0; i < decoys.Count; i++)
            if (decoys[i].id == id) { decoys.RemoveAt(i); return true; }
        return false;
    }

    /// <summary>En yeni ve (px,py) noktasina maxRange icinde olan suret.</summary>
    public bool TryNewest(float px, float py, float maxRange, float now, out Decoy d)
    {
        float r2 = maxRange * maxRange;
        for (int i = decoys.Count - 1; i >= 0; i--)
        {
            Decoy c = decoys[i];
            if (now >= c.until) continue;
            float dx = c.x - px, dy = c.y - py;
            if (dx * dx + dy * dy <= r2) { d = c; return true; }
        }
        d = default(Decoy);
        return false;
    }

    /// <summary>(px,py) noktasina en yakin, maxRange icindeki canli suret.</summary>
    public bool TryNearest(float px, float py, float maxRange, float now, out Decoy d)
    {
        float best = maxRange * maxRange;
        bool found = false;
        d = default(Decoy);
        for (int i = 0; i < decoys.Count; i++)
        {
            Decoy c = decoys[i];
            if (now >= c.until) continue;
            float dx = c.x - px, dy = c.y - py;
            float q = dx * dx + dy * dy;
            if (q <= best) { best = q; d = c; found = true; }
        }
        return found;
    }

    public void Reset()
    {
        decoys.Clear();
        usedThreats.Clear();
        nextSpawnAt = float.NegativeInfinity;
    }
}

/// <summary>
/// Hayalet Takasi siniri (D08/D10). Takas yalniz "kurulu" pencerede (suret dogunca; D10'da her Dash bitisinde de) yapilir;
/// takaslar arasi en kisa aralik ve kayan pencerede en cok maxPerWindow takas. Sinirsiz takas yok.
/// </summary>
public sealed class SwapGate
{
    public float window = 1.2f;
    public float minInterval = 2f;
    public int maxPerWindow = 1;
    public float rollingWindow = 6f;

    private float armedUntil = float.NegativeInfinity;
    private float lastSwap = float.NegativeInfinity;
    private readonly List<float> swaps = new List<float>();

    public void Arm(float now) { armedUntil = Math.Max(armedUntil, now + window); }
    public bool Armed(float now) { return now <= armedUntil; }

    public bool CanSwap(float now)
    {
        if (!Armed(now) || now - lastSwap < minInterval) return false;
        for (int i = swaps.Count - 1; i >= 0; i--) if (now - swaps[i] > rollingWindow) swaps.RemoveAt(i);
        return swaps.Count < Math.Max(1, maxPerWindow);
    }

    public void OnSwap(float now)
    {
        lastSwap = now;
        swaps.Add(now);
        armedUntil = float.NegativeInfinity; // takas yeni pencere acmaz
    }

    public void Reset()
    {
        armedUntil = float.NegativeInfinity;
        lastSwap = float.NegativeInfinity;
        swaps.Clear();
    }
}

public static class DecoyRules
{
    /// <summary>
    /// Baglamsal takas niyeti (D08): Dash'e yeniden basarken hareket girdisi yok ya da girdi surete dogru (en cok ~60
    /// derece sapma) ise takas; baska yone basiliysa normal Dash. Kazara cift basis sureti geri almaz.
    /// </summary>
    public static bool InputAllowsSwap(float moveX, float moveY, float toX, float toY)
    {
        float ml = (float)Math.Sqrt(moveX * moveX + moveY * moveY);
        if (ml < 0.2f) return true;
        return OpeningGeometry.Dot(moveX, moveY, toX, toY) >= 0.5f;
    }

    /// <summary>
    /// Dusman sureti hedef alir mi (D06): boss sinifi asla; elit yalniz zar tutarsa; suret saldirinin erisiminde ve
    /// oyuncudan en cok slack kadar uzakta olmali (cok uzaktaki surete donulmez).
    /// </summary>
    public static bool Eligible(ThreatQuality q, float roll01, float eliteChance, float decoyDistance, float playerDistance, float reach, float slack)
    {
        if (GuardMath.IsBossClass(q)) return false;
        if (q == ThreatQuality.Elite && roll01 >= eliteChance) return false;
        if (decoyDistance > reach) return false;
        return decoyDistance <= playerDistance + slack;
    }
}

// ───────────────────────── Yarik (D22-D26): mekansal iz ─────────────────────────

/// <summary>Cekim sinifi: tam (hafif/orta), azaltilmis (elit), yok (boss; yerine denge baskisi).</summary>
public enum PullClass { Full = 0, Reduced = 1, None = 2 }

/// <summary>Iz geometrisi: dogru parcasi kesisimi, parcaya uzaklik, ucgen icinde nokta, cekim adimi.</summary>
public static class TrailGeometry
{
    public static bool SegmentIntersect(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy, out float ix, out float iy)
    {
        ix = 0f; iy = 0f;
        float rx = bx - ax, ry = by - ay;
        float sx = dx - cx, sy = dy - cy;
        float den = rx * sy - ry * sx;
        if (Math.Abs(den) < 1e-6f) return false; // paralel / cakisik: kesisim sayilmaz
        float qx = cx - ax, qy = cy - ay;
        float t = (qx * sy - qy * sx) / den;
        float u = (qx * ry - qy * rx) / den;
        if (t < 0f || t > 1f || u < 0f || u > 1f) return false;
        ix = ax + t * rx;
        iy = ay + t * ry;
        return true;
    }

    public static float DistanceToSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float abx = bx - ax, aby = by - ay;
        float len2 = abx * abx + aby * aby;
        float t = len2 <= 1e-8f ? 0f : ((px - ax) * abx + (py - ay) * aby) / len2;
        t = t < 0f ? 0f : (t > 1f ? 1f : t);
        float cx = ax + abx * t - px, cy = ay + aby * t - py;
        return (float)Math.Sqrt(cx * cx + cy * cy);
    }

    public static float TriangleArea(float ax, float ay, float bx, float by, float cx, float cy)
    {
        return Math.Abs((bx - ax) * (cy - ay) - (cx - ax) * (by - ay)) * 0.5f;
    }

    public static bool PointInTriangle(float px, float py, float ax, float ay, float bx, float by, float cx, float cy)
    {
        float d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
        float d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
        float d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);
        bool neg = d1 < 0f || d2 < 0f || d3 < 0f;
        bool pos = d1 > 0f || d2 > 0f || d3 > 0f;
        return !(neg && pos);
    }

    /// <summary>Ucgenin agirlik merkezinden en uzak koseye uzaklik (cok buyuk ucgen cokmez).</summary>
    public static float MaxVertexDistance(float ax, float ay, float bx, float by, float cx, float cy)
    {
        float gx = (ax + bx + cx) / 3f, gy = (ay + by + cy) / 3f;
        float a = Dist(ax, ay, gx, gy), b = Dist(bx, by, gx, gy), c = Dist(cx, cy, gx, gy);
        return Math.Max(a, Math.Max(b, c));
    }

    public static float Dist(float ax, float ay, float bx, float by)
    {
        float dx = ax - bx, dy = ay - by;
        return (float)Math.Sqrt(dx * dx + dy * dy);
    }

    public static PullClass ClassOf(ThreatQuality q)
    {
        if (GuardMath.IsBossClass(q)) return PullClass.None;
        return q == ThreatQuality.Elite ? PullClass.Reduced : PullClass.Full;
    }

    /// <summary>
    /// Bu kare cekimler islenir mi: duraklatilmis karede (dt &lt;= 0) suren cekimler degismeden bekler, listeden dusmez.
    /// </summary>
    public static bool PullFrameAdvances(float dt) { return dt > 0f; }

    /// <summary>
    /// Bir karelik cekim adimi (birim): merkeze yakinlastikca zayiflar (kenarda tam, merkezde %40), merkezi asmaz,
    /// kalan cekim butcesini (toplam yer degistirme tavani) asmaz. Boss sinifinda her zaman 0.
    /// </summary>
    public static float PullStep(float distance, float radius, float speed, float dt, float remainingBudget, float stopDistance, PullClass c, float reducedFactor)
    {
        if (c == PullClass.None || distance <= stopDistance || distance > radius || dt <= 0f || remainingBudget <= 0f) return 0f;
        float k = c == PullClass.Reduced ? reducedFactor : 1f;
        float falloff = 0.4f + 0.6f * Math.Min(1f, distance / Math.Max(0.01f, radius));
        float step = speed * k * falloff * dt;
        step = Math.Min(step, distance - stopDistance);
        return Math.Max(0f, Math.Min(step, remainingBudget));
    }
}

/// <summary>
/// Iz alani (D22-D26): Dash basina bir iz parcasi (kapasite dolunca en eskisi silinir, sure dolunca kaybolur). Yeni parca
/// eski parcalari kestiginde kesisim noktalari doner (D24 cekim noktalari; aralarinda en az mesafe, kapasite). Uc parca
/// ikiser ikiser kesisiyorsa bir ucgen kapatir (D26).
/// </summary>
public sealed class TrailField
{
    public struct Segment
    {
        public int id;
        public float ax, ay, bx, by;
        public float until;
    }

    public struct Node
    {
        public int id;
        public float x, y;
        public float until;
    }

    public int capacity = 4;
    public float duration = 4.5f;
    public float minLength = 0.5f;
    public int nodeCapacity = 2;
    public float nodeDuration = 2.2f;
    public float nodeSpacing = 1.2f;

    private readonly List<Segment> segments = new List<Segment>();
    private readonly List<Node> nodes = new List<Node>();
    private int nextId = 1;

    public IReadOnlyList<Segment> Segments { get { return segments; } }
    public IReadOnlyList<Node> Nodes { get { return nodes; } }

    /// <summary>Yeni iz parcasi. crossings: eski parcalarla kesisim noktalari (x,y ciftleri). Cok kisa parca reddedilir.</summary>
    public bool AddSegment(float ax, float ay, float bx, float by, float now, List<float> crossings, out int id, out int evicted)
    {
        id = 0; evicted = 0;
        if (crossings != null) crossings.Clear();
        if (TrailGeometry.Dist(ax, ay, bx, by) < minLength) return false;
        Expire(now, null, null);
        if (crossings != null)
            for (int i = 0; i < segments.Count; i++)
            {
                Segment s = segments[i];
                float ix, iy;
                if (TrailGeometry.SegmentIntersect(ax, ay, bx, by, s.ax, s.ay, s.bx, s.by, out ix, out iy)) { crossings.Add(ix); crossings.Add(iy); }
            }
        while (segments.Count >= Math.Max(1, capacity))
        {
            evicted = segments[0].id;
            segments.RemoveAt(0);
        }
        id = nextId++;
        segments.Add(new Segment { id = id, ax = ax, ay = ay, bx = bx, by = by, until = now + duration });
        return true;
    }

    /// <summary>Cekim noktasi (D24): kapasite ve en az aralik. Kabul edildiyse true.</summary>
    public bool TryAddNode(float x, float y, float now, out int id)
    {
        id = 0;
        Expire(now, null, null);
        if (nodes.Count >= Math.Max(1, nodeCapacity)) return false;
        for (int i = 0; i < nodes.Count; i++)
            if (TrailGeometry.Dist(x, y, nodes[i].x, nodes[i].y) < nodeSpacing) return false;
        id = nextId++;
        nodes.Add(new Node { id = id, x = x, y = y, until = now + nodeDuration });
        return true;
    }

    public void Expire(float now, List<int> expiredSegments, List<int> expiredNodes)
    {
        for (int i = segments.Count - 1; i >= 0; i--)
            if (now >= segments[i].until) { if (expiredSegments != null) expiredSegments.Add(segments[i].id); segments.RemoveAt(i); }
        for (int i = nodes.Count - 1; i >= 0; i--)
            if (now >= nodes[i].until) { if (expiredNodes != null) expiredNodes.Add(nodes[i].id); nodes.RemoveAt(i); }
    }

    public bool RemoveSegment(int id)
    {
        for (int i = 0; i < segments.Count; i++) if (segments[i].id == id) { segments.RemoveAt(i); return true; }
        return false;
    }

    public bool RemoveNode(int id)
    {
        for (int i = 0; i < nodes.Count; i++) if (nodes[i].id == id) { nodes.RemoveAt(i); return true; }
        return false;
    }

    /// <summary>Noktanin uzerinde oldugu (yari genislik icinde) parca var mi.</summary>
    public bool OnAnySegment(float px, float py, float halfWidth)
    {
        for (int i = 0; i < segments.Count; i++)
        {
            Segment s = segments[i];
            if (TrailGeometry.DistanceToSegment(px, py, s.ax, s.ay, s.bx, s.by) <= halfWidth) return true;
        }
        return false;
    }

    /// <summary>D25: noktaya radius icindeki en yakin cekim noktasi (once) ya da iz parcasi. kind: 1 = nokta, 2 = parca.</summary>
    public bool TryNearestAnchor(float px, float py, float radius, out int kind, out int id, out float ax, out float ay)
    {
        kind = 0; id = 0; ax = px; ay = py;
        float best = radius;
        for (int i = 0; i < nodes.Count; i++)
        {
            float d = TrailGeometry.Dist(px, py, nodes[i].x, nodes[i].y);
            if (d <= best) { best = d; kind = 1; id = nodes[i].id; ax = nodes[i].x; ay = nodes[i].y; }
        }
        if (kind == 1) return true;
        for (int i = 0; i < segments.Count; i++)
        {
            Segment s = segments[i];
            float d = TrailGeometry.DistanceToSegment(px, py, s.ax, s.ay, s.bx, s.by);
            if (d <= best) { best = d; kind = 2; id = s.id; ax = px; ay = py; }
        }
        return kind != 0;
    }

    /// <summary>
    /// D26: uc parca ikiser ikiser kesisiyorsa ucgen (koseler kesisim noktalari). Alan en az minArea, agirlik merkezinden
    /// en uzak kose en cok maxRadius. En yeni parcalardan baslanir. Bulunduysa parca kimlikleri ve koseler doner.
    /// </summary>
    public bool TryFindTriangle(float minArea, float maxRadius, int[] ids, float[] corners)
    {
        int n = segments.Count;
        for (int i = n - 1; i >= 2; i--)
            for (int j = i - 1; j >= 1; j--)
                for (int k = j - 1; k >= 0; k--)
                {
                    Segment a = segments[i], b = segments[j], c = segments[k];
                    float x1, y1, x2, y2, x3, y3;
                    if (!TrailGeometry.SegmentIntersect(a.ax, a.ay, a.bx, a.by, b.ax, b.ay, b.bx, b.by, out x1, out y1)) continue;
                    if (!TrailGeometry.SegmentIntersect(b.ax, b.ay, b.bx, b.by, c.ax, c.ay, c.bx, c.by, out x2, out y2)) continue;
                    if (!TrailGeometry.SegmentIntersect(c.ax, c.ay, c.bx, c.by, a.ax, a.ay, a.bx, a.by, out x3, out y3)) continue;
                    if (TrailGeometry.TriangleArea(x1, y1, x2, y2, x3, y3) < minArea) continue;
                    if (TrailGeometry.MaxVertexDistance(x1, y1, x2, y2, x3, y3) > maxRadius) continue;
                    if (ids != null && ids.Length >= 3) { ids[0] = a.id; ids[1] = b.id; ids[2] = c.id; }
                    if (corners != null && corners.Length >= 6)
                    {
                        corners[0] = x1; corners[1] = y1; corners[2] = x2; corners[3] = y2; corners[4] = x3; corners[5] = y3;
                    }
                    return true;
                }
        return false;
    }

    public void Reset()
    {
        segments.Clear();
        nodes.Clear();
    }
}

// ───────────────────────── Duellocu (P06-P10) ─────────────────────────

/// <summary>Yonsel aciklik geometrisi (P06).</summary>
public static class DuelGeometry
{
    /// <summary>
    /// Acik kanat yonu (dunyada sabit): dusmandan oyuncuya yonun dik dogrultusu; oyuncunun hareket girdisi hangi yana
    /// egiliyorsa o yan (oyuncu acikligin yerini egilerek secer), girdi yoksa saat yonunun tersi.
    /// </summary>
    public static void FlankDirection(float toPlayerX, float toPlayerY, float leanX, float leanY, out float fx, out float fy)
    {
        float l = (float)Math.Sqrt(toPlayerX * toPlayerX + toPlayerY * toPlayerY);
        if (l < 1e-4f) { toPlayerX = 1f; toPlayerY = 0f; l = 1f; }
        float tx = toPlayerX / l, ty = toPlayerY / l;
        fx = -ty; fy = tx; // +90 derece
        if (leanX * leanX + leanY * leanY > 0.04f && fx * leanX + fy * leanY < 0f) { fx = -fx; fy = -fy; }
    }

    /// <summary>Oyuncu (dusmana gore to) acik kanat yayinda mi.</summary>
    public static bool InArc(float flankX, float flankY, float toPlayerX, float toPlayerY, float halfArcDegrees)
    {
        float d = OpeningGeometry.Dot(flankX, flankY, toPlayerX, toPlayerY);
        return d >= (float)Math.Cos(halfArcDegrees * Math.PI / 180.0);
    }
}

/// <summary>
/// Yonsel aciklik defteri (P06/P07). Dusman basina tek aciklik (birikmez; yeni aciklik eskisini degistirir), tehdit
/// basina bir aciklik. Yalniz yayin icinden gelen ilk isabet tuketir. Kullanilmayip beklenirse (holdSeconds) "okuma"ya
/// donusebilir (P07).
/// </summary>
public sealed class DirectionalOpeningBook
{
    public float duration = 2.2f;
    public float bossDuration = 1.8f;
    public float halfArcDegrees = 60f;

    public struct Entry
    {
        public float fx, fy;
        public float born, until;
        public string attackKey;
        public bool boss;
    }

    private readonly Dictionary<int, Entry> open = new Dictionary<int, Entry>();
    private readonly HashSet<int> usedThreats = new HashSet<int>();

    public bool TryOpen(int enemyId, int threatId, float fx, float fy, bool boss, string attackKey, float now)
    {
        if (enemyId == 0) return false;
        if (threatId != 0)
        {
            if (usedThreats.Contains(threatId)) return false;
            if (usedThreats.Count > 128) usedThreats.Clear();
            usedThreats.Add(threatId);
        }
        if (open.Count > 64) open.Clear();
        open[enemyId] = new Entry
        {
            fx = fx, fy = fy, born = now, until = now + (boss ? bossDuration : duration), attackKey = attackKey ?? "", boss = boss,
        };
        return true;
    }

    public bool TryGet(int enemyId, float now, out Entry e)
    {
        if (open.TryGetValue(enemyId, out e) && now <= e.until) return true;
        e = default(Entry);
        return false;
    }

    public bool IsOpen(int enemyId, float now) { Entry e; return TryGet(enemyId, now, out e); }

    /// <summary>Yayin icinden isabet: aciklik tuketilir (bir kez). Yay disindaki isabet tuketmez.</summary>
    public bool TryConsume(int enemyId, float toPlayerX, float toPlayerY, float now, out Entry e)
    {
        if (!TryGet(enemyId, now, out e)) { open.Remove(enemyId); return false; }
        if (!DuelGeometry.InArc(e.fx, e.fy, toPlayerX, toPlayerY, halfArcDegrees)) return false;
        open.Remove(enemyId);
        return true;
    }

    /// <summary>P07: aciklik en az holdSeconds kullanilmadan bekledi ve oyuncu yakinsa okumaya donusur (aciklik kapanir).</summary>
    public bool TryConvertToRead(int enemyId, float holdSeconds, float distance, float maxDistance, float now)
    {
        Entry e;
        if (!TryGet(enemyId, now, out e)) return false;
        if (now - e.born < holdSeconds || distance > maxDistance) return false;
        open.Remove(enemyId);
        return true;
    }

    public void Close(int enemyId) { open.Remove(enemyId); }

    public void CollectOpen(float now, List<int> ids)
    {
        foreach (var kv in open) if (now <= kv.Value.until) ids.Add(kv.Key);
    }

    public void Reset()
    {
        open.Clear();
        usedThreats.Clear();
    }
}

/// <summary>P07 okuma hali: dusman basina, bekleme ile; bir sonraki saldirida tuketilir.</summary>
public sealed class ReadBook
{
    public float duration = 4f;
    public float cooldown = 5f;
    public float bossCooldown = 6f;
    private readonly Dictionary<int, float> until = new Dictionary<int, float>();
    private readonly Dictionary<int, float> readyAt = new Dictionary<int, float>();

    public bool TryGrant(int enemyId, bool boss, float now)
    {
        float r;
        if (enemyId == 0 || (readyAt.TryGetValue(enemyId, out r) && now < r)) return false;
        if (until.Count > 64) { until.Clear(); readyAt.Clear(); }
        until[enemyId] = now + duration;
        readyAt[enemyId] = now + (boss ? bossCooldown : cooldown);
        return true;
    }

    public bool Active(int enemyId, float now) { float u; return until.TryGetValue(enemyId, out u) && now <= u; }

    public bool TryConsume(int enemyId, float now)
    {
        if (!Active(enemyId, now)) return false;
        until.Remove(enemyId);
        return true;
    }

    public void Reset() { until.Clear(); readyAt.Clear(); }
}

/// <summary>
/// P08 Kilic Bagi: dusmanin bir hamlesi kisa sure secilemez. Dusman basina en cok bir muhurlu hamle (yenisi eskisini
/// acar); muhur bitince ayni hamle bir sure yeniden muhurlenemez (surekli kilit yok).
/// </summary>
public sealed class MoveSeal
{
    public float seconds = 5f;
    public float bossSeconds = 3f;
    public float immunity = 3f;
    public float bossImmunity = 6f;

    private struct Seal { public string move; public float until; public float immuneUntil; }
    private readonly Dictionary<int, Seal> seals = new Dictionary<int, Seal>();
    private readonly Dictionary<long, float> immuneUntil = new Dictionary<long, float>();

    private static long Key(int enemyId, string move) { return GuardMath.AttackKey(enemyId, move); }

    public bool TryLock(int enemyId, string move, bool boss, float now)
    {
        if (enemyId == 0 || string.IsNullOrEmpty(move)) return false;
        float im;
        if (immuneUntil.TryGetValue(Key(enemyId, move), out im) && now < im) return false;
        if (seals.Count > 64) seals.Clear();
        if (immuneUntil.Count > 128) immuneUntil.Clear();
        float until = now + (boss ? bossSeconds : seconds);
        seals[enemyId] = new Seal { move = move, until = until };
        immuneUntil[Key(enemyId, move)] = until + (boss ? bossImmunity : immunity);
        return true;
    }

    public bool IsLocked(int enemyId, string move, float now)
    {
        Seal s;
        return enemyId != 0 && move != null && seals.TryGetValue(enemyId, out s) && now < s.until && s.move == move;
    }

    public void Reset() { seals.Clear(); immuneUntil.Clear(); }
}

/// <summary>
/// P09 Hukum: bir dusmanin uc FARKLI saldirisina basarili karsilik (kusursuz Parry, Kanli Kabul, ustun carpisma) hukmu
/// hazirlar; tetiklenince sayac sifirlanir, dusman basina bekleme. Ayni saldiri tekrar sayilmaz.
/// </summary>
public sealed class VerdictLedger
{
    public int required = 3;
    public float cooldown = 8f;
    private readonly Dictionary<int, List<string>> answered = new Dictionary<int, List<string>>();
    private readonly Dictionary<int, float> readyAt = new Dictionary<int, float>();

    /// <summary>Karsilik yazilir; hukum tetiklendiyse true (sayac sifirlanir).</summary>
    public bool Answer(int enemyId, string attackKey, float now)
    {
        if (enemyId == 0) return false;
        float r;
        if (readyAt.TryGetValue(enemyId, out r) && now < r) return false;
        List<string> l;
        if (!answered.TryGetValue(enemyId, out l)) { if (answered.Count > 64) answered.Clear(); l = new List<string>(); answered[enemyId] = l; }
        string k = string.IsNullOrEmpty(attackKey) ? "attack" : attackKey;
        if (!l.Contains(k)) l.Add(k);
        if (l.Count < Math.Max(1, required)) return false;
        l.Clear();
        readyAt[enemyId] = now + cooldown;
        return true;
    }

    public int CountOf(int enemyId) { List<string> l; return answered.TryGetValue(enemyId, out l) ? l.Count : 0; }

    public void Reset() { answered.Clear(); readyAt.Clear(); }
}

/// <summary>
/// P10 Kusursuz Duello: karsilasma icinde dusman TURUNUN saldirilari ogrenilir (tur + saldiri adi). Her elle basarili
/// karsilik bir yigin (en cok maxStacks, ayni saldiriya minGap aralikla). Ogrenilen saldiriya karsi kusursuz pencere
/// sinirli genisler (otomatik Parry yok) ve karsilik guclenir. Oda degisince sifirlanir.
/// </summary>
public sealed class Repertoire
{
    public int maxStacks = 2;
    public float minGap = 4f;
    public float windowPerStack = 0.015f;
    public float windowCap = 0.03f;
    public float bossWindowCap = 0.025f;

    private readonly Dictionary<string, int> stacks = new Dictionary<string, int>();
    private readonly Dictionary<string, float> lastAt = new Dictionary<string, float>();

    public static string KeyOf(string enemyType, string attackKey)
    {
        return (enemyType ?? "?") + "|" + (string.IsNullOrEmpty(attackKey) ? "attack" : attackKey);
    }

    public int Learn(string key, float now)
    {
        if (string.IsNullOrEmpty(key)) return 0;
        int n;
        stacks.TryGetValue(key, out n);
        float t;
        if (n >= maxStacks || (lastAt.TryGetValue(key, out t) && now - t < minGap)) return n;
        if (stacks.Count > 128) { stacks.Clear(); lastAt.Clear(); n = 0; }
        n++;
        stacks[key] = n;
        lastAt[key] = now;
        return n;
    }

    public int Stacks(string key) { int n; return key != null && stacks.TryGetValue(key, out n) ? n : 0; }

    /// <summary>Kusursuz Parry penceresine eklenecek sn (tavanli; boss daha dusuk tavan).</summary>
    public float WindowBonus(string key, bool boss)
    {
        float b = Stacks(key) * windowPerStack;
        float cap = boss ? bossWindowCap : windowCap;
        return b > cap ? cap : b;
    }

    public void Reset() { stacks.Clear(); lastAt.Clear(); }
}

// ───────────────────────── Ayna (P14-P18) ─────────────────────────

/// <summary>Saklanan merminin kaynak turu (Prizma tablosu).</summary>
public enum MirrorSource { Shard = 0, Ranged = 1, Heavy = 2 }

/// <summary>Prizma birlesik etkisi.</summary>
public enum PrismEffect { None = 0, Shatter = 1, Scatter = 2, Weight = 3 }

public struct MirrorCharge
{
    public float damage;
    public MirrorSource source;
    /// <summary>Kaynak dusman turunun kucuk anahtari (farkli kaynak denetimi).</summary>
    public int typeKey;
    public long root;
    /// <summary>Isabeti ikincil olgu (yakin dovus kirigi, salvo).</summary>
    public bool fragment;
    public float until;
}

/// <summary>
/// Ayna yorunge havuzu (P14-P18): sinirli kaynak. Kusursuz Parry ile saklanan mermi ya da yakin dovus kirigi (aralikli)
/// dolar; saldiri girdisi en eskisini salar (P15), Prizma iki farkli kaynagi birlestirir (P16), gelen mermiyi engellemek
/// bir mermi harcar (P17, aralikli), tam havuzda sonraki kusursuz Parry salvo atar (P18, bekleme). Hasar tavanli.
/// </summary>
public sealed class MirrorPool
{
    public int capacity = 2;
    public float lifetime = 10f;
    public float damageCap = 28f;
    public float shardCooldown = 2.5f;
    public float interceptCooldown = 1.5f;
    public float salvoCooldown = 6f;
    public float fuseCooldown = 2f;

    private readonly List<MirrorCharge> charges = new List<MirrorCharge>();
    private float shardReadyAt = float.NegativeInfinity;
    private float interceptReadyAt = float.NegativeInfinity;
    private float salvoReadyAt = float.NegativeInfinity;
    private float fuseReadyAt = float.NegativeInfinity;

    public int Count { get { return charges.Count; } }
    public bool IsFull { get { return charges.Count >= Math.Max(1, capacity); } }
    public float Fill01 { get { return capacity <= 0 ? 0f : Math.Min(1f, charges.Count / (float)capacity); } }
    public IReadOnlyList<MirrorCharge> All { get { return charges; } }

    public bool TryStore(MirrorCharge c, float now)
    {
        Expire(now);
        if (IsFull) return false;
        c.damage = Math.Max(0f, Math.Min(c.damage, damageCap));
        c.until = now + lifetime;
        charges.Add(c);
        return true;
    }

    /// <summary>Yakin dovus kusursuz Parry'si: sinirli enerji kirigi (aralikli, ikincil isabet).</summary>
    public bool TryStoreShard(float damage, int typeKey, long root, float now)
    {
        if (now < shardReadyAt) return false;
        if (!TryStore(new MirrorCharge { damage = damage, source = MirrorSource.Shard, typeKey = typeKey, root = root, fragment = true }, now)) return false;
        shardReadyAt = now + shardCooldown;
        return true;
    }

    public void Expire(float now)
    {
        for (int i = charges.Count - 1; i >= 0; i--) if (now >= charges[i].until) charges.RemoveAt(i);
    }

    public bool TryTakeOldest(float now, out MirrorCharge c)
    {
        Expire(now);
        if (charges.Count == 0) { c = default(MirrorCharge); return false; }
        c = charges[0];
        charges.RemoveAt(0);
        return true;
    }

    private static bool Distinct(MirrorCharge a, MirrorCharge b) { return a.source != b.source || a.typeKey != b.typeKey; }

    /// <summary>P16: en eski iki farkli kaynakli mermiyi birlikte alir (aralikli). Yoksa false (havuz degismez).</summary>
    public bool TryTakeFusion(float now, out MirrorCharge a, out MirrorCharge b)
    {
        a = default(MirrorCharge); b = default(MirrorCharge);
        Expire(now);
        if (now < fuseReadyAt || charges.Count < 2) return false;
        for (int j = 1; j < charges.Count; j++)
        {
            if (!Distinct(charges[0], charges[j])) continue;
            a = charges[0]; b = charges[j];
            charges.RemoveAt(j);
            charges.RemoveAt(0);
            fuseReadyAt = now + fuseCooldown;
            return true;
        }
        return false;
    }

    /// <summary>P17: gelen mermiyi engellemek icin en eski mermiyi harcar (aralikli).</summary>
    public bool TrySpendIntercept(float now)
    {
        Expire(now);
        if (now < interceptReadyAt || charges.Count == 0) return false;
        charges.RemoveAt(0);
        interceptReadyAt = now + interceptCooldown;
        return true;
    }

    public bool SalvoReady(float now) { Expire(now); return IsFull && now >= salvoReadyAt; }

    /// <summary>P18: tam havuzu salvo icin bosaltir (bekleme). Bosaltilan mermiler sirayla listeye yazilir.</summary>
    public int TakeSalvo(float now, List<MirrorCharge> into)
    {
        if (!SalvoReady(now)) return 0;
        int n = charges.Count;
        if (into != null) into.AddRange(charges);
        charges.Clear();
        salvoReadyAt = now + salvoCooldown;
        return n;
    }

    public void Reset()
    {
        charges.Clear();
        shardReadyAt = float.NegativeInfinity;
        interceptReadyAt = float.NegativeInfinity;
        salvoReadyAt = float.NegativeInfinity;
        fuseReadyAt = float.NegativeInfinity;
    }
}

/// <summary>P16 Prizma tablosu (kucuk, veri gibi) ve P18 salvo hasari.</summary>
public static class PrismTable
{
    // Satir/sutun: Shard, Ranged, Heavy (simetrik).
    private static readonly PrismEffect[,] table =
    {
        { PrismEffect.Shatter, PrismEffect.Shatter, PrismEffect.Weight },
        { PrismEffect.Shatter, PrismEffect.Scatter, PrismEffect.Weight },
        { PrismEffect.Weight,  PrismEffect.Weight,  PrismEffect.Weight },
    };

    public static PrismEffect Resolve(MirrorSource a, MirrorSource b) { return table[(int)a, (int)b]; }

    /// <summary>Birlesik hasar: birincinin tamami + ikincinin secondShare'i, tavanli.</summary>
    public static float FusedDamage(float a, float b, float secondShare, float cap)
    {
        float d = Math.Max(a, b) + Math.Min(a, b) * secondShare;
        return d > cap ? cap : d;
    }

    /// <summary>Salvo mermisinin hasari: mermi tavanli; ayni bossa ikinci ve sonraki mermiler azaltilmis.</summary>
    public static float SalvoBoltDamage(float stored, int index, bool boss, float boltCap, float bossFollowShare)
    {
        float d = Math.Min(stored, boltCap);
        if (boss && index > 0) d *= bossFollowShare;
        return d;
    }
}

// ───────────────────────── Muhafiz (H06-H10) ─────────────────────────

/// <summary>
/// Siginak (H06-H09). Tek etkin alan: yeni engelleme alani tasir ve yeniler (birikmez). Icerideyken hasar azaltma;
/// ilk agir darbe ek koruma (H07, alan basina bir), ilk agir darbe savrulmaz ve alan zayiflar (H08, alan basina bir +
/// genel aralik); alandan cikinca kisa tasinan koruma (H09, alan basina aralikli). Kurban edilince kisa kilit (H10).
/// </summary>
public sealed class SanctuaryZone
{
    public float radius = 3.4f;
    public float duration = 5.5f;
    public float reduction = 0.25f;
    public float weakRadius = 2.4f;
    public float weakReduction = 0.12f;
    public float spawnCooldown = 2.5f;
    public float fortifyInterval = 6f;
    public float wardSeconds = 2.2f;
    public float wardShare = 0.6f;
    public float wardRefresh = 3f;
    public float sacrificeLockout = 8f;

    private bool active;
    private float x, y, until;
    private bool weakened, aegisUsed, fortifyUsed, wasInside;
    private float nextSpawnAt = float.NegativeInfinity;
    private float nextFortifyAt = float.NegativeInfinity;
    private float wardUntil = float.NegativeInfinity;
    private float wardReduction;
    private float nextWardAt = float.NegativeInfinity;

    public bool Active(float now) { return active && now < until; }
    public float X { get { return x; } }
    public float Y { get { return y; } }
    public bool Weakened { get { return weakened; } }
    public float Radius { get { return weakened ? weakRadius : radius; } }
    public float Remaining(float now) { return Active(now) ? until - now : 0f; }

    /// <summary>Yeni alan (eskisi varsa yerini alir). replaced: eski alan vardi.</summary>
    public bool TrySpawn(float px, float py, float now, out bool replaced)
    {
        replaced = Active(now);
        if (now < nextSpawnAt) return false;
        active = true;
        x = px; y = py;
        until = now + duration;
        weakened = false; aegisUsed = false; fortifyUsed = false;
        wasInside = true;
        nextSpawnAt = now + spawnCooldown;
        return true;
    }

    public bool Contains(float px, float py, float now)
    {
        if (!Active(now)) return false;
        return TrailGeometry.Dist(px, py, x, y) <= Radius;
    }

    public float InsideReduction(float now) { return Active(now) ? (weakened ? weakReduction : reduction) : 0f; }

    /// <summary>H07: alan basina bir kez agir darbe ek korumasi.</summary>
    public bool TryAegis(float now)
    {
        if (!Active(now) || aegisUsed) return false;
        aegisUsed = true;
        return true;
    }

    /// <summary>H08: alan basina bir kez (genel aralikla) agir darbe savrulmaz; alan zayiflar.</summary>
    public bool TryFortify(float now)
    {
        if (!Active(now) || fortifyUsed || now < nextFortifyAt) return false;
        fortifyUsed = true;
        weakened = true;
        nextFortifyAt = now + fortifyInterval;
        return true;
    }

    /// <summary>H09: her kare iceride mi bilgisi; iceriden disari cikis tasinan korumayi baslatir (aralikli). Basladiysa true.</summary>
    public bool ObserveInside(bool inside, float now)
    {
        bool started = false;
        if (Active(now) && wasInside && !inside && now >= nextWardAt)
        {
            wardReduction = InsideReduction(now) * wardShare;
            wardUntil = now + wardSeconds;
            nextWardAt = now + wardRefresh;
            started = true;
        }
        wasInside = inside && Active(now);
        return started;
    }

    /// <summary>Tasinan koruma (alan bitince de biter).</summary>
    public float WardReduction(float now) { return Active(now) && now < wardUntil ? wardReduction : 0f; }

    /// <summary>H10: alan kendini feda eder (kilit). Alan yoksa false.</summary>
    public bool TrySacrifice(float now)
    {
        if (!Active(now)) return false;
        Clear();
        nextSpawnAt = now + sacrificeLockout;
        return true;
    }

    public void Clear()
    {
        active = false;
        weakened = false; aegisUsed = false; fortifyUsed = false; wasInside = false;
        wardUntil = float.NegativeInfinity;
        wardReduction = 0f;
    }

    public void Reset()
    {
        Clear();
        nextSpawnAt = float.NegativeInfinity;
        nextFortifyAt = float.NegativeInfinity;
        nextWardAt = float.NegativeInfinity;
    }
}

public static class BastionRules
{
    /// <summary>
    /// H10: alan icindeki olumcul darbe. Run hakki harcanmadiysa darbe oyuncuyu minHealth'te birakacak kadar kirpilir.
    /// Olumcul degilse ya da hak yoksa darbe degismez. saved: kurtarma oldu.
    /// </summary>
    public static float ClampLethal(float incoming, float currentHealth, float minHealth, bool spent, out bool saved)
    {
        saved = false;
        if (spent || incoming <= 0f || currentHealth <= 0f || incoming < currentHealth) return incoming;
        saved = true;
        return Math.Max(0f, currentHealth - Math.Max(0.5f, minHealth));
    }
}

// ───────────────────────── Arindirici (H14-H18) ─────────────────────────

/// <summary>H14 Arinma: her N gecerli Insan Kalbi tetiklemesinde bir arinma (en kisa aralikla; aralikta sayilmaz).</summary>
public sealed class CleanseCadence
{
    public int everyN = 2;
    public float cooldown = 4f;
    private int count;
    private float readyAt = float.NegativeInfinity;

    public int Count { get { return count; } }

    public bool OnHeart(float now)
    {
        if (now < readyAt) return false;
        count++;
        if (count < Math.Max(1, everyN)) return false;
        count = 0;
        readyAt = now + cooldown;
        return true;
    }

    public void Reset() { count = 0; readyAt = float.NegativeInfinity; }
}

/// <summary>Beyaz Alev kazanc kaynagi (H18).</summary>
public enum FlameSource { CutBuff = 0, Cleanse = 1, Zone = 2, BossBreak = 3 }

/// <summary>
/// Beyaz Alev (H18): koparilan bag, temizlenen etki ve etkisizlesen alan doldurur; arindirilacak bir sey birakmayan
/// bosslarda gercek gard/denge kirilmasi sinirli alternatif enerji verir (aralikli). Doluyken sonraki gard kirma dalgayi
/// bosaltir; ardindan kilit (kilitte dolmaz).
/// </summary>
public sealed class WhiteFlame
{
    public const float Capacity = 100f;
    public float cutGain = 35f;
    public float cleanseGain = 25f;
    public float zoneGain = 20f;
    public float bossBreakGain = 30f;
    public float bossBreakInterval = 5f;
    public float lockout = 8f;

    public readonly BudgetPool Pool = new BudgetPool(Capacity);
    private float lockedUntil = float.NegativeInfinity;
    private float nextBossGainAt = float.NegativeInfinity;

    public bool Locked(float now) { return now < lockedUntil; }

    public float Add(FlameSource s, float now)
    {
        if (Locked(now)) return 0f;
        float g;
        switch (s)
        {
            case FlameSource.CutBuff: g = cutGain; break;
            case FlameSource.Cleanse: g = cleanseGain; break;
            case FlameSource.Zone: g = zoneGain; break;
            default:
                if (now < nextBossGainAt) return 0f;
                nextBossGainAt = now + bossBreakInterval;
                g = bossBreakGain;
                break;
        }
        return Pool.Add(g);
    }

    public bool Ready(float now) { return Pool.IsFull && !Locked(now); }

    public bool TryRelease(float now)
    {
        if (!Ready(now)) return false;
        Pool.Clear();
        lockedUntil = now + lockout;
        return true;
    }

    public void Reset()
    {
        Pool.Clear();
        lockedUntil = float.NegativeInfinity;
        nextBossGainAt = float.NegativeInfinity;
    }
}

// ───────────────────────── inceleme 4 (Codex, be77ef5..056c49a) saf kurallari ─────────────────────────

/// <summary>
/// Ayna mermisinin isabet sinifi (inceleme 4, madde 1). Yalniz yakalanmis gercek merminin ILK isabeti birincildir;
/// kirik (P14), salvo (P18) ve iki kirik birlesimi (P16) ikincil hasar yolundan gider.
/// </summary>
public static class MirrorBoltRules
{
    public static bool IsPrimaryHit(bool fragment, int hitsSoFar) { return !fragment && hitsSoFar == 0; }
}

/// <summary>
/// Kirik Suret (D09) temas kurali (inceleme 4, madde 7). Taahhutte hedef surete sabitlenir; suret yalniz saldiri gercekten
/// onun konumuna ulasirsa tuketilir ve patlar. Yakin dovus: etkin evrede erisim + yay icinde (nisan donuk; donemedigi
/// suret yay disinda kalir). Mermi: merminin bu kare katettigi parca suretin yaricapindan gecerse (duvara carpan mermi
/// oraya hic varmaz).
/// </summary>
public static class DecoyStrikeRules
{
    /// <summary>Suretin gorunen yaricapi + kucuk pay.</summary>
    public const float DecoyRadius = 0.45f;
    /// <summary>Mermili saldirinin surete ulasmasi icin taninan en uzun sure (sn); sonra kayit duser.</summary>
    public const float RangedWindow = 3f;

    public static bool MeleeReaches(float ox, float oy, float aimX, float aimY, float reach, float arcDegrees, float px, float py)
    {
        float dx = px - ox, dy = py - oy;
        float d = (float)Math.Sqrt(dx * dx + dy * dy);
        if (d > Math.Max(0f, reach) + DecoyRadius) return false;
        if (d <= DecoyRadius || arcDegrees >= 359f) return true;
        float al = (float)Math.Sqrt(aimX * aimX + aimY * aimY);
        if (al < 0.0001f) return false;
        float cos = (dx * aimX + dy * aimY) / (d * al);
        if (cos > 1f) cos = 1f; else if (cos < -1f) cos = -1f;
        float angle = (float)(Math.Acos(cos) * 180.0 / Math.PI);
        // Suretin acisal genisligi yay sinirina pay olarak eklenir.
        float pad = (float)(Math.Atan2(DecoyRadius, Math.Max(DecoyRadius, d)) * 180.0 / Math.PI);
        return angle <= arcDegrees * 0.5f + pad;
    }

    public static bool ProjectileReaches(float ax, float ay, float bx, float by, float px, float py)
    {
        return TrailGeometry.DistanceToSegment(px, py, ax, ay, bx, by) <= DecoyRadius;
    }
}
