#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Asset Lab: mevcut veriden kataloglar (modeller, silahlar, malzemeler, animasyonlar, VFX, SFX), ayri lab sahnesi
/// (DevAssetLab), klip oynatma (hiz, dongu, duraklatma, kare / zamana sarma) ve klibin gorsel darbe karesi ile mekanik
/// temas aninin karsilastirmasi (DevContactTiming, K49 bagintilari). VFX / SFX tek basina ya da gercek oyun olayina bagli
/// tetiklenir (DevLabEffects). Kataloglar inceleme oturumunda da okunur; sahne, model ve efekt yalniz test oturumunda.
/// Kalici varlik yazilmaz (asset, prefab, malzeme degismez).
/// </summary>
public sealed class DevAssetLabCategory : DevCategory
{
    public override string Title => "Asset Lab";

    private int tab;
    private int modelSel = -1, matSel = -1, clipSel = -1, sfxSel = -1, weaponSel = -1;
    private string modelFilter = "", matFilter = "", clipFilter = "", sfxFilter = "", weaponFilter = "";
    private Vector2 modelScroll, matScroll, clipScroll, sfxScroll, weaponScroll;
    private string msg = "";
    private int comboStep;
    private bool stanceLayer;
    private float telegraph = 0.6f;
    private float sweepOverride = -1f;
    private static Texture2D texBar, texVisual, texMech, texHead;

    public override void OnSessionEnd()
    {
        DevLabEffects.BoundEnabled = false;
    }

    public override void Draw()
    {
        DevAssetCatalog.EnsureBuilt();
        DevGui.Title("Asset Lab");
        DrawLabHeader();
        tab = DevGui.Tabs(tab, "Modeller", "Malzemeler", "Animasyon", "VFX", "SFX");
        switch (tab)
        {
            case 0: DrawModels(); break;
            case 1: DrawMaterials(); break;
            case 2: DrawAnimation(); break;
            case 3: DrawVfx(); break;
            case 4: DrawSfx(); break;
        }
        if (msg.Length > 0) { GUILayout.Space(4); GUILayout.Label(msg, DevGui.Small); }
    }

    // ───────────── ust bolum ─────────────

    private void DrawLabHeader()
    {
        DevAssetLabStage st = DevAssetLab.Stage;
        DevGui.BeginBox();
        DevGui.Row("Katalog", DevAssetCatalog.Summary());
        if (st == null)
        {
            DevGui.Row("Lab sahnesi", "kapalı. Çalışma anında kurulan ayrı sahne (build ayarlarında yok); model, klip ve efekt önizlemesi orada.");
            GUILayout.BeginHorizontal();
            if (DevGui.MutBtn("Asset Lab sahnesine gir")) { DevGui.Result(DevAssetLab.Enter(out string why), why); }
            if (DevGui.Btn("Kataloğu yenile", 120)) DevAssetCatalog.Rebuild();
            GUILayout.EndHorizontal();
            DevGui.Note("Girerken açık sahneler kapanır (Hub / oda). Dönüş: 'Oyuna dön' Hub'ı yükler. Editörde: TempoBlade/Developer Mode/Asset Lab sahnesi.");
        }
        else
        {
            DevGui.Row("Lab sahnesi", "açık · " + st.RendererNote + (st.Current != null ? " · model: " + st.Current.name : ""));
            GUILayout.BeginHorizontal();
            if (DevGui.Btn("Oyuna dön (Hub)", 130)) DevAssetLab.ReturnToGame();
            if (DevGui.Btn("Modeli kaldır", 100)) st.ClearModel();
            if (DevGui.Btn("Oyun açısı", 90)) st.GameView();
            st.Ortho = DevGui.Check(st.Ortho, "Ortografik");
            if (DevGui.Btn("Kataloğu yenile", 120)) DevAssetCatalog.Rebuild();
            GUILayout.EndHorizontal();
            st.Yaw = Slider("Kamera yaw", st.Yaw, -180f, 180f);
            st.Pitch = Slider("Kamera pitch", st.Pitch, -10f, 89f);
            if (st.Ortho) st.OrthoSize = Slider("Ortografik boyut", st.OrthoSize, 0.2f, 8f);
            else st.Distance = Slider("Uzaklık", st.Distance, 0.5f, 30f);
            st.TargetHeight = Slider("Hedef yüksekliği", st.TargetHeight, -1f, 4f);
            st.ModelYaw = Slider("Model yönü (yaw)", st.ModelYaw, 0f, 360f);
            DevGui.Note("Pivot oyundaki gibi 35° yatık; 'Oyun açısı' (yaw 0, pitch 35, ortografik) sabit açı önizlemesidir. Gerçek perspektif karşılaştırması IsoStage kamerasından alınır. Astral ortam ayarları (sis, ışık hacmi) labda uygulanmaz.");
        }
        DevGui.EndBox();
    }

    private static float Slider(string label, float v, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, DevGui.Small, GUILayout.Width(130));
        v = GUILayout.HorizontalSlider(v, min, max, GUILayout.MinWidth(200));
        GUILayout.Label(v.ToString("0.##", CultureInfo.InvariantCulture), DevGui.Small, GUILayout.Width(50));
        GUILayout.EndHorizontal();
        return v;
    }

    // ───────────── modeller ─────────────

    private void DrawModels()
    {
        List<DevAssetCatalog.ModelItem> models = DevAssetCatalog.Models;
        modelSel = DevGui.Picker(models, m => "[" + DevAssetCatalog.KindLabel(m.kind) + "] " + m.name, ref modelFilter, ref modelScroll, modelSel, 170f);
        if (modelSel < 0 || modelSel >= models.Count) { DevGui.Note("Bir model seç."); return; }
        DevAssetCatalog.ModelItem it = models[modelSel];
        DevGui.BeginBox();
        DevGui.Row("Kaynak", it.source);
        DevGui.Row("Prefab / model", it.prefab != null ? it.prefab.name : "—");
        if (it.prefab != null)
        {
            Renderer[] rs = it.prefab.GetComponentsInChildren<Renderer>(true);
            int skinned = 0;
            foreach (Renderer r in rs) if (r is SkinnedMeshRenderer) skinned++;
            Animator an = it.prefab.GetComponentInChildren<Animator>(true);
            DevGui.Row("Çizici", rs.Length + " (derili " + skinned + ")");
            DevGui.Row("Animator", an == null ? "yok (labda generic oynatma için örneğe eklenir)"
                : (an.avatar != null ? "avatar " + an.avatar.name + (an.avatar.isHuman ? " (Humanoid)" : " (Generic)") : "avatar yok")
                  + (an.runtimeAnimatorController != null ? " · Controller " + an.runtimeAnimatorController.name : ""));
        }
        if (it.entry != null)
            DevGui.Row("Katalog girdisi", it.entry.id + " · modül " + it.entry.modules.Count + " · kumaş kemiği " + it.entry.cloth.Count
                                         + (it.entry.hero ? "" : " · ölçek " + it.entry.unityScale.ToString("0.###") + " · aktarım kemiği " + it.entry.retarget.Count));
        if (it.weapon != null)
            DevGui.Row("Silah girdisi", it.weapon.weaponId + " · " + it.weapon.weaponType + " · " + it.weapon.hands + " el · nadirlik " + it.weapon.rarity
                                       + (it.weapon.offPrefab != null ? " · ikinci parça " + it.weapon.offPrefab.name : "")
                                       + " · soket " + (it.weaponCatalog != null && it.weaponCatalog.socketsMeasured ? "ölçülmüş" : "ölçülmemiş (çalışma anında ölçülür)"));
        DevGui.EndBox();

        DevAssetLabStage st = DevAssetLab.Stage;
        if (st == null) { DevGui.Note("Önizleme için Asset Lab sahnesine gir."); return; }
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Labda göster")) { bool ok = st.ShowModel(it, out string r); msg = r; if (!ok) DevGui.Refuse(r); }
        if (it.weapon != null && st.Current != null && st.Current.kind != DevAssetCatalog.ModelKind.Silah && st.Current.kind != DevAssetCatalog.ModelKind.Cevre
            && DevGui.MutBtn("Gösterilen karakterin eline tak")) { bool ok = st.AttachWeapon(it, out string r); msg = r; if (!ok) DevGui.Refuse(r); }
        if (st.WeaponNote.Length > 0 && DevGui.Btn("Silahı çıkar", 100)) st.ClearWeapon();
        GUILayout.EndHorizontal();

        if (st.Current != null && st.Current.entry != null && st.Current.entry.modules.Count > 0)
        {
            DevGui.Sec("Form ve kademe modülleri (katalog kuralı)");
            GUILayout.BeginHorizontal();
            foreach (TempoBladeForm f in System.Enum.GetValues(typeof(TempoBladeForm)))
                if (DevGui.Switch(st.Form == f, f.ToString(), DevGui.Button, GUILayout.Width(80)) && st.Form != f) { st.Form = f; st.ApplyModules(); }
            GUILayout.Label("Kademe", DevGui.Small, GUILayout.Width(52));
            for (int t = 0; t <= 4; t++)
                if (DevGui.Switch(st.Tier == t, "T" + t, DevGui.Button, GUILayout.Width(36)) && st.Tier != t) { st.Tier = t; st.ApplyModules(); }
            GUILayout.EndHorizontal();
        }
        if (st.WeaponNote.Length > 0) DevGui.Note(st.WeaponNote);
    }

    // ───────────── malzemeler ─────────────

    private void DrawMaterials()
    {
        List<DevAssetCatalog.MaterialItem> mats = DevAssetCatalog.Materials;
        matSel = DevGui.Picker(mats, m => m.material.name + " · " + (m.material.shader != null ? m.material.shader.name : "shader yok"), ref matFilter, ref matScroll, matSel, 150f);
        if (matSel >= 0 && matSel < mats.Count)
        {
            Material m = mats[matSel].material;
            DevGui.BeginBox();
            DevGui.Row("Shader", m.shader != null ? m.shader.name + (m.shader.isSupported ? "" : " (bu platformda desteklenmiyor)") : "—");
            DevGui.Row("Kuyruk / geçiş", m.renderQueue + " / " + m.passCount);
            DevGui.Row("Anahtar sözcükler", m.shaderKeywords.Length == 0 ? "—" : string.Join(" ", m.shaderKeywords));
            if (m.HasProperty("_BaseColor")) DevGui.Row("_BaseColor", m.GetColor("_BaseColor").ToString());
            if (m.HasProperty("_EmissionColor")) DevGui.Row("_EmissionColor", m.GetColor("_EmissionColor").ToString());
            DevGui.Row("Kullanan", mats[matSel].usedBy);
            DevGui.EndBox();
            DevAssetLabStage st0 = DevAssetLab.Stage;
            if (st0 != null && DevGui.MutBtn("Kürede göster (paylaşılan malzeme; asset değişmez)")) { st0.ShowMaterial(m); msg = "Küre: " + m.name; }
        }

        DevAssetLabStage st = DevAssetLab.Stage;
        DevGui.Sec("Gösterilen modelin çizicileri (yalnız örnek)");
        if (st == null || st.Model == null) { DevGui.Note("Labda bir model göster."); return; }
        DevGui.Note("Renk MaterialPropertyBlock ile örneğe yazılır (_BaseColor / _Color); paylaşılan malzeme ve asset değişmez. Beyaz = sıfırla.");
        foreach (Renderer r in st.Renderers)
        {
            if (r == null) continue;
            GUILayout.BeginHorizontal();
            bool on = DevGui.Switch(r.enabled, "", DevGui.Toggle, GUILayout.Width(18));
            if (on != r.enabled && DevSession.IsTest) r.enabled = on;
            var names = new List<string>();
            foreach (Material mm in r.sharedMaterials) names.Add(mm != null ? mm.name : "(yok)");
            GUILayout.Label(r.name + " · " + string.Join(", ", names), DevGui.Small, GUILayout.Width(380));
            if (st.TintSupported(r))
            {
                if (DevGui.MutBtn("○", 24)) st.SetTint(r, Color.white);
                if (DevGui.MutBtn("M", 24)) st.SetTint(r, DevGui.Violet);
                if (DevGui.MutBtn("C", 24)) st.SetTint(r, DevGui.Cyan);
                if (DevGui.MutBtn("K", 24)) st.SetTint(r, DevGui.Red);
            }
            else GUILayout.Label("renk özelliği yok", DevGui.Small);
            GUILayout.EndHorizontal();
        }
    }

    // ───────────── animasyon ─────────────

    private static void EnsureTex()
    {
        if (texBar != null) return;
        texBar = MakeTex(new Color(0.16f, 0.16f, 0.16f, 1f));
        texVisual = MakeTex(new Color(0.545f, 0.361f, 0.965f, 1f));
        texMech = MakeTex(new Color(0.133f, 0.827f, 0.933f, 1f));
        texHead = MakeTex(Color.white);
    }

    private static Texture2D MakeTex(Color c)
    {
        var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    private static string F3(float v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    private void DrawAnimation()
    {
        List<DevAssetCatalog.ClipItem> clips = DevAssetCatalog.Clips;
        clipSel = DevGui.Picker(clips, c => c.Label, ref clipFilter, ref clipScroll, clipSel, 170f);
        if (clipSel < 0 || clipSel >= clips.Count) { DevGui.Note("Bir klip seç. Gösterilen modelin Animator Controller klipleri de listeye eklenir."); return; }
        DevAssetCatalog.ClipItem ci = clips[clipSel];
        AnimationClip clip = ci.clip;
        float fr = clip.frameRate > 0f ? clip.frameRate : 30f;
        DevGui.BeginBox();
        DevGui.Row("Klip", clip.name + " · " + F3(clip.length) + " sn · " + fr.ToString("0.#", CultureInfo.InvariantCulture) + " kare/sn · "
                            + Mathf.RoundToInt(clip.length * fr) + " kare · " + (clip.isLooping ? "döngülü" : "tek sefer") + (clip.isHumanMotion ? " · Humanoid" : " · Generic"));
        DevGui.Row("Kaynak", ci.source + " · " + ci.set + " · " + ci.role);
        if (ci.attack != null)
            DevGui.Row("Saldırı girdisi", "hareket " + ci.attack.motion + (string.IsNullOrEmpty(ci.attack.attackId) ? "" : " · kimlik " + ci.attack.attackId)
                                         + " · adım " + ci.attack.comboStep + " · hız " + ci.attack.speed.ToString("0.##") + " · darbe " + ci.attack.impactNormalized.ToString("0.###")
                                         + " (kare " + Mathf.RoundToInt(ci.attack.impactNormalized * clip.length * fr) + ") · başlangıç " + ci.attack.startNormalized.ToString("0.###"));
        if (ci.defense != null) DevGui.Row("Savunma girdisi", ci.defense.move + " · hız " + ci.defense.speed.ToString("0.##") + " · etkin bitiş " + ci.defense.activeEnd01.ToString("0.##") + " · anahtar poz " + ci.defense.keyPose01.ToString("0.##"));
        if (ci.stance != null) DevGui.Row("Duruş girdisi", ci.stance.kind + " · hız " + ci.stance.speed.ToString("0.##") + " · adım hızı " + ci.stance.strideSpeed.ToString("0.##"));
        if (ci.reaction != null) DevGui.Row("Tepki girdisi", ci.reaction.reaction + " · hız " + ci.reaction.speed.ToString("0.##") + " · prosedürel karışım " + ci.reaction.proceduralBlend.ToString("0.##"));
        DevGui.EndBox();

        DevContactTiming.Result timing = default;
        bool haveTiming = false;
        if (ci.attack != null)
        {
            DevGui.Sec("Görsel darbe karesi ↔ mekanik temas (K49 bağıntıları)");
            if (ci.heroSet) haveTiming = DrawHeroTiming(ci, out timing);
            else
            {
                telegraph = DevGui.MutSlider("Uyarı süresi (sn)", telegraph, 0.1f, 3f);
                DevGui.Note("Düşmanda darbe uyarı bitişine hizalanır (EnemyAnimatorDriver); uyarı süresi saldırı verisinden (AttackDefinition) gelir, buraya gir.");
                timing = DevContactTiming.Enemy(ci.attack, telegraph);
                haveTiming = timing.ok;
            }
            if (haveTiming)
            {
                DevContactTiming.Frames(ref timing, fr);
                DevGui.BeginBox();
                DevGui.Row("Mekanik temas", F3(timing.mechanical) + " sn (hazırlık " + F3(timing.prep) + ")");
                DevGui.Row("Oyundaki oynatma hızı", "×" + timing.playbackSpeed.ToString("0.###") + (timing.clampLow ? " (ALT SINIR)" : timing.clampHigh ? " (ÜST SINIR)" : ""));
                DevGui.Row("Görsel darbe", F3(timing.visual) + " sn · klip karesi " + timing.visualFrame);
                DevGui.Row("Mekanik temasta klip", "kare " + timing.mechanicalFrame + " (normalize " + timing.mechanicalNormalized.ToString("0.###") + ")");
                float dev = timing.deviation;
                GUILayout.Label("Sapma (görsel − mekanik): " + (dev >= 0 ? "+" : "") + F3(dev) + " sn = " + (dev * 1000f).ToString("0", CultureInfo.InvariantCulture) + " ms"
                                + (Mathf.Abs(dev) < 0.0005f ? " · hizalı" : dev > 0 ? " · görsel geç" : " · görsel erken"),
                    Mathf.Abs(dev) <= 0.034f ? DevGui.Ok : DevGui.Warn);
                DevGui.Note("Hesap, oyunun kendi bağıntılarıyla yapılır (HeroAnimatorDriver / EnemyAnimatorDriver); hız sınırına takılınca sapma doğar. Ölçülmüş değer için K49 senaryosu (-tbTemas).");
                DevGui.EndBox();
            }
            else if (!string.IsNullOrEmpty(timing.why)) DevGui.Note(timing.why);
        }

        DrawPlayback(ci, haveTiming ? timing : (DevContactTiming.Result?)null, fr);
    }

    private bool DrawHeroTiming(DevAssetCatalog.ClipItem ci, out DevContactTiming.Result timing)
    {
        timing = default;
        var weapons = new List<WeaponSO>();
        foreach (WeaponSO w in DevAssetCatalog.Weapons)
            if (ci.weaponType == WeaponType.Unknown || WeaponArchetypeDefaults.ResolveWeaponType(w) == ci.weaponType) weapons.Add(w);
        if (weapons.Count == 0) { DevGui.Note("Bu set türü (" + ci.weaponType + ") için silah verisi bulunamadı (ShopStock / bellekte)."); return false; }
        if (weaponSel >= weapons.Count) weaponSel = -1;
        weaponSel = DevGui.Picker(weapons, w => w.name + " · " + WeaponArchetypeDefaults.ResolveWeaponType(w), ref weaponFilter, ref weaponScroll, weaponSel, 80f);
        if (weaponSel < 0) { DevGui.Note("Zamanlama için silah verisi seç."); return false; }
        WeaponSO weapon = weapons[weaponSel];
        int steps = weapon.comboSteps != null ? weapon.comboSteps.Length : 0;
        if (steps > 0)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Kombo adımı", DevGui.Small, GUILayout.Width(100));
            for (int i = 0; i < steps; i++)
                if (DevGui.Switch(comboStep == i, (i + 1).ToString(), DevGui.Button, GUILayout.Width(30))) comboStep = i;
            GUILayout.EndHorizontal();
            comboStep = Mathf.Clamp(comboStep, 0, steps - 1);
        }
        PlayerCombat pc = Object.FindAnyObjectByType<PlayerCombat>();
        float sweep = pc != null ? pc.sweepDuration : DevContactTiming.DefaultSweep;
        if (sweepOverride > 0f) sweep = sweepOverride;
        DevGui.Row("Süpürme süresi", sweep.ToString("0.###") + " sn · " + (sweepOverride > 0f ? "elle" : pc != null ? "sahnedeki PlayerCombat" : "alan varsayılanı (oyuncu yok)"));
        stanceLayer = DevGui.Check(stanceLayer, "Duruş katmanı açık (dilim setleri: hedef üst sınırı 0,7 sn)");
        timing = DevContactTiming.Hero(ci.attack, weapon, comboStep, sweep, stanceLayer);
        return timing.ok;
    }

    private void DrawPlayback(DevAssetCatalog.ClipItem ci, DevContactTiming.Result? timing, float fr)
    {
        DevGui.Sec("Oynatma");
        DevAssetLabStage st = DevAssetLab.Stage;
        if (st == null) { DevGui.Note("Klibi modelde oynatmak için Asset Lab sahnesine gir."); return; }
        if (st.ModelAnimator == null) { DevGui.Note("Önce Modeller sekmesinden bir karakter göster."); return; }
        DevClipPreview p = st.Clip;
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Modelde oynat"))
        {
            bool ok = p.Play(st.ModelAnimator, ci.clip, out string r);
            msg = ok ? "Oynatılıyor: " + ci.clip.name + " → " + st.Current?.name + (r.Length > 0 ? " · " + r : "") : r;
            if (!ok) DevGui.Refuse(r);
        }
        if (timing.HasValue && DevGui.MutBtn("Oyun hızıyla (×" + timing.Value.playbackSpeed.ToString("0.##") + ")"))
        {
            if (p.Clip != ci.clip) p.Play(st.ModelAnimator, ci.clip, out _);
            p.Speed = timing.Value.playbackSpeed;
            p.SetTime(ci.attack != null ? ci.attack.startNormalized * p.Length * (ci.heroSet ? 0f : 1f) : 0f);
            p.Paused = false;
        }
        GUILayout.EndHorizontal();
        if (!p.Valid) return;
        if (p.Clip != ci.clip) DevGui.Note("Oynayan klip: " + p.Clip.name + " (seçili klip farklı).");

        GUILayout.BeginHorizontal();
        if (DevGui.Btn(p.Paused ? "Sürdür" : "Duraklat", 80)) p.Paused = !p.Paused;
        if (DevGui.Btn("|<", 34)) p.SetFrame(0);
        if (DevGui.Btn("-10", 40)) p.Step(-10);
        if (DevGui.Btn("-1", 34)) p.Step(-1);
        if (DevGui.Btn("+1", 34)) p.Step(1);
        if (DevGui.Btn("+10", 40)) p.Step(10);
        if (DevGui.Btn(">|", 34)) p.SetFrame(p.FrameCount);
        p.Loop = DevGui.Check(p.Loop, "Döngü");
        GUILayout.EndHorizontal();
        p.Speed = Slider("Hız", p.Speed, -2f, 4f);
        GUILayout.BeginHorizontal();
        foreach (float s in new[] { 0.1f, 0.25f, 0.5f, 1f })
            if (DevGui.Btn("×" + s.ToString(CultureInfo.InvariantCulture), 50)) p.Speed = s;
        GUILayout.EndHorizontal();

        float n = Slider("Konum (normalize)", p.Normalized, 0f, 1f);
        if (Mathf.Abs(n - p.Normalized) > 0.0005f) { p.Paused = true; p.SetNormalized(n); }
        DevGui.Row("Kare", p.Frame + " / " + p.FrameCount + " · " + F3(p.Time) + " sn · " + p.FrameRate.ToString("0.#", CultureInfo.InvariantCulture) + " kare/sn");

        float visualN = -1f, mechN = -1f;
        if (p.Clip == ci.clip && ci.attack != null)
        {
            visualN = ci.attack.impactNormalized;
            if (timing.HasValue) mechN = timing.Value.mechanicalNormalized;
            GUILayout.BeginHorizontal();
            if (DevGui.Btn("Görsel darbe karesine git", 170)) { p.Paused = true; p.SetNormalized(visualN); }
            if (mechN >= 0f && DevGui.Btn("Mekanik temas karesine git", 180)) { p.Paused = true; p.SetNormalized(mechN); }
            GUILayout.EndHorizontal();
        }
        DrawTimeline(p.Normalized, visualN, mechN);
        DevGui.Note("Çubuk: beyaz şimdiki kare, mor görsel darbe (impactNormalized), camgöbeği mekanik temas anında oynayan kare (oyun hızıyla). "
                    + "Oynatma Playables ile elle değerlendirilir (ölçeksiz saat); oyun duraklatması ve hitstop etkilemez, kök hareketi uygulanmaz.");
    }

    private static void DrawTimeline(float now, float visual, float mech)
    {
        EnsureTex();
        Rect r = GUILayoutUtility.GetRect(400, 18, GUILayout.ExpandWidth(true));
        if (Event.current.type != EventType.Repaint) return;
        GUI.DrawTexture(r, texBar);
        if (visual >= 0f) GUI.DrawTexture(new Rect(r.x + Mathf.Clamp01(visual) * r.width - 1f, r.y, 3f, r.height), texVisual);
        if (mech >= 0f) GUI.DrawTexture(new Rect(r.x + Mathf.Clamp01(mech) * r.width - 1f, r.y, 3f, r.height), texMech);
        GUI.DrawTexture(new Rect(r.x + Mathf.Clamp01(now) * r.width - 1f, r.y + 3f, 2f, r.height - 6f), texHead);
    }

    // ───────────── VFX ─────────────

    private void At(out Vector2 at, out Transform follow, out string where)
    {
        DevAssetLabStage st = DevAssetLab.Stage;
        if (st != null) { at = Vector2.zero; follow = st.Follow; where = "lab pivotu (oyun düzlemi 0,0)"; return; }
        PlayerCombat pc = Object.FindAnyObjectByType<PlayerCombat>();
        at = pc != null ? (Vector2)pc.transform.position : Vector2.zero;
        follow = pc != null ? pc.transform : null;
        where = pc != null ? "oyuncunun konumu" : "dünya (0,0) — oyuncu yok";
    }

    private void DrawVfx()
    {
        At(out Vector2 at, out Transform follow, out string where);
        DevGui.Note("TEK BAŞINA: oyunun kullandığı aynı statik giriş noktası doğrudan çağrılır; konum: " + where + ". "
                    + "Etkiler sahne nesnesidir, kendi ömrüyle kaybolur; varlık yazılmaz.");
        DevLabEffects.Strength = Slider("Güç / ölçek (0–1)", DevLabEffects.Strength, 0f, 1f);
        for (int i = 0; i < DevLabEffects.All.Count; i++)
        {
            DevLabEffects.Vfx v = DevLabEffects.All[i];
            DevGui.BeginBox();
            GUILayout.BeginHorizontal();
            GUILayout.Label(v.title + "  ·  " + v.entry, DevGui.Body);
            if (DevGui.MutBtn("Tek başına oynat", 130)) msg = v.entry + ": " + v.fire(at, follow, DevLabEffects.Strength) + " (tek başına)";
            bool bound = DevLabEffects.BoundVfx == i;
            if (DevGui.Switch(bound, "Bağlıya ata", DevGui.Button, GUILayout.Width(100)) != bound) DevLabEffects.BoundVfx = bound ? -1 : i;
            GUILayout.EndHorizontal();
            DevGui.Note(v.note);
            DevGui.EndBox();
        }
        DrawBound();
    }

    private void DrawBound()
    {
        DevGui.Sec("BAĞLI (gerçek oyun olayı)");
        DevGui.Note("Seçilen birincil CombatFact gerçek oyunda yayımlandığında atanan efekt / ses olgunun konusunda EK olarak çalar (oyunun kendi tepkisi değişmez). "
                    + "Olgu yayımlanmaz, yalnız dinlenir. Labda savaş olmadığı için yalnız gerçek odada tetiklenir (test oturumu).");
        bool want = DevGui.MutToggle(DevLabEffects.BoundEnabled, "Bağlı kip açık");
        if (want != DevLabEffects.BoundEnabled) DevGui.Result(DevLabEffects.SetBound(want, out string why), why);
        GUILayout.BeginHorizontal();
        foreach (CombatFactKind k in DevLabEffects.BindableKinds)
            if (DevGui.Switch(DevLabEffects.BoundKind == k, k.ToString(), DevGui.Button)) DevLabEffects.BoundKind = k;
        GUILayout.EndHorizontal();
        DevGui.Row("Atanan efekt", DevLabEffects.BoundVfx >= 0 ? DevLabEffects.All[DevLabEffects.BoundVfx].entry : "yok");
        DevGui.Row("Atanan ses", DevLabEffects.BoundSfx != AudioEventId.None ? DevLabEffects.BoundSfx.ToString() : "yok (SFX sekmesinden ata)");
        DevGui.Row("Tetiklenme", DevLabEffects.BoundFires + (DevLabEffects.LastBound.Length > 0 ? " · son: " + DevLabEffects.LastBound : ""));
    }

    // ───────────── SFX ─────────────

    private void DrawSfx()
    {
        AudioEventId[] ids = DevLabEffects.SfxIds;
        sfxSel = DevGui.Picker(ids, id => ((int)id) + " · " + id, ref sfxFilter, ref sfxScroll, sfxSel, 200f);
        AudioCueCatalogSO cat = DevLabEffects.Catalog;
        DevGui.Note("Katalog: " + (cat != null ? cat.name + " (" + (cat.cues != null ? cat.cues.Length : 0) + " girdi)" : "yok") + ". Katalogdaki gerçek klip önceliklidir, yoksa ProceduralSfx yedeği.");
        if (sfxSel < 0 || sfxSel >= ids.Length) { DevGui.Note("Bir ses olayı seç."); DrawBound(); return; }
        AudioEventId sel = ids[sfxSel];
        DevGui.BeginBox();
        DevGui.Row("Olay", sel.ToString());
        DevGui.Row("Kaynak", DevLabEffects.SfxInfo(sel));
        GUILayout.BeginHorizontal();
        if (DevGui.MutBtn("Tek başına çal", 120))
        {
            At(out Vector2 at, out _, out _);
            msg = sel + ": " + DevLabEffects.PlaySfx(sel, at);
        }
        bool bound = DevLabEffects.BoundSfx == sel;
        if (DevGui.Switch(bound, "Bağlıya ata", DevGui.Button, GUILayout.Width(100)) != bound) DevLabEffects.BoundSfx = bound ? AudioEventId.None : sel;
        GUILayout.EndHorizontal();
        if (DevAssetLab.InLab) DevGui.Note("Labda dinleyici lab kamerasındadır; 3B sesler pivota göre duyulur.");
        DevGui.EndBox();
        DrawBound();
    }
}
#endif
