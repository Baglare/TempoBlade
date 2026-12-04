using System.Collections.Generic;
using UnityEngine;

/// <summary>Alan noktasinin turu (Hat 3D). Hazard: dusulebilir bosluk (yarik). Rally: dusmanlarin yoneldigi nokta (emir noktasi).</summary>
public enum FieldPointKind { Hazard = 0, Rally = 1 }

/// <summary>
/// Dusman alan noktalari (Hat 3D, Docs/design/vahsi-dev.md bolum 5): arenanin, dusman yapay zekasinin okudugu genel noktalari.
/// Yarik (AstralArenaProps) bosluklarini Hazard olarak kaydeder; ileride bir boss (ör. Kralin Komutani'nin emir noktasi,
/// yazi-masasi-2.md 4.2) Rally noktasi kaydedebilir. Saf mantik + statik kayit; MonoBehaviour degildir, harness'te derlenir.
///
/// Koordinatlar: nokta merkezi SAHNE uzayinda (x, z metre) ve yaricapi sahne metresidir (yarik verisi boyle tutulur);
/// dusman konumu OYUN duzlemindedir (x, y) ve sahneye y * yScale ile cevrilir (yScale = 1 / sin(35)). Kenar uzakligi
/// sahne metresidir; yarigin dusurme kurali (AstralArenaProps.RiftEdge) de sahne metresiyle olcer.
/// </summary>
public static class EnemyFieldPoints
{
    public struct Point
    {
        public int owner;
        public FieldPointKind kind;
        /// <summary>Sahne uzayi merkezi (x, z).</summary>
        public Vector2 sceneCenter;
        /// <summary>Hazard: boslugun yaricapi (sahne metresi). Rally: varis yaricapi.</summary>
        public float radius;
        /// <summary>Oyun duzlemi y -> sahne z carpani (1 / sin(egim)); 1 = esit.</summary>
        public float yScale;
        /// <summary>Rally: bu zamana kadar gecerli (Time.time); 0 ya da eksi = suresiz.</summary>
        public float until;
    }

    private static readonly List<Point> points = new List<Point>();

    public static int Count => points.Count;
    public static IReadOnlyList<Point> All => points;

    public static void Add(Point p)
    {
        if (p.yScale <= 0f) p.yScale = 1f;
        points.Add(p);
    }

    public static void AddHazard(int owner, Vector2 sceneCenter, float radius, float yScale) =>
        Add(new Point { owner = owner, kind = FieldPointKind.Hazard, sceneCenter = sceneCenter, radius = radius, yScale = yScale });

    public static void AddRally(int owner, Vector2 sceneCenter, float radius, float yScale, float until = 0f) =>
        Add(new Point { owner = owner, kind = FieldPointKind.Rally, sceneCenter = sceneCenter, radius = radius, yScale = yScale, until = until });

    /// <summary>Bu sahibin butun noktalarini kaldirir (oda kapaninca, emir bitince).</summary>
    public static int Remove(int owner) => points.RemoveAll(p => p.owner == owner);

    public static void Clear() => points.Clear();

    public static bool HasHazards
    {
        get
        {
            for (int i = 0; i < points.Count; i++) if (points[i].kind == FieldPointKind.Hazard) return true;
            return false;
        }
    }

    public static Vector2 ToScene(Vector2 gameplay, float yScale) => new Vector2(gameplay.x, gameplay.y * yScale);
    public static Vector2 ToGameplay(Vector2 scene, float yScale) => new Vector2(scene.x, scene.y / (yScale > 0f ? yScale : 1f));
    /// <summary>Sahne yonunu oyun duzlemine cevirir (birim degil).</summary>
    public static Vector2 DirToGameplay(Vector2 sceneDir, float yScale) => new Vector2(sceneDir.x, sceneDir.y / (yScale > 0f ? yScale : 1f));
    public static Vector2 DirToScene(Vector2 gameplayDir, float yScale) => new Vector2(gameplayDir.x, gameplayDir.y * yScale);

    /// <summary>
    /// En yakin boslugun kenarina uzaklik (sahne metresi; icerideyse eksi). Bosluk yoksa float.MaxValue ve index -1.
    /// </summary>
    public static float HazardEdge(Vector2 gameplayPos, out int index)
    {
        index = -1;
        float best = float.MaxValue;
        for (int i = 0; i < points.Count; i++)
        {
            Point p = points[i];
            if (p.kind != FieldPointKind.Hazard) continue;
            float d = Vector2.Distance(ToScene(gameplayPos, p.yScale), p.sceneCenter) - p.radius;
            if (d < best) { best = d; index = i; }
        }
        return best;
    }

    /// <summary>Gecerli (suresi dolmamis) en yakin Rally noktasi; oyun duzleminde.</summary>
    public static bool TryNearestRally(Vector2 gameplayPos, float now, out Vector2 gameplayPoint, out float sceneRadius)
    {
        gameplayPoint = default;
        sceneRadius = 0f;
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < points.Count; i++)
        {
            Point p = points[i];
            if (p.kind != FieldPointKind.Rally || (p.until > 0f && now > p.until)) continue;
            Vector2 g = ToGameplay(p.sceneCenter, p.yScale);
            float d = Vector2.Distance(gameplayPos, g);
            if (d < best) { best = d; gameplayPoint = g; sceneRadius = p.radius; found = true; }
        }
        return found;
    }
}

/// <summary>
/// Yarik zekasi (Hat 3D): dusman hareketinin bosluklara karsi kurallari. Saf; EnemyLocomotion ve EnemyBrain cagirir.
///
/// 1) Dolasma: yolu bosluga giren dusman kenara paralel kayar (eskiden yarigin collider'inda takili kaliyordu).
/// 2) Kenar tedirginligi: dusulebilen dusman kenar bandinda (cautionBand) bosluga dogru yurumez, yavaslar; saldiri atilmasi da
///    bitis noktasi kenara RiftEdge'den yakin dusmeyecek kadar kisalir. Vahsi (Zemberek) kenari umursamaz.
/// 3) Sikistirma: oyuncu bir boslugun kenarina yakinsa bekleyen ve yaklasan dusmanlar oyuncunun "acik" tarafina dizilir;
///    bosluk oyuncunun arkasinda kalir. Kacis yolu kurali (EscapeLanes) yine gecerlidir; bu yalniz tercih edilen acidir.
/// Kendiliginden dusme yoktur: yarik collider'i kati engeldir, dusus yalniz agir darbeyle (AstralArenaProps).
/// </summary>
public static class RiftAwareness
{
    /// <summary>Kenar bandi (sahne metresi): bu bandin icinde dusulebilen dusman bosluga dogru yurumez.</summary>
    public const float CautionBand = 1.6f;
    /// <summary>Bandin en dibinde (kenarda) yuruyus hizi carpani.</summary>
    public const float CautionSpeed = 0.55f;
    /// <summary>Dolasma: ileri bakis noktasi kenara bundan yakinsa (sahne metresi) yon kenara paralel cevrilir.</summary>
    public const float SkirtMargin = 0.35f;
    /// <summary>Saldiri atilmasinin bitisi kenara en cok bu kadar yaklasir (AstralArenaProps.RiftEdge ile ayni: 1,1).</summary>
    public const float LungeEdge = 1.1f;
    /// <summary>Sikistirma: oyuncu bir boslugun kenarina bu kadar (sahne metresi) yakinsa dusmanlar acik tarafa dizilir.</summary>
    public const float CornerReach = 3.5f;
    /// <summary>Sikistirma: acik tarafa gecmemis dusman vurmadan once en cok bu kadar (sn) yer degistirir. Kullanici karari
    /// (2026-12-05, vahsi-dev.md acik karar 7): 1,2 sn'lik nefes payi 0,6'ya indi, baski artti.</summary>
    public const float CornerHold = 0.6f;
    /// <summary>Sikistirma: bekleme penceresinden sonra bu kadar (sn) serbestce saldirir; sonra pencere yeniden acilabilir.</summary>
    public const float CornerFree = 2.0f;
    /// <summary>Sikistirma acik mi. Oyun hep acik calisir; yalniz Unity testi karsilastirma icin bir sure kapatir.</summary>
    public static bool CornerEnabled = true;

    /// <summary>
    /// Yuruyus yonunu bosluklara gore duzeltir. heed: kenar tedirginligi (dusulebilen dusman); false ise yalniz dolasma.
    /// goal: yuruyusun hedefi (kenara paralel donusun hangi yana olacagini secer; yoksa mevcut yon). Donus: yeni yon (birim)
    /// ve hiz carpani.
    /// </summary>
    public static Vector2 Steer(Vector2 pos, Vector2 dir, float look, bool heed, Vector2? goal, out float speedScale)
    {
        speedScale = 1f;
        if (dir.sqrMagnitude < 0.0001f || !EnemyFieldPoints.HasHazards) return dir;
        dir = dir.normalized;
        Vector2 ahead = pos + dir * Mathf.Max(0.2f, look);
        float edgeNow = EnemyFieldPoints.HazardEdge(pos, out int iNow);
        float edgeAhead = EnemyFieldPoints.HazardEdge(ahead, out int iAhead);
        int index = edgeAhead < edgeNow ? iAhead : iNow;
        if (index < 0) return dir;
        EnemyFieldPoints.Point p = EnemyFieldPoints.All[index];
        float band = heed ? CautionBand : SkirtMargin;
        float edge = Mathf.Min(edgeNow, edgeAhead);
        if (edge > band) return dir;

        // Sahne uzayinda calis: kenar normali boslugun merkezinden disari.
        Vector2 sPos = EnemyFieldPoints.ToScene(pos, p.yScale);
        Vector2 outward = sPos - p.sceneCenter;
        outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector2.up;
        Vector2 sDir = EnemyFieldPoints.DirToScene(dir, p.yScale).normalized;
        float inward = -Vector2.Dot(sDir, outward);
        if (heed && edgeNow < band)
            speedScale = Mathf.Lerp(CautionSpeed, 1f, Mathf.Clamp01(Mathf.Max(0f, edgeNow) / band));
        if (inward <= 0f)
        {
            // Bosluktan uzaklasiyor ya da paralel: yon ayni; tedirgin dusman kenardan ayrilirken hizlanir.
            if (inward < -0.5f) speedScale = 1f;
            return dir;
        }
        // Bosluga dogru: iceri bileseni at (kenara paralel kay). Hedef karsi yakadaysa teget, hedefe yakin yanda secilir.
        Vector2 tangent = sDir + outward * inward;
        if (tangent.sqrMagnitude < 0.04f)
        {
            Vector2 t = new Vector2(-outward.y, outward.x);
            Vector2 toward = goal.HasValue ? EnemyFieldPoints.DirToScene(goal.Value - pos, p.yScale) : sDir;
            if (Vector2.Dot(t, toward) < 0f) t = -t;
            tangent = t;
        }
        // Kenarin icine girmis (sikismis) ise biraz disari da it.
        if (edgeNow < 0.05f) tangent += outward * 0.6f;
        return EnemyFieldPoints.DirToGameplay(tangent.normalized, p.yScale).normalized;
    }

    /// <summary>Saldiri atilmasi: bitis noktasi kenara LungeEdge'den yakin dusmeyecek kadar kisaltilir (heed olan dusman).</summary>
    public static float ClampLunge(Vector2 pos, Vector2 dir, float distance)
    {
        if (distance <= 0f || dir.sqrMagnitude < 0.0001f || !EnemyFieldPoints.HasHazards) return distance;
        dir = dir.normalized;
        float edgeStart = EnemyFieldPoints.HazardEdge(pos, out _);
        // Zaten kenardaysa ve atilma kenari daha da yaklastiriyorsa: atilma olmaz (yerinde vurur).
        const int steps = 12;
        float safe = 0f;
        for (int i = 1; i <= steps; i++)
        {
            float d = distance * i / steps;
            float e = EnemyFieldPoints.HazardEdge(pos + dir * d, out _);
            if (e < LungeEdge && e < edgeStart) break;
            safe = d;
        }
        return safe;
    }

    /// <summary>
    /// Sikistirma acisi: oyuncu bir boslugun kenarina CornerReach'ten yakinsa, oyuncudan bosluk merkezinin TERSINE bakan aci
    /// (derece, oyun duzlemi). Dusman bu aciya yerlesirse bosluk oyuncunun arkasinda kalir.
    /// </summary>
    public static bool TryCornerAngle(Vector2 playerPos, out float angleDeg)
    {
        angleDeg = 0f;
        if (!CornerEnabled || !EnemyFieldPoints.HasHazards) return false;
        float edge = EnemyFieldPoints.HazardEdge(playerPos, out int index);
        if (index < 0 || edge > CornerReach) return false;
        EnemyFieldPoints.Point p = EnemyFieldPoints.All[index];
        Vector2 away = EnemyFieldPoints.ToScene(playerPos, p.yScale) - p.sceneCenter;
        if (away.sqrMagnitude < 0.0001f) return false;
        Vector2 g = EnemyFieldPoints.DirToGameplay(away.normalized, p.yScale);
        angleDeg = Mathf.Atan2(g.y, g.x) * Mathf.Rad2Deg;
        return true;
    }

    /// <summary>Bekleme/yaklasma noktasi kenar bandinin icindeyse bosluktan disari, bandin disina itilir.</summary>
    public static Vector2 KeepOffEdge(Vector2 point, float band = CautionBand)
    {
        float edge = EnemyFieldPoints.HazardEdge(point, out int index);
        if (index < 0 || edge >= band) return point;
        EnemyFieldPoints.Point p = EnemyFieldPoints.All[index];
        Vector2 s = EnemyFieldPoints.ToScene(point, p.yScale);
        Vector2 outward = s - p.sceneCenter;
        outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector2.up;
        Vector2 moved = p.sceneCenter + outward * (p.radius + band);
        return EnemyFieldPoints.ToGameplay(moved, p.yScale);
    }

    /// <summary>
    /// Sikistirma yan adimi: oyuncunun cevresinde selfDeg'den corner+spread'e dogru en cok maxStep derece; aci her zaman
    /// acik taraftan dolasir, bosluk yonunu (corner+180) asla gecmez. En kisa aci yolu bosluga girip kenar itisiyle geri
    /// donuyor, dusman oyuncu ile bosluk arasinda takiliyordu (vahsi-dev.md bolum 8).
    /// </summary>
    public static float StepAroundOpenSide(float selfDeg, float corner, float spread, float maxStep)
    {
        float rel = Mathf.DeltaAngle(corner, selfDeg);            // -180..180, 0 = acik tarafin ortasi
        return corner + Mathf.MoveTowards(rel, spread, maxStep);  // sarmadan: +-180'i gecmez
    }

    /// <summary>Sikistirma adiminin hedefi en az bu kadar (sahne/oyun metresi) ileride olur; hareketin durma payi 0,15-0,2 m.</summary>
    public const float MinStepArc = 0.35f;

    /// <summary>radius yaricapli cemberde MinStepArc yayinin derecesi (adimin alt siniri).</summary>
    public static float MinStepDegrees(float radius) => radius > 0.01f ? MinStepArc / radius * Mathf.Rad2Deg : 0f;

    /// <summary>
    /// Sikistirma, saldiri karari: dusman kendi acisindan offDegrees uzaktayken vurmadan once beklesin mi. 35 dereceden
    /// yakinsa pencere sifirlanir; uzaksa CornerHold sn bekler, CornerFree sn serbest saldirir, sonra pencere yeniden acilir.
    /// holdStart dusmanin kendi alani (baslangic -100).
    /// </summary>
    public static bool HoldBeforeStrike(float offDegrees, float now, ref float holdStart)
    {
        if (offDegrees < 35f) { holdStart = -100f; return false; }
        if (now - holdStart > CornerHold + CornerFree) holdStart = now;
        return now - holdStart < CornerHold;
    }
}
