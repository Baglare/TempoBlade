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

    // ---- durus katmani (yalniz SetStance cagrilirsa kurulur; cagrilmazsa grafik ve agirliklar eskisiyle aynidir)
    private const int StanceInputs = 6;
    private AnimationMixerPlayable rootMixer;     // 0: durus, 1: eylem
    private AnimationMixerPlayable stanceMixer;   // 0: bekleme, 1: kosu, 2: sprint, 3: hizli sprint, 4: yuruyus, 5: hizli yuruyus (2-5 bos olabilir)
    private readonly AnimationClipPlayable[] stanceSlots = new AnimationClipPlayable[StanceInputs];
    private readonly AnimationClip[] stanceClips = new AnimationClip[StanceInputs];
    private readonly float[] gaitStride = new float[StanceInputs];
    private readonly float[] gaitWeight = new float[StanceInputs];
    private bool hasGaits;
    private float gaitPhaseRate;
    private readonly StanceAnimationEntry[] gaitEntries = new StanceAnimationEntry[StanceInputs];
    private readonly GaitSync gaitSync = new GaitSync();
    private readonly GaitSync.Gait[] gaitList = new GaitSync.Gait[GaitSync.Max];
    private readonly int[] gaitSlots = new int[GaitSync.Max];
    private int gaitCount;
    private bool stanceBuilt, stanceWanted;
    private float stanceWeight, stanceRun, stanceStride = 4f, stanceRunRate = 1f;
    private float stanceSuspendUntil = -1f;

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

    /// <summary>Oynayan eylem klibi (yoksa null). Olcum ve test icin.</summary>
    /// <summary>Olcum (K49): oynayan klibin o anki oynatma hizi; klip yoksa 0.</summary>
    public float CurrentClipSpeed => clipPlaying && activeSlot >= 0 && slots[activeSlot].IsValid() ? (float)slots[activeSlot].GetSpeed() : 0f;
    public AnimationClip CurrentClip => clipPlaying && activeSlot >= 0 && slots[activeSlot].IsValid() ? slots[activeSlot].GetAnimationClip() : null;

    /// <summary>Oynayan eylem klibinin ani (0-1; yoksa -1). Olcum ve test icin.</summary>
    public float CurrentClipNormalized
    {
        get
        {
            AnimationClip c = CurrentClip;
            return c != null && c.length > 0f ? (float)(slots[activeSlot].GetTime() / c.length) : -1f;
        }
    }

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

    /// <summary>
    /// Klibi gecis karisimi OLMADAN tam agirlikla baslatir; pozdaki ve HIZDAKI fark kemiklerde tutulur ve
    /// <paramref name="blendSeconds"/> icinde sondurulur (hiz koruyan harman). Capraz gecisin aksine iki hareketi ust uste
    /// bindirmez ve devam eden hareketi aniden durdurmaz. Yalniz durus katmani acikken cagrilir.
    /// </summary>
    public bool PlayInertial(AnimationClip clip, float speed, float blendSeconds, float fadeOutSeconds, float exit, float startNormalized = 0f)
    {
        EnsureInertia();
        bool ready = inertiaFrames >= 2;
        if (!Play(clip, speed, 0f, fadeOutSeconds, exit, startNormalized)) return false;
        int other = activeSlot == 0 ? 1 : 0;
        ReleaseSlot(other);
        slotWeights[activeSlot] = 1f;
        outputWeight = 1f;
        ApplyWeights();
        if (ready && blendSeconds > 0.01f)
        {
            inertiaPending = true;
            inertiaDuration = blendSeconds;
        }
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
                if (stanceBuilt) ApplyWeights(); // durus gorunur kalir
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

    // ------------------------------------------------------------------ durus katmani

    /// <summary>Durus katmani su an goruntuye katiliyor mu.</summary>
    public bool StanceActive => stanceBuilt && stanceWeight > 0f;

    /// <summary>
    /// Bekleme ve kosu kliplerini Controller'in ustune, eylem kliplerinin altina yerlestirir. Iki klip de null ise katman
    /// yumusakca kapanir. Ayni klipler yeniden verilirse hicbir sey yapmaz. <paramref name="runStrideSpeed"/> kosu klibinin
    /// normal hizdaki zemin hizidir (m/sn).
    /// </summary>
    public void SetStance(AnimationClip idle, AnimationClip run, float runStrideSpeed)
    {
        bool any = idle != null || run != null;
        if (!any) { stanceWanted = false; return; }
        if (idle == null) idle = run;
        if (run == null) run = idle;
        stanceStride = Mathf.Max(0.1f, runStrideSpeed);
        stanceWanted = true;
        if (stanceBuilt && stanceClips[0] == idle && stanceClips[1] == run) return;
        if (animator == null || !EnsureGraph()) { stanceWanted = false; return; }
        if (!stanceBuilt)
        {
            rootMixer = AnimationMixerPlayable.Create(graph, 2);
            stanceMixer = AnimationMixerPlayable.Create(graph, StanceInputs);
            graph.Connect(stanceMixer, 0, rootMixer, 0);
            output.SetSourcePlayable(rootMixer);
            graph.Connect(mixer, 0, rootMixer, 1);
            stanceBuilt = true;
            EnsureInertia();
        }
        SetStanceSlot(0, idle);
        SetStanceSlot(1, run);
        ApplyWeights();
    }

    /// <summary>
    /// Kosunun yanindaki adimlar (null olabilir). Yuruyus ya da sprint varsa butun adimlar <see cref="GaitSync"/> ile temas
    /// pencerelerinden eslenir; hicbiri yoksa kosu eski formulle oynar. <see cref="SetStance"/> sonrasinda cagrilir.
    /// </summary>
    public void SetGaits(StanceAnimationEntry run, StanceAnimationEntry walk, StanceAnimationEntry walkFast, StanceAnimationEntry sprint, StanceAnimationEntry fast)
    {
        // Katman kapanirken (olum, kapi) adimlar yerinde kalir: solma sirasinda poz sicramaz.
        if (!stanceBuilt || !stanceWanted) return;
        if (gaitEntries[1] == run && gaitEntries[4] == walk && gaitEntries[5] == walkFast && gaitEntries[2] == sprint && gaitEntries[3] == fast) return;
        gaitEntries[1] = run;
        gaitEntries[2] = sprint;
        gaitEntries[3] = fast;
        gaitEntries[4] = walk;
        gaitEntries[5] = walkFast;
        gaitCount = 0;
        bool extra = run != null && (walk != null || walkFast != null || sprint != null || fast != null);
        // Yavastan hizliya; her adim bir oncekinden belirgin hizli olmali, yoksa karisim tanimsizdir.
        AddGait(4, extra ? walk : null, run);
        AddGait(5, extra ? walkFast : null, run);
        AddGait(1, extra ? run : null, null);
        AddGait(2, extra ? sprint : null, null);
        AddGait(3, extra ? fast : null, null);
        hasGaits = gaitCount > 1;
        if (hasGaits) gaitSync.Set(gaitList, gaitCount);
        for (int slot = 1; slot < StanceInputs; slot++)
        {
            bool used = false;
            for (int k = 0; k < gaitCount; k++) used |= gaitSlots[k] == slot;
            gaitWeight[slot] = 0f;
            if (slot != 1) SetGaitSlot(slot, used && hasGaits ? gaitEntries[slot].clip : null);
        }
    }

    private static float GaitStride(StanceAnimationEntry e) => e.strideSpeed * Mathf.Max(0.1f, e.speed);

    private void AddGait(int slot, StanceAnimationEntry e, StanceAnimationEntry faster)
    {
        if (e == null || e.clip == null || e.clip.length <= 0.01f) return;
        float stride = GaitStride(e);
        if (stride <= 0.1f || (gaitCount > 0 && stride <= gaitStride[gaitSlots[gaitCount - 1]] * 1.02f)) return;
        if (faster != null && stride * 1.02f >= GaitStride(faster)) return;
        gaitStride[slot] = stride;
        gaitSlots[gaitCount] = slot;
        gaitList[gaitCount++] = new GaitSync.Gait
        {
            length = e.clip.length / Mathf.Max(0.1f, e.speed), stride = stride,
            leftOn = e.contactLeft.x, leftOff = e.contactLeft.y, rightOn = e.contactRight.x, rightOff = e.contactRight.y
        };
    }

    private void SetGaitSlot(int slot, AnimationClip clip)
    {
        if (clip != null) { SetStanceSlot(slot, clip); return; }
        if (stanceSlots[slot].IsValid())
        {
            graph.Disconnect(stanceMixer, slot);
            stanceSlots[slot].Destroy();
        }
        stanceSlots[slot] = default;
        stanceClips[slot] = null;
    }

    private void SetStanceSlot(int slot, AnimationClip clip)
    {
        if (stanceClips[slot] == clip && stanceSlots[slot].IsValid()) return;
        double phase = 0d;
        if (stanceSlots[slot].IsValid())
        {
            // Silah degisiminde dongu evresi korunur (kosu adimi basa sarmasin).
            float oldLength = stanceClips[slot] != null ? stanceClips[slot].length : 0f;
            if (oldLength > 0.01f) phase = stanceSlots[slot].GetTime() / oldLength % 1d;
            graph.Disconnect(stanceMixer, slot);
            stanceSlots[slot].Destroy();
        }
        var playable = AnimationClipPlayable.Create(graph, clip);
        playable.SetApplyFootIK(false);
        playable.SetTime(phase * clip.length);
        graph.Connect(playable, 0, stanceMixer, slot);
        stanceSlots[slot] = playable;
        stanceClips[slot] = clip;
    }

    /// <summary>Durus karisimini gercek zemin hizina (m/sn) esitler: kosu agirligi ve adim hizi.</summary>
    public void DriveStance(float groundSpeed)
    {
        if (!stanceBuilt) return;
        float target = Mathf.InverseLerp(0.15f, Mathf.Min(1.6f, stanceStride * 0.4f), groundSpeed);
        stanceRun = Mathf.MoveTowards(stanceRun, target, Time.deltaTime / 0.12f);
        stanceRunRate = Mathf.Clamp(groundSpeed / stanceStride, 0.55f, 1.9f);
        if (!hasGaits) return;
        gaitSync.Step(groundSpeed, Time.deltaTime);
        stanceRun = gaitSync.Loco;
        gaitPhaseRate = gaitSync.PhaseRate;
        for (int k = 0; k < gaitCount; k++) gaitWeight[gaitSlots[k]] = gaitSync.Weights[k];
    }

    /// <summary>
    /// Controller'in kendi durumu (klibi olmayan atilma, darbe, olum) gorunsun diye durus katmanini gecici olarak indirir.
    /// </summary>
    public void SuspendStance(float seconds)
    {
        if (!stanceBuilt) return;
        stanceSuspendUntil = Mathf.Max(stanceSuspendUntil, Time.time + Mathf.Max(0f, seconds));
    }

    private void UpdateStance()
    {
        if (!stanceBuilt || !graph.IsValid()) return;
        bool on = stanceWanted && Time.time >= stanceSuspendUntil;
        stanceWeight = Mathf.MoveTowards(stanceWeight, on ? 1f : 0f, Time.deltaTime / (on ? 0.18f : 0.06f));
        if (stanceSlots[1].IsValid()) stanceSlots[1].SetSpeed(hasGaits ? 0d : stanceRunRate);
        stanceMixer.SetInputWeight(0, 1f - stanceRun);
        stanceMixer.SetInputWeight(1, hasGaits ? stanceRun * gaitWeight[1] : stanceRun);
        for (int i = 2; i < StanceInputs; i++)
            if (stanceSlots[i].IsValid()) stanceMixer.SetInputWeight(i, stanceRun * gaitWeight[i]);
        // Zamanlar temaslara gore her kare yazilir (oynatma hizi 0).
        for (int k = 0; hasGaits && k < gaitCount; k++)
        {
            int slot = gaitSlots[k];
            if (!stanceSlots[slot].IsValid()) continue;
            stanceSlots[slot].SetSpeed(0d);
            stanceSlots[slot].SetTime(gaitSync.Times[k] * stanceClips[slot].length);
        }
        ApplyWeights();
    }

    private void Update()
    {
        UpdateAction();
        UpdateStance();
    }

    private void UpdateAction()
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
        if (!stanceBuilt)
        {
            output.SetWeight(Mathf.Clamp01(outputWeight));
            return;
        }
        // Sonuc = Controller x (1-durus)(1-eylem) + durus x (1-eylem) + eylem
        float action = Mathf.Clamp01(outputWeight);
        float total = 1f - (1f - stanceWeight) * (1f - action);
        rootMixer.SetInputWeight(0, total > 0.0001f ? stanceWeight * (1f - action) / total : 0f);
        rootMixer.SetInputWeight(1, total > 0.0001f ? action / total : 1f);
        output.SetWeight(total);
    }

    // ------------------------------------------------------------------ hiz koruyan harman (inertialization)

    private struct InertiaBone
    {
        public Transform t;
        public Quaternion previous, current;   // son iki karede EKRANA giden yerel donus
        public Quaternion written;             // bizim yazdigimiz (Animator yazmadiysa ustune binmemek icin)
        public Quaternion source;              // Animator'un verdigi
        public Vector3 offset, velocity;       // donus vektoru (radyan) ve hizi (radyan/sn)
    }

    private InertiaBone[] inertiaBones;
    private Transform inertiaHips;
    private Vector3 hipsPrevious, hipsCurrent, hipsWritten, hipsSource, hipsOffset, hipsVelocity;
    private int inertiaFrames;
    private float inertiaDt, inertiaDuration, inertiaElapsed;
    private bool inertiaPending, inertiaActive, inertiaMatchVelocity;

    private void EnsureInertia()
    {
        if (inertiaBones != null || animator == null || !animator.isHuman) return;
        var list = new System.Collections.Generic.List<InertiaBone>();
        for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
        {
            Transform t = animator.GetBoneTransform((HumanBodyBones)i);
            if (t != null) list.Add(new InertiaBone { t = t });
        }
        inertiaBones = list.ToArray();
        inertiaHips = animator.GetBoneTransform(HumanBodyBones.Hips);
        inertiaFrames = 0;
    }

    private static Vector3 ToRotationVector(Quaternion q)
    {
        if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
        var v = new Vector3(q.x, q.y, q.z);
        float s = v.magnitude;
        return s < 1e-6f ? v * 2f : v * (2f * Mathf.Atan2(s, q.w) / s);
    }

    private static Quaternion FromRotationVector(Vector3 v)
    {
        float a = v.magnitude;
        return a < 1e-6f ? Quaternion.identity : Quaternion.AngleAxis(a * Mathf.Rad2Deg, v / a);
    }

    /// <summary>LateUpdate'te, prosedurel tepkiden ONCE: farki yakalar, sondurur ve ekrana giden pozu kaydeder.</summary>
    private void UpdateInertia()
    {
        float dt = Time.deltaTime;
        if (inertiaBones == null || dt <= 0f) return; // duraklatma / hitstop: poz degismez

        // Yeni klibin kendi hizi ancak bir kare sonra bilinir: fark hizi = eski hiz - yeni hiz (yoksa iki hiz toplanir).
        bool match = inertiaMatchVelocity && inertiaActive && !inertiaPending;
        bool capture = inertiaPending;
        inertiaMatchVelocity = capture;
        if (capture)
        {
            inertiaPending = false;
            inertiaActive = true;
            inertiaElapsed = 0f;
        }
        float u = 1f, position = 0f, speed = 0f;
        if (inertiaActive)
        {
            if (!capture) inertiaElapsed += dt;
            u = Mathf.Clamp01(inertiaElapsed / inertiaDuration);
            if (u >= 1f) inertiaActive = false;
            // Hermite: basta (fark, hiz), sonda (0, 0); anim_body.decay ile ayni egri.
            position = 1f - 3f * u * u + 2f * u * u * u;
            speed = (u - 2f * u * u + u * u * u) * inertiaDuration;
        }

        for (int i = 0; i < inertiaBones.Length; i++)
        {
            InertiaBone bone = inertiaBones[i];
            if (bone.t == null) continue;
            Quaternion local = bone.t.localRotation;
            // Animator bu karede yazmadiysa (gorunmuyor) kendi yazdigimizi kaynak sayma.
            Quaternion source = inertiaFrames > 0 && local == bone.written ? bone.source : local;
            if (capture)
            {
                bone.offset = ToRotationVector(bone.current * Quaternion.Inverse(source));
                bone.velocity = Vector3.ClampMagnitude(
                    ToRotationVector(bone.current * Quaternion.Inverse(bone.previous)) / Mathf.Max(inertiaDt, 1e-4f), 14f);
            }
            else if (match)
                bone.velocity = Vector3.ClampMagnitude(
                    bone.velocity - ToRotationVector(source * Quaternion.Inverse(bone.source)) / dt, 14f);
            Quaternion shown = inertiaActive ? FromRotationVector(bone.offset * position + bone.velocity * speed) * source : source;
            if (inertiaActive || local != source) bone.t.localRotation = shown;
            bone.source = source;
            bone.written = bone.t.localRotation;
            bone.previous = bone.current;
            bone.current = shown;
            inertiaBones[i] = bone;
        }

        if (inertiaHips != null)
        {
            Vector3 local = inertiaHips.localPosition;
            Vector3 source = inertiaFrames > 0 && local == hipsWritten ? hipsSource : local;
            if (capture)
            {
                hipsOffset = hipsCurrent - source;
                hipsVelocity = (hipsCurrent - hipsPrevious) / Mathf.Max(inertiaDt, 1e-4f);
            }
            else if (match)
                hipsVelocity -= (source - hipsSource) / dt;
            Vector3 shown = inertiaActive ? source + hipsOffset * position + hipsVelocity * speed : source;
            if (inertiaActive || local != source) inertiaHips.localPosition = shown;
            hipsSource = source;
            hipsWritten = inertiaHips.localPosition;
            hipsPrevious = hipsCurrent;
            hipsCurrent = shown;
        }
        inertiaDt = dt;
        if (inertiaFrames < 2) inertiaFrames++;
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
        // Harman yalniz etkin kapida calisir; kapi kapaninca (eski gorunum) kemiklere hic dokunmaz.
        if (inertiaBones != null)
        {
            if (HeroAnimatorDriver.StanceLayerActive) UpdateInertia();
            else { inertiaFrames = 0; inertiaActive = inertiaPending = inertiaMatchVelocity = false; }
        }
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
