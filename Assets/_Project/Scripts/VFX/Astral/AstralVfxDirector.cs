using UnityEngine;

/// <summary>
/// Dilimin efekt yonetmeni. Yalniz AstralSlice.Active iken calisir; mevcut olaylara abone olur ve oynanisa hicbir sey
/// yazmaz. Duraklama, sarsinti ve zoom'a DOKUNMAZ (tek yetkili ImpactDirector'dir).
///
/// Kaynaklar: PlayerCombat.OnAttackStarted/OnAttackHit/OnAttackEnded, ParrySystem.OnParryResolved,
/// BladeClash.OnClashResolved, PlayerController.OnDodgeStarted/OnDodgeEnded, HeroFormController.OnFormAction,
/// TempoManager.OnTierChanged, CombatCore olgulari (BloodAccept, Kill).
///
/// Mekanik yay: merkez, erisim ve aci canli WeaponArcVisual alanlarindan okunur (perk erisim eki dahil; saldiri olayinin
/// verisi bu eki icermez). WeaponArcVisual yalniz OKUNUR; dilimdeki rengi ve kalinligi onun kendi kapisindadir (slice).
/// </summary>
[DefaultExecutionOrder(10500)]
[DisallowMultipleComponent]
public class AstralVfxDirector : MonoBehaviour
{
    public AstralVfxLibrarySO library;

    [Header("T4 halesi")]
    [ColorUsage(false, true)] public Color haloRing = new Color(3.1f, 2.35f, 1.15f);
    [ColorUsage(false, true)] public Color haloGlow = new Color(0.55f, 0.42f, 0.21f);
    public float haloRadius = 1.55f;
    [Tooltip("Kalabalikta okunmazsa artir (silueti degil haleyi kalinlastir).")]
    public float haloThickness = 0.35f;

    [Header("Altin kivilcim (metal parcasi; bloom esiginin altinda)")]
    [ColorUsage(false, true)] public Color gold = new Color(0.72f, 0.55f, 0.24f);

    public static AstralVfxDirector Instance { get; private set; }

    /// <summary>Son savurusta izin taradigi aci ve mekanik yayin acisi (olcum ve test icin).</summary>
    public AstralBladeTrail.SweepMeasure LastSweep { get; private set; }
    public float LastMechanicalArc { get; private set; }
    public float LastMechanicalRange { get; private set; }
    public int EventCount { get; private set; }
    public AstralVfxProfileSO ActiveProfile { get; private set; }
    public AstralFxBatch Batch => batch;
    public bool IsReady => ready;
    /// <summary>Yalniz olcum: eski efekt saati (her zaman olceksiz pay). Varsayilan kapali.</summary>
    public static bool LegacyFxClock;
    public float LastFxDt { get; private set; }
    public void SetTrailsDrawn(bool on)
    {
        for (int i = 0; i < MaxTrails; i++) trails[i]?.SetDrawn(on);
    }
    /// <summary>Cizilen olum ve hasar efektleri (olcum ve test icin).</summary>
    public int SealBreakCount { get; private set; }
    public int HurtCount { get; private set; }

    // Enum.ToString her cagrida ayirir: adlar bir kez uretilir.
    private static readonly string[] EventNames = System.Enum.GetNames(typeof(AstralVfxEvent));

    private const int MaxTrails = 2;
    private const int MaxLights = 3;

    private struct PooledLight
    {
        public Light light;
        public float age;
        public float life;
        public float intensity;
    }

    private AstralFxBatch batch;
    private AstralDashGhosts ghosts;
    private readonly AstralBladeTrail[] trails = new AstralBladeTrail[MaxTrails];
    private readonly PooledLight[] lights = new PooledLight[MaxLights];
    private int nextLight;

    private PlayerCombat combat;
    private PlayerController controller;
    private ParrySystem parry;
    private HeroWeaponSocket socket;
    private WeaponArcVisual arcVisual;
    private BladeSweep bladeSweep;
    private TempoManager tempo;
    private int lastTier;
    private float nextBind;
    private float riftShardDebt;
    private bool tierBreaking;

    /// <summary>Son cizilen olaylar (olcum icin sabit halka; cop uretmez).</summary>
    public struct LoggedEvent
    {
        public AstralVfxEvent kind;
        public int frame;
    }

    private const int EventLogSize = 64;
    private readonly LoggedEvent[] eventLog = new LoggedEvent[EventLogSize];
    private int eventLogCount;
    public int EventLogCount => eventLogCount;
    /// <summary>index: 0'dan EventLogCount - 1'e; yalniz son 64 olay gecerlidir.</summary>
    public LoggedEvent LoggedAt(int index) => eventLog[index % EventLogSize];
    private readonly bool[] mutedLights = new bool[MaxLights];
    private float sealLoad; // son olumlerin yuku: kalabalikta kiymik sayisi duser

    private struct Mote
    {
        public bool alive;
        public Vector3 start;
        public Transform target;
        public float age;
        public float lift;
    }

    private const int MaxMotes = 16;
    private const float MoteDelay = 0.18f;
    private const float MoteFlight = 0.5f;
    private readonly Mote[] motes = new Mote[MaxMotes];
    private static readonly Collider2D[] nearby = new Collider2D[24];
    private static readonly Color BoneHot = new Color(0.95f, 0.82f, 0.62f);
    private static readonly Color BoneDark = new Color(0.16f, 0.14f, 0.13f);
    private static readonly Color VioletGlass = new Color(0.42f, 0.20f, 1.05f);
    private static readonly Color SteelGlass = new Color(0.34f, 0.33f, 0.52f);
    private static readonly Color WineGlass = new Color(0.11f, 0.012f, 0.035f);
    private bool subscribed;

    private bool sweepShownBefore;
    private bool ready;

    private bool attacking;
    private bool attackTail;
    private float attackTailUntil;
    private PlayerAttackFeedbackData attack;
    private bool arcPending;
    private int arcFrame;
    private float arcEventTime;

    private bool dashing;
    private float nextGhost;
    private int ghostsLeft;

    private float seedState = 0.37f;

    private static Vector3 StageUp => Iso3DSettings.Tilt * Vector3.up;
    private static Vector3 StageForward => Iso3DSettings.Tilt * Vector3.forward;

    private void OnEnable() => Instance = this;

    private void OnDisable()
    {
        Unsubscribe();
        Shutdown();
        if (Instance == this) Instance = null;
    }

    private void LateUpdate()
    {
        if (!AstralSlice.Active || library == null)
        {
            if (ready)
            {
                Unsubscribe();
                Shutdown();
            }
            return;
        }

        if (!ready) Initialize();
        if (!subscribed) Subscribe();
        if (Time.unscaledTime >= nextBind) Bind();

        // Efekt zamani: vurus duraklamasinda donmaz, %30 hizla akar (darbe ani okunur kalir).
        // Olceksiz pay yalniz zaman yavaslatilmisken gecerlidir. Yoksa sabit kare hiziyla kayitta ve takilan karede
        // efektler oyundan hizli yaslanir (iz temastan hemen sonra kaybolur).
        bool slowed = LegacyFxClock || Time.timeScale < 0.99f;
        float dt = Mathf.Min(0.05f, slowed ? Mathf.Max(Time.deltaTime, Time.unscaledDeltaTime * 0.3f) : Time.deltaTime);
        LastFxDt = dt;
        if (Time.timeScale <= 0.0001f && Time.unscaledDeltaTime > 0.25f) dt = 0f;
        PlaceArc();
        StepTrails(Time.deltaTime > 0f ? dt : 0f);
        StepDash();
        Step(dt, IsoStage.ActiveCamera != null ? IsoStage.ActiveCamera : Camera.main);
    }

    // ------------------------------------------------------------------ kurulum

    /// <summary>Havuzlari kurar. Edit Mode onizlemesi de cagirir.</summary>
    public void Initialize()
    {
        if (ready || library == null) return;
        int layer = Mathf.Max(0, Iso3DLayer.Index);
        batch = new AstralFxBatch(transform, library.fxMaterial, layer) { Up = StageUp };
        ghosts = new AstralDashGhosts(transform, library.ghostMaterial, layer);
        for (int i = 0; i < MaxTrails; i++) trails[i] = new AstralBladeTrail(transform, library.trailMaterial, layer);
        for (int i = 0; i < MaxLights; i++)
        {
            var go = new GameObject("AstralFxLight") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
            l.enabled = false;
            lights[i] = new PooledLight { light = l };
        }
        if (ActiveProfile == null) ActiveProfile = library.defaultProfile;
        ready = true;
    }

    public void Shutdown()
    {
        if (!ready) return;
        ready = false;
        batch.Dispose();
        ghosts.Dispose();
        for (int i = 0; i < MaxTrails; i++) trails[i].Dispose();
        for (int i = 0; i < MaxLights; i++)
        {
            if (lights[i].light == null) continue;
            if (Application.isPlaying) Destroy(lights[i].light.gameObject);
            else DestroyImmediate(lights[i].light.gameObject);
        }
    }

    private void Subscribe()
    {
        subscribed = true;
        BladeClash.OnClashResolved += HandleClash;
        HeroFormController.OnFormAction += HandleForm;
        CombatCore.AddFactListener(HandleFact);
        nextBind = 0f;
    }

    private void Unsubscribe()
    {
        if (!subscribed) return;
        subscribed = false;
        BladeClash.OnClashResolved -= HandleClash;
        HeroFormController.OnFormAction -= HandleForm;
        CombatCore.RemoveFactListener(HandleFact);
        UnbindPlayer();
        if (tempo != null) tempo.OnTierChanged -= HandleTier;
        tempo = null;
    }

    private void Bind()
    {
        nextBind = Time.unscaledTime + 0.5f;
        if (tempo == null && TempoManager.Instance != null)
        {
            tempo = TempoManager.Instance;
            tempo.OnTierChanged += HandleTier;
            lastTier = (int)tempo.CurrentTier;
        }
        if (combat == null)
        {
            UnbindPlayer();
            combat = FindAnyObjectByType<PlayerCombat>();
            if (combat == null) return;
            combat.OnAttackStarted += HandleAttackStarted;
            combat.OnAttackHit += HandleAttackHit;
            combat.OnAttackEnded += HandleAttackEnded;
            controller = combat.GetComponent<PlayerController>();
            if (controller != null)
            {
                controller.OnDodgeStarted += HandleDodgeStarted;
                controller.OnDodgeEnded += HandleDodgeEnded;
            }
            parry = combat.transform.root.GetComponentInChildren<ParrySystem>(true);
            if (parry != null) parry.OnParryResolved += HandleParry;
            TuneMechanicalVisuals();
        }
        if (socket == null && combat != null)
        {
            socket = combat.transform.root.GetComponentInChildren<HeroWeaponSocket>(true);
            if (socket != null) socket.OnVisualChanged += HandleWeaponChanged;
            ResolveProfile();
        }
        if (combat != null && AstralTempoDriver.Instance != null)
            AstralTempoDriver.Instance.SetHero(socket != null ? socket.transform : null);
    }

    private void UnbindPlayer()
    {
        if (combat != null)
        {
            combat.OnAttackStarted -= HandleAttackStarted;
            combat.OnAttackHit -= HandleAttackHit;
            combat.OnAttackEnded -= HandleAttackEnded;
        }
        if (controller != null)
        {
            controller.OnDodgeStarted -= HandleDodgeStarted;
            controller.OnDodgeEnded -= HandleDodgeEnded;
        }
        if (parry != null) parry.OnParryResolved -= HandleParry;
        if (socket != null) socket.OnVisualChanged -= HandleWeaponChanged;
        RestoreMechanicalVisuals();
        combat = null;
        controller = null;
        parry = null;
        socket = null;
        arcVisual = null;
        bladeSweep = null;
        attacking = attackTail = dashing = arcPending = false;
    }

    // Mekanik yayin canli kaynagi baglanir; yalniz oyuncunun eski hata ayiklama izi (BladeSweep) gizlenir.
    private void TuneMechanicalVisuals()
    {
        arcVisual = combat.weaponArcVisual; // hasar yayinin canli erisim ve acisini tasiyan ornek
        bladeSweep = combat.transform.root.GetComponentInChildren<BladeSweep>(true);
        if (bladeSweep != null)
        {
            sweepShownBefore = bladeSweep.showInGame;
            bladeSweep.showInGame = false; // eski hata ayiklama izi; tarama ve hasar aynen surer
        }
    }

    private void RestoreMechanicalVisuals()
    {
        if (bladeSweep != null) bladeSweep.showInGame = sweepShownBefore;
    }

    private void HandleWeaponChanged(HeroWeaponSocket s) => ResolveProfile();

    private void ResolveProfile()
    {
        string id = socket != null && socket.ActiveEntry != null ? socket.ActiveEntry.weaponId : null;
        WeaponType type = combat != null && combat.currentWeapon != null ? combat.currentWeapon.weaponType : WeaponType.Unknown;
        SetProfile(library.Resolve(id, type));
    }

    /// <summary>Etkin profili dogrudan secer (onizleme; oyunda silah degisince kendiliginden secilir).</summary>
    public void SetProfile(AstralVfxProfileSO profile)
    {
        ActiveProfile = profile != null ? profile : library.defaultProfile;
        for (int i = 0; i < MaxTrails; i++) trails[i]?.Clear();
    }

    // ------------------------------------------------------------------ savurus

    private void HandleAttackStarted(PlayerAttackFeedbackData data)
    {
        attack = data;
        attacking = true;
        attackTail = false;
        arcPending = true;
        arcFrame = Time.frameCount;
        arcEventTime = Time.time;
        BeginSwing(data.isAccent, data.isDashAttack);
        for (int i = 0; i < MaxTrails; i++) trails[i].BeginMeasure(data.origin, data.direction);
        Count();
    }

    /// <summary>Izleri yeni savurusa hazirlar (renk, bicim).</summary>
    public void BeginSwing(bool accent, bool dashAttack)
    {
        if (ActiveProfile == null) return;
        float tier = AstralTempoDriver.Instance != null ? AstralTempoDriver.Instance.SmoothTier : 0f;
        for (int i = 0; i < MaxTrails; i++) trails[i].Begin(ActiveProfile.trail, tier, accent, dashAttack, NextSeed(), i == 1);
    }

    private void HandleAttackEnded(PlayerAttackFeedbackData data)
    {
        attacking = false;
        attackTail = true;
        attackTailUntil = Time.time + 0.08f;
        AstralBladeTrail.SweepMeasure first = trails[0].EndMeasure();
        AstralBladeTrail.SweepMeasure second = trails[1].EndMeasure();
        LastSweep = second.valid && (!first.valid || second.Span > first.Span) ? second : first;
    }

    private void PlaceArc()
    {
        // Olay karesinden SONRAKI karede WeaponArcVisual bu saldirinin gercek erisim ve acisini tasir.
        if (!arcPending || Time.frameCount <= arcFrame) return;
        arcPending = false;
        if (ActiveProfile == null || !ActiveProfile.arc.enabled || combat == null) return;
        float range = arcVisual != null ? arcVisual.range : attack.range;
        float angle = arcVisual != null ? arcVisual.arcAngle : attack.arcAngle;
        LastMechanicalArc = angle;
        LastMechanicalRange = range;
        for (int i = 0; i < MaxTrails; i++) trails[i].SetSector(combat.transform.position, attack.direction, angle, range);
        float elapsed = Time.time - arcEventTime;
        float impact = attack.impactTime > 0.01f ? attack.impactTime : attack.duration * 0.45f;
        EmitArc(combat.transform, combat.transform.position, attack.direction, range, angle, attack.motion,
            Mathf.Max(0f, impact - 0.07f - elapsed), attack.isAccent);
    }

    /// <summary>Mekanik yayi cizer: erisim ve aci verilen degerlerin aynisidir, stil yalniz dolguyu degistirir.</summary>
    public void EmitArc(Transform follow, Vector2 origin, Vector2 direction, float range, float arcDegrees,
        AttackMotion motion, float startDelay, bool accent)
    {
        AstralArcStyle s = ActiveProfile != null ? ActiveProfile.arc : null;
        if (s == null || !s.enabled || !ready) return;
        float sign = motion == AttackMotion.SlashLeftToRight ? -1f : 1f;
        bool sweeping = motion != AttackMotion.Thrust && motion != AttackMotion.Overhead && motion != AttackMotion.Slam
                        && motion != AttackMotion.Lunge && motion != AttackMotion.Bash && motion != AttackMotion.Rising;
        float gain = s.intensity * (accent ? 1.5f : 1f);
        batch.AddArc(follow, origin, direction.sqrMagnitude > 1e-4f ? direction.normalized : Vector2.right, range, arcDegrees,
            s.innerRatio, sign, startDelay, sweeping ? 0.11f : 0.02f, startDelay + s.life, s.height,
            Scale(s.colorA, gain), Scale(s.colorB, gain), sweeping ? s.brush : s.brush * 0.35f, NextSeed());
    }

    private void StepTrails(float dt)
    {
        bool emit = attacking || (attackTail && Time.time < attackTailUntil);
        var visuals = socket != null ? socket.ActiveVisuals : null;
        for (int i = 0; i < MaxTrails; i++)
        {
            Transform bas = null;
            Transform tip = null;
            if (visuals != null && i < visuals.Count && visuals[i] != null)
            {
                bas = visuals[i].bladeBase;
                tip = visuals[i].bladeTip;
            }
            else if (i == 0 && bladeSweep != null && (visuals == null || visuals.Count == 0))
            {
                bas = bladeSweep.bladeBase; // eski kilic gorunurken onun uclari
                tip = bladeSweep.bladeTip;
            }
            if (socket != null) trails[i].SetPivot(socket.transform.position + StageUp * 1.2f);
            trails[i].Step(bas, tip, emit, dt, StageUp);
        }
    }

    /// <summary>Onizleme: bir bicagin izini elle ilerletir.</summary>
    public void StepTrail(int index, Transform bladeBase, Transform bladeTip, bool emit, float dt)
    {
        if (ready && index >= 0 && index < MaxTrails) trails[index].Step(bladeBase, bladeTip, emit, dt, StageUp);
    }

    public AstralBladeTrail Trail(int index) => trails[index];

    // ------------------------------------------------------------------ olaylar

    private void HandleAttackHit(PlayerAttackHitFeedbackData data)
    {
        Vector3 point = ToWorld(data.hitPoint, 1.05f);
        Vector3 dir = ToWorldDirection(data.direction);
        Emit(data.isAccent ? AstralVfxEvent.Accent : AstralVfxEvent.Hit, point, dir);
    }

    private void HandleParry(ParryEventData data)
    {
        if (combat == null) return;
        Vector2 toward = data.contactDirection.sqrMagnitude > 0.01f ? data.contactDirection : data.parryDirection;
        Vector3 dir = ToWorldDirection(toward);
        Vector3 point = ToWorld(combat.transform.position, 1.15f) + dir * 0.75f;
        Emit(data.isPerfect ? AstralVfxEvent.PerfectParry : AstralVfxEvent.Parry, point, dir);
    }

    private void HandleClash(GameObject player, EnemyBase enemy, Vector2 point, ClashBand band)
    {
        if (combat == null || player != combat.gameObject) return;
        Vector2 toEnemy = enemy != null ? (Vector2)enemy.transform.position - (Vector2)player.transform.position : Vector2.right;
        Emit(AstralVfxEvent.Clash, ToWorld(point, 1.15f), ToWorldDirection(toEnemy));
    }

    private void HandleDodgeStarted(Vector2 direction)
    {
        AstralEventStyle s = Style(AstralVfxEvent.Dash);
        if (s == null || !s.enabled || socket == null || Eclipse > 0.5f) return;
        dashing = true;
        ghostsLeft = 3;
        nextGhost = Time.time;
        Emit(AstralVfxEvent.Dash, ToWorld(combat.transform.position, 1f), -ToWorldDirection(direction));
    }

    private void HandleDodgeEnded() => dashing = false;

    private void StepDash()
    {
        if (!dashing || ghostsLeft <= 0 || Time.time < nextGhost || socket == null) return;
        AstralEventStyle s = Style(AstralVfxEvent.Dash);
        if (s == null) return;
        ghosts.Capture(socket.transform, s.colorA, s.life);
        ghostsLeft--;
        nextGhost = Time.time + 0.055f;
    }

    /// <summary>Onizleme: kahramanin simdiki pozunu dondurur.</summary>
    public void CaptureGhost(Transform hero)
    {
        AstralEventStyle s = Style(AstralVfxEvent.Dash);
        if (ready && s != null) ghosts.Capture(hero, s.colorA, s.life);
    }

    private void HandleForm(HeroFormAction action)
    {
        if (combat == null || action != HeroFormAction.BloodAcceptStarted) return;
        AstralEventStyle s = Style(AstralVfxEvent.BloodAccept);
        if (s == null || !s.enabled) return;
        // Once ice cokme; emilim basarili olursa disa patlama BloodAccept olgusuyla gelir.
        Implode(ToWorld(combat.transform.position, 1.1f), s);
        Count();
    }

    private void HandleFact(CombatFact fact)
    {
        if (combat == null || !fact.IsPrimary) return;
        if (fact.kind == CombatFactKind.BloodAccept)
        {
            Emit(AstralVfxEvent.BloodAccept, ToWorld(combat.transform.position, 1.1f), StageUp);
        }
        else if (fact.kind == CombatFactKind.Kill && fact.subject is Component victim && victim != null)
        {
            Vector2 away = (Vector2)victim.transform.position - (Vector2)combat.transform.position;
            Emit(AstralVfxEvent.Kill, ToWorld(victim.transform.position, 1f), ToWorldDirection(away));
        }
    }

    private void HandleTier(TempoManager.TempoTier tier)
    {
        int now = (int)tier;
        int before = lastTier;
        lastTier = now;
        if (now == before || combat == null) return;
        // T3'e yukselis: sok halkasi yerine kirilma dalgasi (ayni anda iki halka olmasin).
        bool breaking = now > before && now >= 3;
        tierBreaking = breaking;
        Emit(now > before ? AstralVfxEvent.TierUp : AstralVfxEvent.TierDown, ToWorld(combat.transform.position, 0.08f), StageUp);
        tierBreaking = false;
        if (breaking) AstralBreakWave.Trigger(ToWorld(combat.transform.position, 0.08f));
    }

    // ------------------------------------------------------------------ cizim

    private AstralEventStyle Style(AstralVfxEvent e) => ActiveProfile != null ? ActiveProfile.Get(e) : null;

    private static float Eclipse => AstralTempoDriver.Instance != null ? AstralTempoDriver.Instance.Eclipse : 0f;

    /// <summary>Bir olayin efektini dunya noktasinda cizer. direction darbe yonudur (kiymiklar o yone sacilir).</summary>
    public void Emit(AstralVfxEvent e, Vector3 point, Vector3 direction)
    {
        AstralEventStyle s = Style(e);
        if (!ready || s == null || !s.enabled) return;
        Count();
        eventLog[eventLogCount++ % EventLogSize] = new LoggedEvent { kind = e, frame = Time.frameCount };
        if (direction.sqrMagnitude < 1e-5f) direction = StageUp;
        direction.Normalize();
        Vector3 ground = point - StageUp * (Vector3.Dot(point, StageUp) - 0.05f);

        switch (e)
        {
            case AstralVfxEvent.Accent:
                // Tek kalin cizgi: darbe yonune dik egimle ekrani keser.
                Vector2 tilt = new Vector2(Mathf.Cos(0.42f), Mathf.Sin(0.42f));
                if (direction.x < 0f) tilt.y = -tilt.y;
                batch.AddQuad(AstralFxKind.AccentLine, point, tilt * (s.size * 4.2f), new Vector2(-tilt.y, tilt.x) * (s.size * 0.34f),
                    true, s.colorA, s.colorB, s.life, Vector3.zero, NextSeed());
                break;
            case AstralVfxEvent.Parry:
                Seal(point, s, 3f, 0.82f);
                break;
            case AstralVfxEvent.PerfectParry:
                Seal(point, s, 4f, 1f);
                GroundRing(AstralFxKind.Shock, ground, s.size * 2.4f, s, s.life * 1.2f);
                break;
            case AstralVfxEvent.Clash:
                batch.AddQuad(AstralFxKind.ClashLine, point, new Vector3(s.size * 0.42f, 0f), new Vector3(0f, s.size * 0.85f),
                    true, s.colorA, s.colorB, s.life, Vector3.zero, NextSeed());
                break;
            case AstralVfxEvent.BloodAccept:
                GroundRing(AstralFxKind.Shock, ground, s.size * 1.6f, s, s.life);
                break;
            case AstralVfxEvent.TierUp:
                if (!tierBreaking) GroundRing(AstralFxKind.Shock, ground, s.size * 2f, s, s.life);
                break;
            case AstralVfxEvent.TierDown:
                // Dusus yukselisin tersidir: disaridan ice cokup soner, dalga yaymaz.
                GroundRing(AstralFxKind.Implosion, ground, s.size * 1.6f, s, s.life);
                break;
        }

        if (s.flare > 0.01f)
            batch.AddQuad(AstralFxKind.Flare, point, new Vector3(s.flare, 0f), new Vector3(0f, s.flare), true,
                s.colorA, s.colorB, Mathf.Min(0.16f, s.life), Vector3.zero, NextSeed());

        Shards(e, point, direction, s);
        Flash(point, s);

        if (s.glitch != AstralGlitchScale.None) AstralGlitch.Trigger(s.glitch, point, s.glitchStrength, s.invertOneFrame, EventNames[(int)e]);
        AstralTempoDriver driver = AstralTempoDriver.Instance;
        if (driver != null)
        {
            driver.Pulse(e == AstralVfxEvent.Hit ? 0.25f : 0.8f);
            if (s.wave > 0.01f) driver.Wave(ground, Normalized(s.colorA), s.wave);
        }
    }

    private void Seal(Vector3 point, AstralEventStyle s, float segments, float completeness)
    {
        batch.AddQuad(AstralFxKind.Seal, point, new Vector3(s.size, 0f), new Vector3(0f, s.size), true,
            s.colorA, s.colorB, s.life, new Vector3(segments, completeness, 0f), NextSeed());
    }

    private void GroundRing(AstralFxKind kind, Vector3 ground, float radius, AstralEventStyle s, float life)
    {
        batch.AddQuad(kind, ground, Vector3.right * radius, StageForward * radius, false,
            s.colorA, s.colorB, life, Vector3.zero, NextSeed());
    }

    private void Implode(Vector3 point, AstralEventStyle s)
    {
        batch.AddQuad(AstralFxKind.Implosion, point, new Vector3(s.size * 1.5f, 0f), new Vector3(0f, s.size * 1.5f), true,
            s.colorB, s.colorB, s.life, Vector3.zero, NextSeed());
    }

    /// <summary>Onizleme: Kanli Kabul'un ilk yarisi (ice cokme).</summary>
    public void EmitImplosion(Vector3 point)
    {
        AstralEventStyle s = Style(AstralVfxEvent.BloodAccept);
        if (ready && s != null) Implode(point, s);
    }

    private void Shards(AstralVfxEvent e, Vector3 point, Vector3 direction, AstralEventStyle s)
    {
        // T4'te kiymik yariya iner: ekrandaki tek parlak sey hale olmali.
        int amount = Eclipse > 0.5f ? s.shards / 2 : s.shards;
        if (amount <= 0) return;
        float half = Mathf.Clamp(s.shardSpread, 5f, 360f) * 0.5f;
        Vector3 side = Vector3.Cross(StageUp, direction);
        if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
        side.Normalize();
        Vector3 other = Vector3.Cross(direction, side);
        for (int i = 0; i < amount; i++)
        {
            float a = NextSeed();
            float b = NextSeed();
            float c = NextSeed();
            float off = Mathf.Sqrt(a) * half * Mathf.Deg2Rad;
            float around = b * Mathf.PI * 2f;
            Vector3 dir = direction * Mathf.Cos(off) + (side * Mathf.Cos(around) + other * Mathf.Sin(around)) * Mathf.Sin(off);
            bool golden = s.goldSparks && i % 3 == 0;
            // Clash: iki yana iki renk; digerlerinde ikinci renk dortte birinde.
            bool second = e == AstralVfxEvent.Clash ? Vector3.Dot(dir, side) > 0f : i % 4 == 1;
            Color main = golden ? gold : second ? s.colorB : s.colorA;
            Color dark = golden ? gold * 0.3f : s.colorA * 0.25f;
            float speed = s.shardSpeed * (0.45f + 0.9f * c);
            float length = s.shardSize * (golden ? 0.5f : 0.5f + 1.1f * a);
            batch.AddShard(point + dir * 0.08f, dir * speed, length, main, dark, s.life * (0.9f + 0.8f * b), golden ? 9f : 3f, c);
        }
    }

    private void Flash(Vector3 point, AstralEventStyle s)
    {
        if (s.light <= 0.01f || Eclipse > 0.5f) return;
        ref PooledLight p = ref lights[nextLight];
        nextLight = (nextLight + 1) % MaxLights;
        if (p.light == null) return;
        p.age = 0f;
        p.life = Mathf.Max(0.06f, s.life);
        // T3 yukselisinde anlik isik kisiktir: govdeyi zemin tonuna cikarmasin.
        float intensity = s.light * (tierBreaking ? 0.2f : 1f);
        p.intensity = intensity;
        p.light.color = Normalized(s.colorA);
        p.light.range = s.lightRange;
        p.light.transform.position = point + StageUp * 0.25f;
        p.light.intensity = intensity;
        p.light.enabled = true;
    }

    /// <summary>Yalniz olcum: etkin anlik isiklari gecici olarak kapatir ya da geri acar.</summary>
    public void MuteFlashLights(bool mute)
    {
        // Forward+ isik kullanim maskesini garanti etmez: isigin kendisi kapatilir, yalniz kapatilanlar geri acilir.
        for (int i = 0; i < MaxLights; i++)
        {
            Light l = lights[i].light;
            if (l == null) continue;
            if (mute)
            {
                mutedLights[i] = l.enabled;
                l.enabled = false;
            }
            else if (mutedLights[i]) l.enabled = true;
        }
    }

    /// <summary>Havuzlari ilerletir ve aglari yazar. Oyunda LateUpdate, onizlemede elle cagrilir.</summary>
    public void Step(float dt, Camera cam)
    {
        if (!ready) return;
        for (int i = 0; i < MaxLights; i++)
        {
            if (lights[i].light == null || !lights[i].light.enabled) continue;
            lights[i].age += dt;
            float k = lights[i].age / lights[i].life;
            if (k >= 1f) lights[i].light.enabled = false;
            else lights[i].light.intensity = lights[i].intensity * (1f - k) * (1f - k);
        }

        AstralTempoDriver driver = AstralTempoDriver.Instance;
        bool halo = driver != null && driver.Eclipse > 0.01f && driver.Hero != null;
        if (halo)
        {
            Vector3 back = cam != null ? cam.transform.forward * 0.55f : StageForward * 0.55f;
            Vector3 centre = driver.Hero.position + StageUp * 1.4f + back; // bedenin arkasinda: govde halkayi orter
            float k = driver.Eclipse;
            batch.SetHalo(true, centre, haloRadius * Mathf.Lerp(1.5f, 1f, Mathf.SmoothStep(0f, 1f, k)),
                driver.EclipseRemaining, haloThickness,
                new Color(haloRing.r, haloRing.g, haloRing.b, k), haloGlow);
        }
        else
        {
            batch.SetHalo(false, Vector3.zero, 0f, 0f, 0f, Color.clear, Color.clear);
        }

        RiftShards(driver, dt);
        sealLoad = Mathf.MoveTowards(sealLoad, 0f, dt * 2.5f);
        StepMotes(dt);
        ghosts.Step(dt);
        batch.Step(dt, cam);
    }

    // T3: kahramanin cevresinden yavasca yukselen kiymiklar (yaklasik her dortte biri camgobegi). T4'te durur.
    private void RiftShards(AstralTempoDriver driver, float dt)
    {
        if (driver == null || driver.Hero == null || dt <= 0f) return;
        float amount = Mathf.Clamp01((driver.SmoothTier - 2.2f) / 0.7f) * (1f - driver.Eclipse);
        if (amount <= 0f)
        {
            riftShardDebt = 0f;
            return;
        }
        riftShardDebt = Mathf.Min(riftShardDebt + dt * 22f * amount, 3f);
        while (riftShardDebt >= 1f)
        {
            riftShardDebt -= 1f;
            float a = NextSeed(), b = NextSeed(), c = NextSeed();
            float angle = a * Mathf.PI * 2f;
            float radius = Mathf.Lerp(2.5f, 10f, Mathf.Sqrt(b)); // kahramanin ustu bos kalir: dovus okunur
            Vector3 at = driver.Hero.position + Vector3.right * (Mathf.Cos(angle) * radius)
                + StageForward * (Mathf.Sin(angle) * radius) + StageUp * (0.2f + 1.2f * c);
            bool second = c > 0.74f;
            Color main = second ? new Color(0.10f, 0.95f, 1.15f) : new Color(1.05f, 0.80f, 1.60f);
            batch.AddShard(at, StageUp * (2.2f + 2.6f * b), 0.22f + 0.34f * a, main, main * 0.25f, 1.1f + 0.7f * b, -1.2f, c);
        }
    }

    /// <summary>Olum patlamasi (AstralSealBreak.TryDeath). Halka ve fraksiyon parlakligi yoktur.</summary>
    public bool EmitSealBreak(Vector2 at, float scale, EnemyFaction faction, Transform energyTarget)
    {
        if (!ready) return false;
        SealBreakCount++;
        scale = Mathf.Clamp(scale, 0.5f, 2.5f);
        Vector3 point = ToWorld(at, 0.75f * scale);
        bool quiet = Eclipse > 0.5f;
        float crowd = 1f / (1f + sealLoad);
        sealLoad = Mathf.Min(sealLoad + 1f, 4f);

        // Bosluk ozunu govdenin ic yuzu gosterir (AstralSealBreak shader). Implosion burada halka gibi okunuyordu.
        Color tint = faction == EnemyFaction.Demon ? WineGlass : faction == EnemyFaction.Human ? SteelGlass : VioletGlass * 0.6f;
        int count = Mathf.Clamp(Mathf.RoundToInt(8f * Mathf.Sqrt(scale) * (quiet ? 0.5f : 1f) * Mathf.Lerp(0.5f, 1f, crowd)), 3, 12);
        for (int i = 0; i < count; i++)
        {
            float a = NextSeed(), b = NextSeed(), c = NextSeed();
            float angle = (i + a) / count * Mathf.PI * 2f;
            Vector3 dir = Vector3.right * Mathf.Cos(angle) + StageForward * Mathf.Sin(angle) + StageUp * (0.35f + 0.7f * b);
            Color main = i % 3 == 0 ? BoneHot * 0.8f : tint;
            batch.AddShard(point + dir * (0.18f * scale), dir.normalized * (3.2f + 3.4f * c), (0.26f + 0.34f * b) * Mathf.Sqrt(scale),
                main, BoneDark, 0.38f + 0.24f * a, 8f, c);
        }

        if (energyTarget != null) AddMotes(point, energyTarget, Mathf.Clamp(Mathf.RoundToInt(3f * scale), 3, 8));
        return true;
    }

    /// <summary>Oyuncu hasari (AstralSealBreak.TryHurt): tek yonlu kemik cizgisi ve birkac mor kiymik.</summary>
    public bool EmitHurt(Vector2 at, float strength01, Vector2 direction)
    {
        if (!ready) return false;
        HurtCount++;
        float s = Mathf.Clamp01(strength01);
        Vector2 dir = direction.sqrMagnitude > 1e-4f ? direction.normalized : AwayFromNearestEnemy(at);
        Vector3 point = ToWorld(at, 0.55f);
        // Cizgi ekran duzlemindedir; oyun duzleminin yonu ekranda yaklasik aynidir.
        batch.AddQuad(AstralFxKind.AccentLine, point, dir * Mathf.Lerp(0.75f, 1.25f, s),
            new Vector2(-dir.y, dir.x) * Mathf.Lerp(0.09f, 0.16f, s), true,
            BoneHot * 1.1f, VioletGlass * 0.6f, 0.15f, Vector3.zero, NextSeed());

        Vector3 forward = ToWorldDirection(dir);
        Vector3 side = Vector3.Cross(StageUp, forward).normalized;
        int count = Mathf.RoundToInt(Mathf.Lerp(4f, 8f, s));
        for (int i = 0; i < count; i++)
        {
            float a = NextSeed(), b = NextSeed();
            Vector3 d = (forward + side * ((a - 0.5f) * 0.8f) + StageUp * (0.15f + 0.3f * b)).normalized;
            batch.AddShard(point + d * 0.2f, d * (5f + 4f * b), 0.12f + 0.12f * a, i % 2 == 0 ? BoneHot * 0.8f : VioletGlass,
                BoneDark, 0.20f + 0.10f * b, 5f, a);
        }
        return true;
    }

    // Yalniz okuma: saldirganin yonu verilmediyse en yakin dusmandan disari.
    private static Vector2 AwayFromNearestEnemy(Vector2 at)
    {
        var filter = new ContactFilter2D { useTriggers = true };
        int found = Physics2D.OverlapCircle(at, 5f, filter, nearby);
        Vector2 best = Vector2.zero;
        float distance = float.MaxValue;
        for (int i = 0; i < found; i++)
        {
            EnemyBase enemy = nearby[i] != null ? nearby[i].GetComponentInParent<EnemyBase>() : null;
            nearby[i] = null;
            if (enemy == null || enemy.IsDying) continue;
            Vector2 d = at - (Vector2)enemy.transform.position;
            if (d.sqrMagnitude >= distance || d.sqrMagnitude < 1e-4f) continue;
            distance = d.sqrMagnitude;
            best = d;
        }
        return best.sqrMagnitude > 1e-4f ? best.normalized : Vector2.right;
    }

    private void AddMotes(Vector3 from, Transform target, int count)
    {
        for (int i = 0; i < MaxMotes && count > 0; i++)
        {
            if (motes[i].alive) continue;
            count--;
            float a = NextSeed() * Mathf.PI * 2f;
            motes[i] = new Mote
            {
                alive = true, target = target, age = 0f, lift = 1.1f + 0.15f * count,
                start = from + (Vector3.right * Mathf.Cos(a) + StageForward * Mathf.Sin(a)) * 0.4f
            };
        }
    }

    private void StepMotes(float dt)
    {
        for (int i = 0; i < MaxMotes; i++)
        {
            if (!motes[i].alive) continue;
            motes[i].age += dt;
            float k = (motes[i].age - MoteDelay) / MoteFlight;
            if (motes[i].target == null || k >= 1f)
            {
                motes[i].alive = false;
                motes[i].target = null;
                continue;
            }
            if (k < 0f || dt <= 0f) continue;
            float e = k * k * (3f - 2f * k);
            Vector3 end = ToWorld(motes[i].target.position, 0.8f);
            Vector3 mid = Vector3.Lerp(motes[i].start, end, 0.5f) + StageUp * motes[i].lift;
            Vector3 p = Vector3.Lerp(Vector3.Lerp(motes[i].start, mid, e), Vector3.Lerp(mid, end, e), e);
            float size = Mathf.Lerp(0.20f, 0.11f, k);
            batch.AddQuad(AstralFxKind.Flare, p, new Vector3(size, 0f), new Vector3(0f, size), true,
                VioletGlass * 0.8f, VioletGlass * 0.5f, 0.045f, Vector3.zero, i * 0.13f);
        }
    }

    public void ClearAll()
    {
        if (!ready) return;
        for (int i = 0; i < MaxMotes; i++) motes[i] = default;
        batch.Clear();
        ghosts.Clear();
        for (int i = 0; i < MaxTrails; i++) trails[i].Clear();
        for (int i = 0; i < MaxLights; i++)
            if (lights[i].light != null) lights[i].light.enabled = false;
    }

    // ------------------------------------------------------------------ yardimci

    private void Count() => EventCount++;

    // Efekt rastgeleligi oynanisin UnityEngine.Random akisini tuketmesin diye kendi uretecini kullanir.
    private float NextSeed()
    {
        seedState = Mathf.Repeat(seedState * 137.31f + 0.6180339f, 1f);
        return seedState;
    }

    private static Color Scale(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

    // Profil renkleri DOGRUSAL HDR'dir. Light.color ve AstralTempoDriver.Wave ise sRGB bekler ve kendileri dogrusala
    // cevirir: dogrusal deger verilirse mor iki kez cevrilip saf maviye duser (dilimde kahramanin bacagi lacivert oldu).
    private static Color Normalized(Color c)
    {
        float m = Mathf.Max(c.maxColorComponent, 0.001f);
        return new Color(c.r / m, c.g / m, c.b / m, 1f).gamma;
    }

    private static Vector3 ToWorld(Vector2 gameplay, float height)
        => new Vector3(gameplay.x, gameplay.y, Iso3DSettings.DepthForY(gameplay.y)) + StageUp * height;

    private static Vector3 ToWorldDirection(Vector2 gameplay)
    {
        if (gameplay.sqrMagnitude < 1e-5f) return Vector3.right;
        Vector3 d = new Vector3(gameplay.x, gameplay.y, Iso3DSettings.DepthForY(gameplay.y));
        return d.normalized;
    }
}
