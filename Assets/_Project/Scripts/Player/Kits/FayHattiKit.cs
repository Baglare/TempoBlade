using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fay Hatti kiti ("fay_hatti", K20): tek rakibe israrla biriken fay baskisi.
/// Akort Fay Baskisi (Nadir) / Ses Artci (Destansi) / Yemin + Fay Kirilmasi (Efsanevi) / Kirik Zemin (Mitik).
/// Durum makinesi saf FayHattiFault'tadir; butun sayilar FayHattiKitDef'te. Butun ek hasar ikincil ve oyuncuya aittir
/// (Hurt); kit Tempo, XP ya da bekleme yazmaz. Tetikler yalniz gercek isabet, savurus sonu ve birincil Parry olgusudur.
/// </summary>
public sealed class FayHattiKit : WeaponKitBehaviour
{
    private readonly FayHattiFault fault = new FayHattiFault();
    private readonly List<EnemyBase> riftTargets = new List<EnemyBase>();
    private EnemyBase faultEnemy;
    private int firstHitAttackId = int.MinValue;
    private EnemyBase firstHitEnemy;
    private bool mythicActive;
    private bool abilityPending;
    private bool shownArtciReady;

    public override string KitId => WeaponKitCatalog.FayHatti;

    // ───────────── test ve arayuz (salt okunur) ─────────────
    /// <summary>Fay baskisi (0 = fay yok).</summary>
    public int Pressure => fault.Pressure;
    /// <summary>Fay hedefi (yoksa null).</summary>
    public EnemyBase FaultTarget => fault.TargetId != 0 ? faultEnemy : null;
    /// <summary>Ses (S12): fay hedefine inecek sonraki agir isabet artci dogurur (adi eski olcum kodu icin korunur).</summary>
    public bool HeavyArmed => fault.ArtciReady(layers.ses, TierIndex, Mathf.RoundToInt(P("ses_min_tier")), Mathf.RoundToInt(P("ses_min_pressure")));
    /// <summary>Aclik (Kirik Zemin) acik.</summary>
    public bool MythicActive => mythicActive;
    /// <summary>Fay Kirilmasi hazirlikta.</summary>
    public bool AbilityPending => abilityPending;
    /// <summary>Su anki baski siniri (Derin Fay Yemini dahil).</summary>
    public int MaxPressureNow => Mathf.Max(1, Mathf.RoundToInt(P("akort_max_pressure"))
        + (OathIs(FayHattiKitDef.OathOverdrive) ? Mathf.RoundToInt(P("oath_overdrive_extra_pressure")) : 0));
    /// <summary>Son Akort bonusunun can hasari (test).</summary>
    public float LastAkortBonus { get; private set; }
    /// <summary>Son artci ek hasari (test).</summary>
    public float LastArtciBonus { get; private set; }
    /// <summary>Son Kirik Zemin ek hasari (test).</summary>
    public float LastMythicBonus { get; private set; }
    /// <summary>Akort bonusu, artci ve Kirik Zemin vurusu sayaclari (test).</summary>
    public int AkortCount { get; private set; }
    public int ArtciCount { get; private set; }
    public int MythicCount { get; private set; }
    /// <summary>Son Fay Kirilmasinin vurdugu rakip sayisi ve bosaltilan baski (test).</summary>
    public int LastRiftHits { get; private set; }
    public int LastRiftReleased { get; private set; }
    public bool Disposed { get; private set; }

    private float Window => P("akort_window");

    protected override void OnInitialized()
    {
        RefreshStatus();
    }

    protected override void OnLayersChanged(KitLayers old)
    {
        if (!layers.akort) ClearFault();
        UpdateMythic();
        RefreshStatus();
    }

    // ───────────────────────── Akort / Ses / Aclik ─────────────────────────
    public override void HandleAttackHit(PlayerAttackHitFeedbackData d)
    {
        // Gardin yuttugu darbe (can hasari yok) gercek isabet degildir: baski biriktirmez, Artci'yi harcamaz.
        if (!layers.akort || d.enemy == null || d.healthDamage <= 0f) return;
        float now = Time.time;
        if (firstHitAttackId != d.attackId)
        {
            firstHitAttackId = d.attackId;
            firstHitEnemy = d.enemy;
        }

        int gain = OathIs(FayHattiKitDef.OathCadence) && d.isAccent ? Mathf.RoundToInt(P("oath_cadence_accent_gain")) : 1;
        FayHattiFault.HitResult r = fault.RegisterHit(ThreatBridge.EntityId(d.enemy), d.attackId, now, Window, MaxPressureNow, gain);
        if (r.newTarget) faultEnemy = d.enemy;
        if (!r.counted) return;

        long root = combat != null ? combat.CurrentAttackRoot : 0;

        // Akort: biriken baski (bu vurustan ONCEKI) kadar ek hasar ve denge.
        float share = FayHattiFault.BonusShare(r.pressureBefore, P("akort_per_pressure"));
        float stab = FayHattiFault.BonusShare(r.pressureBefore, P("akort_stability_per_pressure"));
        if ((share > 0f || stab > 0f) && Once(root, "akort"))
        {
            LastAkortBonus = d.healthDamage * share;
            AkortCount++;
            Hurt(d.enemy, LastAkortBonus, d.healthDamage * stab);
            if (r.pressureAfter >= 2) KitFx.PlayNote(10 + Mathf.Min(r.pressureAfter, 6), 0.25f);
        }

        if (d.isHeavyHit)
        {
            // Ses (S12): T2+ ve baski esikteyken her uygun agir isabet artci dogurur (saldiri basina bir).
            if (FayHattiFault.ArtciTriggers(layers.ses, TierIndex, Mathf.RoundToInt(P("ses_min_tier")), true, r.counted,
                    r.pressureAfter, Mathf.RoundToInt(P("ses_min_pressure"))) && Once(root, "artci"))
            {
                float sesShare = TierIndex >= 3 ? P("ses_heavy_bonus_t3") : P("ses_heavy_bonus");
                LastArtciBonus = d.healthDamage * sesShare;
                ArtciCount++;
                Hurt(d.enemy, LastArtciBonus, d.healthDamage * P("ses_heavy_stability"));
                KitFx.Text(d.enemy.transform.position + Vector3.up * 1.2f, "ARTÇI", KitFx.Violet, 6f);
            }
            UpdateMythic();
            if (mythicActive && Once(root, "kirikZemin"))
            {
                LastMythicBonus = d.healthDamage * P("mythic_heavy_bonus");
                MythicCount++;
                Hurt(d.enemy, LastMythicBonus, d.healthDamage * P("mythic_heavy_stability"));
            }
        }
        UpdateMythic();
        RefreshStatus();
    }

    public override void HandleSwingFinished(PlayerSwingResult r)
    {
        if (!layers.akort || fault.TargetId == 0) return;
        if (!r.anyHit)
        {
            // Iska: fay kapanir (bos savurus yuk vermez, baskiyi da korumaz).
            ClearFault();
        }
        else if (!fault.HitThisAttack(r.attackId))
        {
            // Saldiri fay hedefini vurmadi: baski yeni rakipte bastan baslar.
            EnemyBase next = firstHitAttackId == r.attackId ? firstHitEnemy : null;
            fault.Retarget(next != null && !next.IsDying ? ThreatBridge.EntityId(next) : 0, r.attackId, Time.time);
            faultEnemy = fault.TargetId != 0 ? next : null;
        }
        UpdateMythic();
        RefreshStatus();
    }

    public override void HandleFact(CombatFact fact)
    {
        if (!layers.akort || !OathIs(FayHattiKitDef.OathParry)) return;
        if (fact.kind != CombatFactKind.Parry && fact.kind != CombatFactKind.PerfectParry) return;
        if (!Once(fact.rootId, "fayBekcisi")) return;
        int parriedId = fact.enemyId;
        if (parriedId == 0 && fact.subject is EnemyBase parried) parriedId = ThreatBridge.EntityId(parried);
        if (parriedId == 0) return; // kimin savusturuldugu bilinmiyorsa baska rakibin fayi beslenmez
        if (fault.AddDefensePressure(parriedId, Time.time, Window, MaxPressureNow, Mathf.RoundToInt(P("oath_parry_gain"))))
        {
            if (PlayerObject != null) KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "FAY BEKÇİSİ", KitFx.Cyan, 5.5f);
            UpdateMythic();
            RefreshStatus();
        }
    }

    public override void Tick(float now)
    {
        if (!layers.akort) return;
        bool changed = false;
        if (fault.TargetId != 0 && (faultEnemy == null || faultEnemy.IsDying || !faultEnemy.IsAlive))
        {
            ClearFault();
            changed = true;
        }
        if (fault.Expire(now, Window))
        {
            faultEnemy = null;
            changed = true;
        }
        // Tempo kademesi olaysiz degisir: "Artci hazir" durum satiri kademe dususunde de guncellensin.
        bool ready = HeavyArmed;
        if (ready != shownArtciReady) { shownArtciReady = ready; changed = true; }
        if (changed)
        {
            UpdateMythic();
            RefreshStatus();
        }
    }

    // ───────────────────────── Fay Kirilmasi ─────────────────────────
    public override bool TryActivateAbility(float now)
    {
        if (!layers.ability || abilityPending || PlayerObject == null) return false;
        Vector2 aim = Aim;
        if (InLine(PlayerPos, aim, P("ability_length"), P("ability_half_width")).Count == 0)
        {
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "Yarık boş", KitFx.Cyan, 5f);
            return false; // bekleme baslamaz
        }
        abilityPending = true;
        KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.6f, "FAY KIRILMASI", KitFx.Violet, 7f);
        KitFx.PlayNote(5, 0.3f);
        // Taahhut: hazirlikta Dash ya da hasar kesigi dusurur (bekleme yine harcanmistir).
        Schedule(P("ability_windup"), () => FireRift(aim), cancelOnDodge: true, cancelOnHurt: true);
        RefreshStatus();
        return true;
    }

    private void FireRift(Vector2 aim)
    {
        abilityPending = false;
        if (!PlayerAlive) { RefreshStatus(); return; }
        Vector2 origin = PlayerPos;
        float length = P("ability_length");
        float half = P("ability_half_width");
        riftTargets.Clear();
        riftTargets.AddRange(InLine(origin, aim, length, half));
        riftTargets.Sort((a, b) => ((Vector2)a.transform.position - origin).sqrMagnitude.CompareTo(((Vector2)b.transform.position - origin).sqrMagnitude));
        int max = Mathf.Max(1, Mathf.RoundToInt(P("ability_max_targets")));
        if (riftTargets.Count > max) riftTargets.RemoveRange(max, riftTargets.Count - max);

        float baseHit = BaseHit;
        int released = 0;
        EnemyBase faultNow = FaultTarget;
        int hits = 0;
        for (int i = 0; i < riftTargets.Count; i++)
        {
            EnemyBase e = riftTargets[i];
            float damage = baseHit * P("ability_damage");
            if (e == faultNow && released == 0)
            {
                released = fault.Release();
                faultEnemy = null;
                damage += baseHit * P("ability_per_pressure") * released;
            }
            if (Hurt(e, damage)) hits++;
        }
        LastRiftHits = hits;
        LastRiftReleased = released;
        riftTargets.Clear();

        float arc = Mathf.Clamp(2f * Mathf.Atan2(half, Mathf.Max(0.1f, length)) * Mathf.Rad2Deg, 2f, 30f);
        KitArcFlash.Spawn(fxRoot, origin, aim, length, arc, KitFx.Violet, 0.35f, 0.9f);
        KitFx.PlayNote(released > 0 ? 17 : 12, 0.35f);
        UpdateMythic();
        RefreshStatus();
    }

    protected override void OnPendingCancelled()
    {
        if (!abilityPending) return;
        abilityPending = false;
        if (PlayerObject != null) KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.4f, "Kırılma düştü", KitFx.Cyan, 5f);
        RefreshStatus();
    }

    // ───────────────────────── yardimcilar ─────────────────────────
    private void ClearFault()
    {
        fault.Reset();
        faultEnemy = null;
    }

    /// <summary>Kirik Zemin: baski esikte ya da ustundeyken acik. Yalniz bu guc kapanir/acilir.</summary>
    private void UpdateMythic()
    {
        bool want = layers.mythic && fault.TargetId != 0 && fault.Pressure >= Mathf.RoundToInt(P("mythic_min_pressure"));
        if (want == mythicActive) return;
        mythicActive = want;
        if (PlayerObject != null)
            KitFx.Text(PlayerObject.transform.position + Vector3.up * 1.9f, want ? "KIRIK ZEMİN" : "ZEMİN KAPANDI", want ? KitFx.Violet : KitFx.Cyan, 6f);
    }

    private void RefreshStatus()
    {
        string s = string.Empty;
        if (layers.akort) s = fault.Pressure > 0 ? "Fay ×" + fault.Pressure : "Fay";
        if (HeavyArmed) s += " · Artçı hazır";
        if (mythicActive) s += " · Kırık Zemin";
        if (abilityPending) s += " · Kırılma";
        SetStatus(s);
    }

    public override void Dispose()
    {
        ClearFault();
        riftTargets.Clear();
        firstHitEnemy = null;
        firstHitAttackId = int.MinValue;
        mythicActive = false;
        abilityPending = false;
        Disposed = true;
    }
}
