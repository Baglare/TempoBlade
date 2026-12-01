using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Dash'in donmus kopyalari (Art Bible 10: "iz geometri degil, kopya"). Kahramanin o anki pozu BakeMesh ile havuzdaki
/// aglara yazilir; en cok uc kopya vardir. Aglar ve nesneler yeniden kullanilir. T4'te hic uretilmez (izsiz hareket).
/// </summary>
public sealed class AstralDashGhosts
{
    private const int Slots = 3;

    private class Part
    {
        public GameObject go;
        public Mesh mesh;
        public MeshFilter filter;
        public MeshRenderer renderer;
        public bool owned; // mesh bizim (pisirilen) mi
        public int slots;  // sharedMaterials okumak dizi ayirir, sayi burada tutulur
    }

    private class Ghost
    {
        public readonly List<Part> parts = new List<Part>(32);
        public int used;
        public float age;
        public float life;
        public bool alive;
        public Color color;
    }

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    private readonly Ghost[] ghosts = { new Ghost(), new Ghost(), new Ghost() };
    private readonly Transform root;
    private readonly Material material;
    private readonly int layer;
    private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
    private readonly List<Renderer> sources = new List<Renderer>(32);
    private readonly Material[] single = new Material[1];
    private int next;

    public AstralDashGhosts(Transform parent, Material ghostMaterial, int ghostLayer)
    {
        var go = new GameObject("AstralDashGhosts") { hideFlags = HideFlags.DontSave };
        go.transform.SetParent(parent, false);
        root = go.transform;
        material = ghostMaterial;
        single[0] = ghostMaterial;
        layer = Mathf.Max(0, ghostLayer);
    }

    /// <summary>Kahramanin gorunen aglarinin su anki pozunu dondurur.</summary>
    public void Capture(Transform hero, Color color, float life)
    {
        if (hero == null || material == null) return;
        Ghost g = ghosts[next];
        next = (next + 1) % Slots;
        Hide(g);
        g.used = 0;
        g.age = 0f;
        g.life = Mathf.Max(0.05f, life);
        g.color = color;
        g.alive = true;

        sources.Clear();
        hero.GetComponentsInChildren(false, sources);
        for (int i = 0; i < sources.Count; i++)
        {
            Renderer r = sources[i];
            if (!r.enabled) continue;
            if (r is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
            {
                Part part = Take(g, true);
                skinned.BakeMesh(part.mesh, true);
                part.filter.sharedMesh = part.mesh;
                Place(part, skinned.transform, skinned.sharedMesh.subMeshCount);
            }
            else if (r is MeshRenderer && r.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null
                     && r.GetComponentInParent<WeaponVisual>() != null)
            {
                Part part = Take(g, false);
                part.filter.sharedMesh = filter.sharedMesh;
                Place(part, r.transform, filter.sharedMesh.subMeshCount);
            }
        }
        sources.Clear();
    }

    private Part Take(Ghost g, bool owned)
    {
        for (int i = g.used; i < g.parts.Count; i++)
        {
            if (g.parts[i].owned != owned) continue;
            Part found = g.parts[i];
            g.parts[i] = g.parts[g.used];
            g.parts[g.used] = found;
            g.used++;
            return found;
        }
        var go = new GameObject("Kopya") { hideFlags = HideFlags.DontSave, layer = layer };
        go.transform.SetParent(root, false);
        var part = new Part
        {
            go = go, owned = owned,
            mesh = owned ? new Mesh { name = "AstralGhost", hideFlags = HideFlags.DontSave } : null,
            filter = go.AddComponent<MeshFilter>(),
            renderer = go.AddComponent<MeshRenderer>()
        };
        part.renderer.shadowCastingMode = ShadowCastingMode.Off;
        part.renderer.receiveShadows = false;
        g.parts.Add(part);
        int last = g.parts.Count - 1;
        g.parts[last] = g.parts[g.used];
        g.parts[g.used] = part;
        g.used++;
        return part;
    }

    private void Place(Part part, Transform source, int subMeshes)
    {
        part.go.transform.SetPositionAndRotation(source.position, source.rotation);
        part.go.transform.localScale = source.lossyScale;
        if (part.slots != subMeshes)
        {
            part.slots = subMeshes;
            if (subMeshes == 1)
            {
                part.renderer.sharedMaterials = single;
            }
            else
            {
                var mats = new Material[subMeshes]; // yalniz yuva sayisi degisince
                for (int i = 0; i < subMeshes; i++) mats[i] = material;
                part.renderer.sharedMaterials = mats;
            }
        }
        part.renderer.enabled = true;
    }

    public void Step(float dt)
    {
        for (int i = 0; i < Slots; i++)
        {
            Ghost g = ghosts[i];
            if (!g.alive) continue;
            g.age += dt;
            float k = g.age / g.life;
            if (k >= 1f)
            {
                g.alive = false;
                Hide(g);
                continue;
            }
            block.SetVector(ColorId, g.color); // dogrusal HDR (SetColor bir kez daha cevirirdi)
            block.SetFloat(FadeId, 1f - k * k);
            for (int p = 0; p < g.used; p++) g.parts[p].renderer.SetPropertyBlock(block);
        }
    }

    public void Clear()
    {
        for (int i = 0; i < Slots; i++)
        {
            ghosts[i].alive = false;
            Hide(ghosts[i]);
        }
    }

    private static void Hide(Ghost g)
    {
        for (int p = 0; p < g.parts.Count; p++)
            if (g.parts[p].renderer != null) g.parts[p].renderer.enabled = false;
    }

    public void Dispose()
    {
        for (int i = 0; i < Slots; i++)
            for (int p = 0; p < ghosts[i].parts.Count; p++)
                if (ghosts[i].parts[p].owned) Kill(ghosts[i].parts[p].mesh);
        if (root != null) Kill(root.gameObject);
    }

    private static void Kill(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o);
        else Object.DestroyImmediate(o);
    }
}
