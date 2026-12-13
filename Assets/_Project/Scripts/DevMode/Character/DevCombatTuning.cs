#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Savas kategorisinin gecici dengeleme kaynaklari: gercek parametreleri DevTuning defterine kaydeder.
///  - "code:*"            DevCodeParams.All (BladeClash statikleri, dusman saldiri sirasi, sahnedeki TempoManager)
///  - "asset:CombatCoreRules/*" CombatCore.Rules (Resources/CombatCoreRules; asset yoksa canli kod varsayilani nesnesi)
///  - "asset:GameFeel/*"  Resources/GameFeel (GameFeelSO)
///  - "asset:HeroFormTuning/*" Resources/HeroFormTuning (none/human/demon profilleri; yazinca etkin profil yenilenir)
///  - "asset:Weapon/&lt;kimlik&gt;/*" kusanilan silahin WeaponSO'su (dovus alanlari; ekonomi alanlari haric)
/// Alanlar yansimayla okunur: public float/int alanlar, float/int dizileri ve [Serializable] ic siniflar/yapilar
/// (yapi alaninda deger yeniden kapsayiciya yazilir). Her yazici ozgun degeri geri yazabilir; cikista ve normal oyuna
/// donuste DevTuning.RevertAll butun degistirilmis satirlari geri yazar. Asset'e kalici kayit (SetDirty/Save) yapilmaz.
/// </summary>
public static class DevCombatTuning
{
    public sealed class Group
    {
        public string id;      // "code:Tempo", "asset:CombatCoreRules/action" ...
        public string title;
        public readonly List<string> keys = new List<string>();
    }

    private static readonly List<Group> groups = new List<Group>();
    private static readonly Dictionary<string, Group> groupById = new Dictionary<string, Group>();
    private static readonly HashSet<string> sourcesDone = new HashSet<string>();
    private static bool sceneHooked;
    private static readonly Dictionary<string, Vector2> ranges = new Dictionary<string, Vector2>();
    private static readonly HashSet<string> bools = new HashSet<string>();

    /// <summary>Kod parametresinin onerilen araligi (DevCodeParams min/max); yoksa false.</summary>
    public static bool TryRange(string key, out Vector2 range) => ranges.TryGetValue(key, out range) && range.y > range.x;
    /// <summary>Acik/kapali (0/1) parametre.</summary>
    public static bool IsBool(string key) => bools.Contains(key);

    public static IReadOnlyList<Group> Groups => groups;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { groups.Clear(); groupById.Clear(); sourcesDone.Clear(); sceneHooked = false; ranges.Clear(); bools.Clear(); }

    private static Group GroupOf(string id, string title)
    {
        if (!groupById.TryGetValue(id, out Group g))
        {
            g = new Group { id = id, title = title };
            groupById[id] = g;
            groups.Add(g);
        }
        return g;
    }

    private static void Add(Group g, string key, string label, string source, Func<float> get, Action<float> set)
    {
        DevTuning.Track(key, label, source, get, set);
        if (!g.keys.Contains(key)) g.keys.Add(key);
    }

    /// <summary>Butun kaynaklari kaydeder (tekrar cagrilabilir; kusanilan silah degistiyse onu da ekler). Donus: satir sayisi.</summary>
    public static int RegisterAll()
    {
        if (!sceneHooked) { sceneHooked = true; SceneManager.sceneLoaded += OnSceneLoaded; }
        if (sourcesDone.Add("code")) RegisterCodeParams();
        if (sourcesDone.Add("rules")) RegisterObject("asset:CombatCoreRules", "CombatCoreRules", CombatCore.Rules, null, null);
        if (sourcesDone.Add("feel"))
        {
            GameFeelSO feel = Resources.Load<GameFeelSO>(GameFeelSO.ResourcePath);
            if (feel != null) RegisterObject("asset:GameFeel", "GameFeel", feel, null, null);
        }
        if (sourcesDone.Add("form"))
        {
            HeroFormTuningSO form = Resources.Load<HeroFormTuningSO>(HeroFormTuningSO.ResourcePath);
            if (form != null) RegisterObject("asset:HeroFormTuning", "HeroFormTuning", form, null, HeroFormTuning.Invalidate);
        }
        PlayerCombat pc = DevPlayer.Combat;
        if (pc != null && pc.currentWeapon != null) RegisterWeapon(pc.currentWeapon);
        return DevTuning.Ledger.Rows.Count;
    }

    public static void RegisterWeapon(WeaponSO w)
    {
        if (w == null) return;
        string id = WeaponKeyResolver.KeyOf(w);
        if (!sourcesDone.Add("weapon:" + id)) return;
        RegisterObject("asset:Weapon/" + id, "Silah " + w.DisplayName, w, WeaponExcluded, null);
    }

    // Ekonomi ve ilerleme alanlari savas dengesi degildir (yukseltme bedeli, sans, fiyat).
    private static readonly HashSet<string> WeaponExcludedNames = new HashSet<string>
    {
        "price", "upgradeCosts", "successRates", "upgradeScalingData", "milestoneUpgradeData", "upgradeProgression", "patterns",
    };
    private static bool WeaponExcluded(FieldInfo f) => WeaponExcludedNames.Contains(f.Name);

    private static void RegisterCodeParams()
    {
        foreach (DevCodeParams.Param p in DevCodeParams.All)
        {
            DevCodeParams.Param q = p;
            Group g = GroupOf("code:" + q.category, "Kod · " + q.category);
            Add(g, q.key, q.label, "DevCodeParams", () => q.get(), v => q.set(q.isInt || q.isBool ? Mathf.Round(v) : v));
            ranges[q.key] = new Vector2(q.min, q.max);
            if (q.isBool) bools.Add(q.key);
        }
    }

    /// <summary>TempoManager sahneyle yeniden dogar: uygulanmis "code:tempo.*" degerleri yeni yoneticiye yeniden yazilir.</summary>
    private static void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (m != LoadSceneMode.Single || !DevSession.IsTest) return;
        foreach (DevTuningLedger.Row r in DevTuning.Ledger.Modified())
            if (r.key.StartsWith("code:tempo.", StringComparison.Ordinal) && !r.HasPending)
                DevTuning.Apply(r.key, out _);
    }

    // ───────────────────────── yansima ─────────────────────────

    private struct Step
    {
        public FieldInfo field;
        public int index; // dizi/liste ogesi (field null)
    }

    private sealed class Accessor
    {
        public object root;
        public Step[] path;
        public Type leaf;
        public Action after;

        private static object Read(object o, Step s) => s.field != null ? s.field.GetValue(o) : ((IList)o)[s.index];

        private static void Write(object o, Step s, object v)
        {
            if (s.field != null) s.field.SetValue(o, v);
            else ((IList)o)[s.index] = v;
        }

        public float Get()
        {
            object o = root;
            foreach (Step s in path) { if (o == null) return float.NaN; o = Read(o, s); }
            return o is int i ? i : o is float f ? f : float.NaN;
        }

        public void Set(float v)
        {
            object boxed = leaf == typeof(int) ? (object)Mathf.RoundToInt(v) : v;
            SetRec(root, 0, boxed);
            after?.Invoke();
        }

        // Yapi (struct) ara degerleri kutulu kopyadir: degistirilen kopya ust kapsayiciya geri yazilir.
        private object SetRec(object container, int depth, object value)
        {
            if (container == null) return null;
            Step s = path[depth];
            if (depth == path.Length - 1) { Write(container, s, value); return container; }
            object child = Read(container, s);
            object updated = SetRec(child, depth + 1, value);
            if (updated != null && updated.GetType().IsValueType) Write(container, s, updated);
            return container;
        }
    }

    private static bool IsLeaf(Type t) => t == typeof(float) || t == typeof(int);

    private static bool IsWalkable(Type t)
    {
        if (t == null || t.IsPrimitive || t.IsEnum || t == typeof(string)) return false;
        if (typeof(UnityEngine.Object).IsAssignableFrom(t)) return false;
        // Vector2, Color, AnimationCurve, DateTime...: oyunun kendi veri siniflari degil.
        if (t.Namespace != null && (t.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal) || t.Namespace.StartsWith("System", StringComparison.Ordinal))) return false;
        return t.IsSerializable || t.IsValueType;
    }

    private static Type ElementOf(Type t)
    {
        if (t.IsArray) return t.GetElementType();
        if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>)) return t.GetGenericArguments()[0];
        return null;
    }

    /// <summary>Nesnenin sayisal alanlarini kaydeder; ust duzey her alan grubu (ic sinif) ayri grup olur.</summary>
    public static void RegisterObject(string keyPrefix, string source, object root, Func<FieldInfo, bool> exclude, Action after)
    {
        if (root == null) return;
        var path = new List<Step>();
        Walk(keyPrefix, source, root, root, root.GetType(), path, "", exclude, after, 0, null);
    }

    private static void Walk(string keyPrefix, string source, object root, object current, Type type, List<Step> path, string name,
        Func<FieldInfo, bool> exclude, Action after, int depth, Group group)
    {
        if (current == null || depth > 4) return;
        foreach (FieldInfo f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (f.IsInitOnly || f.IsLiteral || f.IsDefined(typeof(NonSerializedAttribute), false)) continue;
            if (depth == 0 && exclude != null && exclude(f)) continue;
            Type ft = f.FieldType;
            string fname = name.Length > 0 ? name + "." + f.Name : f.Name;
            // Ust duzeyde: sayisal alanlar "genel" grupta, her ic sinif kendi grubunda.
            Group g = group ?? (IsLeaf(ft) ? GroupOf(keyPrefix + "/", source + " · genel") : GroupOf(keyPrefix + "/" + f.Name, source + " · " + f.Name));
            path.Add(new Step { field = f, index = -1 });
            if (IsLeaf(ft))
                AddLeaf(keyPrefix, source, root, path, fname, ft, after, g);
            else if (ElementOf(ft) != null)
            {
                Type et = ElementOf(ft);
                if (f.GetValue(current) is IList list && list.Count <= 32)
                    for (int i = 0; i < list.Count; i++)
                    {
                        path.Add(new Step { field = null, index = i });
                        string iname = fname + "[" + i + "]";
                        if (IsLeaf(et)) AddLeaf(keyPrefix, source, root, path, iname, et, after, g);
                        else if (IsWalkable(et)) Walk(keyPrefix, source, root, list[i], et, path, iname, exclude, after, depth + 1, g);
                        path.RemoveAt(path.Count - 1);
                    }
            }
            else if (IsWalkable(ft))
                Walk(keyPrefix, source, root, f.GetValue(current), ft, path, fname, exclude, after, depth + 1, g);
            path.RemoveAt(path.Count - 1);
        }
    }

    private static void AddLeaf(string keyPrefix, string source, object root, List<Step> path, string name, Type leaf, Action after, Group g)
    {
        var acc = new Accessor { root = root, path = path.ToArray(), leaf = leaf, after = after };
        if (float.IsNaN(acc.Get())) return;
        Add(g, keyPrefix + "/" + name, name + (leaf == typeof(int) ? " (tam sayı)" : ""), source, acc.Get, acc.Set);
    }
}
#endif
