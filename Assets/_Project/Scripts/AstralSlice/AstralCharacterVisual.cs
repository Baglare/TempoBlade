using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Yeni karakter aglarini CANLI iskelete baglar (yalniz gorunum). Animator, suruculer, silah soketi ve BladeBase/BladeTip
/// degismez: yeni model ayni 52 kemigi ve ayni dinlenme pozunu tasidigi icin aglarin kemikleri ada gore eslenir (uyum
/// AstralCharBridge'de bindpose'lardan olculur). Eski govde aglari silinmez, gizlenir; AstralSlice kapaninca geri acilir.
/// Form ve kademe modullerini, goz isigini ve kumas zincirlerini surer.
/// </summary>
/// <summary>
/// Donen yardimci kemiklerin (ornegin Zemberek'in kurma anahtari) hizini dusmanin durumuna baglar. Yalniz gorunum: 1 = uretimde
/// olculen hiz, 0 = durur. Kullanici karari 2026-12-05 (vahsi-dev.md acik karar 5).
/// </summary>
public interface IVisualSpinRate
{
    float VisualSpinRate { get; }
}

[DefaultExecutionOrder(500)] // Animator ve surucu pozlarindan sonra
[DisallowMultipleComponent]
public class AstralCharacterVisual : MonoBehaviour
{
    private sealed class Part
    {
        public SkinnedMeshRenderer renderer;
        public CharacterVisualCatalogSO.Module module;
    }

    private sealed class Glow
    {
        public SkinnedMeshRenderer renderer;
        public int slot;
        public float[] strength;
    }

    private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");

    private readonly List<Part> parts = new List<Part>();
    private readonly List<Glow> glows = new List<Glow>();
    private readonly List<Renderer> legacy = new List<Renderer>();
    private readonly List<bool> legacyEnabled = new List<bool>();
    private struct Follow
    {
        public Transform live, own;
        public Quaternion offset;
    }

    private struct Spin
    {
        public Transform bone;
        public Quaternion rest;
        public Vector3 axis;
        public float degPerSec;
    }

    private readonly List<Spin> spins = new List<Spin>();
    private List<string> eliteModules = new List<string>();
    private float eliteScale = 1f, eliteEmission = 1f, normalScale = 1f, spinAngle, spinRate = 1f;
    /// <summary>Kancanin hedef hizina gecis (birim/sn): duruş ve hizlanma ~0,15 sn'de okunur, ani sicrama olmaz.</summary>
    private const float SpinRateChange = 7f;
    private bool elite;
    private readonly List<Material[]> partMaterials = new List<Material[]>();
    private Material appliedShade;
    // Dusman: kendi iskeleti, canli iskeletin hareketini izler (ust kemik once).
    private Follow[] follow;
    private Transform liveHips, ownHips;
    private float hipsRatio = 1f;
    private Animator liveAnimator;
    private AnimatorCullingMode liveCulling;
    private EnemyBase enemy;
    private MaterialPropertyBlock block;
    private AstralClothChains cloth;
    private GameObject body;
    private bool hero;
    private bool shown;
    private int appliedTier = -1;
    private TempoBladeForm appliedForm = (TempoBladeForm)(-1);

    public string Id { get; private set; }
    public bool Shown => shown;
    public AstralClothChains Cloth => cloth;

    /// <summary>Gorsel kokte (Iso3DVisual) kurar. Kurulamazsa nedenini yazar, eski model gorunur kalir ve null doner.</summary>
    public static AstralCharacterVisual Attach(Iso3DVisual visual, CharacterVisualCatalogSO.Entry entry)
    {
        if (visual == null || entry == null || entry.model == null) return null;
        AstralCharacterVisual existing = visual.GetComponent<AstralCharacterVisual>();
        if (existing != null) return existing;
        Animator animator = visual.GetComponentInChildren<Animator>(true);
        if (animator == null) return null;
        AstralCharacterVisual result = visual.gameObject.AddComponent<AstralCharacterVisual>();
        if (entry.hero ? result.Build(animator, entry) : result.BuildEnemy(animator, entry)) return result;
        Destroy(result);
        return null;
    }

    private bool Build(Animator animator, CharacterVisualCatalogSO.Entry entry)
    {
        Id = entry.id;
        hero = entry.hero;
        block = new MaterialPropertyBlock();

        var live = new Dictionary<string, Transform>();
        foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            if (!live.ContainsKey(t.name)) live[t.name] = t;

        GameObject source = Instantiate(entry.model, animator.transform, false);
        source.name = "AstralSource";
        SkinnedMeshRenderer[] meshes = source.GetComponentsInChildren<SkinnedMeshRenderer>(true);

        // Eslenemeyen kemik varsa hicbir sey degistirmeden vazgec.
        var clothNames = new HashSet<string>();
        foreach (CharacterVisualCatalogSO.ClothBone c in entry.cloth) clothNames.Add(c.name);
        foreach (CharacterVisualCatalogSO.ExtraBone e in entry.extraBones) clothNames.Add(e.name);
        foreach (SkinnedMeshRenderer smr in meshes)
        {
            foreach (Transform bone in smr.bones)
            {
                if (bone != null && (live.ContainsKey(bone.name) || clothNames.Contains(bone.name))) continue;
                Debug.LogError("[AstralSlice] " + Id + ": canli iskelette kemik yok: " + (bone != null ? bone.name : "(bos)") + "; eski model kaliyor.");
                source.SetActive(false);
                Destroy(source);
                return false;
            }
        }

        CollectLegacy(animator.transform, source.transform);

        // Kumas zincirlerinin kokleri canli ust kemige tasinir; alt kemikler onlarla gelir. Dinlenme pozlari ayni oldugu
        // icin yerel poz korunur.
        var sourceBones = new Dictionary<string, Transform>();
        foreach (Transform t in source.GetComponentsInChildren<Transform>(true)) sourceBones[t.name] = t;
        foreach (CharacterVisualCatalogSO.ClothBone c in entry.cloth)
        {
            if (!sourceBones.TryGetValue(c.name, out Transform t)) continue;
            if (!clothNames.Contains(c.parent) && live.TryGetValue(c.parent, out Transform parent)) t.SetParent(parent, false);
            live[c.name] = t;
        }
        foreach (CharacterVisualCatalogSO.ExtraBone e in entry.extraBones)
        {
            if (!sourceBones.TryGetValue(e.name, out Transform t)) continue;
            string parentName = t.parent != null ? t.parent.name : "";
            if (!clothNames.Contains(parentName) && live.TryGetValue(parentName, out Transform parent)) t.SetParent(parent, false);
            live[e.name] = t;
            AddSpin(t, e);
        }

        body = new GameObject("AstralBody");
        body.transform.SetParent(animator.transform, false);
        foreach (SkinnedMeshRenderer smr in meshes)
        {
            Transform[] bones = smr.bones;
            for (int i = 0; i < bones.Length; i++) bones[i] = live[bones[i].name];
            smr.bones = bones;
            smr.rootBone = smr.rootBone != null && live.TryGetValue(smr.rootBone.name, out Transform rootBone)
                ? rootBone : live["mixamorig:Hips"];
            smr.transform.SetParent(body.transform, true);
            smr.updateWhenOffscreen = false;
            Part part = new Part { renderer = smr, module = entry.modules.Find(m => m.name == smr.name) };
            parts.Add(part);
            partMaterials.Add(smr.sharedMaterials);
            AddGlows(smr, entry);
        }
        // Kalan kaynak iskelet (eski kemik kopyalari) gereksiz.
        source.SetActive(false);
        Destroy(source);

        Iso3DLayer.ApplyRecursively(body);
        foreach (string extra in clothNames) // kumas ve ek kemikler
            if (live.TryGetValue(extra, out Transform t)) t.gameObject.layer = body.layer;
        cloth = new AstralClothChains(entry, live, transform);
        SetShown(false);
        return true;
    }

    /// <summary>
    /// Dusman govdesi: eski modelin beden olculeri farkli oldugu icin aglar canli kemiklere baglanmaz (gerilirdi). Yeni model
    /// kendi iskeletini korur; her kare canli kemiklerin donusu, uretimde olculen duzeltmeyle ona aktarilir.
    /// Animator, carpisma, menzil ve sureler degismez.
    /// </summary>
    private bool BuildEnemy(Animator animator, CharacterVisualCatalogSO.Entry entry)
    {
        Id = entry.id;
        hero = false;
        enemy = GetComponentInParent<EnemyBase>();
        block = new MaterialPropertyBlock();
        var live = new Dictionary<string, Transform>();
        foreach (Transform t in animator.GetComponentsInChildren<Transform>(true))
            if (!live.ContainsKey(t.name)) live[t.name] = t;

        var offsets = new Dictionary<string, Quaternion>();
        foreach (CharacterVisualCatalogSO.RetargetBone b in entry.retarget) offsets[b.name] = b.offset;

        body = Instantiate(entry.model, animator.transform, false);
        body.name = "AstralBody";
        Animator unused = body.GetComponent<Animator>();
        if (unused != null) Destroy(unused);
        // Dunya olcegi unityScale olsun: prefab'daki Animator olcegi iki kez uygulanmaz.
        float inherited = animator.transform.lossyScale.x / Mathf.Max(1e-4f, transform.lossyScale.x);
        body.transform.localScale = Vector3.one * (entry.unityScale / Mathf.Max(1e-4f, inherited));

        var own = new Dictionary<string, Transform>();
        var links = new List<Follow>();
        foreach (Transform t in body.GetComponentsInChildren<Transform>(true))
        {
            own[t.name] = t;
            if (!offsets.TryGetValue(t.name, out Quaternion offset) || !live.TryGetValue(t.name, out Transform source)) continue;
            links.Add(new Follow { live = source, own = t, offset = offset });
        }
        if (links.Count < offsets.Count || !live.TryGetValue("mixamorig:Hips", out liveHips) || !own.TryGetValue("mixamorig:Hips", out ownHips))
        {
            Debug.LogError("[AstralSlice] " + Id + ": canli iskelette kemik eksik (" + links.Count + "/" + offsets.Count + "); eski model kaliyor.");
            body.SetActive(false);
            Destroy(body);
            return false;
        }
        follow = links.ToArray();
        foreach (CharacterVisualCatalogSO.ExtraBone e in entry.extraBones)
            if (own.TryGetValue(e.name, out Transform spinBone)) AddSpin(spinBone, e);
        eliteModules = entry.eliteModules;
        eliteScale = entry.eliteScale;
        eliteEmission = entry.eliteEmission;
        normalScale = body.transform.localScale.x;
        hipsRatio = entry.hipsRatio;
        liveAnimator = animator;
        liveCulling = animator.cullingMode;
        CollectLegacy(animator.transform, body.transform);

        foreach (SkinnedMeshRenderer smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.updateWhenOffscreen = false;
            parts.Add(new Part { renderer = smr, module = entry.modules.Find(m => m.name == smr.name) });
            partMaterials.Add(smr.sharedMaterials);
            AddGlows(smr, entry);
        }
        Iso3DLayer.ApplyRecursively(body);
        cloth = new AstralClothChains(entry, own, transform);
        SetShown(false);
        return true;
    }

    private void AddSpin(Transform bone, CharacterVisualCatalogSO.ExtraBone data)
    {
        if (data.degPerSec != 0f)
            spins.Add(new Spin { bone = bone, rest = bone.localRotation, axis = data.axis, degPerSec = data.degPerSec });
    }

    private void TickSpins()
    {
        if (spins.Count == 0) return;
        float target = enemy is IVisualSpinRate rate ? Mathf.Max(0f, rate.VisualSpinRate) : 1f;
        spinRate = Mathf.MoveTowards(spinRate, target, SpinRateChange * Time.deltaTime);
        spinAngle += Time.deltaTime * spinRate;
        for (int i = 0; i < spins.Count; i++)
            if (spins[i].bone != null)
                spins[i].bone.localRotation = spins[i].rest * Quaternion.AngleAxis(Mathf.Repeat(spinAngle * spins[i].degPerSec, 360f), spins[i].axis);
    }

    // Elit gorunumu: yalniz ag, govde olcegi ve isima. Carpisma, can, hasar ve gercek elit durumu okunmaz ve yazilmaz.
    private void SetElite(bool on)
    {
        elite = on;
        body.transform.localScale = Vector3.one * (normalScale * (on ? eliteScale : 1f));
        appliedTier = -1; // moduller ve isima yeniden yazilir
        cloth.Reset();
    }

    /// <summary>Denetim: donen kemiklerin su anki hiz carpani (1 = uretim hizi, 0 = durdu).</summary>
    public float SpinRate => spinRate;

    /// <summary>Denetim: elit aglarindan kaci gorunur ve govdenin dunya olcegi.</summary>
    public int EliteState(out float worldScale, out int spinCount)
    {
        worldScale = body != null ? body.transform.lossyScale.x : 0f;
        spinCount = spins.Count;
        int visible = 0;
        foreach (Part part in parts)
            if (part.renderer != null && part.renderer.enabled && eliteModules.Contains(part.renderer.name)) visible++;
        return visible;
    }

    /// <summary>Onsezi darbe pozu: canli iskelet orneklendikten hemen sonra yeni iskelet ayni kareye esitlenir.</summary>
    public void FollowLiveNow()
    {
        if (!hero && shown) FollowLive();
    }

    private void FollowLive()
    {
        if (follow == null || liveHips == null) return;
        Transform liveRoot = liveAnimator.transform;
        for (int i = 0; i < follow.Length; i++)
        {
            if (follow[i].live == null || follow[i].own == null) continue;
            if (follow[i].own == ownHips)
                ownHips.position = body.transform.TransformPoint(liveRoot.InverseTransformPoint(liveHips.position) * hipsRatio);
            follow[i].own.rotation = follow[i].live.rotation * follow[i].offset;
        }
    }

    /// <summary>
    /// Denetim (dusman): uzuv yonlerinin canli iskeletten en buyuk sapmasi (derece), iki ayak bileginden alttakinin zemine
    /// yuksekligi (m, yeni ve eski) ve govdenin dunya olcegi.
    /// </summary>
    public bool MeasureFollow(out float limbDegrees, out float ownFoot, out float liveFoot, out float worldScale)
    {
        limbDegrees = ownFoot = liveFoot = worldScale = 0f;
        if (follow == null || body == null) return false;
        var ownByName = new Dictionary<string, Transform>();
        var liveByName = new Dictionary<string, Transform>();
        foreach (Follow f in follow) { ownByName[f.own.name] = f.own; liveByName[f.own.name] = f.live; }
        string[] limbs = { "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot" };
        for (int i = 0; i < limbs.Length; i++)
        {
            if (i % 3 == 2) continue; // son kemik yalniz yonun ucu
            string a = "mixamorig:" + limbs[i], b = "mixamorig:" + limbs[i + 1];
            limbDegrees = Mathf.Max(limbDegrees, Vector3.Angle(ownByName[b].position - ownByName[a].position,
                liveByName[b].position - liveByName[a].position));
        }
        Vector3 up = Iso3DSettings.Tilt * Vector3.up;
        ownFoot = Mathf.Min(Vector3.Dot(ownByName["mixamorig:LeftFoot"].position - transform.position, up),
            Vector3.Dot(ownByName["mixamorig:RightFoot"].position - transform.position, up));
        liveFoot = Mathf.Min(Vector3.Dot(liveByName["mixamorig:LeftFoot"].position - transform.position, up),
            Vector3.Dot(liveByName["mixamorig:RightFoot"].position - transform.position, up));
        worldScale = body.transform.lossyScale.x;
        return true;
    }

    // Golge (Assassin): surucu renderer listesini yeni govde baglanmadan onbellege almis olabilir. Gorunmezlik oynanis
    // bilgisidir; eski govdenin O ANKI golge malzemesi (saydamligi surucu surer) yeni govdeye aynen uygulanir.
    private Material LegacyShade()
    {
        for (int i = 0; i < legacy.Count; i++)
        {
            Material m = legacy[i] != null ? legacy[i].sharedMaterial : null;
            if (m != null && m.name == "EnemyShade") return m;
        }
        return null;
    }

    private void SyncShade()
    {
        Material shade = LegacyShade();
        if (shade == null && appliedShade == null) return;
        for (int i = 0; i < parts.Count; i++)
        {
            SkinnedMeshRenderer r = parts[i].renderer;
            if (r == null) continue;
            if (shade == null)
            {
                r.sharedMaterials = partMaterials[i];
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            else if (r.sharedMaterial != shade)
            {
                var all = new Material[partMaterials[i].Length];
                for (int k = 0; k < all.Length; k++) all[k] = shade;
                r.sharedMaterials = all;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        appliedShade = shade;
    }

    /// <summary>Denetim: eski govde golgedeyse yeni govdenin gorunen her parcasi da ayni golge malzemesinde mi.</summary>
    public bool ShadeMatchesLegacy(out bool shaded)
    {
        Material shade = LegacyShade();
        shaded = shade != null;
        foreach (Part part in parts)
        {
            if (part.renderer == null || !part.renderer.enabled) continue;
            Material m = part.renderer.sharedMaterial;
            if (shade != null ? m != shade : m != null && m.name == "EnemyShade") return false;
        }
        return true;
    }

    private void AddGlows(SkinnedMeshRenderer smr, CharacterVisualCatalogSO.Entry entry)
    {
        Material[] materials = smr.sharedMaterials;
        for (int slot = 0; slot < materials.Length; slot++)
        {
            CharacterVisualCatalogSO.TierGlow glow = entry.glows.Find(g => g.material == materials[slot]
                && (g.objects == null || g.objects.Length == 0 || System.Array.IndexOf(g.objects, smr.name) >= 0));
            if (glow != null && glow.strength.Length > 0) glows.Add(new Glow { renderer = smr, slot = slot, strength = glow.strength });
        }
    }

    // Govde aglari. Eski kilic (Hero_Sword) HeroWeaponSocket'in; takili silah, neon kabugu ve sonradan eklenen efekt
    // nesneleri listeye girmez.
    private void CollectLegacy(Transform modelRoot, Transform source)
    {
        foreach (Renderer r in modelRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
            if (r.transform.IsChildOf(source)) continue;
            if (r.name == HeroWeaponSocket.LegacySwordName) continue;
            if (r.GetComponentInParent<WeaponVisual>() != null || r.GetComponent<TempoNeonShellPart>() != null) continue;
            if (r.gameObject.hideFlags != HideFlags.None) continue;
            legacy.Add(r);
            legacyEnabled.Add(r.enabled);
        }
    }

    private void SetShown(bool on)
    {
        shown = on;
        for (int i = 0; i < legacy.Count; i++)
            if (legacy[i] != null) legacy[i].enabled = !on && legacyEnabled[i];
        appliedTier = -1; // moduller yeniden hesaplanir
        // Eski aglar gizliyken Animator kemikleri guncellemeyi birakmasin (yeni iskelet onlari izler).
        if (liveAnimator != null) liveAnimator.cullingMode = on ? AnimatorCullingMode.AlwaysAnimate : liveCulling;
        if (!on)
        {
            foreach (Part part in parts)
                if (part.renderer != null) part.renderer.enabled = false;
        }
        else if (cloth != null) cloth.Reset();

        // Vurus parlamasi yeni govdeyi toplasin.
        ModelHitFlash flash = GetComponentInParent<ModelHitFlash>();
        if (flash != null) flash.InvalidateRenderers();
    }

    private void LateUpdate()
    {
        if (body == null) return;
        // Olen dusmanda DeathSlice modeli gizler: burada hicbir renderer yeniden acilmaz, iskelet ve kumas durur.
        if (!hero && (enemy == null || enemy.IsDying && !AnyPartVisible()))
        {
            // Gorunum olum sirasinda kapandiysa yalniz durum iner; parcalar zaten gizli, eski model de geri acilmaz.
            if (!AstralSlice.Active) shown = false;
            return;
        }
        if (shown != AstralSlice.Active) SetShown(AstralSlice.Active);
        if (!shown) return;

        if (!hero && eliteModules.Count > 0 && elite != SliceState.eliteLook) SetElite(SliceState.eliteLook);
        TickSpins();
        int tier = CurrentTier();
        TempoBladeForm form = hero ? HeroFormState.Current : TempoBladeForm.None;
        if (tier != appliedTier || form != appliedForm) ApplyState(form, tier);
        if (!hero)
        {
            SyncShade();
            FollowLive();
        }
        cloth.Tick(Time.deltaTime);
    }

    private bool AnyPartVisible()
    {
        for (int i = 0; i < parts.Count; i++)
            if (parts[i].renderer != null && parts[i].renderer.enabled) return true;
        return false;
    }

    // T4 modulleri yalniz Taskin'in gercek durumunda ya da F10 onizlemesinde acilir.
    private int CurrentTier()
    {
        TempoManager tm = TempoManager.Instance;
        if ((hero && SliceState.previewT4) || (tm != null && tm.EffectiveTierIndex >= 4)) return 4;
        return tm != null ? Mathf.Clamp((int)tm.CurrentTier, 0, 3) : 0;
    }

    private void ApplyState(TempoBladeForm form, int tier)
    {
        appliedForm = form;
        appliedTier = tier;
        foreach (Part part in parts)
        {
            if (part.renderer == null) continue;
            // Manifestte olmayan ag gizli kalmaz ama form kurali da uygulanamaz: koprü bunu hata sayar.
            part.renderer.enabled = part.module == null || part.module.Visible(form, tier)
                                    || (elite && eliteModules.Contains(part.renderer.name));
        }
        foreach (Glow glow in glows)
        {
            if (glow.renderer == null) continue;
            glow.renderer.GetPropertyBlock(block, glow.slot);
            block.SetFloat(EmissionStrengthId, glow.strength[Mathf.Min(tier, glow.strength.Length - 1)] * (elite ? eliteEmission : 1f));
            glow.renderer.SetPropertyBlock(block, glow.slot);
        }
    }

    /// <summary>Denetim: kademeyle surulen isima yuvasi sayisi ve su an yazili en buyuk siddet.</summary>
    public int GlowState(out float strongest)
    {
        strongest = 0f;
        var read = new MaterialPropertyBlock();
        foreach (Glow glow in glows)
        {
            if (glow.renderer == null) continue;
            glow.renderer.GetPropertyBlock(read, glow.slot);
            strongest = Mathf.Max(strongest, read.GetFloat(EmissionStrengthId));
        }
        return glows.Count;
    }

    /// <summary>Denetim: gorunen moduller ve gorunur eski ag sayisi.</summary>
    public void Describe(out string visibleModules, out int visibleLegacy)
    {
        var names = new List<string>();
        foreach (Part part in parts)
            if (part.renderer != null && part.renderer.enabled) names.Add(part.renderer.name);
        names.Sort(System.StringComparer.Ordinal);
        visibleModules = string.Join(",", names);
        visibleLegacy = 0;
        foreach (Renderer r in legacy)
            if (r != null && r.enabled) visibleLegacy++;
    }

    private void OnDestroy()
    {
        if (shown)
            for (int i = 0; i < legacy.Count; i++)
                if (legacy[i] != null) legacy[i].enabled = legacyEnabled[i];
        if (body != null) Destroy(body);
    }
}
