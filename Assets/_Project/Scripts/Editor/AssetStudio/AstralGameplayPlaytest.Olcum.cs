using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// K13/K14 (-tbOlcum): karsilasma ve boss baski olcumu. Her oda gercek varligindan kurulur; oyuncu HAREKETSIZ ve
/// savunmasiz durur (can her kare doldurulur), dusmanlara dokunulmaz. Sabit sure boyunca dusman eylemleri (tur basina),
/// oyuncuya inen hasar olgulari, dusman-oyuncu mesafesi (rol / konum) ve ayni anda saldiran sayisi orneklenir.
/// Bu bir OTOMASYON olcumudur: insan oynanisi, oda temizleme suresi ve oyuncu hatasi olculmez (rapora boyle yazilir).
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator OlcumRoom(string asset, bool boss, float seconds, List<object> rows)
    {
        if (RunManager.Instance != null) RunManager.Instance.roomsCleared = 0;
        foreach (EnemyBase old in Living()) old.TakeDamage(100000f);
        yield return Seconds(0.4);
        yield return StartRoom(asset, null);
        if (boss) yield return ReachBoss();
        PlayerCombat pc = Player();
        if (pc == null || Living().Count == 0) { Check("olcum:kuruldu:" + asset, false, "dusman yok"); yield break; }

        var actions = new Dictionary<string, int>();
        var dist = new Dictionary<string, List<float>>();
        var counts = new Dictionary<string, int>();
        int hits = 0, heavy = 0, parryFail = 0, dodgeFail = 0, samples = 0, maxLiving = 0, bossPhaseMax = 0;
        float damage = 0f, firstHitAt = -1f;
        var hitTimes = new List<float>();
        float t0 = Time.time;
        Action<EnemyCombatActionEvent> onAct = ev =>
        {
            if (ev.source == null) return;
            string k = TkName(ev.source) + "/" + ev.actionType;
            actions[k] = actions.TryGetValue(k, out int n) ? n + 1 : 1;
        };
        Action<CombatFact> onFact = f =>
        {
            if (f.kind == CombatFactKind.DamageTaken || f.kind == CombatFactKind.HeavyDamageTaken)
            {
                hits++;
                if (f.kind == CombatFactKind.HeavyDamageTaken) heavy++;
                damage += f.magnitude;
                hitTimes.Add(Time.time - t0);
                if (firstHitAt < 0f) firstHitAt = Time.time - t0;
            }
            else if (f.kind == CombatFactKind.ParryFailed) parryFail++;
            else if (f.kind == CombatFactKind.DodgeFailed) dodgeFail++;
        };
        EnemyBase.OnEnemyCombatAction += onAct;
        CombatCore.AddFactListener(onFact);
        foreach (EnemyBase e in Living()) { string k = TkName(e); counts[k] = counts.TryGetValue(k, out int n) ? n + 1 : 1; }
        float startHpBoss = LivingBoss() != null ? LivingBoss().CurrentHealth : 0f;
        try
        {
            float next = 0f;
            while (Time.time - t0 < seconds && Living().Count > 0)
            {
                pc.currentHealth = pc.maxHealth;
                if (Time.time >= next)
                {
                    next = Time.time + 0.25f;
                    samples++;
                    List<EnemyBase> live = Living();
                    maxLiving = Mathf.Max(maxLiving, live.Count);
                    foreach (EnemyBase e in live)
                    {
                        string k = TkName(e);
                        if (!dist.TryGetValue(k, out List<float> l)) dist[k] = l = new List<float>();
                        l.Add(Vector2.Distance(e.transform.position, pc.transform.position));
                    }
                    EnemyBoss b = LivingBoss();
                    if (b != null)
                    {
                        var ph = b.GetType().GetProperty("CurrentPhase") ?? b.GetType().GetProperty("Phase");
                        if (ph != null && ph.PropertyType == typeof(int)) bossPhaseMax = Mathf.Max(bossPhaseMax, (int)ph.GetValue(b));
                    }
                }
                yield return null;
            }
        }
        finally
        {
            EnemyBase.OnEnemyCombatAction -= onAct;
            CombatCore.RemoveFactListener(onFact);
        }
        float elapsed = Mathf.Max(0.01f, Time.time - t0);
        hitTimes.Sort();
        var gaps = new List<float>();
        for (int i = 1; i < hitTimes.Count; i++) gaps.Add(hitTimes[i] - hitTimes[i - 1]);
        gaps.Sort();
        string Pct(List<float> l, float p) => l.Count == 0 ? "-" : l[Mathf.Clamp(Mathf.RoundToInt((l.Count - 1) * p), 0, l.Count - 1)].ToString("F2");
        var distRow = new Dictionary<string, object>();
        foreach (var kv in dist) { kv.Value.Sort(); distRow[kv.Key] = "p10 " + Pct(kv.Value, 0.1f) + " / p50 " + Pct(kv.Value, 0.5f) + " / p90 " + Pct(kv.Value, 0.9f) + " (n=" + kv.Value.Count + ")"; }
        rows.Add(new Dictionary<string, object>
        {
            ["oda"] = asset, ["sure"] = elapsed.ToString("F1"), ["baslangicDusman"] = counts.ToDictionary(k => k.Key, k => (object)k.Value),
            ["enCokCanli"] = maxLiving, ["eylem"] = actions.OrderBy(k => k.Key).ToDictionary(k => k.Key, k => (object)k.Value),
            ["eylemDakikada"] = (actions.Values.Sum() * 60f / elapsed).ToString("F1"),
            ["oyuncuyaIsabet"] = hits, ["agirIsabet"] = heavy, ["isabetDakikada"] = (hits * 60f / elapsed).ToString("F1"),
            ["hasarToplam"] = damage.ToString("F0"), ["hasarSaniyede"] = (damage / elapsed).ToString("F1"), ["oyuncuCan"] = pc.maxHealth.ToString("F0"),
            ["ilkIsabet"] = firstHitAt.ToString("F2"), ["isabetArasi"] = "p10 " + Pct(gaps, 0.1f) + " / p50 " + Pct(gaps, 0.5f) + " / p90 " + Pct(gaps, 0.9f),
            ["mesafe"] = distRow, ["bossFazEnCok"] = bossPhaseMax, ["bossCan"] = startHpBoss.ToString("F0"), ["ornek"] = samples
        });
        Check("olcum:" + asset, true, "eylem/dk " + (actions.Values.Sum() * 60f / elapsed).ToString("F1") + ", isabet/dk " + (hits * 60f / elapsed).ToString("F1")
            + ", hasar/sn " + (damage / elapsed).ToString("F1") + ", ilk isabet " + firstHitAt.ToString("F2") + " sn, en cok canli " + maxLiving);
        foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
        double until = EditorApplication.timeSinceStartup + 20.0;
        while (!RoomClear() && EditorApplication.timeSinceStartup < until)
        {
            foreach (EnemyBase e in Living()) e.TakeDamage(100000f);
            yield return Seconds(0.2);
        }
        // Ilk boss olumunden sonra acilan Form secimi beklenen bir duraklatmadir (sizinti degil): olcum kosusu secim yapmaz,
        // pencereyi birakip sonraki odaya gecer. Baska bir duraklatma varsa NoPause yine hata sayar.
        FormChoiceUI formChoice = Object.FindAnyObjectByType<FormChoiceUI>();
        if (formChoice != null && (GamePause.IsPaused || Time.timeScale == 0f))
        {
            Check("olcum:formSecimiAcildi:" + asset, true, "beklenen modal");
            var held = typeof(GamePause).GetField("holders", Hidden)?.GetValue(null) as System.Collections.IList;
            if (held != null) foreach (Object o in held.Cast<Object>().ToList()) GamePause.Release(o);
            if (Time.timeScale == 0f) Time.timeScale = 1f;
            if (RunManager.Instance != null) RunManager.Instance.roomsCleared = 0;
        }
        else NoPause("olcum:" + asset);
    }

    private static IEnumerator OlcumScenario()
    {
        report["schema"] = "tb.olcum/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        if (Player() == null || RoomManager.Instance == null) { Check("oyunAcildi", false); yield break; }
        var rows = new List<object>();
        report["olcumler"] = rows;
        SceneManager.LoadScene("Hub");
        yield return Until(() => Object.FindAnyObjectByType<HubManager>() != null, 15);
        yield return Seconds(1.0);
        yield return F8();
        Object.FindAnyObjectByType<HubManager>().StartRun();
        yield return Until(() => Look() != null && Look().Open && Player() != null && AstralRoom.Current != null, 20);
        keepAlive = true;
        yield return Seconds(1.5);
        yield return ClearRoom("ilkOda");
        RunManager.EncounterSeedPin = EncounterDensity.FixedRunSeed;

        string[] normal = { "Room_01.asset", "Room_02.asset", "Room_03.asset", "Room_04.asset", "Room_05.asset", "Room_06.asset", "Room_07.asset",
            "Room_Elite_Ortak.asset", "Route/Route_Human_01.asset", "Route/Route_Human_03.asset", "Route/Route_Demon_01.asset", "Route/Route_Demon_03.asset",
            "Route/Route_Human_Elite.asset", "Route/Route_Demon_Elite.asset" };
        string[] bosses = { "Room_MiniBoss.asset", "Room_Boss_Ilk.asset", "Room_Boss.asset", "Route/Room_Boss_Komutan.asset", "Route/Room_Boss_Sovalye.asset",
            "Route/Room_Boss_Heroine.asset", "Route/Room_Boss_DemonKing.asset", "Route/Room_BossEcho.asset" };
        foreach (string r in normal) yield return OlcumRoom(r, false, 20f, rows);
        foreach (string r in bosses) yield return OlcumRoom(r, true, 30f, rows);
        RunManager.EncounterSeedPin = null;
        Check("olcum:odaSayisi", rows.Count == normal.Length + bosses.Length, rows.Count + "/" + (normal.Length + bosses.Length));
        Check("senaryoBitti", true);
    }
}
