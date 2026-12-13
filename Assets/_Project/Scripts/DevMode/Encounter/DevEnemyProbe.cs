#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Salt okunur yansima: oynanis kodunda acik erisimcisi olmayan ozel alanlar (karar motoru durum makinesi, bekleme
/// siralari, tuzakci hedefi). Hicbir zaman yazmaz. Alan bulunamazsa (yeniden adlandirilmis) false doner; arayuz bunu
/// "Olculemedi" olarak gosterir.
/// </summary>
public static class DevReflect
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    private static readonly Dictionary<string, MemberInfo> cache = new Dictionary<string, MemberInfo>();

    private static MemberInfo Find(Type t, string name)
    {
        string key = t.FullName + "|" + name;
        if (cache.TryGetValue(key, out MemberInfo m)) return m;
        for (Type x = t; x != null && m == null; x = x.BaseType)
        {
            m = x.GetField(name, Flags);
            if (m == null) m = x.GetProperty(name, Flags);
        }
        cache[key] = m;
        return m;
    }

    public static bool TryGet<T>(object target, string name, out T value)
    {
        value = default;
        if (target == null) return false;
        if (target is UnityEngine.Object u && u == null) return false;
        MemberInfo m = Find(target.GetType(), name);
        object v;
        try
        {
            if (m is FieldInfo fi) v = fi.GetValue(target);
            else if (m is PropertyInfo pi && pi.CanRead) v = pi.GetValue(target);
            else return false;
        }
        catch { return false; }
        if (v is T t) { value = t; return true; }
        return false;
    }

    /// <summary>Sozluk anahtari iceriyor mu; varsa degerin bir float alanini (or. bekleme baslangici) okur.</summary>
    public static bool DictHas(object dict, int key, string valueField, out float fieldValue)
    {
        fieldValue = float.NaN;
        if (!(dict is IDictionary d) || !d.Contains(key)) return false;
        object v = d[key];
        if (v != null && valueField != null && TryGet(v, valueField, out float f)) fieldValue = f;
        return true;
    }
}

/// <summary>
/// Dusman inceleme okuyuculari (yalniz okur): karar motoru durumu, hareket hedefi, suren hamle, tehdit kaydi, direktor
/// kirasi, butce ve adalet bekleme siralari, karsilasma rolu. Normal oyunda (savas dahil) kullanilabilir.
/// </summary>
public static class DevEnemyProbe
{
    public static int Id(EnemyBase e) => e != null ? ThreatBridge.EntityId(e) : 0;

    public static string Name(EnemyBase e)
    {
        if (e == null) return "(yok)";
        string n = e.enemyData != null && !string.IsNullOrEmpty(e.enemyData.enemyName) ? e.enemyData.enemyName : e.name.Replace("(Clone)", "");
        return n + " #" + Id(e);
    }

    public static string ClassLabel(EnemyBase e)
    {
        if (e == null) return "";
        string c;
        switch (e.CombatClass)
        {
            case EnemyCombatClass.Boss: c = "boss"; break;
            case EnemyCombatClass.MiniBoss: c = "mini boss"; break;
            case EnemyCombatClass.Elite: c = "elit sınıf"; break;
            default: c = "normal"; break;
        }
        if (e.IsElite) c += " · elit (" + (e.ActiveEliteProfile != null ? e.ActiveEliteProfile.name : "?") + ")";
        EliteSeal s = EliteSeal.Of(e);
        if (s != null) c += " · Mühürlü (" + s.Keeper + ")";
        return c;
    }

    public static EnemyStateMachine Machine(EnemyBase e)
    {
        return e is EnemyBrain b && DevReflect.TryGet(b, "Machine", out EnemyStateMachine m) ? m : null;
    }

    public static EnemyLocomotion Motor(EnemyBase e)
    {
        return e is EnemyBrain b && DevReflect.TryGet(b, "Motor", out EnemyLocomotion m) ? m : null;
    }

    public static List<AttackDefinition> Moves(EnemyBase e)
    {
        return e is EnemyBrain b && DevReflect.TryGet(b, "Moves", out List<AttackDefinition> m) ? m : null;
    }

    public static string StateLabel(EnemyBrainState s)
    {
        switch (s)
        {
            case EnemyBrainState.Observe: return "Gözlem";
            case EnemyBrainState.Position: return "Konumlanma";
            case EnemyBrainState.Prepare: return "Hazırlık";
            case EnemyBrainState.Commit: return "Taahhüt";
            case EnemyBrainState.Recover: return "Toparlanma";
            case EnemyBrainState.Staggered: return "Sendeleme";
            case EnemyBrainState.Broken: return "Kırık";
            default: return "Ölü";
        }
    }

    /// <summary>
    /// Hareket hedefi: tuzakci kendi dolasma hedefini tutar (targetRoamPos); diger karar motorlari icin yuruyus motorunun
    /// son MoveTo hedefi (yalniz yakin karede cagrildiysa gecerli). source: hedefin nereden okundugu.
    /// </summary>
    public static bool MoveGoal(EnemyBase e, out Vector2 goal, out string source)
    {
        goal = default;
        source = "";
        if (e == null) return false;
        if (e is EnemyTrapper && DevReflect.TryGet(e, "targetRoamPos", out Vector2 roam))
        {
            goal = roam;
            source = "tuzakçı dolaşma hedefi";
            return true;
        }
        EnemyLocomotion m = Motor(e);
        if (m != null && m.LastGoalFrame >= 0 && Time.frameCount - m.LastGoalFrame <= 10)
        {
            goal = m.LastGoal;
            source = "yürüyüş hedefi (MoveTo)";
            return true;
        }
        source = m == null ? "yürüyüş motoru yok (eski düşman)" : "bu karelerde MoveTo yok (yönle yürüyor ya da duruyor)";
        return false;
    }

    public static List<TrapArea> TrapperTraps(EnemyBase e)
    {
        return e is EnemyTrapper && DevReflect.TryGet(e, "activeTraps", out List<TrapArea> t) ? t : null;
    }

    /// <summary>Tehdit butcesinin bekleme sirasinda mi (reddedilmis, hala isteyen); since = siraya girdigi an.</summary>
    public static bool BudgetWaiting(EnemyBase e, out float since)
    {
        since = float.NaN;
        CombatDirector d = CombatDirector.Instance;
        if (d == null || e == null || !DevReflect.TryGet(d.Budget, "waiting", out object w)) return false;
        return DevReflect.DictHas(w, Id(e), "since", out since);
    }

    /// <summary>StrikeFairness cizelgesi bu dusmanin dizisini erteliyor mu (bekleyenler listesinde).</summary>
    public static bool FairnessWaiting(EnemyBase e, out float since)
    {
        since = float.NaN;
        CombatDirector d = CombatDirector.Instance;
        if (d == null || e == null || !DevReflect.TryGet(d.Strikes, "waiting", out object w)) return false;
        return DevReflect.DictHas(w, Id(e), "since", out since);
    }

    public static bool ReflectionOk(out string missing)
    {
        var sb = new StringBuilder();
        CombatDirector d = CombatDirector.Instance;
        if (d != null && !DevReflect.TryGet(d.Budget, "waiting", out object _)) sb.Append("ThreatBudget.waiting ");
        if (d != null && !DevReflect.TryGet(d.Strikes, "waiting", out object _)) sb.Append("StrikeSchedule.waiting ");
        missing = sb.ToString();
        return missing.Length == 0;
    }

    public static float PlayerDistance(EnemyBase e)
    {
        PlayerCombat pc = DevEncounter.Player();
        return e != null && pc != null ? Vector2.Distance(e.transform.position, pc.transform.position) : float.NaN;
    }

    public static string ThreatLine(int threatId)
    {
        if (threatId == 0) return "yok";
        ThreatRecord r = CombatCore.Threats != null ? CombatCore.Threats.Get(threatId) : null;
        if (r == null) return "#" + threatId + " (defterde yok: silinmiş ya da süresi dolmuş)";
        return "#" + threatId + " " + r.info.weight + (r.info.isProjectile ? " mermi" : "") + (r.info.parryable ? " parry'lenir" : " parry'lenmez")
               + (r.info.dodgeable ? "" : " Dash'lenmez") + " · sonuç " + OutcomeLabel(r.outcome) + (string.IsNullOrEmpty(r.info.attackKey) ? "" : " · " + r.info.attackKey);
    }

    public static string OutcomeLabel(ThreatOutcome o)
    {
        switch (o)
        {
            case ThreatOutcome.Pending: return "bekliyor";
            case ThreatOutcome.Parried: return "Parry";
            case ThreatOutcome.PerfectParried: return "Perfect Parry";
            case ThreatOutcome.Dodged: return "Dash";
            case ThreatOutcome.LastMomentDodged: return "son an Dash";
            case ThreatOutcome.Clashed: return "Clash";
            case ThreatOutcome.BloodAccepted: return "Kanlı Kabul";
            case ThreatOutcome.Hit: return "İSABET";
            case ThreatOutcome.Expired: return "kimseye değmedi";
            case ThreatOutcome.Guarded: return "Gard";
            default: return o.ToString();
        }
    }

    /// <summary>Hamle kurallari: menzil, bekleme, kullanilabilirlik (yalniz okunur; karar fonksiyonu cagrilmaz).</summary>
    public static string MoveTable(EnemyBase e, int max = 10)
    {
        List<AttackDefinition> moves = Moves(e);
        EnemyStateMachine m = Machine(e);
        if (moves == null) return "Ölçülemedi: hamle listesi okunamadı (karar motoru değil ya da alan adı değişti).";
        float dist = PlayerDistance(e);
        var sb = new StringBuilder();
        int n = 0;
        foreach (AttackDefinition a in moves)
        {
            if (a == null) continue;
            if (n++ >= max) { sb.Append("…").Append(moves.Count - max).Append(" hamle daha"); break; }
            bool cd = m != null && m.OffCooldown(a.id, Time.time);
            bool inRange = !float.IsNaN(dist) && dist >= a.minRange && dist <= a.maxRange;
            string usable = e is EnemyBoss boss ? (boss.CanUseMoveNow(a.id) ? "uygun" : "koşulu yok") : "";
            sb.Append(a.id).Append(a.IsAttack ? "" : " (saldırı değil)")
              .Append(" · menzil ").Append(a.minRange.ToString("0.#")).Append('-').Append(a.maxRange.ToString("0.#")).Append(inRange ? " ✓" : " ✗")
              .Append(" · ").Append(m == null ? "bekleme ?" : cd ? "hazır" : "beklemede")
              .Append(usable.Length > 0 ? " · " + usable : "").Append('\n');
        }
        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>Tam inceleme satirlari (ad, deger).</summary>
    public static void Rows(EnemyBase e, List<KeyValuePair<string, string>> into)
    {
        into.Clear();
        if (e == null) return;
        void Add(string k, string v) => into.Add(new KeyValuePair<string, string>(k, v));
        Add("Sınıf", ClassLabel(e));
        Add("Can", e.CurrentHealth.ToString("0.#") + " / " + e.MaxHealth.ToString("0.#") + (e.IsDying ? " (ölüyor)" : ""));
        EnemyDefenseController def = e.Defense;
        if (def != null)
        {
            Add("Gard", def.HasGuard ? (def.GuardFill01 * 100f).ToString("0") + "%" + (def.IsGuardBroken ? " KIRIK" : def.IsGuarding ? " (gardda)" : "") : "gard yok");
            Add("Denge", def.CurrentStability.ToString("0.#") + " / " + def.MaxStability.ToString("0.#") + (def.IsBroken ? " KIRIK" : "")
                + (def.InDoubleBreakOpening ? " · çifte kırılma açıklığı" : ""));
        }
        Add("Sersem", e.IsStunned ? "evet" : "hayır");
        if (DevForced.IsForced(e, out string forced)) Add("ZORLANMIŞ", forced);
        float dist = PlayerDistance(e);
        Add("Oyuncuya mesafe", DevGui.F(dist, "0.00"));
        if (e is EnemyBrain b)
        {
            EnemyStateMachine m = Machine(e);
            string st = StateLabel(b.BrainState);
            if (m != null) st += " · " + (Time.time - m.StateStart).ToString("0.0") + " sn" + (m.StateEnd > Time.time ? " (bitiş +" + (m.StateEnd - Time.time).ToString("0.0") + ")" : "");
            Add("AI durumu", st);
            AttackDefinition a = b.ActiveMove;
            Add("Süren hamle", a == null ? "yok" : a.id + " · " + a.weight + " · erişim " + a.reach.ToString("0.##") + " · yay " + a.arcDegrees.ToString("0") + "° · hazırlık " + a.windup.ToString("0.##")
                + (string.IsNullOrEmpty(a.followUpId) ? "" : " → " + a.followUpId));
            Add("Hareket şekli", e.CurrentAttackMotion + (string.IsNullOrEmpty(e.CurrentAttackId) ? "" : " · " + e.CurrentAttackId));
            Add("Nişan", b.AimDirection.ToString("F2") + (b.IsSealed ? " · Kehanet mühürlü" : ""));
            if (DevReflect.TryGet(b, "RefusedByBudget", out bool refused)) Add("Son karar bütçeye takıldı", refused ? "evet" : "hayır");
            if (DevReflect.TryGet(b, "nextDecisionTime", out float next)) Add("Sonraki karar", next > Time.time ? "+" + (next - Time.time).ToString("0.00") + " sn" : "serbest");
            Add("UtilityBrain puanları", "Ölçülemedi: puanlar kararda hesaplanıp saklanmıyor (BrainContext özel); hamle tablosu aşağıda");
        }
        else Add("AI", "eski düşman (EnemyBrain değil): durum makinesi yok");
        Add("Hareket hedefi", MoveGoal(e, out Vector2 g, out string src) ? g.ToString("F2") + " · " + src + " · uzaklık " + Vector2.Distance(e.transform.position, g).ToString("0.00") : "— (" + src + ")");
        EnemyLocomotion mot = Motor(e);
        if (mot != null) Add("Hız", mot.Velocity.magnitude.ToString("0.00") + " birim/sn");
        Add("Tehdit", ThreatLine(e.CurrentThreatId));
        CombatDirector d = CombatDirector.Instance;
        if (d != null)
        {
            bool exempt = CombatDirector.IsExempt(e);
            string lease = d.Holds(e) ? "kira tutuyor" : "kira yok";
            if (BudgetWaiting(e, out float bs)) lease += " · bütçe sırasında " + (Time.time - bs).ToString("0.0") + " sn";
            Add("Direktör bütçesi", (exempt ? "muaf (boss) · " : "") + lease + " · boş " + d.Available + "/" + d.Budget.Capacity + " · saldıran " + d.Budget.Attackers(Time.time) + "/" + d.Budget.MaxAttackers);
            string fair = FairnessWaiting(e, out float fs) ? "ERTELENİYOR (" + (Time.time - fs).ToString("0.0") + " sn): dizi savunulamaz bulundu" : "ertelenmiyor";
            Add("StrikeFairness", fair + " · planlı darbe " + d.ProjectedStrikeCount(e));
            Add("Karşılaşma rolü", d.RoleOf(e) + " · yoğunluk " + d.Density + " · karşılaşma " + d.Encounter);
        }
        else Add("Direktör", "yok (oda kurulmamış)");
        Add("Yoğunluk ödül ölçeği", e.DensityRewardScale.ToString("0.##") + " · altın " + e.GoldOnDeath);
        EliteSeal seal = EliteSeal.Of(e);
        if (seal != null) Add("Mühür", seal.Keeper + " · saldırı " + seal.Attacks + " · yankı " + seal.Echoes + " · çekim " + seal.PulledMeters.ToString("0.0") + " m");
        if (e is EnemyTrapper)
        {
            List<TrapArea> traps = TrapperTraps(e);
            Add("Tuzaklar", traps == null ? "Ölçülemedi (alan okunamadı)" : traps.Count + " etkin");
        }
    }
}
#endif
