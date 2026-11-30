using System.Collections.Generic;
using UnityEngine;

// F6 "Guard" grubu davranislari: fabrika, ortak yardimcilar, ortak kaynaklar (Celik enerjisi, Irade, aciklik defteri)
// ve calisma aninda kurulan basit isaret halkasi. Perk siniflari GuardPerks.Dash.cs / .Parry.cs / .Human.cs icindedir.
// Kurallar: birincil oduller yalniz birincil olgulardan; ikincil etkiler olgu yayimlamaz (TakeSecondaryDamage, tereddut);
// boss/agir hedef cekilmez, kilitlenmez, sersemletilmez (yerine sinirli denge baskisi); taahhut edilmis saldiri degismez.

public static partial class PerkBehaviours
{
    static partial void CreateGuard(string key, ref PerkBehaviour result)
    {
        switch (key)
        {
            case PerkRegistry.BehaviourGuardD11: result = new SilentStepPerk(); break;
            case PerkRegistry.BehaviourGuardD12: result = new LastMomentDashPerk(); break;
            case PerkRegistry.BehaviourGuardD13: result = new LightAfterimagePerk(); break;
            case PerkRegistry.BehaviourGuardD14: result = new BlindSpotPerk(); break;
            case PerkRegistry.BehaviourGuardD16: result = new RelentlessPursuitPerk(); break;
            case PerkRegistry.BehaviourGuardD18: result = new DeathChoreographyPerk(); break;
            case PerkRegistry.BehaviourGuardD19: result = new OpeningMovePerk(); break;
            case PerkRegistry.BehaviourGuardD20: result = new WeakLinkPerk(); break;
            case PerkRegistry.BehaviourGuardD21: result = new DirectionShiftPerk(); break;
            case PerkRegistry.BehaviourGuardD27: result = new NarrowPassPerk(); break;
            case PerkRegistry.BehaviourGuardD29: result = new FrictionPerk(); break;
            case PerkRegistry.BehaviourGuardP11: result = new FirstImpressionPerk(); break;
            case PerkRegistry.BehaviourGuardP12: result = new LastDefensePerk(); break;
            case PerkRegistry.BehaviourGuardP13: result = new PatientSteelPerk(); break;
            case PerkRegistry.BehaviourGuardP19: result = new TrackerPerk(); break;
            case PerkRegistry.BehaviourGuardP20: result = new GlassShardPerk(); break;
            case PerkRegistry.BehaviourGuardP21: result = new LastLightPerk(); break;
            case PerkRegistry.BehaviourGuardP22: result = new SteelRolePerk(GuardSteel.Role.Gain); break;
            case PerkRegistry.BehaviourGuardP23: result = new SteelRolePerk(GuardSteel.Role.Ring); break;
            case PerkRegistry.BehaviourGuardP24: result = new SteelRolePerk(GuardSteel.Role.Resist); break;
            case PerkRegistry.BehaviourGuardP25: result = new SteelRolePerk(GuardSteel.Role.Distinct); break;
            case PerkRegistry.BehaviourGuardP26: result = new SteelRolePerk(GuardSteel.Role.Wave); break;
            case PerkRegistry.BehaviourGuardP27: result = new SparkTrailPerk(); break;
            case PerkRegistry.BehaviourGuardH12: result = new SafeStepPerk(); break;
            case PerkRegistry.BehaviourGuardH13: result = new MercyPerk(); break;
            case PerkRegistry.BehaviourGuardH19: result = new CleanBreathPerk(); break;
            case PerkRegistry.BehaviourGuardH20: result = new EyeOfTruthPerk(); break;
            case PerkRegistry.BehaviourGuardH21: result = new PureBloodPerk(); break;
            case PerkRegistry.BehaviourGuardH22: result = new WillRolePerk(GuardWill.Role.Gain); break;
            case PerkRegistry.BehaviourGuardH23: result = new WillRolePerk(GuardWill.Role.Resist); break;
            case PerkRegistry.BehaviourGuardH24: result = new WillRolePerk(GuardWill.Role.LowHealth); break;
            case PerkRegistry.BehaviourGuardH25: result = new UnbowedPerk(); break;
            case PerkRegistry.BehaviourGuardH26: result = new WillRolePerk(GuardWill.Role.Resolve); break;
            case PerkRegistry.BehaviourGuardH27: result = new RiseUpPerk(); break;
            case PerkRegistry.BehaviourGuardH28: result = new LastHopePerk(); break;
            case PerkRegistry.BehaviourGuardH29: result = new UnbreakablePerk(); break;
            default: result = CreateGuardSpec(key); break;
        }
    }

    /// <summary>Dalga 2 uzmanlasma perk'leri: her perk kendi dalinin ortak servisinde bir rol acar (GuardPerks.<Dal>.cs).</summary>
    private static PerkBehaviour CreateGuardSpec(string key)
    {
        switch (key)
        {
            case PerkRegistry.BehaviourGuardD06: return new GhostRolePerk(GuardGhost.Role.Decoy);
            case PerkRegistry.BehaviourGuardD07: return new GhostRolePerk(GuardGhost.Role.Lure);
            case PerkRegistry.BehaviourGuardD08: return new GhostRolePerk(GuardGhost.Role.Swap);
            case PerkRegistry.BehaviourGuardD09: return new GhostRolePerk(GuardGhost.Role.Shatter);
            case PerkRegistry.BehaviourGuardD10: return new GhostRolePerk(GuardGhost.Role.Dance);
            case PerkRegistry.BehaviourGuardD22: return new RiftRolePerk(GuardRift.Role.Trail);
            case PerkRegistry.BehaviourGuardD23: return new RiftRolePerk(GuardRift.Role.Slow);
            case PerkRegistry.BehaviourGuardD24: return new RiftRolePerk(GuardRift.Role.Node);
            case PerkRegistry.BehaviourGuardD25: return new RiftRolePerk(GuardRift.Role.Break);
            case PerkRegistry.BehaviourGuardD26: return new RiftRolePerk(GuardRift.Role.Collapse);
            case PerkRegistry.BehaviourGuardP06: return new DuelRolePerk(GuardDuel.Role.Opening);
            case PerkRegistry.BehaviourGuardP07: return new DuelRolePerk(GuardDuel.Role.Read);
            case PerkRegistry.BehaviourGuardP08: return new DuelRolePerk(GuardDuel.Role.Seal);
            case PerkRegistry.BehaviourGuardP09: return new DuelRolePerk(GuardDuel.Role.Verdict);
            case PerkRegistry.BehaviourGuardP10: return new DuelRolePerk(GuardDuel.Role.Mastery);
            case PerkRegistry.BehaviourGuardP14: return new MirrorRolePerk(GuardMirror.Role.Store);
            case PerkRegistry.BehaviourGuardP15: return new MirrorRolePerk(GuardMirror.Role.Release);
            case PerkRegistry.BehaviourGuardP16: return new MirrorRolePerk(GuardMirror.Role.Prism);
            case PerkRegistry.BehaviourGuardP17: return new MirrorRolePerk(GuardMirror.Role.Intercept);
            case PerkRegistry.BehaviourGuardP18: return new MirrorRolePerk(GuardMirror.Role.Crown);
            case PerkRegistry.BehaviourGuardH06: return new SanctuaryRolePerk(GuardSanctuary.Role.Zone);
            case PerkRegistry.BehaviourGuardH07: return new SanctuaryRolePerk(GuardSanctuary.Role.Aegis);
            case PerkRegistry.BehaviourGuardH08: return new SanctuaryRolePerk(GuardSanctuary.Role.Fortify);
            case PerkRegistry.BehaviourGuardH09: return new SanctuaryRolePerk(GuardSanctuary.Role.Ward);
            case PerkRegistry.BehaviourGuardH10: return new SanctuaryRolePerk(GuardSanctuary.Role.Bastion);
            case PerkRegistry.BehaviourGuardH14: return new PurifierRolePerk(GuardPurifier.Role.Cleanse);
            case PerkRegistry.BehaviourGuardH15: return new PurifierRolePerk(GuardPurifier.Role.Cut);
            case PerkRegistry.BehaviourGuardH16: return new PurifierRolePerk(GuardPurifier.Role.Pure);
            case PerkRegistry.BehaviourGuardH17: return new PurifierRolePerk(GuardPurifier.Role.Ground);
            case PerkRegistry.BehaviourGuardH18: return new PurifierRolePerk(GuardPurifier.Role.Flame);
            default: return null;
        }
    }
}

/// <summary>Guard davranislarinin ortak Unity yardimcilari.</summary>
public static class GuardUtil
{
    private static readonly List<EnemyBase> scratch = new List<EnemyBase>();

    public static bool IsReal(EnemyBase e) { return e != null && !e.IsDying && ThreatBridge.QualityOf(e) != ThreatQuality.None; }

    public static EnemyBase FindEnemy(int enemyId)
    {
        if (enemyId == 0) return null;
        IReadOnlyList<EnemyBase> list = EnemyBase.ActiveEnemies;
        if (list == null) return null;
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null && ThreatBridge.EntityId(list[i]) == enemyId) return list[i];
        return null;
    }

    public static EnemyBase EnemyOf(CombatFact f)
    {
        EnemyBase e = f.subject as EnemyBase;
        return e != null ? e : FindEnemy(f.enemyId);
    }

    /// <summary>Tehdidin sahibi dusman (kayit silindiyse null).</summary>
    public static EnemyBase OwnerOf(int threatId)
    {
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        return r != null ? FindEnemy(r.info.ownerId) : null;
    }

    /// <summary>
    /// Ortak gecici listeyi bosaltir: oda/sahne degisiminde (PerkHooks.RoomStarted) ve perk kumesi degisince cagrilir;
    /// boylece statik liste bosaltilan odanin yok edilmis dusmanlarini tutmaz (inceleme 3, madde 12).
    /// </summary>
    public static void ClearScratch() { scratch.Clear(); }

    /// <summary>Merkez cevresindeki gercek canli dusmanlar (liste her cagrida yeniden doldurulur; kopyalayip saklama).</summary>
    public static List<EnemyBase> Gather(Vector2 center, float radius)
    {
        scratch.Clear();
        IReadOnlyList<EnemyBase> list = EnemyBase.ActiveEnemies;
        if (list == null) return scratch;
        float r2 = radius * radius;
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (!IsReal(e)) continue;
            if (((Vector2)e.transform.position - center).sqrMagnitude <= r2) scratch.Add(e);
        }
        return scratch;
    }

    /// <summary>Oyuncunun guncel saldirisinin gercek, hasarli dogrudan isabeti (birincil).</summary>
    public static bool IsPlayerRealHit(PerkContext ctx, CombatFact f)
    {
        return f.kind == CombatFactKind.HitLanded && f.IsPrimary && f.quality != ThreatQuality.None && f.magnitude > 0f
            && ctx != null && ctx.Combat != null && f.rootId != 0 && f.rootId == ctx.Combat.CurrentAttackRoot;
    }

    /// <summary>Ikincil denge baskisi (azami dengenin orani). Ikincil hasar kirilma olgusu uretmez, dengeyi tabana indiremez.</summary>
    public static void SecondaryBalance(EnemyBase e, float fraction01, GameObject source, float healthDamage = 0f)
    {
        if (e == null || e.IsDying) return;
        EnemyDefenseController d = e.Defense;
        float max = d != null ? d.MaxStability : 0f;
        float balance = max > 0f ? max * Mathf.Clamp01(fraction01) : 0f;
        if (balance <= 0f && healthDamage <= 0f) return;
        e.TakeSecondaryDamage(Mathf.Max(0f, healthDamage), balance, source);
    }

    /// <summary>Gelecek karari kisa erteler (taahhut edilmis hamleye dokunmaz). Karar motoru olmayan dusmanda etkisiz.</summary>
    public static bool Hesitate(EnemyBase e, float seconds)
    {
        EnemyBrain b = e as EnemyBrain;
        return b != null && b.TryHesitate(seconds);
    }

    public static void Popup(Vector3 at, string text, Color color, float size = 5.5f)
    {
        if (DamagePopupManager.Instance != null)
            DamagePopupManager.Instance.CreateText(at + Vector3.up * 1.3f, text, color, size);
    }

    public static Vector2 AimOf(PerkContext ctx)
    {
        if (ctx == null || ctx.Controller == null) return Vector2.right;
        Vector2 a = ctx.Controller.ReadAimDirection();
        return a.sqrMagnitude > 0.0001f ? a.normalized : Vector2.right;
    }
}

/// <summary>
/// Oda basina perk iyilestirme butcesi (P12, H13, H28 ortak). Saldiri basina tek iyilesme (ayni kokten ikinci kez yok).
/// </summary>
public static class GuardHeal
{
    private static readonly HealBudget budget = new HealBudget { capacity01 = PerkRegistry.GuardHealBudget01 };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { budget.Reset(); }

    public static void ResetRoom() { budget.Reset(); }

    /// <summary>Azami canin "fraction01" orani kadar iyilestirir (butceden). Verildiyse true.</summary>
    public static bool TryHeal(PerkContext ctx, long rootId, float fraction01, string label)
    {
        if (ctx == null || ctx.Combat == null || ctx.Combat.IsDead) return false;
        if (rootId != 0 && !CombatCore.Facts.TryConsume(rootId, "guardHeal")) return false;
        float g = budget.Grant(fraction01);
        if (g <= 0f) return false;
        ctx.Combat.Heal(g * ctx.Combat.MaxHealth);
        if (ctx.Player != null && !string.IsNullOrEmpty(label))
            GuardUtil.Popup(ctx.Player.transform.position, label, new Color(0.55f, 1f, 0.6f), 5.5f);
        return true;
    }
}

/// <summary>
/// Calisma aninda kurulan basit isaret halkasi (yeni asset yok; EnemyStateFeedback ile ayni yontem: LineRenderer +
/// Sprites/Default). Hedefe bagli ya da dunyada sabit; sure dolunca kendini yok eder.
/// </summary>
public sealed class GuardMarker : MonoBehaviour
{
    private LineRenderer line;
    private Material material;
    private float until;
    private float born;
    private float radius;
    private Color color;
    private bool fade;

    private static GuardMarker Build(Transform parent, Vector3 worldPos, string slot, Color c, float seconds, float r, float height, bool fadeOut)
    {
        GameObject go = new GameObject("GuardMarker_" + slot);
        if (parent != null)
        {
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
        }
        else go.transform.position = worldPos;
        GuardMarker m = go.AddComponent<GuardMarker>();
        m.Setup(c, seconds, r, fadeOut);
        return m;
    }

    /// <summary>Hedefin uzerinde halka (ayni yuvada varsa yenilenir).</summary>
    public static void Show(Component target, string slot, Color c, float seconds, float r = 0.28f, float height = 1.55f)
    {
        if (target == null) return;
        Transform t = target.transform.Find("GuardMarker_" + slot);
        GuardMarker m = t != null ? t.GetComponent<GuardMarker>() : null;
        if (m != null) { m.Setup(c, seconds, r, false); return; }
        Build(target.transform, Vector3.zero, slot, c, seconds, r, height, false);
    }

    public static void Hide(Component target, string slot)
    {
        if (target == null) return;
        Transform t = target.transform.Find("GuardMarker_" + slot);
        if (t != null) Destroy(t.gameObject);
    }

    /// <summary>Dunyada sabit, sonen halka (art iz, kirilma alani).</summary>
    public static void Flash(Vector2 at, Color c, float seconds, float r)
    {
        Build(null, at, "flash", c, seconds, r, 0f, true);
    }

    private void Setup(Color c, float seconds, float r, bool fadeOut)
    {
        color = c;
        radius = Mathf.Max(0.05f, r);
        born = Time.time;
        until = Time.time + Mathf.Max(0.05f, seconds);
        fade = fadeOut;
        if (line == null)
        {
            line = gameObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = 24;
            line.widthMultiplier = 0.05f;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.alignment = LineAlignment.TransformZ;
            line.sortingLayerName = WorldSortingUtility.ResolveLayerName(WorldSortingLayers.WorldUI);
            line.sortingOrder = 101;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                material = new Material(shader);
                line.material = material;
            }
        }
        for (int i = 0; i < line.positionCount; i++)
        {
            float a = i * Mathf.PI * 2f / line.positionCount;
            line.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
        }
        ApplyColor(1f);
    }

    private void ApplyColor(float alpha)
    {
        if (line == null) return;
        Color c = new Color(color.r, color.g, color.b, color.a * alpha);
        line.startColor = c;
        line.endColor = c;
    }

    private void Update()
    {
        float now = Time.time;
        if (now >= until) { Destroy(gameObject); return; }
        if (fade) ApplyColor(Mathf.Clamp01((until - now) / Mathf.Max(0.01f, until - born)));
        else ApplyColor(0.75f + 0.25f * Mathf.Sin(now * 9f));
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
    }
}

/// <summary>
/// Celik enerjisi kaynagi (P22-P26 ortak). Her Celik perk'i bir rol acar; kaynak ilk rolle kurulur, son rol kapaninca
/// (respec, olum, sahne) sifirlanir ve arayuz verisinden cikar. Olgular kok basina bir kez islenir.
/// </summary>
public static class GuardSteel
{
    public enum Role { Gain = 0, Ring = 1, Resist = 2, Distinct = 3, Wave = 4 }

    public static readonly SteelEnergy Energy = new SteelEnergy();
    private static readonly int[] roles = new int[5];
    private static readonly PerkResourceMeter meter = new PerkResourceMeter { perkId = "P22", name = "Çelik enerjisi", color = TempoUITheme.Cyan };
    private static float lastTick = -1f;
    private static readonly HashSet<int> resistedThreats = new HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        for (int i = 0; i < roles.Length; i++) roles[i] = 0;
        Energy.Reset();
        resistedThreats.Clear();
        lastTick = -1f;
    }

    public static bool Has(Role r) { return roles[(int)r] > 0; }

    public static void Acquire(Role r)
    {
        roles[(int)r]++;
        if (!PerkHooks.ResourceMeters.Contains(meter)) PerkHooks.ResourceMeters.Add(meter);
    }

    public static void Release(Role r)
    {
        roles[(int)r] = Mathf.Max(0, roles[(int)r] - 1);
        for (int i = 0; i < roles.Length; i++) if (roles[i] > 0) return;
        Energy.Reset();
        resistedThreats.Clear();
        PerkHooks.ResourceMeters.Remove(meter);
    }

    public static void RoomStarted()
    {
        Energy.Reset();
        resistedThreats.Clear();
        meter.fill01 = 0f;
    }

    public static void Tick(float now, float dt)
    {
        if (now == lastTick) return;
        lastTick = now;
        Energy.Tick(now, dt);
        meter.fill01 = Energy.Pool.Fill01;
        meter.highlighted = Has(Role.Wave) && Energy.WaveReady(now);
    }

    /// <summary>Carpisma olgusu (birincil, gercek tehdit): enerji, halka ya da sok dalgasi. Kok basina bir kez.</summary>
    public static void OnFact(PerkContext ctx, CombatFact f)
    {
        if (!f.IsPrimary || f.quality == ThreatQuality.None || !GuardMath.IsClashKind(f.kind)) return;
        if (!CombatCore.Facts.TryConsume(f.rootId, "steelEnergy")) return;
        float now = f.time;
        ThreatRecord r = CombatCore.Threats.Get(f.threatId);
        float power = r != null && r.info.clashPower > 0f ? r.info.clashPower : 1f;
        string attackKey = r != null ? r.info.attackKey : null;
        EnemyBase enemy = GuardUtil.EnemyOf(f);
        ClashBand band = GuardMath.BandOf(f.kind);
        GameObject player = ctx != null ? ctx.Player : null;

        // P26: tam enerjide gercek ustun carpisma -> sok dalgasi (bu carpisma enerji kazandirmaz).
        if (Has(Role.Wave) && Energy.TryDischargeWave(band, now))
        {
            ShockWave(player, enemy, power, r != null ? r.damage : 0f);
            return;
        }

        bool wasFull = Energy.Pool.IsFull;
        if (Has(Role.Gain))
            Energy.OnClash(band, power, DistinctRecent.KeyFor(f.enemyId, attackKey, GuardMath.IsBossClass(f.quality)), Has(Role.Distinct), now);
        if (!wasFull && Energy.Pool.IsFull && player != null && Has(Role.Wave))
            GuardUtil.Popup(player.transform.position, "ÇELİK DOLU", TempoUITheme.Cyan, 5f);

        // P23: biriken enerjiyle (en az esik) ustun/dengeli carpismada alan denge baskisi.
        if (Has(Role.Ring) && band >= ClashBand.Even && Energy.TrySpendRing(now))
            Ring(player, enemy);
    }

    /// <summary>P24: gercek isabetin sendelemesini/hareket kilidini enerjiyle onler (can hasari degil). Saldiri basina bir kez.</summary>
    // V3 P9: ayni cezanin (kok) direnci icin enerji bir kez harcanir.
    private static readonly HashSet<long> punishRoots = new HashSet<long>();

    /// <summary>
    /// V3 P9 P24 Direnen Kilic: kaybedilen / ezici Clash'in zorunlu kilidine enerji harcayarak sinirli direnc (kilit ve can
    /// hasari silinmez; tavan maxPunishResist01). Ayni ceza icin bir harcama.
    /// </summary>
    public static float PunishResist(PunishSource source, long rootId)
    {
        if (!Has(Role.Resist)) return 0f;
        if (source != PunishSource.ClashLost && source != PunishSource.ClashCrushed) return 0f;
        if (rootId != 0 && punishRoots.Contains(rootId)) return PerkRegistry.P24PunishResist;
        if (!Energy.TrySpendResist(CombatCore.Now)) return 0f;
        if (punishRoots.Count > 64) punishRoots.Clear();
        if (rootId != 0) punishRoots.Add(rootId);
        return PerkRegistry.P24PunishResist;
    }

    public static void TryResist(PerkContext ctx, ref PerkControlInfo info)
    {
        if (!Has(Role.Resist) || info.prevented || info.threatId == 0) return;
        if (resistedThreats.Contains(info.threatId)) return;
        if (!Energy.TrySpendResist(CombatCore.Now)) return;
        if (resistedThreats.Count > 64) resistedThreats.Clear();
        resistedThreats.Add(info.threatId);
        info.prevented = true;
        if (ctx != null && ctx.Player != null) GuardUtil.Popup(ctx.Player.transform.position, "DİRENEN KILIÇ", TempoUITheme.Cyan, 5f);
    }

    private static void Ring(GameObject player, EnemyBase clashed)
    {
        Vector2 center = player != null ? (Vector2)player.transform.position : (clashed != null ? (Vector2)clashed.transform.position : Vector2.zero);
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(center, PerkRegistry.P23Radius));
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            GuardUtil.SecondaryBalance(e, PerkRegistry.P23Balance01, player);
            // Kucuk dusman kisa tereddut eder; agir/boss yalniz denge baskisi alir.
            if (!GuardMath.IsHeavyTarget(ThreatBridge.QualityOf(e))) GuardUtil.Hesitate(e, PerkRegistry.P23Hesitate);
        }
        BladeClashSpark.SpawnEcho(center, PerkRegistry.P23Radius);
        if (player != null) GuardUtil.Popup(player.transform.position, "KIRILAN ÇEMBER", TempoUITheme.Cyan, 5.5f);
    }

    private static void ShockWave(GameObject player, EnemyBase clashed, float power, float attackDamage)
    {
        Vector2 center = player != null ? (Vector2)player.transform.position : (clashed != null ? (Vector2)clashed.transform.position : Vector2.zero);
        float fraction = SteelEnergy.WaveBalanceFraction(power, PerkRegistry.P26BalanceBase01, PerkRegistry.P26BalancePerPower01, PerkRegistry.P26BalanceCap01);
        float damage = Mathf.Min(PerkRegistry.P26DamageCap, PerkRegistry.P26DamageBase + Mathf.Max(0f, attackDamage));
        List<EnemyBase> list = new List<EnemyBase>(GuardUtil.Gather(center, PerkRegistry.P26Radius));
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            ThreatQuality q = ThreatBridge.QualityOf(e);
            // Boss: yalniz denge hasari (kilit yok, can hasari yok); digerleri can + denge, kucukler kisa tereddut.
            GuardUtil.SecondaryBalance(e, fraction, player, GuardMath.IsBossClass(q) ? 0f : damage);
            if (!GuardMath.IsHeavyTarget(q)) GuardUtil.Hesitate(e, PerkRegistry.P26Hesitate);
        }
        BladeClashSpark.SpawnEcho(center, PerkRegistry.P26Radius);
        if (player != null) GuardUtil.Popup(player.transform.position, "ÇELİĞİN İSYANI!", TempoUITheme.Violet, 7.5f);
    }
}

/// <summary>Bir Celik rolunu acan ince davranis (P22 kazanc, P23 halka, P24 direnc, P25 farkli rakip, P26 sok dalgasi).</summary>
public sealed class SteelRolePerk : PerkBehaviour
{
    private readonly GuardSteel.Role role;
    public SteelRolePerk(GuardSteel.Role role) { this.role = role; }

    protected override void OnEnable() { GuardSteel.Acquire(role); }
    protected override void OnDisable() { GuardSteel.Release(role); }
    public override void Tick(float now, float dt) { GuardSteel.Tick(now, dt); }
    public override void OnFact(CombatFact fact) { GuardSteel.OnFact(Ctx, fact); }
    public override void OnRoomStarted() { GuardSteel.RoomStarted(); }

    public override void ModifyControl(ref PerkControlInfo info)
    {
        if (role == GuardSteel.Role.Resist) GuardSteel.TryResist(Ctx, ref info);
    }

    public override float PunishResist01(PunishSource source, long rootId)
    {
        return role == GuardSteel.Role.Resist ? GuardSteel.PunishResist(source, rootId) : 0f;
    }
}

/// <summary>
/// Irade kaynagi (H22-H24, H26 ortak). Kazanc yalniz gercek agir/alan saldirisina basarili savunmadan (kacinma, Parry,
/// carpisma, Kanli Kabul); ayni saldiri tekrar sayilmaz, hasar almak doldurmaz.
/// </summary>
public static class GuardWill
{
    public enum Role { Gain = 0, Resist = 1, LowHealth = 2, Resolve = 3 }

    public static readonly WillPool Will = new WillPool();
    private static readonly int[] roles = new int[4];
    private static readonly PerkResourceMeter meter = new PerkResourceMeter { perkId = "H22", name = "İrade", color = TempoUITheme.Hex(0xE8C26A) };
    private static readonly HashSet<int> resistedThreats = new HashSet<int>();
    private static float lastTick = -1f;
    private static float counterUntil = float.NegativeInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        for (int i = 0; i < roles.Length; i++) roles[i] = 0;
        Will.Reset();
        resistedThreats.Clear();
        lastTick = -1f;
        counterUntil = float.NegativeInfinity;
    }

    public static bool Has(Role r) { return roles[(int)r] > 0; }

    public static void Acquire(Role r)
    {
        roles[(int)r]++;
        if (!PerkHooks.ResourceMeters.Contains(meter)) PerkHooks.ResourceMeters.Add(meter);
    }

    public static void Release(Role r)
    {
        roles[(int)r] = Mathf.Max(0, roles[(int)r] - 1);
        for (int i = 0; i < roles.Length; i++) if (roles[i] > 0) return;
        Will.Reset();
        resistedThreats.Clear();
        counterUntil = float.NegativeInfinity;
        PerkHooks.ResourceMeters.Remove(meter);
    }

    public static void RoomStarted()
    {
        Will.Reset();
        resistedThreats.Clear();
        counterUntil = float.NegativeInfinity;
        meter.fill01 = 0f;
        meter.highlighted = false;
    }

    public static void Tick(float now, float dt)
    {
        if (now == lastTick) return;
        lastTick = now;
        Will.Tick(now, dt);
        bool resolve = Will.ResolveActive(now);
        meter.fill01 = resolve ? Will.ResolveRemaining(now) / Mathf.Max(0.01f, Will.resolveSeconds) : Will.Pool.Fill01;
        meter.highlighted = resolve;
    }

    /// <summary>Bir olgu gercek agir/alan tehdidine basarili savunma mi (kayit hala varsa).</summary>
    public static bool IsHeavyAnswer(CombatFact f, out ThreatRecord r)
    {
        r = null;
        if (!f.IsPrimary || f.threatId == 0 || f.quality == ThreatQuality.None || !GuardMath.IsDefenseAnswer(f.kind)) return false;
        r = CombatCore.Threats.Get(f.threatId);
        return r != null && GuardMath.IsHeavyThreat(r.info.weight, r.info.quality);
    }

    public static void OnFact(PerkContext ctx, CombatFact f)
    {
        float now = f.time;
        bool lowHealth = ctx != null && ctx.Combat != null && ctx.Health01 <= PerkRegistry.H24LowHealth01;

        // Basarili savunma (her tur): kararlilik karsiligi penceresi; dusuk canda Irade azalmasi durur (H24).
        if (f.IsPrimary && f.quality != ThreatQuality.None && GuardMath.IsDefenseAnswer(f.kind)
            && CombatCore.Facts.TryConsume(f.rootId, "willAnswer"))
        {
            counterUntil = now + PerkRegistry.H26CounterWindow;
            if (Has(Role.LowHealth) && lowHealth) Will.Freeze(now);
        }

        ThreatRecord r;
        if (IsHeavyAnswer(f, out r) && CombatCore.Facts.TryConsume(f.rootId, "will"))
        {
            GameObject player = ctx != null ? ctx.Player : null;
            // H26: Irade zaten tamken sonraki agir savunma kararlilik halini baslatir.
            if (Has(Role.Resolve) && Will.TryStartResolve(now))
            {
                if (player != null) GuardUtil.Popup(player.transform.position, "ÖLÜMLÜNÜN ZAFERİ", TempoUITheme.Hex(0xE8C26A), 7f);
                return;
            }
            if (Has(Role.Gain) && Will.OnHeavyDefense(GuardMath.AttackKey(r.info.ownerId, r.info.attackKey), now) > 0f && player != null)
                GuardUtil.Popup(player.transform.position, "+İRADE", TempoUITheme.Hex(0xE8C26A), 4.5f);
            return;
        }

        // H24: dusuk canda dogrudan gercek isabet.
        if (Has(Role.LowHealth) && lowHealth && GuardUtil.IsPlayerRealHit(ctx, f)) Will.OnLowHealthHit(now);
    }

    public static void ModifyControl(PerkContext ctx, Role role, ref PerkControlInfo info)
    {
        float now = CombatCore.Now;
        if (info.prevented || !info.heavy || info.threatId == 0) return;
        if (role == Role.Resist && !Will.ResolveActive(now) && !resistedThreats.Contains(info.threatId) && Will.TrySpendResist(now))
        {
            if (resistedThreats.Count > 64) resistedThreats.Clear();
            resistedThreats.Add(info.threatId);
            info.prevented = true;
            if (ctx != null && ctx.Player != null) GuardUtil.Popup(ctx.Player.transform.position, "KARARLILIK", TempoUITheme.Hex(0xE8C26A), 5f);
            // Gizli sinerji (Hazne + Azim, Sakli Irade): Irade harcandi, bu darbenin Tempo kaybi hafifleyebilir.
            HiddenSynergyRuntime.NotifyWillSpent(ctx, info.threatId);
            return;
        }
        // H26: kararlilik halinde agir kontrol kisalir (tam bagisiklik yok; kanca alt siniri kisa sarsilmayi korur).
        if (role == Role.Resolve && Will.ResolveActive(now))
        {
            info.duration *= PerkRegistry.H26ControlFactor;
            info.knockback *= PerkRegistry.H26ControlFactor;
        }
    }

    private static readonly HashSet<long> punishRoots = new HashSet<long>();

    /// <summary>
    /// V3 P9 cezalandirma kilidi direnci (Ek A "tanimli kontrol istisnasi var, tum kilit/hasar silinmez"): H23 agir cezada
    /// Irade harcar (ayni ceza bir kez), H26 kararlilik halinde her cezada. Tavan ApplyPunish'te.
    /// </summary>
    public static float PunishResist(Role role, PunishSource source, long rootId)
    {
        float now = CombatCore.Now;
        if (role == Role.Resolve && Will.ResolveActive(now)) return PerkRegistry.H26PunishResist;
        if (role != Role.Resist || !PunishResistMath.IsHeavy(source)) return 0f;
        if (rootId != 0 && punishRoots.Contains(rootId)) return PerkRegistry.H23PunishResist;
        if (Will.ResolveActive(now) || !Will.TrySpendResist(now)) return 0f;
        if (punishRoots.Count > 64) punishRoots.Clear();
        if (rootId != 0) punishRoots.Add(rootId);
        return PerkRegistry.H23PunishResist;
    }

    /// <summary>H26: kararlilik halinde basarili savunmadan sonraki ilk dogrudan isabet yuksek denge hasari verir.</summary>
    public static void ModifyHit(ref PerkHitInfo info)
    {
        float now = CombatCore.Now;
        if (!Will.ResolveActive(now) || now > counterUntil || !info.firstHitOnTarget) return;
        info.stabilityMult *= PerkRegistry.H26CounterBalance;
        counterUntil = float.NegativeInfinity;
    }
}

/// <summary>Bir Irade rolunu acan ince davranis (H22 kazanc, H23 direnc, H24 dusuk can, H26 kararlilik).</summary>
public sealed class WillRolePerk : PerkBehaviour
{
    private readonly GuardWill.Role role;
    public WillRolePerk(GuardWill.Role role) { this.role = role; }

    protected override void OnEnable() { GuardWill.Acquire(role); }
    protected override void OnDisable() { GuardWill.Release(role); }
    public override void Tick(float now, float dt) { GuardWill.Tick(now, dt); }
    public override void OnFact(CombatFact fact) { GuardWill.OnFact(Ctx, fact); }
    public override void OnRoomStarted() { GuardWill.RoomStarted(); }
    public override void ModifyControl(ref PerkControlInfo info) { GuardWill.ModifyControl(Ctx, role, ref info); }
    public override float PunishResist01(PunishSource source, long rootId) { return GuardWill.PunishResist(role, source, rootId); }

    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (role == GuardWill.Role.Resolve) GuardWill.ModifyHit(ref info);
    }
}

/// <summary>
/// Konumsal aciklik defteri (D14 kurar; D16/D18 ve ileride Duellocu tarzi perk'ler okur). Aciklik kullanimi kokune
/// kaynak turu yazilir (arka gecis / Parry-carpisma / gard kirma).
/// </summary>
public static class GuardOpenings
{
    public static readonly OpeningBook Book = new OpeningBook
    {
        duration = PerkRegistry.D14Duration, perEnemyCooldown = PerkRegistry.D14PerEnemyCooldown,
    };
    private static readonly Dictionary<long, OpeningSource> sourceByRoot = new Dictionary<long, OpeningSource>();
    private static readonly Queue<long> order = new Queue<long>();

    public static readonly Color MarkerColor = TempoUITheme.Violet;
    public const string MarkerSlot = "opening";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Reset(); }

    public static void Reset()
    {
        Book.Reset();
        sourceByRoot.Clear();
        order.Clear();
    }

    public static void NoteSource(long root, OpeningSource s)
    {
        if (root == 0) return;
        if (!sourceByRoot.ContainsKey(root)) order.Enqueue(root);
        sourceByRoot[root] = s;
        while (order.Count > 64) sourceByRoot.Remove(order.Dequeue());
    }

    /// <summary>OpeningUsed olgusunun kaynagi; bilinmiyorsa (olgu ureticisinin Parry/carpisma acikligi) ParryOrClash.</summary>
    public static OpeningSource SourceOf(long root)
    {
        OpeningSource s;
        return sourceByRoot.TryGetValue(root, out s) ? s : OpeningSource.ParryOrClash;
    }
}
