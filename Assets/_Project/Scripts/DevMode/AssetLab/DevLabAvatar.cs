#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Laboratuvar gosterim kopyasi icin calisma aninda Humanoid avatar kurar. Asset Studio kahraman agi (CharacterVisualCatalog
/// model) mixamo adli kemikleri tasir ama dilimde canli iskelete baglanir; tek basina Generic avatarla gelir ve Humanoid
/// kahraman klipleri onu oynatmaz ("modelin avatari Humanoid degil", poz hic degismez). Burada kemikler Mixamo adlarindan insan
/// kemiklerine eslenir (AvatarBuilder.BuildHumanAvatar, mevcut poz T-poz dinlenme pozu varsayilir); gecerli avatar cikmazsa
/// model oldugu gibi birakilir ve neden doner. Asset'e yazilmaz.
/// </summary>
public static class DevLabAvatar
{
    // (mixamo adi, insan kemigi, mixamo ust kemigi): her kemik yalniz ustunun alt agacinda aranir (ayni adli yinelenen kemik, or. kostum
    // iskeleti, hiyerarsiyi bozmasin: AvatarBuilder "X is not an ancestor of Y" hatasi).
    private static readonly (string mixamo, string human, string parent, bool required)[] Map =
    {
        ("Hips", "Hips", null, true), ("Spine", "Spine", "Hips", true), ("Spine1", "Chest", "Spine", false), ("Spine2", "UpperChest", "Spine1", false),
        ("Neck", "Neck", "Spine2|Spine1|Spine", false), ("Head", "Head", "Neck|Spine2|Spine1|Spine", true),
        ("LeftShoulder", "LeftShoulder", "Spine2|Spine1|Spine", false), ("LeftArm", "LeftUpperArm", "LeftShoulder|Spine2|Spine1|Spine", true),
        ("LeftForeArm", "LeftLowerArm", "LeftArm", true), ("LeftHand", "LeftHand", "LeftForeArm", true),
        ("RightShoulder", "RightShoulder", "Spine2|Spine1|Spine", false), ("RightArm", "RightUpperArm", "RightShoulder|Spine2|Spine1|Spine", true),
        ("RightForeArm", "RightLowerArm", "RightArm", true), ("RightHand", "RightHand", "RightForeArm", true),
        ("LeftUpLeg", "LeftUpperLeg", "Hips", true), ("LeftLeg", "LeftLowerLeg", "LeftUpLeg", true), ("LeftFoot", "LeftFoot", "LeftLeg", true), ("LeftToeBase", "LeftToes", "LeftFoot", false),
        ("RightUpLeg", "RightUpperLeg", "Hips", true), ("RightLeg", "RightLowerLeg", "RightUpLeg", true), ("RightFoot", "RightFoot", "RightLeg", true), ("RightToeBase", "RightToes", "RightFoot", false),
    };

    /// <summary>Alt agacta (kok dahil) adi eslesen en sig kemik (genislik oncelikli).</summary>
    private static Transform FindShallow(Transform under, string name)
    {
        var q = new Queue<Transform>();
        q.Enqueue(under);
        while (q.Count > 0)
        {
            Transform t = q.Dequeue();
            if (Stripped(t.name) == name) return t;
            for (int i = 0; i < t.childCount; i++) q.Enqueue(t.GetChild(i));
        }
        return null;
    }

    private static string Stripped(string name)
    {
        int i = name.LastIndexOf(':');
        return i >= 0 ? name.Substring(i + 1) : name;
    }

    /// <summary>
    /// Modelin Humanoid olmayan Animator'una Humanoid avatar verir (Animator yoksa ekler). Donus: avatar kuruldu ya da zaten
    /// Humanoid. reason: basarisizlik nedeni ya da bilgi.
    /// </summary>
    public static bool Ensure(GameObject root, ref Animator animator, out string reason)
    {
        reason = "";
        if (animator != null && animator.avatar != null && animator.avatar.isHuman && animator.avatar.isValid) { reason = "zaten Humanoid"; return true; }
        Transform top = animator != null ? animator.transform : root.transform;
        var all = new List<Transform>(top.GetComponentsInChildren<Transform>(true));
        // Birden cok Hips varsa (yinelenen iskelet) en cok eslesen kemigi olan alt agac secilir.
        Transform hips = null; int bestScore = -1;
        foreach (Transform t in all)
        {
            if (Stripped(t.name) != "Hips") continue;
            int score = 0;
            foreach (var m in Map) if (FindShallow(t, m.mixamo) != null) score++;
            if (score > bestScore) { bestScore = score; hips = t; }
        }
        if (hips == null) { reason = "Hips kemiği bulunamadı: Humanoid avatar kurulamadı."; return false; }
        var found = new Dictionary<string, Transform> { ["Hips"] = hips };
        var humans = new List<HumanBone> { new HumanBone { boneName = hips.name, humanName = "Hips", limit = new HumanLimit { useDefaultValues = true } } };
        foreach (var m in Map)
        {
            if (m.parent == null) continue;
            Transform bone = null;
            foreach (string parentName in m.parent.Split('|'))
            {
                if (!found.TryGetValue(parentName, out Transform pt)) continue;
                Transform c = null;
                for (int k = 0; k < pt.childCount && c == null; k++) c = FindShallow(pt.GetChild(k), m.mixamo);
                if (c != null) { bone = c; break; }
            }
            if (bone == null)
            {
                if (m.required) { reason = "Gerekli kemik üst kemiğinin altında bulunamadı: " + m.mixamo + " (üst: " + m.parent + ")"; return false; }
                continue;
            }
            found[m.mixamo] = bone;
            humans.Add(new HumanBone { boneName = bone.name, humanName = m.human, limit = new HumanLimit { useDefaultValues = true } });
        }
        // AvatarBuilder kemikleri ADLA bulur: secilen iskeletin disindaki ayni adli kemikler (kostum / ikinci iskelet) gecici olarak
        // yeniden adlandirilir, kurulum bitince geri yazilir.
        var inSkeleton = new HashSet<Transform>(hips.GetComponentsInChildren<Transform>(true));
        var skeletonNames = new HashSet<string>();
        foreach (Transform t in inSkeleton) skeletonNames.Add(t.name);
        var renamed = new List<(Transform t, string name)>();
        foreach (Transform t in all)
            if (!inSkeleton.Contains(t) && skeletonNames.Contains(t.name)) { renamed.Add((t, t.name)); t.name = t.name + "__lab" + renamed.Count; }
        try
        {
            return Build(root, top, all, humans, ref animator, out reason);
        }
        finally { foreach ((Transform t, string name) in renamed) if (t != null) t.name = name; }
    }

    private static bool Build(GameObject root, Transform top, List<Transform> all, List<HumanBone> humans, ref Animator animator, out string reason)
    {
        var skeleton = new SkeletonBone[all.Count];
        for (int i = 0; i < all.Count; i++)
            skeleton[i] = new SkeletonBone { name = all[i].name, position = all[i].localPosition, rotation = all[i].localRotation, scale = all[i].localScale };
        var desc = new HumanDescription
        {
            human = humans.ToArray(), skeleton = skeleton,
            upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
            armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
        };
        Avatar av = AvatarBuilder.BuildHumanAvatar(top.gameObject, desc);
        if (av == null || !av.isValid || !av.isHuman) { reason = "AvatarBuilder geçerli Humanoid avatar üretmedi."; return false; }
        av.name = root.name + " (lab avatar)";
        if (animator == null) animator = top.gameObject.AddComponent<Animator>();
        animator.avatar = av;
        animator.applyRootMotion = false;
        reason = "Humanoid avatar çalışma anında kuruldu (" + humans.Count + " kemik)";
        return true;
    }
}
#endif
