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

    private void BuildHud()
    {
        if (hud != null) return;
        hud = new GameObject("TempoPediaTrialHud", typeof(RectTransform));
        hud.transform.SetParent(transform, false);
        var canvas = hud.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;
        var scaler = hud.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var box = new GameObject("Band", typeof(RectTransform)).GetComponent<RectTransform>();
        box.SetParent(hud.transform, false);
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 1f);
        box.pivot = new Vector2(0.5f, 1f);
        box.anchoredPosition = new Vector2(0f, -36f);
        box.sizeDelta = new Vector2(760f, 104f);
        var img = box.gameObject.AddComponent<Image>();
        img.sprite = TempoUITheme.RoundedBox;
        img.type = Image.Type.Sliced;
        img.color = TempoUITheme.WithAlpha(TempoUITheme.Black, 0.82f);
        img.raycastTarget = false;

        hudTitle = HudText(box, 15f, TempoUITheme.FontRole.Heading, TempoUITheme.Cyan, new Vector2(28f, -14f), new Vector2(520f, 22f));
        hudTitle.characterSpacing = 6f;
        hudGoal = HudText(box, 22f, TempoUITheme.FontRole.Body, TempoUITheme.TextBright, new Vector2(28f, -40f), new Vector2(560f, 30f));
        hudCount = HudText(box, 40f, TempoUITheme.FontRole.Display, TempoUITheme.TextBright, new Vector2(600f, -18f), new Vector2(136f, 50f));
        hudCount.alignment = TextAlignmentOptions.TopRight;
        TMP_Text hint = HudText(box, 14f, TempoUITheme.FontRole.Body, TempoUITheme.TextDim, new Vector2(28f, -74f), new Vector2(700f, 20f));
        hint.text = "Yankı hasar vermez. Bırakmak için Esc.";
    }

    private void RefreshHud()
    {
        if (trial == null || hudTitle == null) return;
        hudTitle.text = "DENE · " + trial.track.ToUpperInvariant() + " · " + trial.title.ToUpperInvariant();
        hudGoal.text = trial.goal;
        hudCount.text = Mathf.Min(progress, trial.target) + " / " + trial.target;
        hudCount.color = progress >= trial.target ? TempoUITheme.Cyan : TempoUITheme.TextBright;
    }

    private static TMP_Text HudText(RectTransform parent, float size, TempoUITheme.FontRole role, Color color, Vector2 at, Vector2 wh)
    {
        var rt = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = at;
        rt.sizeDelta = wh;
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        TempoUITheme.StyleText(t, role, color);
        t.fontSize = size;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }
}
