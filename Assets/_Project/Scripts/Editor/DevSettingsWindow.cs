#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Developer Ayarlari penceresi (TempoBlade/Developer Ayarlari). Docs/design/developer-ayarlari.md
/// Oyunun ayarlanabilir degerlerini tek yerde toplar ve kaynaginda duzenler (degisiklikler genel/kalicidir):
/// - Oyuncu prefab'i (PlayerCombat, PlayerController, ParrySystem), dusman prefab'lari (davranislar), dusman/boss verileri,
///   savas kurallari, hissiyat, form ayarlari: SerializedObject ile dogrudan asset/prefab'a yazilir (Undo destekli).
/// - Koddaki sabitler ve sahne yoneticileri (carpisma, saldiri sirasi, tempo): DevTuningSO override'i olarak saklanir.
/// Play Mode'da degisiklik canli nesnelere de uygulanir.
/// Deneysel mod: acikken her ayarin deney oncesi degeri saklanir; tek tek ya da topluca geri alinir, "Kalici yap" ile kabul edilir.
/// </summary>
public class DevSettingsWindow : EditorWindow
{
    private class Param
    {
        public string key, group, label, tooltip;
        public bool isInt, isBool;
        public float min, max;
        public bool hasDefault;
        public float defaultValue;
        public Func<float> get;
        public Action<float> set;
        public string search;
    }

    private class Group
    {
        public string category, name;
        public Func<List<Param>> build;
        public List<Param> cache;
        public SerializedObject so;
        public UnityEngine.Object target;
        public bool expanded;
    }

    private readonly List<Group> groups = new List<Group>();
    private readonly HashSet<string> openCategories = new HashSet<string>();
    private string search = "";
    private Vector2 scroll;
    private DevTuningSO tuning;

    [MenuItem("TempoBlade/Developer Ayarlari")]
    private static void Open() => GetWindow<DevSettingsWindow>("Developer Ayarları");

    private void OnEnable() => Rebuild();
    private void OnFocus() { tuning = LoadTuning(); }
    private void OnInspectorUpdate() { if (Application.isPlaying) Repaint(); }

    private static DevTuningSO LoadTuning() =>
        AssetDatabase.LoadAssetAtPath<DevTuningSO>($"Assets/_Project/Resources/{DevTuningSO.ResourcePath}.asset");

    // ═══════════ Gruplari kur ═══════════

    private void Rebuild()
    {
        tuning = LoadTuning();
        groups.Clear();

        // Kod sabitleri
        foreach (var cat in DevCodeParams.All.GroupBy(p => p.category))
        {
            string c = cat.Key;
            groups.Add(new Group { category = c, name = c, build = () => cat.Select(CodeParam).ToList() });
        }

        // Oyuncu prefab'i
        var player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab");
        if (player != null)
        {
            AddComponentGroup("Oyuncu", player.GetComponent<PlayerCombat>(), "Oyuncu: savaş (PlayerCombat)");
            AddComponentGroup("Oyuncu", player.GetComponent<PlayerController>(), "Oyuncu: hareket ve dash (PlayerController)");
            AddComponentGroup("Parry", player.GetComponent<ParrySystem>(), "Parry penceresi ve karşı saldırı (ParrySystem)");
        }

        // Ayar asset'leri
        AddAssetGroup("Savaş kuralları (baskı, adil uyarı)", $"Assets/_Project/Resources/{CombatRulesSO.ResourcePath}.asset", "CombatRules");
        AddAssetGroup("Hissiyat", $"Assets/_Project/Resources/{GameFeelSO.ResourcePath}.asset", "GameFeel");
        AddAssetGroup("Form (İnsan / İblis)", $"Assets/_Project/Resources/{HeroFormTuningSO.ResourcePath}.asset", "HeroFormTuning");

        // Dusman verileri, davranislari, bosslar
        foreach (string guid in AssetDatabase.FindAssets("t:EnemySO", new[] { "Assets/_Project/ScriptableObjects/Enemies" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var e = AssetDatabase.LoadAssetAtPath<EnemySO>(path);
            if (e == null) continue;
            AddAssetGroup("Düşman verileri (can, hasar, hız)", path, string.IsNullOrEmpty(e.enemyName) ? e.name : $"{e.enemyName} ({e.name})");
        }
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/Enemies" }))
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            var eb = go != null ? go.GetComponent<EnemyBase>() : null;
            if (eb != null) AddComponentGroup("Düşman davranışları (prefab)", eb, $"{go.name} ({eb.GetType().Name})");
        }
        foreach (string guid in AssetDatabase.FindAssets("t:BossProfileSO"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var b = AssetDatabase.LoadAssetAtPath<BossProfileSO>(path);
            if (b != null) AddAssetGroup("Bosslar (hamleler)", path, b.displayName);
        }
    }

    private void AddAssetGroup(string category, string path, string name)
    {
        var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
        if (asset == null) return;
        var g = new Group { category = category, name = name, target = asset };
        g.build = () => SerializedParams(g, "asset:" + AssetDatabase.AssetPathToGUID(path), null);
        groups.Add(g);
    }

    private void AddComponentGroup(string category, Component component, string name)
    {
        if (component == null) return;
        string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(component));
        var g = new Group { category = category, name = name, target = component };
        g.build = () => SerializedParams(g, $"prefab:{guid}|{component.GetType().Name}", component.GetType());
        groups.Add(g);
    }

    // ═══════════ Parametreler ═══════════

    private Param CodeParam(DevCodeParams.Param p)
    {
        return new Param
        {
            key = p.key, group = p.category, label = p.label, isInt = p.isInt, isBool = p.isBool, min = p.min, max = p.max,
            hasDefault = true, defaultValue = p.defaultValue, search = (p.category + " " + p.label).ToLowerInvariant(),
            get = () =>
            {
                // Play Mode'da override zaten canli degere uygulanmistir; editorde statikler derleme sonrasi koda doner,
                // bu yuzden kayitli override gosterilir.
                if (!Application.isPlaying && tuning != null && tuning.TryGetOverride(p.key, out float v)) return v;
                return p.available() ? p.get() : p.defaultValue;
            },
            set = v =>
            {
                tuning ??= EnsureTuning();
                Undo.RecordObject(tuning, "Developer ayari");
                tuning.SetOverride(p.key, v);
                EditorUtility.SetDirty(tuning);
                if (p.available()) p.set(v);
            }
        };
    }

    private List<Param> SerializedParams(Group g, string keyPrefix, Type liveType)
    {
        var list = new List<Param>();
        g.so = new SerializedObject(g.target);
        SerializedProperty it = g.so.GetIterator();
        bool enter = true;
        while (it.NextVisible(enter))
        {
            enter = true;
            if (it.propertyPath == "m_Script") { enter = false; continue; }
            if (it.propertyType == SerializedPropertyType.ObjectReference || it.propertyType == SerializedPropertyType.String ||
                it.propertyType == SerializedPropertyType.Color || it.propertyType == SerializedPropertyType.Enum)
            {
                enter = false;
                continue;
            }
            if (it.propertyType != SerializedPropertyType.Float && it.propertyType != SerializedPropertyType.Integer &&
                it.propertyType != SerializedPropertyType.Boolean)
                continue;
            if (it.propertyPath.EndsWith(".Array.size")) continue;

            string path = it.propertyPath;
            var type = it.propertyType;
            string label = Nice(path);
            var param = new Param
            {
                key = keyPrefix + "|" + path, group = g.name, label = label, tooltip = it.tooltip,
                isInt = type == SerializedPropertyType.Integer, isBool = type == SerializedPropertyType.Boolean,
                search = (g.category + " " + g.name + " " + label).ToLowerInvariant()
            };
            param.get = () =>
            {
                var prop = g.so.FindProperty(path);
                if (prop == null) return 0f;
                return type == SerializedPropertyType.Float ? prop.floatValue
                    : type == SerializedPropertyType.Integer ? prop.intValue
                    : prop.boolValue ? 1f : 0f;
            };
            param.set = v =>
            {
                g.so.Update();
                var prop = g.so.FindProperty(path);
                if (prop == null) return;
                Write(prop, type, v);
                g.so.ApplyModifiedProperties();
                if (liveType != null && Application.isPlaying)
                    ApplyLive(liveType, path, type, v);
            };
            list.Add(param);
        }
        return list;
    }

    private static void Write(SerializedProperty prop, SerializedPropertyType type, float v)
    {
        if (type == SerializedPropertyType.Float) prop.floatValue = v;
        else if (type == SerializedPropertyType.Integer) prop.intValue = Mathf.RoundToInt(v);
        else prop.boolValue = v > 0.5f;
    }

    /// <summary>Play Mode'da ayni turdeki canli bilesenlere de uygular (oyuncu, sahnedeki dusmanlar).</summary>
    private static void ApplyLive(Type type, string path, SerializedPropertyType propType, float v)
    {
        foreach (UnityEngine.Object live in UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(live);
            var prop = so.FindProperty(path);
            if (prop == null) continue;
            Write(prop, propType, v);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static string Nice(string path)
    {
        string p = path.Replace(".Array.data[", "[");
        var parts = p.Split('.');
        return string.Join(" / ", parts.Select(x => ObjectNames.NicifyVariableName(x)));
    }

    private DevTuningSO EnsureTuning()
    {
        SettingsSetupMenu.CreateAll();
        return LoadTuning();
    }

    // ═══════════ Deneysel mod ═══════════

    private void SetWithExperiment(Param p, float value)
    {
        float old = p.get();
        if (Mathf.Approximately(old, value)) return;
        if (tuning != null && tuning.experimentActive && !tuning.TryGetSnapshot(p.key, out _))
        {
            Undo.RecordObject(tuning, "Deney kaydi");
            tuning.RecordBeforeChange(p.key, old);
            EditorUtility.SetDirty(tuning);
        }
        p.set(value);
    }

    private void RevertOne(Param p)
    {
        if (tuning == null || !tuning.TryGetSnapshot(p.key, out float old)) return;
        p.set(old);
        Undo.RecordObject(tuning, "Deney geri al");
        tuning.experimentSnapshot.RemoveAll(e => e.key == p.key);
        EditorUtility.SetDirty(tuning);
    }

    private void RevertAll()
    {
        if (tuning == null) return;
        var map = AllParams().GroupBy(p => p.key).ToDictionary(x => x.Key, x => x.First());
        int missing = 0;
        foreach (var e in tuning.experimentSnapshot.ToList())
        {
            if (map.TryGetValue(e.key, out Param p)) p.set(e.value);
            else missing++;
        }
        Undo.RecordObject(tuning, "Deneyi geri al");
        tuning.experimentSnapshot.Clear();
        tuning.experimentActive = false;
        EditorUtility.SetDirty(tuning);
        AssetDatabase.SaveAssets();
        if (missing > 0) Debug.LogWarning($"[Developer Ayarlari] {missing} ayar bulunamadi (silinmis asset?); geri alinamadi.");
    }

    private IEnumerable<Param> AllParams()
    {
        foreach (Group g in groups)
        {
            g.cache ??= g.build();
            foreach (Param p in g.cache) yield return p;
        }
    }

    // ═══════════ Arayuz ═══════════

    private void OnGUI()
    {
        tuning ??= LoadTuning();
        DrawToolbar();
        DrawExperimentBar();

        scroll = EditorGUILayout.BeginScrollView(scroll);
        string q = search.Trim().ToLowerInvariant();
        foreach (var cat in groups.GroupBy(g => g.category))
        {
            bool open = openCategories.Contains(cat.Key) || q.Length > 0;
            bool newOpen = EditorGUILayout.BeginFoldoutHeaderGroup(open, $"{cat.Key}  ({cat.Count()})");
            EditorGUILayout.EndFoldoutHeaderGroup();
            if (q.Length == 0)
            {
                if (newOpen) openCategories.Add(cat.Key); else openCategories.Remove(cat.Key);
            }
            if (!newOpen) continue;

            EditorGUI.indentLevel++;
            foreach (Group g in cat)
                DrawGroup(g, q, cat.Count() == 1);
            EditorGUI.indentLevel--;
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.MinWidth(160));
        if (GUILayout.Button("Yenile", EditorStyles.toolbarButton, GUILayout.Width(60))) Rebuild();
        if (GUILayout.Button("Kurulum", EditorStyles.toolbarButton, GUILayout.Width(70)))
        {
            SettingsSetupMenu.CreateAllWithDialog();
            Rebuild();
        }
        EditorGUILayout.EndHorizontal();

        if (tuning == null)
            EditorGUILayout.HelpBox("DevTuning asset'i yok. Koddaki sabitlerin (çarpışma, saldırı sırası, tempo) kalıcı ayarı ve deneysel mod için 'Kurulum'a basın.", MessageType.Info);
        if (Application.isPlaying)
            EditorGUILayout.HelpBox("Play Mode: değişiklikler hem kaynağa (asset/prefab) yazılır hem canlı nesnelere uygulanır.", MessageType.None);
    }

    private void DrawExperimentBar()
    {
        if (tuning == null) return;
        EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
        if (!tuning.experimentActive)
        {
            GUILayout.Label("Deneysel mod kapalı: değişiklikler doğrudan kalıcıdır.", GUILayout.ExpandWidth(true));
            if (GUILayout.Button("Deneysel modu başlat", GUILayout.Width(160)))
            {
                Undo.RecordObject(tuning, "Deney baslat");
                tuning.experimentActive = true;
                tuning.experimentStartedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                tuning.experimentSnapshot.Clear();
                EditorUtility.SetDirty(tuning);
            }
        }
        else
        {
            var prev = GUI.color;
            GUI.color = new Color(1f, 0.85f, 0.4f);
            GUILayout.Label($"DENEYSEL MOD AÇIK ({tuning.experimentStartedAt}) · {tuning.experimentSnapshot.Count} ayar değişti", EditorStyles.boldLabel, GUILayout.ExpandWidth(true));
            GUI.color = prev;
            if (GUILayout.Button("Tümünü geri al", GUILayout.Width(120)) &&
                EditorUtility.DisplayDialog("Deneyi geri al", $"{tuning.experimentSnapshot.Count} ayar deney öncesi değerine dönecek.", "Geri al", "Vazgeç"))
                RevertAll();
            if (GUILayout.Button("Kalıcı yap", GUILayout.Width(90)))
            {
                Undo.RecordObject(tuning, "Deneyi kabul et");
                tuning.experimentActive = false;
                tuning.experimentSnapshot.Clear();
                EditorUtility.SetDirty(tuning);
                AssetDatabase.SaveAssets();
            }
        }
        EditorGUILayout.EndHorizontal();
    }

    private void DrawGroup(Group g, string q, bool single)
    {
        bool visible = single || g.expanded || q.Length > 0;
        if (!single)
        {
            g.expanded = EditorGUILayout.Foldout(g.expanded || (q.Length > 0 && GroupMatches(g, q)), g.name, true);
            visible = g.expanded;
        }
        if (!visible) return;

        g.cache ??= g.build();
        g.so?.Update();
        EditorGUI.indentLevel++;
        bool any = false;
        foreach (Param p in g.cache)
        {
            if (q.Length > 0 && !p.search.Contains(q)) continue;
            any = true;
            DrawParam(p);
        }
        if (!any && q.Length == 0) EditorGUILayout.LabelField("(ayarlanabilir sayı yok)", EditorStyles.miniLabel);
        if (g.target != null && GUILayout.Button("Kaynağı seç", EditorStyles.miniButton, GUILayout.Width(100)))
        {
            Selection.activeObject = g.target is Component c ? c.gameObject : g.target;
            EditorGUIUtility.PingObject(Selection.activeObject);
        }
        EditorGUI.indentLevel--;
    }

    private bool GroupMatches(Group g, string q)
    {
        g.cache ??= g.build();
        return g.cache.Any(p => p.search.Contains(q));
    }

    private void DrawParam(Param p)
    {
        bool experimental = tuning != null && tuning.TryGetSnapshot(p.key, out float old);
        float oldValue = 0f;
        if (experimental) tuning.TryGetSnapshot(p.key, out oldValue);

        var prevColor = GUI.backgroundColor;
        if (experimental) GUI.backgroundColor = new Color(1f, 0.8f, 0.35f);
        EditorGUILayout.BeginHorizontal();

        var content = new GUIContent(p.label, p.tooltip);
        float value = p.get();
        EditorGUI.BeginChangeCheck();
        float nv;
        if (p.isBool) nv = EditorGUILayout.Toggle(content, value > 0.5f) ? 1f : 0f;
        else if (p.isInt) nv = p.max > p.min ? EditorGUILayout.IntSlider(content, Mathf.RoundToInt(value), (int)p.min, (int)p.max) : EditorGUILayout.DelayedIntField(content, Mathf.RoundToInt(value));
        else nv = p.max > p.min ? EditorGUILayout.Slider(content, value, p.min, p.max) : EditorGUILayout.DelayedFloatField(content, value);
        if (EditorGUI.EndChangeCheck())
            SetWithExperiment(p, nv);

        if (experimental)
        {
            GUILayout.Label($"eski: {Format(p, oldValue)}", EditorStyles.miniLabel, GUILayout.Width(90));
            if (GUILayout.Button(new GUIContent("↺", "Deney öncesi değere dön"), GUILayout.Width(24))) RevertOne(p);
        }
        else if (p.hasDefault && !Mathf.Approximately(value, p.defaultValue))
        {
            if (GUILayout.Button(new GUIContent("Varsayılan", $"Kod varsayılanı: {Format(p, p.defaultValue)}"), EditorStyles.miniButton, GUILayout.Width(70)))
            {
                SetWithExperiment(p, p.defaultValue);
                if (tuning != null)
                {
                    Undo.RecordObject(tuning, "Varsayilan");
                    tuning.RemoveOverride(p.key);
                    EditorUtility.SetDirty(tuning);
                }
            }
        }

        EditorGUILayout.EndHorizontal();
        GUI.backgroundColor = prevColor;
    }

    private static string Format(Param p, float v) => p.isBool ? (v > 0.5f ? "açık" : "kapalı") : p.isInt ? Mathf.RoundToInt(v).ToString() : v.ToString("0.###");
}
#endif
