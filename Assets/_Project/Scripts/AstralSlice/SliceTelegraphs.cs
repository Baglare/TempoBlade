using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dilimde dusman saldiri konilerini zemin duzleminde, analitik shader'la cizer (eski 2D ag dusuk cozunurluklu dokuya
/// aliniyordu). Yalniz gorunum: yon, aci, ic yaricap, erisim, dolum ve renk EnemyAttackTelegraph'in kendi durumundan her
/// kare OKUNUR, boylece koni mekanikle birebir aynidir. Kapi kapaninca eski 2D koni geri gelir.
/// </summary>
[DefaultExecutionOrder(600)] // EnemyAttackTelegraph.LateUpdate'ten sonra
[DisallowMultipleComponent]
public class SliceTelegraphs : MonoBehaviour
{
    public Shader shader;

    /// <summary>Zemin kakmasi en cok y = -3 mm'dedir (kok 2,5 cm indirildi); koni bunun biraz ustunde durur.</summary>
    private const float Height = 0.012f;
    /// <summary>Yumusak dis kenar kirpilmasin.</summary>
    private const float Padding = 0.15f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int ShapeId = Shader.PropertyToID("_Shape");
    private static readonly int StateId = Shader.PropertyToID("_State");
    private static readonly int SizeId = Shader.PropertyToID("_Size");

    private readonly List<MeshRenderer> pool = new List<MeshRenderer>();
    private readonly Dictionary<EnemyBase, EnemyAttackTelegraph> telegraphs = new Dictionary<EnemyBase, EnemyAttackTelegraph>();
    private readonly List<EnemyBase> gone = new List<EnemyBase>();
    private Mesh quad;
    private Material material;
    private MaterialPropertyBlock block;

    /// <summary>pool[i]'nin bu karede cizdigi yay (denetim).</summary>
    private readonly List<EnemyAttackTelegraph> drawnFor = new List<EnemyAttackTelegraph>();

    /// <summary>Shader destekleniyor ve malzeme kurulu. Degilse hicbir yay onaylanmaz, eski aglar gorunur.</summary>
    public bool Ready => material != null && shader != null && shader.isSupported;

    private void OnEnable()
    {
        if (shader == null || !shader.isSupported) return; // onay verilmez: eski koniler gorunur kalir
        block = new MaterialPropertyBlock();
        material = new Material(shader) { name = "SliceTelegraph (runtime)", hideFlags = HideFlags.DontSave };
        // Oyun duzleminin (x, y) birim karesi, egik zemine serilmis: z = y * cot(35).
        float depth = Iso3DSettings.DepthForY(1f);
        quad = new Mesh { name = "SliceTelegraph", hideFlags = HideFlags.DontSave };
        quad.vertices = new[]
        {
            new Vector3(-1f, -1f, -depth), new Vector3(1f, -1f, -depth), new Vector3(1f, 1f, depth), new Vector3(-1f, 1f, depth)
        };
        quad.uv = new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };
        quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        quad.RecalculateBounds();
    }

    private void OnDisable()
    {
        foreach (MeshRenderer r in pool)
            if (r != null) Destroy(r.gameObject);
        pool.Clear();
        drawnFor.Clear();
        telegraphs.Clear();
        if (quad != null) Destroy(quad);
        if (material != null) Destroy(material);
        quad = null;
        material = null;
    }

    private void LateUpdate()
    {
        drawnFor.Clear();
        int used = 0;
        try
        {
            used = Draw();
        }
        catch (System.Exception e)
        {
            // Onaylanmamis yaylarin eski agi zaten gorunur; sonraki karelerde de hepsi eski yola doner.
            Debug.LogException(e, this);
            enabled = false;
            return;
        }
        // Butun cizim hatasiz bittikten sonra: yari yolda hata olursa hicbir eski ag gizlenmemis olur (o karede bosluk yok).
        for (int i = 0; i < drawnFor.Count; i++) drawnFor[i].ConfirmWedgeDrawn();
        for (int i = used; i < pool.Count; i++)
            if (pool[i] != null && pool[i].enabled) pool[i].enabled = false;
        if (Time.frameCount % 300 == 0) Prune();
    }

    // Dortgen Visual3D katmanindadir: ancak derinlik kamerasi acikken ve bu katmani ciziyorsa cizilmis sayilir.
    private bool Visible()
    {
        Camera cam = IsoStage.ActiveCamera;
        return Ready && AstralSlice.Active && cam != null && cam.enabled && Iso3DLayer.Index >= 0
               && (cam.cullingMask & (1 << Iso3DLayer.Index)) != 0;
    }

    private int Draw()
    {
        int used = 0;
        if (Visible())
        {
            Vector3 up = Iso3DSettings.Tilt * Vector3.up * Height;
            IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase enemy = enemies[i];
                if (enemy == null) continue;
                if (!telegraphs.TryGetValue(enemy, out EnemyAttackTelegraph telegraph) || telegraph == null)
                {
                    telegraph = enemy.GetComponent<EnemyAttackTelegraph>();
                    if (telegraph == null) continue; // ilk uyarida eklenir; sonraki kare yeniden aranir
                    telegraphs[enemy] = telegraph;
                }
                if (!AttackRangeDisplay.VisibleFor(telegraph) || !telegraph.TryGetWedge(out EnemyAttackTelegraph.WedgeState w)) continue;

                MeshRenderer r = Renderer(used++);
                Vector3 p = enemy.transform.position;
                float size = w.reach + Padding;
                r.transform.position = new Vector3(p.x, p.y, Iso3DSettings.DepthForY(p.y)) + up;
                r.transform.localScale = new Vector3(size, size, size);
                block.SetColor(ColorId, w.color);
                block.SetVector(ShapeId, new Vector4(Mathf.Atan2(w.direction.y, w.direction.x), w.arcDegrees * 0.5f * Mathf.Deg2Rad, w.inner, w.reach));
                block.SetVector(StateId, new Vector4(w.fill, w.alpha, w.striking ? 1f : 0f, w.heavy ? 1f : 0f));
                block.SetFloat(SizeId, size);
                r.SetPropertyBlock(block);
                if (!r.enabled) r.enabled = true;
                drawnFor.Add(telegraph);
            }
        }
        return used;
    }

    /// <summary>Denetim: bu yay icin shader'a giden degerler (renderer'in blogundan okunur).</summary>
    public bool TryGetDrawn(EnemyAttackTelegraph telegraph, out Vector4 shape, out Vector4 state, out float size)
    {
        shape = state = Vector4.zero;
        size = 0f;
        int index = drawnFor.IndexOf(telegraph);
        if (index < 0 || !isActiveAndEnabled || index >= pool.Count || pool[index] == null || !pool[index].enabled) return false;
        var read = new MaterialPropertyBlock();
        pool[index].GetPropertyBlock(read);
        shape = read.GetVector(ShapeId);
        state = read.GetVector(StateId);
        size = read.GetFloat(SizeId);
        return true;
    }

    private MeshRenderer Renderer(int index)
    {
        if (index < pool.Count) return pool[index];
        var go = new GameObject("SliceTelegraph") { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(transform, false);
        go.layer = Mathf.Max(0, Iso3DLayer.Index);
        go.AddComponent<MeshFilter>().sharedMesh = quad;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        pool.Add(r);
        return r;
    }

    private void Prune()
    {
        gone.Clear();
        foreach (KeyValuePair<EnemyBase, EnemyAttackTelegraph> pair in telegraphs)
            if (pair.Key == null || pair.Value == null) gone.Add(pair.Key);
        for (int i = 0; i < gone.Count; i++) telegraphs.Remove(gone[i]);
    }
}
