using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Paket 5: arenanin etkilesimli nesneleri (yalniz yeni gorunumde, AstralRoom kurar).
///
/// - Asili levha: zemindeki civiye kilic savrulunca havada donmus levha kisa bir uyaridan sonra duser; altindaki dusmanlar
///   ikincil hasar alir ve sersemler, levha dustugu yerde siper olur. Oyuncuya zarar vermez (oyuncunun araci).
/// - Kirilir kristal: kristal obegi siperdir; birkac savurusta kirilir, parcalari cevredeki dusmanlari yaralayip iter, siper kalkar.
/// - Yarik: kenarinda agir darbe alan ve yarigin icine dogru vurulan dusman duser. Agir darbe silah verisinden okunur:
///   darbenin denge (gard) baskisi dusmanin en cok dengesinin AstralArenaCatalog.rift.heavyPressure01 payini gecer ya da
///   dengeyi kirar (baski = hasar x silahin stabilityDamageMultiplier x eylem carpani). Kim duser de veridedir: siradan
///   dusman (normalFalls), elit (eliteFalls); boss ve mini boss hic dusmez; IRiftFallImmune tasiyan dusmez.
///   Elit tutunmasi (eliteTeeterSeconds > 0): elit ilk agir darbede dusmez, kenarda tutunup sendeler (yerinde sabit,
///   sersem). Bu sure icinde gelen ikinci bir birincil vurus (agir olmasi ya da yariga bakmasi gerekmez) onu dusurur;
///   gelmezse elit toparlanir ve yariktan geri itilir. Dusurmek kisa yol degil, kazanilan bir andir.
///   Dusen dusman normal olum yolundan olur (TakeSecondaryDamage -> Die: OnAnyEnemyKilled, RoomManager.OnEnemyDied,
///   OnEnemyRewardDeath); ikincil hasar oldugu icin isabet/kirilma olgusu ve birincil odul yoktur.
///   Sahiplik (K34 A): uc nesneyi de oyuncunun kendi eylemi tetikler (civiye savurus, kristale savurus, yariga iten
///   birincil darbe); hasarin kaynagi nesnedir, sahibi oyuncudur (DamageOwner.PlayerEnvironment): bu hasarla olen dusman
///   ganimet ve dolayli oldurme odulu verir. Yarikta sahiplik dususu baslatan darbeden okunur; oyuncuya ait olmayan bir
///   darbe dusurduyse olum sahipsizdir. Gecmisteki bir oyuncu temasi buraya sayilmaz. Yarik oyuncuya ve Dash'e kati engeldir,
///   mermiye degil (ProjectilePassThrough).
///
/// Kilic temasi oyuncunun savurus olayindan (PlayerCombat.OnAttackStarted: koken, yon, erisim, yay) okunur; nesneler
/// IDamageable DEGILDIR: vurmak Tempo, isabet olgusu, XP ya da darbe hissi uretmez. Dusmana verilen hasar
/// EnemyBase.TakeSecondaryDamage yoludur (ikincil: birincil odul ve dusman tepkisi yok).
/// </summary>
[DisallowMultipleComponent]
public class AstralArenaProps : MonoBehaviour
{
    /// <summary>Levha: uyaridan dususe kadar (sn) ve dusus suresi.</summary>
    public const float SlabWarn = 0.75f, SlabFall = 0.28f;
    /// <summary>Levha dusmanin en cok canindan bu payi alir; boss/mini boss icin ikinci deger.</summary>
    public const float SlabDamage = 0.45f, SlabDamageBoss = 0.06f, SlabStun = 1.4f;
    /// <summary>Kristal patlamasi: can payi, itme mesafesi.</summary>
    public const float BurstDamage = 0.2f, BurstDamageBoss = 0.04f, BurstPush = 1.4f;
    /// <summary>Yarik: kenara bu kadar yakin (sahne metresi) ve yarik yonune bu kadar bakan darbe dusurur.</summary>
    public const float RiftEdge = 1.1f, RiftAim = 0.35f;

    private static readonly Color Violet = new Color(0.55f, 0.36f, 0.96f, 1f);
    private static readonly Color Cyan = new Color(0.13f, 0.83f, 0.93f, 1f);

    private class Prop
    {
        public AstralArenaData.Interactable data;
        public Transform nail, slab, crystal;
        public int hitsLeft;
        public bool spent;
        public float fallAt = -1f;
        public Vector3 slabFrom;
        public Quaternion slabFromRot;
        public LineRenderer ring;
        public Collider2D blocker;
        public GameObject cover;
        public Renderer[] renderers;
    }

    private struct Swing
    {
        public float at;
        public float range, arc;
        public Vector2 direction;
    }

    private readonly List<Prop> props = new List<Prop>();
    private readonly List<Swing> swings = new List<Swing>();
    private readonly List<EnemyBase> falling = new List<EnemyBase>();

    /// <summary>Kenarda tutunan elit: ne zaman basladi, ne zaman toparlanir, hangi yarik, hangi noktaya sabit.</summary>
    private class Teeter
    {
        public float start, end;
        public AstralArenaData.Rift rift;
        public Vector2 pin;
    }
    private readonly Dictionary<EnemyBase, Teeter> teetering = new Dictionary<EnemyBase, Teeter>();
    /// <summary>Tutunmayi baslatan darbeyle ayni savurusun ardisik isabetleri (cift kilic) ikinci vurus sayilmaz.</summary>
    public const float TeeterGrace = 0.18f;
    /// <summary>Toparlanan elit yariktan bu kadar geri itilir.</summary>
    public const float TeeterRecoverPush = 1.0f;
    private Collider2D[] buffer = new Collider2D[24];
    private AstralArenaData arena;
    private AstralEnvironment environment;
    private Transform roomRoot;
    private PlayerCombat combat;

    /// <summary>Etkilesimli nesnelerin sayisi ve harcanmislari (test okur).</summary>
    public int Count => props.Count;
    public int SpentCount { get { int n = 0; foreach (Prop p in props) if (p.spent) n++; return n; } }
    public int RiftFalls { get; private set; }
    /// <summary>Elit tutunmalari ve toparlanmalari (test okur).</summary>
    public int RiftTeeters { get; private set; }
    public int RiftRecoveries { get; private set; }
    public bool IsTeetering(EnemyBase enemy) => enemy != null && teetering.ContainsKey(enemy);

    private AstralArenaCatalog.RiftRules riftRules = new AstralArenaCatalog.RiftRules();

    public void Setup(AstralArenaData data, AstralEnvironment env, Transform room, AstralArenaCatalog.RiftRules rules = null)
    {
        arena = data;
        if (rules != null) riftRules = rules;
        environment = env;
        roomRoot = room;
        Transform envRoot = env != null ? env.transform : null;
        foreach (AstralArenaData.Interactable it in data.interactables)
        {
            var p = new Prop { data = it, hitsLeft = Mathf.Max(1, it.hits) };
            if (envRoot != null)
            {
                p.nail = Find(envRoot, it.nail);
                p.slab = Find(envRoot, it.slab);
                p.crystal = Find(envRoot, it.crystal);
            }
            if (p.crystal != null) p.renderers = p.crystal.GetComponentsInChildren<Renderer>(true);
            if (it.kind == AstralArenaData.InteractableKind.CrystalCover && it.blocker >= 0)
            {
                // Kristal engeli oda kurulurken Blocker_<sira>_crystalCover adiyla yapildi: kirilinca o kapanir.
                Transform b = room.Find("Blocker_" + it.blocker + "_crystalCover");
                if (b != null) p.blocker = b.GetComponent<Collider2D>();
            }
            props.Add(p);
        }
        if (isActiveAndEnabled) RegisterRifts();
    }

    private static Transform Find(Transform root, string path) => string.IsNullOrEmpty(path) ? null : root.Find(path);

    /// <summary>Hat 3D: EnemyFieldPoints kayit sahibi (oda basina tek).</summary>
    private static int fieldOwnerSeq;
    private readonly int fieldOwner = ++fieldOwnerSeq;

    private void OnEnable()
    {
        EnemyBase.OnAnyDamageResolved += OnDamage;
        RegisterRifts();
    }

    /// <summary>
    /// Hat 3D yarik zekasi: bosluklar dusman hareketine Hazard noktasi olarak bildirilir (EnemyFieldPoints; dolasma, kenar
    /// tedirginligi, oyuncuyu kenara sikistirma). Oda kapaninca (OnDisable) kaldirilir.
    /// </summary>
    private void RegisterRifts()
    {
        EnemyFieldPoints.Remove(fieldOwner);
        if (arena == null || arena.rifts == null) return;
        float yScale = 1f / Mathf.Max(0.05f, AstralArenaData.SinElevation);
        foreach (AstralArenaData.Rift rift in arena.rifts)
            EnemyFieldPoints.AddHazard(fieldOwner, rift.center, rift.radius, yScale);
    }

    private void OnDisable()
    {
        EnemyBase.OnAnyDamageResolved -= OnDamage;
        EnemyFieldPoints.Remove(fieldOwner);
        if (combat != null) combat.OnAttackStarted -= OnAttack;
        combat = null;
        swings.Clear();
    }

    private void Update()
    {
        if (combat == null)
        {
            combat = FindAnyObjectByType<PlayerCombat>();
            if (combat != null) combat.OnAttackStarted += OnAttack;
        }
        for (int i = swings.Count - 1; i >= 0; i--)
        {
            if (Time.time < swings[i].at) continue;
            Swing s = swings[i];
            swings.RemoveAt(i);
            if (combat != null) Strike(combat.transform.position, s);
        }
        foreach (Prop p in props) TickSlab(p);
        TickTeeters();
    }

    private void OnAttack(PlayerAttackFeedbackData data)
    {
        if (data.direction.sqrMagnitude < 0.0001f) return;
        // Darbe ani: savurusun ortasi; bilinmiyorsa kisa bir gecikme. Konum o anki oyuncudan okunur (saldiri adimi).
        swings.Add(new Swing
        {
            at = Time.time + (data.impactTime > 0f ? data.impactTime : 0.12f),
            range = Mathf.Max(1f, data.range),
            arc = Mathf.Clamp(data.arcAngle, 30f, 360f),
            direction = data.direction.normalized
        });
    }

    /// <summary>Bir savurusun darbe ani (test ve oyuncu olayi ayni yoldan): yaydaki nesneler vurulur.</summary>
    public void StrikeAt(Vector2 origin, Vector2 direction, float range, float arcDegrees) =>
        Strike(origin, new Swing { range = range, arc = arcDegrees, direction = direction.normalized });

    /// <summary>i. nesne harcandi mi (levha dustu, kristal kirildi).</summary>
    public bool IsSpent(int index) => props[index].spent;

    private void Strike(Vector2 origin, Swing s)
    {
        foreach (Prop p in props)
        {
            if (p.spent || p.fallAt >= 0f) continue;
            // Nesnenin oyun duzlemindeki kabaca yaricapi kadar erisim payi.
            float pad = p.data.kind == AstralArenaData.InteractableKind.CrystalCover ? p.data.radius : 0.55f;
            Vector2 to = p.data.point - origin;
            float d = to.magnitude;
            if (d > s.range + pad) continue;
            if (d > 0.3f && Vector2.Angle(s.direction, to) > s.arc * 0.5f + Mathf.Rad2Deg * Mathf.Atan2(pad, d)) continue;
            if (p.data.kind == AstralArenaData.InteractableKind.HangSlab) StartFall(p);
            else HitCrystal(p, to.sqrMagnitude > 0.0001f ? to.normalized : s.direction);
        }
    }

    // ------------------------------------------------------------------ asili levha

    private void StartFall(Prop p)
    {
        p.fallAt = Time.time + SlabWarn;
        // Hareketli listesinden cikar: AstralEnvironment artik bu levhaya dokunmasin.
        if (environment != null && p.slab != null) environment.movers.RemoveAll(m => m.target == p.slab);
        if (p.slab != null)
        {
            p.slabFrom = p.slab.localPosition;
            p.slabFromRot = p.slab.localRotation;
        }
        p.ring = Ring("SlabWarning", p.data.point, p.data.radius, Violet);
        SupportPulseVisualUtility.SpawnPulse(p.data.point, 0.15f, 0.7f, 0.25f, Violet);
        AudioManager.Play(AudioEventId.ArenaSlabCrack, gameObject, p.data.point); // 2C ses
    }

    private void TickSlab(Prop p)
    {
        if (p.spent || p.fallAt < 0f) return;
        float warn = 1f - Mathf.Clamp01((p.fallAt - Time.time) / SlabWarn);
        if (p.ring != null)
        {
            p.ring.widthMultiplier = Mathf.Lerp(0.05f, 0.12f, warn);
            Color c = Violet;
            c.a = Mathf.Lerp(0.35f, 1f, warn);
            p.ring.startColor = p.ring.endColor = c;
        }
        float t = Mathf.Clamp01((Time.time - p.fallAt) / SlabFall);
        if (p.slab != null && Time.time >= p.fallAt)
        {
            // Yercekimi gibi hizlanarak iner; son durusta zemine saplanmis, yana yatik.
            float k = t * t;
            Vector3 rest = new Vector3(p.slabFrom.x, 0.15f, p.slabFrom.z);
            p.slab.localPosition = Vector3.Lerp(p.slabFrom, rest, k);
            Quaternion lean = Quaternion.Euler(0f, p.slabFromRot.eulerAngles.y, 0f) * Quaternion.Euler(68f, 0f, 9f);
            p.slab.localRotation = Quaternion.Slerp(p.slabFromRot, lean, k);
        }
        if (t < 1f) return;
        Land(p);
    }

    private void Land(Prop p)
    {
        p.spent = true;
        if (p.ring != null) Destroy(p.ring.gameObject);
        float radius = p.data.radius;
        int count = CombatPhysicsQueryUtility.OverlapCircleAllLayers(p.data.point, radius, ref buffer, buffer.Length);
        var done = new HashSet<EnemyBase>();
        for (int i = 0; i < count; i++)
        {
            EnemyBase enemy = buffer[i] != null ? buffer[i].GetComponentInParent<EnemyBase>() : null;
            if (enemy == null || !enemy.IsAlive || !done.Add(enemy)) continue;
            bool big = IsBig(enemy);
            enemy.TakeSecondaryDamage(enemy.MaxHealth * (big ? SlabDamageBoss : SlabDamage), 0f, gameObject, DamageOwner.PlayerEnvironment);
            if (!big && enemy.IsAlive) enemy.Stun(SlabStun);
        }
        SupportPulseVisualUtility.SpawnPulse(p.data.point, 0.3f, radius * 1.2f, 0.32f, Violet);
        AudioManager.Play(AudioEventId.ArenaSlabImpact, gameObject, p.data.point); // 2C ses (ezme duyurusu yok: kullanici karari)
        // Siper: oyuncu levhanin altindaysa engel o cikana kadar bekler (icine sikismasin).
        var cover = new GameObject("SlabCover") { layer = Mathf.Max(0, LayerMask.NameToLayer("Environment")) };
        cover.transform.SetParent(roomRoot, false);
        cover.transform.localPosition = p.data.point;
        var circle = cover.AddComponent<CircleCollider2D>();
        circle.radius = 0.85f;
        p.cover = cover;
        p.blocker = circle;
        if (PlayerInside(p.data.point, circle.radius + 0.4f)) circle.enabled = false;
    }

    private void LateUpdate()
    {
        foreach (Prop p in props)
            if (p.spent && p.cover != null && p.blocker != null && !p.blocker.enabled && !PlayerInside(p.data.point, 1.25f))
                p.blocker.enabled = true;
    }

    private bool PlayerInside(Vector2 at, float radius) =>
        combat != null && Vector2.Distance(combat.transform.position, at) < radius;

    // ------------------------------------------------------------------ kristal

    private void HitCrystal(Prop p, Vector2 from)
    {
        p.hitsLeft--;
        SupportPulseVisualUtility.SpawnPulse(p.data.point, 0.2f, p.data.radius + 0.4f, 0.18f, Cyan);
        // 2C ses: her vurusta perde bir adim (~2 yariton) yukselir; son vurusta yalniz kirilma calar.
        if (p.hitsLeft > 0)
            AudioManager.Play(AudioEventId.ArenaCrystalHit, gameObject, p.data.point,
                Mathf.Pow(1.12f, Mathf.Max(0, p.data.hits - p.hitsLeft - 1)));
        else
            AudioManager.Play(AudioEventId.ArenaCrystalShatter, gameObject, p.data.point);
        if (p.hitsLeft > 0) return;
        p.spent = true;
        if (p.renderers != null)
            foreach (Renderer r in p.renderers)
                if (r != null) r.enabled = false;
        if (p.blocker != null) p.blocker.enabled = false;
        float radius = Mathf.Max(p.data.radius, p.data.burst);
        int count = CombatPhysicsQueryUtility.OverlapCircleAllLayers(p.data.point, radius, ref buffer, buffer.Length);
        var done = new HashSet<EnemyBase>();
        for (int i = 0; i < count; i++)
        {
            EnemyBase enemy = buffer[i] != null ? buffer[i].GetComponentInParent<EnemyBase>() : null;
            if (enemy == null || !enemy.IsAlive || !done.Add(enemy)) continue;
            bool big = IsBig(enemy);
            enemy.TakeSecondaryDamage(enemy.MaxHealth * (big ? BurstDamageBoss : BurstDamage), 0f, gameObject, DamageOwner.PlayerEnvironment);
            Vector2 away = (Vector2)enemy.transform.position - p.data.point;
            if (enemy.IsAlive) EnemyKnockback.Push(enemy, away.sqrMagnitude > 0.0001f ? away : from, BurstPush, 0.14f);
        }
        SupportPulseVisualUtility.SpawnPulse(p.data.point, 0.3f, radius, 0.3f, Cyan);
    }

    // ------------------------------------------------------------------ yarik

    private void OnDamage(EnemyBase enemy, EnemyDamageResult result)
    {
        if (!isActiveAndEnabled || arena == null || arena.rifts == null || arena.rifts.Length == 0) return;
        if (enemy == null || !enemy.IsAlive || !CanFall(enemy) || result.ignored || result.payload.isSecondary || falling.Contains(enemy)) return;
        // K34 A: dususun sahibi onu baslatan darbenin sahibidir (olay koku); nesne hasar kaynagi olarak kalir.
        DamageOwner pusher = RiftOwner(KillOwnership.OwnerOf(result.payload));
        if (teetering.TryGetValue(enemy, out Teeter hold))
        {
            // Tutunan elite ikinci birincil vurus: dusurur. Ayni savurusun ilk isabetleri sayilmaz.
            if (Time.time - hold.start < TeeterGrace) return;
            teetering.Remove(enemy);
            StartCoroutine(Fall(enemy, hold.rift, pusher));
            return;
        }
        EnemyDamagePayload hit = result.payload;
        if (!IsHeavy(result)) return;
        Vector2 dir = hit.hitDirection.sqrMagnitude > 0.0001f ? hit.hitDirection : enemy.LastHitDirection;
        Vector2 p = enemy.transform.position;
        Vector3 ps = AstralArenaData.ToScene(p);
        Vector3 ds = AstralArenaData.ToScene(dir);
        var at = new Vector2(ps.x, ps.z);
        var aim = new Vector2(ds.x, ds.z).normalized;
        foreach (AstralArenaData.Rift rift in arena.rifts)
        {
            Vector2 to = rift.center - at;
            float edge = to.magnitude - rift.radius;
            if (edge > RiftEdge || Vector2.Dot(aim, to.normalized) < RiftAim) continue;
            if (Teeters(enemy)) StartTeeter(enemy, rift);
            else StartCoroutine(Fall(enemy, rift, pusher));
            return;
        }
    }

    /// <summary>
    /// Yariga dusurmenin sahibi: iten darbe oyuncununsa oyuncunun cevre oldurmesi, yoldasinsa yoldas destekli, degilse
    /// sahipsiz (dusman ya da kaynaksiz darbe).
    /// </summary>
    public static DamageOwner RiftOwner(DamageOwner pusher)
    {
        switch (pusher)
        {
            case DamageOwner.Player:
            case DamageOwner.PlayerEnvironment: return DamageOwner.PlayerEnvironment;
            case DamageOwner.Companion: return DamageOwner.Companion;
            default: return DamageOwner.None;
        }
    }

    private System.Collections.IEnumerator Fall(EnemyBase enemy, AstralArenaData.Rift rift, DamageOwner owner)
    {
        falling.Add(enemy);
        RiftFalls++;
        AudioManager.Play(AudioEventId.ArenaRiftFall, gameObject, enemy.transform.position); // 2C ses (UCURUM duyurusu yok)
        Vector2 from = enemy.transform.position;
        Vector2 into = AstralArenaData.ToGameplay(rift.center.x, rift.center.y);
        Vector2 target = from + (into - from).normalized * Mathf.Min(rift.radius * 0.5f, Vector2.Distance(from, into));
        var body = enemy.GetComponent<Rigidbody2D>();
        for (float e = 0f; e < 0.22f && enemy != null && enemy.IsAlive; e += Time.deltaTime)
        {
            Vector2 at = Vector2.Lerp(from, target, e / 0.22f);
            if (body != null) body.position = at;
            enemy.transform.position = at;
            yield return null;
        }
        if (enemy != null && enemy.IsAlive)
        {
            SupportPulseVisualUtility.SpawnPulse(enemy.transform.position, 0.2f, 1.6f, 0.3f, Violet);
            enemy.TakeSecondaryDamage(enemy.CurrentHealth + enemy.MaxHealth, 0f, gameObject, owner);
        }
        falling.Remove(enemy);
    }

    /// <summary>
    /// Bu dusman dusmeden once tutunur mu: elit, ya da IRiftTeeter tasiyan buyuk govde (Hat 3D: Dev); tutunma suresi veride
    /// acik olmali.
    /// </summary>
    public bool Teeters(EnemyBase enemy)
    {
        if (enemy == null || riftRules.eliteTeeterSeconds <= 0f) return false;
        if (enemy.CombatClass == EnemyCombatClass.Elite) return true;
        foreach (IRiftTeeter big in enemy.GetComponents<IRiftTeeter>())
            if (big.RiftTeeters) return true;
        return false;
    }

    private void StartTeeter(EnemyBase enemy, AstralArenaData.Rift rift)
    {
        float seconds = riftRules.eliteTeeterSeconds;
        teetering[enemy] = new Teeter { start = Time.time, end = Time.time + seconds, rift = rift, pin = enemy.transform.position };
        RiftTeeters++;
        // Sersemlik saldiriyi keser; super zirhli hamle reddederse elit yine de yerinde sabit kalir (TickTeeters).
        enemy.Stun(seconds);
        EnemyStateFeedback.EnsureFor(enemy.gameObject)?.ShowState(EnemyStateFeedbackType.Broken, seconds);
        SupportPulseVisualUtility.SpawnPulse(enemy.transform.position, 0.12f, 1.1f, seconds, Violet);
        AudioManager.Play(AudioEventId.ArenaSlabCrack, gameObject, enemy.transform.position); // kenar catlar (2C sesi, ozel ses yok)
    }

    private void TickTeeters()
    {
        if (teetering.Count == 0) return;
        List<EnemyBase> done = null;
        foreach (KeyValuePair<EnemyBase, Teeter> pair in teetering)
        {
            EnemyBase enemy = pair.Key;
            Teeter t = pair.Value;
            if (enemy == null || !enemy.IsAlive || falling.Contains(enemy)) { (done ??= new List<EnemyBase>()).Add(enemy); continue; }
            if (Time.time < t.end)
            {
                // Kenarda sabit: ne kendi yuruyusu ne darbenin itmesi onu kenardan oynatir.
                var body = enemy.GetComponent<Rigidbody2D>();
                if (body != null) { body.position = t.pin; body.linearVelocity = Vector2.zero; }
                enemy.transform.position = t.pin;
                continue;
            }
            // Toparlandi: yariktan geri itilir.
            (done ??= new List<EnemyBase>()).Add(enemy);
            RiftRecoveries++;
            Vector2 into = AstralArenaData.ToGameplay(t.rift.center.x, t.rift.center.y);
            Vector2 away = (Vector2)enemy.transform.position - into;
            EnemyKnockback.Push(enemy, away.sqrMagnitude > 0.0001f ? away : Vector2.up, TeeterRecoverPush, 0.16f);
            SupportPulseVisualUtility.SpawnPulse(enemy.transform.position, 0.1f, 0.8f, 0.2f, Cyan);
        }
        if (done != null)
            foreach (EnemyBase e in done) teetering.Remove(e);
    }

    /// <summary>Agir darbe: dengeyi kirdi ya da denge baskisi en cok dengenin esik payini gecti (silah verisini izler).</summary>
    public bool IsHeavy(EnemyDamageResult result)
    {
        if (result.didBreak || result.balanceBroke) return true;
        float pressure = Mathf.Max(result.originalStabilityDamage, result.payload.stabilityDamage);
        return result.maxStability > 0f && pressure >= result.maxStability * riftRules.heavyPressure01;
    }

    /// <summary>Bu dusman yariga dusebilir mi (sinif verisi + kural verisi + IRiftFallImmune).</summary>
    public bool CanFall(EnemyBase enemy)
    {
        if (enemy == null) return false;
        foreach (IRiftFallImmune immune in enemy.GetComponents<IRiftFallImmune>())
            if (immune.RiftFallImmune) return false;
        switch (enemy.CombatClass)
        {
            case EnemyCombatClass.Normal: return riftRules.normalFalls;
            case EnemyCombatClass.Elite: return riftRules.eliteFalls;
            default: return false; // Boss, MiniBoss
        }
    }

    private static bool IsBig(EnemyBase enemy) =>
        enemy.CombatClass == EnemyCombatClass.Boss || enemy.CombatClass == EnemyCombatClass.MiniBoss;

    // ------------------------------------------------------------------ uyari halkasi (oyun duzleminde elips degil: oyun duzlemi daire)

    // Butun uyari halkalari tek malzemeyi paylasir: renk ve kalinlik LineRenderer'in kendi alanlarindadir, malzemede halkaya
    // ozgu deger yoktur. Halka basina olusturulan Material halkayla birlikte yok edilmedigi icin birikiyordu
    // (ayni kalip: ParentScript.LineMat). Yok edilmisse (Play'den cikis) yeniden kurulur.
    private static Material ringMaterial;
    private static Material RingMaterial =>
        ringMaterial != null ? ringMaterial : (ringMaterial = new Material(Shader.Find("Sprites/Default")) { name = "ArenaRing" });

    private LineRenderer Ring(string name, Vector2 center, float radius, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(roomRoot, false);
        go.transform.localPosition = center;
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        const int n = 40;
        line.positionCount = n;
        // Levhanin dusus alani sahnede dairedir; oyun duzleminde y ekseni sin(35) ile basiktir.
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius * AstralArenaData.SinElevation, 0f));
        }
        line.widthMultiplier = 0.05f;
        line.sharedMaterial = RingMaterial;
        line.startColor = line.endColor = color;
        line.sortingOrder = 20;
        return line;
    }

    private void OnDestroy()
    {
        foreach (Prop p in props)
            if (p.ring != null) Destroy(p.ring.gameObject);
    }
}
