#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyuncu saldiri zaman cizelgesi (salt okunur olcum, normal oyunda da calisir). Her saldiri icin:
///  - planlanan evreler: ActionResolver El seridinin ActionSpec'i (hazirlik / etkin / toparlanma),
///  - gozlenen evreler: ayni seri numarali seridin her karedeki etkin baslangici ve bitisi (uzatma/kesilme dahil),
///  - taahhut: AttackStarted olgusu (ayni kok), ilk mekanik temas: PlayerCombat.OnAttackHit ve HitLanded olgusu,
///  - gorsel darbe: oynayan klip (CombatAnimationPlayer.CurrentClip/CurrentClipSpeed) ve klibin kutuphanedeki darbe
///    noktasi (AttackAnimationEntry.impactNormalized): klip.uzunluk x darbe / hiz. K49 harness (AstralGameplayPlaytest.Temas)
///    ayni hesabi yapar. Klip yoksa Controller yedegi: suruculeri ile ayni formul, "yaklasik" isaretli.
/// Butun zamanlar oyun zamanidir (Time.time; hitstop ve yavas cekimden etkilenir) ve saldiri baslangicina goredir.
/// </summary>
public static class DevAttackRecorder
{
    public sealed class Rec
    {
        public int n, attackId, serial, comboStep, comboLength, tier;
        public long rootId;
        public string weaponKey = "", weaponName = "";
        public WeaponType weaponType;
        public AttackMotion motion;
        public ComboStepType stepType;
        public bool accent, dash;
        public float t0;
        public int frame0;
        public float windup, active, recovery, declaredImpact, duration;
        public float activeObs = float.NaN, recoveryObs = float.NaN, endObs = float.NaN;
        public bool laneOpen = true, interrupted;
        public float commitAt = float.NaN, firstHitAt = float.NaN, hitLandedAt = float.NaN, swingEndAt = float.NaN;
        public int hits;
        public bool heavyHit, cancelled, whiffed;
        public string clip = "", visualSource = "";
        public float clipSpeed = float.NaN, visualImpact = float.NaN;
        public bool clipSampled;
        public string kitAtStart = "";
        /// <summary>Olcum hedefi turu (DevDummy.TargetType: "kukla" ya da "yedek-yakin" ayri seri) ve klip girdisinin geldigi set.</summary>
        public string target = "", entrySet = "";

        /// <summary>Gorsel darbe - ilk mekanik temas (sn); olculemediyse NaN.</summary>
        public float Deviation => visualImpact - firstHitAt;
    }

    public const int Capacity = 64;
    private static readonly List<Rec> recs = new List<Rec>(Capacity);
    private static PlayerCombat bound;
    private static int counter;
    private static bool factHooked;
    
    public static IReadOnlyList<Rec> Records => recs;
    /// <summary>Nabiz Cakismasi olgulari (CombatFactKind.PulseOverlap) bu oturumda; cakisma hakki ozel oldugu icin yalniz olgular sayilir.</summary>
    public static int PulseOverlapCount { get; private set; }
    public static float LastPulseOverlapAt { get; private set; } = float.NaN;
    public static float LastPulseOverlapMagnitude { get; private set; } = float.NaN;
    public static int Version { get; private set; }
    /// <summary>Saldiri basladiginda (OnAttackStarted, kayit yazildiktan sonra) cagrilir.</summary>
    public static event System.Action<Rec> Started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        recs.Clear(); bound = null; counter = 0; factHooked = false; Version = 0; Started = null;
        PulseOverlapCount = 0; LastPulseOverlapAt = float.NaN; LastPulseOverlapMagnitude = float.NaN;
    }

    public static void Clear() { recs.Clear(); Version++; }

    /// <summary>Kok her karede cagirir (Combat kategorisinin AlwaysTick'i): oyuncuya baglanir, evreleri ve klibi gozler.</summary>
    public static void Tick()
    {
        if (!factHooked) { factHooked = true; CombatCore.AddFactListener(OnFact); }
        PlayerCombat pc = DevPlayer.Combat;
        if (pc != bound)
        {
            if (bound != null) Unbind(bound);
            bound = pc;
            if (pc != null)
            {
                pc.OnAttackStarted += OnStarted;
                pc.OnAttackHit += OnHit;
                pc.OnSwingFinished += OnSwing;
            }
        }
        ObserveLane();
        SampleClips();
    }

    private static void Unbind(PlayerCombat pc)
    {
        pc.OnAttackStarted -= OnStarted;
        pc.OnAttackHit -= OnHit;
        pc.OnSwingFinished -= OnSwing;
    }

    private static Rec Find(int attackId)
    {
        for (int i = recs.Count - 1; i >= 0; i--) if (recs[i].attackId == attackId) return recs[i];
        return null;
    }

    private static Rec FindRoot(long root)
    {
        if (root == 0) return null;
        for (int i = recs.Count - 1; i >= 0; i--) if (recs[i].rootId == root) return recs[i];
        return null;
    }

    private static void OnStarted(PlayerAttackFeedbackData d)
    {
        PlayerCombat pc = bound;
        if (pc == null) return;
        ActionTimeline hand = CombatCore.Actions.Hand;
        var r = new Rec
        {
            n = ++counter, attackId = d.attackId, rootId = pc.CurrentAttackRoot, comboStep = d.comboStep, comboLength = d.comboLength,
            weaponType = d.weaponType, motion = d.motion, stepType = d.stepType, accent = d.isAccent, dash = d.isDashAttack,
            t0 = Time.time, frame0 = Time.frameCount, declaredImpact = d.impactTime, duration = d.duration,
            tier = TempoManager.Instance != null ? (int)TempoManager.Instance.CurrentTier : -1,
            weaponKey = pc.currentWeapon != null ? WeaponKeyResolver.KeyOf(pc.currentWeapon) : "",
            weaponName = pc.currentWeapon != null ? pc.currentWeapon.DisplayName : "(silahsız)",
        };
        if (hand.Running && hand.Kind == ActionKind.Attack)
        {
            r.serial = hand.Serial;
            r.windup = hand.Spec.windup;
            r.active = hand.Spec.active;
            r.recovery = hand.Spec.recovery;
        }
        else { r.windup = r.active = r.recovery = float.NaN; r.laneOpen = false; }
        WeaponKitController kit = DevPlayer.Kit;
        r.kitAtStart = kit != null ? kit.StatusLine : "";
        r.target = DevDummy.TargetType;
        if (recs.Count >= Capacity) recs.RemoveAt(0);
        recs.Add(r);
        Version++;
        Started?.Invoke(r);
    }

    private static void OnHit(PlayerAttackHitFeedbackData d)
    {
        Rec r = Find(d.attackId);
        if (r == null) return;
        r.hits++;
        if (float.IsNaN(r.firstHitAt)) r.firstHitAt = Time.time - r.t0;
        r.heavyHit |= d.isHeavyHit;
        Version++;
    }

    private static void OnSwing(PlayerSwingResult s)
    {
        Rec r = Find(s.attackId);
        if (r == null) return;
        r.swingEndAt = Time.time - r.t0;
        Version++;
    }

    private static void OnFact(CombatFact f)
    {
        if (f.kind == CombatFactKind.PulseOverlap)
        {
            PulseOverlapCount++;
            LastPulseOverlapAt = f.time;
            LastPulseOverlapMagnitude = f.magnitude;
        }
        if (!f.IsPrimary) return;
        Rec r;
        switch (f.kind)
        {
            case CombatFactKind.AttackStarted:
                r = FindRoot(f.rootId);
                if (r != null && float.IsNaN(r.commitAt)) { r.commitAt = f.time - r.t0; Version++; }
                break;
            case CombatFactKind.HitLanded:
                r = FindRoot(f.rootId);
                if (r != null && float.IsNaN(r.hitLandedAt)) { r.hitLandedAt = f.time - r.t0; Version++; }
                break;
            case CombatFactKind.AttackCancelled:
                r = FindRoot(f.rootId);
                if (r != null) { r.cancelled = true; Version++; }
                break;
            case CombatFactKind.AttackWhiffed:
                r = FindRoot(f.rootId);
                if (r != null) { r.whiffed = true; Version++; }
                break;
        }
    }

    private static void ObserveLane()
    {
        if (recs.Count == 0) return;
        ActionTimeline hand = CombatCore.Actions.Hand;
        float now = Time.time;
        for (int i = recs.Count - 1; i >= 0 && i >= recs.Count - 4; i--)
        {
            Rec r = recs[i];
            if (!r.laneOpen) continue;
            if (hand.Running && hand.Serial == r.serial && hand.Kind == ActionKind.Attack)
            {
                r.activeObs = hand.ActiveStart - r.t0;
                r.recoveryObs = hand.RecoveryStart - r.t0;
                r.endObs = hand.EndTime - r.t0;
            }
            else
            {
                // Serit bu saldiriyi birakti: planlanan bitisten once ise kesildi (gecis, Dash, sendeleme, olum).
                r.laneOpen = false;
                float endAt = now - r.t0;
                if (float.IsNaN(r.endObs) || endAt + 0.001f < r.endObs) { r.interrupted = true; r.endObs = endAt; }
                Version++;
            }
        }
    }

    private static void SampleClips()
    {
        for (int i = recs.Count - 1; i >= 0 && i >= recs.Count - 4; i--)
        {
            Rec r = recs[i];
            if (r.clipSampled || Time.frameCount <= r.frame0) continue;
            HeroAnimatorDriver drv = DevPlayer.Anim;
            if (drv == null || drv.clipPlayer == null)
            {
                r.clipSampled = true;
                r.visualSource = "Ölçülemedi: HeroAnimatorDriver / CombatAnimationPlayer yok";
                continue;
            }
            AnimationClip clip = drv.clipPlayer.CurrentClip;
            if (clip == null && Time.frameCount < r.frame0 + 3) continue; // surucu klibi ayni ya da sonraki karede baslatir
            r.clipSampled = true;
            Version++;
            if (clip != null)
            {
                r.clip = clip.name;
                r.clipSpeed = drv.clipPlayer.CurrentClipSpeed;
                AttackAnimationEntry e = EntryOf(clip, r.weaponType, out r.entrySet);
                if (e != null && r.clipSpeed > 0.01f)
                {
                    r.visualImpact = clip.length * e.impactNormalized / r.clipSpeed;
                    r.visualSource = r.clipSpeed <= 0.751f ? "klip (alt hız sınırı 0,75)" : r.clipSpeed >= 7.99f ? "klip (üst hız sınırı 8)" : "klip";
                }
                else r.visualSource = "Ölçülemedi: klibin kütüphane girdisi (darbe noktası) bulunamadı";
            }
            else
            {
                // Klipsiz yedek yol: HeroAnimatorDriver.HandleAttack ile ayni hiz formulu; Controller klibinde darbe ~%45.
                float wanted = Mathf.Max(0.12f, r.duration);
                float sec = drv.attackClipSeconds;
                float speed = r.declaredImpact > 0.01f ? sec * 0.45f / r.declaredImpact : sec / wanted;
                speed = Mathf.Clamp(speed, 0.75f, 4f);
                r.clip = "yedek: Controller Attack1-3";
                r.clipSpeed = speed;
                r.visualImpact = sec * 0.45f / speed;
                r.visualSource = "yaklaşık (Controller klibi, darbe ~%45 varsayımı sürücüden)";
            }
        }
    }

    /// <summary>
    /// Klibin saldiri girdisi: HeroAnimatorDriver'in kullandigi setten (kutuphane -> silah turu seti, sonra varsayilan set ve
    /// yedekleri). Editor ve build AYNI sirayi kullanir; proje taramasi (AssetDatabase) yalniz kutuphanede bulunmazsa son
    /// care. (Eski surum editorde tum proje setlerinden "ilk eslesen"i aliyordu: ayni klip baska sette baska darbe noktasiyla
    /// kayitliysa editor ve build ayni klip icin farkli gorsel darbe uretirdi.)
    /// </summary>
    public static AttackAnimationEntry EntryOf(AnimationClip clip, WeaponType weaponType, out string setName)
    {
        setName = "";
        if (clip == null) return null;
        var sets = new List<CombatAnimationSetSO>();
        CombatAnimationLibrarySO lib = CombatAnimationLibrarySO.Instance;
        if (lib != null)
        {
            sets.Add(lib.HeroSet(weaponType));
            sets.Add(lib.defaultHeroSet);
            foreach (WeaponAnimationBinding b in lib.heroSets) if (b != null) sets.Add(b.set);
        }
#if UNITY_EDITOR
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:CombatAnimationSetSO"))
            sets.Add(UnityEditor.AssetDatabase.LoadAssetAtPath<CombatAnimationSetSO>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)));
#endif
        for (int i = 0; i < sets.Count; i++)
        {
            CombatAnimationSetSO s = sets[i];
            if (s == null) continue;
            if (s.fallback != null && !sets.Contains(s.fallback)) sets.Add(s.fallback);
            if (s.attacks == null) continue;
            foreach (AttackAnimationEntry e in s.attacks)
                if (e != null && e.clip == clip) { setName = s.name; return e; }
        }
        return null;
    }

    /// <summary>Geri uyumluluk: silah turu bilinmeden (Asset Lab).</summary>
    public static AttackAnimationEntry EntryOf(AnimationClip clip) => EntryOf(clip, WeaponType.Unknown, out _);

    public static string Ms(float seconds) => float.IsNaN(seconds) ? "—" : Mathf.RoundToInt(seconds * 1000f).ToString();
}
#endif
