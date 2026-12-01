#if (DEVELOPMENT_BUILD || TB_SLICE_BENCH) && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Users;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// "-tbFixed": SABIT SAHNE olcumu. Kahraman ve kalabalik dalganin 14 dusmani kadrajin icinde sabit noktalarda durur; beyin
/// fin4'te dogrulanan yontemle (brainReady=false, EnemyBase acik) durur, fizik govdeleri dondurulur. Animasyon, kumas, golge,
/// yansima ve efektler calisir. Goruntu kaniti SlicePerfProbe.Case/Validate'in AYNISIDIR (sinirlar degismez).
/// A-B-A satirlari: her satirin iki yaninda ayni A kosulu; sinirlar okuma betiginde ve veriden once yazilidir.
/// "-tbFixedCore": yalniz iki ana kosul (release build icin).
/// </summary>
public partial class SlicePerfProbe
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const int RowWarmup = 150, RowSamples = 300;
    private static readonly FieldInfo BrainReady = typeof(EnemyBrain).GetField("brainReady", Hidden);

    private static readonly FieldInfo EnemyHealth = typeof(EnemyBase).GetField("currentHealth", Hidden);

    private struct Pin
    {
        public EnemyBase enemy;
        public Transform target;
        public Rigidbody2D body;
        public RigidbodyConstraints2D was;
        public Vector3 at;
    }

    private readonly List<Pin> pins = new List<Pin>();
    private readonly StringBuilder rows = new StringBuilder();
    private Vector3 cameraAt;
    private Quaternion cameraTurn;
    private bool botActive;

    // Kalabaligin yerleri (kahramana gore, oyun duzlemi): ic halka 5, dis halka 9. Hepsi kadrajin icinde ve ust uste degil.
    private static Vector2 Slot(int i)
    {
        bool inner = i < 5;
        float angle = (inner ? 90f + 72f * i : 70f + 40f * (i - 5)) * Mathf.Deg2Rad;
        return inner ? new Vector2(Mathf.Cos(angle) * 2.4f, Mathf.Sin(angle) * 1.7f) : new Vector2(Mathf.Cos(angle) * 5f, Mathf.Sin(angle) * 3.2f);
    }

    /// <summary>Protect her karede cagirir: sabit sahnede konumlar kaymasin, dovuste bot surulsun.</summary>
    private void FixedTick()
    {
        // Dususle kademe bir an degisip geri donerse gecis sarsintisi kamerayi oynatir: deger kademenin ortasinda tutulur.
        TempoManager tempo = TempoManager.Instance;
        if ((pins.Count > 0 || botActive) && tempo != null && SliceState.lockedTier >= 0)
            tempo.SetTempoImmediate(SliceRoot.TierValue(tempo, SliceState.lockedTier), true);
        for (int i = 0; i < pins.Count; i++)
        {
            Pin p = pins[i];
            if (p.target == null) continue;
            if (p.body != null) p.body.linearVelocity = Vector2.zero;
            if ((p.target.position - p.at).sqrMagnitude > 1e-8f) p.target.position = p.at;
        }
        if (!botActive) return;
        if (EnemyHealth != null)
            foreach (EnemyBase e in EnemyBase.ActiveEnemies)
                if (e != null && !e.IsDying) EnemyHealth.SetValue(e, 1000000f); // karisik dovus 14 dusmani temsil etsin
        BotTick();
    }

    private IEnumerator Freeze(SliceRoot root, List<string> problems)
    {
        Vector3 home = new Vector3(0f, -1f, root.Player.transform.position.z);
        var enemies = new List<EnemyBase>();
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e != null && !e.IsDying) enemies.Add(e);
        enemies = enemies.OrderBy(e => e.GetType().Name, StringComparer.Ordinal).ToList(); // kararli: ayni turde dogus sirasi
        // Turler halkalara dagilsin (hepsi yan yana durmasin): 5 ile aralarinda asal adim.
        AddPin(null, root.Player.transform, home);
        int stopped = 0;
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyBase e = enemies[i];
            if (e is EnemyBrain && BrainReady != null)
            {
                BrainReady.SetValue(e, false);
                if (!(bool)BrainReady.GetValue(e)) stopped++;
            }
            EnemyAttackTelegraph t = e.GetComponent<EnemyAttackTelegraph>();
            if (t != null) t.Cancel();
            EnemyBladeSwing swing = e.GetComponent<EnemyBladeSwing>();
            if (swing != null) swing.Cancel();
            // Oyunun kendi ifsa kurali: Assassin gorunur kalir (malzeme ve golge maliyeti olculur).
            FieldInfo exposed = e.GetType().GetField("exposedUntil", Hidden);
            if (exposed != null) exposed.SetValue(e, float.MaxValue);
            Vector2 slot = Slot(i * 5 % 14);
            AddPin(e, e.transform, home + (Vector3)slot);
            IsoFacingController facing = e.GetComponentInChildren<IsoFacingController>(true);
            if (facing != null) facing.SetActionFacingOverride(-slot, 1e6f);
        }
        if (enemies.Count != 14 || stopped != 14) problems.Add("sabit sahne: dusman " + enemies.Count + ", beyni duran " + stopped + " (14 gerekli)");
        PolygonCollider2D[] blockers = FindObjectsByType<PolygonCollider2D>(FindObjectsInactive.Exclude);
        foreach (Pin p in pins)
            foreach (PolygonCollider2D b in blockers)
                if (!b.isTrigger && b.OverlapPoint(p.at)) problems.Add("sabit nokta engelin icinde: " + p.at.ToString("F2"));
        float until = Time.realtimeSinceStartup + 8f; // kamera, kademe ve kumas otursun
        while (Time.realtimeSinceStartup < until)
        {
            Protect();
            yield return null;
        }
    }

    private void AddPin(EnemyBase enemy, Transform target, Vector3 at)
    {
        at.z = target.position.z;
        Rigidbody2D body = target.GetComponent<Rigidbody2D>();
        var pin = new Pin { enemy = enemy, target = target, body = body, at = at, was = body != null ? body.constraints : RigidbodyConstraints2D.None };
        target.position = at;
        if (body != null)
        {
            body.position = at;
            body.linearVelocity = Vector2.zero;
            body.constraints = RigidbodyConstraints2D.FreezeAll;
        }
        pins.Add(pin);
    }

    private void Unfreeze()
    {
        foreach (Pin p in pins)
        {
            if (p.target == null) continue;
            if (p.body != null) p.body.constraints = p.was;
            if (p.enemy == null) continue;
            if (p.enemy is EnemyBrain && BrainReady != null && !p.enemy.IsDying) BrainReady.SetValue(p.enemy, true);
            FieldInfo exposed = p.enemy.GetType().GetField("exposedUntil", Hidden);
            if (exposed != null) exposed.SetValue(p.enemy, -1f);
            IsoFacingController facing = p.enemy.GetComponentInChildren<IsoFacingController>(true);
            if (facing != null) facing.ClearActionFacingOverride();
        }
        pins.Clear();
    }

    /// <summary>Konum sapmasi, kadrajda yeni govdesiyle gorunen dusman, kahraman, duran beyin, turler ve kamera kaymasi.</summary>
    private string SceneState(out bool ok)
    {
        Camera cam = IsoStage.ActiveCamera;
        Plane[] planes = cam != null ? GeometryUtility.CalculateFrustumPlanes(cam) : null;
        float worst = 0f;
        int visible = 0, frozen = 0, shaded = 0;
        bool hero = false;
        var types = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (Pin p in pins)
        {
            if (p.target == null) continue;
            worst = Mathf.Max(worst, Vector2.Distance(p.target.position, p.at));
            AstralCharacterVisual v = p.target.GetComponentInChildren<AstralCharacterVisual>(true);
            bool seen = false, shade = false;
            if (v != null && v.Shown && cam != null)
            {
                foreach (SkinnedMeshRenderer r in v.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    if (!r.enabled || r.sharedMaterial == null || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                    Vector3 view = cam.WorldToViewportPoint(r.bounds.center);
                    if (view.z <= 0f || view.x < 0.02f || view.x > 0.98f || view.y < 0.02f || view.y > 0.98f) continue;
                    seen = true;
                    shade |= r.sharedMaterial.name.StartsWith("EnemyShade", StringComparison.Ordinal);
                }
            }
            if (p.enemy == null)
            {
                hero = seen;
                continue;
            }
            string type = p.enemy.GetType().Name;
            types[type] = types.TryGetValue(type, out int n) ? n + 1 : 1;
            if (seen && !shade) visible++;
            if (shade) shaded++;
            if (p.enemy is EnemyBrain && BrainReady != null && !(bool)BrainReady.GetValue(p.enemy) && p.enemy.isActiveAndEnabled) frozen++;
        }
        float moved = cam != null ? Vector3.Distance(cam.transform.position, cameraAt) : 999f;
        float turned = cam != null ? Quaternion.Angle(cam.transform.rotation, cameraTurn) : 999f;
        int living = Living();
        ok = worst < 0.01f && visible == 14 && shaded == 0 && hero && frozen == 14 && living == 14 && moved < 0.01f && turned < 0.01f;
        var text = new StringBuilder();
        text.Append("konumSapmasi=").Append(Num(worst)).Append(" gorunenDusman=").Append(visible).Append(" golgede=").Append(shaded)
            .Append(" kahraman=").Append(hero).Append(" duranBeyin=").Append(frozen).Append(" canli=").Append(living)
            .Append(" kameraKayma=").Append(Num(moved)).Append(" kameraDonus=").Append(Num(turned)).Append(" turler=");
        foreach (KeyValuePair<string, int> t in types) text.Append(t.Key).Append(':').Append(t.Value).Append(' ');
        return text.ToString().TrimEnd();
    }

    private static string Clock() => DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);

    private void RememberCamera()
    {
        Camera cam = IsoStage.ActiveCamera;
        if (cam == null) return;
        cameraAt = cam.transform.position;
        cameraTurn = cam.transform.rotation;
    }

    /// <summary>Kisa olcum: kare suresi, CPU/GPU (FrameTiming varsa), cizim sayaclari ve kare basina GC. Goruntu denetimi YOK.</summary>
    private IEnumerator Row(string label, bool fixedScene, int samples = RowSamples)
    {
        string startedAt = Clock();
        for (int i = 0; i < RowWarmup; i++)
        {
            Protect();
            yield return null;
        }
        string before = "";
        bool okBefore = true;
        if (fixedScene) before = SceneState(out okBefore);
        string[] names = { "Draw Calls Count", "SetPass Calls Count", "Triangles Count", "Shadow Casters Count" };
        var lists = new SortedDictionary<string, List<double>>(StringComparer.Ordinal);
        var recorders = new List<(string name, ProfilerRecorder recorder)>();
        foreach (string n in names) recorders.Add((n, ProfilerRecorder.StartNew(ProfilerCategory.Render, n)));
        recorders.Add(("gcBytes", ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame")));
        recorders.Add(("gcCount", ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocation In Frame Count")));

        void Add(string key, double value)
        {
            if (!lists.TryGetValue(key, out List<double> list)) lists[key] = list = new List<double>(samples);
            list.Add(value);
        }

        int livingMin = int.MaxValue, livingMax = 0;
        for (int i = 0; i < samples; i++)
        {
            Protect();
            FrameTimingManager.CaptureFrameTimings();
            yield return null;
            Add("frameMs", Time.unscaledDeltaTime * 1000.0);
            if (FrameTimingManager.GetLatestTimings(1, timing) == 1)
            {
                if (timing[0].cpuMainThreadFrameTime > 0) Add("cpuMainMs", timing[0].cpuMainThreadFrameTime);
                if (timing[0].cpuRenderThreadFrameTime > 0) Add("cpuRenderMs", timing[0].cpuRenderThreadFrameTime);
                if (timing[0].gpuFrameTime > 0) Add("gpuMs", timing[0].gpuFrameTime);
            }
            foreach ((string name, ProfilerRecorder recorder) in recorders)
                if (recorder.Valid) Add(name, recorder.LastValue);
            int living = Living();
            livingMin = Mathf.Min(livingMin, living);
            livingMax = Mathf.Max(livingMax, living);
        }
        foreach ((string _, ProfilerRecorder recorder) in recorders) recorder.Dispose();
        string after = "";
        bool okAfter = true;
        if (fixedScene) after = SceneState(out okAfter);

        rows.Append(rows.Length > 0 ? ", " : "").Append("{\"row\": ").Append(Quote(label)).Append(", \"fixed\": ").Append(fixedScene ? "true" : "false")
            .Append(", \"sceneOk\": ").Append(fixedScene && okBefore && okAfter && before == after ? "true" : "false")
            .Append(", \"before\": ").Append(Quote(before)).Append(", \"after\": ").Append(Quote(after))
            .Append(", \"startedAt\": ").Append(Quote(startedAt)).Append(", \"endedAt\": ").Append(Quote(Clock()))
            .Append(", \"living\": [").Append(livingMin).Append(", ").Append(livingMax).Append(']');
        foreach (KeyValuePair<string, List<double>> pair in lists)
        {
            pair.Value.Sort();
            rows.Append(", ").Append(Quote(pair.Key)).Append(": {\"n\": ").Append(pair.Value.Count)
                .Append(", \"median\": ").Append(Num(pair.Value[pair.Value.Count / 2]))
                .Append(", \"p95\": ").Append(Num(pair.Value[(int)(pair.Value.Count * 0.95)])).Append('}');
        }
        rows.Append('}');
        yield return Shot("SABIT_" + label);
    }

    /// <summary>Surelerden SONRA: ayni kadrajda yeni (asset) ve eski (2 kademe) golge; iki "yeni" kare gurultuyu verir.</summary>
    private IEnumerator ShadowShots()
    {
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        json.Append(", \"shots\": [");
        int was = urp != null ? urp.shadowCascadeCount : 0;
        Vector3 home = pins.Count > 0 ? pins[0].at : Vector3.zero;
        bool any = false;
        foreach (int tier in new[] { 0, 3 })
            foreach (string place in new[] { "merkez", "kule" })
            {
                if (urp == null || pins.Count == 0) break;
                SliceState.lockedTier = tier;
                Pin hero = pins[0];
                hero.at = place == "kule" ? new Vector3(8.5f, 2f, home.z) : home;
                pins[0] = hero;
                for (float until = Time.realtimeSinceStartup + 5f; Time.realtimeSinceStartup < until;)
                {
                    Protect();
                    yield return null;
                }
                // Tam sifir degil: hiz 0 duraklatma demektir (kareler arasi kumas/efekt saati durur).
                Time.timeScale = 0.0001f;
                RememberCamera();
                string[] names = { "yeni1", "yeni2", "eski", "yeni3" };
                foreach (string n in names)
                {
                    urp.shadowCascadeCount = n == "eski" ? 2 : was;
                    for (int i = 0; i < 12; i++)
                    {
                        Protect();
                        yield return null;
                    }
                    float scale = Time.timeScale;
                    yield return Shot("KARSI_T" + tier + "_" + place + "_" + n);
                    Camera cam = IsoStage.ActiveCamera;
                    json.Append(any ? ", " : "").Append("{\"shot\": ").Append(Quote("T" + tier + "_" + place + "_" + n))
                        .Append(", \"cascades\": ").Append(urp.shadowCascadeCount).Append(", \"timeScale\": ").Append(Quote(scale.ToString("R")))
                        .Append(", \"tier\": ").Append(SliceState.lockedTier).Append(", \"cameraMoved\": ")
                        .Append(Num(cam != null ? Vector3.Distance(cam.transform.position, cameraAt) : 999f)).Append('}');
                    any = true;
                }
                urp.shadowCascadeCount = was;
                Time.timeScale = 1f;
            }
        if (pins.Count > 0)
        {
            Pin hero = pins[0];
            hero.at = home;
            pins[0] = hero;
        }
        json.Append(']');
    }

    private sealed class Toggle
    {
        public string name;
        public Func<string> off; // ne kapatildigini yazar; bos metin = uygulanamadi
        public Action on;
    }

    private static List<Renderer> EnemyRenderers()
    {
        var list = new List<Renderer>();
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e != null)
                foreach (Renderer r in e.GetComponentsInChildren<Renderer>(false))
                    if (r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer)) list.Add(r);
        return list;
    }

    private List<Toggle> Toggles(SliceRoot root)
    {
        var list = new List<Toggle>();
        AstralRenderScope scope = AstralRenderScope.Current;
        AstralPlanarReflection reflection = FindAnyObjectByType<AstralPlanarReflection>();
        AstralEnvironment env = FindAnyObjectByType<AstralEnvironment>();
        AstralCharacterVisual[] visuals = FindObjectsByType<AstralCharacterVisual>(FindObjectsInactive.Exclude);

        list.Add(new Toggle
        {
            name = "yansima",
            off = () => { if (reflection == null || scope == null) return ""; reflection.Release(); return "duzlemsel yansima"; },
            on = () => { if (reflection != null && scope != null) reflection.Configure(scope.settings); }
        });

        LightShadows moonWas = env != null && env.moon != null ? env.moon.shadows : LightShadows.None;
        list.Add(new Toggle
        {
            name = "ayGolgesi",
            off = () => { if (env == null || env.moon == null) return ""; env.moon.shadows = LightShadows.None; return "ay isigi golge haritasi"; },
            on = () => { if (env != null && env.moon != null) env.moon.shadows = moonWas; }
        });

        // Diger golgeler: pipeline'da ek isik golgesi kapaliysa isiklar uygulanamaz; 2D leke golgeleri (GroundShadow) ayridir.
        var lights = new List<(Light light, LightShadows was)>();
        foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
            if (l.shadows != LightShadows.None && (env == null || l != env.moon)) lights.Add((l, l.shadows));
        var blobs = new List<SpriteRenderer>();
        foreach (GroundShadow g in FindObjectsByType<GroundShadow>(FindObjectsInactive.Exclude))
            foreach (SpriteRenderer s in g.GetComponentsInChildren<SpriteRenderer>(false))
                if (s.enabled && !s.forceRenderingOff) blobs.Add(s);
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        list.Add(new Toggle
        {
            name = "digerGolgeler",
            off = () =>
            {
                foreach ((Light light, LightShadows _) in lights) light.shadows = LightShadows.None;
                foreach (SpriteRenderer s in blobs) s.forceRenderingOff = true;
                return lights.Count + blobs.Count == 0 ? "" : "golgeli ek isik " + lights.Count + " (pipeline destegi "
                    + (urp != null && urp.supportsAdditionalLightShadows) + "), 2D leke " + blobs.Count;
            },
            on = () =>
            {
                foreach ((Light light, LightShadows was) in lights) if (light != null) light.shadows = was;
                foreach (SpriteRenderer s in blobs) if (s != null) s.forceRenderingOff = false;
            }
        });

        // Kumas: cozucu nesnesi ayni kalir; Tick, kemik dizisi bosken hemen doner.
        FieldInfo clothBones = typeof(AstralClothChains).GetField("bones", Hidden);
        var cloths = new List<(AstralClothChains cloth, object bones)>();
        if (clothBones != null)
            foreach (AstralCharacterVisual v in visuals)
                if (v.Cloth != null) cloths.Add((v.Cloth, clothBones.GetValue(v.Cloth)));
        list.Add(new Toggle
        {
            name = "kumas",
            off = () =>
            {
                int n = 0;
                foreach ((AstralClothChains cloth, object bones) in cloths)
                {
                    n += cloth.BoneCount;
                    clothBones.SetValue(cloth, Array.CreateInstance(bones.GetType().GetElementType(), 0));
                    if (cloth.BoneCount != 0) return "";
                }
                return cloths.Count == 0 ? "" : cloths.Count + " govde, " + n + " kemik";
            },
            on = () => { foreach ((AstralClothChains cloth, object bones) in cloths) clothBones.SetValue(cloth, bones); }
        });

        list.Add(new Toggle
        {
            name = "karakterSurucusu",
            off = () => { foreach (AstralCharacterVisual v in visuals) v.enabled = false; return visuals.Length + " surucu (iskelet izleme + kumas)"; },
            on = () => { foreach (AstralCharacterVisual v in visuals) if (v != null) v.enabled = true; }
        });

        var animators = new List<Animator>();
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e != null)
                foreach (Animator a in e.GetComponentsInChildren<Animator>(false)) if (a.enabled) animators.Add(a);
        list.Add(new Toggle
        {
            name = "dusmanAnimator",
            off = () => { foreach (Animator a in animators) a.enabled = false; return animators.Count + " Animator (grafikleri dahil)"; },
            on = () => { foreach (Animator a in animators) if (a != null) a.enabled = true; }
        });

        List<Renderer> bodies = EnemyRenderers();
        list.Add(new Toggle
        {
            name = "dusmanCizimi",
            off = () => { foreach (Renderer r in bodies) r.forceRenderingOff = true; return bodies.Count + " renderer (butun gecisler)"; },
            on = () => { foreach (Renderer r in bodies) if (r != null) r.forceRenderingOff = false; }
        });

        var scenery = new List<Renderer>();
        var fogCards = new List<Renderer>();
        if (root.environment != null)
            foreach (Renderer r in root.environment.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled || r.forceRenderingOff || r.sharedMaterial == null || r.sharedMaterial.shader == null) continue;
                string shader = r.sharedMaterial.shader.name;
                if (shader == "TempoBlade/AstralFog") fogCards.Add(r);
                if (shader != "TempoBlade/AstralFloor") scenery.Add(r);
            }
        AstralAtmosphere air = AstralRenderScope.Atmosphere;
        list.Add(new Toggle
        {
            name = "sis",
            off = () =>
            {
                AstralAtmosphere clear = air;
                clear.fogMax = 0f;
                clear.underMax = 0f;
                AstralRenderScope.SetAtmosphere(clear);
                foreach (Renderer r in fogCards) r.forceRenderingOff = true;
                return "sis degerleri 0, sis karti " + fogCards.Count;
            },
            on = () =>
            {
                AstralRenderScope.SetAtmosphere(air);
                foreach (Renderer r in fogCards) if (r != null) r.forceRenderingOff = false;
            }
        });
        list.Add(new Toggle
        {
            name = "cevreCizimi",
            off = () => { foreach (Renderer r in scenery) r.forceRenderingOff = true; return scenery.Count + " renderer (zemin haric)"; },
            on = () => { foreach (Renderer r in scenery) if (r != null) r.forceRenderingOff = false; }
        });

        var blooms = new List<(Bloom bloom, bool was)>();
        // Kapsamin Volume'lari DontSave'dir (FindObjectsByType bulamaz). v.profile calisma ani kopyasidir, varlik degismez.
        foreach (string field in new[] { "volume", "broken" })
            if (scope != null && typeof(AstralRenderScope).GetField(field, Hidden)?.GetValue(scope) is Volume v && v != null
                && v.sharedProfile != null && v.profile.TryGet(out Bloom b)) blooms.Add((b, b.active));
        list.Add(new Toggle
        {
            name = "bloom",
            off = () => { foreach ((Bloom bloom, bool _) in blooms) bloom.active = false; return blooms.Count == 0 ? "" : blooms.Count + " Bloom"; },
            on = () => { foreach ((Bloom bloom, bool was) in blooms) bloom.active = was; }
        });
        list.Add(new Toggle
        {
            name = "postTamami",
            off = () => { AstralRenderScope.SetPost(false); return "bloom, derece, SMAA"; },
            on = () => AstralRenderScope.SetPost(true)
        });
        int msaaWas = urp != null ? urp.msaaSampleCount : 1;
        list.Add(new Toggle
        {
            name = "msaa",
            off = () => { if (urp == null || msaaWas <= 1) return ""; urp.msaaSampleCount = 1; return "MSAA " + msaaWas + " -> 1"; },
            on = () => { if (urp != null) urp.msaaSampleCount = msaaWas; }
        });
        list.Add(new Toggle { name = "izler", off = () => { AstralFeatures.Trails = false; return "bicak izleri (sabit sahnede savurus yok)"; }, on = () => AstralFeatures.Trails = true });
        list.Add(new Toggle { name = "kanallar", off = () => { AstralFeatures.Channels = false; return "Tempo Kanallari"; }, on = () => AstralFeatures.Channels = true });
        list.Add(new Toggle { name = "onPlan", off = () => { AstralFeatures.Foreground = false; return "on plan siluetleri"; }, on = () => AstralFeatures.Foreground = true });
        return list;
    }

    private IEnumerator FixedBench(SliceRoot root, bool core)
    {
        var problems = new List<string>();
        json.Append("], \"fixed\": {\"build\": ").Append(Quote(Debug.isDebugBuild ? "development" : "release"))
            .Append(", \"gpuRecorder\": ").Append(SystemInfo.supportsGpuRecorder ? "true" : "false").Append(", \"cases\": [");
        first = true;

        SliceState.lockedTier = 0;
        root.StartPhase(2);
        float limit = Time.realtimeSinceStartup + 40f;
        while (Living() < 14 && Time.realtimeSinceStartup < limit)
        {
            Protect();
            yield return null;
        }
        for (int i = 0; i < 60; i++)
        {
            Protect();
            yield return null;
        }
        yield return Freeze(root, problems);

        // Ana kosullar: probe'un kendi Case + Validate kodu (600 ornek, degismemis goruntu sinirlari).
        var states = new StringBuilder();
        foreach (int tier in new[] { 0, 3 })
        {
            SliceState.lockedTier = tier;
            for (int i = 0; i < 300; i++)
            {
                Protect();
                yield return null;
            }
            RememberCamera();
            string caseStart = Clock();
            string before = SceneState(out bool okBefore);
            yield return Case(root, "SABIT_T" + tier + "_14", tier, -1, 14);
            string after = SceneState(out bool okAfter);
            bool same = okBefore && okAfter && before == after;
            if (!same) allValid = false;
            states.Append(states.Length > 0 ? ", " : "").Append("{\"tier\": ").Append(tier).Append(", \"ok\": ").Append(same ? "true" : "false")
                .Append(", \"startedAt\": ").Append(Quote(caseStart)).Append(", \"endedAt\": ").Append(Quote(Clock()))
                .Append(", \"before\": ").Append(Quote(before)).Append(", \"after\": ").Append(Quote(after)).Append('}');
        }
        json.Append("], \"states\": [").Append(states).Append("]");
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tbShadowShots") >= 0) yield return ShadowShots();

        if (!core)
        {
            var applied = new StringBuilder();
            List<Toggle> toggles = Toggles(root);
            yield return Row("A0", true);
            for (int i = 0; i < toggles.Count; i++)
            {
                Toggle t = toggles[i];
                string what = t.off();
                if (what.Length > 0) yield return Row("B_" + t.name, true);
                t.on();
                applied.Append(applied.Length > 0 ? ", " : "").Append("{\"name\": ").Append(Quote(t.name)).Append(", \"a1\": ").Append(Quote("A" + i))
                    .Append(", \"a3\": ").Append(Quote("A" + (i + 1))).Append(", \"what\": ").Append(Quote(what)).Append('}');
                yield return Row("A" + (i + 1), true);
            }
            json.Append(", \"toggles\": [").Append(applied).Append(']');

            json.Append(", \"profileFixedAt\": ").Append(Quote(Clock())).Append(", \"profileFixed\": ");
            yield return Profile();
            json.Append(", \"profileFixedEnd\": ").Append(Quote(Clock()));
            yield return AllocationCapture();

            Unfreeze();
            botActive = BotBegin();
            json.Append(", \"botReady\": ").Append(botActive ? "true" : "false");
            yield return Row("KARISIK_dovus_T3", false, 600);
            json.Append(", \"profileFight\": ");
            yield return Profile();
            BotEnd();
            botActive = false;
        }
        foreach (string p in problems) allValid = false;
        json.Append(", \"rows\": [").Append(rows).Append("], \"problems\": [");
        for (int i = 0; i < problems.Count; i++) json.Append(i > 0 ? ", " : "").Append(Quote(problems[i]));
        json.Append("]}");
    }

    /// <summary>
    /// Surelerden AYRI gecis: oyuncudaki butun nanosaniye isaretleri gruplar halinde okunur (kaydediciler yuk bindirir, bu
    /// yuzden kare suresi olarak kullanilmaz). Degerler IC ICE gecer (ust isaret alttakini kapsar) ve butun is parcaciklari toplanir.
    /// </summary>
    private IEnumerator Profile()
    {
        var handles = new List<ProfilerRecorderHandle>();
        ProfilerRecorderHandle.GetAvailable(handles);
        var cpu = new List<(double mean, double max, int hits, string name)>();
        var gpu = new List<(double mean, double max, int hits, string name)>();
        int timed = 0, sampled = 0;
        const int Group = 200, Frames = 45;
        foreach (bool onGpu in new[] { false, true })
        {
            if (onGpu && !SystemInfo.supportsGpuRecorder) break;
            var chosen = new List<(ProfilerRecorderHandle handle, string name)>();
            foreach (ProfilerRecorderHandle h in handles)
            {
                if (!h.Valid) continue;
                ProfilerRecorderDescription d = ProfilerRecorderHandle.GetDescription(h);
                if (d.UnitType != ProfilerMarkerDataUnit.TimeNanoseconds) continue;
                if (d.Category.Name == "Loading" || d.Name.EndsWith("Job", StringComparison.Ordinal) && d.Category.Name == "Jobs"
                    || d.Name == "KickJobs" || d.Name == "WaitForCompleted") continue; // meta/akis isareti: degeri sure degil
                if (onGpu && (d.Flags & MarkerFlags.SampleGPU) == 0) continue;
                chosen.Add((h, d.Category.Name + " / " + d.Name));
            }
            if (onGpu) sampled = chosen.Count;
            else timed = chosen.Count;
            for (int start = 0; start < chosen.Count; start += Group)
            {
                int count = Mathf.Min(Group, chosen.Count - start);
                var recorders = new ProfilerRecorder[count];
                var sums = new double[count];
                var peaks = new double[count];
                var seen = new int[count];
                ProfilerRecorderOptions options = ProfilerRecorderOptions.StartImmediately | ProfilerRecorderOptions.SumAllSamplesInFrame
                    | ProfilerRecorderOptions.WrapAroundWhenCapacityReached;
                if (onGpu) options |= ProfilerRecorderOptions.GpuRecorder;
                for (int i = 0; i < count; i++) recorders[i] = new ProfilerRecorder(chosen[start + i].handle, 1, options);
                for (int f = 0; f < Frames + 6; f++)
                {
                    Protect();
                    yield return null;
                    if (f < 6) continue; // GPU sonuclari birkac kare gecikir
                    for (int i = 0; i < count; i++)
                    {
                        if (!recorders[i].Valid) continue;
                        double ms = recorders[i].LastValue * 1e-6;
                        if (ms <= 0.0 || ms > 10000.0) continue; // sure olamayacak deger (meta veri)
                        sums[i] += ms;
                        peaks[i] = Math.Max(peaks[i], ms);
                        seen[i]++;
                    }
                }
                for (int i = 0; i < count; i++)
                {
                    recorders[i].Dispose();
                    if (seen[i] > 0) (onGpu ? gpu : cpu).Add((sums[i] / Frames, peaks[i], seen[i], chosen[start + i].name));
                }
            }
        }
        json.Append("{\"markers\": ").Append(timed).Append(", \"gpuMarkers\": ").Append(sampled).Append(", \"frames\": ").Append(Frames);
        WriteMarkers("cpu", cpu, 160);
        WriteMarkers("gpu", gpu, 80);
        json.Append('}');
    }

    /// <summary>Surelerden sonra: ayirma yigin izleri acik 40 karelik ikili profil kaydi (editorde salt okunur cozulur).</summary>
    private IEnumerator AllocationCapture()
    {
        if (!UnityEngine.Profiling.Profiler.supported) yield break;
        UnityEngine.Profiling.Profiler.logFile = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(output), "gc_sabit.raw");
        UnityEngine.Profiling.Profiler.enableBinaryLog = true;
        UnityEngine.Profiling.Profiler.enableAllocationCallstacks = true;
        UnityEngine.Profiling.Profiler.enabled = true;
        for (int i = 0; i < 40; i++)
        {
            Protect();
            yield return null;
        }
        UnityEngine.Profiling.Profiler.enabled = false;
        UnityEngine.Profiling.Profiler.enableAllocationCallstacks = false;
        UnityEngine.Profiling.Profiler.enableBinaryLog = false;
        UnityEngine.Profiling.Profiler.logFile = "";
        yield return null;
    }

    private void WriteMarkers(string key, List<(double mean, double max, int hits, string name)> list, int top)
    {
        list.Sort((a, b) => b.mean.CompareTo(a.mean));
        json.Append(", ").Append(Quote(key)).Append(": [");
        for (int i = 0; i < Mathf.Min(top, list.Count); i++)
            json.Append(i > 0 ? ", " : "").Append("{\"ms\": ").Append(Num(list[i].mean)).Append(", \"max\": ").Append(Num(list[i].max))
                .Append(", \"frames\": ").Append(list[i].hits).Append(", \"name\": ").Append(Quote(list[i].name)).Append('}');
        json.Append(']');
    }

    // ------------------------------------------------------------------ KARISIK dovus: gercek girdi olaylariyla basit bot

    private Keyboard botKeyboard;
    private Mouse botMouse;
    private InputSettings.BackgroundBehavior botBackground;
    private float nextClick, nextDash, clickUntil, dashUntil;
    private PlayerInput botPaired;

    private bool BotBegin()
    {
        botBackground = InputSystem.settings.backgroundBehavior; // pencere odakta degil
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        botKeyboard = InputSystem.AddDevice<Keyboard>("BenchKeyboard");
        botMouse = InputSystem.AddDevice<Mouse>("BenchMouse");
        return botKeyboard != null && botMouse != null;
    }

    private void BotEnd()
    {
        if (botKeyboard != null) InputSystem.RemoveDevice(botKeyboard);
        if (botMouse != null) InputSystem.RemoveDevice(botMouse);
        botKeyboard = null;
        botMouse = null;
        InputSystem.settings.backgroundBehavior = botBackground;
    }

    private int botFrame = -1;

    private void BotTick()
    {
        if (Time.frameCount == botFrame) return;
        botFrame = Time.frameCount;
        SliceRoot root = SliceRoot.Instance;
        if (root == null || root.Player == null || botKeyboard == null) return;
        PlayerInput input = root.Player.GetComponent<PlayerInput>();
        if (input != null && input != botPaired && input.user.valid)
        {
            InputUser.PerformPairingWithDevice(botKeyboard, input.user);
            InputUser.PerformPairingWithDevice(botMouse, input.user);
            botPaired = input;
        }
        Vector2 me = root.Player.transform.position;
        EnemyBase target = null;
        float best = float.MaxValue;
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
        {
            if (e == null || e.IsDying) continue;
            float d = Vector2.Distance(e.transform.position, me);
            if (d >= best) continue;
            best = d;
            target = e;
        }
        Vector2 home = new Vector2(0f, -1f);
        Vector2 goal = Vector2.Distance(me, home) > 3.5f || target == null ? home : (Vector2)target.transform.position;
        Vector2 way = goal - me;
        if (Vector2.Distance(me, home) <= 3.5f && best < 1.6f) way = Vector2.zero;
        float now = Time.time;
        if (target != null && best < 2.4f && now >= nextClick)
        {
            nextClick = now + 0.3f;
            clickUntil = now + 0.06f;
        }
        if (now >= nextDash)
        {
            nextDash = now + 2.5f;
            dashUntil = now + 0.06f;
        }
        botKeyboard.MakeCurrent();
        botMouse.MakeCurrent();
        var keys = new KeyboardState();
        if (way.x > 0.3f) keys.Press(Key.D);
        if (way.x < -0.3f) keys.Press(Key.A);
        if (way.y > 0.3f) keys.Press(Key.W);
        if (way.y < -0.3f) keys.Press(Key.S);
        if (now < dashUntil) keys.Press(Key.LeftShift);
        InputSystem.QueueStateEvent(botKeyboard, keys);
        Vector2 aim = target != null ? (Vector2)target.transform.position : me + Vector2.right;
        InputSystem.QueueStateEvent(botMouse, new MouseState { position = IsoView.GameplayToScreen(aim) }.WithButton(MouseButton.Left, now < clickUntil));
    }
}
#endif
