using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Muhurdar armaganlarinin davranis tabani: perk kancalarina (PerkHooks) ek davranis olarak baglanir; perk agacina
/// dokunmaz. Veins = acik damar sayisi (0 Siradan .. 3 Efsane). Hasarlar oyuncunun temel vurusuna (silah hasari) gore.
/// Dusmana verilen her ek hasar Hurt'ten gecer; yolu (birincil / ikincil) etkinin kimligi belirler (EffectDamagePolicy,
/// kaynak kod incelemesi K08). Savurus kancasi (OnSwing, ComboStep, LastSwing) hazirlikta degil taahhutte calisir (K04).
/// </summary>
public abstract class SealBoonBehaviour : PerkBehaviour
{
    public BoonId Boon { get; private set; }
    public int Veins { get; private set; }
    protected bool V(int n) => Veins >= n;

    /// <summary>Asili An suruyor (Onsezi penceresi eki okur).</summary>
    public static bool HangingNow { get; internal set; }
    /// <summary>Kosu basina bir kez olan haklar (Geri Sarma'nin olumcul darbesi).</summary>
    internal static bool LethalRewindUsed;

    private static readonly Dictionary<BoonId, int> fired = new Dictionary<BoonId, int>();
    /// <summary>Test ve olcum: armaganin bu oturumda kac kez is gordugu.</summary>
    public static int Fired(BoonId id) => fired.TryGetValue(id, out int n) ? n : 0;
    protected void Mark() => fired[Boon] = Fired(Boon) + 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        fired.Clear();
        HangingNow = false;
        LethalRewindUsed = false;
    }

    internal static void ResetRunFlags()
    {
        HangingNow = false;
        LethalRewindUsed = false;
        BoonKumTasmasi.ResetRun();
        BoonKoroKalkani.ResetRun();
    }

    public static SealBoonBehaviour Create(BoonId id, BoonRarity r)
    {
        SealBoonBehaviour b;
        switch (id)
        {
            case BoonId.AsiliAn: b = new BoonAsiliAn(); break;
            case BoonId.GeriSarma: b = new BoonGeriSarma(); break;
            case BoonId.ErkenCan: b = new BoonErkenCan(); break;
            case BoonId.KumTasmasi: b = new BoonKumTasmasi(); break;
            case BoonId.AgirAgiz: b = new BoonAgirAgiz(); break;
            case BoonId.OrsDonusu: b = new BoonOrsDonusu(); break;
            case BoonId.Kivilcim: b = new BoonKivilcim(); break;
            case BoonId.SertAdim: b = new BoonSertAdim(); break;
            case BoonId.GecikmisSes: b = new BoonGecikmisSes(); break;
            case BoonId.IkinciGolge: b = new BoonIkinciGolge(); break;
            case BoonId.KoroKalkani: b = new BoonKoroKalkani(); break;
            case BoonId.SonSoz: b = new BoonSonSoz(); break;
            case BoonId.Agirlasma: b = new BoonAgirlasma(); break;
            case BoonId.KuyuAgzi: b = new BoonKuyuAgzi(); break;
            case BoonId.Kutle: b = new BoonKutle(); break;
            case BoonId.Ufuk: b = new BoonUfuk(); break;
            case BoonId.Dun: b = new BoonDun(); break;
            case BoonId.AgirKuyu: b = new BoonAgirKuyu(); break;
            default: return null;
        }
        b.Boon = id;
        b.Veins = (int)r;
        b.PerkId = "muhur:" + id;
        return b;
    }

    // ── oyuncu ──

    /// <summary>Hazirlikta alinan savurus kaydi: tusa basilan an ve o andaki saldiri bilgisi.</summary>
    private struct SwingMark { public PlayerAttackFeedbackData data; public float at; }

    private PlayerCombat subscribed;
    private SwingCommit<SwingMark> swingGate;
    /// <summary>Son TAAHHUT edilen savurusun kombo adimi (hazirlikta iptal edilen savurus yazmaz).</summary>
    protected int ComboStep { get; private set; } = -1;
    /// <summary>Son taahhut edilen savurusa basilan an (pencereler basisa gore olculur; iptal edilen savurus yazmaz).</summary>
    protected float LastSwingAt { get; private set; } = -10f;
    protected PlayerAttackFeedbackData LastSwing { get; private set; }

    protected override void OnEnable()
    {
        subscribed = Ctx != null ? Ctx.Combat : null;
        swingGate.Clear();
        if (subscribed != null) subscribed.OnAttackStarted += Swing;
        Enabled();
    }

    protected override void OnDisable()
    {
        if (subscribed != null) subscribed.OnAttackStarted -= Swing;
        subscribed = null;
        swingGate.Clear();
        Disabled();
    }

    /// <summary>Oda degisti: onceki odada hazirlikta kalan savurus kaydi tasinmaz (kokler tekil; bu yalniz temizliktir).</summary>
    public override void OnRoomStarted() => swingGate.Clear();

    /// <summary>
    /// PlayerCombat.OnAttackStarted HAZIRLIK aninda gelir; saldiri taahhutten once Dash/Parry ile iptal edilebilir. Burada
    /// yalniz kayit alinir; kombo adimi, savurus ani ve OnSwing ayni kokte AttackStarted olgusu gelince (taahhut) islenir,
    /// AttackCancelled gelirse hic islenmez (K04; Onsezi'deki OnPlayerSwing / CommitSwing ile ayni kalip). Taahhutlu adimda
    /// olgu ayni cagrida gelir.
    /// </summary>
    private void Swing(PlayerAttackFeedbackData d)
    {
        var mark = new SwingMark { data = d, at = Time.time };
        long root = subscribed != null ? subscribed.CurrentAttackRoot : 0;
        // Koku olmayan savurus (beklenmez) taahhut olgusuyla eslesemez: eski davranis, hemen.
        if (root == 0) { swingGate.Clear(); CommitSwing(mark); return; }
        swingGate.Arm(root, mark);
    }

    private void CommitSwing(SwingMark mark)
    {
        ComboStep = mark.data.comboStep;
        LastSwingAt = mark.at;
        LastSwing = mark.data;
        OnSwing(mark.data);
    }

    /// <summary>Savurus kapisi olgulari burada islenir; armaganlar olgulari OnBoonFact ile dinler.</summary>
    public sealed override void OnFact(CombatFact f)
    {
        if (f.IsPrimary)
        {
            if (f.kind == CombatFactKind.AttackStarted)
            {
                if (swingGate.TryCommit(f.rootId, out SwingMark mark)) CommitSwing(mark);
            }
            else if (f.kind == CombatFactKind.AttackCancelled) swingGate.Cancel(f.rootId);
        }
        OnBoonFact(f);
    }

    protected virtual void Enabled() { }
    protected virtual void Disabled() { }
    /// <summary>Oyuncunun savurusu TAAHHUT edildi (iptal edilen hazirlik buraya gelmez). d: basis anindaki saldiri bilgisi.</summary>
    protected virtual void OnSwing(PlayerAttackFeedbackData d) { }
    protected virtual void OnBoonFact(CombatFact f) { }

    protected bool HasPlayer => Ctx != null && Ctx.Player != null;
    protected Vector2 PlayerPos => HasPlayer ? (Vector2)Ctx.Player.transform.position : Vector2.zero;
    protected float BaseHit => Ctx != null && Ctx.Combat != null ? Mathf.Max(1f, Ctx.Combat.GetEffectiveDamage()) : 10f;
    protected Color Tint => SealBoonCatalog.KeeperColors[(int)SealBoonCatalog.Get(Boon).keeper];

    protected void Tempo(float amount)
    {
        if (Ctx != null) Ctx.AddOffenseTempo(amount);
    }

    // ── dusmanlar ──

    protected static readonly List<EnemyBase> scratch = new List<EnemyBase>();

    protected static List<EnemyBase> Near(Vector2 p, float r, EnemyBase except = null)
    {
        scratch.Clear();
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e.IsDying || e == except) continue;
            if (((Vector2)e.transform.position - p).sqrMagnitude <= r * r) scratch.Add(e);
        }
        return scratch;
    }

    protected static bool Stunned(EnemyBase e) =>
        e != null && !e.IsDying && (e.IsStunned || e is EnemyBrain b && (b.BrainState == EnemyBrainState.Staggered || b.BrainState == EnemyBrainState.Broken));

    /// <summary>
    /// Armaganin dusmana verdigi ek hasar; miktar degismez, yolu etki belirler (EffectDamagePolicy, K08). Ikincil etki
    /// (tetiklenen, yankilanan, zamanla isleyen) EnemyBase.TakeSecondaryDamage ile gider: gard ve denge kirmaz, saldiriyi
    /// kesmez, kirilma olgusu ve dusman tepkisi uretmez; denge baskisi birincil yolun ortuk payi kadardir. Ana darbenin
    /// ayni hedefteki buyutmesi birincil yolda kalir. Iki yolda da kaynak oyuncudur: yalniz bu hasarla olen dusman da
    /// oyuncunun dokundugu dusman sayilir (ganimet sahipligi, K34). popup: armaganin kendi hasar yazisi (her kare isleyen
    /// etkide kapali).
    /// </summary>
    protected void Hurt(EnemyBase e, float dmg, EffectDamageId effect, bool popup = true)
    {
        if (e == null || e.IsDying || dmg <= 0f) return;
        GameObject player = Ctx != null ? Ctx.Player : null;
        if (EffectDamagePolicy.IsSecondary(effect)) e.TakeSecondaryDamage(dmg, EffectDamagePolicy.SecondaryBalance(dmg), player);
        else e.TakeDamage(EnemyDamagePayload.FromHealthDamage(dmg, player));
        if (popup && DamagePopupManager.Instance != null) DamagePopupManager.Instance.Create(e.transform.position, Mathf.RoundToInt(dmg), false);
    }

    protected static void Stun(EnemyBase e, float s)
    {
        if (e != null && !e.IsDying) e.Stun(s);
    }

    /// <summary>Cekim: boss cekilmez, elit yari hizla. Merkeze minGap'ten fazla yaklasmaz.</summary>
    protected static void Pull(EnemyBase e, Vector2 center, float speed, float dt, float minGap = 0.7f)
    {
        if (e == null || e.IsDying || e.CombatClass == EnemyCombatClass.Boss) return;
        Vector2 p = e.transform.position;
        Vector2 d = center - p;
        float dist = d.magnitude;
        if (dist <= minGap) return;
        float step = Mathf.Min(dist - minGap, speed * (e.IsElite ? 0.5f : 1f) * dt);
        Vector2 to = p + d / dist * step;
        Rigidbody2D rb = e.GetComponent<Rigidbody2D>();
        if (rb != null) rb.position = to;
        e.transform.position = new Vector3(to.x, to.y, e.transform.position.z);
    }

    protected static IEnumerable<Projectile> HostileShots(Vector2 p, float r)
    {
        for (int i = Projectile.Active.Count - 1; i >= 0; i--)
        {
            Projectile s = Projectile.Active[i];
            if (s == null || !s.IsHostile) continue;
            if (((Vector2)s.transform.position - p).sqrMagnitude <= r * r) yield return s;
        }
    }

    protected void Popup(Vector2 at, string text)
    {
        CombatCallout.ShowDynamic(CalloutCatalog.SealPrefix, (Vector3)at + Vector3.up * 1.4f, text, Tint);
    }
}

/// <summary>Muhurdar etkileri icin kisa omurlu zemin halkalari (yeni varlik yok).</summary>
public static class SealFx
{
    private static Material mat;

    private static Material Mat()
    {
        if (mat == null) mat = new Material(Shader.Find("Sprites/Default")) { name = "SealFx", renderQueue = 3100 };
        return mat;
    }

    private static Vector3 Ground(Vector2 p) =>
        IsoStage.ActiveCamera != null ? new Vector3(p.x, p.y, Iso3DSettings.DepthForY(p.y)) + Iso3DSettings.Tilt * Vector3.up * 0.04f : new Vector3(p.x, p.y, 0f);

    /// <summary>Genisleyip sonen halka.</summary>
    public static void Ring(Vector2 center, float radius, Color color, float seconds = 0.3f)
    {
        var go = new GameObject("SealFxRing");
        LineRenderer lr = MakeRing(go, center, radius, color);
        go.AddComponent<SealFxFade>().Begin(lr, center, radius, seconds, true);
    }

    /// <summary>Sure boyunca duran halka (kuyu, cekim noktasi, golge); dondurulen nesne kapatilinca yok edilir.</summary>
    public static GameObject Mark(Vector2 center, float radius, Color color)
    {
        var go = new GameObject("SealFxMark");
        MakeRing(go, center, radius, color);
        return go;
    }

    public static void Move(GameObject mark, Vector2 center, float radius)
    {
        if (mark == null) return;
        LineRenderer lr = mark.GetComponent<LineRenderer>();
        if (lr != null) Place(lr, center, radius);
    }

    private static LineRenderer MakeRing(GameObject go, Vector2 center, float radius, Color color)
    {
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = Mat();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = 32;
        lr.startWidth = lr.endWidth = 0.07f;
        lr.startColor = lr.endColor = color;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Place(lr, center, radius);
        return lr;
    }

    internal static void Place(LineRenderer lr, Vector2 center, float radius)
    {
        for (int i = 0; i < lr.positionCount; i++)
        {
            float a = i * Mathf.PI * 2f / lr.positionCount;
            lr.SetPosition(i, Ground(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius));
        }
    }
}

// ═══════════════════════════ Catlak Saat ═══════════════════════════

/// <summary>Asili An: kademe dususu bir kez askida kalir.</summary>
public sealed class BoonAsiliAn : SealBoonBehaviour
{
    private bool armed = true;
    private float hangUntil;

    public override void ModifyTempoLoss(ref float amount, TempoChangeCause cause)
    {
        if (amount <= 0f || cause == TempoChangeCause.Spend) return;
        TempoManager tm = TempoManager.Instance;
        if (tm == null) return;
        if (HangingNow && Time.time < hangUntil) { amount = 0f; return; }
        int tier = (int)tm.CurrentTier;
        if (tier <= 0 || !armed) return;
        float threshold = tier >= 3 ? tm.tier3Start : tier == 2 ? tm.tier2Start : tm.tier1Start;
        if (tm.tempo - amount >= threshold) return;
        amount = Mathf.Max(0f, tm.tempo - threshold);
        hangUntil = Time.time + (V(2) ? 1.8f : 1f);
        HangingNow = true;
        armed = false;
        Mark();
        Popup(PlayerPos, "ASILI AN");
    }

    public override void Tick(float now, float dt)
    {
        if (HangingNow && Time.time >= hangUntil) HangingNow = false;
    }

    public override void OnTierChanged(int fromTier, int toTier, bool primary) => armed = true;

    public override float HitTempoBonus(long rootId) => V(1) && HangingNow ? 6f : 0f;

    protected override void Disabled() => HangingNow = false;
}

/// <summary>Geri Sarma: darbeden hemen sonra vurmak canin yarisini geri getirir.</summary>
public sealed class BoonGeriSarma : SealBoonBehaviour
{
    private float pending, hurtAt = -10f;
    private int hurtThreat;

    public override void ModifyIncomingDamage(ref PerkIncomingDamage info)
    {
        if (info.amount <= 0f) return;
        pending = info.amount;
        hurtAt = Time.time;
        hurtThreat = info.threatId;
    }

    public override void ModifyLethalDamage(ref PerkIncomingDamage info)
    {
        // Kanca her darbede sorulur: yalniz gercekten oldurecek darbe geri sarilir (hak bosa harcanmaz).
        if (!V(3) || LethalRewindUsed || info.amount <= 0f || Ctx?.Combat == null || info.amount < Ctx.Combat.CurrentHealth) return;
        LethalRewindUsed = true;
        info.amount = 0f;
        Mark();
        Popup(PlayerPos, "GERİ SARILDI");
        SealFx.Ring(PlayerPos, 2f, Tint, 0.5f);
    }

    protected override void OnBoonFact(CombatFact f)
    {
        if (f.kind != CombatFactKind.HitLanded || !f.IsPrimary || pending <= 0f || Time.time - hurtAt > 0.6f || Ctx?.Combat == null) return;
        float heal = pending * 0.5f;
        pending = 0f;
        Ctx.Combat.Heal(heal);
        if (V(1)) Tempo(heal);
        if (V(2))
        {
            ThreatRecord r = CombatCore.Threats.Get(hurtThreat);
            if (r != null)
                foreach (EnemyBase e in EnemyBase.ActiveEnemies)
                    if (e != null && ThreatBridge.EntityId(e) == r.info.ownerId) { Stun(e, 0.8f); break; }
        }
        Mark();
        Popup(PlayerPos, "GERİ SARMA");
    }
}

/// <summary>Erken Can: Onsezi penceresi (SealBoonRun.OnseziWindowBonus), muhur kademesi ve bedeli SealBoonRun'da.</summary>
public sealed class BoonErkenCan : SealBoonBehaviour
{
    public override void ModifyHit(ref PerkHitInfo info)
    {
        if (!V(1) || !info.firstHitOnTarget || !OnseziSystem.IsForeseen(info.enemy)) return;
        info.healthDamageMult *= 1.3f;
        Mark();
    }
}

/// <summary>Kum Tasmasi: T3'te tasan Tempo birikir, bitirici harcar.</summary>
public sealed class BoonKumTasmasi : SealBoonBehaviour
{
    public const float MaxSand = 60f;
    public static float Sand { get; private set; }

    internal static void ResetRun() => Sand = 0f;

    public override void OnRunStarted() => Sand = 0f;

    public override void OnTempoOverflow(float overflow)
    {
        if (overflow <= 0f) return;
        Sand = Mathf.Min(MaxSand, Sand + overflow);
        if (V(3) && Sand >= MaxSand)
        {
            Sand = 0f;
            HitStopManager.EnsureInstance().RequestSlowMotion(0.05f, 0.5f);
            Mark();
            Popup(PlayerPos, "ZAMAN DURDU");
        }
    }

    protected override void OnBoonFact(CombatFact f)
    {
        if (f.kind != CombatFactKind.Execution || Sand <= 0f || !(f.subject is EnemyBase target)) return;
        float sand = Sand;
        Vector2 at = target.transform.position;
        // Hedefteki ek hasar bitiricinin ana darbesinin buyutmesidir (birincil); cevreye sicrayan pay ikincildir.
        Hurt(target, sand, EffectDamageId.KumTasmasiHedef);
        if (V(1)) foreach (EnemyBase e in Near(at, 2.5f, target).ToArray()) Hurt(e, sand * 0.5f, EffectDamageId.KumTasmasiCevre);
        Sand = V(2) ? sand * 0.5f : 0f;
        SealFx.Ring(at, 2.5f, Tint, 0.4f);
        Mark();
    }
}

// ═══════════════════════════ Kizil Ors ═══════════════════════════

/// <summary>Agir Agiz: kombonun 3. vurusu gardi kirar.</summary>
public sealed class BoonAgirAgiz : SealBoonBehaviour
{
    private readonly Dictionary<EnemyBase, float> broken = new Dictionary<EnemyBase, float>();

    public override void ModifyHit(ref PerkHitInfo info)
    {
        EnemyBase e = info.enemy;
        if (e == null) return;
        if (V(2) && broken.TryGetValue(e, out float at) && Time.time - at <= 3f && Time.time - at > 0.05f) info.healthDamageMult *= 1.25f;
        if (ComboStep < 2 || Time.time - LastSwingAt > 1.2f || !info.firstHitOnTarget) return;
        info.breaksGuard = true;
        broken[e] = Time.time;
        if (V(3)) Stun(e, 0.4f);
        if (V(1))
        {
            EnemyBase next = null;
            float best = 2.5f * 2.5f;
            foreach (EnemyBase o in Near(e.transform.position, 2.5f, e))
            {
                float d = ((Vector2)o.transform.position - (Vector2)e.transform.position).sqrMagnitude;
                if (d < best) { best = d; next = o; }
            }
            if (next != null && next.Defense != null) { next.Defense.ForceGuardBreak(); broken[next] = Time.time; }
        }
        Mark();
        Popup(e.transform.position, "KIRIK");
    }
}

/// <summary>Ors Donusu: Perfect Parry saldirani geri iter.</summary>
public sealed class BoonOrsDonusu : SealBoonBehaviour
{
    private sealed class Push { public EnemyBase e; public Vector2 from, dir; public float at; public bool bumped; }
    private readonly List<Push> pushes = new List<Push>();
    private float guardUntil;

    protected override void OnBoonFact(CombatFact f)
    {
        if (f.kind != CombatFactKind.PerfectParry || !f.IsPrimary || !(f.subject is EnemyBase e) || e.IsDying || !HasPlayer) return;
        Vector2 dir = ((Vector2)e.transform.position - PlayerPos);
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
        if (e.CombatClass != EnemyCombatClass.Boss) EnemyKnockback.Push(e, dir, 2.5f, 0.18f);
        pushes.Add(new Push { e = e, from = e.transform.position, dir = dir, at = Time.time });
        if (V(3)) guardUntil = Time.time + 1f;
        Mark();
    }

    public override void Tick(float now, float dt)
    {
        for (int i = pushes.Count - 1; i >= 0; i--)
        {
            Push p = pushes[i];
            if (p.e == null || p.e.IsDying) { pushes.RemoveAt(i); continue; }
            if (V(1) && !p.bumped)
                foreach (EnemyBase o in Near(p.e.transform.position, 0.9f, p.e))
                {
                    Stun(o, 0.8f); Stun(p.e, 0.8f); p.bumped = true;
                    Popup(o.transform.position, "ÇARPIŞTI");
                    break;
                }
            if (Time.time - p.at < 0.28f) continue;
            // Itilemeyen govde (Boss, MiniBoss) yerinden oynamaz: duvara carpmamistir, duvar hasari ve sersemletmesi almaz.
            bool immovable = p.e.CombatClass == EnemyCombatClass.Boss || p.e.CombatClass == EnemyCombatClass.MiniBoss;
            if (V(2) && EffectDamagePolicy.OrsWallApplies(Vector2.Distance(p.from, p.e.transform.position), immovable))
            {
                Hurt(p.e, BaseHit * 1.5f, EffectDamageId.OrsDonusuDuvar);
                Popup(p.e.transform.position, "DUVAR");
                // K08.1 C: hasar ikincil kalir (kirilma olgusu, yeni saldiri ya da tetik yok); carpma kisa sersemletir.
                Stun(p.e, EffectDamagePolicy.OrsWallStun(!p.e.IsDying, immovable));
            }
            pushes.RemoveAt(i);
        }
    }

    public override void ModifyIncomingDamage(ref PerkIncomingDamage info)
    {
        if (!V(3) || Time.time >= guardUntil || info.amount <= 0f) return;
        info.AddReduction(0.5f);
        guardUntil = 0f;
    }
}

/// <summary>Kivilcim: kazanilan carpisma kivilcim sacar.</summary>
public sealed class BoonKivilcim : SealBoonBehaviour
{
    private int streak;
    private float lastWin = -10f;

    public override void OnClashResolved(EnemyBase enemy, ClashBand band)
    {
        if (band != ClashBand.Won && band != ClashBand.Overwhelm || enemy == null) return;
        streak = Time.time - lastWin <= 4f ? streak + 1 : 0;
        lastWin = Time.time;
        float mult = V(3) ? Mathf.Min(3f, 1f + 0.5f * streak) : 1f;
        Vector2 at = enemy.transform.position;
        foreach (EnemyBase e in Near(at, 2f).ToArray()) Hurt(e, BaseHit * 0.5f * mult, EffectDamageId.Kivilcim);
        if (V(1)) foreach (Projectile s in HostileShots(PlayerPos, 2f)) s.Fizzle();
        if (V(2)) Tempo(5f);
        SealFx.Ring(at, 2f, Tint, 0.3f);
        Mark();
    }
}

/// <summary>Sert Adim: Dash sonu sarsintisi.</summary>
public sealed class BoonSertAdim : SealBoonBehaviour
{
    private float armorUntil;

    public override void OnDashEnded()
    {
        if (!HasPlayer) return;
        Vector2 p = PlayerPos;
        foreach (EnemyBase e in Near(p, 1.6f).ToArray())
        {
            Hurt(e, BaseHit * 0.4f, EffectDamageId.SertAdim);
            if (V(2)) Stun(e, 0.4f);
        }
        if (V(1)) foreach (Projectile s in HostileShots(p, 1.6f)) s.Deflect(DeflectContext.Default(Ctx.Player));
        if (V(3)) armorUntil = Time.time + 0.3f;
        SealFx.Ring(p, 1.6f, Tint, 0.25f);
        Mark();
    }

    public override void ModifyIncomingDamage(ref PerkIncomingDamage info)
    {
        if (V(3) && Time.time < armorUntil && info.amount > 0f) info.AddReduction(0.5f);
    }
}
