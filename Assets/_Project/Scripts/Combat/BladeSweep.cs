using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kilicin gercek hareketine bagli vurus tespiti (2D oyun duzleminde).
///
/// Bicak bir dogru parcasi (taban -> uc) olarak ele alinir. Aktifken her karede bicagin onceki ve simdiki
/// konumu arasindaki alan, parca boyunca orneklenen noktalarin CircleCast'iyle taranir; hizli savuruslarda
/// hedefin "icinden gecme" (tunelleme) olmaz. Ayni savurusta her collider en fazla bir kez bildirilir.
///
/// Iki bicak kaynagi:
/// - Prosedurel yay (BeginArc): animasyon yokken; bicak, sure boyunca nisan yonunde bir yay cizer.
/// - 3D bicak noktalari (BeginTracked): bladeBase / bladeTip Transform'larinin ekran (XY) konumu kullanilir.
///   2.5D gorunumde 3D model 2D collider'larla ayni ekran duzleminde durdugu icin XY dogrudan kullanilabilir.
///
/// Hasar, parry ve deflect kararlarini bu bilesen vermez; yalnizca degen collider'lari geri cagirimla bildirir.
/// </summary>
public class BladeSweep : MonoBehaviour
{
    [Tooltip("Taramanin carpacagi layer'lar.")]
    public LayerMask layers = ~0;

    [Tooltip("Bicagin kalinligi (yaricap, oyun birimi).")]
    public float bladeRadius = 0.12f;

    [Tooltip("Bicak boyunca orneklenen nokta sayisi.")]
    [Range(2, 12)] public int samples = 5;

    [Tooltip("Trigger collider'lara da carp (dusman silah hitbox'lari trigger).")]
    public bool hitTriggers = true;

    [Header("3D bicak noktalari (animasyonlu kullanim)")]
    public Transform bladeBase;
    public Transform bladeTip;

    [Header("Oyun ekraninda iz")]
    [Tooltip("Taranan alani Game penceresinde de cizer (gizmo ayarindan bagimsiz).")]
    public bool showInGame = true;
    public Color trailInnerColor = new Color(0.55f, 0.36f, 0.96f, 0.45f);
    public Color trailOuterColor = new Color(0.13f, 0.83f, 0.93f, 0.9f);
    [Tooltip("Izin ekranda kalma suresi (sn).")]
    public float trailTime = 0.25f;

    [Header("Hata ayiklama")]
    [Tooltip("Her temasi Console'a yazar.")]
    public bool logHits = false;
    public bool drawGizmos = true;
    [Tooltip("Gizmo izinin ekranda kalma suresi (sn).")]
    public float gizmoTrailTime = 0.4f;

    [Header("Bicak-bicak temasi")]
    [Tooltip("Bu bicagin sahibi (bos ise kok nesne). Bicak-bicak temasinda karsi tarafa bildirilir.")]
    public GameObject owner;

    /// <summary>
    /// Atanirsa, bu savurus aktifken diger aktif savuruslarin bicaklariyla kesisme aranir; her karsi bicak
    /// savurus basina en fazla bir kez (karsi savurus, temas noktasi) ile bildirilir.
    /// Iki savurus birbirini collider olarak goremedigi icin temas parca-parca mesafesiyle bulunur.
    /// </summary>
    public Action<BladeSweep, Vector2> bladeContactHandler;

    /// <summary>Bu savurus parry'lenemez agir saldiri (koruma yayi bloklamaz; carpisma yine olur).</summary>
    [NonSerialized] public bool unparryable;

    /// <summary>Bu savurusun tasidigi dusman tehdidi kimligi (CombatCore.Threats); oyuncu savurusunda 0.</summary>
    [NonSerialized] public int threatId;

    public bool IsActive => active;
    public GameObject Owner => owner != null ? owner : transform.root.gameObject;
    /// <summary>Bicagin su anki konumu (taban, uc).</summary>
    public Vector2 CurrentBase => prevA;
    public Vector2 CurrentTip => prevB;
    /// <summary>V3 P5: ucun son karedeki hareketi (temas acisi; savurus yeni basladiysa sifir olabilir).</summary>
    public Vector2 TipMotion => prevB - lastB;
    /// <summary>V3 P5: bicak dogrultusu (tabandan uca).</summary>
    public Vector2 BladeDirection => prevB - prevA;
    /// <summary>
    /// V3 P5: savurusun ucunun yayi boyunca anlik hareket yonu (prosedurel yayda hareket henuz olusmamissa yayin teget yonu).
    /// </summary>
    public Vector2 TipMotionOrTangent
    {
        get
        {
            Vector2 m = prevB - lastB;
            if (m.sqrMagnitude > 1e-6f || mode != Mode.Arc) return m;
            Vector2 radial = prevB - (Vector2)transform.position;
            Vector2 tangent = clockwise ? new Vector2(radial.y, -radial.x) : new Vector2(-radial.y, radial.x);
            return tangent;
        }
    }

    private static readonly List<BladeSweep> activeSweeps = new List<BladeSweep>();
    /// <summary>Su an savurusta olan tum bicaklar.</summary>
    public static IReadOnlyList<BladeSweep> ActiveSweeps => activeSweeps;

    private enum Mode { Arc, Tracked }

    private bool active;
    private Mode mode;
    private float elapsed;
    private float duration;
    private Vector2 aimDir;
    private float innerRadius;
    private float outerRadius;
    private float arcDeg;
    private bool clockwise;
    private Vector2 prevA, prevB;
    private Vector2 lastA, lastB; // bir onceki karedeki bicak
    private Action<Collider2D, Vector2> onHit;
    private Action onEnd;

    private readonly HashSet<Collider2D> hitThisSweep = new HashSet<Collider2D>();
    private readonly HashSet<BladeSweep> bladesThisSweep = new HashSet<BladeSweep>();
    private readonly RaycastHit2D[] castBuffer = new RaycastHit2D[32];
    private readonly Collider2D[] overlapBuffer = new Collider2D[32];
    private readonly List<(Vector2 a0, Vector2 b0, Vector2 a1, Vector2 b1, float t)> gizmoQuads = new();

    /// <summary>Prosedurel yay savurusu baslatir. Calisan bir savurus varsa once o kapatilir (onEnd cagrilir).</summary>
    public void BeginArc(Vector2 aim, float inner, float outer, float arcDegrees, float seconds, bool isClockwise,
        Action<Collider2D, Vector2> hitCallback, Action endCallback)
    {
        Begin(Mode.Arc, seconds, hitCallback, endCallback);
        aimDir = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right;
        innerRadius = Mathf.Max(0f, inner);
        outerRadius = Mathf.Max(innerRadius + 0.05f, outer);
        arcDeg = Mathf.Clamp(arcDegrees, 1f, 360f);
        clockwise = isClockwise;
        ArcSegment(0f, out prevA, out prevB);
        lastA = prevA; lastB = prevB;
        ResolveContactsFirst();
        if (active) SweepStatic(prevA, prevB);
    }

    /// <summary>3D bicak noktalarini izleyen savurus baslatir (animasyon olaylariyla acilip kapatilir).</summary>
    public void BeginTracked(float seconds, Action<Collider2D, Vector2> hitCallback, Action endCallback)
    {
        if (bladeBase == null || bladeTip == null)
        {
            Debug.LogWarning("BladeSweep: bladeBase/bladeTip atanmamis; izlenen savurus baslatilamadi.", this);
            endCallback?.Invoke();
            return;
        }

        Begin(Mode.Tracked, seconds, hitCallback, endCallback);
        prevA = bladeBase.position;
        prevB = bladeTip.position;
        lastA = prevA; lastB = prevB;
        ResolveContactsFirst();
        if (active) SweepStatic(prevA, prevB);
    }

    /// <summary>Bu savurusun geri kalaninda verilen nesnenin collider'larina temas bildirilmez (carpisilan dusmana hasar gitmesin).</summary>
    public void IgnoreOwner(GameObject target)
    {
        if (!active || target == null) return;
        foreach (var col in target.GetComponentsInChildren<Collider2D>(true))
            hitThisSweep.Add(col);
    }

    /// <summary>Savurusu hemen bitirir (onEnd cagrilir).</summary>
    public void End()
    {
        if (!active) return;
        active = false;
        activeSweeps.Remove(this);
        var end = onEnd;
        onHit = null;
        onEnd = null;
        end?.Invoke();
    }

    private void Begin(Mode m, float seconds, Action<Collider2D, Vector2> hitCallback, Action endCallback)
    {
        End();
        mode = m;
        duration = Mathf.Max(0.01f, seconds);
        elapsed = 0f;
        onHit = hitCallback;
        onEnd = endCallback;
        hitThisSweep.Clear();
        bladesThisSweep.Clear();
        sweepCounter++;
        active = true;
        if (!activeSweeps.Contains(this)) activeSweeps.Add(this);
    }

    private void Update()
    {
        if (!active) return;

        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);

        Vector2 a, b;
        if (mode == Mode.Arc)
            ArcSegment(t, out a, out b);
        else
        {
            if (bladeBase == null || bladeTip == null) { End(); return; }
            a = bladeBase.position;
            b = bladeTip.position;
        }

        Vector2 fromA = prevA, fromB = prevB;
        lastA = prevA;
        lastB = prevB;
        prevA = a;
        prevB = b;

        // Bicak-bicak temasi govde taramasindan ONCE: ayni karede kilic hem karsi kilica hem oyuncuya degerse
        // carpisma kazanir ve vurus gitmez (eskiden Update sirasina gore once hasar gelebiliyordu).
        ResolveContactsFirst();
        if (!active) return;

        Sweep(fromA, fromB, a, b);
        if (t >= 1f) End();
    }

    // ------------------------------------------------------------ bicak-bicak temasi

    /// <summary>
    /// Bu bicagin temaslarini cozer: isleyicisi varsa kendisi karsi bicaklari arar; yoksa (dusman bicagi)
    /// isleyicisi olan aktif bicaklara (oyuncu saldirisi, parry korumasi) bu bicaga degip degmedigini sordurur.
    /// </summary>
    private void ResolveContactsFirst()
    {
        if (bladeContactHandler != null)
        {
            CheckBladeContacts();
            return;
        }

        for (int i = activeSweeps.Count - 1; i >= 0 && active; i--)
        {
            if (i >= activeSweeps.Count) continue;
            var other = activeSweeps[i];
            if (other == null || other == this || !other.active || other.bladeContactHandler == null) continue;
            if (other.Owner == Owner || other.bladesThisSweep.Contains(this)) continue;
            if (other.TryBladeContact(this, out Vector2 point))
            {
                other.bladesThisSweep.Add(this);
                other.bladeContactHandler.Invoke(this, point);
            }
        }
    }

    private void CheckBladeContacts()
    {
        if (bladeContactHandler == null) return;

        for (int i = activeSweeps.Count - 1; i >= 0; i--)
        {
            if (!active) return; // geri cagirim savurusu bitirmis olabilir
            if (i >= activeSweeps.Count) continue;
            var other = activeSweeps[i];
            if (other == null || other == this || !other.active) continue;
            if (other.Owner == Owner || bladesThisSweep.Contains(other)) continue;

            if (TryBladeContact(other, out Vector2 point))
            {
                bladesThisSweep.Add(other);
                bladeContactHandler.Invoke(other, point);
            }
        }
    }

    /// <summary>
    /// Iki bicak bu kare temas etti mi: simdiki bicaklar, ve her birinin ucunun son kare izledigi yol
    /// karsi bicaga yaricaplar toplamindan yakin mi. Hizli savuruslarda bicaklarin "icinden gecmesini" azaltir.
    /// </summary>
    public bool TryBladeContact(BladeSweep other, out Vector2 point)
    {
        float reach = bladeRadius + other.bladeRadius;
        float best = float.MaxValue;
        point = default;

        Consider(prevA, prevB, other.prevA, other.prevB, ref best, ref point);
        Consider(lastB, prevB, other.prevA, other.prevB, ref best, ref point);
        Consider(prevA, prevB, other.lastB, other.prevB, ref best, ref point);

        return best <= reach;
    }

    private static void Consider(Vector2 p1, Vector2 q1, Vector2 p2, Vector2 q2, ref float best, ref Vector2 point)
    {
        float d = SegmentDistance(p1, q1, p2, q2, out Vector2 c1, out Vector2 c2);
        if (d < best)
        {
            best = d;
            point = (c1 + c2) * 0.5f;
        }
    }

    /// <summary>Iki dogru parcasi arasindaki en kisa mesafe ve en yakin noktalar.</summary>
    private static float SegmentDistance(Vector2 p1, Vector2 q1, Vector2 p2, Vector2 q2, out Vector2 c1, out Vector2 c2)
    {
        Vector2 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Vector2.Dot(d1, d1), e = Vector2.Dot(d2, d2), f = Vector2.Dot(d2, r);
        float s, t;
        const float eps = 1e-6f;

        if (a <= eps && e <= eps) { s = t = 0f; }
        else if (a <= eps) { s = 0f; t = Mathf.Clamp01(f / e); }
        else
        {
            float c = Vector2.Dot(d1, r);
            if (e <= eps) { t = 0f; s = Mathf.Clamp01(-c / a); }
            else
            {
                float b = Vector2.Dot(d1, d2);
                float denom = a * e - b * b;
                s = denom > eps ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                t = (b * s + f) / e;
                if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
            }
        }

        c1 = p1 + d1 * s;
        c2 = p2 + d2 * t;
        return Vector2.Distance(c1, c2);
    }

    private void ArcSegment(float t, out Vector2 a, out Vector2 b)
    {
        float half = arcDeg * 0.5f;
        float start = clockwise ? half : -half;
        float end = clockwise ? -half : half;
        float angle = Mathf.Lerp(start, end, t);
        Vector2 dir = Rotate(aimDir, angle);
        Vector2 origin = transform.position;
        a = origin + dir * innerRadius;
        b = origin + dir * outerRadius;
    }

    private void SweepStatic(Vector2 a, Vector2 b) => Sweep(a, b, a, b);

    private void Sweep(Vector2 a0, Vector2 b0, Vector2 a1, Vector2 b1)
    {
        if (drawGizmos) gizmoQuads.Add((a0, b0, a1, b1, Time.time));
        if (showInGame) AddTrailSegment(a1, b1);

        var filter = new ContactFilter2D { useTriggers = hitTriggers };
        filter.SetLayerMask(layers);

        int n = Mathf.Max(2, samples);
        for (int i = 0; i < n; i++)
        {
            float s = i / (float)(n - 1);
            Vector2 p0 = Vector2.Lerp(a0, b0, s);
            Vector2 p1 = Vector2.Lerp(a1, b1, s);
            Vector2 delta = p1 - p0;
            float dist = delta.magnitude;

            if (dist < 0.0001f)
            {
                int c = Physics2D.OverlapCircle(p1, bladeRadius, filter, overlapBuffer);
                for (int k = 0; k < c; k++) Report(overlapBuffer[k], p1);
            }
            else
            {
                int c = Physics2D.CircleCast(p0, bladeRadius, delta / dist, filter, castBuffer, dist);
                for (int k = 0; k < c; k++) Report(castBuffer[k].collider, castBuffer[k].point);
            }

            if (!active) return; // geri cagirim savurusu bitirmis olabilir
        }
    }

    private void Report(Collider2D col, Vector2 point)
    {
        if (col == null || col.transform.root == transform.root) return; // kendine vurma
        if (!hitThisSweep.Add(col)) return;
        if (logHits) Debug.Log($"BladeSweep ({name}): temas -> {col.name}", col);
        onHit?.Invoke(col, point);
    }

    // ------------------------------------------------------------ oyun ekrani izi

    private struct TrailSeg { public Vector2 a, b; public float t; public int sweepId; }
    private readonly List<TrailSeg> trail = new List<TrailSeg>();
    private int sweepCounter;
    private GameObject trailObject;
    private Mesh trailMesh;
    private readonly List<Vector3> tVerts = new List<Vector3>();
    private readonly List<Color> tColors = new List<Color>();
    private readonly List<int> tTris = new List<int>();

    private void AddTrailSegment(Vector2 a, Vector2 b)
    {
        EnsureTrailObject();
        trail.Add(new TrailSeg { a = a, b = b, t = Time.time, sweepId = sweepCounter });
    }

    private void EnsureTrailObject()
    {
        if (trailObject != null) return;

        trailObject = new GameObject($"BladeSweepTrail ({name})");
        trailObject.hideFlags = HideFlags.DontSave;
        trailMesh = new Mesh { name = "BladeSweepTrail" };
        trailMesh.MarkDynamic();
        trailObject.AddComponent<MeshFilter>().sharedMesh = trailMesh;
        var mr = trailObject.AddComponent<MeshRenderer>();
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
        mr.sharedMaterial = new Material(shader) { name = "BladeSweepTrail" };
        mr.sortingOrder = 500;
        int vfxLayer = SortingLayer.NameToID("CharacterVFX");
        if (SortingLayer.IsValid(vfxLayer)) mr.sortingLayerID = vfxLayer;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private void LateUpdate()
    {
        if (trailMesh == null) return;

        float now = Time.time;
        trail.RemoveAll(s => now - s.t > trailTime);

        tVerts.Clear(); tColors.Clear(); tTris.Clear();
        for (int i = 1; i < trail.Count; i++)
        {
            var p = trail[i - 1];
            var c = trail[i];
            if (p.sweepId != c.sweepId) continue;

            float ap = 1f - Mathf.Clamp01((now - p.t) / Mathf.Max(0.01f, trailTime));
            float ac = 1f - Mathf.Clamp01((now - c.t) / Mathf.Max(0.01f, trailTime));
            int v = tVerts.Count;
            tVerts.Add(p.a); tVerts.Add(p.b); tVerts.Add(c.a); tVerts.Add(c.b);
            tColors.Add(Fade(trailInnerColor, ap)); tColors.Add(Fade(trailOuterColor, ap));
            tColors.Add(Fade(trailInnerColor, ac)); tColors.Add(Fade(trailOuterColor, ac));
            tTris.Add(v); tTris.Add(v + 1); tTris.Add(v + 3);
            tTris.Add(v); tTris.Add(v + 3); tTris.Add(v + 2);
        }

        trailMesh.Clear();
        trailMesh.SetVertices(tVerts);
        trailMesh.SetColors(tColors);
        trailMesh.SetTriangles(tTris, 0);
        trailMesh.RecalculateBounds();
    }

    private static Color Fade(Color c, float k) => new Color(c.r, c.g, c.b, c.a * k);

    private void OnDisable() => End();

    private void OnDestroy()
    {
        activeSweeps.Remove(this);
        if (trailObject != null) Destroy(trailObject);
        if (trailMesh != null) Destroy(trailMesh);
    }

    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    private void OnDrawGizmos()
    {
        if (!drawGizmos || gizmoQuads.Count == 0) return;
        float now = Application.isPlaying ? Time.time : 0f;
        gizmoQuads.RemoveAll(q => now - q.t > gizmoTrailTime);
        foreach (var q in gizmoQuads)
        {
            float alpha = 1f - Mathf.Clamp01((now - q.t) / Mathf.Max(0.01f, gizmoTrailTime));
            Gizmos.color = new Color(0.13f, 0.83f, 0.93f, alpha);
            Gizmos.DrawLine(q.a1, q.b1);
            Gizmos.color = new Color(0.55f, 0.36f, 0.96f, alpha * 0.6f);
            Gizmos.DrawLine(q.a0, q.a1);
            Gizmos.DrawLine(q.b0, q.b1);
        }
    }
}
