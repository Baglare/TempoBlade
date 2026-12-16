#if UNITY_EDITOR || DEVELOPMENT_BUILD || TB_SMOKE
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Olcum senaryolari icin egitim kuklasi (Prefabs/Enemies/Enemy_Dummy: EnemyMelee, hasar 0). Editorde proje varligindan,
/// build'de bellekte yuklu EnemySO'lardan bulunur (kukla oda listelerinde olmadigi icin build'de genelde yuklu degildir;
/// o zaman yuklu siradan bir yakin dovuscu sersemletilip kullanilir ve bu acikca soylenir). Dogan dusman odul vermez
/// (SetSuppressDeathRewards) ve kuklanin karsi savuruslari olcumu bozmasin diye sersemletilir (K49 harness ile ayni).
/// </summary>
public static class DevDummy
{
    public const string DummyPrefabPath = "Assets/_Project/Prefabs/Enemies/Enemy_Dummy.prefab";
    private static readonly List<EnemyBase> spawned = new List<EnemyBase>();

    /// <summary>Son dogurmada kullanilan kaynak (panelde gosterilir).</summary>
    public static string LastSource { get; private set; } = "";
    /// <summary>Son dogurmadaki hedef turu: "kukla" (Enemy_Dummy) ya da "yedek-yakin" (x1000 can, sersemletilmis yakin dovuscu). Olcum satirlari bununla etiketlenir; iki tur ayri seri sayilir.</summary>
    public static string TargetType { get; private set; } = "kukla";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { spawned.Clear(); LastSource = ""; TargetType = "kukla"; }

    public static IReadOnlyList<EnemyBase> Spawned
    {
        get { spawned.RemoveAll(e => e == null); return spawned; }
    }

    private static GameObject FindPrefab(out string source, out bool isDummy)
    {
        isDummy = true;
        // Editor ve test build ayni gercek kuklayi kullansin: TestBuildAssets kaydi (S31: yalniz test build'inde Resources'ta).
        TestBuildAssetRegistrySO reg = TestBuildAssetRegistrySO.Load();
        if (reg != null && reg.trainingDummy != null && reg.trainingDummy.prefab != null)
        {
            source = reg.trainingDummy.name + " (test kaydı, editör ve build ortak)";
            return reg.trainingDummy.prefab;
        }
#if UNITY_EDITOR
        GameObject pf = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(DummyPrefabPath);
        if (pf != null) { source = "Enemy_Dummy (proje varlığı, editör)"; return pf; }
#endif
        EnemySO fallback = null;
        foreach (EnemySO so in Resources.FindObjectsOfTypeAll<EnemySO>())
        {
            if (so == null || so.prefab == null) continue;
            if (ThreatClassification.IsTrainingDummy(true, so.damage, so.enemyName, so.name, false))
            {
                source = so.name + " (bellekte yüklü kukla verisi)";
                return so.prefab;
            }
            if (fallback == null && so.prefab.GetComponent<EnemyMelee>() != null) fallback = so;
        }
        isDummy = false;
        if (fallback != null) { source = fallback.name + " (kukla yüklü değil: sersemletilmiş, ×1000 canlı yakın dövüşçü)"; return fallback.prefab; }
        source = "bulunamadı: build'de kukla ve yüklü yakın dövüşçü verisi yok";
        return null;
    }

    /// <summary>Oynanis noktasina kukla dogurur (test oturumu). stunSeconds &lt;= 0 ise sersemletmez.</summary>
    public static EnemyBase Spawn(Vector2 at, out string reason, float stunSeconds = 30f)
    {
        if (!DevSession.Mutable(out reason)) return null;
        GameObject pf = FindPrefab(out string source, out bool isDummy);
        LastSource = source;
        TargetType = isDummy ? "kukla" : "yedek-yakin";
        if (pf == null) { reason = "Kukla doğurulamadı: " + source; return null; }
        EnemyBase e = Object.Instantiate(pf, new Vector3(at.x, at.y, 0f), Quaternion.identity).GetComponent<EnemyBase>();
        if (e == null) { reason = "Prefab'da EnemyBase yok: " + pf.name; return null; }
        e.SetSuppressDeathRewards(true);
        // Gercek kukla yoksa yerine gecen dusman olcum boyunca olmesin: olurse oda temizlenip odul ekrani oyunu durdurur.
        // Oyunun kendi yogunluk ayari kullanilir (Start'ta can buna gore kurulur); hasari da kisilir, altin vermez.
        if (!isDummy) e.ApplyDensityTuning(1000f, 0.05f, 0, 1f);
        if (stunSeconds > 0f || !isDummy) e.Stun(Mathf.Max(stunSeconds, 30f));
        spawned.Add(e);
        DevEventLog.Add(DevEventLog.Cat.Dev, "Kukla doğdu: " + source + " @ " + at.ToString("F1"));
        reason = "";
        return e;
    }

    /// <summary>Oyuncunun nisan yonunde, verilen uzaklikta kukla.</summary>
    public static EnemyBase SpawnInFront(float distance, out string reason, float stunSeconds = 30f)
    {
        PlayerCombat pc = DevPlayer.Combat;
        if (pc == null) { reason = DevSession.Mutable(out reason) ? "Sahnede oyuncu yok." : reason; return null; }
        return Spawn((Vector2)pc.transform.position + DevPlayer.Aim * distance, out reason, stunSeconds);
    }

    /// <summary>Dogurulan kuklalari sersem tutar (uzun olcumlerde 30 sn yetmeyebilir).</summary>
    public static void KeepStunned()
    {
        foreach (EnemyBase e in Spawned)
            if (e != null && e.IsAlive && !e.IsStunned) e.Stun(30f);
    }

    /// <summary>Dogurulan kuklalari sahipsiz hasarla kaldirir (odul bastirildi; harness'teki KitClear yolu).</summary>
    public static int ClearSpawned()
    {
        int n = 0;
        foreach (EnemyBase e in Spawned)
        {
            if (e == null) continue;
            for (int i = 0; i < 24 && e != null && e.IsAlive; i++) e.TakeSecondaryDamage(100000f, 0f, null);
            // Dogdugu karede temizlenen kuklanin cani henuz kurulmamistir (Start): hasar islemez, listeden dusup sahnede
            // beyaz kare olarak kalirdi (UI-07). Olum akisina girmeyen kukla dogrudan kaldirilir.
            if (e != null && !e.IsDying) { e.gameObject.SetActive(false); Object.Destroy(e.gameObject); }
            n++;
        }
        spawned.Clear();
        if (n > 0) DevEventLog.Add(DevEventLog.Cat.Dev, "Kuklalar kaldırıldı: " + n);
        return n;
    }
}
#endif
