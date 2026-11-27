using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Dovus animasyon kutuphanesini (Resources/CombatAnimationLibrary) klip dosyalarinin ADINDAN kurar.
///
/// Klipler: Assets/_Project/Art/Animations/Hero/ (kahraman) ve .../Animations/Enemies/ (dusmanlara ozel; istege bagli).
/// Hepsi Humanoid oldugu icin ayni klip her modelde calisir; dusmanlara ozel klip yoksa kahramanin kilic seti kullanilir.
///
/// Ad kurali (buyuk/kucuk harf duyarsiz, parcalar "_" ile ayrilir):
///   Hero_[Silah_]Hareket[N].fbx          ornek: Hero_Greatsword_Overhead.fbx, Hero_Spear_Thrust2.fbx, Hero_RTL.fbx
///   Hero_[Silah_]Clash_Tepki.fbx         ornek: Hero_Clash_RecoilLeft.fbx, Hero_Katana_Clash_Bind.fbx
///   Enemy_Tip_Hareket[_kimlik].fbx       ornek: Enemy_Duelist_Overhead_cleave.fbx, Enemy_Warden_Slam_punish.fbx
///   Enemy_Tip_Clash_Tepki.fbx            ornek: Enemy_Melee_Clash_Stagger.fbx
/// Silah: Sword, DualBlades, Greatsword, Spear, Katana, Scythe, DemonHand (yazilmazsa butun silahlarin varsayilani).
/// Hareket: RTL (sagdan sola), LTR (soldan saga), Overhead, Rising, Thrust, Spin, Slam, Bash, Lunge, Cast, Shot.
/// Tepki: RecoilBack, RecoilLeft, RecoilRight, BladeDown, BladeUp, Bind, FollowThrough, Stagger.
/// Eski adlar: Hero_Slash1 = RTL, Hero_Slash2 = LTR, Hero_Slash3 = Overhead (kliplerden olculdu).
///
/// Tekrar calistirilabilir: setlerdeki klip listeleri klasorden yeniden kurulur (ayni klibin hiz/darbe ayari korunur);
/// kutuphanedeki carpisma kurallari ve tepki pozlari KORUNUR (bossa ornekler/varsayilanlar eklenir). Sahneye dokunmaz.
/// </summary>
public static class CombatAnimationSetup
{
    private const string HeroClipFolder = "Assets/_Project/Art/Animations/Hero";
    private const string EnemyClipFolder = "Assets/_Project/Art/Animations/Enemies";
    private const string SetFolder = "Assets/_Project/ScriptableObjects/Animations/Combat";
    private const string LibraryPath = "Assets/_Project/Resources/CombatAnimationLibrary.asset";

    private static readonly Dictionary<string, AttackMotion> MotionTokens = new Dictionary<string, AttackMotion>(StringComparer.OrdinalIgnoreCase)
    {
        { "RTL", AttackMotion.SlashRightToLeft }, { "RightToLeft", AttackMotion.SlashRightToLeft },
        { "LTR", AttackMotion.SlashLeftToRight }, { "LeftToRight", AttackMotion.SlashLeftToRight },
        { "Overhead", AttackMotion.Overhead }, { "Rising", AttackMotion.Rising }, { "Thrust", AttackMotion.Thrust },
        { "Spin", AttackMotion.Spin }, { "Slam", AttackMotion.Slam }, { "Bash", AttackMotion.Bash },
        { "Lunge", AttackMotion.Lunge }, { "Cast", AttackMotion.Cast }, { "Shot", AttackMotion.Shot },
    };

    /// <summary>Mevcut Mixamo klipleri: Blender'da sag elin yorungesi olculerek siniflandirildi (hareket, darbe ani).</summary>
    private static readonly Dictionary<string, (AttackMotion motion, float impact)> LegacyNames =
        new Dictionary<string, (AttackMotion, float)>(StringComparer.OrdinalIgnoreCase)
        {
            { "Slash1", (AttackMotion.SlashRightToLeft, 0.41f) },
            { "Slash2", (AttackMotion.SlashLeftToRight, 0.49f) },
            { "Slash3", (AttackMotion.Overhead, 0.55f) },
        };

    private class ParsedClip
    {
        public AnimationClip clip;
        public bool enemy;
        public string enemyKey;          // "Enemy_Duelist"
        public WeaponType weapon = WeaponType.Unknown;
        public bool isReaction;
        public ClashReaction reaction;
        public AttackMotion motion;
        public string attackId = "";
        public float impact = 0.45f;
    }

    [MenuItem("TempoBlade/Animasyon/Dovus Animasyon Kutuphanesini Kur")]
    private static void Run()
    {
        var parsed = new List<ParsedClip>();
        var skipped = new List<string>();
        Collect(HeroClipFolder, parsed, skipped);
        if (AssetDatabase.IsValidFolder(EnemyClipFolder)) Collect(EnemyClipFolder, parsed, skipped);

        var heroAttacks = parsed.Where(p => !p.enemy).ToList();
        if (heroAttacks.Count == 0)
        {
            EditorUtility.DisplayDialog("Dovus animasyonlari",
                $"{HeroClipFolder} icinde ad kuralina uyan saldiri klibi bulunamadi (ornek: Hero_Slash1, Hero_Greatsword_Overhead).", "Tamam");
            return;
        }

        string summary = string.Join("\n", parsed.Select(Describe).Take(24));
        if (parsed.Count > 24) summary += $"\n... (+{parsed.Count - 24})";
        if (!EditorUtility.DisplayDialog("Dovus animasyonlari",
                $"Bulunan klipler ({parsed.Count}):\n{summary}\n\n" +
                $"- {SetFolder}: silah/dusman setleri olusturulur ya da klip listeleri yenilenir.\n" +
                $"- {LibraryPath}: setler baglanir; carpisma kurallari ve tepki pozlari korunur (bossa varsayilanlar eklenir).\n\n" +
                "Devam edilsin mi?", "Evet", "Vazgec"))
            return;

        EnsureFolder(SetFolder);
        EnsureFolder(Path.GetDirectoryName(LibraryPath).Replace('\\', '/'));

        var library = AssetDatabase.LoadAssetAtPath<CombatAnimationLibrarySO>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<CombatAnimationLibrarySO>();
            AssetDatabase.CreateAsset(library, LibraryPath);
            Undo.RegisterCreatedObjectUndo(library, "Dovus animasyon kutuphanesi");
        }
        Undo.RecordObject(library, "Dovus animasyon kutuphanesi");

        // --- kahraman setleri: varsayilan (silah belirtilmemis klipler) + silaha ozel
        var defaultHero = BuildSet("HeroSet_Default", "Kahraman: varsayilan (tek elli kilic klipleri)", heroAttacks.Where(p => p.weapon == WeaponType.Unknown));
        library.defaultHeroSet = defaultHero;
        library.heroSets.RemoveAll(b => b == null || b.set == null);
        foreach (var group in heroAttacks.Where(p => p.weapon != WeaponType.Unknown).GroupBy(p => p.weapon))
        {
            // Silaha ozel set: kendi klipleri + eksik hareketler icin varsayilan klipler (ozel olan once gelir).
            var set = BuildSet($"HeroSet_{group.Key}", $"Kahraman: {group.Key}", group.Concat(heroAttacks.Where(p => p.weapon == WeaponType.Unknown)));
            var binding = library.heroSets.FirstOrDefault(b => b.weaponType == group.Key);
            if (binding == null) library.heroSets.Add(binding = new WeaponAnimationBinding { weaponType = group.Key });
            binding.set = set;
        }

        // --- dusman setleri
        var enemyClips = parsed.Where(p => p.enemy).ToList();
        var defaultEnemy = BuildSet("EnemySet_Default", "Dusman: varsayilan (kahramanin kilic klipleri)", heroAttacks.Where(p => p.weapon == WeaponType.Unknown));
        library.defaultEnemySet = defaultEnemy;
        library.enemySets.RemoveAll(b => b == null || b.set == null);
        foreach (var group in enemyClips.GroupBy(p => p.enemyKey, StringComparer.OrdinalIgnoreCase))
        {
            var set = BuildSet($"EnemySet_{group.Key.Substring("Enemy_".Length)}", $"Dusman: {group.Key}",
                group.Concat(heroAttacks.Where(p => p.weapon == WeaponType.Unknown)));
            var binding = library.enemySets.FirstOrDefault(b => string.Equals(b.enemyKey, group.Key, StringComparison.OrdinalIgnoreCase));
            if (binding == null) library.enemySets.Add(binding = new EnemyAnimationBinding { enemyKey = group.Key });
            binding.set = set;
        }

        // --- tepki pozlari: eksik olanlar kod varsayilaniyla eklenir (Inspector'dan ayarlanabilsin)
        foreach (ClashReaction reaction in Enum.GetValues(typeof(ClashReaction)))
        {
            if (reaction == ClashReaction.None || library.FindPose(reaction) != null) continue;
            library.reactionPoses.Add(ClashChoreography.DefaultPose(reaction));
        }

        // --- ornek ozel kurallar (yalnizca liste bossa): genel yon mantiginin ustune dusmana ozel eslesmeler
        if (library.clashRules.Count == 0)
        {
            library.clashRules.Add(new ClashRule { note = "Duelist yarmasi: kilitlenme", enemyKey = "Enemy_Duelist", enemyAttackId = "cleave",
                playerReaction = ClashReaction.Bind, enemyReaction = ClashReaction.Bind, intensity = 1.2f });
            library.clashRules.Add(new ClashRule { note = "Warden gurzu: kahraman sarsilir", enemyKey = "Enemy_Warden", enemyAttackId = "punish",
                playerReaction = ClashReaction.Stagger, enemyReaction = ClashReaction.BladeUp, intensity = 1.3f });
            library.clashRules.Add(new ClashRule { note = "Assassin saplamasi: yana savma", enemyKey = "Enemy_Assassin", enemyAttackId = "stab",
                playerReaction = ClashReaction.FollowThrough, enemyReaction = ClashReaction.RecoilLeft, intensity = 1.1f });
            library.clashRules.Add(new ClashRule { note = "Buyuk kilic yukaridan: ezip bastirir", weaponType = WeaponType.Greatsword, playerMotion = AttackMotion.Overhead,
                playerReaction = ClashReaction.FollowThrough, enemyReaction = ClashReaction.Stagger, intensity = 1.5f });
            library.clashRules.Add(new ClashRule { note = "Cift bicak: hizli kilit", weaponType = WeaponType.DualBlades, enemyMotion = AttackMotion.Overhead,
                playerReaction = ClashReaction.Bind, enemyReaction = ClashReaction.RecoilBack, intensity = 0.9f });
        }

        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        Debug.Log($"CombatAnimationSetup: {parsed.Count} klip islendi; kahraman seti {1 + library.heroSets.Count}, dusman seti {1 + library.enemySets.Count}, " +
                  $"carpisma kurali {library.clashRules.Count}, tepki pozu {library.reactionPoses.Count}." +
                  (skipped.Count > 0 ? " Adi kurala uymayan (atlandi): " + string.Join(", ", skipped) : ""));
        Selection.activeObject = library;
    }

    private static string Describe(ParsedClip p)
    {
        string who = p.enemy ? p.enemyKey : (p.weapon == WeaponType.Unknown ? "Kahraman" : $"Kahraman/{p.weapon}");
        string what = p.isReaction ? $"tepki {p.reaction}" : $"{p.motion}" + (string.IsNullOrEmpty(p.attackId) ? "" : $" [{p.attackId}]");
        return $"  {p.clip.name}: {who} - {what}";
    }

    private static void Collect(string folder, List<ParsedClip> result, List<string> skipped)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null) continue;
            var parsed = Parse(Path.GetFileNameWithoutExtension(path), clip);
            if (parsed != null) result.Add(parsed);
            else skipped.Add(Path.GetFileNameWithoutExtension(path));
        }
    }

    /// <summary>Dosya adini ad kuralina gore cozer; hareket/tepki bulunamazsa null (bekleme, kosu vb. klipler).</summary>
    private static ParsedClip Parse(string fileName, AnimationClip clip)
    {
        var parts = fileName.Split('_').Where(s => s.Length > 0).ToList();
        if (parts.Count < 2) return null;
        var p = new ParsedClip { clip = clip };
        int i = 1;
        if (parts[0].Equals("Enemy", StringComparison.OrdinalIgnoreCase))
        {
            if (parts.Count < 3) return null;
            p.enemy = true;
            p.enemyKey = "Enemy_" + parts[1];
            i = 2;
        }
        else if (!parts[0].Equals("Hero", StringComparison.OrdinalIgnoreCase)) return null;
        else if (Enum.TryParse(parts[1], true, out WeaponType weapon) && weapon != WeaponType.Unknown && parts.Count > 2)
        {
            p.weapon = weapon;
            i = 2;
        }

        if (i >= parts.Count) return null;
        if (parts[i].Equals("Clash", StringComparison.OrdinalIgnoreCase))
        {
            if (i + 1 >= parts.Count || !Enum.TryParse(TrimDigits(parts[i + 1]), true, out ClashReaction reaction) || reaction == ClashReaction.None) return null;
            p.isReaction = true;
            p.reaction = reaction;
            return p;
        }

        string token = TrimDigits(parts[i]);
        if (LegacyNames.TryGetValue(parts[i], out var legacy))
        {
            p.motion = legacy.motion;
            p.impact = legacy.impact;
        }
        else if (MotionTokens.TryGetValue(token, out var motion)) p.motion = motion;
        else return null;

        if (i + 1 < parts.Count) p.attackId = string.Join("_", parts.Skip(i + 1));
        return p;
    }

    private static string TrimDigits(string s) => s.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

    private static CombatAnimationSetSO BuildSet(string assetName, string label, IEnumerable<ParsedClip> clips)
    {
        string path = $"{SetFolder}/{assetName}.asset";
        var set = AssetDatabase.LoadAssetAtPath<CombatAnimationSetSO>(path);
        if (set == null)
        {
            set = ScriptableObject.CreateInstance<CombatAnimationSetSO>();
            AssetDatabase.CreateAsset(set, path);
            Undo.RegisterCreatedObjectUndo(set, "Dovus animasyon seti");
        }
        Undo.RecordObject(set, "Dovus animasyon seti");

        // Ayni klibin elle ayarlanmis hiz/darbe degerlerini koru.
        var oldAttacks = set.attacks.Where(a => a != null && a.clip != null).GroupBy(a => a.clip).ToDictionary(g => g.Key, g => g.First());
        var oldReactions = set.reactions.Where(r => r != null && r.clip != null).GroupBy(r => r.clip).ToDictionary(g => g.Key, g => g.First());
        set.label = label;
        set.attacks = new List<AttackAnimationEntry>();
        set.reactions = new List<ReactionAnimationEntry>();
        var seen = new HashSet<AnimationClip>();
        foreach (var p in clips)
        {
            if (!seen.Add(p.clip)) continue;
            if (p.isReaction)
            {
                oldReactions.TryGetValue(p.clip, out var old);
                set.reactions.Add(new ReactionAnimationEntry
                {
                    reaction = p.reaction, clip = p.clip,
                    speed = old != null ? old.speed : 1f,
                    proceduralBlend = old != null ? old.proceduralBlend : 0.35f
                });
            }
            else
            {
                oldAttacks.TryGetValue(p.clip, out var old);
                set.attacks.Add(new AttackAnimationEntry
                {
                    motion = p.motion, attackId = p.attackId, comboStep = old != null ? old.comboStep : -1, clip = p.clip,
                    speed = old != null ? old.speed : 1f,
                    impactNormalized = old != null ? old.impactNormalized : p.impact
                });
            }
        }
        EditorUtility.SetDirty(set);
        return set;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
