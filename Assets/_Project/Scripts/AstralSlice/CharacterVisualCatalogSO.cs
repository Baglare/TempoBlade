using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Asset Studio karakter gorselleri (tb.char.manifest/1'den uretilir; Editor/AssetStudio/AstralCharBridge). Yalniz dilim
/// okur (SliceRoot basvurur; Resources'ta degildir). Sayilar manifestten gelir, kodda sabit yoktur.
/// </summary>
public class CharacterVisualCatalogSO : ScriptableObject
{
    [Serializable]
    public class Module
    {
        public string name;
        [Tooltip("Bit: 1 karma (mixed), 2 insan (human), 4 iblis (demon).")]
        public int forms = 7;
        public int tierMin;
        public int tierMax = 4;

        public bool Visible(TempoBladeForm form, int tier) =>
            (forms & (1 << (int)form)) != 0 && tier >= tierMin && tier <= tierMax;
    }

    [Serializable]
    public class ClothBone
    {
        public string name;
        public string parent;
        public string chain;
        public int index;
        public float length;
        public float stiffness;
        public float damping;
        public float gravity;
        public float radius;
        [Tooltip("Eklemin dinlenme yonunden en buyuk sapmasi (derece); 180 = sinirsiz.")]
        public float maxAngle = 180f;
    }

    [Serializable]
    public class BodyCollider
    {
        public string bone;
        public float radius;
    }

    /// <summary>Kademeye gore isima siddeti (goz isigi): malzeme adi -> [T0..T4].</summary>
    [Serializable]
    public class TierGlow
    {
        public Material material;
        [Tooltip("Bos = bu malzemenin oldugu her ag; dolu = yalniz bu adli aglar (manifest glowObjects).")]
        public string[] objects = new string[0];
        public float[] strength = new float[0];
    }

    /// <summary>Iskelette ve kumasta olmayan ek kemik (manifest extraBones); role "spin" ise yerel ekseninde doner.</summary>
    [Serializable]
    public class ExtraBone
    {
        public string name;
        public Vector3 axis = Vector3.up;
        public float degPerSec;
    }

    /// <summary>Canli iskeletten yeni iskelete hareket aktarimi: yeni dunya donusu = canli dunya donusu * offset.</summary>
    [Serializable]
    public class RetargetBone
    {
        public string name;
        public Quaternion offset = Quaternion.identity;
    }

    [Serializable]
    public class Entry
    {
        public string id;
        public bool hero;
        public string enemyType;
        [Tooltip("Dusman: modelin dunya olcegi (manifest unityScale). FBX'e islenmemistir, bir kez uygulanir.")]
        public float unityScale = 1f;
        [Tooltip("Dusman: yeni kalca yuksekligi / canli kalca yuksekligi (dinlenme, olceksiz).")]
        public float hipsRatio = 1f;
        [Tooltip("Dusman: bos ise govde baglanmaz, eski model kalir. Uretim aninda iki dinlenme pozundan olculur.")]
        public List<RetargetBone> retarget = new List<RetargetBone>();
        public List<ExtraBone> extraBones = new List<ExtraBone>();
        [Tooltip("Elit gorunumunde (yalniz gorsel, panelden) acilan aglar; normalde tier kurali onlari gizler.")]
        public List<string> eliteModules = new List<string>();
        public float eliteScale = 1f;
        public float eliteEmission = 1f;
        public GameObject model;
        public List<Module> modules = new List<Module>();
        public List<ClothBone> cloth = new List<ClothBone>();
        public List<BodyCollider> colliders = new List<BodyCollider>();
        public List<TierGlow> glows = new List<TierGlow>();
    }

    public List<Entry> entries = new List<Entry>();

    public Entry Hero => entries.Find(e => e.hero && e.model != null);

    public Entry Enemy(string enemyType) => entries.Find(e => !e.hero && e.model != null && e.retarget.Count > 0
        && string.Equals(e.enemyType, enemyType, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Once dusman verisinin adi (Enemy_DemonKing -> DemonKing), sonra sinif adi (EnemyBoss -> Boss). Alti boss ayni sinifi
    /// paylasir; her biri kendi govdesini veri adindan bulur. Veri adinda govde yoksa yer tutucu govdesi
    /// (EnemySO.bodyStandIn), o da yoksa sinif turu eskisi gibi kullanilir.
    /// </summary>
    public Entry EnemyFor(EnemyBase enemy)
    {
        if (enemy == null) return null;
        EnemySO data = enemy.EnemyData;
        Entry byData = ByDataName(data);
        if (byData != null) return byData;
        if (data != null && data.bodyStandIn != null && data.bodyStandIn != data)
        {
            Entry standIn = ByDataName(data.bodyStandIn);
            if (standIn != null) return standIn;
        }
        string type = enemy.GetType().Name;
        return Enemy(type.StartsWith("Enemy", StringComparison.Ordinal) ? type.Substring(5) : type);
    }

    private Entry ByDataName(EnemySO data)
    {
        if (data == null) return null;
        return Enemy(data.name.StartsWith("Enemy_", StringComparison.Ordinal) ? data.name.Substring(6) : data.name);
    }
}
