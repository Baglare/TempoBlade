using System;
using System.Collections.Generic;

/// <summary>
/// V3 P7 kalabalik rolleri (tasarim 6.2): baskici, kusatici, cezalandirici, alan kontrolcu, destekci. Roller dinamik
/// degisir (CombatDirector her gozlem araliginda yeniden dagitir); bekleyen dusmanlar rolune gore konum alir, korur,
/// yaklasir, aci degistirir. Rol tehdit butcesini ve adalet kuralini asmaz: yalniz puan ve konum tercihidir.
/// </summary>
public enum EncounterRole
{
    None = 0,
    /// <summary>Baskici: onden yaklasir, saldiri baskisini tasir.</summary>
    Pressure = 1,
    /// <summary>Kusatici: baskicinin yanindan aci degistirir (kacis yolunu kapatmadan).</summary>
    Flank = 2,
    /// <summary>Cezalandirici: orta mesafede bekler, gorunur aciklikta (toparlanma, zorunlu kilit) girer.</summary>
    Punisher = 3,
    /// <summary>Alan kontrolcu: menzilli / tuzakci; mesafeyi ve alani tutar.</summary>
    Zone = 4,
    /// <summary>Destekci: guclendirir ya da korur (kalkanli muhafiz menzilli yoldasin onunde durur).</summary>
    Support = 5,
}

/// <summary>Arketipin rol yatkinligi.</summary>
public enum RoleAffinity
{
    Melee = 0,
    /// <summary>Hizli cezalandirici (Assassin, Dasher): baskici olmayi sevmez.</summary>
    Fast = 1,
    Ranged = 2,
    Support = 3,
    /// <summary>Kalkanli muhafiz (Warden): korunacak menzilli / destek yoldas varsa destekci, yoksa baskici.</summary>
    Guardian = 4,
}

public struct RoleCandidate
{
    public int id;
    public RoleAffinity affinity;
    public float distance;
    /// <summary>Oyuncudan dusmana yon (derece).</summary>
    public float angle;
    /// <summary>Su an tehdit butcesinde kira tutuyor (saldiriyor).</summary>
    public bool attacking;
    public EncounterRole previous;
}

/// <summary>Rol sayilari (asistan varsayimi; oynanarak ayarlanir). Hepsi yeni alan.</summary>
[Serializable]
public class EncounterRoleRules
{
    /// <summary>Ayni anda baskici sayisi (kalabalik dalgada ayrica).</summary>
    public int pressureSlots = 1;
    public int pressureSlotsCrowd = 2;
    /// <summary>En cok bu kadar kusatici; fazlasi cezalandirici olur.</summary>
    public int flankSlots = 2;
    /// <summary>Onceki baskici, bu kadar birim daha uzak olsa da rolunu korur (titreme olmasin).</summary>
    public float stickinessDistance = 0.8f;
    /// <summary>Kusaticinin baskiciya gore aci farki (derece).</summary>
    public float flankOffsetDegrees = 100f;
    /// <summary>Bekleme halkasi carpani (saldiri menziline gore): kusatici / cezalandirici.</summary>
    public float flankRingScale = 1.35f;
    public float punisherRingScale = 1.9f;
    /// <summary>Muhafiz korudugu yoldasin bu kadar onunde (oyuncuya dogru) durur.</summary>
    public float guardAheadOfAlly = 1.2f;

    // Puan carpanlari (UtilityBrain.Score; 1 = etkisiz)
    public float pressureAttack = 1.2f;
    public float pressureNonAttack = 0.8f;
    public float punisherPunish = 1.6f;
    public float punisherOpening = 1.25f;
    public float punisherAttack = 0.75f;
    public float zoneRanged = 1.2f;
    public float supportNonAttack = 1.4f;
    public float supportAttack = 0.85f;
}

/// <summary>Saf rol dagitimi ve rolun puan / konum etkisi.</summary>
public static class RoleAssigner
{
    /// <summary>Kural verilmediginde (saf denemeler, direktorsuz) kod varsayilanlari; salt okunur kullanilir.</summary>
    public static readonly EncounterRoleRules Defaults = new EncounterRoleRules();

    public static RoleAffinity AffinityOf(EnemyArchetype a)
    {
        switch (a)
        {
            case EnemyArchetype.Assassin:
            case EnemyArchetype.Dasher: return RoleAffinity.Fast;
            case EnemyArchetype.Caster:
            case EnemyArchetype.Deadeye:
            case EnemyArchetype.Trapper:
            case EnemyArchetype.Kamikaze: return RoleAffinity.Ranged;
            case EnemyArchetype.Resonator:
            case EnemyArchetype.WardenLinker: return RoleAffinity.Support;
            case EnemyArchetype.Warden: return RoleAffinity.Guardian;
            default: return RoleAffinity.Melee;
        }
    }

    /// <summary>
    /// Roller: destek -> Destekci, menzilli -> Alan; muhafiz korunacak yoldas varsa Destekci. Yakin dovusculer (ve gerekirse
    /// hizlilar) arasindan saldiran ve en yakin olan Baskici (onceki baskici yapiskan), kalan yakin dovusculer Kusatici
    /// (flankSlots), fazlasi ve hizlilar Cezalandirici. Yakin dovusabilen biri varsa en az bir Baskici her zaman vardir.
    /// </summary>
    public static void Assign(IList<RoleCandidate> candidates, EncounterRoleRules r, bool crowd, Dictionary<int, EncounterRole> into)
    {
        into.Clear();
        if (candidates == null || candidates.Count == 0) return;
        r = r ?? Defaults;
        bool protectable = false;
        for (int i = 0; i < candidates.Count; i++)
            if (candidates[i].affinity == RoleAffinity.Ranged || candidates[i].affinity == RoleAffinity.Support) protectable = true;

        List<int> melee = new List<int>();
        List<int> fast = new List<int>();
        for (int i = 0; i < candidates.Count; i++)
        {
            RoleCandidate c = candidates[i];
            switch (c.affinity)
            {
                case RoleAffinity.Support: into[c.id] = EncounterRole.Support; break;
                case RoleAffinity.Ranged: into[c.id] = EncounterRole.Zone; break;
                case RoleAffinity.Guardian:
                    if (protectable) into[c.id] = EncounterRole.Support;
                    else melee.Add(i);
                    break;
                case RoleAffinity.Fast: fast.Add(i); break;
                default: melee.Add(i); break;
            }
        }

        int slots = Math.Max(1, crowd ? r.pressureSlotsCrowd : r.pressureSlots);
        List<int> pool = melee.Count > 0 ? melee : fast;
        pool.Sort((a, b) => PressureKey(candidates[a], r).CompareTo(PressureKey(candidates[b], r)));
        int given = 0;
        for (int k = 0; k < pool.Count && given < slots; k++, given++) into[candidates[pool[k]].id] = EncounterRole.Pressure;
        int flanks = 0;
        for (int k = 0; k < melee.Count; k++)
        {
            int id = candidates[melee[k]].id;
            if (into.ContainsKey(id)) continue;
            into[id] = flanks < Math.Max(0, r.flankSlots) ? EncounterRole.Flank : EncounterRole.Punisher;
            if (into[id] == EncounterRole.Flank) flanks++;
        }
        for (int k = 0; k < fast.Count; k++)
        {
            int id = candidates[fast[k]].id;
            if (!into.ContainsKey(id)) into[id] = EncounterRole.Punisher;
        }
    }

    /// <summary>Baskici siralamasi: saldiran once, sonra mesafe (onceki baskici stickinessDistance kadar onde sayilir).</summary>
    private static float PressureKey(RoleCandidate c, EncounterRoleRules r)
    {
        float d = c.distance;
        if (c.previous == EncounterRole.Pressure) d -= Math.Max(0f, r.stickinessDistance);
        return c.attacking ? d - 1000f : d;
    }

    /// <summary>Rolun hamle puan carpani (1 = etkisiz). Butceyi, adil uyariyi ve gecerlilik kurallarini degistirmez.</summary>
    public static float ScoreFactor(EncounterRole role, AttackDefinition m, bool playerRecovering, bool playerPunishLocked, EncounterRoleRules r)
    {
        if (m == null || role == EncounterRole.None) return 1f;
        r = r ?? Defaults;
        switch (role)
        {
            case EncounterRole.Pressure:
                return m.IsAttack ? r.pressureAttack : r.pressureNonAttack;
            case EncounterRole.Punisher:
                if (!m.IsAttack) return 1f;
                if (m.Has(AttackTag.Punish)) return r.punisherPunish;
                return playerRecovering || playerPunishLocked ? r.punisherOpening : r.punisherAttack;
            case EncounterRole.Zone:
                return m.IsAttack && (EnemyMoveLibrary.IsRangedMotion(m.motionIndex) || m.weight == ThreatWeight.Area) ? r.zoneRanged : 1f;
            case EncounterRole.Support:
                return m.IsAttack ? r.supportAttack : r.supportNonAttack;
            default:
                return 1f;
        }
    }

    /// <summary>Kusaticinin hedef acisi: baskicinin acisi +- flankOffset, kendi acisina yakin olan yan.</summary>
    public static float FlankAngle(float anchorAngle, float selfAngle, EncounterRoleRules r)
    {
        r = r ?? Defaults;
        float a = EscapeLanes.Normalize(anchorAngle + r.flankOffsetDegrees);
        float b = EscapeLanes.Normalize(anchorAngle - r.flankOffsetDegrees);
        return ThreatComplexity.AngleDiff(a, selfAngle) <= ThreatComplexity.AngleDiff(b, selfAngle) ? a : b;
    }

    /// <summary>Bekleme halkasinin carpani (saldiri menziline gore; 0 = varsayilan halka).</summary>
    public static float RingScale(EncounterRole role, EncounterRoleRules r)
    {
        r = r ?? Defaults;
        switch (role)
        {
            case EncounterRole.Flank: return r.flankRingScale;
            case EncounterRole.Punisher: return r.punisherRingScale;
            default: return 0f;
        }
    }

    /// <summary>Hedef aciya en cok maxStep derece yaklasir (en kisa yon).</summary>
    public static float StepToward(float selfAngle, float target, float maxStep)
    {
        float delta = EscapeLanes.Normalize(target - selfAngle + 180f) - 180f;
        if (Math.Abs(delta) > maxStep) delta = Math.Sign(delta) * maxStep;
        return EscapeLanes.Normalize(selfAngle + delta);
    }
}
