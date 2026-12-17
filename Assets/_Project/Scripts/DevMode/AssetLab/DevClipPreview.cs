#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Lab modelinde tek klip oynatici (Playables, elle degerlendirme). Hiz, dongu, duraklatma, kare / normalize zamana
/// sarma ve kare adimi. Grafik DirectorUpdateMode.Manual'dir: zaman yalniz Tick'te (olceksiz saat) ilerler, oyunun
/// Time.timeScale'inden ve DevTime duraklatmasindan bagimsizdir. Kok hareketi uygulanmaz (model yerinde kalir).
/// </summary>
public sealed class DevClipPreview
{
    private PlayableGraph graph;
    private AnimationClipPlayable playable;
    private Animator animator;
#if UNITY_EDITOR
    private Avatar reviewAvatar;
#endif

    public AnimationClip Clip { get; private set; }
    public float Time { get; private set; }
    public float Speed = 1f;
    public bool Loop = true;
    public bool Paused;
    public bool Valid => graph.IsValid() && Clip != null;
    public float Length => Clip != null ? Mathf.Max(0.0001f, Clip.length) : 0f;
    public float FrameRate => Clip != null && Clip.frameRate > 0f ? Clip.frameRate : 30f;
    public int FrameCount => Clip != null ? Mathf.Max(1, Mathf.RoundToInt(Length * FrameRate)) : 0;
    public int Frame => Mathf.Clamp(Mathf.FloorToInt(Time * FrameRate + 1e-4f), 0, FrameCount);
    public float Normalized => Clip != null ? Time / Length : 0f;

    /// <summary>Klibi modelin Animator'u uzerinde baslatir. Uyumsuzlukta (humanoid klip / generic model) neden doner.</summary>
    public bool Play(Animator target, AnimationClip clip, out string reason)
    {
        Dispose();
        if (target == null) { reason = "Modelde Animator yok."; return false; }
        if (clip == null) { reason = "Klip yok."; return false; }
        reason = "";
        if (clip.isHumanMotion && (target.avatar == null || !target.avatar.isHuman))
            reason = "Uyarı: klip Humanoid, modelin avatarı Humanoid değil; model hareket etmeyebilir.";
        else if (!clip.isHumanMotion && clip.legacy)
        {
            reason = "Legacy (Animation bileşeni) klibi Playables ile oynatılamaz.";
            return false;
        }
        animator = target;
#if UNITY_EDITOR
        // CH NPC konuşmaları doğrudan Human.rig yollarını sürer. Lab avatarı Humanoid klibe dönünce geri yüklenir.
        if (!clip.isHumanMotion && clip.name.StartsWith("Npc_", System.StringComparison.Ordinal) &&
            target.name.StartsWith("ch_npc_", System.StringComparison.Ordinal) && target.isHuman)
        {
            reviewAvatar = target.avatar;
            target.avatar = null;
            target.Rebind();
        }
#endif
        animator.applyRootMotion = false;
        Clip = clip;
        graph = PlayableGraph.Create("DevAssetLab.ClipPreview");
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var output = AnimationPlayableOutput.Create(graph, "Lab", animator);
        playable = AnimationClipPlayable.Create(graph, clip);
        playable.SetApplyFootIK(false);
        output.SetSourcePlayable(playable);
        graph.Play();
        Time = 0f;
        Paused = false;
        Evaluate();
        return true;
    }

    public void Tick(float unscaledDt)
    {
        if (!Valid) return;
        if (!Paused)
        {
            float t = Time + unscaledDt * Speed;
            if (Loop) { t %= Length; if (t < 0f) t += Length; }
            else if (t >= Length) { t = Length; Paused = true; }
            else if (t < 0f) { t = 0f; Paused = true; }
            Time = t;
        }
        Evaluate();
    }

    public void SetTime(float seconds)
    {
        if (Clip == null) return;
        Time = Mathf.Clamp(seconds, 0f, Length);
        Evaluate();
    }

    public void SetNormalized(float n) => SetTime(Mathf.Clamp01(n) * Length);

    public void SetFrame(int frame) => SetTime(Mathf.Clamp(frame, 0, FrameCount) / FrameRate);

    public void Step(int frames)
    {
        Paused = true;
        SetFrame(Frame + frames);
    }

    /// <summary>
    /// Poz kaniti icin kemik: Humanoid ise sag el, degilse ilk derili kemik. Kare adimindan once / sonra bu kemigin
    /// dunya donusu karsilastirilirsa klibin gercekten poz urettigi gorulur.
    /// </summary>
    public Transform ProbeBone()
    {
        if (animator == null) return null;
        if (animator.isHuman)
        {
            foreach (HumanBodyBones hb in new[] { HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand })
            {
                Transform h = animator.GetBoneTransform(hb);
                if (h != null) return h;
            }
        }
        foreach (SkinnedMeshRenderer smr in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (smr.bones != null && smr.bones.Length > 2) return smr.bones[smr.bones.Length / 2];
        return null;
    }

    private void Evaluate()
    {
        if (!Valid) return;
        playable.SetTime(Time);
        graph.Evaluate(0f);
    }

    public void Dispose()
    {
        if (graph.IsValid()) graph.Destroy();
#if UNITY_EDITOR
        if (animator != null && reviewAvatar != null)
        {
            animator.avatar = reviewAvatar;
            animator.Rebind();
        }
        reviewAvatar = null;
#endif
        Clip = null;
        animator = null;
        Time = 0f;
    }
}
#endif
