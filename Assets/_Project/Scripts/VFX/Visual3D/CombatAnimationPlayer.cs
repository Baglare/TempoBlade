using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Animator Controller'in USTUNE veriyle gelen klipleri oynatir ve prosedurel tepki pozlari ekler.
///
/// Neden: silah turu x hareket x dusman saldirisi kadar klip icin Animator Controller'a durum eklemek
/// olceklenmez. Bu bilesen herhangi bir Humanoid klibi (CombatAnimationSetSO'dan) Playables ile Animator
/// ciktisinin ustune karistirir; klip bitince agirlik sifira iner ve Controller (yurume/bekleme) geri gelir.
/// Controller hic degismez; klip verilmezse suruculer Controller tetiklerine duser.
///
/// Prosedurel tepki (ReactionPose): klip gerektirmeden omurga/gogus/kol kemiklerine karakter uzayinda kisa
/// bir donus zarfi uygular (LateUpdate). Carpisma eslesmeleri klipsiz de birbirinden ayirt edilir.
/// Yalnizca gorunum; oynanisa dokunmaz.
/// </summary>
[DisallowMultipleComponent]
public class CombatAnimationPlayer : MonoBehaviour
{
    public Animator animator;

    [Tooltip("Klip gecis sureleri (sn).")]
    public float defaultFadeIn = 0.06f;
    public float defaultFadeOut = 0.14f;

    // ---- klip katmani
    private PlayableGraph graph;
    private AnimationMixerPlayable mixer;
    private AnimationPlayableOutput output;
    private readonly AnimationClipPlayable[] slots = new AnimationClipPlayable[2];
    private readonly float[] slotWeights = new float[2];
    private int activeSlot = -1;
    private float clipDuration;   // hiz uygulanmis sure (sn)
    private float clipElapsed;
    private float fadeIn, fadeOut, exitNormalized;
    private float outputWeight;
    private bool clipPlaying;

    // ---- prosedurel tepki
    private static readonly HumanBodyBones[] PoseBones =
    {
        HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head,
        HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperArm
    };
    private readonly Transform[] bones = new Transform[PoseBones.Length];
    private readonly Quaternion[] lastWritten = new Quaternion[PoseBones.Length];
    private readonly Quaternion[] baseRotation = new Quaternion[PoseBones.Length];
    private readonly bool[] wrote = new bool[PoseBones.Length];
    private bool bonesResolved;
    private ReactionPose pose;
    private float poseIntensity;
    private float poseElapsed;
    private bool poseActive;
    private Transform modelRoot;
    private Vector3 appliedRootOffset;

    /// <summary>Su an veriyle gelen bir klip oynuyor mu.</summary>
    public bool IsPlayingClip => clipPlaying;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
    }

    private void OnDisable()
    {
        StopClip(true);
        ClearPose();
    }

    private void OnDestroy()
    {
        if (graph.IsValid()) graph.Destroy();
    }

    // ------------------------------------------------------------------ klip

    /// <summary>
    /// Klibi Controller'in ustunde oynatir. <paramref name="exit"/> klibin bitmis sayilacagi an (0-1);
    /// o andan itibaren Controller'a geri karisir.
    /// </summary>
    public bool Play(AnimationClip clip, float speed = 1f, float fadeInSeconds = -1f, float fadeOutSeconds = -1f, float exit = 0.9f, float startNormalized = 0f)
    {
        if (clip == null || animator == null || !isActiveAndEnabled) return false;
        if (!EnsureGraph()) return false;

        speed = Mathf.Max(0.05f, speed);
        int slot = activeSlot == 0 ? 1 : 0;
        ReleaseSlot(slot);

        var playable = AnimationClipPlayable.Create(graph, clip);
        playable.SetApplyFootIK(false);
        playable.SetSpeed(speed);
        playable.SetTime(Mathf.Clamp01(startNormalized) * clip.length);
        graph.Connect(playable, 0, mixer, slot);
        slots[slot] = playable;
        if (activeSlot < 0 || !clipPlaying)
        {
            // Oynayan klip yok (ya da sonuyordu): yeni klip tek basina, cikis agirligi yumusakca yukselir.
            ReleaseSlot(slot == 0 ? 1 : 0);
            slotWeights[slot] = 1f;
        }
        else
        {
            slotWeights[slot] = 0f; // oynayan klipten capraz gecis
        }
        activeSlot = slot;

        fadeIn = fadeInSeconds >= 0f ? fadeInSeconds : defaultFadeIn;
        fadeOut = fadeOutSeconds >= 0f ? fadeOutSeconds : defaultFadeOut;
        exitNormalized = Mathf.Clamp(exit, 0.1f, 1f);
        clipDuration = clip.length * (1f - Mathf.Clamp01(startNormalized)) / speed;
        clipElapsed = 0f;
        clipPlaying = true;
        ApplyWeights();
        return true;
    }

    /// <summary>Oynayan klibi keser (carpisma, sersemleme, olum).</summary>
    public void StopClip(bool immediate = false)
    {
        if (!clipPlaying && outputWeight <= 0f) return;
        clipPlaying = false;
        if (immediate)
        {
            outputWeight = 0f;
            if (graph.IsValid())
            {
                output.SetWeight(0f);
                ReleaseSlot(0);
                ReleaseSlot(1);
            }
            activeSlot = -1;
        }
    }

    private bool EnsureGraph()
    {
        if (graph.IsValid()) return true;
        graph = PlayableGraph.Create("CombatAnimation_" + name);
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        mixer = AnimationMixerPlayable.Create(graph, 2);
        output = AnimationPlayableOutput.Create(graph, "CombatAction", animator);
        output.SetSourcePlayable(mixer);
        output.SetWeight(0f);
        graph.Play();
        return graph.IsValid();
    }

    private void ReleaseSlot(int slot)
    {
        if (!graph.IsValid()) return;
        if (slots[slot].IsValid())
        {
            graph.Disconnect(mixer, slot);
            slots[slot].Destroy();
        }
        slots[slot] = default;
        slotWeights[slot] = 0f;
    }

    private void Update()
    {
        if (!graph.IsValid() || activeSlot < 0) return;
        float dt = Time.deltaTime;

        if (clipPlaying)
        {
            clipElapsed += dt;
            // yuvalar arasi capraz gecis
            int other = activeSlot == 0 ? 1 : 0;
            float step = fadeIn <= 0f ? 1f : dt / fadeIn;
            slotWeights[activeSlot] = Mathf.MoveTowards(slotWeights[activeSlot], 1f, step);
            slotWeights[other] = Mathf.MoveTowards(slotWeights[other], 0f, step);
            outputWeight = Mathf.MoveTowards(outputWeight, 1f, step);

            if (clipElapsed >= clipDuration * exitNormalized)
                clipPlaying = false;
        }
        else
        {
            outputWeight = Mathf.MoveTowards(outputWeight, 0f, fadeOut <= 0f ? 1f : dt / fadeOut);
            if (outputWeight <= 0f)
            {
                ReleaseSlot(0);
                ReleaseSlot(1);
                activeSlot = -1;
            }
        }

        ApplyWeights();
    }

    private void ApplyWeights()
    {
        if (!graph.IsValid()) return;
        mixer.SetInputWeight(0, slotWeights[0]);
        mixer.SetInputWeight(1, slotWeights[1]);
        output.SetWeight(Mathf.Clamp01(outputWeight));
    }

    // ------------------------------------------------------------------ prosedurel tepki

    /// <summary>Kisa bir tepki pozu oynatir (carpisma, bastirilma, sarsilma).</summary>
    public void PlayReaction(ClashReaction reaction, float intensity = 1f)
    {
        var p = ClashChoreography.PoseFor(reaction);
        if (p == null) return;
        pose = p;
        poseIntensity = Mathf.Max(0f, intensity);
        poseElapsed = 0f;
        poseActive = true;
    }

    private void ClearPose()
    {
        poseActive = false;
        if (modelRoot != null && appliedRootOffset != Vector3.zero)
        {
            modelRoot.localPosition -= appliedRootOffset;
            appliedRootOffset = Vector3.zero;
        }
    }

    private void ResolveBones()
    {
        bonesResolved = true;
        if (animator == null) return;
        modelRoot = animator.transform;
        if (!animator.isHuman) return;
        for (int i = 0; i < PoseBones.Length; i++)
            bones[i] = animator.GetBoneTransform(PoseBones[i]);
        // Gogus kemigi olmayan iskeletlerde ust omurgayi kullan.
        if (bones[1] == null) bones[1] = animator.GetBoneTransform(HumanBodyBones.UpperChest);
    }

    private void LateUpdate()
    {
        if (!poseActive && appliedRootOffset == Vector3.zero) return;
        if (!bonesResolved) ResolveBones();
        if (modelRoot == null) return;

        // Onceki karede yazdigimiz kok kaymasini geri al (Animator kok konumuna dokunmuyor).
        if (appliedRootOffset != Vector3.zero)
        {
            modelRoot.localPosition -= appliedRootOffset;
            appliedRootOffset = Vector3.zero;
        }
        if (!poseActive || pose == null) return;

        poseElapsed += Time.deltaTime;
        float a = Mathf.Max(0.001f, pose.attack), h = Mathf.Max(0f, pose.hold), r = Mathf.Max(0.001f, pose.release);
        float w;
        if (poseElapsed < a) w = EaseOut(poseElapsed / a);
        else if (poseElapsed < a + h) w = 1f;
        else if (poseElapsed < a + h + r) w = 1f - EaseInOut((poseElapsed - a - h) / r);
        else { poseActive = false; return; }
        w *= poseIntensity;

        Quaternion root = modelRoot.rotation;
        Quaternion rootInv = Quaternion.Inverse(root);
        ApplyBone(0, pose.spine, w, root, rootInv);
        ApplyBone(1, pose.chest, w, root, rootInv);
        ApplyBone(2, pose.head, w, root, rootInv);
        ApplyBone(3, pose.weaponArm, w, root, rootInv);
        ApplyBone(4, pose.weaponForearm, w, root, rootInv);
        ApplyBone(5, pose.offArm, w, root, rootInv);

        appliedRootOffset = pose.rootOffset * w;
        modelRoot.localPosition += appliedRootOffset;
    }

    /// <summary>Kemigi karakter uzayinda (model koku) dondurur; iskeletin yerel eksenlerinden bagimsizdir.</summary>
    private void ApplyBone(int index, Vector3 euler, float weight, Quaternion root, Quaternion rootInv)
    {
        var bone = bones[index];
        if (bone == null || euler == Vector3.zero) { wrote[index] = false; return; }

        // Animator bu karede kemigi yazmadiysa (gorunmuyor/culled) kendi onceki yazdigimiz donusun ustune binme.
        if (wrote[index] && bone.localRotation == lastWritten[index])
            bone.localRotation = baseRotation[index];
        baseRotation[index] = bone.localRotation;

        Quaternion delta = Quaternion.Euler(euler * weight);
        bone.rotation = root * delta * rootInv * bone.rotation;
        lastWritten[index] = bone.localRotation;
        wrote[index] = true;
    }

    private static float EaseOut(float t) { t = Mathf.Clamp01(t); return 1f - (1f - t) * (1f - t); }
    private static float EaseInOut(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
}
