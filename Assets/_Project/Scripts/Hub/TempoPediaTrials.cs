using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Yanki kopyasi isareti: defter onu saymaz, olumu odul vermez.</summary>
[DisallowMultipleComponent]
public class TempoPediaEcho : MonoBehaviour { }

/// <summary>
/// "Dene" cercevesi (2B; tam icerik 3B). Yalniz Hub'da: donmus andan bir yanki kopyasi cagrilir (alistirmanin dusman turunun
/// hasarsiz kopyasi: EnemySO klonu, hasar 0 -> egitim kuklasi sinifi, XP ve odul yok), kisa bir hedef verilir ("3 kez Parry").
/// Sayac TempoPediaBook.Counted olgularindan, yalniz alistirmanin kendi yankisina ait olanlar (ayni anda Hub'da duran baska
/// bir yankinin, ornegin Egitim Alani'nin olgusu sayilmaz); hedef dolunca alistirma kayda yazilir ve siradaki acilir
/// (PediaRules.NextTrial).
/// Yanki olurse donmus an onu yeniden kurar. Esc ya da sahne degisimi alistirmayi birakir. Yazilar tek duyuru servisinden.
/// </summary>
public class TempoPediaTrials : MonoBehaviour
{
    private const float SpawnDistance = 3.2f;

    private static TempoPediaTrials instance;

    public static bool Active => instance != null && instance.trial != null;
    public static PediaTrial Current => instance != null ? instance.trial : null;
    public static int Progress => instance != null ? instance.progress : 0;
    public static EnemyBase CurrentEcho => instance != null ? instance.echo : null;

    public static bool IsEcho(EnemyBase e) => e != null && e.GetComponent<TempoPediaEcho>() != null;

    private PediaTrial trial;
    private int progress;
    private EnemyBase echo;
    private EnemySO echoData;
    // Bu alistirmada kurulan butun yankilarin kimlikleri (olup yeniden kurulanlar dahil: ucustaki mermisi hala onundur).
    private readonly HashSet<int> echoIds = new HashSet<int>();
    private readonly List<int> otherIds = new List<int>();
    private bool finishing;
    private GameObject hud;
    private TMP_Text hudTitle, hudGoal, hudCount;
    private RectTransform hudBox, hudSteps;

    /// <summary>Alistirmayi baslatir. Hub disinda, baska alistirma surerken ya da sirasi gelmemisse false.</summary>
    public static bool Begin(PediaTrial t)
    {
        if (t == null || Active || !TempoPediaBook.InHub) return false;
        if (!PediaRules.TrialAvailable(t, TempoPediaBook.State)) return false;
        TempoPediaTuningSO asset = TempoPediaBook.Asset;
        EnemySO src = asset != null ? asset.Echo(t.echoEnemy) : null;
        PlayerCombat player = FindAnyObjectByType<PlayerCombat>();
        if (src == null || src.prefab == null || player == null)
        {
            Debug.LogWarning("[TempoPedia] Dene baslatilamadi: yanki verisi (" + t.echoEnemy + ") ya da oyuncu yok.");
            return false;
        }
        if (instance == null)
        {
            var go = new GameObject("TempoPediaTrials");
            SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene()); // sahneyle birlikte yok olur
            instance = go.AddComponent<TempoPediaTrials>();
        }
        instance.Run(t, src, player);
        return true;
    }

    /// <summary>Suren alistirmayi birakir (kayda bir sey yazmaz).</summary>
    public static void Cancel()
    {
        if (instance != null) instance.Stop();
    }

    private void Run(PediaTrial t, EnemySO src, PlayerCombat player)
    {
        trial = t;
        progress = 0;
        finishing = false;
        echoIds.Clear();
        echoData = Instantiate(src);
        echoData.name = src.name; // tur adi korunur; yanki isaretiyle sayilmaz
        echoData.damage = 0f;     // egitim kuklasi sinifi (ThreatClassification.IsTrainingDummy): hasar, XP, odul yok
        echoData.goldDrop = 0;
        echoData.countsForProgression = false;
        TempoPediaBook.Counted += HandleCounted;
        EscapeRouter.Push(this, Stop);
        BuildHud();
        Spawn(player.transform.position);
        CombatCallout.Show(TempoPediaBook.CalloutTrialStart, player.transform.position + Vector3.up * 2.6f);
        RefreshHud();
    }

    private void Spawn(Vector3 near)
    {
        Vector2 dir = Random.insideUnitCircle.normalized;
        if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
        HubPlayArea area = FindAnyObjectByType<HubPlayArea>();
        Vector3 at = near + (Vector3)(dir * SpawnDistance);
        if (area != null)
        {
            Bounds b = area.Bounds;
            b.Expand(new Vector3(-1.6f, -1.6f, 0f));
            if (!b.Contains(new Vector3(at.x, at.y, b.center.z))) at = near + (Vector3)((Vector2)(b.center - near)).normalized * SpawnDistance;
        }
        at.z = 0f;

        // Kapali kapta kurulur: Awake/Start veri degistikten sonra calisir.
        var holder = new GameObject("YankiKabi");
        holder.SetActive(false);
        GameObject go = Instantiate(echoData.prefab, at, Quaternion.identity, holder.transform);
        go.name = "Yanki_" + echoData.name;
        EnemyBase e = go.GetComponent<EnemyBase>();
        if (e != null) e.enemyData = echoData;
        go.AddComponent<TempoPediaEcho>();
        go.transform.SetParent(null, true);
        SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        Destroy(holder);
        go.SetActive(true);
        echo = e;
        if (echo != null)
        {
            echoIds.Add(ThreatBridge.EntityId(echo));
            echo.SetSuppressDeathRewards(true);
        }
        EnemyBase.OnAnyEnemyKilled -= HandleEchoKilled;
        EnemyBase.OnAnyEnemyKilled += HandleEchoKilled;
    }

    private void HandleEchoKilled(EnemyBase e)
    {
        if (e == null || e != echo || finishing) return;
        echo = null;
        StartCoroutine(Respawn());
    }

    private IEnumerator Respawn()
    {
        yield return new WaitForSecondsRealtime(1.2f);
        if (trial == null || finishing) yield break;
        PlayerCombat player = FindAnyObjectByType<PlayerCombat>();
        if (player != null) Spawn(player.transform.position);
    }

    private void HandleCounted(string key, CombatFact f)
    {
        if (trial == null || finishing || !PediaRules.TrialCounts(trial, key) || !FromOwnEcho(f)) return;
        progress++;
        RefreshHud();
        if (progress >= trial.target) StartCoroutine(Complete());
    }

    /// <summary>
    /// Olgu bu alistirmanin yankisina mi ait (PediaRules.TrialFactCounts): olgunun dusmani ya da cozulen tehdidin sahibi.
    /// Dene, Egitim Alani surerken de baslatilabilir; o zaman Hub'da iki yanki durur ve yalniz kendi yankimiz sayilmalidir.
    /// </summary>
    private bool FromOwnEcho(CombatFact f)
    {
        int owner = 0;
        if (f.threatId != 0)
        {
            ThreatRecord r = CombatCore.Threats.Get(f.threatId);
            if (r != null) owner = r.info.ownerId;
        }
        otherIds.Clear();
        IReadOnlyList<EnemyBase> list = EnemyBase.ActiveEnemies;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] == null) continue;
            int id = ThreatBridge.EntityId(list[i]);
            if (!echoIds.Contains(id)) otherIds.Add(id);
        }
        return PediaRules.TrialFactCounts(echoIds, otherIds, f.enemyId, owner);
    }

    private IEnumerator Complete()
    {
        finishing = true;
        PediaTrial done = trial;
        TempoPediaSaveState s = TempoPediaBook.State;
        if (s.MarkTrialDone(done.id) && SaveManager.Instance != null) SaveManager.Instance.Save();
        TempoPediaBook.NotifyChanged();
        PlayerCombat player = FindAnyObjectByType<PlayerCombat>();
        if (player != null) CombatCallout.Show(TempoPediaBook.CalloutTrialDone, player.transform.position + Vector3.up * 2.6f);
        // Sira yalniz Temel Savas izinde vardir; donan saniye alistirmalari sayfalarina bagli, birbirini acmaz.
        PediaTrial next = done.track == TempoPediaCatalog.TrackBasic ? PediaRules.NextTrial(TempoPediaCatalog.Trials, s, done.track) : null;
        if (hudGoal != null)
            hudGoal.text = next != null ? "Sıradaki alıştırma deftere yazıldı: " + next.title + "."
                : done.track == TempoPediaCatalog.TrackBasic ? "Temel Savaş alıştırmaları bitti." : "Alıştırma deftere yazıldı.";
        yield return new WaitForSecondsRealtime(1.6f);
        Stop();
    }

    private void Stop()
    {
        TempoPediaBook.Counted -= HandleCounted;
        EnemyBase.OnAnyEnemyKilled -= HandleEchoKilled;
        EscapeRouter.Pop(this);
        StopAllCoroutines();
        if (echo != null) Destroy(echo.gameObject);
        echo = null;
        if (echoData != null) Destroy(echoData);
        echoData = null;
        echoIds.Clear();
        trial = null;
        progress = 0;
        finishing = false;
        if (hud != null) Destroy(hud);
        hud = null;
    }

    private void OnDestroy()
    {
        if (trial != null) Stop();
        if (instance == this) instance = null;
    }

    // ---------------------------------------------------------------- ilerleme seridi (HUD)

    /// <summary>Ust ortadaki deneme cercevesi (UI-04, R13). Zamani durdurmaz, tiklama almaz; odul sozu vermez.</summary>
    private void BuildHud()
    {
        if (hud != null) return;
        hud = TempoCanvasFactory.Create("TempoPediaTrialHud", UILayers.Training, transform).gameObject;
        var group = hud.AddComponent<CanvasGroup>();
        group.blocksRaycasts = group.interactable = false;
        TempoFrame frame = TempoFrame.Create(hud.transform, "Band", FrameStyle.Plate, FrameTone.Default, true);
        KosuKit.Tint(frame, TempoUITheme.VioletSoft);
        hudBox = (RectTransform)frame.transform;
        TempoCanvasFactory.Anchor(hudBox, new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(716f, 206f));
        hudTitle = KosuKit.Section(hudBox, "", 30f, 34f, 656f, 20f);
        hudGoal = KosuKit.Text(hudBox, "", 40f, 76f, 636f, 34f, 23f, TempoUITheme.Ivory, TextAlignmentOptions.Center);
        KosuKit.Text(hudBox, "Yankı hasar vermez.", 38f, 140f, 190f, 30f, 17f, KosuKit.Soft, TextAlignmentOptions.MidlineLeft);
        hudCount = KosuKit.Text(hudBox, "", 468f, 138f, 80f, 34f, 22f, TempoUITheme.Ivory, TextAlignmentOptions.Midline);
        KosuKit.Text(hudBox, "Esc · Bırak", 556f, 140f, 122f, 30f, 18f, TempoUITheme.Gold, TextAlignmentOptions.MidlineRight);
    }

    private void RefreshHud()
    {
        if (trial == null || hudTitle == null) return;
        hudTitle.text = TurkishCase.Upper("Dene · " + trial.track + " · " + trial.title);
        hudGoal.text = trial.goal;
        int n = Mathf.Min(progress, trial.target);
        hudCount.text = n + " / " + trial.target;
        hudCount.color = n >= trial.target ? TempoUITheme.Gold : TempoUITheme.Ivory;
        // Hedef kadar yuva; basari yuvaya mor elmas koyar.
        if (hudSteps != null) Destroy(hudSteps.gameObject);
        hudSteps = TempoCanvasFactory.Rect("Adimlar", hudBox);
        float step = Mathf.Min(58f, 224f / Mathf.Max(1, trial.target)), size = step - 6f;
        TempoCanvasFactory.Place(hudSteps, 348f - step * trial.target * 0.5f, 154f - size * 0.5f, step * trial.target, size);
        for (int i = 0; i < trial.target; i++)
            KosuKit.Socket(hudSteps, i < n ? UIArtSlots.Get(UIArtSlots.DiamondViolet) : null, i * step + 3f, 0f, size, null, 0.7f);
    }
}
