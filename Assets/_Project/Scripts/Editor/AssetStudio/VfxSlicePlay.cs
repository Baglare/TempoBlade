using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Render-vfx katmaninin GERCEK dilim sahnesindeki Play denetimi (yalniz izole kopya, batchmode; once
/// AstralSliceBuilder.BuildBatch):
///   isolated.py run --method VfxSlicePlay.StartBatch --no-quit --expect-result -- -tbVfxSlice
/// - Her dilim silahi icin gercek eylem kapisindan saldiri; saldiri boyunca kareler ve izin kac kare gorundugu.
/// - T0-T3 ve T4 onizlemesi (35 derece), kahraman yakin plani.
/// - Gercek dovus sirasinda AstralGlitch kaydi: tetikleyen olay, boy, fiilen cizilen kare; araliga takilan istek sayisi.
/// Cikti: D:/TempoBladeStudio/work/render-vfx/dilim. Oynanisa ve varliklara yazmaz.
/// </summary>
[InitializeOnLoad]
public static class VfxSlicePlay
{
    private const string Flag = "-tbVfxSlice";
    private const string Out = "D:/TempoBladeStudio/work/render-vfx/dilim";

    private static IEnumerator routine;
    private static double startedAt;
    private static bool finished;
    private static int errors;
    private static readonly List<string> errorSamples = new List<string>();
    private static readonly List<string> problems = new List<string>();
    private static readonly Dictionary<string, string> metrics = new Dictionary<string, string>();

    static VfxSlicePlay()
    {
        if (!Application.isBatchMode || !HasArg(Flag)) return;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Begin(); };
        Application.logMessageReceived += OnLog;
        if (EditorApplication.isPlaying) Begin();
    }

    private static bool HasArg(string a) => Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0;

    public static void StartBatch()
    {
        if (!Application.isBatchMode || !HasArg(Flag))
        {
            Debug.LogError("VfxSlicePlay yalniz batchmode'da ve " + Flag + " argumaniyla calisir.");
            return;
        }
        EditorSceneManager.OpenScene(SliceRoot.ScenePath, OpenSceneMode.Single);
        int ticks = 0;
        EditorApplication.CallbackFunction enter = null;
        enter = () =>
        {
            if (++ticks < 10) return; // StartSceneBootstrap'in gecikmeli cagrisi bitsin
            EditorApplication.update -= enter;
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SliceRoot.ScenePath);
            EditorApplication.EnterPlaymode();
        };
        EditorApplication.update += enter;
    }

    private static void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        errors++;
        if (errorSamples.Count < 6) errorSamples.Add(type + ": " + message);
    }

    private static void Begin()
    {
        if (routine != null) return;
        Directory.CreateDirectory(Out);
        startedAt = EditorApplication.timeSinceStartup;
        routine = Scenario();
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (finished) return;
        try
        {
            if (EditorApplication.timeSinceStartup - startedAt > 1500.0)
            {
                problems.Add("zaman asimi");
                Finish();
            }
            else if (!routine.MoveNext()) Finish();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            problems.Add("surucu istisnasi: " + e.Message);
            Finish();
        }
    }

    private static IEnumerator Scenario()
    {
        while ((SliceRoot.Instance == null || SliceRoot.Instance.Player == null) && EditorApplication.timeSinceStartup - startedAt < 90.0)
            yield return null;
        SliceRoot root = SliceRoot.Instance;
        PlayerCombat player = root != null ? root.Player : null;
        if (player == null)
        {
            problems.Add("dilim oyuncusu dogmadi");
            yield break;
        }
        SliceState.breathCamera = false; // sabit aci denetimleri cameraIndex'i okur
        Time.captureFramerate = 60;
        PlayerController controller = player.GetComponent<PlayerController>();
        for (int i = 0; i < 90; i++) yield return Keep(controller);

        AstralVfxDirector director = AstralVfxDirector.Instance;
        AstralTempoDriver tempo = AstralTempoDriver.Instance;
        Camera cam = IsoStage.ActiveCamera;
        if (director == null || tempo == null || cam == null || !AstralSlice.Active)
        {
            problems.Add("dilimde yonetmen, surucu ya da kamera yok");
            yield break;
        }
        // Yakalama 1920x1080'dir; batch'te oyun gorunumunun orani farkli olabilir. Isin ve izdusum hesaplari ayni orani kullansin.
        metrics["kameraOrani"] = string.Format(CultureInfo.InvariantCulture, "oyun gorunumu {0:0.0000}, test {1:0.0000}", cam.aspect, 1920f / 1080f);
        cam.aspect = 1920f / 1080f;
        metrics["volumeContrast"] = UnityEngine.Rendering.VolumeManager.instance.stack
            .GetComponent<UnityEngine.Rendering.Universal.ColorAdjustments>().contrast.value.ToString("0.#", CultureInfo.InvariantCulture);

        // ---- 1) silahlar: gercek saldiri, kare kare
        bool arcProof = false;
        for (int w = 0; w < root.weapons.Length; w++)
        {
            SliceState.lockedTier = w == 0 ? 3 : 1; // camgobegi kirilma T3'te, yalin govde T1'de gorunur
            root.SetWeapon(w);
            for (int i = 0; i < 100; i++) yield return Keep(controller);
            string id = director.ActiveProfile != null ? director.ActiveProfile.profileId : "null";
            bool started = false;
            Action<PlayerAttackFeedbackData> onStart = _ => started = true;
            player.OnAttackStarted += onStart;
            PlayerActionDriver driver = PlayerActionDriver.EnsureFor(player.gameObject);
            for (int i = 0; i < 240 && !started; i++)
            {
                driver.Request(ActionKind.Attack, Vector2.right);
                yield return Keep(controller);
            }
            player.OnAttackStarted -= onStart;
            if (!started)
            {
                problems.Add("saldiri baslamadi: " + root.weapons[w].name);
                continue;
            }

            int eventsBefore = director.EventLogCount, attackFrame = Time.frameCount;
            var frames = new List<Texture2D>();
            int visible = 0, longest = 0, run = 0, brightFrames = 0;
            float peakSpeed = 0f;
            int lastVertices = 0;
            var trailPixels = new List<int>();
            var trailLift = new List<float>();
            var trailFrame = new List<int>();
            float worstFxDt = 0f;
            for (int f = 0; f < 60; f++)
            {
                int vertices = Mathf.Max(director.Trail(0).VertexCount, director.Trail(1).VertexCount);
                peakSpeed = Mathf.Max(peakSpeed, director.Trail(0).TipSpeed);
                if (vertices > 0)
                {
                    visible++;
                    run++;
                    longest = Mathf.Max(longest, run);
                    if (vertices >= lastVertices) brightFrames++;
                }
                else run = 0;
                // Iki karede bir: ayni an iz acik ve kapali cekilir; degisen piksel izin gercek gorunurlugudur.
                if (f % 2 == 1 && frames.Count < 24)
                {
                    Texture2D with = Crop(cam, player.transform.position, 640, 480);
                    director.SetTrailsDrawn(false);
                    Texture2D without = Crop(cam, player.transform.position, 640, 480);
                    director.SetTrailsDrawn(AstralFeatures.Trails);
                    trailPixels.Add(TrailDelta(with, without, out float lift));
                    trailLift.Add(lift);
                    UnityEngine.Object.Destroy(without);
                    frames.Add(with);
                    trailFrame.Add(f);
                    // Dikilitas'in sag altindaki kopuk mor parca: mekanik yay acik/kapali (ayni an).
                    // Parca hedefe yakin, 17. kareden sonra gorunur (S turu); bu yuzden olcum orada yapilir.
                    if (w == 2 && !arcProof && f >= 21)
                    {
                        arcProof = true;
                        Texture2D arcOn = Crop(cam, player.transform.position, 640, 480);
                        director.Batch.MuteArcs = true;
                        director.Step(0f, cam);
                        Texture2D arcOff = Crop(cam, player.transform.position, 640, 480);
                        director.Batch.MuteArcs = false;
                        director.Step(0f, cam);
                        metrics["dikilitasYay"] = $"kare {f}: mekanik yay gizlenince degisen {TrailDelta(arcOn, arcOff, out float _)} px (yay_acik/yay_kapali karelerine bak)";
                        // Ikinci aday: dusmanin zemin uyarisi (yalniz gizlenir, durumu degismez).
                        var wedges = new List<Renderer>();
                        foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                            if (r.enabled && r.name == "AttackTelegraphWedge") wedges.Add(r);
                        foreach (Renderer r in wedges) r.enabled = false;
                        Texture2D wedgeOff = Crop(cam, player.transform.position, 640, 480);
                        foreach (Renderer r in wedges) r.enabled = true;
                        metrics["dikilitasUyari"] = $"kare {f}: {wedges.Count} uyari yayi gizlenince degisen {TrailDelta(arcOn, wedgeOff, out float _)} px";
                        Grid(new List<Texture2D> { arcOn, arcOff, wedgeOff }, 3, "yay_acik_kapali.png");
                    }
                }
                worstFxDt = Mathf.Max(worstFxDt, director.LastFxDt);
                lastVertices = vertices;
                yield return Keep(controller);
            }
            metrics[$"silah{w}_{root.weapons[w].name}"] = string.Format(CultureInfo.InvariantCulture,
                "profil {0}, iz geometrisi {1} kare (kesintisiz {2}), en yuksek uc hizi {3:0} m/sn, yay {4:0.#} derece",
                id, visible, longest, peakSpeed, director.LastMechanicalArc);
            if (longest < 4) problems.Add($"{id}: iz yalniz {longest} kare");
            int best = 0;
            var series = new StringBuilder();
            int readable = 0;
            for (int i = 0; i < trailPixels.Count; i++)
            {
                if (trailPixels[i] > trailPixels[best]) best = i;
                if (trailPixels[i] > 1500) readable++;
                series.Append(trailFrame[i]).Append(':').Append(trailPixels[i]).Append('/').Append(trailLift[i].ToString("0.00", CultureInfo.InvariantCulture)).Append(' ');
            }
            metrics["izGorunur_" + id] = string.Format(CultureInfo.InvariantCulture,
                "en genis an kare {0}: {1} px (ekranin %{2:0.00}); 1500 px ustu {3} ornek (2 karede bir); efekt adimi en cok {4:0.0000} sn; seri kare:px/parlaklik {5}",
                trailFrame.Count > 0 ? trailFrame[best] : -1, trailPixels.Count > 0 ? trailPixels[best] : 0,
                trailPixels.Count > 0 ? 100f * trailPixels[best] / (1920f * 1080f) : 0f, readable, worstFxDt, series.ToString().Trim());
            // Saldiri boyunca cizilen olaylar: hangi karede, hangisi (kademe olayi saldiriya ait degildir).
            var events = new StringBuilder();
            for (int i = Mathf.Max(eventsBefore, director.EventLogCount - 64); i < director.EventLogCount; i++)
                events.Append(director.LoggedAt(i).kind).Append('@').Append(director.LoggedAt(i).frame - attackFrame).Append(' ');
            metrics["olaylar_" + id] = events.Length > 0 ? events.ToString().Trim() : "yok";
            // Dort an: hazirlik, en genis (temas), iki ornek sonra, sonme.
            var four = new List<Texture2D>();
            foreach (int pick in new[] { Mathf.Max(0, best - 2), best, best + 2, best + 5 })
            {
                Texture2D src = frames[Mathf.Clamp(pick, 0, frames.Count - 1)];
                var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
                copy.SetPixels32(src.GetPixels32());
                four.Add(copy);
            }
            Grid(four, 2, $"dort_an_{w}_{id}.png");
            Grid(frames, 6, $"silah_{w}_{id}.png");
        }

        // ---- 1a)
        // ---- 1b) efekt saati kaniti: ayni silah, ayni yakalama; eski saat acikken izin gorundugu kareler
        root.SetWeapon(0);
        foreach (bool legacy in new[] { true, false })
        {
            AstralVfxDirector.LegacyFxClock = legacy;
            for (int i = 0; i < 100; i++) yield return Keep(controller);
            bool begun = false;
            Action<PlayerAttackFeedbackData> mark = _ => begun = true;
            player.OnAttackStarted += mark;
            PlayerActionDriver act = PlayerActionDriver.EnsureFor(player.gameObject);
            for (int i = 0; i < 240 && !begun; i++)
            {
                act.Request(ActionKind.Attack, Vector2.right);
                yield return Keep(controller);
            }
            player.OnAttackStarted -= mark;
            int seen = 0;
            float maxDt = 0f, gameDt = 0f;
            for (int f = 0; f < 50; f++)
            {
                if (director.Trail(0).VertexCount > 0) seen++;
                if (f % 2 == 1) UnityEngine.Object.Destroy(Crop(cam, player.transform.position, 640, 480)); // yakalama takilmasi
                maxDt = Mathf.Max(maxDt, director.LastFxDt);
                gameDt = Time.deltaTime;
                yield return Keep(controller);
            }
            metrics[legacy ? "izSaatiEski" : "izSaatiYeni"] = string.Format(CultureInfo.InvariantCulture,
                "saldiri {0}, iz geometrisi {1}/50 kare, efekt adimi en cok {2:0.0000} sn, oyun adimi {3:0.0000} sn", begun, seen, maxDt, gameDt);
        }
        AstralVfxDirector.LegacyFxClock = false;

        // ---- 2) kademeler ve yakin plan
        root.SetWeapon(0);
        for (int tier = 0; tier <= 3; tier++)
        {
            SliceState.lockedTier = tier;
            float began = Time.unscaledTime;
            float at150 = -1f;
            for (int i = 0; i < 150 || Time.unscaledTime - began < 2f; i++)
            {
                if (i == 149) at150 = tempo.SmoothTier;
                yield return Keep(controller);
            }
            metrics["kademe" + tier] = string.Format(CultureInfo.InvariantCulture,
                "150. karede {0:0.000}, cekimde {1:0.000} ({2:0.00} sn)", at150, tempo.SmoothTier, Time.unscaledTime - began);
            if (Mathf.Abs(tempo.SmoothTier - tier) > 0.05f) problems.Add($"T{tier} gecisi bitmeden cekildi: {tempo.SmoothTier:0.00}");
            Save(cam, $"dilim_T{tier}.png");
            metrics["kanalT" + tier] = string.Format(CultureInfo.InvariantCulture, "ulasilan mesafe {0:0.000}", tempo.ChannelFront);
            AstralFeatures.Channels = false;
            tempo.Tick(0f);
            Save(cam, $"kanalsiz_T{tier}.png");
            AstralFeatures.Channels = true;
            tempo.Tick(0f);
            HeroContrast(cam, tempo, $"kontrast_T{tier}");
            // Flas ani AYRI olculur: yonetmenin Kusursuz Parry efekti, 3. kare (oynanis olayi uretilmez).
            if (tempo.Hero != null) director.Emit(AstralVfxEvent.PerfectParry, tempo.Hero.position + Iso3DSettings.Tilt * Vector3.up, Vector3.right);
            for (int i = 0; i < 3; i++) yield return Keep(controller);
            HeroContrast(cam, tempo, $"flas_T{tier}");
            for (int i = 0; i < 60; i++) yield return Keep(controller);
        }
        tempo.SetTaskinPreviewRemaining(0.6f);
        tempo.SetTaskinVisual(true);
        for (int i = 0; i < 70; i++) yield return Keep(controller);
        Save(cam, "dilim_T4.png");
        tempo.SetTaskinVisual(false);
        SliceState.lockedTier = 1;
        for (int i = 0; i < 120; i++) yield return Keep(controller);
        Close(cam, player.transform.position, "dilim_yakin_T1.png");

        // Arka kose: revak, agac, sancak ve uzak plan kadraja girsin (yalniz bu testte oyuncu tasinir).
        Vector3 home = player.transform.position;
        Rigidbody2D body = player.GetComponent<Rigidbody2D>();
        foreach (int tier in new[] { 1, 3 })
        {
            SliceState.lockedTier = tier;
            MovePlayer(player, body, new Vector3(-7f, 6.5f, home.z));
            for (int i = 0; i < 150; i++) yield return Keep(controller);
            Save(cam, $"arka_T{tier}.png");
        }
        MovePlayer(player, body, home);
        SliceState.lockedTier = 1;
        for (int i = 0; i < 120; i++) yield return Keep(controller);

        // Zemin isigi hangi terimden geliyor: ayni karede tek tek kapatilir (yalniz bellekte, sonra geri yuklenir).
        Material floor = FindFloor();
        if (floor == null) problems.Add("AstralFloor malzemesi bulunamadi (terim olcumu yapilmadi)");
        else
        {
            string[] terms = { "_Column", "_Reflection", "_SunSpec" };
            Save(cam, "terim_tam.png");
            foreach (string term in terms)
            {
                float old = floor.GetFloat(term);
                floor.SetFloat(term, 0f);
                yield return Keep(controller);
                Save(cam, "terim_kapali" + term + ".png");
                floor.SetFloat(term, old);
            }
            var suns = new List<Light>();
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l.type == LightType.Directional && l.enabled) suns.Add(l);
            foreach (Light l in suns) l.enabled = false;
            yield return Keep(controller);
            Save(cam, "terim_kapali_YonluIsik.png");
            foreach (Light l in suns) l.enabled = true;
            metrics["yonluIsik"] = suns.Count.ToString(CultureInfo.InvariantCulture);
            yield return Keep(controller);
        }

        // ---- 2a) on plan (dilim sahnesinde bilesen yoksa olcum icin gecici kurulur)
        foreach (object o in Foreground(cam, controller)) yield return o;
        foreach (object o in StepRing(cam, player, tempo, controller)) yield return o;

        // ---- 2b) T0 -> T3 gecisi: ayni anda (oyun ilerlemeden) katmanlar tek tek kapatilir
        foreach (object o in Transition(cam, tempo, controller)) yield return o;

        // ---- 3) glitch: gercek dovus sirasinda kayit (yapay tetikleme yok)
        SliceState.lockedTier = -1;
        int triggered0 = AstralGlitch.Triggered, suppressed0 = AstralGlitch.Suppressed;
        int activeFrames = 0, streak = 0, longestStreak = 0;
        var perScale = new int[4];
        var perEvent = new List<int>();          // dovusteki her tetiklemenin etkin kare sayisi, sirayla
        int seenTriggers = triggered0;
        PlayerActionDriver fight = PlayerActionDriver.EnsureFor(player.gameObject);
        const int fightFrames = 900;
        int seals = director.SealBreakCount, sealFrame = -1, sealShots = 0, sealsBefore = seals;
        int clashSeen = 0, clashLeft = 0;
        Action<GameObject, EnemyBase, Vector2, ClashBand> onClash = (hero, enemy, where, band) =>
        {
            if (clashLeft > 0 || clashSeen >= 4) return;
            clashSeen++;
            clashLeft = 4;
        };
        BladeClash.OnClashResolved += onClash;
        for (int i = 0; i < fightFrames; i++)
        {
            if (clashLeft > 0)
            {
                SaveNear(cam, player.transform.position, $"dogalClash_{clashSeen}_{4 - clashLeft}.png", 1100);
                clashLeft--;
            }
            fight.Request(i % 210 == 90 ? ActionKind.Dash : ActionKind.Attack, Nearest(player));
            // Cizim sayaci batch Play'de guvenilmez (kamera her kare cizilmez): etkinlik dogrudan okunur.
            for (; seenTriggers < AstralGlitch.Triggered; seenTriggers++) perEvent.Add(0);
            if (AstralGlitch.Strength > 0.002f)
            {
                if (perEvent.Count > 0) perEvent[perEvent.Count - 1]++; // yeni olay oncekinin yerini alir
                activeFrames++;
                streak++;
                perScale[(int)AstralGlitch.Scale]++;
                longestStreak = Mathf.Max(longestStreak, streak);
            }
            else streak = 0;
            if (i == 300 || i == 600)
            {
                Save(cam, $"dovus_{i}.png");
                HeroContrast(cam, tempo, $"dovus_{i}");
            }
            if (director.SealBreakCount != seals) { seals = director.SealBreakCount; sealFrame = i; sealShots++; }
            if (sealFrame >= 0 && sealShots <= 3 && i - sealFrame <= 42 && (i - sealFrame) % 6 == 0)
                Save(cam, $"muhur_{sealShots}_{i - sealFrame:00}.png");
            yield return Keep(controller);
        }
        BladeClash.OnClashResolved -= onClash;
        metrics["dogalClash"] = clashSeen.ToString(CultureInfo.InvariantCulture) + " (0: 900 karelik dovuste dogal Clash olmadi; kare yok)";
        metrics["muhurKirilmasi"] = (director.SealBreakCount - sealsBefore).ToString(CultureInfo.InvariantCulture)
            + " (0: kanca bagli degil ya da olum olmadi); malzeme " + (AstralSealBreak.Material != null ? "var" : "YOK");
        metrics["glitch"] = string.Format(CultureInfo.InvariantCulture,
            "{0} kare dovuste {1} tetikleme, {2} istek araliga takildi; glitch ETKIN kare {3} (%{4:0.0}), en uzun kesintisiz {5} kare; mikro {6}, orta {7}, buyuk {8}",
            fightFrames, AstralGlitch.Triggered - triggered0, AstralGlitch.Suppressed - suppressed0, activeFrames,
            100f * activeFrames / fightFrames, longestStreak, perScale[1], perScale[2], perScale[3]);
        // Yalniz olculen dovusun tetiklemeleri yazilir; etkinKare oyun karesi basina orneklenmistir (60 kare/sn).
        var log = new StringBuilder("boy;olay;oyunZamani;siddet;etkinKare\n");
        int fightEvents = Mathf.Min(perEvent.Count, AstralGlitch.HistoryCount);
        // Son kareden sonra tetiklenen olay olculmedi, listeye girmez.
        int unseen = AstralGlitch.Triggered - seenTriggers;
        for (int i = fightEvents - 1 + unseen; i >= unseen && i < AstralGlitch.HistoryCount; i--)
        {
            AstralGlitch.Entry e = AstralGlitch.History(i);
            log.Append(e.scale).Append(';').Append(e.source).Append(';')
                .Append(e.time.ToString("0.00", CultureInfo.InvariantCulture)).Append(';')
                .Append(e.strength.ToString("0.00", CultureInfo.InvariantCulture)).Append(';')
                .Append(perEvent[perEvent.Count - 1 - (i - unseen)]).Append('\n');
        }
        File.WriteAllText(Out + "/glitch_kaydi.csv", log.ToString());
        if (activeFrames == 0) problems.Add("glitch tetiklendi ama hic etkin kare orneklenmedi (olcum gecersiz)");
        if (longestStreak > AstralGlitch.DefaultFrames(AstralGlitchScale.Large))
            problems.Add($"kesintisiz glitch {longestStreak} kare (sinir {AstralGlitch.DefaultFrames(AstralGlitchScale.Large)})");
        if (activeFrames > fightFrames * 0.15f) problems.Add("glitch karelerin %15'inden fazlasinda");
        if (AstralGlitch.Triggered - triggered0 == 0) problems.Add("gercek dovuste hic glitch olusmadi (kayit denenemedi)");

        // ---- 4) kalabalik ve olum
        foreach (object o in Crowd(root, player, cam, tempo, controller)) yield return o;
    }

    // Ayni karede uc cekim: kahraman acik, gizli ve kahraman isigi (anahtar, kenar, havuz) kapali.
    private static void HeroContrast(Camera cam, AstralTempoDriver tempo, string prefix)
    {
        if (tempo.Hero == null)
        {
            problems.Add("kahraman koku yok: kontrast olculmedi");
            return;
        }
        int id = Shader.PropertyToID("_AstralHero");
        Vector4 light = Shader.GetGlobalVector(id);
        Save(cam, $"{prefix}_acik.png");
        Shader.SetGlobalVector(id, Vector4.zero);
        Save(cam, $"{prefix}_isiksiz.png");
        Shader.SetGlobalVector(id, light);
        var shown = new List<Renderer>();
        foreach (Renderer r in tempo.Hero.root.GetComponentsInChildren<Renderer>())
            if (r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer)) shown.Add(r);
        foreach (Renderer r in tempo.Hero.GetComponentsInChildren<Renderer>())
            if (r.enabled && !shown.Contains(r) && (r is SkinnedMeshRenderer || r is MeshRenderer)) shown.Add(r);
        foreach (Renderer r in shown) r.enabled = false;
        Save(cam, $"{prefix}_gizli.png");
        Shader.SetGlobalVector(id, Vector4.zero);
        Save(cam, $"{prefix}_gizli_isiksiz.png");
        Shader.SetGlobalVector(id, light);
        foreach (Renderer r in shown) r.enabled = true;
    }

    /// <summary>
    /// Kamera yakalamasi ekran ustu arayuzu (TempoTransitionFX.flashOverlay) cizmez. Kaplama, canli rengi ve alfasiyla
    /// dogrusal uzayda kareye eklenir: "_birlestirme" adli kareler HESAPTIR, oyuncu goruntusu degildir.
    /// </summary>
    private static IEnumerable Transition(Camera cam, AstralTempoDriver tempo, PlayerController controller)
    {
        TempoTransitionFX fx = UnityEngine.Object.FindAnyObjectByType<TempoTransitionFX>();
        UnityEngine.UI.Image overlay = fx != null ? fx.flashOverlay : null;
        metrics["gecisKaplama"] = overlay == null ? "yok"
            : overlay.name + ", etkin " + (overlay.enabled && overlay.gameObject.activeInHierarchy);
        SliceState.lockedTier = 0;
        float began = Time.unscaledTime;
        while (Time.unscaledTime - began < 3f) yield return Keep(controller);
        Save(cam, "gecis_once_T0.png");
        // Yakalamanin takilmasi bir sonraki karenin olceksiz suresine yazilir ve 0,15 sn'lik kaplamayi tek karede bitirir.
        for (int i = 0; i < 40; i++) yield return Keep(controller);

        int waves = AstralBreakWave.Triggered;
        TempoManager tm = TempoManager.Instance;
        SliceState.lockedTier = 3;
        int waited = 0;
        while (waited++ < 300 && (tm == null || (int)tm.CurrentTier < 3)) yield return Keep(controller);
        if (tm == null || (int)tm.CurrentTier < 3)
        {
            problems.Add("T3'e gecilemedi (gecis olculmedi)");
            yield break;
        }
        // Kaplama olay aninda tam alfayla baslar; ilk kare tepedir.
        Color flash = overlay != null ? overlay.color : Color.clear;
        bool drawn = overlay != null && overlay.isActiveAndEnabled && overlay.canvasRenderer.GetAlpha() > 0.001f;
        float alpha = drawn ? flash.a * overlay.canvasRenderer.GetAlpha() : 0f;
        metrics["gecisTepe"] = string.Format(CultureInfo.InvariantCulture,
            "kaplama renk {0:0.00},{1:0.00},{2:0.00} alfa {3:0.000} (cizilen {4:0.000}); dalga {5}, glitch {6:0.00}, surucu {7:0.00}, kare suresi {8:0.000}",
            flash.r, flash.g, flash.b, flash.a, alpha, AstralBreakWave.Triggered - waves, AstralGlitch.Strength, tempo.SmoothTier, Time.unscaledDeltaTime);
        // Kaplama dilimde kapali olmali; aciksa tepe alfasi yakalanmis olmali.
        if (overlay != null && overlay.isActiveAndEnabled && alpha < 0.1f) problems.Add($"gecis: kaplama tepede yakalanmadi (alfa {alpha:0.000}); perde olcumu gecersiz");

        Save(cam, "gecis_tam.png");
        Composite("gecis_tam.png", "gecis_tam_birlestirme.png", flash, alpha);
        AstralBreakWave.Muted = true;
        Save(cam, "gecis_dalgasiz.png");
        AstralBreakWave.Muted = false;
        AstralGlitch.Muted = true;
        Save(cam, "gecis_glitchsiz.png");
        AstralGlitch.Muted = false;

        float baseExposure = UnityEngine.Rendering.VolumeManager.instance.stack
            .GetComponent<UnityEngine.Rendering.Universal.ColorAdjustments>().postExposure.value;
        // Post katmanlari: en yuksek oncelikli gecici Volume ile yansiz degerler.
        foreach (string layer in new[] { "bloom", "pozlama", "renk" })
        {
            GameObject temp = Neutral(layer);
            Save(cam, "gecis_" + layer + "siz.png");
            UnityEngine.Rendering.VolumeStack stack = UnityEngine.Rendering.VolumeManager.instance.stack;
            var grade = stack.GetComponent<UnityEngine.Rendering.Universal.ColorAdjustments>();
            metrics["gecisVolume_" + layer] = string.Format(CultureInfo.InvariantCulture, "bloom {0:0.00}, pozlama {1:0.00}, kontrast {2:0.0}",
                stack.GetComponent<UnityEngine.Rendering.Universal.Bloom>().intensity.value, grade.postExposure.value, grade.contrast.value);
            UnityEngine.Object.DestroyImmediate(temp);
            bool neutralAlready = layer == "pozlama" && Mathf.Abs(baseExposure) < 0.1f; // deger zaten yansiza yakin: fark beklenmez
            if (!neutralAlready && Same("gecis_tam.png", "gecis_" + layer + "siz.png")) problems.Add("gecis: " + layer + " kapatma karesi degismedi (ayrim gecersiz)");
        }
        int fogId = Shader.PropertyToID("_AstralFogColor"), underId = Shader.PropertyToID("_AstralUnderColor");
        Vector4 fog = Shader.GetGlobalVector(fogId), under = Shader.GetGlobalVector(underId);
        Shader.SetGlobalVector(fogId, Vector4.zero);
        Shader.SetGlobalVector(underId, Vector4.zero);
        Save(cam, "gecis_sissiz.png");
        // Kontrol: sis globali bu kadrajda gercekten okunuyor mu (her yerde tam sis goruntuyu degistirmeli).
        int fogParamsId = Shader.PropertyToID("_AstralFogParams");
        Vector4 fogParams = Shader.GetGlobalVector(fogParamsId);
        Shader.SetGlobalVector(fogId, new Vector4(0.5f, 0.5f, 0.5f, 1f));
        Shader.SetGlobalVector(fogParamsId, new Vector4(-100f, 0.02f, fogParams.z, fogParams.w));
        Save(cam, "gecis_siskontrol.png");
        Shader.SetGlobalVector(fogParamsId, fogParams);
        metrics["gecisSis"] = "kapatinca degisti: " + (!Same("gecis_tam.png", "gecis_sissiz.png"))
            + ", kontrol (her yerde sis) degisti: " + (!Same("gecis_tam.png", "gecis_siskontrol.png"));
        Shader.SetGlobalVector(fogId, fog);
        Shader.SetGlobalVector(underId, under);

        HeroContrast(cam, tempo, "gecis_tepe");
        AstralVfxDirector.Instance.MuteFlashLights(true);
        HeroContrast(cam, tempo, "gecis_tepe_isikKapali");
        AstralVfxDirector.Instance.MuteFlashLights(false);
        AstralBreakWave.Muted = true;
        HeroContrast(cam, tempo, "gecis_tepe_dalgaKapali");
        AstralBreakWave.Muted = false;
        Composite("gecis_tepe_acik.png", "gecis_tepe_birlestirme_acik.png", flash, alpha);
        Composite("gecis_tepe_gizli.png", "gecis_tepe_birlestirme_gizli.png", flash, alpha);

        // Dalganin omru: yas elle verilir. Sahnenin kalani ayni andadir; yalniz dalganin bicimi degerlendirilir.
        foreach (int ms in new[] { 0, 30, 60, 100, 140, 180, 230, 290 })
        {
            AstralBreakWave.PreviewAge = ms / 1000f;
            Save(cam, $"gecis_dalga_{ms:000}ms.png");
        }
        AstralBreakWave.PreviewAge = -1f;
        began = Time.unscaledTime;
        while (Time.unscaledTime - began < 3f) yield return Keep(controller);
        Save(cam, "gecis_sonra_T3.png");
        if (AstralBreakWave.Triggered == waves) problems.Add("T3 yukselisinde kirilma dalgasi tetiklenmedi");
    }

    private static GameObject Neutral(string layer)
    {
        var go = new GameObject("VfxSlicePlay gecici Volume") { hideFlags = HideFlags.DontSave };
        go.SetActive(false);
        var volume = go.AddComponent<UnityEngine.Rendering.Volume>();
        volume.isGlobal = true;
        volume.priority = 1000f;
        volume.weight = 1f;
        var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
        profile.hideFlags = HideFlags.DontSave;
        if (layer == "bloom")
        {
            profile.Add<UnityEngine.Rendering.Universal.Bloom>(false).intensity.Override(0f);
        }
        else
        {
            var color = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(false);
            if (layer == "pozlama") color.postExposure.Override(0f);
            else
            {
                color.contrast.Override(0f);
                color.saturation.Override(0f);
                var split = profile.Add<UnityEngine.Rendering.Universal.SplitToning>(false);
                split.shadows.Override(Color.gray);
                split.highlights.Override(Color.gray);
            }
        }
        volume.sharedProfile = profile;
        go.SetActive(true);
        return go;
    }

    private static bool Same(string a, string b)
    {
        var x = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        var y = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        x.LoadImage(File.ReadAllBytes(Out + "/" + a));
        y.LoadImage(File.ReadAllBytes(Out + "/" + b));
        Color32[] p = x.GetPixels32(), q = y.GetPixels32();
        bool same = p.Length == q.Length;
        for (int i = 0; same && i < p.Length; i++)
            if (Mathf.Abs(p[i].r - q[i].r) > 2 || Mathf.Abs(p[i].g - q[i].g) > 2 || Mathf.Abs(p[i].b - q[i].b) > 2) same = false;
        UnityEngine.Object.Destroy(x);
        UnityEngine.Object.Destroy(y);
        return same;
    }

    private static void Composite(string source, string target, Color overlay, float alpha)
    {
        string path = Out + "/" + source;
        if (!File.Exists(path)) return;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(path));
        Color add = overlay.linear;
        Color[] pixels = t.GetPixels();
        for (int i = 0; i < pixels.Length; i++)
        {
            Color c = Color.Lerp(pixels[i].linear, add, alpha).gamma;
            c.a = 1f;
            pixels[i] = c;
        }
        t.SetPixels(pixels);
        t.Apply(false);
        File.WriteAllBytes(Out + "/" + target, t.EncodeToPNG());
        UnityEngine.Object.Destroy(t);
    }

    private static List<EnemyBase> Living()
    {
        var list = new List<EnemyBase>();
        foreach (EnemyBase e in EnemyBase.ActiveEnemies)
            if (e != null && !e.IsDying && e.CombatClass != EnemyCombatClass.Boss) list.Add(e);
        return list;
    }

    // Dusmanlari kahramanin cevresine halka halinde dizer (yalniz test; kalabalik kareleri karsilastirilabilsin).
    private static void Surround(PlayerCombat player, List<EnemyBase> enemies, float radius)
    {
        Vector3 at = player.transform.position;
        for (int i = 0; i < enemies.Count; i++)
        {
            float a = (i + 0.5f) / enemies.Count * Mathf.PI * 2f;
            Vector3 to = new Vector3(at.x + Mathf.Cos(a) * radius, at.y + Mathf.Sin(a) * radius * 0.8f, enemies[i].transform.position.z);
            enemies[i].transform.position = to;
            Rigidbody2D body = enemies[i].GetComponent<Rigidbody2D>();
            if (body != null) body.position = to;
        }
    }

    private static IEnumerable FreshCrowd(SliceRoot root, PlayerController controller, int wanted)
    {
        root.StartPhase(root.phases.Length - 1);
        for (int i = 0; i < 30; i++) yield return Keep(controller);
        float began = Time.unscaledTime;
        while ((Living().Count < wanted || Living().Find(e => TypeName(e) == "Warden") == null) && Time.unscaledTime - began < 40f) yield return Keep(controller);
    }

    private static string TypeName(EnemyBase e) => e.GetType().Name.Replace("Enemy", "");

    /// <summary>
    /// Glitch maskesi: kalabalikta bir dusmana gercek uyari kurulur, kahramanla uyari arasinda Clash efekti tetiklenir.
    /// Ayni anda glitchli ve glitchsiz kare karsilastirilir. Maskeli pikseller degismemeli, maske kapatilinca degismelidir.
    /// Parlama ve siddet carpanlari bellekte sifirlanir, PlayerPrefs'e ve diske yazilmaz.
    /// </summary>
    private static IEnumerable GlitchProof(PlayerCombat player, Camera cam, PlayerController controller)
    {
        SliceState.lockedTier = 3; // butun kanallar dolu: uyarinin altinda sonmesi en zor kademede olculur
        MovePlayer(player, player.GetComponent<Rigidbody2D>(), new Vector3(0f, 0f, player.transform.position.z));
        foreach (object o in FreshCrowd(SliceRoot.Instance, controller, 8)) yield return o;
        MovePlayer(player, player.GetComponent<Rigidbody2D>(), new Vector3(0f, 0f, player.transform.position.z));
        float settle = Time.unscaledTime;
        while (Time.unscaledTime - settle < 3f) yield return Keep(controller);
        Surround(player, Living(), 2.2f);
        // Uyari cikana kadar beklenir (dusmanlarin kendi saldirisi; test uyari uretmez).
        EnemyAttackTelegraph warning = null;
        EnemyAttackTelegraph.WedgeState wedge = default;
        Vector2 origin = Vector2.zero;
        for (int i = 0; i < 1200 && warning == null; i++)
        {
            foreach (EnemyBase e in Living())
                if (e.TryGetComponent(out EnemyAttackTelegraph t) && t.TryGetWedge(out wedge) && wedge.reach > 0.8f)
                {
                    warning = t;
                    origin = e.transform.position;
                    break;
                }
            if (warning == null) yield return Keep(controller);
        }
        if (warning == null)
        {
            problems.Add("glitch maskesi: dogal uyari cikmadi (olculmedi)");
            yield break;
        }

        // Kanal uyarinin altinda sonuyor mu: ayni anda kanal acik/kapali; kontrol icin golge kapali.
        AstralTempoDriver tempo = AstralTempoDriver.Instance;
        Save(cam, "kanal_acik.png");
        AstralScreenGuard.ChannelShadeDisabled = true;
        Save(cam, "kanal_golgesiz.png");
        AstralScreenGuard.ChannelShadeDisabled = false;
        AstralFeatures.Channels = false;
        tempo.Tick(0f);
        Save(cam, "kanal_kapali.png");
        AstralFeatures.Channels = true;
        tempo.Tick(0f);
        GameObject plain = Neutral("bloom");
        Save(cam, "kanal_acik_bloomsuz.png");
        AstralFeatures.Channels = false;
        tempo.Tick(0f);
        Save(cam, "kanal_kapali_bloomsuz.png");
        AstralFeatures.Channels = true;
        tempo.Tick(0f);
        // SMAA kenar karisimi kapali karedeki eski isimadan etkilenir; ayni cift SMAA'siz da cekilir (kosul gevsetilmez).
        var aaData = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
        UnityEngine.Rendering.Universal.AntialiasingMode aaBefore = aaData.antialiasing;
        aaData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
        Save(cam, "kanal_acik_smaasiz.png");
        AstralFeatures.Channels = false;
        tempo.Tick(0f);
        Save(cam, "kanal_kapali_smaasiz.png");
        AstralFeatures.Channels = true;
        tempo.Tick(0f);
        aaData.antialiasing = aaBefore;
        UnityEngine.Object.DestroyImmediate(plain);
        ChannelUnderWarning(cam, origin, wedge);

        AstralVfxDirector director = AstralVfxDirector.Instance;
        float edgeRadius = Mathf.Max(0.3f, wedge.reach);
        Vector2 edge = origin + wedge.direction.normalized * edgeRadius; // yayin dis kenari: en zor yer
        Vector3 at = new Vector3(edge.x, edge.y, Iso3DSettings.DepthForY(edge.y)) + Iso3DSettings.Tilt * Vector3.up * 0.1f;
        AstralGlitch.Trigger(AstralGlitchScale.Medium, at, 0.85f, false, "Test");
        bool active = AstralGlitch.Strength > 0.05f;
        Save(cam, "maske_glitch.png");
        int wedges = AstralScreenGuard.Wedges, capsules = AstralScreenGuard.Capsules, overflow = AstralScreenGuard.Overflow;
        AstralScreenGuard.Disabled = true;
        Save(cam, "maske_kapali.png");
        AstralScreenGuard.Disabled = false;
        AstralGlitch.Muted = true;
        Save(cam, "maske_glitchsiz.png");
        Save(cam, "maske_glitchsiz2.png"); // gurultu tabani
        GameObject noBloom = Neutral("bloom");
        Save(cam, "maske_temiz_bloomsuz.png");
        AstralGlitch.Muted = false;
        Save(cam, "maske_glitch_bloomsuz.png");
        UnityEngine.Object.DestroyImmediate(noBloom);

        Texture2D clean2 = Load("maske_glitchsiz2.png"), plainClean = Load("maske_temiz_bloomsuz.png"), plainGlitch = Load("maske_glitch_bloomsuz.png");
        Color32[] n = clean2.GetPixels32(), pc = plainClean.GetPixels32(), pg = plainGlitch.GetPixels32();
        int noise = 0, movedPlain = 0;
        int inside = 0, movedGuarded = 0, movedOpen = 0, changedAll = 0;
        Texture2D on = Load("maske_glitch.png"), off = Load("maske_kapali.png"), clean = Load("maske_glitchsiz.png");
        Color32[] a = on.GetPixels32(), b = off.GetPixels32(), c = clean.GetPixels32();
        Plane ground = new Plane(Iso3DSettings.Tilt * Vector3.up, Vector3.zero);
        for (int y = 0; y < on.height; y++)
        {
            for (int x = 0; x < on.width; x++)
            {
                int i = y * on.width + x;
                if (Differs(a[i], c[i])) changedAll++;
                Ray ray = cam.ViewportPointToRay(new Vector3((x + 0.5f) / on.width, (y + 0.5f) / on.height, 0f));
                if (!ground.Raycast(ray, out float enter)) continue;
                Vector2 rel = (Vector2)ray.GetPoint(enter) - origin;
                float length = rel.magnitude;
                if (length < wedge.inner || length > wedge.reach || Vector2.Angle(rel, wedge.direction) > wedge.arcDegrees * 0.5f) continue;
                inside++;
                if (Differs(a[i], c[i])) movedGuarded++;
                if (Differs(n[i], c[i])) noise++;
                if (Differs(pg[i], pc[i])) movedPlain++;
                if (Differs(b[i], c[i])) movedOpen++;
            }
        }
        foreach (Texture2D t in new[] { on, off, clean, clean2, plainClean, plainGlitch }) UnityEngine.Object.Destroy(t);
        metrics["glitchMaske"] = string.Format(CultureInfo.InvariantCulture,
            "oran test {11:0.0000} / maske {12:0.0000}; glitch etkin {0}; korunan yay {1}, govde {2}, sigmayan {3}; yay icinde {4} px: maskeyle degisen {5} (Bloom kapaliyken {9}, iki glitchsiz cekim arasinda {10}), maskesiz degisen {6}; butun karede degisen {7} px (%{8:0.00})",
            active, wedges, capsules, overflow, inside, movedGuarded, movedOpen, changedAll, 100f * changedAll / (1920f * 1080f), movedPlain, noise, cam.aspect, AstralScreenGuard.LastAspect);
        if (!active || movedOpen == 0) problems.Add("glitch maskesi: kontrol gecersiz (glitch etkin degil ya da maskesiz kare degismedi)");
        if (movedPlain > noise) problems.Add("glitch maskesi: Bloom kapaliyken uyari icinde " + movedPlain + " piksel degisti (gurultu " + noise + ")");
        if (overflow > 0) problems.Add("glitch maskesi: " + overflow + " uyari siginmadi");

        // Erisilebilirlik: FlashMultiplier 0 iken kirik cizgi parlamasi, NeonEffects 0 iken glitch tamamen kapanmali.
        for (int i = 0; i < 90; i++) yield return Keep(controller);
        GameFeelSO feel = GameFeel.Asset;
        float flashWas = feel.flashMultiplier;
        Vector3 open = player.transform.position + Vector3.right * 4f;
        Vector3 point = new Vector3(open.x, open.y, Iso3DSettings.DepthForY(open.y)) + Iso3DSettings.Tilt * Vector3.up * 1.1f;
        AstralGlitch.Trigger(AstralGlitchScale.Medium, point, 0.85f, false, "Test");
        bool second = AstralGlitch.Strength > 0.05f;
        Save(cam, "ayar_parlama_acik.png");
        try
        {
            feel.flashMultiplier = 0f;
            Save(cam, "ayar_parlama_kapali.png");
        }
        finally { feel.flashMultiplier = flashWas; }
        AstralGlitch.Muted = true;
        Save(cam, "ayar_glitchsiz.png");
        AstralGlitch.Muted = false;
        float liftOn = Lift("ayar_parlama_acik.png", "ayar_glitchsiz.png"), liftOff = Lift("ayar_parlama_kapali.png", "ayar_glitchsiz.png");
        for (int i = 0; i < 90; i++) yield return Keep(controller);
        int before = AstralGlitch.Triggered;
        AstralGlitch.NeonOverride = 0f;
        AstralGlitch.Trigger(AstralGlitchScale.Medium, point, 0.85f, true, "Test");
        bool neonBlocked = AstralGlitch.Triggered == before;
        AstralGlitch.NeonOverride = -1f;
        metrics["glitchAyar"] = string.Format(CultureInfo.InvariantCulture,
            "etkin {0}; parlama artisi toplami: FlashMultiplier {1:0.##} iken {2:0.0}, 0 iken {3:0.0}; NeonEffects 0 iken tetiklenmedi: {4}",
            second, flashWas, liftOn, liftOff, neonBlocked);
        if (!second || liftOff > liftOn * 0.7f) problems.Add("glitch parlamasi FlashMultiplier'a uymuyor ya da olcum gecersiz");
        if (!neonBlocked) problems.Add("NeonEffects 0 iken glitch tetiklendi");
        // Boyut basina gorunus: ayni noktada, uyari ve kahramandan uzakta.
        director.ClearAll();
    }

    // Uyarinin icinde kanalin kattigi isik (kanal acik - kapali) ve golge kapaliyken ayni olcum; uyari disinda en parlak katki.
    private static void ChannelUnderWarning(Camera cam, Vector2 origin, EnemyAttackTelegraph.WedgeState wedge)
    {
        Texture2D on = Load("kanal_acik.png"), open = Load("kanal_golgesiz.png"), off = Load("kanal_kapali.png");
        Color32[] a = on.GetPixels32(), b = open.GetPixels32(), c = off.GetPixels32();
        Texture2D onPlain = Load("kanal_acik_bloomsuz.png"), offPlain = Load("kanal_kapali_bloomsuz.png");
        Color32[] ap = onPlain.GetPixels32(), cp = offPlain.GetPixels32();
        Texture2D onRaw = Load("kanal_acik_smaasiz.png"), offRaw = Load("kanal_kapali_smaasiz.png");
        Color32[] ar = onRaw.GetPixels32(), cr = offRaw.GetPixels32();
        int litRaw = 0;
        int litPlain = 0;
        var gains = new List<float>();
        var ground = new Plane(Iso3DSettings.Tilt * Vector3.up, Vector3.zero);
        int lit = 0, litOpen = 0, litAnywhere = 0;
        var where = new StringBuilder(); // kalan pikseller: goruntu x,y (sol ust) ve yay kenarina uzaklik
        var lumas = new List<float>();
        var warningLumas = new List<float>();
        for (int y = 0; y < on.height; y++)
        {
            for (int x = 0; x < on.width; x++)
            {
                int i = y * on.width + x;
                bool changed = Luma(a[i]) - Luma(c[i]) > 0.02f;
                if (changed)
                {
                    litAnywhere++;
                    lumas.Add(Luma(a[i]));
                    gains.Add(Luma(a[i]) - Luma(c[i]));
                }
                Ray ray = cam.ViewportPointToRay(new Vector3((x + 0.5f) / on.width, (y + 0.5f) / on.height, 0f));
                if (!ground.Raycast(ray, out float enter)) continue;
                Vector2 rel = (Vector2)ray.GetPoint(enter) - origin;
                float length = rel.magnitude;
                if (length < wedge.inner || length > wedge.reach || Vector2.Angle(rel, wedge.direction) > wedge.arcDegrees * 0.5f) continue;
                warningLumas.Add(Luma(c[i]));
                if (changed)
                {
                    lit++;
                    if (lit <= 8)
                        where.Append(string.Format(CultureInfo.InvariantCulture, "({0},{1} uzaklik {2:0.00}/{3:0.00} aci {4:0}/{5:0}) ",
                            x, on.height - 1 - y, length, wedge.reach, Vector2.Angle(rel, wedge.direction), wedge.arcDegrees * 0.5f));
                }
                if (Luma(ap[i]) - Luma(cp[i]) > 0.02f) litPlain++;
                if (Luma(ar[i]) - Luma(cr[i]) > 0.02f) litRaw++;
                if (Luma(b[i]) - Luma(c[i]) > 0.02f) litOpen++;
            }
        }
        lumas.Sort();
        warningLumas.Sort();
        gains.Sort();
        metrics["kanalUyariAlti"] = string.Format(CultureInfo.InvariantCulture,
            "uyari icinde kanalin aydinlattigi px {0} (Bloom kapaliyken {5}), golge kapaliyken {1}; kadrajda kanal px {2}, bu piksellerin parlakligi P99 {3:0.000} (zemin ve altin dahil), kanalin katkisi P50 {6:0.000} P99 {7:0.000}; uyari alani P99 {4:0.000}",
            lit, litOpen, litAnywhere, lumas.Count > 0 ? lumas[(int)(lumas.Count * 0.99f)] : 0f,
            warningLumas.Count > 0 ? warningLumas[(int)(warningLumas.Count * 0.99f)] : 0f, litPlain,
            gains.Count > 0 ? gains[gains.Count / 2] : 0f, gains.Count > 0 ? gains[(int)(gains.Count * 0.99f)] : 0f);
        metrics["kanalUyariSmaasiz"] = $"Bloom ve SMAA kapali: uyari icinde aydinlanan {litRaw} px (SMAA acikken {litPlain})";
        foreach (Texture2D t in new[] { onRaw, offRaw }) UnityEngine.Object.Destroy(t);
        if (lit > 0) metrics["kanalUyariKalan"] = where.ToString().Trim();
        if (litAnywhere == 0) problems.Add("kanal hic cizilmedi (malzeme ya da UV2 bagli degil)");
        else if (litOpen == 0) problems.Add("kanal uyari olcumu gecersiz: uyarinin altina kanal denk gelmedi");
        else if (lit > 0) problems.Add("kanal uyarinin altinda sonmedi: " + lit + " px");
        foreach (Texture2D t in new[] { on, open, off, onPlain, offPlain }) UnityEngine.Object.Destroy(t);
    }

    private static float Luma(Color32 c) => (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;

    private static Texture2D Load(string name)
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(Out + "/" + name));
        return t;
    }

    private static bool Differs(Color32 a, Color32 b)
        => Mathf.Abs(a.r - b.r) > 3 || Mathf.Abs(a.g - b.g) > 3 || Mathf.Abs(a.b - b.b) > 3;

    // Iki kare arasinda yalniz parlaklik ARTISININ toplami (0-1 sRGB birimi).
    private static float Lift(string with, string without)
    {
        Texture2D x = Load(with), y = Load(without);
        Color32[] p = x.GetPixels32(), q = y.GetPixels32();
        double sum = 0.0;
        for (int i = 0; i < p.Length; i++)
            sum += Math.Max(0.0, (0.2126 * (p[i].r - q[i].r) + 0.7152 * (p[i].g - q[i].g) + 0.0722 * (p[i].b - q[i].b)) / 255.0);
        UnityEngine.Object.Destroy(x);
        UnityEngine.Object.Destroy(y);
        return (float)sum;
    }

    private static IEnumerable Crowd(SliceRoot root, PlayerCombat player, Camera cam, AstralTempoDriver tempo, PlayerController controller)
    {
        foreach (object o in GlitchProof(player, cam, controller)) yield return o;

        // a) kalabalikta kontrast: kahraman merkezde, dusmanlar 1,9 birim halkada; flas ve olay efekti yokken
        foreach (object o in FreshCrowd(root, controller, 8)) yield return o;
        var kinds = new SortedDictionary<string, int>();
        foreach (EnemyBase e in Living())
        {
            kinds.TryGetValue(TypeName(e), out int n);
            kinds[TypeName(e)] = n + 1;
        }
        var text = new StringBuilder();
        foreach (KeyValuePair<string, int> k in kinds) text.Append(k.Key).Append(' ').Append(k.Value).Append("; ");
        metrics["kalabalikTurler"] = text.ToString();
        if (!kinds.ContainsKey("Warden")) problems.Add("kalabalikta Muhafiz yok: pelerin olculmedi");
        for (int tier = 0; tier <= 3; tier++)
        {
            SliceState.lockedTier = tier;
            float began = Time.unscaledTime;
            while (Time.unscaledTime - began < 2.5f) yield return Keep(controller);
            // Muhafizlar en yakin yerlere: kahramanla karisma durumu bilerek kurulur.
            List<EnemyBase> all = Living();
            all.Sort((a, b) => string.CompareOrdinal(TypeName(b), TypeName(a)));
            if (all.Count > 8) all.RemoveRange(8, all.Count - 8);
            Surround(player, all, 1.9f);
            for (int i = 0; i < 4; i++) yield return Keep(controller);
            metrics["kalabalikT" + tier] = string.Format(CultureInfo.InvariantCulture,
                "{0} dusman, surucu {1:0.000}, glitch {2:0.00}, dalga {3}", all.Count, tempo.SmoothTier, AstralGlitch.Strength, AstralBreakWave.Active);
            HeroContrast(cam, tempo, "kalabalik_T" + tier);
        }

        // b) dort turde olum: gercek TakeDamage. Kare adindaki ms, olumden sonra gecen GERCEK suredir.
        SliceState.lockedTier = 1;
        foreach (object o in FreshCrowd(root, controller, 8)) yield return o;
        AstralVfxDirector director = AstralVfxDirector.Instance;
        foreach (string kind in new[] { "Melee", "Duelist", "Warden", "Assassin" })
        {
            EnemyBase target = Living().Find(e => TypeName(e) == kind);
            if (target == null)
            {
                problems.Add("olum: " + kind + " bulunamadi (denenmedi)");
                continue;
            }
            for (int i = 0; i < 40; i++) yield return Keep(controller);
            if (target == null || target.IsDying)
            {
                problems.Add("olum: " + kind + " beklerken oldu (denenmedi)");
                continue;
            }
            Surround(player, new List<EnemyBase> { target }, 2.2f); // kadrajda kalsin
            for (int i = 0; i < 3; i++) yield return Keep(controller);
            Vector3 at = target.transform.position;
            int before = director.SealBreakCount;
            float start = Time.unscaledTime;
            target.TakeDamage(100000f);
            int shots = 0;
            while (Time.unscaledTime - start < 0.85f)
            {
                int ms = Mathf.RoundToInt((Time.unscaledTime - start) * 1000f);
                SaveNear(cam, at, $"olum_{kind}_{shots:00}_{ms:000}ms.png");
                shots++;
                yield return Keep(controller);
            }
            metrics["olum_" + kind] = shots + " kare, patlama " + (director.SealBreakCount - before);
            if (director.SealBreakCount == before) problems.Add("olum: " + kind + " muhur patlamasi cizmedi");
        }

        // c) kalabalikta hizli art arda bes olum (yaklasik 90 ms arayla)
        foreach (object o in FreshCrowd(root, controller, 8)) yield return o;
        Surround(player, Living(), 2.6f);
        for (int i = 0; i < 10; i++) yield return Keep(controller);
        int chainBefore = director.SealBreakCount, killed = 0, chainShots = 0, peakAlive = 0;
        float chainStart = Time.unscaledTime, nextKill = chainStart;
        while (Time.unscaledTime - chainStart < 3.2f)
        {
            if (killed < 5 && Time.unscaledTime >= nextKill)
            {
                List<EnemyBase> left = Living();
                if (left.Count > 0)
                {
                    left[0].TakeDamage(100000f);
                    killed++;
                }
                nextKill = Time.unscaledTime + 0.09f;
            }
            peakAlive = Mathf.Max(peakAlive, director.Batch != null ? director.Batch.AliveCount : 0);
            int ms = Mathf.RoundToInt((Time.unscaledTime - chainStart) * 1000f);
            Save(cam, $"zincir_{chainShots:00}_{ms:0000}ms.png");
            chainShots++;
            yield return Keep(controller);
        }
        metrics["artArdaOlum"] = string.Format(CultureInfo.InvariantCulture, "{0} olum, {1} patlama, {2} kare, havuzda en cok {3}/320 oge",
            killed, director.SealBreakCount - chainBefore, chainShots, peakAlive);
        if (killed < 5) problems.Add("art arda olum: yalniz " + killed + " dusman oldurulebildi");
    }

    // Sahne kamerasinin 4K karesinden yakin kirpim: ekran gecisleri ve post aynen calisir.
    private static void SaveNear(Camera cam, Vector3 gameplay, string name, int size = 640)
    {
        Texture2D full = AssetStudioCapture.CaptureTexture(cam, 3840, 2160, 0);
        Vector3 world = new Vector3(gameplay.x, gameplay.y, Iso3DSettings.DepthForY(gameplay.y)) + Iso3DSettings.Tilt * Vector3.up;
        Vector3 vp = cam.WorldToViewportPoint(world);
        int x = Mathf.Clamp(Mathf.RoundToInt(vp.x * full.width) - size / 2, 0, full.width - size);
        int y = Mathf.Clamp(Mathf.RoundToInt(vp.y * full.height) - size / 2, 0, full.height - size);
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.SetPixels(full.GetPixels(x, y, size, size));
        t.Apply(false);
        File.WriteAllBytes(Out + "/" + name, t.EncodeToPNG());
        UnityEngine.Object.Destroy(full);
        UnityEngine.Object.Destroy(t);
    }

    /// <summary>
    /// StepRing: EnvInlay kullanir ama kanal verisi yoktur. T0-T3'te yakin kare (kanal acik/kapali, ayni an, Bloom kapali).
    /// Halkanin pikselleri renderer gizlenince degisen piksellerdir; kanal acilinca onlarin degismemesi gerekir.
    /// </summary>
    private static IEnumerable StepRing(Camera cam, PlayerCombat player, AstralTempoDriver tempo, PlayerController controller)
    {
        MovePlayer(player, player.GetComponent<Rigidbody2D>(), new Vector3(8.5f, 2f, player.transform.position.z));
        var rings = new List<Renderer>();
        Renderer inlay = null;
        int inlayWithChannel = 0, inlayWithAcross = 0, ringWithChannel = 0, ringWithAcross = 0;
        foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            MeshFilter filter = r.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null) continue;
            bool step = r.name.StartsWith("StepRing", StringComparison.Ordinal) || (r.transform.parent != null && r.transform.parent.name.StartsWith("StepRing", StringComparison.Ordinal));
            bool line = r.name.StartsWith("Inlay_astral_slice", StringComparison.Ordinal) || (r.transform.parent != null && r.transform.parent.name.StartsWith("Inlay_astral_slice", StringComparison.Ordinal));
            if (!step && !line) continue;
            bool channel = mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord2);
            bool across = mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord3);
            if (step)
            {
                rings.Add(r);
                if (channel) ringWithChannel++;
                if (across) ringWithAcross++;
            }
            else
            {
                inlay = r;
                if (channel) inlayWithChannel++;
                if (across) inlayWithAcross++;
            }
        }
        string mode = "EnvInlay yok";
        if (inlay != null)
            foreach (Material m in inlay.sharedMaterials)
                if (m != null && m.HasProperty("_TempoChannel") && m.GetFloat("_TempoChannel") > 0f)
                    mode = "_TempoChannel " + m.GetFloat("_TempoChannel").ToString("0", CultureInfo.InvariantCulture);
        metrics["kanalAglari"] = $"Inlay UV2 {inlayWithChannel}, UV3 {inlayWithAcross}; StepRing {rings.Count} renderer, UV2 {ringWithChannel}, UV3 {ringWithAcross}; {mode} (durgun birlestirme kanal ekleyebilir)";
        if (rings.Count == 0)
        {
            problems.Add("StepRing bulunamadi (olculmedi)");
            yield break;
        }
        // Uc halka var: kulede 1,0, iki burcta 0,62 olcek. Ortak sinir arenanin ortasina duser, o yuzden yalniz kuledeki (en buyuk).
        Renderer ring = rings[0];
        foreach (Renderer r in rings)
            if (r.bounds.size.sqrMagnitude > ring.bounds.size.sqrMagnitude) ring = r;
        Bounds bounds = ring.bounds;
        UnityEngine.Rendering.ShadowCastingMode shadows = ring.shadowCastingMode;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // golge farki maskeye girmesin
        metrics["stepRingSecilen"] = $"{ring.name} konum {bounds.center} boyut {bounds.size}";
        int worstChanged = 0, fewest = int.MaxValue;
        var text = new StringBuilder();
        for (int tier = 0; tier <= 3; tier++)
        {
            SliceState.lockedTier = tier;
            float began = Time.unscaledTime;
            while (Time.unscaledTime - began < 3f) yield return Keep(controller);
            GameObject plain = Neutral("bloom");
            SaveWorld(cam, bounds.center, $"stepring_T{tier}_acik.png", 1400);
            AstralFeatures.Channels = false;
            tempo.Tick(0f);
            SaveWorld(cam, bounds.center, $"stepring_T{tier}_kapali.png", 1400);
            AstralFeatures.Channels = true;
            tempo.Tick(0f);
            ring.forceRenderingOff = true;
            SaveWorld(cam, bounds.center, $"stepring_T{tier}_halkasiz.png", 1400);
            ring.forceRenderingOff = false;
            var ringAa = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            UnityEngine.Rendering.Universal.AntialiasingMode ringAaBefore = ringAa.antialiasing;
            ringAa.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
            SaveWorld(cam, bounds.center, $"stepring_T{tier}_acik_smaasiz.png", 1400);
            AstralFeatures.Channels = false;
            tempo.Tick(0f);
            SaveWorld(cam, bounds.center, $"stepring_T{tier}_kapali_smaasiz.png", 1400);
            AstralFeatures.Channels = true;
            tempo.Tick(0f);
            ringAa.antialiasing = ringAaBefore;
            UnityEngine.Object.DestroyImmediate(plain);
            Texture2D onRaw = Load($"stepring_T{tier}_acik_smaasiz.png"), offRaw = Load($"stepring_T{tier}_kapali_smaasiz.png");
            Color32[] ra = onRaw.GetPixels32(), rb = offRaw.GetPixels32();
            int brighterRaw = 0;

            Texture2D on = Load($"stepring_T{tier}_acik.png"), off = Load($"stepring_T{tier}_kapali.png"), hidden = Load($"stepring_T{tier}_halkasiz.png");
            Color32[] a = on.GetPixels32(), b = off.GetPixels32(), c = hidden.GetPixels32();
            int ringPixels = 0, changed = 0, brighter = 0;
            for (int i = 0; i < a.Length; i++)
            {
                if (!Differs(a[i], c[i])) continue; // iki karede de kanal acik: maske kanaldan bagimsiz
                ringPixels++;
                if (Differs(a[i], b[i])) changed++;
                if (Luma(a[i]) - Luma(b[i]) > 0.01f) brighter++;
                if (Luma(ra[i]) - Luma(rb[i]) > 0.01f) brighterRaw++;
            }
            foreach (Texture2D t in new[] { onRaw, offRaw }) UnityEngine.Object.Destroy(t);
            foreach (Texture2D t in new[] { on, off, hidden }) UnityEngine.Object.Destroy(t);
            worstChanged = Mathf.Max(worstChanged, brighter);
            fewest = Mathf.Min(fewest, ringPixels);
            text.Append($"T{tier}: halka px {ringPixels}, kanal acilinca degisen {changed}, parlayan {brighter} (SMAA kapaliyken {brighterRaw}); ");
        }
        metrics["stepRing"] = text.ToString() + "(kapali kademede StepRing eski kademe isimasiyla parlar: degisen > 0, parlayan 0 beklenir)";
        ring.shadowCastingMode = shadows;
        if (fewest < 1000) problems.Add("StepRing olcumu gecersiz: halka gizlenince yalniz " + fewest + " px degisti");
        else if (worstChanged > 0) problems.Add("StepRing: kanal acikken " + worstChanged + " halka pikseli parladi");
        // Yansimanin onu ve ustu: T0-T3 Bloom acik/kapali kare; kahraman uc yerde, biri parlak izin ustune denk gelsin.
        foreach (float px in new[] { 8.5f, 7.6f, 6.8f })
        {
            MovePlayer(player, player.GetComponent<Rigidbody2D>(), new Vector3(px, 2f, player.transform.position.z));
            for (int tier = 1; tier <= 3; tier += 2)
            {
                SliceState.lockedTier = tier;
                float began = Time.unscaledTime;
                while (Time.unscaledTime - began < 2.5f) yield return Keep(controller);
                string label = string.Format(CultureInfo.InvariantCulture, "yansima_x{0:00}_T{1}", px * 10f, tier);
                Save(cam, label + "_bloom.png");
                GameObject flat = Neutral("bloom");
                Save(cam, label + "_bloomsuz.png");
                UnityEngine.Object.DestroyImmediate(flat);
                HeroContrast(cam, tempo, label);
            }
        }
        MovePlayer(player, player.GetComponent<Rigidbody2D>(), new Vector3(8.5f, 2f, player.transform.position.z));
        SliceState.lockedTier = 1;
        for (int i = 0; i < 60; i++) yield return Keep(controller);
    }

    // Dunya noktasi cevresinden 4K kirpim.
    private static void SaveWorld(Camera cam, Vector3 world, string name, int size)
    {
        UnityEngine.Rendering.VolumeManager.instance.Update(cam.transform,
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).volumeLayerMask);
        Texture2D full = AssetStudioCapture.CaptureTexture(cam, 3840, 2160, 0);
        Vector3 vp = cam.WorldToViewportPoint(world);
        int x = Mathf.Clamp(Mathf.RoundToInt(vp.x * full.width) - size / 2, 0, full.width - size);
        int y = Mathf.Clamp(Mathf.RoundToInt(vp.y * full.height) - size / 2, 0, full.height - size);
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.SetPixels(full.GetPixels(x, y, size, size));
        t.Apply(false);
        File.WriteAllBytes(Out + "/" + name, t.EncodeToPNG());
        UnityEngine.Object.Destroy(full);
        UnityEngine.Object.Destroy(t);
    }

    private const string KitFolder = "Assets/_Project/Art/Generated/Environment/astral_gothic";

    // Olcum modeli: FBX + manifest malzemesi (bellekte). Bilesen kopyasini alinca sablon silinir.
    private static GameObject ForegroundTemplate(string module, Material material)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder + "/Models/" + module + ".fbx");
        if (model == null) return null;
        GameObject go = UnityEngine.Object.Instantiate(model);
        go.hideFlags = HideFlags.DontSave;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            var slots = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < slots.Length; i++) slots[i] = material;
            r.sharedMaterials = slots;
        }
        return go;
    }

    private static IEnumerable Foreground(Camera cam, PlayerController controller)
    {
        AstralForeground existing = AstralForeground.Instance;
        metrics["onPlanBileseni"] = existing != null ? "sahnede var (slice)" : "sahnede yok: gecici kuruldu";
        GameObject host = null;
        AstralForeground fg = existing;
        if (fg == null)
        {
            Material material = null;
            string manifest = KitFolder + "/astral_gothic.env.json";
            if (File.Exists(manifest) && AssetStudioBridge.Json.Parse(File.ReadAllText(manifest)) is Dictionary<string, object> kit)
                foreach (object item in AssetStudioBridge.Json.List(kit, "materials"))
                    if (item is Dictionary<string, object> record && AssetStudioBridge.Json.Str(record, "shader") == "foreground")
                    {
                        var warnings = new List<string>();
                        material = new Material(Shader.Find("TempoBlade/AstralForeground")) { hideFlags = HideFlags.DontSave };
                        VfxMaterialBinder.Apply(material, "foreground", record, KitFolder, warnings);
                        if (warnings.Count > 0) problems.Add("on plan malzemesi: " + string.Join("; ", warnings));
                        break;
                    }
            GameObject left = material != null ? ForegroundTemplate("Fore_L_Bough", material) : null;
            GameObject right = material != null ? ForegroundTemplate("Fore_R_Crystal", material) : null;
            if (left == null || right == null)
            {
                problems.Add("on plan: model ya da malzeme yok (olculmedi)");
                yield break;
            }
            host = new GameObject("Foreground olcum") { hideFlags = HideFlags.DontSave };
            host.SetActive(false);
            fg = host.AddComponent<AstralForeground>();
            fg.leftPrefab = left;
            fg.rightPrefab = right;
            host.SetActive(true);
            UnityEngine.Object.DestroyImmediate(left);
            UnityEngine.Object.DestroyImmediate(right);
        }

        int cameraWas = SliceState.cameraIndex;
        bool diagonalWas = SliceState.diagonal;
        float worst = 0f;
        for (int c = 0; c <= SliceState.CameraAngles.Length; c++)
        {
            SliceState.diagonal = c == SliceState.CameraAngles.Length;
            SliceState.cameraIndex = SliceState.diagonal ? 1 : c;
            if (SliceRoot.Instance != null) SliceRoot.Instance.NotifyLook();
            string label = SliceState.diagonal ? "capraz35" : SliceState.CameraAngles[c].ToString(CultureInfo.InvariantCulture);
            foreach (int height in new[] { 1080, 1200 })
            {
                string shape = height == 1080 ? "16x9" : "16x10";
                cam.aspect = 1920f / height;
                float began = Time.unscaledTime;
                while (Time.unscaledTime - began < 4f && (Time.unscaledTime - began < 0.6f || fg.Fade(false) < 0.99f || fg.Fade(true) < 0.99f))
                    yield return Keep(controller);
                string on = $"onplan_{label}_{shape}.png", off = $"onplan_{label}_{shape}_kapali.png";
                AstralCheck(AssetStudioCapture.CaptureCamera(cam, 1920, height, Out + "/" + on, 0));
                AstralFeatures.Foreground = false;
                for (int i = 0; i < 2; i++) yield return Keep(controller);
                AstralFeatures.Foreground = true;
                // Hareketli sahnede iki kare arasi fark karisir: alan ayni karede gizlenerek olculur.
                foreach (Renderer r in fg.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                AstralCheck(AssetStudioCapture.CaptureCamera(cam, 1920, height, Out + "/" + off, 0));
                string pairOn = $"onplan_{label}_{shape}_cift.png";
                foreach (Renderer r in fg.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                yield return Keep(controller);
                began = Time.unscaledTime;
                while (Time.unscaledTime - began < 3f && (fg.Fade(false) < 0.99f || fg.Fade(true) < 0.99f)) yield return Keep(controller);
                float left01 = fg.Fade(false), right01 = fg.Fade(true);
                AstralCheck(AssetStudioCapture.CaptureCamera(cam, 1920, height, Out + "/" + pairOn, 0));
                foreach (Renderer r in fg.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                AstralCheck(AssetStudioCapture.CaptureCamera(cam, 1920, height, Out + "/" + off, 0));
                foreach (Renderer r in fg.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                float area = ChangedShare(pairOn, off);
                worst = Mathf.Max(worst, area);
                metrics["onplan_" + label + "_" + shape] = string.Format(CultureInfo.InvariantCulture,
                    "ekranin %{0:0.00}; sol {1:0.00}, sag {2:0.00} gorunur", area * 100f, left01, right01);
                if (left01 < 0.99f || right01 < 0.99f) problems.Add($"on plan {label} {shape}: parca tam gorunur degildi, alan eksik olculdu");
            }
        }
        cam.aspect = 1920f / 1080f;
        SliceState.cameraIndex = cameraWas;
        SliceState.diagonal = diagonalWas;
        if (SliceRoot.Instance != null) SliceRoot.Instance.NotifyLook();
        metrics["onplanEnGenis"] = string.Format(CultureInfo.InvariantCulture, "%{0:0.00} (sinir %8)", worst * 100f);
        if (worst > 0.08f) problems.Add("on plan alani sinirin ustunde");
        if (worst < 0.001f) problems.Add("on plan hic cizilmedi (olcum gecersiz)");

        // Solma: sol parcanin altindaki bir zemin noktasi korunur; parca sonmeli, birakilinca geri gelmeli.
        for (int i = 0; i < 90; i++) yield return Keep(controller);
        float shownLeft = fg.Fade(false), shownRight = fg.Fade(true);
        var plane = new Plane(Iso3DSettings.Tilt * Vector3.up, Vector3.zero);
        Ray ray = cam.ViewportPointToRay(new Vector3(0.07f, 0.09f, 0f));
        if (plane.Raycast(ray, out float enter))
        {
            Vector3 g = ray.GetPoint(enter);
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < 1f)
            {
                fg.Protect(new Vector2(g.x, g.y));
                yield return Keep(controller);
            }
            float hiddenLeft = fg.Fade(false), otherRight = fg.Fade(true);
            fg.Protect(new Vector2(g.x, g.y));
            Save(cam, "onplan_solmus.png");
            start = Time.unscaledTime;
            while (Time.unscaledTime - start < 1.5f) yield return Keep(controller);
            metrics["onplanSolma"] = string.Format(CultureInfo.InvariantCulture,
                "once sol {0:0.00} sag {1:0.00}; sol altta korunan nokta varken sol {2:0.00} sag {3:0.00}; birakilinca sol {4:0.00}",
                shownLeft, shownRight, hiddenLeft, otherRight, fg.Fade(false));
            if (shownLeft > 0.99f && hiddenLeft > 0.01f) problems.Add("on plan: korunan nokta varken sol parca sonmedi");
        }
        else problems.Add("on plan: solma noktasi bulunamadi (olculmedi)");
        if (host != null) UnityEngine.Object.Destroy(host);
    }

    private static float ChangedShare(string a, string b)
    {
        Texture2D x = Load(a), y = Load(b);
        Color32[] p = x.GetPixels32(), q = y.GetPixels32();
        int changed = 0;
        for (int i = 0; i < Mathf.Min(p.Length, q.Length); i++)
            if (Mathf.Abs(p[i].r - q[i].r) > 6 || Mathf.Abs(p[i].g - q[i].g) > 6 || Mathf.Abs(p[i].b - q[i].b) > 6) changed++;
        float share = changed / (float)Mathf.Max(1, p.Length);
        UnityEngine.Object.Destroy(x);
        UnityEngine.Object.Destroy(y);
        return share;
    }

    private static void MovePlayer(PlayerCombat player, Rigidbody2D body, Vector3 to)
    {
        player.transform.position = to;
        if (body != null) body.position = to;
    }

    // Iki kirpimda farkli piksel sayisi ve izin ortalama parlaklik artisi (sRGB).
    private static int TrailDelta(Texture2D with, Texture2D without, out float lift)
    {
        Color32[] a = with.GetPixels32(), b = without.GetPixels32();
        int changed = 0;
        double sum = 0.0;
        for (int i = 0; i < a.Length; i++)
        {
            int d = Mathf.Max(Mathf.Abs(a[i].r - b[i].r), Mathf.Max(Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b)));
            if (d <= 20) continue;
            changed++;
            sum += (0.2126 * (a[i].r - b[i].r) + 0.7152 * (a[i].g - b[i].g) + 0.0722 * (a[i].b - b[i].b)) / 255.0;
        }
        lift = changed > 0 ? (float)(sum / changed) : 0f;
        return changed;
    }

    private static Material FindFloor()
    {
        foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.shader != null && m.shader.name == "TempoBlade/AstralFloor") return m;
        return null;
    }

    private static object Keep(PlayerController controller)
    {
        if (controller != null) controller.IsInvulnerable = true;
        return null;
    }

    private static Vector2 Nearest(PlayerCombat player)
    {
        Vector2 at = player.transform.position;
        Vector2 best = Vector2.right;
        float distance = float.MaxValue;
        foreach (EnemyBase e in UnityEngine.Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Exclude))
        {
            Vector2 d = (Vector2)e.transform.position - at;
            if (d.sqrMagnitude >= distance || d.sqrMagnitude < 0.01f) continue;
            distance = d.sqrMagnitude;
            best = d.normalized;
        }
        return best;
    }

    // ------------------------------------------------------------------ goruntu

    private static void Save(Camera cam, string name)
    {
        // Ayni karede birden cok yakalama: Volume yigini elle guncellenmezse yeni Volume uygulanmaz.
        UnityEngine.Rendering.VolumeManager.instance.Update(cam.transform,
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam).volumeLayerMask);
        AstralCheck(AssetStudioCapture.CaptureCamera(cam, 1920, 1080, Out + "/" + name, 0));
    }

    private static void AstralCheck(AssetStudioCapture.CaptureInfo info)
    {
        if (!info.ok) problems.Add("goruntu alinamadi: " + info.error);
    }

    private static Texture2D Crop(Camera cam, Vector3 gameplay, int w, int h)
    {
        Texture2D full = AssetStudioCapture.CaptureTexture(cam, 1920, 1080, 0);
        Vector3 world = new Vector3(gameplay.x, gameplay.y, Iso3DSettings.DepthForY(gameplay.y)) + Iso3DSettings.Tilt * Vector3.up;
        Vector3 vp = cam.WorldToViewportPoint(world);
        int x = Mathf.Clamp(Mathf.RoundToInt(vp.x * full.width) - w / 2, 0, full.width - w);
        int y = Mathf.Clamp(Mathf.RoundToInt(vp.y * full.height) - h / 2, 0, full.height - h);
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels(full.GetPixels(x, y, w, h));
        t.Apply(false);
        UnityEngine.Object.Destroy(full);
        return t;
    }

    // Ayni kamera, yalniz bu cekim icin dar gorus acisi: sahne renderer'i, post ve ekran gecisleri aynen calisir.
    private static void Close(Camera cam, Vector3 gameplay, string name)
    {
        Vector3 position = cam.transform.position;
        Quaternion rotation = cam.transform.rotation;
        float fov = cam.fieldOfView;
        Vector3 world = new Vector3(gameplay.x, gameplay.y, Iso3DSettings.DepthForY(gameplay.y)) + Iso3DSettings.Tilt * Vector3.up;
        // IsoStage cizimden once kamerayi yeniden yerlestirir; bu yuzden tam kare alinip yuksek cozunurlukte kirpilir.
        Texture2D full = AssetStudioCapture.CaptureTexture(cam, 3840, 2160, 0);
        Vector3 vp = cam.WorldToViewportPoint(world);
        const int size = 900;
        int x = Mathf.Clamp(Mathf.RoundToInt(vp.x * full.width) - size / 2, 0, full.width - size);
        int y = Mathf.Clamp(Mathf.RoundToInt(vp.y * full.height) - size / 2, 0, full.height - size);
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.SetPixels(full.GetPixels(x, y, size, size));
        t.Apply(false);
        File.WriteAllBytes(Out + "/" + name, t.EncodeToPNG());
        UnityEngine.Object.Destroy(full);
        UnityEngine.Object.Destroy(t);
        cam.transform.SetPositionAndRotation(position, rotation);
        cam.fieldOfView = fov;
    }

    private static void Grid(List<Texture2D> frames, int columns, string name)
    {
        if (frames.Count == 0) return;
        int w = frames[0].width, h = frames[0].height;
        int rows = (frames.Count + columns - 1) / columns;
        var grid = new Texture2D(w * columns, h * rows, TextureFormat.RGBA32, false);
        grid.SetPixels32(new Color32[w * columns * h * rows]);
        for (int i = 0; i < frames.Count; i++)
        {
            grid.SetPixels32(i % columns * w, (rows - 1 - i / columns) * h, w, h, frames[i].GetPixels32());
            UnityEngine.Object.Destroy(frames[i]);
        }
        grid.Apply(false);
        File.WriteAllBytes(Out + "/" + name, grid.EncodeToPNG());
        UnityEngine.Object.Destroy(grid);
    }

    private static void Finish()
    {
        if (finished) return;
        finished = true;
        EditorApplication.update -= Tick;
        Time.captureFramerate = 0;
        if (errors > 0) problems.Add(errors + " hata: " + string.Join(" | ", errorSamples));
        bool ok = problems.Count == 0;
        var sb = new StringBuilder("{\"step\":\"VfxSlicePlay\",\"ok\":" + (ok ? "true" : "false"));
        foreach (KeyValuePair<string, string> m in metrics)
            sb.Append(',').Append(AssetStudioBridge.Json.Quote(m.Key)).Append(':').Append(AssetStudioBridge.Json.Quote(m.Value));
        sb.Append(",\"problems\":").Append(AssetStudioBridge.Json.Array(problems)).Append('}');
        AssetStudioCapture.Result(sb.ToString());
        EditorApplication.Exit(ok ? 0 : 3);
    }
}
