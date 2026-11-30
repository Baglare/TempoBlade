using System.Collections.Generic;
using UnityEngine;

// Iblis agaci: Baskalasim uzmanlasmasi (I22-I26). Beden degisimi su an YER TUTUCUDUR (VFX/Visual3D/HeroMutationPlaceholder:
// ayni iskelete calisma aninda ilkel parcalar + malzeme tonu); gercek model/uzuv/zirh calismasi sonraki sanat dalgasidir.

/// <summary>
/// Baskalasim ortak davranisi (ilk acik ornek surucu).
///  I22 Uyanan Beden: anlamli basarili Iblis eylemleri donusum enerjisi ve aile agirligi biriktirir (Vurgu, dogrudan isabet
///      -> Yirtici; Kanli Kabul, Clash -> Kemik; Golge Atilmasi, kacinma -> Golge). Savunma kazanci dusman saldirisi basina
///      bir kez; iska, kendi bedeli ve ikincil etki enerji vermez. Baskin aile histerezisle (MutationBody).
///  I23 Kemik Kabuk: Kemik baskinken agir kontrol etkilerinin suresi/itmesi kisalir (alt sinir PerkHooks.ControlFloor01).
///  I24 Yirtici Uzuvlar: Yirtici baskinken saldirilarin (atilma vurusu haric) GERCEK erisimi artar: ek PlayerCombat'in
///      prosedurel hasar yayina gider ve gorunen saldiri yayi ayni eki tasir; pence yer tutucusu da ekle olceklenir.
///  I25 Golge Damarlari: Golge baskinken hareket hizi ve farkli tur gecis esikleri (alt sinirlar korunur), Dash sonrasi
///      saldiri hazirligi kisalir (PostDashAttackWindupMult alt siniri 0.7).
///  I26 Ilkel Iblis: tam enerjide Form Yetenegi tusuna dokunus 9 sn doruk: baskin aile guclenir, ikinci ailenin ilk asama
///      etkisinin yarisi eklenir; enerjiyi yakar; bitince 18 sn kilit (enerji tavani 50). T4'u beslemez (Tempo vermez).
/// </summary>
public sealed class EdgeMetamorphPerk : PerkBehaviour
{
    private static readonly List<EdgeMetamorphPerk> live = new List<EdgeMetamorphPerk>();
    private static readonly PerkResourceMeter ui = new PerkResourceMeter { perkId = "I22", name = "Dönüşüm", color = new Color(0.7f, 0.15f, 0.25f) };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { live.Clear(); }

    private readonly MutationBody body = new MutationBody();
    private readonly PrimeDemon prime = new PrimeDemon { duration = PerkRegistry.I26Seconds, lockout = PerkRegistry.I26Lockout };
    private float hitReadyAt = float.NegativeInfinity;
    private HeroMutationPlaceholder visual;

    private bool Driver { get { return live.Count > 0 && live[0] == this; } }
    private static bool Has(string id) { return PerkHooks.IsActive(id); }
    private static EdgeMetamorphPerk DriverInstance { get { return live.Count > 0 ? live[0] : null; } }

    public static bool PrimeActive { get { EdgeMetamorphPerk d = DriverInstance; return d != null && d.prime.Active; } }
    public static bool CanPrime { get { EdgeMetamorphPerk d = DriverInstance; return d != null && Has("I26") && d.prime.CanStart(d.body.IsFull, d.body.Dominant != MutationFamily.None, CombatCore.Now); } }
    public static float Energy01 { get { EdgeMetamorphPerk d = DriverInstance; return d != null ? d.body.Fill01 : 0f; } }

    protected override void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
        if (!Driver) return;
        if (!PerkHooks.ResourceMeters.Contains(ui)) PerkHooks.ResourceMeters.Add(ui);
        visual = Ctx != null ? HeroMutationPlaceholder.EnsureFor(Ctx.Player) : null;
    }

    protected override void OnDisable()
    {
        bool wasDriver = Driver;
        live.Remove(this);
        if (wasDriver)
        {
            if (visual != null) visual.Hide();
            visual = null;
            ClearStats();
            if (prime.Active) { prime.Stop(CombatCore.Now); body.ClampToLockedCap(); }
        }
        if (live.Count == 0) PerkHooks.ResourceMeters.Remove(ui);
    }

    private int Stage { get { return prime.Active ? 3 : body.Stage; } }
    private MutationFamily Secondary { get { return prime.Active ? body.Secondary : MutationFamily.None; } }

    private static bool Owns(MutationFamily f)
    {
        switch (f)
        {
            case MutationFamily.Carapace: return Has("I23");
            case MutationFamily.Predator: return Has("I24");
            case MutationFamily.Shadow: return Has("I25");
            default: return false;
        }
    }

    // ───────────────────────── enerji (I22) ─────────────────────────

    public override void OnFact(CombatFact fact)
    {
        if (!Driver || !EdgeFx.Real(fact) || Ctx == null || !Has("I22")) return;
        float now = fact.time;
        bool locked = prime.Locked(now);
        switch (fact.kind)
        {
            case CombatFactKind.AccentLanded:
                body.Gain(MutationFamily.Predator, PerkRegistry.I22Accent, now, locked);
                break;
            case CombatFactKind.HitLanded:
                if (Ctx.Combat == null || fact.rootId != Ctx.Combat.CurrentAttackRoot || fact.magnitude <= 0f || now < hitReadyAt) return;
                hitReadyAt = now + PerkRegistry.I22HitIcd;
                body.Gain(MutationFamily.Predator, PerkRegistry.I22Hit, now, locked);
                break;
            case CombatFactKind.BloodAccept:
            case CombatFactKind.ClashWon:
            case CombatFactKind.ClashOverwhelm:
                if (CombatCore.Facts.TryConsume(fact.rootId, "edgeI22"))
                    body.Gain(MutationFamily.Carapace, PerkRegistry.I22Defense, now, locked);
                break;
            case CombatFactKind.ClashEven:
                if (CombatCore.Facts.TryConsume(fact.rootId, "edgeI22"))
                    body.Gain(MutationFamily.Carapace, PerkRegistry.I22Even, now, locked);
                break;
            case CombatFactKind.ShadowLungeHit:
                body.Gain(MutationFamily.Shadow, PerkRegistry.I22Shadow, now, locked);
                break;
            case CombatFactKind.LastMomentDodge:
                if (CombatCore.Facts.TryConsume(fact.rootId, "edgeI22"))
                    body.Gain(MutationFamily.Shadow, PerkRegistry.I22Shadow, now, locked);
                break;
            case CombatFactKind.Dodge:
                if (CombatCore.Facts.TryConsume(fact.rootId, "edgeI22"))
                    body.Gain(MutationFamily.Shadow, PerkRegistry.I22Dodge, now, locked);
                break;
        }
    }

    // ───────────────────────── etkiler (I23-I26) ─────────────────────────

    public override void ModifyControl(ref PerkControlInfo info)
    {
        if (!Driver || info.prevented || !info.heavy) return;
        float m = 1f;
        if (body.Dominant == MutationFamily.Carapace && Owns(MutationFamily.Carapace)) m = MutationEffects.ControlMult(Stage);
        else if (Secondary == MutationFamily.Carapace && Owns(MutationFamily.Carapace)) m = MutationEffects.Half(MutationEffects.ControlMult(1));
        if (m >= 1f) return;
        info.duration *= m;
        info.knockback *= m;
    }

    /// <summary>
    /// V3 P9 I23 Kemik Kabuk: agir cezalandirma kilidine (Perfect Parry'lenme, ezici Clash, kirilan gard) kontrol direnciyle
    /// ayni olcude sinirli direnc (tavan maxPunishResist01; kilit silinmez).
    /// </summary>
    public override float PunishResist01(PunishSource source, long rootId)
    {
        if (!Driver || !PunishResistMath.IsHeavy(source)) return 0f;
        float m = 1f;
        if (body.Dominant == MutationFamily.Carapace && Owns(MutationFamily.Carapace)) m = MutationEffects.ControlMult(Stage);
        else if (Secondary == MutationFamily.Carapace && Owns(MutationFamily.Carapace)) m = MutationEffects.Half(MutationEffects.ControlMult(1));
        return Mathf.Clamp01(1f - m);
    }

    private float ReachAdd()
    {
        if (body.Dominant == MutationFamily.Predator && Owns(MutationFamily.Predator)) return MutationEffects.ReachAdd(Stage);
        if (Secondary == MutationFamily.Predator && Owns(MutationFamily.Predator)) return MutationEffects.ReachAdd(1) * 0.5f;
        return 0f;
    }

    public override void ModifyAttack(ref PerkAttackInfo info)
    {
        if (!Driver || info.dashStrike) return; // atilma vurusunun hareketi silah verisine bagli: erisim degismez
        float reach = ReachAdd();
        if (reach > 0f) info.reachAdd += reach; // saldiri basinda bir kez: savurus ortasinda degismez
        if (prime.Active && body.Dominant == MutationFamily.Predator && Owns(MutationFamily.Predator))
            info.damageMult *= MutationEffects.PredatorDamage(3);
    }

    private void ApplyStats()
    {
        int stage = Stage;
        float move = 1f, shift = 0f, postDash = 1f;
        if (Owns(MutationFamily.Shadow))
        {
            if (body.Dominant == MutationFamily.Shadow)
            {
                move = MutationEffects.MoveMult(stage);
                shift = MutationEffects.CrossShift(stage);
                postDash = MutationEffects.PostDashWindup(stage);
            }
            else if (Secondary == MutationFamily.Shadow)
            {
                move = MutationEffects.Half(MutationEffects.MoveMult(1));
                shift = MutationEffects.CrossShift(1) * 0.5f;
            }
        }
        EdgeStats.Set(PerkStat.MoveSpeedMult, move, "I25.move");
        EdgeStats.Set(PerkStat.CrossKindWindowShiftAdd, shift, "I25.shift");
        EdgeStats.Set(PerkStat.PostDashAttackWindupMult, postDash, "I25.postDash");
    }

    private static void ClearStats()
    {
        EdgeStats.Clear(PerkStat.MoveSpeedMult, "I25.move");
        EdgeStats.Clear(PerkStat.CrossKindWindowShiftAdd, "I25.shift");
        EdgeStats.Clear(PerkStat.PostDashAttackWindupMult, "I25.postDash");
    }

    public override void Tick(float now, float dt)
    {
        if (!Driver) return;
        if (prime.Active)
        {
            body.Drain(prime.BurnPerSecond(body.capacity) * dt);
            if (prime.Tick(now, body.Energy) && Ctx != null) EdgeWave.Popup(Ctx.Player, "İLKEL İBLİS SÖNDÜ", TempoUITheme.TextDim, 4.5f);
        }
        // Kilit basladigi anda (ve kilit boyunca) enerji kilit tavaninda: doruk bonusu kilide tasinmaz (inceleme 4, madde 10).
        if (prime.Locked(now)) body.ClampToLockedCap();
        body.Tick(dt, now, prime.Active);
        ApplyStats();

        MutationFamily dom = body.Dominant;
        int stage = Stage;
        if (visual == null && Ctx != null && Ctx.Player != null) visual = HeroMutationPlaceholder.EnsureFor(Ctx.Player);
        if (visual != null)
        {
            // Yalniz sahip olunan ailenin bedeni gorunur (I22 tek basina enerji biriktirir, beden degismez).
            int shownDom = Owns(dom) ? (int)dom : 0;
            MutationFamily sec = Secondary;
            visual.Show(shownDom, shownDom != 0 ? stage : 0, Owns(sec) ? (int)sec : 0, ReachAdd(), prime.Active);
        }

        ui.fill01 = body.Fill01;
        ui.highlighted = prime.Active || (body.IsFull && Has("I26") && !prime.Locked(now));
        ui.name = prime.Active ? "İlkel İblis" : (dom == MutationFamily.None ? "Dönüşüm" : "Dönüşüm · " + FamilyName(dom));
    }

    public static string FamilyName(MutationFamily f)
    {
        switch (f)
        {
            case MutationFamily.Carapace: return "Kemik Kabuk";
            case MutationFamily.Predator: return "Yırtıcı Uzuvlar";
            case MutationFamily.Shadow: return "Gölge Damarları";
            default: return string.Empty;
        }
    }

    public override void OnRoomStarted()
    {
        if (!Driver) return;
        if (prime.Active) { prime.Stop(CombatCore.Now); body.ClampToLockedCap(); }
        body.Reset(); // beden odaya aittir: yeni odada enerji yeniden toplanir
        hitReadyAt = float.NegativeInfinity;
    }

    // ───────────────────────── elle yetenek (Form Yetenegi tusu) ─────────────────────────

    /// <summary>I26 Ilkel Iblis: tam enerjide baslar. Basariliysa true.</summary>
    public static bool TryPrime()
    {
        EdgeMetamorphPerk d = DriverInstance;
        if (d == null || !Has("I26") || d.Ctx == null) return false;
        if (!d.prime.TryStart(d.body.IsFull, d.body.Dominant != MutationFamily.None, CombatCore.Now)) return false;
        EdgeWave.Popup(d.Ctx.Player, "İLKEL İBLİS", TempoUITheme.Crimson, 7f);
        EdgeFx.Cue(d.Ctx.Player, -14, 0.3f, 3);
        return true;
    }
}
