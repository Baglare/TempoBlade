using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Art/Animations/Hero/ kliplerinden kahramanin Animator Controller'ini kurar ve Player.prefab'a baglar.
/// Durumlar: Locomotion (Idle1 &lt;-&gt; Run, Speed ile), Attack1-3, Parry, Dodge, Hit, Death, IdleVariant 2-3.
/// Tekrar calistirilinca controller'i bastan kurar (Hero.controller uzerine yazar). Onay ister.
/// </summary>
public static class HeroAnimatorSetup
{
    private const string Folder = "Assets/_Project/Art/Animations/Hero/";
    private const string ControllerPath = Folder + "Hero.controller";
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

    [MenuItem("TempoBlade/2.5D/4 - Kahraman Animatorunu Kur")]
    private static void Run()
    {
        var clips = LoadClips();
        var missing = new[] { "Hero_Run", "Hero_Slash1" }.Where(r => !clips.ContainsKey(r)).ToList();
        if (!clips.Keys.Any(k => k.StartsWith("Hero_Idle"))) missing.Add("Hero_Idle*");
        if (missing.Count > 0)
        {
            EditorUtility.DisplayDialog("Kahraman animasyonu",
                "Su klipler bulunamadi: " + string.Join(", ", missing) +
                "\nDosyalarin Unity'ye ice aktarildigindan emin ol (Unity'ye don, ice aktarma bitsin).", "Tamam");
            return;
        }

        var idles = RankIdles(clips);
        if (!EditorUtility.DisplayDialog("Kahraman animasyonu",
                $"Bulunan klipler: {string.Join(", ", clips.Keys.OrderBy(k => k))}\n\n" +
                $"Ana bekleme (en az hareket eden): {idles[0]}\n" +
                (idles.Count > 1 ? $"Rastgele varyasyonlar: {string.Join(", ", idles.Skip(1))}\n\n" : "\n") +
                $"- {ControllerPath} kurulacak (varsa uzerine yazilir).\n" +
                $"- {PlayerPrefabPath}: kahramanin Animator'una baglanir, HeroAnimatorDriver eklenir; prefab kaydedilir.\n\nDevam edilsin mi?",
                "Evet", "Vazgec"))
            return;

        var controller = BuildController(clips, idles);

        var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
        try
        {
            var visual = root.GetComponentInChildren<Iso3DVisual>(true);
            var animator = visual != null ? visual.GetComponentInChildren<Animator>(true) : null;
            if (animator == null)
            {
                EditorUtility.DisplayDialog("Kahraman animasyonu",
                    "Player.prefab'da kahramanin Animator'u yok. Once '3 - Kahraman Modelini Player'a Tak' menusunu calistir.", "Tamam");
                return;
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            var driver = visual.GetComponent<HeroAnimatorDriver>();
            if (driver == null) driver = visual.gameObject.AddComponent<HeroAnimatorDriver>();
            driver.animator = animator;

            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        Debug.Log($"HeroAnimatorSetup: {ControllerPath} kuruldu ve Player.prefab'a baglandi ({clips.Count} klip).");
    }

    private static Dictionary<string, AnimationClip> LoadClips()
    {
        var result = new Dictionary<string, AnimationClip>();
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Folder.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip != null) result[System.IO.Path.GetFileNameWithoutExtension(path)] = clip;
        }
        return result;
    }

    /// <summary>
    /// Bekleme kliplerini hareket miktarina gore siralar: Humanoid kas egrilerinin (kok haric) degisim
    /// araliklarinin toplami. En dusuk = en sakin duran = ana bekleme.
    /// </summary>
    private static List<string> RankIdles(Dictionary<string, AnimationClip> clips)
    {
        return clips.Keys.Where(k => k.StartsWith("Hero_Idle"))
            .OrderBy(k => MotionAmount(clips[k]))
            .ThenBy(k => k)
            .ToList();
    }

    private static float MotionAmount(AnimationClip clip)
    {
        float total = 0f;
        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
        {
            string p = binding.propertyName;
            if (p.StartsWith("Root") || p.StartsWith("Motion")) continue;
            var curve = AnimationUtility.GetEditorCurve(clip, binding);
            if (curve == null || curve.length == 0) continue;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var key in curve.keys)
            {
                if (key.value < min) min = key.value;
                if (key.value > max) max = key.value;
            }
            total += max - min;
        }
        return total;
    }

    private static AnimatorController BuildController(Dictionary<string, AnimationClip> clips, List<string> idles)
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ac.AddParameter("AttackIndex", AnimatorControllerParameterType.Int);
        ac.AddParameter("AttackSpeed", AnimatorControllerParameterType.Float);
        ac.AddParameter("IdleVariantIndex", AnimatorControllerParameterType.Int);
        ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
        foreach (var t in new[] { "Attack", "Parry", "Dodge", "Hit", "IdleVariant" })
            ac.AddParameter(t, AnimatorControllerParameterType.Trigger);
        var p = ac.parameters;
        foreach (var param in p) if (param.name == "AttackSpeed") param.defaultFloat = 1f;
        ac.parameters = p;

        var sm = ac.layers[0].stateMachine;

        // Locomotion
        var loco = ac.CreateBlendTreeInController("Locomotion", out var tree, 0);
        tree.blendParameter = "Speed";
        tree.AddChild(clips[idles[0]], 0f);
        tree.AddChild(clips["Hero_Run"], 1f);
        sm.defaultState = loco;

        // Bekleme varyasyonlari: ana beklemeden sonra gelen (en fazla 2) klip, rastgele aralikla
        for (int i = 1; i < idles.Count && i <= 2; i++)
            AddIdleVariant(sm, loco, clips, idles[i], i - 1);

        // Saldirilar
        for (int i = 0; i < 3; i++)
        {
            string name = $"Hero_Slash{i + 1}";
            if (!clips.TryGetValue(name, out var clip)) continue;
            var st = sm.AddState($"Attack{i + 1}");
            st.motion = clip;
            st.speedParameterActive = true;
            st.speedParameter = "AttackSpeed";
            var t = sm.AddAnyStateTransition(st);
            t.AddCondition(AnimatorConditionMode.If, 0, "Attack");
            t.AddCondition(AnimatorConditionMode.Equals, i, "AttackIndex");
            t.hasExitTime = false; t.duration = 0.05f; t.canTransitionToSelf = true;
            ReturnTo(st, loco, 0.85f, 0.12f);
        }

        AddAction(sm, loco, clips, "Hero_Parry", "Parry", "Parry", 1.6f);
        AddAction(sm, loco, clips, "Hero_Dodge", "Dodge", "Dodge", 1.8f);
        AddAction(sm, loco, clips, "Hero_Hit", "Hit", "Hit", 1.3f);

        if (clips.TryGetValue("Hero_Death", out var death))
        {
            var st = sm.AddState("Death");
            st.motion = death;
            var t = sm.AddAnyStateTransition(st);
            t.AddCondition(AnimatorConditionMode.If, 0, "Dead");
            t.hasExitTime = false; t.duration = 0.1f; t.canTransitionToSelf = false;
        }

        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
        return ac;
    }

    private static void AddIdleVariant(AnimatorStateMachine sm, AnimatorState loco, Dictionary<string, AnimationClip> clips, string clipName, int index)
    {
        if (!clips.TryGetValue(clipName, out var clip)) return;
        var st = sm.AddState(clipName.Replace("Hero_", ""));
        st.motion = clip;
        var t = loco.AddTransition(st);
        t.AddCondition(AnimatorConditionMode.If, 0, "IdleVariant");
        t.AddCondition(AnimatorConditionMode.Equals, index, "IdleVariantIndex");
        t.AddCondition(AnimatorConditionMode.Less, 0.05f, "Speed");
        t.hasExitTime = false; t.duration = 0.2f;
        var move = st.AddTransition(loco);
        move.AddCondition(AnimatorConditionMode.Greater, 0.05f, "Speed");
        move.hasExitTime = false; move.duration = 0.1f;
        ReturnTo(st, loco, 0.95f, 0.25f);
    }

    private static void AddAction(AnimatorStateMachine sm, AnimatorState loco, Dictionary<string, AnimationClip> clips,
        string clipName, string stateName, string trigger, float speed)
    {
        if (!clips.TryGetValue(clipName, out var clip)) return;
        var st = sm.AddState(stateName);
        st.motion = clip;
        st.speed = speed;
        var t = sm.AddAnyStateTransition(st);
        t.AddCondition(AnimatorConditionMode.If, 0, trigger);
        t.hasExitTime = false; t.duration = 0.05f; t.canTransitionToSelf = true;
        ReturnTo(st, loco, 0.85f, 0.15f);
    }

    private static void ReturnTo(AnimatorState from, AnimatorState to, float exitTime, float duration)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = true; t.exitTime = exitTime; t.duration = duration;
    }
}
