using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bir darbenin hangi kanallardan hissettirilecegi (istege bagli kisitlama).</summary>
[System.Flags]
public enum ImpactChannels
{
    None = 0,
    HitStop = 1,
    SlowMotion = 2,
    Shake = 4,
    Impulse = 8,
    Zoom = 16,
    Camera = Shake | Impulse,
    All = HitStop | SlowMotion | Shake | Impulse | Zoom
}

/// <summary>
/// Darbe hissinin TEK karar noktasi (belge 9.1-9.4, Docs/design/hissiyat.md). Duraklama, yavas cekim, kamera sarsintisi,
/// tepmesi ve zoom'u yalniz burasi secer; oynanis kodu ne oldugunu yayimlar (olgular ya da Request/Jolt/Emphasis), nasil
/// hissedildigine burasi karar verir. Yurutuculer: HitStopManager (zaman olcegi, en yavas kazanir), LocalFreeze (iki karakter),
/// CameraShakeManager (Cinemachine gurultusu), ImpactCameraExtension (tepme + zoom). Kendiliginden olusur.
///
/// Akis: olgu / istek -> ayni karede ayni hedef icin birlestirilir -> ImpactMath.Plan -> CombatCore.ImpactLimit.Apply
/// (saldiri basina sinir, yavas cekim araligi, siradan 400 ms tavani) -> LateUpdate'te uygulanir.
///
/// Zaman: oynanis (bekleme, tehdit, Tempo, XP) olceksiz zamana BAGLI DEGIL; her sey Time.time / deltaTime ile isler, yani yavas
/// cekim ve duraklama oyuncuya bedelsiz bekleme yenilemesi vermez. Muzik Time.timeScale'den etkilenmez (MusicManager olceksiz
/// zaman kullanir, AudioSource.pitch'e dokunulmaz), bu yuzden telafi gerekmez.
/// Erisilebilirlik: Ekran sarsintisi (sarsinti + tepme), Sinematik yogunluk (zoom + yavas cekim derinligi),
/// Vurus duraklamasi (duraklama + yavas cekim suresi). Hicbiri oynanis mekanigini degistirmez.
/// </summary>
public class ImpactDirector : MonoBehaviour
{
    public static ImpactDirector Instance { get; private set; }

    /// <summary>HitStopManager etiketleri: bosa giden vurgu ve darbe yavaslamasi ayri iptal edilebilir.</summary>
    public const int ImpactTag = 7001;
    public const int EmphasisTag = 7002;

    private sealed class Pend
    {
        public long root;
        public ImpactInput input;
        public ImpactChannels channels = ImpactChannels.All;
        public object victim, attacker;
        public Vector2 pos, dir;
        public bool hasPos, hasDir;
        public bool locked;          // acik istek: olgularla birlestirilmez
        public bool detailed;        // PlayerCombat.OnAttackHit ile zenginlestirildi
        public bool secondaryOnly;   // yalniz ikincil olgulardan dogdu: yalniz kamera
        public int frame;
    }

    private readonly List<Pend> pending = new List<Pend>(8);
    private readonly Dictionary<int, long> attackRoots = new Dictionary<int, long>();
    private readonly TimeStage[] stages = new TimeStage[4];

    // Kamera
    private ImpactCameraExtension ext;
    private float nextExtSearch;
    private ImpactSpring spring;
    private float zoomCurrent = 1f, zoomTarget = 1f, zoomHoldUntil;
    // Tutulan zoom'un istenen carpani ve kurbanin konumu: kadraj siniri tutma boyunca her karede yeniden olculur.
    private float zoomWanted = 1f;
    private Vector2 zoomVictimPos;
    private bool zoomHasVictim;
    private struct DelayedKick { public float at; public Vector2 dir; public float velocity; }
    private readonly List<DelayedKick> delayed = new List<DelayedKick>(4);
    private readonly float[] ptsX = new float[40];
    private readonly float[] ptsY = new float[40];
    private readonly List<ThreatRecord> tmpThreats = new List<ThreatRecord>(8);

    private float lastWorldStop = -99f;
    private PlayerCombat combat;
    private float nextBind;

    // ═══════════ Kurulum ═══════════

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap() => EnsureInstance();

    public static ImpactDirector EnsureInstance()
    {
        if (Instance != null) return Instance;
        var existing = FindAnyObjectByType<ImpactDirector>();
        if (existing != null) return existing;
        var go = new GameObject("ImpactDirector");
        DontDestroyOnLoad(go);
        return go.AddComponent<ImpactDirector>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        CombatCore.AddFactListener(OnFact);
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        CombatCore.RemoveFactListener(OnFact);
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        Unbind();
        // Bekleyen duraklama/vurgu yavaslamasi bu yonetmenindi: yok olurken birakilir (zaman olcegi takili kalmaz).
        pending.Clear();
        if (HitStopManager.Instance != null)
        {
            HitStopManager.Instance.CancelTag(ImpactTag);
            HitStopManager.Instance.CancelTag(EmphasisTag);
        }
        Instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Unbind();
        pending.Clear();
        attackRoots.Clear();
        delayed.Clear();
        spring.Clear();
        zoomCurrent = zoomTarget = zoomWanted = 1f;
        zoomHoldUntil = 0f;
        zoomHasVictim = false;
        ext = null;
        if (HitStopManager.Instance != null)
        {
            HitStopManager.Instance.CancelTag(ImpactTag);
            HitStopManager.Instance.CancelTag(EmphasisTag);
        }
    }

    private void TryBind()
    {
        if (combat != null || Time.unscaledTime < nextBind) return;
        nextBind = Time.unscaledTime + 0.5f;
        combat = FindAnyObjectByType<PlayerCombat>();
        if (combat != null) combat.OnAttackHit += OnAttackHit;
    }

    private void Unbind()
    {
        if (combat != null) combat.OnAttackHit -= OnAttackHit;
        combat = null;
    }

    // ═══════════ Acik giris noktalari ═══════════

    /// <summary>
    /// Olgu olmayan darbe anlari icin acik istek. Girdi darbe siddetini belirler; kanallar kisitlanabilir
    /// (ornegin yalniz kamera). Ayni karede ayni hedefe gelen olgularla birlestirilmez.
    /// </summary>
    public static void Request(ImpactInput input, long rootId, Vector2 worldPos, Vector2 direction,
        object attackerSubject, object victimSubject, ImpactChannels channels = ImpactChannels.All)
    {
        ImpactDirector d = EnsureInstance();
        if (d == null) return;
        d.pending.Add(new Pend
        {
            root = rootId, input = input, channels = channels, victim = victimSubject, attacker = attackerSubject,
            pos = worldPos, dir = direction, hasPos = true, hasDir = direction.sqrMagnitude > 0.0001f,
            locked = true, detailed = true, frame = Time.frameCount
        });
    }

    /// <summary>Basit istek: 0..1 guc ile bir an (patron evre gecisi, patron olumu...). execution = nadir buyuk an.</summary>
    public static void Moment(float power01, Vector2 pos, Vector2 dir, ImpactChannels channels = ImpactChannels.All, bool execution = false)
    {
        power01 = Mathf.Clamp01(power01);
        ImpactInput input = new ImpactInput
        {
            weaponWeight = 0.7f + 0.8f * power01,
            heavyAttack = power01 >= 0.5f,
            accent = power01 >= 0.8f,
            counterMultiplier = 1f,
            execution = execution
        };
        Request(input, 0, pos, dir, null, null, channels);
    }

    /// <summary>
    /// Yalniz kamera: yazilmis (elle ayarli) bir sarsinti gucu. Guc Cinemachine gurultu genligi birimindedir; yeterince
    /// guclu ve yonluyse tepme de eklenir. Ekran sarsintisi ayari ikisini de olcekler. Duraklama/yavas cekim yok.
    /// </summary>
    public static void Jolt(float strength, float seconds, Vector2 dir = default)
    {
        ImpactDirector d = EnsureInstance();
        if (d != null) d.DoJolt(strength, seconds, dir);
    }

    /// <summary>
    /// Olgusuz yavas cekim vurgusu (Parry sonrasi kovalama, son dusman, seri oldurme, son an kacisi). Sinirlayicidan gecer,
    /// carpilmaz, sinematik yogunluk 0 ise verilmez. rare = Infaz sinifi (aralik ve siradan tavan disinda).
    /// </summary>
    public static void Emphasis(float scale, float seconds, bool rare = false, long rootId = 0)
    {
        ImpactDirector d = EnsureInstance();
        if (d != null) d.DoEmphasis(scale, seconds, rare, rootId);
    }

    /// <summary>Bosa giden saldiri: bekleyen darbeleri ve vurgu yavaslamasini temiz sonlandirir.</summary>
    public static void CancelRoot(long rootId)
    {
        ImpactDirector d = Instance;
        if (d == null) return;
        d.pending.RemoveAll(p => rootId != 0 && p.root == rootId);
        if (HitStopManager.Instance != null) HitStopManager.Instance.CancelTag(EmphasisTag);
        d.zoomTarget = d.zoomWanted = 1f;
        d.zoomHoldUntil = 0f;
    }

    /// <summary>Oyuncu hasar aldi: sarsinti GameFeelSO'daki degerlerle, agirsa kisa duraklama.</summary>
    public static void PlayerHurt(float healthFraction, bool alive, Vector2 pos)
    {
        ImpactDirector d = EnsureInstance();
        if (d != null) d.DoHurt(healthFraction, alive);
    }

    // ═══════════ Olgu ve olaylar ═══════════

    private void OnFact(CombatFact f)
    {
        if (f.kind == CombatFactKind.AttackWhiffed)
        {
            CancelRoot(f.rootId);
            return;
        }
        if (!ImpactFacts.Relevant(f.kind)) return;

        Pend p = FindPend(f.subject, f.rootId);
        if (p == null)
        {
            p = NewPend(f.subject);
            p.root = f.rootId;
            p.secondaryOnly = f.depth > 0;
        }
        if (f.depth == 0) p.secondaryOnly = false;
        if (p.root == 0) p.root = f.rootId;
        ImpactFacts.Merge(ref p.input, f.kind);
        // V3 P5: Clash momentumu darbe hissinde okunur (kazanan tarafin, sonuc yazildiktan sonraki momentumu).
        if (p.input.isClash && f.enemyId != 0 && CombatCore.Momentum != null)
        {
            float m = CombatCore.Momentum.Value(f.enemyId, CombatCore.Now);
            bool playerWon = p.input.clash >= ClashBand.Won;
            bool enemyWon = ClashMath.IsLoss(p.input.clash);
            float lead = playerWon ? m : (enemyWon ? -m : 0f);
            p.input.clashMomentum01 = Mathf.Max(p.input.clashMomentum01, lead > 0f ? CombatCore.Momentum.Advantage01(lead) : 0f);
        }
        // V3 Gard: agir isabet (ThreatForce.Heavy) daha tok bir tepki alir (DefenseFeedbackPlan).
        if (f.kind == CombatFactKind.Guarded)
        {
            ThreatRecord r = CombatCore.Threats.Get(f.threatId);
            if (r != null && r.info.force == ThreatForce.Heavy) p.input.heavyAttack = true;
        }
    }

    private void OnAttackHit(PlayerAttackHitFeedbackData data)
    {
        if (data.enemy == null) return;
        Pend p = FindPend(data.enemy, 0);
        if (p == null)
        {
            p = NewPend(data.enemy);
            long known;
            p.root = attackRoots.TryGetValue(data.attackId, out known) ? known : -(long)data.attackId;
        }
        else if (p.root > 0)
        {
            if (attackRoots.Count > 64) attackRoots.Clear();
            attackRoots[data.attackId] = p.root;
        }

        p.input.weaponWeight = ClashChoreography.WeaponWeight(data.weaponType);
        p.input.heavyAttack |= data.isHeavyHit;
        p.input.accent |= data.isAccent;
        p.input.counterMultiplier = Mathf.Max(p.input.counterMultiplier, 1f + Mathf.Max(0f, data.totalCounterMultiplier));
        p.input.kill |= data.killed;
        p.attacker = data.attacker != null ? (object)data.attacker : p.attacker;
        if (data.direction.sqrMagnitude > 0.001f) { p.dir = data.direction.normalized; p.hasDir = true; }
        if (data.hitPoint != Vector3.zero) { p.pos = data.hitPoint; p.hasPos = true; }
        p.detailed = true;
        p.secondaryOnly = false;
    }

    private Pend FindPend(object victim, long root)
    {
        int frame = Time.frameCount;
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            Pend p = pending[i];
            if (p.locked || p.frame != frame) continue;
            if (victim != null) { if (ReferenceEquals(p.victim, victim)) return p; }
            else if (root != 0 && p.root == root && p.victim == null) return p;
        }
        return null;
    }

    private Pend NewPend(object victim)
    {
        ResolvePlayer();
        var p = new Pend { victim = victim, frame = Time.frameCount, attacker = combat };
        p.input.counterMultiplier = 1f;
        // Etkin kademe 0-4: T4 (Taskin) darbe siddeti hesabinin besinci basamagini kullanir (ImpactMath 0..4 destekler).
        p.input.tempoTier = TempoManager.Instance != null ? TempoManager.Instance.EffectiveTierIndex : 0;
        WeaponType w = combat != null && combat.currentWeapon != null ? combat.currentWeapon.weaponType : WeaponType.Unknown;
        p.input.weaponWeight = ClashChoreography.WeaponWeight(w);
        pending.Add(p);
        return p;
    }

    private void ResolvePlayer()
    {
        if (combat == null) { nextBind = 0f; TryBind(); }
    }

    // ═══════════ Karar ve uygulama ═══════════

    private void LateUpdate()
    {
        if (pending.Count == 0) return;
        ImpactRules r = CombatCore.Rules.impact;
        // Kopya uzerinden: uygulama sirasinda yeni istek eklenmez ama guvenli olsun.
        for (int i = 0; i < pending.Count; i++)
        {
            Pend p = pending[i];
            ImpactPlan plan = ImpactMath.Plan(r, p.input);
            if (plan.cls == ImpactClass.None) continue;
            plan = CombatCore.ImpactLimit.Apply(plan, p.root, Time.unscaledTime);
            Play(plan, p, r);
        }
        pending.Clear();
    }

    private void Play(ImpactPlan plan, Pend p, ImpactRules r)
    {
        float now = Time.unscaledTime;
        float stopMult = GameFeel.HitStopMultiplier;
        float cinematic = TempoSettings.CinematicIntensity;
        ImpactChannels ch = p.secondaryOnly ? (p.channels & ImpactChannels.Camera) : p.channels;

        Vector2 aPos = PositionOf(p.attacker, out bool hasA);
        Vector2 vPos = PositionOf(p.victim, out bool hasV);
        Vector2 dir = p.hasDir ? p.dir : (hasA && hasV ? vPos - aPos : Vector2.right);
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        dir.Normalize();

        bool wantStop = (ch & ImpactChannels.HitStop) != 0;
        if ((ch & ImpactChannels.SlowMotion) == 0) plan.slowMotion = false;
        if (!wantStop) plan.hitstopSeconds = 0f;

        float hs = plan.hitstopSeconds * stopMult;
        if (wantStop || plan.slowMotion)
        {
            StopTarget target = ImpactCameraMath.TargetFor(plan.cls, now, lastWorldStop, r.worldStopMinInterval);
            if (target == StopTarget.Local && hs > 0.002f)
            {
                bool a = LocalFreeze.Apply(ObjectOf(p.attacker), hs);
                bool v = LocalFreeze.Apply(ObjectOf(p.victim), hs);
                // Hicbir tarafin Animator'u yoksa his kaybolmasin: Normal ve uzeri kisa dunya duraklamasina duser.
                if (!a && !v && plan.cls >= ImpactClass.Normal) target = StopTarget.World;
            }
            int n = ImpactCameraMath.BuildTimeStages(r, plan, target, stopMult, cinematic, stages);
            if (n > 0)
            {
                HitStopManager hsm = HitStopManager.EnsureInstance();
                for (int i = 0; i < n; i++) hsm.RequestSlowMotion(stages[i].scale, stages[i].seconds, ImpactTag);
                if (target == StopTarget.World && hs > 0.002f) lastWorldStop = now;
            }
        }

        // Kamera
        if ((ch & ImpactChannels.Shake) != 0 && plan.shake01 > 0.001f && CameraShakeManager.Instance != null)
            CameraShakeManager.Instance.ShakeCamera(ImpactCameraMath.ShakeStrength(r, plan.shake01), ImpactCameraMath.ShakeSeconds(r, plan.shake01));

        bool clash = p.input.isClash;
        if ((ch & ImpactChannels.Impulse) != 0 && (plan.cls >= ImpactClass.Heavy || clash))
        {
            float power = Mathf.Max(plan.intensity, clash ? 0.45f : 0f);
            // V3 P5: kaybedilen Clash tek tarafli: kamera oyuncuya dogru teper (oyuncu geri savrulur). Kazanilan/dengeli Clash:
            // iki silah da geri teper (once darbe yonunde, kisa sonra ters yonde).
            if (clash && ClashMath.IsLoss(p.input.clash)) Kick(-dir, r.impulsePeak * power, false, r);
            else Kick(dir, r.impulsePeak * power, clash, r);
        }
        if ((ch & ImpactChannels.Zoom) != 0 && plan.zoom01 > 0.001f)
            Zoom(plan.zoom01, hs, vPos, hasV, cinematic, r);
    }

    private void DoJolt(float strength, float seconds, Vector2 dir)
    {
        ImpactRules r = CombatCore.Rules.impact;
        if (strength <= 0f) return;
        if (CameraShakeManager.Instance != null) CameraShakeManager.Instance.ShakeCamera(strength, Mathf.Max(0.05f, seconds));
        float power = Mathf.Clamp01(strength / Mathf.Max(0.1f, r.shakeMax));
        if (power >= 0.35f && dir.sqrMagnitude > 0.0001f) Kick(dir.normalized, r.impulsePeak * power, false, r);
    }

    private void DoEmphasis(float scale, float seconds, bool rare, long rootId)
    {
        float cinematic = TempoSettings.CinematicIntensity;
        float stopMult = GameFeel.HitStopMultiplier;
        if (cinematic <= 0.01f || stopMult <= 0.01f || seconds <= 0f) return;
        ImpactRules r = CombatCore.Rules.impact;
        var plan = new ImpactPlan { cls = rare ? ImpactClass.Execution : ImpactClass.Special, slowMotion = true };
        plan = CombatCore.ImpactLimit.Apply(plan, rootId, Time.unscaledTime);
        if (!plan.slowMotion) return;
        if (!rare) seconds = Mathf.Min(seconds, r.maxOrdinaryRealMs / 1000f);
        float s = 1f - (1f - Mathf.Clamp(scale, 0.05f, 1f)) * cinematic;
        HitStopManager.EnsureInstance().RequestSlowMotion(s, seconds * stopMult, EmphasisTag);
    }

    private void DoHurt(float fraction, bool alive)
    {
        GameFeelSO feel = GameFeel.Asset;
        DoJolt(feel.hurtShakeBase + feel.hurtShakePerHealthFraction * fraction, feel.hurtShakeSeconds, Vector2.zero);
        float now = Time.unscaledTime;
        float mult = GameFeel.HitStopMultiplier;
        if (alive && fraction >= feel.heavyHurtFraction && mult > 0.01f
            && now - lastWorldStop >= CombatCore.Rules.impact.worldStopMinInterval)
        {
            HitStopManager.EnsureInstance().RequestSlowMotion(feel.heavyHurtStopScale, feel.heavyHurtStopSeconds * mult, ImpactTag);
            lastWorldStop = now;
        }
    }

    // ═══════════ Kamera ═══════════

    private void Kick(Vector2 dir, float peak, bool twoSided, ImpactRules r)
    {
        float shake = TempoSettings.ScreenShake * GameFeel.ShakeMultiplier;
        if (peak * shake < 0.003f) return;
        float v = ImpactCameraMath.KickVelocityForPeak(peak, r.impulseStiffness, r.impulseDamping);
        if (AcquireExtension())
        {
            spring.Kick(dir.x, dir.y, v * shake);
            if (twoSided) delayed.Add(new DelayedKick { at = Time.unscaledTime + 0.05f, dir = -dir, velocity = v * shake * 0.8f });
        }
        else if (IsoStage.Active)
        {
            // Cinemachine kamerasi yok (ornegin ozel sahne): derinlik kamerasinin kendi tepmesi.
            IsoStage.Kick(dir, v * GameFeel.ShakeMultiplier);
        }
    }

    private void Zoom(float zoom01, float hitstopSeconds, Vector2 victimPos, bool hasVictim, float cinematic, ImpactRules r)
    {
        if (cinematic <= 0.01f || !AcquireExtension() || !ext.HasSample || !ext.IsOrthographic) return;
        float wanted = ImpactCameraMath.ZoomFactor(r, zoom01, cinematic);
        if (wanted >= 0.999f) return;
        bool holding = Time.unscaledTime < zoomHoldUntil;
        zoomWanted = ImpactCameraMath.MergeWantedZoom(zoomWanted, holding, wanted);
        if (hasVictim || !holding) { zoomVictimPos = victimPos; zoomHasVictim = hasVictim; }
        zoomHoldUntil = Mathf.Max(zoomHoldUntil, Time.unscaledTime + r.zoomHoldSeconds + hitstopSeconds);
        zoomTarget = SafeHeldZoom(r);
    }

    /// <summary>
    /// Tutulan zoom'un su anki guvenli hedefi: oyuncu, kurban ve yakin tehdit sahipleri kadraj payinin icinde kalmali.
    /// Her karede cagrilir; bir tehdit kadraj kenarina gelince hedef hemen 1'e dogru gevser (inceleme 3, madde 11).
    /// </summary>
    private float SafeHeldZoom(ImpactRules r)
    {
        if (zoomWanted >= 0.999f || ext == null || !ext.HasSample || !ext.IsOrthographic) return 1f;
        float wanted = zoomWanted;

        int n = 0;
        if (combat != null) AddPoint(ref n, combat.transform.position);
        if (zoomHasVictim) AddPoint(ref n, zoomVictimPos);
        tmpThreats.Clear();
        CombatCore.Threats.CollectImminent(CombatCore.Now, r.threatHorizon, tmpThreats);
        IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
        if (enemies != null)
            for (int t = 0; t < tmpThreats.Count; t++)
            {
                int owner = tmpThreats[t].info.ownerId;
                for (int e = 0; e < enemies.Count; e++)
                    if (enemies[e] != null && ThreatBridge.EntityId(enemies[e]) == owner)
                    {
                        AddPoint(ref n, enemies[e].transform.position);
                        break;
                    }
            }

        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.7778f;
        float halfH = ext.BaseOrtho * (IsoStage.Active ? r.depthViewScale : 1f);
        return ImpactCameraMath.SafeZoomFactor(wanted, ext.BaseCenter.x + spring.x, ext.BaseCenter.y + spring.y,
            halfH * aspect, halfH, r.visibleMargin, ptsX, ptsY, n);
    }

    private void AddPoint(ref int n, Vector3 p)
    {
        if (n >= ptsX.Length) return;
        ptsX[n] = p.x;
        ptsY[n] = p.y;
        n++;
    }

    private bool AcquireExtension()
    {
        if (ext != null && ext.isActiveAndEnabled) return true;
        if (Time.unscaledTime < nextExtSearch) return false;
        nextExtSearch = Time.unscaledTime + 0.5f;
        CinemachineCamera cam = FindAnyObjectByType<CinemachineCamera>();
        if (cam == null) return false;
        ext = cam.GetComponent<ImpactCameraExtension>();
        if (ext == null) ext = cam.gameObject.AddComponent<ImpactCameraExtension>();
        return ext != null;
    }

    private void Update()
    {
        TryBind();
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;
        ImpactRules r = CombatCore.Rules.impact;

        for (int i = delayed.Count - 1; i >= 0; i--)
            if (now >= delayed[i].at)
            {
                spring.Kick(delayed[i].dir.x, delayed[i].dir.y, delayed[i].velocity);
                delayed.RemoveAt(i);
            }

        if (now >= zoomHoldUntil) { zoomTarget = 1f; zoomWanted = 1f; }
        else zoomTarget = SafeHeldZoom(r); // kadraj siniri tutma boyunca yeniden olculur: guvenli carpan yukselirse gevser
        zoomCurrent = ImpactCameraMath.StepZoom(zoomCurrent, zoomTarget, dt, r.zoomInRate, r.zoomOutRate);
        if (zoomCurrent > 0.9995f && zoomTarget >= 1f) zoomCurrent = 1f;

        if (!spring.AtRest) spring.Step(dt, r.impulseStiffness, r.impulseDamping, r.impulseMaxOffset);
        else spring.Clear();

        if (ext != null)
        {
            ext.offset = new Vector2(spring.x, spring.y);
            ext.zoomFactor = zoomCurrent;
        }
    }

    // ═══════════ Yardimcilar ═══════════

    private static GameObject ObjectOf(object o)
    {
        if (o == null) return null;
        if (o is Component c) return c != null ? c.gameObject : null;
        if (o is GameObject go) return go;
        return null;
    }

    private static Vector2 PositionOf(object o, out bool has)
    {
        GameObject go = ObjectOf(o);
        has = go != null;
        return has ? (Vector2)go.transform.position : Vector2.zero;
    }
}
