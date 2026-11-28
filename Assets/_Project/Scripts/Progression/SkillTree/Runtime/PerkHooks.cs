using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Perk istatistiklerinin tek okuma noktasi. Tuketici: PerkStats.Get(PerkStat.X). "Hangi perk acik" sorulmaz.
/// </summary>
public static class PerkStats
{
    public static float Get(PerkStat stat)
    {
        return PerkHooks.Stats.Resolve(stat, PerkHooks.EvaluateCondition, CombatCore.Now);
    }

    /// <summary>Sabit katki kumesi her degistiginde artar (onbellekleyen tuketiciler: ComboPatternTracker).</summary>
    public static int Version { get { return PerkHooks.Stats.Version; } }
}

/// <summary>
/// Skill tree calisma katmani (belge 12.1 "Proc Controller" ile uyumlu). Aktif perk listesi SkillTreeManager'dan gelir;
/// burada istatistik katkilari birlestirilir, veri tetikleyicileri ve ozel davranislar acilip kapanir.
/// Oyuncu/dovus kodu yalniz asagidaki "kancalar" bolumunu cagirir. Sonraki fazlar oyuncu koduna dokunmadan perk ekler.
/// Sahne/prefab kurulumu yoktur; durum statiktir, Play basinda sifirlanir.
/// </summary>
public static class PerkHooks
{
    public static readonly PerkStatSet Stats = new PerkStatSet();
    public static readonly PerkContext Context = new PerkContext();

    /// <summary>
    /// Ikincil kapsam: perk/jeton ciktisi Tempo verirken artar. TempoManager bu sirada kademe olgularini ikincil (depth 1)
    /// yayimlar; boylece perk Tempo'su XP'ye ya da baska bir perk'e birincil olgu olarak donmez.
    /// </summary>
    public static int SecondaryScope;

    private sealed class TriggerSlot
    {
        public string perkId;
        public PerkTriggerGate gate;
    }

    private static readonly List<string> activeIds = new List<string>();
    private static readonly List<TriggerSlot> triggers = new List<TriggerSlot>();
    private static readonly List<PerkBehaviour> behaviours = new List<PerkBehaviour>();
    private static readonly Dictionary<ActionKind, float> pendingRefund = new Dictionary<ActionKind, float>();
    private static readonly Dictionary<ActionKind, float> pendingRefundUntil = new Dictionary<ActionKind, float>();
    private static bool listening;

    public static event Action OnActivePerksChanged;

    public static IReadOnlyList<string> ActivePerkIds { get { return activeIds; } }
    public static bool IsActive(string perkId) { return activeIds.Contains(perkId); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        DetachBehaviours();
        behaviours.Clear();
        triggers.Clear();
        activeIds.Clear();
        pendingRefund.Clear();
        pendingRefundUntil.Clear();
        Stats.Clear();
        Context.Bind(null);
        SecondaryScope = 0;
        listening = false;
        OnActivePerksChanged = null;
    }

    private static void EnsureListening()
    {
        if (listening) return;
        listening = true;
        CombatCore.AddFactListener(HandleFact);
    }

    // ───────────────────────── etkinlestirme ─────────────────────────

    /// <summary>Aktif perk listesini uygular (SkillTreeManager cagirir). Ayni liste tekrar verilirse bir sey yapmaz.</summary>
    public static void SetActivePerks(IList<string> ids)
    {
        EnsureListening();
        List<string> next = new List<string>();
        if (ids != null)
            for (int i = 0; i < ids.Count; i++)
                if (PerkRegistry.Has(ids[i]) && !next.Contains(ids[i])) next.Add(ids[i]);

        if (SameSet(next, activeIds)) return;

        DetachBehaviours();
        behaviours.Clear();
        triggers.Clear();
        Stats.Clear();
        activeIds.Clear();
        activeIds.AddRange(next);

        for (int i = 0; i < activeIds.Count; i++)
        {
            PerkEntry e = PerkRegistry.Find(activeIds[i]);
            if (e == null) continue;
            if (e.stats != null)
                for (int s = 0; s < e.stats.Length; s++) Stats.Add(e.stats[s], e.id);
            if (e.triggers != null)
                for (int t = 0; t < e.triggers.Length; t++)
                    triggers.Add(new TriggerSlot { perkId = e.id, gate = new PerkTriggerGate(e.triggers[t]) });
            PerkBehaviour b = PerkBehaviours.Create(e.behaviour);
            if (b != null)
            {
                b.PerkId = e.id;
                behaviours.Add(b);
            }
        }
        AttachBehaviours();
        OnActivePerksChanged?.Invoke();
    }

    private static bool SameSet(List<string> a, List<string> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++) if (!b.Contains(a[i])) return false;
        return true;
    }

    /// <summary>Oyuncu dogdu (PlayerCombat.Start): davranislar yeni oyuncuyla yeniden kurulur.</summary>
    public static void BindPlayer(GameObject player)
    {
        EnsureListening();
        DetachBehaviours();
        Context.Bind(player);
        AttachBehaviours();
    }

    public static void UnbindPlayer(GameObject player)
    {
        if (Context.Player != player) return;
        DetachBehaviours();
        Context.Bind(null);
        AttachBehaviours();
    }

    private static void AttachBehaviours()
    {
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].Attach(Context); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    private static void DetachBehaviours()
    {
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].Detach(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Istatistik kosullari (PerkStatSet.Resolve icin).</summary>
    public static bool EvaluateCondition(PerkCondition c)
    {
        switch (c)
        {
            case PerkCondition.Always: return true;
            case PerkCondition.HighTempo: return Context.Tier >= 2;
            case PerkCondition.PeakTempo: return Context.Tier >= 3;
            case PerkCondition.LowHealth: return Context.Combat != null && Context.Health01 <= PerkStatTable.LowHealth01;
            case PerkCondition.AfterDash:
                return Context.Dashing || CombatCore.Now - Context.LastDashEnd <= PerkStatTable.AfterDashSeconds;
            default: return false;
        }
    }

    // ───────────────────────── olgular ve tetikleyiciler ─────────────────────────

    private static void HandleFact(CombatFact fact)
    {
        float now = fact.time;
        int tier = Context.Tier;
        for (int i = 0; i < triggers.Count; i++)
        {
            TriggerSlot slot = triggers[i];
            PerkTriggerEffect effect = slot.gate.Def.effect;
            // Sorgu etkileri olguyu isleyen sistem tarafindan sorulur (DefenseTempoBonus / CounterGainMult).
            if (effect == PerkTriggerEffect.DefenseTempoBonus || effect == PerkTriggerEffect.CounterGainMult) continue;
            if (!slot.gate.Accept(fact, tier, now)) continue;
            ApplyEventEffect(slot, fact, now);
        }

        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].OnFact(fact); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    private static void ApplyEventEffect(TriggerSlot slot, CombatFact fact, float now)
    {
        PerkTriggerDef d = slot.gate.Def;
        switch (d.effect)
        {
            case PerkTriggerEffect.OffenseTempo:
                Context.AddOffenseTempo(d.value);
                break;
            case PerkTriggerEffect.TimedStat:
                Stats.AddTimed(d.stat, d.value, now + Mathf.Max(0f, d.duration), slot.perkId);
                break;
            case PerkTriggerEffect.CooldownRefundFraction:
                QueueRefund(d.cooldown, d.value, now);
                break;
        }
    }

    /// <summary>
    /// Bekleme iadesi: bekleme henuz baslamadiysa (Dash suruyor; bekleme eylem bitince baslar) kisa sure bekletilir,
    /// basladiginda CooldownLedger.ReduceFraction ile uygulanir (alt sinir + iade siniri).
    /// </summary>
    private static void QueueRefund(ActionKind kind, float fraction, float now)
    {
        if (kind == ActionKind.None || fraction <= 0f) return;
        float prev;
        pendingRefund.TryGetValue(kind, out prev);
        pendingRefund[kind] = Mathf.Max(prev, fraction); // ust uste binmez
        pendingRefundUntil[kind] = now + 1.5f;
        FlushRefunds(now);
    }

    private static readonly List<ActionKind> refundScratch = new List<ActionKind>();

    private static void FlushRefunds(float now)
    {
        if (pendingRefund.Count == 0) return;
        refundScratch.Clear();
        foreach (var kv in pendingRefund) refundScratch.Add(kv.Key);
        CooldownLedger ledger = CombatCore.Actions.Cooldowns;
        for (int i = 0; i < refundScratch.Count; i++)
        {
            ActionKind k = refundScratch[i];
            string key = CooldownLedger.KeyOf(k);
            if (ledger.Remaining(key, now) > 0f)
            {
                ledger.ReduceFraction(key, pendingRefund[k], now);
                pendingRefund.Remove(k);
                pendingRefundUntil.Remove(k);
            }
            else if (now > pendingRefundUntil[k])
            {
                pendingRefund.Remove(k);
                pendingRefundUntil.Remove(k);
            }
        }
    }

    // ───────────────────────── kancalar (oyuncu / dovus kodu cagirir) ─────────────────────────

    /// <summary>Her kare (SkillTreeManager.Update).</summary>
    public static void Tick(float now, float dt)
    {
        FlushRefunds(now);
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].Tick(now, dt); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Yeni oda (sahne yuklendi): tetikleyici sayaclari, sureli katkilar ve davranislarin oda durumu sifirlanir.</summary>
    public static void RoomStarted()
    {
        for (int i = 0; i < triggers.Count; i++) triggers[i].gate.Reset();
        Stats.ClearTimed();
        pendingRefund.Clear();
        pendingRefundUntil.Clear();
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].OnRoomStarted(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    public static void DashStarted(Vector2 direction)
    {
        Context.Dashing = true;
        for (int i = 0; i < behaviours.Count; i++) behaviours[i].OnDashStarted(direction);
    }

    public static void DashEnded()
    {
        Context.Dashing = false;
        Context.LastDashEnd = CombatCore.Now;
        for (int i = 0; i < behaviours.Count; i++) behaviours[i].OnDashEnded();
    }

    public static void ParryResolved(ParryEventData data)
    {
        for (int i = 0; i < behaviours.Count; i++) behaviours[i].OnParryResolved(data);
    }

    public static void ClashResolved(GameObject player, EnemyBase enemy, ClashBand band)
    {
        if (player != null && Context.Player != null && player != Context.Player) return;
        for (int i = 0; i < behaviours.Count; i++) behaviours[i].OnClashResolved(enemy, band);
    }

    public static void TierChanged(int fromTier, int toTier, bool primary)
    {
        for (int i = 0; i < behaviours.Count; i++) behaviours[i].OnTierChanged(fromTier, toTier, primary);
    }

    /// <summary>Saldiri baslarken: istatistik carpanlari + davranislarin degistiricileri.</summary>
    public static PerkAttackInfo ModifyAttack(long rootId, bool combined, bool dashStrike, bool heavy)
    {
        PerkAttackInfo info = new PerkAttackInfo
        {
            rootId = rootId, combined = combined, dashStrike = dashStrike, heavy = heavy,
            windupMult = PerkStats.Get(PerkStat.AttackWindupMult) * PerkStats.Get(PerkStat.PostDashAttackWindupMult),
            recoveryMult = PerkStats.Get(PerkStat.AttackRecoveryMult),
            damageMult = PerkStats.Get(PerkStat.DirectDamageMult),
        };
        for (int i = 0; i < behaviours.Count; i++) behaviours[i].ModifyAttack(ref info);
        if (dashStrike) info.windupMult = 1f; // atilma vurusunun hareketi hazirlik suresine bagli: kisaltilmaz
        return info;
    }

    /// <summary>Dogrudan isabet: hasar yuku kurulmadan once.</summary>
    public static PerkHitInfo ModifyHit(EnemyBase enemy, long rootId, bool firstHitOnTarget)
    {
        PerkHitInfo info = new PerkHitInfo
        {
            enemy = enemy, rootId = rootId, firstHitOnTarget = firstHitOnTarget,
            healthDamageMult = 1f,
            stabilityMult = PerkStats.Get(PerkStat.BalanceDamageMult),
        };
        for (int i = 0; i < behaviours.Count; i++) behaviours[i].ModifyHit(ref info);
        return info;
    }

    /// <summary>Saldirinin ilk gercek isabetinden sonra, saldiri basina bir kez: ek saldiri Tempo'su.</summary>
    public static float HitTempoBonus(long rootId)
    {
        float sum = 0f;
        for (int i = 0; i < behaviours.Count; i++) sum += behaviours[i].HitTempoBonus(rootId);
        return sum;
    }

    public static float ModifyIncomingDamage(float amount, int threatId)
    {
        PerkIncomingDamage info = new PerkIncomingDamage { amount = amount * PerkStats.Get(PerkStat.IncomingDamageMult), threatId = threatId };
        for (int i = 0; i < behaviours.Count; i++) behaviours[i].ModifyIncomingDamage(ref info);
        return Mathf.Max(0f, info.amount);
    }

    /// <summary>Savunma olgusunun ek Tempo'su (TempoManager olgu basina bir kez sorar; Savunma Butcesinden gecer).</summary>
    public static float DefenseTempoBonus(CombatFact fact)
    {
        float sum = 0f;
        int tier = Context.Tier;
        for (int i = 0; i < triggers.Count; i++)
        {
            TriggerSlot slot = triggers[i];
            if (slot.gate.Def.effect != PerkTriggerEffect.DefenseTempoBonus) continue;
            if (slot.gate.Accept(fact, tier, fact.time)) sum += slot.gate.Def.value;
        }
        for (int i = 0; i < behaviours.Count; i++) sum += behaviours[i].DefenseTempoBonus(fact);
        return Mathf.Max(0f, sum);
    }

    /// <summary>Karsilik Gucu kazanc carpani (PlayerCombat olgu basina bir kez sorar).</summary>
    public static float CounterGainMult(CombatFact fact)
    {
        float m = PerkStats.Get(PerkStat.CounterGainMult);
        int tier = Context.Tier;
        for (int i = 0; i < triggers.Count; i++)
        {
            TriggerSlot slot = triggers[i];
            if (slot.gate.Def.effect != PerkTriggerEffect.CounterGainMult) continue;
            if (slot.gate.Accept(fact, tier, fact.time)) m *= slot.gate.Def.value;
        }
        for (int i = 0; i < behaviours.Count; i++) m *= behaviours[i].CounterGainMult(fact);
        return Mathf.Clamp(m, 0f, 2f);
    }
}
