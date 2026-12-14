#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Developer Mode: oyuncu bilesenlerine tek erisim. Oyuncu sahneyle birlikte prefab'dan dogar (her Gameplay yuklemesinde
/// yeniden); referans kaybolunca tazelenir. Arama oyuncu yokken (ana menu) her karede yapilmaz.
/// </summary>
public static class DevPlayer
{
    private static PlayerCombat combat;
    private static HeroAnimatorDriver anim;
    private static int nextSearchFrame;
    private static int nextAnimSearchFrame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        combat = null;
        anim = null;
        nextSearchFrame = 0;
        nextAnimSearchFrame = 0;
    }

    public static PlayerCombat Combat
    {
        get
        {
            if (combat == null && Time.frameCount >= nextSearchFrame)
            {
                nextSearchFrame = Time.frameCount + 20;
                GameObject go = GameObject.FindWithTag("Player");
                combat = go != null ? go.GetComponent<PlayerCombat>() : null;
                if (combat == null) combat = Object.FindAnyObjectByType<PlayerCombat>();
                anim = null;
            }
            return combat;
        }
    }

    public static PlayerController Controller => Combat != null ? combat.GetComponent<PlayerController>() : null;
    public static PlayerActionDriver Driver => Combat != null ? combat.GetComponent<PlayerActionDriver>() : null;
    public static WeaponKitController Kit => Combat != null ? combat.GetComponent<WeaponKitController>() : null;
    public static ComboPatternTracker Olcu => Combat != null ? combat.GetComponent<ComboPatternTracker>() : null;
    public static PulseRingController Pulse => Combat != null ? combat.GetComponent<PulseRingController>() : null;

    /// <summary>Kahramanin 3B animasyon surucusu (oyuncunun gorsel kopyasinda; sahnede aranir).</summary>
    public static HeroAnimatorDriver Anim
    {
        get
        {
            if (anim == null && Combat != null && Time.frameCount >= nextAnimSearchFrame)
            {
                nextAnimSearchFrame = Time.frameCount + 30;
                anim = combat.GetComponentInChildren<HeroAnimatorDriver>();
                if (anim == null) anim = Object.FindAnyObjectByType<HeroAnimatorDriver>();
            }
            return anim;
        }
    }

    /// <summary>Su anki nisan (birim); yoksa sag.</summary>
    public static Vector2 Aim
    {
        get
        {
            Vector2 a = Combat != null ? combat.CurrentAimDirection : Vector2.right;
            return a.sqrMagnitude < 0.0001f ? Vector2.right : a.normalized;
        }
    }
}

/// <summary>
/// Calisma anindaki gercek silah katalogu: oyuncunun WeaponDatabase'i, ebeveyn silahlari (Resources/Bosses/ParentWeapons),
/// bellekte yuklu WeaponSO'lar; editorde ayrica proje varliklari (AssetDatabase). Kimlik WeaponKeyResolver'dan gelir.
/// </summary>
public static class DevWeaponCatalog
{
    public sealed class Entry
    {
        public WeaponSO weapon;
        public string key;
        public string source;
        /// <summary>Oyuncunun WeaponDatabase'inde mi (degilse sahne yuklenince kusanilan silah korunmaz).</summary>
        public bool inDatabase;
        public string Label => (weapon != null ? weapon.DisplayName : "?") + "  [" + key + "]";
    }

    private static List<Entry> list;
    private static PlayerCombat builtFor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { list = null; builtFor = null; }

    public static IReadOnlyList<Entry> All
    {
        get
        {
            if (list == null || (builtFor == null && DevPlayer.Combat != null)) Build();
            return list;
        }
    }

    public static void Refresh() { list = null; }

    private static void Build()
    {
        builtFor = DevPlayer.Combat;
        var byKey = new Dictionary<string, Entry>();
        var order = new List<Entry>();
        WeaponDatabase db = builtFor != null ? builtFor.weaponDatabase : null;

        void Add(WeaponSO w, string source)
        {
            if (w == null) return;
            string key = WeaponKeyResolver.KeyOf(w);
            if (string.IsNullOrEmpty(key) || byKey.ContainsKey(key)) return;
            var e = new Entry { weapon = w, key = key, source = source, inDatabase = db != null && db.GetWeaponByKey(key) == w };
            byKey[key] = e;
            order.Add(e);
        }

        if (db != null && db.weapons != null) foreach (WeaponSO w in db.weapons) Add(w, "WeaponDatabase");
        ParentWeaponSetSO parents = Resources.Load<ParentWeaponSetSO>(ParentWeapons.ResourcePath);
        if (parents != null && parents.entries != null)
            foreach (ParentWeaponSetSO.Entry p in parents.entries)
            {
                if (p == null) continue;
                Add(p.given, "Ebeveyn silahları");
                Add(p.taken, "Ebeveyn silahları");
            }
        // Build'de yalniz yuklu WeaponSO gorunurdu (dilim sahnesine bagli silahlar yuklu degil): Resources kaydi hepsini getirir.
        TestBuildAssetRegistrySO reg = Resources.Load<TestBuildAssetRegistrySO>(TestBuildAssetRegistrySO.ResourcePath);
        if (reg != null && reg.extraWeapons != null) foreach (WeaponSO w in reg.extraWeapons) Add(w, "test kaydı (Resources/TestBuildAssets)");
        foreach (WeaponSO w in Resources.FindObjectsOfTypeAll<WeaponSO>()) Add(w, "bellekte yüklü");
#if UNITY_EDITOR
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:WeaponSO"))
            Add(UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponSO>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)), "proje varlığı (editör)");
#endif
        order.Sort((a, b) =>
        {
            int ia = System.Array.IndexOf(WeaponIds.All, a.key), ib = System.Array.IndexOf(WeaponIds.All, b.key);
            if (ia < 0) ia = 1000;
            if (ib < 0) ib = 1000;
            return ia != ib ? ia.CompareTo(ib) : string.CompareOrdinal(a.key, b.key);
        });
        list = order;
    }

    /// <summary>Kimlik, eski ad ya da ic adla silah (yoksa null).</summary>
    public static WeaponSO Find(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        string id = WeaponKeyResolver.Resolve(key);
        foreach (Entry e in All)
            if (e.key == id || (e.weapon != null && e.weapon.weaponName == key)) return e.weapon;
        return null;
    }

    public static Entry EntryOf(WeaponSO w)
    {
        if (w == null) return null;
        foreach (Entry e in All) if (e.weapon == w) return e;
        return null;
    }
}
#endif
