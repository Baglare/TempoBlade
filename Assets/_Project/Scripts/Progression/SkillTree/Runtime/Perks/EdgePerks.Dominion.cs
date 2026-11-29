using System.Collections.Generic;
using UnityEngine;

// Overdrive agaci: Tahakkum uzmanlasmasi (O22-O26). Dusmana yalniz kancalarla dokunur: denge/gard yenilenme carpani
// (EnemyDefenseController), karar ertelemesi (EnemyBrain.TryHesitate: yalniz gozlem/konumlanmada), direktor saldirgan
// tavani (CombatDirector). Taahhut edilmis saldiri ve uyari suresi hicbir zaman degismez.

/// <summary>
/// Tahakkum ortak davranisi (ilk acik ornek surucu).
///  O22 Baski Alani: T1+ Tempo'da oyuncunun cevresinde alan; yaricap kademeyle (3.5 / 5 / 6.5; Hukumranlikta 8). Zeminde
///      calisma aninda halka (yer tutucu gorsel).
///  O23 Agir Irade: alandaki dusmanin denge yenilenmesi yavaslar (elit 3/4, boss yarisi kadar etkilenir).
///  O24 Tereddut: T2+'da alandaki kucuk (normal, elit olmayan) dusmanlar bir sonraki saldiri KARARINDAN once kisa
///      tereddut eder; dusman basina 7 sn bekleme. Elit ve boss muaf.
///  O25 Yayilan Otorite: alandaki dusmanin BIRINCIL gard kirilmasi yakindakilere baski yayar (ikincil denge darbesi +
///      4 sn yenilenme yavaslamasi). Ikincil hasar gard/denge kiramaz; yayilim yeni yayilim acmaz; bekleme.
///  O26 Hukumranlik: T3 3 sn kesintisiz surunce: genis alan, alandakilerin gard yenilenmesi zorlasir (elit/boss daha az),
///      direktorun ayni anda saldirgan sayisi bir azalir (en az 1; boss butceden muaf, repertuvari degismez).
/// </summary>
public sealed class EdgeDominionPerk : PerkBehaviour
{
    private static readonly List<EdgeDominionPerk> live = new List<EdgeDominionPerk>();
    private static readonly PerkResourceMeter ui = new PerkResourceMeter { perkId = "O22", name = "Baskı Alanı", color = new Color(0.95f, 0.3f, 0.3f) };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { live.Clear(); }

    private readonly HesitationGate hesitation = new HesitationGate { cooldown = PerkRegistry.O24Cooldown };
    private readonly SpreadGate spread = new SpreadGate { cooldown = PerkRegistry.O25Cooldown };
    private readonly PressureMarks marks = new PressureMarks { seconds = PerkRegistry.O25MarkSeconds, regenMult = PerkRegistry.O25MarkRegen };
    private readonly SovereignRamp sovereign = new SovereignRamp { ramp = PerkRegistry.O26Ramp };
    // Alandaki dusmanlar (ornek alani; statik degil, oda ve kapanista temizlenir).
    private readonly HashSet<EnemyBase> inside = new HashSet<EnemyBase>();
    private readonly List<EnemyBase> scratch = new List<EnemyBase>(16);
    private EdgeRingVisual ring;
    private float radius;
    private int tier;
    private float nextScan;

    private bool Driver { get { return live.Count > 0 && live[0] == this; } }
    private static bool Has(string id) { return PerkHooks.IsActive(id); }

    protected override void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
        if (!Driver) return;
        if (!PerkHooks.ResourceMeters.Contains(ui)) PerkHooks.ResourceMeters.Add(ui);
        if (Ctx != null && Ctx.Player != null && ring == null)
            ring = EdgeRingVisual.Attach(Ctx.Player.transform, "TahakkumBaskiAlani", 0.05f);
    }

    protected override void OnDisable()
    {
        bool wasDriver = Driver;
        live.Remove(this);
        if (wasDriver && ring != null) Object.Destroy(ring.gameObject);
        ring = null;
        inside.Clear();
        scratch.Clear();
        if (live.Count == 0) PerkHooks.ResourceMeters.Remove(ui);
    }

    private bool Inside(EnemyBase e) { return e != null && inside.Contains(e); }

    public override void Tick(float now, float dt)
    {
        if (!Driver || Ctx == null || Ctx.Player == null) return;
        tier = Has("O22") ? Ctx.Tier : 0;
        sovereign.Tick(Has("O26") && tier >= 3, now);
        radius = PressureRules.Radius(tier, sovereign.Active);

        if (ring != null)
        {
            ring.SetVisible(radius > 0f);
            if (radius > 0f)
            {
                ring.SetRadius(radius);
                Color c = sovereign.Active ? new Color(1f, 0.25f, 0.25f, 0.5f) : new Color(0.95f, 0.35f, 0.35f, 0.18f + 0.06f * tier);
                ring.SetColor(c);
            }
        }

        ui.fill01 = radius / PressureRules.RadiusSovereign;
        ui.highlighted = sovereign.Active;
        ui.name = sovereign.Active ? "Hükümranlık" : "Baskı Alanı";

        if (now < nextScan) return;
        nextScan = now + 0.1f;
        inside.Clear();
        if (radius <= 0f) return;
        Vector2 p = Ctx.Player.transform.position;
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        float hesitate = Has("O24") ? PressureRules.Hesitation(tier) : 0f;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e.IsDying) continue;
            Vector2 d = (Vector2)e.transform.position - p;
            if (!PressureRules.Inside(d.x, d.y, radius)) continue;
            inside.Add(e);
            // O24: yalniz kucuk dusman, yalniz karar oncesi (TryHesitate gozlem/konumlanma disinda reddeder).
            if (hesitate <= 0f || e.CombatClass != EnemyCombatClass.Normal || e.IsElite) continue;
            EnemyBrain brain = e as EnemyBrain;
            int id = ThreatBridge.EntityId(e);
            if (brain == null || !hesitation.Ready(id, now)) continue;
            if (brain.TryHesitate(hesitate)) hesitation.Used(id, now);
        }
    }

    public override float EnemyBalanceRegenMult(EnemyBase enemy)
    {
        if (!Driver || enemy == null || Ctx == null) return 1f;
        float m = marks.RegenMult(ThreatBridge.EntityId(enemy), Ctx.Now);
        if (Has("O23") && Inside(enemy))
            m *= PressureRules.BalanceRegen(tier, enemy.IsElite, EdgeFx.IsBossLike(enemy));
        return m;
    }

    public override float EnemyGuardRegenMult(EnemyBase enemy)
    {
        if (!Driver || enemy == null || Ctx == null) return 1f;
        float m = marks.RegenMult(ThreatBridge.EntityId(enemy), Ctx.Now);
        if (sovereign.Active && Inside(enemy))
            m *= PressureRules.GuardRegen(true, enemy.IsElite, EdgeFx.IsBossLike(enemy));
        return m;
    }

    public override int DirectorAttackerReduction() { return Driver && sovereign.Active ? sovereign.AttackerReduction : 0; }

    public override void OnFact(CombatFact fact)
    {
        if (!Driver || fact.kind != CombatFactKind.GuardBroken || !EdgeFx.Real(fact) || !Has("O25") || Ctx == null) return;
        EnemyBase broken = fact.subject as EnemyBase;
        if (broken == null || !Inside(broken)) return;
        if (!spread.TrySpread(fact.rootId, fact.IsPrimary, fact.time)) return;

        Vector2 at = broken.transform.position;
        float r2 = PerkRegistry.O25Radius * PerkRegistry.O25Radius;
        scratch.Clear();
        IReadOnlyList<EnemyBase> all = EnemyBase.ActiveEnemies;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            EnemyBase e = all[i];
            if (e == null || e.IsDying || e == broken) continue;
            if (((Vector2)e.transform.position - at).sqrMagnitude <= r2) scratch.Add(e);
        }
        float now = fact.time;
        EdgeRingVisual.Burst(at, PerkRegistry.O25Radius, new Color(1f, 0.3f, 0.3f));
        if (scratch.Count == 0)
        {
            // Tek dusman (tekli boss): baski iceri doner; yalniz yenilenme yavaslar (ek denge kilidi yok).
            marks.Mark(fact.enemyId, now);
            return;
        }
        for (int i = 0; i < scratch.Count; i++)
        {
            EnemyBase e = scratch[i];
            if (e == null || e.IsDying) continue;
            marks.Mark(ThreatBridge.EntityId(e), now);
            e.TakeSecondaryDamage(0f, PerkRegistry.O25Balance, Ctx.Player); // ikincil: gard/denge kiramaz
            EdgeFx.Mark(e, new Color(1f, 0.35f, 0.3f), 0.25f);
        }
        scratch.Clear();
    }

    public override void OnRoomStarted()
    {
        if (!Driver) return;
        hesitation.Reset();
        spread.Reset();
        marks.Reset();
        sovereign.Reset();
        inside.Clear();
        if (ring == null && Ctx != null && Ctx.Player != null)
            ring = EdgeRingVisual.Attach(Ctx.Player.transform, "TahakkumBaskiAlani", 0.05f);
    }
}
