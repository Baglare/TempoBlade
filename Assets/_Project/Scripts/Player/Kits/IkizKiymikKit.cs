using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ikiz Kiymik kiti ("ikiz_kiymik", cift bicak): kacinmanin ardindan yakin dovus.
/// Kiymik Payi (Nadir) / Takip (Destansi) / Yemin + Ikiz Gecis (Efsanevi) / Kesintisiz Kiymik (Mitik).
/// Tetik yalniz gercek tehditten basarili kacinma olgusudur (Dodge / LastMomentDodge, birincil); bos Dash, iska ve kitin
/// kendi ikincil hasari hak uretmez. Butun ek hasar Hurt ile (ikincil, oyuncuya ait). Kurallar: IkizKiymikKitRules.
/// </summary>
public sealed class IkizKiymikKit : WeaponKitBehaviour
{
    private readonly IkizKiymikKitRules rules = new IkizKiymikKitRules();
    private readonly List<EnemyBase> victims = new List<EnemyBase>();
    private int lastTwinAttackId = int.MinValue;
    private bool shownMythic;

    public override string KitId => WeaponKitCatalog.IkizKiymik;

    // ───────────── test okumalari (Play Mode denetimi; oynanis bunlari okumaz) ─────────────
    public IkizKiymikKitRules RulesState => rules;
    public int TwinCount { get; private set; }
    public float LastTwinDamage { get; private set; }
    public int FollowCount { get; private set; }
    public float LastFollowDamage { get; private set; }
    public int SplashCount { get; private set; }
    public float LastSplashDamage { get; private set; }
    public int LastAbilityVictims { get; private set; }
    /// <summary>Son Ikiz Gecis yolculuk suresi (sn; test/olcum).</summary>
    public float LastAbilityTravel { get; private set; }
    public int AbilitySecondCuts { get; private set; }

    /// <summary>Test: gercek isabet yolunu verilen saldiri kokuyle calistirir (HandleAttackHit ile ayni kod).</summary>
    public void TestHit(PlayerAttackHitFeedbackData d, long rootId) { ProcessHit(d, rootId); }

    protected override void OnInitialized()
    {
        Configure();
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) rules.Reset();
        Configure();
        RefreshStatus();
    }

    private void Configure()
    {
        rules.window = P("akort_window");
        rules.nearRange = P("akort_near_range");
        rules.mythicGap = P("mythic_gap");
        rules.mythicPairs = Mathf.Max(1, Mathf.RoundToInt(P("mythic_pairs")));
        rules.mythicCharges = Mathf.Max(1, Mathf.RoundToInt(P("mythic_charges")));
        rules.mythicLayer = layers.mythic;
    }

    // ================================================================ olgular: gercek kacinma, hasar
    public override void HandleFact(CombatFact fact)
    {
        if (!layers.akort) return;
        switch (fact.kind)
        {
            case CombatFactKind.Dodge:
            case CombatFactKind.LastMomentDodge:
                // Gercek tehdit: olgu bir tehdide ya da dusmana bagli (bos Dash olgu uretmez).
                if (fact.threatId == 0 && fact.enemyId == 0) return;
                // S19: Ikiz Gecis'in kendi dokunulmazligi "kacinma" sayilmaz (yetenek kendi Kiymik hakkini beslemez).
                if (fact.relocationDodge || (movement != null && movement.IsRelocating)) return;
                if (!Once(fact.rootId, "dodge")) return;
                bool longStep = OathIs(IkizKiymikKitDef.OathDash);
                rules.OnRealDodge(Time.time, fact.kind == CombatFactKind.LastMomentDodge,
                    longStep ? P("oath_dash_window_mult") : 1f, longStep ? P("oath_dash_range_mult") : 1f);
                RefreshStatus();
                break;
            case CombatFactKind.DamageTaken:
            case CombatFactKind.HeavyDamageTaken:
                rules.OnDamageTaken();
                RefreshStatus();
                break;
        }
    }

    // ================================================================ isabet: ikizleme
    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        ProcessHit(d, combat != null ? combat.CurrentAttackRoot : 0);
    }

    private void ProcessHit(PlayerAttackHitFeedbackData d, long rootId)
    {
        if (!layers.akort || d.enemy == null || d.healthDamage <= 0f) return;
        float now = Time.time;
        if (!rules.HasCharge(now)) return;
        if (d.attackId == lastTwinAttackId) return; // ayni saldirinin sonraki vuruslari (MultiHit) ikizlenmez
        float distance = Vector2.Distance(PlayerPos, d.enemy.transform.position);
        if (distance > rules.EffectiveRange) return;
        if (!Once(rootId, "twin")) return;
        bool lastMoment = rules.LastMoment;
        if (!rules.TryTwin(now, distance)) return;
        lastTwinAttackId = d.attackId;

        bool accentOath = OathIs(IkizKiymikKitDef.OathCadence) && d.isAccent;
        float share = IkizKiymikKitRules.TwinShare(P("akort_bonus"), lastMoment, P("akort_lastmoment_mult"), accentOath,
            P("oath_cadence_accent_bonus"));
        float damage = d.healthDamage * share;
        EnemyBase target = d.enemy;
        Hurt(target, damage);
        TwinCount++;
        LastTwinDamage = damage;
        Vector2 from = movement != null ? movement.DodgeStartPos : PlayerPos;
        Vector2 to = target.transform.position;
        Flash(from, to, KitFx.Cyan);
        KitFx.PlayNote(lastMoment ? 19 : 14, 0.3f);

        // Ses: Takip (T2+; Cift Nota'da vurgu kademe beklemez).
        if (layers.ses && (TierIndex >= P("ses_min_tier") || accentOath))
        {
            float follow = d.healthDamage * P("ses_follow");
            Schedule(P("ses_follow_delay"), () =>
            {
                if (target == null || target.IsDying || !Hurt(target, follow)) return;
                FollowCount++;
                LastFollowDamage = follow;
                Flash(PlayerPos, target.transform.position, KitFx.Violet);
            });
        }

        // Yemin: Taskin Kiymik (T3): en yakin ikinci dusmana sicrar.
        if (OathIs(IkizKiymikKitDef.OathOverdrive) && TierIndex >= P("oath_overdrive_tier"))
        {
            EnemyBase other = Nearest(InCircle(to, P("oath_overdrive_radius"), target), to);
            if (other != null)
            {
                float splash = d.healthDamage * P("oath_overdrive_share");
                if (Hurt(other, splash))
                {
                    SplashCount++;
                    LastSplashDamage = splash;
                    Flash(to, other.transform.position, KitFx.Violet);
                }
            }
        }
        RefreshStatus();
    }

    // ================================================================ aktif: Ikiz Gecis
    public override bool TryActivateAbility(float now)
    {
        if (!PlayerAlive) return false;
        Vector2 origin = PlayerPos;
        EnemyBase target = Nearest(InCone(origin, Aim, P("ability_range"), P("ability_cone")), origin);
        if (target == null)
        {
            Say("Önünde düşman yok", KitFx.Cyan);
            return false; // bekleme baslamaz
        }

        Vector2 tp = target.transform.position;
        Vector2 dir = tp - origin;
        dir = dir.sqrMagnitude < 0.0001f ? Aim : dir.normalized;
        Vector2 goal = tp + dir * P("ability_behind");
        Vector2 offset = KitFx.ClampToWalls(origin, goal - origin);
        Vector2 end = origin + offset;
        float pathLength = Mathf.Max(offset.magnitude, Vector2.Distance(origin, tp));

        victims.Clear();
        victims.AddRange(InLine(origin, dir, pathLength, P("ability_line_half_width")));
        if (!victims.Contains(target)) victims.Add(target);
        var struck = new List<EnemyBase>(victims);

        // S13/S19: gercek yer degistirme (ability_travel_time); dokunulmazlik yalniz bu hareket suresince (PlayerController).
        // Kesikler varista iner; duvar siniri yukarida (ClampToWalls) korunur.
        float travel = Mathf.Max(0f, P("ability_travel_time"));
        LastAbilityTravel = travel;
        LastAbilityVictims = 0;
        if (movement != null) movement.BeginRelocation(end, travel);
        else Relocate(end);
        KitArcFlash.Spawn(fxRoot, origin, dir, offset.magnitude, 2f, KitFx.Cyan, Mathf.Max(0.25f, travel), 0.9f);
        Say("İKİZ GEÇİŞ", KitFx.Cyan);
        KitFx.PlayNote(12, 0.3f);

        float damage = BaseHit * P("ability_damage");
        Schedule(travel, () =>
        {
            int hit = 0;
            for (int i = 0; i < struck.Count; i++) if (struck[i] != null && Hurt(struck[i], damage)) hit++;
            LastAbilityVictims = hit;

            // Ikinci kesik: ayni yol geri; bu arada hasar alinirsa duser (varistan sonra dokunulmazlik yok).
            Schedule(P("ability_second_delay"), () =>
            {
                int n = 0;
                for (int i = 0; i < struck.Count; i++) if (struck[i] != null && Hurt(struck[i], damage)) n++;
                if (n > 0) AbilitySecondCuts++;
                KitArcFlash.Spawn(fxRoot, end, -dir, offset.magnitude, 2f, KitFx.Violet, 0.25f, 0.9f);
                KitFx.PlayNote(17, 0.3f);
            }, false, true);
        });
        return true;
    }

    /// <summary>Oyuncuyu hedefin arkasina tasir (duvar kontrolu cagiranda: KitFx.ClampToWalls).</summary>
    private void Relocate(Vector2 end)
    {
        if (combat == null) return;
        Rigidbody2D rb = combat.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.position = end;
            rb.linearVelocity = Vector2.zero;
        }
        Transform t = combat.transform;
        t.position = new Vector3(end.x, end.y, t.position.z);
    }

    // ================================================================ yasam dongusu
    public override void Tick(float now)
    {
        if (rules.Tick(now)) RefreshStatus();
    }

    private void RefreshStatus()
    {
        string s = string.Empty;
        if (layers.akort)
        {
            float now = Time.time;
            s = rules.HasCharge(now) ? (rules.Charges > 1 ? "Kıymık ×" + rules.Charges : "Kıymık hazır") : "Kıymık";
            if (rules.MythicActive) s += " · Kesintisiz";
        }
        SetStatus(s);

        bool mythic = rules.MythicActive;
        if (mythic == shownMythic) return;
        shownMythic = mythic;
        if (PlayerObject != null) Say(mythic ? "KESİNTİSİZ KIYMIK" : "KIYMIK DURDU", mythic ? KitFx.Violet : KitFx.Cyan, 1.9f);
    }

    private static EnemyBase Nearest(List<EnemyBase> list, Vector2 from)
    {
        EnemyBase best = null;
        float bestD = float.PositiveInfinity;
        for (int i = 0; i < list.Count; i++)
        {
            EnemyBase e = list[i];
            if (e == null || e.IsDying) continue;
            float dd = ((Vector2)e.transform.position - from).sqrMagnitude;
            if (dd < bestD) { bestD = dd; best = e; }
        }
        return best;
    }

    private void Flash(Vector2 from, Vector2 to, Color color)
    {
        Vector2 d = to - from;
        float len = d.magnitude;
        if (len < 0.05f) return;
        KitArcFlash.Spawn(fxRoot, from, d / len, len, 2f, color, 0.2f, 0.85f);
    }

    public override void Dispose()
    {
        rules.Reset();
        victims.Clear();
        lastTwinAttackId = int.MinValue;
        shownMythic = false;
    }
}
