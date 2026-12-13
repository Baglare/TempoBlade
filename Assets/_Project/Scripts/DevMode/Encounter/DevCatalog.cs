#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gercek oyun verisinden calisma anı katalogu: odalar (RunManager.roomSequence, Resources/RouteChapter: ortak bolum,
/// buyuk seytan ve yankisi, iki rota, ebeveyn ve son boss odalari; Resources'taki gorev odasi; bellekte yuklu butun
/// RoomSO; editorde AssetDatabase ek kaynak), odalarin dalgalarindaki dusman turleri (EnemySO, rota karsiliklari, govde
/// yedekleri), elit profilleri (oda grubundaki profil; yoksa EliteDefaultProfiles calisma anı varsayilani) ve
/// siniflandirma (normal / elit sinif / mini boss / boss). Hicbir sey yazmaz.
/// </summary>
public static class DevCatalog
{
    public enum Kind { Normal = 0, Elite = 1, MiniBoss = 2, Boss = 3 }

    public sealed class RoomEntry
    {
        public RoomSO room;
        public RunRoomKind kind;
        public string source;
        public string Label => room.name + " · " + KindLabel(kind) + (string.IsNullOrEmpty(room.roomName) || room.roomName == room.name ? "" : " · " + room.roomName)
                               + (room.roomPrefab == null ? " · PREFAB YOK" : "");
    }

    public sealed class EnemyEntry
    {
        public EnemySO so;
        public Kind kind;
        public EliteProfileSO roomProfile;
        public BossScriptKind script;
        public bool mirror;
        public readonly List<RoomSO> rooms = new List<RoomSO>();
        public string PrefabName => so.prefab != null ? so.prefab.name : "(prefab yok)";
        public bool EliteCapable => kind == Kind.Normal && so.eliteEligible && so.prefab != null && (roomProfile != null || EliteDefaultProfiles.For(so) != null);
        public string Label
        {
            get
            {
                string n = !string.IsNullOrEmpty(so.enemyName) ? so.enemyName + " (" + so.name + ")" : so.name;
                string k = kind == Kind.Boss ? "BOSS" : kind == Kind.MiniBoss ? "mini boss" : kind == Kind.Elite ? "elit sınıf" : "normal";
                if (script != BossScriptKind.None) k += " · " + script;
                if (mirror) k += " · ayna";
                return n + " · " + k + (EliteCapable ? " · elit olabilir" : "") + " · " + rooms.Count + " oda";
            }
        }
    }

    private static readonly List<RoomEntry> rooms = new List<RoomEntry>();
    private static readonly List<EnemyEntry> enemies = new List<EnemyEntry>();
    public static IReadOnlyList<RoomEntry> Rooms { get { EnsureBuilt(); return rooms; } }
    public static IReadOnlyList<EnemyEntry> Enemies { get { EnsureBuilt(); return enemies; } }
    public static string Sources { get; private set; } = "";
    public static int Version { get; private set; }
    private static bool built;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { rooms.Clear(); enemies.Clear(); built = false; Sources = ""; Version = 0; }

    public static string KindLabel(RunRoomKind k)
    {
        switch (k)
        {
            case RunRoomKind.Elite: return "elit oda";
            case RunRoomKind.MiniBoss: return "mini boss odası";
            case RunRoomKind.Boss: return "boss odası";
            default: return "savaş odası";
        }
    }

    public static void EnsureBuilt() { if (!built) Refresh(); }

    public static void Refresh()
    {
        built = true;
        rooms.Clear();
        enemies.Clear();
        var seen = new HashSet<RoomSO>();
        var counts = new Dictionary<string, int>();
        void AddRoom(RoomSO r, string src)
        {
            if (r == null || !seen.Add(r)) return;
            rooms.Add(new RoomEntry { room = r, kind = RunLayout.KindOf((int)r.encounterType, r.isBossRoom), source = src });
            counts[src] = counts.TryGetValue(src, out int c) ? c + 1 : 1;
        }

        RunManager run = RunManager.Instance;
        if (run != null && run.roomSequence != null) foreach (RoomSO r in run.roomSequence) AddRoom(r, "koşu sırası");
        RouteChapterSO ch = RouteFlow.Chapter;
        if (ch != null)
        {
            if (ch.commonRooms != null) foreach (RoomSO r in ch.commonRooms) AddRoom(r, "RouteChapter");
            AddRoom(ch.formChoiceBossRoom, "RouteChapter");
            AddRoom(ch.echoBossRoom, "RouteChapter");
            foreach (RouteDefinition d in new[] { ch.human, ch.demon })
            {
                if (d == null) continue;
                if (d.rooms != null) foreach (RoomSO r in d.rooms) AddRoom(r, "RouteChapter");
                AddRoom(d.parentBossRoom, "RouteChapter");
                AddRoom(d.otherParentBossRoom, "RouteChapter");
                AddRoom(d.finalBossRoom, "RouteChapter");
            }
        }
        AddRoom(Resources.Load<RoomSO>(ElyraMahalleRules.ResourcePath), "Resources");
        foreach (RoomSO r in Resources.FindObjectsOfTypeAll<RoomSO>()) AddRoom(r, "bellekte yüklü");
#if UNITY_EDITOR
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:RoomSO"))
            AddRoom(UnityEditor.AssetDatabase.LoadAssetAtPath<RoomSO>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)), "AssetDatabase (editör)");
#endif
        rooms.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind) : string.CompareOrdinal(a.room.name, b.room.name));

        // Dusman turleri odalarin dalgalarindan (oda listesiyle birlikte).
        var byType = new Dictionary<EnemySO, EnemyEntry>();
        EnemyEntry AddEnemy(EnemySO so, RoomSO room, EliteProfileSO profile)
        {
            if (so == null) return null;
            if (!byType.TryGetValue(so, out EnemyEntry e))
            {
                e = new EnemyEntry { so = so, kind = Classify(so) };
                BossProfileSO bp = so.bossProfile;
                if (bp != null) { e.script = bp.v3Script; e.mirror = bp.isMirror; }
                byType[so] = e;
                enemies.Add(e);
            }
            if (room != null && !e.rooms.Contains(room)) e.rooms.Add(room);
            if (profile != null && e.roomProfile == null) e.roomProfile = profile;
            return e;
        }
        foreach (RoomEntry re in rooms)
        {
            if (re.room.waves == null) continue;
            foreach (RoomWave w in re.room.waves)
            {
                if (w == null || w.enemyGroups == null) continue;
                foreach (EnemySpawn g in w.enemyGroups)
                {
                    if (g == null || g.enemyType == null) continue;
                    AddEnemy(g.enemyType, re.room, g.eliteProfile);
                    AddEnemy(g.enemyType.routeCounterpart, null, null); // rota dusmani degisimi (RouteEnemySubstitution)
                    AddEnemy(g.enemyType.bodyStandIn, null, null);
                }
            }
        }
#if UNITY_EDITOR
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:EnemySO"))
            AddEnemy(UnityEditor.AssetDatabase.LoadAssetAtPath<EnemySO>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)), null, null);
#endif
        enemies.RemoveAll(e => e.so.prefab == null);
        enemies.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind) : string.CompareOrdinal(a.so.name, b.so.name));
        var parts = new List<string>();
        foreach (KeyValuePair<string, int> kv in counts) parts.Add(kv.Key + " " + kv.Value);
        Sources = string.Join(", ", parts);
        Version++;
    }

    public static Kind Classify(EnemySO so)
    {
        if (so == null) return Kind.Normal;
        if (so.prefab != null && so.prefab.GetComponent<EnemyBoss>() != null) return so.combatClass == EnemyCombatClass.MiniBoss ? Kind.MiniBoss : Kind.Boss;
        switch (so.combatClass)
        {
            case EnemyCombatClass.Boss: return Kind.Boss;
            case EnemyCombatClass.MiniBoss: return Kind.MiniBoss;
            case EnemyCombatClass.Elite: return Kind.Elite;
            default: return Kind.Normal;
        }
    }

    /// <summary>Oda varlik adi ya da oda adi ile (buyuk/kucuk harf duyarsiz).</summary>
    public static RoomSO FindRoom(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        foreach (RoomEntry r in Rooms)
            if (string.Equals(r.room.name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(r.room.roomName, name, StringComparison.OrdinalIgnoreCase))
                return r.room;
        return null;
    }

    /// <summary>EnemySO varlik adi, enemyName ya da prefab adi ile.</summary>
    public static EnemyEntry FindEnemy(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        foreach (EnemyEntry e in Enemies)
            if (string.Equals(e.so.name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(e.so.enemyName, name, StringComparison.OrdinalIgnoreCase)
                || (e.so.prefab != null && string.Equals(e.so.prefab.name, name, StringComparison.OrdinalIgnoreCase)))
                return e;
        return null;
    }

    public static EnemyEntry EntryFor(EnemySO so)
    {
        foreach (EnemyEntry e in Enemies) if (e.so == so) return e;
        return null;
    }

    /// <summary>Elit dogus profili: odada tanimli grup profili, yoksa EliteDefaultProfiles (oda katmaninin kullandigi varsayilan).</summary>
    public static EliteProfileSO EliteProfileFor(EnemySO so, out string why)
    {
        why = "";
        if (so == null) { why = "tür yok"; return null; }
        if (Classify(so) != Kind.Normal) { why = "bu tür normal sınıf değil (elit dönüşümü yalnız normal türe uygulanır)"; return null; }
        if (!so.eliteEligible) { why = "türün verisinde elit olamaz (eliteEligible kapalı)"; return null; }
        EnemyEntry e = EntryFor(so);
        if (e != null && e.roomProfile != null) return e.roomProfile;
        EliteProfileSO p = EliteDefaultProfiles.For(so);
        if (p == null) why = "arketip varsayılan profili yok";
        return p;
    }

    /// <summary>Tur hangi boss odalarinda (boss odasini baslatma kisayolu).</summary>
    public static RoomSO FirstRoomOf(EnemySO so)
    {
        EnemyEntry e = EntryFor(so);
        return e != null && e.rooms.Count > 0 ? e.rooms[0] : null;
    }
}
#endif
