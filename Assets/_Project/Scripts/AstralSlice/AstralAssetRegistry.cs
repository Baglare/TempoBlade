using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Yol -> varlik eslemesi (derleme icin; elle duzenlenmez).</summary>
public sealed class AstralAssetRegistry : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public string path;
        public Object asset;
    }

    public List<Entry> entries = new List<Entry>();
    private Dictionary<string, Object> map;

    public T Find<T>(string path) where T : Object
    {
        if (map == null)
        {
            map = new Dictionary<string, Object>(StringComparer.OrdinalIgnoreCase);
            foreach (Entry e in entries) if (!string.IsNullOrEmpty(e.path) && e.asset != null) map[e.path] = e.asset;
        }
        if (!map.TryGetValue(path, out Object o) || o == null) return null;
        if (o is T t) return t;
        // Model (fbx) kok GameObject'i olarak kaydedilir; bilesen istenirse kokten al.
        if (o is GameObject go && typeof(Component).IsAssignableFrom(typeof(T))) return go.GetComponent(typeof(T)) as T;
        return null;
    }
}
