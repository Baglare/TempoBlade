using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Bridge V2, animasyon: Art/Animations/AstralV2/**/*.move.json (tb.move.manifest/1 ve tb.stance.manifest/1) -> dilimin
/// KENDI kutuphanesi ve setleri (AstralSlice/Animations). V1 dokunulmazligi (sozlesme 4b): ortak kutuphane ve setler yalniz
/// okunur. Darbe ani ve adim hizi manifestten gelir. V2 klibi olmayan silah turu ve dusman, ortak sete basvurur.
/// Clash klipleri tepki olarak kaydedilir. Sword x Duelist kurali yalniz tepki (Bind/Bind) verir, KLIP yazmaz: klipli kural
/// ApplyBand'de sonuc bandini yok sayardi. Boylece dengede Bind, ezici zaferde FollowThrough/Stagger cifti setlerden gelir.
/// Klipler 1,90 m icin cozuldu; farki SliceClashSpacing yalniz gorselde kapatir.
/// </summary>
public static class AstralAnimBridge
{
    private const string ClipRoot = "Assets/_Project/Art/Animations/AstralV2";
    private const string SharedLibraryPath = "Assets/_Project/Resources/CombatAnimationLibrary.asset";

    /// <summary>Ilk temas penceresi (basis, kalkis) / frameCount. Basis > kalkis olabilir: pencere dongu basindan gecer, siralanmaz.</summary>
    private static bool Contact(Dictionary<string, object> data, string side, out Vector2 window)
    {
        window = Vector2.zero;
        float frames = AssetStudioBridge.Json.Float(data, "frameCount", 0f);
        var contacts = data.TryGetValue("contacts", out object value) ? value as Dictionary<string, object> : null;
        List<object> windows = AssetStudioBridge.Json.List(contacts, side);
        if (frames <= 0f || windows.Count == 0 || !(windows[0] is List<object> w) || w.Count < 2
            || !(w[0] is double on) || !(w[1] is double off) || on == off) return false;
        window = new Vector2((float)on / frames, (float)off / frames);
        return true;
    }

    public static CombatAnimationLibrarySO Build(string root, List<string> errors, Dictionary<string, object> report, List<AnimationClip> clips)
    {
        var shared = AssetDatabase.LoadAssetAtPath<CombatAnimationLibrarySO>(SharedLibraryPath);
        if (shared == null)
        {
            errors.Add("ortak animasyon kutuphanesi yok: " + SharedLibraryPath);
            return null;
        }
        if (!Directory.Exists(ClipRoot))
        {
            report["durum"] = "AstralV2 klibi yok; dilim ortak kutuphaneyi kullanir";
            return null;
        }

        string folder = root + "/Animations";
        VfxTextures.EnsureFolder(folder);
        var heroSets = new SortedDictionary<string, CombatAnimationSetSO>(StringComparer.Ordinal);
        var enemySets = new SortedDictionary<string, CombatAnimationSetSO>(StringComparer.Ordinal);
        // Tarifteki "setFallback": bu setin olmayan kliplerine bakilan dusman turu (Ors Parcasi -> Boss).
        var enemyFallbacks = new SortedDictionary<string, string>(StringComparer.Ordinal);
        int attacks = 0, stances = 0, reactions = 0, defenses = 0;

        foreach (string file in Directory.GetFiles(ClipRoot, "*.move.json", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
        {
            string path = file.Replace('\\', '/');
            string label = Path.GetFileName(path);
            if (!(AssetStudioBridge.Json.Parse(File.ReadAllText(path)) is Dictionary<string, object> data))
            {
                errors.Add(label + ": okunamadi");
                continue;
            }
            string clipName = AssetStudioBridge.Json.Str(data, "clip");
            string fbx = Path.GetDirectoryName(path).Replace('\\', '/') + "/" + clipName + ".fbx";
            AnimationClip clip = LoadClip(fbx, errors, label);
            if (clip == null) continue;
            clips.Add(clip);

            string enemyType = AssetStudioBridge.Json.Str(data, "enemyType");
            string weaponType = AssetStudioBridge.Json.Str(data, "weaponType");
            bool enemy = !string.IsNullOrEmpty(enemyType);
            if (!enemy && string.IsNullOrEmpty(weaponType))
            {
                errors.Add(label + ": ne enemyType ne weaponType var");
                continue;
            }
            CombatAnimationSetSO set = enemy
                ? Set(enemySets, enemyType, folder + "/AstralEnemySet_" + enemyType + ".asset")
                : Set(heroSets, weaponType, folder + "/AstralHeroSet_" + weaponType + ".asset");
            string attackId = AssetStudioBridge.Json.Str(data, "attackId") ?? "";
            var clipSpec = data.TryGetValue("spec", out object specValue) ? specValue as Dictionary<string, object> : null;
            string fallbackType = AssetStudioBridge.Json.Str(clipSpec, "setFallback");
            if (enemy && !string.IsNullOrEmpty(fallbackType))
            {
                if (enemyFallbacks.TryGetValue(enemyType, out string had) && had != fallbackType)
                    errors.Add(label + ": setFallback celisiyor (" + had + " / " + fallbackType + ")");
                else enemyFallbacks[enemyType] = fallbackType;
            }

            string schema = AssetStudioBridge.Json.Str(data, "schema");
            if (schema == "tb.move.manifest/1")
            {
                float impact = AssetStudioBridge.Json.Float(data, "impactNormalized", -1f);
                if (!Enum.TryParse(AssetStudioBridge.Json.Str(data, "motion"), out AttackMotion motion) || impact <= 0f || impact >= 1f)
                {
                    errors.Add(label + ": motion ya da impactNormalized gecersiz");
                    continue;
                }
                // comboStep yazilmaz: ayni klip birden cok adimda oynar.
                set.attacks.Add(new AttackAnimationEntry
                {
                    motion = motion, attackId = attackId, comboStep = -1, clip = clip, speed = 1f, impactNormalized = impact
                });
                attacks++;
                // Tarifteki "variants": ayni klibin baska bir saldiri kimligi icin kalkisin ortasindan baslayan kullanimi
                // (fromWindup: hazirligin orani; klipte hazirlik bastan darbeye kadardir).
                foreach (object v in AssetStudioBridge.Json.List(clipSpec, "variants"))
                {
                    var variant = v as Dictionary<string, object>;
                    string variantId = AssetStudioBridge.Json.Str(variant, "attackId");
                    float from = AssetStudioBridge.Json.Float(variant, "fromWindup", -1f);
                    if (string.IsNullOrEmpty(variantId) || from < 0f || from >= 0.9f)
                    {
                        errors.Add(label + ": variants girdisi gecersiz (attackId ve 0-0,9 fromWindup gerekir)");
                        continue;
                    }
                    set.attacks.Add(new AttackAnimationEntry
                    {
                        motion = motion, attackId = variantId, comboStep = -1, clip = clip, speed = 1f, impactNormalized = impact,
                        startNormalized = from * impact
                    });
                    attacks++;
                }
                continue;
            }
            if (schema != "tb.stance.manifest/1")
            {
                errors.Add(label + ": taninmayan sema " + schema);
                continue;
            }

            string kind = AssetStudioBridge.Json.Str(data, "kind");
            if (kind == "clash")
            {
                var spec = data.TryGetValue("spec", out object value) ? value as Dictionary<string, object> : null;
                if (!Enum.TryParse(AssetStudioBridge.Json.Str(spec, "reaction"), out ClashReaction reaction))
                {
                    errors.Add(label + ": spec.reaction gecersiz");
                    continue;
                }
                set.reactions.Add(new ReactionAnimationEntry { reaction = reaction, clip = clip, speed = 1f, proceduralBlend = 0f });
                reactions++;
                continue;
            }
            // Hat 2D: tarifte "defenseMove" olan Parry klibi baglamsal savunma klibidir (genel Parry durusunun yerine gecmez).
            var defSpec = data.TryGetValue("spec", out object defValue) ? defValue as Dictionary<string, object> : null;
            string defenseMove = AssetStudioBridge.Json.Str(defSpec, "defenseMove");
            if (kind == "parry" && !string.IsNullOrEmpty(defenseMove))
            {
                if (Array.IndexOf(DefenseAnimationMatch.Moves, defenseMove) < 0)
                {
                    errors.Add(label + ": taninmayan savunma hareketi " + defenseMove);
                    continue;
                }
                float activeEnd = AssetStudioBridge.Json.Float(defSpec, "activeEnd", 0.6f);
                float keyPose = AssetStudioBridge.Json.Float(defSpec, "keyPose", 0f);
                set.defenses.Add(new DefenseAnimationEntry
                {
                    move = defenseMove, weaponKey = attackId, clip = clip, speed = 1f, activeEnd01 = Mathf.Clamp(activeEnd, 0.05f, 1f),
                    keyPose01 = Mathf.Clamp(keyPose, 0f, Mathf.Clamp(activeEnd, 0.05f, 1f))
                });
                defenses++;
                continue;
            }
            if (!Enum.TryParse(kind, true, out StanceKind stance))
            {
                errors.Add(label + ": taninmayan durus " + kind);
                continue;
            }
            var entry = new StanceAnimationEntry { kind = stance, weaponKey = attackId, clip = clip, speed = 1f };
            if (stance == StanceKind.Run || stance == StanceKind.Sprint || stance == StanceKind.SprintFast
                || stance == StanceKind.Walk || stance == StanceKind.WalkFast)
            {
                entry.strideSpeed = AssetStudioBridge.Json.Float(data, "strideSpeedScaled",
                    stance == StanceKind.Run ? AssetStudioBridge.Json.Float(data, "strideSpeed", -1f) : -1f);
                if (entry.strideSpeed <= 0f)
                {
                    errors.Add(label + ": kosuda strideSpeed yok (ayak kayar)");
                    continue;
                }
                // Tek klipte bile bos pencere butun takimi dogrusal evreye dusurur (GaitSync): sessizce gecilmez.
                if (!Contact(data, "L", out entry.contactLeft) || !Contact(data, "R", out entry.contactRight))
                {
                    errors.Add(label + ": contacts.L / contacts.R okunamadi (adim evresi eslenemez)");
                    continue;
                }
            }
            set.stances.Add(entry);
            stances++;
        }

        string libraryPath = folder + "/AstralCombatAnimationLibrary.asset";
        var library = LoadOrCreate<CombatAnimationLibrarySO>(libraryPath);
        library.defaultHeroSet = shared.defaultHeroSet;
        library.defaultEnemySet = shared.defaultEnemySet;
        // Once ortak baglamalar; V2 seti olan tur ve dusman kendi setini alir.
        library.heroSets = shared.heroSets
            .Where(b => b != null && !heroSets.ContainsKey(b.weaponType.ToString()))
            .Select(b => new WeaponAnimationBinding { weaponType = b.weaponType, set = b.set }).ToList();
        foreach (KeyValuePair<string, CombatAnimationSetSO> pair in heroSets)
        {
            if (Enum.TryParse(pair.Key, out WeaponType type))
                library.heroSets.Add(new WeaponAnimationBinding { weaponType = type, set = pair.Value });
            else errors.Add("taninmayan silah turu: " + pair.Key);
        }
        library.enemySets = shared.enemySets
            .Where(b => b != null && !enemySets.Keys.Any(k => string.Equals(b.enemyKey, "Enemy_" + k, StringComparison.OrdinalIgnoreCase)))
            .Select(b => new EnemyAnimationBinding { enemyKey = b.enemyKey, set = b.set }).ToList();
        foreach (KeyValuePair<string, CombatAnimationSetSO> pair in enemySets)
            library.enemySets.Add(new EnemyAnimationBinding { enemyKey = "Enemy_" + pair.Key, set = pair.Value });
        foreach (KeyValuePair<string, CombatAnimationSetSO> pair in enemySets)
        {
            pair.Value.fallback = null;
            if (!enemyFallbacks.TryGetValue(pair.Key, out string fallbackType)) continue;
            CombatAnimationSetSO fb = library.EnemySet("Enemy_" + fallbackType);
            if (fb == null || fb == pair.Value || fb == library.defaultEnemySet) errors.Add(pair.Key + ": yedek set bulunamadi (" + fallbackType + ")");
            else pair.Value.fallback = fb;
        }
        // Derin kopya: ortak kurallar ve pozlar paylasilmaz.
        library.clashRules = shared.clashRules.Select(r => JsonUtility.FromJson<ClashRule>(JsonUtility.ToJson(r))).ToList();
        library.reactionPoses = shared.reactionPoses.Select(p => JsonUtility.FromJson<ReactionPose>(JsonUtility.ToJson(p))).ToList();
        // Savunma kurallari (2D): ortak kutuphanede bossa dilimde de bos kalir, calisma aninda varsayilan tablo gecer.
        library.defenseRules = (shared.defenseRules ?? new List<DefenseAnimationRule>())
            .Select(r => JsonUtility.FromJson<DefenseAnimationRule>(JsonUtility.ToJson(r))).ToList();
        for (int i = 0; i < library.clashRules.Count; i++)
        {
            library.clashRules[i].playerClip = shared.clashRules[i].playerClip;
            library.clashRules[i].enemyClip = shared.clashRules[i].enemyClip;
        }

        if (HasReaction(heroSets, "Sword", ClashReaction.Bind) && HasReaction(enemySets, "Duelist", ClashReaction.Bind))
        {
            library.clashRules.Add(new ClashRule
            {
                note = "dilim: Sword x Duelist", weaponType = WeaponType.Sword, enemyKey = "Enemy_Duelist",
                playerReaction = ClashReaction.Bind, enemyReaction = ClashReaction.Bind, intensity = 1f
            });
            report["clashRule"] = "Sword x Enemy_Duelist: Bind/Bind (klipsiz; bant korunur)";
        }
        else errors.Add("Sword x Duelist Clash Bind klipleri eksik");

        foreach (CombatAnimationSetSO set in heroSets.Values.Concat(enemySets.Values)) EditorUtility.SetDirty(set);
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();

        report["heroSets"] = string.Join(", ", heroSets.Keys);
        report["enemySets"] = string.Join(", ", enemySets.Keys);
        report["attacks"] = attacks;
        report["stances"] = stances;
        report["reactions"] = reactions;
        report["defenses"] = defenses;
        return library;
    }

    private static bool HasReaction(SortedDictionary<string, CombatAnimationSetSO> sets, string key, ClashReaction reaction) =>
        sets.TryGetValue(key, out CombatAnimationSetSO set) && set.reactions.Any(r => r.reaction == reaction && r.clip != null);

    private static AnimationClip LoadClip(string fbx, List<string> errors, string label)
    {
        AnimationClip[] found = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();
        if (found.Length != 1)
        {
            errors.Add($"{label}: {fbx} icinde {found.Length} klip var (1 bekleniyordu)");
            return null;
        }
        // Insansi aktarim basarisizsa klip kahramanda hicbir sey oynatmaz.
        if (!found[0].isHumanMotion)
        {
            errors.Add(label + ": klip Humanoid degil");
            return null;
        }
        return found[0];
    }

    private static CombatAnimationSetSO Set(SortedDictionary<string, CombatAnimationSetSO> sets, string key, string path)
    {
        if (sets.TryGetValue(key, out CombatAnimationSetSO set)) return set;
        set = LoadOrCreate<CombatAnimationSetSO>(path);
        set.label = "Astral dilimi: " + key;
        set.attacks = new List<AttackAnimationEntry>();
        set.reactions = new List<ReactionAnimationEntry>();
        set.stances = new List<StanceAnimationEntry>();
        set.defenses = new List<DefenseAnimationEntry>();
        sets[key] = set;
        return set;
    }

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;
        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }
}
