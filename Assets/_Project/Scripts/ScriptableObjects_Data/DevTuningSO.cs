using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Developer Ayarlari deposu (Docs/design/developer-ayarlari.md):
/// - overrides: koddaki sabitler ve sahne bilesenleri (BladeClash, saldiri sirasi, TempoManager) icin kalici degerler.
///   Oyun derlemesinde de acilista uygulanir (DevCodeParams).
/// - experiment: deneysel mod. Acikken bir ayar ILK kez degistiginde eski degeri buraya yazilir; "Geri al" ile donulur,
///   "Kalici yap" ile deney kapanir. Asset/prefab ayarlari da ayni anahtarlarla saklanir.
/// Resources/DevTuning.asset. Yoksa hicbir sey uygulanmaz (oyun kod varsayilanlariyla calisir).
/// </summary>
[CreateAssetMenu(menuName = "TempoBlade/Dev Tuning", order = 121)]
public class DevTuningSO : ScriptableObject
{
    public const string ResourcePath = "DevTuning";

    [Serializable]
    public struct Entry
    {
        public string key;
        public float value;
    }

    public List<Entry> overrides = new List<Entry>();

    [Header("Deneysel mod")]
    public bool experimentActive;
    public string experimentStartedAt = "";
    [Tooltip("Deney boyunca degisen ayarlarin deney oncesi degerleri.")]
    public List<Entry> experimentSnapshot = new List<Entry>();

    public bool TryGetOverride(string key, out float value)
    {
        foreach (Entry e in overrides)
            if (e.key == key) { value = e.value; return true; }
        value = 0f;
        return false;
    }

    public void SetOverride(string key, float value)
    {
        for (int i = 0; i < overrides.Count; i++)
            if (overrides[i].key == key) { overrides[i] = new Entry { key = key, value = value }; return; }
        overrides.Add(new Entry { key = key, value = value });
    }

    public void RemoveOverride(string key) => overrides.RemoveAll(e => e.key == key);

    public bool TryGetSnapshot(string key, out float value)
    {
        foreach (Entry e in experimentSnapshot)
            if (e.key == key) { value = e.value; return true; }
        value = 0f;
        return false;
    }

    /// <summary>Deney aciksa ve bu anahtar henuz kaydedilmediyse eski degeri saklar.</summary>
    public void RecordBeforeChange(string key, float oldValue)
    {
        if (!experimentActive) return;
        foreach (Entry e in experimentSnapshot)
            if (e.key == key) return;
        experimentSnapshot.Add(new Entry { key = key, value = oldValue });
    }
}
