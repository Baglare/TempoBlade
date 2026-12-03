using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Parry'nin kimligi yazidan sekle gecti (1C). Kusursuz Parry: bicak boyunca, tabandan ucun biraz otesine kisa beyaz
/// kirik cizgi ve ondan ayrilan kucuk bir catlak. Normal Parry: yalniz bicak ucunda kisa, donuk gri kivilcim.
/// Saptirma: uca camgobegi kisa cizgi. Sesler ParrySystem -> AudioManager katmanlarindan (AudioRouting) gelir; kisa duraklama
/// ImpactDirector'in savunma olgusundandir. Bu sinif yalniz goruntudur, oynanisi etkilemez.
/// Kazinan yazi (Engrave, kullanici karari 2026-12-04): ilk Kusursuz Parry'lerde "KUSURSUZ" havada degil, bicak boyunca
/// yazilir; catlagin ayrildigi yerden iki parcaya bolunur, parcalar birbirinden kayip soner. Yazi ile sekil ayni an olur;
/// yazi sustuktan sonra kalan cizgi ayni seyi soyler. Risk: hizli acilarda ve kameraya dik bicakta okunmaz.
/// Bicak: dilimde HeroWeaponSocket gorselleri, yoksa PlayerCombat.bladeSweep noktalari (3D, Visual3D katmani). Hicbiri
/// yoksa oyun duzleminde oyuncudan Parry yonune cizilir. Zaman olceksizdir: duraklama sirasinda da gorunur.
/// </summary>
[DisallowMultipleComponent]
public class ParrySignature : MonoBehaviour
{
    private const int PoolSize = 4;
    private const int CrackPoints = 8;

    private static readonly Color PerfectColor = new Color(1f, 1f, 1f, 1f);
    private static readonly Color NormalColor = new Color(0.72f, 0.72f, 0.74f, 0.85f);
    private static readonly Color DeflectColor = new Color(0.13f, 0.83f, 0.93f, 0.95f);

    private ParrySystem parry;
    private PlayerCombat combat;
    private HeroWeaponSocket socket;
    private Material material;
    private readonly List<Line> pool = new List<Line>();
    private readonly Vector3[] points = new Vector3[CrackPoints + 1];

    // Kazinan yazi: iki parca (catlagin solu ve sagi).
    private const float EngraveHold = 0.34f;
    private const float EngraveBreak = 0.32f;
    private readonly TextMeshPro[] engraved = new TextMeshPro[2];
    private readonly Vector3[] engraveStart = new Vector3[2];
    private Vector3 engraveAlong, engraveUp;
    private Quaternion engraveRotation;
    private float engraveAge = -1f;
    private Camera viewCamera;
    private int seed = 17;

    private sealed class Line
    {
        public LineRenderer renderer;
        public Color color;
        public float width;
        public float age;
        public float life;
        public bool busy;
    }

    public static ParrySignature EnsureFor(GameObject player)
    {
        if (player == null) return null;
        ParrySignature s = player.GetComponent<ParrySignature>();
        return s != null ? s : player.AddComponent<ParrySignature>();
    }

    private void Awake()
    {
        parry = GetComponent<ParrySystem>();
        combat = GetComponent<PlayerCombat>();
    }

    private void OnEnable()
    {
        if (parry == null) parry = GetComponent<ParrySystem>();
        if (parry != null)
        {
            parry.OnParryResolved -= HandleResolved;
            parry.OnParryResolved += HandleResolved;
        }
    }

    private void OnDisable()
    {
        if (parry != null) parry.OnParryResolved -= HandleResolved;
        foreach (Line l in pool)
        {
            if (l.renderer == null) continue;
            l.busy = false;
            l.renderer.enabled = false;
        }
        HideEngraving();
    }

    private void OnDestroy()
    {
        foreach (Line l in pool)
            if (l.renderer != null) Destroy(l.renderer.gameObject);
        pool.Clear();
        if (material != null) Destroy(material);
        foreach (TextMeshPro t in engraved)
            if (t != null) Destroy(t.gameObject);
    }

    private void HandleResolved(ParryEventData data)
    {
        Vector3 basePos, tipPos;
        bool blade3D = TryBlade(out basePos, out tipPos);
        if (!blade3D)
        {
            Vector2 dir = data.parryDirection.sqrMagnitude > 0.001f ? data.parryDirection.normalized : Vector2.right;
            basePos = transform.position + (Vector3)(dir * 0.35f);
            tipPos = transform.position + (Vector3)(dir * 1.15f);
        }

        Vector3 axis = tipPos - basePos;
        float length = axis.magnitude;
        if (length < 0.05f) return;
        Vector3 along = axis / length;
        Vector3 side = SideOf(along, blade3D);
        Vector3 towardViewer = blade3D ? -ViewForward() * 0.04f : Vector3.zero;
        int layer = blade3D ? Iso3DLayer.Index : gameObject.layer;

        if (data.isRanged)
        {
            Vector3 a = tipPos - along * length * 0.25f + towardViewer;
            Vector3 b = tipPos + along * length * 0.18f + towardViewer;
            Emit(new[] { a, b }, DeflectColor, 0.03f, 0.1f, layer);
            return;
        }

        if (data.isPerfect)
        {
            // Ana catlak: tabandan ucun %15 otesine, birbirini izleyen kirik basamaklar.
            seed = seed * 1103515245 + 12345;
            float amplitude = Mathf.Clamp(length * 0.07f, 0.025f, 0.08f);
            Vector3 start = basePos + along * length * 0.05f + towardViewer;
            Vector3 end = tipPos + along * length * 0.15f + towardViewer;
            for (int i = 0; i <= CrackPoints; i++)
            {
                float t = i / (float)CrackPoints;
                float sign = (i % 2 == 0) ? 1f : -1f;
                float jitter = 0.55f + 0.45f * Hash01(seed + i * 31);
                float offset = (i == 0 || i == CrackPoints) ? 0f : sign * amplitude * jitter;
                points[i] = Vector3.Lerp(start, end, t) + side * offset;
            }
            Emit(points, PerfectColor, 0.075f, 0.18f, layer);

            // Ayrilan kucuk catlak: bicagin %60'indan yana, uc basamak.
            Vector3 fork = points[(int)(CrackPoints * 0.6f)];
            float forkSign = Hash01(seed + 7) > 0.5f ? 1f : -1f;
            Vector3 f1 = fork + (along * 0.35f + side * forkSign).normalized * length * 0.12f;
            Vector3 f2 = f1 + (along * 0.8f + side * forkSign * 0.4f).normalized * length * 0.1f;
            Emit(new[] { fork, f1, f2 }, PerfectColor, 0.04f, 0.14f, layer);
            return;
        }

        // Normal: ucta kisa, donuk kivilcim (bicagin yalniz son ceyregi).
        Vector3 n0 = tipPos - along * length * 0.22f + towardViewer;
        Vector3 n1 = tipPos - along * length * 0.08f + side * 0.03f + towardViewer;
        Vector3 n2 = tipPos + along * length * 0.04f + towardViewer;
        Emit(new[] { n0, n1, n2 }, NormalColor, 0.03f, 0.09f, layer);
    }

    /// <summary>Odak geri geldi (ParryFocusCue): bicak ucunda bir anlik kucuk isilti. Bicak yoksa hicbir sey cizmez.</summary>
    public void Glint()
    {
        if (!isActiveAndEnabled || !TryBlade(out Vector3 basePos, out Vector3 tipPos)) return;
        Vector3 axis = tipPos - basePos;
        if (axis.sqrMagnitude < 0.0025f) return;
        Vector3 along = axis.normalized;
        Vector3 side = SideOf(along, true);
        Vector3 c = tipPos - along * 0.06f - ViewForward() * 0.04f;
        Emit(new[] { c - side * 0.07f, c + side * 0.07f }, new Color(1f, 1f, 1f, 0.7f), 0.018f, 0.1f, Iso3DLayer.Index);
    }

    /// <summary>
    /// Yaziyi bicak boyunca kazir (yalniz 3D bicak varken). Okuma yonu ekranda soldan saga; catlagin ayrildigi yerde (%60)
    /// iki parcaya bolunur. Cizildiyse true; cagiran o zaman havaya ayrica yazi cikarmaz.
    /// </summary>
    public bool Engrave(string text)
    {
        if (!isActiveAndEnabled || string.IsNullOrEmpty(text) || text.Length < 2) return false;
        if (!TryBlade(out Vector3 basePos, out Vector3 tipPos)) return false;
        Vector3 forward = ViewForward();
        Vector3 axis = Vector3.ProjectOnPlane(tipPos - basePos, forward);
        float length = axis.magnitude;
        if (length < 0.25f) return false; // bicak kameraya dik: yazi okunmaz
        Vector3 along = axis / length;
        Vector3 start = basePos;
        Vector3 camRight = viewCamera != null ? viewCamera.transform.right : Vector3.right;
        if (Vector3.Dot(along, camRight) < 0f)
        {
            along = -along; // ters yazilmasin: okuma yonu ekranda soldan saga
            start = tipPos;
        }
        Vector3 up = Vector3.Cross(forward, along).normalized;
        float size = Mathf.Clamp(length * 2.4f, 2.4f, 3.6f); // 10 ~ 1 birim satir; kalin catlagin altinda kalmasin
        int cut = Mathf.Clamp(Mathf.RoundToInt(text.Length * 0.6f), 1, text.Length - 1);
        Vector3 split = start + along * length * 0.6f + up * (size * 0.085f) - forward * 0.12f; // catlagin hemen ustu

        engraveRotation = Quaternion.LookRotation(forward, up);
        engraveAlong = along;
        engraveUp = up;
        for (int i = 0; i < 2; i++)
        {
            TextMeshPro t = EngravingPart(i);
            t.font = CombatCallout.CurrentFont != null ? CombatCallout.CurrentFont : t.font;
            t.text = i == 0 ? text.Substring(0, cut) : text.Substring(cut);
            t.fontSize = size;
            t.color = Color.white;
            engraveStart[i] = split + along * (i == 0 ? -0.03f : 0.03f);
            t.transform.SetPositionAndRotation(engraveStart[i], engraveRotation);
            t.gameObject.SetActive(true);
        }
        engraveAge = 0f;
        return true;
    }

    private TextMeshPro EngravingPart(int i)
    {
        if (engraved[i] != null) return engraved[i];
        var go = new GameObject("ParryEngraving" + i);
        go.layer = Iso3DLayer.Index >= 0 ? Iso3DLayer.Index : 0;
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.alignment = i == 0 ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
        t.rectTransform.pivot = new Vector2(i == 0 ? 1f : 0f, 0.5f);
        t.rectTransform.sizeDelta = Vector2.zero;
        t.characterSpacing = 6f;
        t.fontStyle = FontStyles.Normal;
        t.sortingOrder = 61;
        t.outlineWidth = 0.22f; // koyu kenar: beyaz catlak ve acik zemin ustunde de okunsun
        t.outlineColor = new Color32(0x0A, 0x0A, 0x0A, 0xFF);
        t.raycastTarget = false;
        go.SetActive(false);
        engraved[i] = t;
        return t;
    }

    private void HideEngraving()
    {
        engraveAge = -1f;
        foreach (TextMeshPro t in engraved)
            if (t != null) t.gameObject.SetActive(false);
    }

    private void TickEngraving(float dt)
    {
        if (engraveAge < 0f) return;
        engraveAge += dt;
        float total = EngraveHold + EngraveBreak;
        if (engraveAge >= total)
        {
            HideEngraving();
            return;
        }
        // Tutma: ilk 40 ms biraz buyuk (vurus ani). Kirilma: parcalar catlaktan iki yana kayar, hafif doner ve soner.
        float k = engraveAge <= EngraveHold ? 0f : (engraveAge - EngraveHold) / EngraveBreak;
        float ease = k * k * (3f - 2f * k);
        float pop = engraveAge < 0.04f ? 1.12f : 1f;
        for (int i = 0; i < 2; i++)
        {
            TextMeshPro t = engraved[i];
            if (t == null) continue;
            float side = i == 0 ? -1f : 1f;
            Vector3 drift = engraveAlong * side * 0.16f * ease + engraveUp * -side * 0.06f * ease;
            Quaternion tilt = Quaternion.AngleAxis(side * -7f * ease, engraveRotation * Vector3.forward);
            t.transform.SetPositionAndRotation(engraveStart[i] + drift, tilt * engraveRotation);
            t.transform.localScale = Vector3.one * pop;
            t.color = new Color(1f, 1f, 1f, 1f - ease);
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        TickEngraving(dt);
        foreach (Line l in pool)
        {
            if (!l.busy || l.renderer == null) continue;
            l.age += dt;
            float t = l.age / l.life;
            if (t >= 1f)
            {
                l.busy = false;
                l.renderer.enabled = false;
                continue;
            }
            // Ilk 30 ms parlak ve kalin (vurusun ani), sonra incelip soner.
            float flash = l.age < 0.04f ? 1.8f : 1f;
            Color c = l.color;
            c.a *= 1f - t * t;
            l.renderer.startColor = c;
            l.renderer.endColor = c;
            l.renderer.startWidth = l.width * flash;
            l.renderer.endWidth = l.width * 0.35f * flash;
        }
    }

    // ---------------------------------------------------------------- ic

    private bool TryBlade(out Vector3 basePos, out Vector3 tipPos)
    {
        basePos = tipPos = Vector3.zero;
        if (socket == null && combat != null)
            socket = combat.transform.root.GetComponentInChildren<HeroWeaponSocket>(true);
        if (socket != null && socket.ActiveVisuals != null)
        {
            foreach (WeaponVisual v in socket.ActiveVisuals)
            {
                if (v == null || v.bladeBase == null || v.bladeTip == null || !v.gameObject.activeInHierarchy) continue;
                basePos = v.bladeBase.position;
                tipPos = v.bladeTip.position;
                return true;
            }
        }
        if (combat != null && combat.bladeSweep != null && combat.bladeSweep.bladeBase != null && combat.bladeSweep.bladeTip != null
            && combat.bladeSweep.bladeTip.gameObject.activeInHierarchy)
        {
            basePos = combat.bladeSweep.bladeBase.position;
            tipPos = combat.bladeSweep.bladeTip.position;
            return true;
        }
        return false;
    }

    private Vector3 SideOf(Vector3 along, bool blade3D)
    {
        Vector3 view = blade3D ? ViewForward() : Vector3.forward;
        Vector3 side = Vector3.Cross(along, view);
        if (side.sqrMagnitude < 1e-4f) side = Vector3.Cross(along, Vector3.up);
        return side.sqrMagnitude < 1e-6f ? Vector3.right : side.normalized;
    }

    /// <summary>3D katmanini ceken kameranin bakis yonu (derinlik kamerasi ya da Iso3DCamera).</summary>
    private Vector3 ViewForward()
    {
        if (viewCamera == null || !viewCamera.isActiveAndEnabled)
        {
            viewCamera = null;
            int layer = Iso3DLayer.Index;
            if (layer >= 0)
            {
                foreach (Camera c in Camera.allCameras)
                {
                    if ((c.cullingMask & (1 << layer)) == 0) continue;
                    viewCamera = c;
                    break;
                }
            }
        }
        return viewCamera != null ? viewCamera.transform.forward : Vector3.forward;
    }

    private void Emit(Vector3[] pts, Color color, float width, float life, int layer)
    {
        Line line = Take();
        LineRenderer r = line.renderer;
        r.gameObject.layer = layer;
        r.positionCount = pts.Length;
        r.SetPositions(pts);
        r.startColor = r.endColor = color;
        r.startWidth = width * 1.5f;
        r.endWidth = width * 0.5f;
        r.enabled = true;
        line.color = color;
        line.width = width;
        line.life = life;
        line.age = 0f;
        line.busy = true;
    }

    private Line Take()
    {
        Line oldest = null;
        foreach (Line l in pool)
        {
            if (l.renderer == null) continue;
            if (!l.busy) return l;
            if (oldest == null || l.age > oldest.age) oldest = l;
        }
        if (pool.Count < PoolSize || oldest == null)
        {
            if (material == null) material = new Material(Shader.Find("Sprites/Default"));
            var go = new GameObject("ParrySignatureLine");
            // Sahne kokunde (bicak dunyasinda cizilir); oyuncu yok olunca OnDestroy, sahne inince Unity temizler.
            LineRenderer r = go.AddComponent<LineRenderer>();
            r.useWorldSpace = true;
            r.material = material;
            r.numCapVertices = 0;
            r.numCornerVertices = 0;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingLayerName = WorldSortingUtility.ResolveLayerName(WorldSortingLayers.CharacterVFX);
            r.sortingOrder = 60;
            r.enabled = false;
            var line = new Line { renderer = r };
            pool.Add(line);
            return line;
        }
        return oldest;
    }

    private static float Hash01(int n)
    {
        unchecked
        {
            uint x = (uint)n;
            x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16;
            return (x & 0xFFFFFF) / 16777216f;
        }
    }
}
