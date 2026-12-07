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

    /// <summary>
    /// Cevre tehlikesi kapsami: tuzak/zemin hasari oyuncuya uygulanirken artar (TrapArea). Tehditsiz hasarin
    /// tuzaktan mi, baska yoldan mi (bedel, kendi hasari) geldigini perk'ler buradan ayirir.
    /// </summary>
    public static int HazardScope;

    /// <summary>
    /// Perk kaynaklarinin (enerji, Irade...) arayuz verisi: ad, doluluk, renk. Sahibi davranis ekler, her kare doluluk
    /// yazar ve kapaninca cikarir. Arayuz bu listeyi okuyup cizebilir; oynanis bu listeye bakmaz.
    /// </summary>
    public static readonly List<PerkResourceMeter> ResourceMeters = new List<PerkResourceMeter>();

    private sealed class TriggerSlot
    {
        public string perkId;
        public PerkTriggerGate gate;
    }

    private static readonly List<string> activeIds = new List<string>();
    private static readonly List<TriggerSlot> triggers = new List<TriggerSlot>();
    private static readonly List<PerkBehaviour> behaviours = new List<PerkBehaviour>();
    // Perk agacindan bagimsiz ek davranislar (Muhurdar armaganlari, kosu ici): her yeniden kurulumda listeye eklenir.
    private static readonly List<PerkBehaviour> extras = new List<PerkBehaviour>();

    /// <summary>
    /// Ek davranislari degistirir (SealBoonRun). Perk ornekleri yeniden kurulmaz: yalniz eski ekler cikar, yeniler girer.
    /// Listede kalan ek de yerinde kalir: sokulup yeniden baglanmaz, durumu (sayac, bekleyen etki, isaret) surer
    /// (kaynak kod incelemesi K06). Eskiden butun davranislar sokulup baglaniyor, her muhur odulunde perk'lerin de
    /// OnDisable/OnEnable'i calisiyordu.
    /// </summary>
    public static void SetExtraBehaviours(IList<PerkBehaviour> list)
    {
        EnsureListening();
        // Cikan ek: sok. Kalan ve perk ornekleri: dokunma.
        for (int i = 0; i < extras.Count; i++)
        {
            PerkBehaviour old = extras[i];
            if (list != null && list.Contains(old)) continue;
            try { old.Detach(); }
            catch (Exception e) { Debug.LogException(e); }
        }
        // Sira korunur: perk'ler once, ekler listenin sirasiyla sonda.
        for (int i = 0; i < extras.Count; i++) behaviours.Remove(extras[i]);
        extraScratch.Clear();
        extraScratch.AddRange(extras);
        extras.Clear();
        if (list != null)
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && !extras.Contains(list[i])) extras.Add(list[i]);
        behaviours.AddRange(extras);
        // Yeni giren ek: bagla.
        for (int i = 0; i < extras.Count; i++)
        {
            if (extraScratch.Contains(extras[i])) continue;
            try { extras[i].Attach(Context); }
            catch (Exception e) { Debug.LogException(e); }
        }
        extraScratch.Clear();
    }
    private static readonly List<PerkBehaviour> extraScratch = new List<PerkBehaviour>();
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
        extras.Clear();
        triggers.Clear();
        activeIds.Clear();
        pendingRefund.Clear();
        pendingRefundUntil.Clear();
        Stats.Clear();
        Context.Bind(null);
        SecondaryScope = 0;
        HazardScope = 0;
        ResourceMeters.Clear();
        GuardUtil.ClearScratch();
        runWatch.Reset();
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

    /// <summary>
    /// Aktif perk listesini uygular (SkillTreeManager cagirir). Ayni liste tekrar verilirse bir sey yapmaz; stateChanged
    /// (baska kayit yuklendi) ise ayni liste de yeniden kurulur: onceki kaydin enerjisi, sureli katkisi tasinmaz.
    /// </summary>
    public static void SetActivePerks(IList<string> ids, bool stateChanged = false)
    {
        EnsureListening();
        List<string> next = new List<string>();
        if (ids != null)
            for (int i = 0; i < ids.Count; i++)
                if (PerkRegistry.Has(ids[i]) && !next.Contains(ids[i])) next.Add(ids[i]);

        if (!stateChanged && SameSet(next, activeIds)) return;

        activeIds.Clear();
        activeIds.AddRange(next);
        RebuildBehaviours(false);
        OnActivePerksChanged?.Invoke();
    }

    /// <summary>
    /// Davranis ornekleri, tetikleyiciler ve istatistikler etkin listeden YENIDEN kurulur (yeni ornekler: ornek alanlarindaki
    /// butun zaman damgalari taze). runStart: yeni run; taze orneklere Attach'tan once OnRunStarted bildirilir.
    /// </summary>
    private static void RebuildBehaviours(bool runStart)
    {
        DetachBehaviours();
        behaviours.Clear();
        triggers.Clear();
        Stats.Clear();
        GuardUtil.ClearScratch();
        // Kapanan perk'in bekletilen bekleme iadesi yeni kuruluma uygulanmaz (respec, uzmanlasma, form, kayit).
        pendingRefund.Clear();
        pendingRefundUntil.Clear();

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
        // Gizli sinerjiler: iki uzmanlasmasi da etkin en az bir sinerji varsa tek ortak davranis (perk degil).
        if (HiddenSynergyCatalog.AnyActive(activeIds))
            behaviours.Add(new HiddenSynergyBehaviour { PerkId = HiddenSynergyBehaviour.BehaviourId });
        behaviours.AddRange(extras); // Muhurdar armaganlari: kosu durumu SealBoonRun'da, ornekler korunur
        if (runStart)
            for (int i = 0; i < behaviours.Count; i++)
            {
                try { behaviours[i].OnRunStarted(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        AttachBehaviours();
    }

    // Run degisimi (EdgeRunState nesnesi ya da Epoch): perk seti ayni kalsa bile onceki run'in ornek zaman damgalari tasinmaz.
    private static readonly RunEpochWatcher runWatch = new RunEpochWatcher();

    /// <summary>Oda basinda: run degistiyse davranislar yeniden kurulur (OnRunStarted). Degismediyse bir sey yapmaz.</summary>
    private static void CheckRunChanged()
    {
        EdgeRunState st = EdgeRun.State;
        if (!runWatch.Changed(st, st != null ? st.Epoch : 0)) return;
        RebuildBehaviours(true);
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

    /// <summary>
    /// Davranislarin bekleme iadesi istegi (veri tetikleyicisiyle ayni yol): bekleme suresinin "fraction" orani geri verilir;
    /// 1 = alt sinira kadar yenile. CooldownLedger'in alt siniri ve iade siniri her zaman gecerlidir.
    /// </summary>
    public static void RequestCooldownRefund(ActionKind kind, float fraction)
    {
        QueueRefund(kind, Mathf.Clamp01(fraction), CombatCore.Now);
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
        CheckRunChanged(); // yeni run: taze davranis ornekleri (onceki run'in bekleme/kilit damgalari tasinmaz)
        GuardUtil.ClearScratch(); // statik gecici liste eski odanin dusmanlarini tasimaz
        for (int i = 0; i < triggers.Count; i++) triggers[i].gate.Reset();
        Stats.ClearTimed();
        pendingRefund.Clear();
        pendingRefundUntil.Clear();
        CrossPulseRuntime.ResetRoom();
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].OnRoomStarted(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    public static void DashStarted(Vector2 direction)
    {
        Context.Dashing = true;
        Context.DashSerial++;
        for (int i = 0; i < behaviours.Count; i++) behaviours[i].OnDashStarted(direction);
    }

    public static void DashEnded()
    {
        Context.Dashing = false;
        Context.LastDashEnd = CombatCore.Now;
        for (int i = 0; i < behaviours.Count; i++) behaviours[i].OnDashEnded();
    }

    /// <summary>Dash bir engele carpip kesildi (PlayerController.PerformDashStep). progress01: gecen sure orani.</summary>
    public static void DashBlocked(bool byEnemy, float progress01)
    {
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].OnDashBlocked(byEnemy, Mathf.Clamp01(progress01)); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Oyuncunun yansittigi mermi duvara/engele carpti (Projectile).</summary>
    public static void ReflectedProjectileBlocked(Vector2 point, long reflectRoot)
    {
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].OnReflectedProjectileBlocked(point, reflectRoot); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Son gercek isabetin kontrol etkisine baglanabilecegi sure (sn).</summary>
    public const float ControlHitLinkSeconds = 0.35f;
    /// <summary>Davranislarin kisaltmasindan sonra (onleme haric) kontrol suresinin alt siniri: istatistikli surenin bu orani.</summary>
    public const float ControlFloor01 = 0.25f;

    /// <summary>
    /// Oyuncuya kontrol etkisi uygulanmadan once (PlayerController): istatistik carpanlari zaten uygulanmistir. Davranislar
    /// onleyebilir (prevented) ya da kisaltabilir; kisaltma ControlFloor01'in altina inemez. Can hasari bu yoldan gecmez.
    /// Donen bilgide prevented true ise etki uygulanmaz. Uygulanan etkinin bitisi Context.LastControlEnd'e yazilir.
    /// </summary>
    public static PerkControlInfo ModifyControl(PerkControlKind kind, float duration, Vector2 knockback, bool interruptActions)
    {
        float now = CombatCore.Now;
        int threatId = now - Context.LastHitTime <= ControlHitLinkSeconds ? Context.LastHitThreatId : 0;
        ThreatRecord r = threatId != 0 ? CombatCore.Threats.Get(threatId) : null;
        PerkControlInfo info = new PerkControlInfo
        {
            kind = kind, duration = duration, knockback = knockback, interruptActions = interruptActions,
            threatId = threatId, heavy = r != null && r.info.weight != ThreatWeight.Light,
        };
        float baseDuration = duration;
        float baseKnock = knockback.magnitude;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].ModifyControl(ref info); }
            catch (Exception e) { Debug.LogException(e); }
            if (info.prevented) break;
        }
        if (info.prevented)
        {
            info.duration = 0f;
            info.knockback = Vector2.zero;
            info.interruptActions = false;
            return info;
        }
        info.duration = Mathf.Max(info.duration, baseDuration * ControlFloor01);
        float k = info.knockback.magnitude;
        if (baseKnock > 0.0001f && k < baseKnock * ControlFloor01)
            info.knockback = knockback * ControlFloor01;
        if (info.duration > 0f) Context.LastControlEnd = Mathf.Max(Context.LastControlEnd, now + info.duration);
        return info;
    }

    /// <summary>
    /// V3 P9 (tasarim 4.2, 13.1; plan karari 3): zorunlu cezalandirma kilidine acik kontrol direnci. Istatistik
    /// (PunishResistAdd: P02 basarili savunma sonrasi) ve davranislar (Azim H23/H26, Celik P24, Kemik Kabuk I23, ozler) en
    /// buyugu; tavan ActionRules.maxPunishResist01. Dengeli Clash ve kaynagi bilinmeyen ceza 0. Tempo, genel hiz ve iade bu
    /// yoldan gelmez: kilit sinirli kisalir, silinmez.
    /// </summary>
    public static float PunishResist01(PunishSource source, long rootId)
    {
        if (!PunishResistMath.Resistible(source)) return 0f;
        float b = 0f;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { b = Mathf.Max(b, behaviours[i].PunishResist01(source, rootId)); }
            catch (Exception e) { Debug.LogException(e); }
        }
        return PunishResistMath.Combine(PerkStats.Get(PerkStat.PunishResistAdd), b, CombatCore.Actions.Rules.maxPunishResist01);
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
    /// <summary>
    /// Perk kaynakli Tempo'yu ikincil kapsamda verir (kademe olgusu ikincil: XP yok; Hazne tasmasi yok). Kokeni verilen
    /// dusman: kademe olgusu yine onun kimligini tasir ama depth 1'dir.
    /// </summary>
    public static void AddSecondaryTempo(float amount, EnemyBase origin)
    {
        if (amount <= 0f || TempoManager.Instance == null) return;
        SecondaryScope++;
        try { TempoManager.Instance.AddTempoFrom(amount, origin); }
        finally { SecondaryScope--; }
    }

    public static float HitTempoBonus(long rootId)
    {
        float sum = 0f;
        for (int i = 0; i < behaviours.Count; i++) sum += behaviours[i].HitTempoBonus(rootId);
        return sum;
    }

    private static readonly List<float> incomingReductions = new List<float>(8);

    public static float ModifyIncomingDamage(float amount, int threatId) { return ModifyIncomingDamage(amount, threatId, null); }

    /// <summary>
    /// Gelen hasarin TEK birlesim yeri (inceleme 4, madde 3): istatistik carpani (Kabuk, ozler, melez, O09 tahliye, C16/C18
    /// korumasi, kirilganlik), davranislarin azaltmalari (Siginak H06/H07/H09/H10, Kizil Zirh I07, Guvenli Adim H12) ve dis
    /// azaltmalar (Nabiz Durus jetonu) EffectMath.ResolveIncoming ile bir kez birlesir; toplam azaltma %75 tavanli. Olumcul
    /// darbe kurtarmasi (H10) birlesik sonuctan SONRA sorulur: oldurmeyecek bir darbe run hakkini harcamaz.
    /// </summary>
    public static float ModifyIncomingDamage(float amount, int threatId, IList<float> externalReductions)
    {
        incomingReductions.Clear();
        PerkIncomingDamage info = new PerkIncomingDamage { amount = Mathf.Max(0f, amount), threatId = threatId, reductions = incomingReductions };
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].ModifyIncomingDamage(ref info); }
            catch (Exception e) { Debug.LogException(e); }
        }
        if (externalReductions != null)
            for (int i = 0; i < externalReductions.Count; i++) info.AddReduction(externalReductions[i]);
        info.amount = EffectMath.ResolveIncoming(Mathf.Max(0f, amount), PerkStats.Get(PerkStat.IncomingDamageMult), incomingReductions);
        info.reductions = null;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].ModifyLethalDamage(ref info); }
            catch (Exception e) { Debug.LogException(e); }
        }
        incomingReductions.Clear();
        Context.LastHitThreatId = threatId;
        Context.LastHitTime = CombatCore.Now;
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

    // ───────────────────────── F6 kancalari: Tempo, iyilestirme, dusman ─────────────────────────

    /// <summary>
    /// Tempo kaybi uygulanmadan once (TempoManager): davranislar kaybin bir kismini karsilayabilir (Hazne rezervi vb.).
    /// Donen deger uygulanacak kayiptir (0..amount); kayip hicbir zaman artmaz ve Tempo kazancina donmez.
    /// </summary>
    public static float ModifyTempoLoss(float amount, TempoChangeCause cause)
    {
        if (amount <= 0f || behaviours.Count == 0) return Mathf.Max(0f, amount);
        float a = amount;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].ModifyTempoLoss(ref a, cause); }
            catch (Exception e) { Debug.LogException(e); }
        }
        return Mathf.Clamp(a, 0f, amount);
    }

    /// <summary>Birincil Tempo kazanci tavani asti (TempoManager): tasan miktar. Ikincil kapsamda (perk/jeton Tempo'su) cagrilmaz.</summary>
    public static void TempoOverflow(float overflow)
    {
        if (overflow <= 0f || SecondaryScope > 0) return;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].OnTempoOverflow(overflow); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Iyilestirme uygulanmadan once (PlayerCombat.Heal). missing: tavana kadar eksik can. Sonuc negatif olmaz.</summary>
    public static float ModifyHeal(float amount, float missing)
    {
        if (behaviours.Count == 0) return amount;
        float a = amount;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].ModifyHeal(ref a, Mathf.Max(0f, missing)); }
            catch (Exception e) { Debug.LogException(e); }
        }
        return Mathf.Max(0f, a);
    }

    /// <summary>Iyilestirilebilecek can tavani: azami can eksi muhurlu kapasite (en cok azami canin %60'i muhurlenir).</summary>
    public static float HealCeiling(float maxHealth)
    {
        float sealedHp = 0f;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { sealedHp = Mathf.Max(sealedHp, behaviours[i].SealedHealth()); }
            catch (Exception e) { Debug.LogException(e); }
        }
        return Mathf.Max(maxHealth * 0.4f, maxHealth - sealedHp);
    }

    /// <summary>Dusman saldiri tehdidi acildi (ThreatBridge.IssueMelee / IssueMove).</summary>
    public static void EnemyThreatIssued(EnemyBase enemy, int threatId)
    {
        if (enemy == null || threatId == 0 || behaviours.Count == 0) return;
        ThreatRecord r = CombatCore.Threats.Get(threatId);
        bool heavy = r != null && r.info.weight != ThreatWeight.Light;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].OnEnemyThreatIssued(enemy, threatId, heavy); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Dusmanin denge yenilenme carpani (EnemyDefenseController). Tavanli: 0.25..1.</summary>
    public static float EnemyBalanceRegenMult(EnemyBase enemy)
    {
        if (enemy == null || behaviours.Count == 0) return 1f;
        float m = 1f;
        for (int i = 0; i < behaviours.Count; i++) m *= behaviours[i].EnemyBalanceRegenMult(enemy);
        return Mathf.Clamp(m, 0.25f, 1f);
    }

    /// <summary>Dusman yeni hamleye baslarken (EnemyBrain): hedef izlemeden kesilecek sn. Tavanli 0..0.3.</summary>
    public static float EnemyTrackingCut(EnemyBase enemy)
    {
        if (enemy == null || behaviours.Count == 0) return 0f;
        float cut = 0f;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { cut = Mathf.Max(cut, behaviours[i].EnemyTrackingCut(enemy)); }
            catch (Exception e) { Debug.LogException(e); }
        }
        return Mathf.Clamp(cut, 0f, 0.3f);
    }

    // ───────────────────────── Edge ikinci dalga kancalari (Olcu, Nabiz, yenilenme, direktor) ─────────────────────────

    /// <summary>Saldiri baslarken Olcu vurgu cozumu (ComboPatternTracker). Perk'ler sirayla degistirir.</summary>
    public static void ResolveAccent(ComboPatternTracker tracker, float now, ref PerkAccentResolution res)
    {
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].ResolveAccent(tracker, now, ref res); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Nabiz halkasi adim atti (PulseRingController): ates eden jetonun ek guc carpani. Tavanli 0.5..1.6.</summary>
    public static float HeartStepped(PulseHeart heart, PulseStep step, EnemyBase target)
    {
        if (behaviours.Count == 0) return 1f;
        float m = 1f;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { m *= behaviours[i].HeartStepped(heart, step, target); }
            catch (Exception e) { Debug.LogException(e); }
        }
        return Mathf.Clamp(m, 0.5f, 1.6f);
    }

    /// <summary>Halka adim atmadan once: siradaki Es yuvasi atlansin mi (PulseRingController).</summary>
    public static bool HeartSkipRest(PulseHeart heart, int lapIndex)
    {
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { if (behaviours[i].HeartSkipRest(heart, lapIndex)) return true; }
            catch (Exception e) { Debug.LogException(e); }
        }
        return false;
    }

    /// <summary>Dusmanin gard yenilenme carpani (EnemyDefenseController). Tavanli: 0.25..1.</summary>
    public static float EnemyGuardRegenMult(EnemyBase enemy)
    {
        if (enemy == null || behaviours.Count == 0) return 1f;
        float m = 1f;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { m *= behaviours[i].EnemyGuardRegenMult(enemy); }
            catch (Exception e) { Debug.LogException(e); }
        }
        return Mathf.Clamp(m, 0.25f, 1f);
    }

    /// <summary>Savas direktorunun saldirgan tavanindan dusulecek miktar (CombatDirector; en cok 1, en az 1 saldirgan kalir).</summary>
    public static int DirectorAttackerReduction()
    {
        int r = 0;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { r = Mathf.Max(r, behaviours[i].DirectorAttackerReduction()); }
            catch (Exception e) { Debug.LogException(e); }
        }
        return Mathf.Clamp(r, 0, 1);
    }

    // ───────────────────────── dalga 2 genel kancalari (alternatif hedef, takas, mermi, pencere) ─────────────────────────

    /// <summary>
    /// Dusman taahhut ONCESI saldiri hazirligindayken (EnemyBrain): oyuncu yerine nisan alinacak nokta. Ilk dogru donen
    /// davranis gecerli. Taahhut edilmis saldiriya hic sorulmaz.
    /// </summary>
    public static bool EnemyAlternativeTarget(EnemyBase enemy, float reach, bool ranged, bool begin, out Vector2 point)
    {
        point = Vector2.zero;
        if (enemy == null || behaviours.Count == 0) return false;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { if (behaviours[i].EnemyAlternativeTarget(enemy, reach, ranged, begin, out point)) return true; }
            catch (Exception e) { Debug.LogException(e); }
        }
        point = Vector2.zero;
        return false;
    }

    /// <summary>Alternatif noktaya nisanli saldiri taahhut edildi (EnemyBrain).</summary>
    public static void EnemyCommittedAtAlternativeTarget(EnemyBase enemy, Vector2 point, bool ranged)
    {
        if (enemy == null) return;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].OnEnemyCommittedAtAlternativeTarget(enemy, point, ranged); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Alternatif noktaya nisanli yakin dovus saldirisi o noktaya gercekten ulasti (EnemyBrain, etkin evre).</summary>
    public static void EnemyStrikeReachedAlternativeTarget(EnemyBase enemy)
    {
        if (enemy == null) return;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].OnEnemyStrikeReachedAlternativeTarget(enemy); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Alternatif noktaya nisanli yakin dovus saldirisi temas etmeden bitti / kesildi (EnemyBrain).</summary>
    public static void EnemyAlternativeStrikeEnded(EnemyBase enemy)
    {
        if (enemy == null) return;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].OnEnemyAlternativeStrikeEnded(enemy); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Savunulmamis dusman mermisi bu kare bir parca katetti (Projectile, BossProjectile).</summary>
    public static void EnemyProjectileMoved(EnemyBase source, Vector2 from, Vector2 to)
    {
        if (source == null || behaviours.Count == 0) return;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { behaviours[i].OnEnemyProjectileMoved(source, from, to); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }

    /// <summary>Dusman bu hamleyi su an secemez mi (EnemyBrain karar ani). Tek saldirili dusmanda cagiran sormaz.</summary>
    public static bool EnemyMoveSuppressed(EnemyBase enemy, string moveId)
    {
        if (enemy == null || string.IsNullOrEmpty(moveId) || behaviours.Count == 0) return false;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { if (behaviours[i].EnemyMoveSuppressed(enemy, moveId)) return true; }
            catch (Exception e) { Debug.LogException(e); }
        }
        return false;
    }

    /// <summary>Kabul edilmis Dash yerine yer degistirme (PlayerController.BeginDashAction). Ilk dogru donen gecerli.</summary>
    public static bool TryRelocateDash(Vector2 from, Vector2 moveInput, out Vector2 to)
    {
        to = from;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { if (behaviours[i].TryRelocateDash(from, moveInput, out to)) return true; }
            catch (Exception e) { Debug.LogException(e); }
        }
        to = from;
        return false;
    }

    /// <summary>Kusursuz Parry penceresi tehdit basina eki (ParrySystem). En buyugu, tavanli 0..PerfectWindowBonusCap.</summary>
    public const float PerfectWindowBonusCap = 0.03f;

    public static float PerfectParryWindowBonus(int threatId)
    {
        if (threatId == 0 || behaviours.Count == 0) return 0f;
        float b = 0f;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { b = Mathf.Max(b, behaviours[i].PerfectParryWindowBonus(threatId)); }
            catch (Exception e) { Debug.LogException(e); }
        }
        return Mathf.Clamp(b, 0f, PerfectWindowBonusCap);
    }

    /// <summary>Yansitilan mermi yakalanir mi (Projectile.Deflect). true: cagiran mermiyi yok eder.</summary>
    public static bool TryCaptureDeflectedProjectile(GameObject projectile, float damage, long reflectRoot, GameObject source)
    {
        if (projectile == null) return false;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { if (behaviours[i].TryCaptureDeflectedProjectile(projectile, damage, reflectRoot, source)) return true; }
            catch (Exception e) { Debug.LogException(e); }
        }
        return false;
    }

    /// <summary>Savunulmamis dusman mermisi oyuncuya isabet etmek uzere (Projectile). true: cagiran mermiyi hasarsiz yok eder.</summary>
    public static bool TryInterceptProjectile(GameObject projectile, int threatId, float damage)
    {
        if (projectile == null) return false;
        for (int i = 0; i < behaviours.Count; i++)
        {
            try { if (behaviours[i].TryInterceptProjectile(projectile, threatId, damage)) return true; }
            catch (Exception e) { Debug.LogException(e); }
        }
        return false;
    }
}

/// <summary>Bir perk kaynaginin arayuz verisi (PerkHooks.ResourceMeters). Sahibi doluluk ve durumu her kare yazar.</summary>
public sealed class PerkResourceMeter
{
    public string perkId;
    /// <summary>Oyuncuya gorunen ad (Turkce).</summary>
    public string name;
    public float fill01;
    public Color color = Color.white;
    /// <summary>Kaynak su an ozel bir durumda (tam dolu bekliyor, etkin hal suruyor...).</summary>
    public bool highlighted;
}
