using UnityEngine;

/// <summary>
/// Vurus kivilcimi: darbenin geldigi yonde, savurusun tegetine dogru sacilan kisa cizgiler.
/// Tek bir paylasilan parcacik sistemi (3D gorunum katmaninda, modelin onunde) Emit ile calisir; nesne uretmez.
/// Renk dusmanin tarafina gore: insan = celik/sicak kivilcim, seytan = mor-kizil oz. Oyuncu vurulunca kizil.
/// Dokusuz calisir (hiza gore uzayan dortgenler); build'de ek varlik gerektirmez.
/// </summary>
public class HitSpray : MonoBehaviour
{
    public static bool Enabled = true;

    private static HitSpray instance;
    private ParticleSystem system;
    private static Material sharedMaterial;

    private static readonly Color HumanA = new Color(1f, 0.86f, 0.62f, 1f);
    private static readonly Color HumanB = new Color(1f, 1f, 1f, 1f);
    private static readonly Color DemonA = new Color(0.75f, 0.45f, 1f, 1f);
    private static readonly Color DemonB = new Color(0.94f, 0.27f, 0.27f, 1f);
    private static readonly Color NeutralA = new Color(0.55f, 0.36f, 0.96f, 1f);
    private static readonly Color NeutralB = new Color(0.13f, 0.83f, 0.93f, 1f);
    private static readonly Color PlayerA = new Color(0.94f, 0.27f, 0.27f, 1f);
    private static readonly Color PlayerB = new Color(1f, 0.55f, 0.45f, 1f);
    // Dilim (Art Bible 2.1: kizil yalniz kritik tehdittir).
    private static readonly Color SlicePlayerA = new Color32(0xDC, 0xD6, 0xCC, 0xFF);
    private static readonly Color SlicePlayerB = new Color32(0x8B, 0x5C, 0xF6, 0xFF);
    private static readonly Color SliceDemonB = new Color32(0x5C, 0x0D, 0x21, 0xFF);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        sharedMaterial = null;
    }

    /// <summary>Dusmana inen vurus. direction: vurandan dusmana (oyun duzlemi). clockwise: savurusun donus yonu.</summary>
    public static void EmitOnEnemy(EnemyBase enemy, Vector2 direction, bool heavy, bool killed)
    {
        if (!Enabled || enemy == null) return;
        Color a = NeutralA, b = NeutralB;
        if (enemy.enemyData != null)
        {
            if (enemy.enemyData.faction == EnemyFaction.Human) { a = HumanA; b = HumanB; }
            else if (enemy.enemyData.faction == EnemyFaction.Demon) { a = DemonA; b = AstralSlice.Active ? SliceDemonB : DemonB; }
        }

        int count = killed ? 26 : heavy ? 16 : 9;
        float speed = killed ? 9.5f : heavy ? 8f : 6f;
        Emit(enemy.transform.position, direction, count, speed, a, b, 0.95f);
    }

    /// <summary>Oyuncu hasar aldi. direction: saldirgandan oyuncuya.</summary>
    public static void EmitOnPlayer(Vector3 playerPosition, Vector2 direction, float severity01)
    {
        if (!Enabled) return;
        int count = Mathf.RoundToInt(Mathf.Lerp(8f, 22f, Mathf.Clamp01(severity01)));
        Emit(playerPosition, direction, count, Mathf.Lerp(5.5f, 8.5f, Mathf.Clamp01(severity01)),
            AstralSlice.Active ? SlicePlayerA : PlayerA, AstralSlice.Active ? SlicePlayerB : PlayerB, 1.0f);
    }

    private static void Emit(Vector3 gameplayPosition, Vector2 direction, int count, float speed, Color a, Color b, float height)
    {
        HitSpray spray = Ensure();
        if (spray == null || spray.system == null) return;

        Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
        // Govde hizasi: modelin "yukari" ekseni boyunca (egik dunyada) ve kameraya dogru biraz one.
        Vector3 origin = new Vector3(gameplayPosition.x, gameplayPosition.y, Iso3DSettings.DepthForY(gameplayPosition.y))
                         + Iso3DSettings.Tilt * Vector3.up * height
                         + Vector3.back * 0.6f;

        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            // Darbe yonunde 110 derecelik yelpaze; cogu ileri, bir kismi yana.
            float spread = Random.Range(-55f, 55f) * Mathf.Deg2Rad;
            float cos = Mathf.Cos(spread), sin = Mathf.Sin(spread);
            Vector2 v = new Vector2(dir.x * cos - dir.y * sin, dir.x * sin + dir.y * cos);
            float s = speed * Random.Range(0.45f, 1.15f);

            emit.position = origin + (Vector3)(v * Random.Range(0f, 0.12f));
            emit.velocity = new Vector3(v.x * s, v.y * s + Random.Range(0f, 1.6f), 0f);
            emit.startLifetime = Random.Range(0.14f, 0.32f);
            emit.startSize = Random.Range(0.035f, 0.075f);
            emit.startColor = Color.Lerp(a, b, Random.value);
            spray.system.Emit(emit, 1);
        }
    }

    private static HitSpray Ensure()
    {
        if (instance != null) return instance;
        var go = new GameObject("HitSpray (runtime)");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HitSpray>();
        instance.Build();
        return instance;
    }

    private void Build()
    {
        int layer = Iso3DLayer.Index;
        if (layer >= 0) gameObject.layer = layer;

        system = gameObject.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = system.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        main.gravityModifier = 0f;
        main.startSpeed = 0f;
        main.useUnscaledTime = false; // vurus duraklamasinda kivilcim da donar, sonra firlar

        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;

        // Yavaslayip sonen cizgiler.
        var limit = system.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.16f;
        limit.limit = 1.2f;

        var force = system.forceOverLifetime;
        force.enabled = true;
        force.y = new ParticleSystem.MinMaxCurve(-9f); // ekranda asagi dogru hafif dusus

        var color = system.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;

        var renderer = GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.045f;
        renderer.lengthScale = 1.4f;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sharedMaterial = GetMaterial();
        system.Play();
    }

    private static Material GetMaterial()
    {
        if (sharedMaterial != null) return sharedMaterial;
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return null;
        sharedMaterial = new Material(shader) { name = "HitSpray (runtime)", hideFlags = HideFlags.DontSave };
        sharedMaterial.SetFloat("_Surface", 1f);
        sharedMaterial.SetFloat("_Blend", 2f); // additive
        sharedMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        sharedMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        sharedMaterial.SetFloat("_ZWrite", 0f);
        sharedMaterial.SetOverrideTag("RenderType", "Transparent");
        sharedMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        sharedMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 20;
        return sharedMaterial;
    }
}
