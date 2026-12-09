using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// K12/K16 (-tbKombinasyon): kit x Yemin x Muhurdar armagani etkilesim taramasi. Her silah Mitik nadirlikte ve T3'te,
/// her Yemin secenegiyle, armagansiz ve BUTUN armaganlar (Efsane) verilmis olarak kurulur; dort kuklaya gercek girdiyle
/// (sol fare) alti saldiri ve bir aktif yetenek uygulanir. Olculen: birincil / ikincil can hasari, hasar cozumleme
/// sayisi, tek karedeki en buyuk olgu patlamasi, oldurme sayisi, hata sayisi. Riskli kombinasyonlar oran esigiyle
/// isaretlenir; kabul kosulu yalniz "hata yok, zincir sinirli"dir. Perk'ler, Olcu / Nabiz kurulumlari, yoldas ve boss bu
/// taramada YOKTUR (rapora boyle yazilir): tukenmis bir matris degildir.
/// </summary>
public static partial class AstralGameplayPlaytest
{
    private static IEnumerator KombinasyonScenario()
    {
        report["schema"] = "tb.kombinasyon/1";
        yield return Until(() => Player() != null && SaveManager.Instance != null && RoomManager.Instance != null, 60);
        PlayerCombat pc = Player();
        if (pc == null || RoomManager.Instance == null) { Check("oyunAcildi", false); yield break; }
        keepAlive = true;
        AttackRangeDisplay.Override = false;
        yield return F8();
        yield return Seconds(0.5);
        AstralSliceInputRig.Pair(pc.gameObject);
        yield return KitClear();
        TempoManager tm = TempoManager.Instance;
        var rows = new List<object>();
        report["olcumler"] = rows;
        int combos = 0, worstBurst = 0, noHit = 0;
        float worstRatio = 0f;
        string worstRatioAt = "-", worstBurstAt = "-";
        int errorsAtStart = errors;
        BoonId[] allBoons = (BoonId[])Enum.GetValues(typeof(BoonId));

        foreach (string weaponId in WeaponIds.All)
        {
            WeaponSO w = KitWeapon(weaponId);
            if (w == null) { Check("kombinasyon:silahVar:" + weaponId, false); continue; }
            var oaths = WeaponKitDefaults.GetOaths(w).Select(o => o.id).ToList();
            if (oaths.Count == 0) oaths.Add("");
            foreach (string oath in oaths)
            {
                for (int boons = 0; boons < 2; boons++)
                {
                    yield return KitClear();
                    SealBoonRun.ResetRun();
                    if (boons == 1) foreach (BoonId id in allBoons) SealBoonRun.Grant(id, BoonRarity.Efsane);
                    KitEquip(pc, weaponId, WeaponRarity.Mitik, oath);
                    tm.SetTempoImmediate(tm.tier3Start + 5f, true);
                    yield return null;
                    Vector2 aim = pc.CurrentAimDirection.sqrMagnitude < 0.01f ? Vector2.right : pc.CurrentAimDirection.normalized;
                    Vector2 side = new Vector2(-aim.y, aim.x);
                    Vector2 p = pc.transform.position;
                    var targets = new List<EnemyBase>
                    {
                        KitTarget(p + aim * 1.4f, "Enemy_Dummy"), KitTarget(p + aim * 1.9f + side * 0.6f, "Enemy_Dummy"),
                        KitTarget(p + aim * 1.9f - side * 0.6f, "Enemy_Dummy"), KitTarget(p + aim * 2.6f, "Enemy_Dummy")
                    };
                    yield return Seconds(0.3);
                    AstralSliceInputRig.PointAtGameplay(p + aim * 3f);
                    float primary = 0f, secondary = 0f;
                    int resolves = 0, secondaryCount = 0, kills = 0, burst = 0, frameFacts = 0, frame = -1, facts = 0;
                    Action<EnemyBase, EnemyDamageResult> onDmg = (e, r) =>
                    {
                        if (r.ignored) return;
                        resolves++;
                        if (r.isSecondary) { secondary += r.healthDamageDealt; secondaryCount++; } else primary += r.healthDamageDealt;
                        if (r.killed) kills++;
                    };
                    Action<CombatFact> onFact = f =>
                    {
                        facts++;
                        if (Time.frameCount != frame) { frame = Time.frameCount; frameFacts = 0; }
                        frameFacts++;
                        if (frameFacts > burst) burst = frameFacts;
                    };
                    EnemyBase.OnAnyDamageResolved += onDmg;
                    CombatCore.AddFactListener(onFact);
                    int errorsBefore = errors;
                    try
                    {
                        for (int a = 0; a < 6; a++)
                        {
                            tm.SetTempoImmediate(tm.tier3Start + 5f, true);
                            AstralSliceInputRig.PointAtGameplay((Vector2)pc.transform.position + aim * 3f);
                            AstralSliceInputRig.ClickLeft(3);
                            yield return GameSeconds(0.75f);
                            if (a == 2)
                            {
                                WeaponKitController ctl = KitCtl(pc);
                                if (ctl != null) ctl.TryAbilityForTest();
                                yield return GameSeconds(1.0f);
                            }
                        }
                        yield return GameSeconds(1.2f);
                    }
                    finally
                    {
                        EnemyBase.OnAnyDamageResolved -= onDmg;
                        CombatCore.RemoveFactListener(onFact);
                        AstralSliceInputRig.ReleaseAll();
                    }
                    combos++;
                    float ratio = primary > 0.01f ? secondary / primary : 0f;
                    string label = weaponId + " / " + (string.IsNullOrEmpty(oath) ? "yeminsiz" : oath) + (boons == 1 ? " / tum armaganlar" : " / armagansiz");
                    if (primary <= 0.01f) noHit++;
                    if (ratio > worstRatio) { worstRatio = ratio; worstRatioAt = label; }
                    if (burst > worstBurst) { worstBurst = burst; worstBurstAt = label; }
                    rows.Add(new Dictionary<string, object>
                    {
                        ["silah"] = weaponId, ["yemin"] = oath, ["armagan"] = boons == 1 ? "hepsi" : "yok",
                        ["birincil"] = primary.ToString("F0"), ["ikincil"] = secondary.ToString("F0"), ["oran"] = ratio.ToString("F2"),
                        ["cozumleme"] = resolves, ["ikincilSayisi"] = secondaryCount, ["oldurme"] = kills, ["olgu"] = facts, ["kareOlguPatlamasi"] = burst,
                        ["hata"] = errors - errorsBefore, ["oyuncuKonumKaymasi"] = Vector2.Distance(p, pc.transform.position).ToString("F1")
                    });
                    pc.transform.position = new Vector3(p.x, p.y, pc.transform.position.z);
                }
            }
        }
        SealBoonRun.ResetRun();
        yield return KitClear();
        Check("kombinasyon:tarandi", combos >= 80, combos + " kombinasyon");
        Check("kombinasyon:hataYok", errors == errorsAtStart, (errors - errorsAtStart) + " hata");
        Check("kombinasyon:zincirSinirli", worstBurst <= 120, "en buyuk kare patlamasi " + worstBurst + " olgu (" + worstBurstAt + ")");
        Check("kombinasyon:olcum:enYuksekIkincilOran", true, worstRatio.ToString("F2") + " (" + worstRatioAt + ")");
        Check("kombinasyon:olcum:isabetsizKombinasyon", true, noHit + "/" + combos);
        Check("senaryoBitti", true);
    }
}
