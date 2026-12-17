#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Asset Lab kataloglari: yalniz mevcut veriden okunur (hicbir asset yazilmaz).
/// - Karakter / dusman modelleri: CharacterVisualCatalogSO (AstralAssets: editorde AssetDatabase, build'de kayit), NPC
///   prefablari (Resources/Iliski/Npc).
/// - Silahlar: WeaponVisualCatalogSO (Resources/AssetStudio ve dilimin katalogu) ana / ikinci el prefablari.
/// - Malzemeler: katalogdaki modellerin ve silah prefablarinin paylasilan malzemeleri.
/// - Animasyonlar: CombatAnimationLibrarySO (Resources ve dilimin kutuphanesi) setlerinin saldiri / tepki / durus / savunma
///   klipleri, carpisma kurali klipleri, silah katalogunun studyo klipleri ve secili modelin Animator Controller klipleri.
/// - Silah verisi (zamanlama icin): ShopStock'taki ve bellekte yuklu WeaponSO'lar.
/// </summary>
public static class DevAssetCatalog
{
#if UNITY_EDITOR
    [Serializable] public class CharacterReview
    {
        public string id;
        public int version;
        public CharacterTech technical;
        [Serializable] public class CharacterTech
        {
            public string @base, prefab, enemyType;
            public float scale;
            public int tris, maxTris, maxMaterials;
            public bool elite;
        }
        public static CharacterReview From(string path)
        {
            if (!path.StartsWith("Assets/StudioReview/ch_", StringComparison.Ordinal)) return null;
            var file = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path), "review.json");
            if (!System.IO.File.Exists(file)) return null;
            var data = JsonUtility.FromJson<CharacterReview>(System.IO.File.ReadAllText(file));
            return data?.id == System.IO.Path.GetFileNameWithoutExtension(path) &&
                   !string.IsNullOrEmpty(data?.technical?.@base) ? data : null;
        }
    }
#endif
    public enum ModelKind { Kahraman, Dusman, Npc, Silah, Cevre }

    public sealed class ModelItem
    {
        public string name;
        public string source;
        public ModelKind kind;
        public GameObject prefab;
        public CharacterVisualCatalogSO.Entry entry;      // karakterler
        public WeaponVisualCatalogSO.Entry weapon;        // silahlar
        public WeaponVisualCatalogSO weaponCatalog;
    }

    public sealed class ClipItem
    {
        public AnimationClip clip;
        public string source;     // kutuphane / katalog / controller
        public string set;        // set etiketi
        public string role;       // Saldiri / Tepki / Durus / Savunma / Carpisma / Studyo / Controller
        public bool heroSet;
        public WeaponType weaponType = WeaponType.Unknown;
        public string enemyKey = "";
        public AttackAnimationEntry attack;
        public StanceAnimationEntry stance;
        public DefenseAnimationEntry defense;
        public ReactionAnimationEntry reaction;
        public string Label => (clip != null ? clip.name : "(klip yok)") + " · " + role + " · " + set;
    }

    public sealed class MaterialItem
    {
        public Material material;
        public string usedBy;
    }

    public static readonly List<ModelItem> Models = new List<ModelItem>();
    public static readonly List<ClipItem> Clips = new List<ClipItem>();
    public static readonly List<MaterialItem> Materials = new List<MaterialItem>();
    public static readonly List<WeaponSO> Weapons = new List<WeaponSO>();
    public static readonly List<string> Missing = new List<string>();
    public static bool Built { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Models.Clear(); Clips.Clear(); Materials.Clear(); Weapons.Clear(); Missing.Clear();
        Built = false;
    }

    public static void EnsureBuilt() { if (!Built) Rebuild(); }

    public static void Rebuild()
    {
        Models.Clear(); Clips.Clear(); Materials.Clear(); Weapons.Clear(); Missing.Clear();
        Built = true;

        // Karakterler
        var chars = AstralAssets.Load<CharacterVisualCatalogSO>(AstralGameplayLook.CharactersPath);
        if (chars == null) Missing.Add("Karakter görsel kataloğu yüklenemedi (" + AstralGameplayLook.CharactersPath + ")");
        else
            foreach (CharacterVisualCatalogSO.Entry e in chars.entries)
                if (e != null && e.model != null)
                    Models.Add(new ModelItem
                    {
                        name = (e.hero ? "Kahraman" : e.enemyType) + " · " + e.id, source = "CharacterVisualCatalog",
                        kind = e.hero ? ModelKind.Kahraman : ModelKind.Dusman, prefab = e.model, entry = e
                    });

        // NPC'ler (Resources)
        foreach (GameObject npc in Resources.LoadAll<GameObject>("Iliski/Npc"))
            Models.Add(new ModelItem { name = "NPC · " + npc.name, source = "Resources/Iliski/Npc", kind = ModelKind.Npc, prefab = npc });

        // Silahlar
        var seen = new HashSet<GameObject>();
        AddWeapons(Resources.Load<WeaponVisualCatalogSO>(WeaponVisualCatalogSO.ResourcePath), "Resources/" + WeaponVisualCatalogSO.ResourcePath, seen);
        AddWeapons(AstralAssets.Load<WeaponVisualCatalogSO>(AstralGameplayLook.WeaponsPath), "Dilim silah kataloğu", seen);

#if UNITY_EDITOR
        // Yalnız izole kopyaya gönderilmiş aday FBX'ler. Katalog ve build kayıtları değişmez.
        if (UnityEditor.AssetDatabase.IsValidFolder("Assets/StudioReview"))
        {
            var latest = new Dictionary<string, int>();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("", new[] { "Assets/StudioReview" }))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                var model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) continue;
                var source = Models.Find(m => m.entry != null && m.entry.id == model.name);
                var kind = source != null ? source.kind : model.GetComponentInChildren<SkinnedMeshRenderer>(true) != null
                    ? ModelKind.Dusman : model.name.EndsWith("_main", StringComparison.Ordinal) || model.name.EndsWith("_off", StringComparison.Ordinal)
                    ? ModelKind.Silah : ModelKind.Cevre;
                var entry = source?.entry;
                var ch = CharacterReview.From(path);
                if (ch != null)
                {
                    if (latest.TryGetValue(ch.id, out var revision))
                    {
                        if (revision >= ch.version) continue;
                        Models.RemoveAll(x => x.entry != null && x.entry.id == ch.id &&
                            x.source.StartsWith("Assets/StudioReview/ch_", StringComparison.Ordinal));
                    }
                    latest[ch.id] = ch.version;
                    // Sabit bir faz veya form. Canlı katalogdaki görünürlük tablosunu üstüne uygulama.
                    var tech = ch.technical;
                    kind = tech.@base == "hero_esik" ? ModelKind.Kahraman :
                        tech.@base.StartsWith("npc_", StringComparison.Ordinal) ? ModelKind.Npc : ModelKind.Dusman;
                    entry = new CharacterVisualCatalogSO.Entry { id = ch.id, model = model, enemyType = tech.enemyType,
                        hero = kind == ModelKind.Kahraman, unityScale = tech.scale };
                    if (!tech.elite)
                        entry.modules.Add(new CharacterVisualCatalogSO.Module { name = "Elite_Halo", forms = 0 });
                    if (kind == ModelKind.Npc)
                    {
                        var key = tech.@base.Substring(4);
                        string talk = "Assets/_Project/Art/Generated/Animations/Npc/Npc_" +
                            char.ToUpperInvariant(key[0]) + key.Substring(1) + "_Talk.fbx";
                        foreach (var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(talk))
                            if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal)
                                && !Clips.Exists(c => c.clip == clip))
                                Clips.Add(new ClipItem { clip = clip, source = talk, set = ch.id, role = "Konuşma" });
                    }
                }
                Models.Add(new ModelItem { name = "Aday · " + model.name, source = path, kind = kind,
                    prefab = model, entry = entry });
            }
        }
#endif

        // Animasyonlar
        var clipSeen = new HashSet<string>();
        AddLibrary(Resources.Load<CombatAnimationLibrarySO>(CombatAnimationLibrarySO.ResourcePath), "Resources/CombatAnimationLibrary", clipSeen);
        AddLibrary(AstralAssets.Load<CombatAnimationLibrarySO>(AstralGameplayLook.AnimationsPath), "Dilim kütüphanesi", clipSeen);

        // Malzemeler
        var matSeen = new Dictionary<Material, MaterialItem>();
        foreach (ModelItem m in Models)
        {
            if (m.prefab == null) continue;
            foreach (Renderer r in m.prefab.GetComponentsInChildren<Renderer>(true))
                foreach (Material mat in r.sharedMaterials)
                {
                    if (mat == null) continue;
                    if (matSeen.TryGetValue(mat, out MaterialItem it)) { if (it.usedBy.Length < 160) it.usedBy += ", " + m.name; continue; }
                    it = new MaterialItem { material = mat, usedBy = m.name };
                    matSeen[mat] = it;
                    Materials.Add(it);
                }
        }
        Materials.Sort((a, b) => string.CompareOrdinal(a.material.name, b.material.name));

        // Silah verisi
        var weaponSeen = new HashSet<WeaponSO>();
        ShopStockSO stock = ShopStockSO.Load();
        if (stock != null && stock.weapons != null)
            foreach (WeaponSO w in stock.weapons) if (w != null && weaponSeen.Add(w)) Weapons.Add(w);
        TestBuildAssetRegistrySO reg = TestBuildAssetRegistrySO.Load();
        if (reg != null && reg.extraWeapons != null)
            foreach (WeaponSO w in reg.extraWeapons) if (w != null && weaponSeen.Add(w)) Weapons.Add(w);
        foreach (WeaponSO w in Resources.FindObjectsOfTypeAll<WeaponSO>()) if (w != null && weaponSeen.Add(w)) Weapons.Add(w);
        Weapons.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
    }

    private static void AddWeapons(WeaponVisualCatalogSO cat, string source, HashSet<GameObject> seen)
    {
        if (cat == null) { Missing.Add("Silah görsel kataloğu yok: " + source); return; }
        foreach (WeaponVisualCatalogSO.Entry e in cat.entries)
        {
            if (e == null || e.mainPrefab == null || !seen.Add(e.mainPrefab)) continue;
            Models.Add(new ModelItem
            {
                name = "Silah · " + (string.IsNullOrEmpty(e.displayName) ? e.weaponId : e.displayName) + " (" + e.weaponType + ")",
                source = source, kind = ModelKind.Silah, prefab = e.mainPrefab, weapon = e, weaponCatalog = cat
            });
        }
        if (cat.studioClips != null)
            foreach (AnimationClip c in cat.studioClips)
                if (c != null) Clips.Add(new ClipItem { clip = c, source = source, set = "stüdyo klibi", role = "Stüdyo", heroSet = true });
    }

    private static void AddLibrary(CombatAnimationLibrarySO lib, string source, HashSet<string> seen)
    {
        if (lib == null) { Missing.Add("Animasyon kütüphanesi yok: " + source); return; }
        var sets = new List<(CombatAnimationSetSO set, bool hero, WeaponType type, string enemy)>();
        if (lib.defaultHeroSet != null) sets.Add((lib.defaultHeroSet, true, WeaponType.Unknown, ""));
        foreach (WeaponAnimationBinding b in lib.heroSets) if (b != null && b.set != null) sets.Add((b.set, true, b.weaponType, ""));
        if (lib.defaultEnemySet != null) sets.Add((lib.defaultEnemySet, false, WeaponType.Unknown, ""));
        foreach (EnemyAnimationBinding b in lib.enemySets) if (b != null && b.set != null) sets.Add((b.set, false, WeaponType.Unknown, b.enemyKey));
        foreach (var s in sets)
        {
            string label = (string.IsNullOrEmpty(s.set.label) ? s.set.name : s.set.label)
                           + (s.hero ? (s.type != WeaponType.Unknown ? " [" + s.type + "]" : " [varsayılan kahraman]") : (s.enemy.Length > 0 ? " [" + s.enemy + "]" : " [varsayılan düşman]"));
            AddSet(s.set, label, source, s.hero, s.type, s.enemy, seen);
        }
        foreach (ClashRule r in lib.clashRules)
        {
            if (r == null) continue;
            if (r.playerClip != null && seen.Add(source + "|clash|" + r.playerClip.name))
                Clips.Add(new ClipItem { clip = r.playerClip, source = source, set = "çarpışma kuralı " + r.note, role = "Çarpışma (oyuncu)", heroSet = true });
            if (r.enemyClip != null && seen.Add(source + "|clash|" + r.enemyClip.name))
                Clips.Add(new ClipItem { clip = r.enemyClip, source = source, set = "çarpışma kuralı " + r.note, role = "Çarpışma (düşman)" });
        }
    }

    private static void AddSet(CombatAnimationSetSO set, string label, string source, bool hero, WeaponType type, string enemy, HashSet<string> seen)
    {
        string key = source + "|" + set.GetEntityId() + "|" + label;
        if (!seen.Add(key)) return;
        if (set.attacks != null)
        foreach (AttackAnimationEntry e in set.attacks)
            if (e != null && e.clip != null)
                Clips.Add(new ClipItem { clip = e.clip, source = source, set = label, role = "Saldırı " + e.motion + (e.comboStep >= 0 ? " adım " + e.comboStep : ""), heroSet = hero, weaponType = type, enemyKey = enemy, attack = e });
        if (set.reactions != null)
        foreach (ReactionAnimationEntry e in set.reactions)
            if (e != null && e.clip != null)
                Clips.Add(new ClipItem { clip = e.clip, source = source, set = label, role = "Tepki " + e.reaction, heroSet = hero, weaponType = type, enemyKey = enemy, reaction = e });
        if (set.stances != null)
            foreach (StanceAnimationEntry e in set.stances)
                if (e != null && e.clip != null)
                    Clips.Add(new ClipItem { clip = e.clip, source = source, set = label, role = "Duruş " + e.kind, heroSet = hero, weaponType = type, enemyKey = enemy, stance = e });
        if (set.defenses != null)
            foreach (DefenseAnimationEntry e in set.defenses)
                if (e != null && e.clip != null)
                    Clips.Add(new ClipItem { clip = e.clip, source = source, set = label, role = "Savunma " + e.move, heroSet = hero, weaponType = type, enemyKey = enemy, defense = e });
        if (set.fallback != null && set.fallback != set) AddSet(set.fallback, label + " → yedek " + set.fallback.name, source, hero, type, enemy, seen);
    }

    /// <summary>Secili modelin Animator Controller klipleri (kahraman klipleri dahil) listeye eklenir; yinelenmez.</summary>
    public static int AddControllerClips(Animator animator, string modelName)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return 0;
        int added = 0;
        foreach (AnimationClip c in animator.runtimeAnimatorController.animationClips)
        {
            if (c == null || Clips.Exists(x => x.clip == c && x.role == "Controller")) continue;
            Clips.Add(new ClipItem { clip = c, source = "Animator Controller", set = modelName + " / " + animator.runtimeAnimatorController.name, role = "Controller", heroSet = true });
            added++;
        }
        return added;
    }

    /// <summary>Gorunur deneme: model, malzeme ve klip sayilari ile eksik kaynaklar.</summary>
    public static string Summary()
    {
        int chars = 0, npc = 0, weap = 0, env = 0;
        foreach (ModelItem m in Models)
        {
            if (m.kind == ModelKind.Npc) npc++;
            else if (m.kind == ModelKind.Silah) weap++;
            else if (m.kind == ModelKind.Cevre) env++;
            else chars++;
        }
        return chars + " karakter / düşman, " + npc + " NPC, " + weap + " silah, " + env + " çevre, " + Materials.Count + " malzeme, " + Clips.Count + " klip, " + Weapons.Count + " silah verisi"
               + (Missing.Count > 0 ? " · eksik: " + string.Join("; ", Missing) : "");
    }

    public static string KindLabel(ModelKind k) => k == ModelKind.Kahraman ? "Kahraman" : k == ModelKind.Dusman ? "Düşman" : k == ModelKind.Npc ? "NPC" : k == ModelKind.Cevre ? "Çevre" : "Silah";
}
#endif
