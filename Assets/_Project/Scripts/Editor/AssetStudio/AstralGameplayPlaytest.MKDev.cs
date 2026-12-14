using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// M/K teknik iyilestirme (2026-12-14) Developer Mode bosluklari Play denemesi (-tbMKDev). Yalniz izole kopya ve batchmode.
/// Kapsam: test build'i varlik kaydi, K49 hedef etiketi / klip seti, senaryo yalitimi (iki sirada ayni kurulum), Elyra bagimsizligi,
/// bekleme durumu bekcisi, M03 taramasi, tekrar baslangic tanisi, Asset Lab kahraman Humanoid avatari ve poz.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator MKDevScenario()
    {
        report["schema"] = "tb.mk-dev/1";
        report["generatedAt"] = System.DateTime.Now.ToString("s");
        yield return Until(() => Player() != null || SceneManager.GetActiveScene().name == "Hub", 60);
        yield return Until(() => DevModeRoot.Instance != null, 20);

        // ---- Hub: bagimsiz test oturumu (kayit yalitimi: gercek kayda dokunulmaz).
        SceneManager.LoadScene("Hub");
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(1.0);
        string fpEntry = DevFingerprint.Of(SaveManager.RealSaveDirectory);
        bool entered = DevSession.EnterTest(DevProfileKind.Bagimsiz, out string enterWhy);
        Check("mkdev:testOturumu", entered && DevSession.IsTest, enterWhy);
        if (!DevSession.IsTest) yield break;
        yield return Until(() => HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
        yield return Seconds(0.8);

        MkDevRegistryChecks();
        yield return DevModeEnterGameplay();
        if (DevPlayer.Combat == null) yield break;
        MkDevRegistryDummyChecks();
        yield return MkDevK49Area();
        yield return MkDevIsolationArea();
        yield return MkDevElyraArea();
        yield return MkDevGuardArea();
        yield return MkDevTrapperSweepArea();
        yield return MkDevReplayArea();
        yield return MkDevLabArea();
        Check("mkdev:gercekKayitDegismedi", DevSession.VerifyRealUntouched(out string vd), vd + " | girisIzi " + DevFingerprint.Short(fpEntry ?? ""));
        Check("mkdev:gecmisHataYok", errors == 0, errors.ToString());
        Check("senaryoBitti", true);
    }

    // ───────── 1. Test build'i varlik kaydi: build'de editor taramasi olmadan her silah ve kukla erisilebilir.
    private static void MkDevRegistryChecks()
    {
        TestBuildAssetRegistrySO reg = Resources.Load<TestBuildAssetRegistrySO>(TestBuildAssetRegistrySO.ResourcePath);
        Check("mkdev:kayitVar", reg != null && reg.extraWeapons != null && reg.extraWeapons.Length >= 3, reg != null ? reg.extraWeapons?.Length.ToString() : "yok");
        if (reg == null) return;
        // Build yolu: WeaponDatabase (oyuncu prefab'i) + ebeveyn silahlari + Resources kaydi (AssetDatabase TARAMASI OLMADAN).
        var keys = new HashSet<string>();
        void Add(WeaponSO w) { if (w != null) keys.Add(WeaponKeyResolver.KeyOf(w)); }
        PlayerCombat anyPlayer = Player();
        WeaponDatabase db = anyPlayer != null ? anyPlayer.weaponDatabase : Resources.FindObjectsOfTypeAll<WeaponDatabase>().FirstOrDefault();
        if (db != null && db.weapons != null) foreach (WeaponSO w in db.weapons) Add(w);
        ParentWeaponSetSO parents = Resources.Load<ParentWeaponSetSO>(ParentWeapons.ResourcePath);
        if (parents != null && parents.entries != null) foreach (ParentWeaponSetSO.Entry p in parents.entries) { if (p == null) continue; Add(p.given); Add(p.taken); }
        foreach (WeaponSO w in reg.extraWeapons) Add(w);
        var missing = WeaponIds.All.Where(id => !keys.Contains(id)).ToList();
        Check("mkdev:buildYoluTumSilahlar", missing.Count == 0 && keys.Contains(WeaponIds.IkizKiymik), "eksik: " + (missing.Count == 0 ? "-" : string.Join(",", missing)) + " | " + keys.Count + " kimlik");
        report["mkdevSilahKimlikleri"] = string.Join(",", keys.OrderBy(k => k));
        Check("mkdev:kuklaKayitta", reg.trainingDummy != null && reg.trainingDummy.prefab != null, reg.trainingDummy != null ? reg.trainingDummy.name : "yok");
    }

    private static void MkDevRegistryDummyChecks()
    {
        WeaponSO ikiz = DevWeaponCatalog.Find(WeaponIds.IkizKiymik);
        Check("mkdev:katalogIkizKiymik", ikiz != null && DevWeaponCatalog.All.Count >= WeaponIds.All.Length, ikiz != null ? ikiz.name : "yok");
        EnemyBase d = DevDummy.SpawnInFront(1.3f, out string why);
        Check("mkdev:kuklaGercekKukla", d != null && DevDummy.TargetType == "kukla" && DevDummy.LastSource.Contains("test kaydı"), why + " | " + DevDummy.LastSource);
        DevDummy.ClearSpawned();
    }

    // ───────── 2. K49: hedef etiketi, klip seti kutuphaneden, editor tarama farki kaniti.
    private static IEnumerator MkDevK49Area()
    {
        DevAttackRecorder.Clear();
        DevScenarios.Run(DevCombatScenarios.IgneIkizId);
        yield return Until(() => DevCombatScenarios.Running, 3);
        yield return Until(() => !DevCombatScenarios.Running, 90);
        string status = DevCombatScenarios.StatusIgneIkiz();
        report["mkdevK49"] = status;
        var ikiz = DevCombatScenarios.RowsOf(WeaponIds.IkizKiymik);
        var igne = DevCombatScenarios.RowsOf(WeaponIds.Igne);
        Check("mkdev:k49IkizOlculdu", ikiz.Count > 0 && ikiz.Any(r => !float.IsNaN(r.firstHitAt)), ikiz.Count + " satir | " + status.Replace('\n', ' '));
        Check("mkdev:k49HedefEtiketi", igne.Concat(ikiz).All(r => r.target == "kukla" || r.target == "yedek-yakin") && status.Contains("hedef "), DevCombatScenarios.TargetOf(igne));
        Check("mkdev:k49KlipSetiYaziliyor", igne.Concat(ikiz).Any(r => !string.IsNullOrEmpty(r.entrySet)), DevCombatScenarios.SetOf(igne) + " / " + DevCombatScenarios.SetOf(ikiz));

        // Neden kaniti: ayni klip birden cok sette farkli darbe noktasiyla kayitliysa editorun eski "ilk eslesen proje seti" secimi
        // build'in (yalniz kutuphane) secimiyle ayrisirdi.
        CombatAnimationLibrarySO lib = CombatAnimationLibrarySO.Instance;
        int diff = 0, total = 0;
        var examples = new List<string>();
        if (lib != null)
        {
            var libSets = new List<CombatAnimationSetSO> { lib.defaultHeroSet };
            libSets.AddRange(lib.heroSets.Where(b => b != null).Select(b => b.set));
            var projectSets = AssetDatabase.FindAssets("t:CombatAnimationSetSO").Select(g => AssetDatabase.LoadAssetAtPath<CombatAnimationSetSO>(AssetDatabase.GUIDToAssetPath(g))).Where(s => s != null).ToList();
            foreach (CombatAnimationSetSO ls in libSets.Where(s => s != null))
                foreach (AttackAnimationEntry e in ls.attacks.Where(a => a != null && a.clip != null))
                {
                    AttackAnimationEntry first = projectSets.SelectMany(s => s.attacks.Where(a => a != null && a.clip == e.clip)).FirstOrDefault();
                    total++;
                    if (first != null && Mathf.Abs(first.impactNormalized - e.impactNormalized) > 0.001f)
                    {
                        diff++;
                        if (examples.Count < 6) examples.Add(e.clip.name + " kütüphane " + e.impactNormalized.ToString("0.000") + " / ilk proje girdisi " + first.impactNormalized.ToString("0.000"));
                    }
                }
        }
        report["mkdevKlipGirdiFarki"] = diff + "/" + total + (examples.Count > 0 ? " | " + string.Join("; ", examples) : "");
        Check("mkdev:klipGirdiFarkiOlculdu", total > 0, diff + "/" + total + " " + string.Join("; ", examples));
        DevDummy.ClearSpawned();
    }

    // ───────── 3. Senaryo yalitimi: iki farkli sirada ayni kurulum durumu ve taban cizgisine donus.
    private static IEnumerator MkDevIsolationArea()
    {
        DevScenarios.Teardown("yalitim denemesi basi");
        string fp0 = DevScenarioBaseline.Fingerprint();
        var rK = new DevScenarioRunResult(); var rM = new DevScenarioRunResult();
        // Sira 1: K20 (silah, nadirlik, tutulan kademe degistirir) -> M03.
        yield return DevScenarioApi.Run(DevCombatScenarios.FayHattiId, null, 4f, rK);
        string fpDirty = DevScenarioBaseline.Fingerprint();
        yield return DevScenarioApi.Run("M03-tuzakci", 303, 3f, rM);
        string setup1 = rM.setupFingerprint;
        DevScenarios.Teardown("sira 1 sonu");
        yield return Seconds(0.5);
        string fpA = DevScenarioBaseline.Fingerprint();
        // Sira 2: M03 -> K20.
        var rM2 = new DevScenarioRunResult(); var rK2 = new DevScenarioRunResult();
        yield return DevScenarioApi.Run("M03-tuzakci", 303, 3f, rM2);
        string setup2 = rM2.setupFingerprint;
        yield return DevScenarioApi.Run(DevCombatScenarios.FayHattiId, null, 4f, rK2);
        DevScenarios.Teardown("sira 2 sonu");
        yield return Seconds(0.5);
        string fpB = DevScenarioBaseline.Fingerprint();
        report["mkdevIzolasyon"] = "taban:" + fp0 + " | kirli:" + fpDirty + " | M03 kurulum sira1:" + setup1 + " sira2:" + setup2 + " | sonA:" + fpA + " sonB:" + fpB;
        Check("mkdev:izolasyonKirliydi", fpDirty != fp0, "K20 sonrasi: " + fpDirty); // test gercekten bir sey degistirdi mi
        Check("mkdev:izolasyonTabanaDondu", fpA == fp0 && fpB == fp0, fp0 + " | A " + fpA + " | B " + fpB);
        Check("mkdev:izolasyonKurulumAyni", setup1.Length > 0 && setup1 == setup2, setup1 + " | " + setup2);
    }

    // ───────── 4. Elyra, boss odasi / yeniden baslatmadan sonra bile bagimsiz calisir.
    private static IEnumerator MkDevElyraArea()
    {
        var rBoss = new DevScenarioRunResult();
        yield return DevScenarioApi.Run("K13-sovalye", 1313, 3f, rBoss);
        bool restarted = DevEncounter.Restart(out string rw);
        yield return Seconds(0.2);
        yield return Until(() => !DevEncounter.Busy, 40);
        // Boss odasi yeniden baslatildi; hemen Elyra senaryosu.
        var rE = new DevScenarioRunResult();
        yield return DevScenarioApi.Run("M19-elyra-bicak", null, 10f, rE);
        report["mkdevElyra"] = rE.status;
        Check("mkdev:elyraBossSonrasiTutuldu", rE.status.Contains("Elyra sv") && !rE.status.Contains("sahadan çekildi") && rE.stalled.Length == 0
            && System.Text.RegularExpressions.Regex.IsMatch(rE.status, @"bırakılan bıçak ([1-9]\d*)"),
            (restarted ? "" : "yeniden baslatma: " + rw + " | ") + rE.status.Replace('\n', ' '));
        Check("mkdev:elyraTemizOda", DevEncounter.Current != null && DevEncounter.Current.room != null && DevEncounter.Current.room.name == "Room_01", DevEncounter.Current != null ? DevEncounter.Current.ToString() : "yok");
        DevScenarios.Teardown("elyra sonu");
    }

    // ───────── 5. Bekleme bekcisi: Donan Saniye kapatilir; bilinmeyen durak "stalled" olarak bildirilir.
    private static IEnumerator MkDevGuardArea()
    {
        var r = new DevScenarioRunResult();
        yield return DevScenarioApi.Run("M03-tuzakci", 303, 2f, r);
        bool opened = DonanSaniye.PlayForTest(DonanSaniyeRules.Kizil, Living().FirstOrDefault());
        yield return Seconds(1.0);
        Check("mkdev:donanSaniyeKapatildi", opened && !DonanSaniye.Active && DevScenarioGuard.Closed > 0, "acildi " + opened + " kapatilan " + DevScenarioGuard.Closed + " | " + string.Join(" / ", DevScenarioGuard.ClosedLog));
        // Bilinmeyen sahipli durak: bekci 3 sn sonra "stalled: ..." demeli ve asili kalmamali.
        var holder = new GameObject("MKDevHolder");
        GamePause.Hold(holder);
        double until = EditorApplication.timeSinceStartup + 6;
        while (DevScenarioGuard.Stalled.Length == 0 && EditorApplication.timeSinceStartup < until) yield return null;
        string stalled = DevScenarioGuard.Stalled;
        GamePause.Release(holder);
        UnityEngine.Object.Destroy(holder);
        Check("mkdev:durakBildirildi", stalled.StartsWith("stalled:"), stalled);
        yield return Seconds(0.3);
        DevScenarios.Teardown("bekci sonu");
        Check("mkdev:bekciSonrasiOyunAkiyor", Time.timeScale > 0.5f && !GamePause.IsPaused, Time.timeScale.ToString("0.00"));
    }

    // ───────── 6. M03 taramasi: iki tohum, kisa pencere (gercek kullanim: 30-60 sn), takilma verisi alanlari.
    private static IEnumerator MkDevTrapperSweepArea()
    {
        var results = new List<DevTrapperSweepResult>();
        yield return DevScenarioApi.TrapperSweep(new[] { "Room_01" }, new[] { 303, 304 }, 12f, null, results);
        report["mkdevTuzakciTarama"] = string.Join("\n", results.Select(x => x.ToString()));
        Check("mkdev:tuzakciTaramaSatirlari", results.Count == 2 && results.All(x => x.seconds >= 11f && x.stalled.Length == 0), string.Join(" || ", results.Select(x => x.ToString().Replace('\n', ' '))));
        Check("mkdev:tuzakciTaramaVeri", results.All(x => x.samples >= 20 && !string.IsNullOrEmpty(x.lastPositions) && x.lastPositions != "—"), results.Count > 0 ? results[0].lastPositions : "satir yok");
        Check("mkdev:tuzakciTaramaSonrasiTaban", !DevCharacterOps.Invulnerable, "bagisiklik " + DevCharacterOps.Invulnerable);
    }

    // ───────── 7. Tekrar: baslangic durumu ozeti ve ilk sapan olgunun kaynagi raporda.
    private static IEnumerator MkDevReplayArea()
    {
        yield return DevModeEnterGameplay();
        yield return Seconds(1.0);
        bool started = DevInputReplay.StartRecordThenReplay(4f, true, out string why);
        Check("mkdev:tekrarBasladi", started, why);
        if (!started) yield break;
        double until = EditorApplication.timeSinceStartup + 60;
        int n = 0;
        while ((DevInputReplay.State == DevInputReplay.Phase.KayitHazirlik || DevInputReplay.State == DevInputReplay.Phase.Kayit) && EditorApplication.timeSinceStartup < until)
        {
            PlayerCombat p = Player();
            if (p != null && DevInputReplay.State == DevInputReplay.Phase.Kayit)
            {
                AstralSliceInputRig.Pair(p.gameObject);
                EnemyBase near = Living().OrderBy(e => ((Vector2)(e.transform.position - p.transform.position)).sqrMagnitude).FirstOrDefault();
                if (near != null)
                {
                    AstralSliceInputRig.PointAtGameplay(near.transform.position);
                    Vector2 d = near.transform.position - p.transform.position;
                    AstralSliceInputRig.Hold(UnityEngine.InputSystem.Key.D, d.x > 1f); AstralSliceInputRig.Hold(UnityEngine.InputSystem.Key.A, d.x < -1f);
                    AstralSliceInputRig.Hold(UnityEngine.InputSystem.Key.W, d.y > 1f); AstralSliceInputRig.Hold(UnityEngine.InputSystem.Key.S, d.y < -1f);
                }
                if (++n % 15 == 0) AstralSliceInputRig.ClickLeft();
            }
            yield return null;
        }
        AstralSliceInputRig.ReleaseAll();
        yield return Until(() => !DevInputReplay.IsBusy, 90);
        string text = DevInputReplay.LastReportText;
        report["mkdevTekrar"] = text;
        Check("mkdev:tekrarTaniUretildi", DevInputReplay.LastReport.HasValue && text.Contains("Başlangıç durumu:"), text.Replace('\n', ' '));
        // Baslangic durumu kayit ve tekrarda ayni olmali; fark varsa raporda "FARKLI -> alan" olarak adi gecer.
        Check("mkdev:tekrarBaslangicAyni", System.Text.RegularExpressions.Regex.IsMatch(text, @"Başlangıç durumu: (\[[^\]]*\] )?kayıt ve tekrar aynı"), text.Replace('\n', ' '));
        Check("mkdev:tekrarIlkOlguAyni", DevInputReplay.LastReport.HasValue && (DevInputReplay.LastReport.Value.Identical || DevInputReplay.LastReport.Value.firstDivergence > 0), text.Replace('\n', ' '));
    }

    // ───────── 8. Asset Lab: kahraman gosterim kopyasi Humanoid avatar tasir, klip adimi gercek poz uretir.
    private static IEnumerator MkDevLabArea()
    {
        Check("mkdev:labGir", DevAssetLab.Enter(out string why), why);
        yield return Until(() => DevAssetLab.InLab && SceneManager.GetActiveScene().name == "DevAssetLab", 20);
        yield return Seconds(0.5);
        DevAssetCatalog.EnsureBuilt();
        DevAssetCatalog.ModelItem hero = DevAssetCatalog.Models.FirstOrDefault(m => m.kind == DevAssetCatalog.ModelKind.Kahraman);
        DevAssetLabStage st = DevAssetLab.Stage;
        bool shown = st != null && hero != null && st.ShowModel(hero, out why);
        Check("mkdev:labKahramanGosterildi", shown, why);
        if (shown)
        {
            Animator a = st.ModelAnimator;
            Check("mkdev:labAvatarHumanoid", a != null && a.avatar != null && a.avatar.isHuman && a.avatar.isValid && a.isHuman, why);
            DevAssetCatalog.ClipItem clip = DevAssetCatalog.Clips.FirstOrDefault(c => c.clip != null && c.heroSet && c.clip.isHumanMotion && c.attack != null)
                                         ?? DevAssetCatalog.Clips.FirstOrDefault(c => c.clip != null && c.clip.isHumanMotion);
            string reason = "";
            bool played = a != null && clip != null && st.Clip.Play(a, clip.clip, out reason);
            Check("mkdev:labKlipUyarisiz", played && !reason.Contains("Humanoid değil"), reason + " | " + (clip != null ? clip.Label : "-"));
            if (played)
            {
                st.Clip.Paused = true;
                st.Clip.SetFrame(0);
                Transform bone = st.Clip.ProbeBone();
                Quaternion q0 = bone != null ? bone.rotation : Quaternion.identity;
                Vector3 p0 = bone != null ? bone.position : Vector3.zero;
                st.Clip.SetFrame(Mathf.Min(8, st.Clip.FrameCount - 1));
                float ang = bone != null ? Quaternion.Angle(q0, bone.rotation) : 0f;
                float move = bone != null ? Vector3.Distance(p0, bone.position) : 0f;
                report["mkdevLabPoz"] = (bone != null ? bone.name : "kemik yok") + " açı " + ang.ToString("0.0") + "° konum " + move.ToString("0.000");
                Check("mkdev:labPozDegisti", bone != null && (ang > 1f || move > 0.01f), report["mkdevLabPoz"]);
            }
        }
        DevAssetLab.ReturnToGame();
        yield return Until(() => !DevAssetLab.InLab && HubManager.Instance != null && SceneManager.GetActiveScene().name == "Hub", 30);
    }
}
