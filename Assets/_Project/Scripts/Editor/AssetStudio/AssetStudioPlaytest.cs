using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Asset Studio Play Mode kaniti (IZOLE kopyada, batchmode; gercek projede calistirilmaz):
///   isolated.py run --method AssetStudioPlaytest.StartBatch --no-quit --expect-result -- -tbPlaytest
///
/// Play'e girer (proje her zaman MainMenu'den baslatir), menunun ve Hub'in kendi giris metotlariyla Gameplay'e gecer
/// (MainMenuManager.StartGame -> HubManager.StartRun), oyuncu dogunca uretilmis WeaponSO'lari sirayla
/// PlayerCombat.EquipWeapon ile takar ve her biri icin GERCEK saldiri kapisindan (PlayerActionDriver.Request; girdi
/// isleyicisinin cagirdigi yol) art arda saldirir. Oynanis kodu degismez; surucu yalniz genel API'leri cagirir ve
/// gozler. Olcer ve TB_RESULT ile raporlar:
///   - soket kuruldu mu, hangi prefab takildi, eski Hero_Sword gizlendi mi,
///   - HeroAnimatorDriver'in sectigi klip (bireysel / tur / ortak) ve uygulanan hiz carpani,
///   - mekanik darbe ani (ActionTimeline: etkin evreye giris) ile klibin darbe karesi arasindaki fark (ms),
///   - BladeSweep vurusu (PlayerCombat.OnAttackHit) oldu mu, kirilma surucusunun degeri,
///   - hata / istisna sayisi.
/// Her saldirida oyunun kendi kamerasindan (IsoStage) uc goruntu: hazirlik, darbe, sonrasi.
/// Katalogdaki applyTypeDefaults anahtari KAPALI beklenir: uretilmis silahlar adlariyla eslesir; mevcut Weapon_Starter
/// eski kilici gostermeli ve Asset Studio klibi OYNATMAMALIDIR. Ayni silah ikinci kez, anahtar YALNIZ BELLEKTE acilarak
/// denenir (varlik kirletilmez, kaydedilmez; tur sonunda geri kapatilir). Sonda Tempo kademesi taramasi: _Fracture tabani.
/// Test duzenegi: Enemy_Dummy hedefi dogurur, diger dusmanlari kapatir, oyuncuyu hasar almaz yapar ve zamani kare
/// basina 1/120 sn'ye sabitler (Time.captureFramerate) -- hepsi yalniz bu Play oturumunda, varliklara yazilmaz.
/// </summary>
[InitializeOnLoad]
public static class AssetStudioPlaytest
{
    private const string Flag = "-tbPlaytest";
    private const string ScenePath = "Assets/_Project/Scenes/Gameplay.unity";
    private const string DummyPrefabPath = "Assets/_Project/Prefabs/Enemies/Enemy_Dummy.prefab";
    private const string WeaponSOFolder = "Assets/_Project/ScriptableObjects/Weapons/Generated";
    public const string ReportPath = "Docs/AssetStudio/raporlar/unity-playtest.json";
    private const int CaptureFps = 120;
    private const int AttacksPerWeapon = 3;

    private static IEnumerator routine;
    private static double startedAt;
    private static int errorCount, exceptionCount, warningCount, rigErrorCount;
    private static readonly List<object> errorSamples = new List<object>();
    private static readonly Dictionary<string, object> report = new Dictionary<string, object>();
    private static readonly List<object> weaponReports = new List<object>();
    private static readonly List<object> files = new List<object>();
    private static readonly List<object> notes = new List<object>();
    private static bool finished;
    private static bool catalogSwitchAtStart;
    private static bool catalogSwitchTouched;

    private class Round
    {
        public WeaponSO weapon;
        public string label;          // rapor ve dosya adi
        public bool typeDefaultsOn;   // katalog anahtari (yalniz bellekte)
        public string expectVisual;   // beklenen katalog girisi; null = eski kilic
    }

    static AssetStudioPlaytest()
    {
        if (!Application.isBatchMode || !HasArg(Flag)) return;
        EditorApplication.playModeStateChanged += OnState;
        Application.logMessageReceived += OnLog;
        if (EditorApplication.isPlaying) Begin(); // alan yeniden yuklenince zaten Play'deysek
    }

    /// <summary>-executeMethod girisi. -quit VERILMEZ (isolated.py --no-quit); cikisi surucu yapar.</summary>
    public static void StartBatch()
    {
        if (!Application.isBatchMode || !HasArg(Flag))
        {
            Debug.LogError("AssetStudioPlaytest yalniz batchmode'da ve " + Flag + " argumaniyla calisir.");
            EditorApplication.Exit(1);
            return;
        }
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); // kaydedilmez
        EditorApplication.EnterPlaymode();
    }

    private static void OnState(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.EnteredPlayMode) Begin();
    }

    private static void Begin()
    {
        if (routine != null) return;
        startedAt = EditorApplication.timeSinceStartup;
        routine = Scenario();
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (finished) return;
        try
        {
            if (EditorApplication.timeSinceStartup - startedAt > 420.0)
            {
                notes.Add("zaman asimi: senaryo 420 sn'de bitmedi");
                Finish(false);
                return;
            }
            if (!routine.MoveNext()) Finish(true);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            notes.Add("surucu istisnasi: " + e.GetType().Name + ": " + e.Message);
            Finish(false);
        }
    }

    private static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (condition != null && condition.StartsWith("TB_RESULT")) return;
        if (type == LogType.Warning) { warningCount++; return; }
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        // Test duzeneginin kendi yan etkisi: kapatilan oda dusmanlarinda oyun kodu coroutine baslatmak ister.
        if (type == LogType.Error && condition != null && condition.StartsWith("Coroutine couldn't be started") && condition.Contains("is inactive"))
        {
            rigErrorCount++;
            return;
        }
        if (type == LogType.Exception) exceptionCount++; else errorCount++;
        if (errorSamples.Count < 20)
        {
            string first = stackTrace != null ? stackTrace.Split('\n').FirstOrDefault(l => l.Trim().Length > 0) : null;
            errorSamples.Add($"[{type}] {condition}" + (string.IsNullOrEmpty(first) ? "" : " @ " + first.Trim()));
        }
    }

    // ------------------------------------------------------------------ senaryo

    private static IEnumerator Scenario()
    {
        report["schema"] = "tb.unity-playtest/1";
        report["generatedAt"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        report["unity"] = Application.unityVersion;
        report["graphics"] = SystemInfo.graphicsDeviceType.ToString();
        report["scene"] = ScenePath;

        // 0) Gercek akis: proje Play'i her zaman MainMenu'den baslatir (StartSceneBootstrap). Menunun ve Hub'in kendi
        //    giris metotlariyla Gameplay'e gecilir (MainMenuManager.StartGame -> HubManager.StartRun).
        var flow = new List<object>();
        report["flow"] = flow;
        double t0 = EditorApplication.timeSinceStartup;
        bool pressedMenu = false, pressedHub = false;
        double sceneSince = EditorApplication.timeSinceStartup;
        string lastScene = null;
        while (EditorApplication.timeSinceStartup - t0 < 60.0)
        {
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (scene != lastScene)
            {
                lastScene = scene;
                sceneSince = EditorApplication.timeSinceStartup;
                flow.Add($"sahne: {scene} (t+{EditorApplication.timeSinceStartup - startedAt:0.0} sn)");
            }
            if (scene == "Gameplay") break;
            // Sahne oturduktan 1.5 sn sonra bas (yoneticiler Start'ini bitirsin).
            bool settled = EditorApplication.timeSinceStartup - sceneSince > 1.5;
            if (scene == "MainMenu" && settled && !pressedMenu)
            {
                var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuManager>();
                if (menu != null) { pressedMenu = true; flow.Add("MainMenuManager.StartGame()"); menu.StartGame(); }
            }
            else if (scene == "Hub" && settled && !pressedHub)
            {
                var hub = UnityEngine.Object.FindAnyObjectByType<HubManager>();
                if (hub != null) { pressedHub = true; flow.Add("HubManager.StartRun()"); hub.StartRun(); }
            }
            yield return null;
        }
        if (lastScene != "Gameplay") { notes.Add($"Gameplay sahnesine gecilemedi (son sahne: {lastScene})"); yield break; }

        // 1) Oyuncu dogsun.
        PlayerCombat combat = null;
        t0 = EditorApplication.timeSinceStartup;
        while (combat == null && EditorApplication.timeSinceStartup - t0 < 30.0)
        {
            combat = UnityEngine.Object.FindAnyObjectByType<PlayerCombat>();
            yield return null;
        }
        if (combat == null) { notes.Add("oyuncu 30 sn icinde dogmadi (PlayerCombat yok)"); yield break; }
        foreach (object o in WaitFrames(45)) yield return o;

        Time.captureFramerate = CaptureFps; // deterministik zaman: kare basina 1/120 sn
        report["captureFramerate"] = CaptureFps;

        PlayerController controller = combat.GetComponent<PlayerController>();
        Rigidbody2D body = combat.GetComponent<Rigidbody2D>();
        HeroAnimatorDriver heroDriver = UnityEngine.Object.FindAnyObjectByType<HeroAnimatorDriver>();
        CombatAnimationPlayer clipPlayer = heroDriver != null ? heroDriver.GetComponent<CombatAnimationPlayer>() : null;
        HeroWeaponSocket socket = heroDriver != null ? heroDriver.GetComponent<HeroWeaponSocket>() : null;
        WeaponFractureDriver fracture = heroDriver != null ? heroDriver.GetComponent<WeaponFractureDriver>() : null;
        PlayerActionDriver actionDriver = PlayerActionDriver.EnsureFor(combat.gameObject);

        report["player"] = new Dictionary<string, object>
        {
            ["name"] = combat.gameObject.name,
            ["heroAnimatorDriver"] = heroDriver != null,
            ["combatAnimationPlayer"] = clipPlayer != null,
            ["heroWeaponSocket"] = socket != null,
            ["weaponFractureDriver"] = fracture != null,
            ["animatorIsHuman"] = heroDriver != null && heroDriver.animator != null && heroDriver.animator.isHuman,
            ["startWeapon"] = combat.currentWeapon != null ? combat.currentWeapon.name : null,
            ["catalogLoaded"] = WeaponVisualCatalogSO.Instance != null,
            ["libraryLoaded"] = CombatAnimationLibrarySO.Instance != null,
            ["isoStageActive"] = IsoStage.Active,
        };
        if (heroDriver == null || clipPlayer == null || socket == null)
        {
            notes.Add("kahraman gorsel zinciri eksik (HeroAnimatorDriver / CombatAnimationPlayer / HeroWeaponSocket)");
            yield break;
        }

        Camera gameCam = FindGameCamera();
        report["cameras"] = Camera.allCameras.Select(c => (object)$"{c.name} (depth {c.depth}, fov {c.fieldOfView:0.#}, ortho {c.orthographic}, hedef {(c.targetTexture != null ? c.targetTexture.name : "ekran")})").ToList();
        report["captureCamera"] = gameCam != null ? gameCam.name : null;

        // 2) Test duzenegi: diger dusmanlar kapali, tek kukla hedef.
        Vector2 home = body != null ? body.position : (Vector2)combat.transform.position;
        Vector2 aim = Vector2.right;
        int disabled = 0;
        foreach (EnemyBase e in UnityEngine.Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Exclude))
        {
            e.gameObject.SetActive(false);
            disabled++;
        }
        var dummyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath);
        GameObject dummy = null;
        report["rig"] = new Dictionary<string, object> { ["disabledEnemies"] = disabled, ["dummyPrefab"] = dummyPrefab != null, ["home"] = V(home) };
        foreach (object o in WaitFrames(20)) yield return o;

        // 3) Silahlar.
        var weapons = new List<WeaponSO>();
        if (AssetDatabase.IsValidFolder(WeaponSOFolder))
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponSO", new[] { WeaponSOFolder }).OrderBy(g => AssetDatabase.GUIDToAssetPath(g), StringComparer.Ordinal))
            {
                var so = AssetDatabase.LoadAssetAtPath<WeaponSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (so != null) weapons.Add(so);
            }
        if (weapons.Count == 0) { notes.Add("uretilmis WeaponSO yok"); yield break; }
        WeaponVisualCatalogSO liveCatalog = WeaponVisualCatalogSO.Instance;
        catalogSwitchAtStart = liveCatalog != null && liveCatalog.applyTypeDefaults;
        report["catalogApplyTypeDefaultsAtStart"] = catalogSwitchAtStart;
        if (catalogSwitchAtStart) notes.Add("katalogda applyTypeDefaults ACIK geldi (KAPALI bekleniyordu)");
        // Buyuk kilic sablonunun (Weapon_Test) attackRate'i 1.1: sonraki saldirinin en erken yasal ani kombo penceresinden
        // sonra geldigi icin ikinci adima (Overhead) gecilemiyor. Bireysel klibin oyunda oynadigini gormek icin YALNIZ
        // BELLEKTE bir kopya (attackRate 0.6) ile ek tur; varlik degismez.
        var rounds = new List<Round>();
        foreach (WeaponSO w in weapons)
            rounds.Add(new Round { weapon = w, label = w.name, typeDefaultsOn = false, expectVisual = w.name.Substring("Weapon_Gen_".Length) });
        foreach (WeaponSO gs in weapons.Where(w => w.weaponType == WeaponType.Greatsword && w.name.StartsWith("Weapon_Gen_")).ToList())
        {
            WeaponSO clone = UnityEngine.Object.Instantiate(gs);
            clone.name = gs.name + " [bellek kopyasi, attackRate 0.6]";
            clone.attackRate = 0.6f;
            rounds.Add(new Round { weapon = clone, label = clone.name, typeDefaultsOn = false, expectVisual = gs.name.Substring("Weapon_Gen_".Length) });
        }
        // Mevcut baslangic silahi (Sword): anahtar KAPALIYKEN eski kilic ve Mixamo klipleri (oyunun bugunku gorunusu);
        // anahtar ACIKKEN (yalniz bellekte) tur varsayilani gorseli ve Asset Studio klipleri.
        var starter = AssetDatabase.LoadAssetAtPath<WeaponSO>("Assets/_Project/ScriptableObjects/Weapons/Weapon_Starter.asset");
        if (starter != null)
        {
            rounds.Add(new Round { weapon = starter, label = "Weapon_Starter", typeDefaultsOn = false, expectVisual = null });
            WeaponVisualCatalogSO.Entry def = liveCatalog != null ? liveCatalog.FindTypeDefault(starter.weaponType) : null;
            if (def != null)
                rounds.Add(new Round { weapon = starter, label = "Weapon_Starter_turVarsayilaniAcik", typeDefaultsOn = true, expectVisual = def.weaponId });
        }

        foreach (Round round in rounds)
        {
            WeaponSO weapon = round.weapon;
            var wrep = new Dictionary<string, object>
            {
                ["weaponSO"] = weapon.name, ["label"] = round.label, ["weaponName"] = weapon.weaponName, ["weaponType"] = weapon.weaponType.ToString(),
                ["applyTypeDefaults"] = round.typeDefaultsOn, ["expectedVisual"] = round.expectVisual,
            };
            weaponReports.Add(wrep);

            // Onceki eylem ve kombo penceresi bitsin.
            float idleSince = -1f;
            double guard = EditorApplication.timeSinceStartup;
            while (EditorApplication.timeSinceStartup - guard < 20.0)
            {
                bool busy = CombatCore.Actions.Hand.Running;
                if (busy) idleSince = -1f;
                else if (idleSince < 0f) idleSince = Time.time;
                else if (Time.time - idleSince > 1.3f) break;
                if (controller != null) controller.IsInvulnerable = true;
                yield return null;
            }

            // Konum: oyuncu yerinde, taze kukla onunde (onceki silah kuklayi oldurmus olabilir). Odanin sonradan dogurdugu
            // dusmanlar da kapatilir.
            float dist = weapon.weaponType == WeaponType.DualBlades ? 1.05f : 1.35f;
            if (body != null) { body.position = home; body.linearVelocity = Vector2.zero; }
            combat.transform.position = new Vector3(home.x, home.y, combat.transform.position.z);
            if (dummy != null) UnityEngine.Object.Destroy(dummy);
            foreach (EnemyBase e in UnityEngine.Object.FindObjectsByType<EnemyBase>(FindObjectsInactive.Exclude))
                if (dummy == null || e.gameObject != dummy) e.gameObject.SetActive(false);
            dummy = dummyPrefab != null ? UnityEngine.Object.Instantiate(dummyPrefab, home + aim * dist, Quaternion.identity) : null;
            if (dummy != null) dummy.name = "AssetStudio_Kukla";

            combat.EquipWeapon(weapon); // gercek yol: PlayerWeaponRuntime.EquipWeapon
            // Katalog anahtari: YALNIZ bellekte (SetDirty yok, kaydetme yok). Silah ayni kalsa da gorsel yenilensin.
            if (liveCatalog != null && liveCatalog.applyTypeDefaults != round.typeDefaultsOn)
            {
                liveCatalog.applyTypeDefaults = round.typeDefaultsOn;
                catalogSwitchTouched = true;
            }
            socket.Refresh(weapon);
            foreach (object o in WaitFrames(6)) yield return o;

            WeaponVisualCatalogSO.Entry entry = socket.ActiveEntry;
            Transform legacy = HeroWeaponSocket.FindDeep(heroDriver.transform, HeroWeaponSocket.LegacySwordName);
            var legacyRenderer = legacy != null ? legacy.GetComponent<MeshRenderer>() : null;
            wrep["equipped"] = combat.currentWeapon == weapon;
            wrep["socketR"] = socket.RightSocket != null ? PathOf(socket.RightSocket, heroDriver.transform) : null;
            wrep["socketL"] = socket.LeftSocket != null ? PathOf(socket.LeftSocket, heroDriver.transform) : null;
            wrep["visualEntry"] = entry != null ? entry.weaponId : null;
            wrep["animationKey"] = socket.CurrentAnimationKey;
            wrep["prefabs"] = socket.ActiveVisuals.Select(v => (object)(v != null ? $"{v.gameObject.name} -> {(v.transform.parent != null ? v.transform.parent.name : "?")}" : "null")).ToList();
            wrep["legacySwordHidden"] = legacyRenderer != null && !legacyRenderer.enabled;
            string gotVisual = entry != null ? entry.weaponId : null;
            bool visualOk = string.Equals(gotVisual, round.expectVisual, StringComparison.Ordinal)
                            && (round.expectVisual != null ? (legacyRenderer == null || !legacyRenderer.enabled) : (legacyRenderer != null && legacyRenderer.enabled));
            wrep["visualOk"] = visualOk;
            if (!visualOk) notes.Add($"{round.label}: beklenen gorsel '{round.expectVisual ?? "eski kilic"}', gelen '{gotVisual ?? "eski kilic"}' (eski kilic gizli: {wrep["legacySwordHidden"]})");
            if (socket.RightSocket != null)
            {
                wrep["socketRLocalPosition"] = V3(socket.RightSocket.localPosition);
                wrep["socketRLocalEuler"] = V3(socket.RightSocket.localEulerAngles);
            }
            if (socket.LeftSocket != null)
            {
                wrep["socketLLocalPosition"] = V3(socket.LeftSocket.localPosition);
                wrep["socketLLocalEuler"] = V3(socket.LeftSocket.localEulerAngles);
            }

            var attacks = new List<object>();
            wrep["attacks"] = attacks;
            for (int a = 0; a < AttacksPerWeapon; a++)
            {
                var arep = new Dictionary<string, object> { ["index"] = a };
                attacks.Add(arep);

                // Hedef olduyse yenisi (oyuncunun o anki konumunun onune; saldiri adimi oyuncuyu ileri tasir).
                EnemyBase dummyEnemy = dummy != null ? dummy.GetComponent<EnemyBase>() : null;
                if (dummyPrefab != null && (dummy == null || !dummy.activeInHierarchy || (dummyEnemy != null && !dummyEnemy.IsAlive)))
                {
                    if (dummy != null) UnityEngine.Object.Destroy(dummy);
                    Vector2 pp = body != null ? body.position : (Vector2)combat.transform.position;
                    dummy = UnityEngine.Object.Instantiate(dummyPrefab, pp + aim * dist, Quaternion.identity);
                    dummy.name = "AssetStudio_Kukla";
                    arep["dummyRespawned"] = true;
                    yield return null;
                }
                if (dummy != null)
                {
                    Vector2 pp = body != null ? body.position : (Vector2)combat.transform.position;
                    arep["targetDistance"] = Vector2.Distance(pp, dummy.transform.position);
                }

                // --- saldiri istegi: OnAttackStarted gelene kadar her karede (tampon ve yasal pencere cozucunundur)
                bool started = false;
                PlayerAttackFeedbackData data = default;
                float startTime = 0f;
                int hits = 0;
                bool swingDone = false, swingAnyHit = false;
                Action<PlayerAttackFeedbackData> onStart = d => { if (!started) { started = true; data = d; startTime = Time.time; } };
                Action<PlayerAttackHitFeedbackData> onHit = h => hits++;
                Action<PlayerSwingResult> onSwing = r => { swingDone = true; swingAnyHit = r.anyHit; };
                combat.OnAttackStarted += onStart;
                combat.OnAttackHit += onHit;
                combat.OnSwingFinished += onSwing;

                float requestFrom = Time.time;
                int requests = 0;
                string lastVerdict = null;
                while (!started && Time.time - requestFrom < 3f)
                {
                    if (controller != null) controller.IsInvulnerable = true;
                    ActionDecision decision = actionDriver.Request(ActionKind.Attack, aim);
                    lastVerdict = decision.verdict.ToString();
                    requests++;
                    yield return null;
                }
                arep["requests"] = requests;
                arep["lastVerdict"] = lastVerdict;
                arep["started"] = started;
                if (!started)
                {
                    combat.OnAttackStarted -= onStart; combat.OnAttackHit -= onHit; combat.OnSwingFinished -= onSwing;
                    notes.Add($"{weapon.name} saldiri {a}: 3 sn icinde baslamadi (son karar {lastVerdict})");
                    break;
                }

                ActionTimeline hand = CombatCore.Actions.Hand;
                int serial = hand.Serial;
                float mechStart = hand.StartTime, activeStart = hand.ActiveStart, recoveryStart = hand.RecoveryStart, endTime = hand.EndTime;
                arep["motion"] = data.motion.ToString();
                arep["comboStep"] = data.comboStep;
                arep["comboLength"] = data.comboLength;
                arep["stepType"] = data.stepType.ToString();
                arep["feedbackImpactTime"] = data.impactTime;
                arep["feedbackDuration"] = data.duration;
                arep["mechWindup"] = hand.Spec.windup;
                arep["mechActive"] = hand.Spec.active;
                arep["mechRecovery"] = hand.Spec.recovery;
                arep["mechImpactAfterStart"] = activeStart - startTime;

                // --- klip (CombatAnimationPlayer'in o an oynattigi)
                ClipState cs = ReadClip(clipPlayer);
                arep["clip"] = cs.clip != null ? cs.clip.name : null;
                arep["clipLayer"] = Classify(cs.clip, socket.CurrentAnimationKey, weapon.weaponType);
                arep["clipSpeed"] = cs.speed;
                arep["studioClip"] = liveCatalog != null && liveCatalog.IsStudioClip(cs.clip);
                if (round.expectVisual == null && liveCatalog != null && liveCatalog.IsStudioClip(cs.clip))
                    notes.Add($"{round.label} saldiri {a}: eski kilic gorunurken Asset Studio klibi oynadi ({cs.clip.name})");
                if (cs.clip != null)
                {
                    arep["clipLength"] = cs.clip.length;
                    AttackAnimationEntry setEntry = FindEntry(weapon.weaponType, cs.clip);
                    float impactN = setEntry != null ? setEntry.impactNormalized : 0.45f;
                    arep["clipImpactNormalized"] = impactN;
                    arep["setEntryAttackId"] = setEntry != null ? setEntry.attackId : null;
                    arep["setEntryComboStep"] = setEntry != null ? (object)setEntry.comboStep : null;
                    // Klip saldiri basinda 0'dan baslar ve sabit hizla oynar: darbe karesi baslangictan L*n/hiz sn sonra.
                    float clipImpactAfterStart = cs.clip.length * impactN / Mathf.Max(0.01f, cs.speed);
                    arep["clipImpactAfterStart"] = clipImpactAfterStart;
                    arep["impactOffsetMs"] = (clipImpactAfterStart - (activeStart - startTime)) * 1000f; // + = klip gec
                    // Surucunun hedefi etkin evrenin BASI degil, oynanisin bildirdigi darbe anidir (savurusun ortasi).
                    if (data.impactTime > 0.01f)
                    {
                        arep["impactOffsetVsFeedbackMs"] = (clipImpactAfterStart - Mathf.Clamp(data.impactTime, 0.04f, 0.4f)) * 1000f;
                        // Surucunun kistirmadan onceki hiz carpani (HeroAnimatorDriver.HandleAttack ile ayni hesap).
                        float rawSpeed = cs.clip.length * impactN / Mathf.Clamp(data.impactTime, 0.04f, 0.4f) * Mathf.Max(0.1f, setEntry != null ? setEntry.speed : 1f);
                        arep["clipSpeedRaw"] = rawSpeed;
                        arep["speedInBand"] = rawSpeed >= 0.75f && rawSpeed <= 8f;          // surucunun kistirma bandi
                        arep["speedInTarget"] = cs.speed >= 0.85f && cs.speed <= 1.25f;      // hedef: klip neredeyse kendi hizinda
                    }
                }
                else
                {
                    arep["note"] = "veriyle gelen klip yok: Animator Controller'daki genel saldiri durumu oynuyor";
                }

                // --- izleme: evreler, klip zamani, kirilma, goruntuler
                var tiles = new List<Texture2D>();
                bool shotPrep = false, shotImpact = false, shotAfter = false;
                float observedClipImpact = -1f, maxFracture = 0f, maxGlitch = 0f;
                bool sweepSeen = false;
                float fractureAtStart = socket.ActiveVisuals.Count > 0 && socket.ActiveVisuals[0] != null ? socket.ActiveVisuals[0].Fracture : -1f;
                float prevClipTime = -1f;
                float watchFrom = Time.time;
                while (Time.time - watchFrom < 5f)
                {
                    if (controller != null) controller.IsInvulnerable = true;
                    float now = Time.time;
                    bool sameAction = hand.Running && hand.Serial == serial;

                    ClipState live = ReadClip(clipPlayer);
                    if (live.clip != null && live.clip == cs.clip && observedClipImpact < 0f && arep.ContainsKey("clipImpactNormalized"))
                    {
                        float impactT = live.clip.length * (float)arep["clipImpactNormalized"];
                        if (live.time >= impactT && (prevClipTime < impactT || prevClipTime < 0f))
                            observedClipImpact = now - (live.time - impactT) / Mathf.Max(0.01f, live.speed) - startTime;
                        prevClipTime = live.time;
                    }
                    foreach (WeaponVisual v in socket.ActiveVisuals)
                    {
                        if (v == null) continue;
                        maxFracture = Mathf.Max(maxFracture, v.Fracture);
                        maxGlitch = Mathf.Max(maxGlitch, v.Glitch);
                    }
                    if (combat.bladeSweep != null && combat.bladeSweep.IsActive) sweepSeen = true;

                    if (!shotPrep && now >= mechStart + (activeStart - mechStart) * 0.5f) { shotPrep = true; AddShot(gameCam, heroDriver.transform, tiles, round.label, a, "hazirlik", false); }
                    if (!shotImpact && now >= activeStart) { shotImpact = true; AddShot(gameCam, heroDriver.transform, tiles, round.label, a, "darbe", a == 0); }
                    if (!shotAfter && now >= recoveryStart + 0.10f) { shotAfter = true; AddShot(gameCam, heroDriver.transform, tiles, round.label, a, "sonra", false); }

                    // Sonraki saldiri icin hemen cik: istek dongusu her karede ister, cozucu ilk yasal anda baslatir
                    // (tusa basili tutan oyuncunun en erken zinciri).
                    if (shotAfter) break;
                    if (!sameAction && now > endTime + 0.3f) break;
                    yield return null;
                }

                combat.OnAttackStarted -= onStart; combat.OnAttackHit -= onHit; combat.OnSwingFinished -= onSwing;
                if (observedClipImpact >= 0f)
                {
                    arep["clipImpactObservedAfterStart"] = observedClipImpact;
                    arep["impactOffsetObservedMs"] = (observedClipImpact - (activeStart - startTime)) * 1000f;
                }
                arep["hits"] = hits;
                arep["swingFinished"] = swingDone;
                arep["swingAnyHit"] = swingAnyHit;
                arep["bladeSweepActiveSeen"] = sweepSeen;
                if (fractureAtStart >= 0f)
                {
                    arep["fractureAtStart"] = fractureAtStart;
                    arep["fracturePulse"] = maxFracture - fractureAtStart; // vurus olayi darbesi (taban kademeyle de degisebilir)
                }
                arep["maxFracture"] = maxFracture;
                arep["maxGlitch"] = maxGlitch;
                arep["tempoTier"] = TempoManager.Instance != null ? TempoManager.Instance.CurrentTier.ToString() : null;

                if (tiles.Count > 0)
                {
                    string file = $"{AssetStudioShowcase.OutDir}/play_{FileSafe(round.label)}_s{a}.png";
                    Texture2D strip = Strip(tiles);
                    AssetStudioCapture.WritePng(strip, file);
                    UnityEngine.Object.DestroyImmediate(strip);
                    foreach (Texture2D t in tiles) UnityEngine.Object.DestroyImmediate(t);
                    files.Add(new Dictionary<string, object> { ["file"] = file, ["note"] = "oyun kamerasi, oyuncu cevresi x2: hazirlik ortasi | darbe (etkin evreye giris) | toparlanma +0.10 sn" });
                    arep["screenshots"] = file;
                }
            }
        }

        // 4) Katalog anahtari eski haline (bellekte).
        if (liveCatalog != null) liveCatalog.applyTypeDefaults = catalogSwitchAtStart;

        // 5) Tempo kademesi taramasi: uretilmis bir silah takili, saldiri yok; _Fracture tabani kademeyi izlemeli.
        //    Tempo test duzenegi olarak dogrudan yazilir (TempoManager.SetTempoImmediate); oynanis kodu degismez.
        TempoManager tempo = TempoManager.Instance;
        WeaponSO sweepWeapon = weapons.FirstOrDefault(w => w.weaponType == WeaponType.Sword) ?? weapons[0];
        if (tempo != null && fracture != null)
        {
            combat.EquipWeapon(sweepWeapon);
            socket.Refresh(sweepWeapon);
            foreach (object o in WaitFrames(200)) yield return o; // onceki vurus darbeleri sonsun
            var tierRows = new List<object>();
            float[] tempoValues = { 0f, 55f, 80f, 96f };
            float[] expected = { fracture.tier0, fracture.tier1, fracture.tier2, fracture.tier3 };
            bool tiersOk = true;
            for (int i = 0; i < tempoValues.Length; i++)
            {
                // Tempo kendiliginden soner (kare basina 1/120 sn sabit zamanla gercek sureden hizli): bekleme boyunca her
                // karede yeniden yazilir. Beklenen deger, okuma anindaki GERCEK kademeden alinir.
                double w0 = EditorApplication.timeSinceStartup;
                int f0 = Time.frameCount;
                while (EditorApplication.timeSinceStartup - w0 < 1.2 || Time.frameCount - f0 < 240)
                {
                    tempo.SetTempoImmediate(tempoValues[i], true);
                    if (controller != null) controller.IsInvulnerable = true;
                    yield return null;
                }
                TempoManager.TempoTier tierNow = tempo.CurrentTier;
                float want = expected[Mathf.Clamp((int)tierNow, 0, expected.Length - 1)];
                float value = socket.ActiveVisuals.Count > 0 && socket.ActiveVisuals[0] != null ? socket.ActiveVisuals[0].Fracture : -1f;
                bool rowOk = value >= 0f && Mathf.Abs(value - want) <= 0.03f && (int)tierNow == i;
                tiersOk &= rowOk;
                tierRows.Add(new Dictionary<string, object>
                {
                    ["tempo"] = tempoValues[i], ["tier"] = tierNow.ToString(), ["fracture"] = value, ["expected"] = want, ["ok"] = rowOk,
                });
                if (i == tempoValues.Length - 1 && gameCam != null)
                {
                    var tierTiles = new List<Texture2D>();
                    AddShot(gameCam, heroDriver.transform, tierTiles, "kademe_T3", 0, "T3", true);
                    foreach (Texture2D t in tierTiles) UnityEngine.Object.DestroyImmediate(t);
                }
            }
            report["tierSweep"] = new Dictionary<string, object> { ["weapon"] = sweepWeapon.name, ["rows"] = tierRows, ["ok"] = tiersOk };
            if (!tiersOk) notes.Add("kademe taramasi: _Fracture tabani beklenen kademe degerini izlemedi");
            tempo.SetTempoImmediate(0f, true);
        }

        Time.captureFramerate = 0;
    }

    private static object V3(Vector3 v) => new List<object> { (float)Math.Round(v.x, 5), (float)Math.Round(v.y, 5), (float)Math.Round(v.z, 5) };

    // ------------------------------------------------------------------ yardimcilar

    private struct ClipState
    {
        public AnimationClip clip;
        public float speed, time;
        public bool playing;
    }

    private static readonly FieldInfo SlotsField = typeof(CombatAnimationPlayer).GetField("slots", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo ActiveSlotField = typeof(CombatAnimationPlayer).GetField("activeSlot", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>CombatAnimationPlayer'in etkin yuvasindaki klip, hiz ve zaman (ozel alanlar; yalniz okuma).</summary>
    private static ClipState ReadClip(CombatAnimationPlayer player)
    {
        var s = new ClipState();
        if (player == null || SlotsField == null || ActiveSlotField == null) return s;
        int active = (int)ActiveSlotField.GetValue(player);
        var slots = SlotsField.GetValue(player) as AnimationClipPlayable[];
        if (slots == null || active < 0 || active >= slots.Length || !slots[active].IsValid()) return s;
        s.clip = slots[active].GetAnimationClip();
        s.speed = (float)slots[active].GetSpeed();
        s.time = (float)slots[active].GetTime();
        s.playing = player.IsPlayingClip;
        return s;
    }

    private static AttackAnimationEntry FindEntry(WeaponType type, AnimationClip clip)
    {
        var library = CombatAnimationLibrarySO.Instance;
        CombatAnimationSetSO set = library != null ? library.HeroSet(type) : null;
        return set != null ? set.attacks.FirstOrDefault(a => a != null && a.clip == clip) : null;
    }

    private static string Classify(AnimationClip clip, string animationKey, WeaponType type)
    {
        if (clip == null) return "klip yok (Controller durumu)";
        string n = clip.name;
        if (!string.IsNullOrEmpty(animationKey) && n.EndsWith("_" + animationKey, StringComparison.OrdinalIgnoreCase)) return "bireysel silah klibi";
        if (n.StartsWith("Hero_" + type + "_", StringComparison.OrdinalIgnoreCase)) return "silah turu klibi";
        return "ortak klip (Mixamo)";
    }

    private static Camera FindGameCamera()
    {
        // Derinlik kamerasi (IsoStage): ekrana cizen perspektif kamera. Yoksa en yuksek derinlikli etkin kamera.
        Camera best = null;
        foreach (Camera c in Camera.allCameras)
        {
            if (!c.enabled || c.targetTexture != null) continue;
            if (!c.orthographic && (best == null || best.orthographic || c.depth > best.depth)) best = c;
            else if (best == null) best = c;
        }
        return best != null ? best : Camera.main;
    }

    private static void AddShot(Camera cam, Transform hero, List<Texture2D> tiles, string weaponName, int attack, string phase, bool saveFull)
    {
        if (cam == null) return;
        const int w = 1920, h = 1080, cw = 440, ch = 360;
        float prevAspect = cam.aspect;
        cam.aspect = w / (float)h;
        Texture2D full = AssetStudioCapture.CaptureTexture(cam, w, h, 0);
        if (full == null) { cam.ResetAspect(); return; }
        Vector3 vp = cam.WorldToViewportPoint(hero.position);
        cam.ResetAspect();
        int cx = Mathf.RoundToInt(vp.x * w) + 50, cy = Mathf.RoundToInt(vp.y * h) + 70;
        int x = Mathf.Clamp(cx - cw / 2, 0, w - cw), y = Mathf.Clamp(cy - ch / 2, 0, h - ch);
        var crop = new Texture2D(cw, ch, TextureFormat.RGBA32, false, false);
        crop.SetPixels(full.GetPixels(x, y, cw, ch));
        crop.Apply(false, false);
        // x2 en yakin komsu
        Color32[] s = crop.GetPixels32();
        var d = new Color32[cw * 2 * ch * 2];
        for (int yy = 0; yy < ch * 2; yy++)
            for (int xx = 0; xx < cw * 2; xx++) d[yy * cw * 2 + xx] = s[(yy / 2) * cw + xx / 2];
        var up = new Texture2D(cw * 2, ch * 2, TextureFormat.RGBA32, false, false);
        up.SetPixels32(d);
        up.Apply(false, false);
        tiles.Add(up);
        UnityEngine.Object.DestroyImmediate(crop);
        if (saveFull)
        {
            string file = $"{AssetStudioShowcase.OutDir}/play_{FileSafe(weaponName)}_tam_darbe.png";
            AssetStudioCapture.WritePng(full, file);
            files.Add(new Dictionary<string, object> { ["file"] = file, ["note"] = "oyun kamerasi tam kare 1920x1080, ilk saldirinin darbe ani" });
        }
        UnityEngine.Object.DestroyImmediate(full);
    }

    private static Texture2D Strip(List<Texture2D> tiles)
    {
        const int gap = 4;
        int w = tiles.Sum(t => t.width) + gap * (tiles.Count + 1), h = tiles.Max(t => t.height) + gap * 2;
        var px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(6, 6, 8, 255);
        int x0 = gap;
        foreach (Texture2D t in tiles)
        {
            Color32[] s = t.GetPixels32();
            for (int y = 0; y < t.height; y++) Array.Copy(s, y * t.width, px, (y + gap) * w + x0, t.width);
            x0 += t.width + gap;
        }
        var o = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        o.SetPixels32(px);
        o.Apply(false, false);
        return o;
    }

    private static IEnumerable<object> WaitFrames(int frames)
    {
        int target = Time.frameCount + frames;
        double guard = EditorApplication.timeSinceStartup;
        while (Time.frameCount < target && EditorApplication.timeSinceStartup - guard < 20.0) yield return null;
    }

    private static string PathOf(Transform t, Transform root)
    {
        var parts = new List<string>();
        for (Transform c = t; c != null && c != root; c = c.parent) parts.Add(c.name);
        parts.Reverse();
        // Uzun kemik zincirini kisalt: son uc parca yeter.
        return string.Join("/", parts.Skip(Mathf.Max(0, parts.Count - 3)));
    }

    private static string FileSafe(string name)
    {
        int cut = name.IndexOf(" [", StringComparison.Ordinal);
        string baseName = cut > 0 ? name.Substring(0, cut) + "_hizli" : name;
        return new string(baseName.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_').ToArray());
    }

    private static object V(Vector2 v) => new List<object> { (float)Math.Round(v.x, 3), (float)Math.Round(v.y, 3) };

    private static void Finish(bool completed)
    {
        if (finished) return;
        finished = true;
        EditorApplication.update -= Tick;

        // Katalog anahtari yalniz bellekte degisti; her durumda basladigi degere doner (varlik kaydedilmez).
        WeaponVisualCatalogSO cat = WeaponVisualCatalogSO.Instance;
        if (cat != null) cat.applyTypeDefaults = catalogSwitchAtStart;
        report["catalogSwitchTouchedInMemory"] = catalogSwitchTouched;
        report["catalogApplyTypeDefaultsAtEnd"] = cat != null && cat.applyTypeDefaults;

        report["completed"] = completed;
        report["weapons"] = weaponReports;
        report["files"] = files;
        report["notes"] = notes;
        report["errorCount"] = errorCount;
        report["exceptionCount"] = exceptionCount;
        report["warningCount"] = warningCount;
        report["rigErrorCount"] = rigErrorCount;
        report["rigErrorNote"] = "test duzenegi oda dusmanlarini kapatir; oyun kodu kapali nesnede coroutine baslatmak isteyince Unity hata yazar (oyun hatasi degil)";
        report["errorSamples"] = errorSamples;

        // Ozet olcutler.
        int attacks = 0, withClip = 0, individual = 0, hit = 0, sweeps = 0, studioOnLegacy = 0, inTarget = 0, clamped = 0;
        float worstOffset = 0f, worstFeedbackOffset = 0f;
        foreach (object w in weaponReports)
        {
            var wd = (Dictionary<string, object>)w;
            if (!wd.TryGetValue("attacks", out object al)) continue;
            foreach (object a in (List<object>)al)
            {
                var ad = (Dictionary<string, object>)a;
                if (!(ad.TryGetValue("started", out object st) && st is bool sb && sb)) continue;
                attacks++;
                if (ad.TryGetValue("clip", out object c) && c != null) withClip++;
                if (ad.TryGetValue("clipLayer", out object cl) && (cl as string) == "bireysel silah klibi") individual++;
                if (ad.TryGetValue("hits", out object h) && h is int hi && hi > 0) hit++;
                if (ad.TryGetValue("impactOffsetMs", out object off) && off is float of && Mathf.Abs(of) > Mathf.Abs(worstOffset)) worstOffset = of;
                if (ad.TryGetValue("impactOffsetVsFeedbackMs", out object fo) && fo is float ff && Mathf.Abs(ff) > Mathf.Abs(worstFeedbackOffset)) worstFeedbackOffset = ff;
                if (ad.TryGetValue("bladeSweepActiveSeen", out object sw) && sw is bool swb && swb) sweeps++;
                if (ad.TryGetValue("speedInTarget", out object it) && it is bool itb && itb) inTarget++;
                if (ad.TryGetValue("speedInBand", out object ib) && ib is bool ibb && !ibb) clamped++;
                if (wd["expectedVisual"] == null && ad.TryGetValue("studioClip", out object sc) && sc is bool scb && scb) studioOnLegacy++;
            }
        }
        bool sockets = weaponReports.Count > 0 && weaponReports.All(w => ((Dictionary<string, object>)w).TryGetValue("visualOk", out object ve) && ve is bool vb && vb);
        bool ok = completed && attacks > 0 && sockets && exceptionCount == 0 && errorCount == 0 && notes.Count == 0;
        report["ok"] = ok;
        report["summary"] = new Dictionary<string, object>
        {
            ["attacks"] = attacks, ["withDataClip"] = withClip, ["individualClip"] = individual, ["attacksThatHit"] = hit,
            ["worstImpactOffsetMs"] = worstOffset, ["worstImpactOffsetVsFeedbackMs"] = worstFeedbackOffset,
            ["allWeaponsGotExpectedVisual"] = sockets, ["bladeSweepActiveSeen"] = sweeps,
            ["speedInTarget_085_125"] = inTarget, ["speedOutsideBand_075_8"] = clamped, ["studioClipOnLegacySword"] = studioOnLegacy,
        };

        try
        {
            string full = Path.Combine(AssetStudioCapture.ProjectRoot, ReportPath);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, AssetStudioShowcase.ToJson(report, 0) + "\n", new UTF8Encoding(false));
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }

        var result = new Dictionary<string, object>
        {
            ["step"] = "AssetStudioPlaytest", ["ok"] = ok, ["completed"] = completed, ["report"] = ReportPath,
            ["summary"] = report["summary"], ["errorCount"] = errorCount, ["exceptionCount"] = exceptionCount, ["rigErrorCount"] = rigErrorCount,
            ["notes"] = notes, ["files"] = files.Count,
        };
        AssetStudioCapture.Result(AssetStudioShowcase.ToJson(result, -1));
        EditorApplication.Exit(ok ? 0 : 3);
    }

    private static bool HasArg(string a) => Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0;
}
