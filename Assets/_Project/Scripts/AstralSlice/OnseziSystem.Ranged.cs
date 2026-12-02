using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Onsezi menzilli hayaleti (asama 6, prototip 5): menzilli saldirida hayalet dusman degil, MERMIDIR. Tek mermili atis
/// hazirliginda (EnemyBrain.TryForeseeShot) gelecegin mermisi atistan once namludan cikip nisan yolunda gercek hiziyla
/// ucar: gercek merminin kademe penceresi kadar onundedir. Arkasinda soluk bir iz cizgisi kalir.
///  - Dash: atis yolunun uzerindeyken aticiya dogru atilan Dash yol boyunca aticinin dibine kadar uzar (govdelerden
///    gecer, en cok normal Dash'in PhaseStretchMax kati).
///  - Saldiri: hayalet mermiye kilic savurmak "onceden saptirir": gercek mermi namludan cikar cikmaz aticiya geri doner.
///    Aticinin kendisine vurmak yakin dovusteki gibi keser.
///  - Parry / Kanli Kabul: gorulen atisin mermisinde kusursuz pencere eki ve okuma (ShotReadSeconds icinde).
///  - Kehanet: muhur aticinin nisanini dondurur; adim atip yoldan cikilir.
/// Her atis en cok bir kez can verir. Yelpaze/halka atislari ve alan saldirilari henuz yok.
/// </summary>
public partial class OnseziSystem
{
    public static readonly Color ShotGhostColor = new Color(0.72f, 0.6f, 1f, 1f);
    /// <summary>Atis yolunun genisligi (yolun uzerinde sayilma), m.</summary>
    public const float RideLaneWidth = 1.0f;
    /// <summary>Atistan sonra merminin okunabildigi sure (Parry / Kanli Kabul).</summary>
    public const float ShotReadSeconds = 2f;
    /// <summary>Hayalet mermiye savurusun ulasma payi (m) ve aci payi (derece).</summary>
    public const float SwingReachPad = 0.6f;
    public const float SwingArcPad = 20f;

    public static int ShotGhosts { get; private set; }
    public static int Rides { get; private set; }
    public static int PreDeflectMarks { get; private set; }
    public static int PreDeflects { get; private set; }
    public static int ShotReads { get; private set; }
    public static int ForeseenCount => foreseen.Count;
    public static bool Foresees(EnemyBrain b) => b != null && foreseen.Contains(b);

    private static readonly HashSet<EnemyBrain> foreseen = new HashSet<EnemyBrain>();
    private static readonly Dictionary<EnemyBrain, ShotGhost> shotGhosts = new Dictionary<EnemyBrain, ShotGhost>();
    private static readonly Dictionary<EnemyBrain, float> shotSeenAt = new Dictionary<EnemyBrain, float>();
    private static readonly Dictionary<EnemyBrain, float> shotAt = new Dictionary<EnemyBrain, float>();
    private static readonly Dictionary<EnemyBrain, float> shotRewarded = new Dictionary<EnemyBrain, float>();
    private static readonly Dictionary<EnemyBrain, float> preDeflect = new Dictionary<EnemyBrain, float>();
    private static readonly List<EnemyBrain> shotDrop = new List<EnemyBrain>();

    private static void ResetRanged()
    {
        ShotGhosts = 0;
        Rides = 0;
        PreDeflectMarks = 0;
        PreDeflects = 0;
        ShotReads = 0;
        foreseen.Clear();
        shotGhosts.Clear();
        shotSeenAt.Clear();
        shotAt.Clear();
        shotRewarded.Clear();
        preDeflect.Clear();
    }

    /// <summary>Gorulen atislari bulur, hayalet mermileri yurutur; gorunmeyenleri kaldirir.</summary>
    private static void UpdateRanged(int tier)
    {
        foreseen.Clear();
        if (tier > 0)
        {
            float window = WindowFor(tier);
            IReadOnlyList<EnemyBase> enemies = EnemyBase.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (!(enemies[i] is EnemyBrain b) || b == null || b.IsDying) continue;
                if (!b.TryForeseeShot(out Vector2 origin, out Vector2 dir, out float speed, out float left)) continue;
                if (left <= 0f || left > window || dir.sqrMagnitude < 0.0001f) continue;
                foreseen.Add(b);
                shotSeenAt[b] = Time.time;
                shotAt[b] = Time.time + left;
                if (!shotGhosts.TryGetValue(b, out ShotGhost g))
                {
                    g = ShotGhost.Make(b.name);
                    shotGhosts[b] = g;
                    ShotGhosts++;
                    Glimpse();
                    OnseziSound.Play(OnseziSound.Kind.EchoShot, 0.28f);
                }
                g.Show(origin, dir.normalized, speed, window, left);
            }
        }
        shotDrop.Clear();
        foreach (KeyValuePair<EnemyBrain, ShotGhost> pair in shotGhosts)
            if (pair.Key == null || !foreseen.Contains(pair.Key)) shotDrop.Add(pair.Key);
        foreach (EnemyBrain b in shotDrop)
        {
            shotGhosts[b].Destroy();
            shotGhosts.Remove(b);
        }
    }

    /// <summary>Hayalet merminin su anki yeri (oyun duzleminde); yoksa false.</summary>
    public static bool TryGetShotGhost(EnemyBrain b, out Vector2 position)
    {
        position = default;
        if (b == null || !shotGhosts.TryGetValue(b, out ShotGhost g)) return false;
        position = g.Position;
        return true;
    }

    private static bool ShotSeenRecently(EnemyBrain b, float seconds) =>
        b != null && (foreseen.Contains(b) || shotSeenAt.TryGetValue(b, out float at) && Time.time - at <= seconds);

    private static bool ShotForeseenBy(int ownerId)
    {
        foreach (KeyValuePair<EnemyBrain, float> pair in shotSeenAt)
            if (pair.Key != null && Time.time - pair.Value <= ShotReadSeconds && ThreatBridge.EntityId(pair.Key) == ownerId) return true;
        return false;
    }

    /// <summary>Atis basina bir kez okuma ve can; ilk okuma true doner.</summary>
    private static bool RewardShot(EnemyBrain b)
    {
        float at = shotAt.TryGetValue(b, out float s) ? s : Time.time;
        if (shotRewarded.TryGetValue(b, out float last) && Mathf.Abs(last - at) < 0.05f) return false;
        shotRewarded[b] = at;
        ShotReads++;
        GrantRead();
        return true;
    }

    /// <summary>Atici ile ilgili olgu: atisi gorulen aticiya vurus keser; gorulen merminin savunmasi okumadir.</summary>
    private static bool OnShotFact(CombatFact f)
    {
        if (!(f.subject is EnemyBrain b) || b == null || !shotSeenAt.ContainsKey(b)) return false;
        switch (f.kind)
        {
            case CombatFactKind.HitLanded:
                if (!ShotSeenRecently(b, RecentSeconds) || !RewardShot(b)) return false;
                Interrupts++;
                if (!b.IsDying) b.Stun(ReadHitStun);
                if (!b.IsDying && f.magnitude > 0f) b.TakeDamage(f.magnitude * ReadHitBonus);
                Popup(b, "ÖNSEZİ");
                OnseziSound.Play(OnseziSound.Kind.Strike);
                break;
            case CombatFactKind.Parry:
            case CombatFactKind.PerfectParry:
            case CombatFactKind.BloodAccept:
                if (!ShotSeenRecently(b, ShotReadSeconds)) return false;
                if (RewardShot(b)) { DefenseReads++; Popup(b, "ÖNSEZİ"); OnseziSound.Play(OnseziSound.Kind.Guard); }
                break;
            default:
                return false;
        }
        if (shotGhosts.TryGetValue(b, out ShotGhost g)) g.MarkRead();
        return true;
    }

    /// <summary>Dash atis yolunun uzerinden aticiya dogruysa yol boyunca aticinin dibine uzar.</summary>
    private void TryRide(Vector2 dir)
    {
        if (hooked == null || foreseen.Count == 0 || dir.sqrMagnitude < 0.0001f) return;
        Vector2 p = hooked.transform.position;
        Vector2 d = dir.normalized;
        EnemyBrain best = null;
        Vector2 bestGoal = default;
        float bestAlong = float.MaxValue;
        foreach (EnemyBrain b in foreseen)
        {
            if (b == null || !b.TryForeseeShot(out Vector2 o, out Vector2 aim, out _, out _)) continue;
            aim = aim.normalized;
            Vector2 rel = p - o;
            float along = Vector2.Dot(rel, aim);
            if (along < 1.0f) continue;                                    // aticinin onunde degil ya da dibinde
            if (Mathf.Abs(rel.x * aim.y - rel.y * aim.x) > RideLaneWidth) continue; // yolun uzerinde degil
            if (Vector2.Dot(d, -aim) < 0.5f) continue;                     // aticiya dogru degil
            if (along < bestAlong)
            {
                bestAlong = along;
                best = b;
                bestGoal = (Vector2)b.transform.position + aim * 1.1f;
            }
        }
        if (best == null || !hooked.PhaseDashTo(bestGoal, true)) return;
        Rides++;
        if (shotGhosts.TryGetValue(best, out ShotGhost g)) g.MarkRead();
        if (RewardShot(best)) Popup(best, "ÖNSEZİ");
        OnseziSound.Play(OnseziSound.Kind.Dash);
    }

    /// <summary>Oyuncu savurdu: hayalet mermi kilicin icindeyse o atis onceden saptirilir.</summary>
    private void OnPlayerSwing(PlayerAttackFeedbackData data)
    {
        if (!Enabled || Tier == 0) return;
        AreaSwing(data);
        if (foreseen.Count == 0) return;
        Vector2 from = data.origin;
        Vector2 aim = data.direction.sqrMagnitude > 0.0001f ? data.direction.normalized : Vector2.right;
        foreach (EnemyBrain b in foreseen)
        {
            if (b == null || preDeflect.ContainsKey(b) || !shotGhosts.TryGetValue(b, out ShotGhost g)) continue;
            Vector2 rel = g.Position - from;
            if (rel.magnitude > data.range + SwingReachPad) continue;
            if (rel.sqrMagnitude > 0.0001f && Vector2.Angle(rel, aim) > data.arcAngle * 0.5f + SwingArcPad) continue;
            preDeflect[b] = Time.time;
            PreDeflectMarks++;
            g.MarkRead();
            if (RewardShot(b)) Popup(b, "ÖNSEZİ");
            OnseziSound.Play(OnseziSound.Kind.Reverse);
        }
    }

    /// <summary>Projectile.Launch: onceden saptirilan aticinin mermisi hemen geri doner.</summary>
    public static void OnShotLaunched(Projectile projectile)
    {
        if (projectile == null || preDeflect.Count == 0 || projectile.owner == null) return;
        EnemyBrain b = projectile.owner.GetComponentInParent<EnemyBrain>();
        if (b == null || !preDeflect.TryGetValue(b, out float markedAt)) return;
        preDeflect.Remove(b);
        if (Time.time - markedAt > 1.5f) return; // atis iptal olmus, sonraki atis degil
        PlayerController pc = instance != null && instance.hooked != null ? instance.hooked : Object.FindAnyObjectByType<PlayerController>();
        if (pc == null) return;
        projectile.Deflect(DeflectContext.Default(pc.gameObject));
        if (projectile.IsDeflected) PreDeflects++;
    }

    /// <summary>Gelecegin mermisi: yari saydam mor top ve namludan topa soluk iz.</summary>
    private sealed class ShotGhost
    {
        private GameObject root;
        private Transform ball;
        private Renderer ballRenderer;
        private LineRenderer trail;
        private MaterialPropertyBlock block;
        private bool read, sealedLook;
        public Vector2 Position { get; private set; }

        public static ShotGhost Make(string owner)
        {
            var g = new ShotGhost { block = new MaterialPropertyBlock() };
            g.root = new GameObject("OnseziShotGhost_" + owner);
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(b.GetComponent<Collider>());
            b.name = "Ball";
            b.transform.SetParent(g.root.transform, false);
            b.transform.localScale = Vector3.one * 0.32f;
            g.ball = b.transform;
            g.ballRenderer = b.GetComponent<Renderer>();
            g.ballRenderer.sharedMaterial = GhostMaterial();
            g.ballRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.ballRenderer.receiveShadows = false;
            g.trail = g.root.AddComponent<LineRenderer>();
            g.trail.sharedMaterial = GhostMaterial();
            g.trail.positionCount = 2;
            g.trail.startWidth = 0.03f;
            g.trail.endWidth = 0.09f;
            g.trail.useWorldSpace = true;
            g.trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        private static Vector3 Lift(Vector2 p)
        {
            Vector3 w = Ghost.World(p);
            return IsoStage.ActiveCamera != null ? w + Iso3DSettings.Tilt * Vector3.up * 0.9f : w;
        }

        /// <summary>Gercek merminin window sn sonra olacagi yer: atisa left sn kala namludan (window - left) x hiz ileride.</summary>
        public void Show(Vector2 origin, Vector2 dir, float speed, float window, float left)
        {
            float travel = Mathf.Min(speed * Mathf.Max(0f, window - left), 16f);
            Position = origin + dir * travel;
            ball.position = Lift(Position);
            trail.SetPosition(0, Lift(origin));
            trail.SetPosition(1, ball.position);
            Color c = sealedLook ? SealColor : read ? new Color(0.55f, 0.95f, 1f, 1f) : ShotGhostColor;
            float near = 1f - Mathf.Clamp01(left / Mathf.Max(0.01f, window));
            c.a = Mathf.Lerp(0.3f, 0.7f, near);
            block.SetColor("_Color", c);
            ballRenderer.SetPropertyBlock(block);
            Color line = c;
            line.a *= 0.45f;
            trail.startColor = line;
            trail.endColor = c;
        }

        public void MarkRead() => read = true;
        public void MarkSealed() => sealedLook = true;

        public void Destroy()
        {
            if (root != null) Object.Destroy(root);
        }
    }
}
